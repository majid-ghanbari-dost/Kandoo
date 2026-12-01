#!/usr/bin/env python3
"""Build the all-screens design-evidence manifest (M-017 cross-cutting priority, C-PLAT).

Why this exists
---------------
Until now CI rendered exactly one board (Setup) and captured app screens only by name: the
old capture script screenshotted the launch screen ten times and renamed the files. A report
could then say "ten screens captured" while every PNG was byte-identical. M-017 §4.4 lists
this as a blocker: "boards render in CI only for Setup; extend the board render and screenshot
comparison to every screen that is shipped."

This module does the part that can be exact: it enumerates every shipped screen, binds each to
its approved board from the repo's own fidelity tests, renders every board at its own frame
size, and then states per screen whether the app was actually captured for light and dark.

Design rules
------------
- The board list is DERIVED, never hand-typed: shipped pages come from ``src/Kandoo.App/*.xaml``
  that carry a Persian ``Title``, and page -> board pairs come from the xunit fidelity tests
  that already gate those screens (a pair the tests do not assert is not invented here).
- Frame sizes come from ``docs/design/canvas.json``; each board is rendered at its own size,
  because a single fixed window cannot be faithful to both a 1280x760 desktop board and a
  390x844 phone board.
- Missing evidence is reported, never fabricated: ``unavailable_*`` fields and a non-zero exit
  exist so a screen cannot silently drop out of the evidence set.
- Nothing here reads or writes ``docs/design/`` contents; it only reads names and sizes.

Usage
-----
    board_manifest.py screens   --repo . --out artifacts/design-evidence/manifest.json
    board_manifest.py render    --repo . --out artifacts/design-evidence
    board_manifest.py finalize  --repo . --out artifacts/design-evidence/manifest.json
    board_manifest.py verify    --manifest artifacts/design-evidence/manifest.json

``screens``  writes the manifest with board render + app capture marked ``pending``.
``render``   renders every listed board to PNG at its canvas frame size (needs Chromium).
``finalize`` re-reads the PNGs/JPEGs that actually exist on disk and marks each one
             ``captured`` or ``missing``. It never marks anything captured on trust.
``verify``   exits non-zero if any screen or theme lacks evidence, so CI cannot go green on a
             partial set.
"""

from __future__ import annotations

import argparse
import glob
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from screen_boards import NON_BOARD_SCREENS, SCREEN_BOARDS  # noqa: E402

REPO_DESIGN = os.path.join("docs", "design")
APP_DIR = os.path.join("src", "Kandoo.App")
TESTS_GLOB = os.path.join("tests", "Kandoo.App.Tests", "*.cs")

THEMES = ("light", "dark")


def repo_path(root: str, *parts: str) -> str:
    return os.path.join(root, *parts)


def read_text(path: str) -> str:
    with open(path, encoding="utf-8") as handle:
        return handle.read()


# --------------------------------------------------------------------------------------------
# Derivation
# --------------------------------------------------------------------------------------------


def shipped_screens(root: str) -> list[str]:
    """Every shipped page file that carries a Title (a real screen), sorted deterministically."""
    screens = []
    for path in sorted(glob.glob(repo_path(root, APP_DIR, "*.xaml"))):
        name = os.path.basename(path)
        if name == "App.xaml":
            continue
        if re.search(r'Title="[^"]+"', read_text(path)):
            screens.append(name)
    return screens


def screen_titles(root: str) -> dict[str, str]:
    titles = {}
    for path in glob.glob(repo_path(root, APP_DIR, "*.xaml")):
        match = re.search(r'Title="([^"]+)"', read_text(path))
        if match:
            titles[os.path.basename(path)] = match.group(1)
    return titles


def page_board_pairs(root: str) -> dict[str, tuple[list[str], str, str]]:
    """Page -> (boards, provenance, reason) from the curated table in ``screen_boards``.

    The table is checked against the repository: a ``fidelity-test`` row must really be
    asserted by a test, and every named board must exist. A row that cannot be proven is
    downgraded to ``unverified`` rather than trusted, so the manifest cannot claim a pair
    that the repo does not support.
    """
    asserted = _asserted_test_pairs(root)
    resolved: dict[str, tuple[list[str], str, str]] = {}
    for page, (boards, provenance, reason) in SCREEN_BOARDS.items():
        existing = [
            board
            for board in boards
            if os.path.isfile(repo_path(root, REPO_DESIGN, board))
        ]
        missing = [board for board in boards if board not in existing]
        note = reason
        if missing:
            note = f"{reason}; MISSING board file(s): {', '.join(missing)}"
        if provenance == "fidelity-test" and not set(existing) & asserted.get(page, set()):
            provenance = "unverified"
            note = f"{note}; no fidelity test asserts this pair"
        if existing:
            resolved[page] = (existing, provenance, note)
    return resolved


