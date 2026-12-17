# KANDOO — EXECUTION HANDOFF (LIVE)

**Purpose:** the continuously-updated executive handoff, maintained on `arena/order-15-status` while the M-044 freeze forbids `main` writes without PO approval. Reconcile into the main-branch `docs/EXECUTION-HANDOFF.md` LIVE OVERRIDE as soon as the PO approves a `main` write. The authoritative narrative record for this round is [`docs/messages/R-047.md`](messages/R-047.md) (main record + addendum 1 + addendum 2).

**Last updated:** 2026-12-17 ~14:30 Tehran (≈11:00Z) — round: M-044 delivery verification (C-WIN-A returned).

---

## Live snapshot (all values manager-verified from GitHub this round)

| lane | state (exact) |
|---|---|
| Kandoo `main` | `1a35d90d8d0206f43b3873d818c7bc2488b0db1e` — FROZEN by M-044 ("no change on main without PO approval"); last movement = PM merge of #170 (`c8a94155`, 2026-12-16) + STATUS refreshes |
| **M-044 / C-WIN-A delivery** | PR **#173** (draft) head `eada365131d50f427e87dc62fd5958910947fcaf` on `arena/a4e39810-kandoo` — superset of #172 (4 shared commits + 1 test-fix commit); 8 files, +368/−103 |
| #173 CI | **11/12 check types success** on the exact head (Changed paths, Design evidence, Render boards, Build+test ubuntu, Build windows, Hub publish+smokes, Tests windows, Windows app and screenshots, Installer, Installer smoke; Stage-2 skipped). **1 red:** `App tests + Windows + Android` — single failing test `M028WindowsProductSectionsTests.Section8_TheProductsPageCarriesTheGroupManagementSurface`, 620/621 |
| Root cause of the red | manager-proven mechanical: the agent's new assertion at `M028WindowsProductSectionsTests.cs:377` is the suite's FIRST multi-line `Assert.Contains`; LF needle vs CRLF materialization on the windows-latest checkout (byte-exact replay of all 36 §8 assertions passes on the LF blobs; the only other `\n`-needle in 90 test files is a DoesNotContain; `.gitattributes` E-11 `-text` rule is the in-repo precedent). NOT a behaviour regression |
| #172 (original) | UNTOUCHED at `afdc441d70fcdcbdf0d846555dd0dc5008c7624c` on `pm/po-groups-panel`; superseded-by-#173 candidate (PM closes after merge, with evidence) |
| #129 (C-HOLOO) | HOLD unchanged — diagnostics head `8e60327a`, step 17 honestly red; awaiting the PM/PO-authorized diagnostic round (R-047 §2.1 boundary + one-line fixes) |
| PHP lane | `kandoo-cloud-php` main still `457e38e5`; **#56 open and READY at `2937c221` (4/4 green)** — the PM's outstanding merge from R-047 §5 |
| PY lane | idle; main `d303694c` (#43/#44 merged); no open PRs |

## Current round ledger (M-044)

1. Instruction `docs/messages/M-044.md` read on `pm/m-044-order` (blob `8f3885cca1931c50a9fcc98a6190b8bd816c1723`) and executed: ONE trigger for ONE agent (C-WIN-A) dispatched on PR #172 scope — addendum 1.
2. C-WIN-A delivered: PR #173 draft `eada36513` — items 2+3 of M-044 verified correct with NO assertion weakened; both new 401 tests green — addendum 2 (A2.3/A2.4).
3. Item 4 blocked by the mechanical red — **ONE corrective trigger dispatched to C-WIN-A (same branch/PR): normalize CRLF→LF in memory before the §8 asserts, needles byte-identical, nothing else touched, no `.github` change, no merge, ONE fresh non-`[skip ci]` head, wait for every check run.**
4. On green: manager appends the final M-044 item-5 fields to R-047 and hands the PM the exact merge head. Landing path options in R-047 A2.8 (A recommended: merge #173, close #172 superseded with evidence).
5. Post-merge (PM+PO): verify the real installer opens and the real 401 recovery works on the PO's machine — CI cannot prove either (M-044 Limits).

## Standing reminders

- Agents never merge; the PM merges one PR at a time at an exact all-green head, then re-verifies survivors on the new tip.
- #129 stays HOLD until step 17 is green including `AUDIT_SETUP_NO_FINISH`; the gate and thresholds are untouchable.
- The PM's outstanding non-Kandoo move: merge PHP #56 at `2937c221`.
- After the PO approves a `main` write: reconcile this file into `docs/EXECUTION-HANDOFF.md` (LIVE OVERRIDE) on `main` and delete the queued-note in R-047.
