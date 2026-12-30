using IronTreads.Runtime.Tank;
using UnityEngine;

namespace IronTreads.Runtime.Juice
{
    /// <summary>
    /// Emits left and right fading tank tread decals onto dirt/mud terrain as the hull moves.
    /// </summary>
    public sealed class TreadTrackEmitter : MonoBehaviour
    {
        public TankHullController hullController;
        public float lateralTrackOffset = 0.85f;
        public float rearOffset = -0.65f;
        public float groundOffsetY = 0.03f;
        public float spawnStepDistance = 0.72f;
        public float markLifetimeSeconds = 7.5f;

        private Vector3 _lastSpawnPos;
        private bool _initialized;

        private void Awake()
        {
            if (hullController == null)
            {
                hullController = GetComponent<TankHullController>();
            }
        }

        private void Start()
        {
            _lastSpawnPos = transform.position;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized || TreadDecalPool.Instance == null)
            {
                return;
            }

            if (hullController != null && hullController.CurrentSpeedNormalized < 0.05f && hullController.TurnLoadNormalized < 0.15f)
            {
                return;
            }

            float movedSq = (transform.position - _lastSpawnPos).sqrMagnitude;
            if (movedSq < spawnStepDistance * spawnStepDistance)
            {
                return;
            }

            _lastSpawnPos = transform.position;

            Vector3 basePos = transform.position + transform.forward * rearOffset;
            Quaternion rot = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);

            Vector3 leftPos = basePos - transform.right * lateralTrackOffset;
            leftPos.y = groundOffsetY;

            Vector3 rightPos = basePos + transform.right * lateralTrackOffset;
            rightPos.y = groundOffsetY;

            TreadDecalPool.Instance.SpawnMark(leftPos, rot, markLifetimeSeconds);
            TreadDecalPool.Instance.SpawnMark(rightPos, rot, markLifetimeSeconds);
        }
    }
}
