# Feno Updater — Specifica di prodotto

> Traduzione italiana di [docs/SPEC.md](../SPEC.md). In caso di differenze fa fede la versione inglese.

Stato: progetto concordato, 21/12/2026 (v1 = solo driver).
Questo documento registra le **decisioni**. Va modificato solo quando cambia una decisione, spiegando il motivo nel commit.

## 1. Ambito

- **Piattaforma:** Windows 10 (22H2) e Windows 11, x64 e ARM64. macOS e Linux sono esclusi: hanno già i loro sistemi di aggiornamento.
- **v1:** driver di periferica, rilevamento di BIOS/firmware con installazione singola, scansione periodica.
- **v2 (in seguito):** aggiornamento del software installato (tramite winget/API COM) e distribuzione di Feno Updater stesso tramite winget.
- **Utenti:** sia utenti domestici non tecnici (modalità semplice, predefinita) sia tecnici (modalità avanzata + riga di comando).
- **Lingue dell'interfaccia:** italiano e inglese fin dall'inizio; predefinita = lingua di Windows, in alternativa inglese.
- **Licenza:** open source (MIT), pubblicato su GitHub, rilasci tramite GitHub Releases.

## 2. Fonti dei driver

Solo **cataloghi e API ufficiali leggibili da un programma**. Nessuna lettura (scraping) delle pagine HTML dei siti dei produttori.

| Id fonte | Tipo | v1 | Note |
|---|---|---|---|
| `dell` | Produttore del PC | ✅ | Catalogo di Dell Command Update (XML, CAB) |
| `hp` | Produttore del PC | ✅ | Catalogo SoftPaq / HP Image Assistant (XML + CVA) |
| `wu` | Windows Update | ✅ | API di Windows Update Agent (aggiornamenti driver), Microsoft Update Catalog |
| `intel` | Produttore del componente | ✅ informativa | Pacchetto dati di Intel Driver & Support Assistant ([intel.md](providers/intel.md)) |
| `nvidia` | Produttore del componente | ✅ informativa | Servizio dietro la ricerca driver di NVIDIA ([nvidia.md](providers/nvidia.md)) |
| `amd`, … | Produttore del componente | in seguito | AMD: solo link alla pagina del produttore (le sue versioni non sono confrontabili con quella installata) |

Ogni fonte è un **provider** con un'interfaccia comune (vedi AGENTS.md).

**Versioni informative.** Intel pubblica solo hash SHA-1 e NVIDIA nessuno, quindi il §4.3 non si può rispettare. Le loro versioni sono **informative**:
- compaiono nella riga del dispositivo con l'etichetta "non installabile da Feno Updater: scaricalo dal sito di <produttore>" e il link alla pagina ufficiale;
- servono a riconoscere la fonte del driver installato (§3.2);
- non vengono mai scaricate, installate, consigliate né incluse in "Aggiorna tutto". Lo garantisce il modello dei dati: una versione informativa non ha né hash né indirizzo di download.
- se il driver installato è riconosciuto solo grazie a dati informativi, "Aggiorna tutto" tratta la fonte come sconosciuta: un aggiornamento installabile da un'altra fonte aspetta la conferma del cambio di fonte (§3.3).

Gli endpoint dei produttori dei componenti sono usati dai loro strumenti ma non sono API pubbliche documentate: al massimo una richiesta per catalogo a ogni scansione, con cache (Intel 24 ore; tabelle prodotti NVIDIA 7 giorni, elenchi driver 24 ore), User-Agent onesto, e blocco in caso di formato inatteso.

Macchine di test: Dell XPS (Windows 11), HP (Windows 10).

## 3. Regole su versioni e fonti

### 3.1 Cos'è un aggiornamento
Una versione è un **aggiornamento** solo se è **più alta** di quella installata **e** corrisponde a un Hardware ID / Compatible ID del dispositivo. Le versioni si confrontano come numeri a 4 parti `w.x.y.z` (DriverVer). La data serve solo come criterio secondario di visualizzazione.

### 3.2 Riconoscimento della fonte attuale
Windows non registra da dove arriva un driver. Feno Updater la deduce:

1. Versione identica presente nel catalogo di un produttore del PC per quel dispositivo → quel produttore.
2. Trovato nella cronologia di installazione di Windows Update → `wu`.
3. Driver incluso in Windows (provider "Microsoft", file diverso da `oemNN.inf`) → trattato come `wu`.
4. Versione identica presente nel catalogo di un produttore del componente → quel produttore.

Affidabilità:
- **Certa:** una sola corrispondenza.
- **Probabile:** più fonti corrispondono → si sceglie quella con priorità più alta e lo si dice ("Fonte probabile: Dell (stessa versione disponibile anche da Intel)").
- **Sconosciuta:** nessuna corrispondenza → "Fonte non determinata".

