# Build-A-Tower — Atrium Base, Middle, and Cap

**Date:** 2026-12-22
**Status:** Approved design, ready to implement
**Depends on:** `leisure_atrium` 8×3 placement; `StairsPathfinder` atrium cells; `AgentSystem.TryApplyStairStep`; `TransferFloorProvider`; `AmenitySystem`; `AtriumMarketing`; `RoomDollhouseArt` / `DollhouseContextArt`; Leisure build menu
**Engine target:** Unity 6, desktop first

## 1. Goals

Replace the single Atrium tool with three stack pieces and the new plates. An atrium still lets people climb its floors. Those climbs now work like stairs, with a lighter over-cap stress, and atrium floors no longer reset or split the comfort chain.

### Success criteria

1. The Leisure menu shows Atrium Base, Atrium Middle, and Atrium Cap. The old single Atrium tool is gone.
2. Base + Cap with zero Middles is valid. Middles may repeat with no count limit.
3. A Middle or Cap places only on a matching Base or Middle. A Cap blocks every later build on the 8 cells above its canopy.
4. A Base or Middle may take a non-Cap room on top after the help line warns that a Cap can no longer be placed.
5. People can climb any placed atrium piece, including an unfinished stack with no Cap. A gap stops the climb.
6. The first 3 floors of a stair or atrium climb stay free. Each extra stair floor adds 25 stress. Each extra atrium floor adds 6.25 stress. Only the ground lobby and a sky lobby reset the chain.
7. Stair-trip scoring splits only at lobby and sky lobby. Elevator-to-elevator transfers stay on those same floors.
8. Any placed piece counts as atrium for marketing and amenity relief.
9. A Cap may be bulldozed at any time. A Base or Middle bulldozes only after atrium pieces above it are gone.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Tools | Three room types: `leisure_atrium_base`, `leisure_atrium_mid`, `leisure_atrium_cap` |
| Size | 8×3 each, 1024×384 at 128 px per cell |
| Stars | 3★ each |
| Prices | Base $200,000; Middle $150,000; Cap $200,000 |
| Income | None. Not a traffic venue |
| Base placement | Same as today’s Atrium: above ground, not basement, supported cells |
| Stack | Middle only on Base or Middle; Cap only on Base or Middle; same origin X and width 8 |
| Zero Middles | Base + Cap is valid |
| Cap canopy | Blocks rooms, stairs, elevators, and scaffolding on the 8 cells immediately above the Cap |
| Non-Cap on Base/Middle | Allowed after help-line warning; click still places |
| Unfinished stack | Every placed piece counts as atrium floors with no Cap required |
| Climb | Atrium cells stay vertically walkable inside a contiguous stack |
| Comfort | Shared stair/atrium chain; first 3 free; extra atrium floor 6.25; extra stair floor 25 |
| Reset / split | Ground lobby and sky lobby only |
| Amenity | Relief 5; ±6 floors; 24 cells; any piece |
| Marketing | Same tower-wide bonuses if ≥1 atrium piece; still non-stacking |
| Demolish | Cap anytime; Base/Middle blocked while atrium pieces sit above; ordinary rooms keep today’s rules |
| Saves | No conversion. There are no saved games to migrate |
| Art | New Base, Middle, and Cap plates. Middle source 819×307 fitted to 1024×384. Black becomes alpha, or `#FF00FF` only as key plate |
| Out of scope | Room popup drag, Tiers / build-menu labels, land purchase, numeric rebalance |

## 3. Catalog

All three use `buildFamily = Leisure`, `IncomeModel.None`, `isAtrium = true`, `maxOccupants = 0`, `allowAboveGround = true`, `allowBasement = false`, `noiseOutput = 0.2`, `requiredStars = 3`, `size = (8, 3)`.

| id | Display | Build cost | Dollhouse stem |
|---|---|---|---|
| `leisure_atrium_base` | Atrium Base | $200,000 | `atrium_base_8x3` |
| `leisure_atrium_mid` | Atrium Middle | $150,000 | `atrium_mid_8x3` |
| `leisure_atrium_cap` | Atrium Cap | $200,000 | `atrium_cap_8x3` |

`LeisureAtrium.asset` / `leisure_atrium` leave the build menu and the Rooms registry load used for new placement. Tests that loaded `Rooms/LeisureAtrium` load the three new assets.

Leisure catalog count goes from 14 to 16.

## 4. Placement

Base uses `TowerGrid.CanPlace` with today’s Atrium floor rules.

A Middle or Cap also requires the supporting piece to occupy all 8 cells on the floor immediately below its origin, with the same origin X and width 8, and that supporting piece must be a Base or Middle. Its origin Y equals the supporting piece’s origin Y plus 3. A Middle or Cap on a Cap, on a mismatched footprint, or on a non-atrium room is refused.

