using IronTreads.Core.Math;
using UnityEngine;

namespace IronTreads.Runtime
{
    public enum CombatTeam
    {
        Player = 0,
        Enemy = 1,
        Neutral = 2
    }

    public static class GameLayers
    {
        public const string Ground = "Ground";
        public const string PlayerTank = "PlayerTank";
        public const string EnemyTank = "EnemyTank";
        public const string Cover = "Cover";
        public const string Projectile = "Projectile";
    }

    public static class GameTags
    {
        public const string Player = "Player";
        public const string Enemy = "Enemy";
        public const string Cover = "Cover";
        public const string Projectile = "Projectile";
    }

    public static class CoreBridge
    {
        public static Float3 ToFloat3(this Vector3 v)
        {
            return new Float3(v.x, v.y, v.z);
        }

        public static Vector3 ToVector3(this Float3 f)
        {
            return new Vector3(f.X, f.Y, f.Z);
        }
    }
}
