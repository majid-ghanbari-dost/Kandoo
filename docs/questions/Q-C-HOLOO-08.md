# Q-C-HOLOO-08 — `invoice.return` does not exist, and the app ships a fallback M-022 forbids

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (return → create/read/duplicate/who) · **Status**: open, for the PM

M-022 §1 specifies `invoice.return` in full (input, events, stock, balance, role, idempotency, RETURNED/PARTLY_RETURNED, cancel forbidden after a return) and ends with: "Windows `Return` and Android `Phone-Return` use this operation only (**no local-only returns**)."

State on this branch:

| Layer | State | Evidence |
|---|---|---|
| Hub operation | not in the accepted set → `OPERATION_TYPE_UNSUPPORTED` | `src/Kandoo.Hub/HubOperationService.cs:112-117` |
| Hub route | absent — the app POSTs `…/invoices/{id}/returns` and gets 404 | `src/Kandoo.App/Logic/HubReturnsDataSource.cs:235` |
| Windows | writes a **device-local ledger file** and restocks via a product `PATCH` | `HubReturnsDataSource.cs:179,245,291` |
| Test | `C96Group4AndAccountingTests.SubmitReturnAsync_On404AppendsImmutableLedgerAndRestoresLinkedProductStock` **asserts the 404 fallback works** | `tests/Kandoo.App.Tests/C96Group4AndAccountingTests.cs:42` |

So the green test is protecting the behaviour the ruling forbids, and the status line tells the shopkeeper «… مسیر اختصاصی /returns در هاب هنوز HTTP 404 است».

I am **not** deciding whether the fallback should be deleted: it currently keeps returned stock roughly right in a store that is already live, and deleting it without the Hub operation would lose that entirely. What I need:

1. **Who** builds `invoice.return` (C-PLAT per R-026 §4; M-020 item 3 assigned it to C-PLAT originally), and whether it is still on the MVP-1 critical path.
2. **What happens to the fallback** in the meantime: keep it with an explicit "recorded on this PC only, not in the store's Hub" sentence (honest, but it does not replicate), disable the screen, or keep silently — the last is what happens today and is the only option I would rule out.
3. **Migration**: rows already written to local ledgers must become Hub events when the operation lands, or they must be reconciled by hand. Nobody has decided this.

Also note the sub-rule that already contradicts M-022 in a shipped test: reason is **mandatory** in the app (`ReturnsPage.xaml:149`, `HubReturnsDataSource.cs:157`) while the spec says optional ≤200 chars.
