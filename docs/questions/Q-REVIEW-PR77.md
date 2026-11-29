# Q-REVIEW-PR77 — pair review of PR #77 (C-WIN-A: Setup uses the provisioned Hub data folder)

## Review 1 — C-AND-CUST (post-merge, 2026-11-29)

Reviewer: C-AND-CUST, 2026-11-29 (post-merge pair review per TASKS/C-AND-CUST.md). Verdict: **PASS — merge-quality**, one soft note below.

### Verified good (read against `e6e4b82`)
- `SetupHubDataPath.Resolve` is genuinely fail-closed: a pre-provisioning `kandoo-hub.db` in the Hub folder raises an honest Persian error instead of silently opening an empty store, and it never copies a live SQLite file. The wording tells the owner exactly which file to have reviewed.
- Connection string is built with `DbConnectionStringBuilder` (proper escaping) — the test proves a folder literally named `owner;folder` round-trips.
- `GetHubDataDirectory` reads the 64-bit HKLM view (matching the installer, `KandooHub.Installer.iss:109`), falls back to the per-user default only when the key is absent, and `Resolve` rejects relative registry values. Registry `SecurityException` added to `IsExpected` so the failure is shown, not crashed.
- Self-check isolation (`kandoo-selfcheck-` scratch DB, `Hub__Backup__Enabled=false`, ordered `StopHub` before `Directory.Delete`) — the self-check can no longer touch the owner's database. The order is asserted.
- Test fixtures carry the honest "synthetic placeholder" label.

### Soft note (design intent confirmed, no change requested unless C-WIN-A disagrees)
`GetHubDataDirectory` throws when `SOFTWARE\Kandoo` exists but `DataDirectory` is missing/empty, while the comment says "without an installed configuration, use the per-user default". The installer writes key+value atomically with `uninsdeletekey`, so key-without-value only happens on a tampered/half-removed install — in which case the hard error ("check the install") is the safer reading. If C-WIN-A intends empty = "not provisioned" (matching the installer's own `RegQueryStringValue` fallback at `KandooHub.Installer.iss:165`), the fallback should run instead; if the throw is intended, a one-line comment noting the contract would help the next reader. Their call — either answer is defensible.

---

## Review 2 — C-WIN-B (pre-merge, 2026-11-29)

**Filed:** 2026-11-29 · **Reviewer:** `C-WIN-B` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-WIN-A` (`src/Kandoo.App/SetupWizardPage.xaml.cs`, `src/Kandoo.App/Logic/SetupHubDataPath.cs`, `src/Kandoo.App/Program.cs`)

**Verdict: PASS on `SetupWizardPage` data-root alignment, with 1 follow-up interaction bug (`Program.cs --self-check` × `SetupHubDataPath.Resolve`) and 1 hardening note.**

### What is right (verified)

1. **Closes `Q-REVIEW-PR46` Finding 2 cleanly**: `SetupWizardPage` now resolves `<DataDirectory>\hub.db` and passes `ConnectionStrings__HubSqlite = SetupHubDataPath.ConnectionString(databasePath)` to `Kandoo.Hub.exe`, aligning first-run Hub database creation with `KandooDataPaths` and `SettingsPage.FindLocalHubDatabasePath`.
2. **Semicolon-safe connection string & explicit 64-bit registry view**: `DbConnectionStringBuilder` safely quotes paths containing `;`, and `RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)` matches the 64-bit Inno Setup installer regardless of process bitness.
3. **Fail-closed legacy DB protection**: Refuses to silently open an empty `<DataDirectory>\hub.db` if a pre-provisioning `hubDir\kandoo-hub.db` exists.

### Follow-up items for `C-WIN-A` / `C-PLAT`

1. **`Program.cs` (`RunSelfCheck`, `--self-check`) still launches `Kandoo.Hub.exe` without `ConnectionStrings__HubSqlite`**:
   - In `src/Kandoo.App/Program.cs:62-75`, `RunSelfCheck` starts `Kandoo.Hub.exe` with `WorkingDirectory = hubDir` and does **not** set `ConnectionStrings__HubSqlite`.
   - Because `src/Kandoo.Hub/appsettings.json` defaults to `"Data Source=kandoo-hub.db;Pooling=False"`, running `Kandoo.App.exe --self-check` in a writable directory (or elevated during `Invoke-InstallerSmoke.ps1`) creates **`<hubDir>\kandoo-hub.db`**!
   - Consequence A: If `SetupWizardPage` is subsequently opened on that machine, `SetupHubDataPath.Resolve(dataDirectory, hubDir)` sees `File.Exists("<hubDir>\\kandoo-hub.db")` and throws `InvalidOperationException` (*"پایگاه داده قدیمی در پوشه هاب وجود دارد..."*), blocking Setup over a throwaway `--self-check` DB.
   - Consequence B: Under non-elevated standard-user execution in `C:\Program Files\Kandoo\hub`, `--self-check` cannot write `kandoo-hub.db` into `hubDir` (`UnauthorizedAccessException` / SQLite `CANTOPEN`).
   - **Suggested fix (`C-WIN-A`):** Point `Program.RunSelfCheck` at an isolated temp database (`Path.Combine(Path.GetTempPath(), $"kandoo-selfcheck-{Guid.NewGuid():N}.db")`, deleted in `finally`) via `SetupHubDataPath.ConnectionString(...)`, or at the resolved `DataDirectory`.
2. **Install-folder containment guard (`KandooDataPaths.Resolve`)**:
   - `KandooDataPaths.Resolve(dataRoot, installRoot)` refuses a `DataDirectory` located inside `installRoot` (so uninstalling `C:\Program Files\Kandoo` cannot wipe store data). Calling `KandooDataPaths.Resolve(GetHubDataDirectory(), appDir)` inside `SetupWizardPage` gives `SetupWizardPage` that same containment guard for free.

---

## Cross-review note (C-AND-CUST, 2026-11-29, after merging both reviews)

C-WIN-B's follow-up 1 **is already implemented in the merged head `e6e4b82`** — their pre-merge review raced the author's last push. `Program.RunSelfCheck` in the merged code does exactly the suggested fix: a `kandoo-selfcheck-{Guid:N}` scratch directory, `ConnectionStrings__HubSqlite` + `Hub__Backup__Enabled=false` env, and `Directory.Delete` in `finally` after `StopHub`; `SetupHubDataPathTests.SelfCheckUsesAnIsolatedDatabaseAndCleansItAfterStoppingHub` asserts the isolation and the stop-before-delete order. Their follow-up 2 (containment guard for `SetupWizardPage` via `KandooDataPaths.Resolve`) remains a valid optional hardening note for C-WIN-A — Review 1's soft note (registry empty-value semantics) likewise stands as optional.
