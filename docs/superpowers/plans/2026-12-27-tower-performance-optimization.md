# Tower Performance Optimization Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Reduce CPU cost in crowded towers and render only people and rooms near the camera without changing gameplay.

**Architecture:** Cache amenity calculations within each agent tick and check crime against a criminal-only list. A shared viewport helper controls pooled person, room, and badge visuals. Periodic room refreshes compare snapshots and repaint only changed visible rooms.

**Tech Stack:** Unity 6000.4.7f1, C#, NUnit Edit Mode tests, PowerShell.

**Spec:** `docs/superpowers/specs/2026-12-27-tower-performance-optimization-design.md`

## Global Constraints

- All paths are relative to `Build-A-Tower`.
- Unity 6000.4.7f1.
- Pool frequently spawned objects: people, room instances, UI cells, floating text, and short-lived effects.
- Simulation optimizations preserve gameplay: every person, on-screen or off-screen, updates at the same rate with the same rules.
- Economy math stays in the VPSF path.
- Save data remains unchanged.
- Viewport margin is 2 cells on every side.
- Preserve unrelated uncommitted work; commit only files and hunks belonging to this feature.
- Use the existing Unity editor; do not start a second Unity instance.
- Run tests from `Build-A-Tower`: `unity command run_tests --mode editor --filter <ClassName> --project-path . --timeout 180`. Use one class filter per command. Do not start Play Mode during tests.
- Include Unity-generated `.meta` files when committing new scripts.
- Before each commit, inspect `git diff --cached`. If a file contains unrelated changes, stage only this feature's hunks with `git apply --cached` using a patch file. Commit with explicit paths only when the whole file belongs to this feature.

## Review Focus

1. An amenity breaks or loses power between two people in the same tick: later people must see the new state. Task 1.
2. A criminal is added or removed during a tick while the total agent count stays the same: crime checks must use the current criminals. Task 2.
3. Culling a room that overlaps stairs or an elevator must preserve visible overlapping art and basement dirt. Task 4.
4. Loading a save can reuse room instance IDs for different rooms: old visuals must be released. Task 4.
5. Panning while paused must restore visuals in the same frame, and pooled sprites must not retain another person's appearance. Tasks 3 and 4.

---

## File map

- Create `Assets/Scripts/Core/TrackedList.cs`: list that counts membership changes.
- Modify `Assets/Scripts/Core/TowerGrid.cs`, `Assets/Scripts/Core/RoomInstance.cs`, `Assets/Scripts/Economy/AmenitySystem.cs`, `Assets/Scripts/Agents/AgentSystem.cs`: simulation caches.
- Create `Assets/Scripts/Rendering/ViewportCull.cs`: shared camera bounds.
- Create `Assets/Scripts/Rendering/SpriteRendererPool.cs`: reusable room and badge sprites.
- Modify `Assets/Scripts/Agents/AgentView.cs`: pooled visible people.
- Modify `Assets/Scripts/Rendering/TilemapTowerView.cs`; create `Assets/Scripts/Rendering/TilemapTowerView.Culling.cs`: room visibility and refresh snapshots.
- Modify `Assets/Scripts/Rendering/RoomIssueBadgeLayer.cs`, `Assets/Scripts/Rendering/TrophyRoomDisplay.cs`, `Assets/Scripts/Build/BuildController.cs`, `Assets/Scripts/Simulation/TowerSimulation.cs`.

### Task 1: Cache daily amenity relief

**Files:**
- Create: `Assets/Scripts/Core/TrackedList.cs`
- Modify: `Assets/Scripts/Core/TowerGrid.cs:23`, `Assets/Scripts/Core/RoomInstance.cs`, `Assets/Scripts/Economy/AmenitySystem.cs`, `Assets/Scripts/Agents/AgentSystem.cs:838-870`
- Test: `Assets/Tests/EditMode/AmenityReliefCacheTests.cs`

**Interfaces:**
- Produces: `TowerGrid.Revision` (`int`), `RoomInstance.AmenityRevision` (`static int`).
- Produces: `public sealed class AmenityReliefCache` with `Begin(TowerGrid grid)`, `End()`, and internal lookup.
- Produces: `AmenitySystem.TryApplyDailyRelief(Agent agent, TowerGrid grid, int dayIndex, int minuteOfDay, AmenityReliefCache cache)`.

- [ ] **Step 1: Write the failing tests**

Create `Assets/Tests/EditMode/AmenityReliefCacheTests.cs`:

```csharp
using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AmenityReliefCacheTests
    {
        readonly List<Object> _objects = new();
        TowerGrid _grid;
        RoomInstance _condo;

        RoomTypeSO Type(string id, RoomCategory category, bool leisure = false)
        {
            var t = ScriptableObject.CreateInstance<RoomTypeSO>();
            t.id = id;
            t.category = category;
            t.size = new Vector2Int(2, 1);
            t.allowAboveGround = true;
            t.maxOccupants = 4;
            if (leisure) t.buildFamily = BuildFamily.Leisure;
            _objects.Add(t);
            return t;
        }

        [SetUp]
        public void SetUp()
        {
            _grid = new TowerGrid();
            var lobby = Type("lobby", RoomCategory.Structure);
            lobby.isLobby = true;
            lobby.size = Vector2Int.one;
            Assert.IsTrue(_grid.TryPlaceLobby(lobby, 0, 40, 0, out _));
            Assert.IsTrue(_grid.TryPlace(Type("condo", RoomCategory.Condo), new Vector2Int(0, 1), out _condo));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        RoomInstance Place(string id, int x, bool leisure = true)
        {
            Assert.IsTrue(_grid.TryPlace(Type(id, RoomCategory.Commercial, leisure), new Vector2Int(x, 1), out var room));
            return room;
        }

        Agent Person(int id, AgentRole role = AgentRole.CondoResident) =>
            new(id, role, _condo, _condo.Origin) { Stress = 40f, HasMovedIn = true };

        [Test]
        public void Shared_room_reuses_result_and_applies_once_per_person_per_day()
        {
            Place("leisure_spa", 4);
            var cache = new AmenityReliefCache();
            cache.Begin(_grid);
            var a = Person(1);
            var b = Person(2);
            var office = Person(3, AgentRole.OfficeWorker);

            Assert.IsTrue(AmenitySystem.TryApplyDailyRelief(a, _grid, 1, 720, cache));
            Assert.IsTrue(AmenitySystem.TryApplyDailyRelief(b, _grid, 1, 720, cache));
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(office, _grid, 1, 720, cache));
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(a, _grid, 1, 720, cache));
            Assert.AreEqual(35f, a.Stress, 0.001f);
            Assert.AreEqual(35f, b.Stress, 0.001f);
            Assert.AreEqual(40f, office.Stress, 0.001f);
            Assert.AreEqual(2, cache.CalculationCount);
            cache.End();

            cache.Begin(_grid);
            Assert.IsTrue(AmenitySystem.TryApplyDailyRelief(a, _grid, 2, 720, cache));
            cache.End();
        }

        [Test]
        public void Changes_within_tick_invalidate_zero_and_positive_results()
        {
            var cache = new AmenityReliefCache();
            cache.Begin(_grid);
            var a = Person(1);
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(a, _grid, 1, 720, cache));
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(a, _grid, 1, 720, cache));
            Assert.AreEqual(1, cache.CalculationCount);

            var spa = Place("leisure_spa", 4);
            spa.Condition = 0;
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(a, _grid, 1, 720, cache));
            spa.Condition = 100;
            Assert.IsTrue(AmenitySystem.TryApplyDailyRelief(a, _grid, 1, 720, cache));

            spa.Condition = 0;
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(Person(2), _grid, 1, 720, cache));
            cache.End();
        }

        [Test]
        public void Service_amenities_match_uncached_results_when_power_changes()
        {
            var mail = Place(ParkingStalls.MailId, 4, false);
            mail.Powered = true;
            mail.SetStaffedWorkers(1);
            var cache = new AmenityReliefCache();
            cache.Begin(_grid);

            var cached = Person(1, AgentRole.OfficeWorker);
            var direct = Person(2, AgentRole.OfficeWorker);
            Assert.AreEqual(
                AmenitySystem.TryApplyDailyRelief(direct, _grid, 1, 720),
                AmenitySystem.TryApplyDailyRelief(cached, _grid, 1, 720, cache));
            Assert.AreEqual(direct.Stress, cached.Stress, 0.001f);

            mail.Powered = false;
            Assert.IsFalse(AmenitySystem.TryApplyDailyRelief(Person(3, AgentRole.OfficeWorker), _grid, 1, 720, cache));
            cache.End();
        }

        [Test]
        public void Daycare_opening_hours_are_part_of_cache_key()
        {
            var daycare = Place(DaycareMarketing.DaycareId, 4, false);
            daycare.Powered = true;
            daycare.SetStaffedWorkers(1);
            var cache = new AmenityReliefCache();
            cache.Begin(_grid);
            foreach (var minute in new[] { 0, 720, 1439 })
            {
                var cached = Person(1);
                var direct = Person(2);
                Assert.AreEqual(
                    AmenitySystem.TryApplyDailyRelief(direct, _grid, 1, minute),
                    AmenitySystem.TryApplyDailyRelief(cached, _grid, 1, minute, cache));
                Assert.AreEqual(direct.Stress, cached.Stress, 0.001f);
            }
            cache.End();
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter AmenityReliefCacheTests --project-path . --timeout 180`

