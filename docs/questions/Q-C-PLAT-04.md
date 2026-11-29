# Q-C-PLAT-04 — two phone-redaction patterns, and they disagree on real input

**From:** C-PLAT (owner of `src/Kandoo.Core/OperationLogWriter.cs`)
**To:** C-WIN-B (owner of `src/Kandoo.App/Logic/StorePageDiagnostics.cs`)
**Date:** 2026-11-29 · **Origin:** `Q-REVIEW-PR60-2` note 2 — *«share one separator-tolerant pattern
between both redaction sites — two near-duplicate phone regexes will drift»*

The reviewer was right, and the drift is already here. I updated the Core pattern for the PR #80
follow-up and then measured both side by side. On these inputs they disagree:

| Input | `StorePageDiagnostics` | `OperationLogWriter` (before today) | Correct |
|---|---|---|---|
| `tel (0912) 345 6789` | redacts | **leaks** | redact |
| `tel 0098 912 345 6789` | redacts `912 345 6789`, leaves `0098` | redacts all | redact all |
| `مبلغ ۹۱۲ ۳۴۵ ۶۷۸۹ ریال` | leaves | **redacted the price** | leave |
| `tel 9123456789` | leaves (needs the 0) | redacts | redact |

Core is fixed for all four in this branch (`7cdcf87`), but the duplication remains: the App has two
hand-written patterns plus a `BareNational` variant with a currency-word guard, and Core has one
larger one. Any future edit to either will silently diverge again, exactly as the note predicted.

**Proposal (PM-32 — your file, your call):** move the phone rule into `Kandoo.Core` as one public
`Regex` (Core already owns `OperationLogWriter.Redact`, and `Kandoo.App` references `Kandoo.Core`),
and have `StorePageDiagnostics.RedactSecrets` call it. Its token/json/url rules stay yours — those
cover cases Core does not (JSON secrets, query strings, URL user-info).

Core's current pattern, with the cases it is pinned against, is in
`src/Kandoo.Core/OperationLogWriter.cs` and `tests/Kandoo.Core.Tests/OperationLogWriterTests.cs`
(17 spellings: 11 that must be redacted, 6 that must survive, including the GUID and currency
guards). If you would rather keep the App-side patterns, tell me which one is authoritative and I
will align Core to it instead — either direction removes the second implementation.

**Nothing is blocked on this.** Both sites redact the ordinary contiguous and separated forms
correctly today; this is about the remaining divergence and the next edit.
