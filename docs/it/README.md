# Feno Updater

🇬🇧 [Read in English](../../README.md)

Programma open source per aggiornare i driver su Windows 10 e 11, con interfaccia grafica e da riga di comando.

Feno Updater analizza l'hardware, mostra quali driver sono installati e **da dove provengono** (produttore del PC, Windows Update, produttore del componente) e cerca versioni più recenti o precedenti **solo nei cataloghi ufficiali dei produttori**. Puoi aggiornare tutto con un clic (restando sulla stessa fonte), scegliere una versione specifica o tornare a una precedente.

> **Stato:** sviluppo iniziale. Non ancora pronto per l'uso.

## Funzionalità previste (v1)

- Scansione dei driver con vista chiara "installato e disponibile" e fonte attuale di ogni driver
- Fonti: Dell, HP, Windows Update (altre in arrivo)
- "Aggiorna tutto" che resta sulla fonte attuale di ogni driver; conferma esplicita per ogni cambio di fonte
- Scelta della versione per singolo driver, compreso il downgrade, e possibilità di nascondere uno specifico driver di Windows Update
- Sicurezza prima di tutto: verifica SHA-256 e firma, copia del driver, punto di ripristino consigliato, nessun riavvio automatico
- BIOS/firmware mostrati a parte, installabili uno alla volta con controlli su alimentazione e BitLocker
- Interfaccia accessibile (obiettivo WCAG 2.2 AA), in italiano e inglese
- Riga di comando `fenoupdater` con output JSON e codici di uscita adatti agli script
- Scansione periodica facoltativa; nessuna telemetria

Vedi la [specifica completa](SPEC.md).

## Requisiti

Windows 10 22H2 o Windows 11 (x64 o ARM64).

## Compilazione

Richiede l'[SDK .NET 11](https://dotnet.microsoft.com/download).

```bash
dotnet build FenoUpdater.slnx
dotnet test --project tests/FenoUpdater.Core.Tests
dotnet run --project src/FenoUpdater.Cli -- scan --demo --lang it   # anteprima con dati di esempio, su qualsiasi sistema
```

## Avvertenza

Aggiornare i driver, e soprattutto il firmware, comporta dei rischi. Feno Updater è fornito "così com'è", senza alcuna garanzia; vedi la [LICENZA](../../LICENSE) (testo legale in inglese).

## Licenza

[MIT](../../LICENSE)
