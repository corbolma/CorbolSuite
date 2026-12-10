@echo off
rem Crea dist\CorbolSuite-Setup-X.Y.Z.exe: compila CorbolSuite.exe e lo incorpora nell'installer.
rem   build-installer.bat            -> usa la versione attuale di Version.cs
rem   build-installer.bat patch      -> incrementa 1.0.0 -> 1.0.1 (anche: minor, major, o una versione esplicita)
setlocal
cd /d "%~dp0"
if not "%~1"=="" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0bump-version.ps1" %1 || exit /b 1
)
for /f "delims=" %%V in ('powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0bump-version.ps1" show') do set VER=%%V
call "%~dp0build.bat" || exit /b 1
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist dist mkdir dist
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:dist\CorbolSuite-Setup-%VER%.exe ^
  /win32icon:corbolsuite.ico /win32manifest:setup.manifest /resource:CorbolSuite.exe,CorbolSuite.payload ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll ^
  Setup.cs Apps.cs CorbolLink.cs Version.cs Lang.cs
if errorlevel 1 (
  echo Compilazione installer fallita.
  exit /b 1
)
for /f "delims=" %%H in ('certutil -hashfile dist\CorbolSuite-Setup-%VER%.exe SHA256 ^| findstr /v ":"') do if not defined SHA set SHA=%%H
echo Creato dist\CorbolSuite-Setup-%VER%.exe
echo SHA-256: %SHA%
