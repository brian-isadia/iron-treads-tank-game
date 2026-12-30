using System;
using IronTreads.Core.Progression;
using UnityEngine;

namespace IronTreads.Runtime.Progression
{
    [Serializable]
    public struct CamoPreset
    {
        public string name;
        public Color hullTint;
        public Vector2 atlasUvOffset;
    }

    /// <summary>
    /// ScriptableObject defining the player's base tank chassis stats and Garage camo presets.
    /// </summary>
    [CreateAssetMenu(fileName = "TankUpgradeCatalog", menuName = "Iron Treads/Progression/Tank Upgrade Catalog")]
    public sealed class TankUpgradeCatalogSO : ScriptableObject
    {
        [Header("Base Player Chassis Stats")]
        public float baseMaxMoveSpeed = 7.8f;
        public float baseAccelerationForce = 128f;
        public float baseHullTurnTorque = 68f;
        public float baseTurretTraverseDegPerSec = 100f;
        public float baseReloadSeconds = 2.15f;
        public float baseFrontArmorMm = 90f;
        public float baseMaxHealth = 240f;

        [Header("Garage Camo Presets (WarAtlas Tint / UV)")]
        public CamoPreset[] camoPresets = new CamoPreset[]
        {
            new CamoPreset { name = "Olive Drab", hullTint = new Color(0.42f, 0.49f, 0.32f, 1f), atlasUvOffset = new Vector2(0f, 0f) },
            new CamoPreset { name = "Desert Sand", hullTint = new Color(0.76f, 0.67f, 0.48f, 1f), atlasUvOffset = new Vector2(0.25f, 0f) },
            new CamoPreset { name = "Winter Steel", hullTint = new Color(0.60f, 0.66f, 0.72f, 1f), atlasUvOffset = new Vector2(0.50f, 0f) }
        };

        public TankBaseStats ToBaseStats()
        {
            return new TankBaseStats(
                baseMaxMoveSpeed,
                baseAccelerationForce,
                baseHullTurnTorque,
                baseTurretTraverseDegPerSec,
                baseReloadSeconds,
                baseFrontArmorMm,
                baseMaxHealth);
        }

        public Color GetCamoColor(int index)
        {
            if (camoPresets == null || camoPresets.Length == 0)
            {
                return new Color(0.42f, 0.49f, 0.32f, 1f);
            }
            int safe = Mathf.Clamp(index, 0, camoPresets.Length - 1);
            return camoPresets[safe].hullTint;
        }
    }
}
