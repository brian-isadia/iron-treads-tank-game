using UnityEngine;

namespace IronTreads.Runtime.Performance
{
    /// <summary>
    /// Enforces Android 60 FPS lock and disables screen dimming prior to first scene load
    /// to control thermal throttling and frame pacing on mid-range mobile devices.
    /// </summary>
    public static class MobilePerformanceBootstrap
    {
        public const int TargetMobileFrameRate = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeMobileSettings()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetMobileFrameRate;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
