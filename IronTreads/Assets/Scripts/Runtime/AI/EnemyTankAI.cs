using System.Collections.Generic;
using IronTreads.Core.AI;
using IronTreads.Core.Math;
using IronTreads.Runtime.Combat;
using IronTreads.Runtime.Environment;
using IronTreads.Runtime.Tank;
using UnityEngine;
using UnityEngine.AI;

namespace IronTreads.Runtime.AI
{
    /// <summary>
    /// Bridges pure-C# TankAiStateMachine (Patrol, Alert/Investigate, Engage w/ hull angling & shot-leading,
    /// Retreat/Take Cover < 25% HP) with Unity NavMeshAgent and physically simulated tank controls.
    /// </summary>
    [RequireComponent(typeof(TankHullController))]
    [RequireComponent(typeof(TankHealth))]
    public sealed class EnemyTankAI : MonoBehaviour
    {
        private static readonly RaycastHit[] SightBuffer = new RaycastHit[4];

        [Header("Configuration")]
        public EnemyArchetypeSO archetype;
        public Transform[] patrolWaypoints;
        public LayerMask lineOfSightBlockers = ~0;
        public float aiTickInterval = 0.12f;
        public float coverStandOffDistance = 3.2f;

        [Header("Components")]
        public TankHullController hullController;
        public TankTurretController turretController;
        public TankHealth health;
        public NavMeshAgent navAgent;

        private TankAiStateMachine _fsm;
        private PlayerTankController _player;
        private float _aiTimer;
        private float _repathTimer;
        private bool _hasRecentNoise;
        private Vector3 _recentNoisePosition;
        private float _noiseExpiryTimer;
        private TankAiCommand _lastCommand;
        private bool _isSpottedByPlayer = true;

        public TankAiState CurrentState => _fsm != null ? _fsm.CurrentState : TankAiState.Patrol;
        public bool IsSpottedByPlayer => _isSpottedByPlayer;
        public TankHealth Health => health;

        private void Awake()
        {
            if (hullController == null) hullController = GetComponent<TankHullController>();
            if (turretController == null) turretController = GetComponentInChildren<TankTurretController>();
            if (health == null) health = GetComponent<TankHealth>();
            if (navAgent == null) navAgent = GetComponent<NavMeshAgent>();

            if (navAgent != null)
            {
                navAgent.updatePosition = false;
                navAgent.updateRotation = false;
            }
        }

        private void OnEnable()
        {
            BattlefieldEventBus.NoiseEmitted += OnBattlefieldNoise;
        }

        private void OnDisable()
        {
            BattlefieldEventBus.NoiseEmitted -= OnBattlefieldNoise;
        }

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerTankController>();
            ApplyArchetype();
            InitializeStateMachine();
        }

        private void ApplyArchetype()
        {
            if (archetype == null)
            {
                return;
            }

            if (hullController != null)
            {
                hullController.steeringMode = HullSteeringMode.DirectionalAssist;
                hullController.ApplyStats(archetype.maxMoveSpeed, archetype.accelerationForce, archetype.hullTurnTorque);
            }

            if (turretController != null)
            {
                turretController.team = CombatTeam.Enemy;
                turretController.ApplyStats(archetype.turretTraverseDegPerSec, archetype.reloadSeconds);
            }

            if (health != null)
            {
                health.team = CombatTeam.Enemy;
                health.ConfigureStats(archetype.maxHealth, archetype.frontArmorMm);
                health.SetCamoTint(archetype.hullTint);
            }

            if (navAgent != null)
            {
                navAgent.speed = archetype.maxMoveSpeed;
            }
        }

        private void InitializeStateMachine()
        {
            float shellSpeed = turretController != null && turretController.armorPiercingShell != null
                ? turretController.armorPiercingShell.muzzleSpeed
                : 38f;

            TankAiConfig config = archetype != null
                ? archetype.ToAiConfig(shellSpeed)
                : new TankAiConfig(projectileSpeed: shellSpeed);

            Float3[] wp = new Float3[patrolWaypoints != null ? patrolWaypoints.Length : 0];
            for (int i = 0; i < wp.Length; i++)
            {
                wp[i] = patrolWaypoints[i] != null
                    ? patrolWaypoints[i].position.ToFloat3()
                    : transform.position.ToFloat3();
            }

            _fsm = new TankAiStateMachine(config, wp);
        }

        public void SetSpottedVisibility(bool visible)
        {
            _isSpottedByPlayer = visible;
            if (health != null && health.hullAndTurretRenderers != null)
            {
                for (int i = 0; i < health.hullAndTurretRenderers.Length; i++)
                {
                    Renderer r = health.hullAndTurretRenderers[i];
                    if (r != null)
                    {
                        r.enabled = visible;
                    }
                }
            }
        }

        private void OnBattlefieldNoise(NoiseEvent evt)
        {
            if (health == null || !health.IsAlive || evt.SourceTeam == CombatTeam.Enemy)
            {
                return;
            }

            float hearing = archetype != null ? archetype.hearingRange : 36f;
            float maxDist = Mathf.Min(hearing, evt.Radius);
            if ((evt.Position - transform.position).sqrMagnitude <= maxDist * maxDist)
            {
                _hasRecentNoise = true;
                _recentNoisePosition = evt.Position;
                _noiseExpiryTimer = 2.0f;
            }
        }

