# Phantom Switch v0.1.1 — MIT licensing release

The source code and documentation are now available under the [MIT License](https://github.com/adamm06-coder/phantom-switch/blob/main/LICENSE), copyright 2026 adamm06-coder. The license is included in both downloads, and future application builds copy it into their output automatically. Microsoft runtime license notices remain included separately.

This is a licensing and documentation update. Application and runtime binaries are identical to the tested v0.1.0 release; the application assembly version remains 0.1.0. The package checksums have changed because its documentation and license have changed. The original v0.1.0 release remains available.

Replace selected sensitive details before sharing plain text, then restore exact placeholders in a response with the same local session.

## Download and start

Download **PhantomSwitch-Windows-x64.zip**, choose **Extract All**, then open **PhantomSwitch.exe**. Keep the extracted files together. The Windows x64 package includes .NET 9.0.20; no separate runtime, account, API key or local AI model is needed.

See the [illustrated walkthrough](https://adamm06-coder.github.io/phantom-switch/) and [user guide](https://github.com/adamm06-coder/phantom-switch/blob/main/USER_GUIDE.md).

## Included

- Manual selection and exact-value tagging for people, organizations, contact details, identifiers, dates, numbers and custom strings.
- Local detection suggestions that require individual or explicit bulk approval.
- Consistent session-specific placeholders, explicit aliases, and stable canonical restoration.
- Protect/Restore previews with copy controls, counts and changed-token warnings.
- Temporary sessions and explicit encrypted dictionary saving with Windows account protection.
- Save/reopen/rename/delete, previous-save backups and unsaved-work warnings.
- Illustrated examples, full source, setup instructions and verification notes.

## Verification and limits

**32 automated test groups passed**, including a real Windows clipboard round trip, real DPAPI storage, matching edge cases, saved-session recovery, corruption handling and WPF workflows. See the [verification report](https://github.com/adamm06-coder/phantom-switch/blob/main/VERIFICATION.md).

This is an unsigned MVP, not a production certification. Windows may show an unfamiliar-publisher warning. Use the attached SHA-256 checksums to check the downloaded files. Detection can miss private details. Remaining context may still identify someone. Restoration does not verify factual accuracy or meaning. Windows clipboard history, paging, malware and external backups remain outside the app's control.

Plain text only. No document import, AI-provider integration, automatic submission, cloud sync, clipboard monitoring, telemetry or automatic updater. Saved dictionaries normally reopen under the same Windows user profile. Rebuild future releases for runtime security updates.

Please report issues using fictional data only; never attach a real sensitive prompt or session dictionary.
