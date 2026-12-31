using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

public sealed class WindowsBatteryProvider : IBatteryProvider
{
    private const uint DIGCF_PRESENT = 0x02;
    private const uint DIGCF_DEVICEINTERFACE = 0x10;
    private const uint GENERIC_READ_WRITE = 0xC0000000;
    private const uint FILE_SHARE_READ_WRITE = 0x03;
    private const uint OPEN_EXISTING = 0x03;
    private const uint IOCTL_BATTERY_QUERY_TAG = 0x294040;
    private const uint IOCTL_BATTERY_QUERY_INFORMATION = 0x294044;
    private const uint IOCTL_BATTERY_QUERY_STATUS = 0x29404C;

    private const uint BATTERY_POWER_ON_LINE = 0x00000001;
    private const uint BATTERY_DISCHARGING = 0x00000002;
    private const uint BATTERY_CHARGING = 0x00000004;
    private const uint BATTERY_CRITICAL = 0x00000008;
    private const uint BATTERY_UNKNOWN_CAPACITY = 0xFFFFFFFF;
    private const uint BATTERY_UNKNOWN_VOLTAGE = 0xFFFFFFFF;
    private const uint BATTERY_UNKNOWN_TIME = 0xFFFFFFFF;
    private const int BATTERY_UNKNOWN_RATE = unchecked((int)0x80000000);

    private static readonly Guid GuidDevClassBattery = new(0x72631e54, 0x78a4, 0x11d0, 0xbc, 0xf7, 0x00, 0xaa, 0x00, 0xb7, 0xb3, 0x2a);

    private readonly LocalAuditLogger _logger;
    private readonly object _rateSampleLock = new();
    private readonly List<CapacitySample> _capacitySamples = new();
    private string _cachedMfg = "Unknown";
    private string _cachedSerial = "Unknown";
    private string _cachedId = "Unknown";
    private bool _metadataAttempted;

    public readonly record struct CapacitySample(DateTimeOffset Timestamp, int RemainingMwh, bool IsCharging, bool IsDischarging);
    public readonly record struct ResolvedRate(
        int? RateMw,
        double? RateWatts,
        bool IsEstimated,
        string SourceLabel,
        string DisplayText
    );

    public WindowsBatteryProvider(LocalAuditLogger logger)
    {
        _logger = logger;
    }

