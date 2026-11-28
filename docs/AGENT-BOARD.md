# KANDOO — AGENT BOARD (10 roles)

Per-role live board, maintained by the exec-manager. Complements the machine truth `docs/STATUS.md` (PM-33). Owned paths follow PM-32 (`TASKS/MVP1-TEAM.md`, mirrored in `TASKS/<ROLE>.md`, commit `e4bc8eb9`); the work queue is each role's section in `docs/BACKLOG.md`.

Status values: **ACTIVE** (fresh GitHub trace), **IDLE** (last trace old, no open PR — pending owner trigger), **UNKNOWN** (no GitHub signal; session liveness is owner-known). Every row carries evidence. Board date: 2026-11-29 (re-verified from GitHub; traces newer than the date are possible between refreshes).

| Role | Repo | Owned paths (PM-32) | Last GitHub trace | Evidence | Status |
|---|---|---|---|---|---|
| C-PLAT | Kandoo | `.github/workflows/`, `scripts/`, `packaging/`, `src/Kandoo.Hub*`, `src/Kandoo.Core*` | PRs #40 + #41 merged 2026-11-28T18:39Z / 19:01Z — replication retry/backoff + sync chip (BACKLOG item 3), permanent `main-latest` download channel (item 6), Q-C-PLAT-01 closed | main commits `7292c98`, `781897a` | ACTIVE (trace 2026-11-28 evening; session may have ended since — owner confirms) |
| C-WIN-A | Kandoo | Setup / Role / Review / Invoice / Invoices pages under `src/Kandoo.App/` | PR #28 self-merged 2026-11-28T11:07Z (Setup: make Hub startup retries safe; C-99 explicitly outstanding) | R-016 §1, Kandoo PR #28 | UNKNOWN (no trace since 11:07Z 2026-11-28) |
| C-WIN-B | Kandoo | Products / Customers / Return / Settings / Devices / States / Accounting pages | PR #25 merged 2026-11-27T09:10Z (Stage 2) | R-016 §1 | IDLE — pending owner trigger |
| C-AND-STORE | Kandoo | Android store app phone screens, APK pipeline | PR #27 merged 2026-11-27T12:05Z (pairing flow) | R-016 §1 | IDLE — pending owner trigger |
| C-AND-CUST | Kandoo | Customer mode and customer screens (C-92, C-97 customer boards) | PR #26 merged 2026-11-27T10:59Z (customer mode) | R-016 §1 | IDLE — pending owner trigger |
| C-HOLOO | Kandoo | Holoo connector, shadow store (C-93 and follow-ups) | PR #24 merged 2026-11-27T08:37Z (Phase 1) | R-016 §1 | IDLE — pending owner trigger |
| PHP-A | kandoo-cloud-php | P-36 customer web page v2, local kit, P-32 admin page | **PR #10 OPEN** since 2026-11-28T16:15Z — "P-36 mobile receipt fidelity and print test", head `3ea92e0` | kandoo-cloud-php PR #10 | ACTIVE |
| PHP-B | kandoo-cloud-php | P-30 / P-31 / P-33 / P-34 — API, security, host kit | P-34 throttle-vector ACCEPTANCE (Q-P34-02 answer) merged into Kandoo main 2026-11-28T19:19Z: vectors `docs/vectors/customer-api-throttle-v1-2-proposed.json`, client obligations in `src/Kandoo.App/Customer*`, replay tests `tests/Kandoo.App.Tests/P34*` | Kandoo main `77ff42bd` (PR #42), 860 additions | ACTIVE (lane attribution `INFERRED` from P-34 = PHP-B BACKLOG item 2; session state owner confirms) |
| PY-A | Kandoo-Digital-Invoice | E-74 re-score both rasters, E-70 onboarding, E-73 capture | PR #16 merged 2026-11-27T12:13Z (E-70..E-74 + `lane-synthetic-01`) | R-016 §4 | IDLE — pending owner trigger |
| PY-B | Kandoo-Digital-Invoice | E-72 vectors, E-71 layouts | PR #17 merged 2026-11-27T08:19Z (E-72 r3 flat-root vectors + E-71) | R-016 §4 | IDLE — pending owner trigger |

## Cross-cutting
- Restart dispatch = standard trigger (M-014 §6 + `TASKS/<ROLE>.md`); R-016 priority order: C-PLAT, C-WIN-A, PHP-A, PY-A, C-WIN-B, C-AND-STORE, PHP-B, PY-B, C-AND-CUST, C-HOLOO.
- Work queue: `docs/BACKLOG.md` (per-role sections + "ANY AGENT" pool). No UNOWNED sections (R-016 §3).
- Blockers: none filed since R-015 (R-016 §5). Open question `docs/questions/Q-C97-01.md` awaits a PM one-line ruling (non-blocking, interim per Decision 45).
- Watch item: `CI` workflow red on Kandoo main head `77ff42b` (run 46180575672); `Kandoo App` run 46180575675 was still in progress at last STATUS refresh — final state UNKNOWN. Fix duty: last merger (PM-31/PM-36).
