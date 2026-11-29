# Kandoo — Order 15 Technical Decisions (Demo Week)

Autonomous technical decisions, one per line (what / why / rejected option), per Order 15 rules. No technical question was asked of the PM or owner.

## C-80 — Demo profile (D-L)

1. **Demo profile = one Hub setting + one app setting.** Hub `appsettings.json` gets `Kandoo:DemoMode` (bool) and `Kandoo:Demo:BaseUrl` (single LAN base address per D-L). The app reads its Hub base address from one `KandooDemo:HubBaseUrl` setting. Why: D-L requires "آدرس پایه کلاود = یک تنظیم" (one cloud base address setting). Rejected: hardcoding the Hub URL in each client (not configurable; breaks LAN demo).
2. **Demo data seeded into Hub SQLite on startup** when `DemoMode=true`: ~40 Persian products (group/subgroup + legacy code), 20 customers, ~12 invoices. Why: Hub is the single LAN authority (D7); both Windows and Android clients read demo data via the same Hub API, avoiding divergent data. Rejected: embedding demo JSON separately in each client (data would diverge between Windows/Android).
3. **Demo SMS provider (`DemoSmsProvider`)** implements `ISmsProvider`; writes each demo SMS to a local outbox file (`outbox/demo-sms.log`) plus an in-memory log exposed on the admin/settings page; real SMS is disabled (no gateway credentials in repo). Why: D-L says "SMS واقعی خاموش؛ SMS دمو در outbox اپ + صفحه admin + لاگ". Rejected: real Faraz/gateway integration (D4/ASM-27 stub-only until provider chosen; no credentials in repo).
4. **Android cleartext HTTP restricted to private LAN in demo build.** App validates the Hub base URL at startup: in demo mode, `http://` is allowed only to private LAN ranges (10/8, 172.16/12, 192.168/16) or localhost; `https://` allowed anywhere; `http://` to public IPs rejected. `AndroidManifest` sets `android:usesCleartextTraffic="false"` in demo. Why: D-L raw HTTP only to private LAN ranges; security-conscious default. Rejected: `usesCleartextTraffic="true"` (too broad; cleartext to public IPs).

## Cross-cutting (all tasks)

5. **Single MAUI project for Windows + Android** (`net8.0-android;net8.0-windows10.0.19041.0`), already in `Kandoo.App.csproj`. Why: D6 one-app architecture; existing project already targets both. Rejected: separate Windows/Android projects (duplication; D6).
6. **Local app data in SQLite** via `Microsoft.Data.Sqlite` (matches Hub), stored in app data folder. Why: consistent with Hub store; lightweight; no ORM needed for demo. Rejected: EF Core (heavier than needed for a demo).
7. **Style v2 = existing DesignTokens + new 16px-radius card style.** Colors Honey/Ink/Cream/Wax/Green/Review, Vazirmatn font, RTL FlowDirection, 48px touch targets already present. Added `CardStyle` (Border, CornerRadius=16). Why: matches Order 15 style v2 spec exactly; no new color palette. Rejected: new colors/fonts (would diverge from spec).
8. **Windows app role = Store only** (per existing `AppRolePolicy.IsSupported`: Windows → Store; Android → Store/Customer/Both). Why: existing policy already encodes this; Android customer mode (C-86 stretch) is Android-only per PM ORDER 9 D1. Rejected: Windows customer mode (not in MVP; ORDER 9).

## C-83 — Holoo reader (D-M)

9. **Read-only SQL Server via `Microsoft.Data.SqlClient`** on owner's local `HolooCopy`. Tier 1: one-time Elevated installer creates a read-only SQL login itself when the Windows account has SQL admin; consent page (one tick + manager name) recorded locally; uninstall removes the login. Tier 2: one-time SQL admin password field, never stored. Tier 3: automatic fallback to print capture. Why: D-M read-only connection; Hub never writes to Holoo; no password guessing / no reading stored credentials. Rejected: storing the SQL admin password (explicitly forbidden); direct Holoo writes (D-M).

## C-85 — setup.exe

10. **Inno Setup on windows-latest CI runner** for `setup.exe`; one honest attempt; on failure, publish a zip + one-click launcher as fallback with evidence. Why: Order 15 explicitly names Inno Setup or WiX; an Inno Setup authoring script already exists (`packaging/HubPilot/KandooHub.Installer.iss`). Rejected: WiX (steeper learning curve; existing Inno script).

## C-80b — Replication headers per Cloud contract

12. **Hub replication sends `Authorization: Bearer <device-secret>` header** on every `ingestOperationBatch` request to Cloud, matching the `DeviceBearer` scheme in the existing Cloud contract (`docs/openapi.yaml`). Cloud-side authentication is untouched; the value is the per-device secret already resolved by `HubCloudReplicationClient.AttemptAsync`. Why: Cloud returns 401 without device credentials per D-B; PHP agent (P-23) was blocked by this contract violation. Rejected: sending device secret only in the batch body (not enough; Cloud requires transport-level auth header); adding a custom `X-Device-Key` header (not in the existing Cloud contract; `DeviceBearer` is `Authorization: Bearer`).

13. **v1.1 fields (`payload_version`, `currency`, `invoice_payloads`) included on the batch** when `HubReplicationOptions.PayloadV11Enabled` is true, via `HubReplicationPayloadV11.Apply`. Cloud-side auth untouched. Why: C-45b v1.1 extension must be present on replication requests when Cloud advertises v1.1. Rejected: always sending v1.1 (fail-closed per existing behavior; only enabled when Cloud advertises).

## C-81 — Windows app Stage-A pages style v2

14. **CardStyle with 16px corner radius** added to `DesignTokens.xaml` and applied to all Stage-A page containers and row items. Why: matches Order 15 style v2 spec exactly (card 16px radius). Rejected: different corner radius (would diverge from spec).

15. **SharedTokenFile persists device/session token** to local app data (`kandoo.device-token.v1.json`); read by all pages that need Hub connection settings. Why: eliminates constructor parameter passing through navigation stack; single source of truth for the device token. Rejected: passing HubConnectionSettings through every page constructor (fragile; breaks when navigation depth changes).

16. **Empty/error states show copy-report button**; error text copied to clipboard via Clipboard API. Why: users need to capture and share error details with support. Rejected: showing raw exception text without copy ability (hard to report errors accurately).

## C-81b — Windows app Stage-A remaining pages

17. **SetupWizardPage is the app entry point** when no user profile exists (`App.xaml.cs`); writes profile + token to `SharedTokenFile`. Why: first-run experience must collect role + Hub settings before any Hub interaction. Rejected: keeping `RoleSelectionPage` as entry point (no Hub settings step).

18. **Invoice create is digital-first; print optional.** Item lines required; customer phone optional; operation idempotency via operation ID header. Why: digital invoice is the primary channel per Order 15; print is secondary. Rejected: print required (would block digital-only workflows).

