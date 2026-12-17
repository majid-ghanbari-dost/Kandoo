# KANDOO — EXECUTION HANDOFF (LIVE)

**Purpose:** the continuously-updated executive handoff, maintained on `arena/order-15-status` while the M-044 freeze forbids `main` writes without PO approval. Reconcile into the main-branch `docs/EXECUTION-HANDOFF.md` LIVE OVERRIDE as soon as the PO approves a `main` write. The authoritative narrative record for this round is [`docs/messages/R-047.md`](messages/R-047.md) (main record + addendum 1 + addendum 2 + addendum 3).

**Last updated:** 2026-12-17 ~15:40 Tehran (≈12:10Z) — round: M-044 corrective delivery VERIFIED GREEN (C-WIN-A head `c56c8cf`); the exact merge head is handed to the PM.

---

## Live snapshot (all values manager-verified from GitHub this round)

| lane | state (exact) |
|---|---|
| Kandoo `main` | `1a35d90d8d0206f43b3873d818c7bc2488b0db1e` — FROZEN by M-044 ("no change on main without PO approval"); last movement = PM merge of #170 (`c8a94155`, 2026-12-16) + STATUS refreshes |
| **M-044 / C-WIN-A delivery** | PR **#173** (draft) head `c56c8cf0d728535b476f260910e1650379e97e22` on `arena/a4e39810-kandoo` — 6 commits = #172's four (`4b6ca3a8`, `dd6dc8d3`, `94f29d2e`, `afdc441d`) + M-044 test update `eada36513` + corrective normalization `c56c8cf`; superset of #172; 8 files, +368/−103; `mergeable_state=clean` |
| #173 CI | **ALL GREEN on the exact head** — 24 check runs: 22 success + 2 skipped (Stage-2 evidence captures, path filter by design), zero failures (CI-lane runs 50039461000 / 50039471933; App-lane runs 50039461263 / 50039472048); the formerly red `App tests + Windows + Android` passes 621/621 incl. the corrected §8 test and both new 401 tests |
| Previous single red — RESOLVED | the CRLF/LF mechanical defect at `M028WindowsProductSectionsTests.cs:377/378` is fixed by exactly the ordered one-line normalization (in-memory `Replace("\r\n", "\n")`; needle byte-identical, nothing weakened) — R-047 addendum 3 A3.1/A3.2; failure→pass attributable to that delta alone |
| #172 (original) | UNTOUCHED at `afdc441d70fcdcbdf0d846555dd0dc5008c7624c` on `pm/po-groups-panel`; to be closed as superseded by the PM right after the #173 merge, with the file+line evidence comment |
| #129 (C-HOLOO) | HOLD unchanged — diagnostics head `8e60327a`, step 17 honestly red; awaiting the PM/PO-authorized diagnostic round (R-047 §2.1 boundary + one-line fixes) |
| PHP lane | `kandoo-cloud-php` main still `457e38e5`; **#56 open and READY at `2937c221` (4/4 green)** — the PM's outstanding merge from R-047 §5 |
| PY lane | idle; main `d303694c` (#43/#44 merged); no open PRs |

## Current round ledger (M-044)

1. Instruction `docs/messages/M-044.md` read on `pm/m-044-order` (blob `8f3885cca1931c50a9fcc98a6190b8bd816c1723`) and executed: ONE trigger for ONE agent (C-WIN-A) dispatched on PR #172 scope — addendum 1.
2. C-WIN-A delivered: PR #173 draft `eada36513` — items 2+3 of M-044 verified correct with NO assertion weakened; both new 401 tests green — addendum 2 (A2.3/A2.4).
3. Item 4 was blocked by the mechanical red; ONE corrective trigger was dispatched (A2.9) and **EXECUTED**: C-WIN-A pushed `c56c8cf` — exactly one file +1/−1, the §8 assertion input normalized in memory, needle byte-identical; every check run green (addendum 3 A3.1/A3.2).
4. **DONE this round:** the final M-044 item-5 fields are appended (addendum 3 A3.2) and the exact merge head `c56c8cf0d728535b476f260910e1650379e97e22` is handed to the PM; the PM trigger was delivered to the PO in chat (Persian table + single copyable block). Landing path = A2.8 option A (merge #173, close #172 superseded with evidence).
5. Post-merge (PM+PO): verify the real installer opens and the real 401 recovery works on the PO's machine — CI cannot prove either (M-044 Limits).

## Standing reminders

- Agents never merge; the PM merges one PR at a time at an exact all-green head, then re-verifies survivors on the new tip.
- The PM's two outstanding merges: Kandoo #173 at `c56c8cf` (this round's hand-off) and PHP #56 at `2937c221`.
- #129 stays HOLD until step 17 is green including `AUDIT_SETUP_NO_FINISH`; the gate and thresholds are untouchable.
- After the PO approves a `main` write: reconcile this file into `docs/EXECUTION-HANDOFF.md` (LIVE OVERRIDE) on `main`, journal the round in `docs/LIVE-HANDOFF.md`, and clear the queued-note in R-047.