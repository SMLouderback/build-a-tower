# Tower Movement Rebalance Design

**Status:** Approved section by section
**Date:** 2026-12-28
**Depends on:** smart elevator routing (`ElevatorRouting`, `TransitRouter`, wait rescore), stair over-cap stress, tenant-class elevator-wait stress, viewport culling, `RoomIssueBadgeLayer` pooled overhead icons
**Engine target:** Unity 6000.4.7f1
**Out of scope:** red problem overlay for stuck or overly stressed people, long elevator lines, sick/unpowered/dry/failing rooms, and rooms dirty more than 48 in-game hours; same-floor walk stress; putting walk stress into the trip score; multi-car shafts

## 1. Goals

Stop one elevator from filling while a nearby shaft sits idle. Make a long walk to or from an elevator add stress, until the person refuses that walk. When they refuse and have no shorter legal path, stay where they are, show why, and try again so a newly opened path can start them moving.

### Success criteria

1. A waiter leaves a long line for an idle shaft when that whole trip scores at least 10% better, after the new wait weight, recheck interval, and cooldown.
2. Stairs still win for trips of 3 floors or fewer when a stairs path exists. Express shafts keep the 2.5× wait and speed advantage.
3. Upper, Mid, and Lower people gain walk stress on elevator walks past 16, 20, and 24 path cells, and refuse a walk at 28, 32, and 36.
4. A refused person with no shorter path stays on the current cell, keeps the destination, gains stuck stress, and retries every 5 game minutes.
5. That person shows a flashing thought bubble with an elevator sign, a stairs sign, or both, until they start moving again.
6. Staff ignore walk stress. Staff still get a stuck bubble when they have no path.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Approach | Keep the current trip score. Raise wait weight. Switch sooner. Add walk stress and refuse on elevator walks. |
| Idle shaft | Leave a long line when the whole trip is better, even if the walk is a bit longer |
| Wait weight | `WaitWeight` 3 → 8 |
| Waiter recheck | Every 4 game minutes |
| Switch threshold | Alternate score at least 10% better |
| Switch cooldown | 8 game minutes |
| Stairs | Unchanged: trips of 3 floors or fewer use stairs when a stairs path exists |
| Express | Unchanged: lobby and sky-lobby stops, 2.5× faster wait estimate and travel |
| Walk stress who | Residents, hotel guests, office workers, visitors, and shoppers. Staff exempt |
| Walk stress class | Living tenants use home-room `TenantClass`. Visitors and shoppers map from wealth: Street/Basic → Lower, Mid → Mid, Upper/Premium → Upper |
| Which walks | Elevator-related walks only, each scored on its own: walk to a shaft, walk from a shaft, and a transfer-floor walk between shafts |
| Comfort / refuse | Upper 16 / 28, Mid 20 / 32, Lower 24 / 36 path cells |
| Stress per extra cell | 5 |
| Refuse outcome | Replan to a closer elevator, express stop, or legal stairs. If none, stay on the current cell |
| Stay-put retry | Keep destination. Retry every 5 game minutes, same interval as `PathStuckReplanIntervalMinutes` |
| Thought bubbles | This build. Elevator and/or stairs menu icons above the head |
| Red problem overlay | Later slice |

## 3. Current behavior

`TransitRouter.TryPlanTrip` scores each serving shaft as walk cells plus `WaitWeight` × wait estimate. `WaitWeight` is 3. Waiters rescore every 10 game minutes and switch only when another shaft is 25% better, with a 30-minute cooldown. Wait is cheap next to walk, so a closer busy shaft beats an idle neighbor.

Walk length already uses path cell count (`toShaft.Count`, `fromShaft.Count`), which includes the start cell and the goal cell.

A person with no usable path calls `StallInPlace`: empty path, keep `GoalCell`, hold the current cell. `RecoverIfPathStuck` retries every 5 game minutes. Stuck people gain `StressGainPerSecond` (12). People do not currently show stress or stuck icons.

## 4. Shaft choice

Keep the score:

```
walkCost = entry walk cells + exit walk cells
waitEstimate = (queueAhead + sameWayPassengers) / 10 × 2
             + 1.5 if the car is busy or going the other way
score = walkCost + WaitWeight × waitWeightScale × waitEstimate
```

Express still divides the wait estimate by 2.5. Research `waitWeightScale` still applies. Service-shaft role adjust stays: staff −20, others +80.

New constants:

| Constant | Value |
|---|---|
| `WaitWeight` | 8 |
| `RescoreIntervalGameMinutes` | 4 |
| `SwitchImproveRatio` | 0.10 |
| `SwitchCooldownGameMinutes` | 8 |

New trips use the same score immediately. A waiter leaves the current line only when the alternate score is at least 10% better and the cooldown has elapsed.

Stairs preference, hybrid elevator-plus-stairs, transfer itineraries, and stair over-cap stress stay as they are. A candidate whose elevator walk is at or past that person's refuse length is illegal for that person and is skipped.

## 5. Walk stress

Staff roles `Maid`, `Handyman`, `Security`, and `Doctor` ignore walk stress and never refuse an elevator walk for length. `Criminal` is unchanged by this slice.

Everyone else uses a walk band:

- Office worker, hotel guest, condo resident: `TenantClass` from the home room through `VpsfCatalog`.
- Street visitor: Lower.
- Event visitor: Mid.
- Any other shopper or visitor without a living home room: Street/Basic → Lower, Mid → Mid, Upper/Premium → Upper.

Walk cells are the path cell count already used as walk cost.

| Class | Stress starts after | Refuse at or above |
|---|---:|---:|
| Upper | 16 | 28 |
| Mid | 20 | 32 |
| Lower | 24 | 36 |

A walk of length `n` adds `5 × max(0, n − start)` stress, capped so the person's stress does not exceed 100. Apply that stress once, when the person begins that elevator-related walk. A walk shorter than or equal to the start length adds 0. Same-floor walks and stairs legs do not use this rule. Existing stair over-cap stress stays.

If any elevator-related walk on a candidate is at or above the refuse length, skip that candidate. That includes the walk to the shaft, the walk from the shaft, and a transfer-floor walk. If stairs are legal for the trip, they may still be used. If no remaining candidate exists, the trip fails.

Existing `TryPlanTrip` overloads that omit a walk band treat the caller as a street visitor, which maps to Lower. Plan and replan from `AgentSystem` pass the person's real band. Staff pass an exempt band.

A walk of refuse length is refused, so the person never takes the walk that would have added 60. The longest walk they will take is one cell under refuse.

## 6. Stay put and retry

When planning or replanning fails because every remaining elevator walk is too long, or because no path exists:

- Stay on the current cell. Do not return to the lobby. Do not walk part of a refused path.
- Keep `GoalCell`.
- Use the existing stall: `Moving`, empty path, `IsMovementStuck`.
- Keep gaining stuck stress at the current stuck rate.
- Retry `ReplanTrip` every 5 game minutes.

If a closer elevator, express stop, or stairs path appears, the next retry starts them moving. The thought bubble clears when they have a non-empty path again.

Do not add a separate rebuild-time replan in this slice. The 5-minute retry is the recovery path, matching current stuck recovery.

## 7. Thought bubbles

Add a pooled overhead icon layer for people, following `RoomIssueBadgeLayer`: viewport cull, pooled `SpriteRenderer`s, pulse, zoom alpha from `CutawayPresentation.IconAlpha`.

Show the bubble when a person is movement-stuck: `Moving`, has a goal, and has an empty path. That covers walk refusal and any other no-path stall.

Signs:

- Elevator sign (`Resources/Art/Menu/elevator_normal`): the trip is more than 3 floors, or the remaining problem is a missing shaft or a refused elevator walk.
- Stairs sign (`Resources/Art/Menu/stairs`): the trip is 3 floors or fewer and no stairs path exists.
- Both signs: the trip is 3 floors or fewer and neither a stairs path nor a usable elevator path exists.

Staff show the bubble when stuck with no path. Walk-stress refusal does not apply to staff.

The bubble sits above the head, uses the existing square menu art, and stays inside the tower cutaway look. `#FF00FF` remains key plate only.

Clear the bubble as soon as the person is no longer movement-stuck. Off-screen people keep the stuck state and show the bubble when scrolled into view.

## 8. Systems and files

| Area | Change |
|---|---|
| `ElevatorRouting.cs` | New wait, recheck, switch, and cooldown constants |
| `WalkStressRules.cs` (new) | Band lookup, start/refuse lengths, extra-cell stress, refuse test |
| `TransitRouter.cs` | Skip elevator candidates whose walks meet the refuse length; accept walk band on plan |
| `AgentSystem.cs` | Pass walk band into plan/replan; apply walk stress when an elevator walk begins; keep 5-minute stall retry |
| `Agent.cs` | Store stall flags for elevator sign, stairs sign, or both |
| `AgentProblemBubbleLayer.cs` (new) | Pooled elevator/stairs thought bubbles |
| `AgentView.cs` / `TowerSimulation.cs` | Drive the bubble layer with the existing viewport |
| Tests | Shaft switch with new thresholds; walk refuse and stress; stay-put retry; bubble sign choice |
| README | Note wait-weighted shaft choice, walk stress, stay-put retry, and problem bubbles |

## 9. Verification

Edit Mode, one test class at a time:

- Two shafts, crowded first and idle second: planner and waiter pick the idle shaft under the new weight and 10% switch rule.
- Stairs trips of 3 floors or fewer still stairs-only when a stairs path exists.
- Upper refuses a 28-cell elevator walk and accepts 27, adding 55 stress. Mid and Lower match 32 / 36.
- Staff take a 36-cell elevator walk with no walk stress.
- No remaining legal path: person stays on the current cell, keeps the goal, and retries after 5 game minutes.
- After a closer shaft is added, the next retry starts movement.
- Bubble signs: elevator, stairs, or both, matching the rules in section 7. Bubble clears when a path exists.

Play Mode: morning office load uses both shafts; a room far from the only elevator produces walk stress or refusal; a refused person shows the matching bubble; building a closer shaft or stairs lets the retry start them moving.

## 10. Later

The red flash overlay remains the next slice after this build: stuck or overly stressed people, long elevator lines, sick/unpowered/dry/failing rooms, and rooms dirty more than 48 in-game hours.
