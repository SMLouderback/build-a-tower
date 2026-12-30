import sys
import unittest
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools"))

from measure_dollhouse_footprint import (
    ceil_cells,
    is_empty_brown_slab_column,
    measure_skin,
    scale_cost,
    scale_occupants,
)


def _plate(width, height, fill, slab=0):
    im = Image.new("RGBA", (width, height), fill)
    px = im.load()
    # furniture-like noise in the interior so it is not a slab
    for x in range(slab, width - slab):
        for y in range(height):
            px[x, y] = (40 + (x * 3) % 80, 90 + (y * 5) % 70, 50, 255)
    return im


class MeasureFootprintTests(unittest.TestCase):
    def test_flat_brown_column_is_slab(self):
        im = Image.new("RGBA", (16, 32), (120, 78, 48, 255))
        self.assertTrue(is_empty_brown_slab_column(im, 3))

    def test_steel_beam_column_is_not_slab(self):
        for rgba in ((56, 58, 62, 255), (53, 47, 41, 255)):
            im = Image.new("RGBA", (16, 32), rgba)
            self.assertFalse(is_empty_brown_slab_column(im, 3))

    def test_noisy_interior_column_is_not_slab(self):
        im = _plate(64, 32, (120, 78, 48, 255), slab=0)
        self.assertFalse(is_empty_brown_slab_column(im, 10))

    def test_magenta_holes_column_is_not_slab(self):
        im = Image.new("RGBA", (16, 32), (120, 78, 48, 255))
        px = im.load()
        for y in range(0, 32, 2):
            px[5, y] = (255, 0, 255, 255)
        self.assertFalse(is_empty_brown_slab_column(im, 5))

    def test_alpha_holes_column_is_not_slab(self):
        im = Image.new("RGBA", (16, 32), (120, 78, 48, 255))
        px = im.load()
        for y in range(0, 32, 2):
            px[7, y] = (120, 78, 48, 0)
        self.assertFalse(is_empty_brown_slab_column(im, 7))

    def test_non_brown_noisy_column_is_not_slab(self):
        im = Image.new("RGBA", (16, 32), (120, 78, 48, 255))
        px = im.load()
        for y in range(32):
            px[4, y] = (40 + (y * 11) % 90, 120 + (y * 7) % 60, 180 - (y * 5) % 70, 255)
        self.assertFalse(is_empty_brown_slab_column(im, 4))

    def test_ceil_cells_rounds_up(self):
        self.assertEqual(ceil_cells(640), 5)
        self.assertEqual(ceil_cells(641), 6)

    def test_full_plate_keeps_current_width(self):
        im = _plate(768, 128, (120, 78, 48, 255), slab=0)
        got = measure_skin(im, current_width=6)
        self.assertEqual(got["rounded_width"], 6)
        self.assertFalse(got["trimmed"])

    def test_framed_cloned_side_pads_are_trimmed(self):
        width, height = 768, 128
        im = Image.new("RGBA", (width, height), (40, 90, 50, 255))
        px = im.load()
        frame = (53, 53, 54, 255)
        pad = (70, 55, 45, 255)
        for x in range(width):
            for y in range(height):
                if x < 8 or x >= width - 8:
                    px[x, y] = frame
                elif x < 80 or x >= width - 80:
                    # cloned pad with a vertical ceiling-to-floor gradient
                    shade = 20 + (y * 40) // height
                    px[x, y] = (pad[0] + shade, pad[1] + shade, pad[2] + shade // 2, 255)
                else:
                    px[x, y] = (40 + (x * 3) % 80, 90 + (y * 5) % 70, 50, 255)
        got = measure_skin(im, current_width=6)
        self.assertTrue(got["trimmed"])
        self.assertGreaterEqual(got["left"], 70)
        self.assertLessEqual(got["right"], width - 71)
        self.assertLess(got["span_px"], width - 100)

    def test_textured_parking_columns_are_not_trimmed(self):
        width, height = 768, 128
        im = Image.new("RGBA", (width, height), (30, 30, 32, 255))
        px = im.load()
        for x in range(width):
            for y in range(height):
                px[x, y] = (24 + (x * 5 + y * 3) % 28, 24 + (x * 3) % 20, 26, 255)
        got = measure_skin(im, current_width=6)
        self.assertFalse(got["trimmed"])
        self.assertEqual(got["rounded_width"], 6)

    def test_side_slabs_shrink_width(self):
        im = _plate(768, 128, (120, 78, 48, 255), slab=128)
        got = measure_skin(im, current_width=6)
        self.assertTrue(got["trimmed"])
        self.assertLessEqual(got["rounded_width"], 5)
        self.assertGreaterEqual(got["rounded_width"], 4)

    def test_trimmed_interior_keeps_crop_when_no_full_beam(self):
        slab = 128
        width = 768
        im = _plate(width, 128, (120, 78, 48, 255), slab=slab)
        got = measure_skin(im, current_width=6)
        self.assertTrue(got["trimmed"])
        self.assertEqual(got["span_px"], width - 2 * slab)

    def test_cost_and_occupants_scale_half_up(self):
        self.assertEqual(scale_cost(40500, 5, 6), 33750)
        self.assertEqual(scale_occupants(3, 5, 6), 3)
        self.assertEqual(scale_occupants(0, 5, 6), 0)
        self.assertEqual(scale_occupants(1, 1, 6), 1)

    def test_table_row_uses_wider_skin(self):
        from measure_dollhouse_footprint import choose_width

        self.assertEqual(choose_width(5, 6), 6)
        self.assertEqual(choose_width(4, None), 4)

    def test_office_base_asset_matches_table_when_present(self):
        import json

        table = Path(__file__).resolve().parents[1] / "dollhouse-footprint-table.json"
        if not table.exists():
            self.skipTest("table not written")
        rows = {r["typeId"]: r for r in json.loads(table.read_text(encoding="utf-8"))}
        row = rows["office_base"]
        asset = (
            Path(__file__).resolve().parents[2]
            / "Assets/Resources/Rooms/OfficeBase.asset"
        )
        if not asset.is_file():
            self.skipTest("OfficeBase.asset missing")
        text = asset.read_text(encoding="utf-8")
        self.assertIn(f"size: {{x: {row['newWidth']}, y: 1}}", text)
        self.assertIn(f"buildCost: {row['newCost']}", text)
        self.assertIn(f"maxOccupants: {row['newOccupants']}", text)


if __name__ == "__main__":
    unittest.main()