    public BatteryTelemetry GetTelemetry()
    {
        try
        {
            var path = FindFirstBatteryDevicePath();
            if (path is null)
            {
                return NotPresent("No Battery Detected", "Win32 SetupAPI");
            }

            var hBat = CreateFile(path, GENERIC_READ_WRITE, FILE_SHARE_READ_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (hBat == new IntPtr(-1))
            {
                var err = Marshal.GetLastWin32Error();
                _logger.Warn("Battery", $"CreateFile failed with Win32 error {err}");
                return NotPresent($"Access Restricted (Error {err})", "Win32 Battery IOCTL");
            }

            try
            {
                if (!QueryTag(hBat, out uint tag) || tag == 0)
                {
                    return NotPresent("Battery Tag Unavailable", "Win32 Battery IOCTL");
                }

                var infoOk = QueryBatteryInfo(hBat, tag, out var info);
                var statusOk = QueryBatteryStatus(hBat, tag, out var status);
                var estOk = QueryEstimatedTimeSeconds(hBat, tag, out uint estSec);
                var temp = QueryTemperature(hBat, tag);
                var deviceName = QueryStringInfo(hBat, tag, 4) ?? _cachedId; // BatteryDeviceName = 4
                var mfgName = QueryStringInfo(hBat, tag, 6); // BatteryManufactureName = 6
                var serial = QueryStringInfo(hBat, tag, 8); // BatterySerialNumber = 8

                if (string.IsNullOrWhiteSpace(mfgName) || string.IsNullOrWhiteSpace(serial))
                {
                    EnsureReportMetadata();
                }

                var id = !string.IsNullOrWhiteSpace(deviceName) && deviceName != "Unknown" ? deviceName : _cachedId;
                var mfg = !string.IsNullOrWhiteSpace(mfgName) ? mfgName : _cachedMfg;
                var ser = !string.IsNullOrWhiteSpace(serial) ? serial : _cachedSerial;

                int? designCap = infoOk && info.DesignedCapacity > 0 && info.DesignedCapacity != BATTERY_UNKNOWN_CAPACITY
                    ? (int)info.DesignedCapacity : null;
                int? fullCap = infoOk && info.FullChargedCapacity > 0 && info.FullChargedCapacity != BATTERY_UNKNOWN_CAPACITY
                    ? (int)info.FullChargedCapacity : null;
                int? remCap = statusOk && status.Capacity != BATTERY_UNKNOWN_CAPACITY
                    ? (int)status.Capacity : null;
                int? cycles = infoOk && info.CycleCount > 0 ? (int)info.CycleCount : null;
                int? voltageMv = statusOk && status.Voltage != BATTERY_UNKNOWN_VOLTAGE && status.Voltage > 0
                    ? (int)status.Voltage : null;

                bool acOnline = statusOk && (status.PowerState & BATTERY_POWER_ON_LINE) != 0;
                bool isCharging = statusOk && (status.PowerState & BATTERY_CHARGING) != 0;
                bool isDischarging = statusOk && (status.PowerState & BATTERY_DISCHARGING) != 0;
                bool isCritical = statusOk && (status.PowerState & BATTERY_CRITICAL) != 0;

                // Resolve signed battery rate in mW/W with honest unknown/estimated fallback (never fake 0 W).
                var now = DateTimeOffset.Now;
                CapacitySample? baseline = null;
                if (remCap.HasValue)
                {
                    lock (_rateSampleLock)
                    {
                        baseline = SelectEstimationBaseline(_capacitySamples, now, isCharging, isDischarging, remCap.Value);
                        _capacitySamples.Add(new CapacitySample(now, remCap.Value, isCharging, isDischarging));
                        if (_capacitySamples.Count > 120)
                        {
                            _capacitySamples.RemoveAt(0);
                        }
                    }
                }

                var rate = ResolvePowerRate(
                    statusOk: statusOk,
                    rawRateMw: statusOk ? status.Rate : BATTERY_UNKNOWN_RATE,
                    isCharging: isCharging,
                    isDischarging: isDischarging,
                    isAcOnline: acOnline,
                    remainingMwh: remCap,
                    now: now,
                    previousSample: baseline
                );

                int? signedRateMw = rate.RateMw;
                double? rateWatts = rate.RateWatts;
                // Compute derived current (A) only from verified non-estimated wattage and valid voltage.
                double? derivedCurrentA = (!rate.IsEstimated && signedRateMw.HasValue && voltageMv.HasValue && voltageMv.Value > 0)
                    ? Math.Round((signedRateMw.Value / 1000.0) / (voltageMv.Value / 1000.0), 2)
                    : null;

                double chargePct = (remCap.HasValue && fullCap.HasValue && fullCap.Value > 0)
                    ? Math.Clamp(Math.Round(remCap.Value * 100.0 / fullCap.Value, 1), 0, 100)
                    : 0;

                double? healthPct = (fullCap.HasValue && designCap.HasValue && designCap.Value > 0)
                    ? Math.Round(fullCap.Value * 100.0 / designCap.Value, 2)
                    : null;
                double? wearPct = healthPct.HasValue ? Math.Max(0, Math.Round(100.0 - healthPct.Value, 2)) : null;

                string chargingState = ResolveChargingState(acOnline, isCharging, isDischarging, chargePct);

                int? estMin = null;
                string estLabel = acOnline && !isCharging ? "Plugged In (Idle)" : "Not Available";
                if (estOk && estSec != BATTERY_UNKNOWN_TIME && estSec > 0 && estSec < 864000)
                {
                    estMin = (int)Math.Round(estSec / 60.0);
                    int h = estMin.Value / 60;
                    int m = estMin.Value % 60;
                    estLabel = h > 0 ? $"{h}h {m}m" : $"{m}m";
                }
                else if (isCharging && rateWatts is > 0.5 && remCap.HasValue && fullCap.HasValue && fullCap.Value > remCap.Value)
                {
                    // Estimate only when actively charging with real positive wattage.
                    double hoursLeft = (fullCap.Value - remCap.Value) / (rateWatts.Value * 1000.0);
                    if (hoursLeft > 0 && hoursLeft < 24)
                    {
                        estMin = (int)Math.Round(hoursLeft * 60);
                        estLabel = $"~{estMin.Value / 60}h {estMin.Value % 60}m to full";
                    }
                }

                string chemistry = infoOk ? DecodeChemistry(info.Chemistry) : "Unknown";

                return new BatteryTelemetry(
                    Present: true,
                    StatusLabel: "OK",
                    DeviceId: id,
                    Manufacturer: mfg,
                    SerialNumber: ser,
                    Chemistry: chemistry,
                    ChargePercent: chargePct,
                    ChargingState: chargingState,
                    IsAcOnline: acOnline,
                    IsCharging: isCharging,
                    IsDischarging: isDischarging,
                    IsCritical: isCritical,
                    DesignCapacityMwh: designCap,
                    FullChargeCapacityMwh: fullCap,
                    RemainingCapacityMwh: remCap,
                    HealthPercent: healthPct,
                    WearPercent: wearPct,
                    CycleCount: cycles,
                    VoltageMv: voltageMv,
                    RateMw: signedRateMw,
                    RateWatts: rateWatts,
                    DerivedCurrentAmps: derivedCurrentA,
                    EstimatedMinutesRemaining: estMin,
                    EstimatedTimeLabel: estLabel,
                    TemperatureCelsius: temp,
                    DataSource: "Win32 IOCTL_BATTERY_*",
                    CollectedAt: now,
                    RateIsEstimated: rate.IsEstimated,
                    RateSourceLabel: rate.SourceLabel,
                    RateDisplayText: rate.DisplayText
                );
            }
            finally
            {
                CloseHandle(hBat);
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Battery", "Unexpected battery read error", ex);
            return NotPresent($"Read Error: {ex.Message}", "Win32 Battery IOCTL");
        }
    }

    public static (double? HealthPercent, double? WearPercent) CalculateHealth(int? designMwh, int? fullMwh)
    {
        if (!designMwh.HasValue || !fullMwh.HasValue || designMwh.Value <= 0 || fullMwh.Value < 0)
            return (null, null);
        var health = Math.Round(fullMwh.Value * 100.0 / designMwh.Value, 2);
        var wear = Math.Max(0, Math.Round(100.0 - health, 2));
        return (health, wear);
    }

    public static CapacitySample? SelectEstimationBaseline(
        IReadOnlyList<CapacitySample> samples,
        DateTimeOffset now,
        bool isCharging,
        bool isDischarging,
        int currentRemainingMwh)
    {
        for (int i = samples.Count - 1; i >= 0; i--)
        {
            var s = samples[i];
            if (s.IsCharging != isCharging || s.IsDischarging != isDischarging)
                continue;
            double dt = (now - s.Timestamp).TotalSeconds;
            if (dt < 15.0 || dt > 600.0)
                continue;
            if (s.RemainingMwh != currentRemainingMwh)
                return s;
        }
        return null;
    }

    public static ResolvedRate ResolvePowerRate(
        bool statusOk,
        int rawRateMw,
        bool isCharging,
        bool isDischarging,
        bool isAcOnline,
        int? remainingMwh,
        DateTimeOffset now,
        CapacitySample? previousSample = null)
    {
        if (statusOk && rawRateMw != BATTERY_UNKNOWN_RATE && rawRateMw != 0)
        {
            // Microsoft BATTERY_STATUS.Rate is signed LONG (mW): + charging, - discharging.
            // Guard against ACPI drivers that report a positive magnitude while BATTERY_DISCHARGING is set.
            int signedMw = rawRateMw;
            if (isDischarging && signedMw > 0) signedMw = -signedMw;
            else if (isCharging && signedMw < 0) signedMw = Math.Abs(signedMw);

            double watts = Math.Round(signedMw / 1000.0, 2);
            return new ResolvedRate(signedMw, watts, false, "Hardware Rate", FormatSignedRateText(watts));
        }

        // Truly idle / holding on AC (e.g., Full or Conservation Mode cap reached).
        if (statusOk && rawRateMw == 0 && isAcOnline && !isCharging && !isDischarging)
        {
            return new ResolvedRate(0, 0.0, false, "Idle (Holding on AC)", "0.00 W");
        }

        // Fallback estimate ONLY from reliable successive capacity readings with valid delta and time span.
        if ((isCharging || isDischarging) && remainingMwh.HasValue && previousSample.HasValue)
        {
            var prev = previousSample.Value;
            double dtHours = (now - prev.Timestamp).TotalHours;
            double dtSeconds = (now - prev.Timestamp).TotalSeconds;
            if (prev.IsCharging == isCharging && prev.IsDischarging == isDischarging && dtSeconds >= 15.0 && dtSeconds <= 600.0 && dtHours > 0)
            {
                int deltaMwh = remainingMwh.Value - prev.RemainingMwh;
                bool directionValid = (isCharging && deltaMwh > 0) || (isDischarging && deltaMwh < 0);
                if (directionValid)
                {
                    double estMw = deltaMwh / dtHours;
                    double estWatts = Math.Round(estMw / 1000.0, 2);
                    if (Math.Abs(estWatts) >= 0.1 && Math.Abs(estWatts) <= 120.0)
                    {
                        string label = isCharging ? "Estimated Charging Rate" : "Estimated Discharging Rate";
                        return new ResolvedRate((int)Math.Round(estMw), estWatts, true, label, FormatSignedRateText(estWatts));
                    }
                }
            }
        }

        return new ResolvedRate(null, null, false, "Rate Unavailable", "Rate Unavailable");
    }

    public static string FormatSignedRateText(double watts)
    {
        if (watts > 0) return $"+ {watts:F2} W";
        if (watts < 0) return $"- {Math.Abs(watts):F2} W";
        return "0.00 W";
    }

    public static string ResolveChargingState(bool acOnline, bool isCharging, bool isDischarging, double chargePct)
    {
        if (isCharging) return "Charging";
        if (isDischarging) return "Discharging";
        if (acOnline && chargePct >= 99) return "Full";
        if (acOnline) return "Not Charging";
        return "Discharging";
    }

    private void EnsureReportMetadata()
    {
        if (_metadataAttempted) return;
        _metadataAttempted = true;
        var tempXml = Path.Combine(Path.GetTempPath(), $"motosphere-bat-{Guid.NewGuid():N}.xml");
        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = $"/batteryreport /xml /output \"{tempXml}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            proc?.WaitForExit(5000);
            if (File.Exists(tempXml))
            {
                var doc = XDocument.Load(tempXml);
                var ns = doc.Root?.GetDefaultNamespace() ?? XNamespace.None;
                var bat = doc.Descendants(ns + "Battery").FirstOrDefault();
                if (bat is not null)
                {
                    _cachedId = bat.Element(ns + "Id")?.Value?.Trim() is { Length: > 0 } id ? id : _cachedId;
                    _cachedMfg = bat.Element(ns + "Manufacturer")?.Value?.Trim() is { Length: > 0 } mfg ? mfg : _cachedMfg;
                    _cachedSerial = bat.Element(ns + "SerialNumber")?.Value?.Trim() is { Length: > 0 } ser ? ser : _cachedSerial;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warn("Battery", $"powercfg batteryreport metadata fallback failed: {ex.Message}");
        }
        finally
        {
            try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { /* ignore */ }
        }
    }

    private static BatteryTelemetry NotPresent(string label, string source) => new(
        Present: false,
        StatusLabel: label,
        DeviceId: "Not Detected",
        Manufacturer: "Unknown",
        SerialNumber: "Unknown",
        Chemistry: "Unknown",
        ChargePercent: 0,
        ChargingState: "Unavailable",
        IsAcOnline: false,
        IsCharging: false,
        IsDischarging: false,
        IsCritical: false,
        DesignCapacityMwh: null,
        FullChargeCapacityMwh: null,
        RemainingCapacityMwh: null,
        HealthPercent: null,
        WearPercent: null,
        CycleCount: null,
        VoltageMv: null,
        RateMw: null,
        RateWatts: null,
        DerivedCurrentAmps: null,
        EstimatedMinutesRemaining: null,
        EstimatedTimeLabel: "Not Available",
        TemperatureCelsius: MetricValue<double>.Unavailable("Not Reported by Firmware", source),
        DataSource: source,
        CollectedAt: DateTimeOffset.Now,
        RateIsEstimated: false,
        RateSourceLabel: "Rate Unavailable",
        RateDisplayText: "Rate Unavailable"
    );

    private static string? FindFirstBatteryDevicePath()
    {
        var guid = GuidDevClassBattery;
        var hDev = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (hDev == new IntPtr(-1)) return null;
        try
        {
            var did = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
            if (!SetupDiEnumDeviceInterfaces(hDev, IntPtr.Zero, ref guid, 0, ref did)) return null;
            SetupDiGetDeviceInterfaceDetail(hDev, ref did, IntPtr.Zero, 0, out uint req, IntPtr.Zero);
            if (req == 0) return null;
            var detail = Marshal.AllocHGlobal((int)req);
            try
            {
                Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                if (!SetupDiGetDeviceInterfaceDetail(hDev, ref did, detail, req, out _, IntPtr.Zero)) return null;
                return Marshal.PtrToStringAuto(IntPtr.Add(detail, 4));
            }
            finally
            {
                Marshal.FreeHGlobal(detail);
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(hDev);
        }
    }

    private static bool QueryTag(IntPtr hBat, out uint tag)
    {
        tag = 0;
        var pWait = Marshal.AllocHGlobal(4);
        var pTag = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.WriteInt32(pWait, 0);
            var ok = DeviceIoControl(hBat, IOCTL_BATTERY_QUERY_TAG, pWait, 4, pTag, 4, out _, IntPtr.Zero);
            if (ok) tag = (uint)Marshal.ReadInt32(pTag);
            return ok;
        }
        finally
        {
            Marshal.FreeHGlobal(pWait);
            Marshal.FreeHGlobal(pTag);
        }
    }

    private static bool QueryBatteryInfo(IntPtr hBat, uint tag, out BATTERY_INFORMATION info)
    {
        info = default;
        var bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = 0 };
        var pBqi = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_QUERY_INFORMATION>());
        var pOut = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_INFORMATION>());
        try
        {
            Marshal.StructureToPtr(bqi, pBqi, false);
            var ok = DeviceIoControl(hBat, IOCTL_BATTERY_QUERY_INFORMATION, pBqi, (uint)Marshal.SizeOf<BATTERY_QUERY_INFORMATION>(),
                pOut, (uint)Marshal.SizeOf<BATTERY_INFORMATION>(), out _, IntPtr.Zero);
            if (ok) info = Marshal.PtrToStructure<BATTERY_INFORMATION>(pOut);
            return ok;
        }
        finally
        {
            Marshal.FreeHGlobal(pBqi);
            Marshal.FreeHGlobal(pOut);
        }
    }

