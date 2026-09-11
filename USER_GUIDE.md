# Phantom Switch · Windows MVP

Phantom Switch replaces selected sensitive details in plain text and restores exact placeholders using the corresponding local session. It does not guarantee anonymity or identify every private detail.

## Launch the provided Windows build

1. Extract **PhantomSwitch-Windows-x64.zip** completely into a local folder.
2. Open **PhantomSwitch.exe** inside the extracted folder. Keep the accompanying files together.
3. The build includes its .NET runtime. No account, API key, AI model, installer, administrator access, or network connection is needed for normal use.

The unpacked build in this delivery is also at `dist\win-x64\PhantomSwitch.exe`. Windows x64 is the built target; Windows 11 was used for verification. The MVP is unsigned and is not a production certification or a Microsoft Store release.

## Protect text

1. Paste the original into **Protect → Original text**.
2. Select a value and choose **Protect selection**, or type the exact value in the review panel.
3. Choose its category and select **Add as new entity**. Values are case-sensitive. By default, a name such as `Ann` does not match inside `Annual`.
4. Use **Exact substring** deliberately for partial identifiers or custom substrings that must match inside other text. Numbers and dates can be manually selected; replacing them can affect calculations or reasoning.
5. Optionally **Scan for suggestions**. Select a suggestion to highlight its original occurrence, then **Approve** or **Reject**. **Approve all shown** is an explicit bulk approval. Scanning alone never replaces anything.
6. Review the approved list and protected preview, then **Copy protected text**.

Review replacements before copying. Details that remain may still identify someone. Input that already contains reserved Phantom Switch token syntax is preserved, with copying disabled until that syntax is removed from the original editor.

To group aliases, select an approved entity, enter another spelling in **Exact value to protect**, and choose **Add value as alias**. Similar names are never merged automatically. Every alias restores to the entity's displayed **canonical restoration value**, initially the first registered original. This value can be edited before copying or saving. Copying, saving, or reopening locks it. Use a new entity or session for different restoration meaning.

**Pause / resume** controls future protection. Pausing retains the restoration dictionary, including issued placeholders. Registered values are never reassigned to another entity and issued token numbers are never reused. To handle the same literal string with different meanings, use separate sessions.

## Restore a response

1. Choose the session used to protect the original prompt.
2. Open **Restore** and paste the external response.
3. Select **Preview restoration**. Review restored occurrence counts and warnings.
4. **Copy restored text** after reviewing it.

Only exact recognized placeholders restore. Unknown, modified, or wrong-session tokens remain visible. The app never guesses identities. Editing the response or switching sessions clears the restoration preview and disables copying until a new preview is requested. Restoration does not verify factual accuracy, relationships, or meaning.

## Sessions

- **New** creates a temporary session. Session switching retains the open sessions' text only in app memory.
- **Rename** changes the dictionary's name; it creates an unsaved change.
- **Save** explicitly encrypts the dictionary and its name using Windows account protection. **Original prompts and response buffers are not included.** The registered sensitive values themselves necessarily belong to the saved dictionary.
- **Reopen** lists locally saved dictionaries. An already-open dictionary selects its in-memory session. Close it first if you want to reload its disk copy.
- A previous-save backup can be opened explicitly. It may lack newer mappings. Review it and save to recover it; corruption never silently triggers a fallback.
- **Close session** discards unsaved mappings and text after a warning. Closing the app checks all open sessions. Saved-session mapping changes need another Save.
- **Delete saved…** lets you choose any saved dictionary, including an unreadable one. Deletion removes its local backup and closes its open session. It prevents future restoration through that dictionary; it does not guarantee forensic erasure or delete external backup copies.

Saved files are under `%LOCALAPPDATA%\PhantomSwitch\Sessions`. Their names use session IDs; session names and mappings are encrypted. Reopening normally requires the same Windows user profile. There is no password-based recovery or cross-account export in this MVP. If secure storage is unavailable, saving is disabled and temporary sessions remain usable.

## Privacy and limits

Normal application code makes no network requests and includes no analytics, remote logging, remote assets, advertising, cloud sync, or automatic update service. Pasted material is inert text. The app does not monitor the clipboard. Copy and paste occur only on explicit actions.

Temporary sessions are not intentionally written to files, logs, recovery storage, or browser storage by the app. Copied data becomes available to Windows and the receiving application. This app cannot prevent operating-system paging or diagnostic behavior, clipboard history, malware, or external backups. Closing releases references; it does not promise immediate cryptographic erasure of managed memory.

Name detection is a limited heuristic, not a comprehensive language model. It recognizes some title/name labels and organization suffixes. It can miss names, addresses, phone formats and identifiers, and it can suggest incorrect spans. Manual tagging supports all categories independently. Editors accept up to 100,000 characters each. Use a smaller selection if a very large dictionary makes live previews slow.

## Keyboard and accessibility

`Ctrl+N` new, `Ctrl+S` save, `Ctrl+O` reopen, `Ctrl+Tab` change view. `Tab` and `Shift+Tab` move through controls; `Alt` reveals access keys. Lists support arrow keys and buttons support Space. Original and response editors support ordinary selection, cut, copy, and paste. Preview copy commands are guarded too; copying selected protected preview text conservatively locks the relevant dictionary mappings.

The app includes accessible editor/control names, native focus cues, readable colors, live status labels, and resizable panes. At smaller sizes, the review panel scrolls. Screen-reader and high-DPI verification limits are described in `VERIFICATION.md`.

## Build from source

Install the [.NET 9 SDK for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/9.0), then run from this source folder in PowerShell:

```powershell
.\Build.ps1
.\dist\win-x64\PhantomSwitch.exe
```

The build downloads Microsoft runtime packages from NuGet as development dependencies. No third-party application packages are used. To build the smaller version that requires an installed .NET 9 Windows Desktop Runtime:

```powershell
.\Build.ps1 -FrameworkDependent
.\dist\framework-dependent\PhantomSwitch.exe
```

Scripts isolate development caches under `.build` and restore process environment settings afterward. If local PowerShell policy prevents script execution, review the scripts and use an execution method permitted by your organization's policy; no policy change is required by the application.

## Reproduce verification

```powershell
.\Test.ps1
.\Test.ps1 -Clipboard
```

The second command additionally checks the real Windows clipboard and leaves the synthetic phrase `Phantom Switch synthetic clipboard verification` there. Tests use synthetic data, temporary test directories, real Windows DPAPI, instantiated WPF controls, and rendered window images. See `VERIFICATION.md` for observed results and limits; `IMPLEMENTATION.md` explains the design.

Source layout: `src/PhantomSwitch.Core` contains sessions, matching, detection and storage; `src/PhantomSwitch.App` contains the desktop interface and explicit clipboard interaction; `tests/PhantomSwitch.Tests` is a dependency-free executable test harness.
