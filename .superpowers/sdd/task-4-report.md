# Task 4 report — Apply art, stems, and RoomTypeSO sizes

**Date:** 2026-12-20  
**Table:** `Tools/dollhouse-footprint-table.json` (74 rows)

## Brown-slab bake fix (latest)

**Problem:** `bake_leaf` returned immediately when `rgba.size == (target_w, target_h)`, so live `cells×128` plates with `measure_skin` `trimmed=True` (e.g. `trophy_room_6x1_ext`, left=8, right=759) never cropped empty brown edge slabs.

**Changes:**

- `Tools/bake_dollhouse_footprint.py` — identity only when `trimmed=False` and size already matches target; when `trimmed=True`, always run slab crop → half-beam keep → height-fit → stretch → `ensure_half_ibeam_frame`.
- `Tools/measure_dollhouse_footprint.py` — `is_empty_brown_slab_column` rejects structural I-beam columns via `_is_ibeam_rgb` (spec §3: steel beams are not empty brown slabs). Baked plates then report `trimmed=False`, so re-bake is byte-identical without skipping trim.
- Tests: `test_trimmed_plate_at_target_canvas_still_changes_pixels`, `test_steel_beam_column_is_not_slab`, tightened idempotency assertions.

**Bake CLI** (restored `trophy_room_6x1*` from `HEAD`, then corrected baker):

| Pass | Rewrote | Skipped |
|------|---------|---------|
| 1 | **5** | 505 |
| 2 | **0** | 510 |

Pass 1 rewrote the five `trophy_room_6x1` face leaves; `small_office_6x1_v2*` unchanged (already `trimmed=False` on disk).

**Room checks:** `trophy_room_6x1_ext` post-bake `trimmed=False`, 768×128; dark brown edge gutters cropped, half-beam frame preserved. `small_office_6x1_v2_ext` unchanged identity.

**Tests:**

```
python -m unittest Tools.tests.test_measure_dollhouse_footprint Tools.tests.test_bake_dollhouse_footprint -v
```

```
Ran 19 tests in ~0.66s
OK
```

## Prior notes

- `Tools/apply_dollhouse_footprint_assets.py` — 0 assets patched, 74 matched table.
- Commit scope: Tools + `trophy_room_6x1*` Dollhouse leaves only (not wider dirty Dollhouse tree).