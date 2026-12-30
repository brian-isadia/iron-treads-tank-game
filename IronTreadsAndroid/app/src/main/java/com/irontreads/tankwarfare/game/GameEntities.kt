package com.irontreads.tankwarfare.game

import com.irontreads.tankwarfare.core.DestructibleModel
import com.irontreads.tankwarfare.core.FogOfWarTracker
import com.irontreads.tankwarfare.core.ShellKind
import com.irontreads.tankwarfare.core.ShellSpec
import com.irontreads.tankwarfare.core.TankAiConfig
import com.irontreads.tankwarfare.core.TankAiFsm
import com.irontreads.tankwarfare.core.TankAiState
import com.irontreads.tankwarfare.core.Vec2

enum class EnemyClass(
    val displayName: String,
    val scale: Float,
    val maxHp: Float,
    val frontArmorMm: Float,
    val maxSpeed: Float,
    val accelForce: Float,
    val hullTurnRateRad: Float,
    val turretTraverseRad: Float,
    val reloadSeconds: Float,
    val hullColor: Int,
    val turretColor: Int,
    val preferredMinRange: Float,
    val preferredMaxRange: Float
) {
    LIGHT_SCOUT(
        "Scout", 0.86f, 115f, 55f, 8.2f, 17f, 2.3f, 2.1f, 2.35f,
        0xFFA84B36.toInt(), 0xFFC25C44.toInt(), 10f, 16f
    ),
    MEDIUM_LINE(
        "Medium", 1.0f, 175f, 85f, 6.2f, 14f, 1.8f, 1.65f, 2.75f,
        0xFF8C3434.toInt(), 0xFFA64242.toInt(), 13f, 20f
    ),
    HEAVY_SIEGE(
        "Heavy", 1.18f, 285f, 128f, 4.5f, 11f, 1.35f, 1.15f, 3.35f,
        0xFF523C4A.toInt(), 0xFF694E5F.toInt(), 16f, 24f
    );

    fun toAiConfig(): TankAiConfig = TankAiConfig(
        sightRange = 28f,
        hearingRange = 36f,
        preferredMinRange = preferredMinRange,
        preferredMaxRange = preferredMaxRange,
        retreatHealthRatio = 0.25f,
        alertDurationSec = 6.0f,
        lostSightMemorySec = 3.5f,
        hullAnglingDeg = 32f,
        waypointArrivalRadius = 2.6f,
        projectileSpeed = ShellSpec.AP.muzzleSpeed,
        fireToleranceDeg = 10f
    )
}

class TankEntity(
    val id: Int,
    val isPlayer: Boolean,
    val enemyClass: EnemyClass?,
    var pos: Vec2,
    var hullAngleRad: Float,
    var turretAngleRad: Float,
    var maxHealth: Float,
    var frontArmorMm: Float,
    var maxSpeed: Float,
    var accelForce: Float,
    var hullTurnRateRad: Float,
    var turretTraverseRad: Float,
    var reloadSeconds: Float,
    var hullColor: Int,
    var turretColor: Int,
    var scale: Float = 1.0f,
    val fsm: TankAiFsm? = null,
    val fowTracker: FogOfWarTracker? = null
) {
    val halfLength: Float = 1.55f * scale
    val halfWidth: Float = 1.12f * scale

    var vel: Vec2 = Vec2.ZERO
    var angularVel: Float = 0f
    var health: Float = maxHealth
    var activeShell: ShellKind = ShellKind.ARMOR_PIERCING
    var reloadTimer: Float = 0f
    var barrelRecoil: Float = 0f
    var hitFlashTimer: Float = 0f
    var lastTreadPos: Vec2 = pos

    // AI & FoW runtime state
    var visibilityAlpha: Float = if (isPlayer) 1f else 0f
    var aiState: TankAiState = TankAiState.PATROL
    var aiTimer: Float = 0f
    var repathTimer: Float = 0f
    var cachedSteerTarget: Vec2 = pos
    var hasRecentNoise: Boolean = false
    var recentNoisePos: Vec2 = Vec2.ZERO
    var noiseExpiry: Float = 0f

    val isAlive: Boolean get() = health > 0f
    val healthRatio: Float get() = if (maxHealth > 0f) (health / maxHealth).coerceIn(0f, 1f) else 0f
    val reloadProgress: Float get() = if (reloadSeconds > 0.01f) (1f - reloadTimer / reloadSeconds).coerceIn(0f, 1f) else 1f
    val hullForward: Vec2 get() = Vec2.fromAngleRad(hullAngleRad)
    val turretForward: Vec2 get() = Vec2.fromAngleRad(turretAngleRad)
    val speedNormalized: Float get() = if (maxSpeed > 0.01f) (vel.magnitude / maxSpeed).coerceIn(0f, 1f) else 0f
    val turnNormalized: Float get() = if (hullTurnRateRad > 0.01f) (kotlin.math.abs(angularVel) / hullTurnRateRad).coerceIn(0f, 1f) else 0f
}

class CoverObstacle(
    val x: Float,
    val y: Float,
    val halfW: Float,
    val halfH: Float,
    val model: DestructibleModel
) {
    var hitFlashTimer: Float = 0f
    val isAlive: Boolean get() = !model.isDestroyed
    val center: Vec2 get() = Vec2(x, y)
}

/** Zero-GC pooled shell slot */
class ProjectileSlot {
    var active: Boolean = false
    var pos: Vec2 = Vec2.ZERO
    var prevPos: Vec2 = Vec2.ZERO
    var vel: Vec2 = Vec2.ZERO
    var spec: ShellSpec = ShellSpec.AP
    var fromPlayer: Boolean = true
    var shooterId: Int = -1
    var bouncesLeft: Int = 0
    var traveledDist: Float = 0f
    var age: Float = 0f
}

/** Zero-GC pooled particle slot */
class ParticleSlot {
    var active: Boolean = false
    var x: Float = 0f
    var y: Float = 0f
    var z: Float = 0f
    var vx: Float = 0f
    var vy: Float = 0f
    var vz: Float = 0f
    var size: Float = 0.25f
    var color: Int = 0xFFFFB74D.toInt()
    var life: Float = 0f
    var maxLife: Float = 0.5f
    var gravity: Float = 0f
}

/** Zero-GC pooled fading dirt tread imprint */
class TreadMarkSlot {
    var active: Boolean = false
    var x: Float = 0f
    var y: Float = 0f
    var angleRad: Float = 0f
    var life: Float = 0f
    var maxLife: Float = 7.5f
}

/** Zero-GC pooled world-space floating combat text */
class CalloutSlot {
    var active: Boolean = false
    var x: Float = 0f
    var y: Float = 0f
    var text: String = ""
    var color: Int = 0xFFFFFFFF.toInt()
    var life: Float = 0f
    var maxLife: Float = 1.15f
}

/** Zero-GC pooled radar ping for unseen enemy gunshots */
class SoundPingSlot {
    var active: Boolean = false
    var x: Float = 0f
    var y: Float = 0f
    var life: Float = 0f
    var maxLife: Float = 1.25f
}

interface BattlefieldAudioListener {
    fun onCannonFired(shellKind: ShellKind, worldPos: Vec2, isPlayer: Boolean)
    fun onRicochet(worldPos: Vec2)
    fun onExplosion(worldPos: Vec2, isMajor: Boolean)
    fun onCoverCrumble(worldPos: Vec2, destroyed: Boolean)
}
