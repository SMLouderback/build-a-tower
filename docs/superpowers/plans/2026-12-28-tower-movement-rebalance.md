# Tower Movement Rebalance Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make idle elevators get used, add elevator-walk stress and refusal, keep refused people retrying in place, and show elevator/stairs thought bubbles.

**Architecture:** `ElevatorRouting` keeps the walk-plus-wait score with a higher wait weight and faster waiter switches. New `WalkStressRules` owns bands, refuse lengths, and extra-cell stress. `TransitRouter` skips elevator candidates whose walks meet the refuse length. `AgentSystem` applies walk stress when an elevator-related walk begins and keeps the existing 5-minute stall retry. `AgentProblemBubbleLayer` draws pooled menu icons above stuck people in view.

**Tech Stack:** Unity 6000.4.7f1, C#, NUnit Edit Mode tests, PowerShell.

**Spec:** `docs/superpowers/specs/2026-12-28-tower-movement-rebalance-design.md`

## Global Constraints

- All paths are relative to `Build-A-Tower`.
- Unity 6000.4.7f1.
- `WaitWeight` is 8. Waiter recheck is every 4 game minutes. Switch when the alternate score is at least 10% better. Switch cooldown is 8 game minutes.
- Stairs still win for trips of 3 floors or fewer when a stairs path exists. Express stays 2.5×.
- Walk cells are path cell counts, including start and goal, matching current `toShaft.Count` / `fromShaft.Count`.
- Upper start/refuse 16/28, Mid 20/32, Lower 24/36. Each extra cell adds 5 stress. Refuse at or above the refuse length.
- Staff roles `Maid`, `Handyman`, `Security`, and `Doctor` ignore walk stress. `Criminal` is unchanged.
- Stay put on the current cell, keep `GoalCell`, retry every 5 game minutes (`PathStuckReplanIntervalMinutes`).
- Thought bubbles use `Resources/Art/Menu/elevator_normal` and `Resources/Art/Menu/stairs`. `#FF00FF` is key plate only.
- Pool frequently spawned sprites. Viewport-cull bubbles. Off-screen people keep simulation state.
- Economy math stays in the VPSF path. Save data remains unchanged.
- Preserve unrelated uncommitted work; commit only files and hunks belonging to this feature.
- Use the existing Unity editor; do not start a second Unity instance.
- Run tests from `Build-A-Tower`: `unity command run_tests --mode editor --filter <ClassName> --project-path . --timeout 180`. Use one class filter per command. Do not start Play Mode during tests.
- Include Unity-generated `.meta` files when committing new scripts.
- Before each commit, inspect `git diff --cached`. If a file contains unrelated changes, stage only this feature's hunks. Commit with explicit paths only when the whole file belongs to this feature.
- Do not implement the later red problem overlay.

## Review Focus

1. A one-person queue must not keep using a closer busy shaft when an idle neighbor is at least 10% better after `WaitWeight` 8. Task 1.
2. Default `TryPlanTrip` overloads treat the caller as a street visitor, which maps to Lower and refuses a 36-cell elevator walk. Existing short-walk routing tests must keep passing. Task 3.
3. A refused person stays on the current cell with the same goal; adding a closer shaft later must start them moving on the next 5-minute retry. Task 4.
4. Staff take a 36-cell elevator walk with no walk stress, and still get a stuck bubble when they have no path. Tasks 2, 4, and 5.
5. Bubble signs: long trip or refused elevator walk → elevator; trip of 3 floors or fewer with no stairs → stairs; short trip with neither path → both. Task 5.

---

## File map

- Modify `Assets/Scripts/Transit/ElevatorRouting.cs`: wait, recheck, switch, cooldown constants.
- Create `Assets/Scripts/Transit/WalkStressRules.cs`: bands, lengths, stress, refuse, stall signs.
- Modify `Assets/Scripts/Transit/TransitRouter.cs`: skip refused elevator walks; accept walk band.
- Modify `Assets/Scripts/Agents/Agent.cs`: stall sign flags.
- Modify `Assets/Scripts/Agents/AgentSystem.cs`: pass band, apply walk stress, set stall flags, keep retry.
- Create `Assets/Scripts/Rendering/AgentProblemBubbleLayer.cs`: pooled thought bubbles.
- Modify `Assets/Scripts/Agents/AgentView.cs` and `Assets/Scripts/Simulation/TowerSimulation.cs`: drive the bubble layer.
- Modify `Assets/Tests/EditMode/ElevatorRoutingTests.cs`.
- Create `Assets/Tests/EditMode/WalkStressRulesTests.cs`, `WalkStressRoutingTests.cs`, `AgentProblemBubbleTests.cs`.
- Modify `README.md`.

### Task 1: Raise wait weight and speed waiter switches

**Files:**
- Modify: `Assets/Scripts/Transit/ElevatorRouting.cs`
- Modify: `Assets/Tests/EditMode/ElevatorRoutingTests.cs`
- Test: `Assets/Tests/EditMode/ElevatorRoutingTests.cs`

