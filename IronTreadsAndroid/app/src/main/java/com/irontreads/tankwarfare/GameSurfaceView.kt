package com.irontreads.tankwarfare

import android.content.Context
import android.graphics.Canvas
import android.view.MotionEvent
import android.view.SurfaceHolder
import android.view.SurfaceView
import com.irontreads.tankwarfare.audio.WarAudioEngine
import com.irontreads.tankwarfare.core.PlayerProfile
import com.irontreads.tankwarfare.core.ProgressionCalculator
import com.irontreads.tankwarfare.core.ShellKind
import com.irontreads.tankwarfare.core.UpgradeTrack
import com.irontreads.tankwarfare.core.Vec2
import com.irontreads.tankwarfare.data.ProgressionStore
import com.irontreads.tankwarfare.game.BattlefieldWorld
import com.irontreads.tankwarfare.game.MissionCatalog
import com.irontreads.tankwarfare.render.BattlefieldRenderer25D
import com.irontreads.tankwarfare.render.GarageHitboxes
import com.irontreads.tankwarfare.render.HudHitboxes
import kotlin.math.max

/**
 * 60 FPS hardware-accelerated SurfaceView managing the Command Garage screen, live 2.5D battlefield simulation,
 * simultaneous multi-touch dual joysticks, tactile buttons, and thermal-friendly frame pacing.
 */
class GameSurfaceView(context: Context) : SurfaceView(context), SurfaceHolder.Callback {

    private enum class ScreenMode { GARAGE, BATTLE }

    private val store = ProgressionStore(context)
    private val audio = WarAudioEngine()
    private val renderer = BattlefieldRenderer25D()
    private val hudHitboxes = HudHitboxes()
    private val garageHitboxes = GarageHitboxes()

    private val stateLock = Any()
    private var profile: PlayerProfile = store.load()
    private var mode: ScreenMode = ScreenMode.GARAGE
    private var world: BattlefieldWorld? = null
    private var rewardAwardedForCurrentMission = false
    private var showcaseAngleRad = 0.6f

    // Multi-touch pointer tracking
    private var leftStickPointerId = MotionEvent.INVALID_POINTER_ID
    private var rightStickPointerId = MotionEvent.INVALID_POINTER_ID
    private var firePointerId = MotionEvent.INVALID_POINTER_ID
    private var leftStickAxis = Vec2.ZERO
    private var rightStickAxis = Vec2.ZERO
    private var fireButtonHeld = false

    // Render loop & 60 FPS telemetry
    @Volatile private var loopRunning = false
    private var renderThread: Thread? = null
    private var smoothedFps = 60f
    private var smoothedFrameMs = 16.6f

    init {
        holder.addCallback(this)
        isFocusable = true
        isFocusableInTouchMode = true
    }

    fun onHostResume() {
        audio.start()
        if (holder.surface?.isValid == true) {
            startLoop()
        }
    }

    fun onHostPause() {
        stopLoop()
        audio.stop()
        synchronized(stateLock) {
            if (mode == ScreenMode.BATTLE) {
                world?.isPaused = true
            }
            resetTouchState()
            store.save(profile)
        }
    }

    fun handleBackPressed(): Boolean {
        synchronized(stateLock) {
            if (mode == ScreenMode.BATTLE) {
                val w = world ?: return false
                if (w.missionSummary != null) {
                    enterGarage()
                } else {
                    w.isPaused = !w.isPaused
                    resetTouchState()
                }
                return true
            }
        }
        return false
    }

    override fun surfaceCreated(holder: SurfaceHolder) {
        startLoop()
    }

