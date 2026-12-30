# Tower Performance Optimization Design

**Status:** Approved section by section
**Date:** 2026-12-27

## Goal

Reduce slowdowns when the tower has many people and during busy periods, while preserving gameplay and the information shown to the player.

## Baseline

A temporary tower with 304 rooms and stairs only produced these measurements:

| People | Agent simulation | Agent visuals | Daily amenity checks |
|---|---:|---:|---:|
| 476 | 6.7 ms | 1.2 ms | 6.0 ms |
| 1,428 | 22.0 ms | 4.5 ms | 17.4 ms |
| 1,904 | 33.0 ms | 5.3 ms | 24.0 ms |

Crime proximity checks took 6.2 ms at 1,904 people. An earlier full room repaint took about 36 ms. Rooms repaint every 15 game minutes.

## Constraints

- Unity 6000.4.7f1.
- Pool frequently spawned objects: people, room instances, UI cells, floating text, and short-lived effects.
- Simulation optimizations preserve gameplay: every person, on-screen or off-screen, updates at the same rate with the same rules.
- Economy math stays in the VPSF path.
- Save data remains unchanged.
- Preserve unrelated uncommitted work; commit only files and hunks belonging to this feature.
- Use the existing Unity editor; do not start a second Unity instance.

## 1. Simulation

### Amenities

`AmenitySystem` owns a reusable cache for one `AgentSystem.Tick`. The cache is built lazily on the first eligible daily-relief request and cleared at the end of the tick, including when an exception occurs.

- Collect candidate amenity rooms once, in grid order. A candidate is a room whose type can provide relief. Skip rooms whose `ReliefForId` is zero, because they cannot increase the maximum relief.
- Cache results by home room instance and agent role, including zero results.
- Apply relief to each eligible person individually and mark that person's relief day as before.
- Direct calls outside an agent tick retain the existing uncached behavior.
- If a mutation during the agent loop can change amenity availability, staffing, accessibility, room membership, or room condition, invalidate the cache before the next amenity calculation. The next calculation rebuilds the candidate list.

### Crime

`AgentSystem` maintains a reusable list of criminal agents. At the start of the agent loop it collects all criminals. Each person's crime check reads only this list and reads each criminal's current role, phase, and floor at the moment of the check. A person receives the existing stress when another criminal is on the same floor and neither is outside, subject to existing role exemptions.

If an agent is added, removed, or changes role during the loop, refresh the criminal list before the next crime check. The public `UpdateCrimeProximityStress` method keeps its existing behavior.

## 2. Viewport culling

A shared viewport helper calculates the main camera's world-space rectangle and expands it by 2 cells on every side. An object is visible when any part of its bounds intersects this rectangle.

### People

- `AgentView` assigns pooled sprites only to visible people.
- A person leaving view, becoming hidden, or despawning returns the sprite to the pool. The pool clears the association with that person.
- A person entering view receives a sprite showing their current position, appearance, and sorting order.
- Existing rules hiding elevator riders and people behind elevator shafts remain.
- Animation state follows the person while that person remains visible.

### Rooms

- `TilemapTowerView` releases off-screen room art, infrastructure, stairs, ramps, condition overlays, and trophies to pools, and removes that room's tiles.
- Preserve tiles and overlays belonging to other visible rooms or overlapping transit. After removing a room, repaint visible overlapping rooms in the existing order, with transit on top.
- A room entering view is painted from its current state before that frame is rendered.
- Building, demolishing, resizing, and loading update simulation data immediately. Paint requests for off-screen rooms, including neighbor repaints, mark those rooms as needing a repaint and create no visuals.
- `RoomIssueBadgeLayer` creates and animates badges only for visible rooms, reusing pooled badge objects.

### Timing and fallback

- Visibility updates every frame, including while paused.
- If no main camera is available, show all objects using existing behavior.
- Direct rendering calls in Edit Mode retain existing unculled behavior unless a test explicitly enables culling.

### Information

All people and rooms retain their full simulation data. HUD totals, information panels, selection, and map overlays continue to read the whole tower. The background, dirt, and building shell remain as they are.

## 3. Room updates

- The periodic refresh every 15 game minutes considers only visible rooms.
- Each visible room stores a snapshot of the inputs that determine its appearance: lighting bucket, occupancy, power, water, condition, dirt, art variant, dimensions, star rating, and neighboring rooms and transit.
- Redraw a visible room only when its snapshot changed or the room was marked dirty.
- Redraw visible transit over any repainted room cells. Preserve the existing drawing order.
- Building, demolition, resizing, and loading immediately refresh affected visible rooms. Loading a save discards previous snapshots.
- Room lighting animations and issue badges update only visible rooms.
- Health, room-lighting, and badge updates reuse temporary collections between frames.

## Testing

Edit Mode tests:

- Amenity results match uncached results for shared rooms, different roles, no amenities, broken amenities, opening hours, day changes, and changes within a tick.
- Crime stress matches existing behavior as criminals enter, leave, and move between floors.
- Panning, zooming, partially visible objects, and a missing camera produce the correct visibility.
- Pooled people and room sprites show the correct current state after reuse.
- Rooms changed while off-screen reappear correctly; overlapping stairs and elevators remain intact.
- Unchanged rooms skip periodic repainting; changed lighting, dirt, damage, occupancy, and neighbors cause repainting.

Play Mode:

- Pan and zoom across a busy tower, including while paused.
- Check rooms, people, elevator shafts, badges, and information panels.

Performance:

- Repeat baseline measurements at 476 and about 1,900 people.
- Target: cut agent simulation time by at least half and reduce periodic room refresh time.

## Out of scope

Movement rebalance, the red problem overlay, reducing simulation frequency, and changing save data.