**Interfaces:**
- Produces: `ElevatorRouting.WaitWeight = 8f`
- Produces: `ElevatorRouting.SwitchImproveRatio = 0.10f`
- Produces: `ElevatorRouting.RescoreIntervalGameMinutes = 4f`
- Produces: `ElevatorRouting.SwitchCooldownGameMinutes = 8f`
- Consumes: existing `Score`, `IsMeaningfullyBetter`, `TryRescoreElevatorWait`

- [ ] **Step 1: Write the failing tests**

In `Assets/Tests/EditMode/ElevatorRoutingTests.cs`, replace the constant assertions:

```csharp
[Test]
public void Score_uses_wait_weight_constant()
{
    Assert.AreEqual(8f, ElevatorRouting.WaitWeight);
    Assert.AreEqual(
        10f + ElevatorRouting.WaitWeight * 2f,
        ElevatorRouting.Score(10, 2f));
}

[Test]
public void IsMeaningfullyBetter_requires_switch_improve_ratio()
{
    Assert.AreEqual(0.10f, ElevatorRouting.SwitchImproveRatio);
    Assert.IsFalse(ElevatorRouting.IsMeaningfullyBetter(100f, 91f));
    Assert.IsTrue(ElevatorRouting.IsMeaningfullyBetter(100f, 90f));
    Assert.IsFalse(ElevatorRouting.IsMeaningfullyBetter(50f, 50f));
    Assert.IsFalse(ElevatorRouting.IsMeaningfullyBetter(40f, 50f));
}

[Test]
public void Routing_constants_match_brief()
{
    Assert.AreEqual(8f, ElevatorRouting.WaitWeight);
    Assert.AreEqual(2f, ElevatorRouting.BoardCycleMinutes);
    Assert.AreEqual(1.5f, ElevatorRouting.BusyPenaltyMinutes);
    Assert.AreEqual(0.10f, ElevatorRouting.SwitchImproveRatio);
    Assert.AreEqual(4f, ElevatorRouting.RescoreIntervalGameMinutes);
    Assert.AreEqual(8f, ElevatorRouting.SwitchCooldownGameMinutes);
}
```

In `TryRescoreElevatorWait_skips_tiny_improvement_and_cooldown`, keep the cooldown half. After Task 1, recompute whether one person ahead is still below 10%. If the new weight makes that switch legal, enqueue enough dummy waiters that the current shaft stays within 10% of the empty shaft, and keep the assertion that a tiny improvement does not switch. The cooldown check still uses `LastElevatorSwitchTotalMinutes = 90f` and `totalMinutes: 100f`; 10 minutes still exceeds the new 8-minute cooldown, so change that pair to `LastElevatorSwitchTotalMinutes = 95f` and `totalMinutes: 100f`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter ElevatorRoutingTests --project-path . --timeout 180`

Expected: FAIL on `WaitWeight` 3 vs 8 and the old 25% / 10 / 30 constants.

- [ ] **Step 3: Write minimal implementation**

In `Assets/Scripts/Transit/ElevatorRouting.cs`:

```csharp
public const float WaitWeight = 8f;
public const float SwitchImproveRatio = 0.10f;
public const float RescoreIntervalGameMinutes = 4f;
public const float SwitchCooldownGameMinutes = 8f;
```

Leave `BoardCycleMinutes`, `BusyPenaltyMinutes`, stairs constants, `Score`, and `IsMeaningfullyBetter` otherwise unchanged. `AgentSystem.TryRescoreElevatorWait` already reads these constants.

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command run_tests --mode editor --filter ElevatorRoutingTests --project-path . --timeout 180`

Expected: PASS. Stairs ≤3, dual-shaft pick, hybrid stairs, and unreachable-alternate tests still pass.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Transit/ElevatorRouting.cs Assets/Tests/EditMode/ElevatorRoutingTests.cs
git commit -m "feat: raise elevator wait weight and switch sooner"
```

### Task 2: Walk stress rules

**Files:**
- Create: `Assets/Scripts/Transit/WalkStressRules.cs`
- Create: `Assets/Tests/EditMode/WalkStressRulesTests.cs`
- Test: `Assets/Tests/EditMode/WalkStressRulesTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum WalkBand { Exempt, Lower, Mid, Upper }

