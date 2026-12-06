using Cysharp.Threading.Tasks;
using System.Collections;
using IronKnuckle.Core;
using IronKnuckle.Data;
using IronKnuckle.Robot;
using IronKnuckle.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Runs a fight: builds both robots, plays the intro cinematic, ticks the simulation, handles rounds,
    /// knockdowns, the knockout slow-motion and the result. The same scene also hosts online matches
    /// (via <see cref="CombatNetBridge"/>) and AI-vs-AI exhibitions for the trailer.
    /// </summary>
    public class CombatManager : MonoBehaviour
    {
        public enum MatchMode { Offline, OnlineHost, OnlineClient, Demo }

        public Transform playerSpawn;
        public Transform opponentSpawn;
        public FighterController playerFighter;
        public FighterController opponentFighter;
        public PlayerInputController playerInput;
        public EnemyAIController enemyAI;
        public CombatVFXManager vfxManager;
        public CombatCameraController cameraController;
        public FightHUD fightHUD;

        [Header("Ring")]
        [Tooltip("Half size of the walkable square inside the ropes (ring posts sit at 4.5).")]
        public float ringHalfExtent = 3.85f;
        [Tooltip("Barn fence and pit cage are round: fighters are kept inside ringRadius instead of the square.")]
        public bool ringIsRound;
        public float ringRadius = 4.0f;
        [Tooltip("Fighters can never get closer than this (root to root).")]
        public float minFighterSeparation = 1.05f;
        public float roundDuration = 60f;
        [Tooltip("Plays the crane / hero-shot intro before round one.")]
        public bool playIntroCinematic = true;

        public int CurrentRound { get; private set; } = 1;
        public float RoundTimer { get; private set; } = 60f;
        public bool MatchActive { get; private set; }
        public bool MatchOver { get; private set; }
        public bool IsPaused { get; private set; }
        public MatchMode Mode { get; private set; } = MatchMode.Offline;
        /// <summary>True while a knockdown count or round break has taken control away.</summary>
        public bool IsInputLocked => awaitingKnockdownRecovery || roundEnding;

        private OpponentData activeOpponentData;
        private bool awaitingKnockdownRecovery;
        private bool roundEnding;
        private bool awaitingRebootTaps;
        private int knockdownTapProgress;
        private const int KnockdownTapsRequired = 12;
        private CombatNetBridge net;
        private EnemyAIController demoAI;
        private bool connectionLostHandled;

        private Vector3 playerStartPos = new Vector3(0f, 0f, -1.35f);
        private Vector3 opponentStartPos = new Vector3(0f, 0f, 1.35f);

        private void Start()
        {
            Time.timeScale = 1f;
            if (playerSpawn != null) playerStartPos = playerSpawn.position;
            if (opponentSpawn != null) opponentStartPos = opponentSpawn.position;
            if (vfxManager != null) vfxManager.isPausedQuery = () => IsPaused;

            var gm = GameManager.Instance;
            var session = NetSession.Instance;
            if (GameManager.DemoMode) Mode = MatchMode.Demo;
            else if (gm != null && gm.IsOnlineMatch && session != null && session.IsConnected)
                Mode = session.IsHost ? MatchMode.OnlineHost : MatchMode.OnlineClient;

            if (enemyAI != null) enemyAI.ringHalfExtent = ringIsRound ? ringRadius * 0.92f : ringHalfExtent;

            AudioManager.Instance?.PlayBGM("bgm_fight");
            SetupFighters();
            PlaceFightersAtStart();

            if (cameraController != null && gm != null)
                cameraController.SetMode((CombatCameraController.ViewMode)Mathf.Clamp(gm.SaveData.cameraMode, 0, 1));

            if (Mode == MatchMode.OnlineHost || Mode == MatchMode.OnlineClient)
            {
                net = gameObject.AddComponent<CombatNetBridge>();
                if (Mode == MatchMode.OnlineClient) playerFighter.MakeNetProxy(session);
                net.Bind(this, session);
                enemyAI.aiEnabled = false;
                enemyAI.enabled = false;
            }
            else if (Mode == MatchMode.Demo)
            {
                demoAI = gameObject.AddComponent<EnemyAIController>();
                demoAI.aiFighter = playerFighter;
                demoAI.ringHalfExtent = enemyAI.ringHalfExtent;
                demoAI.Configure(AIStyle.Swarmer, 0.85f);
                playerInput.enabled = false;
                fightHUD?.gameObject.SetActive(false);
            }

            StartCoroutine(MatchFlowRoutine());
        }

        private void OnDestroy()
        {
            // Never leave the game frozen if the scene is unloaded mid hit-stop, slow motion or pause.
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ setup

        private void SetupFighters()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Database == null) return;
            var db = gm.Database;
            var session = NetSession.Instance;

            CombatAbilityData sp1, sp2;
            string oppTitle;

            if (Mode == MatchMode.OnlineHost || Mode == MatchMode.OnlineClient)
            {
                var me = NetLoadout.FromSave(gm);
                var them = session.RemoteLoadout;
                BuildFromLoadout(playerFighter, me, true, out sp1, out sp2);
                BuildFromLoadout(opponentFighter, them, true, out _, out _);
                oppTitle = "ONLINE CHALLENGER";
            }
            else if (Mode == MatchMode.Demo)
            {
                // Two different career robots for variety.
                var list = db.opponents;
                var a = list[Random.Range(0, list.Count)];
                var b = list[Random.Range(0, list.Count)];
                if (a == b && list.Count > 1) b = list[(list.IndexOf(a) + 1) % list.Count];
                BuildFromOpponent(playerFighter, a, true);
                BuildFromOpponent(opponentFighter, b, false);
                enemyAI.Configure(b.aiStyle, Mathf.Max(0.7f, b.aiDifficulty));
                sp1 = null; sp2 = null;
                oppTitle = b.title;
            }
            else
            {
                var save = gm.SaveData;
                activeOpponentData = gm.GetActiveOpponent();

                var me = NetLoadout.FromSave(gm);
                BuildFromLoadout(playerFighter, me, true, out sp1, out sp2);
                if (string.IsNullOrWhiteSpace(save.playerName)) playerFighter.Rename("IRON CHALLENGER");

                if (activeOpponentData != null)
                {
                    BuildFromOpponent(opponentFighter, activeOpponentData, false);
                    enemyAI.Configure(activeOpponentData.aiStyle, activeOpponentData.aiDifficulty);
                }
                else
                {
                    opponentFighter.GetComponent<RobotBuilder>().ApplyLoadout(db, "head_classic", "torso_scrap", "larm_riveted", "rarm_riveted", "legs_spring", "core_battery", "color_crimson", 0, "skel_brawler");
                    opponentFighter.InitializeFighter("SCRAPBOT", false, gm.Progression.ComputePlayerTotalStats(), null, null, null);
                }
                oppTitle = activeOpponentData != null ? activeOpponentData.title : "Sparring Partner";
            }

            playerFighter.Opponent = opponentFighter;
            opponentFighter.Opponent = playerFighter;

            playerFighter.OnAttackLanded += HandleAttackLanded;
            opponentFighter.OnAttackLanded += HandleAttackLanded;
            playerFighter.OnAttackWhiffed += HandleAttackWhiffed;
            opponentFighter.OnAttackWhiffed += HandleAttackWhiffed;
            playerFighter.OnKnockedDown += HandleFighterKnockedDown;
            opponentFighter.OnKnockedDown += HandleFighterKnockedDown;
            playerFighter.OnOverheated += HandleOverheated;
            opponentFighter.OnOverheated += HandleOverheated;

            if (fightHUD != null)
            {
                fightHUD.BindFighters(playerFighter, opponentFighter, sp1, sp2, oppTitle);
            }
        }

        private void BuildFromLoadout(FighterController f, NetLoadout l, bool isPlayer, out CombatAbilityData sp1, out CombatAbilityData sp2)
        {
            var db = GameManager.Instance.Database;
            f.GetComponent<RobotBuilder>().ApplyLoadout(db, l.head, l.torso, l.leftArm, l.rightArm, l.legs, l.core, l.color, l.finish, l.skeleton);
            sp1 = db.GetAbility(l.special1);
            sp2 = db.GetAbility(l.special2);
            var passive = db.GetAbility(l.passive);
            f.InitializeFighter(string.IsNullOrWhiteSpace(l.name) ? "CHALLENGER" : l.name, isPlayer, l.stats, sp1, sp2, passive);
        }

        private void BuildFromOpponent(FighterController f, OpponentData o, bool isPlayer)
        {
            var gm = GameManager.Instance;
            var db = gm.Database;
            f.GetComponent<RobotBuilder>().ApplyLoadout(db, o.headPartId, o.torsoPartId, o.leftArmPartId, o.rightArmPartId, o.legsPartId, o.corePartId, o.colorSchemeId, 0, o.skeletonId);
            var stats = gm.Progression.ComputeStatsForLoadout(o.headPartId, o.torsoPartId, o.leftArmPartId, o.rightArmPartId, o.legsPartId, o.corePartId, o.partLevel);
            f.InitializeFighter(o.fighterName.ToUpperInvariant(), isPlayer, stats, db.GetAbility(o.specialAbilityId), null, null);
        }

        private void PlaceFightersAtStart()
        {
            if (playerFighter != null) playerFighter.PlaceAt(playerStartPos);
            if (opponentFighter != null) opponentFighter.PlaceAt(opponentStartPos);
            // Second pass so both face each other after both have moved.
            if (playerFighter != null) playerFighter.PlaceAt(playerStartPos);
            cameraController?.SnapToTargets();
        }

        // ------------------------------------------------------------------ loop

        private void Update()
        {
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool anyPress = (kb != null && kb.anyKey.wasPressedThisFrame) ||
                            (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame)) ||
                            (Pointer.current != null && Pointer.current.press.wasPressedThisFrame);
            if (cameraController != null && cameraController.CinematicActive && anyPress && Mode != MatchMode.Demo)
            {
                cameraController.RequestSkip();
            }

            // camera angle: C key / gamepad select / HUD button
            if ((kb != null && kb.cKey.wasPressedThisFrame) || (gp != null && gp.selectButton.wasPressedThisFrame))
            {
                CycleCameraView();
            }

            bool online = Mode == MatchMode.OnlineHost || Mode == MatchMode.OnlineClient;
            bool pausePressed = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) ||
                                (gp != null && gp.startButton.wasPressedThisFrame);
            if (pausePressed && !MatchOver && !online && Mode != MatchMode.Demo) SetPaused(!IsPaused);

            // Keyboard and gamepad players can mash their way up too, not only touch/mouse.
            if (awaitingRebootTaps &&
                ((kb != null && (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame)) ||
                 (gp != null && gp.buttonSouth.wasPressedThisFrame)))
            {
                OnRebootTap();
            }

            // The client never simulates: the host's snapshots drive both robots.
            if (Mode == MatchMode.OnlineClient) return;
            if (!MatchActive || IsPaused) return;

            float dt = Time.deltaTime;
            playerFighter.TickCombat(dt);
            opponentFighter.TickCombat(dt);
            ResolveSpacing();

            if (!awaitingKnockdownRecovery && !roundEnding)
            {
                RoundTimer -= dt;
                if (RoundTimer <= 0f)
                {
                    RoundTimer = 0f;
                    StartCoroutine(HandleRoundTimeout());
                }
            }
        }

        public void CycleCameraView()
        {
            if (cameraController == null) return;
            var mode = cameraController.CycleMode();
            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.SaveData.cameraMode = (int)mode;
                gm.PersistSave();
            }
            fightHUD?.ShowBanner(mode == CombatCameraController.ViewMode.Broadcast ? "RINGSIDE CAM" : "CORNER CAM", 0.7f);
        }

        private void ClampFighter(FighterController f)
        {
            if (ringIsRound) f.ClampToCircle(ringRadius);
            else f.ClampToRing(ringHalfExtent);
        }

        /// <summary>Keeps both robots inside the ring and stops them walking through each other.</summary>
        private void ResolveSpacing()
        {
            if (playerFighter == null || opponentFighter == null) return;

            Vector3 a = playerFighter.transform.position;
            Vector3 b = opponentFighter.transform.position;
            Vector3 d = b - a;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < minFighterSeparation)
            {
                Vector3 n = dist > 0.0001f ? d / dist : playerFighter.transform.forward;
                float overlap = minFighterSeparation - dist;
                playerFighter.Push(-n * overlap * 0.5f);
                opponentFighter.Push(n * overlap * 0.5f);
            }

            ClampFighter(playerFighter);
            ClampFighter(opponentFighter);

            // If one fighter is pinned on the ropes the other one must not push through them.
            d = opponentFighter.transform.position - playerFighter.transform.position;
            d.y = 0f;
            dist = d.magnitude;
            if (dist < minFighterSeparation * 0.98f)
            {
                Vector3 n = dist > 0.0001f ? d / dist : playerFighter.transform.forward;
                float overlap = minFighterSeparation - dist;
                bool oppPinned = IsOnRopes(opponentFighter.transform.position);
                bool plyPinned = IsOnRopes(playerFighter.transform.position);
                if (oppPinned && !plyPinned) playerFighter.Push(-n * overlap);
                else if (plyPinned && !oppPinned) opponentFighter.Push(n * overlap);
                ClampFighter(playerFighter);
                ClampFighter(opponentFighter);
            }
        }

        private bool IsOnRopes(Vector3 p)
        {
            if (ringIsRound) return new Vector2(p.x, p.z).magnitude >= ringRadius - 0.02f;
            float e = ringHalfExtent - 0.02f;
            return Mathf.Abs(p.x) >= e || Mathf.Abs(p.z) >= e;
        }

        // ------------------------------------------------------------------ flow

        private void Banner(string text, float duration)
        {
            fightHUD?.ShowBanner(text, duration);
            net?.QueueBanner(text, duration);
        }

        /// <summary>Career fights only: the rival talks before the bell (ink story, awaited with UniTask).</summary>
        private UniTask PlayRivalTalk(string knotPrefix, bool flawless, bool knockout)
        {
            var gm = GameManager.Instance;
            if (Mode != MatchMode.Offline || gm == null || gm.IsQuickSparring || activeOpponentData == null) return UniTask.CompletedTask;
            bool rematch = gm.SaveData.completedOpponentIds.Contains(activeOpponentData.id);
            return RivalTalkUI.Play(RivalStory.Lines(knotPrefix, activeOpponentData.id, rematch, flawless, knockout));
        }

        private void ShowRivalQuote(bool playerWon, bool byKO, bool flawless)
        {
            var gm = GameManager.Instance;
            if (Mode != MatchMode.Offline || gm == null || gm.IsQuickSparring || activeOpponentData == null) return;
            bool rematch = gm.SaveData.completedOpponentIds.Contains(activeOpponentData.id);
            var lines = RivalStory.Lines(playerWon ? "win_" : "lose_", activeOpponentData.id, rematch, flawless, byKO);
            if (lines.Count > 0) fightHUD?.SetResultQuote(lines[0].speaker, lines[0].text);
        }

        private IEnumerator MatchFlowRoutine()
        {
            MatchActive = false;
            MatchOver = false;
            playerInput.inputEnabled = false;
            enemyAI.aiEnabled = false;
            if (demoAI != null) demoAI.aiEnabled = false;

            CurrentRound = 1;
            RoundTimer = roundDuration;

            if (playIntroCinematic && cameraController != null && Mode != MatchMode.Demo)
            {
                fightHUD?.SetCombatControlsVisible(false, false);
                AudioManager.Instance?.PlaySFX("sfx_crowd_cheer", 0.7f);
                yield return cameraController.PlayIntro(playerFighter, opponentFighter, f => fightHUD?.ShowFighterCard(f, f == playerFighter));
                fightHUD?.ShowFighterCard(null, false);
                yield return PlayRivalTalk("pre_", false, false).ToCoroutine();
                fightHUD?.SetCombatControlsVisible(true, false);
            }

            if (Mode == MatchMode.OnlineClient)
            {
                // the host announces rounds; we just hand over the controls
                playerInput.inputEnabled = true;
                yield break;
            }

            Banner($"ROUND {CurrentRound}", 1.1f);
            yield return new WaitForSeconds(1.1f);

            AudioManager.Instance?.PlaySFX("sfx_bell_single", 1f, 0.02f);
            Banner("FIGHT!", 0.85f);
            MatchActive = true;
            playerInput.inputEnabled = Mode != MatchMode.Demo;
            enemyAI.aiEnabled = Mode != MatchMode.OnlineHost;
            if (demoAI != null) demoAI.aiEnabled = true;

            if (Mode == MatchMode.Offline && GameManager.Instance != null && !GameManager.Instance.SaveData.tutorialCompleted)
            {
                fightHUD?.StartOnboardingTutorial(playerInput);
            }
        }

        // ------------------------------------------------------------------ feedback (also replayed on online clients)

        private void HandleAttackWhiffed(FighterController attacker, PunchType punch)
        {
            PlayWhiffFeedback(attacker, punch);
        }

        public void PlayWhiffFeedback(FighterController attacker, PunchType punch)
        {
            AudioManager.Instance?.PlaySFX("sfx_whoosh", 0.7f, 0.08f);
            if (attacker == playerFighter && vfxManager != null)
            {
                Vector3 pos = attacker.transform.position + attacker.transform.forward * 0.9f + Vector3.up * 1.5f;
                vfxManager.SpawnFloatingText(pos, "MISS", new Color(0.75f, 0.8f, 0.9f), 0.8f);
            }
        }

        private void HandleAttackLanded(FighterController attacker, FighterController defender, PunchType punch, HitResolution res)
        {
            PlayHitFeedback(attacker, defender, punch, res);
        }

        public void PlayHitFeedback(FighterController attacker, FighterController defender, PunchType punch, HitResolution res)
        {
            Vector3 hitPos = defender.Builder != null && defender.Builder.HeadPivot != null
                ? defender.Builder.HeadPivot.position + Vector3.up * 0.1f
                : defender.transform.position + Vector3.up * 1.5f;

            if (res.wasDodged)
            {
                AudioManager.Instance?.PlaySFX("sfx_dodge");
                vfxManager?.SpawnFloatingText(hitPos, "SLIP! COUNTER!", new Color(0.25f, 0.95f, 1f), 1.05f);
                return;
            }

            if (res.wasParried)
            {
                AudioManager.Instance?.PlaySFX("sfx_parry");
                CrowdController.Instance?.Excite(0.25f);
                vfxManager?.SpawnImpactSparks(hitPos, new Color(0.4f, 0.95f, 1f), 20);
                CombatFx.Instance.Parry(hitPos);
                vfxManager?.SpawnFloatingText(hitPos, "PARRY!", new Color(0.3f, 1f, 0.9f), 1.25f);
                vfxManager?.TriggerHitstop(0.08f, 0.05f);
                cameraController?.AddTrauma(0.35f, 3f);
                return;
            }

            if (res.wasBlocked)
            {
                AudioManager.Instance?.PlaySFX(res.brokeGuard ? "sfx_hit_heavy" : "sfx_block", 1f, 0.06f);
                vfxManager?.SpawnImpactSparks(hitPos, res.brokeGuard ? new Color(1f, 0.3f, 0.2f) : new Color(0.6f, 0.8f, 1f), 12);
                CombatFx.Instance.Block(hitPos, res.brokeGuard);
                vfxManager?.SpawnFloatingText(hitPos, res.brokeGuard ? "GUARD BREAK!" : $"BLOCK -{Mathf.RoundToInt(res.finalDamage)}",
                    res.brokeGuard ? new Color(1f, 0.35f, 0.2f) : new Color(0.75f, 0.85f, 1f), res.brokeGuard ? 1.25f : 0.85f);
                cameraController?.AddTrauma(res.brokeGuard ? 0.5f : 0.16f);
                if (res.brokeGuard) CrowdController.Instance?.Excite(0.3f);
                return;
            }

            bool isHeavy = res.wasCrit || res.wasCounter || punch == PunchType.Uppercut || punch == PunchType.Special1 || punch == PunchType.Special2;
            CrowdController.Instance?.Excite(isHeavy ? 0.32f : 0.08f);
            AudioManager.Instance?.PlaySFX(res.wasCrit ? "sfx_hit_crit" : (isHeavy ? "sfx_hit_heavy" : "sfx_hit_light"), 1f, 0.1f);
            if (punch == PunchType.Special1 || punch == PunchType.Special2) AudioManager.Instance?.PlaySFX("sfx_special", 0.9f);

            Color sparkCol = res.wasCrit ? new Color(1f, 0.85f, 0.15f) : (res.wasCounter ? new Color(0.2f, 0.95f, 1f) : new Color(1f, 0.55f, 0.15f));
            vfxManager?.SpawnImpactSparks(hitPos, sparkCol, isHeavy ? 32 : 16);
            if (punch == PunchType.Special1 || punch == PunchType.Special2) CombatFx.Instance.Special(hitPos, attacker.transform.position, sparkCol);
            else CombatFx.Instance.Hit(hitPos, sparkCol, isHeavy);

            string label = $"-{Mathf.RoundToInt(res.finalDamage)}";
            if (res.wasCounter) label = $"COUNTER! {label}";
            else if (res.wasCrit) label = $"CRIT! {label}";
            vfxManager?.SpawnFloatingText(hitPos, label, sparkCol, isHeavy ? 1.25f : 0.95f);

            if (isHeavy)
            {
                vfxManager?.TriggerHitstop(res.wasCrit ? 0.095f : 0.065f, 0.06f);
                cameraController?.AddTrauma(0.6f, 5f);
            }
            else
            {
                // A tiny freeze on every clean hit sells the impact without slowing the fight down.
                vfxManager?.TriggerHitstop(0.035f, 0.18f);
                cameraController?.AddTrauma(0.24f, 1.6f);
            }
        }

        private void HandleOverheated(FighterController fighter) => PlayOverheatFeedback(fighter);

        public void PlayOverheatFeedback(FighterController fighter)
        {
            AudioManager.Instance?.PlaySFX("sfx_overheat");
            Vector3 pos = fighter.transform.position + Vector3.up * 1.9f;
            vfxManager?.SpawnFloatingText(pos, "OVERHEAT!", new Color(1f, 0.4f, 0.2f), 1.1f);
        }

        public void PlayKnockdownFeedback()
        {
            AudioManager.Instance?.PlaySFX("sfx_ko_drop");
            AudioManager.Instance?.PlaySFX("sfx_crowd_cheer", 0.8f);
            CrowdController.Instance?.Excite(1f);
            cameraController?.AddTrauma(0.8f, 6f);
        }

        private void HandleFighterKnockedDown(FighterController downedFighter)
        {
            if (!MatchActive || MatchOver || awaitingKnockdownRecovery) return;
            PlayKnockdownFeedback();

            if (downedFighter.State == FighterState.KO)
            {
                StartCoroutine(FinishMatchRoutine(downedFighter != playerFighter, true));
            }
            else
            {
                StartCoroutine(KnockdownCountRoutine(downedFighter));
            }
        }

        private void SetCombatInput(bool enabled)
        {
            playerInput.inputEnabled = enabled && Mode != MatchMode.Demo;
            enemyAI.aiEnabled = enabled && Mode != MatchMode.OnlineHost && Mode != MatchMode.OnlineClient;
            if (demoAI != null) demoAI.aiEnabled = enabled;
            if (!enabled)
            {
                playerFighter.SetMoveDirection(Vector3.zero);
                opponentFighter.SetMoveDirection(Vector3.zero);
            }
        }

        private IEnumerator KnockdownCountRoutine(FighterController downed)
        {
            awaitingKnockdownRecovery = true;
            SetCombatInput(false);

            Banner("KNOCKDOWN!", 1.2f);
            yield return new WaitForSeconds(1.0f);

            // Only the local human mashes REBOOT; AI, demo and the remote player get a referee count.
            if (downed == playerFighter && Mode == MatchMode.Offline)
            {
                knockdownTapProgress = 0;
                fightHUD?.ShowRebootPanel(true, 0f);
                float count = 10f;
                awaitingRebootTaps = true;
                while (count > 0f && knockdownTapProgress < KnockdownTapsRequired)
                {
                    if (!IsPaused) count -= Time.deltaTime * 1.25f;
                    fightHUD?.UpdateRebootTimer(Mathf.CeilToInt(count), (float)knockdownTapProgress / KnockdownTapsRequired);
                    yield return null;
                }
                awaitingRebootTaps = false;
                fightHUD?.ShowRebootPanel(false, 0f);

                if (knockdownTapProgress >= KnockdownTapsRequired)
                {
                    downed.RecoverFromKnockdown(0.32f);
                    Banner("REBOOTED!", 0.9f);
                    yield return new WaitForSeconds(0.9f);
                }
                else
                {
                    // Count ran out: the player is out. ForceKO does not raise OnKnockedDown,
                    // so the result is recorded exactly once.
                    downed.ForceKO();
                    awaitingKnockdownRecovery = false;
                    StartCoroutine(FinishMatchRoutine(false, true));
                    yield break;
                }
            }
            else
            {
                for (int c = 1; c <= 4; c++)
                {
                    Banner($"COUNT: {c}", 0.55f);
                    yield return new WaitForSeconds(0.55f);
                }
                downed.RecoverFromKnockdown(0.30f);
                Banner(downed == playerFighter ? "BACK ON YOUR FEET!" : "OPPONENT UP!", 0.85f);
                yield return new WaitForSeconds(0.85f);
            }

            awaitingKnockdownRecovery = false;
            if (!MatchOver) SetCombatInput(true);
        }

        public void OnRebootTap()
        {
            if (!awaitingKnockdownRecovery || IsPaused) return;
            knockdownTapProgress++;
            AudioManager.Instance?.PlaySFX("sfx_ui_click", 0.9f);
        }

        private IEnumerator HandleRoundTimeout()
        {
            roundEnding = true;
            MatchActive = false;
            SetCombatInput(false);
            AudioManager.Instance?.PlaySFX("sfx_bell_single");

            if (CurrentRound < 3)
            {
                Banner($"END OF ROUND {CurrentRound}", 1.4f);
                yield return new WaitForSeconds(1.5f);
                CurrentRound++;
                RoundTimer = roundDuration;
                playerFighter.ResetForNewRound(false);
                opponentFighter.ResetForNewRound(false);
                PlaceFightersAtStart();
                Banner($"ROUND {CurrentRound}", 1.0f);
                yield return new WaitForSeconds(1.0f);
                AudioManager.Instance?.PlaySFX("sfx_bell_single");
                Banner("FIGHT!", 0.7f);
                roundEnding = false;
                MatchActive = true;
                SetCombatInput(true);
            }
            else
            {
                float pPct = playerFighter.CurrentHp / playerFighter.MaxHp;
                float oPct = opponentFighter.CurrentHp / opponentFighter.MaxHp;
                // Knockdowns count against you on the judges' cards.
                pPct -= playerFighter.KnockdownCount * 0.1f;
                oPct -= opponentFighter.KnockdownCount * 0.1f;
                bool playerWon = pPct >= oPct;
                Banner("TIME UP! DECISION...", 1.5f);
                yield return new WaitForSeconds(1.5f);
                StartCoroutine(FinishMatchRoutine(playerWon, false));
            }
        }

        private IEnumerator FinishMatchRoutine(bool playerWon, bool byKO)
        {
            if (MatchOver) yield break;
            MatchOver = true;
            MatchActive = false;
            awaitingKnockdownRecovery = false;
            SetCombatInput(false);
            fightHUD?.SetCombatControlsVisible(false);
            net?.QueueResult(playerWon, byKO);

            var winner = playerWon ? playerFighter : opponentFighter;
            var loser = playerWon ? opponentFighter : playerFighter;

            if (byKO)
            {
                AudioManager.Instance?.PlaySFX("sfx_bell_ko");
                CrowdController.Instance?.Excite(1f);
                Banner("K.O.!", 2.2f);
                // Cinematic knockout: slow motion while the camera orbits the fallen robot.
                vfxManager?.CancelHitstop();
                CombatFx.Instance.Knockout(loser.transform.position + Vector3.up * 1.4f);
                Time.timeScale = 0.3f;
                if (cameraController != null) StartCoroutine(cameraController.PlayKnockout(winner, loser, 2.4f));
            }
            else
            {
                Banner(playerWon ? "DECISION WIN!" : "DEFEAT", 1.5f);
            }

            winner.SetVictoryPose();
            if (playerWon || Mode == MatchMode.Demo) AudioManager.Instance?.PlaySFX("sfx_crowd_cheer");

            // Keep animating the end poses while the banner plays (simulation time follows the slow motion).
            float t = 0f;
            while (t < 2.4f)
            {
                float dt = CinemaTime.Delta;
                t += dt;
                if (t > 1.3f) Time.timeScale = Mathf.MoveTowards(Time.timeScale, 1f, dt * 1.5f);
                playerFighter.TickCombat(dt * Time.timeScale);
                opponentFighter.TickCombat(dt * Time.timeScale);
                yield return null;
            }
            Time.timeScale = 1f;

            if (Mode == MatchMode.Demo) yield break;

            int stars = 0;
            if (playerWon)
            {
                float hpPct = playerFighter.CurrentHp / playerFighter.MaxHp;
                stars = hpPct >= 0.65f ? 3 : (hpPct >= 0.30f ? 2 : 1);
            }
            RecordAndShowResult(playerWon, byKO, stars);
        }

        private void RecordAndShowResult(bool playerWon, bool byKO, int stars)
        {
            int scrapEarned = 0;
            int shardsEarned = 0;
            bool unlockedNext = false;
            var gm = GameManager.Instance;
            if (gm != null)
            {
                bool online = Mode == MatchMode.OnlineHost || Mode == MatchMode.OnlineClient;
                var opp = online || gm.IsQuickSparring ? null : activeOpponentData;
                bool wasCompleted = opp != null && gm.SaveData.completedOpponentIds.Contains(opp.id);
                gm.Progression.RecordMatchResult(playerWon, byKO, stars, opp, out scrapEarned, out shardsEarned);
                gm.PersistSave();
                // Beating the final champion unlocks nobody, so don't announce a new opponent.
                unlockedNext = playerWon && opp != null && !wasCompleted &&
                    gm.Database.opponents.Exists(o => o != null &&
                        (o.leagueIndex > opp.leagueIndex ||
                         (o.leagueIndex == opp.leagueIndex && o.matchIndex > opp.matchIndex)));
            }

            fightHUD?.ShowResultPanel(playerWon, byKO, stars, scrapEarned, shardsEarned, unlockedNext);
            ShowRivalQuote(playerWon, byKO, stars >= 3);
        }

        // ------------------------------------------------------------------ online client hooks

        /// <summary>Client: mirrors the host's round clock.</summary>
        public void ClientSync(int round, float timer, bool active)
        {
            if (Mode != MatchMode.OnlineClient) return;
            CurrentRound = Mathf.Max(1, round);
            RoundTimer = timer;
            MatchActive = active;
        }

        /// <summary>Client: the host decided the match.</summary>
        public void ClientFinish(bool won, bool byKO)
        {
            if (MatchOver) return;
            MatchOver = true;
            MatchActive = false;
            playerInput.inputEnabled = false;
            StartCoroutine(ClientFinishRoutine(won, byKO));
        }

        private IEnumerator ClientFinishRoutine(bool won, bool byKO)
        {
            fightHUD?.SetCombatControlsVisible(false);
            if (byKO)
            {
                AudioManager.Instance?.PlaySFX("sfx_bell_ko");
                CrowdController.Instance?.Excite(1f);
                if (cameraController != null)
                    yield return cameraController.PlayKnockout(won ? playerFighter : opponentFighter, won ? opponentFighter : playerFighter, 2.4f);
            }
            else
            {
                yield return new WaitForSecondsRealtime(1.5f);
            }
            if (won) AudioManager.Instance?.PlaySFX("sfx_crowd_cheer");
            float hpPct = playerFighter.CurrentHp / Mathf.Max(1f, playerFighter.MaxHp);
            RecordAndShowResult(won, byKO, won ? (hpPct >= 0.65f ? 3 : (hpPct >= 0.30f ? 2 : 1)) : 0);
        }

        /// <summary>The other player disconnected: end the fight cleanly.</summary>
        public void HandleConnectionLost(string reason)
        {
            if (connectionLostHandled) return;
            connectionLostHandled = true;
            fightHUD?.ShowBanner("CONNECTION LOST", 3f);
            if (!MatchOver)
            {
                MatchOver = true;
                MatchActive = false;
                playerInput.inputEnabled = false;
                StartCoroutine(ReturnToMenuAfter(3f));
            }
        }

        private IEnumerator ReturnToMenuAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            GameManager.Instance?.LoadMainMenu();
        }

        public void SetPaused(bool paused)
        {
            if (MatchOver && paused) return;
            if (paused && (Mode == MatchMode.OnlineHost || Mode == MatchMode.OnlineClient)) return;
            IsPaused = paused;
            vfxManager?.CancelHitstop();
            Time.timeScale = paused ? 0f : 1f;
            if (paused)
            {
                playerFighter?.SetGuardHeld(false);
                playerFighter?.SetMoveDirection(Vector3.zero);
            }
            fightHUD?.ShowPausePanel(paused);
        }
    }
}
