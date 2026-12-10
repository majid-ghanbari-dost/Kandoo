# Q-C-HOLOO-02 — Product stock edit: is the box a delta or an absolute quantity?

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (lifecycle matrix, product → `edit`, `defaults/preselection`) · **Status**: open, for the PM

`docs/PRODUCT-LOGIC.md` §4 lists "stock quantity" as a core field; M-028 §7 says changing the quantity while editing must not ask for a reason and that the Hub records old and new value. It does not say whether the edit form edits the **absolute quantity** or posts a **signed adjustment**.

The shipped form does both at once:

- label: «تعداد (مثبت یا منفی)» with placeholder «[مثلاً ۵ یا ‎−۲]» — `src/Kandoo.App/ProductEditorPage.xaml:338`
- prefilled on open with the **absolute** current quantity — `src/Kandoo.App/ProductEditorPage.xaml.cs:96`
- submitted as an adjustment event («تغییر موجودی یک رویداد جدید ثبت می‌کند و گذشته را پاک نمی‌کند», `ProductEditorPage.xaml:363`)

So a product with 12 in stock opens showing `12`; pressing save with the number untouched sends `+12`, not «no change». A shopkeeper correcting a typo makes the stock 24.

**One answer needed**

1. **Absolute**: the box shows and sets the real quantity; the Hub derives the delta event itself (old→new, source «ویرایش دستی»).
2. **Delta**: the box starts empty (or at `0`) and only ever adds/removes; the current quantity is shown as read-only text beside it.

Either is implementable; I am not choosing. Recommendation **1**, because M-028 §7's wording is about "changing the quantity", and (1) is also the only variant where a wrong saved value can be corrected in one step.

Affects `src/Kandoo.App` (C-WIN-A/B) and, for the derived event, the Hub (C-PLAT) — so a cross-path change: per R-026 §4 it needs a `docs/questions/` entry before anyone starts, which is this file.
