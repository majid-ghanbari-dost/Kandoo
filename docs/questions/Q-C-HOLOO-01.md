# Q-C-HOLOO-01 — install-test of `main-latest` cannot be executed in the C-HOLOO sandbox (recorded, not skipped)

**From**: C-HOLOO
**Date**: 2026-12-06
**Task it belongs to**: M-023 ruling 3 — "C-HOLOO reviews #118/#121 for regressions and tests `main-latest`"; dispatch item 2 ("install-test the current main-latest exe and APK; report any defect").
**Status**: BLOCKED on environment — recorded once, per OPERATING-RULES (§ "if blocked, record one concise question and move on"). The review half of the task is delivered as PR comments.

## What is blocked, precisely

| requirement | what I could do | what failed (verbatim) |
|---|---|---|
| download `Kandoo-Setup-x64.exe` / `kandoo-app-android-release.apk` | read the release metadata: both assets exist on tag `main-latest`, exe 92,095,866 B uploaded 2026-12-05T19:32:22Z, apk 42,294,479 B 2026-12-05T19:26:28Z, built from `58611bc` | `curl` → `curl: (35) OpenSSL SSL_connect: SSL_ERROR_SYSCALL in connection to release-assets.githubusercontent.com:443`; `gh api -H "Accept: application/octet-stream" .../releases/assets/<id>` → same host refused. My sandbox allowlists `github.com`, `codeload.github.com`, `api.github.com`, `registry.npmjs.org`, `pypi.org`, `files.pythonhosted.org` only — release/artifact blobs are served from `*.blob.core.windows.net` and `release-assets.githubusercontent.com`, which are not reachable. |
| run the installer | nothing | no Windows host, no Wine: `which wine dotnet adb` returns nothing. `dotnet` absent, so I cannot even replay the test suites locally. |
| run the APK | nothing | no `adb`, no device, no emulator. |

CI artifacts are blocked by the same egress rule (`actions/artifacts/<id>/zip` also 302s to `productionresultssa*.blob.core.windows.net`), which is also why §6 of both review comments says the PNG evidence was not eyeballed.

## One answer needed (choose one)

1. **Pre-approved:** treat C-HOLOO as review-only for M-023 ruling 3, and let the install-test half stay with the lanes that have a Windows/Android host (C-PLAT owns `scripts/demo-check.ps1` + the end-to-end demo in the same ruling). My reviews then stand alone and no re-dispatch is needed.
2. **Give C-HOLOO a host:** allowlist `release-assets.githubusercontent.com` + `productionresultssa*.blob.core.windows.net` AND provide a Windows runner with `wine`-or-real-Windows + `adb`, then re-dispatch item 2 to me — I would report per-defect findings the same way (one comment on the PR, exact bytes/sha256, light+dark).

If no answer arrives, per playbook §5 I default to **(1)** and keep reporting review evidence only, so nothing on the critical path waits on this.

## What I did instead (so the slot is not empty)

Source-level install-path audit against the DEF register — findings that a host-less install test could still establish, all verified from `main`:

1. **M-025 (Hub unreachable, owner's build) is reproducible from source, not just from his screenshot.** The installed app never starts the Hub on its own: `src/Kandoo.App/Program.cs` starts it only in `--self-check` mode, `SetupWizardPage` only during first-run setup, and `App.xaml.cs`/`OnLaunched` start nothing. The port is per-launch random (`GetFreePort()` in three places: `SetupWizardPage.xaml.cs:595`, `Program.cs:222`, `Kandoo.App.Launcher/MainForm.cs:395`) and only the *chosen URL* is persisted (`%LOCALAPPDATA%\kandoo.hub-url.v1.txt`). After a restart, the app reads the saved port and nothing is listening there — exactly "actively refused … localhost:49545". Also `.github/workflows/ci.yml` / packaging ship `Start-KandooHub.ps1` (which does set `ASPNETCORE_URLS`), but the installed entry point is `Kandoo.App.exe` directly, which never calls it. This matches M-025 §1–§2 and needs no install to confirm the mechanism.
2. **M-025 §4 (store-facing wording) is still open on main.** No shared error component carries «سرویس کندو در دسترس نیست»; `grep` for it returns 0 hits. Pages still surface `exception.Message` verbatim into visible labels — e.g. `CustomersPage.xaml.cs:148` passes it into `UpdateEmptyState(...)` → `EmptyStateErrorLabel`, `AccountingPage.xaml.cs:298` → `ErrorDetailLabel`, `DevicesPage.xaml.cs:88`, `MainPage.xaml.cs:432/453` (pairing), `CreateInvoicePage.xaml.cs:128`. That is the raw English socket text the PO photographed.
3. **DEF-05/DEF-07/DEF-08 verified fixed on main** (so an install test would not re-find them): backup schedule preselects «روزانه» (`SetupWizardPage.xaml` `BackupDailyRadioButton IsChecked="True"`), ARP icon wired (`UninstallDisplayIcon={app}\app\kandoo.ico` + `arp-icon` smoke check), step-2 label «تأیید شماره‌ی مدیر».
4. **Install smoke cannot catch M-025 as shipped.** `scripts/Invoke-InstallerSmoke.ps1` checks `hub-health` by launching `Kandoo.Hub.exe` itself on a fixed `localhost:5000`, and `first-run-selfcheck` exercises `Kandoo.App.exe --self-check` (which starts its own Hub). Neither path opens the app normally, closes it, reopens it or reboots — so "Hub reachable after reopen" (M-025 §3) has no assertion yet, which is consistent with CI being green while the owner's build was dead.
