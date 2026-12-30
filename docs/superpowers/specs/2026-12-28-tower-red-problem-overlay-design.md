# Tower Red Problem Overlay Design

**Status:** Approved section by section
**Date:** 2026-12-28
**Depends on:** movement rebalance stay-put and thought bubbles, tenant-class elevator-wait stress, `RoomIssueRules`, room condition marks, maid clean queue, viewport culling, room save snapshots
**Engine target:** Unity 6000.4.7f1
**Out of scope:** changing walk stress, elevator routing, thought-bubble signs, room issue badges, dirt or blackout tints, price-badge washes, heatmap paint, numeric rebalance, demand graphs

## 1. Goals

Make current tower problems visible without a mode toggle. A stuck or overly stressed person, a long elevator wait, and a sick, unpowered, dry, failing, or long-dirty room get a red pulse wash on that target.

### Success criteria

1. The wash is always on while a listed problem exists.
2. A stuck person washes as soon as they are stuck, together with the existing thought bubble.
3. A person washes while stress is 70 or higher, including while walking. Stress 69 does not wash.
4. A waiter washes after their class wait: living Upper more than 15 game seconds, living Mid more than 25 game seconds, staff and street more than 5 game minutes. A living Lower waiter does not wash from waiting.
5. An elevator landing washes when at least one waiter on that landing has crossed their wait.
6. A room washes when it is sick, unpowered, dry, below condition 40, or maid-dirty for more than 48 in-game hours.
7. Existing badges, dirt tint, blackout tint, and thought bubbles stay visible.
8. Off-screen targets keep their problem state and draw the wash when scrolled into view.
9. Saves keep the dirt clock. An older dirty save starts that clock at load.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Visibility | Always on while the problem exists |
| Overly stressed | Stress 70 or higher, including while walking |
| Long line | Waiter past that role's elevator-wait stress start |
| Living Lower wait | No wait wash. Landing washes only if someone else on it crossed their wait |
| Stuck | Wash immediately with the thought bubble |
| Failing | Condition below 40, including broken |
| Dirt | Maid-service rooms only, after more than 48 in-game hours |
| Look | Translucent red pulse wash on the person, landing, or room |
| Approach | One overlay layer reads current problems and draws on-screen washes |
| Dirt clock | Starts when the room first needs maid service. Extra clean work keeps the original time. Cleaning clears it |
| Old dirty save | Missing dirt clock starts at load |
| Price | Price badges stay. A price-only room does not wash |

## 3. Current behavior

People already store `Stress` from 0 to 100. `AgentSystem.IsMovementStuck` is true when a person is `Moving`, has a goal, and has an empty or exhausted path. Stuck people retry every 5 game minutes and show elevator or stairs thought bubbles.

Elevator wait stress starts at different times. Living tenants use `TenantClassStress`: Upper more than 15 game seconds, Mid more than 25 game seconds, Lower never. Staff, street, and other non-living roles use `AgentSystem.ShouldApplyElevatorWaitStress`, which starts after 5 game minutes.

Rooms already expose sick, power, and water issues through `RoomIssueRules`. Condition below 70 stresses occupants, below 40 pauses income, and 0 is broken. Hotels and venues become dirty through `QueueCleanWork`. There is no dirty-since time. Room issue badges, brown dirt tint, and blackout tint already mark some of these rooms. No red problem wash exists.

Absolute game minutes already use `clock.DayIndex * GameClock.MinutesPerDay + clock.MinuteOfDay`.

## 4. Overlay rules

A pure rules helper decides whether a person, landing, or room needs a wash. Presentation reads that helper. Simulation keeps owning the underlying state.

### People

Wash a visible person when `AgentSystem.IsMovementStuck` is true, or when `Stress >= 70`.

Do not wash a person only because they are waiting, unless the wait rule below is also true. A waiting person can still wash from stress 70.

### Waiters and landings

