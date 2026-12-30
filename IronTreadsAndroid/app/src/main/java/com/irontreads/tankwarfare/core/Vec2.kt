package com.irontreads.tankwarfare.core

import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.acos
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.sin
import kotlin.math.sqrt

/**
 * Lightweight 2D planar battlefield vector (X = East/West, Y = North/South;
 * screen coordinates map +X right and +Y down in 2.5D top-down view).
 */
data class Vec2(val x: Float, val y: Float) {
    val sqrMagnitude: Float get() = x * x + y * y
    val magnitude: Float get() = sqrt(sqrMagnitude)

    fun normalized(): Vec2 {
        val m = magnitude
        return if (m > 1e-6f) Vec2(x / m, y / m) else ZERO
    }

    operator fun plus(o: Vec2) = Vec2(x + o.x, y + o.y)
    operator fun minus(o: Vec2) = Vec2(x - o.x, y - o.y)
    operator fun unaryMinus() = Vec2(-x, -y)
    operator fun times(s: Float) = Vec2(x * s, y * s)
    operator fun div(s: Float) = Vec2(x / s, y / s)

    companion object {
        val ZERO = Vec2(0f, 0f)
        val RIGHT = Vec2(1f, 0f)
        val UP = Vec2(0f, -1f)

        fun fromAngleRad(rad: Float): Vec2 = Vec2(cos(rad), sin(rad))
        fun toAngleRad(v: Vec2): Float = atan2(v.y, v.x)

        fun dot(a: Vec2, b: Vec2): Float = a.x * b.x + a.y * b.y
        fun distance(a: Vec2, b: Vec2): Float = (a - b).magnitude

        fun reflect(inDir: Vec2, normal: Vec2): Vec2 {
            val n = normal.normalized()
            val f = -2f * dot(n, inDir)
            return Vec2(inDir.x + f * n.x, inDir.y + f * n.y)
        }

        fun rotateDeg(v: Vec2, degrees: Float): Vec2 {
            val rad = degrees * (PI / 180.0)
            val c = cos(rad).toFloat()
            val s = sin(rad).toFloat()
            return Vec2(v.x * c - v.y * s, v.x * s + v.y * c)
        }

        fun signedAngleDeg(from: Vec2, to: Vec2): Float {
            val a = from.normalized()
            val b = to.normalized()
            if (a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f) return 0f
            val d = dot(a, b).coerceIn(-1f, 1f)
            val deg = (acos(d.toDouble()) * (180.0 / PI)).toFloat()
            val cross = a.x * b.y - a.y * b.x
            return if (cross >= 0f) deg else -deg
        }

        fun wrapAngleRad(rad: Float): Float {
            var a = rad
            val twoPi = (2.0 * PI).toFloat()
            while (a > PI) a -= twoPi
            while (a < -PI) a += twoPi
            return a
        }

        fun moveTowardsAngleRad(current: Float, target: Float, maxDeltaRad: Float): Float {
            val diff = wrapAngleRad(target - current)
            return if (abs(diff) <= maxDeltaRad) {
                target
            } else {
                wrapAngleRad(current + (if (diff > 0f) maxDeltaRad else -maxDeltaRad))
            }
        }
    }
}
