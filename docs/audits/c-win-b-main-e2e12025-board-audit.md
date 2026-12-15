# C-WIN-B board audit — main `e2e12025` (T-006, 2026-12-14)

Scope: the nine store pages this lane owns — Products, Product editor, Customers, Returns,
Receivables, Devices, States, Accounting, Settings — against their boards in `docs/design/`,
re-run on the current main after #169 (`e2e12025`), plus the store-copy rules of M-025 §4 /
M-027 §3 / M-030 §4.

The T-005 delivery (the `ErrorDetailLabel` fix and its two gates) is already on main; this pass
re-derives the result from the shipped files, records the numbers, and reports one new finding of
the same class (`AppVersionStatusLabel`, fixed in this PR).

## 1. Method

- Board phrases: every text run of the nine boards is extracted after removing `<style>`,
  `<script>`, `<title>` and HTML comments, then normalised for Persian orthography
  (ي→ی, ك→ک, ZWNJ→space, harakat dropped, runs of whitespace collapsed). Runs containing a
  bracketed placeholder (`[…]`, `{…}`) are dropped — they are template slots, not copy.
- Haystacks: the page's `.xaml` + `.xaml.cs`; sidebar navigation labels are matched separately in
  `StoreSidebarHelper.cs`.
- Everything is compared verbatim; a phrase counts as covered only when the same characters appear
  in the shipped files.

## 2. Phrase fidelity

| Board | Page | Phrases | On page | Sidebar label | Row mapper | Approved replacement | M-024 §1 removal | Unexplained |
|---|---|---|---|---|---|---|---|---|
| `Products.dc.html` | `ProductsPage` | 19 | 14 | 3 | 1 | 1 | 0 | **0** |
| `Customers.dc.html` | `CustomersPage` | 14 | 11 | 3 | 0 | 0 | 0 | **0** |
| `Return.dc.html` | `ReturnsPage` | 18 | 14 | 4 | 0 | 0 | 0 | **0** |
| `Receivables.dc.html` | `ReceivablesPage` | 15 | 12 | 3 | 0 | 0 | 0 | **0** |
| `Devices.dc.html` | `DevicesPage` | 16 | 13 | 3 | 0 | 0 | 0 | **0** |
| `States.dc.html` | `StatesPage` | 16 | 10 | 5 | 0 | 1 | 0 | **0** |
| `Accounting.dc.html` | `AccountingPage` | 23 | 22 | 1 | 0 | 0 | 0 | **0** |
| `Product-Edit.dc.html` | `ProductEditorPage` | 18 | 13 | 4 | 0 | 1 | 0 | **0** |
| `Settings.dc.html` | `SettingsPage` | 25 | 15 | 3 | 0 | 1 | 6 | **0** |
| **9 boards** | | **164** | **124** | **29** | **1** | **4** | **6** | **0** |

- **Sidebar labels** («حسابداری», «صف بازبینی», «مشتری‌ها», «کالاها», «فاکتورها», «تنظیمات») are
  rendered once by `StoreSidebarHelper`, so they legitimately do not appear on the page files.
- **Row mapper**: «آماده فروش» is produced by `src/Kandoo.App/Logic/ProductRow.cs:129`, not typed into
  the products page.
- **Approved replacements** (each pinned by an existing gate, `CWinBDesktopBoardFidelityTests.cs:149-166`):
  «ورود از هلو» → «دریافت اطلاعات از نرم‌افزار دیگر» (`ProductsPage.xaml:39`), «وضعیت هاب» →
  «وضعیت سرویس کندو» (`SettingsPage.xaml:80`), «ارتباط با هاب قطع است» →
  «ارتباط با سرویس کندو برقرار نشد…» (`Logic/HubServiceMessages.cs:26`), «دلیل (الزامی)» →
  «دلیل (اختیاری)» (`ProductEditorPage.xaml:536`, Decision 121).
- **M-024 §1 removals**: the SMS panel (Faraz title, on/off, access key, sender line, panel balance,
  test send) is deliberately absent (Decision 100); enforced as `DoesNotContain` at
  `CWinBDesktopBoardFidelityTests.cs:129-144`. The read-only «پیامک» status row inside the service
  card stays (`SettingsPage.xaml:114`) because it is status, not configuration.

**Result: no unexplained gap in any of the nine boards.**

## 3. Geometry

| Board | `max-width` | Page `MaximumWidthRequest` | Padding | Width at runtime |
|---|---|---|---|---|
| Products | 980 px | 1020 | 40,28 | 1180 (list) |
| Customers | 980 px | 1080 | 40,28 | 1180 (list) |
| Return | 980 px | 980 | 40,28 | 1180 (list) |
| Receivables | 980 px | 980 | 40,28 | 1180 (list) |
| Devices | 880 px | 880 | 40,28 | 1180 (list) |
| States | 980 px | 980 | 40,28 | 1180 (list) |
| Accounting | 900 px | 980 | 40,28 | 1180 (list) |
| Product-Edit | 980 px | 880 | 40,28 | 960 (form) |
| Settings | 860 px | 860 | 40,28 | 960 (form) |

- The shipped width is **not** the XAML number: `StoreSidebarHelper.ApplyContentContainer` sets the
  content host to `ListContentMaxWidth = 1180` or `FormContentMaxWidth = 960`
  (`src/Kandoo.App/StoreSidebarHelper.cs:138-139`, chosen at `:214-215`), with the 220 px sidebar
  (`:219`). That is M-030 §4 and it is unchanged by the T-005/T-006 rounds.
