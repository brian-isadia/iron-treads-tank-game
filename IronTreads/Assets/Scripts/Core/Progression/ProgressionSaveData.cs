using System;
using IronTreads.Core.Ballistics;

namespace IronTreads.Core.Progression
{
    public enum TankUpgradeTrack
    {
        EngineSpeed = 0,
        TurretTraverse = 1,
        ReloadTime = 2,
        HullArmor = 3
    }

    /// <summary>
    /// JSON-serializable player progression save data.
    /// Uses public fields to guarantee 100% compatibility with Unity JsonUtility.
    /// </summary>
    [Serializable]
    public sealed class ProgressionSaveData
    {
        public int warBonds = 200;
        public int engineLevel = 0;
        public int turretLevel = 0;
        public int reloadLevel = 0;
        public int armorLevel = 0;
        public int selectedCamoIndex = 0;
        public int defaultShellKind = (int)ShellKind.ArmorPiercing;
        public int highestCompletedMissionIndex = -1;

        public int GetUpgradeLevel(TankUpgradeTrack track)
        {
            switch (track)
            {
                case TankUpgradeTrack.EngineSpeed: return engineLevel;
                case TankUpgradeTrack.TurretTraverse: return turretLevel;
                case TankUpgradeTrack.ReloadTime: return reloadLevel;
                case TankUpgradeTrack.HullArmor: return armorLevel;
                default: return 0;
            }
        }

        public void SetUpgradeLevel(TankUpgradeTrack track, int level)
        {
            switch (track)
            {
                case TankUpgradeTrack.EngineSpeed: engineLevel = level; break;
                case TankUpgradeTrack.TurretTraverse: turretLevel = level; break;
                case TankUpgradeTrack.ReloadTime: reloadLevel = level; break;
                case TankUpgradeTrack.HullArmor: armorLevel = level; break;
            }
        }

        public ShellKind SelectedShell
        {
            get => defaultShellKind == (int)ShellKind.HighExplosive
                ? ShellKind.HighExplosive
                : ShellKind.ArmorPiercing;
            set => defaultShellKind = (int)value;
        }
    }
}