        private void Update()
        {
            if (health == null || !health.IsAlive || _fsm == null || Time.timeScale <= 0.001f)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_noiseExpiryTimer > 0f)
            {
                _noiseExpiryTimer -= dt;
                if (_noiseExpiryTimer <= 0f)
                {
                    _hasRecentNoise = false;
                }
            }

            _aiTimer -= dt;
            if (_aiTimer <= 0f)
            {
                _aiTimer = aiTickInterval;
                TickDecision(aiTickInterval);
            }

            ExecuteMotorAndTurret(dt);
        }

        private void TickDecision(float dt)
        {
            if (_player == null)
            {
                _player = FindFirstObjectByType<PlayerTankController>();
            }

            bool playerAlive = _player != null && _player.health != null && _player.health.IsAlive;
            Vector3 playerPos = playerAlive ? _player.transform.position : Vector3.zero;
            Vector3 playerVel = playerAlive && _player.hullController != null
                ? _player.hullController.LinearVelocity
                : Vector3.zero;

            bool hasLoS = playerAlive && CheckLineOfSightToPlayer(playerPos);

            bool hasCover = false;
            Float3 bestCoverPos = transform.position.ToFloat3();
            float retreatThreshold = archetype != null ? archetype.retreatHealthRatio : 0.25f;
            if (playerAlive && health.HealthRatio < retreatThreshold)
            {
                IReadOnlyList<Float3> intactCovers = CoverRegistry.GetIntactCoverCenters();
                hasCover = TankAiStateMachine.TrySelectBestRetreatCover(
                    transform.position.ToFloat3(),
                    playerPos.ToFloat3(),
                    intactCovers,
                    coverStandOffDistance,
                    out bestCoverPos);
            }

            TankAiPerception perception = new TankAiPerception(
                transform.position.ToFloat3(),
                transform.forward.ToFloat3(),
                (turretController != null ? turretController.TurretForward : transform.forward).ToFloat3(),
                health.HealthRatio,
                playerAlive,
                hasLoS,
                playerPos.ToFloat3(),
                playerVel.ToFloat3(),
                _hasRecentNoise,
                _recentNoisePosition.ToFloat3(),
                hasCover,
                bestCoverPos);

            _lastCommand = _fsm.Tick(in perception, dt);
            _hasRecentNoise = false;
        }

        private void ExecuteMotorAndTurret(float dt)
        {
            // Keep NavMeshAgent synced to physical Rigidbody hull
            if (navAgent != null && navAgent.isOnNavMesh)
            {
                navAgent.nextPosition = transform.position;
            }

            if (_lastCommand.ShouldHoldAndAngleHull)
            {
                if (navAgent != null && navAgent.isOnNavMesh && navAgent.hasPath)
                {
                    navAgent.ResetPath();
                }

                hullController.SetHoldHullAngle(_lastCommand.DesiredHullForward.ToVector3());
            }
            else if (_lastCommand.HasMoveDestination)
            {
                Vector3 dest = _lastCommand.MoveDestination.ToVector3();
                Vector3 steerDir;

                if (navAgent != null && navAgent.isOnNavMesh)
                {
                    _repathTimer -= dt;
                    if (_repathTimer <= 0f)
                    {
                        _repathTimer = 0.25f;
                        navAgent.SetDestination(dest);
                    }

                    Vector3 desired = navAgent.desiredVelocity;
                    desired.y = 0f;
                    steerDir = desired.sqrMagnitude > 0.05f ? desired.normalized : (dest - transform.position);
                }
                else
                {
                    steerDir = dest - transform.position;
                }

                steerDir.y = 0f;
                if (steerDir.sqrMagnitude > 0.04f)
                {
                    Vector3 norm = steerDir.normalized;
                    hullController.SetMoveInput(new Vector2(norm.x, norm.z));
                }
                else
                {
                    hullController.SetMoveInput(Vector2.zero);
                }
            }
            else
            {
                hullController.SetMoveInput(Vector2.zero);
            }

            if (turretController != null)
            {
                turretController.SetShellKind(_lastCommand.RecommendedShell);
                turretController.SetAimWorldPoint(_lastCommand.AimWorldPoint.ToVector3());
                if (_lastCommand.RequestFire)
                {
                    turretController.TryFire();
                }
            }
        }

        private bool CheckLineOfSightToPlayer(Vector3 playerPos)
        {
            float sightRange = archetype != null ? archetype.sightRange : 28f;
            Vector3 origin = transform.position + Vector3.up * 1.15f;
            Vector3 target = playerPos + Vector3.up * 1.0f;
            Vector3 delta = target - origin;
            float dist = delta.magnitude;

            if (dist > sightRange || dist < 0.01f)
            {
                return false;
            }

            int hits = Physics.RaycastNonAlloc(
                origin,
                delta / dist,
                SightBuffer,
                dist - 0.5f,
                lineOfSightBlockers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits; i++)
            {
                Collider col = SightBuffer[i].collider;
                if (col == null)
                {
                    continue;
                }

                if (col.transform.root == transform.root)
                {
                    continue;
                }

                if (_player != null && col.transform.root == _player.transform.root)
                {
                    continue;
                }

                return false;
            }

            return true;
        }
    }
}
