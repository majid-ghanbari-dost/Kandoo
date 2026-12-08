# Q-AUDIT-PRUNE-DESTROYS-EVIDENCE — the audit job deletes main's real screenshots and replaces them with an empty folder

**From**: C-HOLOO · **Date**: 2026-11-28 · **Task**: M-027 §1 (audit pack), M-033 §2 (conflict resolution) · **Status**: fixed on this branch; **the tool needs a rule from its owner**

## What happened, measured

`tools/ci/audit/pack_build.py:184-190` deletes **every sibling folder** under `docs/evidence/`
unless `--keep-others` is passed:

```python
removed = []
if not keep_others:
    root = repo_root or evidence_dir.parent
    for sibling in sorted(root.iterdir()):
        if sibling.is_dir() and sibling.resolve() != evidence_dir.resolve():
            shutil.rmtree(sibling)
```

The CI step calls it **without** `--keep-others` (`ci.yml`, "Build the pack (stitch full-height
pages, prune old evidence)"). Combined with a run whose capture fails, the result on this branch was:

| | before | after |
|---|---|---|
| evidence folder | `9a84e8b` (from `main`, via #128) | `4b8eede` |
| files | **77** | **4** |
| screenshots | **67 PNGs** | **0** |
| gate | PASS (real captures) | FAIL (`empty-pack`) |

So an audit run that captured **nothing** deleted **sixty-seven real screenshots** of the Windows
app — the very evidence M-027 §1 exists to produce — and committed a 4-file shell in their place
(`ee7caf1`, "docs(evidence): M-027 screen audit pack for 4b8eede [skip ci]"). The frames remain
reachable in git history and in that run's artifact zip, but the branch and the PR now show none.

This is exactly the class of damage M-033 §2 warns about — "keep main's evidence-script changes
where they overlap … at most one `docs/evidence/<sha>`" — and it is the mechanism that made my
first merge attempt look like a conflict in the first place: two writers rotating the same path.

## Why this is a question and not just a bug I fixed

The prune is **deliberately** written to guarantee one folder. Whoever owns `tools/ci/audit/` has to
choose the rule, and the three candidates differ in what the repository is allowed to lose:

1. **Never prune on an empty pack** (my recommendation). If `len(screens) == 0`, keep the existing
   folder and commit nothing — an empty result should not be allowed to overwrite evidence.
2. **Prune only folders this job wrote** (e.g. only ones whose `pack.json` has `app_commit ==` a
   commit on this branch), so main's packs are never candidates.
3. **Drop the prune entirely** and accept more than one folder, which contradicts M-027's "one
   folder" rule and the PM's "at most one `docs/evidence/<sha>`" instruction.

I implement **(1)** on this branch because it is additive, does not change the success path, and
restores the evidence M-033 §2 requires me to preserve. **Choosing between (1) and (2) as the
permanent rule is the owner's call**, and if the answer is (2) my change should be replaced rather
than kept.

## What I did not do

- I did not restore `9a84e8b` by reverting the prune commit (that would rewrite a commit the
  pipeline pushed; PM-31 forbids rewriting history). I restored the folder **forward**, in the merge
  resolution, so the branch state is correct without touching published history.
- I did not touch `src/`, did not weaken the visual gate, and did not skip step 17.

## Confirmed fixed in two places, and verified by a real CI run

The first fix (`pack_build.py` not pruning on an empty pack) was **exercised by the next run** on
head `9056283`: that run's evidence commit was **4 additions, 0 deletions** — `9a84e8b` survived,
where the run before it had deleted 67 screenshots. That is the regression test passing in
production, not just locally.

But it exposed a second half: the pack was still **committed**, so the PR carried an empty
`screens=0/FAIL` folder beside main's real one. An empty pack is a failed capture, not evidence —
the gate already reports it and the step is already red, and the raw frames still travel as a
workflow artifact. The commit step now exits `AUDIT_NOTHING_TO_COMMIT` when `screens.json` is empty.
Guard verified locally on three paths: empty → skip, non-empty → commit, missing file → skip
(fails safe). The `9056283` shell was removed, so the branch carries one folder again.

**Both changes are in `tools/ci/audit/pack_build.py`, `tools/ci/audit/test_pack_build.py` and
`ci.yml` — all C-PLAT paths.** I made them because M-033 §2 explicitly instructs me to keep main's
evidence-script behaviour and guarantees one folder, and because the alternative was knowingly
leaving a destructive step in a PR I own. If C-PLAT prefers rule (2) from above (prune only
own-writes) or wants these steps written differently, these are two small, isolated commits that can
be reverted or replaced without touching anything else in #129.

## End-to-end confirmation on head `4c45a27` (run 48027765266)

The final run of this branch failed — as expected, on step 17 and therefore the visual gate — and its
`screen-audit` job shows both fixes holding:

| step | result |
|---|---|
| Self-test the audit (synthetic broken frames must fail) | **success** (my 3 new assertions included) |
| Build the pack (… prune old evidence) | **success** — `PACK_PRUNE_SKIPPED`, no folder deleted |
| Visual gate | **failure** (`empty-pack` — correct, there were no frames to pass) |
| Upload the audit report and the pack | **success** (the failure is still reviewable) |
| Commit the audit pack to the branch | **success** — and it committed **nothing** |

Result on the branch: **`git log 4c45a27..origin` is empty** and `docs/evidence/` holds exactly
**`9a84e8b`**, main's 67 screenshots, untouched. Before these two fixes the same failure deleted all
67 and pushed a 4-file shell. That is the whole point: **a failing capture now costs nothing.**
