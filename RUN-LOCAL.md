# RUN-LOCAL — اجرای محلی کاندو برای دمو (DoD-A)

این راهنما **کپی-پیست** است و پنج گام DoD-A را پوشش می‌دهد:

۱. نصب از روی نصب‌ساز ساختهٔ CI
۲. راه‌اندازی اولیه (First-Run Setup) و خودآزمایی `first-run-selfcheck`
۳. ساخت محصول
۴. صدور فاکتور و دیدن خط پیامک در outbox
۵. باز شدن صفحهٔ فاکتور مشتری روی گوشی، از روی همان لینک، روی شبکهٔ محلی (LAN)

دو گام آخر **فقط توسط مالک** اجرا می‌شود (ایمپورت فقط-خواندنی هلو از روی `HolooCopy`، و پوشهٔ کپچر → آیتم بازبینی). بقیه خودکار است.

> وضعیت فعلی را گام‌به‌گام ببینید. هر جا نوشته شده «GAP»، یعنی آن قسمت در محصول هنوز ساخته نشده و این سند فقط آن را پنهان نمی‌کند.

---

## پیش‌نیازها

- ویندوز ۱۰ نسخهٔ ۱۸۰۹ (build 17763) یا بالاتر، ۶۴ بیتی
- هیچ نیازی به نصب .NET روی سیستم نیست؛ نصب‌ساز self-contained است
- برای گام ۵: یک گوشی اندروید و هر دو دستگاه روی **همان** وای‌فای

---

## گام ۱ — نصب

۱. ساده‌ترین راه — لینک دائمی نسخهٔ آخر `main` (با هر ادغام روی main به‌روز می‌شود و منقضی نمی‌شود):
   `https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/Kandoo-Setup-x64.exe`
   کافی است روی لینک کلیک کنی و فایل `Kandoo-Setup-x64.exe` را بگیری.
۲. راه جایگزین برای build یک شاخهٔ مشخص: صفحهٔ آخرین اجرای CI در گیت‌هاب:
   `Actions` → `CI` → اجرای سبز همان شاخه → بخش `Artifacts` → `kandoo-hub-c87-setup-exe` → باز کردن zip
   (این artifactها تقریباً یک هفته می‌مانند؛ لینک بالا همیشگی است.)
۳. روی `Kandoo-Setup-x64.exe` دوبار کلیک کن و «Next» را بزن (بدون تغییر مسیر)
۴. در پایان تیک «Launch Kandoo» را بزن

خروجی روی صفحه: پنجرهٔ کاندو باز می‌شود.

**اگر نصب نشد:** در همان اجرای CI، artifact به نام `kandoo-install-smoke` را بگیر و فایل `smoke-outcome.txt` را ببین. خطی که `FAIL` دارد، دلیل واقعی است.

---

## گام ۲ — راه‌اندازی اولیه و خودآزمایی

۱. در گام ۱ («اطلاعات فروشگاه»)، **نام فروشگاه**، **نام مدیر** و **شماره موبایل مدیر** را بنویسید
۲. دکمهٔ «**ارسال کد تأیید نمایشی**» را بزنید؛ یک کد تأیید نمایشی ۶ رقمی در فایل `%LOCALAPPDATA%\outbox\demo-sms.log` نوشته می‌شود و در پس‌زمینه `Kandoo.Hub.exe` راه‌اندازی و نشست مالک ساخته می‌شود
۳. کد نمایشی را از `%LOCALAPPDATA%\outbox\demo-sms.log` برداشته، در گام ۲ («تأیید شماره مدیر») وارد کنید (ارقام فارسی و انگلیسی پذیرفته می‌شود) و دکمهٔ «**تأیید کد**» را بزنید
۴. در گام ۳ («پشتیبان‌گیری»)، مسیر پوشهٔ پشتیبان (پیش‌فرض `%LOCALAPPDATA%\Kandoo\backups`) و برنامهٔ پشتیبان‌گیری (`روزانه` یا `هفتگی`) را بررسی کنید و دکمهٔ «**ذخیره و ورود به برنامه**» را بزنید (این ترجیحات در `%LOCALAPPDATA%\kandoo.setup.v1.json` ذخیره می‌شوند و صفحهٔ «تنظیمات» نیز خودکار از آن‌ها پر می‌شود)

