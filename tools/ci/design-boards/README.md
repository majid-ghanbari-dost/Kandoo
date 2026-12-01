# Design evidence in CI — all shipped screens (M-017)

C-PLAT owns the workflow/script side; C-DESIGN owns the screen visuals and the Setup capture.
This note is the coordination contract, so the two halves do not grow into two parallel
implementations.

## What runs where

| Job | Runner | Owns | Gate |
|---|---|---|---|
| `design-evidence-all-screens` (this PR) | ubuntu | every board → PNG at its **canvas frame size** | **hard**: a board in the shipped-screen set with no render fails the run |
| `windows-app` → `Capture-AppScreens.ps1` (this PR) | windows | the running app, light + dark | advisory: missing captures are reported, never faked |
| C-DESIGN's Setup capture (`Capture-SetupScreens.ps1`, PR #100) | windows | Setup steps 1–3, light + dark, via UI Automation | advisory, unchanged |

## Single source of truth

- Screen → board pairs: `tools/ci/design-boards/screen_boards.py`. Every row carries a
  provenance label (`fidelity-test`, `canvas-title`, `board-index`) so a pair can be challenged.
  `tests/Kandoo.App.Tests/DesignEvidenceManifestTests.cs` fails when a shipped screen is missing
  from the table, when a named board no longer exists, or when a `fidelity-test` row is not
  actually asserted by a fidelity test.
- Board frame sizes: `docs/design/canvas.json`. A board is rendered at its own size; one fixed
  window would misrepresent either a 1280×760 desktop board or a 390×844 phone board.
- Board runtime stub: `tools/ci/design-boards/support.js` — identical to the copy added by
  PR #100. If C-DESIGN changes it, that change is theirs; this job only copies it in.

## Evidence rules (why the gate is scoped)

- A board PNG is decided by the file on disk, never by "the step ran".
- App captures are decided the same way: `finalize` re-reads what exists and marks each item
  `captured` or `missing`. It never marks anything captured on trust.
- The app half is **not** gated yet: a CI host cannot navigate the app (there is no
  `KANDOO_OPEN_SCREEN`-style hook), and the earlier capture attempt produced one launch frame
  renamed ten times. Gating it would leave `main` permanently red, so it is reported, uploaded,
  and becomes gated when a navigation hook exists — C-DESIGN's call, since it is an app change.

## What a complete set looks like

`DESIGN_EVIDENCE_COMPLETE` means: every screen has a rendered board **and** both themes
captured. Until then the report prints the exact counts, e.g.
`captures=2/40`, and lists `SCREEN_NOT_CAPTURED <page> theme=<theme>` per gap.
