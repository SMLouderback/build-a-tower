# Room Bubble Drag Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let the player drag the selected-room popup by a new top bar.

**Architecture:** `RoomBubbleDragState` is a plain C# class that owns press, drag, clamp, and reset rules. `TowerHudController` draws the top bar, forwards mouse events to one instance, and uses the resolved rectangle for drawing and hit-testing.

**Tech Stack:** Unity 6000.4.7f1, C#, IMGUI, NUnit Edit Mode tests, PowerShell.

**Spec:** `docs/superpowers/specs/2026-12-29-room-bubble-drag-design.md`

## Global Constraints

- All paths are relative to `Build-A-Tower`.
- Unity 6000.4.7f1.
- Top bar is 24px tall and spans the popup width. It shows the first status line and a grip mark on the right.
- Drag starts after moving 4px or more from the press point. Left mouse button only.
- Dragged popups stay pinned on screen and draw no tail.
- Dragged popups stay fully on screen with an 8px margin. An axis larger than the screen pins to the margin.
- A different selected room or no selection resets the popup. The position is never saved.
- Elevator popups are draggable. Hiding during a shaft resize keeps the dropped position.
- While a press is armed or active, `ContainsGuiPoint` returns true for every point.
- Use the existing brown popup palette. `#FF00FF` is key plate only.
- Do not change `HudFloatingPanel`, the Info and Build docks, or popup contents.
- Preserve unrelated uncommitted work. `Assets/Scripts/UI/TowerHudController.cs` has unrelated uncommitted bottom-HUD and graph changes. Stage only this feature's hunks and inspect `git diff --cached` before each commit.
- Use the existing Unity editor; do not start a second Unity instance.
- After editing scripts, run `unity command recompile --project-path .` and wait for compilation before testing.
- Run tests from `Build-A-Tower`: `unity command run_tests --mode editor --filter <ClassName> --project-path . --timeout 180`. One class filter per command. Do not start Play Mode during tests.
- Include Unity-generated `.meta` files when committing new scripts.
- Use 4-space indentation and end files with a newline.
- Do not push.

## Review Focus

1. A click on the bar under 4px does not move the popup or hide its tail. Task 1.
2. A dropped popup holds its screen position when the default rectangle moves. Task 1.
3. Selecting another room or clearing the selection resets the popup. Task 1 and Task 2.
4. The elevator resize early return does not reset the drag state. Task 2.
5. A drag cannot fall through to world selection, and a missed release cannot leave input blocked. Task 2.

## File map

- Create `Assets/Scripts/UI/RoomBubbleDragState.cs`: drag rules.
- Create `Assets/Tests/EditMode/RoomBubbleDragStateTests.cs`: drag rule tests.
- Modify `Assets/Scripts/UI/TowerHudController.cs`: top bar, event forwarding, placement, hit-testing.
- Modify `README.md`.

---

### Task 1: Drag state

**Files:**
- Create: `Assets/Scripts/UI/RoomBubbleDragState.cs`
- Test: `Assets/Tests/EditMode/RoomBubbleDragStateTests.cs`

