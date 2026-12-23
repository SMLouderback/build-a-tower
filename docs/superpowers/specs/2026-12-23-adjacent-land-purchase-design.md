# Build-A-Tower — Adjacent Land Purchase

**Date:** 2026-12-23  
**Status:** Approved design, ready to implement  
**Depends on:** `DirtBand`, `LandEdgeMarkers`, `TilemapTowerView.PaintStarterGuides`, `BuildController` lobby/place gates, `TowerGrid` lobby `MinX`/`MaxX`, `DifficultyProfile.EffectiveBuildCost`, `TowerSnapshotV1`  
**Engine target:** Unity 6, desktop first  
**Out of scope:** Selling land; a max parcel cap; preview ghost of the next strip; old wide-tower save migration; camera pan limits; new sign art

## 1. Goals

Make the For Sale signs buy the next adjacent land section, grow the owned dirt parcel, and stop the tower from building past owned land.

### Success criteria

1. A new tower owns **x = −40…50**. For Sale signs sit at those edges.
2. The first click on a sign selects that side and shows the next section price. A second click on the same sign, or **Buy**, spends cash and adds **20** cells on that side.
3. Left and right buys share one purchase count. Normal first price is **$100,000**, then **50%** more each later buy, then difficulty scaling.
4. Lobby, lobby extend, rooms, scaffolding, stairs, elevators, and ramps may occupy only owned X.
5. Dirt, basement restore, metro tunnel span, and sign positions follow the live owned span.
6. Save and load restore owned `MinX`, `MaxX`, and purchase count. Missing land fields start at **−40…50** with count **0**.

## 2. Locked decisions

| Decision | Choice |
|---|---|
| Ownership | One live span plus one shared purchase count |
| Starter parcel | `MinX = -40`, `MaxX = 50` |
| Buy size | 20 cells on the clicked side |
| First Normal price | `$100,000` |
| Later price | Each later buy costs 50% more than the previous buy |
| Difficulty | `DifficultyProfile.EffectiveBuildCost` on the nominal land price |
| Buy confirm | First click selects and shows price; second click or Buy commits |
| Build gate | Owned X only |
| Save migration | None. Missing land fields use the starter parcel |
| Signs | Existing For Sale art; signs move with the parcel |

## 3. Owned land

`LandParcel` owns `MinX`, `MaxX`, and `PurchaseCount`.

- New tower: `MinX = -40`, `MaxX = 50`, `PurchaseCount = 0`.
- Left buy: `MinX -= 20`, then `PurchaseCount += 1`.
- Right buy: `MaxX += 20`, then `PurchaseCount += 1`.
- A cell is owned when `x >= MinX && x <= MaxX`. Depth stays **10**. Crown and fill paint stay the current dirt tiles.

`DirtBand.MinX` / `MaxX` read the live parcel. `DirtBand.Contains`, `ShouldRestore`, starter dirt paint, metro `WorldSpan`, and `LandEdgeMarkers` positions all use those live edges.

Lobby `TowerGrid.MinX` / `MaxX` stay the lobby footprint. They are a separate span. Lobby place and lobby extend must stay inside the land parcel. Rooms and other placement stay inside lobby X as they do today, so the lobby gate is what keeps the tower on owned land.

If a placement or lobby extend would leave owned X, it fails and help text reads `Buy the adjacent land first.`

## 4. Price

Nominal price for the next buy, using the current purchase count `n`:

`nominal = Round(100000 * 1.5^n)` with midpoint rounding away from zero.

Charged price:

`DifficultyProfile.EffectiveBuildCost(nominal)`

| Difficulty | First charged price (`n = 0`) |
|---|---|
| Sandbox | `$0` |
| Easy | `$75,000` |
| Normal | `$100,000` |
| Hard | `$125,000` |
| Extreme | `$150,000` |

Normal ladder: `$100,000`, `$150,000`, `$225,000`, `$337,500`.

Land price is computed in the economy path. The wallet is charged only on a successful buy. If the wallet cannot cover the charged price, cash, parcel, signs, and purchase count stay unchanged, and help text reads `Not enough cash to buy this land.`

Lobby extend still charges lobby cells after the land under that extend is already owned.

## 5. Buy interaction

`LandEdgeMarkers` signs become clickable.

1. First click on the left or right sign selects that side.
2. Help text shows the charged price for the next section.
3. A **Buy** button appears beside the bottom HUD help text while a sign is selected.
4. Second click on the same sign, or **Buy**, attempts the purchase.
5. Clicking the other sign switches selection and shows the same next price.
6. A click on empty ground, choosing a build tool, or pressing Escape clears the selection and buys nothing. Camera drag does not count as that click.

A successful buy clears the selection, paints the new dirt strip, moves that side’s sign to the new edge, refreshes the metro span, and leaves the next click ready to show the new higher price.

## 6. Save and load

`TowerSnapshotV1` stores:

- `landPresent` (bool)
- `landMinX`
- `landMaxX`
- `landPurchaseCount`

Capture writes the live parcel. Restore uses those fields when `landPresent` is true and `landMinX <= landMaxX`. Otherwise restore the starter parcel and count **0**.

This slice does not widen a loaded tower to cover rooms already built outside **−40…50**. Testing has no player saves that need that migration.

## 7. Architecture

| Unit | Role |
|---|---|
| `LandParcel` | Live `MinX` / `MaxX` / `PurchaseCount`; left/right expand |
| `LandPurchaseEconomy` | Nominal ladder and charged price |
| `DirtBand` | Depth, color, crown/fill; X edges from the live parcel |
| `LandEdgeMarkers` | Sign spawn, move, and click hit |
| `BuildController` | Select/buy, placement gate, dirt/sign/metro refresh, help text |
| `TowerHudController` | Buy button while a sign is selected |
| `TowerSnapshotMapper` / save contracts | Persist and restore the parcel |

## 8. Tests

Edit Mode:

- Starter bounds `−40…50`, count `0`
- Left buy and right buy each add 20 cells and increment the shared count
- Nominal and charged prices for Normal and the five difficulties, including Sandbox `$0`
- Failed buy when cash is short leaves parcel and wallet unchanged
- Lobby place and lobby extend reject X outside owned land
- `DirtBand.Contains` follows the live parcel after a buy
- Save capture/restore of parcel fields; missing fields restore the starter parcel

Play Mode:

- Signs sit at starter edges
- Select-then-buy grows dirt and moves the sign
- Lobby cannot extend onto unbought land

Existing tests that assume dirt edges `−80` / `100` update to the starter parcel or the live parcel.

## 9. Implementation notes

- Keep lobby guide paint at `−5…40`. Only the dirt parcel shrinks.
- Do not start a second Unity editor.
- Combined `|` Unity test filters match 0 tests; run one class filter at a time.
- Do not revert unrelated dirty dollhouse, HUD cash, menu icons, or TilemapTowerView work.
