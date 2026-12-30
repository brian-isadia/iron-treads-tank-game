using IronTreads.Core.Ballistics;
using UnityEngine;

namespace IronTreads.Runtime.Combat
{
    public readonly struct BallisticHitInfo
    {
        public readonly Vector3 HitPoint;
        public readonly Vector3 HitNormal;
        public readonly Vector3 IncomingVelocity;
        public readonly ShellBallisticsSpec ShellSpec;
        public readonly CombatTeam AttackerTeam;
        public readonly int AttackerInstanceId;

        public BallisticHitInfo(
            Vector3 hitPoint,
            Vector3 hitNormal,
            Vector3 incomingVelocity,
            ShellBallisticsSpec shellSpec,
            CombatTeam attackerTeam,
            int attackerInstanceId)
        {
            HitPoint = hitPoint;
            HitNormal = hitNormal;
            IncomingVelocity = incomingVelocity;
            ShellSpec = shellSpec;
            AttackerTeam = attackerTeam;
            AttackerInstanceId = attackerInstanceId;
        }
    }

    public interface IDamageable
    {
        CombatTeam Team { get; }
        bool IsAlive { get; }
        ImpactOutcome ApplyBallisticHit(in BallisticHitInfo hit);
        void ApplySplashDamage(float rawDamage, Vector3 explosionOrigin, CombatTeam attackerTeam);
    }
}
