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

            other.ArtVariant = 2;
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);

            far.MarkDirty();
            Assert.AreEqual(0, _view.RefreshChangedRooms());

            Place(6);
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);

            _view.ResetVisualSnapshots();
            Assert.GreaterOrEqual(_view.RefreshChangedRooms(), 1);
        }
    }
}
