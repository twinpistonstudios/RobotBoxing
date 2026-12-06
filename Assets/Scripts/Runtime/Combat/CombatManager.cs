using System.Collections;
using System.Collections.Generic;
using IronKnuckle.Core;
using IronKnuckle.Data;
using IronKnuckle.Robot;
using IronKnuckle.UI;
using UnityEngine;

namespace IronKnuckle.Combat
{
    public class MatchFightStats
    {
        public int punchesThrown;
        public int punchesLanded;
        public int maxCombo;
        public int countersLanded;
        public int parriesLanded;
        public int sweetSpotsLanded;
        public int comboFinishersLanded;
        public int damageDealt;
        public string roundScoreSummary = "";
    }

    public class CombatManager : MonoBehaviour
    {
        public Transform playerSpawn;
        public Transform opponentSpawn;
        public FighterController playerFighter;
        public FighterController opponentFighter;
        public PlayerInputController playerInput;
        public EnemyAIController enemyAI;
        public CombatVFXManager vfxManager;
        public CombatCameraController cameraController;
        public ArenaStageController stageController;
        public ArenaCrowdController crowdController;
        public FightHUD fightHUD;

        public int CurrentRound { get; private set; } = 1;
        public float RoundTimer { get; private set; } = 90f;
        public bool MatchActive { get; private set; }
        public bool IsPaused { get; private set; }
        public float CrowdHype { get; private set; }
        public bool IsHypeOverload => CrowdHype >= 85f;

        private OpponentData activeOpponentData;
        private bool awaitingKnockdownRecovery;
        private int knockdownTapProgress;
        private int matchSweetSpots;
        private int matchCounters;
        private bool wasHypeOverload;

        // Per-round telemetry & Cornerman tactical pit-stop
        private readonly MatchFightStats fightStats = new MatchFightStats();
        private readonly List<string> roundScores = new List<string>();
        private float roundPlayerDmg;
        private float roundOppDmg;
        private int roundPlayerKDs;
        private int roundOppKDs;
        private int pendingCornerChoice = -1;

        private const int KnockdownTapsRequired = 12;

        private void Start()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayBGM("bgm_fight");
            SetupFighters();
            StartCoroutine(MatchFlowRoutine());
        }

