# Privacy Policy

MotoSphere is built to be **100% offline and private**.

- **Zero Telemetry:** MotoSphere collects no analytics, usage statistics, crash dumps, or hardware inventories.
- **Zero External Network Calls:** The embedded WebView2 interface enforces `connect-src 'none'` and blocks external navigation.
- **No Audio Recording:** Microphone controls read device state/peak levels and toggle Windows mute/volume only. Audio is **never** recorded, stored, or transmitted.
- **Local Storage Only:** All user preferences, battery chart history, and diagnostic logs stay on your device under `%LOCALAPPDATA%\MotoSphere\`:
  - `settings.json` — theme, polling frequency, startup & tray preferences.
  - `battery_history.json` — timestamp, charge %, power rate, and charging state (can be disabled or cleared inside **About**).
  - `logs/` — local error and action logs (can be disabled or cleared inside **About**).
- **No Admin Elevation:** Runs strictly as a standard Windows user (`asInvoker`).
- **Uninstall Cleanup:** Removing MotoSphere via Windows Settings leaves no background services running. You can delete `%LOCALAPPDATA%\MotoSphere\` anytime to erase all local data.
