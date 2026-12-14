**Italiano** · [English](AI-assistant)

# Assistente IA

Il pulsante **Assistente IA** (in alto nella finestra, o dal menu dell'icona vicino all'orologio) apre le impostazioni dell'assistente che valgono in **tutte le app Corbol che le seguono**: servizio, chiavi, modelli e dati personali. Si salvano in `%APPDATA%\Corbol\ai.txt`, con le chiavi cifrate con DPAPI di Windows.

Sono le stesse che ogni app mostra nelle sue impostazioni con la casella **Stesse impostazioni in tutte le app Corbol**: cambiarle qui o in un'app è uguale.

## Servizio
| Servizio | Cosa serve |
|---|---|
| **Claude Code** | l'abbonamento Claude, nessuna chiave: [Claude Code](https://claude.com/claude-code) installato e collegato al tuo account. Si sceglie il modello e l'account; si può permettere di **cercare e leggere siti internet** |
| **Claude** | una chiave API di Anthropic; modello e impegno (basso, medio, alto) |
| **Compatibile OpenAI** | Mistral, OpenAI, Groq, OpenRouter, Ollama, LM Studio... oppure un indirizzo a mano; chiave e modello |
| **Assistente locale sul PC** | gratis, i dati non escono. Il modello si sceglie e si scarica nelle impostazioni di ogni app; i file scaricati da un'app servono anche alle altre. CorbolMusic non ha l'assistente locale |

**Prova connessione** controlla il servizio scelto (l'assistente locale si prova dalle impostazioni di un'app).

## Dati personali
Verso i servizi in rete:
- **Nascondili ai servizi in rete** (consigliato): nome del PC e dell'utente, email, telefoni, IBAN, codici fiscali e chiavi partono come segnaposti e tornano veri solo sul PC
- **Nascondi tutto, anche IP di casa e nomi dei file**
- **Non nasconderli**

**Parole riservate**: parole tue, separate da `;` (per esempio nomi di clienti), che partono anche loro come segnaposti.

**File, programmi e dispositivi solo all'assistente locale**: gli agenti delle app (per esempio quello di CorbolPrompt) non mandano ai servizi in rete il contenuto di file, l'elenco dei programmi o i dispositivi della rete.

## App che seguono queste impostazioni
Sotto c'è l'elenco delle app installate che hanno l'assistente, ognuna con la sua casella:
- spuntata: **segue le impostazioni comuni**
- tolta: **usa le sue impostazioni**

Una casella si cambia solo con l'app **chiusa**; con l'app aperta si cambia dalle sue impostazioni. CorbolSup configurata dall'assistenza con `CorbolSup.ini` usa sempre le sue.
