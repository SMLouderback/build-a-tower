# Build Menu Star Reveal Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Reveal build-menu rooms by star rating, hide rooms two or more stars ahead, and put Leisure rooms into Amenities, Venues, and Atrium folders.

**Architecture:** A small `BuildMenuReveal` helper classifies each room as Available, Teaser, or Hidden from `CurrentStars` and `requiredStars`. `BuildCatalog` groups Leisure into three subgroups and places Conference/Event Hall in Venues. `TowerHudController` filters the live catalog through that helper before drawing family icons and room grids.

**Tech Stack:** Unity 6000.4.7f1, C#, Edit Mode NUnit, Unity CLI `unity command run_tests --mode editor --filter <ClassName>`

## Global Constraints

- Spec: `docs/superpowers/specs/2026-12-23-build-menu-star-reveal-design.md`
- At N★: `requiredStars <= N` available; `requiredStars == N+1` teaser gray/unplaceable; `requiredStars >= N+2` hidden
- Family icon hidden when it has no available or teaser rooms
- Tools Select / Lobby / Scaffold / Bulldoze stay visible
- Leisure folders in order: Amenities → Venues → Atrium
- Conference `service_conference` and Event Hall `service_event_hall` become Leisure / Venues; ids, costs, stars, capacity unchanged
- Atrium stays Leisure; parts stay `leisure_atrium_base` / `_mid` / `_cap`
- No strip reorder, no Transit changes, no Tiers dock changes, no new menu art required
- Do not revert unrelated dirty dollhouse, HUD cash, or TilemapTowerView work
- Combined `|` Unity filters match 0 tests; run one class filter at a time
- Do not start a second Unity editor
- Commit only the files named in the task

---

### Task 1: Star reveal helper

**Files:**
- Create: `Assets/Scripts/UI/BuildMenuReveal.cs`
- Test: `Assets/Tests/EditMode/BuildMenuRevealTests.cs`

**Interfaces:**
- Produces: `BuildMenuReveal.State`, `BuildMenuReveal.Classify(int currentStars, int requiredStars)`, `BuildMenuReveal.IsVisible(int currentStars, int requiredStars)`, `BuildMenuReveal.IsTeaser(int currentStars, int requiredStars)`

- [ ] **Step 1: Write the failing test**

Create `Assets/Tests/EditMode/BuildMenuRevealTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class BuildMenuRevealTests
    {
        [Test]
        public void Classify_shows_current_and_lower_stars()
        {
            Assert.AreEqual(BuildMenuReveal.State.Available, BuildMenuReveal.Classify(1, 0));
            Assert.AreEqual(BuildMenuReveal.State.Available, BuildMenuReveal.Classify(1, 1));
        }

        [Test]
        public void Classify_teases_only_the_next_star()
        {
            Assert.AreEqual(BuildMenuReveal.State.Teaser, BuildMenuReveal.Classify(1, 2));
            Assert.AreEqual(BuildMenuReveal.State.Hidden, BuildMenuReveal.Classify(1, 3));
            Assert.AreEqual(BuildMenuReveal.State.Hidden, BuildMenuReveal.Classify(0, 2));
        }

        [Test]
        public void IsVisible_includes_available_and_teaser()
        {
            Assert.IsTrue(BuildMenuReveal.IsVisible(1, 1));
            Assert.IsTrue(BuildMenuReveal.IsVisible(1, 2));
            Assert.IsFalse(BuildMenuReveal.IsVisible(1, 3));
        }

        [Test]
        public void IsTeaser_is_true_only_for_next_star()
        {
            Assert.IsFalse(BuildMenuReveal.IsTeaser(1, 1));
            Assert.IsTrue(BuildMenuReveal.IsTeaser(1, 2));
            Assert.IsFalse(BuildMenuReveal.IsTeaser(1, 3));
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter BuildMenuRevealTests --project-path . --timeout 180`

Expected: FAIL, `BuildMenuReveal` not found

- [ ] **Step 3: Write minimal implementation**

Create `Assets/Scripts/UI/BuildMenuReveal.cs`:

```csharp
namespace BuildATower
{
    public static class BuildMenuReveal
    {
        public enum State
        {
            Available = 0,
            Teaser = 1,
            Hidden = 2
        }

        public static State Classify(int currentStars, int requiredStars)
        {
            if (requiredStars <= currentStars) return State.Available;
            if (requiredStars == currentStars + 1) return State.Teaser;
            return State.Hidden;
        }

        public static bool IsVisible(int currentStars, int requiredStars) =>
            Classify(currentStars, requiredStars) != State.Hidden;

        public static bool IsTeaser(int currentStars, int requiredStars) =>
            Classify(currentStars, requiredStars) == State.Teaser;
    }
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `unity command recompile --project-path . --timeout 90` then poll `recompile_status` until completed.  
Run: `unity command run_tests --mode editor --filter BuildMenuRevealTests --project-path . --timeout 180`

Expected: 4/4 Passed

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/UI/BuildMenuReveal.cs Assets/Tests/EditMode/BuildMenuRevealTests.cs
git commit -m "feat: classify build-menu rooms by star reveal window"
```

---

### Task 2: Leisure folders and Venues catalog

**Files:**
- Modify: `Assets/Scripts/Data/BuildFamily.cs`
- Modify: `Assets/Scripts/Data/RoomTypeSO.cs`
- Modify: `Assets/Scripts/UI/BuildCatalog.cs`
- Modify: `Assets/Resources/Rooms/Conference.asset`
- Modify: `Assets/Resources/Rooms/EventHall.asset`
- Modify: `Assets/Tests/EditMode/LeisureHudCatalogTests.cs`
- Modify: `Assets/Tests/EditMode/BuildCatalogUtilitySubgroupTests.cs`
- Modify: `Assets/Tests/EditMode/RoomTypeAssetTests.cs`
- Modify: `Assets/Tests/EditMode/CathedralCatalogTests.cs`
- Test: `Assets/Tests/EditMode/LeisureFolderCatalogTests.cs`

**Interfaces:**
- Consumes: existing `BuildCatalog.Group`
- Produces: `BuildSubgroup.Amenities`, `BuildSubgroup.Venues`, `BuildSubgroup.Atrium`; Leisure `BuildCatalogFamily.Subgroups`; Conference/Event Hall `ResolvedBuildFamily() == Leisure`

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/LeisureFolderCatalogTests.cs`:

```csharp
using System.Linq;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class LeisureFolderCatalogTests
    {
        [Test]
        public void Leisure_menu_uses_amenities_venues_atrium_folders()
        {
            var catalog = TowerHudController.BuildMenuCatalogForTests(
                System.Array.Empty<RoomTypeSO>());
            var leisure = catalog.First(entry => entry.Family == BuildFamily.Leisure);

            Assert.AreEqual(0, leisure.Rooms.Count);
            Assert.AreEqual(3, leisure.Subgroups.Count);
            Assert.AreEqual(BuildSubgroup.Amenities, leisure.Subgroups[0].Subgroup);
            Assert.AreEqual(BuildSubgroup.Venues, leisure.Subgroups[1].Subgroup);
            Assert.AreEqual(BuildSubgroup.Atrium, leisure.Subgroups[2].Subgroup);
            Assert.AreEqual("Amenities", leisure.Subgroups[0].Label);
            Assert.AreEqual("Venues", leisure.Subgroups[1].Label);
            Assert.AreEqual("Atrium", leisure.Subgroups[2].Label);
            Assert.AreEqual(13, leisure.Subgroups[0].Rooms.Count);
            CollectionAssert.AreEquivalent(
                new[] { "service_conference", "service_event_hall" },
                leisure.Subgroups[1].Rooms.Select(r => r.id).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "leisure_atrium_base", "leisure_atrium_mid", "leisure_atrium_cap" },
                leisure.Subgroups[2].Rooms.Select(r => r.id).ToArray());
        }

        [Test]
        public void Conference_and_event_hall_resolve_to_leisure_venues()
        {
            var conference = Resources.Load<RoomTypeSO>("Rooms/Conference");
            var hall = Resources.Load<RoomTypeSO>("Rooms/EventHall");
            Assert.AreEqual(BuildFamily.Leisure, conference.ResolvedBuildFamily());
            Assert.AreEqual(BuildFamily.Leisure, hall.ResolvedBuildFamily());
            Assert.AreEqual(BuildSubgroup.Venues, conference.ResolvedBuildSubgroup());
            Assert.AreEqual(BuildSubgroup.Venues, hall.ResolvedBuildSubgroup());
        }
    }
}
```

Update `LeisureHudCatalogTests.BuildMenuCatalogForTests_loads_sixteen_leisure_rooms` to assert subgroup rooms instead of `leisure.Rooms.Count == 16`.

Update `CathedralCatalogTests.Build_menu_catalog_includes_cathedral_under_leisure` to search Amenities subgroup rooms.

Update `BuildCatalogUtilitySubgroupTests`:
- `ResolvedBuildSubgroup_maps_utility_ids_via_fallback` for conference/event hall: fallback without family currently uses Utility path. After the move, `Make("service_conference", ..., family: BuildFamily.None)` still infers Utility from `RoomCategory.Service`. Spec wants assets to set Leisure. Fallback for id `service_conference` should return Venues even if family resolves Utility, OR tests that load assets check Leisure. Change fallback: if id is conference or event hall, return Venues. Family fallback: if id is conference or event hall, return Leisure.
- Business Support expected ids become mail + loading dock only.

Update `RoomTypeAssetTests`:
- Conference/Event Hall family Utility → Leisure
- Subgroup BusinessSupport → Venues

- [ ] **Step 2: Run tests to verify they fail**

Run each class separately:
`LeisureFolderCatalogTests`, `LeisureHudCatalogTests`, `BuildCatalogUtilitySubgroupTests`, `RoomTypeAssetTests`, `CathedralCatalogTests`

Expected: FAIL on missing subgroups / old family

- [ ] **Step 3: Implement catalog wiring**

`BuildFamily.cs` add enum values after `BusinessSupport`:

```csharp
        Amenities,
        Venues,
        Atrium