public static class WalkStressRules
{
    public const int StressPerExtraCell = 5;
    public static bool IsStaffExempt(AgentRole role);
    public static WalkBand ResolveBand(Agent agent);
    public static int StressStartCells(WalkBand band);
    public static int RefuseCells(WalkBand band);
    public static int ExtraStress(WalkBand band, int walkCells);
    public static bool ShouldRefuse(WalkBand band, int walkCells);
    public static void StallSigns(
        int floorSpan,
        bool stairsPathExists,
        bool elevatorPathUsable,
        out bool elevatorSign,
        out bool stairsSign);
}
```

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/WalkStressRulesTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class WalkStressRulesTests
    {
        [Test]
        public void Bands_match_locked_lengths()
        {
            Assert.AreEqual(16, WalkStressRules.StressStartCells(WalkBand.Upper));
            Assert.AreEqual(28, WalkStressRules.RefuseCells(WalkBand.Upper));
            Assert.AreEqual(20, WalkStressRules.StressStartCells(WalkBand.Mid));
            Assert.AreEqual(32, WalkStressRules.RefuseCells(WalkBand.Mid));
            Assert.AreEqual(24, WalkStressRules.StressStartCells(WalkBand.Lower));
            Assert.AreEqual(36, WalkStressRules.RefuseCells(WalkBand.Lower));
        }

        [Test]
        public void Upper_accepts_27_and_refuses_28()
        {
            Assert.AreEqual(55, WalkStressRules.ExtraStress(WalkBand.Upper, 27));
            Assert.IsFalse(WalkStressRules.ShouldRefuse(WalkBand.Upper, 27));
            Assert.IsTrue(WalkStressRules.ShouldRefuse(WalkBand.Upper, 28));
            Assert.AreEqual(0, WalkStressRules.ExtraStress(WalkBand.Upper, 16));
        }

        [Test]
        public void Staff_are_exempt()
        {
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Maid));
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Handyman));
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Security));
            Assert.IsTrue(WalkStressRules.IsStaffExempt(AgentRole.Doctor));
            Assert.IsFalse(WalkStressRules.IsStaffExempt(AgentRole.OfficeWorker));
            Assert.IsFalse(WalkStressRules.ShouldRefuse(WalkBand.Exempt, 40));
            Assert.AreEqual(0, WalkStressRules.ExtraStress(WalkBand.Exempt, 40));
        }

        [Test]
        public void Street_visitor_is_lower_and_event_visitor_is_mid()
        {
            var street = new Agent(1, AgentRole.StreetVisitor, null, Vector2Int.zero);
            var eventVisitor = new Agent(2, AgentRole.EventVisitor, null, Vector2Int.zero);
            Assert.AreEqual(WalkBand.Lower, WalkStressRules.ResolveBand(street));
            Assert.AreEqual(WalkBand.Mid, WalkStressRules.ResolveBand(eventVisitor));
        }

        [Test]
        public void Stall_signs_match_missing_route()
        {
            WalkStressRules.StallSigns(4, stairsPathExists: false, elevatorPathUsable: false,
                out var elev, out var stairs);
            Assert.IsTrue(elev);
            Assert.IsFalse(stairs);

            WalkStressRules.StallSigns(2, stairsPathExists: false, elevatorPathUsable: true,
                out elev, out stairs);
            Assert.IsFalse(elev);
            Assert.IsTrue(stairs);

            WalkStressRules.StallSigns(2, stairsPathExists: false, elevatorPathUsable: false,
                out elev, out stairs);
            Assert.IsTrue(elev);
            Assert.IsTrue(stairs);
        }
    }
}
```

Confirm `Agent` constructor argument order in `Assets/Scripts/Agents/Agent.cs` before compiling. If the constructor differs, match the existing signature used by other Edit Mode tests.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter WalkStressRulesTests --project-path . --timeout 180`

Expected: FAIL because `WalkStressRules` does not exist.

- [ ] **Step 3: Write minimal implementation**

Create `Assets/Scripts/Transit/WalkStressRules.cs`:

```csharp
namespace BuildATower
{
    public enum WalkBand { Exempt, Lower, Mid, Upper }

    public static class WalkStressRules
    {
        public const int StressPerExtraCell = 5;

        public static bool IsStaffExempt(AgentRole role) =>
            role is AgentRole.Maid or AgentRole.Handyman or AgentRole.Security or AgentRole.Doctor;

        public static WalkBand ResolveBand(Agent agent)
        {
            if (agent == null) return WalkBand.Lower;
            if (IsStaffExempt(agent.Role) || agent.Role == AgentRole.Criminal)
                return WalkBand.Exempt;
            if (agent.Role == AgentRole.StreetVisitor) return WalkBand.Lower;
            if (agent.Role == AgentRole.EventVisitor) return WalkBand.Mid;

            var type = agent.HomeRoom?.Type;
            if (type != null &&
                VpsfCatalog.TryIdentity(type, out var family, out _, out var tenantClass) &&
                VpsfCatalog.IsLivingFamily(family))
            {
                return tenantClass switch
                {
                    TenantClass.Upper => WalkBand.Upper,
                    TenantClass.Lower => WalkBand.Lower,
                    _ => WalkBand.Mid
                };
            }

            return agent.Wealth switch
            {
                WealthBand.Upper or WealthBand.Premium => WalkBand.Upper,
                WealthBand.Mid => WalkBand.Mid,
                _ => WalkBand.Lower
            };
        }

        public static int StressStartCells(WalkBand band) => band switch
        {
            WalkBand.Upper => 16,
            WalkBand.Mid => 20,
            WalkBand.Lower => 24,
            _ => int.MaxValue
        };

        public static int RefuseCells(WalkBand band) => band switch
        {
            WalkBand.Upper => 28,
            WalkBand.Mid => 32,
            WalkBand.Lower => 36,
            _ => int.MaxValue
        };

