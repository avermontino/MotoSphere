using Microsoft.Win32;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

public sealed class WindowsStartupManager : IStartupManager
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MotoSphere";
    private readonly string _executablePath;
    private readonly LocalAuditLogger _logger;

    public WindowsStartupManager(string executablePath, LocalAuditLogger logger)
    {
        _executablePath = executablePath;
        _logger = logger;
    }

    public bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var value = key?.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    public OperationResult<bool> SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);

            if (enabled)
            {
                key.SetValue(ValueName, $"\"{_executablePath}\" --startup");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            bool verified = IsEnabled();
            if (verified != enabled)
            {
                return OperationResult<bool>.Fail(OperationStatus.Failed, "Startup setting did not verify after update.", "VERIFY_MISMATCH", verified);
            }
            _logger.Info("Startup", $"Start with Windows set to {verified}");
            return OperationResult<bool>.Success(verified, verified ? "MotoSphere will start with Windows." : "Removed MotoSphere from Windows startup.");
        }
        catch (Exception ex)
        {
            _logger.Error("Startup", "Failed updating HKCU Run key", ex);
            return OperationResult<bool>.Fail(OperationStatus.Failed, $"Failed updating startup setting: {ex.Message}", null, IsEnabled());
        }
    }
}
