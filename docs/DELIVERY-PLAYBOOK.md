# KANDOO DELIVERY PLAYBOOK (strategic document for the Execution Manager, agents and PM)

Author: PM, 2026-12-01. Owner-approved intent: the project must reach an INSTALLABLE, TESTABLE MVP fast, without waiting for the PM. Read this once; it replaces asking the PM for routine decisions. Companion: `docs/messages/M-018.md`, `docs/BACKLOG.md`, `docs/design/UI-QUALITY-SPEC.md`, `docs/OPERATING-RULES-v2.md`.

## 1. The objective (one sentence)
The owner installs the Windows setup.exe and the Android APK from the permanent `main-latest` links, runs the local demo end to end (setup, product, invoice, SMS line in the outbox, customer page/app), and the screens look like the approved boards in light and dark. Everything else waits.

## 2. MVP-1 "installable and testable" definition (all must be true on `main`)
1. `Kandoo-Setup-x64.exe` installs on a clean Windows PC; first-run Setup matches `Setup.dc.html`; the Windows screens Review, Invoice, Invoices, Products, Customers, Settings, Devices match their boards (light and dark), caption buttons right, window sizing correct.
2. `scripts/demo-check.ps1` + `RUN-LOCAL.md` (Persian) work: local Cloud, Hub, pairing, product, invoice, SMS line in the local outbox, customer link on the LAN.
3. Android signed APK: pairing over LAN, products (create), invoice issue, review queue, invoices list; customer login and invoice list/detail (demo OTP).
4. Customer web page v2 reachable from the outbox link.
5. CI green on `main` for every required check; install smoke including `first-run-selfcheck` green.
Launch items (real host, SMS key and patterns, domain, legal text) are OWNER items and are NOT part of this definition.

## 3. STOP list (not on the delivery path; do not start or continue until MVP-1 is delivered)
Management-accounting UI beyond the existing summary route; auto-update design; replication extras beyond what the demo needs; E-71 extra layouts and E-75 bundle size; Holoo phase 2 and consent screen (keep the merged connector; no new Holoo features); extra PHP hardening beyond P-34 findings already in progress; any new feature not listed in section 2; new documents about process. Agents on the stop list switch to section 4.

## 4. Work that stays (critical path, with owners)
| Item | Owner role | Done when |
|---|---|---|
| Visual system and window chrome (caption buttons, DPI-aware sizing, Vazirmatn packaged), shared control styles at board values | C-DESIGN | merged, screenshots light+dark next to boards |
| Windows screens to boards + dark variants (Setup done; Review, Invoice, Invoices, Products, Customers, Settings, Devices) | C-WIN-A / C-WIN-B | merged, contrast tests green |
| Setup behaviour (validation, demo code, completion, backup) without layout changes | C-WIN-A | merged, three-step test green |
| Android store gaps (product create, LAN pairing) and signed APK | C-AND-STORE | merged, APK link on STATUS |
| Customer app/web: dark mode, screenshots, OTP demo | C-AND-CUST / PHP-A | merged |
| End-to-end demo script and RUN-LOCAL | C-PLAT | script green in CI |
| Holoo/Capture hardening PR redone from `main` with green tests | C-HOLOO | merged (keep small; no new features) |
| Python: only what the review queue and demo need | PY-A/PY-B | merged or idle-by-design |

## 5. Decision rights (nobody waits for the PM)
- **Execution Manager decides:** order of work, merges, splits and rebases of PRs, assigning agents, conflict resolution, test strategy, CI changes, naming, library choices, defaults for anything not defined by a board or the UX spec, anything technical. Decisions are logged in one line in `docs/decisions-made.md`.
- **PM decides (consulted only for):** a conflict between a board and the UX spec, a change to a `[م]` item, a new board, product scope changes.
- **Owner decides:** money, real data, legal text, product direction, changes to approved boards.
- **If the PM does not answer within 2 hours:** apply the default rules of section 6 and continue; the PM audits later. Never stop a lane to wait.

## 6. Default decisions (use them, do not ask)
1. Board wins over any spec. Where no board exists: build in the same visual language from `DesignTokens.xaml` and flag it in the PR description.
2. UI PR gate (automated, replaces the PM gate): required CI checks green (build, tests, contrast test, install smoke) AND screenshots light+dark attached as CI artifacts AND a reviewer comment from C-DESIGN stating "matches board / differs because...". Then the author or manager merges. The PM audits after the merge and files a defect if needed.
3. Dark variants: derive from the same tokens; contrast at least 4.5:1 (3:1 for large text and icons); the contrast test must pass.
4. A failing required check blocks merge; flaky tests are fixed or removed, not ignored.
5. A behaviour not defined anywhere stays unchanged; write one line in `docs/questions/` only if a user-visible behaviour must change.
6. Real SMS, real hosting, real Holoo live tests are out of scope; the demo profile uses the local outbox and a demo code shown on screen.
7. Merge order for conflicts: the PR that touches shared styles first, then screens.
8. Workflow-touching PRs: authors merge them (the PM token cannot).

## 7. Rhythm
One short status per day (`docs/STATUS.md` is automatic). A daily owner test of the `main-latest` installer and APK; the owner's feedback becomes tasks the same hour. Target: MVP-1 definition met within 5 working days of this document; the manager publishes the date each morning and states what moved it.

## 8. Why we were slow (so we do not repeat it)
1. Five days went into making the Windows build and installer work in CI. 2. The PM's first UI spec used its own numbers instead of the boards and cost about two days of rework. 3. Many agents produced many PRs, but gates were serial through the PM and the owner. 4. Agents stopped when blocked by approvals instead of taking the next item. 5. Acceptance by the owner needs a clear installable build and screenshots; both are now automatic.
