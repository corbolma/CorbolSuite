**Italiano** · [English](Installation)

# Installazione

## Installare
1. Scarica `CorbolSuite-Setup-X.Y.Z.exe` dalla pagina [Releases](https://github.com/corbolma/CorbolSuite/releases/latest).
2. Avvialo. Se compare *Windows ha protetto il PC*, clicca **Ulteriori informazioni** → **Esegui comunque** (l'installer non è firmato con un certificato a pagamento).
3. Spunta le **app Corbol** che vuoi (quelle già installate sono segnate *(già installata)*) e, se vuoi, **Crea un collegamento sul desktop**.
4. Clicca **Installa**.

L'installer contiene solo CorbolSuite: alla fine CorbolSuite parte, **scarica** le app scelte dalle loro pagine su GitHub, controlla lo SHA-256 di ogni installer e le installa.

CorbolSuite si installa **solo per il tuo utente**, senza permessi di amministratore, in `%LOCALAPPDATA%\Programs\CorbolSuite`, con il collegamento nel menu Start e la voce in *Impostazioni → App*. Anche le app vanno in `%LOCALAPPDATA%\Programs`, ognuna nella sua cartella.

## Aggiornare
CorbolSuite cerca gli aggiornamenti delle app e di sé stessa (da sola quando torni alla finestra, al massimo una volta all'ora, o con **Cerca aggiornamenti** / **F5**). Con **Aggiorna tutto** si aggiorna per ultima, perché il suo installer chiude la finestra.

Si può anche scaricare il nuovo installer e avviarlo: riconosce la versione installata e la aggiorna.

## Disinstallare
*Impostazioni → App → App installate → CorbolSuite → Disinstalla*.

Vengono tolti il programma, i collegamenti, l'avvio con Windows e le impostazioni di CorbolSuite. **Le app Corbol installate restano dove sono**; ognuna si disinstalla da *Impostazioni → App* o dal tasto destro in CorbolSuite.

## Installazione silenziosa (per l'IT)
```bat
CorbolSuite-Setup-X.Y.Z.exe /silent            :: solo CorbolSuite, senza app
CorbolSuite-Setup-X.Y.Z.exe /silent /launch    :: e poi la avvia
CorbolSuite-Setup-X.Y.Z.exe /silent /force     :: consente di tornare a una versione più vecchia
"%LOCALAPPDATA%\Programs\CorbolSuite\Uninstall.exe" /uninstall /silent
```

## Dove sono i file
| Cosa | Dove |
|---|---|
| CorbolSuite | `%LOCALAPPDATA%\Programs\CorbolSuite` |
| Le app Corbol | `%LOCALAPPDATA%\Programs\<App>` |
| Impostazioni di CorbolSuite | `%APPDATA%\CorbolSuite` |
| Impostazioni dell'assistente comuni alle app | `%APPDATA%\Corbol\ai.txt` (chiavi cifrate con DPAPI di Windows) |
