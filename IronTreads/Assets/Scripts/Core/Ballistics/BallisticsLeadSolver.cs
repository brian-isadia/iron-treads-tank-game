using System;
using IronTreads.Core.Math;

namespace IronTreads.Core.Ballistics
{
    /// <summary>
    /// Computes ballistic intercept aim points so enemy tanks lead moving targets based on velocity.
    /// </summary>
    public static class BallisticsLeadSolver
    {
        /// <summary>
        /// Solves ||(targetPos - shooterPos) + targetVelocity * t|| = projectileSpeed * t for smallest positive t.
        /// Falls back to direct target position when no valid intercept exists.
        /// </summary>
        public static Float3 SolveInterceptPoint(
            Float3 shooterPos,
            Float3 targetPos,
            Float3 targetVelocity,
            float projectileSpeed,
            float maxLeadTimeSeconds = 3.5f)
        {
            if (projectileSpeed <= 0.01f)
            {
                return targetPos;
            }

            Float3 displacement = (targetPos - shooterPos).PlanarXZ;
            Float3 vel = targetVelocity.PlanarXZ;

            if (vel.SqrMagnitude < 0.0001f)
            {
                return targetPos;
            }

            float a = Float3.Dot(vel, vel) - projectileSpeed * projectileSpeed;
            float b = 2f * Float3.Dot(displacement, vel);
            float c = Float3.Dot(displacement, displacement);

            float t;
            if (System.Math.Abs(a) < 1e-4f)
            {
                if (System.Math.Abs(b) < 1e-4f)
                {
                    return targetPos;
                }
                t = -c / b;
            }
            else
            {
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0f)
                {
                    // Target faster than shell in receding direction; approximate using current distance flight time
                    t = Float3.Clamp(displacement.Magnitude / projectileSpeed, 0f, maxLeadTimeSeconds);
                }
                else
                {
                    float sqrtDisc = (float)System.Math.Sqrt(discriminant);
                    float t1 = (-b - sqrtDisc) / (2f * a);
                    float t2 = (-b + sqrtDisc) / (2f * a);

                    if (t1 > 0f && t2 > 0f)
                    {
                        t = System.Math.Min(t1, t2);
                    }
                    else if (t1 > 0f)
                    {
                        t = t1;
                    }
                    else if (t2 > 0f)
                    {
                        t = t2;
                    }
                    else
                    {
                        t = 0f;
                    }
                }
            }

            t = Float3.Clamp(t, 0f, maxLeadTimeSeconds);
            return new Float3(
                targetPos.X + vel.X * t,
                targetPos.Y,
                targetPos.Z + vel.Z * t);
        }
    }
}
