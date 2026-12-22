"""Install 8x3 atrium Base/Middle/Cap dollhouse faces at 1024x384.

Does not squash to 1-floor 128px height (unlike install_google_office_face.py).
Edge-connected near-black → alpha only. Does not punch dark wood, steel, or furniture.
Cap peaked canopy stays inside the 1024x384 leaf — no transparent-pad trim, no crop.
"""
from __future__ import annotations

import argparse
import uuid
from collections import deque
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
DOLLHOUSE = ROOT / "Assets" / "Resources" / "Art" / "Dollhouse"
MENU = ROOT / "Assets" / "Resources" / "Art" / "Menu"
TW, TH = 1024, 384
PPU = 128
CELLS = (8, 3)

# Hot plate key — matches RoomDollhouseArt / generator pink glass.
MAGENTA_KEY = (255, 0, 255, 0)

PNG_META_TEMPLATE = (DOLLHOUSE / "atrium_8x3.png.meta").read_text(encoding="utf-8")
BYTES_META_TEMPLATE = (DOLLHOUSE / "atrium_8x3.bytes.meta").read_text(encoding="utf-8")
MENU_PNG_META_TEMPLATE = (MENU / "leisure_atrium.png.meta").read_text(encoding="utf-8")
MENU_BYTES_META_TEMPLATE = (MENU / "leisure_atrium.bytes.meta").read_text(encoding="utf-8")

SOURCES = {
    "atrium_base_8x3": Path(
        r"C:\Users\smlou\.grok\agent-host-daemon\projects\c-OldPC-Importaint-Docs-Work-Steve-Escape\assets\image_14f738e3-4230fd61-7257-462d-bd17-51d4e4a88ac7.png"
    ),
    "atrium_mid_8x3": Path(
        r"C:\Users\smlou\.grok\agent-host-daemon\projects\c-OldPC-Importaint-Docs-Work-Steve-Escape\assets\image_5cac978e-1534f872-0b9a-48df-b69a-a9fc8e2c37ee.png"
    ),
    "atrium_cap_8x3": Path(
        r"C:\Users\smlou\.grok\agent-host-daemon\projects\c-OldPC-Importaint-Docs-Work-Steve-Escape\assets\image_92ea9d29-f0aba305-c433-434e-b0af-7f4a940c5435.png"
    ),
}

MENU_IDS = {
    "atrium_base_8x3": "leisure_atrium_base",
    "atrium_mid_8x3": "leisure_atrium_mid",
    "atrium_cap_8x3": "leisure_atrium_cap",
}


def is_hot_magenta_key(r: int, g: int, b: int, a: int = 255) -> bool:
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
    rgba = im.convert("RGBA")
    px = rgba.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if is_hot_magenta_key(r, g, b, a):
                px[x, y] = MAGENTA_KEY
    return rgba


def is_edge_near_black(r: int, g: int, b: int, a: int) -> bool:
    """Outer plate void only — not dark wood (chroma) or interior steel furniture."""
    if a < 20:
        return True
    mx, mn = max(r, g, b), min(r, g, b)
    if mx > 22:
        return False
    if (mx - mn) > 14:
        return False
    # Warm dark wood: red/brown even at low value.
    if r >= g + 8 and r >= b + 8:
        return False
    return True


def flood_edge_near_black(im: Image.Image) -> tuple[Image.Image, int]:
    """Clear edge-connected near-black / already-clear pixels. Interior dark stays."""
    rgba = im.convert("RGBA")
    w, h = rgba.size
    px = rgba.load()
    visit = [False] * (w * h)
    q: deque[int] = deque()
    cleared = 0

    def try_enq(x: int, y: int) -> None:
        if x < 0 or y < 0 or x >= w or y >= h:
            return
        i = y * w + x
        if visit[i]:
            return
        r, g, b, a = px[x, y]
        if not is_edge_near_black(r, g, b, a):
            return
        visit[i] = True
        q.append(i)

    for x in range(w):
        try_enq(x, 0)
        try_enq(x, h - 1)
    for y in range(h):
        try_enq(0, y)
        try_enq(w - 1, y)

    while q:
        i = q.popleft()
        x, y = i % w, i // w
        if px[x, y][3] >= 20:
            cleared += 1
        px[x, y] = (0, 0, 0, 0)
        try_enq(x + 1, y)
        try_enq(x - 1, y)
        try_enq(x, y + 1)
        try_enq(x, y - 1)

    return rgba, cleared


def finish_authored_glass(im: Image.Image) -> Image.Image:
    """Fully clear already-keyed glass (low alpha sky panes). Do not punch furniture."""
    rgba = im.convert("RGBA")
    px = rgba.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a == 0 or a >= 48:
                continue
            mx, mn = max(r, g, b), min(r, g, b)
            # Authored glass is pale / low-chroma with leftover fringe alpha.
            if mx >= 90 and (mx - mn) <= 40:
                px[x, y] = (0, 0, 0, 0)
    return rgba


