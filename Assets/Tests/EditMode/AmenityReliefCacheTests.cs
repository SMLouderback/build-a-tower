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
