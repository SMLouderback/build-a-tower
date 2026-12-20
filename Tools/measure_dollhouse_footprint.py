from __future__ import annotations

import math
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

from PIL import Image

from install_google_office_face import (
    is_hot_magenta_key,
    split_ibeam_frame,
)

PPU = 128
ROOT = Path(__file__).resolve().parents[1]


def _opaque_pixels(im: Image.Image, x: int) -> list[tuple[int, int, int]]:
    px = im.load()
    h = im.size[1]
    out = []
    for y in range(h):
        r, g, b, a = px[x, y]
        if a < 20 or is_hot_magenta_key(r, g, b, a):
            continue
        out.append((r, g, b))
    return out


def is_empty_brown_slab_column(im: Image.Image, x: int) -> bool:
    rgba = im.convert("RGBA")
    h = rgba.size[1]
    samples = _opaque_pixels(rgba, x)
    if len(samples) < 0.90 * h:
        return False
    rs = sorted(p[0] for p in samples)
    gs = sorted(p[1] for p in samples)
    bs = sorted(p[2] for p in samples)
    mid = len(samples) // 2
    med = (rs[mid], gs[mid], bs[mid])
    near = 0
    acc = 0.0
    for r, g, b in samples:
        dist = ((r - med[0]) ** 2 + (g - med[1]) ** 2 + (b - med[2]) ** 2) ** 0.5
        if dist <= 18:
            near += 1
        acc += (r - med[0]) ** 2 + (g - med[1]) ** 2 + (b - med[2]) ** 2
    px = rgba.load()
    edges = 0
    for y in range(h - 1):
        r, g, b, a = px[x, y]
        if a < 20 or is_hot_magenta_key(r, g, b, a):
            continue
        r2, g2, b2, a2 = px[x, y + 1]
        if a2 < 20 or is_hot_magenta_key(r2, g2, b2, a2):
            continue
        if abs(r - r2) + abs(g - g2) + abs(b - b2) > 40:
            edges += 1
    if near < 0.85 * len(samples):
        return False
    if acc / len(samples) >= 400:
        return False
    if edges > h * 0.08:
        return False
    r, g, b = med
    warm = r >= g >= b and (r - b) >= 12
    mx, mn = max(med), min(med)
    beige = (mx - mn) <= 18 and 90 <= ((r + g + b) / 3) <= 190
    return warm or beige


def ceil_cells(span_px: int) -> int:
    return max(1, int(math.ceil(span_px / float(PPU))))


def _round_half_up(value: float) -> int:
    return int(Decimal(str(value)).quantize(Decimal("1"), rounding=ROUND_HALF_UP))


def scale_cost(old: int, new_w: int, old_w: int) -> int:
    if new_w == old_w:
        return old
    return _round_half_up(old * new_w / old_w)


def scale_occupants(old: int, new_w: int, old_w: int) -> int:
    if old <= 0:
        return 0
    if new_w == old_w:
        return old
    return max(1, _round_half_up(old * new_w / old_w))


def measure_skin(im: Image.Image, current_width: int) -> dict:
    rgba = im.convert("RGBA")
    w, h = rgba.size
    left = 0
    while left < w and is_empty_brown_slab_column(rgba, left):
        left += 1
    right = w - 1
    while right > left and is_empty_brown_slab_column(rgba, right):
        right -= 1
    trimmed = left > 0 or right < w - 1
    if not trimmed:
        return {
            "span_px": w,
            "rounded_width": current_width,
            "trimmed": False,
            "left": 0,
            "right": w - 1,
        }
    crop = rgba.crop((left, 0, right + 1, h))
    half, _info = split_ibeam_frame(crop)
    # Live leaves are already half-beam. Only keep the split when a full beam remains.
    use = half if half.size[0] < crop.size[0] - 2 else crop
    span = use.size[0]
    rounded = min(current_width, ceil_cells(span))
    return {
        "span_px": span,
        "rounded_width": max(1, rounded),
        "trimmed": True,
        "left": left,
        "right": right,
    }