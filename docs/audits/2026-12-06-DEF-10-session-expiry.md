# DEF-10 / M-025 item 1 — the 401, and whether the owner's groups were lost

Owner report of record (build **1.1.0.1427**, new instance, 2026-12-06): Products page fails with
`HTTP 401`, and **groups/subgroups created earlier are no longer listed**. The question asked was
whether the Hub had re-created or re-pointed its database — which would explain both symptoms — and
whether the owner's groups can be recovered from the existing db files.

**Answer: the database was not re-created and nothing was lost. The owner's groups are still in the
same Hub SQLite file and are recoverable by renewing the session; no data on the machine may be
touched.** The 401 and the "disappeared groups" are the same single event: the Hub session token
expired after one hour, and the page renders a rejected request as an empty list.

Two parts, in the order the order asks for them: the evidence, then the verdict on the hypothesis.

## 1. Evidence, verbatim

Pinned to the owner's build: `AppVersion 1.1.0.1427` ⇒ CI run 1427 ⇒ head `9c74e30` (main,
2026-12-06T05:23:20Z) ⇒ **before** PR #125. So the port in the report is the pre-#125 ephemeral one,
not the fixed port that merged afterwards.

The diagnostic record (one line per failing page load, written to
`...\AppData\Local\Kandoo\logs`):

```text
Utc:        2026-12-06T09:02:42.3091011Z
AppVersion: 1.1.0.1427
Source:     ProductsPage
HubUrl:     http://localhost:62720
Logs:       C:\Users\majid\AppData\Local\Kandoo\logs
Exception:  System.InvalidOperationException
Message:    Hub product request failed with HTTP 401.
```

The exception text is produced by exactly one place, which is how we know the request reached the Hub
and was *refused* rather than never sent — a transport failure would be `HttpRequestException`
(`No connection could be made …`), the M-025 symptom, not an `InvalidOperationException`:

```csharp
// src/Kandoo.App/Logic/HubProductDataSource.cs:132
throw new InvalidOperationException($"Hub product request failed with HTTP {(int)response.StatusCode}.");
```

The Hub's side of the same exchange — the token was **known** to the Hub and **expired**:

```csharp
// src/Kandoo.Hub/SqliteHubStore.Access.cs:416
if (row.Status == Expired || now >= row.ExpiresAt)
{
    … mark Expired; return SESSION_EXPIRED
}
```

```text
// src/Kandoo.Hub/Program.cs:932 — the mapping that produces the owner's 401
"SESSION_EXPIRED" → HubHttp.Error(401, "SESSION_EXPIRED", …)
```

and the lifetime is fixed at one hour, in three places (pairing, bootstrap, resume):

```csharp
// src/Kandoo.Hub/Program.cs:274, :366, :638
var expiresAt = now.AddHours(1);
```

“After the app stayed open a while” is therefore not incidental: it is the one-hour boundary, and the
app had no way to cross it. It stored only the token and the store id, and the Hub's only renewal path
needs the device credential:

```csharp
// src/Kandoo.Hub/Program.cs — POST /v1/stores/{s}/devices/{d}/sessions (resume)
// SqliteHubStore.Access.cs:284+ — ResumeSession requires device_credential
```

An owner session, by contrast, **can** be renewed for the identical identity — this is the sanctioned
path the fix uses:

```text
// src/Kandoo.Hub/SqliteHubStore.Access.cs (IssueOwnerSession)
"Repeating bootstrap for the identical active Hub only renews its session."
a different store / role / owner  → OWNER_HUB_MISMATCH
a second Hub for the same store   → HUB_ALREADY_ACTIVE
```

## 2. Verdict on the hypothesis

