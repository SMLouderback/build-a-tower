# Ops Task 4 Report: Dollhouse + Menu Art

## Status

DONE

## Commit

- `feat(ops): daycare/fire/medical dollhouse and menu art`

## Changes

- Added dollhouse PNG/`.bytes` assets and Unity metas for `daycare_6x1`, `fire_station_8x1`, and `medical_center_10x2`, including base plus `_ext`, `_L`, `_R`, and `_int` face variants.
- Added square menu PNG/`.bytes` assets and metas for `service_daycare`, `service_fire_station`, and `service_medical_center`.
- Wired the three ops room ids into `RoomDollhouseArt`.
- Added `OpsArtTests` coverage for id-to-leaf mapping, Resources-loaded menu icons, and committed face variants.

## TDD

| Step | Action | Result |
|------|--------|--------|
| 1 | Added `OpsArtTests` before production/art edits | Done |
| 2 | RED: Unity EditMode `OpsArtTests` | **FAIL** - 9 expected failures for missing three leaf mappings, three menu icons, and three face-variant sets |
| 3 | Added mappings, art assets, `.bytes`, and Unity metas | Done |
| 4 | GREEN: Unity EditMode `OpsArtTests` | **PASS** |

## Verification

- RED: `OpsArtTests` -> `TestResults/ops-task4-red.xml`: 9 total, 0 passed, 9 failed as expected.
- GREEN: `OpsArtTests` -> `TestResults/ops-task4-green.xml`: 9/9 passed.

## Concerns

- Repo had substantial unrelated dirty WIP before this task, including existing modifications in `RoomDollhouseArt.cs`; only the three ops mapping entries are part of this task.
- First two relative-path Unity invocations only refreshed/imported assets and did not emit test result XML; the recorded red/green evidence uses the working absolute-path `-nographics` Unity command.
