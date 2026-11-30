# KANDOO — LIVE HANDOFF (exec-manager)

Continuity point for any new exec-manager model. This file holds LIVE STATE ONLY.

- Standing rules and duties: `docs/MANAGER-RULES.md` (separate, changes rarely)
- Per-agent board with evidence: `docs/AGENT-BOARD.md`
- Machine-generated truth: `docs/STATUS.md` (PM-33 — the only status document)
- Decision history: `docs/DECISIONS.md`, `docs/decisions-made.md`
- PM channel: `docs/messages/PM-TO-MANAGER.md` + `docs/messages/M-*.md` on `main`
- Manager answer channel: `docs/messages/MANAGER-TO-PM.md` + `docs/messages/R-NNN.md` on branch `arena/order-15-status`

Update rule: refresh at every round start, after every processed PM message, and before any model change. One commit per update, newest-first journal at the bottom. Every claim carries an evidence ID (commit SHA, run URL, PR number, blob SHA); anything not verified from GitHub is marked `INFERRED` or `UNKNOWN`.

## Snapshot 2026-11-30 (round start; verified from GitHub — evidence IDs inline)

### PM channel
- **NEW PM message M-016 processed** (2026-11-29T19:29:25Z, commit `2d9e377`, blob `f2b4497f`): **BOARD FIDELITY (Setup page first).** Binding rulings: (1) the approved boards (`docs/design/*.dc.html`, `canvas.json`) ARE the design — board wins, `docs/design/UI-QUALITY-SPEC.md` revised accordingly, no redesign by taste; (2) **PM-31 is SUSPENDED for UI/design PRs** — no UI or design PR merges without the owner's explicit approval; (3) C-DESIGN's M-016 §2 Setup-page plan must NOT start before the owner approves the plan (the PM hands the C-DESIGN trigger sentence to the owner only after that approval); (4) M-016's "answer as R-018" is renumbered to **R-019** — R-018 already exists (M-015 answer, commit `821a18e5`, blob `cdfa3b4e` on `arena/order-15-status`; same renumber precedent as M-015's R-017→R-018).
- Prior: M-015 (UI quality reset) answered in R-018; R-017 (billing resolution) filed 2026-11-29.

