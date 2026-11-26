# Task 2 Report: Visits, amenity relief, crime load

**Status:** DONE
**Date:** 2026-11-26

## Scope

Implemented the leisure pack visit, amenity, and crime rule wiring only:

- Dwell ranges:
  - `leisure_arcade`: 25-45
  - `leisure_rec`: 30-50
  - `leisure_observation`: 40-70
  - `leisure_sky_lounge`: 45-75
- Amenity relief:
  - `leisure_arcade`: 2
  - `leisure_rec`: 3
  - `leisure_observation`: 4
  - `leisure_sky_lounge`: 4
- Crime visitor weight:
  - `leisure_arcade`: 1.1
  - `leisure_rec`, `leisure_observation`, and `leisure_sky_lounge` remain at baseline 1.0.

No `PrestigeLeisureMarketing` or art work was added.

## TDD Evidence

Red run:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.4.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "c:\OldPC\Importaint Docs\Work\Steve\Escape\Build-A-Tower" -runTests -testPlatform EditMode -testFilter "LeisureVisitRulesTests|AmenitySystemTests|CrimeFloorLoadsTests" -testResults ".superpowers\sdd\task-2-red.xml" -logFile ".superpowers\sdd\task-2-red.log"
```

Result: 25 focused tests run, 18 passed, 7 failed as expected for missing new dwell, relief, and arcade crime values.

Green run:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.4.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "c:\OldPC\Importaint Docs\Work\Steve\Escape\Build-A-Tower" -runTests -testPlatform EditMode -testFilter "LeisureVisitRulesTests|AmenitySystemTests|CrimeFloorLoadsTests" -testResults ".superpowers\sdd\task-2-green.xml" -logFile ".superpowers\sdd\task-2-green.log"
```

Result: 25 focused tests run, 25 passed, 0 failed.

## Files Changed

- `Assets/Scripts/Economy/ShopVisitRules.cs`
- `Assets/Scripts/Economy/AmenitySystem.cs`
- `Assets/Scripts/Economy/CrimeFloorLoads.cs`
- `Assets/Tests/EditMode/LeisureVisitRulesTests.cs`
- `Assets/Tests/EditMode/AmenitySystemTests.cs`
- `Assets/Tests/EditMode/CrimeFloorLoadsTests.cs`
- `.superpowers/sdd/task-2-report.md`

## Concerns

- The working tree contains many unrelated pre-existing modifications and untracked files. The commit was path-limited to this task's files.
