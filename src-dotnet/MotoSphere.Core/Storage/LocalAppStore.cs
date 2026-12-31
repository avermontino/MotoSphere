using System.Text.Json;
using MotoSphere.Core.Models;

namespace MotoSphere.Core.Storage;

public sealed class LocalAppStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly object _lock = new();
    private readonly string _baseDir;
    private readonly string _settingsPath;
    private readonly string _historyPath;
    private const int MaxHistoryPoints = 720; // e.g., 6 hours at 30s intervals or 24h sparser

    public string BaseDirectory => _baseDir;

    public LocalAppStore(string? baseDirectory = null)
    {
        _baseDir = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MotoSphere"
        );
        _settingsPath = Path.Combine(_baseDir, "settings.json");
        _historyPath = Path.Combine(_baseDir, "battery_history.json");
    }

    public AppSettings LoadSettings()
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(_settingsPath)) return AppSettings.Default;
                var json = File.ReadAllText(_settingsPath);
                var parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                return NormalizeSettings(parsed ?? AppSettings.Default);
            }
            catch
            {
                return AppSettings.Default;
            }
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        var normalized = NormalizeSettings(settings);
        lock (_lock)
        {
            Directory.CreateDirectory(_baseDir);
            WriteAtomic(_settingsPath, JsonSerializer.Serialize(normalized, JsonOptions));
        }
    }

    public AppSettings ResetSettings()
    {
        var defaults = AppSettings.Default;
        SaveSettings(defaults);
        return defaults;
    }

    public IReadOnlyList<BatteryHistoryPoint> LoadHistory()
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(_historyPath)) return Array.Empty<BatteryHistoryPoint>();
                var json = File.ReadAllText(_historyPath);
                var list = JsonSerializer.Deserialize<List<BatteryHistoryPoint>>(json, JsonOptions);
                return list ?? new List<BatteryHistoryPoint>();
            }
            catch
            {
                return Array.Empty<BatteryHistoryPoint>();
            }
        }
    }

    public void AppendHistoryPoint(BatteryHistoryPoint point)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(_baseDir);
            var list = LoadHistory().ToList();
            list.Add(point);
            if (list.Count > MaxHistoryPoints)
            {
                list.RemoveRange(0, list.Count - MaxHistoryPoints);
            }
            WriteAtomic(_historyPath, JsonSerializer.Serialize(list, JsonOptions));
        }
    }

    public void ClearHistory()
    {
        lock (_lock)
        {
            if (File.Exists(_historyPath))
            {
                File.Delete(_historyPath);
            }
        }
    }

    private static AppSettings NormalizeSettings(AppSettings s) =>
        s with
        {
            PollingIntervalSeconds = Math.Clamp(s.PollingIntervalSeconds, 2, 30),
        };

    private static void WriteAtomic(string path, string content)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, path, overwrite: true);
    }
}