        public static int ExtraStress(WalkBand band, int walkCells)
        {
            if (band == WalkBand.Exempt) return 0;
            var extra = walkCells - StressStartCells(band);
            return extra > 0 ? extra * StressPerExtraCell : 0;
        }

        public static bool ShouldRefuse(WalkBand band, int walkCells) =>
            band != WalkBand.Exempt && walkCells >= RefuseCells(band);

        public static void StallSigns(
            int floorSpan,
            bool stairsPathExists,
            bool elevatorPathUsable,
            out bool elevatorSign,
            out bool stairsSign)
        {
            stairsSign = floorSpan <= StairsPathfinder.MaxStairsFloorSpan && !stairsPathExists;
            elevatorSign = floorSpan > StairsPathfinder.MaxStairsFloorSpan || !elevatorPathUsable;
            if (stairsSign && elevatorPathUsable)
                elevatorSign = false;
        }
    }
}
```

`Criminal` stays exempt so this slice does not change criminal pathing. Living home-room class wins over wealth.

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command run_tests --mode editor --filter WalkStressRulesTests --project-path . --timeout 180`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Transit/WalkStressRules.cs Assets/Scripts/Transit/WalkStressRules.cs.meta Assets/Tests/EditMode/WalkStressRulesTests.cs Assets/Tests/EditMode/WalkStressRulesTests.cs.meta
git commit -m "feat: add elevator walk stress bands and refuse lengths"
```

### Task 3: Router skips refused elevator walks

**Files:**
- Modify: `Assets/Scripts/Transit/TransitRouter.cs`
- Create: `Assets/Tests/EditMode/WalkStressRoutingTests.cs`
- Test: `Assets/Tests/EditMode/WalkStressRoutingTests.cs`
- Also re-run: `ElevatorRoutingTests`, `ElevatorTests`, `SkyLobbyRoutingTests`, `ExpressServiceElevatorTests`

**Interfaces:**
- Consumes: `WalkStressRules.ShouldRefuse`, `WalkBand`
- Produces: `TransitRouter.TryPlanTrip(..., WalkBand walkBand, out legs)` 
- Existing overloads call the new overload with `WalkBand.Lower`

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/WalkStressRoutingTests.cs` with these helpers. Lobby spans `0…40`. Offices are 9-wide, placed at x = 0, 9, 18, 27, 36 so cell `(39, 4)` is walkable. One shaft at `x=0` makes the exit walk from `(0,4)` to `(39,4)` 40 cells, which Lower refuses.

```csharp
using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class WalkStressRoutingTests
    {
        RoomTypeSO Lobby()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "lobby";
            so.isLobby = true;
            so.allowAboveGround = true;
            so.size = Vector2Int.one;
            return so;
        }

        RoomTypeSO Office(string id = "office")
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = id;
            so.category = RoomCategory.Office;
            so.size = new Vector2Int(9, 1);
            so.allowAboveGround = true;
            so.maxOccupants = 1;
            return so;
        }

        RoomTypeSO Elevator()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "elevator_normal";
            so.category = RoomCategory.Transit;
            so.size = new Vector2Int(1, 2);
            so.isElevatorShaft = true;
            so.allowAboveGround = true;
            so.allowBasement = true;
            return so;
        }

        RoomTypeSO Stairs()
        {
            var so = ScriptableObject.CreateInstance<RoomTypeSO>();
            so.id = "stairs";
            so.category = RoomCategory.Transit;
            so.isStairs = true;
            so.size = new Vector2Int(2, 2);
            so.allowAboveGround = true;
            so.allowBasement = true;
            return so;
        }

        void PlaceOfficeRow(TowerGrid grid, int floor, string id = "office")
        {
            for (var x = 0; x <= 36; x += 9)
                Assert.IsTrue(grid.TryPlace(Office(id), new Vector2Int(x, floor), out _));
            TestPower.Energize(grid);
        }

        TowerGrid WideOfficeTowerWithOneShaft(out ElevatorSystem elevators)
        {
            var grid = new TowerGrid();
            grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
            TestPower.Energize(grid);
            for (var floor = 1; floor <= 4; floor++)
                PlaceOfficeRow(grid, floor);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var shaft));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(shaft, 0, 4, out _));
            TestPower.Energize(grid);
            elevators = new ElevatorSystem();
            elevators.SyncFromGrid(grid);
            return grid;
        }

        TowerGrid WideOfficeTowerWithTwoShafts(out ElevatorSystem elevators, int farX, int nearX)
        {
            var grid = WideOfficeTowerWithOneShaft(out elevators);
            Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(nearX, 0), out var near));
            TestPower.Energize(grid);
            Assert.IsTrue(grid.TryExtendElevator(near, 0, 4, out _));
            TestPower.Energize(grid);
            elevators.SyncFromGrid(grid);
            Assert.AreEqual(farX, 0);
            return grid;
        }
    }
}
```

If placing an elevator at `nearX` fails because an office occupies that cell, leave a 1-cell gap by using office width and shaft positions that `TowerGrid` accepts, then update the goal X so the near exit walk stays under 36 cells and the far exit walk stays at or above 36.

Add these tests inside `WalkStressRoutingTests`:

