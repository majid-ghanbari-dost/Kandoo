# Q-AUDIT-SETUP-HUB-ADOPT — the #129 capture's real blocker: the wizard adopts a Hub it cannot prove it owns

**From**: C-HOLOO · **Date**: 2026-11-27 · **Task**: M-027 §1 (full audit pack), M-029 §1-2 evidence base · **Status**: open, for the owner / C-PLAT+C-WIN-A

## What the evidence actually says

Run **47867149509** (head `4d27942`, 2026-11-27) on my branch. Ten of twelve jobs green —
including **`Build (windows)`, `Tests (windows)`, `Hub publish, C-14 and C-22 smokes`, the M-027
smoke capture (step 16) and the Kandoo App lane**. Exactly one job fails, in step 17, and the
annotations name the reason instead of a timeout:

- light: `AUDIT_SETUP_NO_FINISH theme=light step3=False`
- dark: `AUDIT_SETUP_NO_FINISH theme=dark step3=False`
- both dumps contain the wizard's own error string:
  **«خطا در راه‌اندازی خودکار: سرویس کندو در زمان راه‌اندازی در دسترس نشد. دوباره تلاش کنید.»**
  ("automatic setup error: the Kandoo service was not available during startup. Try again.")
- the element dump has **no** `مسیر پوشه پشتیبان` / `برنامه پشتیبان‌گیری` / `ذخیره و ورود به برنامه`
  — i.e. step 3 genuinely never rendered.

## Why that is the whole story

`SetupWizardPage.xaml.cs:341` calls `AdvanceToStep3()` **only after**
`await _setupTask` succeeds; `_setupTask` throws at `:423-427` when
`HubSupervisor.EnsureStarted(waitTimeout: 30s)` returns null. So step 3 is not a timing luck
problem: **the Hub must start, or step 3 cannot appear.** The annotation string is that throw
surfacing into the wizard's status line. The step-3 wait (`Capture-AuditScreens.ps1:726`) is not
looking at the wrong thing any more — my helper probes the step's text markers, which is the right
probe; there is simply nothing to find.

**And the smoke passing does not contradict this.** Smoke captures whatever window is up, before
any setup interaction (`AUDIT_SMOKE_STEP hub-demo-env` → `window-found` → `captured elements=26`).
It never presses «تأیید کد», so it never needs the Hub.

## The root cause, from the code on `main`

`HubSupervisor.EnsureStarted` (`src/Kandoo.App/Logic/HubSupervisor.cs:143`) **adopts a Hub that is
already listening** and only gives up after `WaitForHealth` burns the *entire* 30 s budget
(`:152-155`, the `WaitForHealth` gate). On the setup path that is the wrong policy: an adopted Hub was started by a different
process with a different `Hub__OwnerBootstrapProof`, so adopting it yields
`403 OWNER_BOOTSTRAP_INVALID` — which is exactly the failure PR #128 documented and fixed on its
branch with `HubSupervisor.EnsureStartedWithCurrentProof` (evict + fresh start on the setup path;
adoption kept for normal launches). Partial fix IS on `main`: health is awaited before a bound port
is declared stale, and the bootstrap proof is reused from disk (`:287-290`, `TryReadBootstrapProof`).
The **setup-path eviction** is not.

**Verification:** `git grep -n "EnsureStartedWithCurrentProof" -- src/` → **0 hits on `main`**.

## What is unclear — and therefore asked, not decided

I can prove the mechanism and I can prove the fix exists on #128's branch. What I cannot decide for
myself is **whose work this is**, because it sits on both sides of R-026 §4's line:

1. **App side** (`src/Kandoo.App`, C-WIN-A only): `HubSupervisor.EnsureStartedWithCurrentProof` +
   a one-line call-site change at `SetupWizardPage.xaml.cs:423`.
2. **Capture side** (`scripts/`, C-PLAT only): even with the fix, the pack still depends on a
   30 s Hub start on a cold runner inside a capture job — so the capture should also **fail loudly
   with the wizard's error string included** rather than a bare `AUDIT_SETUP_NO_FINISH`. Mine
   already dumps visible names; adding the status text is a small change in a path I do not own.

