using IronTreads.Core.Math;

namespace IronTreads.Core.Vision
{
    public enum VisibilityState
    {
        Hidden = 0,
        Visible = 1,
        MemoryFade = 2,
        SoundPingOnly = 3
    }

    public readonly struct VisibilitySnapshot
    {
        public readonly VisibilityState State;
        public readonly float RenderAlpha;
        public readonly bool ShowSoundPing;
        public readonly Float3 SoundPingPosition;
        public readonly Float3 LastKnownPosition;

        public VisibilitySnapshot(
            VisibilityState state,
            float renderAlpha,
            bool showSoundPing,
            Float3 soundPingPosition,
            Float3 lastKnownPosition)
        {
            State = state;
            RenderAlpha = renderAlpha;
            ShowSoundPing = showSoundPing;
            SoundPingPosition = soundPingPosition;
            LastKnownPosition = lastKnownPosition;
        }
    }

    /// <summary>
    /// Evaluates Fog of War visibility for a tracked enemy unit, handling LoS spotting,
    /// spotted-memory fadeout, and transient gunshot radar pings when an unspotted enemy fires.
    /// </summary>
    public sealed class VisibilityEvaluator
    {
        private readonly float _memoryDurationSeconds;
        private readonly float _soundPingDurationSeconds;

        private float _memoryRemaining;
        private float _soundPingRemaining;
        private Float3 _lastKnownPosition;
        private Float3 _soundPingPosition;

        public VisibilityState CurrentState { get; private set; } = VisibilityState.Hidden;

        public VisibilityEvaluator(float memoryDurationSeconds = 1.5f, float soundPingDurationSeconds = 1.25f)
        {
            _memoryDurationSeconds = memoryDurationSeconds > 0f ? memoryDurationSeconds : 0.1f;
            _soundPingDurationSeconds = soundPingDurationSeconds > 0f ? soundPingDurationSeconds : 0.1f;
        }

        public void NotifyGunshot(Float3 shooterPosition)
        {
            _soundPingPosition = shooterPosition;
            _soundPingRemaining = _soundPingDurationSeconds;
        }

        public VisibilitySnapshot Tick(float deltaTime, bool inSightRange, bool hasClearLineOfSight, Float3 targetPosition)
        {
            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            if (_soundPingRemaining > 0f)
            {
                _soundPingRemaining = System.Math.Max(0f, _soundPingRemaining - deltaTime);
            }

            if (inSightRange && hasClearLineOfSight)
            {
                _memoryRemaining = _memoryDurationSeconds;
                _lastKnownPosition = targetPosition;
                CurrentState = VisibilityState.Visible;

                return new VisibilitySnapshot(
                    VisibilityState.Visible,
                    renderAlpha: 1f,
                    showSoundPing: false,
                    soundPingPosition: _soundPingPosition,
                    lastKnownPosition: _lastKnownPosition);
            }

            if (_memoryRemaining > 0f)
            {
                _memoryRemaining = System.Math.Max(0f, _memoryRemaining - deltaTime);
                if (_memoryRemaining > 0f)
                {
                    float alpha = Float3.Clamp01(_memoryRemaining / _memoryDurationSeconds);
                    CurrentState = VisibilityState.MemoryFade;
                    return new VisibilitySnapshot(
                        VisibilityState.MemoryFade,
                        renderAlpha: alpha,
                        showSoundPing: _soundPingRemaining > 0f,
                        soundPingPosition: _soundPingPosition,
                        lastKnownPosition: _lastKnownPosition);
                }
            }

            if (_soundPingRemaining > 0f)
            {
                CurrentState = VisibilityState.SoundPingOnly;
                return new VisibilitySnapshot(
                    VisibilityState.SoundPingOnly,
                    renderAlpha: 0f,
                    showSoundPing: true,
                    soundPingPosition: _soundPingPosition,
                    lastKnownPosition: _soundPingPosition);
            }

            CurrentState = VisibilityState.Hidden;
            return new VisibilitySnapshot(
                VisibilityState.Hidden,
                renderAlpha: 0f,
                showSoundPing: false,
                soundPingPosition: Float3.Zero,
                lastKnownPosition: _lastKnownPosition);
        }
    }
}
