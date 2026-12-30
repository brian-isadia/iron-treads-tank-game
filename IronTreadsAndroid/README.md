# Iron Treads — Native Android (Kotlin + Gradle)

A self-contained, 60 FPS hardware-accelerated 2.5D top-down tactical tank game for Android implementing all 5 phases of the war-game architecture with zero third-party runtime dependencies.

## Features
- **2.5D Top-Down Extruded Visuals**: Cast directional shadows, extruded Wooden Crates / Sandbags / Brick Walls across 4 damage stages, sloped tank hulls, rotating turrets with cannon barrel recoil, tracers, sparks, fireballs, and fading dirt tread tracks.
- **Dual-Stick Multi-Touch Controls**: Left virtual joystick drives & turns the hull with weighty tread inertia; Right virtual joystick aims the independent turret (plus outer-edge auto-fire & dedicated `FIRE` button with circular reload ring and `AP / HE` shell switch).
- **Ballistics & Armor Angling**: Swept OBB collision, dot-product incidence angle, sloped effective armor thickness, Front/Side/Rear zones, $\ge 65^\circ$ AP auto-ricochet spark bounce (0 damage), and HE radial splash (`2.25x` vs destructible cover).
- **4-State Tactical Enemy AI + Fog of War**: `Patrol` (A* obstacle-aware grid routing), `Alert/Investigate` (gunfire & explosion hearing), `Engage` (~32° diamond hull angling + quadratic moving-target shot leading), `Retreat/Take Cover` (<25% HP), plus 10 Hz raycasted Fog of War sight cone & unseen-gunshot radar pings.
- **Command Garage & 3 Escalating Skirmish Missions**: *Outpost Crossroads* (3 enemies), *Brickyard Ambush* (5 enemies), *Iron Citadel* (7 enemies), persistent JSON War Bond progression across 4 upgrade tracks (Engine Speed, Turret Traverse, Reload Time, Hull Armor), 3 camos, and starting shell loadout.
- **Procedural War Audio & 60 FPS Telemetry**: Real-time PCM software mixer with speed/torque-modulated diesel engine idle loop, AP/HE blasts, metallic ricochet clanks, distance low-pass muffled explosions, trauma camera shake, and live FPS/frame-time/pool/heap telemetry.

## Build & Install

```bash
# Run unit tests
gradle --no-daemon testDebugUnitTest

# Build signed release APK
gradle --no-daemon assembleRelease

# Install on Android device via ADB
adb install -r app/build/outputs/apk/release/app-release.apk
```