def _asserted_test_pairs(root: str) -> dict[str, set[str]]:
    """Boards a fidelity test lists next to each page file (read from the test literals)."""
    pairs: dict[str, set[str]] = {}
    for path in sorted(glob.glob(repo_path(root, TESTS_GLOB))):
        text = read_text(path)
        for block in re.finditer(
            r'"([A-Za-z0-9\-]+\.dc\.html)"\s*,\s*new\[\]\s*\{([^}]*)\}', text
        ):
            board = block.group(1)
            for page in re.findall(r'"([A-Za-z0-9]+Page\.xaml)"', block.group(2)):
                pairs.setdefault(page, set()).add(board)
    return pairs


def canvas_frames(root: str) -> dict[str, dict]:
    data = json.loads(read_text(repo_path(root, REPO_DESIGN, "canvas.json")))
    frames = {}
    for board, meta in data.get("boards", {}).items():
        frames[board] = {
            "width": meta.get("w"),
            "height": meta.get("h"),
            "page": meta.get("page"),
            "title": meta.get("title"),
        }
    return frames


def sha256_file(path: str) -> str:
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


# --------------------------------------------------------------------------------------------
# Manifest
# --------------------------------------------------------------------------------------------


def build_manifest(root: str, out_dir: str) -> dict:
    titles = screen_titles(root)
    pairs = page_board_pairs(root)
    frames = canvas_frames(root)

    screens = []
    for page in shipped_screens(root):
        boards, provenance, reason = pairs.get(
            page, ([], "none", "no approved board is asserted for this screen")
        )
        entry = {
            "screen": page,
            "title": titles.get(page),
            "boards": [],
            # Every shipped screen is listed, so an unbound one is visible rather than absent.
            "board_mapped": bool(boards),
            "board_provenance": provenance,
            "note": reason,
        }
        if not boards:
            entry["note"] = NON_BOARD_SCREENS.get(page, reason)
        for board in boards:
            frame = frames.get(board, {})
            entry["boards"].append(
                {
                    "board": board,
                    "frame": (
                        {"width": frame.get("width"), "height": frame.get("height")}
                        if frame
                        else None
                    ),
                    "canvas_page": frame.get("page"),
                    "render": {"status": "pending", "file": None, "bytes": None,
                               "sha256": None},
                }
            )
        entry["captures"] = {
            theme: {"status": "pending", "file": None, "bytes": None, "sha256": None}
            for theme in THEMES
        }
        screens.append(entry)

    boards_all = sorted({b["board"] for s in screens for b in s["boards"]})
    return {
        "generated_by": "tools/ci/design-boards/board_manifest.py",
        "purpose": "M-017: CI board rendering and app-screenshot evidence for every shipped screen",
        "commit": os.environ.get("GITHUB_SHA") or _git(root, "rev-parse", "HEAD"),
        "run_id": os.environ.get("GITHUB_RUN_ID"),
        "run_attempt": os.environ.get("GITHUB_RUN_ATTEMPT"),
        "workflow": os.environ.get("GITHUB_WORKFLOW"),
        "ref": os.environ.get("GITHUB_REF"),
        "themes": list(THEMES),
        "screens": screens,
        "boards": boards_all,
        "summary": summarize(screens, boards_all, {}),
        "honesty": (
            "Every shipped screen is listed. A screen without an approved board says so; a "
            "capture that was not taken is 'missing', never 'captured'. The verify step fails "
            "the run when any listed evidence is absent, so 'all screens' is checkable."
        ),
    }


def summarize(screens: list[dict], boards: list[str], renders: dict) -> dict:
    mapped = sum(1 for s in screens if s.get("board_mapped"))
    rendered = sum(1 for b in boards if renders.get(b, {}).get("status") == "captured")
    captured = {
        theme: sum(1 for s in screens if s["captures"][theme].get("status") == "captured")
        for theme in THEMES
    }
    return {
        "screens_total": len(screens),
        "screens_board_mapped": mapped,
        "screens_without_board": len(screens) - mapped,
        "boards_total": len(boards),
        "boards_rendered": rendered,
        "boards_not_rendered": len(boards) - rendered,
        "captures_total": sum(captured.values()),
        "captures_needed": len(screens) * len(THEMES),
        "captures_by_theme": captured,
    }


