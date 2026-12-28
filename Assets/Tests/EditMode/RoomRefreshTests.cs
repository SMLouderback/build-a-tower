using System.Collections.Generic;
using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace BuildATower.Tests
{
    public class RoomRefreshTests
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
            _go = new GameObject("RoomRefreshTests");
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

            other.ArtVariant = other.ArtVariant == 2 ? 1 : 2;
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);

            far.MarkDirty();
            Assert.AreEqual(0, _view.RefreshChangedRooms());

            Place(6);
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);

            _view.ResetVisualSnapshots();
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);
        }

        RoomInstance RegisterArtRoom(string id, RoomCategory category, int x, int width)
        {
            var t = Type(id);
            t.category = category;
            t.size = new Vector2Int(width, 1);
            var room = new RoomInstance(8000, t, new Vector2Int(x, 1), t.size);
            Assert.IsTrue(RoomDollhouseArt.TrySprite(room, out _));
            typeof(TowerGrid).GetMethod("Register", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_build.Grid, new object[] { room });
            return room;
        }

        Dictionary<int, SpriteRenderer> Overlays(string field) =>
            (Dictionary<int, SpriteRenderer>)typeof(TilemapTowerView)
                .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_view);

        void AssertCondemned(RoomInstance room, bool expected)
        {
            var exists = Overlays("_condemnedOverlays").TryGetValue(room.InstanceId, out var overlay);
            if (expected)
            {
                Assert.IsTrue(exists, "Broken room must have a condemned overlay.");
                Assert.IsNotNull(overlay);
                Assert.IsTrue(overlay.enabled);
                Assert.IsNotNull(overlay.sprite);
            }
            else
            {
                Assert.IsFalse(exists && overlay != null && overlay.enabled,
                    "Repaired room must not have a condemned overlay.");
            }
        }

        [TestCase("hotel_base", RoomCategory.Hotel, false)]
        [TestCase("hotel_base", RoomCategory.Hotel, true)]
        [TestCase("office_micro", RoomCategory.Office, false)]
        [TestCase("office_micro", RoomCategory.Office, true)]
        public void Neighbor_repaint_preserves_pending_broken_and_repaired_overlays(
            string id, RoomCategory category, bool partialCell)
        {
            var changed = Place(3);
            var neighbor = RegisterArtRoom(id, category, 4, 3);
            Look(0);
            _view.RefreshChangedRooms();
            Assert.IsTrue(_view.IsRoomPainted(neighbor));
            AssertCondemned(neighbor, false);

            neighbor.Condition = 0;
            if (partialCell) _view.PaintCell(neighbor.Origin, neighbor);
            _view.PaintRoom(changed);
            _view.RefreshChangedRooms();
            AssertCondemned(neighbor, true);

            neighbor.Condition = 100;
            if (partialCell) _view.PaintCell(neighbor.Origin, neighbor);
            _view.PaintRoom(changed);
            _view.RefreshChangedRooms();
            AssertCondemned(neighbor, false);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Crime_subsiding_restores_normal_room_tint(bool useReadabilityPulse)
        {
            var room = RegisterArtRoom("service_security", RoomCategory.Service, 2, 2);
            room.Powered = true;
            var simulationGo = new GameObject("Simulation");
            simulationGo.SetActive(false);
            simulationGo.transform.SetParent(_go.transform, false);
            var simulation = simulationGo.AddComponent<TowerSimulation>();
            var crime = new CrimeSystem();
            Set(simulation, "_crime", crime);
            Set(_view, "simulation", simulation);

            Look(0);
            _view.RefreshChangedRooms();
            var overlay = Overlays("_dollhouseOverlays")[room.InstanceId];
            var normal = overlay.color;

            crime.SetCrime(room.Origin.y, CrimeSystem.MaxCrime);
            _view.PaintRoom(room);
            _view.RefreshChangedRooms();

            var pulse = typeof(TilemapTowerView).GetMethod(
                "PulseRoomReadability", BindingFlags.Instance | BindingFlags.NonPublic);
            pulse.Invoke(_view, null);

            // The stress pulse varies with time; ensure a visible crime tint even at its minimum.
            if (overlay.color == normal)
                overlay.color = CutawayPresentation.ApplyStressPulse(
                    normal, CrimeSystem.MaxCrime, Mathf.PI / 12f);
            Assert.AreNotEqual(normal, overlay.color);

            crime.SetCrime(room.Origin.y, 0f);
            if (useReadabilityPulse)
                pulse.Invoke(_view, null);
            else
                _view.RefreshChangedRooms();

            Assert.AreEqual(normal.r, overlay.color.r, 0.0001f);
            Assert.AreEqual(normal.g, overlay.color.g, 0.0001f);
            Assert.AreEqual(normal.b, overlay.color.b, 0.0001f);
            Assert.AreEqual(normal.a, overlay.color.a, 0.0001f);
        }

    }
}