بدون ترمینال، بدون PowerShell، بدون ویرایش فایل JSON. (پیامک واقعی خاموش است و کد نمایشی صرفاً در صندوق خروجی محلی ثبت می‌شود.)

### خودآزمایی خودکار (`first-run-selfcheck`)

این بررسی در CI و روی نصب انجام می‌شود و نیاز به کار دستی ندارد. همان بررسی را می‌توانید دستی هم اجرا کنید:

```powershell
& "C:\Program Files\Kandoo\app\Kandoo.App.exe" --self-check "$env:TEMP\selfcheck.txt"
Get-Content "$env:TEMP\selfcheck.txt" -TotalCount 1
```

خروجی درست: کد خروج `0` و خط اولی که با `KANDOO_SETUP_OK` شروع می‌شود، مثلاً:

```text
KANDOO_SETUP_OK port=51234
```

اگر خط اول `KANDOO_SETUP_FAIL` بود، عین همان خط را برای ما بفرستید؛ همان، تمام اطلاعات لازم است.

---

## گام ۳ — ساخت کالا

۱. از نوار کناری راست، «کالاها» را باز کن
۲. دکمهٔ سبز «کالای جدید» را بزن
۳. در صفحهٔ «ثبت کالای جدید» فقط سه فیلد اجباری است: **نام کالا**، **قیمت**، **تعداد در انبار** (فیلد «تگ رقمی» اختیاری است؛ اگر خالی بماند کندو خودکار شماره می‌دهد)
   - نام کالا: `محصول نمونه`
   - قیمت: `12500`
   - تعداد در انبار: `10`
۴. دکمهٔ سبز «ثبت کالا» (یا «ذخیره و ثبت بعدی» برای ثبت پیاپی) را بزن

کالا باید در فهرست «کالاها» با نشان «آماده فروش» دیده شود و یک **تگ رقمی** خودکار گرفته باشد. (در حالت «ویرایش کالا»، دکمهٔ ذخیره «ذخیره» و دکمهٔ شمارش/تعدیل موجودی «ثبت تغییر» است.)

---

## گام ۴ — صدور فاکتور و outbox پیامک

۱. «فاکتور جدید» را بزن
۲. محصول نمونه را اضافه کن، تعداد `۲`
۳. شمارهٔ مشتری را وارد کن (هر شماره‌ای؛ در دمو پیامک واقعی ارسال نمی‌شود)
۴. «صدور» را بزن

نتیجهٔ درست: یک **شمارهٔ نمایش** برای فاکتور اختصاص می‌یابد و فاکتور دیگر قابل ویرایش نیست.

### دیدن خط پیامک در outbox

```powershell
Get-Content "$env:LOCALAPPDATA\outbox\demo-sms.log" -Tail 5
```

هر خط از `Hub` هنگام صدور فاکتور (در صورت داشتن شمارهٔ مشتری) با `Tab` جدا می‌شود: زمان، شمارهٔ گیرنده، متن فارسی (`فاکتور دیجیتال کندو صادر شد. شمارهٔ فاکتور: <display_number>`)، و `display_number=<n>` (و در صورت تنظیم نام فروشگاه `store=<name>`).

> **وضعیت فعلی (`C98_POINT=7` = `PASS`):** سرویس `Kandoo.Hub` کلاس `DemoSmsProvider` را روی پوشهٔ پیش‌فرض `%LOCALAPPDATA%\outbox` (یا مسیر `Hub:Demo:OutboxDirectory`) می‌سازد و پس از صدور قطعی فاکتور در `HubOperationService` یک خط به `demo-sms.log` اضافه می‌کند. توجه کنید متن خط پیامکِ دمو هنوز لینک HTTP صفحهٔ فاکتور مشتری را ندارد (برای آن بخش، گام ۵ را ببینید).

---

## گام ۵ — صفحهٔ فاکتور مشتری روی گوشی (LAN)

هدف: لینک فاکتور روی گوشی باز شود، در حالی که اینترنت قطع است.

۱. IP کامپیوتر را پیدا کن:

```powershell
Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' } | Select-Object IPAddress, InterfaceAlias
```

مثلاً `192.168.1.20`.

