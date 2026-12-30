using System.Collections.Generic;
using IronTreads.Core.Ballistics;
using IronTreads.Core.Progression;
using IronTreads.Runtime.Combat;
using IronTreads.Runtime.Input;
using IronTreads.Runtime.Progression;
using IronTreads.Runtime.Tank;
using UnityEngine;
using UnityEngine.UI;

namespace IronTreads.Runtime.UI
{
    /// <summary>
    /// In-mission tactical HUD driving HP bar, reload progress, AP/HE toggle, objective counter,
    /// pooled floating combat callouts ("RICOCHET!", damage), pause overlay, and mission result screen.
    /// </summary>
    public sealed class CombatHUDController : MonoBehaviour
    {
        private sealed class FloatingCallout
        {
            public Text Label;
            public RectTransform Rect;
            public Vector3 WorldPosition;
            public float RemainingTime;
            public float Duration;
        }

        [Header("Scene References")]
        public PlayerTankController player;
        public TankInputRouter inputRouter;
        public MissionManager missionManager;

        [Header("Status HUD")]
        public Image healthFillImage;
        public Text healthValueText;
        public Image reloadFillImage;
        public Text shellTypeText;
        public Text objectiveText;
        public Text missionTitleText;

        [Header("Mobile Buttons")]
        public HoldButton fireHoldButton;
        public Button switchShellButton;
        public Button pauseButton;

        [Header("Pause Panel")]
        public GameObject pausePanel;
        public Button resumeButton;
        public Button retryFromPauseButton;
        public Button garageFromPauseButton;

        [Header("Mission Result Panel")]
        public GameObject resultPanel;
        public Text resultHeaderText;
        public Text resultBreakdownText;
        public Button nextMissionButton;
        public Button retryMissionButton;
        public Button returnGarageButton;

        [Header("Floating Callouts")]
        public RectTransform calloutContainer;

        private readonly List<FloatingCallout> _calloutPool = new List<FloatingCallout>(16);
        private Camera _mainCam;

        private void Awake()
        {
            _mainCam = Camera.main;
            BuildCalloutPool(12);
        }

        private void OnEnable()
        {
            BattlefieldEventBus.CombatCallout += OnCombatCallout;
        }

        private void OnDisable()
        {
            BattlefieldEventBus.CombatCallout -= OnCombatCallout;
        }

        private void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerTankController>();
            if (inputRouter == null) inputRouter = FindFirstObjectByType<TankInputRouter>();
            if (missionManager == null) missionManager = FindFirstObjectByType<MissionManager>();

            if (pausePanel != null) pausePanel.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);

            if (fireHoldButton != null && inputRouter != null)
            {
                fireHoldButton.HoldStateChanged += inputRouter.SetUiFireHeld;
            }
            if (switchShellButton != null && inputRouter != null)
            {
                switchShellButton.onClick.AddListener(inputRouter.QueueUiSwitchShell);
            }
            if (pauseButton != null)
            {
                pauseButton.onClick.AddListener(HandlePauseToggle);
            }
            if (resumeButton != null)
            {
                resumeButton.onClick.AddListener(HandlePauseToggle);
            }
            if (retryFromPauseButton != null && missionManager != null)
            {
                retryFromPauseButton.onClick.AddListener(missionManager.RetryMission);
            }
            if (garageFromPauseButton != null && missionManager != null)
            {
                garageFromPauseButton.onClick.AddListener(missionManager.LoadGarage);
            }
            if (nextMissionButton != null && missionManager != null)
            {
                nextMissionButton.onClick.AddListener(missionManager.LoadNextMissionOrGarage);
            }
            if (retryMissionButton != null && missionManager != null)
            {
                retryMissionButton.onClick.AddListener(missionManager.RetryMission);
            }
            if (returnGarageButton != null && missionManager != null)
            {
                returnGarageButton.onClick.AddListener(missionManager.LoadGarage);
            }

            if (player != null)
            {
                player.PauseRequested += SyncPauseOverlay;
                if (player.health != null)
                {
                    player.health.HealthChanged += OnPlayerHealthChanged;
                    OnPlayerHealthChanged(player.health.CurrentHealth, player.health.MaxHealth);
                }
                if (player.turretController != null)
                {
                    player.turretController.ShellChanged += OnShellChanged;
                    OnShellChanged(player.turretController.ActiveShellKind);
                }
            }

