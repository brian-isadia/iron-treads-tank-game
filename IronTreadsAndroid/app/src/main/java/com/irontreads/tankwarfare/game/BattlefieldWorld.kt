package com.irontreads.tankwarfare.game

import com.irontreads.tankwarfare.core.ArmorBallistics
import com.irontreads.tankwarfare.core.ArmorProfile
import com.irontreads.tankwarfare.core.ArmorZone
import com.irontreads.tankwarfare.core.DestructibleModel
import com.irontreads.tankwarfare.core.FogOfWarTracker
import com.irontreads.tankwarfare.core.Geometry2D
import com.irontreads.tankwarfare.core.GridPathfinder
import com.irontreads.tankwarfare.core.ImpactKind
import com.irontreads.tankwarfare.core.MissionSummary
import com.irontreads.tankwarfare.core.PlayerProfile
import com.irontreads.tankwarfare.core.ProgressionCalculator
import com.irontreads.tankwarfare.core.ShellKind
import com.irontreads.tankwarfare.core.ShellSpec
import com.irontreads.tankwarfare.core.TankAiFsm
import com.irontreads.tankwarfare.core.TankAiPerception
import com.irontreads.tankwarfare.core.Vec2
import com.irontreads.tankwarfare.core.VisibilityState
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt
import kotlin.math.sin
import kotlin.random.Random

/**
 * Full 60 Hz battlefield simulation handling decoupled tank physics, pooled AP/HE ballistics & ricochets,
 * destructible cover + dynamic A* grid updates, 4-state tactical FSM AI, raycasted Fog of War,
 * trauma camera shake, and fading tread marks.
 */
