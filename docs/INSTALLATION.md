# Installation Guide

## Quick Install (Recommended)

1. Download the latest Windows x64 installer:  
   **[Download MotoSphere for Windows](https://github.com/avermontino/MotoSphere/releases/latest/download/MotoSphere-Setup-win-x64.exe)**
2. *(Optional but recommended)* Verify the file's SHA-256 checksum against the value listed on the [Releases](https://github.com/avermontino/MotoSphere/releases) page:
   ```powershell
   Get-FileHash .\MotoSphere-Setup-win-x64.exe -Algorithm SHA256
   ```
3. Double-click `MotoSphere-Setup-win-x64.exe` and follow the setup wizard.
   - Installs **per-user** into `%LOCALAPPDATA%\Programs\MotoSphere` (**no administrator password required**).
   - Creates a **Start Menu** shortcut (and optional **Desktop** shortcut).
   - **.NET 9 is already bundled** — you do not need to download anything extra.
4. If Windows SmartScreen appears (*"Windows protected your PC"*), click **More info → Run anyway** (releases are currently unsigned).
5. Launch **MotoSphere** from your Start Menu or Desktop.

## Upgrading from an Older MotoPanel Build

- MotoSphere `v1.0.1` uses a new clean application ID and data directory (`%LOCALAPPDATA%\MotoSphere\`).
- Before installing `v1.0.1`, **uninstall any older `MotoPanel` / earlier preview build** via **Windows Settings → Apps → Installed apps** so you do not end up with duplicate entries.
- Your old folder `%LOCALAPPDATA%\MotoPanel\` is left untouched unless you delete it manually.

## Uninstalling

1. Open **Windows Settings → Apps → Installed apps**.
2. Find **MotoSphere** → click **`⋯` → Uninstall**.
3. If you also want to remove saved preferences, battery history, and logs, delete `%LOCALAPPDATA%\MotoSphere\`.
