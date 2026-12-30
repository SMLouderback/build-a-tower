# Tower Red Problem Overlay Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Show an always-on red pulse wash on stuck or overly stressed people, long elevator waits, and sick, unpowered, dry, failing, or long-dirty rooms.

**Architecture:** `ProblemOverlayRules` decides who washes. `RoomInstance` stores a dirt clock stamped by `QueueCleanWork`. Saves persist `dirtySinceTotalMinutes`. `ProblemOverlayLayer` draws pooled red plates for on-screen people, landings, and rooms. Simulation keeps the problem state.

**Tech Stack:** Unity 6000.4.7f1, C#, NUnit Edit Mode tests, PowerShell.

**Spec:** `docs/superpowers/specs/2026-12-28-tower-red-problem-overlay-design.md`

## Global Constraints

- All paths are relative to `Build-A-Tower`.
- Unity 6000.4.7f1.
- Overlay is always on while a listed problem exists.
- Stress wash starts at 70 and stays on while walking. Stress 69 does not wash.
- Wait wash reuses `AgentSystem.ShouldApplyElevatorWaitStress`: living Upper more than 15 game seconds, living Mid more than 25 game seconds, staff and street more than 5 game minutes, living Lower never.
- Stuck wash uses `AgentSystem.IsMovementStuck` and stays with the thought bubble.
- Failing wash is `Condition < 40`, including broken.
- Dirt wash is maid-dirty for more than 2,880 game minutes.
- Price-only rooms do not wash.
- `#FF00FF` is key plate only. Wash red is muted, in the crime/broken family.
- Pool frequently spawned sprites. Viewport-cull plates. Off-screen targets keep simulation state.
- Economy math stays in the VPSF path.
- Preserve unrelated uncommitted work; commit only files and hunks belonging to this feature.
- Use the existing Unity editor; do not start a second Unity instance.
- Run tests from `Build-A-Tower`: `unity command run_tests --mode editor --filter <ClassName> --project-path . --timeout 180`. Use one class filter per command. Do not start Play Mode during tests.
- Include Unity-generated `.meta` files when committing new scripts.
- Before each commit, inspect `git diff --cached`. If a file contains unrelated changes, stage only this feature's hunks. Commit with explicit paths only when the whole file belongs to this feature.
- Do not change walk stress, elevator routing, thought-bubble signs, room issue badges, dirt tint, or blackout tint.

## Review Focus

1. Living Lower waiters never wash from waiting; a landing still washes if an Upper, Mid, staff, or street waiter on it has crossed their wait. Task 2.
2. Stress 70 washes a walking person who is not stuck. Task 2.
3. Dirt wash starts only after more than 2,880 game minutes, and cleaning clears the clock. Task 1 and Task 2.
4. A dirty save with missing or `<= 0` dirt clock starts that clock at load. Task 1.
5. Off-screen people, landings, and rooms skip plates; badges and bubbles still draw. Task 3 and Task 4.

## File map

- Modify `Assets/Scripts/Core/RoomInstance.cs`: dirt clock.
- Modify `Assets/Scripts/Persistence/SaveContracts.cs`: `dirtySinceTotalMinutes`.
- Modify `Assets/Scripts/Core/TowerGrid.cs`, `Assets/Scripts/Build/BuildController.cs`: pass load-time absolute minutes.
- Modify `Assets/Scripts/Agents/AgentSystem.cs`, `Assets/Scripts/Economy/CleanMode.cs`: stamp dirt clock.
- Create `Assets/Scripts/Rendering/ProblemOverlayRules.cs`.
- Create `Assets/Scripts/Rendering/ProblemOverlayLayer.cs`.
- Modify `Assets/Scripts/Simulation/TowerSimulation.cs`, `Assets/Scripts/Rendering/TilemapTowerView.cs`.
- Create `Assets/Tests/EditMode/ProblemOverlayDirtClockTests.cs`, `ProblemOverlayRulesTests.cs`, `ProblemOverlayLayerTests.cs`.
- Modify `Assets/Tests/EditMode/HealthTickTests.cs` for the `ApplyCleanResult` signature.
- Modify `README.md`.

