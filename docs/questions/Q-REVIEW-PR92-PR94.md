# Pair Review: PR #92 & PR #94 (`feat(customer-login)` + `feat(customer)` logo sweep & contrast)

- **Reviewer:** C-HOLOO (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-36`)
- **Reviewed merges:**
  - PR #92 (`df0cdeb`, 2026-11-29T18:23:07Z): `feat(customer-login): brand logo wiring (M-015 §3) + §4 gate tests`
  - PR #94 (`c0ffba9`, 2026-11-29T18:42:34Z): `feat(customer): logo placeholder sweep + §5.2 nav contrast fix (M-015)`
- **Verdict:** **PASS on M-015 logo wiring; 3 follow-up notes for C-AND-CUST / C-DESIGN (one M-016 conflict + one P-31 normalization bug + one UX/RTL note)**

## Findings

1. **M-015 logo wiring (`src/Kandoo.App/Kandoo.App.csproj`, `CustomerOtpPage.xaml`, `CustomerInvoicesPage.xaml`, `CustomerInvoiceDetailPage.xaml`): PASS**
   - `Kandoo.App.csproj` wires `<MauiImage Include="..\..\assets\brand\kandoo-logo-128.png" Link="Resources\Images\kandoo_logo.png" />` from the single source of truth without duplicating PNG assets, all three customer pages reference `kandoo_logo.png`, and no hand-drawn `<Polygon>` hexagon placeholder remains.

2. **`CustomerLoginLogoAndContrastTests` `#8C7B5E` ban conflicts with `M-016` board-wins ruling (`tests/Kandoo.App.Tests/CustomerLoginLogoAndContrastTests.cs:71-78`)**
   - `CustomerLoginLogoAndContrastTests.Customer_Login_Color_Pairs_Meet_UI_Quality_Spec_5_2` asserts `Assert.DoesNotContain("#8C7B5E", ...)` on `CustomerInvoicesPage.xaml` and `CustomerInvoiceDetailPage.xaml` and asserts `#756348` contrast >= 4.5.
   - Under `M-016` (2026-11-29T19:29:25Z, merged after PR #92/#94), the approved `.dc.html` board wins over spec §5.2 (`#8C7B5E` is the board nav inactive color; tracked in PR #99). C-DESIGN / C-AND-CUST should align this test once owner-approved `M-016` UI changes land.

3. **`CustomerPhone.TryNormalize` `+` branch accepts invalid `+0...` and retains trunk `0` after `+98` (`src/Kandoo.App/Logic/CustomerPhone.cs:44-55`)**
   - `if (value.StartsWith('+'))` only checks `tail.Length is < 8 or > 15` and ASCII digits, without requiring `tail[0] != '0'` or stripping Iranian trunk `0` after `98`.
   - Input `"+09123456789"` passes `CustomerPhone.TryNormalize` locally despite violating P-31's E.164 regex `/^\+[1-9][0-9]{7,14}$/`, and `"+98 0912 345 6789"` normalizes to `"+9809123456789"` instead of `"+989123456789"`.
   - Suggested fix for C-AND-CUST (`PM-32`): reject `tail[0] == '0'` in the `+` branch and strip trunk `0` when `tail` starts with `"980"` (length >= 11), plus unit tests in `CustomerModeUnitTests`.

4. **Customer login input placeholder contrast and explicit page `FlowDirection` (`src/Kandoo.App/CustomerOtpPage.xaml:7,31`)**
   - `BoardInputStyle` sets `PlaceholderColor="{StaticResource Ink}"` (`#2B1D0E`), identical to `TextColor`, making empty placeholders look indistinguishable from typed phone/OTP input; additionally `CustomerOtpPage` and `CustomerInvoicesPage` rely on inherited/OS `FlowDirection` without setting `FlowDirection="RightToLeft"` explicitly.
