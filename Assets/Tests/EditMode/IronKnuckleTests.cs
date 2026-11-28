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
            Assert.AreEqual(12, db.skeletons.Count, "Expected 12 robot skeleton frames");
            Assert.AreEqual(84, db.parts.Count, "Expected 84 modular robot parts (14 per slot)");
            Assert.GreaterOrEqual(db.skeletons.Count + db.parts.Count, 60, "Catalog must contain at least 60 robot/part products");
            Assert.AreEqual(8, db.presets.Count, "Expected 8 pre-made robot presets");
            Assert.AreEqual(10, db.abilities.Count, "Expected 10 combat abilities (6 active + 4 passive)");
            Assert.AreEqual(12, db.colorSchemes.Count, "Expected 12 color schemes");
            Assert.AreEqual(12, db.opponents.Count, "Expected 12 career opponents across 4 leagues");
            Assert.AreEqual(10, db.surfaceFinishTextures.Length, "Expected 10 surface finish albedo textures");
            Assert.AreEqual(10, db.surfaceFinishNormalMaps.Length, "Expected 10 surface finish normal maps");
            Assert.AreEqual(10, db.surfaceFinishMaskMaps.Length, "Expected 10 surface finish mask maps");

            Assert.IsNotNull(db.visorScreenMesh);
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

            Assert.IsTrue(svc.TryBuyPart("head_horned", true));
            Assert.IsTrue(svc.TryBuyPart("torso_anvil", true));
            Assert.IsTrue(svc.TryBuyPart("larm_piledriver", true));
            var counts = svc.ComputeBrandCounts(save.equippedHeadId, save.equippedTorsoId, save.equippedLeftArmId, save.equippedRightArmId, save.equippedLegsId, save.equippedCoreId);
            Assert.GreaterOrEqual(counts[RobotBrand.TitanForge], 3);
            Assert.Greater(svc.ComputePlayerTotalStats().ComputePowerRating(), basePower);

            Assert.IsTrue(svc.TryBuyFinish(1, true));
            Assert.AreEqual(1, save.equippedFinishIndex);

            Assert.IsTrue(svc.TryBuySkeleton("skel_dreadnought", true));
            Assert.AreEqual("skel_dreadnought", save.equippedSkeletonId);
            Assert.IsTrue(svc.TryUpgradeSkeleton("skel_dreadnought"));
            Assert.AreEqual(2, save.GetPartLevel("skel_dreadnought"));

            var rigGo = new GameObject("TestRigSkeleton");
            try
            {
                // Pre-create a stale Pelvis child (simulating serialized EditMode mesh in scene)
                var stale = new GameObject("Pelvis");
                stale.transform.SetParent(rigGo.transform, false);

                var builder = rigGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                builder.ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_cobalt", 0, "skel_mantis");
                Assert.AreEqual(1, rigGo.transform.childCount, "RobotBuilder must never leave duplicate overlapping Pelvis skeletons");

                float mantisScale = builder.BaseRigScale;
                float mantisShoulderX = Mathf.Abs(builder.RightShoulderPivot.localPosition.x);
                builder.ApplyLoadout(db, "head_overlord", "torso_vault", "larm_titan", "rarm_titan", "legs_sumo", "core_pods", "color_gold", 9, "skel_dreadnought");
                Assert.AreEqual(1, rigGo.transform.childCount);
                Assert.Greater(builder.BaseRigScale, mantisScale, "Dreadnought skeleton must scale larger than Mantis");
                Assert.Greater(Mathf.Abs(builder.RightShoulderPivot.localPosition.x), mantisShoulderX, "Dreadnought shoulder span must widen");
            }
            finally
            {
                Object.DestroyImmediate(rigGo);
            }

            svc.SaveCurrentToLoadoutSlot(1);
            Assert.IsTrue(svc.LoadFromLoadoutSlot(0));
            Assert.AreEqual("head_classic", save.equippedHeadId);
            Assert.IsTrue(svc.LoadFromLoadoutSlot(1));
            Assert.AreEqual("head_horned", save.equippedHeadId);
            Assert.AreEqual("skel_dreadnought", save.equippedSkeletonId);

            GraphicsSettingsManager.ApplyPresetToData(save, 0);
            Assert.AreEqual(30, save.targetFps);
            Assert.IsFalse(save.bloomEnabled);

            string tempFile = Path.Combine(Application.temporaryCachePath, "test_ik_save_v2.json");
            if (File.Exists(tempFile)) File.Delete(tempFile);
            SaveSystem.Save(save, tempFile);
            var reloaded = SaveSystem.Load(tempFile);
            Assert.AreEqual("head_horned", reloaded.equippedHeadId);
            Assert.AreEqual("skel_dreadnought", reloaded.equippedSkeletonId);
            Assert.IsTrue(reloaded.ownedSkeletonIds.Contains("skel_dreadnought"));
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
                pBuilder.ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_cobalt");
                pGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var pCtrl = pGo.AddComponent<FighterController>();

                var oBuilder = oGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                oBuilder.ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_crimson");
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

            // Scenes: MainMenu modals, WastelandHub 3D world, Arena stage themes & HUD buttons
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var mm = Object.FindAnyObjectByType<IronKnuckle.UI.MainMenuUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(mm.wastelandHubButton);
            Assert.IsNotNull(mm.tournamentsButton);
            Assert.IsNotNull(mm.storyButton);
            Assert.IsNotNull(mm.tournamentModal);
            Assert.IsNotNull(mm.storyModal);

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
    }
}