```csharp
[Test]
public void Lower_refuses_long_exit_walk_when_no_closer_shaft()
{
    var grid = WideOfficeTowerWithOneShaft(out var elevators);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);

    Assert.IsFalse(router.TryPlanTrip(
        new Vector2Int(0, 0),
        new Vector2Int(39, 4),
        agentStress: 0f,
        AgentRole.StreetVisitor,
        WalkBand.Lower,
        out _));
}

[Test]
public void Staff_accept_the_same_long_exit_walk()
{
    var grid = WideOfficeTowerWithOneShaft(out var elevators);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);

    Assert.IsTrue(router.TryPlanTrip(
        new Vector2Int(0, 0),
        new Vector2Int(39, 4),
        agentStress: 0f,
        AgentRole.Maid,
        WalkBand.Exempt,
        out var legs));
    Assert.IsTrue(legs.Exists(leg => leg.Kind == TransitLegKind.Elevator));
}

[Test]
public void Lower_uses_closer_shaft_when_near_walk_is_legal()
{
    var grid = WideOfficeTowerWithTwoShafts(out var elevators, farX: 0, nearX: 36);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);

    Assert.IsTrue(router.TryPlanTrip(
        new Vector2Int(39, 0),
        new Vector2Int(39, 4),
        agentStress: 0f,
        AgentRole.StreetVisitor,
        WalkBand.Lower,
        out var legs));
    Assert.AreEqual(36, legs.Find(leg => leg.Kind == TransitLegKind.Elevator).ElevatorX);
}
```

Add this stairs case:

```csharp
[Test]
public void Short_trip_with_stairs_stays_stairs_only_for_lower()
{
    var grid = new TowerGrid();
    grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
    Assert.IsTrue(grid.TryPlace(Office(), new Vector2Int(0, 1), out _));
    Assert.IsTrue(grid.TryPlace(Stairs(), new Vector2Int(10, 0), out _));
    Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(20, 0), out var elevator));
    TestPower.Energize(grid);
    Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
    TestPower.Energize(grid);
    var elevators = new ElevatorSystem();
    elevators.SyncFromGrid(grid);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);

    Assert.IsTrue(router.TryPlanTrip(
        new Vector2Int(8, 0),
        new Vector2Int(8, 1),
        0f,
        AgentRole.StreetVisitor,
        WalkBand.Lower,
        out var legs));
    Assert.AreEqual(1, legs.Count);
    Assert.AreEqual(TransitLegKind.Stairs, legs[0].Kind);
}
```

If stairs at `x=10` overlap the office, place stairs on a free lobby cell instead.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter WalkStressRoutingTests --project-path . --timeout 180`

Expected: FAIL because `TryPlanTrip` has no `WalkBand` argument, or the long walk is still accepted.

- [ ] **Step 3: Write minimal implementation**

Add `WalkBand walkBand` to the fullest `TryPlanTrip` overload. Existing overloads pass `WalkBand.Lower`.

Before accepting a full-elevator, hybrid, or transfer candidate, reject it when any elevator-related walk on that candidate refuses:

```csharp
bool WalkRefused(WalkBand band, List<Vector2Int> walk) =>
    walk != null && WalkStressRules.ShouldRefuse(band, walk.Count);
```

For a full elevator, refuse if `WalkRefused(walkBand, toShaft) || WalkRefused(walkBand, fromShaft)`.
For a transfer, also test `lobbyWalk`.
Hybrid stairs legs are not walk-stress walks; still test the elevator walk to or from the shaft.

Keep stairs-first for span ≤ 3. Keep score, express wait, and service-shaft role adjust.

- [ ] **Step 4: Run tests to verify they pass**

Run each class separately:

- `WalkStressRoutingTests`
- `ElevatorRoutingTests`
- `ElevatorTests`
- `SkyLobbyRoutingTests`
- `ExpressServiceElevatorTests`

Expected: all PASS. If an old test fails because its default street-visitor plan now refuses a long walk, shorten that test tower or pass `WalkBand.Exempt` only when the test is not about walk refusal.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Transit/TransitRouter.cs Assets/Tests/EditMode/WalkStressRoutingTests.cs Assets/Tests/EditMode/WalkStressRoutingTests.cs.meta
git commit -m "feat: skip elevator routes whose walks are refused"
```

### Task 4: Apply walk stress and keep stay-put retry

**Files:**
- Modify: `Assets/Scripts/Agents/Agent.cs`
- Modify: `Assets/Scripts/Agents/AgentSystem.cs`
- Modify: `Assets/Tests/EditMode/WalkStressRoutingTests.cs`
- Test: `Assets/Tests/EditMode/WalkStressRoutingTests.cs`

**Interfaces:**
- Consumes: `WalkStressRules.ResolveBand`, `ExtraStress`, `StallSigns`, router band overload
- Produces: `Agent.StallElevatorSign`, `Agent.StallStairsSign`
- Produces: `AgentSystem.BeginTripForTests(Agent agent, Vector2Int spawnIfOutside, Vector2Int to, AgentPhase after, TowerGrid grid)` which calls private `BeginTrip`
- Produces: `BeginTrip` / `ReplanTrip` pass the agent's band
- Produces: walk stress applied in `StartLeg` for elevator-related `Walk` legs

