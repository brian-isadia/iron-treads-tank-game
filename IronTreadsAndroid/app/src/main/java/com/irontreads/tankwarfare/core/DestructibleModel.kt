package com.irontreads.tankwarfare.core

import kotlin.math.max

enum class CoverKind(
    val displayName: String,
    val maxHealth: Float,
    val apMult: Float,
    val heMult: Float,
    val heightMeters: Float
) {
    WOODEN_CRATE("Wooden Crate", 60f, 1.15f, 2.4f, 1.4f),
    SANDBAGS("Sandbags", 150f, 0.75f, 2.15f, 1.3f),
    BRICK_WALL("Brick Wall", 280f, 0.85f, 2.25f, 2.2f)
}

enum class CoverStage {
    INTACT,
    DAMAGED,
    CRITICAL,
    DESTROYED
}

data class CoverDamageOutcome(
    val appliedDamage: Float,
    val remainingHealth: Float,
    val stageChanged: Boolean,
    val justDestroyed: Boolean,
    val currentStage: CoverStage
)

class DestructibleModel(val kind: CoverKind) {
    val maxHealth: Float = kind.maxHealth
    var currentHealth: Float = maxHealth
        private set
    var stage: CoverStage = CoverStage.INTACT
        private set
    val isDestroyed: Boolean get() = stage == CoverStage.DESTROYED
    val healthRatio: Float get() = if (maxHealth > 0f) currentHealth / maxHealth else 0f

    fun applyDamage(rawDamage: Float): CoverDamageOutcome {
        val prev = stage
        if (isDestroyed || rawDamage <= 0f) {
            return CoverDamageOutcome(0f, currentHealth, stageChanged = false, justDestroyed = false, currentStage = prev)
        }
        val before = currentHealth
        currentHealth = max(0f, currentHealth - rawDamage)
        stage = evaluateStage(currentHealth, maxHealth)
        return CoverDamageOutcome(
            appliedDamage = before - currentHealth,
            remainingHealth = currentHealth,
            stageChanged = prev != stage,
            justDestroyed = prev != CoverStage.DESTROYED && stage == CoverStage.DESTROYED,
            currentStage = stage
        )
    }

    companion object {
        fun evaluateStage(hp: Float, maxHp: Float): CoverStage {
            if (hp <= 0f || maxHp <= 0f) return CoverStage.DESTROYED
            val r = hp / maxHp
            return when {
                r > 0.66f -> CoverStage.INTACT
                r > 0.33f -> CoverStage.DAMAGED
                else -> CoverStage.CRITICAL
            }
        }
    }
}
