# امضای کد و هشدار SmartScreen ویندوز (PO 2026-12-03، مأموریت ۲)

## علت ریشه‌ای هشدار

تصویر مرجع (`kando-test01/تصاویر/0.png`) پیام زیر را نشان می‌دهد:

> **Windows protected your PC** — Microsoft Defender SmartScreen prevented an unrecognized app
> from starting. App: `Kandoo-Setup-x64 (2).exe` — Publisher: **Unknown publisher**

این هشدارِ **Microsoft Defender SmartScreen** است و علت آن یک مورد است: فایل نصب
**امضای دیجیتال Authenticode ندارد**. بدون امضا، ویندوز ناشر را «Unknown publisher» نمایش
می‌دهد و چون فایل تازه و کم‌دانلود است، «اعتبار» (reputation) کافی در SmartScreen ندارد.
این یک هشدار اعتبار/ناشر است، **نه** تشخیص بدافزار واقعی توسط Defender.

مدرک قابل بررسی: job «Stage-2 evidence captures» در CI روی هر ساخت، خروجی
`Get-AuthenticodeSignature` برای `Kandoo-Setup-x64.exe` و `Kandoo.App.exe` را در
`signature-status.txt` در پوشهٔ شواهد (`docs/evidence/<sha>/`) ثبت می‌کند. وضعیت فعلی:
`NotSigned`.

سیم‌کشی واقعی CI: افزودن گام امضا به ci.yml مسدود شد (توکن این محیط اجازهٔ تغییر فایل‌های
workflow ندارد)، بنابراین سنجهٔ امضا به نقطهٔ اتصال مشترک همهٔ انتشارهای نصب‌کننده منتقل شد: اسکریپت `scripts/Publish-MainArtifact.ps1` (فایل `scripts/Invoke-InstallerSigning.ps1`
را برای دارایی `Kandoo-Setup-x64.exe` صدا می‌زند). اگر Secretهای `WINDOWS_CODESIGN_PFX_BASE64`
و `WINDOWS_CODESIGN_PFX_PASSWORD` تنظیم شده باشند، همان `setup.exe` پیش از آپلود با `signtool`
(SHA-256 + timestamp RFC-3161) امضا و با `signtool verify /pa /all` راستی‌آزمایی می‌شود؛ در غیر
این صورت گام، وضعیت صادقانهٔ UNSIGNED را در Job Summary ثبت و `KANDOO_SETUP_SIGNED=no` را مهر
می‌زند. چون signtool بایت‌های exe را بازنویسی می‌کند، هنگام انتشار `Kandoo-Setup-x64.manifest.txt`
همین اسکریپت `sha256=` را از فایل امضاشده بازمحاسبه و فیلد `signed=` را به مانیفست اضافه می‌کند
تا هشِ تأییدشدهٔ PO همیشه با exe منتشرشده یکی باشد. راهنمای گام‌به‌گام تهیهٔ گواهی:
`packaging/HubPilot/SIGNING.md`.

## راهکار استاندارد

تنها راه‌حل واقعی و پایدار، **امضای Authenticode** فایل‌های اجرایی و نصب‌کننده با گواهی
معتبر است. غیرفعال‌کردن SmartScreen/Defender یا دور زدن هشدار مجاز نیست و انجام نشده است.

| گزینه | هزینهٔ تقریبی | اعتبار SmartScreen | پیش‌نیاز |
|---|---|---|---|
| **Azure Trusted Signing** (پیشنهادی) | حدود ۹٫۹۹ دلار/ماه | بله (زنجیرهٔ اعتماد مایکروسافت) | حساب Azure + احراز هویت سازمان |
| گواهی **EV Code Signing** | حدود ۳۰۰–۵۰۰ دلار/سال | بله، فوری | خرید از CA + توکن سخت‌افزاری/HSM |
| گواهی **OV Code Signing** | حدود ۱۰۰–۳۰۰ دلار/سال | به‌تدریج با افزایش دانلود | خرید از CA |
| SignPath.io | رایگان برای OSS | بله | پروژهٔ متن‌باز ثبت‌شده |

پس از تهیهٔ گواهی/Trusted Signing، امضا در CI با `signtool` انجام می‌شود و باید **هم**
فایل‌های داخلی (`Kandoo.App.exe`، `Kandoo.Hub.exe`) و **هم** خروجی Inno Setup امضا شوند.
در `packaging/HubPilot/KandooHub.Installer.iss` خط آمادهٔ زیر کافی است:

```
SignTool=signtool sign /tr http://timestamp.digicert.com /td sha256 /fd sha256 /a $f
SignedUninstaller=yes
```

(این خطوط عمداً فعلاً فعال نشده‌اند: بدون گواهی، فعال‌سازی آن‌ها build را می‌شکند.)

## وضعیت فعلی

- گواهی پولی/زیرساخت امضا در این محیط در دسترس نیست؛ بنابراین هشدار **هنوز رفع نشده** و تا
  امضای واقعی، نباید «رفع کامل» اعلام شود.
- سنجهٔ C-SIGN در CI سیم‌کشی شده و آماده است؛ تا زمانی که Secret گواهی تنظیم نشود، خروجی
  «امضانشده» می‌ماند و همینطور صادقانه گزارش می‌شود.
- مدرک NotSigned در CI ثبت می‌شود و گزارش نهایی PR به این سند ارجاع می‌دهد.
- هیچ تغییری در Setup برای پنهان‌کردن هشدار یا تغییر ظاهری آن انجام نشده است.
