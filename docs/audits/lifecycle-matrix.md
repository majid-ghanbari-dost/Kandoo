# LIFECYCLE MATRIX — every object's whole life, Hub + Windows + phone (M-029 §1)

**Owner**: C-HOLOO · **Reviewed by**: PM (M-029 §4 — the PM reads this and `screen-checklist.md` before the PO is asked to test anything) · **Written**: 2026-12-07 · **Branch**: `arena/bfef2183-kandoo`

**Source of truth**: `docs/PRODUCT-LOGIC.md` (§1–§11) and the PO rulings M-024, M-025, M-026, M-027, M-028. Where a ruling and the board disagree, the ruling wins (§M-024 preamble).

**Method**: every cell was answered by reading the code at the head of this branch and, for the screens, by looking at the real installed-build screenshots in `docs/evidence/bd77b4f/` (70 PNG/JSON files; on `main`, rotated out of this branch by `ec0e1a9` — see §How the screens were checked). No cell is filled from memory or from a PR description. A cell that the code does not settle is `unclear` and is filed as a question in `docs/questions/` — **nothing here is decided by me** (M-019 §1, PM-30).

**Legend**

| Tag | Meaning |
|---|---|
| `implemented` | The behaviour exists and the evidence is cited. Cite = `path:line` or test name. |
| `missing` | The rule exists in `PRODUCT-LOGIC.md`/the rulings and the behaviour does **not** exist (or exists only client-side). |
| `unclear` | The code does not settle it, or two sources of truth disagree. Every `unclear` row carries a `Q-…` id. |

Screens marked **W** = Windows store app (`src/Kandoo.App/*Page.xaml`), **P** = phone (`src/Kandoo.App/Platforms/Android/AndroidStore*Page.cs`), **Hub** = `src/Kandoo.Hub`.

**Headline** (details per object below): of 8 objects, **product, group/subgroup, invoice, return, device/pairing, backup** each have at least one `missing` cell on a rule the PO has already ruled on; **customer** is entirely `missing` as an object (no Hub route, no create/edit, no delete); **setup** is `implemented` with one `missing` (no re-run/repair path). Thirteen questions are filed (§Filing index at the end).

---

## 1. Product

`PRODUCT-LOGIC.md` §4; PO rulings M-022 §3-§4 (create route, extra fields), M-026 §2 (dark contrast on the form), M-028 §3 (identity), §4 (barcode), §5 (list, delete), §6 (edit preselects), §7 (stock edit).

