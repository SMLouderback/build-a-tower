# P1 Remaining Closeout Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Close the remaining Build-A-Tower four-bucket audit P1 gaps that are in scope now: wire `SyncRateLimiter`, expose `TowerBulkOps` in the live HUD, and unify build chrome so the UITK tier dock is part of the Build panel flow—not a disconnected second UI.

**Architecture:** Keep existing APIs (`SyncRateLimiter`, `TowerBulkOps`, `ClassTierBuildDock`). Replace ad-hoc sync backoff inside `SyncCoordinator` with the limiter. Add a small IMGUI Ops strip on the Build dock that calls bulk ops. Anchor/sync the tier dock to the Build dock rect and build-mode lifecycle.

**Tech Stack:** Unity 6000 C#, IMGUI HUD, UITK `ClassTierBuildDock`, NUnit EditMode.

## Global Constraints

- Do **not** git commit unless the user explicitly asks (Escape user rule overrides implementer commit steps).
- Magenta `#FF00FF` is key plate only.
- Above-ground parking and vehicle agents are **out of scope** for this plan (user priority: below numeric rebalance / demand graphs / visual polish).
- Prefer smallest wiring that makes tests prove production use; no speculative refactors.
- Run focused EditMode filters via Unity 6000.4.7f1 batchmode; wait for `Temp\UnityLockfile` clear.

---

## Task 1: Wire SyncRateLimiter into SyncCoordinator

**Files:**
- Modify: `Assets/Scripts/Persistence/SyncCoordinator.cs`
- Modify: `Assets/Tests/EditMode/SyncCoordinatorTests.cs`
- Modify if needed: `Assets/Tests/EditMode/PowerUserAndHardeningTests.cs` (keep limiter unit tests green)

- [x] **Step 1–5:** Done — limiter owned by coordinator; tests green; `ResetRateLimit` added.

---

## Task 2: Expose TowerBulkOps in the HUD

**Files:**
- Modify: `Assets/Scripts/UI/TowerHudController.cs`
- Create/Modify: `Assets/Tests/EditMode/TowerBulkOpsHudTests.cs` (pure logic helpers OK if HUD is hard to test)
- Prefer extracting a small static helper e.g. `TowerBulkOpsHudActions` if OnGUI is too thick for unit tests

- [x] **Step 1–5:** Done — Ops strip + `TowerBulkOpsHudActions` + tests.

---

## Task 3: Unify Build HUD chrome (tier dock)

**Files:**
- Modify: `Assets/Scripts/UI/TowerHudController.cs`
- Modify: `Assets/Scripts/UI/ClassTierBuildDock.cs` as needed for positioning API
- Modify/Create: `Assets/Tests/EditMode/UxPolishP1Tests.cs` (layout helper tests)

- [x] **Step 1–5:** Done — `BuildChromeLayout` + dock sync; selection rebuild gated.

---

## Task 4: QA EditMode smoke for P1 closeout

- [x] **Step 1:** Smoke filter **26/26 passed** (`TestResults/p1-closeout-smoke.xml`)
- [x] **Step 2:** `TASK_BOARD.md` updated
- [x] **Step 3:** No commit

## Deferred (explicitly not this plan)

- Above-ground parking garage
- Vehicle agents (garbage/mail/ambulance/fire truck)
