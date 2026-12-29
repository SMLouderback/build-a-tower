"""Bake Leisure folder menu icons from existing room plates."""
from __future__ import annotations

import uuid
from pathlib import Path

from PIL import Image

MENU = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "Art" / "Menu"
SIZE = 512
MAGENTA = (255, 0, 255, 255)


def is_hot_magenta(r: int, g: int, b: int, a: int = 255) -> bool:
    if a < 20:
        return True
    rf, gf, bf = r / 255, g / 255, b / 255
    if gf > 0.34 or rf < 0.50:
        return False
    if bf >= 0.26 and (rf - gf) >= 0.24 and (bf - gf) >= 0.12:
        return True
    if gf <= 0.12 and bf >= 0.08 and rf > bf and (rf - gf) >= 0.35 and (bf - gf) >= 0.08:
        return True
    return False


def keyed(im: Image.Image) -> Image.Image:
    im = im.convert("RGBA")
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if is_hot_magenta(r, g, b, a):
                px[x, y] = (0, 0, 0, 0)
    return im


def crop_opaque(im: Image.Image, pad: int = 8) -> Image.Image:
    bbox = im.getbbox()
    if not bbox:
        return im
    left, top, right, bottom = bbox
    left = max(0, left - pad)
    top = max(0, top - pad)
    right = min(im.width, right + pad)
    bottom = min(im.height, bottom + pad)
    return im.crop((left, top, right, bottom))


def fit(im: Image.Image, max_w: int, max_h: int) -> Image.Image:
    scale = min(max_w / im.width, max_h / im.height)
    size = (max(1, int(im.width * scale)), max(1, int(im.height * scale)))
    return im.resize(size, Image.Resampling.LANCZOS)


def paste_center(dst: Image.Image, src: Image.Image, cx: int, cy: int) -> None:
    dst.alpha_composite(src, (int(cx - src.width / 2), int(cy - src.height / 2)))


def save(name: str, im: Image.Image) -> None:
    rgb = Image.new("RGB", im.size, (255, 0, 255))
    src = im.load()
    out = rgb.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = src[x, y]
            out[x, y] = (255, 0, 255) if a < 16 else (r, g, b)
    png = MENU / f"{name}.png"
    rgb.save(png, "PNG")
    (MENU / f"{name}.bytes").write_bytes(png.read_bytes())
    print("wrote", name, rgb.size)


def write_metas(name: str) -> None:
    png_meta = MENU / f"{name}.png.meta"
    bytes_meta = MENU / f"{name}.bytes.meta"
    if not png_meta.exists():
        text = (MENU / "subgroup_health.png.meta").read_text(encoding="utf-8")
        png_meta.write_text(
            text.replace("guid: 3382f7f6d92e42f490c1155ca97bdbe7", f"guid: {uuid.uuid4().hex}", 1),
            encoding="utf-8",
        )
    if not bytes_meta.exists():
        src = MENU / "leisure_atrium_base.bytes.meta"
        lines = []
        for line in src.read_text(encoding="utf-8").splitlines():
            lines.append(f"guid: {uuid.uuid4().hex}" if line.startswith("guid:") else line)
        bytes_meta.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> None:
    gym = crop_opaque(keyed(Image.open(MENU / "leisure_gym.png")))
    pool = crop_opaque(keyed(Image.open(MENU / "leisure_pool.png")))
    amenities = Image.new("RGBA", (SIZE, SIZE), MAGENTA)
    paste_center(amenities, fit(gym, 430, 360), 230, 220)
    paste_center(amenities, fit(pool, 220, 180), 355, 370)
    save("subgroup_amenities", amenities)

    hall = crop_opaque(keyed(Image.open(MENU / "service_event_hall.png")))
    venues = Image.new("RGBA", (SIZE, SIZE), MAGENTA)
    paste_center(venues, fit(hall, 470, 470), 256, 256)
    save("subgroup_venues", venues)

    atrium = crop_opaque(keyed(Image.open(MENU / "leisure_atrium_mid.png")), pad=4)
    atrium = fit(atrium, 470, 430)
    plate = Image.new("RGBA", atrium.size, (78, 74, 82, 255))
    plate.alpha_composite(atrium)
    atrium_icon = Image.new("RGBA", (SIZE, SIZE), MAGENTA)
    paste_center(atrium_icon, plate, 256, 256)
    save("subgroup_atrium", atrium_icon)

    for name in ("subgroup_amenities", "subgroup_venues", "subgroup_atrium"):
        write_metas(name)
        print("meta", name)


if __name__ == "__main__":
    main()