| Question | Answer | Evidence |
|---|---|---|
| **create** | `implemented` (Hub + W). `POST /v1/stores/{store_id}/products` → `ProductRegistrationInput.Validate()` requires **name, non-negative price, non-negative stock** and rejects otherwise; tag auto-assigned when empty. W form marks exactly those three «الزامی» and the rest «اختیاری». | `src/Kandoo.Hub/Program.cs:390`; `src/Kandoo.Core/ProductRegistrationInput.cs:21-41`; `src/Kandoo.Hub/SqliteHubStore.ProductCatalog.cs:43`; `src/Kandoo.App/ProductEditorPage.xaml:65,104,143`; test `ProductCatalogServiceTests.C13_RequiredFieldsStockAndStructuredMetadataAreEnforced` |
| **read / list** | `implemented` (Hub + W). `GET …/products` with bounded `query`/`limit` (1–100)/`cursor`/`group_id`, retired rows excluded unless `include_retired`. W list with search + 4 filter chips. | `src/Kandoo.Hub/HubApiFirstEndpoints.cs:27`; `src/Kandoo.Hub/HubProductCatalogService.cs:120-155`; `src/Kandoo.App/ProductsPage.xaml:57,78-105`; screenshot `Page-Products-light.png` |
| **edit** | `implemented` (Hub + W), **but the edit form still demands a typed stock reason** — the PO removed that in M-028 §7. | `PATCH …/products/{product_id}` → `product.update`; `src/Kandoo.Hub/HubApiFirstEndpoints.cs:97`; `src/Kandoo.Hub/HubOperationService.cs:112`; **violation**: `src/Kandoo.App/ProductEditorPage.xaml:345` — «دلیل (الزامی)» with `StockReasonEntry` |
| **delete or archive** | **`missing` on the wire, `missing` on screen.** The Hub *service* can retire a product (`HubProductCatalogService.Retire`), but **no HTTP route calls it** — `Retire(` has zero call sites outside the service, and there is no `MapDelete` anywhere in the Hub. The product list has exactly one per-row action, «ویرایش» — no delete, no confirmation, no soft-delete filter (M-028 §5 asks for all three). | `src/Kandoo.Hub/HubProductCatalogService.cs:100` (dead); `grep -rn "MapDelete" src/Kandoo.Hub/` → 0; `src/Kandoo.App/ProductsPage.xaml.cs:284` (only `editButton` added); screenshots `Page-Products-light.png`, `Page-Products-dark.png` |
| **duplicate rule** | **`missing` — the duplicate rule is still name-only, and it is *stricter* than the ruling.** Create rejects any product whose normalised **name** already exists (`ExactDuplicate`), and edit rejects any name clash with `PRODUCT_NAME_CONFLICT`. M-028 §3 rules that two products are the same only when **name + type + colour + every custom-field value** are equal, and that price/quantity/tag/barcode/group are *not* part of identity — so "بادکنک سبز کرومی" and "بادکنک آبی کرومی" must both register, and today the second one is blocked. Tag uniqueness and barcode uniqueness (each on its own, per the same ruling) are also not enforced: only the tag has a check, and barcode has none. **Re-verified 2026-11-27 against `main` after `ProductIdentityNormalizer` landed — the ruling is implemented but *not wired*, i.e. the gap got wider, not narrower.** Three separate code paths implement identity, and the one the Hub actually enforces is the most permissive: (a) `Kandoo.Core.ProductNameNormalizer`/`SqliteHubStore` decide by normalised name — **this is the live rule**; (b) `Kandoo.Core.ProductCatalog.Register` (`:88`) — the legacy in-memory catalog — also compares names only; (c) the new `ProductIdentityNormalizer.IdentityOf` (`name + type + colour + custom-field values`, the correct M-028 §3 key) has **zero production call sites** — its only callers are its own unit tests. So the phone's local model now *believes* colour is part of identity while the Hub that stores the row does not. | `src/Kandoo.Hub/SqliteHubStore.ProductCatalog.cs:25-28` (name only — live path); `src/Kandoo.Core/ProductCatalog.cs:88-91` (name only); `src/Kandoo.Hub/HubOperationService.cs:161-171` (`PRODUCT_NAME_CONFLICT` on name); `src/Kandoo.App/Logic/ProductIdentityNormalizer.cs:65` (`IdentityOf`, unread); call-site proof: `git grep -n "IdentityOf" -- src/` → only `ProductIdentityNormalizer.cs:65` itself, every other hit is `tests/Kandoo.App.Tests/ProductIdentityNormalizerTests.cs:36-62`; barcode: no check anywhere (`grep -n barcode src/Kandoo.Hub/HubOperationService.cs` → payload passthrough only) |
| **who may do it** | **`missing` (server-side).** `PRODUCT-LOGIC.md` §1 says the Hub enforces levels (seller = invoices only; operator = products; manager = + profit). Every product route calls `Authenticate(...)` only — the device's `OperatorLevel` is never consulted, `INSUFFICIENT_LEVEL` appears **nowhere** in `src/Kandoo.Hub/`, and `profit_rials` / `purchase_price_rials` are returned to every level. The sidebar also shows Products/Accounting/Settings to every level, so a seller can walk to the screen. | `src/Kandoo.Hub/HubApiFirstEndpoints.cs:106` (auth only); `grep -rc INSUFFICIENT_LEVEL src/Kandoo.Hub/*.cs` → all 0; `src/Kandoo.Hub/HubApiFirstEndpoints.cs:142` (`profit_rials` in every body); `src/Kandoo.App/StoreSidebarHelper.cs:97` (all sections, no level filter) |
| **defaults + preselection on edit** | Group/subgroup: `implemented` (root+sub resolved from the saved `group_id`, subgroup list rebuilt from it; test asserts both). «بدون گروه» is the empty root choice — **`missing` clean**: the *subgroup* empty choice still reads «همه / بدون زیرگروه», the list-filter word the ruling excludes from the form (M-026 §1). Price/name/type/colour: prefilled. Stock: **prefilled with the absolute quantity into a field whose label is a delta** («تعداد (مثبت یا منفی)»), i.e. the same box means "set to N" on load and "add N" on submit. | `src/Kandoo.App/ProductEditorPage.xaml.cs:184-192,201`; test `CWinBBacklogVerificationTests.ProductGroupsCascade_FiltersRootAndSubgroupsAndCreatesHierarchy`; violation `src/Kandoo.App/ProductEditorPage.xaml.cs:236`; prefills `:96`; delta/absolute mix `src/Kandoo.App/ProductEditorPage.xaml:338` vs `.xaml.cs:96` |
| **empty state** | `implemented` (W). Title «هیچ کالایی یافت نشد», subtitle tells the owner to press «کالای جدید», and the separate footer keeps the incomplete-price rule visible. Renders correctly in both themes. | `src/Kandoo.App/ProductsPage.xaml.cs:320-331`; screenshots `Page-Products-light.png`, `Page-Products-dark.png` |
| **error state** | `implemented` (W) for Hub-down and unexpected errors — the shared «سرویس کندو در دسترس نیست» card, `exception.Message` deliberately blanked. **`missing`** for the near-duplicate/incomplete-price clash words the PO specified («این کالا قبلاً ثبت شده» + open-for-edit button) — the W create path surfaces the raw 409 status only. | `src/Kandoo.App/ProductsPage.xaml.cs:321-336`; `src/Kandoo.App/Logic/HubServiceMessages.cs:22`; dup message: absent from W (`grep -rn "قبلاً ثبت شده" src/Kandoo.App/` → 0) |
| **store-visible vs technical** | Mostly store-visible and Persian, **but the row itself is unreadable in dark theme**: the selected filter chip «همه» is Cream `#FFF8E7` on Honey `#F2A900` = **1.90:1**, and the product rows paint `StoreSidebarHelper.Ink` (a light token) imperatively. Three text leaks: (a) the Import dialog dumps `[؟] Q-C93-01`, an agent question id, into store copy; (b) the device card prints the literal platform string `HUB`; (c) the invoice screen asks for a raw `شناسه کالا`. Extra fields (`size/material/brand/specification`) are correctly hidden (M-022 §4); `barcode` appears only as «کد قدیمی یا بارکد». **Fix in flight, not landed**: PR #128 (branch `arena/ae34a30a-kandoo`, head `0dd88cb0`) adds theme-resolving `StoreSidebarHelper` accessors and converts most sites — `AccountingPage` 16→0, `ProductEditorPage` 12→0, `ReceivablesPage` 4→0, `ReturnsPage` 3→0, `CustomersPage` 9→2, `ProductsPage` 6→1, `DevicesPage` 3→1, `SettingsPage` 5→2 uses of raw `Ink`/`MutedInk`. Those residuals are genuine (e.g. `DevicesPage.xaml.cs:265` paints a light-ink label on a dark card), so **this row stays `missing` on `main` and should be re-audited the day #128 merges**. | chip: `src/Kandoo.App/ProductsPage.xaml:78-88`; measured: `Page-Products-light.png`; tokens: `src/Kandoo.App/StoreSidebarHelper.cs:26,31`; `src/Kandoo.App/ProductsPage.xaml.cs:201-273`; `src/Kandoo.App/ProductsPage.xaml.cs:75`; `src/Kandoo.App/CreateInvoicePage.xaml:25`; `src/Kandoo.App/ProductEditorPage.xaml:156`; #128 counts from `git show origin/arena/ae34a30a-kandoo:src/Kandoo.App/<page>.xaml.cs` |

**Unclear (filed, not decided):** `Q-C-HOLOO-02` (stock delta vs absolute), `Q-C-HOLOO-03` (delete route owner + who ships `product.retire`).

---

## 2. Group / subgroup

`PRODUCT-LOGIC.md` §4; M-026 §1 (two buttons, disabled rules, duplicate normalisation, «بدون گروه», rename/delete out of scope *then*), M-028 §8 (now in scope: list, create, rename, delete, affected-product count, move to «بدون گروه»).

