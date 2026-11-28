# KANDOO — LIVE HANDOFF

The single live reference a NEW exec-manager model reads to continue from exactly this point (PO directive 2026-11-29). Read `docs/MANAGER-RULES.md` first, then this file, then `docs/AGENT-BOARD.md`, then the PM messages on `main`, then reconcile with live PRs/CI — and continue without repeating completed work.

**Accuracy standard (PO directive §5):** VERIFIED = evidence link attached (SHA / PR / CI run); REPORTED = claimed by an agent or manager, not independently checked; PENDING = needs verification, test, or a PO decision. Never record estimated progress as done.

**Last updated:** 2026-11-28T18:33Z (2026-11-28 late evening, Asia/Tehran) — exec-manager executing the PO directives of 2026-11-29.

## 1. PM messages
- **Last PM order: M-014** (`docs/messages/M-014.md` @ `main` — PM-36 standing never-idle dispatch) — PROCESSED; answered as **R-016** (`docs/messages/R-016.md` @ `arena/order-15-status`, commit `72289ac3`).
- **Last processed message ID: M-014. Unprocessed PM messages: none** (checked 2026-11-28T18:33Z: `docs/messages/` on `main` holds M-007..M-011, M-013, M-014; `PM-TO-MANAGER.md` newest entry = M-012, answered earlier; no M-015 yet).
- Open questions awaiting PM/owner routing: `docs/questions/Q-C97-01.md` (bottom-nav middle tab «فروشگاه‌ها» vs «خرید (به‌زودی)»; interim per Decision 45; non-blocking), `docs/questions/Q-C93-01.md` (C-HOLOO `[؟]` Setup-vs-Settings placement of the read-only Holoo connection), `docs/questions/Q-C-AND-STORE-01.md` (4 concrete bugs from the ANY-AGENT pair review of PR #34), `docs/questions/Q-C96-01.md`, and PHP-repo `Q-P34-02` (PHP-B asks the C# side to accept the throttle vectors).
- **PO directives in force (2026-11-29, chat):** (a) mandatory PM-message receipt at every activity turn / after every trigger / on model change; (b) live handoff system — this file + `docs/MANAGER-RULES.md` + `docs/AGENT-BOARD.md`; absolute limits: PO = final decision-maker, **NO PR merge without the PO's explicit approval, green CI alone is not merge permission**, no architecture/migration/risky change without Technical Challenge + PO approval. Being executed on branch `arena/order-15-live-handoff` (PR to `main` opened, NOT merged — the PO merges).

## 2. Branches (at update time — `main` moves fast tonight; re-read before acting)
| Branch | Head | Meaning |
|---|---|---|
| `Kandoo` `main` | `1bb17cb0` 2026-11-28T18:10:17Z (STATUS refresh on the #39 merge `83387e9`) | product + governance; live lanes are merging tonight |
| `arena/order-15-status` | `72289ac3` (R-016) + R-017 this wave | exec-manager reports = official response channel |
| `arena/order-15-live-handoff` | this branch's head | live-handoff docs + merge-policy alignment; PR → `main` awaiting PO |
| `arena/e6d1972f-kandoo` | `ae5f0ae9` | Kandoo PR #40 head (C-PLAT ③, open) |
| `arena/1cbb38ef-kandoo-cloud-php` | `3ea92e07` | PHP PR #10 head (PHP-A, open) |
- Housekeeping: `arena/order-15-handoff` (created 2026-11-28T16:28Z, empty, stale base) is SUPERSEDED by `arena/order-15-live-handoff` and can be deleted.

## 3. Pull requests
- **Open:** `Kandoo` #40 C-PLAT ③ replication retry/backoff + sync chip + STATUS.md hardening (head `ae5f0ae9`, updated 18:31:57Z; checks state: verify on the PR page) · `kandoo-cloud-php` #10 PHP-A P-36 mobile receipt fidelity + print test (head `3ea92e07`, updated 16:45:28Z). Live list: `docs/STATUS.md`.
- **Merged 2026-11-28 evening** (all VERIFIED; merged under the rules in force at each session start = PM-31 self-merge, BEFORE the PO's new limits could reach those sessions; PR #37's body even says "PM-31: self-merge after green"): `Kandoo` #29 C-WIN-A Setup demo-only manager code + background startup (`45d5fba`, 16:16:41Z; green runs 46163609432/46163614917; PR body PARTIAL — backup step, C-99, screenshots outstanding) · #30 C-AND-STORE offline catalog cache + banner (`ebbe1af`, 16:24:08Z) · #31 C-PLAT STATUS.md generator (`615c891c`, 16:23:20Z) · #32 C-HOLOO C-93 Phase 2 + ANY-AGENT batch (`c09b8199`, 17:15:36Z; ledger +56-58) · #35 C-WIN-B BACKLOG items 1-5 (`6cb069cd`, 17:30:57Z; ledger +62-63) · #36 ANY-AGENT customer test hardening + pair review of PR #34 + RUN-LOCAL (`380ab869`, 17:31:05Z) · #38 C-PLAT ② installer data folder / upgrade-over-existing / uninstall keeps data (`eb3445b6`, 18:00:21Z; ledger block) · #37 ANY-AGENT customer hardening round 2 (`9c6410c8`, 18:02:57Z; green runs 46171407525/46171407539) · #39 docs renumber installer decisions 56-61 → 64-69 (`83387e9`, 18:09:21Z). PHP: #7 PHP-A local-kit MariaDB launcher (16:10:57Z) · #9 PHP-A P-32 admin v2 (16:14:27Z) · #12 PHP-B Q-P34-02 (16:51:52Z) · #13 PHP-B handoff record + tag decision (16:59:01Z). Python: #19 PY-B E-72 cross-lane acceptance record (`dbf0dfd9`, 17:09:39Z).
- **Direct-to-`main` commits in `Kandoo-Digital-Invoice`** (no merge commit visible; mechanism REPORTED, commits themselves VERIFIED): `0817cc9b` E-71 per-layout numbers (16:31:01Z), `a6fdc22e` E-75 composition accounting (16:39:25Z), `da966410` E-75 bundle trim + workflow change (16:54:10Z) — under the PO merge policy this pattern must stop; flagged in R-017.
- **Earlier merges since R-015** (audit: R-016 §4): `Kandoo` #22-#28, PHP #3/#5/#6, Python #16/#17. Closed unmerged (housekeeping): Python #1 (Decision 55), `Kandoo` #18/#19 (Decision 51).

## 4. CI
- `Kandoo` CI last green run [#638](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/46164287177) head `45d5fba` (16:22Z) — installer artifact 86.2 MB; `Kandoo App` last green [#258](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/46138346771) head `e31b72d` — signed APK 33.2 MB; newer main runs in flight (the Status page regenerates after each main CI run; `New-StatusPage.ps1` hardening in #40).
- PR #37 evidence: runs [46171407525](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/46171407525) + [46171407539](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/46171407539) green. PR #29 evidence: [CI](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/46163609432) + [app](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/46163614917) green incl. Windows tests + installer smoke.
- PHP main green at `3aa5478`/`50e663a`/`5e2c94b` (REPORTED via PHP-B handoff record commit `0f950d40`).
- `docs/STATUS.md` is the only status document (PM-33 / Decision 36).

## 5. Agents — details in `docs/AGENT-BOARD.md`
Traces tonight: C-PLAT, C-WIN-B, C-HOLOO, PHP-A, PHP-B, PY-B + the ANY-AGENT pool lane (PRs #36/#37). Recent-but-unconfirmed: C-WIN-A (last trace 16:16:41Z), C-AND-STORE (16:24:08Z). No trace since 2026-11-27: PY-A. BLOCKED: none. Decision ledger ends at **69** (evidence: renumber commit `520f9415` — C-AND-CUST 56-58, C-HOLOO 59-61, C-WIN-B 62-63, C-PLAT installer 64-69).

## 6. Outstanding work
- C-WIN-A: Setup wizard item 1 PARTIAL — backup path/schedule step, C-99 `GET /v1/stores/{id}/invoices` (Q-C98-03=A), screenshot comparison outstanding; group 1 stays PARTIAL until the full wizard (Q-C98-02=B).
- C-AND-STORE: 4 concrete bugs filed against it (`docs/questions/Q-C-AND-STORE-01.md`) — pair-review findings, unassigned.
- Cross-lane: PHP-B `Q-P34-02` needs the C# side's accept/disagree/decline on the throttle vectors; C-HOLOO `Q-C93-01` needs a placement ruling.
- PY-A: E-74 BOTH-raster re-score (item 1) still not on `main`; holdout invoice-34 labels untouchable (Decision 27); lane synthetic sample = second raster (Decision 30).
- Governance: merge-policy alignment (this PR: MANAGER-RULES + AGENT-BOARD + README + 10 × `TASKS/<ROLE>.md`) awaits the PO's merge; PM-owned texts still citing PM-31 self-merge (`docs/messages/M-013.md` §2, `docs/BACKLOG.md` header) are flagged to the PM in R-017 for an M-015 line; the manager's adoption lines will be appended to `docs/decisions-made.md` as Decisions 70-72 UNDER PM-30 right after the PO merges (ledger is hot tonight — EOF-append collision avoided by deferring).

## 7. Decisions awaiting the PO
- Merge approval of the handoff PR (`arena/order-15-live-handoff` → `main`).
- Merge approval of `Kandoo` #40 (C-PLAT ③) and PHP #10 (PHP-A) once green — and every future PR (PO merge policy).
- Nothing else pending.

## 8. EXACTLY next
1. PO: review + merge the handoff PR BEFORE pasting further triggers, so new sessions read the corrected `TASKS/<ROLE>.md` merge rule; then approve/decline #40 and PHP #10 when green.
2. PM: R-017 asks — one M-015 line lifting self-merge everywhere (M-013 §2 + BACKLOG header are PM-owned); rulings on Q-C97-01 and Q-C93-01; routing note for Q-P34-02 and Q-C-AND-STORE-01.
3. Next exec-manager model: work the receipt protocol (MANAGER-RULES §3), append the deferred ledger lines, keep this file + AGENT-BOARD fresh after every merge/block/major CI event, watch tonight's active lanes wind down.

## 9. Maintenance
Owner of this file: the exec-manager. Update on: new/processed PM order; agent mission change; PR created/merged with PO approval; major CI fail/success; mission completed/blocked; major decision; before session end/model change; re-check at least every 30 minutes during active work (GitHub access permitting). Keep updates small — no report substitutes real execution (PO directive final principle).
