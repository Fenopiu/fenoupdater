# Test fixtures

Trimmed **real** vendor data used by the parser tests. Never invent catalog formats.

| Folder | Content | Origin |
|---|---|---|
| `dell/CatalogIndexPC.trimmed.xml` | 3 `GroupManifest` entries (XPS 13 9340 `0C87`, XPS 15 9570 `087C`, Latitude 7440 `0C0B`) | `https://downloads.dell.com/catalog/CatalogIndexPC.cab`, version 2026.12.18 |
| `dell/XPS_Notebook_0C87.trimmed.xml` | 6 `SoftwareComponent`s kept verbatim: 2 BIOS, 2 Intel Wi-Fi, Realtek USB audio, Realtek Audio | Per-model catalog `XPS_Notebook_0C87.cab`, version 2026.12.18 |
| `intel/software-configurations.trimmed.json` | 8 packages kept verbatim except `ExtendedDetails`/`Details` removed and the LAN package cut to one component: 7th-10th Gen graphics (XPS UHD 630), 6th Gen graphics (version mask), Wi-Fi, Bluetooth (current and Windows 8.1), LAN, NPU, GMA (legacy) | `https://dsadata.intel.com/data/en/` (ZIP), `Last-Modified` 2026-12-14 |
| `nvidia/driver-lookup-gtx1050ti-notebook.trimmed.json` | 5 newest drivers for GeForce GTX 1050 Ti (Notebooks), Windows 11, DCH; long HTML fields emptied, `series` cut to 2 | `DriverManualLookup&psid=102&pfid=836&osID=135…`, 2026-12-22 |
| `nvidia/lookup-series-geforce.trimmed.xml`, `nvidia/lookup-products.trimmed.xml` | GeForce 10, 16 and RTX 40 series (desktop and notebook) and their products | `lookupValueSearch.aspx?TypeID=2&ParentID=1` and `?TypeID=3`, 2026-12-22 |
| `dell/XPS_Notebook_087C.trimmed.xml` | 7 components of the project's test machine (XPS 15 9570): legacy Realtek audio, NVIDIA and Intel graphics, DCH Killer Wi-Fi, legacy entry without ids, BIOS 1.27.0 | Per-model catalog `XPS_Notebook_087C.cab`, version 2026.12.18 (SHA-256 matched the index) |

Rules:
- Dell publishes UTF-16; fixtures are converted to UTF-8 so diffs are readable. A test covers UTF-16 input.
- Keep fixtures small: only the elements a test needs. Note the source URL and version in a comment at the top (JSON has no comments: use this table).
- Never commit vendor binaries (`.exe`, `.cab`, `.zip`): they are git-ignored.

Refresh (macOS; on Windows use `curl.exe` and `expand.exe -F:* file.cab .`):

```bash
curl -fsSL -o /tmp/idx.cab https://downloads.dell.com/catalog/CatalogIndexPC.cab
bsdtar -xf /tmp/idx.cab -C /tmp && iconv -f UTF-16 -t UTF-8 /tmp/CatalogIndexPC.xml > /tmp/idx.xml
# find the <ManifestInformation path=...> of systemID 0C87, then download and extract that CAB the same way
```
