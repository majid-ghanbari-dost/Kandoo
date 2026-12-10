# Q-C-HOLOO-07 — The Windows invoice screen is a developer harness, not a sale screen

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §2 (W Invoice create, checks 1/2/3/4/7/8) · **Status**: open, for the PM

This is the screen where a shopkeeper earns money, and on this branch it cannot be used by one:

| What it asks for | Why that is wrong | Evidence |
|---|---|---|
| «شناسه عملیات (اختیاری)» | an idempotency key exposed as a text field | `src/Kandoo.App/CreateInvoicePage.xaml:14-16` |
| «شناسه کالا» | a raw product id instead of a product picker | `CreateInvoicePage.xaml:25-27` |
| «شماره مشتری (اختیاری)» | the Hub **requires** it (`HubOperationService.cs:302`) — the label contradicts the server | `CreateInvoicePage.xaml:18-22` |
| *(absent)* «مشتری شماره نمی‌دهد» | §3's whole OFF path cannot be exercised; `grep -rn "شماره نمی‌دهد" src/` → 0 | — |

Consequences for the audit: 6 of 9 checks fail; the invoice list is also a placeholder (`InvoicesListPage.xaml.cs:38-44`), so after a successful issue **there is nowhere for the invoice to appear** (check 7).

**What is unclear**: whether this screen is still expected to be rebuilt from `docs/design/Invoice.dc.html` in this cycle, or whether it is waiting on the missing Hub read routes (list + detail) and on `invoice.return`/`customer_phone_declined`. Three plausible plans, and I should not pick one:

1. Rebuild the UI now against the existing write routes + add the number switch client-side; list stays empty until C-PLAT adds reads.
2. Wait for the Hub read routes, then rebuild once (fewer throwaway screens).
3. Ship the board layout now and keep the technical fields behind the dev gate (`DevToolsGate`), so a developer can still drive the API by hand.

I recommend **3** as the interim and **1** as the target, but the PM owns the ordering because it collides with M-029 §4 (a screen order is not done until its matrix and checklist rows are filled and its journey test is green — journey (d) "invoice with the switch ON and OFF" cannot go green before this screen exists).

Related: `Q-C-HOLOO-08` (returns), `Q-C-HOLOO-09` (wording sweep).
