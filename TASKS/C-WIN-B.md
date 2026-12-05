# TASKS/C-WIN-B — standing assignment (PM-36)

**Set by:** exec-manager, 2026-11-28 (M-014 §6 execution, Decision 53). One-page standing assignment; `TASKS/MVP1-TEAM.md` stays the scope/estimate reference; `docs/BACKLOG.md` on `main` of `majid-ghanbari-dost/Kandoo` is the ordered source of your work.

## Working repo and paths
- Repo: `majid-ghanbari-dost/Kandoo`.
- Paths you own (PM-32, unchanged): Products, Customers, Return, Settings, Devices, States, Accounting views under `src/Kandoo.App/` (C-96 groups 3-4, C-94 UI).
- Branches `arena/<agent-name>/<task>` (or the paste-generated `arena/<hash>-<repo>`); tags `o17-<task>`; never move existing tags.

## Round 8 (owner real install test) — DEF-04 / DEF-06 / DEF-03 dashboard half
- **DEF-04 contrast (owner override of the board's dim values):** the dashboard wore the light-only shared
  styles while `PageStyle` flips to the dark ladder (`Ink #2B1D0E` on `DarkPage #1F1710` = 1.08:1). It now
  merges `StoreTheme.xaml` and every text pair clears 4.5:1 in light **and** dark; the changed hexes are
  listed in decision 101 for the PM.
- **DEF-06 proportions:** full-width button column replaced by a 1080 px-capped column, two-column primary
  row, three-column quick-access grid, themed panels with 12 px radius and 52 px tiles. Behaviour unchanged
  (all `x:Name`s and handlers asserted by `CWinBDashboardTests`).
- **DEF-03 dashboard half:** the project had no `<MauiFont>` item, so the registered Vazirmatn files were
  never packaged and WinUI fell back to a system font on every screen — one line fixes it app-wide; C-DESIGN
  still owns the stack policy.
- **Evidence:** `KANDOO_START_PAGE=dashboard` + a `Dashboard` entry in `tools/screenshots/cwinb-screens.json`
  (`start: true`, `env`) let a Windows host capture the dashboard in light and dark into the official
  `artifacts/design-evidence/screens/` set.

## Ordered work
Your section **C-WIN-B** in `docs/BACKLOG.md` on `main`, top to bottom:
1. Product list/create/edit per the boards and UX spec (plus/minus rows, 3 mandatory fields, auto tag).
2. Customers list/detail, Return flow, Receivables.
3. Settings and Devices (pairing code, revoke), store profile, printer/capture settings.
4. Accounting views on the C-94 summary route: sales by payment method, stock value, professional-view toggle.
5. Empty/error states for every list; RTL and title-bar buttons on the right (verify).

## Context
- Stage 1 (PR #22, Products/ProductEditor/Customers boards + Hub wire contracts) and Stage 2 (PR #25, Returns/States/C-94 Accounting v2) merged 2026-11-27 — the BACKLOG items are the completion/hardening pass: verify each screen against its board with a screenshot artifact per screen and a report line per PR.

## Never-idle protocol (PM-36)
1. When an item is merged, take the NEXT item of your section immediately — never wait for another agent.
2. Section empty → take the "ANY AGENT" items in `docs/BACKLOG.md`, then items of a section whose owner has no live session (check open PRs on the three repos).
3. Blocked → write ONE line in `docs/questions/Q-<id>.md` on `Kandoo` `main`, mark the item BLOCKED in your PR description, take the next item.
4. Conflict → the one who pushes second merges `origin/main`, resolves, pushes, merges.
5. Do not stop until the session ends. There is no "task list finished" stop.

## Rules in force
`docs/OPERATING-RULES-v2.md`, `docs/messages/M-013.md`, `docs/messages/M-014.md` on `main` of `Kandoo`. Key standing rules: **PM-30** (decide technical/process yourself; one line per decision in `docs/decisions-made.md`; consult the PM only for board/spec/vision conflicts or anything costing money) · **PM-31** (merge your OWN green PRs into `main`; merge `origin/main` into your branch first; never force-push; fix a red `main` first) · **PM-32** (ONE owner per path; touching another owner's path = PR against that owner's branch) · **PM-33** (status in the PR description: task, head SHA, run URL, one-line result — no per-task Persian report files) · **PM-36** (never idle; blocked = switch, not stop) · honesty labeling (every synthetic fixture/sample clearly marked, never presented as a real scan).