After a Cap is placed, `CanPlace` refuses any room, stair, elevator, or scaffold whose footprint overlaps the 8 cells on the floor immediately above that Cap.

When the selected room is not an atrium piece and its origin sits on the floor immediately above a Base or Middle (footprint overlapping that top), `HelpText` warns that placing it prevents a later Cap on that stack. A Middle does not trigger this warning. The click still places.

Illegal placement refuses and leaves the tower unchanged.

## 5. Climbs, comfort, and routing

`StairsPathfinder` still adds vertical edges only on stairs and inside atrium cells. Every Base, Middle, and Cap cell is an atrium cell. A missing piece is a gap, so the climb stops.

`TryApplyStairStep` no longer treats atrium-internal steps as free, and it no longer zeros `StairsFloorsCrossedThisLeg` on an atrium step. Each vertical atrium step increments the shared chain. After the free span of 3, an atrium step adds `ElevatorRouting.AtriumOverCapStressPerFloor` 6.25. A stair step still adds 25.

Landing on `TowerGrid.IsLobbyFloor` resets the chain. `IsTransferLobbyFloor` and stair-span breakpoints stop including atrium floors. `TransferFloorProvider` returns lobby and sky lobby only, so `StairSpanMath` counts a tall atrium as one long climb.

Elevator-to-elevator transfers stay on lobby and sky lobby only.

A mixed trip is one chain. Two stair floors then two atrium floors make the fourth floor over the cap. That fourth floor uses 6.25 if it is an atrium step.

## 6. Art and menu

Fit each supplied plate to 1024×384. Scale the Middle source from 819×307 to that plate. Key black to alpha. Use `#FF00FF` only where a key plate is required. Magenta is never a room surface.

Each stem gets `_ext` / `_L` / `_R` / `_int` faces from that plate. `RoomDollhouseArt` maps the three type ids to the three stems. The Solo/Roof/Mid art switch is removed.

Menu icons are square, warm architectural dollhouse crops: `leisure_atrium_base`, `leisure_atrium_mid`, `leisure_atrium_cap`. Tooltips stay secondary.

## 7. Demolish, amenity, marketing

Bulldoze may remove a Cap at any time. Bulldoze of a Base or Middle is refused while an atrium piece occupies the matching 8-wide footprint directly above it. The help line says to remove the pieces above first.

Ordinary rooms on a Base or Middle keep today’s demolish and scaffold rules.

`AmenitySystem` and `AtriumMarketing` treat any `isAtrium` room as an atrium. Relief stays 5 at ±6 floors and 24 cells. Marketing stays hotel fill +0.05, condo demand +0.05, street spawn ×1.15, and a second atrium does not increase the bonus.

## 8. Components

| Piece | Role |
|---|---|
| Three `RoomTypeSO` assets | Size, price, stars, `isAtrium` |
| `TowerGrid` placement / demolish | Stack match, Cap canopy, bulldoze block |
| `BuildController` | Help-line warning and refusal copy |
| `AgentSystem.TryApplyStairStep` | Shared chain; 6.25 atrium over-cap; lobby/sky reset |
| `TransferFloorProvider` / `GetTransferFloors` | Lobby and sky lobby only |
| `RoomDollhouseArt` | Type id to stem; no stack-role art switch |
| Leisure HUD catalog | Three tools in place of `leisure_atrium` |

## 9. Tests

Edit Mode:

1. Catalog loads the three ids, sizes, stars, prices, and `isAtrium`. Leisure count is 16. `leisure_atrium` is absent from the menu catalog.
2. Base + Cap with zero Middles places. A Middle stacks on Base. A Cap stacks on Middle. A Middle on a hotel, or a Cap with a mismatched X, is refused.
3. After a Cap, a room, stair, elevator, or scaffold on the canopy cells is refused.
4. A hotel on a Base places after the warning path. A later Cap on that stack is refused.
5. Bulldoze of Cap succeeds. Bulldoze of Base or Middle with an atrium piece above is refused. After the piece above is gone, bulldoze succeeds.
6. Four atrium floors from rest add 6.25 stress. Four stair floors still add 25. A mixed four-floor climb uses the fourth step’s rate. Landing on lobby resets; landing on an atrium floor does not.
7. `GetTransferFloors` / `TransferFloorProvider` omit atrium floors. Stair span from floor 1 to floor 5 through a 3-floor atrium is 4, not a split segment.
8. Amenity relief and marketing fire for a Base with no Cap.
9. Dollhouse leaves resolve to `atrium_base_8x3`, `atrium_mid_8x3`, and `atrium_cap_8x3`.

Play Mode, after a Unity heads-up: place Base + Middle + Cap and confirm the three plates stack; climb an unfinished Base; confirm nothing builds on the Cap.

Unity Edit Mode needs a heads-up before the editor is opened, focused, recompiled, or used for tests.
