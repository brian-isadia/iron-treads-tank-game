using System;
using System.Collections.Generic;
using IronTreads.Core.Vision;
using IronTreads.Runtime.AI;
using IronTreads.Runtime.Combat;
using IronTreads.Runtime.Tank;
using UnityEngine;

namespace IronTreads.Runtime.Vision
{
    /// <summary>
    /// Casts 10 Hz zero-GC line-of-sight raycasts from the player's turret to every enemy tank,
    /// hiding enemy tanks behind walls/cover until spotted and pulsing a radar ping if an unspotted enemy fires.
    /// </summary>
    public sealed class FogOfWarSystem : MonoBehaviour
    {
        private static readonly RaycastHit[] LoSBuffer = new RaycastHit[4];

        private sealed class TrackedEnemy
        {
            public EnemyTankAI Enemy;
            public int RootInstanceId;
            public VisibilityEvaluator Evaluator;
        }

        [Header("Sight Parameters")]
        public PlayerTankController player;
        public float playerSightRange = 32f;
        public float updateInterval = 0.10f;
        public LayerMask coverOcclusionMask = ~0;

        [Header("Unseen Gunshot Radar Ping")]
        public GameObject soundPingMarkerPrefab;

        private readonly List<TrackedEnemy> _tracked = new List<TrackedEnemy>(16);
        private float _timer;

        public event Action<Vector3> UnseenEnemyFiredPing;

        private void OnEnable()
        {
            BattlefieldEventBus.CannonFired += OnCannonFired;
        }

        private void OnDisable()
        {
            BattlefieldEventBus.CannonFired -= OnCannonFired;
        }

        private void Start()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerTankController>();
            }

            RefreshEnemyRoster();
        }

        public void RefreshEnemyRoster()
        {
            _tracked.Clear();
            EnemyTankAI[] enemies = FindObjectsByType<EnemyTankAI>(FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] == null) continue;
                _tracked.Add(new TrackedEnemy
                {
                    Enemy = enemies[i],
                    RootInstanceId = enemies[i].transform.root.gameObject.GetInstanceID(),
                    Evaluator = new VisibilityEvaluator(memoryDurationSeconds: 1.5f, soundPingDurationSeconds: 1.25f)
                });
            }
        }

        private void OnCannonFired(CannonFireEvent evt)
        {
            if (evt.Team != CombatTeam.Enemy)
            {
                return;
            }

            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedEnemy entry = _tracked[i];
                if (entry.RootInstanceId == evt.ShooterInstanceId)
                {
                    entry.Evaluator.NotifyGunshot(evt.MuzzlePosition.ToFloat3());
                    if (entry.Evaluator.CurrentState != VisibilityState.Visible)
                    {
                        UnseenEnemyFiredPing?.Invoke(evt.MuzzlePosition);
                        SpawnTransientPing(evt.MuzzlePosition);
                    }
                    break;
                }
            }
        }

        private void Update()
        {
            if (player == null || player.health == null || !player.health.IsAlive)
            {
                return;
            }

            _timer -= Time.deltaTime;
            if (_timer > 0f)
            {
                return;
            }

            float dt = updateInterval;
            _timer = updateInterval;

            Vector3 eyePos = player.turretController != null
                ? player.turretController.transform.position + Vector3.up * 1.15f
                : player.transform.position + Vector3.up * 1.15f;

            for (int i = 0; i < _tracked.Count; i++)
            {
                TrackedEnemy entry = _tracked[i];
                if (entry.Enemy == null)
                {
                    continue;
                }

                // Destroyed wrecks remain visible on the battlefield
                if (entry.Enemy.Health != null && !entry.Enemy.Health.IsAlive)
                {
                    entry.Enemy.SetSpottedVisibility(true);
                    continue;
                }

                Vector3 enemyPos = entry.Enemy.transform.position;
                Vector3 targetPos = enemyPos + Vector3.up * 1.0f;
                Vector3 delta = targetPos - eyePos;
                float dist = delta.magnitude;
                bool inRange = dist <= playerSightRange;
                bool clearLoS = inRange && HasClearLineOfSight(eyePos, delta, dist, entry.Enemy.transform.root);

                VisibilitySnapshot snap = entry.Evaluator.Tick(dt, inRange, clearLoS, enemyPos.ToFloat3());
                entry.Enemy.SetSpottedVisibility(snap.RenderAlpha > 0.05f);
            }
        }

        private bool HasClearLineOfSight(Vector3 origin, Vector3 delta, float dist, Transform enemyRoot)
        {
            if (dist < 0.05f)
            {
                return true;
            }

            int hits = Physics.RaycastNonAlloc(
                origin,
                delta / dist,
                LoSBuffer,
                dist - 0.4f,
                coverOcclusionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits; i++)
            {
                Collider col = LoSBuffer[i].collider;
                if (col == null)
                {
                    continue;
                }

                Transform root = col.transform.root;
                if (root == player.transform.root || root == enemyRoot)
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        private void SpawnTransientPing(Vector3 pos)
        {
            if (soundPingMarkerPrefab == null)
            {
                return;
            }

            GameObject ping = Instantiate(soundPingMarkerPrefab, new Vector3(pos.x, 0.2f, pos.z), Quaternion.identity);
            Destroy(ping, 1.25f);
        }
    }
}