---

### Task 1: Dirt clock and save restore

**Files:**
- Modify: `Assets/Scripts/Core/RoomInstance.cs`
- Modify: `Assets/Scripts/Persistence/SaveContracts.cs`
- Modify: `Assets/Scripts/Core/TowerGrid.cs`
- Modify: `Assets/Scripts/Build/BuildController.cs`
- Modify: `Assets/Scripts/Agents/AgentSystem.cs`
- Modify: `Assets/Scripts/Economy/CleanMode.cs`
- Modify: `Assets/Tests/EditMode/HealthTickTests.cs`
- Test: `Assets/Tests/EditMode/ProblemOverlayDirtClockTests.cs`

**Interfaces:**
- Produces: `RoomInstance.DirtySinceTotalMinutes` (`float`, unset `-1`)
- Produces: `RoomInstance.QueueCleanWork(float minutes, float nowTotalMinutes)`
- Produces: `RoomInstance.QueueCleanWork(float minutes)` kept as a test fallback that stamps `0`
- Produces: `RoomSnapshotV1.dirtySinceTotalMinutes`
- Produces: `TowerGrid.RestoreRooms(..., float nowRealtime, float nowTotalMinutes = 360f)`
- Produces: `RoomInstance.RestoreSnapshot(..., float nowRealtime, float nowTotalMinutes = 360f)`
- Produces: `CleanModeRules.ApplyCleanResult(RoomInstance room, CleanMode mode, float unitRoll, float nowTotalMinutes)`
- Consumes: existing `QueueCleanWork`, `ClearDirty`, `CaptureSnapshot`, `RestoreSnapshot`

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/ProblemOverlayDirtClockTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ProblemOverlayDirtClockTests
    {
        [Test]
        public void First_clean_queue_stamps_dirt_clock_and_later_work_keeps_it()
        {
            var room = Hotel();
            Assert.AreEqual(-1f, room.DirtySinceTotalMinutes);

            room.QueueCleanWork(15f, 100f);
            Assert.AreEqual(100f, room.DirtySinceTotalMinutes);

            room.QueueCleanWork(15f, 140f);
            Assert.AreEqual(100f, room.DirtySinceTotalMinutes);
        }

        [Test]
        public void Cleaning_clears_the_dirt_clock()
        {
            var room = Hotel();
            room.QueueCleanWork(15f, 100f);
            room.ApplyCleanWork(15f);
            Assert.IsFalse(room.Dirty);
            Assert.AreEqual(-1f, room.DirtySinceTotalMinutes);
        }

        [Test]
        public void Snapshot_round_trip_keeps_dirt_clock()
        {
            var room = Hotel();
            room.QueueCleanWork(15f, 250f);
            var snapshot = room.CaptureSnapshot(0f);
            Assert.AreEqual(250f, snapshot.dirtySinceTotalMinutes);

            var loaded = Hotel();
            loaded.RestoreSnapshot(snapshot, 0f, 900f);
            Assert.AreEqual(250f, loaded.DirtySinceTotalMinutes);
        }

        [Test]
        public void Dirty_save_with_missing_clock_starts_at_load()
        {
            var room = Hotel();
            room.QueueCleanWork(15f, 250f);
            var snapshot = room.CaptureSnapshot(0f);
            snapshot.dirtySinceTotalMinutes = 0f;

            var loaded = Hotel();
            loaded.RestoreSnapshot(snapshot, 0f, 900f);
            Assert.IsTrue(loaded.Dirty);
            Assert.AreEqual(900f, loaded.DirtySinceTotalMinutes);
        }

        static RoomInstance Hotel()
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "hotel_room";
            type.category = RoomCategory.Hotel;
            type.size = new Vector2Int(4, 1);
            return new RoomInstance(1, type, Vector2Int.zero, type.size);
        }
    }
}
```

Update `HealthTickTests` `ApplyCleanResult` calls to pass `nowTotalMinutes: 100f`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter ProblemOverlayDirtClockTests --project-path . --timeout 180`

Expected: FAIL because `DirtySinceTotalMinutes` and the new `QueueCleanWork` / `RestoreSnapshot` signatures do not exist.

