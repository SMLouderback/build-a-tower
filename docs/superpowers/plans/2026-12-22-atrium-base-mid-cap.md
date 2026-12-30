# Atrium Base, Middle, and Cap Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the single Atrium tool with Base, Middle, and Cap pieces, new 8×3 plates, stair-like atrium climbs at 6.25 over-cap stress, and lobby/sky-lobby-only comfort splits.

**Architecture:** Three `RoomTypeSO` ids drive placement, art, and menu. `TowerGrid` enforces stack match, Cap canopy, and bulldoze order. `TryApplyStairStep` shares one comfort chain for stairs and atrium. `TransferFloorProvider` returns lobby and sky lobby only.

**Tech Stack:** Unity 6000.4.7f1, C# Edit Mode NUnit.

## Global Constraints

- Spec: `docs/superpowers/specs/2026-12-22-atrium-base-mid-cap-design.md`.
- Ids: `leisure_atrium_base`, `leisure_atrium_mid`, `leisure_atrium_cap`. Size 8×3. Stars 3. Costs 200000 / 150000 / 200000.
- `ElevatorRouting.StairsComfortFloorSpan` stays 3. Stair over-cap stays 25. Atrium over-cap is 6.25.
- `#FF00FF` is key plate only. Menu icons stay warm architectural dollhouse.
- Give a heads-up before Unity takes focus, recompiles, plays, or runs tests.
- If the Build-A-Tower editor is already open, do not start a second batchmode Unity against the same project. Use editor MCP `run_tests` after the heads-up.
- Commits happen in the Build-A-Tower repo. Do not commit Escape parent files unless asked.
- Do not revert unrelated dirty dollhouse art.
- No save conversion.

## File map

| Path | Role |
|---|---|
| `Assets/Resources/Rooms/LeisureAtriumBase.asset` | Base type |
| `Assets/Resources/Rooms/LeisureAtriumMid.asset` | Middle type |
| `Assets/Resources/Rooms/LeisureAtriumCap.asset` | Cap type |
| `Assets/Resources/Rooms/LeisureAtrium.asset` | Delete after catalog swap |
| `Assets/Scripts/Core/AtriumStackRules.cs` | Piece ids, stack support, canopy, bulldoze block |
| `Assets/Scripts/Core/TowerGrid.cs` | Call stack/canopy/demolish rules; transfer floors drop atrium |
| `Assets/Scripts/Build/BuildController.cs` | Warning and refusal help lines |
| `Assets/Scripts/Transit/ElevatorRouting.cs` | `AtriumOverCapStressPerFloor` |
| `Assets/Scripts/Agents/AgentSystem.cs` | Shared chain; atrium 6.25; lobby/sky reset |
| `Assets/Scripts/Transit/TransferFloorProvider.cs` | Lobby and sky lobby only |
| `Assets/Scripts/Transit/StairSpanMath.cs` | Comment: lobby/sky only |
| `Assets/Scripts/UI/TowerHudController.cs` | Three menu loads |
| `Assets/Scripts/Rendering/RoomDollhouseArt.cs` | Three stems; drop stack-role switch |
| `Assets/Scripts/Rendering/DollhouseContextArt.cs` | `isAtrium` covers new ids |
| `Assets/Tests/EditMode/LeisureCatalogTests.cs` | Three assets |
| `Assets/Tests/EditMode/LeisureHudCatalogTests.cs` | Count 16 |
| `Assets/Tests/EditMode/AtriumStackPlacementTests.cs` | Stack, canopy, warning, demolish |
| `Assets/Tests/EditMode/AtriumTransitTests.cs` | New comfort and span |
| `Assets/Tests/EditMode/RoomDollhouseArtTests.cs` | New leaves |
| `Assets/Resources/Art/Dollhouse/atrium_base_8x3*.png` | Base faces |
| `Assets/Resources/Art/Dollhouse/atrium_mid_8x3*.png` | Middle faces |
| `Assets/Resources/Art/Dollhouse/atrium_cap_8x3*.png` | Cap faces |
| `Assets/Resources/Art/Menu/leisure_atrium_base.png` | Base icon |
| `Assets/Resources/Art/Menu/leisure_atrium_mid.png` | Middle icon |
| `Assets/Resources/Art/Menu/leisure_atrium_cap.png` | Cap icon |

