package com.irontreads.tankwarfare

import com.irontreads.tankwarfare.core.ArmorBallistics
import com.irontreads.tankwarfare.core.ArmorProfile
import com.irontreads.tankwarfare.core.ArmorZone
import com.irontreads.tankwarfare.core.CoverKind
import com.irontreads.tankwarfare.core.CoverStage
import com.irontreads.tankwarfare.core.DestructibleModel
import com.irontreads.tankwarfare.core.FogOfWarTracker
import com.irontreads.tankwarfare.core.Geometry2D
import com.irontreads.tankwarfare.core.GridPathfinder
import com.irontreads.tankwarfare.core.ImpactKind
import com.irontreads.tankwarfare.core.PlayerProfile
import com.irontreads.tankwarfare.core.ProgressionCalculator
import com.irontreads.tankwarfare.core.ShellSpec
import com.irontreads.tankwarfare.core.TankAiConfig
import com.irontreads.tankwarfare.core.TankAiFsm
import com.irontreads.tankwarfare.core.TankAiPerception
import com.irontreads.tankwarfare.core.TankAiState
import com.irontreads.tankwarfare.core.UpgradeTrack
import com.irontreads.tankwarfare.core.Vec2
import com.irontreads.tankwarfare.core.VisibilityState
import com.irontreads.tankwarfare.game.BattlefieldWorld
import com.irontreads.tankwarfare.game.MissionCatalog
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.math.abs

class CoreSimulationTests {

    @Test
    fun apShell_perpendicularHitPenetrates_andSteepAngleRicochets() {
        val armor = ArmorProfile(frontArmorMm = 85f)
        val direct = ArmorBallistics.evaluateTankImpact(
            incomingVelocity = Vec2(0f, -42f),
            hitNormal = Vec2(0f, 1f),
            targetHullForward = Vec2(0f, 1f),
            targetArmor = armor,
            shell = ShellSpec.AP
        )
        assertEquals(ImpactKind.PENETRATION, direct.kind)
        assertEquals(ArmorZone.FRONT, direct.zone)
        assertTrue(direct.finalDamage > 50f)

        val steepVel = Vec2.rotateDeg(Vec2(0f, -42f), 72f)
        val bounce = ArmorBallistics.evaluateTankImpact(
            incomingVelocity = steepVel,
            hitNormal = Vec2(0f, 1f),
            targetHullForward = Vec2(0f, 1f),
            targetArmor = armor,
            shell = ShellSpec.AP
        )
        assertEquals(ImpactKind.RICOCHET, bounce.kind)
        assertEquals(0f, bounce.finalDamage, 0.001f)
        assertTrue(bounce.impactAngleDeg >= 65f)
        assertTrue(bounce.reflectedVelocity.y > 0f)
    }

    @Test
    fun heShell_appliesSplashFalloffAndCoverMultiplier() {
        val coverCenter = ArmorBallistics.computeSplashDamage(48f, 5.2f, 0f, isDestructibleCover = true)
        val edgeZero = ArmorBallistics.computeSplashDamage(48f, 5.2f, 5.5f, isDestructibleCover = false)
        assertEquals(48f * 2.25f, coverCenter, 0.1f)
        assertEquals(0f, edgeZero, 0.001f)
    }

    @Test
    fun leadSolver_calculatesAccurateMovingTargetIntercept() {
        val shooter = Vec2.ZERO
        val targetPos = Vec2(0f, 22f)
        val targetVel = Vec2(7.5f, 0f)
        val shellSpeed = 42f

        val lead = ArmorBallistics.solveInterceptPoint(shooter, targetPos, targetVel, shellSpeed)
        val t = Vec2.distance(shooter, lead) / shellSpeed
        val predicted = targetPos + targetVel * t
        assertTrue(Vec2.distance(lead, predicted) < 0.06f)
        assertTrue(lead.x > 3.5f)
    }

    @Test
    fun destructibleCover_transitionsThroughAllFourStages() {
        val wall = DestructibleModel(CoverKind.BRICK_WALL)
        assertEquals(CoverStage.INTACT, wall.stage)

        val d1 = wall.applyDamage(120f)
        assertTrue(d1.stageChanged)
        assertEquals(CoverStage.DAMAGED, d1.currentStage)

        val d2 = wall.applyDamage(90f)
        assertTrue(d2.stageChanged)
        assertEquals(CoverStage.CRITICAL, d2.currentStage)

        val d3 = wall.applyDamage(90f)
        assertTrue(d3.justDestroyed)
        assertEquals(CoverStage.DESTROYED, wall.stage)
    }

