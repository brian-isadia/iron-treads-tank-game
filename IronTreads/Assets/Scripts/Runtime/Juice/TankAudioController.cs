using IronTreads.Runtime.Tank;
using UnityEngine;

namespace IronTreads.Runtime.Juice
{
    /// <summary>
    /// Layered tank engine idle audio loop that pitches up and increases rumble volume smoothly
    /// with hull velocity and turn torque load.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class TankAudioController : MonoBehaviour
    {
        public TankHullController hullController;
        public TankHealth tankHealth;
        public AudioClip engineIdleLoop;

        [Header("Pitch & Volume Curves")]
        public float idlePitch = 0.80f;
        public float maxPitch = 1.52f;
        public float idleVolume = 0.24f;
        public float maxVolume = 0.56f;
        public float responseSpeed = 5.5f;

        private AudioSource _engineSource;

        private void Awake()
        {
            _engineSource = GetComponent<AudioSource>();
            if (hullController == null) hullController = GetComponent<TankHullController>();
            if (tankHealth == null) tankHealth = GetComponent<TankHealth>();

            _engineSource.loop = true;
            _engineSource.playOnAwake = false;
            _engineSource.spatialBlend = 0.45f;
            _engineSource.minDistance = 8f;
            _engineSource.maxDistance = 38f;
        }

        private void Start()
        {
            if (engineIdleLoop != null)
            {
                _engineSource.clip = engineIdleLoop;
                _engineSource.pitch = idlePitch;
                _engineSource.volume = idleVolume;
                _engineSource.Play();
            }
        }

        private void Update()
        {
            if (_engineSource == null || !_engineSource.isPlaying)
            {
                return;
            }

            if (tankHealth != null && !tankHealth.IsAlive)
            {
                _engineSource.volume = Mathf.MoveTowards(_engineSource.volume, 0f, Time.deltaTime * 0.8f);
                if (_engineSource.volume <= 0.01f)
                {
                    _engineSource.Stop();
                }
                return;
            }

            float speedLoad = hullController != null ? hullController.CurrentSpeedNormalized : 0f;
            float turnLoad = hullController != null ? hullController.TurnLoadNormalized * 0.55f : 0f;
            float load = Mathf.Clamp01(Mathf.Max(speedLoad, turnLoad));

            float targetPitch = Mathf.Lerp(idlePitch, maxPitch, load);
            float targetVol = Mathf.Lerp(idleVolume, maxVolume, load);

            _engineSource.pitch = Mathf.Lerp(_engineSource.pitch, targetPitch, Time.deltaTime * responseSpeed);
            _engineSource.volume = Mathf.Lerp(_engineSource.volume, targetVol, Time.deltaTime * responseSpeed);
        }
    }
}
