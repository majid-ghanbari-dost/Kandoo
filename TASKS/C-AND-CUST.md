# TASKS/C-AND-CUST — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Active dispatch — M-049 (loaded by the exec-manager, 2026-12-22 ~08:30Z)

**Read `docs/messages/M-049.md` on main first — it is the authoritative task text; this block only records its live state and your role. This dispatch is Task 4 of M-049 (customer and both modes), as written.**

- **Item 1 — customer login error (PO screen 11):** the login screen shows «در حال حاضر ارتباط با سرور ممکن نیست». State in the report **which URL the customer app calls and whether any server for it exists today** (check your lane's config seams — `kandoo.customer-config.json`, Decisions 46/47, the PHP Cloud contract). If none exists: the wording must say **«سرویس کندو هنوز در دسترس نیست»** (NOT a generic connection error) and the code box must not look failed.
- **Item 2 — mode «هردو» (PO screen 12):** the bottom bar has «فاکتورها / فروشگاه‌ها / نقش‌ها» and no visible way to go to the store side. Add a clear entry to the store workspace and back, **visible on every screen of that mode**, and say where it is in the report. The search box must be a real labelled field, with the line **«ورود مشتری لازم است.»** shown as a button to log in, not as dead text.
- **Item 3 — theme and contrast gate:** the SAME gate as M-049 Task 2 items 2–3 for ALL customer pages — one theme source for page, top bar, status banner and bottom tabs (re-applied on page appearing and on theme switch), and `UiColorContrast` over every customer page and every chip/label/bar in BOTH themes as a failing test (ratio ≥ 4.5 body text, ≥ 3 large); list the pages covered in the report.
- **Lane mechanics:** fresh `arena/<agent-name>/<task>` branch off current `main` per TASKS conventions; merge `origin/main` into the working branch first; never force-push; PM-31 self-merge of your own green PR applies.
- **Report (M-049, verbatim requirement):** per task — head SHA, every check run with URL and result, and for UI items the CI evidence path; state which items were NOT done (including the exact URL called by the customer app and the server answer). Post per PM-33 (PR description + ONE comment; no per-task report files). Blocked → ONE line in `docs/questions/Q-<id>.md`, then the next independent item (PM-36).
- **Stop condition:** after the M-049 report, this dispatch is done — return to the ordered standing work below (PM-36).

## Working repo and paths
- Repo: `majid-ghanbari-dost/Kandoo`.
- Paths you own (PM-32, unchanged): customer mode + customer screens (C-92, C-97 customer boards), role switch.
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your section **C-AND-CUST** in `docs/BACKLOG.md` on `main`, top to bottom:
1. OTP login (P-31 contract), invoices per store, detail, locked/empty/new-invoice states, role switch.
2. Device remembered, logout, session expiry handling, error copy per the board `Customer-Locked`.
3. Link the customer app to the local PHP Cloud in the demo profile (LAN URL setting).

## Verification — M-031 §2 customer-phone pins on `main` (2026-12-07, evidence)

Verified on `main` as of the dispatch round 2 check (main head `f5b972b`; last code
merge `58af9f3` = PR #134; every commit after it is docs-only `[skip ci]`, so the code
state below IS the current main state):

- **Pin source at `origin/main`:** `tests/Kandoo.App.Tests/CustomerBackNavigationTests.cs`
  carries the ruled-behavior suite: `Back_on_home_root_leaves_the_app`,
  `Back_on_home_over_a_modal_closes_to_its_parent_instead` (system-back override,
  `OnBackButtonPressed`), `Back_target_is_the_parent_page_below_the_sub_page`
  (parent-based detail back, `GoBackToParentAsync`), `Unsaved_prompt_only_when_the_form_has_edits`
  + `Unsaved_prompt_copy_is_the_ruled_wording` (unsaved-changes guard, `confirmLeave`
  seam + «تغییرات ذخیره‌نشده دارید»/«ماندن»/«خروج بدون ذخیره»), and
  `Customer_Phone_Screens_Wire_The_Ruled_Behaviors` (source pins: the three page
  overrides, `RestoreListStateAsync`/`_selectedInvoiceId`/`_pendingScrollY` state
  restore, `confirmLeave: ConfirmLeaveAsync` wiring).
- **Green runs on `58af9f3`** (the exact SHA containing those tests):
  «App tests + Windows + Android» success —
  https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/47829188744/job/146663281151
  (this step runs `dotnet test tests/Kandoo.App.Tests` and FAILS on any failing test —
  demonstrated by the earlier red runs 47817147770/47818139635 which failed on exactly
  one test each); «Tests (windows-latest)» success —
  https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/47829188765/job/146664108653;
  «Windows app and screenshots» success (12-frame capture) —
  https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/47829188765/job/146665154482.
- **LIVE OVERRIDE contradiction resolved:** the note claiming "the App-lane red class
  persists on every main push" is stale — the last App-workflow runs on main are green
  (`47823381059` on `c7c7c59`, `47829188744` on `58af9f3`, both success). The fix
  branch `arena/app-lane-compile-fix-897` @ `e57f50f2` keeps only the superseded
  `e57f50f` style-shadow fix (renamed local styles); main instead consumes the shared
  DesignTokens keys (merged #131, `9799f6d`) and is green without the branch.

## Context
- PR #26 (P-31 OTP login, invoices per store, invoice detail, role switch) merged 2026-11-27T10:59Z; Decisions 45-50 record your lane's standing choices.
- Q-C97-01 interim stands until the PM rules: v2 board governs shared chrome (bottom-nav middle tab «فروشگاه‌ها», disabled) — Decision 45.
- Live-leg gate `KANDOO_CLOUD_E2E_STRICT=1` against the real PHP Cloud is the D3 gate (Decision 46); demo override lives in `kandoo.customer-config.json` (Decision 47); customer detail display policy per Decision 48.

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, merges.
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **PM-31** (merge your OWN green PRs into `main`; merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).

## T-001 (order-15, M-037 §2.2 via M-038, 2026-12-09)
- Customer-app items of the R-028 §2 parity table listed in `docs/evidence/73de894e/README.md`
  + the PR comment. Row 3 (product identity + digit-tag/barcode lists on invoice line rows)
  implemented in this PR (`M028CustomerProductRowTests`); rows 5/6/8 already landed on main
  via #136/#137/#138 (2026-12-08) with their own evidence names. Agents never merge (M-038 §3).