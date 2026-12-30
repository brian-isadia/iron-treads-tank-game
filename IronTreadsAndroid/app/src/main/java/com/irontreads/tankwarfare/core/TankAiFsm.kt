package com.irontreads.tankwarfare.core

import kotlin.math.abs
import kotlin.math.sin

enum class TankAiState {
    PATROL,
    ALERT_INVESTIGATE,
    ENGAGE,
    RETREAT_TAKE_COVER
}

data class TankAiConfig(
    val sightRange: Float = 26f,
    val hearingRange: Float = 34f,
    val preferredMinRange: Float = 12f,
    val preferredMaxRange: Float = 20f,
    val retreatHealthRatio: Float = 0.25f,
    val alertDurationSec: Float = 6.0f,
    val lostSightMemorySec: Float = 3.5f,
    val hullAnglingDeg: Float = 32f,
    val waypointArrivalRadius: Float = 2.6f,
    val projectileSpeed: Float = 40f,
    val fireToleranceDeg: Float = 10f
)

data class TankAiPerception(
    val selfPos: Vec2,
    val selfForward: Vec2,
    val turretForward: Vec2,
    val healthRatio: Float,
    val playerAlive: Boolean,
    val hasLineOfSight: Boolean,
    val playerPos: Vec2,
    val playerVel: Vec2,
    val hasRecentNoise: Boolean,
    val noisePos: Vec2,
    val hasIntactCover: Boolean,
    val bestCoverHidePos: Vec2
)

data class TankAiCommand(
    val state: TankAiState,
    val hasMoveDest: Boolean,
    val moveDest: Vec2,
    val holdAndAngleHull: Boolean,
    val desiredHullForward: Vec2,
    val aimWorldPoint: Vec2,
    val requestFire: Boolean,
    val recommendedShell: ShellKind
)

/**
 * Four-state tactical tank FSM: Patrol -> Alert/Investigate -> Engage (diamond hull angling + shot leading)
 * -> Retreat/Take Cover (<25% HP).
 */
