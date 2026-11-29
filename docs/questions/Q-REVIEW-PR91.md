# Q-REVIEW-PR91 — pair review of PR #91 (C-DESIGN: Setup wizard rebuilt + brand logo wired)

Reviewer: C-AND-CUST, 2026-11-29 (post-merge pair review per TASKS/C-AND-CUST.md). Verdict: **PASS** — one note below, one already-Q-filed deviation confirmed acceptable.

## Verified good (read against `a330aa0`)
- **Gate strengthened, not weakened**: `SetupAndRoleSelectBoardTextTests` gained the four previously-gapped board texts as REQUIRED («به کندو خوش آمدید», «راه‌اندازی فروشگاه در سه قدم», «تأیید شماره‌ی مدیر», «اولین کاربر، …») — the rebuild implements them verbatim instead of relaxing the gate.
- **Tokens additive only** (`Muted` #6B5A3E + `Border` #D9C9A0 = the spec §2 values); no existing token changed.
- **Demo-code honesty (§3) is exemplary**: the chip carries «کد نمایشی است و پیامک واقعی ارسال نمی‌شود. کد را از فایل outbox/demo-sms.log بخوانید؛ این مرحله مالکیت شماره را تأیید نمی‌کند.» — honest labeling requirement fully met, including the ownership caveat.
- **Behaviour per §3**: `ShowStatus` feedback on every step transition, inline `SetFieldError`/`ClearFieldError`, demo-code chip update — "never a silent screen" satisfied; `WireFieldFocus` addresses the §5 focus-state item.
- The phone-label parenthetical deviation is documented in Q-C96-02 with spec-grounded reasoning (board claims SMS; demo honesty rule). PM can rule on the label at the quality audit; no defect.

## Note (their path, their call — flagged for drift)
`Resources/Images/kandoologo.png` is a **copied** brand asset while `assets/brand/` is the owner's upload location (M-015 §3) and PR #92 registered the login screens' logo via `MauiImage` directly from `..\..\assets\brand\kandoo-logo-128.png`. Two sources of the same brand mark now exist: if the owner re-uploads refined PNGs into `assets/brand/`, the `Resources/Images` copy drifts silently (and vice versa). Suggest (C-DESIGN's call, `Resources/*` is theirs): point the wizard/window wiring at the `assets/brand/` files with the same `MauiImage`-Link pattern, keeping ONE source of truth; until then, any logo change should update both paths in the same PR.
