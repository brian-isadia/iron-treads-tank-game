using System;
using IronTreads.Core.Ballistics;
using IronTreads.Runtime.Environment;
using UnityEngine;

namespace IronTreads.Runtime.Combat
{
    /// <summary>
    /// Pooled ballistic tank shell supporting swept anti-tunneling raycasts, AP armor ricochets,
    /// and zero-GC HE splash explosions.
    /// </summary>
    public sealed class TankProjectile : MonoBehaviour
    {
        private static readonly Collider[] SplashHitBuffer = new Collider[32];
        private static readonly RaycastHit[] SweepHitBuffer = new RaycastHit[8];
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        [Header("Visuals")]
        public Renderer shellRenderer;
        public TrailRenderer trailRenderer;

        [Header("Collision")]
        public LayerMask hitLayerMask = ~0;

        private ShellDefinitionSO _definition;
        private Vector3 _velocity;
        private CombatTeam _team;
        private int _shooterInstanceId;
        private Collider[] _ignoredColliders;
        private Action<TankProjectile> _releaseCallback;
        private float _age;
        private int _bouncesRemaining;
        private bool _active;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (shellRenderer == null)
            {
                shellRenderer = GetComponentInChildren<Renderer>();
            }
            if (trailRenderer == null)
            {
                trailRenderer = GetComponentInChildren<TrailRenderer>();
            }
        }

        public void Launch(
            ShellDefinitionSO definition,
            Vector3 spawnPos,
            Vector3 direction,
            CombatTeam team,
            int shooterInstanceId,
            Collider[] ignoredColliders,
            Action<TankProjectile> releaseCallback)
        {
            _definition = definition;
            _team = team;
            _shooterInstanceId = shooterInstanceId;
            _ignoredColliders = ignoredColliders;
            _releaseCallback = releaseCallback;
            _age = 0f;
            _bouncesRemaining = definition.maxRicochetBounces;
            _active = true;

            Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            _velocity = dir * definition.muzzleSpeed;
            transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(dir, Vector3.up));

            ApplyVisualTint(definition.shellTint);

