# Build-A-Tower — Resize dollhouse rooms to measured art

**Date:** 2026-12-19
**Status:** Approved design, ready to implement
**Depends on:** `RoomDollhouseArt` leaf stems and `LeafByTypeId`; face leaves `_ext` / `_L` / `_R` / `_int`; `RoomTypeSO.size`, `buildCost`, `maxOccupants`; `install_google_office_face.py` I-beam measure; `DollhouseInfrastructureArt` cement underlay
**Trial:** Option 1. Keep the previous art and `RoomTypeSO` values in git so option 2 (keep room sizes, fix art) can be restored if the new footprints look wrong
**Engine target:** Unity 6, desktop first

## 1. Goals

Some dollhouse faces stretch to fill the room. Other skins of the same room show large empty brown slabs that are not cement or steel-beam spacers. Resize each mapped dollhouse room so its width matches the detailed art, then bake every face of that room onto the new `cells × 128` canvas.

### Success criteria

1. Every room in `RoomDollhouseArt.LeafByTypeId` uses a width taken from measured interior art, not from the current padded canvas.
2. Both skins of a room, when the room has `_v2`, share that same new width. Variant faces stay the same pixel size as each other.
3. A placed room shows furniture, walls, windows, and floor. Empty brown slabs are gone. Cement underlay and steel-beam seams stay.
4. Build cost per cell and occupants per cell stay the same as they are today, after whole-person rounding.
5. Old test saves are deleted. A new game places rooms at the new widths.
6. If the trial looks worse, git restore of the pre-trial art, stems, and `RoomTypeSO` values returns the project to option 2.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Approach | Bake new art and `RoomTypeSO` sizes (Approach A) |
| Scope | Every mapped dollhouse-face room, including shops, services, leisure, parking, trophy, metro, and atrium mid faces |
| Out of scope | Unmapped types (`office_premium`, `hotel_premium`, `condo_premium`); stairs, elevators, lobbies, parking ramps, scaffolding |
| Measure from | Detailed interior plus half of that interior’s outer steel beam, left and right |
| Rounding | Round up to a whole cell |
| Skin choice | New width is the wider of the two skins’ rounded widths. A room with one skin uses that skin |
| Height | Stays at the current `RoomTypeSO` height |
| Already full | A skin whose interior already fills the canvas keeps that canvas width for its own rounded width |
| Cost | `round(oldCost × newWidth / oldWidth)` |
| Occupants | Same ratio, rounded to a whole person, minimum 1. Types with `maxOccupants` 0 stay 0 |
| Income field | `baseIncome` stays. Live office and hotel money already runs through the VPSF path |
| Event capacity | Unchanged |
| Narrower skin | Stretch horizontally only, after the crop, onto the shared new width |
| Stretch QA | Record the stretch ratio. If a skin looks stretched, redo that variant later. Do not change the room width again to hide stretch |
| Saves | Delete local test saves. Do not migrate old widths |
| Trial exit | Git restore of the files this trial changes |
| Magenta | `#FF00FF` is the key plate only |

## 3. Measurement

Pixels are measured on the current live `_ext` leaf of each skin. The PNG canvas is already `currentWidth × 128` by `height × 128`. The canvas size is the old room size. It is not the new footprint.

Work in this order on that `_ext` plate:

1. Treat alpha below 20 and hot magenta key pixels as empty.
2. Walk inward from the left edge and from the right edge. Skip empty brown slabs. Stop at the first column that is not an empty brown slab.
3. A column is an **empty brown slab** when all of these hold: at least 90% of its pixels are opaque; at least 85% of those opaque pixels lie within RGB distance 18 of the column median; the mean squared RGB deviation from that median is below 400; the median is a warm brown, tan, or beige fill (`R ≥ G ≥ B` and `R − B ≥ 12`, or a low-saturation mid-luminance beige); and the column has no furniture, window, brick, or wall-detail edges. Cement underlay showing through keyed holes is not art and is not measured as interior. Steel-beam columns are not empty brown slabs.
4. A column that is plaster, brick, wood, furniture, or window glass is detailed interior, even when the wall is plain. A quiet painted wall with an outlet, baseboard, or seam still counts as interior. A featureless fill block with no room detail does not.
5. The remaining plate is the columns between those two stops, inclusive. That plate still includes the full outer steel beams of the detailed interior.
6. Keep only half of each outer steel beam, using the same half-beam rule as `install_google_office_face.split_ibeam_frame`. Do not add a second half-beam on top of a span that already kept the full beam. Neighboring rooms still share a full beam after placement.
7. Skin width in cells is `ceil(spanPixels / 128)` after the half-beam keep. Clamp to at least 1 and at most the current room width. A room cannot grow past the canvas it was authored on.
8. Live mapped leaves are already half-beam `cells × 128` plates. If a skin has no empty brown slab, skip slab trim, do not run `split_ibeam_frame` again, and keep the current width. If slab trim ran, apply the half-beam keep only when the trimmed plate still shows a full outer beam.

