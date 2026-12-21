# KANDOO — EXECUTION HANDOFF (LIVE)

**Purpose:** the continuously-updated executive handoff, maintained on `arena/order-15-status` while `main` writes still require PO approval. Reconcile into the main-branch `docs/EXECUTION-HANDOFF.md` LIVE OVERRIDE as soon as the PO approves a `main` write. The authoritative narrative record for this round is [`docs/messages/R-056.md`](messages/R-056.md) — with no agent session able to push to `arena/bfef2183-kandoo` (PO-confirmed; the active C-HOLOO session is bound to `arena/9188d72c-kandoo`, which does not exist on GitHub), the executive manager applied M-048's exactly-specified one-line fix directly on the PR branch: **commit `1b3ee50a` (no `[skip ci]`), diff exactly +1/−1, blob byte-verified `5b8253c4…`; CI artifacts (check runs + new `AUDIT_DONE`) pending; C-HOLOO re-tasked to independent verification (R-056 §5)**. Previous rounds: [`R-055.md`](messages/R-055.md) (routing root cause), [`R-054.md`](messages/R-054.md), [`R-053.md`](messages/R-053.md), [`R-052.md`](messages/R-052.md), [`R-051.md`](messages/R-051.md), [`R-050.md`](messages/R-050.md).

**Last updated:** 2026-12-21 — round: **M-048 FIX IS ON GITHUB — APPLIED DIRECTLY BY THE EXECUTIVE MANAGER: commit `1b3ee50a4423c8c1d307272082ee45c85fd52add` on `arena/bfef2183-kandoo` (PR #129's head branch), NO `[skip ci]`, `[uint32](-120)` → `[BitConverter]::ToUInt32([BitConverter]::GetBytes([int]-120), 0)` + short comment, diff exactly 1 file +1/−1, source blob `6cb86821…` and pushed blob `5b8253c4…` both hash-verified; REASON: PO confirmed no session is bound to the PR branch and the active session's branch `arena/9188d72c-kandoo` does not exist on GitHub; the helper file and capture lane exist only on this branch; PRECEDENT: the PM's line-ending head `ef54b322` on #177. PENDING: CI check runs + the capture lane's new evidence (`docs/evidence/1b3ee50/diagnostics/capture-output.txt`, new `AUDIT_DONE` line, `-120` exception expected gone) → acceptance in the next R file, mechanical, R-052 §4. C-HOLOO re-tasked: independent verification of `1b3ee50a` vs M-048 + confirmation comment on #129 (R-056 §5, boxed).**

---

## Live snapshot (all values manager-verified from GitHub; rows marked "carried" quote earlier reads and were NOT re-verified this round)

| lane | state (exact) |
|---|---|
| Kandoo `main` | (carried from R-052) tip `de057bffb2326074379fbf32fcc2cbd9c35fae97` — "PM log 2026-12-20: #177 red read, merges #176 #178 #179"; carries M-047 v2 + **M-048** (blob `1ecc07a1…`, unchanged) + the merged M-047 Tasks 1/2/4 |
| M-047 round (carried) | Tasks 1/2/4 MERGED by the PM (2026-12-20: #176 → `e7e9d976`, #178 → `4c74f887` after `a8d05134`, #179 → `c3fcd7ee`); **#177** held at the PM's line-ending head `ef54b322` — `App tests + Windows + Android` FAILED in both lanes (jobs [156290417502](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50650397348/job/156290417502) / [156290401872](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50650391954/job/156290401872)), 14 jobs success → read the failure lines before any merge decision |
| **M-048 round — fix applied by the manager at `1b3ee50a`; CI artifacts PENDING** | `arena/bfef2183-kandoo` head **`1b3ee50a4423c8c1d307272082ee45c85fd52add`** (2026-12-21T10:09:29Z, author `majid-ghanbari-dost`, no `[skip ci]`): exactly 1 file `scripts/AuditScreens.helpers.ps1` +1/−1 — `Send-AuditScroll` now passes `[BitConverter]::ToUInt32([BitConverter]::GetBytes([int]-120), 0)` (DWORD pattern 4294967176) with an inline M-048 comment; pushed blob `5b8253c4…` hash-verified against a fresh clone of source blob `6cb86821…`. PR #129 head now = `1b3ee50a…`. Routing context: `arena/9188d72c-kandoo` (the only session the agent can push to) does not exist on GitHub; no session is bound to the PR branch (PO-confirmed). Expected next: check runs on `1b3ee50a…`, evidence auto-commit `docs/evidence/1b3ee50/diagnostics/`, NEW `AUDIT_DONE screens=… failures=…` line, `-120` exception gone. Acceptance mechanical (R-052 §4) in the next R file. |
| #129 (C-HOLOO) | open, head `1b3ee50a…`; merge gate unchanged: only after the NEW `AUDIT_DONE` evidence shows the `-120` exception gone; re-verify the head immediately before merging; reconcile the two seeder fixes (`a4908b8` on main via #178 vs the PM's `bf371dd4` on #129) at merge time |
| #175 / #177 order (carried) | #175 (PM draft) @ `f16a48c7` on `pm/po-fixed-content-column`, base stale vs the tip — "not approved for merge" stands; #175 first, then the stacked #177, only after #177's failure lines are read and a green head exists |
| PHP / PY lanes | idle; `kandoo-cloud-php` carries no M-048 surface |

## Current round ledger (fix applied by the manager; CI pending; agent re-tasked to verification)

1. ✅ M-047: all four tasks delivered; Tasks 1/2/4 MERGED by the PM (2026-12-20); Task 3 (#177) held at `ef54b322`, App lane red (carried).
2. ✅ **M-048 code change: ON GitHub at `1b3ee50a` — applied by the executive manager after the PO-confirmed routing deadlock (R-055 root cause + R-056 §2-§3); diff byte-verified +1/−1; scope guards intact.**
3. ⏳ **M-048 acceptance (mechanical, R-052 §4): waiting for CI on `1b3ee50a…` — all check runs' URLs/results + the NEW `AUDIT_DONE screens=… failures=…` line from `docs/evidence/1b3ee50/diagnostics/capture-output.txt` with the `-120` exception gone → the next R file accepts (or reports honestly if it still fails).**
4. ⏳ C-HOLOO: re-tasked to independent verification of `1b3ee50a` vs M-048 + confirmation comment on #129 (R-056 §5); no push, no merge.
5. ⏳ PM merge order (R-053 §4 = R-052 §5): read #177's failure lines at `ef54b322` → **#175 → #177** (green head required) → **#129** (only after M-048's evidence lands; seeder reconciliation at merge time).
6. ⏳ Rulings owed (PM/PO, carried): (i) the display-code→grant lookup endpoint; (ii) local-format phone 400-vs-500; (iii) the seeder-fix reconciliation at #129 merge time.

## Standing reminders

- Agents never merge; the PM merges one PR at a time at an exact all-green head, then re-verifies survivors on the new tip.
- `main` writes require PO approval (standing rule).
- #129's gate and thresholds are untouchable.
- A delivery exists only as GitHub artifacts (head, check runs, evidence); a claim in chat — however fast — is not a delivery until the push lands.
- **Session routing (R-055 §4):** hand every agent trigger to the Arena session whose announcement names the TARGET branch; a branch name typed inside the message does not re-bind a session.
- **Manager fallback for mechanical fixes (R-056 §3):** when no agent session can reach the branch a task must land on, the executive manager may apply an exactly-specified one-line mechanical fix directly — source hash-verified against the live blob, diff verified minimal, full disclosure in the commit message (precedent: `ef54b322` on #177; `1b3ee50a` on #129). Judgement-level work stays with the agents.
- **Trigger format (PO directive, 2026-12-21):** every ONE trigger handed to an agent is delivered ONLY as a single fenced code block — verbatim trigger text, nothing paraphrased inside the block, so the copy affordance is visible above it; prose-only triggers are retired. The standing C-HOLOO verification trigger lives boxed in R-056 §5.
- After the PO approves a full `main` reconciliation: fold this file into `docs/EXECUTION-HANDOFF.md` (LIVE OVERRIDE) on `main` and journal the rounds in `docs/LIVE-HANDOFF.md`.
