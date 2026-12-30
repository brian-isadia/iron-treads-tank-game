using System.Collections.Generic;
using System.IO;
using IronTreads.Core.Ballistics;
using IronTreads.Core.Destructibles;
using IronTreads.Runtime;
using IronTreads.Runtime.AI;
using IronTreads.Runtime.Combat;
using IronTreads.Runtime.Environment;
using IronTreads.Runtime.Input;
using IronTreads.Runtime.Juice;
using IronTreads.Runtime.Performance;
using IronTreads.Runtime.Progression;
using IronTreads.Runtime.Tank;
using IronTreads.Runtime.UI;
using IronTreads.Runtime.Vision;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IronTreads.Editor
{
    /// <summary>
    /// One-click Unity 6 Editor project builder: configures Tags/Layers/Collision Matrix, synthesizes
    /// the War Texture Atlas & procedural WAV clips, generates all ScriptableObjects and low-poly 3D prefabs,
    /// builds the Garage + 3 Escalating Skirmish Mission scenes with Static Batching & baked NavMeshSurfaces,
    /// and registers BuildSettings scenes.
    /// </summary>
    public static class TankGameProjectSetup
    {
        private sealed class ProjectAssets
        {
            public ProceduralAssetSynthesizer.SynthesizedMaterials Mats;
            public ProceduralAssetSynthesizer.SynthesizedAudio Audio;
            public InputActionAsset InputActions;

            public ShellDefinitionSO ShellAP;
            public ShellDefinitionSO ShellHE;

            public CoverDefinitionSO CoverWood;
            public CoverDefinitionSO CoverSandbags;
            public CoverDefinitionSO CoverBrick;

            public EnemyArchetypeSO EnemyLight;
            public EnemyArchetypeSO EnemyMedium;
            public EnemyArchetypeSO EnemyHeavy;

            public TankUpgradeCatalogSO UpgradeCatalog;
            public MissionDefinitionSO[] Missions;

            public GameObject PlayerTankPrefab;
            public GameObject EnemyLightPrefab;
            public GameObject EnemyMediumPrefab;
            public GameObject EnemyHeavyPrefab;

            public GameObject CoverWoodPrefab;
            public GameObject CoverSandbagPrefab;
            public GameObject CoverBrickPrefab;

            public TankProjectile ShellProjectilePrefab;
            public Renderer TreadDecalPrefab;
            public GameObject SoundPingPrefab;
            public ParticleSystem VfxMuzzlePrefab;
            public ParticleSystem VfxRicochetPrefab;
            public ParticleSystem VfxExplosionPrefab;
            public ParticleSystem VfxCrumblePrefab;
        }

        [MenuItem("Iron Treads/1. Build All Assets, Prefabs & Scenes", false, 1)]
        public static void BuildAllProjectAssetsAndScenes()
        {
            EnsureFolders();
            ConfigureTagsLayersAndPhysics();

            ProjectAssets assets = new ProjectAssets();
            Texture2D atlas = ProceduralAssetSynthesizer.GenerateWarAtlas("Assets/Art/Textures/WarAtlas.png");
            assets.Mats = ProceduralAssetSynthesizer.GenerateMaterials("Assets/Art/Materials", atlas);
            assets.Audio = ProceduralAssetSynthesizer.GenerateAudioClips("Assets/Audio");
            assets.InputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/TankControls.inputactions");

            CreateScriptableObjects(assets);
            CreatePrefabs(assets);

            string garageScenePath = BuildGarageScene(assets);
            string m1Path = BuildMissionScene(assets, 0, "Assets/Scenes/Mission01_Outpost.unity", "Mission02_Brickyard");
            string m2Path = BuildMissionScene(assets, 1, "Assets/Scenes/Mission02_Brickyard.unity", "Mission03_Citadel");
            string m3Path = BuildMissionScene(assets, 2, "Assets/Scenes/Mission03_Citadel.unity", "");

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(garageScenePath, true),
                new EditorBuildSettingsScene(m1Path, true),
                new EditorBuildSettingsScene(m2Path, true),
                new EditorBuildSettingsScene(m3Path, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(garageScenePath, OpenSceneMode.Single);
            Debug.Log("[Iron Treads] Complete project generated: Atlas, Audio, ScriptableObjects, Prefabs, 4 Scenes & baked NavMeshes ready!");
            EditorUtility.DisplayDialog(
                "Iron Treads Setup Complete",
                "Generated WarAtlas, GPU-instanced materials, procedural audio clips, ScriptableObjects, prefabs, Garage + 3 Mission scenes, and baked NavMeshes.\n\nPress Play to launch from MainMenu_Garage, or open Mission01_Outpost directly!",
                "OK");
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/Art/Textures",
                "Assets/Art/Materials",
                "Assets/Audio",
                "Assets/Data/Shells",
                "Assets/Data/Cover",
                "Assets/Data/Enemies",
                "Assets/Data/Progression",
                "Assets/Prefabs/Tanks",
                "Assets/Prefabs/Cover",
                "Assets/Prefabs/Combat",
                "Assets/Prefabs/VFX",
                "Assets/Scenes"
            };

            string root = Path.GetDirectoryName(Application.dataPath);
            for (int i = 0; i < folders.Length; i++)
            {
                string full = Path.Combine(root ?? string.Empty, folders[i]);
                if (!Directory.Exists(full))
                {
                    Directory.CreateDirectory(full);
                }
            }
        }

        private static void ConfigureTagsLayersAndPhysics()
        {
            UnityEngine.Object tagManagerAsset = AssetDatabase.LoadMainAssetAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAsset != null)
            {
                SerializedObject tagMgr = new SerializedObject(tagManagerAsset);
                AddTagIfMissing(tagMgr, GameTags.Enemy);
                AddTagIfMissing(tagMgr, GameTags.Cover);
                AddTagIfMissing(tagMgr, GameTags.Projectile);

                SetUserLayer(tagMgr, 6, GameLayers.Ground);
                SetUserLayer(tagMgr, 7, GameLayers.PlayerTank);
                SetUserLayer(tagMgr, 8, GameLayers.EnemyTank);
                SetUserLayer(tagMgr, 9, GameLayers.Cover);
                SetUserLayer(tagMgr, 10, GameLayers.Projectile);

                tagMgr.ApplyModifiedPropertiesWithoutUndo();
            }

            // Enable both Input System & Legacy fallback so UGUI + InputSystemUIInputModule work smoothly immediately
            UnityEngine.Object projectSettings = AssetDatabase.LoadMainAssetAtPath("ProjectSettings/ProjectSettings.asset");
            if (projectSettings != null)
            {
                SerializedObject ps = new SerializedObject(projectSettings);
                SerializedProperty inputHandler = ps.FindProperty("activeInputHandler");
                if (inputHandler != null && inputHandler.intValue == 0)
                {
                    inputHandler.intValue = 2;
                    ps.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            int projLayer = LayerMask.NameToLayer(GameLayers.Projectile);
            if (projLayer >= 0)
            {
                Physics.IgnoreLayerCollision(projLayer, projLayer, true);
            }
        }

        private static void AddTagIfMissing(SerializedObject tagMgr, string tag)
        {
            SerializedProperty tagsProp = tagMgr.FindProperty("tags");
            if (tagsProp == null) return;
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag) return;
            }
            int idx = tagsProp.arraySize;
            tagsProp.InsertArrayElementAtIndex(idx);
            tagsProp.GetArrayElementAtIndex(idx).stringValue = tag;
        }

        private static void SetUserLayer(SerializedObject tagMgr, int layerIndex, string layerName)
        {
            SerializedProperty layersProp = tagMgr.FindProperty("layers");
            if (layersProp != null && layerIndex < layersProp.arraySize)
            {
                SerializedProperty slot = layersProp.GetArrayElementAtIndex(layerIndex);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = layerName;
                }
            }
        }

        private static void CreateScriptableObjects(ProjectAssets a)
        {
            a.ShellAP = CreateOrLoadAsset<ShellDefinitionSO>("Assets/Data/Shells/Shell_AP.asset");
            a.ShellAP.displayName = "Armor-Piercing (AP)";
            a.ShellAP.shortCode = "AP";
            a.ShellAP.shellKind = ShellKind.ArmorPiercing;
            a.ShellAP.muzzleSpeed = 42f;
            a.ShellAP.gravityScale = 1.4f;
            a.ShellAP.baseDamage = 58f;
            a.ShellAP.armorPenetrationMm = 115f;
            a.ShellAP.autoRicochetAngleDeg = 65f;
            a.ShellAP.ricochetSpeedRetention = 0.62f;
            a.ShellAP.splashRadius = 0f;
            a.ShellAP.coverDamageMultiplier = 0.9f;
            a.ShellAP.shellTint = new Color(1f, 0.90f, 0.40f, 1f);
            EditorUtility.SetDirty(a.ShellAP);

            a.ShellHE = CreateOrLoadAsset<ShellDefinitionSO>("Assets/Data/Shells/Shell_HE.asset");
            a.ShellHE.displayName = "High-Explosive (HE)";
            a.ShellHE.shortCode = "HE";
            a.ShellHE.shellKind = ShellKind.HighExplosive;
            a.ShellHE.muzzleSpeed = 24f;
            a.ShellHE.gravityScale = 7.2f;
            a.ShellHE.baseDamage = 48f;
            a.ShellHE.armorPenetrationMm = 42f;
            a.ShellHE.autoRicochetAngleDeg = 82f;
            a.ShellHE.ricochetSpeedRetention = 0.35f;
            a.ShellHE.splashRadius = 5.0f;
            a.ShellHE.coverDamageMultiplier = 2.2f;
            a.ShellHE.shellTint = new Color(1f, 0.44f, 0.16f, 1f);
            EditorUtility.SetDirty(a.ShellHE);

            a.CoverWood = CreateOrLoadAsset<CoverDefinitionSO>("Assets/Data/Cover/Cover_Crate.asset");
            a.CoverWood.coverName = "Wooden Supply Crate";
            a.CoverWood.materialKind = CoverMaterialKind.WoodenCrate;
            a.CoverWood.maxHealth = 60f;
            a.CoverWood.apDamageMultiplier = 1.15f;
            a.CoverWood.heDamageMultiplier = 2.4f;
            EditorUtility.SetDirty(a.CoverWood);

            a.CoverSandbags = CreateOrLoadAsset<CoverDefinitionSO>("Assets/Data/Cover/Cover_Sandbags.asset");
            a.CoverSandbags.coverName = "Sandbag Emplacement";
            a.CoverSandbags.materialKind = CoverMaterialKind.Sandbags;
            a.CoverSandbags.maxHealth = 150f;
            a.CoverSandbags.apDamageMultiplier = 0.75f;
            a.CoverSandbags.heDamageMultiplier = 2.1f;
            EditorUtility.SetDirty(a.CoverSandbags);

            a.CoverBrick = CreateOrLoadAsset<CoverDefinitionSO>("Assets/Data/Cover/Cover_BrickWall.asset");
            a.CoverBrick.coverName = "Reinforced Brick Wall";
            a.CoverBrick.materialKind = CoverMaterialKind.BrickWall;
            a.CoverBrick.maxHealth = 280f;
            a.CoverBrick.apDamageMultiplier = 0.85f;
            a.CoverBrick.heDamageMultiplier = 2.2f;
            EditorUtility.SetDirty(a.CoverBrick);

            a.EnemyLight = CreateOrLoadAsset<EnemyArchetypeSO>("Assets/Data/Enemies/Enemy_Light.asset");
            a.EnemyLight.archetypeName = "Recon Scout";
            a.EnemyLight.hullTint = new Color(0.68f, 0.34f, 0.24f, 1f);
            a.EnemyLight.visualScale = 0.86f;
            a.EnemyLight.maxHealth = 115f;
            a.EnemyLight.frontArmorMm = 55f;
            a.EnemyLight.maxMoveSpeed = 8.4f;
            a.EnemyLight.accelerationForce = 135f;
            a.EnemyLight.hullTurnTorque = 78f;
            a.EnemyLight.turretTraverseDegPerSec = 105f;
            a.EnemyLight.reloadSeconds = 2.4f;
            a.EnemyLight.preferredMinRange = 11f;
            a.EnemyLight.preferredMaxRange = 17f;
            EditorUtility.SetDirty(a.EnemyLight);

            a.EnemyMedium = CreateOrLoadAsset<EnemyArchetypeSO>("Assets/Data/Enemies/Enemy_Medium.asset");
            a.EnemyMedium.archetypeName = "Line Medium";
            a.EnemyMedium.hullTint = new Color(0.55f, 0.22f, 0.22f, 1f);
            a.EnemyMedium.visualScale = 1.0f;
            a.EnemyMedium.maxHealth = 175f;
            a.EnemyMedium.frontArmorMm = 85f;
            a.EnemyMedium.maxMoveSpeed = 6.4f;
            a.EnemyMedium.accelerationForce = 112f;
            a.EnemyMedium.hullTurnTorque = 60f;
            a.EnemyMedium.turretTraverseDegPerSec = 82f;
            a.EnemyMedium.reloadSeconds = 2.75f;
            a.EnemyMedium.preferredMinRange = 14f;
            a.EnemyMedium.preferredMaxRange = 22f;
            EditorUtility.SetDirty(a.EnemyMedium);

            a.EnemyHeavy = CreateOrLoadAsset<EnemyArchetypeSO>("Assets/Data/Enemies/Enemy_Heavy.asset");
            a.EnemyHeavy.archetypeName = "Iron Siege Heavy";
            a.EnemyHeavy.hullTint = new Color(0.32f, 0.24f, 0.28f, 1f);
            a.EnemyHeavy.visualScale = 1.18f;
            a.EnemyHeavy.maxHealth = 285f;
            a.EnemyHeavy.frontArmorMm = 128f;
            a.EnemyHeavy.maxMoveSpeed = 4.6f;
            a.EnemyHeavy.accelerationForce = 92f;
            a.EnemyHeavy.hullTurnTorque = 48f;
            a.EnemyHeavy.turretTraverseDegPerSec = 58f;
            a.EnemyHeavy.reloadSeconds = 3.4f;
            a.EnemyHeavy.preferredMinRange = 17f;
            a.EnemyHeavy.preferredMaxRange = 26f;
            EditorUtility.SetDirty(a.EnemyHeavy);

            a.UpgradeCatalog = CreateOrLoadAsset<TankUpgradeCatalogSO>("Assets/Data/Progression/TankUpgradeCatalog.asset");
            EditorUtility.SetDirty(a.UpgradeCatalog);

            MissionDefinitionSO m1 = CreateOrLoadAsset<MissionDefinitionSO>("Assets/Data/Progression/Mission01_Outpost.asset");
            m1.missionIndex = 0;
            m1.missionTitle = "Mission 01: Outpost Crossroads";
            m1.sceneName = "Mission01_Outpost";
            m1.briefing = "Sweep a recon outpost defended by 3 armored units behind wooden crates and sandbags.";
            m1.difficultyLabel = "RECON";
            m1.enemyCount = 3;
            m1.baseRewardBonds = 350;
            m1.bondsPerKill = 45;
            EditorUtility.SetDirty(m1);

            MissionDefinitionSO m2 = CreateOrLoadAsset<MissionDefinitionSO>("Assets/Data/Progression/Mission02_Brickyard.asset");
            m2.missionIndex = 1;
            m2.missionTitle = "Mission 02: Brickyard Ambush";
            m2.sceneName = "Mission02_Brickyard";
            m2.briefing = "Navigate tight brick alleys under Fog of War against 5 flanking mediums and a dug-in heavy.";
            m2.difficultyLabel = "VETERAN";
            m2.enemyCount = 5;
            m2.baseRewardBonds = 650;
            m2.bondsPerKill = 55;
            EditorUtility.SetDirty(m2);

            MissionDefinitionSO m3 = CreateOrLoadAsset<MissionDefinitionSO>("Assets/Data/Progression/Mission03_Citadel.asset");
            m3.missionIndex = 2;
            m3.missionTitle = "Mission 03: Iron Citadel";
            m3.sceneName = "Mission03_Citadel";
            m3.briefing = "Breach concentric fortification rings and defeat 7 elite armored units including dual siege heavies.";
            m3.difficultyLabel = "ELITE";
            m3.enemyCount = 7;
            m3.baseRewardBonds = 1100;
            m3.bondsPerKill = 70;
            EditorUtility.SetDirty(m3);

            a.Missions = new[] { m1, m2, m3 };
        }

        private static void CreatePrefabs(ProjectAssets a)
        {
            a.ShellProjectilePrefab = BuildShellPrefab(a);
            a.TreadDecalPrefab = BuildTreadDecalPrefab(a);
            a.SoundPingPrefab = BuildSoundPingPrefab(a);

            a.VfxMuzzlePrefab = BuildParticlePrefab("Assets/Prefabs/VFX/Vfx_MuzzleFlash.prefab", a.Mats.ParticleGlow, new Color(1f, 0.78f, 0.25f), 0.35f, 12, 5.5f, 0.45f);
            a.VfxRicochetPrefab = BuildParticlePrefab("Assets/Prefabs/VFX/Vfx_RicochetSparks.prefab", a.Mats.ParticleGlow, new Color(0.92f, 0.96f, 1f), 0.48f, 18, 10.5f, 0.22f);
            a.VfxExplosionPrefab = BuildParticlePrefab("Assets/Prefabs/VFX/Vfx_Explosion.prefab", a.Mats.ParticleGlow, new Color(1f, 0.42f, 0.12f), 0.85f, 28, 7.5f, 1.15f);
            a.VfxCrumblePrefab = BuildParticlePrefab("Assets/Prefabs/VFX/Vfx_CoverCrumble.prefab", a.Mats.ParticleGlow, new Color(0.62f, 0.48f, 0.34f), 0.70f, 20, 5.0f, 0.45f);

            a.CoverWoodPrefab = BuildCoverPrefab("Assets/Prefabs/Cover/Cover_Crate.prefab", a.CoverWood, a.Mats.CoverWood, a.Mats.CoverRubble, new Vector3(2.2f, 1.4f, 2.2f));
            a.CoverSandbagPrefab = BuildCoverPrefab("Assets/Prefabs/Cover/Cover_Sandbags.prefab", a.CoverSandbags, a.Mats.CoverSandbag, a.Mats.CoverRubble, new Vector3(4.2f, 1.35f, 1.5f));
            a.CoverBrickPrefab = BuildCoverPrefab("Assets/Prefabs/Cover/Cover_BrickWall.prefab", a.CoverBrick, a.Mats.CoverBrick, a.Mats.CoverRubble, new Vector3(5.6f, 2.2f, 1.1f));

            a.PlayerTankPrefab = BuildTankPrefab("Assets/Prefabs/Tanks/PlayerTank.prefab", a, isPlayer: true, archetype: null);
            a.EnemyLightPrefab = BuildTankPrefab("Assets/Prefabs/Tanks/EnemyTank_Light.prefab", a, isPlayer: false, archetype: a.EnemyLight);
            a.EnemyMediumPrefab = BuildTankPrefab("Assets/Prefabs/Tanks/EnemyTank_Medium.prefab", a, isPlayer: false, archetype: a.EnemyMedium);
            a.EnemyHeavyPrefab = BuildTankPrefab("Assets/Prefabs/Tanks/EnemyTank_Heavy.prefab", a, isPlayer: false, archetype: a.EnemyHeavy);
        }

        private static TankProjectile BuildShellPrefab(ProjectAssets a)
        {
            GameObject root = new GameObject("ShellProjectile");
            root.tag = GameTags.Projectile;
            SetLayerRecursive(root, LayerMask.NameToLayer(GameLayers.Projectile));

            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            mesh.name = "ShellMesh";
            mesh.transform.SetParent(root.transform, false);
            mesh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            mesh.transform.localScale = new Vector3(0.22f, 0.42f, 0.22f);
            UnityEngine.Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.GetComponent<Renderer>().sharedMaterial = a.Mats.Shell;

            TrailRenderer trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.22f;
            trail.startWidth = 0.20f;
            trail.endWidth = 0.02f;
            trail.sharedMaterial = a.Mats.ParticleGlow;

            TankProjectile proj = root.AddComponent<TankProjectile>();
            proj.shellRenderer = mesh.GetComponent<Renderer>();
            proj.trailRenderer = trail;
            proj.hitLayerMask = BuildHitMask();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Combat/ShellProjectile.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return saved.GetComponent<TankProjectile>();
        }

        private static Renderer BuildTreadDecalPrefab(ProjectAssets a)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "TreadDecal";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(0.42f, 0.85f, 1f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = a.Mats.TreadDecal;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/VFX/TreadDecal.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return saved.GetComponent<Renderer>();
        }

        private static GameObject BuildSoundPingPrefab(ProjectAssets a)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "SoundPingMarker";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(2.8f, 0.08f, 2.8f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = a.Mats.SoundPing;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/VFX/SoundPingMarker.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        private static ParticleSystem BuildParticlePrefab(
            string path,
            Material mat,
            Color color,
            float lifetime,
            int burstCount,
            float speed,
            float startSize)
        {
            GameObject go = new GameObject(Path.GetFileNameWithoutExtension(path));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.duration = lifetime;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = startSize;
            main.startColor = color;
            main.maxParticles = burstCount * 2;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return saved.GetComponent<ParticleSystem>();
        }

        private static GameObject BuildCoverPrefab(
            string path,
            CoverDefinitionSO def,
            Material mainMat,
            Material rubbleMat,
            Vector3 size)
        {
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
            root.tag = GameTags.Cover;
            SetLayerRecursive(root, LayerMask.NameToLayer(GameLayers.Cover));

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = size;
            col.center = new Vector3(0f, size.y * 0.5f, 0f);

            NavMeshObstacle obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = size;
            obstacle.center = new Vector3(0f, size.y * 0.5f, 0f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            GameObject intact = CreateCoverVisualChild(root.transform, "IntactVisual", mainMat, size, 1.0f);
            GameObject damaged = CreateCoverVisualChild(root.transform, "DamagedVisual", mainMat, new Vector3(size.x * 0.94f, size.y * 0.72f, size.z * 0.94f), 0.85f);
            GameObject critical = CreateCoverVisualChild(root.transform, "CriticalVisual", mainMat, new Vector3(size.x * 0.78f, size.y * 0.42f, size.z * 0.82f), 0.65f);
            GameObject rubble = CreateCoverVisualChild(root.transform, "RubbleVisual", rubbleMat, new Vector3(size.x * 1.05f, 0.14f, size.z * 1.05f), 1.0f);

            damaged.SetActive(false);
            critical.SetActive(false);
            rubble.SetActive(false);

            DestructibleCover cover = root.AddComponent<DestructibleCover>();
            cover.definition = def;
            cover.intactVisual = intact;
            cover.damagedVisual = damaged;
            cover.criticalVisual = critical;
            cover.rubbleVisual = rubble;
            cover.coverCollider = col;
            cover.navMeshObstacle = obstacle;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject CreateCoverVisualChild(Transform parent, string name, Material mat, Vector3 scale, float tintBrightness)
        {
            GameObject child = GameObject.CreatePrimitive(PrimitiveType.Cube);
            child.name = name;
            child.transform.SetParent(parent, false);
            child.transform.localScale = scale;
            child.transform.localPosition = new Vector3(0f, scale.y * 0.5f, 0f);
            UnityEngine.Object.DestroyImmediate(child.GetComponent<Collider>());
            child.GetComponent<Renderer>().sharedMaterial = mat;
            return child;
        }

        private static GameObject BuildTankPrefab(string path, ProjectAssets a, bool isPlayer, EnemyArchetypeSO archetype)
        {
            float scale = archetype != null ? archetype.visualScale : 1.0f;

            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
            root.tag = isPlayer ? GameTags.Player : GameTags.Enemy;
            int layer = LayerMask.NameToLayer(isPlayer ? GameLayers.PlayerTank : GameLayers.EnemyTank);

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = isPlayer ? 16f : (14f * scale);
            rb.useGravity = false;
            rb.linearDamping = 2.6f;
            rb.angularDamping = 4.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            BoxCollider hullCol = root.AddComponent<BoxCollider>();
            hullCol.size = new Vector3(2.2f * scale, 1.3f * scale, 3.1f * scale);
            hullCol.center = new Vector3(0f, 0.72f * scale, 0f);

            List<Renderer> tintedRenderers = new List<Renderer>();

            // Hull body
            GameObject hullBody = CreateBoxPart(root.transform, "HullBody", new Vector3(0f, 0.58f * scale, 0f), new Vector3(1.75f * scale, 0.72f * scale, 2.95f * scale), a.Mats.TankInstanced);
            tintedRenderers.Add(hullBody.GetComponent<Renderer>());

            // Sloped front glacis indicator
            GameObject glacis = CreateBoxPart(root.transform, "FrontGlacis", new Vector3(0f, 0.62f * scale, 1.38f * scale), new Vector3(1.65f * scale, 0.42f * scale, 0.65f * scale), a.Mats.TankInstanced);
            glacis.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            tintedRenderers.Add(glacis.GetComponent<Renderer>());

            // Left & right steel tracks
            CreateBoxPart(root.transform, "TrackLeft", new Vector3(-0.98f * scale, 0.36f * scale, 0f), new Vector3(0.42f * scale, 0.64f * scale, 3.15f * scale), a.Mats.TankTrack);
            CreateBoxPart(root.transform, "TrackRight", new Vector3(0.98f * scale, 0.36f * scale, 0f), new Vector3(0.42f * scale, 0.64f * scale, 3.15f * scale), a.Mats.TankTrack);

            // Independent Turret Pivot (decoupled from Hull)
            GameObject turretPivot = new GameObject("TurretPivot");
            turretPivot.transform.SetParent(root.transform, false);
            turretPivot.transform.localPosition = new Vector3(0f, 1.12f * scale, -0.05f * scale);

            GameObject turretHousing = CreateBoxPart(turretPivot.transform, "TurretHousing", Vector3.zero, new Vector3(1.32f * scale, 0.58f * scale, 1.55f * scale), a.Mats.TankInstanced);
            tintedRenderers.Add(turretHousing.GetComponent<Renderer>());

            GameObject cupola = CreateBoxPart(turretPivot.transform, "CommanderCupola", new Vector3(-0.22f * scale, 0.34f * scale, -0.18f * scale), new Vector3(0.48f * scale, 0.18f * scale, 0.48f * scale), a.Mats.TankInstanced);
            tintedRenderers.Add(cupola.GetComponent<Renderer>());

            // Gun Barrel + Muzzle
            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "GunBarrel";
            barrel.transform.SetParent(turretPivot.transform, false);
            barrel.transform.localPosition = new Vector3(0f, 0.02f * scale, 1.45f * scale);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.19f * scale, 1.15f * scale, 0.19f * scale);
            UnityEngine.Object.DestroyImmediate(barrel.GetComponent<Collider>());
            barrel.GetComponent<Renderer>().sharedMaterial = a.Mats.TankTrack;

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(turretPivot.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.02f * scale, 2.65f * scale);

            // Core Tank Scripts
            TankHullController hullCtrl = root.AddComponent<TankHullController>();
            TankTurretController turretCtrl = turretPivot.AddComponent<TankTurretController>();
            turretCtrl.turretPivot = turretPivot.transform;
            turretCtrl.barrelVisual = barrel.transform;
            turretCtrl.muzzlePoint = muzzle.transform;
            turretCtrl.team = isPlayer ? CombatTeam.Player : CombatTeam.Enemy;
            turretCtrl.armorPiercingShell = a.ShellAP;
            turretCtrl.highExplosiveShell = a.ShellHE;

            TankHealth health = root.AddComponent<TankHealth>();
            health.team = isPlayer ? CombatTeam.Player : CombatTeam.Enemy;
            health.hullAndTurretRenderers = tintedRenderers.ToArray();

            TreadTrackEmitter tracks = root.AddComponent<TreadTrackEmitter>();
            tracks.hullController = hullCtrl;
            tracks.lateralTrackOffset = 0.96f * scale;

            AudioSource engineSrc = root.AddComponent<AudioSource>();
            engineSrc.playOnAwake = false;
            TankAudioController audioCtrl = root.AddComponent<TankAudioController>();
            audioCtrl.hullController = hullCtrl;
            audioCtrl.tankHealth = health;
            audioCtrl.engineIdleLoop = a.Audio.EngineIdle;

            if (isPlayer)
            {
                PlayerTankController playerCtrl = root.AddComponent<PlayerTankController>();
                playerCtrl.hullController = hullCtrl;
                playerCtrl.turretController = turretCtrl;
                playerCtrl.health = health;
                playerCtrl.upgradeCatalog = a.UpgradeCatalog;
            }
            else
            {
                NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 1.45f * scale;
                agent.height = 1.8f * scale;
                agent.speed = archetype != null ? archetype.maxMoveSpeed : 6f;
                agent.angularSpeed = 140f;
                agent.acceleration = 14f;
                agent.updatePosition = false;
                agent.updateRotation = false;

                EnemyTankAI ai = root.AddComponent<EnemyTankAI>();
                ai.archetype = archetype;
                ai.hullController = hullCtrl;
                ai.turretController = turretCtrl;
                ai.health = health;
                ai.navAgent = agent;
                ai.lineOfSightBlockers = BuildCoverMask();
            }

            SetLayerRecursive(root, layer);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static string BuildGarageScene(ProjectAssets a)
        {
            const string path = "Assets/Scenes/MainMenu_Garage.unity";
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting & Turntable Camera
            CreateDirectionalLight(new Vector3(45f, -30f, 0f), 1.15f);
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.15f, 1f);
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 5.2f, -9.2f);
            camGo.transform.rotation = Quaternion.Euler(24f, 0f, 0f);

            // Garage Pedestal & Rotating Showcase Tank
            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "GaragePedestal";
            pedestal.transform.position = new Vector3(-2.6f, -0.25f, 0f);
            pedestal.transform.localScale = new Vector3(6.2f, 0.25f, 6.2f);
            pedestal.GetComponent<Renderer>().sharedMaterial = a.Mats.PerimeterWall;
            MarkStatic(pedestal);

            GameObject showcase = (GameObject)PrefabUtility.InstantiatePrefab(a.PlayerTankPrefab);
            showcase.name = "ShowcaseTank";
            showcase.transform.position = new Vector3(-2.6f, 0f, 0f);
            showcase.transform.rotation = Quaternion.Euler(0f, 145f, 0f);
            // Disable gameplay controllers on garage preview model
            UnityEngine.Object.DestroyImmediate(showcase.GetComponent<PlayerTankController>());
            UnityEngine.Object.DestroyImmediate(showcase.GetComponent<TankHullController>());
            UnityEngine.Object.DestroyImmediate(showcase.GetComponent<TreadTrackEmitter>());
            UnityEngine.Object.DestroyImmediate(showcase.GetComponent<TankAudioController>());
            Rigidbody showcaseRb = showcase.GetComponent<Rigidbody>();
            if (showcaseRb != null) showcaseRb.isKinematic = true;

            // EventSystem & Garage Canvas
            CreateEventSystem();
            Canvas canvas = CreateScaledCanvas("GarageCanvas");
            GarageUIController ui = canvas.gameObject.AddComponent<GarageUIController>();
            ui.upgradeCatalog = a.UpgradeCatalog;
            ui.missions = a.Missions;
            ui.showcaseTankRoot = showcase.transform;
            ui.showcaseTankHealth = showcase.GetComponent<TankHealth>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Title Header
            CreateLabel(canvas.transform, font, "IRON TREADS — COMMAND GARAGE", 34, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -48f), new Vector2(720f, 54f), new Color(0.95f, 0.84f, 0.45f));

            ui.warBondsText = CreateLabel(canvas.transform, font, "WAR BONDS: 200", 28, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -48f), new Vector2(420f, 48f), new Color(0.55f, 0.96f, 0.58f));

            // Right Panel: Upgrades & Loadout
            RectTransform rightPanel = CreatePanel(canvas.transform, "GaragePanel",
                new Vector2(0.46f, 0.08f), new Vector2(0.97f, 0.86f), new Color(0.08f, 0.10f, 0.12f, 0.88f));

            CreateLabel(rightPanel, font, "ARMOR & FIREPOWER UPGRADES", 24, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -26f), new Vector2(-48f, 36f), Color.white);

            ui.upgradeStatLabels = new Text[4];
            ui.upgradeBuyButtons = new Button[4];
            ui.upgradeBuyButtonLabels = new Text[4];

            for (int i = 0; i < 4; i++)
            {
                float y = -76f - (i * 58f);
                ui.upgradeStatLabels[i] = CreateLabel(rightPanel, font, $"Track {i}", 20, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(24f, y), new Vector2(-12f, 44f), new Color(0.90f, 0.92f, 0.95f));

                Button buyBtn = CreateButton(rightPanel, font, "UPGRADE", 18,
                    new Vector2(0.70f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, y), new Vector2(0f, 44f),
                    new Color(0.24f, 0.48f, 0.28f), out Text buyTxt);
                ui.upgradeBuyButtons[i] = buyBtn;
                ui.upgradeBuyButtonLabels[i] = buyTxt;
            }

            // Loadout Toggle Row (Camo + Starting Shell)
            ui.cycleCamoButton = CreateButton(rightPanel, font, "CAMO: Olive Drab", 18,
                new Vector2(0.03f, 1f), new Vector2(0.49f, 1f), new Vector2(0f, -326f), new Vector2(0f, 46f),
                new Color(0.28f, 0.34f, 0.40f), out ui.camoButtonLabel);

            ui.toggleShellButton = CreateButton(rightPanel, font, "START SHELL: AP", 18,
                new Vector2(0.51f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, -326f), new Vector2(0f, 46f),
                new Color(0.48f, 0.34f, 0.18f), out ui.shellButtonLabel);

            // 3 Escalating Missions Section
            CreateLabel(rightPanel, font, "DEPLOY TO TACTICAL SKIRMISH", 24, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -390f), new Vector2(-48f, 36f), new Color(0.95f, 0.84f, 0.45f));

            ui.missionLaunchButtons = new Button[3];
            ui.missionCardTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float y = -454f - (i * 102f);
                Button mBtn = CreateButton(rightPanel, font, $"Mission {i + 1}", 17,
                    new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, y), new Vector2(0f, 88f),
                    new Color(0.18f, 0.24f, 0.30f), out Text mTxt);
                mTxt.alignment = TextAnchor.MiddleLeft;
                ui.missionLaunchButtons[i] = mBtn;
                ui.missionCardTexts[i] = mTxt;
            }

            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static string BuildMissionScene(ProjectAssets a, int missionIndex, string scenePath, string nextSceneName)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateDirectionalLight(new Vector3(52f, -35f, 0f), 1.1f);

            // Arena Ground (Static Batched + NavMeshSurface)
            float arenaSize = missionIndex == 0 ? 76f : (missionIndex == 1 ? 88f : 102f);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "BattlefieldGround";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(arenaSize * 0.1f, 1f, arenaSize * 0.1f);
            ground.GetComponent<Renderer>().sharedMaterial = a.Mats.GroundDirt;
            SetLayerRecursive(ground, LayerMask.NameToLayer(GameLayers.Ground));
            MarkStatic(ground);

            BuildPerimeterWalls(arenaSize, a.Mats.PerimeterWall);

            // Managers Root
            GameObject managers = new GameObject("BattlefieldManagers");

            ProjectilePool projPool = managers.AddComponent<ProjectilePool>();
            projPool.projectilePrefab = a.ShellProjectilePrefab;

            TreadDecalPool treadPool = managers.AddComponent<TreadDecalPool>();
            treadPool.treadMarkPrefab = a.TreadDecalPrefab;

            VfxPoolManager vfxPool = managers.AddComponent<VfxPoolManager>();
            vfxPool.muzzleFlashPrefab = a.VfxMuzzlePrefab;
            vfxPool.ricochetSparkPrefab = a.VfxRicochetPrefab;
            vfxPool.explosionPrefab = a.VfxExplosionPrefab;
            vfxPool.crumblePrefab = a.VfxCrumblePrefab;

            BattlefieldAudioManager audioMgr = managers.AddComponent<BattlefieldAudioManager>();
            audioMgr.cannonApClip = a.Audio.CannonAP;
            audioMgr.cannonHeClip = a.Audio.CannonHE;
            audioMgr.ricochetClankClip = a.Audio.Ricochet;
            audioMgr.explosionClip = a.Audio.Explosion;
            audioMgr.coverCrumbleClip = a.Audio.CoverCrumble;

            TankInputRouter inputRouter = managers.AddComponent<TankInputRouter>();
            inputRouter.inputActions = a.InputActions;

            MissionManager missionMgr = managers.AddComponent<MissionManager>();
            missionMgr.missionDefinition = a.Missions[missionIndex];
            missionMgr.garageSceneName = "MainMenu_Garage";
            missionMgr.nextMissionSceneName = nextSceneName;

            // Player Tank
            GameObject playerGo = (GameObject)PrefabUtility.InstantiatePrefab(a.PlayerTankPrefab);
            playerGo.name = "PlayerTank";
            playerGo.transform.position = new Vector3(0f, 0f, -arenaSize * 0.36f);
            PlayerTankController playerCtrl = playerGo.GetComponent<PlayerTankController>();
            playerCtrl.inputRouter = inputRouter;

            // 2.5D Top-Down Tactical Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.16f, 0.15f, 1f);
            camGo.AddComponent<AudioListener>();
            TacticalCameraRig camRig = camGo.AddComponent<TacticalCameraRig>();
            camRig.followTarget = playerGo.transform;
            camRig.turretForAimLead = playerCtrl.turretController;
            inputRouter.aimCamera = cam;

            // Fog of War & 2.5D Vision Envelope Overlay
            FogOfWarSystem fow = managers.AddComponent<FogOfWarSystem>();
            fow.player = playerCtrl;
            fow.coverOcclusionMask = BuildCoverMask();
            fow.soundPingMarkerPrefab = a.SoundPingPrefab;

            GameObject visionGo = new GameObject("VisionConeOverlay");
            visionGo.AddComponent<MeshFilter>();
            MeshRenderer visionRenderer = visionGo.AddComponent<MeshRenderer>();
            visionRenderer.sharedMaterial = a.Mats.VisionOverlay;
            visionRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            VisionConeOverlay visionOverlay = visionGo.AddComponent<VisionConeOverlay>();
            visionOverlay.targetTank = playerGo.transform;
            visionOverlay.occlusionMask = BuildCoverMask();

            // Populate Mission-Specific Destructible Cover & Enemy Patrol Squads
            PopulateMissionLayout(a, missionIndex);

            // Bake Unity 6 NavMeshSurface over Arena Ground
            NavMeshSurface navSurface = ground.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.All;
            navSurface.BuildNavMesh();

            // Dual-Stick Mobile HUD + Pause + Result + PerformanceOverlay
            CreateEventSystem();
            BuildCombatHud(playerCtrl, inputRouter, missionMgr);

            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        private static void PopulateMissionLayout(ProjectAssets a, int missionIndex)
        {
            GameObject coverRoot = new GameObject("DestructibleCoverGroup");
            GameObject enemyRoot = new GameObject("EnemySquad");

            if (missionIndex == 0)
            {
                // Mission 01: Outpost Crossroads (Crates, Sandbags, 2 Light + 1 Medium)
                SpawnCover(a.CoverSandbagPrefab, coverRoot.transform, new Vector3(-9f, 0f, -6f), 15f);
                SpawnCover(a.CoverSandbagPrefab, coverRoot.transform, new Vector3(9f, 0f, -6f), -15f);
                SpawnCover(a.CoverWoodPrefab, coverRoot.transform, new Vector3(0f, 0f, 2f), 0f);
                SpawnCover(a.CoverWoodPrefab, coverRoot.transform, new Vector3(-14f, 0f, 8f), 25f);
                SpawnCover(a.CoverWoodPrefab, coverRoot.transform, new Vector3(14f, 0f, 8f), -25f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(-6f, 0f, 14f), 0f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(6f, 0f, 14f), 0f);

                SpawnEnemy(a.EnemyLightPrefab, enemyRoot.transform, "Scout_Alpha", new Vector3(-16f, 0f, 14f),
                    new[] { new Vector3(-16f, 0f, 14f), new Vector3(-4f, 0f, 6f), new Vector3(-18f, 0f, -2f) });
                SpawnEnemy(a.EnemyLightPrefab, enemyRoot.transform, "Scout_Bravo", new Vector3(16f, 0f, 14f),
                    new[] { new Vector3(16f, 0f, 14f), new Vector3(4f, 0f, 6f), new Vector3(18f, 0f, -2f) });
                SpawnEnemy(a.EnemyMediumPrefab, enemyRoot.transform, "Outpost_Commander", new Vector3(0f, 0f, 24f),
                    new[] { new Vector3(-8f, 0f, 24f), new Vector3(8f, 0f, 24f) });
            }
            else if (missionIndex == 1)
            {
                // Mission 02: Brickyard Ambush (Brick lanes, FoW ambush corners, 2 Light + 2 Medium + 1 Heavy)
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(-12f, 0f, -8f), 0f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(12f, 0f, -8f), 0f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(0f, 0f, 0f), 90f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(-18f, 0f, 8f), 90f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(18f, 0f, 8f), 90f);
                SpawnCover(a.CoverSandbagPrefab, coverRoot.transform, new Vector3(-8f, 0f, 14f), 20f);
                SpawnCover(a.CoverSandbagPrefab, coverRoot.transform, new Vector3(8f, 0f, 14f), -20f);
                SpawnCover(a.CoverWoodPrefab, coverRoot.transform, new Vector3(-6f, 0f, -15f), 0f);
                SpawnCover(a.CoverWoodPrefab, coverRoot.transform, new Vector3(6f, 0f, -15f), 0f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(0f, 0f, 22f), 0f);

                SpawnEnemy(a.EnemyLightPrefab, enemyRoot.transform, "Flanker_West", new Vector3(-26f, 0f, 4f),
                    new[] { new Vector3(-26f, 0f, 4f), new Vector3(-24f, 0f, 22f), new Vector3(-10f, 0f, 10f) });
                SpawnEnemy(a.EnemyLightPrefab, enemyRoot.transform, "Flanker_East", new Vector3(26f, 0f, 4f),
                    new[] { new Vector3(26f, 0f, 4f), new Vector3(24f, 0f, 22f), new Vector3(10f, 0f, 10f) });
                SpawnEnemy(a.EnemyMediumPrefab, enemyRoot.transform, "Brickyard_Guard_1", new Vector3(-12f, 0f, 20f),
                    new[] { new Vector3(-12f, 0f, 20f), new Vector3(-12f, 0f, 6f) });
                SpawnEnemy(a.EnemyMediumPrefab, enemyRoot.transform, "Brickyard_Guard_2", new Vector3(12f, 0f, 20f),
                    new[] { new Vector3(12f, 0f, 20f), new Vector3(12f, 0f, 6f) });
                SpawnEnemy(a.EnemyHeavyPrefab, enemyRoot.transform, "Siege_Anchor", new Vector3(0f, 0f, 30f),
                    new[] { new Vector3(-6f, 0f, 30f), new Vector3(6f, 0f, 30f) });
            }
            else
            {
                // Mission 03: Iron Citadel (Concentric fortifications, 2 Light + 3 Medium + 2 Heavy)
                for (int i = 0; i < 6; i++)
                {
                    float angleDeg = i * 60f;
                    float rad = angleDeg * Mathf.Deg2Rad;
                    Vector3 outerPos = new Vector3(Mathf.Sin(rad) * 24f, 0f, 6f + Mathf.Cos(rad) * 20f);
                    SpawnCover(i % 2 == 0 ? a.CoverBrickPrefab : a.CoverSandbagPrefab, coverRoot.transform, outerPos, angleDeg);
                }

                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(-10f, 0f, 12f), 25f);
                SpawnCover(a.CoverBrickPrefab, coverRoot.transform, new Vector3(10f, 0f, 12f), -25f);
                SpawnCover(a.CoverSandbagPrefab, coverRoot.transform, new Vector3(0f, 0f, -12f), 0f);
                SpawnCover(a.CoverWoodPrefab, coverRoot.transform, new Vector3(-16f, 0f, -16f), 15f);
                SpawnCover(a.CoverWoodPrefab, coverRoot.transform, new Vector3(16f, 0f, -16f), -15f);

                SpawnEnemy(a.EnemyLightPrefab, enemyRoot.transform, "Citadel_Scout_L", new Vector3(-32f, 0f, 0f),
                    new[] { new Vector3(-32f, 0f, 0f), new Vector3(-28f, 0f, 24f), new Vector3(-18f, 0f, -10f) });
                SpawnEnemy(a.EnemyLightPrefab, enemyRoot.transform, "Citadel_Scout_R", new Vector3(32f, 0f, 0f),
                    new[] { new Vector3(32f, 0f, 0f), new Vector3(28f, 0f, 24f), new Vector3(18f, 0f, -10f) });
                SpawnEnemy(a.EnemyMediumPrefab, enemyRoot.transform, "Citadel_Line_1", new Vector3(-18f, 0f, 18f),
                    new[] { new Vector3(-18f, 0f, 18f), new Vector3(-6f, 0f, 6f) });
                SpawnEnemy(a.EnemyMediumPrefab, enemyRoot.transform, "Citadel_Line_2", new Vector3(18f, 0f, 18f),
                    new[] { new Vector3(18f, 0f, 18f), new Vector3(6f, 0f, 6f) });
                SpawnEnemy(a.EnemyMediumPrefab, enemyRoot.transform, "Citadel_Center", new Vector3(0f, 0f, 16f),
                    new[] { new Vector3(-8f, 0f, 16f), new Vector3(8f, 0f, 16f) });
                SpawnEnemy(a.EnemyHeavyPrefab, enemyRoot.transform, "Citadel_Heavy_L", new Vector3(-12f, 0f, 34f),
                    new[] { new Vector3(-12f, 0f, 34f), new Vector3(-4f, 0f, 28f) });
                SpawnEnemy(a.EnemyHeavyPrefab, enemyRoot.transform, "Citadel_Heavy_R", new Vector3(12f, 0f, 34f),
                    new[] { new Vector3(12f, 0f, 34f), new Vector3(4f, 0f, 28f) });
            }
        }

        private static void SpawnCover(GameObject prefab, Transform parent, Vector3 pos, float yawDeg)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
        }

        private static void SpawnEnemy(GameObject prefab, Transform parent, string name, Vector3 pos, Vector3[] waypoints)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 180f, 0f));

            EnemyTankAI ai = go.GetComponent<EnemyTankAI>();
            if (ai != null && waypoints != null && waypoints.Length > 0)
            {
                GameObject wpGroup = new GameObject($"{name}_Waypoints");
                wpGroup.transform.SetParent(parent, false);
                Transform[] transforms = new Transform[waypoints.Length];
                for (int i = 0; i < waypoints.Length; i++)
                {
                    GameObject wp = new GameObject($"WP_{i}");
                    wp.transform.SetParent(wpGroup.transform, false);
                    wp.transform.position = waypoints[i];
                    transforms[i] = wp.transform;
                }
                ai.patrolWaypoints = transforms;
            }
        }

        private static void BuildPerimeterWalls(float arenaSize, Material wallMat)
        {
            GameObject wallsRoot = new GameObject("PerimeterWalls_Static");
            float half = arenaSize * 0.5f;
            float thickness = 2.5f;
            float height = 3.2f;

            CreateStaticWall(wallsRoot.transform, "Wall_North", new Vector3(0f, height * 0.5f, half), new Vector3(arenaSize + thickness, height, thickness), wallMat);
            CreateStaticWall(wallsRoot.transform, "Wall_South", new Vector3(0f, height * 0.5f, -half), new Vector3(arenaSize + thickness, height, thickness), wallMat);
            CreateStaticWall(wallsRoot.transform, "Wall_East", new Vector3(half, height * 0.5f, 0f), new Vector3(thickness, height, arenaSize + thickness), wallMat);
            CreateStaticWall(wallsRoot.transform, "Wall_West", new Vector3(-half, height * 0.5f, 0f), new Vector3(thickness, height, arenaSize + thickness), wallMat);
        }

        private static void CreateStaticWall(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.GetComponent<Renderer>().sharedMaterial = mat;
            SetLayerRecursive(wall, LayerMask.NameToLayer(GameLayers.Cover));
            MarkStatic(wall);
        }

        private static void BuildCombatHud(PlayerTankController player, TankInputRouter inputRouter, MissionManager missionMgr)
        {
            Canvas canvas = CreateScaledCanvas("CombatHUDCanvas");
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            CombatHUDController hud = canvas.gameObject.AddComponent<CombatHUDController>();
            hud.player = player;
            hud.inputRouter = inputRouter;
            hud.missionManager = missionMgr;

            // Floating Callouts Layer
            GameObject calloutLayer = new GameObject("CalloutContainer", typeof(RectTransform));
            calloutLayer.transform.SetParent(canvas.transform, false);
            RectTransform calloutRect = calloutLayer.GetComponent<RectTransform>();
            calloutRect.anchorMin = Vector2.zero;
            calloutRect.anchorMax = Vector2.one;
            calloutRect.offsetMin = Vector2.zero;
            calloutRect.offsetMax = Vector2.zero;
            hud.calloutContainer = calloutRect;

            // Top-Left: Mission Title & Health Bar
            hud.missionTitleText = CreateLabel(canvas.transform, font, "MISSION", 22, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -32f), new Vector2(520f, 36f), new Color(0.95f, 0.85f, 0.45f));

            RectTransform hpBg = CreatePanel(canvas.transform, "HpBarBg", Vector2.zero, Vector2.zero, new Color(0.12f, 0.14f, 0.16f, 0.85f));
            hpBg.anchorMin = new Vector2(0f, 1f);
            hpBg.anchorMax = new Vector2(0f, 1f);
            hpBg.pivot = new Vector2(0f, 1f);
            hpBg.anchoredPosition = new Vector2(28f, -64f);
            hpBg.sizeDelta = new Vector2(360f, 30f);

            GameObject hpFillGo = new GameObject("HpFill", typeof(RectTransform), typeof(Image));
            hpFillGo.transform.SetParent(hpBg, false);
            Image hpFill = hpFillGo.GetComponent<Image>();
            hpFill.color = new Color(0.28f, 0.82f, 0.36f);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            RectTransform hpFillRect = hpFillGo.GetComponent<RectTransform>();
            hpFillRect.anchorMin = Vector2.zero;
            hpFillRect.anchorMax = Vector2.one;
            hpFillRect.offsetMin = new Vector2(3f, 3f);
            hpFillRect.offsetMax = new Vector2(-3f, -3f);
            hud.healthFillImage = hpFill;

            hud.healthValueText = CreateLabel(hpBg, font, "HP 240 / 240", 17, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white);

            // Top-Center: Objective Counter
            hud.objectiveText = CreateLabel(canvas.transform, font, "HOSTILES DESTROYED: 0 / 3", 24, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(460f, 40f), Color.white);

            // Top-Right: Pause Button + Android Performance Overlay
            hud.pauseButton = CreateButton(canvas.transform, font, "PAUSE", 18,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-92f, -38f), new Vector2(130f, 44f),
                new Color(0.22f, 0.26f, 0.30f, 0.90f), out _);

            PerformanceOverlay perf = canvas.gameObject.AddComponent<PerformanceOverlay>();
            perf.telemetryText = CreateLabel(canvas.transform, font, "FPS 60", 15, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -84f), new Vector2(480f, 28f), new Color(0.75f, 0.92f, 0.80f, 0.85f));

            // Bottom-Left: Left Virtual Joystick (Hull Movement)
            inputRouter.leftMoveStick = CreateJoystick(canvas.transform, "LeftMoveStick",
                new Vector2(0f, 0f), new Vector2(175f, 175f), 220f, enableAutoFire: false);

            // Bottom-Right: Right Virtual Joystick (Turret Aim + AutoFire Edge)
            inputRouter.rightAimStick = CreateJoystick(canvas.transform, "RightAimStick",
                new Vector2(1f, 0f), new Vector2(-175f, 175f), 220f, enableAutoFire: true);

            // Dedicated Fire HoldButton + Reload Bar + AP/HE Switch Button
            Button fireBtn = CreateButton(canvas.transform, font, "FIRE", 22,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-360f, 130f), new Vector2(124f, 124f),
                new Color(0.76f, 0.22f, 0.18f, 0.90f), out _);
            hud.fireHoldButton = fireBtn.gameObject.AddComponent<HoldButton>();

            RectTransform reloadBg = CreatePanel(canvas.transform, "ReloadBar", Vector2.zero, Vector2.zero, new Color(0.10f, 0.10f, 0.12f, 0.85f));
            reloadBg.anchorMin = new Vector2(1f, 0f);
            reloadBg.anchorMax = new Vector2(1f, 0f);
            reloadBg.anchoredPosition = new Vector2(-360f, 52f);
            reloadBg.sizeDelta = new Vector2(124f, 16f);

            GameObject reloadFillGo = new GameObject("ReloadFill", typeof(RectTransform), typeof(Image));
            reloadFillGo.transform.SetParent(reloadBg, false);
            Image reloadFill = reloadFillGo.GetComponent<Image>();
            reloadFill.color = new Color(0.98f, 0.78f, 0.24f);
            reloadFill.type = Image.Type.Filled;
            reloadFill.fillMethod = Image.FillMethod.Horizontal;
            RectTransform reloadRect = reloadFillGo.GetComponent<RectTransform>();
            reloadRect.anchorMin = Vector2.zero;
            reloadRect.anchorMax = Vector2.one;
            reloadRect.offsetMin = Vector2.zero;
            reloadRect.offsetMax = Vector2.zero;
            hud.reloadFillImage = reloadFill;

            hud.switchShellButton = CreateButton(canvas.transform, font, "AP\nPIERCE", 18,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-360f, 268f), new Vector2(124f, 84f),
                new Color(0.24f, 0.36f, 0.52f, 0.90f), out hud.shellTypeText);

            // Pause Overlay Panel
            RectTransform pausePanel = CreatePanel(canvas.transform, "PausePanel",
                new Vector2(0.32f, 0.26f), new Vector2(0.68f, 0.74f), new Color(0.08f, 0.10f, 0.13f, 0.95f));
            hud.pausePanel = pausePanel.gameObject;
            CreateLabel(pausePanel, font, "MISSION PAUSED", 30, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -52f), new Vector2(0f, 48f), Color.white);
            hud.resumeButton = CreateButton(pausePanel, font, "RESUME", 22, new Vector2(0.15f, 0.58f), new Vector2(0.85f, 0.72f), Vector2.zero, Vector2.zero, new Color(0.24f, 0.52f, 0.28f), out _);
            hud.retryFromPauseButton = CreateButton(pausePanel, font, "RESTART MISSION", 20, new Vector2(0.15f, 0.36f), new Vector2(0.85f, 0.50f), Vector2.zero, Vector2.zero, new Color(0.45f, 0.36f, 0.18f), out _);
            hud.garageFromPauseButton = CreateButton(pausePanel, font, "RETURN TO GARAGE", 20, new Vector2(0.15f, 0.14f), new Vector2(0.85f, 0.28f), Vector2.zero, Vector2.zero, new Color(0.30f, 0.32f, 0.38f), out _);
            pausePanel.gameObject.SetActive(false);

            // Mission Result Panel
            RectTransform resultPanel = CreatePanel(canvas.transform, "ResultPanel",
                new Vector2(0.24f, 0.18f), new Vector2(0.76f, 0.82f), new Color(0.07f, 0.09f, 0.12f, 0.96f));
            hud.resultPanel = resultPanel.gameObject;
            hud.resultHeaderText = CreateLabel(resultPanel, font, "SECTOR SECURED", 32, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -56f), new Vector2(0f, 52f), Color.white);
            hud.resultBreakdownText = CreateLabel(resultPanel, font, "", 22, TextAnchor.MiddleCenter,
                new Vector2(0.08f, 0.34f), new Vector2(0.92f, 0.80f), Vector2.zero, Vector2.zero, new Color(0.92f, 0.94f, 0.96f));
            hud.nextMissionButton = CreateButton(resultPanel, font, "NEXT MISSION", 20, new Vector2(0.06f, 0.08f), new Vector2(0.34f, 0.22f), Vector2.zero, Vector2.zero, new Color(0.24f, 0.56f, 0.30f), out _);
            hud.retryMissionButton = CreateButton(resultPanel, font, "REPLAY", 20, new Vector2(0.36f, 0.08f), new Vector2(0.64f, 0.22f), Vector2.zero, Vector2.zero, new Color(0.46f, 0.36f, 0.18f), out _);
            hud.returnGarageButton = CreateButton(resultPanel, font, "GARAGE", 20, new Vector2(0.66f, 0.08f), new Vector2(0.94f, 0.22f), Vector2.zero, Vector2.zero, new Color(0.25f, 0.34f, 0.46f), out _);
            resultPanel.gameObject.SetActive(false);
        }

        private static VirtualJoystick CreateJoystick(Transform parent, string name, Vector2 anchor, Vector2 anchoredPos, float diameter, bool enableAutoFire)
        {
            GameObject bgGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(VirtualJoystick));
            bgGo.transform.SetParent(parent, false);
            RectTransform bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = anchor;
            bgRect.anchorMax = anchor;
            bgRect.anchoredPosition = anchoredPos;
            bgRect.sizeDelta = new Vector2(diameter, diameter);

            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(1f, 1f, 1f, 0.18f);

            GameObject knobGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            knobGo.transform.SetParent(bgGo.transform, false);
            RectTransform knobRect = knobGo.GetComponent<RectTransform>();
            knobRect.anchorMin = new Vector2(0.5f, 0.5f);
            knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.anchoredPosition = Vector2.zero;
            knobRect.sizeDelta = new Vector2(diameter * 0.42f, diameter * 0.42f);

            Image knobImg = knobGo.GetComponent<Image>();
            knobImg.color = enableAutoFire ? new Color(0.95f, 0.48f, 0.24f, 0.72f) : new Color(0.75f, 0.85f, 0.95f, 0.72f);
            knobImg.raycastTarget = false;

            VirtualJoystick stick = bgGo.GetComponent<VirtualJoystick>();
            stick.background = bgRect;
            stick.handle = knobRect;
            stick.enableEdgeAutoFire = enableAutoFire;
            return stick;
        }

        private static void CreateDirectionalLight(Vector3 euler, float intensity)
        {
            GameObject go = new GameObject("Directional Light");
            Light l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            l.color = new Color(1f, 0.96f, 0.88f);
            go.transform.rotation = Quaternion.Euler(euler);
        }

        private static void CreateEventSystem()
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.position = Vector3.zero;
        }

        private static Canvas CreateScaledCanvas(string name)
        {
            GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return c;
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return rt;
        }

        private static Text CreateLabel(Transform parent, Font font, string text, int fontSize, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
        {
            GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static Button CreateButton(Transform parent, Font font, string caption, int fontSize,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor, out Text label)
        {
            GameObject go = new GameObject($"Btn_{caption}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = go.GetComponent<Image>();
            img.color = bgColor;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            label = CreateLabel(go.transform, font, caption, fontSize, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16f, -8f), Color.white);
            return btn;
        }

        private static GameObject CreateBoxPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = mat;
            return part;
        }

        private static T CreateOrLoadAsset<T>(string assetPath) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null)
            {
                return existing;
            }
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        private static void MarkStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(
                go,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (layer < 0) return;
            go.layer = layer;
            for (int i = 0; i < go.transform.childCount; i++)
            {
                SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
            }
        }

        private static LayerMask BuildCoverMask()
        {
            int cover = LayerMask.NameToLayer(GameLayers.Cover);
            return cover >= 0 ? (1 << cover) : ~0;
        }

        private static LayerMask BuildHitMask()
        {
            int mask = 0;
            int ground = LayerMask.NameToLayer(GameLayers.Ground);
            int player = LayerMask.NameToLayer(GameLayers.PlayerTank);
            int enemy = LayerMask.NameToLayer(GameLayers.EnemyTank);
            int cover = LayerMask.NameToLayer(GameLayers.Cover);
            if (ground >= 0) mask |= 1 << ground;
            if (player >= 0) mask |= 1 << player;
            if (enemy >= 0) mask |= 1 << enemy;
            if (cover >= 0) mask |= 1 << cover;
            return mask != 0 ? mask : ~0;
        }
    }
}