| Question | Answer | Evidence |
|---|---|---|
| **create** | `implemented` for the Hub (top-level and child, idempotent by `operation_id`, `UNKNOWN_PARENT_GROUP` guarded). W: **one** button «+ گروه» whose behaviour depends on the current selection, no separate «+ زیرگروه» — M-026 §1 requires two buttons beside their own fields. Hub **`missing`**: no duplicate-*name* rejection at the same level (only a duplicate *id*); M-026 §1 and M-028 §8 both require a name-level rejection after trim/Arabic-ي-ك/digit normalisation. | `src/Kandoo.Hub/Program.cs:469`; `src/Kandoo.Hub/SqliteHubTransaction.cs:133-140`; test `ProductGroupServiceTests.Create_list_get_duplicate_and_parent_group_rules`; W: `src/Kandoo.App/ProductEditorPage.xaml:176-186` + `.xaml.cs:258-292` (single button, "parentId is null ? top-level : child") |
| **read / list** | `implemented` (Hub `GET …/product-groups`, `GET …/{group_id}`; W pickers + list filter). **`missing`**: no group-management screen (`مدیریت گروه‌ها` does not exist anywhere in `src/`), so there is no place that lists groups *with their subgroups* as M-028 §8 requires. | `src/Kandoo.Hub/Program.cs:520,547`; `grep -rn "مدیریت گروه" src/` → 0 |
| **edit (rename)** | **`missing`** — no rename operation type, no route, no UI. M-028 §8 orders rename for groups and subgroups independently. | `src/Kandoo.Hub/HubOperationService.cs:112-117` (operation whitelist has no group op besides create/assign); no `RenameProductGroup` in `src/Kandoo.Hub/` |
| **delete / archive** | **`missing`** — no delete operation, no route, no UI, no affected-product count, no "move products to «بدون گروه»" behaviour. M-028 §8 orders all of it. | absent; `product_groups` has `is_active` but nothing writes `0` |
| **duplicate rule** | **`missing`** (name level, see create) while the *id* level is `implemented` (`DUPLICATE_GROUP_ID`, 409). Normalisation for the name comparison does not exist for groups at all (`ProductNameNormalizer` is used only for products). | `src/Kandoo.Hub/SqliteHubTransaction.cs:135-138`; `src/Kandoo.Hub/Program.cs:514` |
| **who may do it** | **`missing` (server-side)** — same root cause as product: no level check on any group route, so a seller can create groups. | `src/Kandoo.Hub/Program.cs:469-520` (auth only); no `INSUFFICIENT_LEVEL` |
| **defaults + preselection on edit** | Root: `implemented` («بدون گروه» index 0, saved group preselected, test green). Subgroup: **partial** — preselection works, but the empty choice is still «همه / بدون زیرگروه», and the picker is enabled based on *whether the group has children* rather than on *whether a group is selected* (M-026 §1: disabled until a group is selected, with the hint «اول گروه را انتخاب کنید»). The hint string does not exist in the code. | `src/Kandoo.App/ProductEditorPage.xaml.cs:204,236,249`; `grep -rn "اول گروه را انتخاب کنید" src/` → 0 |
| **empty state** | `implemented` in the pickers («بدون گروه»). `missing` for a group list screen (it does not exist). | `src/Kandoo.App/ProductEditorPage.xaml.cs:204` |
| **error state** | **`missing` in store words** — a failed group create prints `$"ثبت گروه ناموفق بود: {exception.Message}"`, i.e. the raw English socket/HTTP text the PO photographed in M-025 §4. | `src/Kandoo.App/ProductEditorPage.xaml.cs:289` |
| **store-visible vs technical** | Leak: the same line above puts `exception.Message` on screen. The group *names* themselves are fine; the picker titles «گروه اصلی (اختیاری)» / «زیرگروه (آبشاری)» differ from the ruling's wording but are Persian and readable. | `src/Kandoo.App/ProductEditorPage.xaml:169,172` |

**Unclear (filed):** `Q-C-HOLOO-04` (two buttons vs one; who owns the group screen), `Q-C-HOLOO-05` (group name duplicate semantics: same level only? same parent?).

---

## 3. Customer

`PRODUCT-LOGIC.md` §5 (customers are derived from invoices; identity = verified mobile); M-024 §1 removed the SMS panel, nothing else about customers changed.

| Question | Answer | Evidence |
|---|---|---|
| **create** | **`missing` as an object and, I believe, deliberately so.** There is no customer table and no `POST /customers`; a customer comes into existence by being the `customer_phone` of an issued invoice. W has no "new customer" action. | `grep -rn "CREATE TABLE" src/Kandoo.Hub/ \| grep -i customer` → 0; `grep -rn "/customers" src/Kandoo.Hub/` → 0 routes; `src/Kandoo.App/CustomersPage.xaml` has no create button |
| **read / list** | **`missing` on the Hub, worked around in the app.** No customer route exists, so `HubCustomersDataSource` tries `/customers`, falls back to aggregating `/invoices` pages, and finally reports `HubEndpointUnavailable` — but `/invoices` (list) is *also* not implemented on the Hub, so on a real store the page cannot show a single customer. The only way to see rows today is the **synthetic** preview (clearly banner-marked, honest labelling kept). | `src/Kandoo.App/Logic/HubCustomersDataSource.cs:73-109`; `src/Kandoo.App/CustomersPage.xaml.cs:99-110`; screenshot `Page-Customers-light.png` shows the 404 sentence on screen |
| **edit** | **`missing`** — no route, no screen. Stated as intended in §5 (a customer is not edited, the number is the identity), so this may be correct by design — hence `unclear`, not `missing`. | `Q-C-HOLOO-06` |
| **delete / archive** | **`missing`** — no route, no screen, and `PRODUCT-LOGIC.md` does not say whether a customer may be forgotten (GDPR-style) at all. | `Q-C-HOLOO-06` |
| **duplicate rule** | `implemented` at the data level — a number is normalised (`PhoneNormalizer`) and the draft lock is keyed by it, so the same number cannot produce two concurrent drafts. There is no "duplicate customer" concept because there is no customer record. | `src/Kandoo.Hub/HubOperationService.cs:302`; `DraftLockManager` |
| **who may do it** | `missing`/`unclear` — nobody can do anything, so there is no level question yet; when the route lands, §1 implies seller *sees* customers of his own invoices only. | `Q-C-HOLOO-06` |
| **defaults + preselection on edit** | not applicable today (`missing`); the search box defaults to empty and the detail panel defaults to «مشتری انتخاب نشده» — `implemented`. | `src/Kandoo.App/CustomersPage.xaml` (detail card) |
| **empty state** | `implemented` and honest: «هیچ مشتری ثبت نشده است» + "a customer is added to this list by issuing an invoice with their mobile". | `src/Kandoo.App/CustomersPage.xaml`; screenshot `Page-Customers-light.png` |
| **error state** | `implemented` in words, **`missing` in cleanliness**: the Hub-unavailable card is right, but the *detail* line printed on the real screen is «مسیر خواندن مشتری‌ها در هاب هنوز فعال نیست (HTTP 404)…» — an HTTP status code and the word «هاب» in front of a shopkeeper. | `src/Kandoo.App/Logic/HubCustomersDataSource.cs:109`; screenshot `Page-Customers-light.png` |
| **store-visible vs technical** | Two leaks: the HTTP 404 sentence above, and «هاب» in it. The synthetic-preview banner is correct (marked non-real). Separately, the Windows build also carries a **customer-facing** surface (OTP login, «فاکتورهای من», invoice detail) that §1 says exists only on Android — see `Q-C-HOLOO-14`. | as above; `src/Kandoo.App/MainPage.xaml.cs:97,108-112` |

