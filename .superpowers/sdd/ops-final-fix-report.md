# Ops Final Fix Report

## Medical Center Staffing Fix

- Red check: `BuildATower.Tests.OpsHealthFireDaycareTests|BuildATower.Tests.HealthHudTests` failed 3 expected cases before production changes:
  - `Medical_center_is_staffed_service_and_auto_hires_one_doctor`: Medical Center was not a staffed service room.
  - `Medical_center_staff_accrues_doctor_wages`: Medical Center staff wages were 0 instead of doctor wages.
  - `StaffLabel_uses_doctors_for_clinic`: Medical Center label rendered `Staff` instead of `Doctors`.
- Green check: `BuildATower.Tests.OpsHealthFireDaycareTests|BuildATower.Tests.HealthHudTests` passed 16/16 after the fix.
- Ops regression: `BuildATower.Tests.Ops` passed 22/22.
