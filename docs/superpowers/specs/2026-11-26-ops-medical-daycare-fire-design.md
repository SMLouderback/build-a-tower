# Build-A-Tower — Ops Pack (Medical Center, Daycare, Fire Station)

**Date:** 2026-11-26  
**Status:** Approved (user: proceed with recommendations, no verification gate)  
**Depends on:** Utility family + subgroups; existing `service_clinic` / `HealthSystem`; `CrimeSystem` / security; `AmenitySystem`; dollhouse + menu art pipeline  
**Engine target:** Unity (2D Tilemap), desktop/Editor-first  
**Parent roadmap:** Leisure pack (done) → **this ops pack** → above-ground parking garage  
**Backlog (not this pass):** Ambulance / firetruck agents; cleanliness–disease metric expansion; pest control; parking garage; fire risk events

## 1. Goals

Ship three thin Utility ops rooms — **Medical Center**, **Daycare**, **Fire Station** — with full dollhouse + square menu art and light simulation hooks. Existing **Clinic** stays unchanged as the ★2 neighborhood care room.

### Success criteria

In Play Mode a player can:

1. Place all three from Build → **Utility** (HealthSanitation / Services subgroups) when star gates allow.
2. See Medical Center strengthen illness decay (tower baseline + proximity, stronger than Clinic).
3. See Daycare give a mild non-stacking condo demand bump and once-per-day condo resident stress relief in amenity range.
4. See Fire Station reduce crime via a fixed station baseline decay (no firetruck agents, no staffing gate this pass).
5. See full dollhouse overlays and square menu icons for all three.
6. EditMode tests cover catalog, health/daycare/fire hooks, and art mapping.

## 2. Product decisions (locked)

| Decision | Choice |
|----------|--------|
| Scope | Medical Center, Daycare, Fire Station only (Clinic unchanged) |
| Depth | Thin — catalog + art + light hooks (Approach 1) |
| Family / HUD | Existing `BuildFamily.Utility`; Medical + Daycare → `HealthSanitation`; Fire → `Services` |
| Income | `IncomeModel.None` — no visit spend |
| Art | Full dollhouse + menu icons this pass (warm industrial Utility cutaway) |
| Agents | Out of scope — no ambulance, firetruck, or daycare staff agents |
| Vehicle access | None this pass (firetruck bay later) |
| Stars | Daycare 2★ → Fire 3★ → Medical Center 4★ — no new promotion criteria |
| Out of scope | Parking garage; disease cleanliness metric; pest control; truck agents |

## 3. Catalog

All three: `buildFamily = Utility`, `category = Service`, `incomeModel = None`, `baseIncome = 0`.

| id | Display | ★ | Size | Build $ | Noise | Subgroup | Zone | Notes |
|----|---------|---|------|--------:|------:|----------|------|-------|
| `service_daycare` | Daycare | 2 | 6×1 | 95,000 | 0.25 | HealthSanitation | Above + basement | Condo demand + amenity relief |
| `service_fire_station` | Fire Station | 3 | 8×1 | 180,000 | 0.40 | Services | Above + basement | Crime baseline decay |
| `service_medical_center` | Medical Center | 4 | 10×2 | 320,000 | 0.20 | HealthSanitation | **Above only** | Stronger illness decay |

**Shared**

- Placeholder colors: muted clinical teal / warm concrete Utility variants.
- Broken rooms: skip all light hooks.
- Multi-floor: Medical Center is 10×2 — one `RoomInstance`; effects use `Origin.y` (bottom floor) as the medical floor for proximity.
- Star ladder: Daycare (2) → Fire Station (3) → Medical Center (4).

### Asset files

Create under `Assets/Resources/Rooms/`:

- `ServiceDaycare.asset`
- `ServiceFireStation.asset`
- `ServiceMedicalCenter.asset`

Wire into Utility HUD via existing subgroup strip. Extend `RoomTypeSO.ResolvedBuildSubgroup` fallbacks for the three ids. Extend catalog / health / crime / amenity / art tests.

## 4. Architecture