class TankAiFsm(
    private val config: TankAiConfig,
    private val waypoints: List<Vec2>
) {
    var currentState: TankAiState = TankAiState.PATROL
        private set

    private var waypointIdx = 0
    private var alertTimer = 0f
    private var timeSinceSight = Float.MAX_VALUE
    private var scanPhase = 0f
    private var investigatePos = Vec2.ZERO
    private var lastKnownPlayerPos = Vec2.ZERO
    private var lastKnownPlayerVel = Vec2.ZERO
    private var hasLastKnown = false

    fun tick(p: TankAiPerception, dt: Float): TankAiCommand {
        val safeDt = dt.coerceAtLeast(0f)
        scanPhase += safeDt

        val spotted = p.playerAlive &&
            p.hasLineOfSight &&
            Vec2.distance(p.selfPos, p.playerPos) <= config.sightRange

        if (spotted) {
            lastKnownPlayerPos = p.playerPos
            lastKnownPlayerVel = p.playerVel
            hasLastKnown = true
            timeSinceSight = 0f
        } else if (hasLastKnown) {
            timeSinceSight += safeDt
        }

        when {
            !p.playerAlive -> {
                currentState = TankAiState.PATROL
                hasLastKnown = false
            }
            p.healthRatio < config.retreatHealthRatio && p.hasIntactCover -> {
                currentState = TankAiState.RETREAT_TAKE_COVER
            }
            spotted -> {
                currentState = TankAiState.ENGAGE
            }
            currentState == TankAiState.ENGAGE -> {
                if (timeSinceSight > config.lostSightMemorySec) {
                    currentState = TankAiState.ALERT_INVESTIGATE
                    investigatePos = lastKnownPlayerPos
                    alertTimer = config.alertDurationSec
                }
            }
            currentState == TankAiState.RETREAT_TAKE_COVER -> {
                if (!p.hasIntactCover) {
                    currentState = TankAiState.PATROL
                }
            }
            p.hasRecentNoise && Vec2.distance(p.selfPos, p.noisePos) <= config.hearingRange -> {
                currentState = TankAiState.ALERT_INVESTIGATE
                investigatePos = p.noisePos
                alertTimer = config.alertDurationSec
            }
            currentState == TankAiState.ALERT_INVESTIGATE -> {
                alertTimer -= safeDt
                if (alertTimer <= 0f) {
                    currentState = TankAiState.PATROL
                }
            }
        }

        return when (currentState) {
            TankAiState.PATROL -> buildPatrol(p)
            TankAiState.ALERT_INVESTIGATE -> buildAlert(p)
            TankAiState.ENGAGE -> buildEngage(p, spotted)
            TankAiState.RETREAT_TAKE_COVER -> buildRetreat(p, spotted)
        }
    }

    private fun buildPatrol(p: TankAiPerception): TankAiCommand {
        val hasWp = waypoints.isNotEmpty()
        var dest = p.selfPos
        if (hasWp) {
            dest = waypoints[waypointIdx]
            if (Vec2.distance(p.selfPos, dest) <= config.waypointArrivalRadius) {
                waypointIdx = (waypointIdx + 1) % waypoints.size
                dest = waypoints[waypointIdx]
            }
        }

        val sweep = sin(scanPhase * 0.9f) * 28f
        val scanDir = Vec2.rotateDeg(p.selfForward.normalized(), sweep)
        return TankAiCommand(
            state = TankAiState.PATROL,
            hasMoveDest = hasWp,
            moveDest = dest,
            holdAndAngleHull = false,
            desiredHullForward = p.selfForward,
            aimWorldPoint = p.selfPos + scanDir * 14f,
            requestFire = false,
            recommendedShell = ShellKind.ARMOR_PIERCING
        )
    }

    private fun buildAlert(p: TankAiPerception): TankAiCommand {
        val dist = Vec2.distance(p.selfPos, investigatePos)
        val approach = dist > config.preferredMinRange * 0.75f
        return TankAiCommand(
            state = TankAiState.ALERT_INVESTIGATE,
            hasMoveDest = approach,
            moveDest = investigatePos,
            holdAndAngleHull = !approach,
            desiredHullForward = computeDiamondHullForward(p.selfPos, p.selfForward, investigatePos),
            aimWorldPoint = investigatePos,
            requestFire = false,
            recommendedShell = ShellKind.ARMOR_PIERCING
        )
    }

    private fun buildEngage(p: TankAiPerception, directSight: Boolean): TankAiCommand {
        val targetPos = if (directSight) p.playerPos else lastKnownPlayerPos
        val targetVel = if (directSight) p.playerVel else lastKnownPlayerVel
        val toTarget = targetPos - p.selfPos
        val dist = toTarget.magnitude
        val dir = if (dist > 1e-4f) toTarget / dist else p.selfForward.normalized()

        var hasDest = false
        var dest = p.selfPos
        var holdAngle = false

        when {
            !directSight -> {
                hasDest = true
                dest = targetPos
            }
            dist > config.preferredMaxRange -> {
                hasDest = true
                dest = targetPos - dir * ((config.preferredMinRange + config.preferredMaxRange) * 0.5f)
            }
            dist < config.preferredMinRange -> {
                hasDest = true
                dest = p.selfPos - dir * (config.preferredMinRange - dist + 3f)
            }
            else -> {
                holdAngle = true
            }
        }

        val lead = ArmorBallistics.solveInterceptPoint(p.selfPos, targetPos, targetVel, config.projectileSpeed)
        val aimDir = (lead - p.selfPos).normalized()
        val aimErr = abs(Vec2.signedAngleDeg(p.turretForward, aimDir))
        val fire = directSight && aimErr <= config.fireToleranceDeg
        val shell = if (targetVel.magnitude < 1.2f && dist > 17f) ShellKind.HIGH_EXPLOSIVE else ShellKind.ARMOR_PIERCING

        return TankAiCommand(
            state = TankAiState.ENGAGE,
            hasMoveDest = hasDest,
            moveDest = dest,
            holdAndAngleHull = holdAngle,
            desiredHullForward = computeDiamondHullForward(p.selfPos, p.selfForward, targetPos),
            aimWorldPoint = lead,
            requestFire = fire,
            recommendedShell = shell
        )
    }

    private fun buildRetreat(p: TankAiPerception, directSight: Boolean): TankAiCommand {
        val atCover = Vec2.distance(p.selfPos, p.bestCoverHidePos) <= 2.2f
        val threatPos = if (directSight) p.playerPos else lastKnownPlayerPos
        val lead = if (directSight) {
            ArmorBallistics.solveInterceptPoint(p.selfPos, p.playerPos, p.playerVel, config.projectileSpeed)
        } else {
            threatPos
        }
        val aimDir = (lead - p.selfPos).normalized()
        val aimErr = abs(Vec2.signedAngleDeg(p.turretForward, aimDir))
        val fire = directSight && aimErr <= config.fireToleranceDeg

        return TankAiCommand(
            state = TankAiState.RETREAT_TAKE_COVER,
            hasMoveDest = !atCover,
            moveDest = p.bestCoverHidePos,
            holdAndAngleHull = atCover,
            desiredHullForward = computeDiamondHullForward(p.selfPos, p.selfForward, threatPos),
            aimWorldPoint = lead,
            requestFire = fire,
            recommendedShell = ShellKind.ARMOR_PIERCING
        )
    }

    fun computeDiamondHullForward(selfPos: Vec2, selfFwd: Vec2, threatPos: Vec2): Vec2 {
        val toThreat = (threatPos - selfPos).normalized()
        if (toThreat.sqrMagnitude < 1e-5f) return selfFwd.normalized()
        val left = Vec2.rotateDeg(toThreat, -config.hullAnglingDeg)
        val right = Vec2.rotateDeg(toThreat, config.hullAnglingDeg)
        val cur = selfFwd.normalized()
        return if (Vec2.dot(cur, left) >= Vec2.dot(cur, right)) left else right
    }

    companion object {
        fun selectBestRetreatCover(
            selfPos: Vec2,
            threatPos: Vec2,
            intactCovers: List<Vec2>,
            standOffDistance: Float = 3.2f
        ): Vec2? {
            if (intactCovers.isEmpty()) return null
            val threatToSelf = Vec2.distance(threatPos, selfPos)
            var best: Vec2? = null
            var bestScore = Float.MAX_VALUE

            for (cover in intactCovers) {
                val away = (cover - threatPos).normalized()
                if (away.sqrMagnitude < 1e-5f) continue
                val candidate = cover + away * standOffDistance
                val distToCandidate = Vec2.distance(selfPos, candidate)
                val threatToCover = Vec2.distance(threatPos, cover)
                val threatToCandidate = Vec2.distance(threatPos, candidate)

                val exposurePenalty = if (threatToCandidate > threatToCover) 0f else 25f
                val advanceIntoFirePenalty = if (threatToCandidate < threatToSelf) {
                    (threatToSelf - threatToCandidate) * 2.5f + 10f
                } else 0f
                val tooClosePenalty = if (threatToCover < 6f) 15f else 0f

                val score = distToCandidate + exposurePenalty + advanceIntoFirePenalty + tooClosePenalty
                if (score < bestScore) {
                    bestScore = score
                    best = candidate
                }
            }
            return best
        }
    }
}
