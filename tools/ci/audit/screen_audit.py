#!/usr/bin/env python3
"""M-027 §2 — pixel-sampled screen audit gate.

Reads the pack written by scripts/Capture-AuditScreens.ps1 (screens.json + the PNGs), measures the
rendered pixels of every recorded text element, and fails the build when a frame cannot be read.

Design rules that keep the result honest:
  * nothing is measured from a colour constant: every number comes from the captured PNG;
  * a screen with no recorded elements is a FAILURE, not a pass (an audit that measured nothing
    must never be green);
  * the number of screens and elements measured is printed in the INDEX, so a shrinking capture
    pack is visible.

See README.md for the check list and the CLI.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

try:  # Pillow is installed by the CI step; fail loudly rather than silently skipping checks.
    from PIL import Image
except ImportError as exc:  # pragma: no cover - exercised only on a broken runner
    sys.stderr.write("screen_audit: Pillow is required (pip install pillow): %s\n" % exc)
    raise SystemExit(2)

BODY_MIN = 4.5          # WCAG 2.1 §1.4.3, normal text
LARGE_MIN = 3.0         # §1.4.11 / large text and control boundaries
LARGE_TEXT_PX = 24.0    # 18 pt ~= 24 px at 96 dpi
PERCEPTIBLE = 1.02      # below this two colours cannot be told apart at all
NEAR_WHITE = 0.86       # relative luminance above this is "white-ish"
NEAR_BLACK = 0.055      # below this is "near-black"
INVERTED_AREA_FRACTION = 0.012   # a box covering >1.2% of the client area is a visible slab, not a hairline
INVERTED_MIN_PX = 2500


# --------------------------------------------------------------------------------------- colours
def _srgb_to_linear(channel: int) -> float:
    c = channel / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def luminance(rgb: tuple[int, int, int]) -> float:
    r, g, b = (_srgb_to_linear(c) for c in rgb[:3])
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast_ratio(fg: tuple[int, int, int], bg: tuple[int, int, int]) -> float:
    a, b = luminance(fg), luminance(bg)
    hi, lo = max(a, b), min(a, b)
    return (hi + 0.05) / (lo + 0.05)


def _hex_to_rgb(value: str) -> tuple[int, int, int]:
    value = value.strip().lstrip("#")
    return (int(value[0:2], 16), int(value[2:4], 16), int(value[4:6], 16))


def palette_report(pairs: list[tuple[str, str, str]]) -> list[dict]:
    """Contrast of declared (foreground, background) pairs, for a human sanity check.

    This is NOT a gate: a palette pair says what the XAML asks for, and the point of the pixel
    measurement is that the rendered frame can disagree with it. It is printed in the INDEX so the
    two numbers can be compared side by side when a screen fails.
    """
    rows = []
    for name, fg, bg in pairs:
        ratio = contrast_ratio(_hex_to_rgb(fg), _hex_to_rgb(bg))
        rows.append({"name": name, "fg": fg, "bg": bg, "ratio": round(ratio, 2),
                     "bar": BODY_MIN, "ok": ratio >= BODY_MIN})
    return rows


def _bucket(rgb: tuple[int, int, int]) -> tuple[int, int, int]:
    """Grouping key for a colour, 16 levels per channel, so anti-aliasing does not split a surface.

    The key is only used for counting; the representative colour of a bucket is the mean of the
    exact pixels in it, so pure white stays 255,255,255 and a measured ratio is never skewed by
    the bucketing itself.
    """
    return tuple((c // 16) for c in rgb[:3])  # type: ignore[return-value]


def _pixels(image: "Image.Image") -> "list[tuple[int, int, int]]":
    """The image's pixels as RGB triples, read from the raw buffer.

    `Image.getdata()` is deprecated in Pillow 13 and removed in 14; every measurement in this file
    runs per capture, so reading the buffer once (and slicing it) is both future-proof and faster.
    """
    data = image.tobytes()
    return [tuple(data[offset:offset + 3]) for offset in range(0, len(data), 3)]  # type: ignore[misc]


class _Surfaces:
    """Colour histogram of one crop: bucket -> (count, sum of channels)."""

    def __init__(self) -> None:
        self._data: dict[tuple[int, int, int], list[int]] = {}
        self.count = 0

    def add(self, rgb: tuple[int, int, int]) -> None:
        key = _bucket(rgb)
        slot = self._data.get(key)
        if slot is None:
            self._data[key] = [1, rgb[0], rgb[1], rgb[2]]
        else:
            slot[0] += 1
            slot[1] += rgb[0]
            slot[2] += rgb[1]
            slot[3] += rgb[2]
        self.count += 1

    def surfaces(self) -> list[tuple[int, tuple[int, int, int]]]:
        """(count, mean colour) per bucket, largest first."""
        out = []
        for count, r, g, b in self._data.values():
            out.append((count, (r // count, g // count, b // count)))
        out.sort(key=lambda item: item[0], reverse=True)
        return out


# -------------------------------------------------------------------------------------- geometry
@dataclass
class Rect:
    x: int
    y: int
    w: int
    h: int

    @property
    def right(self) -> int:
        return self.x + self.w

    @property
    def bottom(self) -> int:
        return self.y + self.h

    def area(self) -> int:
        return max(0, self.w) * max(0, self.h)

    def clamp(self, box: Rect) -> "Rect":
        x = max(self.x, box.x)
        y = max(self.y, box.y)
        right = min(self.right, box.right)
        bottom = min(self.bottom, box.bottom)
        return Rect(x, y, max(0, right - x), max(0, bottom - y))


@dataclass
class Element:
    name: str
    kind: str                 # text | icon | image | control
    rect: Rect
    client: Rect              # the window's client rect, in the same coordinate space
    font_px: float | None = None
    visible: bool = True


@dataclass
class Screen:
    name: str
    file: str
    theme: str                # light | dark
    scroll: str = ""          # "" = top, "end" = scrolled to its end
    caption: str = ""
    store_facing: bool = True
    elements: list[Element] = field(default_factory=list)


# ----------------------------------------------------------------------------------- pixel reading
def measure_element(img: "Image.Image", element: Element) -> dict:
    """Return the rendered contrast of one element, sampled from its own pixels.

    The reading is the element's *core* colour against the surface that dominates its rectangle:
    anti-aliased edge pixels are always blends toward the background, so the worst pixel would
    report a halo rather than the glyph. A core surface must cover at least four pixels (0.2 % of
    a small crop) to count as ink; below that the element is treated as not rendering text.
    """
    crop_box = element.rect.clamp(element.client)
    if crop_box.area() == 0:
        return {"measured": False, "reason": "outside the client area"}

    crop = img.crop((crop_box.x, crop_box.y, crop_box.right, crop_box.bottom)).convert("RGB")
    histogram = _Surfaces()
    for px in _pixels(crop):
        histogram.add(px)
    if histogram.count == 0:
        return {"measured": False, "reason": "empty crop"}

    surfaces = histogram.surfaces()
    background_count, background = surfaces[0]
    is_large = element.font_px is not None and element.font_px >= LARGE_TEXT_PX
    bar = LARGE_MIN if (is_large or element.kind in {"icon", "control"}) else BODY_MIN

    # Any surface that differs perceptibly from the background is a candidate ink colour.
    candidates = [(count, colour, contrast_ratio(colour, background))
                  for count, colour in surfaces[1:]
                  if contrast_ratio(colour, background) >= PERCEPTIBLE]
    if not candidates:
        return {
            "measured": True,
            "background": background,
            "ratio": 1.0,
            "bar": bar,
            "ink_pixels": 0,
            "ink_share": 0.0,
            "background_share": background_count / histogram.count,
            "blank": True,
        }

    # The core of the glyph: the highest-contrast surface with real coverage. If nothing reaches
    # that coverage (a hairline stroke), fall back to the single most contrasting pixel colour.
    min_pixels = max(4, int(histogram.count * 0.002))
    covered = [c for c in candidates if c[0] >= min_pixels] or candidates
    ink_count, ink, ratio = max(covered, key=lambda c: c[2])

    return {
        "measured": True,
        "background": background,
        "ink": ink,
        "ratio": ratio,
        "bar": bar,
        "ink_pixels": ink_count,
        "ink_share": ink_count / histogram.count,
        "background_share": background_count / histogram.count,
        "blank": False,
    }


def find_inverted_slabs(img: "Image.Image", screen: Screen) -> list[dict]:
    """Large near-white slab on a dark page (or near-black on a light page)."""
    spans = []
    for element in screen.elements:
        box = element.rect.clamp(element.client)
        if box.w < 24 or box.h < 24:
            continue  # hairlines and icon strokes are not slabs
        if box.area() < max(INVERTED_MIN_PX, int(screen_client_area(screen) * INVERTED_AREA_FRACTION)):
            continue
        crop = img.crop((box.x, box.y, box.right, box.bottom)).convert("RGB")
        histogram = _Surfaces()
        for px in _pixels(crop):
            histogram.add(px)
        if histogram.count == 0:
            continue
        count, colour = histogram.surfaces()[0]
        # Only a surface that actually dominates the element counts: a dark card with a small
        # light chip is not the defect we are hunting, but a box filled light on a dark page is.
        if count / histogram.count < 0.6:
            continue
        lum = luminance(colour)
        if screen.theme == "dark" and lum >= NEAR_WHITE:
            spans.append({"element": element.name, "lum": round(lum, 3),
                          "rect": [box.x, box.y, box.w, box.h], "kind": "near-white on dark"})
        elif screen.theme == "light" and lum <= NEAR_BLACK:
            spans.append({"element": element.name, "lum": round(lum, 3),
                          "rect": [box.x, box.y, box.w, box.h], "kind": "near-black on light"})
    return spans


def screen_client_area(screen: Screen) -> int:
    if not screen.elements:
        return 0
    client = screen.elements[0].client
    return client.area()


# ------------------------------------------------------------------------------------- text checks
# Raw technical text a store user must never see (M-025 §4, M-027 §2). Persian copy is excluded by
# construction: every pattern below is Latin/digit based.
TECHNICAL_PATTERNS = [
    (re.compile(r"\blocalhost\b", re.I), "raw host name localhost"),
    (re.compile(r"\b127\.0\.0\.1\b"), "loopback IP"),
    (re.compile(r"https?://", re.I), "raw URL"),
    (re.compile(r"\b(?:actively refused|connection refused|no connection could be made)\b", re.I),
     "raw socket error text"),
    (re.compile(r"\b(?:Exception|NullReference|TaskCanceled|HttpRequestException|InvalidOperationException)\b"),
     "exception type name"),
    (re.compile(r"\b(?:Hub|API|HTTP|JSON|SQL|TCP|URL|ERR_[A-Z_]+)\b"), "English technical token"),
    (re.compile(r":\s*\d{2,5}\b"), "port number"),
    (re.compile(r"\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b", re.I), "GUID"),
    (re.compile(r"\b(?:token|session|bearer)\b\s*[:=]", re.I), "token assignment"),
    (re.compile(r"\b[0-9a-f]{32,}\b", re.I), "opaque token string"),
    (re.compile(r"\b(?:at |caused by|stack trace|see inner)\b", re.I), "stack-trace fragment"),
]
# Words that are legitimate in Persian store copy but look Latin-technical to a naive regex.
TECHNICAL_ALLOWLIST = {"kandoo", "sms", "qr", "ok"}


def technical_hits(texts: list[str]) -> list[dict]:
    hits = []
    for text in texts:
        if not text:
            continue
        for pattern, label in TECHNICAL_PATTERNS:
            for match in pattern.finditer(text):
                if match.group(0).strip().lower() in TECHNICAL_ALLOWLIST:
                    continue
                hits.append({"text": text, "match": match.group(0), "why": label})
    return hits


# ---------------------------------------------------------------------------------------- the gate
def load_screens(path: Path) -> list[Screen]:
    raw = json.loads(path.read_text(encoding="utf-8"))
    screens: list[Screen] = []
    for item in raw.get("screens", []):
        elements = []
        for el in item.get("elements", []):
            r = el["rect"]
            c = item["client"]
            elements.append(Element(
                name=el.get("name", ""),
                kind=el.get("kind", "text"),
                rect=Rect(int(r[0]), int(r[1]), int(r[2]), int(r[3])),
                client=Rect(int(c[0]), int(c[1]), int(c[2]), int(c[3])),
                font_px=el.get("font_px"),
                visible=bool(el.get("visible", True)),
            ))
        screens.append(Screen(
            name=item["name"],
            file=item["file"],
            theme=item.get("theme", "light"),
            scroll=item.get("scroll", ""),
            caption=item.get("caption", ""),
            store_facing=bool(item.get("store_facing", True)),
            elements=elements,
        ))
    return screens


def audit(screens: list[Screen], root: Path, allow: dict[str, set[str]] | None = None) -> dict:
    allow = allow or {}
    results = []
    if not screens:
        # An empty pack must FAIL, not pass vacuously. This actually happened: the capture lane
        # produced no frames, every check had nothing to iterate over, and the INDEX read "PASS"
        # with 0 screens — a build-failing gate that is green precisely when the evidence is absent.
        results.append({
            "screen": "(pack)", "file": "(none)", "theme": "-", "scroll": "", "caption": "",
            "checks": {}, "warnings": [],
            "failures": [{"check": "empty-pack",
                          "detail": "no screens in the pack — nothing was captured, so nothing was checked"}],
        })
        return {"ok": False, "screens": results, "failed_screens": ["(pack)"],
                "totals": {"screens": 0, "elements": 0, "measured": 0, "contrast_failures": 0,
                           "blank_text": 0, "clipped": 0, "inverted": 0, "technical": 0}}
    totals = {"screens": len(screens), "elements": 0, "measured": 0,
              "contrast_failures": 0, "blank_text": 0, "clipped": 0,
              "inverted": 0, "technical": 0}

    for screen in screens:
        allowed = allow.get(screen.name, set())
        entry = {"screen": screen.name, "file": screen.file, "theme": screen.theme,
                 "scroll": screen.scroll, "caption": screen.caption,
                 "failures": [], "warnings": [], "checks": {}}

        png = root / screen.file
        if not png.exists():
            entry["failures"].append({"check": "missing", "detail": f"capture {screen.file} not found"})
            results.append(entry)
            continue
        if not screen.elements:
            entry["failures"].append({
                "check": "measured-nothing",
                "detail": "no UI elements recorded for this screen — the audit cannot be green on an empty set",
            })
            results.append(entry)
            continue

        img = Image.open(png).convert("RGB")
        measured = 0
        worst_ratio = None
        clipped = []
        blanks = []

        for element in screen.elements:
            if not element.visible:
                continue
            totals["elements"] += 1
            box = element.rect
            client = element.client
            # geometry: an element that leaves the client area is clipped by definition
            if box.w > 0 and box.h > 0:
                outside = box.x < client.x or box.y < client.y or box.right > client.right or box.bottom > client.bottom
                # a rectangle whose bottom edge lands exactly on the client bottom is cut by the frame
                cut_by_frame = box.bottom >= client.bottom - 1 and box.h > 8
                if outside or cut_by_frame:
                    clipped.append({"element": element.name, "rect": [box.x, box.y, box.w, box.h],
                                    "client": [client.x, client.y, client.w, client.h],
                                    "why": "outside the client area" if outside else "cut by the frame bottom"})

            if element.kind not in {"text", "icon"}:
                continue
            reading = measure_element(img, element)
            if not reading.get("measured"):
                continue
            measured += 1
            totals["measured"] += 1
            ratio = reading["ratio"]
            if worst_ratio is None or ratio < worst_ratio[1]:
                worst_ratio = (element.name, ratio)
            if reading["blank"] and element.kind == "text":
                blanks.append({"element": element.name, "rect": [box.x, box.y, box.w, box.h],
                               "why": "no ink distinguishable from the background"})
            elif ratio < reading["bar"]:
                totals["contrast_failures"] += 1
                entry["failures"].append({
                    "check": "contrast",
                    "detail": f"{element.name}: {ratio:.2f}:1 (bar {reading['bar']}:1, "
                              f"bg {reading['background']}, ink {reading.get('ink')})",
                })

        if clipped:
            totals["clipped"] += len(clipped)
            entry["failures"].append({"check": "clipped",
                                      "detail": f"{len(clipped)} element(s) clipped",
                                      "items": clipped[:12]})
        if blanks:
            totals["blank_text"] += len(blanks)
            entry["failures"].append({"check": "glyphs",
                                      "detail": f"{len(blanks)} text element(s) rendered as an empty box",
                                      "items": blanks[:12]})

        slabs = find_inverted_slabs(img, screen)
        if slabs:
            totals["inverted"] += len(slabs)
            entry["failures"].append({"check": "inverted", "detail": f"{len(slabs)} slab(s) on {screen.theme}",
                                      "items": slabs[:12]})

        if screen.store_facing:
            texts = [e.name for e in screen.elements if e.kind == "text" and e.visible]
            hits = technical_hits(texts)
            if hits:
                totals["technical"] += len(hits)
                entry["failures"].append({"check": "technical", "detail": f"{len(hits)} technical string(s)",
                                          "items": hits[:12]})

        entry["checks"] = {"elements": len(screen.elements), "measured": measured,
                           "worst_contrast": (round(worst_ratio[1], 2) if worst_ratio else None),
                           "worst_element": (worst_ratio[0] if worst_ratio else None)}
        if entry["failures"]:
            downgrade = {f["check"] for f in entry["failures"]} <= allowed
            if downgrade:
                entry["warnings"] = entry["failures"]
                entry["failures"] = []
        results.append(entry)

    failed = [r for r in results if r["failures"]]
    return {"totals": totals, "screens": results, "ok": not failed,
            "failed_screens": [r["screen"] for r in failed]}


# ----------------------------------------------------------------------------------------- INDEX
def render_index(report: dict, meta: dict, palette: list[dict] | None = None) -> str:
    lines = []
    lines.append("# Screen audit pack — %s" % (meta.get("sha", "unknown")))
    lines.append("")
    lines.append("Generated by `scripts/Capture-AuditScreens.ps1` + `tools/ci/audit/screen_audit.py` "
                 "(M-027 §1/§2). Every number below was sampled from the rendered pixels of the PNG "
                 "in this folder, not from a colour constant.")
    lines.append("")
    lines.append("| field | value |")
    lines.append("|---|---|")
    for key in ("sha", "run", "app_commit", "window", "theme_order", "hub", "dataset"):
        if meta.get(key):
            lines.append("| %s | `%s` |" % (key, meta[key]))
    totals = report["totals"]
    lines.append("| screens | %d |" % totals["screens"])
    lines.append("| text/icon elements measured | %d |" % totals["measured"])
    lines.append("| **gate** | **%s** |" % ("PASS" if report["ok"] else "FAIL"))
    if meta.get("replaces"):
        lines.append("")
        lines.append("Replaced folder(s): %s — still readable in git history and in that run's "
                     "`kandoo-screen-audit-pack` artifact. `docs/evidence/` keeps one folder only."
                     % ", ".join("`%s`" % name for name in meta["replaces"]))
    lines.append("")
    lines.append("## Checks (a failure fails the build)")
    lines.append("")
    lines.append("| check | rule | failures |")
    lines.append("|---|---|---|")
    lines.append("| `contrast` | every measured text element ≥ 4.5:1 (≥ 3.0:1 for large text/icons) against its own rendered background | %d |" % totals["contrast_failures"])
    lines.append("| `glyphs` | a visible text element with no ink distinguishable from its background | %d |" % totals["blank_text"])
    lines.append("| `clipped` | an element outside its window's client area or cut by the frame edge | %d |" % totals["clipped"])
    lines.append("| `inverted` | a large near-white slab on a dark screen, or near-black slab on a light screen | %d |" % totals["inverted"])
    lines.append("| `technical` | raw exception text, English technical token, URL, port, GUID or token on a store-facing screen | %d |" % totals["technical"])
    lines.append("")
    lines.append("## Screens")
    lines.append("")
    lines.append("| file | screen | theme | view | elements | measured | worst contrast | gate |")
    lines.append("|---|---|---|---|---|---|---|---|")
    for entry in report["screens"]:
        checks = entry.get("checks", {})
        worst = checks.get("worst_contrast")
        worst_cell = "—" if worst is None else "%.2f:1%s" % (
            worst, "" if worst >= BODY_MIN else " ⚠")
        gate = "FAIL" if entry["failures"] else ("warn" if entry.get("warnings") else "pass")
        lines.append("| `%s` | %s | %s | %s | %s | %s | %s | **%s** |" % (
            entry["file"], entry["caption"] or entry["screen"], entry["theme"],
            entry["scroll"] or "top", checks.get("elements", 0), checks.get("measured", 0),
            worst_cell, gate))
    lines.append("")
    if palette:
        lines.append("## Declared theme colours (cross-check, not a gate)")
        lines.append("")
        lines.append("The gate above measures pixels. These are the colours the XAML declares, so a"
                     " disagreement between the two is visible in one place. Values are read from"
                     " `src/Kandoo.App/Resources/DesignTokens.xaml` (the resource dictionary the"
                     " pages and the sidebar actually bind their brushes to).")
        lines.append("")
        lines.append("| pair | foreground | background | ratio | bar | declared |")
        lines.append("|---|---|---|---|---|---|")
        for row in palette:
            lines.append("| %s | `%s` | `%s` | %.2f:1 | %.1f:1 | %s |" % (
                row["name"], row["fg"], row["bg"], row["ratio"], row["bar"], "ok" if row["ok"] else "**FAIL**"))
        lines.append("")
    problems = [e for e in report["screens"] if e["failures"] or e.get("warnings")]
    if problems:
        lines.append("## Findings")
        lines.append("")
        for entry in problems:
            for item in entry["failures"]:
                lines.append("- **FAIL** `%s` — `%s`: %s" % (entry["file"], item["check"], item["detail"]))
                for sub in item.get("items", [])[:6]:
                    lines.append("  - `%s`" % json.dumps(sub, ensure_ascii=False))
            for item in entry.get("warnings", []):
                lines.append("- warn `%s` — `%s`: %s (allowed for this screen)" % (entry["file"], item["check"], item["detail"]))
        lines.append("")
    else:
        lines.append("No findings: every captured screen passed every check.")
        lines.append("")
    return "\n".join(lines) + "\n"


# ------------------------------------------------------------------------------------------- CLI
def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="M-027 §2 pixel-sampled screen audit")
    parser.add_argument("--screens", required=True, help="screens.json written by the capture script")
    parser.add_argument("--out", required=True, help="INDEX.md to write into the evidence folder")
    parser.add_argument("--json", dest="json_out", default=None, help="machine-readable audit report")
    parser.add_argument("--allow", action="append", default=[],
                        help="SCREEN:check[,check] — downgrade these checks to warnings for one screen")
    parser.add_argument("--palette", default=None,
                        help="pack.json holding the declared theme colours, cross-checked in the INDEX")
    args = parser.parse_args(argv)

    screens_path = Path(args.screens).resolve()
    root = screens_path.parent
    screens = load_screens(screens_path)

    allow: dict[str, set[str]] = {}
    for spec in args.allow:
        screen, _, checks = spec.partition(":")
        allow.setdefault(screen, set()).update(c.strip() for c in checks.split(",") if c.strip())

    meta_path = root / "pack.json"
    meta = json.loads(meta_path.read_text(encoding="utf-8")) if meta_path.exists() else {}
    report = audit(screens, root, allow)
    palette = []
    if args.palette:
        palette = palette_report([(p["name"], p["fg"], p["bg"])
                                  for p in json.loads(Path(args.palette).read_text(encoding="utf-8"))])

    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(render_index(report, meta, palette), encoding="utf-8")
    if args.json_out:
        Path(args.json_out).write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")

    t = report["totals"]
    print("AUDIT screens=%d elements=%d measured=%d ok=%s" % (
        t["screens"], t["elements"], t["measured"], report["ok"]))
    for entry in report["screens"]:
        for item in entry["failures"]:
            print("::error::AUDIT_%s %s :: %s" % (item["check"].upper(), entry["file"], item["detail"]))
    if not report["ok"]:
        print("AUDIT_FAILED " + ",".join(report["failed_screens"]))
        return 1
    print("AUDIT_OK")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
