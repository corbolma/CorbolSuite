**Italiano** · [English](Building-and-releasing)

# Compilare e rilasciare

Non serve Visual Studio né l'SDK .NET: si usa il compilatore C# di .NET Framework 4.x incluso in Windows (`csc.exe`). Il codice è quindi in **C# 5** (niente `$"..."`, `?.`, `=>` nei membri, `nameof`). L'interfaccia è in WinForms.

## File
| File | Contenuto |
|---|---|
| `CorbolSuite.cs` | avvio, finestra principale |
| `Tile.cs` | la casella di un'app |
| `Apps.cs` | le app installate: dove sono, che versione hanno, se sono aperte |
| `Store.cs`, `MainForm.Store.cs` | ultime versioni su GitHub, download con controllo SHA-256, installa, aggiorna, rimuovi |
| `Tray.cs` | icona vicino all'orologio e avvio con Windows |
| `AiPage.cs`, `CorbolAiForm.cs` | finestra «Assistente IA» con le impostazioni comuni (il secondo è uguale in tutte le app Corbol) |
| `CorbolAi.cs` | motore IA comune a tutte le app Corbol (**file condiviso**, va tenuto identico) |
| `CorbolLink.cs` | collegamento tra le app Corbol e loro elenco (**file condiviso**, va tenuto identico) |
| `Setup.cs` | l'installer, che contiene `CorbolSuite.exe` come risorsa |
| `Version.cs` | versione |
| `Lang.cs` | lingua dell'interfaccia (italiano e inglese) |
| `tests\SuiteTests.cs`, `test-suite.bat` | controlli automatici |
| `make-icon.ps1` | genera `corbolsuite.ico` e `icon-preview.png` |
| `build.bat`, `build-installer.bat`, `bump-version.ps1` | compilazione, installer, versione |
| `wiki\*.md`, `publish-wiki.ps1` | pagine della wiki e script che le pubblica |

I file condivisi arrivano da [CorbolPrompt](https://github.com/corbolma/CorbolPrompt) con il suo `copy-shared.ps1`: non vanno cambiati qui.

## Compilare e provare
```bat
build.bat               :: crea CorbolSuite.exe
build-installer.bat     :: crea l'installer in dist
test-suite.bat          :: lancia i controlli
test-suite.bat /rete    :: scarica e verifica anche gli installer veri
```
Chiudi CorbolSuite prima di compilare (tasto destro sull'icona → Esci), altrimenti l'exe è bloccato.

## Pubblicare una release
```bat
git commit -am "Versione X.Y.Z"
git tag vX.Y.Z
git push --follow-tags
gh release create vX.Y.Z dist\CorbolSuite-Setup-X.Y.Z.exe --title "CorbolSuite X.Y.Z" --notes-file note.md
```
Nelle note metti la riga `SHA-256: ...` dell'installer: CorbolSuite la usa per verificare i download, anche quelli delle altre app.

## Pubblicare la wiki
Le pagine sono nella cartella `wiki\` del repository. Dopo averle cambiate:
```bat
powershell -ExecutionPolicy Bypass -File publish-wiki.ps1
```
Lo script clona la wiki in una cartella temporanea, la rende uguale a `wiki\` e fa il push.