    private static bool QueryBatteryStatus(IntPtr hBat, uint tag, out BATTERY_STATUS status)
    {
        status = default;
        var bws = new BATTERY_WAIT_STATUS { BatteryTag = tag };
        var pBws = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_WAIT_STATUS>());
        var pOut = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_STATUS>());
        try
        {
            Marshal.StructureToPtr(bws, pBws, false);
            var ok = DeviceIoControl(hBat, IOCTL_BATTERY_QUERY_STATUS, pBws, (uint)Marshal.SizeOf<BATTERY_WAIT_STATUS>(),
                pOut, (uint)Marshal.SizeOf<BATTERY_STATUS>(), out _, IntPtr.Zero);
            if (ok) status = Marshal.PtrToStructure<BATTERY_STATUS>(pOut);
            return ok;
        }
        finally
        {
            Marshal.FreeHGlobal(pBws);
            Marshal.FreeHGlobal(pOut);
        }
    }

    private static bool QueryEstimatedTimeSeconds(IntPtr hBat, uint tag, out uint seconds)
    {
        seconds = BATTERY_UNKNOWN_TIME;
        var bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = 3 };
        var pBqi = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_QUERY_INFORMATION>());
        var pOut = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.StructureToPtr(bqi, pBqi, false);
            var ok = DeviceIoControl(hBat, IOCTL_BATTERY_QUERY_INFORMATION, pBqi, (uint)Marshal.SizeOf<BATTERY_QUERY_INFORMATION>(),
                pOut, 4, out _, IntPtr.Zero);
            if (ok) seconds = (uint)Marshal.ReadInt32(pOut);
            return ok;
        }
        finally
        {
            Marshal.FreeHGlobal(pBqi);
            Marshal.FreeHGlobal(pOut);
        }
    }

    private static MetricValue<double> QueryTemperature(IntPtr hBat, uint tag)
    {
        var bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = 2 };
        var pBqi = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_QUERY_INFORMATION>());
        var pOut = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.StructureToPtr(bqi, pBqi, false);
            var ok = DeviceIoControl(hBat, IOCTL_BATTERY_QUERY_INFORMATION, pBqi, (uint)Marshal.SizeOf<BATTERY_QUERY_INFORMATION>(),
                pOut, 4, out _, IntPtr.Zero);
            if (!ok)
            {
                return MetricValue<double>.Unavailable("Not Reported by Firmware", "IOCTL_BATTERY_QUERY_INFORMATION");
            }
            uint tenthsKelvin = (uint)Marshal.ReadInt32(pOut);
            if (tenthsKelvin == 0 || tenthsKelvin == uint.MaxValue)
            {
                return MetricValue<double>.Unavailable("Not Reported by Firmware", "IOCTL_BATTERY_QUERY_INFORMATION");
            }
            double celsius = Math.Round(tenthsKelvin / 10.0 - 273.15, 1);
            if (celsius < -20 || celsius > 120)
            {
                return MetricValue<double>.Unavailable("Invalid Sensor Value", "IOCTL_BATTERY_QUERY_INFORMATION");
            }
            return MetricValue<double>.Ok(celsius, "IOCTL_BATTERY_QUERY_INFORMATION");
        }
        finally
        {
            Marshal.FreeHGlobal(pBqi);
            Marshal.FreeHGlobal(pOut);
        }
    }

    private static string? QueryStringInfo(IntPtr hBat, uint tag, int level)
    {
        var bqi = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = level };
        var pBqi = Marshal.AllocHGlobal(Marshal.SizeOf<BATTERY_QUERY_INFORMATION>());
        var pOut = Marshal.AllocHGlobal(512);
        try
        {
            Marshal.StructureToPtr(bqi, pBqi, false);
            var ok = DeviceIoControl(hBat, IOCTL_BATTERY_QUERY_INFORMATION, pBqi, (uint)Marshal.SizeOf<BATTERY_QUERY_INFORMATION>(),
                pOut, 512, out uint bytesRet, IntPtr.Zero);
            if (!ok || bytesRet < 2) return null;
            return Marshal.PtrToStringUni(pOut)?.Trim();
        }
        finally
        {
            Marshal.FreeHGlobal(pBqi);
            Marshal.FreeHGlobal(pOut);
        }
    }

    private static string DecodeChemistry(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0) return "Unknown";
        var s = Encoding.ASCII.GetString(bytes).TrimEnd('\0', ' ');
        return s switch
        {
            "LiP" => "Lithium Polymer (LiP)",
            "LION" => "Lithium-Ion (Li-Ion)",
            "Li-I" => "Lithium-Ion",
            _ when s.Length > 0 => s,
            _ => "Unknown"
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_QUERY_INFORMATION
    {
        public uint BatteryTag;
        public int InformationLevel;
        public int AtRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_INFORMATION
    {
        public uint Capabilities;
        public byte Technology;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)] public byte[] Reserved;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public byte[] Chemistry;
        public uint DesignedCapacity;
        public uint FullChargedCapacity;
        public uint DefaultAlert1;
        public uint DefaultAlert2;
        public uint CriticalBias;
        public uint CycleCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_WAIT_STATUS
    {
        public uint BatteryTag;
        public uint Timeout;
        public uint PowerState;
        public uint LowCapacity;
        public uint HighCapacity;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_STATUS
    {
        public uint PowerState;
        public uint Capacity;
        public uint Voltage;
        public int Rate;
    }

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize, out uint requiredSize, IntPtr deviceInfoData);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize, IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}
