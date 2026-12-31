using System.Text.Json.Serialization;

namespace MotoSphere.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CapabilityStatus
{
    Supported,
    SupportedWithLimitations,
    DetectedButInaccessible,
    Unsupported,
    RequiresOemInvestigation,
    Unavailable
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OperationStatus
{
    Success,
    Failed,
    Unsupported,
    AccessDenied,
    InvalidValue,
    Unavailable,
    RolledBack
}

public sealed record OperationResult<T>(
    bool Ok,
    OperationStatus Status,
    string Message,
    T? Data = default,
    string? ErrorCode = null
)
{
    public static OperationResult<T> Success(T data, string message = "Operation verified.") =>
        new(true, OperationStatus.Success, message, data);

    public static OperationResult<T> Fail(OperationStatus status, string message, string? errorCode = null, T? data = default) =>
        new(false, status, message, data, errorCode);
}

public sealed record MetricValue<T>(
    T? Value,
    bool Available,
    string StatusLabel,
    string Source
)
{
    public static MetricValue<T> Ok(T value, string source) =>
        new(value, true, "OK", source);

    public static MetricValue<T> Unavailable(string statusLabel, string source) =>
        new(default, false, statusLabel, source);
}

public sealed record StorageDriveInfo(
    string Name,
    string VolumeLabel,
    string Format,
    long TotalBytes,
    long FreeBytes,
    long UsedBytes,
    double UsedPercent
);

public sealed record PhysicalDiskInfo(
    string FriendlyName,
    string MediaType,
    string BusType,
    long SizeBytes,
    string HealthStatus,
    string OperationalStatus
);

public sealed record MemoryModuleInfo(
    string Manufacturer,
    string PartNumber,
    long CapacityBytes,
    int SpeedMhz,
    int ConfiguredSpeedMhz,
    string Slot
);

public sealed record SystemOverview(
    string Manufacturer,
    string Model,
    string SystemFamily,
    string SystemSku,
    string BaseboardManufacturer,
    string BaseboardProduct,
    string BiosManufacturer,
    string BiosVersion,
    string BiosReleaseDate,
    string CpuName,
    int CpuCores,
    int CpuLogicalProcessors,
    int CpuMaxClockMhz,
    string GpuName,
    string GpuDriverVersion,
    long TotalRamBytes,
    IReadOnlyList<MemoryModuleInfo> RamModules,
    IReadOnlyList<PhysicalDiskInfo> PhysicalDisks,
    IReadOnlyList<StorageDriveInfo> Drives,
    string OsCaption,
    string OsVersion,
    string OsBuild,
    string OsArchitecture,
    long UptimeSeconds,
    bool IsElevated,
    DateTimeOffset CollectedAt
);

public sealed record DisplayModeOption(
    int Width,
    int Height,
    int RefreshRateHz,
    int BitsPerPixel
)
{
    public string Key => $"{Width}x{Height}@{RefreshRateHz}";
}

public sealed record DisplayState(
    bool Available,
    string DeviceName,
    string MonitorFriendlyName,
    string MonitorId,
    bool IsPrimary,
    int CurrentWidth,
    int CurrentHeight,
    int CurrentRefreshRateHz,
    int CurrentBitsPerPixel,
    IReadOnlyList<DisplayModeOption> SupportedModes,
    bool ScalingSupported,
    int CurrentScalePercent,
    IReadOnlyList<int> SupportedScalePercents,
    bool HdrSupported,
    bool HdrEnabled,
    bool HdrForceDisabled,
    uint BitsPerColorChannel,
    string HdrStatusMessage,
    CapabilityStatus HdrCapability,
    string Source
);

public sealed record DisplayModeBackup(
    string DeviceName,
    int Width,
    int Height,
    int RefreshRateHz,
    int BitsPerPixel
);

public sealed record AudioInputDevice(
    string Id,
    string Name,
    bool IsDefault,
    bool IsMuted,
    float VolumePercent,
    float PeakLevelPercent,
    string State
);

public sealed record AudioState(
    bool Available,
    string StatusMessage,
    IReadOnlyList<AudioInputDevice> Microphones,
    string? DefaultMicrophoneId
);

public sealed record BatteryTelemetry(
    bool Present,
    string StatusLabel,
    string DeviceId,
    string Manufacturer,
    string SerialNumber,
    string Chemistry,
    double ChargePercent,
    string ChargingState,
    bool IsAcOnline,
    bool IsCharging,
    bool IsDischarging,
    bool IsCritical,
    int? DesignCapacityMwh,
    int? FullChargeCapacityMwh,
    int? RemainingCapacityMwh,
    double? HealthPercent,
    double? WearPercent,
    int? CycleCount,
    int? VoltageMv,
    int? RateMw,
    double? RateWatts,
    double? DerivedCurrentAmps,
    int? EstimatedMinutesRemaining,
    string EstimatedTimeLabel,
    MetricValue<double> TemperatureCelsius,
    string DataSource,
    DateTimeOffset CollectedAt,
    bool RateIsEstimated = false,
    string RateSourceLabel = "Hardware Rate",
    string RateDisplayText = "Rate Unavailable"
);

public sealed record BatteryHistoryPoint(
    DateTimeOffset Timestamp,
    double Percent,
    double? RateWatts,
    double? TemperatureCelsius,
    bool IsAcOnline,
    string ChargingState
);

public sealed record SystemPowerPlanInfo(
    string ActivePowerPlanName,
    string ActivePowerPlanGuid,
    string SleepStateSummary
);

public sealed record ChargeLimitState(
    bool Supported,
    CapabilityStatus Capability,
    string StatusLabel,
    string Reason,
    bool ConservationEnabled,
    bool RapidChargeSupported,
    string ActiveMode,
    string RawStatusHex
);

public sealed record KeyboardCapabilityState(
    bool FnLockSupported,
    bool FnLockEnabled,
    CapabilityStatus FnLockCapability,
    string FnLockStatusLabel,
    string FnLockReason,
    string DetectedDriverName,
    string DetectedDriverVersion,
    string DetectedServiceStatus,
    string BiosHotkeyNote
);

public sealed record LiveSensorsSnapshot(
    MetricValue<double> RamUtilizationPercent,
    long RamUsedBytes,
    long RamTotalBytes,
    MetricValue<double> AcpiThermalZoneCelsius,
    string AcpiThermalZoneName,
    DateTimeOffset CollectedAt
);

public sealed record OemProfile(
    bool IsMotorolaLaptop,
    string MatchedModelFamily,
    string Manufacturer,
    string Model,
    string BaseboardProduct,
    string BiosVersion,
    IReadOnlyList<string> DetectedServices,
    IReadOnlyList<string> DetectedDrivers,
    CapabilityStatus ChargeLimitCapability,
    CapabilityStatus FnLockCapability,
    string Notes
);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ThemeMode
{
    System,
    Light,
    Dark
}

public sealed record AppSettings(
    ThemeMode Theme,
    bool StartWithWindows,
    bool MinimizeToTray,
    bool LaunchMinimized,
    bool NotificationsEnabled,
    int PollingIntervalSeconds,
    bool LocalHistoryEnabled,
    bool LocalLoggingEnabled
)
{
    public static AppSettings Default => new(
        Theme: ThemeMode.System,
        StartWithWindows: false,
        MinimizeToTray: false,
        LaunchMinimized: false,
        NotificationsEnabled: true,
        PollingIntervalSeconds: 3,
        LocalHistoryEnabled: true,
        LocalLoggingEnabled: true
    );
}

public sealed record AppInfo(
    string Name,
    string Version,
    string BuildNumber,
    string RuntimeVersion,
    string Architecture,
    string Developer,
    string License,
    string UpdateStatus,
    string DataDirectory,
    string LogDirectory,
    bool IsElevated
);