---

### Task 1: Three atrium room assets and Leisure catalog

**Files:**
- Create: `Assets/Resources/Rooms/LeisureAtriumBase.asset`
- Create: `Assets/Resources/Rooms/LeisureAtriumMid.asset`
- Create: `Assets/Resources/Rooms/LeisureAtriumCap.asset`
- Modify: `Assets/Scripts/UI/TowerHudController.cs:840`
- Modify: `Assets/Tests/EditMode/LeisureCatalogTests.cs`
- Modify: `Assets/Tests/EditMode/LeisureHudCatalogTests.cs`
- Modify: `Assets/Tests/EditMode/RoomSizeRebalanceTests.cs:126`
- Delete: `Assets/Resources/Rooms/LeisureAtrium.asset` after the menu no longer loads it

**Interfaces:**
- Consumes: `RoomTypeSO`, `Resources.Load<RoomTypeSO>`
- Produces: menu ids `leisure_atrium_base`, `leisure_atrium_mid`, `leisure_atrium_cap`

- [ ] **Step 1: Write the failing catalog tests**

In `LeisureCatalogTests.cs`, replace `New_leisure_attractions_match_spec` atrium asserts with:

```csharp
AssertAtriumPiece(Load("LeisureAtriumBase"), "leisure_atrium_base", "Atrium Base", 200000);
AssertAtriumPiece(Load("LeisureAtriumMid"), "leisure_atrium_mid", "Atrium Middle", 150000);
AssertAtriumPiece(Load("LeisureAtriumCap"), "leisure_atrium_cap", "Atrium Cap", 200000);
Assert.IsNull(Load("LeisureAtrium"));

static void AssertAtriumPiece(RoomTypeSO so, string id, string display, int cost)
{
    Assert.IsNotNull(so, id);
    Assert.AreEqual(id, so.id);
    Assert.AreEqual(display, so.displayName);
    Assert.AreEqual(new Vector2Int(8, 3), so.size);
    Assert.AreEqual(3, so.requiredStars);
    Assert.AreEqual(cost, so.buildCost);
    Assert.AreEqual(IncomeModel.None, so.incomeModel);
    Assert.IsTrue(so.isAtrium);
    Assert.AreEqual(0, so.maxOccupants);
    Assert.IsTrue(so.allowAboveGround);
    Assert.IsFalse(so.allowBasement);
    Assert.AreEqual(BuildFamily.Leisure, so.ResolvedBuildFamily());
    Assert.IsFalse(ShopVisitRules.IsTrafficVenue(so));
}
```

In `LeisureHudCatalogTests.cs`, rename the test to `BuildMenuCatalogForTests_loads_sixteen_leisure_rooms`, expect count 16, and replace `"leisure_atrium"` with the three new ids.

In `RoomSizeRebalanceTests.cs`, replace `AssertFootprint("leisure_atrium", 8, 3);` with the three new ids.

- [ ] **Step 2: Run tests to verify they fail**

Heads-up first. Unity MCP `run_tests` filter `LeisureCatalogTests|LeisureHudCatalogTests|RoomSizeRebalanceTests`.
Expected: FAIL, missing assets / old count 14.

- [ ] **Step 3: Add the three assets and swap the menu load**

Copy `LeisureAtrium.asset` three times. Set names, ids, display names, and costs from the spec. Keep `isAtrium: 1`, size 8×3, stars 3, Leisure family.

In `TowerHudController.CollectMenuRoomButtons`, replace the `LeisureAtrium` load with:

```csharp
TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureAtriumBase"));
TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureAtriumMid"));
TryAddRoomButton(buttons, Resources.Load<RoomTypeSO>("Rooms/LeisureAtriumCap"));
```

Delete `LeisureAtrium.asset` and its `.meta`.

- [ ] **Step 4: Run tests to verify they pass**

