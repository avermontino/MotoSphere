<div align="center">
  <img src="assets/branding/motosphere-logo-256.png" alt="MotoSphere Logo" width="112" height="112" />
  <h1>MotoSphere</h1>
  <p><strong>Lightweight Windows 11 control center for supported Motorola MotoBook laptops.</strong></p>
  <p>Battery health, Conservation Mode (~80%), display controls, Fn Lock, microphone toggle, and real system info — all in one offline, privacy-first app.</p>

  <br />

  <a href="https://github.com/avermontino/MotoSphere/releases/latest/download/MotoSphere-Setup-win-x64.exe">
    <img alt="Download MotoSphere for Windows" src="https://img.shields.io/badge/DOWNLOAD%20FOR%20WINDOWS-v1.0.1%20%E2%80%A2%20x64-0067C0?style=for-the-badge&logo=windows11&logoColor=white" height="44" />
  </a>

  <br /><br />

  <p>
    <a href="https://github.com/avermontino/MotoSphere/actions/workflows/build.yml"><img alt="Build &amp; Test" src="https://github.com/avermontino/MotoSphere/actions/workflows/build.yml/badge.svg" /></a>
    <img alt="Version 1.0.1" src="https://img.shields.io/badge/version-1.0.1-0067C0" />
    <img alt="Platform Windows 11 x64" src="https://img.shields.io/badge/platform-Windows%2011%20x64-0078D4" />
    <img alt=".NET 9 Self-Contained" src="https://img.shields.io/badge/.NET%209-Included-512BD4" />
    <img alt="Source-Available Proprietary Freeware" src="https://img.shields.io/badge/license-Proprietary%20Freeware-amber" />
  </p>

  <p><sub>No administrator rights required • .NET 9 bundled • Zero telemetry • Built for Motorola Moto Book 60 &amp; Moto Book 60 Pro</sub></p>
</div>

---

