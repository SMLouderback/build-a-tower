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

        void RegisterRoom(RoomInstance room) =>
            typeof(TowerGrid).GetMethod("Register", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_build.Grid, new object[] { room });

        void RemoveRoom(RoomInstance room) =>
            typeof(TowerGrid).GetMethod("RemoveRoom", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_build.Grid, new object[] { room });

        RoomInstance Elevator(int id, int x, int y, int height)
        {
            var t = Type("test_elevator");
            t.category = RoomCategory.Transit;
            t.isElevatorShaft = true;
            return new RoomInstance(id, t, new Vector2Int(x, y), new Vector2Int(1, height));
        }

        [Test]
        public void Same_id_elevator_replacement_preserves_overlapping_tiles()
        {
            var officeType = Type("test_room");
            officeType.category = RoomCategory.Office;
            var office = new RoomInstance(8000, officeType, new Vector2Int(2, 1), new Vector2Int(2, 1));
            RegisterRoom(office);
            var old = Elevator(9000, 2, 1, 3);
            RegisterRoom(old);
            var otherElevator = Elevator(9001, 3, 1, 1);
            RegisterRoom(otherElevator);
            var under = (Dictionary<Vector2Int, RoomInstance>)typeof(TowerGrid)
                .GetField("_underElevator", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_build.Grid);
            under[new Vector2Int(2, 1)] = office;
            under[new Vector2Int(3, 1)] = office;

            Look(0);
            var lower = new Vector3Int(2, 1, 0);
            var adjacent = new Vector3Int(3, 1, 0);
            var upper = new Vector3Int(2, 2, 0);
            var top = new Vector3Int(2, 3, 0);
            var otherTransitTile = _rooms.GetTile(adjacent);
            Assert.IsNotNull(otherTransitTile);
            Assert.IsTrue(_rooms.HasTile(lower));

            RemoveRoom(old);
            var cells = (Dictionary<Vector2Int, RoomInstance>)typeof(TowerGrid)
                .GetField("_cells", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_build.Grid);
            cells[new Vector2Int(2, 1)] = office;
            var replacement = new RoomInstance(old.InstanceId, old.Type, new Vector2Int(2, 2), new Vector2Int(1, 2));
            RegisterRoom(replacement);
            under.Remove(new Vector2Int(2, 1));

            typeof(BuildController).GetMethod("RepaintAfterElevatorResize", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_build, new object[] { old, old.InstanceId });

            Assert.IsFalse(_view.IsRoomPainted(old));
            Assert.IsTrue(_view.IsRoomPainted(replacement));
            Assert.IsTrue(_rooms.HasTile(lower), "The room below the shortened elevator must keep its tile.");
            Assert.AreSame(otherTransitTile, _rooms.GetTile(adjacent));
            Assert.IsTrue(_rooms.HasTile(upper));
            Assert.IsTrue(_rooms.HasTile(top));

            var lowerTile = _rooms.GetTile(lower);
            Assert.AreNotSame(otherTransitTile, lowerTile);
        }

        [Test]
        public void Direct_same_id_replacement_restores_overlapping_tiles()
        {
            var office = Place(2);
            var old = Elevator(9000, 2, 1, 2);
            RegisterRoom(old);
            Look(0);

            RemoveRoom(old);
            RegisterRoom(office);
            var replacement = new RoomInstance(old.InstanceId, old.Type, new Vector2Int(2, 2), Vector2Int.one);
            RegisterRoom(replacement);

            _view.PaintRoom(replacement);

            Assert.IsTrue(_rooms.HasTile(new Vector3Int(2, 1, 0)));
            Assert.IsTrue(_rooms.HasTile(new Vector3Int(2, 2, 0)));
            Assert.IsTrue(_view.IsRoomPainted(replacement));
        }

        [Test]
        public void Painting_one_cell_of_unpainted_room_paints_entire_room()
        {
            var t = Type("test_room");
            t.category = RoomCategory.Office;
            var room = new RoomInstance(8000, t, new Vector2Int(2, 1), new Vector2Int(3, 1));
            RegisterRoom(room);
            Look(30);
            Assert.IsFalse(_view.IsRoomPainted(room));

            _view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            _view.PaintCell(new Vector2Int(3, 1), room);

            Assert.IsTrue(_view.IsRoomPainted(room));
            for (var x = 2; x <= 4; x++)
                Assert.IsTrue(_rooms.HasTile(new Vector3Int(x, 1, 0)), $"Missing tile at x={x}");
        }

        [Test]
        public void Neighbor_repaint_tracks_visible_neighbor()
        {
            var neighborType = Type("hotel_base");
            neighborType.category = RoomCategory.Hotel;
            neighborType.size = new Vector2Int(3, 1);
            var neighbor = new RoomInstance(8000, neighborType, new Vector2Int(4, 1), new Vector2Int(3, 1));
            Assert.IsTrue(RoomDollhouseArt.TrySprite(neighbor, out _));
            RegisterRoom(neighbor);
            var changed = Place(3);

            Look(30);
            _view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            Assert.IsFalse(_view.IsRoomPainted(neighbor));
            _view.PaintRoom(changed);

            Assert.IsTrue(_view.IsRoomPainted(neighbor));
            Look(30);
            Assert.IsFalse(_view.IsRoomPainted(neighbor));
            var overlays = (Dictionary<int, SpriteRenderer>)typeof(TilemapTowerView)
                .GetField("_dollhouseOverlays", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_view);
            Assert.IsFalse(overlays.ContainsKey(neighbor.InstanceId));
        }

        [TestCase("hotel_base", RoomCategory.Hotel)]
        [TestCase("office_micro", RoomCategory.Office)]
        public void Neighbor_repaint_restores_broken_neighbor_overlay(string id, RoomCategory category)
        {
            var neighborType = Type(id);
            neighborType.category = category;
            neighborType.size = new Vector2Int(3, 1);
            var neighbor = new RoomInstance(8000, neighborType, new Vector2Int(4, 1), new Vector2Int(3, 1));
            Assert.IsTrue(RoomDollhouseArt.TrySprite(neighbor, out _));
            RegisterRoom(neighbor);
            var changed = Place(3);
            var condemned = (Dictionary<int, SpriteRenderer>)typeof(TilemapTowerView)
                .GetField("_condemnedOverlays", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_view);

            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(neighbor));
            Look(30);
            Assert.IsFalse(_view.IsRoomPainted(neighbor));

            neighbor.Condition = 0;
            _view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            _view.PaintRoom(changed);
            _view.SyncViewport();

            Assert.IsTrue(_view.IsRoomPainted(neighbor));
            Assert.IsTrue(condemned.TryGetValue(neighbor.InstanceId, out var overlay));
            Assert.IsNotNull(overlay);
            Assert.IsTrue(overlay.enabled);
            Assert.IsNotNull(overlay.sprite);
        }

        [TestCase("build")]
        [TestCase("room")]
        [TestCase("cell")]
        public void Offscreen_build_or_paint_immediately_refreshes_visible_neighbor_while_paused(string action)
        {
            var neighborType = Type("hotel_base");
            neighborType.category = RoomCategory.Hotel;
            neighborType.size = new Vector2Int(3, 1);
            var neighbor = new RoomInstance(8000, neighborType, new Vector2Int(10, 1), neighborType.size);
            Assert.IsTrue(RoomDollhouseArt.TrySprite(neighbor, out _));
            RegisterRoom(neighbor);
            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(neighbor));

            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var infra = (Dictionary<int, SpriteRenderer>)typeof(TilemapTowerView)
                .GetField("_dollhouseInfraOverlays", flags).GetValue(_view);
            var overlays = (Dictionary<int, SpriteRenderer>)typeof(TilemapTowerView)
                .GetField("_dollhouseOverlays", flags).GetValue(_view);
            Assert.IsTrue(overlays.ContainsKey(neighbor.InstanceId));
            // A pending broken state makes the immediate neighbor repaint observable.
            neighbor.Condition = 0;
            var condemned = (Dictionary<int, SpriteRenderer>)typeof(TilemapTowerView)
                .GetField("_condemnedOverlays", flags).GetValue(_view);

            var previousScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                var changedType = Type("test_room");
                changedType.category = RoomCategory.Office;
                RoomInstance changed;
                if (action == "build")
                {
                    typeof(BuildController).GetProperty("Wallet").SetValue(_build, new FundsWallet(100_000));
                    typeof(BuildController).GetProperty("SelectedRoomType").SetValue(_build, changedType);
                    Assert.IsTrue(_build.TryPlaceSelected(new Vector2Int(13, 1)), _build.HelpText);
                    Assert.IsTrue(_build.Grid.TryGetRoomAt(new Vector2Int(13, 1), out changed));
                }
                else
                {
                    Assert.IsTrue(_build.Grid.TryPlace(changedType, new Vector2Int(13, 1), out changed));
                    if (action == "cell") _view.PaintCell(changed.Origin, changed);
                    else _view.PaintRoom(changed);
                }

                Assert.IsFalse(_view.IsRoomPainted(changed));
                Assert.IsFalse(_rooms.HasTile(new Vector3Int(13, 1, 0)));
                Assert.IsTrue(condemned.TryGetValue(neighbor.InstanceId, out var broken) &&
                              broken != null && broken.enabled,
                    "The visible neighbor must refresh before the build or paint call returns.");
                RoomExteriorFaces.Evaluate(_build.Grid, neighbor, out _, out var rightExterior);
                Assert.IsFalse(rightExterior);

                // The immediate result must match a fresh full paint of the same neighbor.
                var immediateSprite = overlays[neighbor.InstanceId].sprite;
                var immediateInfra = infra.TryGetValue(neighbor.InstanceId, out var infraRenderer) && infraRenderer != null
                    ? infraRenderer.sprite : null;
                _view.PaintRoom(neighbor);
                Assert.AreSame(overlays[neighbor.InstanceId].sprite, immediateSprite);
                if (infra.TryGetValue(neighbor.InstanceId, out infraRenderer) && infraRenderer != null)
                    Assert.AreSame(infraRenderer.sprite, immediateInfra);
            }
            finally
            {
                Time.timeScale = previousScale;
            }
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void Direct_offscreen_release_restores_overlapping_visible_rooms_with_transit_on_top(
            bool paintCell, bool releaseTransit)
        {
            var officeType = Type("test_room");
            officeType.category = RoomCategory.Office;
            officeType.placeholderColor = Color.red;
            var office = new RoomInstance(8000, officeType, new Vector2Int(8, 1), new Vector2Int(6, 1));
            RegisterRoom(office);

            var transitType = Type("test_elevator");
            transitType.category = RoomCategory.Transit;
            transitType.isElevatorShaft = true;
            transitType.placeholderColor = Color.blue;
            var transit = new RoomInstance(9000, transitType, new Vector2Int(12, 1), new Vector2Int(2, 2));

            RoomInstance released;
            if (releaseTransit)
            {
                released = Elevator(9001, 13, 1, 2);
            }
            else
            {
                var t = Type("test_released");
                t.category = RoomCategory.Office;
                t.placeholderColor = Color.green;
                released = new RoomInstance(9001, t, new Vector2Int(13, 1), new Vector2Int(1, 2));
            }
            RegisterRoom(released);

            Look(0, 40);
            Assert.IsTrue(_view.IsRoomPainted(released));
            var cell = new Vector3Int(13, 1, 0);
            var officeCell = new Vector3Int(13, 2, 0);

            // Paint transit last to record the expected top tile.
            RegisterRoom(transit);
            _view.PaintRoom(office);
            var officeTile = _rooms.GetTile(cell);
            Assert.IsNotNull(officeTile);
            _view.PaintRoom(transit);
            var expectedTransitTile = _rooms.GetTile(cell);
            Assert.IsNotNull(expectedTransitTile);
            Assert.AreNotSame(officeTile, expectedTransitTile);

            _view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            if (paintCell) _view.PaintCell(released.Origin, released);
            else _view.PaintRoom(released);

            Assert.IsFalse(_view.IsRoomPainted(released));
            Assert.IsTrue(_view.IsRoomPainted(office));
            Assert.IsTrue(_view.IsRoomPainted(transit));
            Assert.AreSame(expectedTransitTile, _rooms.GetTile(cell),
                "Overlapping visible transit must be restored on top.");
            Assert.IsTrue(_rooms.HasTile(officeCell));

            _view.SyncViewport();
            Assert.AreSame(expectedTransitTile, _rooms.GetTile(cell));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Direct_offscreen_transit_release_restores_visible_underlay(bool paintCell)
        {
            var officeType = Type("test_room");
            officeType.category = RoomCategory.Office;
            var office = new RoomInstance(8000, officeType, new Vector2Int(8, 1), new Vector2Int(6, 1));
            RegisterRoom(office);
            var elevator = Elevator(9000, 13, 1, 2);
            RegisterRoom(elevator);

            Look(0, 40);
            _view.PaintRoom(office);
            var cell = new Vector3Int(13, 1, 0);
            var expected = _rooms.GetTile(cell);
            Assert.IsNotNull(expected);
            _view.PaintRoom(elevator);

            RemoveRoom(elevator);
            RegisterRoom(office);
            _view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 10, 10)));
            if (paintCell) _view.PaintCell(elevator.Origin, elevator);
            else _view.PaintRoom(elevator);

            Assert.IsFalse(_view.IsRoomPainted(elevator));
            Assert.IsTrue(_view.IsRoomPainted(office));
            Assert.AreSame(expected, _rooms.GetTile(cell));
        }

        [Test]
        public void Culling_restores_dirt_only_within_painted_depth()
        {
            var structure = (Tilemap)typeof(TilemapTowerView)
                .GetField("structureTilemap", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_view);
            _view.PaintStarterGuides(0, 10, 0, 10, 3);
            var t = Type("test_scaffold");
            t.isScaffolding = true;
            var room = new RoomInstance(8000, t, new Vector2Int(2, -5), new Vector2Int(1, 5));
            RegisterRoom(room);

            Look(0);
            Assert.IsTrue(_view.IsRoomPainted(room));
            Look(30);

            Assert.IsFalse(_view.IsRoomPainted(room));
            for (var y = -1; y >= -3; y--)
                Assert.IsTrue(structure.HasTile(new Vector3Int(2, y, 0)), $"Missing dirt at y={y}");
            Assert.IsFalse(structure.HasTile(new Vector3Int(2, -4, 0)));
            Assert.IsFalse(structure.HasTile(new Vector3Int(2, -5, 0)));
        }
    }
}
