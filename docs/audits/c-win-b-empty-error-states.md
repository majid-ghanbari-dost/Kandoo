# C-WIN-B — BACKLOG item 5: empty/error states and store-facing copy (audit)

Item under test: `docs/BACKLOG.md` → **C-WIN-B item 5** — *"Empty/error states for every list; RTL and title-bar buttons on the right (verify)."*

Rulings applied: **M-025 §4** (a store screen says «سرویس کندو در دسترس نیست» and nothing technical), **M-027 §3** (every store-facing «هاب» becomes «سرویس کندو»), **M-031 §1–§2** (the back control moved into the page frame at the LEFT corner of the content container — this supersedes the "title-bar buttons on the right" half of the backlog line, which described the old system title bar).

Every row below was read from the shipped files on this branch, not from a board. No screenshot is claimed: the light/dark captures come from the M-027 §1 screenshot index (C-PLAT/C-HOLOO, PR #129) and are not produced by this lane.

## 1. List screens: empty state and error state

| Screen | Empty state | Error state | Retry | Copy report |
|---|---|---|---|---|
| Products (`ProductsPage`) | `EmptyState` + «هیچ کالایی یافت نشد» and a search/filter-specific subtitle | `EmptyState` turns into the error card (`EmptyStateTitleLabel` = `HubServiceMessages.UnavailableTitle` / `UnexpectedTitle`) | `RetryLoadButton` | `CopyReportButton` |
| Customers (`CustomersPage`) | `EmptyState` + `EmptyTitleLabel` / `EmptySubtitleLabel` | same card pattern; `EmptyStateErrorLabel` stays empty by M-025 §4 | `RetryLoadButton` | yes |
| Invoices (`InvoicesListPage`) | `EmptyState` (honest: the Hub has no listing route yet — see §3) | not applicable: the page never calls the network, so there is nothing to fail | — | — |
| Returns (`ReturnsPage`) | the returned-events card hides itself when this device has no records (a form page, not a list) | `StatusLabel` in Review colour + `CopyErrorButton` | `RetryReturnsButton` | yes |
| Receivables (`ReceivablesPage`) | `EmptyState` + title/subtitle | error card with `EmptyErrorLabel` | `Retry` | yes |
| Devices (`DevicesPage`) | `EmptyState` + title/subtitle | error card; offline → `HubServiceMessages.UnavailableTitle` | `Retry` | yes |
| States (`StatesPage`) | `EmptyCard` «همه‌چیز بررسی شده است» | `HubDownCard` («ارتباط با سرویس کندو برقرار نشد») and `CrashErrorCard` | `RetryButton` | `CopyReportButton` |
| Accounting (`AccountingPage`) | per-table `BuildEmptyTableMessage` («هنوز سندی در دفتر روزنامه ثبت نشده است.» and three siblings) | `ErrorStateCard` with title/detail | `RetryAccountingButton` | `CopyReportButton` |

## 2. Store-facing copy fixed in this round

| File | Before | After |
|---|---|---|
| 9 C-WIN-B pages (XAML + code-behind) | «هاب» in ~50 strings (status labels, empty-state copy, semantic descriptions for screen readers, group-management messages) | «سرویس کندو» (M-027 §3) |
| `StatesPage` probe | «ارتباط با هاب برقرار است (http://127.0.0.1:54573/health — HTTP 200)» | «ارتباط با سرویس کندو برقرار است.» |
| `StatesPage` probe | «هاب پاسخ خطا برگرداند: HTTP 500.» | «سرویس کندو پاسخ درستی نداد.» |
| `StatesPage` probe | «… هنوز قطع است: {exception.Message}» | «ارتباط با سرویس کندو هنوز برقرار نشد.» |
| `StatesPage` copy | «… مسیر پوشهٔ گزارش‌ها (C:\…) در حافظه موقت کپی شد.» | «خلاصهٔ وضعیت در حافظهٔ موقت کپی شد.» |
| `ReturnsPage` lookup | «مسیر خواندن اقلام فاکتور در هاب در دسترس نبود (HTTP 404)» | «… در سرویس کندو در دسترس نبود؛ ردیف برگشتی را با تعداد و دلیل ثبت کنید.» |
| `DevicesPage` label | «نشانی شبکه محلی هاب برای گوشی (HTTPS غیر از localhost)» | «نشانی سرویس کندو در شبکهٔ محلی برای گوشی» |
| `AccountingPage` copy | three strings carrying the internal code `C-94 v0` and the word «هاب» | plain Persian, no code name |
| 18 action-failure statuses (product editor, returns, devices, settings) | «… ناموفق بود: {exception.Message}» | «… ناموفق بود.» — the detail stays in `_lastError` and reaches support through the copy-report button |

## 3. Honest gaps (not claimed as done)

- **«فاکتورها» is a stub because the Hub has no listing route.** `HubInvoiceApiEndpoints.cs` maps only `POST …/invoices/drafts`, `POST …/invoices/{id}/items` and `POST …/invoices/{id}/issue`. The page says so instead of pretending an empty list means "no invoices". The route is the C-99 / Hub owner's work (#124's documented blocker), not a screen defect this lane can fix.
- **`AccountingPage` summary numbers are still the C-94 v0 aggregate** — sales by method and totals render; per-item top-sellers need the missing item projection. The screen states that in plain Persian instead of leaving an empty table with no explanation.
- **The dark/light capture of these states is not produced here.** `CWinBStoreFacingCopyTests` and the existing per-page tests pin the structure and the copy; the pixels come from the M-027 §1 index.

## 4. Gates that keep this from regressing

- `tests/Kandoo.App.Tests/CWinBStoreFacingCopyTests.cs` — no string literal in the nine C-WIN-B pages may contain «هاب», `HTTP ` or `localhost`; the states screen must keep the four ruled sentences and the diagnostics record.
- `tests/Kandoo.App.Tests/M027SettingsStoreSurfaceTests.cs` — the Settings-specific half (already on this branch).
- `tests/Kandoo.App.Tests/CWinBUiFidelityBoardAuditTests.cs` — updated to the new states-screen copy («ارتباط با سرویس کندو برقرار نشد»).
