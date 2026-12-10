# Q-C-HOLOO-14 — Windows ships a customer mode that `PRODUCT-LOGIC.md` §1 says does not exist

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §2 (screen checklist — three screens found while counting pages) · **Status**: open, for the PM

`docs/PRODUCT-LOGIC.md` §1, marked **[M]** (the PO's own decision): «Windows software: store mode only in MVP; **customer mode exists only on Android**».

The Windows app builds three customer-mode screens and reaches them from the store root:

| Screen | Title | Reachable how |
|---|---|---|
| `src/Kandoo.App/CustomerOtpPage.xaml` | «ورود به کندو» | «ورود به حساب مشتری» button in the «حساب مشتری» card |
| `src/Kandoo.App/CustomerInvoicesPage.xaml` | «فاکتورهای من» | «فاکتورهای من» button in the same card |
| `src/Kandoo.App/CustomerInvoiceDetailPage.xaml` | «فاکتور» | pushed from the list |

The card renders whenever the local profile role is Customer **or Both** — `src/Kandoo.App/MainPage.xaml.cs:97` (`CustomerPanel.IsVisible = _profile.Role is AppUserRole.Customer or AppUserRole.Both`), with the pushes at `MainPage.xaml.cs:108-112` and the role-start mapping at `RoleStartPages.cs:21`. None of the three pages is `#if ANDROID`-guarded. Role selection itself offers «مشتری» and «هر دو» on Windows (`RoleSelectionPage.xaml`).

So the shipped Windows binary contains a customer login, a customer invoice list and a customer invoice detail — i.e. the MVP's customer-facing flow — on a platform where §1 forbids it.

**Why this matters for M-029**

1. It is invisible to the two audits that came before: M-027 §1's screen list named store screens; the 2026-12-01 logic audit covered the Hub, not the Windows app; and `docs/design/` has `Customer-*.dc.html` boards, so a renderer would treat them as approved screens.
2. These three screens are the only ones in the checklist whose **Hub/Cloud dependency** cannot be satisfied from the store PC at all (customer OTP goes through the Cloud), which is why their check 8 is `FAIL` rather than "not applicable".
3. It affects the lifecycle matrix's §3 customer row: if Windows is store-only, the customer object has no Windows surface and its "read" cell should point at the phone, not at `CustomersPage`.

**Options — I am not choosing**

1. **Match the spec**: gate the panel and the three pages to Android (`#if ANDROID` or a runtime `DeviceInfo.Platform` check), and hide «مشتری»/«هر دو» in Windows role selection. Cheapest, and it makes the Windows build smaller.
2. **Update the spec**: the PO may have changed his mind since §1 was written, in which case §1 gets an amendment and the three screens get a checklist pass (they currently have no capture at all).
3. **Leave as-is and document**: only defensible if the pages are unreachable in release builds, which they are not.

Until this is answered I have counted them as real screens (they are reachable), marked their contrast `UNVERIFIED` (no capture exists), and flagged the spec conflict here rather than silently "fixing" either side.
