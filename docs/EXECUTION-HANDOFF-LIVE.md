# KANDOO — EXECUTION HANDOFF (LIVE)

**Purpose:** the continuously-updated executive handoff, maintained on `arena/order-15-status` while `main` writes still require PO approval. Reconcile into the main-branch `docs/EXECUTION-HANDOFF.md` LIVE OVERRIDE as soon as the PO approves a `main` write. The authoritative narrative record for this round is [`docs/messages/R-049.md`](messages/R-049.md) — M-047 dispatched (four tasks, four agents) and the M-045 exception quote transcribed; the previous round's record remains [`docs/messages/R-048.md`](messages/R-048.md) (M-045 delivery ledger + the M-046 merge gate).

**Last updated:** 2026-12-19 — round: **M-047 DISPATCHED (four tasks → four agents) + the M-045 closure quote transcribed** — four scoped M-files loaded on `pm/m-047-c-win-b` / `pm/m-047-c-plat` / `pm/m-047-c-and-store` / `pm/m-047-c-design` (R-049 §3); four Persian triggers handed to the PO in chat (R-049 §4; C-DESIGN's gated on Tasks 1+3 heads); the PM advanced M-047 on `main` mid-round (D-22 connectivity design) and the C-AND-STORE file was reloaded from the v2 text; the merged line produced the FIRST captured Hub crash — `System.InvalidOperationException: Issued or retired invoice content is immutable.` (R-049 §5) — closing R-048 §7 item 4.

---

## Live snapshot (all values manager-verified from GitHub this round)

| lane | state (exact) |
|---|---|
| Kandoo `main` | tip `9845ede5534515b79480efb5eed6507e5dc1eee0` — carries **M-047 v2** (blob `ab3d90094df9f6e765fdbe1c721710577b5fcf3e`; v1 blob `280500e4…` superseded by the mid-round advance `9845ede5` "M-047: add connectivity design (D-22) to Task 3"); tasks 1/2/4 byte-identical across both versions |
| **M-047 round — DISPATCHED** | four scoped files loaded (one task per agent): **C-WIN-B** `pm/m-047-c-win-b` @ `c36d8b93` (blob `d408f856…`) — Task 1, rebuild `CreateInvoicePage`; **C-PLAT** `pm/m-047-c-plat` @ `e3fa93ed` (blob `b911d673…`) — Task 2, Hub 500 reproduce + fix (fact base carries the 46eea75 crash evidence); **C-AND-STORE** `pm/m-047-c-and-store` @ `de3cf030` (blob `67f6f449…`, v2 RELOAD) — Task 3 Phone-Pair + D-22, WORK branch = PR #175 head `f16a48c7` (stacked PR, base `pm/po-fixed-content-column`); **C-DESIGN** `pm/m-047-c-design` @ `9b9c7ab2` (blob `af9d66dd…`) — Task 4, check-don't-build, gated on Tasks 1+3 heads, docs-only PR (`docs/reports/M-047-design-check.md`) |
| Honest boundaries (in the task files) | Task 3: the Hub has NO display-code→grant lookup endpoint (verified across the complete endpoint map) — the agent reports the gap, does NOT touch `src/Kandoo.Hub/**`; and the sync/outbox types must NOT be wired into `CreateInvoicePage` or shared screens this round (C-WIN-B owns the invoice screen). Task 1: the روش تسویه radios render per board, NOT wired (the Hub requires an integer amount per payment) |
| M-045 round — CLOSED + quote in hand | **#174 MERGED** into `main` 2026-12-19T05:49:14Z via `82565bc` at exact head `eba7a50e` (M-046 step 1 ✓); **M-046 step 2 HELD** (merge #129) per pm-log `2824eca`; **#129 open** @ `edf4f883d91b0dbcf5bfdafa0284fb64f15ed22a` — CI evidence commit for run `50450913425` (316 additions, all `docs/evidence/46eea75/diagnostics/`): the FIRST captured Hub crash `System.InvalidOperationException: Issued or retired invoice content is immutable.` at `Invoice.EnsureMutable()` (Invoice.cs:229) ← `ChangeCustomer` (108) ← `DemoDataSeeder.SeedCustomersAndInvoices()` (216) ← `Seed()` (36) ← `Program.<Main>` (239), plus 8 × `exit_code=3762504530` (`0xE0434352`) in two retry batches — transcribed in R-049 §5 |
| PR #175 (PM draft) | open @ `f16a48c7f6894c3e80a308c507af49a99b396d2f` on `pm/po-fixed-content-column`, base `main@91bc66f` — "Fixed content column and Android first-run layout"; carries the Android first-run role selection; **Task 3's mandated work base — the PM merges #175 first, then C-AND-STORE's stacked PR** |
| Kandoo-Memory | `22_CONNECTIVITY_AND_SYNC.md` @ `6ed9dbbb…` read this round — the PO's D-22 connectivity decisions (LOCAL + OUTBOX for MVP-1, relay designed-not-built, offline draft-only, Hub-wins conflicts, stable Hub identity + re-discovery) — feeds M-047 Task 3 |
| PHP / PY lanes | idle; not re-verified this round (no M-047 scope touches them) — R-048 §2 remains the last verified state |

## Current round ledger (M-047 dispatch → delivery)

1. ✅ `docs/messages/M-047.md` read ONLY on `main` and executed: four tasks → four agents; scoped files loaded on the four `pm/m-047-*` branches (R-049 §3); the PM's mid-round advance (`9845ede5`) handled — C-AND-STORE reloaded from v2, Tasks 1/2/4 byte-identical.
2. ✅ Four triggers handed to the PO in chat (Persian; C-DESIGN's gated on Tasks 1+3 heads) — R-049 §4.
3. ✅ M-045 exception quote transcribed (R-049 §5) — R-048 §6.3 step 3 / §7 item 4 CLOSED.
4. ⏳ PO relays the triggers; agents deliver (one PR per task, ONE non-[skip ci] head, wait for every check run).
5. ⏳ Manager verifies each delivery from GitHub (heads, check-run sets, changed files) and appends the delivery ledger to R-049; hands the PM the exact heads.
6. ⏳ PM: merge **#129** (M-046 step 2, held) at its verified head `edf4f883`; then M-047's merge order after delivery verification (#175 first, then C-AND-STORE's stacked PR; agents never merge).
7. ⏳ PM decision owed: the immutability defect's fix path beyond M-047 Task 2's named matrix, if the reproduction proves the startup crash and the in-request 500 distinct.

## Standing reminders

- Agents never merge; the PM merges one PR at a time at an exact all-green head, then re-verifies survivors on the new tip.
- `main` writes require PO approval (standing rule).
- #129's gate and thresholds are untouchable.
- After the PO approves a full `main` reconciliation: fold this file into `docs/EXECUTION-HANDOFF.md` (LIVE OVERRIDE) on `main` and journal the rounds in `docs/LIVE-HANDOFF.md`.
