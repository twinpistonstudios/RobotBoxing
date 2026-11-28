using UnityEngine;

namespace IronKnuckle.Data
{
    [CreateAssetMenu(menuName = "IronKnuckle/Tournament Data", fileName = "Tournament_")]
    public class TournamentData : ScriptableObject
    {
        public string id;
        public string tournamentName;
        public string subtitle;
        [TextArea] public string description;
        public ArenaTheme arenaTheme = ArenaTheme.RustpitCage;
        public int bracketSize = 4; // 4 or 8 (ignored when isEndless)
        public bool isEndless;
        public int entryFeeScrap = 0;
        public int minPowerRecommended = 220;
        public int requiredChapterIndex = 1;

        [Header("Rewards & Part Drop Pool")]
        public int prizeScrap = 320;
        public int prizeShards = 16;
        public string[] opponentIds;
        public string[] dropPartIds;
        public string guaranteedChampionPartId;
    }
}
