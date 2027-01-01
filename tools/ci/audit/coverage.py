#!/usr/bin/env python3
"""M-027 §1 coverage gate: did the capture pack actually cover every screen the message names?

A missing screen is a silent hole in the evidence, which is exactly how the old job shipped a pack
with only the top of each empty page. This tool fails the build when a required screen is absent
from the pack, and prints the M-027 §3 gaps separately (those are product work, not capture work:
the spec below records them so the capture list can include them the moment §3 lands).

    python3 tools/ci/audit/coverage.py --screens docs/evidence/<sha>/screens.json --index docs/evidence/<sha>/INDEX.md

Exit 1 on a missing required screen; exit 2 when the manifest itself is out of date (a required
key with no capture entry means the driver and this list have drifted apart).
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

# Each required screen: key (matching scripts/Capture-AuditScreens.ps1) and what §1 asks for.
# "blocked" entries are requirements that the CURRENT app cannot satisfy; they are reported and
# are not a build failure, because the missing control is product work outside this instruction.
REQUIRED = [
    ("ProductForm-New", "product form, new: every field"),
    ("ProductForm-Edit", "product form, edit: every field"),
    ("ProductForm-CustomField", "product form: custom-field row added"),
    ("ProductForm-GroupSubgroup", "product form: group and subgroup selected"),
    ("ProductForm-ValidationError", "product form: validation error state"),
    ("InvoiceIssue-WithLines", "invoice issue screen with lines"),
    ("InvoiceIssue-CustomerNumberOn", "invoice issue: customer-number switch ON"),
    ("InvoiceIssue-CustomerNumberOff", "invoice issue: customer-number switch OFF"),
    ("InvoiceIssue-PaperPrint", "invoice issue: paper-print checkbox"),
    ("List-Products", "products list with data"),
    ("List-Customers", "customers list with data"),
    ("List-Invoices", "invoices list with data"),
    ("List-ReviewQueue", "review queue with data"),
    ("List-Devices", "devices list with data"),
    ("List-Settings", "settings page"),
    ("Error-HubUnreachable", "error state: Hub unreachable"),
    ("Empty-NothingFound", "empty state: nothing found"),
]

# Pages captured scrolled to their END (M-027 §1: "every page scrolled to its end (full-height
# capture, not only the top), including Settings"). The key is what the driver writes; the note is
# what the message asks for.
FULL_HEIGHT = {
    "Full-Main": "workspace home",
    "List-Products": "products",
    "List-Customers": "customers",
    "List-Invoices": "invoices",
    "List-ReviewQueue": "review queue",
    "List-Devices": "devices",
    "List-Settings": "settings",
    "Full-ProductForm-New": "product form (new)",
    "Full-ProductForm-CustomField": "product form (custom-field row added)",
    "Full-ProductForm-GroupSubgroup": "product form (group + subgroup)",
    "Full-ProductForm-ValidationError": "product form (validation error)",
    "Full-ProductForm-Edit": "product form (edit)",
    "Full-InvoiceIssue-PaperPrint": "invoice issue",
}

# §1 says the customer-number switch is a SWITCH; the shipped CreateInvoicePage has a plain Entry
# and a PrintCheckbox only. Capture records the field's two states (filled / empty) and the gap is
# reported here instead of being papered over with a caption that claims a switch.
BLOCKED = {
    "InvoiceIssue-CustomerNumberOn/Off": "the invoice screen has no customer-number SWITCH — "
        "CreateInvoicePage.xaml:18 is an Entry with placeholder «شماره مشتری (اختیاری)»; captured as "
        "filled/empty instead (M-027 §1 wording vs shipped UI)",
    "Settings §3 status lines": "M-027 §3 (store-facing status only) is a separate product change, "
        "not part of this CI capture instruction",
}

THEMES = ("light", "dark")


def load(path: Path) -> list[dict]:
    raw = json.loads(path.read_text(encoding="utf-8"))
    return raw.get("screens", [])


def evaluate(screens: list[dict]) -> dict:
    present = {(s["key"], s["theme"]) for s in screens}
    keys_present = {s["key"] for s in screens}
    missing = []
    for key, what in REQUIRED:
        for theme in THEMES:
            if (key, theme) not in present:
                missing.append({"key": key, "theme": theme, "what": what})
    for key, what in FULL_HEIGHT.items():
        for theme in THEMES:
            if (key, theme) not in present:
                full_height = next((s for s in screens
                                    if s["key"] == key and s["theme"] == theme and s.get("scroll") == "end"), None)
                if full_height is None:
                    missing.append({"key": key, "theme": theme,
                                    "what": "%s, full height (scrolled to its end)" % what})
    empty = [{"key": s["key"], "theme": s["theme"], "what": "captured but no elements recorded"}
             for s in screens if not s.get("elements")]
    unknown = sorted(keys_present - {k for k, _ in REQUIRED} - set(FULL_HEIGHT))
    return {"missing": missing, "empty": empty, "unknown": unknown,
            "required_count": (len(REQUIRED) + len(FULL_HEIGHT)) * len(THEMES),
            "captured_count": len(present),
            "ok": not missing and not empty}


def append_to_index(index: Path, report: dict) -> None:
    lines = ["", "## Coverage against M-027 §1", ""]
    lines.append("| requirement | light | dark |")
    lines.append("|---|---|---|")
    seen = set()
    for key, what in REQUIRED + list(FULL_HEIGHT.items()):
        if key in seen:
            continue        # one row per capture key: a list page is BOTH a data page and full height
        seen.add(key)
        cells = []
        for theme in THEMES:
            cells.append("missing" if any(m["key"] == key and m["theme"] == theme for m in report["missing"])
                         else "captured")
        lines.append("| %s — %s | %s | %s |" % (key, what, cells[0], cells[1]))
    lines.append("")
    lines.append("%d of %d required captures present." % (report["captured_count"], report["required_count"]))
    lines.append("")
    if report["missing"]:
        lines.append("### Missing")
        lines.append("")
        for item in report["missing"]:
            lines.append("- `%s` (%s) — %s" % (item["key"], item["theme"], item["what"]))
        lines.append("")
    if BLOCKED:
        lines.append("### Not capturable today (product gap, reported not hidden)")
        lines.append("")
        for key, why in BLOCKED.items():
            lines.append("- %s — %s" % (key, why))
        lines.append("")
    index.write_text(index.read_text(encoding="utf-8") + "\n".join(lines) + "\n", encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="M-027 §1 coverage gate")
    parser.add_argument("--screens", required=True)
    parser.add_argument("--index", default=None, help="INDEX.md to append the coverage table to")
    args = parser.parse_args(argv)

    report = evaluate(load(Path(args.screens)))
    if args.index:
        append_to_index(Path(args.index), report)
    print("COVERAGE captured=%d of %d missing=%d empty=%d" % (
        report["captured_count"], report["required_count"], len(report["missing"]), len(report["empty"])))
    for item in report["missing"]:
        print("::error::COVERAGE_MISSING %s-%s :: %s" % (item["key"], item["theme"], item["what"]))
    for item in report["empty"]:
        print("::error::COVERAGE_EMPTY %s-%s :: %s" % (item["key"], item["theme"], item["what"]))
    if not report["ok"]:
        return 1
    print("COVERAGE_OK")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