- All nine pages carry the 40 px padding floor (M-030 §4); no page re-states a different value.

## 4. Dark mode

`AppThemeBinding` occurrences per page: Products 62, Customers 39, Returns 40, Receivables 22,
Devices 40, States 16, Accounting 118, Product editor 142, Settings 132.

Bare theme tokens (`TextColor="{StaticResource Ink}"` / `{StaticResource Wax}` with no
`AppThemeBinding`) across every `src/Kandoo.App/**/*.xaml`: **0**.

Back tab (D-4) is theme-aware in code: `KandooTopBar.cs:57-60` — light fill `#F5E9C8`, dark fill
`#3A3027`; measured contrast Ink `#2B1D0E` on `#F5E9C8` = 13.52:1, DarkText `#F4EBDD` on `#3A3027`
= 10.89:1 (recorded at `:55-56`).

## 5. Store-facing copy

Across the nine pages: «هاب» **0**, `HTTP ` **0**, `localhost` **0** in visible copy (the only «هاب»
left is a developer comment above the customers fix, `CustomersPage.xaml.cs:414`).

`exception.Message` inventory on the nine pages — six sites, all classified:

| Site | What happens | Store-safe because |
|---|---|---|
| `ProductsPage.xaml.cs:262` | passed to `UpdateEmptyState(errorMessage:)` | used only as a flag; the label is blanked (`EmptyStateErrorLabel.Text = string.Empty`, `:1007`) and the card shows `HubServiceMessages` |
| `ProductsPage.xaml.cs:904` | `DescribeGroupFailure` maps the Hub's code to Persian sentences | every branch returns Persian; default «مدیریت گروه‌ها ناموفق بود.» `:920` |
| `ReceivablesPage.xaml.cs:97` | same flag pattern as products | label text comes from the shared sentences |
| `DevicesPage.xaml.cs:115` | same flag pattern | same |
| `SettingsPage.xaml.cs:678` | `DiagnosticsStatusLabel` | developer row: `DiagnosticsCard` (`SettingsPage.xaml:485-619`) is `IsVisible = DevToolsGate.Enabled` (`SettingsPage.xaml.cs:32`) |
| `SettingsPage.xaml.cs:778` (was `:774`) | `AppVersionStatusLabel` — **finding, fixed in this PR** | was a shop line inside `HubStatusCard`; redaction removes secrets but not English, so the owner could read «بررسی ممکن نشد: Connection refused (…)». Now «نسخه فعلی: … — بررسی نسخه ممکن نشد.» and the technical string stays in `_lastError` → «کپی گزارش خطا» |

The error card itself (`ErrorStateCard`, `SettingsPage.xaml:35`; title `:42`, detail `:47`) prints the shared sentences only:
`ErrorDetailLabel` is `HubServiceMessages.UnavailableSubtitle` on the offline path
(`SettingsPage.xaml.cs:344`) and `UnexpectedSubtitle` on the backup, restore and restore-verify
paths (`:415`, `:466`, `:513`).

Gates for this class, all in `tests/Kandoo.App.Tests/CWinBStoreFacingCopyTests.cs`:
`NoStoreScreenSaysHub` (:46), `NoStoreScreenPrintsATechnicalValue` (:55),
`StatesScreenUsesTheSharedServiceStoryAndKeepsTheDetailInTheReport` (:73),
`NoStoreScreenAssignsAnExceptionMessageToAVisibleLabel` (:85),
`SettingsErrorCardUsesTheSharedSentencesInsteadOfTheExceptionText` (:94), and new
`NoStoreLabelPrintsARedactedExceptionMessage` (:103) — a redacted exception is still a technical
string, so only the dev-gated rows may receive one.

**Out of this lane (flagged, not touched):** 16 further `… .Text = … exception.Message` sites live on
pages owned elsewhere — `MainPage` 6, `ReviewQueuePage` 4, `InvoiceDetailsPage` 3, `CrashReportPage` 2,
`CreateInvoicePage` 1. They are the same M-025 §4 class; the review queue's ownership is still the
open question `Q-M030-S5-REVIEW-QUEUE-OWNER`.

## 6. Evidence pictures for these pages

- `kandoo-design-evidence-app-screens` → `artifacts/design-evidence/screens/<Screen>-<theme>.png`
  for `Products`, `Product`, `Customers`, `Return`, `Receivables`, `Devices`, `States`, `Accounting`,
  `Settings`, each in `-light` and `-dark` (`scripts/Capture-AppScreens.ps1:45-46`).
- `kandoo-windows-screens-c96` → `artifacts/screens/<Screen>.png` for `Products.png`, `Product.png`,
  `Settings.png`, `Devices.png`, `States.png` (`scripts/Capture-WindowsScreens.ps1:34-44`).
- Dark-mode proof for the D-4 back tab and the Moon/Sun toggle: `States-dark.png`, `Settings-dark.png`.

## 7. Honest limits

- No .NET SDK in the environment this audit ran in, so nothing here is a local test run; the
  shipped-file scan is paired with the CI run on the head that carries it.
- The PNG artifacts cannot be downloaded in that environment, so this document makes **no**
  pixel-level or eyeball claim: the pictures above are named for the PM/PO to look at.
- The board files are PM-owned and are not edited here; where a PO ruling supersedes a board
  (M-024 §1, M-025 §4, M-027 §3, M-028 §7) the gate enforces the approved replacement.
