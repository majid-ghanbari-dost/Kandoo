# C-DESIGN final report — PR #123 finalization mission (2026-12-05)

Mission: finalize PR #123 (`arena/17c1114d-kandoo`, release `stage2-candidate`) into a clean,
fixed, tested, release-ready state per the 7-workstream spec and PM-41 (PM report 2026-12-05).
All items below are delivered with real builds, real captures and real CI runs — no TODOs.

## 1. Initial and final commits

- Mission baseline (DEF-13 final code head): `1104179a7001cecb5e551eba2765819f82b1e06d`
  (CI run 47388597156, 11/11 green).
- First fix commit of this mission: `1133169` (Setup logo + first handler draft).
- **Final code head: `f5a01adb42c87b6e08050987544531bf9220924a`** — CI 11/11 green
  (push runs: CI `47527501418`, Kandoo App `47527500574`).
- Evidence purge commit: `9f83708c7e785491d325dabe480b2da93905ee39` (docs-only; see §5).
- This report commit: docs-only (docs/pm-log/**), pushed after the purge.

## 2. Exact files changed and fixes applied

| File | Change |
| --- | --- |
| `src/Kandoo.App/SetupWizardPage.xaml` | (ج) header image source `kandoologo.png` → compiled asset id `kandoo_logo.png`; (ب) wizard column compacted so the footer fits the fixed Setup viewport (grid padding 32→24, column gap 20→14, footer line-height 1.8→1.5, demo-code chip padding 16,12→12,8). |
| `src/Kandoo.App/Kandoo.App.csproj` | (ج) `MauiImage` source `kandoo-logo-128.png` → `kandoo-logo-48.png` (exact 48 px official hexagon), `Link` keeps the stable id `kandoo_logo.png`. |
| `src/Kandoo.App/Resources/Images/kandoologo.png` | (ج) deleted — stale file that was never declared a `MauiImage` (the root cause of the blank header). |
| `src/Kandoo.App/KandooNavigation.cs` | (الف) new `NavigationPage.Pushed` hook: every pushed page gets `HasNavigationBar=false` **and** `HasBackButton=false` — the rail pushes section pages, whose defaults re-enabled the platform toolbar/chevron on the Main window. |
| `src/Kandoo.App/SetupWizardPage.xaml.cs` | (الف) the Setup→Main swap no longer passes the Persian window title to `KandooNavigation.Create`, so the owner-pinned ASCII caption «Kandoo» is not overwritten on the Main window. |
| `src/Kandoo.App/Platforms/Windows/HeaderlessNavigationViewHandler.cs` | (الف) NEW Windows-only `NavigationViewHandler` subclass: suppresses the platform NavigationView header (Header/back chevron/pane toggle/title-bar padding/HeaderContent host) on `Frame.Loaded` and `Frame.Navigated`, plus one re-assert at Low dispatcher priority after MAUI's same-cycle toolbar updates settle. Purely visual; the NavigationPage stack, rail navigation, pushes/pops, KandooTopBar «بازگشت» chip and OS caption buttons are untouched. |
| `src/Kandoo.App/MauiProgram.cs` | (الف) registers the handler under `#if WINDOWS`. |
| `tests/Kandoo.App.Tests/ShellTitleAndEmptyStateThemeTests.cs` | assertion updated to the db1fd13 single-assignment shell-title consolidation (`Assert.Equal(1, …)`). |

Two approaches were tried and **replaced on evidence** (kept here for the record):
- A one-shot platform suppression cleaned Setup but not Main — MAUI's `RootNavigationView`
  re-applies `Header = Toolbar` and re-creates the back-button bindings when the toolbar
  attaches *after* navigation.
- Re-asserting from NavigationView property-changed callbacks feedback-looped with
  `RootNavigationView.UpdateToolbarPlacement` (it re-assigns `Header = Toolbar` whenever it
  observes `Header == null`), starving UI Automation — the `fac99b8` evidence lane failed with
  `FindAll` timeouts (0x80131505). The shipped fix is the source-level `Pushed` hook plus the
  one-shot + Low-priority deferred handler suppression, which converges and is UIA-safe
  (proven by the green `f5a01ad` evidence lane).

## 3. Evidence purge (PM-41 condition 1)

- Before: **67** per-commit directories under `docs/evidence/`, **3,534** files, **~107 MB**.
- Deleted: **66** directories, **3,464** files, **~105 MB** — one cohesive commit (`9f83708`).
- Kept: **`docs/evidence/f5a01ad/`** only — 70 files, 2.4 MB — the installed-app captures of the
  final code head, in which all three visual findings are verified fixed.
- No README/manifest/reference documents exist under `docs/evidence/` (per-commit capture
  directories only), so nothing else was touched.
- Note: the repo's CI `paths-ignore`s `docs/**` on push, so the purge commit does not retrigger
  the push lanes and does not spawn a new evidence directory; the `pull_request` trigger (no
  paths filter) still runs full CI on the purge head (see §5).

## 4. Status of the three visual defects (real installed-app captures, `f5a01ad`)

- **(الف) Extra NavigationPage bar — FIXED, visually confirmed on Setup AND Main.**
  The Main title bar now shows only the pinned «Kandoo» caption; the back chevron and the
  duplicate «فاکتور دیجیتال کندو» strip are gone; rail navigation, the KandooTopBar theme
  toggle/«بازگشت» chip, and the OS caption buttons are intact.
  - Main (pushed Settings page): [Page-Settings-light.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/Page-Settings-light.png), [Page-Settings-dark.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/Page-Settings-dark.png)
  - Main home: [Main-light.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/Main-light.png), [Main-dark.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/Main-dark.png)
  - Setup: [Setup-light.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/Setup-light.png), [Setup-dark.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/Setup-dark.png)
- **(ب) Setup steps 2–3 footer clip — FIXED, visually confirmed in both themes.**
  The footer line renders complete above the window edge at both captured window heights
  (880×720 step frames: last glyph row 711/720 with the window border below; 960×656 persist
  frames: 8 px margin). Real app runs, not mockups:
  - [SetupStep2-light.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/SetupStep2-light.png), [SetupStep2-dark.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/SetupStep2-dark.png)
  - [SetupStep3-light.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/SetupStep3-light.png), [SetupStep3-dark.png](https://github.com/majid-ghanbari-dost/Kandoo/blob/arena/17c1114d-kandoo/docs/evidence/f5a01ad/SetupStep3-dark.png)
- **(ج) Official hexagonal Kandoo logo, 48 px, single valid asset — FIXED, visually confirmed
  in the installed output (not just in source).** The hexagon renders at 48 px right of
  «به کندو خوش آمدید» in every Setup frame above, light and dark.

## 5. QA / tests / CI on the final head

- Final code head `f5a01ad`: push runs **CI `47527501418`** and **Kandoo App `47527500574`** —
  **11/11 jobs green**: Build (windows), Build and test (ubuntu), Tests (windows),
  App tests + Windows + Android, Hub publish + C-14/C-22 smokes, Design evidence, Render design
  boards, Windows app and screenshots, Installer, Installer smoke, Stage-2 evidence captures.
- Purge head `9f83708` (docs-only): pull_request runs **CI `47530015034`**, **Kandoo App
  `47530014994`** — green (same binaries; the purge deletes only docs).
- Coverage explicitly exercised by the evidence lane on the installed app: both themes
  (light/dark captures for every screen), window size/DPI behavior (min-size clamp, below-min
  attempt, maximized, work-area fits), logo/title/footer, and the backup daily/weekly
  selection + persistence captures (`SetupPersist-daily-*`, `SetupPersist-weekly-*`,
  `SettingsBackupPersisted-*`) — all green.

## 6. Main-sync status — SKIPPED by PO decision (2026-12-05), documented here

`origin/main` (head `def2598`) was **recreated as an unrelated history** — no common ancestor
with this branch, so a normal merge is refused. Tree analysis: 617 files identical, 65 files
diverged where **this branch is strictly ahead** (all Stage-2 work), and only 6 files exist
solely on main: five docs (`08_OPEN_QUESTIONS.md`, `docs/messages/M-021..M-023.md`,
`docs/pm-log/2026-12-05.md`) and the stale `Resources/Images/kandoologo.png` that this mission
deliberately deleted. Merging would have required `--allow-unrelated-histories` plus resolving
all 65 divergences to the branch side (no behavior change either way). The PO chose **not** to
sync and to leave the merge decision to the merge moment; this section is the record.

## 7. Installer (built from the final code head by CI, published and verified)

- Asset: **`Kandoo-Setup-x64.exe`** — 92,165,736 bytes (~87.9 MB), version 1.1.0.1406.
- Base commit: `f5a01adb42c87b6e08050987544531bf9220924a` (build run 47527501418 / #1406,
  built 2026-12-05T14:07:40Z).
- **SHA256: `da3a794bb84d97235c7bab83efdd730de3bfae9d9eb133721cfda2618099bf26`**
  (manifest asset `Kandoo-Setup-x64.manifest.txt`; CI downloads the published exe back and
  re-verifies the hash against the manifest on every publish — green at this head).
- **Digital signature: unsigned** (`signed=no` in the manifest) — honest status; no signing
  certificate is configured for this repository, so the installer is explicitly labeled an
  unsigned evaluation candidate, not a released build.

## 8. Release

- Release: **Kandoo — Stage-2 candidate (PR #123)** —
  <https://github.com/majid-ghanbari-dost/Kandoo/releases/tag/stage2-candidate>
- Tag `stage2-candidate` points at `f5a01adb42c87b6e08050987544531bf9220924a`.
- Direct files:
  - <https://github.com/majid-ghanbari-dost/Kandoo/releases/download/stage2-candidate/Kandoo-Setup-x64.exe>
  - <https://github.com/majid-ghanbari-dost/Kandoo/releases/download/stage2-candidate/Kandoo-Setup-x64.manifest.txt>

## 9. Unresolved items

- None blocking. PR #123 stays open and unmerged — **merge requires explicit PO approval**
  (this overrides PM-41's "author may merge").
- Non-blocking notes: the main-window caption is the owner-pinned ASCII «Kandoo» (Persian page
  titles remain in-app, by design); the Windows header suppression is a visual-only safety net
  over the source-level fix, documented in `HeaderlessNavigationViewHandler.cs`.