**Unclear (filed):** `Q-C-HOLOO-06` (is a customer an object with a life at all, or a projection of invoices? does it need edit/forget?).

---

## 4. Invoice

`PRODUCT-LOGIC.md` §3; M-021 §1 (customer-number switch), M-022 §1-§2 (returns, line price), M-024 §3 (print checkbox on the invoice screen, default off).

| Question | Answer | Evidence |
|---|---|---|
| **create (draft → issue)** | `implemented` on the Hub (draft → item → issue, idempotent, hash-checked, display number only at issue). W create screen **`missing`** the switch and **leaks technical fields**: it asks for «شناسه عملیات (اختیاری)» and «شناسه کالا» — two typed technical ids on the primary sale screen. It also has **no** «مشتری شماره نمی‌دهد» switch, so a sale without a number is impossible from the UI, and the phone field is labelled «اختیاری» while the Hub makes it required. | Hub: `src/Kandoo.Hub/HubInvoiceApiEndpoints.cs:72,111,179`; tests `ApiFirstInvoiceTests.C23_SaleDraftItemIssueAndOptionalPrintReplayThroughNativeOperations`; W: `src/Kandoo.App/CreateInvoicePage.xaml:14-16,25-27,20`; switch absent (`grep -rn "شماره نمی‌دهد" src/` → 0) |
| **read / list** | **`missing` on the Hub** (no `GET /invoices`, no `GET /invoices/{id}`) and therefore `missing` in W — the list page says so in words. | `src/Kandoo.App/InvoicesListPage.xaml.cs:38-44`; screenshot `Page-Invoices-light.png` (blank strip, «بارگذاری فاکتورها»); route list: only drafts/items/issue/sms under `/invoices` |
| **edit** | `implemented` **by prohibition, correctly**: a draft can take items; an issued invoice is never edited (`product.update` is the only update op; cancel/return are new events). W shows no edit action on an issued invoice. | `src/Kandoo.Hub/HubOperationService.cs:112-117`; `PRODUCT-LOGIC.md:20` |
| **delete / archive** | `implemented` as **cancel = event, never deletion** on the Hub (`invoice.cancel` → `Retire(..., Cancel)`). **W is `missing`**: the «ابطال (رخداد)» button asks for confirmation and then only sets a label — its own comment says the Hub has no void endpoint — so no event is ever written. | Hub: `src/Kandoo.Hub/HubOperationService.cs:116,452`; W: `src/Kandoo.App/InvoiceDetailsPage.xaml.cs:104-116` |
| **duplicate rule** | `implemented` — one active draft per customer number per store with a lock and 300 s timeout; replay by `operation_id` returns the original outcome; `REQUEST_HASH_MISMATCH` on reuse with different content. | `DraftLockManager`; `src/Kandoo.Hub/HubOperationService.cs:547`; tests in `ApiFirstInvoiceTests` |
| **who may do it** | **`missing` (server-side) for the line-price rule**: `item_add` accepts any `unit_price_rials` with no comparison to the product price and no level check, so a seller can discount (M-022 §2 forbids it). Cancel/return level rules likewise unenforced (see §5). | `src/Kandoo.Hub/HubInvoiceApiEndpoints.cs:111` + `HubOperationService.AddItem` (no price comparison); no `INSUFFICIENT_LEVEL` |
| **defaults + preselection on edit** | `implemented`: print checkbox **unchecked** by default per invoice (M-024 §3); payment method defaults to cash; the digital-invoice line «فاکتور همیشه به‌صورت دیجیتال ساخته می‌شود؛ چاپ اختیاری است.» is present. `missing`: no default for the customer-number switch (it does not exist). | `src/Kandoo.App/CreateInvoicePage.xaml:11-12,47-48`; `src/Kandoo.App/CreateInvoicePage.xaml.cs:113` |
| **empty state** | `implemented` on the list (explicit "Hub does not support this yet" message), `missing` as a *useful* state — the honest message is standing in for a feature. | `src/Kandoo.App/InvoicesListPage.xaml.cs:42` |
| **error state** | **`missing` in store words**: the create screen puts `exception.Message` into its status label (two sites), and the invoice-details screen does it six times. | `src/Kandoo.App/CreateInvoicePage.xaml.cs` (2 hits), `src/Kandoo.App/InvoiceDetailsPage.xaml.cs:72,91,119` |
| **store-visible vs technical** | Leaks: «شناسه عملیات», «شناسه کالا», raw exception text. Also the *word* «هاب» appears in the invoice list message. | as above |

**Unclear (filed):** `Q-C-HOLOO-07` (the invoice screen is a developer harness — who rebuilds it against the board, and is `شناسه عملیات` ever allowed on a store screen?).

---

## 5. Return

`PRODUCT-LOGIC.md` §3; M-022 §1 (full spec: input, effects as new events, role = operator/manager, idempotent, RETURNED/PARTLY_RETURNED, cancel not allowed after a return).

| Question | Answer | Evidence |
|---|---|---|
| **create** | **`missing` on the Hub** — `invoice.return` is not an accepted operation type (`OPERATION_TYPE_UNSUPPORTED`), and the route the app calls (`POST …/invoices/{id}/returns`) does not exist. W therefore falls back to a **local ledger file** and only restocks through a product `PATCH`. M-022 §1 explicitly says "no local-only returns". | `src/Kandoo.Hub/HubOperationService.cs:112-117`; `src/Kandoo.App/Logic/HubReturnsDataSource.cs:179,235,291`; test `C96Group4AndAccountingTests.SubmitReturnAsync_On404AppendsImmutableLedgerAndRestoresLinkedProductStock` **asserts the 404 fallback**, i.e. the test locks in the shape the ruling forbids |
| **read / list** | **`missing`** — no return list on the Hub; the page lists only the device-local ledger. | `src/Kandoo.App/Logic/HubReturnsDataSource.cs:298` |
| **edit** | correctly **absent** (a return is an event; append-only) — `implemented` as a principle, though the "event" is a local file. | `src/Kandoo.App/ReturnsPage.xaml` «فاکتور اصلی پاک نمی‌شود…» |
| **delete / archive** | correctly absent — `implemented` (no delete anywhere). | — |
| **duplicate rule** | **`missing`** — idempotency by `operation_id` cannot exist without the Hub operation. | as create |
| **who may do it** | **`missing`** — nothing to enforce; when the op lands M-022 §1 wants operator/manager only. | as create |
| **defaults + preselection on edit** | **`missing`/contradicts the ruling**: the form makes a free-text reason **mandatory** («دلیل (الزامی)», `Result` rejected when blank), while M-022 §1 makes `reason` **optional** (≤200 chars). Refund method is preselected and the quantity is pre-capped at "sold minus already returned" — those two are `implemented`. | `src/Kandoo.App/ReturnsPage.xaml:149`; `src/Kandoo.App/Logic/HubReturnsDataSource.cs:157,210`; test `C96Group4AndAccountingTests.ReturnValidation_EnforcesInvoiceQuantitySoldCapAndMandatoryReason` |
| **empty state** | `implemented` — «رویدادهای برگشت ثبت‌شده در این دستگاه» section with an empty list. | `src/Kandoo.App/ReturnsPage.xaml` |
| **error state** | **`missing` in store words** — the status line tells the shopkeeper the Hub route "هنوز HTTP 404 است". | `src/Kandoo.App/Logic/HubReturnsDataSource.cs:291` |
| **store-visible vs technical** | Leak: HTTP 404 + «هاب» in the fallback sentence. | as above |

