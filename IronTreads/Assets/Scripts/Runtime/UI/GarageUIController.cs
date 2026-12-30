using IronTreads.Core.Ballistics;
using IronTreads.Core.Progression;
using IronTreads.Runtime.Progression;
using IronTreads.Runtime.Tank;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IronTreads.Runtime.UI
{
    /// <summary>
    /// Interactive Garage and 3-Mission Tactical Map UI controller backed by ScriptableObjects and JSON persistence.
    /// </summary>
    public sealed class GarageUIController : MonoBehaviour
    {
        [Header("Data Assets")]
        public TankUpgradeCatalogSO upgradeCatalog;
        public MissionDefinitionSO[] missions;

        [Header("3D Tank Preview")]
        public Transform showcaseTankRoot;
        public TankHealth showcaseTankHealth;
        public float showcaseSpinDegPerSec = 18f;

        [Header("Header & Loadout UI")]
        public Text warBondsText;
        public Text camoButtonLabel;
        public Button cycleCamoButton;
        public Text shellButtonLabel;
        public Button toggleShellButton;

        [Header("Upgrade Rows (0:Engine, 1:Turret, 2:Reload, 3:Armor)")]
        public Text[] upgradeStatLabels;
        public Button[] upgradeBuyButtons;
        public Text[] upgradeBuyButtonLabels;

        [Header("Mission Cards (3 Escalating Missions)")]
        public Button[] missionLaunchButtons;
        public Text[] missionCardTexts;

        private ProgressionSaveData _save;

        private void Start()
        {
            Time.timeScale = 1f;
            _save = ProgressionRepository.Load();

            BindButtons();
            RefreshAllUI();
        }

        private void Update()
        {
            if (showcaseTankRoot != null)
            {
                showcaseTankRoot.Rotate(Vector3.up, showcaseSpinDegPerSec * Time.deltaTime, Space.World);
            }
        }

        private void BindButtons()
        {
            if (cycleCamoButton != null)
            {
                cycleCamoButton.onClick.AddListener(OnCycleCamo);
            }
            if (toggleShellButton != null)
            {
                toggleShellButton.onClick.AddListener(OnToggleStartingShell);
            }

            if (upgradeBuyButtons != null)
            {
                for (int i = 0; i < upgradeBuyButtons.Length && i < 4; i++)
                {
                    TankUpgradeTrack track = (TankUpgradeTrack)i;
                    if (upgradeBuyButtons[i] != null)
                    {
                        upgradeBuyButtons[i].onClick.AddListener(() => OnBuyUpgrade(track));
                    }
                }
            }

            if (missionLaunchButtons != null && missions != null)
            {
                for (int i = 0; i < missionLaunchButtons.Length && i < missions.Length; i++)
                {
                    int missionIdx = i;
                    if (missionLaunchButtons[i] != null)
                    {
                        missionLaunchButtons[i].onClick.AddListener(() => OnLaunchMission(missionIdx));
                    }
                }
            }
        }

        private void OnBuyUpgrade(TankUpgradeTrack track)
        {
            if (TankStatsCalculator.TryPurchaseUpgrade(_save, track))
            {
                ProgressionRepository.Save(_save);
                RefreshAllUI();
            }
        }

        private void OnCycleCamo()
        {
            int count = upgradeCatalog != null && upgradeCatalog.camoPresets != null && upgradeCatalog.camoPresets.Length > 0
                ? upgradeCatalog.camoPresets.Length
                : 3;
            _save.selectedCamoIndex = (_save.selectedCamoIndex + 1) % count;
            ProgressionRepository.Save(_save);
            RefreshAllUI();
        }

        private void OnToggleStartingShell()
        {
            _save.SelectedShell = _save.SelectedShell == ShellKind.ArmorPiercing
                ? ShellKind.HighExplosive
                : ShellKind.ArmorPiercing;
            ProgressionRepository.Save(_save);
            RefreshAllUI();
        }

        private void OnLaunchMission(int index)
        {
            if (missions == null || index < 0 || index >= missions.Length || missions[index] == null)
            {
                return;
            }

            ProgressionRepository.Save(_save);
            SceneManager.LoadScene(missions[index].sceneName);
        }

        public void RefreshAllUI()
        {
            TankBaseStats baseStats = upgradeCatalog != null ? upgradeCatalog.ToBaseStats() : TankBaseStats.Default;
            EffectiveTankStats eff = TankStatsCalculator.ComputeEffectiveStats(baseStats, _save);

            if (warBondsText != null)
            {
                warBondsText.text = $"WAR BONDS: {_save.warBonds}";
            }

            if (showcaseTankHealth != null && upgradeCatalog != null)
            {
                showcaseTankHealth.SetCamoTint(upgradeCatalog.GetCamoColor(_save.selectedCamoIndex));
            }

            if (camoButtonLabel != null && upgradeCatalog != null && upgradeCatalog.camoPresets != null && upgradeCatalog.camoPresets.Length > 0)
            {
                int idx = Mathf.Clamp(_save.selectedCamoIndex, 0, upgradeCatalog.camoPresets.Length - 1);
                camoButtonLabel.text = $"CAMO: {upgradeCatalog.camoPresets[idx].name}";
            }

            if (shellButtonLabel != null)
            {
                shellButtonLabel.text = _save.SelectedShell == ShellKind.HighExplosive
                    ? "START SHELL: HE (SPLASH)"
                    : "START SHELL: AP (PIERCE)";
            }

            RefreshUpgradeRow(0, TankUpgradeTrack.EngineSpeed, $"ENGINE SPEED  Lv {_save.engineLevel}/5  ({eff.MaxMoveSpeed:F1} m/s)");
            RefreshUpgradeRow(1, TankUpgradeTrack.TurretTraverse, $"TURRET TRAVERSE  Lv {_save.turretLevel}/5  ({eff.TurretTraverseDegPerSec:F0} deg/s)");
            RefreshUpgradeRow(2, TankUpgradeTrack.ReloadTime, $"RELOAD TIME  Lv {_save.reloadLevel}/5  ({eff.ReloadSeconds:F2}s)");
            RefreshUpgradeRow(3, TankUpgradeTrack.HullArmor, $"HULL ARMOR  Lv {_save.armorLevel}/5  ({eff.FrontArmorMm:F0}mm / {eff.MaxHealth:F0} HP)");

            if (missions != null && missionCardTexts != null)
            {
                for (int i = 0; i < missions.Length && i < missionCardTexts.Length; i++)
                {
                    MissionDefinitionSO m = missions[i];
                    if (m == null || missionCardTexts[i] == null) continue;

                    bool cleared = _save.highestCompletedMissionIndex >= m.missionIndex;
                    string statusTag = cleared ? "[CLEARED]" : $"[{m.difficultyLabel}]";
                    missionCardTexts[i].text =
                        $"{m.missionTitle} {statusTag}\n" +
                        $"{m.briefing}\n" +
                        $"Hostiles: {m.enemyCount}   |   Reward: +{m.baseRewardBonds} War Bonds";
                }
            }
        }

        private void RefreshUpgradeRow(int idx, TankUpgradeTrack track, string statSummary)
        {
            if (upgradeStatLabels != null && idx < upgradeStatLabels.Length && upgradeStatLabels[idx] != null)
            {
                upgradeStatLabels[idx].text = statSummary;
            }

            int level = _save.GetUpgradeLevel(track);
            int cost = TankStatsCalculator.GetNextUpgradeCost(level);
            bool canBuy = TankStatsCalculator.CanPurchaseUpgrade(_save, track);

            if (upgradeBuyButtons != null && idx < upgradeBuyButtons.Length && upgradeBuyButtons[idx] != null)
            {
                upgradeBuyButtons[idx].interactable = canBuy;
            }

            if (upgradeBuyButtonLabels != null && idx < upgradeBuyButtonLabels.Length && upgradeBuyButtonLabels[idx] != null)
            {
                upgradeBuyButtonLabels[idx].text = cost < 0 ? "MAXED" : $"UPGRADE ({cost})";
            }
        }
    }
}
