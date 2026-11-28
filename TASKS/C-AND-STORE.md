# TASKS/C-AND-STORE — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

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
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, and waits for the PO to merge (never self-merge — PO directive 2026-11-29).
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **Merge policy** (PO directive 2026-11-29; supersedes the old PM-31 self-merge: open the PR green with the PM-33 description — task, head SHA, run URL, one-line result — and WAIT; ONLY the PO merges; green CI alone is not merge permission; still merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
