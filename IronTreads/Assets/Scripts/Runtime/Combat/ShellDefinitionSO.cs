using IronTreads.Core.Ballistics;
using UnityEngine;

namespace IronTreads.Runtime.Combat
{
    /// <summary>
    /// ScriptableObject defining an AP or HE tank shell's trajectory, penetration, ricochet, and splash behavior.
    /// </summary>
    [CreateAssetMenu(fileName = "ShellDefinition", menuName = "Iron Treads/Combat/Shell Definition")]
    public sealed class ShellDefinitionSO : ScriptableObject
    {
        public string displayName = "AP Shell";
        public string shortCode = "AP";
        public ShellKind shellKind = ShellKind.ArmorPiercing;

        [Header("Trajectory")]
        public float muzzleSpeed = 42f;
        public float gravityScale = 1.4f;
        public float maxLifetimeSeconds = 4.0f;
        public int maxRicochetBounces = 1;

        [Header("Ballistics & Armor Angling")]
        public float baseDamage = 55f;
        public float armorPenetrationMm = 115f;
        [Range(40f, 88f)] public float autoRicochetAngleDeg = 65f;
        [Range(0.2f, 0.9f)] public float ricochetSpeedRetention = 0.62f;

        [Header("HE Splash & Cover")]
        public float splashRadius = 0f;
        public float coverDamageMultiplier = 1.0f;

        [Header("Visuals & Noise")]
        public Color shellTint = new Color(1f, 0.85f, 0.35f, 1f);
        public float fireNoiseRadius = 32f;
        public float impactNoiseRadius = 26f;

        public ShellBallisticsSpec ToBallisticsSpec()
        {
            return new ShellBallisticsSpec(
                shellKind,
                baseDamage,
                armorPenetrationMm,
                autoRicochetAngleDeg,
                ricochetSpeedRetention,
                splashRadius,
                coverDamageMultiplier);
        }
    }
}
