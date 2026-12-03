using System;
using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    /// <summary>
    /// Multi-branch Pilot & Mech Skill Tree + Seri-A Part Signature Skills modal unlockable with XP Skill Points or Scrap Credits.
    /// </summary>
    public class SkillTreeUI : MonoBehaviour
    {
        public Text headerStatsText;
        public Button closeButton;
        public Button[] tabButtons; // 0=Demolition, 1=IronDefense, 2=ScrapFu, 3=PartSignatures
        public ScrollRect scrollRect;
        public Transform listContainer;

        public Sprite cardSprite;
        public Sprite buttonPrimarySprite;
        public Sprite buttonSecondarySprite;

        private int activeTab;
        private Action onChangedCallback;

        public void Open(Action onChanged = null, int initialTab = 0)
        {
            onChangedCallback = onChanged;
            activeTab = Mathf.Clamp(initialTab, 0, 3);
            gameObject.SetActive(true);
            Refresh();
        }

        private void Awake()
        {
            closeButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                gameObject.SetActive(false);
                onChangedCallback?.Invoke();
            });

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    int idx = i;
                    tabButtons[i]?.onClick.AddListener(() =>
                    {
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        activeTab = idx;
                        Refresh();
                    });
                }
            }
        }

        public void Refresh()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Progression == null) return;
            var save = gm.SaveData;
            int sp = gm.Progression.GetAvailableSkillPoints();

            if (headerStatsText != null)
            {
                int req = ProgressionService.GetXpRequiredForNextLevel(save.pilotLevel);
                headerStatsText.text = $"PILOT LV.{save.pilotLevel} ({save.pilotXp}/{req} XP)   |   SKILL POINTS: {sp} SP   |   SCRAP: {save.scrapCredits}";
            }

            if (tabButtons != null)
            {
                Color[] tabCols =
                {
                    UIThemeHelper.AccentOrange,
                    UIThemeHelper.PrimaryCyan,
                    UIThemeHelper.AccentGold,
                    new Color(0.28f, 0.90f, 0.65f)
                };
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] == null) continue;
                    var img = tabButtons[i].GetComponent<Image>();
                    if (img != null) img.color = (i == activeTab) ? tabCols[i % tabCols.Length] : UIThemeHelper.MutedSlate;
                }
            }

            if (listContainer == null) return;
            for (int i = listContainer.childCount - 1; i >= 0; i--)
                Destroy(listContainer.GetChild(i).gameObject);

            if (activeTab < 3)
                PopulateBranchNodes(gm, (SkillBranch)activeTab);
            else
                PopulatePartSignatures(gm);

            if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
        }

        private void PopulateBranchNodes(GameManager gm, SkillBranch branch)
        {
            List<SkillNodeDef> nodes = SkillTreeCatalog.GetByBranch(branch);
            int sp = gm.Progression.GetAvailableSkillPoints();

            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                bool unlocked = gm.Progression.IsSkillUnlocked(node.id);
                bool prereqMet = gm.Progression.AreSkillPrerequisitesMet(node);

                Color border = unlocked ? UIThemeHelper.AccentGreen : (prereqMet ? UIThemeHelper.AccentGold : UIThemeHelper.MutedSlate);
                var card = CreateCard("SkillNode_" + node.id, border, 152f);

                string statusTag = unlocked ? "[UNLOCKED]" : (!prereqMet ? "[REQ PREV TIER]" : $"[TIER {node.tier}]");
                var title = UIThemeHelper.CreateText("Title", card.transform, $"{node.displayName}   {statusTag}", 20, TextAnchor.MiddleLeft,
                    unlocked ? UIThemeHelper.AccentGreen : UIThemeHelper.AccentGold);
                UIThemeHelper.ConfigureTextBestFit(title, 13, 20);
                title.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

                var desc = UIThemeHelper.CreateText("Desc", card.transform, node.description, 15, TextAnchor.UpperLeft, new Color(0.88f, 0.86f, 0.82f), FontStyle.Normal);
                UIThemeHelper.ConfigureTextBestFit(desc, 11, 15);
                desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

                var btnRow = CreateBtnRow(card.transform);
                if (unlocked)
                {
                    var doneBtn = UIThemeHelper.CreateButton("Done", btnRow.transform, "ACTIVE PASSIVE BONUS", UIThemeHelper.MutedSlate, 16, buttonSecondarySprite);
                    doneBtn.interactable = false;
                }
                else
                {
                    bool canSp = prereqMet && sp >= node.costSkillPoints;
                    var spBtn = UIThemeHelper.CreateButton("UnlockSP", btnRow.transform,
                        $"UNLOCK ({node.costSkillPoints} SP)", canSp ? UIThemeHelper.PrimaryCyan : UIThemeHelper.MutedSlate, 16, buttonPrimarySprite);
                    spBtn.interactable = canSp;
                    spBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUnlockSkill(node.id, false))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            Refresh();
                            onChangedCallback?.Invoke();
                        }
                    });

                    bool canSc = prereqMet && gm.SaveData.scrapCredits >= node.costScrap;
                    var scBtn = UIThemeHelper.CreateButton("UnlockScrap", btnRow.transform,
                        $"TRAIN ({node.costScrap} SCRAP)", canSc ? UIThemeHelper.AccentOrange : UIThemeHelper.MutedSlate, 16, buttonPrimarySprite);
                    scBtn.interactable = canSc;
                    scBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUnlockSkill(node.id, true))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            Refresh();
                            onChangedCallback?.Invoke();
                        }
                    });
                }
            }
        }

        private void PopulatePartSignatures(GameManager gm)
        {
            int sp = gm.Progression.GetAvailableSkillPoints();
            var sigs = SeriASignatureCatalog.All;

            for (int i = 0; i < sigs.Count; i++)
            {
                var sig = sigs[i];
                bool unlocked = gm.Progression.IsSignatureUnlocked(sig.id);
                bool partOwned = gm.Progression.IsPartOwned(sig.requiredPartId);
                bool partEquipped = IsPartCurrentlyEquipped(gm.SaveData, sig.requiredPartId);
                var reqPart = gm.Database != null ? gm.Database.GetPart(sig.requiredPartId) : null;
                string partLabel = reqPart != null ? reqPart.displayName.ToUpperInvariant() : sig.requiredPartId;

                Color border = partEquipped && unlocked
                    ? UIThemeHelper.PrimaryCyan
                    : (unlocked ? UIThemeHelper.AccentGreen : (partEquipped ? UIThemeHelper.AccentOrange : UIThemeHelper.MutedSlate));
                var card = CreateCard("Sig_" + sig.id, border, 162f);

                string eqBadge = partEquipped ? " ★ EQUIPPED PART" : (partOwned ? " [OWNED PART]" : " [PART NOT OWNED]");
                string stateTag = unlocked ? " [UNLOCKED]" : " [LOCKED]";
                var title = UIThemeHelper.CreateText("Title", card.transform,
                    $"{sig.displayName}  ({sig.modelCode.ToUpperInvariant()}){stateTag}{eqBadge}",
                    19, TextAnchor.MiddleLeft, unlocked ? UIThemeHelper.PrimaryCyan : UIThemeHelper.AccentGold);
                UIThemeHelper.ConfigureTextBestFit(title, 12, 19);
                title.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

                string pullOrPush = sig.knockbackForce < 0f ? "PULLS FOE IN" : $"PUSH {sig.knockbackForce:0.0}m";
                string meta = $"REQ: {partLabel}  |  OD {Mathf.RoundToInt(sig.overdriveCost)}  |  DMG {sig.damageMultiplier:0.0}x  |  {pullOrPush}  |  STUN {sig.stunDuration:0.00}s";
                var desc = UIThemeHelper.CreateText("Desc", card.transform, $"{sig.description}\n{meta}", 14, TextAnchor.UpperLeft,
                    new Color(0.88f, 0.86f, 0.82f), FontStyle.Normal);
                UIThemeHelper.ConfigureTextBestFit(desc, 10, 14);
                desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;

                var btnRow = CreateBtnRow(card.transform);
                if (unlocked)
                {
                    var btn = UIThemeHelper.CreateButton("Ready", btnRow.transform,
                        partEquipped ? "READY IN ARENA [R]" : $"EQUIP {partLabel} IN GARAGE",
                        partEquipped ? UIThemeHelper.PrimaryCyan : UIThemeHelper.MutedSlate, 15, buttonSecondarySprite);
                    btn.interactable = false;
                }
                else
                {
                    bool canSp = sp >= sig.costSkillPoints;
                    var spBtn = UIThemeHelper.CreateButton("UnlockSP", btnRow.transform,
                        $"UNLOCK ({sig.costSkillPoints} SP)", canSp ? UIThemeHelper.PrimaryCyan : UIThemeHelper.MutedSlate, 15, buttonPrimarySprite);
                    spBtn.interactable = canSp;
                    spBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUnlockSignature(sig.id, false))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            Refresh();
                            onChangedCallback?.Invoke();
                        }
                    });

                    bool canSc = gm.SaveData.scrapCredits >= sig.costScrap;
                    var scBtn = UIThemeHelper.CreateButton("UnlockScrap", btnRow.transform,
                        $"BUY ({sig.costScrap} SCRAP)", canSc ? UIThemeHelper.AccentOrange : UIThemeHelper.MutedSlate, 15, buttonPrimarySprite);
                    scBtn.interactable = canSc;
                    scBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUnlockSignature(sig.id, true))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            Refresh();
                            onChangedCallback?.Invoke();
                        }
                    });
                }
            }
        }

        private bool IsPartCurrentlyEquipped(PlayerSaveData save, string partId)
        {
            if (save == null || string.IsNullOrEmpty(partId)) return false;
            return save.equippedHeadId == partId ||
                   save.equippedTorsoId == partId ||
                   save.equippedLeftArmId == partId ||
                   save.equippedRightArmId == partId ||
                   save.equippedLegsId == partId ||
                   save.equippedCoreId == partId;
        }

        private Image CreateCard(string cardName, Color borderCol, float height)
        {
            var card = UIThemeHelper.CreatePanel(cardName, listContainer, UIThemeHelper.PanelCard, cardSprite);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 10, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(borderCol.r, borderCol.g, borderCol.b, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            return card;
        }

        private GameObject CreateBtnRow(Transform parent)
        {
            var row = UIThemeHelper.CreateUIObject("Buttons", parent);
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 44f;
            le.minHeight = 40f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        /// <summary>
        /// Builds the complete modal GameObject hierarchy inside a Canvas SafeArea root (callable by Editor builder).
        /// </summary>
        public static SkillTreeUI BuildModal(Transform safeRoot, Sprite panelSp, Sprite panelAcc, Sprite btnPrimary, Sprite btnSecondary)
        {
            var modal = UIThemeHelper.CreatePanel("SkillTreeModal", safeRoot, new Color(0.06f, 0.05f, 0.04f, 0.97f), panelAcc);
            UIThemeHelper.StretchFull(modal.rectTransform, 24f);
            var ui = modal.gameObject.AddComponent<SkillTreeUI>();
            ui.cardSprite = panelSp;
            ui.buttonPrimarySprite = btnPrimary;
            ui.buttonSecondarySprite = btnSecondary;

            var hdr = UIThemeHelper.CreateText("Header", modal.transform, "PILOT SKILL TREE & SERI-A PART SIGNATURES", 30, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hdr, 16, 30);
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

            ui.headerStatsText = UIThemeHelper.CreateText("StatsRow", modal.transform, "PILOT LV.1 | SP: 1 | SCRAP: 350", 17, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            UIThemeHelper.ConfigureTextBestFit(ui.headerStatsText, 12, 17);
            var stRt = ui.headerStatsText.rectTransform;
            stRt.anchorMin = new Vector2(0.03f, 0.84f);
            stRt.anchorMax = new Vector2(0.97f, 0.90f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;

            var tabRow = UIThemeHelper.CreateUIObject("Tabs", modal.transform);
            var trRt = tabRow.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0.03f, 0.75f);
            trRt.anchorMax = new Vector2(0.97f, 0.83f);
            trRt.offsetMin = Vector2.zero;
            trRt.offsetMax = Vector2.zero;
            var tHlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            tHlg.spacing = 12f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;

            string[] tabLabels = { "DEMOLITION", "IRON DEFENSE", "SCRAP-FU", "SERI-A PART SKILLS (15)" };
            ui.tabButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                ui.tabButtons[i] = UIThemeHelper.CreateButton("Tab_" + i, tabRow.transform, tabLabels[i], UIThemeHelper.MutedSlate, 18, btnSecondary);
            }

            var scrollGo = UIThemeHelper.CreatePanel("ScrollView", modal.transform, new Color(0.04f, 0.03f, 0.03f, 0.78f), panelSp);
            var scRt = scrollGo.rectTransform;
            scRt.anchorMin = new Vector2(0.03f, 0.03f);
            scRt.anchorMax = new Vector2(0.97f, 0.73f);
            scRt.offsetMin = Vector2.zero;
            scRt.offsetMax = Vector2.zero;
            var scroll = scrollGo.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 36f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var vp = UIThemeHelper.CreateUIObject("Viewport", scrollGo.transform);
            UIThemeHelper.StretchFull(vp.GetComponent<RectTransform>(), 8f);
            vp.AddComponent<RectMask2D>();
            scroll.viewport = vp.GetComponent<RectTransform>();

            var content = UIThemeHelper.CreateUIObject("Content", vp.transform);
            var cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = cRt;
            ui.scrollRect = scroll;
            ui.listContainer = content.transform;

            modal.gameObject.SetActive(false);
            return ui;
        }
    }
}
