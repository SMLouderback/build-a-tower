from __future__ import annotations

import argparse
import json
import math
import re
import sys
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

from PIL import Image

from install_google_office_face import (
    _is_ibeam_rgb,
    is_hot_magenta_key,
    split_ibeam_frame,
)

PPU = 128
ROOT = Path(__file__).resolve().parents[1]
ART_DIR = ROOT / "Assets/Resources/Art/Dollhouse"
ROOMS_DIR = ROOT / "Assets/Resources/Rooms"
DOLLHOUSE_ART_CS = ROOT / "Assets/Scripts/Rendering/RoomDollhouseArt.cs"
ATRIUM_MID_STEM = "atrium_8x3_mid"
TROPHY_TYPE_ID = "service_trophy_room"
TROPHY_STEM = "trophy_room_6x1"

_LEAF_LINE_RE = re.compile(r'\["([^"]+)"\] = "([^"]+)"')
_ROOM_ID_RE = re.compile(r"^  id: (.+)$", re.M)
_ROOM_SIZE_RE = re.compile(r"size: \{x: (\d+), y: (\d+)\}")
_ROOM_COST_RE = re.compile(r"buildCost: (\d+)")
_ROOM_OCC_RE = re.compile(r"maxOccupants: (\d+)")
_STEM_WH_RE = re.compile(r"(\d+)x(\d+)$")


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
    if _is_ibeam_rgb(r, g, b, 255):
        return False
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


def choose_width(base_rounded: int, v2_rounded: int | None) -> int:
    if v2_rounded is None:
        return base_rounded
    return max(base_rounded, v2_rounded)


def parse_leaf_by_type_id(cs_text: str) -> dict[str, str]:
    leaves = {m.group(1): m.group(2) for m in _LEAF_LINE_RE.finditer(cs_text)}
    leaves.setdefault(TROPHY_TYPE_ID, TROPHY_STEM)
    return leaves


def load_room_catalog() -> dict[str, dict]:
    catalog: dict[str, dict] = {}
    for path in sorted(ROOMS_DIR.glob("*.asset")):
        text = path.read_text(encoding="utf-8")
        id_m = _ROOM_ID_RE.search(text)
        size_m = _ROOM_SIZE_RE.search(text)
        cost_m = _ROOM_COST_RE.search(text)
        occ_m = _ROOM_OCC_RE.search(text)
        if not all((id_m, size_m, cost_m, occ_m)):
            continue
        type_id = id_m.group(1).strip()
        catalog[type_id] = {
            "oldWidth": int(size_m.group(1)),
            "height": int(size_m.group(2)),
            "oldCost": int(cost_m.group(1)),
            "oldOccupants": int(occ_m.group(1)),
        }
    return catalog


def _ext_png_path(stem: str) -> Path:
    return ART_DIR / f"{stem}_ext.png"


def measure_stem_ext(stem: str, current_width: int) -> dict | None:
    path = _ext_png_path(stem)
    if not path.is_file():
        return None
    with Image.open(path) as im:
        return measure_skin(im, current_width)


def stretch_ratio(new_width: int, span_pxs: list[int]) -> float:
    if len(span_pxs) < 2:
        return 1.0
    narrow = min(span_pxs)
    wide = max(span_pxs)
    if narrow >= wide:
        return 1.0
    return new_width * PPU / narrow


def new_stem_from(old_stem: str, new_width: int, height: int) -> str:
    if _STEM_WH_RE.search(old_stem):
        return _STEM_WH_RE.sub(f"{new_width}x{height}", old_stem)
    return old_stem


def build_table_row(
    type_id: str,
    stem: str,
    room: dict,
    extra_stems: list[str] | None = None,
) -> dict:
    old_w = room["oldWidth"]
    height = room["height"]
    base_m = measure_stem_ext(stem, old_w)
    if base_m is None:
        raise FileNotFoundError(_ext_png_path(stem))

    v2_stem = f"{stem}_v2"
    v2_m = measure_stem_ext(v2_stem, old_w)

    extra_ms: list[dict] = []
    for extra in extra_stems or []:
        em = measure_stem_ext(extra, old_w)
        if em is not None:
            extra_ms.append(em)

    base_rounded = base_m["rounded_width"]
    v2_rounded = v2_m["rounded_width"] if v2_m else None
    rounded_candidates = [base_rounded]
    if v2_rounded is not None:
        rounded_candidates.append(v2_rounded)
    for em in extra_ms:
        rounded_candidates.append(em["rounded_width"])
    new_w = max(rounded_candidates)
    new_w = max(1, min(new_w, old_w))

    span_pxs = [base_m["span_px"]]
    if v2_m:
        span_pxs.append(v2_m["span_px"])
    for em in extra_ms:
        span_pxs.append(em["span_px"])

    return {
        "typeId": type_id,
        "oldWidth": old_w,
        "height": height,
        "baseSpanPx": base_m["span_px"],
        "v2SpanPx": v2_m["span_px"] if v2_m else None,
        "baseRounded": base_rounded,
        "v2Rounded": v2_rounded,
        "newWidth": new_w,
        "oldCost": room["oldCost"],
        "newCost": scale_cost(room["oldCost"], new_w, old_w),
        "oldOccupants": room["oldOccupants"],
        "newOccupants": scale_occupants(room["oldOccupants"], new_w, old_w),
        "stretchRatio": round(stretch_ratio(new_w, span_pxs), 6),
        "oldStem": stem,
        "newStem": new_stem_from(stem, new_w, height),
    }


def build_measurement_table() -> list[dict]:
    leaves = parse_leaf_by_type_id(DOLLHOUSE_ART_CS.read_text(encoding="utf-8"))
    rooms = load_room_catalog()
    rows: list[dict] = []
    for type_id in sorted(leaves):
        stem = leaves[type_id]
        if type_id not in rooms:
            raise KeyError(f"No RoomTypeSO for mapped type {type_id!r}")
        extras = [ATRIUM_MID_STEM] if type_id == "leisure_atrium" else None
        rows.append(build_table_row(type_id, stem, rooms[type_id], extra_stems=extras))
    return rows


def write_table(path: Path, rows: list[dict]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(rows, indent=2) + "\n", encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Measure dollhouse room footprints.")
    parser.add_argument(
        "--write",
        metavar="PATH",
        help="Write measurement table JSON to PATH",
    )
    args = parser.parse_args(argv)
    if not args.write:
        parser.print_help()
        return 1
    out = Path(args.write)
    rows = build_measurement_table()
    write_table(out, rows)
    temp_out = ROOT / "Temp/dollhouse-footprint-table.json"
    if out.resolve() != temp_out.resolve():
        write_table(temp_out, rows)
    print(f"Wrote {len(rows)} rows to {out}", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())