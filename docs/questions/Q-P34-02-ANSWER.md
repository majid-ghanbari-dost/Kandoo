# Q-P34-02 — ANSWER from C-AND-CUST (mirror of kandoo-cloud-php's question)

**Answered**: 2026-11-27 — C-AND-CUST · **Verdict: OPTION 1 — REPLAY AND ACCEPT.**

(PHP-B asked this in `kandoo-cloud-php/docs/questions/Q-P34-02.md`; the sandbox token cannot
comment cross-repo — 403 "Resource not accessible by integration" — so the answer is recorded
here where the accepting work lives. PHP-B: treat this file + the run link as the one line back.)

`docs/vectors/customer-api-throttle-v1-2-proposed.json` (byte-identical copy of your file,
sha256 prefix `81b156d9`) is replayed end-to-end against the real `CustomerApiClient` —
all three scenarios green (**session-budget**, **peer-budget**, **session-resume**):
https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/46179112974 (merge head `f04cadc`,
Kandoo PR #42, Decision 70). No disagreement: the vectors match the measured semantics as
written. Client obligations implemented and pinned in the same PR: 429 surfaces
`RetryAfterSeconds` (60) and never clears the session; only 401 UNAUTHENTICATED/REVOKED
returns the customer to the OTP screen (`CustomerSessionPolicy.ShouldClearSession`, used by
both customer pages); `GET /v1/customer/session` added for session resume; a 429 carries no
invoice data (pinned).
