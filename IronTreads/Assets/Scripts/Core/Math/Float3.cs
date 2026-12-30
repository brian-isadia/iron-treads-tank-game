using System;

namespace IronTreads.Core.Math
{
    /// <summary>
    /// Lightweight, engine-agnostic 3D vector for deterministic ballistics, AI, and vision math.
    /// Keeps IronTreads.Core completely independent of UnityEngine so unit tests run directly via dotnet.
    /// </summary>
    [Serializable]
    public readonly struct Float3 : IEquatable<Float3>
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public static readonly Float3 Zero = new Float3(0f, 0f, 0f);
        public static readonly Float3 Forward = new Float3(0f, 0f, 1f);
        public static readonly Float3 Up = new Float3(0f, 1f, 0f);
        public static readonly Float3 Right = new Float3(1f, 0f, 0f);

        public Float3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float SqrMagnitude => X * X + Y * Y + Z * Z;
        public float Magnitude => (float)System.Math.Sqrt(SqrMagnitude);

        public Float3 Normalized
        {
            get
            {
                float mag = Magnitude;
                if (mag > 1e-6f)
                {
                    float inv = 1f / mag;
                    return new Float3(X * inv, Y * inv, Z * inv);
                }
                return Zero;
            }
        }

        public Float3 PlanarXZ => new Float3(X, 0f, Z);

        public static float Dot(Float3 a, Float3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static Float3 Cross(Float3 a, Float3 b)
        {
            return new Float3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public static float Distance(Float3 a, Float3 b)
        {
            return (a - b).Magnitude;
        }

        public static float DistancePlanar(Float3 a, Float3 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return (float)System.Math.Sqrt(dx * dx + dz * dz);
        }

        public static Float3 Reflect(Float3 inDirection, Float3 inNormal)
        {
            Float3 n = inNormal.Normalized;
            float factor = -2f * Dot(n, inDirection);
            return new Float3(
                factor * n.X + inDirection.X,
                factor * n.Y + inDirection.Y,
                factor * n.Z + inDirection.Z);
        }

        public static Float3 RotateYDegrees(Float3 v, float degrees)
        {
            double rad = degrees * (System.Math.PI / 180.0);
            float cos = (float)System.Math.Cos(rad);
            float sin = (float)System.Math.Sin(rad);
            // Left-handed Y-up rotation matching Unity's coordinate convention
            return new Float3(
                v.X * cos + v.Z * sin,
                v.Y,
                -v.X * sin + v.Z * cos);
        }

        public static float SignedAngleYDegrees(Float3 from, Float3 to)
        {
            Float3 a = from.PlanarXZ.Normalized;
            Float3 b = to.PlanarXZ.Normalized;
            if (a.SqrMagnitude < 1e-6f || b.SqrMagnitude < 1e-6f)
            {
                return 0f;
            }

            float dot = Clamp(Dot(a, b), -1f, 1f);
            float angle = (float)(System.Math.Acos(dot) * (180.0 / System.Math.PI));
            float crossY = a.Z * b.X - a.X * b.Z;
            return crossY >= 0f ? angle : -angle;
        }

        public static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static float Clamp01(float value)
        {
            return Clamp(value, 0f, 1f);
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Clamp01(t);
        }

        public static Float3 operator +(Float3 a, Float3 b) => new Float3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Float3 operator -(Float3 a, Float3 b) => new Float3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Float3 operator -(Float3 a) => new Float3(-a.X, -a.Y, -a.Z);
        public static Float3 operator *(Float3 a, float d) => new Float3(a.X * d, a.Y * d, a.Z * d);
        public static Float3 operator *(float d, Float3 a) => new Float3(a.X * d, a.Y * d, a.Z * d);
        public static Float3 operator /(Float3 a, float d) => new Float3(a.X / d, a.Y / d, a.Z / d);

        public bool Equals(Float3 other)
        {
            return System.Math.Abs(X - other.X) < 1e-5f
                && System.Math.Abs(Y - other.Y) < 1e-5f
                && System.Math.Abs(Z - other.Z) < 1e-5f;
        }

        public override bool Equals(object obj) => obj is Float3 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public override string ToString() => $"({X:F2}, {Y:F2}, {Z:F2})";
    }
}