Heads-up first. Same filter as Step 2.
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Resources/Rooms/LeisureAtriumBase.asset Assets/Resources/Rooms/LeisureAtriumMid.asset Assets/Resources/Rooms/LeisureAtriumCap.asset Assets/Resources/Rooms/LeisureAtrium.asset Assets/Resources/Rooms/LeisureAtrium.asset.meta Assets/Scripts/UI/TowerHudController.cs Assets/Tests/EditMode/LeisureCatalogTests.cs Assets/Tests/EditMode/LeisureHudCatalogTests.cs Assets/Tests/EditMode/RoomSizeRebalanceTests.cs
git commit -m "feat: replace single Atrium with Base, Middle, and Cap catalog rooms"
```

---

### Task 2: Stack placement, Cap canopy, warning, demolish block

**Files:**
- Create: `Assets/Scripts/Core/AtriumStackRules.cs`
- Create: `Assets/Tests/EditMode/AtriumStackPlacementTests.cs`
- Modify: `Assets/Scripts/Core/TowerGrid.cs` `CanPlace`, `CanPlaceStairs`, `CanPlaceElevator`, `CanPlaceScaffold`, `TryDemolishAt`
- Modify: `Assets/Scripts/Build/BuildController.cs` place and demolish help text

**Interfaces:**
- Consumes: `RoomTypeSO.id`, `RoomInstance.Origin` / `Size`, `TowerGrid.TryGetRoomAt`
- Produces:
  - `AtriumStackRules.IsAtriumPiece(RoomTypeSO)`
  - `AtriumStackRules.IsBaseOrMid(RoomTypeSO)`
  - `AtriumStackRules.IsCap(RoomTypeSO)`
  - `AtriumStackRules.CanPlacePiece(TowerGrid, RoomTypeSO, Vector2Int)`
  - `AtriumStackRules.CanopyBlocks(TowerGrid, IEnumerable<Vector2Int>)`
  - `AtriumStackRules.BlocksNonCapOnOpenStack(TowerGrid, RoomTypeSO, Vector2Int)`
  - `AtriumStackRules.DemolishBlockedByAtriumAbove(TowerGrid, RoomInstance)`

- [ ] **Step 1: Write the failing placement tests**

Create `Assets/Tests/EditMode/AtriumStackPlacementTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AtriumStackPlacementTests
    {
        [Test]
        public void Base_plus_cap_with_zero_middles_places()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
        }

        [Test]
        public void Middle_and_cap_stack_on_matching_base()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(MidSo(), new Vector2Int(0, 4), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 7), out _));
        }

        [Test]
        public void Middle_on_hotel_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(PadSo(), new Vector2Int(0, 1), out _));
            Assert.IsFalse(grid.CanPlace(MidSo(), new Vector2Int(0, 2)));
        }

        [Test]
        public void Cap_with_mismatched_x_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsFalse(grid.CanPlace(CapSo(), new Vector2Int(1, 4)));
        }

        [Test]
        public void Cap_canopy_blocks_room_stair_elevator_and_scaffold()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
            Assert.IsFalse(grid.CanPlace(PadSo(), new Vector2Int(0, 7)));
            Assert.IsFalse(grid.CanPlace(StairsSo(), new Vector2Int(0, 7)));
            Assert.IsFalse(grid.CanPlace(ElevatorSo(), new Vector2Int(0, 7)));
            Assert.IsFalse(grid.CanPlaceScaffold(new Vector2Int(0, 7)));
        }

        [Test]
        public void Hotel_on_base_places_and_later_cap_is_refused()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out _));
            Assert.IsTrue(AtriumStackRules.BlocksNonCapOnOpenStack(grid, PadSo(), new Vector2Int(0, 4)));
            Assert.IsTrue(grid.TryPlace(PadSo(), new Vector2Int(0, 4), out _));
            Assert.IsFalse(grid.CanPlace(CapSo(), new Vector2Int(0, 4)));
        }

        [Test]
        public void Bulldoze_cap_succeeds_base_waits_for_piece_above()
        {
            var grid = GridWithLobby();
            Assert.IsTrue(grid.TryPlace(BaseSo(), new Vector2Int(0, 1), out var bas));
            Assert.IsTrue(grid.TryPlace(CapSo(), new Vector2Int(0, 4), out _));
            Assert.IsFalse(grid.TryDemolishAt(bas.Origin, out _));
            Assert.IsTrue(grid.TryDemolishAt(new Vector2Int(0, 4), out _));
            Assert.IsTrue(grid.TryDemolishAt(bas.Origin, out _));
        }

        static TowerGrid GridWithLobby()
        {
            var grid = new TowerGrid();
            Assert.IsTrue(grid.TryPlaceLobby(LobbySo(), 0, 40, 0, out _));
            return grid;
        }

        static RoomTypeSO LobbySo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        static RoomTypeSO PadSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "hotel_single";
            so.size = Vector2Int.one;
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO StairsSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "stairs";
            so.isStairs = true;
            so.size = new Vector2Int(2, 2);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO ElevatorSo()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "elevator_normal";
            so.isElevatorShaft = true;
            so.size = new Vector2Int(1, 2);
            so.allowAboveGround = true;
            return so;
        }

        static RoomTypeSO BaseSo() => Piece("leisure_atrium_base");
        static RoomTypeSO MidSo() => Piece("leisure_atrium_mid");
        static RoomTypeSO CapSo() => Piece("leisure_atrium_cap");

        static RoomTypeSO Piece(string id)
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.isAtrium = true;
            so.size = new Vector2Int(8, 3);
            so.allowAboveGround = true;
            return so;
        }
    }
}
```

Hotel pad in `Hotel_on_base_places` is 1×1 at y=4. Support requires the atrium top under it. `TryPlace` of a 1×1 on the atrium top is enough for the later Cap refusal.

- [ ] **Step 2: Run tests to verify they fail**

Heads-up first. Filter `AtriumStackPlacementTests`.
Expected: FAIL, `AtriumStackRules` missing and Cap still stacks like a normal room.

- [ ] **Step 3: Implement stack rules and wire TowerGrid / BuildController**

Create `AtriumStackRules.cs`:

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public static class AtriumStackRules
    {
        public const string BaseId = "leisure_atrium_base";
        public const string MidId = "leisure_atrium_mid";
        public const string CapId = "leisure_atrium_cap";

        public static bool IsAtriumPiece(RoomTypeSO type) =>
            type != null && (type.id == BaseId || type.id == MidId || type.id == CapId || type.isAtrium);

        public static bool IsBaseOrMid(RoomTypeSO type) =>
            type != null && (type.id == BaseId || type.id == MidId);

        public static bool IsCap(RoomTypeSO type) =>
            type != null && type.id == CapId;

        public static bool CanPlacePiece(TowerGrid grid, RoomTypeSO type, Vector2Int origin)
        {
            if (grid == null || type == null) return false;
            if (CanopyBlocks(grid, Footprint(origin, type.size))) return false;
            if (type.id != MidId && type.id != CapId) return true;
            return HasMatchingSupport(grid, origin, type.size.x);
        }

        public static bool CanopyBlocks(TowerGrid grid, IEnumerable<Vector2Int> cells)
        {
            if (grid == null || cells == null) return false;
            foreach (var cell in cells)
            {
                if (!grid.TryGetRoomAt(new Vector2Int(cell.x, cell.y - 1), out var below))
                    continue;
                if (below?.Type == null || !IsCap(below.Type)) continue;
                var capTop = below.Origin.y + below.Size.y - 1;
                if (cell.y == capTop + 1 &&
                    cell.x >= below.Origin.x &&
                    cell.x < below.Origin.x + below.Size.x)
                    return true;
            }

            return false;
        }

        public static bool BlocksNonCapOnOpenStack(TowerGrid grid, RoomTypeSO type, Vector2Int origin)
        {
            if (grid == null || type == null || IsCap(type)) return false;
            if (!grid.TryGetRoomAt(new Vector2Int(origin.x, origin.y - 1), out var below))
                return false;
            return below?.Type != null && IsBaseOrMid(below.Type);
        }

        public static bool DemolishBlockedByAtriumAbove(TowerGrid grid, RoomInstance room)
        {
            if (grid == null || room?.Type == null || !IsBaseOrMid(room.Type)) return false;
            var aboveY = room.Origin.y + room.Size.y;
            for (var x = room.Origin.x; x < room.Origin.x + room.Size.x; x++)
            {
                if (!grid.TryGetRoomAt(new Vector2Int(x, aboveY), out var above)) continue;
                if (above?.Type != null && IsAtriumPiece(above.Type)) return true;
            }

            return false;
        }

        static bool HasMatchingSupport(TowerGrid grid, Vector2Int origin, int width)
        {
            RoomInstance support = null;
            for (var i = 0; i < width; i++)
            {
                if (!grid.TryGetRoomAt(new Vector2Int(origin.x + i, origin.y - 1), out var below) ||
                    below?.Type == null ||
                    !IsBaseOrMid(below.Type))
                    return false;
                if (support == null) support = below;
                else if (support.InstanceId != below.InstanceId) return false;
            }

            return support != null &&
                   support.Origin.x == origin.x &&
                   support.Size.x == width &&
                   origin.y == support.Origin.y + support.Size.y;
        }

        static List<Vector2Int> Footprint(Vector2Int origin, Vector2Int size)
        {
            var cells = new List<Vector2Int>(size.x * size.y);
            for (var y = 0; y < size.y; y++)
            for (var x = 0; x < size.x; x++)
                cells.Add(new Vector2Int(origin.x + x, origin.y + y));
            return cells;
        }
    }
}
```

