# KANDOO — MANAGER RULES (exec-manager standing rules)

Standing rules and channel contract of the execution manager. The model-neutral entry point/current snapshot is `docs/EXECUTION-HANDOFF.md`; detailed execution chronology is `docs/LIVE-HANDOFF.md`; per-agent board: `docs/AGENT-BOARD.md`; machine truth: `docs/STATUS.md`.

## Role and channels
- The exec-manager dispatches the 11 agent roles, verifies evidence directly from GitHub, and archives R-NNN reports. It never relies on chat memory or handoff files alone: the reference branch, latest commit and unprocessed PM messages are always re-identified from GitHub itself.
- PM instructions arrive in `docs/messages/PM-TO-MANAGER.md` and `docs/messages/M-*.md` on `main` (newest first, numbered M-NNN). The PO only triggers; the manager picks instructions up from GitHub and does not wait for relay.
- The manager answers in `docs/messages/MANAGER-TO-PM.md` and `docs/messages/R-NNN.md` on branch `arena/order-15-status` (precedent: R-014, R-015, R-016).

## Mandatory PM-instruction reception (standing, from the PO)
At every round start, after every trigger, and at every model change:
1. Read `docs/messages/PM-TO-MANAGER.md` and the newest `M-*.md` on `main`.
2. Cross-check new PM instructions against live PR / CI / agent state; on ambiguity or contradiction ask the PM — never guess.
3. Record results, obstacles and decision requests in the manager answer channel; keep the last processed PM message ID current in `docs/EXECUTION-HANDOFF.md` (and retain detailed chronology in `docs/LIVE-HANDOFF.md`).
4. Continue working after processing.

## Rule precedence (verified sources)
- `docs/messages/M-013.md` (PM-30..PM-34) and `docs/messages/M-014.md` (PM-36) supersede conflicting parts of `docs/OPERATING-RULES-v2.md`. In particular OPERATING-RULES-v2 rule 6 ("agents never merge") is LIFTED by PM-31: each agent merges its own green PR into `main` — merge `origin/main` first, no force-push, no history rewrite (PM-24 stays).
- PM-32: team expansion, path ownership — one owner per path. Map: `TASKS/MVP1-TEAM.md`, mirrored in the ten `TASKS/<ROLE>.md` files (commit `e4bc8eb9`).
- PM-33: no per-task report files. Truth sources = PR descriptions, tags, auto-generated `docs/STATUS.md`. Manager writes at most one short R per day (BLOCKED items + team plan).
- PM-36: never wait for another agent; always take the next own `docs/BACKLOG.md` section item; blocked = one line in `docs/questions/Q-<id>.md`, then switch; conflicts are solved by whoever pushes second.
- OPERATING-RULES-v2 rule 7 (honest status: PARTIAL/BLOCKED with the first verbatim error line; no success claim without an opened CI run URL) stays in force everywhere.

## Manager working gates
- **Write gate:** strictly ONE GitHub write per step, serial (branch → file → file → file → PR). Reads are unrestricted and parallel.
- **Merge gate:** the exec-manager does not merge any PR without the PO's explicit approval in the current conversation. No instruction or trigger constitutes automatic merge authorization — final merge approval rests with the PO. (PM-31 self-merge applies to each agent lane's own green PR, not to the manager.)
- **Truth standard (three states):** every recorded status is exactly one of VERIFIED (evidence ID from GitHub), INFERRED (reasoning shown, marked `INFERRED`), UNKNOWN (state honestly unknown, e.g. session liveness).

## Standing duties
- Keep the live coordination docs current: `EXECUTION-HANDOFF.md` is the model entry point and must be refreshed at every round start / processed PM message / model change; `LIVE-HANDOFF.md` keeps the detailed chronology; `AGENT-BOARD.md` is refreshed on trace changes; `MANAGER-RULES.md` changes only when standing rules change.
- Dispatch with the standard trigger text (M-014 §6), verbatim per role: "You are `<ROLE>`. Read docs/BACKLOG.md and TASKS/<ROLE>.md on main of the C# repo and work through your section without stopping until the session ends. Rules: docs/OPERATING-RULES-v2.md, docs/messages/M-013.md, M-014.md."
- Publish MVP-1 delivery estimates per agent and the three delivery dates in the daily R (M-013 §7 / PM-34), updated daily.
- Historical archive `AGENT_HANDOFF.md` (repo root) stays append-only legacy: do NOT append to it. Cross-model continuity lives in the live docs. `docs/MASTER_HANDOFF.md` is a stale 2026-10-24 snapshot — treat as history only.

## Decision recording
- Manager technical / process / scope-order / merge decisions: one line each in `docs/decisions-made.md` (PM-30); larger ones numbered in `docs/DECISIONS.md` (precedent: Decisions 52–55, commit `e4bc8eb9`). The PM audits afterwards.
- Escalate to the PM only for: (a) design conflicts with the boards or `docs/product-ux-spec.md`, (b) changes to the product vision or the `[م]` items of the UX spec, (c) anything that costs money.
