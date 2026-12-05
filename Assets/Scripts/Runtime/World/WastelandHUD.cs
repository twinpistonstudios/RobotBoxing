using IronKnuckle.Core;
using IronKnuckle.UI;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.World
{
    public class WastelandHUD : MonoBehaviour
    {
        public Text headerCurrencyText;
        public Text storyQuestBannerText;
        public Text compassText;
        public Button interactButton;
        public Text interactButtonLabel;
        public Button dashBoostButton;
        public Button mapButton;
        public Button storyJournalButton;
        public Button workshopShortcutButton;
        public Button menuButton;

        public GameObject fastTravelModal;
        public Button closeMapButton;
        public Button[] travelLandmarkButtons;
        public Text toastBannerText;

        public TournamentUI tournamentModal;
        public StoryDialogueUI storyModal;
        public BlackMarketUI blackMarketModal;
        public UndergroundStadiumUI undergroundModal;

        private float toastTimer;

        private void Start()
        {
            if (fastTravelModal != null) fastTravelModal.SetActive(false);
            if (tournamentModal != null) tournamentModal.gameObject.SetActive(false);
            if (storyModal != null) storyModal.gameObject.SetActive(false);
            if (blackMarketModal != null) blackMarketModal.gameObject.SetActive(false);
            if (undergroundModal != null) undergroundModal.gameObject.SetActive(false);
            if (toastBannerText != null) toastBannerText.gameObject.SetActive(false);
            closeMapButton?.onClick.AddListener(() => { if (fastTravelModal != null) fastTravelModal.SetActive(false); });
        }

        public void RefreshHeaderAndQuest()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var save = gm.SaveData;

            if (headerCurrencyText != null)
            {
                int pwr = gm.Progression.ComputePlayerTotalStats().ComputePowerRating();
                headerCurrencyText.text = $"WASTELAND COMPOUND  |  PWR {pwr}  |  {save.scrapCredits} SCRAP  |  {save.gearShards} SHARDS  |  LV.{save.pilotLevel}";
            }

            if (storyQuestBannerText != null && gm.Story != null)
            {
                var q = gm.Story.GetCurrentQuest();
                if (q != null)
                {
                    gm.Story.GetQuestProgress(q, out int cur, out int tgt);
                    string done = cur >= tgt ? " [READY TO CLAIM!]" : "";
                    storyQuestBannerText.text = $"{q.chapterTitle}: {q.objectiveText} ({cur}/{tgt}){done}";
                }
                else
                {
                    storyQuestBannerText.text = "ALL STORY CHAPTERS CLEARED — RULE THE THUNDERDOME!";
                }
            }
        }

        public void SetInteractPrompt(WastelandInteractable target)
        {
            if (interactButton == null) return;
            interactButton.gameObject.SetActive(target != null);
            if (target != null && interactButtonLabel != null)
            {
                interactButtonLabel.text = $"{target.actionPrompt}\n[{target.displayTitle}]";
            }
        }

        public void ShowToast(string msg, float dur = 2.6f)
        {
            if (toastBannerText == null) return;
            toastBannerText.gameObject.SetActive(true);
            toastBannerText.text = msg;
            toastTimer = dur;
        }

        private void Update()
        {
            if (toastTimer > 0f && toastBannerText != null)
            {
                toastTimer -= Time.deltaTime;
                if (toastTimer <= 0f) toastBannerText.gameObject.SetActive(false);
            }
        }
    }
}
