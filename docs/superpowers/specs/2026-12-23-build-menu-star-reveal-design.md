# Build-A-Tower — Build Menu Star Reveal, Atrium Folder, and Venues

**Date:** 2026-12-23  
**Status:** Approved design, ready to implement  
**Depends on:** `BuildCatalog`, `BuildFamily` / `BuildSubgroup`, `TowerHudController` build dock, `StarSystem.CanBuild`, Leisure catalog, Utility Business Support  
**Engine target:** Unity 6, desktop first  
**Out of scope:** Reordering family strip by job; promoting stairs/elevators out of Transit; Base/Mid/Upper folders for Office/Hotel/Condo; splitting Utility Services; renaming Leisure to Amenities; Tiers dock labels; land purchase; new Google menu art

## 1. Goals

Guide a new player with a smaller build menu, tease the next star unlock, and group multi-part and venue rooms so the catalog reads as jobs rather than a flat dump.

### Success criteria

1. At **N★**, rooms that need **0..N★** are visible and placeable.
2. Rooms that need **N+1★** stay visible, grayed, and unplaceable, with the existing locked tooltip.
3. Rooms that need **N+2★ or higher** are absent from the build menu.
4. A family icon appears only when that family still has at least one visible room (placeable or next-star teaser).
5. Select, Lobby, Scaffold, and Bulldoze stay on the tool strip at every star rating.
6. Leisure opens as folders: **Amenities**, **Venues**, **Atrium**.
7. Atrium Base, Middle, and Cap live only in the Atrium folder.
8. Conference Room and Event Hall live in Leisure → Venues, and leave Utility → Business Support.
9. Future stackable units use the same pattern: one folder, all parts, under the owning family.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Reveal window | Show current star and below; grey next star; hide two or more stars ahead |
| Family strip | Same window: hide a family with no visible rooms |
| Tools | Always visible |
| Atrium home | Leisure, not Transit / Move |
| Stackable UI | One subgroup folder per stackable unit; all parts inside |
| Conference / Event Hall | Leisure → Venues |
| Ordinary leisure rooms | Leisure → Amenities folder so Leisure uses the same folder popout as Shops |
| Folder icons | Reuse existing family/room icons or glyph fallback; no new art pass |
| Tiers dock | Unchanged this pass |
| Economy / placement | Unchanged |

## 3. Star reveal

`StarSystem.CurrentStars` is the tower rating. `RoomTypeSO.requiredStars` is the room gate. Missing `requiredStars` is 0.

| Room requirement | Menu state |
|---|---|
| `requiredStars <= CurrentStars` | Available |
| `requiredStars == CurrentStars + 1` | Teaser: drawn, grayed, click disabled |
| `requiredStars >= CurrentStars + 2` | Hidden |

Examples:

- **0★:** 0★ rooms live; 1★ rooms gray; 2★+ hidden. Leisure hidden (first leisure rooms are 2★). Elevator gray in Transit.
- **1★:** 0★ and 1★ live; 2★ gray; 3★+ hidden. Leisure appears with gray 2★ Amenities. Atrium and Conference stay hidden.
- **2★:** 3★ teasers appear, including gray Atrium parts and gray Conference. Event Hall stays hidden.
- **3★:** Atrium and Conference placeable; Event Hall gray.
- **4★:** Event Hall placeable; 5★ leisure gray.

A subgroup folder appears only when it still has at least one visible room after this filter.

If the open family or subgroup becomes empty after a star change, close that popout or select the first remaining folder.

Placement rules stay on `StarSystem.CanBuild`. The menu filter is presentation only.

## 4. Leisure folders

Leisure uses subgroups, same popout pattern as Shops and Utility.

| Folder | Label | Rooms |
|---|---|---|
| Amenities | Amenities | Gym, Spa, Pool, Bowling, Theater, Casino, Nightclub, Chapel, Cathedral, Arcade, Rec Room, Observation Deck, Sky Lounge |
| Venues | Venues | Conference Room (`service_conference`), Event Hall (`service_event_hall`) |
| Atrium | Atrium | Atrium Base, Atrium Middle, Atrium Cap |

Folder order: Amenities → Venues → Atrium.

Conference Room and Event Hall keep their ids, footprints, costs, stars, event capacity, and `ConferenceSystem` behavior. Only menu family/subgroup change:

- `buildFamily = Leisure`
- `buildSubgroup = Venues`

Utility → Business Support keeps Mail Room and Loading Dock.

Atrium ids stay `leisure_atrium_base` / `_mid` / `_cap`. Stack, climb, canopy, and demolish rules stay as in `docs/superpowers/specs/2026-12-22-atrium-base-mid-cap-design.md`.

## 5. Stackable folder rule

Any later stackable unit gets:

1. One new `BuildSubgroup` value, or reuse of a dedicated stack subgroup if the unit is another atrium-like stack.
2. One folder labeled with the unit name.
3. Every part of that unit in that folder, never mixed into Amenities.

This pass only ships Atrium.

## 6. Catalog wiring

- Add `BuildSubgroup.Amenities`, `BuildSubgroup.Venues`, `BuildSubgroup.Atrium`.
- `ResolvedBuildSubgroup()` maps Leisure rooms: atrium ids → Atrium; conference/event hall → Venues; other Leisure → Amenities.
- `BuildCatalog.Group` builds Leisure subgroups in the order above and omits empty folders.
- `FamilyUsesSubgroups` includes Leisure.
- `MenuIconIdForSubgroup` returns `subgroup_amenities`, `subgroup_venues`, `subgroup_atrium`. Missing textures fall back to the existing glyph/color tile.

## 7. Tests

Edit Mode:

- Reveal helper: 0/1/2 star windows for available, teaser, hidden.
- Family hidden when every room is two or more stars ahead.
- Leisure catalog: Amenities / Venues / Atrium membership; 13 + 2 + 3 rooms; old flat `leisure.Rooms` list is empty.
- Conference and Event Hall resolve to Leisure / Venues.
- Utility Business Support no longer contains conference or event hall.
- Cathedral remains under Leisure Amenities.

Play Mode:

- New tower at 0★: no Leisure icon; 1★ teasers gray; no 2★+ rooms.
- Raise to 1★: Leisure appears; gray 2★ Amenities; no Atrium folder.
- Raise to 2★: Atrium folder with three gray parts; Venues folder with gray Conference; Event Hall hidden.

## 8. Out of scope recap

Do not change strip order, Transit contents, living-room folders, Utility folder names, Tiers dock, or room balance.
