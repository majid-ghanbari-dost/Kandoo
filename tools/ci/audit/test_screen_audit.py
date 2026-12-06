#!/usr/bin/env python3
"""Self-test for the M-027 §2 audit gate.

The gate is only worth having if it fails on a frame that is actually broken. Every test here
renders a synthetic PNG and asserts the auditor reports the defect — and that a good frame passes.
Run in CI before the real pack so a silent regression in the maths cannot turn the gate green.

    python3 tools/ci/audit/test_screen_audit.py
"""
from __future__ import annotations

import json
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import screen_audit as audit  # noqa: E402


def _frame(theme: str, fg: str, bg: str, extra=None) -> tuple[Image.Image, dict]:
    """A 400x300 page: one 24 px label at (20,20), plus whatever `extra` draws."""
    page = bg
    img = Image.new("RGB", (400, 300), page)
    draw = ImageDraw.Draw(img)
    draw.rectangle([20, 20, 160, 44], fill=page)
    draw.text((24, 26), "متن آزمایشی", fill=fg)
    element = {
        "name": "SampleLabel",
        "kind": "text",
        "rect": [20, 20, 140, 24],
        "font_px": 16,
        "visible": True,
    }
    if extra:
        extra(img, draw)
    return img, element


def _pack(tmp: Path, screens: list[dict], images: dict[str, Image.Image]) -> Path:
    for name, img in images.items():
        img.save(tmp / name)
    pack = {"screens": screens}
    (tmp / "screens.json").write_text(json.dumps(pack, ensure_ascii=False), encoding="utf-8")
    return tmp / "screens.json"


def _screen(file: str, theme: str, element: dict, client=None, **kw) -> dict:
    return {
        "name": kw.get("name", Path(file).stem),
        "file": file,
        "theme": theme,
        "scroll": kw.get("scroll", ""),
        "caption": kw.get("caption", ""),
        "store_facing": kw.get("store_facing", True),
        "client": client or [0, 0, 400, 300],
        "elements": [element] + kw.get("extra_elements", []),
    }


def run() -> int:
    failures: list[str] = []

    def check(name: str, condition: bool, detail: str = "") -> None:
        if condition:
            print("ok   %s" % name)
        else:
            print("FAIL %s %s" % (name, detail))
            failures.append(name)

    # 1. a readable frame passes
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        img, el = _frame("light", "#2B1D0E", "#FFFFFF")
        path = _pack(tmp, [_screen("Good-light.png", "light", el)], {"Good-light.png": img})
        report = audit.audit(audit.load_screens(path), tmp)
        check("passes a readable frame", report["ok"], json.dumps(report)[:300])

    # 2. the PO's defect: dim text on a dark page (1.08:1) must fail
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        img, el = _frame("dark", "#2B1D0E", "#1F1710")
        path = _pack(tmp, [_screen("Dim-dark.png", "dark", el)], {"Dim-dark.png": img})
        report = audit.audit(audit.load_screens(path), tmp)
        checks = [f["check"] for s in report["screens"] for f in s["failures"]]
        check("fails dim text on dark", not report["ok"] and "contrast" in checks, str(checks))

    # 3. white text on a white card (renders as an empty box)
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        img, el = _frame("light", "#FFFFFF", "#FFFFFF")
        path = _pack(tmp, [_screen("Blank-light.png", "light", el)], {"Blank-light.png": img})
        report = audit.audit(audit.load_screens(path), tmp)
        checks = [f["check"] for s in report["screens"] for f in s["failures"]]
        check("fails text with no ink", not report["ok"] and "glyphs" in checks, str(checks))

    # 4. clipped text: label rect runs past the client bottom
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        img, el = _frame("light", "#2B1D0E", "#FFFFFF")
        el = dict(el, rect=[20, 280, 140, 40])
        path = _pack(tmp, [_screen("Clip-light.png", "light", el)], {"Clip-light.png": img})
        report = audit.audit(audit.load_screens(path), tmp)
        checks = [f["check"] for s in report["screens"] for f in s["failures"]]
        check("fails text cut by the frame", not report["ok"] and "clipped" in checks, str(checks))

    # 5. the white custom-field box on a dark page
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)

        def white_box(img, draw):
            draw.rectangle([40, 80, 240, 160], fill="#FFFFFF")

        img, el = _frame("dark", "#F4EBDD", "#1F1710", extra=white_box)
        box_el = {"name": "CustomFieldBox", "kind": "control",
                  "rect": [40, 80, 200, 80], "visible": True}
        path = _pack(tmp, [_screen("Invert-dark.png", "dark", el, extra_elements=[box_el])],
                     {"Invert-dark.png": img})
        report = audit.audit(audit.load_screens(path), tmp)
        checks = [f["check"] for s in report["screens"] for f in s["failures"]]
        check("fails a near-white slab on a dark page", not report["ok"] and "inverted" in checks, str(checks))

    # 6. raw technical text on a store-facing screen
    hits = audit.technical_hits([
        "No connection could be made because the target machine actively refused it. (localhost:49545)",
        "توکن: 8f14e45fceea167a5a36dedd4bea2543",
        "HTTP 500",
    ])
    check("detects socket text, port, token", len(hits) >= 3, str(hits[:3]))
    check("leaves Persian store copy alone",
          audit.technical_hits(["سرویس کندو در دسترس نیست", "تلاش دوباره", "فاکتورهای من"]) == [])

    # 7. an empty capture must never be green
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        img = Image.new("RGB", (400, 300), "#FFFFFF")
        screen = _screen("Empty-light.png", "light", {"name": "", "kind": "text",
                                                      "rect": [0, 0, 0, 0], "visible": True})
        screen["elements"] = []
        path = _pack(tmp, [screen], {"Empty-light.png": img})
        report = audit.audit(audit.load_screens(path), tmp)
        check("fails when nothing was measured", not report["ok"], json.dumps(report)[:200])

    # 7b. an EMPTY pack fails. A gate whose checks all iterate over nothing reports PASS when no
    #     evidence exists at all — which is what the CI run with a broken capture lane produced.
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        path = _pack(tmp, [], {})
        report = audit.audit(audit.load_screens(path), tmp)
        check("an empty pack FAILS instead of passing vacuously", not report["ok"],
              json.dumps(report)[:300])
        check("the empty pack is named in the failures",
              any(f["check"] == "empty-pack" for e in report["screens"] for f in e["failures"]),
              json.dumps(report)[:300])
        index = audit.render_index(report, {"sha": "deadbee"})
        check("the INDEX for an empty pack says FAIL", "**FAIL**" in index and "**PASS**" not in index,
              index[:400])

    # 8. end-to-end CLI: writes INDEX.md and returns 1 on a defect
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        img, el = _frame("dark", "#2B1D0E", "#1F1710")
        path = _pack(tmp, [_screen("Dim-dark.png", "dark", el)], {"Dim-dark.png": img})
        out = tmp / "INDEX.md"
        proc = subprocess.run([sys.executable, str(HERE / "screen_audit.py"),
                               "--screens", str(path), "--out", str(out)],
                              capture_output=True, text=True)
        check("CLI exits 1 on a defect", proc.returncode == 1, proc.stdout + proc.stderr)
        check("CLI writes INDEX.md", out.exists() and "Screen audit pack" in out.read_text(encoding="utf-8"))

    print("")
    if failures:
        print("SELFTEST_FAILED %d" % len(failures))
        return 1
    print("SELFTEST_OK 11 scenarios")
    return 0


if __name__ == "__main__":
    raise SystemExit(run())
