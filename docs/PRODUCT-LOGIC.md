# PRODUCT LOGIC — how Kandoo works (for agents; mirror of Kandoo-Memory `11_LOGIC_AND_FLOWS.md`, PM, revised 2026-12-07 with the navigation decision)

Purpose: the internal logic decided by the PO and the PM. Agents implement and test against this text; a PR that changes behaviour must cite the section it follows. A change to any rule here needs the PO's approval (ask via `docs/questions/`). Tags: **[M]** the PO's own decision or words, **[C]** confirmed from the frozen contract, decisions D1-D14 or merged code, **[T]** designed on the boards, style approved, details not individually confirmed, **[?]** undecided (do not build, ask).

Orders `docs/messages/M-024.md` .. `M-031.md` carry further PO rulings (Settings, printing, products, groups, layout) that are not yet merged into this text; follow them as written. Section 13 below is already integrated.

## 1. Actors, roles, permissions
- One app, three modes for a person: **store**, **customer**, **both**, switchable; identity = **verified mobile number**, roles live under that number [M]. Windows software: store mode only in MVP; customer mode exists only on Android [M].
- Store levels [M]: **seller** = only issues invoices (and sees their own); **operator** = invoices + defines and edits products; **manager** = everything, plus **profit** (manager only), settings, devices, accounting. Changing a **line price** on an invoice: operator and manager only. The first user created in setup is automatically the manager.
- The manager sets the level when he generates a pairing code; a phone never changes its own level [M].
- **Permissions are enforced by the Hub (server side)**; the apps only hide what the Hub would refuse [M/C].

## 2. System shape and data flow [C]
- **Hub** = master copy on the store's central Windows PC (ASP.NET Core, local SQLite, operation log, roles, pairing). The Hub IS the store's own "server": it runs on the store PC; there is no separate server to buy. Phones connect to the Hub over the store network; offline-first.
- **Cloud** = replica for the public side. The Hub replicates each invoice (per-device secret scoped to the store; canonical JSON with SHA-256 hash chain); the Cloud keeps only compact/public forms and **never computes amounts**. Production Cloud for the pilot = PHP 8.1 + MariaDB 10.6; the .NET Cloud is frozen; the Cloud contract is frozen, changes go in addendum files.
- Flow: Hub creates or captures an invoice -> replicates -> Cloud stores the public form and sends **one fixed SMS** with a fixed link (only when the invoice has a customer number) -> the customer opens the web page or the app and verifies by OTP.
- If the Hub or the Cloud is unreachable, invoices stay queued and are sent when the connection returns (the app says so plainly).
- Demo (no domain, no host, no real SMS): the Cloud runs locally on the PO's PC, SMS goes to a local **outbox**, the customer link works over the LAN [M].

## 3. Invoice lifecycle and principles
- **Mode A:** Kandoo is the primary software (sale created in Kandoo). **Mode B:** Kandoo runs beside another program (for example Holoo): it reads the invoice from the print capture or, with the manager's consent, directly read-only from the store's SQL Server; a human is asked only when unsure [M].
- States (conceptual) [T/C]: draft -> (REVIEW if unsure) -> issued (display number assigned) -> SMS sent (only if a number was given) -> viewed; **cancel and return are new events**, never deletion or edit of the original [M].
- **Never a silent mistake [M]:** an uncertain extracted value goes to the review queue with a plain-language reason and, on Windows, the **"what I read"** field beside the invoice picture; "EXTRACTED-but-wrong" must be zero.
- **Customer mobile number on a sale [M, decided 2026-12-01]:** the invoice has a customer-mobile field with a **switch beside it** ("the customer gives no number"). Default: the field is ON and **required**. If the operator turns it OFF for this invoice, the field is disabled, the sale is allowed **without a number**, **no digital invoice and no SMS** are produced for it, the customer never sees it in the customer app, and a **printed copy stays optional**. Any level that can issue invoices may use the switch (per invoice). The invoice screen must say clearly when the switch is OFF ("no digital invoice will be sent"). Identity is tied to the digital invoice, so a number is required unless the switch is OFF. [?] a store-wide default for the switch (a manager setting) is not decided.
- Digital invoice is sent whenever a customer number exists; printing the customer copy is optional [M]. Payment methods: card reader, card-to-card, cash, credit (remaining balance recorded).
- No display number before issue [C]. Currency unit rial or toman is a per-store recorded setting, never inferred [C].
- Implementation notes: a draft without a number must not use the per-number draft lock; use a per-draft/device lock instead.

