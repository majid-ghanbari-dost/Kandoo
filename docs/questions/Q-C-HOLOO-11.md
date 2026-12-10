# Q-C-HOLOO-11 — Setup has no repair or reset path, and step 2 names an internal folder

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (setup → `edit`, `delete/archive`) · **Status**: open, for the PM

Setup itself is the healthiest object in the audit (matrix §8: five of nine columns `implemented`, with tests). Two columns are `missing`:

**(a) No repair / re-run.** After setup, the only editable pieces are the store profile card in Settings (name, manager name, mobile — `src/Kandoo.App/SettingsPage.xaml:211-300`). There is no path to re-run verification, re-issue the owner session, or fix a broken bootstrap proof from the UI. That matters because the owner session is bound to the persisted bootstrap proof (`kandoo.hub-bootstrap-proof.v1.txt`, M-025 §5 / decision 102): if that file is lost or replaced, the app cannot re-create its own session and the owner has no recovery route short of reinstalling.

**(b) No reset.** `HUB_ALREADY_ACTIVE` (`src/Kandoo.Hub/Program.cs:282`) correctly refuses a second Hub for the same store, so a store created with the wrong id cannot be replaced by running Setup again. There is no "start over" and no documented manual procedure.

**(c) One wording leak.** Step 2 prints an internal folder path: «پیامک واقعی ارسال نمی‌شود؛ کد در فایل outbox/demo-sms.log هم نوشته می‌شود.» (`src/Kandoo.App/SetupWizardPage.xaml:161`, visible in `docs/evidence/bd77b4f/SetupStep3-light.png`). The demo code is already shown on screen, so the path adds nothing a shopkeeper can use — but it does tell them where a file lives.

**What is unclear**: scope. Is a repair/reset path part of MVP-1 at all? Options:

1. **Out of scope**: document the manual recovery (delete the data folder + reinstall) in the support notes, and change step 2's sentence to «کد نمایشی روی همین صفحه نوشته می‌شود» (+ keep the password-free path).
2. **Repair only**: a «اتصال دوباره به سرویس» action that re-runs the bootstrap with the persisted proof and reports honestly if it fails.
3. **Full reset**: Setup gains a destructive "start over" behind a two-step confirmation plus a safety backup, modelled on the existing restore flow.

Recommendation **1 + 2**: cheap, and it closes the only case where the owner's app can become permanently unauthenticated. But reset is a PO-level decision (it deletes a store), so I am not choosing it.