Priorità delle fonti (consiglio e ordine di visualizzazione): **produttore del PC → Windows Update → produttore del componente**.

### 3.3 Tasto "Aggiorna" generico = stessa fonte
L'aggiornamento generico installa, per ogni dispositivo, **l'ultima versione della stessa fonte del driver installato**:
- installato da Dell → ultima Dell; da Windows Update → ultima di Windows Update; da Intel → ultima Intel.
- Fonte sconosciuta → **nessun** aggiornamento silenzioso. Si propone la versione consigliata (ordine di priorità) con l'avviso "Questo driver passerà alla fonte X"; l'utente conferma oppure lo esclude.

**Ogni cambio di fonte richiede sempre una conferma esplicita** (finestra di dialogo nella GUI; `--allow-source-change` nella riga di comando, altrimenti il driver viene saltato e segnalato).

La fonte attuale deve essere ben visibile accanto al driver installato **prima** di qualsiasi richiesta di aggiornamento.

### 3.4 Scelte sul singolo driver
Ogni riga mostra **tutte** le versioni disponibili da ogni fonte, ciascuna con il proprio tasto "Aggiorna a questa versione" e un'etichetta ("Consigliata da Dell", "Più recente (Intel, generica)"). Le versioni informative (§2) hanno il link alla pagina del produttore al posto del tasto.

**Downgrade** (sezione "Versioni precedenti", visibile in modalità semplice e avanzata, tasto "Torna a questa versione" + conferma). Le versioni precedenti provengono da:
1. copie locali fatte da Feno Updater prima di ogni aggiornamento;
2. altre versioni ancora presenti nell'archivio driver di Windows (`pnputil /enum-drivers`);
3. versioni precedenti ancora pubblicate dalle fonti.

Il downgrade è un'installazione forzata, mirata al singolo dispositivo.

Dopo un downgrade (o per qualsiasi aggiornamento non desiderato) si **chiede** all'utente (nessuna casella già spuntata) se nascondere quello specifico aggiornamento in Windows Update. Se accetta, l'aggiornamento viene nascosto (WUA `IsHidden`) e aggiunto all'elenco **Aggiornamenti bloccati**, da cui si può sbloccare. Se rifiuta, non si fa nulla. Il criterio globale "escludi i driver da Windows Update" non viene mai toccato.

## 4. Sicurezza dell'installazione

1. **Punto di ripristino: consigliato, non obbligatorio.** Prima dell'installazione un avviso ben visibile dice che è caldamente consigliato, con un tasto per crearlo previa conferma. Se Ripristino configurazione di sistema è disattivato, si propone di attivarlo (sempre e solo con consenso).
2. **Copia** del driver attuale (`pnputil /export-driver`) prima di ogni aggiornamento → abilita "Ripristina versione precedente".
3. **Integrità:** sia lo SHA-256 del catalogo **sia** la firma Authenticode devono essere verificati, altrimenti il file viene scartato. Nessuna eccezione.
4. **Privilegi minimi:** interfaccia e scansione girano come utente standard. Le installazioni avvengono in un processo separato con privilegi elevati, avviato con UAC solo quando serve.
5. **Nessun riavvio automatico.** Si mostra "Riavvio necessario per N aggiornamenti" con "Riavvia ora / Più tardi". Riga di comando: codice di uscita dedicato, `--reboot` su richiesta.
6. **Installazioni in sequenza**, mai in parallelo. Un errore sospende gli elementi dipendenti (stesso pacchetto); quelli indipendenti proseguono.

## 5. BIOS e firmware

- Rilevati e mostrati in una sezione separata **"Firmware e BIOS"**.
- **Mai** inclusi in "Aggiorna" / "Aggiorna tutto". Installabili **solo uno alla volta**.
- Prima dell'installazione si applicano tutti questi controlli:
  - **Alimentazione (blocco rigido):** alimentatore collegato **e** batteria ≥ 30%. Se l'alimentatore viene scollegato durante la preparazione, l'operazione si annulla.
  - **BitLocker:** se attivo, si mostra la chiave di ripristino in modo evidente ("Mostra chiave", copia / stampa / salva su USB) spiegando che serve per il recupero. Se esiste solo la protezione TPM, si propone (con consenso) di aggiungere una chiave di ripristino numerica. Si segnalano eventuali copie nel cloud (aka.ms/myrecoverykey, Entra ID/AD). Per procedere l'utente deve **digitare l'ultimo gruppo di 6 cifre** della chiave. BitLocker viene **sospeso automaticamente** per un riavvio.
  - **Esclusione di responsabilità:** una casella non spuntata "Installo a mio rischio e gli autori non sono responsabili di eventuali danni", più un tasto finale "Installa BIOS a mio rischio".