- [ ] **Step 1: Write the failing tests**

Add to `WalkStressRoutingTests.cs`:

```csharp
RoomInstance UpperHome(TowerGrid grid)
{
    var home = grid.Rooms.First(r => r.Origin == new Vector2Int(0, 4));
    home.Type.luxuryBand = LuxuryBand.Upper;
    home.Type.id = "office_upper";
    return home;
}

[Test]
public void Upper_begin_trip_adds_55_stress_for_27_cell_exit_walk()
{
    var grid = WideOfficeTowerWithOneShaft(out var elevators);
    var home = UpperHome(grid);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);
    var agents = new AgentSystem(router);
    var agent = new Agent(1, AgentRole.OfficeWorker, home, new Vector2Int(0, 0))
    {
        Phase = AgentPhase.Moving,
        Visible = true,
        Stress = 0f
    };
    agents.AddAgentForTests(agent);

    Assert.IsTrue(router.TryShaftWalkPaths(
        new Vector2Int(0, 0), new Vector2Int(26, 4),
        elevators.Shafts[0], out _, out var fromShaft));
    Assert.AreEqual(27, fromShaft.Count);

    Assert.IsTrue(agents.BeginTripForTests(
        agent, agent.Cell, new Vector2Int(26, 4), AgentPhase.Working, grid));
    Assert.AreEqual(55f, agent.Stress);
}

[Test]
public void Upper_refuses_28_cell_exit_walk_and_stalls_on_current_cell()
{
    var grid = WideOfficeTowerWithOneShaft(out var elevators);
    var home = UpperHome(grid);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);
    var agents = new AgentSystem(router);
    var start = new Vector2Int(0, 0);
    var agent = new Agent(1, AgentRole.OfficeWorker, home, start)
    {
        Phase = AgentPhase.Moving,
        Visible = true
    };
    agents.AddAgentForTests(agent);

    Assert.IsFalse(agents.BeginTripForTests(
        agent, start, new Vector2Int(27, 4), AgentPhase.Working, grid));
    Assert.AreEqual(start, agent.Cell);
    Assert.AreEqual(new Vector2Int(27, 4), agent.GoalCell);
    Assert.AreEqual(0, agent.Path.Count);
    Assert.AreEqual(AgentPhase.Moving, agent.Phase);
    Assert.IsTrue(AgentSystem.IsMovementStuck(agent));
    Assert.IsTrue(agent.StallElevatorSign);
}

[Test]
public void Stalled_agent_retries_after_five_minutes_and_moves_when_closer_shaft_exists()
{
    var grid = WideOfficeTowerWithOneShaft(out var elevators);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);
    var agents = new AgentSystem(router);
    var start = new Vector2Int(39, 0);
    var goal = new Vector2Int(39, 4);
    var agent = new Agent(1, AgentRole.StreetVisitor, null, start)
    {
        Phase = AgentPhase.Moving,
        Visible = true
    };
    agents.AddAgentForTests(agent);
    Assert.IsFalse(agents.BeginTripForTests(
        agent, start, goal, AgentPhase.VisitingShop, grid));

    var clock = new GameClock(1f, 12 * 60);
    agents.Tick(5f, clock, grid);
    Assert.IsTrue(AgentSystem.IsMovementStuck(agent));
    Assert.AreEqual(start, agent.Cell);

    Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(36, 0), out var near));
    TestPower.Energize(grid);
    Assert.IsTrue(grid.TryExtendElevator(near, 0, 4, out _));
    TestPower.Energize(grid);
    router.Rebuild(grid);

    agents.Tick(5f, clock, grid);
    Assert.IsFalse(AgentSystem.IsMovementStuck(agent));
}

[Test]
public void Maid_begin_trip_takes_long_walk_without_walk_stress()
{
    var grid = WideOfficeTowerWithOneShaft(out var elevators);
    var router = new TransitRouter(new StairsPathfinder(), elevators);
    router.Rebuild(grid);
    var agents = new AgentSystem(router);
    var agent = new Agent(1, AgentRole.Maid, null, new Vector2Int(0, 0))
    {
        Phase = AgentPhase.Moving,
        Visible = true,
        Stress = 7f
    };
    agents.AddAgentForTests(agent);
    Assert.IsTrue(agents.BeginTripForTests(
        agent, agent.Cell, new Vector2Int(39, 4), AgentPhase.Working, grid));
    Assert.AreEqual(7f, agent.Stress);
}
```

Add these test hooks on `AgentSystem`:

```csharp
public void AddAgentForTests(Agent agent)
{
    _agents.Add(agent);
}

public bool BeginTripForTests(
    Agent agent,
    Vector2Int spawnIfOutside,
    Vector2Int to,
    AgentPhase after,
    TowerGrid grid) =>
    BeginTrip(agent, spawnIfOutside, to, after, grid);
```

Use the real agent list field name from `AgentSystem`. If the list is wrapped in `TrackedList`, call that type's add method so revision stays correct.

