@echo off
setlocal
cd /d "%~dp0"
if not exist "Freelder.exe" (
  echo ERRORE: prima esegui Build_Freelder.cmd.
  if /i not "%~1"=="/ci" pause
  exit /b 1
)
set "FREELDER_EXE=%~dp0Freelder.exe"
set "FREELDER_REPORT=%~dp0Freelder-Windows-Report.txt"
powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; try { $p=$env:FREELDER_EXE; $v=[System.Diagnostics.FileVersionInfo]::GetVersionInfo($p); $h=Get-FileHash -LiteralPath $p -Algorithm SHA256; $s=Get-AuthenticodeSignature -LiteralPath $p; $lines=@('Freelder 0.3.4 - Windows verification',('Date: '+(Get-Date -Format o)),'File: Freelder.exe',('Product: '+$v.ProductName),('File version: '+$v.FileVersion),('Product version: '+$v.ProductVersion),('SHA256: '+$h.Hash),('Signature status: '+$s.Status)); if ($s.SignerCertificate) { $lines+=('Signer: '+$s.SignerCertificate.Subject) }; $lines+='This is not an antivirus verdict.'; $lines | Set-Content -LiteralPath $env:FREELDER_REPORT -Encoding UTF8; $lines | Write-Output; if ($v.FileVersion -ne '0.3.4.0' -or $v.ProductName -ne 'Freelder') { Write-Error 'Unexpected build version or product.' }; exit 0 } catch { Write-Error $_ -ErrorAction Continue; exit 1 }"
set "RESULT=%ERRORLEVEL%"
if not "%RESULT%"=="0" echo ERRORE: verifica non completata correttamente.
if "%RESULT%"=="0" echo Report: Freelder-Windows-Report.txt
if /i not "%~1"=="/ci" pause
exit /b %RESULT%
