# MotoSphere — Architecture Design

## Overview

MotoSphere is a single-process, offline-first Windows 11 desktop application built on a **Hybrid Native Architecture**:

- **Native Host (`src-dotnet/MotoSphere.App`)**: C# / .NET 9 (self-contained `win-x64`) Windows Forms host embedding **Microsoft Edge WebView2** (built into Windows 11), with a DWM dark/light title bar, optional system tray (`NotifyIcon`), single-instance window restore signaling, and zero background Windows services.
- **Hardware Abstraction Layer (`src-dotnet/MotoSphere.Core`)**: Decoupled interfaces and Windows-native providers using documented Win32, COM, SetupAPI, DisplayConfig, Core Audio, WMI/CIM, and allow-listed `\\.\EnergyDrv` (`AcpiVpc.sys`) calls. Fully unit-testable inside `tests/MotoSphere.Core.Tests`.
- **UI Frontend (`src/`)**: React 19 + TypeScript + Tailwind CSS + Lucide Icons + Recharts, built with Vite into `wwwroot/` and served strictly locally via WebView2 virtual host mapping (`https://motosphere.local/`). Zero external network calls.

## Directory Structure

```text
MotoSphere/
├── .github/                   # Issue templates & CI workflow
├── assets/branding/           # Transparent MotoSphere PNGs & multi-res ICO
├── docs/                      # User & developer documentation
├── scripts/                   # Build, installer, and logo processing scripts
├── src/                       # React + TypeScript + Tailwind UI
│   ├── assets/                # Bundled logo PNG
│   ├── components/            # Shared UI primitives
│   ├── pages/                 # SystemPage, BatteryPowerPage, AboutSettingsPage
│   ├── services/              # Typed WebView2 IPC client
│   ├── styles/                # Tailwind CSS & light/dark tokens
│   ├── types/                 # Shared TypeScript contracts
│   └── utils/                 # Formatting helpers & unit tests
├── src-dotnet/
│   ├── MotoSphere.Core/       # Hardware abstraction layer & providers
│   │   ├── Abstractions/      # Provider interfaces
│   │   ├── Models/            # Immutable DTOs & OperationResult<T>
│   │   ├── Providers/         # Win32, COM, WMI, and EnergyDrv providers
│   │   ├── Safety/            # LocalAuditLogger
│   │   └── Storage/           # Atomic LocalAppStore
│   └── MotoSphere.App/        # WinForms + WebView2 host, IPC router, tray
├── tests/
│   └── MotoSphere.Core.Tests/ # xUnit automated test suite
├── CHANGELOG.md
├── CONTRIBUTING.md
├── LICENSE
├── MotoSphere.sln
├── README.md
└── SECURITY.md
```

## Safety & Verification Pipeline

Every state-changing operation follows these safeguards:

1. **Capability Check** — Confirm provider reports `Supported`.
2. **Input Validation** — Reject out-of-range or unlisted values (e.g., modes not returned by `EnumDisplaySettingsW`).
3. **User Confirmation & Rollback** — Display mode changes include `CDS_TEST` validation and a 15-second auto-rollback modal; destructive actions require confirmation.
4. **Documented / Verified Execution** — Uses documented Windows APIs (`ChangeDisplaySettingsExW`, `DisplayConfigSetDeviceInfo`, `IAudioEndpointVolume::SetMute`) and strictly allow-listed `\\.\EnergyDrv` calls for Conservation Mode and Fn Lock only.
5. **Read-Back Verification** — Re-reads hardware/OS state after every write and reports the actual result.
6. **Local Logging** — Logs structured errors and actions locally to `%LOCALAPPDATA%\MotoSphere\logs\`.

## IPC Bridge (`window.chrome.webview`)

- Allow-listed command names routed inside `IpcRouter.cs` (no arbitrary shell execution).
- Strict Content Security Policy (`default-src 'self' https://motosphere.local; connect-src 'none'`).
- DevTools disabled in Release builds.
- Local user data stored solely in `%LOCALAPPDATA%\MotoSphere\`.
