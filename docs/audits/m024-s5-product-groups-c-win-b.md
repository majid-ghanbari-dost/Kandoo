# M-024 §5 — product groups: evidence report (C-WIN-B)

Scope: does the Hub save group/subgroup on product create and edit, return it from `GET /products`, and does «+ گروه» persist a new group? Board source: `docs/PRODUCT-LOGIC.md` §4 (group/subgroup are two optional levels, cascading selects, separate from the numeric tag).

Baseline compared: `origin/main` @ `872a4fd` (contains #123, squash `58611bc`). Hub sources were identical on `main` and on this branch (`git diff HEAD origin/main -- src/Kandoo.Hub src/Kandoo.Core` empty), so every finding below is a `main` defect, not a branch artefact.

## 1. Answers, one line each

| Question (M-024 §5) | Answer on `main` | Evidence |
|---|---|---|
| Saved on **create** through the Hub? | **Yes** | `src/Kandoo.Hub/Program.cs:435` passes `request.GroupId` into `ProductRegistrationInput`; `SqliteHubStore.ProductCatalog.cs:62` puts it in the `Product`; `SqliteHubTransaction.SaveProduct` writes `group_id`. App sends it: `ProductEditorPage.xaml.cs:691`. |
| Saved on **edit** through the Hub? | **Only via a second endpoint, not via the edit itself** | `POST /v1/stores/{id}/products/{pid}/group` (`Program.cs:575` → `AssignProductToGroup`, `SqliteHubTransaction.cs:160`) works and validates the group (`UNKNOWN_GROUP`). But the edit route `PATCH /products/{pid}` → `product.update` **ignored** a `group_id` in the payload (`HubOperationService.UpdateProduct`, `updated` record had no `GroupId`), so a client that expected the edit to move the product got HTTP 200 and no change. The Windows app works around it by calling the `/group` endpoint (`HubProductEditorDataSource.cs:228-231`, `:238`). |
| Returned by `GET /products`? | **No** — the defect | `HubApiFirstEndpoints.cs:157`, `ProductBody(HubProductView view)` (the serializer used by `GET /products` and by `/products/cascade-options`) listed every field **except** `group_id`, while the *update* projection one screen above already had it. Consequence: `ProductMapper.cs:26` reads `group_id` and always got nothing, so the products list showed «بدون گروه» for every row, group search never matched, the product editor could not preselect the saved group (`_editingProduct?.GroupId` always null), and Accounting's stock-by-group report collapsed every product into one bucket. |
| Shown in the **list** and **filters**? | List: **no, because of the defect above** (code is ready: `ProductRow.FormatVariantSubtitle`, `ProductCatalogFilter.MatchesSearch`). Filters: **no group filter exists** — `ProductListFilter` has `All / IncompletePrice / UnconfirmedStock / LowStock` only (`src/Kandoo.App/Logic/ProductRow.cs`). The Hub already supports `?group_id=` filtering server-side (`HubProductCatalogService.List`). |
| Does «+ گروه» persist a new group? | **Yes** | `OnCreateNewGroupClicked` (`ProductEditorPage.xaml.cs:256`) → `CreateGroupAsync` → `POST /product-groups` → `product.group.create` → `SqliteHubTransaction.CreateProductGroup` (insert with `parent_group_id`, duplicate and unknown-parent guards). Root vs sub group is chosen from the currently selected root picker (`parentId`), so both levels persist; the picker is reloaded and the new group auto-selected. |

## 2. First failing step, verbatim

The first step that fails is the read-back, not the write. Test written for it: `tests/Kandoo.Hub.Tests/M024ProductGroupApiTests.cs`, `ProductCreateKeepsTheGroupAndTheProductsListReturnsIt`.

Against unmodified `main` the assertion fails at this line:

```csharp
Assert.Equal(
    "GRP-BADKONAK-KROM",
    item.GetProperty("group_id").GetString());
```

with

```
System.Collections.Generic.KeyNotFoundException: The given key 'group_id' was not present in the dictionary.
```

(the key is absent, not null, because `ProductBody(HubProductView)` never wrote it; `HubJson.Options` sets `DefaultIgnoreCondition = Never`, so a written null would have appeared). The create half of the same test passes on `main` — the group is stored — which is exactly why the defect was invisible: every write succeeded and only the read was silent.

## 3. Fixed in this PR (Hub only, with tests)

1. `HubApiFirstEndpoints.ProductBody(HubProductView)` now emits `group_id`. This single field restores the list column, the group search, the editor preselection and Accounting's per-group report, with no client change.
2. `HubOperationService.UpdateProduct` now honours `group_id` in the `product.update` payload: a string moves the product (validated against `IHubTransaction.GetProductGroup` → `UNKNOWN_GROUP`, HTTP 409, added to `HttpStatus`), and an explicit `null` clears the group. `ProductProjection` also carries `group_id` so the PATCH response shows the new group.
3. `IHubStore.IHubTransaction` gained `ProductGroup? GetProductGroup(Guid, string)` (implemented already by `SqliteHubTransaction`), so the edit path can validate instead of trusting.
4. `POST /products` now rejects an unknown `group_id` with `409 UNKNOWN_GROUP` instead of storing an orphan reference (store-scoped; a product in another store's group is impossible).

Tests: `M024ProductGroupApiTests` — group create/subgroup link, create-then-list round trip, `?group_id=` filter both ways, edit moving a product between groups, `UNKNOWN_GROUP` rejection, and clearing a group.

## 4. Remaining gaps (not fixed here — need a board ruling or another lane)

- **No group filter in the products list.** Adding a chip/filter changes a board-level control set; I did not invent one. This is the only part of M-024 §5 that stays open on the client.
- `ProductRow.GroupDisplay` falls back to the raw group id (`grp-…`) when the name map has no entry; the subtitle path already guards this via `IsTechnicalGroupId`, `GroupDisplay` does not.
- The Android store app has its own product-group path (`AndroidStoreProductOutboxTests` covers the outbox payload) and is outside this lane.
