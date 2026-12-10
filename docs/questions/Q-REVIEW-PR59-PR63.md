# Q-REVIEW-PR59-PR63 — Pair review of PR #59 (`C-WIN-B`: Returns & Diagnostics) and PR #63 (`C-PLAT`: `HubReplicationWorker` failure handling)

**Filed:** 2026-11-29 · **Reviewer:** `C-HOLOO` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`)  
**Scope:** Non-overlapping code verification complementing `Q-REVIEW-PR66.md` (`StorePageDiagnostics` PII redaction) and `Q-REVIEW-PR40-PR41.md`.

---

## Part 1 — PR #59 (`C-WIN-B`: `src/Kandoo.App/Logic/HubReturnsDataSource.cs`, `ReturnsPage.xaml.cs`)

**Verdict: PASS on fail-closed UX & immutable ledger, with 1 concrete bug on the HTTP 404 stock-adjustment fallback.**

### 1. BUG — 404 fallback in `SubmitReturnAsync` overwrites the product's real `specification` field (`IncludeSpecification: true`)

- **Location:** `src/Kandoo.App/Logic/HubReturnsDataSource.cs:254-268` (`SubmitReturnAsync`) + `src/Kandoo.App/Logic/HubProductEditorDataSource.cs` (`UpdateProductDetailedAsync`).
- **Defect:** Because `POST /v1/stores/{store_id}/invoices/{invoice_number}/returns` does not yet exist on Hub (`src/Kandoo.Hub/HubInvoiceApiEndpoints.cs`), every return linked to an inventory product hits the HTTP `404` fallback:
  ```csharp
  await editor.UpdateProductDetailedAsync(
      new ProductEditorUpdateRequest(
          ProductId: input.ProductId!,
          BaseVersion: baseVersion,
          StockMillis: nextStock,
          Specification: $"برگشت فاکتور {input.InvoiceNumber.Trim()}: {input.Reason.Trim()}",
          IncludeSpecification: true,
          OperationId: $"{operationId}-stock"),
      cancellationToken);
  ```
  Setting `IncludeSpecification: true` replaces the product's catalog `specification` (technical specs, dimensions, or Holoo's `UNCONFIRMED_STOCK | ...` marker exported by `HolooProductCatalogExporter`) with the return reason of the latest return event! A second return overwrites the first return note and any genuine product specification is permanently lost.
- **Suggested fix (`C-WIN-B`):** Drop `Specification` and set `IncludeSpecification: false` (omit `specification` from the `PATCH` payload) in `HubReturnsDataSource.SubmitReturnAsync` — the return reason already lives append-only in `kandoo.return-events.v1.jsonl` (`ReturnEventRecord.Reason`). Keep `OperationId: $"{operationId}-stock"`. Add a unit test with a stub `HttpMessageHandler` asserting that a 404 on `/returns` produces a `PATCH /products/{id}` without `"specification"` in the JSON body.

### 2. NOTE — Hub missing read/return invoice routes (verified accurate degradation)

- `ReturnsPage.xaml.cs` and `HubReturnsDataSource.TryLoadInvoiceLinesAsync` (`GET /v1/stores/{store_id}/invoices/{invoice_number}`) handle HTTP `404` cleanly without throwing or deleting invoices (`HubInvoiceApiEndpoints.cs` maps `service-types`, `drafts`, `items`, `issue` only). Once Hub adds `GET .../invoices/{id}` and `POST .../invoices/{id}/returns`, both paths will light up automatically; keep the local JSONL ledger tests pinned alongside HTTP 200 contract tests when Hub implements `/returns`.

---

## Part 2 — PR #63 (`C-PLAT`: `src/Kandoo.Hub/HubReplicationWorker.cs`)

**Verdict: PASS — fix verified; 1 cleanup note on dead option property.**

### What is verified

1. **`TickAsync` (`HubReplicationWorker.cs:169-197`) no longer swallows unexpected faults:** non-cancellation exceptions from `_source.GetOutboxDepth` or `_client.ReplicateAsync` now synthesize `new HubReplicationResult("RETRY_REQUIRED", 0, depth, 0, ex.GetType().Name, Retryable: true)` and call `_state.RecordAttempt(...)` with the last known `OutboxDepth`, ensuring `ConsecutiveFailures` increments, exponential backoff (`30 s -> 1 m -> 2 m -> 4 m -> 5 m`) advances, and `ChipState` reflects `OFFLINE` rather than misleadingly reporting `NEVER_RUN` or `SYNCED`.
2. **Cancellation contract respected:** `catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }` propagates shutdown cancellation cleanly without counting it as a failure.

### NOTE — `HubReplicationWorkerOptions.MaxAttempts` is validated but never consumed

- **Location:** `src/Kandoo.Hub/HubReplicationWorker.cs:114, 123-126` (`HubReplicationWorkerOptions.MaxAttempts`).
- **Observation:** `Validate()` rejects `MaxAttempts <= 0`, yet `HubReplicationWorker` never reads `_options.MaxAttempts` (neither in `ExecuteAsync` nor by wiring it to `HubReplicationOptions`), and `Program.cs:171` instantiates `new HubReplicationWorkerOptions()` (default `5`) separately from `HubReplicationOptions` (`ReplicationContracts.cs:178`, default `3`).
- **Suggested cleanup (`C-PLAT`):** Either remove the misleading `MaxAttempts` property from `HubReplicationWorkerOptions` (keeping retry limits purely on `HubReplicationOptions`) or wire `Program.cs` / worker-to-client configuration through one source of truth so operators cannot change `HubReplicationWorkerOptions.MaxAttempts` expecting it to alter client retries.
