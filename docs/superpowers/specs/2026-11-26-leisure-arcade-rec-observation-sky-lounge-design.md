# Build-A-Tower — Leisure Pack (Arcade, Rec Room, Observation Deck, Sky Lounge)

**Date:** 2026-11-26  
**Status:** Approved (brainstorming)  
**Depends on:** Leisure family + `AmenitySystem`, traffic-venue visits (`ShopVisitRules` / `IncomeModel.TrafficVariable`), `AtriumMarketing` wire sites, dollhouse + menu art pipeline  
**Engine target:** Unity (2D Tilemap), desktop/Editor-first  
**Parent roadmap:** Leisure amenities/attractions → **this pack** → ops/services pack → above-ground parking garage  
**Backlog (not this pass):** Leisure HUD subgroups; ops (medical / daycare / fire); garbage-truck agents; parking garage; arcade/bowling minigames; showtimes / memberships

## 1. Goals

Ship four thin Leisure traffic venues — **Arcade**, **Rec Room**, **Observation Deck**, **Sky Lounge** — with full dollhouse + square menu art, visit spend, amenity stress relief, and a mild non-stacking prestige marketing nudge for Deck/Lounge.

### Success criteria

In Play Mode a player can:

1. Place all four from Build → **Leisure** (flat list) when star gates allow.
2. See agents visit all four (path → dwell → spend → midnight credit).
3. See hotel guests / condo residents get once-per-day stress relief from the strongest in-range amenity (existing ±2 floors / ≤12 cells; office workers remain excluded from Leisure relief, same as Gym/Spa).
4. With ≥1 unbroken Observation Deck **or** Sky Lounge, receive a mild tower marketing bump; a second prestige room does **not** increase the bump.
5. See full dollhouse overlays and square menu icons for all four.
6. EditMode tests cover catalog, dwell, relief, prestige marketing non-stack, and art mapping.

## 2. Product decisions (locked)

| Decision | Choice |
|----------|--------|
| Scope | Arcade, Rec Room, Observation Deck, Sky Lounge only |
| Depth | Thin — mirror Gym / Bowling / Casino (Approach 1) |
| HUD | Flat Leisure list (subgroups may revisit later) |
| Income | All four `IncomeModel.TrafficVariable` |
| Art | Full dollhouse + menu icons this pass |
| Prestige marketing | Deck **or** Lounge gate; weaker than Atrium; non-stacking across both types |
| Out of scope | Minigames, showtimes, memberships, ops pack, parking garage, atrium pathing changes |

## 3. Catalog

All four use `buildFamily = Leisure`, `category = Commercial`, `IncomeModel.TrafficVariable`. `baseIncome` = pay cap per visit.

| id | Display | ★ | Size | Slots | Pay cap | Build cost | Noise | Street wt | Hours | Relief | Zone | Notes |
|----|---------|---|------|------:|--------:|----------:|------:|----------:|-------|-------:|------|-------|
| `leisure_arcade` | Arcade | 2 | 6×1 | 10 | $30 | $165,000 | 0.65 | 1.25 | 10:00–22:00 | 2 | Above + basement | Busy visitor crime load **×1.1** |
| `leisure_rec_room` | Rec Room | 2 | 6×1 | 8 | $25 | $140,000 | 0.50 | 1.0 | 08:00–22:00 | 3 | Above + basement | Condo/hotel-friendly |
| `leisure_observation` | Observation Deck | 4 | 10×2 | 16 | $70 | $480,000 | 0.25 | 1.5 | 09:00–23:00 | 4 | **Above only** | Prestige marketing |
| `leisure_sky_lounge` | Sky Lounge | 5 | 8×1 | 12 | $85 | $520,000 | 0.35 | 1.35 | 16:00–02:00 | 4 | **Above only** | Prestige marketing |

### Dwell minutes (`ShopVisitRules`)

| id | Dwell (min) |
|----|-------------|
| `leisure_arcade` | 25–45 |
| `leisure_rec_room` | 30–50 |
| `leisure_observation` | 40–70 |
| `leisure_sky_lounge` | 45–75 |

### Asset files

Create under `Assets/Resources/Rooms/`:

- `LeisureArcade.asset`
- `LeisureRecRoom.asset`
- `LeisureObservation.asset`
- `LeisureSkyLounge.asset`