**Unclear (filed):** `Q-C-HOLOO-08` (who owns `invoice.return` and its replication decision, and may the local-ledger fallback keep shipping while it is missing?).

---

## 6. Device / pairing

`PRODUCT-LOGIC.md` §6; M-028 §2 (Hub must live as long as the app and be restarted, CI 10-minute test).

| Question | Answer | Evidence |
|---|---|---|
| **create (pair)** | `implemented` — manager issues a short-lived single-use code with a chosen level on W; the phone consumes it; a legacy QR without a requested level defaults to Operator. | `src/Kandoo.Hub/Program.cs:293,350`; tests `HubDeviceLevelTests.C36_OwnerChosenLevelsAreRedeemedByPhonesAndListed`, `C36_LegacyQrWithoutRequestedLevelDefaultsToOperator` |
| **read / list** | `implemented` (Hub `GET …/devices`; W list with level + platform; phone admin data source). | `src/Kandoo.Hub/Program.cs` (`MapGet …/devices`); `src/Kandoo.App/DevicesPage.xaml.cs:269`; screenshot `Page-Devices-light.png` |
| **edit (level change)** | `implemented` and correctly refused both ways: the owner-Hub device cannot be demoted (`DEVICE_LEVEL_NOT_APPLICABLE`), an unknown level is `DEVICE_LEVEL_INVALID`, and a companion **cannot elevate itself** (`403 OWNER_REQUIRED`). | `src/Kandoo.Hub/Program.cs:755`; test `HubDeviceLevelTests.C36_OwnerChangesLevelButCompanionCannotElevateItself` |
| **delete / archive** | `implemented` as **revoke + disconnect**, never deletion: revoked keeps its level but cannot authenticate, resume or change; disconnect releases draft locks. | `src/Kandoo.Hub/Program.cs:791,815`; test `HubDeviceLevelTests.C36_RevokedDeviceKeepsLevelButCannotAuthenticateResumeOrChange`; `src/Kandoo.App/Logic/HubDeviceAdministrationDataSource` (`DisconnectAsync`) |
| **duplicate rule** | `implemented` — a code is single-use, expires, and cannot be reused; one active Hub per store (`HUB_ALREADY_ACTIVE`); bootstrap cannot rebind an owner or activate a second Hub. | `HubDeviceLevelTests.C36_ChosenLevelCodeExpiresAndCannotBeReused`; `src/Kandoo.Hub/SqliteHubStore.Access.cs:231,250` |
| **who may do it** | `implemented` — owner (the store PC) only for level/revoke/disconnect; the phone cannot self-serve. | `OWNER_REQUIRED` assertions in `HubDeviceLevelTests` |
| **defaults + preselection on edit** | `implemented` for level (legacy default Operator is documented and tested). **`missing` for the LAN address field**: the manager must **type** the Hub's LAN URL by hand («نشانی شبکه محلی هاب برای گوشی (HTTPS غیر از localhost)», prefilled only with the loopback URL), which is a typed technical value and the exact thing M-029 §2 forbids. | `src/Kandoo.App/DevicesPage.xaml:88`; screenshot `Page-Devices-light.png` (field shows `https://10.1.0.113:62124`) |
| **empty state** | `implemented` — «دستگاه متصلی یافت نشد» + instruction to issue a code. | `src/Kandoo.App/DevicesPage.xaml:188` |
| **error state** | **`missing` in store words** — six sites append `exception.Message` to Persian prefixes («صدور کد جفت‌سازی ناموفق بود: …», «تغییر سطح دسترسی ناموفق بود: …»). | `src/Kandoo.App/DevicesPage.xaml.cs:90,147,170,350,379` |
| **store-visible vs technical** | Leaks: `پلتفرم: HUB` (raw enum) and the `localhost` wording in the LAN address label (both legible in `Page-Devices-light.png`); **and in dark theme the entire connected-device card is invisible** — measured `MutedInk #5A4630` on `DarkCard #2A221C` = **1.75:1** for the «سطح: … · پلتفرم: HUB» line, and the bold device name uses `Ink #2B1D0E` = **1.05:1**. | `src/Kandoo.App/DevicesPage.xaml.cs:269` (platform), `:265` (name `Ink`), `:275` (`MutedInk`); `src/Kandoo.App/DevicesPage.xaml:88`; measured from `Page-Devices-dark.png` |

**Unclear (filed):** none of its own; the `HUB`/`localhost` wording belongs to `Q-C-HOLOO-09` (store-facing wording sweep).

---

## 7. Backup

`PRODUCT-LOGIC.md` §7; M-024 §2 (path read-only + folder picker, schedule dropdown default daily, "the UI must say only what is true", verify the Hub really runs scheduled backups).