```

`RoomTypeSO.ResolvedBuildFamily()` before category switch:

```csharp
            if (id == "service_conference" || id == "service_event_hall")
                return BuildFamily.Leisure;
```

Keep asset `buildFamily` as the source of truth after editing assets to Leisure (`buildFamily: 7`).

`ResolvedBuildSubgroup()`:
- If `buildSubgroup != None`, return it
- If Leisure family or leisure_/conference/event hall ids: atrium ids → Atrium; conference/event hall → Venues; else Amenities
- Remove conference/event hall from Utility Business Support fallback

`BuildCatalog.Group`: if family Leisure, add Amenities, Venues, Atrium subgroups; skip family if no subgroups remain.

`SubgroupLabel`: Amenities, Venues, Atrium.

Edit `Conference.asset` and `EventHall.asset`: `buildFamily: 7`, `buildSubgroup` to the new Venues enum int. After adding three values, Venues is 10 if Amenities=8, Venues=9, Atrium=10. Confirm serialized ints after the enum edit.

- [ ] **Step 4: Run tests to verify they pass**

Recompile, then run the five test classes listed in Step 2. Expected: all pass.

- [ ] **Step 5: Commit**

Commit only Task 2 files.

```bash
git commit -m "feat: folder Leisure into Amenities, Venues, and Atrium"
```

---

### Task 3: Apply reveal filter to the build dock

**Files:**
- Modify: `Assets/Scripts/UI/TowerHudController.cs`
- Modify: `Assets/Scripts/UI/BuildCatalog.cs` if a filtered copy helper is cleaner
- Test: `Assets/Tests/EditMode/BuildMenuRevealCatalogTests.cs`

**Interfaces:**
- Consumes: `BuildMenuReveal.IsVisible`, `BuildCatalog.Group`
- Produces: filtered catalog used by `DrawFamilyIcons` / `DrawFamilyPopout`; `FamilyUsesSubgroups` includes Leisure

- [ ] **Step 1: Write the failing test**

Create `Assets/Tests/EditMode/BuildMenuRevealCatalogTests.cs` that builds a tiny catalog, filters with a new `BuildMenuReveal.Filter(catalog, currentStars)`, and asserts:

```csharp
[Test]
public void Filter_hides_leisure_at_zero_stars_and_teases_two_star_rooms_at_one()
{
    var gym = ScriptableObject.CreateInstance<RoomTypeSO>();
    gym.id = "leisure_gym";
    gym.buildFamily = BuildFamily.Leisure;
    gym.requiredStars = 2;
    var office = ScriptableObject.CreateInstance<RoomTypeSO>();
    office.id = "office_micro";
    office.buildFamily = BuildFamily.Office;
    office.requiredStars = 0;
    var elevator = ScriptableObject.CreateInstance<RoomTypeSO>();
    elevator.id = "elevator_normal";
    elevator.isElevatorShaft = true;
    elevator.requiredStars = 1;

    var grouped = BuildCatalog.Group(new[] { gym, office, elevator });
    var atZero = BuildMenuReveal.Filter(grouped, 0);
    Assert.IsFalse(atZero.Any(f => f.Family == BuildFamily.Leisure));
    Assert.IsTrue(atZero.Any(f => f.Family == BuildFamily.Transit));

    var atOne = BuildMenuReveal.Filter(grouped, 1);
    var leisure = atOne.First(f => f.Family == BuildFamily.Leisure);
    Assert.AreEqual("leisure_gym", leisure.Subgroups.SelectMany(s => s.Rooms).Single().id);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter BuildMenuRevealCatalogTests --project-path . --timeout 180`

Expected: FAIL, `Filter` missing

- [ ] **Step 3: Implement filter and HUD wiring**

Add `BuildMenuReveal.Filter(List<BuildCatalogFamily> source, int currentStars)` that copies families/subgroups/rooms whose `requiredStars` is visible, drops empty subgroups and empty families.

In `TowerHudController`:
- After `_catalog = BuildCatalog.Group(...)`, replace `_catalog` with `BuildMenuReveal.Filter(_catalog, stars?.CurrentStars ?? 0)` for drawing. Keep the unfiltered catalog if tests call `BuildMenuCatalogForTests` — that test helper should stay unfiltered so Task 2 membership tests still see every room. Add `BuildMenuCatalogForStarsForTests(int stars)` if HUD tests need the filter.
- `FamilyUsesSubgroups` returns true for Leisure as well as Shops and Utility.
- `MenuIconIdForSubgroup` maps Amenities/Venues/Atrium to `subgroup_amenities` / `subgroup_venues` / `subgroup_atrium`.
- Teaser rooms keep current gray + `GUI.enabled = false` path via `stars.CanBuild`.
- If `_expandedFamily` is missing from the filtered catalog, clear it.
- If `_expandedShopSubgroup` is missing from the open family, select the first remaining subgroup.

- [ ] **Step 4: Run tests**

Recompile. Run `BuildMenuRevealCatalogTests`, `BuildMenuRevealTests`, `LeisureFolderCatalogTests`. Expected: pass.

- [ ] **Step 5: Commit**

```bash
git commit -m "feat: filter the build dock to current and next star rooms"
```

---

### Task 4: Play Mode reveal check

**Files:**
- Create then delete: `AgentScripts/BuildMenuRevealPlayCheck.cs`
- Screenshot: `Assets/Screenshots/build-menu-star-reveal.png`

**Interfaces:**
- Consumes: live `StarSystem`, filtered dock

- [ ] **Step 1: Play Mode at 0 stars**

Unity heads-up already granted this session. Open TowerSandbox if needed. Enter Play Mode. Confirm Leisure family icon is absent. Confirm a 1★ room such as Mail or Elevator is gray if its family is open. Confirm Gym is absent.

- [ ] **Step 2: Force 1 star and 2 stars**

Use a short editor script to `ForceStars(1)` then `ForceStars(2)`. Capture Game View `source=screen`.

At 1★: Leisure visible; Atrium folder absent.  
At 2★: Atrium folder present; Conference visible in Venues as teaser if Venues is open.

- [ ] **Step 3: Stop Play Mode and remove the helper script**

- [ ] **Step 4: Commit screenshots only if the repo already tracks Screenshots; otherwise leave them untracked**

Do not commit unrelated dirty files.

---

## Self-review

- Spec reveal window → Task 1 + Task 3
- Family hide → Task 3 Filter
- Tools always visible → Task 3 HUD (tools not filtered)
- Leisure Amenities/Venues/Atrium → Task 2
- Conference/Event Hall move → Task 2
- Stackable folder rule documented; only Atrium shipped → Task 2
- Play Mode windows → Task 4