Wire into `TowerHudController` Leisure button list. Extend leisure catalog / amenity / visit tests for the new assets.

**Star ladder (unlock feel):** Arcade / Rec (2) → Observation (4) → Sky Lounge (5). No new star promotion criteria.

**Multi-floor:** Observation Deck is 10×2 — one `RoomInstance`; visits enter at `Origin` (bottom-left); upper floor visual/capacity/crime load only (same as theater / pool).

**Broken rooms:** skip visits, amenity relief, and prestige marketing eligibility.

## 4. Architecture

| Piece | Change |
|-------|--------|
| **RoomTypeSO** | Four new assets; Deck/Lounge `allowBasement = false`, `allowAboveGround = true` |
| **TowerHudController** | Four `Resources.Load` entries in flat Leisure list |
| **ShopVisitRules** | Dwell ranges for the four ids |
| **AmenitySystem.ReliefForId** | Arcade 2, Rec 3, Observation 4, Sky Lounge 4 |
| **CrimeFloorLoads** | Arcade ×1.1; others default |
| **PrestigeLeisureMarketing** (new) | `HasPrestigeVenue(grid)` if unbroken Deck or Lounge → hotel fill +0.03, condo demand +0.03, street spawn ×1.08 |
| **AgentSystem / fill / spawn** | Add prestige bonuses beside existing `AtriumMarketing` sites: hotel/condo **add**; street spawn **multiply** with atrium factor |
| **RoomDollhouseArt** | Map ids → dollhouse leaves |
| **Menu icons** | Square leisure menu art via existing pipeline |
| **Power** | Existing Leisure shed band |
| **Snapshot** | No new fields |

### PrestigeLeisureMarketing

```text
HasPrestigeVenue(grid) := any unbroken room with id leisure_observation or leisure_sky_lounge
HotelFillBonusFor     := Has ? 0.03 : 0
CondoDemandBonusFor   := Has ? 0.03 : 0
StreetSpawnMultiplierFor := Has ? 1.08 : 1
```

Boolean gate: one Deck, one Lounge, or both → same bonuses (non-stacking). Does not replace Atrium; both can apply.

## 5. Art

Warm architectural / industrial dollhouse; magenta `#FF00FF` is key plate only, not scene color.

| Room | Dollhouse leaf | Menu icon leaf |
|------|----------------|----------------|
| Arcade | `arcade_6x1` | `leisure_arcade` |
| Rec Room | `rec_room_6x1` | `leisure_rec_room` |
| Observation Deck | `observation_10x2` | `leisure_observation` |
| Sky Lounge | `sky_lounge_8x1` | `leisure_sky_lounge` |

Paths follow existing `Assets/Resources/Art/Dollhouse/` and `Assets/Resources/Art/Menu/` conventions (PNG + `.bytes` as used by current leisure rooms).

## 6. Out of scope

- Leisure Entertainment / Prestige HUD subgroups
- Ops pack (medical, daycare, fire station, truck agents)
- Above-ground parking garage
- Arcade / bowling / casino minigames
- Showtimes, memberships, staffing wages for these rooms
- Changes to atrium pathing / transfer floors

## 7. Verification

### Manual

1. Place Arcade and Rec in basement and above; place Deck and Lounge above only (basement ghost reject).
2. Open Leisure strip — four new buttons with icons; star gates hide/lock as expected.
3. Agents visit all four; selection HUD shows visits/earnings.
4. Place one Deck → marketing present; add Lounge → values unchanged; demolish both → marketing gone.
5. Dollhouse faces read at catalog sizes; menu icons are square and readable.

### EditMode

- Catalog: id, size, stars, cost, slots, zone flags, income model.
- Dwell ranges for each id.
- `AmenitySystem.ReliefForId` values.
- `PrestigeLeisureMarketing` non-stack (Deck only, Lounge only, both, broken excluded).
- `RoomDollhouseArt` leaf mapping for all four ids.
- Crime load ×1.1 for arcade only.

## 8. Follow-ups

- Ops / services pack next (medical / daycare / fire — thin first).
- Above-ground parking garage after leisure + ops packs.
- Optional later: Leisure subgroups (Entertainment / Prestige).
