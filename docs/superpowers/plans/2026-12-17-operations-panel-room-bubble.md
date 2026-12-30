# Operations panel and room selection bubble Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move housekeeping depth and security stance to one top-bar Operations panel, and show the selected room in a bubble that does not steal the zoom gesture.

**Architecture:** `SecurityStanceRules` owns the multipliers. `CrimeSystem.Tick` applies the crime multiplier only to guard baseline and patrols, and only when at least one guard is on duty. `AgentSystem` scales the existing calm stress fall by the stress multiplier. `HealthSystem` stores the stance beside `CleanMode` and saves it on `HealthSnapshotV1`. The HUD reads those values. `OperationsHud` and `RoomBubbleLayout` are pure helpers so Edit Mode tests can lock copy, button size, and which lines drop.

**Tech Stack:** Unity 6000.4.7f1, C#, NUnit Edit Mode, IMGUI in `TowerHudController`.

## Global Constraints

- Friendly crime multiplier is 0.70. Standard is 1.00. Aggressive is 1.40.
- Friendly stress-fall multiplier is 1.35. Standard is 1.00. Aggressive is 0.65.
- Stance multiplier is 1 for both guard decay and patrol decay when `totalStaffedSecurityWorkers` is 0.
- Fire-station decay, natural decay, shop raise, hotel raise, and criminal raise are not multiplied by stance.
- `ResearchEffects.CrimeSuppressionMultiplier` still multiplies the combined decay after the stance split.
- Missing or empty `securityStance` in a save loads as Standard. An unknown name throws `ArgumentException`.
- Operations is always available. Closed label `▶ Operations`. Open label `▼ Operations`.
- Housekeeping row is Quick, Normal, Deep. Security row is Friendly, Standard, Aggressive.
- Stance sentences: Friendly "Guards suppress less crime. Stress fades faster." Standard "Guards work as they do today." Aggressive "Guards suppress more crime. Stress lingers."
- The wheel is not consumed by Operations, the bubble, or the Info panel.
- The bubble does not scroll. Status lines drop from the bottom first. Staff, price, power, and elevator controls stay.
- Bubble and Operations buttons are at least 36 pixels tall.
- Panel fill is RGB 0.18, 0.16, 0.13. Magenta `#FF00FF` is not a surface color.
- A click inside the bubble does not clear the room selection.

---

### Task 1: Security stance rules

**Files:**
- Create: `Assets/Scripts/Economy/SecurityStance.cs`
- Test: `Assets/Tests/EditMode/SecurityStanceRulesTests.cs`

**Interfaces:**
- Consumes: nothing
- Produces: `enum SecurityStance { Friendly, Standard, Aggressive }`; `SecurityStanceRules.CrimeMultiplier(SecurityStance)`; `SecurityStanceRules.StressFallMultiplier(SecurityStance)`; `SecurityStanceRules.Sentence(SecurityStance)`

- [ ] **Step 1: Write the failing test**

```csharp
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class SecurityStanceRulesTests
    {
        [Test]
        public void Crime_multipliers_are_0_70_1_and_1_40()
        {
            Assert.AreEqual(0.70f, SecurityStanceRules.CrimeMultiplier(SecurityStance.Friendly), 0.0001f);
            Assert.AreEqual(1.00f, SecurityStanceRules.CrimeMultiplier(SecurityStance.Standard), 0.0001f);
            Assert.AreEqual(1.40f, SecurityStanceRules.CrimeMultiplier(SecurityStance.Aggressive), 0.0001f);
        }

        [Test]
        public void Stress_fall_multipliers_are_1_35_1_and_0_65()
        {
            Assert.AreEqual(1.35f, SecurityStanceRules.StressFallMultiplier(SecurityStance.Friendly), 0.0001f);
            Assert.AreEqual(1.00f, SecurityStanceRules.StressFallMultiplier(SecurityStance.Standard), 0.0001f);
            Assert.AreEqual(0.65f, SecurityStanceRules.StressFallMultiplier(SecurityStance.Aggressive), 0.0001f);
        }

        [Test]
        public void Sentences_match_the_operations_copy()
        {
            Assert.AreEqual(
                "Guards suppress less crime. Stress fades faster.",
                SecurityStanceRules.Sentence(SecurityStance.Friendly));
            Assert.AreEqual(
                "Guards work as they do today.",
                SecurityStanceRules.Sentence(SecurityStance.Standard));
            Assert.AreEqual(
                "Guards suppress more crime. Stress lingers.",
                SecurityStanceRules.Sentence(SecurityStance.Aggressive));
        }
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run from `Build-A-Tower`:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.4.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testFilter SecurityStanceRulesTests -testResults .superpowers/sdd/ops-bubble-task1.xml -logFile .superpowers/sdd/ops-bubble-task1.log
```

