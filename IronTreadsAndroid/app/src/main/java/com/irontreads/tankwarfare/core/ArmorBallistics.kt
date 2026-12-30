package com.irontreads.tankwarfare.core

import kotlin.math.PI
import kotlin.math.acos
import kotlin.math.max
import kotlin.math.sqrt

enum class ShellKind {
    ARMOR_PIERCING,
    HIGH_EXPLOSIVE
}

enum class ArmorZone(val label: String, val damageBonus: Float) {
    FRONT("Front", 1.0f),
    SIDE("Side", 1.12f),
    REAR("Rear", 1.28f)
}

enum class ImpactKind {
    PENETRATION,
    GLANCING,
    RICOCHET,
    SPLASH_ONLY
}

data class ShellSpec(
    val kind: ShellKind,
    val shortCode: String,
    val muzzleSpeed: Float,
    val baseDamage: Float,
    val armorPenetrationMm: Float,
    val autoRicochetAngleDeg: Float,
    val ricochetSpeedRetention: Float,
    val splashRadius: Float,
    val coverDamageMultiplier: Float,
    val maxRange: Float,
    val maxBounces: Int,
    val fireNoiseRadius: Float,
    val impactNoiseRadius: Float
) {
    companion object {
        val AP = ShellSpec(
            kind = ShellKind.ARMOR_PIERCING,
            shortCode = "AP",
            muzzleSpeed = 42f,
            baseDamage = 58f,
            armorPenetrationMm = 115f,
            autoRicochetAngleDeg = 65f,
            ricochetSpeedRetention = 0.62f,
            splashRadius = 0f,
            coverDamageMultiplier = 0.90f,
            maxRange = 46f,
            maxBounces = 1,
            fireNoiseRadius = 32f,
            impactNoiseRadius = 24f
        )

        val HE = ShellSpec(
            kind = ShellKind.HIGH_EXPLOSIVE,
            shortCode = "HE",
            muzzleSpeed = 24f,
            baseDamage = 48f,
            armorPenetrationMm = 42f,
            autoRicochetAngleDeg = 82f,
            ricochetSpeedRetention = 0.35f,
            splashRadius = 5.2f,
            coverDamageMultiplier = 2.25f,
            maxRange = 36f,
            maxBounces = 0,
            fireNoiseRadius = 36f,
            impactNoiseRadius = 38f
        )
    }
}

data class ArmorProfile(
    val frontArmorMm: Float,
    val sideMultiplier: Float = 0.65f,
    val rearMultiplier: Float = 0.40f
) {
    fun zoneArmorMm(zone: ArmorZone): Float = when (zone) {
        ArmorZone.FRONT -> frontArmorMm
        ArmorZone.SIDE -> frontArmorMm * sideMultiplier
        ArmorZone.REAR -> frontArmorMm * rearMultiplier
    }
}

data class ImpactOutcome(
    val kind: ImpactKind,
    val finalDamage: Float,
    val impactAngleDeg: Float,
    val effectiveArmorMm: Float,
    val zone: ArmorZone,
    val reflectedVelocity: Vec2
)

/**
 * War-game sloped armor ballistics, dot-product ricochet math, HE radial splash,
 * and quadratic moving-target intercept solver.
 */
object ArmorBallistics {

    fun classifyArmorZone(hullForward: Vec2, hitNormal: Vec2): ArmorZone {
        val fwd = hullForward.normalized()
        val n = hitNormal.normalized()
        if (fwd.sqrMagnitude < 1e-6f || n.sqrMagnitude < 1e-6f) return ArmorZone.FRONT
        val align = Vec2.dot(fwd, n)
        return when {
            align >= 0.55f -> ArmorZone.FRONT
            align <= -0.55f -> ArmorZone.REAR
            else -> ArmorZone.SIDE
        }
    }

