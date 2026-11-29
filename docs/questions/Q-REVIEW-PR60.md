# Q-REVIEW-PR60 — Pair review of PR #60 (`C-PLAT` Hub log folder + zero-tracking version check)

**Reviewer:** `C-WIN-B` (`ANY AGENT` pair-review item in `docs/BACKLOG.md`)
**Reviewed PR:** [#60](https://github.com/majid-ghanbari-dost/Kandoo/pull/60) (`1e72c46`, `feat(logs): make the log folder real (C-PLAT item 5) + Decision 71 verified`)
**Target owner:** `C-PLAT` (`src/Kandoo.Core/AppUpdateChecker.cs`, `src/Kandoo.App/AppCrashReports.cs`, `.github/workflows/{ci,kandoo-app}.yml`)
**Date:** 2026-11-29

---

## 1. What Passed Cleanly

1. **Hub default log folder & `OperationLogWriter` (`src/Kandoo.Core/OperationLogWriter.cs`, `src/Kandoo.Hub/Program.cs`, `HubPilotOperations.cs`):**
   - Wires `Kandoo.Hub` to `<KandooDataPaths.DataRoot>\logs` by default (matching `FIRST-RUN.txt` and `C-WIN-B` `StorePageDiagnostics`), preserves the `hub-YYYYMMDD.log` filename required by C-22/pilot smokes, enforces 14-day retention, collapses multiline payloads via `OneLine(...)` to prevent log-line forging, and never throws on I/O failures.
2. **Zero-tracking manual version check (`src/Kandoo.Core/AppUpdateChecker.cs`, `SettingsPage.xaml(.cs)`):**
   - Runs strictly on button click (`بررسی نسخه جدید`), sends zero store/device/token telemetry, handles GitHub API `403` rate-limiting gracefully, and never claims `"این نسخه به‌روز است."` when version comparison returns `null`.
3. **Corrupted string repair & branch-rehearsal assertion (`CrashReportPage.xaml`, `ci.yml`, `kandoo-app.yml`):**
   - Repairs `'خودکار ارسال نمی-Germain?'` → `'خودکار ارسال نمی‌شود.'` in `CrashReportPage.xaml` and pins `PUBLISH_REHEARSAL_OK` in CI rehearsal steps.

---

## 2. Concrete Findings for Follow-Up (`C-PLAT`)

### Finding 1 — `AppUpdateChecker.ExtractVersionFromTag("main-latest")` returns `null` against the real `main-latest` release (`src/Kandoo.Core/AppUpdateChecker.cs:155-208`)
- **Where:** `FindLatestRelease` calls `ExtractVersionFromTag(tag)` on the GitHub release's `tag_name`.
- **Symptom:** Both `ci.yml` and `kandoo-app.yml` invoke `scripts/Publish-MainArtifact.ps1 -Tag "main-latest"` (exact bare tag `"main-latest"`, with no `-1.0.x` suffix), and `src/Kandoo.App/Kandoo.App.csproj` sets static `<ApplicationDisplayVersion>1.0</ApplicationDisplayVersion>`.
  - `ExtractVersionFromTag("main-latest")` strips `"main-latest"` and returns `null`.
  - `CompareVersions(null, "1.0")` returns `null`.
  - Consequently, clicking `بررسی نسخه جدید` in `SettingsPage` against `majid-ghanbari-dost/Kandoo`'s live releases always lands in the `comparison is null` branch (*«نسخه فعلی قابل مقایسه نیست؛ از دکمهٔ دانلود استفاده کنید.»*).
- **Suggested fix (`C-PLAT`):**
  1. Stamp `-p:ApplicationDisplayVersion=1.0.${{ github.run_number }}` in `kandoo-app.yml` / `ci.yml` and include `version=1.0.<run_number>` in the `-Notes` line passed to `Publish-MainArtifact.ps1`.
  2. When `ExtractVersionFromTag(tag)` returns `null`, have `FindLatestRelease` fall back to extracting `version=(\d+(?:\.\d+)+)` from `release.name` or `release.body`.

### Finding 2 — Unhandled crash handler (`AppCrashReports.Record`) can now also append to `OperationLogWriter` without conflict (`src/Kandoo.App/AppCrashReports.cs:36-55`)
- **Where:** Commit `44653cc` thoughtfully reverted `AppCrashReports.cs` during merge with `main` to avoid colliding with PR #59.
- **Note:** Because PR #59 isolated UI page diagnostics in `StorePageDiagnostics.cs` and left `AppCrashReports.cs` untouched on `main`, `AppCrashReports.Record` currently writes unhandled `AppDomain` / `TaskScheduler` crashes only to `FileSystem.AppDataDirectory\last-crash.txt`. Adding `OperationLogWriter` (`kandoo-YYYY-MM-DD.log` under `<KandooDataPaths.DataRoot>\logs`) inside `AppCrashReports.Record` is now completely conflict-free.

*(Note: On the `C-WIN-B`-owned side, this PR also extends `StorePageDiagnostics.RedactSecrets` with ASCII + Persian/Arabic-Indic Iranian mobile number redaction to match `OperationLogWriter.Redact` privacy guarantees, and routes `SettingsPage.OnCheckVersionClicked` exceptions through `StorePageDiagnostics.RecordPageError`.)*
