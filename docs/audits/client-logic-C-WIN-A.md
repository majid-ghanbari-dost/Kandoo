# C-WIN-A client logic self-audit — M-021 §3 / M-029

Static review against main `6689764f4ae5ddb6469fc43d4950d0d7321f0180` plus this PR's app changes. GAP means not verified or not implemented; this is not a journey-test or screenshot pass. References are repository-relative. Synthetic tests do not establish real-device behavior.

## Invoice (PRODUCT-LOGIC §3)
| Rule | Evidence / test | Result |
|---|---|---|
| Service tabs, product picker by tag and cascading name | `src/Kandoo.App/CreateInvoicePage.xaml:25`; `CreateInvoicePage.xaml.cs:33-54` accepts a typed product identifier | GAP: picker/tabs not established |
| Lines, payment and discount | `CreateInvoicePage.xaml.cs:54-65,96-111`; `Logic/HubInvoiceDataSource.cs:95` | GAP: line entry exists; payment and discount not wired in this flow |
| Optional physical print | `CreateInvoicePage.xaml.cs:113-120` | GAP: UI only reports queued intent; this flow's `IssueAsync` does not transmit print |
| Customer-number switch default required, off clears/disables and sends explicit declined flag | `CreateInvoicePage.xaml.cs:96-99`, `Logic/HubInvoiceDataSource.cs:21-33` | GAP: no switch or `customer_phone_declined`; omits phone when empty, server on reviewed main requires it. No end-to-end test |
| No-number marker and no SMS status | `InvoicesListPage.xaml.cs`; `Logic/HubInvoiceDataSource.cs` | GAP: no verified route-backed no-number projection/test |
| Role restrictions and Persian error | `CreateInvoicePage.xaml.cs:125-130` | GAP: this flow exposes exception message; no demonstrated server-matched per-level client check |

## Review (PRODUCT-LOGIC §3)
| Rule | Evidence / test | Result |
|---|---|---|
| Explanation and image with extracted reading | `ReviewQueuePage.xaml.cs:204-225`; `ReviewQueuePage.xaml` | GAP: image/reading layout and plain-language reasons require actual data-path and visual verification |
| Correct and issue only valid pending real review | `ReviewQueuePage.xaml.cs:289-303,363-378`; `ReviewActionPolicyTests.OnlyRealPendingReviewWithHubSettingsAllowsMutations` | PARTIAL: demo and issued-row guard tested; no role-matrix or full journey proof |

## Setup and local service (PRODUCT-LOGIC §§1, 7)
| Rule | Evidence / test | Result |
|---|---|---|
| Three steps, demo-only outbox and verification | `SetupWizardPage.xaml.cs:208-222,260-270,287-340`; `SetupDemoVerificationTests` | PARTIAL: service-level tests; real three-step journey and 200 ms feedback not proven |
| Backup path/schedule persisted and actual scheduled backup | `SetupWizardPage.xaml.cs:482-493`; `SetupConfigurationTests` | PARTIAL: preference persistence only; scheduled backup is not proven by these client tests |
| First user manager | `SetupWizardPage.xaml.cs:402-475` | GAP: client test establishing first-user level not identified |
| Long-lived service and retry address | `App.xaml.cs:22-23,102`, `Logic/HubRuntime.cs`, `Logic/HubSupervisor.cs`, `Logic/HubConnectionResolver.cs`; `HubSupervisorTests`, `HubRetryAddressTests` | PARTIAL: watchdog and retry-address unit coverage; 10-minute real app/navigation/health journey and log-based diagnosis remain unverified. Some pages retain their own cached settings |

## Products, customers, devices and Android (other screen owners)
| Rule | Evidence / test | Result |
|---|---|---|
| Product required fields, auto tag, custom rows, group/subgroup | `ProductEditorPage.xaml.cs`, `tests/Kandoo.App.Tests/C96Group3ProductsCustomersTests.cs` | Outside C-WIN-A screen ownership; full M-028 lifecycle not audited here |
| Customer balances and device pairing/level/revoke | `CustomersPage.xaml.cs`, `DevicesPage.xaml.cs` | Outside C-WIN-A screen ownership; no claim of completeness |
| Android pairing and offline queue | `Platforms/Android/AndroidStoreProductOutbox.cs` | Outside C-WIN-A ownership; no claim of completeness |

No screen is claimed done under M-029 without the lifecycle/checklist rows and green real journey tests.
