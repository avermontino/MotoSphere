export type CapabilityStatus =
  | 'Supported'
  | 'SupportedWithLimitations'
  | 'DetectedButInaccessible'
  | 'Unsupported'
  | 'RequiresOemInvestigation'
  | 'Unavailable';

export type OperationStatus =
  | 'Success'
  | 'Failed'
  | 'Unsupported'
  | 'AccessDenied'
  | 'InvalidValue'
  | 'Unavailable'
  | 'RolledBack';

export interface OperationResult<T> {
  ok: boolean;
  status: OperationStatus;
  message: string;
  data?: T;
  errorCode?: string | null;
}

export interface MetricValue<T> {
  value: T | null;
  available: boolean;
  statusLabel: string;
  source: string;
}

export interface StorageDriveInfo {
  name: string;
  volumeLabel: string;
  format: string;
  totalBytes: number;
  freeBytes: number;
  usedBytes: number;
  usedPercent: number;
}

export interface PhysicalDiskInfo {
  friendlyName: string;
  mediaType: string;
  busType: string;
  sizeBytes: number;
  healthStatus: string;
  operationalStatus: string;
}

export interface MemoryModuleInfo {
  manufacturer: string;
  partNumber: string;
  capacityBytes: number;
  speedMhz: number;
  configuredSpeedMhz: number;
  slot: string;
}

export interface SystemOverview {
  manufacturer: string;
  model: string;
  systemFamily: string;
  systemSku: string;
  baseboardManufacturer: string;
  baseboardProduct: string;
  biosManufacturer: string;
  biosVersion: string;
  biosReleaseDate: string;
  cpuName: string;
  cpuCores: number;
  cpuLogicalProcessors: number;
  cpuMaxClockMhz: number;
  gpuName: string;
  gpuDriverVersion: string;
  totalRamBytes: number;
  ramModules: MemoryModuleInfo[];
  physicalDisks: PhysicalDiskInfo[];
  drives: StorageDriveInfo[];
  osCaption: string;
  osVersion: string;
  osBuild: string;
  osArchitecture: string;
  uptimeSeconds: number;
  isElevated: boolean;
  collectedAt: string;
}

export interface DisplayModeOption {
  width: number;
  height: number;
  refreshRateHz: number;
  bitsPerPixel: number;
  key?: string;
}

export interface DisplayState {
  available: boolean;
  deviceName: string;
  monitorFriendlyName: string;
  monitorId: string;
  isPrimary: boolean;
  currentWidth: number;
  currentHeight: number;
  currentRefreshRateHz: number;
  currentBitsPerPixel: number;
  supportedModes: DisplayModeOption[];
  scalingSupported: boolean;
  currentScalePercent: number;
  supportedScalePercents: number[];
  hdrSupported: boolean;
  hdrEnabled: boolean;
  hdrForceDisabled: boolean;
  bitsPerColorChannel: number;
  hdrStatusMessage: string;
  hdrCapability: CapabilityStatus;
  source: string;
}

export interface AudioInputDevice {
  id: string;
  name: string;
  isDefault: boolean;
  isMuted: boolean;
  volumePercent: number;
  peakLevelPercent: number;
  state: string;
}

export interface AudioState {
  available: boolean;
  statusMessage: string;
  microphones: AudioInputDevice[];
  defaultMicrophoneId: string | null;
}

export interface BatteryTelemetry {
  present: boolean;
  statusLabel: string;
  deviceId: string;
  manufacturer: string;
  serialNumber: string;
  chemistry: string;
  chargePercent: number;
  chargingState: string;
  isAcOnline: boolean;
  isCharging: boolean;
  isDischarging: boolean;
  isCritical: boolean;
  designCapacityMwh: number | null;
  fullChargeCapacityMwh: number | null;
  remainingCapacityMwh: number | null;
  healthPercent: number | null;
  wearPercent: number | null;
  cycleCount: number | null;
  voltageMv: number | null;
  rateMw: number | null;
  rateWatts: number | null;
  derivedCurrentAmps: number | null;
  estimatedMinutesRemaining: number | null;
  estimatedTimeLabel: string;
  temperatureCelsius: MetricValue<number>;
  dataSource: string;
  collectedAt: string;
  rateIsEstimated?: boolean;
  rateSourceLabel?: string;
  rateDisplayText?: string;
}

export interface BatteryHistoryPoint {
  timestamp: string;
  percent: number;
  rateWatts: number | null;
  temperatureCelsius: number | null;
  isAcOnline: boolean;
  chargingState: string;
}

export interface SystemPowerPlanInfo {
  activePowerPlanName: string;
  activePowerPlanGuid: string;
  sleepStateSummary: string;
}

export interface ChargeLimitState {
  supported: boolean;
  capability: CapabilityStatus;
  statusLabel: string;
  reason: string;
  conservationEnabled: boolean;
  rapidChargeSupported: boolean;
  activeMode: string;
  rawStatusHex: string;
}

export interface KeyboardCapabilityState {
  fnLockSupported: boolean;
  fnLockEnabled: boolean;
  fnLockCapability: CapabilityStatus;
  fnLockStatusLabel: string;
  fnLockReason: string;
  detectedDriverName: string;
  detectedDriverVersion: string;
  detectedServiceStatus: string;
  biosHotkeyNote: string;
}

export interface LiveSensorsSnapshot {
  ramUtilizationPercent: MetricValue<number>;
  ramUsedBytes: number;
  ramTotalBytes: number;
  acpiThermalZoneCelsius: MetricValue<number>;
  acpiThermalZoneName: string;
  collectedAt: string;
}

export interface OemProfile {
  isMotorolaLaptop: boolean;
  matchedModelFamily: string;
  manufacturer: string;
  model: string;
  baseboardProduct: string;
  biosVersion: string;
  detectedServices: string[];
  detectedDrivers: string[];
  chargeLimitCapability: CapabilityStatus;
  fnLockCapability: CapabilityStatus;
  notes: string;
}

export type ThemeMode = 'System' | 'Light' | 'Dark';

export interface AppSettings {
  theme: ThemeMode;
  startWithWindows: boolean;
  minimizeToTray: boolean;
  launchMinimized: boolean;
  notificationsEnabled: boolean;
  pollingIntervalSeconds: number;
  localHistoryEnabled: boolean;
  localLoggingEnabled: boolean;
}

export interface AppInfo {
  name: string;
  version: string;
  buildNumber: string;
  runtimeVersion: string;
  architecture: string;
  developer: string;
  license: string;
  updateStatus: string;
  dataDirectory: string;
  logDirectory: string;
  isElevated: boolean;
}

export type NavSection = 'system' | 'battery' | 'about';