The 27-cell assertion must use the actual `fromShaft.Count` from `TryShaftWalkPaths`. If the path from `(0,4)` to `(26,4)` is not 27 cells, pick the goal X whose exit path count is 27, and use the next cell for the refuse case. Add `using System.Linq;` to the test file.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter WalkStressRoutingTests --project-path . --timeout 180`

Expected: FAIL because AgentSystem still plans without the walk band and does not apply walk stress.

- [ ] **Step 3: Write minimal implementation**

On `Agent`:

```csharp
public bool StallElevatorSign { get; set; }
public bool StallStairsSign { get; set; }
```

In `BeginTrip` and `ReplanTrip`, call:

```csharp
var band = WalkStressRules.ResolveBand(agent);
if (_router.TryPlanTrip(agent.Cell, to, agent.Stress, agent.Role, band, out var legs) &&
    legs.Count > 0)
```

When planning fails, call `StallInPlace` and set stall signs:

```csharp
var span = agent.GoalCell.HasValue
    ? System.Math.Abs(agent.GoalCell.Value.y - agent.Cell.y)
    : 0;
var stairs = span <= StairsPathfinder.MaxStairsFloorSpan &&
    /* stairs path exists from cell to goal */;
var elevatorUsable = false; // planning already failed
WalkStressRules.StallSigns(span, stairs, elevatorUsable, out var elevSign, out var stairsSign);
agent.StallElevatorSign = elevSign;
agent.StallStairsSign = stairsSign;
```

Use the existing stairs pathfinder already owned by the router. If the router has no public stairs probe, add `TransitRouter.TryStairsPath(start, goal)` that wraps `_stairs.TryFindPath`.

Clear both flags when a trip starts with legs.

In `StartLeg`, when `leg.Kind == Walk` and the walk is elevator-related (previous or next leg is Elevator, including a transfer-floor walk), add:

```csharp
var add = WalkStressRules.ExtraStress(WalkStressRules.ResolveBand(agent), agent.Path.Count);
if (add > 0)
    agent.Stress = Mathf.Min(100f, agent.Stress + add);
```

Same-floor trips are a single Walk leg with no Elevator neighbor; do not apply this stress. Stairs legs stay on the existing over-cap rule.

Keep `RecoverIfPathStuck` at 5 game minutes. Do not add a rebuild-time replan.

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command run_tests --mode editor --filter WalkStressRoutingTests --project-path . --timeout 180`

Expected: PASS.

Also run: `unity command run_tests --mode editor --filter ElevatorRoutingTests --project-path . --timeout 180`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Agents/Agent.cs Assets/Scripts/Agents/AgentSystem.cs Assets/Scripts/Transit/TransitRouter.cs Assets/Tests/EditMode/WalkStressRoutingTests.cs
git commit -m "feat: apply walk stress and retry refused trips in place"
```

### Task 5: Thought bubbles for stuck people

**Files:**
- Create: `Assets/Scripts/Rendering/AgentProblemBubbleLayer.cs`
- Create: `Assets/Tests/EditMode/AgentProblemBubbleTests.cs`
- Modify: `Assets/Scripts/Agents/AgentView.cs`
- Modify: `Assets/Scripts/Simulation/TowerSimulation.cs`
- Test: `Assets/Tests/EditMode/AgentProblemBubbleTests.cs`

**Interfaces:**
- Consumes: `AgentSystem.IsMovementStuck`, `Agent.StallElevatorSign`, `Agent.StallStairsSign`, `ViewportCull`, `SpriteRendererPool`, `CutawayPresentation.IconAlpha`
- Produces: `AgentProblemBubbleLayer.Sync(IReadOnlyList<Agent> agents, ViewportCull viewport)` and `Pulse(float time, float orthographicSize)`
- Produces: `AgentProblemBubbleLayer.ActiveBubbleCount`

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/AgentProblemBubbleTests.cs`:

```csharp
[Test]
public void Stuck_agent_with_elevator_flag_gets_one_bubble_icon()
{
    var layer = new AgentProblemBubbleLayer(new GameObject("bubbles").transform);
    var agent = StuckAgent(elevator: true, stairs: false);
    layer.Sync(new[] { agent }, default);
    Assert.AreEqual(1, layer.ActiveBubbleCount);
}

[Test]
public void Short_trip_with_both_flags_gets_two_icons()
{
    var layer = new AgentProblemBubbleLayer(new GameObject("bubbles").transform);
    var agent = StuckAgent(elevator: true, stairs: true);
    layer.Sync(new[] { agent }, default);
    Assert.AreEqual(2, layer.ActiveIconCount);
}

[Test]
public void Moving_agent_with_path_has_no_bubble()
{
    var layer = new AgentProblemBubbleLayer(new GameObject("bubbles").transform);
    var agent = StuckAgent(elevator: true, stairs: false);
    agent.Path = new List<Vector2Int> { agent.Cell, agent.GoalCell.Value };
    agent.PathIndex = 0;
    layer.Sync(new[] { agent }, default);
    Assert.AreEqual(0, layer.ActiveBubbleCount);
}
```

