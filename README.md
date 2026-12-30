# Iron Treads — 2.5D Top-Down Tactical Tank Game for Android

A 5-phase war-inspired 2.5D top-down tactical tank game featuring decoupled Hull/Turret physics, sloped armor angling & AP ricochets, HE radial splash & destructible cover, 4-state tactical FSM enemy AI with moving-target shot leading, raycasted Fog of War, a Command Garage with 4 upgrade tracks across 3 escalating skirmish missions, procedural layered war audio, and 60 FPS Android optimization.

## Download & Install on Android

- **Direct APK Download (85 KB)**: [IronTreads-release.apk](https://github.com/brian-isadia/iron-treads-tank-game/raw/v1.0.0/releases/IronTreads-release.apk)
- **Release Notes**: [v1.0.0 GitHub Release](https://github.com/brian-isadia/iron-treads-tank-game/releases/tag/v1.0.0)

Install on any Android 8.0+ (API 26–35) device (enable "Install unknown apps" for your browser if prompted).

- **Package**: `com.irontreads.tankwarfare` (`v1.0.0`)
- **Orientation**: Landscape fullscreen (`sensorLandscape`)
- **Controls**:
  - **Left Stick**: Drive & turn hull with weighty tread inertia
  - **Right Stick**: Independently aim turret (push past outer ring for edge auto-fire)
  - **FIRE / AP-HE Buttons**: Hold to fire continuously on reload; tap `AP / HE` to toggle Armor-Piercing vs High-Explosive splash shells

## Repository Structure

| Folder | Stack | Purpose |
| :--- | :--- | :--- |
| `IronTreadsAndroid/` | Native Android (Kotlin + Gradle 8.8, API 26–35) | Full 5-phase game compiled into `IronTreads-release.apk` (8/8 JUnit tests passing) |
| `IronTreads/` | Unity 6 LTS (`6000.0+`, C# 9.0, URP) | Full 5-phase Unity 6 project with one-click Editor asset/prefab/scene/NavMesh builder and `.NET` core test suite (15/15 passing) |
