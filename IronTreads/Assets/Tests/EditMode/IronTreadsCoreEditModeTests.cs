using IronTreads.Core.AI;
using IronTreads.Core.Ballistics;
using IronTreads.Core.Destructibles;
using IronTreads.Core.Math;
using IronTreads.Core.Progression;
using IronTreads.Core.Vision;
using NUnit.Framework;

namespace IronTreads.Tests.EditMode
{
    public sealed class IronTreadsCoreEditModeTests
    {
        [Test]
        public void ApShell_PerpendicularFrontHit_Penetrates()
        {
            ArmorProfile armor = new ArmorProfile(frontArmorMm: 85f);
            ImpactOutcome outcome = ArmorBallisticsCalculator.EvaluateTankImpact(
                incomingVelocity: new Float3(0f, 0f, -42f),
                hitNormal: new Float3(0f, 0f, 1f),
                targetHullForward: new Float3(0f, 0f, 1f),
                targetArmor: armor,
                shell: ShellBallisticsSpec.DefaultAP);

            Assert.AreEqual(ImpactKind.Penetration, outcome.Kind);
            Assert.AreEqual(ArmorZone.Front, outcome.Zone);
            Assert.Greater(outcome.FinalDamage, 50f);
        }

        [Test]
        public void ApShell_SteepAngleHit_TriggersRicochetWithZeroDamage()
        {
            ArmorProfile armor = new ArmorProfile(frontArmorMm: 85f);
            Float3 steepVel = Float3.RotateYDegrees(new Float3(0f, 0f, -42f), 72f);

            ImpactOutcome outcome = ArmorBallisticsCalculator.EvaluateTankImpact(
                incomingVelocity: steepVel,
                hitNormal: new Float3(0f, 0f, 1f),
                targetHullForward: new Float3(0f, 0f, 1f),
                targetArmor: armor,
                shell: ShellBallisticsSpec.DefaultAP);

            Assert.AreEqual(ImpactKind.Ricochet, outcome.Kind);
            Assert.AreEqual(0f, outcome.FinalDamage, 0.001f);
            Assert.Greater(outcome.ImpactAngleDeg, 65f);
            Assert.Greater(Float3.Dot(outcome.ReflectedVelocity, new Float3(0f, 0f, 1f)), 0f);
        }

        [Test]
        public void LeadSolver_MovingTarget_SolvesAccurateIntercept()
        {
            Float3 shooter = Float3.Zero;
            Float3 targetPos = new Float3(0f, 0f, 20f);
            Float3 targetVel = new Float3(6f, 0f, 0f);
            float shellSpeed = 40f;

            Float3 intercept = BallisticsLeadSolver.SolveInterceptPoint(shooter, targetPos, targetVel, shellSpeed);
            float travelTime = Float3.DistancePlanar(shooter, intercept) / shellSpeed;
            Float3 targetAtTime = targetPos + targetVel * travelTime;

            Assert.Less(Float3.DistancePlanar(intercept, targetAtTime), 0.05f);
        }

        [Test]
        public void DestructibleCover_CrossesAllDamageThresholds()
        {
            DestructibleHealthModel wall = new DestructibleHealthModel(150f, CoverMaterialKind.Sandbags);
            Assert.AreEqual(CoverDamageStage.Intact, wall.Stage);

            CoverDamageResult r1 = wall.ApplyDamage(60f); // 90/150 = 60% -> Damaged
            Assert.IsTrue(r1.StageChanged);
            Assert.AreEqual(CoverDamageStage.Damaged, r1.CurrentStage);

            CoverDamageResult r2 = wall.ApplyDamage(50f); // 40/150 = 26.6% -> Critical
            Assert.IsTrue(r2.StageChanged);
            Assert.AreEqual(CoverDamageStage.Critical, r2.CurrentStage);

            CoverDamageResult r3 = wall.ApplyDamage(40f); // 0 -> Destroyed
            Assert.IsTrue(r3.JustDestroyed);
            Assert.AreEqual(CoverDamageStage.Destroyed, r3.CurrentStage);
        }

