from __future__ import annotations

import argparse
import json
import shutil
import sys
from pathlib import Path

from PIL import Image

from install_google_office_face import ensure_half_ibeam_frame, split_ibeam_frame
from measure_dollhouse_footprint import measure_skin, new_stem_from

PPU = 128
ROOT = Path(__file__).resolve().parents[1]
ART_DIR = ROOT / "Assets/Resources/Art/Dollhouse"
DEFAULT_TABLE = ROOT / "Tools/dollhouse-footprint-table.json"
FACE_SUFFIXES = ("", "_ext", "_L", "_R", "_int")


def bake_leaf(im: Image.Image, new_width: int, height: int) -> Image.Image:
    rgba = im.convert("RGBA")
    current_width = max(1, rgba.size[0] // PPU)
    info = measure_skin(rgba, current_width)
    target_h = height * PPU
    target_w = new_width * PPU
    if not info["trimmed"] and rgba.size == (target_w, target_h):
        return rgba
    if info["trimmed"]:
        crop = rgba.crop((info["left"], 0, info["right"] + 1, rgba.size[1]))
        half, _info = split_ibeam_frame(crop)
        use = half if half.size[0] < crop.size[0] - 2 else crop
    else:
        use = rgba
    scale = target_h / float(use.size[1])
    fitted_w = max(1, int(round(use.size[0] * scale)))
    fitted = use.resize((fitted_w, target_h), Image.Resampling.LANCZOS)
    if fitted_w != target_w:
        fitted = fitted.resize((target_w, target_h), Image.Resampling.LANCZOS)
    return ensure_half_ibeam_frame(fitted)


def _leaf_name(stem: str, suffix: str) -> str:
    return stem if suffix == "" else f"{stem}{suffix}"


def _skin_stems(old_stem: str) -> list[str]:
    stems = [old_stem]
    v2 = f"{old_stem}_v2"
    if (ART_DIR / f"{v2}_ext.png").is_file():
        stems.append(v2)
    return stems


def _new_skin_stem(old_skin: str, old_stem: str, new_stem: str) -> str:
    if old_skin == old_stem:
        return new_stem
    return f"{new_stem}_v2"


def _write_baked(png_path: Path, im: Image.Image) -> None:
    im.save(png_path)
    png_path.with_suffix(".bytes").write_bytes(png_path.read_bytes())


def _copy_meta_if_renaming(old_leaf: str, new_leaf: str) -> None:
    if old_leaf == new_leaf:
        return
    for ext in (".png.meta", ".bytes.meta"):
        src = ART_DIR / f"{old_leaf}{ext}"
        dst = ART_DIR / f"{new_leaf}{ext}"
        if src.is_file() and not dst.is_file():
            shutil.copy2(src, dst)


def _delete_leaf(old_leaf: str) -> None:
    for ext in (".png", ".bytes", ".png.meta", ".bytes.meta"):
        path = ART_DIR / f"{old_leaf}{ext}"
        if path.is_file():
            path.unlink()


def bake_room_row(row: dict) -> None:
    new_w = int(row["newWidth"])
    height = int(row["height"])
    old_stem = row["oldStem"]
    new_stem = row.get("newStem") or new_stem_from(old_stem, new_w, height)

    for old_skin in _skin_stems(old_stem):
        new_skin = _new_skin_stem(old_skin, old_stem, new_stem)
        for suffix in FACE_SUFFIXES:
            old_leaf = _leaf_name(old_skin, suffix)
            old_png = ART_DIR / f"{old_leaf}.png"
            if not old_png.is_file():
                continue
            new_leaf = _leaf_name(new_skin, suffix)
            new_png = ART_DIR / f"{new_leaf}.png"
            with Image.open(old_png) as im:
                baked = bake_leaf(im, new_w, height)
            new_png.parent.mkdir(parents=True, exist_ok=True)
            _write_baked(new_png, baked)
            _copy_meta_if_renaming(old_leaf, new_leaf)

    if new_stem != old_stem:
        for old_skin in _skin_stems(old_stem):
            for suffix in FACE_SUFFIXES:
                _delete_leaf(_leaf_name(old_skin, suffix))


def load_table(path: Path) -> list[dict]:
    return json.loads(path.read_text(encoding="utf-8"))


def bake_all(rows: list[dict]) -> int:
    count = 0
    for row in rows:
        bake_room_row(row)
        count += 1
    return count


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Bake dollhouse face leaves to measured room widths."
    )
    parser.add_argument(
        "--table",
        type=Path,
        default=DEFAULT_TABLE,
        help="Measurement table JSON (default: Tools/dollhouse-footprint-table.json)",
    )
    args = parser.parse_args(argv)
    if not args.table.is_file():
        print(f"Table not found: {args.table}", file=sys.stderr)
        return 1
    rows = load_table(args.table)
    n = bake_all(rows)
    print(f"Baked {n} room rows from {args.table}", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())