Expected: FAIL because `SecurityStanceRules` does not exist.

- [ ] **Step 3: Write the rules**

```csharp
namespace BuildATower
{
    public enum SecurityStance
    {
        Friendly,
        Standard,
        Aggressive,
    }

    public static class SecurityStanceRules
    {
        public static float CrimeMultiplier(SecurityStance stance) => stance switch
        {
            SecurityStance.Friendly => 0.70f,
            SecurityStance.Aggressive => 1.40f,
            _ => 1.00f,
        };

        public static float StressFallMultiplier(SecurityStance stance) => stance switch
        {
            SecurityStance.Friendly => 1.35f,
            SecurityStance.Aggressive => 0.65f,
            _ => 1.00f,
        };

        public static string Sentence(SecurityStance stance) => stance switch
        {
            SecurityStance.Friendly => "Guards suppress less crime. Stress fades faster.",
            SecurityStance.Aggressive => "Guards suppress more crime. Stress lingers.",
            _ => "Guards work as they do today.",
        };
    }
}
```

- [ ] **Step 4: Re-run `SecurityStanceRulesTests`**

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Economy/SecurityStance.cs Assets/Tests/EditMode/SecurityStanceRulesTests.cs
git commit -m "feat: add security stance crime and stress multipliers"
```

---

### Task 2: Apply the stance to guard and patrol decay

**Files:**
- Modify: `Assets/Scripts/Economy/CrimeSystem.cs` (`Tick` signature and the baseline/patrol math)
- Modify: `Assets/Scripts/Simulation/TowerSimulation.cs` (pass the stance into `Tick`; pass 1 until Task 4 stores it, using `SecurityStance.Standard` for now)
- Test: `Assets/Tests/EditMode/CrimeSystemTests.cs`

**Interfaces:**
- Consumes: `SecurityStanceRules.CrimeMultiplier`
- Produces: `CrimeSystem.Tick(..., float securityStanceMultiplier = 1f)` as the last parameter. When `totalStaffedSecurityWorkers` is 0, the method forces that multiplier to 1.

- [ ] **Step 1: Write the failing test** in `CrimeSystemTests`

```csharp
[Test]
public void Stance_scales_guard_baseline_and_not_fire_decay()
{
    var empty = new Dictionary<int, float>();
    float Remaining(float stance, int guards, int fireStations)
    {
        var crime = new CrimeSystem();
        crime.SetCrime(2, 40f);
        crime.Tick(1f, empty, empty, guards, System.Array.Empty<int>(), System.Array.Empty<int>(),
            crimeSuppressionMultiplier: 1f, towerFloorCount: 1, fireStationCount: fireStations,
            securityStanceMultiplier: stance);
        return crime.GetCrime(2);
    }

    var standard = Remaining(1f, 1, 0);
    var friendly = Remaining(0.70f, 1, 0);
    var aggressive = Remaining(1.40f, 1, 0);
    Assert.Greater(friendly, standard);
    Assert.Less(aggressive, standard);
    Assert.AreEqual(0.075f, friendly - standard, 0.0001f);
    Assert.AreEqual(0.10f, standard - aggressive, 0.0001f);

    var fireStandard = Remaining(1f, 0, 3);
    var fireAggressive = Remaining(1.40f, 0, 3);
    Assert.AreEqual(fireStandard, fireAggressive, 0.0001f);
}