In `TowerGrid.CanPlace`, after the elevator/ramp early returns and again before `return true` for rooms:

```csharp
if (!AtriumStackRules.CanPlacePiece(this, type, origin)) return false;
```

Call `CanopyBlocks` from `CanPlaceStairs`, `CanPlaceElevator`, and `CanPlaceScaffold`.

In `TryDemolishAt`, after the lobby check:

```csharp
if (AtriumStackRules.DemolishBlockedByAtriumAbove(this, room)) return false;
```

In `BuildController` place path, if `!Grid.CanPlace(...)` set help text when canopy or stack fails. If `AtriumStackRules.BlocksNonCapOnOpenStack` is true, set:

`HelpText = "Placing this room prevents a later Atrium Cap on this stack.";`

and still allow the click to place.

On blocked demolish, set `HelpText = "Remove the atrium pieces above first."`

- [ ] **Step 4: Run tests to verify they pass**

Heads-up first. Filter `AtriumStackPlacementTests`.
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Core/AtriumStackRules.cs Assets/Scripts/Core/TowerGrid.cs Assets/Scripts/Build/BuildController.cs Assets/Tests/EditMode/AtriumStackPlacementTests.cs
git commit -m "feat: enforce atrium stack, cap canopy, and demolish order"
```

---

### Task 3: Stair-like atrium comfort and lobby-only breakpoints

**Files:**
- Modify: `Assets/Scripts/Transit/ElevatorRouting.cs`
- Modify: `Assets/Scripts/Agents/AgentSystem.cs` `TryApplyStairStep`, `TryApplyStairFloorCrossing`
- Modify: `Assets/Scripts/Core/TowerGrid.cs` `CollectFloors`, `IsTransferLobbyFloor`
- Modify: `Assets/Scripts/Transit/TransferFloorProvider.cs`
- Modify: `Assets/Scripts/Transit/StairSpanMath.cs`
- Modify: `Assets/Tests/EditMode/AtriumTransitTests.cs`
- Modify: other tests that expect atrium transfer floors

**Interfaces:**
- Consumes: `IsAtriumInternalVerticalStep`, `TowerGrid.IsLobbyFloor`
- Produces: `ElevatorRouting.AtriumOverCapStressPerFloor = 6.25f`; `TryApplyStairFloorCrossing(agent, floors, stressPerFloor, out refused)`

- [ ] **Step 1: Rewrite the failing transit tests**

Replace the old free-climb / atrium-reset / transfer tests in `AtriumTransitTests.cs` with:

```csharp
[Test]
public void Four_atrium_floors_add_6_25_stress()
{
    var grid = TallAtriumGrid();
    var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
    agent.Stress = 0f;
    Climb(agent, grid, 1, 5, 3);
    Assert.AreEqual(4, agent.StairsFloorsCrossedThisLeg);
    Assert.AreEqual(ElevatorRouting.AtriumOverCapStressPerFloor, agent.Stress);
}

