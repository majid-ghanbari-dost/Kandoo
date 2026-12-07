# Q-C-HOLOO-12 — Dark theme is broken wherever a row is built in C#, and the token test cannot see it

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §2 (check 9 on all 24 screens), M-026 §2 · **Status**: open, for the PM

M-026 §2 ruled that every text colour token must reach 4.5:1 in **both** themes, and asked for "a unit test over the token pairs (foreground/background) that fails the build below 4.5:1". That test exists and is green — `tests/Kandoo.App.Tests/DesignTokenThemeContrastTests.Light_Body_Text_Pairs_Meet_4_5_To_1` / `Dark_Body_Text_Pairs_Meet_4_5_To_1`. It does not catch this defect, because it only checks pairs **declared in XAML**.

The defect: `StoreSidebarHelper` exposes **light-only** tokens, and C# code assigns them directly to `TextColor` on rows it builds at runtime, where `AppThemeBinding` cannot follow a theme switch:

- `src/Kandoo.App/StoreSidebarHelper.cs:26` → `Ink = #2B1D0E`
- `src/Kandoo.App/StoreSidebarHelper.cs:31` → `MutedInk = #5A4630`

| Token | on `DarkCard #2A221C` | on `DarkPage #1F1710` | required |
|---|---|---|---|
| `Ink #2B1D0E` (35 call sites) | **1.05:1** | **1.08:1** | 4.5:1 |
| `MutedInk #5A4630` (24 call sites) | **1.75:1** | **1.98:1** | 4.5:1 |
| correct: `DarkText #F4EBDD` | 13.22:1 | — | — |
| correct: `DarkMuted #B9AC93` | 6.98:1 | — | — |

Call sites per file: `AccountingPage.xaml.cs` 16, `ProductEditorPage.xaml.cs` 12, `CustomersPage.xaml.cs` 9, `ProductsPage.xaml.cs` 6, `SettingsPage.xaml.cs` 5, `ReceivablesPage.xaml.cs` 4, `DevicesPage.xaml.cs` 3, `ReturnsPage.xaml.cs` 3.

**Visible in the shipped pack** (`docs/evidence/bd77b4f/`, read from `origin/main`): the whole connected-device card in `Page-Devices-dark.png` measures **1.75:1** (name `1.05:1`) — the user cannot read which device is paired or its level. `Page-Products-light.png` additionally shows the selected chip «همه» at **1.90:1** (Cream `#FFF8E7` on Honey `#F2A900`; the correct pair `#2B1D0E` on Honey is 8.13:1). `Page-Accounting-dark.png` looks right precisely because those are XAML labels with `AppThemeBinding` — the contrast that proves the C# path is the broken one.

Note also that three files carry comments proudly explaining this fix was applied to the *empty-state title* only (`CustomersPage.xaml.cs:361`, `DevicesPage.xaml.cs:208`, `ProductsPage.xaml.cs:324`, `ReceivablesPage.xaml.cs:187`): the lesson was learned for one label and not applied to the rows.

**What is unclear** — the fix is mechanical, the ownership is not:

1. Which lane does it. The files are all `src/Kandoo.App` → C-WIN-A per R-026 §4, but C-WIN-B owns most of these screens' content and C-DESIGN owns the tokens. A 59-site sweep across both C-WIN-A and C-WIN-B paths is exactly the cross-path case the rules say to file first.
2. The rule: should `StoreSidebarHelper.Ink`/`MutedInk` be **removed** (forcing every call site to a themed resource), or kept for light-only contexts (the dark sidebar rail is intentionally dark in both themes)? Removing them is the only version a test can enforce.
3. The gate: a unit test that walks the C# sources and fails on any `TextColor = StoreSidebarHelper.Ink` would have caught all 59; a pixel gate over the captured screen would have caught the two visible ones. M-027 §1/§2 (PR #129) already builds the second; the first is a five-line test. Both are worth having — pick one as binding.
