import sys
import unittest
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools"))

from bake_dollhouse_footprint import bake_leaf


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


if __name__ == "__main__":
    unittest.main()