19. **Invoice details page supports resend SMS and void-by-event** (recorded as local intent; Hub v1 has no direct void endpoint). Why: D4 requires SMS resend; void as event preserves immutability of issued invoices. Rejected: direct void endpoint (not in Hub v1 contract).

20. **Product editor has group/subgroup dropdown and stock adjustment recorded as an event.** Why: products need categorization; stock changes must be event-led per D10. Rejected: direct stock mutation (bypasses event ledger).

21. **Customers page lists customers** with phone + total display. Why: basic customer directory needed for invoice creation. Rejected: full customer CRUD (beyond Stage-A scope).

22. **Settings page shows Hub status/stats, demo SMS outbox, local DB backup.** Why: operators need to verify Hub connectivity and view demo SMS outbox. Rejected: real SMS gateway config (demo mode only).

23. **Every page has empty/error states with copy-report button** (Clipboard API). Why: consistent error reporting across all Stage-A pages. Rejected: per-page error handling (inconsistent UX).

24. **All Stage-A pages use CardStyle (16px radius) and are role-aware** (Store/Operator/Manager). Why: matches Order 15 style v2 spec; role-aware UI per existing `AppRolePolicy`. Rejected: different styling per page (visual inconsistency).

## CI / build

11. **MAUI workloads installed in CI** before building `Kandoo.sln`; ubuntu builds Android (`-p:TargetFramework=net8.0-android`), windows builds Windows (`-p:TargetFramework=net8.0-windows10.0.19041.0`). Why: `Kandoo.App` targets both platforms; hosted runners need `dotnet workload install maui` to build MAUI. Rejected: building both targets on every runner (Windows target cannot build on Linux).

## C-82 — Release APK, cold start, crash handler, target J8

12. **Cold start measured via `adb shell am start -W` TotalTime** on Android 10 emulator; result saved to `cold-start-time.txt` and uploaded as CI artifact `kandoo-app-c82-cold-start`. Why: standard Android cold start metric; needs emulator-based measurement. Rejected: measuring on physical Galaxy J8 (not available in CI).

13. **CardStyle StrokeShape removed** (`RoundRectangle RadiusX/RadiusY` unsupported in this MAUI version). Why: XamlC error XFC0009 blocked Windows build. Rejected: keeping RoundRectangle (build-breaking).

14. **All C-81b pages compiled** after adding missing `using System.Text.Json` and fixing `?? BodyStyle` references. Why: code-behind cannot reference XAML styles as bare C# identifiers. Rejected: per-page custom style classes (over-engineering).

15. **Release APK via AndroidRelease mode** with `EmbedAssembliesIntoApk=true`; APK inspection verifies managed DLLs inside APK. Why: Galaxy J8 crash was caused by missing managed DLLs in Debug APK. Rejected: Debug APK for release testing.

## C-83 — DeviceSecret only in Bearer header (not in JSON body)

16. **DeviceSecret removed from JSON body serialization** in ReplicationBatch via [JsonIgnore]. It is sent only via Authorization: Bearer header (DeviceBearer scheme per docs/openapi.yaml). Why: Cloud contract requires device secret in header only; serializing it in the body leaks the per-device secret in request logs and body snapshots. Rejected: keeping device_secret in JSON body (P-27 debt from PHP agent; Cloud rejects it).

17. **Legacy header deprecation recorded in openapi.yaml** (x-legacy-header-deprecation): X-Device-Key header and device_secret JSON body field deprecated in P-27, removed in C-83. Why: document the P-27 debt and the migration to DeviceBearer Authorization header. Rejected: silently removing without documentation (breaks API consumers).

## C-84 — Review Queue page + print fallback

18. **Print fallback saves preview to local file + clipboard** when print adapter returns PRINT_ADAPTER_DISABLED or PRINT_FAILED. Why: Galaxy J8 crash was caused by missing managed DLLs; print may not be available on all devices. Fallback ensures print intent is preserved. Rejected: silently ignoring print failures (operator would not know print was skipped).

19. **ReviewQueuePage uses ReviewQueueCoordinator** for fake/real mode switching. Why: consistent with existing Stage-A page pattern; single coordinator manages data source selection. Rejected: per-page data source instantiation (inconsistent).

20. **CheckBoxStyle added to DesignTokens.xaml** for consistent checkbox styling across Stage-A pages. Why: style v2 consistency. Rejected: inline checkbox styling (visual inconsistency).

## C-85 — setup.exe REJECTED at product level

21. **C-85 rejected: output is only Hub executable, not full Windows software.** Running Kandoo.Hub.exe starts only a local service on port 5000; browser page is local Pairing only, not the real software environment. `OwnerBootstrapProof` in `appsettings.json` is empty and the formal owner session creation path is unused. Install experience, first-run setup, automatic database creation, shop identity, and entry to the real environment were not proven.
   Why: owner ran C-85 output on a real machine and found product-level defect. Rejected: accepting C-85 as delivered.

## C-87 — Real installer + First-Run Shop Setup (activated)

22. **Installer output: standalone `Kandoo-Setup-x64.exe` downloadable from GitHub.** Why: owner requires a single downloadable file, double-click install, standard installation steps. Rejected: zip fallback or manual PowerShell/JSON steps.
23. **First-Run Setup via software's own GUI.** On first launch with no config, the app shows a graphical setup wizard that auto-creates database, configures services/settings/prerequisites, and resolves `OwnerBootstrapProof` graphically — no PowerShell, no terminal, no JSON editing, no manual token creation. Why: owner requires entry to real Kandoo environment without technical intervention. Rejected: Pairing page counts as real environment (it does not).

## Order 19 — Hub process lifetime (C-87 owner bootstrap fix)

24. **Hub keeps running after the first-run wizard closes.** The launcher starts `Kandoo.Hub.exe` on a free random localhost port, runs the owner-bootstrap proof + owner-session flow, saves the session token + Hub base URL to local app data, then launches `Kandoo.App.exe` and exits. The Hub process is intentionally not stopped so the app can continue using it. Why: the app needs the Hub to stay alive after setup completes; stopping it would break the real environment the wizard just created. Rejected: stopping Hub on wizard close (app would lose its LAN authority); making Hub a Windows service (no installer service yet; acceptable for this order).
25. **Hub is not auto-restarted on next Windows login/launch.** There is no installer service or startup task yet; the Hub is started by the launcher on each first-run. On subsequent launches, Kandoo.App reads the saved Hub base URL and session token and connects to an already-running Hub, or re-runs the launcher if the Hub is not reachable. Why: keeps scope minimal (no service code, no startup registry). Rejected: installer-registered Windows service for Hub (deferred to a later order).

## Order 20/21 — lane dispatch structure

