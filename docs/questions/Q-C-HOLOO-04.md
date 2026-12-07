# Q-C-HOLOO-04 — Group flow: one button or two, and who builds «مدیریت گروه‌ها»?

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (group/subgroup → `create`, `read/list`) and §2 (products screen, checks 3/5) · **Status**: open, for the PM

M-026 §1 is explicit: **two separate buttons beside their own fields** — group field, «+ گروه», subgroup field, «+ زیرگروه»; «+ گروه» always creates a top-level group; «+ زیرگروه» is dimmed until a group is selected; each opens a small inline popover.

The shipped form has **one** button, and its meaning depends on the current selection:

- `src/Kandoo.App/ProductEditorPage.xaml:176-186` — a single `CreateNewGroupButton` labelled «+ گروه»
- `src/Kandoo.App/ProductEditorPage.xaml.cs:267-272` — `parentId = GetSelectedRootGroupId(CreateGroupPicker)`; if a group happens to be selected, the same button silently creates a **subgroup** under it

So a manager who selected a group (to filter) and presses «+ گروه» gets a subgroup — the opposite of the ruling's first bullet, with no way to create the top-level group except by clearing the selection first. There is also no inline popover: `DisplayPromptAsync` is a modal system dialog (`:272`).

Two further gaps in the same ruling's family:

- M-028 §8 orders a separate screen with the button «مدیریت گروه‌ها» on the products page (list groups with subgroups, create, rename, delete, affected-product count). **No such screen exists** (`grep -rn "مدیریت گروه" src/` → 0), and the Hub has no rename/delete operation for groups (`HubOperationService.cs:112-117`).
- The subgroup picker's disabled rule is implemented as «this group has children» rather than «a group is selected», and the required hint «اول گروه را انتخاب کنید» does not exist in the codebase.

**What is unclear**: sequencing and ownership, not the product decision. M-026 §1 said rename/delete were out of scope "now"; M-028 §8 brought them in. I need to know whether §8's screen is expected **before** the two-button fix (which would make the second button's job obvious) or after, and which lane takes the Hub half (rename/delete operations + name-duplicate rejection) — C-PLAT per R-026 §4, but M-028 files it under "Hub lane" without naming a branch.
