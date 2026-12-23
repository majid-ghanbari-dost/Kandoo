# TASKS/C-PLAT — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Active dispatch — M-049 (loaded by the exec-manager, 2026-12-23 ~10:05Z)

**Read `docs/messages/M-049.md` on main first — it is the authoritative task text; this block only records its live state and your role. Your dispatch is Task 2 of M-049, as written.**

- **Task 2 — resolve the printed pairing code on the Hub (verbatim M-049):** the phone «اتصال به فروشگاه» screen asks the user to type a printed short code, but the Hub cannot resolve it (`HubDisplayCodeGrantResolver` returns CapabilityMissing). Add the Hub endpoint that resolves the printed pairing code to the grant (same security as the QR grant: single use, expiry, store-bound) plus tests, and show that code on the Windows «دستگاه‌ها» page if it is not shown there.
- **Context (live GitHub, 2026-12-23):** PR #177 («Android Phone-Pair + local sync foundation (M-047 Task 3 v2)») open on `arena/d5ea6cf9-kandoo` @ `ef54b322149796e5391049ee63eece493120c7ba` records this exact blocker in its body: "The current Hub has no display-code→grant lookup endpoint. A short typed code is only a truncated nonce, while the existing consume API requires pairing_id + the full nonce." Your endpoint removes that blocker for the pairing flow.
- **Scope notes:** (a) the Windows «دستگاه‌ها» page touch is explicitly PM-ordered in M-049 — keep it minimal: show the printed code only where it is not already shown; (b) same security as the QR grant — single use, expiry, store-bound — nothing weaker; (c) tests required (M-049, verbatim: "plus tests").
- **Deliverable:** one PR from a fresh `arena/<agent-name>/<task>` branch off current `origin/main` (or the paste-generated `arena/<hash>-<repo>`); non-`[skip ci]` head; one `docs/evidence/<sha>` directory only if evidence is produced.
- **Report (M-049, verbatim requirement):** the route and the contract; per task: head SHA, every check run with URL and result; state which items were NOT done. Post per PM-33 (PR description + ONE comment; no per-task report files). Blocked → ONE line in `docs/questions/Q-<id>.md`, then the next independent item (PM-36).
- **Merging:** agents never merge this round (M-038 §3 discipline; merge order #175 → #177 → #129 stands per R-059 §6) — open the PR, report, and stop; the PM merges on green CI of the exact head. Never force-push.
- **Stop condition:** after the M-049 Task-2 report, this dispatch is done — return to the standing assignment below (PM-36).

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
