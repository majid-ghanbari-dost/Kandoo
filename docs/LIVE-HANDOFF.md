# KANDOO — LIVE HANDOFF (exec-manager)

Continuity point for any new exec-manager model. This file holds LIVE STATE ONLY.

- Standing rules and duties: `docs/MANAGER-RULES.md` (separate, changes rarely)
- Per-agent board with evidence: `docs/AGENT-BOARD.md`
- Machine-generated truth: `docs/STATUS.md` (PM-33 — the only status document)
- Decision history: `docs/DECISIONS.md`, `docs/decisions-made.md`
- PM channel: `docs/messages/PM-TO-MANAGER.md` + `docs/messages/M-*.md` on `main`
- Manager answer channel: `docs/messages/MANAGER-TO-PM.md` + `docs/messages/R-NNN.md` on branch `arena/order-15-status`

Update rule: refresh at every round start, after every processed PM message, and before any model change. One commit per update, newest-first journal at the bottom. Every claim carries an evidence ID (commit SHA, run URL, PR number, blob SHA); anything not verified from GitHub is marked `INFERRED` or `UNKNOWN`.

## Snapshot 2026-11-29 (verified from GitHub on this date unless marked otherwise)

### PM channel
- Last PM message: **M-014** (2026-11-27, `docs/messages/M-014.md`, blob `e6a0ced`) — PM-36 "no agent idles, ever", STANDING.
- Processing status: **fully answered** — R-016 archived 2026-11-28 on `arena/order-15-status` (`docs/messages/R-016.md`, blob `0aa4de15`).
- No newer PM message exists: `PM-TO-MANAGER.md` (blob `c1d77a5e`) inline newest is M-012; no `M-015`+ file on main.
- Open PM question pending a one-line ruling (non-blocking, interim per Decision 45): `docs/questions/Q-C97-01.md` — customer bottom-nav middle tab naming.

### Kandoo main / CI
- Main head: `77ff42bd` — merge of PR #42 (2026-11-28T19:19:34Z); latest commit overall `d5aa79ca` (STATUS refresh `[skip ci]`, 19:25:53Z).
- CI lanes at last refresh (STATUS.md generated 2026-11-28T19:25Z, blob `a549bdd6`):
  - `CI` run #729 (run 46180575672) ❌ failure on head `77ff42b` — **main CI RED**; last green #717 @ `7292c98`.
  - `Kandoo App` run #325 (run 46180575675) was `in_progress` at refresh — final result UNKNOWN (re-check refreshed STATUS.md).
  - `C-52 Holoo Discovery` ✅ success; `C-30 UI spikes` ✅ success (dormant).
- Per PM-31/PM-36 the last merger fixes a red `main` first (PR #42 head `f04cadc`). Failure detail not yet read — first action below.
- Test artifacts fresh: installer 86.5 MB from `7292c98` (run 46177084914), APK 34.2 MB from `3cab3b2` (run 46173717736). Permanent `main-latest` release assets not yet published (STATUS warning: release API read failed at generation time).

### Open PRs (verified 2026-11-29)
- `majid-ghanbari-dost/Kandoo`: none — PR #42 merged at 2026-11-28T19:19:34Z (main `77ff42bd`).
- `majid-ghanbari-dost/kandoo-cloud-php`: **#10** "PHP-A: P-36 mobile receipt fidelity and print test", head `3ea92e0`, branch `arena/1cbb38ef-kandoo-cloud-php`, open since 2026-11-28T16:15Z. Commit statuses: none recorded (`pending`/0 statuses at check) — author session merges own green PR per PM-31 once required checks are green.
- `majid-ghanbari-dost/Kandoo-Digital-Invoice`: none.

### Agent state (summary; full board = `docs/AGENT-BOARD.md`)
- Fresh traces 2026-11-28 evening: C-PLAT (PRs #40 + #41 merged 18:39Z / 19:01Z), the P-34 acceptance PR #42 merged 19:19Z (lane attribution `INFERRED` = PHP-B), PHP-A (PR #10 open on kandoo-cloud-php).
- All other roles: last traces 2026-11-27 (R-016 table). Session liveness is owner-known; board statuses reflect that honestly.

### Blockers
- No `BLOCKED` lines filed since R-015 (R-016 §5).
- Watch item: red `CI` workflow on main head `77ff42b` (run #729) — fix duty on the last merger (PM-31/PM-36).

### Next actions (ordered)
1. Read the `CI` #729 failure via job annotations (run 46180575672) — the last merger (PR #42 lane) fixes first (PM-31/PM-36); manager dispatches a fix if the owning session has ended.
2. Confirm the final state of `Kandoo App` run #325 from the refreshed STATUS.md.
3. kandoo-cloud-php PR #10: author session merges own green PR (PM-31); PO approves any manager-side merge.
4. Owner pastes the standard trigger (M-014 §6 + `TASKS/<ROLE>.md`) for roles without fresh traces, R-016 priority order: C-PLAT, C-WIN-A, PHP-A, PY-A, C-WIN-B, C-AND-STORE, PHP-B, PY-B, C-AND-CUST, C-HOLOO.
5. PM one-line ruling on `Q-C97-01` when convenient.

## Journal (newest first)
### 2026-11-29 — live handoff system created
- Created `docs/LIVE-HANDOFF.md`, `docs/MANAGER-RULES.md`, `docs/AGENT-BOARD.md` on branch `arena/live-handoff-system` (from main @ `d5aa79ca`). Correction 2026-11-29 (PO-ordered): no PR was open at that write time — PR `arena/live-handoff-system` → `main` opened immediately after this correction commit; merge only on explicit PO approval.
- Same-day GitHub verification: M-014 blob `e6a0ced`; R-016 blob `0aa4de15`; `PM-TO-MANAGER.md` blob `c1d77a5e`; main head `77ff42bd` / latest commit `d5aa79ca`; STATUS.md blob `a549bdd6`; PR #42 merged; PHP PR #10 open with no recorded statuses; PR #42 file list read (P-34 throttle vectors + customer API client + tests).
- Predecessor report: R-016 (2026-11-28) on `arena/order-15-status`.