# 08 — OPEN QUESTIONS AND UNAPPROVED IDEAS

Purpose: pending owner inputs. Items move to `03_DECISIONS.md` or `11_LOGIC_AND_FLOWS.md` only after PO approval.

1. (resolved 2026-11-29) Logo: the PO's golden hexagon image, transparent, in both apps (D-N).
2. Domain (4 letters): name and purchase timing; host choice; who registers the Faraz patterns and when; the Faraz Api-Key (none exists in repositories).
3. Telegram support channel details for the OTP-locked message.
4. Legal wording of the public invoice page; store verification process; accounting/tax-export details (post-MVP).
5. Customer-app incentives; push-notification route (FCM reachability in Iran unverified).
6. Holoo: where does the consent page live (first-run setup or settings)? Status of the shareable Holoo folder for agents.
7. Internal engine: whether to run an independent agent for the wizard / graphical guide.
8. Long-term (layers 3-5, "digital city"): the PO's detailed picture to be captured here in his own words after MVP-1. Not designed.
9. Should a store that has only phones and no central Windows PC be supported? (UX spec section 8)
10. U-01 open questions 1-5 unless answered by the UX spec.
11. v2 Windows screens come from the visual-system agent and the screen owners under the quality bar (D-UI).
12. Real SMS and a real host are in scope only at launch readiness; the demo uses the local outbox and a local PHP Cloud.
13. Setup window size and primary button color: PO to confirm after seeing the rebuilt wizard.
14. (resolved 2026-12-01) Customer mobile on a sale: switch beside the field; OFF = sale without number, no digital invoice, print optional (logic section 3).
15. Store-wide default for the customer-number switch (a manager setting)? Who else may use the switch (current rule: any level that issues invoices)?
16. Extra product fields in the API (size, material, brand, barcode, specification): PM DEFAULT (2026-12-01, PO informed): hidden in all screens, kept in API; `barcode` shown only as "old Holoo code". PO may override.
17. Board nav gray `#8C7B5E` has contrast about 3.4:1; darken it (needs the PO's approval to change the board)?
18. Return flow: PM DEFAULT spec in `Kandoo/docs/messages/M-022.md` (partial/full returns as events, stock restored, balance due first, refund method, operator/manager only). PO may override; confirm or change after the first working version.
19. Line price and discount rule: PM DEFAULT: only operator/manager may deviate from the product price or discount (follows logic section 1).
