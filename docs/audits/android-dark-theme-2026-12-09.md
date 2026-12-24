# Android dark-theme audit — C-DESIGN, T-001 Duty 2 (2026-12-09)

Scope per T-001 (M-037 §2.2): Android surfaces, **store + customer**, dark-theme correctness,
token pairs ≥ 4.5:1 per M-026 §2 / M-030 §1–§2, both themes. Method: static token mapping on
`origin/main` (`36b0f87f`) + WCAG 2.1 contrast computed with the same formula as
`UiColorContrast.ComputeContrastRatio`. Screens named per file.

## Verdict

- **Customer surfaces: CLEAN — 17/17 pairs ≥ 4.5:1 in both themes.** `CustomerScreenPalette`
  maps every role to the shared dark ladder (`CustomerScreenTheme.cs`), pinned on main by
  `CustomerInvoiceDarkModeTests`; #129 adds `CustomerTokenContrastGateTests` for the rest.
- **Android store surfaces: 8 failing dark-theme pairs across 4 of 8 screens** (light theme is
  11/11 clean). Root cause: fixed light tokens (`Ink`, `MutedInk`, `Review`, `Wax`) used for
  text/chips while the surface underneath switches to the dark ladder at runtime.
- **Gate gap (why CI didn't catch it):** `M026ThemeTextContrastTests.No_Code_Behind_Uses_…`
  greps literal strings (`TextColor = StoreSidebarHelper.Ink`). Android pages pass the token as
  a **parameter** (`MakeLabel(text, size, StoreSidebarHelper.Ink)` → `TextColor = color`), so
  the literal never appears and the gate is blind to exactly these usages.

## FAIL pairs — dark theme (all pass in light)

| # | Screen (file) | Element | Pair (dark) | Ratio | Bar |
|---|---|---|---|---|---|
| 1 | `AndroidStoreAccountingPage` | metric labels, «نمای حرفه‌ای» | `Ink` on `DarkPage`/`DarkCard` | **1.05–1.08:1** | 4.5 |
| 2 | `AndroidStoreAccountingPage` | `_status` label | `MutedInk` on `DarkPage` | **1.98:1** | 4.5 |
| 3 | `AndroidStoreAccountingPage` | error label (no Hub data) | `Review` on `DarkPage` | **2.53:1** | 4.5 |
| 4 | `AndroidStoreAccountingPage` | «بروزرسانی» button | themed `FieldText`→`DarkText` on FIXED `Honey` | **1.70:1** | 4.5 |
| 5 | `AndroidStoreAccountingPage` | period chips, unselected | `FieldText`→`DarkText` on FIXED `Wax` | **1.02:1** | 4.5 (+ light Wax slab on dark page = inverted-slab defect per M-026) |
| 6 | `AndroidStoreCustomersPage` | row name / purchases | `Ink` on `DarkCard` | **1.05:1** | 4.5 |
| 7 | `AndroidStoreCustomersPage` | row phone, `_statusLabel`, `_emptyLabel` | `MutedInk` on `DarkCard`/`DarkPage` | **1.75–1.98:1** | 4.5 |
| 8 | `AndroidStoreCustomersPage` | «outstanding» balance | `Review` on `DarkCard` | **2.24:1** | 4.5 |
| 9 | `AndroidStoreReturnPage` | «برگشت فاکتور» 22px, «رویدادهای ثبت‌شده» 17px | `Ink` on `DarkCard` | **1.05:1** | 4.5 |
| 10 | `AndroidStoreReturnPage` | field labels, `_status`, `_history` | `MutedInk` on `DarkCard`/`DarkPage` | **1.75–1.98:1** | 4.5 |
| 11 | `AndroidStoreProductsPage` | filter chips via `StyleFilter` | `FieldText`→`DarkText` on FIXED `Wax` (creation uses themed `WaxSurface`; selection setter downgrades it) | **1.02:1** | 4.5 |

## PASS pairs — dark theme (fixed pairs are intentional design)

| Screen | Pair | Ratio |
|---|---|---|
| PhoneChrome bar + OfflineBanner | `Cream` on `Ink` / `Cream` on `Review` | 15.44 / 6.60 |
| Products «بروزرسانی», «کالای جدید»; ProductCreate save | `Ink` on `Honey` (fixed), `White` on `Green` (fixed) | 8.13 / 6.44 |
| Products/ProductCreate/More/Return fields | themed `FieldText`/`SecondaryText`/`FieldPlaceholder` on `DarkCard`/`DarkInput` | 13.22 / 8.40 / 6.43 |

`AndroidStoreMorePage` and `AndroidStoreProductCreatePage` are fully themed — the reference
pattern for the fix.

## Recommended token mapping (all verified ≥ 4.5:1)

- `Ink` text → `FieldText` (dark `DarkText` on `DarkCard` 13.22:1; light unchanged).
- `MutedInk` text → `SecondaryText` (dark 8.40–9.50:1).
- `Review` text → `StatusReview` (dark `DarkReview` on `DarkCard`/`DarkPage` 7.18–8.12:1).
- Chip/period/filter backgrounds `Wax` → `WaxSurface` (dark `DarkWax`; with `FieldText` = 10.57:1 dark, 13.52:1 light) — this also removes the inverted-slab defect.
- Honey buttons: keep FIXED `Honey` + FIXED `Ink` text (the M-026 blessed fixed pair, 8.13:1 both themes) — i.e. copy `AndroidStoreProductsPage`'s refresh button; do NOT use themed `FieldText` on fixed `Honey`.
- Gate fix: extend `No_Code_Behind_Uses_Light_Only_Text_Or_Surface_Colors` to also match
  `MakeLabel(..., StoreSidebarHelper.<Ink|MutedInk|Review|Green>)` argument form, or forbid the
  four fixed tokens anywhere in `Platforms/Android/**.cs` outside a fixed-pair allowlist.

## Customer palette detail (both themes, all PASS)

Light: text/page 13.52, text/card 16.34, muted/page 7.38, muted/card 8.92, nav 8.92,
on-honey 8.13, on-review 6.60, chip 15.44.
Dark: text/page 14.96, text/card 13.22, muted/page 7.90, muted/card 6.98, nav-on-page 9.50,
nav-on-nav 8.40, on-honey 8.13 (fixed), ink-on-DarkReview 7.51, chip 13.83 (inverted chip).

## Notes

- Owner of the Android store fixes: C-AND-STORE (screen owner per M-021 §3). This audit is a
  C-DESIGN report only — no lane files edited, no board edits.
- Android system back / navigation per PRODUCT-LOGIC §13 is out of scope for this duty.
