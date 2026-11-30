# KANDOO BACKLOG — ordered work for every agent (PM, 2026-11-27)

How to use (all agents): when your current task is done and merged, take the NEXT item of YOUR owner section immediately. Never wait for another agent. If an item is blocked, write one line in `docs/questions/Q-<id>.md`, mark it BLOCKED here in your PR, and take the next item. If your section is empty, take the first item of any section whose owner is not running (check `docs/STATUS.md` / open PRs), or take the "ANY AGENT" items at the bottom. Merge your own green PRs (PM-31) and fix `main` first if it is red. Only the PO's decisions and design conflicts go to the PM.

## C-PLAT (platform, CI, installer, Hub)
1. CI speed: caching, parallel jobs, path filters, `concurrency` cancel; target PR check < 8 min. Generate `docs/STATUS.md` from CI.
2. Installer: upgrade-over-existing install, uninstall removes shortcuts and leaves data, per-user data folder, backup path/schedule from the Setup wizard wired to the Hub.
3. Replication reliability (C-90): retry with backoff, idempotency tests, offline queue visible in the app (status chip).
4. Auto-update channel design (no store): version check + manual download link in Settings (no tracking).
5. Crash/diagnostic report button on every error page (copy report) and a log folder.
6. Windows installer artifact + signed APK published on every `main` merge; links in `docs/STATUS.md`.

