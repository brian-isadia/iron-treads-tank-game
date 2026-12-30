using IronTreads.Core.Ballistics;
using IronTreads.Core.Destructibles;
using IronTreads.Runtime.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace IronTreads.Runtime.Environment
{
    /// <summary>
    /// Destructible cover obstacle (Wooden Crates, Sandbags, Brick Walls) with threshold-driven visual mesh swaps,
    /// crumble particle triggers, and dynamic NavMeshObstacle carving removal upon collapse.
    /// </summary>
    public sealed class DestructibleCover : MonoBehaviour, IDamageable
    {
        [Header("Configuration")]
        public CoverDefinitionSO definition;

        [Header("Damage Stage Visuals")]
        public GameObject intactVisual;
        public GameObject damagedVisual;
        public GameObject criticalVisual;
        public GameObject rubbleVisual;

        [Header("Physics & Navigation")]
        public Collider coverCollider;
        public NavMeshObstacle navMeshObstacle;

        private DestructibleHealthModel _healthModel;

        public CombatTeam Team => CombatTeam.Neutral;
        public bool IsAlive => _healthModel != null && !_healthModel.IsDestroyed;
        public CoverDamageStage Stage => _healthModel != null ? _healthModel.Stage : CoverDamageStage.Intact;

        private void Awake()
        {
            float hp = definition != null ? definition.maxHealth : 150f;
            CoverMaterialKind kind = definition != null ? definition.materialKind : CoverMaterialKind.Sandbags;
            _healthModel = new DestructibleHealthModel(hp, kind);

            if (coverCollider == null)
            {
                coverCollider = GetComponent<Collider>();
            }
            if (navMeshObstacle == null)
            {
                navMeshObstacle = GetComponent<NavMeshObstacle>();
            }

            if (navMeshObstacle != null)
            {
                navMeshObstacle.carving = true;
                navMeshObstacle.carveOnlyStationary = true;
            }

            ApplyStageVisuals(CoverDamageStage.Intact);
        }

        private void OnEnable()
        {
            if (IsAlive)
            {
                CoverRegistry.Register(this);
            }
        }

        private void OnDisable()
        {
            CoverRegistry.Unregister(this);
        }

        public ImpactOutcome ApplyBallisticHit(in BallisticHitInfo hit)
        {
            if (!IsAlive)
            {
                return new ImpactOutcome(ImpactKind.Penetration, 0f, 0f, 0f, ArmorZone.Front, CoreBridge.ToFloat3(Vector3.zero));
            }

            float mult = hit.ShellSpec.Kind == ShellKind.HighExplosive
                ? (definition != null ? definition.heDamageMultiplier : hit.ShellSpec.CoverDamageMultiplier)
                : (definition != null ? definition.apDamageMultiplier : 0.85f);

            float damage = hit.ShellSpec.BaseDamage * mult;
            ApplyCoverDamage(damage);

            return new ImpactOutcome(
                ImpactKind.Penetration,
                damage,
                0f,
                0f,
                ArmorZone.Front,
                CoreBridge.ToFloat3(Vector3.zero));
        }

        public void ApplySplashDamage(float rawDamage, Vector3 explosionOrigin, CombatTeam attackerTeam)
        {
            if (!IsAlive || rawDamage <= 0f)
            {
                return;
            }

            ApplyCoverDamage(rawDamage);
        }

        private void ApplyCoverDamage(float damage)
        {
            CoverDamageResult result = _healthModel.ApplyDamage(damage);
            if (result.StageChanged)
            {
                ApplyStageVisuals(result.CurrentStage);

                CoverMaterialKind kind = definition != null ? definition.materialKind : CoverMaterialKind.Sandbags;
                BattlefieldEventBus.RaiseCoverCrumbled(new CoverCrumbleEvent(
                    transform.position + Vector3.up * 0.6f,
                    kind,
                    result.JustDestroyed));
            }

            if (result.JustDestroyed)
            {
                CoverRegistry.Unregister(this);
                if (coverCollider != null)
                {
                    coverCollider.enabled = false;
                }
                if (navMeshObstacle != null)
                {
                    navMeshObstacle.enabled = false;
                }

                BattlefieldEventBus.RaiseCombatCallout(new CombatCalloutEvent(
                    transform.position + Vector3.up * 1.2f,
                    "COVER BREACHED",
                    new Color(0.95f, 0.72f, 0.35f)));
            }
        }

        private void ApplyStageVisuals(CoverDamageStage stage)
        {
            if (intactVisual != null) intactVisual.SetActive(stage == CoverDamageStage.Intact);
            if (damagedVisual != null) damagedVisual.SetActive(stage == CoverDamageStage.Damaged);
            if (criticalVisual != null) criticalVisual.SetActive(stage == CoverDamageStage.Critical);
            if (rubbleVisual != null) rubbleVisual.SetActive(stage == CoverDamageStage.Destroyed);
        }
    }
}