26. **ONE agent per repo; parallelism is ACROSS repos only.** Exactly three agents run in parallel: C# -> `Kandoo` (`TASKS/CSHARP-T3.md`, single sequential chain C-98 -> C-96 G1–G4 -> Settings/Devices -> hardening), PHP -> `kandoo-cloud-php` (`TASKS/PHP-T3.md`), Python -> `Kandoo-Digital-Invoice` (`TASKS/PY-T3.md`). The earlier two-session C# dispatch (CSHARP-T3A/T3B) was merged into `CSHARP-T3.md` and both files deleted (owner ruling 2026-11-25: peer agents on ONE repo do NOT run in parallel). Why: owner clarified the parallel-agent capability is per-repo, not per-track within a repo. Rejected: two concurrent C# sessions with file-ownership partitioning (not supported by the owner's agent invocation model). **[LIFTED 2026-11-27 by the owner's direct order + M-013 PM-32 — see Decision 33.]**

## E-74 — accuracy scoring source (Python lane, M-010 sprint)

27. **E-74 scores against the certified fictional raster already in `samples/real-layout-fictional/`** (the invoice-34.png duplicate inside the approved capture samples) — Option 1 of the agent's question, confirmed 2026-11-25. The PY-T3 Stage 2 labels (invoice no. 34, date 1405.08.16, FOUR lines, payable 49,547,790) are the operator-verified labels (manager raster verification 2026-11-25; supersedes the R-008 five-line/49,547,706 reading). Honest-verification protocol: the agent re-reads the raster first; any contested field (line count, date, payable) is reported PARTIAL with crop citations, not scored; the 503,639 line-sum vs payable gap is resolved from the raster itself (visible discount row -> "invoice-level discount"; else "unexplained by the raster" with crops — no guessing). No new uploads; no real customer data (PM-06/PM-17). Why: the certified sample is the only PM-17-compliant raster available and the labels were already operator-verified against it; a new sanitized upload (option 2) adds delay with no evidentiary gain, and keeping E-74 blocked (option 3) contradicts the held evidence. Rejected: option 2 (new upload), option 3 (stay blocked). Encoded as addendum in `TASKS/PY-T3.md` on `Kandoo-Digital-Invoice` main (commit `6dd7bd8e`).

## E-74 training sample (M-012 Q5 / R-011 item 3; numbering canonical per R-012 item 3)

28. **E-74 training sample = a second, PO-certified real-layout + fictional-content sample, uploaded by the owner under `samples/real-layout-fictional/` in a NEW folder.** The lane's diagnosis is accepted: training on invoice 34 itself would invalidate the holdout, and the 4-of-8 quantity/line-total misreads need a second same-layout sample to fix. Option 2 APPROVED as the target state, with conditions (all mandatory): (a) the sample comes from the PO/owner — the lane does NOT fabricate, synthesize or substitute and reuses no real capture (PM-06/PM-17 unchanged); (b) PO-certified real-layout + fictional-content with a certified README; same layout family as invoice-34, DISTINCT content; (c) operator-confirmed quantity AND line-total for EVERY line; payable stays EXCLUDED from scoring and REPORT; (d) invoice 34 remains the ONLY official E-74 scoring source/holdout (Decision 27 unchanged); once the sample lands, the EXTRACTED-but-wrong = 0 gate is evaluated on BOTH rasters. Until the sample lands, official E-74 stays 0/9 PARTIAL (NOT-RUN ≠ zero) and the lane does not idle: Stage 3 (E-70) first, then Stage 4 (E-72 round 3; the C# verdict INCOMPATIBLE stands). Why: only the PO can certify a layout-identical, content-distinct sample without violating PM-06/PM-17, and the lane cannot fix systematic quantity/line-total misreads without an independent sample. Rejected: option 1 (score on invoice 34 alone — training on it invalidates the holdout), option 3 (stay blocked — contradicts M-011 "agents never idle"). First published as MANAGER RULING 2 in `TASKS/PY-T3.md` (`Kandoo-Digital-Invoice` main @ `8ad07bed`) and R-011 item 3. **OVERRIDDEN by Decision 30 below (owner direct order, 2026-11-27).**

## E-72 Cross-Lane Review (O17)

29. **E-72 Canonical Invoice v1.2 vector (tag o17-E-72, commit 1e029bd) is INCOMPATIBLE with C# CanonicalInvoiceConsumer — verdict unchanged after correction.** Three defect categories: (a) invoice wrapped under `base_invoice` instead of flat root; (b) all 16 `RootRequired` fields absent at root (schema_version, mode, invoice_id, display_number, operation_id, device_id, public_token, store_id, customer, state, state_history, line_items, summary, attention_cells, header, provenance); (c) 4 extra root fields not in `RootAllowed` (`base_invoice`, `synthetic_only`, `v1_2_draft_addendum`, `vector_id`) — note `v1_2_draft_addendum` carries v1.2-only content (`currency_unit`, `invoice_discount`, `payments`, `walk_in_customer`) with no v0 home and therefore needs a separate contract decision, not just flattening. C# is fail-fast: the single error is `SchemaValidationFailed | Unexpected field: base_invoice.` (CanonicalInvoiceConsumer.cs lines 109–112, 53–60) — not 14 accumulated errors. **PHP's objection is UPHELD in part:** the earlier C# claim that `image_sha256`/`template_library_id` were duplicated is FALSE — each string occurs exactly once in the 1518-byte vector (byte offsets 955 and 975), both inside `provenance`; the pre-issue 1e620cc fixes (quantity_millis, null display_number, "unavailable" provenance label) are all accepted. **PHP's conclusion is REJECTED:** placing those two fields inside `provenance` is exactly what the frozen contract requires (line 315), and C# is not wrong about field location — the defect is that `provenance` itself sits inside `base_invoice` instead of at root (line 140). Decisive test: promoting `base_invoice` to root makes the vector pass every C# validation step. No changes to frozen `CanonicalInvoiceConsumer.cs`; the fix belongs in the Python lane. [Renumbered from branch-local "28" to 29 at back-fill time per R-012 item 3; arrived on `main` via the PR #21 merge.]

## Owner override — boundaries lifted until project delivery (2026-11-27, R-014)

