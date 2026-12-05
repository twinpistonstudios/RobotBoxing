using System;
using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    /// <summary>
    /// Clandestine Underground Stadium featuring high-stakes Seri-B & contraband boss bouts with arena mutators,
    /// plus a global 7-Arena Quick Exhibition Picker.
    /// </summary>
    public class UndergroundStadiumUI : MonoBehaviour
    {
        public Text headerInfoText;
        public Text selectedArenaText;
        public Button cycleArenaButton;
        public Button fightSelectedArenaButton;
        public Button closeButton;
        public ScrollRect scrollRect;
        public Transform listContainer;

        public Sprite cardSprite;
        public Sprite buttonPrimarySprite;
        public Sprite buttonSecondarySprite;

        private Action onClosedCallback;

        public void Open(Action onClosed = null)
        {
            onClosedCallback = onClosed;
            gameObject.SetActive(true);
            Refresh(true);
        }

        private void Awake()
        {
            closeButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                gameObject.SetActive(false);
                onClosedCallback?.Invoke();
            });

            cycleArenaButton?.onClick.AddListener(() =>
            {
                var gm = GameManager.Instance;
                if (gm == null || gm.SaveData == null) return;
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                gm.SaveData.selectedSparArenaIndex = (gm.SaveData.selectedSparArenaIndex + 1) % 7;
                gm.PersistSave();
                Refresh(false);
            });

            fightSelectedArenaButton?.onClick.AddListener(() =>
            {
                var gm = GameManager.Instance;
                if (gm == null) return;
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                ArenaTheme chosen = (ArenaTheme)Mathf.Clamp(gm.SaveData != null ? gm.SaveData.selectedSparArenaIndex : 0, 0, 6);
                gm.StartQuickSparring(chosen);
            });
        }

        public void Refresh(bool resetScroll = false)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null || gm.Progression == null) return;
            var save = gm.SaveData;

            if (headerInfoText != null)
            {
                int pwr = gm.Progression.ComputePlayerTotalStats().ComputePowerRating();
                headerInfoText.text = $"UNDERGROUND STADIUM  |  UNDERGROUND WINS: {save.undergroundWins}  |  YOUR PWR: {pwr}  |  SCRAP: {save.scrapCredits}";
            }

            if (selectedArenaText != null)
            {
                ArenaTheme chosen = (ArenaTheme)Mathf.Clamp(save.selectedSparArenaIndex, 0, 6);
                selectedArenaText.text = $"EXHIBITION ARENA ({((int)chosen) + 1}/7): {GameDatabase.GetArenaDisplayName(chosen)}";
            }

            if (listContainer == null) return;
            float savedScroll = scrollRect != null ? scrollRect.verticalNormalizedPosition : 1f;

            for (int i = listContainer.childCount - 1; i >= 0; i--)
                DestroyImmediate(listContainer.GetChild(i).gameObject);

            List<OpponentData> opps = gm.Database.GetUndergroundOpponents();
            for (int i = 0; i < opps.Count; i++)
            {
                BuildUndergroundCard(gm, opps[i]);
            }

            var contentRt = listContainer as RectTransform;
            if (contentRt != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
            }
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = resetScroll ? 1f : Mathf.Clamp01(savedScroll);
            }
        }

        private void BuildUndergroundCard(GameManager gm, OpponentData opp)
        {
            bool unlocked = gm.Progression.IsOpponentUnlocked(opp);
            bool cleared = gm.SaveData.completedUndergroundIds != null && gm.SaveData.completedUndergroundIds.Contains(opp.id);
            bool canAfford = gm.SaveData.scrapCredits >= opp.entryFeeScrap;

            var oStats = gm.Progression.ComputeStatsForLoadout(
                opp.headPartId, opp.torsoPartId, opp.leftArmPartId, opp.rightArmPartId, opp.legsPartId, opp.corePartId, opp.partLevel, null, opp.skeletonId);
            int pwr = oStats.ComputePowerRating();

            Color border = cleared ? UIThemeHelper.AccentGreen : (unlocked ? new Color(1f, 0.28f, 0.42f) : UIThemeHelper.MutedSlate);
            var card = UIThemeHelper.CreatePanel("UG_" + opp.id, listContainer, new Color(0.10f, 0.04f, 0.06f, 0.96f), cardSprite);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 166f;
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = border;
            outline.effectDistance = new Vector2(2f, -2f);

            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 10, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            string doneTag = cleared ? " ★ CLEARED" : (!unlocked ? " [BEAT PREV BOUT]" : "");
            var title = UIThemeHelper.CreateText("Title", card.transform,
                $"BOUT #{opp.matchIndex + 1}: {opp.fighterName.ToUpperInvariant()} — {opp.title}{doneTag}",
                20, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(title, 13, 20);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            var meta = UIThemeHelper.CreateText("Meta", card.transform,
                $"ARENA: {GameDatabase.GetArenaDisplayName(opp.preferredArenaTheme)}   |   PWR {pwr}   |   STAKES: FEE {opp.entryFeeScrap}S -> WIN {opp.rewardScrap}S + {opp.rewardShards}G",
                14, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan, FontStyle.Bold);
            UIThemeHelper.ConfigureTextBestFit(meta, 10, 14);
            meta.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            var mutPill = UIThemeHelper.CreatePanel("Mutator", card.transform, new Color(0.28f, 0.06f, 0.14f, 0.95f), null);
            mutPill.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            var mutTxt = UIThemeHelper.CreateText("Txt", mutPill.transform,
                $"RULE MUTATOR: {GameDatabase.GetMutatorDisplayName(opp.mutator)}",
                14, TextAnchor.MiddleCenter, new Color(1f, 0.70f, 0.36f));
            UIThemeHelper.ConfigureTextBestFit(mutTxt, 10, 14);
            UIThemeHelper.StretchFull(mutTxt.rectTransform, 4f);

            var btnRow = UIThemeHelper.CreateUIObject("Btns", card.transform);
            btnRow.AddComponent<LayoutElement>().preferredHeight = 44f;
            var bHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 10f;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;

            bool ready = unlocked && canAfford;
            string btnLbl = !unlocked ? "LOCKED" : (!canAfford ? $"NEED {opp.entryFeeScrap} SCRAP" : (opp.entryFeeScrap > 0 ? $"WAGER {opp.entryFeeScrap}S & FIGHT!" : "ENTER UNDERGROUND BOUT"));
            var fightBtn = UIThemeHelper.CreateButton("FightUG", btnRow.transform, btnLbl,
                ready ? new Color(0.88f, 0.22f, 0.34f) : UIThemeHelper.MutedSlate, 18, buttonPrimarySprite);
            fightBtn.interactable = ready;
            fightBtn.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                gm.StartUndergroundBout(opp);
            });
        }

        public static UndergroundStadiumUI BuildModal(Transform safeRoot, Sprite panelSp, Sprite panelAcc, Sprite btnPrimary, Sprite btnSecondary)
        {
            var modal = UIThemeHelper.CreatePanel("UndergroundStadiumModal", safeRoot, new Color(0.05f, 0.02f, 0.03f, 0.97f), panelAcc);
            UIThemeHelper.StretchFull(modal.rectTransform, 24f);
            var ui = modal.gameObject.AddComponent<UndergroundStadiumUI>();
            ui.cardSprite = panelSp;
            ui.buttonPrimarySprite = btnPrimary;
            ui.buttonSecondarySprite = btnSecondary;

            var hdr = UIThemeHelper.CreateText("Header", modal.transform, "UNDERGROUND STADIUM & 7-ARENA CIRCUIT", 28, TextAnchor.MiddleLeft, new Color(1f, 0.36f, 0.28f));
            UIThemeHelper.ConfigureTextBestFit(hdr, 16, 28);
            var hdrRt = hdr.rectTransform;
            hdrRt.anchorMin = new Vector2(0.03f, 0.90f);
            hdrRt.anchorMax = new Vector2(0.80f, 0.98f);
            hdrRt.offsetMin = Vector2.zero;
            hdrRt.offsetMax = Vector2.zero;

            ui.closeButton = UIThemeHelper.CreateButton("CloseBtn", modal.transform, "BACK", UIThemeHelper.AccentRed, 22, btnSecondary);
            var clRt = ui.closeButton.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.83f, 0.90f);
            clRt.anchorMax = new Vector2(0.97f, 0.97f);
            clRt.offsetMin = Vector2.zero;
            clRt.offsetMax = Vector2.zero;

            ui.headerInfoText = UIThemeHelper.CreateText("StatsRow", modal.transform, "UNDERGROUND STADIUM", 16, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(ui.headerInfoText, 11, 16);
            var stRt = ui.headerInfoText.rectTransform;
            stRt.anchorMin = new Vector2(0.03f, 0.84f);
            stRt.anchorMax = new Vector2(0.97f, 0.89f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;

            // Top Arena Picker bar across all 7 arenas
            var pickerBar = UIThemeHelper.CreatePanel("ArenaPickerBar", modal.transform, new Color(0.09f, 0.12f, 0.18f, 0.95f), panelSp);
            var pkRt = pickerBar.rectTransform;
            pkRt.anchorMin = new Vector2(0.03f, 0.75f);
            pkRt.anchorMax = new Vector2(0.97f, 0.83f);
            pkRt.offsetMin = Vector2.zero;
            pkRt.offsetMax = Vector2.zero;
            var pHlg = pickerBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            pHlg.padding = new RectOffset(12, 12, 6, 6);
            pHlg.spacing = 10f;
            pHlg.childControlWidth = true;
            pHlg.childControlHeight = true;

            ui.selectedArenaText = UIThemeHelper.CreateText("ArenaName", pickerBar.transform, "EXHIBITION ARENA (1/7)", 17, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            UIThemeHelper.ConfigureTextBestFit(ui.selectedArenaText, 11, 17);
            ui.selectedArenaText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            ui.cycleArenaButton = UIThemeHelper.CreateButton("CycleArena", pickerBar.transform, "NEXT ARENA ▶", UIThemeHelper.AccentGold, 16, btnSecondary);
            ui.cycleArenaButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 210f;
            ui.fightSelectedArenaButton = UIThemeHelper.CreateButton("FightArena", pickerBar.transform, "SPAR HERE!", UIThemeHelper.AccentGreen, 16, btnPrimary);
            ui.fightSelectedArenaButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 190f;

            var scrollGo = UIThemeHelper.CreatePanel("ScrollView", modal.transform, new Color(0.03f, 0.02f, 0.03f, 0.80f), panelSp);
            var scRt = scrollGo.rectTransform;
            scRt.anchorMin = new Vector2(0.03f, 0.03f);
            scRt.anchorMax = new Vector2(0.97f, 0.73f);
            scRt.offsetMin = Vector2.zero;
            scRt.offsetMax = Vector2.zero;
            var scroll = scrollGo.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            var vp = UIThemeHelper.CreateUIObject("Viewport", scrollGo.transform);
            UIThemeHelper.StretchFull(vp.GetComponent<RectTransform>(), 8f);
            vp.AddComponent<RectMask2D>();
            var content = UIThemeHelper.CreateUIObject("Content", vp.transform);
            var cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = vp.GetComponent<RectTransform>();
            scroll.content = cRt;
            ui.scrollRect = scroll;
            ui.listContainer = content.transform;

            modal.gameObject.SetActive(false);
            return ui;
        }
    }
}
