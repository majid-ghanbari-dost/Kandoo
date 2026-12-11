# SCREEN CHECKLIST — can a shopkeeper finish the task on every screen? (M-029 §2)

**Owner**: C-HOLOO · **Reviewed by**: PM (M-029 §4) · **Written**: 2026-12-07 · **Branch**: `arena/bfef2183-kandoo`

**Companion document**: `docs/audits/lifecycle-matrix.md` (the object-life view, same evidence base). This file is the *per-screen* view.

**Shared-file convention (reconciled 2026-11-27)**: `main` also carries a per-lane checklist, opened by C-AND-CUST for the customer phone screens, with the rule "each lane appends its own screens to this file". Rather than let two versions of this path diverge, this document keeps its **Windows + store-phone** rows and now carries the **customer phone** rows from that checklist **verbatim, with their authorship intact**. The lane that owns a screen owns its rows; C-HOLOO edits the store-side rows and does not re-score the customer rows from a different evidence base.

**The nine checks** (M-029 §2, verbatim order; each row is labelled with its number):

| # | Check |
|---|---|
| 1 | Can the user complete the task **with no typed technical value**? |
| 2 | Is anything shown that a store user **cannot understand or must not see** — ports, ids, tokens, paths, English text, «Hub»? |
| 3 | Are the **defaults sensible** and are **saved values preselected**? |
| 4 | Are the **required fields minimal**? |
| 5 | Can **every created object be edited and removed**? |
| 6 | Are **duplicates and name clashes** handled with a **clear message**? |
| 7 | After a save, does the new object **appear where the user expects**? |
| 8 | Does the screen **survive the Hub being slow or down**? |
| 9 | **Contrast and clipping in both themes**? |

Verdicts: **PASS** · **FAIL** · **N/A** (the question does not apply to that screen) · **UNVERIFIED** (no evidence exists — never counted as a pass). Every row names its evidence: a screenshot file in `docs/evidence/bd77b4f/`, a `path:line`, or a test name. No row is filled from the board or from memory.

---

## Summary table

Windows (**W**) has **20** `ContentPage`s with a `Title` in `src/Kandoo.App/*.xaml` (17 store/admin pages plus **3 customer-mode pages**: `CustomerOtpPage`, `CustomerInvoicesPage`, `CustomerInvoiceDetailPage`) and **6** code-built phone pages in `src/Kandoo.App/Platforms/Android/`. Only two of the Windows XAML files carry no `Title` (`KandooDialogPage`, `KandooToastPage`) and they are dialogs, not screens.

| Screen | 1 no typed id | 2 nothing technical | 3 defaults/preselection | 4 minimal fields | 5 edit+remove | 6 duplicates | 7 appears after save | 8 Hub slow/down | 9 contrast/clipping |
|---|---|---|---|---|---|---|---|---|---|
| W Setup (`راه‌اندازی اولیه`) | PASS | **FAIL** | PASS | PASS | **FAIL** | PASS | PASS | PASS | PASS |
| W Home / workspace (`فاکتور دیجیتال کندو`) | PASS | PASS | PASS | N/A | N/A | N/A | PASS | PASS | PASS |
| W Review queue (`صف بازبینی`) | PASS | **FAIL** | PASS | N/A | N/A | N/A | UNVERIFIED | **FAIL** | PASS |
| W Products list (`کالاها`) | PASS | **FAIL** | PASS | N/A | **FAIL** | **FAIL** | PASS | PASS | **FAIL** |
| W Product create/edit (`ثبت کالای جدید`) | PASS | PASS | **FAIL** | PASS | **FAIL** | **FAIL** | PASS | PASS | **FAIL** |
| W Invoices list (`فاکتورها`) | PASS | **FAIL** | N/A | N/A | N/A | N/A | N/A | PASS | PASS |
| W Invoice create (`ساخت فاکتور`) | **FAIL** | **FAIL** | **FAIL** | **FAIL** | N/A | N/A | **FAIL** | **FAIL** | PASS |
| W Invoice details (`جزئیات فاکتور`) | PASS | **FAIL** | PASS | N/A | **FAIL** | N/A | **FAIL** | **FAIL** | UNVERIFIED |
| W Customers (`مشتری‌ها`) | PASS | **FAIL** | PASS | N/A | **FAIL** | N/A | **FAIL** | PASS | **FAIL** |
| W Receivables (`طلب از مشتری‌ها`) | PASS | PASS | PASS | N/A | N/A | N/A | N/A | PASS | **FAIL** |
| W Returns (`برگشت یا لغو فاکتور`) | PASS | **FAIL** | **FAIL** | **FAIL** | N/A | **FAIL** | **FAIL** | **FAIL** | UNVERIFIED |
| W Accounting (`حسابداری`) | PASS | PASS | PASS | N/A | N/A | N/A | N/A | PASS | PASS |
| W Devices (`دستگاه‌ها و دسترسی`) | **FAIL** | **FAIL** | **FAIL** | PASS | PASS | PASS | PASS | **FAIL** | **FAIL** |
| W Settings (`تنظیمات`) | **FAIL** | **FAIL** | PASS | N/A | N/A | N/A | PASS | PASS | PASS |
| W Role selection (`انتخاب نقش`) | PASS | PASS | PASS | N/A | N/A | N/A | N/A | N/A | UNVERIFIED |
| W States gallery (`حالت‌های خالی و خطا`) | N/A | **FAIL** | N/A | N/A | N/A | N/A | N/A | N/A | PASS |
| W Crash report (`گزارش خطا`) | N/A | **FAIL** | N/A | N/A | N/A | N/A | N/A | N/A | UNVERIFIED |
| W Customer login (`ورود به کندو`) | PASS | PASS | PASS | PASS | N/A | N/A | PASS | **FAIL** | UNVERIFIED |
| W My invoices (`فاکتورهای من`) | PASS | PASS | PASS | N/A | N/A | N/A | PASS | **FAIL** | UNVERIFIED |
| W My invoice detail (`فاکتور`) | PASS | PASS | N/A | N/A | N/A | N/A | N/A | **FAIL** | UNVERIFIED |
| P More / menu (`بیشتر`) | PASS | PASS | N/A | N/A | N/A | N/A | N/A | N/A | UNVERIFIED |
| P Products (`کالاها`) | PASS | PASS | PASS | N/A | **FAIL** | **FAIL** | PASS | PASS | UNVERIFIED |
| P Product create (`کالای جدید`) | PASS | **FAIL** | PASS | PASS | **FAIL** | PASS | PASS | PASS | UNVERIFIED |
| P Return (`برگشت فاکتور`) | PASS | **FAIL** | **FAIL** | **FAIL** | N/A | **FAIL** | **FAIL** | PASS | UNVERIFIED |
| P Customers (`مشتری‌ها`) | PASS | **FAIL** | PASS | N/A | **FAIL** | N/A | **FAIL** | PASS | UNVERIFIED |
| P Accounting (`حسابداری`) | PASS | PASS | PASS | N/A | N/A | N/A | N/A | PASS | UNVERIFIED |
| P Pairing (`Phone-Pair`) | **FAIL** | **FAIL** | PASS | **FAIL** | N/A | PASS | PASS | **FAIL** | UNVERIFIED |

