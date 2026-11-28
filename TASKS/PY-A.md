# TASKS/PY-A — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Working repo and paths
- Working repo: `majid-ghanbari-dost/Kandoo-Digital-Invoice` (your code and CI live here).
- Governance docs (`docs/BACKLOG.md`, `TASKS/*`, rules, `docs/questions/`, `docs/decisions-made.md`) live on `main` of `majid-ghanbari-dost/Kandoo` — read and write them there.
- Paths you own (PM-32, unchanged): E-74 sample build + re-score, E-70, E-73, capture robustness.
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your items in the **PY-A / PY-B** section of `docs/BACKLOG.md` on `main` of `Kandoo`:
1. **E-74 re-score on BOTH rasters — your first item, not yet on `main`:** invoice-34 holdout labels untouched per Decision 27; the lane's synthetic sample `samples/real-layout-fictional/lane-synthetic-01/` (Decision 30 / MANAGER RULING 3, PR #16) is the second raster. Gate: EXTRACTED-but-wrong = 0.
2. E-70 onboarding from first invoices with operator confirmation.
3. E-73 capture robustness; capture folder → review item.

## Context
- PR #16 (E-70–E-74 first round + the synthetic sample) merged 2026-11-27T12:13Z; the both-raster re-score has NOT landed on `main` yet.

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, and waits for the PO to merge (never self-merge — PO directive 2026-11-29).
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md` on `main` of `Kandoo`; consult the PM only for board/spec/vision conflicts or anything costing money) · **Merge policy** (PO directive 2026-11-29; supersedes the old PM-31 self-merge: open the PR green with the PM-33 description — task, head SHA, run URL, one-line result — and WAIT; ONLY the PO merges; green CI alone is not merge permission; still merge `origin/main` into your branch first; never force-push; fix a red `main` of your working repo first) · **PM-32** (ONE owner per path) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every generated artifact clearly marked synthetic/fictional, never presented as a real scan).
