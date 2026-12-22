# AGENTS.md — Feno Updater

Guide for AI coding agents (and humans) working on this repository.
Product decisions live in [docs/SPEC.md](docs/SPEC.md): read it before changing behaviour. If code and SPEC disagree, ask; do not silently pick one.

## What this is

Feno Updater is an open-source Windows 10/11 utility that scans the hardware, reads installed drivers, finds newer (and older) versions in **official vendor catalogs** (Dell, HP, Windows Update, later component makers), and installs them safely. It has a **GUI** (WPF) and a **CLI** (`fenoupdater`) built on the same core. v1 = drivers + firmware; installed software comes in v2.

## Tech stack

- C# 15 / **.NET 11** (supported until Nov 2028, same end date as .NET 10 LTS), nullable enabled, warnings as errors.
- GUI: **WPF** with the .NET Fluent theme, MVVM via `CommunityToolkit.Mvvm`.
- CLI: `System.CommandLine`.
- Windows APIs: WMI (`System.Management`), SetupAPI / `newdev.dll` P/Invoke (`UpdateDriverForPlugAndPlayDevices`), `pnputil`, Windows Update Agent COM API, `SRSetRestorePoint`, `Win32_EncryptableVolume`, `GetSystemPowerStatus`, Task Scheduler.
- Tests: xUnit v3 on Microsoft.Testing.Platform (set in `global.json`), built-in `Assert.*` only.
- Package versions are central in `Directory.Packages.props`; shared build settings in `Directory.Build.props` (warnings as errors, `EnableWindowsTargeting`).
- Localisation: `.resx` resources, `it` and `en` (neutral = `en`).

## Solution layout (target)

```
FenoUpdater.slnx
src/
  FenoUpdater.Core/        net11.0         platform-neutral: models, version compare, source policy,
                                            catalog parsers (Dell/HP XML), update planner, interfaces
  FenoUpdater.Windows/     net11.0-windows WMI scanner, driver store, installer, WUA provider,
                                            restore point, BitLocker, power, scheduler, toasts
  FenoUpdater.Elevated/    net11.0-windows elevated helper exe (installs, restore point, BitLocker ops)
  FenoUpdater.Cli/         net11.0-windows `fenoupdater.exe`
  FenoUpdater.Gui/         net11.0-windows `FenoUpdater.exe` (WPF)
tests/
  FenoUpdater.Core.Tests/        runs everywhere (macOS, Linux, Windows CI)
  FenoUpdater.Windows.Tests/     Windows only
  fixtures/                       real vendor catalogs, trimmed (see tests/fixtures/README.md)
docs/SPEC.md                      product decisions
docs/providers/<id>.md            one research + design note per driver source
```

`Core` must **not** reference Windows-only APIs. Everything Windows-specific sits behind an interface in `Core` and is implemented in `FenoUpdater.Windows`. This keeps Core + its tests buildable and runnable on macOS.

## Key abstractions (Core)

- `Device`: InstanceId, friendly name, category, HardwareIds, CompatibleIds, installed `DriverInfo` (version, date, provider, INF, signer).
- `DriverVersion`: 4-part numeric, `IComparable`. Never compare versions as strings.
- `SourceId`: `dell`, `hp`, `wu`, `intel`, … ; `SourceKind`: Oem | WindowsUpdate | ComponentMaker.
- `IDriverProvider`: `SourceId`, `IsApplicable(SystemInfo)`, `GetCandidatesAsync(devices, ct)` → `DriverCandidate` (version, date, source, download URL, SHA-256, size, matching HW IDs, package id, `IsFirmware`, reboot required).
- `SourceDetector`: infers the installed driver's source + confidence (Certain/Probable/Unknown) per SPEC §3.2.
- `UpdatePlanner`: builds the plan for "Update all" (same-source rule, source-change flags, firmware excluded) and for a single choice.
- `IDriverInstaller`, `IRestorePointService`, `IBitLockerService`, `IPowerService`, `IWindowsUpdateHider`, `IScheduler`: implemented in `FenoUpdater.Windows`, faked in tests.

## Non-negotiable safety invariants

Any change touching install, elevation, firmware or BitLocker must keep all of these. The `safety-reviewer` agent checks them.