def finalize(root: str, out_dir: str, manifest_path: str) -> dict:
    manifest = json.loads(read_text(manifest_path))

    renders = {}
    for board in manifest["boards"]:
        path = os.path.join(out_dir, "boards", board + ".png")
        renders[board] = _evidence(path, os.path.relpath(path, root))

    for screen in manifest["screens"]:
        for board_entry in screen["boards"]:
            board_entry["render"] = renders.get(
                board_entry["board"], {"status": "missing", "file": None, "bytes": None,
                                       "sha256": None}
            )
        for theme in manifest["themes"]:
            path = os.path.join(
                out_dir, "screens", f"{_slug(screen['screen'])}-{theme}.png"
            )
            screen["captures"][theme] = _evidence(path, os.path.relpath(path, root))

    manifest["summary"] = summarize(manifest["screens"], manifest["boards"], renders)
    _write_json(manifest_path, manifest)
    return manifest


def _evidence(path: str, relative: str) -> dict:
    if os.path.isfile(path) and os.path.getsize(path) > 0:
        return {
            "status": "captured",
            "file": relative.replace(os.sep, "/"),
            "bytes": os.path.getsize(path),
            "sha256": sha256_file(path),
        }
    return {"status": "missing", "file": None, "bytes": None, "sha256": None}


def _slug(name: str) -> str:
    return re.sub(r"Page\.xaml$", "", name)


def _git(root: str, *args: str) -> str:
    try:
        return subprocess.check_output(
            ["git", *args], cwd=root, text=True, stderr=subprocess.DEVNULL
        ).strip()
    except Exception:  # noqa: BLE001 - provenance must not break the manifest
        return "unknown"


# --------------------------------------------------------------------------------------------
# Rendering
# --------------------------------------------------------------------------------------------


def find_chrome() -> str | None:
    for name in (
        "google-chrome",
        "google-chrome-stable",
        "chromium",
        "chromium-browser",
    ):
        found = shutil.which(name)
        if found:
            return found
    return None


def render_boards(root: str, out_dir: str, manifest_path: str) -> dict:
    manifest = json.loads(read_text(manifest_path))
    board_dir = os.path.join(out_dir, "boards")
    os.makedirs(board_dir, exist_ok=True)

    chrome = find_chrome()
    results = {}
    if chrome is None:
        # Honest failure: no browser means no render. Never write a placeholder PNG.
        for board in manifest["boards"]:
            results[board] = {"status": "missing", "reason": "no chromium on PATH"}
        print("::warning::BOARD_RENDER_SKIPPED no chromium on PATH")
        return results

    support = repo_path(root, "tools", "ci", "design-boards", "support.js")
    staged_support = repo_path(root, REPO_DESIGN, "support.js")
    staged = False
    if os.path.isfile(support) and not os.path.exists(staged_support):
        shutil.copyfile(support, staged_support)
        staged = True

    try:
        for board in manifest["boards"]:
            frame = next(
                (
                    b["frame"]
                    for s in manifest["screens"]
                    for b in s["boards"]
                    if b["board"] == board
                ),
                None,
            )
            width = (frame or {}).get("width") or 1280
            height = (frame or {}).get("height") or 800
            target = os.path.join(board_dir, board + ".png")
            source = repo_path(root, REPO_DESIGN, board)
            if not os.path.isfile(source):
                results[board] = {"status": "missing", "reason": "board file not found"}
                continue
            command = [
                chrome,
                "--headless=new",
                "--no-sandbox",
                "--disable-gpu",
                "--disable-dev-shm-usage",
                "--hide-scrollbars",
                "--force-device-scale-factor=1",
                f"--window-size={width},{height}",
                "--virtual-time-budget=15000",
                f"--screenshot={target}",
                f"file://{os.path.abspath(source)}",
            ]
            completed = subprocess.run(command, capture_output=True, text=True, timeout=180)
            if os.path.isfile(target) and os.path.getsize(target) > 0:
                results[board] = {
                    "status": "captured",
                    "frame": {"width": width, "height": height},
                    "bytes": os.path.getsize(target),
                }
                print(f"BOARD_RENDERED {board} {width}x{height} {os.path.getsize(target)}B")
            else:
                results[board] = {
                    "status": "missing",
                    "reason": (completed.stderr or "screenshot not produced").strip()[:300],
                }
                print(f"::warning::BOARD_RENDER_FAILED {board}")
    finally:
        if staged:
            try:
                os.remove(staged_support)
            except OSError:
                pass
    return results


# --------------------------------------------------------------------------------------------
# Verify
# --------------------------------------------------------------------------------------------


