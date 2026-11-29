# KANDOO — LIVE HANDOFF (exec-manager)

Continuity point for any new exec-manager model. This file holds LIVE STATE ONLY.

- Standing rules and duties: `docs/MANAGER-RULES.md` (separate, changes rarely)
- Per-agent board with evidence: `docs/AGENT-BOARD.md`
- Machine-generated truth: `docs/STATUS.md` (PM-33 — the only status document)
- Decision history: `docs/DECISIONS.md`, `docs/decisions-made.md`
- PM channel: `docs/messages/PM-TO-MANAGER.md` + `docs/messages/M-*.md` on `main`
- Manager answer channel: `docs/messages/MANAGER-TO-PM.md` + `docs/messages/R-NNN.md` on branch `arena/order-15-status`

Update rule: refresh at every round start, after every processed PM message, and before any model change. One commit per update, newest-first journal at the bottom. Every claim carries an evidence ID (commit SHA, run URL, PR number, blob SHA); anything not verified from GitHub is marked `INFERRED` or `UNKNOWN`.

## Snapshot 2026-11-29 (verified from GitHub ~14:35Z; re-verified ~15:12Z and ~16:34Z — no agent-state change)

### PM channel
- **NEW PM message M-015 received** (2026-11-29T14:06:37Z, commit `0fc16edd`, blob `c32bd173`): **UI QUALITY RESET and LOGO.** Bar: `docs/design/UI-QUALITY-SPEC.md` (blob `2dfb485b`, read fully) — outranks all feature work for the Windows and Android UI. Assigns: **new role C-DESIGN** (visual system owner, highest priority, §1 task order), C-WIN-A §2 behaviour bugs same day, logo wiring from owner-uploaded `assets/brand/` (§3 — NOT yet present on main, verified ~16:34Z; poll, don't block), quality gate on every UI PR (§4), answer report (§5). M-015 asks for the answer as "R-017" but R-017 exists (billing) → filed as **R-018** (renumber, same precedent as Decision-78→83).
- Prior: M-014 fully answered (R-016); R-017 filed earlier 2026-11-29 (billing resolution + C-WIN-A session remedy).

### Kandoo main / CI — GREEN
- Main head `41f1f8f6` = manager docs commits on top (board refresh `41f1f8f6`, handoff refresh `08d832e7`, later handoff refresh `2b8952d5`); below them: M-015 + UI-QUALITY-SPEC `0fc16edd` (14:06:37Z, docs-only `[skip ci]`); latest substantive merge `58eb87f` (PR #84, 12:53:52Z); last CI-green head `2c65777` (merge PR #80).
- STATUS.md generated 12:59 UTC (blob `944a1558`): `CI` #927 (run 46264351304) ✅ on `2c65777`; `Kandoo App` #495 (run 46264351271) ✅; C-52 ✅; C-30 ✅ dormant. `main-latest` release refreshed 12:54/12:58Z (installer 87 MB, signed APK 37.6 MB).
- CI residual race CLOSED: PR #76 merged 11:57:28Z — SHA-unique concurrency groups on main only (Decision 84; Q-REVIEW-PR65 marked RESOLVED).

### Open PRs (verified ~14:35Z, re-verified ~15:12Z and ~16:34Z — unchanged)
- Kandoo: **#77** C-WIN-A "Setup: use the provisioned Hub data folder" (11:46Z, head `acb2719a`); **#78** C-HOLOO "fix(holoo,capture): mixed-calendar SQL delta sync, symlink & XXE guards, and PR #59/#63 review" (11:53Z, head `c554c6c9`); **#81** C-WIN-B "cursor pagination (limit<=100), spec preservation, E.164/ZWNJ search, safe SQLite backup" (12:17Z, head `6437380d`); **#82** any-agent "address Q-REVIEW-PR75 — isolate phone-gate haystacks" (12:19Z, head `851d075a`); **#83** C-AND-STORE "complete store product-create phone board" (12:39Z, head `e278c236`).
- `kandoo-cloud-php`: **#10** (PHP-A — P-36 receipt fidelity), head `3ea92e0`.
- `Kandoo-Digital-Invoice`: **#27** (PY-B — E-75 bundle/startup budget gate, 12:01Z, head `ad97057e`).

### Merged since last handoff (11:37–13:00Z, evidence = merge commit)
- #75 board-text gates (~11:44Z; evidence: follow-up #82 references Q-REVIEW-PR75); **#76** SHA-unique concurrency groups, Decision 84 — 11:57:28Z, `b1d83410`; **#79** C-WIN-B LAN tie-break + separator-tolerant phone redaction — 12:10:19Z, `bc5c106d`; **#54** C-AND-STORE outbox hardening (pair-review PASS) — 12:37:05Z, `2d0b74b0`; **#80** C-PLAT Redact identifier-aware fix (Q-REVIEW-PR60-2 bug CLOSED) — 12:50:24Z, `2c657773`; **#84** C-PLAT real-release version check (Q-REVIEW-PR60 finding 1) — 12:53:52Z, `58eb87f6`; kandoo-cloud-php **#21** (PHP-B); Kandoo-Digital-Invoice **#24** (PY-A).

### Agent state (owner screenshot 14:29 UTC + GitHub traces; full board = `docs/AGENT-BOARD.md`)
- Owner-confirmed session state: **7 lanes merged & standing idle** (C-AND-CUST, C-AND-STORE, C-WIN-B, PY-A, PHP-A, PY-B, PHP-B); **2 lanes standing with unmerged work** (C-HOLOO → PR #78, C-WIN-A → PR #77); **C-PLAT merged (#80/#84) and still working** — correct per PM-36, no intervention.
- GitHub cross-check: 4 of the "idle 7" still hold open PRs — C-AND-STORE #83, C-WIN-B #81, PHP-A #10, PY-B #27 — their triggers include the PM-31 self-merge first.
- **NEW ROLE C-DESIGN (11th)** created by M-015 §1 — session to be started by the owner; trigger delivered in owner chat ~15:12Z, re-issued as a copy-ready block ~16:34Z.

### M-015 dispatch plan (delivered in owner chat 2026-11-29 ~15:12Z; re-issued as 10 copy-ready blocks ~16:34Z)
- **C-DESIGN**: new session, §1 order (title bar + window sizes today → Setup wizard per spec §2 + `Setup.dc.html` → shared styles + Vazirmatn → contrast test §5.2 → screen-by-screen pass); reviews other agents' UI PRs (§4); creates `TASKS/C-DESIGN.md` itself (file absent, verified 16:34Z).
- **C-WIN-A**: merge #77 → §2 behaviour bugs + automated test same day.
- **C-HOLOO**: merge #78 → continue BACKLOG (quality gate on UI PRs).
- **Idle 7**: self-merge open PR where present, then continue BACKLOG under the §4/§5 quality gate. Logo wiring by path owner once `assets/brand/` appears: installer → C-PLAT; Android adaptive launcher + splash → C-AND-STORE; customer login → C-AND-CUST; window icon + wizard header → C-DESIGN. Any-agent PR #82 pickup folded into the C-WIN-B trigger.
- **C-PLAT**: running — no trigger; picks up §3 installer wiring via the mandatory PM-instruction reception rule.
- All triggers: agents must NOT write `R-017.md`/`R-018.md` (R-017 exists, R-018 already filed by manager) — report via PR bodies.

### Blockers / open questions
- `assets/brand/` absent (whole `assets/` dir absent on main, verified 16:34Z) — logo wiring polls, non-blocking.
- `Q-C97-01` PM ruling pending; `Q-C96-01` screenshot half; `Q-C98-03` invoice-list Hub API; `Q-PYB-03`/`Q-PYA-01` owner input (E-74/E-70); `Q-PYB-01` token scope.
- RESOLVED today: Q-REVIEW-PR60-2 Redact bug (PR #80); CI residual race (PR #76, Decision 84).

### Next actions (ordered)
1. Owner starts the **C-DESIGN** session (M-015 §1 trigger) — highest priority; invisible-title fix due today.
2. Owner pastes merge-first triggers for C-WIN-A (#77 + §2 same day) and C-HOLOO (#78), then the idle-7 triggers (self-merge #83/#81/#10/#27 where present, then M-015-gated BACKLOG).
3. Owner uploads logo files into `assets/brand/` (M-015 §3) when ready — agents poll, nothing blocks.
4. Any-agent PR #82: author self-merges per PM-31 when green (any-agent pickup folded into the C-WIN-B trigger).
5. Manager updates R-018 after C-DESIGN's first merged fix + screenshot artifact exist. R-018 filed: commit `821a18e5`, blob `cdfa3b4e` on `arena/order-15-status`.

## Journal (newest first)
### 2026-11-29 ~16:34Z — owner confirmed the M-015 trigger sentence; trigger set re-issued
- Owner relayed M-015's verbatim manager trigger sentence and asked whether the agent triggers change. Answered in owner chat: yes — (1) that sentence is the **manager's** trigger and was already executed; (2) its "answer as R-017" is renumbered to **R-018** (R-017 exists, billing), already filed (commit `821a18e5`, blob `cdfa3b4e`), so agents must NOT write R-017/R-018 — they report via PR bodies; (3) every agent trigger adds the M-015 + `docs/design/UI-QUALITY-SPEC.md` pointers, the §4 quality gate and the PM-31 merge-first step. Full set re-issued in owner chat as 10 separate copy-ready blocks (C-DESIGN, C-WIN-A, C-HOLOO, C-AND-STORE, C-WIN-B, C-AND-CUST, PHP-A, PY-B, PY-A, PHP-B); C-PLAT stays trigger-free per PM-36. Re-verification ~16:34Z: open PRs unchanged (#77/#78/#81/#82/#83 + php #10 + invoice #27); main head `2b8952d5` (manager docs only); `assets/` dir still absent on main.
### 2026-11-29 ~15:12Z — triggers delivered; R-018 filed
- Re-verification ~15:12Z: open PRs unchanged (#77/#78/#81/#82/#83 + php #10 + invoice #27); no new agent commits; main head = manager commits. R-018 filed on `arena/order-15-status` (commit `821a18e5`, blob `cdfa3b4e`; renumber from M-015's "R-017" — R-017 exists). Dispatch triggers for C-DESIGN (new session) + 10 roles + the no-trigger note for C-PLAT delivered in owner chat. Board refresh commit `41f1f8f6`; previous handoff refresh `08d832e7`.
### 2026-11-29 ~14:40Z — M-015 UI reset received; owner session-state round 3
- M-015 received (blob `c32bd173`, commit `0fc16edd`, 14:06:37Z): UI quality reset + logo; new role C-DESIGN; bar `docs/design/UI-QUALITY-SPEC.md` (blob `2dfb485b`); `assets/brand/` absent at check. Owner screenshot 14:29 UTC: 7 lanes idle-merged, C-HOLOO + C-WIN-A unmerged, C-PLAT working. GitHub verification: CI #927/#495 green on `2c65777` (STATUS blob `944a1558`); open PRs #77/#78/#81/#82/#83 + php #10 + invoice #27; merged since 11:37Z: #75, #76 (Decision 84), #79, #54, #80, #84, php #21, invoice #24. Dispatch triggers for C-DESIGN + 10 roles issued in owner chat. R-018 filed on `arena/order-15-status` (renumber from M-015's "R-017" — R-017 exists). AGENT-BOARD.md refreshed (11 roles) serially.
### 2026-11-29 ~11:35Z — owner session-state correction + dispatch round
- Owner correction (screenshot of the 10 session lanes): only C-AND-CUST, C-AND-STORE, PY-A hold unmerged work; all other lanes merged and idle. Re-verified GitHub ~11:33Z: Kandoo open PRs #54 + NEW #75 (head `af06ffca`, opened 11:31:32Z); kandoo-cloud-php #10 + #21; Kandoo-Digital-Invoice #24. Dispatch triggers for all 10 roles issued in owner chat (merge-first ×3, standard ×7). AGENT-BOARD.md refreshed in a serial second commit.
### 2026-11-29 ~11:15Z — full refresh (exec-manager, GitHub-plugin session)
- Re-verified from GitHub: main head `121ba52f` / substantive `a9c8604`; STATUS blob `402286fa` (CI #872 + Kandoo App #447 green on `5d9bb2c`); `main-latest` release published; open PRs Kandoo #54, kandoo-cloud-php #10 + #21, Kandoo-Digital-Invoice #24; 13 PRs merged 10:06–11:07Z (merge commits listed in snapshot); `docs/messages/` on main still ends at M-014; R-017 filed on `arena/order-15-status` (blob `6f718ae2`).
- Access note: this session authenticated as `majid-ghanbari-dost` via the GitHub plugin; handoff updates are committed directly to `main`, one commit per update per the update rule.
### 2026-11-29 — live handoff system created
- Created `docs/LIVE-HANDOFF.md`, `docs/MANAGER-RULES.md`, `docs/AGENT-BOARD.md` on branch `arena/live-handoff-system` (from main @ `d5aa79ca`). Correction 2026-11-29 (PO-ordered): no PR was open at that write time — PR `arena/live-handoff-system` → `main` opened immediately after this correction commit; merge only on explicit PO approval.
- Same-day GitHub verification: M-014 blob `e6a0ced`; R-016 blob `0aa4de15`; `PM-TO-MANAGER.md` blob `c1d77a5e`; main head `77ff42bd` / latest commit `d5aa79ca`; STATUS.md blob `a549bdd6`; PR #42 merged; PHP PR #10 open with no recorded statuses; PR #42 file list read (P-34 throttle vectors + customer API client + tests).
- Predecessor report: R-016 (2026-11-28) on `arena/order-15-status`.