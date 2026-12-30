using System.Collections.Generic;
using IronTreads.Runtime.Combat;
using UnityEngine;
using UnityEngine.Pool;

namespace IronTreads.Runtime.Juice
{
    /// <summary>
    /// Object-pooled particle effect manager for muzzle flashes, AP ricochet sparks, HE explosions, and cover crumble.
    /// </summary>
    public sealed class VfxPoolManager : MonoBehaviour
    {
        private sealed class ActiveBurst
        {
            public ParticleSystem System;
            public ObjectPool<ParticleSystem> OwnerPool;
            public float RemainingSeconds;
        }

        [Header("Particle Prefabs")]
        public ParticleSystem muzzleFlashPrefab;
        public ParticleSystem ricochetSparkPrefab;
        public ParticleSystem explosionPrefab;
        public ParticleSystem crumblePrefab;

        private ObjectPool<ParticleSystem> _muzzlePool;
        private ObjectPool<ParticleSystem> _ricochetPool;
        private ObjectPool<ParticleSystem> _explosionPool;
        private ObjectPool<ParticleSystem> _crumblePool;
        private readonly List<ActiveBurst> _active = new List<ActiveBurst>(48);

        private void Awake()
        {
            _muzzlePool = CreatePool(muzzleFlashPrefab, 12, 32);
            _ricochetPool = CreatePool(ricochetSparkPrefab, 12, 32);
            _explosionPool = CreatePool(explosionPrefab, 12, 32);
            _crumblePool = CreatePool(crumblePrefab, 12, 32);
        }

        private void OnEnable()
        {
            BattlefieldEventBus.CannonFired += OnCannonFired;
            BattlefieldEventBus.RicochetOccurred += OnRicochet;
            BattlefieldEventBus.ExplosionOccurred += OnExplosion;
            BattlefieldEventBus.CoverCrumbled += OnCoverCrumbled;
        }

        private void OnDisable()
        {
            BattlefieldEventBus.CannonFired -= OnCannonFired;
            BattlefieldEventBus.RicochetOccurred -= OnRicochet;
            BattlefieldEventBus.ExplosionOccurred -= OnExplosion;
            BattlefieldEventBus.CoverCrumbled -= OnCoverCrumbled;
        }

        private void OnCannonFired(CannonFireEvent evt)
        {
            Quaternion rot = evt.Forward.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(evt.Forward, Vector3.up)
                : Quaternion.identity;
            Play(_muzzlePool, evt.MuzzlePosition, rot, 0.8f, 1.0f);
        }

        private void OnRicochet(RicochetEvent evt)
        {
            Quaternion rot = evt.ReflectedDirection.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(evt.ReflectedDirection, Vector3.up)
                : Quaternion.identity;
            Play(_ricochetPool, evt.Position, rot, 0.9f, 1.0f);
        }

        private void OnExplosion(ExplosionEvent evt)
        {
            float scale = evt.IsMajor ? Mathf.Clamp(evt.Radius * 0.32f, 0.9f, 2.2f) : 0.65f;
            Play(_explosionPool, evt.Position, Quaternion.identity, 1.4f, scale);
        }

        private void OnCoverCrumbled(CoverCrumbleEvent evt)
        {
            Play(_crumblePool, evt.Position, Quaternion.identity, 1.25f, evt.Destroyed ? 1.35f : 0.85f);
        }

        private void Play(ObjectPool<ParticleSystem> pool, Vector3 pos, Quaternion rot, float duration, float scale)
        {
            if (pool == null)
            {
                return;
            }

            ParticleSystem ps = pool.Get();
            if (ps == null)
            {
                return;
            }

            ps.transform.SetPositionAndRotation(pos, rot);
            ps.transform.localScale = Vector3.one * scale;
            ps.Clear(true);
            ps.Play(true);

            _active.Add(new ActiveBurst
            {
                System = ps,
                OwnerPool = pool,
                RemainingSeconds = duration
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveBurst burst = _active[i];
                burst.RemainingSeconds -= dt;
                if (burst.RemainingSeconds <= 0f)
                {
                    _active.RemoveAt(i);
                    if (burst.System != null && burst.OwnerPool != null)
                    {
                        burst.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        burst.OwnerPool.Release(burst.System);
                    }
                }
            }
        }

        private ObjectPool<ParticleSystem> CreatePool(ParticleSystem prefab, int defaultCap, int maxCap)
        {
            if (prefab == null)
            {
                return null;
            }

            return new ObjectPool<ParticleSystem>(
                createFunc: () =>
                {
                    ParticleSystem ps = Instantiate(prefab, transform);
                    ps.gameObject.SetActive(false);
                    return ps;
                },
                actionOnGet: ps => ps.gameObject.SetActive(true),
                actionOnRelease: ps => ps.gameObject.SetActive(false),
                actionOnDestroy: ps =>
                {
                    if (ps != null) Destroy(ps.gameObject);
                },
                collectionCheck: false,
                defaultCapacity: defaultCap,
                maxSize: maxCap);
        }
    }
}
