using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;
using MotoSphere.Core.Models;
using MotoSphere.Core.Providers;
using MotoSphere.Core.Safety;
using MotoSphere.Core.Storage;

namespace MotoSphere.App;

public sealed class MainForm : Form
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const string VirtualHostName = "motosphere.local";

    private readonly LocalAppStore _store;
    private readonly LocalAuditLogger _logger;
    private readonly WindowsSystemProvider _systemProvider;
    private readonly WindowsBatteryProvider _batteryProvider;
    private readonly WindowsPowerProvider _powerProvider;
    private readonly WindowsDisplayProvider _displayProvider;
    private readonly WindowsAudioProvider _audioProvider;
    private readonly WindowsSensorProvider _sensorProvider;
    private readonly MotorolaOemProvider _oemProvider;
    private readonly WindowsStartupManager _startupManager;
    private readonly IpcRouter _router;

    private readonly WebView2 _webView;
    private readonly EventWaitHandle? _restoreEvent;
    private readonly CancellationTokenSource _wakeCts = new();
    private readonly System.Windows.Forms.Timer _historyTimer;
    private readonly uint _taskbarCreatedMessage;

    private Icon? _appIcon;
    private NotifyIcon? _trayIcon;
    private bool _trayInitialized;
    private AppSettings _settings;
    private bool _reallyExiting;
    private bool _lastAcOnline;
    private bool _acInitialized;

    public MainForm(bool launchedFromStartup, EventWaitHandle? restoreEvent = null)
    {
        _restoreEvent = restoreEvent;
        _store = new LocalAppStore();
        _settings = _store.LoadSettings();
        _logger = new LocalAuditLogger(Path.Combine(_store.BaseDirectory, "logs"), () => _settings.LocalLoggingEnabled);

        _systemProvider = new WindowsSystemProvider(_logger);
        _batteryProvider = new WindowsBatteryProvider(_logger);
        _powerProvider = new WindowsPowerProvider(_logger);
        _displayProvider = new WindowsDisplayProvider(_logger);
        _audioProvider = new WindowsAudioProvider(_logger);
        _sensorProvider = new WindowsSensorProvider(_logger);
        _oemProvider = new MotorolaOemProvider(_systemProvider, _logger);
        _startupManager = new WindowsStartupManager(Application.ExecutablePath, _logger);

        _router = new IpcRouter(
            _systemProvider, _batteryProvider, _powerProvider, _displayProvider,
            _audioProvider, _sensorProvider, _oemProvider, _startupManager,
            _store, _logger, OnSettingsChanged, BuildAppInfo
        );

        _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

        Text = "MotoSphere";
        Width = 1180;
        Height = 760;
        MinimumSize = new Size(940, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = IsDarkEffective(_settings.Theme) ? Color.FromArgb(20, 21, 24) : Color.FromArgb(243, 244, 246);
        _appIcon = LoadAppIcon();
        Icon = _appIcon;

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = BackColor
        };
        Controls.Add(_webView);

        InitializeTrayIcon();
        StartRestoreListener();

        // Sample real battery telemetry for local history every 30 seconds (low overhead).
        _historyTimer = new System.Windows.Forms.Timer { Interval = 30_000 };
        _historyTimer.Tick += (_, _) => SampleHistoryPoint();
        _historyTimer.Start();

        Load += async (_, _) =>
        {
            ApplyWindowTheme();
            await InitializeWebViewAsync();
            SampleHistoryPoint();
            if (launchedFromStartup && _settings.LaunchMinimized && _trayInitialized)
            {
                HideToTray();
            }
        };

        FormClosing += MainForm_FormClosing;
        FormClosed += MainForm_FormClosed;
        SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
        _logger.Info("App", $"MotoSphere started (v1.0.1, elevated={WindowsSystemProvider.IsRunningAsAdmin()}, trayReady={_trayInitialized}, minimizeToTray={_settings.MinimizeToTray})");
    }

    protected override void WndProc(ref Message m)
    {
        if (_taskbarCreatedMessage != 0 && m.Msg == _taskbarCreatedMessage && _trayIcon is not null)
        {
            try
            {
                // Re-register tray icon after Explorer restarts.
                _trayIcon.Visible = false;
                _trayIcon.Visible = true;
                _trayInitialized = true;
            }
            catch (Exception ex)
            {
                _trayInitialized = false;
                _logger.Warn("Tray", $"Failed re-creating tray icon after TaskbarCreated: {ex.Message}");
            }
        }
        base.WndProc(ref m);
    }

    private void StartRestoreListener()
    {
        if (_restoreEvent is null) return;
        var handles = new WaitHandle[] { _restoreEvent, _wakeCts.Token.WaitHandle };
        var listener = new Thread(() =>
        {
            while (!_wakeCts.IsCancellationRequested)
            {
                try
                {
                    int signaled = WaitHandle.WaitAny(handles);
                    if (signaled == 0 && !_wakeCts.IsCancellationRequested && !IsDisposed)
                    {
                        BeginInvoke(ShowFromTray);
                    }
                    else
                    {
                        break;
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.Warn("Lifecycle", $"Restore listener stopped: {ex.Message}");
                    break;
                }
            }
        })
        {
            IsBackground = true,
            Name = "MotoSphere-RestoreListener"
        };
        listener.Start();
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            var userDataFolder = Path.Combine(_store.BaseDirectory, "webview2");
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
            await _webView.EnsureCoreWebView2Async(env);

            var core = _webView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
#if DEBUG
            core.Settings.AreDevToolsEnabled = true;
#else
            core.Settings.AreDevToolsEnabled = false;
#endif

            var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (!Directory.Exists(wwwroot))
            {
                MessageBox.Show(
                    $"UI assets folder not found:\n{wwwroot}\n\nPlease rebuild MotoSphere.",
                    "MotoSphere — Missing UI Assets",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return;
            }

            core.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                wwwroot,
                CoreWebView2HostResourceAccessKind.DenyCors
            );

            // Block all external navigation for privacy & security.
            core.NavigationStarting += (_, args) =>
            {
                if (!args.Uri.StartsWith($"https://{VirtualHostName}/", StringComparison.OrdinalIgnoreCase) &&
                    !args.Uri.StartsWith("about:blank", StringComparison.OrdinalIgnoreCase))
                {
                    args.Cancel = true;
                }
            };

            core.WebMessageReceived += async (_, args) =>
            {
                try
                {
                    var raw = args.WebMessageAsJson;
                    var response = await _router.HandleAsync(raw);
                    if (!IsDisposed && _webView.CoreWebView2 is not null)
                    {
                        _webView.CoreWebView2.PostWebMessageAsJson(response);
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error("WebView2", "Message dispatch error", ex);
                }
            };

            core.Navigate($"https://{VirtualHostName}/index.html");
        }
        catch (Exception ex)
        {
            _logger.Error("WebView2", "Initialization failed", ex);
            MessageBox.Show(
                $"Failed to initialize WebView2 runtime.\n{ex.Message}\n\nEnsure Microsoft Edge WebView2 Runtime is installed.",
                "MotoSphere Startup Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
    }

    private void SampleHistoryPoint()
    {
        try
        {
            var bat = _batteryProvider.GetTelemetry();
            if (!bat.Present) return;

            if (_acInitialized && bat.IsAcOnline != _lastAcOnline && _settings.NotificationsEnabled && _trayIcon is { Visible: true })
            {
                _trayIcon.ShowBalloonTip(
                    2500,
                    "MotoSphere — Power Status",
                    bat.IsAcOnline
                        ? $"AC adapter connected ({bat.ChargePercent:F0}%)"
                        : $"Running on battery ({bat.ChargePercent:F0}%)",
                    ToolTipIcon.Info
                );
            }
            _lastAcOnline = bat.IsAcOnline;
            _acInitialized = true;

            if (_trayIcon is not null)
            {
                var tip = $"MotoSphere — {bat.ChargePercent:F0}% ({bat.ChargingState})";
                _trayIcon.Text = tip.Length > 63 ? tip[..63] : tip;
            }

            if (_settings.LocalHistoryEnabled)
            {
                _store.AppendHistoryPoint(new BatteryHistoryPoint(
                    Timestamp: bat.CollectedAt,
                    Percent: bat.ChargePercent,
                    RateWatts: bat.RateWatts,
                    TemperatureCelsius: bat.TemperatureCelsius.Available ? bat.TemperatureCelsius.Value : null,
                    IsAcOnline: bat.IsAcOnline,
                    ChargingState: bat.ChargingState
                ));
            }
        }
        catch (Exception ex)
        {
            _logger.Warn("History", $"Battery history sample skipped: {ex.Message}");
        }
    }

    private void OnSettingsChanged(AppSettings updated)
    {
        _settings = updated;
        if (InvokeRequired)
            BeginInvoke(ApplyWindowTheme);
        else
            ApplyWindowTheme();
    }

    private void ApplyWindowTheme()
    {
        bool dark = IsDarkEffective(_settings.Theme);
        BackColor = dark ? Color.FromArgb(20, 21, 24) : Color.FromArgb(243, 244, 246);
        if (_webView is not null) _webView.DefaultBackgroundColor = BackColor;
        int flag = dark ? 1 : 0;
        DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref flag, sizeof(int));
    }

    private AppInfo BuildAppInfo() => new(
        Name: "MotoSphere",
        Version: "1.0.1",
        BuildNumber: "2026.12.31",
        RuntimeVersion: $".NET {Environment.Version} (Self-Contained)",
        Architecture: RuntimeInformation.ProcessArchitecture.ToString(),
        Developer: "Ayush Kumar (@avermontino)",
        License: "Source-Available Proprietary Freeware",
        UpdateStatus: "GitHub Releases (avermontino/MotoSphere)",
        DataDirectory: _store.BaseDirectory,
        LogDirectory: _logger.LogDirectory,
        IsElevated: WindowsSystemProvider.IsRunningAsAdmin()
    );

    private void InitializeTrayIcon()
    {
        try
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open MotoSphere", null, (_, _) => ShowFromTray());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit MotoSphere", null, (_, _) =>
            {
                _reallyExiting = true;
                Close();
            });

            _trayIcon = new NotifyIcon
            {
                Icon = LoadTrayIcon(),
                Text = "MotoSphere",
                Visible = true,
                ContextMenuStrip = menu
            };
            _trayIcon.DoubleClick += (_, _) => ShowFromTray();
            _trayInitialized = true;
        }
        catch (Exception ex)
        {
            _trayInitialized = false;
            _logger.Warn("Tray", $"System tray initialization failed; closing window will exit app cleanly: {ex.Message}");
            _trayIcon?.Dispose();
            _trayIcon = null;
        }
    }

    private void HideToTray()
    {
        if (!_trayInitialized || _trayIcon is null)
        {
            // Never hide the app without a working tray icon fallback.
            _logger.Warn("Tray", "Refusing to hide window because tray icon is unavailable.");
            return;
        }
        Hide();
        ShowInTaskbar = false;
    }

    private void ShowFromTray()
    {
        if (IsDisposed) return;
        Show();
        ShowInTaskbar = true;
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        BringToFront();
        Activate();
        // Briefly toggle TopMost so Windows 11 brings the restored window reliably to the foreground.
        bool wasTopMost = TopMost;
        TopMost = true;
        TopMost = wasTopMost;
        SetForegroundWindow(Handle);
        Focus();
        _webView.Focus();
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_reallyExiting && _settings.MinimizeToTray && _trayInitialized && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            _logger.Info("App", "Window hidden to system tray (Minimize to Tray enabled)");
            return;
        }

        _reallyExiting = true;
        _wakeCts.Cancel();
        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        _historyTimer.Stop();
        _historyTimer.Dispose();
        if (_trayIcon is not null)
        {
            var oldIcon = _trayIcon.Icon;
            _trayIcon.Visible = false;
            _trayIcon.ContextMenuStrip?.Dispose();
            _trayIcon.Dispose();
            if (oldIcon is not null && !ReferenceEquals(oldIcon, _appIcon)) oldIcon.Dispose();
            _trayIcon = null;
        }
        _logger.Info("App", "MotoSphere exiting cleanly");
    }

    private void MainForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        _wakeCts.Dispose();
        _appIcon?.Dispose();
        _appIcon = null;
    }

    private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_settings.Theme == ThemeMode.System)
        {
            BeginInvoke(ApplyWindowTheme);
        }
    }

    private static bool IsDarkEffective(ThemeMode mode) => mode switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => IsWindowsDarkTheme()
    };

    private static bool IsWindowsDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var val = key?.GetValue("AppsUseLightTheme");
            return val is int i && i == 0;
        }
        catch
        {
            return true;
        }
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "motosphere.ico");
            if (File.Exists(icoPath))
            {
                return new Icon(icoPath);
            }
            var extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (extracted is not null) return extracted;
        }
        catch
        {
            // Safe fallback below if icon file cannot be loaded.
        }
        return (Icon)SystemIcons.Application.Clone();
    }

    private static Icon LoadTrayIcon()
    {
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "motosphere.ico");
            if (File.Exists(icoPath))
            {
                return new Icon(icoPath, SystemInformation.SmallIconSize);
            }
        }
        catch
        {
            // Fallback to app icon below.
        }
        return LoadAppIcon();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern uint RegisterWindowMessage(string lpString);
}
