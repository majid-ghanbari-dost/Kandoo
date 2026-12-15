# T-005.1 — «بازگشت به صفحهٔ قبلی» back tab invisible after pop-back onto the Products section page
## Root-cause investigation report (read-only against source; no Kandoo code changed)

**Date:** 2026-12-11 · **Scope:** PO directive 2026-12-11 ("focused root-cause investigation before any visibility-rule change … the timing-only fix was CI-inert, so do not proceed with the sticky-show rule yet") · **PR:** #141 (OPEN, NOT READY, DO NOT MERGE) · **Head under investigation:** `e315335` (App code head = `7d96aa8`, consumed)
**Evidence base:** CI check-run annotations (blob artifacts unreachable from this lane, HTTP 000), this branch's sources, MAUI `8.0.100` source at tag `8.0.100` (fetched read-only from GitHub), and the ps1 journey driver `scripts/Test-NavigationJourney.ps1` (unchanged).

---

## 1. The failure, exactly

`scripts/Test-NavigationJourney.ps1`, step `BACK_TO_HOME` (line 418): after returning from the new-product sub-page to the Products page (`BACK_TO_PRODUCTS` succeeded — the filter `ماشین` and the `کالای جدید` button were verified visible right before this step), the journey looks for «بازگشت به صفحهٔ قبلی» for 15 s and fails. The UIA census printed with the failure is byte-identical across the three independently verified heads tried so far (`d2fb808`, 600/1500 ms re-dispatch → runs 48752026193 / 48752016603; `7d96aa8`, 500 ms re-dispatch via `c59d7ba` → runs 48759324902 / 48759317819, check-run `149897055405`; `e315335`, docs-amendment head (2026-12-11) → run 48763314130, job `149910407160`):

```
بازگشت به صفحهٔ
قبلی|off=True|en=True|id=|rect=∞,∞,-∞x-∞
```

`rect=∞,∞,-∞x-∞` is the UIA "no coordinates" signature of a WinUI element whose `Visibility=Collapsed` — i.e. the control exists in the tree, stays enabled, and is collapsed. `off=True` (IsOffscreen) and `en=True` (IsEnabled). The same census ALSO shows the row button «حذف کالای ماشین لباسشویی» as `off=True|en=True|rect=∞,∞,-∞x-∞` (see §7) — an in-page anomaly that is **not explained** and is **not** used as evidence for the back-tab root cause.

The rows visible in that census (filter chips, «کالای جدید», «ثبت کالای جدید» texts, «ویرایش کالای ماشین لباسشویی» at `rect=10,614,61x38`) prove the Products page content was presented; only the «بازگشت» tab (a `Button` in the shared top bar) is collapsed.

**An important scope fact:** no journey step before `BACK_TO_HOME` ever asserts the back tab on the Products page. The tab may therefore never have been visible **at any point** on this branch — i.e. this may be a since-attach defect on this page/instance, not strictly a pop-specific one. "Worked before the pop, broke after the pop" is NOT established by the journey.

---

## 2. Working hypothesis under investigation (falsified)

The 2026-12-11 authorization assumed: *on pop-back MAUI re-binds the page's navigation proxy around `Appearing`, so the immediate `Update()` can observe a stale/absent stack; re-dispatch 500 ms later re-evaluates with the settled value.* That model was implemented as `7d96aa8` (delayed `DispatchDelayed(Update(page))`) and is **CI-proven inert** (census byte-identical, §1), as was the Products-scoped `d2fb808` (reverted in `bbf6559`).

**Source-level verdict on that model: the reads at pop-back are NOT stale, and a re-`Update()` cannot repair a collapsed native control by construction.** Chain (tag `8.0.100`, `src/Controls/src/Core/`):