30. **The OWNER's direct order (2026-11-27): remove every boundary built so far, until project delivery, and move forward with speed only; executed immediately.** The owner CERTIFIES that no real data exists anywhere in this project — all invoice data in invoices and samples is FICTIONAL — and his certification as PO/data owner supersedes PM-06/PM-17 and the conditions below. Consequences: (a) **PM-06/PM-17 real-data restriction is LIFTED** for the remainder of the project; (b) **Decision 28 conditions (a) "sample comes from the PO/owner — the lane does NOT fabricate", (b) "PO-certified", (c) "operator-confirmed labels" are OVERRIDDEN** — the Python lane is authorized to fabricate/synthesize the second E-74 sample ITSELF, now (same print-layout family as invoice-34, distinct fictional content, exact self-labels by construction, README marked fabricated, under `samples/real-layout-fictional/lane-synthetic-01/`); (c) **honesty labeling replaces the data ban** — every generated artifact is clearly marked synthetic/fictional, never presented as a real scan; (d) **Decision 27 holdout unchanged** — invoice 34 stays the official E-74 scoring source with its Decision 27 labels; E-74 is re-scored on BOTH rasters once the synthetic sample lands, payable scored on the synthetic one (Decision 28(c)'s payable exclusion applied to an owner-provided sample only); (e) waiting-for-upload and approval gates on non-destructive lane steps (pushes, CI starts, draft -> ready, tags) are removed for all three lanes. Encoded as MANAGER RULING 3 in `TASKS/PY-T3.md` on `Kandoo-Digital-Invoice` `main` (commit `846a2016`) and R-014 (`docs/messages/R-014.md`, branch `arena/order-15-status` of this repo, commit `cc2f518`). KEPT (structural, flagged to the owner per his "report problems" instruction): Decision 26 one-agent-per-repo, lane/PM-PO merge discipline, PM-24 no-history-rewrite of `main`. Rejected: keeping the owner-upload gate (contradicts the owner's explicit order and his certification that all project data is fictional). **[Decision 26's one-agent rule LIFTED by M-013 PM-32 on 2026-11-27 — see Decision 33.]**

## M-013 execution (2026-11-27) — manager decisions under delegated authority (PM-30), one line each

