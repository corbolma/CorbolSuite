@echo off
rem Compila e lancia i controlli. Con una cartella come argomento ci salva le foto della finestra.
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
cd /d "%~dp0"
"%CSC%" /nologo /define:TEST /codepage:65001 /out:tests\SuiteTests.exe /main:CorbolSuite.SuiteTests ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Web.Extensions.dll /r:System.Security.dll ^
  tests\SuiteTests.cs CorbolSuite.cs Tray.cs MainForm.Store.cs Store.cs Tile.cs Apps.cs CorbolLink.cs CorbolAi.cs CorbolAiForm.cs AiPage.cs Lang.cs Version.cs Setup.cs || exit /b 1
tests\SuiteTests.exe %*