> **Independent Project Notice:** MotoSphere is an independent community-shared utility created by **Ayush Kumar** ([@avermontino](https://github.com/avermontino)). It is **not** an official Motorola or Lenovo product and is **not** affiliated with, sponsored by, or endorsed by Motorola.

---

## What is MotoSphere?

MotoSphere is a simple, lightweight desktop app that gives you **real hardware information and safe everyday controls** for your laptop without bloatware, background services, or cloud tracking.

It follows three core rules:
- **Real Data Only** — If your laptop does not report a sensor, MotoSphere tells you honestly instead of guessing.
- **Verified Controls** — After changing a setting, MotoSphere re-reads Windows or your laptop driver to confirm it actually worked.
- **Safety First** — No risky BIOS edits, no raw firmware writes, no unsigned kernel drivers, and no administrator password needed.

## Download for Windows

| Item | Details |
| :--- | :--- |
| **Direct Installer Link** | **[MotoSphere-Setup-win-x64.exe](https://github.com/avermontino/MotoSphere/releases/latest/download/MotoSphere-Setup-win-x64.exe)** |
| **Latest Version** | `v1.0.1` |
| **Architecture** | Windows 11 (`64-bit / x64`) |
| **Installer Size** | `35.84 MB` (`.NET 9` included inside) |
| **All Releases & Checksums** | [GitHub Releases](https://github.com/avermontino/MotoSphere/releases) |

> **Tip:** The download button always points to the latest release installer (`MotoSphere-Setup-win-x64.exe`).

## Features

### System
- **System Information** — View your real laptop model, processor, graphics, memory modules, NVMe SSD health, drive usage, BIOS version, Windows build, and uptime.
- **Live Memory & Thermal Zone** — Monitor live RAM usage and your system's ACPI thermal zone (`\_TZ.TZ00`) without installing kernel drivers.
- **Display Controls** — Switch between supported screen resolutions and refresh rates (validated safely with a **15-second auto-rollback** timer), adjust DPI scaling, and toggle HDR on HDR-capable screens.
- **Fn Lock Toggle** — Switch your top row between **F1–F12** and **Media / Hotkeys** directly in software (synced with `Fn + Esc` on supported hardware).
- **Microphone Controls** — See active microphones, mute/unmute instantly, adjust input volume, and watch a live peak level bar. Audio is **never** recorded or uploaded.

### Battery & Power
- **Battery Overview** — Live battery percentage, charging / discharging / holding status, AC adapter connection, voltage (`V`/`mV`), and estimated remaining time.
- **Battery Power Rate** — Shows real signed wattage (`+ W` when charging, `- W` when discharging, `0.00 W` when genuinely idle on AC), an explicitly labeled estimate only when reliable capacity samples exist, or `Rate Unavailable`.
- **Battery Health & Cycle Count** — Clearly separates Design Capacity, Full Charge Capacity, and Remaining Capacity, showing Health %, Wear %, and firmware-reported cycle count.
- **Charging Mode (Conservation ~80%)** — Switch between **Conservation (~80%)** to protect long-term battery health when plugged in and **No Limit (100%)** for full travel runtime (on supported hardware).
- **Windows Power Plan Info** — View your active Windows power plan and supported sleep states (read-only).
- **Local Battery Charts** — Real-time history graphs for battery percentage and charging/discharging rate stored only on your laptop.

### About & Settings
- **Light, Dark & System Themes** — Syncs cleanly with the Windows 11 title bar.
- **Clean Exit & Optional Tray Mode** — Clicking `X` exits MotoSphere completely by default. You can optionally enable **Minimize to System Tray**, **Start with Windows**, AC/DC tray notifications, and custom refresh intervals.
- **Smart Single-Instance** — Launching MotoSphere while it is already open brings your existing window to the front instead of showing an error.

## Screenshots / Preview

| Battery &amp; Power | About &amp; Settings |
| :---: | :---: |
| <img src="assets/screenshots/battery-power.jpg" alt="MotoSphere Battery and Power screen showing live battery percentage, health, cycle count, Conservation Mode (~80%), and Windows power plan" width="100%" /> | <img src="assets/screenshots/about-settings.jpg" alt="MotoSphere About and Settings screen showing monitoring frequency, privacy toggles, version, and local data paths" width="100%" /> |
| Real battery telemetry, health/wear, cycle count, Conservation Mode (~80%), and read-only Windows power plan info. | Privacy controls, monitoring frequency, theme/version info, and local storage paths *(Windows username redacted to `<user>`)*. |

## Supported Devices and Compatibility

Built specifically for **Motorola Moto Book 60** and **Motorola Moto Book 60 Pro** laptops.

| Device | Status | Notes |
| :--- | :--- | :--- |
| **Motorola Moto Book 60** | **Supported** | Built for Moto Book 60. Core Windows features, battery telemetry/health, display controls, microphone controls, Conservation Mode (~80%), and Fn Lock. |
| **Motorola Moto Book 60 Pro** | **Supported** | Built for Moto Book 60 Pro (see testing note at the bottom of this page). |
| **Other Laptops / Devices** | **Not preferred** | Not preferred for other devices. However, if it works on your laptop, please let us know via [GitHub Issues](https://github.com/avermontino/MotoSphere/issues). |

See full details in **[docs/COMPATIBILITY.md](docs/COMPATIBILITY.md)** and **[docs/FEATURE_COMPATIBILITY.md](docs/FEATURE_COMPATIBILITY.md)**.

## Installation

1. Click **[Download for Windows](https://github.com/avermontino/MotoSphere/releases/latest/download/MotoSphere-Setup-win-x64.exe)**.
2. Run `MotoSphere-Setup-win-x64.exe` (**no admin rights required**).
3. If Windows SmartScreen appears (*"Windows protected your PC"*), click **More info → Run anyway** (the installer is currently unsigned).
4. Open **MotoSphere** from the Start Menu or Desktop shortcut.

Full step-by-step instructions (including SHA-256 verification and uninstalling): **[docs/INSTALLATION.md](docs/INSTALLATION.md)**

## System Requirements

- **Operating System:** Windows 11 (`64-bit / x64`)
- **.NET 9 Runtime:** **Already included** in the installer (no separate download required)
- **Microsoft Edge WebView2 Runtime:** Built into Windows 11
- **Privileges:** Standard Windows user (no administrator password required)

## Frequently Asked Questions

Common questions about safety, compatibility, SmartScreen, microphone privacy, and battery sensors are answered in **[docs/FAQ.md](docs/FAQ.md)**.

## Troubleshooting

Having trouble with SmartScreen, tray mode, Conservation Mode, display settings, or power rate readings? See **[docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md)**.

## Known Limitations

- **Unsigned Installer:** Releases are not yet signed with a paid Code Signing Certificate, so Windows SmartScreen may show a first-run warning.
- **Battery Cell Temperature:** Some Moto Book 60 series firmware does not report battery cell temperature through Windows' standard battery API (`ERROR_INVALID_FUNCTION`). MotoSphere displays `Not Reported by Firmware` instead of fabricating a value.
- **No CPU/GPU Core Temps or Fan RPM:** Safe, non-admin Windows APIs do not expose per-core CPU/GPU die temperatures or fan RPM. Only the platform ACPI thermal zone (`\_TZ.TZ00`) is shown.
- **Hardware-Dependent Controls:** Conservation Mode (~80%) and Fn Lock require a compatible signed `Lenovo ACPI-Compliant Virtual Power Controller` (`AcpiVpc.sys` / `\\.\EnergyDrv`) driver.
- **No OEM `Fn + Q` Switching:** Proprietary `Fn + Q` performance-mode switching is not included; only read-only Windows power plan information is shown.

## Privacy and Security

- **100% Offline** — Zero telemetry, zero analytics, zero cloud sync, zero external network calls (`connect-src 'none'`).
- **No Audio Recording** — Microphone controls never record, save, or transmit sound.
- **Local Data Only** — Settings, battery history, and optional diagnostic logs stay in `%LOCALAPPDATA%\MotoSphere\` and can be cleared anytime from **About**.
- **Safety Guarantee** — Standard-user execution (`asInvoker`), allow-listed `\\.\EnergyDrv` calls only, no raw EC writes, no BIOS edits, no background Windows services.

Read more: **[docs/PRIVACY.md](docs/PRIVACY.md)** • **[SECURITY.md](SECURITY.md)**

## License

**Source-Available Proprietary Freeware** — Copyright © 2026 **Ayush Kumar** ([@avermontino](https://github.com/avermontino)).

MotoSphere is **not** open-source software (source code is publicly viewable for transparency and inspection only). See the full **[LICENSE](LICENSE)** file for exact terms.

| Action | Status |
| :--- | :--- |
| Download MotoSphere | Free |
| Use MotoSphere (personal use) | Free |
| View source code | Allowed |
| Submit bug reports | Allowed |
| Send feature requests | Allowed via email (`avermontino@gmail.com`) |
| Modify or patch source code | Not allowed |
| Redistribute under another name | Not allowed |
| Reuse/copy code into other projects | Not allowed |
| Publish modified or forked versions | Not allowed |
| Commercial sale | Not allowed without written permission |

## Contributing

Because MotoSphere is proprietary freeware, code pull requests and derivative forks are not accepted. You can still help by:
- **Reporting bugs or sharing compatibility results** via [GitHub Issues](https://github.com/avermontino/MotoSphere/issues)
- **Sending feature requests or security reports** via email: **avermontino@gmail.com**

See **[CONTRIBUTING.md](CONTRIBUTING.md)** for details.

---

<details>
<summary><strong>For Developers (Build &amp; Technical Docs)</strong></summary>

- [Architecture Overview](docs/ARCHITECTURE.md)
- [Hardware Discovery Notes](docs/HARDWARE_DISCOVERY.md)
- [Test Report (`v1.0.1`)](docs/TEST_REPORT.md)
- [Changelog](CHANGELOG.md)

Prerequisites: **Node.js 20+**, **.NET 9 SDK**, and **Inno Setup 6** (optional, for installer packaging).

```powershell
npm.cmd install
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1
```
</details>

---

<sub>Tested on **Motorola Moto Book 60 Pro**.</sub>