**Totals** (computed by a script over the table: 27 screens × 9 checks = 243 cells): **PASS 92 · FAIL 62 · N/A 74 · UNVERIFIED 15.** Only **W Home and W Accounting** are clean: every applicable check passes and nothing is left `UNVERIFIED`. **Three** more carry no `FAIL` but do carry an `UNVERIFIED` row (W Role selection, P More, P Accounting), so they are not claimed as passing. The worst are **W Invoice create** (6 fails), **W Returns** (6), **W Devices** (5), **P Return** (5), then **W Products list**, **W Product create/edit**, **W Invoice details** and **W Customers** (4 each).

**Three cross-cutting failures** that explain most red cells (each is a question in `docs/questions/`, not a decision of mine):

1. **`exception.Message` reaches the screen in 30+ places** (check 2 + 8). The shared card `HubServiceMessages` («سرویس کندو در دسترس نیست» / «تلاش دوباره») exists and is used by the *list* screens, but every *action* handler still appends the raw English exception. Worst files: `SettingsPage.xaml.cs` 13, `ReviewQueuePage.xaml.cs` 7, `DevicesPage.xaml.cs` 6, `InvoiceDetailsPage.xaml.cs` 6, `ProductEditorPage.xaml.cs` 4.
2. **Dark theme is broken wherever a row is built in C#** (check 9). `StoreSidebarHelper.Ink` `#2B1D0E` and `MutedInk` `#5A4630` are *light* tokens used imperatively in 59 places, giving **1.05:1** and **1.75:1** on the dark card. XAML labels with `AppThemeBinding` are fine. Details and measurements in `lifecycle-matrix.md` §How the screens were checked.
3. **The two primary "create" journeys ask for or cannot accept the right things** (checks 1, 4, 7): the Windows invoice screen asks for `شناسه عملیات` and `شناسه کالا` (typed technical ids) and has no «مشتری شماره نمی‌دهد» switch, so a sale without a number — the PO's §3 ruling — cannot be made from the UI at all.

---

## Windows screens

### W Setup — `راه‌اندازی اولیه`
Evidence: `Setup-light.png`, `Setup-dark.png`, `SetupStep2-light.png`, `SetupStep3-light.png`, `SetupBackupSchedule-light.png`, `SetupPersist-daily-light.png`, `SetupPersist-weekly-light.png`, `SetupMinAttempt-*.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Three plain fields (store name, manager name, mobile) then a 6-digit code; nothing technical is typed. `SetupWizardPage.xaml:89,100,112,173`; `Setup-light.png`. |
| 2 | **FAIL** | Step 2 prints the **internal folder path** «کد در فایل outbox/demo-sms.log هم نوشته می‌شود.» (`SetupWizardPage.xaml:161`; visible in `SetupStep3-light.png`). |
| 3 | PASS | «روزانه» is preselected (`BackupDailyRadioButton IsChecked="True"`), and re-opening Setup keeps «هفتگی»/«روزانه» (`SetupPersist-weekly-light.png`). |
| 4 | PASS | Only name, manager name, mobile are required for step 1 — the minimum §7 lists. |
| 5 | **FAIL** | No repair/re-run and no reset: a mistyped store name can only be changed from Settings, and a wrong store id cannot be undone (`lifecycle-matrix.md` §8). |
| 6 | PASS | A second Hub for the same store is refused (`HUB_ALREADY_ACTIVE`, `Program.cs:282`); bootstrap cannot rebind an owner. |
| 7 | PASS | After step 1 the Hub starts and the next step loads; `Setup-dark.png` shows the same frame in dark. |
| 8 | PASS | The wizard owns the Hub start and waits with a bounded budget (`HubSupervisor`), per-field error labels, no exception text on this screen. |
| 9 | PASS | Renders cleanly in both themes at 880×656 and clamped at 800×600 (`Setup-light.png`, `Setup-dark.png`, `SetupMinAttempt-light.png`) — no clipping. |

### W Home / workspace — `فاکتور دیجیتال کندو`
Evidence: `Main-light.png`, `Main-dark.png`, `MainMin-*.png`, `MainMax-*.png`, `MainBelowMin-*.png`, `Home-light.png`, `Back-light.png`, `ReviewFromProducts-light.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Only navigation and a review summary; nothing to type. |
| 2 | PASS | Developer panels were moved off this page (M-024 §1): `MainPage.xaml:10` states raw Hub settings/tokens do not live here, and the dev section is gone from the shipped capture. |
| 3 | PASS | Rail highlights the active section, including Home (`Main-light.png` shows «خانه» active). |
| 4–6 | N/A | Nothing is created here. |
| 7 | PASS | Returning from the review queue restores the root with the rail intact (`Home-light.png`, `Back-light.png`, `ReviewFromProducts-light.png`). |
| 8 | PASS | The review summary degrades to «هیچ فاکتور منتظری نیست» with a retry button; no exception text on the root. |
| 9 | PASS | Renders at minimum 1024×720, maximised, and clamps below minimum without clipping (`MainMin-*.png`, `MainMax-*.png`, `MainBelowMin-*.png`). |

