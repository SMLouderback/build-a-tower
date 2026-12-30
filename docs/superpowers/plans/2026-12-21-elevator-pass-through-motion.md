# Elevator Pass-Through Motion Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Keep elevator cars moving at constant speed through floors with no pickup or drop-off, and use ease-in-out only when leaving rest or approaching a real stop.

**Architecture:** The sim still steps one floor at a time. Each moving leg stores `LegUsesEase`. `PublishMotion` writes `ContinuousFloor` with linear `t` or `EaseInOutQuad(t)` from that flag. Renderers keep reading `ContinuousFloor`.

**Tech Stack:** Unity 6000.4.7f1, C# Edit Mode NUnit.

## Global Constraints

- Spec: `docs/superpowers/specs/2026-12-21-elevator-pass-through-motion-design.md`.
- Stop rules stay `WillStopAt` / `ShouldStop`. Do not change who boards or alights.
- Times stay `MinutesPerPassingFloor` 0.35, `MinutesPerFloor` 0.75, `DoorDwellMinutes` 0.25.
- `_speedMultiplier` and express `ExpressSpeedMultiplier` still divide travel time.
- `ElevatorSystem.PublishMotion` remains the only writer of `ContinuousFloor`.
- Give a heads-up before Unity takes focus, recompiles, plays, or runs tests.
- If the Build-A-Tower editor is already open, do not start a second batchmode Unity against the same project. Use editor MCP `run_tests` after the heads-up.
- Commits happen in the Build-A-Tower repo. Do not commit Escape parent files unless asked.
- Do not revert unrelated dirty dollhouse art.

## File map

| Path | Role |
|---|---|
| `Assets/Scripts/Rendering/CutawayPresentation.cs` | `CarVisualFloor` linear vs ease |
| `Assets/Tests/EditMode/CutawayPresentationTests.cs` | Halfway linear and ease visual-floor tests |
| `Assets/Scripts/Transit/ElevatorCar.cs` | `LegUsesEase` flag |
| `Assets/Scripts/Transit/ElevatorSystem.cs` | Set the flag when a leg starts; `PublishMotion` uses it |
| `Assets/Tests/EditMode/ElevatorTests.cs` | Later-pass linear, stop-approach ease, depart-then-pass |
| `Assets/Tests/EditMode/CoreLogicUpgradeTests.cs` | Existing stop-approach `ContinuousFloor` ease check stays valid |

---

### Task 1: CarVisualFloor linear vs ease

**Files:**
- Modify: `Assets/Scripts/Rendering/CutawayPresentation.cs:42-51`
- Modify: `Assets/Tests/EditMode/CutawayPresentationTests.cs`

**Interfaces:**
- Consumes: `CutawayPresentation.EaseInOutQuad(float)`, `ElevatorCar`
- Produces: `CutawayPresentation.CarVisualFloor(ElevatorCar car, float travelMinutes, bool usesEase)`

- [ ] **Step 1: Write the failing tests**

Replace `Moving_car_eases_between_floors` and add the linear case in `Assets/Tests/EditMode/CutawayPresentationTests.cs`:

```csharp
[Test]
public void Moving_car_eases_between_floors()
{
    var car = new ElevatorCar
    {
        Floor = 4,
        Direction = ElevatorDirection.Up,
        State = ElevatorCarState.Moving,
        StateMinutes = ElevatorCar.MinutesPerFloor * 0.5f
    };
    var y = CutawayPresentation.CarVisualFloor(car, ElevatorCar.MinutesPerFloor, usesEase: true);
    Assert.AreEqual(4f + CutawayPresentation.EaseInOutQuad(0.5f), y, 0.0001f);
}

[Test]
public void Moving_car_later_pass_is_linear()
{
    var car = new ElevatorCar
    {
        Floor = 2,
        Direction = ElevatorDirection.Up,
        State = ElevatorCarState.Moving,
        StateMinutes = ElevatorCar.MinutesPerPassingFloor * 0.5f
    };
    var y = CutawayPresentation.CarVisualFloor(car, ElevatorCar.MinutesPerPassingFloor, usesEase: false);
    Assert.AreEqual(2.5f, y, 0.0001f);
}
```

- [ ] **Step 2: Run tests to verify they fail**

Heads-up first. Then Unity MCP `run_tests` with filter `CutawayPresentationTests`.
Expected: FAIL, `CarVisualFloor` does not take `usesEase`.

- [ ] **Step 3: Write minimal implementation**

In `Assets/Scripts/Rendering/CutawayPresentation.cs` replace `CarVisualFloor`:

```csharp
public static float CarVisualFloor(ElevatorCar car, float travelMinutes, bool usesEase)
{
    if (car == null) return 0f;
    if (car.State != ElevatorCarState.Moving || travelMinutes <= 0f)
        return car.Floor;

    var t = car.StateMinutes / travelMinutes;
    if (t < 0f) t = 0f;
    if (t > 1f) t = 1f;
    if (usesEase)
        t = EaseInOutQuad(t);
    var step = car.Direction == ElevatorDirection.Down ? -t : t;
    return car.Floor + step;
}
```

