---
name: windows-test-runbook
description: Produce a manual test checklist for the user to run on the real Windows test machines (Dell XPS on Windows 11, HP on Windows 10) for a Feno Updater feature or change, including accessibility checks and what output to paste back. Use when code that touches Windows APIs, installation, GUI or CLI behaviour needs verification that cannot run on macOS or in CI.
---

# Windows test runbook

Claude cannot run Windows-only behaviour from macOS. This skill produces a checklist the user runs on the real machines, then interprets what they paste back.

## Machines
| Machine | OS | Use for |
|---|---|---|
| Dell XPS | Windows 11 | `dell` + `wu` providers, main dev box, firmware flow (dry run only unless the user decides otherwise) |
| HP | Windows 10 | `hp` + `wu` providers, Windows 10 compatibility |

## How to write the runbook
1. **Scope:** list what changed and which machine(s) are relevant.
2. **Preconditions:** build/publish command, whether to run as standard user or admin, whether to create a restore point first (always suggest it before any step that installs anything).
3. **Steps** numbered, each with: exact command or UI action, **expected result**, and **what to paste back** (prefer `--json` output and the log file from `%LOCALAPPDATA%\FenoUpdater\logs`).
4. Prefer **read-only and `--dry-run`** steps. Any step that really installs, rolls back, hides a WU update, suspends BitLocker or flashes firmware must be marked ⚠ and need an explicit "go" from the user. Firmware flashing is never part of a routine runbook.
5. **Accessibility pass** for GUI changes:
   - keyboard only: Tab/Shift+Tab/Enter/Space/Esc through the changed screen;
   - Narrator (Ctrl+Win+Enter): names of the changed controls are read with device and version;
   - High Contrast (Settings → Accessibility → Contrast themes → "Night sky" and "Desert");
   - Text size 200 % (Settings → Accessibility → Text size);
   - Accessibility Insights for Windows "FastPass" on the main window.
6. **Useful read-only inspection commands** to include when relevant:
   ```powershell
   pnputil /enum-devices /connected /drivers
   pnputil /enum-drivers
   Get-CimInstance Win32_PnPSignedDriver | Select DeviceName,DriverVersion,DriverDate,DriverProviderName,InfName,HardWareID | Sort DeviceName
   Get-CimInstance Win32_ComputerSystem | Select Manufacturer,Model,SystemSKUNumber
   Get-CimInstance Win32_BIOS | Select SMBIOSBIOSVersion,ReleaseDate
   ```
   Never ask the user to paste a BitLocker recovery key; for BitLocker checks ask only for `Get-BitLockerVolume | Select MountPoint,ProtectionStatus,KeyProtector` with key protector *types*.

## After the user reports back
Compare actual vs expected per step, list failures with probable cause and the fix, and update tests/fixtures if the real data differs from assumptions (e.g. a Hardware ID format seen only on the HP).
