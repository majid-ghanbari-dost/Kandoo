# C-WIN-B post-#118 board audit (T-005, 2026-12-10)

**Audited tree:** main `028267d` (app-code tip; the two commits above it — `08adb46`, the STATUS
refreshes and `64b285f` — are docs-only). **Scope:** the nine C-WIN-B store pages and the shared
chrome they render (`KandooTopBar.cs`, `StoreSidebarHelper.cs`), against the thirteen desktop
boards in `docs/design/`.

**Method, and its limit.** This sandbox has no .NET SDK, so nothing here is a local test run: the
audit re-implements the repo's own gates over the tree (board-phrase fidelity, bare-binding,
container shape, copy rules), reads the diffs that #118's squash (`8347e1d`) introduced on top of
`972b129`, and cross-checks CI. Main's CI on `028267d` is **11 success + Stage-2 skipped by
design, 0 failures**, which already covers `CWinBDesktopBoardFidelityTests`,
`CWinBUiFidelityBoardAuditTests`, `M026ThemeTextContrastTests` and `M030ContainerShapeTests`. No
pixel-level claim is made: the capture artifacts are downloadable only from the CI runner.

## 1. Board phrases — 249 checked, 0 missing

Each board's Persian text was extracted, placeholders (`[کد]`, `[نام کالا]`, …) dropped, and every
phrase looked up in the shipped page XAML/code-behind plus `StoreSidebarHelper.cs`.

| Result | Count | Examples |
|---|---|---|
| Present verbatim in the shipped screen | 234 | «همه‌چیز بررسی شده است», «کالای جدید», «موجودی کم» |
| Present as an approved replacement | 4 | `States` «ارتباط با هاب قطع است» → «ارتباط با سرویس کندو برقرار نشد»; `Settings` «وضعیت هاب» → «وضعیت سرویس کندو»; `Product-Edit` «دلیل (الزامی)» → «دلیل (اختیاری)»; `Products` «ورود از هلو» → «دریافت اطلاعات از نرم‌افزار دیگر» |
| Deliberately removed by M-024 §1 (SMS panel) | 6 | «پیامک (فراز اس‌ام‌اس)», «کلید دسترسی», «موجودی پنل», … |
| Extraction artefacts, not real phrases | 5 | `[نام کالا] × [تعداد فروخته‌شده]`, `سطح: [سطح دسترسی]`, `&nbsp; فقط برای مدت کوتاه معتبر است.` |

The remaining three artefacts are inside bracketed placeholders that the fidelity gate also skips,
so the shipped screens are phrase-faithful to their boards apart from the four replacements the PO
ordered.

## 2. Geometry — board value, page value, shipped value

