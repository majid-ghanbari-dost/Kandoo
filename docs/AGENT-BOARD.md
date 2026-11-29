# KANDOO — AGENT BOARD (10 roles)

Per-role live board, maintained by the exec-manager. Complements the machine truth `docs/STATUS.md` (PM-33). Owned paths follow PM-32 (`TASKS/MVP1-TEAM.md`, mirrored in `TASKS/<ROLE>.md`, commit `e4bc8eb9`); the work queue is each role's section in `docs/BACKLOG.md`.

Status values: **ACTIVE** (fresh GitHub trace), **IDLE** (last trace old, no open PR — pending owner trigger), **UNKNOWN** (no GitHub signal; session liveness is owner-known). Every row carries evidence. Board date: 2026-11-29 ~11:37Z (GitHub re-verified + owner session screenshot ~15:00 Tehran).

**Owner-confirmed session state (2026-11-29): only C-AND-CUST, C-AND-STORE, PY-A hold unmerged work; all other lanes are merged and idle — dispatch triggers issued in owner chat (merge-first ×3, standard M-014 §6 ×7).**

| Role | Repo | Owned paths (PM-32) | Last GitHub trace | Evidence | Status |
|---|---|---|---|---|---|
| C-PLAT | Kandoo | `.github/workflows/`, `scripts/`, `packaging/`, `src/Kandoo.Hub*`, `src/Kandoo.Core*` | PRs #63 (10:12Z) + #65 (11:03Z) merged 2026-11-29 — replication-exception retryable fix + CI cancel-race fix; OperationLogWriter (PR #60) Redact bug pending as next item | merge commits `9a79a07f`, `5d9bb2c`; Q-REVIEW-PR60-2 via PR #69 | IDLE — work merged; owner: session idle — pending owner trigger (Q-REVIEW-PR60-2 bug first) |
| C-WIN-A | Kandoo | Setup / Role / Review / Invoice / Invoices pages under `src/Kandoo.App/` | PR #46 merged (per R-017 §3); no fresh trace after | R-017 §3 | IDLE — owner: session idle; restart = fresh session + pure standard trigger only (R-017 remedy; no owner-side topics in agent sessions) |
| C-WIN-B | Kandoo | Products / Customers / Return / Settings / Devices / States / Accounting pages | PRs #64 (10:06Z) + #66 (10:21Z) merged 2026-11-29 — LAN IPv4 selection + RUN-LOCAL gate; phone-PII redaction; reviews #67/#68 PASS | merge commits `5b406dfb`, `e1848b7a` | IDLE — work merged; owner: session idle — pending owner trigger |
| C-AND-STORE | Kandoo | Android store app phone screens, APK pipeline | PR #54 OPEN since 08:41Z — outbox replay hardening; pair review PASS (#73 merged 10:56:43Z); author-reported CI PASS (runs 46244428389 + 46244428381) | Kandoo PR #54, PR #73 | ACTIVE — unmerged work; PM-31 self-merge trigger issued 2026-11-29 |
| C-AND-CUST | Kandoo | Customer mode and customer screens (C-92, C-97 customer boards) | No open PR / no fresh 2026-11-29 trace on GitHub at 11:33Z | no PR found (re-listed ~11:33Z) | UNKNOWN on GitHub — owner: session holds unmerged work; trigger issued (publish + PM-31 self-merge, then PM-36 continue) |
| C-HOLOO | Kandoo | Holoo connector, shadow store (C-93 and follow-ups) | PR #56 merged 10:32:47Z — ModeB issue-flow unblock + E2E Hub/Capture tests; pair review #71 PASS (zero defects) | merge commit `741536ee`, PR #71 | IDLE — work merged; owner: session idle — pending owner trigger |
| PHP-A | kandoo-cloud-php | P-36 customer web page v2, local kit, P-32 admin page | PR #10 OPEN since 2026-11-28T16:15Z — P-36 mobile receipt fidelity + print test, head `3ea92e0` | kandoo-cloud-php PR #10 | IDLE (owner) — PR #10 still open on GitHub: self-merge per PM-31 first, then next BACKLOG item (PM-36) |
| PHP-B | kandoo-cloud-php | P-30 / P-31 / P-33 / P-34 — API, security, host kit | PR #21 OPEN since 06:56Z — P-34 admin-path load measurement, head `140258e`; head CI GREEN (run 46235740602, `mergeable_state=clean`) | kandoo-cloud-php PR #21, R-017 §2 | IDLE (owner) — PR #21 green: self-merge per PM-31 first, then next BACKLOG item (PM-36) |
| PY-A | Kandoo-Digital-Invoice | E-74 re-score both rasters, E-70 onboarding, E-73 capture | PR #24 OPEN since 08:52Z — ANY-AGENT symlink-intake hardening, head `b4fd846c`; all required checks PASS (runs 46246318572 / 46246318620 / 46246318585) | Digital-Invoice PR #24 | ACTIVE — unmerged work; PM-31 self-merge trigger issued 2026-11-29; E-70/E-74 stay BLOCKED on owner input (Q-PYB-03, Q-PYA-01) |
| PY-B | Kandoo-Digital-Invoice | E-72 vectors, E-71 layouts | PR #17 merged 2026-11-27T08:19Z (E-72 r3 + E-71) | R-016 §4 | IDLE — owner confirms idle — pending owner trigger |

## Cross-cutting
- Any-agent lanes: `arena/cf4a7716-kandoo` merged review PRs #67–#74 (2026-11-29 10:21–11:07Z); NEW lane `arena/aa93f729-kandoo` opened PR #75 at 11:31:32Z (board-text gates Products/Product-v2/Pair + Q-C96-02 addendum 2) — author self-merges per PM-31 when green.
- Restart dispatch = standard trigger (M-014 §6 + `TASKS/<ROLE>.md`); owner chat 2026-11-29: merge-first triggers ×3 (C-AND-CUST, C-AND-STORE, PY-A), standard ×7 (C-PLAT, C-WIN-A, C-WIN-B, C-HOLOO, PY-B, PHP-A, PHP-B). No agent may idle (PM-36).
- Work queue: `docs/BACKLOG.md` (per-role sections + "ANY AGENT" pool). No UNOWNED sections (R-016 §3).
- Blockers / open questions: `Q-C97-01` (PM ruling pending, non-blocking), `Q-C96-01` (screenshot half), `Q-C98-03` (invoice-list Hub API), `Q-PYB-03` + `Q-PYA-01` (E-74 0/14, E-70 labels — owner input), `Q-PYB-01` (token-scope publication limit), Q-REVIEW-PR60-2 bug 1 (C-PLAT fix), CI residual race (Q-REVIEW-PR65 — SHA-unique group or accept+document).
- Watch item: none red — `CI` #872 + `Kandoo App` #447 green on `5d9bb2c` (STATUS blob `402286fa`); permanent `main-latest` release published 2026-11-29.
