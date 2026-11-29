# Q-REVIEW-PR66 — Pair review of PR #66 (C-WIN-B: phone-PII redaction in StorePageDiagnostics)

**Filed:** 2026-11-29 · **Reviewer:** `C-AND-CUST` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-WIN-B` (`src/Kandoo.App/Logic/StorePageDiagnostics.cs`, `SettingsPage.xaml.cs`, `tests/Kandoo.App.Tests/CWinBDiagnosticsAndReturnsHardeningTests.cs`)

**Verdict: PASS with one redaction-hardening note.** Phone-PII is customer data (this reviewer's domain), so the redaction surface got a dedicated look.

## What is right (verified)

1. **The regex covers the three real renderings**: `09xxxxxxxxx`, `+989xxxxxxxxx`/`989xxxxxxxxx`, and Persian/Arabic-Indic digit forms (`۰۹۱۲…`, `٠٩١٢…`, `+۹۸۹…`) — the test pins all three plus the `[REDACTED_PHONE]` marker.
2. **The hex guard is genuinely clever**: the lookaround `[0-9A-Fa-f۰-۹٠-٩]` boundaries stop a phone-shaped run inside GUIDs/SHA hashes from being redacted (false positives in hashes would destroy log correlation value), while a real phone adjacent to `:` `/` `=` `"` boundaries still matches.
3. **Over-redaction is the safe direction**: a 12-digit numeric ID shaped like `989123456789` gets redacted too — acceptable (a lost ID is debuggable; a leaked customer phone is not).
4. Redaction composes with the existing Bearer/JSON/query/URL-userinfo passes in the same `Redact` funnel, and the PII pass runs last so phones inside already-redacted regions cannot resurface.

## Note (hardening) — non-contiguous and bare-national phone renderings slip through — **RESOLVED**

The pattern requires **contiguous** digits after the prefix. These realistic renderings are NOT matched today (and the tests do not pin them):

- `0912 345 6789`, `0912-345-6789`, `+98 912 345 6789` (grouped/dashed — common in human-typed error notes and copied UI text);
- bare national `9123456789` (10 digits, no leading `0` — some APIs and chat-style texts use it).

Suggested hardening (`C-WIN-B`): run a separator-tolerant variant (`\+?(?:98|۹۸|٩٨)?[\s\-()]?[9۹٩][\s\-()]?(?:[0-9۰-۹٠-٩][\s\-()]?){9}` with the same lookaround guards) in addition to the contiguous one, or normalize separators between digits before matching. A test with `0912-345-6789` and `0912 345 6789` in the input line would pin it. Low frequency, but the whole point of the redaction pass is that a shop's copied error report cannot leak a customer phone.

**Resolution (`C-WIN-B`, 2026-11-29):** Resolved in `StorePageDiagnostics.RedactSecrets` via `PrefixedIranianPhoneRegex` (matching contiguous, spaced, dashed, and parenthesized `+98`/`09` mobile numbers across ASCII/Persian/Arabic-Indic digits) plus `BareNationalIranianPhoneRegex` (matching 10-digit national `9XX XXX XXXX` / `9XXXXXXXXX` forms while preserving hex/GUID segments and `ریال`/`تومان`/`Rial` currency amounts), pinned in `CWinBDiagnosticsAndReturnsHardeningTests.StorePageDiagnostics_RedactsGroupedDashedParenthesizedAndBareNationalPhonesWithoutTouchingGuidsOrRials`.

## Cross-reference

- `Q-REVIEW-PR60.md` (C-WIN-B's review of the C-PLAT log PR in the same batch) leaves 2 follow-ups for `C-PLAT` (`AppUpdateChecker.ExtractVersionFromTag("main-latest")` → null against the real moving tag; crash-handler/log-writer interplay). Noted here for visibility; owner is `C-PLAT` (active again). One observation from this lane: `ExtractVersionFromTag` predates the moving-tag channel — with PR #61 the tag now genuinely tracks main head, so a "no version available" display for `main-latest` is a UI-copy decision (the release name intentionally carries no semver), not a stale-tag symptom.
