# KANDOO — LIVE HANDOFF (exec-manager)

Continuity point for any new exec-manager model. This file holds LIVE STATE ONLY.

- Standing rules and duties: `docs/MANAGER-RULES.md` (separate, changes rarely)
- Per-agent board with evidence: `docs/AGENT-BOARD.md`
- Machine-generated truth: `docs/STATUS.md` (PM-33 — the only status document)
- Decision history: `docs/DECISIONS.md`, `docs/decisions-made.md`
- PM channel: `docs/messages/PM-TO-MANAGER.md` + `docs/messages/M-*.md` on `main`
- Manager answer channel: `docs/messages/MANAGER-TO-PM.md` + `docs/messages/R-NNN.md` on branch `arena/order-15-status`

Update rule: refresh at every round start, after every processed PM message, and before any model change. One commit per update, newest-first journal at the bottom. Every claim carries an evidence ID (commit SHA, run URL, PR number, blob SHA); anything not verified from GitHub is marked `INFERRED` or `UNKNOWN`.

## Snapshot 2026-11-29 (verified from GitHub ~11:33Z unless marked otherwise)

### PM channel
- Last PM message: **M-014** (2026-11-27, `docs/messages/M-014.md`, blob `e6a0ced`) — PM-36 "no agent idles, ever", STANDING. No newer PM message: `docs/messages/` on main still ends at M-014 (dir listing re-verified 2026-11-29); `PM-TO-MANAGER.md` blob `c1d77a5e` unchanged.
- Processing status: **fully answered** — R-016 archived 2026-11-28; **R-017 filed 2026-11-29** on `arena/order-15-status` (blob `6f718ae2`): M-012/Q1 billing already resolved by PM-28 on 2026-11-26 (repo public, CI free; PHP main CI green run 46235634667); standing owner instruction = **no payment, no spending-limit change needed for CI**; C-WIN-A session remedy (fresh session, standard trigger only; owner-side topics are NOT pasted into agent sessions); PM-owned annotation of `PM-TO-MANAGER.md` requested.
- Open PM question pending a one-line ruling (non-blocking, interim per Decision 45): `docs/questions/Q-C97-01.md` — customer bottom-nav middle tab naming.

