@echo off
rem Compila CorbolSuite.exe con il compilatore C# incluso in Windows (.NET Framework 4.x)
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Compilatore csc.exe non trovato.
  exit /b 1
)
cd /d "%~dp0"
if not exist corbolsuite.ico powershell -NoProfile -ExecutionPolicy Bypass -File make-icon.ps1
set ICON=
if exist corbolsuite.ico set ICON=/win32icon:corbolsuite.ico
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:CorbolSuite.exe %ICON% ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Web.Extensions.dll /r:System.Security.dll ^
  CorbolSuite.cs Tray.cs MainForm.Store.cs Store.cs Tile.cs Apps.cs CorbolLink.cs CorbolAi.cs CorbolAiForm.cs AiPage.cs Lang.cs Version.cs
if errorlevel 1 (
  echo Compilazione fallita.
  exit /b 1
)
echo Creato CorbolSuite.exe
