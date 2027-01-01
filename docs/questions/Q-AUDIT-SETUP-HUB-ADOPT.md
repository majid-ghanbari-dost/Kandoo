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

---

# UPDATE 2026-11-28 — #128 IS merged, the Hub still fails, and the real blocker is now diagnosability

Everything above was written before `#128` landed. Correcting it with what the merge actually changed.

## What #128 fixed, and what it did not

`972b129` is on `main`. Its fix **is** present and wired:
`HubSupervisor.EnsureStartedWithCurrentProof` (`HubSupervisor.cs:150`) now calls
`EnsureStartedCore(..., evictListeningHub: true)`, and `SetupWizardPage.xaml.cs:438` uses it. So the
"adopt a Hub we cannot prove we own" path is gone from the setup flow — **my earlier root-cause
claim is resolved and no longer applies.**

The audit pack **still** fails identically on the merged head (`4b8eede`, run **48018696626**): eight
jobs green, `Windows app and screenshots` red at step 17, `Screen audit pack and visual gate` red
because no frames arrive. Annotations: `AUDIT_SETUP_NO_FINISH step3=False` in both themes, with the
wizard's own text «خطا در راه‌اندازی خودکار: سرویس کندو در زمان راه‌اندازی در دسترس نشد».

## What the evidence now says instead

The app's diagnostics in `main`'s own committed pack (`docs/evidence/9a84e8b/diagnostics/`, produced
by the C-DESIGN lane) are decisive:

- `hub-20261207.log` contains **15** `HOST_STARTED` lines at ~25–31 s intervals — the Hub *does*
  start, repeatedly, and dies each time;
- `kandoo-2026-12-07.log` has **no** Hub/supervisor lines at all;
- `last-crash-detail.txt` is an **unobserved** `AggregateException` from `System.Net.Http` /
  `SocketException (10054)` "existing connection was forcibly closed" — a health probe hitting a
  socket the Hub had already dropped.

So the loop is: the supervisor starts the Hub, probes `/health`, the probe gets a forcibly-closed
connection, the Hub exits or is declared unhealthy, and it retries — 15 times — until the 30 s setup
budget expires and the wizard throws. **`main`'s own evidence pack from the same script family
contains `SetupStep3-*` and 14 `Page-*` store screens**, i.e. that path *does* complete there, which
means this is specific to how the audit job stages and launches the Hub — not a universal defect.

## The blocking issue is that nobody can see the reason

`HubSupervisor` records the precise cause in `_lastError` at three distinct points
(`HubSupervisor.cs:349` "Hub exited with code {code} before answering /health", `:380` "did not
answer /health within {n} s", `:206` "No candidate Hub port is free", plus `:278/:301/:330` for a
missing executable, unusable data folder and process-start failure).

`SetupWizardPage.xaml.cs:438-442` then **throws a generic string and discards it**:

```csharp
_hubBaseUrl = supervisor.EnsureStartedWithCurrentProof(waitTimeout: TimeSpan.FromSeconds(30));
if (_hubBaseUrl is null)
{
    throw new InvalidOperationException(
        "سرویس کندو در زمان راه‌اندازی در دسترس نشد. دوباره تلاش کنید.");
}
```

That single omission is why three separate rounds of this lane (and C-DESIGN before it) could only
report "step 3 did not appear". The capture job also collects no Hub log, so even a good message
would not reach the annotation.

## Questions for the PM/owner — this is where I stop, not a fix I take

Both halves sit on paths I do not own (R-026 §4: `src/Kandoo.App` = C-WIN-A, `scripts/` = C-PLAT),
and the *diagnosis* needs a decision I must not make privately:

1. **C-WIN-A, small:** surface `supervisor.LastError` in the thrown message (or write it to
   `AppCrashReports`). One line, and the next run names the cause instead of the symptom. Is that
   acceptable as a standalone change, given it puts a technical string where a storekeeper-facing
   wizard shows text? My recommendation is: log it, do **not** show it — `LastError` belongs in the
   diagnostics artifact, not in «خطا در راه‌اندازی خودکار».
2. **C-PLAT:** the audit job should collect `%LOCALAPPDATA%\Kandoo\diagnostics\hub-*.log` and
   `last-crash-detail.txt` into `artifacts/audit-raw` so the reason travels with the failing run.
   Right now the annotation is the only channel and it carries the generic string.
3. **PM, the actual decision:** #129 cannot be green while step 17 cannot photograph setup. Either
   (a) #129 merges with the gate honestly red on step 17 and the setup section recorded as empty
   (the gate already refuses to report a pass — see the `empty-pack` finding), or (b) #129 waits for
   the two diagnosability items above and then for a real fix. M-033 §2 says "wait for a green CI of
   that exact head", so literally read I cannot satisfy it, and I will not fake it by weakening the
   gate or skipping the step.

## What I did not do

I did not weaken or skip step 17, did not add `[skip ci]`, did not touch `src/Kandoo.App` or
`scripts/`, and did not re-run the pack hoping for a different result — the failure is deterministic
across `4d27942`, `7251f75` and `4b8eede`.

