# UI QUALITY SPEC — the bar for every Kandoo screen (PM and design lead; revised 2026-11-29 after the owner's board-fidelity ruling)

**PRECEDENCE RULE (owner, binding): the approved boards in `docs/design/*.dc.html` are the design. This spec only adds quality rules where a board is silent. Where this spec and a board differ, THE BOARD WINS.** The first version of this spec (section 2) invented its own numbers for the Setup wizard (card padding 32 / radius 16 around the whole form, 28 px stepper circles with labels underneath, 48 px inputs, full-width buttons, centered footer, 72 px logo) and thereby moved the product away from `Setup.dc.html`. That was a PM error and is corrected here.

## 1. Window and title bar (Windows)
- **Title bar:** explicit colors set in code (`AppWindow.TitleBar`), text contrast at least 4.5:1 (ink `#2B1D0E` on cream `#FFF8E7`, or cream on ink). White on cream is forbidden. Title: app name plus page name. Window icon = `assets/brand/kandoo.ico`. RTL applies to page content only; caption buttons stay on the RIGHT edge.
- **Setup window:** default about 960 x 800, minimum 800 x 700, resizable, centered on screen. The board is a full-bleed cream page with a centered 560 px content column; the window must never show that column stretched to the edges.
- **Main app window:** default 1280 x 800, minimum 1024 x 720 (WindowChrome clamps + centers to the current monitor work area on every launch; size/position are NOT persisted).
- **Dark mode is kept and must stay correct** (no feature is removed to get a nicer light screenshot): every screen has a verified dark variant built from the same tokens (see section 5).

## 2. Setup wizard = `Setup.dc.html` (values taken from the board)
- Page: background `#FFF8E7`, text `#2B1D0E`, font Vazirmatn, RTL, content column 560 px wide, centered vertically and horizontally, page padding 32, vertical gap between blocks 20.
- Header (not inside the card): logo mark 48 px at the start, then title "به کندو خوش آمدید" (26 px bold) with the subtitle "راه‌اندازی فروشگاه در سه قدم” (14 px, `#5A4630`) below it; gap 12. The logo is the owner's golden hexagon (`assets/brand/`, transparent) in place of the board's placeholder hexagon.
- Stepper (not a connected line): one wrapping row, gap 20; each step is a 32 px circle with the number (bold) and the label beside it (gap 8). Active: honey `#F2A900` circle, ink number, bold label (weight 800). Inactive: `#F5E9C8` circle, number `#6B5A3E`, regular label.
- Card holds ONLY the fields and the button: white, radius 12, padding 20, gap 12. Field: label 14 px semibold above; input height 44, radius 8, 1 px border `#C9B88E`, padding 0 12, 16 px text, white background, ink text, gap 4 between label and input. Button: honey `#F2A900`, ink text, 16 px semibold, min height 48, radius 8, padding 0 24, auto width, aligned to the start (right in RTL) of the card.
- Footer text below the card: 13 px, `#5A4630`, line height 1.8, start-aligned.
- Steps 2 and 3 use the same visual language (same card, fields, buttons, stepper states: done = green check circle). Behaviour that no board or spec defines is NOT changed without the owner's approval.

## 3. Behaviour (never a silent screen)
- Every action gives visible feedback within 200 ms (progress, success or an inline Persian error). "Nothing happens" is a defect.
- Demo profile: the verification code is shown on screen in a clearly labelled demo chip and also written to the local outbox; real SMS is off (decision PM-25, a demo-profile limitation; the real SMS path needs a provider key and registered patterns and is not built).

## 4. Brand
The logo is the owner's golden hexagon image with a transparent background in BOTH apps (`assets/brand/`): window icon, wizard header, installer icon, shortcuts, Android launcher icon and splash, login screens. Never redrawn or recolored.

## 5. Quality gate (every PR that changes a screen)
1. Screenshots at 100 percent in LIGHT and DARK, next to the board render, uploaded as CI artifacts, with a one-line honest comparison (matches / differs and why). Boards are rendered in CI from the `.dc.html` files (a stub for the missing `support.js` is allowed; the page content is plain HTML and CSS).
2. An automated contrast test over the token color pairs (4.5:1 for body text, 3:1 for large text and icons), for light and dark.
3. Checklist: no invisible or clipped text, no overlapping controls, consistent spacing, visible focus state, every action has feedback, RTL correct, fonts embedded, logo present.
4. **No UI or design PR is merged without the owner's explicit approval** (this suspends PM-31 for UI and design PRs until the owner says otherwise). The PM audits the artifacts.
