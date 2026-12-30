using System;
using IronTreads.Core.Ballistics;
using IronTreads.Runtime.Combat;
using UnityEngine;

namespace IronTreads.Runtime.Tank
{
    /// <summary>
    /// Manages tank durability, sloped armor evaluation via ArmorBallisticsCalculator,
    /// GPU-instanced camo/damage tinting via MaterialPropertyBlock, and destruction events.
    /// </summary>
    public sealed class TankHealth : MonoBehaviour, IDamageable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

        [Header("Identity & Armor")]
        public CombatTeam team = CombatTeam.Player;
        public float maxHealth = 220f;
        public float frontArmorMm = 85f;
        public float sideArmorMultiplier = 0.65f;
        public float rearArmorMultiplier = 0.40f;

        [Header("Visuals")]
        public Renderer[] hullAndTurretRenderers;

        private float _currentHealth;
        private bool _destroyed;
        private MaterialPropertyBlock _mpb;
        private Color _baseTint = Color.white;
        private float _hitFlashTimer;

        public event Action<float, float> HealthChanged;
        public event Action<TankHealth, ImpactOutcome> HitEvaluated;
        public event Action<TankHealth> Destroyed;

        public CombatTeam Team => team;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => _currentHealth;
        public float HealthRatio => maxHealth > 0.01f ? Mathf.Clamp01(_currentHealth / maxHealth) : 0f;
        public bool IsAlive => !_destroyed && _currentHealth > 0f;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _currentHealth = maxHealth;
            if (hullAndTurretRenderers == null || hullAndTurretRenderers.Length == 0)
            {
                hullAndTurretRenderers = GetComponentsInChildren<Renderer>();
            }
        }

        public void ConfigureStats(float newMaxHealth, float newFrontArmorMm)
        {
            maxHealth = Mathf.Max(10f, newMaxHealth);
            frontArmorMm = Mathf.Max(10f, newFrontArmorMm);
            _currentHealth = maxHealth;
            _destroyed = false;
            HealthChanged?.Invoke(_currentHealth, maxHealth);
        }

        public void SetCamoTint(Color tint)
        {
            _baseTint = tint;
            ApplyRendererColor(_baseTint);
        }

        public ImpactOutcome ApplyBallisticHit(in BallisticHitInfo hit)
        {
            if (!IsAlive || hit.AttackerTeam == team)
            {
                return new ImpactOutcome(ImpactKind.Ricochet, 0f, 90f, frontArmorMm, ArmorZone.Front, CoreBridge.ToFloat3(hit.IncomingVelocity));
            }

            ArmorProfile profile = new ArmorProfile(frontArmorMm, sideArmorMultiplier, rearArmorMultiplier);
            ImpactOutcome outcome = ArmorBallisticsCalculator.EvaluateTankImpact(
                hit.IncomingVelocity.ToFloat3(),
                hit.HitNormal.ToFloat3(),
                transform.forward.ToFloat3(),
                profile,
                hit.ShellSpec);

            if (outcome.Kind == ImpactKind.Ricochet)
            {
                BattlefieldEventBus.RaiseCombatCallout(new CombatCalloutEvent(
                    hit.HitPoint + Vector3.up * 1.4f,
                    "RICOCHET!",
                    new Color(0.85f, 0.92f, 1f)));
            }
            else if (outcome.FinalDamage > 0f)
            {
                ApplyRawDamage(outcome.FinalDamage);
                string label = outcome.Kind == ImpactKind.Glancing
                    ? $"GLANCE -{Mathf.RoundToInt(outcome.FinalDamage)}"
                    : $"-{Mathf.RoundToInt(outcome.FinalDamage)} ({outcome.Zone})";
                Color col = outcome.Zone == ArmorZone.Rear
                    ? new Color(1f, 0.35f, 0.25f)
                    : new Color(1f, 0.78f, 0.25f);
                BattlefieldEventBus.RaiseCombatCallout(new CombatCalloutEvent(
                    hit.HitPoint + Vector3.up * 1.4f,
                    label,
                    col));

                if (team == CombatTeam.Player)
                {
                    BattlefieldEventBus.RaiseCameraTrauma(0.32f);
                }
            }

            HitEvaluated?.Invoke(this, outcome);
            return outcome;
        }

        public void ApplySplashDamage(float rawDamage, Vector3 explosionOrigin, CombatTeam attackerTeam)
        {
            if (!IsAlive || attackerTeam == team || rawDamage <= 0f)
            {
                return;
            }

            ApplyRawDamage(rawDamage);
            BattlefieldEventBus.RaiseCombatCallout(new CombatCalloutEvent(
                transform.position + Vector3.up * 1.6f,
                $"SPLASH -{Mathf.RoundToInt(rawDamage)}",
                new Color(1f, 0.55f, 0.2f)));

            if (team == CombatTeam.Player)
            {
                BattlefieldEventBus.RaiseCameraTrauma(0.26f);
            }
        }

        private void ApplyRawDamage(float amount)
        {
            _currentHealth = Mathf.Max(0f, _currentHealth - amount);
            _hitFlashTimer = 0.11f;
            ApplyRendererColor(Color.Lerp(_baseTint, Color.white, 0.65f));
            HealthChanged?.Invoke(_currentHealth, maxHealth);

            if (_currentHealth <= 0f && !_destroyed)
            {
                HandleDestruction();
            }
        }

        private void HandleDestruction()
        {
            _destroyed = true;
            ApplyRendererColor(new Color(0.16f, 0.16f, 0.16f, 1f));

            BattlefieldEventBus.RaiseExplosion(new ExplosionEvent(transform.position + Vector3.up * 0.6f, 5.5f, isMajor: true));
            BattlefieldEventBus.RaiseNoise(new NoiseEvent(transform.position, 40f, team, gameObject.GetInstanceID()));
            BattlefieldEventBus.RaiseCameraTrauma(0.55f);

            TankHullController hull = GetComponent<TankHullController>();
            if (hull != null)
            {
                hull.StopImmediately();
                hull.enabled = false;
            }

            TankTurretController turret = GetComponentInChildren<TankTurretController>();
            if (turret != null)
            {
                turret.enabled = false;
            }

            Destroyed?.Invoke(this);
        }

        private void Update()
        {
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= Time.deltaTime;
                if (_hitFlashTimer <= 0f && !_destroyed)
                {
                    ApplyRendererColor(_baseTint);
                }
            }
        }

        private void ApplyRendererColor(Color c)
        {
            if (hullAndTurretRenderers == null)
            {
                return;
            }

            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            for (int i = 0; i < hullAndTurretRenderers.Length; i++)
            {
                Renderer r = hullAndTurretRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(LegacyColorId, c);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
