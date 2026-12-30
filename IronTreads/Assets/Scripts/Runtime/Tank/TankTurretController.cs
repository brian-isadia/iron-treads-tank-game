using System;
using IronTreads.Core.Ballistics;
using IronTreads.Runtime.Combat;
using UnityEngine;

namespace IronTreads.Runtime.Tank
{
    /// <summary>
    /// Independent turret rig: traverses smoothly toward world aim target, fires pooled AP/HE shells,
    /// drives barrel kickback recoil animation, and emits gunfire noise events.
    /// </summary>
    public sealed class TankTurretController : MonoBehaviour
    {
        [Header("Rig References")]
        public Transform turretPivot;
        public Transform barrelVisual;
        public Transform muzzlePoint;

        [Header("Combat Config")]
        public CombatTeam team = CombatTeam.Player;
        public ShellDefinitionSO armorPiercingShell;
        public ShellDefinitionSO highExplosiveShell;
        public float turretTraverseDegPerSec = 95f;
        public float reloadSeconds = 2.2f;

        [Header("Barrel Recoil Juice")]
        public float recoilKickDistance = 0.35f;
        public float recoilRecoverySpeed = 3.2f;

        private ShellKind _activeShellKind = ShellKind.ArmorPiercing;
        private float _reloadTimer;
        private Vector3 _barrelRestLocalPos;
        private float _currentRecoilOffset;
        private Collider[] _selfColliders;
        private Vector3 _desiredWorldAimDirection = Vector3.forward;
        private bool _hasAimCommand;

        public event Action<ShellKind> ShellChanged;
        public event Action<ShellDefinitionSO> Fired;

        public ShellKind ActiveShellKind => _activeShellKind;
        public ShellDefinitionSO ActiveShellDefinition =>
            _activeShellKind == ShellKind.HighExplosive && highExplosiveShell != null
                ? highExplosiveShell
                : armorPiercingShell;

        public float ReloadProgress01 => reloadSeconds > 0.01f
            ? Mathf.Clamp01(1f - (_reloadTimer / reloadSeconds))
            : 1f;

        public bool IsReadyToFire => _reloadTimer <= 0f;
        public Vector3 TurretForward => turretPivot != null ? turretPivot.forward : transform.forward;
        public Vector3 MuzzlePosition => muzzlePoint != null ? muzzlePoint.position : transform.position + TurretForward * 1.6f;

        private void Awake()
        {
            if (turretPivot == null)
            {
                turretPivot = transform;
            }

            if (barrelVisual != null)
            {
                _barrelRestLocalPos = barrelVisual.localPosition;
            }

            _selfColliders = GetComponentsInParent<Collider>(includeInactive: true);
            if (_selfColliders == null || _selfColliders.Length == 0)
            {
                _selfColliders = GetComponentsInChildren<Collider>(includeInactive: true);
            }
        }

        public void ApplyStats(float traverseDegPerSec, float reloadSecs)
        {
            turretTraverseDegPerSec = traverseDegPerSec;
            reloadSeconds = Mathf.Max(0.45f, reloadSecs);
        }

        public void SetShellKind(ShellKind kind)
        {
            if (_activeShellKind == kind)
            {
                return;
            }

            _activeShellKind = kind;
            ShellChanged?.Invoke(_activeShellKind);
        }

        public void ToggleShellKind()
        {
            SetShellKind(_activeShellKind == ShellKind.ArmorPiercing
                ? ShellKind.HighExplosive
                : ShellKind.ArmorPiercing);
        }

        public void SetAimDirection(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude > 0.0001f)
            {
                _desiredWorldAimDirection = worldDirection.normalized;
                _hasAimCommand = true;
            }
        }

        public void SetAimWorldPoint(Vector3 worldPoint)
        {
            Vector3 origin = turretPivot != null ? turretPivot.position : transform.position;
            SetAimDirection(worldPoint - origin);
        }

        public bool TryFire()
        {
            if (!IsReadyToFire)
            {
                return false;
            }

            ShellDefinitionSO shell = ActiveShellDefinition;
            if (shell == null || ProjectilePool.Instance == null)
            {
                return false;
            }

            Vector3 spawnPos = MuzzlePosition;
            Vector3 fireDir = TurretForward;
            fireDir.y = 0f;
            fireDir = fireDir.sqrMagnitude > 0.001f ? fireDir.normalized : Vector3.forward;

            // Slight upward elevation on HE shells for satisfying visible ballistic arc
            if (shell.shellKind == ShellKind.HighExplosive)
            {
                fireDir = (fireDir + Vector3.up * 0.06f).normalized;
            }

            ProjectilePool.Instance.Spawn(
                shell,
                spawnPos,
                fireDir,
                team,
                transform.root.gameObject.GetInstanceID(),
                _selfColliders);

            _reloadTimer = reloadSeconds;
            _currentRecoilOffset = recoilKickDistance;

            int rootId = transform.root.gameObject.GetInstanceID();
            BattlefieldEventBus.RaiseCannonFired(new CannonFireEvent(spawnPos, fireDir, shell.shellKind, team, rootId));
            BattlefieldEventBus.RaiseNoise(new NoiseEvent(spawnPos, shell.fireNoiseRadius, team, rootId));

            if (team == CombatTeam.Player)
            {
                BattlefieldEventBus.RaiseCameraTrauma(shell.shellKind == ShellKind.HighExplosive ? 0.34f : 0.24f);
            }

            Fired?.Invoke(shell);
            return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_reloadTimer > 0f)
            {
                _reloadTimer = Mathf.Max(0f, _reloadTimer - dt);
            }

            if (_hasAimCommand && turretPivot != null)
            {
                Quaternion targetRot = Quaternion.LookRotation(_desiredWorldAimDirection, Vector3.up);
                turretPivot.rotation = Quaternion.RotateTowards(
                    turretPivot.rotation,
                    targetRot,
                    turretTraverseDegPerSec * dt);
            }

            if (barrelVisual != null && _currentRecoilOffset > 0.0001f)
            {
                _currentRecoilOffset = Mathf.MoveTowards(_currentRecoilOffset, 0f, recoilRecoverySpeed * dt);
                barrelVisual.localPosition = _barrelRestLocalPos - Vector3.forward * _currentRecoilOffset;
            }
        }
    }
}
