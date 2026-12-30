"""Preprocess Google condo strips, then place via the locked dollhouse placer.

Adapted from the user's room processor:
  1) trim exterior pad outside the steel frame
  2) key cool/neutral + near-black window panes to alpha (window band only)
  3) place with install_google_office_face (aspect-correct fit — no stretch)

Usage:
  python process_google_rooms.py
  python process_google_rooms.py --input DIR --place
  python process_google_rooms.py --input DIR --dry-run

Drop sources named one_bedroom.* / mid.* / loft.* / … into Tools/raw_rooms/
(or pass --input). Outputs staged PNGs under Tools/raw_rooms/_staged/ then places.
"""
from __future__ import annotations

import argparse
from pathlib import Path

from PIL import Image

import install_google_office_face as ig

ROOT = Path(__file__).resolve().parent
DEFAULT_INPUT = ROOT / "raw_rooms"
STAGED = DEFAULT_INPUT / "_staged"

# Short keys → (stem, cells)
ROOM_SPECS: dict[str, tuple[str, int]] = {
    # Cell widths match Google strip AR (~1024×128 ⇒ 8×1). Wider footprints
    # forced pad-zoom; rooms now size to the art instead.
    # one_bedroom Google strip is letterboxed (~687 opaque on 1024) ⇒ ~6×1 content AR
    "one_bedroom": ("one_bedroom_condo_6x1", 6),
    "mid": ("mid_condo_8x1", 8),
    "loft": ("loft_condo_8x1", 8),
    "upper": ("upper_condo_8x1", 8),
    "family": ("family_condo_8x1", 8),
    "corner": ("corner_condo_8x1", 8),
    "penthouse": ("penthouse_8x1", 8),
}


def crop_outer_margin(img: Image.Image) -> Image.Image:
    """Trim pad outside the dark steel outer frame (PIL-only)."""
    rgb = img.convert("RGB")
    w, h = rgb.size
    px = rgb.load()

    def is_steel(x: int, y: int) -> bool:
        r, g, b = px[x, y]
        lum = 0.299 * r + 0.587 * g + 0.114 * b
        return lum < 75 and abs(r - g) < 28 and abs(g - b) < 28

    col_hits = [0] * w
    row_hits = [0] * h
    for y in range(h):
        for x in range(w):
            if is_steel(x, y):
                col_hits[x] += 1
                row_hits[y] += 1

    col_thresh = max(1, int(h * 0.15))
    row_thresh = max(1, int(w * 0.15))
    valid_cols = [x for x in range(w) if col_hits[x] > col_thresh]
    valid_rows = [y for y in range(h) if row_hits[y] > row_thresh]
    if not valid_cols or not valid_rows:
        return img.convert("RGBA")
    left, right = valid_cols[0], valid_cols[-1] + 1
    top, bottom = valid_rows[0], valid_rows[-1] + 1
    return img.convert("RGBA").crop((left, top, right, bottom))


def make_windows_transparent(img: Image.Image) -> Image.Image:
    """Key cool/desaturated + near-black glass in the upper wall band.

    Seeds at strong glass / mullion-adjacent panes, then flood-fills into
    similar candidates so pane centers clear without punching warm plaster.
    """
    rgba = img.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()
    y0 = max(1, int(h * 0.10))
    y1 = min(h - 1, int(h * 0.52))

    def is_mullion(r: int, g: int, b: int, a: int) -> bool:
        if a < 200:
            return False
        mx, mn = max(r, g, b), min(r, g, b)
        return mx <= 75 and (mx - mn) <= 22

    def glass_score(r: int, g: int, b: int, a: int) -> int:
        """0 = not glass; 1 = soft candidate; 2 = strong seed."""
        if a < 200:
            return 0
        if is_mullion(r, g, b, a):
            return 0
        mx, mn = max(r, g, b), min(r, g, b)
        lum = 0.299 * r + 0.587 * g + 0.114 * b
        sat = mx - mn
        # Warm wood / plaster — never glass.
        if r >= g + 18 and r >= b + 18 and sat >= 28:
            return 0
        if mx <= 48 and sat <= 18:
            return 2
        if mx <= 78 and sat <= 14 and lum < 75:
            return 2
        if 80 < lum < 220 and sat < 32 and b >= r - 4:
            return 2 if sat < 22 else 1
        if mx <= 95 and sat <= 18 and lum < 90 and b >= r - 8:
            return 1
        return 0

    def near_mullion(x: int, y: int) -> bool:
        for dx, dy in (
            (-2, 0),
            (2, 0),
            (0, -2),
            (0, 2),
            (-1, 0),
            (1, 0),
            (-3, 0),
            (3, 0),
        ):
            nx, ny = x + dx, y + dy
            if 0 <= nx < w and 0 <= ny < h and is_mullion(*px[nx, ny]):
                return True
        return False

    seeds: list[tuple[int, int]] = []
    for y in range(y0, y1):
        for x in range(w):
            score = glass_score(*px[x, y])
            if score == 0:
                continue
            if score >= 2 or near_mullion(x, y):
                seeds.append((x, y))

    stack = list(seeds)
    seen = set(seeds)
    while stack:
        x, y = stack.pop()
        if glass_score(*px[x, y]) == 0:
            continue
        px[x, y] = (0, 0, 0, 0)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if not (0 <= nx < w and y0 <= ny < y1) or (nx, ny) in seen:
                continue
            if glass_score(*px[nx, ny]) == 0:
                continue
            seen.add((nx, ny))
            stack.append((nx, ny))
    return rgba


def find_source(input_dir: Path, key: str) -> Path | None:
    for ext in (".png", ".jpg", ".jpeg", ".webp"):
        p = input_dir / f"{key}{ext}"
        if p.exists():
            return p
    matches = sorted(input_dir.glob(f"{key}.*"))
    return matches[0] if matches else None


def preprocess(src: Path) -> Image.Image:
    img = Image.open(src).convert("RGBA")
    img = crop_outer_margin(img)
    img = make_windows_transparent(img)
    return img


def main() -> None:
    ap = argparse.ArgumentParser(description="Preprocess + place Google condo rooms.")
    ap.add_argument("--input", type=Path, default=DEFAULT_INPUT)
    ap.add_argument("--staged", type=Path, default=STAGED)
    ap.add_argument("--place", action="store_true", help="Run placer after preprocess.")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument(
        "--stretch",
        action="store_true",
        help="Force Lanczos stretch to cells×128 (not recommended).",
    )
    args = ap.parse_args()
    args.input.mkdir(parents=True, exist_ok=True)
    args.staged.mkdir(parents=True, exist_ok=True)

    for key, (stem, cells) in ROOM_SPECS.items():
        src = find_source(args.input, key)
        if src is None:
            print(f"[SKIP] Missing '{key}.*' in {args.input}")
            continue
        tw, th = cells * ig.PPU, ig.PPU
        print(f"[PRE] {src.name} -> {stem} ({tw}x{th})")
        if args.dry_run:
            continue
        img = preprocess(src)
        if args.stretch:
            img = img.resize((tw, th), Image.Resampling.LANCZOS)
            out = args.staged / f"{stem}.png"
            img.save(out, "PNG")
            print(f"  staged (stretch) {out}")
            if args.place:
                ig.place(stem, out, cells, key_magenta=False)
        else:
            # Stage preprocessed RGBA; placer does half-beam + aspect-correct fit.
            out = args.staged / f"{stem}_pre.png"
            img.save(out, "PNG")
            print(f"  staged {out.name} {img.size}")
            if args.place:
                ig.place(stem, out, cells, key_magenta=False)


if __name__ == "__main__":
    main()
