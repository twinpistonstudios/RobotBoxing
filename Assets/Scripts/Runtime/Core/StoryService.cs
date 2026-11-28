using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Core
{
    public class StoryService
    {
        public GameDatabase Database { get; }
        public PlayerSaveData Save { get; }
        public ProgressionService Progression { get; }

        public StoryService(GameDatabase db, PlayerSaveData save, ProgressionService progression)
        {
            Database = db;
            Save = save;
            Progression = progression;
        }

        public bool IsCampaignFinished
        {
            get
            {
                var all = StoryCampaignCatalog.GetAllQuests();
                return Save.currentStoryQuestIndex >= all.Count;
            }
        }

        public StoryQuestDef GetCurrentQuest()
        {
            var all = StoryCampaignCatalog.GetAllQuests();
            if (all.Count == 0) return null;
            int idx = Mathf.Clamp(Save.currentStoryQuestIndex, 0, all.Count - 1);
            if (Save.currentStoryQuestIndex >= all.Count) return null;
            return all[idx];
        }

        public void GetQuestProgress(StoryQuestDef q, out int current, out int target)
        {
            if (q == null)
            {
                current = 0;
                target = 1;
                return;
            }
            target = Mathf.Max(1, q.targetCount);
            switch (q.questType)
            {
                case StoryQuestType.TalkToNPC:
                    current = Save.talkedNpcIds != null && Save.talkedNpcIds.Contains(q.targetId) ? 1 : 0;
                    break;
                case StoryQuestType.LootCrates:
                    current = Mathf.Min(target, Save.totalCratesLooted);
                    break;
                case StoryQuestType.WinTournament:
                    current = Save.completedTournamentIds != null && Save.completedTournamentIds.Contains(q.targetId) ? 1 : 0;
                    break;
                case StoryQuestType.UpgradePart:
                    current = Mathf.Min(target, Save.totalUpgradesPerformed);
                    break;
                case StoryQuestType.ScoreCounters:
                    current = Mathf.Min(target, Save.totalCountersAllTime);
                    break;
                case StoryQuestType.ReachPilotLevel:
                    current = Mathf.Min(target, Save.pilotLevel);
                    break;
                case StoryQuestType.ReachPowerRating:
                    int pwr = Progression != null ? Progression.ComputePlayerTotalStats().ComputePowerRating() : 0;
                    current = Mathf.Min(target, pwr);
                    break;
                default:
                    current = 0;
                    break;
            }
        }

        public bool IsCurrentQuestReadyToClaim()
        {
            var q = GetCurrentQuest();
            if (q == null) return false;
            GetQuestProgress(q, out int cur, out int tgt);
            return cur >= tgt;
        }

        public void NotifyNpcTalked(string npcId)
        {
            if (string.IsNullOrEmpty(npcId) || Save.talkedNpcIds == null) return;
            if (!Save.talkedNpcIds.Contains(npcId))
                Save.talkedNpcIds.Add(npcId);
        }

        public bool TryLootCrate(string crateId, out string lootText)
        {
            lootText = "";
            if (string.IsNullOrEmpty(crateId) || Save.lootedCrateIds == null) return false;
            if (Save.lootedCrateIds.Contains(crateId)) return false;

            Save.lootedCrateIds.Add(crateId);
            Save.totalCratesLooted++;
            int scrap = 95 + Save.totalCratesLooted * 15;
            int shards = 5;
            Save.scrapCredits += scrap;
            Save.gearShards += shards;
            lootText = $"SALVAGED +{scrap} SCRAP & +{shards} SHARDS!";

            if (Database != null && Database.parts != null && Save.totalCratesLooted % 2 == 0)
            {
                foreach (var p in Database.parts)
                {
                    if (p == null || Save.ownedPartIds.Contains(p.id)) continue;
                    if (p.rarity == PartRarity.Common || p.rarity == PartRarity.Rare)
                    {
                        Save.ownedPartIds.Add(p.id);
                        Save.SetPartLevel(p.id, 1);
                        lootText = $"CRATE FIND: {p.displayName.ToUpperInvariant()} + {scrap} SCRAP!";
                        break;
                    }
                }
            }
            return true;
        }

        public bool TryClaimCurrentQuest(out string rewardHeadline)
        {
            rewardHeadline = "";
            var q = GetCurrentQuest();
            if (q == null || !IsCurrentQuestReadyToClaim()) return false;

            Save.scrapCredits += q.rewardScrap;
            Save.gearShards += q.rewardShards;
            Save.pilotXp += q.rewardXp;
            while (Save.pilotXp >= ProgressionService.GetXpRequiredForNextLevel(Save.pilotLevel))
            {
                Save.pilotXp -= ProgressionService.GetXpRequiredForNextLevel(Save.pilotLevel);
                Save.pilotLevel++;
            }

            if (Save.storyCompletedQuestIds != null && !Save.storyCompletedQuestIds.Contains(q.id))
                Save.storyCompletedQuestIds.Add(q.id);

            string itemMsg = "";
            if (!string.IsNullOrEmpty(q.rewardPartOrSkeletonId) && Database != null)
            {
                var sk = Database.GetSkeleton(q.rewardPartOrSkeletonId);
                if (sk != null && sk.id == q.rewardPartOrSkeletonId)
                {
                    if (!Save.ownedSkeletonIds.Contains(sk.id))
                    {
                        Save.ownedSkeletonIds.Add(sk.id);
                        Save.SetPartLevel(sk.id, 1);
                        itemMsg = $" + UNLOCKED {sk.displayName.ToUpperInvariant()}!";
                    }
                    else
                    {
                        Save.scrapCredits += 140;
                        itemMsg = " + 140 SALVAGE SCRAP!";
                    }
                }
                else
                {
                    var pt = Database.GetPart(q.rewardPartOrSkeletonId);
                    if (pt != null)
                    {
                        if (!Save.ownedPartIds.Contains(pt.id))
                        {
                            Save.ownedPartIds.Add(pt.id);
                            Save.SetPartLevel(pt.id, 1);
                            itemMsg = $" + UNLOCKED {pt.displayName.ToUpperInvariant()}!";
                        }
                        else
                        {
                            Save.scrapCredits += 100;
                            itemMsg = " + 100 SALVAGE SCRAP!";
                        }
                    }
                }
            }

            rewardHeadline = $"+{q.rewardScrap} SCRAP, +{q.rewardShards} SHARDS, +{q.rewardXp} XP{itemMsg}";
            Save.currentStoryQuestIndex++;
            return true;
        }
    }
}
