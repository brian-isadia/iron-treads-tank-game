package com.irontreads.tankwarfare.render

import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Path
import android.graphics.RectF
import android.graphics.Typeface
import com.irontreads.tankwarfare.core.CoverKind
import com.irontreads.tankwarfare.core.CoverStage
import com.irontreads.tankwarfare.core.PlayerProfile
import com.irontreads.tankwarfare.core.ProgressionCalculator
import com.irontreads.tankwarfare.core.ShellKind
import com.irontreads.tankwarfare.core.TankAiState
import com.irontreads.tankwarfare.core.UpgradeTrack
import com.irontreads.tankwarfare.core.Vec2
import com.irontreads.tankwarfare.game.BattlefieldWorld
import com.irontreads.tankwarfare.game.CoverObstacle
import com.irontreads.tankwarfare.game.MissionCatalog
import com.irontreads.tankwarfare.game.TankEntity
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.min
import kotlin.math.roundToInt
import kotlin.math.sin

class HudHitboxes {
    val pauseBtn = RectF()
    val fireBtn = RectF()
    val shellBtn = RectF()
    val resumeBtn = RectF()
    val retryBtn = RectF()
    val garageBtn = RectF()
    val nextMissionBtn = RectF()

    var leftStickCenter = Vec2.ZERO
    var rightStickCenter = Vec2.ZERO
    var stickRadius = 110f
}

class GarageHitboxes {
    val upgradeBtns = Array(4) { RectF() }
    val camoBtn = RectF()
    val shellBtn = RectF()
    val missionBtns = Array(3) { RectF() }
}

/**
 * Hardware-accelerated 2.5D top-down Canvas renderer (zero allocations during combat render frames).
 * Draws extruded 2.5D walls, cast directional shadows, sloped tank hulls with recoil turrets,
 * fading dirt tracks, cover-clipped Fog of War vision cones, dual-stick mobile HUD, and Command Garage.
 */
class BattlefieldRenderer25D {

