using System.Collections.Generic;
using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace BuildATower.Tests
{
    /// <summary>
    /// Guards that shared room sides get a party-wall underlay (no sky gaps between rooms).
    /// </summary>
    public class DollhouseRoomEdgeFlushTests
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        readonly List<Object> _objects = new();

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
            DollhouseContextArt.ResetForTests();
            DollhouseInfrastructureArt.ResetForTests();
            RoomDollhouseArt.ResetForTests();
        }

        [Test]
        public void Infrastructure_party_walls_match_exterior_flags()
        {
            var bothOpen = DollhouseInfrastructureArt.GetSprite(new Vector2Int(4, 1), true, true);
            var leftShared = DollhouseInfrastructureArt.GetSprite(new Vector2Int(4, 1), false, true);
            var bothShared = DollhouseInfrastructureArt.GetSprite(new Vector2Int(4, 1), false, false);

            Assert.Less(SampleEdgeAlpha(bothOpen, left: true), 0.1f);
            Assert.Greater(SampleEdgeAlpha(leftShared, left: true), 0.9f);
            Assert.Less(SampleEdgeAlpha(leftShared, left: false), 0.1f);
            Assert.Greater(SampleEdgeAlpha(bothShared, left: true), 0.9f);
            Assert.Greater(SampleEdgeAlpha(bothShared, left: false), 0.9f);
        }

        [Test]
        public void Tower_view_backs_shared_sides_with_party_walls()
        {
            var go = new GameObject("DollhouseRoomEdgeFlushTests");
            _objects.Add(go);
            go.SetActive(false);
            var build = go.AddComponent<BuildController>();
            var viewGo = new GameObject("View");
            viewGo.transform.SetParent(go.transform, false);
            viewGo.AddComponent<Grid>();
            var view = viewGo.AddComponent<TilemapTowerView>();
            foreach (var name in new[] { "structureTilemap", "roomsTilemap", "transitForegroundTilemap" })
            {
                var child = new GameObject(name);
                child.transform.SetParent(viewGo.transform, false);
                Set(view, name, child.AddComponent<Tilemap>());
            }
            Set(view, "build", build);
            Set(build, "view", view);
            var lobby = Type("lobby", 1);
            lobby.isLobby = true;
            Set(build, "lobbyType", lobby);
            go.SetActive(true);
            build.InitializeTower();
            Assert.IsTrue(build.Grid.TryPlaceLobby(lobby, 0, 40, 0, out _));

            var hotel = Type("hotel_base", 3);
            hotel.category = RoomCategory.Hotel;
            Assert.IsTrue(build.Grid.TryPlace(hotel, new Vector2Int(4, 1), out var left));
            Assert.IsTrue(build.Grid.TryPlace(hotel, new Vector2Int(7, 1), out var right));
            view.SetViewportForTests(ViewportCull.FromRect(new Rect(0, -2, 20, 10)));
            view.SyncViewport();
            view.PaintRoom(left);
            view.PaintRoom(right);

            var infra = (Dictionary<int, SpriteRenderer>)typeof(TilemapTowerView)
                .GetField("_dollhouseInfraOverlays", Fields).GetValue(view);
            var leftSprite = infra[left.InstanceId].sprite;
            var rightSprite = infra[right.InstanceId].sprite;

            Assert.Less(SampleEdgeAlpha(leftSprite, left: true), 0.1f);
            Assert.Greater(SampleEdgeAlpha(leftSprite, left: false), 0.9f);
            Assert.Greater(SampleEdgeAlpha(rightSprite, left: true), 0.9f);
            Assert.Less(SampleEdgeAlpha(rightSprite, left: false), 0.1f);
        }

        RoomTypeSO Type(string id, int width)
        {
            var t = ScriptableObject.CreateInstance<RoomTypeSO>();
            t.id = id;
            t.size = new Vector2Int(width, 1);
            t.allowAboveGround = true;
            _objects.Insert(0, t);
            return t;
        }

        static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, Fields).SetValue(target, value);

        static float SampleEdgeAlpha(Sprite sprite, bool left)
        {
            var tex = sprite.texture;
            var h = tex.height;
            var x = left ? 0 : tex.width - 1;
            var y0 = Mathf.Max(1, Mathf.RoundToInt(h * 0.25f));
            var y1 = Mathf.Min(h - 1, Mathf.RoundToInt(h * 0.75f));
            var sum = 0f;
            for (var y = y0; y < y1; y++)
                sum += tex.GetPixel(x, y).a;
            return sum / (y1 - y0);
        }
    }
}
