# Adjacent Land Purchase Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let the player buy adjacent 20-cell land sections from the For Sale signs, grow the owned dirt parcel, and block building past owned land.

**Architecture:** `LandParcel` holds the live owned `MinX`/`MaxX` and shared purchase count. `DirtBand` X edges read that parcel. `LandPurchaseEconomy` prices the next section, then `DifficultyProfile.EffectiveBuildCost` charges it. `BuildController` selects a sign, buys, gates lobby span to owned X, and refreshes dirt, signs, and metro. Saves store the parcel.

**Tech Stack:** Unity 6000.4.7f1, C#, Edit Mode NUnit, Unity CLI `unity command run_tests --mode editor --filter <ClassName>`

## Global Constraints

- Spec: `docs/superpowers/specs/2026-12-23-adjacent-land-purchase-design.md`
- Starter parcel: `MinX = -40`, `MaxX = 50`, `PurchaseCount = 0`
- Buy size: 20 cells on the clicked side
- Normal first price: `$100,000`; each later buy costs 50% more; shared left/right count
- Charged price: `DifficultyProfile.EffectiveBuildCost(nominal)`
- First sign click selects and shows price; second click on the same sign or HUD **Buy** commits
- Lobby place and lobby extend must stay inside owned X; rooms already stay inside lobby X
- Help when outside owned land: `Buy the adjacent land first.`
- Help when cash is short: `Not enough cash to buy this land.`
- Missing save land fields restore the starter parcel
- Camera fallback pan limits stay `-80` / `100`; camera work is out of scope
- Combined `|` Unity filters match 0 tests; run one class filter at a time
- Do not start a second Unity editor
- Do not revert unrelated dirty dollhouse, HUD cash, menu icons, or TilemapTowerView work
- Commit only the files named in the task
- Working directory for Unity commands: `Build-A-Tower`

---

### Task 1: Live land parcel and dirt edges

**Files:**
- Create: `Assets/Scripts/Core/LandParcel.cs`
- Create: `Assets/Tests/EditMode/LandParcelTests.cs`
- Modify: `Assets/Scripts/Rendering/DirtBand.cs`
- Modify: `Assets/Scripts/Build/BuildController.cs` (`DirtMinX` / `DirtMaxX` cannot stay `const`)
- Modify: `Assets/Tests/EditMode/DirtBandTests.cs`
- Modify: `Assets/Tests/EditMode/LandEdgeMarkersTests.cs`
- Modify: `Assets/Tests/EditMode/ParkingAndDirtTests.cs` only if a cell falls outside `-40…50`

**Interfaces:**
- Produces: `enum LandSide { Left, Right }`, `LandParcel.StarterMinX`, `StarterMaxX`, `SectionWidth`, `Current`, `MinX`, `MaxX`, `PurchaseCount`, `ResetToStarter()`, `ContainsX(int)`, `ContainsSpan(int minX, int maxX)`, `ExpandLeft()`, `ExpandRight()`, `Restore(int minX, int maxX, int purchaseCount)`
- Produces: `DirtBand.MinX` and `DirtBand.MaxX` as properties reading `LandParcel.Current`

- [ ] **Step 1: Write the failing test**

Create `Assets/Tests/EditMode/LandParcelTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class LandParcelTests
    {
        [SetUp]
        public void SetUp() => LandParcel.ResetToStarter();

        [TearDown]
        public void TearDown() => LandParcel.ResetToStarter();

        [Test]
        public void Starter_bounds_are_minus_40_to_50()
        {
            Assert.AreEqual(-40, LandParcel.Current.MinX);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(0, LandParcel.Current.PurchaseCount);
            Assert.AreEqual(-40, DirtBand.MinX);
            Assert.AreEqual(50, DirtBand.MaxX);
        }

        [Test]
        public void Left_buy_adds_20_cells_and_increments_count()
        {
            LandParcel.Current.ExpandLeft();
            Assert.AreEqual(-60, LandParcel.Current.MinX);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(1, LandParcel.Current.PurchaseCount);
            Assert.IsTrue(DirtBand.Contains(new UnityEngine.Vector2Int(-60, -1)));
            Assert.IsFalse(DirtBand.Contains(new UnityEngine.Vector2Int(-61, -1)));
        }

        [Test]
        public void Right_buy_adds_20_cells_and_shares_count_with_left()
        {
            LandParcel.Current.ExpandLeft();
            LandParcel.Current.ExpandRight();
            Assert.AreEqual(-60, LandParcel.Current.MinX);
            Assert.AreEqual(70, LandParcel.Current.MaxX);
            Assert.AreEqual(2, LandParcel.Current.PurchaseCount);
        }

        [Test]
        public void ContainsSpan_rejects_outside_owned_x()
        {
            Assert.IsTrue(LandParcel.Current.ContainsSpan(-5, 40));
            Assert.IsFalse(LandParcel.Current.ContainsSpan(-41, 0));
            Assert.IsFalse(LandParcel.Current.ContainsSpan(0, 51));
        }
    }
}
```