- [ ] **Step 3: Write minimal implementation**

On `RoomInstance`:

```csharp
public float DirtySinceTotalMinutes { get; private set; } = -1f;

public void QueueCleanWork(float minutes, float nowTotalMinutes)
{
    if (minutes <= 0f) return;
    if (!Dirty || DirtySinceTotalMinutes < 0f)
        DirtySinceTotalMinutes = nowTotalMinutes;
    Dirty = true;
    CleanWorkRemaining += minutes;
}

public void ClearDirty()
{
    Dirty = false;
    CleanWorkRemaining = 0f;
    DirtySinceTotalMinutes = -1f;
}
```

Keep `QueueCleaning` calling `QueueCleanWork(minutes, nowTotalMinutes)`. Keep a one-argument `QueueCleanWork(float minutes)` that calls `QueueCleanWork(minutes, 0f)` so existing tests still compile. Production callers must pass the current absolute game minutes.

Capture `dirtySinceTotalMinutes = DirtySinceTotalMinutes`. Restore:

```csharp
Dirty = snapshot.dirty;
CleanWorkRemaining = Dirty ? Mathf.Max(0f, snapshot.cleanWorkRemaining) : 0f;
if (!Dirty)
    DirtySinceTotalMinutes = -1f;
else if (snapshot.dirtySinceTotalMinutes <= 0f)
    DirtySinceTotalMinutes = nowTotalMinutes;
else
    DirtySinceTotalMinutes = snapshot.dirtySinceTotalMinutes;
```

Add optional `float nowTotalMinutes = 360f` to `RestoreSnapshot` and `TowerGrid.RestoreRooms`. `BuildController` load passes `simulation.Clock.DayIndex * GameClock.MinutesPerDay + simulation.Clock.MinuteOfDay`. If the clock is missing at load, use `6 * 60`.

Pass `_nowTotalMinutes` from `AgentSystem` into every `QueueCleanWork` and `ApplyCleanResult`. Add `nowTotalMinutes` to `CleanModeRules.ApplyCleanResult`. Update `HealthTickTests` `ApplyCleanResult` calls to pass `100f`. Existing restore tests can keep the old argument lists.

Add `dirtySinceTotalMinutes` to `RoomSnapshotV1`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command run_tests --mode editor --filter ProblemOverlayDirtClockTests --project-path . --timeout 180`

Expected: PASS, 4/4.

Then run: `unity command run_tests --mode editor --filter HealthTickTests --project-path . --timeout 180`

Expected: PASS.

Then run: `unity command run_tests --mode editor --filter TowerGridRestoreTests --project-path . --timeout 180`

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Core/RoomInstance.cs Assets/Scripts/Persistence/SaveContracts.cs Assets/Scripts/Core/TowerGrid.cs Assets/Scripts/Build/BuildController.cs Assets/Scripts/Agents/AgentSystem.cs Assets/Scripts/Economy/CleanMode.cs Assets/Tests/EditMode/ProblemOverlayDirtClockTests.cs Assets/Tests/EditMode/ProblemOverlayDirtClockTests.cs.meta Assets/Tests/EditMode/HealthTickTests.cs
git commit -m "feat: stamp and save room dirt clocks"
```

---

### Task 2: Overlay rules

**Files:**
- Create: `Assets/Scripts/Rendering/ProblemOverlayRules.cs`
- Test: `Assets/Tests/EditMode/ProblemOverlayRulesTests.cs`

