# TASKS/C-HOLOO — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Working repo and paths
- Repo: `majid-ghanbari-dost/Kandoo`.
- Paths you own (PM-32, unchanged): Holoo connector, shadow store, capture path integration (C-93 and follow-ups).
- Wiring into `src/Kandoo.Hub*` goes through a PR to C-PLAT's branch per Decision 39, never a direct commit.
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your section **C-HOLOO** in `docs/BACKLOG.md` on `main`, top to bottom:
1. Phase 2 of C-93: incremental sync and shadow store tables, schema-version detection.
2. Import of recent invoices into the review queue with provenance; unverified stock marking.
3. Consent screen text and the setting for the read-only connection (position per UX spec, ask if unresolved).

## Context
- Phase 1 merged (PR #24, 2026-11-27T08:37Z): fingerprint-gated delta sync `HolooIncrementalSync.cs`, durable `SqliteHolooShadowStore` + consent records, real-H1-6 `HolooMapper`; Decisions 37-39 record the lane's standing choices.
- The capture-folder → review-item bridge exists (`Kandoo.Capture`, Decision 39); Holoo live stays OUT of MVP-1 (support role for D1).

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, and waits for the PO to merge (never self-merge — PO directive 2026-11-29).
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **Merge policy** (PO directive 2026-11-29; supersedes the old PM-31 self-merge: open the PR green with the PM-33 description — task, head SHA, run URL, one-line result — and WAIT; ONLY the PO merges; green CI alone is not merge permission; still merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
