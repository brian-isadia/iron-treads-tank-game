using System;
using IronTreads.Core.Progression;
using IronTreads.Runtime.AI;
using IronTreads.Runtime.Tank;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronTreads.Runtime.Progression
{
    /// <summary>
    /// Orchestrates skirmish mission win/loss state, War Bond rewards, save persistence, and scene transitions.
    /// </summary>
    public sealed class MissionManager : MonoBehaviour
    {
        public MissionDefinitionSO missionDefinition;
        public string garageSceneName = "MainMenu_Garage";
        public string nextMissionSceneName = "";

        private MissionObjectiveTracker _tracker;
        private PlayerTankController _player;
        private EnemyTankAI[] _enemies;
        private bool _ended;

        public event Action<int, int> ObjectiveProgressChanged;
        public event Action<MissionRewardSummary> MissionEnded;

        public int EnemiesDestroyed => _tracker != null ? _tracker.EnemiesDestroyed : 0;
        public int TotalEnemies => _tracker != null ? _tracker.TotalEnemies : 0;
        public bool IsPaused { get; private set; }

        private void Start()
        {
            Time.timeScale = 1f;
            _player = FindFirstObjectByType<PlayerTankController>();
            _enemies = FindObjectsByType<EnemyTankAI>(FindObjectsSortMode.None);

            int total = Mathf.Max(1, _enemies != null ? _enemies.Length : (missionDefinition != null ? missionDefinition.enemyCount : 1));
            int missionIdx = missionDefinition != null ? missionDefinition.missionIndex : 0;
            int baseReward = missionDefinition != null ? missionDefinition.baseRewardBonds : 350;
            int perKill = missionDefinition != null ? missionDefinition.bondsPerKill : 45;

            _tracker = new MissionObjectiveTracker(missionIdx, total, baseReward, perKill);

            if (_player != null && _player.health != null)
            {
                _player.health.Destroyed += OnPlayerDestroyed;
                _player.PauseRequested += TogglePause;
            }

            if (_enemies != null)
            {
                for (int i = 0; i < _enemies.Length; i++)
                {
                    if (_enemies[i] != null && _enemies[i].Health != null)
                    {
                        _enemies[i].Health.Destroyed += OnEnemyDestroyed;
                    }
                }
            }

            ObjectiveProgressChanged?.Invoke(0, _tracker.TotalEnemies);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;

            if (_player != null)
            {
                if (_player.health != null)
                {
                    _player.health.Destroyed -= OnPlayerDestroyed;
                }
                _player.PauseRequested -= TogglePause;
            }

            if (_enemies != null)
            {
                for (int i = 0; i < _enemies.Length; i++)
                {
                    if (_enemies[i] != null && _enemies[i].Health != null)
                    {
                        _enemies[i].Health.Destroyed -= OnEnemyDestroyed;
                    }
                }
            }
        }

        public void TogglePause()
        {
            if (_ended)
            {
                return;
            }

            IsPaused = !IsPaused;
            Time.timeScale = IsPaused ? 0f : 1f;
        }

        public void ResumeMission()
        {
            IsPaused = false;
            Time.timeScale = 1f;
        }

        public void RetryMission()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void LoadGarage()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(garageSceneName);
        }

        public void LoadNextMissionOrGarage()
        {
            Time.timeScale = 1f;
            if (!string.IsNullOrEmpty(nextMissionSceneName))
            {
                SceneManager.LoadScene(nextMissionSceneName);
            }
            else
            {
                SceneManager.LoadScene(garageSceneName);
            }
        }

        private void OnEnemyDestroyed(TankHealth enemyHealth)
        {
            if (_ended || _tracker == null)
            {
                return;
            }

            MissionOutcomeState state = _tracker.RegisterEnemyDestroyed();
            ObjectiveProgressChanged?.Invoke(_tracker.EnemiesDestroyed, _tracker.TotalEnemies);

            if (state == MissionOutcomeState.Victory)
            {
                CompleteMission();
            }
        }

        private void OnPlayerDestroyed(TankHealth playerHealth)
        {
            if (_ended || _tracker == null)
            {
                return;
            }

            _tracker.RegisterPlayerDestroyed();
            CompleteMission();
        }

        private void CompleteMission()
        {
            _ended = true;
            float hpRatio = _player != null && _player.health != null ? _player.health.HealthRatio : 0f;
            MissionRewardSummary summary = _tracker.ComputeReward(hpRatio);

            ProgressionSaveData save = ProgressionRepository.Load();
            save.warBonds += summary.TotalWarBondsEarned;
            if (summary.Outcome == MissionOutcomeState.Victory && _tracker.MissionIndex > save.highestCompletedMissionIndex)
            {
                save.highestCompletedMissionIndex = _tracker.MissionIndex;
            }
            ProgressionRepository.Save(save);

            MissionEnded?.Invoke(summary);
        }
    }
}
