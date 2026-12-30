package com.irontreads.tankwarfare.game

import com.irontreads.tankwarfare.core.CoverKind
import com.irontreads.tankwarfare.core.Vec2
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

data class CoverBlueprint(
    val x: Float,
    val y: Float,
    val halfW: Float,
    val halfH: Float,
    val kind: CoverKind
)

data class EnemySpawnBlueprint(
    val enemyClass: EnemyClass,
    val spawn: Vec2,
    val waypoints: List<Vec2>
)

data class MissionSpec(
    val index: Int,
    val title: String,
    val difficulty: String,
    val briefing: String,
    val arenaWidth: Float,
    val arenaHeight: Float,
    val playerSpawn: Vec2,
    val baseRewardBonds: Int,
    val bondsPerKill: Int,
    val covers: List<CoverBlueprint>,
    val enemies: List<EnemySpawnBlueprint>
)

object MissionCatalog {
    val missions: List<MissionSpec> = listOf(
        // Mission 01: Outpost Crossroads (3 enemies, wooden crates + sandbags + brick flanks)
        MissionSpec(
            index = 0,
            title = "Mission 01: Outpost Crossroads",
            difficulty = "RECON",
            briefing = "Clear 3 recon armor units across wooden depots and sandbag barricades.",
            arenaWidth = 72f,
            arenaHeight = 56f,
            playerSpawn = Vec2(0f, 19f),
            baseRewardBonds = 350,
            bondsPerKill = 45,
            covers = listOf(
                CoverBlueprint(-9f, 6f, 2.6f, 0.9f, CoverKind.SANDBAGS),
                CoverBlueprint(9f, 6f, 2.6f, 0.9f, CoverKind.SANDBAGS),
                CoverBlueprint(0f, -1f, 1.4f, 1.4f, CoverKind.WOODEN_CRATE),
                CoverBlueprint(-15f, -5f, 1.4f, 1.4f, CoverKind.WOODEN_CRATE),
                CoverBlueprint(15f, -5f, 1.4f, 1.4f, CoverKind.WOODEN_CRATE),
                CoverBlueprint(-7f, -12f, 3.2f, 0.85f, CoverKind.BRICK_WALL),
                CoverBlueprint(7f, -12f, 3.2f, 0.85f, CoverKind.BRICK_WALL),
                CoverBlueprint(-18f, 11f, 2.2f, 0.9f, CoverKind.SANDBAGS),
                CoverBlueprint(18f, 11f, 2.2f, 0.9f, CoverKind.SANDBAGS)
            ),
            enemies = listOf(
                EnemySpawnBlueprint(
                    EnemyClass.LIGHT_SCOUT, Vec2(-18f, -13f),
                    listOf(Vec2(-18f, -13f), Vec2(-6f, -3f), Vec2(-22f, 4f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.LIGHT_SCOUT, Vec2(18f, -13f),
                    listOf(Vec2(18f, -13f), Vec2(6f, -3f), Vec2(22f, 4f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.MEDIUM_LINE, Vec2(0f, -20f),
                    listOf(Vec2(-10f, -20f), Vec2(10f, -20f))
                )
            )
        ),

        // Mission 02: Brickyard Ambush (5 enemies, urban brick walls + Fog of War corners)
        MissionSpec(
            index = 1,
            title = "Mission 02: Brickyard Ambush",
            difficulty = "VETERAN",
            briefing = "Fight through dense brick lanes under Fog of War against 5 armored units & a heavy anchor.",
            arenaWidth = 84f,
            arenaHeight = 64f,
            playerSpawn = Vec2(0f, 24f),
            baseRewardBonds = 650,
            bondsPerKill = 55,
            covers = listOf(
                CoverBlueprint(-12f, 9f, 3.6f, 0.9f, CoverKind.BRICK_WALL),
                CoverBlueprint(12f, 9f, 3.6f, 0.9f, CoverKind.BRICK_WALL),
                CoverBlueprint(0f, 1f, 0.95f, 3.8f, CoverKind.BRICK_WALL),
                CoverBlueprint(-20f, -4f, 0.95f, 3.8f, CoverKind.BRICK_WALL),
                CoverBlueprint(20f, -4f, 0.95f, 3.8f, CoverKind.BRICK_WALL),
                CoverBlueprint(-9f, -12f, 2.8f, 0.9f, CoverKind.SANDBAGS),
                CoverBlueprint(9f, -12f, 2.8f, 0.9f, CoverKind.SANDBAGS),
                CoverBlueprint(-7f, 16f, 1.5f, 1.5f, CoverKind.WOODEN_CRATE),
                CoverBlueprint(7f, 16f, 1.5f, 1.5f, CoverKind.WOODEN_CRATE),
                CoverBlueprint(0f, -19f, 3.8f, 0.95f, CoverKind.BRICK_WALL)
            ),
            enemies = listOf(
                EnemySpawnBlueprint(
                    EnemyClass.LIGHT_SCOUT, Vec2(-29f, -2f),
                    listOf(Vec2(-29f, -2f), Vec2(-28f, -19f), Vec2(-13f, -4f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.LIGHT_SCOUT, Vec2(29f, -2f),
                    listOf(Vec2(29f, -2f), Vec2(28f, -19f), Vec2(13f, -4f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.MEDIUM_LINE, Vec2(-12f, -18f),
                    listOf(Vec2(-12f, -18f), Vec2(-12f, -4f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.MEDIUM_LINE, Vec2(12f, -18f),
                    listOf(Vec2(12f, -18f), Vec2(12f, -4f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.HEAVY_SIEGE, Vec2(0f, -25f),
                    listOf(Vec2(-7f, -25f), Vec2(7f, -25f))
                )
            )
        ),

        // Mission 03: Iron Citadel (7 enemies, concentric fortifications + dual siege heavies)
        MissionSpec(
            index = 2,
            title = "Mission 03: Iron Citadel",
            difficulty = "ELITE",
            briefing = "Breach concentric fortifications and destroy 7 elite enemy tanks including dual siege heavies.",
            arenaWidth = 96f,
            arenaHeight = 72f,
            playerSpawn = Vec2(0f, 28f),
            baseRewardBonds = 1100,
            bondsPerKill = 70,
            covers = buildCitadelCovers(),
            enemies = listOf(
                EnemySpawnBlueprint(
                    EnemyClass.LIGHT_SCOUT, Vec2(-34f, 4f),
                    listOf(Vec2(-34f, 4f), Vec2(-30f, -18f), Vec2(-18f, 12f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.LIGHT_SCOUT, Vec2(34f, 4f),
                    listOf(Vec2(34f, 4f), Vec2(30f, -18f), Vec2(18f, 12f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.MEDIUM_LINE, Vec2(-19f, -13f),
                    listOf(Vec2(-19f, -13f), Vec2(-7f, -2f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.MEDIUM_LINE, Vec2(19f, -13f),
                    listOf(Vec2(19f, -13f), Vec2(7f, -2f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.MEDIUM_LINE, Vec2(0f, -12f),
                    listOf(Vec2(-9f, -12f), Vec2(9f, -12f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.HEAVY_SIEGE, Vec2(-12f, -27f),
                    listOf(Vec2(-14f, -27f), Vec2(-4f, -23f))
                ),
                EnemySpawnBlueprint(
                    EnemyClass.HEAVY_SIEGE, Vec2(12f, -27f),
                    listOf(Vec2(14f, -27f), Vec2(4f, -23f))
                )
            )
        )
    )

    private fun buildCitadelCovers(): List<CoverBlueprint> {
        val list = mutableListOf<CoverBlueprint>()
        for (i in 0 until 6) {
            val rad = (i * 60.0) * (PI / 180.0)
            val cx = (sin(rad) * 23.0).toFloat()
            val cy = (-4.0 - cos(rad) * 18.0).toFloat()
            val kind = if (i % 2 == 0) CoverKind.BRICK_WALL else CoverKind.SANDBAGS
            list.add(CoverBlueprint(cx, cy, if (i % 3 == 0) 3.4f else 2.6f, 0.95f, kind))
        }
        list.add(CoverBlueprint(-11f, -9f, 3.3f, 0.95f, CoverKind.BRICK_WALL))
        list.add(CoverBlueprint(11f, -9f, 3.3f, 0.95f, CoverKind.BRICK_WALL))
        list.add(CoverBlueprint(0f, 11f, 3.0f, 0.95f, CoverKind.SANDBAGS))
        list.add(CoverBlueprint(-16f, 17f, 1.6f, 1.6f, CoverKind.WOODEN_CRATE))
        list.add(CoverBlueprint(16f, 17f, 1.6f, 1.6f, CoverKind.WOODEN_CRATE))
        return list
    }
}
