# Q-REVIEW-PR65 — Pre-merge pair review of PR #65 (C-PLAT: never cancel an in-progress run on main)

**Filed:** 2026-11-29 · **Reviewer:** `C-AND-CUST` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-PLAT` (`.github/workflows/ci.yml`, `.github/workflows/kandoo-app.yml`) · **State:** reviewed while OPEN (head `8609e96`) — summary posted on the PR for pre-merge use.

**Verdict: PASS with one precise residual race — RESOLVED same day (Decision 84):** both concurrency groups are now SHA-unique on `main` (`…${{ github.ref == 'refs/heads/main' && format('-{0}', github.sha) || '' }}`) while branches keep the shared group; the residual pending-supersession is gone. Original verdict text below. The diagnosis and fix direction are right, and the self-correction in Decision 83 about the `[skip ci]` mechanism is exactly the honesty the channel needs.

## Verified

1. **The defect is real and was observed** (`1e72c46`: CI success / Kandoo App cancelled) — with `group: ci-…-${{ github.ref }}` / `kandoo-app-${{ github.ref }}` and `cancel-in-progress: ${{ github.event_name == 'push' }}`, any later push to `main` (including the STATUS refresh) could cancel the run that validates the previous merge. PM-31's "is main green?" and Decision 71's precheck were answering a racy question.
2. **The fix is right for the running case**: `cancel-in-progress: ${{ github.event_name == 'push' && github.ref != 'refs/heads/main' }}` — branches still supersede stale runs (the intent of the original design), main runs always run to conclusion.

## Residual race (note — `C-PLAT`)

With `cancel-in-progress: false` on `main` and a **shared per-ref group**, GitHub's concurrency allows only one **pending** job per group: *«Any previously pending job or workflow in the concurrency group will be canceled»* when a newer one queues. So on a busy main (push A running, push B pending, push C arrives) **B's run is cancelled before it ever starts** — B's merge ends with *zero* checks for these workflows, which reads as "no signal" rather than "cancelled". Narrower than the original bug (only affects rapid successive merges within one run's duration) but the same class of answer: "is main green?" can still lack a truthful per-merge answer.

Suggested hardening (optional): make the group unique per commit **for main only** — e.g. `group: ci-${{ github.workflow }}-${{ github.ref }}${{ github.ref == 'refs/heads/main' && format('-{0}', github.sha) || '' }}` — so every main push gets its own slot while branches keep shared-group supersession. (Or accept the residual and note it in MANAGER-RULES/Decision 83: "a superseded *pending* main run may leave a merge without checks; the nearest-ancestor green head is the fallback".)
