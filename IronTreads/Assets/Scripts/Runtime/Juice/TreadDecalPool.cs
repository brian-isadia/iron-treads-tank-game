using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace IronTreads.Runtime.Juice
{
    /// <summary>
    /// Pooled, GPU-instanced tank tread decal manager fading alpha via MaterialPropertyBlock
    /// so muddy tread tracks never allocate or break mobile draw-call batching.
    /// </summary>
    public sealed class TreadDecalPool : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        private sealed class ActiveMark
        {
            public Renderer Renderer;
            public float RemainingLifetime;
            public float TotalLifetime;
        }

        public static TreadDecalPool Instance { get; private set; }

        public Renderer treadMarkPrefab;
        public Color baseMarkColor = new Color(0.18f, 0.14f, 0.10f, 0.55f);
        public int defaultCapacity = 160;
        public int maxSize = 320;

        private ObjectPool<Renderer> _pool;
        private readonly List<ActiveMark> _active = new List<ActiveMark>(256);
        private MaterialPropertyBlock _mpb;

        public int ActiveCount => _active.Count;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _mpb = new MaterialPropertyBlock();

            _pool = new ObjectPool<Renderer>(
                createFunc: () =>
                {
                    Renderer r = Instantiate(treadMarkPrefab, transform);
                    r.gameObject.SetActive(false);
                    return r;
                },
                actionOnGet: r => r.gameObject.SetActive(true),
                actionOnRelease: r => r.gameObject.SetActive(false),
                actionOnDestroy: r =>
                {
                    if (r != null) Destroy(r.gameObject);
                },
                collectionCheck: false,
                defaultCapacity: defaultCapacity,
                maxSize: maxSize);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SpawnMark(Vector3 position, Quaternion rotation, float lifetimeSeconds)
        {
            if (_pool == null || treadMarkPrefab == null)
            {
                return;
            }

            // Cap active decals to protect mid-range Android fillrate
            if (_active.Count >= maxSize - 2)
            {
                ReleaseAtIndex(0);
            }

            Renderer mark = _pool.Get();
            mark.transform.SetPositionAndRotation(position, rotation);
            ApplyAlpha(mark, 1f);

            _active.Add(new ActiveMark
            {
                Renderer = mark,
                RemainingLifetime = lifetimeSeconds,
                TotalLifetime = Mathf.Max(0.25f, lifetimeSeconds)
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveMark item = _active[i];
                item.RemainingLifetime -= dt;
                if (item.RemainingLifetime <= 0f || item.Renderer == null)
                {
                    ReleaseAtIndex(i);
                    continue;
                }

                float alpha01 = Mathf.Clamp01(item.RemainingLifetime / item.TotalLifetime);
                ApplyAlpha(item.Renderer, alpha01);
            }
        }

        private void ReleaseAtIndex(int index)
        {
            ActiveMark item = _active[index];
            _active.RemoveAt(index);
            if (item.Renderer != null && _pool != null)
            {
                _pool.Release(item.Renderer);
            }
        }

        private void ApplyAlpha(Renderer r, float alpha01)
        {
            Color c = baseMarkColor;
            c.a = baseMarkColor.a * alpha01;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(LegacyColorId, c);
            r.SetPropertyBlock(_mpb);
        }
    }
}
