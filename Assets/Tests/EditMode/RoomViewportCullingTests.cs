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
    }
}
