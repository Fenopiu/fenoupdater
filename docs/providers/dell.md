# Dell provider (`dell`)

> Translations: [Italiano](../it/providers/dell.md)

Source: the **Dell Command Update catalogs** published on `downloads.dell.com`. Researched on 2026-12-21 against the real catalogs (index version 2026.12.18). "Observed" means seen in the real files; **UNVERIFIED** items still need confirmation.

## Entry points

| What | URL | Notes |
|---|---|---|
| Index | `https://downloads.dell.com/catalog/CatalogIndexPC.cab` | Refreshed every Tuesday and Friday ([Dell KB 000453493](https://www.dell.com/support/kbdoc/en-us/000453493/dell-client-commercial-pcs-update-catalog-cadences)). About 455 KB. `dl.dell.com` returns 403 to scripts. |
| Per-model catalog | `https://{baseLocation}/{ManifestInformation@path}` from the index, e.g. `…/FOLDER15361626M/1/XPS_Notebook_0C87.cab` | About 265 KB CAB containing about 5 MB of XML. The SHA-256 in the index matches the CAB (observed). |
| Big catalog | `https://downloads.dell.com/catalog/CatalogPC.cab` | Updated quarterly. **Not used.** |

- **Choosing the catalog:** match the machine's system id against `GroupManifest/SupportedSystems/Brand/Model@systemID` (always `systemIDType="BIOS"`). The system id comes from `Win32_ComputerSystem.SystemSKUNumber`, e.g. `0C87`. **Verified** on the XPS 15 9570 test machine: `SystemSKUNumber` = `087C` = index `systemID`. Do not rely on the model name: it is not unique, and older entries are named only "9570", not "XPS 15 9570".
- The XML is **UTF-16LE with BOM**. Default namespace `openmanage/cm/dm`.

## Per-model catalog format

`SoftwareComponent` attributes:
- `releaseID` / `packageID`: e.g. `D8XNH`
- `vendorVersion`, `dellVersion`
- `releaseDate`: English text such as "June 04, 2021"; use the ISO `dateTime` attribute instead
- `path`: relative to `baseLocation`
- `size`: bytes

Children:

| Element | Use |
|---|---|
| `Name/Display`, `Description/Display` | Text in English |
| `ComponentType@value` | `DRVR` driver, `BIOS`, `FRMW` firmware, `APAC` application (out of scope in v1) |
| `Category@value` | e.g. NI network, AU audio, VI video, BI BIOS, CS chipset |
| `SupportedDCHDevices/Device` | One per INF: `infType` (base / extension / component / app), **`version` = INF DriverVer**, and hardware ids from `<Generic>` and **`<PCIInfo vendorID deviceID subVendorID subDeviceID>`** |
| `SupportedDevices/Device` | **Legacy (non-DCH) packages**, common in older models: `componentID`, a name and optionally `<PCIInfo>`; no per-INF version. Read only when `SupportedDCHDevices` is absent. |
| `SupportedSystems/Brand/Model@systemID` | Models the package applies to |
| `SupportedOperatingSystems/OperatingSystem` | `osCode` + `osArch` |
| `Criticality@value` | 1 Recommended, 2 Urgent, 3 Optional, 4 Urgent - Security Fix |
| `Cryptography/Hash@algorithm` | MD5, SHA1, **SHA256** (hex, case varies) |
| `ImportantInfo@URL` | Link to the Dell page (show it, never scrape it) |

## Matching

- `PCIInfo` is rebuilt as `PCI\VEN_{vendorID}&DEV_{deviceID}&SUBSYS_{subDeviceID}{subVendorID}`. Windows lists this exact id among the device hardware ids, so matching is an exact, case-insensitive comparison.
- Dell also uses `PCIInfo` for **HD Audio codecs** (e.g. Realtek `10EC:0298`). Windows reports those as `HDAUDIO\FUNC_01&VEN_10EC&DEV_0298&SUBSYS_1028087C` (or `INTELAUDIO\…`) with the **SUBSYS order reversed** (subsystem vendor first). Each `PCIInfo` therefore also yields the `HDAUDIO` and `INTELAUDIO` forms.
- Many Intel packages also match **software components** (`SWC\…`), `ACPI\…` and `USB\…` ids. Windows enumerates these as devices too.
- Coverage in the real XPS 13 9340 catalog (189 components):

| Type | Total | Without any hardware id |
|---|---|---|
| DRVR | 92 | 4 |
| APAC | 47 | 47 |
| FRMW | 32 | 32 |
| BIOS | 18 | 18 |

  Drivers are therefore matchable. BIOS and firmware need their own logic (open question 2).
- Only `base` and `component` INFs are matched. `extension` INFs do not set the version Windows reports for the device.
- **Version:** use the matching INF's `Device@version`, **not** `vendorVersion`. For example, the Wi-Fi package `35.24.1298` contains the base INF `23.30.0.6`. INFs without a parsable version are skipped: `vendorVersion` is a different number and would give false comparisons.
- **Legacy packages** have no per-INF version: there `vendorVersion` *is* the driver version. Verified on the XPS 15 9570: package `T2GDD` `6.0.8991.1` = installed Realtek DriverVer `6.0.8991.1`.
- **Fail closed:** no candidates when the manufacturer is not Dell or the system id is missing; only `DRVR` components are mapped; components without a valid SHA-256 or with a download URL outside `https://downloads.dell.com` (or `dl.dell.com`) on the default port are dropped.
- **OS filter** (`osCode`, observed). Windows 10 and 11 both report 10.0; build ≥ 22000 means Windows 11.

| Windows | x64 | ARM64 |
|---|---|---|
| 11 | `W21H4`, `W21P4` | `W11AH`, `W11AP` |
| 10 | `W10H4`, `W10P4` | none |

  Components without `SupportedOperatingSystems` (BIOS) are OS-independent.
- **Older versions are listed** in the same catalog. For example, there are 18 BIOS releases from 1.12.0 to 1.31.1, each with its own path and hash. This gives us downgrade options (SPEC §3.4).

## Real machine check (XPS 15 9570, Windows 11, 2026-12-22)

| Device | Installed | Result |
|---|---|---|
| Killer Wi-Fi 1535 | 12.0.0.1118 | Source Dell (Certain), up to date (DCH package `4FFJF`) |
| Realtek Audio | 6.0.8991.1 | Source Dell (Certain), up to date (legacy package `T2GDD`) |
| Intel UHD 630 | 31.0.101.2145 | Source unknown: newer than Dell's latest 27.20.100.9664, which is offered as a rollback |
| NVIDIA GTX 1050 Ti | 32.0.15.8278 | Source unknown: newer than Dell's latest 30.0.14.9649, offered as a rollback |

Covered by `Xps9570RealDevicesTests`. The graphics drivers will be attributed once the Windows Update provider reads the update history.

## Integrity

- Each package has a SHA-256 in the catalog; the download size equals `size` (observed). Compare hashes case-insensitively.
- The per-model CAB hash is in the index, and the index CAB carries an embedded Authenticode signature. Signer checked on 2026-12-22: `CN=Dell Technologies Inc., OU=DUP Client Creation Service, O=Dell Technologies Inc.`, issued by DigiCert Trusted G4 Code Signing RSA4096 SHA384 2021 CA1, timestamped by Sectigo. Chain of trust: signed index → per-model CAB hash → package hash + package Authenticode.
- How the scan applies it (`DellDriverProvider`):
  1. Download the index (cached up to 12 h) and verify it with `WinVerifyTrust`, revocation checked on the whole chain. The signer's single `O=` attribute must be exactly `Dell Technologies Inc.`. Otherwise the Dell source fails as an integrity error and the scan continues without it.
  2. Extract it with the system `expand.exe`; exactly one XML file is accepted.
  3. Download the per-model CAB only if its SHA-256 equals the one in the index (cached by hash).
  4. Downloads use HTTPS on the default port to `downloads.dell.com` / `dl.dell.com` only. Redirects are checked hop by hop and size is capped at 50 MB.
- The detached `.sign` files return 404. Do not depend on them.
- `expand.exe <cab> -F:* <dir>` on a single-file cabinet names the output after the `.cab` file, not after the entry (seen on Windows 11, 2026-12-23). The provider therefore picks the XML from the cabinet's own file table.

## Installation (Dell Update Packages)

- Packages are self-extracting EXEs (DUP). Run them with `/s /l=<log>`. **Never `/r`**, because we never reboot automatically. `/f` forces a downgrade.
- Exit codes ([Dell KB 000148745](https://www.dell.com/support/kbdoc/en-us/000148745/dup-bios-updates)):

| Code | Meaning |
|---|---|
| 0 | Success |
| 1 | Failure |
| 2 | Reboot required |
| 4 | Dependency error |
| 5 | Qualification error |
| 6 | Rebooting |
| 10 | BIOS / embedded controller (EC) error |

  The table varies by DUP version: **UNVERIFIED**, get the DUP user guide table.
- The catalog has no "reboot required" field: decide it from the exit code. Treat BIOS as always requiring a reboot.

## Usage and legal

- No document specifically covers third-party use of `downloads.dell.com/catalog`.
- The Dell Acceptable Use Policy forbids high-volume automated access.
- How we comply:
  - fetch the index once per scan and cache it by `version`;
  - download only one per-model catalog;
  - download packages only on explicit user action;
  - never mirror or redistribute Dell files.

## Implementation status

| Piece | Status |
|---|---|
| `DellCatalogParser.ParseIndex` / `ParseCatalog` (Core) | ✅ tested on trimmed real fixtures |
| `DellCandidateMapper` (OS + model filter, hardware id match, INF version) | ✅ tested |
| Download + cache + CAB extraction + hash/signature verification | ✅ Core tested with fakes; `expand.exe` and `WinVerifyTrust` to verify on the XPS |
| BIOS/firmware mapping to the installed version | ⏳ open question 2 |
| DUP installer (elevated helper) | ⏳ later |

## Open questions

1. ~~Does `SystemSKUNumber` equal the index `systemID`?~~ Yes, verified on the XPS 15 9570 (`087C`).
2. BIOS/firmware: read the installed BIOS from `Win32_BIOS.SMBIOSBIOSVersion` (on the 9570: `1.27.0`, which is also the newest BIOS in its catalog) and compare it with BIOS components, instead of matching hardware ids. Dock and other firmware (FRMW) needs the device present.
3. What to do with the 4 drivers without hardware ids (e.g. Processor Power Management)? Show them as "model-level" packages, or skip them in v1?
4. Exact DUP exit codes for the current DUP framework.
5. Optional: ask Dell Legal for an explicit statement on automated catalog access.
