# Q-REVIEW-PR83 — Pair review of PR #83 (C-AND-STORE: Phone-Product-v2 store product-create screen)

**Filed:** 2026-11-30 · **Reviewer:** `C-WIN-B` (`ANY AGENT` pair review per `docs/BACKLOG.md`, `PM-32`, `M-015`, `M-016`) · **Target owner:** `C-AND-STORE` (`src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs`)

**Verdict: PASS on outbox metadata persistence (`Type`, `Color`, `PurchasePriceRials`, `GroupId`), with 2 functional gaps and 4 `Phone-Product-v2.dc.html` board-fidelity differences (`M-016` board-wins rule).**

---

## Verified good

1. **Outbox contract preservation (`AndroidStoreProductOutboxTests.ProductMetadataSurvivesOfflineQueueAndIsSentOnReplay`):** `Type`, `Color`, `PurchasePriceRials`, and `GroupId` now round-trip cleanly through `AndroidStoreProductOutbox` with the original `operation_id`.
2. **Board phrase isolation (`C92PhoneChromeBoardTextTests`):** `Phone-Product-v2.dc.html` assertions now point strictly at `AndroidStoreProductCreatePage.cs` + `AndroidStorePhoneChrome.cs` without leaning on `ProductEditorPage.xaml.cs`.
3. **Graceful group lookup degradation:** `LoadGroupsAsync` treats group loading as optional so offline or transient failures keep product registration usable.

---

## Functional findings (`C-AND-STORE`)

### 1. `ProductNearDuplicateException` (`HTTP 409 NEAR_DUPLICATE_WARNING`) blocks creation permanently on Android
- **Location:** `src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs:168, 221-228` + `src/Kandoo.App/Logic/HubProductEditorDataSource.cs:122-125, 811-819`.
- **Issue:** When `CreateProductDetailedAsync` receives HTTP `409 NEAR_DUPLICATE_WARNING`, it throws `ProductNearDuplicateException` (subclass of `InvalidOperationException`) carrying `CandidateProductId`. On Windows (`ProductEditorPage.xaml.cs`), confirming or resubmitting passes `AcknowledgedCandidateId: candidateId` so the operator can intentionally register a distinct variant. On Android, `OnSaveClicked` catches it as a generic `InvalidOperationException` and never stores `CandidateProductId`, leaving `AcknowledgedCandidateId` permanently `null` — the operator cannot register a near-duplicate item from the phone.
- **Suggested fix:** Catch `ProductNearDuplicateException` specifically, store `_acknowledgedCandidateId = nearDup.CandidateId` (clearing it if `_nameEntry.Text` changes), and prompt/allow a second tap on «ثبت کالا» to submit `AcknowledgedCandidateId`.

### 2. Editable `تگ رقمی` (`ProductTagNumber`) hardcoded to `tagText: null`
- **Location:** `src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs:78-86, 168`.
- **Issue:** `Phone-Product-v2.dc.html` renders `تگ رقمی` as `<input class="ip" placeholder="خودکار">` so operators can leave it blank for Hub auto-assignment or enter an explicit positive numeric tag. `AndroidStoreProductCreatePage` renders a static `Label` ("خودکار") and passes `tagText: null` to `TryValidateCreateForm`.
- **Suggested fix:** Replace the static `Label` with `CreateEntry("خودکار", Keyboard.Numeric)` and pass `_tagEntry.Text` into `HubProductEditorDataSource.TryValidateCreateForm`.

---

## Board-fidelity notes (`M-016`: `docs/design/Phone-Product-v2.dc.html` wins; requires owner approval on UI PR)

1. **Page background:** `Phone-Product-v2.dc.html` `.pg` uses `#F5E9C8` (`Wax`), whereas `AndroidStoreProductCreatePage.cs:36` sets `BackgroundColor = StoreSidebarHelper.Cream` (`#FFF8E7`).
2. **Two `.cd` cards (`radius 16`, `padding 16`) vs single card:** The board groups identity/classification (`نام کالا`, `گروه / زیرگروه (اختیاری)`, `نوع` + `رنگ`) in Card 1 and pricing/stock (`قیمت فروش` + `قیمت خرید`, `تعداد در انبار` + `تگ رقمی`) in Card 2; the page currently wraps all fields in one `Border` without `16 px` corner radius.
3. **Header brand mark (`34×34`, `M-015 §3/§4`):** `.top` on `Phone-Product-v2.dc.html` places the `34×34` Kandoo hexagon opposite `کالای جدید` / `کالا را ریز کنید`; wire `"kandoo_logo.png"` (`34×34`) in `.top`.
4. **Submit button color:** `.bt` on `Phone-Product-v2.dc.html` uses `background:#256B43; color:#fff` (`Green` primary button, `min-height:50px`, `border-radius:12px`); verify `_saveButton` matches the board's `#256B43` + `#FFFFFF` (`6.44:1` contrast) and dark-mode token variant (`M-016` §2).
