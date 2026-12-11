@echo off
setlocal
cd /d "%~dp0"
call Test_Freelder.cmd /ci
if errorlevel 1 goto fail
powershell.exe -NoProfile -NonInteractive -Command "$r = Get-Content -LiteralPath 'Freelder-Test-Report.txt' -ErrorAction Stop; if (@($r | Where-Object { $_ -like 'PASS: *' }).Count -ne 96 -or $r[-1] -ne 'Failures: 0') { exit 1 }; exit 0"
if errorlevel 1 goto fail
call Build_Freelder.cmd /ci
if errorlevel 1 goto fail
call Verify_Freelder.cmd /ci
if errorlevel 1 goto fail
powershell.exe -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; try { $files=@('Freelder.exe','README.md','README_IT.md','LICENSE','CHANGELOG.md','Freelder.png','CONTRIBUTING.md','SECURITY.md','TEST_MANUALI.txt','WINDOWS_TRUST.txt'); foreach ($file in $files) { if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw ('Missing file: '+$file) } }; $dir=Join-Path (Get-Location) 'dist'; [void](New-Item -ItemType Directory -Path $dir -Force); $zip=Join-Path $dir 'Freelder-0.3.4-Windows.zip'; Compress-Archive -LiteralPath $files -DestinationPath $zip -Force; $hash=Get-FileHash -LiteralPath $zip -Algorithm SHA256; ($hash.Hash.ToLowerInvariant()+'  '+(Split-Path -Leaf $zip)) | Set-Content -LiteralPath (Join-Path $dir 'SHA256SUMS.txt') -Encoding ASCII; Write-Output $hash.Hash; exit 0 } catch { Write-Error $_ -ErrorAction Continue; exit 1 }"
if errorlevel 1 goto fail
echo OK: dist\Freelder-0.3.4-Windows.zip
echo OK: dist\SHA256SUMS.txt
if /i not "%~1"=="/ci" pause
exit /b 0
:fail
echo ERRORE: pacchetto non verificato. Non distribuire eventuali file precedenti in dist.
if /i not "%~1"=="/ci" pause
exit /b 1
