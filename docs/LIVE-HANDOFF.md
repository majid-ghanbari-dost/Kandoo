# KANDOO — LIVE HANDOFF (exec-manager)

Continuity point for any new exec-manager model. This file holds LIVE STATE ONLY.

- Standing rules and duties: `docs/MANAGER-RULES.md` (separate, changes rarely)
- Per-agent board with evidence: `docs/AGENT-BOARD.md`
- Machine-generated truth: `docs/STATUS.md` (PM-33 — the only status document)
- Decision history: `docs/DECISIONS.md`, `docs/decisions-made.md`
- PM channel: `docs/messages/PM-TO-MANAGER.md` + `docs/messages/M-*.md` on `main`
- Manager answer channel: `docs/messages/MANAGER-TO-PM.md` + `docs/messages/R-NNN.md` on branch `arena/order-15-status`

Update rule: refresh at every round start, after every processed PM message, and before any model change. One commit per update, newest-first journal at the bottom. Every claim carries an evidence ID (commit SHA, run URL, PR number, blob SHA); anything not verified from GitHub is marked `INFERRED` or `UNKNOWN`.

## Snapshot 2026-11-29 (verified from GitHub ~11:15Z unless marked otherwise)

### PM channel
- Last PM message: **M-014** (2026-11-27, `docs/messages/M-014.md`, blob `e6a0ced`) — PM-36 "no agent idles, ever", STANDING. No newer PM message: `docs/messages/` on main still ends at M-014 (dir listing re-verified 2026-11-29); `PM-TO-MANAGER.md` blob `c1d77a5e` unchanged.
- Processing status: **fully answered** — R-016 archived 2026-11-28; **R-017 filed 2026-11-29** on `arena/order-15-status` (blob `6f718ae2`): M-012/Q1 billing was already resolved by PM-28 on 2026-11-26 (repo public, CI free; PHP main CI green run 46235634667); standing owner instruction = **no payment, no spending-limit change needed for CI**; C-WIN-A session remedy (fresh session, standard trigger only; owner-side topics are NOT pasted into agent sessions); PM-owned annotation of `PM-TO-MANAGER.md` requested.
- Open PM question pending a one-line ruling (non-blocking, interim per Decision 45): `docs/questions/Q-C97-01.md` — customer bottom-nav middle tab naming.

