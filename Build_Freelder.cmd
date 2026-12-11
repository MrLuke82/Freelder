@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo ERRORE: compilatore .NET Framework 4.x non trovato.
  if /i not "%~1"=="/ci" pause
  exit /b 1
)
set "STAGE=.freelder-build-%RANDOM%-%RANDOM%"
mkdir "%STAGE%" 2>nul
if errorlevel 1 (
  echo ERRORE: impossibile creare la cartella temporanea di compilazione.
  if /i not "%~1"=="/ci" pause
  exit /b 1
)
echo Compilazione Freelder 0.3.4...
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /win32icon:"Freelder.ico" /win32manifest:"Freelder.manifest" /out:"%STAGE%\Freelder.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "Freelder.cs" "Language.cs"
if errorlevel 1 goto fail
move /y "%STAGE%\Freelder.exe" "Freelder.exe" >nul
if errorlevel 1 goto fail
rmdir "%STAGE%" 2>nul
echo OK: "%~dp0Freelder.exe"
echo Ora puoi eseguire Verify_Freelder.cmd per controllare versione, firma e SHA-256.
if /i not "%~1"=="/ci" pause
exit /b 0
:fail
echo ERRORE: compilazione o sostituzione fallita. Chiudi Freelder e riprova.
echo Eventuali file temporanei sono conservati in "%STAGE%".
if /i not "%~1"=="/ci" pause
exit /b 1
