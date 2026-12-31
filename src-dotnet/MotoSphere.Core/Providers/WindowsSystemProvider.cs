using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

public sealed class WindowsSystemProvider : ISystemProvider
{
    private readonly LocalAuditLogger _logger;
    private SystemOverview? _cachedStatic;
    private readonly object _lock = new();

    public WindowsSystemProvider(LocalAuditLogger logger)
    {
        _logger = logger;
    }

    public SystemOverview GetOverview()
    {
        lock (_lock)
        {
            if (_cachedStatic is null)
            {
                _cachedStatic = CollectStatic();
            }
            var drives = CollectDrives();
            return _cachedStatic with
            {
                Drives = drives,
                UptimeSeconds = Environment.TickCount64 / 1000L,
                CollectedAt = DateTimeOffset.Now
            };
        }
    }

    public void RefreshCache()
    {
        lock (_lock)
        {
            _cachedStatic = CollectStatic();
        }
    }

    private SystemOverview CollectStatic()
    {
        string manufacturer = "Unknown", model = "Unknown", family = "Unknown", sku = "Unknown";
        long totalRam = 0;
        QueryFirst("root\\cimv2", "SELECT Manufacturer, Model, SystemFamily, SystemSKUNumber, TotalPhysicalMemory FROM Win32_ComputerSystem", mo =>
        {
            manufacturer = SafeStr(mo["Manufacturer"]);
            model = SafeStr(mo["Model"]);
            family = SafeStr(mo["SystemFamily"]);
            sku = SafeStr(mo["SystemSKUNumber"]);
            totalRam = SafeLong(mo["TotalPhysicalMemory"]);
        });

        string bbMfg = "Unknown", bbProd = "Unknown";
        QueryFirst("root\\cimv2", "SELECT Manufacturer, Product FROM Win32_BaseBoard", mo =>
        {
            bbMfg = SafeStr(mo["Manufacturer"]);
            bbProd = SafeStr(mo["Product"]);
        });

        string biosMfg = "Unknown", biosVer = "Unknown", biosDate = "Unknown";
        QueryFirst("root\\cimv2", "SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS", mo =>
        {
            biosMfg = SafeStr(mo["Manufacturer"]);
            biosVer = SafeStr(mo["SMBIOSBIOSVersion"]);
            var rawDate = mo["ReleaseDate"]?.ToString();
            if (!string.IsNullOrWhiteSpace(rawDate))
            {
                try { biosDate = ManagementDateTimeConverter.ToDateTime(rawDate).ToString("yyyy-MM-dd"); }
                catch { biosDate = rawDate; }
            }
        });

        string cpuName = "Unknown";
        int cpuCores = 0, cpuLogical = Environment.ProcessorCount, cpuMaxMhz = 0;
        QueryFirst("root\\cimv2", "SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor", mo =>
        {
            cpuName = SafeStr(mo["Name"]);
            cpuCores = SafeInt(mo["NumberOfCores"]);
            cpuLogical = SafeInt(mo["NumberOfLogicalProcessors"], Environment.ProcessorCount);
            cpuMaxMhz = SafeInt(mo["MaxClockSpeed"]);
        });

        string gpuName = "Unknown", gpuDriver = "Unknown";
        QueryFirst("root\\cimv2", "SELECT Name, DriverVersion FROM Win32_VideoController", mo =>
        {
            gpuName = SafeStr(mo["Name"]);
            gpuDriver = SafeStr(mo["DriverVersion"]);
        });

        var ramModules = new List<MemoryModuleInfo>();
        QueryAll("root\\cimv2", "SELECT Manufacturer, PartNumber, Capacity, Speed, ConfiguredClockSpeed, DeviceLocator FROM Win32_PhysicalMemory", mo =>
        {
            ramModules.Add(new MemoryModuleInfo(
                SafeStr(mo["Manufacturer"]),
                SafeStr(mo["PartNumber"]),
                SafeLong(mo["Capacity"]),
                SafeInt(mo["Speed"]),
                SafeInt(mo["ConfiguredClockSpeed"]),
                SafeStr(mo["DeviceLocator"])
            ));
        });

        var disks = new List<PhysicalDiskInfo>();
        QueryAll("root\\Microsoft\\Windows\\Storage", "SELECT FriendlyName, MediaType, BusType, Size, HealthStatus, OperationalStatus FROM MSFT_PhysicalDisk", mo =>
        {
            var mediaType = MapMediaType(SafeInt(mo["MediaType"]));
            var busType = MapBusType(SafeInt(mo["BusType"]));
            var health = MapHealthStatus(SafeInt(mo["HealthStatus"]));
            var opStatus = mo["OperationalStatus"] is ushort[] arr && arr.Length > 0 ? MapOperationalStatus(arr[0]) : "Unknown";
            disks.Add(new PhysicalDiskInfo(
                SafeStr(mo["FriendlyName"]),
                mediaType,
                busType,
                SafeLong(mo["Size"]),
                health,
                opStatus
            ));
        });

        string osCaption = "Windows", osVer = Environment.OSVersion.Version.ToString(), osBuild = Environment.OSVersion.Version.Build.ToString(), osArch = RuntimeInformation.OSArchitecture.ToString();
        QueryFirst("root\\cimv2", "SELECT Caption, Version, BuildNumber, OSArchitecture FROM Win32_OperatingSystem", mo =>
        {
            osCaption = SafeStr(mo["Caption"]);
            osVer = SafeStr(mo["Version"]);
            osBuild = SafeStr(mo["BuildNumber"]);
            osArch = SafeStr(mo["OSArchitecture"]);
        });

        return new SystemOverview(
            Manufacturer: manufacturer,
            Model: model,
            SystemFamily: family,
            SystemSku: sku,
            BaseboardManufacturer: bbMfg,
            BaseboardProduct: bbProd,
            BiosManufacturer: biosMfg,
            BiosVersion: biosVer,
            BiosReleaseDate: biosDate,
            CpuName: cpuName,
            CpuCores: cpuCores,
            CpuLogicalProcessors: cpuLogical,
            CpuMaxClockMhz: cpuMaxMhz,
            GpuName: gpuName,
            GpuDriverVersion: gpuDriver,
            TotalRamBytes: totalRam,
            RamModules: ramModules,
            PhysicalDisks: disks,
            Drives: CollectDrives(),
            OsCaption: osCaption,
            OsVersion: osVer,
            OsBuild: osBuild,
            OsArchitecture: osArch,
            UptimeSeconds: Environment.TickCount64 / 1000L,
            IsElevated: IsRunningAsAdmin(),
            CollectedAt: DateTimeOffset.Now
        );
    }