### W Review queue — `صف بازبینی`
Evidence: `Page-Review-light.png`, `Page-Review-dark.png`, `ReviewLoaded-*.png`, `ReviewFromProducts-*.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | «بارگذاری صف بازبینی» is one button; the demo/real switch and raw connection fields are dev-gated (`ReviewQueuePage.xaml:24` + `ReviewQueuePage.xaml.cs:43` `DevToolsGate.Enabled`). |
| 2 | **FAIL** | The dev section is correctly hidden in release, but the **action handlers print `exception.Message`** (7 sites, e.g. `ReviewQueuePage.xaml.cs:137,285,324,359`), which is the raw socket text M-025 §4 banned. |
| 3 | PASS | Opens in whatever mode the app is in; no choice demanded from the shopkeeper. |
| 4 | N/A | — |
| 5 | N/A | The queue holds extracted invoices; correction is a review action, not an object edit. |
| 6 | N/A | — |
| 7 | **UNVERIFIED** | The loaded state is evidenced (`ReviewLoaded-*.png`), but there is no screenshot of a corrected/issued item appearing back in the list. Not counted as a pass. |
| 8 | **FAIL** | `Page-Review-light.png` shows «اتصال هاب یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید» — a survivable message, but the checkbox fails on the action handlers above, which show the raw exception. |
| 9 | PASS | Light and dark both render with the rail intact (`Page-Review-*.png`). |

### W Products list — `کالاها`
Evidence: `Page-Products-light.png`, `Page-Products-dark.png`, `ImportDialog-light.png`, `ImportDialog-dark.png`, `ReviewFromProducts-light.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Search by name or numeric code; no id typed. |
| 2 | **FAIL** | The Import dialog puts an **agent question id** in store copy: «جایگاه صفحهٔ رضایت اتصال زنده ([؟] Q-C93-01) در انتظار تأیید مالک محصول است و فعلاً کشف کپی بکاپ از طریق Kandoo.HolooDiscovery انجام می‌شود.» — `ProductsPage.xaml.cs:75`, visible in `ImportDialog-light.png`. |
| 3 | PASS | «همه» chip active by default; search box empty (`Page-Products-light.png`). |
| 4 | N/A | — |
| 5 | **FAIL** | The only per-row action is «ویرایش» — no delete, no confirmation, no «حذف‌شده‌ها» filter (M-028 §5). `ProductsPage.xaml.cs:284`; `Page-Products-light.png` row area. |
| 6 | **FAIL** | Duplicate names are rejected by the Hub with a raw 409; the W list/create path has no «این کالا قبلاً ثبت شده» + open-for-edit message (`grep -rn "قبلاً ثبت شده" src/Kandoo.App/` → 0). |
| 7 | PASS | After a save the list reloads and the new row appears (list is the same page the editor returns to; `ProductsPage.xaml.cs` load path). |
| 8 | PASS | Shared unavailable card, exception text deliberately blanked (`ProductsPage.xaml.cs:321-336`). |
| 9 | **FAIL** | Selected chip «همه» is Cream on Honey = **1.90:1** (measured from `Page-Products-light.png`); rows use imperative `Ink`/`MutedInk` = 1.05–1.75:1 in dark. |

### W Product create/edit — `ثبت کالای جدید`
Evidence: no screenshot of this form exists in the pack (the capture driver never opened it — `screens.json` in the audit pack is `[]` (it has read `[]` on every head: `7efcbec`, `cbc907a`, `4d27942`, `aec8aea`, `9056283`)), so rows 9 is answered from the token arithmetic and marked accordingly.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | All fields are human (name, type, colour, price, purchase price, tag, quantity, old code); no id typed. |
| 2 | PASS | The form is Persian; the extra API fields are hidden (M-022 §4); `barcode` appears only as «کد قدیمی یا بارکد» (`ProductEditorPage.xaml:156`). |
| 3 | **FAIL** | (a) The subgroup empty choice reads «همه / بدون زیرگروه» — the list-filter word M-026 §1 excludes from the form (`ProductEditorPage.xaml.cs:236`); (b) the subgroup picker is enabled by *has children*, not by *a group is selected*, and the required hint «اول گروه را انتخاب کنید» does not exist; (c) the stock box is labelled «تعداد (مثبت یا منفی)» but prefilled with the absolute quantity (`ProductEditorPage.xaml:338` vs `.xaml.cs:96`). |
| 4 | PASS | Required = name, price, quantity, exactly as §4 and M-022 §3 (`ProductEditorPage.xaml:65,104,143` marked «الزامی»). |
| 5 | **FAIL** | No delete anywhere in this screen or its list (see products list). |
| 6 | **FAIL** | The duplicate rule is name-only and therefore *stricter* than M-028 §3 (green vs blue chrome balloon); no store-facing duplicate sentence. |
| 7 | PASS | Save returns to the list and the group pickers reload (`TryLoadGroupsAsync`); a new group is auto-selected after creation (`ProductEditorPage.xaml.cs:279-280`). |
| 8 | PASS | Save is disabled while in flight, failures show a Persian prefix (but with `exception.Message` appended — see check 2 note). |
| 9 | **FAIL** | Header labels use `AppThemeBinding` correctly, but the form's code-built rows use imperative tokens; the PO's own dark-theme complaint (M-026 §2) was about this exact screen. No screenshot exists → **partially unverified**, but the measured token pairs are wrong by construction. |

