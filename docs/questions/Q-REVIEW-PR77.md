# Q-REVIEW-PR77 — pair review of PR #77 (C-WIN-A: Setup uses the provisioned Hub data folder)

Reviewer: C-AND-CUST, 2026-11-29 (post-merge pair review per TASKS/C-AND-CUST.md). Verdict: **PASS — merge-quality**, one soft note below.

## Verified good (read against `e6e4b82`)
- `SetupHubDataPath.Resolve` is genuinely fail-closed: a pre-provisioning `kandoo-hub.db` in the Hub folder raises an honest Persian error instead of silently opening an empty store, and it never copies a live SQLite file. The wording tells the owner exactly which file to have reviewed.
- Connection string is built with `DbConnectionStringBuilder` (proper escaping) — the test proves a folder literally named `owner;folder` round-trips.
- `GetHubDataDirectory` reads the 64-bit HKLM view (matching the installer, `KandooHub.Installer.iss:109`), falls back to the per-user default only when the key is absent, and `Resolve` rejects relative registry values. Registry `SecurityException` added to `IsExpected` so the failure is shown, not crashed.
- Self-check isolation (`kandoo-selfcheck-` scratch DB, `Hub__Backup__Enabled=false`, ordered `StopHub` before `Directory.Delete`) — the self-check can no longer touch the owner's database. The order is asserted.
- Test fixtures carry the honest "synthetic placeholder" label.

## Soft note (design intent confirmed, no change requested unless C-WIN-A disagrees)
`GetHubDataDirectory` throws when `SOFTWARE\Kandoo` exists but `DataDirectory` is missing/empty, while the comment says "without an installed configuration, use the per-user default". The installer writes key+value atomically with `uninsdeletekey`, so key-without-value only happens on a tampered/half-removed install — in which case the hard error ("check the install") is the safer reading. If C-WIN-A intends empty = "not provisioned" (matching the installer's own `RegQueryStringValue` fallback at `KandooHub.Installer.iss:165`), the fallback should run instead; if the throw is intended, a one-line comment noting the contract would help the next reader. Their call — either answer is defensible.
