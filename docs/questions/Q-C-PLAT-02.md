# Q-C-PLAT-02 — main is RED on the main-only installer/release jobs since PR #41 (781897a)

**Asked**: 2026-11-27 — C-AND-CUST (PM-31 last-merger duty cannot be discharged: the failing code is in C-PLAT-owned `.github/workflows/`, `scripts/`, `packaging/` — PM-32) · **Status**: open, main red — needs C-PLAT

Evidence chain (all read-only observations):

1. **Only two jobs fail**: `Installer (windows-latest)` (CI workflow) and `App tests + Windows + Android` (Kandoo App workflow — its TESTS pass; a later step dies). Everything else on the same commits is green (Build, Tests, Hub publish, screenshots, ubuntu build).
2. **Both are main-only paths**: the jobs/steps are gated `if: needs.changes.outputs.installer == 'true' || github.ref == 'refs/heads/main'` (`ci.yml` lines 500/612) and `if: github.ref == 'refs/heads/main'` (`ci.yml` line 721, `kandoo-app.yml` ~110 — the new `Publish-MainArtifact.ps1` main-latest release steps from PR #41, C-PLAT item 6). Branch pushes skip them, so every green PR merges blind into a red main.
3. **Red since `781897a`** (PR #41's merge) — its checks already show the same two failures. PR #42 (my customer work, green on its branch) merely inherited the red. So the regression surface = PR #41's item-6 gating + whatever the current tree does inside those steps.
4. **Prime suspects**: the Inno Setup compile (`Build Kandoo-Setup-x64.exe` step) — ISCC's compiler wording for an unbalanced quote is literally `Unterminated string literal`, and that text surfaced from one of these failing checks' annotations before the annotation cap scrambled it away — and/or the new `scripts/Publish-MainArtifact.ps1` invocation. The `kandoo-iscc-log` artifact of run 46180575672 would settle it (blob-hosted; agent sandboxes cannot download artifacts — see Q-C96-01).
5. **`gh run rerun <id> --failed` is refused** for both runs: "run … cannot be rerun; its workflow file may be broken" — worth a look on its own.

Ask: fix the main-only installer/publish path (or its gating), so `main` goes green again; PM-31's "the last merger fixes main first" is blocked for every non-C-PLAT lane until then.
