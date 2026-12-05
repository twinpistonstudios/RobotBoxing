using System;
using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    /// <summary>
    /// Clandestine Underground Black Market selling contraband prototype parts (including standalone RightArm B-17 Windbreaker Blade)
    /// and elite Seri-B speed hardware with visible positive Perks and negative Risk Drawbacks.
    /// </summary>
    public class BlackMarketUI : MonoBehaviour
    {
        public Text headerCurrencyText;
        public Button closeButton;
        public ScrollRect scrollRect;
        public Transform listContainer;

        public Sprite cardSprite;
        public Sprite buttonPrimarySprite;
        public Sprite buttonSecondarySprite;

        private Action onChangedCallback;

        public void Open(Action onChanged = null)
        {
            onChangedCallback = onChanged;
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
        }

        public void Refresh(bool resetScroll = false)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null || gm.Progression == null) return;
            var save = gm.SaveData;

            if (headerCurrencyText != null)
            {
                headerCurrencyText.text = $"CONTRABAND VAULT  |  SCRAP: {save.scrapCredits}  |  SHARDS: {save.gearShards}  |  PILOT LV.{save.pilotLevel}";
            }

            if (listContainer == null) return;
            float savedScroll = scrollRect != null ? scrollRect.verticalNormalizedPosition : 1f;

            for (int i = listContainer.childCount - 1; i >= 0; i--)
                DestroyImmediate(listContainer.GetChild(i).gameObject);

            List<RobotPartData> contraband = gm.Database.GetBlackMarketParts();
            if (contraband.Count == 0)
            {
                var emptyTxt = UIThemeHelper.CreateText("Empty", listContainer, "NO CONTRABAND STOCK DETECTED — REBUILD DATABASE.", 20, TextAnchor.MiddleCenter, UIThemeHelper.AccentRed);
                emptyTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 80f;
            }
            else
            {
                for (int i = 0; i < contraband.Count; i++)
                {
                    BuildContrabandCard(gm, contraband[i]);
                }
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

        private void BuildContrabandCard(GameManager gm, RobotPartData part)
        {
            bool owned = gm.Progression.IsPartOwned(part.id);
            bool equipped = gm.SaveData.GetEquippedPartId(part.slot) == part.id;
            bool gateMet = gm.Progression.IsTierGateMet(part.requiredPilotLevel, part.requiredWins, out string gateReason);

            Color border = equipped
                ? UIThemeHelper.PrimaryCyan
                : (owned ? UIThemeHelper.AccentGreen : new Color(0.92f, 0.22f, 0.34f));

            var card = UIThemeHelper.CreatePanel("BM_" + part.id, listContainer, new Color(0.11f, 0.05f, 0.08f, 0.96f), cardSprite);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 198f;
            le.minHeight = 188f;
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = border;
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            var hlg = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 12, 12);
            hlg.spacing = 14f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Left: Visual 3D Thumbnail Box + Rarity Badge
            var thumbBox = UIThemeHelper.CreatePanel("ThumbBox", card.transform, new Color(0.05f, 0.03f, 0.04f, 0.95f), cardSprite);
            var tLe = thumbBox.gameObject.AddComponent<LayoutElement>();
            tLe.preferredWidth = 146f;
            tLe.minWidth = 140f;
            var iconGo = UIThemeHelper.CreateUIObject("Icon", thumbBox.transform);
            UIThemeHelper.StretchFull(iconGo.GetComponent<RectTransform>(), 8f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = part.icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var slotPill = UIThemeHelper.CreatePanel("SlotTag", thumbBox.transform, new Color(0.85f, 0.16f, 0.28f, 0.92f), null);
            var sRt = slotPill.rectTransform;
            sRt.anchorMin = new Vector2(0.04f, 0.04f);
            sRt.anchorMax = new Vector2(0.96f, 0.24f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;
            var sTxt = UIThemeHelper.CreateText("Txt", slotPill.transform, $"BLACK MKT | {part.slot.ToString().ToUpperInvariant()}", 12, TextAnchor.MiddleCenter, Color.white);
            UIThemeHelper.ConfigureTextBestFit(sTxt, 9, 12);
            UIThemeHelper.StretchFull(sTxt.rectTransform, 2f);

            // Right: Info, Perk/Drawback pills & Buy/Equip action row
            var rightCol = UIThemeHelper.CreateUIObject("Right", card.transform);
            rightCol.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var vlg = rightCol.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            string statusTag = equipped ? " ★ EQUIPPED" : (owned ? " [OWNED]" : (!gateMet ? $" [LOCKED: {gateReason}]" : ""));
            var title = UIThemeHelper.CreateText("Title", rightCol.transform,
                $"{part.displayName.ToUpperInvariant()}{statusTag}", 21, TextAnchor.MiddleLeft,
                equipped ? UIThemeHelper.PrimaryCyan : UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(title, 13, 21);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            var statsLine = UIThemeHelper.CreateText("Stats", rightCol.transform,
                $"HP {(part.baseStats.maxHp >= 0 ? "+" : "")}{Mathf.RoundToInt(part.baseStats.maxHp)}  |  ATK {(part.baseStats.attack >= 0 ? "+" : "")}{Mathf.RoundToInt(part.baseStats.attack)}  |  SPD {(part.baseStats.speed >= 0 ? "+" : "")}{Mathf.RoundToInt(part.baseStats.speed)}  |  CRIT +{Mathf.RoundToInt(part.baseStats.critChance * 100f)}%",
                14, TextAnchor.MiddleLeft, new Color(0.86f, 0.90f, 0.96f), FontStyle.Bold);
            UIThemeHelper.ConfigureTextBestFit(statsLine, 10, 14);
            statsLine.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            // Green Perk & Red Drawback trade-off row
            var pillRow = UIThemeHelper.CreateUIObject("Tradeoffs", rightCol.transform);
            pillRow.AddComponent<LayoutElement>().preferredHeight = 36f;
            var pHlg = pillRow.AddComponent<HorizontalLayoutGroup>();
            pHlg.spacing = 8f;
            pHlg.childControlWidth = true;
            pHlg.childControlHeight = true;
            pHlg.childForceExpandWidth = true;

            var perkBg = UIThemeHelper.CreatePanel("PerkPill", pillRow.transform, new Color(0.08f, 0.28f, 0.14f, 0.95f), null);
            var perkTxt = UIThemeHelper.CreateText("Txt", perkBg.transform,
                string.IsNullOrEmpty(part.contrabandPerk) ? "+ ILLEGAL OVERCLOCK" : $"+ {part.contrabandPerk}",
                13, TextAnchor.MiddleCenter, UIThemeHelper.AccentGreen);
            UIThemeHelper.ConfigureTextBestFit(perkTxt, 9, 13);
            UIThemeHelper.StretchFull(perkTxt.rectTransform, 4f);

            var drawBg = UIThemeHelper.CreatePanel("DrawbackPill", pillRow.transform, new Color(0.32f, 0.08f, 0.10f, 0.95f), null);
            var drawTxt = UIThemeHelper.CreateText("Txt", drawBg.transform,
                string.IsNullOrEmpty(part.contrabandDrawback) ? "- NO FACTORY WARRANTY" : $"- {part.contrabandDrawback}",
                13, TextAnchor.MiddleCenter, new Color(1f, 0.45f, 0.45f));
            UIThemeHelper.ConfigureTextBestFit(drawTxt, 9, 13);
            UIThemeHelper.StretchFull(drawTxt.rectTransform, 4f);

            var desc = UIThemeHelper.CreateText("Desc", rightCol.transform, part.description, 13, TextAnchor.MiddleLeft, new Color(0.80f, 0.78f, 0.76f), FontStyle.Normal);
            UIThemeHelper.ConfigureTextBestFit(desc, 10, 13);
            desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            var btnRow = UIThemeHelper.CreateUIObject("Btns", rightCol.transform);
            btnRow.AddComponent<LayoutElement>().preferredHeight = 42f;
            var bHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 10f;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;

            if (!owned)
            {
                bool canBuy = gateMet && gm.SaveData.scrapCredits >= part.buyCostScrap;
                string lbl = gateMet ? $"BUY CONTRABAND ({part.buyCostScrap} SCRAP)" : $"LOCKED ({gateReason})";
                var buyBtn = UIThemeHelper.CreateButton("BuyBM", btnRow.transform, lbl,
                    canBuy ? new Color(0.86f, 0.20f, 0.34f) : UIThemeHelper.MutedSlate, 16, buttonPrimarySprite);
                buyBtn.interactable = canBuy;
                buyBtn.onClick.AddListener(() =>
                {
                    if (gm.Progression.TryBuyPart(part.id, true))
                    {
                        gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_upgrade");
                        Refresh(false);
                        onChangedCallback?.Invoke();
                    }
                });
            }
            else
            {
                var eqBtn = UIThemeHelper.CreateButton("EquipBM", btnRow.transform,
                    equipped ? "EQUIPPED ★" : "EQUIP CONTRABAND",
                    equipped ? UIThemeHelper.MutedSlate : UIThemeHelper.PrimaryCyan, 16, buttonPrimarySprite);
                eqBtn.interactable = !equipped;
                eqBtn.onClick.AddListener(() =>
                {
                    if (gm.Progression.TryEquipPart(part.id))
                    {
                        gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        Refresh(false);
                        onChangedCallback?.Invoke();
                    }
                });
            }
        }

        public static BlackMarketUI BuildModal(Transform safeRoot, Sprite panelSp, Sprite panelAcc, Sprite btnPrimary, Sprite btnSecondary)
        {
            var modal = UIThemeHelper.CreatePanel("BlackMarketModal", safeRoot, new Color(0.06f, 0.02f, 0.04f, 0.97f), panelAcc);
            UIThemeHelper.StretchFull(modal.rectTransform, 24f);
            var ui = modal.gameObject.AddComponent<BlackMarketUI>();
            ui.cardSprite = panelSp;
            ui.buttonPrimarySprite = btnPrimary;
            ui.buttonSecondarySprite = btnSecondary;

            var hdr = UIThemeHelper.CreateText("Header", modal.transform, "UNDERGROUND BLACK MARKET — CONTRABAND ARMORY", 28, TextAnchor.MiddleLeft, new Color(1f, 0.32f, 0.42f));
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

            ui.headerCurrencyText = UIThemeHelper.CreateText("StatsRow", modal.transform, "CONTRABAND VAULT | SCRAP: 350", 17, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(ui.headerCurrencyText, 12, 17);
            var stRt = ui.headerCurrencyText.rectTransform;
            stRt.anchorMin = new Vector2(0.03f, 0.83f);
            stRt.anchorMax = new Vector2(0.97f, 0.89f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;

            var scrollGo = UIThemeHelper.CreatePanel("ScrollView", modal.transform, new Color(0.03f, 0.02f, 0.03f, 0.80f), panelSp);
            var scRt = scrollGo.rectTransform;
            scRt.anchorMin = new Vector2(0.03f, 0.03f);
            scRt.anchorMax = new Vector2(0.97f, 0.81f);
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
            vlg.spacing = 12f;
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
