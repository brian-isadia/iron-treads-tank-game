using IronTreads.Core.Ballistics;
using IronTreads.Core.Math;

namespace IronTreads.Core.AI
{
    public enum TankAiState
    {
        Patrol = 0,
        AlertInvestigate = 1,
        Engage = 2,
        RetreatTakeCover = 3
    }

    public readonly struct TankAiConfig
    {
        public readonly float SightRange;
        public readonly float HearingRange;
        public readonly float PreferredMinRange;
        public readonly float PreferredMaxRange;
        public readonly float RetreatHealthRatio;
        public readonly float AlertDurationSeconds;
        public readonly float LostSightMemorySeconds;
        public readonly float HullAnglingDegrees;
        public readonly float WaypointArrivalRadius;
        public readonly float ProjectileSpeed;
        public readonly float FireAlignmentToleranceDeg;

        public TankAiConfig(
            float sightRange = 28f,
            float hearingRange = 34f,
            float preferredMinRange = 13f,
            float preferredMaxRange = 21f,
            float retreatHealthRatio = 0.25f,
            float alertDurationSeconds = 6f,
            float lostSightMemorySeconds = 3.5f,
            float hullAnglingDegrees = 32f,
            float waypointArrivalRadius = 2.5f,
            float projectileSpeed = 38f,
            float fireAlignmentToleranceDeg = 10f)
        {
            SightRange = sightRange;
            HearingRange = hearingRange;
            PreferredMinRange = preferredMinRange;
            PreferredMaxRange = preferredMaxRange;
            RetreatHealthRatio = retreatHealthRatio;
            AlertDurationSeconds = alertDurationSeconds;
            LostSightMemorySeconds = lostSightMemorySeconds;
            HullAnglingDegrees = hullAnglingDegrees;
            WaypointArrivalRadius = waypointArrivalRadius;
            ProjectileSpeed = projectileSpeed;
            FireAlignmentToleranceDeg = fireAlignmentToleranceDeg;
        }

        public static TankAiConfig Default => new TankAiConfig(
            sightRange: 28f,
            hearingRange: 34f,
            preferredMinRange: 13f,
            preferredMaxRange: 21f,
            retreatHealthRatio: 0.25f,
            alertDurationSeconds: 6f,
            lostSightMemorySeconds: 3.5f,
            hullAnglingDegrees: 32f,
            waypointArrivalRadius: 2.5f,
            projectileSpeed: 38f,
            fireAlignmentToleranceDeg: 10f);
    }

    public readonly struct TankAiPerception
    {
        public readonly Float3 SelfPosition;
        public readonly Float3 SelfForward;
        public readonly Float3 TurretForward;
        public readonly float HealthRatio;
        public readonly bool PlayerAlive;
        public readonly bool HasLineOfSightToPlayer;
        public readonly Float3 PlayerPosition;
        public readonly Float3 PlayerVelocity;
        public readonly bool HasRecentNoise;
        public readonly Float3 NoisePosition;
        public readonly bool HasIntactCover;
        public readonly Float3 BestCoverRetreatPosition;

        public TankAiPerception(
            Float3 selfPosition,
            Float3 selfForward,
            Float3 turretForward,
            float healthRatio,
            bool playerAlive,
            bool hasLineOfSightToPlayer,
            Float3 playerPosition,
            Float3 playerVelocity,
            bool hasRecentNoise,
            Float3 noisePosition,
            bool hasIntactCover,
            Float3 bestCoverRetreatPosition)
        {
            SelfPosition = selfPosition;
            SelfForward = selfForward;
            TurretForward = turretForward;
            HealthRatio = healthRatio;
            PlayerAlive = playerAlive;
            HasLineOfSightToPlayer = hasLineOfSightToPlayer;
            PlayerPosition = playerPosition;
            PlayerVelocity = playerVelocity;
            HasRecentNoise = hasRecentNoise;
            NoisePosition = noisePosition;
            HasIntactCover = hasIntactCover;
            BestCoverRetreatPosition = bestCoverRetreatPosition;
        }
    }

    public readonly struct TankAiCommand
    {
        public readonly TankAiState State;
        public readonly bool HasMoveDestination;
        public readonly Float3 MoveDestination;
        public readonly bool ShouldHoldAndAngleHull;
        public readonly Float3 DesiredHullForward;
        public readonly Float3 AimWorldPoint;
        public readonly bool RequestFire;
        public readonly ShellKind RecommendedShell;

        public TankAiCommand(
            TankAiState state,
            bool hasMoveDestination,
            Float3 moveDestination,
            bool shouldHoldAndAngleHull,
            Float3 desiredHullForward,
            Float3 aimWorldPoint,
            bool requestFire,
            ShellKind recommendedShell)
        {
            State = state;
            HasMoveDestination = hasMoveDestination;
            MoveDestination = moveDestination;
            ShouldHoldAndAngleHull = shouldHoldAndAngleHull;
            DesiredHullForward = desiredHullForward;
            AimWorldPoint = aimWorldPoint;
            RequestFire = requestFire;
            RecommendedShell = recommendedShell;
        }
    }
}
