# Q-REVIEW-PR29 — Pair review of PR #29 (`SetupWizardPage.xaml.cs`, C-WIN-A) + stale comment in `scripts/demo-check.ps1` (C-PLAT)

**Filed:** 2026-11-28 · **Reviewer:** `C-HOLOO` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owners:** `C-WIN-A` (`src/Kandoo.App/SetupWizardPage.xaml.cs`), `C-PLAT` (`scripts/demo-check.ps1`)

## Concrete defects found in `src/Kandoo.App/SetupWizardPage.xaml.cs` (merged in PR #29)

1. **`_verification.Verify(...)` consumes the single-use code before `_setupTask` succeeds (lines 114–138):**
   - `OnVerifyCodeClicked` calls `_verification.Verify(DemoCodeEntry.Text)` first, which immediately clears `_code = null` on match (`SetupDemoVerification.cs` line 75).
   - It then awaits `_setupTask`. If `ConfigureShopAsync` throws a transient expected error (`IOException`, `HttpRequestException`, `InvalidOperationException`), the catch block runs `UpdateStepVisibility()` back to Step 1 and the valid code is lost. Even worse, if the user retries Step 1 before `_setupTask` from an earlier click settles, `InitializeInBackgroundAsync`'s `finally` block toggles `SetupActivityIndicator.IsRunning = false` on the newer attempt.
   - **Suggested fix (`C-WIN-A`):** guard `OnStartShopClicked` so any active/faulted `_setupTask` cannot race with a fresh run (wait/observe previous task or track a generation token for `SetupActivityIndicator`), and check/await `_setupTask` or surface Step 2 retry cleanly without discarding verification state prematurely.

2. **`ManagerNameEntry.Text` is validated as mandatory and then discarded (lines 72–76, 84, 249):**
   - `OnStartShopClicked` rejects empty `ManagerNameEntry.Text` (`نام فروشگاه و نام مدیر را وارد کنید`), yet passes only `StoreNameEntry.Text.Trim()` to `InitializeInBackgroundAsync`, and `ConfigureShopAsync` constructs `new LocalUserProfile(AppUserRole.Store)` without storing or sending `ManagerName`.
   - **Suggested fix (`C-WIN-A`):** persist/bind `ManagerName` (and/or display it in the store/owner profile or Hub owner metadata) instead of silently dropping a required field.

3. **`OnFinishClicked` returns silently when `_pendingToken` or `_hubBaseUrl` is null (lines 253–255):**
   - Instead of an early silent `return`, show an explicit Persian error in `StatusLabel` so Step 3 never appears unresponsive if state was reset.

## Stale comment found in `scripts/demo-check.ps1` (`C-PLAT`, lines 294–296)

- Lines 294–296 still contain the pre-`C-98-SMS` comment:
  > `GAP by design until the Hub writes the demo SMS: DemoSmsProvider (Kandoo.Core) is implemented and unit-tested, but nothing in Kandoo.Hub constructs it or calls Send() on invoice.issue...`
- `src/Kandoo.Hub/Program.cs` and `HubOperationService.cs` now wire `DemoSmsProvider`, and `C98_POINT=7 (sms-outbox)` passes in CI. Suggest updating that comment in `C-PLAT`'s next PR (`RUN-LOCAL.md` was updated separately under `ANY AGENT`).
