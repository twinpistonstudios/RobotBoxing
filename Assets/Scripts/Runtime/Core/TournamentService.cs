using System.Collections.Generic;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Core
{
    public class TournamentService
    {
        public GameDatabase Database { get; }
        public PlayerSaveData Save { get; }

        public TournamentService(GameDatabase db, PlayerSaveData save)
        {
            Database = db;
            Save = save;
        }

        public bool HasActiveBracket => !string.IsNullOrEmpty(Save.activeTournamentId)
            && Save.activeTournamentSeedOpponentIds != null
            && Save.activeTournamentSeedOpponentIds.Count > 0;

        public TournamentData GetActiveTournament()
        {
            return Database != null && !string.IsNullOrEmpty(Save.activeTournamentId)
                ? Database.GetTournament(Save.activeTournamentId)
                : null;
        }

        public int GetTotalRounds(TournamentData t)
        {
            if (t == null || t.isEndless) return 1;
            return t.bracketSize >= 8 ? 3 : 2;
        }

        public string GetRoundLabel(TournamentData t, int roundIdx)
        {
            if (t == null) return "MATCH";
            if (t.isEndless) return $"ENDLESS WAVE {Save.endlessCurrentStreak + 1}";
            if (t.bracketSize >= 8)
            {
                if (roundIdx == 0) return "QUARTERFINAL";
                if (roundIdx == 1) return "SEMIFINAL";
                return "GRAND FINAL";
            }
            return roundIdx == 0 ? "SEMIFINAL" : "FINAL";
        }

        public bool IsUnlocked(TournamentData t)
        {
            if (t == null) return false;
            int unlockedChapter = 1;
            if (Save.storyCompletedQuestIds != null && Save.storyCompletedQuestIds.Count >= 3)
                unlockedChapter = 1 + Save.storyCompletedQuestIds.Count / 3;
            return unlockedChapter >= t.requiredChapterIndex || Save.completedTournamentIds.Contains(t.id);
        }

        public bool TryEnterTournament(string tournamentId)
        {
            if (Database == null) return false;
            var t = Database.GetTournament(tournamentId);
            if (t == null) return false;

            if (Save.scrapCredits < t.entryFeeScrap) return false;
            Save.scrapCredits -= t.entryFeeScrap;

            if (t.isEndless)
            {
                Save.activeTournamentId = t.id;
                Save.activeTournamentRound = 0;
                Save.endlessCurrentStreak = 0;
                Save.activeTournamentSeedOpponentIds.Clear();
                PickNextEndlessOpponent(t);
                return true;
            }

            int rounds = GetTotalRounds(t);
            Save.activeTournamentId = t.id;
            Save.activeTournamentRound = 0;
            Save.activeTournamentSeedOpponentIds.Clear();

            var pool = new List<string>();
            if (t.opponentIds != null)
            {
                for (int i = 0; i < t.opponentIds.Length; i++)
                {
                    if (!string.IsNullOrEmpty(t.opponentIds[i]))
                        pool.Add(t.opponentIds[i]);
                }
            }
            if (pool.Count == 0 && Database.opponents != null)
            {
                foreach (var opp in Database.opponents)
                {
                    if (opp != null) pool.Add(opp.id);
                }
            }

            for (int r = 0; r < rounds; r++)
            {
                string picked = pool[Mathf.Clamp(r, 0, pool.Count - 1)];
                if (pool.Count > rounds && r < rounds - 1)
                {
                    int idx = Random.Range(0, pool.Count - 1);
                    picked = pool[idx];
                    pool.RemoveAt(idx);
                }
                Save.activeTournamentSeedOpponentIds.Add(picked);
            }
            return true;
        }

        private void PickNextEndlessOpponent(TournamentData t)
        {
            Save.activeTournamentSeedOpponentIds.Clear();
            if (Database == null || Database.opponents == null || Database.opponents.Count == 0) return;
            int idx = Random.Range(0, Database.opponents.Count);
            Save.activeTournamentSeedOpponentIds.Add(Database.opponents[idx].id);
        }

        public OpponentData GetCurrentBracketOpponent()
        {
            if (!HasActiveBracket || Database == null) return null;
            int idx = Mathf.Clamp(Save.activeTournamentRound, 0, Save.activeTournamentSeedOpponentIds.Count - 1);
            return Database.GetOpponent(Save.activeTournamentSeedOpponentIds[idx]);
        }

        public void AbandonActiveTournament()
        {
            Save.activeTournamentId = "";
            Save.activeTournamentRound = 0;
            Save.endlessCurrentStreak = 0;
            Save.activeTournamentSeedOpponentIds.Clear();
        }

        public void RecordTournamentMatchOutcome(
            bool won,
            out string droppedPartName,
            out int bonusScrap,
            out int bonusShards,
            out bool tournamentCompleted)
        {
            droppedPartName = "";
            bonusScrap = 0;
            bonusShards = 0;
            tournamentCompleted = false;

            var t = GetActiveTournament();
            if (t == null) return;

            if (!won)
            {
                AbandonActiveTournament();
                return;
            }

            if (t.isEndless)
            {
                Save.endlessCurrentStreak++;
                if (Save.endlessCurrentStreak > Save.endlessBestStreak)
                    Save.endlessBestStreak = Save.endlessCurrentStreak;

                bonusScrap = 90 + Save.endlessCurrentStreak * 35;
                bonusShards = 4 + Save.endlessCurrentStreak;
                Save.scrapCredits += bonusScrap;
                Save.gearShards += bonusShards;

                if (Save.endlessCurrentStreak % 2 == 0)
                {
                    droppedPartName = AwardDropFromPool(t.dropPartIds, true, out int salvageScrap);
                    bonusScrap += salvageScrap;
                }
                PickNextEndlessOpponent(t);
                return;
            }

            int totalRounds = GetTotalRounds(t);
            Save.activeTournamentRound++;

            // Drop a tournament part on Semifinal / Mid-bracket win too!
            if (Save.activeTournamentRound < totalRounds)
            {
                bonusScrap = Mathf.RoundToInt(t.prizeScrap * 0.25f);
                bonusShards = Mathf.RoundToInt(t.prizeShards * 0.25f);
                Save.scrapCredits += bonusScrap;
                Save.gearShards += bonusShards;
                if (Save.activeTournamentRound >= totalRounds - 1 || t.bracketSize >= 8)
                {
                    droppedPartName = AwardDropFromPool(t.dropPartIds, false, out int sScrap);
                    bonusScrap += sScrap;
                }
                return;
            }

            // CHAMPIONSHIP WON!
            tournamentCompleted = true;
            bonusScrap = t.prizeScrap;
            bonusShards = t.prizeShards;
            Save.scrapCredits += bonusScrap;
            Save.gearShards += bonusShards;

            if (!Save.completedTournamentIds.Contains(t.id))
                Save.completedTournamentIds.Add(t.id);

            droppedPartName = AwardChampionDrop(t, out int champScrap);
            bonusScrap += champScrap;

            Save.activeTournamentId = "";
            Save.activeTournamentRound = 0;
            Save.activeTournamentSeedOpponentIds.Clear();
        }

        private string AwardChampionDrop(TournamentData t, out int salvageScrap)
        {
            salvageScrap = 0;
            if (!string.IsNullOrEmpty(t.guaranteedChampionPartId))
            {
                if (TryGrantPartOrSkeleton(t.guaranteedChampionPartId, out string grantedName))
                    return grantedName;
            }
            return AwardDropFromPool(t.dropPartIds, true, out salvageScrap);
        }

        private string AwardDropFromPool(string[] pool, bool grantSalvageIfOwned, out int salvageScrap)
        {
            salvageScrap = 0;
            if (pool != null && pool.Length > 0)
            {
                var unowned = new List<string>();
                for (int i = 0; i < pool.Length; i++)
                {
                    string id = pool[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    if (!Save.ownedPartIds.Contains(id) && !Save.ownedSkeletonIds.Contains(id))
                        unowned.Add(id);
                }

                if (unowned.Count > 0)
                {
                    string pick = unowned[Random.Range(0, unowned.Count)];
                    if (TryGrantPartOrSkeleton(pick, out string grantedName))
                        return grantedName;
                }
            }

            if (grantSalvageIfOwned)
            {
                salvageScrap = 120;
                Save.scrapCredits += salvageScrap;
                return "DUPES SALVAGED (+120 SCRAP)";
            }
            return "";
        }

        private bool TryGrantPartOrSkeleton(string id, out string displayName)
        {
            displayName = "";
            if (Database == null || string.IsNullOrEmpty(id)) return false;

            var skel = Database.GetSkeleton(id);
            if (skel != null && skel.id == id)
            {
                if (!Save.ownedSkeletonIds.Contains(id))
                {
                    Save.ownedSkeletonIds.Add(id);
                    Save.SetPartLevel(id, 1);
                    displayName = $"{skel.displayName} [FRAME]";
                    return true;
                }
                return false;
            }

            var part = Database.GetPart(id);
            if (part != null)
            {
                if (!Save.ownedPartIds.Contains(id))
                {
                    Save.ownedPartIds.Add(id);
                    Save.SetPartLevel(id, 1);
                    displayName = $"{part.displayName} ({part.slot})";
                    return true;
                }
                return false;
            }
            return false;
        }
    }
}