`StoreSidebarHelper.ApplyContentContainer` (from #128) sets the content column's
`MaximumWidthRequest` at runtime: 1180 for lists/tables, 960 for forms and Home, with a 40 px
horizontal floor. The page XAML still carries its board-era widths, which the helper overwrites.

| Page | Board `max-width` | Page XAML | Shipped at runtime | Governing ruling |
|---|---|---|---|---|
| Products | 980 | 1020 | 1180 | M-030 §4 (list) |
| Customers | 980 | 1080 | 1180 | M-030 §4 (list) |
| Returns | 980 | 980 | 1180 | M-030 §4 (list) |
| Receivables | 980 | 980 | 1180 | M-030 §4 (list) |
| Devices | 880 | 880 | 1180 | M-030 §4 (list) |
| States | 980 | 980 | 1180 | M-030 §4 (list) |
| Accounting | 900 | 980 | 1180 | M-030 §4 (list) |
| Product editor | 980 | 880 | 960 | M-030 §4 (form) |
| Settings | 860 | 860 | 960 | M-030 §4 (form) |

**Padding** moved from the boards' 32 px to 40 px on every page: that is M-030 §4's horizontal
floor ("always at least 40 px clear of the sidebar and the window edge"), not a drift.

**Conclusion:** the container delta is the PO's ruling overriding the boards, and it is identical
before and after #118 — #118 did not move the rendered widths, it only stopped restating them in
XAML (the per-page copies this lane had added were dropped at the rebase in favour of the single
central implementation). `M030ContainerShapeTests` now pins the page shape the helper needs, so a
page cannot silently fall out of the ruling.

## 3. Chrome

- **Back tab (D-4):** theme-aware, light `#F5E9C8`, dark `#3A3027`, label Ink/DarkText; the boards'
  fixed cream tab is superseded by the PM ruling recorded in `docs/pm-log/2026-12-08.md`.
- **Brand mark (M-028 §1):** the rail header shows the owner's logo left of «کندو» on every store
  screen — one component, so all nine pages inherit it.
- **Stepper captions (M-030 §2)** and the contrast ladder (M-026 §2) are unchanged by #118 and
  covered by `M026ThemeTextContrastTests`.

## 4. Regression scan after the #118 merge

| Check | Result |
|---|---|
| Dark-aware `AppThemeBinding` per page, #128 → #118 | 33→62 Products · 110→142 Product editor · 126→132 Settings · all others equal — no dark-mode regression |
| Bare `Ink`/`Wax` bindings anywhere in `src/**/*.xaml` | **0** |
| «هاب», `HTTP `, `localhost` on the nine screens | 0 in visible copy (one developer comment mentions the old port) |
| Container shape on all eleven rail pages | conforms (pinned by `M030ContainerShapeTests`) |

## 5. Finding — and the fix in this branch

**The Settings error card printed the raw exception to store staff.** Four catch blocks assigned
`ErrorDetailLabel.Text = exception.Message;` inside `ErrorStateCard`, which is *not* dev-gated: the
owner would read e.g. `Connection refused (localhost:49519)` directly under «سرویس کندو در دسترس
نیست». `HubServiceMessages` — the file that documents this exact rule ("a raw English exception
message … must NOT appear on screen") — was bypassed.

It is a merge regression, not an old defect: `972b129` (main before #118) has **0** such
assignments, `8347e1d` (#118) has **4**. The literal-based copy gate could not see it because the
leak is a variable, not a string literal.

Fixed here: the card now shows `HubServiceMessages.UnavailableSubtitle` for an unreachable service
and `HubServiceMessages.UnexpectedSubtitle` for backup/restore/printer failures, while the
technical string stays in `_lastError` and therefore in «کپی گزارش خطا».
`SettingsErrorCardUsesTheSharedSentencesInsteadOfTheExceptionText` and
`NoStoreScreenAssignsAnExceptionMessageToAVisibleLabel` (both in `CWinBStoreFacingCopyTests`) make
the shape impossible to reintroduce on any of the nine pages.

## 6. Evidence pictures to look at

Captured by the run of this branch's head (`Windows app and screenshots`), artifact
**`kandoo-design-evidence-app-screens`**, files `…/screens/<Screen>-<theme>.png` — the nine pages
this task owns:

`Products-light.png`, `Products-dark.png`, `Product-light.png`, `Product-dark.png`,
`Customers-light.png`, `Customers-dark.png`, `Return-light.png`, `Return-dark.png`,
`Receivables-light.png`, `Receivables-dark.png`, `Devices-light.png`, `Devices-dark.png`,
`States-light.png`, `States-dark.png`, `Accounting-light.png`, `Accounting-dark.png`,
`Settings-light.png`, `Settings-dark.png`.

Single-theme set (artifact `kandoo-windows-screens-c96`, `…/screens/<Screen>.png`): `Products.png`,
`Product.png`, `Settings.png`, `Devices.png`, `States.png` (plus the four screens this lane does not
own). Dark-mode proof for the D-4 tab is `States-dark.png` / `Settings-dark.png` — the tab and the
moon/sun toggle are in the same header row.

`docs/evidence/` still holds exactly one directory (`9a84e8b`); this task adds none.
