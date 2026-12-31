# Frequently Asked Questions (FAQ)

### Is MotoSphere an official Motorola app?
No. MotoSphere is an **independent utility** created by Ayush Kumar (`@avermontino`). It is **not affiliated with, sponsored by, or endorsed by Motorola or Lenovo**.

### Does it work on Moto Book 60 Pro?
It has **not been tested yet** on the Moto Book 60 Pro. Standard Windows features (system info, battery health, display, HDR, microphone) are expected to work on Windows 11 x64, and Conservation Mode / Fn Lock will enable automatically only if compatible firmware and the signed `AcpiVpc.sys` driver are present.

### Is MotoSphere safe for my laptop and battery?
Yes. MotoSphere runs as a **standard user** (no admin rights), performs **zero raw EC register writes**, **zero BIOS/UEFI changes**, and installs **no unsigned kernel drivers**. Display changes include a **15-second auto-rollback** safety prompt.

### Do I need to install .NET separately?
No. The `MotoSphere-Setup-win-x64.exe` installer is a **self-contained `.NET 9` build**, and WebView2 is built into Windows 11.

### Why does Windows SmartScreen show a warning?
Releases are not yet signed with a paid Code Signing Certificate, so Windows shows *"Windows protected your PC"* on first run. Verify the SHA-256 checksum on the Releases page and click **More info → Run anyway**.

### Why doesn't MotoSphere record or upload my microphone?
MotoSphere only accesses Windows Core Audio metadata, mute state, volume slider, and read-only peak level meter. It **never records, saves, or transmits audio** and blocks all external network connections.

### Why is there no CPU/GPU temperature or fan speed?
Windows 11 does not provide a safe, non-admin API for per-core CPU/GPU die temperatures or fan RPM. Accessing them typically requires kernel drivers, which MotoSphere prohibits for safety. You can view the live platform **ACPI Thermal Zone (`\_TZ.TZ00`)** on the **System** tab.

### Why does clicking X close the app instead of minimizing to the tray?
Closing `X` exits MotoSphere completely by default so it never gets silently stuck in the background. If you prefer tray mode, turn on **Minimize to System Tray** under **About**.

### Can I request a new feature?
Yes! Email **avermontino@gmail.com** with your idea and laptop model.
