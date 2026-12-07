# M-028 §3–§8 on the Windows/Hub lane (`C-WIN-B`) — what changed and how it was checked

Date: 2026-12-06 rulings (`docs/messages/M-028.md`), implemented 2026-11-27 on branch
`arena/f51037bb-kandoo` (PR #118).

## Evidence status — read this first

* **No screenshots and no local `dotnet` run are claimed.** The work sandbox for this lane has no
  .NET SDK and no display, so nothing in this document is a captured frame or a locally executed
  test. Every claim below is either a source-level statement or a CI check result.
* The new UI fidelity/behaviour assertions are **source assertions** (`M028WindowsProductSectionsTests`)
  that read `src/Kandoo.App/*.xaml(.cs)`, plus **HTTP-stub assertions** that drive
  `HubProductEditorDataSource` against a fake Hub. They prove the strings, routes, payloads and
  column layout exist; they do not prove pixels.
* Board comparison stays a PM-39 action. This PR does not claim board parity for the new screen.

## §3 Product identity

* `Kandoo.Core/ProductIdentity.cs`: identity key = normalised (name, type, colour, custom-field
  values). `NormalizeText` folds Persian/Arabic-Indic digits to ASCII, ي/ك to ی/ک, ZWNJ and
  whitespace runs, and case; it never throws on an absent part.
* `SqliteHubStore.RegisterProduct` compares identity instead of the name only, so
  «بادکنک سبز کرومی» and «بادکنک آبی کرومی» are two products while a same-colour retry is
  `EXACT_DUPLICATE` **with** `candidate_product_id`.
* `HubOperationService` repeats the same check on update (`PRODUCT_NAME_CONFLICT` +
  `conflicting_product_id`) and adds barcode uniqueness (`DUPLICATE_BARCODE`, 409).
* Windows: an `EXACT_DUPLICATE` 409 is parsed by `TryExtractExactDuplicate` into a
  `ProductExactDuplicateException` carrying the existing product id; the create form then shows
  «این کالا قبلاً ثبت شده است» with the button «باز کردن برای ویرایش», which loads the product from
  the Hub and opens its edit page (`OpenExistingProductAsync`). A `DUPLICATE_BARCODE` 409 reads
  «این بارکد قبلاً برای کالای دیگری در فروشگاه ثبت شده است.».
* The pure in-memory `Kandoo.Core.ProductCatalog` follows the same identity rule (name + type +
  colour) and no longer raises `NearDuplicateWarning`, so PRODUCT-LOGIC §10 holds on every platform;
  the enum member and the client handling stay for wire compatibility.
* The cascade query (`CascadeOptions`) already returns one row per product and filters `IsActive`,
  so both colour variants are offered as separate invoice choices.
* Price, quantity, digit tag, barcode and group are excluded from identity, as ruled.

## §4 Barcode entry

* `ProductEditorPage.xaml`: the row formerly labelled «کد قدیمی» is «بارکد», with placeholder
  «[با بارکدخوان وارد کنید یا تایپ کنید]» and the exact accessibility description
  «بارکد (با بارکدخوان وارد کنید یا تایپ کنید)». It is an ordinary `Entry` — no `FilePicker`,
  no `MediaPicker`, no image upload anywhere on the form.
* Enter does not submit: `CreateLegacyCodeEntry.Completed` focuses `CreateGroupPicker`. The only
  save handlers remain the two explicit buttons.
* The edit form gained `EditBarcodeEntry`, so a wrong scan is correctable; `barcode` travels on
  create and on update (`IncludeBarcode`).

## §5 Products list

* Header and rows both use `90,2*,150,130,90,120,170`: «کد رقمی», «نام», «بارکد», «قیمت»,
  «موجودی», «وضعیت», «عملیات». An absent tag or barcode reads «—» instead of hiding the column.
* «حذف» opens a confirmation whose wording states the soft delete exactly («از فهرست کالاها و از
  فاکتورهای جدید حذف می‌شود؛ فاکتورهای قبلی و رویدادهای موجودی آن دست‌نخورده می‌مانند»), then calls
  `POST /v1/stores/{s}/products/{p}/retire` with `base_version` and drops the row locally.
* Hub side: `is_active = false`, version bumped, row and inventory events untouched; the
  `inventory_events` append-only triggers are unchanged. SELLER devices get `403 INSUFFICIENT_LEVEL`.
* «حذف‌شده‌ها» filter: not built (the PO deferred it); `GET /products?include_retired=true` already
  returns the retired rows for whenever it lands.

## §6 Edit-form group preselect

* Existing M-024/M-026 path kept: `ResolveCascadeSelection` maps the saved `group_id` to (root,
  subgroup), `PopulateCascadePickers` selects the root, `RefreshSubGroupPicker` fills the subgroup
  list from that root and selects the saved child. Asserted in
  `M028WindowsProductSectionsTests.Section6_*`.

## §7 Stock edit without a reason

* `TryValidateStockAdjustment` validates only the signed delta (non-zero) and the non-negative
  resulting balance. The reason is gone as a requirement.
* XAML: «دلیل (اختیاری)» with the four toggle chips «ورود کالا / شمارش انبار / خرابی / اصلاح اشتباه»;
  `StockReasonEntry` is removed. Caption: «دلیل اختیاری است؛ اگر چیزی انتخاب نکنید، هاب تغییر را
  «ویرایش دستی» ثبت می‌کند».
* `Kandoo.Core/StockEditReasons.cs` holds `PRODUCT_STOCK_EDIT` (manual edit) plus the four codes and
  `TryMap`; the Hub rejects an unknown code with `VALIDATION_ERROR` and writes the resolved reason on
  the appended `InventoryEvent`. Who (device), when (operation), old and new stay in the event.
* The superseded test name/assertion in `C96Group3ProductsCustomersTests` was updated to the new rule.

## §8 Group management screen

* `src/Kandoo.App/ProductsPage.xaml` gained the `GroupsPanel` (opened by the «مدیریت گروه‌ها»
  button, operator and manager): roots with their subgroups and product counts, «+ گروه», per-row
  «+ زیرگروه»، «تغییر نام» (inline editor) and «حذف» (confirmation carrying the count and what
  happens to the products: root → «بدون گروه», subgroup → stays in its group). It is a panel on the
  products page rather than a new page on purpose: `DesignEvidenceManifestTests` fails any shipped
  XAML screen missing from `tools/ci/design-boards/screen_boards.py`, and that file belongs to
  `C-PLAT` — this lane must not edit it. If the PM wants a separate screen, the map needs a row
  first.
* Hub: `PATCH /product-groups/{id}` (`{operation_id,name}`) → `RENAMED` |
  `409 DUPLICATE_GROUP_NAME` | `404 UNKNOWN_GROUP`, self-rename allowed;
  `POST /product-groups/{id}/delete` (`{operation_id}`) → `{status, affected_products,
  deleted_group_ids}`; `GET /product-groups` now includes `product_count`. Both mutations refuse a
  SELLER device. The delete path moves products before deleting rows, so no product keeps a dangling
  group id.
* Duplicate names are compared after the M-026 normalisation (Arabic ي/ك, digits, whitespace), so
  «بادکنک» and «بادكنك» collide at the same level — confirmed by both the Hub test and the screen's
  Persian error message.

## Test inventory added this round

* `tests/Kandoo.Hub.Tests/M028ProductRulesTests.cs` — identity/variants/duplicate, barcode and tag
  uniqueness, edit conflict, soft delete + history + SELLER refusal, optional stock reason,
  group rename/delete/counts and self-rename.
* `tests/Kandoo.App.Tests/M028WindowsProductSectionsTests.cs` — §4/§5/§6/§7/§8 source and payload
  assertions listed above.
* `tests/Kandoo.App.Tests/C96Group3ProductsCustomersTests.cs` — the old "reason is required" test was
  rewritten to the M-028 §7 rule.

## Open items for the PM

* PM-39 approval of PR #118 (no self-merge from this lane).
* Screen-level review of the new «مدیریت گروه‌ها» page against a board (none exists yet) — the PM
  gate, not claimed here.
* Contrast, measured on 2026-11-27 with the WCAG relative-luminance formula (no tool output, real
  numbers from the hex values in `DesignTokens.xaml` / `StoreSidebarHelper`):

  | Pair | Where | Ratio |
  | --- | --- | --- |
  | `Ink #2B1D0E` on `Cream #FFF8E7` | «مدیریت گروه‌ها» button | 15.44:1 |
  | `Ink #2B1D0E` on `Wax #F5E9C8` | edit / small row buttons, unselected reason chips | 13.52:1 |
  | `Ink #2B1D0E` on `Honey #F2A900` | selected reason chip | 8.13:1 |
  | `Review #9A3B0A` on `Wax #F5E9C8` | «حذف» row button | 5.78:1 |
  | `Ink #2B1D0E` on White | light table row text | 16.34:1 |
  | `MutedInk #5A4630` on White | light table secondary text | 8.92:1 |
  | `Green #256B43` on White | light price | 6.44:1 |
  | `DarkText #F4EBDD` on `DarkCard #2A221C` | dark table row text | 13.22:1 |
  | `DarkMuted #B9AC93` on `DarkCard #2A221C` | dark table secondary text | 6.98:1 |
  | `DarkGreen #6FD096` on `DarkCard #2A221C` | dark price | 8.29:1 |

  Both tables now pick their row colours from `KandooTheme`, which also fixes a pre-existing
  dark-theme defect on the products list: the rows were painted with the light-only `Ink`/`MutedInk`
  on the dark card (1.05:1). Buttons that sit on the static `Wax` pill keep `Ink` in both themes,
  because that pill does not change with the theme.
