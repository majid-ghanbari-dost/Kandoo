# Q-C-HOLOO-06 — Is a "customer" an object with a lifecycle, or a projection of invoices?

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (customer → all eight columns) · **Status**: open, for the PM

The lifecycle matrix has to answer create / read / edit / delete / duplicate / who for a customer. The code says a customer is **not an object**:

- no customer table: `grep -rn "CREATE TABLE" src/Kandoo.Hub/ | grep -i customer` → 0
- no customer route on the Hub: the whole `/v1` surface has none (`grep -rn "/customers" src/Kandoo.Hub/` → 0)
- a customer exists only as `customer_phone` on an invoice; identity is the normalised number (`PhoneNormalizer`, `HubOperationService.cs:302`)

The Windows screen tries three things in order and ends up honest-but-empty: `/customers` → `/invoices` pages → `HubEndpointUnavailable`, with the note «مسیر خواندن مشتری‌ها در هاب هنوز فعال نیست (HTTP 404)» (`src/Kandoo.App/Logic/HubCustomersDataSource.cs:73-109`). Because `/invoices` (list) is also missing, a real store shows **no customers at all** even after issuing invoices — evidenced by `docs/evidence/bd77b4f/Page-Customers-light.png`.

**What is unclear** — the product question the matrix cannot answer from `PRODUCT-LOGIC.md`:

1. **Projection (current shape)**: a customer is the set of invoices with that number. Then the matrix columns collapse to "read-only, never edited, never deleted, no duplicate concept", and the only thing missing is a **read route** (which C-PLAT must add, or the page stays empty forever).
2. **Real record**: customers get a row with a name, notes, and a balance carried across invoices. Then §5's "identity = verified mobile" still holds, but create/edit/forget become real features and the matrix needs those columns filled.
3. **Projection + one editable field**: still derived, but the store may attach a display name/note. Smallest change that makes the page useful.

Recommendation **1 with a read route**, because §5 defines identity by the number and nothing in M-024..M-028 asks to edit a customer. `PRODUCT-LOGIC.md` also does not answer whether a customer may be **forgotten** on request (the "delete or archive" column is `missing` under every reading) — if the answer is yes, that is a PO decision, not mine.
