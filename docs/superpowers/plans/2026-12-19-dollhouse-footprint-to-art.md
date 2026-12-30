# Dollhouse Footprint To Art Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Resize every mapped dollhouse room so its width matches measured interior art, bake both skins onto that width, and scale build cost and occupants with the new width.

**Architecture:** A Python measurer reads each live `_ext` leaf, skips empty brown slabs, keeps half outer beams, and writes a table. A baker crops, height-fits, and stretches only the narrower skin onto `newWidth × 128`. `RoomTypeSO` and `LeafByTypeId` follow that table. Runtime paint stays identity when the canvas already matches the room.

**Tech Stack:** Unity 6000.4.7f1, C# Edit Mode NUnit, Python 3 + Pillow, existing `Tools/install_google_office_face.py` I-beam helpers.

## Global Constraints

- Spec: `docs/superpowers/specs/2026-12-19-dollhouse-footprint-to-art-design.md`.
- Scope is every `RoomDollhouseArt.LeafByTypeId` room, plus atrium mid faces. Skip unmapped `office_premium`, `hotel_premium`, `condo_premium`, stairs, elevators, lobbies, ramps, and scaffolding.
- Measure detailed interior plus half of that interior’s outer steel beam. Round up to a whole cell. New width is the wider skin. Height stays.
- Cost: midpoint rounding away from zero of `oldCost × newWidth / oldWidth`. Occupants: same ratio, minimum 1, except `maxOccupants` 0 stays 0.
- `baseIncome` and `eventCapacity` stay.
- Do not paint brown gutters. Do not call `_paint_side_gutter` to refill the old width.
- Magenta `#FF00FF` is key plate only.
- Do not revert or overwrite unrelated dirty working-tree art. Bake from the leaves currently on disk.
- Give a heads-up before Unity takes focus, recompiles, plays, or runs tests.
- Commits happen in the Build-A-Tower repo. Do not commit Escape parent files unless asked.
- This is a trial. Keep pre-trial files in git history so option 2 can be restored.

## File map

| Path | Role |
|---|---|
| `Tools/measure_dollhouse_footprint.py` | Slab detector, half-beam span, cell ceil, table writer |
| `Tools/bake_dollhouse_footprint.py` | Crop, height-fit, narrower-skin stretch, rename stems, write png+bytes |
| `Tools/apply_dollhouse_footprint_assets.py` | Patch `RoomTypeSO` size/cost/occupants from the table |
| `Tools/tests/test_measure_dollhouse_footprint.py` | Detector and rounding tests |
| `Tools/tests/test_bake_dollhouse_footprint.py` | Bake geometry tests |
| `Temp/dollhouse-footprint-table.json` | Measurement table consumed by bake, assets, and tests |
| `Assets/Scripts/Rendering/RoomDollhouseArt.cs` | `LeafByTypeId` and `AtriumMidLeaf` stems |
| `Assets/Scripts/Rendering/TrophyRoomDisplay.cs` | `ResourceLeaf` if trophy width changes |
| `Assets/Resources/Rooms/*.asset` | Mapped room size, `buildCost`, `maxOccupants` |
| `Assets/Resources/Art/Dollhouse/` | Rewritten and renamed leaves |
| `Assets/Tests/EditMode/RoomSizeRebalanceTests.cs` | Locked footprints and occupants |
| `Assets/Tests/EditMode/RoomDollhouseArtTests.cs` | Catalog stems, including daycare/fire/medical/trophy |
| `Assets/Tests/EditMode/RoomArtVariantsTests.cs` | Loft stem strings |
| `Assets/Tests/EditMode/OpsArtTests.cs` | Daycare/fire/medical stems |
| `Assets/Tests/EditMode/TrophyRoomGalleryHudTests.cs` | Trophy stem |
| `Assets/Tests/EditMode/CondoLuxuryTests.cs` | Condo widths and occupants |

---

### Task 1: Measure empty slabs and half-beam spans

**Files:**
- Create: `Tools/measure_dollhouse_footprint.py`
- Create: `Tools/tests/test_measure_dollhouse_footprint.py`

