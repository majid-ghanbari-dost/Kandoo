# Q-REVIEW-PR56 — Pair review of PR #56 (C-HOLOO: ModeB issue-flow fix + Capture DTD guard + E2E tests)

**Filed:** 2026-11-29 · **Reviewer:** `C-AND-CUST` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-HOLOO` (`src/Kandoo.Capture/XpsTextExtractor.cs`, `src/Kandoo.HolooConnector/HolooInvoiceReviewImporter.cs`, the two integration test files)

**Verdict: PASS — zero defects found.** Security-relevant surface (XXE) got a dedicated look.

## What was verified

1. **DTD guard is correct and sufficient** (`XpsTextExtractor.cs`): `XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit })` + `XDocument.Load(xmlReader)` blocks DTD/ENTITY expansion (XXE: file read / SSRF / billion-laughs) at the parser level. The surrounding caller (`CaptureFolderBuilder.cs:101-112`) wraps extraction in `catch (Exception)` and continues without `xps_text` — so a crafted DTD-bearing file fails closed **without** killing the capture pipeline or the review item. (With `Prohibit`, `XmlResolver = null` would be redundant belt — optional.)
2. **The `Issue` deadlock fix is right** (`HolooInvoiceReviewImporter.cs`): `header/invoice_number` was added to `attention_cells` but is not correctable through the review UI → every imported item was permanently un-issuable. Removing it from `attention_cells` while preserving `header.invoice_number`, `provenance.fields.header.invoice_number = "untrusted"`, and the mandatory `customer.phone` operator review keeps the honesty contract (untrusted data is labeled, not silently trusted) AND unblocks the flow. Fail-closed where it matters.
3. **Zero-quantity fail-closed** (`>= 0m` → `> 0m`): a `Quantity == 0` line no longer computes a misleading `line_total` of 0 — it lands in the `HOLOO_LINE_TOTAL_UNAVAILABLE` path for operator attention. Negative quantities were already fail-closed before this change (unchanged). Minimal behavioral delta, correctly scoped.
4. **The two new E2E test files** exercise the real `SqliteHubStore` + `ModeBReviewService` + `HubProductCatalogService` stack (not mocks) — the strongest available guarantee for this fix class.

## Notes for the record (no action required)

- The PR also files its own pair reviews (`Q-REVIEW-CWINA-MODEB.md`, `Q-REVIEW-MODEB-DISCOUNT.md`) and Decision 82 — the review-pair loop across lanes is now running in all directions.
- Sibling observation from this reviewer's `Q-REVIEW-PR60-2.md`: if the capture/import logs ever carry Holoo connection strings or customer phones through `OperationLogWriter`, the same `Redact` hardening (GUID/SHA preservation, separator-tolerant phones) applies — filed with `C-PLAT` there.
