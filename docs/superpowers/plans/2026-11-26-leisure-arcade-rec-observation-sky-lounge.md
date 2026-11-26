# Leisure Arcade / Rec / Observation / Sky Lounge Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship Arcade, Rec Room, Observation Deck, and Sky Lounge as thin Leisure traffic venues with visits, amenity relief, mild prestige marketing, and full dollhouse + menu art.

**Architecture:** Mirror existing Leisure amenities: four `RoomTypeSO` assets, `ShopVisitRules` dwell rows, `AmenitySystem` relief ids, `CrimeFloorLoads` for arcade, new `PrestigeLeisureMarketing` wired beside `AtriumMarketing` (add hotel/condo; multiply street spawn). Flat Leisure HUD. Art via `RoomDollhouseArt` + menu icon pipeline.

**Tech Stack:** Unity 6 C#, EditMode NUnit, `RoomTypeSO` YAML assets, Resources dollhouse/menu PNGs + `.bytes`.

**Spec:** `docs/superpowers/specs/2026-11-26-leisure-arcade-rec-observation-sky-lounge-design.md`

## Global Constraints

- Thin pack only — no minigames, showtimes, memberships, ops pack, or parking garage.
- Flat Leisure HUD — no new subgroups this pass.
- Observation Deck and Sky Lounge: `allowBasement = false`, `allowAboveGround = true`.
- Prestige marketing: hotel +0.03, condo +0.03, street ×1.08; boolean gate on unbroken Deck **or** Lounge; non-stacking across both types.
- Atrium marketing still applies independently (bonuses add; spawn multipliers multiply).
- Dollhouse: warm architectural cutaway; magenta `#FF00FF` is key plate only; Build-A-Tower menu icons match warm industrial aesthetic.
- Path-limit commits: do not stage unrelated dirty WIP (trophy PNGs, SDD leftovers, health WIP, etc.).
- Prefer `git commit --only` / named paths; do not kill an open Unity Editor.

## File map

| File | Role |
|------|------|
| `Assets/Resources/Rooms/LeisureArcade.asset` (+ Rec/Observation/SkyLounge) | Catalog blueprints |
| `Assets/Scripts/UI/TowerHudController.cs` | Flat Leisure `Resources.Load` buttons |
| `Assets/Scripts/Economy/ShopVisitRules.cs` | Dwell ranges |
| `Assets/Scripts/Economy/AmenitySystem.cs` | `ReliefForId` rows |
| `Assets/Scripts/Economy/CrimeFloorLoads.cs` | Arcade ×1.1 |
| `Assets/Scripts/Economy/PrestigeLeisureMarketing.cs` | New marketing helper |
| `Assets/Scripts/Agents/AgentSystem.cs` | Wire prestige beside atrium |
| `Assets/Scripts/Rendering/RoomDollhouseArt.cs` | Leaf maps |
| `Assets/Resources/Art/Dollhouse/*` | Dollhouse plates |
| `Assets/Resources/Art/Menu/*` | Square menu icons |
| `Assets/Tests/EditMode/LeisureCatalogTests.cs` | Extend catalog asserts |
| `Assets/Tests/EditMode/LeisureVisitRulesTests.cs` | Dwell asserts |
| `Assets/Tests/EditMode/LeisureArtTests.cs` | Art leaf asserts |
| `Assets/Tests/EditMode/LeisureHudCatalogTests.cs` | HUD load if present |
| `Assets/Tests/EditMode/AmenitySystemTests.cs` (or leisure amenity tests) | Relief values |
| `Assets/Tests/EditMode/PrestigeLeisureMarketingTests.cs` | New marketing tests |

---

### Task 1: Catalog assets + catalog tests

**Files:**
- Create: `Assets/Resources/Rooms/LeisureArcade.asset`, `LeisureRecRoom.asset`, `LeisureObservation.asset`, `LeisureSkyLounge.asset` (+ `.meta`)
- Modify: `Assets/Tests/EditMode/LeisureCatalogTests.cs`
- Modify: `Assets/Scripts/UI/TowerHudController.cs` (Leisure button loads only)

**Spec table (author exactly):**

| Asset | id | display | size | cost | baseIncome | maxOccupants | stars | hours (min) | noise | street | basement |
|-------|-----|---------|------|------|------------|--------------|-------|-------------|-------|--------|----------|
| LeisureArcade | leisure_arcade | Arcade | 6×1 | 165000 | 30 | 10 | 2 | 600–1320 | 0.65 | 1.25 | 1 |
| LeisureRecRoom | leisure_rec_room | Rec Room | 6×1 | 140000 | 25 | 8 | 2 | 480–1320 | 0.50 | 1.0 | 1 |
| LeisureObservation | leisure_observation | Observation Deck | 10×2 | 480000 | 70 | 16 | 4 | 540–1380 | 0.25 | 1.5 | 0 |
| LeisureSkyLounge | leisure_sky_lounge | Sky Lounge | 8×1 | 520000 | 85 | 12 | 5 | 960–120 (wrap 16:00–02:00) | 0.35 | 1.35 | 0 |

Mirror `LeisureBowling.asset` YAML: `category: 4`, `incomeModel: 4`, `buildFamily: 7`, `buildSubgroup: 0`, script guid `00fe1abdabb23524093ed643f4aca030`. Match existing overnight hour wrap pattern from Nightclub/Casino if hours cross midnight.

