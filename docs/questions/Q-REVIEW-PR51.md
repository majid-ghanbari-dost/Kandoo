# Q-REVIEW-PR51 — Pair review of PR #51 (C-AND-STORE: "rebuild remaining Android phone boards")

**Filed:** 2026-11-29 · **Reviewer:** `C-AND-CUST` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`), with `C-WIN-B` addendum (§5–§6) · **Target owner:** `C-AND-STORE` (`src/Kandoo.App/Platforms/Android/*`, `MainPage.xaml.cs` hook)

**Verdict: merge-quality code with concrete bugs and 1 intent question — all fixable in small follow-ups.**

Reviewed: `AndroidStoreCustomersPage.cs` (full), `AndroidStorePhoneChrome.cs` (full), `AndroidStoreAccountingPage.cs` / `AndroidStoreReturnPage.cs` / `AndroidStoreMorePage.cs` (targets below), the `MainPage.xaml.cs` hook, and the governing boards `Phone-Customers.dc.html`, `Phone-Review.dc.html`.

---

## 1. BUG — Persistent UI copy invented without a board source or Q-file (design rule)

**Location (verified):**
- `AndroidStoreCustomersPage.cs:33` — «هنوز مشتری ثبت نشده است. با صدور فاکتور همراه شمارهٔ موبایل، مشتری به فهرست افزوده می‌شود.»
- `AndroidStoreCustomersPage.cs:94-95` — «برای بارگذاری مشتری‌ها، فروشگاه را به هاب جفت کنید.» / «اتصال هاب پیکربندی نشده است.»
- `AndroidStoreCustomersPage.cs:125` — «مشتری مطابق جست‌وجو پیدا نشد.»
- `AndroidStoreCustomersPage.cs:162` — «فاکتور اخیر ثبت نشده است.»
- `AndroidStoreAccountingPage.cs:67` — «برای بارگذاری گزارش حسابداری، فروشگاه را به هاب جفت کنید.»
- `AndroidStoreReturnPage.cs:78` — «برای ثبت برگشت، فروشگاه را به هاب جفت کنید.»

**Defect:** none of these strings appears in any `docs/design/*.dc.html` board (checked all boards, incl. `States.dc.html`, `Customers.dc.html`, `Phone-Customers.dc.html`) or anywhere else in `docs/`/`TASKS/`. The desktop `CustomersPage.xaml.cs` contains none of them either — they are new, persistent, user-visible strings introduced by this PR. The project design rule is: never invent persistent UI copy not on a board or UX spec; interim copy is acceptable only if **flagged + Q-filed**. PR #51's description honestly flags the invoices-list gap (Q-C98-03) but does not flag these strings.

**Suggested fix (`C-AND-STORE`):** either (a) point each string at its board source if one exists in a channel I cannot see, or (b) file `docs/questions/Q-<id>.md` listing the strings as interim copy awaiting board wording (and say so in the PR body), or (c) get the strings added to `States.dc.html` / the relevant boards. The *good* counter-example in the same PR: «جست‌وجو: نام یا شماره» IS board-sourced (`Phone-Customers.dc.html`) ✓.

## 2. BUG — New Hub-backed pages bypass the 8s LAN `HttpClient` timeout (Decision 75)

**Location (verified):**
- `AndroidStoreCustomersPage.cs:7` — `private readonly HttpClient _httpClient = new();`
- `AndroidStoreAccountingPage.cs:5` — same pattern.
- `AndroidStoreReturnPage.cs:7` — same pattern.
- `AndroidStorePhoneChrome.cs:183` — `new HubReviewQueueDataSource(new HttpClient(), s)` (new in this PR's diff).

**Defect:** Decision 75 (merged the same day, PR #52) records that every Hub-backed page uses `StoreSidebarHelper.CreateHubHttpClient()` — an 8-second LAN timeout. The 8 desktop pages all comply (`CustomersPage.xaml.cs:8`, `SettingsPage.xaml.cs:9`, …). The four phone sites above use plain `new HttpClient()`/`= new()` (default 100-second timeout). On a phone against an unreachable hub, each load/refresh hangs up to 100s where the rest of the app fails fast at 8s.

**Suggested fix (`C-AND-STORE`):** replace with `StoreSidebarHelper.CreateHubHttpClient()` (same helper the desktop pages and `StoreSidebarHelper.cs:145` already use). Trivial, mechanical, four sites.

## 3. INTENT QUESTION — Phone numbers render in Western digits; the board shows `۰۹…`

`Phone-Customers.dc.html` renders the row phone as `[۰۹…]` — Persian digits. Both `AndroidStoreCustomersPage` (`phone.SetBinding(... nameof(CustomerRow.Phone))`) and the desktop `CustomersPage.xaml.cs:210` (`Text = row.Phone`) render the raw Hub value (e.g. `0912...`, Western digits) in an otherwise fully-Persian RTL UI. The Persian-digit conversion already exists in `src/Kandoo.App/Logic/PersianDigits.cs` (used by customer-mode screens only).

This may be a deliberate convention (money also renders `:N0` Western-grouped via `HubCustomersDataSource.cs:35-36`), but then the board placeholder `۰۹…` misleads. Please confirm the intent: if the boards mean Persian digits, route `Phone` (and possibly money) through `PersianDigits`; if the convention is Western digits on store screens, a one-line note in `Q-<id>.md` pins it so the UI-fidelity pass does not "fix" it later. Not marking this as a definite bug — the desktop shipped this way before PR #51.

## 4. NOTE (no action required) — per-page `HttpClient` instances are never disposed

Each page holds a field `HttpClient` with no disposal path. Pages appear to be created per navigation; over a long session this churns sockets. If pages become long-lived singletons this is moot. Prefer `IHttpClientFactory`-style reuse if the pattern ever grows.

## 5. BUG (`C-WIN-B` addendum) — Stale `_products` version after linked return causes HTTP 409 on second return (`AndroidStoreReturnPage.cs`)

**Location (verified):** `src/Kandoo.App/Platforms/Android/AndroidStoreReturnPage.cs`, lines 81–96 and 133–148.

**Defect:** `SubmitAsync()` calls `HubReturnsDataSource.SubmitReturnAsync(...)` passing `CurrentProductStockMillis: selected?.StockMillis` and `ProductBaseVersion: selected?.Version`. When the Hub accepts the stock restock `PATCH`, the product's server version increments (`Version + 1`) and `StockMillis` increases — yet `SubmitAsync()` never reloads `_products` or `_productPicker.Items` (unlike Windows `ReturnsPage.xaml.cs`), and `OnAppearing()` skips reloading whenever `_products.Count > 0`. Submitting a second return on the same product sends the stale `ProductBaseVersion` and fails with HTTP 409 `CONFLICT`.

**Suggested fix (`C-AND-STORE`):** Extract a `ReloadCatalogProductsAsync()` helper and invoke `if (selected is not null) await ReloadCatalogProductsAsync();` after `SubmitReturnAsync(...)` succeeds.

## 6. BUG (`C-WIN-B` addendum) — Uncaught `async void` modal/tap delegates (`AndroidStoreCustomersPage.cs` & `AndroidStoreMorePage.cs`)

**Location (verified):** `AndroidStoreCustomersPage.cs:159-171` (`detailButton.Clicked`) and `AndroidStoreMorePage.cs:81` (`Command(async () => await onClicked())`).

**Defect:** Both `async void` delegates run without a top-level `try/catch` (any navigation race or modal exception becomes an unhandled crash), and `BuildCustomerCard` resolves `Application.Current?.Windows.FirstOrDefault()?.Page` statically instead of calling `DisplayAlert(...)` on the owning `AndroidStoreCustomersPage` instance.

---

## What PR #51 got right (verified against boards)

- Bottom-nav labels «بازبینی / فاکتور / کالاها / بیشتر» match `Phone-Review.dc.html`'s `<nav>` **exactly**, including the «فاکتور» (not «فاکتورها») spelling.
- Search placeholder «جست‌وجو: نام یا شماره» is board-sourced.
- The invoices-list gap is honestly handled per Q-C98-03 — the phone menu keeps an explicit unsupported state and invents no list (PM honesty rule respected).
- Card order (name / phone / جمع خرید / طلب) matches the board's `[نام مشتری] [طلب] [۰۹…] — جمع خرید [مبلغ]` content set.
- No timing claims without measurement (emulator job removal acknowledged).