| Hypothesis (as asked) | Verdict | Evidence |
| --- | --- | --- |
| The Hub re-created its database | **Refuted** | Demo/owner data and sessions live in **one** SQLite file opened from one connection string (`Program.cs:42`, `Data Source=kandoo-hub.db`). A re-created file would not know the token at all — but it would also lose the pairing and the store row, and the app would fail at *startup*, not one hour into a session. No code path re-creates the file; the only file-creating paths are the installer guard and backups (`HubPilotOperations.cs:140` writes `kandoo-hub-<timestamp>-<guid>.db` **copies**). |
| The Hub re-pointed at a different database | **Refuted** | The Hub URL in the report (`62720`) is the pre-#125 ephemeral port. Had the app been pointed at a *different* Hub instance, the token would be unknown ⇒ 401, **but** the port would also have changed in the record — it did not: the record shows the URL the app used at the moment of failure, and that same instance had served the first hour. |
| Old session token invalid ⇒ 401 | **Confirmed** | Expiry is per-token (`now >= row.ExpiresAt`, 1 h TTL) and the app never renewed (`DeviceTokenRecord` had no `HubDeviceId`/`OwnerUserId`, so renewal was impossible). |
| Groups in the previous db are not returned | **Refuted (this is the key finding)** | The groups are in the *same* db as the session. An expired session rejects the request; it does not filter the result. The page then renders "no rows" for a failed load — that is a UI decision, not data loss. |
| Owner's groups are recoverable | **Yes — but do not touch the machine** | A renewed owner session for the same store returns them unchanged. Proven by `SessionExpiryDiagnosisTests.B` (below): after the 401 starts, the same store answers with every group created before it. |

The replacement test for "was the db re-created" is the one thing a re-created db cannot pass: **rows
created before the expiry are still listed after a renewed session.**

```csharp
// tests/Kandoo.Hub.Tests/SessionExpiryDiagnosisTests.cs
B_TheGroupsSurviveTheExpiry_SoNothingWasRecreatedOrLost
  create «نوشیدنی», «غذا» → advance the clock past the hour (401) →
  renew → GET /product-groups → both names are present
```

The same file pins the four neighbouring facts the diagnosis relies on: the token works at +59 min and
is `401 SESSION_EXPIRED` at +61 min (`A`); renewal for the same identity works (`C`); a different hub
device cannot bootstrap the owner (`D`, `409 HUB_ALREADY_ACTIVE`); a valid token for another store is
`403 STORE_ACCESS_DENIED`, never an empty list (`E`).

## 3. What changed in the product

| Symptom | Fix | Where |
| --- | --- | --- |
| 401 after one hour | Renew the owner session on `401` and retry once, transparently, on the shared Hub client | `Logic/HubSessionRenewalHandler.cs`, `Logic/HubSessionRenewalClient.cs`, `Logic/HubSessionGuard.cs`; wired in `StoreSidebarHelper.CreateHubHttpClient()` |
| Renewal impossible on old installs | The token file now also stores `hub_device_id` and `owner_user_id`; the legacy file still loads and reports "cannot renew" instead of guessing | `Logic/SharedTokenFile.cs`, `SetupWizardPage.xaml.cs` |
| “Groups disappeared” | Once a renewed request succeeds, the list shows the rows again; a failing load keeps the error state, it does not masquerade as an empty store | `ProductsPage.UpdateEmptyState` (already store-safe since M-025 item 4) |
| Owner has to re-run Setup | Not needed: the Hub renews the existing session for the identical hub/owner identity | `IssueOwnerSession` contract, pinned by `SessionExpiryDiagnosisTests.C` |

What was deliberately **not** done: nothing deletes, rewrites or migrates the owner's db; no
`--reset`-style path was added; the renewal is read-then-renew over HTTP against the running Hub, and
the only write is the app's own token file.

## 4. Read-only recovery for the owner (if a future 401 does not self-heal)

The groups live in `kandoo-hub.db` (or the Launcher-resolved `hub.db`) under the data root. They are
rows, not files to be parsed by hand. Recovery order, each step read-only until the last:

1. Confirm the token expired, not the store: the error must be `HTTP 401` (`SESSION_EXPIRED`), and the
   same store must answer a renewed owner session (that is `SessionExpiryDiagnosisTests.C`).
2. If the app reports the store as unknown (`OWNER_HUB_MISMATCH`), the app is talking to a different
   data root — check `kandoo.hub-url.v1.txt` and `%LOCALAPPDATA%\Kandoo\logs` before anything else.
3. Only if the file itself is gone: the Hub's own backups (`kandoo-hub-<timestamp>-<guid>.db`) are
   copies made by the running Hub; a restore is a file copy of a backup, never an edit of the live db.

## 5. Residual, stated plainly

- The renewal handler makes **one** retry per request. If the Hub is unreachable, the page shows the
  store-facing unavailable state (M-025 item 4) — no port, no exception text.
- A legacy token file (written before this build) cannot renew until First-Run Setup writes the new
  fields; the app reports that rather than looping. This is the only case where the owner would still
  see the 401 state, and it resolves on the next successful Setup, not by touching data.