- [ ] **Step 1: Extend failing catalog tests** for the four assets (id, size, stars, basement flags, TrafficVariable, Leisure family, costs/slots/pay).
- [ ] **Step 2: Run EditMode filter `LeisureCatalogTests` — expect fail (missing assets).**
- [ ] **Step 3: Create four RoomTypeSO assets from bowling/theater templates; set fields per table.**
- [ ] **Step 4: Add four `TryAddRoomButton` / `Resources.Load` lines in `TowerHudController` Leisure block after Cathedral/Atrium.**
- [ ] **Step 5: Re-run `LeisureCatalogTests` (+ HUD catalog test if it enumerates leisure loads) — expect pass.**
- [ ] **Step 6: Commit named paths only**

```bash
git commit --only ... -m "feat(leisure): add arcade/rec/observation/sky lounge catalog"
```

---

### Task 2: Visits, amenity relief, crime load

**Files:**
- Modify: `Assets/Scripts/Economy/ShopVisitRules.cs`
- Modify: `Assets/Scripts/Economy/AmenitySystem.cs`
- Modify: `Assets/Scripts/Economy/CrimeFloorLoads.cs`
- Modify: `Assets/Tests/EditMode/LeisureVisitRulesTests.cs`
- Modify: amenity / crime tests as used by existing leisure (extend or add asserts)

**Dwell:** arcade 25–45; rec 30–50; observation 40–70; sky_lounge 45–75.  
**Relief:** arcade 2; rec 3; observation 4; sky_lounge 4.  
**Crime:** arcade ×1.1 only.

- [ ] **Step 1: Failing tests** for dwell, relief, crime multiplier.
- [ ] **Step 2: Run — expect fail.**
- [ ] **Step 3: Implement id branches (same `StartsWith` style as existing leisure).**
- [ ] **Step 4: Run — expect pass.**
- [ ] **Step 5: Commit**

```bash
git commit --only ... -m "feat(leisure): visit dwell, amenity relief, arcade crime load"
```

---

### Task 3: PrestigeLeisureMarketing + AgentSystem wire

**Files:**
- Create: `Assets/Scripts/Economy/PrestigeLeisureMarketing.cs` (+ `.meta`)
- Create: `Assets/Tests/EditMode/PrestigeLeisureMarketingTests.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Agents/AgentSystem.cs` (three atrium call sites)

**API (mirror `AtriumMarketing`):**

```csharp
public static class PrestigeLeisureMarketing
{
    public const float HotelFillBonus = 0.03f;
    public const float CondoDemandBonus = 0.03f;
    public const float StreetSpawnMultiplier = 1.08f;
    public static bool HasPrestigeVenue(TowerGrid grid);
    public static float HotelFillBonusFor(TowerGrid grid);
    public static float CondoDemandBonusFor(TowerGrid grid);
    public static float StreetSpawnMultiplierFor(TowerGrid grid);
}
```

Ids: `leisure_observation`, `leisure_sky_lounge`. Skip broken. Non-stack boolean.

Wire:
- Hotel fill: `... + AtriumMarketing.HotelFillBonusFor(grid) + PrestigeLeisureMarketing.HotelFillBonusFor(grid)`
- Condo: `... + AtriumMarketing.CondoDemandBonusFor(grid) + PrestigeLeisureMarketing.CondoDemandBonusFor(grid)`
- Street: multiply atrium factor × prestige factor (order does not matter).

- [ ] **Step 1: Failing marketing tests** (none / deck / lounge / both / broken / stack-equal).
- [ ] **Step 2: Run — expect fail.**
- [ ] **Step 3: Implement helper + wire AgentSystem.**
- [ ] **Step 4: Run marketing + related agent tests — expect pass.**
- [ ] **Step 5: Commit**

```bash
git commit --only ... -m "feat(leisure): prestige deck/lounge marketing"
```

---

### Task 4: Dollhouse + menu art

**Files:**
- Create: dollhouse `arcade_6x1`, `rec_room_6x1`, `observation_10x2`, `sky_lounge_8x1` (+ face variants if pipeline requires L/R/ext/int like peers)
- Create: menu `leisure_arcade`, `leisure_rec_room`, `leisure_observation`, `leisure_sky_lounge`
- Modify: `Assets/Scripts/Rendering/RoomDollhouseArt.cs`
- Modify: `Assets/Tests/EditMode/LeisureArtTests.cs` / `RoomDollhouseArtTests.cs` as appropriate
- Menu icon registration path used by other leisure icons (`MenuIconArt` or Resources convention)

Follow existing leisure art authoring (magenta key → crop; warm industrial/architectural). Observation 10×2 must match catalog aspect.

- [ ] **Step 1: Failing art mapping tests** for the four leaves / menu ids.
- [ ] **Step 2: Run — expect fail.**
- [ ] **Step 3: Author art + map leaves + ensure menu icons load.**
- [ ] **Step 4: Run art tests — expect pass.**
- [ ] **Step 5: Commit**

```bash
git commit --only ... -m "art(leisure): arcade/rec/observation/sky lounge dollhouse and menu icons"
```

---

### Task 5: Regression + Play smoke notes

**Files:** tests only / optional short plan checklist update

- [ ] **Step 1: Run EditMode filters** covering Leisure catalog, visits, amenity, prestige marketing, art, and atrium marketing (ensure spawn multiply still sane).
- [ ] **Step 2: Fix any regressions path-limited to this pack.**
- [ ] **Step 3: Manual smoke** (if Editor free): place four rooms; basement reject Deck/Lounge; visits fire; one Deck then add Lounge → marketing unchanged.
- [ ] **Step 4: Commit only if fixes landed; otherwise note clean.**

```bash
git commit --only ... -m "test(leisure): pack regression green"
```

---

## Execution

Use **Subagent-Driven Development** for Tasks 1–5 in order. After the pack is green, stop for ops pack brainstorming unless the user asks to continue into parking.