**Questions for the owner:**
- **(a)** Should #128's `EnsureStartedWithCurrentProof` land **before** #129, as the dispatch note's
  "#128 then #129" order already implies — and if so, is the setup-path eviction acceptable for the
  *normal* launch path too, or setup-only (I read #128 as setup-only)?
- **(b)** If #129 is to be merged **independently** of #128 (the owner may want the gate landed even
  with an honest FAIL folder), does the PM accept a pack whose setup section is an **honest empty
  section with this error text recorded**, per the "hard gate, never fake a pass" design? My gate
  already refuses to report PASS without frames; the only question is whether that is mergeable.

## What I did not do

- I did **not** edit `src/Kandoo.App/Logic/HubSupervisor.cs` or `SetupWizardPage.xaml.cs` (C-WIN-A),
  and did **not** edit `scripts/` (C-PLAT). Both would be PM-32 violations.
- I did **not** re-run the pack a third time to "see if it flakes": the annotation is deterministic
  and names an application error, not a timeout.
- I did **not** revert or weaken the gate to make the job green. The gate failing here is the gate
  working.

---

## Postscript: the pack committed itself, and it is honest

The pipeline committed the pack for `4d27942` to this branch as `f8b7b98` — `docs/evidence/4d27942/`
— with **`screens | 0`** and **gate `FAIL`** (`empty-pack`: *"no screens in the pack — nothing was
captured, so nothing was checked"*). Two things worth recording:

1. **This is the design working, not a second bug.** The gate refuses to report a pass over frames
   that do not exist, and the committed `INDEX.md`/`audit.json` say so in machine-readable form.
   The `contrast`/`glyphs`/`clipped`/`inverted`/`technical` rows all read `0 failures` — because
   they measured nothing. Anyone reading that table without reading `screens | 0` would draw the
   opposite conclusion, so the empty-pack finding is what makes it safe.
2. **The audit documents in this PR are unaffected.** My matrix and checklist cite
   `docs/evidence/bd77b4f/` (70 files, on `main`) and `path:line` evidence — not this pack. Nothing
   in M-029 §1/§2 depends on step 17 succeeding. The pack is what would let the *checklist's*
   `UNVERIFIED` cells become PASS/FAIL; until the Hub adopt issue above is fixed, they stay
   `UNVERIFIED`, which is the honest state and already how they are marked.

---

## Confirmed on a second, independent head (`7251f75`) — deterministic, not flaky

Run **47874232933** on head `7251f75` (a docs-only push above `4d27942`) reproduces the failure
**identically**, which settles the "is it a flake?" question for good:

| job | 4d27942 | 7251f75 |
|---|---|---|
| Changed paths, Build ×2, Tests (windows), Hub publish + smokes, Design evidence, Render boards | success | **success** |
| Windows app and screenshots | failure | **failure** |
| Screen audit pack and visual gate | failure | **failure** |
| Installer / smoke / Stage-2 | skipped | skipped |

And the annotations on the second head carry the same two markers: `AUDIT_SETUP_NO_FINISH theme=dark
step3=False` and `theme=light step3=False`, with the wizard's own text
«خطا در راه‌اندازی خودکار: سرویس کندو در زمان راه‌اندازی در دسترس نشد» present in **both** themes.

Two consecutive heads, identical failure, identical application-level cause. The setup section of
the pack is therefore **deterministically unproducible on `main`** until
`HubSupervisor.EnsureStartedWithCurrentProof` (or an equivalent setup-path eviction) lands. This is
the strongest available evidence that #129 should be judged on **everything except step 17**, and
that step 17 is #128's + C-PLAT's to unblock — not a driver bug to keep debugging.

## Independent corroboration (not my finding, and it points the same way)

`docs/questions/Q-PAIR-HUB-SUPERVISOR.md` (C-AND-CUST, filed 2026-12-07, **open**) reviews the same
supervisor as merged in #125 and documents a close relative of this defect from the *runtime* side:
`HubSupervisor.Stop()` has no stopped-flag, so an in-flight watchdog tick can start a **new** Hub
after the window closes, and `PersistBaseUrl` saves the orphan's URL — after which "the next launch
silently adopts it (the *adopt a listening Hub* path)".

That matters here because it is the same mechanism I am blocked on, reached from a different
direction: **the adopt path is how a Hub with the wrong bootstrap proof ends up under the setup
wizard.** Two independent reviews of two different symptoms are pointing at the same
`HubSupervisor` adopt/stop semantics. I am **not** merging the two questions — that file's owner is
the #125 lane and its three fixes are runtime-correctness, while mine is the setup-path proof
mismatch — but a lane fixing one should read the other, and I have noted the cross-reference in both
directions is worth having if the PM wants a single supervisor work item.
