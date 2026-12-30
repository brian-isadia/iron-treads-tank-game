using IronTreads.Runtime.Combat;
using IronTreads.Runtime.Tank;
using UnityEngine;

namespace IronTreads.Runtime.Juice
{
    /// <summary>
    /// 2.5D top-down tactical camera rig (steep ~62 deg pitch) with smooth tank tracking,
    /// turret aim lead-ahead, and trauma-squared Perlin noise camera shake on gunfire and explosions.
    /// </summary>
    public sealed class TacticalCameraRig : MonoBehaviour
    {
        [Header("Target")]
        public Transform followTarget;
        public TankTurretController turretForAimLead;

        [Header("2.5D Top-Down Framing")]
        public Vector3 cameraOffset = new Vector3(0f, 25f, -13f);
        public float pitchAngleDeg = 62f;
        public float followSmoothTime = 0.18f;
        public float aimLeadDistance = 3.0f;

        [Header("Camera Shake Juice")]
        public float maxShakeTranslation = 0.95f;
        public float maxShakeRollDeg = 1.6f;
        public float shakeFrequency = 24f;
        public float traumaDecayPerSec = 1.85f;

        private Vector3 _smoothVelocity;
        private float _trauma;
        private float _noiseSeed;

        private void Awake()
        {
            _noiseSeed = Random.Range(0f, 100f);
        }

        private void OnEnable()
        {
            BattlefieldEventBus.CameraTraumaRequested += AddTrauma;
        }

        private void OnDisable()
        {
            BattlefieldEventBus.CameraTraumaRequested -= AddTrauma;
        }

        private void Start()
        {
            if (followTarget == null)
            {
                PlayerTankController player = FindFirstObjectByType<PlayerTankController>();
                if (player != null)
                {
                    followTarget = player.transform;
                    turretForAimLead = player.turretController;
                }
            }

            if (followTarget != null)
            {
                transform.position = followTarget.position + cameraOffset;
            }
            transform.rotation = Quaternion.Euler(pitchAngleDeg, 0f, 0f);
        }

        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));
        }

        private void LateUpdate()
        {
            if (followTarget == null)
            {
                return;
            }

            Vector3 leadOffset = Vector3.zero;
            if (turretForAimLead != null)
            {
                Vector3 fwd = turretForAimLead.TurretForward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.01f)
                {
                    leadOffset = fwd.normalized * aimLeadDistance;
                }
            }

            Vector3 desiredPos = followTarget.position + leadOffset + cameraOffset;
            Vector3 smoothedPos = Vector3.SmoothDamp(transform.position, desiredPos, ref _smoothVelocity, followSmoothTime);

            Vector3 shakeOffset = Vector3.zero;
            float rollShake = 0f;
            if (_trauma > 0.001f)
            {
                float shake = _trauma * _trauma;
                float t = Time.unscaledTime * shakeFrequency;
                float nx = (Mathf.PerlinNoise(_noiseSeed, t) * 2f) - 1f;
                float nz = (Mathf.PerlinNoise(_noiseSeed + 31.7f, t) * 2f) - 1f;
                float nr = (Mathf.PerlinNoise(_noiseSeed + 73.3f, t) * 2f) - 1f;

                shakeOffset = new Vector3(nx, 0f, nz) * (maxShakeTranslation * shake);
                rollShake = nr * (maxShakeRollDeg * shake);
                _trauma = Mathf.Max(0f, _trauma - traumaDecayPerSec * Time.unscaledDeltaTime);
            }

            transform.position = smoothedPos + shakeOffset;
            transform.rotation = Quaternion.Euler(pitchAngleDeg, 0f, rollShake);
        }
    }
}
