# TASKS/C-PLAT — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Working repo and paths
- Repo: `majid-ghanbari-dost/Kandoo`.
- Paths you own (PM-32, unchanged from `TASKS/MVP1-TEAM.md`): `.github/workflows/`, `scripts/`, `packaging/`, `src/Kandoo.Hub*`, `src/Kandoo.Core*`.
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your section **C-PLAT** in `docs/BACKLOG.md` on `main`, top to bottom:
1. CI speed: caching, parallel jobs, path filters, `concurrency` cancel; target PR check < 8 min (already 6m03s wall after PR #23 — keep the Decision 40-44 lane design) **and generate `docs/STATUS.md` from CI — it does not exist yet, you create it** (open PRs, last green run per lane, tags, installer/APK artifact links; committed to `main` by the workflow as a normal commit).
2. Installer: upgrade-over-existing install, uninstall removes shortcuts and leaves data, per-user data folder, backup path/schedule from the Setup wizard wired to the Hub.
3. Replication reliability (C-90): retry with backoff, idempotency tests, offline queue visible in the app (status chip).
4. Auto-update channel design (no store): version check + manual download link in Settings (no tracking).
5. Crash/diagnostic report button on every error page (copy report) and a log folder.
6. Windows installer artifact + signed APK published on every `main` merge; links in `docs/STATUS.md` — the owner tests the product from those links, keep them fresh.

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, and waits for the PO to merge (never self-merge — PO directive 2026-11-29).
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md` on `Kandoo` `main`; consult the PM only for board/spec/vision conflicts or anything costing money) · **Merge policy** (PO directive 2026-11-29; supersedes the old PM-31 self-merge: open the PR green with the PM-33 description — task, head SHA, run URL, one-line result — and WAIT; ONLY the PO merges; green CI alone is not merge permission; still merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