۲. مطمئن شو هاب روی شبکهٔ محلی گوش می‌دهد. اگر هاب را دستی اجرا می‌کنید، آدرس را به `0.0.0.0` ببند، نه `localhost`:

```powershell
$env:ASPNETCORE_URLS = "http://0.0.0.0:5000"
```

۳. فایروال ویندوز باید پورت را برای شبکهٔ خصوصی باز کند (یک‌بار):

```powershell
New-NetFirewallRule -DisplayName "Kandoo Hub 5000" -Direction Inbound -LocalPort 5000 -Protocol TCP -Action Allow -Profile Private
```

۴. در مرورگر گوشی، این آدرس را باز کن (IP خودت را بگذار):

```text
http://192.168.1.20:5000/health
```

باید `{"status":"ok"}` ببینید. اگر این را دیدید، گوشی به هاب دسترسی دارد.

> **GAP شناخته‌شده (`C98_POINT=8 customer-link`):** صفحهٔ عمومی فاکتور مشتری (`/i/{token}`) در سرویس **Cloud** (`kandoo-cloud-php`) پیاده‌سازی شده است، نه در Hub؛ و خط پیامکی که Hub در `demo-sms.log` می‌نویسد هنوز لینک `http://<LAN-IP>:<cloud-port>/i/<token>` را داخل بدنهٔ پیامک قرار نداده است. `scripts/demo-check.ps1` بند ۷ (`sms-outbox`) را `PASS` و بند ۸ (`customer-link`) را به‌دلیل نبود لینک در متن پیامک `GAP` گزارش می‌کند (بند ۹ `cloud-local` با `-CloudBaseUrl` تست می‌شود). تا وقتی لینک واقعی Cloud در متن پیامک قرار نگرفته و Cloud محلی بالا نیامده، مسیر خودکار «outbox → لینک → صفحهٔ مشتری» در دمو ناقص است.

---

## دو بررسی که فقط مالک می‌تواند اجرا کند

### الف) ایمپورت فقط-خواندنی هلو

روی کپی خودتان (`HolooCopy`) و فقط با رضایت صریح مدیر اجرا می‌شود. هاب و `Kandoo.HolooConnector` / `Kandoo.HolooDiscovery` هیچ نوشتنی در پایگاه هلو انجام نمی‌دهند (`ApplicationIntent=ReadOnly` و `HolooQueryGuard`) و از ریشهٔ مخزن اجرا می‌شوند:

```powershell
# کشف و بازبینی بکاپ بدون شبکه و فقط-خواندنی (نیازمند رضایت صریح مدیر):
dotnet run --project src/Kandoo.HolooDiscovery/Kandoo.HolooDiscovery.csproj --configuration Release -- discover --live --manager-consent-granted
# یا بررسی یک فایل بکاپ مشخص:
dotnet run --project src/Kandoo.HolooDiscovery/Kandoo.HolooDiscovery.csproj --configuration Release -- inspect --file "C:\path\to\HolooCopy.bak" --live --manager-consent-granted
```

### ب) پوشهٔ کپچر → آیتم بازبینی

نیاز به نمونه‌های پوشهٔ کپچر و مخزن استخراج پایتون (`Kandoo-Digital-Invoice`) دارد. پس از دریافت پوشهٔ کپچر، پل استخراج و تبدیل به `canonical_invoice_v0` را می‌توان با دو دستور زیر آزمایش کرد (`Invoke-C21ExtractionBridge.ps1` با `--no-build` اجرا می‌شود و هر دو پارامتر `-PythonRepository` و `-ArtifactPath` اجباری هستند):

```powershell
dotnet build tools/Kandoo.ExtractionBridgeProbe/Kandoo.ExtractionBridgeProbe.csproj --configuration Release
.\scripts\Invoke-C21ExtractionBridge.ps1 -PythonRepository <مسیر ریپوی پایتون> -ArtifactPath artifacts\c21-extraction-bridge.json
```

---

## اجرای خودکار همهٔ بندهای قابل خودکارسازی

```powershell
.\scripts\demo-check.ps1 -HubDirectory artifacts\Kandoo.Hub-win-x64
```

