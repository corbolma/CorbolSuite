[Italiano](Installazione) · **English**

# Installation

## Install
1. Download `CorbolSuite-Setup-X.Y.Z.exe` from the [Releases](https://github.com/corbolma/CorbolSuite/releases/latest) page.
2. Run it. If *Windows protected your PC* appears, click **More info** → **Run anyway** (the installer is not signed with a paid certificate).
3. Tick the **Corbol apps** you want (those already installed are marked *(already installed)*) and, if you like, **Create a desktop shortcut**.
4. Click **Install**.

The installer only holds CorbolSuite: at the end CorbolSuite starts, **downloads** the chosen apps from their GitHub pages, checks the SHA-256 of each installer and installs them.

CorbolSuite installs **for your user only**, without administrator rights, in `%LOCALAPPDATA%\Programs\CorbolSuite`, with a Start menu shortcut and an entry in *Settings → Apps*. The apps also go to `%LOCALAPPDATA%\Programs`, each in its own folder.

## Update
CorbolSuite looks for updates of the apps and of itself (by itself when you return to the window, at most once an hour, or with **Check for updates** / **F5**). With **Update all** it updates itself last, because its installer closes the window.

You can also download the new installer and run it: it recognizes the installed version and updates it.

## Uninstall
*Settings → Apps → Installed apps → CorbolSuite → Uninstall*.

This removes the program, the shortcuts, starting with Windows and CorbolSuite's settings. **The installed Corbol apps stay where they are**; each one is uninstalled from *Settings → Apps* or with a right-click in CorbolSuite.

## Silent install (for IT)
```bat
CorbolSuite-Setup-X.Y.Z.exe /silent            :: CorbolSuite only, no apps
CorbolSuite-Setup-X.Y.Z.exe /silent /launch    :: and then start it
CorbolSuite-Setup-X.Y.Z.exe /silent /force     :: allows going back to an older version
"%LOCALAPPDATA%\Programs\CorbolSuite\Uninstall.exe" /uninstall /silent
```

## Where the files are
| What | Where |
|---|---|
| CorbolSuite | `%LOCALAPPDATA%\Programs\CorbolSuite` |
| The Corbol apps | `%LOCALAPPDATA%\Programs\<App>` |
| CorbolSuite settings | `%APPDATA%\CorbolSuite` |
| Assistant settings shared by the apps | `%APPDATA%\Corbol\ai.txt` (keys encrypted with Windows DPAPI) |