Update `LandEdgeMarkersTests` expected positions to `(-40.5f, 0f, 0f)` and `(50.5f, 0f, 0f)`. Add `[SetUp] public void SetUp() => LandParcel.ResetToStarter();` to `DirtBandTests` and `LandEdgeMarkersTests`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity command run_tests --mode editor --filter LandParcelTests --project-path . --timeout 180`

Expected: FAIL, `LandParcel` not found.

- [ ] **Step 3: Write minimal implementation**

Create `Assets/Scripts/Core/LandParcel.cs`:

```csharp
namespace BuildATower
{
    public enum LandSide
    {
        Left,
        Right
    }

    public sealed class LandParcel
    {
        public const int StarterMinX = -40;
        public const int StarterMaxX = 50;
        public const int SectionWidth = 20;

        public static LandParcel Current { get; private set; } = new LandParcel();

        public int MinX { get; private set; } = StarterMinX;
        public int MaxX { get; private set; } = StarterMaxX;
        public int PurchaseCount { get; private set; }

        public static void ResetToStarter() => Current = new LandParcel();

        public bool ContainsX(int x) => x >= MinX && x <= MaxX;

        public bool ContainsSpan(int minX, int maxX) =>
            minX <= maxX && ContainsX(minX) && ContainsX(maxX);

        public void ExpandLeft()
        {
            MinX -= SectionWidth;
            PurchaseCount++;
        }

        public void ExpandRight()
        {
            MaxX += SectionWidth;
            PurchaseCount++;
        }

        public void Restore(int minX, int maxX, int purchaseCount)
        {
            if (minX > maxX || purchaseCount < 0)
            {
                MinX = StarterMinX;
                MaxX = StarterMaxX;
                PurchaseCount = 0;
                return;
            }

            MinX = minX;
            MaxX = maxX;
            PurchaseCount = purchaseCount;
        }
    }
}
```

In `DirtBand.cs`, replace the const edges with:

```csharp
public static int MinX => LandParcel.Current.MinX;
public static int MaxX => LandParcel.Current.MaxX;
```

In `BuildController`, replace:

```csharp
const int DirtMinX = DirtBand.MinX;
const int DirtMaxX = DirtBand.MaxX;
```

with:

```csharp
static int DirtMinX => DirtBand.MinX;
static int DirtMaxX => DirtBand.MaxX;
```

Call `LandParcel.ResetToStarter()` at the start of `ApplyCleanNewGameTower`.

- [ ] **Step 4: Run tests to verify they pass**

Run:

```
unity command run_tests --mode editor --filter LandParcelTests --project-path . --timeout 180
unity command run_tests --mode editor --filter DirtBandTests --project-path . --timeout 180
unity command run_tests --mode editor --filter LandEdgeMarkersTests --project-path . --timeout 180
unity command run_tests --mode editor --filter MetroTunnelViewTests --project-path . --timeout 180
```

Expected: PASS. `MetroTunnelViewTests.WorldSpan_covers_dirt_world_and_expands_to_wider_grid` now expects starter `-40` / `50` through `DirtBand.MinX` / `MaxX`.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Core/LandParcel.cs Assets/Scripts/Core/LandParcel.cs.meta Assets/Tests/EditMode/LandParcelTests.cs Assets/Tests/EditMode/LandParcelTests.cs.meta Assets/Scripts/Rendering/DirtBand.cs Assets/Scripts/Build/BuildController.cs Assets/Tests/EditMode/DirtBandTests.cs Assets/Tests/EditMode/LandEdgeMarkersTests.cs
git commit -m "feat: make owned land a live parcel starting at -40 to 50"
```

---

### Task 2: Land purchase prices

