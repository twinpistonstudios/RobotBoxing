using System.IO;
using IronKnuckle.Combat;
using IronKnuckle.Core;
using IronKnuckle.Data;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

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
        public void Database_ContainsAllMultiSubmeshPartsPresetsAbilitiesColorsAndOpponents()
        {
            var db = LoadDb();
            Assert.AreEqual(84, db.parts.Count, "Expected 84 modular robot parts (14 per slot)");
            Assert.AreEqual(8, db.presets.Count, "Expected 8 pre-made robot presets");
            Assert.AreEqual(10, db.abilities.Count, "Expected 10 combat abilities (6 active + 4 passive)");
            Assert.AreEqual(12, db.colorSchemes.Count, "Expected 12 color schemes");
            Assert.AreEqual(12, db.opponents.Count, "Expected 12 career opponents across 4 leagues");
            Assert.AreEqual(10, db.surfaceFinishTextures.Length, "Expected 10 surface finish textures");

            Assert.IsNotNull(db.visorScreenMesh);
            Assert.IsNotNull(db.pelvisMesh);
            Assert.IsNotNull(db.shoulderPadMesh);
            Assert.IsNotNull(db.upperArmMesh);
            Assert.IsNotNull(db.robotBaseMaterial);
            Assert.IsNotNull(db.gunmetalBaseMaterial);
            Assert.IsNotNull(db.emissiveBaseMaterial);
            Assert.IsNotNull(db.visorBaseMaterial);
            Assert.IsNotNull(db.armorNormalMap);

            foreach (var p in db.parts)
            {
                Assert.IsNotNull(p, "Part entry null");
                Assert.IsNotNull(p.mesh, $"Part {p.id} missing mesh");
                Assert.GreaterOrEqual(p.mesh.subMeshCount, 3, $"Part {p.id} must have 3 submeshes (Armor/Gunmetal/Emissive)");
            }

            foreach (var preset in db.presets)
            {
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

            // Buy and equip 3 TitanForge parts -> activates 3pc set bonus!
            Assert.IsTrue(svc.TryBuyPart("head_horned", true));
            Assert.IsTrue(svc.TryBuyPart("torso_anvil", true));
            Assert.IsTrue(svc.TryBuyPart("larm_piledriver", true));
            var counts = svc.ComputeBrandCounts(save.equippedHeadId, save.equippedTorsoId, save.equippedLeftArmId, save.equippedRightArmId, save.equippedLegsId, save.equippedCoreId);
            Assert.GreaterOrEqual(counts[RobotBrand.TitanForge], 3);
            Assert.Greater(svc.ComputePlayerTotalStats().ComputePowerRating(), basePower);

            // Surface Finish buy & equip
            Assert.IsTrue(svc.TryBuyFinish(1, true));
            Assert.AreEqual(1, save.equippedFinishIndex);

            // Save to Loadout Slot 1, switch to Slot 0, switch back to Slot 1
            svc.SaveCurrentToLoadoutSlot(1);
            Assert.IsTrue(svc.LoadFromLoadoutSlot(0));
            Assert.AreEqual("head_classic", save.equippedHeadId);
            Assert.IsTrue(svc.LoadFromLoadoutSlot(1));
            Assert.AreEqual("head_horned", save.equippedHeadId);

            // Graphics preset test
            GraphicsSettingsManager.ApplyPresetToData(save, 0);
            Assert.AreEqual(30, save.targetFps);
            Assert.IsFalse(save.bloomEnabled);

            // Save & Load JSON roundtrip
            string tempFile = Path.Combine(Application.temporaryCachePath, "test_ik_save_v2.json");
            if (File.Exists(tempFile)) File.Delete(tempFile);
            SaveSystem.Save(save, tempFile);
            var reloaded = SaveSystem.Load(tempFile);
            Assert.AreEqual("head_horned", reloaded.equippedHeadId);
            Assert.AreEqual(1, reloaded.equippedFinishIndex);
            Assert.AreEqual(30, reloaded.targetFps);
            File.Delete(tempFile);
        }

        [Test]
        public void Net_FighterStateSurvivesSerialisation()
        {
            var st = new NetFighterState
            {
                position = new Vector3(1.25f, 0f, -2.5f), yaw = 137f, state = FighterState.StrikeActive, punch = PunchType.Uppercut,
                progress = 0.4f, duration = 0.14f, hp = 182f, stamina = 55f, guard = 70f, overdrive = 33f,
                combo = 3, knockdowns = 1, overheated = true, velocity = new Vector3(0.5f, 0f, -0.25f)
            };
            var ms = new MemoryStream();
            st.Write(new BinaryWriter(ms));
            ms.Position = 0;
            var back = NetFighterState.Read(new BinaryReader(ms));
            Assert.AreEqual(st.position, back.position);
            Assert.AreEqual(st.state, back.state);
            Assert.AreEqual(st.punch, back.punch);
            Assert.AreEqual(st.hp, back.hp);
            Assert.AreEqual(3, back.combo);
            Assert.IsTrue(back.overheated);
            Assert.AreEqual(st.velocity, back.velocity);
        }

        [Test]
        public void Arenas_AllVenuesAreInTheBuild()
        {
            var scenes = new System.Collections.Generic.List<string>();
            foreach (var sc in UnityEditor.EditorBuildSettings.scenes) scenes.Add(sc.path);
            foreach (ArenaType a in System.Enum.GetValues(typeof(ArenaType)))
            {
                string path = "Assets/Scenes/" + ArenaCatalog.SceneName(a) + ".unity";
                Assert.IsTrue(File.Exists(path), path + " missing");
                Assert.Contains(path, scenes, path + " not in build settings");
            }
            Assert.AreEqual(ArenaType.ScrapPit, ArenaCatalog.ForLeague(0));
            Assert.AreEqual(ArenaType.SteelDome, ArenaCatalog.ForLeague(3));
        }

        [Test]
        public void Fighter_PunchPressedMidSwingIsBufferedAndThrown()
        {
            var go = new GameObject("BufferTestFighter");
            try
            {
                go.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                go.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var f = go.AddComponent<FighterController>();
                var stats = new RobotStats { maxHp = 200, attack = 40, speed = 30, defense = 20, stamina = 200, critChance = 0f, overdriveGain = 10 };
                f.InitializeFighter("TEST", true, stats, null, null, null);

                Assert.IsTrue(f.PressPunch(PunchType.LeftJab));
                Assert.AreEqual(FighterState.Windup, f.State);
                Assert.IsTrue(f.PressPunch(PunchType.RightCross), "Second press mid-swing must be queued, not dropped");

                // Run the fight clock until the jab finishes; the cross must start on its own.
                bool crossStarted = false;
                for (int i = 0; i < 120 && !crossStarted; i++)
                {
                    f.TickCombat(1f / 60f);
                    crossStarted = f.State == FighterState.Windup && f.ActivePunch == PunchType.RightCross;
                }
                Assert.IsTrue(crossStarted);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Graphics_DesktopSavesMoveToUltraOnce()
        {
            var save = SaveSystem.CreateDefaultSave();
            Assert.IsTrue(GraphicsSettingsManager.UpgradeGraphicsDefaults(save));
            Assert.AreEqual(3, save.graphicsQuality);
            Assert.Greater(save.renderScale, 1f, "Desktop Ultra should supersample");

            // A player who picks another preset afterwards keeps it.
            GraphicsSettingsManager.ApplyPresetToData(save, 1);
            Assert.IsFalse(GraphicsSettingsManager.UpgradeGraphicsDefaults(save));
            Assert.AreEqual(1, save.graphicsQuality);
        }

        [Test]
        public void SaveSystem_DamagedSaveFallsBackToBackup()
        {
            string tempFile = Path.Combine(Application.temporaryCachePath, "test_ik_save_backup.json");
            if (File.Exists(tempFile)) File.Delete(tempFile);
            if (File.Exists(tempFile + ".bak")) File.Delete(tempFile + ".bak");

            var save = SaveSystem.CreateDefaultSave();
            save.scrapCredits = 1234;
            SaveSystem.Save(save, tempFile);
            SaveSystem.Save(save, tempFile); // second write creates the .bak
            File.WriteAllText(tempFile, "{ not json");

            Assert.AreEqual(1234, SaveSystem.Load(tempFile).scrapCredits);

            File.Delete(tempFile);
            File.Delete(tempFile + ".bak");
        }

        [Test]
        public void Scenes_HaveValidCamerasVolumesAndNewInputSystemUIModule()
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
        }

        [Test]
        public void FighterController_CombatStateMachineTicksAndDealsDamage()
        {
            var db = LoadDb();
            var pGo = new GameObject("TestPlayer");
            var oGo = new GameObject("TestOpponent");
            try
            {
                var pBuilder = pGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                pBuilder.ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_cobalt");
                pGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var pCtrl = pGo.AddComponent<FighterController>();

                var oBuilder = oGo.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                oBuilder.ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_crimson");
                oGo.AddComponent<IronKnuckle.Robot.RobotVisualController>();
                var oCtrl = oGo.AddComponent<FighterController>();

                var stats = new RobotStats { maxHp = 200, attack = 40, speed = 25, defense = 10, stamina = 100, critChance = 0f, overdriveGain = 10 };
                pCtrl.InitializeFighter("P1", true, stats, null, null, null);
                oCtrl.InitializeFighter("CPU", false, stats, null, null, null);
                pCtrl.Opponent = oCtrl;
                oCtrl.Opponent = pCtrl;

                Assert.IsTrue(pCtrl.TryStartPunch(PunchType.RightCross, 0.1f));
                Assert.AreEqual(FighterState.Windup, pCtrl.State);

                for (int i = 0; i < 30; i++)
                {
                    pCtrl.TickCombat(0.02f);
                    oCtrl.TickCombat(0.02f);
                }

                Assert.Less(oCtrl.CurrentHp, oCtrl.MaxHp, "Opponent should have taken damage from landed punch");
                Assert.Greater(pCtrl.Overdrive, 0f, "Player should gain Overdrive after landing punch");
                Assert.AreEqual(FighterState.Idle, pCtrl.State);
            }
            finally
            {
                Object.DestroyImmediate(pGo);
                Object.DestroyImmediate(oGo);
            }
        }

        [Test]
        public void CombatCalculator_ReachKnockbackAndMoveSpeedAreSane()
        {
            Assert.Greater(CombatCalculator.GetPunchReach(PunchType.LeftJab), CombatCalculator.GetPunchReach(PunchType.Uppercut),
                "Straight punches must reach further than uppercuts");
            Assert.Greater(CombatCalculator.GetKnockbackDistance(PunchType.Uppercut, false, false),
                CombatCalculator.GetKnockbackDistance(PunchType.LeftJab, false, false));
            Assert.Less(CombatCalculator.GetKnockbackDistance(PunchType.RightCross, true, false),
                CombatCalculator.GetKnockbackDistance(PunchType.RightCross, false, false), "Blocked hits push less");
            Assert.Greater(CombatCalculator.GetMoveSpeed(60f), CombatCalculator.GetMoveSpeed(10f), "Faster bots must move faster");
            Assert.LessOrEqual(CombatCalculator.GetMoveSpeed(999f), 3.1f);
        }

        [Test]
        public void ProgressionService_DailyMissionResetsOnNewDay()
        {
            var db = LoadDb();
            var save = SaveSystem.CreateDefaultSave();
            var svc = new ProgressionService(db, save);
            var day1 = new System.DateTime(2026, 1, 1, 10, 0, 0);
            svc.RefreshDailyMission(day1);
            save.dailyMatchesPlayed = 3;
            Assert.IsTrue(svc.TryClaimDailyMission());
            Assert.IsFalse(svc.RefreshDailyMission(day1.AddHours(5)), "Same day must not reset");
            Assert.IsTrue(save.dailyMissionClaimed);
            Assert.IsTrue(svc.RefreshDailyMission(day1.AddDays(1)), "Next day must reset");
            Assert.IsFalse(save.dailyMissionClaimed);
            Assert.AreEqual(0, save.dailyMatchesPlayed);
        }

        [Test]
        public void RobotBuilder_RebuildDoesNotDuplicateRig()
        {
            var db = LoadDb();
            var go = new GameObject("RigTest");
            try
            {
                var b = go.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                b.ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_cobalt");
                // Simulate a scene saved with a rig but a fresh (non-serialised) component state.
                Object.DestroyImmediate(b);
                b = go.AddComponent<IronKnuckle.Robot.RobotBuilder>();
                b.ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_cobalt");
                int rigs = 0;
                foreach (Transform child in go.transform) if (child.name == "Rig") rigs++;
                Assert.AreEqual(1, rigs, "Robot rig must exist exactly once");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Skeletons_EveryPresetAndOpponentHasACompleteRobot()
        {
            var db = UnityEngine.Resources.Load<IronKnuckle.Data.GameDatabase>("GameDatabase");
            Assert.AreEqual(12, db.skeletons.Count);
            foreach (var s in db.skeletons)
                Assert.IsTrue(s.pelvisMesh && s.shoulderMesh && s.upperArmMesh, s.id);
            foreach (var p in db.parts) Assert.IsNotNull(p.mesh, p.id);
            foreach (var p in db.presets) Assert.AreEqual(p.skeletonId, db.GetSkeleton(p.skeletonId).id, p.id);
            foreach (var o in db.opponents)
            {
                Assert.AreEqual(o.skeletonId, db.GetSkeleton(o.skeletonId).id, o.id);
                foreach (var id in new[] { o.headPartId, o.torsoPartId, o.leftArmPartId, o.rightArmPartId, o.legsPartId, o.corePartId })
                    Assert.IsNotNull(db.GetPart(id), o.id + " " + id);
                Assert.IsNotNull(db.GetAbility(o.specialAbilityId), o.id);
            }
        }

        [Test]
        public void Story_EveryOpponentHasInkLinesBeforeAndAfterTheFight()
        {
            var db = UnityEngine.Resources.Load<IronKnuckle.Data.GameDatabase>("GameDatabase");
            Assert.IsTrue(IronKnuckle.UI.RivalStory.Available, "rivals.ink did not compile");
            foreach (var o in db.opponents)
            {
                foreach (var prefix in new[] { "pre_", "win_", "lose_" })
                {
                    var lines = IronKnuckle.UI.RivalStory.Lines(prefix, o.id, false, false, false);
                    Assert.Greater(lines.Count, 0, prefix + o.id);
                    Assert.IsFalse(string.IsNullOrEmpty(lines[0].text), prefix + o.id);
                }
                var rematch = IronKnuckle.UI.RivalStory.Lines("pre_", o.id, true, false, false);
                var first = IronKnuckle.UI.RivalStory.Lines("pre_", o.id, false, false, false);
                Assert.AreNotEqual(first[first.Count - 1].text, rematch[rematch.Count - 1].text, "rematch line should differ: " + o.id);
            }
        }
    }
}
