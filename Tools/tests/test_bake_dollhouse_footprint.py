import sys
import unittest
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools"))

from bake_dollhouse_footprint import PPU, bake_leaf
from install_google_office_face import ensure_half_ibeam_frame, split_ibeam_frame
from measure_dollhouse_footprint import measure_skin

BEAM_RGBA = (56, 58, 62, 255)
SLAB_RGBA = (120, 78, 48, 255)


def _plate_with_beams(total_w: int, h: int, slab: int, beam_w: int) -> Image.Image:
    im = Image.new("RGBA", (total_w, h), SLAB_RGBA)
    px = im.load()
    ix0, ix1 = slab, total_w - slab
    for x in range(ix0, min(ix0 + beam_w, ix1)):
        for y in range(h):
            px[x, y] = BEAM_RGBA
    for x in range(max(ix0, ix1 - beam_w), ix1):
        for y in range(h):
            px[x, y] = BEAM_RGBA
    for x in range(ix0 + beam_w, max(ix0 + beam_w, ix1 - beam_w)):
        for y in range(h):
            px[x, y] = (40 + (x * 3) % 80, 90 + (y * 5) % 70, 50, 255)
    return im


def _bake_slab_crop_only(im: Image.Image, new_width: int, height: int) -> Image.Image:
    """Pre-review bake path: slab trim only, no half-beam split before fit."""
    rgba = im.convert("RGBA")
    current_width = max(1, rgba.size[0] // PPU)
    info = measure_skin(rgba, current_width)
    target_h = height * PPU
    target_w = new_width * PPU
    crop = (
        rgba.crop((info["left"], 0, info["right"] + 1, rgba.size[1]))
        if info["trimmed"]
        else rgba
    )
    scale = target_h / float(crop.size[1])
    fitted_w = max(1, int(round(crop.size[0] * scale)))
    fitted = crop.resize((fitted_w, target_h), Image.Resampling.LANCZOS)
    if fitted_w != target_w:
        fitted = fitted.resize((target_w, target_h), Image.Resampling.LANCZOS)
    return ensure_half_ibeam_frame(fitted)


class BakeFootprintTests(unittest.TestCase):
    def test_bake_leaf_matches_new_canvas(self):
        im = Image.new("RGBA", (768, 128), (30, 80, 40, 255))
        px = im.load()
        for x in range(128, 640):
            for y in range(128):
                px[x, y] = (40 + x % 50, 90, 50, 255)
        out = bake_leaf(im, new_width=5, height=1)
        self.assertEqual(out.size, (640, 128))

    def test_bake_does_not_fill_brown_gutter(self):
        im = Image.new("RGBA", (768, 128), (120, 78, 48, 255))
        px = im.load()
        for x in range(128, 640):
            for y in range(128):
                px[x, y] = (20 + x % 40, 100, 60, 255)
        out = bake_leaf(im, new_width=5, height=1)
        # left edge should be interior/beam, not the discarded slab median
        r, g, b, a = out.getpixel((2, 64))
        self.assertGreater(a, 200)
        self.assertFalse(r > 90 and g < 90 and b < 70)

    def test_trimmed_plate_uses_half_beam_crop_before_fit(self):
        im = _plate_with_beams(768, 128, slab=128, beam_w=24)
        skin = measure_skin(im, current_width=6)
        self.assertTrue(skin["trimmed"])
        crop = im.crop((skin["left"], 0, skin["right"] + 1, im.size[1]))
        half, _ = split_ibeam_frame(crop)
        self.assertLess(half.size[0], crop.size[0] - 2)

        out = bake_leaf(im, new_width=5, height=1)
        self.assertEqual(out.size, (5 * PPU, 128))
        slab_only = _bake_slab_crop_only(im, new_width=5, height=1)
        self.assertNotEqual(
            out.tobytes(), slab_only.tobytes()
        )

    def test_identity_short_circuit_when_already_target_size(self):
        im = Image.new("RGBA", (640, 128), (56, 58, 62, 255))
        px = im.load()
        for x in range(8, 632):
            for y in range(128):
                px[x, y] = (40 + x % 50, 90, 50, 255)
        self.assertFalse(measure_skin(im, current_width=5)["trimmed"])
        out = bake_leaf(im, new_width=5, height=1)
        self.assertEqual(out.size, (640, 128))
        self.assertEqual(out.tobytes(), im.convert("RGBA").tobytes())

    def test_trimmed_plate_at_target_canvas_still_changes_pixels(self):
        im = _plate_with_beams(768, 128, slab=128, beam_w=24)
        self.assertTrue(measure_skin(im, current_width=6)["trimmed"])
        self.assertEqual(im.size, (6 * PPU, 128))
        out = bake_leaf(im, new_width=6, height=1)
        self.assertEqual(out.size, (768, 128))
        self.assertNotEqual(out.tobytes(), im.tobytes())

    def test_bake_leaf_is_idempotent_on_trimmed_plate(self):
        im = _plate_with_beams(768, 128, slab=128, beam_w=24)
        once = bake_leaf(im, new_width=5, height=1)
        self.assertFalse(measure_skin(once, current_width=5)["trimmed"])
        twice = bake_leaf(once, new_width=5, height=1)
        self.assertEqual(once.tobytes(), twice.tobytes())


if __name__ == "__main__":
    unittest.main()