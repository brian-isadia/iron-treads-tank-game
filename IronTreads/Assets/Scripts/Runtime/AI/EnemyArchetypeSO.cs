using IronTreads.Core.AI;
using UnityEngine;

namespace IronTreads.Runtime.AI
{
    /// <summary>
    /// ScriptableObject preset for Light Scout, Medium Line, and Heavy Siege enemy tank classes.
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyArchetype", menuName = "Iron Treads/AI/Enemy Archetype")]
    public sealed class EnemyArchetypeSO : ScriptableObject
    {
        public string archetypeName = "Medium Tank";
        public Color hullTint = new Color(0.55f, 0.24f, 0.22f, 1f);
        public float visualScale = 1.0f;

        [Header("Survivability & Mobility")]
        public float maxHealth = 160f;
        public float frontArmorMm = 80f;
        public float maxMoveSpeed = 6.2f;
        public float accelerationForce = 105f;
        public float hullTurnTorque = 58f;
        public float turretTraverseDegPerSec = 78f;
        public float reloadSeconds = 2.8f;

        [Header("Tactical AI Parameters")]
        public float sightRange = 28f;
        public float hearingRange = 36f;
        public float preferredMinRange = 13f;
        public float preferredMaxRange = 21f;
        [Range(0.10f, 0.40f)] public float retreatHealthRatio = 0.25f;
        public float alertDurationSeconds = 6f;
        public float lostSightMemorySeconds = 3.5f;
        [Range(15f, 45f)] public float hullAnglingDegrees = 32f;
        public float fireAlignmentToleranceDeg = 10f;

        public TankAiConfig ToAiConfig(float projectileSpeed)
        {
            return new TankAiConfig(
                sightRange,
                hearingRange,
                preferredMinRange,
                preferredMaxRange,
                retreatHealthRatio,
                alertDurationSeconds,
                lostSightMemorySeconds,
                hullAnglingDegrees,
                waypointArrivalRadius: 2.5f,
                projectileSpeed: projectileSpeed,
                fireAlignmentToleranceDeg: fireAlignmentToleranceDeg);
        }
    }
}
