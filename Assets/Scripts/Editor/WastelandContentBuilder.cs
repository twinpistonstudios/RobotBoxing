using System.Collections.Generic;
using IronKnuckle.Data;
using IronKnuckle.Robot;
using IronKnuckle.UI;
using IronKnuckle.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace IronKnuckle.Editor
{
    public static class WastelandContentBuilder
    {
        private const string TournRoot = "Assets/Data/Tournaments";
        private const string MaterialsRoot = "Assets/Art/Materials";

        public static List<TournamentData> CreateAllTournaments()
        {
            if (!AssetDatabase.IsValidFolder(TournRoot))
                AssetDatabase.CreateFolder("Assets/Data", "Tournaments");

            var list = new List<TournamentData>();

            void AddT(string id, string name, string sub, string desc, ArenaTheme theme, int size, bool endless,
                int fee, int minPwr, int reqCh, int pScrap, int pShards,
                string[] opps, string[] drops, string champDrop)
            {
                string path = $"{TournRoot}/{id}.asset";
                var t = AssetDatabase.LoadAssetAtPath<TournamentData>(path);
                if (t == null)
                {
                    t = ScriptableObject.CreateInstance<TournamentData>();
                    AssetDatabase.CreateAsset(t, path);
                }
                t.id = id;
                t.tournamentName = name;
                t.subtitle = sub;
                t.description = desc;
                t.arenaTheme = theme;
                t.bracketSize = size;
                t.isEndless = endless;
                t.entryFeeScrap = fee;
                t.minPowerRecommended = minPwr;
                t.requiredChapterIndex = reqCh;
                t.prizeScrap = pScrap;
                t.prizeShards = pShards;
                t.opponentIds = opps;
                t.dropPartIds = drops;
                t.guaranteedChampionPartId = champDrop;
                EditorUtility.SetDirty(t);
                list.Add(t);
            }

            AddT("tourn_rustpit_cup", "Rustpit Rookie Cup", "2-Round Desert Cage Qualifier",
                "Scrapyard brawl where fresh Seri A rigs earn battle-tested steel drops.",
                ArenaTheme.RustpitCage, 4, false, 0, 210, 1, 360, 18,
                new[] { "opp_01_tin_man", "opp_02_sparky", "opp_03_bulldozer" },
                new[] { "head_a02", "larm_a06", "rarm_a03", "legs_a04" },
                "core_a02");

            AddT("tourn_gasworks_brawl", "Gasworks Oil Brawl", "2-Round Refinery Elimination",
                "Fight across slick oil grates lined with roaring diesel stacks.",
                ArenaTheme.GasworksRefinery, 4, false, 120, 270, 2, 540, 26,
                new[] { "opp_03_bulldozer", "opp_04_neon_kid", "opp_05_ronin_x", "opp_06_volt_king" },
                new[] { "head_a05", "torso_a05", "larm_a08", "rarm_a06", "legs_a05" },
                "core_a09");

            AddT("tourn_red_canyon", "Red Canyon Convoy", "3-Round 8-Bot Convoy Knockout",
                "Survive Quarterfinals, Semifinals, and Finals along the highway of steel.",
                ArenaTheme.RedCanyonConvoy, 8, false, 200, 340, 3, 780, 36,
                new[] { "opp_04_neon_kid", "opp_05_ronin_x", "opp_06_volt_king", "opp_07_anvil_9", "opp_08_cinder", "opp_09_magma_lord" },
                new[] { "head_a08", "torso_a08", "larm_a10", "rarm_a10", "legs_a11" },
                "core_a11");

            AddT("tourn_foundry_masters", "Iron Foundry Masters", "3-Round Heavy Industrial Cup",
                "Elite syndicate lieutenants clash under molten foundry cranes.",
                ArenaTheme.GasworksRefinery, 8, false, 320, 420, 4, 1050, 48,
                new[] { "opp_06_volt_king", "opp_07_anvil_9", "opp_08_cinder", "opp_09_magma_lord", "opp_10_phantom_0", "opp_11_aegis_prime" },
                new[] { "head_a10", "torso_a12", "larm_a11", "rarm_a12", "legs_a12" },
                "core_a10");

            AddT("tourn_citadel_finals", "Citadel Thunderdome Finals", "Grand 8-Bot Warlord Championship",
                "Two bots enter the chained Thunderdome, one champion rolls out.",
                ArenaTheme.CitadelThunderdome, 8, false, 480, 500, 5, 1600, 75,
                new[] { "opp_07_anvil_9", "opp_08_cinder", "opp_09_magma_lord", "opp_10_phantom_0", "opp_11_aegis_prime", "opp_12_omega_apex" },
                new[] { "head_a15", "torso_a15", "larm_a14", "rarm_a14", "legs_a15" },
                "torso_a14");

            AddT("tourn_endless_pit", "Wasteland Endless Pit", "Endless Survival Gauntlet",
                "Consecutive knockout bouts with escalating scrap and guaranteed part drops every 2 wins.",
                ArenaTheme.CitadelThunderdome, 4, true, 150, 290, 2, 420, 22,
                new[] { "opp_04_neon_kid", "opp_06_volt_king", "opp_08_cinder", "opp_10_phantom_0", "opp_12_omega_apex" },
                new[] { "head_a13", "torso_a07", "larm_a15", "rarm_a15", "legs_a13", "core_a15" },
                "core_a07");

            return list;
        }

        private static Sprite LoadUI(string fn) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/" + fn);

        public static TournamentUI BuildSharedTournamentModal(Transform safeRoot)
        {
            var panelSp = LoadUI("ui_panel_rounded.png");
            var panelAcc = LoadUI("ui_panel_accent.png");
            var btnPrimary = LoadUI("ui_button_primary.png");
            var btnSec = LoadUI("ui_button_secondary.png");

            var modal = UIThemeHelper.CreatePanel("TournamentModal", safeRoot, new Color(0.06f, 0.04f, 0.03f, 0.97f), panelAcc);
            UIThemeHelper.StretchFull(modal.rectTransform, 24f);
            var ui = modal.gameObject.AddComponent<TournamentUI>();
            ui.cardSprite = panelSp;
            ui.buttonSprite = btnPrimary;

            var hdr = UIThemeHelper.CreateText("Header", modal.transform, "WASTELAND TOURNAMENTS & BRACKETS", 30, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hdr, 18, 30);
            SetRect(hdr.rectTransform, 0.03f, 0.88f, 0.80f, 0.97f);

            ui.closeButton = UIThemeHelper.CreateButton("CloseBtn", modal.transform, "BACK", UIThemeHelper.AccentRed, 22, btnSec);
            SetRect(ui.closeButton.GetComponent<RectTransform>(), 0.83f, 0.89f, 0.97f, 0.96f);

            // Left Scrollable Tournament List
            var listPanel = UIThemeHelper.CreatePanel("ListScroll", modal.transform, new Color(0.08f, 0.06f, 0.05f, 0.88f), panelSp);
            SetRect(listPanel.rectTransform, 0.03f, 0.05f, 0.48f, 0.86f);
            var scroll = listPanel.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            var vp = UIThemeHelper.CreateUIObject("Viewport", listPanel.transform);
            UIThemeHelper.StretchFull(vp.GetComponent<RectTransform>(), 8f);
            vp.AddComponent<RectMask2D>();
            scroll.viewport = vp.GetComponent<RectTransform>();

            var content = UIThemeHelper.CreateUIObject("Content", vp.transform);
            var cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = cRt;
            ui.cardsContainer = content.transform;

            // Right Bracket & Loot Details Panel
            var detPanel = UIThemeHelper.CreatePanel("DetailsPanel", modal.transform, UIThemeHelper.PanelCard, panelAcc);
            SetRect(detPanel.rectTransform, 0.50f, 0.05f, 0.97f, 0.86f);

            ui.detailsTitleText = UIThemeHelper.CreateText("DetTitle", detPanel.transform, "TOURNAMENT DETAILS", 24, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(ui.detailsTitleText, 15, 24);
            SetRect(ui.detailsTitleText.rectTransform, 0.04f, 0.84f, 0.96f, 0.96f);

            ui.detailsBodyText = UIThemeHelper.CreateText("DetBody", detPanel.transform, "Bracket info", 18, TextAnchor.UpperLeft, new Color(0.92f, 0.86f, 0.78f));
            UIThemeHelper.ConfigureTextBestFit(ui.detailsBodyText, 12, 18);
            SetRect(ui.detailsBodyText.rectTransform, 0.04f, 0.22f, 0.96f, 0.82f);

            ui.primaryActionButton = UIThemeHelper.CreateButton("EnterBtn", detPanel.transform, "ENTER TOURNAMENT", UIThemeHelper.AccentOrange, 22, btnPrimary);
            SetRect(ui.primaryActionButton.GetComponent<RectTransform>(), 0.04f, 0.05f, 0.68f, 0.19f);
            ui.primaryActionLabel = ui.primaryActionButton.GetComponentInChildren<Text>();

            ui.abandonButton = UIThemeHelper.CreateButton("AbandonBtn", detPanel.transform, "RETIRE", UIThemeHelper.AccentRed, 19, btnSec);
            SetRect(ui.abandonButton.GetComponent<RectTransform>(), 0.71f, 0.05f, 0.96f, 0.19f);

            modal.gameObject.SetActive(false);
            return ui;
        }

        public static StoryDialogueUI BuildSharedStoryModal(Transform safeRoot)
        {
            var panelSp = LoadUI("ui_panel_rounded.png");
            var panelAcc = LoadUI("ui_panel_accent.png");
            var btnPrimary = LoadUI("ui_button_primary.png");
            var btnSec = LoadUI("ui_button_secondary.png");

            var modal = UIThemeHelper.CreatePanel("StoryModal", safeRoot, new Color(0.05f, 0.035f, 0.03f, 0.96f), panelAcc);
            SetRect(modal.rectTransform, 0.10f, 0.10f, 0.90f, 0.90f);
            var ui = modal.gameObject.AddComponent<StoryDialogueUI>();

            string[] pFiles = { "npc_vex.png", "npc_crankjaw.png", "npc_valkyrie.png", "npc_krom.png" };
            ui.portraitNames = pFiles;
            ui.portraitSprites = new Sprite[pFiles.Length];
            for (int i = 0; i < pFiles.Length; i++)
                ui.portraitSprites[i] = LoadUI("Portraits/" + pFiles[i]);

            ui.chapterText = UIThemeHelper.CreateText("Chapter", modal.transform, "CH.1: SCRAPYARD AWAKENING", 20, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(ui.chapterText, 13, 20);
            SetRect(ui.chapterText.rectTransform, 0.04f, 0.87f, 0.80f, 0.96f);

            ui.closeButton = UIThemeHelper.CreateButton("Close", modal.transform, "CLOSE", UIThemeHelper.MutedSlate, 18, btnSec);
            SetRect(ui.closeButton.GetComponent<RectTransform>(), 0.83f, 0.87f, 0.96f, 0.96f);

            ui.questTitleText = UIThemeHelper.CreateText("QTitle", modal.transform, "QUEST TITLE", 26, TextAnchor.MiddleLeft, Color.white);
            UIThemeHelper.ConfigureTextBestFit(ui.questTitleText, 16, 26);
            SetRect(ui.questTitleText.rectTransform, 0.04f, 0.77f, 0.96f, 0.86f);

            // Portrait + Speaker Dialogue Area
            var pFrame = UIThemeHelper.CreatePanel("PortraitFrame", modal.transform, new Color(0.16f, 0.11f, 0.09f, 1f), panelAcc);
            SetRect(pFrame.rectTransform, 0.04f, 0.32f, 0.28f, 0.74f);
            var pImgGo = UIThemeHelper.CreateUIObject("Portrait", pFrame.transform);
            UIThemeHelper.StretchFull(pImgGo.GetComponent<RectTransform>(), 8f);
            ui.portraitImage = pImgGo.AddComponent<Image>();
            ui.portraitImage.preserveAspect = true;

            var dlgBox = UIThemeHelper.CreatePanel("DialogueBox", modal.transform, UIThemeHelper.PanelCard, panelSp);
            SetRect(dlgBox.rectTransform, 0.30f, 0.32f, 0.96f, 0.74f);

            ui.speakerText = UIThemeHelper.CreateText("Speaker", dlgBox.transform, "VEX 'SPANNER'", 22, TextAnchor.MiddleLeft, UIThemeHelper.AccentOrange);
            SetRect(ui.speakerText.rectTransform, 0.04f, 0.78f, 0.96f, 0.94f);

            ui.dialogueBodyText = UIThemeHelper.CreateText("Line", dlgBox.transform, "Dialogue text", 21, TextAnchor.UpperLeft, new Color(0.95f, 0.90f, 0.82f));
            UIThemeHelper.ConfigureTextBestFit(ui.dialogueBodyText, 14, 21);
            SetRect(ui.dialogueBodyText.rectTransform, 0.04f, 0.08f, 0.96f, 0.74f);

            ui.objectiveText = UIThemeHelper.CreateText("Objective", modal.transform, "OBJECTIVE", 19, TextAnchor.MiddleLeft, UIThemeHelper.PrimaryCyan);
            UIThemeHelper.ConfigureTextBestFit(ui.objectiveText, 13, 19);
            SetRect(ui.objectiveText.rectTransform, 0.04f, 0.19f, 0.96f, 0.29f);

            ui.nextButton = UIThemeHelper.CreateButton("NextBtn", modal.transform, "NEXT >", UIThemeHelper.AccentGold, 20, btnSec);
            SetRect(ui.nextButton.GetComponent<RectTransform>(), 0.56f, 0.05f, 0.76f, 0.17f);
            ui.nextButtonLabel = ui.nextButton.GetComponentInChildren<Text>();

            ui.claimRewardButton = UIThemeHelper.CreateButton("ClaimBtn", modal.transform, "CLAIM REWARD!", UIThemeHelper.AccentGreen, 21, btnPrimary);
            SetRect(ui.claimRewardButton.GetComponent<RectTransform>(), 0.04f, 0.05f, 0.52f, 0.17f);

            modal.gameObject.SetActive(false);
            return ui;
        }

        public static void BuildWastelandHubScene(GameDatabase db, VolumeProfile volProfile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Warm sunset desert atmosphere
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.22f, 0.11f, 0.06f, 1f);
            cam.fieldOfView = 50f;
            camGo.transform.position = new Vector3(0f, 4.2f, -6.5f);
            camGo.AddComponent<AudioListener>();
            var ucd = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.28f, 0.16f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.18f, 0.12f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.06f, 0.04f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.22f, 0.11f, 0.06f);
            RenderSettings.fogDensity = 0.011f;

            var volGo = new GameObject("GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volProfile;

            var sunGo = new GameObject("DesertSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.95f;
            sun.color = new Color(1.0f, 0.78f, 0.48f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(36f, -42f, 0f);

            var rimGo = new GameObject("HeatRim");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.90f;
            rim.color = new Color(1.0f, 0.42f, 0.14f);
            rimGo.transform.rotation = Quaternion.Euler(18f, 140f, 0f);

            // EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 110m x 110m Desert Ground
            var groundMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_WastelandTerrain.mat");
            var arenaMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_ArenaMetal.mat");
            var hazardMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_Hazard.mat");
            var emberMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_RingGlow.mat");
            var turretMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsRoot + "/Mat_GarageFloor.mat");

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "WastelandTerrain";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(11.5f, 1f, 11.5f);
            floor.GetComponent<Renderer>().sharedMaterial = groundMat;

            var worldGo = new GameObject("[WastelandWorld]");
            var worldMgr = worldGo.AddComponent<WastelandWorldManager>();

            // Perimeter Desert Mesa Rocks & Rusted Wrecks
            for (int i = 0; i < 20; i++)
            {
                float ang = i * (360f / 20f) * Mathf.Deg2Rad;
                var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.name = "MesaWall_" + i;
                rock.transform.position = new Vector3(Mathf.Cos(ang) * 53f, 2.2f, Mathf.Sin(ang) * 53f);
                rock.transform.rotation = Quaternion.Euler(Random.Range(-6f, 6f), i * 18f, Random.Range(-6f, 6f));
                rock.transform.localScale = new Vector3(12f, 6.5f + (i % 3) * 2.5f, 6.5f);
                rock.GetComponent<Renderer>().sharedMaterial = groundMat;
            }

            // Landmarks & Interactables
            var interactList = new List<WastelandInteractable>();

            WastelandInteractable SpawnZone(string name, Vector3 pos, WastelandPointType type, string id, string title, string prompt,
                Color markerCol, bool largeGate = true, string tournId = "", string speaker = "", string port = "", string greet = "")
            {
                var root = new GameObject(name);
                root.transform.position = pos;

                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "MarkerRing";
                Object.DestroyImmediate(ring.GetComponent<Collider>());
                ring.transform.SetParent(root.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                float rScale = largeGate ? 4.4f : 2.2f;
                ring.transform.localScale = new Vector3(rScale, 0.04f, rScale);
                ring.GetComponent<Renderer>().sharedMaterial = emberMat;

                if (largeGate)
                {
                    var deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    deck.name = "Platform";
                    Object.DestroyImmediate(deck.GetComponent<Collider>());
                    deck.transform.SetParent(root.transform, false);
                    deck.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                    deck.transform.localScale = new Vector3(7f, 0.25f, 7f);
                    deck.GetComponent<Renderer>().sharedMaterial = type == WastelandPointType.GarageForge ? turretMat : arenaMat;

                    for (int p = -1; p <= 1; p += 2)
                    {
                        var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        pillar.name = "GatePillar";
                        Object.DestroyImmediate(pillar.GetComponent<Collider>());
                        pillar.transform.SetParent(root.transform, false);
                        pillar.transform.localPosition = new Vector3(p * 3.2f, 2.2f, 0f);
                        pillar.transform.localScale = new Vector3(0.65f, 4.4f, 0.65f);
                        pillar.GetComponent<Renderer>().sharedMaterial = hazardMat;
                    }
                    var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    beam.name = "CrossBeam";
                    Object.DestroyImmediate(beam.GetComponent<Collider>());
                    beam.transform.SetParent(root.transform, false);
                    beam.transform.localPosition = new Vector3(0f, 4.5f, 0f);
                    beam.transform.localScale = new Vector3(7.4f, 0.7f, 0.85f);
                    beam.GetComponent<Renderer>().sharedMaterial = arenaMat;
                }
                else if (type == WastelandPointType.StoryNPC)
                {
                    string slug = id == "npc_vex" ? "a06" : (id == "npc_crankjaw" ? "a12" : (id == "npc_valkyrie" ? "a13" : "a15"));
                    string colId = id == "npc_vex" ? "color_wasteland_ochre" : (id == "npc_crankjaw" ? "color_sunset" : (id == "npc_valkyrie" ? "color_neon_cyan" : "color_crimson"));
                    var npcBody = new GameObject("NPC_Body");
                    npcBody.transform.SetParent(root.transform, false);
                    npcBody.transform.localPosition = Vector3.zero;
                    Vector3 toHub = -pos;
                    toHub.y = 0f;
                    npcBody.transform.localRotation = toHub.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toHub.normalized) : Quaternion.Euler(0f, 180f, 0f);
                    npcBody.transform.localScale = Vector3.one;
                    var rb = npcBody.AddComponent<RobotBuilder>();
                    var rv = npcBody.AddComponent<RobotVisualController>();
                    rb.ApplyLoadout(db, $"head_{slug}", $"torso_{slug}", $"larm_{slug}", $"rarm_{slug}", $"legs_{slug}", $"core_{slug}", colId, 5, $"skel_{slug}");
                    rv.Initialize(true);
                }
                else
                {
                    var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    crate.name = "CrateMesh";
                    crate.transform.SetParent(root.transform, false);
                    crate.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                    crate.transform.localScale = new Vector3(1.25f, 1.0f, 1.25f);
                    crate.GetComponent<Renderer>().sharedMaterial = hazardMat;
                }

                var wi = root.AddComponent<WastelandInteractable>();
                wi.pointType = type;
                wi.interactableId = id;
                wi.displayTitle = title;
                wi.actionPrompt = prompt;
                wi.interactRadius = largeGate ? 5.2f : 3.6f;
                wi.tournamentId = tournId;
                wi.speakerName = speaker;
                wi.portraitFile = port;
                wi.idleGreeting = greet;
                wi.markerRing = ring;
                interactList.Add(wi);
                return wi;
            }

            // Major Sectors
            SpawnZone("Gate_ScrapForge", new Vector3(0f, 0f, 14f), WastelandPointType.GarageForge, "gate_forge", "VEX'S SCRAP FORGE", "ENTER WORKSHOP", UIThemeHelper.AccentGold, true);
            SpawnZone("Gate_Rustpit", new Vector3(-24f, 0f, 6f), WastelandPointType.TournamentGate, "gate_rustpit", "RUSTPIT ROOKIE CUP", "OPEN BRACKET", UIThemeHelper.AccentOrange, true, "tourn_rustpit_cup");
            SpawnZone("Sparring_Yard", new Vector3(-16f, 0f, 18f), WastelandPointType.SparringRing, "spar_yard", "TRAINING SPARRING CAGE", "START SPARRING", UIThemeHelper.PrimaryCyan, true);
            SpawnZone("Gate_Gasworks", new Vector3(24f, 0f, 12f), WastelandPointType.TournamentGate, "gate_gasworks", "GASWORKS OIL BRAWL", "OPEN BRACKET", UIThemeHelper.AccentOrange, true, "tourn_gasworks_brawl");
            SpawnZone("Gate_RedCanyon", new Vector3(-25f, 0f, -22f), WastelandPointType.TournamentGate, "gate_canyon", "RED CANYON CONVOY", "OPEN BRACKET", UIThemeHelper.AccentOrange, true, "tourn_red_canyon");
            SpawnZone("Gate_Foundry", new Vector3(25f, 0f, -18f), WastelandPointType.TournamentGate, "gate_foundry", "IRON FOUNDRY MASTERS", "OPEN BRACKET", UIThemeHelper.AccentGold, true, "tourn_foundry_masters");
            SpawnZone("Gate_Endless", new Vector3(31f, 0f, -6f), WastelandPointType.TournamentGate, "gate_endless", "ENDLESS SURVIVAL PIT", "ENTER PIT", UIThemeHelper.AccentRed, true, "tourn_endless_pit");
            SpawnZone("Gate_Citadel", new Vector3(0f, 0f, -34f), WastelandPointType.TournamentGate, "gate_citadel", "CITADEL THUNDERDOME", "ENTER FINALS", UIThemeHelper.AccentRed, true, "tourn_citadel_finals");
            SpawnZone("Vault_BlackMarket", new Vector3(-14f, 0f, 28f), WastelandPointType.BlackMarketVault, "vault_black_market", "UNDERGROUND BLACK MARKET", "OPEN CONTRABAND", new Color(0.96f, 0.24f, 0.36f), true);
            SpawnZone("Gate_Underground", new Vector3(14f, 0f, -31f), WastelandPointType.UndergroundStadium, "gate_underground", "UNDERGROUND BLOOD RING", "ENTER CIRCUIT", new Color(1.0f, 0.22f, 0.30f), true);

            // 4 Story NPCs
            SpawnZone("NPC_Vex", new Vector3(-5.5f, 0f, 11f), WastelandPointType.StoryNPC, "npc_vex", "VEX 'SPANNER'", "TALK TO VEX", UIThemeHelper.AccentGold, false, "", "VEX 'SPANNER'", "npc_vex.png", "Weld thicker plates onto your shoulders before stepping into Krom's Citadel!");
            SpawnZone("NPC_Crankjaw", new Vector3(20f, 0f, 15f), WastelandPointType.StoryNPC, "npc_crankjaw", "CRANKJAW", "TALK TO CRANKJAW", UIThemeHelper.AccentOrange, false, "", "CRANKJAW", "npc_crankjaw.png", "Got plenty of oil-soaked scrap in the Gasworks bracket if your pistons don't melt!");
            SpawnZone("NPC_Valkyrie", new Vector3(-20f, 0f, -19f), WastelandPointType.StoryNPC, "npc_valkyrie", "VALKYRIE SIX", "TALK TO VALKYRIE", UIThemeHelper.PrimaryCyan, false, "", "VALKYRIE SIX", "npc_valkyrie.png", "Dash cleanly through heavy hooks on Red Canyon stone and punish their openings!");
            SpawnZone("NPC_Krom", new Vector3(5.5f, 0f, -28f), WastelandPointType.StoryNPC, "npc_krom", "WARLORD KROM", "CONFRONT KROM", UIThemeHelper.AccentRed, false, "", "WARLORD KROM", "npc_krom.png", "Show me an unbeatable chassis in the Thunderdome Finals — if you dare!");

            // 8 Collectible Salvage Crates
            Vector3[] crateCoords =
            {
                new Vector3(11f, 0f, 4f), new Vector3(-12f, 0f, -4f),
                new Vector3(-34f, 0f, 16f), new Vector3(34f, 0f, 20f),
                new Vector3(-35f, 0f, -32f), new Vector3(36f, 0f, -28f),
                new Vector3(-11f, 0f, -31f), new Vector3(12f, 0f, 30f)
            };
            for (int ci = 0; ci < crateCoords.Length; ci++)
            {
                SpawnZone($"SalvageCrate_{ci + 1:00}", crateCoords[ci], WastelandPointType.SalvageCrate, $"crate_{ci + 1:00}", $"SALVAGE CRATE #{ci + 1}", "LOOT CRATE", UIThemeHelper.AccentGreen, false);
            }

            worldMgr.interactables = interactList;
            worldMgr.landmarkPositions = new[]
            {
                new Vector3(0f, 0f, 8f),
                new Vector3(-20f, 0f, 6f),
                new Vector3(20f, 0f, 12f),
                new Vector3(-21f, 0f, -20f),
                new Vector3(0f, 0f, -28f),
                new Vector3(26f, 0f, -12f),
                new Vector3(-12f, 0f, 24f),
                new Vector3(12f, 0f, -25f)
            };
            worldMgr.landmarkNames = new[] { "SCRAP FORGE", "RUSTPIT CAGE", "GASWORKS REFINERY", "RED CANYON", "CITADEL THUNDERDOME", "FOUNDRY & ENDLESS", "BLACK MARKET VAULT", "UNDERGROUND STADIUM" };

            // Player 3D Robot
            var pGo = new GameObject("WastelandPlayer");
            pGo.transform.position = Vector3.zero;
            pGo.AddComponent<RobotBuilder>();
            pGo.AddComponent<RobotVisualController>();
            var pCtrl = pGo.AddComponent<WastelandPlayerController>();
            pCtrl.followCamera = camGo.transform;
            worldMgr.player = pCtrl;

            // Wasteland HUD Canvas
            var canvasGo = new GameObject("WastelandHUDCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = canvasGo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = UIThemeHelper.CreateUIObject("SafeArea", canvasGo.transform);
            UIThemeHelper.StretchFull(safeGo.GetComponent<RectTransform>());
            safeGo.AddComponent<SafeAreaFitter>();

            var hud = canvasGo.AddComponent<WastelandHUD>();
            worldMgr.hud = hud;

            var panelSp = LoadUI("ui_panel_rounded.png");
            var panelAcc = LoadUI("ui_panel_accent.png");
            var btnPrimary = LoadUI("ui_button_primary.png");
            var btnSec = LoadUI("ui_button_secondary.png");

            // Top HUD Bar
            var topBar = UIThemeHelper.CreatePanel("TopBar", safeGo.transform, UIThemeHelper.PanelDark, panelAcc);
            SetRect(topBar.rectTransform, 0.02f, 0.89f, 0.98f, 0.98f);
            var tHlg = topBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tHlg.padding = new RectOffset(16, 16, 8, 8);
            tHlg.spacing = 12f;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = false;

            hud.headerCurrencyText = UIThemeHelper.CreateText("Hdr", topBar.transform, "WASTELAND COMPOUND  |  PWR 240", 20, TextAnchor.MiddleLeft, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hud.headerCurrencyText, 12, 20);
            hud.headerCurrencyText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            hud.storyJournalButton = UIThemeHelper.CreateButton("StoryBtn", topBar.transform, "STORY", UIThemeHelper.PrimaryCyan, 18, btnSec);
            hud.storyJournalButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 135f;
            hud.mapButton = UIThemeHelper.CreateButton("MapBtn", topBar.transform, "FAST MAP", UIThemeHelper.AccentGold, 18, btnSec);
            hud.mapButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 145f;
            hud.workshopShortcutButton = UIThemeHelper.CreateButton("ForgeBtn", topBar.transform, "FORGE", UIThemeHelper.AccentOrange, 18, btnPrimary);
            hud.workshopShortcutButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 135f;
            hud.menuButton = UIThemeHelper.CreateButton("MenuBtn", topBar.transform, "MENU", UIThemeHelper.MutedSlate, 18, btnSec);
            hud.menuButton.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;

            // Active Story Quest & Compass strip
            var qBar = UIThemeHelper.CreatePanel("QuestStrip", safeGo.transform, new Color(0.08f, 0.06f, 0.05f, 0.88f), panelSp);
            SetRect(qBar.rectTransform, 0.02f, 0.80f, 0.60f, 0.88f);
            hud.storyQuestBannerText = UIThemeHelper.CreateText("QTxt", qBar.transform, "CH.1: Talk to Vex", 16, TextAnchor.MiddleLeft, Color.white);
            UIThemeHelper.ConfigureTextBestFit(hud.storyQuestBannerText, 11, 16);
            SetRect(hud.storyQuestBannerText.rectTransform, 0.03f, 0.08f, 0.97f, 0.92f);

            var compBar = UIThemeHelper.CreatePanel("CompassStrip", safeGo.transform, new Color(0.08f, 0.06f, 0.05f, 0.88f), panelSp);
            SetRect(compBar.rectTransform, 0.62f, 0.80f, 0.98f, 0.88f);
            hud.compassText = UIThemeHelper.CreateText("CompassTxt", compBar.transform, "NEAREST ZONE: SCRAP FORGE", 15, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            UIThemeHelper.ConfigureTextBestFit(hud.compassText, 11, 15);
            UIThemeHelper.StretchFull(hud.compassText.rectTransform, 6f);

            hud.toastBannerText = UIThemeHelper.CreateText("ToastTxt", safeGo.transform, "LOOTED!", 28, TextAnchor.MiddleCenter, UIThemeHelper.AccentGreen);
            SetRect(hud.toastBannerText.rectTransform, 0.18f, 0.68f, 0.82f, 0.78f);

            // Circular Wasteland Joystick (bottom-left)
            var joyBg = UIThemeHelper.CreatePanel("HubJoystick", safeGo.transform, Color.white, LoadUI("ui_joystick_ring.png"));
            joyBg.type = Image.Type.Simple;
            joyBg.preserveAspect = true;
            SetRect(joyBg.rectTransform, 0.03f, 0.04f, 0.20f, 0.34f);
            var joyHandle = UIThemeHelper.CreatePanel("Handle", joyBg.transform, Color.white, LoadUI("ui_joystick_knob.png"));
            joyHandle.type = Image.Type.Simple;
            joyHandle.preserveAspect = true;
            joyHandle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            joyHandle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            joyHandle.rectTransform.sizeDelta = new Vector2(84f, 84f);
            var joy = joyBg.gameObject.AddComponent<VirtualJoystick>();
            joy.background = joyBg.rectTransform;
            joy.handle = joyHandle.rectTransform;
            var joyGlow = UIThemeHelper.CreatePanel("DirectionGlow", joyBg.transform, new Color(1f, 0.62f, 0.16f, 0f), LoadUI("ui_joystick_glow.png"));
            joyGlow.type = Image.Type.Simple;
            joyGlow.preserveAspect = true;
            joyGlow.raycastTarget = false;
            UIThemeHelper.StretchFull(joyGlow.rectTransform, 4f);
            joyGlow.transform.SetAsFirstSibling();
            joy.directionGlow = joyGlow;
            joy.maxRadius = 72f;
            pCtrl.joystick = joy;

            // Right Controls (Nitro Dash + Contextual Interact)
            hud.dashBoostButton = UIThemeHelper.CreateButton("NitroBtn", safeGo.transform, "NITRO BOOST", UIThemeHelper.PrimaryCyan, 20, btnSec);
            SetRect(hud.dashBoostButton.GetComponent<RectTransform>(), 0.78f, 0.05f, 0.97f, 0.16f);

            hud.interactButton = UIThemeHelper.CreateButton("InteractBtn", safeGo.transform, "INTERACT", UIThemeHelper.AccentOrange, 22, btnPrimary);
            SetRect(hud.interactButton.GetComponent<RectTransform>(), 0.72f, 0.18f, 0.97f, 0.34f);
            hud.interactButtonLabel = hud.interactButton.GetComponentInChildren<Text>();
            hud.interactButton.gameObject.SetActive(false);

            // Fast Travel Map Modal
            var mapModal = UIThemeHelper.CreatePanel("FastTravelModal", safeGo.transform, new Color(0.06f, 0.04f, 0.03f, 0.96f), panelAcc);
            SetRect(mapModal.rectTransform, 0.22f, 0.14f, 0.78f, 0.86f);
            hud.fastTravelModal = mapModal.gameObject;
            var mTitle = UIThemeHelper.CreateText("Title", mapModal.transform, "WASTELAND FAST TRAVEL", 28, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            SetRect(mTitle.rectTransform, 0.05f, 0.82f, 0.95f, 0.95f);

            hud.travelLandmarkButtons = new Button[worldMgr.landmarkNames.Length];
            var mapGrid = UIThemeHelper.CreateUIObject("MapButtons", mapModal.transform);
            SetRect(mapGrid.GetComponent<RectTransform>(), 0.06f, 0.18f, 0.94f, 0.80f);
            var glg = mapGrid.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(420f, 84f);
            glg.spacing = new Vector2(16f, 16f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            glg.childAlignment = TextAnchor.MiddleCenter;
            for (int li = 0; li < worldMgr.landmarkNames.Length; li++)
            {
                hud.travelLandmarkButtons[li] = UIThemeHelper.CreateButton("Travel_" + li, mapGrid.transform, worldMgr.landmarkNames[li], UIThemeHelper.AccentOrange, 20, btnPrimary);
            }
            hud.closeMapButton = UIThemeHelper.CreateButton("CloseMap", mapModal.transform, "CLOSE MAP", UIThemeHelper.MutedSlate, 20, btnSec);
            SetRect(hud.closeMapButton.GetComponent<RectTransform>(), 0.34f, 0.04f, 0.66f, 0.15f);

            hud.tournamentModal = BuildSharedTournamentModal(safeGo.transform);
            hud.storyModal = BuildSharedStoryModal(safeGo.transform);
            hud.blackMarketModal = BlackMarketUI.BuildModal(safeGo.transform, panelSp, panelAcc, btnPrimary, btnSec);
            hud.undergroundModal = UndergroundStadiumUI.BuildModal(safeGo.transform, panelSp, panelAcc, btnPrimary, btnSec);

            EditorSceneManager.SaveScene(scene, "Assets/Scenes/WastelandHub.unity");
        }

        private static void SetRect(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