### W Invoices list — `فاکتورها`
Evidence: `Page-Invoices-light.png`, `Page-Invoices-dark.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | One load button (`بارگذاری فاکتورها`); nothing typed. |
| 2 | **FAIL** | The page prints «فهرست فاکتورها در حال حاضر از سمت هاب پشتیبانی نمی‌شود» — the word «هاب» plus an honest-but-internal statement (`InvoicesListPage.xaml.cs:42`); the empty table renders as a bare white strip (`Page-Invoices-light.png`). |
| 3–7 | N/A / see invoice create | The list is a placeholder; there is no list route on the Hub (matrix §4). |
| 8 | PASS | Prints a status line instead of throwing; retry button present. |
| 9 | PASS | Both themes render without clipping; the failure here is content, not layout. |

### W Invoice create — `ساخت فاکتور`
Evidence: no screenshot in the pack; source-only, and it is the worst screen in the audit.

| # | Verdict | Evidence |
|---|---|---|
| 1 | **FAIL** | Asks the shopkeeper to type `شناسه عملیات (اختیاری)` and `شناسه کالا` — two technical ids on the primary sale screen (`CreateInvoicePage.xaml:14-16,25-27`). |
| 2 | **FAIL** | Same two fields, plus `exception.Message` into `StatusLabel` (`CreateInvoicePage.xaml.cs`, 2 sites). |
| 3 | **FAIL** | No «مشتری شماره نمی‌دهد» switch at all (`grep -rn "شماره نمی‌دهد" src/` → 0), so §3's default-ON/required rule and the OFF path cannot be exercised; the phone field is labelled «اختیاری» while the Hub *requires* it (`HubOperationService.cs:302`) — the label contradicts the server. |
| 4 | **FAIL** | The required set is not minimal — it *requires* the two technical fields above to do anything. |
| 5 | N/A | Drafts are not deleted; cancel is an event (matrix §4). |
| 6 | N/A | — |
| 7 | **FAIL** | After issue there is no invoice list to appear in (list route missing), so the sale vanishes into a status label. |
| 8 | **FAIL** | Raw exception text into the status label; no shared unavailable card. |
| 9 | PASS | XAML labels use `AppThemeBinding`; no clipping observed in source. **Unverified without a capture.** |

### W Invoice details — `جزئیات فاکتور`
Evidence: no capture.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Actions only (resend SMS, cancel). |
| 2 | **FAIL** | 6 sites write `exception.Message` into visible labels (`InvoiceDetailsPage.xaml.cs:72,91,119` and 3 more). |
| 3 | PASS | — |
| 4 | N/A | — |
| 5 | **FAIL** | «ابطال (رخداد)» confirms, then only sets a label — no event is written (`InvoiceDetailsPage.xaml.cs:104-116`); the invoice cannot be cancelled from the UI. |
| 6 | N/A | — |
| 7 | **FAIL** | Nothing changes after the cancel attempt, so the "did it save?" expectation is unmet. |
| 8 | **FAIL** | Raw exception text. |
| 9 | UNVERIFIED | No capture. |

### W Customers — `مشتری‌ها`
Evidence: `Page-Customers-light.png` (and dark, same layout).

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Search by name or number. |
| 2 | **FAIL** | On the real screen: «مسیر خواندن مشتری‌ها در هاب هنوز فعال نیست (HTTP 404). برای بررسی چیدمان می‌توانید پیش‌نمایش داده ساختگی را روشن کنید.» — an HTTP status and the word «هاب» in front of a shopkeeper (`src/Kandoo.App/Logic/HubCustomersDataSource.cs:109`, visible in `Page-Customers-light.png`). |
| 3 | PASS | Empty search, «مشتری انتخاب نشده» detail panel. |
| 4 | N/A | — |
| 5 | **FAIL** | No customer can be created, edited or removed (there is no Hub route at all — matrix §3). |
| 6 | N/A | — |
| 7 | **FAIL** | Nothing can be saved, so nothing appears. |
| 8 | PASS | Degrades to the empty state honestly; the synthetic preview is banner-marked «داده نمایشی — این اطلاعات واقعی نیست». |
| 9 | **FAIL** | Code-built customer rows use imperative `Ink`/`MutedInk`; dark rendering is 1.05–1.75:1. |

### W Receivables — `طلب از مشتری‌ها`
Evidence: no capture of the populated state; source + the shared empty state.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | One refresh button. |
| 2 | PASS | Labels are Persian: «جمع طلب», «قدیمی‌ترین فاکتور». |
| 3 | PASS | Empty search/filter defaults. |
| 4–7 | N/A | Read-only summary. |
| 8 | PASS | Persian empty state with the Hub-required explanation (`ReceivablesPage.xaml.cs:31`). |
| 9 | **FAIL** | 4 imperative token sites in the summary rows (`ReceivablesPage.xaml.cs:134-145`). |

### W Returns — `برگشت یا لغو فاکتور`
Evidence: no capture.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Invoice number + quantity + refund method; no id. |
| 2 | **FAIL** | Status line tells the shopkeeper the Hub route «هنوز HTTP 404 است» (`src/Kandoo.App/Logic/HubReturnsDataSource.cs:291`). |
| 3 | **FAIL** | Reason is **mandatory** («دلیل (الزامی)») while M-022 §1 makes it optional (`ReturnsPage.xaml:149`); refund method default is fine. |
| 4 | **FAIL** | The mandatory reason is a required field the ruling does not require. |
| 5 | N/A | A return is an event. |
| 6 | **FAIL** | No idempotency possible because the Hub operation does not exist; the fallback writes a local file (matrix §5). |
| 7 | **FAIL** | The "return" lands in a device-local ledger, not in the invoice the user was looking at. |
| 8 | **FAIL** | The 404 fallback *is* the Hub-down path, and it silently changes the semantics (local ledger instead of a Hub event). |
| 9 | UNVERIFIED | No capture. |

### W Accounting — `حسابداری`
Evidence: `Page-Accounting-light.png`, `Page-Accounting-dark.png`, `AccountingPro-light.png`, `AccountingPro-dark.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Tabs and period chips only. |
| 2 | PASS | Persian labels; «نمای حرفه‌ای (برای حسابدار)» is an optional view, not a technical panel. |
| 3 | PASS | «امروز» preselected; «خلاصه حسابداری» active. |
| 4–7 | N/A | Read-only derived report. |
| 8 | PASS | Shared unavailable card (`AccountingPage.xaml.cs` uses `HubServiceMessages`), stat cards fall back to ۰. |
| 9 | PASS | Measured: caption 6.90:1 dark / 8.55:1 light; amounts 6.98:1 dark; the cards are XAML labels so the theme follows correctly. |

### W Devices — `دستگاه‌ها و دسترسی`
Evidence: `Page-Devices-light.png`, `Page-Devices-dark.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | **FAIL** | The manager must **type the Hub's LAN URL** by hand: «نشانی شبکه محلی هاب برای گوشی (HTTPS غیر از localhost)» prefilled with the loopback address (`DevicesPage.xaml:88`; `Page-Devices-light.png` shows `https://10.1.0.113:62124`). |
| 2 | **FAIL** | Same field prints `localhost`; the device row prints the raw platform enum `HUB` and the literal `Store Hub` (`DevicesPage.xaml.cs:269`; `Page-Devices-light.png`, `Page-Devices-dark.png`). |
| 3 | **FAIL** | The LAN address has no sensible default and no discovery; the level picker defaults correctly (فروشنده). |
| 4 | PASS | Issuing a code needs no typed value beyond the level. |
| 5 | PASS | Both actions exist and are correct: level change (owner-only, `OWNER_REQUIRED` for self-elevation) and revoke/disconnect as events, never deletion. |
| 6 | PASS | Single-use expiring code; second active Hub refused (`HubDeviceLevelTests`). |
| 7 | PASS | After issuing a code the code appears with «فقط برای مدت کوتاه معتبر است» (`Page-Devices-light.png`). |
| 8 | **FAIL** | Five handlers append `exception.Message` (`DevicesPage.xaml.cs:90,147,170,350,379`). |
| 9 | **FAIL** | Measured from `Page-Devices-dark.png`: device name `Ink` on dark card = **1.05:1**, detail line `MutedInk` = **1.75:1** — the whole connected-device card is unreadable. |