    override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) {
        // Dimensions automatically picked up on each render frame
    }

    override fun surfaceDestroyed(holder: SurfaceHolder) {
        stopLoop()
    }

    private fun startLoop() {
        if (loopRunning) return
        loopRunning = true
        val thread = Thread({ runGameLoop() }, "IronTreadsGameLoop")
        thread.start()
        renderThread = thread
    }

    private fun stopLoop() {
        loopRunning = false
        try {
            renderThread?.join(350)
        } catch (_: InterruptedException) {
        }
        renderThread = null
    }

    private fun runGameLoop() {
        val targetFrameNs = 16_666_667L // Hard 60 FPS cap for Android battery & thermal management
        var lastTimeNs = System.nanoTime()

        while (loopRunning) {
            val frameStartNs = System.nanoTime()
            val dtSec = ((frameStartNs - lastTimeNs) / 1_000_000_000.0).toFloat().coerceIn(0.001f, 0.05f)
            lastTimeNs = frameStartNs

            stepSimulation(dtSec)
            drawCurrentFrame()

            val elapsedNs = System.nanoTime() - frameStartNs
            val sleepNs = targetFrameNs - elapsedNs
            if (sleepNs > 500_000L) {
                try {
                    Thread.sleep(sleepNs / 1_000_000L, (sleepNs % 1_000_000L).toInt())
                } catch (_: InterruptedException) {
                    break
                }
            }

            val totalNs = max(1L, System.nanoTime() - frameStartNs)
            val instMs = totalNs / 1_000_000f
            val instFps = (1000f / instMs).coerceAtMost(60f)
            smoothedFrameMs = smoothedFrameMs * 0.90f + instMs * 0.10f
            smoothedFps = smoothedFps * 0.90f + instFps * 0.10f
        }
    }

    private fun stepSimulation(dt: Float) {
        synchronized(stateLock) {
            if (mode == ScreenMode.GARAGE) {
                showcaseAngleRad += 0.55f * dt
                audio.updateListenerAndEngine(Vec2.ZERO, activeInBattle = false, speedNorm = 0f, turnNorm = 0f)
                return
            }

            val w = world ?: return
            val autoFire = rightStickAxis.magnitude >= 0.84f
            w.step(dt, leftStickAxis, rightStickAxis, fireHeld = fireButtonHeld || autoFire)

            val summary = w.missionSummary
            if (summary != null && !rewardAwardedForCurrentMission) {
                rewardAwardedForCurrentMission = true
                profile.warBonds += summary.totalEarned
                if (summary.victory && summary.missionIndex > profile.highestCompletedMission) {
                    profile.highestCompletedMission = summary.missionIndex
                }
                store.save(profile)
                resetTouchState()
            }

            val activeEngine = !w.isPaused && summary == null && w.player.isAlive
            audio.updateListenerAndEngine(
                cameraPos = w.cameraPos,
                activeInBattle = activeEngine,
                speedNorm = w.player.speedNormalized,
                turnNorm = w.player.turnNormalized
            )
        }
    }

    private fun drawCurrentFrame() {
        val surface = holder.surface
        if (surface == null || !surface.isValid) return

        val canvas: Canvas? = try {
            holder.lockHardwareCanvas()
        } catch (_: Throwable) {
            try {
                holder.lockCanvas()
            } catch (_: Throwable) {
                null
            }
        }
        if (canvas == null) return

        try {
            synchronized(stateLock) {
                if (mode == ScreenMode.GARAGE) {
                    renderer.renderGarage(canvas, canvas.width, canvas.height, profile, showcaseAngleRad, garageHitboxes)
                } else {
                    val w = world
                    if (w != null) {
                        renderer.renderBattlefield(
                            canvas,
                            canvas.width,
                            canvas.height,
                            w,
                            leftStickAxis,
                            rightStickAxis,
                            smoothedFps,
                            smoothedFrameMs,
                            hudHitboxes
                        )
                    }
                }
            }
        } finally {
            try {
                holder.unlockCanvasAndPost(canvas)
            } catch (_: Throwable) {
            }
        }
    }

    override fun onTouchEvent(event: MotionEvent): Boolean {
        val actionMasked = event.actionMasked
        val actionIdx = event.actionIndex

        synchronized(stateLock) {
            if (mode == ScreenMode.GARAGE) {
                if (actionMasked == MotionEvent.ACTION_DOWN) {
                    handleGarageTap(event.x, event.y)
                }
                return true
            }

            val w = world ?: return true

            // Modal overlays (Result or Pause) consume taps exclusively
            if (w.missionSummary != null) {
                if (actionMasked == MotionEvent.ACTION_DOWN) {
                    handleResultTap(event.x, event.y, w)
                }
                return true
            }
            if (w.isPaused) {
                if (actionMasked == MotionEvent.ACTION_DOWN) {
                    handlePauseTap(event.x, event.y, w)
                }
                return true
            }

            when (actionMasked) {
                MotionEvent.ACTION_DOWN, MotionEvent.ACTION_POINTER_DOWN -> {
                    val pid = event.getPointerId(actionIdx)
                    val x = event.getX(actionIdx)
                    val y = event.getY(actionIdx)
                    handleBattlePointerDown(pid, x, y, w)
                }
                MotionEvent.ACTION_MOVE -> {
                    for (i in 0 until event.pointerCount) {
                        val pid = event.getPointerId(i)
                        val x = event.getX(i)
                        val y = event.getY(i)
                        if (pid == leftStickPointerId) {
                            leftStickAxis = computeStickAxis(x, y, hudHitboxes.leftStickCenter, hudHitboxes.stickRadius)
                        } else if (pid == rightStickPointerId) {
                            rightStickAxis = computeStickAxis(x, y, hudHitboxes.rightStickCenter, hudHitboxes.stickRadius)
                        }
                    }
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_POINTER_UP -> {
                    val pid = event.getPointerId(actionIdx)
                    releaseBattlePointer(pid)
                }
                MotionEvent.ACTION_CANCEL -> {
                    resetTouchState()
                }
            }
        }
        return true
    }

    private fun handleGarageTap(x: Float, y: Float) {
        if (garageHitboxes.camoBtn.contains(x, y)) {
            profile.camoIndex = (profile.camoIndex + 1) % ProgressionCalculator.camoThemes.size
            store.save(profile)
            return
        }
        if (garageHitboxes.shellBtn.contains(x, y)) {
            profile.startingShell = if (profile.startingShell == ShellKind.ARMOR_PIERCING) {
                ShellKind.HIGH_EXPLOSIVE
            } else {
                ShellKind.ARMOR_PIERCING
            }
            store.save(profile)
            return
        }
        val tracks = UpgradeTrack.values()
        for (i in tracks.indices) {
            if (garageHitboxes.upgradeBtns[i].contains(x, y)) {
                if (ProgressionCalculator.tryBuy(profile, tracks[i])) {
                    store.save(profile)
                }
                return
            }
        }
        for (i in MissionCatalog.missions.indices) {
            if (garageHitboxes.missionBtns[i].contains(x, y)) {
                launchMission(i)
                return
            }
        }
    }

    private fun handleBattlePointerDown(pid: Int, x: Float, y: Float, w: BattlefieldWorld) {
        if (hudHitboxes.pauseBtn.contains(x, y)) {
            w.isPaused = true
            resetTouchState()
            return
        }
        if (hudHitboxes.shellBtn.contains(x, y)) {
            w.togglePlayerShell()
            return
        }
        if (hudHitboxes.fireBtn.contains(x, y) && firePointerId == MotionEvent.INVALID_POINTER_ID) {
            firePointerId = pid
            fireButtonHeld = true
            return
        }

        // Capture Left Stick (left half of screen) or Right Stick (right half of screen)
        val stickCatchR = hudHitboxes.stickRadius * 1.95f
        val distLeft = Vec2.distance(Vec2(x, y), hudHitboxes.leftStickCenter)
        val distRight = Vec2.distance(Vec2(x, y), hudHitboxes.rightStickCenter)

        if (distLeft <= stickCatchR && leftStickPointerId == MotionEvent.INVALID_POINTER_ID) {
            leftStickPointerId = pid
            leftStickAxis = computeStickAxis(x, y, hudHitboxes.leftStickCenter, hudHitboxes.stickRadius)
        } else if (distRight <= stickCatchR && rightStickPointerId == MotionEvent.INVALID_POINTER_ID) {
            rightStickPointerId = pid
            rightStickAxis = computeStickAxis(x, y, hudHitboxes.rightStickCenter, hudHitboxes.stickRadius)
        } else if (x < width * 0.45f && leftStickPointerId == MotionEvent.INVALID_POINTER_ID) {
            leftStickPointerId = pid
            leftStickAxis = computeStickAxis(x, y, hudHitboxes.leftStickCenter, hudHitboxes.stickRadius)
        } else if (x >= width * 0.55f && rightStickPointerId == MotionEvent.INVALID_POINTER_ID) {
            rightStickPointerId = pid
            rightStickAxis = computeStickAxis(x, y, hudHitboxes.rightStickCenter, hudHitboxes.stickRadius)
        }
    }

    private fun releaseBattlePointer(pid: Int) {
        if (pid == leftStickPointerId) {
            leftStickPointerId = MotionEvent.INVALID_POINTER_ID
            leftStickAxis = Vec2.ZERO
        }
        if (pid == rightStickPointerId) {
            rightStickPointerId = MotionEvent.INVALID_POINTER_ID
            rightStickAxis = Vec2.ZERO
        }
        if (pid == firePointerId) {
            firePointerId = MotionEvent.INVALID_POINTER_ID
            fireButtonHeld = false
        }
    }

    private fun handlePauseTap(x: Float, y: Float, w: BattlefieldWorld) {
        when {
            hudHitboxes.resumeBtn.contains(x, y) -> w.isPaused = false
            hudHitboxes.retryBtn.contains(x, y) -> launchMission(w.mission.index)
            hudHitboxes.garageBtn.contains(x, y) -> enterGarage()
        }
    }

    private fun handleResultTap(x: Float, y: Float, w: BattlefieldWorld) {
        when {
            !hudHitboxes.nextMissionBtn.isEmpty && hudHitboxes.nextMissionBtn.contains(x, y) -> {
                launchMission((w.mission.index + 1).coerceAtMost(MissionCatalog.missions.lastIndex))
            }
            hudHitboxes.retryBtn.contains(x, y) -> launchMission(w.mission.index)
            hudHitboxes.garageBtn.contains(x, y) -> enterGarage()
        }
    }

    private fun launchMission(index: Int) {
        val spec = MissionCatalog.missions[index.coerceIn(0, MissionCatalog.missions.lastIndex)]
        world = BattlefieldWorld(spec, profile, audio)
        rewardAwardedForCurrentMission = false
        mode = ScreenMode.BATTLE
        resetTouchState()
    }

    private fun enterGarage() {
        world = null
        mode = ScreenMode.GARAGE
        resetTouchState()
    }

    private fun resetTouchState() {
        leftStickPointerId = MotionEvent.INVALID_POINTER_ID
        rightStickPointerId = MotionEvent.INVALID_POINTER_ID
        firePointerId = MotionEvent.INVALID_POINTER_ID
        leftStickAxis = Vec2.ZERO
        rightStickAxis = Vec2.ZERO
        fireButtonHeld = false
    }

    private fun computeStickAxis(touchX: Float, touchY: Float, center: Vec2, radius: Float): Vec2 {
        val dx = (touchX - center.x) / max(1f, radius)
        val dy = (touchY - center.y) / max(1f, radius)
        val v = Vec2(dx, dy)
        val mag = v.magnitude
        if (mag < 0.12f) return Vec2.ZERO
        val clamped = if (mag > 1f) v / mag else v
        val remapped = ((clamped.magnitude - 0.12f) / 0.88f).coerceIn(0f, 1f)
        return clamped.normalized() * remapped
    }
}