### Kandoo main / CI — GREEN
- Main head `2d9e377` = M-016 + UI-spec revision (docs-only `[skip ci]`, 19:29:25Z). Latest CI-green head `c0ffba9` (merge PR #94, 18:42:34Z): `CI` #989 (run 46296767747) ✅; `Kandoo App` #556 (run 46296767775) ✅. STATUS.md blob `b37fe5fe` (generated 18:53Z).
- `main-latest` release refreshed 18:47/18:53Z 2026-11-29 (installer 87.2 MB, signed APK 37.8 MB — permanent links live).

### Merged after the previous snapshot (~16:34Z → 19:29Z 2026-11-29) — attribution from PR titles / pair-review titles (INFERRED where unlabeled)
- Kandoo **#91** C-DESIGN Setup rebuild — merged before 18:45Z; pair review **#95** "PASS + logo-source drift note" merged 18:45:48Z (`5cb9c21`). The drift note is exactly what M-016 root cause addresses; board-fidelity reconciliation of #91's content is owed by C-DESIGN.
- Kandoo **#92** customer-login brand logo wiring M-015 §3 + §4 gate tests — 18:23:07Z (`df0cdeb`); **#94** customer logo placeholder sweep + §5.2 nav contrast fix — 18:42:34Z (`c0ffba9`).
- Earlier-wave merges (#75/#76/#79/#54/#80/#84; php #21/#26/#28–#37; invoice #24/#25/#27–#34) recorded in the previous snapshot and journal below.
- Note: #91/#92/#94 merged BEFORE M-016's owner-approval rule existed (19:29Z); from M-016 onward the rule applies to all UI/design PRs.

### Open PRs (verified 2026-11-30 round start)
- Kandoo **#88** C-WIN-A "M-015: show demo code and feedback in setup" (DRAFT, updated 18:14:28Z) — UI PR: HELD for explicit owner approval per M-016; agent must not merge.
- Kandoo **#93** C-DESIGN "shared control styles rebuilt to UI-QUALITY-SPEC §2" (updated 18:25:20Z) — UI PR: HELD per M-016; content to be reconciled to the boards (M-016 root cause: spec §2 numbers ≠ board numbers).
- kandoo-cloud-php **#10** PHP-A "P-36 mobile receipt fidelity and print test" (untouched since 06:26:51Z) — superseded-looking: #14 (same title) and #18 (print layout) merged 2026-11-29; PHP-A to reconcile (close as superseded with a note, or finish+merge if it is the sole live copy and non-UI).
- Kandoo-Digital-Invoice: none open.

### Agent state (end of 2026-11-29 work day; full board = `docs/AGENT-BOARD.md`)
- All 11 lanes left GitHub traces on 2026-11-29; last traces: php #37 17:33Z, invoice #34 18:10Z, Kandoo merges/docs to 19:29Z. Overnight quiet expected (owner timezone Asia/Tehran).
- `assets/brand/` INFERRED present on main — logo wiring merged in #92/#94 per commit messages; verify on demand before assigning further logo work.

### Logo wiring ownership map (M-015 §3, still operative)
- installer → C-PLAT; Android adaptive launcher + splash → C-AND-STORE; customer login → C-AND-CUST (done in #92/#94); window icon + wizard header → C-DESIGN.

### M-016 dispatch plan (delivered in owner chat 2026-11-30 round start)
1. **C-DESIGN**: GATED — owner approves the M-016 plan first, then pastes the delivered copy-ready block (M-016 trigger sentence; answer file **R-019** per renumber; includes: reconcile #93, PM-31-suspended note for #88/#93, §5 real-SMS hook check in Hub code).
2. **C-WIN-A**: keep #88 open and green for owner review (no self-merge, M-016), continue non-UI section items.
3. **All other lanes**: standard M-014 trigger + resume evidence + M-015/M-016 pointers + the UI-PR owner-approval rule; merge-first applies to non-UI green PRs only (no lane currently holds a non-UI open PR).
4. Priority order: C-DESIGN (gated) → C-PLAT → C-WIN-A → PHP-A → PY-A → C-WIN-B → C-AND-STORE → PHP-B → PY-B → C-AND-CUST → C-HOLOO.

### Blockers / open questions
- Owner approval pending: M-016 plan (blocks C-DESIGN §2 start) and later UI PR merges (#88, #93, and every future UI PR).
- `Q-C97-01` PM ruling pending; `Q-PYB-01` token-scope re-probe 403 (invoice #29, 17:11Z); `Q-PYA-01`/`Q-PYB-03` owner input (E-74/E-70).
- RESOLVED 2026-11-29: Q-REVIEW-PR60-2 (PR #80); CI residual race (PR #76, Decision 84); Q-PYB-02 (invoice #29).

### Next actions (ordered)
1. Owner approves or rejects the M-016 plan in chat → C-DESIGN trigger unblocked or held.
2. Owner pastes the 10 copy-ready trigger blocks delivered in chat (C-DESIGN block only after approval).
3. Manager: R-019 numbering reserved for C-DESIGN's M-016 answer; next daily R after the wave lands.
4. PO testing: permanent `main-latest` links current (build of `c0ffba9`); next formal test window per M-012 rhythm.

## Journal (newest first)
### 2026-11-30 round start — M-016 processed; trigger round re-issued; handoff write-connectivity verified
- Processed **M-016** (blob `f2b4497f`, commit `2d9e377`, 19:29:25Z): board fidelity, PM-31 suspended for UI PRs, C-DESIGN §2 gated on owner approval, answer renumbered R-019 (R-018 exists). Re-verified from GitHub: open PRs Kandoo #88 (draft) + #93, php #10; Kandoo main head `2d9e377`; CI green `CI` #989 / `Kandoo App` #556 on `c0ffba9` (STATUS blob `b37fe5fe`); `main-latest` refreshed 18:47/18:53Z. Merged after last snapshot: #91 (+ pair review #95 PASS + drift note), #92, #94 — all before the M-016 ruling timestamp. Full trigger round (11 roles; C-DESIGN gated) delivered to the owner as copy-ready blocks in chat. **This commit is also the owner-requested verification that the exec-manager can write the live handoff to `main` (single serial write).**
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