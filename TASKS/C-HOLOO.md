# TASKS/C-HOLOO — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Active dispatch — M-048 (loaded by the exec-manager, 2026-12-21 ~14:46Z)

**Read `docs/messages/M-048.md` on main first — it is the authoritative task text; this block only records its live state and your remaining role.**

- **Task:** ONE-line fix in `scripts/AuditScreens.helpers.ps1`, function `Send-AuditScroll` (wheel delta vs the `uint data` P/Invoke). **State on GitHub: the fix is ALREADY APPLIED on the PR branch** — commit `1b3ee50a4423c8c1d307272082ee45c85fd52add` (2026-12-21T10:09:29Z) applied M-048's first option exactly: `[AuditNative]::mouse_event([AuditNative]::MOUSEEVENTF_WHEEL, 0, 0, [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]-120), 0), [UIntPtr]::Zero)` with the inline M-048 comment; the P/Invoke keeps `uint data`. Applied by the executive manager per R-055 §4 / R-056 §3, because this lane's session cannot push to `arena/bfef2183-kandoo`.
- **Branch head:** `dc040d80a2258c624727925b11d583bc93a58087` (PR #129 head, `mergeable_state: clean`). Two zero-delta CI re-trigger commits (`e4ea3c90`, `dc040d80`) sit on top of the fix; the PR diff vs main is exactly the M-048 one-line fix and nothing else.
- **CI acceptance (the outstanding leg):** ZERO check runs are registered on the current head (probes ×3 across R-057 §2 / R-058 §2 and this round's re-probe). Until a run registers there is nothing green or red to claim; the owner-side lever is documented in R-058 §4 (Actions permissions, or the next real `origin/main` merge onto the branch — precedent: the Nov-27 episode self-healed that way).
- **Your remaining role — the M-048 Report, posted as ONE comment on PR #129 (PM-33):** (1) the head SHA; (2) every check run with URL and result; (3) the new `AUDIT_DONE screens=… failures=…` line from the next `docs/evidence/<sha>/diagnostics/capture-output.txt` once a CI run registers. The newest evidence on the branch is still PRE-fix (`docs/evidence/bf371dd/diagnostics/capture-output.txt`, run 50525303769, `AUDIT_DONE screens=0 failures=4`) — do not cite it as post-fix proof. If no run exists when you check, say so honestly; never claim green or red without an opened run URL.
- **Do NOT push to `arena/bfef2183-kandoo`** — you cannot (R-055 §4), and nothing else may change there; the report comment is your only write surface for this dispatch.
- **Known, NOT yours (verbatim M-048):** the `AUDIT_SEED invoice N: … 500` seeding failure is a real Hub bug (a typed number `09120000101` rejected by `PhoneNormalizer`); the PM fixes it in the Hub on `pm/fix-hub-start-and-phone`; it reaches #129 when that lands on main and the branch is updated. Do NOT change `$CustomerPhone` to hide it.
- **Scope stop:** no threshold, gate, baseline, `src/`, workflow, or `Capture-AuditScreens.ps1` change. Anything beyond the M-048 report needs a fresh PM order.
- **Stop condition:** after posting the M-048 report comment on #129, this dispatch is done — return to the ordered standing work below (PM-36).

## Working repo and paths
- Repo: `majid-ghanbari-dost/Kandoo`.
- Paths you own (PM-32, unchanged): Holoo connector, shadow store, capture path integration (C-93 and follow-ups).
- Wiring into `src/Kandoo.Hub*` goes through a PR to C-PLAT's branch per Decision 39, never a direct commit.
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your section **C-HOLOO** in `docs/BACKLOG.md` on `main`, top to bottom:
1. Phase 2 of C-93: incremental sync and shadow store tables, schema-version detection.
2. Import of recent invoices into the review queue with provenance; unverified stock marking.
3. Consent screen text and the setting for the read-only connection (position per UX spec, ask if unresolved).

## Context
- Phase 1 merged (PR #24, 2026-11-27T08:37Z): fingerprint-gated delta sync `HolooIncrementalSync.cs`, durable `SqliteHolooShadowStore` + consent records, real-H1-6 `HolooMapper`; Decisions 37-39 record the lane's standing choices.
- The capture-folder → review-item bridge exists (`Kandoo.Capture`, Decision 39); Holoo live stays OUT of MVP-1 (support role for D1).

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, merges.
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **PM-31** (merge your OWN green PRs into `main`; merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
