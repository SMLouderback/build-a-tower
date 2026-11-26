# Ops Medical / Daycare / Fire Station Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship Medical Center, Daycare, and Fire Station as thin Utility ops rooms with illness decay, condo demand + amenity relief, crime baseline decay, and full dollhouse + menu art.

**Architecture:** Three `RoomTypeSO` assets under Utility subgroups. Extend `HealthSystem` decay for medical floors; new `DaycareMarketing` beside atrium/prestige condo demand; `AmenitySystem` daycare condo-only relief; `CrimeSystem` / sim tick fire-station baseline decay. Art via `RoomDollhouseArt` + menu icon pipeline. Clinic unchanged.

**Tech Stack:** Unity 6 C#, EditMode NUnit, `RoomTypeSO` YAML assets, Resources dollhouse/menu PNGs + `.bytes`.

**Spec:** `docs/superpowers/specs/2026-11-26-ops-medical-daycare-fire-design.md`

## Global Constraints

- Thin pack only — no ambulance/firetruck/daycare staff agents, no fire risk events, no parking garage, no cleanliness–disease metric expansion.
- Existing `service_clinic` behavior unchanged; Medical Center is additive stronger care.
- Medical Center: `allowBasement = false`, `allowAboveGround = true`, size 10×2.
- Daycare marketing: condo demand +0.04; boolean gate; non-stacking across multiple daycares.
- Fire Station: `FireStationBaselineDecayPerMinute = 0.15` per unbroken station; no staffing gate; stations stack linearly.
- Dollhouse: warm architectural/industrial Utility cutaway; magenta `#FF00FF` is key plate only; not toy pink.
- Path-limit commits: named paths / `git commit --only`; do not kill an open Unity Editor.

## File map

| File | Role |
|------|------|
| `Assets/Resources/Rooms/ServiceDaycare.asset` (+ FireStation / MedicalCenter) | Catalog blueprints |
| `Assets/Scripts/Data/RoomTypeSO.cs` | Subgroup fallbacks |
| `Assets/Scripts/UI/TowerHudController.cs` | Utility `Resources.Load` buttons |
| `Assets/Scripts/Economy/HealthSystem.cs` | Medical decay constants + `workingMedicalFloors` |
| `Assets/Scripts/Simulation/TowerSimulation.cs` | Collect medical floors; pass to health tick; fire station count into crime tick |
| `Assets/Scripts/Agents/AgentSystem.cs` | Medical Center as doctor care site (clinic-equivalent) |
| `Assets/Scripts/Economy/DaycareMarketing.cs` | New condo demand helper |
| `Assets/Scripts/Economy/AmenitySystem.cs` | Daycare relief + condo-only eligibility |
| `Assets/Scripts/Economy/CrimeSystem.cs` | Optional: accept fireStationCount in Tick **or** fold into baseline from sim |
| `Assets/Scripts/Rendering/RoomDollhouseArt.cs` | Leaf maps |
| `Assets/Resources/Art/Dollhouse/*` | Dollhouse plates |
| `Assets/Resources/Art/Menu/*` | Square menu icons |
| `Assets/Tests/EditMode/OpsCatalogTests.cs` | New catalog asserts |
| `Assets/Tests/EditMode/OpsHealthFireDaycareTests.cs` | Hook asserts |
| `Assets/Tests/EditMode/OpsArtTests.cs` | Art leaf asserts |
| Extend: `BuildCatalogUtilitySubgroupTests.cs`, `AmenitySystemTests` / condo demand sites | Subgroup + wires |

---

### Task 1: Catalog assets + HUD + subgroup fallbacks

**Files:**
- Create: `Assets/Resources/Rooms/ServiceDaycare.asset`, `ServiceFireStation.asset`, `ServiceMedicalCenter.asset` (+ `.meta`)
- Modify: `Assets/Scripts/Data/RoomTypeSO.cs`
- Modify: `Assets/Scripts/UI/TowerHudController.cs`
- Create: `Assets/Tests/EditMode/OpsCatalogTests.cs`
- Modify: `Assets/Tests/EditMode/BuildCatalogUtilitySubgroupTests.cs` (optional coverage)

**Spec table (author exactly):**

| Asset | id | display | size | cost | stars | noise | subgroup enum | basement | above |
|-------|-----|---------|------|------|-------|-------|---------------|----------|-------|
| ServiceDaycare | service_daycare | Daycare | 6×1 | 95000 | 2 | 0.25 | HealthSanitation (3) | 1 | 1 |
| ServiceFireStation | service_fire_station | Fire Station | 8×1 | 180000 | 3 | 0.40 | Services (6) | 1 | 1 |
| ServiceMedicalCenter | service_medical_center | Medical Center | 10×2 | 320000 | 4 | 0.20 | HealthSanitation (3) | 0 | 1 |

Mirror `ServiceClinic.asset` / `ServiceMail.asset` YAML: `category: 7`, `incomeModel: 0`, `buildFamily: 5`, script guid `00fe1abdabb23524093ed643f4aca030`.

- [ ] **Step 1: Write failing `OpsCatalogTests`** — load three assets; assert id, size, cost, stars, family Utility, income None, medical basement false / others true; ResolvedBuildSubgroup HealthSanitation / Services / HealthSanitation.
- [ ] **Step 2: Run EditMode filter `OpsCatalogTests` — expect fail.**
- [ ] **Step 3: Create three RoomTypeSO assets; set fields per table.**
- [ ] **Step 4: Extend `ResolvedBuildSubgroup` fallbacks** — `service_daycare` / `service_medical_center` → HealthSanitation; `service_fire_station` → Services.
- [ ] **Step 5: Add three `TryAddRoomButton` loads** near Clinic / Security in `TowerHudController` Utility block.
- [ ] **Step 6: Re-run `OpsCatalogTests` (+ subgroup tests if extended) — expect pass.**
- [ ] **Step 7: Commit named paths only**

