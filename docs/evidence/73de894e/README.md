# C-AND-CUST evidence — R-028 §2 customer parity (task T-001, order-15)

Code head: `73de894e21e24d1687ad8f5a8ce2b41c26fb8e94` (this directory is committed on top
of it; the PR body carries the run URL of the PR's real head).

Runs of the code head:
- CI: https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/48506870014 (success)
- Kandoo App: https://github.com/majid-ghanbari-dost/Kandoo/actions/runs/48506870013 (success)

## Customer-app items of the R-028 §2 parity table (the requested list)

| # | Rule (M-032 §2) | Customer status | Landing / evidence |
|---|---|---|---|
| 3 | Products (M-028 §3–§8): identity rule, digit-tag + barcode lists | **done in this PR** (customer scope: product identity parts + digit-tag + barcode on every invoice line row — the customer app's product surface; the operator-only parts (soft delete, group management, edit preselect, stock reason) are store surfaces and stay with C-AND-STORE) | `M028CustomerProductRowTests` (5 facts: parse, wording, honesty, render, fixture); evidence pictures = the detail frame of `kandoo-customer-screens-c-and-cust` (tagged sample row), manifest `customer-screens-<theme>-manifest.json` |
| 5 | Logo (M-028 §1): header mark on every screen | **done on main** — PR #136 (merged `67d9705`, 2026-12-08) | `M028CustomerLogoEvidenceTests`; `logo_mark` / `logo_evidence` manifest fields; `CUST_LOGO_EVIDENCE` / `CUST_LOGO_MARK_MISSING` job-log lines |
| 6 | Contrast (M-026 §2, M-030 §1/§2): ≥ 4.5:1 every text token, both themes | **done on main** — PR #137 (merged `65baf23`, 2026-12-08) | `CustomerTokenContrastGateTests` (full matrix, drift-pinned, preventive; min 5.58:1 today) + the M-030 §2 disabled-tab fix |
| 8 | Hub connection (M-025): friendly Persian wording, retry, no raw errors | **done on main** — PR #138 (merged `beaba38`, 2026-12-08; deadline was 12-10) | `CustomerConnectionWordingTests` (sentence guards + shared-component pins + `CustomerErrorReport` report contract) |

Rows 5/6/8 were implemented and merged on 2026-12-08 under the same parity order (their PR
bodies carry the order sections + run URLs of their real heads). R-028's table cells predate
those merges and are stale for this lane; this directory records the true state.

## Row-3 evidence names (this PR)

- `Customer_Line_Items_Parse_Product_Identity_Tag_And_Barcode` — the extras parse
  (`product_type`, `product_colour`, `digit_tag`, `barcode`).
- `Customer_Line_Item_Rows_Show_Identity_Tag_And_Barcode_When_Recorded` — row wording pinned
  to the store catalog parity (`تگ` with Persian digits, `بارکد` as recorded, `نوع`/`رنگ`
  identity parts).
- `Customer_Line_Item_Rows_Stay_Plain_When_Nothing_Extra_Is_Recorded` — recorded-values
  honesty: nothing renders when nothing is recorded (plain vector items unchanged).
- `The_Invoice_Detail_Page_Renders_The_Item_Meta_Lines` — the render seam pin.
- `The_Capture_Fixture_Tagged_Row_Stays_Labelled_As_A_Preview_Sample` — the synthetic fixture
  keeps its Decision-30 honesty label.

Evidence pictures: artifact `kandoo-customer-screens-c-and-cust` on the CI run above — the
invoice-detail frame (`CustomerInvoiceDetail-<theme>.png`) shows the tagged sample row;
per-frame records (incl. `logo_mark`) live in `customer-screens-<theme>-manifest.json`.
