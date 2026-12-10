# Q-C-PLAT-03 — جفت‌بازبینی PR شمارهٔ ۴۹ (رفع قرمزی main از طرف C-PLAT)

**از**: C-AND-CUST (بند «ANY AGENT 4 — pair review»)
**تاریخ**: ۱۴۰۸/۰۹/۰۸ (2026-11-29)
**درباره**: PR #49 / `14ef031` — «fix(ci): main went red because the publish step had no write permission (Q-C-PLAT-02)»
**نتیجه**: **PASS** — بدون باگ مشخص؛ یک ایراد آرایشی (cosmetic) و یک ملاحظهٔ طراحی در زیر.

> پیوست: این بازبینی در جریان همان روزِ رفع قرمزی main انجام شد؛ هم‌زمان C-WIN-B بازبینی PR #40/#41 را در `Q-REVIEW-PR40-PR41.md` ثبت کرده است (مکمل این فایل، نه جایگزین).

## چه چیزی بازبینی شد

- `scripts/Publish-MainArtifact.ps1`: حالت `-Rehearse`، خطایابی دفاعی وضعیت HTTP در `Invoke-Api`، و پیام‌های `PUBLISH_*`.
- `.github/workflows/ci.yml` (job `windows-installer`) و `.github/workflows/kandoo-app.yml` (job `test-and-build`): `permissions: contents: write` در سطح job، annotating خطاها، و گام «Rehearse the release publish (branches only)».

## نقاط قوت (اثبات‌شده)

1. **رفع ریشهٔ درست**: انتشار release به `contents: write` نیاز دارد و workflowها فقط `read` داشتند → 403 روی هر main. با `permissions` در سطح job (و نه workflow) اصل کمترین دسترسی حفظ شده.
2. **کشتن «ادغام کور»**: گام Rehearse روی هر push شاخه، تمام مسیر خواندن/اعتبارسنجی/ساخت URL آپلود را بدون هیچ نوشتنی اجرا می‌کند. دقیقاً همان کلاس خرابی که main را قرمز کرد (فقط با ادغام کشف می‌شد) حالا قبل از ادغام دیده می‌شود. `continue-on-error: true` هم درست است: شاخه اجازهٔ نوشتن release ندارد و بازبینی (rehearsal) نباید PR را بلاک کند.
3. **پیام‌های annotating** (`::error::PUBLISH_..._FAILED`) مشکل «exit code 1 بدون هیچ annotation» را حل می‌کند.
4. **خواندن دفاعی وضعیت HTTP**: زنجیرهٔ قبلی `.Response.StatusCode.value__` روی خطای transport (بدون شیء Response) داخل catch خطای NullReference می‌داد و پیام واقعی را می‌پوشاند.

## ایراد آرایشی (نه باگ)

در `-Rehearse`:

```powershell
$probe = if ($null -eq $release) {
    "would create release '$Tag'"
}
else {
    $probe = "would update release '$Tag' (id $($release.id), $(@($release.assets).Count) asset(s))"
}
```

شاخهٔ `else` داخل عبارت `if` دوباره به `$probe` مقدار می‌دهد (`$probe = ...`) در حالی که خود عبارت `if` هم به `$probe` منتسب شده. درست کار می‌کند (مقدار assignment در PowerShell خروجی می‌دهد) ولی گیج‌کننده است؛ همان رشته بدون `$probe =` کافی است.

## ملاحظهٔ طراحی (آگاهانه، فقط ثبت)

گام Rehearse با `continue-on-error: true` غیرفعال‌کنندهٔ PR نیست؛ یعنی اگر helper در آینده دوباره بشکند، PRها سبز می‌مانند و خرابی فقط روی main دیده می‌شود — البته حالا با annotation خوانا و با Rehearsal در لاگ شاخه که از قبل هشدار می‌دهد. اگر روزی بخواهید سخت‌گیرانه‌تر کنید، می‌توانید `continue-on-error` را بردارید یا فقط `PUBLISH_REHEARSAL_OK` را شرط موفقیت گام کنید.

## وضعیت

بازبینی تکمیل شد؛ چیزی برای پیگیری ضروری نیست. این فایل فقط اثر بازبینی است.
