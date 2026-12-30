using System;

namespace IronTreads.Core.Progression
{
    public readonly struct TankBaseStats
    {
        public readonly float MaxMoveSpeed;
        public readonly float AccelerationForce;
        public readonly float HullTurnTorque;
        public readonly float TurretTraverseDegPerSec;
        public readonly float ReloadSeconds;
        public readonly float FrontArmorMm;
        public readonly float MaxHealth;

        public TankBaseStats(
            float maxMoveSpeed = 7.5f,
            float accelerationForce = 120f,
            float hullTurnTorque = 65f,
            float turretTraverseDegPerSec = 95f,
            float reloadSeconds = 2.2f,
            float frontArmorMm = 85f,
            float maxHealth = 220f)
        {
            MaxMoveSpeed = maxMoveSpeed;
            AccelerationForce = accelerationForce;
            HullTurnTorque = hullTurnTorque;
            TurretTraverseDegPerSec = turretTraverseDegPerSec;
            ReloadSeconds = reloadSeconds;
            FrontArmorMm = frontArmorMm;
            MaxHealth = maxHealth;
        }

        public static TankBaseStats Default => new TankBaseStats(
            maxMoveSpeed: 7.5f,
            accelerationForce: 120f,
            hullTurnTorque: 65f,
            turretTraverseDegPerSec: 95f,
            reloadSeconds: 2.2f,
            frontArmorMm: 85f,
            maxHealth: 220f);
    }

    public readonly struct EffectiveTankStats
    {
        public readonly float MaxMoveSpeed;
        public readonly float AccelerationForce;
        public readonly float HullTurnTorque;
        public readonly float TurretTraverseDegPerSec;
        public readonly float ReloadSeconds;
        public readonly float FrontArmorMm;
        public readonly float MaxHealth;

        public EffectiveTankStats(
            float maxMoveSpeed,
            float accelerationForce,
            float hullTurnTorque,
            float turretTraverseDegPerSec,
            float reloadSeconds,
            float frontArmorMm,
            float maxHealth)
        {
            MaxMoveSpeed = maxMoveSpeed;
            AccelerationForce = accelerationForce;
            HullTurnTorque = hullTurnTorque;
            TurretTraverseDegPerSec = turretTraverseDegPerSec;
            ReloadSeconds = reloadSeconds;
            FrontArmorMm = frontArmorMm;
            MaxHealth = maxHealth;
        }
    }

    /// <summary>
    /// Deterministic Garage upgrade curves and War Bond cost calculator across 5 upgrade tiers.
    /// </summary>
    public static class TankStatsCalculator
    {
        public const int MaxUpgradeLevel = 5;
        private static readonly int[] TierCosts = { 150, 275, 450, 700, 1050 };

        public static int GetNextUpgradeCost(int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= MaxUpgradeLevel)
            {
                return -1;
            }
            return TierCosts[currentLevel];
        }

        public static bool CanPurchaseUpgrade(ProgressionSaveData save, TankUpgradeTrack track)
        {
            if (save == null) return false;
            int level = save.GetUpgradeLevel(track);
            int cost = GetNextUpgradeCost(level);
            return cost > 0 && save.warBonds >= cost;
        }

        public static bool TryPurchaseUpgrade(ProgressionSaveData save, TankUpgradeTrack track)
        {
            if (!CanPurchaseUpgrade(save, track))
            {
                return false;
            }

            int level = save.GetUpgradeLevel(track);
            int cost = GetNextUpgradeCost(level);
            save.warBonds -= cost;
            save.SetUpgradeLevel(track, level + 1);
            return true;
        }

        public static EffectiveTankStats ComputeEffectiveStats(TankBaseStats baseStats, ProgressionSaveData save)
        {
            int engineLvl = ClampLevel(save != null ? save.engineLevel : 0);
            int turretLvl = ClampLevel(save != null ? save.turretLevel : 0);
            int reloadLvl = ClampLevel(save != null ? save.reloadLevel : 0);
            int armorLvl = ClampLevel(save != null ? save.armorLevel : 0);

            float engineMult = 1f + 0.10f * engineLvl;
            float turretMult = 1f + 0.15f * turretLvl;
            float reloadMult = (float)System.Math.Pow(0.92, reloadLvl);
            float armorMult = 1f + 0.14f * armorLvl;
            float hpMult = 1f + 0.15f * armorLvl;

            return new EffectiveTankStats(
                maxMoveSpeed: baseStats.MaxMoveSpeed * engineMult,
                accelerationForce: baseStats.AccelerationForce * engineMult,
                hullTurnTorque: baseStats.HullTurnTorque * (1f + 0.08f * engineLvl),
                turretTraverseDegPerSec: baseStats.TurretTraverseDegPerSec * turretMult,
                reloadSeconds: System.Math.Max(0.65f, baseStats.ReloadSeconds * reloadMult),
                frontArmorMm: baseStats.FrontArmorMm * armorMult,
                maxHealth: baseStats.MaxHealth * hpMult);
        }

        private static int ClampLevel(int lvl)
        {
            if (lvl < 0) return 0;
            if (lvl > MaxUpgradeLevel) return MaxUpgradeLevel;
            return lvl;
        }
    }
}
