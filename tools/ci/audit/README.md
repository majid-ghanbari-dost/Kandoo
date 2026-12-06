# Screen audit gate (M-027 §2)

`screen_audit.py` turns the capture pack produced by `scripts/Capture-AuditScreens.ps1` into a
**hard build gate** plus a human-readable `INDEX.md`.

It is pixel-based on purpose: M-027 §2 says contrast must be "sampled from the rendered pixels of
every text element", so nothing here trusts a colour constant in XAML. For every element the
capture recorded, the auditor crops that element's rectangle out of the PNG it came from, finds the
dominant background inside that crop, and measures the worst-contrast pixel that is actually ink.
A palette that says `#F4EBDD on #2A221C = 13.2:1` cannot hide a frame where the label rendered in
the page colour.

## Checks (each one fails the build)

| id | check | why |
|---|---|---|
| `contrast` | every text element ≥ 4.5:1 against its own rendered background (≥ 3.0:1 for large text ≥ 24 px and icons) | WCAG 2.1 §1.4.3 / §1.4.11; the PO's "text is so close to the background you cannot tell what it says" |
| `glyphs` | a text element that is visible but has no measurable ink is reported (it renders as an empty box) | catches text drawn in the exact background colour, which no contrast ratio can express |
| `clipped` | an element whose rectangle leaves its window's client area, or is cut by the client's bottom edge, is a failure | the PO's "step 2 text is clipped", "text overflowing its box" |
| `inverted` | on a dark screen, no large near-white box (and on a light screen, no large near-black box) | the white custom-field box on the dark product form |
| `technical` | no raw exception text, English technical sentence, port number, URL, or token-looking string in a store-facing screen | M-025 §4 + M-027 §2 |

`--allow` downgrades a check to a warning for an individual screen (used only where a board itself
specifies the deviation, and it is printed in the INDEX so it can never be silent).

## The pipeline

```
Windows lane (windows-app)                       Ubuntu lane (screen-audit job)
──────────────────────────                       ──────────────────────────────
scripts/Capture-AuditScreens.ps1                 tools/ci/audit/pack_build.py
  installed app + Hub in demo mode                 stitch scrolled pages -> one PNG per page
  light + dark, WITH DATA                          prune every other docs/evidence/<sha>/
  window = the app's 1280 x 800 default, clamped
  to the runner's work area (1024 x 720 there)
  one PNG per frame + UIA elements per frame       write screens.json + pack.json
        │                                              │
        └── artifact kandoo-screen-audit-raw ──────────┘
                                                       │
                                        tools/ci/audit/screen_audit.py   <- FAILS THE BUILD
                                        tools/ci/audit/coverage.py       <- FAILS THE BUILD
                                        docs/evidence/<sha>/INDEX.md     <- numbers per screen
```

The capture step is hard too: if a screen M-027 §1 names cannot be captured, the driver exits 1
instead of leaving it out of the pack (a gate over a smaller pack would be green for a lie).

## Usage

```bash
# build the pack from a raw capture directory
python3 tools/ci/audit/pack_build.py --raw artifacts/audit-raw --evidence docs/evidence/<sha7>

# the gate
python3 tools/ci/audit/screen_audit.py \
  --screens docs/evidence/<sha7>/screens.json \
  --out docs/evidence/<sha7>/INDEX.md \
  --json docs/evidence/<sha7>/audit.json

# M-027 §1 coverage (every named screen present, light and dark)
python3 tools/ci/audit/coverage.py --screens docs/evidence/<sha7>/screens.json \
  --index docs/evidence/<sha7>/INDEX.md
```

Exit code 1 if any check failed; 0 when every check passed.

## Proving the gate is not vacuous

`screen_audit.py` is only worth having if it fails on a frame that is actually broken, so three
test scripts run in CI BEFORE the real pack:

| test | what it proves |
|---|---|
| `test_screen_audit.py` | a readable frame passes; dim text, invisible text, text cut by the frame, a white slab on a dark page, raw socket/port/token text, and an empty capture all FAIL |
| `test_pack_build.py` | a tall page cut into window-sized frames stitches back to the EXACT original pixels; a repeated frame is dropped; the §1 coverage gate rejects a pack missing one screen |
| `test_end_to_end.py` | raw pack -> stitched pack -> gate -> INDEX -> coverage, then the same pack with ONE dim label and the build fails naming that frame |
| `test_lint_powershell.py` | the capture scripts contain no load-time trap (`$name:` inside a string, continuation with trailing spaces), and every `scripts/*.ps1` is clean |

`lint_powershell.py` exists because of a real three-run failure: `"... invoice $index: ..."` in the
capture driver is a PARSE error (`$index:` is a scope qualifier), so PowerShell refused to load the
file and the step reported only "exit code 1" in zero seconds — no marker, no line, nothing from
inside the script. A script that cannot parse cannot report its own death, so the check runs on the
Ubuntu lane, before the pack, over every script.

`SAMPLE-INDEX.md` and `SAMPLE-INDEX-FAILING.md` are the exact format a reviewer sees in
`docs/evidence/<sha>/INDEX.md`, one passing and one failing, so the report can be read without a
Windows run. They are checked in and regenerated deliberately, not by every CI run:

```bash
python3 tools/ci/audit/test_end_to_end.py --samples tools/ci/audit
```

## What is deliberately NOT claimed

* `InvoiceIssue-CustomerNumberOn/Off`: §1 says "customer-number switch". The shipped
  `CreateInvoicePage.xaml` has an `Entry` (placeholder «شماره مشتری (اختیاری)») and one
  `PrintCheckbox`; there is no switch. The pack captures the field filled and empty, and the INDEX
  says so under "Not capturable today" instead of captioning an Entry as a switch.
* Product groups: §1 asks for "group and subgroup selected". The create form's cascade only offers
  groups that exist in the store, so the pack selects a real group (and a subgroup when the group
  has one) and captures what the app actually renders; if no group can be selected the INDEX
  reports the warning rather than a caption that claims otherwise.