- [ ] **Step 4: Run tests to verify they pass**

Heads-up first. Filter `CutawayPresentationTests`.
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Rendering/CutawayPresentation.cs Assets/Tests/EditMode/CutawayPresentationTests.cs
git commit -m "feat: ease elevator visual floor only when a leg asks for it"
```

---

### Task 2: PublishMotion uses LegUsesEase

**Files:**
- Modify: `Assets/Scripts/Transit/ElevatorCar.cs`
- Modify: `Assets/Scripts/Transit/ElevatorSystem.cs:764-779`
- Modify: `Assets/Tests/EditMode/ElevatorTests.cs`

**Interfaces:**
- Consumes: `ElevatorCar.LegTravelMinutes`, `ElevatorCar.StateMinutes`
- Produces: `ElevatorCar.LegUsesEase` (`bool`, default false). `PublishMotion` reads it.

- [ ] **Step 1: Write the failing test**

Add to `Assets/Tests/EditMode/ElevatorTests.cs`:

```csharp
[Test]
public void Later_passing_floor_continuous_floor_is_linear()
{
    var grid = new TowerGrid();
    grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
    Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
    TestPower.Energize(grid);
    Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
    TestPower.Energize(grid);

    var system = new ElevatorSystem();
    system.SyncFromGrid(grid);
    var shaft = system.Shafts[0];
    system.SetPassengerDestination(1, 4);
    Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

    system.Tick(ElevatorCar.DoorDwellMinutes);
    Assert.AreEqual(1, shaft.Car.PassengerIds.Count);

    system.Tick(ElevatorCar.MinutesPerPassingFloor);
    Assert.AreEqual(1, shaft.Car.Floor);
    Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);

    system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.5f);
    Assert.AreEqual(1, shaft.Car.Floor);
    Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
    Assert.AreEqual(1.5f, shaft.Car.ContinuousFloor, 0.02f);
}
```

- [ ] **Step 2: Run test to verify it fails**

Heads-up first. Filter `ElevatorTests.Later_passing_floor_continuous_floor_is_linear`.
Expected: FAIL, halfway `ContinuousFloor` is the ease value, not 1.5.

- [ ] **Step 3: Write minimal implementation**

Add to `ElevatorCar` beside `LegTravelMinutes`:

```csharp
/// <summary>True when this moving leg eases in and out.</summary>
public bool LegUsesEase;
```

Replace `PublishMotion`:

```csharp
static void PublishMotion(ElevatorShaftRuntime shaft, float travelMinutes)
{
    var car = shaft?.Car;
    if (car == null) return;
    if (car.State != ElevatorCarState.Moving || travelMinutes <= 0f)
    {
        car.ContinuousFloor = car.Floor;
        return;
    }

    var t = car.StateMinutes / travelMinutes;
    if (t < 0f) t = 0f;
    if (t > 1f) t = 1f;
    if (car.LegUsesEase)
        t = CutawayPresentation.EaseInOutQuad(t);
    var step = car.Direction == ElevatorDirection.Down ? -t : t;
    car.ContinuousFloor = car.Floor + step;
}
```

Until Task 3 sets the flag, default `false` makes every moving leg linear, so this test can pass after Task 2. Task 3 restores ease on stop and depart legs.

- [ ] **Step 4: Run test to verify it passes**

Heads-up first. Filter `ElevatorTests`.
Expected: `Later_passing_floor_continuous_floor_is_linear` PASS. Timing tests still PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Transit/ElevatorCar.cs Assets/Scripts/Transit/ElevatorSystem.cs Assets/Tests/EditMode/ElevatorTests.cs
git commit -m "feat: publish linear elevator motion on passing legs"
```

---

### Task 3: Ease on stop approach and leaving rest

**Files:**
- Modify: `Assets/Scripts/Transit/ElevatorSystem.cs:603-644`
- Modify: `Assets/Tests/EditMode/ElevatorTests.cs`
- Modify: `Assets/Tests/EditMode/CoreLogicUpgradeTests.cs` only if the existing halfway ease assert needs the new flag (it should still pass once the flag is set)

**Interfaces:**
- Consumes: `WillStopAt(shaft, nextFloor)`, `ElevatorCar.LegUsesEase`
- Produces: `void BeginLeg(ElevatorShaftRuntime shaft, bool leftIdle)` that sets `LegTravelMinutes` and `LegUsesEase`

- [ ] **Step 1: Write the failing tests**

Add to `Assets/Tests/EditMode/ElevatorTests.cs`:

