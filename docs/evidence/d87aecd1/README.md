# C-AND-CUST evidence — R-028 §2 row 2, customer slice (T-002 duty 3)

Code head: `d87aecd1b8b4e7fa219074b4abecb495b5668fb1` (this directory is committed on top of
it; the PR body carries the run URL of the PR's real head).

Runs of the code head:
- CI: https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/48525037266 (success)
- Kandoo App: https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/48525037373 (success)

## Row covered

**Row 2 — Invoice (M-021 / M-024 §3)**, the customer-app slice: M-021 rules that an invoice
issued under «مشتری شماره نمی‌دهد» (`customer_phone_declined=true`) gets no digital invoice,
no SMS, and **the customer never sees it in the customer app**. The Hub projection must
already exclude such invoices (C-PLAT/PHP-B); this PR hardens and evidences the ruling at
the app boundary (defense-in-depth): the feed/detail models carry the optional
`customer_phone` / `customer_phone_declined` extras, `CustomerVisibilityGuard` drops declined
rows from the customer feed (and emptied store groups fall away), and the detail entry shows
the settled «فاکتور یافت نشد.» answer instead of the invoice. Plain vector feeds render
unchanged (recorded-values honesty).

## Evidence names (failing-build, `M021DeclinedInvoiceInvisibilityTests`)

- `The_Declined_Flag_And_Phone_Parse_On_List_Rows_And_Details`
- `The_Guard_Drops_Declined_Invoices_And_Keeps_Plain_Ones`
- `The_Customer_Feed_Never_Renders_Declined_Invoices`
- `Plain_Vector_Feeds_Render_Unchanged`
- `A_Declined_Detail_Shows_The_Missing_Invoice_Answer_Not_The_Invoice`

## Coverage context (the T-002 checklist posted on #143)

Rows 1/4/7/8 store = C-AND-STORE #140; rows 3/5/6/8 customer = #143 (frozen at `31ab177e`);
row 2 store switch = #127 (PM gate); row 2 Windows = #124 (PM gate); row 3's Hub-parked store
remainder = Q-M028-PHONE (C-AND-STORE/C-PLAT). Row 2 was the only row not covered by #143 or
#140 — this PR takes its customer slice; no store screen is touched here (no double-coverage).

## Scope note (shared docs)

This branch deliberately carries NO edits to `docs/decisions-made.md` / `docs/audits/` /
`TASKS/`: those shared registers are being appended by the frozen #143 as well, and a
two-branch append would force a resolve on the FROZEN head. The scope decision (row 2 =
app-boundary enforcement only; projection exclusion stays C-PLAT/PHP-B) is recorded here and
in the PR body; it can be appended to the decisions register from a post-#143 docs pass.