**Interfaces:**
- Consumes: `install_google_office_face.measure_ibeam_thickness`, `split_ibeam_frame`, `is_hot_magenta_key`
- Produces: `is_empty_brown_slab_column(im, x) -> bool`; `measure_skin(im, current_width) -> dict` with keys `span_px`, `rounded_width`, `trimmed`; `ceil_cells(span_px) -> int`; `scale_cost(old, new_w, old_w) -> int`; `scale_occupants(old, new_w, old_w) -> int`

- [ ] **Step 1: Write the failing tests**

```python
# Tools/tests/test_measure_dollhouse_footprint.py
import math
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

    def test_noisy_interior_column_is_not_slab(self):
        im = _plate(64, 32, (120, 78, 48, 255), slab=0)
        self.assertFalse(is_empty_brown_slab_column(im, 10))

    def test_ceil_cells_rounds_up(self):
        self.assertEqual(ceil_cells(640), 5)
        self.assertEqual(ceil_cells(641), 6)

    def test_full_plate_keeps_current_width(self):
        im = _plate(768, 128, (120, 78, 48, 255), slab=0)
        got = measure_skin(im, current_width=6)
        self.assertEqual(got["rounded_width"], 6)
        self.assertFalse(got["trimmed"])

    def test_side_slabs_shrink_width(self):
        im = _plate(768, 128, (120, 78, 48, 255), slab=128)
        got = measure_skin(im, current_width=6)
        self.assertTrue(got["trimmed"])
        self.assertLessEqual(got["rounded_width"], 5)
        self.assertGreaterEqual(got["rounded_width"], 4)

    def test_cost_and_occupants_scale_half_up(self):
        self.assertEqual(scale_cost(40500, 5, 6), 33750)
        self.assertEqual(scale_occupants(3, 5, 6), 3)
        self.assertEqual(scale_occupants(0, 5, 6), 0)
        self.assertEqual(scale_occupants(1, 1, 6), 1)


if __name__ == "__main__":
    unittest.main()
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `python -m unittest Tools.tests.test_measure_dollhouse_footprint -v`
from `Build-A-Tower`.
Expected: FAIL with `ModuleNotFoundError` or import error for `measure_dollhouse_footprint`.

- [ ] **Step 3: Write the measurer**

```python
# Tools/measure_dollhouse_footprint.py
from __future__ import annotations

import math
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

from PIL import Image

from install_google_office_face import (
    is_hot_magenta_key,
    measure_ibeam_thickness,
    split_ibeam_frame,
)

PPU = 128
ROOT = Path(__file__).resolve().parents[1]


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
    edges = 0
    px = rgba.load()
    for y, (r, g, b) in enumerate(samples):
        dist = ((r - med[0]) ** 2 + (g - med[1]) ** 2 + (b - med[2]) ** 2) ** 0.5
        if dist <= 18:
            near += 1
        acc += (r - med[0]) ** 2 + (g - med[1]) ** 2 + (b - med[2]) ** 2
        if y + 1 < h:
            r2, g2, b2, a2 = px[x, y + 1]
            if a2 >= 20 and abs(r - r2) + abs(g - g2) + abs(b - b2) > 40:
                edges += 1
    if near < 0.85 * len(samples):
        return False
    if acc / len(samples) >= 400:
        return False
    if edges > h * 0.08:
        return False
    r, g, b = med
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
```

Do not leave unused imports. `measure_ibeam_thickness` is used only if a later table log needs beam thickness.

- [ ] **Step 4: Run tests to verify they pass**

Run: `python -m unittest Tools.tests.test_measure_dollhouse_footprint -v`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add Tools/measure_dollhouse_footprint.py Tools/tests/test_measure_dollhouse_footprint.py
git commit -m "feat: measure dollhouse interiors without empty brown slabs"
```

---

### Task 2: Write the measurement table

**Files:**
- Modify: `Tools/measure_dollhouse_footprint.py`
- Create: `Temp/dollhouse-footprint-table.json` (gitignored temp is fine; also write `Tools/dollhouse-footprint-table.json` so later tasks can read a committed table)

**Interfaces:**
- Consumes: `measure_skin`, `scale_cost`, `scale_occupants`
- Produces: JSON list of records `{typeId, oldWidth, height, baseSpanPx, v2SpanPx, baseRounded, v2Rounded, newWidth, oldCost, newCost, oldOccupants, newOccupants, stretchRatio, oldStem, newStem}`

