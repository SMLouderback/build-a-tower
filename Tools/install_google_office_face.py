"""Place an authored dollhouse face PNG into Resources leaves.

Authoring rules (do not violate):
  - Prefer real PNG alpha: transparent outside the I-beam frame + transparent window glass.
  - If a chroma key is required, use ONLY hot magenta #FF00FF for voids — never black,
    and never paint furniture/beams/steel with #FF00FF.
  - Never black-key after the fact (dark wood / I-beams get punched out).
  - Generate at the target aspect (cells:1) when possible so fit does not stretch.

Geometry only after load:
  1) optional magenta→alpha (hot key only)
  2) trim transparent pad
  3) split outer I-beams at midline
  4) size to exact cells×128 without stretch:
       - too wide  → crop sides, then scale
       - too tall (narrow AR) → scale to height + pad sides (never crop-zoom;
         crop-zoom ate I-beams and blew up furniture on wide condo footprints)
  5) guarantee outer half I-beam frame on the final leaf

Usage:
  python install_google_office_face.py --stem mid_condo_9x1 --cells 9 --src PATH.png
  python install_google_office_face.py --stem mid_condo_9x1_v2 --cells 9 --src PATH.png --no-magenta-key
"""
from __future__ import annotations

import argparse
import re
import shutil
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources" / "Art" / "Dollhouse"
BASELINE = ROOT / "Temp" / "plate-baseline-google"
PPU = 128

# Hot plate key — matches RoomDollhouseArt / generator pink glass.
MAGENTA_KEY = (255, 0, 255, 0)
# Fallback structural steel if source edges have no measurable beam.
DEFAULT_BEAM_RGBA = (56, 58, 62, 255)


def is_hot_magenta_key(r: int, g: int, b: int, a: int = 255) -> bool:
    """True only for chroma voids — not mauve walls or dark furniture."""
    if a < 8:
        return True
    if g > 48:
        return False
    if r >= 200 and b >= 200 and g <= 40:
        return True
    if r >= 190 and b >= 140 and g <= 60 and r >= g + 100 and b >= g + 70:
        return True
    return False


def key_magenta_to_alpha(im: Image.Image) -> Image.Image:
    """Convert authored #FF00FF (and hot pink glass) to alpha — never touch black."""
    rgba = im.convert("RGBA")
    px = rgba.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if is_hot_magenta_key(r, g, b, a):
                px[x, y] = MAGENTA_KEY
    return rgba


def _is_ibeam_rgb(r: int, g: int, b: int, a: int) -> bool:
    """Structural steel / I-beam (neutral grey), not beige plaster or wood."""
    if a < 20:
        return False
    mx, mn = max(r, g, b), min(r, g, b)
    if mx > 170:
        return False
    if (mx - mn) > 22:
        return False
    if abs(r - g) > 12 or abs(g - b) > 12 or abs(r - b) > 16:
        return False
    # Warm plaster / wood / green slats — not steel.
    if r >= g + 8 and r >= b + 8 and mn >= 90:
        return False
    if g >= r + 8 and g >= b + 4:
        return False
    if r >= b + 12 and g >= b + 8 and mx <= 130:
        return False
    return True


def _is_interior_rgb(r: int, g: int, b: int, a: int) -> bool:
    """Room fill past the beam: plaster, wood, furniture (not steel)."""
    if a < 20:
        return False
    if _is_ibeam_rgb(r, g, b, a):
        return False
    mx = max(r, g, b)
    return mx >= 150 or (r >= 160 and g >= 140) or (mx >= 120 and r >= g + 6)


def _is_warm_panel_rgb(r: int, g: int, b: int, a: int) -> bool:
    """Dark wood / brown furniture mistaken for steel on luxury plates."""
    if a < 20:
        return False
    mx, mn = max(r, g, b), min(r, g, b)
    if mx > 160 or mx < 25:
        return False
    return r >= b + 10 and g >= b + 4 and (r + g) >= 2 * b + 12


