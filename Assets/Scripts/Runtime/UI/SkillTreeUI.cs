using System;
using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    /// <summary>
    /// Visual Multi-branch Pilot & Mech Skill Tree + Seri A & Seri B Part Signatures (with branch progress bars,
    /// connected tier links, stat effect chips, 3D part thumbnails, and full scroll preservation).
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
            Refresh(true);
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
                        Refresh(true);
                    });
                }
            }
        }

        public void Refresh(bool resetScroll = false)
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
            float savedScroll = scrollRect != null ? scrollRect.verticalNormalizedPosition : 1f;

            for (int i = listContainer.childCount - 1; i >= 0; i--)
                DestroyImmediate(listContainer.GetChild(i).gameObject);

            if (activeTab < 3)
                PopulateBranchNodes(gm, (SkillBranch)activeTab);
            else
                PopulatePartSignatures(gm);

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

        private void PopulateBranchNodes(GameManager gm, SkillBranch branch)
        {
            List<SkillNodeDef> nodes = SkillTreeCatalog.GetByBranch(branch);
            int sp = gm.Progression.GetAvailableSkillPoints();

            int unlockedCnt = 0;
            for (int i = 0; i < nodes.Count; i++)
                if (gm.Progression.IsSkillUnlocked(nodes[i].id)) unlockedCnt++;

            Color branchCol = branch == SkillBranch.Demolition
                ? UIThemeHelper.AccentOrange
                : (branch == SkillBranch.IronDefense ? UIThemeHelper.PrimaryCyan : UIThemeHelper.AccentGold);

            // Visual Branch Mastery Meter Banner
            var masteryPanel = UIThemeHelper.CreatePanel("BranchMeter", listContainer, new Color(0.08f, 0.10f, 0.15f, 0.95f), cardSprite);
            masteryPanel.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;
            var mHlg = masteryPanel.gameObject.AddComponent<HorizontalLayoutGroup>();
            mHlg.padding = new RectOffset(14, 14, 10, 10);
            mHlg.spacing = 12f;
            mHlg.childControlWidth = true;
            mHlg.childControlHeight = true;

            var mLbl = UIThemeHelper.CreateText("Lbl", masteryPanel.transform,
                $"{branch.ToString().ToUpperInvariant()} MASTERY  ({unlockedCnt}/{nodes.Count})", 17, TextAnchor.MiddleLeft, branchCol);
            mLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 280f;

            var barBg = UIThemeHelper.CreatePanel("BarBg", masteryPanel.transform, new Color(0.03f, 0.04f, 0.06f, 1f), null);
            barBg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var barFill = UIThemeHelper.CreatePanel("Fill", barBg.transform, branchCol, null);
            var fRt = barFill.rectTransform;
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(nodes.Count > 0 ? unlockedCnt / (float)nodes.Count : 0f, 1f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;

            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                bool unlocked = gm.Progression.IsSkillUnlocked(node.id);
                bool prereqMet = gm.Progression.AreSkillPrerequisitesMet(node);

                // Visual Tree Connector Bar between prerequisite tier and this node
                if (i > 0)
                {
                    var linkRow = UIThemeHelper.CreateUIObject("TreeLink_" + i, listContainer);
                    linkRow.AddComponent<LayoutElement>().preferredHeight = 20f;
                    var lineImg = UIThemeHelper.CreatePanel("Connector", linkRow.transform,
                        prereqMet ? branchCol : new Color(0.24f, 0.28f, 0.34f, 0.85f), null);
                    var lRt = lineImg.rectTransform;
                    lRt.anchorMin = new Vector2(0.065f, 0f);
                    lRt.anchorMax = new Vector2(0.075f, 1f);
                    lRt.offsetMin = Vector2.zero;
                    lRt.offsetMax = Vector2.zero;
                }

                Color border = unlocked ? UIThemeHelper.AccentGreen : (prereqMet ? branchCol : UIThemeHelper.MutedSlate);
                var card = UIThemeHelper.CreatePanel("SkillNode_" + node.id, listContainer, UIThemeHelper.PanelCard, cardSprite);
                card.gameObject.AddComponent<LayoutElement>().preferredHeight = 140f;
                var outline = card.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(border.r, border.g, border.b, 0.90f);
                outline.effectDistance = new Vector2(2f, -2f);

                var row = card.gameObject.AddComponent<HorizontalLayoutGroup>();
                row.padding = new RectOffset(12, 12, 10, 10);
                row.spacing = 12f;
                row.childControlWidth = true;
                row.childControlHeight = true;
                row.childForceExpandWidth = false;

                // Left Visual Tier Medallion Badge
                var badge = UIThemeHelper.CreatePanel("Medallion", card.transform,
                    unlocked ? new Color(0.10f, 0.34f, 0.16f, 0.96f) : (prereqMet ? new Color(0.18f, 0.14f, 0.08f, 0.96f) : new Color(0.10f, 0.12f, 0.16f, 0.96f)),
                    cardSprite);
                badge.gameObject.AddComponent<LayoutElement>().preferredWidth = 96f;
                var medOut = badge.gameObject.AddComponent<Outline>();
                medOut.effectColor = border;
                var medTxt = UIThemeHelper.CreateText("TierNum", badge.transform,
                    unlocked ? $"★\nT{node.tier}" : (prereqMet ? $"OPEN\nT{node.tier}" : $"LOCK\nT{node.tier}"),
                    20, TextAnchor.MiddleCenter, border);
                UIThemeHelper.StretchFull(medTxt.rectTransform, 4f);

                // Right Content Column (Title + Visual Effect Stat Chips + Action Buttons)
                var col = UIThemeHelper.CreateUIObject("Col", card.transform);
                col.AddComponent<LayoutElement>().flexibleWidth = 1f;
                var vlg = col.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = 6f;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var title = UIThemeHelper.CreateText("Title", col.transform, node.displayName, 20, TextAnchor.MiddleLeft,
                    unlocked ? UIThemeHelper.AccentGreen : branchCol);
                UIThemeHelper.ConfigureTextBestFit(title, 13, 20);
                title.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

                // Compact visual stat chips row
                var chipRow = UIThemeHelper.CreateUIObject("StatChips", col.transform);
                chipRow.AddComponent<LayoutElement>().preferredHeight = 32f;
                var cHlg = chipRow.AddComponent<HorizontalLayoutGroup>();
                cHlg.spacing = 6f;
                cHlg.childControlWidth = true;
                cHlg.childControlHeight = true;
                cHlg.childForceExpandWidth = false;

                foreach (string chip in ExtractSkillChips(node))
                {
                    var chipBg = UIThemeHelper.CreatePanel("Chip", chipRow.transform, new Color(0.12f, 0.18f, 0.28f, 0.95f), null);
                    chipBg.gameObject.AddComponent<LayoutElement>().preferredWidth = 165f;
                    var chipTxt = UIThemeHelper.CreateText("T", chipBg.transform, chip, 13, TextAnchor.MiddleCenter, Color.white);
                    UIThemeHelper.ConfigureTextBestFit(chipTxt, 9, 13);
                    UIThemeHelper.StretchFull(chipTxt.rectTransform, 3f);
                }

                var btnRow = CreateBtnRow(col.transform);
                if (unlocked)
                {
                    var doneBtn = UIThemeHelper.CreateButton("Done", btnRow.transform, "✓ MASTERED BONUS ACTIVE", UIThemeHelper.AccentGreen, 15, buttonSecondarySprite);
                    doneBtn.interactable = false;
                }
                else
                {
                    bool canSp = prereqMet && sp >= node.costSkillPoints;
                    var spBtn = UIThemeHelper.CreateButton("UnlockSP", btnRow.transform,
                        $"UNLOCK ({node.costSkillPoints} SP)", canSp ? UIThemeHelper.PrimaryCyan : UIThemeHelper.MutedSlate, 15, buttonPrimarySprite);
                    spBtn.interactable = canSp;
                    spBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUnlockSkill(node.id, false))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            Refresh(false);
                            onChangedCallback?.Invoke();
                        }
                    });

                    bool canSc = prereqMet && gm.SaveData.scrapCredits >= node.costScrap;
                    var scBtn = UIThemeHelper.CreateButton("UnlockScrap", btnRow.transform,
                        $"TRAIN ({node.costScrap} SCRAP)", canSc ? UIThemeHelper.AccentOrange : UIThemeHelper.MutedSlate, 15, buttonPrimarySprite);
                    scBtn.interactable = canSc;
                    scBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUnlockSkill(node.id, true))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            Refresh(false);
                            onChangedCallback?.Invoke();
                        }
                    });
                }
            }
        }

        private static List<string> ExtractSkillChips(SkillNodeDef n)
        {
            var list = new List<string>();
            if (n.damagePct > 0f) list.Add($"+{Mathf.RoundToInt(n.damagePct * 100)}% ATK DMG");
            if (n.heavyDamagePct > 0f) list.Add($"+{Mathf.RoundToInt(n.heavyDamagePct * 100)}% HEAVY DMG");
            if (n.guardBreakPct > 0f) list.Add($"+{Mathf.RoundToInt(n.guardBreakPct * 100)}% GUARD BREAK");
            if (n.knockbackPct > 0f) list.Add($"+{Mathf.RoundToInt(n.knockbackPct * 100)}% KNOCKBACK");
            if (n.wallSlamBonusPct > 0f) list.Add($"+{Mathf.RoundToInt(n.wallSlamBonusPct * 100)}% WALL SLAM");
            if (n.maxHpPct > 0f) list.Add($"+{Mathf.RoundToInt(n.maxHpPct * 100)}% MAX HP");
            if (n.guardStabilityBonus > 0f) list.Add($"+{Mathf.RoundToInt(n.guardStabilityBonus)} GUARD");
            if (n.parryWindowBonus > 0f) list.Add($"+{n.parryWindowBonus:0.00}s PARRY");
            if (n.slipCounterBonus > 0f) list.Add($"+{Mathf.RoundToInt(n.slipCounterBonus * 100)}% COUNTER");
            if (n.staminaRegenPct > 0f) list.Add($"+{Mathf.RoundToInt(n.staminaRegenPct * 100)}% STAM REGEN");
            if (n.moveSpeedPct > 0f) list.Add($"+{Mathf.RoundToInt(n.moveSpeedPct * 100)}% RING SPD");
            if (n.dashCooldownPct > 0f) list.Add($"-{Mathf.RoundToInt(n.dashCooldownPct * 100)}% DASH CD");
            if (n.antiSpamReductionPct > 0f) list.Add($"-{Mathf.RoundToInt(n.antiSpamReductionPct * 100)}% FATIGUE");
            if (n.lifestealOnCounterPct > 0f) list.Add($"+{Mathf.RoundToInt(n.lifestealOnCounterPct * 100)}% COUNTER HEAL");
            if (n.overdriveGainPct > 0f) list.Add($"+{Mathf.RoundToInt(n.overdriveGainPct * 100)}% OD GAIN");
            if (list.Count == 0) list.Add(n.description);
            return list;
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

                var card = UIThemeHelper.CreatePanel("Sig_" + sig.id, listContainer, UIThemeHelper.PanelCard, cardSprite);
                card.gameObject.AddComponent<LayoutElement>().preferredHeight = 160f;
                var outline = card.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(border.r, border.g, border.b, 0.88f);
                outline.effectDistance = new Vector2(2f, -2f);

                var row = card.gameObject.AddComponent<HorizontalLayoutGroup>();
                row.padding = new RectOffset(10, 12, 10, 10);
                row.spacing = 12f;
                row.childControlWidth = true;
                row.childControlHeight = true;
                row.childForceExpandWidth = false;

                // Left 3D Part Thumbnail Icon!
                var thumbBg = UIThemeHelper.CreatePanel("PartThumb", card.transform, new Color(0.06f, 0.08f, 0.12f, 0.96f), cardSprite);
                thumbBg.gameObject.AddComponent<LayoutElement>().preferredWidth = 122f;
                if (reqPart != null && reqPart.icon != null)
                {
                    var icGo = UIThemeHelper.CreateUIObject("Icon", thumbBg.transform);
                    UIThemeHelper.StretchFull(icGo.GetComponent<RectTransform>(), 6f);
                    var ic = icGo.AddComponent<Image>();
                    ic.sprite = reqPart.icon;
                    ic.preserveAspect = true;
                    ic.raycastTarget = false;
                }
                var modelBadge = UIThemeHelper.CreateText("Code", thumbBg.transform, sig.modelCode.ToUpperInvariant(), 13, TextAnchor.LowerCenter, UIThemeHelper.AccentGold);
                UIThemeHelper.StretchFull(modelBadge.rectTransform, 4f);

                // Right Column
                var col = UIThemeHelper.CreateUIObject("Right", card.transform);
                col.AddComponent<LayoutElement>().flexibleWidth = 1f;
                var vlg = col.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = 5f;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                string eqBadge = partEquipped ? " ★ EQUIPPED PART" : (partOwned ? " [OWNED]" : " [NOT OWNED]");
                string stateTag = unlocked ? " [UNLOCKED]" : " [LOCKED]";
                var title = UIThemeHelper.CreateText("Title", col.transform,
                    $"{sig.displayName}{stateTag}{eqBadge}",
                    19, TextAnchor.MiddleLeft, unlocked ? UIThemeHelper.PrimaryCyan : UIThemeHelper.AccentGold);
                UIThemeHelper.ConfigureTextBestFit(title, 12, 19);
                title.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

                // Visual Power / Guard / Stun Bars Row
                var meterRow = UIThemeHelper.CreateUIObject("Meters", col.transform);
                meterRow.AddComponent<LayoutElement>().preferredHeight = 28f;
                var mHlg = meterRow.AddComponent<HorizontalLayoutGroup>();
                mHlg.spacing = 8f;
                mHlg.childControlWidth = true;
                mHlg.childControlHeight = true;
                mHlg.childForceExpandWidth = true;
                AddMiniChip(meterRow.transform, $"DMG {sig.damageMultiplier:0.0}x", UIThemeHelper.AccentOrange);
                AddMiniChip(meterRow.transform, $"COST {Mathf.RoundToInt(sig.overdriveCost)} OD", UIThemeHelper.PrimaryCyan);
                AddMiniChip(meterRow.transform, sig.knockbackForce < 0f ? "YANK PULL" : $"PUSH {sig.knockbackForce:0.0}m", UIThemeHelper.AccentGold);
                AddMiniChip(meterRow.transform, $"STUN {sig.stunDuration:0.00}s", UIThemeHelper.AccentGreen);

                var desc = UIThemeHelper.CreateText("Desc", col.transform, $"REQ: {partLabel} — {sig.description}", 13, TextAnchor.MiddleLeft,
                    new Color(0.86f, 0.85f, 0.82f), FontStyle.Normal);
                UIThemeHelper.ConfigureTextBestFit(desc, 10, 13);
                desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

                var btnRow = CreateBtnRow(col.transform);
                if (unlocked)
                {
                    var btn = UIThemeHelper.CreateButton("Ready", btnRow.transform,
                        partEquipped ? "✓ READY IN ARENA [R]" : $"EQUIP {partLabel} IN GARAGE",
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
                            Refresh(false);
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
                            Refresh(false);
                            onChangedCallback?.Invoke();
                        }
                    });
                }
            }
        }

        private static void AddMiniChip(Transform parent, string label, Color textCol)
        {
            var bg = UIThemeHelper.CreatePanel("Chip", parent, new Color(0.10f, 0.14f, 0.22f, 0.95f), null);
            var txt = UIThemeHelper.CreateText("T", bg.transform, label, 12, TextAnchor.MiddleCenter, textCol);
            UIThemeHelper.ConfigureTextBestFit(txt, 9, 12);
            UIThemeHelper.StretchFull(txt.rectTransform, 2f);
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

        private GameObject CreateBtnRow(Transform parent)
        {
            var row = UIThemeHelper.CreateUIObject("Buttons", parent);
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 40f;
            le.minHeight = 36f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        public static SkillTreeUI BuildModal(Transform safeRoot, Sprite panelSp, Sprite panelAcc, Sprite btnPrimary, Sprite btnSecondary)
        {
            var modal = UIThemeHelper.CreatePanel("SkillTreeModal", safeRoot, new Color(0.06f, 0.05f, 0.04f, 0.97f), panelAcc);
            UIThemeHelper.StretchFull(modal.rectTransform, 24f);
            var ui = modal.gameObject.AddComponent<SkillTreeUI>();
            ui.cardSprite = panelSp;
            ui.buttonPrimarySprite = btnPrimary;
            ui.buttonSecondarySprite = btnSecondary;

            var hdr = UIThemeHelper.CreateText("Header", modal.transform, "VISUAL SKILL TREE & PART SIGNATURES (SERI A + SERI B)", 28, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hdr, 15, 28);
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

            string[] tabLabels = { "DEMOLITION", "IRON DEFENSE", "SCRAP-FU", "PART SIGNATURES (30)" };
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
            var cVlg = content.AddComponent<VerticalLayoutGroup>();
            cVlg.padding = new RectOffset(8, 8, 8, 8);
            cVlg.spacing = 8f;
            cVlg.childControlWidth = true;
            cVlg.childControlHeight = true;
            cVlg.childForceExpandWidth = true;
            cVlg.childForceExpandHeight = false;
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
