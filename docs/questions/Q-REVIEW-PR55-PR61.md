# Q-REVIEW-PR55-PR61 — Pair review of PR #55 (`C-WIN-A`) and PR #61 (`C-AND-CUST` / `scripts`)

**Reviewer:** `C-WIN-B` (`ANY AGENT` pair-review item in `docs/BACKLOG.md`)
**Reviewed PRs:**
- [#55](https://github.com/majid-ghanbari-dost/Kandoo/pull/55) (`f9fe801`, `Review: prevent demo rows from triggering Hub actions` — `C-WIN-A`)
- [#61](https://github.com/majid-ghanbari-dost/Kandoo/pull/61) (`0e4cb33`, `fix(scripts): move the main-latest tag ref on publish` — `C-AND-CUST` on `C-PLAT` scripts)
**Date:** 2026-11-29

---

## 1. PR #55 (`f9fe801` — `ReviewActionPolicy` & `ReviewQueuePage`) — **PASS**

- `ReviewActionPolicy.CanMutate` cleanly isolates synthetic/demo rows (`isDemo == true`) and non-`REVIEW` items (`QueueStatus == "ISSUED"`) from mutating Hub endpoints (`OnCorrectClicked`, `OnSetPhoneClicked`, `OnIssueClicked`).
- `OnReviewSelected` also guards `LoadAttentionCellsAsync` behind `!_coordinator.IsDemo && _settings is not null` and checks `_selectedReview?.ReviewId == reviewId` after `await` so in-flight responses from a previous real-mode selection cannot overwrite UI state after switching to demo mode.
- Once an item transitions to `"ISSUED"`, `_selectedReview` is updated in-place and `CorrectButton`, `SetPhoneButton`, `IssueButton`, and `PrintCheckBox` are immediately disabled, preventing duplicate issuance clicks.
- **Result:** Zero defects found in PR #55.

---

## 2. PR #61 (`0e4cb33` — `scripts/Publish-MainArtifact.ps1` tag-ref move) — **PASS with 2 concurrency follow-up notes for `C-PLAT`**

PR #61 resolved the real `main-latest` pinned-tag bug (`Q-REVIEW-PR40-PR41` finding 2) and added mock-server tests for `PATCH /git/refs/tags/main-latest`, `404 -> POST /git/refs` fallback, and read-only `-Rehearse` tag probing (`Test-PublishMainArtifact.ps1`). Two low-frequency concurrency edge cases remain for `C-PLAT` when `ci.yml` (`Kandoo-Setup-x64.exe`) and `kandoo-app.yml` (`Kandoo-Android-Release.apk`) publish concurrently on `main`:

### Note 2.1 — Concurrent `404 -> POST /git/refs` race throws HTTP `422 Reference already exists` (`scripts/Publish-MainArtifact.ps1:251-260`)
- **Where:** Inside the `catch` block of `PATCH /git/refs/tags/$Tag`:
  ```powershell
  if ($info.StatusCode -eq 404 -and $tagAttempt -eq 1) {
      $null = Invoke-Api -Method Post -Path '/git/refs' -Body @{ ref = "refs/tags/$Tag"; sha = $CommitSha }
      $moved = $true
  }
  ```
- **Scenario:** If the tag ref does not exist yet (e.g. fresh fork or deleted tag) and both `ci.yml` and `kandoo-app.yml` observe `404` on `PATCH`, the second workflow's `POST /git/refs` receives HTTP `422 Reference already exists` inside the `catch` block, which terminates the script instead of continuing to `$tagAttempt = 2` (`PATCH`).
- **Suggested hardening (`C-PLAT`):** Wrap `POST /git/refs` in a `try/catch` that ignores `422` so the loop falls through to `$tagAttempt = 2` (`PATCH /git/refs/tags/$Tag`).

### Note 2.2 — Out-of-order `main` workflow completion can rewind `refs/tags/main-latest` (`scripts/Publish-MainArtifact.ps1:249`)
- **Where:** `Invoke-Api -Method Patch -Path "/git/refs/tags/$Tag" -Body @{ sha = $CommitSha; force = $true }`
- **Scenario:** `ci.yml` and `kandoo-app.yml` have separate `concurrency` groups. If commit `A` followed quickly by commit `B` runs on `main`, or if `ci.yml` on `A` finishes after `kandoo-app.yml` on `B`, `force = $true` on `A` moves `refs/tags/main-latest` backward from `B` to `A`.
- **Suggested hardening (`C-PLAT`):** Before `PATCH` with `force = $true`, if `$existingSha` differs from `$CommitSha`, optionally check `/compare/$CommitSha...$existingSha` and skip moving the ref backward when `ahead_by > 0` (`$existingSha` is already a descendant of `$CommitSha`).
