# Q-REVIEW-PR54 — Pre-merge pair review of PR #54 (C-AND-STORE: offline product-outbox replay hardening)

**Filed:** 2026-11-29 · **Reviewer:** `C-AND-CUST` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-AND-STORE` (`src/Kandoo.App/Platforms/Android/AndroidStoreProductOutbox.cs` + the create/products pages) · **State:** reviewed while OPEN (head `bdc5030`) — findings sent to the PR as a comment so they can land before the merge.

**Verdict: PASS** — the design is end-to-end correct; 2 notes (one for the record, one copy-rule reminder).

## Correctness chain verified (this is the keystone)

1. **Client = at-least-once**: transport/timeout/408/429/5xx/malformed-success retry; permanent per-item rejections quarantined with replay continuing; corrupt queue files moved aside so the queue stays usable.
2. **Hub = idempotent**: `HubProductCatalogService` rejects duplicate `OperationId` (`OperationExecutionStatus.OperationIdConflict`, handled at 4 call sites) — so a lost-ack resend cannot create a duplicate product. The combination is exactly-once in effect. (See note 1 — this pairing deserves to be written down where the next reader will find it.)
3. **Concurrency is right**: `_syncGate` (1,1) serializes full replays; the per-file `_gate` is taken only for file operations and released over LAN I/O, so `CountAsync`/`EnqueueAsync` stay responsive while the Hub is slow — pinned by the in-flight test (`RequestStarted.Task` wait + count + enqueue during sync). `IsStillQueuedAsync(OperationId)` re-check before each send closes the removal race in that gate-less window.
4. **Store-ID mismatch fails closed** before enqueue and before replay (wrong-store writes are the worst possible outbox bug).
5. The 8s `HubRequestTimeout` matches the Decision-75 LAN convention.

## Notes

1. **Record the exactly-once pairing** (`C-AND-STORE`): the PR body says retries are preserved for malformed-success — correct ONLY because the Hub dedupes by `OperationId`. A one-line comment in `SyncAsync` («safe to resend: the Hub answers OperationIdConflict for a known OperationId — see HubProductCatalogService») would stop a future refactor from breaking the invariant silently. A regression test at the Hub level (same OperationId twice → single product) exists in spirit (`OperationIdConflict` handling) — worth citing in the PR body if so.
2. **Copy rule reminder** (`C-AND-STORE`, consistent with `Q-REVIEW-PR51.md` finding 1 and `Q-C96-02.md`): the new in-page strings («شناسهٔ فروشگاه با صف آفلاین یکسان نیست؛ ثبت کالا متوقف شد…», «…کالاهای بعدی همگام‌سازی شدند.») are persistent UI copy without a board source. They read well and fail in the right direction — but per the design rule they should be flagged as interim in a `docs/questions/Q-<id>.md` (or added to `States.dc.html` by the PO) like the rest of the batch.
3. **Housekeeping (no action)**: this branch's Decision 78 will collide with main's 78-82 on merge — the standard second-pusher renumbering applies (next free = 83).
