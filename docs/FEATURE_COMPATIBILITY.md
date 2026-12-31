# MotoSphere — Feature Compatibility Matrix (Developer Reference)

Classification based on actual inspection and testing on the **Motorola Moto Book 60 (`83NY` / `14IAH10`, BIOS `SFCN08WW`, Windows 11 Build `26300`)** running as a **Standard User (no administrator rights)**.

## Legend
1. **Fully supported** — Works via documented Windows API or verified signed `AcpiVpc.sys` driver without admin.
2. **Supported with limitations** — Works safely with documented hardware/OS scope limits.
3. **Unsupported by hardware** — Firmware explicitly reports unsupported.
4. **Intentionally removed** — Removed from MotoSphere v1.0.1 per product scope.

| Feature | Status | Interface / API | Notes |
| :--- | :--- | :--- | :--- |
| **System Overview** (Mfg, Model, CPU, GPU, RAM, Storage, BIOS, OS, Uptime) | 1. Fully supported | WMI/CIM + `DriveInfo` + `Environment.TickCount64` | Static specs read-only |
| **RAM Utilization** | 1. Fully supported | Win32 `GlobalMemoryStatusEx` | Live polling (used / total / %) |
| **Storage Usage & NVMe Health** | 1. Fully supported | `DriveInfo.GetDrives()` + `MSFT_PhysicalDisk` | All fixed drives |
| **ACPI Thermal Zone (`\_TZ.TZ00`)** | 2. Supported with limitations | `Win32_PerfFormattedData_Counters_ThermalZoneInformation` | Platform zone only (not CPU die or battery cell temp) |
| **Display Resolution & Refresh Rate** | 1. Fully supported | `EnumDisplaySettingsW` / `ChangeDisplaySettingsExW` (`CDS_TEST`) | Read verified; write guarded by 15s auto-rollback |
| **Display DPI Scaling** | 1. Fully supported | `DisplayConfigGetDeviceInfo` / `SetDeviceInfo` (`DPI_SCALE`) | Read verified; interactive write ready |
| **HDR Capability & Toggle** | 1. Fully supported | `DisplayConfigGetDeviceInfo` / `SetDeviceInfo` (`ADVANCED_COLOR`) | Read verified (`HDRSupported=True`); hidden on SDR panels |
| **Microphone List, Default, Mute, Volume, Peak** | 1. Fully supported | Core Audio COM (`MMDeviceEnumerator`, `IAudioEndpointVolume`, `IAudioMeterInformation`) | Never records, saves, or transmits audio |
| **Battery Telemetry** (%, State, AC, Voltage, Rate, Est. Time) | 1. Fully supported | `SetupAPI` + `IOCTL_BATTERY_QUERY_INFORMATION` / `STATUS` | Signed rate (`+ W` / `- W`), honest idle (`0.00 W`), labeled estimated fallback, or `Rate Unavailable` |
| **Battery Health & Cycle Count** | 1. Fully supported | `IOCTL_BATTERY_QUERY_INFORMATION` + `powercfg /batteryreport /xml` fallback | `Health = Full / Design × 100`, `Wear = 100 - Health` |
| **Battery Cell Temperature** | 3. Unsupported by hardware | `IOCTL_BATTERY_QUERY_INFORMATION(BatteryTemperature)` | Returns Error `1` (`ERROR_INVALID_FUNCTION`) on Moto Book 60 (`83NY`) |
| **Battery History Charts** | 1. Fully supported | `%LOCALAPPDATA%\MotoSphere\battery_history.json` | Real runtime samples only |
| **Battery Charging Mode (Conservation ~80% / No Limit)** | 1. Fully supported | Signed `\\.\EnergyDrv` (`0x831020F8`: `0xFF`/`0x03`/`0x05`) | Verified round-trip without Admin; disables safely if driver unavailable |
| **Keyboard Fn Lock** | 1. Fully supported | Signed `\\.\EnergyDrv` (`0x831020E8`: `0x02`/`0x0E`/`0x0F`) | Verified round-trip without Admin; synced with `Fn + Esc` |
| **Windows Power Plan Info (Read-Only)** | 1. Fully supported | `powercfg /getactivescheme` & `powercfg /a` | Displays active plan & sleep states |
| **App Settings, Theme, Tray, Single-Instance, Startup** | 1. Fully supported | `%LOCALAPPDATA%\MotoSphere\settings.json`, `HKCU\...\Run`, Named Mutex/Event | Exits on `X` by default; optional tray minimize |
| **CPU / GPU Live Monitoring & Fan RPM** | 4. Intentionally removed | — | Removed to keep app lightweight; static CPU/GPU specs remain in System Overview |
| **OEM `Fn + Q` Performance Mode Switching** | 4. Intentionally removed | — | Removed in v1.0.1; Fn Lock remains active and untouched |