def crop_transparent_pad(
    im: Image.Image, alpha_thresh: int = 20, min_opaque_frac: float = 0.12
) -> Image.Image:
    """Trim clear margins; interior punched windows stay intact."""
    rgba = im.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()

    def row_frac(y: int) -> float:
        return sum(1 for x in range(w) if px[x, y][3] > alpha_thresh) / max(1, w)

    def col_frac(x: int) -> float:
        return sum(1 for y in range(h) if px[x, y][3] > alpha_thresh) / max(1, h)

    miny = 0
    while miny < h and row_frac(miny) < min_opaque_frac:
        miny += 1
    maxy = h - 1
    while maxy > miny and row_frac(maxy) < min_opaque_frac:
        maxy -= 1
    minx = 0
    while minx < w and col_frac(minx) < min_opaque_frac:
        minx += 1
    maxx = w - 1
    while maxx > minx and col_frac(maxx) < min_opaque_frac:
        maxx -= 1
    if maxx <= minx or maxy <= miny:
        return rgba
    return rgba.crop((minx, miny, maxx + 1, maxy + 1))


def measure_ibeam_thickness(
    im: Image.Image, edge: str, max_depth: int | None = None
) -> int:
    """Pixels of I-beam inward from an edge before interior dominates."""
    rgba = im.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()
    if edge in ("left", "right"):
        limit = min(max_depth or 20, w // 4, 20)

        def sample(i: int) -> tuple[float, float, float]:
            x = i if edge == "left" else w - 1 - i
            beam = warm = interior = 0
            for y in range(h):
                p = px[x, y]
                if _is_ibeam_rgb(*p):
                    beam += 1
                elif _is_warm_panel_rgb(*p):
                    warm += 1
                elif _is_interior_rgb(*p):
                    interior += 1
            n = max(1, h)
            return beam / n, warm / n, interior / n

    else:
        limit = min(max_depth or 24, h // 3, 24)

        def sample(i: int) -> tuple[float, float, float]:
            y = i if edge == "top" else h - 1 - i
            beam = warm = interior = 0
            for x in range(w):
                p = px[x, y]
                if _is_ibeam_rgb(*p):
                    beam += 1
                elif _is_warm_panel_rgb(*p):
                    warm += 1
                elif _is_interior_rgb(*p):
                    interior += 1
            n = max(1, w)
            return beam / n, warm / n, interior / n

    depth = 0
    weak = 0
    while depth < limit:
        bf, wf, iff = sample(depth)
        # Past the flange once plaster/furniture or wood paneling takes over.
        if depth > 0 and (iff >= 0.30 or wf >= 0.35):
            break
        # Allow one silver highlight column inside the I-beam (bf dip).
        if depth > 0 and bf < 0.50 and wf < 0.20 and iff < 0.15:
            weak += 1
            if weak >= 2:
                break
        else:
            weak = 0
        if depth == 0 and bf < 0.35:
            break
        depth += 1
    return depth


def split_ibeam_frame(im: Image.Image) -> tuple[Image.Image, dict[str, int]]:
    """Crop to the midline of each outer I-beam so neighbors form a full beam."""
    rgba = im.convert("RGBA")
    w, h = rgba.size
    left = measure_ibeam_thickness(rgba, "left")
    right = measure_ibeam_thickness(rgba, "right")
    top = measure_ibeam_thickness(rgba, "top")
    bot = measure_ibeam_thickness(rgba, "bottom")

    # Keep the inner half of each beam (outer half is supplied by the neighbor).
    inl = left // 2
    inr = right // 2
    intop = top // 2
    inbot = bot // 2

    # Safety: never eat more than ~18% of a dimension.
    inl = min(inl, w // 6)
    inr = min(inr, w // 6)
    intop = min(intop, h // 6)
    inbot = min(inbot, h // 6)

    info = {
        "left_beam": left,
        "right_beam": right,
        "top_beam": top,
        "bot_beam": bot,
        "inset_l": inl,
        "inset_r": inr,
        "inset_t": intop,
        "inset_b": inbot,
    }
    if inl + inr + intop + inbot == 0:
        return rgba, info
    if inl + inr >= w - 8 or intop + inbot >= h - 8:
        return rgba, info
    return rgba.crop((inl, intop, w - inr, h - inbot)), info


def _sample_beam_rgba(im: Image.Image) -> tuple[int, int, int, int]:
    """Average near-edge I-beam color; fallback to default steel."""
    rgba = im.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()
    samples: list[tuple[int, int, int]] = []
    for edge in ("left", "right", "top", "bottom"):
        depth = measure_ibeam_thickness(rgba, edge)
        if depth < 1:
            continue
        for i in range(depth):
            if edge == "left":
                xs, ys = [i], range(h)
            elif edge == "right":
                xs, ys = [w - 1 - i], range(h)
            elif edge == "top":
                xs, ys = range(w), [i]
            else:
                xs, ys = range(w), [h - 1 - i]
            for x in xs:
                for y in ys:
                    r, g, b, a = px[x, y]
                    if a > 200 and _is_ibeam_rgb(r, g, b, a):
                        samples.append((r, g, b))
    if not samples:
        return DEFAULT_BEAM_RGBA
    n = len(samples)
    return (
        sum(s[0] for s in samples) // n,
        sum(s[1] for s in samples) // n,
        sum(s[2] for s in samples) // n,
        255,
    )


def _fill_column(px, x: int, h: int, col: list[tuple[int, int, int, int]]) -> None:
    for y in range(h):
        px[x, y] = col[y]


def _content_edge_column(
    im: Image.Image, from_left: bool
) -> list[tuple[int, int, int, int]]:
    """Interior wall column (past the side beam) used to extend side gutters."""
    rgba = im.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()
    beam = measure_ibeam_thickness(rgba, "left" if from_left else "right")
    start = beam + 2 if from_left else w - 3 - beam
    start = max(0, min(w - 1, start))
    trials = (
        range(start, min(w, start + 24))
        if from_left
        else range(start, max(-1, start - 24), -1)
    )
    best_x = start
    best_score = -1.0
    for trial in trials:
        opaque = beam_frac = interior_frac = 0
        for y in range(h):
            r, g, b, a = px[trial, y]
            if a <= 200:
                continue
            opaque += 1
            if _is_ibeam_rgb(r, g, b, a):
                beam_frac += 1
            elif _is_interior_rgb(r, g, b, a) or _is_warm_panel_rgb(r, g, b, a):
                interior_frac += 1
        if opaque < h * 0.75:
            continue
        # Prefer plaster/wood columns; reject leftover steel flanges.
        score = (interior_frac - 2.0 * beam_frac) / max(1, opaque)
        if score > best_score:
            best_score = score
            best_x = trial
            if score >= 0.45:
                break
    return [px[best_x, y] for y in range(h)]


def _paint_side_gutter(
    canvas: Image.Image,
    x0: int,
    x1: int,
    edge_col: list[tuple[int, int, int, int]],
    beam: tuple[int, int, int, int],
) -> None:
    """Fill a side pad as a quiet bay: wall from edge sample, steel floor/ceiling bands."""
    if x1 <= x0:
        return
    w, h = canvas.size
    px = canvas.load()
    floor_h = max(6, h // 10)
    ceil_h = max(6, h // 12)
    for x in range(x0, x1):
        for y in range(h):
            if y < ceil_h or y >= h - floor_h:
                px[x, y] = beam
            else:
                px[x, y] = edge_col[y]


def ensure_half_ibeam_frame(
    im: Image.Image, half: int | None = None
) -> Image.Image:
    """Paint outer half I-beams so shared seams match office/hotel leaves."""
    rgba = im.convert("RGBA")
    w, h = rgba.size
    if half is None:
        half = max(4, min(8, h // 16))
    beam = _sample_beam_rgba(rgba)
    px = rgba.load()
    for y in range(h):
        for x in range(half):
            px[x, y] = beam
            px[w - 1 - x, y] = beam
    for x in range(w):
        for y in range(half):
            px[x, y] = beam
            px[x, h - 1 - y] = beam
    return rgba


def fit_cells(im: Image.Image, cells_w: int, cells_h: int = 1) -> Image.Image:
    """Size to cells×PPU without axis stretch or vertical crop-zoom."""
    tw = cells_w * PPU
    th = cells_h * PPU
    rgba = im.convert("RGBA")
    if rgba.size == (tw, th):
        return ensure_half_ibeam_frame(rgba)
    w, h = rgba.size
    if w < 1 or h < 1:
        return ensure_half_ibeam_frame(
            rgba.resize((tw, th), Image.Resampling.LANCZOS)
        )
    target_ar = tw / th
    src_ar = w / h
    if src_ar > target_ar * 1.01:
        # Too wide — crop sides, then scale (keeps height beams).
        new_w = max(1, int(round(h * target_ar)))
        x0 = max(0, (w - new_w) // 2)
        rgba = rgba.crop((x0, 0, min(w, x0 + new_w), h))
        return ensure_half_ibeam_frame(
            rgba.resize((tw, th), Image.Resampling.LANCZOS)
        )
    if src_ar < target_ar / 1.01:
        # Too narrow for footprint — scale to full height, pad sides.
        # Never crop top/bottom: that zoomed furniture and erased I-beams.
        scale = th / float(h)
        nw = max(1, int(round(w * scale)))
        nh = th
        if nw > tw:
            # Height-fit still wider than target — crop sides after scale.
            scaled = rgba.resize((nw, nh), Image.Resampling.LANCZOS)
            x0 = (nw - tw) // 2
            return ensure_half_ibeam_frame(scaled.crop((x0, 0, x0 + tw, th)))
        scaled = rgba.resize((nw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
        x0 = (tw - nw) // 2
        beam = _sample_beam_rgba(scaled)
        left_col = _content_edge_column(scaled, from_left=True)
        right_col = _content_edge_column(scaled, from_left=False)
        _paint_side_gutter(canvas, 0, x0, left_col, beam)
        _paint_side_gutter(canvas, x0 + nw, tw, right_col, beam)
        canvas.paste(scaled, (x0, 0), scaled)
        return ensure_half_ibeam_frame(canvas)
    return ensure_half_ibeam_frame(
        rgba.resize((tw, th), Image.Resampling.LANCZOS)
    )


def place(stem: str, src: Path, cells_w: int, key_magenta: bool = True) -> None:
    if not src.exists():
        raise SystemExit(f"missing source: {src}")

    BASELINE.mkdir(parents=True, exist_ok=True)
    im = Image.open(src).convert("RGBA")
    if key_magenta:
        im = key_magenta_to_alpha(im)
    clear0 = sum(1 for p in im.getdata() if p[3] < 20)
    print(f"src {src.name} {im.size} clear%={100 * clear0 / (im.size[0] * im.size[1]):.1f}")

    trimmed = crop_transparent_pad(im)
    split, info = split_ibeam_frame(trimmed)
    print(
        f"  trim {trimmed.size} → half-beam {split.size} "
        f"(beams LRTB={info['left_beam']},{info['right_beam']},"
        f"{info['top_beam']},{info['bot_beam']} "
        f"insets={info['inset_l']},{info['inset_r']},"
        f"{info['inset_t']},{info['inset_b']})"
    )

    fitted = fit_cells(split, cells_w, 1)
    clear1 = sum(1 for p in fitted.getdata() if p[3] < 20)
    print(
        f"  fitted {fitted.size} (cells {cells_w}x1) "
        f"clear%={100 * clear1 / (fitted.size[0] * fitted.size[1]):.1f}"
    )

    for kind in ("ext", "L", "R", "int"):
        leaf = f"{stem}_{kind}"
        png = OUT / f"{leaf}.png"
        if png.exists():
            shutil.copy2(png, BASELINE / f"{leaf}.png")
        fitted.save(png, format="PNG")
        (OUT / f"{leaf}.bytes").write_bytes(png.read_bytes())
        print(f"  wrote {leaf}")

    legacy = OUT / f"{stem}.png"
    fitted.save(legacy, format="PNG")
    (OUT / f"{stem}.bytes").write_bytes(legacy.read_bytes())
    print(f"  mirrored legacy {stem}")


def cells_from_stem(stem: str) -> int:
    m = re.search(r"(\d+)x(\d+)$", stem)
    return int(m.group(1)) if m else 0


def main() -> None:
    ap = argparse.ArgumentParser(
        description="Half-beam crop + cells×128 fit; keep authored alpha."
    )
    ap.add_argument("--stem", required=True)
    ap.add_argument("--src", required=True, type=Path)
    ap.add_argument("--cells", type=int, default=None)
    ap.add_argument(
        "--no-magenta-key",
        action="store_true",
        help="Skip #FF00FF→alpha (source already has correct transparency).",
    )
    args = ap.parse_args()
    cells = args.cells or cells_from_stem(args.stem)
    if cells < 1:
        raise SystemExit("could not infer --cells from stem; pass --cells N")
    place(args.stem, args.src, cells, key_magenta=not args.no_magenta_key)


if __name__ == "__main__":
    main()