- [ ] **Step 1: Write the failing test**

```python
def test_table_row_uses_wider_skin(self):
    from measure_dollhouse_footprint import choose_width
    self.assertEqual(choose_width(5, 6), 6)
    self.assertEqual(choose_width(4, None), 4)
```

Add this method to `MeasureFootprintTests`.

- [ ] **Step 2: Run test to verify it fails**

Run: `python -m unittest Tools.tests.test_measure_dollhouse_footprint.MeasureFootprintTests.test_table_row_uses_wider_skin -v`
Expected: FAIL, `choose_width` missing

- [ ] **Step 3: Add table writer**

Parse `LeafByTypeId` from `Assets/Scripts/Rendering/RoomDollhouseArt.cs` with regex `\["([^"]+)"\] = "([^"]+)"`. Also measure `atrium_8x3_mid` with `leisure_atrium` and keep one atrium width: `newWidth = max(atrium base, atrium mid, v2 if any)`.

Read each `Assets/Resources/Rooms/*.asset` for `id`, `size`, `buildCost`, `maxOccupants`.

For each type:
- load `Assets/Resources/Art/Dollhouse/{stem}_ext.png`
- `measure_skin`
- if `{stem}_v2_ext.png` exists, measure it too
- `newWidth = max(rounded widths)`
- `newStem` replaces trailing `WxH` with `{newWidth}x{height}`
- `stretchRatio` is `newWidth * 128 / narrower_span_px` when a narrower skin exists, else `1.0`

```python
def choose_width(base_rounded: int, v2_rounded: int | None) -> int:
    if v2_rounded is None:
        return base_rounded
    return max(base_rounded, v2_rounded)
```

CLI: `python Tools/measure_dollhouse_footprint.py --write Tools/dollhouse-footprint-table.json`

- [ ] **Step 4: Run tests and write the table**

Run: `python -m unittest Tools.tests.test_measure_dollhouse_footprint -v`
Expected: PASS

Run: `python Tools/measure_dollhouse_footprint.py --write Tools/dollhouse-footprint-table.json`
Expected: JSON with one row per mapped type, including daycare, fire station, medical center, and trophy. Every `newWidth` is `>= 1` and `<= oldWidth`.

- [ ] **Step 5: Commit**

```bash
git add Tools/measure_dollhouse_footprint.py Tools/tests/test_measure_dollhouse_footprint.py Tools/dollhouse-footprint-table.json
git commit -m "feat: record measured dollhouse footprints for every mapped room"
```

---

### Task 3: Bake cropped faces onto the new canvas

**Files:**
- Create: `Tools/bake_dollhouse_footprint.py`
- Create: `Tools/tests/test_bake_dollhouse_footprint.py`

**Interfaces:**
- Consumes: table JSON; `measure_skin`; `ensure_half_ibeam_frame`
- Produces: `bake_leaf(im, new_width, height) -> Image`; writes renamed png+bytes; deletes old stem files

- [ ] **Step 1: Write the failing test**

```python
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
```

- [ ] **Step 2: Run test to verify it fails**

Run: `python -m unittest Tools.tests.test_bake_dollhouse_footprint -v`
Expected: FAIL, module missing

- [ ] **Step 3: Write the baker**

```python
def bake_leaf(im: Image.Image, new_width: int, height: int) -> Image.Image:
    from measure_dollhouse_footprint import measure_skin
    from install_google_office_face import ensure_half_ibeam_frame
    rgba = im.convert("RGBA")
    current_width = max(1, rgba.size[0] // 128)
    info = measure_skin(rgba, current_width)
    crop = rgba.crop((info["left"], 0, info["right"] + 1, rgba.size[1])) if info["trimmed"] else rgba
    target_h = height * 128
    target_w = new_width * 128
    scale = target_h / float(crop.size[1])
    fitted_w = max(1, int(round(crop.size[0] * scale)))
    fitted = crop.resize((fitted_w, target_h), Image.Resampling.LANCZOS)
    if fitted_w != target_w:
        fitted = fitted.resize((target_w, target_h), Image.Resampling.LANCZOS)
    return ensure_half_ibeam_frame(fitted)
```

