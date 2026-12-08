#!/usr/bin/env python3
"""Build the M-027 evidence pack from the raw capture frames.

The capture driver on Windows (scripts/Capture-AuditScreens.ps1) only knows how to *collect*:
it screenshots the window, scrolls one screenful, screenshots again, and records the UIA elements
it can see in each frame. This tool turns that raw material into the committed pack:

  * a page taller than the window is stitched into ONE full-height PNG (overlap found from the
    pixels themselves, so a missed scroll cannot produce a silently duplicated strip);
  * every element rectangle is re-based onto the stitched image, so the audit still measures the
    right pixels after stitching;
  * the pack is written to docs/evidence/<sha>/ and *every other* folder under docs/evidence/ is
    removed — M-027: one folder only, never accumulate.

Nothing here decides pass/fail; screen_audit.py does that.
"""
from __future__ import annotations

import argparse
import json
import shutil
import sys
from pathlib import Path

try:
    from PIL import Image, ImageChops, ImageStat
except ImportError as exc:  # pragma: no cover
    sys.stderr.write("pack_build: Pillow is required (pip install pillow): %s\n" % exc)
    raise SystemExit(2)

MIN_OVERLAP_ROWS = 40          # a window's own chrome is taller than this; below it is noise
OVERLAP_SEARCH = 0.9           # search the last 90 % of the upper frame for the seam
MATCH_MEAN_DIFF = 3.0          # mean per-channel difference allowed across an overlap band


def _diff(a: Image.Image, b: Image.Image) -> float:
    return sum(ImageStat.Stat(ImageChops.difference(a.convert("RGB"), b.convert("RGB"))).mean) / 3.0


def _row_hashes(image: Image.Image) -> list[int]:
    """One stable hash per pixel row, so a seam can be found by exact row matching.

    Row means would collide on a page of uniform rows; the hash is over the raw RGB bytes of the
    row, so it only matches content that is really identical.
    """
    data = image.tobytes()
    stride = image.width * 3
    return [hash(data[offset:offset + stride]) for offset in range(0, len(data), stride)]


def find_overlap(canvas: Image.Image, lower: Image.Image) -> int | None:
    """How many bottom rows of `canvas` repeat at the top of `lower` (None when they do not).

    The canvas grows as frames are appended, so the search compares the canvas TAIL with the frame
    HEAD, and it takes the LARGEST overlap. The last frame of a page usually overlaps far more than
    one scroll step; taking a smaller match instead would duplicate content and shrink nothing.
    A candidate is confirmed pixel-by-pixel before it is accepted, so a hash collision cannot
    produce a false seam.
    """
    if lower.width != canvas.width:
        return None
    canvas_rows = _row_hashes(canvas)
    lower_rows = _row_hashes(lower)
    max_rows = min(len(canvas_rows), len(lower_rows))
    for rows in range(max_rows, MIN_OVERLAP_ROWS - 1, -1):
        if canvas_rows[-rows:] != lower_rows[:rows]:
            continue
        band_upper = canvas.crop((0, canvas.height - rows, canvas.width, canvas.height))
        band_lower = lower.crop((0, 0, lower.width, rows))
        if _diff(band_upper, band_lower) <= MATCH_MEAN_DIFF:
            return rows
    return None


def _tail(canvas: Image.Image, rows: int) -> Image.Image:
    return canvas.crop((0, canvas.height - rows, canvas.width, canvas.height))


def stitch(files: list[Path]) -> tuple[Image.Image, list[int], list[str]]:
    """Stitch frames top-to-bottom; returns the image, each frame's y-offset, and notes.

    The offset of a frame is where its own (non-overlapping) content begins on the canvas, which
    is exactly where its recorded element rectangles must be re-based to.
    """
    notes: list[str] = []
    images = [Image.open(path).convert("RGB") for path in files]
    canvas = images[0]
    offsets = [0]

    for index, image in enumerate(images[1:], start=1):
        name = files[index].name
        if image.width != canvas.width:
            notes.append("frame %s has a different width and was appended without a seam" % name)
            appended = Image.new("RGB", (canvas.width, canvas.height + image.height))
            appended.paste(canvas, (0, 0))
            appended.paste(image, (0, canvas.height))
            offsets.append(canvas.height)
            canvas = appended
            continue

        # A frame that adds nothing: the scroll had already reached the end of the page.
        if canvas.height >= image.height and _diff(_tail(canvas, image.height), image) <= MATCH_MEAN_DIFF:
            notes.append("frame %s repeats the frame above and was dropped" % name)
            continue

        overlap = find_overlap(canvas, image)
        if overlap is None:
            notes.append("no seam found before %s; appended without a seam" % name)
            overlap = 0

        # The frame's own row 0 lands where the shared band starts; only its rows below the band
        # are new, and they go directly under the existing canvas.
        start_y = canvas.height - overlap
        appended = Image.new("RGB", (canvas.width, canvas.height + image.height - overlap))
        appended.paste(canvas, (0, 0))
        appended.paste(image.crop((0, overlap, image.width, image.height)), (0, canvas.height))
        canvas = appended
        offsets.append(start_y)

    return canvas, offsets, notes


