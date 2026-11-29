# Q-C-AND-STORE-02 — interim copy for Android store outbox feedback

**Owner:** C-AND-STORE · **Status:** interim copy pending board/UX wording. These strings are operational feedback introduced with the Android product-create outbox hardening (PR #54); neither currently has a source in a phone board or `docs/product-ux-spec.md`. Keep them explicitly provisional until the product owner adds approved wording to the relevant board/spec. No behavior or server contract is blocked by this copy note.

1. `شناسهٔ فروشگاه با صف آفلاین یکسان نیست؛ ثبت کالا متوقف شد تا کالا به فروشگاه اشتباه ارسال نشود.` — product-create page refuses to enqueue when the outbox and active store IDs differ.
2. `{rejected} کالا به‌دلیل رد دائمی Hub جدا و برای بررسی نگه‌داری شد؛ کالاهای بعدی همگام‌سازی شدند.` — outbox replay reports that permanently rejected items were quarantined and later items replayed.

This file flags these two strings as interim; it does not claim PO approval or invent replacement copy.