1. `NavigationPage.OnPopAsync` (`NavigationPage/NavigationPage.cs`, `MauiNavigationImpl`) runs, in order:
   - `processStackChanges` — `Owner.RemoveFromInnerChildren(currentPage)` (`InternalChildren.Remove(page)` + `page.Handler = null`, lines ~402–409/~784) **first**, then `Owner.CurrentPage = newCurrentPage`.
   - The `CurrentPage` setter (`OnCurrentPageChanged`, static) calls `newPage.SendAppearing()` while `InternalChildren` is **already** `[Home, Products]`.
   - `firePostNavigatingEvents` fires `FireAppearing(productsPage)` afterwards (no-op if `_hasAppeared` already flipped).
2. `Page.SendAppearing` (`Page/Page.cs` ~658) fires the `Appearing` event → `KandooTopBar.Attach`'s subscription runs `Update(page)` synchronously.
3. Page's `Navigation` is its per-element `NavigationProxy` (`Shell/NavigableElement.cs` — the net8 home of this class); `NavigationProxy.NavigationStack` delegates to `Inner` when bound (base `NavigationProxy.GetNavigationStack`), and `MauiNavigationImpl.GetNavigationStack()` returns `ReadOnlyCastingList<Page, Element>(Owner.InternalChildren)` whose `Count` is a **live pass-through** to the `ObservableCollection` (`ReadOnlyCastingList.cs`). `ReadOnlyCastingList.Count` cannot read a pre-pop value when called after step 1.
4. `OnParentSet()` re-assigns `NavigationProxy.Inner` (nearest `INavigationProxy` ancestor via `Parent`/`RealParent`) only when a page is (re-)parented; popping the sub-page does not re-parent the section page, so its `Inner` (the root `NavigationPage.MauiNavigationImpl`) is intact and bound to the live list.
5. `KandooTopBar.Update()` (`src/Kandoo.App/KandooTopBar.cs`) is the **only writer** of `BackButton.IsVisible` (grep over `src/`). Its expression: `!parts.IsHomePage && (pushed || stackCount > 1)` with `pushed = (NavigationStack?.Count ?? 0) > 1 || ModalStack > 0`, both inside `try/catch → false`. For the Products page: computed `pushed = true`, `stackCount = 2` ⇒ **writes `IsVisible = true`**.
6. **Value-change axiom:** MAUI's property system pushes to the platform only on an actual value change (`SetValue` with same value is a no-op; no native push). At the pop-back `Update`, the MAUI-side `IsVisible` goes `true → true` — a no-op that **cannot re-assert visibility on the native control, ever**. The 500 ms `DispatchDelayed` re-`Update` is therefore *structurally inert*, independent of timing — this is the correct explanation of the CI-inertness of `7d96aa8` and `d2fb808`, and it is deterministic, not a race.

So: the navigation stack read at pop-back is correct, the proxy is not stale, and re-timing cannot help. The premise that "the proxy never binds and so `pushed` reads false forever" does **not** survive contact with the source.

---

## 3. What the evidence then implies (mechanism class, honest certainty)

Census shows `Visibility=Collapsed` on the native `Button` while siblings under the same page are presented. In MAUI→WinUI the only path that collapses a single `Button` with visible siblings is `VisualElement.IsVisible=false` at the MAUI layer (the WinUI journey census rows «حذف کالای …» aside, §7). Since §2 shows the MAUI write at pop-back is a no-op `true→true`, the native platform view visible in UIA at census time is **not in sync with the MAUI property** — i.e. the platform subtree re-presented by the navigation frame after the pop-back does not hold the same `Visibility=True` state that was pushed before the sub-page existed.

Established platform facts (tag `8.0.100`, `src/Core/src/Handlers/NavigationPage/NavigationViewHandler.Windows.cs` + `src/Core/src/Platform/Windows/StackNavigationManager.cs`):

