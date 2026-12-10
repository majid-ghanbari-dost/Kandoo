# C-DESIGN — Visual System Owner

**Role:** C-DESIGN (created by M-015 §1)
**Priority:** Highest priority for Windows and Android UI
**Owner:** Visual system owner

## Bootstrap Complete
- [x] Read docs/LIVE-HANDOFF.md
- [x] Read docs/MANAGER-RULES.md
- [x] Read docs/messages/M-015.md
- [x] Read docs/design/UI-QUALITY-SPEC.md
- [x] Created TASKS/C-DESIGN.md

## Current Status
- **Branch:** arena/ae34a30a-kandoo (round 10 — M-030 §2/§4 + M-031 §1) — PR #128
- **Base Commit:** 872a4fde1e1be75d2c3d37114b7c5174b8f12b64 (main)
- **Status:** active

### Round 9 — M-026 §2 contrast + M-028 §1 logo (PR #128)
- [x] M-026 §2 dark/light contrast: every text token pair ≥ 4.5:1 in both themes (min measured
      5.58:1 = DarkMuted on dark surfaces); token-pair unit tests gate the build
      (`DesignTokenContrastTests`, `M026ThemeTextContrastTests`); custom-field value box moved to
      the theme field style. Evidence: installed-build captures `docs/evidence/474d669/`
      (full screen set, both themes) pixel-sampled by `tools/pixel_sample.py` — every dark
      capture 99.9–100% ink nav with light tokens at antialiasing level; run 47666247449.
- [x] Pre-existing main damage the evidence job exposed (never run since bd77b4f): HubPorts
      `IsListening` abandoned timed-out connects (SocketException 995 unobserved-exception spam);
      HubSupervisor killed a live still-warming Hub at budget expiry (now one grace extension);
      wizard cached a faulted setup task (verify could never truly retry → now restarts);
      setup path adopted a Hub whose bootstrap-proof environment it could not verify
      (503 UNAVAILABLE, then 403 INVALID on every retry) → `EnsureStartedWithCurrentProof`
      evicts + restarts with the current proof, and the wizard reuses the saved proof.
- [x] M-028 §1 logo everywhere: golden-hexagon owner mark (assets/brand/, id `kandoo_logo`) in
      the sidebar header in an LTR-pinned [logo][«کندو»] row (rail on every page = logo on every
      page), on the Setup page (48 px, pre-existing, now pinned), and in the phone app header
      (34×34 per Phone-Review-v2 board, left of the title). Evidence: `SidebarHeader-{theme}.png`
      crop in the stage-2 screenshot index; pixel tool asserts honey presence in the crop.
      Tests: `M028LogoEverywhereTests` pin all three placements + order + board measure.
- [x] C-DESIGN reviewer duty (M-018 §2): reviewed #127 (M-021 switch — matches), #121 (customer
      dark mode — pairs re-measured 6.60–17.18:1, matches), #118 (M-026 §1 flow + M-027 §3
      Settings strings — matches; flagged HubPorts overlap with #128, second merger rebases).
- [x] Stage-2 evidence run for the M-028 §1 head `0dd88cb` (run 47773740427, SUCCESS):
      `docs/evidence/0dd88cb/SidebarHeader-{light,dark}.png` in the screenshot index
      (manifest.json captions), honey pixel-verified at 8.61% in both themes; PR #128 body updated.

