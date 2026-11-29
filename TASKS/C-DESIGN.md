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

### 1. TODAY: Title bar colors + window sizes per spec section 1
**Priority:** URGENT - Fix invisible Setup title bug (white on cream)
- [ ] Fix title bar colors in Setup window
  - Set explicit colors in code (`AppWindow.TitleBar`)
  - Allowed pairs: ink `#2B1D0E` background with cream `#FFF8E7` text, OR cream background with ink text
  - **White text on cream is FORBIDDEN**
  - Title text: app name + page name
- [ ] Set window sizes:
  - Setup wizard: fixed 760 x 820 px client area, not resizable, not maximizable, centered
  - Main app window: default 1280 x 800, minimum 1100 x 720, remembers size and position
- [ ] Window icon: `assets/brand/kandoo.ico` (poll for existence)
- [ ] RTL: page content only; caption buttons stay on RIGHT edge
- [ ] Screenshot artifact: before/after comparison
- [ ] Small PR with screenshot
- [ ] Self-merge when CI is green (PM-31)

### 2. Setup wizard per spec section 2 and Setup.dc.html
- [ ] Centered 560 px card
- [ ] Logo (transparent PNG, 72 px)
- [ ] Real stepper with numbered circles (28 px), joined by lines
  - Done = green with check
  - Active = honey fill with ink number
  - Upcoming = outline
  - Labels 13 px under circles
- [ ] Styled fields:
  - Label above (13 px, ink)
  - Input 48 px high, radius 10, border 1 px `#D9C9A0`, focus border 2 px honey
  - Placeholder muted
  - Spacing 16 px between fields
- [ ] Helper and error text 12 px under field; errors in `#9A3B0A`
- [ ] Buttons:
  - Primary 48 px high, radius 10, honey `#F2A900` background with ink text
  - Full card width on wizard
  - Secondary = 1 px outline
  - Disabled state visibly lighter
  - Button row spacing 12 px
- [ ] Spacing follows 8 px grid
- [ ] No control touches window edge
- [ ] No default, unstyled platform controls
- [ ] Font: Vazirmatn (already embedded)
- [ ] Minimum text size 13 px
- [ ] Fixed 760 x 820 window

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

### 4. Unit test of token color contrast (spec section 5.2)
- [ ] Automated contrast test over design-token color pairs
- [ ] Assert at least 4.5:1 for body text
- [ ] Assert at least 3:1 for large text and icons
- [ ] Test all token combinations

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
