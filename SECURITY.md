# Security Policy

## Reporting a Vulnerability

If you discover a security or hardware-safety issue in **MotoSphere**, please email **avermontino@gmail.com** directly with:

- A clear description of the issue.
- Steps to reproduce.
- Affected version (e.g., `1.0.1`), laptop model, and Windows 11 build.

Please do not disclose unpatched vulnerabilities publicly until reviewed.

## Safety Guarantees

- Runs as a **Standard User** (`requestedExecutionLevel="asInvoker"`).
- **No** raw EC register writes, experimental ACPI writes, BIOS/UEFI changes, or unsigned kernel drivers.
- **No** telemetry, background Windows services, or external network connections (`connect-src 'none'`).
- Only official documented Windows APIs and allow-listed `\\.\EnergyDrv` calls are used.
