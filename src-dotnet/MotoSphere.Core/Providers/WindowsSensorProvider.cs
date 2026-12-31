using System.Management;
using System.Runtime.InteropServices;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

/// <summary>
/// Lightweight non-admin sensor provider reporting RAM utilization and ACPI thermal zone temperature.
/// CPU and GPU utilization/core-temperature monitoring were removed per user request.
/// </summary>
public sealed class WindowsSensorProvider : ISensorProvider
{
    private readonly LocalAuditLogger _logger;
    private DateTimeOffset _lastThermalCheck = DateTimeOffset.MinValue;
    private (MetricValue<double> Temp, string Zone) _cachedThermal =
        (MetricValue<double>.Unavailable("Initializing...", "WMI ThermalZone"), "Unknown");

    public WindowsSensorProvider(LocalAuditLogger logger)
    {
        _logger = logger;
    }

    public LiveSensorsSnapshot GetSnapshot()
    {
        var (ramPct, ramUsed, ramTotal) = ReadRamUtilization();
        var (acpiTemp, zoneName) = ReadAcpiThermalZone();

        return new LiveSensorsSnapshot(
            RamUtilizationPercent: ramPct,
            RamUsedBytes: ramUsed,
            RamTotalBytes: ramTotal,
            AcpiThermalZoneCelsius: acpiTemp,
            AcpiThermalZoneName: zoneName,
            CollectedAt: DateTimeOffset.Now
        );
    }

    private static (MetricValue<double> Pct, long Used, long Total) ReadRamUtilization()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref mem) || mem.ullTotalPhys == 0)
        {
            return (MetricValue<double>.Unavailable("Unavailable", "Win32 GlobalMemoryStatusEx"), 0, 0);
        }

        long total = (long)mem.ullTotalPhys;
        long avail = (long)mem.ullAvailPhys;
        long used = Math.Max(0, total - avail);
        double pct = Math.Round(used * 100.0 / total, 1);
        return (MetricValue<double>.Ok(pct, "Win32 GlobalMemoryStatusEx"), used, total);
    }

    private (MetricValue<double> Temp, string Zone) ReadAcpiThermalZone()
    {
        if ((DateTimeOffset.Now - _lastThermalCheck).TotalSeconds < 4)
        {
            return _cachedThermal;
        }
        _lastThermalCheck = DateTimeOffset.Now;

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "root\\cimv2",
                "SELECT Name, Temperature, HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"
            );
            foreach (var obj in searcher.Get())
            {
                using var mo = (ManagementObject)obj;
                var name = mo["Name"]?.ToString()?.Trim() ?? "ACPI Zone";
                double celsius;
                if (mo["HighPrecisionTemperature"] is not null && Convert.ToDouble(mo["HighPrecisionTemperature"]) is > 2000 and < 4500)
                {
                    celsius = Convert.ToDouble(mo["HighPrecisionTemperature"]) / 10.0 - 273.15;
                }
                else if (mo["Temperature"] is not null && Convert.ToDouble(mo["Temperature"]) is > 200 and < 450)
                {
                    celsius = Convert.ToDouble(mo["Temperature"]) - 273.15;
                }
                else
                {
                    continue;
                }
                _cachedThermal = (MetricValue<double>.Ok(Math.Round(celsius, 1), "WMI ThermalZoneInformation"), name);
                return _cachedThermal;
            }
            _cachedThermal = (MetricValue<double>.Unavailable("Not Available", "WMI ThermalZoneInformation"), "None");
        }
        catch (Exception ex)
        {
            _logger.Warn("Sensors", $"Thermal zone query unavailable: {ex.Message}");
            _cachedThermal = (MetricValue<double>.Unavailable("Access Restricted", "WMI ThermalZoneInformation"), "None");
        }
        return _cachedThermal;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
}