```csharp
[Test]
public void Stop_approach_continuous_floor_eases()
{
    var grid = new TowerGrid();
    grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
    Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
    TestPower.Energize(grid);
    Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 2, out _));
    TestPower.Energize(grid);

    var system = new ElevatorSystem();
    system.SyncFromGrid(grid);
    var shaft = system.Shafts[0];
    system.SetPassengerDestination(1, 1);
    Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

    system.Tick(ElevatorCar.DoorDwellMinutes);
    Assert.Contains(1, shaft.Car.PassengerIds);

    system.Tick(ElevatorCar.MinutesPerFloor * 0.5f);
    Assert.AreEqual(0, shaft.Car.Floor);
    Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
    Assert.IsTrue(shaft.Car.LegUsesEase);
    Assert.AreEqual(CutawayPresentation.EaseInOutQuad(0.5f), shaft.Car.ContinuousFloor, 0.02f);
}

[Test]
public void Departing_leg_eases_then_later_pass_is_linear()
{
    var grid = new TowerGrid();
    grid.TryPlaceLobby(Lobby(), 0, 40, 0, out _);
    Assert.IsTrue(grid.TryPlace(Elevator(), new Vector2Int(0, 0), out var elevator));
    TestPower.Energize(grid);
    Assert.IsTrue(grid.TryExtendElevator(elevator, 0, 4, out _));
    TestPower.Energize(grid);

    var system = new ElevatorSystem();
    system.SyncFromGrid(grid);
    var shaft = system.Shafts[0];
    system.SetPassengerDestination(1, 4);
    Assert.IsTrue(system.TryEnqueue(1, shaft.X, 0, ElevatorDirection.Up));

    system.Tick(ElevatorCar.DoorDwellMinutes);
    system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.5f);
    Assert.AreEqual(0, shaft.Car.Floor);
    Assert.AreEqual(ElevatorCarState.Moving, shaft.Car.State);
    Assert.IsTrue(shaft.Car.LegUsesEase);
    Assert.AreEqual(CutawayPresentation.EaseInOutQuad(0.5f), shaft.Car.ContinuousFloor, 0.02f);

    system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.5f);
    Assert.AreEqual(1, shaft.Car.Floor);
    system.Tick(ElevatorCar.MinutesPerPassingFloor * 0.5f);
    Assert.AreEqual(1, shaft.Car.Floor);
    Assert.IsFalse(shaft.Car.LegUsesEase);
    Assert.AreEqual(1.5f, shaft.Car.ContinuousFloor, 0.02f);
}
```

- [ ] **Step 2: Run tests to verify they fail**

Heads-up first. Filter `ElevatorTests`.
Expected: FAIL, `LegUsesEase` stays false on stop approach and the departing leg.

- [ ] **Step 3: Write minimal implementation**

Add this helper on `ElevatorSystem`:

```csharp
void BeginLeg(ElevatorShaftRuntime shaft, bool leftIdle)
{
    shaft.Car.LegTravelMinutes = TravelMinutesForNextFloor(shaft);
    var nextFloor = shaft.Car.Floor +
                    (shaft.Car.Direction == ElevatorDirection.Up ? 1 : -1);
    shaft.Car.LegUsesEase = leftIdle || WillStopAt(shaft, nextFloor);
}
```

When Idle starts Moving, after `Direction` is set:

```csharp
shaft.Car.State = ElevatorCarState.Moving;
shaft.Car.StateMinutes = 0f;
BeginLeg(shaft, leftIdle: true);
shaft.Car.ContinuousFloor = shaft.Car.Floor;
```

When a moving leg is missing travel minutes:

```csharp
if (travelMinutes <= 0f)
{
    BeginLeg(shaft, leftIdle: false);
    travelMinutes = shaft.Car.LegTravelMinutes;
}
```

When a passing floor continues without a stop:

```csharp
BeginLeg(shaft, leftIdle: false);
PublishMotion(shaft, shaft.Car.LegTravelMinutes);
```

When `ShouldStop` opens doors, set `shaft.Car.LegUsesEase = false`.

- [ ] **Step 4: Run tests to verify they pass**

Heads-up first. Filter `ElevatorTests|CutawayPresentationTests|CoreLogicUpgradeTests`.
Expected: PASS. Existing `Elevator_passes_intermediate_floors_faster_than_stop_approach` and `Elevator_uses_approach_rate_when_next_floor_is_a_stop` still PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Transit/ElevatorSystem.cs Assets/Tests/EditMode/ElevatorTests.cs Assets/Tests/EditMode/CoreLogicUpgradeTests.cs
git commit -m "feat: ease elevator cars only when leaving rest or approaching a stop"
```

---

## Self-review

- Spec motion, code, and tests each map to Tasks 1–3.
- No TBD placeholders.
- Flag name is `LegUsesEase` in every task.
- `CarVisualFloor` gains `usesEase` in Task 1; Task 3 sim tests read `ContinuousFloor` and `LegUsesEase`.