**Files:**
- Create: `Assets/Scripts/Economy/LandPurchaseEconomy.cs`
- Create: `Assets/Tests/EditMode/LandPurchaseEconomyTests.cs`

**Interfaces:**
- Consumes: `DifficultyProfile.EffectiveBuildCost(int nominalCost, GameDifficulty? difficulty = null)`
- Produces: `LandPurchaseEconomy.BaseNominalPrice = 100000`, `NominalPrice(int purchaseCount)`, `ChargedPrice(int purchaseCount, GameDifficulty? difficulty = null)`

- [ ] **Step 1: Write the failing test**

Create `Assets/Tests/EditMode/LandPurchaseEconomyTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class LandPurchaseEconomyTests
    {
        [TearDown]
        public void TearDown() => GameSession.ResetForTests();

        [Test]
        public void Nominal_ladder_starts_at_100000_and_rises_50_percent()
        {
            Assert.AreEqual(100000, LandPurchaseEconomy.NominalPrice(0));
            Assert.AreEqual(150000, LandPurchaseEconomy.NominalPrice(1));
            Assert.AreEqual(225000, LandPurchaseEconomy.NominalPrice(2));
            Assert.AreEqual(337500, LandPurchaseEconomy.NominalPrice(3));
        }

        [Test]
        public void Charged_first_price_follows_difficulty()
        {
            Assert.AreEqual(0, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Sandbox));
            Assert.AreEqual(75000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Easy));
            Assert.AreEqual(100000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Normal));
            Assert.AreEqual(125000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Hard));
            Assert.AreEqual(150000, LandPurchaseEconomy.ChargedPrice(0, GameDifficulty.Extreme));
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter LandPurchaseEconomyTests --project-path . --timeout 180`

Expected: FAIL, `LandPurchaseEconomy` not found.

- [ ] **Step 3: Write minimal implementation**

Create `Assets/Scripts/Economy/LandPurchaseEconomy.cs`:

```csharp
using System;

namespace BuildATower
{
    public static class LandPurchaseEconomy
    {
        public const int BaseNominalPrice = 100000;

        public static int NominalPrice(int purchaseCount)
        {
            if (purchaseCount < 0) purchaseCount = 0;
            var price = (double)BaseNominalPrice;
            for (var i = 0; i < purchaseCount; i++)
                price *= 1.5d;
            return (int)Math.Round(price, MidpointRounding.AwayFromZero);
        }

        public static int ChargedPrice(int purchaseCount, GameDifficulty? difficulty = null) =>
            DifficultyProfile.EffectiveBuildCost(NominalPrice(purchaseCount), difficulty);
    }
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `unity command run_tests --mode editor --filter LandPurchaseEconomyTests --project-path . --timeout 180`

Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Economy/LandPurchaseEconomy.cs Assets/Scripts/Economy/LandPurchaseEconomy.cs.meta Assets/Tests/EditMode/LandPurchaseEconomyTests.cs Assets/Tests/EditMode/LandPurchaseEconomyTests.cs.meta
git commit -m "feat: price land sections from 100000 with difficulty scaling"
```

---

### Task 3: Buy land and gate lobby to owned X

**Files:**
- Modify: `Assets/Scripts/Build/BuildController.cs`
- Create: `Assets/Tests/EditMode/LandPurchaseBuildTests.cs`

**Interfaces:**
- Consumes: `LandParcel`, `LandPurchaseEconomy.ChargedPrice`, `FundsWallet`
- Produces: `BuildController.SelectedLandSide` (`LandSide?`), `BuildController.HasLandSelection`, `BuildController.NextLandPrice`, `BuildController.SelectLandSide(LandSide)`, `BuildController.ClearLandSelection()`, `BuildController.TryBuySelectedLand()`

- [ ] **Step 1: Write the failing test**

Create `Assets/Tests/EditMode/LandPurchaseBuildTests.cs`. Match `LobbyToolStickySelectionTests`: inactive GameObject, assign `lobbyType` and `view`, then `InitializeTower()`.

```csharp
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
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter LandPurchaseBuildTests --project-path . --timeout 180`

Expected: FAIL, buy APIs missing.

- [ ] **Step 3: Write minimal implementation**

Add to `BuildController`:

```csharp
public LandSide? SelectedLandSide { get; private set; }
public bool HasLandSelection => SelectedLandSide.HasValue;
public int NextLandPrice => LandPurchaseEconomy.ChargedPrice(LandParcel.Current.PurchaseCount);

public void SelectLandSide(LandSide side)
{
    SelectedLandSide = side;
    HelpText = $"Land section: ${NextLandPrice:N0}. Click again or Buy.";
    StateChanged?.Invoke();
}

public void ClearLandSelection()
{
    if (!HasLandSelection) return;
    SelectedLandSide = null;
    RefreshHelpText();
    StateChanged?.Invoke();
}

public bool TryBuySelectedLand()
{
    if (!SelectedLandSide.HasValue) return false;
    var price = NextLandPrice;
    if (!BuildEconomy.CanAffordCharged(Wallet, price))
    {
        HelpText = "Not enough cash to buy this land.";
        StateChanged?.Invoke();
        return false;
    }

    if (!BuildEconomy.TrySpendCharged(Wallet, price))
        return false;
    if (SelectedLandSide.Value == LandSide.Left)
        LandParcel.Current.ExpandLeft();
    else
        LandParcel.Current.ExpandRight();

    SelectedLandSide = null;
    RefreshOwnedLandVisuals();
    RefreshHelpText();
    StateChanged?.Invoke();
    return true;
}

bool OwnsLobbySpan(int minX, int maxX) => LandParcel.Current.ContainsSpan(minX, maxX);
```

`RefreshOwnedLandVisuals` repaints dirt from `DirtBand.MinX` to `DirtBand.MaxX` through the existing `PaintStarterGuides(GuideMinX, GuideMaxX, DirtMinX, DirtMaxX, DirtDepth)` path, asks `LandEdgeMarkers` to move signs, and refreshes metro if a tunnel view exists.

In `TryPlaceLobby` and `TryExtendLobby`, if `!OwnsLobbySpan(minX, maxX)` / `!OwnsLobbySpan(newMinX, newMaxX)`, set `HelpText` to `Buy the adjacent land first.` and return false before spending.

In lobby drag preview, mark the ghost invalid when the span is outside owned land.

Land price from `LandPurchaseEconomy.ChargedPrice` is already difficulty-scaled. Charge it with `BuildEconomy.CanAffordCharged` / `TrySpendCharged`. Do not run `EffectiveBuildCost` again.

- [ ] **Step 4: Run test to verify it passes**

Run: `unity command run_tests --mode editor --filter LandPurchaseBuildTests --project-path . --timeout 180`

Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Build/BuildController.cs Assets/Tests/EditMode/LandPurchaseBuildTests.cs Assets/Tests/EditMode/LandPurchaseBuildTests.cs.meta
git commit -m "feat: buy adjacent land and keep the lobby on owned ground"
```

---

### Task 4: Persist the parcel

**Files:**
- Modify: `Assets/Scripts/Persistence/SaveContracts.cs`
- Modify: `Assets/Scripts/Persistence/TowerSnapshotMapper.cs`
- Modify: `Assets/Scripts/Build/BuildController.cs` (`TryRestorePendingTower`)
- Modify: `Assets/Tests/EditMode/TowerSnapshotMapperTests.cs` or create `Assets/Tests/EditMode/LandParcelSaveTests.cs`

**Interfaces:**
- Consumes: `LandParcel.Current`, `LandParcel.Restore`, `LandParcel.ResetToStarter`
- Produces: `TowerSnapshotV1.landPresent`, `landMinX`, `landMaxX`, `landPurchaseCount`

- [ ] **Step 1: Write the failing test**

Create `Assets/Tests/EditMode/LandParcelSaveTests.cs`:

```csharp
using BuildATower;
using NUnit.Framework;

namespace BuildATower.Tests
{
    public class LandParcelSaveTests
    {
        [SetUp]
        public void SetUp() => LandParcel.ResetToStarter();

        [TearDown]
        public void TearDown() => LandParcel.ResetToStarter();

        [Test]
        public void Restore_missing_land_fields_uses_starter_parcel()
        {
            LandParcel.Current.ExpandRight();
            LandParcel.RestoreFromSave(false, 0, 0, 0);
            Assert.AreEqual(-40, LandParcel.Current.MinX);
            Assert.AreEqual(50, LandParcel.Current.MaxX);
            Assert.AreEqual(0, LandParcel.Current.PurchaseCount);
        }