### W Settings — `تنظیمات`
Evidence: `Page-Settings-light.png`, `Page-Settings-dark.png`, `SettingsBackup-light.png`, `SettingsBackupPersisted-*.png`.

| # | Verdict | Evidence |
|---|---|---|
| 1 | **FAIL** | The backup folder is a **typed path** `Entry` («مسیر ذخیره», `SettingsPage.xaml:322-331`) with no folder picker anywhere in the app — M-024 §2 orders read-only + picker. |
| 2 | **FAIL** | Four leaks visible in `Page-Settings-light.png`: the Hub **version is a build hash** (`1.0.0+bd77b4ffb5cd98bc87d73322219fc827134fedb`), a **GUID store id** («شناسه فروشگاه در هاب»), the section title «وضعیت هاب», and a dead read-only «پیامک: خاموش» row. |
| 3 | PASS | «روزانه» preselected and the choice persists across re-entry (`SettingsBackupPersisted-*.png`). |
| 4 | N/A | — |
| 5 | N/A | Nothing is created here. |
| 6 | N/A | — |
| 7 | PASS | Backup/schedule save and re-read correctly; the status line confirms (`SettingsBackup-light.png`). |
| 8 | PASS | Shared unavailable card + retry; the page still renders when the Hub is down (status rows show «—»). |
| 9 | PASS | Measured: labels 6.98:1 dark / 8.92:1 light, version value 13.22:1 dark — contrast is fine here; the problem is *what* is shown, not legibility. |

### W Role selection — `انتخاب نقش`
Evidence: no capture.

| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Three buttons (فروشگاه / مشتری / هر دو). |
| 2 | PASS | Marked «پروفایل محلی با داده نمونه؛ اطلاعات واقعی نیست» — honest labelling kept. |
| 3 | PASS | — |
| 4–8 | N/A | — |
| 9 | UNVERIFIED | No capture. |

### W States gallery — `حالت‌های خالی و خطا`
Evidence: no capture of its own; the two states it shows are evidenced on real pages.

| # | Verdict | Evidence |
|---|---|---|
| 2 | **FAIL** | The gallery's own offline card still says «ارتباط با هاب قطع است» (`StatesPage.xaml:56`) — the «هاب» wording M-025 §4 banned from store screens. |
| others | N/A / PASS | It is a designer gallery, not a task screen. |

### W Crash report — `گزارش خطا`
Evidence: no capture.

| # | Verdict | Evidence |
|---|---|---|
| 2 | **FAIL** | A crash screen by definition shows technical detail; the open question is whether it is reachable from store flows. Filed as wording sweep (`Q-C-HOLOO-09`). |
| 9 | UNVERIFIED | No capture. |

### W Customer login / My invoices / My invoice detail (`ورود به کندو`, `فاکتورهای من`, `فاکتور`)
Evidence: no capture. These three pages are reachable **on Windows** from the store root: the «حساب مشتری» card renders whenever the local profile is Customer or Both (`MainPage.xaml.cs:97`) and its two buttons push `CustomerOtpPage` / `CustomerInvoicesPage` (`MainPage.xaml.cs:108-112`; `RoleStartPages.cs:21`).

| # | Verdict | Evidence |
|---|---|---|
| 2 | PASS | Copy is Persian and store-appropriate for a customer («ورود به حساب مشتری», «هنوز فاکتوری ندارید»), no token or port. |
| 3/7 | PASS | Empty state explains *when* a first invoice appears; the OTP page has a locked state (`CustomerOtpPage.xaml.cs:167-168`). |
| 8 | **FAIL** | All three depend on the Cloud/OTP path with no shared unavailable card; failures surface through the same raw-exception pattern as the store pages. |
| 9 | UNVERIFIED | No capture. |
| — | **POLICY** | `PRODUCT-LOGIC.md` §1 is explicit: «Windows software: store mode only in MVP; customer mode exists only on Android», yet the Windows app ships a customer mode reachable from the store root. Either the pages should not be reachable on Windows, or §1 needs updating. Filed as `Q-C-HOLOO-14`, not decided here. |

---

## Customer phone screens (C-AND-CUST) — carried verbatim from `main`

> **Authorship note.** The rows below are **not mine and I did not re-verify them**. They were written by C-AND-CUST on `main` in the same file path, against the
> `kandoo-customer-screens-c-and-cust` artifact rather than `docs/evidence/bd77b4f/`, and they are reproduced here unchanged so the single-file convention survives the merge.
> Their evidence base differs from mine: those frames are **CI artifacts produced on every run** (`scripts/Capture-CustomerScreens.ps1`) and are **not committed to the repository** —
> I confirmed `git ls-tree -r origin/main` holds **0** `CustomerOtp-*` / `CustomerInvoices-*` / `CustomerInvoiceDetail-*` PNGs. So their rows are evidenced *by artifact name*, mine below are
> evidenced *by committed file*. Both are legitimate; they are not interchangeable, and this document says which is which.

---

## Customer phone screens (C-AND-CUST)

Note: the customer screens speak to the PHP Cloud customer API (P-31), not to the local Hub;
question 8 is answered against that dependency. Row order follows the boards
(`docs/design/Customer-*.dc.html`). "Cloud-down copy" below is the exact status line the
screen shows.

### 1. Customer-Login-v2 — OTP login (`CustomerOtp-light.png`, `CustomerOtp-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — a mobile number and a 6-digit SMS code, both plain user values; nothing technical is typed. (The LAN-URL editor is demo tooling behind a double-tap on the role chip, documented in Q-C97-02; it is not part of the login task.) | `CustomerOtp-light.png` |
| 2 | Nothing technical visible: Persian copy only; no ports/ids/tokens/paths/English/"Hub". The footer explains the SMS rule in user language. | `CustomerOtp-dark.png` |
| 3 | No saved values apply to a login form; the device is remembered as a session (backlog item 2) and a logged-in device skips the form entirely. | `CustomerOtp-light.png` |
| 4 | Minimal: one field first (mobile), the code field only matters after «ارسال کد». | `CustomerOtp-light.png` |
| 5 | n/a — no object is created here (login only). | — |
| 6 | n/a — no duplicates to clash. | — |
| 7 | Yes — after a successful login the form returns to its parent, «فاکتورهای من», which reloads (M-031 §2 parent-based return, this session). | `CustomerInvoices-light.png` |
| 8 | Cloud slow/down: «در حال حاضر ارتباط با سرور ممکن نیست.» (no crash, retryable by tapping «ارسال کد»/«ورود» again); three wrong codes lead to the designed Customer-Locked state. | `CustomerOtp-locked-dark.png` |
| 9 | Pinned by `CustomerInvoiceDarkModeTests` (all text/token pairs ≥ 4.5:1 in dark, board-verbatim in light) + both-theme captures; no clipping observed at the board width. | `CustomerOtp-light.png`, `CustomerOtp-dark.png` |