[Test]
public void Four_stair_floors_still_add_25_stress()
{
    var grid = BuildGrid();
    var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
    agent.Stress = 0f;
    agent.StairsFloorsCrossedThisLeg = 3;
    Assert.IsTrue(AgentSystem.TryApplyStairStep(
        agent, grid, new Vector2Int(8, 3), new Vector2Int(8, 4), out _));
    Assert.AreEqual(ElevatorRouting.StairsOverCapStressPerFloor, agent.Stress);
}

[Test]
public void Mixed_fourth_step_uses_atrium_rate()
{
    var grid = BuildGrid();
    var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
    agent.Stress = 0f;
    agent.StairsFloorsCrossedThisLeg = 3;
    Assert.IsTrue(AgentSystem.TryApplyStairStep(
        agent, grid, new Vector2Int(3, 1), new Vector2Int(3, 2), out _));
    Assert.AreEqual(ElevatorRouting.AtriumOverCapStressPerFloor, agent.Stress);
}

[Test]
public void Lobby_resets_chain_atrium_floor_does_not()
{
    var grid = BuildGrid();
    var agent = new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero);
    agent.StairsFloorsCrossedThisLeg = 3;
    Assert.IsTrue(AgentSystem.TryApplyStairStep(
        agent, grid, new Vector2Int(3, 2), new Vector2Int(3, 3), out _));
    Assert.AreEqual(4, agent.StairsFloorsCrossedThisLeg);

    agent.StairsFloorsCrossedThisLeg = 3;
    Assert.IsTrue(AgentSystem.TryApplyStairStep(
        agent, grid, new Vector2Int(8, 1), new Vector2Int(8, 0), out _));
    Assert.AreEqual(0, agent.StairsFloorsCrossedThisLeg);
}

