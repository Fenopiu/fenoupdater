# Feno Updater

🇮🇹 [Leggi in italiano](docs/it/README.md)

Open-source driver updater for Windows 10 and 11, with a GUI and a command-line interface.

Feno Updater scans your hardware, shows which drivers you have installed and **where they came from** (PC maker, Windows Update, component maker), and finds newer or older versions in **official vendor catalogs** only. You can update everything with one click (staying on the same source), pick a specific version, or roll back.

> **Status:** early development. Not ready for use yet.

## Planned features (v1)

- Driver scan with clear "installed vs available" view and the current source of each driver
- Sources: Dell, HP, Windows Update (more to come)
- "Update all" that stays on each driver's current source; explicit confirmation for any source change
- Per-driver version choice, including downgrade, and optional hiding of a specific Windows Update driver
- Safety first: SHA-256 + signature verification, driver backup, recommended restore point, no automatic reboot
- BIOS/firmware shown separately, installable one at a time with power and BitLocker safeguards
- Accessible GUI (WCAG 2.2 AA target), English and Italian
- CLI `fenoupdater` with JSON output and scripting-friendly exit codes
- Optional scheduled scan; no telemetry

See the full [specification](docs/SPEC.md).

## Requirements

Windows 10 22H2 or Windows 11 (x64 or ARM64).

## Building

Requires the [.NET 11 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build FenoUpdater.slnx
dotnet test --project tests/FenoUpdater.Core.Tests
dotnet run --project src/FenoUpdater.Cli -- scan --demo   # preview with sample data, any OS
```

## Disclaimer

Updating drivers and especially firmware carries risk. Feno Updater is provided "as is", without warranty of any kind; see [LICENSE](LICENSE).

## License

[MIT](LICENSE)
