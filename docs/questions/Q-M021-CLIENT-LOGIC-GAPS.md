# M-021 client logic gaps — follow-up register

Date: 2026-11-27. This is a gap/task register from `docs/audits/client-logic-C-AND-STORE.md`, not a request to change PO decisions. The customer-number behavior in M-021 is implemented by the current phone invoice change; do not add a store-wide default.

| ID | Gap / follow-up | Evidence from client audit | Status |
|---|---|---|---|
| CL-01 | Add app-side permission gating that matches Hub levels; keep Hub authorization authoritative. | PRODUCT-LOGIC §1 audit: invoice line-price and other actions are not consistently gated by `operator_level`. | Open; requires a separate permission-parity task. |
| CL-02 | Complete the invoice issue flow with disabled Rental/Other service tabs, tag + cascading name/product picker, payment methods/remaining balance, and discounts. | PRODUCT-LOGIC §3 audit: current generic form uses product ID/free-form price and lacks service tabs, payment, and discount UI. | Open; separate invoice UI work. |
| CL-03 | Implement an Android invoice outbox for offline draft/item/issue operations with stable idempotency and user-visible queued status. | PRODUCT-LOGIC §2 audit: current durable Android queue covers product creation only. | Open; must preserve no-number/no-SMS behavior on replay. |
| CL-04 | Complete review-queue explanation and evidence presentation: plain-Persian reason and “what I read” beside the source image. | PRODUCT-LOGIC §3/§9 audit: correction and issue surfaces exist, but the cited screen does not establish the full image/reading explanation. | Open; source-image UI and tests required. |
| CL-05 | Add ordered custom-field rows with plus/minus controls to phone product creation. | PRODUCT-LOGIC §4 audit: no custom-field row controls found in `AndroidStoreProductCreatePage`. | Open; separate product UI work. |
| CL-06 | Verify customer directory balance/receivable fields against Hub data and provide a clear gap when the source projection lacks them. | PRODUCT-LOGIC §5 audit: aggregation exists, but some balance coverage depends on Hub projection completeness. | Open; audit Hub payload and tests before claiming full balance-due behavior. |
| CL-07 | Implement Android backup-folder selection using `ACTION_OPEN_DOCUMENT_TREE`. | PRODUCT-LOGIC §7 audit; explicitly scoped by `docs/messages/M-024.md` §2. | Open; reserved for the separate M-024 Android PR. |
| CL-08 | Implement the per-invoice print checkbox/print issue request, default OFF, without suppressing digital delivery when a number exists. | PRODUCT-LOGIC §3 audit; explicitly scoped by `docs/messages/M-024.md` §3. | Open; reserved for the separate M-024 Android PR. |
| CL-09 | Validate the invoice screen and other phone flows on Android runtime/device, without substituting Windows screenshots or source tests. | PRODUCT-LOGIC §10 audit. | Open; no Android runtime/Galaxy J8 evidence is claimed by this PR. |

Do not turn these implementation gaps into changes to unapproved product logic. Phone-Return remains blocked on the Hub `invoice.return` route per M-022 §1.