1. No HTML scraping; only official catalogs/APIs.
2. A downloaded file is installed only if **SHA-256 matches the catalog and the Authenticode signature is valid**. No bypass flag, not even for debugging.
3. The elevated helper **re-downloads or re-verifies** everything itself and never trusts paths or hashes coming unchecked from the unelevated process. Its working cache is an admin-only ACL folder under `%ProgramData%\FenoUpdater`.
4. GUI and scan never run elevated. CLI never self-elevates without `--elevate`.
5. "Update all" never includes firmware/BIOS and never changes source without explicit confirmation.
6. Firmware: power hard block (AC + battery ≥ 30 %), BitLocker key shown + last-6-digits confirmation + automatic suspension, un-ticked disclaimer. Power checks are not bypassable from the CLI.
7. The BitLocker recovery key is never logged, persisted or sent anywhere.
8. Never reboot automatically. Never install in parallel.
9. Restore point is offered, never created or enabled without consent.
10. Never touch global Windows Update policies; only hide single updates after explicit consent.
11. No telemetry. Logs contain no secrets and no personal data beyond what is needed to debug.

## Accessibility (WCAG 2.2 AA)

- Every interactive control has an `AutomationProperties.Name` that is unique and contextual ("Update Intel Wi-Fi 6E AX211 to 23.40.0", not "Update").
- Status is never colour-only: icon + text + colour.
- Use theme resources (`SystemColors`/Fluent brushes); no hard-coded colours. Verify in Windows High Contrast themes.
- Full keyboard operability, logical tab order, visible focus (≥ 2 px, 3:1 contrast), no keyboard traps; access keys on primary actions.
- Hit targets ≥ 24×24 px; text scales to 200 % (Windows "Text size") without clipping. Use `TextWrapping`, avoid fixed heights.
- Long operations: progress exposed via UIA (live region / `AutomationProperties.LiveSetting`), cancellable, never time-limited.
- Dialogs: focus moves into the dialog, returns to the origin on close; destructive/risky buttons are never the default button.
- CLI: no colour-only meaning, honour `NO_COLOR`, no spinners when stdout is not a TTY, plain text with `--json` or redirected output.
- All user-visible strings come from `.resx` (it + en). No string concatenation for sentences: use format strings. Avoid singular/plural traps: prefer "Devices found: {0}" over "{0} devices found".
- Status messages use the `a11y:LiveRegion.Announce` attached property (WPF does not announce text changes by itself). Never bind `AutomationProperties.Name` to the same text.
- `IsDefault` only on read-only actions; never on install/update/firmware buttons. Access keys (`_`) live in the localised string.

The `accessibility-reviewer` agent audits XAML and CLI output against this list.

## Development environment

- The project is scaffolded on **macOS** and developed mainly on a **Windows 11 Dell XPS**. It is also tested on a **Windows 10 HP**.
- On macOS: `Core`, `Core.Tests` and compiling (not running) the Windows projects work. Set `<EnableWindowsTargeting>true</EnableWindowsTargeting>` (in `Directory.Build.props`) so WPF and `-windows` projects build.
- Anything that calls Windows APIs must be verified on the real machines; see the `windows-test-runbook` skill.

## Commands

```bash
dotnet build FenoUpdater.slnx
dotnet test --project tests/FenoUpdater.Core.Tests       # any OS
dotnet test --project tests/FenoUpdater.Windows.Tests    # WMI tests are skipped outside Windows
dotnet run --project src/FenoUpdater.Cli -- scan --json
dotnet run --project src/FenoUpdater.Cli -- scan --demo --lang it   # sample data, works on macOS
dotnet run --project src/FenoUpdater.Gui                            # Windows only
dotnet format FenoUpdater.slnx --verify-no-changes
```

CI (`.github/workflows/ci.yml`) builds and runs both test projects on `windows-latest` for every push and pull request.

## Conventions

- Code, comments, commit messages, docs: **English**. UI strings: `.resx` in `en` and `it`.
- **Doc translations** live in `docs/<lang>/` with the same file names (`docs/it/SPEC.md`, `docs/it/README.md`; a future language → `docs/<lang>/`). English is authoritative. When you change an English doc, update every translation in the same change. `AGENTS.md`, `CLAUDE.md` and `.claude/` stay English-only (they are for agents).
- Async all the way with `CancellationToken`; no `.Result`/`.Wait()`.
- No `Process.Start` with string-concatenated arguments: use `ArgumentList`.
- Parsers get tests with trimmed **real** catalog samples in `tests/fixtures/`, never invented formats.
- New provider → follow the `add-driver-provider` skill.
- Keep CLI and GUI behaviour identical: both call the same Core services (`ScanService`, `UpdatePlanner`); no business logic in view models or command handlers.
- GUI strings: the strongly typed resource generator does not run in WPF's markup-compile pass, so `src/FenoUpdater.Gui/Resources/Strings.cs` is hand-written: add a property for every new key. CLI uses the generated class.
- Fail closed: a candidate without a valid SHA-256 cannot be constructed (except Windows Update and *informational* candidates, which can have neither a hash nor a download URL and are never planned or installed); `UpdatePlan.Items` only ever contains installable items, source changes wait in `PendingConfirmation`.
- Conventional Commits (`feat:`, `fix:`, `docs:` …). Small PRs.
