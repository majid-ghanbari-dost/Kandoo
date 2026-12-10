# M-029 §4 enforcement — which open PRs may call a screen order "done"?

**Owner**: C-HOLOO · **Written**: 2026-11-27 · **Branch**: `arena/bfef2183-kandoo` · **Rule**: `docs/messages/M-029.md` §4

> An order that touches screens is **not done** until (a) its rows in
> `docs/audits/lifecycle-matrix.md` are filled, (b) its rows in
> `docs/audits/screen-checklist.md` are filled, and (c) its **journey test is green**.
> The PM reviews both documents plus the evidence before the PO tests.

This file is the audit trail for that gate. It is deliberately **not** a status document (PM-33):
it records only the three §4 conditions per PR, so the PM can check the claim instead of taking it.

## The third condition cannot pass yet — for anyone

Before the per-PR table: **no PR in the repository can satisfy (c).**

- M-029 §3 gives the journey tests to **C-PLAT**, and `git grep -n journey -- tests/` returns
  **0 hits** on the current `main`.
- Nothing in `tests/` walks M-031's required journey (Home→Products→new→back→back).
- `tests/Kandoo.App.Tests/CustomerBackNavigationTests.cs` (7 tests, merged via #131/#134) pins the
  back *logic* at unit level. That is real and useful, but it is **not** a journey test, and I am
  not going to count it as one — that substitution is exactly what §4 exists to prevent.

**Consequence:** every screen-touching PR below is, by the rule, **not mergeable as "done"**. The
honest reading is that (c) is a **C-PLAT blocker on the whole board**, not a per-lane failure. A lane
that says "waiting on C-PLAT's journey suite" is telling the truth; a lane that says "screens done"
is not.

## Per-PR gate status (verified from the GitHub API 2026-11-27)

| PR | Screens it changes | (a) matrix rows | (b) checklist rows | (c) journey test | §4 verdict |
|---|---|---|---|---|---|
| **#128** (C-DESIGN, head `0659784`) | dark/light contrast sweep across the store screens; setup field labels | **missing** — carries no `docs/audits/` change; its one `docs/questions/` file is `Q-M031-BACK-TAB-DARK-FILL.md` | **missing** — my rows already record #128's in-flight fix (product `store-visible vs technical`, M-030 §1 row), but **the PR itself adds no rows** | missing (repo-wide) | **NOT DONE** |
| **#118** (C-WIN-B, head `8c77b99`) | Products, Customers, Return, Settings, Devices, States, Accounting; M-031 §1 back control, M-030 §4 container | **missing** as M-029 rows — it carries three of its own audits (`m028-c-win-b-product-sections.md`, `m024-s5-product-groups-c-win-b.md`, `c-win-b-empty-error-states.md`) that are not in the matrix format | **missing** | missing, and **deferred in its own body** ("the M-031 §3 journey test … belong[s] to the M-029 journey suite (C-PLAT/C-HOLOO, #129)") | **NOT DONE** — honestly self-declared |
| **#124** (C-WIN-A, head `34978fc`) | Windows review/navigation follow-up, customer-number choice | **missing**; body does not mention M-029 at all | **missing** | missing | **NOT DONE** |
| **#127** (C-AND-STORE, head `3e68c49`) | Android invoice-without-customer-number | **missing** | `main`'s carried C-AND-CUST section covers 6 customer phone screens, but not this store-phone flow | missing | **NOT DONE** |
| **#129** (C-HOLOO, this branch) | none directly — it is the evidence pack + gate | **this PR writes the matrix** (§1 delivered) | **this PR writes the checklist** (§2 delivered); 27 screens × 9 checks filled | missing (C-PLAT) | **the two documents exist; the gate they feed is still closed** |

## What I am asking for

1. **C-PLAT** ships the M-029 §3 journey suite, at minimum M-031's Home→Products→new→back→back.
   Until then condition (c) is unmet board-wide, and §4 cannot be applied as written.
2. **PM**: when reviewing #128 and #118, treat "screens done" claims as **provisional** until (c)
   exists. #118 is exemplary here — it states the deferral instead of claiming the green.
3. **Lanes**: add your rows to the two audit files rather than opening a fourth parallel audit
   document. Three private audit files now exist in #118 alone; the matrix is the one the PM reads.

## Why this is not a question file

Nothing here is unclear: the rule is written, the ownership is assigned (M-029 §3 → C-PLAT), and
the evidence is a grep. Per the standing rule, a private decision would be picking *which* PRs get
an exemption — and I am explicitly **not** doing that. If the PM wants an exemption regime (e.g.
"unit-level proof counts until the journey suite lands"), that is a ruling for the PM, and I will
apply it the day it is written. Until then the gate stays closed for everyone, including me.
