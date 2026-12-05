using IronKnuckle.Core;
using IronKnuckle.Robot;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    public class MainMenuUI : MonoBehaviour
    {
        [Header("3D Showcase")]
        public RobotBuilder showcaseRobot;

        [Header("Top Bar")]
        public Text scrapText;
        public Text shardsText;
        public Text powerText;
        public Text pilotRankText;
        public Text recordText;

        [Header("Story Banner & Bounties")]
        public Text storyObjectiveText;
        public Text dailyMissionText;
        public Button claimDailyButton;
        public Text claimDailyLabel;
        public Text[] contractTexts;
        public Button[] contractButtons;

        [Header("Main Buttons")]
        public Button wastelandHubButton;
        public Button tournamentsButton;
        public Button storyButton;
        public Button careerButton;
        public Button quickSparButton;
        public Button workshopButton;
        public Button skillLabButton;
        public Button blackMarketButton;
        public Button undergroundButton;
        public Button settingsButton;

        [Header("Modals")]
        public LeagueSelectUI leagueSelectModal;
        public TournamentUI tournamentModal;
        public StoryDialogueUI storyModal;
        public SkillTreeUI skillTreeModal;
        public BlackMarketUI blackMarketModal;
        public UndergroundStadiumUI undergroundModal;
        public GraphicsSettingsUI settingsModal;

        public static int RequestedGarageTabOnOpen = -1;

        private void Start()
        {
            AudioManager.Instance?.PlayBGM("bgm_menu");
            RefreshShowcaseAndHeader();

            wastelandHubButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                GameManager.Instance?.LoadWastelandHub();
            });

            tournamentsButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                tournamentModal?.Open();
            });

            storyButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                storyModal?.OpenStoryOverview(RefreshShowcaseAndHeader);
            });

            careerButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                leagueSelectModal?.Open();
            });

            quickSparButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                GameManager.Instance?.StartQuickSparring();
            });

            workshopButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                RequestedGarageTabOnOpen = 0;
                GameManager.Instance?.LoadGarage();
            });

            skillLabButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                if (skillTreeModal != null)
                {
                    skillTreeModal.Open(RefreshShowcaseAndHeader, 0);
                }
                else
                {
                    RequestedGarageTabOnOpen = 3;
                    GameManager.Instance?.LoadGarage();
                }
            });

            blackMarketButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                blackMarketModal?.Open(RefreshShowcaseAndHeader);
            });

            undergroundButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                undergroundModal?.Open(RefreshShowcaseAndHeader);
            });

            claimDailyButton?.onClick.AddListener(OnClaimDaily);
            if (contractButtons != null)
            {
                for (int i = 0; i < contractButtons.Length; i++)
                {
                    int idx = i;
                    contractButtons[i]?.onClick.AddListener(() => OnClaimContract(idx));
                }
            }

            settingsButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                settingsModal?.Open();
            });

            if (settingsModal != null)
            {
                settingsModal.onSaveReset = RefreshShowcaseAndHeader;
                settingsModal.gameObject.SetActive(false);
            }
            if (leagueSelectModal != null) leagueSelectModal.gameObject.SetActive(false);
            if (tournamentModal != null) tournamentModal.gameObject.SetActive(false);
            if (storyModal != null) storyModal.gameObject.SetActive(false);
            if (skillTreeModal != null) skillTreeModal.gameObject.SetActive(false);
            if (blackMarketModal != null) blackMarketModal.gameObject.SetActive(false);
            if (undergroundModal != null) undergroundModal.gameObject.SetActive(false);
        }

        public void RefreshShowcaseAndHeader()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null) return;
            var save = gm.SaveData;

            if (showcaseRobot != null)
            {
                showcaseRobot.ApplyLoadout(gm.Database,
                    save.equippedHeadId, save.equippedTorsoId,
                    save.equippedLeftArmId, save.equippedRightArmId,
                    save.equippedLegsId, save.equippedCoreId,
                    save.equippedColorId, save.equippedFinishIndex, save.equippedSkeletonId);
                var vis = showcaseRobot.GetComponent<RobotVisualController>();
                vis?.Initialize(true);
            }

            var stats = gm.Progression.ComputePlayerTotalStats();
            if (scrapText != null) scrapText.text = save.scrapCredits.ToString();
            if (shardsText != null) shardsText.text = save.gearShards.ToString();
            if (powerText != null) powerText.text = $"PWR {stats.ComputePowerRating()} [{ProgressionService.GetWeightClass(stats).ToString().ToUpperInvariant()}]";
            if (pilotRankText != null)
            {
                int req = ProgressionService.GetXpRequiredForNextLevel(save.pilotLevel);
                pilotRankText.text = $"LV.{save.pilotLevel} {ProgressionService.GetPilotTitle(save.pilotLevel)}  |  XP {save.pilotXp}/{req}";
            }
            if (recordText != null) recordText.text = $"WINS: {save.totalWins}  |  K.O.: {save.totalKOs}  |  STREAK: {save.winStreak}";

            if (storyObjectiveText != null && gm.Story != null)
            {
                var q = gm.Story.GetCurrentQuest();
                if (q != null)
                {
                    gm.Story.GetQuestProgress(q, out int cur, out int tgt);
                    string flag = cur >= tgt ? " [READY!]" : "";
                    storyObjectiveText.text = $"{q.chapterTitle}: {q.objectiveText} ({cur}/{tgt}){flag}";
                }
                else
                {
                    storyObjectiveText.text = "CAMPAIGN CLEARED — RULE THE THUNDERDOME!";
                }
            }

            RefreshDailyMission();
            RefreshContracts();
        }

        private void RefreshDailyMission()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var save = gm.SaveData;
            int progress = Mathf.Min(3, save.dailyMatchesPlayed);

            if (dailyMissionText != null)
            {
                dailyMissionText.text = save.dailyMissionClaimed
                    ? "DAILY BOUNTY: COMPLETED (+300 Scrap, +18 Shards)"
                    : $"DAILY BOUNTY: Fight 3 Matches ({progress}/3) -> +300 Scrap & +18 Shards";
            }

            if (claimDailyButton != null)
            {
                bool canClaim = gm.Progression.CanClaimDailyMission();
                claimDailyButton.interactable = canClaim;
                if (claimDailyLabel != null)
                {
                    claimDailyLabel.text = save.dailyMissionClaimed ? "CLAIMED" : (canClaim ? "CLAIM!" : $"{progress}/3");
                }
            }
        }

        private void RefreshContracts()
        {
            var gm = GameManager.Instance;
            if (gm == null || contractTexts == null || contractButtons == null) return;
            for (int i = 0; i < contractTexts.Length && i < contractButtons.Length; i++)
            {
                if (contractTexts[i] != null)
                    contractTexts[i].text = gm.Progression.GetContractSummary(i, out bool claimed);
                bool can = gm.Progression.CanClaimContract(i);
                var btn = contractButtons[i];
                if (btn != null)
                {
                    btn.interactable = can;
                    var img = btn.GetComponent<Image>();
                    var lbl = btn.GetComponentInChildren<Text>();
                    gm.Progression.GetContractSummary(i, out bool isClaimed);
                    if (lbl != null) lbl.text = isClaimed ? "DONE" : (can ? "CLAIM!" : "ACTIVE");
                    if (img != null) img.color = can ? UIThemeHelper.AccentGreen : (isClaimed ? UIThemeHelper.MutedSlate : UIThemeHelper.PrimaryCyan);
                }
            }
        }

        private void OnClaimDaily()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.Progression.TryClaimDailyMission())
            {
                gm.PersistSave();
                AudioManager.Instance?.PlaySFX("sfx_upgrade");
                RefreshShowcaseAndHeader();
            }
        }

        private void OnClaimContract(int idx)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.Progression.TryClaimContract(idx))
            {
                gm.PersistSave();
                AudioManager.Instance?.PlaySFX("sfx_upgrade");
                RefreshShowcaseAndHeader();
            }
        }
    }
}
