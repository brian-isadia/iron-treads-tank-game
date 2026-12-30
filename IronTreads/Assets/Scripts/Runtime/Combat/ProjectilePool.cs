using UnityEngine;
using UnityEngine.Pool;

namespace IronTreads.Runtime.Combat
{
    /// <summary>
    /// Zero-GC projectile pool backed by UnityEngine.Pool.ObjectPool to prevent mobile frame drops during firefights.
    /// </summary>
    public sealed class ProjectilePool : MonoBehaviour
    {
        public static ProjectilePool Instance { get; private set; }

        [Header("Pool Configuration")]
        public TankProjectile projectilePrefab;
        public int defaultCapacity = 48;
        public int maxSize = 128;

        private ObjectPool<TankProjectile> _pool;
        private Transform _poolRoot;

        public int ActiveCount => _pool != null ? _pool.CountActive : 0;
        public int InactiveCount => _pool != null ? _pool.CountInactive : 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _poolRoot = transform;

            _pool = new ObjectPool<TankProjectile>(
                createFunc: CreateProjectile,
                actionOnGet: OnTakeFromPool,
                actionOnRelease: OnReturnedToPool,
                actionOnDestroy: OnDestroyPoolObject,
                collectionCheck: false,
                defaultCapacity: defaultCapacity,
                maxSize: maxSize);

            Prewarm(Mathf.Min(defaultCapacity, 32));
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public TankProjectile Spawn(
            ShellDefinitionSO definition,
            Vector3 spawnPos,
            Vector3 direction,
            CombatTeam team,
            int shooterInstanceId,
            Collider[] ignoredColliders)
        {
            if (_pool == null || projectilePrefab == null || definition == null)
            {
                return null;
            }

            TankProjectile shell = _pool.Get();
            shell.Launch(definition, spawnPos, direction, team, shooterInstanceId, ignoredColliders, Release);
            return shell;
        }

        public void Release(TankProjectile projectile)
        {
            if (projectile == null || _pool == null)
            {
                return;
            }
            _pool.Release(projectile);
        }

        private void Prewarm(int count)
        {
            if (projectilePrefab == null || count <= 0)
            {
                return;
            }

            TankProjectile[] buffer = new TankProjectile[count];
            for (int i = 0; i < count; i++)
            {
                buffer[i] = _pool.Get();
            }
            for (int i = 0; i < count; i++)
            {
                _pool.Release(buffer[i]);
            }
        }

        private TankProjectile CreateProjectile()
        {
            TankProjectile instance = Instantiate(projectilePrefab, _poolRoot);
            instance.gameObject.SetActive(false);
            return instance;
        }

        private void OnTakeFromPool(TankProjectile projectile)
        {
            projectile.gameObject.SetActive(true);
        }

        private void OnReturnedToPool(TankProjectile projectile)
        {
            projectile.ResetForPool();
            projectile.gameObject.SetActive(false);
        }

        private void OnDestroyPoolObject(TankProjectile projectile)
        {
            if (projectile != null)
            {
                Destroy(projectile.gameObject);
            }
        }
    }
}
