# Provider NVIDIA (`nvidia`)

> Traduzioni: [English](../../providers/nvidia.md)

Fonte: il servizio dietro la **ricerca driver di NVIDIA** su nvidia.com. Ricerca del 22/12/2026. I candidati sono **informativi** (SPEC §2): compaiono con il link alla pagina NVIDIA, servono a riconoscere la fonte e non vengono mai installati.

## Punti di accesso (osservati, senza autenticazione)

| Cosa | URL | Cache |
|---|---|---|
| Serie GeForce | `https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=2&ParentID=1` | 7 giorni |
| Tutti i prodotti (circa 1000, ognuno con la sua serie in `ParentID`) | `https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3` | 7 giorni |
| Elenco driver di un prodotto | `https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&psid={serie}&pfid={prodotto}&osID={so}&languageCode=1033&beta=0&isWHQL=0&dltype=-1&dch=1&upCRD=0&qnf=0&sort1=0&numberOfResults=10` | 24 ore |

`osID`: Windows 11 = 135, Windows 10 64 bit = 57. `dch=1` sceglie i driver DCH, `upCRD=0` i Game Ready (gli Studio sono `upCRD=1`, non usati).

Elenco driver: `{"Success":"…","IDS":[{"downloadInfo":{…}}]}`, con testi codificati come URL. Campi usati: `ID`, `Name`, `Version` ("582.78"), `ReleaseDateTime` ("Wed Sep 30, 2026"), `DetailsURL` (mostrato come link), `IsBeta`. **Non c'è nessun hash** e nessun id PCI.

## Riconoscimento della scheda

- Solo dispositivi video con `PCI\VEN_10DE&…` e un driver NVIDIA installato (terzo campo del DriverVer tra 10 e 99). Una scheda con il driver video di base di Microsoft non viene cercata.
- Il prodotto si trova per **nome**: "NVIDIA GeForce GTX 1050 Ti with Max-Q Design" → "geforce gtx 1050 ti" (tolti "NVIDIA", ™/®, "with Max-Q Design").
- Schede per portatili e per desktop hanno lo stesso nome ma pacchetti diversi. Il tipo di chassis da SMBIOS (`Win32_SystemEnclosure.ChassisTypes`) sceglie la serie "(Notebooks)" sui portatili. Se è sconosciuto, "Max-Q", "Laptop", "Mobile" o "Notebook" nel nome indicano un portatile.

## Versioni

Versione commerciale = ultima cifra del terzo campo del DriverVer seguita dal quarto campo: `32.0.15.8278` ↔ `582.78`, `30.0.14.7141` ↔ `471.41`. Per il confronto, una versione commerciale diventa un DriverVer con i primi due campi del driver installato (`582.66` con `32.0.x.x` installato → `32.0.15.8266`).

## Verifica sulla macchina reale (XPS 15 9570, 22/12/2026)

GeForce GTX 1050 Ti with Max-Q Design (`DEV_1C8C`), installato `32.0.15.8278` = 582.78, il driver più recente per "GeForce 10 Series (Notebooks)" / prodotto 836. La sua fonte diventa **NVIDIA, certa** (prima era "sconosciuta": la più recente di Dell è 30.0.14.9649).

## Integrità e aspetti legali

- Nessun hash né firma nei dati, per questo è solo informativo.
- Gli endpoint non sono documentati. I termini d'uso di NVIDIA (§3.2 f) vietano robot e scraper sul sito; il progetto ha accettato il rischio residuo per poche richieste in cache a ogni scansione, fatte per conto dell'utente (decisione del 23/12/2026). Limiti: tabelle prodotti aggiornate una volta a settimana, un elenco driver per scheda al giorno, User-Agent onesto, blocco in caso di formato inatteso.
- Gli indirizzi di download (`us.download.nvidia.com`) non vengono mai usati.

## Domande aperte

1. Studio o Game Ready: dal DriverVer non si capisce quale ramo è installato; vengono elencati solo i Game Ready.
2. Quadro / RTX PRO (tipo di prodotto 3) non vengono ancora cercati.
