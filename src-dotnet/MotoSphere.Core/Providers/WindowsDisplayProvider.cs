using System.Runtime.InteropServices;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

public sealed class WindowsDisplayProvider : IDisplayProvider
{
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const uint CDS_UPDATEREGISTRY = 0x00000001;
    private const uint CDS_TEST = 0x00000002;
    private const int DISP_CHANGE_SUCCESSFUL = 0;

    private const uint QDC_ONLY_ACTIVE_PATHS = 2;
    private const int DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;
    private const int DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO = 9;
    private const int DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE = 10;
    private const int DISPLAYCONFIG_DEVICE_INFO_GET_DPI_SCALE = -3;
    private const int DISPLAYCONFIG_DEVICE_INFO_SET_DPI_SCALE = -4;

    // Relative scale steps used by Windows Settings around the recommended DPI scale.
    private static readonly int[] WindowsScalePercents = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

    private readonly LocalAuditLogger _logger;

    public WindowsDisplayProvider(LocalAuditLogger logger)
    {
        _logger = logger;
    }

    public DisplayState GetDisplayState()
    {
        var deviceName = GetPrimaryDisplayDeviceName();
        if (deviceName is null)
        {
            return Empty("Primary display device not found.");
        }

        var current = new DEVMODEW { dmSize = (ushort)Marshal.SizeOf<DEVMODEW>() };
        if (!EnumDisplaySettingsW(deviceName, ENUM_CURRENT_SETTINGS, ref current))
        {
            return Empty($"Failed to read current display mode for {deviceName}.");
        }

        var modes = EnumerateModes(deviceName, current.dmBitsPerPel);

        bool hdrSupported = false, hdrEnabled = false, hdrForceDisabled = false;
        uint bpc = 8;
        string hdrStatus = "Not Supported by Display";
        CapabilityStatus hdrCap = CapabilityStatus.Unsupported;
        string monitorName = "Built-in Display";
        string monitorId = deviceName;

        bool scalingSupported = false;
        int currentScale = 100;
        var supportedScales = new List<int>();

        if (TryGetPrimaryPath(out var path))
        {
            // Monitor friendly name & device path
            var targetName = new DISPLAYCONFIG_TARGET_DEVICE_NAME
            {
                header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                    size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                    adapterId = path.targetInfo.adapterId,
                    id = path.targetInfo.id
                }
            };
            if (DisplayConfigGetDeviceInfo(ref targetName) == 0)
            {
                if (!string.IsNullOrWhiteSpace(targetName.monitorFriendlyDeviceName))
                    monitorName = targetName.monitorFriendlyDeviceName;
                if (!string.IsNullOrWhiteSpace(targetName.monitorDevicePath))
                    monitorId = targetName.monitorDevicePath;
            }

            // HDR info
            var aci = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
            {
                header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO,
                    size = (uint)Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(),
                    adapterId = path.targetInfo.adapterId,
                    id = path.targetInfo.id
                }
            };
            if (DisplayConfigGetDeviceInfo(ref aci) == 0)
            {
                hdrSupported = (aci.value & 1u) != 0;
                hdrEnabled = (aci.value & 2u) != 0;
                hdrForceDisabled = (aci.value & 8u) != 0;
                bpc = aci.bitsPerColorChannel;
                if (hdrSupported && !hdrForceDisabled)
                {
                    hdrCap = CapabilityStatus.Supported;
                    hdrStatus = hdrEnabled ? "HDR Active" : "HDR Ready (Off)";
                }
                else if (hdrForceDisabled)
                {
                    hdrCap = CapabilityStatus.SupportedWithLimitations;
                    hdrStatus = "HDR Disabled by Windows Policy";
                }
            }
            else
            {
                hdrCap = CapabilityStatus.Unavailable;
                hdrStatus = "HDR Query Unavailable";
            }

