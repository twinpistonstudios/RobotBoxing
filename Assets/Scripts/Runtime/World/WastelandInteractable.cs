using IronKnuckle.Core;
using UnityEngine;

namespace IronKnuckle.World
{
    public enum WastelandPointType
    {
        GarageForge = 0,
        TournamentGate = 1,
        StoryNPC = 2,
        SalvageCrate = 3,
        SparringRing = 4,
        BlackMarketVault = 5,
        UndergroundStadium = 6
    }

    public class WastelandInteractable : MonoBehaviour
    {
        public WastelandPointType pointType;
        public string interactableId;
        public string displayTitle;
        public string actionPrompt = "INTERACT";
        public float interactRadius = 4.2f;

        [Header("Contextual Targets")]
        public string tournamentId;
        public string speakerName;
        public string portraitFile;
        [TextArea] public string idleGreeting = "Keep your guard up, scrapper.";

        public GameObject markerRing;

        private void Start()
        {
            RefreshLootedState();
        }

        public void RefreshLootedState()
        {
            if (pointType == WastelandPointType.SalvageCrate && GameManager.Instance != null)
            {
                var looted = GameManager.Instance.SaveData.lootedCrateIds;
                if (looted != null && looted.Contains(interactableId))
                {
                    gameObject.SetActive(false);
                }
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            if (markerRing != null)
            {
                float s = highlighted ? 1.25f : 1.0f;
                markerRing.transform.localScale = new Vector3(s, 1f, s);
            }
        }
    }
}
