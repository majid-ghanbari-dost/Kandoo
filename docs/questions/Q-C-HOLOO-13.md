# Q-C-HOLOO-13 — Phone pairing: the manual code is the only path, and it is typed

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §2 (P Pairing, checks 1/4/8) · **Status**: open, for the PM

`PRODUCT-LOGIC.md` §6: "The manager creates a **short-lived pairing code** on Windows and picks the level; the operator enters it on the phone." So typing the code is the designed behaviour, not a defect — I am filing this because M-029 §2's first check ("can the user complete the task with no typed technical value") reads as failed by §6 itself, and I must not resolve that collision myself.

**What the audit found**

- Both paths exist in the app: QR parsing (`DevicePairingTests.C41_PairingParserAcceptsOnlyCompanionSingleUseHttpsQr`) and a manual entry field (current answer to §6).
- The code is **not** a technical value (6 digits, read aloud), so this is a wording/flow question rather than an id leak.
- Copy mentions «ویندوز مرکزی فروشگاه» and «هاب» inside the pairing panel (`src/Kandoo.App/MainPage.xaml:158-166`) — that part *is* a check-2 failure.
- With the Hub down, pairing cannot complete and the phone has no queued-retry story: the outbox covers product creation (`AndroidStoreProductOutbox`), not pairing.

**What is unclear**: whether §2's "no typed technical value" is meant to exclude a short numeric pairing code (my reading: yes, it is excluded, because it is a human-transcribable code and §6 requires it), and if so whether the checklist should carry an explicit exception line for it. If the PM prefers zero typing, the QR path has to become the primary action and the manual field the fallback — a UI ruling, not a code one.
