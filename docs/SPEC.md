# Feno Updater — Product Specification

> Translations: [Italiano](it/SPEC.md)

Status: agreed design, 2026-12-21 (v1 = drivers only).
This document records **decisions**. Change it only when a decision changes, and say why in the commit.

## 1. Scope

- **Platform:** Windows 10 (22H2) and Windows 11, x64 and ARM64. macOS and Linux are out of scope: they have their own update mechanisms.
- **v1:** device drivers, BIOS/firmware detection and single-item firmware install, scheduled scans.
- **v2 (later):** installed software updates (via winget/COM APIs), winget distribution of Feno Updater itself.
- **Audience:** both non-technical home users (simple mode, default) and technicians (advanced mode + CLI).
- **UI languages:** Italian and English from day one; default = Windows display language, fallback English.
- **Licence:** open source (MIT), published on GitHub, releases via GitHub Releases.

## 2. Driver sources ("sources" / "channels")

Only **official machine-readable catalogs and APIs**. No HTML scraping of vendor websites.

| Source id | Kind | v1 | Notes |
|---|---|---|---|
| `dell` | PC maker (OEM) | ✅ | Dell Command Update catalog (XML, CAB) |
| `hp` | PC maker (OEM) | ✅ | HP SoftPaq / HP Image Assistant reference catalog (XML + CVA) |
| `wu` | Windows Update | ✅ | Windows Update Agent API (driver updates), Microsoft Update Catalog |
| `intel` | Component maker | ✅ informational | Intel Driver & Support Assistant data bundle ([intel.md](providers/intel.md)) |
| `nvidia` | Component maker | ✅ informational | Lookup service behind NVIDIA's driver search ([nvidia.md](providers/nvidia.md)) |
| `amd`, … | Component maker | later | AMD: link to the vendor page only (its versions cannot be compared with the installed one) |

Each source is a **provider** behind a common interface (see AGENTS.md).

**Informational versions.** Intel publishes only SHA-1 hashes and NVIDIA none, so §4.3 cannot be met. Their versions are **informational**:
- shown in the device row with the label "not installed by Feno Updater: get it from the <vendor> website" and a link to the vendor's official page;
- used to recognise the installed driver's source (§3.2);
- never downloaded, installed, recommended, or included in "Update all". The model enforces it: an informational version has no hash and no download address.
- if the installed driver is recognised only through informational data, "Update all" treats the source as unknown: an installable update from another source waits for confirmation as a source change (§3.3).

The component makers' endpoints are used by their own tools but are not documented public APIs: at most one request per catalog per scan, cached (Intel 24 h; NVIDIA product tables 7 days, driver lists 24 h), honest User-Agent, fail closed on any format change.

Test machines: Dell XPS (Windows 11), HP (Windows 10).

## 3. Version and source rules

### 3.1 What is an update
A candidate is an **update** only if its version is **higher** than the installed one **and** it matches a Hardware ID / Compatible ID of the device. Versions are compared as 4-part numeric `w.x.y.z` (DriverVer). Date is only a tie-breaker for display.

### 3.2 Current source detection
Windows does not record where a driver came from. Feno Updater infers it:

1. Exact version present in an OEM catalog for this device → that OEM.
2. Found in Windows Update install history → `wu`.
3. Inbox driver (provider "Microsoft", non-`oemNN.inf`) → treated as `wu`.
4. Exact version present in a component-maker catalog → that maker.

Confidence:
- **Certain**: single match.
- **Probable**: several sources match → pick the highest-priority one and say so ("Probable source: Dell (same version also offered by Intel)").
- **Unknown**: no match → "Source not determined".

Source priority (recommendation and display order): **PC maker → Windows Update → component maker**.

### 3.3 Generic "Update" button = same source
The generic update installs, for each device, **the latest version from the same source as the installed driver**:
- installed from Dell → latest Dell; from WU → latest WU; from Intel → latest Intel.
- Unknown source → do **not** update silently. Propose the recommended version (priority order) with a warning "This driver will switch to source X"; the user confirms or excludes it.

**Any source change always requires explicit confirmation** (GUI dialog; CLI `--allow-source-change`, otherwise skipped and reported).

The current source must be clearly visible next to the installed driver **before** any update is requested.

### 3.4 Per-driver choices
Each driver row shows **all** available versions from every source, each with its own "Update to this version" button and labels ("Recommended by Dell", "Newest (Intel, generic)"). Informational versions (§2) have a link to the vendor page instead of the button.

**Downgrade** ("Previous versions" section, visible in simple and advanced mode, button "Roll back to this version" + confirmation). Older versions come from:
1. local backups made by Feno Updater before each update;
2. other versions still present in the Windows driver store (`pnputil /enum-drivers`);
3. older versions still published by sources.

A downgrade is a forced, device-targeted install.

After a downgrade (or for any unwanted update), the user is **asked** (no pre-ticked box) whether to hide that specific update from Windows Update. If yes, it is hidden (WUA `IsHidden`) and added to the **Blocked updates** list, from which it can be unblocked. If no, nothing is done. The global "exclude drivers from WU" policy is never touched.