        [Test]
        public void Restore_saved_parcel_keeps_bought_edges()
        {
            LandParcel.RestoreFromSave(true, -60, 70, 2);
            Assert.AreEqual(-60, LandParcel.Current.MinX);
            Assert.AreEqual(70, LandParcel.Current.MaxX);
            Assert.AreEqual(2, LandParcel.Current.PurchaseCount);
        }
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter LandParcelSaveTests --project-path . --timeout 180`

Expected: FAIL, `RestoreFromSave` missing.

- [ ] **Step 3: Write minimal implementation**

Add to `LandParcel`:

```csharp
public static void RestoreFromSave(bool present, int minX, int maxX, int purchaseCount)
{
    if (!present)
    {
        ResetToStarter();
        return;
    }

    Current.Restore(minX, maxX, purchaseCount);
}
```

Add to `TowerSnapshotV1`:

```csharp
public bool landPresent;
public int landMinX;
public int landMaxX;
public int landPurchaseCount;
```

In `TowerSnapshotMapper.Capture`, set:

```csharp
landPresent = true,
landMinX = LandParcel.Current.MinX,
landMaxX = LandParcel.Current.MaxX,
landPurchaseCount = LandParcel.Current.PurchaseCount,
```

In `BuildController.TryRestorePendingTower`, after wallet restore:

```csharp
LandParcel.RestoreFromSave(
    pending.landPresent,
    pending.landMinX,
    pending.landMaxX,
    pending.landPurchaseCount);
RefreshOwnedLandVisuals();
```

`ApplyCleanNewGameTower` already resets to starter from Task 1.

- [ ] **Step 4: Run test to verify it passes**

Run: `unity command run_tests --mode editor --filter LandParcelSaveTests --project-path . --timeout 180`

Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Core/LandParcel.cs Assets/Scripts/Persistence/SaveContracts.cs Assets/Scripts/Persistence/TowerSnapshotMapper.cs Assets/Scripts/Build/BuildController.cs Assets/Tests/EditMode/LandParcelSaveTests.cs Assets/Tests/EditMode/LandParcelSaveTests.cs.meta
git commit -m "feat: save and restore the owned land parcel"
```

---

### Task 5: Clickable signs and Buy button

**Files:**
- Modify: `Assets/Scripts/Rendering/LandEdgeMarkers.cs`
- Modify: `Assets/Scripts/Build/BuildController.cs`
- Modify: `Assets/Scripts/UI/TowerHudController.cs`
- Modify: `Assets/Tests/EditMode/LandEdgeMarkersTests.cs`

**Interfaces:**
- Consumes: `BuildController.SelectLandSide`, `TryBuySelectedLand`, `ClearLandSelection`, `HasLandSelection`, `NextLandPrice`
- Produces: `LandEdgeMarkers.RefreshPositions()`, `LandEdgeMarkers.TryHit(Vector3 world, out LandSide side)`

- [ ] **Step 1: Write the failing test**

Add to `LandEdgeMarkersTests`:

```csharp
[Test]
public void Positions_follow_parcel_after_left_buy()
{
    LandParcel.ResetToStarter();
    LandParcel.Current.ExpandLeft();
    Assert.AreEqual(new Vector3(-60.5f, 0f, 0f), LandEdgeMarkers.LeftSignPosition());
    Assert.AreEqual(new Vector3(50.5f, 0f, 0f), LandEdgeMarkers.RightSignPosition());
    LandParcel.ResetToStarter();
}

[Test]
public void TryHit_selects_left_sign_near_starter_edge()
{
    LandParcel.ResetToStarter();
    Assert.IsTrue(LandEdgeMarkers.TryHit(new Vector3(-40.5f, 0.4f, 0f), out var side));
    Assert.AreEqual(LandSide.Left, side);
}
```

`LandSide` is the top-level enum from `Assets/Scripts/Core/LandParcel.cs`.

- [ ] **Step 2: Run test to verify it fails**

Run: `unity command run_tests --mode editor --filter LandEdgeMarkersTests --project-path . --timeout 180`

Expected: FAIL, `TryHit` missing or positions still stale.

- [ ] **Step 3: Write minimal implementation**

`LeftSignPosition` / `RightSignPosition` already read `DirtBand.MinX` / `MaxX`, so they follow the parcel after Task 1.

Add:

```csharp
public void RefreshPositions()
{
    var left = transform.Find("ForSaleSignLeft");
    var right = transform.Find("ForSaleSignRight");
    if (left != null) left.position = LeftSignPosition();
    if (right != null) right.position = RightSignPosition();
}

public static bool TryHit(Vector3 world, out LandSide side)
{
    side = LandSide.Left;
    if (Near(world, LeftSignPosition()))
    {
        side = LandSide.Left;
        return true;
    }

    if (Near(world, RightSignPosition()))
    {
        side = LandSide.Right;
        return true;
    }

    return false;
}

static bool Near(Vector3 world, Vector3 sign) =>
    Mathf.Abs(world.x - sign.x) <= 0.75f && world.y >= -0.25f && world.y <= 2.5f;
```

In `BuildController.Update`, handle Escape: if `Input.GetKeyDown(KeyCode.Escape)` then `ClearLandSelection()`.

In `HandleClicks`, before tool placement:

```csharp
var world = worldCamera.ScreenToWorldPoint(Input.mousePosition);
if (LandEdgeMarkers.TryHit(world, out var hitSide))
{
    if (SelectedLandSide == hitSide)
        TryBuySelectedLand();
    else
        SelectLandSide(hitSide);
    return;
}

if (HasLandSelection)
{
    ClearLandSelection();
    return;
}
```

Camera drag must not clear selection: only clear on `GetMouseButtonDown(0)` with no sign hit. `HandleClicks` already runs on mouse down.

`SetTool`, `SetRoomType`, `SelectTool`, `SelectLobbyTool`, `SelectScaffoldTool`, and bulldoze selection call `ClearLandSelection()`.

In `TowerHudController`, after the help label, if `build.HasLandSelection`:

```csharp
if (GUI.Button(new Rect(cx, cy + helpHeight + 8f, 80f, row), "Buy"))
    build.TryBuySelectedLand();
```

Shift the cell readout down when the Buy button is visible so they do not overlap.

`RefreshOwnedLandVisuals` calls `GetComponent<LandEdgeMarkers>()?.RefreshPositions()`.

- [ ] **Step 4: Run tests to verify they pass**

Run:

```
unity command run_tests --mode editor --filter LandEdgeMarkersTests --project-path . --timeout 180
unity command run_tests --mode editor --filter LandPurchaseBuildTests --project-path . --timeout 180
```

Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Rendering/LandEdgeMarkers.cs Assets/Scripts/Build/BuildController.cs Assets/Scripts/UI/TowerHudController.cs Assets/Tests/EditMode/LandEdgeMarkersTests.cs
git commit -m "feat: select and buy land from the For Sale signs"
```

---

### Task 6: Play Mode verification

**Files:**
- None required unless a Play Mode bug appears
- Screenshots: `Assets/Screenshots/land-purchase-starter.png`, `Assets/Screenshots/land-purchase-after-buy.png`

**Interfaces:**
- Consumes: finished Tasks 1–5

- [ ] **Step 1: Confirm the editor is free**

Run: `unity command editor_status --project-path .`

Expected: one editor ready. Do not start a second Unity.

- [ ] **Step 2: Enter Play Mode on TowerSandbox and capture starter signs**

Open `Assets/Scenes/TowerSandbox.unity` if needed. Start Play Mode. Confirm signs sit near `x = -40` and `x = 50`, and dirt does not continue to `-80` / `100`.

Capture Game View to `Assets/Screenshots/land-purchase-starter.png`.

- [ ] **Step 3: Select, buy, and capture the grown parcel**

Click the right For Sale sign. Confirm help shows `$100,000` on Normal. Click **Buy** or the same sign again. Confirm cash drops by `$100,000`, dirt reaches `x = 70`, and the right sign moves to `70.5`.

Capture `Assets/Screenshots/land-purchase-after-buy.png`.

- [ ] **Step 4: Confirm the lobby gate**

With the lobby tool, try to extend past owned land. Confirm the ghost is invalid and help reads `Buy the adjacent land first.`

- [ ] **Step 5: Stop Play Mode**

Leave the editor idle. Do not commit screenshots unless asked.

---

## Self-review notes

- Spec starter bounds, 20-cell buys, price ladder, difficulty, two-click buy, lobby gate, save fields, and tests each have a task.
- Camera fallback `-80` / `100` stays unchanged.
- Task 3 charges land with `BuildEconomy.TrySpendCharged` after `LandPurchaseEconomy.ChargedPrice`.
- `LandSide` is declared once in `LandParcel.cs`.