The room’s new width is the maximum of the skins’ rounded widths. Height does not change. Measure atrium mid faces with the atrium room and keep one atrium width. If the two skins would choose different widths, both skins still bake to the wider chosen width.

Write a measurement table before any asset rewrite. Columns: type id, old width, base `_ext` pixels, `_v2` `_ext` pixels or blank, base rounded width, `_v2` rounded width, chosen width, old cost, new cost, old occupants, new occupants, narrower-skin stretch ratio (`newWidth / croppedSkinWidth`).

## 4. Art bake

For each mapped room, after the new width is chosen:

1. Crop each face leaf (`_ext`, `_L`, `_R`, `_int`, and the bare stem) of each skin to that face’s detailed interior plus half beams. Use the same detector as section 3. Discard empty brown slabs.
2. Scale the crop so its height equals `height × 128`. Keep the crop’s aspect for that scale step.
3. Place it on a canvas of `newWidth × 128` by `height × 128`.
4. The wider skin fills the canvas with little or no stretch. The only allowed horizontal adjustment on that skin is the round-up remainder, under one cell.
5. The narrower skin is stretched horizontally only, enough to fill the same width. Height is not stretched independently of the step-2 scale.
6. Do not paint a new brown gutter and do not call the old side-gutter padder to refill the old width.
7. Keep the outer half I-beam frame so shared seams still match.
8. Rewrite `.png` and `.bytes` for every leaf. Runtime already prefers `.bytes`.
9. If the stem encodes width (`small_office_6x1`), rename it to the new width (`small_office_5x1` when that is the chosen width). Rename `_v2` and every face suffix with it. Update `LeafByTypeId` and the atrium mid leaf. Delete the old stem files so the loader cannot pick a stale plate.
10. Both skins keep one shared width after the bake. A later variant redo may change art. It may not change the room width in this trial.

## 5. Gameplay size, cost, and occupants

For every mapped room:

1. Set `RoomTypeSO.size.x` to the new width. Leave `size.y` unchanged.
2. When width changes, set `buildCost` to `round(oldCost × newWidth / oldWidth)`. Cost per cell stays the same. Use midpoint rounding away from zero.
3. When width changes and `maxOccupants` is greater than 0, set occupants to `max(1, round(oldOccupants × newWidth / oldWidth))` with the same midpoint rule. When `maxOccupants` is 0, leave it 0.
4. When width does not change, leave size, cost, and occupants unchanged.
5. Leave `baseIncome`, `eventCapacity`, noise, stars, and hours unchanged. Do not add rent fields on the room asset.
6. Delete local test saves under the player `Saves` folder (`*.batsave` and backup copies). Old widths fail restore with `GeometryMismatch`, and the user already allowed those test saves to be discarded.
7. This pass does not edit VPSF rent formulas, difficulty tiers, or transport coupling.

## 6. Runtime

After the bake, each face PNG is already `newWidth × 128` by `height × 128`. `NormalizeToCellCanvas` returns that source unchanged. `OverlayScale` stays identity when sprite bounds match the room size.

Adjacency still selects `_ext` / `_L` / `_R` / `_int`. `DollhouseInfrastructureArt` still paints cement bands for the live `RoomTypeSO.size`. People still stand on the floor line of the resized room.

Build, overlap, pathing, and save restore all read `RoomTypeSO.size`. They pick up the new width with no second size table.

## 7. Verification

1. The measurement table covers every `LeafByTypeId` room.
2. After the bake, every mapped leaf PNG is `size.x × 128` by `size.y × 128`, and both skins of a room match.
3. Edit Mode tests that lock footprints, occupants, condo sale display, stem names, or dollhouse canvas size are updated to the table. `RoomDollhouseArtTests` catalog includes every mapped stem.
4. Give a heads-up before Unity takes focus. Then place a few offices, hotels, and condos, both skins, and confirm: no empty brown slabs, no obvious axis stretch on the wider skin, people on the floor, cement and steel seams still present.
5. If option 1 looks worse, restore the previous art, stems, maps, tests, and `RoomTypeSO` values from git and switch to option 2.

## 8. Out of scope

- Redrawing rooms in this trial, except the crop, height-fit scale, and narrower-skin stretch above
- Changing unmapped premium rooms
- Option 2 art repair, unless the trial is reverted
- Migrating existing saves
- New economy formulas
