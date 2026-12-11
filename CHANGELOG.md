# Changelog

## 0.3.4 — Modal test lifecycle fix (local test candidate)

- Exercise the picker with the same modal dialog mechanism as the application.
- Remove explicit Close after setting the picker result; guard callbacks during shutdown.
- Record UI exceptions and per-window diagnostics in the test report. Retain the 96 checks.
- Windows verification is required before distribution.

## 0.3.3 — Navigation and adaptive layout (local test candidate)

- Normalize copied directory paths before validating them; use ordinary metadata lookup for safe conventional paths and keep exact native paths for anomalous names.
- Replace fixed control positions with adaptive layouts in both windows. Show the build version in the picker title.
- Add 24 path and interactive Windows GUI checks in both languages. Publication requires manual verification.

## 0.3.2 — Folder navigation fix (test candidate)

- Accept directory paths with a trailing separator without changing file names.
- Navigate to a typed directory in file mode using Go, Enter or Scan file.
- Clear previous listing when starting navigation.
- Add eleven picker routing and path regression checks. Windows verification pending.

## 0.3.1 — File selection fix

- Replaced Windows file and folder dialogs with a bilingual path picker that lists filesystem entries without opening file contents.
- Added direct path entry, drive and parent navigation, and ten regression checks.
- Kept the existing scan, process and deletion engine unchanged.

## 0.3.0 — First public release candidate

- Version metadata and diagnostic report updated to 0.3.0.
- Removed source comments without changing executable statements other than version strings.
- Added English and Italian documentation, MIT license, contribution and security policies.
- Added noninteractive build scripts, portable packaging and SHA-256 generation.
- Added Windows CI for regression tests, builds and downloadable artifacts.
- Preserved the 51 regression checks from 0.2.7. All 51 checks passed on Windows; GitHub Actions passed after the SHA-256 checkout fix.

## 0.2.7 — International Update

- English and Italian interfaces, saved language preference, new icon.
- Nine localization checks; 51 checks passed on the development PC.

## 0.2.6 — Windows Trust Update

- Windows asInvoker manifest, product metadata and signature/hash verification.
- 42 checks passed on the development PC.

## 0.2.5 — Performance Update

- Background path validation, streaming enumeration, progress counters, cancellation and diagnostic reports.
- 39 checks passed on the development PC.

## 0.2.4 — Security Update

- Process identity checks, exact path handling, verified file identity and safer confirmations.
- 28 checks passed on the development PC.

## 0.2.3

- Original stable development baseline.
