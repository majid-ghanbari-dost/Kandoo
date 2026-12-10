# C-AND-STORE M-026 contrast-gate reconciliation

Date: 2026-12-10
PR: [#140](https://github.com/majid-ghanbari-dost/Kandoo/pull/140)
Compared source heads: PR head `eb63c546b368e170141cf72abc31e2e598783e04` and current main `8347e1d2272e14809300f06121400d6f5e7a09e1`.

## Current-tree audit

`tests/Kandoo.App.Tests/M026ThemeTextContrastTests.cs` is present on the PR head and byte-identical to current `origin/main` (blob `aeec1276e703f66dec5c186f347b59bcaf73b9bb`). It is an active xUnit `[Fact]`, not a skipped test. `M026ThemeGateIntegrityTests` additionally makes deletion, renaming, or skipping of the code-behind gate fail the app test suite.

I reran the exact `No_Code_Behind_Uses_Light_Only_Text_Or_Surface_Colors` forbidden-string scan after merging current main and integrating its Settings/Devices changes with the store-specific Android behavior. The scan covered every `src/Kandoo.App/**/*.cs` file, excluding `StoreSidebarHelper.cs` exactly as the gate does. Result: **0 matches across all 8 forbidden patterns**:

- `TextColor = StoreSidebarHelper.Ink`
- `TextColor = StoreSidebarHelper.MutedInk`
- `TextColor = StoreSidebarHelper.Review`
- `TextColor = StoreSidebarHelper.Green`
- `PlaceholderColor = StoreSidebarHelper.MutedInk`
- `PlaceholderColor = StoreSidebarHelper.Ink`
- `TextColor = Colors.Black`
- `BackgroundColor = Colors.White`

This directly addresses the 25 specific assignments C-DESIGN identified on `55256bdf` (the original `160` count was on the earlier `be749036` tree). The scan reports zero on the merged working tree. This conclusion is intentionally limited to the eight literal patterns asserted by the restored test; it does not claim that every parameter-style or otherwise unpatterned color use throughout the application has been audited or redesigned.

The merge keeps current main's #118/M-027 Settings and Devices changes while restoring the Android store folder picker, store-safe settings visibility, and Android leave-guard wiring from the PR branch.

## Exact-head validation

The earlier PR head had green App and repository CI runs:

- App tests + Windows + Android: PASS on `eb63c546b368e170141cf72abc31e2e598783e04`: https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/48548150837
- Repository CI: PASS on the same head: https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/48548150967

Those runs predate the main merge and integration changes documented here. Fresh checks on the resulting pushed head are required; no green status is claimed until they complete.

## Review trail and correction

- C-DESIGN's audit of `be749036` and `55256bdf`, including the 25 remaining findings: https://github.com/majid-ghanbari-dost/Kandoo/pull/140#issuecomment-7585366816
- The subsequent exact forbidden-pattern list: https://github.com/majid-ghanbari-dost/Kandoo/pull/140#issuecomment-7585768875
- The later claim that ruling ④ was satisfied solely on the old exact-head checks: https://github.com/majid-ghanbari-dost/Kandoo/pull/140#issuecomment-7588416573

R-037's statement that the test is absent and the 160 literals remain describes an earlier/stale audit state, not the source tree at `eb63c546`. The detailed rerun above reconciles the source state; fresh exact-head CI remains required.
