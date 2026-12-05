using System;
using System.Collections.Generic;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Core
{
    public struct FusionCalibrationInfo
    {
        public bool hasSeriBComponent;
        public bool isPureSeriB;
        public bool hasBlackMarketComponent;
        public int seriBSlotCount;
        public int mismatchedSlotCount;
        public float speedMultiplier;
        public float dodgeMultiplier;
        public float staminaRegenMultiplier;
        public bool allowsAcrobaticRoll;
        public string statusLabel;
    }

    public class ProgressionService
    {
        public const int MaxPartLevel = 5;

        public GameDatabase Database { get; }
        public PlayerSaveData Save { get; private set; }

        public ProgressionService(GameDatabase database, PlayerSaveData save)
        {
            Database = database;
            Save = save ?? SaveSystem.CreateDefaultSave();
        }

        public FusionCalibrationInfo EvaluatePlayerFusionCalibration()
        {
            return EvaluateFusionCalibration(
                Save.equippedSkeletonId,
                Save.equippedHeadId,
                Save.equippedTorsoId,
                Save.equippedLeftArmId,
                Save.equippedRightArmId,
                Save.equippedLegsId,
                Save.equippedCoreId);
        }

        public FusionCalibrationInfo EvaluateFusionCalibration(
            string skeletonId, string headId, string torsoId, string lArmId, string rArmId, string legsId, string coreId)
        {
            var info = new FusionCalibrationInfo
            {
                speedMultiplier = 1f,
                dodgeMultiplier = 1f,
                staminaRegenMultiplier = 1f,
                statusLabel = "STANDARD CALIBRATION"
            };

            if (Database == null) return info;

            int totalSlots = 0;
            int seriBCount = 0;
            bool skelIsSeriB = false;

            string resolvedSkel = !string.IsNullOrEmpty(skeletonId) ? skeletonId : Save.equippedSkeletonId;
            var skel = Database.GetSkeleton(resolvedSkel);
            if (skel != null)
            {
                totalSlots++;
                if (skel.series == RobotSeries.SeriB)
                {
                    seriBCount++;
                    skelIsSeriB = true;
                }
                if (skel.isBlackMarket || skel.series == RobotSeries.BlackMarket)
                    info.hasBlackMarketComponent = true;
            }

            string[] partIds = { headId, torsoId, lArmId, rArmId, legsId, coreId };
            foreach (string id in partIds)
            {
                var part = Database.GetPart(id);
                if (part == null) continue;
                totalSlots++;
                if (part.series == RobotSeries.SeriB)
                    seriBCount++;
                if (part.isBlackMarket || part.series == RobotSeries.BlackMarket)
                    info.hasBlackMarketComponent = true;
            }

            info.seriBSlotCount = seriBCount;
            info.hasSeriBComponent = seriBCount > 0;
            if (!info.hasSeriBComponent)
            {
                if (info.hasBlackMarketComponent)
                    info.statusLabel = "CONTRABAND HYBRID RIG";
                return info;
            }

            int mismatches = Mathf.Max(0, totalSlots - seriBCount);
            info.mismatchedSlotCount = mismatches;
            info.isPureSeriB = skelIsSeriB && mismatches == 0 && totalSlots >= 6;

            if (info.isPureSeriB)
            {
                info.speedMultiplier = 1.12f;
                info.dodgeMultiplier = 1.18f;
                info.staminaRegenMultiplier = 1.12f;
                info.allowsAcrobaticRoll = true;
                info.statusLabel = "PURE SERI-B: +12% SPD & ACROBATIC ROLL";
            }
            else
            {
                // Finely balanced Seri B gyro chassis suffers sharp Speed & Agility calibration loss when mixed with non-Seri-B parts
                info.speedMultiplier = Mathf.Max(0.45f, 1.0f - 0.14f * mismatches);
                info.dodgeMultiplier = Mathf.Max(0.50f, 1.0f - 0.12f * mismatches);
                info.staminaRegenMultiplier = Mathf.Max(0.62f, 1.0f - 0.08f * mismatches);
                info.allowsAcrobaticRoll = skelIsSeriB && mismatches <= 1;
                int pctLoss = Mathf.RoundToInt((1f - info.speedMultiplier) * 100f);
                info.statusLabel = $"FUSION DEBUFF: -{pctLoss}% SPD ({mismatches} MISMATCH)";
            }

            return info;
        }

        public RobotStats ComputePlayerTotalStats()
        {
            var stats = ComputeStatsForLoadout(
                Save.equippedHeadId,
                Save.equippedTorsoId,
                Save.equippedLeftArmId,
                Save.equippedRightArmId,
                Save.equippedLegsId,
                Save.equippedCoreId,
                0,
                Save.equippedPassiveId,
                Save.equippedSkeletonId);

            int bonusLvls = Mathf.Max(0, Save.pilotLevel - 1);
            if (bonusLvls > 0)
            {
                stats.maxHp = Mathf.Round(stats.maxHp * (1f + bonusLvls * 0.02f));
                stats.attack = Mathf.Round(stats.attack * (1f + bonusLvls * 0.015f));
            }
            return stats;
        }

        public static int GetXpRequiredForNextLevel(int currentLevel)
        {
            return 100 + Mathf.Max(0, currentLevel - 1) * 75;
        }

        public static string GetPilotTitle(int level)
        {
            if (level >= 15) return "APEX LEGEND";
            if (level >= 10) return "TITAN CHALLENGER";
            if (level >= 6) return "FOUNDRY VETERAN";
            if (level >= 3) return "STREET CONTENDER";
            return "SCRAPYARD ROOKIE";
        }

        public RobotStats ComputeStatsForLoadout(
            string headId, string torsoId, string lArmId, string rArmId, string legsId, string coreId,
            int levelOverride = 0, string passiveAbilityId = null, string skeletonId = null)
        {
            string[] ids = { headId, torsoId, lArmId, rArmId, legsId, coreId };
            var total = new RobotStats();
            var brandCounts = new Dictionary<RobotBrand, int>();

            string resolvedSkelId = !string.IsNullOrEmpty(skeletonId) ? skeletonId : Save.equippedSkeletonId;
            var skel = Database.GetSkeleton(resolvedSkelId);
            if (skel != null)
            {
                int skelLvl = levelOverride > 0 ? levelOverride : Save.GetPartLevel(skel.id);
                total += skel.baseStats.ScaledForLevel(skelLvl);
                if (!brandCounts.ContainsKey(skel.brand)) brandCounts[skel.brand] = 0;
                brandCounts[skel.brand]++;
            }

            foreach (string id in ids)
            {
                var part = Database.GetPart(id);
                if (part != null)
                {
                    int lvl = levelOverride > 0 ? levelOverride : Save.GetPartLevel(id);
                    total += part.baseStats.ScaledForLevel(lvl);
                    if (!brandCounts.ContainsKey(part.brand)) brandCounts[part.brand] = 0;
                    brandCounts[part.brand]++;
                }
            }

            total += ComputeSetBonusStats(brandCounts);

            if (!string.IsNullOrEmpty(passiveAbilityId))
            {
                var passive = Database.GetAbility(passiveAbilityId);
                if (passive != null && passive.isPassive)
                {
                    total.maxHp += passive.passiveHpBonus;
                    total.overdriveGain += passive.passiveOverdriveBonus;
                }
            }

            var fusion = EvaluateFusionCalibration(resolvedSkelId, headId, torsoId, lArmId, rArmId, legsId, coreId);
            if (fusion.hasSeriBComponent)
            {
                total.speed = Mathf.Max(6f, Mathf.Round(total.speed * fusion.speedMultiplier));
                if (fusion.isPureSeriB)
                {
                    total.critChance = Mathf.Min(0.55f, total.critChance + 0.03f);
                }
            }

            return total;
        }

        public Dictionary<RobotBrand, int> ComputeBrandCounts(string headId, string torsoId, string lArmId, string rArmId, string legsId, string coreId, string skeletonId = null)
        {
            string[] ids = { headId, torsoId, lArmId, rArmId, legsId, coreId };
            var counts = new Dictionary<RobotBrand, int>();
            string resolvedSkelId = !string.IsNullOrEmpty(skeletonId) ? skeletonId : Save.equippedSkeletonId;
            var skel = Database.GetSkeleton(resolvedSkelId);
            if (skel != null)
            {
                counts[skel.brand] = 1;
            }
            foreach (string id in ids)
            {
                var part = Database.GetPart(id);
                if (part == null) continue;
                if (!counts.ContainsKey(part.brand)) counts[part.brand] = 0;
                counts[part.brand]++;
            }
            return counts;
        }

        public static RobotStats ComputeSetBonusStats(Dictionary<RobotBrand, int> brandCounts)
        {
            var bonus = new RobotStats();
            if (brandCounts == null) return bonus;

            foreach (var kv in brandCounts)
            {
                int count = kv.Value;
                if (count < 3) continue;
                bool fullSet = count >= 6;

                switch (kv.Key)
                {
                    case RobotBrand.Scrapworks:
                        bonus.maxHp += fullSet ? 60 : 25;
                        bonus.defense += fullSet ? 12 : 5;
                        break;
                    case RobotBrand.VoltTech:
                        bonus.speed += fullSet ? 22 : 10;
                        bonus.overdriveGain += fullSet ? 26 : 12;
                        break;
                    case RobotBrand.TitanForge:
                        bonus.attack += fullSet ? 32 : 14;
                        bonus.defense += fullSet ? 24 : 10;
                        break;
                    case RobotBrand.MantisLabs:
                        bonus.speed += fullSet ? 24 : 12;
                        bonus.critChance += fullSet ? 0.14f : 0.06f;
                        break;
                    case RobotBrand.PyroCore:
                        bonus.attack += fullSet ? 40 : 18;
                        bonus.stamina += fullSet ? 45 : 20;
                        break;
                    case RobotBrand.ApexCorp:
                        bonus.maxHp += fullSet ? 90 : 40;
                        bonus.attack += fullSet ? 40 : 18;
                        bonus.speed += fullSet ? 15 : 0;
                        break;
                    case RobotBrand.NomadAero:
                        bonus.speed += fullSet ? 28 : 14;
                        bonus.stamina += fullSet ? 38 : 18;
                        bonus.critChance += fullSet ? 0.10f : 0.04f;
                        break;
                    case RobotBrand.SyndicateBlack:
                        bonus.attack += fullSet ? 38 : 16;
                        bonus.critChance += fullSet ? 0.15f : 0.06f;
                        bonus.overdriveGain += fullSet ? 24 : 10;
                        break;
                }
            }
            return bonus;
        }

        public bool IsTierGateMet(int requiredPilotLevel, int requiredWins, out string reason)
        {
            int curLvl = Mathf.Max(1, Save.pilotLevel);
            int curWins = Mathf.Max(0, Save.totalWins);
            if (curLvl < requiredPilotLevel)
            {
                reason = $"REQ LV.{requiredPilotLevel}";
                return false;
            }
            if (curWins < requiredWins)
            {
                reason = $"REQ {requiredWins}W";
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public bool IsSkeletonOwned(string skeletonId) => Save.ownedSkeletonIds != null && Save.ownedSkeletonIds.Contains(skeletonId);
        public bool IsPartOwned(string partId) => Save.ownedPartIds.Contains(partId);
        public bool IsPresetOwned(string presetId) => Save.ownedPresetIds.Contains(presetId);
        public bool IsAbilityOwned(string abilityId) => Save.ownedAbilityIds.Contains(abilityId);
        public bool IsColorOwned(string colorId) => Save.ownedColorIds.Contains(colorId);
        public bool IsFinishOwned(int finishIndex) => Save.ownedFinishIndices != null && Save.ownedFinishIndices.Contains(finishIndex);

        public int GetAvailableSkillPoints()
        {
            int earned = Mathf.Max(0, Save.pilotLevel - 1) + Mathf.Max(0, Save.bonusSkillPoints);
            return Mathf.Max(0, earned - Mathf.Max(0, Save.spentSkillPoints));
        }

        public bool IsSkillUnlocked(string skillId)
        {
            return Save.unlockedSkillIds != null && Save.unlockedSkillIds.Contains(skillId);
        }

        public bool AreSkillPrerequisitesMet(SkillNodeDef node)
        {
            if (node == null) return false;
            return string.IsNullOrEmpty(node.prerequisiteId) || IsSkillUnlocked(node.prerequisiteId);
        }

        public bool CanUnlockSkillWithPoints(string skillId)
        {
            var node = SkillTreeCatalog.Get(skillId);
            if (node == null || IsSkillUnlocked(skillId)) return false;
            return AreSkillPrerequisitesMet(node) && GetAvailableSkillPoints() >= node.costSkillPoints;
        }

        public bool CanUnlockSkillWithScrap(string skillId)
        {
            var node = SkillTreeCatalog.Get(skillId);
            if (node == null || IsSkillUnlocked(skillId)) return false;
            return AreSkillPrerequisitesMet(node) && Save.scrapCredits >= node.costScrap;
        }

        public bool TryUnlockSkill(string skillId, bool useScrap)
        {
            var node = SkillTreeCatalog.Get(skillId);
            if (node == null || IsSkillUnlocked(skillId) || !AreSkillPrerequisitesMet(node)) return false;
            if (useScrap)
            {
                if (Save.scrapCredits < node.costScrap) return false;
                Save.scrapCredits -= node.costScrap;
            }
            else
            {
                if (GetAvailableSkillPoints() < node.costSkillPoints) return false;
                Save.spentSkillPoints += node.costSkillPoints;
            }
            if (Save.unlockedSkillIds == null) Save.unlockedSkillIds = new List<string>();
            Save.unlockedSkillIds.Add(skillId);
            return true;
        }

        public bool IsSignatureUnlocked(string sigId)
        {
            return Save.unlockedSignatureIds != null && Save.unlockedSignatureIds.Contains(sigId);
        }

        public bool TryUnlockSignature(string sigId, bool useScrap)
        {
            var sig = SeriASignatureCatalog.GetById(sigId);
            if (sig == null || IsSignatureUnlocked(sigId)) return false;
            if (useScrap)
            {
                if (Save.scrapCredits < sig.costScrap) return false;
                Save.scrapCredits -= sig.costScrap;
            }
            else
            {
                if (GetAvailableSkillPoints() < sig.costSkillPoints) return false;
                Save.spentSkillPoints += sig.costSkillPoints;
            }
            if (Save.unlockedSignatureIds == null) Save.unlockedSignatureIds = new List<string>();
            Save.unlockedSignatureIds.Add(sigId);
            return true;
        }

        public CombatSkillModifiers ComputeCombatSkillModifiers()
        {
            return SkillTreeCatalog.Evaluate(Save.unlockedSkillIds);
        }

        public PartSignatureDef GetActiveEquippedSignature()
        {
            return SeriASignatureCatalog.ResolveBestSignatureForLoadout(
                Save.equippedHeadId,
                Save.equippedTorsoId,
                Save.equippedLeftArmId,
                Save.equippedRightArmId,
                Save.equippedLegsId,
                Save.equippedCoreId,
                IsSignatureUnlocked);
        }

        public bool TryBuySkeleton(string skeletonId, bool autoEquip = true)
        {
            var skel = Database.GetSkeleton(skeletonId);
            if (skel == null || skel.id != skeletonId || IsSkeletonOwned(skeletonId)) return false;
            if (!IsTierGateMet(skel.requiredPilotLevel, skel.requiredWins, out _)) return false;
            if (Save.scrapCredits < skel.buyCostScrap) return false;

            Save.scrapCredits -= skel.buyCostScrap;
            if (Save.ownedSkeletonIds == null) Save.ownedSkeletonIds = new List<string>();
            Save.ownedSkeletonIds.Add(skeletonId);
            Save.SetPartLevel(skeletonId, 1);
            if (autoEquip)
            {
                Save.equippedSkeletonId = skeletonId;
                Save.equippedColorId = "color_asset_default";
            }
            return true;
        }

        public bool TryEquipSkeleton(string skeletonId)
        {
            var skel = Database.GetSkeleton(skeletonId);
            if (skel == null || skel.id != skeletonId || !IsSkeletonOwned(skeletonId)) return false;
            Save.equippedSkeletonId = skeletonId;
            Save.equippedColorId = "color_asset_default";
            return true;
        }

        public bool TryUpgradeSkeleton(string skeletonId)
        {
            var skel = Database.GetSkeleton(skeletonId);
            if (skel == null || skel.id != skeletonId || !IsSkeletonOwned(skeletonId)) return false;
            int currentLvl = Save.GetPartLevel(skeletonId);
            if (currentLvl >= MaxPartLevel) return false;

            int scrapCost = skel.GetUpgradeScrapCost(currentLvl);
            int shardCost = skel.GetUpgradeShardsCost(currentLvl);
            if (Save.scrapCredits < scrapCost || Save.gearShards < shardCost) return false;

            Save.scrapCredits -= scrapCost;
            Save.gearShards -= shardCost;
            Save.SetPartLevel(skeletonId, currentLvl + 1);
            Save.totalUpgradesPerformed++;
            return true;
        }

        public bool TryBuyPart(string partId, bool autoEquip = true)
        {
            var part = Database.GetPart(partId);
            if (part == null || IsPartOwned(partId)) return false;
            if (!IsTierGateMet(part.requiredPilotLevel, part.requiredWins, out _)) return false;
            if (Save.scrapCredits < part.buyCostScrap) return false;

            Save.scrapCredits -= part.buyCostScrap;
            Save.ownedPartIds.Add(partId);
            Save.SetPartLevel(partId, 1);
            if (autoEquip) Save.SetEquippedPartId(part.slot, partId);
            return true;
        }

        public bool TryEquipPart(string partId)
        {
            var part = Database.GetPart(partId);
            if (part == null || !IsPartOwned(partId)) return false;
            Save.SetEquippedPartId(part.slot, partId);
            return true;
        }

        public bool TryUpgradePart(string partId)
        {
            var part = Database.GetPart(partId);
            if (part == null || !IsPartOwned(partId)) return false;
            int currentLvl = Save.GetPartLevel(partId);
            if (currentLvl >= MaxPartLevel) return false;

            int scrapCost = part.GetUpgradeScrapCost(currentLvl);
            int shardCost = part.GetUpgradeShardsCost(currentLvl);
            if (Save.scrapCredits < scrapCost || Save.gearShards < shardCost) return false;

            Save.scrapCredits -= scrapCost;
            Save.gearShards -= shardCost;
            Save.SetPartLevel(partId, currentLvl + 1);
            Save.totalUpgradesPerformed++;
            return true;
        }

        public static WeightClass GetWeightClass(RobotStats stats)
        {
            float massScore = stats.maxHp + stats.defense * 3.2f;
            if (massScore >= 520f) return WeightClass.Heavy;
            if (massScore >= 360f) return WeightClass.Medium;
            return WeightClass.Light;
        }

        public bool TrySalvagePart(string partId, out int scrapOut, out int shardsOut)
        {
            scrapOut = 0;
            shardsOut = 0;
            var part = Database.GetPart(partId);
            if (part == null || !IsPartOwned(partId)) return false;
            if (Save.GetEquippedPartId(part.slot) == partId) return false;
            if (part.buyCostScrap == 0) return false; // Protect starter parts

            int lvl = Save.GetPartLevel(partId);
            scrapOut = Mathf.Max(65, Mathf.RoundToInt(part.buyCostScrap * 0.45f) + (lvl - 1) * 45);
            shardsOut = 2 + (int)part.rarity * 2 + (lvl - 1) * 2;
            Save.ownedPartIds.Remove(partId);
            Save.scrapCredits += scrapOut;
            Save.gearShards += shardsOut;
            return true;
        }

        public bool TryBuyPreset(string presetId, bool autoEquip = true)
        {
            var preset = Database.GetPreset(presetId);
            if (preset == null || IsPresetOwned(presetId)) return false;
            if (!IsTierGateMet(preset.requiredPilotLevel, preset.requiredWins, out _)) return false;
            if (Save.scrapCredits < preset.buyCostScrap) return false;

            Save.scrapCredits -= preset.buyCostScrap;
            Save.ownedPresetIds.Add(presetId);

            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
            {
                string pId = preset.GetPartIdForSlot(slot);
                if (!string.IsNullOrEmpty(pId) && !IsPartOwned(pId))
                {
                    Save.ownedPartIds.Add(pId);
                    Save.SetPartLevel(pId, 1);
                }
            }

            if (!string.IsNullOrEmpty(preset.skeletonId) && !IsSkeletonOwned(preset.skeletonId))
            {
                if (Save.ownedSkeletonIds == null) Save.ownedSkeletonIds = new List<string>();
                Save.ownedSkeletonIds.Add(preset.skeletonId);
                Save.SetPartLevel(preset.skeletonId, 1);
            }

            if (!string.IsNullOrEmpty(preset.defaultColorSchemeId) && !IsColorOwned(preset.defaultColorSchemeId))
            {
                Save.ownedColorIds.Add(preset.defaultColorSchemeId);
            }

            if (autoEquip) EquipPreset(presetId);
            return true;
        }

        public bool EquipPreset(string presetId)
        {
            var preset = Database.GetPreset(presetId);
            if (preset == null || !IsPresetOwned(presetId)) return false;

            if (!string.IsNullOrEmpty(preset.skeletonId) && IsSkeletonOwned(preset.skeletonId))
            {
                Save.equippedSkeletonId = preset.skeletonId;
            }

            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
            {
                string pId = preset.GetPartIdForSlot(slot);
                if (!string.IsNullOrEmpty(pId) && IsPartOwned(pId))
                {
                    Save.SetEquippedPartId(slot, pId);
                }
            }

            if (!string.IsNullOrEmpty(preset.defaultColorSchemeId) && IsColorOwned(preset.defaultColorSchemeId))
            {
                Save.equippedColorId = preset.defaultColorSchemeId;
            }
            return true;
        }

        public bool TryPayUndergroundEntry(int entryFee)
        {
            if (entryFee <= 0) return true;
            if (Save.scrapCredits < entryFee) return false;
            Save.scrapCredits -= entryFee;
            return true;
        }

        public bool TryBuyColor(string colorId, bool autoEquip = true)
        {
            var scheme = Database.GetColorScheme(colorId);
            if (scheme == null || IsColorOwned(colorId)) return false;
            if (Save.scrapCredits < scheme.unlockCostScrap) return false;

            Save.scrapCredits -= scheme.unlockCostScrap;
            Save.ownedColorIds.Add(colorId);
            if (autoEquip) Save.equippedColorId = colorId;
            return true;
        }

        public bool TryEquipColor(string colorId)
        {
            if (!IsColorOwned(colorId)) return false;
            Save.equippedColorId = colorId;
            return true;
        }

        public bool TryBuyFinish(int finishIndex, bool autoEquip = true)
        {
            if (finishIndex < 0 || finishIndex >= GameDatabase.FinishCosts.Length) return false;
            if (IsFinishOwned(finishIndex)) return false;
            int cost = GameDatabase.FinishCosts[finishIndex];
            if (Save.scrapCredits < cost) return false;

            Save.scrapCredits -= cost;
            Save.ownedFinishIndices.Add(finishIndex);
            if (autoEquip) Save.equippedFinishIndex = finishIndex;
            return true;
        }

        public bool TryEquipFinish(int finishIndex)
        {
            if (!IsFinishOwned(finishIndex)) return false;
            Save.equippedFinishIndex = finishIndex;
            return true;
        }

        public void SaveCurrentToLoadoutSlot(int slotIndex)
        {
            if (Save.savedLoadouts == null) Save.savedLoadouts = new List<CustomLoadoutSlot>();
            while (Save.savedLoadouts.Count <= slotIndex)
            {
                Save.savedLoadouts.Add(new CustomLoadoutSlot { slotName = $"BUILD {Save.savedLoadouts.Count + 1}" });
            }
            var s = Save.savedLoadouts[slotIndex];
            s.skeletonId = Save.equippedSkeletonId;
            s.headId = Save.equippedHeadId;
            s.torsoId = Save.equippedTorsoId;
            s.leftArmId = Save.equippedLeftArmId;
            s.rightArmId = Save.equippedRightArmId;
            s.legsId = Save.equippedLegsId;
            s.coreId = Save.equippedCoreId;
            s.colorId = Save.equippedColorId;
            s.finishIndex = Save.equippedFinishIndex;
            Save.activeLoadoutIndex = slotIndex;
        }

        public bool LoadFromLoadoutSlot(int slotIndex)
        {
            if (Save.savedLoadouts == null || slotIndex < 0 || slotIndex >= Save.savedLoadouts.Count) return false;
            var s = Save.savedLoadouts[slotIndex];
            if (!string.IsNullOrEmpty(s.skeletonId) && IsSkeletonOwned(s.skeletonId)) Save.equippedSkeletonId = s.skeletonId;
            if (IsPartOwned(s.headId)) Save.equippedHeadId = s.headId;
            if (IsPartOwned(s.torsoId)) Save.equippedTorsoId = s.torsoId;
            if (IsPartOwned(s.leftArmId)) Save.equippedLeftArmId = s.leftArmId;
            if (IsPartOwned(s.rightArmId)) Save.equippedRightArmId = s.rightArmId;
            if (IsPartOwned(s.legsId)) Save.equippedLegsId = s.legsId;
            if (IsPartOwned(s.coreId)) Save.equippedCoreId = s.coreId;
            if (IsColorOwned(s.colorId)) Save.equippedColorId = s.colorId;
            if (IsFinishOwned(s.finishIndex)) Save.equippedFinishIndex = s.finishIndex;
            Save.activeLoadoutIndex = slotIndex;
            return true;
        }

        public void AutoEquipBestOwnedBuild()
        {
            RobotSkeletonData bestSkel = null;
            int bestSkelPwr = -1;
            foreach (var sk in Database.skeletons)
            {
                if (sk == null || !IsSkeletonOwned(sk.id)) continue;
                int pwr = sk.baseStats.ScaledForLevel(Save.GetPartLevel(sk.id)).ComputePowerRating();
                if (pwr > bestSkelPwr) { bestSkelPwr = pwr; bestSkel = sk; }
            }
            if (bestSkel != null) Save.equippedSkeletonId = bestSkel.id;

            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
            {
                var candidates = Database.GetPartsBySlot(slot);
                RobotPartData best = null;
                int bestPwr = -1;
                foreach (var p in candidates)
                {
                    if (!IsPartOwned(p.id)) continue;
                    int pwr = p.baseStats.ScaledForLevel(Save.GetPartLevel(p.id)).ComputePowerRating();
                    if (pwr > bestPwr)
                    {
                        bestPwr = pwr;
                        best = p;
                    }
                }
                if (best != null) Save.SetEquippedPartId(slot, best.id);
            }
        }

        public bool TryUnlockAbility(string abilityId)
        {
            var ab = Database.GetAbility(abilityId);
            if (ab == null || IsAbilityOwned(abilityId)) return false;
            if (Save.scrapCredits < ab.unlockCostScrap || Save.gearShards < ab.unlockCostShards) return false;

            Save.scrapCredits -= ab.unlockCostScrap;
            Save.gearShards -= ab.unlockCostShards;
            Save.ownedAbilityIds.Add(abilityId);

            if (ab.isPassive && string.IsNullOrEmpty(Save.equippedPassiveId))
            {
                Save.equippedPassiveId = abilityId;
            }
            else if (!ab.isPassive)
            {
                if (string.IsNullOrEmpty(Save.equippedSpecial1Id)) Save.equippedSpecial1Id = abilityId;
                else if (string.IsNullOrEmpty(Save.equippedSpecial2Id) && Save.equippedSpecial1Id != abilityId) Save.equippedSpecial2Id = abilityId;
            }
            return true;
        }

        public bool TryEquipAbility(string abilityId, int activeSlotIndex = 0)
        {
            var ab = Database.GetAbility(abilityId);
            if (ab == null || !IsAbilityOwned(abilityId)) return false;

            if (ab.isPassive) Save.equippedPassiveId = abilityId;
            else if (activeSlotIndex == 0)
            {
                if (Save.equippedSpecial2Id == abilityId) Save.equippedSpecial2Id = Save.equippedSpecial1Id;
                Save.equippedSpecial1Id = abilityId;
            }
            else
            {
                if (Save.equippedSpecial1Id == abilityId) Save.equippedSpecial1Id = Save.equippedSpecial2Id;
                Save.equippedSpecial2Id = abilityId;
            }
            return true;
        }

        public bool IsOpponentUnlocked(OpponentData opp)
        {
            if (opp == null) return false;
            if (opp.isUnderground)
            {
                if (opp.matchIndex == 0) return true;
                var allUg = Database.GetUndergroundOpponents();
                for (int i = 0; i < allUg.Count; i++)
                {
                    if (allUg[i].matchIndex == opp.matchIndex - 1)
                        return Save.completedUndergroundIds != null && Save.completedUndergroundIds.Contains(allUg[i].id);
                }
                return true;
            }

            if (opp.leagueIndex == 0 && opp.matchIndex == 0) return true;

            var allInLeague = Database.GetOpponentsInLeague(opp.leagueIndex);
            if (opp.matchIndex > 0)
            {
                for (int i = 0; i < allInLeague.Count; i++)
                {
                    if (allInLeague[i].matchIndex == opp.matchIndex - 1)
                        return Save.completedOpponentIds.Contains(allInLeague[i].id);
                }
            }
            else if (opp.leagueIndex > 0)
            {
                var prevLeague = Database.GetOpponentsInLeague(opp.leagueIndex - 1);
                if (prevLeague.Count > 0)
                    return Save.completedOpponentIds.Contains(prevLeague[prevLeague.Count - 1].id);
            }
            return true;
        }

        public class MatchRewardSummary
        {
            public int scrapEarned;
            public int shardsEarned;
            public int xpEarned;
            public bool leveledUp;
            public int newPilotLevel;
            public string salvageHeadline;
        }

        public void RecordMatchResult(bool playerWon, bool byKO, int stars, OpponentData opponent, out int scrapEarned, out int shardsEarned)
        {
            var summary = RecordMatchResultDetailed(playerWon, byKO, stars, opponent, 0, 0);
            scrapEarned = summary.scrapEarned;
            shardsEarned = summary.shardsEarned;
        }

        public MatchRewardSummary RecordMatchResultDetailed(bool playerWon, bool byKO, int stars, OpponentData opponent, int sweetSpotsLanded, int countersLanded)
        {
            var summary = new MatchRewardSummary();
            Save.dailyMatchesPlayed++;
            Save.contractCountersLanded += Mathf.Max(0, countersLanded);
            Save.totalCountersAllTime += Mathf.Max(0, countersLanded);

            if (playerWon)
            {
                Save.totalWins++;
                Save.winStreak++;
                Save.contractWinsScored++;
                if (byKO)
                {
                    Save.totalKOs++;
                    Save.dailyKOsScored++;
                    Save.contractKOsScored++;
                }

                float streakMult = 1f + Mathf.Min(Save.winStreak - 1, 5) * 0.08f;
                int baseScrap = opponent != null ? opponent.rewardScrap : 100;
                int baseShards = opponent != null ? opponent.rewardShards : 5;
                if (opponent != null && opponent.isUnderground && opponent.mutator == UndergroundMutator.DoubleStakes)
                {
                    baseScrap *= 2;
                    baseShards = Mathf.RoundToInt(baseShards * 1.5f);
                }
                int koBonus = byKO ? Mathf.RoundToInt(baseScrap * 0.22f) : 0;
                int skillBonusScrap = sweetSpotsLanded * 10 + countersLanded * 14;

                summary.scrapEarned = Mathf.RoundToInt((baseScrap + koBonus) * streakMult) + skillBonusScrap;
                summary.shardsEarned = baseShards + (byKO ? 2 : 0) + (countersLanded >= 2 ? 1 : 0);
                summary.xpEarned = (opponent != null ? (45 + opponent.leagueIndex * 24) : 40)
                    + (byKO ? 25 : 0) + sweetSpotsLanded * 6 + countersLanded * 9;

                if (opponent != null)
                {
                    if (opponent.isUnderground)
                    {
                        if (Save.completedUndergroundIds == null) Save.completedUndergroundIds = new List<string>();
                        if (!Save.completedUndergroundIds.Contains(opponent.id))
                            Save.completedUndergroundIds.Add(opponent.id);
                        Save.undergroundWins++;
                    }
                    else
                    {
                        if (!Save.completedOpponentIds.Contains(opponent.id))
                            Save.completedOpponentIds.Add(opponent.id);
                    }
                    Save.SetOpponentStars(opponent.id, stars);
                }
            }
            else
            {
                Save.winStreak = 0;
                summary.scrapEarned = (opponent != null ? Mathf.Max(35, opponent.rewardScrap / 5) : 40)
                    + sweetSpotsLanded * 6 + countersLanded * 8;
                summary.shardsEarned = 2;
                summary.xpEarned = 24 + sweetSpotsLanded * 4 + countersLanded * 6;
            }

            Save.scrapCredits += summary.scrapEarned;
            Save.gearShards += summary.shardsEarned;

            int prevLvl = Mathf.Max(1, Save.pilotLevel);
            Save.pilotLevel = prevLvl;
            Save.pilotXp += summary.xpEarned;
            while (Save.pilotXp >= GetXpRequiredForNextLevel(Save.pilotLevel))
            {
                Save.pilotXp -= GetXpRequiredForNextLevel(Save.pilotLevel);
                Save.pilotLevel++;
            }
            summary.leveledUp = Save.pilotLevel > prevLvl;
            summary.newPilotLevel = Save.pilotLevel;

            bool triggerSalvage = playerWon && (byKO || stars >= 3 || (Save.totalWins % 3 == 0));
            if (triggerSalvage && Database != null && Database.parts != null)
            {
                RobotPartData dropCandidate = null;
                foreach (var p in Database.parts)
                {
                    if (p == null || p.isBlackMarket || IsPartOwned(p.id)) continue;
                    if (!IsTierGateMet(p.requiredPilotLevel, p.requiredWins, out _)) continue;
                    if (p.rarity == PartRarity.Common || p.rarity == PartRarity.Rare)
                    {
                        dropCandidate = p;
                        break;
                    }
                }
                if (dropCandidate != null)
                {
                    Save.ownedPartIds.Add(dropCandidate.id);
                    summary.salvageHeadline = $"SALVAGE CRATE UNLOCKED: {dropCandidate.displayName.ToUpperInvariant()} ({dropCandidate.slot})!";
                }
                else
                {
                    int bonusScrap = 65;
                    Save.scrapCredits += bonusScrap;
                    summary.scrapEarned += bonusScrap;
                    summary.salvageHeadline = "SALVAGE CRATE: +65 DUPLICATE PART SCRAP!";
                }
            }

            return summary;
        }

        private void GetContractTargetAndProgress(int index, out string label, out int progress, out int target, out int rewardScrap, out int rewardShards, out bool claimed)
        {
            int tier = Mathf.Max(1, Save.contractTier);
            switch (index)
            {
                case 0:
                    target = 3 + (tier - 1) * 2;
                    progress = Mathf.Min(target, Save.contractCountersLanded);
                    rewardScrap = 160 + (tier - 1) * 60;
                    rewardShards = 8 + (tier - 1) * 3;
                    label = $"CONTRACT T{tier}: Land {target} Counters ({progress}/{target}) -> +{rewardScrap} Scrap";
                    claimed = Save.contract1Claimed;
                    break;
                case 1:
                    target = 2 + (tier - 1);
                    progress = Mathf.Min(target, Save.contractKOsScored);
                    rewardScrap = 220 + (tier - 1) * 75;
                    rewardShards = 12 + (tier - 1) * 4;
                    label = $"CONTRACT T{tier}: Score {target} K.O.s ({progress}/{target}) -> +{rewardScrap} Scrap";
                    claimed = Save.contract2Claimed;
                    break;
                default:
                    target = 3 + (tier - 1) * 2;
                    progress = Mathf.Min(target, Save.contractWinsScored);
                    rewardScrap = 240 + (tier - 1) * 80;
                    rewardShards = 14 + (tier - 1) * 4;
                    label = $"CONTRACT T{tier}: Win {target} Bouts ({progress}/{target}) -> +{rewardScrap} Scrap";
                    claimed = Save.contract3Claimed;
                    break;
            }
        }

        public string GetContractSummary(int index, out bool claimed)
        {
            GetContractTargetAndProgress(index, out string label, out _, out _, out _, out _, out claimed);
            return claimed ? $"CONTRACT T{Mathf.Max(1, Save.contractTier)}: COMPLETED" : label;
        }

        public bool CanClaimContract(int index)
        {
            GetContractTargetAndProgress(index, out _, out int progress, out int target, out _, out _, out bool claimed);
            return !claimed && progress >= target;
        }

        public bool TryClaimContract(int index)
        {
            if (!CanClaimContract(index)) return false;
            GetContractTargetAndProgress(index, out _, out _, out _, out int rewardScrap, out int rewardShards, out _);

            Save.scrapCredits += rewardScrap;
            Save.gearShards += rewardShards;
            Save.pilotXp += 35;
            while (Save.pilotXp >= GetXpRequiredForNextLevel(Save.pilotLevel))
            {
                Save.pilotXp -= GetXpRequiredForNextLevel(Save.pilotLevel);
                Save.pilotLevel++;
            }

            if (index == 0) Save.contract1Claimed = true;
            else if (index == 1) Save.contract2Claimed = true;
            else Save.contract3Claimed = true;

            if (Save.contract1Claimed && Save.contract2Claimed && Save.contract3Claimed)
            {
                Save.contractTier++;
                Save.contractCountersLanded = 0;
                Save.contractKOsScored = 0;
                Save.contractWinsScored = 0;
                Save.contract1Claimed = false;
                Save.contract2Claimed = false;
                Save.contract3Claimed = false;
            }
            return true;
        }

        public bool CanClaimDailyMission() => !Save.dailyMissionClaimed && Save.dailyMatchesPlayed >= 3;

        public bool TryClaimDailyMission()
        {
            if (!CanClaimDailyMission()) return false;
            Save.dailyMissionClaimed = true;
            Save.scrapCredits += 300;
            Save.gearShards += 18;
            return true;
        }
    }
}
