# Q-C-HOLOO-05 — Group names: what exactly counts as a duplicate?

**From**: C-HOLOO · **Date**: 2026-12-07 · **Task**: M-029 §1 (group/subgroup → `duplicate rule`) · **Status**: open, for the PM

M-026 §1: "Name checks: not empty; no duplicate **at the same level** (compare after trimming and after normalising Arabic ي/ك to ی/ک and Persian/Latin digits). Two levels only." M-028 §8 repeats "duplicate names at the same level are rejected (same normalisation as M-026)."

The Hub rejects only a duplicate **group id**:

- `src/Kandoo.Hub/SqliteHubTransaction.cs:135-138` → `DUPLICATE_GROUP_ID`; the `product_groups` insert has no name uniqueness at all, and `ProductNameNormalizer` is never applied to a group name
- `ProductGroupServiceTests.Create_list_get_duplicate_and_parent_group_rules` asserts the id case only — creating «غذا» twice with different ids **succeeds** today

**Three readings of "same level", which the code cannot settle:**

1. **Same parent**: two top-level groups may not share a name; two subgroups of *different* parents may.
2. **Same depth**: no two root groups share a name, and no two subgroups anywhere share a name (even under different parents).
3. **Store-wide**: a name is unique across the whole group tree.

Also undecided: does the digit normalisation mean «گروه ۱» and «گروه 1» collide (Persian vs Latin digit), and is the comparison applied to the *trimmed* name before or after the ZWNJ handling the product normaliser already does (`ProductNameNormalizer.Normalize`)? I need one sentence from the PM so the Hub test and the two clients agree — the clients currently pre-check nothing, so whichever rule is chosen must also return a code the app can turn into «این نام قبلاً استفاده شده است».