[Test]
public void Research_still_multiplies_after_the_stance_split()
{
    var empty = new Dictionary<int, float>();
    var plain = new CrimeSystem();
    var boosted = new CrimeSystem();
    plain.SetCrime(1, 40f);
    boosted.SetCrime(1, 40f);
    plain.Tick(1f, empty, empty, 1, System.Array.Empty<int>(), System.Array.Empty<int>(),
        securityStanceMultiplier: 1.40f);
    boosted.Tick(1f, empty, empty, 1, System.Array.Empty<int>(), System.Array.Empty<int>(),
        crimeSuppressionMultiplier: 1.50f, securityStanceMultiplier: 1.40f);
    Assert.Less(boosted.GetCrime(1), plain.GetCrime(1));
}
```

Guard baseline is `0.25` per minute. Over 1 minute the Friendly-versus-Standard gap on one floor is `0.25 * 0.30 = 0.075`. Aggressive-versus-Standard is `0.25 * 0.40 = 0.10`. Natural decay is the same on both sides, so it cancels out of the difference.

- [ ] **Step 2: Run `CrimeSystemTests` and confirm the new tests fail to compile**

- [ ] **Step 3: Change `Tick`**

Add `float securityStanceMultiplier = 1f` as the last parameter. Inside `Tick`:

```csharp
var stance = totalStaffedSecurityWorkers > 0 && securityStanceMultiplier > 0f
    ? securityStanceMultiplier
    : 1f;
var suppression = crimeSuppressionMultiplier <= 0f ? 1f : crimeSuppressionMultiplier;
var securityBaseline = totalStaffedSecurityWorkers * BaselineDecayPerStaffPerMinute * stance;
var baselinePerMinute = securityBaseline + FireDecayPerMinute(fireStationCount);
var baselineDecay = baselinePerMinute * deltaGameMinutes * suppression;
```

Multiply each `AddPatrolDecay` amount by `stance` as well as `suppression`.

In `TowerSimulation`, pass `SecurityStanceRules.CrimeMultiplier(SecurityStance.Standard)` until Task 4. That keeps today’s rates.

- [ ] **Step 4: Re-run `CrimeSystemTests`**

Expected: PASS, including the existing tests.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Economy/CrimeSystem.cs Assets/Scripts/Simulation/TowerSimulation.cs Assets/Tests/EditMode/CrimeSystemTests.cs
git commit -m "feat: scale guard and patrol crime decay by security stance"
```

---

### Task 3: Scale calm stress fall

**Files:**
- Modify: `Assets/Scripts/Agents/AgentSystem.cs` (`UpdateStress` decay branch, new static helper, `Tick` stores the multiplier)
- Modify: `Assets/Scripts/Simulation/TowerSimulation.cs` (pass 1 until Task 4)
- Test: `Assets/Tests/EditMode/SecurityStanceRulesTests.cs`

**Interfaces:**
- Consumes: `SecurityStanceRules.StressFallMultiplier`
- Produces: `AgentSystem.ApplyCalmDecay(float stress, float deltaGameMinutes, float fallMultiplier)` and `AgentSystem.Tick(..., float stressFallMultiplier = 1f)`

- [ ] **Step 1: Write the failing test**

```csharp
[Test]
public void Calm_decay_uses_the_stress_fall_multiplier()
{
    const float start = 40f;
    const float minute = 1f;
    var friendly = AgentSystem.ApplyCalmDecay(start, minute, 1.35f);
    var standard = AgentSystem.ApplyCalmDecay(start, minute, 1.00f);
    var aggressive = AgentSystem.ApplyCalmDecay(start, minute, 0.65f);
    Assert.AreEqual(start - AgentSystem.StressDecayPerSecond * 1.35f, friendly, 0.0001f);
    Assert.AreEqual(start - AgentSystem.StressDecayPerSecond, standard, 0.0001f);
    Assert.AreEqual(start - AgentSystem.StressDecayPerSecond * 0.65f, aggressive, 0.0001f);
    Assert.Greater(aggressive, standard);
    Assert.Less(friendly, standard);
}
```