| Question | Answer | Evidence |
|---|---|---|
| **create (backup now)** | `implemented` in W — Settings «پشتیبان‌گیری الان» takes a SQLite snapshot of the local Hub DB **from the app process**, not through the Hub (`CreateSharedSnapshotCopy`). Works only when the app runs on the Hub host; says so. Hub-side `SqliteBackupService.BackupOnce()` (integrity check, retention prune, sha256) also exists. | `src/Kandoo.App/SettingsPage.xaml.cs:303-325`; `src/Kandoo.Hub/HubPilotOperations.cs:139-180` |
| **read / list** | `implemented` — last backup time and file in the Hub-status card; backup files listable from the path. | `src/Kandoo.App/SettingsPage.xaml:98-101`; screenshot `Page-Settings-light.png` («آخرین پشتیبان‌گیری: پشتیبان‌گیری غیرفعال») |
| **edit (path / schedule)** | **`missing` and it contradicts the ruling.** The path is a **plain typed `Entry`** with no `IsReadOnly` and **no folder picker** anywhere in the app (`grep -rn "FolderPicker\|FilePicker\|ACTION_OPEN_DOCUMENT_TREE" src/Kandoo.App/` → 0). M-024 §2: read-only value + "change folder" button. The schedule radio group is `implemented` with «روزانه» preselected and persists. | `src/Kandoo.App/SettingsPage.xaml:322-331`; `src/Kandoo.App/SettingsPage.xaml.cs:110,193`; schedule `:116-118`; screenshot `SettingsBackup-light.png` |
| **delete / archive** | `implemented` in the Hub (retention: keep N, delete older) — `Prune()`. No UI, which is correct (internal housekeeping). | `src/Kandoo.Hub/HubPilotOperations.cs:181-192` |
| **duplicate rule** | `implemented` — unique names `kandoo-hub-<UTC>-<guid>.db`, written to `.tmp` and moved after an integrity check; a failed check deletes the temp. | `src/Kandoo.Hub/HubPilotOperations.cs:141-175` |
| **who may do it** | `unclear`/`missing` — backup/restore is reachable from Settings by anyone who reaches Settings, and the sidebar does not filter by level; §1 says settings are manager-only. | `src/Kandoo.App/StoreSidebarHelper.cs:97`; `Q-C-HOLOO-10` |
| **defaults + preselection on edit** | `implemented` for schedule («روزانه» checked in both Setup step 3 and Settings; weekly persists across re-entry — evidenced). **`missing` for "is it actually running"**: the app-started Hub **never enables scheduled backups** — `HubSupervisor` passes only URL/DB/log/proof, `appsettings.json` has `"Backup": {"Enabled": false}`, and only the self-check path sets it explicitly to false. So the owner's schedule is stored and *does nothing*, which is exactly the sentence M-024 §2 told us not to print unless it is true (and the UI currently prints the opposite assurance). | `src/Kandoo.App/Logic/HubSupervisor.cs:278-291`; `src/Kandoo.Hub/appsettings.json:15-20`; `src/Kandoo.App/SetupWizardPage.xaml` (`BackupDailyRadioButton IsChecked="True"`); `src/Kandoo.App/SettingsPage.xaml:362` |
| **empty state** | `implemented` — «هیچ فایل پشتیبانی (*.db) در مسیر انتخاب‌شده یافت نشد.» | `src/Kandoo.App/SettingsPage.xaml.cs:356` |
| **error state** | **`missing` in store words** — 13 sites in `SettingsPage` put `exception.Message` on screen, including the restore failure line. | `src/Kandoo.App/SettingsPage.xaml.cs:381` (and 12 more) |
| **store-visible vs technical** | Leaks, all visible in the real pixels: the Hub **version string is a build hash** («نسخه 1.0.0+bd77b4ffb5cd98bc87d73322219fc827134fedb») rendered to the store; «شناسه فروشگاه در هاب» (a GUID) is on the Settings screen; the section title is «وضعیت هاب»; the page prints «حجم: 29.6 گیگابایت» for free disk (harmless) next to a **read-only «پیامک» row** that survived the SMS-panel removal and now reports «خاموش» to a shopkeeper who has no way to turn it on. | `src/Kandoo.App/Logic/HubStatusDataSource.cs:259-262`; `src/Kandoo.App/SettingsPage.xaml:269,80,127`; screenshots `Page-Settings-light.png`, `Page-Settings-dark.png` |

**Unclear (filed):** `Q-C-HOLOO-10` (does the store's schedule bind to the Hub's `Hub:Backup` config, and who writes it — and may Settings stay reachable for non-managers?).

---

## 8. Setup (first run)

`PRODUCT-LOGIC.md` §7 (three steps + Hub starts after step 1 + manager is the first user); M-024 §2 (backup step: default daily); M-025 §1-§2 (the app owns the Hub lifecycle).

| Question | Answer | Evidence |
|---|---|---|
| **create (store + owner session)** | `implemented` — `POST /v1/stores/{store_id}/owner-sessions` with the bootstrap proof; the Hub rejects a wrong proof with `403`; repeating bootstrap only renews the same active Hub. The owner device is inserted as a `Hub`-role device, which is what makes it the manager. | `src/Kandoo.Hub/Program.cs:272`; `src/Kandoo.Hub/SqliteHubStore.Access.cs:196-270`; tests `SetupFlowStoreCreationTests.SetupFlow_CreateStoreOwnerSession_Succeeds`, `OwnerBootstrapTests.C87_OwnerBootstrapProofIssuesOwnerSessionWithToken`, `C87_WrongBootstrapProofReturns403OwnerBootstrapInvalid` |
| **read / list** | not applicable; `implemented` as re-entry — re-opening Setup shows the persisted schedule («روزانه»/«هفتگی» still selected). | evidence `SetupPersist-daily-light.png`, `SetupPersist-weekly-light.png` |
| **edit** | **`missing` for repair/re-run**: there is no way to change the store name/manager mobile after setup except the Settings "store profile" card, and no way to re-run verification. | `src/Kandoo.App/SettingsPage.xaml:211-300` (profile card is the only editor) |
| **delete / archive** | **`missing`** — no reset/wipe path in the UI; a mistaken store id cannot be undone by the owner (Hub has `HUB_ALREADY_ACTIVE`, so a second setup does not overwrite either). | `src/Kandoo.Hub/Program.cs:282` |
| **duplicate rule** | `implemented` — one active Hub per store; bootstrap cannot rebind an owner or move a store. | `src/Kandoo.Hub/SqliteHubStore.Access.cs:228-232` |
| **who may do it** | `implemented` — anyone physically at the PC on first run (that is the point), then only the owner device. | `OwnerBootstrapTests` |
| **defaults + preselection on edit** | `implemented` — backup schedule «روزانه» preselected; manager mobile keyboard is telephone; the demo code is pre-fillable by a labelled button. | `src/Kandoo.App/SetupWizardPage.xaml:230-236,112,173`; screenshot `SetupStep3-light.png` |
| **empty state** | `implemented` — empty store name/manager name with placeholders, error labels under each field. | `src/Kandoo.App/SetupWizardPage.xaml:89,100,112`; screenshot `Setup-light.png` |
| **error state** | `implemented` mostly (per-field error labels, no exception text on this screen). | `src/Kandoo.App/SetupWizardPage.xaml` (`BackupPathError`) |
| **store-visible vs technical** | One leak: step 2 prints the internal path «کد در فایل outbox/demo-sms.log هم نوشته می‌شود.» — a directory path in front of the owner. The rest is Persian and plain. | `src/Kandoo.App/SetupWizardPage.xaml:161`; screenshot `SetupStep3-light.png` |