## 4. Products [M]
- Core fields in order: **name, type, color, price, numeric tag, stock quantity**; optional **group/subgroup** (two levels, cascading selects, separate from the tag), optional **purchase price** (profit only for products that have one; screens say how many lack it), optional **old Holoo code** (searchable). **Required to create: name, price, quantity**, else an error and no product. **The numeric tag is optional**: if empty, Kandoo assigns one.
- Between fields there are **+ and −** buttons: add one custom field (ordered, private to that store) or close it. Core fields match products across stores; custom fields are private. Product creation must never be confusing.
- Cascading options in the invoice product picker come only from products that exist in that store with the same name [M].
- A product with an incomplete price is not sellable until the price is set [T].
- Service tabs on the invoice: **Sale** active; **Rental** and **Other services** visible but disabled [M].
- The API also carries `size`, `material`, `brand`, `barcode`, `specification`; they are NOT part of the agreed fields and are not shown until the PO confirms [?].

## 5. Customers, OTP and SMS rules [M]
- A number can request a code **only if at least one invoice exists for it**; otherwise no SMS and a generic reply.
- Each time a store sends an invoice-notification SMS for that number, the number gets **two** verification codes; after that the customer contacts Kandoo support on Telegram and the PO resets the counter in the admin page.
- 3 wrong entries lock; one device may try at most 3 different numbers per day; per-IP limits; a verified device is remembered; all values configurable.
- SMS patterns: one fixed notification pattern (no variables, fixed link, about 70 characters) and one OTP pattern (one variable). Per-invoice links in SMS are impossible with the provider; patterns are registered after the final domain exists.
- After login the customer sees all invoices of that number grouped by store with badges (paid / balance due / new) and a "new invoice from <store>" banner. The web page has the same content in the "paper receipt" look.

## 6. Devices and pairing [M]
The manager creates a **short-lived pairing code** on Windows and picks the **level**; the operator enters it on the phone; the manager can change a device's level or cut access later. [?] A store with only phones and no central Windows PC is not decided.

## 7. First run on Windows [M/T]
Three steps with a progress indicator: store info (store name, manager name, manager mobile) -> manager verification by SMS code (demo: the code is shown on screen and written to the outbox) -> backup (path and schedule). The Hub starts in the background after step 1. Store verification for public listing is optional, later, post-MVP. [?] Where the Holoo consent screen lives: first-run or settings (the PO ruled on 2026-12-05: at installation, see M-024).

## 8. Management accounting (MVP-2) [M/T]
Derived from events: sales, profit (only for products with a purchase price), receivables, stock value, sales by payment method; a professional-view toggle shows debit/credit terms; Kandoo posts entries itself; an automatic entry is never edited, a manual entry is a new event. No integration with any tax or judicial authority; tax is only a ready-made export.

## 9. Holoo [M]
Priority: direct read-only connection to the store's SQL Server with the manager's one-click consent. Tier 1 automatic, Tier 2 one-time admin password never stored, Tier 3 fallback to print capture. Never guess passwords, never read credentials stored by Holoo; uninstall removes the login. The shadow store is built with consent; imported stock is marked "unverified".

## 10. Platform differences [T]
Same logic and field order on Windows and Android. Windows: right sidebar, tables, detail panel beside the list, fields side by side with Tab. Android: bottom bar, single-column cards, big buttons (at least 48 dp), forms stacked. Same color and font tokens. RTL Persian everywhere; wording "فاکتور دیجیتال کندو" only, never "receipt" or "official invoice".

## 11. Open logic questions [?]
Consent screen position; phone-only stores; exact Persian wording of each button and message (designer's proposal, reviewed after the demo); store-wide default for the customer-number switch; the extra product fields; the customer purchase flow (post-MVP, not built).

## 12. Decision log of this document
- 2026-12-01 (PO): customer-number switch on the invoice (section 3). Hub-side enforcement of levels confirmed as required (section 1).
- 2026-12-07 (PO): navigation and back button (section 13).

## 13. Navigation and back button [M, approved 2026-12-07; order M-031]
- Three levels: Home (root); top-level pages from the sidebar (review queue, invoices, products, customers, accounting, devices and access, settings); sub-pages (new/edit product, group management, invoice details, customer details, return details, anything opened from a list or a button).
- **Back is parent-based, not history-based.** On a sub-page it returns to the page that opened it (a sub-page reachable from two places returns to whichever opened it) with that page's search text, filters, selected row and scroll position restored. On a top-level page it returns to Home; switching sidebar tabs builds no stack. On Home there is no back button. Example: Home, Products, Edit product: back returns to Products, back again returns to Home.
- Unsaved changes: leaving a form with edits asks "تغییرات ذخیره‌نشده دارید" with "ماندن" and "خروج بدون ذخیره"; no question when nothing changed. After a successful save the app returns to the parent and highlights the new or changed row; "ذخیره و ثبت بعدی" stays and clears the fields.
- Esc (an open dropdown closes first), Alt+Left and the mouse back button do the same as the button. On the phone the system back follows the same rule and leaves the app from Home.
- Design: no arrow in the window title bar. A tab-shaped button labelled "بازگشت" with the arrow beside the text pointing LEFT sits inside the page frame at the LEFT corner of the centred content container, on the title row (see M-030 section 4 for the container).
- Journey test (M-029): Home, Products, new product, back (Products, filter intact), back (Home); edit with a change, back (prompt), stay.
