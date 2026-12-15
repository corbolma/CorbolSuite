[Italiano](Compilare-e-rilasciare) · **English**

# Building and releasing

No Visual Studio or .NET SDK needed: the C# compiler of .NET Framework 4.x included in Windows (`csc.exe`) is used. The code is therefore **C# 5** (no `$"..."`, `?.`, expression-bodied members, `nameof`). The interface is WinForms.

## Files
| File | Contents |
|---|---|
| `CorbolSuite.cs` | startup, main window |
| `Tile.cs` | an app's tile |
| `Apps.cs` | the installed apps: where they are, which version, whether they are open |
| `Store.cs`, `MainForm.Store.cs` | latest versions on GitHub, downloads checked with SHA-256, install, update, remove |
| `Tray.cs` | icon next to the clock and start with Windows |
| `AiPage.cs`, `CorbolAiForm.cs` | "AI assistant" window with the shared settings (the second is the same in all Corbol apps) |
| `CorbolAi.cs` | AI engine shared by all Corbol apps (**shared file**, keep it identical) |
| `CorbolLink.cs` | link between the Corbol apps and their list (**shared file**, keep it identical) |
| `Setup.cs` | the installer, which holds `CorbolSuite.exe` as a resource |
| `Version.cs` | version |
| `Lang.cs` | interface language (English and Italian) |
| `tests\SuiteTests.cs`, `test-suite.bat` | automatic checks |
| `make-icon.ps1` | generates `corbolsuite.ico` and `icon-preview.png` |
| `build.bat`, `build-installer.bat`, `bump-version.ps1` | build, installer, version |
| `wiki\*.md`, `publish-wiki.ps1` | wiki pages and the script that publishes them |

The shared files come from [CorbolPrompt](https://github.com/corbolma/CorbolPrompt) through its `copy-shared.ps1`: do not change them here.

## Build and test
```bat
build.bat               :: creates CorbolSuite.exe
build-installer.bat     :: creates the installer in dist
test-suite.bat          :: runs the checks
test-suite.bat /rete    :: also downloads and verifies the real installers
```
Close CorbolSuite before building (right-click the icon → Exit), otherwise the exe is locked.

## Publishing a release
```bat
git commit -am "Version X.Y.Z"
git tag vX.Y.Z
git push --follow-tags
gh release create vX.Y.Z dist\CorbolSuite-Setup-X.Y.Z.exe --title "CorbolSuite X.Y.Z" --notes-file note.md
```
Put the installer's `SHA-256: ...` line in the notes: CorbolSuite uses it to verify downloads, the other apps' too.

## Publishing the wiki
The pages are in the `wiki\` folder of the repository. After changing them:
```bat
powershell -ExecutionPolicy Bypass -File publish-wiki.ps1
```
The script clones the wiki into a temporary folder, makes it match `wiki\` and pushes.
