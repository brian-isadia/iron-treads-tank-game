using System;
using System.IO;
using IronTreads.Core.Progression;
using UnityEngine;

namespace IronTreads.Runtime.Progression
{
    /// <summary>
    /// JSON persistence manager storing War Bonds, Garage upgrade tiers, camo, and mission completion flags.
    /// </summary>
    public static class ProgressionRepository
    {
        private const string SaveFileName = "iron_treads_save.json";
        private static ProgressionSaveData _cached;

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        public static ProgressionSaveData Load()
        {
            if (_cached != null)
            {
                return _cached;
            }

            try
            {
                string path = SavePath;
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    ProgressionSaveData parsed = JsonUtility.FromJson<ProgressionSaveData>(json);
                    if (parsed != null)
                    {
                        _cached = parsed;
                        return _cached;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ProgressionRepository] Failed to read save file, resetting to defaults: {ex.Message}");
            }

            _cached = new ProgressionSaveData();
            return _cached;
        }

        public static void Save(ProgressionSaveData data)
        {
            if (data == null)
            {
                return;
            }

            _cached = data;
            try
            {
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(SavePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ProgressionRepository] Failed to save progression JSON: {ex.Message}");
            }
        }

        public static void ResetProgress()
        {
            _cached = new ProgressionSaveData();
            Save(_cached);
        }
    }
}
