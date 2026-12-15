"""Quick QA: window-band clear% and sample mid-pane alphas."""
from __future__ import annotations

from pathlib import Path

from PIL import Image

OUT = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "Art" / "Dollhouse"
stems = [
    "one_bedroom_condo_6x1",
    "mid_condo_8x1",
    "loft_condo_8x1",
    "upper_condo_8x1",
    "family_condo_8x1",
    "corner_condo_8x1",
    "penthouse_8x1",
]
for stem in stems:
    p = OUT / f"{stem}.png"
    im = Image.open(p).convert("RGBA")
    w, h = im.size
    px = im.load()
    y0, y1 = int(h * 0.12), int(h * 0.48)
    clear = total = 0
    for y in range(y0, y1):
        for x in range(w):
            total += 1
            if px[x, y][3] < 20:
                clear += 1
    # Sample a few columns in the living/window zone (center-right)
    samples = []
    for x in (int(w * 0.55), int(w * 0.65), int(w * 0.75)):
        for y in (int(h * 0.25), int(h * 0.35)):
            r, g, b, a = px[x, y]
            samples.append(f"({x},{y})=a{a}")
    print(f"{stem}: {w}x{h} window-band clear%={100*clear/max(1,total):.1f}  {', '.join(samples)}")
