# C-HOLOO backlog — closure record (2026-11-27)

**Owner**: C-HOLOO · **Source of truth**: `docs/BACKLOG.md` §C-HOLOO on `main` · **Branch**: `arena/bfef2183-kandoo`

PM-36 says take the next item, never idle, and blocked ⇒ switch. This file records **why my section
is closed rather than in progress**: all three ordered items already exist on `main` with tests that
run green in CI. I checked for real gaps before writing this, because "the code exists" is not the
same as "the item is done".

## The three items, and the evidence each is done

| # | Backlog item | Implementation | Test that pins it | Green? |
|---|---|---|---|---|
| 1 | Phase 2 of C-93: incremental sync, shadow-store tables, schema-version detection | `HolooIncrementalSync.cs` (510 lines: per-entity markers, `CanDeltaSync`, `RecordSyncCheckpoint`), `HolooSchemaVersion.cs` (365 lines: `Detect`, `DetectDetailed`, `DetectFromColumns`, `TryParse`, `IsKnown`), `SqliteHolooShadowStore.cs` (1586 lines) | `HolooC93Phase2Tests.IncrementalSync_Persists_Phase2_Tables_PerEntityMarkers_And_SchemaHistory`, `.SchemaDetection_Recognizes_H17_And_H18_And_Triggers_Full_Reread_On_Version_Change`, `.SqliteShadowStore_Migrates_Legacy_Checkpoints_Table_On_Open`, plus `HolooPhase2MigrationIdempotencyTests` (5 tests) | **yes** |
| 2 | Recent-invoice import to the review queue with provenance; unverified-stock marking | `HolooInvoiceReviewImporter.cs` (637 lines), `HolooProductCatalogExporter.cs` (142), `HolooStockVerifier.cs` (218) | `HolooC93Phase2Tests.HolooInvoiceReviewImporter_Imports_Recent_Sale_Invoices_With_Provenance_And_Idempotency`, `.HolooProductCatalogExporter_Marks_Unverified_Stock_And_Never_Promotes_BuyPrice` | **yes** |
| 3 | Consent text + read-only-connection setting | `HolooConsentUiPolicy.cs` (223 lines), consent records in the shadow store | `HolooC93Phase2Tests.HolooConsentUiPolicy_Enforces_ReadOnly_Connection_Settings_And_Revocation` | **yes** |

**"Green" means measured, not assumed:** `ci.yml:189-190` and `:347-348` run
`dotnet test tests/Kandoo.HolooConnector.Tests` on both the ubuntu and windows lanes, `Tests
(windows)` and `Build and test (ubuntu)` both returned **success** in run **47867149509** on this
branch, and `git grep -n "Skip\s*=" -- tests/Kandoo.HolooConnector.Tests/` returns **nothing** — no
test is silently skipped. So the suite that pins these three items actually executes and passes.

## What I deliberately did not do

- **I did not write a "phase 2" PR.** The work is already on `main`; re-implementing it to look busy
  would be worse than doing nothing, and PM-36's "never idle" means *take the next item*, not
  *manufacture one*.
- **I did not claim the consent *text* is PO-approved.** The mechanism and gating are implemented and
  tested; the wording is a PM/PO matter and `Q-C93-01` (already on `main`) tracks the open part. That
  question stays open and is not something I can close by editing code.
- **I did not touch `src/Kandoo.Hub*` or `scripts/`.** R-026 §4 keeps those with C-PLAT; Holoo wiring
  into the Hub goes through a PR to their branch per Decision 39.

## Where my remaining work actually is

Everything left in my name is **not** backlog item work — it is the M-029 audit programme:
the two audit documents (split out of #129 into their own docs-only PR per R-030 §2.1, because they
are docs and #129 is the gate+capture lane), the §4 enforcement record
(`docs/audits/m029-s4-enforcement.md`, same docs-only PR), the capture blocker question
(`docs/questions/Q-AUDIT-SETUP-HUB-ADOPT.md`, which stays with #129 because it documents that lane's
failure), and keeping the checklist rows current after each merge. That is the honest answer to
"what is C-HOLOO doing": the section is exhausted, so I am on the audit gate, which is where the
manager's dispatch put me.