**Interfaces:**
- Produces: `ProblemOverlayRules.StressWashThreshold = 70f`
- Produces: `ProblemOverlayRules.DirtyWashAfterMinutes = 2880f`
- Produces: `ProblemOverlayRules.PersonNeedsWash(Agent agent)`
- Produces: `ProblemOverlayRules.WaiterNeedsWash(Agent agent)`
- Produces: `ProblemOverlayRules.LandingNeedsWash(IReadOnlyList<Agent> agents, int shaftId, int floor)`
- Produces: `ProblemOverlayRules.RoomNeedsWash(RoomInstance room, float waterPressure, float nowTotalMinutes)`
- Consumes: `AgentSystem.IsMovementStuck`, `AgentSystem.ShouldApplyElevatorWaitStress`, `RoomIssueRules.LacksPower`, `RoomIssueRules.LacksWater`, `RoomInstance.DirtySinceTotalMinutes`

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/ProblemOverlayRulesTests.cs`:

```csharp
using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ProblemOverlayRulesTests
    {
        [Test]
        public void Stuck_person_washes_immediately()
        {
            var agent = Walker();
            agent.Phase = AgentPhase.Moving;
            agent.GoalCell = new Vector2Int(4, 1);
            agent.Path = new List<Vector2Int>();
            Assert.IsTrue(ProblemOverlayRules.PersonNeedsWash(agent));
        }

        [Test]
        public void Stress_69_does_not_wash_and_70_washes_while_walking()
        {
            var agent = Walker();
            agent.Stress = 69f;
            Assert.IsFalse(ProblemOverlayRules.PersonNeedsWash(agent));
            agent.Stress = 70f;
            Assert.IsTrue(ProblemOverlayRules.PersonNeedsWash(agent));
        }

        [Test]
        public void Upper_waiter_washes_after_15_game_seconds()
        {
            var agent = LivingWaiter(CondoLuxury.UpperStandardId, LuxuryBand.Upper, AgentRole.CondoResident);
            agent.ElevatorWaitMinutes = 15f / 60f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(agent));
            agent.ElevatorWaitMinutes = 16f / 60f;
            Assert.IsTrue(ProblemOverlayRules.WaiterNeedsWash(agent));
        }

        [Test]
        public void Mid_waiter_washes_after_25_game_seconds()
        {
            var agent = LivingWaiter(CondoLuxury.MidStandardId, LuxuryBand.Mid, AgentRole.CondoResident);
            agent.ElevatorWaitMinutes = 25f / 60f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(agent));
            agent.ElevatorWaitMinutes = 26f / 60f;
            Assert.IsTrue(ProblemOverlayRules.WaiterNeedsWash(agent));
        }

        [Test]
        public void Staff_waiter_washes_after_5_game_minutes()
        {
            var maid = new Agent(2, AgentRole.Maid, null, Vector2Int.zero)
            {
                Phase = AgentPhase.WaitingAtElevator,
                ElevatorShaftId = 9,
                Visible = true
            };
            maid.ElevatorWaitMinutes = 5f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(maid));
            maid.ElevatorWaitMinutes = 5.01f;
            Assert.IsTrue(ProblemOverlayRules.WaiterNeedsWash(maid));
        }

        [Test]
        public void Lower_living_waiter_does_not_wash_from_waiting()
        {
            Assert.IsFalse(TenantClassStress.ElevWaitStress(TenantClass.Lower, waitSeconds: 30f * 60f));

            var agent = LivingWaiter(CondoLuxury.MidStandardId, LuxuryBand.Mid, AgentRole.CondoResident);
            agent.ElevatorWaitMinutes = 25f / 60f;
            Assert.IsFalse(ProblemOverlayRules.WaiterNeedsWash(agent));
        }

        [Test]
        public void Landing_washes_when_one_waiter_has_crossed_their_wait()
        {
            var mid = LivingWaiter(CondoLuxury.MidStandardId, LuxuryBand.Mid, AgentRole.CondoResident);
            mid.ElevatorWaitMinutes = 25f / 60f;
            mid.ElevatorShaftId = 4;
            mid.Cell = new Vector2Int(2, 3);

            var upper = LivingWaiter(CondoLuxury.UpperStandardId, LuxuryBand.Upper, AgentRole.CondoResident);
            upper.ElevatorWaitMinutes = 16f / 60f;
            upper.ElevatorShaftId = 4;
            upper.Cell = new Vector2Int(2, 3);

            Assert.IsFalse(ProblemOverlayRules.LandingNeedsWash(new[] { mid }, 4, 3));
            Assert.IsTrue(ProblemOverlayRules.LandingNeedsWash(new[] { mid, upper }, 4, 3));
        }

        [Test]
        public void Sick_unpowered_dry_failing_and_long_dirty_rooms_wash()
        {
            var sick = Hotel(LuxuryBand.Base);
            sick.SetSick(true);
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(sick, 100f, 0f));

            var dark = Office();
            dark.Powered = false;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(dark, 100f, 0f));

            var dry = Hotel(LuxuryBand.Upper);
            dry.Powered = true;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(dry, 40f, 0f));

            var failing = Office();
            failing.Powered = true;
            failing.Condition = 39;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(failing, 100f, 0f));
            failing.Condition = 0;
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(failing, 100f, 0f));
            failing.Condition = 40;
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(failing, 100f, 0f));
        }

        [Test]
        public void Maid_room_washes_after_48_hours_and_cleaning_clears_it()
        {
            var room = Hotel(LuxuryBand.Base);
            room.Powered = true;
            room.QueueCleanWork(15f, 100f);
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(room, 100f, 100f + 2880f));
            Assert.IsTrue(ProblemOverlayRules.RoomNeedsWash(room, 100f, 100f + 2880.01f));
            room.ApplyCleanWork(15f);
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(room, 100f, 100f + 4000f));
        }

        [Test]
        public void Price_only_room_does_not_wash()
        {
            var hotel = Hotel(LuxuryBand.Base);
            hotel.Powered = true;
            hotel.PriceTier = PricePricing.TierMax;
            Assert.IsFalse(ProblemOverlayRules.RoomNeedsWash(hotel, 100f, 0f));
        }

        static Agent Walker()
        {
            return new Agent(1, AgentRole.OfficeWorker, null, Vector2Int.zero)
            {
                Phase = AgentPhase.Moving,
                Visible = true,
                Path = new List<Vector2Int> { Vector2Int.zero, new Vector2Int(1, 0) },
                PathIndex = 0,
                GoalCell = new Vector2Int(1, 0)
            };
        }

        static Agent LivingWaiter(string typeId, LuxuryBand band, AgentRole role)
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = typeId;
            type.category = RoomCategory.Condo;
            type.luxuryBand = band;
            type.size = Vector2Int.one;
            var home = new RoomInstance(1, type, Vector2Int.zero, Vector2Int.one);
            return new Agent(1, role, home, Vector2Int.zero)
            {
                Phase = AgentPhase.WaitingAtElevator,
                ElevatorShaftId = 4,
                Visible = true
            };
        }

        static RoomInstance Hotel(LuxuryBand band)
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "hotel_room";
            type.category = RoomCategory.Hotel;
            type.luxuryBand = band;
            type.size = new Vector2Int(4, 1);
            var room = new RoomInstance(1, type, Vector2Int.zero, type.size) { Powered = true };
            return room;
        }

        static RoomInstance Office()
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "office_unit";
            type.category = RoomCategory.Office;
            type.size = new Vector2Int(4, 1);
            return new RoomInstance(2, type, Vector2Int.zero, type.size);
        }
    }
}
```

Living Lower wait wash stays on `ShouldApplyElevatorWaitStress`. Catalog living rooms currently resolve to Mid or Upper, so the Lower test locks `TenantClassStress` and a Mid waiter who has not yet crossed 25 seconds. `WaiterNeedsWash` must still call `ShouldApplyElevatorWaitStress`, which already exempts `TenantClass.Lower`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter ProblemOverlayRulesTests --project-path . --timeout 180`