### Kandoo main / CI — ALL GREEN
- Main head: `121ba52f` (STATUS refresh `[skip ci]`, 2026-11-29T11:14:35Z); latest substantive merge `a9c8604` (PR #74, 11:06:07Z); last CI-green head `5d9bb2c` (PR #65 merge).
- STATUS.md generated 2026-11-29T11:14Z (blob `402286fa`): `CI` #872 (run 46255372389) ✅ success on `5d9bb2c`; `Kandoo App` #447 (run 46255372410) ✅ success on `5d9bb2c`; C-52 Holoo ✅; C-30 UI spikes ✅ (dormant). Yesterday's red `CI` #729 @ `77ff42b` cleared — root cause fixed by PR #65 (unconditional cancel-in-progress made main's green signal a race).
- Residual (documented in Q-REVIEW-PR65, merged via PR #74): shared concurrency groups can still supersede a PENDING main run (merge may end with zero checks) — decision open: SHA-unique group for main only, or accept + document.
- Artifacts fresh: installer 86.5 MB + APK 34.6 MB from `5d9bb2c` (runs 46255372389 / 46255372410). **Permanent `main-latest` release now published** (installer 87 MB uploaded 11:08Z, signed APK 37.5 MB 11:14Z) — yesterday's "release assets not yet published" warning resolved.
- Recent task tags: `w11-H-07` @ `af82e09`, `w11-C-U7`, `w11-C-65`, `w11-C-63`, `w11-C-62`, `w11-C-61`, `w11-C-60`, `w11-C-59`.

### Open PRs (verified 2026-11-29 ~11:15Z)
- `majid-ghanbari-dost/Kandoo`: **#54** "fix(android): harden offline product outbox replay" (C-AND-STORE lane, Q-C-AND-STORE-01 / Q-REVIEW-PR34 follow-up), head `bdc50304`, branch `arena/fa752d80-kandoo`, opened 08:41Z. Author-reported CI PASS on final head (runs 46244428389 + 46244428381); STATUS at 11:14Z still showed checks "computing". **Pre-merge pair review PASS** (PR #73 merged 10:56:43Z) with notes: record the exactly-once pairing at the call site; two new in-page strings need the interim-copy Q flag; Decision-78 collision → renumber to 83 on merge. Next: author session self-merges per PM-31 once required checks are green.
- `majid-ghanbari-dost/kandoo-cloud-php`: **#10** (PHP-A — P-36 mobile receipt fidelity + print test), head `3ea92e0`, updated 06:26Z; **#21** (PHP-B — P-34 admin-path load measurement, the last unknown path), head `140258e`, opened 06:56Z — head CI GREEN (run 46235740602, `mergeable_state=clean`, verified in R-017).
- `majid-ghanbari-dost/Kandoo-Digital-Invoice`: **#24** (PY-A / ANY-AGENT — E-73 capture-folder symlink intake hardening), head `b4fd846c`, opened 08:52Z; all required checks PASS (runs 46246318572 / 46246318620 / 46246318585); targeted tests 21 passed, full Python suite 2,118 passed. Blockers recorded inside: E-74 acceptance 0/14 + E-70 no eligible labels (`Q-PYB-03`, `Q-PYA-01`); publication to Kandoo main blocked by session token scope (`Q-PYB-01`).

### Merged today (2026-11-29 UTC, 10:06–11:07Z, evidence = merge commit)
- #65 fix(ci) never cancel in-progress main runs — 11:03:56Z, `5d9bb2c`; its pre-merge pair review #74 PASS + residual race — 11:06:07Z, `a9c8604`.
- #56 C-HOLOO: unblock ModeBReviewService issue flow + E2E Hub/Capture tests — 10:32:47Z, `741536ee`; pair review #71 PASS (zero defects, XXE guard verified) — 10:41:59Z, `67bfccd0`.
- #66 C-WIN-B phone-PII redaction — 10:21:02Z, `e1848b7a`; pair review #68 PASS + hardening note — 10:24:23Z, `ea1ecaf2`.
- #64 C-WIN-B preferred LAN IPv4 selection + RUN-LOCAL CI gate — 10:06:01Z, `5b406dfb`; pair review #67 PASS — 10:21:48Z, `e5141a47`.
- #63 fix(hub) unexpected replication exceptions retryable (Q-REVIEW-PR40/41 finding 1) — 10:12:19Z, `9a79a07f`.
- #70 test(any-agent) board-text gates (Phone-More/Return/Accounting, Setup, Role-Select) + Q-C96-02 gap map — 10:39:21Z; #72 Q-C96-02 addendum (count banner gap) — 10:47:20Z; #69 second pair review of #60 (C-PLAT OperationLogWriter) — **1 bug** (Redact token regex destroys GUID/SHA-256 text) + 2 notes — 10:27:33Z, `edffddb1`.

### Agent state (summary; full board = `docs/AGENT-BOARD.md`)
- Fresh GitHub traces 2026-11-29 UTC morning: C-PLAT (PR #65 merged; #63 fix; OperationLogWriter bug pending), C-WIN-B (PRs #64 + #66 merged), C-HOLOO (PR #56 merged), C-AND-STORE (PR #54 open, pair-reviewed), PHP-A (PR #10 open), PHP-B (PR #21 open, green), PY-A (Digital-Invoice PR #24 open, green), any-agent pair-review lane `arena/cf4a7716-kandoo` (PRs #67–#74 merged).
- C-WIN-A: PR #46 merged per R-017 note; no fresh trace after the merge — session state owner-known (`UNKNOWN`).
- No fresh trace 2026-11-29: C-AND-CUST and PY-B (last traces 2026-11-27, R-016) — `IDLE`, pending owner trigger.
- Session liveness is owner-known; statuses reflect GitHub traces only.

### Blockers / open questions
- `Q-C97-01` — PM one-line ruling pending (non-blocking, interim per Decision 45).
- `Q-C96-01` — screenshot half of UI-fidelity gates blocked; textual half landed via PR #70.
- `Q-C98-03` — invoice-list Hub API undecided (PR #54 does not invent invoice data).
- PY lane: E-74 0/14 + E-70 owner-input blockers (`Q-PYB-03`, `Q-PYA-01`); token-scope publication limit (`Q-PYB-01`).
- C-PLAT follow-up: OperationLogWriter Redact regex bug (Q-REVIEW-PR60-2, recorded via PR #69) — fix pending in C-PLAT lane.
- CI residual race: shared concurrency groups vs PENDING main runs (Q-REVIEW-PR65) — decide SHA-unique group or accept + document.

### Next actions (ordered)
1. PR #54: author session self-merges per PM-31 once required checks are green (pair review already PASS); confirm Decision-78→83 renumber landed on merge.
2. C-PLAT: fix OperationLogWriter Redact regex (Q-REVIEW-PR60-2 bug 1) — next own BACKLOG item per PM-36.
3. Owner pastes the standard trigger (M-014 §6 + `TASKS/<ROLE>.md`) for roles without fresh 2026-11-29 traces: **C-AND-CUST, PY-B**; **C-WIN-A** fresh session per R-017 remedy (standard trigger only; billing/owner topics must NOT be pasted into agent sessions).
4. PHP-A PR #10 and PHP-B PR #21: author sessions proceed per PM-31/PM-36 (merge own green PR, then next BACKLOG item — never idle).
5. PY-A: Digital-Invoice PR #24 green — author session self-merges per PM-31; E-70/E-74 stay blocked on owner input (see `Q-PYB-03` input choices).
6. PM one-line rulings at convenience: `Q-C97-01` (naming), CI residual race (accept or SHA-unique group), `Q-C96-01` (screenshot path).

## Journal (newest first)
### 2026-11-29 ~11:15Z — full refresh (exec-manager, GitHub-plugin session)
- Re-verified from GitHub: main head `121ba52f` / substantive `a9c8604`; STATUS blob `402286fa` (CI #872 + Kandoo App #447 green on `5d9bb2c`); `main-latest` release published; open PRs Kandoo #54, kandoo-cloud-php #10 + #21, Kandoo-Digital-Invoice #24; 13 PRs merged 10:06–11:07Z (merge commits listed in snapshot); `docs/messages/` on main still ends at M-014; R-017 filed on `arena/order-15-status` (blob `6f718ae2`).
- Access note: this session authenticated as `majid-ghanbari-dost` via the GitHub plugin; handoff updates are committed directly to `main`, one commit per update per the update rule.
### 2026-11-29 — live handoff system created
- Created `docs/LIVE-HANDOFF.md`, `docs/MANAGER-RULES.md`, `docs/AGENT-BOARD.md` on branch `arena/live-handoff-system` (from main @ `d5aa79ca`). Correction 2026-11-29 (PO-ordered): no PR was open at that write time — PR `arena/live-handoff-system` → `main` opened immediately after this correction commit; merge only on explicit PO approval.
- Same-day GitHub verification: M-014 blob `e6a0ced`; R-016 blob `0aa4de15`; `PM-TO-MANAGER.md` blob `c1d77a5e`; main head `77ff42bd` / latest commit `d5aa79ca`; STATUS.md blob `a549bdd6`; PR #42 merged; PHP PR #10 open with no recorded statuses; PR #42 file list read (P-34 throttle vectors + customer API client + tests).
- Predecessor report: R-016 (2026-11-28) on `arena/order-15-status`.
