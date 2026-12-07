# Q-C-HOLOO-09 — Store-facing wording: who owns the authoritative string set?

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §2 (check 2 on 24 screens, check 8 on 18) · **Status**: open, for the PM

M-025 §4: no «Hub», no port, no English exception text on a store screen; the sentence is «سرویس کندو در دسترس نیست» with «تلاش دوباره». M-024 §1 removes the SMS/capture/diagnostics panels from the store UI. Both are **partly** done: the shared card exists and the list screens use it, but actions and three page titles still leak. Measured counts on this branch:

| Leak | Where | Count |
|---|---|---|
| `exception.Message` appended to a Persian prefix (raw English socket/HTTP text) | `SettingsPage.xaml.cs` 13, `ReviewQueuePage.xaml.cs` 7, `DevicesPage.xaml.cs` 6, `InvoiceDetailsPage.xaml.cs` 6, `ProductEditorPage.xaml.cs` 4, `CreateInvoicePage.xaml.cs` 2, `InvoicesListPage.xaml.cs` 2, `ReturnsPage.xaml.cs` 2, `MainPage.xaml.cs` 6 | **~48 sites** |
| The word «هاب» on a store screen | `SettingsPage.xaml:26,46,80,118,269`, `AccountingPage.xaml:109`, `StatesPage.xaml:56`, `DevicesPage.xaml:88`, `SetupWizardPage.xaml:194`, plus status strings in `CustomersPage`/`ReturnsPage`/`InvoicesListPage` | 10+ |
| An **HTTP status code** in store copy | `HubCustomersDataSource.cs:109` («HTTP 404»), `HubReturnsDataSource.cs:291` | 2 |
| An **agent question id** in store copy | `ProductsPage.xaml.cs:75` («[؟] Q-C93-01») | 1 |
| A **build hash** as the version | `HubStatusDataSource.cs:259-262` renders `1.0.0+bd77b4ff…` (`Page-Settings-light.png`) | 1 |
| A raw enum / host name | `DevicesPage.xaml.cs:269` (`پلتفرم: HUB`), `DevicesPage.xaml:88` (`localhost`) | 2 |
| An **internal folder path** | `SetupWizardPage.xaml:161` (`outbox/demo-sms.log`) | 1 |

**Why this is a question and not a fix**: the strings live in three lanes (C-WIN-A/B, C-AND-STORE, C-PLAT) and `PRODUCT-LOGIC.md` §11 already lists "exact Persian wording of each button and message" as the **designer's proposal, reviewed after the demo** — i.e. undecided. If I fix the 48 sites with wording of my own invention I create 48 new strings nobody approved, which is exactly the failure M-019 §1 warns about.

**What I need**:

1. **One shared error component** (the `HubServiceMessages` pattern extended to actions: title + one Persian sentence + «تلاش دوباره» + «کپی گزارش خطا» holding the raw text), owned by one lane. Today every page re-implements it.
2. The **approved short strings** for the five sentences that must appear: service unavailable, save failed, duplicate, name-clash, permission refused. The last one does not exist anywhere yet because the Hub never returns `INSUFFICIENT_LEVEL`.
3. A ruling on **technical values that are arguably legitimate**: the store id on Settings (a support person may need it), the version on Settings, the LAN address on Devices. My audit marks all three as leaks per M-025 §4's literal text; the PM may want to keep them behind «کپی گزارش خطا» instead.

Also note the contradiction this creates with M-029 §4: 18 of 24 screens cannot be marked done on check 2 until this string set exists.
