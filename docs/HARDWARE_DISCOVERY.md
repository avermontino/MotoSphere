# MotoSphere — Hardware Discovery Report

> Summary of read-only hardware inspection performed on the maintainer's test unit (**2026-12-31**).
> Personal identifiers (serial numbers, Windows username, and local paths) are redacted.

## 1. System Identity

| Property | Detected Value | Source |
| :--- | :--- | :--- |
| Manufacturer | `MOTOROLA` | `Win32_ComputerSystem` |
| Model | `83NY` | `Win32_ComputerSystem` |
| System Family | `motobook 60 14IAH10` | `Win32_ComputerSystem` |
| System Type | `x64-based PC` | `Win32_ComputerSystem` |
| Baseboard Product | `LNVNB161216` | `Win32_BaseBoard` |
| BIOS Manufacturer | `MOTOROLA` | `Win32_BIOS` |
| BIOS Version | `SFCN08WW` (Release: 2025-12-27) | `Win32_BIOS` |
| OS | `Microsoft Windows 11 Home Single Language` | `Win32_OperatingSystem` |
| OS Version / Build | `10.0.26300` (Build `26300`, 64-bit) | `Win32_OperatingSystem` |

> **Platform Finding:** Although branded as Motorola, the baseboard identifier (`LNVNB161216`), BIOS naming (`SFCN08WW`), monitor ID (`LEN8AC3`), battery ID (`L24M3PK2`), and pre-installed signed drivers indicate this device uses a Lenovo-engineered OEM platform.

## 2. Core Hardware (Test Unit)

| Subsystem | Detected Hardware | Notes |
| :--- | :--- | :--- |
| CPU | `Intel(R) Core(TM) Ultra 5 225H` | 14 cores / 14 logical processors |
| GPU | `Intel(R) Arc(TM) 130T GPU (8GB)` | Driver `32.0.101.8831` |
| RAM | `16 GB` DDR5-5600 (`2 × 8 GB`) | Dual-channel SODIMM |
| Storage | `512 GB` NVMe SSD (`Healthy`) | OperationalStatus: `OK` |
| Display Panel | `DISPLAY\LEN8AC3` (`MOTOROLA HDR Monitor` v5.0.1.8) | Native `2880 × 1800 @ 120 Hz` (30–120 Hz range), `10 bpc` |
| HDR Status | Supported: `True`, Enabled: `False` | Verified via `DisplayConfigGetDeviceInfo(GET_ADVANCED_COLOR_INFO)` |
| DPI Scaling | `minRel=-4, curRel=0, maxRel=3` | Verified via `DisplayConfigGetDeviceInfo(GET_DPI_SCALE)` |
| Audio Output | `Speakers (Senary Audio)` | Active endpoint |
| Audio Input | `Microphone Array (Intel® Smart Sound Technology for Digital Microphones)` | Active endpoint |

## 3. Battery Telemetry (Win32 IOCTL)

| Metric | Observed Value | Source | Status |
| :--- | :--- | :--- | :--- |
| Battery Model | `L24M3PK2` (Manufacturer: `SMP`, Serial: *(redacted)*) | `Win32_Battery` / `powercfg /batteryreport /xml` | Accessible |
| Chemistry | `LiP` (Lithium Polymer) | `IOCTL_BATTERY_QUERY_INFORMATION` | Accessible |
| Design Capacity | `60000 mWh` (`60.00 Wh`) | `IOCTL_BATTERY_QUERY_INFORMATION` | Accessible |
| Full Charge Capacity | `59650 mWh` (`59.65 Wh`) | `IOCTL_BATTERY_QUERY_INFORMATION` | Accessible |
| Health / Wear | `99.42%` health / `0.58%` wear | Calculated from Full / Design | Accessible |
| Cycle Count | `38` | `IOCTL_BATTERY_QUERY_INFORMATION` | Accessible |
| Voltage | `~12.17 V` (`12166–12183 mV`) | `IOCTL_BATTERY_QUERY_STATUS` | Accessible |
| Charge / Discharge Rate | `0 mW` while holding idle on AC | `IOCTL_BATTERY_QUERY_STATUS` | Accessible |
| Battery Cell Temperature | Win32 Error `1` (`ERROR_INVALID_FUNCTION`) | `IOCTL_BATTERY_QUERY_INFORMATION(BatteryTemperature)` | **Not Reported by Firmware** |
| WMI `BatteryStaticData` | `Generic failure` | `root\wmi:BatteryStaticData` | Unreliable on this unit; **Win32 IOCTL is used instead** |

## 4. Signed OEM Driver Verification (`\\.\EnergyDrv`)

Read-only and reversible round-trip tests confirmed that the pre-installed signed driver **`Lenovo ACPI-Compliant Virtual Power Controller`** (`ACPI\VPC2004\0`, `AcpiVpc.sys` v15.11.30.14) is accessible to standard non-admin users and responds cleanly to documented `VPC2004` protocols:

- **Battery Conservation Mode (~80% / No Limit):** IOCTL `0x831020F8` (`0xFF` read → bit 5 = Conservation state; `0x03` ON, `0x05` OFF). Verified round-trip `True → False → True` (`0x00860022 → 0x00860000 → 0x00860022`).
- **Keyboard Fn Lock:** IOCTL `0x831020E8` (`0x02` read → bit 9 = Support, bit 10 = State; `0x0E` ON, `0x0F` OFF). Verified round-trip `False → True → False` (`0x00004AC0 → 0x00004EC0 → 0x00004AC0`).

MotoSphere uses **strictly allow-listed** calls to these two verified toggles only. It performs **zero raw EC register writes**, **zero BIOS/UEFI modifications**, and **zero undocumented fuzzing**.

## 5. Power & Thermal Sensors

| Interface | Result (Non-Admin) | Notes |
| :--- | :--- | :--- |
| Sleep States | `S0 Low Power Idle`, `Hibernate`, `Fast Startup` | Modern Standby (`S1`/`S2`/`S3` unavailable) |
| Active Power Plan | `Balanced` | Displayed read-only via `powercfg /getactivescheme` |
| `Win32_PerfFormattedData_Counters_ThermalZoneInformation` | `\_TZ.TZ00` = `~27.9 °C` (`3010` tenths K) | Accessible without Admin (platform ACPI zone, not battery cell or CPU die temp) |
| `root\wmi:MSAcpi_ThermalZoneTemperature` | `Access denied` | Requires Administrator |
| `Win32_Fan` | No RPM exposed | Generic `Cooling Device` entry only |
| `LENOVO_GAMEZONE_DATA` / `LENOVO_UTILITY_DATA` | `Access denied` | Requires Administrator |
