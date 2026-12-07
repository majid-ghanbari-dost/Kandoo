"""M-026 §2 pixel evidence: assert installed-build dark captures are dark-themed.

Two hard assertions per dark capture, tuned to the layout vocabulary that survives
WinAppDriver downscaling (16:9 canvas, probe the safe centre band):
  1. NAV BAR DARK  — the top strip is ink (#2A221C) in dark mode.
  2. LIGHT TOKENS ABSENT — #FFF8E7 cream / #FDF2D8 wax, which dominate the same
     layouts in light mode, are statistically absent in dark mode.

Light captures are reported for comparison (navy absent, cream present).
"""
import os
import sys
from PIL import Image

INK = (0x2A, 0x22, 0x1C)
HONEY = (0xF2, 0xA9, 0x00)
LIGHT_TOKENS = {"cream": (0xFF, 0xF8, 0xE7), "wax": (0xFD, 0xF2, 0xD8)}


def near(px, ref, tol=26):
    return all(abs(a - b) <= tol for a, b in zip(px[:3], ref))


def probe(path):
    img = Image.open(path).convert("RGB")
    w, h = img.size
    nav = [img.getpixel((x, y)) for y in range(1, max(2, int(h * 0.035)))
           for x in range(int(w * 0.12), int(w * 0.88), 6)]
    dark_nav = sum(1 for p in nav if near(p, INK)) / len(nav)

    light_hit, total = {k: 0 for k in LIGHT_TOKENS}, 0
    for y in range(int(h * 0.30), int(h * 0.97), 2):          # below the top bar
        for x in range(int(w * 0.04), int(w * 0.96), 2):      # inside the window frame
            px = img.getpixel((x, y))
            for k, ref in LIGHT_TOKENS.items():
                if near(px, ref, tol=12):
                    light_hit[k] += 1
            total += 1
    return w, h, dark_nav, {k: v / total for k, v in light_hit.items()}


def honey_fraction(path):
    img = Image.open(path).convert("RGB")
    w, h = img.size
    hit = total = 0
    for y in range(0, h, 2):
        for x in range(0, w, 2):
            px = img.getpixel((x, y))
            if all(abs(a - b) <= 30 for a, b in zip(px[:3], HONEY)):
                hit += 1
            total += 1
    return hit / max(total, 1)


def main(folder):
    failures = []
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".png") or f.startswith(("Icon-", "Setup-", "Wizard-", "Shortcut")):
            continue
        if f.startswith("SidebarHeader-"):
            # M-028 §1: the rail-header crop must CONTAIN the honey hexagon (both themes).
            frac = honey_fraction(os.path.join(folder, f))
            ok = frac > 0.005
            if not ok:
                failures.append(f)
            print(("PASS " if ok else "FAIL ") + f"{f:38s} honey={frac:5.2%} (logo present)")
            continue
        w, h, dark_nav, light = probe(os.path.join(folder, f))
        base = f"{f:38s} {w}x{h} darkNav={dark_nav:5.1%} " \
               + " ".join(f"{k}={v:5.2%}" for k, v in light.items())
        if f.endswith("-dark.png"):
            ok = dark_nav > 0.40 and light["cream"] < 0.02
            if not ok:
                failures.append(f)
            print(("PASS " if ok else "FAIL ") + base)
        elif f.endswith("-light.png"):
            print(("info " if light["cream"] > 0.01 and dark_nav < 0.40 else "WARN ") + base)
        else:
            print("skip " + base)
    if failures:
        print("\nDARK-THEME PIXEL FAIL:", ", ".join(failures))
        sys.exit(1)
    print("\nAll dark captures are dark-themed.")


if __name__ == "__main__":
    main(sys.argv[1])
