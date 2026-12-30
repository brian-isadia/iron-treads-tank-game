package com.irontreads.tankwarfare.core

import kotlin.math.max
import kotlin.math.pow
import kotlin.math.roundToInt

enum class UpgradeTrack(val title: String) {
    ENGINE_SPEED("Engine Speed"),
    TURRET_TRAVERSE("Turret Traverse"),
    RELOAD_TIME("Reload Time"),
    HULL_ARMOR("Hull Armor")
}

data class CamoTheme(
    val name: String,
    val hullColor: Int,
    val turretColor: Int,
    val accentColor: Int
)

data class PlayerProfile(
    var warBonds: Int = 200,
    var engineLevel: Int = 0,
    var turretLevel: Int = 0,
    var reloadLevel: Int = 0,
    var armorLevel: Int = 0,
    var camoIndex: Int = 0,
    var startingShell: ShellKind = ShellKind.ARMOR_PIERCING,
    var highestCompletedMission: Int = -1
) {
    fun levelOf(track: UpgradeTrack): Int = when (track) {
        UpgradeTrack.ENGINE_SPEED -> engineLevel
        UpgradeTrack.TURRET_TRAVERSE -> turretLevel
        UpgradeTrack.RELOAD_TIME -> reloadLevel
        UpgradeTrack.HULL_ARMOR -> armorLevel
    }

    fun setLevel(track: UpgradeTrack, lvl: Int) {
        when (track) {
            UpgradeTrack.ENGINE_SPEED -> engineLevel = lvl
            UpgradeTrack.TURRET_TRAVERSE -> turretLevel = lvl
            UpgradeTrack.RELOAD_TIME -> reloadLevel = lvl
            UpgradeTrack.HULL_ARMOR -> armorLevel = lvl
        }
    }
}

data class EffectiveTankStats(
    val maxSpeed: Float,
    val accelForce: Float,
    val hullTurnRateRad: Float,
    val turretTraverseRad: Float,
    val reloadSeconds: Float,
    val frontArmorMm: Float,
    val maxHealth: Float
)

data class MissionSummary(
    val victory: Boolean,
    val missionIndex: Int,
    val missionTitle: String,
    val kills: Int,
    val totalEnemies: Int,
    val baseReward: Int,
    val killBonus: Int,
    val survivalBonus: Int
) {
    val totalEarned: Int get() = baseReward + killBonus + survivalBonus
}

object ProgressionCalculator {
    const val MAX_LEVEL = 5
    private val costs = intArrayOf(150, 275, 450, 700, 1050)

    val camoThemes = listOf(
        CamoTheme("Olive Drab", 0xFF556B45.toInt(), 0xFF6B8456.toInt(), 0xFFC7B26B.toInt()),
        CamoTheme("Desert Sand", 0xFFB89E72.toInt(), 0xFFCBB48A.toInt(), 0xFF8C6B3F.toInt()),
        CamoTheme("Winter Steel", 0xFF7B8B99.toInt(), 0xFF93A5B5.toInt(), 0xFFD9E3EC.toInt())
    )

    fun nextCost(level: Int): Int = if (level in 0 until MAX_LEVEL) costs[level] else -1

    fun canBuy(profile: PlayerProfile, track: UpgradeTrack): Boolean {
        val c = nextCost(profile.levelOf(track))
        return c > 0 && profile.warBonds >= c
    }

    fun tryBuy(profile: PlayerProfile, track: UpgradeTrack): Boolean {
        if (!canBuy(profile, track)) return false
        val lvl = profile.levelOf(track)
        profile.warBonds -= nextCost(lvl)
        profile.setLevel(track, lvl + 1)
        return true
    }

    fun computeEffectiveStats(profile: PlayerProfile): EffectiveTankStats {
        val e = profile.engineLevel.coerceIn(0, MAX_LEVEL)
        val t = profile.turretLevel.coerceIn(0, MAX_LEVEL)
        val r = profile.reloadLevel.coerceIn(0, MAX_LEVEL)
        val a = profile.armorLevel.coerceIn(0, MAX_LEVEL)

        return EffectiveTankStats(
            maxSpeed = 8.2f * (1f + 0.10f * e),
            accelForce = 18.0f * (1f + 0.10f * e),
            hullTurnRateRad = 2.05f * (1f + 0.08f * e),
            turretTraverseRad = 1.95f * (1f + 0.15f * t),
            reloadSeconds = max(0.65f, 2.05f * 0.92.pow(r).toFloat()),
            frontArmorMm = 90f * (1f + 0.14f * a),
            maxHealth = 240f * (1f + 0.15f * a)
        )
    }

    fun computeMissionReward(
        missionIndex: Int,
        missionTitle: String,
        victory: Boolean,
        kills: Int,
        totalEnemies: Int,
        baseReward: Int,
        bondsPerKill: Int,
        remainingHpRatio: Float
    ): MissionSummary {
        val killBonus = kills * bondsPerKill
        return if (victory) {
            val surv = (baseReward * 0.25f * remainingHpRatio.coerceIn(0f, 1f)).roundToInt()
            MissionSummary(true, missionIndex, missionTitle, kills, totalEnemies, baseReward, killBonus, surv)
        } else {
            MissionSummary(false, missionIndex, missionTitle, kills, totalEnemies, 0, killBonus, 0)
        }
    }
}
