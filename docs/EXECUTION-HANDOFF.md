# LIVE OVERRIDE — 2026-12-23 ~15:55Z (M-049 delivery-verification round: Task 1 VERIFIED — C-AND-STORE made #177 green on head `c83d2f6a…`; Task 2 VERIFIED — C-PLAT opened #182 with the display-code resolve endpoint, all checks green; R-061 filed on `arena/order-15-status` (`80059bb2`); supersedes the 2026-12-23 ~13:35Z block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-23 ~13:35Z block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-055–R-061. Next answer file if a new trigger sentence arrives: **R-062** (R-061 is written on `arena/order-15-status`).

- **PO report received (chat, 2026-12-23)**: the agents have delivered. The manager verified BOTH M-049 deliveries live from GitHub (probes after the 14:21:44Z last PR update): PR states, the Task-1 fix commit's file list, the Task-2 file diffs, and every check run on both heads — the agents' reports were NOT taken on faith. Scope unchanged: M-049 two-task blob `bda0347c…` only; no new PM message processed this round.
- **Task 1 — C-AND-STORE on #177: VERIFIED, ACCEPTED (red → green).** Head `ef54b322…` → `c83d2f6ad0165ccb17713a4889d1623576bb8a00` on `arena/d5ea6cf9-kandoo` (fix commit authored 13:44:17Z, "fix(ci): map Android phone pairing screen in design evidence"); base `pm/po-fixed-content-column` @ `f16a48c7` (PR #175 draft) unchanged; `mergeable_state: clean` (was `unstable` at dispatch). Report per PM-33: body section "M-049 Task 1 — unblock #177" + ONE comment (issuecomment-7995824295, 14:14:09Z) — failing step `Test app logic`; first error line verbatim `Failed Kandoo.App.Tests.DesignEvidenceManifestTests.Every_shipped_screen_with_a_title_is_covered_or_explicitly_excluded [6 ms]`; diagnostic `shipped screens missing from the CI design-evidence map: PhonePairPage.xaml`; NOT-done stated. **Constraints verified from the commit itself**: exactly ONE file touched — `tools/ci/design-boards/screen_boards.py` (+5 lines, the Phone-Pair board mapping) — **no `src/` change, no assertion removed or weakened**. Manager check-run probe (23 runs): «App tests + Windows + Android» **SUCCESS** — run 51347134744, job 158632987113 (13:44:28→13:55:26Z), the exact job M-049 named; CI push run 51347134725 + CI pull_request run 51347120142 all green; 2× Stage-2 evidence captures skipped by design.
- **Task 2 — C-PLAT on #182: VERIFIED, ACCEPTED.** PR #182 opened 13:50:02Z, head `cae60a836cde1f79d7d52203577513ea535901cb` on `arena/c-plat/m049-display-code-grant`, base `main` @ `a67c63b2…`, 1 commit, 6 files (+359/−15), `mergeable_state: clean`, updated 14:21:44Z; PM-32 ownership respected (`src/Kandoo.Hub/HubAccessContracts.cs`, `HubApiContracts.cs`, `Program.cs`, `SqliteHubStore.Access.cs` + `tests/Kandoo.Hub.Tests/DisplayCodeGrantTests.cs` new + one PM-30 decision line #127 in `docs/decisions-made.md`). Route+contract reported: `POST /v1/pairing-grants/resolve` (unauthenticated like consume) → 200 `PAIRING_GRANT_RESOLVED` carrying the grant descriptor only; 400 `PAIRING_INVALID` / 409 `PAIRING_REPLAY_REJECTED` / 410 `PAIRING_EXPIRED` (+`REQUEST_NEW_GRANT` hint); consuming stays on the existing `POST /v1/pairing-grants/consume`, which now accepts the full nonce OR the typed display code as proof. **Security verified from the diffs**: `display_code_hash = SHA-256(normalized)` stored at issuance (`EnsureColumn` + index; pre-upgrade rows carry no hash and resolve to nothing — safe), fixed-time comparison (same helper as the nonce proof), the single-use atomic `UPDATE … WHERE consumed = 0` unchanged, the 5-minute expiry unchanged, the store binding unchanged, the nonce never stored or returned (tests assert no `nonce`/`proof`/`hash` property in the resolve answer) = exactly the QR grant's security. Tests: 5 in `DisplayCodeGrantTests.cs`; manager probe: 22 check runs on runs 51348183694 (push) + 51348267266 (pull_request) — **every job success** incl. `Tests (windows-latest)` (jobs 158637780941 / 158638425397, the suite running the new tests); 2× Stage-2 evidence captures skipped by design. Windows «دستگاه‌ها» page NOT touched — correct per M-049's conditional: the code is already shown (`DevicesPage.xaml` `PairingCodeBox`/`PairingCodeLabel`, set at `DevicesPage.xaml.cs:158`); verified, not duplicated.
- **Residuals ledgered (R-061 §4)**: (1) the phone-side wiring (Android resolver → the new endpoint) is NOT in either delivery — outside M-049's two tasks as written; PM ruling requested: assign the small Android follow-up (C-AND-STORE's PM-32 lane) after #182 merges — the recipe is written in #182's body; (2) no rate limiting on the anonymous endpoint (disclosed in #182 + decision 127; ~44 bits in a 5-minute single-use window); (3) cosmetic "2026-10-22" typo in the decision-127 header (docs-only, non-blocking); (4) superseded items untouched — the PM's own #181 `pm/android-ui-round1` open (head `a5348b27…`, updated 13:45:22Z), no agent touch verified.
- **Merge picture**: standing order **#175 → #177 → #129** stands; #182 is NEW — based on `main`, independent of #175/#177 — and removes the display-code→grant blocker recorded in #177's body; mergeable at any point in the order. Both heads `clean` with all jobs green at probe time (#177 `c83d2f6a…` 23 runs; #182 `cae60a83…` 22 runs). After #182 lands, the phone-side wiring is the last leg of the typed-code pairing flow. Nothing merged, nothing published by the manager; owner gates unchanged; the #129 CI-registration question NOT re-probed — scope held to the M-049 deliveries.
- **Serial writes (3, one commit each, zero failures)**: 1 = `docs/messages/R-061.md` on `arena/order-15-status` (commit `80059bb2e066fc85d9668cb0b4824527992bc2e1`, blob `70497f3b…`), 2 = `docs/LIVE-HANDOFF.md` snapshot + journal (commit `ea741306da54d40aea125470d4e8e3fc034bb2e3`, blob `0ec542cc…`), 3 = this block.

---

# LIVE OVERRIDE — 2026-12-23 ~13:35Z (M-049 two-agent dispatch round: reduced two-task M-049 `bda0347c` read; Task 1 RELOADED into `TASKS/C-AND-STORE.md` (`7e2a8da7`, superseding the 2026-12-22 `ba881628` three-task block); Task 2 loaded into `TASKS/C-PLAT.md` (`c963de82`); TWO triggers delivered to the PO; R-060 filed on `arena/order-15-status` (`820f2380`); supersedes the 2026-12-21 block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-21 ~15:00Z block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-055–R-060. Next answer file if a new trigger sentence arrives: **R-061** (R-060 is written on `arena/order-15-status`).

- **PO order received (chat, 2026-12-23)**: "Read only docs/messages/M-049.md on main of the C# repo and execute it now; split it into tasks for C-AND-STORE and C-PLAT as written, load each task into that agent's repository, give the PO one trigger per agent, and answer as the next R file on arena/order-15-status." Executed serially; scope held to M-049 only (blob `bda0347c` on main) — the read-only restriction respected.
- **M-049 (current, two tasks)**: Task 1 — C-AND-STORE: #177 is red (blocking) — branch `arena/d5ea6cf9-kandoo`, head `ef54b322149796e5391049ee63eece493120c7ba`, job «App tests + Windows + Android» fails every run (runs 50650397348, 50650391954; earlier 50617158400, 50617153320); all other jobs green, base #175 green; read the log, name the failing step + the first error line verbatim, fix on that branch; no assertion removed or weakened; no `src/` change beyond what the failure needs; report the first error line verbatim + new run URLs. Task 2 — C-PLAT: resolve the printed pairing code on the Hub (`HubDisplayCodeGrantResolver` → CapabilityMissing); add the endpoint resolving the printed code to the grant with the QR grant's security (single use, expiry, store-bound) plus tests; show the code on the Windows «دستگاه‌ها» page if not shown; report the route and the contract. Report per task: head SHA, every check run with URL and result, NOT-done items.
- **Stale-dispatch correction (important)**: M-049 v1 (2026-12-22T07:21:35Z, `2930cd09`, three tasks incl. Android UI fixes) was loaded into `TASKS/C-AND-STORE.md` at 08:28Z (`ba881628`); the PM then REDUCED M-049 at 12:55:35Z (`eb1275dd`) — the three-task block stood stale on main for ~a day. This round RELOADED the C-AND-STORE dispatch to Task 1 only and marked the old Tasks 2–3 SUPERSEDED (the PM does the Android UI fixes himself on PR `pm/android-ui-round1`).
- **Serial writes (5, one commit each, zero failures)**: 1 = `TASKS/C-AND-STORE.md` (`7e2a8da7`, 09:56:35Z), 2 = `TASKS/C-PLAT.md` (`c963de82`, 09:58:51Z), 3 = `docs/messages/R-060.md` on `arena/order-15-status` (`820f2380`, 10:13:22Z, two verbatim triggers in §4), 4 = `docs/LIVE-HANDOFF.md` snapshot + journal (`cee5fde3`, 13:30:24Z), 5 = this block.
- **Open set / gates (unchanged from R-059 §6)**: Kandoo open PRs incl. #129 (`dc040d80`, M-048 fix, CI registration suppressed, 0 check runs as of R-059's last probe) and #177 (`ef54b322`, the M-049 Task-1 target, `mergeable_state: unstable`); merge order **#175 → #177 → #129**; rulings owed (display-code lookup endpoint — now assigned to C-PLAT by M-049 Task 2; local-format phone 400-vs-500; seeder reconciliation at #129 merge time); session routing (R-055 §4); manager fallback (R-056 §3). The manager merged nothing and published nothing beyond coordination docs this round.

