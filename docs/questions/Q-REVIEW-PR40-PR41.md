# Q-REVIEW-PR40-PR41 — Pair review of PR #40 (`HubReplicationWorker.cs`) and PR #41 (`Publish-MainArtifact.ps1`, C-PLAT)

**Filed:** 2026-11-29 · **Reviewer:** `C-WIN-B` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-PLAT` (`src/Kandoo.Hub/HubReplicationWorker.cs`, `scripts/Publish-MainArtifact.ps1`)

## 1. Unhandled exception in `HubReplicationWorker.ExecuteAsync` drops failure state and breaks exponential backoff (PR #40, `7292c98`)

- **Location:** `src/Kandoo.Hub/HubReplicationWorker.cs`, lines 173–192.
- **Defect:** Inside `ExecuteAsync`, `TickAsync` calls `await _client.ReplicateAsync(...)` BEFORE calling `_state.RecordAttempt(...)`. If `ReplicateAsync` (or `_source.GetOutboxDepth`) throws an unexpected exception instead of returning a `HubReplicationResult`, control jumps to `catch (Exception)` at line 186:
  - Despite the comment on line 188 (`// The reason is kept in the state for the chip and the log`), `_state` is never updated.
  - Because `_state.Current.ConsecutiveFailures` never increments, `BackoffFor(_state.Current.ConsecutiveFailures + 1)` evaluates `BackoffFor(1)` (30s) on every single iteration instead of backing off up to 15 minutes (`30s -> 1m -> 2m -> 4m -> 8m -> 15m`).
  - `GET /v1/stores/{store_id}/replication/v0` keeps reporting `chip: "NEVER_RUN"` (or a stale `"SYNCED"`) with `last_reason: null` instead of `chip: "OFFLINE"` (`SettingsPage` now consumes `/replication/v0` for the in-app sync chip).
- **Suggested fix (`C-PLAT`):** Record a synthetic retryable failure (e.g. `new HubReplicationResult("FAILED", 0, 0, Retryable: true, ErrorCode: ex.GetType().Name)`) in `_state.RecordAttempt(...)` inside `catch (Exception ex)` before computing `BackoffFor(_state.Current.ConsecutiveFailures)`, and add a unit test where `ReplicateAsync` throws `HttpRequestException` / `InvalidOperationException`.

## 2. Concurrent first-publish HTTP 422 race and unmoved git tag ref in `scripts/Publish-MainArtifact.ps1` (PR #41, `781897a`)

- **Location:** `scripts/Publish-MainArtifact.ps1`, lines 58–78.
- **Defects:**
  1. **First-creation race (`HTTP 422 already_exists`):** Both `ci.yml` (`Installer`) and `kandoo-app.yml` (`App tests + Windows + Android`) run concurrently on `main` pushes and call `Publish-MainArtifact.ps1 -Tag 'main-latest'`. When `main-latest` does not exist yet, both jobs can observe `404` on `GET /releases/tags/main-latest` and both issue `POST /releases`; the second caller receives HTTP 422 (`Validation Failed: already_exists`). Catching 422 on `POST /releases` and falling back to `GET /releases/tags/$Tag` + `PATCH` makes parallel publishing race-free.
  2. **Tag commit SHA never advances on subsequent `main` pushes:** In the `else` branch (lines 72–78), `PATCH /releases/$($release.id)` updates `name` and `body`, which does not move the existing `refs/tags/main-latest` git ref unless `PATCH /git/refs/tags/$Tag` (`@{ sha = $CommitSha; force = $true }`) or `target_commitish` update is also performed.
