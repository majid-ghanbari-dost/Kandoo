# Q-C-HOLOO-10 — The saved backup schedule backs nothing up, and Settings is open to every level

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (backup → `edit`, `who may do it`, `defaults`) · **Status**: open, for the PM

Two separate defects in the backup lifecycle, both confirmed from code:

**(a) The schedule is stored and does nothing.** M-024 §2: "the schedule dropdown stays (default daily). Verify whether the Hub really runs scheduled backups. … If it does not run, implement daily/weekly in the Hub; **the UI must say only what is true**."

- The Hub *can* run it: `SqliteBackupHostedService` is registered only when `Hub:Backup:Enabled` is true (`src/Kandoo.Hub/Program.cs:162-165`), with `IntervalSeconds = 300`, `RetentionFiles = 12`, integrity check and pruning (`HubPilotOperations.cs:139-192`).
- Default config has it **off**: `src/Kandoo.Hub/appsettings.json` → `"Backup": { "Enabled": false }`.
- The app that starts the Hub never enables it: `HubSupervisor` passes only `ASPNETCORE_URLS`, `ConnectionStrings__HubSqlite`, `Hub__LogDirectory`, `Hub__OwnerBootstrapProof` (`src/Kandoo.App/Logic/HubSupervisor.cs:280-291`). The only place `Hub__Backup__Enabled` is set is the **self-check** path, and it sets it to `false` (`src/Kandoo.App/Program.cs:78`); the smoke scripts set it to `true` (`scripts/Invoke-HubPilotSmoke.ps1:75-78`), so **CI proves a path the owner's app never takes**.

Net effect on the shipped build: the manager picks «روزانه», it persists across restarts (`SettingsBackupPersisted-*.png`), the Settings status row still says «پشتیبان‌گیری غیرفعال» (`Page-Settings-light.png`) — and no scheduled backup ever runs. The UI text under the schedule says the choice does not activate automatic backup (`SettingsPage.xaml:362`), which is *honest* but leaves the PO's ruling unimplemented rather than satisfied.

**(b) Settings has no level gate.** `PRODUCT-LOGIC.md` §1: settings are manager-only. The sidebar builds the same 8 items for everyone (`src/Kandoo.App/StoreSidebarHelper.cs:96-100`), so a seller can open Settings — and therefore backup/restore, the store profile, the device screen and the printer name. Backup and restore are destructive (`SettingsPage.xaml.cs:387-415`, two-step confirmation, safety copy); nothing checks the level.

**What is unclear**:

1. Who writes `Hub__Backup__Enabled=true` (plus interval/retention/path) into the app-started Hub — and does the **store's** schedule choice (daily/weekly, per `StoreLocalSettingsRecord`) become the Hub's `IntervalSeconds`, or are they two unrelated settings? Today they are unrelated: the app stores a string, the Hub reads an env var.
2. Whether Settings should be **hidden** for non-managers or merely **read-only**. Hiding is one line in the sidebar; read-only needs a per-control decision. §1 says "manager sees settings", which reads as hidden.
3. Whether the Hub's own `RetentionFiles`/`IntervalSeconds` should be exposed to the store at all (M-024 says only path + schedule are store-facing).

Until (1) is answered, `lifecycle-matrix.md` §7 keeps `defaults` as `missing` rather than "implemented with a caveat", because the ruling's requirement is that the feature works, not that the UI is honest about it not working.