**Unclear (filed):** `Q-C-HOLOO-11` (is a store-level reset/repair in scope, and does Setup step 2 need to name the outbox file?).

---

## Filing index — every `unclear` above, as a question file

| Q id | Question (one line) | Affects |
|---|---|---|
| `Q-C-HOLOO-02` | Product stock: delta or absolute when editing? The box is labelled «تعداد (مثبت یا منفی)» but is prefilled with the absolute quantity. | §1 product |
| `Q-C-HOLOO-03` | Who ships product delete: no HTTP route calls `HubProductCatalogService.Retire`, and the list has no delete action (M-028 §5). | §1 product |
| `Q-C-HOLOO-04` | Group flow: M-026 §1 wants two buttons (+گروه / +زیرگروه) beside their own fields; the app has one; and no group-management screen exists (M-028 §8). | §2 group |
| `Q-C-HOLOO-05` | Group duplicate names: reject within the same parent only, or store-wide? Which normalisation (M-026 says trim + ي/ك + digits)? | §2 group |
| `Q-C-HOLOO-06` | Is a customer an object with a lifecycle, or a projection of invoices? Needs a Hub read route either way; does it need edit/forget? | §3 customer |
| `Q-C-HOLOO-07` | The Windows invoice screen is a developer harness (`شناسه عملیات`, `شناسه کالا`, no number switch). Who rebuilds it, and is an operation id ever allowed on a store screen? | §4 invoice |
| `Q-C-HOLOO-08` | `invoice.return` does not exist on the Hub and the app ships a local ledger fallback that M-022 §1 forbids; who fixes it and does the fallback stay? | §5 return |
| `Q-C-HOLOO-09` | Store-facing wording sweep: «هاب», `HTTP 404`, `HUB`, `localhost`, the Q-id in the import dialog, `exception.Message` in 30+ places. Which string set is authoritative? | all screens |
| `Q-C-HOLOO-10` | Backup: the app-started Hub runs with `Backup:Enabled=false`, so a saved schedule backs nothing up; and Settings (manager-only per §1) is open to every level. | §7 backup |
| `Q-C-HOLOO-11` | Setup: no repair/reset path, and step 2 prints an internal folder path. In scope? | §8 setup |
| `Q-C-HOLOO-14` | Windows ships a reachable customer mode (OTP + invoice list + detail) although `PRODUCT-LOGIC.md` §1 says customer mode exists only on Android. Match the spec, or amend it? | §3 customer, all W screens |
| `Q-C-HOLOO-12` | Dark theme: 59 C# call sites paint light-only `Ink`/`MutedInk` into code-built rows, giving 1.05–1.98:1 in dark, and the selected chip is 1.90:1 in light. The token unit test cannot see it. Which lane fixes it, and should the rule be "no imperative tokens" plus a pixel gate? | all W screens |

`Q-C-HOLOO-01` (already on `main`) is unrelated to this audit and stays as it is.

---

## Impact of the newer orders (M-030, M-031) on these rows

Two owner orders landed on `main` *after* §1 and §2 of M-029 were written. They do not change the evidence below, but they do change what "done" means for four objects and six screens, so each affected row is listed here rather than being silently reinterpreted. **No verdict in this document was upgraded on the strength of an order; an order states intent, only merged code changes a row.**

| Order | Rule | Rows now additionally required to pass | State on `main` today |
|---|---|---|---|
| **M-030 §1** | Field labels readable in dark theme | §1 product `store-visible vs technical`; §8 setup | **`missing`** — same defect class as `Q-C-HOLOO-12`. Independently reported by the PO from the installed build; my row already covers the product side, and the setup screen is now called out by the owner too. |
| **M-030 §4** | Page layout: 960 px forms / 1180 px lists, centred container | all W screen rows (`store-visible vs technical`) | **not checked** — no row in this document measures container width, so it is neither `implemented` nor `missing` here; it is `unverified` and added to the checklist as a check to fill. |
| **M-030 §5** | The Review queue's technical panel must be removed (dev-flag rule) | none — the Review queue is not one of the eight objects | **noted, not scored.** The rule is *broader* than the one row I had: it forbids technical panels on **any** store screen behind a dev flag. That widens `Q-C-HOLOO-09` (wording sweep) and `Q-C-HOLOO-07` (operation id on the invoice screen). |
| **M-031** (replaces M-030 §3) | Back: tab-shaped pill, cream, 40 px, **left** of the container, arrow left, label «بازگشت», hidden on Home; **parent-based** not history-based navigation; restores search/filter/row/scroll; unsaved-changes prompt «تغییرات ذخیره‌نشده دارید» / «ماندن» / «خروج بدون ذخیره»; Esc/Alt+Left/mouse back; journey test Home→Products→new→back→back | every W object's `edit` and `error state` rows (leaving a form mid-edit is part of the lifecycle) | **Split verdict, re-verified 2026-11-27 after #131/#134 landed — and the split matters.** **(a) Phone half `implemented`:** `src/Kandoo.App/Logic/CustomerBackNavigation.cs` holds the ruled logic with the exact wording as constants (`:21` «تغییرات ذخیره‌نشده دارید», `:24` «ماندن», `:27` «خروج بدون ذخیره») plus `BackOnHome`, `ShouldPromptUnsaved`, `BackGoesToParent`; it is wired at `CustomerOtpPage.xaml.cs:28,41,47`, `CustomerInvoicesPage.xaml.cs:281`, `CustomerInvoiceDetailPage.xaml.cs:227`, and pinned by `tests/Kandoo.App.Tests/CustomerBackNavigationTests.cs` (7 tests incl. `Unsaved_prompt_copy_is_the_ruled_wording`). **(b) Windows store half `missing`, and I must correct my own earlier wording:** the *navigation* is no longer history-only — `KandooTopBar.cs:174-190` now pops the modal if one is open, else pops when `stackCount > 1`, which is parent-equivalent, and it honours a `confirmLeave` guard (`:176`). The gaps are the **guard is never supplied by a store page** (`git grep confirmLeave` → only `CustomerOtpPage.xaml.cs:28`; `CreateInvoicePage`, `ProductEditorPage`, `ReturnsPage` pass none, so a mid-edit back still discards silently), and the **pill geometry is not the ruled one**: `KandooTopBar.cs:155-170` is `BackgroundColor = Colors.Transparent`, `CornerRadius = 10`, `MinimumWidthRequest = 104`, no arrow icon — M-031 §1 asks for a cream-filled tab-shaped pill with a left arrow. Also absent: restored search/filter/row/scroll on back, and Esc/Alt+Left/mouse back. Evidence: `src/Kandoo.App/Logic/CustomerBackNavigation.cs:21,24,27,40,47,55`; `KandooTopBar.cs:155-170,174-190`; `CustomerOtpPage.xaml.cs:28`; `CustomerBackNavigationTests.cs:13-57`; guard absent: `git grep -n confirmLeave -- src/` → 1 hit, the customer page|

