# UI QUALITY SPEC — the bar for every Kandoo screen (PM and design lead, 2026-11-29)

Owner feedback on the installed Windows app (2026-11-29): the window looks cheap and oddly wide, the title "راه‌اندازی اولیه" is white on a cream bar and invisible, layout is careless, controls look unstyled, and the demo code step does nothing visible. "It looks like a high-school project." This spec fixes the bar. It applies to Windows and Android, MVP included.

## 1. Window and title bar (Windows)
- **Setup wizard window:** fixed, centered, NOT full-width: 760 x 820 px client area, not resizable, not maximizable. The content is one centered card, never stretched to the window edges.
- **Main app window:** default 1280 x 800, minimum 1100 x 720, remembers size and position.
- **Title bar:** set explicit colors in code (`AppWindow.TitleBar`): background and foreground with contrast at least 4.5:1. Allowed pairs: ink `#2B1D0E` background with cream `#FFF8E7` text, or cream background with ink text. White text on cream is forbidden. Title text is the app name plus the page name. The brand logo is the window icon (`assets/brand/kandoo.ico`), also used by the taskbar, installer and shortcuts.
- RTL applies to page content only; the caption buttons (minimize, maximize, close) stay on the RIGHT edge.

## 2. Setup wizard layout (follow `docs/design/Setup.dc.html`; where it is silent, use this)
- Page background: cream `#FFF8E7`. Card: white `#FFFFFF`, 1 px border `#E8D9AE`, radius 16, padding 32, width 560, subtle shadow. Center the card horizontally and vertically.
- Top of card: the Kandoo logo (transparent PNG, 72 px), then the title (24 px bold, ink), then one-line subtitle (14 px, muted `#6B5A3E`).
- **Stepper:** three numbered circles (28 px) joined by lines: done = green with check, active = honey fill with ink number, upcoming = outline. Labels 13 px under the circles. Not a plain text line.
- **Fields:** label above (13 px, ink), input 48 px high, radius 10, border 1 px `#D9C9A0`, focus border 2 px honey, placeholder muted. Spacing 16 px between fields. Helper and error text 12 px under the field; errors in `#9A3B0A`.
- **Buttons:** primary 48 px high, radius 10, honey `#F2A900` background with ink text (or the board's color), full card width on the wizard; secondary = 1 px outline. Disabled state is visibly lighter. Button row spacing 12 px.
- Spacing follows an 8 px grid. No control touches the window edge. No default, unstyled platform controls.
- Font: Vazirmatn (embedded in the app, not assumed installed). Minimum text size 13 px.

## 3. Behaviour (never a silent screen)
- Every action gives visible feedback within 200 ms: progress indicator while working, success state, or an error message in Persian under the relevant field/button. "Nothing happens" is a defect.
- **Setup step 1** (store name, manager name, manager mobile): validate (required, mobile format), then show a progress state while the Hub starts in the background, then go to step 2. Errors appear inline.
- **Setup step 2 (manager verification):** in the demo profile the verification code is shown ON THE SCREEN in a clearly marked "demo code" chip with the text that real SMS is off, and also written to the local outbox. The user types it (or taps "fill"), presses Verify: wrong code gives an inline error and keeps the user on the step; the right code advances to step 3. "Resend" works and tells the user it did.
- **Step 3** (backup path and schedule) saves and finishes with a clear completion state and a button into the app.

## 4. Brand
The logo is the PO's golden hexagon image, transparent background (assets in `assets/brand/`: `kandoo-logo-1024.png` and smaller sizes, `kandoo.ico`, `android-adaptive-foreground-432.png`). Used for: window icon, wizard header, installer icon (`SetupIconFile`), Start Menu and desktop shortcuts, Android launcher icon (adaptive icon foreground on a cream or white background), Android splash, login screens. Never redraw or recolor it; never place it on a busy background.

## 5. Quality gate (every PR that changes a screen)
1. A screenshot of the screen at 100 % next to its board image, uploaded as a CI artifact, with a one-line honest comparison (matches / differs and why).
2. An automated contrast test over the design-token color pairs (text on background, button text on button) asserting at least 4.5:1 for body text and 3:1 for large text and icons.
3. The checklist: no invisible text, no clipped text, no overlapping controls, consistent spacing (8 px grid), visible focus state, every action has feedback, RTL correct, fonts embedded, logo present.
4. The PM audits the screenshot artifacts; a screen that looks unfinished is reopened.
