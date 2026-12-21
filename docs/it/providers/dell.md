# Provider Dell (`dell`)

> Traduzione italiana di [docs/providers/dell.md](../../providers/dell.md). In caso di differenze fa fede la versione inglese.

Fonte: i **cataloghi di Dell Command Update** pubblicati su `downloads.dell.com`. Ricerca del 21/12/2026 sui cataloghi reali (indice versione 2026.12.18). "Osservato" = visto nei file reali; i punti **NON VERIFICATI** vanno ancora confermati.

## Punti di accesso

| Cosa | URL | Note |
|---|---|---|
| Indice | `https://downloads.dell.com/catalog/CatalogIndexPC.cab` | Aggiornato ogni martedì e venerdì ([Dell KB 000453493](https://www.dell.com/support/kbdoc/en-us/000453493/dell-client-commercial-pcs-update-catalog-cadences)). Circa 455 KB. `dl.dell.com` risponde 403 agli script. |
| Catalogo del modello | `https://{baseLocation}/{ManifestInformation@path}` dall'indice, es. `…/FOLDER15361626M/1/XPS_Notebook_0C87.cab` | CAB di circa 265 KB con circa 5 MB di XML. Lo SHA-256 nell'indice corrisponde al CAB (osservato). |
| Catalogo completo | `https://downloads.dell.com/catalog/CatalogPC.cab` | Aggiornato ogni tre mesi. **Non usato.** |

- **Scelta del catalogo:** si confronta il system id della macchina con `GroupManifest/SupportedSystems/Brand/Model@systemID` (sempre `systemIDType="BIOS"`). Il system id si legge da `Win32_ComputerSystem.SystemSKUNumber`, es. `0C87`. **NON VERIFICATO** sull'XPS: controllalo con `Get-CimInstance Win32_ComputerSystem | Select Model,SystemSKUNumber`. In alternativa si usa il nome del modello (`Model/Display`). I nomi dei modelli non sono univoci, quindi va sempre preferito il system id.
- L'XML è in **UTF-16LE con BOM**. Namespace predefinito `openmanage/cm/dm`.

## Formato del catalogo del modello

Attributi di `SoftwareComponent`:
- `releaseID` / `packageID`: es. `D8XNH`
- `vendorVersion`, `dellVersion`
- `releaseDate`: testo in inglese come "June 04, 2021"; meglio usare l'attributo ISO `dateTime`
- `path`: relativo a `baseLocation`
- `size`: byte

Elementi figli:

| Elemento | Uso |
|---|---|
| `Name/Display`, `Description/Display` | Testi in inglese |
| `ComponentType@value` | `DRVR` driver, `BIOS`, `FRMW` firmware, `APAC` applicazione (fuori dalla v1) |
| `Category@value` | es. NI rete, AU audio, VI video, BI BIOS, CS chipset |
| `SupportedDCHDevices/Device` | Uno per INF: `infType` (base / extension / component / app), **`version` = DriverVer dell'INF**, e gli hardware ID da `<Generic>` e da **`<PCIInfo vendorID deviceID subVendorID subDeviceID>`** |
| `SupportedSystems/Brand/Model@systemID` | Modelli a cui si applica il pacchetto |
| `SupportedOperatingSystems/OperatingSystem` | `osCode` + `osArch` |
| `Criticality@value` | 1 Consigliato, 2 Urgente, 3 Facoltativo, 4 Urgente - Correzione di sicurezza |
| `Cryptography/Hash@algorithm` | MD5, SHA1, **SHA256** (esadecimale, maiuscole/minuscole variabili) |
| `ImportantInfo@URL` | Link alla pagina Dell (da mostrare, mai da leggere automaticamente) |

## Corrispondenza con i dispositivi

- `PCIInfo` viene ricostruito come `PCI\VEN_{vendorID}&DEV_{deviceID}&SUBSYS_{subDeviceID}{subVendorID}`. Windows elenca proprio questo ID tra gli hardware ID del dispositivo, quindi il confronto è esatto e senza distinzione tra maiuscole e minuscole.
- Molti pacchetti Intel corrispondono anche a **componenti software** (`SWC\…`) e a ID `ACPI\…` e `USB\…`. Anche questi Windows li enumera come dispositivi.
- Copertura nel catalogo reale dell'XPS 13 9340 (189 componenti):

| Tipo | Totale | Senza hardware ID |
|---|---|---|
| DRVR | 92 | 4 |
| APAC | 47 | 47 |
| FRMW | 32 | 32 |
| BIOS | 18 | 18 |

  I driver quindi si possono abbinare ai dispositivi. BIOS e firmware richiedono una logica a parte (domanda aperta 2).
- Si considerano solo gli INF `base` e `component`. Gli INF `extension` non determinano la versione che Windows mostra per il dispositivo.
- **Versione:** si usa il `Device@version` dell'INF corrispondente, **non** `vendorVersion`. Per esempio, il pacchetto Wi-Fi `35.24.1298` contiene l'INF base `23.30.0.6`. Gli INF senza una versione leggibile vengono ignorati: `vendorVersion` è un numero diverso e darebbe confronti sbagliati.
- **In caso di dubbio si blocca:** nessun candidato se il produttore non è Dell o se manca il system id; si considerano solo i componenti `DRVR`; si scartano i componenti senza uno SHA-256 valido o con un URL di download diverso da `https://downloads.dell.com` (o `dl.dell.com`) sulla porta predefinita.
- **Filtro per sistema operativo** (`osCode`, osservato). Windows 10 e 11 risultano entrambi 10.0; una build ≥ 22000 significa Windows 11.

| Windows | x64 | ARM64 |
|---|---|---|
| 11 | `W21H4`, `W21P4` | `W11AH`, `W11AP` |
| 10 | `W10H4`, `W10P4` | nessuno |

  I componenti senza `SupportedOperatingSystems` (BIOS) valgono per qualsiasi sistema operativo.
- **Le versioni precedenti sono elencate** nello stesso catalogo. Per esempio ci sono 18 versioni del BIOS, dalla 1.12.0 alla 1.31.1, ognuna con percorso e hash propri. Questo ci dà le opzioni di downgrade (SPEC §3.4).

## Integrità

- Ogni pacchetto ha uno SHA-256 nel catalogo; la dimensione del download corrisponde a `size` (osservato). Gli hash si confrontano senza distinzione tra maiuscole e minuscole.
- L'hash del CAB del modello è nell'indice, e il CAB dell'indice contiene una firma Authenticode incorporata (Dell Technologies, catena Sectigo; osservata nei byte grezzi). Catena di fiducia: indice firmato → hash del CAB del modello → hash del pacchetto + firma Authenticode del pacchetto.
- I file `.sign` separati restituiscono 404. Non vanno usati.

## Installazione (Dell Update Package)

- I pacchetti sono EXE autoestraenti (DUP). Si eseguono con `/s /l=<log>`. **Mai `/r`**, perché non riavviamo mai in automatico. `/f` forza il downgrade.
- Codici di uscita ([Dell KB 000148745](https://www.dell.com/support/kbdoc/en-us/000148745/dup-bios-updates)):

| Codice | Significato |
|---|---|
| 0 | Riuscito |
| 1 | Errore |
| 2 | Riavvio necessario |
| 4 | Errore di dipendenza |
| 5 | Errore di qualificazione |
| 6 | Riavvio in corso |
| 10 | Errore del BIOS / embedded controller (EC) |

  La tabella cambia con la versione dei DUP: **NON VERIFICATO**, serve la tabella della guida utente DUP.
- Il catalogo non indica se serve un riavvio: lo si deduce dal codice di uscita. Per il BIOS il riavvio è sempre necessario.

## Uso e aspetti legali

- Nessun documento disciplina in modo specifico l'uso di `downloads.dell.com/catalog` da parte di strumenti di terzi.
- La Acceptable Use Policy di Dell vieta l'accesso automatizzato ad alto volume.
- Come la rispettiamo:
  - scarichiamo l'indice una volta per scansione e lo teniamo in cache in base a `version`;
  - scarichiamo un solo catalogo del modello;
  - scarichiamo i pacchetti solo su azione esplicita dell'utente;
  - non duplichiamo né ridistribuiamo mai i file Dell.

## Stato dell'implementazione

| Parte | Stato |
|---|---|
| `DellCatalogParser.ParseIndex` / `ParseCatalog` (Core) | ✅ testato su fixture reali ridotte |
| `DellCandidateMapper` (filtro per sistema operativo e modello, confronto degli hardware ID, versione dell'INF) | ✅ testato |
| Download + cache + estrazione CAB + verifica di hash e firma | ⏳ prossimo passo |
| Confronto di BIOS/firmware con la versione installata | ⏳ domanda aperta 2 |
| Installazione dei DUP (processo con privilegi elevati) | ⏳ più avanti |

## Domande aperte

1. `SystemSKUNumber` coincide con il `systemID` dell'indice sull'XPS? Da verificare sulla macchina reale.
2. BIOS/firmware: leggere il BIOS installato da `Win32_BIOS.SMBIOSBIOSVersion` e confrontarlo con i componenti BIOS, invece di cercare corrispondenze di hardware ID. Il firmware di dock e altri dispositivi (FRMW) richiede che il dispositivo sia collegato.
3. Cosa fare con i 4 driver senza hardware ID (es. Processor Power Management)? Mostrarli come pacchetti "per il modello" o ignorarli nella v1?
4. Codici di uscita esatti per la versione attuale dei DUP.
5. Facoltativo: chiedere a Dell Legal una conferma esplicita sull'accesso automatico ai cataloghi.