## 4. Installation safety

1. **Restore point: recommended, not mandatory.** Before installing, a prominent warning says it is strongly recommended, with a button to create one on user confirmation. If System Restore is disabled, offer to enable it (again only with consent).
2. **Backup** of the current driver (`pnputil /export-driver`) before every update → enables "Restore previous version".
3. **Integrity:** SHA-256 from the catalog **and** Authenticode signature must both verify, else the file is discarded. No override.
4. **Least privilege:** UI and scan run as a standard user. Installs run in a separate elevated helper process started via UAC only when needed.
5. **No automatic reboot.** Show "Restart required for N updates" with "Restart now / Later". CLI: dedicated exit code, `--reboot` opt-in.
6. **Sequential installs**, never parallel. A failure suspends dependent items (same package); independent items continue.

## 5. BIOS and firmware

- Detected and shown in a separate **"Firmware and BIOS"** section.
- **Never** included in the generic "Update" / "Update all". Installable **one at a time** only.
- Before installing, all of the following are enforced:
  - **Power (hard block):** AC connected **and** battery ≥ 30 %. If AC is unplugged during preparation, abort.
  - **BitLocker:** if enabled, show the recovery key prominently ("Show key", copy / print / save to USB) and explain it is needed to recover. If only a TPM protector exists, offer (with consent) to add a numerical recovery password. Mention cloud copies (aka.ms/myrecoverykey, Entra ID/AD) when present. The user must **type the last 6-digit group** of the key to proceed. BitLocker is **suspended automatically** for one reboot.
  - **Disclaimer:** an un-ticked checkbox "I install at my own risk and the authors are not liable for damage", plus a final button labelled "Install BIOS at my own risk".
- The recovery key is **never** logged or written to disk by the app.
- CLI: `fenoupdater firmware update <id> --accept-risk`; power checks cannot be bypassed.

## 6. GUI (WPF, .NET 11, Fluent theme)

- **Target: WCAG 2.2 AA** (AAA where cheap, e.g. body-text contrast).
- Main screen: machine model + Windows version header; last scan + "Scan again"; summary "N updates available" + **"Update all (N)"**; filter (default "With updates" / "All") and search; drivers grouped by category; each row shows installed version, date, **current source**, recommended update with "Update to this version", expandable "Other versions" and "Previous versions"; separate "Firmware and BIOS" section.
- **Update all** always opens a **summary** first: list, from → to, source, source changes to confirm, restore point offer.
- **Advanced mode:** sortable **table view** (Device, Category, Installed version, Date, Source, Recommended, Hardware ID, INF, Signer) + export CSV/JSON; technical details visible.
- Accessibility rules: see AGENTS.md § Accessibility.
- Themes: light, dark, high contrast — follow Windows settings.

## 7. CLI (`fenoupdater`)

```
fenoupdater scan
fenoupdater list [--all|--updates|--firmware] [--category <c>]
fenoupdater show <device-id>
fenoupdater update [<device-id> [--version X] [--source <id>]]
fenoupdater rollback <device-id> [--version X]
fenoupdater hide <device-id> --version X | unhide <device-id> | hidden
fenoupdater restore-point
fenoupdater firmware update <device-id> --accept-risk
fenoupdater schedule set daily|weekly|monthly|yearly|never
fenoupdater gui
```

Common options: `--json`, `--yes`, `--allow-source-change`, `--restore-point`, `--dry-run`, `--reboot`, `--elevate`, `--lang it|en`, `--no-color`.

- Interactive by default (same confirmations as the GUI). `--yes` = non-interactive; with `--yes` and no `--allow-source-change`, source-changing items are skipped and reported.
- Never self-elevates: without admin rights → exit 5 with a clear message, unless `--elevate`.
- Plain output when redirected or `--json`; honours `NO_COLOR`; no spinners/animations that disturb screen readers; never colour-only information.

| Exit code | Meaning |
|---|---|
| 0 | OK, nothing to do |
| 1 | Error |
| 2 | Updates available (`scan`) |
| 3 | Installed, restart required |
| 4 | Partial: some items failed, or (`scan`) a source could not be checked and there are no updates |
| 5 | Administrator rights required |

## 8. Privacy, background work, self-update

- **No telemetry.** Network traffic only to official catalogs, GitHub and, through Windows, the certificate revocation servers (CRL/OCSP) of the authorities that signed those catalogs. We send only what is needed to find drivers: the PC model to Dell, the graphics card model and the Windows version to NVIDIA. Never the full hardware list, serial numbers or personal data.
- Logs in `%LOCALAPPDATA%\FenoUpdater\logs`, no secrets; "Open log folder" button.
- Settings in `%APPDATA%\FenoUpdater\settings.json`, shared by GUI and CLI.
- **Scheduled scan:** on first run ask "Check for updates automatically?" → **Weekly (recommended)** / Daily / Monthly / Yearly / Never. Implemented as a per-user Windows Task Scheduler task running `fenoupdater scan --notify` (toast notification). No resident service, no tray icon.
- **Self-update:** on start, check GitHub Releases and **notify** with a link (opt-out in settings). No silent self-install.