    private IReadOnlyList<StorageDriveInfo> CollectDrives()
    {
        var list = new List<StorageDriveInfo>();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                var total = d.TotalSize;
                var free = d.AvailableFreeSpace;
                var used = Math.Max(0, total - free);
                var pct = total > 0 ? Math.Round(used * 100.0 / total, 1) : 0;
                list.Add(new StorageDriveInfo(d.Name, d.VolumeLabel, d.DriveFormat, total, free, used, pct));
            }
        }
        catch (Exception ex)
        {
            _logger.Error("System", "Failed to enumerate drives", ex);
        }
        return list;
    }

    private void QueryFirst(string ns, string wql, Action<ManagementObject> handle)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(ns, wql);
            foreach (var obj in searcher.Get())
            {
                using var mo = (ManagementObject)obj;
                handle(mo);
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.Warn("System", $"WMI query failed ({wql}): {ex.Message}");
        }
    }

    private void QueryAll(string ns, string wql, Action<ManagementObject> handle)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(ns, wql);
            foreach (var obj in searcher.Get())
            {
                using var mo = (ManagementObject)obj;
                handle(mo);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn("System", $"WMI query failed ({wql}): {ex.Message}");
        }
    }

    public static bool IsRunningAsAdmin()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private static string SafeStr(object? v) => v?.ToString()?.Trim() is { Length: > 0 } s ? s : "Unknown";
    private static int SafeInt(object? v, int fallback = 0) => v is null ? fallback : Convert.ToInt32(v);
    private static long SafeLong(object? v, long fallback = 0) => v is null ? fallback : Convert.ToInt64(v);

    private static string MapMediaType(int code) => code switch
    {
        3 => "HDD",
        4 => "SSD",
        5 => "SCM",
        _ => "Unknown"
    };

    private static string MapBusType(int code) => code switch
    {
        7 => "USB",
        11 => "SATA",
        17 => "NVMe",
        _ => "Other"
    };

    private static string MapHealthStatus(int code) => code switch
    {
        0 => "Healthy",
        1 => "Warning",
        2 => "Unhealthy",
        _ => "Unknown"
    };

    private static string MapOperationalStatus(ushort code) => code switch
    {
        2 => "OK",
        3 => "Degraded",
        5 => "Predictive Failure",
        6 => "Error",
        _ => "Unknown"
    };
}
