using System.Management;
using System.ServiceProcess;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

/// <summary>
/// Hardware capability & control provider for Motorola Moto Book 60 series (and future Motorola laptops).
/// Uses only the official signed Lenovo ACPI-Compliant Virtual Power Controller driver (\\.\EnergyDrv)
/// for verified Conservation Mode (~80% / No Limit) and Fn Lock read/write — NO raw EC writes and NO admin required.
/// </summary>
public sealed class MotorolaOemProvider : IOemProvider
{
    private readonly ISystemProvider _systemProvider;
    private readonly LocalAuditLogger _logger;
    private readonly LenovoEnergyDrvClient _energyDrv;
    private OemProfile? _cachedProfile;

    public MotorolaOemProvider(ISystemProvider systemProvider, LocalAuditLogger logger)
    {
        _systemProvider = systemProvider;
        _logger = logger;
        _energyDrv = new LenovoEnergyDrvClient(logger);
    }

    public OemProfile GetOemProfile()
    {
        if (_cachedProfile is not null) return _cachedProfile;

        var sys = _systemProvider.GetOverview();
        var services = DetectRelevantServices();
        var drivers = DetectRelevantDrivers();

        bool isMoto = sys.Manufacturer.Contains("MOTOROLA", StringComparison.OrdinalIgnoreCase) ||
                      sys.SystemFamily.Contains("motobook", StringComparison.OrdinalIgnoreCase);

        bool canReadBatteryMode = _energyDrv.TryReadBatteryMode(out _, out _);
        bool canReadFnLock = _energyDrv.TryReadFnLock(out var fnInfo, out _) && fnInfo.Supported;

        string matchedFamily = isMoto ? sys.SystemFamily : "Generic Windows Laptop";
        var notes = isMoto
            ? "Motorola Moto Book platform detected with signed Lenovo VPC driver (AcpiVpc.sys / \\\\.\\EnergyDrv). Conservation Mode (~80% / No Limit) and Fn Lock use verified driver interfaces with read-back verification — zero raw EC writes and no administrator rights needed."
            : "Non-Motorola laptop detected. OEM-specific controls enable automatically only if a compatible driver interface responds safely.";

        _cachedProfile = new OemProfile(
            IsMotorolaLaptop: isMoto,
            MatchedModelFamily: matchedFamily,
            Manufacturer: sys.Manufacturer,
            Model: sys.Model,
            BaseboardProduct: sys.BaseboardProduct,
            BiosVersion: sys.BiosVersion,
            DetectedServices: services,
            DetectedDrivers: drivers,
            ChargeLimitCapability: canReadBatteryMode ? CapabilityStatus.Supported : CapabilityStatus.Unsupported,
            FnLockCapability: canReadFnLock ? CapabilityStatus.Supported : CapabilityStatus.Unsupported,
            Notes: notes
        );

        return _cachedProfile;
    }

    public ChargeLimitState GetChargeLimitState()
    {
        if (!_energyDrv.TryReadBatteryMode(out var mode, out var err))
        {
            return new ChargeLimitState(
                Supported: false,
                Capability: _energyDrv.IsDriverPresent() ? CapabilityStatus.DetectedButInaccessible : CapabilityStatus.Unsupported,
                StatusLabel: _energyDrv.IsDriverPresent() ? "Access Restricted" : "Not Supported",
                Reason: string.IsNullOrWhiteSpace(err)
                    ? "Lenovo ACPI-Compliant Virtual Power Controller (\\\\.\\EnergyDrv) was not detected on this laptop."
                    : err,
                ConservationEnabled: false,
                RapidChargeSupported: false,
                ActiveMode: "Unknown",
                RawStatusHex: "Unavailable"
            );
        }

        return new ChargeLimitState(
            Supported: true,
            Capability: CapabilityStatus.Supported,
            StatusLabel: mode.ConservationEnabled ? "Conservation Mode Active (~80%)" : "No Limit Active (100%)",
            Reason: "Controlled safely via the signed Lenovo ACPI-Compliant Virtual Power Controller (AcpiVpc.sys / \\\\.\\EnergyDrv). Firmware caps charge around 80% when Conservation Mode is active.",
            ConservationEnabled: mode.ConservationEnabled,
            RapidChargeSupported: mode.RapidChargeSupported,
            ActiveMode: mode.ConservationEnabled ? "Conservation" : "NoLimit",
            RawStatusHex: $"0x{mode.RawBits:X8}"
        );
    }

    public OperationResult<ChargeLimitState> SetConservationMode(bool enabled)
    {
        if (!_energyDrv.TryReadBatteryMode(out _, out var readErr))
        {
            return OperationResult<ChargeLimitState>.Fail(
                OperationStatus.Unsupported,
                $"Cannot change charging mode: {readErr}",
                "ENERGYDRV_UNAVAILABLE",
                GetChargeLimitState()
            );
        }

        if (!_energyDrv.TrySetConservationMode(enabled, out _, out var writeErr))
        {
            return OperationResult<ChargeLimitState>.Fail(
                OperationStatus.Failed,
                writeErr,
                "VERIFY_FAILED",
                GetChargeLimitState()
            );
        }

        var verified = GetChargeLimitState();
        var msg = verified.ConservationEnabled
            ? "Conservation Mode enabled (~80% limit) and verified from firmware."
            : "No Limit mode enabled (charges to 100%) and verified from firmware.";
        return OperationResult<ChargeLimitState>.Success(verified, msg);
    }