        [Test]
        public void EnemyFsm_TransitionsThroughAllFourStates()
        {
            TankAiStateMachine fsm = new TankAiStateMachine(
                TankAiConfig.Default,
                new[] { new Float3(0f, 0f, 0f), new Float3(10f, 0f, 0f) });

            // 1. Patrol -> Alert on noise
            TankAiPerception noiseP = new TankAiPerception(
                Float3.Zero, Float3.Forward, Float3.Forward, 1f, true, false,
                new Float3(0f, 0f, 50f), Float3.Zero, true, new Float3(8f, 0f, 8f), false, Float3.Zero);
            TankAiCommand cmd1 = fsm.Tick(in noiseP, 0.1f);
            Assert.AreEqual(TankAiState.AlertInvestigate, cmd1.State);

            // 2. Alert -> Engage on sight inside preferred range (holds & angles hull)
            TankAiPerception engageP = new TankAiPerception(
                Float3.Zero, Float3.Forward, Float3.Forward, 1f, true, true,
                new Float3(0f, 0f, 17f), Float3.Zero, false, Float3.Zero, false, Float3.Zero);
            TankAiCommand cmd2 = fsm.Tick(in engageP, 0.1f);
            Assert.AreEqual(TankAiState.Engage, cmd2.State);
            Assert.IsTrue(cmd2.ShouldHoldAndAngleHull);

            // 3. Engage -> RetreatTakeCover below 25% HP with cover
            TankAiPerception retreatP = new TankAiPerception(
                Float3.Zero, Float3.Forward, Float3.Forward, 0.20f, true, true,
                new Float3(0f, 0f, 17f), Float3.Zero, false, Float3.Zero, true, new Float3(-8f, 0f, -6f));
            TankAiCommand cmd3 = fsm.Tick(in retreatP, 0.1f);
            Assert.AreEqual(TankAiState.RetreatTakeCover, cmd3.State);
        }

        [Test]
        public void FogOfWar_MemoryFadeAndGunshotPingWorkCorrectly()
        {
            VisibilityEvaluator eval = new VisibilityEvaluator(memoryDurationSeconds: 1.5f, soundPingDurationSeconds: 1.2f);
            VisibilitySnapshot hidden = eval.Tick(0.1f, false, false, new Float3(0f, 0f, 20f));
            Assert.AreEqual(VisibilityState.Hidden, hidden.State);

            eval.NotifyGunshot(new Float3(0f, 0f, 20f));
            VisibilitySnapshot ping = eval.Tick(0.1f, false, false, new Float3(0f, 0f, 20f));
            Assert.AreEqual(VisibilityState.SoundPingOnly, ping.State);
            Assert.IsTrue(ping.ShowSoundPing);

            VisibilitySnapshot seen = eval.Tick(0.1f, true, true, new Float3(0f, 0f, 20f));
            Assert.AreEqual(VisibilityState.Visible, seen.State);
            Assert.AreEqual(1f, seen.RenderAlpha, 0.001f);

            VisibilitySnapshot fading = eval.Tick(0.5f, false, false, new Float3(0f, 0f, 20f));
            Assert.AreEqual(VisibilityState.MemoryFade, fading.State);
            Assert.Greater(fading.RenderAlpha, 0f);
            Assert.Less(fading.RenderAlpha, 1f);
        }

        [Test]
        public void GarageUpgrades_ImproveStatsAndDeductWarBonds()
        {
            ProgressionSaveData save = new ProgressionSaveData { warBonds = 500 };
            TankBaseStats baseStats = TankBaseStats.Default;
            EffectiveTankStats before = TankStatsCalculator.ComputeEffectiveStats(baseStats, save);

            Assert.IsTrue(TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.EngineSpeed));
            Assert.IsTrue(TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.ReloadTime));
            Assert.AreEqual(200, save.warBonds);

            EffectiveTankStats after = TankStatsCalculator.ComputeEffectiveStats(baseStats, save);
            Assert.Greater(after.MaxMoveSpeed, before.MaxMoveSpeed);
            Assert.Less(after.ReloadSeconds, before.ReloadSeconds);
        }
    }
}
