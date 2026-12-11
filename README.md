# Freelder

![Freelder icon](Freelder.png)

**Free your files. Take back control.**

Freelder is a lightweight Windows utility for investigating locked files and folders, identifying processes that may be responsible and resolving stubborn file access problems.

[Italiano](README_IT.md) · [Changelog](CHANGELOG.md) · [Security](SECURITY.md)

## Features

- Drag and drop a file or folder, or browse using the built-in bilingual path picker. Locked files can be selected without opening their contents.
- Detect processes associated with file locks using Windows Restart Manager and native diagnostics.
- Inspect extended Windows paths and unusual filenames without guessing similar names.
- Request normal application closure or separately confirm forced termination.
- Delete a verified individual file through its context menu.
- Scan folders with progress indicators, counters and cancellation.
- Export a local diagnostic report on request.
- Italian and English interfaces with a saved language preference.
- No installation, account, telemetry or network access required for operation.

## Download

Open the repository's **Releases** section and download `Freelder-0.3.4-Windows.zip` and `SHA256SUMS.txt`. Extract the ZIP and open `Freelder.exe`. Windows 10/11 with .NET Framework 4.x is required. The executable is unsigned unless the release explicitly states otherwise.

To compare the archive with its published checksum, run this in PowerShell in the download folder:

```powershell
Get-FileHash -LiteralPath .\Freelder-0.3.4-Windows.zip -Algorithm SHA256
```

Compare the hash with the corresponding value in `SHA256SUMS.txt`. A matching checksum establishes file integrity relative to that published value, not an antivirus verdict.

## Usage

1. Drag a file or folder into the window or select it using the browse buttons.
2. Review the scan results and any warnings about incomplete analysis.
3. Save your work. Use the release button only for processes you recognise and intend to close.
4. To permanently delete a verified file, use its context menu and review the confirmation.
5. Use the language button and reopen Freelder to switch languages.

## Safety and limitations

Forced termination can lose unsaved work. Deletion is permanent and does not use the Recycle Bin. Directory deletion is not supported. Freelder refuses destructive operations when identity checks fail, but locks can change and scans are not exhaustive. Protected or inaccessible processes may not be identified. Reparse-point directories are skipped. Read-only deletion depends on filesystem support. A cancelled scan cannot be used for destructive operations. Native operations may delay cancellation. Use disposable files for testing.

Reports can contain local paths and process names. Review them before sharing. Freelder does not change antivirus settings. Do not ignore a Windows security detection.

## Build and test from source

Windows 10/11 with .NET Framework 4.x and its C# compiler is required. No third-party libraries are used.

Run `Test_Freelder.cmd` (96 checks on a complete run, `Failures: 0`), then `Build_Freelder.cmd` and `Verify_Freelder.cmd`. The latter produces a metadata and signature report. Run `Package_Freelder.cmd` to execute all three steps and create the portable ZIP and checksum in `dist`. The `/ci` argument disables interactive pauses in the scripts.

The GitHub Actions workflow runs tests, builds and packages on Windows. The workflow uploads artifacts but does not publish releases automatically. See [Contributing](CONTRIBUTING.md) and [manual tests](TEST_MANUALI.txt).

## License

MIT; see [LICENSE](LICENSE).
