# MotoSphere — Troubleshooting Guide

## 1. Windows SmartScreen shows "Windows protected your PC"
Because MotoSphere is an independent freeware utility without a paid code-signing certificate, Windows SmartScreen may warn on first launch. You can verify the installer's SHA-256 checksum from the GitHub Releases page and inspect the source code in this repository, then click **More info → Run anyway**.

## 2. How does Conservation Mode (~80% / No Limit) work?
MotoSphere communicates with the official signed `Lenovo ACPI-Compliant Virtual Power Controller` driver (`AcpiVpc.sys` / `\\.\EnergyDrv`) using allow-listed `VPC2004` `GBMD`/`SBMC` calls (`0x831020F8`). It requires no administrator privileges and re-reads the firmware bitmask to confirm every change. If your laptop does not have this driver or compatible firmware, the control remains disabled safely.

## 3. Why does Battery Cell Temp say "Not Reported by Firmware"?
On some Moto Book 60 series firmware, Windows' standard `IOCTL_BATTERY_QUERY_INFORMATION(BatteryTemperature)` API returns `ERROR_INVALID_FUNCTION` (code `1`), meaning the firmware does not report battery cell temperature to Windows. MotoSphere displays the live platform **ACPI Thermal Zone (`\_TZ.TZ00`)** honestly on the **System** tab instead of faking a battery temperature.

## 4. Why does Power Rate show `0.00 W` or `Rate Unavailable`?
- **`0.00 W` (`Idle (Holding on AC)`):** Your charger is connected and the battery is neither charging nor discharging (common when Conservation Mode or 100% full is reached).
- **`Rate Unavailable`:** The battery firmware did not report a valid rate while actively charging/discharging and there are not yet enough successive capacity samples to calculate an estimate. MotoSphere never shows a fake `0 W`.

## 5. How does Fn Lock work?
MotoSphere uses the signed `\\.\EnergyDrv` driver's `HALS`/`SALS` interface (`0x831020E8`) to read and toggle Fn Lock, staying synced with your keyboard's `Fn + Esc` shortcut.

## 6. Display change looked wrong or black
Wait **15 seconds** without clicking **Keep Changes**. MotoSphere automatically reverts to your previous resolution and refresh rate.

## 7. App hides instead of closing when clicking X
By default, clicking `X` **exits MotoSphere completely**. If you turned on **Minimize to System Tray** under **About**, clicking `X` hides MotoSphere to the system tray (on Windows 11, check the **`^`** chevron near the clock). Double-click the icon to reopen, or right-click and choose **Quit MotoSphere**.

## 8. "Desktop Host Not Connected" banner appears
You opened the HTML file directly in a browser instead of launching the installed desktop app. Always launch **MotoSphere** from the Start Menu or Desktop shortcut.

## 9. Local Data & Logs Location
- Settings & battery history: `%LOCALAPPDATA%\MotoSphere\`
- Diagnostic logs: `%LOCALAPPDATA%\MotoSphere\logs\`
