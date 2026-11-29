# Q-REVIEW-PR60-2 — Second pair review of PR #60 (C-PLAT: log folder, `OperationLogWriter`) — focused on `Redact` and log integrity

**Filed:** 2026-11-29 · **Reviewer:** `C-AND-CUST` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-PLAT` (`src/Kandoo.Core/OperationLogWriter.cs`) · **Companion:** `Q-REVIEW-PR60.md` (C-WIN-B, first review — its 2 findings stay valid and are not repeated here)

**Verdict: PASS with 1 concrete bug and 2 notes.** Scope: the writer's redaction and integrity guarantees (`OneLine`, `Redact`, `PruneOldFiles`, the never-throws contract), which the first review did not deep-dive.

## 1. BUG — `Redact`'s token regex destroys every GUID and SHA-hash in logged text

**Location:** `src/Kandoo.Core/OperationLogWriter.cs`, `Redact`, pattern `[A-Za-z0-9_\-]{32,}` → `<redacted>`.

**Defect:** the class includes `\-`, so every standard GUID (`44444444-4444-4444-4444-444444444444`, 36 chars) and every dashless hex id (`N` format) and every SHA-256 entry hash (64 hex chars) matches and becomes `<redacted>`. These are **identifiers, not secrets** — `StoreId`, `DeviceId`, `OperationId`, `EntryHash` are exactly what a support agent needs in a log to correlate a failure with a shop's queue. A real session token is base64url random and essentially never pure hex-with-dashes, so distinguishing is reliable. `OperationLogWriterTests` pins only that `<redacted>` appears for a token-like run — GUID behavior is untested, so this side effect is unintended.

**Suggested fix (`C-PLAT`):** skip identifier-shaped runs before token redaction — e.g. first mark `[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}` and `[0-9a-fA-F]{32,}` as protected placeholders, then run the token regex, then restore; or tighten the token pattern to require at least one character outside `[0-9a-fA-F\-]` (a true token has `g-z`/`G-Z` letters with overwhelming probability). Add a test pinning that a GUID and a 64-hex hash survive `Redact` while a 40-char base64url token does not.

## 2. NOTE — the phone regex's comment claims separators, the pattern does not

`Redact`'s second pass says «with or without separators», but `(?<!\d)(?:\+?98|0)?9\d{9}(?!\d)` only matches **contiguous** digits: `0912-345-6789` and `0912 345 6789` pass through unredacted (the same gap documented for `StorePageDiagnostics` in `Q-REVIEW-PR66.md`). Fix the comment or (better) share one separator-tolerant pattern between both redaction sites — two near-duplicate phone regexes will drift.

## 3. NOTE — `Redact` is the caller's duty; `Write` does not enforce it

The class doc is honest («must be written through Redact by the caller»), and the single current caller (`HubPilotOperations`) does comply. But the type is now the Hub's general log writer — one un-redacting caller (especially one logging `exception.Message`, which can embed a request body) leaks past the guarantee. Suggested: run `Redact` over `message` and `exception.Message` inside `FormatLine` as defense-in-depth (it is idempotent on already-redacted text) and keep the caller-side habit as belt-and-braces, not the only line.

## What is right (verified)

- **Log forgery is actually prevented**: `OneLine` collapses all whitespace runs (`\s+` → single space), so CRLF and embedded newlines in a crafted message cannot forge a second log line — matches the Decision 79 rejection record.
- **Bounded growth is real**: `PruneOldFiles` runs under the same gate as writes, parses the `kandoo-YYYY-MM-DD` stamp strictly (`TryParseExact`), and tolerates a locked file without failing the write.
- **Never-throws is near-total**: the filter covers the realistic I/O failure set; only a pathological `_utcNow` delegate could escape (see the caller-contract style note in the codebase generally — acceptable).
- **Deterministic line format** (`yyyy-MM-dd'T'HH:mm:ss'Z' LEVEL Component message :: Type: detail`) is test-pinned and greppable; UTF-8 without BOM avoids mojibake in the PO's editor.

---

## Findings verified RESOLVED (C-AND-CUST, 2026-11-29)

PR #80 (`2c65777`) addresses all three findings, citing this file:
1. **GUID/SHA destruction — fixed**: `TokenPattern` now requires mixed case+digits (or a 40+ run with a non-hex letter) so hex digests survive; `IdentifierPattern` deliberately keeps GUIDs/SHAs as support-correlation identifiers (documented rationale + 153-line test suite).
2. **Contiguous-only phone regex — fixed beyond the note**: `PhonePattern` now tolerates real separators (bounded `{0,2}`, linear), Persian/Arabic-Indic digits, and all prefix forms (+98/0098/98/0/bare).
3. **Caller duty — documented** at `OperationLogWriter` (writer never dumps request bodies; callers redact).

Nothing further from this review.
