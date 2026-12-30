using System;
using System.Collections.Generic;
using IronTreads.Core.Ballistics;
using IronTreads.Core.Math;

namespace IronTreads.Core.AI
{
    /// <summary>
    /// Four-state tactical enemy tank FSM:
    /// 1. Patrol (waypoint loop)
    /// 2. AlertInvestigate (orient turret & investigate explosion/gunfire)
    /// 3. Engage (maintain optimal range, diamond-angle hull ~32 deg, lead moving target)
    /// 4. RetreatTakeCover (seek intact cover when HP drops below 25%)
    /// </summary>
    public sealed class TankAiStateMachine
    {
        private readonly TankAiConfig _config;
        private readonly Float3[] _waypoints;
        private int _waypointIndex;
        private float _alertTimer;
        private float _timeSinceLastSight;
        private float _patrolScanPhase;
        private Float3 _investigateTarget;
        private Float3 _lastKnownPlayerPos;
        private Float3 _lastKnownPlayerVel;
        private bool _hasLastKnownPlayer;

        public TankAiState CurrentState { get; private set; }
        public int CurrentWaypointIndex => _waypointIndex;
        public Float3 InvestigateTarget => _investigateTarget;

        public TankAiStateMachine(TankAiConfig config, Float3[] waypoints)
        {
            _config = config;
            _waypoints = waypoints ?? Array.Empty<Float3>();
            CurrentState = TankAiState.Patrol;
            _timeSinceLastSight = float.MaxValue;
        }

        public TankAiCommand Tick(in TankAiPerception perception, float deltaTime)
        {
            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            _patrolScanPhase += deltaTime;

            bool spottedPlayer = perception.PlayerAlive
                && perception.HasLineOfSightToPlayer
                && Float3.DistancePlanar(perception.SelfPosition, perception.PlayerPosition) <= _config.SightRange;

            if (spottedPlayer)
            {
                _lastKnownPlayerPos = perception.PlayerPosition;
                _lastKnownPlayerVel = perception.PlayerVelocity;
                _hasLastKnownPlayer = true;
                _timeSinceLastSight = 0f;
            }
            else if (_hasLastKnownPlayer)
            {
                _timeSinceLastSight += deltaTime;
            }

            // State Transitions
            if (!perception.PlayerAlive)
            {
                CurrentState = TankAiState.Patrol;
                _hasLastKnownPlayer = false;
            }
            else if (perception.HealthRatio < _config.RetreatHealthRatio && perception.HasIntactCover)
            {
                CurrentState = TankAiState.RetreatTakeCover;
            }
            else if (spottedPlayer)
            {
                CurrentState = TankAiState.Engage;
            }
            else if (CurrentState == TankAiState.Engage)
            {
                if (_timeSinceLastSight > _config.LostSightMemorySeconds)
                {
                    CurrentState = TankAiState.AlertInvestigate;
                    _investigateTarget = _lastKnownPlayerPos;
                    _alertTimer = _config.AlertDurationSeconds;
                }
            }
            else if (CurrentState == TankAiState.RetreatTakeCover)
            {
                if (!perception.HasIntactCover)
                {
                    CurrentState = spottedPlayer ? TankAiState.Engage : TankAiState.Patrol;
                }
            }
            else if (perception.HasRecentNoise
                && Float3.DistancePlanar(perception.SelfPosition, perception.NoisePosition) <= _config.HearingRange)
            {
                CurrentState = TankAiState.AlertInvestigate;
                _investigateTarget = perception.NoisePosition;
                _alertTimer = _config.AlertDurationSeconds;
            }
            else if (CurrentState == TankAiState.AlertInvestigate)
            {
                _alertTimer -= deltaTime;
                if (_alertTimer <= 0f)
                {
                    CurrentState = TankAiState.Patrol;
                }
            }

            // State Behaviors
            switch (CurrentState)
            {
                case TankAiState.Patrol:
                    return BuildPatrolCommand(in perception);
                case TankAiState.AlertInvestigate:
                    return BuildAlertCommand(in perception);
                case TankAiState.Engage:
                    return BuildEngageCommand(in perception, spottedPlayer);
                case TankAiState.RetreatTakeCover:
                    return BuildRetreatCommand(in perception, spottedPlayer);
                default:
                    return BuildPatrolCommand(in perception);
            }
        }

