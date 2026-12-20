# M-047 Task 4 — design check: delivered screens vs boards (C-DESIGN)

**Heads compared (per PO relay):**
- **Task 1 (C-WIN-B)** — `0cc3d36669237bb0faab80416dd8ad791f7d39a9` (PR #176), rebuilt `CreateInvoicePage` vs board `docs/design/Invoice.dc.html` @ blob `78a5bdbab513042edc398f267da6dc2b04478e71`.
- **Task 3 (C-AND-STORE)** — `4de6d1f1348caef703358a5ce22eac2aa04a13f7` (PR #177), `PhonePairPage` vs board `docs/design/Phone-Pair.dc.html` @ blob `7293b0a30432b226b87b920ff15771a362ab6b34`.

No code was changed for this task; this report is the only deliverable.

## CI sources (named per M-047), and the sandbox limit — read first

Per M-047 the comparison source is the CI artifacts **on the delivered heads**:

| Head | Run (job set) | Job "Windows app and screenshots" | Board-render jobs |
|---|---|---|---|
| `0cc3d366` (#176) | https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50476377281 | job `155749692044` → artifact `kandoo-design-evidence-app-screens` (screens `Invoice-light.png` / `Invoice-dark.png`); also `kandoo-cwinb-screens`, `kandoo-windows-screens-c96` | `Render design boards` job `155748770728`; `Design evidence, all screens` job `155748770718` → `kandoo-design-evidence-all-screens` |
| `4de6d1f1` (#177) | https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/50476224351 | job `155749025809` → same artifact names | `Render design boards` job `155748226411`; `Design evidence, all screens` job `155748226451` → same |

**Limit (honest method note):** artifact zips are served from `*.blob.core.windows.net`, which this review sandbox cannot reach (egress allowlist is github/api.github/codeload/npm/pypi only; direct probe → connection EOF / curl `000`). The delivered heads also commit **no** screenshot packs under `docs/evidence/` (only the stale pre-M-042 packs `9a84e8b`, `3c98108`, `73de894e`, `d87aecd1`). **Therefore the pixel pass on the CI PNGs was not executable from this sandbox.** The comparison below is **source-level and exact**: board HTML/CSS (inline values) vs the delivered heads' XAML/C# and `Resources/DesignTokens.xaml` **on the exact SHAs above** — fully determinate for structure, copy, tokens, and style values. A reviewer with network access can replay the pixel pass with the exact run/job/artifact coordinates in the table; every row below predicts what those PNGs will show.

**Task-3 lane red check (per PO relay):** `App tests + Windows + Android` **fails** on `4de6d1f1` — `tests/Kandoo.App.Tests/PhonePairConnectivityTests.cs(112,23): error CS1998` (async method lacks await; runs `50476224372`, `50476235674`). The screenshot and board-render jobs on that head are green; the failure is a test-compile issue, not visual.

**Dark-theme reference:** both boards are authored with light tokens inline only (no dark values in the `.dc.html` sources). The dark "expected" column therefore uses the app's established D-4/M-026 token ladder, which both delivered heads carry in `DesignTokens.xaml`: Cream `#FFF8E7`→DarkPage `#1F1710`, card `#FFFFFF`→DarkCard `#2A221C`, Wax `#F5E9C8`→DarkWax `#3D3225`, Ink `#2B1D0E`→DarkText `#F4EBDD`, Muted `#6B5A3E`/MutedDeep `#5A4630`→DarkMuted `#B9AC93`, Green `#256B43`→DarkGreen `#6FD096`, BorderStrong `#C9B88E`→DarkBorder `#8C7A68`, and the fixed Ink-on-Honey button pair kept in both themes.

## Differences — Invoice screen (`CreateInvoicePage` @ `0cc3d366` vs `Invoice.dc.html`)

| # | screen | element | expected (board) | found (delivered head) |
|---|---|---|---|---|
| 1 | Invoice (both themes) | item-row layout in کالاها card | one inline flex row: تگ رقمی / نام کالا / نوع (select) / رنگ (select) / تعداد (max-width 150 px) + «موجودی: [n]» + `+`/`−` | two-row 3-column grid (row 0: تگ/نام/تعداد; row 1: نوع/رنگ/قیمت واحد) plus a separate row for موجودی / جمع ردیف / buttons; تعداد spans a ⅓ column, not 150 px |
| 2 | Invoice (both themes) | «قیمت واحد (ریال)» field | not on board | present — read-only catalog-price entry in row 1 (addition) |
| 3 | Invoice (both themes) | نوع / رنگ controls | `<select>` dropdowns, placeholder «[گزینه‌های همین کالا]» | read-only `Entry`s with the same placeholder text; actual picking happens via the catalogue search-results list (`ProductResults`) — different control kind |
| 4 | Invoice (both themes) | customer-number switch | not on board; board copy says «فاکتور دیجیتال همیشه برای مشتری پیامک می‌شود.» (unconditional) | switch «فاکتور دیجیتال برای مشتری» (default ON) + when OFF a Review-coloured notice «فاکتور دیجیتال ارسال نمی‌شود؛ فروش بدون شماره‌ی مشتری ثبت می‌شود.» replaces the note — intentional per PO decision 2026-12-01 (OFF = sale without number); board sentence is conditional in the app |
| 5 | Invoice (both themes) | «جمع ردیف: —» line-total label | not on board | present next to the stock label (addition) |
| 6 | Invoice (both themes) | main column padding | `32 px` | `40,28` (app standard page padding) |
| 7 | Invoice (both themes) | elements below the CTA | none | `StatusLabel`, «کپی گزارش خطا» button, `CopyStatusLabel` — M-034 diagnostics (empty/hidden by default) (addition, functional) |

**Matches verified on the same head (light / dark mapping):** rail with active «فاکتورها» (`StoreSidebarSection.Invoices`), H1 «صدور فاکتور» 28 px bold, tabs (active: Honey `#F2A900` bg + Ink text both themes = fixed pair; disabled: Wax/DarkWax bg + `#6B5A3E`/DarkMuted text), cards (white `#FFFFFF`/DarkCard, radius 12, padding 20), fields (height 44, 1 px `#C9B88E`/DarkBorder, radius 8, font 16, white/DarkInput bg, Ink/DarkText text), stock label «موجودی: —» `#256B43`/DarkGreen 14 px bold, `+`/`−` buttons 44×44 radius 8 Wax/DarkWax, radios کارت‌خوان(checked)/کارت‌به‌کارت/نقدی + «چاپ فاکتور برای مشتری (اختیاری)», SMS note `#5A4630`/DarkMuted 14 px, CTA «صدور فاکتور» Honey/Ink 18 px bold, min-height 52, padding `40,12`, radius 8, page Cream/DarkPage bg, RTL, max-width 920. Board forbids typed technical ids — confirmed removed (`M047CreateInvoiceBoardTests` pins «شناسه عملیات»/«شناسه کالا» absent; catalogue data source instead).

## Differences — Pairing screen (`PhonePairPage` @ `4de6d1f1` vs `Phone-Pair.dc.html`)

| # | screen | element | expected (board) | found (delivered head) |
|---|---|---|---|---|
| 1 | Pairing (both themes) | header | full-width Ink `#2B1D0E` band, cream text 20 px / weight 800, «اتصال به فروشگاه» | no band — page uses `KandooTopBar` chrome + a plain `TitleStyle` label, 28 px, Ink/DarkText text, sitting inside the card |
| 2 | Pairing (both themes) | card | white `#FFFFFF`, radius 12, padding 16, wraps ONLY explainer + label + input + button | `CardStyle`: Wax `#F5E9C8`/DarkWax fill, radius 8, wraps the whole page content incl. title and footer note. (`BoardCardStyle` — white/radius-12 — exists in tokens but was not used) |
| 3 | Pairing (both themes) | «کد جفت‌سازی» label | 14 px, weight 600 | `SectionTitleStyle` = 20 px bold |
| 4 | Pairing (both themes) | code input chrome | height 44, 1 px `#C9B88E` border, radius 8, white bg, 16 px | bare `Entry`, no `FieldBorderStyle` wrapper — platform-default chrome, no bordered-field look |
| 5 | Pairing (both themes) | footer note | outside the card, 14 px, `#5A4630` | inside the card, `CaptionStyle` 12 px, colour inherits `BodyStyle` = Ink `#2B1D0E`/DarkText |
| 6 | Pairing (both themes) | input placeholder | «[کد]» | «کد جفت‌سازی» (duplicates the label; minor) |
| 7 | Pairing | CI screenshot availability | a capture of the delivered screen in each theme (like `Invoice-light/dark.png` for Task 1) | **none exists on this head** — no capture manifest includes the screen: `scripts/Capture-AppScreens.ps1` `$testedScreens` lists 14 screens without `PhonePair`; cwinb/windows/customer manifests likewise. Recommend the lane adds `PhonePair` to the capture list so the pixel pass has a source |

**Matches verified on the same head:** page bg Cream/DarkPage, RTL, explainer copy «کد جفت‌سازی را از صفحه‌ی «دستگاه‌ها» در ویندوز مرکزی فروشگاه بخوانید و اینجا بنویسید.» exact, note copy «سطح دسترسی شما را مدیر فروشگاه هنگام صدور کد تعیین کرده است.» exact, «اتصال» button Honey `#F2A900` bg + Ink text (fixed pair), radius 8, min-height 48 (`ButtonHeight`), full width, unpaired phones routed here by `RoleStartPages`.

## Bottom line

- **#176 (Invoice):** tokens, cards, fields, tabs, CTA and copy all match the board in both themes (via the token ladder for dark); the seven rows above are layout-structure and product-addition deltas — rows 2, 4, 5, 7 are additions (row 4 is PO-ruled), rows 1, 3, 6 are layout/control-kind deltas to confirm with C-WIN-B.
- **#177 (Pairing):** copy, page background and the «اتصال» button match; rows 1–5 are real style/structure deviations from the board (header band, card fill/radius, label size, input chrome, note placement/colour/size), row 6 minor, row 7 is an evidence gap (no CI capture of the screen at all). Separately the lane carries the red **CS1998** check noted above.

— C-DESIGN (M-047 Task 4; review only, no code change, no merge)
