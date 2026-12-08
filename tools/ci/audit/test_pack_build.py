#!/usr/bin/env python3
"""Self-test for the pack builder and the §1 coverage gate.

The stitching is the part that could silently lie: if the overlap were found in the wrong place,
the "full-height" capture would repeat rows and the audit would measure a doctored frame. So the
tests build a tall synthetic page, cut it into window-sized frames like the driver does, and assert
the rebuild is pixel-identical to the original.
"""
from __future__ import annotations

import json
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import coverage  # noqa: E402
import pack_build  # noqa: E402


def tall_page(width: int = 480, height: int = 1400) -> Image.Image:
    """A page with a header, distinguishable content rows, and a footer."""
    img = Image.new("RGB", (width, height), "#FFF8E7")
    draw = ImageDraw.Draw(img)
    draw.rectangle([0, 0, width, 60], fill="#F2A900")
    draw.text((12, 20), "Kandoo", fill="#2B1D0E")
    for row in range(60, height - 60, 46):
        shade = 200 + (row * 7) % 40
        draw.rectangle([16, row + 6, width - 16, row + 40], fill=(shade, shade - 20, 170))
        draw.text((24, row + 14), "row %d" % row, fill="#2B1D0E")
    draw.rectangle([0, height - 60, width, height], fill="#2A221C")
    return img


def cut_frames(page: Image.Image, frame_height: int, scroll: int) -> tuple[list[Image.Image], list[int]]:
    """Cut the page into window-sized frames the way the driver scrolls it, plus each frame's top."""
    frames, tops = [], []
    top = 0
    while True:
        frames.append(page.crop((0, top, page.width, top + frame_height)))
        tops.append(top)
        if top + frame_height >= page.height:
            break
        top = min(top + scroll, page.height - frame_height)
    return frames, tops


