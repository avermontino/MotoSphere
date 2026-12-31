using MotoSphere.Core.Models;

namespace MotoSphere.Core.Abstractions;

public interface ISystemProvider
{
    SystemOverview GetOverview();
}

public interface IBatteryProvider
{
    BatteryTelemetry GetTelemetry();
}

public interface IPowerProvider
{
    SystemPowerPlanInfo GetSystemPowerPlanInfo();
}

public interface IDisplayProvider
{
    DisplayState GetDisplayState();
    OperationResult<DisplayState> ApplyDisplayMode(int width, int height, int refreshRateHz, out DisplayModeBackup? backup);
    OperationResult<DisplayState> RestoreDisplayMode(DisplayModeBackup backup);
    OperationResult<DisplayState> SetHdrEnabled(bool enabled);
    OperationResult<DisplayState> SetScalePercent(int percent);
}

public interface IAudioProvider
{
    AudioState GetAudioState();
    OperationResult<AudioState> SetMicrophoneMute(string deviceId, bool muted);
    OperationResult<AudioState> SetMicrophoneVolume(string deviceId, float volumePercent);
}

public interface ISensorProvider
{
    LiveSensorsSnapshot GetSnapshot();
}

public interface IOemProvider
{
    OemProfile GetOemProfile();
    ChargeLimitState GetChargeLimitState();
    OperationResult<ChargeLimitState> SetConservationMode(bool enabled);
    KeyboardCapabilityState GetKeyboardCapabilities();
    OperationResult<KeyboardCapabilityState> SetFnLock(bool enabled);
}

public interface IStartupManager
{
    bool IsEnabled();
    OperationResult<bool> SetEnabled(bool enabled);
}
