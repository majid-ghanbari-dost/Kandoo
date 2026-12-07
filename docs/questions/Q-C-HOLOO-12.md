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

---

**Update 2026-11-27 — item 1 is answered by work already in flight, and items 2–3 got sharper.** PR **#128** (branch `arena/ae34a30a-kandoo`, head `0dd88cb0`, CI green on that head) independently found and is fixing exactly this defect. It answers the ownership question in practice — C-WIN-A is doing the sweep and **also owns `StoreSidebarHelper.cs`**, which `Q-C-HOLOO-13`/`Q-C-HOLOO-14` place on C-WIN-A's side of R-026 §4 — so a separate question filed to route the sweep would only duplicate live work. What #128 implements, read from its branch:

- keeps `Ink`/`MutedInk` as **light-only constants** (so the dark rail that is intentionally dark in both themes keeps working) and adds theme-resolving accessors `CardSurface`/`PrimaryText`/`MutedText` that call `ResolveToken` against `DesignTokens.xaml` with mirrored dark fallbacks — this is option *keep*, not option *remove*, and it answers item 2 the pragmatic way;
- converts the call sites: `AccountingPage` 16→0, `ProductEditorPage` 12→0, `ReceivablesPage` 4→0, `ReturnsPage` 3→0, `CustomersPage` 9→2, `ProductsPage` 6→1, `DevicesPage` 3→1, `SettingsPage` 5→2.

Two consequences that change this question rather than close it. **(a)** The residual sites are still defects, not intentional dark rail — e.g. `DevicesPage.xaml.cs:265` (`TextColor = device.IsRevoked ? StoreSidebarHelper.MutedInk : StoreSidebarHelper.Ink`) inside the device row that `Page-Devices-dark.png` proves unreadable. Item 3 therefore still stands, and it matters more: a source-walking test would now have to accept the accessors while rejecting the raw constants, so it cannot simply ban `StoreSidebarHelper.`. **(b)** #128 is `CONFLICTING`/`DIRTY` against `main` — 41 commits behind, 8 files changed on both sides of which **4 conflict for real** (`CustomerInvoiceDetailPage.xaml`, `CustomerInvoicesPage.xaml`, `CustomerInvoicesPage.xaml.cs`, `CustomerLoginLogoAndContrastTests.cs`, per `git merge-tree`). Its `StoreSidebarHelper.cs` changes are conflict-free (`main` has not touched that file since the merge base). Its own body attributes its capture success to wizard fixes that are **not on `main`** — so the fix cannot be assumed to land soon, and this audit's FAILs stay accurate meanwhile.