        private void SetupFighters()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null) return;
            stageController?.ApplyTheme(gm.SelectedArenaTheme);
            var db = gm.Database;
            var save = gm.SaveData;

            activeOpponentData = gm.GetActiveOpponent();

            // Build Player Robot
            var pBuilder = playerFighter.GetComponent<RobotBuilder>();
            pBuilder.ApplyLoadout(db,
                save.equippedHeadId, save.equippedTorsoId,
                save.equippedLeftArmId, save.equippedRightArmId,
                save.equippedLegsId, save.equippedCoreId,
                save.equippedColorId, save.equippedFinishIndex, save.equippedSkeletonId);

            var pStats = gm.Progression.ComputePlayerTotalStats();
            var sp1 = db.GetAbility(save.equippedSpecial1Id);
            var sp2 = db.GetAbility(save.equippedSpecial2Id);
            var passive = db.GetAbility(save.equippedPassiveId);

            var pFusion = gm.Progression.EvaluatePlayerFusionCalibration();
            playerFighter.ActiveMutator = gm.IsUndergroundMatch ? gm.ActiveMutator : UndergroundMutator.None;
            playerFighter.InitializeFighter("IRON CHALLENGER", true, pStats, sp1, sp2, passive);
            playerFighter.ConfigurePartSignatureAndSkills(
                gm.Progression.GetActiveEquippedSignature(),
                gm.Progression.ComputeCombatSkillModifiers());
            playerFighter.ConfigureFusionCalibration(pFusion);
            playerFighter.MovementSpeedMultiplier = 1f;
            playerFighter.Opponent = opponentFighter;

            // Build Opponent Robot
            var oBuilder = opponentFighter.GetComponent<RobotBuilder>();
            if (activeOpponentData != null && !gm.IsQuickSparring)
            {
                oBuilder.ApplyLoadout(db,
                    activeOpponentData.headPartId, activeOpponentData.torsoPartId,
                    activeOpponentData.leftArmPartId, activeOpponentData.rightArmPartId,
                    activeOpponentData.legsPartId, activeOpponentData.corePartId,
                    activeOpponentData.colorSchemeId, 0, activeOpponentData.skeletonId);

                var oStats = gm.Progression.ComputeStatsForLoadout(
                    activeOpponentData.headPartId, activeOpponentData.torsoPartId,
                    activeOpponentData.leftArmPartId, activeOpponentData.rightArmPartId,
                    activeOpponentData.legsPartId, activeOpponentData.corePartId,
                    activeOpponentData.partLevel, null, activeOpponentData.skeletonId);

                var oFusion = gm.Progression.EvaluateFusionCalibration(
                    activeOpponentData.skeletonId, activeOpponentData.headPartId, activeOpponentData.torsoPartId,
                    activeOpponentData.leftArmPartId, activeOpponentData.rightArmPartId,
                    activeOpponentData.legsPartId, activeOpponentData.corePartId);

                var oSpecial = db.GetAbility(activeOpponentData.specialAbilityId);
                opponentFighter.ActiveMutator = gm.IsUndergroundMatch ? gm.ActiveMutator : UndergroundMutator.None;
                opponentFighter.InitializeFighter(activeOpponentData.fighterName.ToUpperInvariant(), false, oStats, oSpecial, null, null);
                var oppSig = SeriASignatureCatalog.ResolveBestSignatureForLoadout(
                    activeOpponentData.headPartId, activeOpponentData.torsoPartId,
                    activeOpponentData.leftArmPartId, activeOpponentData.rightArmPartId,
                    activeOpponentData.legsPartId, activeOpponentData.corePartId, null);
                opponentFighter.ConfigurePartSignatureAndSkills(oppSig, CombatSkillModifiers.Identity);
                opponentFighter.ConfigureFusionCalibration(oFusion);
                enemyAI.Configure(activeOpponentData.aiStyle, activeOpponentData.aiDifficulty, false);
            }
            else
            {
                var sparStats = pStats;
                sparStats.maxHp = Mathf.Max(260f, pStats.maxHp);
                opponentFighter.ActiveMutator = UndergroundMutator.None;
                opponentFighter.InitializeFighter("SPARRING BOT", false, sparStats, null, null, null);
                opponentFighter.ConfigurePartSignatureAndSkills(null, CombatSkillModifiers.Identity);
                opponentFighter.ConfigureFusionCalibration(new FusionCalibrationInfo { speedMultiplier = 1f, dodgeMultiplier = 1f, staminaRegenMultiplier = 1f });
                enemyAI.Configure(AIStyle.OutBoxer, 0.25f, true);
            }

            opponentFighter.Opponent = playerFighter;

            playerFighter.OnPunchSwung += HandlePunchSwung;
            opponentFighter.OnPunchSwung += HandlePunchSwung;
            playerFighter.OnAttackLanded += HandleAttackLanded;
            opponentFighter.OnAttackLanded += HandleAttackLanded;
            playerFighter.OnKnockedDown += HandleFighterKnockedDown;
            opponentFighter.OnKnockedDown += HandleFighterKnockedDown;
            playerFighter.OnOverheated += HandleOverheated;
            opponentFighter.OnOverheated += HandleOverheated;
            playerFighter.OnFighterDashed += HandleFighterDashed;
            opponentFighter.OnFighterDashed += HandleFighterDashed;
            playerFighter.OnWallSlam += HandleWallSlam;
            opponentFighter.OnWallSlam += HandleWallSlam;
            if (cameraController != null) cameraController.playerFighter = playerFighter;

            if (fightHUD != null)
            {
                fightHUD.BindFighters(playerFighter, opponentFighter, sp1, sp2);
            }
        }

        private void Update()
        {
            if (!MatchActive || IsPaused) return;

            float dt = Time.deltaTime;
            playerFighter.TickCombat(dt);
            opponentFighter.TickCombat(dt);

            vfxManager?.TickFighterDamageWear(playerFighter, 0, dt);
            vfxManager?.TickFighterDamageWear(opponentFighter, 1, dt);

            // Crowd Hype momentum decay & Hype Overload buff
            CrowdHype = Mathf.Max(0f, CrowdHype - 3.5f * dt);
            crowdController?.SetCrowdHype(CrowdHype / 100f);
            bool hypeNow = IsHypeOverload;
            if (hypeNow && !wasHypeOverload)
            {
                AudioManager.Instance?.PlaySFX("sfx_crowd_cheer", 0.9f, 0.04f);
                fightHUD?.ShowBanner("HYPE OVERLOAD! +STAMINA", 1.1f);
            }
            wasHypeOverload = hypeNow;
            playerFighter.HypeStaminaRegenMult = hypeNow ? 1.35f : 1f;
            playerFighter.HypeOverdriveMult = hypeNow ? 1.20f : 1f;

            if (!awaitingKnockdownRecovery)
            {
                RoundTimer -= dt;
                if (RoundTimer <= 0f)
                {
                    RoundTimer = 0f;
                    StartCoroutine(HandleRoundTimeout());
                }
            }
        }

        private IEnumerator MatchFlowRoutine()
        {
            MatchActive = false;
            playerInput.inputEnabled = false;
            enemyAI.aiEnabled = false;

            CurrentRound = 1;
            RoundTimer = 90f;
            string mutBanner = (GameManager.Instance != null && GameManager.Instance.IsUndergroundMatch && GameManager.Instance.ActiveMutator != UndergroundMutator.None)
                ? $"\n[{GameDatabase.GetMutatorDisplayName(GameManager.Instance.ActiveMutator)}]"
                : "";
            fightHUD?.ShowBanner($"ROUND {CurrentRound}{mutBanner}", 1.25f);
            yield return new WaitForSeconds(1.25f);

            AudioManager.Instance?.PlaySFX("sfx_bell_single", 1f, 0.02f);
            fightHUD?.ShowBanner("FIGHT!", 0.85f);
            MatchActive = true;
            playerInput.inputEnabled = true;
            enemyAI.aiEnabled = true;

            if (GameManager.Instance != null && !GameManager.Instance.SaveData.tutorialCompleted)
            {
                fightHUD?.StartOnboardingTutorial(playerInput);
            }
        }

        private void HandlePunchSwung(FighterController attacker, PunchType punch)
        {
            if (attacker == playerFighter && punch != PunchType.Special1 && punch != PunchType.Special2)
            {
                fightStats.punchesThrown++;
            }

            float pitch = (punch == PunchType.LeftJab || punch == PunchType.RightCross)
                ? 1.18f
                : (punch == PunchType.LeftHook || punch == PunchType.RightHook ? 0.95f : 0.80f);
            AudioManager.Instance?.PlaySFXWithPitch("sfx_whoosh", 0.52f, pitch, 0.05f);
        }

        private void AddCrowdHype(float delta)
        {
            CrowdHype = Mathf.Clamp(CrowdHype + delta, 0f, 100f);
        }

        // Floating combat text above the struck fighter: damage numbers plus short tags for blocks, parries and dodges.
        private void ShowFloatingText(FighterController attacker, FighterController defender, HitResolution res, Vector3 pos)
        {
            bool byPlayer = attacker == playerFighter;
            pos += Vector3.up * 0.35f;
            if (res.wasDodged) { DamageNumbers.Spawn(pos, IronKnuckle.Core.Loc.T("DODGE"), new Color(0.6f, 1f, 0.9f), 0.9f); return; }
            if (res.wasParried) { DamageNumbers.Spawn(pos, IronKnuckle.Core.Loc.T("PARRY"), new Color(0.3f, 1f, 0.95f), 1.2f); return; }
            int dmg = Mathf.RoundToInt(res.finalDamage);
            if (res.wasBlocked)
            {
                DamageNumbers.Spawn(pos, IronKnuckle.Core.Loc.T("BLOCK") + (dmg > 0 ? " " + dmg : ""), new Color(0.6f, 0.8f, 1f), 0.9f);
                return;
            }
            if (dmg <= 0) return;
            Color c = byPlayer ? new Color(1f, 0.78f, 0.25f) : new Color(1f, 0.35f, 0.3f);
            float size = Mathf.Clamp(0.8f + dmg / 60f, 0.8f, 1.7f);
            string text = dmg.ToString();
            if (res.wasCrit) { text = IronKnuckle.Core.Loc.T("CRIT!") + " " + dmg; c = new Color(1f, 0.92f, 0.3f); size *= 1.25f; }
            else if (res.wasCounter) text = IronKnuckle.Core.Loc.T("COUNTER!") + " " + dmg;
            DamageNumbers.Spawn(pos, text, c, size);
        }

        private void HandleAttackLanded(FighterController attacker, FighterController defender, PunchType punch, HitResolution res)
        {
            Vector3 hitPos = defender.Builder != null && defender.Builder.HeadPivot != null
                ? defender.Builder.HeadPivot.position + Vector3.up * 0.1f
                : defender.transform.position + Vector3.up * 1.5f;

            ShowFloatingText(attacker, defender, res, hitPos);

            Vector3 punchDir = defender.transform.position - attacker.transform.position;
            punchDir.y = 0f;

            if (res.wasDodged)
            {
                if (defender == playerFighter)
                {
                    matchCounters++;
                    fightStats.countersLanded++;
                    AddCrowdHype(10f);
                    crowdController?.TriggerExcitement(0.55f);
                    vfxManager?.TriggerHitstop(0.22f, 0.28f);
                }
                AudioManager.Instance?.PlaySFX("sfx_dodge");
                vfxManager?.SpawnShockwaveRing(hitPos, new Color(0.25f, 0.95f, 1f), 1.9f);
                vfxManager?.SpawnFloatingText(hitPos, "PERFECT SLIP!", new Color(0.25f, 0.95f, 1f), 1.18f);
                return;
            }

            if (res.wasParried)
            {
                if (defender == playerFighter)
                {
                    matchCounters++;
                    fightStats.countersLanded++;
                    fightStats.parriesLanded++;
                    AddCrowdHype(15f);
                    crowdController?.TriggerExcitement(0.75f);
                    vfxManager?.TriggerHitstop(0.24f, 0.25f);
                }
                else
                {
                    vfxManager?.TriggerHitstop(0.09f, 0.06f);
                }
                AudioManager.Instance?.PlaySFX("sfx_parry");
                vfxManager?.SpawnImpactSparks(hitPos, new Color(0.4f, 0.95f, 1f), 22);
                vfxManager?.SpawnShockwaveRing(hitPos, new Color(0.3f, 1f, 0.9f), 2.4f);
                vfxManager?.SpawnFloatingText(hitPos, "IRON PARRY! SHOVE!", new Color(0.3f, 1f, 0.9f), 1.28f);
                cameraController?.AddDirectionalKick(-punchDir, 0.42f, 3.6f);
                return;
            }

            if (res.crackedArmor)
            {
                vfxManager?.SpawnFloatingText(hitPos + Vector3.up * 0.35f, $"{res.hitZone.ToString().ToUpperInvariant()} ARMOR CRACKED!", new Color(1f, 0.52f, 0.14f), 1.05f);
            }

            if (res.wasBlocked)
            {
                AudioManager.Instance?.PlaySFX(res.brokeGuard ? "sfx_hit_heavy" : "sfx_block");
                if (res.brokeGuard && attacker == playerFighter) AddCrowdHype(12f);
                vfxManager?.SpawnImpactSparks(hitPos, res.brokeGuard ? new Color(1f, 0.3f, 0.2f) : new Color(0.6f, 0.8f, 1f), res.brokeGuard ? 22 : 12);
                if (res.brokeGuard) vfxManager?.SpawnShockwaveRing(hitPos, new Color(1f, 0.3f, 0.2f), 2.5f);
                vfxManager?.SpawnFloatingText(hitPos, res.brokeGuard ? "GUARD BREAK!" : $"BLOCK -{Mathf.RoundToInt(res.finalDamage)}",
                    res.brokeGuard ? new Color(1f, 0.35f, 0.2f) : new Color(0.75f, 0.85f, 1f), res.brokeGuard ? 1.25f : 0.85f);
                cameraController?.AddDirectionalKick(punchDir, res.brokeGuard ? 0.52f : 0.16f, res.brokeGuard ? 3.5f : 0f);
                return;
            }

            bool hasFinisher = !string.IsNullOrEmpty(res.comboFinisherName);

            if (attacker == playerFighter)
            {
                fightStats.punchesLanded++;
                fightStats.maxCombo = Mathf.Max(fightStats.maxCombo, playerFighter.ComboCount);
                fightStats.damageDealt += Mathf.RoundToInt(res.finalDamage);
                roundPlayerDmg += res.finalDamage;

                if (res.wasSweetSpot)
                {
                    matchSweetSpots++;
                    fightStats.sweetSpotsLanded++;
                }
                if (res.wasCounter)
                {
                    matchCounters++;
                    fightStats.countersLanded++;
                }
                if (hasFinisher)
                {
                    fightStats.comboFinishersLanded++;
                }

                AddCrowdHype(7f + (res.wasSweetSpot ? 5f : 0f) + (res.wasCounter ? 8f : 0f) + (hasFinisher ? 14f : 0f));
            }
            else
            {
                roundOppDmg += res.finalDamage;
                AddCrowdHype(-10f);
            }

            bool isSig = punch == PunchType.PartSignature && attacker.EquippedSignature != null;
            bool isSpec = punch == PunchType.Special1 || punch == PunchType.Special2;
            bool isHeavy = hasFinisher || isSig || isSpec || res.wasCrit || res.wasCounter || punch == PunchType.Uppercut;
            AudioManager.Instance?.PlayLayeredImpact(isHeavy, res.wasCrit || hasFinisher || isSig || isSpec);

            Color sparkCol = (isSig || isSpec)
                ? (isSpec ? new Color(1.0f, 0.56f, 0.12f) : new Color(0.22f, 0.96f, 1.0f))
                : (hasFinisher
                    ? new Color(1f, 0.72f, 0.12f)
                    : (res.wasCrit
                        ? new Color(1f, 0.85f, 0.15f)
                        : (res.wasCounter
                            ? new Color(0.2f, 0.95f, 1f)
                            : (res.wasWrongSlipGraze
                                ? new Color(1f, 0.42f, 0.28f)
                                : (res.wasSweetSpot ? new Color(1f, 0.92f, 0.32f) : new Color(1f, 0.55f, 0.15f))))));
            vfxManager?.SpawnImpactSparks(hitPos, sparkCol, (isSig || isSpec) ? 34 : (isHeavy ? 26 : (res.wasSweetSpot ? 20 : 14)));

            if (isHeavy || res.wasSweetSpot)
            {
                vfxManager?.SpawnShockwaveRing(hitPos, sparkCol, (hasFinisher || isSig || isSpec) ? 3.2f : (isHeavy ? 2.4f : 1.75f));
                if (isSig || isSpec)
                {
                    vfxManager?.SpawnShockwaveRing(hitPos + Vector3.up * 0.15f, Color.white, 1.95f);
                }
                crowdController?.TriggerExcitement((isSig || isSpec || hasFinisher) ? 0.90f : 0.45f);
            }

            string label = $"-{Mathf.RoundToInt(res.finalDamage)}";
            if (isSig) label = $"{attacker.EquippedSignature.shortLabel}! {label}";
            else if (isSpec) label = $"{(punch == PunchType.Special1 ? "OVERDRIVE SPECIAL!" : "ULTRA BARRAGE!")} {label}";
            else if (hasFinisher) label = $"{res.comboFinisherName} {label}";
            else if (res.wasWrongSlipGraze) label = $"GRAZED! {label}";
            else if (res.wasCounter) label = $"COUNTER! {label}";
            else if (res.wasCrit) label = $"CRIT! {label}";
            else if (res.wasSweetSpot) label = $"SWEET SPOT! {label}";
            vfxManager?.SpawnFloatingText(hitPos, label, sparkCol, (hasFinisher || isSig || isSpec) ? 1.44f : (isHeavy ? 1.28f : (res.wasSweetSpot ? 1.12f : 0.95f)));

            if (isHeavy)
            {
                float hitstopDur = (isSig || isSpec) ? 0.125f : ((hasFinisher || res.wasCrit) ? 0.09f : 0.06f);
                vfxManager?.TriggerHitstop(hitstopDur, 0.06f);
                cameraController?.AddDirectionalKick(punchDir, (isSig || isSpec || hasFinisher) ? 0.72f : 0.55f, (isSig || isSpec) ? 6.2f : (hasFinisher ? 5.2f : 4.5f));
            }
            else
            {
                if (res.wasSweetSpot) vfxManager?.TriggerHitstop(0.032f, 0.12f);
                cameraController?.AddDirectionalKick(punchDir, res.wasSweetSpot ? 0.28f : 0.20f, res.wasSweetSpot ? 2.2f : 1.2f);
            }
        }

        private void HandleFighterDashed(FighterController fighter)
        {
            AudioManager.Instance?.PlaySFXWithPitch("sfx_whoosh", 0.45f, 1.32f, 0.04f);
            if (fighter != null) vfxManager?.SpawnDustPuff(fighter.transform.position, 1.0f);
        }

        private void HandleWallSlam(FighterController victim, float dmg)
        {
            AudioManager.Instance?.PlayLayeredImpact(true, true);
            if (victim != null)
            {
                vfxManager?.SpawnImpactSparks(victim.transform.position + Vector3.up * 1.2f, new Color(1f, 0.45f, 0.15f), 26);
                vfxManager?.SpawnFloatingText(victim.transform.position + Vector3.up * 1.85f, $"CAGE WALL SLAM! -{Mathf.RoundToInt(dmg)}", new Color(1f, 0.35f, 0.18f), 1.32f);
            }
            cameraController?.AddTrauma(0.65f, 4.5f);
            crowdController?.TriggerExcitement(0.75f);
        }

        private void HandleOverheated(FighterController fighter)
        {
            AudioManager.Instance?.PlaySFX("sfx_overheat");
            Vector3 pos = fighter.transform.position + Vector3.up * 1.9f;
            vfxManager?.SpawnFloatingText(pos, "OVERHEAT!", new Color(1f, 0.4f, 0.2f), 1.1f);
        }

        private void HandleFighterKnockedDown(FighterController downedFighter)
        {
            if (!MatchActive) return;
            if (downedFighter == playerFighter) roundPlayerKDs++;
            else roundOppKDs++;

            AudioManager.Instance?.PlaySFX("sfx_ko_drop");
            cameraController?.AddTrauma(0.8f, 6f);

            if (downedFighter.State == FighterState.KO)
            {
                RecordCompletedRoundScore();
                StartCoroutine(FinishMatchRoutine(downedFighter != playerFighter, true));
            }
            else
            {
                StartCoroutine(KnockdownCountRoutine(downedFighter));
            }
        }

        private IEnumerator KnockdownCountRoutine(FighterController downed)
        {
            awaitingKnockdownRecovery = true;
            playerInput.inputEnabled = false;
            enemyAI.aiEnabled = false;

            fightHUD?.ShowBanner("KNOCKDOWN!", 1.2f);
            yield return new WaitForSeconds(1.0f);

            if (downed == playerFighter)
            {
                knockdownTapProgress = 0;
                fightHUD?.ShowRebootPanel(true, 0f);
                float count = 10f;
                while (count > 0f && knockdownTapProgress < KnockdownTapsRequired)
                {
                    count -= Time.deltaTime * 1.25f;
                    fightHUD?.UpdateRebootTimer(Mathf.CeilToInt(count), (float)knockdownTapProgress / KnockdownTapsRequired);
                    yield return null;
                }
                fightHUD?.ShowRebootPanel(false, 0f);

                if (knockdownTapProgress >= KnockdownTapsRequired)
                {
                    downed.RecoverFromKnockdown(0.32f);
                    fightHUD?.ShowBanner("REBOOTED!", 0.9f);
                    yield return new WaitForSeconds(0.9f);
                }
                else
                {
                    downed.ReceiveHit(new HitResolution { finalDamage = 999f }, null);
                    RecordCompletedRoundScore();
                    StartCoroutine(FinishMatchRoutine(false, true));
                    yield break;
                }
            }
            else
            {
                for (int c = 1; c <= 4; c++)
                {
                    fightHUD?.ShowBanner($"COUNT: {c}", 0.55f);
                    yield return new WaitForSeconds(0.55f);
                }
                downed.RecoverFromKnockdown(0.30f);
                fightHUD?.ShowBanner("OPPONENT UP!", 0.85f);
                yield return new WaitForSeconds(0.85f);
            }

            awaitingKnockdownRecovery = false;
            playerInput.inputEnabled = true;
            enemyAI.aiEnabled = true;
        }

        public void OnRebootTap()
        {
            if (!awaitingKnockdownRecovery) return;
            knockdownTapProgress++;
            AudioManager.Instance?.PlaySFX("sfx_ui_click", 0.9f);
        }

        private void RecordCompletedRoundScore()
        {
            int pPts = 10;
            int oPts = 10;
            if (roundPlayerDmg > roundOppDmg + 12f) oPts = 9;
            else if (roundOppDmg > roundPlayerDmg + 12f) pPts = 9;
            else
            {
                oPts = roundPlayerDmg >= roundOppDmg ? 9 : 10;
                pPts = roundOppDmg > roundPlayerDmg ? 9 : 10;
            }
            pPts = Mathf.Max(7, pPts - roundPlayerKDs);
            oPts = Mathf.Max(7, oPts - roundOppKDs);
            roundScores.Add($"R{CurrentRound}: {pPts}-{oPts}");
            fightStats.roundScoreSummary = string.Join(" | ", roundScores);
        }

        private string GetCornermanTip()
        {
            string scoreStr = roundScores.Count > 0 ? roundScores[roundScores.Count - 1] : "EVEN";
            string enemyNote = activeOpponentData != null
                ? (activeOpponentData.aiStyle == AIStyle.Swarmer
                    ? "He rushes inside — keep him in SWEET SPOT (1.5-2.2m) and Slip his combos!"
                    : (activeOpponentData.aiStyle == AIStyle.Slugger
                        ? "Heavy hooks incoming — HOLD GUARD to Parry, then launch a 1-2-Upper finisher!"
                        : (activeOpponentData.aiStyle == AIStyle.OutBoxer
                            ? "Watch his lateral circle — cut off the ring corners with angled steps!"
                            : "Don't spam Jab-Jab into his guard — mix Hooks & Uppercuts to break poise!")))
                : "Maintain mid-range Sweet Spot for +18% impact and bonus Overdrive!";

            return $"JUDGES' CARD ({scoreStr})  |  COACH TIP: {enemyNote}";
        }

        private IEnumerator HandleRoundTimeout()
        {
            MatchActive = false;
            playerInput.inputEnabled = false;
            enemyAI.aiEnabled = false;
            AudioManager.Instance?.PlaySFX("sfx_bell_single");
            RecordCompletedRoundScore();

            if (CurrentRound < 3)
            {
                fightHUD?.ShowBanner($"END OF ROUND {CurrentRound}", 1.2f);
                yield return new WaitForSeconds(1.25f);

                if (playerSpawn != null) playerFighter.transform.position = playerSpawn.position;
                else playerFighter.transform.position = new Vector3(0f, 0f, -0.75f);
                if (opponentSpawn != null) opponentFighter.transform.position = opponentSpawn.position;
                else opponentFighter.transform.position = new Vector3(0f, 0f, 1.15f);
                playerFighter.MoveInput = Vector2.zero;
                opponentFighter.MoveInput = Vector2.zero;
                playerFighter.ResetForNewRound(false);
                opponentFighter.ResetForNewRound(false);
                roundPlayerDmg = 0f;
                roundOppDmg = 0f;
                roundPlayerKDs = 0;
                roundOppKDs = 0;

                // Between-Rounds Cornerman Tactical Pit-Stop
                if (fightHUD != null && fightHUD.cornermanPanel != null)
                {
                    pendingCornerChoice = -1;
                    fightHUD.ShowCornermanPanel(CurrentRound, GetCornermanTip(), idx => pendingCornerChoice = idx);
                    float waitSec = 7f;
                    while (waitSec > 0f && pendingCornerChoice < 0)
                    {
                        if (!IsPaused) waitSec -= Time.unscaledDeltaTime;
                        fightHUD.UpdateCornermanTimer(Mathf.CeilToInt(Mathf.Max(0f, waitSec)));
                        yield return null;
                    }
                    fightHUD.HideCornermanPanel();
                    if (pendingCornerChoice < 0) pendingCornerChoice = 0;

                    if (pendingCornerChoice == 0)
                        playerFighter.ApplyRoundTactic(0.28f, 15f, 1.0f, 0f);
                    else if (pendingCornerChoice == 1)
                        playerFighter.ApplyRoundTactic(0.08f, 45f, 1.0f, 6f);
                    else
                        playerFighter.ApplyRoundTactic(0.08f, 15f, 1.15f, 0f);
                }

                CurrentRound++;
                RoundTimer = 90f;
                fightHUD?.ShowBanner($"ROUND {CurrentRound}", 1.0f);
                yield return new WaitForSeconds(1.0f);
                AudioManager.Instance?.PlaySFX("sfx_bell_single");
                fightHUD?.ShowBanner("FIGHT!", 0.7f);
                MatchActive = true;
                playerInput.inputEnabled = true;
                enemyAI.aiEnabled = true;
            }
            else
            {
                float pPct = playerFighter.CurrentHp / playerFighter.MaxHp;
                float oPct = opponentFighter.CurrentHp / opponentFighter.MaxHp;
                bool playerWon = pPct >= oPct;
                fightHUD?.ShowBanner("TIME UP! DECISION...", 1.5f);
                yield return new WaitForSeconds(1.5f);
                StartCoroutine(FinishMatchRoutine(playerWon, false));
            }
        }

        private IEnumerator FinishMatchRoutine(bool playerWon, bool byKO)
        {
            MatchActive = false;
            awaitingKnockdownRecovery = false;
            playerInput.inputEnabled = false;
            enemyAI.aiEnabled = false;

            if (byKO)
            {
                AudioManager.Instance?.PlaySFX("sfx_bell_ko");
                crowdController?.TriggerExcitement(1.0f);
                cameraController?.SetKOOrbit(true);
                vfxManager?.TriggerHitstop(0.20f, 0.15f);
                fightHUD?.ShowBanner("K.O.!", 1.8f);
            }
            else
            {
                fightHUD?.ShowBanner(playerWon ? "DECISION WIN!" : "DEFEAT", 1.5f);
            }

            if (playerWon)
            {
                playerFighter.SetVictoryPose();
                AudioManager.Instance?.PlaySFX("sfx_crowd_cheer");
            }
            else
            {
                opponentFighter.SetVictoryPose();
            }

            yield return new WaitForSecondsRealtime(1.8f);
            cameraController?.SetKOOrbit(false);

            int stars = 0;
            if (playerWon)
            {
                float hpPct = playerFighter.CurrentHp / playerFighter.MaxHp;
                stars = hpPct >= 0.65f ? 3 : (hpPct >= 0.30f ? 2 : 1);
            }

            var gm = GameManager.Instance;
            ProgressionService.MatchRewardSummary summary = new ProgressionService.MatchRewardSummary();
            if (gm != null)
            {
                summary = gm.Progression.RecordMatchResultDetailed(
                    playerWon,
                    byKO,
                    stars,
                    gm.IsQuickSparring ? null : activeOpponentData,
                    matchSweetSpots,
                    matchCounters);

                if (gm.IsTournamentMatch && gm.Tournaments != null)
                {
                    gm.Tournaments.RecordTournamentMatchOutcome(
                        playerWon,
                        out string droppedPartName,
                        out int tScrap,
                        out int tShards,
                        out bool tDone);
                    summary.scrapEarned += tScrap;
                    summary.shardsEarned += tShards;
                    if (!string.IsNullOrEmpty(droppedPartName))
                    {
                        summary.salvageHeadline = tDone
                            ? $"TOURNAMENT CHAMPION DROP: {droppedPartName.ToUpperInvariant()}!"
                            : $"BRACKET LOOT DROP: {droppedPartName.ToUpperInvariant()}!";
                    }
                    else if (tDone)
                    {
                        summary.salvageHeadline = "TOURNAMENT CHAMPIONSHIP WON!";
                    }
                }

                gm.PersistSave();
            }

            fightHUD?.ShowResultPanel(playerWon, byKO, stars, summary, fightStats);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            fightHUD?.ShowPausePanel(paused);
        }
    }
}