Expected: compilation failure because `AmenityReliefCache` does not exist.

- [ ] **Step 3: Add change tracking**

Create `Assets/Scripts/Core/TrackedList.cs`:

```csharp
using System.Collections.Generic;

namespace BuildATower
{
    public sealed class TrackedList<T> : List<T>
    {
        public int Revision { get; private set; }

        public new void Add(T item) { base.Add(item); Revision++; }
        public new void AddRange(IEnumerable<T> items) { base.AddRange(items); Revision++; }
        public new void Insert(int index, T item) { base.Insert(index, item); Revision++; }
        public new bool Remove(T item)
        {
            var removed = base.Remove(item);
            if (removed) Revision++;
            return removed;
        }
        public new void RemoveAt(int index) { base.RemoveAt(index); Revision++; }
        public new int RemoveAll(System.Predicate<T> match)
        {
            var count = base.RemoveAll(match);
            if (count > 0) Revision++;
            return count;
        }
        public new void Clear() { base.Clear(); Revision++; }
        public new T this[int index]
        {
            get => base[index];
            set { base[index] = value; Revision++; }
        }
    }
}
```

In `TowerGrid.cs`, change `_rooms` to `readonly TrackedList<RoomInstance> _rooms = new();` and add `public int Revision => _rooms.Revision;`.

In `RoomInstance.cs`, add `public static int AmenityRevision { get; private set; }` and `static void AmenityChanged() => unchecked { AmenityRevision++; }`.

Replace `Condition`, `Powered`, and `UtilityLevel` auto-properties with:

```csharp
        int _condition = 100;
        public int Condition
        {
            get => _condition;
            set
            {
                var wasBroken = _condition <= 0;
                _condition = value;
                if (wasBroken != (_condition <= 0)) AmenityChanged();
            }
        }

        bool _powered;
        public bool Powered
        {
            get => _powered;
            set
            {
                if (_powered == value) return;
                _powered = value;
                AmenityChanged();
            }
        }

        int _utilityLevel;
        public int UtilityLevel
        {
            get => _utilityLevel;
            set
            {
                if (_utilityLevel == value) return;
                _utilityLevel = value;
                AmenityChanged();
            }
        }
```

Change `SetStaffedWorkers` to:

```csharp
        public void SetStaffedWorkers(int count)
        {
            var next = Mathf.Clamp(count, 0, MaxStaffForType(Type));
            if (next == StaffedWorkers) return;
            StaffedWorkers = next;
            AmenityChanged();
        }
```

Add `AmenityChanged();` at the end of `RestoreSnapshot`.

- [ ] **Step 4: Implement the amenity cache**

In `AmenitySystem.cs`, add after `TryApplyDailyRelief`:

```csharp
        public static bool TryApplyDailyRelief(
            Agent agent, TowerGrid grid, int dayIndex, int minuteOfDay, AmenityReliefCache cache)
        {
            if (cache == null) return TryApplyDailyRelief(agent, grid, dayIndex, minuteOfDay);
            if (agent == null || grid == null) return false;
            if (agent.Role is not (AgentRole.HotelGuest or AgentRole.CondoResident or AgentRole.OfficeWorker))
                return false;
            if (agent.HomeRoom == null) return false;
            if (agent.AmenityReliefDay == dayIndex) return false;

            var relief = cache.Get(grid, agent.HomeRoom, agent.Role, minuteOfDay);
            if (relief <= 0f) return false;
            agent.RelieveStress(relief);
            agent.AmenityReliefDay = dayIndex;
            return true;
        }

        internal static float ReliefFromCandidates(
            System.Collections.Generic.List<RoomInstance> candidates,
            TowerGrid grid, RoomInstance home, AgentRole role, int minuteOfDay)
        {
            var max = 0f;
            for (var i = 0; i < candidates.Count; i++)
            {
                var room = candidates[i];
                if (!IsEligibleReliefAmenity(grid, room, home, role, minuteOfDay)) continue;
                var relief = ScaledRelief(grid, room, home, minuteOfDay);
                if (relief > max) max = relief;
            }
            return max;
        }
```

Add to the same file, outside `AmenitySystem`:

```csharp
    public sealed class AmenityReliefCache
    {
        readonly System.Collections.Generic.List<RoomInstance> _candidates = new();
        readonly System.Collections.Generic.Dictionary<(RoomInstance, AgentRole, int), float> _results = new();
        TowerGrid _grid;
        int _gridRevision;
        int _roomRevision;
        bool _built;

        public int CalculationCount { get; private set; }

        public void Begin(TowerGrid grid)
        {
            End();
            _grid = grid;
            CalculationCount = 0;
        }

        public void End()
        {
            _candidates.Clear();
            _results.Clear();
            _grid = null;
            _built = false;
        }

        internal float Get(TowerGrid grid, RoomInstance home, AgentRole role, int minuteOfDay)
        {
            if (!_built || !ReferenceEquals(_grid, grid) ||
                _gridRevision != grid.Revision || _roomRevision != RoomInstance.AmenityRevision)
            {
                _candidates.Clear();
                _results.Clear();
                var rooms = grid.Rooms;
                for (var i = 0; i < rooms.Count; i++)
                {
                    var room = rooms[i];
                    if (room?.Type != null && AmenitySystem.ReliefForId(room.Type.id) > 0f)
                        _candidates.Add(room);
                }
                _grid = grid;
                _gridRevision = grid.Revision;
                _roomRevision = RoomInstance.AmenityRevision;
                _built = true;
            }

            var key = (home, role, minuteOfDay);
            if (_results.TryGetValue(key, out var cached)) return cached;
            CalculationCount++;
            var relief = _candidates.Count == 0
                ? 0f
                : AmenitySystem.ReliefFromCandidates(_candidates, grid, home, role, minuteOfDay);
            _results[key] = relief;
            return relief;
        }
    }
```