def build(raw_dir: Path, evidence_dir: Path, repo_root: Path | None = None, keep_others: bool = False) -> dict:
    manifest = json.loads((raw_dir / "manifest.json").read_text(encoding="utf-8"))
    # A re-run of the same commit must not leave frames from the earlier attempt next to the new
    # ones (a renamed key would otherwise keep both, and the folder would accumulate inside itself).
    if evidence_dir.exists():
        for stale in evidence_dir.iterdir():
            if stale.is_file():
                stale.unlink()
    evidence_dir.mkdir(parents=True, exist_ok=True)

    screens = []
    notes: dict[str, list[str]] = {}
    for entry in manifest["screens"]:
        segments = entry.get("segments", [])
        if not segments:
            notes.setdefault(entry["key"], []).append("no frames recorded")
            continue
        key, theme = entry["key"], entry["theme"]
        stem = "%s-%s" % (key, theme)
        target = evidence_dir / (stem + ".png")
        files = [raw_dir / segment["file"] for segment in segments]

        if len(segments) == 1:
            shutil.copyfile(files[0], target)
            offset = 0
            client = segments[0]["client"]
            elements = [dict(element) for element in segments[0].get("elements", [])]
        else:
            image, offsets, stitched_notes = stitch(files)
            image.save(target)
            notes.setdefault(key, []).extend(stitched_notes)
            elements = []
            offset = 0
            for segment, frame_offset in zip(segments, offsets):
                for element in segment.get("elements", []):
                    moved = dict(element)
                    rect = list(element["rect"])
                    rect[1] += frame_offset
                    moved["rect"] = rect
                    elements.append(moved)
            # The stitched page's client area is the first frame's client box grown to the seam
            # bottom: the frame chrome (title bar) appears once, at the top.
            first = segments[0]["client"]
            client = [first[0], 0, first[2], image.height]

        screens.append({
            "key": key,
            "name": entry.get("name") or key,
            "file": target.name,
            "theme": theme,
            "scroll": entry.get("scroll", ""),
            "caption": entry.get("caption", ""),
            "store_facing": bool(entry.get("store_facing", True)),
            "required": bool(entry.get("required", True)),
            "segments": len(segments),
            "client": client,
            "elements": elements,
        })

    (evidence_dir / "screens.json").write_text(
        json.dumps({"screens": screens}, ensure_ascii=False, indent=1), encoding="utf-8")
    removed = []
    # An EMPTY pack must never destroy an existing one (Q-AUDIT-PRUNE-DESTROYS-EVIDENCE): a run
    # whose capture failed produced nothing to replace anything with, and pruning here deleted 67
    # real screenshots in favour of a 4-file shell. Prune only when this pack actually has screens.
    if not keep_others and screens:
        root = repo_root or evidence_dir.parent
        for sibling in sorted(root.iterdir()):
            if sibling.is_dir() and sibling.resolve() != evidence_dir.resolve():
                shutil.rmtree(sibling)
                removed.append(sibling.name)
    elif not keep_others:
        print("PACK_PRUNE_SKIPPED empty pack: existing evidence folders left untouched")

    pack = {key: manifest.get(key) for key in ("sha", "run", "app_commit", "window", "theme_order", "hub", "dataset")}
    pack["screens"] = len(screens)
    # What this pack replaced. The old frames stay reachable in git history and in that run's
    # artifact; the branch itself keeps exactly one folder (M-027).
    pack["replaces"] = removed
    pack["stitch_notes"] = {key: value for key, value in notes.items() if value}
    (evidence_dir / "pack.json").write_text(json.dumps(pack, ensure_ascii=False, indent=1), encoding="utf-8")

    return {"screens": len(screens), "removed": removed, "notes": notes}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Build the M-027 evidence pack")
    parser.add_argument("--raw", required=True, help="raw capture directory written by the driver")
    parser.add_argument("--evidence", required=True, help="docs/evidence/<sha> to write")
    parser.add_argument("--repo-root", default=None, help="repository root (default: parent of --evidence)")
    parser.add_argument("--keep-others", action="store_true", help="do not prune other evidence folders")
    args = parser.parse_args(argv)

    result = build(Path(args.raw), Path(args.evidence),
                   Path(args.repo_root) if args.repo_root else None,
                   keep_others=args.keep_others)
    print("PACK screens=%d pruned=%s" % (result["screens"], ",".join(result["removed"]) or "none"))
    for key, value in result["notes"].items():
        for note in value:
            print("::warning::PACK %s: %s" % (key, note))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
