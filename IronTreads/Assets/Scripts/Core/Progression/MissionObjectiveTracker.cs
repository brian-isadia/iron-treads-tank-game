using System;

namespace IronTreads.Core.Progression
{
    public enum MissionOutcomeState
    {
        InProgress = 0,
        Victory = 1,
        Defeat = 2
    }

    public readonly struct MissionRewardSummary
    {
        public readonly MissionOutcomeState Outcome;
        public readonly int EnemiesDestroyed;
        public readonly int TotalEnemies;
        public readonly int BaseMissionReward;
        public readonly int KillBonus;
        public readonly int SurvivalBonus;
        public readonly int TotalWarBondsEarned;

        public MissionRewardSummary(
            MissionOutcomeState outcome,
            int enemiesDestroyed,
            int totalEnemies,
            int baseMissionReward,
            int killBonus,
            int survivalBonus)
        {
            Outcome = outcome;
            EnemiesDestroyed = enemiesDestroyed;
            TotalEnemies = totalEnemies;
            BaseMissionReward = baseMissionReward;
            KillBonus = killBonus;
            SurvivalBonus = survivalBonus;
            TotalWarBondsEarned = baseMissionReward + killBonus + survivalBonus;
        }
    }

    /// <summary>
    /// Tracks skirmish mission progress, victory/defeat conditions, and War Bond payouts.
    /// </summary>
    public sealed class MissionObjectiveTracker
    {
        public int MissionIndex { get; }
        public int TotalEnemies { get; }
        public int EnemiesDestroyed { get; private set; }
        public int BaseRewardBonds { get; }
        public int BondsPerKill { get; }
        public MissionOutcomeState State { get; private set; } = MissionOutcomeState.InProgress;

        public MissionObjectiveTracker(int missionIndex, int totalEnemies, int baseRewardBonds, int bondsPerKill = 45)
        {
            if (totalEnemies <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalEnemies), "Mission must have at least one enemy.");
            }

            MissionIndex = missionIndex;
            TotalEnemies = totalEnemies;
            BaseRewardBonds = System.Math.Max(0, baseRewardBonds);
            BondsPerKill = System.Math.Max(0, bondsPerKill);
        }

        public MissionOutcomeState RegisterEnemyDestroyed()
        {
            if (State != MissionOutcomeState.InProgress)
            {
                return State;
            }

            EnemiesDestroyed = System.Math.Min(TotalEnemies, EnemiesDestroyed + 1);
            if (EnemiesDestroyed >= TotalEnemies)
            {
                State = MissionOutcomeState.Victory;
            }
            return State;
        }

        public MissionOutcomeState RegisterPlayerDestroyed()
        {
            if (State == MissionOutcomeState.InProgress)
            {
                State = MissionOutcomeState.Defeat;
            }
            return State;
        }

        public MissionRewardSummary ComputeReward(float remainingPlayerHpRatio)
        {
            float clampedHp = remainingPlayerHpRatio < 0f ? 0f : (remainingPlayerHpRatio > 1f ? 1f : remainingPlayerHpRatio);
            int killBonus = EnemiesDestroyed * BondsPerKill;

            if (State == MissionOutcomeState.Victory)
            {
                int survivalBonus = (int)System.Math.Round(BaseRewardBonds * 0.25f * clampedHp);
                return new MissionRewardSummary(
                    MissionOutcomeState.Victory,
                    EnemiesDestroyed,
                    TotalEnemies,
                    BaseRewardBonds,
                    killBonus,
                    survivalBonus);
            }

            // Salvage payout on defeat so the player can still upgrade in Garage after tough fights
            return new MissionRewardSummary(
                State,
                EnemiesDestroyed,
                TotalEnemies,
                baseMissionReward: 0,
                killBonus: killBonus,
                survivalBonus: 0);
        }
    }
}