            if (missionManager != null)
            {
                missionManager.ObjectiveProgressChanged += OnObjectiveProgressChanged;
                missionManager.MissionEnded += OnMissionEnded;

                if (missionTitleText != null && missionManager.missionDefinition != null)
                {
                    missionTitleText.text = missionManager.missionDefinition.missionTitle;
                }
                OnObjectiveProgressChanged(missionManager.EnemiesDestroyed, missionManager.TotalEnemies);
            }
        }

        private void OnDestroy()
        {
            if (fireHoldButton != null && inputRouter != null)
            {
                fireHoldButton.HoldStateChanged -= inputRouter.SetUiFireHeld;
            }
            if (player != null)
            {
                player.PauseRequested -= SyncPauseOverlay;
                if (player.health != null) player.health.HealthChanged -= OnPlayerHealthChanged;
                if (player.turretController != null) player.turretController.ShellChanged -= OnShellChanged;
            }
            if (missionManager != null)
            {
                missionManager.ObjectiveProgressChanged -= OnObjectiveProgressChanged;
                missionManager.MissionEnded -= OnMissionEnded;
            }
        }

        private void Update()
        {
            if (player != null && player.turretController != null && reloadFillImage != null)
            {
                reloadFillImage.fillAmount = player.turretController.ReloadProgress01;
            }

            UpdateFloatingCallouts(Time.deltaTime);
        }

        private void HandlePauseToggle()
        {
            if (missionManager != null)
            {
                missionManager.TogglePause();
                SyncPauseOverlay();
            }
        }

        private void SyncPauseOverlay()
        {
            if (pausePanel != null && missionManager != null)
            {
                pausePanel.SetActive(missionManager.IsPaused);
            }
        }

        private void OnPlayerHealthChanged(float current, float max)
        {
            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = max > 0.01f ? Mathf.Clamp01(current / max) : 0f;
            }
            if (healthValueText != null)
            {
                healthValueText.text = $"HP {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }

        private void OnShellChanged(ShellKind kind)
        {
            if (shellTypeText != null)
            {
                shellTypeText.text = kind == ShellKind.HighExplosive ? "HE\nSPLASH" : "AP\nPIERCE";
            }
        }

        private void OnObjectiveProgressChanged(int destroyed, int total)
        {
            if (objectiveText != null)
            {
                objectiveText.text = $"HOSTILES DESTROYED: {destroyed} / {total}";
            }
        }

        private void OnMissionEnded(MissionRewardSummary summary)
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (resultPanel == null) return;

            resultPanel.SetActive(true);
            bool won = summary.Outcome == MissionOutcomeState.Victory;

            if (resultHeaderText != null)
            {
                resultHeaderText.text = won ? "SECTOR SECURED — VICTORY" : "TANK DISABLED — DEFEAT";
                resultHeaderText.color = won ? new Color(0.45f, 0.95f, 0.52f) : new Color(0.95f, 0.35f, 0.30f);
            }

            if (resultBreakdownText != null)
            {
                resultBreakdownText.text =
                    $"Hostiles Eliminated: {summary.EnemiesDestroyed} / {summary.TotalEnemies}\n" +
                    $"Mission Bounty: +{summary.BaseMissionReward} Bonds\n" +
                    $"Kill Bonus: +{summary.KillBonus} Bonds\n" +
                    $"Armor Survival Bonus: +{summary.SurvivalBonus} Bonds\n\n" +
                    $"TOTAL EARNED: +{summary.TotalWarBondsEarned} WAR BONDS";
            }

            if (nextMissionButton != null)
            {
                nextMissionButton.gameObject.SetActive(won && missionManager != null && !string.IsNullOrEmpty(missionManager.nextMissionSceneName));
            }
        }

        private void BuildCalloutPool(int count)
        {
            if (calloutContainer == null)
            {
                return;
            }

            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"Callout_{i}", typeof(RectTransform), typeof(Text), typeof(Outline));
                go.transform.SetParent(calloutContainer, false);

                Text txt = go.GetComponent<Text>();
                txt.font = builtinFont;
                txt.fontSize = 22;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.raycastTarget = false;

                Outline outline = go.GetComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                RectTransform rect = go.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(240f, 38f);
                go.SetActive(false);

                _calloutPool.Add(new FloatingCallout
                {
                    Label = txt,
                    Rect = rect,
                    RemainingTime = 0f,
                    Duration = 1.0f
                });
            }
        }

        private void OnCombatCallout(CombatCalloutEvent evt)
        {
            if (_calloutPool.Count == 0)
            {
                return;
            }

            FloatingCallout slot = null;
            for (int i = 0; i < _calloutPool.Count; i++)
            {
                if (_calloutPool[i].RemainingTime <= 0f)
                {
                    slot = _calloutPool[i];
                    break;
                }
            }

            if (slot == null)
            {
                slot = _calloutPool[0];
            }

            slot.WorldPosition = evt.WorldPosition;
            slot.Duration = 1.1f;
            slot.RemainingTime = slot.Duration;
            slot.Label.text = evt.Message;
            slot.Label.color = evt.Color;
            slot.Label.gameObject.SetActive(true);
        }

        private void UpdateFloatingCallouts(float dt)
        {
            if (_mainCam == null)
            {
                _mainCam = Camera.main;
            }

            if (_mainCam == null)
            {
                return;
            }

            for (int i = 0; i < _calloutPool.Count; i++)
            {
                FloatingCallout item = _calloutPool[i];
                if (item.RemainingTime <= 0f)
                {
                    continue;
                }

                item.RemainingTime -= dt;
                if (item.RemainingTime <= 0f)
                {
                    item.Label.gameObject.SetActive(false);
                    continue;
                }

                item.WorldPosition += Vector3.up * (1.25f * dt);
                Vector3 screenPos = _mainCam.WorldToScreenPoint(item.WorldPosition);
                if (screenPos.z > 0f)
                {
                    item.Rect.position = screenPos;
                    Color c = item.Label.color;
                    c.a = Mathf.Clamp01(item.RemainingTime / item.Duration);
                    item.Label.color = c;
                }
            }
        }
    }
}
