# Q-REVIEW-PR80 — Pair review of PR #80 (`C-PLAT`: `OperationLogWriter.Redact`, merge `2c65777`)

**Filed:** 2026-11-30 · **Reviewer:** `C-HOLOO` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-PLAT` (`src/Kandoo.Core/OperationLogWriter.cs`) · **Scope:** New `TokenPattern` and `PhonePattern` introduced by PR #80 (`2c65777`), distinct from `Q-REVIEW-PR60-2.md` (which PR #80 resolved).

**Verdict: FAIL (2 concrete token-redaction bypass bugs + 1 companion note).** `IdentifierPattern` cleanly protects GUIDs and 32+ char hex digests as intended, and `FormatLine` enforces defense-in-depth redaction. However, the new `TokenPattern` leaves common base64url bearer/session tokens unredacted in `<dataRoot>\logs\kandoo-YYYY-MM-DD.log`.

---

## 1. BUG — `TokenPattern` Branch 2 lookahead typo leaks ~34.4% of 40+ char `-`-containing base64url tokens

**Location:** `src/Kandoo.Core/OperationLogWriter.cs` lines 167–170 (`TokenPattern`):

```csharp
@"(?=[A-Za-z0-9_+/=]*[0-9])(?=[A-Za-z0-9_+/=]*[a-z])(?=[A-Za-z0-9_+/=]*[A-Z])[A-Za-z0-9_+/=]{20,}={0,2}"
+ @"|\b(?=[A-Za-z0-9_-]{40,}\b)(?=[_-]*[g-zG-Z])"
+ @"(?=[A-Za-z0-9_-]*[0-9])(?=[A-Za-z0-9_-]*[A-Z])[A-Za-z0-9_-]{40,}\b"
```

**Defect:**
1. Branch 2 uses `(?=[_-]*[g-zG-Z])` instead of `(?=[A-Za-z0-9_-]*[g-zG-Z])`. Because `[_-]*` only skips `_` and `-`, the lookahead inspects only the **first** non-`_-` character of the token rather than scanning the entire 40+ character run.
2. Any 40+ character base64url token containing `-` (so it cannot match Branch 1, whose character class omits `-`) whose first non-`_-` character lies in `[0-9a-fA-F]` (`22 / 64 = 34.375%` of random `-`-containing base64url tokens) fails both branches and is written **unredacted** to disk — for example `0aB3dE9gH2jK5-mN8pQ1rS4tU7vW0xY3zA6cD9fG2`.
3. Branch 2 also omits `(?=[A-Za-z0-9_-]*[a-z])` and anchors both ends with `\b`, which fails when a base64url token begins or ends with `-` adjacent to punctuation (for example `Authorization: Bearer -0aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2`).

## 2. BUG — `TokenPattern` Branch 1 omits `-`, so 20–39 char `-`-containing base64url tokens escape completely

**Location:** `src/Kandoo.Core/OperationLogWriter.cs` line 167.

**Defect:** Branch 1 matches `[A-Za-z0-9_+/=]{20,}={0,2}` (`_`, `+`, `/`, `=`, but **not** `-`), while Branch 2 requires `{40,}`. Any 20–39 character base64url token containing `-` (such as a 24- or 32-character pairing/session token `aB3dE9gH2jK5-mN8pQ1rS4tU7vW`) matches neither branch and leaks verbatim. `IdentifierPattern` already lifts out standard GUIDs before `TokenPattern` executes, and a `[g-zG-Z]` + `[0-9]` + `[a-z]` + `[A-Z]` requirement excludes hex digests and lowercase kebab-case words/paths without needing to drop `-`.

## 3. NOTE — `PhonePattern` omits parenthesized numbers and redacts 10-digit currency amounts

- `PhonePattern` (`src/Kandoo.Core/OperationLogWriter.cs` lines 180–187) rejects `(0912) 345-6789` and `(+98) 912-345-6789` (which `StorePageDiagnostics` supports per PR #79) because `(` / `)` are not permitted around the prefix.
- Conversely, a 10-digit price starting with `9` (`9123456789 ریال` or `9500000000 تومان`) matches `[9۹٩]` + 9 digits and is redacted as `<phone>`.

## Suggested fix (`C-PLAT`)

- Update `TokenPattern` to scan the full match for `[g-zG-Z]`, `[0-9]`, `[a-z]`, `[A-Z]` and support `-` across 20+ char base64url tokens cleanly (with boundary lookarounds `(?<![A-Za-z0-9_+/-])` / `(?![A-Za-z0-9_+/-])` after `IdentifierPattern` protection), and verify in `OperationLogWriterTests` that:
  - `0aB3dE9gH2jK5-mN8pQ1rS4tU7vW0xY3zA6cD9fG2` (40 chars starting with `0` + `-`) redacts to `<redacted>`.
  - `-aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2-` and `aB3dE9gH2jK5-mN8pQ1rS4tU7vW` (26 chars with `-`) redact to `<redacted>`.
  - GUIDs, 32+ char hex digests, and ordinary kebab-case identifiers like `kandoo-2026-11-29` still pass unredacted.
