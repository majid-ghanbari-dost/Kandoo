# Client logic self-audit — C-AND-STORE

Date: 2026-11-27. Scope: MAUI store and customer surfaces, with special attention to the M-021 customer-number decision. This is a source/test audit, not runtime acceptance. No Android device, Galaxy J8, or Android screenshot evidence is claimed. References are relative to the repository root.

The customer-number implementation in this PR follows `docs/PRODUCT-LOGIC.md` §3 and `docs/messages/M-021.md` §§1–3: the mobile field is enabled and required by default; the per-sale “مشتری شماره نمی‌دهد” switch starts off; turning it on disables and clears the number field and exposes “فاکتور دیجیتال ارسال نمی‌شود.” The Hub records the explicit decline, issues the sale without sending SMS, and Cloud does not create a customer-visible public invoice. Printing remains an optional, separate choice. No store-wide setting was added.

## PRODUCT-LOGIC §1 — roles and permissions

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Phone pairing receives the manager-granted level; the phone must not grant itself a higher level. | `src/Kandoo.App/Logic/HubPairingDataSource.cs:45-90` consumes the one-use grant and reads the level returned by Hub; `src/Kandoo.App/Logic/DeviceModels.cs:5-27` validates supported levels. | Pairing contract is covered by the app/Hub pairing tests. GAP: a repository-wide audit did not find client-side permission checks matching every Hub route; server authorization remains authoritative, and M-020 parity needs a dedicated audit. |
| Seller/operator/manager controls in store screens must match Hub authorization. | `src/Kandoo.App/CreateInvoicePage.xaml.cs:83-129` does not gate price edits by operator level. `src/Kandoo.App/DevicesPage.xaml.cs:97-139` administers devices from the owner session. | GAP: invoice line-price controls and other role-gated UI do not yet consistently hide/disable actions by operator level. Do not treat client visibility as a server security boundary. |

## PRODUCT-LOGIC §2 — Hub, Cloud, and offline data flow

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Explicit no-number sales stay on Hub and are not exposed through a customer invoice token/account. | `src/Kandoo.Hub/HubOperationService.cs:300-350, 439-455`; `src/Kandoo.Cloud/PublicInvoiceReplicationProjection.cs:95-124`. | Hub test `tests/Kandoo.Hub.Tests/C98DemoSmsTests.cs` covers required explicit decline/no SMS; Cloud test `tests/Kandoo.Cloud.Tests/R1VerticalSliceTests.cs` verifies replication log acceptance without a public token. |
| Hub-unreachable work must be queued and described plainly. | `src/Kandoo.App/Platforms/Android/AndroidStoreProductOutbox.cs:60-85, 87-120` implements a product-create-only offline queue. `src/Kandoo.App/Logic/HubInvoiceDataSource.cs:21-64` submits invoice drafts synchronously. | GAP: there is no Android invoice draft/issue offline queue; an unreachable Hub prevents an invoice from being issued by this form. |