```csharp
static Agent StuckAgent(bool elevator, bool stairs)
{
    var agent = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(2, 1))
    {
        Phase = AgentPhase.Moving,
        Visible = true,
        GoalCell = new Vector2Int(8, 4),
        Path = new List<Vector2Int>(),
        PathIndex = 0,
        StallElevatorSign = elevator,
        StallStairsSign = stairs,
        WorldPosition = new Vector2(2.5f, 1.5f)
    };
    return agent;
}
```

`default(ViewportCull)` has `Enabled == false`, so `Intersects` is true for every rect. Use that in Edit Mode.

Add `public int ActiveIconCount` beside `ActiveBubbleCount`. One stuck person with both flags contributes one bubble and two icons.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter AgentProblemBubbleTests --project-path . --timeout 180`

Expected: FAIL because `AgentProblemBubbleLayer` does not exist.

- [ ] **Step 3: Write minimal implementation**

Create `AgentProblemBubbleLayer` modeled on `RoomIssueBadgeLayer`:

- Parent object `AgentProblemBubbles`
- Pool sprites with `SpriteRendererPool`
- Load icons once: create sprites from `Art/Menu/elevator_normal` and `Art/Menu/stairs`. If `MenuIconArt` only returns textures, build a sprite from that texture and cache it. Do not leave magenta plate pixels; reuse the same keying `MenuIconArt` already applies, or `RoomIssueArt`-style sprite create.
- For each visible stuck agent, place icons above `WorldPosition` with a small gap.
- Pulse scale like room badges: `1 + 0.08 * sin(time * 4)`.
- Apply `CutawayPresentation.IconAlpha`.
- Skip agents outside the viewport. Do not skip stuck simulation.

Wire from `TowerSimulation` after `agentView.Sync`:

```csharp
_problemBubbles ??= new AgentProblemBubbleLayer(agentView.transform);
_problemBubbles.Sync(_agents.Agents, ViewportCull.FromCamera(Camera.main));
_problemBubbles.Pulse(Time.time, Camera.main != null ? Camera.main.orthographicSize : 12f);
```

In Play Mode, pass `ViewportCull.FromCamera(Camera.main)`. In Edit Mode tests, pass `default`. Do not add a second camera path on `AgentView`.

Sorting order above people: `AgentView.ElevatorFrontSortingOrder + 2`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command run_tests --mode editor --filter AgentProblemBubbleTests --project-path . --timeout 180`

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Rendering/AgentProblemBubbleLayer.cs Assets/Scripts/Rendering/AgentProblemBubbleLayer.cs.meta Assets/Scripts/Agents/AgentView.cs Assets/Scripts/Simulation/TowerSimulation.cs Assets/Tests/EditMode/AgentProblemBubbleTests.cs Assets/Tests/EditMode/AgentProblemBubbleTests.cs.meta
git commit -m "feat: show elevator and stairs thought bubbles on stuck people"
```

### Task 6: README and Play Mode check

**Files:**
- Modify: `README.md`
- Test: Play Mode in the existing editor

**Interfaces:**
- Consumes: Tasks 1–5 behavior
- Produces: README note and Play Mode evidence

- [ ] **Step 1: Update README**

Add a short bullet under the smart elevator routing note:

```markdown
- Movement rebalance: waiters switch sooner (`WaitWeight` 8, 10% / 4 min / 8 min). Elevator walks add class walk stress and can be refused. Refused people stay put and retry every 5 game minutes, with elevator/stairs thought bubbles. Spec: `docs/superpowers/specs/2026-12-28-tower-movement-rebalance-design.md`
```

- [ ] **Step 2: Play Mode verification**

Use the already-open Unity editor. Do not start a second instance. Do not enter Play Mode while Edit Mode tests are running.

1. Morning office load with two overlapping shafts: both cars move; a long line sheds waiters to the idle shaft.
2. One shaft and a far room: walk stress or refusal appears.
3. A refused person stays on the current cell and shows the matching thought bubble.
4. Place a closer shaft or stairs. Within 5 game minutes the person starts moving and the bubble clears.
5. Capture `Assets/Screenshots/movement-walk-stress-bubble.png`.

- [ ] **Step 3: Commit README**

```bash
git add README.md
git commit -m "docs: note elevator wait, walk stress, and problem bubbles"
```

Do not commit the screenshot unless the repo already tracks `Assets/Screenshots`.

---

## Spec coverage checklist

| Spec requirement | Task |
|---|---|
| WaitWeight 8, recheck 4, switch 10%, cooldown 8 | 1 |
| Stairs ≤3 and express unchanged | 1, 3 |
| Walk bands, 5 stress, refuse lengths | 2 |
| Skip refused elevator walks, including transfer walks | 3 |
| Apply stress when elevator walk begins | 4 |
| Stay put, keep goal, retry 5 minutes | 4 |
| Staff exempt from walk stress | 2, 3, 4 |
| Thought bubbles and signs | 5 |
| README + Play Mode | 6 |
| Red overlay | Out of scope |
