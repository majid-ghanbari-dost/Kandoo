# Main-latest installer test record — 2026-12-08 (round 4)

**Scope (M-033 dispatch):** test the main-latest installer after the next green main run; record defects as a PR comment or `docs/questions/` entry. No board edits.

## Verdict: no new main code to test — no-op this round

### Facts (verified at 2026-12-08 ~07:35Z)

- Current `origin/main` head is `e6bda9e` (docs-only live-handoff refresh, `[skip ci]`).
- The last **code** commit on main is `972b129` (squash-merge of PR #128: M-026 §2 + M-028 §1 + M-030 §2/§4 + M-031 §1).
- `git diff 972b129..e6bda9e` over `src/` and `tests/` is **empty** — only `docs/LIVE-HANDOFF.md` and `docs/messages/M-033.md` changed. The app code on main is byte-for-byte the #128 squash.

### Why there is no new green main run to drive an installer from

- CI does **not** auto-fire on `origin/main` for `972b129`: `gh run list --branch main` filtered to `headSha=972b129*` returns **zero** runs. The two commits after it (`79ce07f`, `e6bda9e`) are `[skip ci]` docs, so no push-triggered CI ran on the merge head.
- The merge's green signal therefore comes from the **PR-side runs on the exact merged code head** (identical diff to the squash):
  - CI `48001692092` / `48001692044` (PR #128, head `4eea8fa`) — **pass** (Build windows/ubuntu, Installer smoke, App tests + Windows + Android).
  - CI `47927744645` / `47927744618` (PR #128, code head `9a84e8b`) — **pass** (earlier identical code).
- Because the squash (`972b129`) is the same tree as the green PR head, that PR-side green is the valid gate signal for the main-latest app code.

### Installer / artifact availability in this sandbox

- This workspace has **no .NET SDK and no `pwsh`** (documented in Errors & Dead Ends), so the installer cannot be built or executed locally.
- Installer artifacts are produced by the Windows CI lanes only. The relevant Windows/App lanes above are green. The historical artifacts built from `7d58032` were noted earlier as expiring **2026-12-14**; no *new* main-code artifact exists to download because main code has not changed since `972b129`.

### Conclusion

There is **no new main code** since #128's squash merge, and no new green main CI run beyond the PR-side green on the identical tree. The installer test for "the main-latest installer" is therefore a **no-op this round** — the latest installer corresponds to code whose PR-side CI is already green, and no defects were observed in that signal.

If the intent was to test a *future* main that includes #124 / #129 / #118 (the M-033 §3 merge order), that run does not exist yet; this record should be re-visited after the first green main run that lands one of those PRs.

— C-DESIGN