Expected: FAIL because `ProblemOverlayRules` does not exist.

- [ ] **Step 3: Write minimal implementation**

Create `Assets/Scripts/Rendering/ProblemOverlayRules.cs`:

```csharp
using System.Collections.Generic;

namespace BuildATower
{
    public static class ProblemOverlayRules
    {
        public const float StressWashThreshold = 70f;
        public const float DirtyWashAfterMinutes = 2880f;

        public static bool PersonNeedsWash(Agent agent)
        {
            if (agent == null || !agent.Visible) return false;
            return AgentSystem.IsMovementStuck(agent) || agent.Stress >= StressWashThreshold;
        }

        public static bool WaiterNeedsWash(Agent agent)
        {
            if (agent == null || !agent.Visible) return false;
            if (agent.Phase != AgentPhase.WaitingAtElevator || agent.ElevatorShaftId == 0)
                return false;
            return AgentSystem.ShouldApplyElevatorWaitStress(agent);
        }

        public static bool LandingNeedsWash(IReadOnlyList<Agent> agents, int shaftId, int floor)
        {
            if (agents == null || shaftId == 0) return false;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (!WaiterNeedsWash(agent)) continue;
                if (agent.ElevatorShaftId != shaftId) continue;
                if (agent.Cell.y != floor) continue;
                return true;
            }
            return false;
        }

        public static bool RoomNeedsWash(RoomInstance room, float waterPressure, float nowTotalMinutes)
        {
            if (room?.Type == null) return false;
            if (room.Sick) return true;
            if (RoomIssueRules.LacksPower(room)) return true;
            if (RoomIssueRules.LacksWater(room, waterPressure)) return true;
            if (room.Condition < 40) return true;
            if (!room.Dirty || room.DirtySinceTotalMinutes < 0f) return false;
            return nowTotalMinutes - room.DirtySinceTotalMinutes > DirtyWashAfterMinutes;
        }
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command run_tests --mode editor --filter ProblemOverlayRulesTests --project-path . --timeout 180`

