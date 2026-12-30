using System;
using IronTreads.Core.Progression;
using IronTreads.Runtime.Input;
using IronTreads.Runtime.Progression;
using UnityEngine;

namespace IronTreads.Runtime.Tank
{
    /// <summary>
    /// Coordinates the player's decoupled Hull, Turret, Health, InputRouter, and Garage upgrade stats.
    /// </summary>
    [RequireComponent(typeof(TankHullController))]
    [RequireComponent(typeof(TankHealth))]
    public sealed class PlayerTankController : MonoBehaviour
    {
        [Header("Components")]
        public TankInputRouter inputRouter;
        public TankHullController hullController;
        public TankTurretController turretController;
        public TankHealth health;
        public TankUpgradeCatalogSO upgradeCatalog;

        public event Action PauseRequested;

        private void Awake()
        {
            if (hullController == null) hullController = GetComponent<TankHullController>();
            if (turretController == null) turretController = GetComponentInChildren<TankTurretController>();
            if (health == null) health = GetComponent<TankHealth>();
            if (inputRouter == null) inputRouter = FindFirstObjectByType<TankInputRouter>();
        }

        private void Start()
        {
            ApplySavedGarageLoadout();
        }

        public void ApplySavedGarageLoadout()
        {
            ProgressionSaveData save = ProgressionRepository.Load();
            TankBaseStats baseStats = upgradeCatalog != null ? upgradeCatalog.ToBaseStats() : TankBaseStats.Default;
            EffectiveTankStats effective = TankStatsCalculator.ComputeEffectiveStats(baseStats, save);

            if (hullController != null)
            {
                hullController.ApplyStats(effective.MaxMoveSpeed, effective.AccelerationForce, effective.HullTurnTorque);
            }

            if (turretController != null)
            {
                turretController.team = CombatTeam.Player;
                turretController.ApplyStats(effective.TurretTraverseDegPerSec, effective.ReloadSeconds);
                turretController.SetShellKind(save.SelectedShell);
            }

            if (health != null)
            {
                health.team = CombatTeam.Player;
                health.ConfigureStats(effective.MaxHealth, effective.FrontArmorMm);
                if (upgradeCatalog != null)
                {
                    health.SetCamoTint(upgradeCatalog.GetCamoColor(save.selectedCamoIndex));
                }
            }
        }

        private void Update()
        {
            if (health == null || !health.IsAlive || inputRouter == null)
            {
                return;
            }

            TankControlFrame frame = inputRouter.CurrentFrame;
            if (frame.PausePressed)
            {
                PauseRequested?.Invoke();
            }

            if (Time.timeScale <= 0.001f)
            {
                return;
            }

            if (hullController != null)
            {
                hullController.SetMoveInput(frame.MoveAxis);
            }

            if (turretController != null)
            {
                if (frame.AimAxis.sqrMagnitude > 0.01f)
                {
                    turretController.SetAimDirection(new Vector3(frame.AimAxis.x, 0f, frame.AimAxis.y));
                }
                else if (frame.HasPointerWorldAim)
                {
                    turretController.SetAimWorldPoint(frame.PointerWorldAim);
                }

                if (frame.SwitchShellPressed)
                {
                    turretController.ToggleShellKind();
                }

                if (frame.FireHeld)
                {
                    turretController.TryFire();
                }
            }
        }
    }
}
