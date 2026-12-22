# Provider Intel (`intel`)

> Traduzioni: [English](../../providers/intel.md)

Fonte: il pacchetto dati di **Intel Driver & Support Assistant (DSA)**. Ricerca del 22/12/2026 sul pacchetto reale (`X-DSA-Version` 26.1.0.0, `Last-Modified` 14/12/2026). I candidati sono **informativi** (SPEC §2): compaiono con il link alla pagina Intel, servono a riconoscere la fonte e non vengono mai installati.

## Punto di accesso

| Cosa | URL | Note |
|---|---|---|
| Pacchetto dati | `https://dsadata.intel.com/data/en/` | ZIP di circa 150 KB, senza autenticazione. Intel elenca `dsadata.intel.com` tra i server contattati da DSA ([articolo Intel 000023000](https://www.intel.com/content/www/us/en/support/articles/000023000/software/software-applications.html)). Il percorso non è documentato. |

Lo ZIP contiene `software-configurations.json` (il catalogo dei driver, circa 450 KB), oltre a `os.json`, `meta.json` e alle DLL di regole di Intel. Viene letto solo il JSON; nient'altro dello ZIP viene estratto o eseguito. Un solo file per tutti i PC: il confronto si fa sugli hardware ID, senza modello né SKU.

## Formato (osservato)

Un array JSON di pacchetti:

- `Id`, `Name`, `DisplayReleaseDate`, `Url` (pagina di download Intel, mostrata come link), `IsBeta`.
- `Files[]`: `Url`, `Hash` (**SHA-1**), `Size`, `OperatingSystems` (id come `windows-11-25h2-64`).
- `Components[]`: `Category`, `Version` (DriverVer dell'INF), `VersionComparisonMask`, `DetectionType`, `DetectionValues`.

`DetectionValues` sono pezzi di hardware ID PCI/USB: `VEN_8086&DEV_3E9B`, a volte con `&SUBSYS_…` e `&REV_…`, e `VID_8087&PID_0025` per il Bluetooth USB. `*` è un carattere jolly dentro una parte (`SUBSYS_*8086` = qualsiasi scheda Intel).

## Come lo usa il provider

1. Non fa nessuna richiesta se non c'è un dispositivo con `VEN_8086` o `VID_8087`.
2. Scarica il pacchetto via HTTPS (solo server ammesso, limite 8 MB, cache di 24 ore) e legge `software-configurations.json` (limite 16 MB).
3. Tiene i pacchetti non beta, con una pagina `https://www.intel.com/` e con l'id del sistema operativo della macchina. L'id viene dalla build di Windows: 26200 → `windows-11-25h2-64`, 19045 → `windows-10-22h2-64`. Le build più nuove usano la release più recente nota. ARM64 e 32 bit non ricevono niente.
4. Tiene i componenti **Graphics, Wireless, Bluetooth** con `DetectionType` `Default` e senza maschera di versione.
5. Un pezzo corrisponde quando ogni sua parte separata da `&` è uguale a una parte di uno degli hardware ID PCI/USB del dispositivo.

Esclusi di proposito:
- **Rete cablata (LAN):** un pacchetto contiene decine di INF con versioni diverse per lo stesso dispositivo; la sceglie la DLL di regole di Intel, e noi tireremmo a indovinare.
- `OtherDrivers` (NPU), `OtherDownloads` (utilità), rilevamento `Guid`/`Custom` e componenti vecchi con maschera di versione.

## Verifica sulla macchina reale (XPS 15 9570, 22/12/2026)

Il driver installato della UHD Graphics 630 (`31.0.101.2145`) è esattamente il pacchetto 929187 "Intel® 7th-10th Gen Processor Graphics", quindi la sua fonte diventa **Intel, certa** (prima era "sconosciuta": la più recente di Dell è 27.20.100.9664).

## Integrità e aspetti legali

- Gli hash dei pacchetti sono solo SHA-1 e il pacchetto dati non è firmato (il suo SHA-1 arriva nell'intestazione `X-DSA-Hash` dallo stesso server): per questo è solo informativo.
- Non ci sono termini d'uso né limiti pubblicati per `dsadata.intel.com`. Lo scarichiamo al massimo una volta al giorno, con uno User-Agent onesto.
- Copertura: grafica, Wi-Fi e Bluetooth. Chipset, ME, Serial IO, RST e audio Intel non sono in questo catalogo: restano al produttore del PC e a Windows Update.

## Domande aperte

1. Significato di `VersionComparisonMask` (le voci vecchie restano escluse finché non è chiaro).
2. Se le DLL di regole sono firmate Authenticode (potrebbero diventare un punto di fiducia).