- Windows hosts the `NavigationPage` in a WinUI **`Frame`**; pages are navigated with `Frame.Navigate(typeof(Page))` / `Frame.GoBack()` from a `Frame`-backed `StackNavigationManager`.
- The Frame hosts a **fresh native `Page` per navigation** (the mapped destination type is always `typeof(Page)`), and on `GoBack` a fresh native `ContentPresenter` is created (`page.Content == null → new ContentPresenter()`), into which the MAUI content is re-presented (`presenter.Content = _currentPage.ToPlatform(MauiContext)`). WinUI `Frame` navigation does not guarantee preservation of per-platform-view visual state across native page reconstruction; nothing in the MAUI path re-applies unchanged `IsVisible` (true→true) to the restored subtree (§2.6).

**Certainty labels** — done honestly:

- **PROVEN (source):** step order in `OnPopAsync`; `SendAppearing` gating; live `InternalChildren` count; the only writer of `BackButton.IsVisible`; value-change axiom; CI-inertness of the delayed re-dispatch follows deterministically; no code path writes `false` at/after pop-back in this branch.
- **PROVEN (CI):** census `off=True|en=True|rect=∞,∞,-∞x-∞` at BACK_TO_HOME on three independently verified heads; byte-identical across `d2fb808`, `c59d7ba` (`7d96aa8`), and `e315335`; unaffected by timing (600/1500/500-ms variants all inert) and by docs-only diffs (`e315335`).
- **INFERRED (not directly observable from this lane):** the exact native sub-step inside WinUI's `Frame` restore that loses the pushed `Visibility=True` on this Button instance — e.g. the restored native Button being re-instantiated/re-presented without a MAUI property re-push (the code never re-pushes unchanged values). The lane has no debugger, no app-side diagnostics in CI, no downloaded build.
- **UNKNOWN:** whether the Products back tab was ever visible on this branch (no journey step asserts it); the "حذف" row-button anomaly (§7).

**Root-cause classification (MAUI lifecycle vs wiring vs KandooTopBar):** MAUI navigation/frame re-presentation lifecycle semantics interacting with the MAUI property system's value-change rule — **not** a defect in `KandooTopBar`'s comparison logic (it computes the correct value), **not** a navigation-wiring defect in Kandoo (push/pop/stack all correct), and **not** fixable by `Appearing`-time or delayed re-reads of the navigation stack — those were tried at three delays and are deterministic no-ops.

---

## 4. The red

The defect is the mismatch between the MAUI logical visibility (`true`) and the WinUI control actually shown (`Collapsed`) after the Frame re-presents the section page following a pop. `Update()` then re-computes the same `true` forever (no change ⇒ no native push ⇒ control stays collapsed).

---

## 5. Smallest justified next step (NOT authorized — needs your review)

**Step A (diagnostic, no product behavior, one CI run) — RECOMMENDED FIRST.** Add one log-only breadcrumb in `KandooTopBar.Update()` (and only there): `AppCrashReports.LogNote("TopBar", $"update: pushed={pushed} stack={stackCount} handler={parts.BackButton.Handler?.PlatformView != null} mauiVisibility={parts.BackButton.IsVisible}")` at the end of `Update()` — plus one identical breadcrumb inside the existing `page.Appearing` subscription after the delayed dispatch. No functional change, no rule change, no native write. Purpose: discriminate the two surviving hypotheses with a single CI run and give the next fix a verified target:

