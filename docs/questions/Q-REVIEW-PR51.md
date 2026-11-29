# Q-REVIEW-PR51 — Pair review of PR #51 (`Platforms/Android/AndroidStore*.cs`, C-AND-STORE)

**Filed:** 2026-11-29 · **Reviewer:** `C-WIN-B` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-AND-STORE` (`src/Kandoo.App/Platforms/Android/AndroidStore*.cs`)

## 1. Stale `_products` version after linked return causes second return to fail with HTTP 409 (`AndroidStoreReturnPage.cs`)

- **Location:** `src/Kandoo.App/Platforms/Android/AndroidStoreReturnPage.cs`, lines 81–96 and 133–148.
- **Defect:** `SubmitAsync()` calls `HubReturnsDataSource.SubmitReturnAsync(...)` passing `CurrentProductStockMillis: selected?.StockMillis` and `ProductBaseVersion: selected?.Version`. When the Hub accepts the stock restock `PATCH`, the product's server version increments (`Version + 1`) and `StockMillis` increases — yet `SubmitAsync()` never reloads `_products` or `_productPicker.Items` (unlike `ReturnsPage.xaml.cs` on Windows), and `OnAppearing()` skips reloading whenever `_products.Count > 0`. Submitting a second return on the same product sends the stale `ProductBaseVersion` and fails with HTTP 409 `CONFLICT`.
- **Suggested fix (`C-AND-STORE`):** Extract a `ReloadCatalogProductsAsync()` helper and invoke `if (selected is not null) await ReloadCatalogProductsAsync();` after `SubmitReturnAsync(...)` succeeds.

## 2. Default 100s `HttpClient` timeout freezes phone boards when LAN Hub drops

- **Location:** `AndroidStoreReturnPage.cs:7`, `AndroidStoreCustomersPage.cs:7`, `AndroidStoreAccountingPage.cs:5`.
- **Defect:** All three new phone pages construct `new HttpClient()` (100-second .NET default timeout) instead of `StoreSidebarHelper.CreateHubHttpClient()` (8-second LAN timeout), causing phone UI loads/submits to hang for 100 seconds when the shop Wi-Fi or Windows Hub goes offline.

## 3. Uncaught `async void` event handler and `Windows.FirstOrDefault()` modal lookup (`AndroidStoreCustomersPage.cs`)

- **Location:** `src/Kandoo.App/Platforms/Android/AndroidStoreCustomersPage.cs`, lines 159–171 (`BuildCustomerCard`) and `src/Kandoo.App/Platforms/Android/AndroidStoreMorePage.cs`, line 81 (`Command(async () => await onClicked())`).
- **Defect:** `detailButton.Clicked` and `TapGestureRecognizer.Command` execute `async void` delegates without a top-level `try/catch` (any navigation race or modal exception becomes an unhandled crash), and `BuildCustomerCard` resolves `Application.Current?.Windows.FirstOrDefault()?.Page` statically instead of calling `this.DisplayAlert(...)` on the owning `AndroidStoreCustomersPage` instance.
