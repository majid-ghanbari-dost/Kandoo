# Continuous Integration

## Where to read the result

The repository's GitHub **Actions** tab contains the `CI` workflow. A push to the Arena branch or a pull request starts one `build-and-test` job for each of `ubuntu-latest` and `windows-latest`. Each job restores the solution, builds it in Release mode, runs the xUnit tests, writes a TRX file, and uploads the result as an artifact.

The CI result is the verification evidence for the .NET solution. A local .NET installation is not required to interpret the workflow result.

## Status meanings

- **Green / success:** Every matrix job completed successfully, including restore, build, and tests.
- **Red / failure:** At least one job failed. Open the failing job and read the first failed step; a test failure is not a successful verification even if another operating system is green.
- **Yellow / in progress or queued:** GitHub is still scheduling or running the workflow. Wait for a terminal status before treating the result as evidence.

## Test-results artifacts

1. Open the workflow run in **Actions → CI**.
2. Select the run associated with the pushed commit SHA.
3. Scroll to **Artifacts** and download `test-results-ubuntu-latest` or `test-results-windows-latest`.
4. Extract the archive and open the `.trx` file. The TRX XML contains the test outcome, test names, durations, and failure messages. It can be opened in Visual Studio's Test Results window or inspected as XML.

The upload step runs even when a preceding test step fails, so a red run should still provide the available TRX diagnostics. The artifact is diagnostic evidence; it does not replace the green workflow status.

## Screenshot evidence and visual checks (M-027 §1-2)

`scripts/Capture-AppScreens.ps1`, run by the `windows-app` job, produces the screen audit pack:

- **One launch per screen.** The app opens the page named by `KANDOO_SCREEN` (`ScreenAuditPlan` +
  `ScreenAuditLauncher`); the capture script and the app's screen list are kept identical by a test, so a
  screen cannot silently stop being captured. An unknown name is refused by the app (the normal start
  page is shown) and the duplicate-frame guard deletes the resulting look-alike PNG and reports it.
- **Real data.** A Hub is started from the staged `hub/` folder with demo seeding, an owner session is
  issued, and the app is pointed at that store exactly as First-Run Setup points it (token file, Hub URL,
  bootstrap proof, profile). Nothing is mocked inside the app.
- **Full height.** The window is grown to the tallest supported height before the frame, so a list is
  photographed whole; the achieved size is recorded.
- **One evidence folder.** The frames and `INDEX.md` are written to `docs/evidence/<sha>/` and any
  previous `docs/evidence/*` folder is removed, so the folder never accumulates older runs.

The three M-027 §2 checks run in the same job and **fail the build** (the step has no
`continue-on-error`):

| Check | Threshold | Where the threshold lives |
| --- | --- | --- |
| Text/background contrast, sampled from rendered pixels | 4.5:1 (WCAG AA) | `VisualCheckRules.MinimumContrastRatio` |
| Text clipped or overflowing the box / near-white box on a dark page (and the reverse) | 2 px tolerance | `VisualCheckRules.ClippingTolerancePixels`, `IsInvertedBox` |
| Raw exception, English technical text, port number or token on a store-facing screen | none allowed | `VisualCheckRules.IsTechnicalLeak` |

`INDEX.md` reports, per file and per screen: contrast samples, worst measured ratio, clipped elements,
leaks, and the near-inverted pixel share — the numbers, not just a verdict. On a push to this repository
the job commits the folder to the branch (the `docs/**` path-ignore keeps that commit from re-triggering
CI); on a pull request the frames are in the `kandoo-design-evidence-app-screens` artifact.