### Round 10 — Mission 5: M-030 §2/§4 + M-031 §1 (PR #128, head cd7905c, CI 23✓/1 skip, CLEAN)
- [x] M-030 §2 stepper/tab labels both themes: active = primary text; done + upcoming = secondary
      ramp (MutedDeep #5A4630 light 8.43:1 / DarkMutedDeep #CDBC9F dark 9.50:1, both ≥ 4.5:1),
      applied to wizard captions + StepCaptionStyle token + every nav/tab label pair (rail
      NavLabelStyle; customer board nav — its #8C7B5E gray at 4.11:1 superseded by M-030 §2 over
      M-016). Gate: Stepper_Caption_Pairs_Meet_M030_2_In_Both_Themes. Evidence: SetupStep2-{t}.png.
- [x] M-030 §4 centred container: StoreSidebarHelper.ApplyContentContainer centres every rail
      page's content — 960 px forms/Home, 1180 px lists/tables, ≥ 40 px clear of sidebar/window
      edge, shrinks in narrow windows. Home = «فاکتورهای منتظر تأیید» + «عملیات سریع» BoardCard
      cards; empty pending state = logo + one short line. Gates: ContentContainer_M030_…,
      HomePage_M030_…. Evidence: Home-{t}.png, MainMin/BelowMin/Max-{t}.png.
- [x] M-031 §1 back control (replaces M-030 §3): tab-shaped button inside the frame — cream fill,
      ink «بازگشت ←» 15.44:1, 40 px — at the container-left corner of the title row (last column of
      the RTL header grid; toggles one step in), hidden on Home/sections; KandooTopBar integration
      descends into ScrollView content so every store page picks it up; shared for page owners.
      Gate: BackTab_M031_IsCreamTabAtLeftCornerOfTitleRow. Evidence: Back-{t}.png.
- [x] Merge origin/main e3a6ff9 (b1d2bf4): main's own convergent fixes win on overlap (dark
      review-badge ink #2B1D0E 7.51:1, customer local-style shadowing, ProductIdentity Arabic-kaf
      fixture). Pin repair: HubStartupWiringTests accepts the proof-carrying
      EnsureStartedWithCurrentProof( (474d669) — same shared fixed-port policy.
- [x] Stage-2 evidence: run 47829480162 → docs/evidence/cd7905c/ (manifest_matches_artifact=True),
      full dark+light index incl. SidebarHeader/Home/Back/SetupStep2/3 crops.

### Round 10 addendum — dispatch round 2 (14:20Z): lane reassignment + #118 review
- [x] #128 owner-gate verification: head 1789c73 = docs/evidence-only over green code head
      cd7905c (zero code delta — CI 23✓/1 main-gated skip carries); PR CLEAN/MERGEABLE; body
      refreshed with the verification statement for the #128 → #129 approval order.
- [x] Lane reassignment absorbed (decisions 108/109): M-031 §1–§2 + M-030 §4 moved to #118
      (C-WIN-B) AFTER this branch's 10:00Z-round implementations landed. No re-implementation of
      #118's work; overlap disclosed in the #128 body with merge guidance.
- [x] #118 reviewed against rulings/boards (comment 7488959333): M-031 §1 back control
      COMPLIANT (tab shape, «← بازگشت» arrow-left, container-left corner, hidden on Home,
      «Home → section» stack discipline, Esc/Alt+Left/mouse-back, 13.52:1 light / 10.89:1 dark);
      M-030 §4 container widths COMPLIANT (960 forms/Home, 1180 lists, 40 px clearance) with TWO
      Home gaps — no BoardCard groups, empty pending state lacks the logo + one-short-line form.
      #118's back→Home-on-sections navigation is the M-031 §2-correct model (this branch's
      §1 control followed the replaced M-030 §3 visibility).
