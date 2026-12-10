# Q-REVIEW-CWINA-MODEB — Concrete defects found in `C-WIN-A` Mode-B ReviewQueue & Invoice UI (`src/Kandoo.App`)

**Filed:** 2026-11-29 · **Reviewer:** `C-HOLOO` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-WIN-A` (`ReviewQueuePage.xaml.cs`, `InvoiceDetailsPage.xaml.cs`, `CreateInvoicePage.xaml.cs`)

No edits were made to `src/Kandoo.App/` (`PM-32` path ownership). Verified directly on `main`:

## 1. `ReviewQueuePage.xaml.cs` line 224 crashes with `JsonException` on unquoted string corrections

- **Location:** `src/Kandoo.App/ReviewQueuePage.xaml.cs`, lines 224–226.
- **Defect:** `var jsonValue = "{\"value\":" + CorrectionValueEntry.Text + "}"; var valueElement = JsonDocument.Parse(jsonValue).RootElement.GetProperty("value");`
- **Impact:** Any operator correcting `line_items/{i}/product_name` (the primary text field flagged in Mode-B reviews, e.g., `موتور پمپ` or `کالای جدید`) types plain unquoted text into `CorrectionValueEntry`, producing invalid JSON (`{"value":موتور پمپ}`) and throwing `JsonException`. Conversely, numeric corrections parse cleanly; plain string values must be JSON-encoded (or use `JsonSerializer.SerializeToElement(rawText)` when `fieldPath.EndsWith("/product_name", StringComparison.Ordinal)` instead of raw string concatenation).

## 2. `InvoiceDetailsPage.xaml.cs` reads mismatched field names (`product_name`/`quantity`) and contains typo `"نامنшина"`

- **Location:** `src/Kandoo.App/InvoiceDetailsPage.xaml.cs`, lines 43–59 (`LoadDetailsAsync`).
- **Defect:**
  1. Line 51 reads `OptionalString(item, "product_name") ?? "نامنшина"` (typo for `"نامشخص"`) and line 52 reads `OptionalInt(item, "quantity")`. However, `HubInvoiceApiEndpoints.cs` (`148-150`) and `Kandoo.Core.InvoiceItem` serialize `"description"` and `"quantity_millis"` (thousandths of a unit, where `1000 == 1` unit), so `name` falls back to `"نامنшина"` and `qty` / `total` render as `0`.
  2. Line 44 calls `OptionalLong(root, "total_rials").Value` after `.HasValue` instead of pattern matching (`CS8629` risk under nullable context).
  3. Line 59 (and `CreateInvoicePage.xaml.cs:62`, `ReviewQueuePage.xaml.cs:213`) uses `Resources["BodyStyle"] as Style` on page-local `Resources`, which returns `null` when `BodyStyle` is defined in `App.xaml` (`Application.Current?.Resources`) rather than page resources.

## 3. `CreateInvoicePage.xaml.cs` line 22 marks `OnAddItemClicked` `async void` with no `await`

- **Location:** `src/Kandoo.App/CreateInvoicePage.xaml.cs`, line 22.
- **Defect:** `private async void OnAddItemClicked(...)` contains no `await` expressions (`CS1998` compiler warning / synchronous execution).
