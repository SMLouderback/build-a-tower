using System.Reflection;
using BuildATower;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace BuildATower.Tests
{
    public class LandPurchaseBuildTests
    {
        GameObject _go;
        BuildController _build;

        [SetUp]
        public void SetUp()
        {
            GameSession.ResetForTests();
            GameSession.Difficulty = GameDifficulty.Normal;
            LandParcel.ResetToStarter();
            _go = new GameObject("LandPurchaseBuildTests");
            _go.SetActive(false);
            _build = _go.AddComponent<BuildController>();
            SetField(_build, "lobbyType", Lobby());
            SetField(_build, "view", CreateViewWithTilemaps(_go.transform));
            SetField(_build, "_clearedFloorOneHint", true);
            _go.SetActive(true);
            _build.InitializeTower();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            LandParcel.ResetToStarter();
            GameSession.ResetForTests();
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

        static TilemapTowerView CreateViewWithTilemaps(Transform parent)
        {
            var viewGo = new GameObject("View");
            viewGo.transform.SetParent(parent, false);
            viewGo.AddComponent<Grid>();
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

        static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(field, name);
            field.SetValue(target, value);
        }

        [Test]
        public void Buy_left_spends_normal_price_and_expands_parcel()
        {
            var before = _build.Wallet.Balance;
            _build.SelectLandSide(LandSide.Left);
            Assert.IsTrue(_build.TryBuySelectedLand());
            Assert.AreEqual(before - 100000, _build.Wallet.Balance);
            Assert.AreEqual(-60, LandParcel.Current.MinX);
            Assert.AreEqual(1, LandParcel.Current.PurchaseCount);
            Assert.IsFalse(_build.HasLandSelection);
        }

        [Test]
        public void Second_buy_uses_150000_on_normal()
        {
            _build.SelectLandSide(LandSide.Left);
            Assert.IsTrue(_build.TryBuySelectedLand());
            var before = _build.Wallet.Balance;
            _build.SelectLandSide(LandSide.Right);
            Assert.IsTrue(_build.TryBuySelectedLand());
            Assert.AreEqual(before - 150000, _build.Wallet.Balance);
            Assert.AreEqual(70, LandParcel.Current.MaxX);
            Assert.AreEqual(2, LandParcel.Current.PurchaseCount);
        }

        [Test]
        public void Failed_buy_leaves_wallet_and_parcel_unchanged()
        {
            _build.Wallet.RestoreBalance(10);
            _build.SelectLandSide(LandSide.Right);
            Assert.IsFalse(_build.TryBuySelectedLand());
            Assert.AreEqual(10, _build.Wallet.Balance);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(0, LandParcel.Current.PurchaseCount);
            Assert.AreEqual("Not enough cash to buy this land.", _build.HelpText);
        }

        [Test]
        public void Lobby_cannot_extend_past_owned_land()
        {
            Assert.IsTrue(_build.TryPlaceLobby(-5, 40));
            Assert.IsFalse(_build.TryExtendLobby(-5, 51));
            Assert.AreEqual("Buy the adjacent land first.", _build.HelpText);
            Assert.AreEqual(40, _build.Grid.MaxX);
        }

        [Test]
        public void Lobby_cannot_place_past_owned_land()
        {
            Assert.IsFalse(_build.TryPlaceLobby(-41, 0));
            Assert.AreEqual("Buy the adjacent land first.", _build.HelpText);
            Assert.IsFalse(_build.Grid.HasLobby);
        }
    }
}