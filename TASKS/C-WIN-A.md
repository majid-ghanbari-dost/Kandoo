# TASKS/C-WIN-A — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Working repo and paths
- Repo: `majid-ghanbari-dost/Kandoo`.
- Paths you own (PM-32, unchanged): Setup, Role, Review, Invoice, Invoices list/detail pages under `src/Kandoo.App/` (C-96 groups 1-2) + task C-99.
- Route files touching `src/Kandoo.Hub*` go through a PR to C-PLAT's branch (path ownership), never a direct commit.
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Ordered work
Your section **C-WIN-A** in `docs/BACKLOG.md` on `main`, top to bottom:
1. Setup wizard exactly per `Setup.dc.html` (3 steps: store info / manager-number verification by SMS code / backup path+schedule) — per Q-C98-02=B the verification uses the DEMO outbox SMS code with the Persian on-screen demo note; Hub start / database / owner-session run in the BACKGROUND after step 1 with a progress indicator; first user becomes manager automatically.
2. Review queue with "what I read" beside the picture, keyboard flow, empty/error states (`Review.dc.html`).
3. Invoice issue (Mode A): product search, lines, discount, payment method, print option, customer mobile (`Invoice.dc.html`).
4. Invoices list/detail on the C-99 route: filters, SMS status, cancel/return entry (`Invoices.dc.html`). **C-99 `GET /v1/stores/{id}/invoices` is still outstanding (your PR #28 explicitly left it out; Q-C98-03=A stands): `limit` + `next_cursor` (same pattern as products), list projection (number, customer with masked mobile, date, amount, status draft/issued/cancelled, `sms_status` joined from the SMS delivery record), filters `status` + `sms_status`, "needs review" chip hidden until Mode B, tests included.**
5. Screenshot comparison against the boards for every screen above; fix the differences.

## Context
- PR #28 ("Setup: make Hub startup retries safe", head `6a50aef`) merged 2026-11-28T11:07Z — a partial setup-reliability fix, honestly scoped as NOT the wizard/C-99/screenshot work.
- Group 1 stays PARTIAL until the Setup wizard per Q-C98-02=B is built.

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, and waits for the PO to merge (never self-merge — PO directive 2026-11-29).
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **Merge policy** (PO directive 2026-11-29; supersedes the old PM-31 self-merge: open the PR green with the PM-33 description — task, head SHA, run URL, one-line result — and WAIT; ONLY the PO merges; green CI alone is not merge permission; still merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