خروجی: یک خط `C98_POINT=<n> <status> <name> :: <detail>` برای هر بند، و در پایان `C98_RESULT`. فایل JSON هم در `artifacts/c98-demo-check.json` ذخیره می‌شود.

وضعیت‌ها:

| وضعیت | معنا |
|---|---|
| `PASS` | کار می‌کند و همین حالا تست شد |
| `FAIL` | تست شد و خراب است |
| `GAP` | در محصول وجود ندارد؛ این یک حفره است، نه موفقیت |
| `SKIP` | به دلیل خطای بند قبلی اجرا نشد |
| `PO-RUN` | فقط مالک می‌تواند اجرا کند |

---

## متغیرهای محیطی مهم

در اجرای نصب‌شده از طریق `Start-KandooHub.ps1` (تصمیم ۶۴، `KandooDataPaths`)، پوشهٔ داده به صورت پیش‌فرض `%LOCALAPPDATA%\Kandoo` (یا مسیر انتخابی نصب در `HKLM\SOFTWARE\Kandoo\DataDirectory`) است و پایگاه داده در `hub.db`، پشتیبان‌ها در `backups\`، کپچرها در `captures\` و لاگ‌ها در `logs\` قرار می‌گیرند. در اجرای دستی مستقیم `Kandoo.Hub.exe`:

```text
ConnectionStrings__HubSqlite   = Data Source=kandoo-hub.db;Pooling=False
Hub__OwnerBootstrapProof       = <رشتهٔ تصادفی؛ بدون آن نشست مالک ساخته نمی‌شود>
Hub__Demo__OutboxDirectory     = <پیش‌فرض %LOCALAPPDATA%\outbox؛ رشتهٔ خالی پیامک دمو را خاموش می‌کند>
Hub__Backup__DirectoryPath     = <در نصب‌ساز: %LOCALAPPDATA%\Kandoo\backups>
Hub__Capture__CaptureDirectory = <در نصب‌ساز: %LOCALAPPDATA%\Kandoo\captures>
```

(مقادیر `Hub__Demo__Mode` و `Hub__Demo__BaseUrl` دیگر در کد خوانده نمی‌شوند و از این جدول حذف شدند.)

`Hub__OwnerBootstrapProof` را خالی نگذارید: بدون آن، نقطهٔ `owner-sessions` کد ۵۰۳ برمی‌گرداند.

> **اصلاح شد:** یادداشت قدیمی در `scripts/demo-check.ps1` (بند ۷) می‌گفت `DemoSmsProvider` در هاب ساخته نمی‌شود. این درست نبود: `SqliteHubStore.SendDemoSms` آن را در هر فراخوانی می‌سازد و `HubOperationService` پس از صدور قطعی فاکتور آن را صدا می‌زند، بنابراین `demo-sms.log` را خودِ محصول می‌سازد. آن یادداشت اصلاح شد و دیگر به لِین دیگری ارجاع داده نمی‌شود.

## حالت مشتری و ابر کندوی محلی (نمایشی)

برای اینکه اپ مشتری به ابر کندوی محلی (PHP، گام ۳) وصل شود: در صفحه‌ی «فاکتورهای من» روی
برچسب «نقش: مشتری» **دوبار ضربه** بزنید و در پنجره‌ی `LAN URL (دمو)` نشانی پایه را وارد کنید
(مثلاً `http://192.168.1.5:8080` — همان نشانی گام ۲). مقدار در فایل `kandoo.customer-config.json`
با کلید `api_base_url` ذخیره می‌شود (همان فایلِ تنظیم — تصمیم ۴۷). **یک ضربه** روی همان برچسب =
تعویض حساب مشتری (خروج از نشست؛ شناسه‌ی دستگاه می‌ماند). این دو اقدام موقتی‌اند تا تکلیف
Q-C97-02 روشن شود.

## محدودیت‌های شناخته‌شده

- پیامک واقعی و هلو زنده در دمو خاموش است.
- حالت نمایشی فقط روی شبکهٔ محلی مجاز است (۱۰/۸، ۱۷۲.۱۶/۱۲، ۱۹۲.۱۶۸/۱۶ یا localhost).
- صفحهٔ فاکتور مشتریِ v2 وظیفهٔ لِین PHP است (P-36)؛ تا آن زمان این گام باز است.