## PRODUCT-LOGIC §3 — invoice lifecycle

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Sale is active; rental and other-services tabs are visible but disabled. | `src/Kandoo.App/CreateInvoicePage.xaml:38-57` currently has a sale-only product-entry flow. `src/Kandoo.Hub/HubInvoiceApiEndpoints.cs` lists supported service types. | GAP: the app screen does not yet render the disabled service tabs. Hub coverage exists; client surface remains incomplete. |
| Product picker supports numeric tag and same-name cascading options. | `src/Kandoo.App/CreateInvoicePage.xaml:39-52` currently asks for a product ID and free-form quantity/price. | GAP: tag search and cascading name/product selection are not implemented in this screen. |
| Payment methods and recorded balance/discount are represented on issue. | `src/Kandoo.App/CreateInvoicePage.xaml:38-69` has no payment or discount controls; issue is called at `src/Kandoo.App/CreateInvoicePage.xaml.cs:119-129`. | GAP: payment entry, credit/remaining-balance display, and discount controls are absent in this client form. |
| Printing is optional and independent of digital delivery. | `src/Kandoo.App/CreateInvoicePage.xaml:60-63`; status handling is at `src/Kandoo.App/CreateInvoicePage.xaml.cs:131-145`. | Existing app tests cover invoice wire contracts. GAP: this form records print intent in its UI but does not yet call a physical print adapter; no-number behavior does not change that pre-existing print path. |
| Phone number is required by default; explicit per-sale decline disables and clears it, shows the exact no-digital-invoice notice, permits sale, sends no SMS, and never exposes a customer invoice. | `src/Kandoo.App/CreateInvoicePage.xaml:18-36`; `src/Kandoo.App/CreateInvoicePage.xaml.cs:23-33, 97-117, 131-145`; `src/Kandoo.App/Logic/HubInvoiceDataSource.cs:21-45`; Hub and Cloud enforcement cited under §2. | `tests/Kandoo.App.Tests/M021CustomerNumberSwitchTests.cs`, `tests/Kandoo.Hub.Tests/C98DemoSmsTests.cs`, and `tests/Kandoo.Cloud.Tests/R1VerticalSliceTests.cs`. No-number marker is not added to the invoice list: the list route is not yet supported by Hub. |
| Issue assigns a display number only at issue; original invoices are not silently edited/deleted. | `src/Kandoo.App/CreateInvoicePage.xaml.cs:113-149`; Hub issue is `src/Kandoo.Hub/HubOperationService.cs:395-448`. | Hub invoice lifecycle and immutability tests cover issuance. GAP: the store invoice list is still a Hub-unsupported placeholder (`src/Kandoo.App/InvoicesListPage.xaml.cs:32-45`), so it cannot display a no-number marker yet. |

## PRODUCT-LOGIC §4 — products and invoice picker

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Product name, price, and quantity are required; blank numeric tag is auto-assigned. | `src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs:39-46, 82-94`; `src/Kandoo.App/Logic/AndroidStoreProductCreateFlow.cs:10-48`. | `tests/Kandoo.App.Tests/AndroidStoreProductCreateFlowTests.cs` plus product create contract tests. |
| Group/subgroup are distinct cascading selectors. | `src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs:19-25, 46-53, 72-94`. | App product group/cascade tests cover mapping and selection. |
| Custom fields are ordered and add/remove via plus/minus. | No matching controls/rows found in the Android create form (`AndroidStoreProductCreatePage.cs:72-94`). | GAP: custom-field rows and plus/minus controls are not implemented on the phone create form. |
| Invoice picker options are scoped to products with the same store/name. | The current create-invoice screen uses a product-ID text entry (`CreateInvoicePage.xaml:39-42`). | GAP: the invoice picker has not yet been upgraded to tag search and same-name cascading options. |

## PRODUCT-LOGIC §5 — customers, OTP, SMS, and balances

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Customer OTP/list/detail calls use verified customer sessions; invoice lists are requested for the logged-in customer. | `src/Kandoo.App/Logic/CustomerApiClient.cs:76-188`; `src/Kandoo.App/CustomerInvoicesPage.xaml.cs` and `CustomerInvoiceDetailPage.xaml.cs`. | `tests/Kandoo.App.Tests/CustomerHardeningTests.cs`, `CustomerViewStateTests.cs`, and P-31 vector tests. |
| A customer never sees an invoice explicitly issued without a number. | No public invoice is projected for `customer_phone_declined=true` (`src/Kandoo.Cloud/PublicInvoiceReplicationProjection.cs:95-124`); customer list consumes the Cloud account response. | Cloud end-to-end regression test asserts no public token exists for the anonymous issue. |
| Store customer directory and balances reflect Hub invoices. | `src/Kandoo.App/CustomersPage.xaml.cs:132-144` loads `HubCustomersDataSource`; mapping/aggregation is in `src/Kandoo.App/Logic/HubCustomersDataSource.cs`. | Directory and balance-aggregation tests cover existing mapped fields. GAP: balance/receivable coverage depends on the Hub projection and remains incomplete wherever Hub data is absent. |

