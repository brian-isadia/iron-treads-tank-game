package com.irontreads.tankwarfare.core

import java.util.PriorityQueue
import kotlin.math.abs
import kotlin.math.floor

/**
 * Lightweight 2D grid A* navigation mesh equivalent for enemy tank pathfinding.
 * Dynamically updates blocked cells whenever destructible cover collapses so AI drives through breaches.
 */
class GridPathfinder(
    val arenaWidth: Float,
    val arenaHeight: Float,
    val cellSize: Float = 2.0f
) {
    val cols: Int = (arenaWidth / cellSize).toInt().coerceAtLeast(8)
    val rows: Int = (arenaHeight / cellSize).toInt().coerceAtLeast(8)
    private val blocked = BooleanArray(cols * rows)

    fun clearObstacles() {
        blocked.fill(false)
    }

    fun markRectBlocked(cx: Float, cy: Float, halfW: Float, halfH: Float, padding: Float = 1.15f) {
        val minCol = worldToCol(cx - halfW - padding)
        val maxCol = worldToCol(cx + halfW + padding)
        val minRow = worldToRow(cy - halfH - padding)
        val maxRow = worldToRow(cy + halfH + padding)
        for (r in minRow..maxRow) {
            for (c in minCol..maxCol) {
                blocked[r * cols + c] = true
            }
        }
    }

    fun isCellBlocked(col: Int, row: Int): Boolean {
        if (col < 0 || col >= cols || row < 0 || row >= rows) return true
        return blocked[row * cols + col]
    }

    /**
     * Returns the next immediate waypoint world position toward [goal], or [goal] directly if unobstructed.
     */
    fun computeNextWaypoint(start: Vec2, goal: Vec2): Vec2 {
        val startC = worldToCol(start.x)
        val startR = worldToRow(start.y)
        val goalC = worldToCol(goal.x)
        val goalR = worldToRow(goal.y)

        if (startC == goalC && startR == goalR) return goal

        val total = cols * rows
        val gScore = FloatArray(total) { Float.MAX_VALUE }
        val cameFrom = IntArray(total) { -1 }
        val closed = BooleanArray(total)

        val startIdx = startR * cols + startC
        val goalIdx = goalR * cols + goalC
        gScore[startIdx] = 0f

        val open = PriorityQueue<Long>(64) { a, b ->
            val fa = Float.fromBits((a ushr 32).toInt())
            val fb = Float.fromBits((b ushr 32).toInt())
            fa.compareTo(fb)
        }
        open.add(packNode(heuristic(startC, startR, goalC, goalR), startIdx))

        var closestIdx = startIdx
        var closestH = heuristic(startC, startR, goalC, goalR)
        var iterations = 0
        val maxIterations = 360

        while (open.isNotEmpty() && iterations < maxIterations) {
            iterations++
            val polled = open.poll() ?: break
            val current = (polled and 0xFFFFFFFFL).toInt()
            if (current == goalIdx) {
                closestIdx = goalIdx
                break
            }
            if (closed[current]) continue
            closed[current] = true

            val cr = current / cols
            val cc = current % cols
            val curG = gScore[current]

            for (dr in -1..1) {
                for (dc in -1..1) {
                    if (dr == 0 && dc == 0) continue
                    val nc = cc + dc
                    val nr = cr + dr
                    if (nc < 0 || nc >= cols || nr < 0 || nr >= rows) continue
                    val nIdx = nr * cols + nc
                    if (closed[nIdx]) continue
                    if (blocked[nIdx] && nIdx != goalIdx) continue
                    // Prevent diagonal corner cutting through obstacles
                    if (dc != 0 && dr != 0 && (isCellBlocked(cc + dc, cr) || isCellBlocked(cc, cr + dr))) continue

                    val stepCost = if (dc != 0 && dr != 0) 1.414f else 1.0f
                    val tentativeG = curG + stepCost
                    if (tentativeG < gScore[nIdx]) {
                        cameFrom[nIdx] = current
                        gScore[nIdx] = tentativeG
                        val h = heuristic(nc, nr, goalC, goalR)
                        if (h < closestH) {
                            closestH = h
                            closestIdx = nIdx
                        }
                        open.add(packNode(tentativeG + h, nIdx))
                    }
                }
            }
        }

        if (closestIdx == startIdx) return goal

        // Reconstruct backwards until the immediate step after start (or 2 steps ahead for smoother turns)
        var cursor = closestIdx
        var prev = cursor
        var prev2 = cursor
        var guard = 0
        while (cursor != startIdx && cursor != -1 && guard < 256) {
            prev2 = prev
            prev = cursor
            cursor = cameFrom[cursor]
            guard++
        }
        val targetIdx = if (prev2 != startIdx && !blocked[prev2]) prev2 else prev
        return cellToWorld(targetIdx % cols, targetIdx / cols)
    }

    private fun packNode(f: Float, idx: Int): Long {
        return (f.toRawBits().toLong() shl 32) or (idx.toLong() and 0xFFFFFFFFL)
    }

    private fun heuristic(c1: Int, r1: Int, c2: Int, r2: Int): Float {
        return abs(c1 - c2).toFloat() + abs(r1 - r2).toFloat()
    }

    private fun worldToCol(x: Float): Int {
        val shifted = x + arenaWidth * 0.5f
        return floor(shifted / cellSize).toInt().coerceIn(0, cols - 1)
    }

    private fun worldToRow(y: Float): Int {
        val shifted = y + arenaHeight * 0.5f
        return floor(shifted / cellSize).toInt().coerceIn(0, rows - 1)
    }

    private fun cellToWorld(c: Int, r: Int): Vec2 {
        val wx = (c + 0.5f) * cellSize - arenaWidth * 0.5f
        val wy = (r + 0.5f) * cellSize - arenaHeight * 0.5f
        return Vec2(wx, wy)
    }
}
