using System;

namespace IronTreads.Core.Destructibles
{
    public enum CoverMaterialKind
    {
        WoodenCrate = 0,
        Sandbags = 1,
        BrickWall = 2
    }

    public enum CoverDamageStage
    {
        Intact = 0,
        Damaged = 1,
        Critical = 2,
        Destroyed = 3
    }

    public readonly struct CoverDamageResult
    {
        public readonly float AppliedDamage;
        public readonly float RemainingHealth;
        public readonly CoverDamageStage PreviousStage;
        public readonly CoverDamageStage CurrentStage;
        public readonly bool StageChanged;
        public readonly bool JustDestroyed;

        public CoverDamageResult(
            float appliedDamage,
            float remainingHealth,
            CoverDamageStage previousStage,
            CoverDamageStage currentStage)
        {
            AppliedDamage = appliedDamage;
            RemainingHealth = remainingHealth;
            PreviousStage = previousStage;
            CurrentStage = currentStage;
            StageChanged = previousStage != currentStage;
            JustDestroyed = previousStage != CoverDamageStage.Destroyed && currentStage == CoverDamageStage.Destroyed;
        }
    }

    /// <summary>
    /// Tracks destructible cover health and deterministic visual threshold transitions:
    /// Intact (>66%), Damaged (33%..66%), Critical (1%..33%), Destroyed (0%).
    /// </summary>
    public sealed class DestructibleHealthModel
    {
        public float MaxHealth { get; }
        public float CurrentHealth { get; private set; }
        public CoverMaterialKind MaterialKind { get; }
        public CoverDamageStage Stage { get; private set; }
        public bool IsDestroyed => Stage == CoverDamageStage.Destroyed;
        public float HealthRatio => MaxHealth > 0f ? CurrentHealth / MaxHealth : 0f;

        public DestructibleHealthModel(float maxHealth, CoverMaterialKind materialKind)
        {
            if (maxHealth <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth), "Cover maxHealth must be positive.");
            }

            MaxHealth = maxHealth;
            CurrentHealth = maxHealth;
            MaterialKind = materialKind;
            Stage = CoverDamageStage.Intact;
        }

        public CoverDamageResult ApplyDamage(float rawDamage)
        {
            CoverDamageStage prev = Stage;
            if (IsDestroyed || rawDamage <= 0f)
            {
                return new CoverDamageResult(0f, CurrentHealth, prev, prev);
            }

            float before = CurrentHealth;
            CurrentHealth = System.Math.Max(0f, CurrentHealth - rawDamage);
            Stage = EvaluateStage(CurrentHealth, MaxHealth);

            return new CoverDamageResult(before - CurrentHealth, CurrentHealth, prev, Stage);
        }

        public static CoverDamageStage EvaluateStage(float currentHealth, float maxHealth)
        {
            if (currentHealth <= 0f || maxHealth <= 0f)
            {
                return CoverDamageStage.Destroyed;
            }

            float ratio = currentHealth / maxHealth;
            if (ratio > 0.66f)
            {
                return CoverDamageStage.Intact;
            }
            if (ratio > 0.33f)
            {
                return CoverDamageStage.Damaged;
            }
            return CoverDamageStage.Critical;
        }
    }
}
