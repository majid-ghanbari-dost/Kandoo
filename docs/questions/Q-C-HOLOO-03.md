# Q-C-HOLOO-03 — Product delete: the service exists, the route does not, and no screen has the action

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (product → `delete or archive`) · **Status**: open, for the PM

M-028 §5 orders a soft delete on the products list (operator and manager, confirmation, hidden from list and from new invoices, old invoices and stock events intact) plus a later «حذف‌شده‌ها» filter.

Current state on this branch:

| Layer | State | Evidence |
|---|---|---|
| Domain | retire works and is tested; `include_retired` exists on list | `src/Kandoo.Hub/HubProductCatalogService.cs:100,123`; `ProductCatalogServiceTests.C13_RetirementRestartAndRestoreNeverReuseTags` |
| HTTP | **no route** — `Retire(` has no caller outside the service; there is no `MapDelete` in the Hub at all | `grep -rn "MapDelete" src/Kandoo.Hub/` → 0 |
| Windows | **no action** — the product row adds exactly one button, «ویرایش» | `src/Kandoo.App/ProductsPage.xaml.cs:284` |
| Phone | no delete either | `src/Kandoo.App/Platforms/Android/AndroidStoreProductsPage.cs` |

**What is unclear**: who owns the wire contract. Adding it is a Hub change plus two client changes, i.e. cross-path (R-026 §4). Two shapes:

1. `DELETE /v1/stores/{id}/products/{product_id}` with `operation_id` + `base_version` in the body, executing the existing `product.retire` operation (idempotent, replicates as a retire event).
2. `POST …/products/{product_id}/retire` — same semantics, avoids DELETE-with-body.

Recommendation **2** (this codebase already carries `operation_id`/`base_version` in every write body; DELETE-with-body is poorly supported by proxies). Needs the PM to assign the Hub half to C-PLAT and confirm the response shape before C-WIN-B/C-AND-STORE build the button and the confirmation copy «این کالا حذف شود؟ …» with the affected-invoice count.
