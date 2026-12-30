using IronTreads.Core.Ballistics;
using IronTreads.Runtime.Combat;
using UnityEngine;

namespace IronTreads.Runtime.Juice
{
    /// <summary>
    /// Pooled layered battlefield audio manager handling AP/HE cannon fire, metallic ricochet clanks,
    /// cover crumbles, and low-pass filtered muffled distant explosions.
    /// </summary>
    public sealed class BattlefieldAudioManager : MonoBehaviour
    {
        [Header("Audio Clips")]
        public AudioClip cannonApClip;
        public AudioClip cannonHeClip;
        public AudioClip ricochetClankClip;
        public AudioClip explosionClip;
        public AudioClip coverCrumbleClip;

        [Header("Distance Muffling")]
        public int voicePoolSize = 14;
        public float closeDistance = 12f;
        public float farMuffleDistance = 44f;

        private AudioSource[] _voices;
        private AudioLowPassFilter[] _filters;
        private int _nextVoiceIndex;
        private Camera _mainCam;

        private void Awake()
        {
            _voices = new AudioSource[voicePoolSize];
            _filters = new AudioLowPassFilter[voicePoolSize];

            for (int i = 0; i < voicePoolSize; i++)
            {
                GameObject go = new GameObject($"BattleAudioVoice_{i}");
                go.transform.SetParent(transform, false);
                AudioSource src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0.25f;
                AudioLowPassFilter lpf = go.AddComponent<AudioLowPassFilter>();
                lpf.cutoffFrequency = 22000f;

                _voices[i] = src;
                _filters[i] = lpf;
            }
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
            AudioClip clip = evt.ShellKind == ShellKind.HighExplosive ? cannonHeClip : cannonApClip;
            float baseVol = evt.Team == CombatTeam.Player ? 0.85f : 0.65f;
            PlayLayered(clip, evt.MuzzlePosition, baseVol, Random.Range(0.94f, 1.06f), applyDistanceMuffle: true);
        }

        private void OnRicochet(RicochetEvent evt)
        {
            PlayLayered(ricochetClankClip, evt.Position, 0.80f, Random.Range(0.88f, 1.22f), applyDistanceMuffle: false);
        }

        private void OnExplosion(ExplosionEvent evt)
        {
            float vol = evt.IsMajor ? 0.92f : 0.55f;
            float pitch = evt.IsMajor ? Random.Range(0.84f, 0.98f) : Random.Range(1.02f, 1.15f);
            PlayLayered(explosionClip, evt.Position, vol, pitch, applyDistanceMuffle: true);
        }

        private void OnCoverCrumbled(CoverCrumbleEvent evt)
        {
            PlayLayered(coverCrumbleClip, evt.Position, evt.Destroyed ? 0.78f : 0.48f, Random.Range(0.90f, 1.12f), applyDistanceMuffle: true);
        }

        private void PlayLayered(AudioClip clip, Vector3 worldPos, float baseVolume, float pitch, bool applyDistanceMuffle)
        {
            if (clip == null || _voices == null || _voices.Length == 0)
            {
                return;
            }

            if (_mainCam == null)
            {
                _mainCam = Camera.main;
            }

            Vector3 listenerPos = _mainCam != null ? _mainCam.transform.position : Vector3.zero;
            float planarDist = Vector2.Distance(new Vector2(worldPos.x, worldPos.z), new Vector2(listenerPos.x, listenerPos.z));
            float distT = Mathf.InverseLerp(closeDistance, farMuffleDistance, planarDist);

            AudioSource src = _voices[_nextVoiceIndex];
            AudioLowPassFilter lpf = _filters[_nextVoiceIndex];
            _nextVoiceIndex = (_nextVoiceIndex + 1) % _voices.Length;

            src.transform.position = worldPos;
            src.clip = clip;
            src.pitch = pitch;
            src.volume = baseVolume * Mathf.Lerp(1f, 0.22f, distT);

            // Muffle distant explosions and artillery via low-pass cutoff
            if (lpf != null)
            {
                lpf.cutoffFrequency = applyDistanceMuffle ? Mathf.Lerp(22000f, 650f, distT) : 22000f;
            }

            src.Play();
        }
    }
}