### Kandoo main / CI — ALL GREEN
- Main head: `121ba52f` (STATUS refresh `[skip ci]`, 2026-11-29T11:14:35Z), then LIVE-HANDOFF refresh `0ced73fc` (11:29:17Z); latest substantive merge `a9c8604` (PR #74, 11:06:07Z); last CI-green head `5d9bb2c` (PR #65 merge).
- STATUS.md generated 2026-11-29T11:14Z (blob `402286fa`): `CI` #872 (run 46255372389) ✅ success on `5d9bb2c`; `Kandoo App` #447 (run 46255372410) ✅ success on `5d9bb2c`; C-52 Holoo ✅; C-30 UI spikes ✅ (dormant). Yesterday's red `CI` #729 @ `77ff42b` cleared — root cause fixed by PR #65 (unconditional cancel-in-progress made main's green signal a race).
- Residual (documented in Q-REVIEW-PR65, merged via PR #74): shared concurrency groups can still supersede a PENDING main run (merge may end with zero checks) — decision open: SHA-unique group for main only, or accept + document.
- Artifacts fresh: installer 86.5 MB + APK 34.6 MB from `5d9bb2c` (runs 46255372389 / 46255372410). **Permanent `main-latest` release published** (installer 87 MB uploaded 11:08Z, signed APK 37.5 MB 11:14Z).
- Recent task tags: `w11-H-07` @ `af82e09`, `w11-C-U7`, `w11-C-65`, `w11-C-63`, `w11-C-62`, `w11-C-61`, `w11-C-60`, `w11-C-59`.

### Open PRs (verified 2026-11-29 ~11:33Z)
- `majid-ghanbari-dost/Kandoo`: **#75** "test(any-agent): gate remaining phone boards (Products, Product-v2, Pair) + Q-C96-02 addendum 2", head `af06ffca`, branch `arena/aa93f729-kandoo`, opened 11:31:32Z (any-agent lane; author self-merges per PM-31 when green). **#54** "fix(android): harden offline product outbox replay" (C-AND-STORE lane), head `bdc50304`, opened 08:41Z — pair review PASS (PR #73 merged 10:56:43Z); author-reported CI PASS (runs 46244428389 + 46244428381); awaiting PM-31 self-merge.
- `majid-ghanbari-dost/kandoo-cloud-php`: **#21** (PHP-B — P-34 admin-path load measurement), head `140258e` — green + `mergeable_state=clean` (run 46235740602, verified in R-017); **#10** (PHP-A — P-36 mobile receipt fidelity + print test), head `3ea92e0`, updated 06:26Z. Both still open on GitHub while the owner reports the PHP sessions idle — their dispatch triggers include the PM-31 self-merge first.
- `majid-ghanbari-dost/Kandoo-Digital-Invoice`: **#24** (PY-A / ANY-AGENT — E-73 capture-folder symlink intake hardening), head `b4fd846c`, opened 08:52Z; all required checks PASS (runs 46246318572 / 46246318620 / 46246318585); targeted 21 passed, full Python suite 2,118 passed. E-70/E-74 stay blocked on owner input (`Q-PYB-03`, `Q-PYA-01`); token-scope publication limit (`Q-PYB-01`).

### Agent state (owner session info 2026-11-29 + GitHub traces; full board = `docs/AGENT-BOARD.md`)
- **Owner-confirmed session state (owner screenshot of all 10 lanes, 2026-11-29 ~15:00 Tehran): only three lanes hold unmerged work — C-AND-CUST, C-AND-STORE, PY-A. All other lanes' latest work items are merged and their sessions stand idle doing nothing.**
- Unmerged lanes: C-AND-STORE (Kandoo PR #54 open, pair-review PASS), PY-A (Digital-Invoice PR #24 open, green), C-AND-CUST (owner: session work not yet merged; no open PR on GitHub at 11:33Z — publication still pending in-session).
- Merged-then-idle lanes (pending owner trigger, standard M-014 §6 dispatch): C-PLAT (merged #63 + #65 today; next item = OperationLogWriter Redact bug, Q-REVIEW-PR60-2), C-WIN-A (PR #46 merged; fresh session per R-017 remedy, pure standard trigger only), C-WIN-B (merged #64 + #66 today), C-HOLOO (merged #56 today), PY-B (no trace since 2026-11-27), PHP-A (PR #10 still open on GitHub — self-merge first), PHP-B (PR #21 still open, green — self-merge first).
- Any-agent lanes: `arena/cf4a7716-kandoo` merged PRs #67–#74 today (10:21–11:07Z); NEW lane `arena/aa93f729-kandoo` opened PR #75 at 11:31:32Z (after the previous handoff commit).
- Session liveness is owner-known; statuses combine GitHub traces + owner session info as recorded.

### Blockers / open questions
- `Q-C97-01` — PM one-line ruling pending (non-blocking, interim per Decision 45).
- `Q-C96-01` — screenshot half of UI-fidelity gates blocked; textual half landed via PR #70, more gates in PR #75.
- `Q-C98-03` — invoice-list Hub API undecided (PR #54 does not invent invoice data).
- PY lane: E-74 0/14 + E-70 owner-input blockers (`Q-PYB-03`, `Q-PYA-01`); token-scope publication limit (`Q-PYB-01`).
- C-PLAT follow-up: OperationLogWriter Redact regex bug (Q-REVIEW-PR60-2, recorded via PR #69) — first C-PLAT item after restart.
- CI residual race: shared concurrency groups vs PENDING main runs (Q-REVIEW-PR65) — decide SHA-unique group or accept + document.

### Next actions (ordered)
1. Owner pastes dispatch triggers (issued in owner chat 2026-11-29, ~11:35Z): **merge-first ×3** — C-AND-CUST (publish + PM-31 self-merge), C-AND-STORE (PM-31 self-merge of #54 + review notes), PY-A (PM-31 self-merge of #24); **standard ×7** — C-PLAT (+ Q-REVIEW-PR60-2 bug first), C-WIN-A (fresh session, pure standard trigger only per R-017), C-WIN-B, C-HOLOO, PY-B, PHP-A (self-merge #10 first), PHP-B (self-merge #21 first). No agent may idle (PM-36).
2. PR #75: any-agent author session self-merges per PM-31 when green.
3. After #54 merge: confirm Decision-78→83 renumber landed; next STATUS refresh shows green main.
4. PM one-line rulings at convenience: `Q-C97-01`, CI residual race (SHA-unique group or accept+document), `Q-C96-01`.

## Journal (newest first)
### 2026-11-29 ~11:35Z — owner session-state correction + dispatch round
- Owner correction (screenshot of the 10 session lanes): only C-AND-CUST, C-AND-STORE, PY-A hold unmerged work; all other lanes merged and idle. Re-verified GitHub ~11:33Z: Kandoo open PRs #54 + NEW #75 (head `af06ffca`, opened 11:31:32Z); kandoo-cloud-php #10 + #21; Kandoo-Digital-Invoice #24. Dispatch triggers for all 10 roles issued in owner chat (merge-first ×3, standard ×7). AGENT-BOARD.md refreshed in a serial second commit.
### 2026-11-29 ~11:15Z — full refresh (exec-manager, GitHub-plugin session)
- Re-verified from GitHub: main head `121ba52f` / substantive `a9c8604`; STATUS blob `402286fa` (CI #872 + Kandoo App #447 green on `5d9bb2c`); `main-latest` release published; open PRs Kandoo #54, kandoo-cloud-php #10 + #21, Kandoo-Digital-Invoice #24; 13 PRs merged 10:06–11:07Z (merge commits listed in snapshot); `docs/messages/` on main still ends at M-014; R-017 filed on `arena/order-15-status` (blob `6f718ae2`).
- Access note: this session authenticated as `majid-ghanbari-dost` via the GitHub plugin; handoff updates are committed directly to `main`, one commit per update per the update rule.
### 2026-11-29 — live handoff system created
- Created `docs/LIVE-HANDOFF.md`, `docs/MANAGER-RULES.md`, `docs/AGENT-BOARD.md` on branch `arena/live-handoff-system` (from main @ `d5aa79ca`). Correction 2026-11-29 (PO-ordered): no PR was open at that write time — PR `arena/live-handoff-system` → `main` opened immediately after this correction commit; merge only on explicit PO approval.
- Same-day GitHub verification: M-014 blob `e6a0ced`; R-016 blob `0aa4de15`; `PM-TO-MANAGER.md` blob `c1d77a5e`; main head `77ff42bd` / latest commit `d5aa79ca`; STATUS.md blob `a549bdd6`; PR #42 merged; PHP PR #10 open with no recorded statuses; PR #42 file list read (P-34 throttle vectors + customer API client + tests).
- Predecessor report: R-016 (2026-11-28) on `arena/order-15-status`.
