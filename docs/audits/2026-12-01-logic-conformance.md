# LOGIC CONFORMANCE AUDIT — Hub and PHP Cloud vs `docs/PRODUCT-LOGIC.md` (PM, 2026-12-01)

Scope: server-side logic read in code on `main` (Kandoo `src/Kandoo.Hub/*`, PHP `src/Customer/CustomerAuth.php`). Not covered: UI flows of Windows/Android screens, first-run steps, backup, review-queue behaviour, Holoo, Android runtime (not verified; listed at the end). Method: reading the code; no claim without a file reference.

## A. Conforms (evidence)
| Rule (PRODUCT-LOGIC section) | Evidence |
|---|---|
| Roles SELLER / OPERATOR / MANAGER, level set at pairing, level change, revoke, disconnect (1, 6) | `HubAccessContracts.cs`: `HubOperatorLevel`, `HubPairingGrant.OperatorLevel`, `ChangeDeviceLevel`, `RevokeDevice`, `DisconnectDevice` |
| Service types: Sale active, Rental and Other disabled (4) | `HubInvoiceApiEndpoints.cs`: `/service-types` returns SALE enabled, RENTAL/OTHER disabled; `ServiceTypeError` returns 501 `SERVICE_TYPE_DISABLED` |
| Payments card-reader, card-to-card, cash, credit; remaining balance recorded (3) | `HubInvoiceApiEndpoints.cs` issue request validation; `HubOperationService.ReadV11` |
| Printing optional and never blocks issuing (3) | `IHubInvoicePrintAdapter`, default `DisabledHubInvoicePrintAdapter`: "issuance never depends on physical print availability" |
| Display number assigned only at issue (3) | `HubOperationService.Issue`: `next = highWatermark + 1`; draft has none |
| Cancel is an event, no deletion (3) | `Cancel` calls `invoice.Retire(..., Cancel)`; invoice stays with `retired`, `retirement_reason` |
| Operations are idempotent and hash-checked (2) | `ValidateEnvelope` (`REQUEST_HASH_MISMATCH`), `operation_id` replay in `HubOperationService.Submit` |
| One active draft per customer number per store, with a lock and timeout | `DraftLockManager`, `CreateDraft` (300 s) |
| Demo SMS line after a durable issue; never fails a sale; fixed text, no legal claim (2, 5) | `HubOperationService.SendDemoSmsLine`, `DemoSmsBody` |
| Product model: name, type (category), color, price, numeric tag, stock; optional purchase price; groups with parent (subgroup); store-private ordered custom fields; retire instead of delete (4) | `HubProductCatalogService.cs`, `ProductRegistrationInput`, `CreateProductGroup`, `product.retire`, `operator_fields` |
| Cascade options only from products of that store with the same name (4) | `HubProductCatalogService.CascadeOptions`, scope `STORE_SAME_NAME` |
| Duplicate product name in a store is rejected | `UpdateProduct`: `PRODUCT_NAME_CONFLICT` |
| Cloud: a number may request a code only if an invoice exists; generic reply otherwise (5) | `CustomerAuth::issue`: `SELECT 1 FROM public_invoices WHERE customer_phone=?` then `INVALID` |
| Two codes per notification SMS; then Telegram (5) | `cloud_sms_announcements.code_issues < codes_per_announcement`; otherwise status `TELEGRAM`; admin `resetBudget` |
| Limits: attempts per code, per-device distinct numbers per day (default 3), per-number issue window, remembered sessions with TTL and revoke (5) | `max_attempts`, `device_numbers_per_day`, `max_issues_per_window`, `session_ttl_seconds`, `revokeSession` |
| Customer sees invoices of their number grouped by store (5) | `CustomerAuth::invoices` (store_id, store_name, display_number) |
| Cloud does not compute amounts (2) | public invoice rows store recorded values; no amount calculation in `CustomerAuth` |

## B. Does NOT conform / gaps (severity for the MVP)
1. **Permissions are not enforced on the server (HIGH).** In `HubApiFirstEndpoints.cs` and `HubInvoiceApiEndpoints.cs` every route only calls `Authenticate(...)` (valid session of that store). The device's `OperatorLevel` is never checked: a SELLER can `PATCH` a product (name, price, stock), add invoice lines with any price, and read `profit_rials` and `purchase_price_rials` in every product response (`ProductBody`, `ProductProjection`). The agreed logic (section 1) says: seller only issues; operator defines and edits products; manager sees profit and settings; only operator/manager change a line price. If the apps hide these things, that is client-side only.
2. **Customer number is mandatory to start a sale (HIGH, decision needed).** `CreateDraft` requires `customer_phone` (`RequiredString`), and the draft lock is keyed by the phone. The logic says the anonymous general customer is the normal case (most sales) and that the digital invoice is sent when a number exists. The code also has a branch `NO_CUSTOMER_PHONE` that can never be reached from the API. Two readings: (A) a sale without a number is allowed, no digital invoice, printed copy optional; (B) number is required (current). Needs the PO's decision.
3. **Returns are not implemented in the Hub (HIGH).** `HubOperationService.ExecuteDomain` supports only `product.update`, `invoice.draft_create`, `invoice.item_add`, `invoice.issue`, `invoice.cancel`. The agreed rule "a return is a new event linked to the invoice" has no operation; the Windows `Return` screen can only be cosmetic or local.
4. **A line price can differ from the product price without a role check (MEDIUM).** `item_add` accepts any `unit_price_rials`; no comparison with the product price, no level check.
5. **Product creation route not found in the files read (MEDIUM, verify).** `MapProductApi` exposes list, cascade-options and PATCH; `HubProductCatalogService.Register` exists. The HTTP route may live in `Program.cs`; verify it exists, requires name, price and quantity, and auto-assigns the tag when empty.
6. **Extra product fields (LOW).** The model and API carry `size`, `material`, `brand`, `barcode`, `specification` beyond the agreed core fields (name, type, color, price, tag, stock; optional purchase price, group, custom fields, old Holoo code). The old Holoo code is not visible as its own field (barcode may stand in). The UI must show only the agreed fields until the PO confirms the extras.
7. **First user becomes manager automatically (verify).** `IssueOwnerSession` exists; the code path that sets level MANAGER for the first user was not read.

## C. Not verified (needs a reading or a test)
Windows and Android screen behaviour against `PRODUCT-LOGIC.md` (invoice flow, review queue with "what I read", product creation form with +/- rows, customers and balance due, devices screen), first-run three steps, backup and restore, Holoo import, Android pairing and offline queue, customer app flows, the PHP public page, and the real SMS path (no provider key).
