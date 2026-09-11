# Phantom Switch

### Share the text. Choose which details stay local.

Phantom Switch is a **Windows desktop app** for replacing selected sensitive details before you share text with an AI assistant or another service. When you receive a response, use the **same local session** to restore the original details.

You choose what to replace. The app supplies consistent placeholders and a local dictionary to reverse them. No account, API key, internet connection, or local AI model is required to use the app.

**[Download for Windows x64](https://github.com/adamm06-coder/phantom-switch/releases/latest/download/PhantomSwitch-Windows-x64.zip)** · **[Illustrated walkthrough](https://adamm06-coder.github.io/phantom-switch/)** · **[User guide](USER_GUIDE.md)**

> Review replacements before copying. Details that remain may still identify someone. Phantom Switch replaces selected text; it does not guarantee anonymity or verify an AI response's accuracy.

## See the idea in one example

You want help drafting a project update, but want to replace the recipient's name, company, and email first. You need the budget to stay useful to the writer.

| Original detail | Your decision | What is shared |
| --- | --- | --- |
| Sarah Chen | Approve as a person | The same person placeholder at every matching occurrence |
| Northstar Manufacturing | Approve as an organization | A separate organization placeholder |
| sarah@example.com | Approve as an email | A separate email placeholder |
| $25,000 | Leave unchanged | $25,000 |

![Working Protect view: approved person, company and email become distinct placeholders; the budget remains unchanged.](docs/images/03-copy-protected-text.png)

*Actual app image with fictional data. Full session IDs make real placeholders longer than this shortened illustration:*

```text
Original:  Contact Sarah Chen. The budget is $25,000.
Protected: Contact [[PS_…_PERSON_001]]. The budget is $25,000.
Restored:  Contact Sarah Chen. The budget is $25,000.
```

## Three steps from prompt to response

### 1. Choose the details

Paste your prompt into **Protect**. Select a name, address, identifier, number, date, or any custom phrase. Choose **Protect selection**, select a category, and **Add as new entity**. You can also type an exact value directly.

![Select Sarah Chen in the original text and add the selected value as a person.](docs/images/01-select-a-detail.png)

**Scan for suggestions** can help you find emails, common phone formats, labeled identifiers, and some names or organizations. Select a suggestion to highlight it, then approve or reject it. Nothing becomes a replacement just because it was detected.

![Locally detected company and email suggestions await explicit review.](docs/images/02-review-suggestions.png)

Names and addresses can be missed. Manual tagging is always available. Similar names are never automatically merged. To group `Sarah Chen` and `S. Chen`, explicitly add the second spelling as an **alias** of the first entity. All aliases restore to one canonical value.

### 2. Review and copy protected text

Check the approved list and protected preview, then choose **Copy protected text**. Paste it into the service you want to use. Phantom Switch does not submit it for you.

Repeated values use consistent placeholders. Matching is case-sensitive; `Ann` does not match inside `Annual` by default. **Exact substring** is an intentional option for partial identifiers and custom strings.

**Numbers stay unchanged unless approved.** Replacing a budget, date, measurement, or other value can affect calculations and reasoning. Choose based on what the receiving service needs to know.

### 3. Restore the response using the same session

Return to Phantom Switch, select the session used for the prompt, open **Restore**, and paste the response. Select **Preview restoration**, review the result, then **Copy restored text**.

![Restore shows the external response with exact placeholders above and the restored names and contact details below.](docs/images/04-restore-the-response.png)

If a service changes a placeholder or introduces an unknown one, the app leaves it visible and warns you. It never guesses which person or value was intended.

<details>
<summary>See how a changed placeholder is handled</summary>

![A changed placeholder remains visible in the restored result, with a warning and a count.](docs/images/05-review-changed-tokens.png)

The recognizable token is counted as suspicious. Check the response and active session manually. Restoring a name does not prove that the response attributed facts to the correct person.

</details>

## Where it can help

| Use case | Details you might choose to replace | Context you might choose to keep |
| --- | --- | --- |
| Draft a project email | Names, company names, contact details | The question, agreed scope, non-sensitive budget |
| Rewrite a support request | Customer name, account reference, address | Error message, troubleshooting steps, product model |
| Summarize research notes | Participant names, organizations, selected locations | Themes, observations, timestamps when needed |
| Improve an internal memo | People, internal project names, selected identifiers | Structure, tone and approved background |

These are suggestions for review, not a determination that a document is safe to share. Your organization's rules and the context of the text still matter.

### Try this fictional prompt

```text
Draft an update to Sarah Chen at Northstar Manufacturing.
The project budget is $25,000.
Contact Sarah Chen at sarah@example.com.
```

Approve the person, company, and email. Leave the budget unchanged. For a simple exercise, paste the protected text itself into **Restore → External response** and select **Preview restoration**. You can try the round trip without sending anything to an external service.

## Start on Windows

1. [Download the latest Windows ZIP](https://github.com/adamm06-coder/phantom-switch/releases/latest/download/PhantomSwitch-Windows-x64.zip).
2. Right-click it and choose **Extract All**.
3. Open **PhantomSwitch.exe** in the extracted folder. Keep the accompanying files together.

The x64 download includes the .NET runtime. No installer or administrator access is required by the app. This first public MVP is **unsigned**; Windows may show an unfamiliar-publisher warning. Only run a download you trust; SHA-256 checksums accompany the release.

## What stays local?

- **Processing:** replacements and detection run on your Windows computer. The desktop app has no network calls, analytics, cloud sync, or automatic update service.
- **Temporary sessions:** new dictionaries and text buffers stay in app memory. The app does not intentionally save them. Closing warns before discarding unsaved work.
- **Saved sessions:** Save explicitly encrypts the dictionary and its name using Windows account protection. Prompt and response buffers are not saved. Registered sensitive values are part of the dictionary.
- **Clipboard:** copied text is available to Windows and the receiving application. The app does not watch the clipboard in the background.

This does not protect against malware, operating-system paging or diagnostics, clipboard history, or external backups. Deleting a dictionary is not forensic secure erasure.

### Common questions

**Does it find every private detail?** No. Format detection and limited name heuristics can miss details or suggest the wrong span. Review suggestions and add anything it misses manually.

**Can I reuse a session?** Yes. New prompts reuse its mappings. Save it explicitly if you want to close and reopen it later, normally under the same Windows user profile.

**Can I change what an issued placeholder means?** No. Copying or saving locks the canonical restoration value. Pausing stops future protection while keeping old tokens restorable. Use a new entity or session for different meaning.

**Can I protect Word/PDF files or send directly to an AI?** This MVP accepts plain text only. It has no document import or direct AI integration.

## For developers and reviewers

Phantom Switch's source code and documentation are available under the [MIT License](LICENSE), copyright 2026 adamm06-coder. You may use, modify, share, and sell copies, including as part of commercial software, provided you preserve the required copyright and license notices. The software is provided without warranty; see the license for its full terms. Bundled Microsoft runtime components retain their own licenses and notices in the Windows download's `licenses` folder.

C# / WPF, .NET 9, Windows DPAPI. Modular engine, detector, storage and interface. No third-party application packages.

```powershell
.\Build.ps1
.\Test.ps1
.\Test.ps1 -Clipboard
```

The clipboard test intentionally writes a fictional phrase. Build downloads are development dependencies, separate from runtime behavior. See [setup details](USER_GUIDE.md#build-from-source), [implementation notes](IMPLEMENTATION.md), and the [verification report](VERIFICATION.md) for tested behavior and limits.

Use only fictional or sanitized examples in [GitHub issues](https://github.com/adamm06-coder/phantom-switch/issues). **Never upload real prompts containing private data or saved session dictionaries.**