- [ ] **Step 2: Run `SecurityStanceRulesTests` and confirm the new test fails**

- [ ] **Step 3: Implement the helper and use it**

```csharp
public static float ApplyCalmDecay(float stress, float deltaGameMinutes, float fallMultiplier)
{
    var scale = fallMultiplier > 0f ? fallMultiplier : 1f;
    return Mathf.Max(0f, stress - StressDecayPerSecond * scale * deltaGameMinutes);
}
```

`Tick` gains `float stressFallMultiplier = 1f` as its last parameter and stores it on a field for the tick. The calm branch of `UpdateStress` becomes:

```csharp
agent.Stress = ApplyCalmDecay(agent.Stress, deltaGameMinutes, _stressFallMultiplier);
```

Stuck gain and elevator-wait gain stay as they are. `TowerSimulation` passes `1f` until Task 4.

- [ ] **Step 4: Re-run `SecurityStanceRulesTests`**

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Agents/AgentSystem.cs Assets/Scripts/Simulation/TowerSimulation.cs Assets/Tests/EditMode/SecurityStanceRulesTests.cs
git commit -m "feat: scale calm stress fall by security stance"
```

---

### Task 4: Save the stance and drive the live multipliers

**Files:**
- Modify: `Assets/Scripts/Persistence/SaveContracts.cs` (`HealthSnapshotV1.securityStance`)
- Modify: `Assets/Scripts/Economy/HealthSystem.cs` (property, capture, restore, validate)
- Modify: `Assets/Scripts/Simulation/TowerSimulation.cs` (pass live multipliers)
- Test: `Assets/Tests/EditMode/SecurityStanceRulesTests.cs` or a new `HealthSnapshotStanceTests.cs` if `HealthSystem` tests already have a home. Prefer adding to the existing health snapshot test file if one covers `cleanMode`. Otherwise create `Assets/Tests/EditMode/HealthSnapshotStanceTests.cs`.

**Interfaces:**
- Consumes: `SecurityStance`, both rule methods
- Produces: `HealthSystem.SecurityStance { get; set; }` defaulting to `Standard`. `TowerSimulation` passes `SecurityStanceRules.CrimeMultiplier` only when `CountStaffedSecurity > 0`, else `1f`. Same for stress fall.

- [ ] **Step 1: Write the failing round-trip test**

Build a `HealthSystem`, set `SecurityStance = SecurityStance.Aggressive`, capture, restore into a fresh system, and assert Aggressive. Restore a snapshot whose `securityStance` is null and assert Standard. Restore `"Nope"` and assert `ArgumentException`.

Do not treat a null stance as an absent health block when `cleanMode` is already `"Normal"`.

- [ ] **Step 2: Run the test and confirm it fails**

- [ ] **Step 3: Implement capture and restore**

Add `public string securityStance;` on `HealthSnapshotV1`.

```csharp
public SecurityStance SecurityStance { get; set; } = SecurityStance.Standard;
```

Capture writes `SecurityStance.ToString()`. Restore uses:

```csharp
public static bool TryParseStance(string value, out SecurityStance stance)
{
    if (string.IsNullOrEmpty(value))
    {
        stance = SecurityStance.Standard;
        return true;
    }

    return Enum.TryParse(value, false, out stance)
        && stance is SecurityStance.Friendly or SecurityStance.Standard or SecurityStance.Aggressive;
}
```

Call it from `TryValidateSnapshot` after the clean-mode check. Unknown stance sets `error` to `"Health security stance is unknown."` Leave `IsAbsent` based on clean mode, illness arrays, and quarantine. Do not require `securityStance` for a block to count as present.

`TowerSimulation` after `CountStaffedSecurity`:

```csharp
var guards = CountStaffedSecurity(build.Grid);
var stance = _health != null ? _health.SecurityStance : SecurityStance.Standard;
var crimeStance = guards > 0 ? SecurityStanceRules.CrimeMultiplier(stance) : 1f;
var stressFall = guards > 0 ? SecurityStanceRules.StressFallMultiplier(stance) : 1f;
```

Pass `crimeStance` into `CrimeSystem.Tick` and `stressFall` into `AgentSystem.Tick`. Remove the Standard placeholders from Tasks 2 and 3.

- [ ] **Step 4: Re-run the snapshot test, `CrimeSystemTests`, and `SecurityStanceRulesTests`**

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/Persistence/SaveContracts.cs Assets/Scripts/Economy/HealthSystem.cs Assets/Scripts/Simulation/TowerSimulation.cs Assets/Tests/EditMode/HealthSnapshotStanceTests.cs
git commit -m "feat: persist security stance and apply it while guards are on duty"
```