def run() -> int:
    failures: list[str] = []

    def check(name: str, ok: bool, detail: str = "") -> None:
        print(("ok   " if ok else "FAIL ") + name + ("" if ok else " " + detail))
        if not ok:
            failures.append(name)

    page = tall_page()
    frames, tops = cut_frames(page, 700, 500)   # 500 px scroll on a 700 px window
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        for index, frame in enumerate(frames):
            frame.save(tmp / ("seg%d.png" % index))
        rebuilt, offsets, notes = pack_build.stitch([tmp / ("seg%d.png" % i) for i in range(len(frames))])
        check("stitches a tall page back to its exact height",
              rebuilt.height == page.height, "got %d want %d" % (rebuilt.height, page.height))
        same = rebuilt.tobytes() == page.tobytes()
        check("stitched pixels are identical to the original page", same, str(notes))
        check("frame offsets equal where each frame sat on the page", offsets == tops, str(offsets))

    # a frame that repeats the previous one (scroll had hit the end) adds nothing
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        for index, frame in enumerate(frames):
            frame.save(tmp / ("seg%d.png" % index))
        frames[-1].save(tmp / "dup1.png")
        rebuilt, offsets, notes = pack_build.stitch(
            [tmp / ("seg%d.png" % i) for i in range(len(frames))] + [tmp / "dup1.png"])
        check("drops a repeated frame", rebuilt.height == page.height and len(offsets) == 3,
              "%d px, %d offsets, %s" % (rebuilt.height, len(offsets), notes))

    # a frame with no findable seam is appended, not silently swallowed
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        noise = Image.new("RGB", (480, 700), "#123456")
        frames[0].save(tmp / "a.png")
        noise.save(tmp / "b.png")
        rebuilt, offsets, notes = pack_build.stitch([tmp / "a.png", tmp / "b.png"])
        check("appends a seam-less frame and says so",
              rebuilt.height == 1400 and any("no seam" in n for n in notes), str(notes))

    # coverage: a full pack passes, a pack missing one screen fails
    def fake_screen(key, theme, elements=True):
        return {"key": key, "theme": theme, "elements": [{"name": "x"}] if elements else []}

    complete = [fake_screen(k, t) for k, _ in coverage.REQUIRED + list(coverage.FULL_HEIGHT.items())
                for t in coverage.THEMES]
    report = coverage.evaluate(complete)
    check("coverage passes a complete pack", report["ok"], str(report["missing"][:3]))
    partial = [s for s in complete if not (s["key"] == "ProductForm-ValidationError" and s["theme"] == "dark")]
    report = coverage.evaluate(partial)
    check("coverage fails a pack missing one screen", not report["ok"] and report["missing"], "missing not reported")
    blank = complete + [fake_screen("Extra-Thing", "light", elements=False)]
    report = coverage.evaluate(blank)
    check("coverage fails a captured-but-empty screen", not report["ok"], str(report["empty"]))

    # end-to-end: raw dir -> pack -> screens.json + pruned evidence root
    with tempfile.TemporaryDirectory() as raw:
        tmp = Path(raw)
        raw_dir = tmp / "raw"
        raw_dir.mkdir()
        manifest = {"sha": "abc1234", "window": "1280x800", "screens": []}
        for index, frame in enumerate(frames):
            frame.save(raw_dir / ("seg%d.png" % index))
        manifest["screens"].append({
            "key": "Full-Products", "name": "products full height", "theme": "light",
            "scroll": "end", "caption": "products list, scrolled to its end", "store_facing": True,
            "segments": [
                {"file": "seg%d.png" % i, "client": [0, 60, 480, 700],
                 "elements": [{"name": "row %d" % (500 * i + 100), "kind": "text",
                               "rect": [16, 200, 400, 30], "font_px": 14, "visible": True}]}
                for i in range(len(frames))
            ],
        })
        (raw_dir / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False), encoding="utf-8")
        evidence_root = tmp / "evidence"
        (evidence_root / "bd77b4f").mkdir(parents=True)
        (evidence_root / "bd77b4f" / "stale.png").write_bytes(b"x")
        result = pack_build.build(raw_dir, evidence_root / "abc1234", repo_root=evidence_root)
        check("pack prunes every other evidence folder", result["removed"] == ["bd77b4f"], str(result["removed"]))
        check("pack writes screens.json + pack.json",
              (evidence_root / "abc1234" / "screens.json").exists()
              and (evidence_root / "abc1234" / "pack.json").exists())
        written = json.loads((evidence_root / "abc1234" / "screens.json").read_text(encoding="utf-8"))
        elements = written["screens"][0]["elements"]
        check("element rectangles are re-based onto the stitched page",
              [e["rect"][1] for e in elements] == [200 + top for top in tops],
              str([e["rect"][1] for e in elements]))

    # Q-AUDIT-PRUNE-DESTROYS-EVIDENCE: an EMPTY pack must never delete an existing one. A run whose
    # capture failed produced nothing to replace anything with; pruning there deleted 67 real
    # screenshots from main in favour of a 4-file shell.
    with tempfile.TemporaryDirectory() as empty:
        tmp = Path(empty)
        raw_dir = tmp / "raw"
        raw_dir.mkdir()
        (raw_dir / "manifest.json").write_text(
            json.dumps({"sha": "empty01", "window": "1280x800", "screens": []}), encoding="utf-8")
        evidence_root = tmp / "evidence"
        keep = evidence_root / "9a84e8b"
        keep.mkdir(parents=True)
        (keep / "SetupStep3-light.png").write_bytes(b"\x89PNG")
        (keep / "screens.json").write_text('{"screens": [{"key": "kept"}]}', encoding="utf-8")
        result = pack_build.build(raw_dir, evidence_root / "empty01", repo_root=evidence_root)
        check("empty pack prunes NOTHING (existing evidence survives)",
              result["removed"] == [], str(result["removed"]))
        check("empty pack leaves the previous folder's frames on disk",
              (keep / "SetupStep3-light.png").exists())
        check("empty pack still reports zero screens (the gate must see the failure)",
              result["screens"] == 0, str(result["screens"]))

    print("")
    if failures:
        print("PACK_SELFTEST_FAILED %d" % len(failures))
        return 1
    print("PACK_SELFTEST_OK 10 scenarios")
    return 0


if __name__ == "__main__":
    raise SystemExit(run())