```bash
git commit --only ... -m "feat(ops): add daycare/fire/medical center catalog"
```

---

### Task 2: Medical health decay + doctor care site

**Files:**
- Modify: `Assets/Scripts/Economy/HealthSystem.cs`
- Modify: `Assets/Scripts/Simulation/TowerSimulation.cs`
- Modify: `Assets/Scripts/Agents/AgentSystem.cs` (ClinicId care-site queries → also Medical)
- Create/extend: `Assets/Tests/EditMode/OpsHealthFireDaycareTests.cs` (medical section)

**Constants (exact):**

```text
MedicalBaselinePerMinute  = 0.08f
MedicalProximityPerMinute = 0.35f
MedicalProximityFloors    = 12
MedicalCenterId           = "service_medical_center"
```

- [ ] **Step 1: Write failing tests** — floor near medical decays faster than natural; medical + clinic both contribute; broken medical ignored; proximity uses Origin.y of 10×2 room.
- [ ] **Step 2: Run medical filter — expect fail.**
- [ ] **Step 3: Extend `HealthSystem.Tick` / `DecayPerFloor` with `workingMedicalFloors` list applying medical constants (additive with clinic list).**
- [ ] **Step 4: In `TowerSimulation` health gather loop, add unbroken powered `service_medical_center` Origin.y to medical list; pass into Tick.**
- [ ] **Step 5: Treat Medical Center as clinic-equivalent for doctor spawn/care-site** (`AgentSystem` staffing loop that keys off ClinicId).
- [ ] **Step 6: Re-run medical tests — expect pass.**
- [ ] **Step 7: Commit**

```bash
git commit --only ... -m "feat(ops): medical center illness decay and care sites"
```

---

### Task 3: Daycare marketing + amenity relief + fire crime decay

**Files:**
- Create: `Assets/Scripts/Economy/DaycareMarketing.cs`
- Modify: `Assets/Scripts/Economy/AmenitySystem.cs`
- Modify: `Assets/Scripts/Agents/AgentSystem.cs` (condo demand wire)
- Modify: `Assets/Scripts/Economy/CrimeSystem.cs` and/or `TowerSimulation.cs` crime tick
- Extend: `OpsHealthFireDaycareTests.cs`

**Constants (exact):**

```text
DaycareMarketing.CondoDemandBonus = 0.04f
AmenitySystem daycare ReliefForId = 2f
FireStationBaselineDecayPerMinute = 0.15f
FireStationId = "service_fire_station"
DaycareId = "service_daycare"
```

- [ ] **Step 1: Write failing tests** — HasDaycare / CondoDemandBonusFor non-stack; amenity relief 2 condo-only (hotel/office get 0 from daycare alone); fire station adds 0.15/min baseline decay per unbroken station; broken station ignored.
- [ ] **Step 2: Run tests — expect fail.**
- [ ] **Step 3: Implement `DaycareMarketing`; wire condo demand beside atrium/prestige.**
- [ ] **Step 4: `ReliefForId` + `IsEligibleReliefAmenity` condo-only branch for `service_daycare`.**
- [ ] **Step 5: Crime tick — count unbroken fire stations; add `count * 0.15 * dt` into baseline decay (extend `CrimeSystem.Tick` with `fireStationCount` param **or** multiply into existing baseline from sim).**
- [ ] **Step 6: Re-run tests — expect pass.**
- [ ] **Step 7: Commit**

```bash
git commit --only ... -m "feat(ops): daycare demand/relief and fire station crime decay"
```

---

### Task 4: Dollhouse + menu art

**Files:**
- Modify: `Assets/Scripts/Rendering/RoomDollhouseArt.cs`
- Create: `Assets/Resources/Art/Dollhouse/daycare_6x1.*`, `fire_station_8x1.*`, `medical_center_10x2.*`
- Create: `Assets/Resources/Art/Menu/service_daycare.*`, `service_fire_station.*`, `service_medical_center.*`
- Create: `Assets/Tests/EditMode/OpsArtTests.cs`

Mirror leisure/utility art pipeline (PNG + `.bytes` if that is the project convention; match existing clinic/mail leaves).

- [ ] **Step 1: Write failing `OpsArtTests`** — leaf map for three ids; Resources load dollhouse + menu.
- [ ] **Step 2: Run — expect fail.**
- [ ] **Step 3: Map ids in `RoomDollhouseArt`; generate/place plates + square menu icons (warm industrial; fire muted red not toy pink; magenta key plate only).**
- [ ] **Step 4: Re-run — expect pass.**
- [ ] **Step 5: Commit**

```bash
git commit --only ... -m "feat(ops): daycare/fire/medical dollhouse and menu art"
```

---

### Task 5: Regression pass

- [ ] **Step 1: Run EditMode filters** `OpsCatalogTests|OpsHealthFireDaycareTests|OpsArtTests|BuildCatalogUtilitySubgroupTests|AmenitySystem` (and Health/Crime related if named) — all green.
- [ ] **Step 2: Manual smoke if Editor free** — place three rooms; medical basement reject; daycare condo demand; fire crime drop; art visible.
- [ ] **Step 3: Final named commit only if stray fixes remain; otherwise done.**

---

## Execution note

After plan commit, execute via **Subagent-Driven Development** immediately (user rule). Do not ask Inline vs SDD.
