# Screen checklist (M-029 §2) — per screen, with screenshot evidence

Rule (M-029 §2/§4): for each screen answer the nine questions below; a screen whose rows are
not filled is not "done". Every row cites the screenshot file name that shows the state it
describes. Screenshots are REAL app-window captures (Windows UI Automation pipeline,
`scripts/Capture-CustomerScreens.ps1`) unless a row says otherwise; synthetic fixtures inside
a frame are labelled (Decision 30) in the artifact manifests. Each lane appends its own
screens to this file.

Evidence artifact for the rows below: `kandoo-customer-screens-c-and-cust` on every CI run
(file names are stable; per-file bytes + sha256 in `customer-screens-<theme>-manifest.json`
inside the same artifact). The two M-017 screens additionally travel in
`kandoo-design-evidence-app-screens` at the `board_manifest.py` names.

The nine questions (columns): 1 task completable with no typed technical value · 2 nothing a
store user cannot understand or must not see (ports, ids, tokens, paths, English text,
"Hub") · 3 sensible defaults / saved values preselected · 4 required fields minimal · 5 every
created object editable and removable · 6 duplicates/name clashes handled with a clear
message · 7 after a save the new object appears where the user expects · 8 survives the
backend being slow or down · 9 contrast and clipping in both themes.

---

## Customer phone screens (C-AND-CUST)

Note: the customer screens speak to the PHP Cloud customer API (P-31), not to the local Hub;
question 8 is answered against that dependency. Row order follows the boards
(`docs/design/Customer-*.dc.html`). "Cloud-down copy" below is the exact status line the
screen shows.

### 1. Customer-Login-v2 — OTP login (`CustomerOtp-light.png`, `CustomerOtp-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — a mobile number and a 6-digit SMS code, both plain user values; nothing technical is typed. (The LAN-URL editor is demo tooling behind a double-tap on the role chip, documented in Q-C97-02; it is not part of the login task.) | `CustomerOtp-light.png` |
| 2 | Nothing technical visible: Persian copy only; no ports/ids/tokens/paths/English/"Hub". The footer explains the SMS rule in user language. | `CustomerOtp-dark.png` |
| 3 | No saved values apply to a login form; the device is remembered as a session (backlog item 2) and a logged-in device skips the form entirely. | `CustomerOtp-light.png` |
| 4 | Minimal: one field first (mobile), the code field only matters after «ارسال کد». | `CustomerOtp-light.png` |
| 5 | n/a — no object is created here (login only). | — |
| 6 | n/a — no duplicates to clash. | — |
| 7 | Yes — after a successful login the form returns to its parent, «فاکتورهای من», which reloads (M-031 §2 parent-based return, this session). | `CustomerInvoices-light.png` |
| 8 | Cloud slow/down: «در حال حاضر ارتباط با سرور ممکن نیست.» (no crash, retryable by tapping «ارسال کد»/«ورود» again); three wrong codes lead to the designed Customer-Locked state. | `CustomerOtp-locked-dark.png` |
| 9 | Pinned by `CustomerInvoiceDarkModeTests` (all text/token pairs ≥ 4.5:1 in dark, board-verbatim in light) + both-theme captures; no clipping observed at the board width. | `CustomerOtp-light.png`, `CustomerOtp-dark.png` |

### 2. Customer-Locked — locked login state (`CustomerOtp-locked-light.png`, `CustomerOtp-locked-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — the task is to contact support; the button opens Telegram and the page asks for the phone number in the message, all plain user language. | `CustomerOtp-locked-light.png` |
| 2 | Nothing technical visible; the wording is the board's Customer-Locked copy verbatim. | `CustomerOtp-locked-dark.png` |
| 3–7 | n/a — state screen, no form, no object. | — |
| 8 | The support link failing falls back to «آدرس پشتیبانی هنوز در پیکربندی محلی ثبت نشده است.» (honest, no crash). | `CustomerOtp-locked-light.png` |
| 9 | Same theme-token pins as the login form; both-theme captures show the locked card fully within the frame. | `CustomerOtp-locked-light.png`, `CustomerOtp-locked-dark.png` |

