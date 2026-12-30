# Room Bubble Drag Design

**Status:** Approved section by section
**Date:** 2026-12-29
**Depends on:** selected-room bubble in `TowerHudController`, `RoomBubbleLayout`
**Engine target:** Unity 6000.4.7f1
**Out of scope:** saving the dragged position, close button, Tiers dock labels, changes to `HudFloatingPanel` or the Info and Build docks, changes to popup contents

## 1. Goal

Let the player drag the selected-room popup out of the way by its top bar, so it does not cover the next room they want to select.

### Success criteria

1. Every selected-room popup, including elevators, has a top bar showing the room name and a grip mark.
2. Dragging the top bar moves the popup. A plain click on the bar does not.
3. A dragged popup stays fixed on screen while the camera pans or zooms, and its pointer is hidden.
4. Selecting a different room or clearing the selection returns the popup to its default position.
5. A drag never selects or builds on the tower behind the popup.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Handle | New top bar on the popup |
| Next selection | Popup returns beside the newly selected room |
| Camera movement | Dragged popup stays pinned on screen |
| Pointer | Hidden once dragged |
| Elevators | Draggable like every other room |
| Bar contents | Room name moved up from the first status line, plus a grip mark |
| Approach | Separate drag-state helper |

## 3. Current behavior

`TowerHudController.DrawSelectedRoomBubble` draws a 280px-wide IMGUI popup above or below the selected room, with an 8px screen margin and a small tail pointing at the room. Elevator popups park at the side of the screen without a tail and hide while the shaft is resized. The first status line is `"{displayName} #{InstanceId}"` from `BuildController.GetSelectionSummary`. `ContainsGuiPoint` treats `_roomBubbleRect` as HUD.

## 4. Behavior

- The top bar is 24px tall and spans the popup width. The first status line is removed from the body and drawn in the bar. A grip mark sits at the right end.
- Left mouse down on the bar arms a drag. Moving 4px or more from the press point starts it. Releasing before that leaves the popup unchanged.
- While dragging, the popup follows the mouse, keeping the offset from the press point.
- After release, the dropped position is kept on screen. Camera pans and zooms do not move it.
- A dragged popup draws the parked chrome with no tail.
- The dragged rectangle is clamped so the whole popup stays inside the screen with an 8px margin. If the popup is larger than the screen on an axis, that axis is pinned to the margin. The clamp is reapplied each frame, so a change in popup height or screen size keeps it on screen.
- When the selected room's `InstanceId` differs from the one the state holds, or no room is selected, the state resets to the default placement.
- If the elevator popup is hidden during a shaft resize, the state is kept and the popup reappears at its dropped position.
- While a drag is armed or active, `ContainsGuiPoint` returns true for every point.
- If the left mouse button is no longer held and no release event arrived, the press ends as if released.
- The dropped position is never saved.

## 5. Architecture

`RoomBubbleDragState` is a plain C# class in `Assets/Scripts/UI/`. It has no IMGUI dependency.

- `Sync(int? roomId)` resets when the room changes or is absent.
- `Press(Vector2 mouse, Vector2 popupOrigin)` arms a drag.
- `Move(Vector2 mouse)` starts the drag past 4px and updates the position.
- `Release()` ends the press and keeps a dragged position.
- `IsPressed` is true while armed or dragging.
- `IsMoved` is true once the popup has been dragged.
- `Place(Rect defaultRect, float screenW, float screenH)` returns `defaultRect` when not moved, otherwise the clamped dropped rectangle with `defaultRect`'s size.

`TowerHudController` owns one instance. Each frame it syncs the selection, computes the default rectangle, resolves the final rectangle through `Place`, draws the bar, and forwards mouse events. `ContainsGuiPoint` also returns true while `IsPressed`.

## 6. Look

The bar uses the existing brown popup palette, slightly lighter than `RoomBubbleLayout.PanelColor`, with the same outline. The room name is left-aligned and clipped before the grip mark. `#FF00FF` is not used.

## 7. Testing

Edit Mode tests for `RoomBubbleDragState`:

- A press and release under 4px leaves the default placement.
- A drag of 4px or more moves the popup by the mouse delta.
- The dropped position holds when the default rectangle changes.
- The dropped rectangle is clamped inside the screen margin.
- Syncing a different room or no room resets to the default placement.
- Syncing the same room keeps the dropped position.

Existing `RoomBubbleLayoutTests` still pass.

Play Mode: select a room, drag the popup by its bar, pan the camera, then select another room and confirm the popup returns beside it. Drag an elevator popup once.
