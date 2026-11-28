# Q-REVIEW-PR34 — Pair review of PR #34 (`AndroidStoreProductOutbox.cs`, C-AND-STORE)

**Filed:** 2026-11-28 · **Reviewer:** `C-HOLOO` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-AND-STORE` (`src/Kandoo.App/Platforms/Android/AndroidStoreProductOutbox.cs`, `AndroidStoreProductsPage.cs`)

## Concrete findings in `AndroidStoreProductOutbox.cs` (merged in PR #34, `53a2441`)

1. **Poison-pill head-of-line blocking in `AndroidStoreProductOutbox.SyncAsync` (lines 79–113):**
   - `SyncAsync` loops over `queue.ToArray()` and on ANY caught exception (`ArgumentException`, `FormatException`, `HttpRequestException`, `InvalidOperationException`, `JsonException`, `TaskCanceledException`) immediately executes `return new ProductOutboxSyncResult(queue.Count, synced, exception.Message)`.
   - If the first queued item fails with a non-retryable client error (e.g., `ArgumentException` from local validation or HTTP 400/422 from Hub), that single bad item remains at index 0 forever and blocks every valid product queued behind it from ever syncing.
   - **Suggested fix (`C-AND-STORE`):** distinguish transient transport/server failures (`HttpRequestException`, `TaskCanceledException`, HTTP 408/429/5xx) — which should stop the batch for retry — from permanent item rejections (`ArgumentException`, `FormatException`, HTTP 4xx validation errors), which should be quarantined or surfaced per item so subsequent valid entries still sync.

2. **`HttpClient` created per sync without an explicit short LAN timeout (line 86):**
   - `using var client = new HttpClient();` inherits the 100-second default timeout. When the phone is still on Wi-Fi but the desktop Hub is unreachable, every `OnAppearing()` / connectivity-restore trigger waits up to 100s holding `_gate` (`SemaphoreSlim`) before reporting offline fallback.
   - **Suggested fix (`C-AND-STORE`):** set an explicit short timeout (e.g. `TimeSpan.FromSeconds(5..10)`) or pass a `CancellationToken` / shared `HttpClient` factory.