        private TankAiCommand BuildPatrolCommand(in TankAiPerception p)
        {
            bool hasDest = _waypoints.Length > 0;
            Float3 dest = p.SelfPosition;

            if (hasDest)
            {
                dest = _waypoints[_waypointIndex];
                if (Float3.DistancePlanar(p.SelfPosition, dest) <= _config.WaypointArrivalRadius)
                {
                    _waypointIndex = (_waypointIndex + 1) % _waypoints.Length;
                    dest = _waypoints[_waypointIndex];
                }
            }

            // Gentle turret scan left & right while patrolling
            float sweepDeg = (float)System.Math.Sin(_patrolScanPhase * 0.9f) * 30f;
            Float3 scanDir = Float3.RotateYDegrees(p.SelfForward.PlanarXZ.Normalized, sweepDeg);
            if (scanDir.SqrMagnitude < 1e-4f)
            {
                scanDir = Float3.Forward;
            }
            Float3 aimPoint = p.SelfPosition + scanDir * 15f;

            return new TankAiCommand(
                TankAiState.Patrol,
                hasDest,
                dest,
                shouldHoldAndAngleHull: false,
                desiredHullForward: p.SelfForward,
                aimWorldPoint: aimPoint,
                requestFire: false,
                recommendedShell: ShellKind.ArmorPiercing);
        }

        private TankAiCommand BuildAlertCommand(in TankAiPerception p)
        {
            float dist = Float3.DistancePlanar(p.SelfPosition, _investigateTarget);
            bool shouldApproach = dist > _config.PreferredMinRange * 0.8f;

            return new TankAiCommand(
                TankAiState.AlertInvestigate,
                hasMoveDestination: shouldApproach,
                moveDestination: _investigateTarget,
                shouldHoldAndAngleHull: !shouldApproach,
                desiredHullForward: ComputeDiamondAngledHullForward(p.SelfPosition, p.SelfForward, _investigateTarget),
                aimWorldPoint: _investigateTarget,
                requestFire: false,
                recommendedShell: ShellKind.ArmorPiercing);
        }

        private TankAiCommand BuildEngageCommand(in TankAiPerception p, bool hasDirectSight)
        {
            Float3 targetPos = hasDirectSight ? p.PlayerPosition : _lastKnownPlayerPos;
            Float3 targetVel = hasDirectSight ? p.PlayerVelocity : _lastKnownPlayerVel;

            Float3 toTarget = (targetPos - p.SelfPosition).PlanarXZ;
            float dist = toTarget.Magnitude;
            Float3 dirToTarget = dist > 1e-4f ? toTarget / dist : p.SelfForward.PlanarXZ.Normalized;

            bool hasMoveDest = false;
            Float3 moveDest = p.SelfPosition;
            bool holdAndAngle = false;

            if (!hasDirectSight)
            {
                // Advance toward last known position to re-establish line of sight
                hasMoveDest = true;
                moveDest = targetPos;
            }
            else if (dist > _config.PreferredMaxRange)
            {
                // Close distance to optimal firing envelope
                hasMoveDest = true;
                float idealDist = (_config.PreferredMinRange + _config.PreferredMaxRange) * 0.5f;
                moveDest = targetPos - dirToTarget * idealDist;
            }
            else if (dist < _config.PreferredMinRange)
            {
                // Reverse / pull back to avoid getting flanked at point-blank
                hasMoveDest = true;
                moveDest = p.SelfPosition - dirToTarget * (_config.PreferredMinRange - dist + 3f);
            }
            else
            {
                // Inside optimal firing band: stop and angle hull ~32 degrees to bounce player AP shells
                holdAndAngle = true;
            }

            Float3 angledHullFwd = ComputeDiamondAngledHullForward(p.SelfPosition, p.SelfForward, targetPos);
            Float3 leadPoint = BallisticsLeadSolver.SolveInterceptPoint(
                p.SelfPosition,
                targetPos,
                targetVel,
                _config.ProjectileSpeed);

            Float3 aimDir = (leadPoint - p.SelfPosition).PlanarXZ.Normalized;
            float aimErrorDeg = System.Math.Abs(Float3.SignedAngleYDegrees(p.TurretForward, aimDir));
            bool requestFire = hasDirectSight && aimErrorDeg <= _config.FireAlignmentToleranceDeg;

            // Choose HE if player is nearly stationary behind cover edge, AP for moving armor duels
            ShellKind shell = (targetVel.PlanarXZ.Magnitude < 1.2f && dist > 18f)
                ? ShellKind.HighExplosive
                : ShellKind.ArmorPiercing;

            return new TankAiCommand(
                TankAiState.Engage,
                hasMoveDest,
                moveDest,
                holdAndAngle,
                angledHullFwd,
                leadPoint,
                requestFire,
                shell);
        }

