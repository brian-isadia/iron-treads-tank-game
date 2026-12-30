using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronTreads.Editor
{
    /// <summary>
    /// Generates the shared 512x512 War Texture Atlas, GPU-instanced URP-compatible materials,
    /// and procedural 16-bit PCM WAV battlefield audio clips so the project is immediately playable.
    /// </summary>
    public static class ProceduralAssetSynthesizer
    {
        public sealed class SynthesizedMaterials
        {
            public Material TankInstanced;
            public Material TankTrack;
            public Material GroundDirt;
            public Material PerimeterWall;
            public Material CoverWood;
            public Material CoverSandbag;
            public Material CoverBrick;
            public Material CoverRubble;
            public Material Shell;
            public Material TreadDecal;
            public Material VisionOverlay;
            public Material SoundPing;
            public Material ParticleGlow;
        }

        public sealed class SynthesizedAudio
        {
            public AudioClip EngineIdle;
            public AudioClip CannonAP;
            public AudioClip CannonHE;
            public AudioClip Ricochet;
            public AudioClip Explosion;
            public AudioClip CoverCrumble;
        }

        public static Texture2D GenerateWarAtlas(string assetPath)
        {
            EnsureDirectoryForAsset(assetPath);

            const int size = 512;
            const int tile = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);

            Color[] palette =
            {
                new Color(0.45f, 0.50f, 0.36f), // 0: Olive armor
                new Color(0.75f, 0.66f, 0.48f), // 1: Desert armor
                new Color(0.58f, 0.64f, 0.70f), // 2: Winter steel
                new Color(0.56f, 0.24f, 0.22f), // 3: Enemy hull crimson
                new Color(0.16f, 0.16f, 0.17f), // 4: Steel treads
                new Color(0.56f, 0.39f, 0.23f), // 5: Wooden crate
                new Color(0.68f, 0.61f, 0.46f), // 6: Sandbag burlap
                new Color(0.60f, 0.31f, 0.24f), // 7: Red brick masonry
                new Color(0.38f, 0.33f, 0.25f), // 8: Muddy dirt terrain
                new Color(0.42f, 0.43f, 0.44f), // 9: Concrete wall
                new Color(0.28f, 0.26f, 0.24f), // 10: Rubble
                new Color(0.95f, 0.80f, 0.30f), // 11: Shell brass
                new Color(0.20f, 0.16f, 0.11f), // 12: Tread mud imprint
                new Color(0.28f, 0.78f, 0.55f), // 13: Sightline green
                new Color(0.95f, 0.22f, 0.20f), // 14: Radar ping red
                new Color(0.90f, 0.90f, 0.90f)  // 15: Neutral white
            };

            System.Random rng = new System.Random(1944);
            Color[] pixels = new Color[size * size];

            for (int ty = 0; ty < 4; ty++)
            {
                for (int tx = 0; tx < 4; tx++)
                {
                    int idx = ty * 4 + tx;
                    Color baseCol = palette[idx];

                    for (int y = 0; y < tile; y++)
                    {
                        for (int x = 0; x < tile; x++)
                        {
                            float grain = ((float)rng.NextDouble() - 0.5f) * 0.08f;
                            float seam = 0f;

                            // Subtle brick mortar or wooden slat lines for richer cover readability
                            if (idx == 7)
                            {
                                bool mortarY = (y % 16) < 2;
                                int offset = ((y / 16) % 2) * 16;
                                bool mortarX = ((x + offset) % 32) < 2;
                                if (mortarX || mortarY) seam = -0.14f;
                            }
                            else if (idx == 5)
                            {
                                if ((y % 24) < 2 || x < 4 || x > tile - 5) seam = -0.12f;
                            }
                            else if (idx == 4 || idx == 12)
                            {
                                if ((y % 14) < 4) seam = -0.09f;
                            }

                            Color c = new Color(
                                Mathf.Clamp01(baseCol.r + grain + seam),
                                Mathf.Clamp01(baseCol.g + grain + seam),
                                Mathf.Clamp01(baseCol.b + grain + seam),
                                1f);

                            pixels[(ty * tile + y) * size + (tx * tile + x)] = c;
                        }
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            File.WriteAllBytes(ToAbsolutePath(assetPath), pngBytes);
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        public static SynthesizedMaterials GenerateMaterials(string folderPath, Texture2D atlas)
        {
            SynthesizedMaterials mats = new SynthesizedMaterials();
            mats.TankInstanced = CreateOrUpdateMaterial($"{folderPath}/Mat_TankInstanced.mat", Color.white, atlas, new Vector2(0f, 0f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.35f);
            mats.TankTrack = CreateOrUpdateMaterial($"{folderPath}/Mat_TankTrack.mat", new Color(0.20f, 0.20f, 0.22f), atlas, new Vector2(0f, 0.25f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.15f);
            mats.GroundDirt = CreateOrUpdateMaterial($"{folderPath}/Mat_GroundDirt.mat", new Color(0.54f, 0.48f, 0.38f), atlas, new Vector2(0f, 0.50f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.08f);
            mats.PerimeterWall = CreateOrUpdateMaterial($"{folderPath}/Mat_PerimeterWall.mat", new Color(0.52f, 0.53f, 0.54f), atlas, new Vector2(0.25f, 0.50f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.12f);
            mats.CoverWood = CreateOrUpdateMaterial($"{folderPath}/Mat_CoverWood.mat", new Color(0.86f, 0.72f, 0.54f), atlas, new Vector2(0.25f, 0.25f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.12f);
            mats.CoverSandbag = CreateOrUpdateMaterial($"{folderPath}/Mat_CoverSandbag.mat", new Color(0.84f, 0.78f, 0.62f), atlas, new Vector2(0.50f, 0.25f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.06f);
            mats.CoverBrick = CreateOrUpdateMaterial($"{folderPath}/Mat_CoverBrick.mat", new Color(0.82f, 0.50f, 0.42f), atlas, new Vector2(0.75f, 0.25f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.10f);
            mats.CoverRubble = CreateOrUpdateMaterial($"{folderPath}/Mat_CoverRubble.mat", new Color(0.35f, 0.33f, 0.31f), atlas, new Vector2(0.50f, 0.50f), new Vector2(0.25f, 0.25f), transparent: false, instanced: true, smoothness: 0.05f);
            mats.Shell = CreateOrUpdateMaterial($"{folderPath}/Mat_Shell.mat", new Color(1f, 0.86f, 0.35f), null, Vector2.zero, Vector2.one, transparent: false, instanced: true, smoothness: 0.65f);
            mats.TreadDecal = CreateOrUpdateMaterial($"{folderPath}/Mat_TreadDecal.mat", new Color(0.18f, 0.14f, 0.10f, 0.55f), null, Vector2.zero, Vector2.one, transparent: true, instanced: true, smoothness: 0.0f);
            mats.VisionOverlay = CreateOrUpdateMaterial($"{folderPath}/Mat_VisionOverlay.mat", new Color(0.25f, 0.82f, 0.52f, 0.09f), null, Vector2.zero, Vector2.one, transparent: true, instanced: false, smoothness: 0.0f);
            mats.SoundPing = CreateOrUpdateMaterial($"{folderPath}/Mat_SoundPing.mat", new Color(1f, 0.20f, 0.18f, 0.72f), null, Vector2.zero, Vector2.one, transparent: true, instanced: true, smoothness: 0.0f);
            mats.ParticleGlow = CreateParticleMaterial($"{folderPath}/Mat_ParticleGlow.mat");
            return mats;
        }

        public static SynthesizedAudio GenerateAudioClips(string folderPath)
        {
            SynthesizedAudio audio = new SynthesizedAudio();
            audio.EngineIdle = WriteWavClip($"{folderPath}/EngineIdle.wav", 22050, 2.0f, SynthEngineIdle);
            audio.CannonAP = WriteWavClip($"{folderPath}/CannonAP.wav", 22050, 0.45f, SynthCannonAP);
            audio.CannonHE = WriteWavClip($"{folderPath}/CannonHE.wav", 22050, 0.72f, SynthCannonHE);
            audio.Ricochet = WriteWavClip($"{folderPath}/Ricochet.wav", 22050, 0.42f, SynthRicochet);
            audio.Explosion = WriteWavClip($"{folderPath}/Explosion.wav", 22050, 1.05f, SynthExplosion);
            audio.CoverCrumble = WriteWavClip($"{folderPath}/CoverCrumble.wav", 22050, 0.55f, SynthCoverCrumble);
            return audio;
        }

        private static Material CreateOrUpdateMaterial(
            string assetPath,
            Color color,
            Texture2D mainTex,
            Vector2 uvOffset,
            Vector2 uvScale,
            bool transparent,
            bool instanced,
            float smoothness)
        {
            EnsureDirectoryForAsset(assetPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.enableInstancing = instanced;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    mat.SetTextureOffset("_BaseMap", uvOffset);
                    mat.SetTextureScale("_BaseMap", uvScale);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", mainTex);
                    mat.SetTextureOffset("_MainTex", uvOffset);
                    mat.SetTextureScale("_MainTex", uvScale);
                }
            }

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateParticleMaterial(string assetPath)
        {
            EnsureDirectoryForAsset(assetPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Particles/Standard Unlit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.enableInstancing = true;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AudioClip WriteWavClip(string assetPath, int sampleRate, float durationSeconds, Func<int, int, float> sampleGenerator)
        {
            EnsureDirectoryForAsset(assetPath);
            int sampleCount = Mathf.Max(256, Mathf.RoundToInt(sampleRate * durationSeconds));
            short[] pcm = new short[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float sample = Mathf.Clamp(sampleGenerator(i, sampleRate), -1f, 1f);
                pcm[i] = (short)(sample * short.MaxValue);
            }

            string absPath = ToAbsolutePath(assetPath);
            using (FileStream fs = new FileStream(absPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                int byteRate = sampleRate * 2;
                int dataSize = sampleCount * 2;

                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataSize);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
                bw.Write(sampleRate);
                bw.Write(byteRate);
                bw.Write((short)2); // Block align
                bw.Write((short)16); // Bits per sample
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataSize);

                for (int i = 0; i < sampleCount; i++)
                {
                    bw.Write(pcm[i]);
                }
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        private static float SynthEngineIdle(int i, int sr)
        {
            float t = (float)i / sr;
            float baseTone = Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.45f;
            float harmonic = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.28f;
            float chug = Mathf.Sin(2f * Mathf.PI * 11.5f * t) * 0.22f + 0.78f;
            float rattle = DeterministicNoise(i) * 0.08f;
            return (baseTone + harmonic + rattle) * chug * 0.65f;
        }

        private static float SynthCannonAP(int i, int sr)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 14f);
            float punch = Mathf.Sin(2f * Mathf.PI * (170f * Mathf.Exp(-t * 9f) + 42f) * t) * 0.65f;
            float crack = DeterministicNoise(i) * Mathf.Exp(-t * 28f) * 0.75f;
            return (punch + crack) * env;
        }

        private static float SynthCannonHE(int i, int sr)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 7.5f);
            float boom = Mathf.Sin(2f * Mathf.PI * (115f * Mathf.Exp(-t * 5f) + 32f) * t) * 0.75f;
            float blast = DeterministicNoise(i) * Mathf.Exp(-t * 11f) * 0.60f;
            return (boom + blast) * env;
        }

        private static float SynthRicochet(int i, int sr)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 8.5f);
            float freq = 2400f * Mathf.Exp(-t * 5.2f) + 520f;
            float ring = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.60f
                + Mathf.Sin(2f * Mathf.PI * (freq * 1.48f) * t) * 0.30f;
            float clank = DeterministicNoise(i) * Mathf.Exp(-t * 55f) * 0.50f;
            return (ring + clank) * env;
        }

        private static float SynthExplosion(int i, int sr)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 4.2f);
            float sub = Mathf.Sin(2f * Mathf.PI * (75f * Mathf.Exp(-t * 3.5f) + 26f) * t) * 0.60f;
            float roar = (DeterministicNoise(i) + DeterministicNoise(i + 1)) * 0.45f;
            return (sub + roar) * env;
        }

        private static float SynthCoverCrumble(int i, int sr)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 8.0f);
            float grains = Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 22f * t)) * DeterministicNoise(i) * 0.85f;
            float thud = Mathf.Sin(2f * Mathf.PI * 95f * t) * Mathf.Exp(-t * 18f) * 0.45f;
            return (grains + thud) * env;
        }

        private static float DeterministicNoise(int seed)
        {
            unchecked
            {
                int n = (seed * 1103515245 + 12345) & 0x7fffffff;
                return (n / (float)0x3fffffff) - 1f;
            }
        }

        private static void EnsureDirectoryForAsset(string assetPath)
        {
            string abs = ToAbsolutePath(assetPath);
            string dir = Path.GetDirectoryName(abs);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        private static string ToAbsolutePath(string assetPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.Combine(projectRoot ?? string.Empty, assetPath);
        }
    }
}
