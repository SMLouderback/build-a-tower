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
