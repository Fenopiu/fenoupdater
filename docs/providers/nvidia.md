# NVIDIA provider (`nvidia`)

> Translations: [Italiano](../it/providers/nvidia.md)

Source: the lookup service behind **NVIDIA's driver search** on nvidia.com. Researched on 2026-12-22. Candidates are **informational** (SPEC §2): shown with a link to NVIDIA's page, used for source detection, never installed.

## Entry points (observed, no authentication)

| What | URL | Cache |
|---|---|---|
| GeForce series | `https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=2&ParentID=1` | 7 days |
| All products (about 1000, each with its series as `ParentID`) | `https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3` | 7 days |
| Driver list for one product | `https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&psid={series}&pfid={product}&osID={os}&languageCode=1033&beta=0&isWHQL=0&dltype=-1&dch=1&upCRD=0&qnf=0&sort1=0&numberOfResults=10` | 24 hours |

`osID`: Windows 11 = 135, Windows 10 64-bit = 57. `dch=1` selects DCH drivers, `upCRD=0` Game Ready (Studio is `upCRD=1`, not used).

Driver list: `{"Success":"…","IDS":[{"downloadInfo":{…}}]}`, with URL-encoded strings. Used fields: `ID`, `Name`, `Version` ("582.78"), `ReleaseDateTime` ("Wed Sep 30, 2026"), `DetailsURL` (shown as the link), `IsBeta`. There is **no hash** and no PCI id.

## Matching

- Only display devices with `PCI\VEN_10DE&…` and an NVIDIA driver installed (DriverVer third field between 10 and 99). A GPU on the Microsoft basic display driver is not looked up.
- The product is found by **name**: "NVIDIA GeForce GTX 1050 Ti with Max-Q Design" → "geforce gtx 1050 ti" (drops "NVIDIA", ™/®, "with Max-Q Design").
- Notebook and desktop GPUs share names but not packages. The chassis type from SMBIOS (`Win32_SystemEnclosure.ChassisTypes`) picks the "(Notebooks)" series on laptops. When it is unknown, "Max-Q", "Laptop", "Mobile" or "Notebook" in the name means notebook.

## Versions

Marketing version = last digit of DriverVer's third field followed by its fourth field: `32.0.15.8278` ↔ `582.78`, `30.0.14.7141` ↔ `471.41`. To compare, a marketing version becomes a DriverVer with the installed driver's first two fields (`582.66` with `32.0.x.x` installed → `32.0.15.8266`).

## Real machine check (XPS 15 9570, 2026-12-22)

GeForce GTX 1050 Ti with Max-Q Design (`DEV_1C8C`), installed `32.0.15.8278` = 582.78, the newest driver for "GeForce 10 Series (Notebooks)" / product 836. Its source becomes **NVIDIA, Certain** (it was "unknown": Dell's newest is 30.0.14.9649).

## Integrity and legal

- No hash or signature in the metadata, hence informational only.
- The endpoints are undocumented. The NVIDIA terms of service (§3.2 f) forbid robots and scrapers on the site; the project accepted the residual risk for a few cached requests per scan made on the user's behalf (decided 2026-12-23). Limits: one product-table refresh per week, one driver list per GPU per day, honest User-Agent, fail closed on format changes.
- Download URLs (`us.download.nvidia.com`) are never used.

## Open questions

1. Studio vs Game Ready: the installed branch cannot be told from DriverVer; only Game Ready is listed.
2. Quadro / RTX PRO (product type 3) are not looked up yet.
