# TASKS/C-AND-STORE — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Active dispatch — M-049 (loaded by the exec-manager, 2026-12-22 ~08:30Z)

**Read `docs/messages/M-049.md` on main first — it is the authoritative task text; this block only records its live state and your role. This dispatch is Tasks 1, 2 and 3 of M-049, as written.**

- **Task 1 — PR #177 is red (BLOCKING, do this first).** Live state verified 2026-12-22 from GitHub: PR #177 («Android Phone-Pair + local sync foundation (M-047 Task 3 v2)») open, branch `arena/d5ea6cf9-kandoo`, head `ef54b322149796e5391049ee63eece493120c7ba`, base `pm/po-fixed-content-column` @ `f16a48c7` (PR #175, draft). The job **«App tests + Windows + Android» FAILS on every run** — newest: run [50650397348](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50650397348) (job 156290417502, failure) and run [50650391954](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50650391954) (job 156290401872, failure); earlier runs 50617158400 / 50617153320 (per M-049). All other jobs on the newest head runs (50650397371 / 50650392086) are success or skipped — verified from all 24 check runs; **the same job is GREEN on the base PR #175's head `f16a48c7`** (runs 50449587972 job 155664431780 and 50395005947 job 155482629795, all-success), so the failure is caused by #177's own diff (6 files, +696). **Read the job log, name the failing step and the first test/compile error VERBATIM, fix it on that branch. Constraints (verbatim M-049): no assertion may be removed or weakened; no `src/` change beyond what the failure needs.**
- **Task 2 — store phone, first screen after choosing «فروشگاه» (7 items, as written):** (1) first render of the Review tab and the pairing screen must be **Fill width from the first frame** in both themes (thin narrow right column, PO screens 1–3; correct only after switching tabs and back; cause = content centred with a maximum width and sized to its content) + **add a source-pinned test**; (2) `KandooTopBar` follows the theme on EVERY phone page and at once (PO saw a cream bar over a dark page on Products, screens 8/9, and a dark bar over a light page): one theme source for page, top bar, status banner and bottom tabs; re-applied on page appearing and on theme switch; (3) **dark-mode contrast gate**: run `UiColorContrast` over EVERY phone page and every chip/label/bar in BOTH themes as a **failing test** (ratio ≥ 4.5 body text, ≥ 3 large); list the pages covered in the report; the filter chip «قیمت ناقص» (cream on cream) and active/inactive tab labels (PO screens 4, 8) are the named instances — this class of defect must not return; (4) issue-invoice screen: wrap the toggle row text «خاموش: مشتری شماره…» (cut at the screen edge, PO screen 7); (5) store-facing wording: replace the technical words in the banner «اتصال به Hub فروشگاه در دسترس نیست» and the More-menu text «پس از در دسترس بودن API هاب» with «کامپیوتر مرکزی فروشگاه» wording (PO12 rule), pinned with the existing technical-words test; (6) **PM ruling**: rename the second tab «فاکتور» to «فاکتور جدید» (it creates an invoice; the list of issued invoices stays under «بیشتر ← فاکتورها»); under the title of the Review page add one line: «فاکتورهایی که سیستم در آن‌ها مطمئن نبود و قبل از صدور باید بررسی شوند.»; (7) launcher icon: the PO sees a solid black background behind the golden hexagon — make the foreground the transparent golden hexagon (as in the Windows app) and the adaptive-icon background the brand cream, not black; check `Resources/AppIcon` background colour and the monochrome layer; report the file and the colour you set.
- **Task 3 — RULING, store mode roles (record in docs, no big build now):** MVP: phone «فروشگاه» = store OPERATOR only, paired to the Windows central system. LATER (must stay in the plan): inside store mode the user chooses a role — store manager or operator. Do not hard-code «operator» in new code: read the level from `PhonePairingRecord.OperatorLevel`.
- **Lane mechanics:** Task 1 belongs on `arena/d5ea6cf9-kandoo` (PR #177). Tasks 2–3 may ride the same branch/PR or a fresh `arena/<agent-name>/<task>` branch — your PM-30 call; keep PRs small and focused; merge `origin/main` into the working branch first; never force-push; PM-31 self-merge of your own green PR applies.
- **Report (M-049, verbatim requirement):** per task — head SHA, every check run with URL and result, and for UI items the CI evidence path; state which items were NOT done. Post per PM-33 (PR description + ONE comment; no per-task report files). Blocked → ONE line in `docs/questions/Q-<id>.md`, then the next independent item (PM-36).
- **Stop condition:** after the M-049 report, this dispatch is done — return to the ordered standing work below (PM-36).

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
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **PM-31** (merge your OWN green PRs into `main`; merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).