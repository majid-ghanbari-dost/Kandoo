# TASKS/C-AND-CUST — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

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

## Dispatch round 4 — M-032 §2 parity rows (2026-12-08 → merged same day)
- Row 5 Logo evidence (M-028 §1 parity) → PR #136 (merged). Header brand mark on every
  customer screen incl. the detail header (later PO order wins over the old board-fidelity
  call; documented in the XAML comment). Pixel evidence per frame: `logo_mark`/`logo_evidence`
  manifest fields + `CUST_LOGO_EVIDENCE`/`CUST_LOGO_MARK_MISSING` job-log lines (capture step
  is continue-on-error by workflow design; the SOURCE contract fails the build via
  `M028CustomerLogoEvidenceTests`). Brand matcher = #FE8002± family from
  `assets/brand/kandoo-logo-128.png` (excludes the CS.Honey token family).
- Row 6 Contrast gate (M-026 §2 / M-030 §1–§2 parity) → PR #137 (merged).
  `CustomerTokenContrastGateTests` = failing-build full-matrix gate (22 CS palette pairs +
  OTP literal/ladder pairs + nav-tab pairs, drift-pinned); matrix min 5.58:1 today —
  preventive. Fixed the one rendered gap: disabled nav tab dim moved to the icon only
  (M-030 §2 label rule).
- Row 8 Hub-connection wording (M-025 §4 parity) → PR #138 (merged). Ruled Persian sentence +
  retry + «کپی گزارش خطا» on all customer connection states; technical detail only in
  `CustomerErrorReport.Build(...)` (clipboard); labels verbatim from `HubServiceMessages`;
  `CustomerConnectionWordingTests` guards (no Latin/digits/«هاب»/ports/tokens on screen).
- R-028 row 3 (Products customer cell): **n/a** — the customer app has no products surface
  (M-028 §2 "wherever it has the same screen").
- Decisions 115–117. Q-M028-PHONE parked items untouched (Hub endpoints still missing).
