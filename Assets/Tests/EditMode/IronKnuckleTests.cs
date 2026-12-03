using System.IO;
using IronKnuckle.Combat;
using IronKnuckle.Core;
using IronKnuckle.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace IronKnuckle.Tests
{
    public class IronKnuckleTests
    {
        private GameDatabase LoadDb()
        {
            var db = Resources.Load<GameDatabase>("GameDatabase");
            Assert.IsNotNull(db, "Resources/GameDatabase.asset must exist");
            return db;
        }

        [Test]
        public void Database_Contains96CustomItemsWith4SubmeshMeshesAnd10Finishes()
        {
            var db = LoadDb();
            Assert.AreEqual(15, db.skeletons.Count, "Expected 15 Seri A robot skeleton frames");
            Assert.AreEqual(90, db.parts.Count, "Expected 90 modular Seri A robot parts (15 per slot)");
            Assert.GreaterOrEqual(db.skeletons.Count + db.parts.Count, 60, "Catalog must contain at least 60 robot/part products");
            Assert.AreEqual(15, db.presets.Count, "Expected 15 Seri A pre-made robot presets");
            Assert.AreEqual(10, db.abilities.Count, "Expected 10 combat abilities (6 active + 4 passive)");
            Assert.AreEqual(12, db.colorSchemes.Count, "Expected 12 color schemes");
            Assert.AreEqual(12, db.opponents.Count, "Expected 12 career opponents across 4 leagues");
            Assert.AreEqual(10, db.surfaceFinishTextures.Length, "Expected 10 surface finish albedo textures");
            Assert.AreEqual(10, db.surfaceFinishNormalMaps.Length, "Expected 10 surface finish normal maps");
            Assert.AreEqual(10, db.surfaceFinishMaskMaps.Length, "Expected 10 surface finish mask maps");

            Assert.IsNotNull(db.pelvisMesh);
            Assert.IsNotNull(db.shoulderPadMesh);
            Assert.IsNotNull(db.upperArmMesh);
            Assert.IsNotNull(db.robotBaseMaterial);
            Assert.IsNotNull(db.gunmetalBaseMaterial);
            Assert.IsNotNull(db.emissiveBaseMaterial);
            Assert.IsNotNull(db.trimBaseMaterial);
            Assert.IsNotNull(db.visorBaseMaterial);
            Assert.IsNotNull(db.armorNormalMap);

            foreach (var s in db.skeletons)
            {
                Assert.IsNotNull(s, "Skeleton entry null");
                Assert.IsNotNull(s.icon, $"Skeleton {s.id} missing visual thumbnail icon");
                Assert.IsNotNull(s.pelvisMesh, $"Skeleton {s.id} missing pelvisMesh");
                Assert.IsNotNull(s.shoulderMesh, $"Skeleton {s.id} missing shoulderMesh");
                Assert.IsNotNull(s.upperArmMesh, $"Skeleton {s.id} missing upperArmMesh");
                Assert.GreaterOrEqual(s.pelvisMesh.subMeshCount, 4, $"Skeleton {s.id} pelvis must have 4 submeshes");
                Assert.GreaterOrEqual(s.shoulderMesh.subMeshCount, 4, $"Skeleton {s.id} shoulder must have 4 submeshes");
                Assert.GreaterOrEqual(s.upperArmMesh.subMeshCount, 4, $"Skeleton {s.id} upperArm must have 4 submeshes");
                Assert.Greater(s.pelvisMesh.uv.Length, 0, $"Skeleton {s.id} pelvis missing UVs");
                Assert.Greater(s.pelvisMesh.normals.Length, 0, $"Skeleton {s.id} pelvis missing normals");
            }

            foreach (var p in db.parts)
            {
                Assert.IsNotNull(p, "Part entry null");
                Assert.IsNotNull(p.icon, $"Part {p.id} missing visual thumbnail icon");
                Assert.IsNotNull(p.mesh, $"Part {p.id} missing mesh");
                Assert.GreaterOrEqual(p.mesh.subMeshCount, 4, $"Part {p.id} must have 4 submeshes (Armor/Gunmetal/Emissive/Trim)");
                Assert.Greater(p.mesh.uv.Length, 0, $"Part {p.id} missing UVs");
                Assert.Greater(p.mesh.normals.Length, 0, $"Part {p.id} missing normals");
            }

            foreach (var preset in db.presets)
            {
                Assert.IsNotNull(db.GetSkeleton(preset.skeletonId), $"Preset {preset.id} invalid skeleton");
                Assert.IsNotNull(db.GetPart(preset.headPartId), $"Preset {preset.id} invalid head");
                Assert.IsNotNull(db.GetPart(preset.torsoPartId), $"Preset {preset.id} invalid torso");
                Assert.IsNotNull(db.GetPart(preset.leftArmPartId), $"Preset {preset.id} invalid leftArm");
                Assert.IsNotNull(db.GetPart(preset.rightArmPartId), $"Preset {preset.id} invalid rightArm");
                Assert.IsNotNull(db.GetPart(preset.legsPartId), $"Preset {preset.id} invalid legs");
                Assert.IsNotNull(db.GetPart(preset.corePartId), $"Preset {preset.id} invalid core");
                Assert.IsNotNull(db.GetColorScheme(preset.defaultColorSchemeId), $"Preset {preset.id} invalid color");
            }

            foreach (var opp in db.opponents)
            {
                Assert.IsNotNull(db.GetSkeleton(opp.skeletonId), $"Opp {opp.id} invalid skeleton");
                Assert.IsNotNull(db.GetPart(opp.headPartId), $"Opp {opp.id} invalid head");
                Assert.IsNotNull(db.GetPart(opp.torsoPartId), $"Opp {opp.id} invalid torso");
                Assert.IsNotNull(db.GetAbility(opp.specialAbilityId), $"Opp {opp.id} invalid special");
                Assert.IsNotNull(db.GetColorScheme(opp.colorSchemeId), $"Opp {opp.id} invalid color");
            }
        }

        [Test]
        public void CombatCalculator_ScalingParryDodgeCounterGuardBreakWork()
        {
            var atk = new RobotStats { maxHp = 200, attack = 50, speed = 25, defense = 20, stamina = 100, critChance = 0f, overdriveGain = 10 };
            var def = new RobotStats { maxHp = 200, attack = 40, speed = 20, defense = 25, stamina = 100, critChance = 0f, overdriveGain = 10 };

            var jab = CombatCalculator.ResolveHit(atk, def, PunchType.LeftJab, FighterState.Idle, false, false, 0, 100f, 0f, 0.99f);
            var upper = CombatCalculator.ResolveHit(atk, def, PunchType.Uppercut, FighterState.Idle, false, false, 0, 100f, 0f, 0.99f);
            Assert.Greater(upper.finalDamage, jab.finalDamage, "Uppercut must deal more damage than Jab");

            var dodged = CombatCalculator.ResolveHit(atk, def, PunchType.RightCross, FighterState.SlipLeft, false, false, 0, 100f, 0f, 0.99f);
            Assert.IsTrue(dodged.wasDodged);
            Assert.AreEqual(0f, dodged.finalDamage);

            var parried = CombatCalculator.ResolveHit(atk, def, PunchType.LeftHook, FighterState.Guarding, true, false, 0, 100f, 0f, 0.99f);
            Assert.IsTrue(parried.wasParried);
            Assert.AreEqual(0f, parried.finalDamage);

            var blocked = CombatCalculator.ResolveHit(atk, def, PunchType.RightCross, FighterState.Guarding, false, false, 0, 100f, 0f, 0.99f);
            Assert.IsTrue(blocked.wasBlocked);
            Assert.False(blocked.brokeGuard);
            Assert.Less(blocked.finalDamage, jab.finalDamage);

            var guardBreak = CombatCalculator.ResolveHit(atk, def, PunchType.Uppercut, FighterState.Guarding, false, false, 0, 15f, 0f, 0.99f);
            Assert.IsTrue(guardBreak.brokeGuard);

            var counter = CombatCalculator.ResolveHit(atk, def, PunchType.RightCross, FighterState.Idle, false, true, 0, 100f, 0.35f, 0.99f);
            var normal = CombatCalculator.ResolveHit(atk, def, PunchType.RightCross, FighterState.Idle, false, false, 0, 100f, 0f, 0.99f);
            Assert.IsTrue(counter.wasCounter);
            Assert.Greater(counter.finalDamage, normal.finalDamage * 1.8f);

            var sweetSpot = CombatCalculator.ResolveHit(atk, def, PunchType.RightCross, FighterState.Idle, false, false, 0, 100f, 0f, 0.99f, null, true);
            Assert.IsTrue(sweetSpot.wasSweetSpot, "Sweet-Spot flag must propagate");
            Assert.AreEqual(50f, sweetSpot.finalDamage, 1f, "Sweet-Spot strike must apply 1.18x before rounding (42.59 * 1.18 = 50)");
            Assert.Greater(sweetSpot.finalDamage, normal.finalDamage * 1.14f, "Sweet-Spot damage must visibly beat standard hit");

            var finisher = CombatCalculator.ResolveHit(atk, def, PunchType.Uppercut, FighterState.Idle, false, false, 2, 100f, 0f, 0.99f, null, false, 1.28f, "RISING THUNDER!");
            Assert.AreEqual("RISING THUNDER!", finisher.comboFinisherName);
            Assert.Greater(finisher.finalDamage, upper.finalDamage * 1.20f, "Named combo finisher must amplify impact damage");
        }

        [Test]
        public void ProgressionService_SetBonusesFinishesCustomLoadoutsAndSaveRoundTrip()
        {
            var db = LoadDb();
            var save = SaveSystem.CreateDefaultSave();
            save.scrapCredits = 3000;
            save.gearShards = 80;
            var svc = new ProgressionService(db, save);

            int basePower = svc.ComputePlayerTotalStats().ComputePowerRating();

            Assert.IsTrue(svc.TryBuyPart("head_a08", true));
            Assert.IsTrue(svc.TryBuyPart("torso_a08", true));
            Assert.IsTrue(svc.TryBuyPart("larm_a08", true));
            var counts = svc.ComputeBrandCounts(save.equippedHeadId, save.equippedTorsoId, save.equippedLeftArmId, save.equippedRightArmId, save.equippedLegsId, save.equippedCoreId);
            Assert.GreaterOrEqual(counts[RobotBrand.TitanForge], 3);
            Assert.Greater(svc.ComputePlayerTotalStats().ComputePowerRating(), basePower);

            Assert.IsTrue(svc.TryBuyFinish(1, true));
            Assert.AreEqual(1, save.equippedFinishIndex);

            Assert.IsTrue(svc.TryBuySkeleton("skel_a14", true));
            Assert.AreEqual("skel_a14", save.equippedSkeletonId);
            Assert.IsTrue(svc.TryUpgradeSkeleton("skel_a14"));
            Assert.AreEqual(2, save.GetPartLevel("skel_a14"));

            var rigGo = new GameObject("TestRigSkeleton");
            try
            {
                // Pre-create a stale Pelvis child (simulating serialized EditMode mesh in scene)
                var stale = new GameObject("Pelvis");
                stale.transform.SetParent(rigGo.transform, false);

                var builder = rigGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                builder.ApplyLoadout(db, "head_a01", "torso_a01", "larm_a01", "rarm_a01", "legs_a01", "core_a01", "color_wasteland_ochre", 0, "skel_a13");
                Assert.AreEqual(1, rigGo.transform.childCount, "RobotBuilder must never leave duplicate overlapping Pelvis skeletons");

                float agileScale = builder.BaseRigScale;
                builder.ApplyLoadout(db, "head_a14", "torso_a14", "larm_a14", "rarm_a14", "legs_a14", "core_a14", "color_gold", 9, "skel_a14");
                Assert.AreEqual(1, rigGo.transform.childCount);
                Assert.Greater(builder.BaseRigScale, agileScale, "A-14 Siege Colossus skeleton must scale larger than A-13 Cage Mask");
            }
            finally
            {
                Object.DestroyImmediate(rigGo);
            }

            svc.SaveCurrentToLoadoutSlot(1);
            Assert.IsTrue(svc.LoadFromLoadoutSlot(0));
            Assert.AreEqual("head_a01", save.equippedHeadId);
            Assert.IsTrue(svc.LoadFromLoadoutSlot(1));
            Assert.AreEqual("head_a08", save.equippedHeadId);
            Assert.AreEqual("skel_a14", save.equippedSkeletonId);

            GraphicsSettingsManager.ApplyPresetToData(save, 0);
            Assert.AreEqual(30, save.targetFps);
            Assert.IsFalse(save.bloomEnabled);

            string tempFile = Path.Combine(Application.temporaryCachePath, "test_ik_save_v3_seria.json");
            if (File.Exists(tempFile)) File.Delete(tempFile);
            SaveSystem.Save(save, tempFile);
            var reloaded = SaveSystem.Load(tempFile);
            Assert.AreEqual("head_a08", reloaded.equippedHeadId);
            Assert.AreEqual("skel_a14", reloaded.equippedSkeletonId);
            Assert.IsTrue(reloaded.ownedSkeletonIds.Contains("skel_a14"));
            Assert.AreEqual(1, reloaded.equippedFinishIndex);
            Assert.AreEqual(30, reloaded.targetFps);
            File.Delete(tempFile);

            // Test Pilot Rank XP, Salvage Crate Drop & 3-Slot Contracts Tier Progression
            var freshSave = SaveSystem.CreateDefaultSave();
            var pSvc = new ProgressionService(db, freshSave);
            int preOwned = freshSave.ownedPartIds.Count;
            var r1 = pSvc.RecordMatchResultDetailed(true, true, 3, db.opponents[1], 4, 3);
            Assert.Greater(r1.xpEarned, 0);
            Assert.Greater(freshSave.ownedPartIds.Count, preOwned, "KO victory must unlock an unowned Salvage Crate part");
            Assert.IsFalse(string.IsNullOrEmpty(r1.salvageHeadline));
            pSvc.RecordMatchResultDetailed(true, true, 3, db.opponents[2], 3, 2);
            pSvc.RecordMatchResultDetailed(true, true, 3, db.opponents[3], 3, 2);
            Assert.Greater(freshSave.pilotLevel, 1, "Accumulated XP must level up Pilot Rank");
            Assert.IsTrue(pSvc.CanClaimContract(0));
            Assert.IsTrue(pSvc.CanClaimContract(1));
            Assert.IsTrue(pSvc.CanClaimContract(2));
            Assert.IsTrue(pSvc.TryClaimContract(0));
            Assert.IsTrue(pSvc.TryClaimContract(1));
            Assert.IsTrue(pSvc.TryClaimContract(2));
            Assert.AreEqual(2, freshSave.contractTier, "Claiming all 3 Tier-1 contracts must advance to Tier 2");
        }

        [Test]
        public void Scenes_HaveValidCamerasVolumesLayoutsJoystickAndNewInputSystemUIModule()
        {
            string[] scenes =
            {
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/Garage.unity",
                "Assets/Scenes/Arena.unity"
            };

            foreach (var scenePath in scenes)
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                Assert.IsNotNull(Camera.main, $"MainCamera missing in {scenePath}");
                var es = Object.FindAnyObjectByType<EventSystem>();
                Assert.IsNotNull(es, $"EventSystem missing in {scenePath}");
                Assert.IsNotNull(es.GetComponent<InputSystemUIInputModule>(), $"InputSystemUIInputModule missing in {scenePath}");
                var vol = Object.FindAnyObjectByType<Volume>();
                Assert.IsNotNull(vol, $"URP Post-Processing Volume missing in {scenePath}");
                Assert.IsNotNull(vol.sharedProfile, $"VolumeProfile missing in {scenePath}");
            }

            // Verify MainMenu Championship League modal, Pilot Rank & 3 Contracts
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var mainMenu = Object.FindAnyObjectByType<IronKnuckle.UI.MainMenuUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(mainMenu);
            Assert.IsNotNull(mainMenu.pilotRankText, "MainMenuUI.pilotRankText must be wired");
            Assert.IsNotNull(mainMenu.contractButtons);
            Assert.AreEqual(3, mainMenu.contractButtons.Length, "MainMenuUI must have 3 Contract buttons");
            var league = Object.FindAnyObjectByType<IronKnuckle.UI.LeagueSelectUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(league);
            var cardsHlg = league.cardsContainer.GetComponent<HorizontalLayoutGroup>();
            Assert.IsNotNull(cardsHlg);
            Assert.IsTrue(cardsHlg.childControlWidth && cardsHlg.childControlHeight, "CardsRow must control child width and height");

            // Verify Garage 3D Icon Grid + Inspector + Vertical Catalog ScrollView
            EditorSceneManager.OpenScene("Assets/Scenes/Garage.unity", OpenSceneMode.Single);
            var garage = Object.FindAnyObjectByType<IronKnuckle.UI.GarageUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(garage);
            Assert.IsNotNull(garage.hpStatBar, "GarageUI visual HP stat bar must be wired");
            Assert.IsNotNull(garage.atkStatBar, "GarageUI visual ATK stat bar must be wired");
            Assert.IsNotNull(garage.gridScrollRect, "GarageUI.gridScrollRect must be wired");
            Assert.IsNotNull(garage.gridContainer, "GarageUI.gridContainer must be wired");
            Assert.IsNotNull(garage.inspectorBar, "GarageUI.inspectorBar must be wired");
            var gridLayout = garage.gridContainer.GetComponent<GridLayoutGroup>();
            Assert.IsNotNull(gridLayout);
            Assert.AreEqual(3, gridLayout.constraintCount, "Garage visual icon grid must use 3 columns");
            Assert.IsNotNull(garage.catalogScrollRect, "GarageUI.catalogScrollRect must be wired");
            var catalogVlg = garage.catalogScrollRect.transform.parent.GetComponent<VerticalLayoutGroup>();
            Assert.IsTrue(catalogVlg.childControlHeight, "CatalogPanel VLG must have childControlHeight=true so ScrollView expands");
            var contentVlg = garage.listContainer.GetComponent<VerticalLayoutGroup>();
            Assert.IsTrue(contentVlg.childControlHeight, "Garage Content VLG must have childControlHeight=true");

            // Verify Arena ergonomics: MoveJoystick dedicated on left, SLIP L / GUARD / SLIP R on right
            EditorSceneManager.OpenScene("Assets/Scenes/Arena.unity", OpenSceneMode.Single);
            var pInput = Object.FindAnyObjectByType<PlayerInputController>();
            Assert.IsNotNull(pInput);
            Assert.IsNotNull(pInput.movementJoystick, "Arena PlayerInputController must have VirtualJoystick wired");
            Assert.LessOrEqual(pInput.movementJoystick.GetComponent<RectTransform>().anchorMax.x, 0.30f, "Joystick must remain on left side");
            var hud = Object.FindAnyObjectByType<IronKnuckle.UI.FightHUD>(FindObjectsInactive.Include);
            Assert.IsNotNull(hud);
            Assert.IsNotNull(hud.slipLeftButton);
            Assert.IsNotNull(hud.guardHoldTrigger);
            Assert.IsNotNull(hud.slipRightButton);
            var combatCluster = hud.slipLeftButton.transform.parent.GetComponent<RectTransform>();
            Assert.GreaterOrEqual(combatCluster.anchorMin.x, 0.45f, "Defense/Offense controls must be grouped on the right half so left thumb is free");
            Assert.IsNotNull(hud.dangerVignette, "Low-HP danger vignette must be wired");
            Assert.IsNotNull(hud.rangeBadgeText, "Live Sweet-Spot range indicator must be wired");
            Assert.IsNotNull(hud.crowdHypeFill, "Crowd Hype meter must be wired");
            Assert.IsNotNull(hud.cornermanPanel, "Between-round Cornerman Pit-Stop panel must be wired");
            Assert.IsNotNull(hud.cornerRepairButton);
            Assert.IsNotNull(hud.cornerOverclockButton);
            Assert.IsNotNull(hud.cornerTuneButton);
            Assert.IsNotNull(hud.resultStatsText, "Post-match Fight Scorecard text must be wired");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ui_panel_accent.png"), "Chamfered accent panel sprite missing");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ui_joystick_ring.png"), "Tactical joystick reticle sprite missing");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/arena_billboard.png"), "Arena jumbotron texture missing");
        }

        [Test]
        public void FighterController_RingMovementReachAndCombatStateMachineWork()
        {
            var db = LoadDb();
            var pGo = new GameObject("TestPlayer");
            var oGo = new GameObject("TestOpponent");
            try
            {
                pGo.transform.position = new Vector3(0f, 0f, -0.9f);
                oGo.transform.position = new Vector3(0f, 0f, 0.9f);

                var pBuilder = pGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                pBuilder.ApplyLoadout(db, "head_a01", "torso_a01", "larm_a01", "rarm_a01", "legs_a01", "core_a01", "color_wasteland_ochre");
                pGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var pCtrl = pGo.AddComponent<FighterController>();

                var oBuilder = oGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                oBuilder.ApplyLoadout(db, "head_a06", "torso_a06", "larm_a06", "rarm_a06", "legs_a06", "core_a06", "color_crimson", 0, "skel_a06");
                oGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var oCtrl = oGo.AddComponent<FighterController>();

                var stats = new RobotStats { maxHp = 200, attack = 40, speed = 25, defense = 10, stamina = 100, critChance = 0f, overdriveGain = 10 };
                var pVis = pGo.GetComponent<IronKnuckle.Robot.RobotVisualController>();
                pVis.Initialize(true);
                typeof(IronKnuckle.Robot.RobotVisualController)
                    .GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(pVis, null);
                float lGloveZ = pGo.transform.InverseTransformPoint(pBuilder.LeftGloveTip.position).z;
                float lShoulderZ = pGo.transform.InverseTransformPoint(pBuilder.LeftShoulderPivot.position).z;
                float rGloveZ = pGo.transform.InverseTransformPoint(pBuilder.RightGloveTip.position).z;
                float rShoulderZ = pGo.transform.InverseTransformPoint(pBuilder.RightShoulderPivot.position).z;
                Assert.Greater(lGloveZ, lShoulderZ, "Left forearm/glove must point forward of shoulder, not fold backward into shoulder");
                Assert.Greater(rGloveZ, rShoulderZ, "Right forearm/glove must point forward of shoulder, not fold backward into shoulder");

                pCtrl.InitializeFighter("P1", true, stats, null, null, null);
                oCtrl.InitializeFighter("CPU", false, stats, null, null, null);
                pCtrl.Opponent = oCtrl;
                oCtrl.Opponent = pCtrl;

                // Test strafe movement around opponent + separation/ring bounds
                Vector3 startPos = pGo.transform.position;
                pCtrl.MoveInput = new Vector2(1f, 0f);
                for (int i = 0; i < 15; i++)
                {
                    pCtrl.TickCombat(0.02f);
                    oCtrl.TickCombat(0.02f);
                }
                Assert.Greater(Vector3.Distance(startPos, pGo.transform.position), 0.25f, "Fighter must move freely around the ring");
                pCtrl.MoveInput = Vector2.zero;
                pCtrl.TickCombat(0.02f);
                Assert.Greater(pCtrl.CurrentMoveSpeedNormalized, 0.05f, "Heavy mech must carry brief momentum/deceleration inertia after input release");

                // Test Sparring AI gives breathing space and moves slower than player
                var sparAiGo = new GameObject("TestSparAI");
                try
                {
                    var sparAi = sparAiGo.AddComponent<EnemyAIController>();
                    sparAi.aiFighter = oCtrl;
                    sparAi.Configure(AIStyle.OutBoxer, 0.25f, true);
                    Assert.Less(oCtrl.MovementSpeedMultiplier, 0.80f, "Sparring bot must move noticeably slower than player so spacing is easy");
                }
                finally
                {
                    Object.DestroyImmediate(sparAiGo);
                }

                // Test punch lands when in range
                Assert.IsTrue(pCtrl.TryStartPunch(PunchType.RightCross, 0.1f));
                Assert.AreEqual(FighterState.Windup, pCtrl.State);
                for (int i = 0; i < 30; i++)
                {
                    pCtrl.TickCombat(0.02f);
                    oCtrl.TickCombat(0.02f);
                }
                Assert.Less(oCtrl.CurrentHp, oCtrl.MaxHp, "Opponent should take damage when in punch range");
                Assert.Greater(pCtrl.Overdrive, 0f, "Player should gain Overdrive after landing punch");
                Assert.AreEqual(FighterState.Idle, pCtrl.State);

                // Test punch whiffs when out of range (> 3.2m away)
                float hpBeforeOut = oCtrl.CurrentHp;
                pGo.transform.position = new Vector3(0f, 0f, -2.5f);
                oGo.transform.position = new Vector3(0f, 0f, 1.5f);
                Assert.IsTrue(pCtrl.TryStartPunch(PunchType.LeftJab, 0.1f));
                for (int i = 0; i < 30; i++)
                {
                    pCtrl.TickCombat(0.02f);
                    oCtrl.TickCombat(0.02f);
                }
                Assert.AreEqual(hpBeforeOut, oCtrl.CurrentHp, 0.001f, "Out-of-range punch must miss cleanly");

                // Test Input Buffer chains queued Cross cleanly after Jab finishes
                pGo.transform.position = new Vector3(0f, 0f, -0.9f);
                oGo.transform.position = new Vector3(0f, 0f, 0.9f);
                pCtrl.ResetForNewRound(true);
                Assert.IsTrue(pCtrl.RequestPunch(PunchType.LeftJab));
                pCtrl.TickCombat(0.08f);
                Assert.IsTrue(pCtrl.RequestPunch(PunchType.RightCross), "Buffering a follow-up punch during Windup must succeed");
                for (int i = 0; i < 30; i++) { pCtrl.TickCombat(0.02f); oCtrl.TickCombat(0.02f); }
                Assert.AreEqual(PunchType.RightCross, pCtrl.ActivePunch, "Buffered RightCross must execute automatically on combo window");

                // Test Cornerman Round Tactic heal & Overdrive grant
                float damagedHp = oCtrl.CurrentHp;
                oCtrl.ApplyRoundTactic(0.28f, 45f, 1.15f, 6f);
                Assert.Greater(oCtrl.CurrentHp, damagedHp, "Cornerman Repair must restore HP");
                Assert.GreaterOrEqual(oCtrl.Overdrive, 45f, "Cornerman Overclock must grant Overdrive");

                // Test Mad Max Free-Roam RingBoundary, Dash i-frames, Wall-Slam & Charged Heavy Armor Break
                Assert.AreEqual(6.0f, FighterController.RingBoundary, 0.01f, "RingBoundary must expand to 6.0m (12x12m cage)");
                oCtrl.ResetForNewRound(true);
                pCtrl.ResetForNewRound(true);
                Assert.IsTrue(pCtrl.TryDash(Vector2.right));
                Assert.IsTrue(pCtrl.IsDashInvulnerable, "Active Hydraulic Dash must grant brief invulnerability frames");
                for (int i = 0; i < 20; i++) { pCtrl.TickCombat(0.02f); oCtrl.TickCombat(0.02f); }

                oGo.transform.position = new Vector3(FighterController.RingBoundary - 0.1f, 0f, 0f);
                float preWallHp = oCtrl.CurrentHp;
                oCtrl.ApplyKnockback(Vector3.right, 1.5f, true);
                Assert.Less(oCtrl.CurrentHp, preWallHp, "Wall-Slam against cage must deal bonus impact damage");
                Assert.AreEqual(FighterState.Stunned, oCtrl.State, "Wall-Slam must briefly stun opponent");

                oCtrl.ResetForNewRound(true);
                pGo.transform.position = new Vector3(0f, 0f, -0.8f);
                oGo.transform.position = new Vector3(0f, 0f, 0.8f);
                Assert.IsTrue(pCtrl.RequestPunch(PunchType.RightHook, 1.45f));
                for (int i = 0; i < 40; i++) { pCtrl.TickCombat(0.02f); oCtrl.TickCombat(0.02f); }
                Assert.Less(oCtrl.HeadArmor, 100f, "Landed Hook must wear opponent localized HeadArmor");
            }
            finally
            {
                Object.DestroyImmediate(pGo);
                Object.DestroyImmediate(oGo);
            }
        }

        [Test]
        public void WastelandOpenWorld_Story_Tournaments_Drops_And_ScenesWork()
        {
            var db = LoadDb();
            Assert.IsNotNull(db.tournaments);
            Assert.AreEqual(6, db.tournaments.Count, "Database must hold all 6 Wasteland tournaments + Endless Pit");
            Assert.AreEqual(15, StoryCampaignCatalog.GetAllQuests().Count, "Story campaign must contain 5 chapters / 15 quests");

            foreach (string portrait in new[] { "npc_vex.png", "npc_crankjaw.png", "npc_valkyrie.png", "npc_krom.png" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Portraits/" + portrait), portrait + " missing");
            foreach (string floor in new[] { "arena_rustpit_floor.png", "arena_refinery_floor.png", "arena_canyon_floor.png", "arena_citadel_floor.png" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + floor), floor + " missing");

            var save = SaveSystem.CreateDefaultSave();
            var prog = new ProgressionService(db, save);
            var tourn = new TournamentService(db, save);
            var story = new StoryService(db, save, prog);

            // Chapter 1 Q1: Talk to Vex
            var q0 = story.GetCurrentQuest();
            Assert.IsNotNull(q0);
            Assert.IsFalse(story.IsCurrentQuestReadyToClaim());
            story.NotifyNpcTalked("npc_vex");
            Assert.IsTrue(story.IsCurrentQuestReadyToClaim());
            Assert.IsTrue(story.TryClaimCurrentQuest(out _));
            Assert.AreEqual(1, save.currentStoryQuestIndex);

            // Loot salvage crate
            Assert.IsTrue(story.TryLootCrate("crate_test_1", out _));
            Assert.AreEqual(1, save.totalCratesLooted);

            // Salvage non-starter owned part
            string nonStarterPart = null;
            foreach (var p in db.parts)
            {
                if (p != null && p.buyCostScrap > 0 && p.slot == PartSlot.Core)
                {
                    nonStarterPart = p.id;
                    break;
                }
            }
            Assert.IsNotNull(nonStarterPart);
            save.ownedPartIds.Add(nonStarterPart);
            int preScrap = save.scrapCredits;
            Assert.IsTrue(prog.TrySalvagePart(nonStarterPart, out int gainS, out int gainG));
            Assert.Greater(gainS, 0);
            Assert.Greater(save.scrapCredits, preScrap);

            // Tournament bracket + part drop
            save.scrapCredits = 500;
            Assert.IsTrue(tourn.TryEnterTournament("tourn_rustpit_cup"));
            int totalRounds = tourn.GetTotalRounds(db.GetTournament("tourn_rustpit_cup"));
            bool completed = false;
            int partsBefore = save.ownedPartIds.Count;
            for (int r = 0; r < totalRounds; r++)
            {
                tourn.RecordTournamentMatchOutcome(true, out _, out _, out _, out completed);
            }
            Assert.IsTrue(completed, "Winning all bracket rounds must complete tournament");
            Assert.Greater(save.ownedPartIds.Count, partsBefore, "Winning a tournament must award part drops");

            // Scenes: MainMenu modals & real Bundle ShowcaseRobot, WastelandHub 3D world, Arena stage themes & HUD buttons
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var mm = Object.FindAnyObjectByType<IronKnuckle.UI.MainMenuUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(mm.wastelandHubButton);
            Assert.IsNotNull(mm.tournamentsButton);
            Assert.IsNotNull(mm.storyButton);
            Assert.IsNotNull(mm.tournamentModal);
            Assert.IsNotNull(mm.storyModal);
            Assert.IsNotNull(mm.showcaseRobot, "MainMenu ShowcaseRobot must be wired");
            Assert.IsNull(mm.showcaseRobot.GetComponentInChildren<SkinnedMeshRenderer>(), "ShowcaseRobot must not use old Sci-Fi Robots Bundle SkinnedMeshRenderer");
            Assert.GreaterOrEqual(mm.showcaseRobot.GetComponentsInChildren<MeshRenderer>(true).Length, 10, "ShowcaseRobot must use modular Seri A MeshRenderers");
            var tt = mm.showcaseRobot.GetComponent<IronKnuckle.Robot.GarageTurntableController>();
            Assert.IsNotNull(tt);
            Assert.AreEqual(mm.showcaseRobot.transform, tt.targetRoot);
            Assert.Greater(Vector3.Dot(mm.showcaseRobot.transform.forward, (Camera.main.transform.position - mm.showcaseRobot.transform.position).normalized), 0.3f, "ShowcaseRobot must face MainMenu camera");

            // Verify all 15 stock Seri A builds AND 4 cross-model Franken-bots assemble grounded with 4 submeshes & forward boxing guard
            db = LoadDb();
            var robotChecks = new System.Collections.Generic.List<(string label, string skel, string head, string torso, string larm, string rarm, string legs, string core)>();
            for (int i = 1; i <= 15; i++)
            {
                string sl = $"a{i:00}";
                robotChecks.Add(($"stock_{sl}", $"skel_{sl}", $"head_{sl}", $"torso_{sl}", $"larm_{sl}", $"rarm_{sl}", $"legs_{sl}", $"core_{sl}"));
            }
            robotChecks.Add(("mix_hook_oil",  "skel_a01", "head_a13", "torso_a12", "larm_a06", "rarm_a14", "legs_a11", "core_a09"));
            robotChecks.Add(("mix_chisel_rad","skel_a07", "head_a10", "torso_a02", "larm_a01", "rarm_a06", "legs_a04", "core_a02"));
            robotChecks.Add(("mix_goggle_cage","skel_a13","head_a15", "torso_a04", "larm_a10", "rarm_a12", "legs_a08", "core_a07"));
            robotChecks.Add(("mix_siege_volt", "skel_a14", "head_a08", "torso_a09", "larm_a14", "rarm_a15", "legs_a01", "core_a15"));

            var lateUpdateMethod = typeof(IronKnuckle.Robot.RobotVisualController)
                .GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            foreach (var cfg in robotChecks)
            {
                var rGo = new GameObject("SeriACheck_" + cfg.label);
                try
                {
                    var rb = rGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                    var rv = rGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                    rb.ApplyLoadout(db, cfg.head, cfg.torso, cfg.larm, cfg.rarm, cfg.legs, cfg.core, "color_wasteland_ochre", 0, cfg.skel);
                    rv.Initialize(true);
                    lateUpdateMethod.Invoke(rv, null);

                    var mfs = rGo.GetComponentsInChildren<MeshFilter>(true);
                    Assert.GreaterOrEqual(mfs.Length, 11, $"{cfg.label} must contain all modular skeleton & part MeshFilters");
                    float minY = float.MaxValue;
                    float maxY = float.MinValue;
                    foreach (var mf in mfs)
                    {
                        Assert.IsNotNull(mf.sharedMesh, $"{cfg.label} has null mesh on {mf.name}");
                        Assert.GreaterOrEqual(mf.sharedMesh.subMeshCount, 4, $"{cfg.label}/{mf.name} must have 4 submeshes");
                        Bounds b = mf.sharedMesh.bounds;
                        Vector3 ext = b.extents;
                        Vector3 cen = b.center;
                        for (int cx = -1; cx <= 1; cx += 2)
                            for (int cy = -1; cy <= 1; cy += 2)
                                for (int cz = -1; cz <= 1; cz += 2)
                                {
                                    Vector3 wp = mf.transform.TransformPoint(cen + new Vector3(cx * ext.x, cy * ext.y, cz * ext.z));
                                    if (wp.y < minY) minY = wp.y;
                                    if (wp.y > maxY) maxY = wp.y;
                                }
                    }
                    float totalH = maxY - minY;
                    Assert.GreaterOrEqual(minY, -0.18f, $"{cfg.label} sinks below ground (minY={minY:F2})");
                    Assert.LessOrEqual(minY, 0.18f, $"{cfg.label} floats above ground (minY={minY:F2})");
                    Assert.GreaterOrEqual(totalH, 1.70f, $"{cfg.label} height too short ({totalH:F2})");
                    Assert.LessOrEqual(totalH, 2.75f, $"{cfg.label} height too tall ({totalH:F2})");

                    float lgZ = rGo.transform.InverseTransformPoint(rb.LeftGloveTip.position).z;
                    float lsZ = rGo.transform.InverseTransformPoint(rb.LeftShoulderPivot.position).z;
                    float rgZ = rGo.transform.InverseTransformPoint(rb.RightGloveTip.position).z;
                    float rsZ = rGo.transform.InverseTransformPoint(rb.RightShoulderPivot.position).z;
                    Assert.Greater(lgZ, lsZ, $"{cfg.label} LeftGloveTip must extend forward of shoulder in boxing guard");
                    Assert.Greater(rgZ, rsZ, $"{cfg.label} RightGloveTip must extend forward of shoulder in boxing guard");
                }
                finally
                {
                    Object.DestroyImmediate(rGo);
                }
            }

            EditorSceneManager.OpenScene("Assets/Scenes/WastelandHub.unity", OpenSceneMode.Single);
            Assert.IsNotNull(Camera.main);
            var worldMgr = Object.FindAnyObjectByType<IronKnuckle.World.WastelandWorldManager>();
            Assert.IsNotNull(worldMgr);
            Assert.GreaterOrEqual(Object.FindObjectsByType<IronKnuckle.World.WastelandInteractable>(FindObjectsSortMode.None).Length, 10);

            EditorSceneManager.OpenScene("Assets/Scenes/Arena.unity", OpenSceneMode.Single);
            var stage = Object.FindAnyObjectByType<ArenaStageController>();
            Assert.IsNotNull(stage);
            Assert.AreEqual(4, stage.themeFloorMaterials.Length);
            var hud = Object.FindAnyObjectByType<IronKnuckle.UI.FightHUD>(FindObjectsInactive.Include);
            Assert.IsNotNull(hud.dashButton);
            Assert.IsNotNull(hud.lockOnButton);
            Assert.IsNotNull(hud.armorIntegrityText);
        }

        [Test]
        public void Overhaul_KnockbackVelocity_PullHook_DirectionalSlip_AntiSpam_Work()
        {
            var db = LoadDb();
            var pGo = new GameObject("OverhaulPlayer");
            var oGo = new GameObject("OverhaulOpp");
            try
            {
                pGo.transform.position = new Vector3(0f, 0f, -1.0f);
                oGo.transform.position = new Vector3(0f, 0f, 1.1f);

                pGo.AddComponent<IronKnuckle.Robot.RobotBuilder>().ApplyLoadout(db, "head_a06", "torso_a06", "larm_a06", "rarm_a06", "legs_a06", "core_a06", "color_wasteland_ochre", 0, "skel_a06");
                pGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var pCtrl = pGo.AddComponent<FighterController>();

                oGo.AddComponent<IronKnuckle.Robot.RobotBuilder>().ApplyLoadout(db, "head_a01", "torso_a01", "larm_a01", "rarm_a01", "legs_a01", "core_a01", "color_wasteland_ochre", 0, "skel_a01");
                oGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var oCtrl = oGo.AddComponent<FighterController>();

                var stats = new RobotStats { maxHp = 320, attack = 42, speed = 25, defense = 18, stamina = 160, critChance = 0f, overdriveGain = 14 };
                pCtrl.InitializeFighter("HOOK_BOT", true, stats, null, null, null);
                oCtrl.InitializeFighter("DUMMY", false, stats, null, null, null);
                pCtrl.Opponent = oCtrl;
                oCtrl.Opponent = pCtrl;

                // 1. Positive Knockback creates smooth velocity slide over ticks (not instant teleport)
                oCtrl.ApplyKnockback(Vector3.forward, 1.4f, false);
                float immediateZ = oGo.transform.position.z;
                for (int i = 0; i < 8; i++)
                {
                    pCtrl.TickCombat(0.02f);
                    oCtrl.TickCombat(0.02f);
                }
                Assert.Greater(oGo.transform.position.z, immediateZ + 0.10f, "Positive knockback must carry continuous stagger velocity across frames");

                // 2. Seri-06 Meathook Yank (sig_a06_meathook_yank) pulls opponent CLOSER and stuns
                pCtrl.ResetForNewRound(true);
                oCtrl.ResetForNewRound(true);
                pGo.transform.position = new Vector3(0f, 0f, -1.4f);
                oGo.transform.position = new Vector3(0f, 0f, 1.5f); // 2.9m distance within 3.25m hook reach
                float distBefore = pCtrl.DistanceToOpponent;
                var hookSig = SeriASignatureCatalog.GetById("sig_a06_meathook_yank");
                Assert.IsNotNull(hookSig);
                pCtrl.ConfigurePartSignatureAndSkills(hookSig, CombatSkillModifiers.Identity);
                pCtrl.AddOverdrive(50f);
                Assert.IsTrue(pCtrl.TryUsePartSignature(), "Meathook Yank should fire when Overdrive & equipped signature are ready");
                for (int i = 0; i < 32; i++)
                {
                    pCtrl.TickCombat(0.02f);
                    oCtrl.TickCombat(0.02f);
                }
                Assert.Less(pCtrl.DistanceToOpponent, distBefore - 0.35f, "Meathook Yank must drag the struck opponent noticeably closer");

                // 3. Directional Slip Rule: LeftHook dodged by SlipRight, grazed by SlipLeft
                var hookRightSlip = CombatCalculator.ResolveHit(stats, stats, PunchType.LeftHook, FighterState.SlipRight, false, false, 0, 100f, 0f, 0.99f);
                Assert.IsTrue(hookRightSlip.wasDodged, "LeftHook must be cleanly slipped by SlipRight");
                var hookLeftSlip = CombatCalculator.ResolveHit(stats, stats, PunchType.LeftHook, FighterState.SlipLeft, false, false, 0, 100f, 0f, 0.99f);
                Assert.IsFalse(hookLeftSlip.wasDodged, "Slipping INTO LeftHook (SlipLeft) must not dodge");
                Assert.IsTrue(hookLeftSlip.wasWrongSlipGraze, "Wrong-direction slip vs Hook must flag graze punishment");
                Assert.Greater(hookLeftSlip.finalDamage, 0f);

                // 4. Anti-spam fatigue escalates beyond 3 rapid punches
                pCtrl.ResetForNewRound(true);
                for (int c = 0; c < 4; c++)
                {
                    pCtrl.TryStartPunch(PunchType.LeftJab, 0.05f);
                    for (int t = 0; t < 18; t++) { pCtrl.TickCombat(0.02f); oCtrl.TickCombat(0.02f); }
                }
                Assert.Greater(pCtrl.AntiSpamHeat, 0f, "Chaining 4+ rapid punches must trigger AntiSpamHeat");
            }
            finally
            {
                Object.DestroyImmediate(pGo);
                Object.DestroyImmediate(oGo);
            }
        }

        [Test]
        public void Overhaul_SkillTree_And_PartSignatures_XpAndScrapUnlock_Work()
        {
            var db = LoadDb();
            Assert.AreEqual(15, SkillTreeCatalog.All.Count, "SkillTreeCatalog must contain 15 skills across 3 branches");
            Assert.AreEqual(15, SeriASignatureCatalog.All.Count, "SeriASignatureCatalog must map all 15 Seri A models");
            foreach (var sig in SeriASignatureCatalog.All)
            {
                Assert.IsNotNull(db.GetPart(sig.requiredPartId), $"Signature {sig.id} references missing part {sig.requiredPartId}");
            }

            var save = SaveSystem.CreateDefaultSave();
            save.scrapCredits = 1000;
            var svc = new ProgressionService(db, save);

            // Unlock Tier 1 Skill with starting 1 SP
            Assert.GreaterOrEqual(svc.GetAvailableSkillPoints(), 1);
            Assert.IsTrue(svc.TryUnlockSkill("skill_demo_pistons", false));
            Assert.IsTrue(svc.IsSkillUnlocked("skill_demo_pistons"));
            Assert.Greater(svc.ComputeCombatSkillModifiers().damageMult, 1.05f);

            // Unlock a06 Meathook Yank via Scrap Credits, equip rarm_a06, and verify signature resolves cleanly
            Assert.IsTrue(svc.TryUnlockSignature("sig_a06_meathook_yank", true));
            save.ownedPartIds.Add("rarm_a06");
            Assert.IsTrue(svc.TryEquipPart("rarm_a06"));
            var activeSig = svc.GetActiveEquippedSignature();
            Assert.IsNotNull(activeSig);
            Assert.AreEqual("sig_a06_meathook_yank", activeSig.id);

            string tempFile = Path.Combine(Application.temporaryCachePath, "test_ik_skilltree_overhaul.json");
            if (File.Exists(tempFile)) File.Delete(tempFile);
            SaveSystem.Save(save, tempFile);
            var reloaded = SaveSystem.Load(tempFile);
            Assert.IsTrue(reloaded.unlockedSkillIds.Contains("skill_demo_pistons"));
            Assert.IsTrue(reloaded.unlockedSignatureIds.Contains("sig_a06_meathook_yank"));
            File.Delete(tempFile);
        }

        [Test]
        public void Overhaul_ArenaSpectators_IndustrialHUD_And_OptimizedMeshBudgets_Work()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var mm = Object.FindAnyObjectByType<IronKnuckle.UI.MainMenuUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(mm.skillTreeModal, "MainMenuUI.skillTreeModal must be wired");

            EditorSceneManager.OpenScene("Assets/Scenes/Garage.unity", OpenSceneMode.Single);
            var gar = Object.FindAnyObjectByType<IronKnuckle.UI.GarageUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(gar.skillTreeModal, "GarageUI.skillTreeModal must be wired");

            EditorSceneManager.OpenScene("Assets/Scenes/Arena.unity", OpenSceneMode.Single);
            var crowd = Object.FindAnyObjectByType<ArenaCrowdController>();
            Assert.IsNotNull(crowd, "Arena.unity must include ArenaCrowdController");
            Assert.GreaterOrEqual(crowd.spectatorBodies.Length, 40, "Arena must render at least 40 animated spectators");
            var hud = Object.FindAnyObjectByType<IronKnuckle.UI.FightHUD>(FindObjectsInactive.Include);
            Assert.IsNotNull(hud.partSignatureButton, "FightHUD.partSignatureButton must be wired");
            var pInput = Object.FindAnyObjectByType<PlayerInputController>();
            Assert.IsNotNull(pInput.movementJoystick.directionGlow, "VirtualJoystick.directionGlow must be wired");

            foreach (string sp in new[] { "ui_btn_combat_round.png", "ui_joystick_glow.png", "ui_icon_partskill.png", "ui_icon_jab.png", "ui_icon_guard.png" })
            {
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/" + sp), sp + " must exist as a Sprite");
            }

            // Reload GameDatabase after scene opens & verify optimized Seri A triangle budgets
            var db = LoadDb();
            for (int i = 1; i <= 15; i++)
            {
                string sl = $"a{i:00}";
                var rGo = new GameObject("BudgetCheck_" + sl);
                try
                {
                    var rb = rGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                    rb.ApplyLoadout(db, $"head_{sl}", $"torso_{sl}", $"larm_{sl}", $"rarm_{sl}", $"legs_{sl}", $"core_{sl}", "color_wasteland_ochre", 0, $"skel_{sl}");
                    int totalTris = 0;
                    foreach (var mf in rGo.GetComponentsInChildren<MeshFilter>(true))
                    {
                        Assert.IsNotNull(mf.sharedMesh);
                        Assert.GreaterOrEqual(mf.sharedMesh.subMeshCount, 4, $"{sl}/{mf.name} dropped below 4 submeshes after optimization");
                        totalTris += mf.sharedMesh.triangles.Length / 3;
                    }
                    Assert.LessOrEqual(totalTris, 16000, $"Assembled Seri A {sl} exceeded 16k tri optimization budget ({totalTris} tris)");
                }
                finally
                {
                    Object.DestroyImmediate(rGo);
                }
            }
        }
    }
}
