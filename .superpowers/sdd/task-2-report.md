# Task 2 Report: Medical Health Decay + Doctor Care Site

## Status

Implemented.

## Scope Completed

- Added Medical Center health decay constants:
  - `MedicalBaselinePerMinute = 0.08f`
  - `MedicalProximityPerMinute = 0.35f`
  - `MedicalProximityFloors = 12`
- Extended `HealthSystem.Tick` with optional `workingMedicalFloors`, preserving existing clinic behavior and existing call compatibility.
- Made clinic and medical center decay additive through shared care-site decay logic.
- Updated `TowerSimulation.TickHealth` to collect unbroken powered `service_medical_center` rooms using `Origin.y`.
- Added `AgentSystem.MedicalCenterId` and treated medical centers as doctor staff homes/care sites alongside clinics.
- Added `Assets/Tests/EditMode/OpsHealthFireDaycareTests.cs` with medical-center TDD coverage.

## TDD Evidence

Red:

- Command: `Unity.exe -batchmode -nographics -projectPath ... -runTests -testPlatform EditMode -testFilter OpsHealthFireDaycareTests -testResults TestResults\ops-task2-red.xml -logFile TestResults\ops-task2-red.log`
- Expected failure observed: compile failed because `HealthSystem.Tick` did not yet support `workingMedicalFloors`.

Green:

- Command: `Unity.exe -batchmode -nographics -projectPath ... -runTests -testPlatform EditMode -testFilter OpsHealthFireDaycareTests -testResults TestResults\ops-task2.xml -logFile TestResults\ops-task2.log`
- Result: 5/5 passed.

## Tests Added

- Medical center floors decay faster than natural decay.
- Clinic and medical center decay contributions stack.
- Tower health tick uses Medical Center `Origin.y` for 10x2 proximity.
- Broken or unpowered Medical Centers are ignored.
- Medical Center staffed workers spawn doctors and do not count toward population.

## Commit

- `feat(ops): medical center illness decay and care sites`

## Concerns

- The workspace had unrelated dirty WIP in `HealthSystem.cs`, `AgentSystem.cs`, and many other files before this task. The task commit was staged carefully to include only task-specific hunks and files.