A waiter is a person in `WaitingAtElevator` with a shaft id.

Wash that waiter when `AgentSystem.ShouldApplyElevatorWaitStress` is true. That reuses the current class and role starts, including the living Lower exemption.

Wash a landing, meaning one shaft on one floor, when any waiter on that shaft and floor currently needs the wait wash.

### Rooms

Wash a room when any of these is true:

- `room.Sick`
- `RoomIssueRules.LacksPower(room)`
- `RoomIssueRules.LacksWater(room, waterPressure)`
- `room.Condition < 40`
- the room is maid-dirty and elapsed game minutes since it became dirty are greater than 2,880

A price-only issue does not wash. Several problems on one room still produce one wash.

### Dirt clock

`QueueCleanWork` starts the dirt clock the first time the room becomes dirty, stamped with the current absolute game minutes. Later clean work on an already dirty room keeps the original start time. `ClearDirty` clears the clock.

Elapsed time uses absolute game minutes, so pause and tower speed follow the game clock.

Legacy dirty rooms with no clean minutes still materialize clean work through the existing maid path. When that happens, the dirt clock starts if it was unset.

## 5. Saves

`RoomSnapshotV1` stores `dirtySinceTotalMinutes`. Runtime unset is `-1`.

Capture writes the current clock. Restore loads it. Unity save JSON writes a missing field as `0`. A new tower starts at 6:00, so absolute minute 0 is not a live dirt stamp. If a restored room is dirty and the stored value is `<= 0`, set the clock to the load-time absolute game minutes. If the restored room is clean, the clock stays unset.

## 6. Presentation

Add a pooled overlay layer, following `RoomIssueBadgeLayer` and `AgentProblemBubbleLayer`.

- Person plate covers the sprite.
- Room plate covers the room rectangle.
- Landing plate covers that shaft cell on the waiting floor.
- One plate per target.

Color is a muted red in the same family as the crime and broken tints. Alpha pulses so the art underneath stays readable. `#FF00FF` stays key plate only.

Plates draw under issue badges and thought bubbles (`CutawayPresentation.IconSort`), so those icons stay visible. Viewport culling skips off-screen people, rooms, and landings. The wash stays visible at normal play zoom and does not use the far-zoom icon fade.

`TowerSimulation` syncs person and landing plates with the existing agent viewport. `TilemapTowerView` syncs room plates with the existing room viewport.

## 7. Systems and files

| Area | Change |
|---|---|
| `ProblemOverlayRules.cs` (new) | Person, wait, landing, room, and 48-hour dirt tests |
| `RoomInstance.cs` | Dirt clock start and clear |
| `SaveContracts.cs` / room snapshot restore | Persist `dirtySinceTotalMinutes` |
| `ProblemOverlayLayer.cs` (new) | Pooled red plates, cull, pulse |
| `TowerSimulation.cs` / `TilemapTowerView.cs` | Drive the overlay |
| Tests | Rule thresholds, dirt clock, save restore, plate cull |
| README | Note the always-on red problem wash |

## 8. Verification

Edit Mode, one test class at a time:

- Stuck person washes immediately.
- Stress 69 does not wash. Stress 70 washes, including while walking.
- Upper waiter washes after 15 game seconds. Mid after 25. Staff after 5 game minutes. Living Lower waiter does not.
- A landing washes when one waiter on it has crossed their wait.
- Sick, unpowered, dry, condition 39, and broken rooms wash. Condition 40 does not.
- A maid room washes after 48 in-game hours and not before. Cleaning clears it.
- A price-only room does not wash.
- Off-screen targets skip the plate.
- Save and load keep dirty-since. An old dirty save starts the clock at load.

Play Mode: a stuck or stressed person, a long elevator wait, and a problem room show the red wash. Badges and thought bubbles still show.

## 9. Later

Numeric rebalance stays the next preferred feature after this overlay. Demand and climate graphs, then visual polish, stay after that.