            if (trailRenderer != null)
            {
                trailRenderer.Clear();
                trailRenderer.startColor = definition.shellTint;
                trailRenderer.endColor = new Color(definition.shellTint.r, definition.shellTint.g, definition.shellTint.b, 0f);
            }
        }

        public void ResetForPool()
        {
            _active = false;
            _definition = null;
            _ignoredColliders = null;
            _releaseCallback = null;
            _velocity = Vector3.zero;
            if (trailRenderer != null)
            {
                trailRenderer.Clear();
            }
        }

        private void FixedUpdate()
        {
            if (!_active || _definition == null)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            _age += dt;
            if (_age >= _definition.maxLifetimeSeconds)
            {
                Despawn();
                return;
            }

            _velocity.y -= _definition.gravityScale * dt;
            Vector3 currentPos = transform.position;
            Vector3 displacement = _velocity * dt;
            float distance = displacement.magnitude;

            if (distance > 0.0001f)
            {
                Vector3 stepDir = displacement / distance;
                int hits = Physics.RaycastNonAlloc(
                    currentPos,
                    stepDir,
                    SweepHitBuffer,
                    distance,
                    hitLayerMask,
                    QueryTriggerInteraction.Ignore);

                if (TryFindClosestValidHit(hits, out RaycastHit bestHit))
                {
                    HandleImpact(bestHit);
                    return;
                }

                transform.position = currentPos + displacement;
                if (_velocity.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                }
            }
        }

        private bool TryFindClosestValidHit(int hitCount, out RaycastHit closest)
        {
            closest = default;
            float minDist = float.MaxValue;
            bool found = false;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit candidate = SweepHitBuffer[i];
                if (candidate.collider == null || IsIgnored(candidate.collider))
                {
                    continue;
                }

                if (candidate.distance < minDist)
                {
                    minDist = candidate.distance;
                    closest = candidate;
                    found = true;
                }
            }

            return found;
        }

        private bool IsIgnored(Collider col)
        {
            if (_ignoredColliders == null)
            {
                return false;
            }

            for (int i = 0; i < _ignoredColliders.Length; i++)
            {
                if (_ignoredColliders[i] == col)
                {
                    return true;
                }
            }
            return false;
        }

        private void HandleImpact(RaycastHit hit)
        {
            transform.position = hit.point;

            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            ShellBallisticsSpec spec = _definition.ToBallisticsSpec();

            if (damageable != null && damageable.IsAlive)
            {
                BallisticHitInfo hitInfo = new BallisticHitInfo(
                    hit.point,
                    hit.normal,
                    _velocity,
                    spec,
                    _team,
                    _shooterInstanceId);

                ImpactOutcome outcome = damageable.ApplyBallisticHit(in hitInfo);

                if (outcome.Kind == ImpactKind.Ricochet && _bouncesRemaining > 0)
                {
                    _bouncesRemaining--;
                    _velocity = outcome.ReflectedVelocity.ToVector3();
                    // Keep bounced shell traveling along battlefield height so sparks & bounce trail stay visible
                    _velocity.y = Mathf.Clamp(_velocity.y, -1.5f, 3.5f);
                    transform.position = hit.point + hit.normal * 0.12f;
                    if (_velocity.sqrMagnitude > 0.1f)
                    {
                        transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                    }

                    BattlefieldEventBus.RaiseRicochet(new RicochetEvent(hit.point, _velocity.normalized));
                    BattlefieldEventBus.RaiseNoise(new NoiseEvent(hit.point, _definition.impactNoiseRadius * 0.7f, _team, _shooterInstanceId));
                    return;
                }
            }

            if (_definition.shellKind == ShellKind.HighExplosive && _definition.splashRadius > 0.1f)
            {
                DetonateHighExplosive(hit.point, damageable);
            }
            else
            {
                BattlefieldEventBus.RaiseExplosion(new ExplosionEvent(hit.point, 1.4f, isMajor: false));
                BattlefieldEventBus.RaiseNoise(new NoiseEvent(hit.point, _definition.impactNoiseRadius, _team, _shooterInstanceId));
            }

            Despawn();
        }

        private void DetonateHighExplosive(Vector3 center, IDamageable directTarget)
        {
            int count = Physics.OverlapSphereNonAlloc(
                center,
                _definition.splashRadius,
                SplashHitBuffer,
                hitLayerMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider col = SplashHitBuffer[i];
                if (col == null)
                {
                    continue;
                }

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive || ReferenceEquals(target, directTarget))
                {
                    continue;
                }

                Vector3 closestPt = col.ClosestPoint(center);
                float dist = Vector3.Distance(center, closestPt);
                bool isCover = target is DestructibleCover;
                float splashDmg = ArmorBallisticsCalculator.ComputeSplashDamage(
                    _definition.baseDamage,
                    _definition.splashRadius,
                    dist,
                    isCover);

                if (splashDmg > 0.5f)
                {
                    target.ApplySplashDamage(splashDmg, center, _team);
                }
            }

            BattlefieldEventBus.RaiseExplosion(new ExplosionEvent(center, _definition.splashRadius, isMajor: true));
            BattlefieldEventBus.RaiseNoise(new NoiseEvent(center, _definition.impactNoiseRadius * 1.35f, _team, _shooterInstanceId));
            BattlefieldEventBus.RaiseCameraTrauma(0.45f);
        }

        private void ApplyVisualTint(Color tint)
        {
            if (shellRenderer == null)
            {
                return;
            }

            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            shellRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, tint);
            _mpb.SetColor(LegacyColorId, tint);
            shellRenderer.SetPropertyBlock(_mpb);
        }

        private void Despawn()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            Action<TankProjectile> callback = _releaseCallback;
            if (callback != null)
            {
                callback(this);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