- La chiave di ripristino non viene **mai** scritta nei log né salvata su disco dall'app.
- Riga di comando: `fenoupdater firmware update <id> --accept-risk`; i controlli sull'alimentazione non si possono aggirare.

## 6. Interfaccia grafica (WPF, .NET 11, tema Fluent)

- **Obiettivo: WCAG 2.2 AA** (AAA dove costa poco, es. contrasto del testo principale).
- Schermata principale: intestazione con modello del PC e versione di Windows; ultima scansione + "Scansiona di nuovo"; riepilogo "N aggiornamenti disponibili" + **"Aggiorna tutto (N)"**; filtro (predefinito "Con aggiornamenti" / "Tutti") e ricerca; driver raggruppati per categoria. Ogni riga mostra versione installata, data, **fonte attuale**, aggiornamento consigliato con "Aggiorna a questa versione", riquadri espandibili "Altre versioni" e "Versioni precedenti". Sezione separata "Firmware e BIOS".
- **Aggiorna tutto** apre sempre prima un **riepilogo**: elenco, versione da → a, fonte, cambi di fonte da confermare, proposta del punto di ripristino.
- **Modalità avanzata:** **vista a tabella** ordinabile (Dispositivo, Categoria, Versione installata, Data, Fonte, Consigliata, Hardware ID, INF, Firmatario) + esportazione CSV/JSON; dettagli tecnici visibili.
- Regole di accessibilità: vedi AGENTS.md § Accessibility.
- Temi: chiaro, scuro, contrasto elevato, secondo le impostazioni di Windows.

## 7. Riga di comando (`fenoupdater`)

```
fenoupdater scan
fenoupdater list [--all|--updates|--firmware] [--category <c>]
fenoupdater show <id-dispositivo>
fenoupdater update [<id-dispositivo> [--version X] [--source <id>]]
fenoupdater rollback <id-dispositivo> [--version X]
fenoupdater hide <id-dispositivo> --version X | unhide <id-dispositivo> | hidden
fenoupdater restore-point
fenoupdater firmware update <id-dispositivo> --accept-risk
fenoupdater schedule set daily|weekly|monthly|yearly|never
fenoupdater gui
```

Opzioni comuni: `--json`, `--yes`, `--allow-source-change`, `--restore-point`, `--dry-run`, `--reboot`, `--elevate`, `--lang it|en`, `--no-color`.

- Interattiva per impostazione predefinita (stesse conferme della GUI). `--yes` = non interattiva; con `--yes` e senza `--allow-source-change`, i driver che cambierebbero fonte vengono saltati e segnalati.
- Non chiede mai da sola i privilegi di amministratore: senza → codice di uscita 5 con un messaggio chiaro, a meno di `--elevate`.
- Output semplice se rediretto o con `--json`; rispetta `NO_COLOR`; niente animazioni che disturbano gli screen reader; mai informazioni affidate solo al colore.

| Codice di uscita | Significato |
|---|---|
| 0 | OK, niente da fare |
| 1 | Errore |
| 2 | Aggiornamenti disponibili (`scan`) |
| 3 | Installato, riavvio necessario |
| 4 | Parziale: alcuni elementi non riusciti, oppure (`scan`) una fonte non è stata controllata e non ci sono aggiornamenti |
| 5 | Servono i privilegi di amministratore |

## 8. Privacy, attività in background, aggiornamento dell'app

- **Nessuna telemetria.** Traffico di rete solo verso i cataloghi ufficiali, GitHub e, tramite Windows, i server di revoca dei certificati (CRL/OCSP) delle autorità che hanno firmato quei cataloghi. Inviamo solo ciò che serve a trovare i driver: il modello del PC a Dell, il modello della scheda video e la versione di Windows a NVIDIA. Mai l'elenco completo dell'hardware, numeri di serie o dati personali.
- Log in `%LOCALAPPDATA%\FenoUpdater\logs`, senza dati sensibili; tasto "Apri cartella log".
- Impostazioni in `%APPDATA%\FenoUpdater\settings.json`, condivise da GUI e riga di comando.
- **Scansione periodica:** al primo avvio si chiede "Vuoi controllare automaticamente gli aggiornamenti?" → **Settimanale (consigliato)** / Giornaliero / Mensile / Annuale / Mai. Realizzata come attività dell'Utilità di pianificazione di Windows, per l'utente corrente, che esegue `fenoupdater scan --notify` (notifica di Windows). Nessun servizio sempre attivo, nessuna icona nell'area di notifica.
- **Aggiornamento dell'app:** all'avvio controlla GitHub Releases e **segnala** con un link la nuova versione (disattivabile nelle impostazioni). Nessuna installazione automatica silenziosa.
