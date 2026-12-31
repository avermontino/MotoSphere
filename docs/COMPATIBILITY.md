# Supported Devices & Compatibility

MotoSphere uses **runtime capability detection** — every hardware control checks whether your laptop actually supports it before enabling. Unsupported features are safely disabled or clearly labeled.

## Device Status Summary

| Device | Status | Notes |
| :--- | :--- | :--- |
| **Motorola Moto Book 60** | **Supported** | Built for Moto Book 60. Standard Windows features, **Conservation Mode (~80%)**, and **Fn Lock** supported where the compatible driver is present. |
| **Motorola Moto Book 60 Pro** | **Supported** | Tested on Moto Book 60 Pro. |
| **Other Devices** | **Not preferred** | Not preferred for other devices, though if it works on your laptop, please let us know via GitHub Issues. |

## Feature-by-Feature Status (Moto Book 60 / Moto Book 60 Pro)

| Feature | Tested Result |
| :--- | :--- |
| System overview (CPU, GPU, RAM, storage, BIOS, OS, uptime) | Works (read-only) |
| Live RAM % & ACPI thermal zone (`\_TZ.TZ00`) | Works (read-only) |
| Display resolution, refresh rate (`120 Hz`), DPI scaling, HDR status | Read verified; write guarded by 15s auto-rollback |
| Microphone list, default badge, mute, input level, peak meter | Read verified; audio is never recorded |
| Battery %, health, design/full capacity, cycle count, voltage | Works (real Win32 `IOCTL_BATTERY_*`) |
| Battery power rate (`+ W` / `- W`) | AC idle (`0.00 W`) verified; active `+ W` / `- W` varies by firmware & charger state |
| Battery cell temperature | **Not Reported by Firmware** on units where the battery API does not expose it |
| Conservation Mode (~80%) & No Limit (100%) | **Works** (round-trip verified via signed `\\.\EnergyDrv`) |
| Keyboard Fn Lock | **Works** (round-trip verified via signed `\\.\EnergyDrv`, synced with `Fn + Esc`) |
| Windows Power Plan info | Works (read-only) |
| CPU / GPU core temps & fan RPM | Not included (unprivileged Windows APIs do not expose them safely) |

## Help Expand Compatibility

If you test MotoSphere on a **Moto Book 60 Pro** or another Moto Book model, please open a [GitHub Issue](https://github.com/avermontino/MotoSphere/issues) with your **model name, BIOS version, and Windows 11 build** (do not post serial numbers).
