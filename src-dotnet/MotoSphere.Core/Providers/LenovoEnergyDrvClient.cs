using System.Runtime.InteropServices;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

/// <summary>
/// Safe, allow-listed client for the official signed Lenovo ACPI-Compliant Virtual Power Controller
/// driver (\\.\EnergyDrv / AcpiVpc.sys, ACPI\VPC2004\0).
/// Only uses verified GBMD/SBMC (battery conservation) and HALS/SALS (Fn Lock) protocol selectors.
/// </summary>
public sealed class LenovoEnergyDrvClient
{
    public const string DevicePath = @"\\.\EnergyDrv";

    // Verified VPC2004 IOCTLs (METHOD_BUFFERED, FILE_ANY_ACCESS)
    private const uint IoctlBatteryMode = 0x831020F8; // GBMD read / SBMC write
    private const uint IoctlFeatureFlags = 0x831020E8; // HALS read / SALS write

    // Verified GBMD/SBMC selectors & bits (matches Linux ideapad-laptop ACPI spec)
    private const uint BatteryReadSelector = 0xFF;
    private const uint BatteryConservationOn = 0x03;
    private const uint BatteryConservationOff = 0x05;
    private const uint GbmdConservationBit = 1u << 5;          // 0x00000020
    private const uint GbmdRapidChargeSupportedBit = 1u << 17; // 0x00020000

    // Verified HALS/SALS selectors & bits (matches Linux ideapad-laptop ACPI spec)
    private const uint HalsReadSelector = 0x02;
    private const uint SalsFnLockOn = 0x0E;
    private const uint SalsFnLockOff = 0x0F;
    private const uint HalsFnLockSupportedBit = 1u << 9;       // 0x00000200
    private const uint HalsFnLockStateBit = 1u << 10;          // 0x00000400

    private const uint GenericRead = 0x80000000;
    private const uint GenericReadWrite = 0xC0000000;
    private const uint FileShareReadWrite = 0x03;
    private const uint OpenExisting = 0x03;

    private readonly LocalAuditLogger _logger;

    public LenovoEnergyDrvClient(LocalAuditLogger logger)
    {
        _logger = logger;
    }

    public readonly record struct BatteryModeInfo(bool ConservationEnabled, bool RapidChargeSupported, uint RawBits);
    public readonly record struct FnLockInfo(bool Supported, bool Enabled, uint RawBits);

    public static BatteryModeInfo DecodeBatteryMode(uint raw) => new(
        ConservationEnabled: (raw & GbmdConservationBit) != 0,
        RapidChargeSupported: (raw & GbmdRapidChargeSupportedBit) != 0,
        RawBits: raw
    );

    public static FnLockInfo DecodeFnLock(uint raw) => new(
        Supported: (raw & HalsFnLockSupportedBit) != 0,
        Enabled: (raw & HalsFnLockStateBit) != 0,
        RawBits: raw
    );

    public bool IsDriverPresent()
    {
        var h = CreateFile(DevicePath, 0, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (h == new IntPtr(-1)) return false;
        CloseHandle(h);
        return true;
    }

    public bool TryReadBatteryMode(out BatteryModeInfo info, out string error)
    {
        info = default;
        if (!TryCallDword(IoctlBatteryMode, BatteryReadSelector, GenericRead, out var raw, out error))
            return false;
        info = DecodeBatteryMode(raw);
        return true;
    }

    public bool TrySetConservationMode(bool enabled, out BatteryModeInfo verified, out string error)
    {
        verified = default;
        uint selector = enabled ? BatteryConservationOn : BatteryConservationOff;
        if (!TryCallDword(IoctlBatteryMode, selector, GenericReadWrite, out _, out error))
        {
            _logger.Error("EnergyDrv", $"Failed setting Conservation Mode={enabled}: {error}");
            return false;
        }

        // Wait briefly for EC state update, then re-read actual hardware bitmask to verify.
        Thread.Sleep(250);
        if (!TryReadBatteryMode(out verified, out error))
            return false;

        if (verified.ConservationEnabled != enabled)
        {
            error = $"Firmware reported Conservation={(verified.ConservationEnabled ? "On" : "Off")} after attempting {(enabled ? "On" : "Off")}.";
            _logger.Warn("EnergyDrv", error);
            return false;
        }

        _logger.Info("EnergyDrv", $"Conservation Mode verified as {(enabled ? "ON (~80%)" : "OFF (No Limit)")} (raw=0x{verified.RawBits:X8})");
        return true;
    }

    public bool TryReadFnLock(out FnLockInfo info, out string error)
    {
        info = default;
        if (!TryCallDword(IoctlFeatureFlags, HalsReadSelector, GenericRead, out var raw, out error))
            return false;
        info = DecodeFnLock(raw);
        return true;
    }

    public bool TrySetFnLock(bool enabled, out FnLockInfo verified, out string error)
    {
        verified = default;
        uint selector = enabled ? SalsFnLockOn : SalsFnLockOff;
        if (!TryCallDword(IoctlFeatureFlags, selector, GenericReadWrite, out _, out error))
        {
            _logger.Error("EnergyDrv", $"Failed setting Fn Lock={enabled}: {error}");
            return false;
        }

        Thread.Sleep(200);
        if (!TryReadFnLock(out verified, out error))
            return false;

        if (verified.Enabled != enabled)
        {
            error = $"Firmware reported Fn Lock={(verified.Enabled ? "On" : "Off")} after attempting {(enabled ? "On" : "Off")}.";
            _logger.Warn("EnergyDrv", error);
            return false;
        }

        _logger.Info("EnergyDrv", $"Fn Lock verified as {(enabled ? "ON (F1-F12 Primary)" : "OFF (Hotkeys Primary)")} (raw=0x{verified.RawBits:X8})");
        return true;
    }

    private static bool TryCallDword(uint ioctl, uint arg, uint access, out uint result, out string error)
    {
        result = 0;
        error = string.Empty;
        var h = CreateFile(DevicePath, access, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (h == new IntPtr(-1))
        {
            int err = Marshal.GetLastWin32Error();
            error = err == 5
                ? "Access denied to Lenovo EnergyDrv driver."
                : $"Lenovo EnergyDrv driver unavailable (Win32 error {err}).";
            return false;
        }

        try
        {
            var inBuf = BitConverter.GetBytes(arg);
            var outBuf = new byte[4];
            bool ok = DeviceIoControl(h, ioctl, inBuf, 4, outBuf, 4, out _, IntPtr.Zero);
            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                error = $"Driver rejected control call 0x{ioctl:X8} (Win32 error {err}).";
                return false;
            }
            result = BitConverter.ToUInt32(outBuf, 0);
            return true;
        }
        finally
        {
            CloseHandle(h);
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        IntPtr hDevice,
        uint dwIoControlCode,
        byte[] lpInBuffer,
        uint nInBufferSize,
        byte[] lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);
}
