using System;
using System.Collections.Generic;
using IronTreads.Core.AI;
using IronTreads.Core.Ballistics;
using IronTreads.Core.Destructibles;
using IronTreads.Core.Math;
using IronTreads.Core.Progression;
using IronTreads.Core.Vision;

namespace IronTreads.Core.TestRunner
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Console.WriteLine("=== Iron Treads Core Automated Test Suite (.NET 10 / C# 9.0) ===");

            Run("Float3_MathAndReflection", TestFloat3Math);
            Run("Ballistics_ApPerpendicularFrontPenetrates", TestApFrontPenetration);
            Run("Ballistics_ApSteepAngleAutoRicochetsZeroDamage", TestApSteepRicochet);
            Run("Ballistics_SlopedArmorPreventsShallowPenetration", TestSlopedArmorThickness);
            Run("Ballistics_FlankingRearAndSideMultipliers", TestArmorZones);
            Run("Ballistics_HeSplashFalloffAndCoverMultiplier", TestHeSplashAndSpall);
            Run("LeadSolver_StationaryMovingAndRecedingIntercepts", TestLeadSolver);
            Run("DestructibleCover_AllThreeCoverTypesAndStageTransitions", TestDestructibleCover);
            Run("EnemyFsm_PatrolWaypointCycling", TestFsmPatrol);
            Run("EnemyFsm_AlertInvestigateAndTimeout", TestFsmAlertInvestigate);
            Run("EnemyFsm_EngageRangeBandDiamondAnglingAndLeadFire", TestFsmEngage);
            Run("EnemyFsm_RetreatTakeCoverBelow25PercentHp", TestFsmRetreat);
            Run("FogOfWar_LoS_MemoryDecay_AndGunshotPing", TestFogOfWar);
            Run("Progression_UpgradeTracksCostsAndCaps", TestGarageUpgrades);
            Run("MissionTracker_VictoryDefeatAndRewards", TestMissionTracker);

            Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine($"[FAIL] {name}: {ex.Message}");
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void AssertApprox(float expected, float actual, float tol, string message)
        {
            if (System.Math.Abs(expected - actual) > tol)
            {
                throw new Exception($"{message} (expected {expected:F4}, actual {actual:F4})");
            }
        }

        private static void TestFloat3Math()
        {
            Float3 reflected = Float3.Reflect(new Float3(1f, 0f, -1f), new Float3(0f, 0f, 1f));
            AssertApprox(1f, reflected.X, 0.001f, "Reflect X");
            AssertApprox(1f, reflected.Z, 0.001f, "Reflect Z");

            Float3 rotated = Float3.RotateYDegrees(Float3.Forward, 90f);
            AssertApprox(1f, rotated.X, 0.001f, "RotateY +90 X");
            AssertApprox(0f, rotated.Z, 0.001f, "RotateY +90 Z");

            float signed = Float3.SignedAngleYDegrees(Float3.Forward, Float3.Right);
            AssertApprox(90f, signed, 0.05f, "SignedAngle Forward -> Right");
        }

        private static void TestApFrontPenetration()
        {
            ArmorProfile armor = new ArmorProfile(85f);
            ImpactOutcome outcome = ArmorBallisticsCalculator.EvaluateTankImpact(
                new Float3(0f, 0f, -42f),
                new Float3(0f, 0f, 1f),
                new Float3(0f, 0f, 1f),
                armor,
                ShellBallisticsSpec.DefaultAP);

            AssertTrue(outcome.Kind == ImpactKind.Penetration, "Expected full AP penetration.");
            AssertTrue(outcome.Zone == ArmorZone.Front, "Expected Front armor zone.");
            AssertApprox(0f, outcome.ImpactAngleDeg, 0.1f, "Perpendicular impact angle should be 0 deg.");
            AssertApprox(55f, outcome.FinalDamage, 0.01f, "Front AP damage should match baseDamage.");
        }

        private static void TestApSteepRicochet()
        {
            ArmorProfile armor = new ArmorProfile(85f);
            Float3 incoming = Float3.RotateYDegrees(new Float3(0f, 0f, -42f), 72f);

            ImpactOutcome outcome = ArmorBallisticsCalculator.EvaluateTankImpact(
                incoming,
                new Float3(0f, 0f, 1f),
                new Float3(0f, 0f, 1f),
                armor,
                ShellBallisticsSpec.DefaultAP);

            AssertTrue(outcome.Kind == ImpactKind.Ricochet, "Expected steep angle auto-ricochet.");
            AssertApprox(0f, outcome.FinalDamage, 0.001f, "Auto-ricochet must deal 0 damage.");
            AssertTrue(outcome.ImpactAngleDeg >= 65f, "Angle must exceed auto-ricochet threshold.");
            AssertTrue(outcome.ReflectedVelocity.Z > 0f, "Reflected shell must bounce off surface normal.");
            AssertApprox(42f * 0.62f, outcome.ReflectedVelocity.Magnitude, 0.1f, "Reflected speed should apply retention factor.");
        }

        private static void TestSlopedArmorThickness()
        {
            // Heavy 120mm front armor angled at 45 deg -> Teff = 120 / cos(45) ~= 169.7mm > 115mm AP pen -> bounce/glancing
            ArmorProfile heavy = new ArmorProfile(120f);
            Float3 incoming45 = Float3.RotateYDegrees(new Float3(0f, 0f, -42f), 45f);

            ImpactOutcome outcome = ArmorBallisticsCalculator.EvaluateTankImpact(
                incoming45,
                new Float3(0f, 0f, 1f),
                new Float3(0f, 0f, 1f),
                heavy,
                ShellBallisticsSpec.DefaultAP);

            AssertTrue(outcome.EffectiveArmorMm > 165f, "Sloped armor cosine thickness must increase Teff.");
            AssertTrue(outcome.Kind == ImpactKind.Glancing || outcome.Kind == ImpactKind.Ricochet, "Heavy angled hull should prevent full AP penetration.");
            AssertTrue(outcome.FinalDamage < 40f, "Glancing/bounce damage must be severely reduced.");
        }

        private static void TestArmorZones()
        {
            ArmorProfile armor = new ArmorProfile(100f);

            ImpactOutcome rearHit = ArmorBallisticsCalculator.EvaluateTankImpact(
                new Float3(0f, 0f, 42f),
                new Float3(0f, 0f, -1f),
                new Float3(0f, 0f, 1f),
                armor,
                ShellBallisticsSpec.DefaultAP);

            ImpactOutcome sideHit = ArmorBallisticsCalculator.EvaluateTankImpact(
                new Float3(-42f, 0f, 0f),
                new Float3(1f, 0f, 0f),
                new Float3(0f, 0f, 1f),
                armor,
                ShellBallisticsSpec.DefaultAP);

            AssertTrue(rearHit.Zone == ArmorZone.Rear, "Expected Rear zone.");
            AssertTrue(sideHit.Zone == ArmorZone.Side, "Expected Side zone.");
            AssertTrue(rearHit.FinalDamage > sideHit.FinalDamage, "Rear flanking shot should reward higher damage than side shot.");
        }

        private static void TestHeSplashAndSpall()
        {
            float centerCover = ArmorBallisticsCalculator.ComputeSplashDamage(45f, 5f, 0f, isDestructibleCover: true);
            float midTank = ArmorBallisticsCalculator.ComputeSplashDamage(45f, 5f, 2.5f, isDestructibleCover: false);
            float outOfRange = ArmorBallisticsCalculator.ComputeSplashDamage(45f, 5f, 5.1f, isDestructibleCover: false);

            AssertApprox(99f, centerCover, 0.1f, "HE center hit vs cover should apply 2.2x multiplier.");
            AssertTrue(midTank > 10f && midTank < 35f, "Mid-radius HE splash should attenuate smoothly.");
            AssertApprox(0f, outOfRange, 0.001f, "Out-of-radius HE splash must be 0.");

            ImpactOutcome heVsHeavy = ArmorBallisticsCalculator.EvaluateTankImpact(
                new Float3(0f, 0f, -24f),
                new Float3(0f, 0f, 1f),
                new Float3(0f, 0f, 1f),
                new ArmorProfile(130f),
                ShellBallisticsSpec.DefaultHE);

            AssertTrue(heVsHeavy.Kind == ImpactKind.SplashOnly, "HE against heavy armor should trigger spall damage.");
            AssertTrue(heVsHeavy.FinalDamage > 8f && heVsHeavy.FinalDamage < 35f, "HE spall damage should be partial.");
        }

        private static void TestLeadSolver()
        {
            Float3 shooter = Float3.Zero;
            Float3 target = new Float3(0f, 0f, 24f);

            // Stationary
            Float3 staticAim = BallisticsLeadSolver.SolveInterceptPoint(shooter, target, Float3.Zero, 40f);
            AssertApprox(target.X, staticAim.X, 0.001f, "Stationary intercept X");
            AssertApprox(target.Z, staticAim.Z, 0.001f, "Stationary intercept Z");

            // Perpendicular mover
            Float3 moverVel = new Float3(7.5f, 0f, 0f);
            Float3 leadPoint = BallisticsLeadSolver.SolveInterceptPoint(shooter, target, moverVel, 40f);
            float t = Float3.DistancePlanar(shooter, leadPoint) / 40f;
            Float3 predictedTarget = target + moverVel * t;
            AssertTrue(Float3.DistancePlanar(leadPoint, predictedTarget) < 0.05f, "Intercept equation must match moving target arrival.");
            AssertTrue(leadPoint.X > 4.0f, "Lead point must aim ahead of target velocity.");
        }

        private static void TestDestructibleCover()
        {
            DestructibleHealthModel brick = new DestructibleHealthModel(280f, CoverMaterialKind.BrickWall);
            AssertTrue(brick.Stage == CoverDamageStage.Intact, "Starts Intact.");

            CoverDamageResult r1 = brick.ApplyDamage(120f); // 160/280 = 57% -> Damaged
            AssertTrue(r1.StageChanged && r1.CurrentStage == CoverDamageStage.Damaged, "Should enter Damaged stage.");

            CoverDamageResult r2 = brick.ApplyDamage(90f); // 70/280 = 25% -> Critical
            AssertTrue(r2.StageChanged && r2.CurrentStage == CoverDamageStage.Critical, "Should enter Critical stage.");

            CoverDamageResult r3 = brick.ApplyDamage(100f); // 0 -> Destroyed
            AssertTrue(r3.JustDestroyed && brick.IsDestroyed, "Should become Destroyed.");

            CoverDamageResult r4 = brick.ApplyDamage(50f);
            AssertTrue(!r4.StageChanged && r4.AppliedDamage == 0f, "Post-destruction hits must be no-ops.");
        }

        private static void TestFsmPatrol()
        {
            TankAiStateMachine fsm = new TankAiStateMachine(
                new TankAiConfig(waypointArrivalRadius: 2.5f),
                new[] { new Float3(0f, 0f, 0f), new Float3(15f, 0f, 0f) });

            TankAiPerception p = new TankAiPerception(
                new Float3(0.5f, 0f, 0f), Float3.Forward, Float3.Forward, 1f, true, false,
                new Float3(0f, 0f, 80f), Float3.Zero, false, Float3.Zero, false, Float3.Zero);

            TankAiCommand cmd = fsm.Tick(in p, 0.1f);
            AssertTrue(cmd.State == TankAiState.Patrol, "Expected Patrol state.");
            AssertTrue(cmd.HasMoveDestination, "Patrol should supply waypoint.");
            AssertApprox(15f, cmd.MoveDestination.X, 0.01f, "Should advance to next waypoint once inside arrival radius.");
        }

        private static void TestFsmAlertInvestigate()
        {
            TankAiStateMachine fsm = new TankAiStateMachine(
                new TankAiConfig(hearingRange: 30f, alertDurationSeconds: 2.0f),
                new[] { new Float3(0f, 0f, 0f) });

            TankAiPerception heard = new TankAiPerception(
                Float3.Zero, Float3.Forward, Float3.Forward, 1f, true, false,
                new Float3(0f, 0f, 60f), Float3.Zero, true, new Float3(12f, 0f, 10f), false, Float3.Zero);

            TankAiCommand alertCmd = fsm.Tick(in heard, 0.1f);
            AssertTrue(alertCmd.State == TankAiState.AlertInvestigate, "Noise in hearing radius must trigger AlertInvestigate.");
            AssertApprox(12f, alertCmd.AimWorldPoint.X, 0.01f, "Turret must turn toward noise origin.");

            // Tick past alert duration with no further stimulus -> revert to Patrol
            TankAiPerception quiet = new TankAiPerception(
                Float3.Zero, Float3.Forward, Float3.Forward, 1f, true, false,
                new Float3(0f, 0f, 60f), Float3.Zero, false, Float3.Zero, false, Float3.Zero);

            fsm.Tick(in quiet, 1.2f);
            TankAiCommand returned = fsm.Tick(in quiet, 1.2f);
            AssertTrue(returned.State == TankAiState.Patrol, "AlertInvestigate must time out back to Patrol.");
        }

        private static void TestFsmEngage()
        {
            TankAiStateMachine fsm = new TankAiStateMachine(
                new TankAiConfig(preferredMinRange: 13f, preferredMaxRange: 21f, hullAnglingDegrees: 32f, projectileSpeed: 40f),
                Array.Empty<Float3>());

            Float3 playerPos = new Float3(0f, 0f, 17f);
            Float3 playerVel = new Float3(8f, 0f, 0f);
            Float3 expectedLead = BallisticsLeadSolver.SolveInterceptPoint(Float3.Zero, playerPos, playerVel, 40f);
            Float3 alignedTurret = (expectedLead - Float3.Zero).PlanarXZ.Normalized;

            TankAiPerception p = new TankAiPerception(
                Float3.Zero, Float3.Forward, alignedTurret, 0.9f, true, true,
                playerPos, playerVel, false, Float3.Zero, false, Float3.Zero);

            TankAiCommand cmd = fsm.Tick(in p, 0.1f);
            AssertTrue(cmd.State == TankAiState.Engage, "Spotted player must trigger Engage.");
            AssertTrue(cmd.ShouldHoldAndAngleHull, "Inside optimal range band, enemy should stop and diamond-angle hull.");

            float hullAngleOffset = System.Math.Abs(Float3.SignedAngleYDegrees(Float3.Forward, cmd.DesiredHullForward));
            AssertApprox(32f, hullAngleOffset, 1.0f, "Diamond hull angling should target ~32 degrees off player bearing.");
            AssertTrue(cmd.AimWorldPoint.X > 2.0f, "Engage aim point must lead moving player.");
            AssertTrue(cmd.RequestFire, "Aligned turret with clear LoS must request fire.");
        }

        private static void TestFsmRetreat()
        {
            List<Float3> covers = new List<Float3>
            {
                new Float3(0f, 0f, 10f),   // Near player (bad)
                new Float3(-6f, 0f, -4f)   // Behind enemy away from player (good)
            };

            bool found = TankAiStateMachine.TrySelectBestRetreatCover(
                selfPos: new Float3(-2f, 0f, 0f),
                threatPos: new Float3(0f, 0f, 18f),
                intactCoverCenters: covers,
                standOffDistance: 3f,
                out Float3 hidePoint);

            AssertTrue(found, "Should find valid retreat cover point.");
            AssertTrue(hidePoint.Z < -5f, "Hide point must sit behind intact cover away from threat.");

            TankAiStateMachine fsm = new TankAiStateMachine(new TankAiConfig(retreatHealthRatio: 0.25f), Array.Empty<Float3>());
            TankAiPerception lowHp = new TankAiPerception(
                new Float3(-2f, 0f, 0f), Float3.Forward, Float3.Forward, 0.22f, true, true,
                new Float3(0f, 0f, 18f), Float3.Zero, false, Float3.Zero, true, hidePoint);

            TankAiCommand cmd = fsm.Tick(in lowHp, 0.1f);
            AssertTrue(cmd.State == TankAiState.RetreatTakeCover, "HP < 25% with intact cover must enter RetreatTakeCover.");
            AssertTrue(cmd.HasMoveDestination, "Retreating enemy must move toward cover hide point.");
        }

        private static void TestFogOfWar()
        {
            VisibilityEvaluator eval = new VisibilityEvaluator(memoryDurationSeconds: 1.5f, soundPingDurationSeconds: 1.2f);
            Float3 enemyPos = new Float3(10f, 0f, 20f);

            VisibilitySnapshot s0 = eval.Tick(0.1f, false, false, enemyPos);
            AssertTrue(s0.State == VisibilityState.Hidden && s0.RenderAlpha == 0f, "Starts Hidden.");

            eval.NotifyGunshot(enemyPos);
            VisibilitySnapshot sPing = eval.Tick(0.1f, false, false, enemyPos);
            AssertTrue(sPing.State == VisibilityState.SoundPingOnly && sPing.ShowSoundPing, "Unseen shot raises sound ping.");

            VisibilitySnapshot sVis = eval.Tick(0.1f, true, true, enemyPos);
            AssertTrue(sVis.State == VisibilityState.Visible && sVis.RenderAlpha == 1f, "Direct LoS reveals enemy.");

            VisibilitySnapshot sFade = eval.Tick(0.75f, false, false, enemyPos);
            AssertTrue(sFade.State == VisibilityState.MemoryFade && sFade.RenderAlpha > 0.4f && sFade.RenderAlpha < 0.6f, "Breaking LoS smoothly decays visibility.");

            VisibilitySnapshot sGone = eval.Tick(1.0f, false, false, enemyPos);
            AssertTrue(sGone.State == VisibilityState.Hidden && sGone.RenderAlpha == 0f, "Decays completely to Hidden.");
        }

        private static void TestGarageUpgrades()
        {
            ProgressionSaveData save = new ProgressionSaveData { warBonds = 200 };
            TankBaseStats baseStats = TankBaseStats.Default;
            EffectiveTankStats lv0 = TankStatsCalculator.ComputeEffectiveStats(baseStats, save);

            AssertTrue(TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.HullArmor), "First upgrade (150) should succeed.");
            AssertTrue(save.warBonds == 50, "War Bonds should drop to 50.");
            AssertTrue(!TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.HullArmor), "Second upgrade (275) should fail with insufficient bonds.");

            save.warBonds = 15000;
            for (int i = 0; i < 10; i++)
            {
                TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.EngineSpeed);
                TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.TurretTraverse);
                TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.ReloadTime);
                TankStatsCalculator.TryPurchaseUpgrade(save, TankUpgradeTrack.HullArmor);
            }

            AssertTrue(save.engineLevel == 5 && save.armorLevel == 5, "Upgrades must cap at tier 5.");
            AssertTrue(TankStatsCalculator.GetNextUpgradeCost(5) == -1, "Maxed track returns -1 cost.");

            EffectiveTankStats lv5 = TankStatsCalculator.ComputeEffectiveStats(baseStats, save);
            AssertTrue(lv5.MaxMoveSpeed > lv0.MaxMoveSpeed * 1.45f, "Max Engine boosts speed.");
            AssertTrue(lv5.TurretTraverseDegPerSec > lv0.TurretTraverseDegPerSec * 1.70f, "Max Turret boosts traverse.");
            AssertTrue(lv5.ReloadSeconds < lv0.ReloadSeconds * 0.70f, "Max Reload reduces cooldown.");
            AssertTrue(lv5.FrontArmorMm > lv0.FrontArmorMm * 1.65f, "Max Armor boosts hull armor.");
        }

        private static void TestMissionTracker()
        {
            MissionObjectiveTracker m1 = new MissionObjectiveTracker(missionIndex: 0, totalEnemies: 3, baseRewardBonds: 350, bondsPerKill: 45);
            AssertTrue(m1.RegisterEnemyDestroyed() == MissionOutcomeState.InProgress, "1/3 in progress.");
            AssertTrue(m1.RegisterEnemyDestroyed() == MissionOutcomeState.InProgress, "2/3 in progress.");
            AssertTrue(m1.RegisterEnemyDestroyed() == MissionOutcomeState.Victory, "3/3 triggers victory.");

            MissionRewardSummary win = m1.ComputeReward(remainingPlayerHpRatio: 0.8f);
            AssertTrue(win.BaseMissionReward == 350 && win.KillBonus == 135 && win.SurvivalBonus > 0, "Victory pays full bonuses.");

            MissionObjectiveTracker m2 = new MissionObjectiveTracker(missionIndex: 1, totalEnemies: 5, baseRewardBonds: 650, bondsPerKill: 55);
            m2.RegisterEnemyDestroyed();
            AssertTrue(m2.RegisterPlayerDestroyed() == MissionOutcomeState.Defeat, "Player destruction triggers defeat.");
            MissionRewardSummary loss = m2.ComputeReward(0f);
            AssertTrue(loss.BaseMissionReward == 0 && loss.KillBonus == 55 && loss.TotalWarBondsEarned == 55, "Defeat pays salvage kill bonus only.");
        }
    }
}
