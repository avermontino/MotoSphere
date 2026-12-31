using System.Text.Json;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;
using MotoSphere.Core.Storage;

namespace MotoSphere.App;

public sealed class IpcRouter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly ISystemProvider _system;
    private readonly IBatteryProvider _battery;
    private readonly IPowerProvider _power;
    private readonly IDisplayProvider _display;
    private readonly IAudioProvider _audio;
    private readonly ISensorProvider _sensors;
    private readonly IOemProvider _oem;
    private readonly IStartupManager _startup;
    private readonly LocalAppStore _store;
    private readonly LocalAuditLogger _logger;
    private readonly Action<AppSettings> _onSettingsChanged;
    private readonly Func<AppInfo> _getAppInfo;

    private DisplayModeBackup? _pendingBackup;
    private System.Threading.Timer? _rollbackTimer;
    private readonly object _displayLock = new();

    public IpcRouter(
        ISystemProvider system,
        IBatteryProvider battery,
        IPowerProvider power,
        IDisplayProvider display,
        IAudioProvider audio,
        ISensorProvider sensors,
        IOemProvider oem,
        IStartupManager startup,
        LocalAppStore store,
        LocalAuditLogger logger,
        Action<AppSettings> onSettingsChanged,
        Func<AppInfo> getAppInfo)
    {
        _system = system;
        _battery = battery;
        _power = power;
        _display = display;
        _audio = audio;
        _sensors = sensors;
        _oem = oem;
        _startup = startup;
        _store = store;
        _logger = logger;
        _onSettingsChanged = onSettingsChanged;
        _getAppInfo = getAppInfo;
    }

    public async Task<string> HandleAsync(string rawJson)
    {
        string id = "";
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
            var command = root.TryGetProperty("command", out var cmdEl) ? cmdEl.GetString() ?? "" : "";
            var payload = root.TryGetProperty("payload", out var pEl) ? pEl : default;

            object? result = await Task.Run(() => Dispatch(command, payload));
            return JsonSerializer.Serialize(new { id, ok = true, data = result }, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.Error("IPC", "Request failed", ex);
            return JsonSerializer.Serialize(new { id, ok = false, error = ex.Message }, JsonOptions);
        }
    }

    private object? Dispatch(string command, JsonElement payload) => command switch
    {
        "system.getOverview" => _system.GetOverview(),
        "system.getSensors" => _sensors.GetSnapshot(),
        "system.getOemProfile" => _oem.GetOemProfile(),
        "system.getKeyboard" => _oem.GetKeyboardCapabilities(),
        "system.setFnLock" => _oem.SetFnLock(payload.GetProperty("enabled").GetBoolean()),
        "display.getState" => _display.GetDisplayState(),
        "display.applyMode" => ApplyDisplayModeSafe(payload),
        "display.confirmMode" => ConfirmDisplayMode(),
        "display.revertMode" => RevertDisplayMode(),
        "display.setHdr" => _display.SetHdrEnabled(payload.GetProperty("enabled").GetBoolean()),
        "display.setScale" => _display.SetScalePercent(payload.GetProperty("percent").GetInt32()),
        "audio.getState" => _audio.GetAudioState(),
        "audio.setMicMute" => _audio.SetMicrophoneMute(
            payload.GetProperty("deviceId").GetString() ?? "",
            payload.GetProperty("muted").GetBoolean()
        ),
        "audio.setMicVolume" => _audio.SetMicrophoneVolume(
            payload.GetProperty("deviceId").GetString() ?? "",
            (float)payload.GetProperty("volumePercent").GetDouble()
        ),
        "battery.getTelemetry" => GetAndRecordBattery(),
        "battery.getHistory" => _store.LoadHistory(),
        "battery.clearHistory" => ClearBatteryHistory(),
        "battery.getChargeLimit" => _oem.GetChargeLimitState(),
        "battery.setConservationMode" => _oem.SetConservationMode(payload.GetProperty("enabled").GetBoolean()),
        "power.getPlanInfo" => _power.GetSystemPowerPlanInfo(),
        "app.getInfo" => _getAppInfo(),
        "app.getSettings" => GetSettingsSynced(),
        "app.saveSettings" => SaveSettings(payload),
        "app.resetSettings" => ResetSettings(),
        "app.clearLogs" => ClearLogs(),
        _ => throw new InvalidOperationException($"Unknown command: {command}")
    };

    private BatteryTelemetry GetAndRecordBattery()
    {
        var t = _battery.GetTelemetry();
        // History recording is throttled inside MainForm's background timer so UI polls don't spam disk.
        return t;
    }

    private OperationResult<bool> ClearBatteryHistory()
    {
        _store.ClearHistory();
        _logger.Info("History", "Local battery history cleared by user");
        return OperationResult<bool>.Success(true, "Local battery history cleared.");
    }

    private OperationResult<bool> ClearLogs()
    {
        _logger.ClearLogs();
        return OperationResult<bool>.Success(true, "Local diagnostic logs cleared.");
    }

    private OperationResult<DisplayState> ApplyDisplayModeSafe(JsonElement payload)
    {
        int w = payload.GetProperty("width").GetInt32();
        int h = payload.GetProperty("height").GetInt32();
        int hz = payload.GetProperty("refreshRateHz").GetInt32();

        lock (_displayLock)
        {
            _rollbackTimer?.Dispose();
            _rollbackTimer = null;

            var res = _display.ApplyDisplayMode(w, h, hz, out var backup);
            if (res.Ok && backup is not null)
            {
                _pendingBackup = backup;
                // Auto-rollback after 15 seconds if the user does not confirm the new mode.
                _rollbackTimer = new System.Threading.Timer(_ =>
                {
                    lock (_displayLock)
                    {
                        if (_pendingBackup is not null)
                        {
                            var b = _pendingBackup;
                            _pendingBackup = null;
                            _display.RestoreDisplayMode(b);
                            _logger.Warn("Display", "Auto-rolled back unconfirmed display change after 15s.");
                        }
                        _rollbackTimer?.Dispose();
                        _rollbackTimer = null;
                    }
                }, null, TimeSpan.FromSeconds(15), Timeout.InfiniteTimeSpan);
            }
            return res;
        }
    }

    private OperationResult<DisplayState> ConfirmDisplayMode()
    {
        lock (_displayLock)
        {
            _pendingBackup = null;
            _rollbackTimer?.Dispose();
            _rollbackTimer = null;
            var current = _display.GetDisplayState();
            _logger.Info("Display", $"User confirmed display mode {current.CurrentWidth}x{current.CurrentHeight} @ {current.CurrentRefreshRateHz}Hz");
            return OperationResult<DisplayState>.Success(current, "Display setting confirmed and kept.");
        }
    }

    private OperationResult<DisplayState> RevertDisplayMode()
    {
        lock (_displayLock)
        {
            _rollbackTimer?.Dispose();
            _rollbackTimer = null;
            if (_pendingBackup is null)
            {
                return OperationResult<DisplayState>.Success(_display.GetDisplayState(), "No pending display change to revert.");
            }
            var backup = _pendingBackup;
            _pendingBackup = null;
            return _display.RestoreDisplayMode(backup);
        }
    }

    private AppSettings GetSettingsSynced()
    {
        var saved = _store.LoadSettings();
        return saved with { StartWithWindows = _startup.IsEnabled() };
    }

    private OperationResult<AppSettings> SaveSettings(JsonElement payload)
    {
        var incoming = payload.Deserialize<AppSettings>(JsonOptions)
            ?? throw new InvalidOperationException("Invalid settings payload.");

        var currentStartup = _startup.IsEnabled();
        if (incoming.StartWithWindows != currentStartup)
        {
            var startupRes = _startup.SetEnabled(incoming.StartWithWindows);
            if (!startupRes.Ok)
            {
                incoming = incoming with { StartWithWindows = startupRes.Data };
                _store.SaveSettings(incoming);
                _onSettingsChanged(incoming);
                return OperationResult<AppSettings>.Fail(startupRes.Status, startupRes.Message, startupRes.ErrorCode, incoming);
            }
        }

        incoming = incoming with { PollingIntervalSeconds = Math.Clamp(incoming.PollingIntervalSeconds, 2, 30) };
        _store.SaveSettings(incoming);
        _onSettingsChanged(incoming);
        _logger.Info("Settings", $"Settings saved (Theme={incoming.Theme}, Poll={incoming.PollingIntervalSeconds}s, Tray={incoming.MinimizeToTray})");
        return OperationResult<AppSettings>.Success(incoming, "Settings saved.");
    }

    private OperationResult<AppSettings> ResetSettings()
    {
        _startup.SetEnabled(false);
        var defaults = _store.ResetSettings();
        _onSettingsChanged(defaults);
        _logger.Info("Settings", "Settings reset to defaults by user");
        return OperationResult<AppSettings>.Success(defaults, "Preferences reset to defaults.");
    }
}
