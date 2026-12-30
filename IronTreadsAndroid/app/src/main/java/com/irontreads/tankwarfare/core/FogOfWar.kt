package com.irontreads.tankwarfare.core

import kotlin.math.max

enum class VisibilityState {
    HIDDEN,
    VISIBLE,
    MEMORY_FADE,
    SOUND_PING_ONLY
}

data class VisibilitySnapshot(
    val state: VisibilityState,
    val renderAlpha: Float,
    val showSoundPing: Boolean,
    val soundPingPos: Vec2
)

class FogOfWarTracker(
    private val memoryDurationSec: Float = 1.5f,
    private val soundPingDurationSec: Float = 1.3f
) {
    var currentState: VisibilityState = VisibilityState.HIDDEN
        private set

    private var memoryRem = 0f
    private var pingRem = 0f
    private var pingPos = Vec2.ZERO

    fun notifyGunshot(pos: Vec2) {
        pingPos = pos
        pingRem = soundPingDurationSec
    }

    fun tick(dt: Float, inRange: Boolean, clearLoS: Boolean): VisibilitySnapshot {
        val safeDt = dt.coerceAtLeast(0f)
        if (pingRem > 0f) pingRem = max(0f, pingRem - safeDt)

        if (inRange && clearLoS) {
            memoryRem = memoryDurationSec
            currentState = VisibilityState.VISIBLE
            return VisibilitySnapshot(VisibilityState.VISIBLE, 1f, false, pingPos)
        }

        if (memoryRem > 0f) {
            memoryRem = max(0f, memoryRem - safeDt)
            if (memoryRem > 0f) {
                currentState = VisibilityState.MEMORY_FADE
                return VisibilitySnapshot(
                    VisibilityState.MEMORY_FADE,
                    (memoryRem / memoryDurationSec).coerceIn(0f, 1f),
                    pingRem > 0f,
                    pingPos
                )
            }
        }

        if (pingRem > 0f) {
            currentState = VisibilityState.SOUND_PING_ONLY
            return VisibilitySnapshot(VisibilityState.SOUND_PING_ONLY, 0f, true, pingPos)
        }

        currentState = VisibilityState.HIDDEN
        return VisibilitySnapshot(VisibilityState.HIDDEN, 0f, false, Vec2.ZERO)
    }
}

/**
 * Fast analytical ray-vs-AABB intersection for 2D/2.5D line-of-sight and shell collision sweeps.
 */
object Geometry2D {
    data class RayHit(val t: Float, val point: Vec2, val normal: Vec2)

    fun rayVsAabb(origin: Vec2, dir: Vec2, maxDist: Float, cx: Float, cy: Float, halfW: Float, halfH: Float): RayHit? {
        val minX = cx - halfW
        val maxX = cx + halfW
        val minY = cy - halfH
        val maxY = cy + halfH

        var tMin = 0f
        var tMax = maxDist
        var hitNormal = Vec2.ZERO

        if (kotlin.math.abs(dir.x) < 1e-6f) {
            if (origin.x < minX || origin.x > maxX) return null
        } else {
            val invX = 1f / dir.x
            var t1 = (minX - origin.x) * invX
            var t2 = (maxX - origin.x) * invX
            var nX = -1f
            if (t1 > t2) {
                val tmp = t1; t1 = t2; t2 = tmp
                nX = 1f
            }
            if (t1 > tMin) {
                tMin = t1
                hitNormal = Vec2(nX, 0f)
            }
            if (t2 < tMax) tMax = t2
            if (tMin > tMax) return null
        }

        if (kotlin.math.abs(dir.y) < 1e-6f) {
            if (origin.y < minY || origin.y > maxY) return null
        } else {
            val invY = 1f / dir.y
            var t1 = (minY - origin.y) * invY
            var t2 = (maxY - origin.y) * invY
            var nY = -1f
            if (t1 > t2) {
                val tmp = t1; t1 = t2; t2 = tmp
                nY = 1f
            }
            if (t1 > tMin) {
                tMin = t1
                hitNormal = Vec2(0f, nY)
            }
            if (t2 < tMax) tMax = t2
            if (tMin > tMax) return null
        }

        if (tMin <= 0f || tMin > maxDist) return null
        return RayHit(tMin, origin + dir * tMin, hitNormal)
    }

    /**
     * Oriented bounding box raycast (used for accurate sloped tank hull armor angling & ricochets!).
     */
    fun rayVsObb(
        origin: Vec2,
        dir: Vec2,
        maxDist: Float,
        center: Vec2,
        angleRad: Float,
        halfLength: Float,
        halfWidth: Float
    ): RayHit? {
        val fwd = Vec2.fromAngleRad(angleRad)
        val right = Vec2(-fwd.y, fwd.x)
        val rel = origin - center

        // Transform ray into tank's local space (local X = forward, local Y = right)
        val localOrigin = Vec2(Vec2.dot(rel, fwd), Vec2.dot(rel, right))
        val localDir = Vec2(Vec2.dot(dir, fwd), Vec2.dot(dir, right))

        val localHit = rayVsAabb(localOrigin, localDir, maxDist, 0f, 0f, halfLength, halfWidth) ?: return null
        val worldPoint = origin + dir * localHit.t
        val worldNormal = (fwd * localHit.normal.x + right * localHit.normal.y).normalized()
        return RayHit(localHit.t, worldPoint, worldNormal)
    }
}
