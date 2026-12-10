# Q-M031-BACK-TAB-DARK-FILL — back tab fill colour in the dark theme

**Asked by:** C-DESIGN · **Date:** 2026-12-07 · **For:** PO/PM ruling
**Affects:** M-031 §1 back control (#118 owns the item per decisions 108/109; #128 also carries an implementation from the earlier dispatch)

## Question
M-031 §1 specifies the back control as "a tab-shaped button (the shape of variant A: rounded,
**cream fill**, 40 px high, readable at 4.5:1)". Does "cream fill" apply to BOTH themes, or is the
dark theme expected to darken the tab like every other cream surface in the app?

## The two readings in flight
| | Light | Dark | Contrast (both ≥ 4.5:1 ✓) |
|---|---|---|---|
| **#118** (theme-aware) | cream-wax `#F5E9C8`, ink label | dark-wax `#3A3027`, `#F4EBDD` label | 13.52:1 / 10.89:1 |
| **#128** (fixed cream) | cream `#FFF8E7`, ink label | cream `#FFF8E7`, ink label | 15.44:1 / 15.44:1 |

Every other cream surface in the design system darkens in dark mode (page, cards, wax rows); a
fixed cream tab in dark mode is a deliberate bright accent (like the honey primary button, which
keeps `#F2A900` in both themes). The ruling text does not say which was intended, and the M-031 §3
evidence (dark + light screenshots in the M-027 index) will show both.

## Recommendation
PO picks from the M-031 §3 screenshots. Either way the contrast gate passes; this is a look
decision, not a readability one.