- [ ] **Step 5: Wire into the agent loop**

In `AgentSystem.cs`, add field `readonly AmenityReliefCache _amenityCache = new();`.

Wrap the loop starting at `for (var i = 0; i < _agents.Count; i++)` near line 838 and ending before `UpdateStreetTraffic`:

```csharp
            _amenityCache.Begin(grid);
            try
            {
                for (var i = 0; i < _agents.Count; i++)
                {
                    // existing loop body
                }
            }
            finally
            {
                _amenityCache.End();
            }
```

Replace the amenity call with:

```csharp
AmenitySystem.TryApplyDailyRelief(agent, grid, clock.DayIndex, clock.MinuteOfDay, _amenityCache);
```

- [ ] **Step 6: Run tests**

Run separately with filters `AmenityReliefCacheTests`, `AmenitySystemTests`, and `BuildingServicesAmenityTests`. Expected: all pass.

- [ ] **Step 7: Commit**

```powershell
git add Assets/Scripts/Core/TrackedList.cs Assets/Scripts/Core/TrackedList.cs.meta Assets/Scripts/Core/RoomInstance.cs Assets/Scripts/Economy/AmenitySystem.cs Assets/Scripts/Agents/AgentSystem.cs Assets/Tests/EditMode/AmenityReliefCacheTests.cs Assets/Tests/EditMode/AmenityReliefCacheTests.cs.meta
```

Stage only the revision hunks of `Assets/Scripts/Core/TowerGrid.cs`. Commit message: `perf: cache daily amenity relief during agent ticks`.

### Task 2: Check crime proximity against criminals only

**Files:**
- Modify: `Assets/Scripts/Agents/AgentSystem.cs`
- Test: `Assets/Tests/EditMode/CrimeProximityCacheTests.cs`

**Interfaces:**
- Consumes: `TrackedList<T>` from Task 1.
- Produces: `public void AgentSystem.UpdateCachedCrimeProximityStress(Agent agent, float deltaGameMinutes)`.

- [ ] **Step 1: Write the failing test**

```csharp
using System.Collections.Generic;
using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class CrimeProximityCacheTests
    {
        [Test]
        public void Cached_check_matches_full_scan_after_membership_and_floor_changes()
        {
            var system = new AgentSystem(new TransitRouter(new StairsPathfinder(), new ElevatorSystem()));
            var field = typeof(AgentSystem).GetField("_agents", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = (List<Agent>)field.GetValue(system);
            var worker = new Agent(1, AgentRole.OfficeWorker, null, new Vector2Int(0, 1)) { Phase = AgentPhase.Working };
            var visitor = new Agent(2, AgentRole.StreetVisitor, null, new Vector2Int(1, 1)) { Phase = AgentPhase.Moving };
            var criminal = new Agent(3, AgentRole.Criminal, null, new Vector2Int(2, 1)) { Phase = AgentPhase.Moving };
            list.Add(worker);
            list.Add(visitor);

            void Check(bool expected)
            {
                worker.Stress = 0f;
                system.UpdateCachedCrimeProximityStress(worker, 10f);
                var actual = worker.Stress;
                worker.Stress = 0f;
                AgentSystem.UpdateCrimeProximityStress(worker, list, 10f);
                Assert.AreEqual(worker.Stress, actual, 0.001f);
                Assert.AreEqual(expected, actual > 0f);
            }

            Check(false);
            list.Remove(visitor);
            list.Add(criminal);
            Check(true);
            criminal.Cell = new Vector2Int(2, 2);
            Check(false);
            criminal.Cell = new Vector2Int(2, 1);
            criminal.Phase = AgentPhase.Outside;
            Check(false);
            criminal.Phase = AgentPhase.Moving;
            Check(true);
            list.Remove(criminal);
            list.Add(visitor);
            Check(false);
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run with filter `CrimeProximityCacheTests`. Expected: missing `UpdateCachedCrimeProximityStress`.

- [ ] **Step 3: Implement**

Change `_agents` declaration to `readonly TrackedList<Agent> _agents = new();`. Confirm every mutation of `_agents` uses a method tracked by `TrackedList<T>`.

Add fields:

```csharp
        readonly List<Agent> _criminals = new();
        int _criminalRevision = -1;
```

Add methods next to `UpdateCrimeProximityStress`:

```csharp
        public void UpdateCachedCrimeProximityStress(Agent agent, float deltaGameMinutes)
        {
            if (_criminalRevision != _agents.Revision)
            {
                _criminals.Clear();
                for (var i = 0; i < _agents.Count; i++)
                {
                    var other = _agents[i];
                    if (other != null && other.Role == AgentRole.Criminal)
                        _criminals.Add(other);
                }
                _criminalRevision = _agents.Revision;
            }
            if (_criminals.Count == 0) return;
            UpdateCrimeProximityStress(agent, _criminals, deltaGameMinutes);
        }
```

Replace line 868 with `UpdateCachedCrimeProximityStress(agent, deltaGameMinutes);`. `Agent.Role` is immutable, so membership changes are sufficient.

- [ ] **Step 4: Run tests**

Run separately: `CrimeProximityCacheTests`, `CrimeStressTests`. Expected: all pass.

- [ ] **Step 5: Commit**

Commit only `AgentSystem.cs` and the new test and its `.meta`: `perf: limit crime proximity checks to criminals`.

### Task 3: Cull and pool people

**Files:**
- Create: `Assets/Scripts/Rendering/ViewportCull.cs`
- Modify: `Assets/Scripts/Agents/AgentView.cs`
- Test: `Assets/Tests/EditMode/AgentViewportCullingTests.cs`

**Interfaces:**
- Produces: `public readonly struct ViewportCull`, with `static FromRect(Rect)`, `static FromCamera(Camera)`, `bool Intersects(Rect)`, `bool Intersects(RoomInstance)`, `bool SameAs(ViewportCull)`. Default value disables culling.
- Produces: `AgentView.SetViewportForTests(ViewportCull viewport)`, `AgentView.ActiveSpriteCount`, `AgentView.PooledSpriteCount`.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Collections.Generic;
using BuildATower;
using NUnit.Framework;
using UnityEngine;

namespace BuildATower.Tests
{
    public class AgentViewportCullingTests
    {
        GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        static Agent Person(int id, float x) =>
            new(id, AgentRole.OfficeWorker, null, new Vector2Int((int)x, 0))
            {
                Visible = true,
                Phase = AgentPhase.Moving,
                WorldPosition = new Vector2(x, 0.5f)
            };

        [Test]
        public void Viewport_includes_margin_and_partial_overlap()
        {
            var v = ViewportCull.FromRect(new Rect(0, 0, 10, 10));
            Assert.IsTrue(v.Intersects(new Rect(11.5f, 0, 2, 2)));
            Assert.IsFalse(v.Intersects(new Rect(12.5f, 0, 2, 2)));
            Assert.IsTrue(v.Intersects(new Rect(-5, -5, 4, 4)));
            Assert.IsTrue(default(ViewportCull).Intersects(new Rect(1000, 1000, 1, 1)));
            Assert.IsFalse(ViewportCull.FromCamera(null).Enabled);
        }

        [Test]
        public void Only_visible_people_get_sprites_and_sprites_are_reused()
        {
            _go = new GameObject("AgentViewTest");
            var view = _go.AddComponent<AgentView>();
            var a = Person(1, 2);
            var b = Person(2, 100);
            var people = new List<Agent> { a, b };

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            view.Sync(people);
            Assert.AreEqual(1, view.ActiveSpriteCount);
            Assert.AreEqual(1, view.PooledSpriteCount);

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(95, -2, 10, 10)));
            view.Sync(people);
            Assert.AreEqual(1, view.ActiveSpriteCount);
            Assert.AreEqual(1, view.PooledSpriteCount);
            var sprites = _go.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.AreEqual(100f, sprites[0].transform.position.x, 0.001f);
            Assert.IsFalse(sprites[0].flipX);

            view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 120, 10)));
            view.Sync(people);
            Assert.AreEqual(2, view.ActiveSpriteCount);

            b.Phase = AgentPhase.Riding;
            people.Remove(a);
            view.Sync(people);
            Assert.AreEqual(0, view.ActiveSpriteCount);

            view.SetViewportForTests(default);
            view.Sync(new List<Agent> { a });
            Assert.AreEqual(1, view.ActiveSpriteCount);
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run with filter `AgentViewportCullingTests`. Expected: compilation failure for missing types.

- [ ] **Step 3: Create the viewport helper**

```csharp
using UnityEngine;

