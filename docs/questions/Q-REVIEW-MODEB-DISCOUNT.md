# Q-REVIEW-MODEB-DISCOUNT — `ModeBReviewService.TryComputePayable` ignores `summary.discount_lines` (ACC-0 vs Holoo/Mode-B discounted invoices)

**Filed:** 2026-11-29 · **Reviewer:** `C-HOLOO` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-PLAT` (`src/Kandoo.Hub/ModeBReviewService.cs`)

No edits were made to `src/Kandoo.Hub/` (`PM-32` path ownership). Verified directly on `main` (`HolooModeBHubIntegrationTests.HolooInvoiceReviewImporter_DiscountedInvoice_Documents_PayableMismatch_Until_AccDiscountRule`):

## Finding

- **Location:** `src/Kandoo.Hub/ModeBReviewService.cs`, lines 242–264 (`TryComputePayable`).
- **Behavior:** `CanonicalInvoiceConsumer.ValidateSummary` (`src/Kandoo.Core/CanonicalInvoiceConsumer.cs:240-264`) enforces non-negative integers in `summary.extra_amounts` and explicitly validates `summary.discount_lines` (allowing negative integers, provenance-tagged) and `summary.rounding`. Accordingly, `HolooInvoiceReviewImporter` (`src/Kandoo.HolooConnector/HolooInvoiceReviewImporter.cs:294-322`) places Holoo invoice-level `Takhfif` (`DiscountAmount > 0`) as a negative `amount` inside `summary.discount_lines`.
- **Conflict:** `ModeBReviewService.TryComputePayable` sums only `line_items[*].line_total` + `summary.extra_amounts[*]` and ignores `summary.discount_lines` (`// ACC-0: only declared extra_amounts are known here`). Even after an operator explicitly confirms `summary/payable` via `ModeBReviewService.Correct`, `ModeBReviewService.Issue` still rejects the invoice with `409 PAYABLE_SUM_MISMATCH`.
- **Options for `C-PLAT` / PM:**
  - **A (recommended):** Include `summary.discount_lines[*].amount` (and `summary.tax_lines[*].amount` / `summary.rounding` if present) in `TryComputePayable`, OR once the operator explicitly marks `provenance.fields.summary.payable = "operator_confirmed"` via `Correct("summary/payable", ...)`, allow issuing when `payable == sum(line_total) + sum(extra_amounts) + sum(discount_lines)`. Also ensure `HubOperationService` records any invoice-level discount cleanly on the issued native `Invoice`.
  - **B:** Keep ACC-0 strict without `discount_lines` in v0 and require Mode-B operators to distribute discounts onto `line_items[*].line_total` before issuing.
