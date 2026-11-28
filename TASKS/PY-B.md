# TASKS/PY-B — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Working repo and paths
- Working repo: `majid-ghanbari-dost/Kandoo-Digital-Invoice` (your code and CI live here).
- Governance docs (`docs/BACKLOG.md`, `TASKS/*`, rules, `docs/questions/`, `docs/decisions-made.md`) live on `main` of `majid-ghanbari-dost/Kandoo` — read and write them there.
- Paths you own (PM-32, unchanged): E-72 vectors, E-71 layouts, E-75.
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your items in the **PY-A / PY-B** section of `docs/BACKLOG.md` on `main` of `Kandoo`:
1. E-72 vectors accepted by C# and PHP — the flat-root round 3 per Decision 29 already merged (PR #17); drive the cross-lane acceptance to a recorded verdict (acceptance evidence in `docs/vectors/` + one decision line; the frozen C# `CanonicalInvoiceConsumer.cs` is NOT changed).
2. E-71 per-layout numbers.
3. E-75 bundle size/startup (stretch).

## Context
- PRs #17 (E-72 r3 flat-root vectors + E-71 synthetic second/third layouts) merged 2026-11-27T08:19Z; PR #16 (PY-A, E-70–E-74) merged 2026-11-27T12:13Z.

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, and waits for the PO to merge (never self-merge — PO directive 2026-11-29).
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md` on `main` of `Kandoo`; consult the PM only for board/spec/vision conflicts or anything costing money) · **Merge policy** (PO directive 2026-11-29; supersedes the old PM-31 self-merge: open the PR green with the PM-33 description — task, head SHA, run URL, one-line result — and WAIT; ONLY the PO merges; green CI alone is not merge permission; still merge `origin/main` into your branch first; never force-push; fix a red `main` of your working repo first) · **PM-32** (ONE owner per path) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every generated artifact clearly marked synthetic/fictional, never presented as a real scan).
