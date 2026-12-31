# Changelog

## v1.0.1 (2026-12-31)

- Full **MotoSphere** rebrand across solution, namespaces, executable (`MotoSphere.exe`), installer, shortcuts, tray menu, and local data folder (`%LOCALAPPDATA%\MotoSphere\`).
- Integrated transparent multi-resolution **MotoSphere** logo (`16`–`256 px` ICO + `1024 px` PNG).
- Switched release build to **self-contained `.NET 9` (`win-x64`)** so users do not need to install .NET separately.
- Fixed window close lifecycle (`Minimize to System Tray` now **off** by default so `X` exits completely) and added single-instance window restore/focus signaling + crash-recovery mutex handling.
- Improved battery rate handling (`+` charging / `-` discharging, honest AC idle detection, capacity-delta estimated fallback clearly labeled, and `Rate Unavailable` instead of fake `0 W`).
- Removed OEM `Fn + Q` performance-mode UI/controls while preserving read-only Windows Power Plan info, **Conservation Mode (~80% / No Limit)**, and **Fn Lock**.
- Prepared repository for GitHub under **Source-Available Proprietary Freeware** license (`Ayush Kumar`, `@avermontino`).

## v1.0.0 (2026-12-31)

- Initial release with real Windows hardware discovery, display management (resolution, refresh rate, DPI scaling, HDR with 15s rollback), microphone controls, battery telemetry/health, Conservation Mode, Fn Lock, themes, and local history charts.
