# TASKS/C-PLAT — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## C-PLAT OPEN ITEMS

**EMPTY.** The section is complete (see the two verified section-state notes in `docs/BACKLOG.md`); the last item — the release verification that PR #110 paused — passed on 2026-11-30 and needed no fix, so nothing is carried here. Re-verified this round against the live `main-latest` release and `docs/STATUS.md` at green head `22d214c`:

- **Provenance and per-asset stamps** — exactly two bullets, each holding its own `version=` and its own `from main at <sha>`: `Kandoo-Setup-x64.exe` 1.1.0.1066 (CI run #1066, `16ba289`), `kandoo-app-android-release.apk` 1.1.0.606 (Kandoo App run #606, `16ba289`). Independent run counters, nothing on a loose line.
- **`STATUS.md` ↔ release** — the permanent links, asset sizes and the 09:35/09:39 upload times match the live asset set; the "Test the product now" artifacts are the same two runs (#1066/#606, both green at `16ba289`).
- **Version-comparison invariant** (pure `AppUpdateChecker` logic fed the live release JSON): installer stamp → `1.1.0.1066`, APK stamp → `1.1.0.606`; an install at its own run reports «این نسخه به‌روز است.» on both platforms, one run behind reports «نسخه جدید … موجود است.», and a pre-#110 `1.1.0` install correctly reports the update (the one upgrade the owner must do by hand).
- **Limit of that check, recorded honestly:** the built assets are not reachable from an agent sandbox (release-asset and artifact blob hosts refuse the connection, CI logs are empty via the API), so the *stamp inside the shipped binary* is verified from the build inputs (`-p:ApplicationDisplayVersion`/`ApplicationVersion` → `AppInfo.Current.VersionString`) and the tests that pin the shape, not from reading the binary. A run whose published stamp and self-reported version diverge means a build path was missed.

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
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, merges.
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md` on `Kandoo` `main`; consult the PM only for board/spec/vision conflicts or anything costing money) · **PM-31** (merge your OWN green PRs into `main`; merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
