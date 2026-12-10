# Customer screens — UI fidelity pass vs the boards (2026-12-07, C-AND-CUST)

Method (ANY AGENT item «UI fidelity pass»): for every shipped customer screen the
board CSS values in `docs/design/Customer-*.dc.html` are extracted (class → property)
and mapped element-by-element to the app values in `src/Kandoo.App/Customer*.xaml(.cs)`.
Match = the values agree. Delta = they differ; every delta below is either FIXED in this
change or ruled a documented deviation. The dark/light colors are separately pinned by
`CustomerInvoiceDarkModeTests` + `SharedControlStyleTests` and are not repeated here.

Comparison CSS→MAUI mapping notes (honesty): CSS `height` ↔ `HeightRequest`, CSS
`min-height` ↔ `MinimumHeightRequest`, CSS `border-radius` ↔ `CornerRadius`, CSS
`padding: t r b l` ↔ MAUI `Thickness(l,t,r,b)`. CSS gap/margin micro-spacing (±4px) is
not asserted — MAUI stack spacing does not model CSS margin+gap addition exactly.

## 1. Customer-Invoices-v2 → `CustomerInvoicesPage`

| Board (class) | Board value | App value | Result |
|---|---|---|---|
| `.h1` title | 22px/800 | 22 + Bold | match |
| `.sub` role line | 13px #5A4630 | 13 + CS.Muted | match |
| `.cd` card | radius 16, padding 16, gap 10 | 16 / Thickness(16) / Spacing 10 | match |
| `.ch` status chip | radius 999, padding 4px 11px, 12.5px/600 | 999 / (11,4) / 12.5 + Bold | match |
| `.big` amount | 20px/800 | `BigAmountStyle` 20 + Bold | match |
| `.ip` search | height 48, border 1.5 #E2D5AE, radius 12, padding 0 14px, 16px | shared `BoardInputStyle` 48, wrapper 1.5/CS.Stroke, 12, (14,0), 16 | match |
| banner (inline) | radius 14, padding 12px 14px, 16px/600+600 | 14 / (14,12) / 16 Bold+Regular | match |
| `.bt`/`.pl` | (unused in this board's body) | — | n/a |

## 2. Customer-Empty (home empty state) → `CustomerInvoicesPage.EmptyState`

| Board (class) | Board value | App value | Result |
|---|---|---|---|
| `.c` card | radius **12**, inline padding 32px 16px, gap 10 | was **16** → **FIXED 12**, (16,32), Spacing 10 | **delta fixed** |
| title «هنوز فاکتوری ندارید» | 18px bold | 18 + Bold | match |
| body line | 14px #5A4630, line-height 1.9 | 14 + CS.Muted | match (line-height not modelled) |
| logo | 36 × 36 | 36 × 36 | match |

## 3. Customer-Login-v2 → `CustomerOtpPage`

| Board (class) | Board value | App value | Result |
|---|---|---|---|
| `.h1` «ورود به کندو» | 22px/800 | 22 + Bold | match |
| `.sub` «فاکتورهای خریدتان یک‌جا» | 13px #5A4630 | 13 + CS.Muted | match |
| `.cd` card | radius 16, padding 16, gap 10 | 16 / 16 / 10 | match |
| `.lb` form labels | 13px/600 #5A4630 | `BoardLabelStyle` 13 + Bold + CS.Muted | match |
| `.ip` inputs | height 48, border 1.5, radius 12, padding 0 14px | shared `BoardInputStyle` 48, wrapper 12/1.5/(14,0) | match |
| `.bt` buttons | radius 12, 16px/600, min-height 50 | 12 / 16 + Bold / 50 | match |
| footer note | 13px (`.sub`-class copy) | 13 | match |

## 4. Customer-Invoice-Detail → `CustomerInvoiceDetailPage`

| Board (class) | Board value | App value | Result |
|---|---|---|---|
| header back `‹` | 22px, margin-left 8 | was **26** → **FIXED 22**, Margin right 8 | **delta fixed** |
| header title «فاکتور [شماره]» | 20px/800 (header base) | was **22** → **FIXED 20** + Bold | **delta fixed** |
| store name / sub | 16 bold / 13 #5A4630 | 16 Bold / 13 CS.Muted | match |
| `.c` cards (×3: facts, items, gaps) | radius **12**, padding 16, gap 10 | was **16** → **FIXED 12** (×3) | **delta fixed** |
| `.k` summary rows | label 16 #5A4630, value 16 bold ink | `RowLabelStyle` was **14** → **FIXED 16**; `RowValueStyle` was **15** → **FIXED 16** | **delta fixed** |
| `.k` item rows | name 16 ink (no muted), amount 16 bold ink | was muted 14 → **FIXED**: `ItemTextStyle` 16 ink | **delta fixed** |
| «قابل پرداخت» row | 18px bold ink both | 18 + Bold (pinned override) | match |
| `.b` buttons | radius **8**, 16px/600, min-height **48** | was 12/50 → **FIXED 8/48** (cream + honey) | **delta fixed** |

## 5. Customer-New-Banner → `CustomerInvoicesPage.NewInvoiceBanner`

Inline-style board: honey #F2A900 strip, radius 14, padding 12px 14px, «فاکتور جدید»
16px/600 + store name 16px, `‹` 20px — all match the app values (see row «banner» above).

## 6. Customer-Locked → `CustomerOtpPage` locked state

Board copy verbatim (pinned by board-text tests); theme token pairs ≥ 4.5:1
(`CustomerInvoiceDarkModeTests`); support-link fallback line matches. No geometry deltas.

## Documented deviations (NOT changed here — board-level conflict)

The v2 boards contradict EACH OTHER on shared chrome (verified 2026-12-07, all six
`docs/design/Customer-*.dc.html`):

- **Header:** `Customer-Invoices-v2` + `Customer-Login-v2` draw a LIGHT `.top` header
  (22px title + plain 13px role line); `Customer-Empty`, `Customer-New-Banner`,
  `Customer-Locked`, `Customer-Invoice-Detail` draw a DARK bar (`#2B1D0E` bg, cream
  20px title, role chip as a wax pill `#F5E9C8`/radius 12/padding 4px 10px).
- **Bottom nav:** Invoices-v2 = dark bar + 13px text tabs («فروشگاه‌ها» middle,
  disabled); Empty/Detail/Locked = same dark bar but middle tab «خرید (به‌زودی)»;
  Login-v2 = WHITE nav with icons + 11.5px labels.

The app keeps ONE chrome treatment across the customer screens — the primary home
board `Customer-Invoices-v2` governs shared chrome (Decision 45 tie-break extended to
v2-internal conflicts, Decision 112) while every state keeps its own board's body
content verbatim. The conflict is filed for a board-level ruling in
`docs/questions/Q-C97-03.md` (boards are PO-reserved; the agent never edits
`docs/design/`).
