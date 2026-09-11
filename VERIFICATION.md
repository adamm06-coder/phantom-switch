# Verification report · 10 September 2026

**Implemented:** native Windows Protect/Restore workflow, manual exact-value tagging, reviewed local suggestions, explicit aliases, stable session placeholders, guarded preview copying, temporary sessions, encrypted dictionary save/reopen/recovery/delete, and unsaved-work warnings.

**Observed result:** 32 automated test groups passed, zero failed in the public-release verification run, including real Windows clipboard paste, protected copying, and restored copying. This is an MVP; passing tests do not establish production readiness.

## Build and launch

- Windows 11 x64 host, .NET SDK 9.0.317.
- Release compilation completed with zero warnings/errors.
- Application and final test harness published self-contained for Windows x64 with Microsoft.NETCore.App **9.0.20** and Microsoft.WindowsDesktop.App **9.0.20**. Runtime versions were checked in the delivered runtime configuration.
- No third-party application package dependencies. Microsoft runtime packages were downloaded during development.
- The delivered `dist/win-x64/PhantomSwitch.exe` was launched visibly with an empty temporary session. Windows reported a ready, running process with title **Phantom Switch** and a nonzero native window handle.
- The public release includes source, an illustrated guide and a self-contained Windows package. The executable is unsigned.

## Engine coverage

The checked-in executable test harness covers repeated values; distinct entities; leftmost/longest overlap handling; embedded names and deliberate substring mode; case sensitivity; aliases and canonical restoration; Unicode and combining marks; apostrophes, punctuation and multiline text; unapproved numbers/dates; acceptance-example round trip; stable namespaces across prompts; alias/match-mode conflicts; exported-value locking; pause/resume restoration; reserved original-input syntax; nonrecursive protection/restoration; adjacent tokens; unknown, malformed, altered and wrong-session tokens; extra brackets and incomplete prefixes; contextual detection and numeric false-positive examples.

The acceptance example replaces both occurrences of Sarah Chen consistently, assigns separate person/company/email tokens, leaves `$25,000` untouched, restores recognized tokens, and flags changed tokens. The UI test also reopens its encrypted session and restores the original issued tokens.

## Storage coverage

- Real Windows DPAPI encrypt/decrypt round trip and saved/reopened canonical/token stability.
- Plaintext name/value absence from encrypted file bytes; explicit DTO inspection excludes prompt and response buffers.
- Temporary sessions, empty listings, storage probing, and the temporary-only UI workflow create no files in their configured storage directories.
- Unavailable secure storage disables Save; later encryption failure creates no plaintext fallback.
- Second-save replacement, explicit previous-save backup recovery, maximum-length session-name recovery, and dirty-state preservation.
- An interrupted-write orphan leaves the main dictionary usable.
- A real file-sharing lock forces atomic replacement to fail: the last valid dictionary is retained and the failed temp file is cleaned up.
- Corrupt envelope, tampered ciphertext and an invalid encrypted alias schema are rejected with clear errors.
- A concurrent stale writer is rejected without overwriting the newer dictionary.
- Deletion removes the main dictionary, backup and matching orphan temp files.

These are synthetic fault tests. No real power cut, disk-full event, cross-Windows-account decryption attempt, roaming-profile scenario, malware test, forensic erasure test, or external backup recovery was performed. DPAPI current-user scope was inspected in the native call flags.

## Interface coverage

Tests instantiate the real WPF MainWindow and route actual control/command events. They exercise manual selection; individual approve/reject and explicit bulk approval; selected-suggestion highlighting; adding aliases; live protected preview edits; copied-value locking; restoration counts and warnings; response-edit invalidation; new/save/rename/reopen/delete; session switching with separate in-memory buffers; cancel/accept close warnings; disabled saving when security is unavailable; preview Ctrl+C/context-menu command routing; Tab focus traversal; an editor's accessible name; shortcut registration; and 1280×920 / 900×700 layouts.

Rendered WPF window images were visually inspected. See `screenshots/protect-window.png`, `screenshots/restore-window.png`, and `screenshots/minimum-window.png`. These are rendered application visuals containing synthetic data, not photographs or screenshots of other applications. At minimum size the review panel scrolls, and the protected Copy button remains visible.

The main workflow uses an isolated clipboard test double to check copied values, command routing and stale-preview prevention. A separate real Windows clipboard test passed: writing a synthetic phrase, pasting into the original editor, copying protected output, restoring it, and copying the restored phrase. Early runs encountered `CLIPBRD_E_CANT_OPEN` and Windows access restrictions. A subsequent interactive run could access the clipboard; bounded retries in the test's read assertions handled transient contention. No failed clipboard assertion was skipped. The app itself was not changed to bypass an access restriction. Run `Test.ps1 -Clipboard` to reproduce the real clipboard check; it writes only synthetic text. The app reports a busy/unavailable clipboard without logging content.

A human keyboard-only end-to-end session, screen-reader session, multiple monitors, scaling factors beyond the rendered 96-DPI checks, and fresh-machine installation were not tested. Modal decision results were injected for automated close/save/delete flows; native MessageBox behavior was not independently automated.

## Release/privacy inspection

Reviewed application C#/XAML/project configuration and searched runtime application source for network clients, sockets, browser/process launching, remote asset URLs, diagnostics/loggers, filesystem access and clipboard access.

- Filesystem writes are confined to explicit SessionStore save/delete operations; there is no application prompt/response persistence or recovery store.
- The only application clipboard write is the explicit Windows clipboard adapter; ordinary editor copy/paste is native WPF behavior.
- No application network client, telemetry, remote logger, updater, remote asset loading, browser storage or background clipboard interception was found.
- XAML schema URLs are namespace identifiers, not remotely fetched dependencies.
- No unsafe BinaryFormatter deserialization; the release runtime configuration disables it.
- Runtime DLLs include Microsoft's general-purpose framework components; their presence is not an application network operation.

This was a source/configuration inspection plus targeted runtime tests, not a packet capture, operating-system-wide file trace, penetration test, or formal security certification. Windows, clipboard history, paging, crash dumps, input services, malware and external backups remain outside app-controlled guarantees.

## Evidence and reproducibility

The public educational page was checked in the Codex in-app browser at desktop and mobile widths. Section links, the fictional-example disclosure, FAQ disclosures, loaded images and horizontal overflow were checked. Five public walkthrough images are rendered directly from WPF with fictional data; the page accepts no sensitive text. The latest full clipboard suite also passed after refining the screenshot renderer, without changing desktop application behavior.

- `verification-test-log.txt`: self-contained public-release harness run, **32 passed / 0 failed**, including the real clipboard suite.
- `tests/PhantomSwitch.Tests/Program.cs`: synthetic cases and UI workflow harness.
- `Test.ps1`: reproducible tests; add `-Clipboard` for the separate interactive desktop clipboard check.
- `Build.ps1`: self-contained Windows package or `-FrameworkDependent` build.
- `IMPLEMENTATION.md`: matching rules, detector limitations, storage design and privacy boundaries.

Remaining product limitations include heuristic name detection, no cross-account dictionary recovery/export, no fuzzy token recovery, no installer/signing, and the need to rebuild for runtime security updates. Details left in protected text may still identify a person; restoration does not validate an external response's accuracy or meaning.
