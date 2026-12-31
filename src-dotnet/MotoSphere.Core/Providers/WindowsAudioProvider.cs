using System.Runtime.InteropServices;
using MotoSphere.Core.Abstractions;
using MotoSphere.Core.Models;
using MotoSphere.Core.Safety;

namespace MotoSphere.Core.Providers;

/// <summary>
/// Manages Windows Core Audio capture endpoint metadata, mute state, volume, and peak meter.
/// Never records, stores, or transmits audio streams.
/// </summary>
public sealed class WindowsAudioProvider : IAudioProvider
{
    private const int ECapture = 1;
    private const int ERoleConsole = 0;
    private const int DeviceStateActive = 1;
    private const uint ClsctxAll = 0x17;
    private const uint StgmRead = 0;

    private static readonly PropertyKey PkeyDeviceFriendlyName = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly Guid IidIAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");
    private static readonly Guid IidIAudioMeterInformation = new("C02216F6-8C67-4B5B-9D00-D008E73E0064");

    private readonly LocalAuditLogger _logger;

    public WindowsAudioProvider(LocalAuditLogger logger)
    {
        _logger = logger;
    }

    public AudioState GetAudioState()
    {
        IMMDeviceEnumerator? enumerator = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            string? defaultId = null;
            if (enumerator.GetDefaultAudioEndpoint(ECapture, ERoleConsole, out var defDev) == 0 && defDev is not null)
            {
                try
                {
                    if (defDev.GetId(out var id) == 0) defaultId = id;
                }
                finally { Marshal.ReleaseComObject(defDev); }
            }

            int hr = enumerator.EnumAudioEndpoints(ECapture, DeviceStateActive, out var collection);
            if (hr != 0 || collection is null)
            {
                return new AudioState(false, $"Audio enumeration failed (HRESULT 0x{hr:X8}).", Array.Empty<AudioInputDevice>(), defaultId);
            }

            try
            {
                collection.GetCount(out uint count);
                var devices = new List<AudioInputDevice>();
                for (uint i = 0; i < count; i++)
                {
                    if (collection.Item(i, out var dev) != 0 || dev is null) continue;
                    try
                    {
                        dev.GetId(out var id);
                        string name = ReadFriendlyName(dev) ?? id;
                        bool muted = false;
                        float volPct = 0;
                        float peakPct = 0;

                        var iidVol = IidIAudioEndpointVolume;
                        if (dev.Activate(ref iidVol, ClsctxAll, IntPtr.Zero, out var volObj) == 0 && volObj is IAudioEndpointVolume vol)
                        {
                            try
                            {
                                vol.GetMute(out muted);
                                vol.GetMasterVolumeLevelScalar(out var scalar);
                                volPct = (float)Math.Round(scalar * 100f, 0);
                            }
                            finally { Marshal.ReleaseComObject(volObj); }
                        }

                        var iidMeter = IidIAudioMeterInformation;
                        if (dev.Activate(ref iidMeter, ClsctxAll, IntPtr.Zero, out var meterObj) == 0 && meterObj is IAudioMeterInformation meter)
                        {
                            try
                            {
                                meter.GetPeakValue(out var peak);
                                peakPct = (float)Math.Round(Math.Clamp(peak, 0f, 1f) * 100f, 1);
                            }
                            finally { Marshal.ReleaseComObject(meterObj); }
                        }

                        devices.Add(new AudioInputDevice(
                            Id: id,
                            Name: name,
                            IsDefault: string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase),
                            IsMuted: muted,
                            VolumePercent: volPct,
                            PeakLevelPercent: peakPct,
                            State: "Active"
                        ));
                    }
                    finally { Marshal.ReleaseComObject(dev); }
                }

                var ordered = devices.OrderByDescending(d => d.IsDefault).ThenBy(d => d.Name).ToList();
                return new AudioState(
                    Available: true,
                    StatusMessage: ordered.Count > 0 ? "OK" : "No active microphone detected.",
                    Microphones: ordered,
                    DefaultMicrophoneId: defaultId
                );
            }
            finally { Marshal.ReleaseComObject(collection); }
        }
        catch (Exception ex)
        {
            _logger.Error("Audio", "Failed reading microphone state", ex);
            return new AudioState(false, $"Audio interface error: {ex.Message}", Array.Empty<AudioInputDevice>(), null);
        }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    public OperationResult<AudioState> SetMicrophoneMute(string deviceId, bool muted)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return OperationResult<AudioState>.Fail(OperationStatus.InvalidValue, "Microphone ID is required.");

        IMMDeviceEnumerator? enumerator = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            if (enumerator.GetDevice(deviceId, out var dev) != 0 || dev is null)
                return OperationResult<AudioState>.Fail(OperationStatus.Unavailable, "Selected microphone device was not found.");

            try
            {
                var iidVol = IidIAudioEndpointVolume;
                if (dev.Activate(ref iidVol, ClsctxAll, IntPtr.Zero, out var volObj) != 0 || volObj is not IAudioEndpointVolume vol)
                    return OperationResult<AudioState>.Fail(OperationStatus.AccessDenied, "Unable to access microphone volume control.");

                try
                {
                    var ctx = Guid.Empty;
                    int hr = vol.SetMute(muted, ref ctx);
                    if (hr != 0)
                    {
                        _logger.Error("Audio", $"SetMute({muted}) failed for {deviceId}: 0x{hr:X8}");
                        return OperationResult<AudioState>.Fail(OperationStatus.Failed, $"Windows rejected mute change (0x{hr:X8}).");
                    }
                    vol.GetMute(out var actual);
                    if (actual != muted)
                    {
                        return OperationResult<AudioState>.Fail(OperationStatus.Failed, "Microphone mute state did not update.", "VERIFY_MISMATCH", GetAudioState());
                    }
                }
                finally { Marshal.ReleaseComObject(volObj); }
            }
            finally { Marshal.ReleaseComObject(dev); }

            _logger.Info("Audio", $"Microphone mute verified as {muted} ({deviceId})");
            return OperationResult<AudioState>.Success(GetAudioState(), muted ? "Microphone muted." : "Microphone unmuted.");
        }
        catch (Exception ex)
        {
            _logger.Error("Audio", "Error toggling microphone mute", ex);
            return OperationResult<AudioState>.Fail(OperationStatus.Failed, ex.Message, null, GetAudioState());
        }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    public OperationResult<AudioState> SetMicrophoneVolume(string deviceId, float volumePercent)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || float.IsNaN(volumePercent) || volumePercent < 0 || volumePercent > 100)
            return OperationResult<AudioState>.Fail(OperationStatus.InvalidValue, "Volume must be between 0% and 100%.");

        IMMDeviceEnumerator? enumerator = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            if (enumerator.GetDevice(deviceId, out var dev) != 0 || dev is null)
                return OperationResult<AudioState>.Fail(OperationStatus.Unavailable, "Selected microphone device was not found.");

            try
            {
                var iidVol = IidIAudioEndpointVolume;
                if (dev.Activate(ref iidVol, ClsctxAll, IntPtr.Zero, out var volObj) != 0 || volObj is not IAudioEndpointVolume vol)
                    return OperationResult<AudioState>.Fail(OperationStatus.AccessDenied, "Unable to access microphone volume control.");

                try
                {
                    var ctx = Guid.Empty;
                    int hr = vol.SetMasterVolumeLevelScalar(volumePercent / 100f, ref ctx);
                    if (hr != 0)
                        return OperationResult<AudioState>.Fail(OperationStatus.Failed, $"Windows rejected volume change (0x{hr:X8}).");
                }
                finally { Marshal.ReleaseComObject(volObj); }
            }
            finally { Marshal.ReleaseComObject(dev); }

            _logger.Info("Audio", $"Microphone input level set to {volumePercent:F0}% ({deviceId})");
            return OperationResult<AudioState>.Success(GetAudioState(), $"Microphone level set to {volumePercent:F0}%.");
        }
        catch (Exception ex)
        {
            _logger.Error("Audio", "Error updating microphone volume", ex);
            return OperationResult<AudioState>.Fail(OperationStatus.Failed, ex.Message, null, GetAudioState());
        }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    private static string? ReadFriendlyName(IMMDevice dev)
    {
        if (dev.OpenPropertyStore(StgmRead, out var store) != 0 || store is null) return null;
        try
        {
            var key = PkeyDeviceFriendlyName;
            if (store.GetValue(ref key, out var prop) == 0 && prop.vt == 31 && prop.pwszVal != IntPtr.Zero)
            {
                var s = Marshal.PtrToStringUni(prop.pwszVal);
                PropVariantClear(ref prop);
                return s;
            }
            PropVariantClear(ref prop);
            return null;
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection? devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? endpoint);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice? device);
        int RegisterEndpointNotificationCallback(IntPtr client);
        int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        int GetCount(out uint count);
        int Item(uint index, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object? iface);
        int OpenPropertyStore(uint stgmAccess, out IPropertyStore? properties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        int GetState(out uint state);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        int GetCount(out uint cProps);
        int GetAt(uint iProp, out PropertyKey pkey);
        int GetValue(ref PropertyKey key, out PropVariant pv);
        int SetValue(ref PropertyKey key, ref PropVariant propvar);
        int Commit();
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out int pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        int GetPeakValue(out float pfPeak);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid fmtid;
        public uint pid;
        public PropertyKey(Guid g, uint p) { fmtid = g; pid = p; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort vt;
        public ushort r1, r2, r3;
        public IntPtr pwszVal;
        public IntPtr extra;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant pvar);
}
