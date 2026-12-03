using System;
using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using IronKnuckle.Robot;
using UnityEngine;
using UnityEngine.UI;

namespace IronKnuckle.UI
{
    public class GarageUI : MonoBehaviour
    {
        [Header("3D Preview & Studio Camera")]
        public RobotBuilder previewRobot;
        public RobotVisualController previewVisuals;
        public GarageCameraController cameraController;

        [Header("Header")]
        public Text scrapText;
        public Text shardsText;
        public Text statsSummaryText;
        public Text setBonusText;
        public Image hpStatBar;
        public Image atkStatBar;
        public Image spdStatBar;
        public Image defStatBar;
        public Image stmStatBar;
        public Text hpStatVal;
        public Text atkStatVal;
        public Text spdStatVal;
        public Text defStatVal;
        public Text stmStatVal;
        public Button backButton;
        public Button gfxButton;
        public Button fightNowButton;

        [Header("Preview Toolbar")]
        public GameObject previewBanner;
        public Text previewBannerText;
        public Button resetPreviewButton;
        public Button fullViewButton;
        public Button testPunchButton;
        public Button autoBestButton;
        public Button[] loadoutSlotButtons; // 3 build slots

        [Header("Main Category Tabs")]
        public Button[] categoryTabButtons; // 0=Parts & Frames, 1=Robots, 2=Paint & Finish, 3=Skills
        public GameObject slotFilterRow;
        public Button[] slotFilterButtons; // 0=FRAME (Skeletons), 1..6=Head..Core

        [Header("Visual Icon Grid & Inspector (Tab 0)")]
        public ScrollRect gridScrollRect;
        public Transform gridContainer;
        public GameObject inspectorBar;
        public Image inspectorIcon;
        public Text inspectorTitle;
        public Text inspectorStats;
        public Transform inspectorButtonsRow;

        [Header("Vertical Catalog Scroll & Modals (Tabs 1-3)")]
        public ScrollRect catalogScrollRect;
        public Transform listContainer;
        public GraphicsSettingsUI graphicsModal;
        public SkillTreeUI skillTreeModal;
        public Sprite cardSprite;
        public Sprite buttonSprite;

        private int activeTab;
        private bool viewingSkeletons = true;
        private PartSlot activeSlot = PartSlot.Head;

        private string previewSkeletonId;
        private string previewHeadId;
        private string previewTorsoId;
        private string previewLeftArmId;
        private string previewRightArmId;
        private string previewLegsId;
        private string previewCoreId;
        private string previewColorId;
        private int previewFinishIndex;
        private string previewHighlightedItemId;

        private void Start()
        {
            AudioManager.Instance?.PlayBGM("bgm_menu");

            backButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                GameManager.Instance?.LoadMainMenu();
            });

            gfxButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                graphicsModal?.Open();
            });

            fightNowButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                GameManager.Instance?.StartQuickSparring();
            });

            resetPreviewButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                SyncPreviewToEquipped();
                RefreshPreviewRobot(null);
                RefreshAll();
            });

            fullViewButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_ui_click");
                if (viewingSkeletons) cameraController?.FocusOnFullBody();
                else cameraController?.ToggleFullView(activeSlot);
            });

            testPunchButton?.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("sfx_whoosh");
                previewVisuals?.TriggerDemoCombo();
            });

            autoBestButton?.onClick.AddListener(() =>
            {
                var gm = GameManager.Instance;
                if (gm == null) return;
                gm.Progression.AutoEquipBestOwnedBuild();
                gm.PersistSave();
                AudioManager.Instance?.PlaySFX("sfx_upgrade");
                SyncPreviewToEquipped();
                RefreshPreviewRobot(null);
                RefreshAll();
            });

            if (loadoutSlotButtons != null)
            {
                for (int i = 0; i < loadoutSlotButtons.Length; i++)
                {
                    int slotIdx = i;
                    loadoutSlotButtons[i]?.onClick.AddListener(() => OnSelectBuildSlot(slotIdx));
                }
            }

            if (categoryTabButtons != null)
            {
                for (int i = 0; i < categoryTabButtons.Length; i++)
                {
                    int idx = i;
                    categoryTabButtons[i].onClick.AddListener(() =>
                    {
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        SelectTab(idx);
                    });
                }
            }

            if (slotFilterButtons != null)
            {
                bool hasFrameBtn = slotFilterButtons.Length >= 7;
                viewingSkeletons = hasFrameBtn;
                for (int i = 0; i < slotFilterButtons.Length; i++)
                {
                    int btnIdx = i;
                    slotFilterButtons[i].onClick.AddListener(() =>
                    {
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        if (hasFrameBtn && btnIdx == 0)
                        {
                            viewingSkeletons = true;
                            cameraController?.FocusOnFullBody();
                        }
                        else
                        {
                            viewingSkeletons = false;
                            int slotEnum = hasFrameBtn ? btnIdx - 1 : btnIdx;
                            activeSlot = (PartSlot)Mathf.Clamp(slotEnum, 0, 5);
                            cameraController?.FocusOnSlot(activeSlot);
                        }
                        previewHighlightedItemId = "";
                        RefreshAll();
                    });
                }
            }

            if (MainMenuUI.RequestedGarageTabOnOpen >= 0)
            {
                activeTab = MainMenuUI.RequestedGarageTabOnOpen;
                MainMenuUI.RequestedGarageTabOnOpen = -1;
            }

            if (graphicsModal != null) graphicsModal.gameObject.SetActive(false);
            SyncPreviewToEquipped();
            RefreshPreviewRobot(null);
            SelectTab(activeTab);
        }

        private void SyncPreviewToEquipped()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var s = gm.SaveData;
            previewSkeletonId = s.equippedSkeletonId;
            previewHeadId = s.equippedHeadId;
            previewTorsoId = s.equippedTorsoId;
            previewLeftArmId = s.equippedLeftArmId;
            previewRightArmId = s.equippedRightArmId;
            previewLegsId = s.equippedLegsId;
            previewCoreId = s.equippedCoreId;
            previewColorId = s.equippedColorId;
            previewFinishIndex = s.equippedFinishIndex;
            previewHighlightedItemId = "";
        }

        private bool IsPreviewingDifferentBuild()
        {
            var gm = GameManager.Instance;
            if (gm == null) return false;
            var s = gm.SaveData;
            return previewSkeletonId != s.equippedSkeletonId ||
                   previewHeadId != s.equippedHeadId || previewTorsoId != s.equippedTorsoId ||
                   previewLeftArmId != s.equippedLeftArmId || previewRightArmId != s.equippedRightArmId ||
                   previewLegsId != s.equippedLegsId || previewCoreId != s.equippedCoreId ||
                   previewColorId != s.equippedColorId || previewFinishIndex != s.equippedFinishIndex;
        }

        private void OnSelectBuildSlot(int slotIdx)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
            gm.Progression.LoadFromLoadoutSlot(slotIdx);
            gm.PersistSave();
            SyncPreviewToEquipped();
            RefreshPreviewRobot(null);
            RefreshAll();
        }

        public void SelectTab(int tabIndex)
        {
            activeTab = Mathf.Clamp(tabIndex, 0, 3);
            if (slotFilterRow != null) slotFilterRow.SetActive(activeTab == 0);
            if (activeTab == 0 && !viewingSkeletons) cameraController?.FocusOnSlot(activeSlot);
            else cameraController?.FocusOnFullBody();
            RefreshAll();
        }

        private void RefreshAll()
        {
            RefreshHeader();
            RefreshTabHighlights();
            RebuildCatalogList();
        }

        private void RefreshHeader()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var save = gm.SaveData;

            var equippedStats = gm.Progression.ComputePlayerTotalStats();
            var previewStats = gm.Progression.ComputeStatsForLoadout(
                previewHeadId, previewTorsoId, previewLeftArmId, previewRightArmId, previewLegsId, previewCoreId, 0, save.equippedPassiveId, previewSkeletonId);

            bool isPrev = IsPreviewingDifferentBuild();
            if (previewBanner != null) previewBanner.SetActive(isPrev);
            if (previewBannerText != null && isPrev)
            {
                int diffPwr = previewStats.ComputePowerRating() - equippedStats.ComputePowerRating();
                string sign = diffPwr >= 0 ? "+" : "";
                previewBannerText.text = $"PREVIEW MODE  ({sign}{diffPwr} PWR)";
            }

            if (scrapText != null) scrapText.text = save.scrapCredits.ToString();
            if (shardsText != null) shardsText.text = save.gearShards.ToString();

            if (statsSummaryText != null)
            {
                int pwrDiff = previewStats.ComputePowerRating() - equippedStats.ComputePowerRating();
                string pwrTag = isPrev ? $" ({FormatDelta(pwrDiff)})" : "";
                string wtClass = ProgressionService.GetWeightClass(previewStats).ToString().ToUpperInvariant();
                statsSummaryText.text = $"POWER: {previewStats.ComputePowerRating()}{pwrTag}   |   [{wtClass} RIG]   |   CRIT {Mathf.RoundToInt(previewStats.critChance * 100f)}%";
            }

            UpdateStatBar(hpStatBar, hpStatVal, previewStats.maxHp, 620f);
            UpdateStatBar(atkStatBar, atkStatVal, previewStats.attack, 130f);
            UpdateStatBar(spdStatBar, spdStatVal, previewStats.speed, 80f);
            UpdateStatBar(defStatBar, defStatVal, previewStats.defense, 85f);
            UpdateStatBar(stmStatBar, stmStatVal, previewStats.stamina, 200f);

            if (setBonusText != null)
            {
                var counts = gm.Progression.ComputeBrandCounts(previewHeadId, previewTorsoId, previewLeftArmId, previewRightArmId, previewLegsId, previewCoreId, previewSkeletonId);
                string activeSynergies = "";
                foreach (var kv in counts)
                {
                    if (kv.Value >= 3)
                    {
                        activeSynergies += $"★ {GameDatabase.GetBrandSetSummary(kv.Key, kv.Value)}\n";
                    }
                }
                if (string.IsNullOrEmpty(activeSynergies))
                {
                    RobotBrand topBrand = RobotBrand.Scrapworks;
                    int topCount = 0;
                    foreach (var kv in counts)
                    {
                        if (kv.Value > topCount) { topCount = kv.Value; topBrand = kv.Key; }
                    }
                    activeSynergies = $"SET SYNERGY: {GameDatabase.GetBrandDisplayName(topBrand)} {topCount}/3 (Equip 3 same-brand parts/frame for bonus!)";
                }
                setBonusText.text = activeSynergies.TrimEnd('\n');
            }

            if (loadoutSlotButtons != null)
            {
                for (int i = 0; i < loadoutSlotButtons.Length; i++)
                {
                    var img = loadoutSlotButtons[i].GetComponent<Image>();
                    if (img != null) img.color = (i == save.activeLoadoutIndex) ? UIThemeHelper.PrimaryCyan : UIThemeHelper.MutedSlate;
                }
            }
        }

        private static void UpdateStatBar(Image bar, Text valTxt, float value, float maxNorm)
        {
            if (bar != null) bar.fillAmount = Mathf.Clamp01(value / Mathf.Max(1f, maxNorm));
            if (valTxt != null) valTxt.text = Mathf.RoundToInt(value).ToString();
        }

        private void RefreshPreviewRobot(PartSlot? sparkSlot)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null || previewRobot == null) return;

            previewRobot.ApplyLoadout(gm.Database,
                previewHeadId, previewTorsoId,
                previewLeftArmId, previewRightArmId,
                previewLegsId, previewCoreId,
                previewColorId, previewFinishIndex, previewSkeletonId);

            if (previewVisuals == null) previewVisuals = previewRobot.GetComponent<RobotVisualController>();
            previewVisuals?.Initialize(true);
            previewVisuals?.TriggerPartSwapBounce();
            if (sparkSlot.HasValue) previewRobot.PlaySwapSparks(sparkSlot);
        }

        private void RefreshTabHighlights()
        {
            if (categoryTabButtons != null)
            {
                for (int i = 0; i < categoryTabButtons.Length; i++)
                {
                    var img = categoryTabButtons[i].GetComponent<Image>();
                    if (img != null) img.color = (i == activeTab) ? UIThemeHelper.PrimaryCyan : UIThemeHelper.MutedSlate;
                }
            }
            if (slotFilterButtons != null)
            {
                bool hasFrameBtn = slotFilterButtons.Length >= 7;
                for (int i = 0; i < slotFilterButtons.Length; i++)
                {
                    var img = slotFilterButtons[i].GetComponent<Image>();
                    bool isSelected = hasFrameBtn
                        ? (i == 0 ? viewingSkeletons : (!viewingSkeletons && (i - 1) == (int)activeSlot))
                        : (!viewingSkeletons && i == (int)activeSlot);
                    if (img != null) img.color = isSelected ? UIThemeHelper.AccentGold : UIThemeHelper.MutedSlate;
                }
            }
        }

        private void RebuildCatalogList()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null) return;

            bool useGrid = (activeTab == 0 && gridContainer != null && gridScrollRect != null);

            if (gridScrollRect != null) gridScrollRect.gameObject.SetActive(useGrid);
            if (inspectorBar != null) inspectorBar.SetActive(useGrid);
            if (catalogScrollRect != null) catalogScrollRect.gameObject.SetActive(!useGrid);

            if (useGrid)
            {
                for (int i = gridContainer.childCount - 1; i >= 0; i--)
                    Destroy(gridContainer.GetChild(i).gameObject);

                if (viewingSkeletons) BuildSkeletonsVisualGrid(gm);
                else BuildPartsVisualGrid(gm);

                gridScrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            if (listContainer == null) return;
            for (int i = listContainer.childCount - 1; i >= 0; i--)
                Destroy(listContainer.GetChild(i).gameObject);

            switch (activeTab)
            {
                case 0:
                    if (viewingSkeletons) BuildSkeletonsList(gm);
                    else BuildPartsList(gm);
                    break;
                case 1: BuildPresetsList(gm); break;
                case 2: BuildPaintAndFinishList(gm); break;
                case 3: BuildSkillsList(gm); break;
            }

            if (catalogScrollRect != null) catalogScrollRect.verticalNormalizedPosition = 1f;
        }

        // ======================================================================
        // VISUAL 3D ICON GRID + PINNED INSPECTOR (TAB 0)
        // ======================================================================
        private Button CreateVisualGridTile(string objName, Sprite icon, string displayName, string badge, Color borderCol, bool isSelected, Action onClick)
        {
            var tileImg = UIThemeHelper.CreatePanel(objName, gridContainer, new Color(0.10f, 0.14f, 0.22f, 0.98f), cardSprite);
            var outline = tileImg.gameObject.AddComponent<Outline>();
            outline.effectColor = isSelected ? UIThemeHelper.PrimaryCyan : new Color(borderCol.r, borderCol.g, borderCol.b, 0.85f);
            outline.effectDistance = isSelected ? new Vector2(3.5f, -3.5f) : new Vector2(2f, -2f);

            var btn = tileImg.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            if (icon != null)
            {
                var icGo = UIThemeHelper.CreateUIObject("Icon", tileImg.transform);
                var icRt = icGo.GetComponent<RectTransform>();
                icRt.anchorMin = new Vector2(0.04f, 0.04f);
                icRt.anchorMax = new Vector2(0.96f, 0.96f);
                icRt.offsetMin = Vector2.zero;
                icRt.offsetMax = Vector2.zero;
                var ic = icGo.AddComponent<Image>();
                ic.sprite = icon;
                ic.preserveAspect = true;
                ic.raycastTarget = false;
            }

            // Corner status / price badge (top-right)
            var badgeBg = UIThemeHelper.CreatePanel("Badge", tileImg.transform, new Color(0.04f, 0.07f, 0.13f, 0.88f), cardSprite);
            var bRt = badgeBg.rectTransform;
            bRt.anchorMin = new Vector2(0.46f, 0.78f);
            bRt.anchorMax = new Vector2(0.96f, 0.95f);
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            badgeBg.raycastTarget = false;
            var bTxt = UIThemeHelper.CreateText("Txt", badgeBg.transform, badge, 13, TextAnchor.MiddleCenter, isSelected ? UIThemeHelper.PrimaryCyan : borderCol);
            UIThemeHelper.ConfigureTextBestFit(bTxt, 9, 13);
            UIThemeHelper.StretchFull(bTxt.rectTransform, 3f);

            // Overlaid part name across the bottom of the visual!
            var nameBanner = UIThemeHelper.CreatePanel("NameOverlay", tileImg.transform, new Color(0.03f, 0.05f, 0.10f, 0.84f), null);
            var nRt = nameBanner.rectTransform;
            nRt.anchorMin = new Vector2(0.02f, 0.02f);
            nRt.anchorMax = new Vector2(0.98f, 0.26f);
            nRt.offsetMin = Vector2.zero;
            nRt.offsetMax = Vector2.zero;
            nameBanner.raycastTarget = false;
            var nTxt = UIThemeHelper.CreateText("Name", nameBanner.transform, displayName, 16, TextAnchor.MiddleCenter, Color.white);
            UIThemeHelper.ConfigureTextBestFit(nTxt, 10, 16);
            UIThemeHelper.StretchFull(nTxt.rectTransform, 4f);

            return btn;
        }

        private void ClearInspectorButtons()
        {
            if (inspectorButtonsRow == null) return;
            for (int i = inspectorButtonsRow.childCount - 1; i >= 0; i--)
                Destroy(inspectorButtonsRow.GetChild(i).gameObject);
        }

        private void BuildSkeletonsVisualGrid(GameManager gm)
        {
            string activeId = !string.IsNullOrEmpty(previewHighlightedItemId) ? previewHighlightedItemId : previewSkeletonId;
            RobotSkeletonData selected = gm.Database.GetSkeleton(activeId);

            foreach (var skel in gm.Database.skeletons)
            {
                if (skel == null) continue;
                bool owned = gm.Progression.IsSkeletonOwned(skel.id);
                bool eq = gm.SaveData.equippedSkeletonId == skel.id;
                bool isSel = (selected != null && selected.id == skel.id);
                int lvl = gm.SaveData.GetPartLevel(skel.id);
                string badge = eq ? "★ EQ" : (owned ? $"LV.{lvl}" : $"{skel.buyCostScrap}S");
                Color col = UIThemeHelper.GetRarityColor(skel.rarity);

                CreateVisualGridTile("Tile_" + skel.id, skel.icon, skel.displayName, badge, col, isSel, () => PreviewSingleSkeleton(skel));
            }

            if (selected != null) PopulateSkeletonInspector(gm, selected);
        }

        private void BuildPartsVisualGrid(GameManager gm)
        {
            List<RobotPartData> parts = gm.Database.GetPartsBySlot(activeSlot);
            string slotPreviewId = GetPreviewPartIdForSlot(activeSlot);
            string activeId = !string.IsNullOrEmpty(previewHighlightedItemId) ? previewHighlightedItemId : slotPreviewId;
            RobotPartData selected = gm.Database.GetPart(activeId);
            if (selected == null && parts.Count > 0) selected = parts[0];

            string eqId = gm.SaveData.GetEquippedPartId(activeSlot);
            foreach (var part in parts)
            {
                if (part == null) continue;
                bool owned = gm.Progression.IsPartOwned(part.id);
                bool eq = eqId == part.id;
                bool isSel = (selected != null && selected.id == part.id);
                int lvl = gm.SaveData.GetPartLevel(part.id);
                string badge = eq ? "★ EQ" : (owned ? $"LV.{lvl}" : $"{part.buyCostScrap}S");
                Color col = UIThemeHelper.GetRarityColor(part.rarity);

                CreateVisualGridTile("Tile_" + part.id, part.icon, part.displayName, badge, col, isSel, () => PreviewSinglePart(part));
            }

            if (selected != null) PopulatePartInspector(gm, selected);
        }

        private void PopulateSkeletonInspector(GameManager gm, RobotSkeletonData skel)
        {
            bool owned = gm.Progression.IsSkeletonOwned(skel.id);
            bool equipped = gm.SaveData.equippedSkeletonId == skel.id;
            int lvl = gm.SaveData.GetPartLevel(skel.id);

            var eqSkel = gm.Database.GetSkeleton(gm.SaveData.equippedSkeletonId);
            var eqStats = eqSkel != null ? eqSkel.baseStats.ScaledForLevel(gm.SaveData.GetPartLevel(eqSkel.id)) : new RobotStats();
            var pStats = skel.baseStats.ScaledForLevel(lvl);

            if (inspectorIcon != null) { inspectorIcon.sprite = skel.icon; inspectorIcon.preserveAspect = true; }
            if (inspectorTitle != null)
            {
                inspectorTitle.color = UIThemeHelper.GetRarityColor(skel.rarity);
                inspectorTitle.text = $"{skel.displayName}  [{GameDatabase.GetBrandDisplayName(skel.brand)} | {skel.archetype} | {(owned ? $"Lv.{lvl}" : skel.rarity.ToString().ToUpperInvariant())}]" + (equipped ? " ★ EQUIPPED" : "");
            }
            if (inspectorStats != null)
            {
                inspectorStats.text = $"{skel.description}\nSCALE {skel.overallScale:0.00}x  |  HP {Mathf.RoundToInt(pStats.maxHp)} ({FormatDelta(pStats.maxHp - eqStats.maxHp)})  |  ATK {Mathf.RoundToInt(pStats.attack)} ({FormatDelta(pStats.attack - eqStats.attack)})  |  SPD {Mathf.RoundToInt(pStats.speed)} ({FormatDelta(pStats.speed - eqStats.speed)})";
            }

            ClearInspectorButtons();
            if (inspectorButtonsRow == null) return;

            if (!owned)
            {
                bool canAfford = gm.SaveData.scrapCredits >= skel.buyCostScrap;
                var buyBtn = UIThemeHelper.CreateButton("Buy", inspectorButtonsRow, $"BUY & EQUIP ({skel.buyCostScrap} SCRAP)",
                    canAfford ? UIThemeHelper.AccentGreen : UIThemeHelper.MutedSlate, 18, buttonSprite);
                buyBtn.interactable = canAfford;
                buyBtn.onClick.AddListener(() =>
                {
                    if (gm.Progression.TryBuySkeleton(skel.id, true))
                    {
                        gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_upgrade");
                        SyncPreviewToEquipped();
                        RefreshPreviewRobot(PartSlot.Torso);
                        RefreshAll();
                    }
                });
            }
            else
            {
                if (!equipped)
                {
                    var eqBtn = UIThemeHelper.CreateButton("Equip", inspectorButtonsRow, "EQUIP FRAME", UIThemeHelper.PrimaryCyan, 18, buttonSprite);
                    eqBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryEquipSkeleton(skel.id))
                        {
                            gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_ui_click");
                            SyncPreviewToEquipped();
                            RefreshPreviewRobot(PartSlot.Torso);
                            RefreshAll();
                        }
                    });
                }

                if (lvl < ProgressionService.MaxPartLevel)
                {
                    int sc = skel.GetUpgradeScrapCost(lvl);
                    int sh = skel.GetUpgradeShardsCost(lvl);
                    bool canUp = gm.SaveData.scrapCredits >= sc && gm.SaveData.gearShards >= sh;
                    var upBtn = UIThemeHelper.CreateButton("Upgrade", inspectorButtonsRow, $"UPGRADE ({sc}S / {sh}G)",
                        canUp ? UIThemeHelper.AccentGold : UIThemeHelper.MutedSlate, 18, buttonSprite);
                    upBtn.interactable = canUp;
                    upBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUpgradeSkeleton(skel.id))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            RefreshPreviewRobot(PartSlot.Torso);
                            RefreshAll();
                        }
                    });
                }
                else
                {
                    var maxBtn = UIThemeHelper.CreateButton("Max", inspectorButtonsRow, "MAX LV.5", UIThemeHelper.MutedSlate, 18, buttonSprite);
                    maxBtn.interactable = false;
                }
            }
        }

        private void PopulatePartInspector(GameManager gm, RobotPartData part)
        {
            bool owned = gm.Progression.IsPartOwned(part.id);
            string eqId = gm.SaveData.GetEquippedPartId(activeSlot);
            bool equipped = eqId == part.id;
            int lvl = gm.SaveData.GetPartLevel(part.id);

            var eqPart = gm.Database.GetPart(eqId);
            var eqStats = eqPart != null ? eqPart.baseStats.ScaledForLevel(gm.SaveData.GetPartLevel(eqId)) : new RobotStats();
            var pStats = part.baseStats.ScaledForLevel(lvl);

            if (inspectorIcon != null) { inspectorIcon.sprite = part.icon; inspectorIcon.preserveAspect = true; }
            if (inspectorTitle != null)
            {
                inspectorTitle.color = UIThemeHelper.GetRarityColor(part.rarity);
                inspectorTitle.text = $"{part.displayName}  [{GameDatabase.GetBrandDisplayName(part.brand)} | {(owned ? $"Lv.{lvl}" : part.rarity.ToString().ToUpperInvariant())}]" + (equipped ? " ★ EQUIPPED" : "");
            }
            if (inspectorStats != null)
            {
                var sig = SeriASignatureCatalog.GetByPartId(part.id);
                string sigLine = sig != null
                    ? $"\nPART SKILL [{(gm.Progression.IsSignatureUnlocked(sig.id) ? "UNLOCKED" : "LOCKED")}]: {sig.displayName} — {sig.description}"
                    : "";
                inspectorStats.text = $"{part.description}{sigLine}\nHP {Mathf.RoundToInt(pStats.maxHp)} ({FormatDelta(pStats.maxHp - eqStats.maxHp)})  |  ATK {Mathf.RoundToInt(pStats.attack)} ({FormatDelta(pStats.attack - eqStats.attack)})  |  SPD {Mathf.RoundToInt(pStats.speed)} ({FormatDelta(pStats.speed - eqStats.speed)})  |  DEF {Mathf.RoundToInt(pStats.defense)} ({FormatDelta(pStats.defense - eqStats.defense)})";
            }

            ClearInspectorButtons();
            if (inspectorButtonsRow == null) return;

            if (!owned)
            {
                bool canAfford = gm.SaveData.scrapCredits >= part.buyCostScrap;
                var buyBtn = UIThemeHelper.CreateButton("Buy", inspectorButtonsRow, $"BUY & EQUIP ({part.buyCostScrap} SCRAP)",
                    canAfford ? UIThemeHelper.AccentGreen : UIThemeHelper.MutedSlate, 18, buttonSprite);
                buyBtn.interactable = canAfford;
                buyBtn.onClick.AddListener(() =>
                {
                    if (gm.Progression.TryBuyPart(part.id, true))
                    {
                        gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_upgrade");
                        SyncPreviewToEquipped();
                        RefreshPreviewRobot(part.slot);
                        RefreshAll();
                    }
                });
            }
            else
            {
                if (!equipped)
                {
                    var eqBtn = UIThemeHelper.CreateButton("Equip", inspectorButtonsRow, "EQUIP PART", UIThemeHelper.PrimaryCyan, 18, buttonSprite);
                    eqBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryEquipPart(part.id))
                        {
                            gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_ui_click");
                            SyncPreviewToEquipped();
                            RefreshPreviewRobot(part.slot);
                            RefreshAll();
                        }
                    });
                }

                if (lvl < ProgressionService.MaxPartLevel)
                {
                    int sc = part.GetUpgradeScrapCost(lvl);
                    int sh = part.GetUpgradeShardsCost(lvl);
                    bool canUp = gm.SaveData.scrapCredits >= sc && gm.SaveData.gearShards >= sh;
                    var upBtn = UIThemeHelper.CreateButton("Upgrade", inspectorButtonsRow, $"UPGRADE ({sc}S / {sh}G)",
                        canUp ? UIThemeHelper.AccentGold : UIThemeHelper.MutedSlate, 18, buttonSprite);
                    upBtn.interactable = canUp;
                    upBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUpgradePart(part.id))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            RefreshPreviewRobot(part.slot);
                            RefreshAll();
                        }
                    });
                }
                else
                {
                    var maxBtn = UIThemeHelper.CreateButton("Max", inspectorButtonsRow, "MAX LV.5", UIThemeHelper.MutedSlate, 18, buttonSprite);
                    maxBtn.interactable = false;
                }

                if (!equipped && part.buyCostScrap > 0)
                {
                    int refund = Mathf.Max(65, Mathf.RoundToInt(part.buyCostScrap * 0.45f) + (lvl - 1) * 45);
                    var salvBtn = UIThemeHelper.CreateButton("Salvage", inspectorButtonsRow, $"SALVAGE (+{refund}S)", UIThemeHelper.AccentRed, 16, buttonSprite);
                    salvBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TrySalvagePart(part.id, out _, out _))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_ui_click");
                            if (eqPart != null) PreviewSinglePart(eqPart);
                            RefreshAll();
                        }
                    });
                }
            }
        }

        private string GetPreviewPartIdForSlot(PartSlot slot)
        {
            switch (slot)
            {
                case PartSlot.Head: return previewHeadId;
                case PartSlot.Torso: return previewTorsoId;
                case PartSlot.LeftArm: return previewLeftArmId;
                case PartSlot.RightArm: return previewRightArmId;
                case PartSlot.Legs: return previewLegsId;
                case PartSlot.Core: return previewCoreId;
                default: return previewHeadId;
            }
        }

        private void PreviewSingleSkeleton(RobotSkeletonData skel)
        {
            if (skel == null) return;
            previewSkeletonId = skel.id;
            previewHighlightedItemId = skel.id;
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            RefreshPreviewRobot(PartSlot.Torso);
            RefreshHeader();
            RebuildCatalogList();
        }

        private void PreviewSinglePart(RobotPartData part)
        {
            if (part == null) return;
            switch (part.slot)
            {
                case PartSlot.Head: previewHeadId = part.id; break;
                case PartSlot.Torso: previewTorsoId = part.id; break;
                case PartSlot.LeftArm: previewLeftArmId = part.id; break;
                case PartSlot.RightArm: previewRightArmId = part.id; break;
                case PartSlot.Legs: previewLegsId = part.id; break;
                case PartSlot.Core: previewCoreId = part.id; break;
            }
            previewHighlightedItemId = part.id;
            AudioManager.Instance?.PlaySFX("sfx_ui_click");
            RefreshPreviewRobot(part.slot);
            RefreshHeader();
            RebuildCatalogList();
        }

        // Legacy fallback vertical list builders (used only if gridContainer is absent)
        private void BuildSkeletonsList(GameManager gm)
        {
            foreach (var skel in gm.Database.skeletons)
            {
                if (skel == null) continue;
                var card = CreateCardRoot("Skel_" + skel.id, UIThemeHelper.GetRarityColor(skel.rarity), 188f);
                AddCardHeader(card.transform, skel.displayName, UIThemeHelper.GetRarityColor(skel.rarity));
                AddCardBody(card.transform, skel.description);
            }
        }

        private void BuildPartsList(GameManager gm)
        {
            foreach (var part in gm.Database.GetPartsBySlot(activeSlot))
            {
                if (part == null) continue;
                var card = CreateCardRoot("Part_" + part.id, UIThemeHelper.GetRarityColor(part.rarity), 184f);
                AddCardHeader(card.transform, part.displayName, UIThemeHelper.GetRarityColor(part.rarity));
                AddCardBody(card.transform, part.description);
            }
        }

        private void BuildPresetsList(GameManager gm)
        {
            foreach (var preset in gm.Database.presets)
            {
                bool owned = gm.Progression.IsPresetOwned(preset.id);
                var pStats = gm.Progression.ComputeStatsForLoadout(
                    preset.headPartId, preset.torsoPartId, preset.leftArmPartId, preset.rightArmPartId, preset.legsPartId, preset.corePartId, 1, null, preset.skeletonId);

                var card = CreateCardRoot("Preset_" + preset.id, UIThemeHelper.AccentGold, 184f);
                AddCardHeader(card.transform, $"{preset.displayName}  ({preset.archetype}) — PWR {pStats.ComputePowerRating()}", UIThemeHelper.AccentGold);
                AddCardBody(card.transform, $"{preset.tagline}\nHP {Mathf.RoundToInt(pStats.maxHp)} | ATK {Mathf.RoundToInt(pStats.attack)} | SPD {Mathf.RoundToInt(pStats.speed)} | DEF {Mathf.RoundToInt(pStats.defense)}");

                var btnRow = AddCardButtonRow(card.transform);
                var prevBtn = UIThemeHelper.CreateButton("Preview", btnRow.transform, "PREVIEW 3D", UIThemeHelper.MutedSlate, 19, buttonSprite);
                prevBtn.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.PlaySFX("sfx_ui_click");
                    if (!string.IsNullOrEmpty(preset.skeletonId)) previewSkeletonId = preset.skeletonId;
                    previewHeadId = preset.headPartId;
                    previewTorsoId = preset.torsoPartId;
                    previewLeftArmId = preset.leftArmPartId;
                    previewRightArmId = preset.rightArmPartId;
                    previewLegsId = preset.legsPartId;
                    previewCoreId = preset.corePartId;
                    previewColorId = preset.defaultColorSchemeId;
                    RefreshPreviewRobot(PartSlot.Torso);
                    RefreshHeader();
                });

                if (!owned)
                {
                    bool canBuy = gm.SaveData.scrapCredits >= preset.buyCostScrap;
                    var buyBtn = UIThemeHelper.CreateButton("BuyPreset", btnRow.transform, $"BUY ROBOT ({preset.buyCostScrap} SCRAP)",
                        canBuy ? UIThemeHelper.AccentGreen : UIThemeHelper.MutedSlate, 19, buttonSprite);
                    buyBtn.interactable = canBuy;
                    buyBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryBuyPreset(preset.id, true))
                        {
                            gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            SyncPreviewToEquipped();
                            RefreshPreviewRobot(PartSlot.Torso);
                            RefreshAll();
                        }
                    });
                }
                else
                {
                    var eqBtn = UIThemeHelper.CreateButton("EquipPreset", btnRow.transform, "EQUIP BUILD", UIThemeHelper.PrimaryCyan, 19, buttonSprite);
                    eqBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.EquipPreset(preset.id))
                        {
                            gm.Progression.SaveCurrentToLoadoutSlot(gm.SaveData.activeLoadoutIndex);
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_ui_click");
                            SyncPreviewToEquipped();
                            RefreshPreviewRobot(PartSlot.Torso);
                            RefreshAll();
                        }
                    });
                }
            }
        }

        private void BuildPaintAndFinishList(GameManager gm)
        {
            var fHdr = UIThemeHelper.CreateText("FinHdr", listContainer, "SURFACE FINISHES (TAP TO PREVIEW)", 22, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            fHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            for (int f = 0; f < GameDatabase.FinishNames.Length; f++)
            {
                int finIdx = f;
                bool owned = gm.Progression.IsFinishOwned(finIdx);
                bool eq = gm.SaveData.equippedFinishIndex == finIdx;
                int cost = GameDatabase.FinishCosts[finIdx];

                var card = CreateCardRoot("Finish_" + finIdx, UIThemeHelper.PrimaryCyan, 124f);
                AddCardHeader(card.transform, $"{GameDatabase.FinishNames[finIdx]}" + (eq ? "  ★ ACTIVE" : ""), UIThemeHelper.PrimaryCyan);
                var btnRow = AddCardButtonRow(card.transform);

                var prevBtn = UIThemeHelper.CreateButton("PreviewFin", btnRow.transform, "PREVIEW", UIThemeHelper.MutedSlate, 18, buttonSprite);
                prevBtn.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.PlaySFX("sfx_ui_click");
                    previewFinishIndex = finIdx;
                    RefreshPreviewRobot(PartSlot.Torso);
                    RefreshHeader();
                });

                if (!owned)
                {
                    bool canBuy = gm.SaveData.scrapCredits >= cost;
                    var buyBtn = UIThemeHelper.CreateButton("BuyFin", btnRow.transform, $"BUY ({cost} SCRAP)",
                        canBuy ? UIThemeHelper.AccentGreen : UIThemeHelper.MutedSlate, 18, buttonSprite);
                    buyBtn.interactable = canBuy;
                    buyBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryBuyFinish(finIdx, true))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            SyncPreviewToEquipped();
                            RefreshPreviewRobot(PartSlot.Torso);
                            RefreshAll();
                        }
                    });
                }
                else
                {
                    var eqBtn = UIThemeHelper.CreateButton("EqFin", btnRow.transform, eq ? "APPLIED" : "APPLY FINISH",
                        eq ? UIThemeHelper.MutedSlate : UIThemeHelper.PrimaryCyan, 18, buttonSprite);
                    eqBtn.interactable = !eq;
                    eqBtn.onClick.AddListener(() =>
                    {
                        gm.Progression.TryEquipFinish(finIdx);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        SyncPreviewToEquipped();
                        RefreshPreviewRobot(PartSlot.Torso);
                        RefreshAll();
                    });
                }
            }

            var cHdr = UIThemeHelper.CreateText("ColHdr", listContainer, "COLORWAYS", 22, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            cHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            foreach (var scheme in gm.Database.colorSchemes)
            {
                bool owned = gm.Progression.IsColorOwned(scheme.id);
                bool equipped = gm.SaveData.equippedColorId == scheme.id;
                var card = CreateCardRoot("Color_" + scheme.id, scheme.primaryColor, 128f);

                AddCardHeader(card.transform, scheme.displayName + (equipped ? "  ★ ACTIVE" : ""), scheme.visorColor);
                var btnRow = AddCardButtonRow(card.transform);

                var sw = UIThemeHelper.CreatePanel("Swatch", btnRow.transform, scheme.primaryColor, cardSprite);
                sw.gameObject.AddComponent<LayoutElement>().preferredWidth = 64f;

                var prevBtn = UIThemeHelper.CreateButton("PrevCol", btnRow.transform, "PREVIEW", UIThemeHelper.MutedSlate, 18, buttonSprite);
                prevBtn.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.PlaySFX("sfx_ui_click");
                    previewColorId = scheme.id;
                    RefreshPreviewRobot(PartSlot.Torso);
                    RefreshHeader();
                });

                if (!owned)
                {
                    bool canBuy = gm.SaveData.scrapCredits >= scheme.unlockCostScrap;
                    var buyBtn = UIThemeHelper.CreateButton("BuyColor", btnRow.transform, $"UNLOCK ({scheme.unlockCostScrap} SCRAP)",
                        canBuy ? UIThemeHelper.AccentGreen : UIThemeHelper.MutedSlate, 18, buttonSprite);
                    buyBtn.interactable = canBuy;
                    buyBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryBuyColor(scheme.id, true))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            SyncPreviewToEquipped();
                            RefreshPreviewRobot(PartSlot.Torso);
                            RefreshAll();
                        }
                    });
                }
                else
                {
                    var eqBtn = UIThemeHelper.CreateButton("EquipColor", btnRow.transform, equipped ? "EQUIPPED" : "APPLY PAINT",
                        equipped ? UIThemeHelper.MutedSlate : UIThemeHelper.PrimaryCyan, 18, buttonSprite);
                    eqBtn.interactable = !equipped;
                    eqBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryEquipColor(scheme.id))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_ui_click");
                            SyncPreviewToEquipped();
                            RefreshPreviewRobot(PartSlot.Torso);
                            RefreshAll();
                        }
                    });
                }
            }
        }

        private void BuildSkillsList(GameManager gm)
        {
            if (skillTreeModal != null)
            {
                var treeCard = CreateCardRoot("SkillTreeBanner", UIThemeHelper.AccentGold, 118f);
                AddCardHeader(treeCard.transform, $"PILOT SKILL TREE & SERI-A PART SKILLS  ({gm.Progression.GetAvailableSkillPoints()} SP AVAILABLE)", UIThemeHelper.AccentGold);
                var btnRowTop = AddCardButtonRow(treeCard.transform);
                var openTreeBtn = UIThemeHelper.CreateButton("OpenSkillTree", btnRowTop.transform, "OPEN SKILL TREE & PART SIGNATURES (15+15)", UIThemeHelper.PrimaryCyan, 18, buttonSprite);
                openTreeBtn.onClick.AddListener(() =>
                {
                    AudioManager.Instance?.PlaySFX("sfx_ui_click");
                    skillTreeModal.Open(() => RefreshAll(), 3);
                });
            }

            foreach (var ab in gm.Database.abilities)
            {
                bool owned = gm.Progression.IsAbilityOwned(ab.id);
                bool eq1 = gm.SaveData.equippedSpecial1Id == ab.id;
                bool eq2 = gm.SaveData.equippedSpecial2Id == ab.id;
                bool eqP = gm.SaveData.equippedPassiveId == ab.id;

                string badge = ab.isPassive ? "[PASSIVE MOD]" : $"[SPECIAL | {Mathf.RoundToInt(ab.overdriveCost)} OD]";
                if (eq1) badge += "  ★ SLOT 1";
                if (eq2) badge += "  ★ SLOT 2";
                if (eqP) badge += "  ★ ACTIVE MOD";

                var card = CreateCardRoot("Skill_" + ab.id, ab.accentColor, 166f);
                AddCardHeader(card.transform, $"{ab.displayName}  {badge}", ab.isPassive ? UIThemeHelper.AccentGreen : UIThemeHelper.AccentOrange);
                AddCardBody(card.transform, ab.description);

                var btnRow = AddCardButtonRow(card.transform);
                if (!owned)
                {
                    bool canBuy = gm.SaveData.scrapCredits >= ab.unlockCostScrap && gm.SaveData.gearShards >= ab.unlockCostShards;
                    var buyBtn = UIThemeHelper.CreateButton("UnlockSkill", btnRow.transform,
                        $"UNLOCK ({ab.unlockCostScrap}S / {ab.unlockCostShards}G)",
                        canBuy ? UIThemeHelper.AccentGreen : UIThemeHelper.MutedSlate, 19, buttonSprite);
                    buyBtn.interactable = canBuy;
                    buyBtn.onClick.AddListener(() =>
                    {
                        if (gm.Progression.TryUnlockAbility(ab.id))
                        {
                            gm.PersistSave();
                            AudioManager.Instance?.PlaySFX("sfx_upgrade");
                            RefreshAll();
                        }
                    });
                }
                else if (ab.isPassive)
                {
                    var eqBtn = UIThemeHelper.CreateButton("EquipPassive", btnRow.transform, eqP ? "EQUIPPED" : "EQUIP PASSIVE",
                        eqP ? UIThemeHelper.MutedSlate : UIThemeHelper.AccentGreen, 19, buttonSprite);
                    eqBtn.interactable = !eqP;
                    eqBtn.onClick.AddListener(() =>
                    {
                        gm.Progression.TryEquipAbility(ab.id, 0);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        RefreshAll();
                    });
                }
                else
                {
                    var s1Btn = UIThemeHelper.CreateButton("Slot1", btnRow.transform, eq1 ? "SLOT 1 ★" : "SET SLOT 1",
                        eq1 ? UIThemeHelper.MutedSlate : UIThemeHelper.PrimaryCyan, 19, buttonSprite);
                    s1Btn.interactable = !eq1;
                    s1Btn.onClick.AddListener(() =>
                    {
                        gm.Progression.TryEquipAbility(ab.id, 0);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        RefreshAll();
                    });

                    var s2Btn = UIThemeHelper.CreateButton("Slot2", btnRow.transform, eq2 ? "SLOT 2 ★" : "SET SLOT 2",
                        eq2 ? UIThemeHelper.MutedSlate : UIThemeHelper.AccentOrange, 19, buttonSprite);
                    s2Btn.interactable = !eq2;
                    s2Btn.onClick.AddListener(() =>
                    {
                        gm.Progression.TryEquipAbility(ab.id, 1);
                        gm.PersistSave();
                        AudioManager.Instance?.PlaySFX("sfx_ui_click");
                        RefreshAll();
                    });
                }
            }
        }

        private Image CreateCardRoot(string cardName, Color borderTint, float height)
        {
            var card = UIThemeHelper.CreatePanel(cardName, listContainer, UIThemeHelper.PanelCard, cardSprite);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height + 14f;
            le.minHeight = height + 14f;

            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 10, 10);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(borderTint.r, borderTint.g, borderTint.b, 0.78f);
            outline.effectDistance = new Vector2(2f, -2f);
            return card;
        }

        private void AddCardHeader(Transform parent, string title, Color col)
        {
            var t = UIThemeHelper.CreateText("Title", parent, title, 21, TextAnchor.MiddleLeft, col);
            UIThemeHelper.ConfigureTextBestFit(t, 14, 21);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 30f;
            le.preferredHeight = 34f;
        }

        private void AddCardBody(Transform parent, string body)
        {
            var t = UIThemeHelper.CreateText("Body", parent, body, 16, TextAnchor.UpperLeft, new Color(0.84f, 0.88f, 0.96f), FontStyle.Normal);
            UIThemeHelper.ConfigureTextBestFit(t, 12, 16);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 52f;
            le.preferredHeight = 62f;
        }

        private GameObject AddCardButtonRow(Transform parent)
        {
            var row = UIThemeHelper.CreateUIObject("Buttons", parent);
            var le = row.AddComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 50f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        private string FormatDelta(float val)
        {
            int r = Mathf.RoundToInt(val);
            if (r > 0) return $"+{r}";
            return r.ToString();
        }
    }
}