Expected: PASS.

If a condo id does not resolve as living Upper/Mid/Lower, fix the test ids to the catalog ids `ClassClashRulesTests` already uses, then rerun this class only.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Rendering/ProblemOverlayRules.cs Assets/Scripts/Rendering/ProblemOverlayRules.cs.meta Assets/Tests/EditMode/ProblemOverlayRulesTests.cs Assets/Tests/EditMode/ProblemOverlayRulesTests.cs.meta
git commit -m "feat: add red overlay problem rules"
```

---

### Task 3: Pooled overlay plates

**Files:**
- Create: `Assets/Scripts/Rendering/ProblemOverlayLayer.cs`
- Test: `Assets/Tests/EditMode/ProblemOverlayLayerTests.cs`

**Interfaces:**
- Produces: `ProblemOverlayLayer.SyncPeople(IReadOnlyList<Agent> agents, ViewportCull viewport)`
- Produces: `ProblemOverlayLayer.SyncRooms(IReadOnlyList<RoomInstance> rooms, float waterPressure, float nowTotalMinutes, ViewportCull viewport)`
- Produces: `ProblemOverlayLayer.Pulse(float time)`
- Produces: `ProblemOverlayLayer.ActivePersonWashCount`, `ActiveLandingWashCount`, `ActiveRoomWashCount`
- Consumes: `ProblemOverlayRules`, `SpriteRendererPool`, `ViewportCull`

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/ProblemOverlayLayerTests.cs`:

```csharp
using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class ProblemOverlayLayerTests
    {
        [Test]
        public void Stressed_person_gets_one_plate()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var agent = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(2, 1))
            {
                Visible = true,
                Stress = 70f,
                WorldPosition = new Vector2(2.5f, 1.5f),
                Phase = AgentPhase.Moving,
                Path = new List<Vector2Int> { new Vector2Int(2, 1), new Vector2Int(3, 1) },
                GoalCell = new Vector2Int(3, 1)
            };
            layer.SyncPeople(new[] { agent }, default);
            Assert.AreEqual(1, layer.ActivePersonWashCount);
        }

        [Test]
        public void Offscreen_person_skips_the_plate()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var agent = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(40, 8))
            {
                Visible = true,
                Stress = 80f,
                WorldPosition = new Vector2(40.5f, 8.5f),
                Phase = AgentPhase.Idle
            };
            var cull = ViewportCull.FromRect(new Rect(0f, 0f, 8f, 6f));
            layer.SyncPeople(new[] { agent }, cull);
            Assert.AreEqual(0, layer.ActivePersonWashCount);
        }

        [Test]
        public void Problem_room_gets_one_plate_and_price_only_does_not()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var sick = Room(true);
            var priced = Room(false);
            priced.PriceTier = PricePricing.TierMax;
            layer.SyncRooms(new[] { sick, priced }, 100f, 0f, default);
            Assert.AreEqual(1, layer.ActiveRoomWashCount);
        }

        [Test]
        public void Long_wait_landing_gets_one_plate()
        {
            var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
            var maid = new Agent(3, AgentRole.Maid, null, new Vector2Int(5, 2))
            {
                Visible = true,
                Phase = AgentPhase.WaitingAtElevator,
                ElevatorShaftId = 11,
                ElevatorWaitMinutes = 6f,
                WorldPosition = new Vector2(5.5f, 2.5f)
            };
            layer.SyncPeople(new[] { maid }, default);
            Assert.AreEqual(1, layer.ActivePersonWashCount);
            Assert.AreEqual(1, layer.ActiveLandingWashCount);
        }

        static RoomInstance Room(bool sick)
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "hotel_room";
            type.category = RoomCategory.Hotel;
            type.size = new Vector2Int(4, 1);
            var room = new RoomInstance(sick ? 1 : 2, type, Vector2Int.zero, type.size)
            {
                Powered = true
            };
            room.SetSick(sick);
            return room;
        }
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter ProblemOverlayLayerTests --project-path . --timeout 180`