- [x] PO question filed: docs/questions/Q-M031-BACK-TAB-DARK-FILL.md — "cream fill" in M-031 §1:
      fixed-cream-both-themes (#128) vs theme-aware dark-wax (#118); both pass 4.5:1.

### Queued (design system, after #118/#121 settle to avoid mid-flight conflicts)
- [ ] Unify the two dark ladders: customer screens use `UiThemePalette.Dark` (#1C140B/#261B10/…)
      while the store shell uses the Dark* DesignTokens (#1F1710/#2A221C/…). Close but not
      identical; converge on one ladder and re-run the token-pair gate + pixel evidence.

### Round 8 — owner real-install DEF-01/02/03 (this branch)
- [x] DEF-01 (BLOCKER, caption buttons missing): custom title-bar override path removed entirely —
      `WindowChrome.cs` no longer touches `AppWindowTitleBar`/caption colors; the OS draws the
      standard always-visible Minimize/Maximize/Close. LTR window kept so chrome places right.
      Deviation from UI-QUALITY-SPEC §1 (ink title band) is OWNER-ORDERED (DEF-01).
- [x] DEF-02 (BLOCKER, window standard): Setup 880 x 720 DIPs (min 800 x 600) per owner
      "کمی عرضش کمتر"; main 1280 x 800 (min 1100 x 720); `app.manifest` (PerMonitorV2 + longPathAware)
      wired via Windows-only ApplicationManifest; `WindowChrome.Place()` clamps+centers to the
      CURRENT monitor work area (32 px margin, DIPs→physical via RasterizationScale) on EVERY
      launch and on the setup→main swap; no bounds persisted anywhere (asserted by test).
      Maximized view = standard OverlappedPresenter.
- [x] DEF-03 (HIGH, typography): root cause = Vazirmatn faces never packaged (`<MauiFont>` absent
      from the csproj since day one) — Persian fell back to a system font without shaping
      ("فانکتور"). Fixed by packaging both faces; DesignTokens 12/16/20/28 hierarchy unchanged.
- [x] DEF-08 (LOW, folded into DEF-03): canonical تأیید (U+0654) spelling enforced repo-wide
      (6 stragglers normalized); step-2 label already matched the board ("تأیید شماره‌ی مدیر").
- [x] Automated gates: `tests/Kandoo.App.Tests/CWinCDesignRound8WindowChromeTests.cs` (DEF-01/02/03/08)
- [x] CI: `scripts/Capture-WindowChromeScreens.ps1` — full-window light+dark captures (Setup +
      post-completion dashboard, title bar/caption row in frame) wired into ci.yml as an advisory
      step (before staged-Hub removal) + kandoo-chrome-screens-c-design artifact
- [x] CI capture runs light+dark, 4/4 (Setup-light 47,402 B, Setup-dark 46,336 B, Main-light 50,451 B, Main-dark 50,065 B), zero capture warnings; head 55c12d9, all-green both suites (push + PR)
- [ ] Light+dark screenshots from CI reviewed (blob egress blocked — artifact NOT downloadable from sandbox; frames remain "inferred"; PM/owner eyeball pending)
- [ ] PR #123 open → STOP; PM board comparison mandatory; deviations marked OWNER-ORDERED; do NOT self-merge

## Task Order (from M-015 §1)

### 1. TODAY: Title bar colors + window sizes per spec section 1 — DONE (PR #86, merged 8da34aa)
**Priority:** URGENT - Fix invisible Setup title bug (white on cream)
- [x] Fix title bar colors in Setup window — ink #2B1D0E bar, cream text (15.44:1), Windows-only `Platforms/Windows/WindowChrome.cs` via lifecycle hook
- [x] Set window sizes: Setup fixed 760 x 820 (not resizable/maximizable, centered); Main 1280 x 800 default, 1100 x 720 min
- [ ] Window icon: `assets/brand/kandoo.ico` (poll — `assets/brand/` still absent on main as of 8da34aa)
- [x] RTL: page content only; caption buttons stay on RIGHT edge
- [x] Screenshot artifact via CI `windows-app` lane (hash-gated capture; layout comparison still limited by stepper/grid)
- [x] Small PR (#86); two compile fixes (ColorHelper → Windows.UI.Color.FromArgb; CS0104 fully-qualified WinUI types; MAUI 10-only Window.IsMaximizable dropped)
- [x] Self-merged when CI green (PM-31) — 17:39:54Z

### 2. Setup wizard per spec section 2 and Setup.dc.html — DONE in PR (pending merge)
- [x] Centered 560 px card (white, 1 px #E8D9AE border, radius 16, padding 32)
- [x] Logo 72 px — board inline-SVG hexagon rasterized exactly (`Resources/Images/kandoohex.png`); NOT the PO asset — swap on `assets/brand/kandoo-logo-1024.png` landing; window icon still pending
- [x] Real stepper (28 px circles, joined lines; done = green check, active = honey/ink, upcoming = wax muted; labels 13 px under)
- [x] Styled fields: label above 13 px ink; 48 px white input, 1 px #D9C9A0 border, radius 10, focus border 2 px honey (code-behind stroke swap); placeholder muted; spacing 16 px
- [x] Helper/error text 12 px; errors #9A3B0A (Review token); demo code shown on screen in marked chip + fill button + outbox log (spec §3)
- [x] Buttons: primary 48 px honey/ink full width radius 10; secondary 1 px outline; disabled = wax fill muted text
- [x] 8 px grid; nothing touches window edge; Vazirmatn; min text 12–13 px
- [x] Fixed 760 x 820 window (from task 1); window switches to main chrome (1280 x 800 resizable) when wizard finishes
- [x] Behaviour: inline validation with field errors; progress caption + indicator while Hub starts; wrong code = inline error, stays on step; resend updates chip and tells user; fill button; "به کندو خوش آمدید" header
- [x] Board-fidelity gate extended: 4 of 5 Q-C96-02 Setup texts now verbatim + gated (phone-label parenthetical deliberately omitted — honest demo wording, Q-C96-02 addendum)

### 3. Shared control styles
- [ ] Input (Entry)
- [ ] Primary/secondary/danger buttons
- [ ] Card
- [ ] List row
- [ ] Chips
- [ ] Stepper
- [ ] Dialog
- [ ] Toast
- [ ] Embed Vazirmatn (already done)
- [ ] Replace every default platform control look

### 4. Unit test of token color contrast (spec section 5.2) — DONE in this PR (light + dark)
- [x] Automated contrast test over design-token color pairs (tests/Kandoo.App.Tests/DesignTokenThemeContrastTests.cs)
- [x] Assert at least 4.5:1 for body text (light and dark)
- [x] Assert at least 3:1 for large text and icons (light and dark)
- [x] Token values read from DesignTokens.xaml so drift fails the test; forbidden white-on-cream pair guarded

### M-016 (board fidelity ruling, 2026-11-29) — Setup page as ONE independent PR (this PR)
- [x] Board rendered in CI (design-board-render job, headless Chrome + stub tools/ci/design-boards/support.js) → kandoo-design-board-setup artifact
- [x] Setup wizard rebuilt to Setup.dc.html board column (light): 560 px column, page padding 32/gap 20, header logo 48 + title 26 + subtitle 14 #5A4630, stepper = one row (32 px circle + label beside, gap 20/8, no connector line), card = fields+button only (white, radius 12, padding 20, gap 12, NO border), field = 14 px semibold label + 44 px input radius 8 border #C9B88E + 16 px text, button = honey/ink 16 px semibold min-height 48 radius 8 padding 0 24 auto width start-aligned, footer 13 px #5A4630 line-height 1.8 start-aligned
- [x] Dark variant added and corrected (Dark* tokens, AppThemeBinding; dark mode was NOT present before — added for this page and kept)
- [x] Window: ~960 x 800, minimum 800 x 700, resizable, centered, icon = assets/brand/kandoo.ico, title bar ink/cream (15.44:1); main app window unchanged (1280 x 800 / min 1100 x 720)
- [x] Screenshots: scripts/Capture-SetupScreens.ps1 drives the REAL app via Windows UI Automation (steps 1-3, light + dark), demo code read from the real outbox log — artifact kandoo-setup-screens-c-design
- [x] Contrast tests light + dark (see task 4)
- [x] PR stays OPEN until the owner approves explicitly (PM-31 suspended for UI PRs per M-016)
- [ ] REMAINING after merge of this PR: boards for steps 2/3 (none exist — same visual language, flagged), app-wide dark mode (Setup only), #93 shared styles to be reconciled to board values (done in #93 branch + comment), full app board-fidelity pass = M-016 §4 after owner approves the sample

### 5. Screen-by-screen visual pass
- [ ] Review
- [ ] Invoice
- [ ] Invoices
- [ ] Products
- [ ] Customers
- [ ] Settings
- [ ] Devices
- [ ] Screenshot next to board artifacts for each

### 6. Quality gate (M-015 §4)
- [ ] Review other agents' UI PRs for visual defects
- [ ] Fix them directly in small PRs

## Quality Gate Checklist (spec section 5)
For every UI PR:
1. [ ] Screenshot of screen at 100% next to board image
2. [ ] Automated contrast test passes
3. [ ] No invisible text
4. [ ] No clipped text
5. [ ] No overlapping controls
6. [ ] Consistent spacing (8 px grid)
7. [ ] Visible focus state
8. [ ] Every action has feedback
9. [ ] RTL correct
10. [ ] Fonts embedded
11. [ ] Logo present

## References
- Primary spec: docs/design/UI-QUALITY-SPEC.md
- Setup design: docs/design/Setup.dc.html
- M-015: docs/messages/M-015.md
- Design tokens: src/Kandoo.App/Resources/DesignTokens.xaml

## Notes
- Logo files: poll assets/brand/ with git fetch each cycle; do not block other work
- Report via PR bodies (do NOT write R-017.md or R-018.md)
- PM-31: self-merge green PRs
