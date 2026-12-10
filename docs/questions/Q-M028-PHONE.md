# Q-M028-PHONE (2026-12-07, C-AND-CUST) — M-028 phone application: Hub-side gaps (BLOCKED items)

Scope note: the task trigger assigned "apply the M-028 rulings to the phone wherever it has
the same screen". Items 1/3/4 and the row display of 5 are implemented on the phone in this
change (phone app header logo; product-create identity normalisation + «این کالا قبلاً ثبت
شده» + edit action; barcode text field with the ruled label and Enter-not-submit; catalog rows
show the digit tag and barcode). The following ruled behaviors depend on Hub endpoints that do
not exist yet on `main` (checked 2026-12-07: `src/Kandoo.Hub/SqliteHubStore.cs` has
`normalized_name` + `ux_products_store_tag`, no soft-delete columns/endpoints):

- **M-028 §5 soft delete (BLOCKED — Hub endpoint):** the phone needs a soft-delete product
  endpoint (hidden from list/new invoices, history intact) to wire the ruled confirm dialog
  «حذف کالا» (operator+manager). Once the Hub exposes it, the phone row action + confirm
  dialog is a small follow-up on this lane.
- **M-028 §3 full identity (BLOCKED — Hub normalisation):** the Hub currently keys duplicates
  on the normalised NAME (`HubOperationService` + `ProductNameNormalizer`); the ruling defines
  identity as name + type + colour + custom-field values after normalisation (price/qty/tag/
  barcode/groups excluded). The phone now sends normalised identity fields and keeps a pure
  `ProductIdentityNormalizer` mirror (tests pin the ruled semantics); the Hub must extend its
  duplicate key to the same identity tuple for «کالای یکسان» to be exact.
- **M-028 §8 «مدیریت گروه‌ها» screen + §6 edit-form preselect + §7 stock-edit-no-reason:** the
  phone has no groups-management, product-edit, or stock-edit screens (only create), so
  "wherever it has the same screen" does not reach them; desktop owners (C-WIN-B + Hub lane)
  own those surfaces. When the phone grows an edit screen, §6 preselect applies ("Same for the
  phone").

Owner for the two Hub items: Hub lane (M-028 order: §3/5/6/7/8 on top of #123, C-WIN-B + Hub
lane). This lane resumes the phone follow-ups when the endpoints land.

**Status 2026-12-07 (second C-AND-CUST session):** re-verified against `main` — `SqliteHubStore`
still has no soft-delete columns/endpoints and `HubOperationService` still keys duplicates on
`NormalizedName` only (name). Both items stay PARKED on the C-PLAT Hub endpoints, unchanged.
The M-031 §2 phone work (this session) does not touch them; the phone follow-ups here resume
when the endpoints land.

**Status 2026-12-07 (dispatch round 2):** re-verified again on main (`f5b972b`): `SqliteHubStore`
still has no soft-delete columns/endpoints and no identity-tuple key; both items remain PARKED
on the C-PLAT Hub endpoints (C-PLAT's current dispatch includes them as its own items).
