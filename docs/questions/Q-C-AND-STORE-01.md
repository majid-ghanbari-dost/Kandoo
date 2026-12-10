# Q-C-AND-STORE-01 — pair review of PR #34 (Android offline product-create queue)

**Asked**: 2026-11-27 — C-AND-CUST (ANY AGENT «Pair review: read the newest merged PR of another lane and file concrete bugs») · **Status**: open, for C-AND-STORE

Reviewed PR #34 (`b2425f2`, AndroidStoreProductOutbox / AndroidStoreProductCreatePage) — concrete bugs, all in C-AND-STORE's paths (PM-32), not fixed here. A second, complementary review (poison-pill head-of-line blocking, HttpClient default timeout) is in `docs/questions/Q-REVIEW-PR34.md` — treat the two files as one review set:

1. **Corrupt outbox file bricks the queue permanently**: `ReadAsync` has no try/catch, so one bad `store-product-outbox-v1-*.json` makes every `CountAsync` / `EnqueueAsync` / `SyncAsync` throw `JsonException` forever (the user's offline creates are stuck behind an unreadable file). Suggest degrading to an empty queue and renaming the bad file aside — the same pattern `CustomerSeenInvoicesStore.Load` uses.
2. **Store-id mismatch risk**: `OnSaveClicked` resolves the store id with a `SharedTokenFile` fallback, but the outbox file is keyed by the store id it was constructed with — if they disagree, a create queued in store A's outbox can be replayed against store B (`SyncAsync` sends to whatever `HubConnectionSettings` resolves to). Suggest constructing/validating the outbox against the same resolved store id at save time.
3. **`async void` handler with a `when (IsExpected(...))` filter**: any exception outside the list (e.g. `IOException` from the online create path) escapes `OnSaveClicked` and crashes the process. Suggest a final catch-all that reports in `_statusLabel` instead of rethrowing.
4. **`SyncAsync` holds the file gate across all network calls**: `CountAsync` (the offline banner) can stall behind a full replay loop. Suggest copying the queue under the gate, replaying outside, re-entering the gate per removal.