**C-PLAT section state (verified 2026-11-29, PR #60 `1e72c46`):** items 1, 3, 4, 5 and 6 are DONE and verified against `main`, not just claimed. Decision 71's red installer job is resolved: `Installer (windows-latest)` is green, the `main-latest` release exists with both assets, CI wall time is 6.35 min, and the publish path is now rehearsed on every branch push (asserting `PUBLISH_REHEARSAL_OK`, not just a zero exit). Item 5's app half is C-WIN-B's `StorePageDiagnostics` (Decision 76); this lane closed the Hub half (bounded, redacting `hub-YYYYMMDD.log` under `<dataRoot>\logs`). Item 2's installer mechanics are in place (upgrade-over-existing via `UsePreviousAppDir`/`UsePreviousTasks`, `[UninstallDelete]` limited to `{app}` so data and shortcuts are handled correctly, per-user `KandooDataPaths`); its Setup-wizard backup wiring is C-WIN-B's PR #46/Decision 76 surface.

**C-PLAT section state (re-verified 2026-11-30, PRs #98/#103/#105/#106):** the section is COMPLETE and the earlier "verified 2026-11-29" note above still holds. This round closed three defects found by checking reality rather than the green build: (1) the update check compared each platform against whichever asset was listed *first* in the release body — the installer and APK carry independent run counters (`1.1.0.<CI run>` vs `1.1.0.<App run>`), so Android was told a phantom update existed on every check, forever (#98), and after the body's asset order flipped the same bug would have hit Windows (#106 pins the reversed order); (2) a partial publish could still lend the installer's stamp to the APK (#105, Q-REVIEW-PR98 note 1); (3) `scripts/demo-check.ps1` still described the demo SMS as a GAP after it had been wired, and `RUN-LOCAL.md` carried a referral asking C-PLAT to fix it (#103). `RUN-LOCAL.md`'s checkable claims are now pinned to the code by contract tests. All C-PLAT review findings on file (Q-REVIEW-PR60 findings 1-2, Q-REVIEW-PR60-2 findings 1-3, Q-REVIEW-PR65 residual) are RESOLVED — do not re-open them.

## C-WIN-A (Windows screens: Setup, Role, Review, Invoice, Invoices)
1. Setup wizard exactly per `Setup.dc.html` (3 steps, demo SMS code via outbox, backup step).
2. Review queue with "what I read" beside the picture, keyboard flow, empty/error states.
3. Invoice issue (Mode A): product search, lines, discount, payment method, print option, customer mobile.
4. Invoices list/detail on the C-99 route: filters, SMS status, cancel/return entry.
5. Screenshot comparison against the boards for every screen above, fix the differences.

## C-WIN-B (Windows screens: Products, Customers, Return, Settings, Devices, States, Accounting views)
1. Product list/create/edit per the boards and UX spec (plus/minus rows, 3 mandatory fields, auto tag).
2. Customers list/detail, Return flow, Receivables.
3. Settings and Devices (pairing code, revoke), store profile, printer/capture settings.
4. Accounting views on the C-94 summary route: sales by payment method, stock value, professional-view toggle.
5. Empty/error states for every list; RTL and title-bar buttons on the right (verify).

## C-AND-STORE (Android store app)
1. Pairing over LAN, product list/create, invoice issue, review queue, invoices list (boards `Phone-*-v2`).
2. Offline-first sync and a clear offline banner; J8-friendly performance (list virtualization).
3. Signed APK pipeline and in-app version string; measure cold start on CI where possible and report numbers.
4. Remaining v1 phone boards rebuilt in v2: Customers, Return, Accounting, More.

## C-AND-CUST (customer mode)
1. OTP login (P-31 contract), invoices per store, detail, locked/empty/new-invoice states, role switch.
2. Device remembered, logout, session expiry handling, error copy per the board `Customer-Locked`.
3. Link the customer app to the local PHP Cloud in the demo profile (LAN URL setting).

**C-AND-CUST section state (verified 2026-11-30):** all three items are DELIVERED and merged — item 1: OTP login per the P-31 contract, invoices per store, invoice detail, locked/empty/new-invoice states, role switch (PRs #26, #33); item 2: device remembered, logout, session expiry handling (`ShouldClearSession`), `Customer-Locked` error copy (PR #33); item 3: LAN URL setting linking the customer app to the local PHP Cloud in the demo profile (`LanUrlPrompt.cs`, Decision 47) (PR #33). Everything merged after that is ANY AGENT work (board-text gates, test hardening, logo sweep #92/#94, review PR #99) — not section items. **Section EMPTY — lane stopped per the round-3 trigger.** UI PR #99 stays OPEN for the owner's review per M-016.

## C-HOLOO (Holoo connector)
1. Phase 2 of C-93: incremental sync and shadow store tables, schema-version detection.
2. Import of recent invoices into the review queue with provenance; unverified stock marking.
3. Consent screen text and the setting for the read-only connection (position per UX spec, ask if unresolved).

## PHP-A (customer web page, local kit, admin)
1. P-36 customer web page v2 finished with screenshots; print-friendly view.
2. Local kit: one script to start the PHP Cloud with MariaDB on the PO's PC (Windows), LAN URL printed.
3. P-32 admin page v2 (stores, devices, OTP counter reset, SMS stats, outbox).

## PHP-B (API, security, host kit)
1. P-31 finish and vectors accepted by the C# side; throttling and session tests.
2. P-34: load and security review; findings fixed or listed.
3. P-30 host runbook and self-test script; P-33 Faraz pattern kit (texts ready to paste); nothing is bought.

## PY-A / PY-B (extraction)
1. E-74 re-score on both rasters (invoice 34 stays the holdout, the lane's synthetic sample is the second); EXTRACTED-but-wrong = 0.
2. E-70 onboarding from first invoices with operator confirmation; E-73 capture robustness; capture folder -> review item.
3. E-72 vectors accepted by C# and PHP; E-71 per-layout numbers; E-75 bundle size/startup (stretch).

## ANY AGENT (when your section is empty)
- UI fidelity pass: take screenshots of every shipped screen, compare with its board, open small PRs fixing differences.
- Test hardening: add tests for the code you read while integrating; remove flaky tests.
- Documentation: `RUN-LOCAL.md` (Persian) correctness by actually following it step by step in CI where possible.
- Pair review: read the newest merged PR of another lane and file concrete bugs as `docs/questions/` or fix them if you own the path.
