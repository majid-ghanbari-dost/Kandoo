# PM HANDS-ON STATUS (written by the PM, 2026-12-13)

Why this file: `docs/LIVE-HANDOFF.md` is the execution manager's long chronology (about 100 KB, updated by the manager and by a scheduled job); the PM's tools can only replace a whole file, so the PM does not edit it. This file is the PM's own short, current record for the manager, the agents and any new PM chat. The full memory is in the private repository Kandoo-Memory: `18_PM_HANDS_ON_MODE.md`, `17_PO_DEFECT_REGISTER.md`, `04_STATUS.md`, `NEW_CHAT_PROMPT.md`.

## Rules in force (PO ruling 2026-12-11/12, PM-D-7/PM-D-8; `docs/pm-log/2026-12-12-pm-hands-on.md`)
- The PM implements the PO's test defects PO-01..PO-12 himself, in independent PRs. The manager and agents are NOT given these defects (`docs/messages/M-041.md` is superseded; do not trigger it). Their own open PRs (#141, #143, #127, #140, #129, #88) stay with them (M-040).
- NO PR is merged and nothing else enters `main` (except docs like this file) without the PO's explicit approval. All PRs stay open.
- "Done" is declared only after CI is green on the exact head AND the behaviour or picture has been seen. Green CI alone is reported as "implemented, CI green, not verified at run time".

## PM pull requests (heads and CI as verified from GitHub on 2026-12-13; every check run success or skipped)
| PR | Scope | Head |
|---|---|---|
| #148 | PO-09 owner session renewal (HTTP 401 after one hour) | `8d6695ff6605df99070532d441c1b6b0c6ed916c` |
| #149 | PO-02 rail tab on first click, PO-03 back + theme toggle at the left end of one top bar | `91ae15328ccb2e3d9e340c1b45f0cec260c029aa` |
| #150 | PO-01 Products page contrast | `1fdcfdacf052b8aa9cce353fe652e6a5ab74fc6f` |
| #151 | PO-01/08/12 Devices page contrast, guide card, no technical HUB wording | `99478caa71742e1f45c7541d8c7c180ea09d38a0` |
| #152 | PO-01/05 setup wizard stepper repaint, Windows folder picker for the backup path | `2cc3d4eb34f3f7b27f5ac56afc5aa4e18bc07436` |
| #153 | PO-01 Accounting page contrast | `08f99570886b661319b421ac32f774067d81ab75` |
| #154 | PO-01/06 Customers page contrast, detail card stacked below 1500 px | `81f56d88b3d5aa4f1ede76fce393458902a178c6` |

Branches without a PR (the PM's connector can only show the PO a form): `fix/po-07-group-popover` (`7588c1c5`) and `fix/po-10-group-dropdowns` (`4c664fd4`, cut from `fix/po-01-products-contrast`, so its PR must use that branch as base until #150 merges). CI has not run on them.

## What is NOT verified (and why)
The PM cannot run the app, read CI job logs or take screenshots; the CI evidence job is skipped on PR heads. So: no rendered picture exists for any PM change, no run-time test of the session renewal (PO-09), of the placement of the group box (PO-07) or of the dropdown scrolling and selection (PO-10). Source-pinned tests and pure-logic tests are green; they are not UI tests.

## Open work (in order)
1. PRs for PO-07 and PO-10; read their CI; fix red.
2. PO-12 in the setup wizard ("هاب" wording and an English error with session_token) and `DeviceRow.PersianLevelDisplay`.
3. PO-01 for the pages not yet reviewed (product create/edit code, invoices list, settings, receivables, returns, review queue, main page); extend the `PO01ThemeGate*Tests`.
4. PO-04 (code signing) is the PO's decision and a release dependency only; options are in `docs/CODE-SIGNING.md` and the register.
