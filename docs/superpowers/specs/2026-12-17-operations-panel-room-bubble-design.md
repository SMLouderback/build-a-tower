# Build-A-Tower — Operations panel and room selection bubble

**Date:** 2026-12-17
**Status:** Approved design, ready to implement
**Depends on:** `CleanMode` / `CleanModeRules`; `CrimeSystem` guard and patrol decay; `ResearchEffects.CrimeSuppressionMultiplier`; staff stepper in `TowerHudController`; top-bar Research panel
**Engine target:** Unity 6, desktop first. The zoom gesture must stay free for a later two-finger touch.

## 1. Goals

The room Info panel scrolls on the same mouse wheel that zooms the tower, so staff counts and housekeeping depth are easy to miss. Move tower-wide policies to one Operations button. Show the selected room’s facts and per-room controls in a bubble on that room.

### Success criteria

1. The mouse wheel zooms the tower while the pointer is over Operations, the selection bubble, or the Info panel.
2. Housekeeping depth (Quick, Normal, Deep) and security stance (Friendly, Standard, Aggressive) are set from the Operations panel, not from a selected room.
3. Selecting a room hides the Info panel and opens a bubble on that room. Clearing the selection closes the bubble and shows the Info panel again for tool and catalog help.
4. The bubble does not scroll. If it would leave the screen, status lines drop before staff, price, power, or elevator controls.
5. Friendly, Standard, and Aggressive change guard and patrol crime suppression and, while a guard is on duty, how fast stress falls. Standard matches today’s crime and stress rates.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Global controls | One top-bar **Operations** button, same open/close pattern as Research |
| Housekeeping | Existing `CleanMode`: Quick, Normal, Deep |
| Security | Three stances: Friendly, Standard, Aggressive. Default **Standard** |
| Security rule | Multiply each on-duty guard and each patrol. Research still stacks on top |
| No guards | Stance changes neither crime nor stress fall |
| Room UI | Bubble replaces the Info panel while a room is selected |
| Bubble contents | Status lines, staff count, price, power, elevator, trophies, doctor wait |
| Bubble motion | No scroll. Zoom gesture is not consumed |
| Overflow | Drop status lines first. Keep staff, price, power, and elevator controls |
| Visual | Warm wood and concrete HUD family. Buttons at least 36px tall. No magenta, no pink |
| Older saves | Missing stance loads as Standard |

## 3. Security stance

`SecurityStance` is `Friendly`, `Standard`, or `Aggressive`.

`SecurityStanceRules` holds the numbers. The HUD does not invent them.

### 3.1 Crime

Apply the multiplier only to the staffed-guard baseline and to patrol decay (including the half-strength adjacent floors). Do not multiply fire-station decay, natural decay, shop raise, hotel raise, or criminal raise.

| Stance | Multiplier |
|---|---|
| Friendly | 0.70 |
| Standard | 1.00 |
| Aggressive | 1.40 |

`ResearchEffects.CrimeSuppressionMultiplier` still multiplies the combined decay after that split, which is what it does today (security plus fire). When `totalStaffedSecurityWorkers` is 0, the stance multiplier is 1 for both the guard term and any patrol decay passed into that tick.

Four friendly guards suppress `4 × 0.70 = 2.80` staff-equivalents. Two aggressive guards suppress `2 × 1.40 = 2.80`.

### 3.2 Stress fall

`AgentSystem` decays stress at `StressDecayPerSecond` (4) per game minute while an agent is neither stuck nor waiting on an elevator. A once-a-day stress bump would be gone in a few minutes, so the stance scales that existing fall.

While `CountStaffedSecurity > 0`:

| Stance | Stress-fall multiplier |
|---|---|
| Friendly | 1.35 |
| Standard | 1.00 |
| Aggressive | 0.65 |

Elevator-wait gain, stuck gain, crime-proximity gain, and the daily crime-stress pulse stay on their current formulas. With zero staffed guards, the stress-fall multiplier is 1.

## 4. Operations panel

The button sits in the top bar beside Research. It is always available.