## PRODUCT-LOGIC §6 — devices and pairing

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Manager generates a short-lived one-use code and chooses the level; phone consumes it and does not alter it. | `src/Kandoo.App/DevicesPage.xaml.cs:97-139`; `src/Kandoo.App/Logic/HubDeviceAdministrationDataSource.cs:47-95`; `src/Kandoo.App/Logic/HubPairingDataSource.cs:22-89`. | Pairing-grant and phone QR tests cover payload restrictions, consumption, and returned level. |
| Manager can change a device level or revoke access. | `src/Kandoo.App/DevicesPage.xaml.cs` device action handlers; `src/Kandoo.App/Logic/HubDeviceAdministrationDataSource.cs:98-182`. | Existing device administration tests cover route wiring. GAP: do not claim every phone navigation entry exposes the complete manager workflow. |

## PRODUCT-LOGIC §7 — first run and backup

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Windows first run has store details, manager verification, and backup as three steps. | `src/Kandoo.App/SetupWizardPage.xaml:59-74, 83-127, 207-243`; `src/Kandoo.App/SetupWizardPage.xaml.cs:111-156, 205-215, 489-493`. | Setup wizard tests and CI screenshot workflow cover the Windows form; screenshots do not establish Android runtime behavior. |
| Backup path and schedule are retained. | `src/Kandoo.App/SetupWizardPage.xaml.cs:38-44, 489-493`. | Existing setup configuration tests. GAP: Android backup-folder selection via `ACTION_OPEN_DOCUMENT_TREE` is part of M-024 §2 and is not implemented in this PR. |

## PRODUCT-LOGIC §8 — accounting

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Store accounting reads derived Hub reports; it does not silently invent amounts. | `src/Kandoo.App/Platforms/Android/AndroidStoreAccountingPage.cs`; `src/Kandoo.App/Logic/HubAccountingDataSource.cs`. | Accounting mapper/source tests cover currently exposed fields. GAP: full parity with all MVP-2 accounting concepts is not claimed by this invoice PR. |

## PRODUCT-LOGIC §9 — Holoo

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Holoo import/capture uncertainty enters review rather than silently issuing. | `src/Kandoo.App/ReviewQueuePage.xaml.cs:242-283, 290-322, 361-440`; Hub review source `src/Kandoo.App/Logic/HubReviewQueueDataSource.cs`. | Capture/Holoo connector integration tests cover server-to-review behavior. GAP: this audit does not establish live integration against a store's Holoo database. |

## PRODUCT-LOGIC §10 — platform-specific UX

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Android uses a single-column phone shell and bottom navigation; pairing is a phone flow. | `src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs:1-110`; `src/Kandoo.App/Logic/HubPairingDataSource.cs:22-89`. | `tests/Kandoo.App.Tests/C92PhoneChromeBoardTextTests.cs` gates board-sourced navigation copy. GAP: source-level tests are not Android runtime/device acceptance. |
| Phone controls remain large and RTL. | `src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs:35-40, 60-69`; phone chrome applies RTL in the Android pages. | Board/text tests cover copy; no Galaxy J8 acceptance is asserted here. |

## PRODUCT-LOGIC §11 — undecided logic

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| No store-wide default for the customer-number choice. | The switch is page-local in `src/Kandoo.App/CreateInvoicePage.xaml:23-36`; no preference is read or written by this control. | `M021CustomerNumberSwitchTests` checks that the customer decline is submitted per invoice. No store-wide preference is introduced. |
| Phone-only stores and extra unapproved fields remain undecided. | No new behavior in this PR. | GAP/STOP: do not implement without a PO decision. |

## PRODUCT-LOGIC §12 — decision record

| Rule | File and line evidence | Test or GAP |
|---|---|---|
| Changes to approved logic require owner approval and a traceable policy reference. | `docs/PRODUCT-LOGIC.md:1-12` and `docs/messages/M-021.md:1-4`. | This PR changes only the already-decided customer-number behavior and cites those sections in its PR description. |