CLI reads the table. For each row, for each skin stem (`oldStem` and `oldStem_v2` if present), for suffixes `""`, `_ext`, `_L`, `_R`, `_int`:
- open old png
- bake
- save `{newStem}{variant}{suffix}.png` and `.bytes`
- if `newStem != oldStem`, delete old png/bytes/meta after the new files exist

Do not call `_paint_side_gutter`. Copy `.meta` from the old file when renaming so GUIDs stay stable where Unity allows; if a new file has no meta, leave Unity to import later.

- [ ] **Step 4: Run bake tests**

Run: `python -m unittest Tools.tests.test_bake_dollhouse_footprint -v`
Expected: PASS

Do not run the full bake CLI in this task.

- [ ] **Step 5: Commit**

```bash
git add Tools/bake_dollhouse_footprint.py Tools/tests/test_bake_dollhouse_footprint.py
git commit -m "feat: bake dollhouse faces onto measured room widths"
```

---

### Task 4: Apply art, stems, and RoomTypeSO sizes

**Files:**
- Create: `Tools/apply_dollhouse_footprint_assets.py`
- Modify: `Assets/Scripts/Rendering/RoomDollhouseArt.cs`
- Modify: `Assets/Scripts/Rendering/TrophyRoomDisplay.cs` when trophy `newStem` changes
- Modify: mapped `Assets/Resources/Rooms/*.asset`
- Modify: `Assets/Resources/Art/Dollhouse/*` via the baker
- Test: `Tools/tests/test_measure_dollhouse_footprint.py`

**Interfaces:**
- Consumes: `Tools/dollhouse-footprint-table.json`
- Produces: live leaves at new stems; `LeafByTypeId` values equal `newStem`; asset `size.x`, `buildCost`, `maxOccupants` equal the table

- [ ] **Step 1: Write the failing asset test**

```python
def test_office_base_asset_matches_table_when_present(self):
    import json
    from pathlib import Path
    table = Path(__file__).resolve().parents[1] / "dollhouse-footprint-table.json"
    if not table.exists():
        self.skipTest("table not written")
    rows = {r["typeId"]: r for r in json.loads(table.read_text(encoding="utf-8"))}
    row = rows["office_base"]
    text = (Path(__file__).resolve().parents[2] / "Assets/Resources/Rooms/OfficeBase.asset").read_text(encoding="utf-8")
    self.assertIn(f"size: {{x: {row['newWidth']}, y: 1}}", text)
    self.assertIn(f"buildCost: {row['newCost']}", text)
    self.assertIn(f"maxOccupants: {row['newOccupants']}", text)
```

This test fails after Task 2 writes the table if any office_base width/cost changes, and passes immediately if measurement keeps width 6. Either outcome is valid. If it already passes, still run the apply tools so stems and art stay consistent with the table.

- [ ] **Step 2: Run the baker and asset patcher**

`Tools/apply_dollhouse_footprint_assets.py`:
- load table
- for each row, regex-replace `size: {x: N, y: H}`, `buildCost`, `maxOccupants` on the asset whose `id:` matches
- rewrite `LeafByTypeId` stem strings
- rewrite `AtriumMidLeaf` if atrium width changes (`atrium_{w}x3_mid`)
- rewrite `TrophyRoomDisplay.ResourceLeaf` if needed

Run:
```
python Tools/bake_dollhouse_footprint.py --table Tools/dollhouse-footprint-table.json
python Tools/apply_dollhouse_footprint_assets.py --table Tools/dollhouse-footprint-table.json
```

Expected: every mapped `_ext.png` width equals `newWidth * 128`. Old stems whose width changed are gone.

- [ ] **Step 3: Re-run Python tests**

Run: `python -m unittest Tools.tests.test_measure_dollhouse_footprint Tools.tests.test_bake_dollhouse_footprint -v`
Expected: PASS, including the office_base asset assertion

- [ ] **Step 4: Commit**

```bash
git add Tools/bake_dollhouse_footprint.py Tools/apply_dollhouse_footprint_assets.py Tools/dollhouse-footprint-table.json Assets/Scripts/Rendering/RoomDollhouseArt.cs Assets/Scripts/Rendering/TrophyRoomDisplay.cs Assets/Resources/Rooms Assets/Resources/Art/Dollhouse
git commit -m "feat: resize mapped dollhouse rooms to measured art widths"
```