If the test landed in an existing file, add that path instead.

---

### Task 5: Operations panel

**Files:**
- Create: `Assets/Scripts/UI/OperationsHud.cs`
- Modify: `Assets/Scripts/UI/TowerHudController.cs` (top-bar button, dropdown, close with the other panels, delete the housekeeping clean-mode block from `DrawSelectedRoomInfo`)
- Test: `Assets/Tests/EditMode/OperationsHudTests.cs`

**Interfaces:**
- Consumes: `SecurityStanceRules.Sentence`, `HealthSystem.CleanMode`, `HealthSystem.SecurityStance`
- Produces: `OperationsHud.MinButtonHeight = 36f`; `OperationsHud.ClosedLabel`; `OperationsHud.OpenLabel`; `OperationsHud.Sentence(SecurityStance)` delegates to the rules

- [ ] **Step 1: Write the failing test**

```csharp
[Test]
public void Labels_and_button_height_match_the_spec()
{
    Assert.AreEqual("▶ Operations", OperationsHud.ClosedLabel);
    Assert.AreEqual("▼ Operations", OperationsHud.OpenLabel);
    Assert.GreaterOrEqual(OperationsHud.MinButtonHeight, 36f);
    Assert.AreEqual(
        SecurityStanceRules.Sentence(SecurityStance.Friendly),
        OperationsHud.Sentence(SecurityStance.Friendly));
}
```

- [ ] **Step 2: Run `OperationsHudTests` and confirm it fails**

- [ ] **Step 3: Add the helper and the panel**

`OperationsHud` holds the labels, `MinButtonHeight`, and `Sentence`.

In `TowerHudController`, add `_operationsOpen` and `_operationsDropdownRect`. Draw the button to the left of Research, using the same width clamp style (about 118 to 210). Toggle `_operationsOpen`. When it opens, set `_researchOpen`, `_mapsOpen`, `_rewardBookOpen`, and `_goalsOpen` false and `_infoPanel` to `None`. When Research, Maps, Goals, or the reward book opens, set `_operationsOpen` false.

Draw a panel under the button with two rows. Each button is `MinButtonHeight` tall.

* Housekeeping: Quick, Normal, Deep write `simulation.Health.CleanMode`.
* Security: Friendly, Standard, Aggressive write `simulation.Health.SecurityStance`.
* Under the rows, `GUI.Label` the sentence from `OperationsHud.Sentence`.

Do not call `Event.Use()` for `EventType.ScrollWheel` in this panel. A mouse down outside `_operationsDropdownRect` and outside the button sets `_operationsOpen` false. Follow the same outside-click pattern the Research dropdown already uses if one exists; otherwise use the rect test above.

Remove the `service_housekeeping` call to `DrawCleanModeButtons` from `DrawSelectedRoomInfo`. Leave `DrawCleanModeButtons` unused only if nothing else calls it; delete the method if it has no callers.

