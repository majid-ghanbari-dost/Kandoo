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
