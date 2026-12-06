# امضای نصب‌کننده و پنجره آبی SmartScreen (C-SIGN — 2026-12-03)

## ریشه مشکل چیست؟
پنجره آبی «Windows protected your PC» با متن `Publisher: Unknown publisher` (تصویر `0.png`
در مخزن `kando-test01/تصاویر`) پیام **Microsoft Defender SmartScreen** است و ربطی به کد برنامه
ندارد: فایل `Kandoo-Setup-x64.exe` که CI می‌سازد **امضای دیجیتال ندارد** (در `BUILD-INSTALLER.md`
و متن انتشار `main-latest` هم صراحتاً «unsigned» ثبت شده است). این را با تغییر کد WinUI
نمی‌شود رفع کرد؛ نیازمند **گواهی Code-Signing** است یا منتشر‌شدن از کانال امضاشده (Microsoft Store).

## راه فوری — همین امروز (رایگان، روی هر سیستم)
- در خود پنجره SmartScreen: **Run anyway** (در نسخه‌های دیگر ویندوز: More info → Run anyway).
- یا قبل از اجرا: راست‌کلیک روی فایل → Properties → تیک **Unblock** → OK.
  (Unblock فقط Mark-of-the-Web را حذف می‌کند. برای فایلی که خودتان از ریلیز رسمی همین پروژه
  دانلود کرده‌اید و هش آن با `Kandoo-Setup-x64.manifest.txt` مطابقت دارد، این کار امن است.)

## راه قطعی — حذف پنجره آبی برای همه کاربران (نیازمند خرید گواهی)
1. خرید گواهی Code-Signing از یک CA معتبر (مثلاً Sectigo، Certum، SSL.com، DigiCert):
   - **OV**: امضای معتبر بلافاصله فعال است؛ اما هشدار SmartScreen برای فایل‌های تازه‌دانلود
     تا ساخته‌شدن «اعتبار» (reputation) ممکن است چند هفته باقی بماند.
   - **EV**: معمولاً بلافاصله SmartScreen را رد می‌کند؛ گران‌تر است و احراز هویت طولانی‌تری دارد.
     (رفتار SmartScreen را مایکروسافت به‌صورت عددی تضمین نمی‌کند؛ این توصیف رفتاری رایج است.)
2. خروجی PFX را به Base64 تبدیل کنید (روی ویندوز، این دستور هدر اضافه نمی‌سازد):
   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes('C:\path\to\codesign.pfx')) |
       Set-Content -Encoding ascii 'C:\path\to\codesign.pfx.b64.txt'
   ```
3. دو Secret در مخزن بسازید (Settings → Secrets and variables → Actions → New repository secret):
   - `WINDOWS_CODESIGN_PFX_BASE64` = محتوای فایل `codesign.pfx.b64.txt`
   - `WINDOWS_CODESIGN_PFX_PASSWORD` = رمز PFX
   - اختیاری: `WINDOWS_CODESIGN_TIMESTAMP_URL` (پیش‌فرض `http://timestamp.digicert.com`)
4. تمام. از این به بعد job «Installer» همان `setup.exe` را با `signtool` امضا می‌کند
   (SHA-256 + timestamp با استاندارد RFC-3161)، با `signtool verify /pa /all` راستی‌آزمایی
   می‌کند و وضعیت واقعی امضا را در Job Summary و متن ریلیز همان اجرا می‌نویسد
   (`KANDOO_SETUP_SIGNED=yes|no`، توسط `scripts/Invoke-InstallerSigning.ps1`).

### بعد از امضا چه چیزی عوض می‌شود؟
- پنجره UAC نصب به‌جای «Unknown publisher»، ناشر واقعی گواهی را نشان می‌دهد.
- اگر نصب‌کننده با Mark-of-the-Web (دانلود مرورگری) اجرا شود: با گواهی EV عملاً بلافاصله
  SmartScreen رد می‌شود؛ با OV تا ساخت اعتبار ممکن است هشدار بماند؛ اگر فایل بدون MotW منتقل
  شده باشد (USB/شبکه داخلی)، پنجره اصلاً ظاهر نمی‌شود.
- گواهی **self-signed آزمایشی** پنجره آبی فایل‌های دانلودی را حذف **نمی‌کند** (اعتبار صفر دارد)؛
  به همین دلیل این مخزن عمداً از آن استفاده نمی‌کند.

## امنیت
- فایل PFX/کلید خصوصی هرگز به مخزن کامیت نمی‌شود؛ فقط به‌صورت Secret نگهداری می‌شود.
- در CI کلید فقط داخل `RUNNER_TEMP` باز می‌شود، لاگ نمی‌شود و در `finally` حذف می‌شود.

## محدوده فعلی (صادقانه)
- همین گام فقط `Kandoo-Setup-x64.exe` را امضا می‌کند. امضای `Kandoo.App.exe` / `Kandoo.Hub.exe`
  داخل بسته، گام بعدی است و پس از فعال‌شدن Secretها اضافه می‌شود.
- اگر گواهی شما روی HSM/Cloud-KSP باشد (مثل DigiCert KeyLocker یا SSL.com eSigner)، فلگ‌های
  signtool متفاوت است (`/csp`، `/kc`، `/k`)؛ این اسکریپت حالت استاندارد PFX را پوشش می‌دهد.

## گزینه بلندمدت جایگزین
انتشار از طریق **Microsoft Store** (بسته MSIX): استور خودش بسته را امضا می‌کند و کاربر هرگز
برای نصب‌های استور SmartScreen «Unknown publisher» نمی‌بیند؛ ثبت حساب توسعه‌دهنده یک‌بار هزینه
دارد و بازبینی استور زمان می‌برد.

---
English quick version: the blue dialog is Microsoft Defender SmartScreen for the *unsigned*
`Kandoo-Setup-x64.exe`; it is not fixable in app code. Short term: "Run anyway" or
Properties → Unblock. Permanent: buy an OV/EV code-signing certificate, then set the
`WINDOWS_CODESIGN_PFX_BASE64` and `WINDOWS_CODESIGN_PFX_PASSWORD` repository secrets — CI
signs and verifies the installer automatically (`scripts/Invoke-InstallerSigning.ps1`).
Alternative: distribute via Microsoft Store. A self-signed test certificate does NOT remove
the dialog for browser downloads.
