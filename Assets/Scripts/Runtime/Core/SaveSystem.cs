using System;
using System.IO;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Core
{
    public static class SaveSystem
    {
        private const string SaveFileName = "iron_knuckle_save_v3_seria.json";

        public static string DefaultSavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        public static PlayerSaveData CreateDefaultSave()
        {
            var data = new PlayerSaveData
            {
                scrapCredits = 350,
                gearShards = 15,
                equippedSkeletonId = "skel_a01",
                equippedHeadId = "head_a01",
                equippedTorsoId = "torso_a01",
                equippedLeftArmId = "larm_a01",
                equippedRightArmId = "rarm_a01",
                equippedLegsId = "legs_a01",
                equippedCoreId = "core_a01",
                equippedColorId = "color_asset_default",
                equippedFinishIndex = 0,
                equippedSpecial1Id = "ability_rocket_upper",
                equippedSpecial2Id = "",
                equippedPassiveId = ""
            };

            string[] starterParts =
            {
                "head_a01", "torso_a01", "larm_a01",
                "rarm_a01", "legs_a01", "core_a01"
            };
            foreach (var p in starterParts)
            {
                data.ownedPartIds.Add(p);
                data.SetPartLevel(p, 1);
            }

            data.ownedSkeletonIds.Add("skel_a01");
            data.SetPartLevel("skel_a01", 1);

            data.ownedPresetIds.Add("preset_a01");
            data.ownedAbilityIds.Add("ability_rocket_upper");
            data.unlockedSkillIds = new System.Collections.Generic.List<string>();
            data.unlockedSignatureIds = new System.Collections.Generic.List<string>();
            data.spentSkillPoints = 0;
            data.bonusSkillPoints = 1;
            data.ownedColorIds.Add("color_asset_default");
            data.ownedColorIds.Add("color_wasteland_ochre");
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
            File.WriteAllText(tempPath, json);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tempPath, path);
        }

        public static PlayerSaveData Load(string pathOverride = null)
        {
            string path = string.IsNullOrEmpty(pathOverride) ? DefaultSavePath : pathOverride;
            if (!File.Exists(path)) return CreateDefaultSave();

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return CreateDefaultSave();
                var loaded = JsonUtility.FromJson<PlayerSaveData>(json);
                if (loaded == null || loaded.ownedPartIds == null || loaded.ownedPartIds.Count == 0)
                {
                    return CreateDefaultSave();
                }
                if (loaded.ownedSkeletonIds == null || loaded.ownedSkeletonIds.Count == 0)
                {
                    loaded.ownedSkeletonIds = new System.Collections.Generic.List<string> { "skel_a01" };
                }
                if (string.IsNullOrEmpty(loaded.equippedSkeletonId))
                {
                    loaded.equippedSkeletonId = "skel_a01";
                }
                if (string.IsNullOrEmpty(loaded.equippedHeadId)) loaded.equippedHeadId = "head_a01";
                if (string.IsNullOrEmpty(loaded.equippedTorsoId)) loaded.equippedTorsoId = "torso_a01";
                if (string.IsNullOrEmpty(loaded.equippedLeftArmId)) loaded.equippedLeftArmId = "larm_a01";
                if (string.IsNullOrEmpty(loaded.equippedRightArmId)) loaded.equippedRightArmId = "rarm_a01";
                if (string.IsNullOrEmpty(loaded.equippedLegsId)) loaded.equippedLegsId = "legs_a01";
                if (string.IsNullOrEmpty(loaded.equippedCoreId)) loaded.equippedCoreId = "core_a01";
                if (string.IsNullOrEmpty(loaded.equippedColorId)) loaded.equippedColorId = "color_asset_default";
                if (loaded.ownedColorIds != null && !loaded.ownedColorIds.Contains("color_asset_default"))
                    loaded.ownedColorIds.Insert(0, "color_asset_default");
                if (loaded.ownedFinishIndices == null || loaded.ownedFinishIndices.Count == 0)
                {
                    loaded.ownedFinishIndices = new System.Collections.Generic.List<int> { 0 };
                }
                if (loaded.pilotLevel < 1) loaded.pilotLevel = 1;
                if (loaded.contractTier < 1) loaded.contractTier = 1;
                if (loaded.activeTournamentSeedOpponentIds == null) loaded.activeTournamentSeedOpponentIds = new System.Collections.Generic.List<string>();
                if (loaded.completedTournamentIds == null) loaded.completedTournamentIds = new System.Collections.Generic.List<string>();
                if (loaded.storyCompletedQuestIds == null) loaded.storyCompletedQuestIds = new System.Collections.Generic.List<string>();
                if (loaded.talkedNpcIds == null) loaded.talkedNpcIds = new System.Collections.Generic.List<string>();
                if (loaded.lootedCrateIds == null) loaded.lootedCrateIds = new System.Collections.Generic.List<string>();
                if (loaded.unlockedSkillIds == null) loaded.unlockedSkillIds = new System.Collections.Generic.List<string>();
                if (loaded.unlockedSignatureIds == null) loaded.unlockedSignatureIds = new System.Collections.Generic.List<string>();
                if (loaded.bonusSkillPoints < 1 && loaded.spentSkillPoints == 0 && loaded.unlockedSkillIds.Count == 0 && loaded.unlockedSignatureIds.Count == 0)
                    loaded.bonusSkillPoints = 1;
                if (loaded.savedLoadouts == null || loaded.savedLoadouts.Count < 3)
                {
                    loaded.savedLoadouts = new System.Collections.Generic.List<CustomLoadoutSlot>();
                    for (int i = 0; i < 3; i++) loaded.savedLoadouts.Add(new CustomLoadoutSlot { slotName = $"BUILD {i + 1}" });
                }
                return loaded;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"SaveSystem failed to load save file, resetting to defaults: {e.Message}");
                return CreateDefaultSave();
            }
        }
    }
}