* Closed label: `▶ Operations`
* Open label: `▼ Operations`
* Opening Operations closes Research, Maps, Goals, the reward book, and the info dropdown.
* Opening any of those closes Operations.
* A click on the tower, or on another top button, closes Operations.

The panel hangs under the button, clamped like the Research panel. It does not scroll. Contents:

1. Housekeeping row: Quick, Normal, Deep. Writes `HealthSystem.CleanMode`.
2. Security row: Friendly, Standard, Aggressive. Writes the tower stance.
3. One sentence for the active stance:
   * Friendly: guards suppress less crime and stress fades faster.
   * Standard: guards work as they do today.
   * Aggressive: guards suppress more crime and stress lingers.

The wheel is not consumed while the pointer is over this panel.

Remove `DrawCleanModeButtons` from the selected-room path. Housekeeping rooms no longer show those three buttons.

## 5. Selection bubble

Selecting a room hides the Info panel and opens one bubble anchored to that room. Clearing the selection closes the bubble. The Info panel then shows tool and catalog help only.

The Info panel no longer uses `GUI.BeginScrollView`. Its catalog help is short enough to lay out directly.

The bubble is placed above the room’s screen rect, with a short tail aimed at the room. If it would cross the top edge, it flips below the room. It is clamped fully on screen.

A click inside the bubble does not clear the selection. Staff, price, power, and elevator actions call the same `BuildController` methods the Info panel uses today.

Contents, top to bottom:

1. Room name and the short status lines already produced for the selection (condition, rent or income, warnings, conference booking).
2. Staff count, for a staffed service, as the existing 0-through-max number buttons.
3. Price tiers, when the room is priced.
4. Power controls, when the room has them.
5. Elevator status and the maintenance button, for an elevator.
6. The trophy button, for the trophy room.
7. The waiting-on-a-doctor line, when the room is sick.

Housekeeping depth is not in the bubble.

If the measured height would leave the screen, drop status lines from the bottom of that block first. Never drop the staff buttons, price, power, or elevator controls to make room.

Visual: the same warm panel fill as the Info grip (`0.18, 0.16, 0.13` at high alpha), padding, and a light edge. Buttons use the top-bar button style and are at least 36 pixels tall. Magenta `#FF00FF` is not a surface color.

The bubble does not call `BeginScrollView` and does not `Use()` scroll-wheel events.

## 6. Persistence

Add `securityStance` (string, enum name) on `HealthSnapshotV1`, beside `cleanMode`.

* Capture writes `SecurityStance.ToString()`.
* Restore: null or empty string is Standard. An unknown name throws `ArgumentException`, the same way an unknown clean mode does.
* `IsAbsent` does not treat a missing stance as a reason to discard a health block that already has a clean mode. Older saves have no field; `JsonUtility` leaves it null, and restore maps that to Standard.

The stance is stored on `HealthSystem` next to `CleanMode` so one snapshot carries both tower policies.

## 7. Tests

Edit Mode:

* `SecurityStanceRules` returns 0.70, 1.00, and 1.40 for crime, and 1.35, 1.00, and 0.65 for stress fall.
* `CrimeSystem` with one staffed guard and no research: Friendly decay is 0.70× Standard, Aggressive is 1.40× Standard, on the guard baseline. Fire decay for the same tick does not change with stance.
* Research suppression still multiplies the tick when stance is not Standard.
* Zero staffed guards: stance does not change crime decay.
* Stress decay over a fixed game-minute step is 1.35×, 1.00×, and 0.65× when a guard is on duty, and 1× when none are.
* Health snapshot round-trip keeps Aggressive. A snapshot with a null stance restores Standard.

HUD behavior that can be asserted without a scene: Operations copy for each stance, and the bubble’s drop order (status lines drop before controls). Draw code stays behind those pure helpers.

## 8. Out of scope

* A new crime formula, coverage ceiling, or patrol-route AI.
* Changing Quick / Normal / Deep times or illness chances.
* Mobile touch implementation. Only keep the zoom gesture unclaimed.
* Per-room housekeeping or per-post security stance.
* Replacing the Info panel’s catalog help.