| Piece | Change |
|-------|--------|
| **RoomTypeSO** | Three new assets; Medical `allowBasement = false` |
| **ResolvedBuildSubgroup** | daycare + medical → HealthSanitation; fire → Services |
| **TowerHudController** | Ensure Utility strip loads the three (Resources + tests) |
| **HealthSystem** | Medical Center floors: stronger baseline + wider proximity than Clinic |
| **TowerSimulation** | Collect unbroken medical center floors into health tick (alongside clinics) |
| **DaycareMarketing** (new) | Non-stacking condo demand +0.04 when ≥1 unbroken Daycare |
| **AmenitySystem** | Daycare relief **2** (condo residents only in daily relief path — same range ±2 / ≤12) |
| **CrimeSystem / sim tick** | Each unbroken Fire Station adds fixed baseline crime decay |
| **RoomDollhouseArt** | Map ids → dollhouse leaves |
| **Menu icons** | Square Utility menu art |
| **Snapshot** | No new fields |

### 4.1 Medical Center (`HealthSystem`)

Clinic rates stay as today (`ClinicBaselinePerMinute` 0.04, `ClinicProximityPerMinute` 0.20, `ClinicProximityFloors` 8).

Add medical-center constants (applied **in addition** when a floor is near a medical center; clinics and medical centers both contribute when both present):

```text
MedicalBaselinePerMinute   := 0.08
MedicalProximityPerMinute  := 0.35
MedicalProximityFloors     := 12
```

`DecayPerFloor` accepts a second list `workingMedicalFloors` (or a combined care-floor API). Unbroken Medical Center origins feed that list. Medical Center does **not** replace Clinic; neighborhood clinics remain useful on lower stars.

Doctor / sick-room visit path: Medical Center floors count as clinic-equivalent care sites for existing doctor dispatch (same as `service_clinic` in care-site queries).

### 4.2 Daycare

**DaycareMarketing** (mirror PrestigeLeisureMarketing shape):

```text
HasDaycare(grid) := any unbroken room with id service_daycare
CondoDemandBonusFor := Has ? 0.04 : 0
```

Wire beside atrium / prestige condo demand sites (additive). Non-stacking across multiple daycares.

**AmenitySystem:** `ReliefForId("service_daycare") = 2`. Daily relief: condo residents only (hotel guests / office workers do not get daycare relief). Strongest-in-range competition with other amenities still applies for condo residents.

### 4.3 Fire Station

Thin crime hook — no staffing, no patrol agents:

```text
FireStationBaselineDecayPerMinute := 0.15
```

Each unbroken Fire Station contributes `+FireStationBaselineDecayPerMinute` to tower crime decay each tick (same spirit as security baseline staff decay, but fixed per station). Apply to each floor that currently has crime (same floor loop as security baseline). Multiple stations stack linearly this pass (cap not required for thin pack; revisit in rebalance).

## 5. Art, HUD, audio

### 5.1 Dollhouse

| Room id | Resource leaf | Brief |
|---------|---------------|-------|
| `service_daycare` | `daycare_6x1` | Play mats, low tables, cubbies; warm wood/concrete |
| `service_fire_station` | `fire_station_8x1` | Apparatus bay hint, gear lockers, pole/stairs; industrial red muted (not toy pink) |
| `service_medical_center` | `medical_center_10x2` | Reception, exam wing, waiting; clinical teal + warm concrete |

Shared: side cutaway; dark structural frame; warm industrial Utility materials; magenta key plate only; no painted-in agents. Review order: Daycare → Fire Station → Medical Center.

### 5.2 Menu / HUD

- Square `Art/Menu/{id}` icons; English tooltips secondary.
- Utility → HealthSanitation lists Daycare + Medical Center (with Clinic); Services lists Fire Station (with Security / Maintenance / …).

### 5.3 Audio

- `SoundProfileMap` → existing Utility / Service profile. No new WAVs required.

## 6. Out of scope

- Ambulance, firetruck, daycare staff agents  
- Fire risk / disaster events  
- Cleanliness / disease metric from Metro appendix  
- Pest control  
- Above-ground parking garage  
- New star promotion criteria  
- Vehicle-access gates for Fire Station  

## 7. Spec self-review

- No TBDs on sizes / stars / costs / hook constants.  
- Clinic explicitly unchanged; Medical is additive stronger care.  
- Daycare demand vs relief separated (marketing boolean + amenity relief).  
- Fire decay is station-presence only — no agent staffing confusion with Security.  
- Scope stays catalog + art + light hooks — no logistics / disaster sim.
