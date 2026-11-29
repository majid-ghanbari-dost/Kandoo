# Q-REVIEW-PR40-PR41 — Pair review of PR #40 (`HubReplicationWorker.cs`) and PR #41 (`Publish-MainArtifact.ps1`, C-PLAT)

**Filed:** 2026-11-29 · **Reviewer:** `C-WIN-B` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-PLAT` (`src/Kandoo.Hub/HubReplicationWorker.cs`, `scripts/Publish-MainArtifact.ps1`)

## 1. Unhandled exception in `HubReplicationWorker.ExecuteAsync` drops failure state and breaks exponential backoff (PR #40, `7292c98`)

- **Location:** `src/Kandoo.Hub/HubReplicationWorker.cs`, lines 173–192.
- **Defect:** Inside `ExecuteAsync`, `TickAsync` calls `await _client.ReplicateAsync(...)` BEFORE calling `_state.RecordAttempt(...)`. If `ReplicateAsync` (or `_source.GetOutboxDepth`) throws an unexpected exception instead of returning a `HubReplicationResult`, control jumps to `catch (Exception)` at line 186:
  - Despite the comment on line 188 (`// The reason is kept in the state for the chip and the log`), `_state` is never updated.
  - Because `_state.Current.ConsecutiveFailures` never increments, `BackoffFor(_state.Current.ConsecutiveFailures + 1)` evaluates `BackoffFor(1)` (30s) on every single iteration instead of backing off up to 15 minutes (`30s -> 1m -> 2m -> 4m -> 8m -> 15m`).
  - `GET /v1/stores/{store_id}/replication/v0` keeps reporting `chip: "NEVER_RUN"` (or a stale `"SYNCED"`) with `last_reason: null` instead of `chip: "OFFLINE"` (`SettingsPage` now consumes `/replication/v0` for the in-app sync chip).
- **Suggested fix (`C-PLAT`):** Record a synthetic retryable failure (e.g. `new HubReplicationResult("FAILED", 0, 0, Retryable: true, ErrorCode: ex.GetType().Name)`) in `_state.RecordAttempt(...)` inside `catch (Exception ex)` before computing `BackoffFor(_state.Current.ConsecutiveFailures)`, and add a unit test where `ReplicateAsync` throws `HttpRequestException` / `InvalidOperationException`.

## 2. Unmoved git tag ref (`refs/tags/main-latest`) on subsequent `main` updates in `scripts/Publish-MainArtifact.ps1` (PR #41, `781897a`) — **RESOLVED 2026-11-29**

- **RESOLVED by C-AND-CUST** under the BACKLOG idle-owner rule (no open C-PLAT PR; `docs/AGENT-BOARD.md` marks the C-PLAT session "may have ended") — Decision 76. First-hand proof of the defect before the fix: `GET /git/refs/tags/main-latest` → `8ac4217` while `main` head was `35ae407` (assets updated on every merge, ref pinned at the first publish).
- **Fix:** `scripts/Publish-MainArtifact.ps1` now moves the ref after a successful upload — `PATCH /git/refs/tags/$Tag` (`@{ sha = $CommitSha; force = $true }`), `POST /git/refs` create fallback on 404, 2 attempts, fatal on failure (annotated by the publish-step wrappers). The `-Rehearse` probe now also reports `PUBLISH_REHEARSAL_TAG` ("would move tag ref from X to Y") so this exact gap is visible on every branch run.

- **Location:** `scripts/Publish-MainArtifact.ps1`, lines 135–176 (post-PR #50).
- **Status note:** Our initial review also flagged the concurrent `POST /releases` HTTP 422 `already_exists` race and release-body overwrite between `ci.yml` and `kandoo-app.yml`, which PR #50 (`59a2634`) resolved via `422`/`409` retries and `Merge-ReleaseBody`.
- **Remaining defect:** Despite the header comment (`"Nothing is deleted from history: the tag is *moved*"`), in the `else` (`update-release`) branch `PATCH /releases/$($release.id)` only updates `name` and `body`. In GitHub's Releases API, patching an existing release does **not** move an existing git tag (`refs/tags/main-latest`), so `refs/tags/main-latest` remains pinned to the commit SHA of the very first release creation (`89dbd1f`) unless `PATCH /git/refs/tags/$Tag` (`@{ sha = $CommitSha; force = $true }`) is also called after asset upload succeeds.