namespace BuildATower
{
    public readonly struct ViewportCull
    {
        public const float Margin = 2f;
        public bool Enabled { get; }
        public Rect Bounds { get; }

        ViewportCull(Rect r)
        {
            Enabled = true;
            Bounds = Rect.MinMaxRect(r.xMin - Margin, r.yMin - Margin, r.xMax + Margin, r.yMax + Margin);
        }

        public static ViewportCull FromRect(Rect cameraRect) => new(cameraRect);

        public static ViewportCull FromCamera(Camera camera)
        {
            if (camera == null || !camera.orthographic) return default;
            var p = camera.transform.position;
            var h = camera.orthographicSize;
            var w = h * camera.aspect;
            return new ViewportCull(Rect.MinMaxRect(p.x - w, p.y - h, p.x + w, p.y + h));
        }

        public bool Intersects(Rect r) =>
            !Enabled ||
            (r.xMax >= Bounds.xMin && r.xMin <= Bounds.xMax &&
             r.yMax >= Bounds.yMin && r.yMin <= Bounds.yMax);

        public bool Intersects(RoomInstance room) =>
            room != null &&
            Intersects(new Rect(room.Origin.x, room.Origin.y, room.Size.x, room.Size.y));

        public bool SameAs(ViewportCull other) =>
            Enabled == other.Enabled && (!Enabled || Bounds.Equals(other.Bounds));
    }
}
```

- [ ] **Step 4: Rewrite AgentView synchronization**

Replace the fields `_renderers`, `_bound`, and `_states` with:

```csharp
        sealed class Slot
        {
            public SpriteRenderer Renderer;
            public AgentVisualState State;
            public int Seen;
        }

        readonly Dictionary<Agent, Slot> _active = new();
        readonly Stack<Slot> _free = new();
        readonly List<Agent> _release = new();
        int _syncVersion;
        int _created;
        bool _hasTestViewport;
        ViewportCull _testViewport;
        ViewportCull _lastViewport;
        IReadOnlyList<Agent> _lastAgents;
        TowerGrid _lastGrid;
        Camera _camera;

        public int ActiveSpriteCount => _active.Count;
        public int PooledSpriteCount => _created;

        public void SetViewportForTests(ViewportCull viewport)
        {
            _hasTestViewport = true;
            _testViewport = viewport;
        }

        ViewportCull CurrentViewport()
        {
            if (_hasTestViewport) return _testViewport;
            if (!Application.isPlaying) return default;
            if (_camera == null || !_camera.isActiveAndEnabled || !_camera.CompareTag("MainCamera"))
                _camera = Camera.main;
            return ViewportCull.FromCamera(_camera);
        }

        void LateUpdate()
        {
            if (_lastAgents != null && !CurrentViewport().SameAs(_lastViewport))
                Sync(_lastAgents, _lastGrid);
        }
```

Replace the whole `Sync(IReadOnlyList<Agent> agents, TowerGrid grid)` method with the following.

```csharp
        public void Sync(IReadOnlyList<Agent> agents, TowerGrid grid)
        {
            EnsureDotSprite();
            _lastAgents = agents;
            _lastGrid = grid;
            var viewport = CurrentViewport();
            _lastViewport = viewport;
            _syncVersion++;
            var dt = Time.deltaTime;

            for (var i = 0; agents != null && i < agents.Count; i++)
            {
                var agent = agents[i];
                if (!ShouldRenderSprite(agent)) continue;
                var p = agent.WorldPosition;
                if (!viewport.Intersects(new Rect(p.x - 1f, agent.Cell.y - 1f, 2f, 3f))) continue;
                if (IsHiddenBehindElevatorShaft(agent, grid)) continue;

                if (!_active.TryGetValue(agent, out var slot))
                {
                    if (_free.Count > 0)
                        slot = _free.Pop();
                    else
                    {
                        var go = new GameObject("AgentSprite");
                        go.transform.SetParent(transform, false);
                        slot = new Slot { Renderer = go.AddComponent<SpriteRenderer>() };
                        _created++;
                    }
                    slot.State = new AgentVisualState { LastX = p.x, LastY = p.y };
                    _active.Add(agent, slot);
                }
                if (slot.Seen == _syncVersion) continue;
                slot.Seen = _syncVersion;

                var sr = slot.Renderer;
                sr.enabled = true;
                sr.sortingOrder = SortingOrderFor(agent, grid);
                var position = agent.Phase == AgentPhase.Riding
                    ? new Vector2(agent.WorldPosition.x, agent.Cell.y + 0.5f)
                    : agent.WorldPosition;
                var floorY = agent.Phase == AgentPhase.Riding
                    ? position.y
                    : agent.Cell.y;

                var state = slot.State;
                var deltaX = position.x - state.LastX;
                var deltaY = position.y - state.LastY;
                var moving = Mathf.Abs(deltaX) + Mathf.Abs(deltaY) > MoveEpsilon;

                UpdateWalk(ref state, moving, dt);
                state.FlipX = ShouldFlipX(deltaX, state.FlipX, moving);
                state.LastX = position.x;
                state.LastY = position.y;

                var wealth = agent.Wealth;
                if (agent.Role == AgentRole.StreetVisitor)
                    wealth = WealthBand.Street;

                var sheetKey = AgentSpriteArt.ResolveSheetKey(agent.Role, agent.Gender, wealth);
                var frame = !string.IsNullOrEmpty(sheetKey)
                    ? AgentSpriteArt.GetWalkFrame(sheetKey, state.FrameIndex)
                    : null;

                if (frame != null)
                {
                    sr.sprite = frame;
                    sr.color = PlayZoomSpriteTint;
                    sr.flipX = state.FlipX;
                    var scale = AgentSpriteArt.ScaleForTargetHeight(frame);
                    sr.transform.localScale = new Vector3(scale, scale, 1f);
                    var footLift = AgentSpriteArt.FootLiftFromPivot(frame) * scale;
                    sr.transform.position = new Vector3(
                        position.x,
                        floorY - footLift - AgentSpriteArt.ExtraFootSinkWorld,
                        CutawayPresentation.AgentZ + CutawayPresentation.AgentLane(agent.Id));
                }
                else
                {
                    sr.sprite = _dot;
                    sr.color = PlayZoomContrast(ColorFor(agent.Role));
                    sr.flipX = false;
                    sr.transform.localScale = Vector3.one * 0.35f;
                    sr.transform.position = new Vector3(
                        position.x,
                        floorY,
                        CutawayPresentation.AgentZ + CutawayPresentation.AgentLane(agent.Id));
                }

                state.SheetKey = sheetKey;
                slot.State = state;
            }

            _release.Clear();
            foreach (var pair in _active)
                if (pair.Value.Seen != _syncVersion)
                    _release.Add(pair.Key);

            for (var i = 0; i < _release.Count; i++)
            {
                var slot = _active[_release[i]];
                _active.Remove(_release[i]);
                if (slot.Renderer != null)
                {
                    slot.Renderer.enabled = false;
                    slot.Renderer.sprite = null;
                    slot.Renderer.flipX = false;
                    slot.Renderer.color = Color.white;
                    slot.Renderer.sortingOrder = DefaultSortingOrder;
                }
                slot.State = default;
                slot.Seen = 0;
                _free.Push(slot);
            }
        }
