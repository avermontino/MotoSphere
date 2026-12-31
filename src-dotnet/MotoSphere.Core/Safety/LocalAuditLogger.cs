using System.Text;

namespace MotoSphere.Core.Safety;

public sealed class LocalAuditLogger
{
    private readonly object _lock = new();
    private readonly string _logDirectory;
    private readonly Func<bool> _isEnabled;

    public string LogDirectory => _logDirectory;

    public LocalAuditLogger(string logDirectory, Func<bool>? isEnabled = null)
    {
        _logDirectory = logDirectory;
        _isEnabled = isEnabled ?? (() => true);
    }

    public void Info(string category, string message) => Write("INFO", category, message);
    public void Warn(string category, string message) => Write("WARN", category, message);
    public void Error(string category, string message, Exception? ex = null)
    {
        var full = ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}";
        Write("ERROR", category, full);
    }

    private void Write(string level, string category, string message)
    {
        if (!_isEnabled()) return;
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(_logDirectory);
                var filePath = Path.Combine(_logDirectory, $"motosphere-{DateTime.UtcNow:yyyy-MM-dd}.log");
                var safeMessage = message.Replace('\r', ' ').Replace('\n', ' ');
                var line = $"{DateTimeOffset.Now:O} [{level}] [{category}] {safeMessage}{Environment.NewLine}";
                File.AppendAllText(filePath, line, Encoding.UTF8);

                // Keep only last 14 log files to stay lightweight.
                var files = Directory.GetFiles(_logDirectory, "motosphere-*.log")
                    .OrderByDescending(f => f)
                    .Skip(14)
                    .ToList();
                foreach (var old in files)
                {
                    File.Delete(old);
                }
            }
        }
        catch
        {
            // Logging must never crash monitoring operations.
        }
    }

    public void ClearLogs()
    {
        lock (_lock)
        {
            if (!Directory.Exists(_logDirectory)) return;
            foreach (var file in Directory.GetFiles(_logDirectory, "motosphere-*.log"))
            {
                try { File.Delete(file); } catch { /* ignore locked file */ }
            }
        }
    }
}
