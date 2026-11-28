using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    public class StoryDialogueUI : MonoBehaviour
    {
        public Text chapterText;
        public Text questTitleText;
        public Text speakerText;
        public Text dialogueBodyText;
        public Text objectiveText;
        public Image portraitImage;
        public Button nextButton;
        public Text nextButtonLabel;
        public Button claimRewardButton;
        public Button closeButton;

        public Sprite[] portraitSprites;
        public string[] portraitNames;

        private readonly List<StoryDialogueLine> activeLines = new List<StoryDialogueLine>();
        private int lineIndex;
        private System.Action onClosed;

        private void Start()
        {
            nextButton?.onClick.AddListener(OnNext);
            claimRewardButton?.onClick.AddListener(OnClaimReward);
            closeButton?.onClick.AddListener(Close);
        }

        public void OpenStoryOverview(System.Action onClosedCallback = null)
        {
            onClosed = onClosedCallback;
            var gm = GameManager.Instance;
            if (gm == null || gm.Story == null) return;
            gameObject.SetActive(true);

            var q = gm.Story.GetCurrentQuest();
            if (q == null)
            {
                ShowLine(new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "All 5 Story Chapters cleared! You rule the Wasteland Thunderdome — test your war-rig in the Endless Pit!"));
                if (chapterText != null) chapterText.text = "CAMPAIGN COMPLETE (15/15)";
                if (questTitleText != null) questTitleText.text = "WARLORD OF THE WASTELAND";
                if (objectiveText != null) objectiveText.text = "All story quests complete! Enter Tournaments & Endless Pit for legendary drops.";
                if (nextButton != null) nextButton.gameObject.SetActive(false);
                if (claimRewardButton != null) claimRewardButton.gameObject.SetActive(false);
                return;
            }

            bool ready = gm.Story.IsCurrentQuestReadyToClaim();
            var lines = ready && q.completeLines != null && q.completeLines.Length > 0 ? q.completeLines : q.introLines;
            LoadQuestDialogue(q, lines, ready);
        }

        public void OpenNpcConversation(string npcId, string speaker, string portraitFile, string fallbackLine, System.Action onClosedCallback = null)
        {
            onClosed = onClosedCallback;
            var gm = GameManager.Instance;
            if (gm == null || gm.Story == null) return;
            gameObject.SetActive(true);

            gm.Story.NotifyNpcTalked(npcId);
            gm.PersistSave();

            var q = gm.Story.GetCurrentQuest();
            if (q != null && (q.questType == StoryQuestType.TalkToNPC && q.targetId == npcId || gm.Story.IsCurrentQuestReadyToClaim()))
            {
                bool ready = gm.Story.IsCurrentQuestReadyToClaim();
                var lines = (q.completeLines != null && q.completeLines.Length > 0) ? q.completeLines : q.introLines;
                LoadQuestDialogue(q, lines, ready);
                return;
            }

            if (chapterText != null) chapterText.text = "WASTELAND OUTPOST";
            if (questTitleText != null) questTitleText.text = speaker;
            if (objectiveText != null && q != null)
            {
                gm.Story.GetQuestProgress(q, out int cur, out int tgt);
                objectiveText.text = $"ACTIVE QUEST: {q.objectiveText} ({cur}/{tgt})";
            }
            activeLines.Clear();
            activeLines.Add(new StoryDialogueLine(speaker, portraitFile, fallbackLine));
            lineIndex = 0;
            ShowLine(activeLines[0]);
            if (nextButton != null) nextButton.gameObject.SetActive(false);
            if (claimRewardButton != null) claimRewardButton.gameObject.SetActive(false);
        }

        private void LoadQuestDialogue(StoryQuestDef q, StoryDialogueLine[] lines, bool readyToClaim)
        {
            var gm = GameManager.Instance;
            gm.Story.GetQuestProgress(q, out int cur, out int tgt);
            if (chapterText != null) chapterText.text = q.chapterTitle;
            if (questTitleText != null) questTitleText.text = $"{q.questTitle}  (+{q.rewardScrap}S / +{q.rewardXp} XP)";
            if (objectiveText != null)
                objectiveText.text = readyToClaim
                    ? $"✔ OBJECTIVE COMPLETE ({cur}/{tgt}) — CLAIM REWARD!"
                    : $"OBJECTIVE: {q.objectiveText}  ({cur}/{tgt})";

            activeLines.Clear();
            if (lines != null) activeLines.AddRange(lines);
            lineIndex = 0;
            if (activeLines.Count > 0) ShowLine(activeLines[0]);

            bool hasMore = activeLines.Count > 1;
            if (nextButton != null) nextButton.gameObject.SetActive(hasMore);
            if (claimRewardButton != null) claimRewardButton.gameObject.SetActive(readyToClaim);
        }

        private void ShowLine(StoryDialogueLine line)
        {
            if (speakerText != null) speakerText.text = line.speakerName;
            if (dialogueBodyText != null) dialogueBodyText.text = line.text;
            if (portraitImage != null)
            {
                Sprite sp = FindPortrait(line.portraitFile);
                portraitImage.sprite = sp;
                portraitImage.gameObject.SetActive(sp != null);
            }
        }

        private Sprite FindPortrait(string fileName)
        {
            if (portraitSprites == null || portraitNames == null || string.IsNullOrEmpty(fileName)) return null;
            for (int i = 0; i < portraitNames.Length && i < portraitSprites.Length; i++)
            {
                if (portraitNames[i] == fileName) return portraitSprites[i];
            }
            return portraitSprites.Length > 0 ? portraitSprites[0] : null;
        }

        private void OnNext()
        {
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            lineIndex++;
            if (lineIndex < activeLines.Count)
            {
                ShowLine(activeLines[lineIndex]);
                if (lineIndex >= activeLines.Count - 1 && nextButton != null)
                    nextButton.gameObject.SetActive(false);
            }
        }

        private void OnClaimReward()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Story == null) return;
            if (gm.Story.TryClaimCurrentQuest(out string headline))
            {
                gm.PersistSave();
                AudioManager.Instance?.PlaySFX("sfx_upgrade");
                if (objectiveText != null) objectiveText.text = $"REWARD CLAIMED: {headline}";
                if (claimRewardButton != null) claimRewardButton.gameObject.SetActive(false);
                OpenStoryOverview(onClosed);
            }
        }

        public void Close()
        {
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            gameObject.SetActive(false);
            onClosed?.Invoke();
        }
    }
}
