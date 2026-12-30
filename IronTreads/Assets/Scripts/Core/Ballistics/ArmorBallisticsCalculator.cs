using System;
using IronTreads.Core.Math;

namespace IronTreads.Core.Ballistics
{
    public enum ShellKind
    {
        ArmorPiercing = 0,
        HighExplosive = 1
    }

    public enum ArmorZone
    {
        Front = 0,
        Side = 1,
        Rear = 2
    }

    public enum ImpactKind
    {
        Penetration = 0,
        Glancing = 1,
        Ricochet = 2,
        SplashOnly = 3
    }

    public readonly struct ShellBallisticsSpec
    {
        public readonly ShellKind Kind;
        public readonly float BaseDamage;
        public readonly float ArmorPenetrationMm;
        public readonly float AutoRicochetAngleDeg;
        public readonly float RicochetSpeedRetention;
        public readonly float SplashRadius;
        public readonly float CoverDamageMultiplier;

        public ShellBallisticsSpec(
            ShellKind kind,
            float baseDamage,
            float armorPenetrationMm,
            float autoRicochetAngleDeg,
            float ricochetSpeedRetention,
            float splashRadius,
            float coverDamageMultiplier)
        {
            Kind = kind;
            BaseDamage = baseDamage;
            ArmorPenetrationMm = armorPenetrationMm;
            AutoRicochetAngleDeg = autoRicochetAngleDeg;
            RicochetSpeedRetention = ricochetSpeedRetention;
            SplashRadius = splashRadius;
            CoverDamageMultiplier = coverDamageMultiplier;
        }

        public static ShellBallisticsSpec DefaultAP => new ShellBallisticsSpec(
            ShellKind.ArmorPiercing,
            baseDamage: 55f,
            armorPenetrationMm: 115f,
            autoRicochetAngleDeg: 65f,
            ricochetSpeedRetention: 0.62f,
            splashRadius: 0f,
            coverDamageMultiplier: 1.0f);

        public static ShellBallisticsSpec DefaultHE => new ShellBallisticsSpec(
            ShellKind.HighExplosive,
            baseDamage: 45f,
            armorPenetrationMm: 40f,
            autoRicochetAngleDeg: 82f,
            ricochetSpeedRetention: 0.35f,
            splashRadius: 4.8f,
            coverDamageMultiplier: 2.2f);
    }

    public readonly struct ArmorProfile
    {
        public readonly float FrontArmorMm;
        public readonly float SideMultiplier;
        public readonly float RearMultiplier;

        public ArmorProfile(float frontArmorMm, float sideMultiplier = 0.65f, float rearMultiplier = 0.40f)
        {
            FrontArmorMm = frontArmorMm;
            SideMultiplier = sideMultiplier;
            RearMultiplier = rearMultiplier;
        }

        public float GetZoneArmorMm(ArmorZone zone)
        {
            switch (zone)
            {
                case ArmorZone.Front: return FrontArmorMm;
                case ArmorZone.Side: return FrontArmorMm * SideMultiplier;
                case ArmorZone.Rear: return FrontArmorMm * RearMultiplier;
                default: return FrontArmorMm;
            }
        }
    }

    public readonly struct ImpactOutcome
    {
        public readonly ImpactKind Kind;
        public readonly float FinalDamage;
        public readonly float ImpactAngleDeg;
        public readonly float EffectiveArmorMm;
        public readonly ArmorZone Zone;
        public readonly Float3 ReflectedVelocity;

        public ImpactOutcome(
            ImpactKind kind,
            float finalDamage,
            float impactAngleDeg,
            float effectiveArmorMm,
            ArmorZone zone,
            Float3 reflectedVelocity)
        {
            Kind = kind;
            FinalDamage = finalDamage;
            ImpactAngleDeg = impactAngleDeg;
            EffectiveArmorMm = effectiveArmorMm;
            Zone = zone;
            ReflectedVelocity = reflectedVelocity;
        }
    }

    /// <summary>
    /// War-game armor angling, sloped thickness, ricochet reflection, and HE splash falloff calculator.
    /// </summary>
    public static class ArmorBallisticsCalculator
    {
        /// <summary>
        /// Classifies whether an impact struck the front, side, or rear arc of a tank hull.
        /// Uses the surface normal relative to the tank's world forward vector.
        /// </summary>
        public static ArmorZone ClassifyArmorZone(Float3 hullForward, Float3 hitNormal)
        {
            Float3 fwd = hullForward.PlanarXZ.Normalized;
            Float3 n = hitNormal.PlanarXZ.Normalized;
            if (fwd.SqrMagnitude < 1e-6f || n.SqrMagnitude < 1e-6f)
            {
                return ArmorZone.Front;
            }

            float alignment = Float3.Dot(fwd, n);
            if (alignment >= 0.55f)
            {
                return ArmorZone.Front;
            }
            if (alignment <= -0.55f)
            {
                return ArmorZone.Rear;
            }
            return ArmorZone.Side;
        }