Do not add unrelated dirty files that the baker did not rewrite.

---

### Task 5: Update Edit Mode locks

**Files:**
- Modify: `Assets/Tests/EditMode/RoomSizeRebalanceTests.cs`
- Modify: `Assets/Tests/EditMode/RoomDollhouseArtTests.cs`
- Modify: `Assets/Tests/EditMode/RoomArtVariantsTests.cs`
- Modify: `Assets/Tests/EditMode/OpsArtTests.cs`
- Modify: `Assets/Tests/EditMode/TrophyRoomGalleryHudTests.cs`
- Modify: `Assets/Tests/EditMode/CondoLuxuryTests.cs`

**Interfaces:**
- Consumes: table JSON numbers and new stems
- Produces: tests that fail on the old widths and pass on the new ones

- [ ] **Step 1: Update assertions from the table**

For every `AssertFootprint` / stem string, copy `newWidth`, `newOccupants`, and `newStem` from `Tools/dollhouse-footprint-table.json`. Leave height unchanged. Leave condo `baseIncome` assertions unchanged.

Add the missing catalog rows:

```csharp
("service_daycare", "daycare_6x1"),
("service_fire_station", "fire_station_8x1"),
("service_medical_center", "medical_center_10x2"),
("service_trophy_room", "trophy_room_6x1"),
```

Replace each stem with the table `newStem` when width changed.

- [ ] **Step 2: Heads-up, then run Edit Mode filters**

Tell the user Unity is about to take focus for Edit Mode tests.

Run Unity MCP `run_tests` for:
`RoomSizeRebalanceTests|RoomDollhouseArtTests|RoomArtVariantsTests|OpsArtTests|TrophyRoomGalleryHudTests|CondoLuxuryTests`

Expected: those fixtures pass. If a combined filter returns 0 tests, run each fixture alone.

- [ ] **Step 3: Commit**

```bash
git add Assets/Tests/EditMode/RoomSizeRebalanceTests.cs Assets/Tests/EditMode/RoomDollhouseArtTests.cs Assets/Tests/EditMode/RoomArtVariantsTests.cs Assets/Tests/EditMode/OpsArtTests.cs Assets/Tests/EditMode/TrophyRoomGalleryHudTests.cs Assets/Tests/EditMode/CondoLuxuryTests.cs
git commit -m "test: lock dollhouse footprints to the measured art table"
```

---

### Task 6: Wipe test saves and visually check rooms

**Files:**
- Delete: local `*.batsave` and `*.bak*` under `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Build-A-Tower\Saves`
- Create: `Screenshots/dollhouse-footprint-trial.png`

**Interfaces:**
- Consumes: live resized rooms
- Produces: screenshot evidence and a short QA note in the task report

- [ ] **Step 1: Delete test saves**

```powershell
$root = Join-Path $env:USERPROFILE "AppData\LocalLow\DefaultCompany\Build-A-Tower\Saves"
if (Test-Path $root) {
  Get-ChildItem $root -Recurse -Include *.batsave,*.bak1,*.bak2,*.bak3 | Remove-Item -Force
}
```

- [ ] **Step 2: Heads-up, then place sample rooms in Unity**

Tell the user Unity is about to take focus.

Place office_base, office_mid_standard, hotel_mid_standard, hotel_upper_suite, condo_base, and condo_mid_loft, both skins when `_v2` exists. Capture `Screenshots/dollhouse-footprint-trial.png`.

Pass if: no empty brown slabs inside the rooms, wider skins are not obviously axis-stretched, people stand on the floor, cement and steel seams remain.

- [ ] **Step 3: Commit screenshot only if the project already tracks Screenshots**

If `Screenshots/` is tracked, commit the png. If not, leave the file untracked and report the path.

---

## Self-review notes

- Spec measurement, bake, cost/occupants, save wipe, runtime identity, and revert path each have a task.
- New widths are not hardcoded in this plan because they come from Task 2’s table.
- `OfficeCutawayArtTests` is a retired path and is out of scope unless those tests fail the filtered run.
