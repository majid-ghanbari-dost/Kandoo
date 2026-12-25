#!/usr/bin/env python3
"""End-to-end test of the M-027 pack pipeline, on synthetic frames.

Walks the same path CI walks — raw pack -> pack_build (stitch + prune) -> screen_audit (gate +
INDEX) -> coverage (every §1 screen present) — over a fake but complete pack, and then over the
same pack with one dim label, to prove the gate fails on the frame that is actually broken.

Pass --samples <dir> to write the two INDEX files it produced (one passing, one failing) as
SAMPLE-INDEX.md / SAMPLE-INDEX-FAILING.md. They are checked in next to this test so the format a
reviewer will see in docs/evidence/<sha>/INDEX.md can be read without a Windows run; a CI run does
not rewrite them (a build must not dirty the tree it is about to commit from).

    python3 tools/ci/audit/test_end_to_end.py [--samples tools/ci/audit]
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

import coverage  # noqa: E402
import pack_build  # noqa: E402
import screen_audit  # noqa: E402

THEMES = {"light": {"page": "#FFF8E7", "card": "#FFFFFF", "ink": "#2B1D0E", "muted": "#5A4630"},
          "dark": {"page": "#2A221C", "card": "#332B23", "ink": "#F4EBDD", "muted": "#CFC3AE"}}

# A little Persian copy so the technical-text check is exercised with real store strings.
LABELS = ["کالاها", "نام کالا الزامی است.", "ثبت کالای جدید", "سرویس کندو در دسترس نیست",
          "هیچ کالایی یافت نشد", "مشتری‌ها", "فاکتورها", "مبلغ کل"]


# The frames are the size the CI runner can actually give: its desktop is 1024 x 720, so the app's
# 1280 x 800 default is clamped to that. A fixture that only passes at 1280 x 800 would be testing a
# window CI never produces (that mismatch is exactly what killed the first capture run).
FRAME_W, FRAME_H, CHROME_H = 1024, 720, 64


def frame(theme: str, rows: int = 8, height: int = FRAME_H, dim_label: bool = False) -> tuple[Image.Image, list[dict]]:
    palette = THEMES[theme]
    img = Image.new("RGB", (FRAME_W, height), palette["page"])
    draw = ImageDraw.Draw(img)
    # 0..CHROME_H is the window's title band; the client area starts under it, exactly like a real
    # frame captured with PrintWindow (the offset Get-AuditClientOffset computes).
    draw.rectangle([0, 0, FRAME_W, CHROME_H], fill="#F2A900")
    elements = []

    def label(text: str, x: int, y: int, w: int, colour: str, size: float = 15) -> None:
        draw.text((x + 6, y + 6), text, fill=colour)
        elements.append({"name": text, "kind": "text", "rect": [x, y, w, 28], "font_px": size, "visible": True})

    label("کندو", 20, CHROME_H + 8, 80, palette["ink"])
    for index in range(rows):
        y = 130 + index * 60
        draw.rectangle([24, y, FRAME_W - 50, y + 48], fill=palette["card"])
        ink = palette["ink"]
        if dim_label and index == 1:
            ink = palette["card"]   # invisible on its own card: the "you cannot read this" defect
        label(LABELS[index % len(LABELS)], 40, y + 10, 420, ink)
        label("۱۲٬۵۰۰ ریال", 700, y + 10, 200, palette["muted"])
    return img, elements


def build_raw(root: Path, dim: bool = False) -> Path:
    raw = root / "raw"
    raw.mkdir(parents=True)
    screens = []
    keys, seen = [], set()
    for key, what in list(coverage.REQUIRED) + list(coverage.FULL_HEIGHT.items()):
        if key in seen:
            continue
        seen.add(key)
        keys.append((key, what))
    full_height_keys = set(coverage.FULL_HEIGHT)

    for theme in ("light", "dark"):
        for key, _ in keys:
            image, elements = frame(theme, dim_label=dim and theme == "dark" and key == "List-Products")
            # Full-height screens are scrolled: the second frame repeats the last rows of the first.
            if key in full_height_keys:
                tall = frame(theme, rows=22, height=1640, dim_label=dim and theme == "dark" and key == "List-Products")
                page, page_elements = tall
                # Two window-sized frames that overlap by 300 px, exactly like five wheel notches.
                top = page.crop((0, 0, FRAME_W, FRAME_H))
                bottom = page.crop((0, 420, FRAME_W, 420 + FRAME_H))
                top.save(raw / ("%s-%s-0.png" % (key, theme)))
                bottom.save(raw / ("%s-%s-1.png" % (key, theme)))
                top_elements = [el for el in page_elements
                                if el["rect"][1] < FRAME_H and el["rect"][1] + el["rect"][3] <= FRAME_H]
                # Elements below the seam are recorded against the SECOND frame (frame coordinates).
                # ...and only what the second frame actually shows (the driver clips at the frame
                # edge; the fixture must do the same or it invents elements in empty space).
                bottom_elements = [dict(el, rect=[el["rect"][0], el["rect"][1] - 420, el["rect"][2], el["rect"][3]])
                                   for el in page_elements
                                   if 420 <= el["rect"][1] and el["rect"][1] + el["rect"][3] <= 420 + FRAME_H]
                screens.append({
                    "key": key, "name": key, "theme": theme, "scroll": "end",
                    "caption": "full height page", "store_facing": True, "required": True,
                    "segments": [
                        {"file": "%s-%s-0.png" % (key, theme), "client": [0, CHROME_H, FRAME_W, FRAME_H], "elements": top_elements},
                        {"file": "%s-%s-1.png" % (key, theme), "client": [0, CHROME_H, FRAME_W, FRAME_H], "elements": bottom_elements},
                    ],
                })
            else:
                image.save(raw / ("%s-%s-0.png" % (key, theme)))
                screens.append({
                    "key": key, "name": key, "theme": theme, "scroll": "",
                    "caption": "screen with data", "store_facing": True, "required": True,
                    "segments": [{"file": "%s-%s-0.png" % (key, theme),
                                  "client": [0, CHROME_H, FRAME_W, FRAME_H], "elements": elements}],
                })
    manifest = {"sha": "abc1234", "run": "1", "app_commit": "abc1234", "window": "%dx%d" % (FRAME_W, FRAME_H),
                "theme_order": "light,dark", "hub": "demo mode", "dataset": "synthetic", "screens": screens}
    (raw / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False), encoding="utf-8")
    return raw


def run_pipeline(root: Path, evidence: Path) -> tuple[int, str, str]:
    raw = build_raw(root)
    out = evidence / "abc1234"
    pack_build.build(raw, out, repo_root=evidence)

    audit = subprocess.run([sys.executable, str(HERE / "screen_audit.py"),
                            "--screens", str(out / "screens.json"),
                            "--out", str(out / "INDEX.md"),
                            "--json", str(out / "audit.json"),
                            "--palette", str(HERE / "theme-palette.json")], capture_output=True, text=True)
    gate = subprocess.run([sys.executable, str(HERE / "coverage.py"),
                           "--screens", str(out / "screens.json"),
                           "--index", str(out / "INDEX.md")], capture_output=True, text=True)
    return audit.returncode, audit.stdout, (out / "INDEX.md").read_text(encoding="utf-8")


def main() -> int:
    samples = Path(sys.argv[sys.argv.index("--samples") + 1]) if "--samples" in sys.argv else None
    failures = []

    def check(name: str, ok: bool, detail: str = "") -> None:
        print(("ok   " if ok else "FAIL ") + name + ("" if ok else " " + detail[:400]))
        if not ok:
            failures.append(name)

    with tempfile.TemporaryDirectory() as raw_tmp:
        tmp = Path(raw_tmp)
        evidence = tmp / "evidence"
        (evidence / "bd77b4f").mkdir(parents=True)
        (evidence / "bd77b4f" / "old.png").write_bytes(b"old")

        code, stdout, index = run_pipeline(tmp, evidence)
        check("a complete, readable pack passes the gate", code == 0, stdout)
        check("the previous evidence folder is pruned",
              not (evidence / "bd77b4f").exists(), "bd77b4f survived")
        check("INDEX lists a row per screen", index.count("| `") >= len(coverage.REQUIRED) * 2,
              str(index.count("| `")))
        check("INDEX reports the numbers per screen (worst contrast column)",
              "worst contrast" in index)
        check("INDEX carries the §1 coverage table", "## Coverage against M-027 §1" in index)
        check("INDEX states the gate verdict", "**PASS**" in index)
        check("INDEX records the non-capturable §1 wording", "Not capturable today" in index)
        check("INDEX carries the declared-colour cross-check", "Declared theme colours" in index)
        if samples:
            samples.mkdir(parents=True, exist_ok=True)
            (samples / "SAMPLE-INDEX.md").write_text(index, encoding="utf-8")

    # Same pack, one dim label on List-Products (dark): the gate must fail and name that frame.
    with tempfile.TemporaryDirectory() as raw_tmp:
        tmp = Path(raw_tmp)
        evidence = tmp / "evidence"
        raw = build_raw(tmp, dim=True)
        out = evidence / "abc1234"
        pack_build.build(raw, out, repo_root=evidence)
        audit = subprocess.run([sys.executable, str(HERE / "screen_audit.py"),
                                "--screens", str(out / "screens.json"),
                                "--out", str(out / "INDEX.md")], capture_output=True, text=True)
        index = (out / "INDEX.md").read_text(encoding="utf-8")
        check("a dim label fails the build", audit.returncode == 1, audit.stdout)
        check("the failing frame is named in the log", "List-Products-dark" in audit.stdout, audit.stdout)
        check("the INDEX marks that screen FAIL", "**FAIL**" in index)
        if samples:
            samples.mkdir(parents=True, exist_ok=True)
            (samples / "SAMPLE-INDEX-FAILING.md").write_text(index, encoding="utf-8")

    print("")
    if failures:
        print("E2E_FAILED %d" % len(failures))
        return 1
    print("E2E_OK 11 scenarios")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
