# MotoSphere — Test Report (`v1.0.1`)

> Tested on **Motorola Moto Book 60 (`83NY` / `14IAH10`, BIOS `SFCN08WW`, Windows 11 Home Single Language Build `26300`)** running as **Standard User (no administrator rights)**.

## 1. Automated Unit Tests

| Test Suite | Tests | Passed | Failed | Result |
| :--- | :---: | :---: | :---: | :--- |
| Frontend (`vitest run` — `src/utils/format.test.ts`) | 4 | 4 | 0 | **PASS** |
| Backend (`dotnet test` — `MotoSphere.Core.Tests`) | 29 | 29 | 0 | **PASS** |

Covered scenarios:
- Battery health & wear calculation, clamping, null/zero guards
- Charging state resolution (`Charging`, `Discharging`, `Full`, `Not Charging`)
- Signed battery power rate (`+ 15.00 W` charging, `- 8.00 W` discharging, ACPI sign normalization, AC idle `0.00 W`, unknown/zero active rate → `Rate Unavailable`, reliable capacity-delta estimated fallback)
- `LenovoEnergyDrvClient` bitmask decoding (`GBMD` Conservation Mode & Rapid Charge support; `HALS` Fn Lock support & state)
- Default `MinimizeToTray = false`, settings persistence, polling interval clamping (`2–30s`), reset defaults
- Battery history append/load/clear preserving `null` temperature
- `OperationResult.Fail` safety assertions and formatting utilities

## 2. Live Hardware Verification (Moto Book 60 `83NY`)

| Provider / Feature | Observed Result | Status |
| :--- | :--- | :--- |
| `WindowsSystemProvider` | Real model (`MOTOROLA 83NY`), BIOS (`SFCN08WW`), CPU, GPU, RAM, NVMe SSD, `Elevated=False` | **PASS** |
| `WindowsBatteryProvider` | `L24M3PK2`, `60000 mWh` design, `59650 mWh` full (`99.42%` health), `38` cycles, AC idle `0.00 W`, temp `Not Reported by Firmware` | **PASS** |
| `WindowsPowerProvider` | Read-only active plan (`Balanced`) and sleep states (`S0 Low Power Idle`, `Hibernate`) | **PASS** |
| `WindowsDisplayProvider` (Read + Guard) | `2880×1800 @ 120 Hz`, `200%` scaling, `HDRSupported=True`, invalid mode `9999×9999@500Hz` safely rejected | **PASS** |
| `WindowsAudioProvider` (Read + Guard) | Active default microphone detected, invalid volume `150%` safely rejected | **PASS** |
| `WindowsSensorProvider` | Live RAM % and ACPI thermal zone `\_TZ.TZ00` (`~27.9 °C`) | **PASS** |
| `SetConservationMode` (Round-Trip) | `0x00860022 (True) → 0x00860000 (False) → 0x00860022 (True restored)` without Admin | **PASS** |
| `SetFnLock` (Round-Trip) | `False (Hotkeys Primary) → True (F1–F12 Primary) → False (restored)` without Admin | **PASS** |

## 3. Production Build & Packaging (`v1.0.1`)

| Check | Result |
| :--- | :--- |
| Frontend bundle (`vite build`) | **PASS** (logo asset bundled cleanly into `wwwroot/`) |
| Self-contained `.NET 9` publish (`dist\app\MotoSphere.exe`) | **PASS** (`coreclr.dll`, `WebView2Loader.dll`, `motosphere.ico`, `wwwroot/` present; `ProductName=MotoSphere`, `FileVersion=1.0.1.0`) |
| Inno Setup installer (`dist\installer\MotoSphere-Setup-1.0.1-win-x64.exe`) | **PASS** (`35.84 MB`, `37,579,894 bytes`, `PrivilegesRequired=lowest`) |
| SHA-256 Checksum | `C5AC34B227AED872C20402D75651EC7B470C35CF435B69EB7FBF70A0E0BEFD48` |
| Portable executable smoke test | **PASS** (`Title='MotoSphere'`, `~73.8 MB` working set, `0` leftover processes on window close) |
| Leftover branding / PII scan | **PASS** (zero usernames, serials, or stale `MotoPanel` code/UI references; only historical upgrade note in `docs/INSTALLATION.md`) |

## 4. Manual / Unverified Checks

The following require physical user interaction or separate test hardware and were **not** claimed as automated passes:
- Active **charging (`+ W`)** and **discharging (`- W`)** battery rates (physically plug/unplug charger and disable Conservation Mode above current % to test)
- Interactive UI toggles: display resolution/refresh rate + 15s rollback, HDR toggle, DPI scaling, mic mute/volume slider, and `Start with Windows`
- Clean install of the **final self-contained `MotoSphere-Setup-1.0.1-win-x64.exe`** on a Windows 11 PC **without** `.NET 9` pre-installed
- Compatibility testing on **Moto Book 60 Pro** and other Motorola laptop models