def fit_8x3(im: Image.Image) -> Image.Image:
    """Size to 1024x384 without axis stretch or cropping the cap canopy."""
    rgba = im.convert("RGBA")
    if rgba.size == (TW, TH):
        return rgba
    w, h = rgba.size
    if w < 1 or h < 1:
        return rgba.resize((TW, TH), Image.Resampling.LANCZOS)
    # Uniform scale onto the leaf. Letterbox with clear if aspect differs.
    scale = min(TW / float(w), TH / float(h))
    nw = max(1, int(round(w * scale)))
    nh = max(1, int(round(h * scale)))
    scaled = rgba.resize((nw, nh), Image.Resampling.LANCZOS)
    if (nw, nh) == (TW, TH):
        return scaled
    canvas = Image.new("RGBA", (TW, TH), (0, 0, 0, 0))
    canvas.paste(scaled, ((TW - nw) // 2, (TH - nh) // 2), scaled)
    return canvas


def clear_pct(im: Image.Image) -> float:
    w, h = im.size
    n = w * h
    clear = sum(1 for p in im.getdata() if p[3] < 20)
    return 100.0 * clear / n


def write_png_meta(path: Path, template: str) -> None:
    guid = uuid.uuid4().hex
    sprite = uuid.uuid4().hex
    text = template
    text = _replace_field(text, "guid", guid)
    text = _replace_field(text, "spriteID", sprite)
    path.write_text(text, encoding="utf-8")


def write_bytes_meta(path: Path, template: str) -> None:
    guid = uuid.uuid4().hex
    text = _replace_field(template, "guid", guid)
    path.write_text(text, encoding="utf-8")


def _replace_field(text: str, key: str, value: str) -> str:
    lines = []
    for line in text.splitlines(keepends=True):
        stripped = line.lstrip()
        if stripped.startswith(f"{key}:"):
            indent = line[: len(line) - len(stripped)]
            nl = "\n" if line.endswith("\n") else ""
            lines.append(f"{indent}{key}: {value}{nl}")
        else:
            lines.append(line)
    return "".join(lines)


def write_leaf(stem: str, fitted: Image.Image) -> None:
    DOLLHOUSE.mkdir(parents=True, exist_ok=True)
    names = [stem] + [f"{stem}_{kind}" for kind in ("ext", "L", "R", "int")]
    for name in names:
        png = DOLLHOUSE / f"{name}.png"
        fitted.save(png, format="PNG")
        (DOLLHOUSE / f"{name}.bytes").write_bytes(png.read_bytes())
        if not (DOLLHOUSE / f"{name}.png.meta").exists():
            write_png_meta(DOLLHOUSE / f"{name}.png.meta", PNG_META_TEMPLATE)
        if not (DOLLHOUSE / f"{name}.bytes.meta").exists():
            write_bytes_meta(DOLLHOUSE / f"{name}.bytes.meta", BYTES_META_TEMPLATE)
        print(f"  wrote {name} {fitted.size}")


def crop_menu_icon(fitted: Image.Image, menu_id: str) -> None:
    """Square crop of the 8x3 leaf. Magenta is not a fill."""
    w, h = fitted.size
    side = min(w, h)
    x0 = (w - side) // 2
    y0 = 0
    crop = fitted.crop((x0, y0, x0 + side, y0 + side))
    MENU.mkdir(parents=True, exist_ok=True)
    png = MENU / f"{menu_id}.png"
    crop.save(png, format="PNG")
    (MENU / f"{menu_id}.bytes").write_bytes(png.read_bytes())
    if not (MENU / f"{menu_id}.png.meta").exists():
        write_png_meta(MENU / f"{menu_id}.png.meta", MENU_PNG_META_TEMPLATE)
    if not (MENU / f"{menu_id}.bytes.meta").exists():
        write_bytes_meta(MENU / f"{menu_id}.bytes.meta", MENU_BYTES_META_TEMPLATE)
    print(f"  menu {menu_id} {crop.size}")


def install_stem(stem: str, src: Path) -> dict:
    if not src.exists():
        raise SystemExit(f"missing source: {src}")
    im = Image.open(src).convert("RGBA")
    src_size = im.size
    print(f"src {src.name} {src_size} clear%={clear_pct(im):.1f}")
    im = key_magenta_to_alpha(im)
    im, cleared = flood_edge_near_black(im)
    im = finish_authored_glass(im)
    print(f"  keyed edge-black cleared={cleared} clear%={clear_pct(im):.1f}")
    fitted = fit_8x3(im)
    print(f"  fitted {fitted.size} (cells {CELLS[0]}x{CELLS[1]}) clear%={clear_pct(fitted):.1f}")
    if fitted.size != (TW, TH):
        raise SystemExit(f"{stem} fitted to {fitted.size}, expected {TW}x{TH}")
    write_leaf(stem, fitted)
    crop_menu_icon(fitted, MENU_IDS[stem])
    return {
        "stem": stem,
        "src": str(src),
        "src_size": src_size,
        "fitted": fitted.size,
        "cleared_black": cleared,
        "clear_pct": round(clear_pct(fitted), 2),
    }


def main() -> None:
    ap = argparse.ArgumentParser(description="Install 8x3 atrium faces at 1024x384.")
    ap.add_argument("--stem", choices=sorted(SOURCES), default=None)
    args = ap.parse_args()
    stems = [args.stem] if args.stem else list(SOURCES)
    for stem in stems:
        install_stem(stem, SOURCES[stem])


if __name__ == "__main__":
    main()
