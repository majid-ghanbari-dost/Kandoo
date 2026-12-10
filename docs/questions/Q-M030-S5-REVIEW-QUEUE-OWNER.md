# Q-M030-S5-REVIEW-QUEUE-OWNER (2026-12-07, C-WIN-B while completing BACKLOG item 5)

**Status of M-030 §5 — the review-queue page still shows a data-source switch (demo/real) and a
«تنظیمات اتصال Hub» block with the Hub address, shop id and device-session fields in the
store-facing build.** M-030 §5 asks for all of it to disappear behind the same dev flag used by
M-024 §1, leaving only the list of invoices waiting for review, or the empty state.

**Why this note and not a patch:** `ReviewQueuePage` is not on the C-WIN-B path list
(`Products, Customers, Return, Settings, Devices, States, Accounting` — `TASKS/C-WIN-B.md`,
PM-32 one owner per path), and per the round-2 handoff the review-queue cleanup was assigned to
C-WIN-A, whose current trigger (`#124` green on `d69c9fbf`, body refresh, honest blockers, then
`#88`) does not name it. No open PR touches `ReviewQueuePage.xaml` today.

**Requested:** whoever owns the page either takes M-030 §5 or states that it is deferred past
MVP-1, so the PO does not keep meeting a technical panel on a store screen. Two existing
building blocks make it small: `DevToolsGate` (already used by Settings) and
`HubServiceMessages` (the ruled wording). `M027SettingsStoreSurfaceTests` is the pattern for the
regression gate.

One line, per PM-36. Owner paths untouched by this note.