```

Preserve all other `AgentView` methods.

- [ ] **Step 5: Run tests**

Run separately: `AgentViewportCullingTests`, `AgentViewSpriteTests`. Expected: all pass.

- [ ] **Step 6: Commit**

Commit the three scripts, new `.meta` files: `perf: render and pool only visible people`.

### Task 4: Cull and pool rooms and badges

**Files:**
- Create: `Assets/Scripts/Rendering/SpriteRendererPool.cs`
- Create: `Assets/Scripts/Rendering/TilemapTowerView.Culling.cs`
- Modify: `Assets/Scripts/Rendering/TilemapTowerView.cs`, `Assets/Scripts/Rendering/RoomIssueBadgeLayer.cs`, `Assets/Scripts/Rendering/TrophyRoomDisplay.cs`
- Test: `Assets/Tests/EditMode/RoomViewportCullingTests.cs`

**Interfaces:**
- Consumes: `ViewportCull` (Task 3), `TowerGrid.Revision` (Task 1).
- Produces: `SpriteRendererPool.Get(Transform parent, string name, int sortingOrder)`, `SpriteRendererPool.Release(SpriteRenderer renderer)`.
- Produces: `TilemapTowerView.SetViewportForTests(ViewportCull viewport)`, `TilemapTowerView.SyncViewport()`, `TilemapTowerView.IsRoomPainted(RoomInstance room)`.
- Produces: `RoomIssueBadgeLayer.Sync(..., ViewportCull viewport)` overload.

- [ ] **Step 1: Write the failing tests**

Create a fixture modeled on `LandPurchaseBuildTests.CreateViewWithTilemaps`:

```csharp
using System.Collections.Generic;
using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace BuildATower.Tests
{
    public class RoomViewportCullingTests
    {
        GameObject _go;
        BuildController _build;
        TilemapTowerView _view;
        Tilemap _rooms;
        readonly List<Object> _objects = new();

        static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .SetValue(target, value);

        RoomTypeSO Type(string id)
        {
            var t = ScriptableObject.CreateInstance<RoomTypeSO>();
            t.id = id;
            t.size = Vector2Int.one;
            t.allowAboveGround = true;
            _objects.Add(t);
            return t;
        }

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("RoomViewportCullingTests");
            _go.SetActive(false);
            _build = _go.AddComponent<BuildController>();
            var viewGo = new GameObject("View");
            viewGo.transform.SetParent(_go.transform, false);
            viewGo.AddComponent<Grid>();
            Tilemap Map(string name)
            {
                var child = new GameObject(name);
                child.transform.SetParent(viewGo.transform, false);
                return child.AddComponent<Tilemap>();
            }
            _view = viewGo.AddComponent<TilemapTowerView>();
            _rooms = Map("rooms");
            Set(_view, "structureTilemap", Map("structure"));
            Set(_view, "roomsTilemap", _rooms);
            Set(_view, "transitForegroundTilemap", Map("transit"));
            Set(_view, "build", _build);
            Set(_build, "view", _view);
            var lobby = Type("lobby");
            lobby.isLobby = true;
            Set(_build, "lobbyType", lobby);
            _go.SetActive(true);
            _build.InitializeTower();
            Assert.IsTrue(_build.Grid.TryPlaceLobby(lobby, 0, 40, 0, out _));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_go);
            foreach (var o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        RoomInstance Place(int x)
        {
            var t = Type("test_room");
            t.category = RoomCategory.Office;
            Assert.IsTrue(_build.Grid.TryPlace(t, new Vector2Int(x, 1), out var room));
            return room;
        }

        void Look(float x, float width = 10f)
        {
            _view.SetViewportForTests(ViewportCull.FromRect(new Rect(x, -2, width, 10)));
            _view.SyncViewport();
        }

        [Test]
        public void Rooms_leave_and_return_with_current_state()
        {
            var left = Place(1);
            var right = Place(30);
            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(left));
            Assert.IsFalse(_view.IsRoomPainted(right));

            right.Condition = 0;
            _view.PaintRoom(right);
            _view.PaintCell(right.Origin, right);
            Assert.IsFalse(_view.IsRoomPainted(right));
            Assert.IsFalse(_rooms.HasTile(new Vector3Int(30, 1, 0)));

            Look(28);
            Assert.IsFalse(_view.IsRoomPainted(left));
            Assert.IsTrue(_view.IsRoomPainted(right));
            Assert.AreEqual(0, right.Condition);

            Look(0, 40);
            Assert.IsTrue(_view.IsRoomPainted(left));
            Assert.IsTrue(_view.IsRoomPainted(right));
        }

        [Test]
        public void Partial_room_is_visible_and_missing_camera_shows_all()
        {
            var room = Place(11);
            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(room));
            Look(30);
            Assert.IsFalse(_view.IsRoomPainted(room));
            _view.SetViewportForTests(default);
            _view.SyncViewport();
            Assert.IsTrue(_view.IsRoomPainted(room));
        }

        [Test]
        public void Badges_exist_only_for_visible_rooms()
        {
            var left = Place(1);
            var right = Place(30);
            left.SetSick(true);
            right.SetSick(true);
            var badges = new RoomIssueBadgeLayer(_go.transform);
            var list = new List<RoomInstance> { left, right };
            badges.Sync(list, null, 0, 0, 100f, ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            Assert.AreEqual(1, badges.ActiveRowCount);
            badges.Sync(list, null, 0, 0, 100f, ViewportCull.FromRect(new Rect(28, -2, 10, 10)));
            Assert.AreEqual(1, badges.ActiveRowCount);
            badges.Sync(list, null, 0, 0, 100f, default);
            Assert.AreEqual(2, badges.ActiveRowCount);
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run with filter `RoomViewportCullingTests`. Expected: compilation failure for missing culling APIs.

- [ ] **Step 3: Create sprite pool**

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public sealed class SpriteRendererPool
    {
        readonly Stack<SpriteRenderer> _free = new();

        public SpriteRenderer Get(Transform parent, string name, int sortingOrder)
        {
            SpriteRenderer sr = null;
            while (_free.Count > 0 && sr == null)
                sr = _free.Pop();
            if (sr == null)
            {
                var go = new GameObject(name);
                sr = go.AddComponent<SpriteRenderer>();
            }
            sr.gameObject.name = name;
            sr.transform.SetParent(parent, false);
            sr.transform.localPosition = Vector3.zero;
            sr.transform.localRotation = Quaternion.identity;
            sr.transform.localScale = Vector3.one;
            sr.sortingOrder = sortingOrder;
            sr.color = Color.white;
            sr.flipX = false;
            sr.flipY = false;
            sr.enabled = true;
            return sr;
        }

        public void Release(SpriteRenderer sr)
        {
            if (sr == null) return;
            sr.enabled = false;
            sr.sprite = null;
            _free.Push(sr);
        }
    }
}
```

- [ ] **Step 4: Add room culling partial class**

Change `TilemapTowerView` declaration to `public sealed partial class TilemapTowerView`. Create `TilemapTowerView.Culling.cs`:

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace BuildATower
{
    public sealed partial class TilemapTowerView
    {
        readonly SpriteRendererPool _overlayPool = new();
        readonly Dictionary<int, RoomInstance> _paintedRooms = new();
        readonly List<RoomInstance> _hideRooms = new();
        readonly HashSet<RoomInstance> _restoreRooms = new();
        readonly HashSet<RoomInstance> _currentRooms = new();
        bool _hasTestViewport;
        ViewportCull _testViewport;
        ViewportCull _lastViewport;
        TowerGrid _lastGrid;
        int _lastGridRevision = -1;
        bool _viewportInitialized;
        Camera _cullCamera;

        public void SetViewportForTests(ViewportCull viewport)
        {
            _hasTestViewport = true;
            _testViewport = viewport;
            _viewportInitialized = false;
        }

        ViewportCull CurrentViewport()
        {
            if (_hasTestViewport) return _testViewport;
            if (!Application.isPlaying) return default;
            if (_cullCamera == null || !_cullCamera.isActiveAndEnabled || !_cullCamera.CompareTag("MainCamera"))
                _cullCamera = Camera.main;
            return ViewportCull.FromCamera(_cullCamera);
        }

        bool RoomInView(RoomInstance room) => CurrentViewport().Intersects(room);

        public bool IsRoomPainted(RoomInstance room) =>
            room != null && _paintedRooms.TryGetValue(room.InstanceId, out var painted) &&
            ReferenceEquals(painted, room);

        void LateUpdate()
        {
            var changed = !_viewportInitialized || !CurrentViewport().SameAs(_lastViewport);
            SyncViewport();
            if (changed && Application.isPlaying)
                SyncIssueBadges();
        }

        SpriteRenderer RentOverlay(Transform root, string name, int order) =>
            _overlayPool.Get(root, name, order);

        static bool Overlaps(RoomInstance a, RoomInstance b) =>
            a.Origin.x < b.Origin.x + b.Size.x && b.Origin.x < a.Origin.x + a.Size.x &&
            a.Origin.y < b.Origin.y + b.Size.y && b.Origin.y < a.Origin.y + a.Size.y;

        public void SyncViewport()
        {
            var grid = ResolveTowerGrid();
            if (grid == null) return;
            var viewport = CurrentViewport();
            if (_viewportInitialized && ReferenceEquals(grid, _lastGrid) &&
                grid.Revision == _lastGridRevision && viewport.SameAs(_lastViewport))
                return;

            _viewportInitialized = true;
            _lastViewport = viewport;
            _lastGrid = grid;
            _lastGridRevision = grid.Revision;

            _currentRooms.Clear();
            foreach (var room in grid.Rooms)
                if (room?.Type != null) _currentRooms.Add(room);

            _hideRooms.Clear();
            foreach (var painted in _paintedRooms.Values)
                if (!_currentRooms.Contains(painted) || !viewport.Intersects(painted))
                    _hideRooms.Add(painted);

            _restoreRooms.Clear();
            foreach (var room in _hideRooms)
            {
                ReleaseRoomVisuals(room);
                foreach (var other in _currentRooms)
                    if (!ReferenceEquals(other, room) && viewport.Intersects(other) && Overlaps(room, other))
                        _restoreRooms.Add(other);
            }

            var previous = _suppressDollhouseNeighborRepaint;
            _suppressDollhouseNeighborRepaint = true;
            try
            {
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null || IsVisibleTransit(room) || !viewport.Intersects(room)) continue;
                    if (!IsRoomPainted(room) || _restoreRooms.Contains(room))
                        PaintRoom(room, IsOpaqueTransitOwnedCell);
                }
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null || !IsVisibleTransit(room) || !viewport.Intersects(room)) continue;
                    if (!IsRoomPainted(room) || _restoreRooms.Contains(room) || TouchesAny(room, _restoreRooms))
                        PaintRoom(room);
                }
            }
            finally
            {
                _suppressDollhouseNeighborRepaint = previous;
            }
        }

        static bool TouchesAny(RoomInstance room, HashSet<RoomInstance> others)
        {
            foreach (var other in others)
                if (Overlaps(room, other)) return true;
            return false;
        }

        void ReleaseRoomVisuals(RoomInstance room)
        {
            if (room == null) return;
            var id = room.InstanceId;
            _paintedRooms.Remove(id);
            ClearCondemnedOverlay(id);
            ClearDollhouseOverlay(id);
            ClearStairsOverlay(id);
            ClearRampOverlay(id);
            if (room.Type == null) return;

            var structure = UsesStructureMap(room) ||
                (room.Type.isSkyLobby && StructureCutawayArt.TryLobbyTile(room.Origin.x, out _));
            var overlayOnly =
                (room.Type.isStairs && StructureCutawayArt.TryStairsSprite(out _)) ||
                (room.Type.isParkingRamp && StructureCutawayArt.TryRampSprite(out _));

            foreach (var cell in room.OccupiedCells())
            {
                var tc = ToTileCell(cell);
                if (structure)
                {
                    if (structureTilemap != null)
                    {
                        structureTilemap.SetTile(tc, null);
                        if (cell.y < TowerGrid.LobbyFloor && _hasPaintedDirtSpan &&
                            cell.x >= _paintedDirtMinX && cell.x <= _paintedDirtMaxX)
                            structureTilemap.SetTile(tc, GetDirtTile(cell.y, cell.x));
                    }
                }
                else if (!overlayOnly && roomsTilemap != null)
                    roomsTilemap.SetTile(tc, null);

                if (room.Type.isElevatorShaft && transitForegroundTilemap != null)
                    transitForegroundTilemap.SetTile(tc, null);
            }
        }
    }
}
```

The partial class uses the existing private `IsOpaqueTransitOwnedCell` method in `TilemapTowerView.cs`.

- [ ] **Step 5: Integrate into TilemapTowerView**

1. At the beginning of `PaintRoom`, after `if (room?.Type == null) return;`, add:

```csharp
            if (!RoomInView(room))
            {
                if (IsRoomPainted(room))
                {
                    ReleaseRoomVisuals(room);
                    _viewportInitialized = false;
                }
                return;
            }
            TrackPaintedRoom(room);
```

Add to the partial class:

```csharp
        void TrackPaintedRoom(RoomInstance room)
        {
            if (_paintedRooms.TryGetValue(room.InstanceId, out var old) && !ReferenceEquals(old, room))
                ReleaseRoomVisuals(old);
            _paintedRooms[room.InstanceId] = room;
        }
```

2. At the beginning of `PaintCell`, add the same visibility guard and tracking after its null check.
3. In `RepaintDollhouseEdgeNeighbors`, skip neighbors for which `!RoomInView(neighbor)`.
4. In `RefreshStairsOverlays` and `RefreshRampOverlays`, skip rooms outside the view and call `TrackPaintedRoom(room)` before setting the overlay.
5. In `ClearRoom`, remove the room from `_paintedRooms` at the start if `IsRoomPainted(room)`.
6. Replace each overlay creation block with `RentOverlay`. For example:

```csharp
            if (!_stairsOverlays.TryGetValue(room.InstanceId, out var sr) || sr == null)
            {
                sr = RentOverlay(StairsOverlayRoot(), $"StairsOverlay_{room.InstanceId}", StairsOverlaySort);
                _stairsOverlays[room.InstanceId] = sr;
            }
```

Use these orders:
- stairs: `StairsOverlaySort`
- ramps: `StairsOverlaySort + room.Origin.y`
- dollhouse: `RoomDollhouseArt.SortingOrder`
- infrastructure: `DollhouseInfrastructureArt.SortingOrder`
- condemned: `OfficeCondemnedOverlay.SortingOrder`

7. In `ClearStairsOverlay`, `ClearRampOverlay`, `ClearDollhouseInfrastructureOverlay`, `ClearDollhouseOverlay`, and `ClearCondemnedOverlay`, replace `Destroy(sr.gameObject)` with `_overlayPool.Release(sr)`.
8. In `PulseRoomReadability`, skip rooms outside the current view, obtaining the viewport once before the loop. Reuse a field for occupied room IDs:

```csharp
        readonly HashSet<int> _occupiedRoomIds = new();

        HashSet<int> CollectOccupiedRoomIds()
        {
            var agents = simulation?.Agents?.Agents;
            if (agents == null) return null;
            _occupiedRoomIds.Clear();
            for (var i = 0; i < agents.Count; i++)
            {
                var home = agents[i]?.HomeRoom;
                if (home != null) _occupiedRoomIds.Add(home.InstanceId);
            }
            return _occupiedRoomIds;
        }
```

Cache `RoomStateVisualController` in a field `_roomStateVisuals` and use it in `DollhouseTint` instead of calling `GetComponent` for every room.

9. In `SyncIssueBadges`, pass `CurrentViewport()` to the badge overload. The `LateUpdate` method above also refreshes badges when the camera moves while paused.

- [ ] **Step 6: Pool badges and trophies**

In `RoomIssueBadgeLayer`, add fields:

```csharp
        readonly SpriteRendererPool _pool = new();
        readonly HashSet<int> _seen = new();
        public int ActiveRowCount => _rows.Count;
```

Keep the existing five-argument `Sync` as a wrapper calling a new six-argument overload with `default`. In the overload, replace `var seen = new HashSet<int>();` with `_seen.Clear()`, use `_seen`, and skip rooms where `!viewport.Intersects(room)`.

Create badge icons with `_pool.Get(_root, $"Issue_{room.InstanceId}_{kinds[i]}", CutawayPresentation.IconSort)` and replace badge destruction in `Clear` with `_pool.Release(...)`.

In `TrophyRoomChipLayer`, add `readonly SpriteRendererPool _pool = new();`, create chips through `_pool.Get(_root, $"TrophyChip_{room.InstanceId}_{i}", TrophyRoomDisplay.ChipSortingOrder)`, and release them through `_pool.Release(...)`.

- [ ] **Step 7: Run tests**

Run separately: `RoomViewportCullingTests`, `LandPurchaseBuildTests`, `DollhouseContextArtTests`. Expected: all pass.

Add these regression tests to `RoomViewportCullingTests` before running it:

```csharp
        [Test]
        public void Overlapping_stairs_survive_culling()
        {
            var office = Place(2);
            var stairsType = Type("stairs");
            stairsType.category = RoomCategory.Transit;
            stairsType.isStairs = true;
            var stairs = new RoomInstance(9000, stairsType, office.Origin, Vector2Int.one);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(TowerGrid).GetMethod("Register", flags).Invoke(
                _build.Grid, new object[] { stairs });
            var under = (Dictionary<Vector2Int, RoomInstance>)typeof(TowerGrid)
                .GetField("_underStairs", flags).GetValue(_build.Grid);
            under[office.Origin] = office;

            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(office));
            Assert.IsTrue(_view.IsRoomPainted(stairs));
            Look(30);
            Assert.IsFalse(_view.IsRoomPainted(office));
            Assert.IsFalse(_view.IsRoomPainted(stairs));
            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(office));
            Assert.IsTrue(_view.IsRoomPainted(stairs));
        }

        [Test]
        public void Replacing_room_with_same_id_releases_old_visuals()
        {
            var old = Place(2);
            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(old));
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(TowerGrid).GetMethod("RemoveRoom", flags).Invoke(_build.Grid, new object[] { old });
            var replacement = new RoomInstance(old.InstanceId, old.Type, new Vector2Int(30, 1), Vector2Int.one);
            typeof(TowerGrid).GetMethod("Register", flags).Invoke(_build.Grid, new object[] { replacement });

            _view.SyncViewport();
            Assert.IsFalse(_view.IsRoomPainted(old));
            Assert.IsFalse(_view.IsRoomPainted(replacement));
            Look(28);
            Assert.IsTrue(_view.IsRoomPainted(replacement));
        }
```

- [ ] **Step 8: Commit**

Stage only this task's hunks. Commit message: `perf: cull and pool offscreen room visuals`.

### Task 5: Repaint only changed visible rooms

**Files:**
- Modify: `Assets/Scripts/Rendering/TilemapTowerView.cs`, `Assets/Scripts/Rendering/TilemapTowerView.Culling.cs`, `Assets/Scripts/Build/BuildController.cs`, `Assets/Scripts/Simulation/TowerSimulation.cs`
- Test: `Assets/Tests/EditMode/RoomRefreshTests.cs`

**Interfaces:**
- Consumes: room tracking and viewport methods from Task 4.
- Produces: `public int TilemapTowerView.RefreshChangedRooms()`, returning the number of rooms repainted; `public void TilemapTowerView.ResetVisualSnapshots()`.

- [ ] **Step 1: Write the failing test**

Create `RoomRefreshTests.cs` by copying the fixture setup, teardown, helpers, and `Look` method from `RoomViewportCullingTests`, renaming the class to `RoomRefreshTests`, and adding:

```csharp
        [Test]
        public void Periodic_refresh_repaints_only_changed_visible_rooms()
        {
            var left = Place(1);
            var other = Place(4);
            var far = Place(30);
            Look(0);
            _view.RefreshChangedRooms();

            Assert.AreEqual(0, _view.RefreshChangedRooms());

            left.MarkDirty();
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);
            Assert.AreEqual(0, _view.RefreshChangedRooms());

            other.Condition = 0;
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);

            other.ArtVariant = 2;
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);

            far.MarkDirty();
            Assert.AreEqual(0, _view.RefreshChangedRooms());

            Place(6);
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);

            _view.ResetVisualSnapshots();
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);
        }
```

- [ ] **Step 2: Run test to verify it fails**

Run with filter `RoomRefreshTests`. Expected: missing `RefreshChangedRooms`.

- [ ] **Step 3: Implement snapshots**

Append inside the partial class in `TilemapTowerView.Culling.cs`:

```csharp
        struct RoomVisualSnapshot : System.IEquatable<RoomVisualSnapshot>
        {
            public RoomInstance Room;
            public Color TileLight;
            public bool Occupied, Powered, Broken, Dirty, Sick;
            public int ArtVariant, Stars, GridRevision, Trophies;

            public bool Equals(RoomVisualSnapshot o) =>
                ReferenceEquals(Room, o.Room) &&
                TileLight.Equals(o.TileLight) &&
                Occupied == o.Occupied && Powered == o.Powered &&
                Broken == o.Broken && Dirty == o.Dirty && Sick == o.Sick &&
                ArtVariant == o.ArtVariant && Stars == o.Stars &&
                GridRevision == o.GridRevision && Trophies == o.Trophies;
        }

        readonly Dictionary<int, RoomVisualSnapshot> _snapshots = new();
        readonly List<RoomInstance> _changedRooms = new();
        HashSet<int> _refreshOccupied;
        int _refreshMinute;

        RoomVisualSnapshot Snapshot(RoomInstance room, HashSet<int> occupied, int minute)
        {
            var grid = ResolveTowerGrid();
            var trophies = 0;
            if (room.Type.id == TrophyRoomDisplay.RoomTypeId)
            {
                var slots = TrophyRoomDisplay.BuildPedestals(ResolveTrophyCase());
                unchecked
                {
                    for (var i = 0; i < slots.Count; i++)
                        trophies = trophies * 31 + (int)slots[i].Metal;
                }
            }
            return new RoomVisualSnapshot
            {
                Room = room,
                TileLight = InteriorLighting.LightAtMinute(minute),
                Occupied = occupied == null || occupied.Contains(room.InstanceId),
                Powered = room.Powered,
                Broken = room.IsBroken,
                Dirty = room.Dirty,
                Sick = room.Sick,
                ArtVariant = room.ArtVariant,
                Stars = simulation != null && simulation.Stars != null ? simulation.Stars.CurrentStars : 0,
                GridRevision = grid != null ? grid.Revision : 0,
                Trophies = trophies
            };
        }

        public void ResetVisualSnapshots() => _snapshots.Clear();

        void RecordSnapshot(RoomInstance room)
        {
            if (_recordingRefresh)
            {
                _snapshots[room.InstanceId] = Snapshot(room, _refreshOccupied, _refreshMinute);
                return;
            }
            _snapshots[room.InstanceId] = Snapshot(room, CollectOccupiedRoomIds(), CurrentMinuteOfDay());
        }

        bool _recordingRefresh;

        public int RefreshChangedRooms()
        {
            var grid = ResolveTowerGrid();
            if (grid == null) return 0;
            SyncViewport();
            var viewport = CurrentViewport();
            _refreshOccupied = CollectOccupiedRoomIds();
            _refreshMinute = CurrentMinuteOfDay();
            _changedRooms.Clear();
            var count = 0;
            var previous = _suppressDollhouseNeighborRepaint;
            BeginSnapshotBatch();
            _suppressDollhouseNeighborRepaint = true;
            try
            {
                foreach (var room in grid.Rooms)
                {
                    if (room?.Type == null || !viewport.Intersects(room)) continue;
                    var next = Snapshot(room, _refreshOccupied, _refreshMinute);
                    if (IsRoomPainted(room) &&
                        _snapshots.TryGetValue(room.InstanceId, out var old) &&
                        old.Equals(next))
                        continue;

                    if (IsVisibleTransit(room))
                        PaintRoom(room);
                    else
                        PaintRoom(room, IsOpaqueTransitOwnedCell);
                    _changedRooms.Add(room);
                    count++;
                }

                if (_changedRooms.Count > 0)
                {
                    foreach (var transit in grid.Rooms)
                    {
                        if (!IsVisibleTransit(transit) || !viewport.Intersects(transit)) continue;
                        for (var i = 0; i < _changedRooms.Count; i++)
                        {
                            var changed = _changedRooms[i];
                            if (ReferenceEquals(changed, transit) || IsVisibleTransit(changed)) continue;
                            if (!Overlaps(transit, changed)) continue;
                            PaintRoom(transit);
                            count++;
                            break;
                        }
                    }
                }
            }
            finally
            {
                EndSnapshotBatch();
                _suppressDollhouseNeighborRepaint = previous;
            }
            return count;
        }
```

Batch snapshot recording so full repaints collect occupancy only once:

```csharp
        public void BeginSnapshotBatch()
        {
            if (_snapshotBatchDepth++ > 0) return;
            _recordingRefresh = true;
            _refreshOccupied = CollectOccupiedRoomIds();
            _refreshMinute = CurrentMinuteOfDay();
        }

        public void EndSnapshotBatch()
        {
            if (_snapshotBatchDepth == 0 || --_snapshotBatchDepth > 0) return;
            _recordingRefresh = false;
            _refreshOccupied = null;
        }

        int _snapshotBatchDepth;
```

Wrap the painting section of `SyncViewport` and the body of `BuildController.RepaintAllRooms()` in `BeginSnapshotBatch()` and `EndSnapshotBatch()` using try/finally.

- [ ] **Step 4: Hook recording and invalidation**

1. In `PaintRoom`, call `RecordSnapshot(room)` in the `finally` block before neighbor repainting.
2. In `RepaintDollhouseEdgeNeighbors`, call `RecordSnapshot(neighbor)` after repainting each neighbor.
3. In `PaintCell`, remove the room's snapshot at the beginning so the next periodic refresh repaints the whole room. Add the removal after tracking; do not record a full snapshot for a partial cell paint.
4. In `ClearRoom` and `ReleaseRoomVisuals`, remove the corresponding snapshot.
5. In `ClearCell`, remove snapshots of painted rooms containing that cell.
6. Replace periodic `build.RepaintAllRooms()` in `TilemapTowerView.Update()` with `RefreshChangedRooms()`.
7. In `TowerSimulation.BeginPlay()`, reset snapshots before loading repaint:

```csharp
if (build != null)
{
    build.ResetRoomVisualSnapshots();
    build.RepaintAllRooms();
}
```

Add to `BuildController`:

```csharp
        public void ResetRoomVisualSnapshots()
        {
            if (view != null) view.ResetVisualSnapshots();
        }
```

Keep `BuildController.RepaintAllRooms()` as an unconditional repaint for loading and explicit refreshes.

- [ ] **Step 5: Reuse health collections**

In `TowerSimulation.TickHealth`, replace the nine local collections (`sewageFloors`, `guestsByFloor`, `guestHotels`, `trashCovered`, `sickRoomsByFloor`, `clinicFloors`, `medicalFloors`, `medicalScales`, `tenantFloors`) with private fields prefixed `_health`. Clear each field at the start of the method after the early return. Before doing so, confirm `HealthSystem.Tick` does not retain these collections after returning; if it retains one, keep that collection local and document why in the task report.

- [ ] **Step 6: Run tests**

Run separately: `RoomRefreshTests`, `RoomViewportCullingTests`, `HealthSystemTests`, `DollhouseContextArtTests`. Expected: all pass.

- [ ] **Step 7: Commit**

Stage only this task's hunks. Commit message: `perf: repaint only changed rooms in view`.

### Task 6: Play Mode and performance verification

**Files:**
- No production files unless verification finds a defect.
- Evidence: `Assets/Screenshots/performance-viewport.png` (do not commit unless requested).

**Interfaces:**
- Consumes: all previous tasks.

- [ ] **Step 1: Check editor state**

Use the existing Unity editor status. Confirm it is not running tests. Remember the currently open scene.

- [ ] **Step 2: Build a temporary tower**

Open `Assets/Scenes/TowerSandbox.unity` and enter Play Mode. Run `AgentScripts/AllRoomsGalleryLayout.cs` through the Unity bridge to create a populated layout. Add an elevator and stairs if the gallery has none. Pause the clock and advance agents to a busy time around 11:00.

- [ ] **Step 3: Check visuals**

Pan across the tower while paused and while running, zoom fully in and out, and select a room. Confirm people, rooms, stairs, elevators, basement dirt, badges, and information panels appear correctly. Build and demolish one room. Capture `Assets/Screenshots/performance-viewport.png`.

- [ ] **Step 4: Measure**

Using Unity evaluation, time `AgentSystem.Tick`, `AgentView.Sync`, and `TilemapTowerView.RefreshChangedRooms` with a `Stopwatch`, warming up once and averaging three calls. Measure the existing population, then temporarily duplicate agents to approximately 1,900 as in the baseline. Restore the original agent list in a `finally` block.

Baseline:
- 476 agents: tick 6.74 ms, view 1.15 ms.
- 1,904 agents: tick 33.00 ms, view 5.28 ms.
- Full room repaint: about 35.9 ms.

Target: agent simulation time reduced by at least half, and periodic room refresh time reduced. If a target is missed, profile the remaining costs and fix regressions within this feature before completing it.

- [ ] **Step 5: Restore editor**

Stop Play Mode without saving the temporary tower and reopen the original scene. Record results in the root `TASK_BOARD.md`.
