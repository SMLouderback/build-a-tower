# Build-A-Tower — Elevator pass-through motion

**Date:** 2026-12-21
**Status:** Approved design, ready to implement
**Depends on:** `ElevatorSystem` floor-by-floor tick; `ElevatorCar.MinutesPerFloor` / `MinutesPerPassingFloor` / `DoorDwellMinutes`; `ElevatorCar.ContinuousFloor`; `CutawayPresentation.CarVisualFloor`; `ElevatorView` / `ElevatorTrafficAnimator.VisualFloor`
**Engine target:** Unity 6, desktop first

## 1. Goals

The car already skips door dwell on floors with no pickup or drop-off. Each floor-to-floor leg still uses ease-in-out, so the drawn car slows to a stop at every landing. Pass-through floors should keep moving. Ease-in-out belongs only on a real stop.

### Success criteria

1. On a later passing floor, the car moves at constant speed and does not slow at the landing.
2. On the approach to a pickup or drop-off, the car eases to a stop on that floor.
3. After the doors close, the car eases away from rest, then later passing floors stay linear.
4. Stop rules, door dwell, pass and approach times, and express speed stay as they are today.
5. Renderers keep reading `ElevatorCar.ContinuousFloor`. They do not keep a second travel clock.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Approach | Linear pass, eased stop (option 1) |
| Sim step | Still one floor at a time |
| Stop rules | Unchanged `WillStopAt` / `ShouldStop` |
| Pass time | `MinutesPerPassingFloor` 0.35 |
| Stop approach time | `MinutesPerFloor` 0.75 |
| Door dwell | `DoorDwellMinutes` 0.25 |
| Pass curve | Linear on every passing leg after the first departing leg |
| Stop curve | Ease-in-out when the next floor is a stop |
| Depart curve | Ease-in-out on the first moving leg after Idle, including after doors close |
| Adjacent stop | A one-floor hop whose next floor is a stop uses ease-in-out for that whole leg |
| Speed | `_speedMultiplier` and express `ExpressSpeedMultiplier` still divide travel time |
| Visual source | `ElevatorSystem.PublishMotion` remains the only writer of `ContinuousFloor` |
| Out of scope | Room popup drag, Tiers / build-menu labels, land purchase, stop-rule changes |

## 3. Motion

Work per moving leg. `Floor` is the floor the car has left until the leg completes.

1. If the car is not `Moving`, or travel time is not positive, `ContinuousFloor` equals `Floor`.
2. Compute progress `t = StateMinutes / travelMinutes`, clamped to 0…1.
3. If this leg uses ease, replace `t` with `EaseInOutQuad(t)`.
4. `ContinuousFloor = Floor ± t` in the travel direction.

A leg uses ease when either of these is true:

- `WillStopAt(shaft, nextFloor)` is true for the floor this leg is approaching.
- The car started this leg from Idle, so it is leaving rest after a stop or a parked wait.

A later passing leg, started because the previous passing leg completed without a stop, uses linear `t`.

Halfway through a later passing floor, `ContinuousFloor` is about halfway between the two floors. Halfway through a stop approach, `ContinuousFloor` matches ease-in-out, which is slower near the ends.

## 4. Code

| Piece | Role |
|---|---|
| `ElevatorCar` | Add a per-leg ease flag set when `LegTravelMinutes` is chosen |
| `ElevatorSystem.TravelMinutesForNextFloor` | Keep current pass vs approach times |
| `ElevatorSystem` tick | Set the ease flag when a leg starts: true if next floor is a stop, or the car just left Idle |
| `ElevatorSystem.PublishMotion` | Linear `t` or `EaseInOutQuad(t)` from the ease flag |
| `CutawayPresentation.CarVisualFloor` | Same linear vs ease rule, so tests and fallbacks stay aligned |
| `ElevatorTrafficAnimator.VisualFloor` | Still returns `ContinuousFloor` |

`CarVisualFloor` takes the ease flag. Callers that mean a stop approach pass true. Callers that mean a later passing floor pass false.

## 5. Tests

Keep the existing pass-faster and stop-approach timing tests in `ElevatorTests`.

Add Edit Mode checks:

1. Halfway through a later passing floor, `ContinuousFloor` is about halfway, not the old ease value.
2. Halfway through a stop approach, `ContinuousFloor` still matches `EaseInOutQuad(0.5)`.
3. After a stop, the first departing leg eases. A following passing leg is linear.
4. `CarVisualFloor` matches those same halfway values.

Unity Edit Mode needs a heads-up before the editor is opened, focused, recompiled, or used for tests.

## 6. Success check

In Play Mode, a car riding past empty floors keeps a steady pace. It slows only into a floor where someone boards or leaves, then eases away after the doors close.
