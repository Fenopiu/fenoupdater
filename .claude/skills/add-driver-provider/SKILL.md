---
name: add-driver-provider
description: Step-by-step procedure to add or extend a driver/firmware source (provider) in Feno Updater - Dell, HP, Windows Update, Intel, NVIDIA, AMD, Lenovo... Use when the user asks to support a new vendor/catalog, add firmware support to a provider, or fix catalog parsing.
---

# Add a driver provider

A provider turns an official vendor catalog into `DriverCandidate`s for the scanned devices. Read `docs/SPEC.md` § 2–3 and `AGENTS.md` § Key abstractions first.

## 1. Research (do not skip)
Spawn the `catalog-researcher` agent for the vendor unless a spec already exists in `docs/providers/<vendor>.md`. Save its result as `docs/providers/<vendor>.md` (sources cited, UNVERIFIED items marked). If there is no machine-readable official source, stop and tell the user: no scraping.

## 2. Get a real fixture
Ask the user to run the fetch command from the spec (on the XPS/HP if the catalog depends on the model) and put a **trimmed** real sample in `tests/fixtures/<vendor>/`. Keep only the entries needed by tests, plus one entry for a different model/OS to test filtering. Never invent the format.

## 3. Implement in Core (platform-neutral)
- `src/FenoUpdater.Core/Providers/<Vendor>/<Vendor>CatalogParser.cs`: pure parsing, `Stream` in → records out, no I/O, no Windows APIs. Use `XmlReader`/`System.Text.Json` with DTD processing disabled.
- `<Vendor>DriverProvider.cs` implementing `IDriverProvider`:
  - `SourceId` (lower-case, stable: it appears in the CLI `--source` and settings).
  - `SourceKind` (Oem / WindowsUpdate / ComponentMaker) → drives priority per SPEC §3.2.
  - `IsApplicable(SystemInfo)`: e.g. manufacturer is Dell.
  - `GetCandidatesAsync`: match by Hardware ID then Compatible ID, filter OS build/architecture, map package version → INF `DriverVersion` (document the mapping if they differ), set `IsFirmware` for BIOS/firmware/dock/EC packages, fill SHA-256, size, reboot flag, silent-install command.
- Catalog download goes through the shared `ICatalogCache` (HTTPS, ETag/If-Modified-Since, vendor domain allow-list). Add the domain to the allow-list.
- If the provider needs Windows APIs (e.g. WUA), put the implementation in `FenoUpdater.Windows/Providers/` and keep only the interface use in Core.

## 4. Register
Add it to the provider registry (DI) and to the source priority table. Add the `--source` value to CLI help and `localize` the display name ("Dell", "Windows Update"…).

## 5. Tests (`tests/FenoUpdater.Core.Tests/Providers/<Vendor>/`)
At minimum:
- parses the fixture; correct count, versions, hashes;
- matching by Hardware ID and by Compatible ID; no match for a different model/OS/arch;
- firmware entries flagged `IsFirmware`;
- source detection: installed version equal to a catalog version → this source (Certain), equal in two catalogs → Probable with priority;
- malformed/empty catalog → empty result + logged warning, never a crash.

## 6. Verify
- `dotnet build` and `dotnet test --project tests/FenoUpdater.Core.Tests`: report real output.
- Run the `safety-reviewer` agent on the diff (downloads/integrity).
- Use the `windows-test-runbook` skill to give the user the checks to run on the real machine (`fenoupdater list --source <id> --json --dry-run`).
