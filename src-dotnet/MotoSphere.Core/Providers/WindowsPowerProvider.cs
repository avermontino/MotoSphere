using System.Diagnostics;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

/// <summary>
/// Provides read-only Windows power plan and sleep state information.
/// </summary>
public sealed class WindowsPowerProvider : IPowerProvider
{
    private readonly LocalAuditLogger _logger;
    private string? _cachedSleepSummary;

    public WindowsPowerProvider(LocalAuditLogger logger)
    {
        _logger = logger;
    }

    public SystemPowerPlanInfo GetSystemPowerPlanInfo()
    {
        var (planName, planGuid) = GetActivePowerPlan();
        return new SystemPowerPlanInfo(
            ActivePowerPlanName: planName,
            ActivePowerPlanGuid: planGuid,
            SleepStateSummary: GetSleepSummary()
        );
    }

    private (string Name, string Guid) GetActivePowerPlan()
    {
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = "/getactivescheme",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true
            });
            var output = proc?.StandardOutput.ReadToEnd()?.Trim() ?? "";
            proc?.WaitForExit(3000);
            var start = output.IndexOf("GUID:", StringComparison.OrdinalIgnoreCase);
            if (start >= 0)
            {
                var rest = output[(start + 5)..].Trim();
                var parts = rest.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                var guid = parts.Length > 0 ? parts[0].Trim() : "Unknown";
                var name = parts.Length > 1 ? parts[1].Trim().Trim('(', ')') : "Balanced";
                return (name, guid);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn("Power", $"Failed reading active scheme: {ex.Message}");
        }
        return ("Unknown", "Unknown");
    }

    private string GetSleepSummary()
    {
        if (_cachedSleepSummary is not null) return _cachedSleepSummary;
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = "/a",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true
            });
            var output = proc?.StandardOutput.ReadToEnd() ?? "";
            proc?.WaitForExit(3000);
            if (output.Contains("S0 Low Power Idle", StringComparison.OrdinalIgnoreCase))
                _cachedSleepSummary = "Modern Standby (S0 Low Power Idle), Hibernate";
            else if (output.Contains("Standby (S3)", StringComparison.OrdinalIgnoreCase))
                _cachedSleepSummary = "Classic Sleep (S3)";
            else
                _cachedSleepSummary = "Standard Windows Power States";
        }
        catch
        {
            _cachedSleepSummary = "Unknown";
        }
        return _cachedSleepSummary;
    }
}
