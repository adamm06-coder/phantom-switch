# Implementation notes

## Stack and boundaries

C# / WPF on .NET 9, using the installed Windows desktop SDK. WPF supplies native text editors, keyboard commands, labels, selection highlighting and resizing. There are no third-party application package dependencies, embedded browser, local LLM, remote fonts or web assets. Application modules are separate from the executable test harness. The static public documentation site is separate from the desktop app; it accepts no private text and makes no app data submissions.

The bundled runtime is identified in `dist/win-x64/PhantomSwitch.runtimeconfig.json`. .NET 9 is supported through November 10, 2026; plan a framework upgrade before then. Self-contained releases must be rebuilt to receive runtime patches; there is intentionally no updater. See [Microsoft's support policy](https://dotnet.microsoft.com/en-us/platform/support/policy) and [September 2026 servicing notice](https://support.microsoft.com/en-us/servicing/dotnet/net-9/2026/net-9-0-update-september-8-2026).

## Matching and stable identity

Each session has a random GUID; its full uppercase 32-hex representation is the placeholder namespace. Example: `[[PS_0123456789ABCDEF0123456789ABCDEF_PERSON_001]]`. Category and monotonically increasing session sequence identify an entity. The full namespace favors collision resistance over compact tokens.

The engine scans original text left to right. At each position it tries approved aliases in descending length order, indexed by first character. Ties use deterministic ordinal token order. It writes output separately and never revisits generated output. Matching is ordinal and case-sensitive. Whole-value matching checks Unicode letter, number, mark and connector boundaries at word-like edges; deliberate exact-substring mode bypasses those checks. Punctuation, apostrophes, whitespace, surrogate pairs and line breaks outside replaced spans remain unchanged. Overlap resolution is leftmost, then longest at that starting position.

Alias ownership is exact and exclusive across the session, including paused entities. A repeated registered value reuses its existing entity; conflicting ownership or a conflicting matching mode returns a clear error. Similar spellings need an explicit alias action. Pausing retains the token and canonical value. The public alias collection is read-only.

Copying protected text locks restoration meanings before the clipboard operation, conservatively including a failed copy attempt. Saving also locks all current meanings. Every reopened mapping is locked because an older disk copy cannot prove whether its token has since been exported. New aliases can be added to locked entities, but the canonical restoration value remains fixed. New mappings in an existing session use its next sequence.

Protection is recomputed synchronously on edits and again at the copy boundary. A failed preview clears old output and disables copying. Ordinary WPF preview Copy commands are guarded alongside the main Copy buttons. Response edits, mapping changes and session changes invalidate restoration; the user must explicitly preview again.

Reserved-token scanning recognizes bracketed `PS` prefixes, bare `PS_` prefixes, altered casing, added/missing brackets, incomplete tokens and other modifications that retain a recognizable prefix. Original input spans matching that reserved syntax remain unchanged and block protected copying. Restoration only substitutes an entire exact recognized candidate. Unknown or foreign-session candidates are preserved and counted. A prefix that has been changed beyond recognition cannot be reliably recognized or counted; no fuzzy identity inference is attempted. Inserted canonical values are not recursively processed.

## Detection

All detectors are bounded-time regular expressions executed locally. Email suggestions require a domain structure. Phone suggestions require common separated groups and 10–18 digits (including optional extension), excluding simple ISO dates; national numbering validity is not fully checked. Identifier suggestions require explicit contextual labels such as `Account number:` or `Employee ID:`. Unlabeled long numbers, ordinary budgets, dates, measurements and currencies are not classified automatically.

People use a small set of title/label cues (for example `Dr.` or `Contact:`) and multiword capitalized Unicode names. Organizations use suffix cues such as `LLC`, `Manufacturing` or `University`. These are visibly labeled heuristics, not confidence scores or comprehensive named-entity recognition. The acceptance example's Sarah Chen can always be manually approved; a bare name need not be detected. Suggestions are distinct by exact value and category; selecting one highlights its first suggested span. Approval covers matching occurrences throughout the text. Editing clears suggestions, and rescan can reintroduce previously rejected suggestions.

## Storage and interrupted writes

SessionStore serializes an explicit versioned dictionary DTO: ID, encrypted name, next sequence, tokens, categories, canonical values, aliases, match modes and enabled state. UI text buffers are not in the DTO. Temporary session work and secure-storage probing create no files or directories. Secure-storage availability is checked by a random in-memory encrypt/decrypt round trip.

Windows DPAPI `CryptProtectData` / `CryptUnprotectData` uses current-user scope with UI forbidden; the machine-wide flag is never set. No fixed key or custom cipher exists. See [Microsoft's DPAPI documentation](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata). Plain byte buffers and unmanaged crypto buffers are zeroed after use; managed strings and external operating-system behavior are not claimed to be securely erased.

Saving encrypts first, verifies decryption/schema, then opens a short-lived exclusive lock. It compares the on-disk encrypted-file fingerprint to the loaded version to reject stale concurrent saves. It writes ciphertext to a unique sibling temp file, flushes with write-through, then performs a same-volume atomic replacement with a previous-save encrypted backup. First save uses an atomic rename. Failure before replacement preserves the previous file; process interruption may leave an encrypted orphan. There is no plaintext fallback. Disk/power-loss durability still depends on Windows and the filesystem; no real power-cut test was conducted.

Reopening validates the envelope, Windows decryption, schema version, GUID, token namespace/category/sequence, aliases and canonical values. A corrupt/unavailable dictionary produces a generic clear error without exposing its contents. Backup recovery is explicitly selected and marked dirty. Re-saving a recovered backup rotates the former main file into the backup slot. Delete removes the selected main dictionary, local backup and matching orphan temp files. It is not forensic erasure. Independent open copies in other app processes cannot be erased from those processes' memory.

## Runtime privacy review

Application source contains no network client, telemetry sink, logger, browser, updater, global input hook or clipboard watcher. Exceptions are handled without logging pasted text. Pasted HTML/script remains TextBox content. Only explicit dictionary-save operations invoke file creation; delete and reopen operate on the configured dictionary directory. There is no application recovery file or browser storage. User-controlled text editors and explicit Copy actions use Windows clipboard facilities. Local development scripts/downloads and synthetic test artifacts are separate from normal runtime behavior.

This is an MVP, not a hardened production release. Windows diagnostics, paging, input services, malware, clipboard history, backups and an already-compromised user profile remain outside its protection boundary.