    private val fillPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }
    private val strokePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE }
    private val textPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        typeface = Typeface.create(Typeface.MONOSPACE, Typeface.BOLD)
    }
    private val visionPath = Path()
    private val tempRect = RectF()

    // Cached static dirt terrain patch seeds for zero-GC ground detail
    private val patchX = FloatArray(44) { ((it * 37 % 89) - 44).toFloat() }
    private val patchY = FloatArray(44) { ((it * 53 % 67) - 33).toFloat() }
    private val patchR = FloatArray(44) { 1.4f + (it % 5) * 0.7f }

    fun renderBattlefield(
        canvas: Canvas,
        width: Int,
        height: Int,
        world: BattlefieldWorld,
        leftStickAxis: Vec2,
        rightStickAxis: Vec2,
        fps: Float,
        frameMs: Float,
        hitboxes: HudHitboxes
    ) {
        val w = width.toFloat()
        val h = height.toFloat()
        val ppm = (min(w, h) / 25.5f).coerceIn(22f, 64f) // Pixels per battlefield meter

        val camX = world.cameraPos.x + world.cameraShakeOffset.x
        val camY = world.cameraPos.y + world.cameraShakeOffset.y

        canvas.drawColor(0xFF1A1E1A.toInt())

        // --- WORLD SPACE (2.5D Top-Down with vertical Y-extrusion) ---
        canvas.save()
        canvas.translate(w * 0.5f - camX * ppm, h * 0.5f - camY * ppm)

        drawBattlefieldGround(canvas, world, ppm)
        drawTreadMarks(canvas, world, ppm)
        drawVisionOverlay(canvas, world, ppm)
        drawRubbleCovers(canvas, world, ppm)

        // Draw alive extruded cover + tanks sorted back-to-front by Y for authentic 2.5D overlap!
        drawExtrudedCoversAndTanks(canvas, world, ppm)
        drawProjectiles(canvas, world, ppm)
        drawParticles(canvas, world, ppm)
        drawSoundPings(canvas, world, ppm)
        drawFloatingCallouts(canvas, world, ppm)

        canvas.restore()

        // --- SCREEN SPACE HUD & DUAL JOYSTICKS ---
        drawCombatHud(canvas, w, h, world, leftStickAxis, rightStickAxis, fps, frameMs, hitboxes)
    }

    private fun drawBattlefieldGround(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        val hw = world.arenaHalfW * ppm
        val hh = world.arenaHalfH * ppm

        // Muddy battlefield dirt surface
        fillPaint.color = 0xFF4B4335.toInt()
        canvas.drawRect(-hw, -hh, hw, hh, fillPaint)

        // Subtle dirt/mud texture patches
        fillPaint.color = 0x24332C21
        for (i in patchX.indices) {
            val px = patchX[i] * ppm
            val py = patchY[i] * ppm
            if (px in -hw..hw && py in -hh..hh) {
                canvas.drawCircle(px, py, patchR[i] * ppm, fillPaint)
            }
        }

        // Subtle tactical range grid lines (every 8m)
        strokePaint.color = 0x18FFFFFF
        strokePaint.strokeWidth = 1.5f
        val step = 8f * ppm
        var gx = -hw
        while (gx <= hw) {
            canvas.drawLine(gx, -hh, gx, hh, strokePaint)
            gx += step
        }
        var gy = -hh
        while (gy <= hh) {
            canvas.drawLine(-hw, gy, hw, gy, strokePaint)
            gy += step
        }

        // Perimeter concrete fortifications (extruded 2.5D)
        val wallThick = 1.2f * ppm
        fillPaint.color = 0xFF5C6063.toInt()
        canvas.drawRect(-hw - wallThick, -hh - wallThick, hw + wallThick, -hh + wallThick * 0.5f, fillPaint)
        canvas.drawRect(-hw - wallThick, hh - wallThick * 0.5f, hw + wallThick, hh + wallThick, fillPaint)
        canvas.drawRect(-hw - wallThick, -hh, -hw + wallThick * 0.5f, hh, fillPaint)
        canvas.drawRect(hw - wallThick * 0.5f, -hh, hw + wallThick, hh, fillPaint)

        strokePaint.color = 0xFF2B2E30.toInt()
        strokePaint.strokeWidth = 3f
        canvas.drawRect(-hw, -hh, hw, hh, strokePaint)
    }

    private fun drawTreadMarks(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        val markW = 0.72f * ppm
        val markH = 0.34f * ppm
        for (t in world.treadMarks) {
            if (!t.active) continue
            val alpha = ((t.life / t.maxLife).coerceIn(0f, 1f) * 125f).toInt()
            if (alpha <= 4) continue
            fillPaint.color = Color.argb(alpha, 34, 27, 19)
            canvas.save()
            canvas.translate(t.x * ppm, t.y * ppm)
            canvas.rotate((t.angleRad * 180.0 / PI).toFloat())
            canvas.drawRect(-markW * 0.5f, -markH * 0.5f, markW * 0.5f, markH * 0.5f, fillPaint)
            canvas.restore()
        }
    }

    private fun drawVisionOverlay(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        visionPath.reset()
        for (i in 0 until world.visionRayCount) {
            val sx = world.visionPolyX[i] * ppm
            val sy = world.visionPolyY[i] * ppm
            if (i == 0) visionPath.moveTo(sx, sy) else visionPath.lineTo(sx, sy)
        }
        visionPath.close()

        fillPaint.color = 0x1652E5A8
        canvas.drawPath(visionPath, fillPaint)

        strokePaint.color = 0x4566FFBE
        strokePaint.strokeWidth = 2.2f
        canvas.drawPath(visionPath, strokePaint)
    }

    private fun drawRubbleCovers(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        for (c in world.covers) {
            if (c.isAlive) continue
            val l = (c.x - c.halfW) * ppm
            val t = (c.y - c.halfH) * ppm
            val r = (c.x + c.halfW) * ppm
            val b = (c.y + c.halfH) * ppm
            fillPaint.color = 0x99423B35.toInt()
            canvas.drawRect(l, t, r, b, fillPaint)
            fillPaint.color = 0xBB2E2925.toInt()
            canvas.drawCircle(c.x * ppm - c.halfW * 0.3f * ppm, c.y * ppm, 0.35f * ppm, fillPaint)
            canvas.drawCircle(c.x * ppm + c.halfW * 0.4f * ppm, c.y * ppm + 0.2f * ppm, 0.28f * ppm, fillPaint)
        }
    }

    private fun drawExtrudedCoversAndTanks(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        // Draw intact cover obstacles with 2.5D top + front extruded wall faces & shadows
        for (c in world.covers) {
            if (!c.isAlive) continue
            drawExtrudedCover(canvas, c, ppm)
        }

        // Draw enemies (respecting Fog of War visibilityAlpha)
        for (e in world.enemies) {
            if (e.visibilityAlpha > 0.04f || !e.isAlive) {
                drawTank25D(canvas, e, ppm, if (e.isAlive) e.visibilityAlpha else 0.85f)
            }
        }

        // Draw player tank
        drawTank25D(canvas, world.player, ppm, 1.0f)
    }

    private fun drawExtrudedCover(canvas: Canvas, c: CoverObstacle, ppm: Float) {
        val heightFactor = when (c.model.stage) {
            CoverStage.INTACT -> 1.0f
            CoverStage.DAMAGED -> 0.72f
            CoverStage.CRITICAL -> 0.42f
            CoverStage.DESTROYED -> 0f
        }
        val extrudePx = c.model.kind.heightMeters * heightFactor * ppm * 0.48f
        val l = (c.x - c.halfW) * ppm
        val t = (c.y - c.halfH) * ppm
        val r = (c.x + c.halfW) * ppm
        val b = (c.y + c.halfH) * ppm

        // Ground shadow
        fillPaint.color = 0x55000000
        canvas.drawRect(l + extrudePx * 0.45f, t + extrudePx * 0.35f, r + extrudePx * 0.55f, b + extrudePx * 0.45f, fillPaint)

        val (topColor, frontColor) = when (c.model.kind) {
            CoverKind.WOODEN_CRATE -> 0xFFA6784B.toInt() to 0xFF7A532F.toInt()
            CoverKind.SANDBAGS -> 0xFFC4B38A.toInt() to 0xFF96855E.toInt()
            CoverKind.BRICK_WALL -> 0xFFA85545.toInt() to 0xFF78372B.toInt()
        }

        // Front extruded 2.5D vertical face
        fillPaint.color = if (c.hitFlashTimer > 0f) 0xFFFFFFFF.toInt() else frontColor
        canvas.drawRect(l, b - extrudePx, r, b, fillPaint)

        // Elevated roof face
        fillPaint.color = if (c.hitFlashTimer > 0f) 0xFFFFF8E1.toInt() else topColor
        canvas.drawRect(l, t - extrudePx, r, b - extrudePx, fillPaint)

        // Detail lines (crate X-brace, brick mortar, or sandbag seams)
        strokePaint.color = 0x55221810
        strokePaint.strokeWidth = 2f
        canvas.drawRect(l, t - extrudePx, r, b - extrudePx, strokePaint)
        if (c.model.kind == CoverKind.WOODEN_CRATE) {
            canvas.drawLine(l, t - extrudePx, r, b - extrudePx, strokePaint)
            canvas.drawLine(r, t - extrudePx, l, b - extrudePx, strokePaint)
        } else if (c.model.kind == CoverKind.BRICK_WALL) {
            val midY = (t + b) * 0.5f - extrudePx
            canvas.drawLine(l, midY, r, midY, strokePaint)
        }

        // Damage crack lines on Damaged/Critical cover
        if (c.model.stage == CoverStage.DAMAGED || c.model.stage == CoverStage.CRITICAL) {
            strokePaint.color = 0xCC1E1612.toInt()
            strokePaint.strokeWidth = 2.6f
            val cx = c.x * ppm
            val cy = c.y * ppm - extrudePx
            canvas.drawLine(cx - 0.4f * ppm, cy - 0.3f * ppm, cx + 0.1f * ppm, cy + 0.25f * ppm, strokePaint)
            canvas.drawLine(cx + 0.1f * ppm, cy + 0.25f * ppm, cx + 0.5f * ppm, cy - 0.15f * ppm, strokePaint)
        }
    }

    private fun drawTank25D(canvas: Canvas, tank: TankEntity, ppm: Float, alpha01: Float) {
        val alphaInt = (alpha01.coerceIn(0f, 1f) * 255f).toInt()
        val px = tank.pos.x * ppm
        val py = tank.pos.y * ppm
        val hl = tank.halfLength * ppm
        val hw = tank.halfWidth * ppm
        val hullLift = 0.28f * tank.scale * ppm
        val turretLift = 0.56f * tank.scale * ppm

        // 1. Directional ground shadow
        canvas.save()
        canvas.translate(px + hullLift * 0.6f, py + hullLift * 0.5f)
        canvas.rotate((tank.hullAngleRad * 180.0 / PI).toFloat())
        fillPaint.color = Color.argb((alphaInt * 0.38f).toInt(), 0, 0, 0)
        tempRect.set(-hl, -hw * 1.05f, hl, hw * 1.05f)
        canvas.drawRoundRect(tempRect, 6f, 6f, fillPaint)
        canvas.restore()

        // 2. Hull + Steel Treads (rotated by hullAngleRad)
        canvas.save()
        canvas.translate(px, py - hullLift * 0.35f)
        canvas.rotate((tank.hullAngleRad * 180.0 / PI).toFloat())

        // Left & right caterpillar tracks
        val trackThick = hw * 0.38f
        fillPaint.color = withAlpha(0xFF212324.toInt(), alphaInt)
        canvas.drawRect(-hl * 1.04f, -hw * 1.08f, hl * 1.04f, -hw * 1.08f + trackThick, fillPaint)
        canvas.drawRect(-hl * 1.04f, hw * 1.08f - trackThick, hl * 1.04f, hw * 1.08f, fillPaint)

        // Main armored hull chassis
        val hullCol = when {
            !tank.isAlive -> 0xFF2B2B2B.toInt()
            tank.hitFlashTimer > 0f -> 0xFFFFFFFF.toInt()
            else -> tank.hullColor
        }
        fillPaint.color = withAlpha(hullCol, alphaInt)
        tempRect.set(-hl * 0.94f, -hw * 0.78f, hl * 0.96f, hw * 0.78f)
        canvas.drawRoundRect(tempRect, 5f, 5f, fillPaint)

        // Sloped front glacis plate highlight (shows hull facing clearly for armor angling!)
        fillPaint.color = withAlpha(lightenColor(hullCol, 1.24f), alphaInt)
        canvas.drawRect(hl * 0.56f, -hw * 0.72f, hl * 0.95f, hw * 0.72f, fillPaint)

        // Rear engine deck grille
        fillPaint.color = withAlpha(0xFF1E201E.toInt(), alphaInt)
        canvas.drawRect(-hl * 0.86f, -hw * 0.52f, -hl * 0.48f, hw * 0.52f, fillPaint)

        strokePaint.color = Color.argb((alphaInt * 0.75f).toInt(), 18, 20, 18)
        strokePaint.strokeWidth = 2f
        canvas.drawRoundRect(tempRect, 5f, 5f, strokePaint)
        canvas.restore()

        // 3. Independent Turret & Recoil Cannon Barrel (rotated by turretAngleRad, lifted in 2.5D)
        canvas.save()
        canvas.translate(px, py - turretLift)
        canvas.rotate((tank.turretAngleRad * 180.0 / PI).toFloat())

        val recoilPx = tank.barrelRecoil * ppm
        val barrelLen = 1.95f * tank.scale * ppm
        val barrelHalfW = 0.16f * tank.scale * ppm

        // Cannon barrel + muzzle brake
        fillPaint.color = withAlpha(if (tank.isAlive) 0xFF333738.toInt() else 0xFF1D1D1D.toInt(), alphaInt)
        canvas.drawRect(0.2f * ppm - recoilPx, -barrelHalfW, barrelLen - recoilPx, barrelHalfW, fillPaint)
        fillPaint.color = withAlpha(0xFF202224.toInt(), alphaInt)
        canvas.drawRect(barrelLen - 0.25f * ppm - recoilPx, -barrelHalfW * 1.45f, barrelLen + 0.08f * ppm - recoilPx, barrelHalfW * 1.45f, fillPaint)

        // Turret housing
        val tCol = when {
            !tank.isAlive -> 0xFF262626.toInt()
            tank.hitFlashTimer > 0f -> 0xFFFFFFFF.toInt()
            else -> tank.turretColor
        }
        val tLen = hl * 0.58f
        val tWid = hw * 0.62f
        fillPaint.color = withAlpha(tCol, alphaInt)
        tempRect.set(-tLen * 0.95f, -tWid, tLen * 0.95f, tWid)
        canvas.drawRoundRect(tempRect, 7f, 7f, fillPaint)
        strokePaint.color = Color.argb((alphaInt * 0.8f).toInt(), 20, 22, 20)
        strokePaint.strokeWidth = 2f
        canvas.drawRoundRect(tempRect, 7f, 7f, strokePaint)

        // Commander hatch cupola
        fillPaint.color = withAlpha(lightenColor(tCol, 1.18f), alphaInt)
        canvas.drawCircle(-tLen * 0.22f, -tWid * 0.24f, tWid * 0.34f, fillPaint)
        canvas.restore()

        // 4. Overhead Enemy Health Bar & Tactical AI State Badge
        if (!tank.isPlayer && tank.isAlive && alpha01 > 0.15f) {
            val barW = 2.6f * ppm
            val barH = 0.24f * ppm
            val barY = py - hw * 1.75f - turretLift
            fillPaint.color = Color.argb((alphaInt * 0.85f).toInt(), 18, 20, 22)
            canvas.drawRect(px - barW * 0.5f, barY, px + barW * 0.5f, barY + barH, fillPaint)

            val hpCol = if (tank.healthRatio < 0.25f) 0xFFFF5252.toInt() else 0xFFE53935.toInt()
            fillPaint.color = withAlpha(hpCol, alphaInt)
            canvas.drawRect(px - barW * 0.5f + 2f, barY + 2f, px - barW * 0.5f + 2f + (barW - 4f) * tank.healthRatio, barY + barH - 2f, fillPaint)

            val stateTag = when (tank.aiState) {
                TankAiState.PATROL -> "PATROL"
                TankAiState.ALERT_INVESTIGATE -> "ALERT!"
                TankAiState.ENGAGE -> "ENGAGE"
                TankAiState.RETREAT_TAKE_COVER -> "RETREAT"
            }
            textPaint.textSize = (0.46f * ppm).coerceIn(13f, 22f)
            textPaint.textAlign = Paint.Align.CENTER
            textPaint.color = withAlpha(if (tank.aiState == TankAiState.RETREAT_TAKE_COVER) 0xFFFFCC80.toInt() else 0xFFE0E0E0.toInt(), alphaInt)
            canvas.drawText(stateTag, px, barY - 5f, textPaint)
        }
    }

    private fun drawProjectiles(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        for (p in world.projectiles) {
            if (!p.active) continue
            val isHe = p.spec.kind == ShellKind.HIGH_EXPLOSIVE
            // Visible ballistic height arc on HE shells
            val arcNorm = (p.traveledDist / p.spec.maxRange).coerceIn(0f, 1f)
            val arcLiftPx = if (isHe) sin(arcNorm * PI).toFloat() * 1.8f * ppm else 0.45f * ppm

            val x1 = p.prevPos.x * ppm
            val y1 = p.prevPos.y * ppm - arcLiftPx
            val x2 = p.pos.x * ppm
            val y2 = p.pos.y * ppm - arcLiftPx

            // Tracer trail
            strokePaint.color = if (isHe) 0xCCFF6D00.toInt() else 0xCCFFEE58.toInt()
            strokePaint.strokeWidth = if (isHe) 7f else 4.5f
            canvas.drawLine(x1, y1, x2, y2, strokePaint)

            // Glowing shell core
            fillPaint.color = if (isHe) 0xFFFF8A65.toInt() else 0xFFFFFFFF.toInt()
            canvas.drawCircle(x2, y2, if (isHe) 0.24f * ppm else 0.16f * ppm, fillPaint)
        }
    }

    private fun drawParticles(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        for (pt in world.particles) {
            if (!pt.active) continue
            val alpha = ((pt.life / pt.maxLife).coerceIn(0f, 1f) * 235f).toInt()
            val sx = pt.x * ppm
            val sy = pt.y * ppm - pt.z * ppm * 0.45f
            fillPaint.color = withAlpha(pt.color, alpha)
            canvas.drawCircle(sx, sy, pt.size * ppm * (0.5f + 0.5f * (pt.life / pt.maxLife)), fillPaint)
        }
    }

    private fun drawSoundPings(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        for (s in world.soundPings) {
            if (!s.active) continue
            val progress = 1f - (s.life / s.maxLife).coerceIn(0f, 1f)
            val alpha = ((1f - progress) * 220f).toInt()
            val radius = (1.2f + progress * 4.5f) * ppm
            strokePaint.color = Color.argb(alpha, 255, 65, 55)
            strokePaint.strokeWidth = 4.5f
            canvas.drawCircle(s.x * ppm, s.y * ppm, radius, strokePaint)
        }
    }

    private fun drawFloatingCallouts(canvas: Canvas, world: BattlefieldWorld, ppm: Float) {
        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = (0.68f * ppm).coerceIn(22f, 34f)
        for (c in world.callouts) {
            if (!c.active) continue
            val alpha = ((c.life / c.maxLife).coerceIn(0f, 1f) * 255f).toInt()
            val sx = c.x * ppm
            val sy = c.y * ppm - 1.2f * ppm
            textPaint.color = Color.argb(alpha, 0, 0, 0)
            canvas.drawText(c.text, sx + 2f, sy + 2f, textPaint)
            textPaint.color = withAlpha(c.color, alpha)
            canvas.drawText(c.text, sx, sy, textPaint)
        }
    }

    private fun drawCombatHud(
        canvas: Canvas,
        w: Float,
        h: Float,
        world: BattlefieldWorld,
        leftStickAxis: Vec2,
        rightStickAxis: Vec2,
        fps: Float,
        frameMs: Float,
        hb: HudHitboxes
    ) {
        val pad = min(w, h) * 0.032f

        // Top-Left: Mission Title & Player Armor/HP Bar
        textPaint.textAlign = Paint.Align.LEFT
        textPaint.textSize = (h * 0.030f).coerceIn(20f, 32f)
        textPaint.color = 0xFFEED37B.toInt()
        canvas.drawText(world.mission.title.uppercase(), pad, pad + textPaint.textSize, textPaint)

        val barX = pad
        val barY = pad + textPaint.textSize + 10f
        val barW = w * 0.25f
        val barH = (h * 0.034f).coerceIn(22f, 34f)
        fillPaint.color = 0xCC14181B.toInt()
        tempRect.set(barX, barY, barX + barW, barY + barH)
        canvas.drawRoundRect(tempRect, 6f, 6f, fillPaint)

        val hpColor = when {
            world.player.healthRatio > 0.5f -> 0xFF4CAF50.toInt()
            world.player.healthRatio > 0.25f -> 0xFFFFB300.toInt()
            else -> 0xFFE53935.toInt()
        }
        fillPaint.color = hpColor
        tempRect.set(barX + 3f, barY + 3f, barX + 3f + (barW - 6f) * world.player.healthRatio, barY + barH - 3f)
        canvas.drawRoundRect(tempRect, 4f, 4f, fillPaint)

        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = barH * 0.62f
        textPaint.color = Color.WHITE
        canvas.drawText(
            "HP ${world.player.health.roundToInt()} / ${world.player.maxHealth.roundToInt()}  |  ARMOR ${world.player.frontArmorMm.roundToInt()}mm",
            barX + barW * 0.5f,
            barY + barH * 0.72f,
            textPaint
        )

        // Top-Center: Hostiles Objective Counter
        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = (h * 0.032f).coerceIn(22f, 34f)
        textPaint.color = Color.WHITE
        canvas.drawText("HOSTILES: ${world.enemiesDestroyed} / ${world.totalEnemies}", w * 0.5f, pad + textPaint.textSize, textPaint)

        // Top-Right: Pause Button + Phase 5 Android Telemetry Bar
        val pauseW = w * 0.095f
        val pauseH = (h * 0.062f).coerceIn(42f, 62f)
        hb.pauseBtn.set(w - pad - pauseW, pad, w - pad, pad + pauseH)
        drawButton(canvas, hb.pauseBtn, "PAUSE", 0xCC28323B.toInt(), pauseH * 0.38f)

        val memMb = (Runtime.getRuntime().totalMemory() - Runtime.getRuntime().freeMemory()) / (1024f * 1024f)
        textPaint.textAlign = Paint.Align.RIGHT
        textPaint.textSize = (h * 0.021f).coerceIn(15f, 22f)
        textPaint.color = 0xCC9BE6B0.toInt()
        canvas.drawText(
            "FPS ${fps.roundToInt()} (${String.format("%.1f", frameMs)}ms) | Shells:${world.activeProjectileCount} Treads:${world.activeTreadCount} | ${String.format("%.1f", memMb)}MB",
            w - pad,
            hb.pauseBtn.bottom + textPaint.textSize + 8f,
            textPaint
        )

        // Bottom Dual Virtual Joysticks
        val stickRadius = (min(w, h) * 0.145f).coerceIn(84f, 155f)
        hb.stickRadius = stickRadius
        hb.leftStickCenter = Vec2(pad + stickRadius * 1.15f, h - pad - stickRadius * 1.10f)
        hb.rightStickCenter = Vec2(w - pad - stickRadius * 1.15f, h - pad - stickRadius * 1.10f)

        drawJoystick(canvas, hb.leftStickCenter, stickRadius, leftStickAxis, "DRIVE", 0xB890CAF9.toInt(), showAutoFireRing = false)
        drawJoystick(canvas, hb.rightStickCenter, stickRadius, rightStickAxis, "AIM", 0xC8FF8A65.toInt(), showAutoFireRing = true)

        // Fire Button + Reload Progress Arc & AP/HE Toggle next to Right Stick
        val btnDiam = stickRadius * 1.05f
        val fireCx = hb.rightStickCenter.x - stickRadius * 2.05f
        val fireCy = hb.rightStickCenter.y + stickRadius * 0.18f
        hb.fireBtn.set(fireCx - btnDiam * 0.5f, fireCy - btnDiam * 0.5f, fireCx + btnDiam * 0.5f, fireCy + btnDiam * 0.5f)

        fillPaint.color = if (world.player.reloadTimer <= 0f) 0xDDD32F2F.toInt() else 0xAA6D2222.toInt()
        canvas.drawOval(hb.fireBtn, fillPaint)
        strokePaint.color = 0xFFFFCA28.toInt()
        strokePaint.strokeWidth = 7f
        canvas.drawArc(hb.fireBtn, -90f, 360f * world.player.reloadProgress, false, strokePaint)
        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = btnDiam * 0.24f
        textPaint.color = Color.WHITE
        canvas.drawText(if (world.player.reloadTimer <= 0f) "FIRE" else "LOAD", fireCx, fireCy + textPaint.textSize * 0.35f, textPaint)

        // Shell Toggle Button (AP / HE)
        val shellW = btnDiam * 1.1f
        val shellH = btnDiam * 0.62f
        val shellCx = fireCx
        val shellCy = fireCy - btnDiam * 0.96f
        hb.shellBtn.set(shellCx - shellW * 0.5f, shellCy - shellH * 0.5f, shellCx + shellW * 0.5f, shellCy + shellH * 0.5f)
        val isHe = world.player.activeShell == ShellKind.HIGH_EXPLOSIVE
        drawButton(
            canvas,
            hb.shellBtn,
            if (isHe) "HE SPLASH" else "AP PIERCE",
            if (isHe) 0xDDE65100.toInt() else 0xDD1E4E79.toInt(),
            shellH * 0.32f
        )

        // Pause Overlay
        if (world.isPaused && world.missionSummary == null) {
            drawPauseOverlay(canvas, w, h, hb)
        }

        // Victory / Defeat Result Overlay
        world.missionSummary?.let { summary ->
            drawResultOverlay(canvas, w, h, summary, hb)
        }
    }

    private fun drawJoystick(
        canvas: Canvas,
        center: Vec2,
        radius: Float,
        axis: Vec2,
        caption: String,
        knobColor: Int,
        showAutoFireRing: Boolean
    ) {
        fillPaint.color = 0x2EFFFFFF
        canvas.drawCircle(center.x, center.y, radius, fillPaint)
        strokePaint.color = 0x66FFFFFF
        strokePaint.strokeWidth = 3f
        canvas.drawCircle(center.x, center.y, radius, strokePaint)

        if (showAutoFireRing) {
            strokePaint.color = 0x55FF7043
            strokePaint.strokeWidth = 2.5f
            canvas.drawCircle(center.x, center.y, radius * 0.84f, strokePaint)
        }

        val kx = center.x + axis.x * radius * 0.72f
        val ky = center.y + axis.y * radius * 0.72f
        fillPaint.color = knobColor
        canvas.drawCircle(kx, ky, radius * 0.36f, fillPaint)

        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = radius * 0.19f
        textPaint.color = 0xAAFFFFFF.toInt()
        canvas.drawText(caption, center.x, center.y + radius + textPaint.textSize + 4f, textPaint)
    }

    private fun drawPauseOverlay(canvas: Canvas, w: Float, h: Float, hb: HudHitboxes) {
        fillPaint.color = 0xAA0A0D10.toInt()
        canvas.drawRect(0f, 0f, w, h, fillPaint)

        val panel = RectF(w * 0.30f, h * 0.20f, w * 0.70f, h * 0.80f)
        fillPaint.color = 0xF2151B20.toInt()
        canvas.drawRoundRect(panel, 16f, 16f, fillPaint)
        strokePaint.color = 0xFF455A64.toInt()
        strokePaint.strokeWidth = 3f
        canvas.drawRoundRect(panel, 16f, 16f, strokePaint)

        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = h * 0.048f
        textPaint.color = Color.WHITE
        canvas.drawText("MISSION PAUSED", w * 0.5f, panel.top + h * 0.09f, textPaint)

        val bw = panel.width() * 0.74f
        val bh = h * 0.095f
        val bx = w * 0.5f - bw * 0.5f
        hb.resumeBtn.set(bx, panel.top + h * 0.16f, bx + bw, panel.top + h * 0.16f + bh)
        hb.retryBtn.set(bx, panel.top + h * 0.29f, bx + bw, panel.top + h * 0.29f + bh)
        hb.garageBtn.set(bx, panel.top + h * 0.42f, bx + bw, panel.top + h * 0.42f + bh)

        drawButton(canvas, hb.resumeBtn, "RESUME", 0xFF2E7D32.toInt(), bh * 0.38f)
        drawButton(canvas, hb.retryBtn, "RESTART MISSION", 0xFF8D6E1F.toInt(), bh * 0.34f)
        drawButton(canvas, hb.garageBtn, "RETURN TO GARAGE", 0xFF37474F.toInt(), bh * 0.34f)
    }

    private fun drawResultOverlay(
        canvas: Canvas,
        w: Float,
        h: Float,
        s: com.irontreads.tankwarfare.core.MissionSummary,
        hb: HudHitboxes
    ) {
        fillPaint.color = 0xB8080A0D.toInt()
        canvas.drawRect(0f, 0f, w, h, fillPaint)

        val panel = RectF(w * 0.20f, h * 0.14f, w * 0.80f, h * 0.86f)
        fillPaint.color = 0xF514191E.toInt()
        canvas.drawRoundRect(panel, 18f, 18f, fillPaint)
        strokePaint.color = if (s.victory) 0xFF66BB6A.toInt() else 0xFFEF5350.toInt()
        strokePaint.strokeWidth = 4f
        canvas.drawRoundRect(panel, 18f, 18f, strokePaint)

        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = h * 0.052f
        textPaint.color = if (s.victory) 0xFF81C784.toInt() else 0xFFE57373.toInt()
        canvas.drawText(if (s.victory) "SECTOR SECURED — VICTORY" else "TANK DISABLED — DEFEAT", w * 0.5f, panel.top + h * 0.095f, textPaint)

        textPaint.textSize = h * 0.032f
        textPaint.color = 0xFFE0E6EB.toInt()
        val lineStep = h * 0.052f
        var ly = panel.top + h * 0.19f
        canvas.drawText("Hostiles Eliminated: ${s.kills} / ${s.totalEnemies}", w * 0.5f, ly, textPaint); ly += lineStep
        canvas.drawText("Mission Bounty: +${s.baseReward} War Bonds", w * 0.5f, ly, textPaint); ly += lineStep
        canvas.drawText("Kill Bonus: +${s.killBonus} War Bonds", w * 0.5f, ly, textPaint); ly += lineStep
        canvas.drawText("Armor Survival Bonus: +${s.survivalBonus} War Bonds", w * 0.5f, ly, textPaint); ly += lineStep * 1.25f

        textPaint.color = 0xFFFFD54F.toInt()
        textPaint.textSize = h * 0.040f
        canvas.drawText("TOTAL EARNED: +${s.totalEarned} WAR BONDS", w * 0.5f, ly, textPaint)

        val btnY = panel.bottom - h * 0.14f
        val btnH = h * 0.095f
        val hasNext = s.victory && s.missionIndex + 1 < MissionCatalog.missions.size
        if (hasNext) {
            val bw = panel.width() * 0.28f
            val gap = panel.width() * 0.03f
            val startX = w * 0.5f - (bw * 1.5f + gap)
            hb.nextMissionBtn.set(startX, btnY, startX + bw, btnY + btnH)
            hb.retryBtn.set(startX + bw + gap, btnY, startX + bw * 2f + gap, btnY + btnH)
            hb.garageBtn.set(startX + (bw + gap) * 2f, btnY, startX + bw * 3f + gap * 2f, btnY + btnH)
            drawButton(canvas, hb.nextMissionBtn, "NEXT MISSION", 0xFF2E7D32.toInt(), btnH * 0.34f)
        } else {
            hb.nextMissionBtn.setEmpty()
            val bw = panel.width() * 0.38f
            val gap = panel.width() * 0.05f
            hb.retryBtn.set(w * 0.5f - bw - gap * 0.5f, btnY, w * 0.5f - gap * 0.5f, btnY + btnH)
            hb.garageBtn.set(w * 0.5f + gap * 0.5f, btnY, w * 0.5f + bw + gap * 0.5f, btnY + btnH)
        }
        drawButton(canvas, hb.retryBtn, "REPLAY", 0xFF8D6E1F.toInt(), btnH * 0.34f)
        drawButton(canvas, hb.garageBtn, "GARAGE", 0xFF2C4A63.toInt(), btnH * 0.34f)
    }

    /**
     * Renders the interactive Command Garage & 3-Mission Tactical Deployment Map.
     */
    fun renderGarage(
        canvas: Canvas,
        width: Int,
        height: Int,
        profile: PlayerProfile,
        showcaseAngleRad: Float,
        hitboxes: GarageHitboxes
    ) {
        val w = width.toFloat()
        val h = height.toFloat()
        val pad = min(w, h) * 0.032f

        // Steel hangar backdrop
        canvas.drawColor(0xFF15191D.toInt())

        // Header bar
        fillPaint.color = 0xFF1E252B.toInt()
        canvas.drawRect(0f, 0f, w, h * 0.12f, fillPaint)
        textPaint.textAlign = Paint.Align.LEFT
        textPaint.textSize = (h * 0.044f).coerceIn(26f, 44f)
        textPaint.color = 0xFFEED37B.toInt()
        canvas.drawText("IRON TREADS — COMMAND GARAGE", pad, h * 0.078f, textPaint)

        textPaint.textAlign = Paint.Align.RIGHT
        textPaint.textSize = (h * 0.038f).coerceIn(24f, 38f)
        textPaint.color = 0xFF81E68D.toInt()
        canvas.drawText("WAR BONDS: ${profile.warBonds}", w - pad, h * 0.078f, textPaint)

        // Left Turntable: Live Rotating 2.5D Player Tank Preview
        val cx = w * 0.23f
        val cy = h * 0.50f
        val pedR = min(w * 0.19f, h * 0.28f)
        fillPaint.color = 0xFF22282E.toInt()
        canvas.drawCircle(cx, cy, pedR, fillPaint)
        strokePaint.color = 0xFF45545E.toInt()
        strokePaint.strokeWidth = 4f
        canvas.drawCircle(cx, cy, pedR, strokePaint)
        strokePaint.color = 0x33FFD54F
        strokePaint.strokeWidth = 2f
        canvas.drawCircle(cx, cy, pedR * 0.82f, strokePaint)

        val stats = ProgressionCalculator.computeEffectiveStats(profile)
        val camo = ProgressionCalculator.camoThemes[profile.camoIndex.coerceIn(0, ProgressionCalculator.camoThemes.lastIndex)]
        val previewTank = TankEntity(
            id = 0, isPlayer = true, enemyClass = null,
            pos = Vec2.ZERO,
            hullAngleRad = showcaseAngleRad,
            turretAngleRad = showcaseAngleRad + 0.35f * sin(showcaseAngleRad * 1.4f),
            maxHealth = stats.maxHealth, frontArmorMm = stats.frontArmorMm,
            maxSpeed = stats.maxSpeed, accelForce = stats.accelForce,
            hullTurnRateRad = stats.hullTurnRateRad, turretTraverseRad = stats.turretTraverseRad,
            reloadSeconds = stats.reloadSeconds,
            hullColor = camo.hullColor, turretColor = camo.turretColor,
            scale = 1.0f
        )
        canvas.save()
        canvas.translate(cx, cy)
        drawTank25D(canvas, previewTank, ppm = pedR * 0.36f, alpha01 = 1f)
        canvas.restore()

        // Camo & Starting Shell toggle buttons beneath turntable
        val toggleY = cy + pedR + h * 0.04f
        val toggleH = h * 0.082f
        val halfSpan = w * 0.20f
        hitboxes.camoBtn.set(cx - halfSpan, toggleY, cx - 8f, toggleY + toggleH)
        hitboxes.shellBtn.set(cx + 8f, toggleY, cx + halfSpan, toggleY + toggleH)
        drawButton(canvas, hitboxes.camoBtn, "CAMO: ${camo.name}", 0xFF31404B.toInt(), toggleH * 0.28f)
        val shellTxt = if (profile.startingShell == ShellKind.HIGH_EXPLOSIVE) "SHELL: HE" else "SHELL: AP"
        drawButton(canvas, hitboxes.shellBtn, shellTxt, 0xFF6B4722.toInt(), toggleH * 0.30f)

        // Right Panel: 4 Upgrade Tracks + 3 Escalating Missions
        val rx = w * 0.46f
        val rw = w * 0.51f
        val panelTop = h * 0.15f

        textPaint.textAlign = Paint.Align.LEFT
        textPaint.textSize = h * 0.028f
        textPaint.color = Color.WHITE
        canvas.drawText("TANK UPGRADES", rx, panelTop + h * 0.03f, textPaint)

        val tracks = arrayOf(
            UpgradeTrack.ENGINE_SPEED to "${String.format("%.1f", stats.maxSpeed)} m/s",
            UpgradeTrack.TURRET_TRAVERSE to "${(stats.turretTraverseRad * 180f / PI.toFloat()).roundToInt()} deg/s",
            UpgradeTrack.RELOAD_TIME to "${String.format("%.2f", stats.reloadSeconds)}s",
            UpgradeTrack.HULL_ARMOR to "${stats.frontArmorMm.roundToInt()}mm / ${stats.maxHealth.roundToInt()}HP"
        )

        val rowH = h * 0.072f
        for (i in tracks.indices) {
            val (track, valText) = tracks[i]
            val ry = panelTop + h * 0.045f + i * (rowH + h * 0.014f)
            val lvl = profile.levelOf(track)
            val cost = ProgressionCalculator.nextCost(lvl)
            val canBuy = ProgressionCalculator.canBuy(profile, track)

            fillPaint.color = 0xFF1F262C.toInt()
            tempRect.set(rx, ry, rx + rw * 0.68f, ry + rowH)
            canvas.drawRoundRect(tempRect, 8f, 8f, fillPaint)

            textPaint.textAlign = Paint.Align.LEFT
            textPaint.textSize = rowH * 0.34f
            textPaint.color = 0xFFEAEFF2.toInt()
            canvas.drawText("${track.title.uppercase()}  Lv $lvl/5  ($valText)", rx + 14f, ry + rowH * 0.46f, textPaint)

            // 5-segment progress bar
            val segW = (rw * 0.62f) / 5f
            for (s in 0 until 5) {
                fillPaint.color = if (s < lvl) 0xFF66BB6A.toInt() else 0xFF333C44.toInt()
                canvas.drawRect(rx + 14f + s * segW, ry + rowH * 0.66f, rx + 14f + (s + 1) * segW - 6f, ry + rowH * 0.84f, fillPaint)
            }

            hitboxes.upgradeBtns[i].set(rx + rw * 0.70f, ry, rx + rw, ry + rowH)
            val btnLabel = if (cost < 0) "MAXED" else "BUY ($cost)"
            val btnCol = when {
                cost < 0 -> 0xFF37474F.toInt()
                canBuy -> 0xFF2E7D32.toInt()
                else -> 0xFF423A3A.toInt()
            }
            drawButton(canvas, hitboxes.upgradeBtns[i], btnLabel, btnCol, rowH * 0.33f)
        }

        // 3 Mission Deployment Cards
        val missionHeaderY = panelTop + h * 0.415f
        textPaint.textAlign = Paint.Align.LEFT
        textPaint.textSize = h * 0.028f
        textPaint.color = 0xFFEED37B.toInt()
        canvas.drawText("DEPLOY TO TACTICAL SKIRMISH", rx, missionHeaderY, textPaint)

        val cardH = h * 0.115f
        for (i in MissionCatalog.missions.indices) {
            val m = MissionCatalog.missions[i]
            val cyTop = missionHeaderY + h * 0.018f + i * (cardH + h * 0.016f)
            hitboxes.missionBtns[i].set(rx, cyTop, rx + rw, cyTop + cardH)

            val cleared = profile.highestCompletedMission >= m.index
            fillPaint.color = if (cleared) 0xFF1F3328.toInt() else 0xFF202B36.toInt()
            canvas.drawRoundRect(hitboxes.missionBtns[i], 10f, 10f, fillPaint)
            strokePaint.color = if (cleared) 0xFF66BB6A.toInt() else 0xFF4F6B82.toInt()
            strokePaint.strokeWidth = 2.5f
            canvas.drawRoundRect(hitboxes.missionBtns[i], 10f, 10f, strokePaint)

            textPaint.textAlign = Paint.Align.LEFT
            textPaint.textSize = cardH * 0.25f
            textPaint.color = 0xFFFFFFFF.toInt()
            val badge = if (cleared) "[CLEARED]" else "[${m.difficulty}]"
            canvas.drawText("${m.title}  $badge", rx + 16f, cyTop + cardH * 0.35f, textPaint)

            textPaint.textSize = cardH * 0.185f
            textPaint.color = 0xFFB8C7D4.toInt()
            canvas.drawText(m.briefing, rx + 16f, cyTop + cardH * 0.64f, textPaint)

            textPaint.color = 0xFFFFD54F.toInt()
            canvas.drawText("Hostiles: ${m.enemies.size}   |   Reward: +${m.baseRewardBonds} War Bonds   -> TAP TO DEPLOY", rx + 16f, cyTop + cardH * 0.88f, textPaint)
        }
    }

    private fun drawButton(canvas: Canvas, rect: RectF, label: String, bgColor: Int, textSize: Float) {
        fillPaint.color = bgColor
        canvas.drawRoundRect(rect, 10f, 10f, fillPaint)
        strokePaint.color = 0x55FFFFFF
        strokePaint.strokeWidth = 2f
        canvas.drawRoundRect(rect, 10f, 10f, strokePaint)

        textPaint.textAlign = Paint.Align.CENTER
        textPaint.textSize = textSize.coerceIn(16f, 34f)
        textPaint.color = Color.WHITE
        canvas.drawText(label, rect.centerX(), rect.centerY() + textPaint.textSize * 0.35f, textPaint)
    }

    private fun withAlpha(color: Int, alpha: Int): Int {
        return (color and 0x00FFFFFF) or ((alpha.coerceIn(0, 255)) shl 24)
    }

    private fun lightenColor(color: Int, factor: Float): Int {
        val r = (Color.red(color) * factor).roundToInt().coerceIn(0, 255)
        val g = (Color.green(color) * factor).roundToInt().coerceIn(0, 255)
        val b = (Color.blue(color) * factor).roundToInt().coerceIn(0, 255)
        return Color.argb(Color.alpha(color), r, g, b)
    }
}