    fun evaluateTankImpact(
        incomingVelocity: Vec2,
        hitNormal: Vec2,
        targetHullForward: Vec2,
        targetArmor: ArmorProfile,
        shell: ShellSpec
    ): ImpactOutcome {
        val velNorm = incomingVelocity.normalized()
        val n = hitNormal.normalized()

        // Dot product between reversed incoming direction and hit normal -> cos(incidenceAngle)
        val cosIncidence = Vec2.dot(-velNorm, n).coerceIn(0f, 1f)
        val impactAngleDeg = (acos(cosIncidence.toDouble()) * (180.0 / PI)).toFloat()

        val zone = classifyArmorZone(targetHullForward, n)
        val zoneBaseArmor = targetArmor.zoneArmorMm(zone)
        val effectiveArmor = zoneBaseArmor / max(cosIncidence, 0.10f)
        val reflectedVel = Vec2.reflect(incomingVelocity, n) * shell.ricochetSpeedRetention

        if (shell.kind == ShellKind.HIGH_EXPLOSIVE) {
            if (shell.armorPenetrationMm >= effectiveArmor) {
                return ImpactOutcome(ImpactKind.PENETRATION, shell.baseDamage, impactAngleDeg, effectiveArmor, zone, Vec2.ZERO)
            }
            val spall = (0.25f + 0.35f * (shell.armorPenetrationMm / max(effectiveArmor, 1f))).coerceIn(0.20f, 0.65f)
            return ImpactOutcome(ImpactKind.SPLASH_ONLY, shell.baseDamage * spall, impactAngleDeg, effectiveArmor, zone, Vec2.ZERO)
        }

        // Steep-angle AP auto-ricochet
        if (impactAngleDeg >= shell.autoRicochetAngleDeg) {
            return ImpactOutcome(ImpactKind.RICOCHET, 0f, impactAngleDeg, effectiveArmor, zone, reflectedVel)
        }

        // Full penetration
        if (shell.armorPenetrationMm >= effectiveArmor) {
            return ImpactOutcome(
                ImpactKind.PENETRATION,
                shell.baseDamage * zone.damageBonus,
                impactAngleDeg,
                effectiveArmor,
                zone,
                Vec2.ZERO
            )
        }

        // Partial glancing vs bounce
        val penRatio = shell.armorPenetrationMm / max(effectiveArmor, 1f)
        if (penRatio < 0.65f) {
            return ImpactOutcome(ImpactKind.RICOCHET, 0f, impactAngleDeg, effectiveArmor, zone, reflectedVel)
        }

        val t = ((penRatio - 0.65f) / 0.35f).coerceIn(0f, 1f)
        val dmg = shell.baseDamage * (0.15f + 0.45f * t)
        return ImpactOutcome(ImpactKind.GLANCING, dmg, impactAngleDeg, effectiveArmor, zone, reflectedVel)
    }

    fun computeSplashDamage(
        maxDamage: Float,
        splashRadius: Float,
        distance: Float,
        isDestructibleCover: Boolean
    ): Float {
        if (splashRadius <= 0.001f || distance >= splashRadius) return 0f
        val norm = (1f - distance / splashRadius).coerceIn(0f, 1f)
        val falloff = norm * (0.35f + 0.65f * norm)
        val coverMult = if (isDestructibleCover) 2.25f else 1.0f
        return maxDamage * falloff * coverMult
    }

    /**
     * Solves ||(targetPos - shooterPos) + targetVel * t|| = projectileSpeed * t for enemy shot-leading.
     */
    fun solveInterceptPoint(
        shooterPos: Vec2,
        targetPos: Vec2,
        targetVel: Vec2,
        projectileSpeed: Float,
        maxLeadSeconds: Float = 3.2f
    ): Vec2 {
        if (projectileSpeed <= 0.01f || targetVel.sqrMagnitude < 0.0004f) return targetPos

        val rel = targetPos - shooterPos
        val a = Vec2.dot(targetVel, targetVel) - projectileSpeed * projectileSpeed
        val b = 2f * Vec2.dot(rel, targetVel)
        val c = Vec2.dot(rel, rel)

        val t = if (kotlin.math.abs(a) < 1e-4f) {
            if (kotlin.math.abs(b) < 1e-4f) 0f else -c / b
        } else {
            val disc = b * b - 4f * a * c
            if (disc < 0f) {
                rel.magnitude / projectileSpeed
            } else {
                val sd = sqrt(disc)
                val t1 = (-b - sd) / (2f * a)
                val t2 = (-b + sd) / (2f * a)
                when {
                    t1 > 0f && t2 > 0f -> kotlin.math.min(t1, t2)
                    t1 > 0f -> t1
                    t2 > 0f -> t2
                    else -> 0f
                }
            }
        }.coerceIn(0f, maxLeadSeconds)

        return targetPos + targetVel * t
    }
}