- [ ] **Step 4: Re-run `OperationsHudTests`**

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/UI/OperationsHud.cs Assets/Scripts/UI/TowerHudController.cs Assets/Tests/EditMode/OperationsHudTests.cs
git commit -m "feat: move housekeeping depth and security stance to the operations panel"
```

---

### Task 6: Selection bubble

**Files:**
- Create: `Assets/Scripts/UI/RoomBubbleLayout.cs`
- Modify: `Assets/Scripts/UI/TowerHudController.cs` (`DrawBuildInfoPanel`, `DrawSelectedRoomInfo` split)
- Test: `Assets/Tests/EditMode/RoomBubbleLayoutTests.cs`

**Interfaces:**
- Consumes: existing `DrawStaffStepper`, `DrawPriceTierButtons`, `DrawPowerSelectionLines`, elevator maintenance button, trophy button
- Produces: `RoomBubbleLayout.StatusLineBudget(float availableHeight, float statusLineHeight, float reservedControlsHeight)` and `RoomBubbleLayout.VisibleStatusLines(IReadOnlyList<string> lines, int budget)` which keeps the front of the list and drops the tail. `RoomBubbleLayout.PanelColor` is `(0.18f, 0.16f, 0.13f, 0.94f)`. `RoomBubbleLayout.MinButtonHeight` is 36f.

- [ ] **Step 1: Write the failing test**

```csharp
[Test]
public void Status_lines_drop_from_the_bottom_and_controls_keep_their_budget()
{
    var lines = new[] { "Name", "Rent", "Warning", "Conference" };
    Assert.AreEqual(2, RoomBubbleLayout.StatusLineBudget(100f, 20f, 60f));
    var shown = RoomBubbleLayout.VisibleStatusLines(lines, 2);
    CollectionAssert.AreEqual(new[] { "Name", "Rent" }, shown);
    Assert.AreEqual(0, RoomBubbleLayout.StatusLineBudget(50f, 20f, 60f));
    Assert.GreaterOrEqual(RoomBubbleLayout.MinButtonHeight, 36f);
}
```

- [ ] **Step 2: Run `RoomBubbleLayoutTests` and confirm it fails**

- [ ] **Step 3: Draw the bubble and stop the Info panel from scrolling**

Implement `RoomBubbleLayout` with the methods and constants above.

In `DrawBuildInfoPanel`:

* When `build.SelectedRoom` is null, draw `DrawCatalogPickInfo` directly inside the panel. Do not call `GUI.BeginScrollView`.
* When a room is selected, skip the Info panel body (the grip can stay hidden too: return before drawing the Info box).

Add `DrawSelectedRoomBubble`. Place it above the selected room’s screen bounds. If the top would be above 8px, place it below the room. Clamp the rect inside the screen with an 8px margin.

Build the status list from the same sources `DrawSelectedRoomInfo` uses now (selection summary, economy lines, floor-fit warning, conference lines), excluding clean mode. Measure the control block (staff, price, power, elevator, trophy, doctor line) at `RoomBubbleLayout.MinButtonHeight`. Ask `StatusLineBudget` for how many status lines fit in the space between the bubble’s max height (screen height minus 16px) and that control block. Draw `VisibleStatusLines` and then the controls. Staff stepper, price, power, and elevator buttons use at least `MinButtonHeight`.

Fill the bubble with `RoomBubbleLayout.PanelColor` and a 1px edge at `(0.42f, 0.38f, 0.32f, 0.95f)`. Draw a short tail toward the room center. Do not call `BeginScrollView`. Do not `Use()` scroll-wheel events.

If the pointer event is a mouse down inside the bubble, `Use()` that event so the tower click underneath does not clear the selection.

- [ ] **Step 4: Re-run `RoomBubbleLayoutTests`, `OperationsHudTests`, `SecurityStanceRulesTests`, and `CrimeSystemTests`**

Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add -- Assets/Scripts/UI/RoomBubbleLayout.cs Assets/Scripts/UI/TowerHudController.cs Assets/Tests/EditMode/RoomBubbleLayoutTests.cs
git commit -m "feat: show the selected room in a bubble that does not steal zoom"
```