    public KeyboardCapabilityState GetKeyboardCapabilities()
    {
        var profile = GetOemProfile();
        var fnDriver = profile.DetectedDrivers.FirstOrDefault(d => d.Contains("Fn and function keys", StringComparison.OrdinalIgnoreCase));
        string driverName = fnDriver ?? "Not Detected";
        string driverVer = "Unknown";
        if (fnDriver is not null && fnDriver.Contains('('))
        {
            var start = fnDriver.LastIndexOf('(');
            driverVer = fnDriver[(start + 1)..].TrimEnd(')');
        }

        string svcStatus = "Not Detected";
        try
        {
            using var sc = new ServiceController("LenovoFnAndFunctionKeys");
            svcStatus = sc.Status.ToString();
        }
        catch
        {
            // Service may not exist on other models.
        }

        if (_energyDrv.TryReadFnLock(out var fnInfo, out var err) && fnInfo.Supported)
        {
            return new KeyboardCapabilityState(
                FnLockSupported: true,
                FnLockEnabled: fnInfo.Enabled,
                FnLockCapability: CapabilityStatus.Supported,
                FnLockStatusLabel: fnInfo.Enabled ? "On (F1–F12 Primary)" : "Off (Media / Hotkeys Primary)",
                FnLockReason: "Controlled safely via the signed Lenovo ACPI-Compliant Virtual Power Controller (\\\\.\\EnergyDrv). Syncs directly with the Fn + Esc hardware toggle.",
                DetectedDriverName: driverName,
                DetectedDriverVersion: driverVer,
                DetectedServiceStatus: svcStatus,
                BiosHotkeyNote: "You can also press Fn + Esc on the keyboard or configure Hotkey Mode inside BIOS/UEFI."
            );
        }

        return new KeyboardCapabilityState(
            FnLockSupported: false,
            FnLockEnabled: false,
            FnLockCapability: fnDriver is not null ? CapabilityStatus.DetectedButInaccessible : CapabilityStatus.Unsupported,
            FnLockStatusLabel: fnDriver is not null ? "Unavailable" : "Not Supported",
            FnLockReason: !string.IsNullOrWhiteSpace(err)
                ? err
                : "This laptop firmware did not advertise Fn Lock support via the VPC driver.",
            DetectedDriverName: driverName,
            DetectedDriverVersion: driverVer,
            DetectedServiceStatus: svcStatus,
            BiosHotkeyNote: "Use Fn + Esc on the keyboard or Hotkey Mode inside BIOS/UEFI."
        );
    }

    public OperationResult<KeyboardCapabilityState> SetFnLock(bool enabled)
    {
        if (!_energyDrv.TryReadFnLock(out var cur, out var readErr) || !cur.Supported)
        {
            return OperationResult<KeyboardCapabilityState>.Fail(
                OperationStatus.Unsupported,
                string.IsNullOrWhiteSpace(readErr) ? "Fn Lock is not supported on this laptop." : readErr,
                "FNLOCK_UNSUPPORTED",
                GetKeyboardCapabilities()
            );
        }

        if (!_energyDrv.TrySetFnLock(enabled, out _, out var writeErr))
        {
            return OperationResult<KeyboardCapabilityState>.Fail(
                OperationStatus.Failed,
                writeErr,
                "VERIFY_FAILED",
                GetKeyboardCapabilities()
            );
        }

        var verified = GetKeyboardCapabilities();
        var msg = verified.FnLockEnabled
            ? "Fn Lock turned ON (F1–F12 act as primary keys) and verified."
            : "Fn Lock turned OFF (Media/Hotkeys act as primary keys) and verified.";
        return OperationResult<KeyboardCapabilityState>.Success(verified, msg);
    }

    private List<string> DetectRelevantServices()
    {
        var result = new List<string>();
        var targets = new[] { "LenovoFnAndFunctionKeys", "LenovoVantageService", "LITSSVC", "SmartConnect", "dptftcs" };
        foreach (var name in targets)
        {
            try
            {
                using var sc = new ServiceController(name);
                result.Add($"{sc.ServiceName} ({sc.Status})");
            }
            catch
            {
                // Absent on this device.
            }
        }
        return result;
    }

    private List<string> DetectRelevantDrivers()
    {
        var list = new List<string>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "root\\cimv2",
                "SELECT DeviceName, DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceName LIKE '%Lenovo%' OR DeviceName LIKE '%MOTOROLA%' OR DeviceName LIKE '%Smart Connect%' OR DeviceName LIKE '%Dynamic Tuning%'"
            );
            foreach (var obj in searcher.Get())
            {
                using var mo = (ManagementObject)obj;
                var name = mo["DeviceName"]?.ToString()?.Trim();
                var ver = mo["DriverVersion"]?.ToString()?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(name))
                {
                    list.Add(string.IsNullOrEmpty(ver) ? name : $"{name} ({ver})");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warn("OEM", $"Driver discovery failed: {ex.Message}");
        }
        return list.Distinct().OrderBy(s => s).ToList();
    }
}
