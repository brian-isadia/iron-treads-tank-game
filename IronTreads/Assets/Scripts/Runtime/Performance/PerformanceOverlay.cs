using System;
using IronTreads.Runtime.Combat;
using IronTreads.Runtime.Juice;
using UnityEngine;
using UnityEngine.UI;

namespace IronTreads.Runtime.Performance
{
    /// <summary>
    /// Low-overhead Android profiling HUD displaying smoothed FPS, frame time ms,
    /// active pooled objects, and managed heap size for early mid-range device validation.
    /// </summary>
    public sealed class PerformanceOverlay : MonoBehaviour
    {
        public Text telemetryText;
        public float refreshIntervalSeconds = 0.4f;

        private float _accumulatedDelta;
        private int _frameCount;
        private float _timer;

        private void Update()
        {
            if (telemetryText == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            _accumulatedDelta += dt;
            _frameCount++;
            _timer += dt;

            if (_timer < refreshIntervalSeconds)
            {
                return;
            }

            float avgDelta = _frameCount > 0 ? _accumulatedDelta / _frameCount : 0.016f;
            float fps = avgDelta > 0.0001f ? 1f / avgDelta : 0f;
            float ms = avgDelta * 1000f;
            int shells = ProjectilePool.Instance != null ? ProjectilePool.Instance.ActiveCount : 0;
            int treads = TreadDecalPool.Instance != null ? TreadDecalPool.Instance.ActiveCount : 0;
            float memMb = GC.GetTotalMemory(forceFullCollection: false) / (1024f * 1024f);

            telemetryText.text = $"FPS {fps:F0} ({ms:F1}ms) | Shells:{shells} Treads:{treads} | Heap:{memMb:F1}MB";

            _accumulatedDelta = 0f;
            _frameCount = 0;
            _timer = 0f;
        }
    }
}