def verify(manifest: dict, scope: str = "all") -> list[str]:
    """Return one line per missing evidence item. Empty list means the set is complete.

    ``scope`` exists because the two halves have different owners and different failure modes:
    - ``boards``  the repo controls these completely (files are checked in), so a missing render
                  is a real regression and must fail the run.
    - ``screens`` the running app controls these, and a CI host cannot navigate it yet. Failing
                  the run on them would leave main permanently red, which teaches people to
                  ignore the gate; they are reported until a navigation hook exists.
    """
    problems = []
    for board in manifest["boards"]:
        entry = next(
            (
                b["render"]
                for s in manifest["screens"]
                for b in s["boards"]
                if b["board"] == board
            ),
            None,
        )
        if not entry or entry.get("status") != "captured":
            problems.append(f"BOARD_NOT_RENDERED {board}")
    if scope == "boards":
        return problems
    for screen in manifest["screens"]:
        if not screen.get("board_mapped"):
            # Not a failure: the screen is listed with its reason. It becomes a failure only
            # if it also has no capture, which the theme loop below reports.
            pass
        for theme in manifest["themes"]:
            capture = screen["captures"].get(theme, {})
            if capture.get("status") != "captured":
                problems.append(f"SCREEN_NOT_CAPTURED {screen['screen']} theme={theme}")
    return problems


def print_report(manifest: dict, problems: list[str], scope: str = "all") -> None:
    summary = manifest["summary"]
    print(
        "DESIGN_EVIDENCE screens={screens_total} mapped={screens_board_mapped} "
        "without_board={screens_without_board} boards={boards_total} "
        "rendered={boards_rendered} captures={captures_total}/{captures_needed}".format(
            **summary
        )
    )
    for screen in manifest["screens"]:
        themes = " ".join(
            f"{theme}={screen['captures'][theme]['status']}" for theme in manifest["themes"]
        )
        boards = ",".join(b["board"] for b in screen["boards"]) or "-"
        print(f"  {screen['screen']:32} boards={boards:28} {themes}")
    if problems:
        print(f"DESIGN_EVIDENCE_PROBLEMS {len(problems)}")
        for problem in problems:
            print(f"  {problem}")
    elif scope == "boards":
        # Worded to exactly what was proved: every board rendered. Screens are NOT claimed.
        print(
            "DESIGN_EVIDENCE_BOARDS_COMPLETE every board in the screen set rendered at its "
            "canvas frame; app-screen captures are reported separately and are not part of "
            "this gate"
        )
    else:
        print("DESIGN_EVIDENCE_COMPLETE every shipped screen has a board render and both themes")


# --------------------------------------------------------------------------------------------
# CLI
# --------------------------------------------------------------------------------------------


def _write_json(path: str, payload: dict) -> None:
    os.makedirs(os.path.dirname(os.path.abspath(path)) or ".", exist_ok=True)
    with open(path, "w", encoding="utf-8") as handle:
        json.dump(payload, handle, ensure_ascii=False, indent=2, sort_keys=False)
        handle.write("\n")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("command", choices=("screens", "render", "finalize", "verify"))
    parser.add_argument("--repo", default=".")
    parser.add_argument("--out", default=None, help="artifact directory (required for screens/render/finalize)")
    parser.add_argument("--manifest", default=None)
    parser.add_argument("--scope", choices=("all", "boards"), default="all")
    args = parser.parse_args(argv)

    root = os.path.abspath(args.repo)
    if args.command != "verify" and not args.out:
        parser.error("--out is required for screens/render/finalize")
    manifest_path = args.manifest or (
        os.path.join(args.out, "manifest.json")
        if args.command != "screens"
        else args.out
    )
    out_dir = (
        args.out
        if args.command != "screens"
        else os.path.dirname(os.path.abspath(args.out))
    )

    if args.command == "screens":
        manifest = build_manifest(root, out_dir)
        _write_json(manifest_path, manifest)
        print(
            f"DESIGN_MANIFEST screens={len(manifest['screens'])} "
            f"boards={len(manifest['boards'])} -> {manifest_path}"
        )
        return 0

    if args.command == "render":
        render_boards(root, out_dir, manifest_path)
        return 0

    if args.command == "finalize":
        manifest = finalize(root, out_dir, manifest_path)
        # Report against the disk, not against hope: a finalize over an empty directory must
        # say so (an earlier version printed COMPLETE here, which is the exact false claim
        # this manifest exists to prevent).
        print_report(manifest, verify(manifest, args.scope), args.scope)
        return 0

    manifest = json.loads(read_text(manifest_path))
    problems = verify(manifest, args.scope)
    print_report(manifest, problems, args.scope)
    if args.scope == "boards":
        # Still print the screen coverage, so a passing boards gate cannot be mistaken for
        # complete evidence.
        print(
            f"DESIGN_EVIDENCE_SCREENS {manifest['summary']['captures_total']}"
            f"/{manifest['summary']['captures_needed']} captured (reported, not gated)"
        )
    return 1 if problems else 0


if __name__ == "__main__":
    raise SystemExit(main())