Expected: FAIL because `ProblemOverlayLayer` does not exist.

- [ ] **Step 3: Write minimal implementation**

Create `ProblemOverlayLayer` modeled on `RoomIssueBadgeLayer`:

- Parent objects `ProblemPersonWashes`, `ProblemLandingWashes`, `ProblemRoomWashes`
- One reusable white sprite from a 1x1 texture
- Color `new Color(0.78f, 0.22f, 0.18f, alpha)`
- Sort order `CutawayPresentation.IconSort - 1`
- Person plate size about `0.7 x 1.1` at `WorldPosition`
- Room plate covers `Origin` and `Size`
- Landing plate covers the shaft cell: for each waiting washer, place a 1x1 plate at `(shaft lookup x, floor)`. If the shaft room is not available in this task, place the landing plate at the waiter's cell. Task 4 passes shaft rooms.
- `Pulse`: alpha `0.16 + 0.12 * (0.5 + 0.5 * sin(time * 4))`
- Skip targets outside `ViewportCull`
- Count active plates for tests

`SyncPeople` draws person plates for `PersonNeedsWash` or `WaiterNeedsWash`, and landing plates for unique `(ElevatorShaftId, Cell.y)` pairs that pass `LandingNeedsWash`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity command run_tests --mode editor --filter ProblemOverlayLayerTests --project-path . --timeout 180`

Expected: PASS, 4/4.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Rendering/ProblemOverlayLayer.cs Assets/Scripts/Rendering/ProblemOverlayLayer.cs.meta Assets/Tests/EditMode/ProblemOverlayLayerTests.cs Assets/Tests/EditMode/ProblemOverlayLayerTests.cs.meta
git commit -m "feat: draw pooled red problem washes"
```

---

### Task 4: Wire overlay, README, and Play Mode check

**Files:**
- Modify: `Assets/Scripts/Simulation/TowerSimulation.cs`
- Modify: `Assets/Scripts/Rendering/TilemapTowerView.cs`
- Modify: `Assets/Scripts/Rendering/ProblemOverlayLayer.cs` if landing plates need shaft origins
- Modify: `README.md`

**Interfaces:**
- Consumes: `ProblemOverlayLayer.SyncPeople`, `SyncRooms`, `Pulse`
- Consumes: `TowerSimulation.Clock`, `Water.PressurePercent`, `Agents.Agents`, `BuildController.Grid.Rooms`

- [ ] **Step 1: Write the failing test**

Add to `ProblemOverlayLayerTests`:

```csharp
[Test]
public void Landing_plate_uses_shaft_origin_when_rooms_are_supplied()
{
    var layer = new ProblemOverlayLayer(new GameObject("overlay").transform);
    var shaftType = ScriptableObject.CreateInstance<RoomTypeSO>();
    shaftType.id = "elevator_shaft";
    shaftType.isElevatorShaft = true;
    shaftType.size = new Vector2Int(1, 4);
    var shaft = new RoomInstance(11, shaftType, new Vector2Int(7, 0), shaftType.size);
    var maid = new Agent(3, AgentRole.Maid, null, new Vector2Int(6, 2))
    {
        Visible = true,
        Phase = AgentPhase.WaitingAtElevator,
        ElevatorShaftId = 11,
        ElevatorWaitMinutes = 6f,
        WorldPosition = new Vector2(6.4f, 2.5f)
    };
    layer.SyncPeople(new[] { maid }, default, new[] { shaft });
    Assert.AreEqual(1, layer.ActiveLandingWashCount);
    Assert.AreEqual(7.5f, layer.LandingWashXForTests(11, 2), 0.01f);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter ProblemOverlayLayerTests --project-path . --timeout 180`

Expected: FAIL because the rooms overload and `LandingWashXForTests` do not exist.

- [ ] **Step 3: Write minimal implementation**

Extend `SyncPeople` with an optional rooms list. Resolve shaft origin by `InstanceId`. Place the landing plate at `(shaft.Origin.x + 0.5, floor + 0.5)`. Add `LandingWashXForTests`.

In `TowerSimulation`, after thought bubbles:

```csharp
_problemOverlay ??= new ProblemOverlayLayer(agentView.transform);
var now = _clock.DayIndex * GameClock.MinutesPerDay + _clock.MinuteOfDay;
_problemOverlay.SyncPeople(_agents.Agents, ViewportCull.FromCamera(Camera.main), build?.Grid?.Rooms);
_problemOverlay.Pulse(Time.time);
```

Keep room plates on `TilemapTowerView` so they share the room viewport. In `SyncIssueBadges`, after badges:

```csharp
_problemOverlayRooms ??= new ProblemOverlayLayer(transform);
var pressure = simulation != null && simulation.Water.Demand > 0
    ? simulation.Water.PressurePercent
    : 100f;
var now = simulation?.Clock != null
    ? simulation.Clock.DayIndex * GameClock.MinutesPerDay + simulation.Clock.MinuteOfDay
    : 0f;
_problemOverlayRooms.SyncRooms(build.Grid.Rooms, pressure, now, CurrentViewport());
_problemOverlayRooms.Pulse(Time.time);
```

Use two layer instances only if people and rooms have different parents. Prefer one `ProblemOverlayLayer` owned by `TowerSimulation` if `TilemapTowerView` can call it; otherwise keep room washes on the view and people/landings on the simulation. Do not draw a target twice.

README: after the movement rebalance bullet, add that stuck people, stress 70, long elevator waits, and sick/unpowered/dry/failing/48-hour dirty rooms show an always-on red wash. Spec path: `docs/superpowers/specs/2026-12-28-tower-red-problem-overlay-design.md`.

- [ ] **Step 4: Run tests and Play Mode check**

Run: `unity command run_tests --mode editor --filter ProblemOverlayLayerTests --project-path . --timeout 180`

Expected: PASS.

Then run `ProblemOverlayRulesTests` and `ProblemOverlayDirtClockTests` the same way, one class at a time. Expected: PASS.

Play Mode, using the existing editor only: spawn or find a stuck or stressed person, a waiter past their class wait, and a sick or unpowered room. Confirm the red wash, and confirm badges and thought bubbles still show. Save a screenshot under `Assets/Screenshots/` and leave it untracked.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Simulation/TowerSimulation.cs Assets/Scripts/Rendering/TilemapTowerView.cs Assets/Scripts/Rendering/ProblemOverlayLayer.cs README.md Assets/Tests/EditMode/ProblemOverlayLayerTests.cs
git commit -m "feat: show always-on red problem washes"
```

---

## Self-review notes

- Spec success criteria 1-9 map to Tasks 1-4.
- Wait thresholds reuse `ShouldApplyElevatorWaitStress`, matching the spec.
- Restore treats dirty `dirtySinceTotalMinutes <= 0` as a missing clock.
- `WaiterNeedsWash` must call `ShouldApplyElevatorWaitStress` so living Lower stays exempt even though catalog homes currently resolve to Mid or Upper.