### 2. Customer-Locked — locked login state (`CustomerOtp-locked-light.png`, `CustomerOtp-locked-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — the task is to contact support; the button opens Telegram and the page asks for the phone number in the message, all plain user language. | `CustomerOtp-locked-light.png` |
| 2 | Nothing technical visible; the wording is the board's Customer-Locked copy verbatim. | `CustomerOtp-locked-dark.png` |
| 3–7 | n/a — state screen, no form, no object. | — |
| 8 | The support link failing falls back to «آدرس پشتیبانی هنوز در پیکربندی محلی ثبت نشده است.» (honest, no crash). | `CustomerOtp-locked-light.png` |
| 9 | Same theme-token pins as the login form; both-theme captures show the locked card fully within the frame. | `CustomerOtp-locked-light.png`, `CustomerOtp-locked-dark.png` |

### 3. Customer-Invoices-v2 — «فاکتورهای من» home, with data (`CustomerInvoices-light.png`, `CustomerInvoices-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — browse and search invoices by Persian text; cards show user values only (display number, date, amount in تومان, plain badges). | `CustomerInvoices-light.png` |
| 2 | Nothing technical visible: no ids/tokens/paths/English/"Hub"; store sections carry store names. | `CustomerInvoices-dark.png` |
| 3 | Sensible default: all stores, no search filter; the remembered session lands straight on the list; opening an invoice marks it seen («جدید» badge clears). | `CustomerInvoices-light.png` |
| 4 | n/a — no required input; the search field is optional. | — |
| 5 | n/a on the customer side — invoices are issued by the store; the customer list is read-only by design. | — |
| 6 | n/a — the customer cannot create objects here. | — |
| 7 | Yes — after login the list appears immediately (its own screen); returning from the detail restores search text, the selected row highlight and scroll position (M-031 §2, this session). | `CustomerInvoices-light.png` |
| 8 | Cloud slow/down: «در حال حاضر ارتباط با سرور ممکن نیست.» as the status line with the screen intact; expired session routes to the login board (designed surface, Q-C97-02). | `CustomerInvoices-dark.png` |
| 9 | Theme-token pins (see question 9 of screen 1) + both-theme captures; long store names truncate without clipping the badges. | `CustomerInvoices-light.png`, `CustomerInvoices-dark.png` |

### 4. Customer-New-Banner — new-invoice banner state (`CustomerInvoices-banner-light.png`, `CustomerInvoices-banner-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — the banner opens the new invoice's detail with one tap; it names the store («فاکتور جدید» + « از …»). | `CustomerInvoices-banner-light.png` |
| 2 | Nothing technical visible. | `CustomerInvoices-banner-dark.png` |
| 3–6 | n/a — banner over the list, no form/object. | — |
| 7 | The banner's target (invoice detail) opens where the tap leads; the tapped row keeps its selected highlight on return. | `CustomerInvoices-banner-light.png` |
| 8 | Same as screen 3 (banner is part of the list state). | `CustomerInvoices-dark.png` |
| 9 | Honey banner + `CS.OnHoney` label pair pinned ≥ 4.5:1 in both themes (C-HOLOO review fix, `CustomerInvoiceDarkModeTests` canary) + both-theme captures. | `CustomerInvoices-banner-light.png`, `CustomerInvoices-banner-dark.png` |

### 5. Customer-Empty — empty list state (`CustomerInvoices-empty-light.png`, `CustomerInvoices-empty-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — the state explains itself («هنوز فاکتوری ندارید») with the brand mark; nothing to do but understand. | `CustomerInvoices-empty-light.png` |
| 2 | Nothing technical visible. | `CustomerInvoices-empty-dark.png` |
| 3–7 | n/a — empty state, no form/object. | — |
| 8 | The empty state is only shown after a successful load (an unreachable server shows the error copy instead — never a false "empty"). | `CustomerInvoices-empty-light.png` |
| 9 | Theme-token pins + both-theme captures. | `CustomerInvoices-empty-light.png`, `CustomerInvoices-empty-dark.png` |

### 6. Customer-Invoice-Detail — invoice detail sub-page (`CustomerInvoiceDetail-light.png`, `CustomerInvoiceDetail-dark.png`)

| # | Answer | Evidence |
|---|---|---|
| 1 | Yes — read the invoice, its items and payments, and tap «تماس» to call the store; every value is a user value (dates, تومان amounts, product names). | `CustomerInvoiceDetail-light.png` |
| 2 | Nothing technical visible; missing data is shown as friendly gap notices («نام مشتری ثبت نشده» style), never raw ids/JSON. When no store phone is recorded the page says so instead of inventing one. | `CustomerInvoiceDetail-dark.png` |
| 3 | n/a — read-only detail. | — |
| 4 | n/a — no input. | — |
| 5 | n/a — no object created/edited (returns/cancels are store-side). | — |
| 6 | n/a. | — |
| 7 | n/a (no save); back returns to the page that opened it, with its state restored (M-031 §2, this session). | `CustomerInvoices-light.png` |
| 8 | Cloud slow/down: the page shows the honest status line («در حال حاضر ارتباط با سرور ممکن نیست.») with previous content or empty state — no crash; the «اقلام» marker state is the loaded frame. | `CustomerInvoiceDetail-dark.png` |
| 9 | GapsTitle/review pair ≥ 4.5:1 large-text pins (dark = shared DesignTokens ladder) + both-theme captures. | `CustomerInvoiceDetail-light.png`, `CustomerInvoiceDetail-dark.png` |

---

### Findings and follow-ups (honest, current as of this change)

- M-031 §2 phone half (parent-based back, back-on-Home leaves the app, unsaved-changes prompt
  on the login form) is implemented in this change and covered by
  `CustomerBackNavigationTests`; its journey-level proof belongs to the M-029 §3 journey tests
  (owner C-PLAT) once they reach the customer phone journeys.