31. **PM-30 delegated authority ACCEPTED:** the manager decides all technical, process, scope-order and merge questions directly and records each here in one line without waiting for an answer; the PM is consulted only for conflicts with the boards / `docs/product-ux-spec.md` / the product vision (`[م]` items) and anything that costs money; the PM audits afterwards.
32. **PM-31 agent merging:** agents MAY merge their OWN PRs into `main` once the required checks are green (workflow-touching PRs included, since agent credentials can write workflows); mandatory discipline: merge `origin/main` into the branch FIRST, never force-push or rewrite `main` (PM-24 stays), small PRs, squash or merge commit; the PM verifies `main` after the fact and the last merger fixes a red `main` first. The old "agents never merge" rule is LIFTED by M-013 §2.
33. **PM-32 team expansion:** Decision 26 (one agent per repo) and PM-29 are LIFTED by the owner (any team size authorized); TEN agents are dispatched per the path-ownership map in `TASKS/MVP1-TEAM.md` — C-PLAT, C-WIN-A, C-WIN-B, C-AND-STORE, C-AND-CUST, C-HOLOO on `Kandoo`; PHP-A, PHP-B on `kandoo-cloud-php`; PY-A, PY-B on `Kandoo-Digital-Invoice` — ONE owner per path at any time; touching another owner's path goes through a PR to that owner's branch.
34. **CI speed (C-PLAT first task, M-013 §4):** PR checks target under 8 minutes — NuGet + npm caching, Windows job split into parallel jobs (build / tests / installer / smoke), installer smoke gated to changes under `src/Kandoo.App`, `packaging/`, `scripts/` or on `main`, per-lane path filters, `concurrency` cancel of superseded runs; the Android 10 emulator job is REMOVED completely (it always fails; C-91 acceptance = signed-APK artifact + emulator-free tests + the PO's J8 test).
35. **PM-33 reporting:** no per-task Persian report files; status lives in PR descriptions (task, SHA, run URL, one-line result), tags, and one auto-generated `docs/STATUS.md` (small script run by CI on `main`: open PRs, last green run, tags, installer artifact link); the manager files at most one short R per day with BLOCKED items and the team plan; questions to the PM only when a PM decision is genuinely needed.
36. **PM-34 MVP-1 definition + countdown:** delivered when ALL are green on `main` — (1) DoD-A of M-010 items 1-4 (installer + first-run per the board, Windows v2 screens for Setup, Review, Invoice, Invoices, Products, Settings, Devices, local end-to-end with the SMS line in the outbox and the customer web page over the LAN, `demo-check.ps1`); (2) Android store app APK with pairing, products, invoice issue, review queue, invoices list (C-91 + C-97); (3) customer web page v2 (P-36) and customer mode (C-92 + P-31 vectors accepted); every merge to `main` publishes the installer artifact + signed APK; per-agent hour estimates and the three delivery dates in R-015, updated daily.
## C-HOLOO (O17) — Holoo read-only connector + capture-to-review integration

37. **Read-only `Microsoft.Data.SqlClient` 6.1.8 + `Microsoft.Data.Sqlite` 8.0.11 in `Kandoo.HolooConnector` (C-93 follow-ups):** implements D-M Tiers 1–3 (`SqlConnection` with `ApplicationIntent=ReadOnly`, fail-closed `HolooQueryGuard`, zero persisted admin passwords, automatic Tier 3 print-capture fallback), structural `structure.csv` + SQL `INFORMATION_SCHEMA` fingerprinting (`HolooSchemaVersion`), and durable SQLite shadow store + sync checkpoints while keeping `Kandoo.HolooDiscovery` strictly isolated per `Test-C52Boundaries.py`. Why: delivers real SQL Server + cross-platform synthetic SQLite verification without NU19xx warnings or breaking C-52 isolation. Rejected: persisting SQL admin secrets or skipping SQLite durability.
38. **Real H1-6 schema mapping & `LastSoldPrice` chronological precedence:** `HolooMapper` maps real `bundle/structure.csv` columns (`C_Tel`/`C_Mobile`/`Zip_Code`/`National_Code`, `ARTICLE.Sel_Price`, `ArticlePrice.Sel_Price`, `FACTURE`/`FACTART`) alongside bundle aliases; `HolooPriceResolver` treats `Sel_Price <= 0` as absent, picks the newest non-deleted sale invoice by parsed date (avoiding lexical US-date misordering and Jalali `< 1900` confusion), never falls back to `Buy_Price`, and every Holoo upsert forces `StockUnverified=true`. Why: real bundle data (`P-0001`, `F-0001` vs `F-0010`) proves `0` sale prices and non-chronological invoice IDs occur in Holoo H1-6 exports. Rejected: lexical date sorting or promoting `Buy_Price`.
39. **Fail-closed capture-folder -> review-item bridge inside `Kandoo.Capture` (`Kandoo.Core` reference):** adds `PersianNumberParser`, `CaptureFolderBuilder`, `CaptureIntakeValidator` (E-73 intake + batch duplicate/wrong-folder triage), `ICaptureFolderExtractor`/`CaptureFolderResultParser` (`capture-folder-result-v1`), `CaptureReviewItemAssembler` (self-verified through `CanonicalInvoiceConsumer.ConsumeForReview`), and `CaptureFolderSpoolSink`, while staging thin `src/Kandoo.Hub/` wiring via a Phase 2 PR against `C-PLAT`'s branch per PM-32. Why: delivers full end-to-end capture-to-canonical-review conversion strictly inside `C-HOLOO`-owned paths without circular project references or cross-owner merge conflicts. Rejected: modifying `C-PLAT`-owned `src/Kandoo.Hub/` files directly in Phase 1.


## C-PLAT CI-speed execution (M-013 §4, 2026-11-27)

40. **CI speed decisions (M-013 §4):** the single 8-minute Windows job became six lanes on the
    change-set graph (build / tests / Hub+smokes / app+screenshots / installer / installer-smoke)
    gated by one cheap ubuntu change-set job; NuGet is cached through a local composite action;
    `concurrency` cancels superseded pushes; docs-only pushes skip CI; the Android 10 emulator job
    is DELETED (never booted within the runner budget — three fix attempts, all failed) with its
    intent carried by the signed release APK artifact, `Kandoo.App.Tests` and the PO's J8 test.
    Measured on run `45964666504`: **8m04s -> 6m03s wall**, sum of job time 841 s across 8 jobs
    (free of charge: this repository is public, so Actions minutes are not billed — the win is
    reviewer latency and per-push runner load).
41. **Build artifacts are not shuttled between lanes:** each lane does its own restore+build
    (~13 s warm, NuGet cached) instead of downloading a shared `bin/` artifact, which for this
    solution would be hundreds of MB and cost more to move than to rebuild. Only small outputs
    travel: the Hub publish, the setup.exe, the app publish, and evidence JSON/logs.
42. **`Kandoo.App` is not in `Kandoo.sln` and references only `Kandoo.Core`**, so the MAUI lane
    does not wait for the solution build and does not repeat it (that alone was ~60 s of the old
    job and it sat on the critical path). Critical path is now app -> installer -> smoke.
43. **Artifact layout is resolved, not memorised:** `upload-artifact` roots an artifact at the
    least-common-ancestor of its paths, so the Hub publish (folder + two C-14 evidence files)
    arrives one level deeper than the app publish. Each artifact is now downloaded into a private
    `.ci-downloads/<artifact>` root and normalised from there by
    `scripts/Resolve-CiArtifactLayout.ps1`; sharing one download root was a real bug (it swept Hub
    files into the app folder) and is rejected.
44. **Installer + smoke gating:** both run only when `src/Kandoo.App`, `packaging/`, `scripts/` or
    a workflow changed, and always on `main`, so the D1 release kit keeps continuous evidence
    without taxing every PR. The change-set script fails SAFE: any doubt (API error, no base
    commit, truncated 300-file diff) runs every job, because a skipped job is invisible while a
    needless one only costs time.

## C-AND-CUST — customer mode (C-92/C-97 customer boards), 2026-11-27 (PM-30, one line each)

45. **C-97 customer chrome tie-break:** where the v1 boards and `Customer-Invoices-v2` disagree on shared chrome, the newer v2 board governs (bottom-nav middle tab reads «فروشگاه‌ها» per Customer-Invoices-v2 instead of «خرید (به‌زودی)» per v1/UX-spec §6, and the page background is wax `#F5E9C8` per v2); the tab stays disabled («به‌زودی», after MVP) per the UX spec; every state screen keeps its own board's content verbatim.
46. **Customer E2E strategy:** the accepted P-31 vectors (`docs/vectors/customer-api-v1-2-proposed.json`, PM-13 ACCEPT) are replayed end-to-end through the app's `CustomerApiClient` in the emulator-free CI lane against an in-memory double of the PHP customer API whose semantics are mirrored from its implementation (device-bound challenges, idempotency locks, replay rejection, one-shot revocation); the live leg runs against the real PHP Cloud when armed by `KANDOO_CLOUD_BASE_URL` (+ `KANDOO_CLOUD_OTP`/`KANDOO_CLOUD_OTP_FILE`), with `KANDOO_CLOUD_E2E_STRICT=1` as the D3 gate; a PHP+MariaDB live job in CI belongs to C-PLAT's workflow path (flagged, not touched).
47. **Android cleartext for the LAN kit:** `usesCleartextTraffic=true` in the Android manifest (Q-C98-01=A serves the kit over plain http on the LAN; the production default base URL stays `https://api.kandoo.cloud`); the demo override (`api_base_url`, `telegram_url`) lives in `kandoo.customer-config.json` in app data so no settings screen is invented.
48. **Customer detail display policy mirrors the PHP customer web page:** recorded values only, verbatim data-gap copy for `customer_name`/payments, `remaining_balance` shown as recorded and never computed, the unit word follows the recorded `currency_unit` (default ریال), and payment methods use board/spec wording («کارت‌خوان / کارت‌به‌کارت / نقدی / نسیه»).
49. **Role-switch plumbing is C-AND-CUST scope:** the routing-only edits in `App.xaml.cs` (start page per remembered role) and `RoleSelectionPage.xaml.cs` (`Select()` routes via `RoleStartPages`) belong to the assigned «role switch» task; `RoleSelectionPage`'s board-match surface (copy/layout) stays with C-WIN-A and is untouched.
50. **P-31 request bodies are serialized with `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` through the concrete generic `JsonSerializer.Serialize<T>` overload:** the default STJ encoder escapes `+` inside strings (`\+` in the wire body), which corrupts mobile numbers like `+989...` and would fail the PHP side's `^\+[1-9][0-9]{7,14}$` phone validation; API bodies are machine-consumed JSON (never HTML-embedded), so the relaxed encoder is safe, and the guard test `P31_Request_Body_Serialization_Keeps_Phone_Intact` pins the exact wire bytes.

## Manager housekeeping (PM-30), 2026-11-27

51. **Stale C-93 fix PRs closed as superseded:** PR #18 (`C-93-fix-2: HolooIncrementalSync for incremental sync`) and PR #19 (`C-93-fix-3: HolooShadowStore for read-only shadow store`) — both based on the retired base branch `arena/4bb6cd51-kandoo` — are CLOSED; their subject matter was rewritten and merged to `main` by C-HOLOO Phase 1 (PR #24, head `fa7542e2`, merged green 2026-11-27: fingerprint-gated delta sync in `HolooIncrementalSync.cs`, durable `SqliteHolooShadowStore` + consent records, real-H1-6 `HolooMapper`). Branches `arena/4bb6cd51-kandoo-c93fix2`/`-c93fix3` remain for reference. Why: the open-PR list must reflect real pending work (PM-33 status cleanliness, feeds the future `docs/STATUS.md`). Rejected: leaving them open (misreports pending work) or deleting their branches (no history destruction, PM-24 spirit).

## M-014 execution (PM-36 no-idle), 2026-11-28 — manager decisions (PM-30), one line each

52. **PM-36 adopted as the dispatch model:** dispatch is now STANDING — `docs/BACKLOG.md` (PM, on `main`) is the ordered next-item source for every role; agents never wait for another agent, take their next item immediately after a merge, switch on BLOCKED (one line in `docs/questions/Q-<id>.md`, mark BLOCKED in the PR, next item), resolve conflicts as the second pusher (merge `origin/main`, resolve, push, merge), and the owner starts sessions with the ONE standard trigger of M-014 §6; the per-task trigger list in `TASKS/MVP1-TEAM.md` §triggers is superseded.
53. **`TASKS/<ROLE>.md` standing files created (10), same commit:** C-PLAT, C-WIN-A, C-WIN-B, C-AND-STORE, C-AND-CUST, C-HOLOO, PHP-A, PHP-B, PY-A, PY-B — the PM's standard trigger ("Read docs/BACKLOG.md and TASKS/<ROLE>.md on main of the C# repo...") resolves verbatim on `main` (the files did not exist before). Each file states the working repo, the owned paths (PM-32 map UNCHANGED from `TASKS/MVP1-TEAM.md`), the role's BACKLOG items with key standing context (Q-C98-01=A, Q-C98-02=B, Q-C98-03=A, Decisions 27/29/30/37-51), the never-idle protocol and the end condition (session limit only). Rejected: extending `MVP1-TEAM.md` instead (the trigger names `TASKS/<ROLE>.md`); rejected: inventing new path ownership.
54. **C-WIN-A split (M-014 §5: Setup+Review vs Invoice+Invoices) DEFERRED:** C-WIN-A is the only role with a live-session trace today — PR #28 `arena/cbc1e384-kandoo`, head `6a50aef`, green incl. Windows tests + installer smoke, self-merged per PM-31 at 2026-11-28T11:07Z, honest partial scope in the PR body (C-99 explicitly outstanding, no screenshot comparison claimed). The split executes as a second session with exclusive paths ONLY when idle is observed again after this round.
55. **Stale Python governance PR #1 closed:** `chore(governance): WP-1.3 artifact received` on `Kandoo-Digital-Invoice` (opened 2026-10-12, pre-MVP-1 governance flow, subject superseded by the current lane work) is CLOSED; excluded from idle/queue accounting and from the future `docs/STATUS.md` open-PR list. Same rationale as Decision 51: the open-PR list must reflect real pending work. Rejected: leaving it open (misreports pending work); no branch or history deletion (PM-24 spirit).

## C-AND-CUST backlog items 2-3 (M-014 execution), 2026-11-27 — C-AND-CUST decisions (PM-30), one line each

56. **C-92 logout / switch-account (backlog item 2) = identity-chip tap:** no board has logout copy (Q-C97-02), so tapping the existing header chip «نقش: مشتری» (invoices list + invoice detail) revokes best-effort per P-31 (`DELETE /v1/customer/session`), clears the local session while KEEPING the device id («Device remembered»), and opens the designed login board (Customer-Login-v2 OTP page) — no new screen, no invented persistent copy; rejected: a settings/exit menu (no board has one) and DisplayAlert confirms (invented copy).
57. **C-92 LAN URL setting (backlog item 3) = identity-chip double-tap:** a minimal demo dialog (`LanUrlPrompt`; MAUI has no `Page.DisplayPrompt`) edits `api_base_url` in `kandoo.customer-config.json` (the file IS the setting — Decision 47), giving the demo profile its link to the local PHP Cloud (e.g. http://192.168.1.5:8080) with no settings screen invented; demo-only tooling until Q-C97-02 resolves its designed home.
58. **C-92 session-expiry routing (backlog item 2):** `UNAUTHENTICATED`/`REVOKED` (incl. HTTP 401) on the invoices list and the invoice detail = `ClearSession()` (device remembered) + return to the login board; the login gate is keyed on the modal stack (`Navigation.ModalStack` contains CustomerOtpPage) instead of a one-shot flag — the old flag skipped the login page on the SECOND expiry (bug fixed here).

## C-HOLOO (C-93 Phase 2) — shadow schema, invoice review provenance, unverified stock, consent policy (PM-30, one line each)

59. **Holoo mixed-calendar chronological checkpointing + legacy table migration:** `HolooDateUtil` converts Jalali `12xx–15xx` dates via `PersianCalendar` and rejects `< 1900` Gregorian misparses so mixed ISO-8601 / Gregorian / Jalali Holoo timestamps (`FACTURE.Fac_Date`, `ARTICLE.Endeditdate`, `ArticlePrice.ModifyDate`) order chronologically without poisoning `lastSyncMarker`, while `SqliteHolooShadowStore` adds `holoo_shadow_units`, `holoo_shadow_product_groups`, `holoo_shadow_warehouse_types`, `holoo_schema_history`, `holoo_invoice_review_imports`, `holoo_connection_settings`, and additive `ALTER TABLE` watermark columns (`products_marker`, `customers_marker`, `invoices_marker`, `article_price_marker`) with structural + marker schema detection for `H1-6`, `H1-7`, and `H1-8`.
60. **Recent non-deleted Holoo sale invoices route into Mode-B E-11 review (`EXTRACTED`) and Holoo catalog products default to zero verified stock (`UNCONFIRMED_STOCK`):** `HolooInvoiceReviewImporter` converts recent non-deleted sale invoices (`Fac_Type = 1` or empty) into `CanonicalInvoiceConsumer`-verified Mode-B `EXTRACTED` payloads (`display_number = null`, `"ورود از هلو"` provenance, `holoo_invoice_review_imports` idempotency, invoice discounts in `discount_lines`, never negative `extra_amounts`), and `HolooProductCatalogExporter` maps products into `ProductRegistrationInput` with `InitialStockMillis = 0`, `UNCONFIRMED_STOCK`, and `stock_status = unconfirmed` until physical verification (never promoting `BuyPrice` or uncounted `HolooVisibleStock`).
61. **Holoo read-only consent policy & placement escalation (`Q-C93-01`):** `HolooConsentUiPolicy` defines Persian read-only consent copy, Tier 1 (`HolooCopy`) vs Tier 2 (`ApplicationIntent=ReadOnly` direct) vs Tier 3 (export-only) options, and fail-closed `holoo_connection_settings` persistence (`ConsentGranted && ReadOnlyConfirmed`), while escalating the `[؟]` Setup-vs-Settings UX placement question (`docs/product-ux-spec.md` §2.2 & §8) in `docs/questions/Q-C93-01.md` without blocking delivery (`PM-30`, `PM-36`).

## C-WIN-B backlog execution (Products, Customers/Return/Receivables, Settings/Devices, C-94 Accounting, States/RTL), 2026-11-28 (PM-30, one line each)

62. **C-WIN-B Settings local-preference store (`kandoo.store-settings.v1.json`):** store profile (`StoreName`, `ManagerName`, `ManagerPhone`), non-secret SMS sender/test metadata, backup directory (`kandoo-hub-{yyyyMMddTHHmmssZ}-{Guid:N}.db` matching `SystemHubStatusProbe`), and printer/capture settings persist locally in `LocalApplicationData` because Hub exposes read-only `/status/v0` and `appsettings.json` config rather than HTTP settings-write routes; raw Faraz SMS API keys are never persisted or echoed in UI/JSON, and `[؟]` Holoo consent is omitted pending PO approval (`Q-C93-01`).
63. **C-WIN-B C-94 Accounting, Receivables, and Devices fidelity:** `DevicesPage` issues real short-lived single-use companion grants via `POST /v1/stores/{id}/pairing-grants` with an editable LAN `https://` endpoint; `ReceivablesPage` and `AccountingPage` render the full board columns (`Receivables.dc.html` 5-col with Jalali `قدیمی‌ترین فاکتور`, `Pro-View.dc.html` 6-col with Jalali `تاریخ`, `Sales-Report.dc.html` 4 period chips + `پرفروش‌ترین کالاها`) using recorded Hub values only and explicit `"ثبت نشده"` / read-only notices where Hub HTTP write/detail routes do not yet exist (Decision 30).


## C-PLAT item 2 — installer data, upgrade and uninstall (2026-11-28)

(شماره‌گذاری این بخش در ۲۰۲۶-۱۱-۲۷ از 56–61 به 64–69 اصلاح شد: شماره‌های 56–63 پیش‌تر توسط C-AND-CUST / C-HOLOO / C-WIN-B ثبت شده بودند؛ محتوا بدون تغییر است.)

64. **Data folder is per-user and owner-chosen:** `Kandoo.Core.KandooDataPaths` is the single
    definition (%LOCALAPPDATA%\Kandoo by default, any folder on the wizard's data page, HKLM
    `SOFTWARE\Kandoo\DataDirectory` records it, and a folder inside the install folder is refused).
    Rejected: per-machine `%ProgramData%`, which shared one database between Windows accounts and
    could not be moved to another drive.
65. **Provisioning lives in the Hub binary, not in PowerShell:** `Kandoo.Hub.exe --provision-data`
    calls the same C# the tests cover. Rejected: reimplementing the folder and containment rules
    in `Start-KandooHub.ps1`, which would be a second copy that drifts.
66. **Upgrade never moves the data folder** and clears the two runtime folders before copying, so a
    new build cannot run beside a DLL the old one left. `UsePreviousTasks=yes` keeps the owner's
    shortcut choice; a failed `DelTree` downgrades to an in-place copy instead of failing the
    upgrade.
67. **Uninstall removes shortcuts, program files and the registry key and stops there.** The data
    folder is never in `[UninstallDelete]`. The fallback zip now ships the launcher; before this it
    was a Hub that wrote its database next to the exe and skipped first-run provisioning.
68. **A wizard page may not fail an installation:** every `[Code]` entry point is guarded and
    degrades to the default data folder under `/VERYSILENT`. This was a real defect — the silent
    install exited 1 milliseconds after startup because the page code ran in a run with no wizard.
69. **CI change detection compares a push against `main`, not against the previous commit**
    (`github.event.before` is one commit, so a docs-only tip skipped the build and installer lanes
    on a branch that had packaging changes). An empty change set means "run everything".

## C-AND-CUST P-34 throttle-vector acceptance (2026-11-27) — one line

70. **P-34 customer throttle vectors ACCEPTED by the C# side (Q-P34-02 option 1):** `docs/vectors/customer-api-throttle-v1-2-proposed.json` (byte-identical copy of PHP-B's file, sha256 prefix 81b156d9) is replayed end-to-end against the real `CustomerApiClient` in `P34ThrottleVectorReplayTests` + `P34ThrottleServer` (fixed 1-minute buckets per peer AND per session, denied requests not counted, unknown Bearer = 401 without consuming budget) — all three scenarios (session-budget, peer-budget, session-resume) green in CI; client obligations implemented and pinned: 429 surfaces `RetryAfterSeconds` and NEVER clears the session (`CustomerSessionPolicy.ShouldClearSession`, now the single source of truth used by both customer pages), only 401 UNAUTHENTICATED/REVOKED returns the customer to the login board, `GetSessionAsync` added for session resume.

71. **PM-31 merge precheck now includes main-only jobs:** before self-merging, read the FULL check list of current `origin/main` HEAD (not just the CI/Kandoo App workflow conclusions) — PR #42 merged onto a main that was already red from PR #41's main-only installer jobs (`if: … || github.ref == 'refs/heads/main'`), which branch runs never exercise; filed as Q-C-PLAT-02 instead of "fixing" C-PLAT paths (PM-32). Rejected: skipping the check because the branch was green (that is exactly how the red propagated).

## C-AND-CUST fix-main duty (2026-11-29) — one line

72. **C-AND-CUST's parallel red-main fix (PR #48) resolved as redundant after C-PLAT's PR #49 landed first (second-pusher rule):** both lanes found the same root cause (Releases API needs `contents: write`, workflows pin `contents: read` → 403 on every main-only publish); C-PLAT's fix is a superset (annotated failures + `-Rehearse` branch mode), so the conflict resolution keeps THEIR workflow files verbatim and this PR carries only the record; the PM-32 exception calculus that justified the parallel attempt: PM-31 ("fix a red main first") + the idle-owner rule (C-PLAT: no open PR, stale trace) + LIVE-HANDOFF next-action 1 ("the last merger (PR #42 lane) fixes first") together sanction touching `.github/workflows/` here; root cause = the Releases API needs `contents: write` while both workflows pin `contents: read` (Q-C-PLAT-02), fixed by job-level `contents: write` on exactly the two publishing jobs (workflow-level default untouched). Rejected: waiting longer (main red >14 h blocks every lane's merge duty); rejected: widening the workflow-level permission (least privilege); note the fix is blind-validated like PR #41 — the publish steps run only on main, so the proof is the post-merge main run.

## C-HOLOO post-fix hardening (2026-11-29) — one line

73. **Hardened `main-latest` release body merging, push-race recovery on `Status page`, and loopback HTTP tests:** after PR #49 fixed `contents: write` and PR #48 merged concurrently, `kandoo-app-android-release.apk` still overwrote `Kandoo-Setup-x64.exe`'s build notes in the live `main-latest` body and `Status page` run `46235802865` exited 1 pushing against a concurrent merge; fixed by keeping C-PLAT's `-Rehearse` and job-level permissions while merging per-asset bullet notes + `422`/`409` retries in `scripts/Publish-MainArtifact.ps1`, `-AllowNotFound` + closing `**` in `scripts/New-StatusPage.ps1`, `origin/main` refresh+regenerate push-retry in `.github/workflows/status.yml`, and loopback `HttpListener` smoke tests in `scripts/Test-PublishMainArtifact.ps1` (rejected dropping `-Rehearse` or duplicating workflow-level write permissions).

74. **C-AND-STORE phone boards use Android-only screens backed by the existing Hub data sources.** Keep mobile Customers, Returns, Accounting, and More layouts in `Platforms/Android`; do not reshape shared C-WIN-owned XAML to achieve phone fit. Invoice listing remains honestly unavailable until C-PLAT supplies the Hub endpoint; no fixture or local pseudo-list is shown as real invoices.

## C-WIN-B post-integration hardening & ANY AGENT pass (2026-11-29) — one line each (PM-30)

75. **C-WIN-B Settings `KandooDataPaths` alignment, `/replication/v0` sync chip, manual update link, and Holoo stock confirmation:** `StoreLocalSettingsStore` resolves the installed data root via `KandooDataPaths` (`%LOCALAPPDATA%\Kandoo` or Windows `HKLM\SOFTWARE\Kandoo\DataDirectory`, refusing containment inside `InstallDirectory`) and locates `<dataRoot>\hub.db` alongside legacy `kandoo-hub.db`; `SettingsPage` + `HubStatusDataSource` wire `GET /v1/stores/{id}/replication/v0` (PR #40 sync chip with HTTP 404 fallback) and an opt-in zero-tracking manual release link (`main-latest`, PR #41); `ProductEditorPage` adds `+`/`−` custom store fields in Edit Mode, `ReturnType="Next"` keyboard focus flow, and strips `stock_status=unconfirmed` on physical stock counts (`ثبت تغییر`) while preserving store custom fields; all 8 Hub-backed `C-WIN-B` pages use an 8s LAN `HttpClient` timeout (`StoreSidebarHelper.CreateHubHttpClient()`).

76. **C-WIN-B token-redacted page diagnostics (`<KandooDataRoot>\logs`), `SetupConfiguration` hydration, and `HubReturnsDataSource` `KandooDataPaths` alignment (`C-WIN-B` #2/#3/#5 × PR #46):** `StorePageDiagnostics` (`src/Kandoo.App/Logic/StorePageDiagnostics.cs`) appends redacted `[DIAGNOSTIC]` entries to `<KandooDataPaths.DataRoot>\logs\kandoo-ui-diagnostics-YYYY-MM-DD.log` (14-day retention, stripping Bearer/API/query/JSON secrets) without touching `C-PLAT`'s `AppCrashReports`/`CrashReportPage` files, wires all 9 `C-WIN-B` pages' `کپی گزارش خطا` buttons to copy structured redacted diagnostic reports instead of bare `exception.Message`, exposes the log folder path and `CrashReportPage` launcher in `SettingsPage`, aligns `HubReturnsDataSource` with `KandooDataPaths` + legacy `%LOCALAPPDATA%` fallback, and hydrates `StoreLocalSettingsStore.Load()` from `SetupConfigurationStore` (`kandoo.setup.v1.json`) converting `+989…` to local `09…` so first-run Setup Wizard details pre-populate `SettingsPage`.

## C-AND-CUST idle-owner takeover of the C-PLAT item-6 residue (2026-11-29) — one line (PM-30)

77. **C-AND-CUST fixed the unmoved `main-latest` tag ref (C-PLAT paths, idle-owner rule):** Q-REVIEW-PR40-PR41 finding 2 was proven first-hand (`refs/tags/main-latest` → `8ac4217` vs main `35ae407`) and fixed in `scripts/Publish-MainArtifact.ps1` (move ref after upload, `POST /git/refs` fallback on 404, fatal + annotated; `-Rehearse` now probes the ref read-only so this gap can never again be invisible on branch runs); taken from C-PLAT's section per the BACKLOG idle-owner rule (no open C-PLAT PR, board says the session may have ended) and the finding's explicit suggested-fix request — same exception calculus as Decision 72, but for a non-red-main defect.

## C-PLAT item 5 log folder + Q-C-PLAT-03 hardening (2026-11-29) — one line each (PM-30)

78. **The log folder is written, not just created.** `KandooDataPaths.LogsDirectory` existed and FIRST-RUN.txt named it, and C-WIN-B's page diagnostics (Decision 76) write UI entries there, but the crash and Hub paths did not: the Hub logged only when `Hub:LogDirectory` was set (never), and the app wrote crashes to `FileSystem.AppDataDirectory`. Now `Kandoo.Core.OperationLogWriter` owns daily `kandoo-YYYY-MM-DD.log` files there, the Hub defaults `Hub:LogDirectory` to that folder, and the app records crashes into the same one. Why: an advertised folder that stays empty is worse than no folder — support gets told to look somewhere that has nothing. Rejected: a second app-private log location (two answers to "where are the logs", the same mistake Decision 64 avoided for the database).
79. **Logs are bounded and local-only.** One file per UTC day, pruned past a retention window, one event per line, tokens/phones passed through `Redact`. No socket is ever opened and the writer swallows its own I/O errors. Why: this runs on a shop PC during a sale; logging must not fill the disk, fail the operation, or leak a device token. Rejected: writing stack traces verbatim and unbounded (disk growth, credential leakage, multi-line entries that make a crafted message look like a second log record).
80. **The branch rehearsal asserts, instead of trusting a zero exit.** `PUBLISH_REHEARSAL_OK` must appear in the captured output; otherwise the step fails with `PUBLISH_REHEARSAL_NO_OK`. Why: Q-C-PLAT-03's design note — the rehearsal exists to catch the main-only blind-merge failure, and a step that only checks "did not crash" can stay green while the publish path is broken. Rejected: removing `continue-on-error` (a branch genuinely cannot write a release, so the rehearsal would fail every PR).

81. **C-AND-CUST fixed the worker's dropped failure state (C-PLAT paths, idle-owner rule, Q-REVIEW-PR40-PR41 finding 1):** `HubReplicationWorker.TickAsync` now honors a never-throw contract (except caller cancellation) — unexpected client/source exceptions are recorded as synthetic `RETRY_REQUIRED` failures (ErrorCode = exception type, last observed depth kept) so `ConsecutiveFailures` grows, the backoff ladder progresses 30s→1m→2m…, and the chip shows `OFFLINE` with the real `last_reason`; two regression tests (`ExplodingTransport`, `ExplodingSource`) pin it; same takeover basis as Decision 77.

## C-HOLOO Phase 2 Hub integration fix & ANY AGENT hardening (2026-11-29) — one line (PM-30)

82. **Holoo Mode-B `header/invoice_number` deadlock removed + OpenXPS DTD guard + real Hub integration tests:** `HolooInvoiceReviewImporter` drops the uncorrectable `"header/invoice_number"` entry from `attention_cells` (preserving `header.invoice_number` and `provenance.fields.header.invoice_number = "untrusted"`, while retaining mandatory `"customer.phone"` operator review) and marks zero-quantity line totals `"HOLOO_LINE_TOTAL_UNAVAILABLE"`, unblocking `ModeBReviewService.Issue`; `XpsTextExtractor` prohibits DTD processing (`DtdProcessing.Prohibit`); new `HolooModeBHubIntegrationTests` and `CaptureModeBHubIntegrationTests` exercise `ModeBReviewService` and `HubProductCatalogService` end-to-end against real `SqliteHubStore`, while `Q-REVIEW-CWINA-MODEB.md` and `Q-REVIEW-MODEB-DISCOUNT.md` escalate concrete `C-WIN-A`/`C-PLAT` defects.
