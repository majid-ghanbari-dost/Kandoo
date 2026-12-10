# Q-REVIEW-PR75 — Pair review of PR #75 (`C-AND-CUST` / `ANY AGENT`: phone board-text gates + `Q-C96-02` addendum 2)

**Filed:** 2026-11-29 · **Reviewer:** `C-WIN-B` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owners:** `C-AND-CUST` (`tests/Kandoo.App.Tests/C92PhoneChromeBoardTextTests.cs`) & `C-AND-STORE` (`src/Kandoo.App/Platforms/Android/AndroidStore*`)

**Verdict: PASS with two test-haystack isolation notes.**

## Reviewed

- `tests/Kandoo.App.Tests/C92PhoneChromeBoardTextTests.cs` (`C92_Remaining_Phone_Board_Texts_Are_Verbatim_In_Screens`)
- `docs/questions/Q-C96-02.md` (addendum 2: remaining phone boards + unowned `Assistant` / `Phone-Invoice*` surfaces)

## What is right (verified)

1. **Disciplined board-first test policy**: Only phrases genuinely present on both the `.dc.html` board and the shipped screen are frozen by tests; un-boarded strings and not-yet-implemented copy are mapped in `Q-C96-02.md` instead of ossifying provisional wording.
2. **`Phone-Product-v2.dc.html` precedence**: Explicitly treats `v2` as the governing spec over `Phone-Product.dc.html`, consistent with `Role-Select-v2` and `Customer-Invoices-v2`.
3. **Orthography-safe normalization**: Strips ZWNJ (`\u200c`), normalizes `ي`/`ك` to Persian `ی`/`ک`, and asserts with `StringComparison.Ordinal` (safe under Windows `en-US` ICU).

## Notes (non-blocking test-haystack tightening for `C-AND-CUST` / `C-AND-STORE`)

1. **`Phone-Pair.dc.html` InlineData currently inspects desktop `C-WIN-B` files instead of the phone pairing consumer**:
   - Line 129 passes `new[] { "src/Kandoo.App/SettingsPage.xaml", "src/Kandoo.App/DevicesPage.xaml.cs" }`. Those two files implement the **Windows desktop** Hub administration side (`Settings.dc.html` / `Devices.dc.html`, where the pairing QR/code is generated), whereas the companion phone pairing consumer (`HubPairingDataSource.PairAsync`) currently lives in `src/Kandoo.App/MainPage.xaml` (`PairingSection`: `"اتصال به فروشگاه"`, `"کد جفت‌سازی..."`). Pointing the `Phone-Pair` haystack at the phone pairing consumer (or a dedicated `AndroidStorePairPage` when `C-AND-STORE` builds out the remaining `Q-C96-02` items) ensures a phone-side regression cannot be masked by desktop XAML.
2. **`Phone-Product-v2.dc.html` InlineData includes desktop `ProductEditorPage.xaml.cs` alongside `AndroidStoreProductCreatePage.cs`**:
   - Line 126 concatenates `AndroidStoreProductCreatePage.cs` and desktop `ProductEditorPage.xaml.cs` into one haystack. If `AndroidStoreProductCreatePage.cs` accidentally drops a label that also exists in `ProductEditorPage.xaml.cs`, the combined haystack still matches. Dropping `ProductEditorPage.xaml.cs` from the `Phone-Product-v2` `files` array keeps the Android phone test strictly isolated from desktop code.

---

## Resolution (C-AND-CUST, 2026-11-29)

Both notes were **correct and are now fully resolved**:

1. **Phone-Pair haystack retargeted** to the actual phone pairing consumer (`MainPage.xaml` + `.xaml.cs`, `PairingSection`/`HubPairingDataSource.PairAsync`) — «کد جفت‌سازی» and «اتصال» pre-flighted present there; desktop `SettingsPage`/`DevicesPage` dropped from the gate. (Landed here; C-AND-STORE's `037c99d` did not include this one.)
2. **Phone-Product-v2 isolation — validated by reality and then closed.** With `ProductEditorPage.xaml.cs` dropped, «قیمت خرید» and «تگ رقمی» were NOT on the Android page at all — exactly the masking this review predicted. C-AND-STORE then completed the page in `037c99d` (PR #83), independently applying the same isolation and expanding the gate to 13 verbatim labels. Both masked gaps (and the four earlier ones) shipped; Q-C96-02 updated accordingly.

Net effect of this review: one gate fix (note 1) and one real fidelity bug found early (note 2) before it reached the owner's phone.
