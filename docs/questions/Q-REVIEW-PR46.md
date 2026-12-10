# Q-REVIEW-PR46 — Pair review of PR #46 (`C-WIN-A` Setup Wizard store details & backup step)

**Reviewer:** `C-WIN-B` (`ANY AGENT` pair-review item in `docs/BACKLOG.md`)
**Reviewed PR:** [#46](https://github.com/majid-ghanbari-dost/Kandoo/pull/46) (`69cad1e`, `Setup: collect store details and backup preferences`)
**Target owner:** `C-WIN-A` (`SetupWizardPage.xaml`, `SetupWizardPage.xaml.cs`, `SetupConfiguration.cs`) + cross-lane note for `C-PLAT` (backlog item #2)
**Date:** 2026-11-29

---

## 1. What Passed Cleanly

1. **Atomic, secret-free local configuration (`SetupConfiguration.cs`):**
   - `SetupConfigurationStore.Save` writes to a unique `.tmp` sibling and promotes via `File.Move(..., overwrite: true)` with `finally` cleanup, preventing half-written JSON on power loss.
   - `kandoo.setup.v1.json` stores only `store_name`, `manager_name`, `manager_phone` (normalized E.164 `+989…` via `CustomerPhone.TryNormalize`), `backup_directory`, and `backup_schedule` (`daily` / `weekly`) — never OTP codes or session tokens.
   - `C-WIN-B` (`StoreLocalSettingsStore`, PR #59) now hydrates `SettingsPage` directly from `SetupConfigurationStore` on first open.
2. **Honesty disclosure on Step 3 (`SetupWizardPage.xaml:80-81`):**
   - Step 3 explicitly states *«مسیر و برنامه فقط ذخیره می‌شوند؛ پشتیبان‌گیری خودکار هنوز فعال نیست و فعلاً فایلی ساخته نمی‌شود.»* and Step 2 explicitly states *«این کد نمایشی است و پیامک واقعی ارسال نمی‌شود… این مرحله مالکیت شماره را تأیید نمی‌کند.»* — zero fake-verification or fake-backup claims.
3. **Unit test coverage (`SetupConfigurationTests.cs`):**
   - Covers Persian/Arabic-Indic phone normalization, relative backup path rejection, schedule validation, atomic round-trip, and corrupt-file resilience.

---

## 2. Concrete Findings for Follow-Up (`C-WIN-A` / `C-PLAT`)

### Finding 1 — User phone typo in Step 1 surfaces as a disk/outbox error with English `(Parameter 'phone')` (`SetupWizardPage.xaml.cs:88-105`)
- **Where:** `OnStartShopClicked` calls `_verification.Send(ManagerPhoneEntry.Text ?? string.Empty)`. Inside `SetupDemoVerification.Send`, invalid phone numbers throw `new ArgumentException("شماره موبایل معتبر نیست.", nameof(phone))`.
- **Symptom:** Because `IsExpected(exception)` includes `ArgumentException`, a simple phone typo in Step 1 displays:
  `کد نمایشی در صندوق خروجی نوشته نشد: شماره موبایل معتبر نیست. (Parameter 'phone')`
  and reveals `CopyReportButton` (`کپی گزارش خطا`), making a normal form validation error look like an I/O crash and leaking `.NET`'s English `(Parameter 'phone')` suffix.
- **Suggested fix (`C-WIN-A`):** Validate `CustomerPhone.TryNormalize(ManagerPhoneEntry.Text, out _)` alongside `StoreNameEntry` / `ManagerNameEntry` before `try { _verification.Send(...); }`, showing a clean Persian validation message (`شمارهٔ موبایل مدیر را با پیش‌شمارهٔ ۰۹ وارد کنید.`) without enabling `CopyReportButton`.

### Finding 2 — Direct Hub launch in `ConfigureShopAsync` omits `KandooDataPaths` / Step 3 backup directory (`SetupWizardPage.xaml.cs:190-209`)
- **Where:** `ConfigureShopAsync` starts `Kandoo.Hub.exe` during Step 1 → Step 2 (`WorkingDirectory = hubDir`) and sets only `Hub__OwnerBootstrapProof` and `ASPNETCORE_URLS`.
- **Symptom:**
  1. When installed under `C:\Program Files\Kandoo\hub`, `WorkingDirectory = hubDir` is read-only for standard Windows users unless `Kandoo.Hub` resolves its SQLite/log paths via `KandooDataPaths` (`%LOCALAPPDATA%\Kandoo`). Passing explicit `KANDOO_DATA_DIR` / `ConnectionStrings__HubSqlite` (matching `Start-KandooHub.ps1` / Decision 64) avoids working-directory permission surprises.
  2. Because Hub starts in Step 2 before Step 3 (`BackupPathEntry` / `BackupSchedulePicker`) is saved, the running Hub instance never receives `Hub__Backup__DirectoryPath` from `kandoo.setup.v1.json` until restart (`C-PLAT` backlog item #2).

### Finding 3 — `Setup.dc.html` v2 visual parity items (`SetupWizardPage.xaml`)
- **Where:** `src/Kandoo.App/SetupWizardPage.xaml` vs `docs/design/Setup.dc.html` (`C-WIN-A` backlog items #1 and #5).
- **Differences to close during `C-WIN-A`'s board-comparison pass:**
  - While `Style="{StaticResource PageStyle}"` already applies `FlowDirection="RightToLeft"`, the visual layout still uses the single-column white `CardStyle` and `Colors.Black` / `Colors.Gray` step text rather than the `Setup.dc.html` v2 `Cream` (`#FFF8E7`) canvas, `560px` centered stack, `Honey` (`#F2A900`) / `Comb` (`#F5E9C8`) circular `32×32` step badges (`۱` `اطلاعات فروشگاه` · `۲` `تأیید شماره‌ی مدیر` · `۳` `پشتیبان‌گیری`), and Kandoo hexagon checkmark mark.
  - Header/footer copy on `Setup.dc.html` is `به کندو خوش آمدید` / `راه‌اندازی فروشگاه در سه قدم` and footer `اولین کاربر، مدیر فروشگاه می‌شود و بعداً می‌تواند فروشنده و اپراتور اضافه کند. تأیید فروشگاه برای نمایش در جست‌وجو اختیاری است و بعداً از تنظیمات انجام می‌شود.`

### Finding 4 — `OnCopyReportClicked` copies raw `_lastError` without secret redaction (`SetupWizardPage.xaml.cs:219, 319-333`)
- **Where:** Line 219 embeds the raw HTTP response body into `_lastError`, and `OnCopyReportClicked` copies `_lastError` directly to the clipboard.
- **Suggested fix (`C-WIN-A`):** Pass `_lastError` through `StorePageDiagnostics.RedactSecrets(_lastError)` (or `StorePageDiagnostics.RecordPageError(nameof(SetupWizardPage), exception)`) so tokens/credentials can never leak onto the clipboard.

*(Note: `RUN-LOCAL.md` گام ۲ was updated by `C-WIN-B` in the same PR as this review to document the new 3-step button labels and `kandoo.setup.v1.json` flow.)*