[Test]
public void Transfer_floors_omit_atrium()
{
    var grid = BuildGrid();
    CollectionAssert.AreEqual(new[] { 0 }, grid.GetTransferFloors());
    CollectionAssert.AreEqual(new[] { 0 }, TransferFloorProvider.GetSortedTransferFloors(grid));
    Assert.IsFalse(grid.IsTransferLobbyFloor(2));
    Assert.IsTrue(grid.IsAtriumFloor(2));
}

[Test]
public void Stair_span_through_atrium_is_unsplit()
{
    var grid = BuildGrid();
    var transfers = TransferFloorProvider.GetSortedTransferFloors(grid);
    Assert.AreEqual(4, StairSpanMath.MaxSegmentSpan(1, 5, transfers));
}
```

Add `TallAtriumGrid` that places Base at y=1 and Middle at y=4 so floors 1–6 are atrium. `Climb` walks x=3 from `fromY` toward `toY`. Update `AtriumSo` helpers in transit tests to `leisure_atrium_base`. Keep path tests that only need `isAtrium`.

Search remaining tests for `IsTransferLobbyFloor` / `GetTransferFloors` atrium expectations and update them to lobby/sky only.

- [ ] **Step 2: Run tests to verify they fail**

Heads-up first. Filter `AtriumTransitTests`.
Expected: FAIL, atrium still free and still a transfer floor.

- [ ] **Step 3: Implement comfort and breakpoints**

In `ElevatorRouting.cs`:

```csharp
public const float AtriumOverCapStressPerFloor = 6.25f;
```

Change `TryApplyStairFloorCrossing` to accept `float stressPerFloor` and add that amount over cap. Keep the 3-arg overload calling it with `StairsOverCapStressPerFloor` so unrelated callers stay valid.

`TryApplyStairStep`:

```csharp
public static bool TryApplyStairStep(
    Agent agent,
    TowerGrid grid,
    Vector2Int from,
    Vector2Int to,
    out bool refused)
{
    refused = false;
    if (agent == null)
    {
        refused = true;
        return false;
    }

    var atrium = IsAtriumInternalVerticalStep(grid, from, to);
    agent.StairsFloorsCrossedThisLeg++;
    var stress = atrium
        ? ElevatorRouting.AtriumOverCapStressPerFloor
        : ElevatorRouting.StairsOverCapStressPerFloor;
    if (!TryApplyStairFloorCrossing(agent, agent.StairsFloorsCrossedThisLeg, stress, out refused))
    {
        agent.StairsFloorsCrossedThisLeg--;
        return false;
    }

    if (grid != null && grid.IsLobbyFloor(to.y))
        agent.StairsFloorsCrossedThisLeg = 0;
    return true;
}
```

`CollectFloors`: drop the atrium branch, or make `GetTransferFloors` call `GetLobbyFloors`. `IsTransferLobbyFloor` returns `IsLobbyFloor`. `TransferFloorProvider` keeps calling `GetTransferFloors`. Update `StairSpanMath` comment to lobby and sky lobby only.

- [ ] **Step 4: Run tests to verify they pass**

Heads-up first. Filter `AtriumTransitTests|SkyLobbyGridTests`.
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Transit/ElevatorRouting.cs Assets/Scripts/Agents/AgentSystem.cs Assets/Scripts/Core/TowerGrid.cs Assets/Scripts/Transit/TransferFloorProvider.cs Assets/Scripts/Transit/StairSpanMath.cs Assets/Tests/EditMode/AtriumTransitTests.cs
git commit -m "feat: score atrium climbs like stairs and split only at lobbies"
```