---

# LIVE OVERRIDE — 2026-12-21 ~15:00Z (M-048 dispatch round: fix verified on the #129 head `dc040d80`; task loaded into `TASKS/C-HOLOO.md` (`bf5ebf8f`); ONE C-HOLOO trigger delivered to the PO; R-059 filed (`464b326d`); supersedes the 2026-12-16 block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-16 ~01:10 Tehran block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-055–R-059. Next answer file if a new trigger sentence arrives: **R-060** (R-059 is written on `arena/order-15-status`).

- **PO order received (chat, 2026-12-21)**: "Read only docs/messages/M-048.md on main of the C# repo and execute it now; load the task into the C-HOLOO agent's repository, give the PO one trigger for that agent, and answer as the next R file on arena/order-15-status." Executed serially this round; scope held to M-048 only (blob `1ecc07a1` on main) — the read-only restriction respected.
- **M-048 deliverable — VERIFIED on GitHub**: the one-line fix is already on PR #129's branch — commit `1b3ee50a4423c8c1d307272082ee45c85fd52add` (2026-12-21T10:09:29Z, applied by the previous manager session per R-055 §4 / R-056 §3, because the C-HOLOO session cannot push to `arena/bfef2183-kandoo`): `Send-AuditScroll` passes `[BitConverter]::ToUInt32([BitConverter]::GetBytes([int]-120), 0)` into the unchanged `mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra)` P/Invoke, with the inline M-048 comment (helpers blob `5b8253c4` read at the branch head). Head `dc040d80a2258c624727925b11d583bc93a58087` (PR #129 open, `mergeable_state: clean`, 95 commits, updated 11:36:46Z); two tree-neutral CI re-trigger commits (`e4ea3c90` 11:25:27Z, `dc040d80` 11:28:22Z) above the fix; the PR diff vs main remains exactly the M-048 one-line fix.
- **CI acceptance UNKNOWN — the only outstanding leg**: check runs on the head `total_count=0` (probes ×3: R-057 §2, R-058 §2, this round ~14:45Z); control PR #177 carries 24 check runs (R-058 §3) → the pipeline is alive repo-wide and the suppression is specific to #129's trigger registration; the owner-side lever stands (R-058 §4). The newest branch evidence is still pre-fix (`docs/evidence/bf371dd/diagnostics/capture-output.txt`, run 50525303769, `AUDIT_DONE screens=0 failures=4`) — no post-fix `AUDIT_DONE` exists; nothing green or red claimed. `$CustomerPhone` untouched; the `AUDIT_SEED invoice N: … 500` seeding failure stays the PM's fix on `pm/fix-hub-start-and-phone` (M-048 "Known, NOT yours").
- **Task loaded into the C-HOLOO agent's repository (write 1)**: `TASKS/C-HOLOO.md` on `main` — "Active dispatch — M-048" block (commit `bf5ebf8f314fe61205f288e3d827b49f8e766364`, 14:48:05Z, blob `14405e96`) recording: the fix state; the agent's remaining role (the M-048 Report: head SHA + every check run with URL and result + the new `AUDIT_DONE screens=… failures=…` line from the next `capture-output.txt`, posted as ONE comment on PR #129 per PM-33); the do-not-push constraint (`arena/bfef2183-kandoo` — R-055 §4); the verbatim not-yours boundary; the scope stop; the stop condition (after the report comment → standing ordered work, PM-36).
- **ONE trigger delivered to the PO (write 2 = R-059 §4)**: a copy-ready C-HOLOO trigger delivered in owner chat and archived verbatim in `docs/messages/R-059.md` on `arena/order-15-status` (commit `464b326d0c7cc884e7a8b81a1bd3d39011c8a9b8`, 14:51:30Z, blob `e98ba2c0`). Supersedes R-058 §5's "no new trigger is owed" — the PO's newest direct order asked for exactly one C-HOLOO trigger, and it is issued. Routing lesson respected (R-058 §1): the agent does NOT push to the PR branch; it verifies from GitHub and reports via a PR #129 comment; the only push surface for the branch remains the manager fallback (R-056 §3).
- **Handoffs refreshed (writes 3–4)**: `docs/LIVE-HANDOFF.md` — 2026-12-21 ~14:52Z snapshot + journal entry (commit `01efdc56e1638798ffe558c35ff0277613a5e019`, blob `91560e40`); this EXECUTION-HANDOFF block (write 4). Write connectivity re-proven: 4 serial writes, one commit each, zero failures.
- **Open set / gates (unchanged from R-058)**: Kandoo open PRs incl. #129 (`dc040d80`, M-048 fix, CI registration suppressed) and #177 (control, green except the known App-lane failure); merge order **#175 → #177 → #129**; rulings owed (display-code lookup endpoint; local-format phone 400-vs-500; seeder reconciliation at #129 merge time); session routing (R-055 §4); manager fallback (R-056 §3). The manager merged nothing and published nothing beyond coordination docs this round.

---

# LIVE OVERRIDE — 2026-12-16 ~01:10 Tehran (~2026-12-15 21:40Z) (M-043 deliveries verified: PHP #56 READY green; #129 diagnostics committed with the exact root-cause boundary; supersedes the 2026-12-15 ~18:25Z block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-15 ~18:25Z block below; it does not replace the source PRs, CI runs, PM messages, or the manager answers R-043–R-047. Next answer file if a new trigger sentence arrives: **R-048** (R-047 is written on `arena/order-15-status`).

- **M-043 Task 1 — PHP-B #56: DELIVERED, READY.** Head `2937c221c9b97f561564930fe284de45ae32a342` (merge of main `457e38e5`; was `fb9549b6` at dispatch): only `tests/HubReplay/check-pages.php` conflicted, both sides kept (+124/−13); plain `git merge` push, no force-push, no `[skip ci]`; **4/4 checks green** — runs [49641879970](https://github.com/majid-ghanbari-dost/kandoo-cloud-php/actions/runs/49641879970) + [49641879971](https://github.com/majid-ghanbari-dost/kandoo-cloud-php/actions/runs/49641879971); mergeable clean; the accepted `Q-P31-OTP-ELIGIBILITY` verdict was already the shipped behaviour (no code change needed). Report: comment [7749209405](https://github.com/majid-ghanbari-dost/kandoo-cloud-php/pull/56#issuecomment-7749209405). **PM merges next; agents never merge.** PHP main is still `457e38e5` (the PM has not merged yet).
- **M-043 Task 2 — C-HOLOO #129: diagnostics committed; HOLD retained.** Code head `d47ee6cf9dbc276a01efbda49cb484e9c58e3dde` (merge of current main `a2cab224`, which contains requested `3749e539`; conflicts resolved in `ci.yml` and `docs/LIVE-HANDOFF.md`); custom scope exactly `ci.yml` + one helper `tools/ci/audit/Invoke-AuditDiagnostics.ps1` — no `src/`, no gate/threshold change, no startup files touched; runs [49642426694](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/49642426694) (push, sole branch evidence writer) + [49642436665](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/49642436665) (PR): steps 15 (parse) + 16 (smoke) green, **step 17 red (honest)**, 18 (collect) + 19 (upload) green; 7 jobs green / 2 red / 3 skipped; visual gate red on `AUDIT_EMPTY-PACK` (consequence of the empty pack). The push run auto-committed **24 text files (+276 lines)** at evidence head `8e60327afaa4c23d6864b600e10d5ff997f3076b` under [`docs/evidence/d47ee6c/diagnostics/`](https://github.com/majid-ghanbari-dost/Kandoo/tree/8e60327afaa4c23d6864b600e10d5ff997f3076b/docs/evidence/d47ee6c/diagnostics) (snapshot-001/002/003 with ≤200-line tails of every `hub-*.log` and `kandoo-*.log`, `last-crash-detail.txt`, `hub-supervisor-last-error.txt`, UIA names, driver exit code). That docs-only evidence head has no check runs registered (known dropped-push-event phenomenon; the covering run is on `d47ee6c`). Report: comment [7749972973](https://github.com/majid-ghanbari-dost/Kandoo/pull/129#issuecomment-7749972973).
- **Root cause — proven boundary (M-043 Task 2 items 3–4):** Setup stops because **"Hub exited with code -532462766 before answering /health on port 54573"** (`snapshot-001/hub-supervisor-last-error.txt:1-2` light 20:54:35Z/20:54:43Z; `snapshot-002:3-4` dark 20:57:32Z/20:57:39Z); `-532462766` = `0xE0434352` (verified: the .NET CLR fatal exit code) — the code alone names no exception. The Hub's own exception is STILL unreadable: `SystemHubProcessLauncher` (`src/Kandoo.App/Logic/HubSupervisor.cs:525-533`) launches with `CreateNoWindow=true` + `RedirectStandardError=false`, and a helper bug (`tools/ci/audit/Invoke-AuditDiagnostics.ps1:87` — `Register-CimIndicationEvent` output assigned but not retrievable) drops the independent PID/exit trace. The #145 `LastError` channel works end-to-end (`SetupWizardPage.xaml.cs:492` publishes; `HubSupervisor.cs:350-358` records). App-side unobserved TaskScheduler crashes (`hr=0x80131500`, inner `SocketException (995)` at `TcpClient.CompleteConnectAsync`) are recorded in `kandoo-*.log`/`last-crash-detail.txt` but are NOT attributed to the Hub killer; `hub-*.log` shows only `HOST_STARTED` ×5 (20:47:36→20:54:11Z, ~25–31 s restart cycle). Proposed, NOT executed (per the trigger): C-HOLOO collector one-liner (`$subscription = Get-EventSubscriber -SourceIdentifier $source`); C-WIN-A async-drained Hub-child stderr in `SystemHubProcessLauncher.Start` (protected path → needs PM/PO authorization; a bare redirect without drain is a hang risk and is not proposed); the functional fix is deferred until the real exception is read.
- **Open set:** Kandoo #129 (`8e60327a`, HOLD) + #170 (draft `3666a62d`, parked outside this order); PHP #56 (`2937c221`, READY); PY none (#43 `506b81f2` / #44 `d303694c` merged). #159/#165 closed-superseded and #88 PM-closed — evidence in the 2026-12-15 block below. Kandoo main `a2cab224`; PHP main `457e38e5`.
- **Next actions:** (1) **PM merges PHP #56 at the exact head `2937c221c9b97f561564930fe284de45ae32a342`** (one merge; no other open PHP PR to re-verify); (2) PM/PO rules on ONE diagnostic-only authorization — C-WIN-A stderr drain at `HubSupervisor.cs:525-533` (protected-path exception, file+line named) + C-HOLOO collector fix at `Invoke-AuditDiagnostics.ps1:87`; no thresholds/gate changes; no functional fix until the exception is read; (3) #129 stays HOLD with step 17 red until the exception is readable; gate and thresholds untouched.
- The manager merged nothing and published nothing beyond docs (R-047 on `arena/order-15-status`; this handoff block).

---

# LIVE OVERRIDE — 2026-12-15 ~18:25Z (M-043 executed; two triggers dispatched; stale PRs reconciled; supersedes the 2026-12-08 block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-08 ~06:10Z block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-043/R-044. Next answer file if a new trigger sentence arrives: **R-045** (R-044 is written on `arena/order-15-status`).

- **Main heads (all READY PRs of R-042/R-043 merged by the PM):** Kandoo `3749e539` — the merge chain #141 `f954fce6` → #143 `2bb37ee8` → #146 `2d09376f` → #171 `5b82afd5` plus #169 (startup lifecycle); CI #1981 + Kandoo App #1322 green on `2d09376` per M-043. PHP `457e38e5` (#55). PY `506b81f2` (#43) over `d303694c` (#44). #171 design verdict: APPROVED by the PM as design lead (one shop-line sentence, M-025 §4).
- **M-043 executed (read from main `3749e539`, file SHA `9dc81aade…`) — exactly TWO triggers dispatched to the PO (2026-12-15); no other agent is triggered:**
  1. **PHP-B → PR #56** (head `fb9549b6`): merge main `457e38e5` into `arena/ea520cdb-kandoo-cloud-php` (GitHub says `dirty`), resolve expected conflicts (`tests/HubReplay/check-pages.php`, `AGENT_HANDOFF.md`, docs), push ONE fresh non-`[skip ci]` head, wait for every check green, report exact head SHA + run URL. PM ruling relayed verbatim: **`Q-P31-OTP-ELIGIBILITY` accepted** — a number with no invoice and a number with a spent budget get the same generic answer (PRODUCT-LOGIC §5). No new scope. **Do not merge.**
  2. **C-HOLOO → PR #129** (head `6207577f`): merge current main `3749e539` into `arena/bfef2183-kandoo`, then make step 17's failure readable on GitHub — when step 17 fails, the job MUST commit under `docs/evidence/<sha7>/diagnostics/`: last 200 lines of every `hub-*.log`, `last-crash-detail.txt`, the Hub process exit code and stderr, the setup wizard's visible UIA names, and the `HubSupervisor` last-error output (if the app does not expose it yet, say so in R-044 and name the file and line — implementing it is NOT this task). Run it once; report (a) root cause in one sentence quoted from those files, (b) the evidence path on the branch, (c) the proposed one-line fix with its owner lane. **Do NOT change thresholds or weaken the gate. Do NOT merge.** If after one run the cause is still not readable, say exactly which piece of information is missing.
- **CI truth at dispatch:** #129 head `6207577f` — runs [49527372103](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/49527372103)/[49527381856](https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/49527381856): 7 jobs green, 2 red (`Windows app and screenshots` step 17 `AUDIT_SETUP_NO_FINISH theme=light/dark step3=False`; `Screen audit pack and visual gate`), 3 skipped; `dirty` vs main. #56 head `fb9549b6` — runs [49529613652](https://github.com/majid-ghanbari-dost/kandoo-cloud-php/actions/runs/49529613652)/[49529613352](https://github.com/majid-ghanbari-dost/kandoo-cloud-php/actions/runs/49529613352): 4/4 green; `dirty` vs main `457e38e5`.
- **Stale-PR reconciliation done by the coordinator (no agent scope):**
  - **#159 CLOSED superseded** — absorbed verbatim into merged #141 `f954fce6` (message: "fix(app): T-006 — absorb PM PR #159 KandooTopBar Appearing false→computed re-assert (WINDOWS only; replaces the CI-inert 500 ms re-Update)"); evidence on main `3749e539`: `src/Kandoo.App/KandooTopBar.cs:120` attribution comment + `:129-150` re-assert block; closure comment [7743744610](https://github.com/majid-ghanbari-dost/Kandoo/pull/159#issuecomment-7743744610).
  - **#165 CLOSED superseded** — all five behaviors landed via merged #169 `5220423a` (2026-12-14): `App.xaml.cs:74-79` (deferred HubRuntime start + `KANDOO_SKIP_HUB_AUTOSTART`), `:86-89` (`StopHubIfNotAdopted` wiring), `HubRuntime.cs:21/79-83/154/178` (`_activeSupervisor`, `Adopt`, watchdog/shutdown on the adopted supervisor), `SetupWizardPage.xaml.cs:566/606` (`HubRuntime.Adopt(…)`, `StopHubIfNotAdopted()`); closure comment [7743976204](https://github.com/majid-ghanbari-dost/Kandoo/pull/165#issuecomment-7743976204).
  - **#88 CLOSED by the PM** 2026-12-15 07:32:06Z (M-043 "Not in this order" satisfied).
  - **#170 (draft) parked open** outside this order; PM decides when to review/retire. **Open set: Kandoo #129 (+ #170 draft), PHP #56.**
- **Gates:** PHP #56 → PM merges after the fresh green head + clean mergeable state (agents never merge). #129 → stays at the PM gate with step 17 red until the root-cause report; then the PM rules on the one-line-fix owner. PM merge protocol unchanged: one PR at a time, exact head, every check run green, no merge from a `[skip ci]` head.
- The manager merged nothing and published nothing beyond docs (R-044 on `arena/order-15-status`; this handoff block).

---

# LIVE OVERRIDE — 2026-12-08 ~06:10Z (M-032 processed; PM merge-order + evidence rule executed; head mechanics corrected; supersedes the ~21:25Z block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-07 ~21:25Z block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-026/R-027/R-028. Next answer file if a new trigger sentence arrives: **R-029**.

- **M-032 read and processed** (`5d7b3ee9` on main): the trigger sentence is now `M-018.md` through **M-032**, and the answer file **R-028** is written — on `main` (commits `eecaa4a8` → `86a1232d` → `66a8e6b2`, 06:02:13Z) AND mirrored on the manager status branch `arena/order-15-status` (`19508ac7`) per the M-032 trigger sentence ('answer as R-028 ... on arena/order-15-status'). R-028 carries: the decision acks, the #124 single blocking item with the PR link, and the **M-032 §2 Android parity table** (8 rules × Windows / Android store / Android customer, with owners and dates for every not-started cell).
- **PM decisions executed (late 12-07 relay):**
  1. **#128 → #129 approved, no re-asking.** Corrected head mechanics (live re-read ~05:50Z): the branch head of `arena/ae34a30a-kandoo` is **`46c0fed`** (22:22:06Z) — authored by the CI identity `Kandoo C-DESIGN`, message `docs(evidence): stage-2 installed-app captures for 9a84e8b [skip ci]`. That is the Stage-2 evidence job the PM reported as still running — **it has FINISHED** and landed `docs/evidence/9a84e8b/`. The CI-covered code head beneath it is **`9a84e8b`** = the PM's update-branch ("Merge branch 'main' into arena/ae34a30a-kandoo", 21:52:16Z, owner via web). `46c0fed` has zero check runs and carries `[skip ci]` in its message → per PM-39 it cannot be the merge head; C-DESIGN's cleanup commit (no marker) puts a clean, non-skip head on top. No green is claimed until the `9a84e8b` run is verified all-green (incl. both Installer jobs + the Stage-2 evidence job). The PM merges only then, then #129 the same way (fresh head, fresh CI).
  2. **Evidence rule (M-023 ruling (a)) dispatched to C-DESIGN** (trigger issued to the owner ~06:10Z, grounded in the live listing): the branch carries NINE evidence dirs — `0cb5d8e`, `0dd88cb`, `2a52f16`, `474d669`, `9a84e8b`, `bd77b4f`, `c61f02e`, `cd7905c`, `de44d5a`; the keeper is **`docs/evidence/9a84e8b/`** (the landed Stage-2 product — the PM's fallback `cd7905c` is moot), the other EIGHT are deleted in ONE normal commit WITHOUT `[skip ci]`, no force-push, no history rewrite. The cleanup commit is docs-only and `.github/workflows/ci.yml` paths-ignores `docs/**` → no new run fires on it; the green gate = the verified all-green `9a84e8b` run (covering-runs pattern, repo precedent for evidence-only heads; the trigger requires `git diff --name-only 9a84e8b..HEAD` to contain only `docs/` paths). Run URLs into the PR description; one PR comment names the kept directory; stop at the PM gate. **Kept directory recorded in R-028 §1.2 as `docs/evidence/9a84e8b/`; cleanup commit SHA + covering run URLs appended when C-DESIGN reports.**
  3. **#118 / #127:** PM reviews after #128 lands — #118 rebases on main, its M-031 §2 navigation supersedes #128's back tab, and it ports #128's two Home pieces + the M-030 §4 container; #127 reviewed against `PRODUCT-LOGIC.md` §3. This also answers #129's open question: **#129 follows #128, same newest-evidence-only rule** (its step-17 blocker stays filed at `docs/questions/Q-AUDIT-SETUP-HUB-ADOPT.md`; C-PLAT owns the adoption answer once #128 lands).
  4. **#124 by 2026-12-10, top priority; everything yields except lane green.** Single blocking item (link, not a plan): **C-PLAT's Hub-side completion of #124 — `customer_phone_declined` support + the C-99 `GET /v1/stores/{id}/invoices` route/projection are absent from main** — https://github.com/majid-ghanbari-dost/Kandoo/pull/124 (head `34978fcc`, conflicts with main, zero check runs). A C-PLAT unblock trigger was issued to the owner this round; the #124↔#118 top-bar conflict sits in `docs/questions/Q-CWIN-A-124-INTEGRATION.md`.
  5. **Galaxy J8 session deferred** until after the Windows PO acceptance; #127 evidence via emulator/CI screenshots; J8 hands-on = FINAL Android acceptance, same rules as Windows (M-032 §2 parity, delivered in R-028 §2).
  6. **The app-lane compile-fix branch is closed history (its literal name removed from every block of this file per the PM's removal order):** merged by inclusion via #131; PR #132 closed; every earlier mention below is voided; App lane green on main (CI #1621 / Kandoo App #1036 on `7d58032`). The git branch itself still exists — deletion is an owner action (GitHub → Branches). `docs/STATUS.md` stays CI-generated — not hand-edited; stale notes age out on the next refresh.
- **Rules in force (M-032 §3):** no merge on a red lane; no merge from a `[skip ci]` head; the PM reads the check runs of the real head; every PR description carries the order sections + real-head run URL + evidence names; lane overlap → the later order wins and the PM names the winner in a PR comment.
- The manager merged nothing and published nothing this round.

---

# LIVE OVERRIDE — 2026-12-07 ~21:25Z (round-2 liveness audit; supersedes the ~14:20Z block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-07 ~14:20Z block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-026/R-027. Next answer file if a new trigger sentence arrives: **R-028**.

- Liveness audit from the commit/PR/comment APIs at ~21:20Z. Dispatch round 2 (~14:20Z) DID move five lanes between 16:20Z and 18:16Z on 2026-12-07; **since 18:16:18Z there are ZERO new commits, PR head updates, or comment traces — every lane is idle as of this audit (~3h silent).**
- Per-lane verdict for round 2:
  - **C-AND-CUST: DELIVERED.** Commit chain `edeefa0b`→`0fefce66`→`441d2275`→`2276d7da`→`f1b7d0e3` (16:47–17:26Z): customer UI fidelity pass with eight board-geometry deltas fixed, `docs/audits/customer-ui-fidelity.md` evidence table, Q-C97-03 + decision 113, Q-PAIR-HUB-SUPERVISOR finding + decision 114, TASKS pins verified. **PR #135 merged by the owner 17:49:04Z** (`7d58032a`). The TASKS update also records that main App runs are GREEN on `c7c7c59`/`58af9f3` — the earlier "App lane red persists" claim is resolved; the app-lane compile-fix branch was later confirmed merged by inclusion (see the 06:10Z block above).
  - **C-WIN-B: MOVED, HELD AT GATE.** #118 head `b7c5b169`→`27668f0d` (17:54Z, main integration per the round-2 trigger); still stopped at the PM-36/PM-39 gate — PM review is the unblock.
  - **C-DESIGN: MOVED.** #128 head `a7bd6974`→`06597849` (16:40Z).
  - **C-HOLOO: PARTIAL.** #129 head `b72262d9`→`f5df7361` (18:16:18Z) — but `docs/audits/lifecycle-matrix.md` is STILL ABSENT; the round-2 first item (M-029 §1–2 matrix) is not delivered. M-029 §4 rule stays in force.
  - **C-WIN-A: MOVED MINIMALLY, HONEST.** #124 head `d69c9fbf`→`34978fcc` (16:27:50Z) adds ONLY `docs/questions/Q-CWIN-A-124-INTEGRATION.md`. Body states: the two Hub blockers (`customer_phone_declined` support, C-99 `GET /v1/stores/{id}/invoices`) are unresolved; zero check runs on the new head; the PR now conflicts with main on shared files owned by #118 — coordinate via the question file, do not edit #118-owned files. Review-ready, NOT merge-ready; the **12-10 MVP-1 condition-2 deadline is at risk**.
  - **C-AND-STORE: BLOCKED ON EVIDENCE, HONEST.** #127 head unchanged `3e68c490`; its 11:20Z comment states no adb/emulator/SDK/dotnet exists in the workspace and M-013 §4 removed the emulator workflow — no genuine Android captures can be produced; C-DESIGN board review (comment `7475370620`) is claimed as reviewer evidence but does not replace screenshots. PM-39 visual gate stays open pending an owner-device (Galaxy J8) capture session or a PM ruling.
  - **C-PLAT: NO TRACE AT ALL.** No Hub commits, no #124 hub items (`customer_phone_declined`, C-99 route), no M-028 §2 verbatim Hub-log diagnosis / keep-alive CI journey, no M-025 supervisor-test red fix, no HubLevelPolicy wire-or-remove decision; `Q-M028-PHONE.md` re-verified both Hub items parked (17:26Z). **C-PLAT is now the single critical blocker for #124 / MVP-1 condition 2.**
  - #88 (draft): no delivery evidence; head `93f38e09`, updated only 16:27:39Z.
- Main head: `616ac18a` (CI STATUS refresh 18:07:00Z, built on `7d58032a` = the #135 merge).
- **Owner gates refreshed (all still open, all urgent):**
  1. #128 then #129, in that order — **heads changed after the ~14:05Z green check (`06597849`, `f5df7361`), so the prior green verification is STALE; verify green on the new heads before approving.**
  2. PM reviews: #118 (PM-36/PM-39 gate) and #127 (PM-39 evidence gate); #124 review **before 2026-12-10**.
  3. C-AND-STORE evidence: either an owner-device capture session on the Galaxy J8 or a PM ruling on what PM-39 evidence is acceptable.
  4. (Resolved 2026-12-08: the app-lane compile-fix branch was merged by inclusion via #131 and its PR closed — see the 06:10Z block above. No approval action remains.)
- MVP-1 = **2026-12-12** (4 days). Condition 2 needs #124 merged by 12-10 — with C-PLAT silent and #124 conflicting with main, this is the top risk.
- Round-3 single-addressee triggers prepared for the owner, in priority order: C-PLAT first (hub blockers on #124 + keep-alive journey + supervisor reds + HubLevelPolicy decision), then C-HOLOO (`lifecycle-matrix.md`), C-WIN-A (#124/#118 integration per `Q-CWIN-A-124-INTEGRATION.md` + undraft + refresh CI), C-WIN-B (#118 gate evidence refresh), C-DESIGN (#128 final green on `06597849`). The manager merged nothing and published nothing this round.

---

# LIVE OVERRIDE — 2026-12-07 ~14:20Z (dispatch round 2; supersedes the ~10:00Z block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-07 ~10:00Z block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-026/R-027. Next answer file if a new trigger sentence arrives: **R-028**.

- Live re-audit ~14:05Z from the PR/commit APIs. Merged to main today, all under the owner's account: **#121** (`0cfe5f1`), **#130** (`eaa66d1`), **#131** (`c7c7c59`, 12:45:32Z — C-AND-CUST M-031 §2 parent-based back + unsaved-changes prompt + M-029 §2 checklist rows), **#133** (`e3a6ff9`, 13:05:40Z — Q-PAIR-SETUP-STEP3-FLAKE + decision 111), **#134** (`58af9f3`, 13:18:44Z — M-031 §2 wiring pins). Main head: STATUS refresh `f2cd979e` (13:36:36Z) over `80535c0`.
- Open PRs (6), all with fresh evidence since the ~10:00Z round: **#118** head `b7c5b169` — CI green at run 47813904668 incl. Windows app screenshots + installer smokes; the only shared-lane failures are the two pre-existing M-025 `HubSupervisorTests` (C-PLAT/C-WIN-A lane); the scope now also carries M-031 §1–§2 Windows back control + parent-based navigation (decision 108) and M-030 §4 centred container (decision 109); stops at the PM-36/PM-39 gate. · **#124** head `d69c9fbf`, undrafted — app checks green (47809799908), CI pending (47809800120); still PARTIAL and honestly blocked on two Hub-owner items: `customer_phone_declined` support and the absent C-99 `GET /v1/stores/{id}/invoices` route/projection; the M-020/M-022 `HubLevelPolicy` is still not wired into endpoints; merge-ready review needed before 2026-12-10 (MVP-1 condition 2). · **#128** head `a7bd6974` (updated 13:56:47Z) — owner merge gate, FIRST of the #128→#129 order; verify green on this head first. · **#129** head `b72262d9` (updated 11:25:30Z) — owner merge gate, SECOND. · **#127** head unchanged `3e68c490` — the PM-39 Android light/dark evidence is still not claimed. · **#88** draft, unchanged since 12-04. php + invoice: 0 open PRs.
- M-029 §1–2: `docs/audits/screen-checklist.md` NOW EXISTS (C-HOLOO delivered); `docs/audits/lifecycle-matrix.md` is still ABSENT. The M-029 §4 rule (no screen order done until matrix rows + checklist rows + journey test are green) stays in force.
- The app-lane compile-fix branch (last observed head `e57f50f2`) was STILL unmerged at this snapshot — the App-lane red class persisted on every main push until it was resolved by inclusion via #131 (2026-12-08; see the 06:10Z block above).
- Owner-gated decisions (R-027 §4, re-affirmed): (1) merge approval for the app-lane compile-fix branch — urgent at the time; resolved 2026-12-08 by inclusion via #131 (see the 06:10Z block above); (2) merge approvals **#128 then #129**, in that order, after green verification on the current heads; (3) PM reviews **#118** (PM-36/PM-39 gate) and **#127** (PM-39 evidence gate); **#124** review before 2026-12-10; (4) optional permanent release. MVP-1 = 2026-12-12.
- **Dispatch round 2 2026-12-07 ~14:20Z (owner chat)**: next-round single-addressee triggers re-issued to the owner for C-PLAT, C-WIN-A, C-WIN-B, C-DESIGN, C-HOLOO, C-AND-CUST, C-AND-STORE. Advances: C-PLAT → fix or route the two M-025 supervisor-test reds (docs/questions/ with C-WIN-A), M-028 §2 hub-side keep-alive CI journey + verbatim Hub-log diagnosis + supervisor unification, M-029 §3 journey tests incl. M-031 §3, the #124 hub items (`customer_phone_declined` + C-99 list route), the HubLevelPolicy wire-or-remove decision; C-WIN-A → #124 green on `d69c9fbf` + body refresh + honest blockers via docs/questions/, no duplication of #118's M-031 implementation, then #88; C-WIN-B → integrate latest main into #118, keep the owned lanes green, hold at the PM gate; C-DESIGN → #128 green on `a7bd6974`, M-028 §1 Windows logo half, M-030 §2 stepper contrast, review #118's M-031 §1 control + §4 container against the boards; C-HOLOO → write `docs/audits/lifecycle-matrix.md`, #129 head checks, Q-PAIR-SETUP-STEP3-FLAKE closure check, M-029 §4 enforcement; C-AND-CUST → verify the merged M-031 §2 work on main + remaining unblocked backlog; C-AND-STORE → #127 PM-39 evidence + store-phone M-031 back parity + M-024 §2–§3. The manager merged nothing and published nothing this round.

---

# LIVE OVERRIDE — 2026-12-07 ~10:00Z (dispatch round; supersedes the ~09:00Z block below)

Refresh this before any further work. This snapshot supersedes the 2026-12-07 ~09:00Z block below (and the older dated blocks under it); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-026/R-027. Next answer file if a new trigger sentence arrives: **R-028**.

- Last processed PM message: **M-031** (`79737636`, 08:27:05Z — back button inside the frame + parent-based navigation; REPLACES M-030 §3). Its PRODUCT-LOGIC mirror (section 13, navigation and back button) landed on main **PO-approved**: commit `50569b4` (08:58:53Z). Manager answers on main: **R-026** (`6689764f`) and **R-027** (`111f5ef2` + addendum `134d2011`). Next answer file if a new trigger sentence arrives: **R-028**.
- Kandoo main head: docs `50569b4` + CI STATUS refresh `10479656` (09:01:52Z). CI lane **#1532 ✅ on `eaa66d1`** (the #130 merge push) → the permanent main-latest exe was re-uploaded **2026-12-07 08:59 UTC, 87.9 MB** (green-run publication; the green run is CI #1532 on `eaa66d1`, so the build carries #125 + #121 + #130 — commit attribution INFERRED from the run, STATUS names only size/time). Kandoo App lane **#955 ❌ on `eaa66d1`** — still the #897 compile-break class; the fixes lived on the then-unmerged app-lane compile-fix branch @ `e20ff525` (verified unchanged at the time) → **no fresh APK from main**; the permanent APK link stays v1.1.0.888 from `9c74e30` (12-06 05:31Z). "Test the product now" installer artifact: 87.4 MB from `eaa66d1`, run 47783151160 (expires 2026-12-14).
- Merged to main 2026-12-07, both under the owner's account (not the manager): **#121** `0cfe5f1` 08:18:38Z (C-AND-CUST round-1 customer dark mode — the issue-#120 checkpoint) and **#130** `eaa66d1` 08:44:19Z (M-028 phone application: header logo, product-identity normaliser, ruled duplicate dialog, barcode field with Enter-no-submit, row tag+barcode; Hub-dependent items blocked in `docs/questions/Q-M028-PHONE.md`; decisions 103–106). **#93 CLOSED** 08:19:44Z (superseded per M-023 ruling 2; closing record = PR comment `7476706053`).
- Open PRs (6), check states re-audited ~09:50Z from the check-runs API: **#118** (C-WIN-B re-scoped, head `bc651294`) — CI lane GREEN on both runs of this head (47775299271 + 47775307299, incl. installer smoke), but "App tests + Windows + Android" RED on the same head (runs 47775299268 + 47775307102) = the known pre-fix-branch class → unblocks after the owner merges the fix branch; PM gate. · **#124** (draft, C-WIN-A, head `dbd6617e`) — **CI lane AND App lane both GREEN on this head** (runs 47777702638 + 47777710158; "App tests + Windows + Android" success ×2); the M-021 Windows customer-number switch is still missing per its own body. · **#127** (C-AND-STORE, head `3e68c490`) — green (12-06 runs 47613394123/47613410742 + App 47613394136/47613410686); held at the PM-39 UI gate (Android light/dark evidence + C-DESIGN comment not yet claimed). · **#128** (M-026 §2 contrast + token gate; head `ef71683a`) — ZERO check runs registered on this head at audit time → CI state UNKNOWN; verify before the owner approves. · **#129** (M-027 §1/§2 pack, head `19c14437`) — ZERO check runs registered on this head → UNKNOWN. · **#88** (draft, unchanged since 12-04). php + invoice: 0 open PRs.
- **M-029 §1–2** (`docs/audits/lifecycle-matrix.md` + `screen-checklist.md`) still ABSENT — the C-HOLOO trigger is not yet executed on GitHub; the M-029 §4 rule (no screen order done until matrix rows + checklist rows + journey test are green) is in force.
- Owner-gated decisions (R-027 §4, unchanged): (1) merge approval for the app-lane compile-fix branch — urgent at the time, the App lane was red on every main merge; resolved 2026-12-08 by inclusion via #131 (see the 06:10Z block above); (2) merge approvals **#128 then #129** in that order (#129's full pack unblocks once #128's setup-wizard fix lands) — verify green on the current heads first; (3) PM reviews #118 (board comparison per M-017) and #127 (PM-39 evidence gate); #124 review before 2026-12-10; (4) optional permanent release. MVP-1 = 2026-12-12; condition 2 needs #124 merged by 12-10 (still draft, M-021 switch missing → at risk).
- **Dispatch round 2026-12-07 ~10:00Z (owner chat)**: next-round single-addressee triggers issued to the owner for C-PLAT, C-WIN-A, C-WIN-B, C-DESIGN, C-HOLOO, C-AND-CUST, C-AND-STORE, plus a manager-replacement trigger. Advances: C-PLAT → M-028 §2 hub side + M-029 §3 journey tests + #124 hub items (HubLevelPolicy endpoint wiring, line-price rules, invoice.return, M-022 returns spec + barcode→legacy-code mapping) + the two Q-M028-PHONE hub items (§3 full-identity duplicate key, §5 soft-delete endpoint); C-WIN-A → complete #124 (M-021 Windows switch, undraft, review — the 12-10 deadline) + M-031 navigation logic + M-030 §5 review-queue cleanup + the outstanding C-99 invoices route; C-WIN-B → #118 execution (M-028 §§3–8 UI + M-026 §1 + M-027 §3 + M-024 §5); C-DESIGN → M-028 §1 Windows half + M-030 §2 stepper contrast + §4 centred container + M-031 §1 shared back control; C-HOLOO → M-029 §1–2 audit files + #129 head checks; C-AND-CUST → M-031 phone back parity + M-029 §2 rows (blocked items stay parked per Q-M028-PHONE.md); C-AND-STORE → #127 PM-39 evidence + store-phone M-031 back parity. The manager merged nothing and published nothing this round (owner constraints held; the #121/#130 merges were the owner's own actions).

---

# LIVE OVERRIDE — 2026-12-07 ~09:00Z (SUPERSEDED by the block above — kept for the record)

Refresh this before any further work. This snapshot supersedes older dated status sections below (including the 2026-12-01 snapshots); it does not replace the source PRs, CI runs, PM messages, or the manager answers R-026/R-027.

- Last processed PM message: **M-031** (`79737636`, 2026-12-07 08:27:05Z — back button inside the frame + parent-based navigation; REPLACES M-030 §3). Before it: M-030 (`ee0687af`, 07:55:43Z, five PO screen findings: dark-label contrast, stepper contrast, back button, centred page layout, review-queue dev-panel removal) and M-029 (`cdb1fcb`, 06:48:12Z, lifecycle matrix + screen checklist + journey tests). Manager answers on main: **R-026** (`6689764f`) and **R-027** (`111f5ef2` + addendum `134d2011`).
- Kandoo main head: `2e1f0878` (STATUS refresh 08:47:40Z; docs-only chain above the last code merges).
- Merged to main on 2026-12-07, both under the owner's account (not the manager): **#121** `0cfe5f1` 08:18:38Z (C-AND-CUST round-1 customer dark mode — the issue-#120 checkpoint) and **#130** `eaa66d1` 08:44:19Z (M-028 phone application: header logo, product-identity normaliser, ruled duplicate dialog, barcode field with Enter-no-submit, row tag+barcode; Hub-dependent items blocked in `docs/questions/Q-M028-PHONE.md`; decisions 103–106).
- **#93 CLOSED** 08:19:44Z (superseded per M-023 ruling 2; the closing record = PR comment `7476706053`).
- CI lane: **green on `0cfe5f1`** (run #1529); that green run re-uploaded the permanent main-latest exe on 2026-12-07 08:33 UTC (87.9 MB, built from `0cfe5f1` — carries #125 + #121). Kandoo App lane: **RED on every recent merge push** (#952 on `0cfe5f1`, #955 on `eaa66d1`) — the compile fixes lived on the then-unmerged app-lane compile-fix branch @ `e20ff525` (App run #929 green 350/350 there); **no fresh APK from main** until that was resolved (resolved 2026-12-08 by inclusion via #131; see the 06:10Z block above). The permanent APK link stays v1.1.0.888 from `9c74e30` (12-06 05:31Z).
- Open PRs (6): **#118** (C-WIN-B, re-scoped to M-026 §1 + M-027 §3 + M-024 §5 + M-028 §§3–8 product identity/barcode/soft-delete/group management; head `bc651294`) · **#124** (draft, C-WIN-A: M-020/M-021/M-022 Hub fixes + M-028 §2 app side; head `dbd6617e`; the M-021 Windows customer-number switch is still missing per its own body) · **#127** (C-AND-STORE M-021 switch; head `3e68c490`; held at the PM-39 UI gate — Android light/dark evidence + C-DESIGN comment not yet claimed) · **#128** (M-026 §2 contrast + token gate; head `ef71683a`) · **#129** (M-027 §1/§2 screen-audit pack + pixel gate; head `19c14437`; the full pack stays blocked until #128's setup-wizard fix lands) · **#88** (draft, C-WIN-A). php + invoice: 0 open PRs.
- M-029 §1–2 (`docs/audits/lifecycle-matrix.md` + `screen-checklist.md`) still ABSENT — the C-HOLOO trigger (R-026 §4.6) is not yet executed on GitHub; the M-029 §4 rule (no screen order done until matrix rows + checklist rows + journey test are green) is in force.
- Owner-gated decisions (R-027 §4): (1) merge approval for the app-lane compile-fix branch — urgent at the time, the App lane was red on main; resolved 2026-12-08 by inclusion via #131; (2) merge approvals **#128 then #129** in that order; (3) PM reviews #118 (board comparison) and #127 (PM-39 evidence gate); (4) optional permanent release. MVP-1 = 2026-12-12; condition 2 needs #124 merged by 12-10 (still draft — at risk).
- The manager merged nothing and published nothing this round (owner constraints held; the #121/#130 merges were the owner's own actions, verified from the merge commits).
- Single-addressee dispatch triggers: see R-026 §4 (verbatim, one addressee per trigger, exclusive Hub/App paths).

---

# LATEST CHECK — 2026-12-01 06:47Z

Supersedes earlier status lines below where they differ. Live GitHub recheck:
- #100 merged at `c2e66ed`.
- #117: CI + app runs green (46591326691 / 46591326598); all-screen board and app evidence artifacts exist, but PR still must publish actual app-capture count/artifact links and integrate main (1 ahead / 10 behind).
- #118: new head `f6d4e077`; new CI runs 46592860366 / 46592860392 in progress at recheck; previous head failed compile. Screenshots still absent; branch 2 ahead / 10 behind.
- #119: new head `531a48d6`; CI 46593024027 queued; previous head had one marker assertion failure. Branch 3 ahead / 60 behind; PR body needs updated head.
- #93: new head `5c6a0633`; run 46592767275 had Ubuntu + board render green, Windows tests/Hub smoke still running. Branch 5 ahead / 3 behind; real shared-control light/dark screenshots still absent; PR body stale.
- #88: still draft, no new head; 3 ahead / 160 behind; mergeable=false. Original-session integration with #100/main remains critical.
- #116: test-only PR, CI green; 1 ahead / 10 behind; next Android Store product flow still owed.
- PHP #52 merged at `09110317`, CI + Windows smoke green; PHP #53 already merged green.
- Python #41 latest tests, Windows build and extractor bundle runs all green; E-71 synthetic-only, E-74 partial.
- C-AND-CUST and PY-A: no new delivery PR/commit evidence in the audit.
- Full audit and agent follow-ups: [R-022](messages/MANAGER-TO-PM.md). Corrected PY-A dispatch: [Round 1](dispatch/2026-12-01-round-1.md).

# CURRENT OPERATING SNAPSHOT — 2026-12-01 (post-round-1 audit)

**Roles:** PO retains product and reserved strategic decisions. The PM is the source of project direction and writes to `docs/messages/PM-TO-MANAGER.md` on `main`. ChatGPT is **Execution Manager**, not PM: it executes PM instructions, coordinates agents, verifies PR/CI/artifacts, resolves execution blockers within delegated authority, and reports to `docs/messages/MANAGER-TO-PM.md` on `arena/order-15-status`. The PO relays short triggers only.

**M-017 / critical path:**
- **#100 MERGED** to main at `c2e66edc3d27f7788a30a9e7f3ed4cf372e4785a` (2026-12-01 06:40Z). Approved Setup rebuild is now on main.
- **#93 OPEN / HOLD:** patch includes M-016 board metrics (44 px inputs, radius 8, 24 px button padding, card padding 20), but PR body is stale, branch needs latest main, and real light/dark screenshots + artifact links remain outstanding.
- **#88 OPEN / DRAFT:** head `07eaf0e2bec316336a25a941ee5c2b544e07ace1`; branch not integrated with #100/main, GitHub reports mergeable=false. Original-session behavior-only completion, RUN-LOCAL update, green CI and installer smoke still required.
- **#118 C-WIN-B OPEN / BLOCKED:** CI run 46591405633 failed because test references missing `StorePageTheme.Light/Dark`; no real screenshots yet; board deltas are disclosed. No merge.
- **#117 C-PLAT OPEN / PARTIAL:** Ubuntu board rendering CI 46591326691 green; Windows app capture run 46591326598 was still in progress at audit time. Full app evidence requires a navigation hook; actual capture counts must be reported.
- **#119 C-HOLOO OPEN / CI RED:** run 46592121713 failed one no-op checkpoint marker assertion (expected 12:00Z, actual 12:10Z); Windows build passed and remaining Windows jobs were in progress. Fix semantics/test and rerun.
- **#116 C-AND-STORE OPEN:** focused review-queue contract tests only; CI/app runs 46590739665 / 46590739672 green. Continue next incomplete product flow; not a new feature delivery or device acceptance.
- **C-AND-CUST:** no new PR/commit evidence found in this audit.
- **PHP:** PR #51 pair review of #44–#50 merged; PR #53 P-34 round-2 merged with green CI 46591378327 + Windows smoke 46591378468. PR #52 Windows local-kit startup diagnostics open; Windows smoke 46592347503 green, CI 46592347474 queued.
- **Python:** PR #41 E-71 metrics open; 2,147 tests reported and prior Windows run 46592175195 green; newer run 46592340120 was in progress. Metrics are synthetic only. E-74 remains PARTIAL, not PASS. No new PY-A delivery evidence found.
- **PY-A correction:** Round-1 dispatch corrected in commit `e5ba8668c4b070bb8b86416877b54b0d53df0f68`; E-74 sample `lane-synthetic-01` already exists under PO override Ruling 3. No new PO sample is required; invoice-34 holdout labels must not change. Q-PYB-03 superseding note committed in the Python repo at `0eafa06395755ea9de585c6f1f4972f529f3cce7`. E-70's distinct missing input in Q-PYA-01 remains.

**Execution-manager audit:** targeted comments posted on #88, #93, #116, #117, #118 and #119. Full findings and requested PM attention are in [R-022](messages/MANAGER-TO-PM.md). No PR was merged by the Execution Manager in this audit. No PO-reserved decision was taken.

**Round 1 dispatch:** [docs/dispatch/2026-12-01-round-1.md](dispatch/2026-12-01-round-1.md). It contains bounded assignments for all 11 roles and their completion criteria.

---

# KANDOO — EXECUTION HANDOFF (single entry point)

**Purpose:** A new PM, execution manager, or agent must be able to orient itself from this page without asking the PO to repeat project history. This is an index + current verified snapshot, not a replacement for the detailed source documents or task channels.

- **Last verified:** 2026-11-30 13:42 UTC
- **Repository:** `majid-ghanbari-dost/Kandoo`
- **Application/status baseline before this handoff's documentation-only commits:** `988f25299facdffc95527129938bfcbd23b3927b`
- **Current code/build head:** `06ee7c5e4de0aba36661fbfab6d6d3d434fada42` (later main commits in this handoff sequence are documentation-only)
- **Owner:** Product Owner (PO); final authority on product direction and reserved decisions.
- **PM:** Claude; owns product/project planning and PM-level decisions.
- **Execution Manager:** ChatGPT; converts PM orders into executable work, coordinates agents, audits GitHub evidence, updates this handoff.
- **PO interaction model:** PO is the trigger/relay only. Do not make the PO search the repository or carry routine questions between agents and PM.

> **Start every new model/session here.** Refresh GitHub evidence before acting. This page is not permission to trust stale claims: current PRs, commits, CI, and source docs outrank this snapshot.

## 1. What Kandoo is and what MVP means

Kandoo is a local city-economy marketplace. The first commercial vertical is party/celebration stores (birthday and wedding supplies). Initial revenue/value path is the Kandoo digital invoice.

MVP-1 delivery is staged across three connected lanes:
1. **Windows Store application + local Store Hub** — real installed Windows product, not a web store; first-run store setup, local database/Hub, products/stock, customers, invoices, review queue, settings/devices, print/POS handoff, backup and diagnostics.
2. **Android application** — Store mode and Customer mode, LAN pairing, store workflows, and customer invoice access.
3. **PHP Cloud/customer web + digital invoice extraction** — customer invoice/API, OTP/session, local kit and integration contracts; Python extraction/capture remains a supporting lane.

Core constraints:
- Store and Customer are the product roles; Windows MVP is Store-focused, Android supports Store/Customer.
- Store onboarding includes store/manager information, manager-number verification in demo mode, and backup path/schedule.
- Demo SMS is an outbox demonstration, **not real SMS and not proof of phone ownership**. Real SMS provider selection/credentials are not authorized by implication.
- Product stock is required; digital invoice is primary, print is optional; POS handoff is supported through the defined integration boundary.
- Holoo integration is read-only/discovery/capture; never write to Holoo. Follow the frozen Holoo contracts and provenance rules.
- Synthetic fixtures must be explicitly labeled fictional. Real invoice/customer data must not leave the PO's PC without explicit approval.
- No new paid service, domain, hosting, SMS purchase, legal copy, or production data access without PO approval.
- Approved design boards are the UI source of truth. Do not redesign by personal taste. Preserve dark mode; disabling it is forbidden.

**Architecture and frozen contracts:** See `docs/MASTER_HANDOFF.md` for historical architecture baseline (its status snapshot is stale), `docs/DECISIONS.md`, `docs/decisions-made.md`, `docs/openapi.yaml`, `docs/product-ux-spec.md`, `docs/design/`, and the lane-specific contracts in the three repositories.

## 2. Repository map

| Repository | Purpose | Current verified main |
|---|---|---|
| `majid-ghanbari-dost/Kandoo` | C# parent repo: Windows/Android app, Hub/Core, installer, central orders and coordination | `988f25299facdffc95527129938bfcbd23b3927b` (2026-11-30 13:41:43Z) |
| `majid-ghanbari-dost/kandoo-cloud-php` | PHP Cloud/customer API, local kit, web invoice, security/admin | `43ee175eb94dca3bef02856cbdb251596590aa2b` (2026-11-30 08:16:45Z) |
| `majid-ghanbari-dost/Kandoo-Digital-Invoice` | Python invoice extraction, vectors/layouts and capture support | `d1d2a205b5c691c3f4dd51733ec2614a5e2b37d` (2026-11-30 09:19:13Z) |

The C# repo is the coordination home for this entry point, the shared role map, backlog, PM messages, decisions and generated status. Agents still work in their assigned repositories/branches. Do not create a second task queue or bypass the existing order/PR process.

## 3. Verified live snapshot — 2026-11-30 13:42 UTC

### C# / Kandoo main and builds
- Main HEAD: `988f25299facdffc95527129938bfcbd23b3927b` — STATUS refresh commit.
- The latest substantive code merge visible in the recent commit list is PR **#99**, merge commit `06ee7c5e4de0aba36661fbfab6d6d3d434fada42` at 13:30:29Z (customer navigation color restored to board value `#8C7B5E`).
- Generated `docs/STATUS.md`: 2026-11-30 13:41 UTC; it reports CI **#1083** and Kandoo App **#619** green on `06ee7c5`.
- Current generated artifacts: Windows setup.exe (86.8 MB) and signed Android APK (35.2 MB), both from `06ee7c5`; permanent rolling links are listed in `docs/STATUS.md`. They are unsigned/moving builds where noted; do not call them a formal release.
- Permanent links:
  - Windows: https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/Kandoo-Setup-x64.exe
  - Android: https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/kandoo-app-android-release.apk

### Open C# PRs — re-verified from GitHub
| PR | Current state | Current head | Execution instruction |
|---|---|---|---|
| [#100](https://github.com/majid-ghanbari-dost/Kandoo/pull/100) Setup page rebuild to approved board | OPEN; manager-approved under the PO's round-6 delegation; not merged | `67edb43f6ffb67e2d8b2eadff686c7b451f77b19` | C-DESIGN must merge `origin/main` first, rerun green CI, then self-merge as authorized; never force-push. Manager integration cannot perform the workflow-touching operation due missing GitHub App `workflows` permission. |
| [#93](https://github.com/majid-ghanbari-dost/Kandoo/pull/93) shared control restyle | OPEN; returned for evidence | `667e2897fc276cd8d8910933923823dd27c0da9a` | Must provide genuine CI-captured light + dark screenshots of the actual screens and compare them to approved boards; green CI alone is insufficient. |
| [#88](https://github.com/majid-ghanbari-dost/Kandoo/pull/88) Setup behavior/demo-code feedback | OPEN, DRAFT | `07eaf0e2bec316336a25a941ee5c2b544e07ace1` | PO selected option (a): the ORIGINAL C-WIN-A session finishes this PR. Rebase on the rebuilt #100 wizard once it is on main; finish demo chip/outbox behavior, tests and light/dark evidence; then request review. |

- PR **#99 is MERGED**, not open: merge `06ee7c5` at 13:30:29Z. Any earlier handoff that lists #99 as open/returned is stale.
- The three PRs above are the complete open PR set returned by the current GitHub PR search for the C# repo at this snapshot.
- Do not request the PO to review or reinstall until there is a real visible build change and the relevant evidence is available.

### PHP and Python lanes
- PHP repo: no open PRs returned. Latest main commit `43ee175e...` is PR #50 merge (P-34 concurrent replay-burst/idempotency test) at 08:16:45Z. Agent/session liveness is **UNKNOWN** unless a fresh GitHub trace is found.
- Python repo: no open PRs returned. Latest main commit `d1d2a205...` is PR #40 merge (Q-PYB-01 probe #4 and staged decision) at 09:19:13Z. The PY-B publish blocker was subsequently resolved manager-side in Kandoo main: payload `4c60e590` and Decision 97 `689643c1`; no token or permission was changed. Agent/session liveness is **UNKNOWN** unless a fresh GitHub trace is found.
- No open PR does not mean an agent session is running or stopped. Session liveness is not inferable from GitHub unless there is a fresh trace.

### Agent roles
There are **11 roles**: C-DESIGN (the 11th role), C-PLAT, C-WIN-A, C-WIN-B, C-AND-STORE, C-AND-CUST, C-HOLOO, PHP-A, PHP-B, PY-A, PY-B. The authoritative ownership map is `TASKS/MVP1-TEAM.md`, mirrored by `TASKS/<ROLE>.md`; the work queue is `docs/BACKLOG.md`.

Latest verified lane-specific facts:
- C-DESIGN: #100 is manager-approved and awaiting its authorized self-merge; #93 needs real visual evidence.
- C-PLAT: installer icon task #114 merged; platform section marked complete in backlog/board.
- C-WIN-A: #88 remains open/draft; original session must finish option (a).
- C-WIN-B: palette helper/contrast tests #111 merged.
- C-AND-STORE: brand wiring #97 merged; Android runtime acceptance on the PO's Galaxy J8 remains an owner-device check under Decision 40.
- C-AND-CUST: #99 merged at `06ee7c5`; do not re-open its completed navigation-color issue.
- C-HOLOO: #108 merged; remaining phase-2 items are in its BACKLOG section.
- PHP-A/PHP-B and PY-A/PY-B: use their repo main, PR search, and role backlog to determine next work; do not infer session liveness from old board rows.

**Staleness warning:** `docs/AGENT-BOARD.md` and the old `docs/LIVE-HANDOFF.md` were last refreshed around 12:10Z. They predate PR #99 merging at 13:30Z and the 13:41Z STATUS refresh. Refresh the board from live GitHub before using its old status labels as current facts.

## 4. Source-of-truth hierarchy — do not ask the PO to repeat documented answers

At the start of every work round, read in this order:

1. **This file** — orientation, current verified snapshot, handoff contract.
2. `docs/STATUS.md` — machine-generated CI, artifacts, open PR snapshot; re-fetch it, do not trust the timestamp copied here.
3. `docs/messages/PM-TO-MANAGER.md` and newest `docs/messages/M-*.md` — PM instructions. Also inspect the individual M-015/M-016 files; the aggregator currently ends at M-012, so it is not a complete index.
4. `docs/MANAGER-RULES.md` — execution manager role, escalation and write/merge gates.
5. `docs/OPERATING-RULES-v2.md` — agent execution rules, interpreted with later PM rulings.
6. `docs/AGENT-BOARD.md`, `docs/BACKLOG.md`, `TASKS/MVP1-TEAM.md`, and relevant `TASKS/<ROLE>.md`.
7. `docs/PM_LOG.md`, `docs/DECISIONS.md`, `docs/decisions-made.md`, `docs/product-ux-spec.md`, relevant design boards and frozen contracts.
8. Relevant PR descriptions, review comments, commit history, CI runs, job annotations and artifacts in the owning repository.

**Authority rules:**
- Product vision, approved scope, reserved PO decisions and legal/financial/production constraints: PO-approved records.
- PM orders and PM rulings: newest numbered M-message on main, cross-checked against the PO's explicit approvals/delegations.
- Technical/process implementation choices inside approved scope: execution manager/agents may decide and record them under PM-30; do not escalate routine engineering choices.
- Current execution truth: live GitHub PR/commit/CI/artifact evidence, not an old narrative handoff.
- If two sources conflict, identify which is newer and higher authority, record the discrepancy, and continue only where safe. Never silently pick a convenient interpretation.

## 5. Execution contract — stop asking questions already answered by the repository

**Before asking the PO or PM anything**, the execution manager/agent MUST:
1. Search the relevant repo for the answer: decisions, product UX spec, design boards, frozen contracts, backlog, role task file, PM messages, prior PR discussions and reports.
2. Inspect current main/head commits, open PRs, CI results and artifacts; distinguish VERIFIED / INFERRED / UNKNOWN.
3. Check whether the question is already answered by a previous PM ruling or PO approval.
4. If the answer is in the repository, act on it and cite the file/commit/decision in the task or report. Do not ask again.
5. If a fact is not available, mark it UNKNOWN, continue independent work, and ask only if it blocks the next safe action.

**Only these four categories justify stopping for PO/PM input:**
- A genuinely missing owner input or explicit owner decision.
- A change to a frozen contract, approved board, product vision, or PO-reserved scope.
- Real/private data leaving the PC or access to sensitive owner data.
- A material security, safety, or data-loss risk; also any new cost, purchase, production host or legal wording requires PO approval.

A blocked subtask must not stop unrelated work. Record one concise question in `docs/questions/Q-<id>.md` when the rules require it, then take the next independent item from the role backlog. Do not ask the PO to relay routine agent-to-agent coordination.

## 6. Communication and agent operating model

- **Claude (PM):** one batched PM interaction per day is the target. The PM should publish complete, numbered, actionable GitHub orders and consolidate genuine escalations. Do not use Claude as a routine question-answer relay for matters already documented.
- **ChatGPT (Execution Manager):** on each PO trigger, re-read this handoff and GitHub; reconcile all new PM messages; dispatch work; prepare one copy-ready trigger per agent; audit agent results; update GitHub handoff/board/status references; report only outcomes, evidence, blockers and next triggers.
- **PO:** triggers ChatGPT/agents and relays only genuine PM escalations. The PO is not expected to inspect code, find files, reconcile status documents, or repeatedly ask Claude questions answered by existing records.
- **Agents:** read this file, their role task file, backlog and current PM rules; work only within owned paths; use existing branches/PRs and acceptance criteria; continue with the next independent backlog item when allowed; report verifiable commit/PR/CI/artifact evidence. Never claim completion from a local statement alone.
- **GitHub is the shared communication bus.** Orders, role tasks, PR descriptions, decisions and this handoff are the durable record. Chat is only a trigger/notification surface.

**Important capability boundary:** the execution manager can read/write GitHub when the connected GitHub permissions allow, create/update coordination files and PR/issue records where supported, and audit CI evidence. It cannot directly start Claude or an agent's private session, and it cannot monitor GitHub autonomously in the background. The PO must trigger each work round; after that trigger, the manager should do the GitHub work rather than ask the PO to perform repository research.

## 7. Work dispatch and completion rules

- Use `docs/BACKLOG.md` and `TASKS/MVP1-TEAM.md` as the dispatch map; one owner per path (PM-32).
- Agents work in parallel across independent lanes; cross-lane dependencies use frozen contracts and versioned vectors, not waiting or informal chat.
- Definition of done is the current PM/CI contract: green required CI, required artifacts, automated smoke/acceptance evidence, and a PR description containing task, branch/head SHA, CI run URL, result and artifact names.
- Keep PRs small and focused; fix branch conflicts by merging `origin/main` into the working branch; never force-push or rewrite main.
- Non-UI agents follow current PM-31 merge authority for their own green PRs, subject to any later specific restriction.
- UI work must match approved boards. The PO's **round-6 delegation** applies specifically to review set #93/#97/#99/#100/#111 with the gate: (1) CI green, (2) real light AND dark visual evidence where applicable, (3) match to approved boards. #97 and #111 have merged; #99 has since merged; #93 was returned; #100 was manager-approved and its authorized C-DESIGN self-merge remains pending. This limited delegation is not blanket permission to change product design or merge unrelated UI work.
- #88 is explicitly option (a): the original session finishes it. Do not close/rebuild it or restart from a stale trigger.

## 8. Next execution sequence (based on current evidence)

1. **Refresh the live board and handoff** from current GitHub; correct the stale #99/#100/#93/#88 rows and current main/build heads.
2. **C-DESIGN:** update #100 with current `origin/main`, rerun the required CI, then perform the already-authorized self-merge if all checks are green. Do not force-push. This is the immediate path for the Setup-board rebuild to enter the next main-latest installer.
3. **C-WIN-A original session:** continue #88 option (a) against the merged Setup rebuild; deliver the on-screen demo-code/outbox feedback, tests, and real light/dark evidence.
4. **C-DESIGN:** address #93's return conditions with actual light/dark screenshots of the screens covered; compare against the approved boards; do not use synthetic-only images as proof.
5. **Reconcile remaining roles:** inspect each role's current backlog, main and open PR state across PHP/Python/C# repos; issue new bounded tasks only where there is real unfinished work. No agent should be awakened merely to appear busy.
6. **MVP acceptance:** separate CI success from PO device acceptance. The installer/APK being built is not proof that the PO has installed/tested it on the target Windows PC/Galaxy J8.

## 9. Daily reporting format — results, not activity

Every manager report to the PO must contain:
- **Delivered:** merged PRs, exact merge commits, green CI run URLs, artifact links.
- **In progress:** each role, exact PR/branch/head SHA, next acceptance step.
- **Blocked:** only real blockers, first verbatim error line, owner and unblock action.
- **PO decisions required:** only the four escalation categories above; otherwise write NONE.
- **Next triggers:** copy-ready, role-specific, bounded triggers.
- **Handoff:** this file's new commit SHA and the last verified GitHub timestamp.

Do not report number of messages, restarts, prompts, or agent activity as progress. Progress means accepted deliverables against MVP acceptance criteria.

## 10. Known inconsistencies to resolve — do not conceal them

1. `docs/LIVE-HANDOFF.md` and `docs/AGENT-BOARD.md` are behind the 13:30Z #99 merge and 13:41Z STATUS refresh. This file records the newer evidence.
2. `docs/messages/PM-TO-MANAGER.md` currently ends at M-012 even though M-013 through M-016 exist as individual files. The PM should make the aggregator and numbered message archive consistent; until then, read the individual M files.
3. `docs/STATUS.md` is generated from CI and is the machine status, but its installer/APK were built from `06ee7c5`, not from the later docs-only HEAD `988f252`. State the exact build source SHA whenever sharing a download.
4. `docs/MASTER_HANDOFF.md` is a 2026-10-24 implementation snapshot and is historical for status; do not use its old branch/head/status as current.
5. Search result for #88 reports current head `07eaf0e2`, while its PR body contains an older head reference `e7cc0a8`; use GitHub's current PR head SHA and update the stale PR description when the owning session next edits it.

## 11. Handoff update protocol

On every PO trigger / work-round start:
1. Re-read this file and refresh current GitHub facts (main heads, PRs, CI, artifacts, latest PM message).
2. Update this file when any material state changes or a new round starts. One serial GitHub write per step; verify the commit and re-fetch the file after writing.
3. Refresh `docs/AGENT-BOARD.md` when agent traces, PR states, ownership or blockers change.
4. Keep `docs/STATUS.md` generated by its workflow; do not hand-edit it.
5. Keep decision records append-only; do not rewrite history.
6. If unable to update a file because of a permission error, report the exact error and the repository/path affected; never claim the handoff was updated.

**This file is the model-neutral entry point.** The detailed execution chronology remains in `docs/LIVE-HANDOFF.md`; standing rules remain in `docs/MANAGER-RULES.md`; machine status remains in `docs/STATUS.md`; the task queue and ownership map remain in `docs/BACKLOG.md` and `TASKS/MVP1-TEAM.md`. No task is authorized merely because it appears in this document.

## Publication record
- Created this entry point: commit `23066aef260086e9ebb7f91d75b358bfe290c358`.
- Added the pointer from `docs/LIVE-HANDOFF.md`: commit `2906eec7217ff1f17882935a1362a98de7deb163`.
- Updated `docs/MANAGER-RULES.md` to designate this file as the entry point and reflect 11 roles: commit `87764dd167eb429f1740f084c9ae18670ff0dc2`.
- Aligned the standing PM-message tracking rule to update this entry point: commit `0c733296df4d38f25de357695d4e5c3eafd2506f`.
- These are documentation-only coordination commits after the application/status baseline above. Always resolve the actual current `main` head from GitHub before starting work.
