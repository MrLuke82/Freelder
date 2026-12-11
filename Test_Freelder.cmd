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
"%CSC%" /nologo /target:exe /win32icon:"Freelder.ico" /win32manifest:"Freelder.manifest" /main:FreelderApp.SecurityTests /platform:anycpu /out:"Freelder.SecurityTests.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "Freelder.cs" "Language.cs" "SecurityTests.cs" > "Freelder-Test-Report.txt" 2>&1
if errorlevel 1 goto fail
"Freelder.SecurityTests.exe" >> "Freelder-Test-Report.txt" 2>&1
set "RESULT=%ERRORLEVEL%"
type "Freelder-Test-Report.txt"
echo Codice esito: %RESULT%
if /i not "%~1"=="/ci" pause
exit /b %RESULT%
:fail
type "Freelder-Test-Report.txt"
echo ERRORE: compilazione test fallita.
if /i not "%~1"=="/ci" pause
exit /b 1
