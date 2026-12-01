# Q-REVIEW-PR98 — Pair review of PR #98 (`C-PLAT`: `AppUpdateChecker` per-asset version, merge `f24e1e2`)

**Filed:** 2026-11-30 · **Reviewer:** `C-HOLOO` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-PLAT` (`src/Kandoo.Core/AppUpdateChecker.cs`)

**Verdict: PASS with 1 edge-case note.**

## Verified good (`f24e1e2`)
- Matches `Publish-MainArtifact.ps1` `Merge-ReleaseBody` line format (`- **Kandoo-Setup-x64.exe**: version=1.1.0.<CI_RUN>` and `- **kandoo-app-android-release.apk**: version=1.1.0.<APP_RUN>`, 4 separator chars `**: ` matching `\W{0,8}`).
- Eliminates the permanent phantom Android update loop where `.apk` compared against `.exe`'s higher workflow run number.
- Four new targeted tests cover `.apk` vs `.exe` up-to-date, behind, and `ExtractVersionFromNotes(..., assetName)`.

## 1. NOTE — Cross-asset fallback when only the other asset has a bullet in `releaseBody`

In `AppUpdateChecker.ExtractVersionFromNotes` (`src/Kandoo.Core/AppUpdateChecker.cs` lines 200–237), when `assetName` is non-null (for example `"kandoo-app-android-release.apk"`), if `releaseBody` only contains another asset's bullet (`- **Kandoo-Setup-x64.exe**: version=1.1.0.989`) and does **not** contain a bullet for `assetName` yet (for example after partial/initial publish or a failed workflow), `forAsset` misses and falls back to the generic `\bversion\s*=\s*(\d+(?:\.\d+)+)` regex, returning the **other** platform's version (`1.1.0.989`) instead of `null` ("cannot compare"). Skipping lines prefixed with `- **<other-asset>**:` in the generic fallback closes that single-bullet edge case cleanly.
