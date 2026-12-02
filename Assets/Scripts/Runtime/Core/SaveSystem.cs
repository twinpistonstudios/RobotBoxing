using System;
using System.IO;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Core
{
    public static class SaveSystem
    {
        private const string SaveFileName = "iron_knuckle_save_v2.json";

        public static string DefaultSavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        public static PlayerSaveData CreateDefaultSave()
        {
            var data = new PlayerSaveData
            {
                scrapCredits = 350,
                gearShards = 15,
                equippedHeadId = "head_classic",
                equippedTorsoId = "torso_scrap",
                equippedLeftArmId = "larm_riveted",
                equippedRightArmId = "rarm_riveted",
                equippedLegsId = "legs_spring",
                equippedCoreId = "core_battery",
                equippedColorId = "color_cobalt",
                equippedFinishIndex = 0,
                equippedSpecial1Id = "ability_rocket_upper",
                equippedSpecial2Id = "",
                equippedPassiveId = ""
            };

            string[] starterParts =
            {
                "head_classic", "torso_scrap", "larm_riveted",
                "rarm_riveted", "legs_spring", "core_battery"
            };
            foreach (var p in starterParts)
            {
                data.ownedPartIds.Add(p);
                data.SetPartLevel(p, 1);
            }

            data.ownedPresetIds.Add("preset_rusty_jab");
            data.ownedAbilityIds.Add("ability_rocket_upper");
            data.ownedColorIds.Add("color_cobalt");
            data.ownedColorIds.Add("color_crimson");
            data.ownedFinishIndices.Add(0);

            for (int i = 0; i < 3; i++)
            {
                data.savedLoadouts.Add(new CustomLoadoutSlot { slotName = $"BUILD {i + 1}" });
            }

            return data;
        }

        public static void Save(PlayerSaveData data, string pathOverride = null)
        {
            if (data == null) return;
            string path = string.IsNullOrEmpty(pathOverride) ? DefaultSavePath : pathOverride;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(data, true);
            string tempPath = path + ".tmp";
            try
            {
                File.WriteAllText(tempPath, json);
                if (File.Exists(path))
                {
                    // Atomic swap that keeps a backup instead of deleting the old save first.
                    File.Replace(tempPath, path, path + ".bak", true);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[SaveSystem] Atomic replace failed ({ex.Message}); writing directly.");
                try
                {
                    File.WriteAllText(path, json);
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch (System.Exception inner)
                {
                    Debug.LogError($"[SaveSystem] Could not save progress: {inner.Message}");
                }
            }
        }

        public static PlayerSaveData Load(string pathOverride = null)
        {
            string path = string.IsNullOrEmpty(pathOverride) ? DefaultSavePath : pathOverride;
            if (!File.Exists(path)) return CreateDefaultSave();

            // A damaged save must not wipe progress while the previous one is still on disk.
            return TryRead(path) ?? TryRead(path + ".bak") ?? CreateDefaultSave();
        }

        /// <summary>Returns null when the file is missing, empty or unreadable.</summary>
        private static PlayerSaveData TryRead(string path)
        {
            if (!File.Exists(path)) return null;

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                var loaded = JsonUtility.FromJson<PlayerSaveData>(json);
                if (loaded == null || loaded.ownedPartIds == null || loaded.ownedPartIds.Count == 0)
                {
                    return null;
                }
                if (loaded.ownedFinishIndices == null || loaded.ownedFinishIndices.Count == 0)
                {
                    loaded.ownedFinishIndices = new System.Collections.Generic.List<int> { 0 };
                }
                if (loaded.savedLoadouts == null || loaded.savedLoadouts.Count < 3)
                {
                    loaded.savedLoadouts = new System.Collections.Generic.List<CustomLoadoutSlot>();
                    for (int i = 0; i < 3; i++) loaded.savedLoadouts.Add(new CustomLoadoutSlot { slotName = $"BUILD {i + 1}" });
                }
                return loaded;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Could not read '{path}': {e.Message}");
                return null;
            }
        }
    }
}