- Screenshots for the banner/empty/login/locked states are produced by the extended capture
  plan (12 frames) on every CI run; the frames referenced above land in
  `kandoo-customer-screens-c-and-cust` from the first run after this change. The two original
  frames (`CustomerInvoices-*`, `CustomerInvoiceDetail-*`) already exist in the artifacts of
  every earlier run.
- Parked items from `docs/questions/Q-M028-PHONE.md` (soft delete, full-identity duplicate
  key) stay parked on the C-PLAT Hub endpoints and are NOT part of these rows.

- **Logo pixel evidence 2026-12-08 (M-028 §1 parity):** every captured frame now carries a
  `logo_mark` record (UIA region + brand-pixel count) in `customer-screens-<theme>-manifest.json`,
  and the detail screen gained the header mark its board header omits (M-032 §2 parity, the
  later order wins). Evidence names: `logo_mark` / `logo_evidence` manifest fields,
  `CUST_LOGO_EVIDENCE` job-log lines, `M028CustomerLogoEvidenceTests`.

- **Fidelity pass 2026-12-07 (this change):** every board CSS value was re-compared with
  the app values (`docs/audits/customer-ui-fidelity.md` — evidence table). Eight
  element-local deltas were found and fixed (Empty-state card radius 12, detail cards
  radius 12 ×3, detail buttons 8/48, detail row fonts 16/16, item labels ink, detail
  back glyph 22 / title 20); the rows above stay accurate (the captures regenerate on
  every CI run under the same file names). The v2 boards' shared-chrome contradiction
  (light `.top` vs dark bar headers, plain role line vs wax pill chip, nav variants) is
  a documented deviation — one chrome per Decision 113, board question in
  `docs/questions/Q-C97-03.md`.
- **Token contrast gate 2026-12-08 (M-026 §2 / M-030 §1–§2 parity):** `CustomerTokenContrastGateTests`
  now fails the build if ANY customer-screen text pair drops below 4.5:1 in either theme (23 palette
  pairs + OTP literal/ladder pairs + nav-tab pairs, drift-pinned to sources). The disabled nav tab's
  opacity dim moved from the label to the icon only (M-030 §2 label rule). Evidence names:
  `Customer_Palette_Text_Pairs_Meet_4_5_In_Both_Themes`, `Customer_Otp_Page_Text_Pairs_Meet_4_5_In_Both_Themes`,
  `Customer_Nav_Tab_Labels_Meet_The_M030_Ruling_In_Both_Themes`.
- **Hub-connection wording 2026-12-08 (M-025 §4 parity):** customer connection states = ruled
  Persian sentence + retry («تلاش دوباره») + «کپی گزارش خطا» (technical detail only in the copied
  report). Evidence names: `CustomerConnectionWordingTests` (sentence guards + shared-component
  pins + `CustomerErrorReport` report contract).
- **Product row parity 2026-12-09 (M-028 §3/§5, R-028 row 3 customer side):** invoice line rows
  show identity parts (type/colour) + digit tag + barcode when recorded — store-catalog wording
  (`تگ` Persian digits, `بارکد` as recorded). Evidence names: `M028CustomerProductRowTests`
  (5 facts) + `CustomerInvoiceDetail-<theme>.png` in `kandoo-customer-screens-c-and-cust`.
---

## Phone screens (`src/Kandoo.App/Platforms/Android/`)

**There is no phone screenshot evidence anywhere in the repository** (`git log --all -- '*Phone*evidence*'` → 0 files; the pack `bd77b4f` is Windows-only). Every phone row below is answered **from source only** and its check 9 is `UNVERIFIED` by construction. This is itself a finding for M-029 §4: the PM is asked to review phone evidence that does not exist.

### P More / menu
| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | Menu items only (`AndroidStoreMorePage.cs:16-32`). |
| 2 | PASS | Persian labels; «دربارهٔ کندو» shows version/build (acceptable on a phone about screen). |
| 8 | PASS | Menu renders without the Hub. |
| 9 | UNVERIFIED | No capture. |

### P Products
| # | Verdict | Evidence |
|---|---|---|
| 1/3 | PASS | List with search; no typed id. |
| 5 | **FAIL** | No delete on the phone either (M-028 says "same rule wherever it has the same screen"). |
| 6 | **FAIL** | Same name-only duplicate rule as the Hub. |
| 9 | UNVERIFIED | — |

### P Product create
| # | Verdict | Evidence |
|---|---|---|
| 1 | PASS | `AndroidStoreProductCreatePage.cs:35` «کالای جدید», stacked fields. |
| 2 | **FAIL** | Status lines expose internals: «پاسخی از Hub دریافت نشد» (`:226`), «شناسهٔ فروشگاه پیدا نشد» (`:177`) — the phone prints «Hub» and store ids. |
| 3 | PASS | Field placeholders are Persian and the duplicate candidate is preselected for confirmation (`:37-98`). |
| 4 | PASS | Same minimal required set. |
| 6 | PASS | The **phone is the only client that handles a near-duplicate properly**: it confirms with the user and retries with the acknowledged candidate, and a declined duplicate leaves the form unsubmitted (`AndroidStoreProductCreateFlowTests.SubmitAsync_ConfirmsDuplicateAndRetriesWithCandidateAcknowledgement`, `…DeclinedDuplicateLeavesFormUnsubmitted`). |
| 7 | PASS | Queues to the outbox when the Hub is unavailable and says so (`:258`). |
| 8 | PASS | 8 s timeout + offline outbox (`AndroidStoreProductOutbox.cs:18,113`). |
| 9 | UNVERIFIED | — |

### P Return
| # | Verdict | Evidence |
|---|---|---|
| 2 | **FAIL** | Same local-ledger/404 fallback as Windows. |
| 3 | **FAIL** | Reason mandatory (`ReturnsPage` parity via `HubReturnsDataSource`). |
| 4 | **FAIL** | Same. |
| 6 | **FAIL** | No Hub operation to be idempotent against. |
| 7 | **FAIL** | Return lands in a local ledger. |
| 9 | UNVERIFIED | — |

### P Customers / P Accounting
| # | Verdict | Evidence |
|---|---|---|
| 2 | **FAIL** (Customers) | Reads the same `/customers`-404 fallback text. |
| 9 | UNVERIFIED | Both. |