        /// <summary>
        /// Evaluates a direct projectile hit against armored hull plating using the dot product
        /// between incoming shell velocity and the surface normal.
        /// </summary>
        public static ImpactOutcome EvaluateTankImpact(
            Float3 incomingVelocity,
            Float3 hitNormal,
            Float3 targetHullForward,
            ArmorProfile targetArmor,
            ShellBallisticsSpec shell)
        {
            Float3 velNorm = incomingVelocity.Normalized;
            Float3 n = hitNormal.Normalized;

            // Dot product between reversed incoming direction and hit normal yields cos(incidenceAngle).
            // 0 deg = perpendicular flat impact; 90 deg = parallel grazing shot.
            float cosIncidence = Float3.Clamp(Float3.Dot(-velNorm, n), 0f, 1f);
            float impactAngleDeg = (float)(System.Math.Acos(cosIncidence) * (180.0 / System.Math.PI));

            ArmorZone zone = ClassifyArmorZone(targetHullForward, n);
            float zoneBaseArmor = targetArmor.GetZoneArmorMm(zone);
            float effectiveArmor = zoneBaseArmor / System.Math.Max(cosIncidence, 0.10f);

            Float3 reflectedDir = Float3.Reflect(incomingVelocity, n);
            Float3 reflectedVel = reflectedDir * shell.RicochetSpeedRetention;

            // High-Explosive shells detonate on contact unless extreme graze; always deliver splash/spall.
            if (shell.Kind == ShellKind.HighExplosive)
            {
                if (shell.ArmorPenetrationMm >= effectiveArmor)
                {
                    return new ImpactOutcome(
                        ImpactKind.Penetration,
                        shell.BaseDamage,
                        impactAngleDeg,
                        effectiveArmor,
                        zone,
                        Float3.Zero);
                }

                // Non-penetrating HE causes reduced spall damage scaled by incidence & armor ratio
                float spallRatio = Float3.Clamp(0.25f + 0.35f * (shell.ArmorPenetrationMm / System.Math.Max(effectiveArmor, 1f)), 0.20f, 0.65f);
                return new ImpactOutcome(
                    ImpactKind.SplashOnly,
                    shell.BaseDamage * spallRatio,
                    impactAngleDeg,
                    effectiveArmor,
                    zone,
                    Float3.Zero);
            }

            // Armor-Piercing steep angle auto-ricochet check
            if (impactAngleDeg >= shell.AutoRicochetAngleDeg)
            {
                return new ImpactOutcome(
                    ImpactKind.Ricochet,
                    0f,
                    impactAngleDeg,
                    effectiveArmor,
                    zone,
                    reflectedVel);
            }

            // Full penetration
            if (shell.ArmorPenetrationMm >= effectiveArmor)
            {
                // Rear and side hits reward flanking slightly
                float zoneBonus = zone == ArmorZone.Rear ? 1.25f : (zone == ArmorZone.Side ? 1.10f : 1.0f);
                return new ImpactOutcome(
                    ImpactKind.Penetration,
                    shell.BaseDamage * zoneBonus,
                    impactAngleDeg,
                    effectiveArmor,
                    zone,
                    Float3.Zero);
            }

            // Partial / glancing blow vs non-penetrating bounce
            float penRatio = shell.ArmorPenetrationMm / System.Math.Max(effectiveArmor, 1f);
            if (penRatio < 0.65f)
            {
                return new ImpactOutcome(
                    ImpactKind.Ricochet,
                    0f,
                    impactAngleDeg,
                    effectiveArmor,
                    zone,
                    reflectedVel);
            }

            float glancingDamage = shell.BaseDamage * Float3.Lerp(0.15f, 0.60f, (penRatio - 0.65f) / 0.35f);
            return new ImpactOutcome(
                ImpactKind.Glancing,
                glancingDamage,
                impactAngleDeg,
                effectiveArmor,
                zone,
                reflectedVel);
        }

        /// <summary>
        /// Computes HE radial splash damage at a given distance from explosion center.
        /// </summary>
        public static float ComputeSplashDamage(float maxDamage, float splashRadius, float distance, bool isDestructibleCover)
        {
            if (splashRadius <= 0.001f || distance >= splashRadius)
            {
                return 0f;
            }

            float normalized = Float3.Clamp01(1f - (distance / splashRadius));
            // Smooth quadratic falloff keeps center hits deadly while edge hits chip reliably
            float falloff = normalized * (0.35f + 0.65f * normalized);
            float coverMult = isDestructibleCover ? 2.2f : 1.0f;
            return maxDamage * falloff * coverMult;
        }
    }
}