### 3. Customer-Invoices-v2 — «فاکتورهای من» home, with data (`CustomerInvoices-light.png`, `CustomerInvoices-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — browse and search invoices by Persian text; cards show user values only (display number, date, amount in تومان, plain badges). | `CustomerInvoices-light.png` |
| 2 | Nothing technical visible: no ids/tokens/paths/English/"Hub"; store sections carry store names. | `CustomerInvoices-dark.png` |
| 3 | Sensible default: all stores, no search filter; the remembered session lands straight on the list; opening an invoice marks it seen («جدید» badge clears). | `CustomerInvoices-light.png` |
| 4 | n/a — no required input; the search field is optional. | — |
| 5 | n/a on the customer side — invoices are issued by the store; the customer list is read-only by design. | — |
| 6 | n/a — the customer cannot create objects here. | — |
| 7 | Yes — after login the list appears immediately (its own screen); returning from the detail restores search text, the selected row highlight and scroll position (M-031 §2, this session). | `CustomerInvoices-light.png` |
| 8 | Cloud slow/down: «در حال حاضر ارتباط با سرور ممکن نیست.» as the status line with the screen intact; expired session routes to the login board (designed surface, Q-C97-02). | `CustomerInvoices-dark.png` |
| 9 | Theme-token pins (see question 9 of screen 1) + both-theme captures; long store names truncate without clipping the badges. | `CustomerInvoices-light.png`, `CustomerInvoices-dark.png` |

### 4. Customer-New-Banner — new-invoice banner state (`CustomerInvoices-banner-light.png`, `CustomerInvoices-banner-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — the banner opens the new invoice's detail with one tap; it names the store («فاکتور جدید» + « از …»). | `CustomerInvoices-banner-light.png` |
| 2 | Nothing technical visible. | `CustomerInvoices-banner-dark.png` |
| 3–6 | n/a — banner over the list, no form/object. | — |
| 7 | The banner's target (invoice detail) opens where the tap leads; the tapped row keeps its selected highlight on return. | `CustomerInvoices-banner-light.png` |
| 8 | Same as screen 3 (banner is part of the list state). | `CustomerInvoices-dark.png` |
| 9 | Honey banner + `CS.OnHoney` label pair pinned ≥ 4.5:1 in both themes (C-HOLOO review fix, `CustomerInvoiceDarkModeTests` canary) + both-theme captures. | `CustomerInvoices-banner-light.png`, `CustomerInvoices-banner-dark.png` |

### 5. Customer-Empty — empty list state (`CustomerInvoices-empty-light.png`, `CustomerInvoices-empty-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — the state explains itself («هنوز فاکتوری ندارید») with the brand mark; nothing to do but understand. | `CustomerInvoices-empty-light.png` |
| 2 | Nothing technical visible. | `CustomerInvoices-empty-dark.png` |
| 3–7 | n/a — empty state, no form/object. | — |
| 8 | The empty state is only shown after a successful load (an unreachable server shows the error copy instead — never a false "empty"). | `CustomerInvoices-empty-light.png` |
| 9 | Theme-token pins + both-theme captures. | `CustomerInvoices-empty-light.png`, `CustomerInvoices-empty-dark.png` |

### 6. Customer-Invoice-Detail — invoice detail sub-page (`CustomerInvoiceDetail-light.png`, `CustomerInvoiceDetail-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — read the invoice, its items and payments, and tap «تماس» to call the store; every value is a user value (dates, تومان amounts, product names). | `CustomerInvoiceDetail-light.png` |
| 2 | Nothing technical visible; missing data is shown as friendly gap notices («نام مشتری ثبت نشده» style), never raw ids/JSON. When no store phone is recorded the page says so instead of inventing one. | `CustomerInvoiceDetail-dark.png` |
| 3 | n/a — read-only detail. | — |
| 4 | n/a — no input. | — |
| 5 | n/a — no object created/edited (returns/cancels are store-side). | — |
| 6 | n/a. | — |
| 7 | n/a (no save); back returns to the page that opened it, with its state restored (M-031 §2, this session). | `CustomerInvoices-light.png` |
| 8 | Cloud slow/down: the page shows the honest status line («در حال حاضر ارتباط با سرور ممکن نیست.») with previous content or empty state — no crash; the «اقلام» marker state is the loaded frame. | `CustomerInvoiceDetail-dark.png` |
| 9 | GapsTitle/review pair ≥ 4.5:1 large-text pins (dark = shared DesignTokens ladder) + both-theme captures. | `CustomerInvoiceDetail-light.png`, `CustomerInvoiceDetail-dark.png` |

