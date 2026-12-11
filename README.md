# Freelder

![Freelder icon](Freelder.png)

**Free your files. Take back control.**

[![Latest release](https://img.shields.io/github/v/release/MrLuke82/Freelder)](https://github.com/MrLuke82/Freelder/releases/latest) [![Windows build and tests](https://github.com/MrLuke82/Freelder/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/MrLuke82/Freelder/actions/workflows/windows.yml) [![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE) ![Platform: Windows](https://img.shields.io/badge/platform-Windows-blue.svg)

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

[![Download Freelder](https://img.shields.io/badge/Download-Freelder-0078D4?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/MrLuke82/Freelder/releases/latest)

Open the [latest release](https://github.com/MrLuke82/Freelder/releases/latest) and download `Freelder-0.3.4-Windows.zip` and `SHA256SUMS.txt`. Extract the ZIP and open `Freelder.exe`. Windows 10/11 with .NET Framework 4.x is required. The executable is unsigned unless the release explicitly states otherwise.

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

## Screenshots

The screenshots below show Freelder 0.3.4 on Windows using a disposable test file held open by Python.

| 1. Main window | 2. Built-in file picker |
| --- | --- |
| ![Freelder main window](screenshots/01-main-window.webp) | ![File picker showing the demo file](screenshots/02-file-picker.webp) |

| 3. Lock detected | 4. File released |
| --- | --- |
| ![Python identified as the locking process](screenshots/03-lock-detected.webp) | ![No lock detected; Delete file context menu](screenshots/04-lock-released.webp) |

The final screenshot shows the file without a detected lock, not a completed deletion. Deletion remains a separate, permanent action.

## Safety and limitations

Forced termination can lose unsaved work. Deletion is permanent and does not use the Recycle Bin. Directory deletion is not supported. Freelder refuses destructive operations when identity checks fail, but locks can change and scans are not exhaustive. Protected or inaccessible processes may not be identified. Reparse-point directories are skipped. Read-only deletion depends on filesystem support. A cancelled scan cannot be used for destructive operations. Native operations may delay cancellation. Use disposable files for testing.

Reports can contain local paths and process names. Review them before sharing. Freelder does not change antivirus settings. Do not ignore a Windows security detection.

## Build and test from source

Windows 10/11 with .NET Framework 4.x and its C# compiler is required. No third-party libraries are used.

Run `Test_Freelder.cmd` (96 checks on a complete run, `Failures: 0`), then `Build_Freelder.cmd` and `Verify_Freelder.cmd`. The latter produces a metadata and signature report. Run `Package_Freelder.cmd` to execute all three steps and create the portable ZIP and checksum in `dist`. The `/ci` argument disables interactive pauses in the scripts.

The GitHub Actions workflow runs tests, builds and packages on Windows. The workflow uploads artifacts but does not publish releases automatically. See [Contributing](CONTRIBUTING.md) and [manual tests](TEST_MANUALI.txt).

## License

MIT; see [LICENSE](LICENSE).
