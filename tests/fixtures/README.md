# Test fixtures

Trimmed **real** vendor data used by the parser tests. Never invent catalog formats.

| Folder | Content | Origin |
|---|---|---|
| `dell/CatalogIndexPC.trimmed.xml` | 2 `GroupManifest` entries (XPS 13 9340 `0C87`, Latitude 7440 `0C0B`) | `https://downloads.dell.com/catalog/CatalogIndexPC.cab`, version 2026.12.18 |
| `dell/XPS_Notebook_0C87.trimmed.xml` | 6 `SoftwareComponent`s kept verbatim: 2 BIOS, 2 Intel Wi-Fi, Realtek USB audio, Realtek Audio | Per-model catalog `XPS_Notebook_0C87.cab`, version 2026.12.18 |

Rules:
- Dell publishes UTF-16; fixtures are converted to UTF-8 so diffs are readable. A test covers UTF-16 input.
- Keep fixtures small: only the elements a test needs. Note the source URL and version in a comment at the top.
- Never commit vendor binaries (`.exe`, `.cab`, `.zip`): they are git-ignored.

Refresh (macOS; on Windows use `curl.exe` and `expand.exe -F:* file.cab .`):

```bash
curl -fsSL -o /tmp/idx.cab https://downloads.dell.com/catalog/CatalogIndexPC.cab
bsdtar -xf /tmp/idx.cab -C /tmp && iconv -f UTF-16 -t UTF-8 /tmp/CatalogIndexPC.xml > /tmp/idx.xml
# find the <ManifestInformation path=...> of systemID 0C87, then download and extract that CAB the same way
```
