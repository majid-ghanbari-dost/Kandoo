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
- **Branch:** arena/071f0474-kandoo
- **Base Commit:** acba697328fbc2b52384eb1d0a6d8281ccbfe9fd
- **Status:** active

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

### 2. Setup wizard per spec section 2 and Setup.dc.html — DONE (PR #91, merged a330aa0)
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

### 3. Shared control styles — DONE in PR (pending merge)
- [x] InputStyle (Entry) → white bg, ink text, muted placeholder, 48 min height, vertical-center
- [x] PairingInputStyle (Editor) → same; new PickerStyle (white, 48 px, muted title)
- [x] PrimaryButtonStyle → honey fill / ink bold text / radius 8 (was green/cream); SecondaryButtonStyle → 1 px ink outline transparent (was filled honey); DangerButtonStyle → review/cream w/ radius 8
- [x] InputStyle/PairingInputStyle/PickerStyle → 44 px (board), radius note; CardStyle → white radius 12 padding 20 (board) / RowStyle list rows 56 px
- [x] Chips: ChipStyle/ChipSuccessStyle/ChipWarningStyle/ChipDangerStyle (12 px bold, 12x4 padding)
- [x] CheckBoxStyle unchanged (ink); DemoBannerStyle unchanged (cream on review, 6.6:1); AmountStyle unchanged (green)
- [x] Vazirmatn already embedded + token colors Border (#D9C9A0), Muted (#6B5A3E) added in #91
- [x] Fonts: no system font fallback needed — Vazirmatn embedded; min text 12 px
- [x] Reconciled to the boards after the M-016 ruling (2026-11-29): button radius 8, input metrics 44 px, card padding 20 — board Setup.dc.html wins over the old spec §2 numbers
- [ ] NOT styleable (documented in PR): platform Picker internals (the dropdown list), CheckBox glyph, DisplayAlert dialog, Toast (no MAUI control; needs CommunityToolkit or custom modal — needs owner decision, not a silent platform control in a Kandoo screen)
- [ ] Stepper extracted as reusable component — currently wizard-local (working, RTL-tested); extraction deferred to avoid churn; tracked for task 5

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
