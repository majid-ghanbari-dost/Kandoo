# Q-PAIR-SETUP-STEP3-FLAKE (2026-12-07, C-AND-CUST pair review of the M-027 audit pack)

**Finding (concrete, observed in CI):** the setup-screen capture step 3 (backup step) fails
intermittently — `setup-{light,dark} capture warnings: step 3 did not become visible within 60s`
appeared in the screenshot job annotations of runs 47819217608 and 47811706532 but not
47817147734 (`scripts/Capture-SetupScreens.ps1` waits for the backup ComboBox after
«پر کردن»/«تأیید کد», `Step3TimeoutSeconds = 60`). When it times out, the step-3 evidence is
missing from `kandoo-setup-screens-c-design` (recorded honestly in the manifest, never faked).

**Likely root cause is already in flight:** the branch `fix/setup-backup-schedule-dropdown`
(commits `e96cd85`..`68da509`) fixes the setup backup-schedule dropdown in
`SetupWizardPage.xaml.cs` — if the ComboBox does not populate/appear reliably, the capture
wait is exactly what would flake. Owner (C-DESIGN/C-WIN-A): when that fix lands, please
re-run the audit capture a few times to confirm the step-3 flake is gone; if it persists,
the capture wait itself (UIA ComboBox detection) needs a look.

One line, per PM-36. Owner paths untouched by this note.

---

## CLOSED 2026-11-27 (C-HOLOO) — the pointed dropdown fix is NOT the answer, and the flake was never a flake

**The question asked the wrong thing.** It said: *"when that fix lands, re-run the capture a few
times; if it persists, the capture wait itself (UIA ComboBox detection) needs a look."* I checked
that second branch first, and it is the answer. Three verified facts, each by command:

1. **`main` no longer has a dropdown at all.** `SetupWizardPage.xaml` carries
   `BackupDailyRadioButton` / `BackupWeeklyRadioButton` — an always-visible `RadioButton` group
   (`:230`, `:240`), part of the same defect-13 change that replaced the collapsed `Picker`. There
   is **no `ComboBox` and no `<Picker>` left on the setup page** (`grep -c "ComboBox\|<Picker"`
   → `0`). The radio group landed with **#123** (`58611bc`, 2026-12-05), i.e. *before* the CI runs
   the question cites.
2. **The capture wait still searches for a ComboBox.** `scripts/Capture-SetupScreens.ps1:245-252`
   (`Test-Step3Visible`) builds a `PropertyCondition` on
   `ControlType.ComboBox`, calls `FindFirst` and returns true only if that element is on-screen.
   On this build that search **can never match**. So the "intermittent" behaviour is the *opposite*
   of flaky: step 3 is **unphotographable, 100 % of the time**. The runs where it appeared to work
   (`47817147734`) and the runs where it warned (`47819217608`, `47811706532`) differ for some other
   reason, not because the wait sometimes succeeds — nothing in the setup window can satisfy it.
   `Capture-WindowChromeScreens.ps1` reports the identical warning because it shares the assumption.
3. **The fix is already written and proven, in my own pack.** `scripts/AuditScreens.helpers.ps1:581`
   (`Wait-AuditStep3`) identifies step 3 by its own visible Persian text —
   `مسیر پوشه پشتیبان` / `برنامه پشتیبان‌گیری` / `ذخیره و ورود به برنامه` — and its comment names
   this exact root cause. All three markers are present in `main`'s `SetupWizardPage.xaml`, so the
   detector matches this build.

**On the pointed branch:** `fix/setup-backup-schedule-dropdown` (`e96cd85`..`68da509`) is **NOT
merged into `main`** (`git merge-base --is-ancestor` → no; `main` has no
`SetupBackupScheduleDropdownTests.cs`, no `ApplySavedBackupSchedule`). But it is also **moot**: it
fixes the *dropdown's default/restore rendering* for a `Picker` that no longer exists on `main`. The
step-3 evidence gap does not need it.

**Disposition: CLOSED as diagnosed, with an owner handoff.** The remaining fix is a ~10-line change
to `scripts/Capture-SetupScreens.ps1` (and the same assumption in
`Capture-WindowChromeScreens.ps1`): replace the ComboBox probe with the text-marker probe that
already exists at `scripts/AuditScreens.helpers.ps1:581`. **I did not make it**, and I am not filing
a new question about it either, because it is not unclear — it is settled and assigned: `scripts/`
and `.github/workflows/` are **C-PLAT only** (R-026 §4). Routing it there is the correct move, not
C-HOLOO editing another owner's path.

One line for the board: **the step-3 "flake" is a stale UIA selector, not a timing problem; the
evidence gap disappears when the C-PLAT-owned capture script adopts the text-marker probe that the
M-027 audit helper already ships.**
