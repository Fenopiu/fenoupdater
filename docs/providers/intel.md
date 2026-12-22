# Intel provider (`intel`)

> Translations: [Italiano](../it/providers/intel.md)

Source: the data bundle of **Intel Driver & Support Assistant (DSA)**. Researched on 2026-12-22 against the real bundle (`X-DSA-Version` 26.1.0.0, `Last-Modified` 2026-12-14). Candidates are **informational** (SPEC §2): shown with a link to Intel's page, used for source detection, never installed.

## Entry point

| What | URL | Notes |
|---|---|---|
| Data bundle | `https://dsadata.intel.com/data/en/` | ZIP, about 150 KB, no authentication. Intel lists `dsadata.intel.com` among the hosts DSA contacts ([Intel article 000023000](https://www.intel.com/content/www/us/en/support/articles/000023000/software/software-applications.html)). The path is not documented. |

The ZIP holds `software-configurations.json` (the driver catalog, about 450 KB) plus `os.json`, `meta.json` and Intel's rules DLLs. Only the JSON is read; nothing else in the ZIP is extracted or run. One global file for all PCs: matching is by hardware id, no model or SKU.

## Format (observed)

A JSON array of packages:

- `Id`, `Name`, `DisplayReleaseDate`, `Url` (Intel download page, shown as the link), `IsBeta`.
- `Files[]`: `Url`, `Hash` (**SHA-1**), `Size`, `OperatingSystems` (ids such as `windows-11-25h2-64`).
- `Components[]`: `Category`, `Version` (INF DriverVer), `VersionComparisonMask`, `DetectionType`, `DetectionValues`.

`DetectionValues` are fragments of PCI/USB hardware ids: `VEN_8086&DEV_3E9B`, optionally `&SUBSYS_…` and `&REV_…`, and `VID_8087&PID_0025` for USB Bluetooth. `*` is a wildcard inside one part (`SUBSYS_*8086` = any subsystem device on an Intel board).

## How the provider uses it

1. Skips the request entirely unless a device has `VEN_8086` or `VID_8087`.
2. Downloads the bundle over HTTPS (allow-listed host only, size cap 8 MB, cached 24 hours) and reads `software-configurations.json` (size cap 16 MB).
3. Keeps packages that are not beta, have an `https://www.intel.com/` page, and list the machine's OS id. The OS id comes from the Windows build: 26200 → `windows-11-25h2-64`, 19045 → `windows-10-22h2-64`. Newer builds use the newest known release. ARM64 and 32-bit get nothing.
4. Keeps components in **Graphics, Wireless, Bluetooth** with `DetectionType` `Default` and no version mask.
5. A fragment matches when every `&` part equals a part of one of the device's PCI/USB hardware ids.

Left out on purpose:
- **LAN:** one package holds dozens of INFs with different versions for the same device; Intel's rules DLL picks one, and we would be guessing.
- `OtherDrivers` (NPU), `OtherDownloads` (utilities), `Guid`/`Custom` detection, and legacy components with a version mask.

## Real machine check (XPS 15 9570, 2026-12-22)

The installed UHD Graphics 630 driver (`31.0.101.2145`) is exactly package 929187 "Intel® 7th-10th Gen Processor Graphics", so its source becomes **Intel, Certain** (it was "unknown": Dell's newest is 27.20.100.9664).

## Integrity and legal

- Package hashes are SHA-1 only and the bundle is not signed (its SHA-1 is sent in the `X-DSA-Hash` header by the same server), hence informational only.
- No published terms or rate limits for `dsadata.intel.com`. We fetch at most once per day, with an honest User-Agent.
- Coverage: graphics, Wi-Fi and Bluetooth. Chipset, ME, Serial IO, RST and Intel audio are not in this catalog: they stay with the PC maker and Windows Update.

## Open questions

1. Semantics of `VersionComparisonMask` (legacy entries are skipped until known).
2. Whether the rules DLLs are Authenticode-signed (could become a trust anchor).