**Interfaces:**
- Produces: `RoomBubbleDragState.DragThreshold = 4f`, `RoomBubbleDragState.Margin = 8f`
- Produces: `void Sync(int? roomId)`
- Produces: `void Press(Vector2 mouse, Vector2 popupOrigin)`
- Produces: `void Move(Vector2 mouse)`
- Produces: `void Release()`
- Produces: `bool IsPressed`, `bool IsMoved`
- Produces: `Rect Place(Rect defaultRect, float screenW, float screenH)`

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/RoomBubbleDragStateTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class RoomBubbleDragStateTests
    {
        static readonly Rect Default = new(100f, 100f, 280f, 200f);

        static RoomBubbleDragState State()
        {
            var state = new RoomBubbleDragState();
            state.Sync(7);
            return state;
        }

        static void Drag(RoomBubbleDragState state, Vector2 delta)
        {
            var start = new Vector2(120f, 110f);
            state.Press(start, Default.position);
            state.Move(start + delta);
            state.Release();
        }

        [Test]
        public void Click_under_threshold_keeps_default_placement()
        {
            var state = State();
            Drag(state, new Vector2(3f, 0f));
            Assert.IsFalse(state.IsMoved);
            Assert.IsFalse(state.IsPressed);
            Assert.AreEqual(Default, state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Drag_moves_popup_by_mouse_delta()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            Assert.IsTrue(state.IsMoved);
            Assert.AreEqual(new Rect(150f, 130f, 280f, 200f), state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Drag_starts_at_exactly_the_threshold()
        {
            var state = State();
            Drag(state, new Vector2(4f, 0f));
            Assert.IsTrue(state.IsMoved);
        }

        [Test]
        public void Dropped_position_holds_when_default_moves()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            var panned = new Rect(400f, 300f, 280f, 220f);
            Assert.AreEqual(new Rect(150f, 130f, 280f, 220f), state.Place(panned, 1280f, 720f));
        }

        [Test]
        public void Dropped_position_is_clamped_inside_margin()
        {
            var state = State();
            Drag(state, new Vector2(5000f, 5000f));
            Assert.AreEqual(new Rect(992f, 512f, 280f, 200f), state.Place(Default, 1280f, 720f));

            var other = State();
            Drag(other, new Vector2(-5000f, -5000f));
            Assert.AreEqual(new Rect(8f, 8f, 280f, 200f), other.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Oversized_popup_pins_to_margin()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            var tall = new Rect(100f, 100f, 280f, 900f);
            Assert.AreEqual(8f, state.Place(tall, 1280f, 720f).y);
        }

        [Test]
        public void Same_room_keeps_and_other_room_resets()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            state.Sync(7);
            Assert.IsTrue(state.IsMoved);
            state.Sync(8);
            Assert.IsFalse(state.IsMoved);
            Assert.AreEqual(Default, state.Place(Default, 1280f, 720f));
        }

        [Test]
        public void Clearing_selection_resets_and_ends_press()
        {
            var state = State();
            state.Press(new Vector2(120f, 110f), Default.position);
            state.Move(new Vector2(200f, 200f));
            Assert.IsTrue(state.IsPressed);
            state.Sync(null);
            Assert.IsFalse(state.IsPressed);
            Assert.IsFalse(state.IsMoved);
        }

        [Test]
        public void Second_drag_continues_from_dropped_position()
        {
            var state = State();
            Drag(state, new Vector2(50f, 30f));
            var current = state.Place(Default, 1280f, 720f);
            state.Press(new Vector2(160f, 140f), current.position);
            state.Move(new Vector2(170f, 140f));
            state.Release();
            Assert.AreEqual(160f, state.Place(Default, 1280f, 720f).x);
        }
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command recompile --project-path .`

Expected: compile error because `RoomBubbleDragState` does not exist.

- [ ] **Step 3: Write minimal implementation**

Create `Assets/Scripts/UI/RoomBubbleDragState.cs`:

```csharp
using UnityEngine;

namespace BuildATower
{
    /// <summary>Drag placement for the selected-room popup. Holds no saved state.</summary>
    public sealed class RoomBubbleDragState
    {
        public const float DragThreshold = 4f;
        public const float Margin = 8f;

        int? _roomId;
        Vector2 _pressMouse;
        Vector2 _offset;
        Vector2 _position;
        bool _dragging;

        public bool IsPressed { get; private set; }
        public bool IsMoved { get; private set; }

        public void Sync(int? roomId)
        {
            if (roomId == _roomId) return;
            _roomId = roomId;
            IsPressed = false;
            IsMoved = false;
            _dragging = false;
            _position = default;
        }

        public void Press(Vector2 mouse, Vector2 popupOrigin)
        {
            if (!_roomId.HasValue) return;
            IsPressed = true;
            _dragging = false;
            _pressMouse = mouse;
            _offset = mouse - popupOrigin;
        }

        public void Move(Vector2 mouse)
        {
            if (!IsPressed) return;
            if (!_dragging && (mouse - _pressMouse).magnitude < DragThreshold) return;
            _dragging = true;
            IsMoved = true;
            _position = mouse - _offset;
        }

        public void Release()
        {
            IsPressed = false;
            _dragging = false;
        }

        public Rect Place(Rect defaultRect, float screenW, float screenH)
        {
            if (!IsMoved) return defaultRect;
            var maxX = Mathf.Max(Margin, screenW - Margin - defaultRect.width);
            var maxY = Mathf.Max(Margin, screenH - Margin - defaultRect.height);
            return new Rect(
                Mathf.Clamp(_position.x, Margin, maxX),
                Mathf.Clamp(_position.y, Margin, maxY),
                defaultRect.width,
                defaultRect.height);
        }
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command recompile --project-path .`

Run: `unity command run_tests --mode editor --filter RoomBubbleDragStateTests --project-path . --timeout 180`

Expected: PASS, 9/9.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/UI/RoomBubbleDragState.cs Assets/Scripts/UI/RoomBubbleDragState.cs.meta Assets/Tests/EditMode/RoomBubbleDragStateTests.cs Assets/Tests/EditMode/RoomBubbleDragStateTests.cs.meta
git commit -m "feat: add room popup drag state"
```

---

### Task 2: Wire the top bar into the HUD

**Files:**
- Modify: `Assets/Scripts/UI/TowerHudController.cs`
- Modify: `README.md`

**Interfaces:**
- Consumes: `RoomBubbleDragState` from Task 1
- Consumes: existing `DrawSelectedRoomBubble`, `DrawRoomBubbleChrome`, `DrawRoomBubbleChromeParked`, `DrawRoomBubbleOutline`, `EnsureWhiteTex`, `_whiteTex`

- [ ] **Step 1: Add the state and hit-testing**

Next to `Rect _roomBubbleRect;`:

```csharp
readonly RoomBubbleDragState _roomBubbleDrag = new();
```

In `ContainsGuiPoint`, add as the first term:

```csharp
_roomBubbleDrag.IsPressed ||
```

At the top of `Update()`, before `if (build == null) return;`:

```csharp
if (_roomBubbleDrag.IsPressed && !Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0))
    _roomBubbleDrag.Release();
```

- [ ] **Step 2: Sync the selection**

In `DrawSelectedRoomBubble`, replace:

```csharp
_roomBubbleRect = default;
var room = build.SelectedRoom;
if (room == null)
    return;
```

with:

```csharp
_roomBubbleRect = default;
var room = build.SelectedRoom;
_roomBubbleDrag.Sync(room?.InstanceId);
if (room == null)
    return;
```

Leave the elevator resize early return after this, so a hidden elevator popup keeps its state.

- [ ] **Step 3: Move the room name into the bar**

After `const float tailGap = 6f;` add:

```csharp
const float barH = BuildDockGripHeight;
```

Replace the status-line and height calculation with:

```csharp
var statusLines = CollectSelectedRoomStatusLines(stars, agents);
var barTitle = statusLines.Count > 0 ? statusLines[0] : string.Empty;
if (statusLines.Count > 0)
    statusLines.RemoveAt(0);
var controlsH = EstimateSelectedRoomBubbleControlsHeight(row, bubbleBtnH);
var reserved = controlsH + bubblePad * 2f + barH;
var maxContentH = Screen.height - margin * 2f;
var budget = RoomBubbleLayout.StatusLineBudget(maxContentH, row, reserved);
var shown = RoomBubbleLayout.VisibleStatusLines(statusLines, budget);

var statusH = shown.Count * row;
var contentH = statusH + controlsH + (shown.Count > 0 && controlsH > 0f ? 4f : 0f);
var bubbleH = barH + bubblePad * 2f + contentH;
```

- [ ] **Step 4: Resolve placement and handle input**

Replace the block from `_roomBubbleRect = new Rect(bubbleX, bubbleY, bubbleWidth, bubbleH);` through `var cy = _roomBubbleRect.y + bubblePad;` with:

```csharp
var defaultRect = new Rect(bubbleX, bubbleY, bubbleWidth, bubbleH);
_roomBubbleRect = _roomBubbleDrag.Place(defaultRect, Screen.width, Screen.height);
HandleRoomBubbleDrag();
_roomBubbleRect = _roomBubbleDrag.Place(defaultRect, Screen.width, Screen.height);

if (drawTail && !_roomBubbleDrag.IsMoved)
    DrawRoomBubbleChrome(_roomBubbleRect, roomGui, placeBelow);
else
    DrawRoomBubbleChromeParked(_roomBubbleRect);

DrawRoomBubbleBar(new Rect(_roomBubbleRect.x, _roomBubbleRect.y, _roomBubbleRect.width, barH), barTitle, label);

var cx = _roomBubbleRect.x + bubblePad;
var cy = _roomBubbleRect.y + barH + bubblePad;
```

- [ ] **Step 5: Add the input and bar helpers**

Add before `DrawRoomBubbleChromeParked`:

```csharp
void HandleRoomBubbleDrag()
{
    var e = Event.current;
    var id = GUIUtility.GetControlID(FocusType.Passive);
    var bar = new Rect(_roomBubbleRect.x, _roomBubbleRect.y, _roomBubbleRect.width, BuildDockGripHeight);
    switch (e.GetTypeForControl(id))
    {
        case EventType.MouseDown:
            if (e.button == 0 && bar.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                _roomBubbleDrag.Press(e.mousePosition, _roomBubbleRect.position);
                e.Use();
            }
            break;
        case EventType.MouseDrag:
            if (GUIUtility.hotControl == id && _roomBubbleDrag.IsPressed)
            {
                _roomBubbleDrag.Move(e.mousePosition);
                e.Use();
            }
            break;
        case EventType.MouseUp:
            if (GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                _roomBubbleDrag.Release();
                e.Use();
            }
            break;
    }

    if (GUIUtility.hotControl == id && !_roomBubbleDrag.IsPressed)
        GUIUtility.hotControl = 0;
}

void DrawRoomBubbleBar(Rect bar, string title, GUIStyle label)
{
    EnsureWhiteTex();
    var edge = new Color(0.42f, 0.38f, 0.32f, 0.95f);
    GUI.DrawTexture(bar, _whiteTex, ScaleMode.StretchToFill, false, 0f, new Color(0.26f, 0.23f, 0.19f, 0.98f), 0f, 0f);
    DrawRoomBubbleOutline(bar, edge);

    var style = new GUIStyle(label)
    {
        wordWrap = false,
        fontStyle = FontStyle.Bold,
        alignment = TextAnchor.MiddleLeft,
        clipping = TextClipping.Clip
    };
    GUI.Label(new Rect(bar.x + 8f, bar.y, bar.width - 40f, bar.height), title, style);

    var gripX = bar.xMax - 22f;
    for (var i = 0; i < 3; i++)
        GUI.DrawTexture(new Rect(gripX, bar.y + 7f + i * 4f, 12f, 2f), _whiteTex, ScaleMode.StretchToFill, false, 0f, edge, 0f, 0f);
}
```

- [ ] **Step 6: Update README**

After the red problem washes bullet in `README.md`, add:

```markdown
- Draggable room popup: drag the popup's top bar to move it aside. It stays put until another room is selected or the selection is cleared. Spec: `docs/superpowers/specs/2026-12-29-room-bubble-drag-design.md`
```

- [ ] **Step 7: Run tests**

Run: `unity command recompile --project-path .`

Run: `unity command run_tests --mode editor --filter RoomBubbleDragStateTests --project-path . --timeout 180`

Expected: PASS, 9/9.

Run: `unity command run_tests --mode editor --filter RoomBubbleLayoutTests --project-path . --timeout 180`

Expected: PASS.

- [ ] **Step 8: Play Mode check**

In `Assets/Scenes/TowerSandbox.unity`, using the existing editor: build a lobby and two rooms, select one, and confirm the top bar. Drag the bar aside, pan the camera, and confirm the popup stays put with no tail. Select the other room and confirm the popup returns beside it. Select an elevator and drag its popup once.

If real mouse input cannot be injected, drive `_roomBubbleDrag` through reflection for the placement checks and say so in the report. Save a screenshot under `Assets/Screenshots/` and leave it untracked. Stop Play Mode afterward.

- [ ] **Step 9: Commit**

Stage only the room-popup hunks of `TowerHudController.cs`. Build a patch containing just those hunks and apply it with `git apply --cached`, or stage a copy of the HEAD version with only these edits applied through `git hash-object -w` and `git update-index --cacheinfo`. Preserve the file's existing line endings.

```powershell
git add -- README.md
git diff --cached --stat
git commit -m "feat: let players drag the room popup by its top bar"
```

---

## Self-review notes

- Spec criteria 1-5 map to Tasks 1 and 2.
- `HandleRoomBubbleDrag` runs before the body controls and before the trailing `MouseDown` consume, so the bar receives its press.
- The fallback release skips the `GetMouseButtonUp` frame so the release frame stays blocked from world input.
