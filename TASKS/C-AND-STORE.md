# TASKS/C-AND-STORE — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Active dispatch — M-049 (RELOADED by the exec-manager, 2026-12-23 ~10:05Z; supersedes the 2026-12-22 08:28Z three-task block)

**Read `docs/messages/M-049.md` on main first — it is the authoritative task text; this block only records its live state and your role. The PM REDUCED M-049 on 2026-12-22T12:55:35Z (commit `eb1275dd`, current blob `bda0347c`) to TWO team tasks: "the Android UI fixes of the PO device test are done by the PM himself, PR `pm/android-ui-round1`". The three-task block loaded here on 2026-12-22 08:28Z (commit `ba881628`) is SUPERSEDED. Your dispatch is Task 1 of M-049 only, as written.**

- **SUPERSEDED — do NOT do:** the Android UI fixes of the PO device test (the old Task 2, the 7-item «فروشگاه» first-screen pass, and the old Task 3, the store-mode roles ruling) are the PM's own work on PR `pm/android-ui-round1` (M-049 title, verbatim). Do not implement, re-open, or duplicate any of those items.
- **Task 1 — PR #177 is red (BLOCKING, the whole dispatch).** Live state re-verified 2026-12-23 from GitHub: PR #177 («Android Phone-Pair + local sync foundation (M-047 Task 3 v2)») open, branch `arena/d5ea6cf9-kandoo`, head `ef54b322149796e5391049ee63eece493120c7ba`, base `pm/po-fixed-content-column` @ `f16a48c7` (PR #175, draft), `mergeable_state: unstable`. The job **«App tests + Windows + Android» FAILS on every run** — newest runs [50650397348](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50650397348) and [50650391954](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50650391954); earlier 50617158400 / 50617153320 (per M-049); all other jobs are green and the base #175 is green. The PM cannot read job logs. **Read the job log, name the failing step and the first error line, fix it on that branch. Constraints (verbatim M-049): no assertion may be removed or weakened; no `src/` change beyond what the failure needs.**
- **Report (M-049, verbatim requirement):** the first error line VERBATIM + the new run URLs; per task: head SHA, every check run with URL and result; state which items were NOT done. Post per PM-33 (PR description + ONE comment on #177; no per-task report files). Blocked → ONE line in `docs/questions/Q-<id>.md`, then the next independent item (PM-36).
- **Merging:** agents never merge this round (M-038 §3 discipline; merge order #175 → #177 → #129 stands per R-059 §6) — push the fix on `arena/d5ea6cf9-kandoo`, report, and stop; the PM merges on green CI of the exact head. Never force-push.
- **Stop condition:** after the M-049 Task-1 report, this dispatch is done — return to the ordered standing work below (PM-36).

## Working repo and paths
- Repo: `majid-ghanbari-dost/Kandoo`.
- Paths you own (PM-32, unchanged): Android store phone screens + the Android project surface for store mode (C-91, C-97 store boards), APK pipeline (coordinate with C-PLAT).
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your section **C-AND-STORE** in `docs/BACKLOG.md` on `main`, top to bottom:
1. Pairing over LAN, product list/create, invoice issue, review queue, invoices list (boards `Phone-*-v2`).
2. Offline-first sync and a clear offline banner; J8-friendly performance (list virtualization).
3. Signed APK pipeline and in-app version string; measure cold start on CI where possible and report numbers.
4. Remaining v1 phone boards rebuilt in v2: Customers, Return, Accounting, More.

## Context
- PR #27 (store pairing flow improvement) merged 2026-11-27T12:05Z.
- The Android 10 emulator CI job is DELETED (Decisions 34/40) — emulator-free tests only; the PO's Galaxy J8 is the device acceptance.

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, merges.
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **PM-31** (merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