            // DPI scaling info
            var dpi = new DISPLAYCONFIG_SOURCE_DPI_SCALE_GET
            {
                header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = DISPLAYCONFIG_DEVICE_INFO_GET_DPI_SCALE,
                    size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DPI_SCALE_GET>(),
                    adapterId = path.sourceInfo.adapterId,
                    id = path.sourceInfo.id
                }
            };
            if (DisplayConfigGetDeviceInfo(ref dpi) == 0)
            {
                int recIndex = -dpi.minScaleRel;
                if (recIndex >= 0 && recIndex < WindowsScalePercents.Length)
                {
                    scalingSupported = true;
                    int curIdx = Math.Clamp(recIndex + dpi.curScaleRel, 0, WindowsScalePercents.Length - 1);
                    currentScale = WindowsScalePercents[curIdx];
                    int minIdx = Math.Clamp(recIndex + dpi.minScaleRel, 0, WindowsScalePercents.Length - 1);
                    int maxIdx = Math.Clamp(recIndex + dpi.maxScaleRel, 0, WindowsScalePercents.Length - 1);
                    for (int idx = minIdx; idx <= maxIdx; idx++)
                    {
                        supportedScales.Add(WindowsScalePercents[idx]);
                    }
                }
            }
        }

        return new DisplayState(
            Available: true,
            DeviceName: deviceName,
            MonitorFriendlyName: monitorName,
            MonitorId: monitorId,
            IsPrimary: true,
            CurrentWidth: (int)current.dmPelsWidth,
            CurrentHeight: (int)current.dmPelsHeight,
            CurrentRefreshRateHz: (int)current.dmDisplayFrequency,
            CurrentBitsPerPixel: (int)current.dmBitsPerPel,
            SupportedModes: modes,
            ScalingSupported: scalingSupported,
            CurrentScalePercent: currentScale,
            SupportedScalePercents: supportedScales,
            HdrSupported: hdrSupported,
            HdrEnabled: hdrEnabled,
            HdrForceDisabled: hdrForceDisabled,
            BitsPerColorChannel: bpc,
            HdrStatusMessage: hdrStatus,
            HdrCapability: hdrCap,
            Source: "Win32 DisplayConfig & EnumDisplaySettingsW"
        );
    }

    public OperationResult<DisplayState> ApplyDisplayMode(int width, int height, int refreshRateHz, out DisplayModeBackup? backup)
    {
        backup = null;
        var currentState = GetDisplayState();
        if (!currentState.Available)
            return OperationResult<DisplayState>.Fail(OperationStatus.Unavailable, "Display interface is unavailable.");

        var matching = currentState.SupportedModes
            .FirstOrDefault(m => m.Width == width && m.Height == height && m.RefreshRateHz == refreshRateHz);
        if (matching is null)
        {
            return OperationResult<DisplayState>.Fail(
                OperationStatus.InvalidValue,
                $"Requested mode {width}x{height} @ {refreshRateHz}Hz is not in the display's supported mode list.",
                "UNSUPPORTED_MODE",
                currentState
            );
        }

        backup = new DisplayModeBackup(
            currentState.DeviceName,
            currentState.CurrentWidth,
            currentState.CurrentHeight,
            currentState.CurrentRefreshRateHz,
            currentState.CurrentBitsPerPixel
        );

        var target = BuildDevMode(matching.Width, matching.Height, matching.RefreshRateHz, matching.BitsPerPixel);
        int testResult = ChangeDisplaySettingsExW(currentState.DeviceName, ref target, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
        if (testResult != DISP_CHANGE_SUCCESSFUL)
        {
            _logger.Warn("Display", $"CDS_TEST rejected {matching.Key} (code {testResult})");
            return OperationResult<DisplayState>.Fail(
                OperationStatus.InvalidValue,
                $"Windows rejected mode {matching.Key} during safety validation (code {testResult}).",
                testResult.ToString(),
                currentState
            );
        }

        int applyResult = ChangeDisplaySettingsExW(currentState.DeviceName, ref target, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
        if (applyResult != DISP_CHANGE_SUCCESSFUL)
        {
            _logger.Error("Display", $"ChangeDisplaySettingsExW failed for {matching.Key} (code {applyResult})");
            return OperationResult<DisplayState>.Fail(
                OperationStatus.Failed,
                $"Failed to apply display mode {matching.Key} (code {applyResult}).",
                applyResult.ToString(),
                GetDisplayState()
            );
        }

        var verified = GetDisplayState();
        if (verified.CurrentWidth != width || verified.CurrentHeight != height || verified.CurrentRefreshRateHz != refreshRateHz)
        {
            RestoreDisplayMode(backup);
            var rolled = GetDisplayState();
            return OperationResult<DisplayState>.Fail(
                OperationStatus.RolledBack,
                $"Display did not report {matching.Key} after apply. Reverted to {rolled.CurrentWidth}x{rolled.CurrentHeight} @ {rolled.CurrentRefreshRateHz}Hz.",
                "VERIFY_ROLLBACK",
                rolled
            );
        }

        _logger.Info("Display", $"Display mode verified: {verified.CurrentWidth}x{verified.CurrentHeight} @ {verified.CurrentRefreshRateHz}Hz");
        return OperationResult<DisplayState>.Success(verified, $"Display changed to {verified.CurrentWidth}x{verified.CurrentHeight} @ {verified.CurrentRefreshRateHz}Hz. Confirm to keep this setting.");
    }

    public OperationResult<DisplayState> RestoreDisplayMode(DisplayModeBackup backup)
    {
        var dev = BuildDevMode(backup.Width, backup.Height, backup.RefreshRateHz, backup.BitsPerPixel);
        int rc = ChangeDisplaySettingsExW(backup.DeviceName, ref dev, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
        var after = GetDisplayState();
        if (rc != DISP_CHANGE_SUCCESSFUL)
        {
            _logger.Error("Display", $"Rollback to {backup.Width}x{backup.Height}@{backup.RefreshRateHz} failed (code {rc})");
            return OperationResult<DisplayState>.Fail(OperationStatus.Failed, $"Rollback failed (code {rc}).", rc.ToString(), after);
        }
        _logger.Info("Display", $"Reverted display mode to {after.CurrentWidth}x{after.CurrentHeight} @ {after.CurrentRefreshRateHz}Hz");
        return OperationResult<DisplayState>.Success(after, $"Reverted display to {after.CurrentWidth}x{after.CurrentHeight} @ {after.CurrentRefreshRateHz}Hz.");
    }

    public OperationResult<DisplayState> SetHdrEnabled(bool enabled)
    {
        var state = GetDisplayState();
        if (!state.HdrSupported || state.HdrForceDisabled)
        {
            return OperationResult<DisplayState>.Fail(OperationStatus.Unsupported, state.HdrStatusMessage, "HDR_UNSUPPORTED", state);
        }

        if (!TryGetPrimaryPath(out var path))
        {
            return OperationResult<DisplayState>.Fail(OperationStatus.Unavailable, "Active display path not found.", null, state);
        }

        var packet = new DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE>(),
                adapterId = path.targetInfo.adapterId,
                id = path.targetInfo.id
            },
            enableAdvancedColor = enabled ? 1u : 0u
        };

        int rc = DisplayConfigSetDeviceInfo(ref packet);
        if (rc != 0)
        {
            _logger.Error("Display", $"SET_ADVANCED_COLOR_STATE({enabled}) failed with code {rc}");
            return OperationResult<DisplayState>.Fail(
                rc == 5 ? OperationStatus.AccessDenied : OperationStatus.Failed,
                $"Windows rejected HDR change (error {rc}).",
                rc.ToString(),
                GetDisplayState()
            );
        }

        var verified = GetDisplayState();
        if (verified.HdrEnabled != enabled)
        {
            return OperationResult<DisplayState>.Fail(
                OperationStatus.Failed,
                $"HDR state did not match requested value after apply (reported {(verified.HdrEnabled ? "On" : "Off")}).",
                "VERIFY_MISMATCH",
                verified
            );
        }

        _logger.Info("Display", $"HDR verified as {(verified.HdrEnabled ? "Enabled" : "Disabled")}");
        return OperationResult<DisplayState>.Success(verified, $"HDR turned {(verified.HdrEnabled ? "On" : "Off")}.");
    }

    public OperationResult<DisplayState> SetScalePercent(int percent)
    {
        var state = GetDisplayState();
        if (!state.ScalingSupported || !state.SupportedScalePercents.Contains(percent))
        {
            return OperationResult<DisplayState>.Fail(
                OperationStatus.InvalidValue,
                $"Display scaling {percent}% is not supported on this monitor.",
                "INVALID_SCALE",
                state
            );
        }

        if (!TryGetPrimaryPath(out var path))
        {
            return OperationResult<DisplayState>.Fail(OperationStatus.Unavailable, "Active display path not found.", null, state);
        }

        var get = new DISPLAYCONFIG_SOURCE_DPI_SCALE_GET
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_GET_DPI_SCALE,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DPI_SCALE_GET>(),
                adapterId = path.sourceInfo.adapterId,
                id = path.sourceInfo.id
            }
        };
        if (DisplayConfigGetDeviceInfo(ref get) != 0)
        {
            return OperationResult<DisplayState>.Fail(OperationStatus.Failed, "Failed to read current DPI scale.", null, state);
        }

        int recIdx = -get.minScaleRel;
        int targetIdx = Array.IndexOf(WindowsScalePercents, percent);
        int rel = targetIdx - recIdx;

        var set = new DISPLAYCONFIG_SOURCE_DPI_SCALE_SET
        {
            header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = DISPLAYCONFIG_DEVICE_INFO_SET_DPI_SCALE,
                size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DPI_SCALE_SET>(),
                adapterId = path.sourceInfo.adapterId,
                id = path.sourceInfo.id
            },
            scaleRel = rel
        };

        int rc = DisplayConfigSetDeviceInfo(ref set);
        if (rc != 0)
        {
            _logger.Error("Display", $"SET_DPI_SCALE({percent}%) failed with code {rc}");
            return OperationResult<DisplayState>.Fail(OperationStatus.Failed, $"Failed to set display scaling (code {rc}).", rc.ToString(), GetDisplayState());
        }

        var verified = GetDisplayState();
        if (verified.CurrentScalePercent != percent)
        {
            return OperationResult<DisplayState>.Fail(
                OperationStatus.Failed,
                $"Windows reported {verified.CurrentScalePercent}% scaling instead of {percent}%.",
                "VERIFY_MISMATCH",
                verified
            );
        }

        _logger.Info("Display", $"Display scaling verified as {verified.CurrentScalePercent}%");
        return OperationResult<DisplayState>.Success(verified, $"Display scaling set to {verified.CurrentScalePercent}%.");
    }

    private static List<DisplayModeOption> EnumerateModes(string deviceName, uint preferredBpp)
    {
        var seen = new HashSet<string>();
        var list = new List<DisplayModeOption>();
        var mode = new DEVMODEW { dmSize = (ushort)Marshal.SizeOf<DEVMODEW>() };
        int i = 0;
        while (EnumDisplaySettingsW(deviceName, i++, ref mode))
        {
            if (mode.dmPelsWidth < 800 || mode.dmPelsHeight < 600 || mode.dmDisplayFrequency < 24) continue;
            if (mode.dmBitsPerPel != preferredBpp && preferredBpp >= 24) continue;
            var opt = new DisplayModeOption((int)mode.dmPelsWidth, (int)mode.dmPelsHeight, (int)mode.dmDisplayFrequency, (int)mode.dmBitsPerPel);
            if (seen.Add(opt.Key)) list.Add(opt);
        }
        return list
            .OrderByDescending(m => m.Width * m.Height)
            .ThenByDescending(m => m.RefreshRateHz)
            .ToList();
    }

    private static string? GetPrimaryDisplayDeviceName()
    {
        var dev = new DISPLAY_DEVICEW { cb = Marshal.SizeOf<DISPLAY_DEVICEW>() };
        for (uint i = 0; EnumDisplayDevicesW(null, i, ref dev, 0); i++)
        {
            if ((dev.StateFlags & 0x4) != 0) // DISPLAY_DEVICE_PRIMARY_DEVICE
                return dev.DeviceName;
        }
        dev.cb = Marshal.SizeOf<DISPLAY_DEVICEW>();
        for (uint i = 0; EnumDisplayDevicesW(null, i, ref dev, 0); i++)
        {
            if ((dev.StateFlags & 0x1) != 0) // DISPLAY_DEVICE_ACTIVE
                return dev.DeviceName;
        }
        return null;
    }

    private static bool TryGetPrimaryPath(out DISPLAYCONFIG_PATH_INFO primary)
    {
        primary = default;
        if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint pc, out uint mc) != 0 || pc == 0)
            return false;
        var paths = new DISPLAYCONFIG_PATH_INFO[pc];
        var modes = new byte[mc * 64];
        if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pc, paths, ref mc, modes, IntPtr.Zero) != 0)
            return false;
        primary = paths[0];
        return true;
    }

    private static DEVMODEW BuildDevMode(int width, int height, int hz, int bpp) => new()
    {
        dmSize = (ushort)Marshal.SizeOf<DEVMODEW>(),
        dmFields = 0x00040000u | 0x00080000u | 0x00100000u | 0x00400000u,
        dmBitsPerPel = (uint)bpp,
        dmPelsWidth = (uint)width,
        dmPelsHeight = (uint)height,
        dmDisplayFrequency = (uint)hz
    };

    private static DisplayState Empty(string msg) => new(
        Available: false, DeviceName: "Unavailable", MonitorFriendlyName: "Unavailable", MonitorId: "Unavailable",
        IsPrimary: false, CurrentWidth: 0, CurrentHeight: 0, CurrentRefreshRateHz: 0, CurrentBitsPerPixel: 0,
        SupportedModes: Array.Empty<DisplayModeOption>(), ScalingSupported: false, CurrentScalePercent: 100,
        SupportedScalePercents: Array.Empty<int>(), HdrSupported: false, HdrEnabled: false, HdrForceDisabled: false,
        BitsPerColorChannel: 0, HdrStatusMessage: msg, HdrCapability: CapabilityStatus.Unavailable,
        Source: "Win32 DisplayConfig"
    );

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICEW
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODEW
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID { public uint LowPart; public int HighPart; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_RATIONAL { public uint Numerator; public uint Denominator; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_SOURCE_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint statusFlags; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId; public uint id; public uint modeInfoIdx; public uint outputTechnology;
        public uint rotation; public uint scaling; public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering; public bool targetAvailable; public uint statusFlags;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_INFO { public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo; public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo; public uint flags; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_DEVICE_INFO_HEADER { public int type; public uint size; public LUID adapterId; public uint id; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO { public DISPLAYCONFIG_DEVICE_INFO_HEADER header; public uint value; public int colorEncoding; public uint bitsPerColorChannel; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE { public DISPLAYCONFIG_DEVICE_INFO_HEADER header; public uint enableAdvancedColor; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_SOURCE_DPI_SCALE_GET { public DISPLAYCONFIG_DEVICE_INFO_HEADER header; public int minScaleRel; public int curScaleRel; public int maxScaleRel; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_SOURCE_DPI_SCALE_SET { public DISPLAYCONFIG_DEVICE_INFO_HEADER header; public int scaleRel; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint flags;
        public uint outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string monitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string monitorDevicePath;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevicesW(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICEW lpDisplayDevice, uint dwFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DEVMODEW lpDevMode);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsExW(string lpszDeviceName, ref DEVMODEW lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);
    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, [Out] DISPLAYCONFIG_PATH_INFO[] pathArray, ref uint numModeInfoArrayElements, [Out] byte[] modeInfoArray, IntPtr currentTopologyId);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO requestPacket);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DPI_SCALE_GET requestPacket);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigSetDeviceInfo(ref DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE setPacket);
    [DllImport("user32.dll")]
    private static extern int DisplayConfigSetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DPI_SCALE_SET setPacket);
}
