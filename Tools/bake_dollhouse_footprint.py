from __future__ import annotations

import argparse
import json
import shutil
import sys
from pathlib import Path

from PIL import Image

from install_google_office_face import ensure_half_ibeam_frame, split_ibeam_frame
from measure_dollhouse_footprint import ATRIUM_MID_STEM, measure_skin, new_stem_from

PPU = 128
ROOT = Path(__file__).resolve().parents[1]
ART_DIR = ROOT / "Assets/Resources/Art/Dollhouse"
DEFAULT_TABLE = ROOT / "Tools/dollhouse-footprint-table.json"
FACE_SUFFIXES = ("", "_ext", "_L", "_R", "_int")


def _use_half_beam_crop(crop: Image.Image) -> Image.Image:
    """Trim only when a full outer beam remains; live baked leaves are already half-beam."""
    half, _info = split_ibeam_frame(crop)
    return half if half.size[0] < crop.size[0] - 2 else crop


def bake_leaf(im: Image.Image, new_width: int, height: int) -> Image.Image:
    rgba = im.convert("RGBA")
    target_h = height * PPU
    target_w = new_width * PPU
    current_width = max(1, rgba.size[0] // PPU)
    info = measure_skin(rgba, current_width)
    if not info["trimmed"] and rgba.size == (target_w, target_h):
        return rgba
    if info["trimmed"]:
        crop = rgba.crop((info["left"], 0, info["right"] + 1, rgba.size[1]))
        use = _use_half_beam_crop(crop)
    else:
        use = rgba
    if use.size == (target_w, target_h):
        return use.convert("RGBA")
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


def _rgba_equals(a: Image.Image, b: Image.Image) -> bool:
    ra, rb = a.convert("RGBA"), b.convert("RGBA")
    return ra.size == rb.size and ra.tobytes() == rb.tobytes()


def _matches_disk(png_path: Path, im: Image.Image) -> bool:
    if not png_path.is_file():
        return False
    with Image.open(png_path) as existing:
        return _rgba_equals(im, existing)


def _write_baked(png_path: Path, im: Image.Image, source: Image.Image | None = None) -> str:
    """Write leaf art when baked pixels differ from source and existing file."""
    src = source.convert("RGBA") if source is not None else None
    if src is not None and _rgba_equals(im, src):
        return "skipped"
    if _matches_disk(png_path, im):
        return "skipped"
    im.save(png_path)
    png_path.with_suffix(".bytes").write_bytes(png_path.read_bytes())
    return "rewrote"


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


def atrium_mid_stem(width: int, height: int) -> str:
    return f"atrium_{width}x{height}_mid"


def bake_stem_faces(
    old_stem: str,
    new_stem: str,
    new_w: int,
    height: int,
) -> tuple[list[str], list[str]]:
    """Bake all face leaves for one logical stem. Returns (rewrote, skipped) leaf names."""
    rewrote: list[str] = []
    skipped: list[str] = []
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
                src_rgba = im.convert("RGBA")
                baked = bake_leaf(im, new_w, height)
            new_png.parent.mkdir(parents=True, exist_ok=True)
            action = _write_baked(new_png, baked, src_rgba)
            (rewrote if action == "rewrote" else skipped).append(new_leaf)
            _copy_meta_if_renaming(old_leaf, new_leaf)

    if new_stem != old_stem:
        for old_skin in _skin_stems(old_stem):
            for suffix in FACE_SUFFIXES:
                _delete_leaf(_leaf_name(old_skin, suffix))
    return rewrote, skipped


def bake_room_row(row: dict) -> tuple[list[str], list[str]]:
    new_w = int(row["newWidth"])
    height = int(row["height"])
    old_stem = row["oldStem"]
    new_stem = row.get("newStem") or new_stem_from(old_stem, new_w, height)
    return bake_stem_faces(old_stem, new_stem, new_w, height)


def bake_atrium_mid(row: dict) -> tuple[list[str], list[str]]:
    if row.get("typeId") != "leisure_atrium":
        return [], []
    new_w = int(row["newWidth"])
    height = int(row["height"])
    new_mid = atrium_mid_stem(new_w, height)
    old_mid = atrium_mid_stem(int(row["oldWidth"]), height)
    if not (ART_DIR / f"{old_mid}_ext.png").is_file():
        old_mid = ATRIUM_MID_STEM
    return bake_stem_faces(old_mid, new_mid, new_w, height)


def load_table(path: Path) -> list[dict]:
    return json.loads(path.read_text(encoding="utf-8"))


def bake_all(rows: list[dict]) -> dict[str, list[str]]:
    rewrote: list[str] = []
    skipped: list[str] = []
    for row in rows:
        r1, s1 = bake_room_row(row)
        rewrote.extend(r1)
        skipped.extend(s1)
        r2, s2 = bake_atrium_mid(row)
        rewrote.extend(r2)
        skipped.extend(s2)
    return {"rewrote": rewrote, "skipped": skipped}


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
    stats = bake_all(rows)
    print(
        f"Baked {len(rows)} room rows from {args.table}: "
        f"{len(stats['rewrote'])} leaves rewrote, {len(stats['skipped'])} skipped",
        file=sys.stderr,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())