    @Test
    fun gridPathfinder_routesAroundWallAndClearsAfterBreach() {
        val pf = GridPathfinder(40f, 40f, cellSize = 2f)
        pf.markRectBlocked(0f, 0f, 6f, 1f, padding = 1f)
        val nextStep = pf.computeNextWaypoint(Vec2(0f, 6f), Vec2(0f, -6f))
        assertTrue("Pathfinder should steer laterally around intact wall", abs(nextStep.x) > 0.5f || nextStep.y > 0f)

        pf.clearObstacles()
        val straightStep = pf.computeNextWaypoint(Vec2(0f, 6f), Vec2(0f, -6f))
        assertTrue("After breach clearance, path heads straight toward goal", straightStep.y < 6f)
    }

    @Test
    fun enemyAiFsm_executesAllFourTacticalStates() {
        val fsm = TankAiFsm(TankAiConfig(), listOf(Vec2(0f, 0f), Vec2(12f, 0f)))

        // 1. Patrol -> Alert on gunfire noise
        val alertCmd = fsm.tick(
            TankAiPerception(
                Vec2.ZERO, Vec2.UP, Vec2.UP, 1f, true, false,
                Vec2(0f, -60f), Vec2.ZERO, true, Vec2(10f, -8f), false, Vec2.ZERO
            ),
            0.1f
        )
        assertEquals(TankAiState.ALERT_INVESTIGATE, alertCmd.state)

        // 2. Alert -> Engage with diamond hull angling (~32 deg) inside range band
        val engageCmd = fsm.tick(
            TankAiPerception(
                Vec2.ZERO, Vec2.UP, Vec2.UP, 1f, true, true,
                Vec2(0f, -16f), Vec2(6f, 0f), false, Vec2.ZERO, false, Vec2.ZERO
            ),
            0.1f
        )
        assertEquals(TankAiState.ENGAGE, engageCmd.state)
        assertTrue(engageCmd.holdAndAngleHull)
        val hullOffset = abs(Vec2.signedAngleDeg(Vec2.UP, engageCmd.desiredHullForward))
        assertEquals(32f, hullOffset, 1.5f)
        assertTrue(engageCmd.aimWorldPoint.x > 1.5f)

        // 3. Retreat below 25% HP selects rear cover away from threat
        val hide = TankAiFsm.selectBestRetreatCover(
            selfPos = Vec2(0f, 0f),
            threatPos = Vec2(0f, -18f),
            intactCovers = listOf(Vec2(0f, -10f), Vec2(4f, 6f)),
            standOffDistance = 3f
        )
        assertNotNull(hide)
        assertTrue("Retreat cover must be away from threat", hide!!.y > 6f)

        val retreatCmd = fsm.tick(
            TankAiPerception(
                Vec2.ZERO, Vec2.UP, Vec2.UP, 0.20f, true, true,
                Vec2(0f, -18f), Vec2.ZERO, false, Vec2.ZERO, true, hide
            ),
            0.1f
        )
        assertEquals(TankAiState.RETREAT_TAKE_COVER, retreatCmd.state)
    }

    @Test
    fun fogOfWarAndObbRaycast_workCorrectly() {
        val fow = FogOfWarTracker(1.5f, 1.2f)
        assertEquals(VisibilityState.HIDDEN, fow.tick(0.1f, false, false).state)

        fow.notifyGunshot(Vec2(5f, 5f))
        assertTrue(fow.tick(0.1f, false, false).showSoundPing)
        assertEquals(VisibilityState.VISIBLE, fow.tick(0.1f, true, true).state)
        assertEquals(VisibilityState.MEMORY_FADE, fow.tick(0.5f, false, false).state)

        val obbHit = Geometry2D.rayVsObb(
            origin = Vec2(0f, 10f),
            dir = Vec2(0f, -1f),
            maxDist = 15f,
            center = Vec2.ZERO,
            angleRad = 0f,
            halfLength = 1.6f,
            halfWidth = 1.1f
        )
        assertNotNull(obbHit)
        assertEquals(1f, obbHit!!.normal.y, 0.01f)
    }

    @Test
    fun garageUpgrades_andBattlefieldSimulationSmokeTest() {
        val profile = PlayerProfile(warBonds = 200)
        assertTrue(ProgressionCalculator.tryBuy(profile, UpgradeTrack.ENGINE_SPEED))
        assertEquals(50, profile.warBonds)
        assertFalse(ProgressionCalculator.tryBuy(profile, UpgradeTrack.ENGINE_SPEED))

        // Step 2 full seconds of real combat simulation in Mission 1
        val world = BattlefieldWorld(MissionCatalog.missions[0], profile, audioListener = null)
        for (frame in 0 until 120) {
            world.step(1f / 60f, moveStick = Vec2(0.2f, -0.9f), aimStick = Vec2(0f, -1f), fireHeld = frame % 20 == 0)
        }
        assertTrue("Player should move northward under drive stick", world.player.pos.y < MissionCatalog.missions[0].playerSpawn.y - 2f)
        assertTrue("Tread tracks should spawn while driving", world.activeTreadCount > 0)
    }
}
