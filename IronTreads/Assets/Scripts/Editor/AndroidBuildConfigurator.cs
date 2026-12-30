using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronTreads.Editor
{
    /// <summary>
    /// Configures Unity 6 Android production PlayerSettings (IL2CPP, ARM64, Vulkan + OpenGLES3,
    /// Landscape orientation, Min SDK 26, Target SDK Auto, Medium Stripping, 60 FPS lock)
    /// and exposes a one-click Android APK build menu command.
    /// </summary>
    public static class AndroidBuildConfigurator
    {
        [MenuItem("Iron Treads/2. Apply Android Production Settings", false, 2)]
        public static void ApplyAndroidProductionSettings()
        {
            PlayerSettings.companyName = "IronTreadsStudio";
            PlayerSettings.productName = "Iron Treads";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.irontreads.tankwarfare");

            // Landscape tactical view lock
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Android IL2CPP + ARM64 + Medium managed stripping
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);

            // Minimum API 26 (Android 8.0) and Auto latest installed Target SDK
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

            // Vulkan with OpenGLES3 fallback for mid-range Android devices
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[]
            {
                GraphicsDeviceType.Vulkan,
                GraphicsDeviceType.OpenGLES3
            });

            // Disable VSync so Application.targetFrameRate = 60 controls frame pacing cleanly
            QualitySettings.vSyncCount = 0;

            AssetDatabase.SaveAssets();
            Debug.Log("[Iron Treads] Android production settings applied (IL2CPP, ARM64, Vulkan/GLES3, Landscape, API 26+, vSync=0).");
        }

        [MenuItem("Iron Treads/3. Build Android APK", false, 3)]
        public static void BuildAndroidApk()
        {
            if (EditorBuildSettings.scenes == null || EditorBuildSettings.scenes.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "Build Scenes Missing",
                    "Run 'Iron Treads > 1. Build All Assets, Prefabs & Scenes' first before building the Android APK.",
                    "OK");
                return;
            }

            ApplyAndroidProductionSettings();

            string outputDir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "Builds/Android");
            if (!Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            string apkPath = Path.Combine(outputDir, "IronTreads.apk");
            string[] enabledScenes = new string[EditorBuildSettings.scenes.Length];
            for (int i = 0; i < EditorBuildSettings.scenes.Length; i++)
            {
                enabledScenes[i] = EditorBuildSettings.scenes[i].path;
            }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = enabledScenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                float sizeMb = report.summary.totalSize / (1024f * 1024f);
                Debug.Log($"[Iron Treads] Android APK built successfully: {apkPath} ({sizeMb:F2} MB)");
            }
            else
            {
                Debug.LogError($"[Iron Treads] Android APK build failed with status: {report.summary.result}");
            }
        }
    }
}
