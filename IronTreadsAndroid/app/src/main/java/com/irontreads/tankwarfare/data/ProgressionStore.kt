package com.irontreads.tankwarfare.data

import android.content.Context
import com.irontreads.tankwarfare.core.PlayerProfile
import com.irontreads.tankwarfare.core.ShellKind
import org.json.JSONObject

/**
 * Local JSON persistence backed by Android SharedPreferences for War Bonds, Garage upgrades, camo, and missions.
 */
class ProgressionStore(context: Context) {
    private val prefs = context.getSharedPreferences("iron_treads_prefs", Context.MODE_PRIVATE)

    fun load(): PlayerProfile {
        val raw = prefs.getString(KEY_PROFILE, null) ?: return PlayerProfile()
        return try {
            val json = JSONObject(raw)
            PlayerProfile(
                warBonds = json.optInt("warBonds", 200),
                engineLevel = json.optInt("engineLevel", 0),
                turretLevel = json.optInt("turretLevel", 0),
                reloadLevel = json.optInt("reloadLevel", 0),
                armorLevel = json.optInt("armorLevel", 0),
                camoIndex = json.optInt("camoIndex", 0),
                startingShell = if (json.optInt("startingShell", 0) == 1) ShellKind.HIGH_EXPLOSIVE else ShellKind.ARMOR_PIERCING,
                highestCompletedMission = json.optInt("highestCompletedMission", -1)
            )
        } catch (_: Throwable) {
            PlayerProfile()
        }
    }

    fun save(profile: PlayerProfile) {
        val json = JSONObject().apply {
            put("warBonds", profile.warBonds)
            put("engineLevel", profile.engineLevel)
            put("turretLevel", profile.turretLevel)
            put("reloadLevel", profile.reloadLevel)
            put("armorLevel", profile.armorLevel)
            put("camoIndex", profile.camoIndex)
            put("startingShell", if (profile.startingShell == ShellKind.HIGH_EXPLOSIVE) 1 else 0)
            put("highestCompletedMission", profile.highestCompletedMission)
        }
        prefs.edit().putString(KEY_PROFILE, json.toString()).apply()
    }

    companion object {
        private const val KEY_PROFILE = "profile_json"
    }
}
