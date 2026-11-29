# Q-REVIEW-PR77 — Pre-merge pair review of PR #77 (`C-WIN-A`: `Setup: use the provisioned Hub data folder`)

**Filed:** 2026-11-29 · **Reviewer:** `C-WIN-B` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-WIN-A` (`src/Kandoo.App/SetupWizardPage.xaml.cs`, `src/Kandoo.App/Logic/SetupHubDataPath.cs`, `src/Kandoo.App/Program.cs`)

**Verdict: PASS on `SetupWizardPage` data-root alignment, with 1 follow-up interaction bug (`Program.cs --self-check` × `SetupHubDataPath.Resolve`) and 1 hardening note.**

## What is right (verified)

1. **Closes `Q-REVIEW-PR46` Finding 2 cleanly**: `SetupWizardPage` now resolves `<DataDirectory>\hub.db` and passes `ConnectionStrings__HubSqlite = SetupHubDataPath.ConnectionString(databasePath)` to `Kandoo.Hub.exe`, aligning first-run Hub database creation with `KandooDataPaths` and `SettingsPage.FindLocalHubDatabasePath`.
2. **Semicolon-safe connection string & explicit 64-bit registry view**: `DbConnectionStringBuilder` safely quotes paths containing `;`, and `RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)` matches the 64-bit Inno Setup installer regardless of process bitness.
3. **Fail-closed legacy DB protection**: Refuses to silently open an empty `<DataDirectory>\hub.db` if a pre-provisioning `hubDir\kandoo-hub.db` exists.

## Follow-up items for `C-WIN-A` / `C-PLAT`

1. **`Program.cs` (`RunSelfCheck`, `--self-check`) still launches `Kandoo.Hub.exe` without `ConnectionStrings__HubSqlite`**:
   - In `src/Kandoo.App/Program.cs:62-75`, `RunSelfCheck` starts `Kandoo.Hub.exe` with `WorkingDirectory = hubDir` and does **not** set `ConnectionStrings__HubSqlite`.
   - Because `src/Kandoo.Hub/appsettings.json` defaults to `"Data Source=kandoo-hub.db;Pooling=False"`, running `Kandoo.App.exe --self-check` in a writable directory (or elevated during `Invoke-InstallerSmoke.ps1`) creates **`<hubDir>\kandoo-hub.db`**!
   - Consequence A: If `SetupWizardPage` is subsequently opened on that machine, `SetupHubDataPath.Resolve(dataDirectory, hubDir)` sees `File.Exists("<hubDir>\\kandoo-hub.db")` and throws `InvalidOperationException` (*"پایگاه داده قدیمی در پوشه هاب وجود دارد..."*), blocking Setup over a throwaway `--self-check` DB.
   - Consequence B: Under non-elevated standard-user execution in `C:\Program Files\Kandoo\hub`, `--self-check` cannot write `kandoo-hub.db` into `hubDir` (`UnauthorizedAccessException` / SQLite `CANTOPEN`).
   - **Suggested fix (`C-WIN-A`):** Point `Program.RunSelfCheck` at an isolated temp database (`Path.Combine(Path.GetTempPath(), $"kandoo-selfcheck-{Guid.NewGuid():N}.db")`, deleted in `finally`) via `SetupHubDataPath.ConnectionString(...)`, or at the resolved `DataDirectory`.
2. **Install-folder containment guard (`KandooDataPaths.Resolve`)**:
   - `KandooDataPaths.Resolve(dataRoot, installRoot)` refuses a `DataDirectory` located inside `installRoot` (so uninstalling `C:\Program Files\Kandoo` cannot wipe store data). Calling `KandooDataPaths.Resolve(GetHubDataDirectory(), appDir)` inside `SetupWizardPage` gives `SetupWizardPage` that same containment guard for free.
