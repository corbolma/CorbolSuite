# CorbolSuite

Una finestra con tutte le app Corbol: mostra quelle installate sul PC, le apre con un clic, installa quelle che mancano e le tiene aggiornate. Per Windows 10/11, senza dipendenze.

- **Clic** o **Invio**: apre l'app, o la porta davanti se è già aperta
- **Frecce** o **Tab**: si spostano tra le app
- **Installa** e **Aggiorna**: scaricano l'app dalla sua pagina su GitHub, controllano lo SHA-256 e la installano; **Aggiorna tutto** le fa tutte
- **Tasto destro**: mostra l'app nella sua cartella, la reinstalla o la rimuove
- **Icona vicino all'orologio**: un clic apre la finestra, il tasto destro elenca le app. La X nasconde la finestra; per uscire si usa **Esci** dal menu, dove si può anche attivare **Avvia con Windows**
- **Assistente IA** (in alto, o dal menu dell'icona): le impostazioni dell'assistente comuni a tutte le app Corbol, cioè servizio (Claude Code, Claude, compatibile OpenAI come Mistral o Groq, assistente locale), chiavi, modelli e dati personali, più l'elenco delle app con la casella per seguirle o no. Una casella si cambia solo con l'app chiusa; le chiavi sono cifrate in `%APPDATA%\Corbol\ai.txt`
- **Cerca aggiornamenti** (o **F5**): rilegge le app e cerca versioni nuove, anche con altri aggiornamenti in attesa o in corso

Un'app aperta non si aggiorna e non si rimuove: va chiusa prima, per non perdere il lavoro. Fanno eccezione CorbolIp, CorbolSys e CorbolSup, che stanno vicino all'orologio e si riaprono da sole.

Segue la lingua (italiano o inglese) e il tema chiaro o scuro di Windows.

## Compilare
`build.bat` crea `CorbolSuite.exe`; `build-installer.bat` crea l'installer in `dist`; `test-suite.bat` lancia i controlli (con `/rete` scarica e verifica anche gli installer veri).

`CorbolLink.cs` è il file condiviso tra tutte le app Corbol: va tenuto identico.

Licenza MIT.