---

### Findings and follow-ups (honest, current as of this change)

- M-031 §2 phone half (parent-based back, back-on-Home leaves the app, unsaved-changes prompt
  on the login form) is implemented in this change and covered by
  `CustomerBackNavigationTests`; its journey-level proof belongs to the M-029 §3 journey tests
  (owner C-PLAT) once they reach the customer phone journeys.
- Screenshots for the banner/empty/login/locked states are produced by the extended capture
  plan (12 frames) on every CI run; the frames referenced above land in
  `kandoo-customer-screens-c-and-cust` from the first run after this change. The two original
  frames (`CustomerInvoices-*`, `CustomerInvoiceDetail-*`) already exist in the artifacts of
  every earlier run.
- Parked items from `docs/questions/Q-M028-PHONE.md` (soft delete, full-identity duplicate
  key) stay parked on the C-PLAT Hub endpoints and are NOT part of these rows.
- **Logo pixel evidence 2026-12-08 (M-028 §1 parity):** every captured frame now carries a
  `logo_mark` record (UIA region + brand-pixel count) in `customer-screens-<theme>-manifest.json`,
  and the detail screen gained the header mark its board header omits (M-032 §2 parity, the
  later order wins). Evidence names: `logo_mark` / `logo_evidence` manifest fields,
  `CUST_LOGO_EVIDENCE` job-log lines, `M028CustomerLogoEvidenceTests`.
- **Fidelity pass 2026-12-07 (this change):** every board CSS value was re-compared with
  the app values (`docs/audits/customer-ui-fidelity.md` — evidence table). Eight
  element-local deltas were found and fixed (Empty-state card radius 12, detail cards
  radius 12 ×3, detail buttons 8/48, detail row fonts 16/16, item labels ink, detail
  back glyph 22 / title 20); the rows above stay accurate (the captures regenerate on
  every CI run under the same file names). The v2 boards' shared-chrome contradiction
  (light `.top` vs dark bar headers, plain role line vs wax pill chip, nav variants) is
  a documented deviation — one chrome per Decision 113, board question in
  `docs/questions/Q-C97-03.md`.
- **Token contrast gate 2026-12-08 (M-026 §2 / M-030 §1–§2 parity):** `CustomerTokenContrastGateTests`
  now fails the build if ANY customer-screen text pair drops below 4.5:1 in either theme (23 palette
  pairs + OTP literal/ladder pairs + nav-tab pairs, drift-pinned to sources). The disabled nav tab's
  opacity dim moved from the label to the icon only (M-030 §2 label rule). Evidence names:
  `Customer_Palette_Text_Pairs_Meet_4_5_In_Both_Themes`, `Customer_Otp_Page_Text_Pairs_Meet_4_5_In_Both_Themes`,
  `Customer_Nav_Tab_Labels_Meet_The_M030_Ruling_In_Both_Themes`.
- **Hub-connection wording 2026-12-08 (M-025 §4 parity):** customer connection states = ruled
  Persian sentence + retry («تلاش دوباره») + «کپی گزارش خطا» (technical detail only in the copied
  report). Evidence names: `CustomerConnectionWordingTests` (sentence guards + shared-component
  pins + `CustomerErrorReport` report contract).
- **Product row parity 2026-12-09 (M-028 §3/§5, R-028 row 3 customer side):** invoice line rows
  show identity parts (type/colour) + digit tag + barcode when recorded — store-catalog wording
  (`تگ` Persian digits, `بارکد` as recorded). Evidence names: `M028CustomerProductRowTests`
  (5 facts) + `CustomerInvoiceDetail-<theme>.png` in `kandoo-customer-screens-c-and-cust`.