---

### Task 4: Amenity, marketing, and leftover leisure_atrium call sites

**Files:**
- Modify: `Assets/Tests/EditMode/AmenitySystemTests.cs`
- Modify: `Assets/Tests/EditMode/AtriumMarketingTests.cs`
- Modify: `Assets/Tests/EditMode/PowerSystemTests.cs`
- Modify: `Assets/Scripts/Economy/AmenitySystem.cs` if prefix checks need the new ids (they already start with `leisure_atrium`)
- Modify: `Assets/Scripts/Rendering/AtriumStackRoles.cs` only if tests still construct old ids; art switch is Task 5

**Interfaces:**
- Consumes: `isAtrium`, ids starting with `leisure_atrium`
- Produces: Base-only tower still grants relief 5 and marketing bonuses

- [ ] **Step 1: Write the failing Base-only amenity tests**

In `AtriumMarketingTests.cs`, place `leisure_atrium_base` with `isAtrium = true` and assert `HasAtrium` is true.

In `AmenitySystemTests.cs`, add:

```csharp
[TestCase("leisure_atrium_base", 5f)]
[TestCase("leisure_atrium_mid", 5f)]
[TestCase("leisure_atrium_cap", 5f)]
```

Keep the existing prefix case if it still compiles.

- [ ] **Step 2: Run tests to verify they fail**

Heads-up first. Filter `AmenitySystemTests|AtriumMarketingTests`.
Expected: FAIL only if helpers still load `Rooms/LeisureAtrium` or ids are rejected. If they already pass on `isAtrium`, record that and continue.

- [ ] **Step 3: Point remaining helpers at the new ids**

Replace `so.id = "leisure_atrium"` in amenity, marketing, power, stack-role, and transit helpers with `leisure_atrium_base` unless a test is specifically about a Middle or Cap.

- [ ] **Step 4: Run tests to verify they pass**

