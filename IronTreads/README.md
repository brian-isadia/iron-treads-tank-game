# Iron Treads — 2.5D Top-Down Tactical Tank Game (Unity 6 / Android)

A complete 5-phase Unity 6 (C#) tactical tank warfare project targeting Android with decoupled Hull/Turret physics, sloped armor angling & ricochet ballistics, destructible cover, 4-state tactical FSM AI with shot-leading, Fog of War line-of-sight spotting, a 3-mission Garage upgrade campaign, procedural audio & VFX juice, and mobile 60 FPS optimization.

---

## Quickstart in Unity 6

1. Open **Unity Hub** and add the folder `IronTreads/` using **Unity 6 LTS (`6000.0.40f1` or newer)** with the **Android Build Support** module (NDK + SDK + OpenJDK).
2. Wait for Unity to import packages (`URP`, `Input System`, `AI Navigation`, `UGUI`, `Test Framework`) and compile cleanly.
3. From the top menu bar, click:
   - **`Iron Treads > 1. Build All Assets, Prefabs & Scenes`**
   This automatically configures Tags/Layers/Physics, generates the 512×512 `WarAtlas.png`, GPU-instanced URP materials, 6 procedural `.wav` battlefield audio clips, all ScriptableObjects, tank/cover/VFX prefabs, **4 playable scenes** (`MainMenu_Garage` + 3 skirmish missions), and bakes all **NavMeshSurfaces**.
4. Press **Play** to enter the **Command Garage** (`MainMenu_Garage`) or open any mission scene directly (`Mission01_Outpost`, `Mission02_Brickyard`, `Mission03_Citadel`).

### Android Build & Device Profiling
1. Click **`Iron Treads > 2. Apply Android Production Settings`** (sets IL2CPP, ARM64, Vulkan + OpenGLES3, Landscape orientation, Min SDK 26 / Target Auto, Medium stripping, `vSyncCount = 0`).
2. Click **`Iron Treads > 3. Build Android APK`** to output `Builds/Android/IronTreads.apk`.
3. Install on a mid-range Android test device via `adb install -r Builds/Android/IronTreads.apk` and monitor live FPS / frame time / pool counts via the top-right `PerformanceOverlay`.

---

## Controls

| Action | Android Touch | Desktop Playtest |
| :--- | :--- | :--- |
| **Hull Drive & Turn** | Left Virtual Joystick | `W A S D` |
| **Turret Aim** | Right Virtual Joystick | Mouse Cursor / Arrow Keys |
| **Fire Cannon** | Hold `FIRE` button or push Right Stick past edge threshold | Left Click / `Space` |
| **Switch Shell (`AP` / `HE`)** | Tap `AP / HE` button | `Q` or `Tab` |
| **Pause** | Tap `PAUSE` button | `Esc` |

---

## Architecture

- **`Assets/Scripts/Core/` (`IronTreads.Core`)** — Pure C# 9.0 simulation library with zero `UnityEngine` dependencies:
  - `Float3`: vector & planar rotation math
  - `ArmorBallisticsCalculator` & `BallisticsLeadSolver`: dot-product incidence angle, sloped armor thickness, auto-ricochet reflection ($\ge 65^\circ$), Front/Side/Rear armor zones, HE splash falloff (`2.2x` vs cover), moving-target quadratic intercept solver
  - `DestructibleHealthModel`: deterministic `Intact -> Damaged -> Critical -> Destroyed` transitions
  - `TankAiStateMachine`: 4-state FSM (`Patrol`, `AlertInvestigate`, `Engage` with 32° diamond hull angling & shot-leading, `RetreatTakeCover` below 25% HP)
  - `VisibilityEvaluator`: Fog of War LoS, 1.5s spotted-memory decay, unseen gunshot radar ping
  - `TankStatsCalculator`, `ProgressionSaveData`, `MissionObjectiveTracker`: 5-tier Garage upgrades & 3-mission economy
- **`Assets/Scripts/Runtime/` (`IronTreads.Runtime`)** — Unity 6 MonoBehaviours, ScriptableObjects, zero-GC `ObjectPool<T>` managers, dual-stick Input System routing, `NavMeshAgent` + carving `NavMeshObstacle`, 2.5D camera rig, GPU-instanced fading tread tracks, pooled VFX, distance-muffled audio, HUD/Garage UI, and 60 FPS mobile bootstrap.
- **`Assets/Scripts/Editor/` (`IronTreads.Editor`)** — `ProceduralAssetSynthesizer`, `TankGameProjectSetup`, and `AndroidBuildConfigurator`.
- **`Assets/Tests/EditMode/`** — NUnit tests runnable in Unity Test Runner.
- **`Tools/`** — Standalone `.NET 10` verification harnesses (`CoreTestRunner` + `UnityCompileCheck`).

---

## Automated Verification (Outside Unity Editor)

```bash
# Run all IronTreads.Core unit tests
dotnet run --project Tools/CoreTestRunner/IronTreads.Core.TestRunner.csproj

# Verify C# 9.0 compilation (warnings-as-errors) across Core, Runtime, and Editor scripts
dotnet build Tools/UnityCompileCheck/UnityCompileCheck.csproj
```