        private TankAiCommand BuildRetreatCommand(in TankAiPerception p, bool hasDirectSight)
        {
            float distToCover = Float3.DistancePlanar(p.SelfPosition, p.BestCoverRetreatPosition);
            bool atCover = distToCover <= 2.2f;

            Float3 threatPos = hasDirectSight ? p.PlayerPosition : _lastKnownPlayerPos;
            Float3 leadPoint = hasDirectSight
                ? BallisticsLeadSolver.SolveInterceptPoint(p.SelfPosition, p.PlayerPosition, p.PlayerVelocity, _config.ProjectileSpeed)
                : threatPos;

            Float3 aimDir = (leadPoint - p.SelfPosition).PlanarXZ.Normalized;
            float aimErrorDeg = System.Math.Abs(Float3.SignedAngleYDegrees(p.TurretForward, aimDir));

            // Fire defensively while retreating or holding cover if turret is aligned and sight is clear
            bool requestFire = hasDirectSight && aimErrorDeg <= _config.FireAlignmentToleranceDeg;

            return new TankAiCommand(
                TankAiState.RetreatTakeCover,
                hasMoveDestination: !atCover,
                moveDestination: p.BestCoverRetreatPosition,
                shouldHoldAndAngleHull: atCover,
                desiredHullForward: ComputeDiamondAngledHullForward(p.SelfPosition, p.SelfForward, threatPos),
                aimWorldPoint: leadPoint,
                requestFire: requestFire,
                recommendedShell: ShellKind.ArmorPiercing);
        }

        /// <summary>
        /// Computes a ~32 degree diamond-angled hull heading toward the threat to maximize sloped armor ricochets.
        /// Picks whichever side (+angle or -angle) requires less hull rotation.
        /// </summary>
        public Float3 ComputeDiamondAngledHullForward(Float3 selfPos, Float3 selfForward, Float3 threatPos)
        {
            Float3 toThreat = (threatPos - selfPos).PlanarXZ.Normalized;
            if (toThreat.SqrMagnitude < 1e-5f)
            {
                return selfForward.PlanarXZ.Normalized;
            }

            Float3 leftAngle = Float3.RotateYDegrees(toThreat, -_config.HullAnglingDegrees);
            Float3 rightAngle = Float3.RotateYDegrees(toThreat, _config.HullAnglingDegrees);

            Float3 curFwd = selfForward.PlanarXZ.Normalized;
            float leftAlign = Float3.Dot(curFwd, leftAngle);
            float rightAlign = Float3.Dot(curFwd, rightAngle);

            return leftAlign >= rightAlign ? leftAngle : rightAngle;
        }

        /// <summary>
        /// Selects the best retreat hide-point behind an intact cover obstacle opposite the player threat vector.
        /// </summary>
        public static bool TrySelectBestRetreatCover(
            Float3 selfPos,
            Float3 threatPos,
            IReadOnlyList<Float3> intactCoverCenters,
            float standOffDistance,
            out Float3 bestHidePoint)
        {
            bestHidePoint = selfPos;
            if (intactCoverCenters == null || intactCoverCenters.Count == 0)
            {
                return false;
            }

            bool found = false;
            float bestScore = float.MaxValue;
            float threatToSelf = Float3.DistancePlanar(threatPos, selfPos);

            for (int i = 0; i < intactCoverCenters.Count; i++)
            {
                Float3 cover = intactCoverCenters[i];
                Float3 awayFromThreat = (cover - threatPos).PlanarXZ.Normalized;
                if (awayFromThreat.SqrMagnitude < 1e-5f)
                {
                    continue;
                }

                Float3 candidatePoint = cover + awayFromThreat * standOffDistance;
                float distToCandidate = Float3.DistancePlanar(selfPos, candidatePoint);
                float threatToCover = Float3.DistancePlanar(threatPos, cover);
                float threatToCandidate = Float3.DistancePlanar(threatPos, candidatePoint);

                // Prefer nearby cover that puts the obstacle between us and the threat without advancing toward fire
                float exposurePenalty = threatToCandidate > threatToCover ? 0f : 25f;
                float advanceIntoFirePenalty = threatToCandidate < threatToSelf
                    ? (threatToSelf - threatToCandidate) * 2.5f + 10f
                    : 0f;
                float closeToThreatPenalty = threatToCover < 6f ? 15f : 0f;
                float score = distToCandidate + exposurePenalty + advanceIntoFirePenalty + closeToThreatPenalty;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestHidePoint = candidatePoint;
                    found = true;
                }
            }

            return found;
        }
    }
}