Heads-up first. Same filter plus `PowerSystemTests`.
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Tests/EditMode/AmenitySystemTests.cs Assets/Tests/EditMode/AtriumMarketingTests.cs Assets/Tests/EditMode/PowerSystemTests.cs Assets/Tests/EditMode/AtriumStackRolesTests.cs Assets/Tests/EditMode/AtriumTransitTests.cs
git commit -m "test: treat atrium Base as a live atrium for amenity and marketing"
```

---

### Task 5: Dollhouse stems and menu icons

**Files:**
- Modify: `Assets/Scripts/Rendering/RoomDollhouseArt.cs`
- Modify: `Assets/Tests/EditMode/RoomDollhouseArtTests.cs`
- Modify: `Assets/Tests/EditMode/DollhouseContextArtTests.cs`
- Create: dollhouse PNGs and menu PNGs listed in the file map

**Interfaces:**
- Consumes: type ids from Task 1
- Produces: `ResourceLeaf("leisure_atrium_base") == "atrium_base_8x3"` and the Middle / Cap equivalents

- [ ] **Step 1: Write the failing art tests**

Replace atrium leaf asserts:

```csharp
Assert.AreEqual("atrium_base_8x3", RoomDollhouseArt.ResourceLeaf("leisure_atrium_base"));
Assert.AreEqual("atrium_mid_8x3", RoomDollhouseArt.ResourceLeaf("leisure_atrium_mid"));
Assert.AreEqual("atrium_cap_8x3", RoomDollhouseArt.ResourceLeaf("leisure_atrium_cap"));
```

Remove Solo/Roof/Mid leaf tests that key off `leisure_atrium`. Keep footprint parse tests using the new stems.

- [ ] **Step 2: Run tests to verify they fail**

Heads-up first. Filter `RoomDollhouseArtTests`.
Expected: FAIL, leaves still `atrium_8x3`.

- [ ] **Step 3: Map stems, install plates, crop icons**

In `LeafByTypeId` replace `leisure_atrium` with the three ids and stems. `ResourceLeafForContext` returns `ResourceLeaf(typeId)` and ignores stack role.

Install art from the supplied Base, Middle, and Cap plates:

1. Fit each plate to 1024×384. Scale Middle from 819×307.
2. Key black to alpha. Use `#FF00FF` only as key plate.
3. Write `{stem}.png` plus `_ext` `_L` `_R` `_int` for each stem, matching current dollhouse face pipeline.
4. Crop square menu icons to `Assets/Resources/Art/Menu/leisure_atrium_base.png`, `_mid`, `_cap`.

- [ ] **Step 4: Run tests to verify they pass**

Heads-up first. Filter `RoomDollhouseArtTests|DollhouseContextArtTests`.
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Rendering/RoomDollhouseArt.cs Assets/Tests/EditMode/RoomDollhouseArtTests.cs Assets/Tests/EditMode/DollhouseContextArtTests.cs Assets/Resources/Art/Dollhouse/atrium_base_8x3.png Assets/Resources/Art/Dollhouse/atrium_mid_8x3.png Assets/Resources/Art/Dollhouse/atrium_cap_8x3.png Assets/Resources/Art/Menu/leisure_atrium_base.png Assets/Resources/Art/Menu/leisure_atrium_mid.png Assets/Resources/Art/Menu/leisure_atrium_cap.png
git commit -m "feat: map atrium Base Middle Cap dollhouse plates and menu icons"
```

Add the face-variant PNGs and `.meta` files in the same commit.

---

### Task 6: Play Mode stack check

**Files:**
- None required beyond Tasks 1–5

**Interfaces:**
- Consumes: placed Base, Middle, Cap in the open tower
- Produces: screenshot evidence of stacked plates, unfinished Base climb, Cap canopy block

- [ ] **Step 1: Heads-up, then Play Mode**

Place Base + Middle + Cap. Confirm the three plates stack. Place a lone Base and confirm a climber can use its three floors. Confirm a room ghost on the Cap canopy is refused.

- [ ] **Step 2: Commit only if Play Mode fixes were required**

If no code changed, skip the commit.

---

## Self-review

1. Spec coverage: catalog, stack, canopy, warning, unfinished climb, 6.25 stress, lobby-only split, amenity, demolish, art, Play Mode each have a task.
2. No TBD placeholders in task steps.
3. Ids, stems, costs, and 6.25 match the spec.