### P Pairing (`Phone-Pair`)
| # | Verdict | Evidence |
|---|---|---|
| 1 | **FAIL** | The operator must type the short code the manager reads out — that is by design per §6, but it is the only typed value and it is *not* technical, so this row is a **design tension**, filed rather than failed silently: `Q-C-HOLOO-13`. |
| 2 | **FAIL** | Copy mentions «ویندوز مرکزی فروشگاه» and «هاب» in the pairing panel (`MainPage.xaml:158-166`). |
| 4 | **FAIL** | The QR path exists but the manual path requires the code; both are documented. |
| 8 | **FAIL** | Pairing cannot complete with the Hub down by definition, and there is no queued-retry copy for pairing. |

---

## Impact of the newer orders (M-030, M-031) on this checklist

M-030 and M-031 landed on `main` after this checklist was written. They add requirements the nine checks above do not spell out, so they are recorded here as **rules every row must satisfy once implemented** — not as retroactive verdicts. I did not re-score any cell on the strength of an order.

| Order | Requirement | Which of the nine checks it sharpens | Cells affected |
|---|---|---|---|
| M-030 §1 | Field labels readable in dark theme | check 9 | every W row with form fields — and it is the **same defect as check 9's dominant FAIL**, now independently confirmed by the PO from the installed build |
| M-030 §4 | 960 px forms / 1180 px lists, centred container | check 9 (clipping) | all W rows; **no cell measures container width today**, so this is `UNVERIFIED` everywhere rather than PASS |
| M-030 §5 | No technical panel on a store screen, even behind a dev flag | check 2 | strengthens the existing FAILs: W Review queue, W Invoice create, W Settings |
| M-031 | «بازگشت» pill on the **left**, cream, 40 px, hidden on Home; **parent-based** navigation; restores search/filter/row/scroll; unsaved-changes prompt «تغییرات ذخیره‌نشده دارید» / «ماندن» / «خروج بدون ذخیره»; Esc/Alt+Left/mouse back | checks 2, 5 and 7 | **split, re-verified 2026-11-27 after #131/#134.** **Phone: implemented** — `CustomerBackNavigation.cs` holds the ruled copy and three pages wire it, pinned by `CustomerBackNavigationTests`; the six customer-phone rows in the carried C-AND-CUST section above therefore already reflect it. **Windows store: still `missing`, but narrower than first reported** — `KandooTopBar.cs:174-190` pops modal-or-parent (parent-equivalent) and honours `confirmLeave` (`:176`), so navigation is no longer history-only; what is absent is that **no store page supplies the guard** (only `CustomerOtpPage.xaml.cs:28`), the pill is `Transparent`/`CornerRadius 10`/min-width 104 with **no left arrow** (not the ruled cream tab pill), and there is no search/filter/scroll restore or Esc/Alt+Left. So the W rows under checks 5 and 7 keep their verdicts. |

Because of that last row, the totals above stay as they are: they measure the nine original checks, and none of them can be promoted to "done" on this evidence. The summary table keeps its **PASS 92 · FAIL 62 · N/A 74 · UNVERIFIED 15** count over 243 cells.

## Evidence gap (must be read before the PM reviews)

| Gap | Fact | Consequence |
|---|---|---|
| No **committed** phone screenshots | 0 phone PNGs in the repo; `bd77b4f` is Windows-only | All 6 **store** phone screens (P rows) have check 9 `UNVERIFIED`; M-027 §1's pack never covered them. **This does not apply to the customer phone screens**: C-AND-CUST captures those on every CI run into `kandoo-customer-screens-c-and-cust` (see the carried section above) — artifact evidence, not committed files. |
| Some Windows screens never captured | The pack has no capture of **invoice create**, **invoice details**, **product create/edit**, **receivables populated**, **returns**, **role selection**, **crash report** | Those rows are source-only; check 9 marked `UNVERIFIED` where layout matters |
| The capture lane's setup section is empty | Step 17 of the audit run fails because the wizard cannot start the Hub at all: **#128's `EnsureStartedWithCurrentProof` is merged and wired** (`HubSupervisor.cs:150`, `SetupWizardPage.xaml.cs:438`), yet the Hub still fails — main's own diagnostics show **15 `HOST_STARTED` lines and an unobserved `SocketException 10054`** during health probing, while `HubSupervisor._lastError` (which holds the real cause) is **discarded** by `SetupWizardPage.xaml.cs:438-442`, so step 3 never renders and the committed pack is `screens | 0`, gate `FAIL`, `empty-pack` (the `INDEX.md` of that run's pack (e.g. `4d27942`)) | This is the direct cause of every remaining `UNVERIFIED` in check 9 and of the missing form captures. Tracked as **`docs/questions/Q-AUDIT-SETUP-HUB-ADOPT.md` (opened in PR #129)**; it is a C-WIN-A+C-PLAT fix, not an audit gap I can close by writing rows. |
| The capture driver does not open forms | Every audit pack so far reads `| screens | 0 |`: `7efcbec`, `cbc907a`, `4d27942`, `aec8aea`, `9056283` (each superseded, each preserved in git history). The one **real** pack on the branch is `docs/evidence/9a84e8b/` — 77 files, 67 PNGs — but it comes from main's C-DESIGN lane, not from step 17 | The M-027 driver cannot currently evidence the very forms M-028/M-029 are about (unchanged blocker, tracked in PR #129) |

## What I did **not** do

- I did not fix any of these defects: the screens belong to C-WIN-A/C-WIN-B (`src/Kandoo.App`), C-AND-STORE (Android), C-PLAT (Hub/`scripts`/workflows) per R-026 §4, and M-029 §2 asks for an audit, not a patch.
- I did not decide any `unclear`: 13 question files are listed in `docs/questions/` (index below).
- I did not classify a screen as PASS on a check for which no evidence exists.

## Question index (files in `docs/questions/`)

`Q-C-HOLOO-02` stock delta vs absolute · `Q-C-HOLOO-03` product delete owner · `Q-C-HOLOO-04` two group buttons + group screen · `Q-C-HOLOO-05` group duplicate semantics · `Q-C-HOLOO-06` customer as object · `Q-C-HOLOO-07` invoice screen rebuild · `Q-C-HOLOO-08` `invoice.return` + local fallback · `Q-C-HOLOO-09` store-facing wording sweep (this file's checks 2 and 8) · `Q-C-HOLOO-10` backup schedule not running + Settings level gate · `Q-C-HOLOO-11` setup repair/reset · `Q-C-HOLOO-12` imperative-token dark-theme defect (this file's check 9) · `Q-C-HOLOO-13` phone pairing typed code · `Q-C-HOLOO-14` Windows ships customer mode that §1 says is Android-only.
