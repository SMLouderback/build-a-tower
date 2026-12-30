using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace BuildATower.Tests
{
    public sealed class LobbyToolStickySelectionTests
    {
        [Test]
        public void TryPlaceLobby_keeps_lobby_tool_selected()
        {
            GameSession.ResetForTests();
            GameSession.EnsureDefault();

            var go = new GameObject("LobbySticky");
            go.SetActive(false);
            var build = go.AddComponent<BuildController>();
            SetField(build, "lobbyType", Lobby());
            var view = CreateViewWithTilemaps(go.transform);
            SetField(build, "view", view);
            // Skip floor-one hint clear (needs populated structure map ranges).
            SetField(build, "_clearedFloorOneHint", true);
            go.SetActive(true);
            build.InitializeTower();

            build.SelectLobbyTool();
            Assert.IsNotNull(build.SelectedRoomType);
            Assert.IsTrue(build.SelectedRoomType.isLobby);

            Assert.IsTrue(build.TryPlaceLobby(0, 8));
            Assert.IsNotNull(build.SelectedRoomType, "Lobby tool must stay selected after first place.");
            Assert.IsTrue(build.SelectedRoomType.isLobby);

            Object.DestroyImmediate(go);
        }

        static TilemapTowerView CreateViewWithTilemaps(Transform parent)
        {
            var viewGo = new GameObject("View");
            viewGo.transform.SetParent(parent, false);
            var grid = viewGo.AddComponent<Grid>();
            Tilemap MakeMap(string name)
            {
                var child = new GameObject(name);
                child.transform.SetParent(viewGo.transform, false);
                return child.AddComponent<Tilemap>();
            }

            var view = viewGo.AddComponent<TilemapTowerView>();
            SetField(view, "structureTilemap", MakeMap("structure"));
            SetField(view, "roomsTilemap", MakeMap("rooms"));
            SetField(view, "transitForegroundTilemap", MakeMap("transit"));
            SetField(view, "ghostTilemap", MakeMap("ghost"));
            SetField(view, "heatmapTilemap", MakeMap("heatmap"));
            return view;
        }

        static RoomTypeSO Lobby()
        {
            var type = ScriptableObject.CreateInstance<RoomTypeSO>();
            type.id = "lobby";
            type.displayName = "Lobby";
            type.category = RoomCategory.Structure;
            type.size = Vector2Int.one;
            type.isLobby = true;
            type.allowAboveGround = true;
            return type;
        }

        static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(field, name);
            field.SetValue(target, value);
        }
    }
}