- (i) If at pop-back +1..2 s the log reads `mauiVisibility=True` with `stack=2` while UIA still shows collapsed ⇒ **native view loss confirmed** ⇒ fix must re-establish the visual on the restored subtree (see Step B-1).
- (ii) If the log reads `mauiVisibility=False` (or `stack=1`) at the same moment ⇒ the proxy/stack genuinely reads root-only at that instant (contrary to §2's source trace) ⇒ fix targets the binding/read side (see Step B-2).

**Step B (conditional minimal fix, only after Step A's verdict) — NOT to be started without PO authorization:**

- **B-1 (native loss, expected):** in `KandooTopBar.Attach`'s Appearing subscription, after the native subtree has been re-presented, force a *real* transition for the desired-visible case: `parts.BackButton.IsVisible = false;` synchronously, then a delayed `parts.BackButton.IsVisible = true` — the only mechanism that forces MAUI to push to the platform. Alternatively (preferred if native re-creation is confirmed) re-attach/re-parent the tab control, or replace the no-op re-`Update` with a full re-apply of the bar's visual state on Appearing (same scope family as the consumed `7d96aa8`, but with a real transition). Affected files: `src/Kandoo.App/KandooTopBar.cs` only (one method). Risks: one extra MAUI→native push per Appearing; no design/token change; must be verified by an exact-head windows-app CI run before merge; journey tests unchanged.
- **B-2 (read-side, unexpected):** re-bind/force the per-element proxy or read the stack via the `NavigationPage` owner at `Update()` time (e.g. via `page.NavigationProxy` internal, or by walking the real parent to the `INavigationProxy`) — a navigation-adjacent change requiring a separate PO ruling. Affected files: `KandooTopBar.cs` (+possibly a helper). Higher risk; explicitly NOT authorized now.

**Explicitly not authorized / not justified by this investigation:** the sticky-show visibility rule change; any change inside MAUI; navigation stack re-wiring; `[skip ci]`; merge; READY; any journey-test edit; any change beyond `KandooTopBar.cs` without a fresh ruling.

---

## 6. Regression risks

- B-1 risks a transient one-frame collapse/show flicker on every page appear (mitigated by doing the `false` write synchronously in the same dispatcher turn); a one-frame native push per Appearing; negligible cost. It does **not** alter the visibility rule, layout, or design tokens.
- B-1 must be exact-head verified in CI (`Windows app and screenshots`) before it can be trusted; the same lane that has produced the byte-identical red census for three heads would be the oracle.
- B-2 touches navigation state handling across **all** pages; potential regressions in root-governed screens (Home shows no tab); re-tests `BACK_TO_HOME`, `BACK_TO_PRODUCTS`, `EDIT_BACK`, `M-031` source-contract tests (they pin `KandooTopBar.cs` text — e.g. `M031BackNavigationTests.BackControl_IsHiddenOnHomeAndShownOnlyWithAParent` — any text change in the pinned lines breaks the suite; keep pinned lines intact).
- Both: no `[skip ci]`; PR #141 stays OPEN/NOT READY until a green exact head and an explicit READY decision by the PO/PM.

---

## 7. Open anomalies (observed, not adjudicated)

- **Row button «حذف کالای ماشین لباسشویی» is also `off=True|en=True|rect=∞,∞,-∞x-∞`** in the same failure census, while its row-sibling «ویرایش کالای ماشین لباسشویی» is `off=False|rect=10,614,61x38`. Two buttons in the same RTL `HorizontalStackLayout`, one collapsed natively, one visible. No Kandoo code sets `IsVisible=false` on the delete button (grep), and the MAUI value is `true` by construction (default). This anomaly is **not** used to justify or disprove any hypothesis above; it is recorded so the PO can decide whether it indicates an additional defect (e.g. RTL layout-clipping in the actions stack) requiring its own defect record. If Step A is authorized, request that the diagnostic run also print the delete button's MAUI visibility breadcrumb to close this gap.
- Whether the products back tab was ever visible in this branch is UNKNOWN (no assertion exists pre-`BACK_TO_HOME`).

---

## 8. Evidence index (all majid-ghanbari-dost/Kandoo)

| ID | Item |
|---|---|
| E-1 | Failure census `بازگشت به صفحهٔ قبلی\|off=True\|en=True\|id=\|rect=∞,∞,-∞x-∞`, step `BACK_TO_HOME`, check-run `149897055405`, annotation `NAV_JOURNEY_FAILED` (runs 48759324902 / 48759317819) |
| E-2 | Same census on `d2fb808` (runs 48752026193 / 48752016603); revert `bbf6559` |
| E-3 | `7d96aa8` central re-dispatch fix; CI on `c59d7ba` verdict CI-inert; amendment `e315335` |
| E-4 | `scripts/Test-NavigationJourney.ps1` line 418 (`BACK_TO_HOME`), lines 175–195 (census), 397–404 (sub-page back check passes before the failure) |
| E-5 | MAUI `8.0.100` Controls sources read: `NavigationPage/NavigationPage.cs` (`MauiNavigationImpl`, `RemoveFromInnerChildren`, `OnCurrentPageChanged`, `FireAppearing`), `NavigationPage/NavigationPage.Legacy.cs` (`PushPage`/`RemovePage`/`NavigationImpl`), `Element/Element.cs` (`SetParent`/`OnChildAdded`/`OnChildRemoved`/`OnParentSet`), `Element/ElementCollection.cs`, `ObservableWrapper.cs`, `Page/Page.cs` (`SendAppearing`/`SendDisappearing`/`InternalChildren`/`InternalChildrenOnCollectionChanged`), `ReadOnlyCastingList.cs`, `NavigationProxy.cs` (`Microsoft.Maui.Controls.Internals`), `Shell/NavigableElement.cs` (net8 location of `NavigableElement`), `NavigationPage/NavigationPage.Mapper.cs` (no logic) |
| E-6 | MAUI Windows path read: `Core/src/Handlers/NavigationPage/NavigationViewHandler.Windows.cs` (WinUI `Frame`), `Core/src/Platform/Windows/StackNavigationManager.cs` (`Frame.Navigate(typeof(Page))`, `Frame.GoBack()`, fresh native `Page` + `ContentPresenter` per navigation, `presenter.Content = _currentPage.ToPlatform(MauiContext)`), `Core/src/Platform/ViewExtensions.cs` + `Core/src/Platform/ElementExtensions.cs` (handler reuse in `ToHandler`/`ToPlatform`) |
| E-7 | `src/Kandoo.App/KandooTopBar.cs` (`Attach`, `Update`, `RefreshAll`, `NavigateBackAsync`) — sole writer of `BackButton.IsVisible`; `StoreSidebarHelper.cs` (`AttachSidebar` → `KandooTopBar.Attach(hostPage, isSectionPage: true, …)`); `ProductsPage.xaml(.cs)` (content re-rendered on appear; `ProductItems.Children.Clear()`) |
| E-8 | `tests/Kandoo.App.Tests/M031BackNavigationTests.cs` (source-contract pins on `KandooTopBar.cs` text — pinned lines must survive any authorized fix) |
| E-10 | `e315335` CI (2026-12-11 10:24Z, event `pull_request`): Kandoo App ✅ (`48763314197`), CI ❌ `Windows app and screenshots (windows-latest)` ONLY (`48763314130`, job `149910407160`); annotations carry the identical census `بازگشت به صفحهٔ قبلی\|off=True\|en=True\|id=\|rect=∞,∞,-∞x-∞` at `BACK_TO_HOME` — third independent head family with the byte-identical failure; all other CI jobs green |
| E-9 | Local scans: `grep -rn "Update(page\|BackButton.IsVisible\|RefreshAll()" src` (only `KandooTopBar.cs`, `RoleSelectionPage.xaml.cs` (unrelated), `Platforms/Android/AndroidStorePhoneChrome.cs`); `git ls-remote` PR #141 head = `e315335`; local checkout at base `712ce07` (lane snapshot discipline noted) |

**Bottom line for the PO:** the sticky-show rule change is not supported by this investigation and remains unauthorized. The authorized timing fix was CI-inert because a same-value `Update` cannot push to the native control — this is deterministic, now proven by source. The next step must either (A) gather one discriminating signal in CI (log-only breadcrumb — recommended) or (B-1) force a real false→true re-assert on Appearing with exact-head CI validation. No broader navigation change is justified; nothing merges; READY stays unissued; #141 stays OPEN / NOT READY.
