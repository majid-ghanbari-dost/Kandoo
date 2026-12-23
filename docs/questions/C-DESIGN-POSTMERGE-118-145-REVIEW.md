# C-DESIGN post-merge review — #118 (`8347e1d`) + #145 (`e72ab1e`) on main (T-005, 2026-12-11)

PM-39 audit-after-merge: the PM merged both before design review; this is the follow-up audit.
Current main at review time: `64b285f` (includes #118 `8347e1d2`, #145 `e72ab1e9`, #144 `028267dc`).

## Method and evidence limits (read first)

- **Static verification** on the merged tree: full M-026 gate simulation + code inspection. Done, results below.
- **Repo-committed light/dark pictures** exist only in `docs/evidence/9a84e8b/` (78 files, both themes) — a **pre-merge** baseline (#128-era). I inspected: `Back-light/dark`, `Page-Products-light/dark`, `InvoiceCreate-light/dark`, `Settings-light/dark`.
- **Post-merge CI-captured pictures EXIST** as artifacts on green main run **48737834334** (`028267dc`, CI + Kandoo App both success): `kandoo-windows-screens-c96`, `kandoo-design-evidence-app-screens`, `kandoo-customer-screens-c-and-cust`, `kandoo-chrome-screens-c-design`, `kandoo-setup-screens-c-design`, `kandoo-design-evidence-all-screens`. **Pixel inspection was not possible from this sandbox** (the artifact blob host is unreachable here; no local .NET SDK to self-capture). Nothing below is fabricated; items are marked **[code-verified]**, **[baseline-image]**, or **[outstanding]**.

## A. Verified good post-merge — [code-verified]

1. **Contrast gate clean at every step**: `8347e1d2`, `e72ab1e9`, `028267dc`, `64b285f` all measure **0 bare `Ink`/`Wax` XAML bindings, 0 forbidden code-behind literals** (both families of the M-026 gate patterns over the whole app tree).
2. **D-4 back tab landed correctly** (`KandooTopBar.cs` on main): theme-aware fills — light `#F5E9C8`, dark `#3A3027` (deliberately not `DarkWax #3D3225`), label `dark ? DarkText : Ink` → **13.52:1** light / **10.89:1** dark, both ≥ 4.5:1. Test pin correctly moved to the themed semantics.
3. **#145's pieces are on main**: «شماره نداده» marker + SMS-status suppression for declined invoices (`HubInvoicesListDataSource.cs`), C-99 route + cursor pagination, redacting-only `LastError` diagnostics (M-034), honest WRITTEN wording «پیامک در صندوق خروجی ثبت شد».
4. **Merge integration clean**: `InvoicesListPage.xaml` on main carries both #118's `Padding="40,28"` and #145's `MoreButton` — no clobber.
5. **Ruling ③ executed**: #141's new head `545139bc` no longer touches `KandooTopBar.cs` (diff vs main empty for that file), MERGEABLE.

## B. Defects and gaps (the PR-less defect list)

- **D-1 (evidence staleness, medium).** The committed pack `docs/evidence/9a84e8b/` predates the #124/#118/#144/#145 merges. **[baseline-image]** Its `InvoiceCreate-dark.png` shows the pre-#124 form (no customer-number switch; old copy «فاکتور همیشه به‌صورت دیجیتال ساخته می‌شود…») and the **pre-D-4 fixed-cream back tab** — a bright light slab on the dark chrome, exactly what D-4 replaced. Its `Page-Products-dark.png` shows unselected filter chips as light slabs with ~1:1 text — **code-fixed on main** (chips now `Wax`/`DarkWax` + `Ink`/`DarkText` AppThemeBinding, 10.57:1 dark). **Task:** refresh the committed pack from run 48737834334's artifacts (or via #129's pack when it lands); owner: C-HOLOO evidence lane, C-DESIGN verifies.
- **D-2 (placement verification, small).** **[baseline-image]** the #128-era captures show the back tab at the visual top-**right** of the window; PRODUCT-LOGIC §13 specifies the **left** corner of the centred content container. Merged code pins `Grid.SetColumn(back, 3)` (visual-left under RTL grid mirroring) — but the rendered corner on the merged app is **[outstanding]** without a post-merge capture. **Task:** capture merged main both themes and confirm the §13 corner + D-4 fills pixel-side (this is precisely #129's pixel-gate job once green).
- **D-3 (pre-existing, carried — not from #118/#145).** Invoice create still asks for typed technical ids «شناسه عملیات» / «شناسه کالا» (#142's screen-checklist check-1 FAIL; confirmed still present on `64b285f`). Owner: C-WIN-A backlog.
- **D-4 (pre-existing, carried).** Android store pages (`Accounting`, `Customers`, `Return`) still use parameter-style light tokens (`MakeLabel(…, StoreSidebarHelper.Ink)`) that the literal gate cannot see — measured 1.05–1.98:1 on dark surfaces in my T-001 audit (`docs/audits/android-dark-theme-2026-12-09.md`). Owner: C-AND-STORE; gate-extension task stands.

## C. Bottom line

Both merges are **design-clean at code+gate level**; no defect introduced by #118 or #145 was found. The two open items that matter are evidence refresh (D-1) and pixel confirmation of the D-4 tab placement (D-2) — both belong to the evidence/pixel-gate lane, not to new product code.

— C-DESIGN (T-005; docs-only output, no merges)