class BattlefieldWorld(
    val mission: MissionSpec,
    profile: PlayerProfile,
    private val audioListener: BattlefieldAudioListener?
) {
    val arenaHalfW: Float = mission.arenaWidth * 0.5f
    val arenaHalfH: Float = mission.arenaHeight * 0.5f
    val pathfinder = GridPathfinder(mission.arenaWidth, mission.arenaHeight, cellSize = 2.0f)

    val player: TankEntity
    val enemies = mutableListOf<TankEntity>()
    val covers = mutableListOf<CoverObstacle>()

    // Zero-GC object pools
    val projectiles = Array(64) { ProjectileSlot() }
    val particles = Array(180) { ParticleSlot() }
    val treadMarks = Array(260) { TreadMarkSlot() }
    val callouts = Array(24) { CalloutSlot() }
    val soundPings = Array(12) { SoundPingSlot() }

    private var nextTreadSlot = 0
    private var nextParticleSlot = 0
    private var nextCalloutSlot = 0
    private var nextPingSlot = 0

    // Fog of War live sightline polygon (48 radial rays clipped against cover)
    val visionRayCount = 48
    val visionPolyX = FloatArray(visionRayCount)
    val visionPolyY = FloatArray(visionRayCount)
    val playerSightRange = 30f
    private var fowTimer = 0f

    // Camera follow & trauma shake
    var cameraPos: Vec2 = mission.playerSpawn
        private set
    var cameraShakeOffset: Vec2 = Vec2.ZERO
        private set
    private var cameraTrauma = 0f
    private var simTime = 0f

    // Mission progression state
    var enemiesDestroyed = 0
        private set
    val totalEnemies: Int = mission.enemies.size
    var missionSummary: MissionSummary? = null
        private set
    var isPaused: Boolean = false

    // Reusable intact cover center buffer (zero GC per AI tick)
    private val coverCenterBuffer = ArrayList<Vec2>(32)

    val activeProjectileCount: Int
        get() {
            var c = 0
            for (p in projectiles) if (p.active) c++
            return c
        }

    val activeTreadCount: Int
        get() {
            var c = 0
            for (t in treadMarks) if (t.active) c++
            return c
        }

    init {
        val stats = ProgressionCalculator.computeEffectiveStats(profile)
        val camo = ProgressionCalculator.camoThemes[profile.camoIndex.coerceIn(0, ProgressionCalculator.camoThemes.lastIndex)]
        val northAngle = (-PI * 0.5).toFloat()

        player = TankEntity(
            id = 0,
            isPlayer = true,
            enemyClass = null,
            pos = mission.playerSpawn,
            hullAngleRad = northAngle,
            turretAngleRad = northAngle,
            maxHealth = stats.maxHealth,
            frontArmorMm = stats.frontArmorMm,
            maxSpeed = stats.maxSpeed,
            accelForce = stats.accelForce,
            hullTurnRateRad = stats.hullTurnRateRad,
            turretTraverseRad = stats.turretTraverseRad,
            reloadSeconds = stats.reloadSeconds,
            hullColor = camo.hullColor,
            turretColor = camo.turretColor,
            scale = 1.0f
        ).apply {
            activeShell = profile.startingShell
        }

        for (cb in mission.covers) {
            covers.add(CoverObstacle(cb.x, cb.y, cb.halfW, cb.halfH, DestructibleModel(cb.kind)))
        }
        rebuildPathfinderGrid()

        val southAngle = (PI * 0.5).toFloat()
        mission.enemies.forEachIndexed { idx, bp ->
            val cls = bp.enemyClass
            enemies.add(
                TankEntity(
                    id = idx + 1,
                    isPlayer = false,
                    enemyClass = cls,
                    pos = bp.spawn,
                    hullAngleRad = southAngle,
                    turretAngleRad = southAngle,
                    maxHealth = cls.maxHp,
                    frontArmorMm = cls.frontArmorMm,
                    maxSpeed = cls.maxSpeed,
                    accelForce = cls.accelForce,
                    hullTurnRateRad = cls.hullTurnRateRad,
                    turretTraverseRad = cls.turretTraverseRad,
                    reloadSeconds = cls.reloadSeconds,
                    hullColor = cls.hullColor,
                    turretColor = cls.turretColor,
                    scale = cls.scale,
                    fsm = TankAiFsm(cls.toAiConfig(), bp.waypoints),
                    fowTracker = FogOfWarTracker(memoryDurationSec = 1.5f, soundPingDurationSec = 1.3f)
                )
            )
        }

        rebuildVisionPolygon()
    }

    fun togglePlayerShell() {
        player.activeShell = if (player.activeShell == ShellKind.ARMOR_PIERCING) {
            ShellKind.HIGH_EXPLOSIVE
        } else {
            ShellKind.ARMOR_PIERCING
        }
    }

    fun step(dt: Float, moveStick: Vec2, aimStick: Vec2, fireHeld: Boolean) {
        if (isPaused || missionSummary != null) return
        val clampedDt = dt.coerceIn(0.001f, 0.05f)
        simTime += clampedDt

        // 1. Player tank controls & physics
        if (player.isAlive) {
            updateTankMotor(player, moveStick, holdAngleForward = null, dt = clampedDt)
            if (aimStick.sqrMagnitude > 0.02f) {
                val targetAngle = Vec2.toAngleRad(aimStick)
                player.turretAngleRad = Vec2.moveTowardsAngleRad(
                    player.turretAngleRad,
                    targetAngle,
                    player.turretTraverseRad * clampedDt
                )
            }
            if (fireHeld && player.reloadTimer <= 0f) {
                fireTankCannon(player)
            }
        }
        tickTankAux(player, clampedDt)

        // 2. Enemy AI & physics
        for (enemy in enemies) {
            if (enemy.isAlive) {
                updateEnemyAiAndMotor(enemy, clampedDt)
            }
            tickTankAux(enemy, clampedDt)
        }

        // 3. Tank-to-tank & tank-to-cover solid collisions
        resolveAllTankCollisions()

        // 4. Pooled projectile flight, swept OBB armor angling, ricochets, & HE splash
        updateProjectiles(clampedDt)

        // 5. Fog of War 10 Hz raycast spotting & vision cone
        fowTimer -= clampedDt
        if (fowTimer <= 0f) {
            fowTimer = 0.09f
            updateFogOfWar(0.09f)
            rebuildVisionPolygon()
        }

        // 6. Pooled VFX, tread marks, callouts, radar pings, cover flash
        updateCoverFlashes(clampedDt)
        updateParticles(clampedDt)
        updateTreadMarks(clampedDt)
        updateCallouts(clampedDt)
        updateSoundPings(clampedDt)

        // 7. Smooth camera tracking + turret aim lead + trauma shake
        updateCamera(clampedDt)
    }

    private fun updateTankMotor(tank: TankEntity, moveInput: Vec2, holdAngleForward: Vec2?, dt: Float) {
        var throttle = 0f
        var turnCmd = 0f
        val fwd = tank.hullForward

        if (holdAngleForward != null && holdAngleForward.sqrMagnitude > 0.001f) {
            val signedDeg = Vec2.signedAngleDeg(fwd, holdAngleForward)
            turnCmd = (signedDeg / 28f).coerceIn(-1f, 1f)
        } else if (moveInput.sqrMagnitude > 0.01f) {
            val desired = moveInput.normalized()
            val mag = moveInput.magnitude.coerceAtMost(1f)
            val signedDeg = Vec2.signedAngleDeg(fwd, desired)

            if (abs(signedDeg) > 125f) {
                val revDeg = Vec2.signedAngleDeg(-fwd, desired)
                turnCmd = (revDeg / 38f).coerceIn(-1f, 1f)
                val align = Vec2.dot(-fwd, desired).coerceIn(0f, 1f)
                throttle = -mag * align * 0.62f
            } else {
                turnCmd = (signedDeg / 38f).coerceIn(-1f, 1f)
                val align = Vec2.dot(fwd, desired).coerceIn(0f, 1f)
                throttle = mag * (0.25f + 0.75f * align)
            }
        }

        // Weighty rotational inertia on hull
        val targetAngVel = turnCmd * tank.hullTurnRateRad
        tank.angularVel += (targetAngVel - tank.angularVel) * (7.5f * dt).coerceAtMost(1f)
        tank.hullAngleRad = Vec2.wrapAngleRad(tank.hullAngleRad + tank.angularVel * dt)

        // Forward/reverse force + steel tread lateral grip (prevents ice sliding)
        val newFwd = tank.hullForward
        val right = Vec2(-newFwd.y, newFwd.x)
        var v = tank.vel + newFwd * (throttle * tank.accelForce * dt)

        val forwardSpeed = Vec2.dot(v, newFwd)
        val lateralSpeed = Vec2.dot(v, right)

        val dampedForward = if (abs(throttle) < 0.05f) {
            forwardSpeed * (1f - (4.8f * dt).coerceAtMost(0.95f))
        } else {
            forwardSpeed * (1f - (1.8f * dt).coerceAtMost(0.5f))
        }.coerceIn(-tank.maxSpeed * 0.60f, tank.maxSpeed)

        val dampedLateral = lateralSpeed * (1f - (10.5f * dt).coerceAtMost(0.95f))
        v = newFwd * dampedForward + right * dampedLateral

        tank.vel = v
        tank.pos = tank.pos + tank.vel * dt
    }

    private fun tickTankAux(tank: TankEntity, dt: Float) {
        if (tank.reloadTimer > 0f) tank.reloadTimer = max(0f, tank.reloadTimer - dt)
        if (tank.barrelRecoil > 0f) tank.barrelRecoil = max(0f, tank.barrelRecoil - 2.8f * dt)
        if (tank.hitFlashTimer > 0f) tank.hitFlashTimer = max(0f, tank.hitFlashTimer - dt)

        // Emit left & right fading dirt tread marks while moving
        if (tank.isAlive && (tank.speedNormalized > 0.08f || tank.turnNormalized > 0.25f)) {
            if (Vec2.distance(tank.pos, tank.lastTreadPos) >= 0.78f) {
                tank.lastTreadPos = tank.pos
                val fwd = tank.hullForward
                val right = Vec2(-fwd.y, fwd.x)
                val rear = tank.pos - fwd * (0.65f * tank.scale)
                val offset = 0.88f * tank.scale
                spawnTreadMark(rear - right * offset, tank.hullAngleRad)
                spawnTreadMark(rear + right * offset, tank.hullAngleRad)
            }
        }
    }

    private fun updateEnemyAiAndMotor(enemy: TankEntity, dt: Float) {
        val fsm = enemy.fsm ?: return
        if (enemy.noiseExpiry > 0f) {
            enemy.noiseExpiry -= dt
            if (enemy.noiseExpiry <= 0f) enemy.hasRecentNoise = false
        }

        enemy.aiTimer -= dt
        var fireNow = false
        var aimPoint = enemy.pos + enemy.turretForward * 10f
        var holdHullFwd: Vec2? = null
        var moveTarget: Vec2? = null

        val hasLoS = player.isAlive && hasClearLineOfSight(enemy.pos, player.pos)

        if (enemy.aiTimer <= 0f) {
            enemy.aiTimer = 0.12f

            var retreatHidePos: Vec2? = null
            if (player.isAlive && enemy.healthRatio < 0.25f) {
                coverCenterBuffer.clear()
                for (c in covers) {
                    if (c.isAlive) coverCenterBuffer.add(c.center)
                }
                retreatHidePos = TankAiFsm.selectBestRetreatCover(enemy.pos, player.pos, coverCenterBuffer, 3.2f)
            }

            val perception = TankAiPerception(
                selfPos = enemy.pos,
                selfForward = enemy.hullForward,
                turretForward = enemy.turretForward,
                healthRatio = enemy.healthRatio,
                playerAlive = player.isAlive,
                hasLineOfSight = hasLoS,
                playerPos = player.pos,
                playerVel = player.vel,
                hasRecentNoise = enemy.hasRecentNoise,
                noisePos = enemy.recentNoisePos,
                hasIntactCover = retreatHidePos != null,
                bestCoverHidePos = retreatHidePos ?: enemy.pos
            )

            val cmd = fsm.tick(perception, 0.12f)
            enemy.hasRecentNoise = false
            enemy.aiState = cmd.state
            enemy.activeShell = cmd.recommendedShell

            aimPoint = cmd.aimWorldPoint
            fireNow = cmd.requestFire

            if (cmd.holdAndAngleHull) {
                holdHullFwd = cmd.desiredHullForward
            } else if (cmd.hasMoveDest) {
                enemy.repathTimer -= 0.12f
                if (enemy.repathTimer <= 0f) {
                    enemy.repathTimer = 0.28f
                    enemy.cachedSteerTarget = pathfinder.computeNextWaypoint(enemy.pos, cmd.moveDest)
                }
                moveTarget = enemy.cachedSteerTarget
            }
        } else {
            // Smooth between AI decision ticks
            aimPoint = if (hasLoS && player.isAlive) {
                ArmorBallistics.solveInterceptPoint(enemy.pos, player.pos, player.vel, ShellSpec.AP.muzzleSpeed)
            } else {
                enemy.pos + enemy.turretForward * 10f
            }
            if (enemy.aiState == com.irontreads.tankwarfare.core.TankAiState.ENGAGE &&
                Vec2.distance(enemy.pos, player.pos) in (enemy.enemyClass?.preferredMinRange ?: 12f)..(enemy.enemyClass?.preferredMaxRange ?: 20f)
            ) {
                holdHullFwd = fsm.computeDiamondHullForward(enemy.pos, enemy.hullForward, player.pos)
            } else if (Vec2.distance(enemy.pos, enemy.cachedSteerTarget) > 1.2f) {
                moveTarget = enemy.cachedSteerTarget
            }
        }

        // Apply motor
        if (holdHullFwd != null) {
            updateTankMotor(enemy, Vec2.ZERO, holdAngleForward = holdHullFwd, dt = dt)
        } else if (moveTarget != null) {
            val delta = moveTarget - enemy.pos
            val input = if (delta.sqrMagnitude > 0.25f) delta.normalized() else Vec2.ZERO
            updateTankMotor(enemy, input, holdAngleForward = null, dt = dt)
        } else {
            updateTankMotor(enemy, Vec2.ZERO, holdAngleForward = null, dt = dt)
        }

        // Independent enemy turret traverse & fire
        val toAim = aimPoint - enemy.pos
        if (toAim.sqrMagnitude > 0.04f) {
            val targetRad = Vec2.toAngleRad(toAim)
            enemy.turretAngleRad = Vec2.moveTowardsAngleRad(
                enemy.turretAngleRad,
                targetRad,
                enemy.turretTraverseRad * dt
            )
        }

        if (fireNow && enemy.reloadTimer <= 0f) {
            fireTankCannon(enemy)
        }
    }

    private fun fireTankCannon(tank: TankEntity) {
        val spec = if (tank.activeShell == ShellKind.HIGH_EXPLOSIVE) ShellSpec.HE else ShellSpec.AP
        val dir = tank.turretForward
        val muzzlePos = tank.pos + dir * (2.25f * tank.scale)

        val slot = projectiles.firstOrNull { !it.active } ?: return
        slot.active = true
        slot.pos = muzzlePos
        slot.prevPos = muzzlePos
        slot.vel = dir * spec.muzzleSpeed
        slot.spec = spec
        slot.fromPlayer = tank.isPlayer
        slot.shooterId = tank.id
        slot.bouncesLeft = spec.maxBounces
        slot.traveledDist = 0f
        slot.age = 0f

        tank.reloadTimer = tank.reloadSeconds
        tank.barrelRecoil = 0.42f

        // Muzzle flash sparks
        spawnBurst(muzzlePos, dir, count = 8, speed = 9f, color = 0xFFFFD54F.toInt(), size = 0.32f, life = 0.24f)
        audioListener?.onCannonFired(spec.kind, muzzlePos, tank.isPlayer)
        broadcastNoise(muzzlePos, spec.fireNoiseRadius, fromPlayer = tank.isPlayer)

        if (tank.isPlayer) {
            addCameraTrauma(if (spec.kind == ShellKind.HIGH_EXPLOSIVE) 0.34f else 0.22f)
        } else {
            // Unseen enemy firing reveals a transient radar sound ping
            tank.fowTracker?.let { tracker ->
                tracker.notifyGunshot(muzzlePos)
                if (tracker.currentState != VisibilityState.VISIBLE) {
                    spawnSoundPing(muzzlePos)
                }
            }
        }
    }

    private fun updateProjectiles(dt: Float) {
        for (p in projectiles) {
            if (!p.active) continue
            p.age += dt
            val step = p.vel * dt
            val stepLen = step.magnitude
            if (stepLen < 1e-5f || p.traveledDist >= p.spec.maxRange || p.age > 3.5f) {
                if (p.spec.kind == ShellKind.HIGH_EXPLOSIVE) {
                    detonateHeSplash(p.pos, p.spec, p.fromPlayer, directTargetTank = null, directTargetCover = null)
                }
                p.active = false
                continue
            }

            val dir = step / stepLen
            p.prevPos = p.pos

            var bestT = Float.MAX_VALUE
            var bestHitPoint = Vec2.ZERO
            var bestHitNormal = Vec2.ZERO
            var hitTank: TankEntity? = null
            var hitCover: CoverObstacle? = null

            // 1. Check Arena Perimeter Walls
            val nextPos = p.pos + step
            if (abs(nextPos.x) >= arenaHalfW - 0.6f || abs(nextPos.y) >= arenaHalfH - 0.6f) {
                bestT = stepLen * 0.9f
                bestHitPoint = Vec2(
                    nextPos.x.coerceIn(-arenaHalfW + 0.6f, arenaHalfW - 0.6f),
                    nextPos.y.coerceIn(-arenaHalfH + 0.6f, arenaHalfH - 0.6f)
                )
                bestHitNormal = when {
                    nextPos.x >= arenaHalfW - 0.6f -> Vec2(-1f, 0f)
                    nextPos.x <= -arenaHalfW + 0.6f -> Vec2(1f, 0f)
                    nextPos.y >= arenaHalfH - 0.6f -> Vec2(0f, -1f)
                    else -> Vec2(0f, 1f)
                }
            }

            // 2. Check Intact Destructible Covers
            for (c in covers) {
                if (!c.isAlive) continue
                val hit = Geometry2D.rayVsAabb(p.pos, dir, stepLen, c.x, c.y, c.halfW, c.halfH)
                if (hit != null && hit.t < bestT) {
                    bestT = hit.t
                    bestHitPoint = hit.point
                    bestHitNormal = hit.normal
                    hitCover = c
                    hitTank = null
                }
            }

            // 3. Check Live Tanks via Oriented Bounding Box (true sloped armor angles!)
            if (!p.fromPlayer && player.isAlive) {
                val hit = Geometry2D.rayVsObb(p.pos, dir, stepLen, player.pos, player.hullAngleRad, player.halfLength, player.halfWidth)
                if (hit != null && hit.t < bestT) {
                    bestT = hit.t
                    bestHitPoint = hit.point
                    bestHitNormal = hit.normal
                    hitTank = player
                    hitCover = null
                }
            } else if (p.fromPlayer) {
                for (enemy in enemies) {
                    if (!enemy.isAlive) continue
                    val hit = Geometry2D.rayVsObb(p.pos, dir, stepLen, enemy.pos, enemy.hullAngleRad, enemy.halfLength, enemy.halfWidth)
                    if (hit != null && hit.t < bestT) {
                        bestT = hit.t
                        bestHitPoint = hit.point
                        bestHitNormal = hit.normal
                        hitTank = enemy
                        hitCover = null
                    }
                }
            }

            if (bestT < Float.MAX_VALUE) {
                p.pos = bestHitPoint
                handleProjectileHit(p, bestHitPoint, bestHitNormal, hitTank, hitCover)
            } else {
                p.pos = nextPos
                p.traveledDist += stepLen
            }
        }
    }

    private fun handleProjectileHit(
        p: ProjectileSlot,
        hitPoint: Vec2,
        hitNormal: Vec2,
        hitTank: TankEntity?,
        hitCover: CoverObstacle?
    ) {
        if (hitTank != null) {
            val outcome = ArmorBallistics.evaluateTankImpact(
                incomingVelocity = p.vel,
                hitNormal = hitNormal,
                targetHullForward = hitTank.hullForward,
                targetArmor = ArmorProfile(hitTank.frontArmorMm),
                shell = p.spec
            )

            if (outcome.kind == ImpactKind.RICOCHET) {
                spawnBurst(hitPoint, outcome.reflectedVelocity.normalized(), count = 14, speed = 13f, color = 0xFFE3F2FD.toInt(), size = 0.24f, life = 0.38f)
                spawnCallout(hitPoint, "RICOCHET!", 0xFFBBDEFB.toInt())
                audioListener?.onRicochet(hitPoint)
                broadcastNoise(hitPoint, p.spec.impactNoiseRadius * 0.7f, p.fromPlayer)

                if (p.bouncesLeft > 0) {
                    p.bouncesLeft--
                    p.vel = outcome.reflectedVelocity
                    p.pos = hitPoint + hitNormal * 0.18f
                    return
                }
            } else if (outcome.finalDamage > 0f) {
                applyTankDamage(hitTank, outcome.finalDamage)
                val label = when (outcome.kind) {
                    ImpactKind.GLANCING -> "GLANCE -${outcome.finalDamage.roundToInt()}"
                    ImpactKind.SPLASH_ONLY -> "SPALL -${outcome.finalDamage.roundToInt()}"
                    else -> "-${outcome.finalDamage.roundToInt()} (${outcome.zone.label})"
                }
                val color = if (outcome.zone == ArmorZone.REAR) 0xFFFF5252.toInt() else 0xFFFFCA28.toInt()
                spawnCallout(hitPoint, label, color)
                if (hitTank.isPlayer) addCameraTrauma(0.32f)
            }
        } else if (hitCover != null) {
            val mult = if (p.spec.kind == ShellKind.HIGH_EXPLOSIVE) hitCover.model.kind.heMult else hitCover.model.kind.apMult
            damageCover(hitCover, p.spec.baseDamage * mult)
        }

        if (p.spec.kind == ShellKind.HIGH_EXPLOSIVE) {
            detonateHeSplash(hitPoint, p.spec, p.fromPlayer, hitTank, hitCover)
        } else {
            spawnBurst(hitPoint, hitNormal, count = 10, speed = 7f, color = 0xFFFF9800.toInt(), size = 0.32f, life = 0.35f)
            audioListener?.onExplosion(hitPoint, isMajor = false)
            broadcastNoise(hitPoint, p.spec.impactNoiseRadius, p.fromPlayer)
        }

        p.active = false
    }

    private fun detonateHeSplash(
        center: Vec2,
        spec: ShellSpec,
        fromPlayer: Boolean,
        directTargetTank: TankEntity?,
        directTargetCover: CoverObstacle?
    ) {
        val radius = spec.splashRadius
        if (radius > 0.1f) {
            // Splash against destructible covers (2.25x breach multiplier)
            for (c in covers) {
                if (!c.isAlive || c === directTargetCover) continue
                val closest = Vec2(
                    center.x.coerceIn(c.x - c.halfW, c.x + c.halfW),
                    center.y.coerceIn(c.y - c.halfH, c.y + c.halfH)
                )
                val dist = Vec2.distance(center, closest)
                val dmg = ArmorBallistics.computeSplashDamage(spec.baseDamage, radius, dist, isDestructibleCover = true)
                if (dmg > 0.5f) damageCover(c, dmg)
            }

            // Splash against tanks
            if (!fromPlayer && player.isAlive && player !== directTargetTank) {
                val d = (Vec2.distance(center, player.pos) - player.halfWidth).coerceAtLeast(0f)
                val dmg = ArmorBallistics.computeSplashDamage(spec.baseDamage, radius, d, isDestructibleCover = false)
                if (dmg > 1f) {
                    applyTankDamage(player, dmg)
                    spawnCallout(player.pos, "SPLASH -${dmg.roundToInt()}", 0xFFFF7043.toInt())
                    addCameraTrauma(0.28f)
                }
            }
            if (fromPlayer) {
                for (enemy in enemies) {
                    if (!enemy.isAlive || enemy === directTargetTank) continue
                    val d = (Vec2.distance(center, enemy.pos) - enemy.halfWidth).coerceAtLeast(0f)
                    val dmg = ArmorBallistics.computeSplashDamage(spec.baseDamage, radius, d, isDestructibleCover = false)
                    if (dmg > 1f) {
                        applyTankDamage(enemy, dmg)
                        spawnCallout(enemy.pos, "SPLASH -${dmg.roundToInt()}", 0xFFFF7043.toInt())
                    }
                }
            }
        }

        spawnExplosionVfx(center, big = true)
        audioListener?.onExplosion(center, isMajor = true)
        broadcastNoise(center, spec.impactNoiseRadius, fromPlayer)
        addCameraTrauma(0.45f)
    }

    private fun damageCover(cover: CoverObstacle, amount: Float) {
        val outcome = cover.model.applyDamage(amount)
        cover.hitFlashTimer = 0.10f
        if (outcome.stageChanged) {
            val debrisCol = when (cover.model.kind) {
                com.irontreads.tankwarfare.core.CoverKind.WOODEN_CRATE -> 0xFFA17247.toInt()
                com.irontreads.tankwarfare.core.CoverKind.SANDBAGS -> 0xFFC5B387.toInt()
                com.irontreads.tankwarfare.core.CoverKind.BRICK_WALL -> 0xFFA65242.toInt()
            }
            spawnBurst(cover.center, Vec2.ZERO, count = if (outcome.justDestroyed) 22 else 11, speed = 8f, color = debrisCol, size = 0.42f, life = 0.65f)
            audioListener?.onCoverCrumble(cover.center, outcome.justDestroyed)
        }
        if (outcome.justDestroyed) {
            spawnCallout(cover.center, "COVER BREACHED", 0xFFFFCC80.toInt())
            rebuildPathfinderGrid()
        }
    }

    private fun applyTankDamage(tank: TankEntity, damage: Float) {
        if (!tank.isAlive) return
        tank.health = max(0f, tank.health - damage)
        tank.hitFlashTimer = 0.12f

        if (!tank.isAlive) {
            tank.vel = Vec2.ZERO
            tank.angularVel = 0f
            spawnExplosionVfx(tank.pos, big = true)
            audioListener?.onExplosion(tank.pos, isMajor = true)
            addCameraTrauma(0.58f)

            if (tank.isPlayer) {
                finishMission(victory = false)
            } else {
                enemiesDestroyed++
                tank.visibilityAlpha = 1f
                if (enemiesDestroyed >= totalEnemies) {
                    finishMission(victory = true)
                }
            }
        }
    }

    private fun finishMission(victory: Boolean) {
        if (missionSummary != null) return
        missionSummary = ProgressionCalculator.computeMissionReward(
            missionIndex = mission.index,
            missionTitle = mission.title,
            victory = victory,
            kills = enemiesDestroyed,
            totalEnemies = totalEnemies,
            baseReward = mission.baseRewardBonds,
            bondsPerKill = mission.bondsPerKill,
            remainingHpRatio = player.healthRatio
        )
    }

    private fun resolveAllTankCollisions() {
        resolveSingleTankBoundsAndCover(player)
        for (enemy in enemies) {
            resolveSingleTankBoundsAndCover(enemy)
        }

        // Tank vs Tank separation
        for (i in enemies.indices) {
            separateTanks(player, enemies[i])
            for (j in i + 1 until enemies.size) {
                separateTanks(enemies[i], enemies[j])
            }
        }
    }

    private fun resolveSingleTankBoundsAndCover(tank: TankEntity) {
        val radius = tank.halfWidth * 1.15f
        val limitX = arenaHalfW - 1.2f - radius
        val limitY = arenaHalfH - 1.2f - radius
        tank.pos = Vec2(tank.pos.x.coerceIn(-limitX, limitX), tank.pos.y.coerceIn(-limitY, limitY))

        for (c in covers) {
            if (!c.isAlive) continue
            val closestX = tank.pos.x.coerceIn(c.x - c.halfW, c.x + c.halfW)
            val closestY = tank.pos.y.coerceIn(c.y - c.halfH, c.y + c.halfH)
            val dx = tank.pos.x - closestX
            val dy = tank.pos.y - closestY
            val distSq = dx * dx + dy * dy
            if (distSq < radius * radius) {
                val dist = kotlin.math.sqrt(distSq)
                val pushDir = if (dist > 1e-4f) Vec2(dx / dist, dy / dist) else (tank.pos - c.center).normalized()
                val overlap = radius - dist
                tank.pos = tank.pos + pushDir * overlap
                val vn = Vec2.dot(tank.vel, pushDir)
                if (vn < 0f) tank.vel = tank.vel - pushDir * vn
            }
        }
    }

    private fun separateTanks(a: TankEntity, b: TankEntity) {
        val minDist = (a.halfWidth + b.halfWidth) * 1.18f
        val delta = b.pos - a.pos
        val dSq = delta.sqrMagnitude
        if (dSq < minDist * minDist && dSq > 1e-5f) {
            val d = kotlin.math.sqrt(dSq)
            val n = delta / d
            val overlap = (minDist - d) * 0.5f
            if (a.isAlive) a.pos = a.pos - n * overlap
            if (b.isAlive) b.pos = b.pos + n * overlap
        }
    }

    private fun rebuildPathfinderGrid() {
        pathfinder.clearObstacles()
        for (c in covers) {
            if (c.isAlive) {
                pathfinder.markRectBlocked(c.x, c.y, c.halfW, c.halfH, padding = 1.25f)
            }
        }
    }

    private fun broadcastNoise(origin: Vec2, radius: Float, fromPlayer: Boolean) {
        if (!fromPlayer) return
        val rSq = radius * radius
        for (enemy in enemies) {
            if (!enemy.isAlive) continue
            if ((enemy.pos - origin).sqrMagnitude <= rSq) {
                enemy.hasRecentNoise = true
                enemy.recentNoisePos = origin
                enemy.noiseExpiry = 2.0f
            }
        }
    }

    private fun hasClearLineOfSight(from: Vec2, to: Vec2): Boolean {
        val delta = to - from
        val dist = delta.magnitude
        if (dist < 0.05f) return true
        val dir = delta / dist
        val checkDist = (dist - 0.6f).coerceAtLeast(0.05f)
        for (c in covers) {
            if (!c.isAlive) continue
            if (Geometry2D.rayVsAabb(from, dir, checkDist, c.x, c.y, c.halfW, c.halfH) != null) {
                return false
            }
        }
        return true
    }

    private fun updateFogOfWar(dt: Float) {
        for (enemy in enemies) {
            if (!enemy.isAlive) {
                enemy.visibilityAlpha = 1f
                continue
            }
            val tracker = enemy.fowTracker ?: continue
            val inRange = Vec2.distance(player.pos, enemy.pos) <= playerSightRange
            val clear = inRange && hasClearLineOfSight(player.pos, enemy.pos)
            val snap = tracker.tick(dt, inRange, clear)
            enemy.visibilityAlpha = snap.renderAlpha
        }
    }

    private fun rebuildVisionPolygon() {
        val stepRad = (2.0 * PI / visionRayCount).toFloat()
        for (i in 0 until visionRayCount) {
            val rad = i * stepRad
            val dir = Vec2(cos(rad), sin(rad))
            var bestDist = playerSightRange

            for (c in covers) {
                if (!c.isAlive) continue
                val hit = Geometry2D.rayVsAabb(player.pos, dir, bestDist, c.x, c.y, c.halfW, c.halfH)
                if (hit != null && hit.t < bestDist) {
                    bestDist = hit.t
                }
            }

            visionPolyX[i] = player.pos.x + dir.x * bestDist
            visionPolyY[i] = player.pos.y + dir.y * bestDist
        }
    }

    private fun addCameraTrauma(amount: Float) {
        cameraTrauma = (cameraTrauma + amount).coerceIn(0f, 1f)
    }

    private fun updateCamera(dt: Float) {
        val aimLead = player.turretForward * 3.0f
        val target = player.pos + aimLead
        cameraPos = cameraPos + (target - cameraPos) * (6.5f * dt).coerceAtMost(1f)

        if (cameraTrauma > 0.001f) {
            val shake = cameraTrauma * cameraTrauma
            val sx = (sin(simTime * 53f) * 0.65f + cos(simTime * 87f) * 0.35f) * 0.95f * shake
            val sy = (cos(simTime * 61f) * 0.65f + sin(simTime * 97f) * 0.35f) * 0.95f * shake
            cameraShakeOffset = Vec2(sx, sy)
            cameraTrauma = max(0f, cameraTrauma - 1.85f * dt)
        } else {
            cameraShakeOffset = Vec2.ZERO
        }
    }

    private fun spawnTreadMark(pos: Vec2, angleRad: Float) {
        val slot = treadMarks[nextTreadSlot]
        nextTreadSlot = (nextTreadSlot + 1) % treadMarks.size
        slot.active = true
        slot.x = pos.x
        slot.y = pos.y
        slot.angleRad = angleRad
        slot.life = 7.5f
        slot.maxLife = 7.5f
    }

    private fun spawnBurst(origin: Vec2, biasDir: Vec2, count: Int, speed: Float, color: Int, size: Float, life: Float) {
        for (i in 0 until count) {
            val slot = particles[nextParticleSlot]
            nextParticleSlot = (nextParticleSlot + 1) % particles.size
            val angle = Random.nextFloat() * (2f * PI.toFloat())
            val spd = speed * (0.35f + Random.nextFloat() * 0.85f)
            slot.active = true
            slot.x = origin.x
            slot.y = origin.y
            slot.z = 0.5f
            slot.vx = cos(angle) * spd + biasDir.x * speed * 0.45f
            slot.vy = sin(angle) * spd + biasDir.y * speed * 0.45f
            slot.vz = 2.5f + Random.nextFloat() * 4.0f
            slot.size = size * (0.7f + Random.nextFloat() * 0.6f)
            slot.color = color
            slot.maxLife = life * (0.7f + Random.nextFloat() * 0.5f)
            slot.life = slot.maxLife
            slot.gravity = 9.5f
        }
    }

    private fun spawnExplosionVfx(origin: Vec2, big: Boolean) {
        spawnBurst(origin, Vec2.ZERO, if (big) 22 else 10, if (big) 9.5f else 5.5f, 0xFFFF6D00.toInt(), if (big) 0.72f else 0.36f, if (big) 0.65f else 0.35f)
        spawnBurst(origin, Vec2.ZERO, if (big) 14 else 6, if (big) 5.5f else 3.2f, 0xFF424242.toInt(), if (big) 0.95f else 0.45f, if (big) 1.05f else 0.55f)
    }

    private fun spawnCallout(pos: Vec2, text: String, color: Int) {
        val slot = callouts[nextCalloutSlot]
        nextCalloutSlot = (nextCalloutSlot + 1) % callouts.size
        slot.active = true
        slot.x = pos.x
        slot.y = pos.y - 0.8f
        slot.text = text
        slot.color = color
        slot.maxLife = 1.15f
        slot.life = 1.15f
    }

    private fun spawnSoundPing(pos: Vec2) {
        val slot = soundPings[nextPingSlot]
        nextPingSlot = (nextPingSlot + 1) % soundPings.size
        slot.active = true
        slot.x = pos.x
        slot.y = pos.y
        slot.maxLife = 1.3f
        slot.life = 1.3f
    }

    private fun updateCoverFlashes(dt: Float) {
        for (c in covers) if (c.hitFlashTimer > 0f) c.hitFlashTimer = max(0f, c.hitFlashTimer - dt)
    }

    private fun updateParticles(dt: Float) {
        for (pt in particles) {
            if (!pt.active) continue
            pt.life -= dt
            if (pt.life <= 0f) {
                pt.active = false
                continue
            }
            pt.x += pt.vx * dt
            pt.y += pt.vy * dt
            pt.vz -= pt.gravity * dt
            pt.z = max(0f, pt.z + pt.vz * dt)
            pt.vx *= (1f - 2.6f * dt).coerceAtLeast(0.5f)
            pt.vy *= (1f - 2.6f * dt).coerceAtLeast(0.5f)
        }
    }

    private fun updateTreadMarks(dt: Float) {
        for (t in treadMarks) {
            if (!t.active) continue
            t.life -= dt
            if (t.life <= 0f) t.active = false
        }
    }

    private fun updateCallouts(dt: Float) {
        for (c in callouts) {
            if (!c.active) continue
            c.life -= dt
            c.y -= 1.3f * dt
            if (c.life <= 0f) c.active = false
        }
    }

    private fun updateSoundPings(dt: Float) {
        for (s in soundPings) {
            if (!s.active) continue
            s.life -= dt
            if (s.life <= 0f) s.active = false
        }
    }
}
