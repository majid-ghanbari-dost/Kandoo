# KANDOO — LIVE HANDOFF (exec-manager)

Continuity point for any new exec-manager model. This file holds LIVE STATE ONLY.

- Standing rules and duties: `docs/MANAGER-RULES.md` (separate, changes rarely)
- Per-agent board with evidence: `docs/AGENT-BOARD.md`
- Machine-generated truth: `docs/STATUS.md` (PM-33 — the only status document)
- Decision history: `docs/DECISIONS.md`, `docs/decisions-made.md`
- PM channel: `docs/messages/PM-TO-MANAGER.md` + `docs/messages/M-*.md` on `main`
- Manager answer channel: `docs/messages/MANAGER-TO-PM.md` + `docs/messages/R-NNN.md` on branch `arena/order-15-status`

Update rule: refresh at every round start, after every processed PM message, and before any model change. One commit per update, newest-first journal at the bottom. Every claim carries an evidence ID (commit SHA, run URL, PR number, blob SHA); anything not verified from GitHub is marked `INFERRED` or `UNKNOWN`.

## Snapshot 2026-11-30 ~08:20Z (owner round: "all agents stopped and delivered"; verified from GitHub)

### Kandoo main / CI — GREEN, fresh PO test build
- Main head `85184b88` (STATUS refresh) on top of substantive merge `6ed6f6f` = merge PR **#107** "fix(release): each asset keeps its own provenance line" (07:33:38Z). Latest green: `CI` **#1052** (run 46374662236) ✅ + `Kandoo App` **#596** (run 46374662095) ✅, both on `6ed6f6f`. STATUS.md blob `6d0f61d3` (generated 07:43Z).
- Fresh PO test artifacts from `6ed6f6f`: installer 86.6 MB (run 46374662236, artifact 15355459417) + signed APK 34.8 MB (run 46374662095, artifact 15355464295).
- `main-latest` release refreshed TODAY: installer uploaded 07:38Z, APK 07:43Z (permanent links live; per-asset version stamps + provenance now survive both publishes after #107).

### Merged 2026-11-30 (05:50Z → 08:16Z) — attribution from PR titles (INFERRED where unlabeled)
- Kandoo **C-PLAT** (branch `e6252ea4`): #98 phantom-update fix (06:07Z), #103 run-local guide verified (06:50Z), #105 Q-REVIEW-PR98 note 1 (06:57Z), #106 reversed-asset-order test (07:25Z), #107 per-asset provenance (07:33Z). Backlog state commit `32e2387` "verified C-PLAT section state after PRs #98/#103/#105/#106". **The stale-trigger loop is RESOLVED — the corrected trigger worked.**
- Kandoo **C-HOLOO**: #101 c52 verified stock across invoice deltas + schema/reparse guards (06:31Z, merge `149711d5`).
- Kandoo **C-WIN-A**: #96 reject nonnumeric payable amounts (07:14Z, merge `81911c1`).
- kandoo-cloud-php: PHP-A items **#38** (05:57Z), **#40** (06:04Z), **#41** (06:12Z); reconcile **#10 closed** (05:54Z, superseded — done); PHP-B burst **#42–#50** (06:40Z → 08:16Z, all merged: bucket prune, contrast gate, rate-limit exactness, XFF forging, session rotation, OTP guesses, idempotency, go-live guide, batch idempotency).
- Kandoo-Digital-Invoice: **#35** (06:25Z), **#36** pair reviews Kandoo #98/#94 (06:43Z), **#37** PHP #38 review + WCAG contrast tool (07:00Z).

### Open PRs (verified 2026-11-30 ~08:20Z)
- Kandoo **#88** C-WIN-A "M-015: show demo code and feedback in setup" (DRAFT, 05:54Z) — UI: HELD per M-016, awaiting owner approval; agent to finish + keep open.
- Kandoo **#93** C-DESIGN shared control styles §2 (06:05Z) — UI: HELD per M-016; reconcile to boards.
- Kandoo **#97** C-AND-STORE "wire owner brand for launcher and splash" (06:13Z) — **ALL CHECKS GREEN** (runs 46364441841/46364441865, 17 jobs ✅ incl. App tests + Windows + Android). Visual brand → owner merge decision requested this round.
- Kandoo **#99** C-DESIGN board nav color #8C7B5E (06:03Z) — UI: HELD per M-016.
- Kandoo **#100** C-DESIGN **M-016 deliverable**: Setup page to the board (light) + dark + CI board render (opened 06:04Z, updated 07:26Z) — UI: HELD per M-016, awaiting explicit owner approval. **C-DESIGN executed the approved M-016 plan.** R-019 filing on `arena/order-15-status`: not verified this round (UNKNOWN).
- Kandoo **#102** C-WIN-B Hub disconnect client + cursor pagination + WCAG light/dark palette + PR #83 review (06:25Z) — **ALL CHECKS GREEN** (18 jobs ✅). MIXED content: palette part is UI → task issued: split palette into its own held PR, merge the non-UI remainder.
- Kandoo **#104** C-HOLOO "harden importer phones/discounts, capture bounds/page-review" (06:37Z) — **RED**: `Build and test (ubuntu)` ❌ + `Tests (windows)` ❌ (runs 46367672269/46367679353, 06:44Z). Task issued: fix tests, re-push, merge when green.
- kandoo-cloud-php: none open. Kandoo-Digital-Invoice: none open.

### Agent state (2026-11-30 ~08:20Z)
- **Delivered & idle**: C-PLAT (section verified done, `32e2387`), PHP-B (P-34 burst through #50), PHP-A (P-36/P-20b + reconcile done), PY-B (review lane through #37), PY-A (last own item #30; reviews shared), C-DESIGN (M-016 PR #100 delivered — now gated on owner), C-WIN-A (#96 merged; #88 draft open).
- **Blocked on owner**: C-DESIGN (#93/#99/#100), C-WIN-A (#88), C-AND-STORE (#97 green — merge decision), C-WIN-B (palette part of #102).
- **Has open work**: C-HOLOO (#104 red — fix), C-WIN-B (split task).
- **STALLED**: C-AND-CUST — no GitHub trace since #94 merge 18:42:35Z 2026-11-29 (~14 h). Standard M-014 resume trigger re-issued this round.

### Logo wiring ownership map (M-015 §3, still operative)
- installer → C-PLAT; Android adaptive launcher + splash → C-AND-STORE (PR #97 green, awaiting owner); customer login → C-AND-CUST (done in #92/#94); window icon + wizard header → C-DESIGN (in #91/#100).

### New task assignments issued this round (owner chat, copy-ready triggers; REVISED ~08:45Z decision-safe — see journal)
1. **C-PLAT**: post-publish verification — read the live `main-latest` body (installer 07:38Z + APK 07:43Z publishes after #107) and confirm each asset bullet keeps its own commit provenance + per-asset version stamp; sanity-check AppUpdateChecker against the live release (exe→installer stamp, apk→APK stamp, no phantom update); report via PR body only if a defect is found; then STOP.
2. **C-HOLOO**: fix #104's failing `Build and test (ubuntu-latest)` + `Tests (windows-latest)`; keep scope unchanged; re-push; merge when green (non-UI, merge-first applies).
3. **C-WIN-A**: finish #88 to ready (keep OPEN, no self-merge — UI per M-016); then next non-UI backlog item, or an ANY-AGENT pair review of today's unreviewed merges (#96/#101/#103–#107).
4. **C-WIN-B**: split #102 — move WCAG light/dark palette into its own PR (kept OPEN for the owner's later review); merge the non-UI remainder (Hub disconnect, cursor pagination, #83 review) when green.
5. **C-AND-STORE**: #97 is green — stays OPEN (owner reviews later); add adaptive launcher/splash rendering evidence (Android 8 + 13) meanwhile.
6. **C-AND-CUST**: RESUME (stalled ~14 h) — standard M-014 trigger; first unmerged item in its section.
7. **C-DESIGN**: #93/#99/#100 stay OPEN untouched (owner reviews later); verify R-019 is filed on `arena/order-15-status` (UNKNOWN this round); non-UI docs only.
8. **PHP-A**: section items merged; next: ANY-AGENT pair review of php #44–#50 (unreviewed burst) or next section item.
9. **PHP-B**: continue section until empty, then STOP (burst #42–#50 already merged).
10. **PY-A / PY-B**: next section item; Q-PYB-01 (token-scope 403) still open.

### Blockers / open questions
- **Deferred owner decisions (no agent is blocked on them)**: merge approval for UI set **#88 / #93 / #99 / #100**, green brand PR **#97**, and the split palette PR from #102. All stay OPEN until the owner reviews; agents proceed on decision-safe defaults.
- `Q-C97-01` PM ruling pending; `Q-PYB-01` token-scope re-probe 403 (invoice #29); `Q-PYA-01`/`Q-PYB-03` owner input (E-74/E-70).
- RESOLVED 2026-11-30: C-PLAT stale-trigger loop (corrected trigger → 5 merges + backlog verification); php #10 reconcile (closed 05:54Z).

### Next actions (ordered)
1. Owner pastes the REVISED decision-safe trigger blocks (11 roles) delivered in chat ~08:45Z — no owner decision is required before or while pasting.
2. C-HOLOO fixes #104; C-WIN-B splits #102.
3. Owner reviews the held PRs whenever ready; manager then issues one-line merge triggers.
4. PO testing: fresh build of `6ed6f6f` — permanent `main-latest` links current (installer 07:38Z, APK 07:43Z).

## Journal (newest first)
### 2026-11-30 ~08:45Z — trigger round REVISED: decision-safe defaults embedded; owner defers PR decisions
- Owner (screenshot of agent sessions; branch icons on C-DESIGN, C-WIN-A, C-WIN-B): "I still cannot decide — rebuild the triggers with your explanations baked in; do not put decision details on me; you must provide the triggers." All 11 trigger blocks re-issued decision-safe: UI/brand PRs (#88/#93/#99/#100, #97, palette part of #102) simply stay OPEN with explicit "owner reviews later — no one waits for that decision" language; #104 fix-and-merge when green; every block ends with an explicit STOP condition so sessions terminate cleanly instead of looping. Owner PR decisions deferred — recorded as non-blocking. Single serial write of this step = this commit.
### 2026-11-30 ~08:20Z — owner round: "all agents stopped and delivered; some PRs not merged" — status audit + new task/trigger round
- Owner reported all agents stopped/delivered and asked why several PRs are unmerged; requested new tasks + per-agent triggers with copy markers, and the live-handoff update. GitHub audit: main `85184b88`/`6ed6f6f` green (CI #1052 + App #596); merged today Kandoo #96/#98/#101/#103/#105/#106/#107, php #38/#40–#50 (+ #10 closed as superseded), invoice #35/#36/#37. Open PRs triaged: GREEN awaiting owner = #97 (brand), #102 (mixed, palette part UI); RED = #104 (ubuntu build+test + windows tests); UI-HELD per M-016 = #88/#93/#99/#100. C-PLAT loop confirmed RESOLVED (5 merges + `32e2387`). C-AND-CUST stalled ~14 h → resume trigger. New per-agent task list + 12 copy-ready triggers delivered in owner chat. This handoff update = the single serial write of this step.
### 2026-11-30 (same day) — PM relay processed (M-016 APPROVED); C-PLAT stale-trigger loop diagnosed
- Owner relayed the PM instruction: execute M-016 now, the PO approved the plan on 2026-11-29; start C-DESIGN on the Setup page PR immediately; PR stays open until explicit owner approval; "answer as R-018" → renumbered R-019 (verified free on `arena/order-15-status`). The relay is not yet a numbered file on main (docs/messages/ ends at M-016, verified) — recorded as owner-relayed until it lands. C-DESIGN trigger re-issued UNBLOCKED in owner chat.
- Owner reported C-PLAT loop: repeated "Something went wrong. Please try again." + "merges but never finishes" across several restarts, using the OLD trigger whose first task (Redact regex bug Q-REVIEW-PR60-2) is already CLOSED (PR #80, merge `2c657773`, 12:50:24Z 2026-11-29; PR #84 `58eb87f6`). Diagnosis: stale-trigger loop — each restart re-runs closed work. Corrected trigger (closed-task guard + first-unmerged-item instruction + M-016 rule) delivered in owner chat for a FRESH C-PLAT session.
### 2026-11-30 round start — M-016 processed; trigger round re-issued; handoff write-connectivity verified
- Processed **M-016** (blob `f2b4497f`, commit `2d9e377`, 19:29:25Z): board fidelity, PM-31 suspended for UI PRs, C-DESIGN §2 gated on owner approval, answer renumbered R-019 (R-018 exists). Re-verified from GitHub: open PRs Kandoo #88 (draft) + #93, php #10; Kandoo main head `2d9e377`; CI green `CI` #989 / `Kandoo App` #556 on `c0ffba9` (STATUS blob `b37fe5fe`); `main-latest` refreshed 18:47/18:53Z. Merged after last snapshot: #91 (+ pair review #95 PASS + drift note), #92, #94 — all before the M-016 ruling timestamp. Full trigger round (11 roles; C-DESIGN gated) delivered to the owner as copy-ready blocks in chat. **The round-start commit (`0ced038`) was also the owner-requested verification that the exec-manager can write the live handoff to `main` (single serial write).**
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