**Consequence for M-029 §4 — re-checked 2026-11-27, still closed.** The done-rule says an order touching screens is not done until its matrix rows and checklist rows are filled **and its journey test is green**. What changed since my first pass: M-031's *phone* half now has unit-level proof (`CustomerBackNavigationTests`, 7 tests), and #131/#134 merged. What did **not** change: there is still **no journey test**. `git grep -n journey -- tests/` → **0 hits**, and nothing in `tests/` drives Home→Products→new→back→back. A unit test pins the back *logic*; M-029 §3 asks for a journey that walks the screens, which is a different artifact owned by C-PLAT. So **no Windows or store screen can be marked done under M-029 §4 yet** — and note the rule is deliberately not satisfiable by the unit tests that did land, or «the back logic is pinned» would silently become «the screen journey is green».

---

## How the screens were checked (honesty statement)

The screenshot pack used for every screen row is **`docs/evidence/bd77b4f/`** (70 files, `manifest.json` with per-file sha256, generated 2026-12-05T18:47:30Z from the installed `Kandoo-Setup-x64.exe`). It is on `main`; this branch's history replaced that directory with `docs/evidence/7efcbec/` (whose `screens.json` is `{"screens": []}`), so the files were read from `git show origin/main:docs/evidence/bd77b4f/<name>.png` and viewed directly. Statements about what is *on* a screen are from those pixels, not from the XAML alone; where the two disagree, the report says so and cites both.

Contrast was measured, not eyeballed: for each sample the crop's modal colour is the background and the glyph colour is the mean of the most-contrasting 10 % of pixels (the glyph core, not the anti-aliased fringe — a fringe-reading mistake I made once and corrected). Ratios use the WCAG 2.x formula.

| Sample (from the PNG) | Text | Background | Ratio | Verdict |
|---|---|---|---|---|
| Accounting dark — caption «فروش منهای قیمت خرید» | `#B8AB92` | `#2A221C` | 6.90:1 | passes |
| Accounting light — same caption | `#5C4933` | `#FFFFFF` | 8.55:1 | passes |
| Accounting dark — active rail «حسابداری» | `#2B1D0E` | `#F2A900` | 8.13:1 | passes |
| Accounting dark / light — helper under the title | `#B9AC93` / `#6C4B09` | `#1F1710` / `#FFF8E7` | 6.98 / 7.49 | passes |
| Settings dark — table label «پیامک» | `#B9AC93` | `#2A221C` | 6.98:1 | passes |
| Setup light — hint under the mobile field | `#807060` | `#FFFFFF` | 4.77:1 | passes |
| **Products light — selected filter chip «همه»** | `#FFF8E7` | `#F2A900` | **1.90:1** | **FAIL** |
| **Devices dark — connected-device row (name + «سطح: … · پلتفرم: HUB»)** | `#5A4630` | `#2A221C` | **1.75:1** | **FAIL** |

The two failures have the same root cause and it is systemic, not cosmetic: **the code-built list rows paint the light-theme tokens imperatively.** `StoreSidebarHelper.Ink` is `#2B1D0E` and `StoreSidebarHelper.MutedInk` is `#5A4630` — both *light* values — and 59 call sites assign them directly to `TextColor` in C#, where `AppThemeBinding` cannot follow a theme switch:

| Token used imperatively | on `DarkCard #2A221C` | on `DarkPage #1F1710` |
|---|---|---|
| `Ink #2B1D0E` (35 call sites) | **1.05:1** | **1.08:1** — invisible |
| `MutedInk #5A4630` (24 call sites) | **1.75:1** | **1.98:1** — invisible |
| correct pair `DarkText #F4EBDD` | 13.22:1 | — |
| correct pair `DarkMuted #B9AC93` | 6.98:1 | — |

Call sites: `AccountingPage.xaml.cs` 16, `ProductEditorPage.xaml.cs` 12, `CustomersPage.xaml.cs` 9, `ProductsPage.xaml.cs` 6, `SettingsPage.xaml.cs` 5, `ReceivablesPage.xaml.cs` 4, `DevicesPage.xaml.cs` 3, `ReturnsPage.xaml.cs` 3. The three screens with **data rows** are visible in the pack and are wrong in dark: `Page-Devices-dark.png` (the whole device card), `Page-Products-dark.png` (the «همه» chip), and `Page-Customers-dark.png` — while `Page-Accounting-dark.png`'s cards look right because those are XAML labels with `AppThemeBinding`, which is exactly the contrast that proves the C# path is the broken one. This is the M-026 §2 defect class (dark-theme labels unreadable) surviving in a place the token unit test cannot see, because `DesignTokenThemeContrastTests` only checks pairs declared in XAML. Recorded as `Q-C-HOLOO-12`.

**The pack is currently empty, and that is why the `UNVERIFIED` cells are `UNVERIFIED`.** Run 47867149509's step 17 fails before any store screen is reached — the wizard adopts a Hub whose bootstrap proof it cannot verify (`HubSupervisor.cs:143`; `EnsureStartedWithCurrentProof` is absent on `main`), so the setup task throws and step 3 never renders. The committed pack is `screens | 0`, gate `FAIL`, `empty-pack`. Every row below therefore rests on **`docs/evidence/bd77b4f/`** (committed, 70 files) and on `path:line`, **not** on a fresh capture. Diagnosis and ownership: **`docs/questions/Q-AUDIT-SETUP-HUB-ADOPT.md` (opened in PR #129)**.

No screen in the pack is a phone screen (no Android capture exists in the repository — `git log --all -- '*Phone*evidence*'` → 0). Every **P** row in this matrix is therefore answered from the code only (`src/Kandoo.App/Platforms/Android/AndroidStore*.cs`, 6 pages) and is marked as such; there is no phone screenshot evidence anywhere in the repo. That gap is recorded in `screen-checklist.md` §Evidence gap and is not claimed as tested.
