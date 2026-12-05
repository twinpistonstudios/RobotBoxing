using System;
using IronKnuckle.Core;
using IronKnuckle.Data;
using IronKnuckle.Robot;
using UnityEngine;

namespace IronKnuckle.Combat
{
    [RequireComponent(typeof(RobotBuilder))]
    [RequireComponent(typeof(RobotVisualController))]
    public class FighterController : MonoBehaviour
    {
        public string FighterName { get; private set; }
        public bool IsPlayer { get; private set; }
        public RobotStats Stats { get; private set; }
        public WeightClass RigWeightClass { get; private set; }

        public const float CombatHpPacingMultiplier = 1.65f;

        public float CurrentHp { get; private set; }
        public float MaxHp
        {
            get
            {
                float mutMult = ActiveMutator == UndergroundMutator.IronEndurance ? 1.25f : 1f;
                return Mathf.Max(1f, Stats.maxHp * CombatHpPacingMultiplier * Mathf.Max(1f, SkillModifiers.maxHpMult) * mutMult);
            }
        }
        public float CurrentStamina { get; private set; }
        public float MaxStamina => Mathf.Max(20f, Stats.stamina);
        public float GuardStability { get; private set; }
        public float MaxGuardStability
        {
            get
            {
                float baseG = (RigWeightClass == WeightClass.Heavy ? 115f : 100f) + SkillModifiers.guardStabilityBonus;
                return ActiveMutator == UndergroundMutator.NoGuardBrawl ? baseG * 0.45f : baseG;
            }
        }
        public float Overdrive { get; private set; }
        public int ComboCount { get; private set; }
        public int KnockdownCount { get; private set; }
        public bool IsOverheated { get; private set; }

        public FusionCalibrationInfo FusionInfo { get; private set; } = new FusionCalibrationInfo { speedMultiplier = 1f, dodgeMultiplier = 1f, staminaRegenMultiplier = 1f };
        public bool IsAcrobaticRig => FusionInfo.allowsAcrobaticRoll;
        public UndergroundMutator ActiveMutator { get; set; } = UndergroundMutator.None;

        // Localized Chassis Armor Integrity (0..100%)
        public float HeadArmor { get; private set; } = 100f;
        public float TorsoArmor { get; private set; } = 100f;
        public float ArmsArmor { get; private set; } = 100f;

        public FighterState State { get; private set; } = FighterState.Idle;
        public PunchType ActivePunch { get; private set; }
        public bool HasCounterWindow => counterWindowTimer > 0f;
        public float StateProgress => stateDuration > 0.001f ? Mathf.Clamp01(stateTimer / stateDuration) : 0f;

        public CombatAbilityData Special1 { get; private set; }
        public CombatAbilityData Special2 { get; private set; }
        public CombatAbilityData PassiveMod { get; private set; }
        public PartSignatureDef EquippedSignature { get; private set; }
        public CombatSkillModifiers SkillModifiers { get; private set; } = CombatSkillModifiers.Identity;
        public float SignatureCooldownRemaining { get; private set; }
        public float AntiSpamHeat => Mathf.Clamp01(Mathf.Max(0, rapidChainCount - 2) / 4f);
        public int RapidChainCount => rapidChainCount;

        public RobotBuilder Builder { get; private set; }
        public RobotVisualController Visuals { get; private set; }
        public FighterController Opponent { get; set; }
        public Transform CameraBasisTransform { get; set; }

        public Vector2 MoveInput { get; set; }
        public bool IsLockedOn { get; set; }
        public bool IsDashing => dashTimer > 0f;
        public bool IsDashInvulnerable => dashTimer > 0.05f;
        public bool HasHyperArmor => ActivePunch == PunchType.PartSignature
            && EquippedSignature != null
            && EquippedSignature.grantsHyperArmor
            && (State == FighterState.Windup || State == FighterState.StrikeActive);
        public float CurrentMoveSpeedNormalized { get; private set; }
        public Vector3 CurrentWorldVelocity { get; private set; }
        public Vector2 LocalVelocityNormalized { get; private set; }
        public float MovementSpeedMultiplier { get; set; } = 1f;
        public float DistanceToOpponent => Opponent != null
            ? Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(Opponent.transform.position.x, 0f, Opponent.transform.position.z))
            : 99f;
        public int DamageTier { get { float pct = MaxHp > 0f ? CurrentHp / MaxHp : 1f; return pct < 0.28f ? 2 : (pct < 0.55f ? 1 : 0); } }
        public float HypeStaminaRegenMult { get; set; } = 1f;
        public float HypeOverdriveMult { get; set; } = 1f;

        public const float RingBoundary = 6.0f;
        public const float MinSeparation = 1.38f;
        private const float InputBufferWindow = 0.26f;

        public event Action<FighterController, PunchType> OnPunchSwung;
        public event Action<FighterController, FighterController, PunchType, HitResolution> OnAttackLanded;
        public event Action<FighterController> OnKnockedDown;
        public event Action<FighterController> OnOverheated;
        public event Action<FighterController> OnFighterDashed;
        public event Action<FighterController, float> OnWallSlam;
        public event Action<FighterController, FighterController> OnPerfectSlip;

        private float stateTimer;
        private float stateDuration = 0.25f;
        private float guardEnterTime = -10f;
        private float counterWindowTimer;
        private float overheatTimer;
        private bool strikeEvaluated;
        private bool strikeHitTarget;
        private bool wantGuardHeld;
        private float windupOverride = -1f;
        private float pendingChargeMult = 1f;
        private PunchFrameProfile activeProfile;

        // Grounded physics momentum / knockback slide
        private Vector3 knockbackVelocity;
        private bool pendingSlideCanWallSlam;

        // Anti-spam discipline
        private int rapidChainCount;
        private float rapidChainDecayTimer;

        // 360-degree Hydraulic Thruster Dash
        private Vector3 dashDir;
        private float dashTimer;
        private float dashCooldownTimer;

        // Input buffer & cancel windows
        private bool hasBufferedInput;
        private bool bufferedIsSlip;
        private bool bufferedSlipLeft;
        private PunchType bufferedPunch;
        private float bufferedChargeMult = 1f;
        private float bufferTimer;

        // Named 3-hit boxing combo finisher tracking
        private readonly PunchType[] recentLanded = new PunchType[3];
        private int recentCount;
        private float comboChainTimer;

        // Cornerman between-round buffs
        private float roundAtkMult = 1f;
        private float roundStamRegenBonus;
        private Vector3 currentMoveVelocity;

        public void InitializeFighter(
            string fighterName,
            bool isPlayer,
            RobotStats stats,
            CombatAbilityData special1,
            CombatAbilityData special2,
            CombatAbilityData passive)
        {
            FighterName = fighterName;
            IsPlayer = isPlayer;
            Stats = stats;
            RigWeightClass = ProgressionService.GetWeightClass(stats);
            Special1 = special1;
            Special2 = special2;
            PassiveMod = passive;
            if (SkillModifiers.maxHpMult <= 0f) SkillModifiers = CombatSkillModifiers.Identity;

            CurrentHp = MaxHp;
            CurrentStamina = MaxStamina;
            GuardStability = MaxGuardStability;
            HeadArmor = 100f;
            TorsoArmor = 100f;
            ArmsArmor = 100f;
            Overdrive = 0f;
            ComboCount = 0;
            KnockdownCount = 0;
            IsOverheated = false;
            HypeStaminaRegenMult = 1f;
            HypeOverdriveMult = 1f;
            MovementSpeedMultiplier = 1f;
            roundAtkMult = 1f;
            roundStamRegenBonus = 0f;
            currentMoveVelocity = Vector3.zero;
            knockbackVelocity = Vector3.zero;
            pendingSlideCanWallSlam = false;
            dashTimer = 0f;
            dashCooldownTimer = 0f;
            SignatureCooldownRemaining = 0f;
            rapidChainCount = 0;
            rapidChainDecayTimer = 0f;
            recentCount = 0;
            hasBufferedInput = false;
            pendingChargeMult = 1f;
            State = FighterState.Idle;

            Builder = GetComponent<RobotBuilder>();
            Visuals = GetComponent<RobotVisualController>();
            Visuals.Initialize(false);
            if (EquippedSignature != null) Visuals.SetActiveSignature(EquippedSignature.effectKind);
            Visuals.SetCombatPose(FighterState.Idle, PunchType.LeftJab, 0f, 0.2f);
        }

        public void ConfigurePartSignatureAndSkills(PartSignatureDef signature, CombatSkillModifiers skillMods)
        {
            EquippedSignature = signature;
            SkillModifiers = skillMods.maxHpMult > 0f ? skillMods : CombatSkillModifiers.Identity;
            CurrentHp = MaxHp;
            GuardStability = MaxGuardStability;
            if (Visuals != null && signature != null)
            {
                Visuals.SetActiveSignature(signature.effectKind);
            }
        }

        public void ConfigureFusionCalibration(FusionCalibrationInfo fusion)
        {
            FusionInfo = fusion.speedMultiplier > 0f
                ? fusion
                : new FusionCalibrationInfo { speedMultiplier = 1f, dodgeMultiplier = 1f, staminaRegenMultiplier = 1f };
            if (Visuals != null)
            {
                Visuals.IsAcrobaticRig = FusionInfo.allowsAcrobaticRoll;
            }
        }

        public void ResetForNewRound(bool fullHealth = false)
        {
            if (fullHealth)
            {
                CurrentHp = MaxHp;
                HeadArmor = 100f;
                TorsoArmor = 100f;
                ArmsArmor = 100f;
            }
            else
            {
                CurrentHp = Mathf.Min(MaxHp, CurrentHp + MaxHp * 0.12f);
            }

            CurrentStamina = MaxStamina;
            GuardStability = MaxGuardStability;
            IsOverheated = false;
            ComboCount = 0;
            recentCount = 0;
            rapidChainCount = 0;
            rapidChainDecayTimer = 0f;
            counterWindowTimer = 0f;
            hasBufferedInput = false;
            wantGuardHeld = false;
            roundAtkMult = 1f;
            roundStamRegenBonus = 0f;
            currentMoveVelocity = Vector3.zero;
            knockbackVelocity = Vector3.zero;
            pendingSlideCanWallSlam = false;
            dashTimer = 0f;
            SignatureCooldownRemaining = 0f;
            pendingChargeMult = 1f;
            SetState(FighterState.Idle, 0.2f);
        }

        public void ApplyRoundTactic(float hpHealFraction, float bonusOverdrive, float attackMultiplier, float staminaRegenBonus)
        {
            if (hpHealFraction > 0f)
                CurrentHp = Mathf.Min(MaxHp, CurrentHp + MaxHp * hpHealFraction);
            GuardStability = MaxGuardStability;
            HeadArmor = Mathf.Min(100f, HeadArmor + 25f);
            TorsoArmor = Mathf.Min(100f, TorsoArmor + 25f);
            ArmsArmor = Mathf.Min(100f, ArmsArmor + 25f);
            if (bonusOverdrive > 0f) AddOverdrive(bonusOverdrive);
            roundAtkMult = Mathf.Max(1f, attackMultiplier);
            roundStamRegenBonus = Mathf.Max(0f, staminaRegenBonus);
        }

        public void RecoverFromKnockdown(float healthFraction = 0.28f)
        {
            CurrentHp = Mathf.Max(20f, MaxHp * healthFraction);
            CurrentStamina = MaxStamina * 0.85f;
            GuardStability = MaxGuardStability;
            IsOverheated = false;
            wantGuardHeld = false;
            currentMoveVelocity = Vector3.zero;
            knockbackVelocity = Vector3.zero;
            pendingSlideCanWallSlam = false;
            dashTimer = 0f;
            SetState(FighterState.Idle, 0.25f);
        }

        public void SetVictoryPose()
        {
            wantGuardHeld = false;
            knockbackVelocity = Vector3.zero;
            SetState(FighterState.Victory, 1.0f);
        }

        public bool CanAct()
        {
            return State == FighterState.Idle || State == FighterState.Guarding || State == FighterState.Recovery;
        }

        private bool CanActOrHitCancel()
        {
            if (CanAct()) return true;
            // Strict cancel: only after a strike has actually connected (no whiff-cancel button mashing!)
            return State == FighterState.StrikeActive && strikeEvaluated && strikeHitTarget && stateTimer >= stateDuration * 0.78f;
        }

        public bool CanUsePartSignature()
        {
            if (EquippedSignature == null) return false;
            if (IsOverheated || SignatureCooldownRemaining > 0f) return false;
            if (Overdrive < EquippedSignature.overdriveCost) return false;
            if (CurrentStamina < EquippedSignature.staminaCost * 0.5f) return false;
            return CanActOrHitCancel();
        }

        public bool TryUsePartSignature()
        {
            if (EquippedSignature == null || SignatureCooldownRemaining > 0f) return false;
            return RequestPunch(PunchType.PartSignature, 1f);
        }

        public bool TryDash(Vector2 inputDir)
        {
            if (IsOverheated || dashCooldownTimer > 0f || State == FighterState.KO || State == FighterState.KnockedDown || State == FighterState.Stunned)
                return false;
            if (CurrentStamina < 12f) return false;

            wantGuardHeld = false;
            rapidChainCount = 0;
            CurrentStamina -= 12f;
            Vector3 basisForward = GetMovementForwardBasis();
            Vector3 basisRight = Vector3.Cross(Vector3.up, basisForward).normalized;
            Vector3 desired = inputDir.sqrMagnitude > 0.04f
                ? (basisForward * inputDir.y + basisRight * inputDir.x).normalized
                : (Opponent != null ? -(Opponent.transform.position - transform.position).normalized : -transform.forward);
            desired.y = 0f;
            if (desired.sqrMagnitude < 0.001f) desired = -transform.forward;

            dashDir = desired.normalized;
            dashTimer = 0.22f;
            float baseCd = RigWeightClass == WeightClass.Light ? 0.85f : (RigWeightClass == WeightClass.Medium ? 1.05f : 1.30f);
            dashCooldownTimer = baseCd * Mathf.Max(0.55f, SkillModifiers.dashCooldownMult);
            OnFighterDashed?.Invoke(this);
            return true;
        }

        public bool RequestPunch(PunchType punch, float chargeMult = 1f)
        {
            if (punch == PunchType.PartSignature)
            {
                if (EquippedSignature == null || SignatureCooldownRemaining > 0f) return false;
            }

            if (CanActOrHitCancel())
            {
                hasBufferedInput = false;
                return TryStartPunch(punch, -1f, chargeMult);
            }
            hasBufferedInput = true;
            bufferedIsSlip = false;
            bufferedPunch = punch;
            bufferedChargeMult = chargeMult;
            bufferTimer = InputBufferWindow;
            return true;
        }

        public bool RequestSlip(bool left)
        {
            if (CanAct() || State == FighterState.Guarding)
            {
                hasBufferedInput = false;
                return TrySlip(left);
            }
            hasBufferedInput = true;
            bufferedIsSlip = true;
            bufferedSlipLeft = left;
            bufferTimer = InputBufferWindow;
            return true;
        }

        public void SetGuardHeld(bool held)
        {
            wantGuardHeld = held;
            if (held && (State == FighterState.Idle || State == FighterState.Recovery))
            {
                rapidChainCount = Mathf.Max(0, rapidChainCount - 1);
                guardEnterTime = Time.time;
                SetState(FighterState.Guarding, 0.2f);
            }
            else if (!held && State == FighterState.Guarding)
            {
                SetState(FighterState.Idle, 0.15f);
            }
        }

        public bool TrySlip(bool left)
        {
            if (IsOverheated || (!CanAct() && State != FighterState.Guarding)) return false;
            float stamCost = IsAcrobaticRig ? 8f : 10f;
            if (CurrentStamina < stamCost) return false;

            wantGuardHeld = false;
            rapidChainCount = 0;
            CurrentStamina -= stamCost;
            float baseDur = IsAcrobaticRig ? 0.42f : 0.34f;
            float dodgeScale = FusionInfo.dodgeMultiplier > 0.1f ? (1f / Mathf.Clamp(FusionInfo.dodgeMultiplier, 0.55f, 1.15f)) : 1f;
            SetState(left ? FighterState.SlipLeft : FighterState.SlipRight, Mathf.Clamp(baseDur * (IsAcrobaticRig ? 1f : dodgeScale), 0.28f, 0.48f));
            if (IsAcrobaticRig) OnFighterDashed?.Invoke(this);
            return true;
        }

        public bool TryStartPunch(PunchType punch, float customWindup = -1f, float chargeMult = 1f)
        {
            if (!CanActOrHitCancel()) return false;

            PartSignatureDef sig = punch == PunchType.PartSignature ? EquippedSignature : null;
            if (punch == PunchType.PartSignature)
            {
                if (sig == null || IsOverheated || SignatureCooldownRemaining > 0f) return false;
                if (Overdrive < sig.overdriveCost) return false;
                float sigStam = Mathf.Max(6f, sig.staminaCost);
                if (CurrentStamina < sigStam * 0.5f) return false;
                Overdrive -= sig.overdriveCost;
                CurrentStamina = Mathf.Max(0f, CurrentStamina - sigStam);
                SignatureCooldownRemaining = sig.cooldown;
                rapidChainCount = 0;
                if (sig.selfGuardRestore > 0f)
                    GuardStability = Mathf.Min(MaxGuardStability, GuardStability + sig.selfGuardRestore);
                if (sig.selfHealPct > 0f)
                    CurrentHp = Mathf.Min(MaxHp, CurrentHp + MaxHp * sig.selfHealPct);
                if (sig.selfOverdriveGain > 0f)
                    AddOverdrive(sig.selfOverdriveGain);
                if (Visuals != null) Visuals.SetActiveSignature(sig.effectKind);
            }
            else if (punch == PunchType.Special1 || punch == PunchType.Special2)
            {
                var ab = punch == PunchType.Special1 ? Special1 : Special2;
                float cost = ab != null ? ab.overdriveCost : 50f;
                if (Overdrive < cost) return false;
                Overdrive -= cost;
                rapidChainCount = 0;
            }
            else
            {
                if (IsOverheated) return false;
                rapidChainCount++;
                rapidChainDecayTimer = 1.25f;

                int extraMash = Mathf.Max(0, rapidChainCount - 3);
                float spamPenalty = 1f + extraMash * 0.24f * (1f - SkillModifiers.antiSpamReduction);
                float stamCost = CombatCalculator.GetPunchStaminaCost(punch) * spamPenalty;
                CurrentStamina -= stamCost;
                if (CurrentStamina <= 0f)
                {
                    CurrentStamina = 0f;
                    TriggerOverheat();
                }
            }

            wantGuardHeld = false;
            ActivePunch = punch;
            activeProfile = CombatCalculator.GetPunchFrameProfile(punch, Stats.speed, sig);
            strikeEvaluated = false;
            strikeHitTarget = false;
            windupOverride = customWindup;
            pendingChargeMult = Mathf.Clamp(chargeMult, 1f, 1.60f);

            int windupMash = Mathf.Max(0, rapidChainCount - 3);
            float spamWindupMult = (punch == PunchType.PartSignature || punch == PunchType.Special1 || punch == PunchType.Special2)
                ? 1f
                : (1f + windupMash * 0.10f * (1f - SkillModifiers.antiSpamReduction));
            float windup = (customWindup > 0f ? customWindup : activeProfile.windup) * spamWindupMult;
            SetState(FighterState.Windup, windup);
            return true;
        }

        private void TriggerOverheat()
        {
            IsOverheated = true;
            overheatTimer = 1.65f;
            rapidChainCount = 0;
            OnOverheated?.Invoke(this);
        }

        public void TickCombat(float dt)
        {
            if (State == FighterState.KO || State == FighterState.Victory || State == FighterState.KnockedDown)
            {
                stateTimer += dt;
                Visuals?.SetCombatPose(State, ActivePunch, StateProgress, stateDuration);
                return;
            }

            if (counterWindowTimer > 0f) counterWindowTimer = Mathf.Max(0f, counterWindowTimer - dt);
            if (dashCooldownTimer > 0f) dashCooldownTimer = Mathf.Max(0f, dashCooldownTimer - dt);
            if (SignatureCooldownRemaining > 0f) SignatureCooldownRemaining = Mathf.Max(0f, SignatureCooldownRemaining - dt);

            if (rapidChainCount > 0)
            {
                rapidChainDecayTimer -= dt;
                if (rapidChainDecayTimer <= 0f) rapidChainCount = 0;
            }
            if (recentCount > 0)
            {
                comboChainTimer -= dt;
                if (comboChainTimer <= 0f) recentCount = 0;
            }
            if (hasBufferedInput)
            {
                bufferTimer -= dt;
                if (bufferTimer <= 0f) hasBufferedInput = false;
            }

            UpdateRingMovementAndFacing(dt);

            if (IsOverheated)
            {
                overheatTimer -= dt;
                if (overheatTimer <= 0f)
                {
                    IsOverheated = false;
                    CurrentStamina = MaxStamina * 0.5f;
                }
            }
            else if (State == FighterState.Idle || State == FighterState.Guarding || State == FighterState.Recovery)
            {
                float mutStam = ActiveMutator == UndergroundMutator.TurboAgility ? 1.22f : 1f;
                float regen = (18f + (PassiveMod != null ? PassiveMod.passiveStaminaRegenBonus : 0f) + roundStamRegenBonus)
                    * SkillModifiers.staminaRegenMult
                    * HypeStaminaRegenMult
                    * Mathf.Max(0.5f, FusionInfo.staminaRegenMultiplier)
                    * mutStam
                    * (State == FighterState.Guarding ? 0.32f : (State == FighterState.Recovery ? 0.45f : 1f));
                CurrentStamina = Mathf.Min(MaxStamina, CurrentStamina + regen * dt);
                if (State == FighterState.Idle)
                {
                    GuardStability = Mathf.Min(MaxGuardStability, GuardStability + 15f * dt);
                }
            }

            stateTimer += dt;

            if (State == FighterState.Windup && stateTimer >= stateDuration)
            {
                float activeDur = activeProfile.active > 0.05f ? activeProfile.active : 0.16f;
                SetState(FighterState.StrikeActive, activeDur);
                OnPunchSwung?.Invoke(this, ActivePunch);
            }
            else if (State == FighterState.StrikeActive)
            {
                if (!strikeEvaluated && stateTimer >= stateDuration * 0.42f)
                {
                    strikeEvaluated = true;
                    EvaluateStrikeImpact();
                }
                if (stateTimer >= stateDuration)
                {
                    float recDur = activeProfile.recovery > 0.05f ? activeProfile.recovery : 0.20f;
                    // Whiffing an attack adds commitment recovery lag (discourages reckless spamming!)
                    if (!strikeHitTarget) recDur *= 1.25f;
                    SetState(FighterState.Recovery, recDur);
                }
            }
            else if (State == FighterState.Recovery || State == FighterState.SlipLeft || State == FighterState.SlipRight || State == FighterState.HitStun || State == FighterState.GuardBroken || State == FighterState.Stunned)
            {
                if (stateTimer >= stateDuration)
                {
                    if (wantGuardHeld)
                    {
                        guardEnterTime = Time.time;
                        SetState(FighterState.Guarding, 0.2f);
                    }
                    else
                    {
                        SetState(FighterState.Idle, 0.2f);
                    }
                }
            }

            if (hasBufferedInput)
            {
                if (bufferedIsSlip && (CanAct() || State == FighterState.Guarding))
                {
                    bool left = bufferedSlipLeft;
                    hasBufferedInput = false;
                    TrySlip(left);
                }
                else if (!bufferedIsSlip && CanActOrHitCancel())
                {
                    PunchType nextPunch = bufferedPunch;
                    float ch = bufferedChargeMult;
                    hasBufferedInput = false;
                    TryStartPunch(nextPunch, -1f, ch);
                }
            }

            Visuals?.SetMoveSpeed(CurrentMoveSpeedNormalized);
            Visuals?.SetMoveVelocity(LocalVelocityNormalized);
            Visuals?.SetCombatPose(State, ActivePunch, StateProgress, stateDuration);
        }

        private Vector3 GetMovementForwardBasis()
        {
            if (IsPlayer && !IsLockedOn && CameraBasisTransform != null)
            {
                Vector3 camFwd = CameraBasisTransform.forward;
                camFwd.y = 0f;
                if (camFwd.sqrMagnitude > 0.001f) return camFwd.normalized;
            }
            if (Opponent != null)
            {
                Vector3 toOpp = Opponent.transform.position - transform.position;
                toOpp.y = 0f;
                if (toOpp.sqrMagnitude > 0.001f) return toOpp.normalized;
            }
            return transform.forward;
        }

        private void UpdateRingMovementAndFacing(float dt)
        {
            if (Opponent == null)
            {
                CurrentMoveSpeedNormalized = 0f;
                LocalVelocityNormalized = Vector2.zero;
                currentMoveVelocity = Vector3.zero;
                if (knockbackVelocity.sqrMagnitude > 0.001f)
                {
                    Vector3 soloPos = transform.position + knockbackVelocity * dt;
                    soloPos.x = Mathf.Clamp(soloPos.x, -RingBoundary, RingBoundary);
                    soloPos.z = Mathf.Clamp(soloPos.z, -RingBoundary, RingBoundary);
                    soloPos.y = 0f;
                    transform.position = soloPos;
                    knockbackVelocity *= Mathf.Exp(-7.2f * dt);
                    if (knockbackVelocity.sqrMagnitude < 0.01f) knockbackVelocity = Vector3.zero;
                }
                return;
            }

            Vector3 flatToOpp = Opponent.transform.position - transform.position;
            flatToOpp.y = 0f;
            float dist = flatToOpp.magnitude;
            Vector3 oppForward = dist > 0.001f ? flatToOpp / dist : transform.forward;
            Vector3 oppRight = Vector3.Cross(Vector3.up, oppForward).normalized;

            Vector3 moveForwardBasis = GetMovementForwardBasis();
            Vector3 moveRightBasis = Vector3.Cross(Vector3.up, moveForwardBasis).normalized;

            Vector3 prevPos = transform.position;
            Vector3 pos = prevPos;
            float weightFactor = IsAcrobaticRig ? 1.18f : (RigWeightClass == WeightClass.Light ? 1.08f : (RigWeightClass == WeightClass.Heavy ? 0.90f : 1.0f));
            float mutSpeed = ActiveMutator == UndergroundMutator.TurboAgility ? 1.22f : 1f;
            float baseSpeed = (1.76f + Mathf.Clamp(Stats.speed, 0f, 110f) * 0.011f)
                * MovementSpeedMultiplier
                * SkillModifiers.moveSpeedMult
                * weightFactor
                * mutSpeed;
            float moveScale = State == FighterState.Idle ? 1f : (State == FighterState.Guarding ? 0.42f : (State == FighterState.Recovery ? 0.25f : 0f));

            Vector2 clampedInput = Vector2.ClampMagnitude(MoveInput, 1f);
            Vector3 desiredVel = Vector3.zero;
            if (moveScale > 0f && clampedInput.sqrMagnitude > 0.01f)
            {
                Vector3 moveDir = moveForwardBasis * clampedInput.y + moveRightBasis * clampedInput.x;
                desiredVel = moveDir * (baseSpeed * moveScale);
            }

            if (dashTimer > 0f)
            {
                dashTimer = Mathf.Max(0f, dashTimer - dt);
                pos += dashDir * ((IsAcrobaticRig ? 7.2f : 6.2f) * dt);
                currentMoveVelocity = dashDir * baseSpeed;
            }
            else
            {
                float accelRate = desiredVel.sqrMagnitude > currentMoveVelocity.sqrMagnitude ? 7.2f : 8.6f;
                currentMoveVelocity = Vector3.MoveTowards(currentMoveVelocity, desiredVel, accelRate * dt);
                pos += currentMoveVelocity * dt;
            }

            // Smooth physical knockback / stumble velocity decay
            if (knockbackVelocity.sqrMagnitude > 0.001f)
            {
                pos += knockbackVelocity * dt;
                knockbackVelocity *= Mathf.Exp(-7.0f * dt);
                if (knockbackVelocity.sqrMagnitude < 0.015f)
                {
                    knockbackVelocity = Vector3.zero;
                    pendingSlideCanWallSlam = false;
                }
                else if (pendingSlideCanWallSlam && (Mathf.Abs(pos.x) >= RingBoundary - 0.02f || Mathf.Abs(pos.z) >= RingBoundary - 0.02f))
                {
                    pendingSlideCanWallSlam = false;
                    TriggerCageWallSlam(pos);
                    pos = transform.position;
                }
            }

            bool faceOpponent = !IsPlayer || IsLockedOn || State != FighterState.Idle || currentMoveVelocity.sqrMagnitude < 0.08f;
            Vector3 desiredFacing = faceOpponent ? oppForward : currentMoveVelocity.normalized;
            desiredFacing.y = 0f;
            if (desiredFacing.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredFacing);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * (faceOpponent ? 10.5f : 7.5f)));
            }

            CurrentMoveSpeedNormalized = baseSpeed > 0.01f ? Mathf.Clamp01(currentMoveVelocity.magnitude / baseSpeed) : 0f;
            LocalVelocityNormalized = baseSpeed > 0.01f
                ? new Vector2(Vector3.Dot(currentMoveVelocity, oppRight), Vector3.Dot(currentMoveVelocity, oppForward)) / baseSpeed
                : Vector2.zero;

            float slipLatSpeed = IsAcrobaticRig ? 3.25f : 1.75f;
            if (State == FighterState.SlipLeft) pos -= oppRight * (slipLatSpeed * dt);
            else if (State == FighterState.SlipRight) pos += oppRight * (slipLatSpeed * dt);

            if ((State == FighterState.Windup || (State == FighterState.StrikeActive && StateProgress < 0.45f)) && dist > 1.55f && dist < 3.95f)
            {
                bool leapSig = ActivePunch == PunchType.PartSignature && EquippedSignature != null && (
                    EquippedSignature.effectKind == SignatureEffectKind.LeapHook
                    || EquippedSignature.effectKind == SignatureEffectKind.AeroDiveKick
                    || EquippedSignature.effectKind == SignatureEffectKind.TurboOverboost);
                float lungeMult = leapSig ? 3.15f : ((ActivePunch == PunchType.Special1 || ActivePunch == PunchType.Special2) ? 2.25f : 1.65f);
                pos += oppForward * (lungeMult * dt);
            }

            Vector3 afterToOpp = Opponent.transform.position - pos;
            afterToOpp.y = 0f;
            float afterDist = afterToOpp.magnitude;
            if (afterDist > 0.001f && afterDist < MinSeparation)
            {
                Vector3 pushDir = afterToOpp / afterDist;
                pos = Opponent.transform.position - pushDir * MinSeparation;
                pos.y = 0f;
            }
            else if (afterDist <= 0.001f && clampedInput.sqrMagnitude > 0.01f)
            {
                pos -= oppForward * (MinSeparation * 0.5f);
            }

            pos.x = Mathf.Clamp(pos.x, -RingBoundary, RingBoundary);
            pos.z = Mathf.Clamp(pos.z, -RingBoundary, RingBoundary);
            pos.y = 0f;
            CurrentWorldVelocity = dt > 0.0001f ? (pos - prevPos) / dt : Vector3.zero;
            transform.position = pos;
        }

        private void TriggerCageWallSlam(Vector3 rawPos)
        {
            if (State == FighterState.KO || State == FighterState.KnockedDown) return;
            Vector3 bounceDir = new Vector3(
                -Mathf.Sign(rawPos.x) * (Mathf.Abs(rawPos.x) >= RingBoundary - 0.12f ? 1f : 0f),
                0f,
                -Mathf.Sign(rawPos.z) * (Mathf.Abs(rawPos.z) >= RingBoundary - 0.12f ? 1f : 0f));
            Vector3 clamped = new Vector3(Mathf.Clamp(rawPos.x, -RingBoundary, RingBoundary), 0f, Mathf.Clamp(rawPos.z, -RingBoundary, RingBoundary));
            if (bounceDir.sqrMagnitude > 0.01f)
            {
                clamped += bounceDir.normalized * 0.45f;
                knockbackVelocity = bounceDir.normalized * 2.4f;
            }
            else
            {
                knockbackVelocity = Vector3.zero;
            }
            transform.position = clamped;
            float voltageMult = ActiveMutator == UndergroundMutator.HighVoltageRing ? 1.5f : 1f;
            float slamDmg = Mathf.Round(18f * (1f + SkillModifiers.wallSlamBonus) * voltageMult);
            CurrentHp = Mathf.Max(1f, CurrentHp - slamDmg);
            Visuals?.SetHitReaction(HitDirection.Center, 1.35f);
            SetState(FighterState.Stunned, 0.78f);
            OnWallSlam?.Invoke(this, slamDmg);
        }

        public void ApplyKnockback(Vector3 worldDir, float distance, bool canWallSlam = false)
        {
            if (worldDir.sqrMagnitude < 0.0001f || Mathf.Abs(distance) <= 0.001f) return;
            float resist = RigWeightClass == WeightClass.Heavy ? 0.78f : (RigWeightClass == WeightClass.Light ? 1.15f : 1.0f);
            Vector3 flat = new Vector3(worldDir.x, 0f, worldDir.z).normalized;

            // Negative distance = Hook Pull (a06 MEATHOOK YANK drags victim straight toward attacker!)
            if (distance < 0f)
            {
                float pullDist = -distance;
                Vector3 pullDir = -flat;
                knockbackVelocity = pullDir * (pullDist * 5.2f);
                pendingSlideCanWallSlam = false;
                Vector3 stepped = transform.position + pullDir * (pullDist * 0.35f);
                if (Opponent != null)
                {
                    Vector3 toOpp = Opponent.transform.position - stepped;
                    toOpp.y = 0f;
                    if (toOpp.magnitude < MinSeparation)
                    {
                        stepped = Opponent.transform.position - toOpp.normalized * MinSeparation;
                    }
                }
                stepped.x = Mathf.Clamp(stepped.x, -RingBoundary, RingBoundary);
                stepped.z = Mathf.Clamp(stepped.z, -RingBoundary, RingBoundary);
                stepped.y = 0f;
                transform.position = stepped;
                return;
            }

            float scaledDist = distance * resist;
            Vector3 joltPos = transform.position + flat * (scaledDist * 0.25f);
            Vector3 projectedPos = transform.position + flat * scaledDist;
            knockbackVelocity = flat * (scaledDist * 5.0f);
            pendingSlideCanWallSlam = canWallSlam;

            bool hitWall = canWallSlam && (
                Mathf.Abs(projectedPos.x) >= RingBoundary - 0.05f ||
                Mathf.Abs(projectedPos.z) >= RingBoundary - 0.05f);

            joltPos.x = Mathf.Clamp(joltPos.x, -RingBoundary, RingBoundary);
            joltPos.z = Mathf.Clamp(joltPos.z, -RingBoundary, RingBoundary);
            joltPos.y = 0f;
            transform.position = joltPos;

            if (hitWall)
            {
                pendingSlideCanWallSlam = false;
                TriggerCageWallSlam(projectedPos);
            }
        }

        private void EvaluateStrikeImpact()
        {
            if (Opponent == null || Opponent.State == FighterState.KO || Opponent.State == FighterState.KnockedDown) return;

            if (Opponent.IsDashInvulnerable)
            {
                Opponent.GrantCounterWindow(1.5f);
                Opponent.AddOverdrive(14f);
                ComboCount = 0;
                recentCount = 0;
                var dodgeRes = new HitResolution { wasDodged = true };
                OnAttackLanded?.Invoke(this, Opponent, ActivePunch, dodgeRes);
                return;
            }

            PartSignatureDef activeSig = ActivePunch == PunchType.PartSignature ? EquippedSignature : null;
            float reach = activeProfile.reach > 0.1f
                ? activeProfile.reach
                : ((ActivePunch == PunchType.Special1 || ActivePunch == PunchType.Special2) ? 3.05f : 2.65f);

            Vector3 flatDelta = Opponent.transform.position - transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;
            if (dist > reach)
            {
                ComboCount = 0;
                recentCount = 0;
                strikeHitTarget = false;
                // Whiffing an attack drains extra stamina so blind spam gasses out!
                if (!IsOverheated && ActivePunch != PunchType.Special1 && ActivePunch != PunchType.Special2)
                {
                    CurrentStamina = Mathf.Max(0f, CurrentStamina - 5f);
                }
                return;
            }

            strikeHitTarget = true;
            bool isSweetSpot = dist >= 1.50f && dist <= 2.25f;

            CombatAbilityData ab = null;
            if (ActivePunch == PunchType.Special1) ab = Special1;
            else if (ActivePunch == PunchType.Special2) ab = Special2;

            float finisherMult = 1f;
            float finisherOdBonus = 0f;
            string finisherName = null;
            if (recentCount >= 2)
            {
                PunchType p0 = recentLanded[recentCount - 2];
                PunchType p1 = recentLanded[recentCount - 1];
                bool hook0 = p0 == PunchType.LeftHook || p0 == PunchType.RightHook;
                bool hook1 = p1 == PunchType.LeftHook || p1 == PunchType.RightHook;
                bool hookCur = ActivePunch == PunchType.LeftHook || ActivePunch == PunchType.RightHook;

                if (p0 == PunchType.LeftJab && p1 == PunchType.RightCross && hookCur)
                {
                    finisherName = "1-2 HOOK BARRAGE!";
                    finisherMult = 1.22f;
                    finisherOdBonus = 8f;
                }
                else if (p0 == PunchType.LeftJab && p1 == PunchType.RightCross && ActivePunch == PunchType.Uppercut)
                {
                    finisherName = "RISING THUNDER!";
                    finisherMult = 1.28f;
                    finisherOdBonus = 12f;
                }
                else if (hook0 && hook1 && ActivePunch == PunchType.Uppercut)
                {
                    finisherName = "TITAN HAYMAKER!";
                    finisherMult = 1.30f;
                    finisherOdBonus = 12f;
                }
            }

            RobotStats effectiveStats = Stats;
            effectiveStats.attack *= roundAtkMult;

            ArmorZone zone = Opponent.State == FighterState.Guarding ? ArmorZone.Arms : CombatCalculator.GetHitZone(ActivePunch, activeSig);
            bool zoneCracked = (zone == ArmorZone.Head && Opponent.HeadArmor <= 35f)
                || (zone == ArmorZone.Torso && Opponent.TorsoArmor <= 35f)
                || (zone == ArmorZone.Arms && Opponent.ArmsArmor <= 35f);

            float parryWindowLimit = 0.25f + Opponent.SkillModifiers.parryWindowBonus;
            bool parryWindow = Opponent.State == FighterState.Guarding && (Time.time - Opponent.guardEnterTime <= parryWindowLimit);
            float passiveCounter = PassiveMod != null ? PassiveMod.passiveCounterDamageBonus : 0f;

            var res = CombatCalculator.ResolveHit(
                effectiveStats,
                Opponent.Stats,
                ActivePunch,
                Opponent.State,
                parryWindow,
                HasCounterWindow,
                ComboCount,
                Opponent.GuardStability,
                passiveCounter,
                UnityEngine.Random.value,
                ab,
                isSweetSpot,
                finisherMult,
                finisherName,
                pendingChargeMult,
                zoneCracked,
                SkillModifiers,
                activeSig);

            if (res.wasDodged)
            {
                Opponent.GrantCounterWindow(1.55f);
                Opponent.AddOverdrive(15f * Opponent.SkillModifiers.overdriveGainMult);
                Opponent.CurrentStamina = Mathf.Min(Opponent.MaxStamina, Opponent.CurrentStamina + 14f);
                // Attacker overcommits slightly when slipped cleanly
                ApplyKnockback(flatDelta.sqrMagnitude > 0.001f ? flatDelta : transform.forward, 0.35f, false);
                ComboCount = 0;
                recentCount = 0;
                OnPerfectSlip?.Invoke(Opponent, this);
                OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
                return;
            }

            if (res.wasParried)
            {
                Opponent.GrantCounterWindow(1.65f);
                Opponent.AddOverdrive(22f * Opponent.SkillModifiers.overdriveGainMult);
                Opponent.CurrentStamina = Mathf.Min(Opponent.MaxStamina, Opponent.CurrentStamina + 16f);
                ComboCount = 0;
                recentCount = 0;
                // Shove the attacker visibly backward into Stun!
                Visuals?.SetHitReaction(HitDirection.Center, 1.3f);
                ApplyKnockback(-(flatDelta.sqrMagnitude > 0.001f ? flatDelta : transform.forward), 1.35f, false);
                SetState(FighterState.Stunned, 0.90f);
                OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
                return;
            }

            if (HasCounterWindow)
            {
                counterWindowTimer = 0f;
                if (SkillModifiers.lifestealOnCounter > 0f)
                {
                    CurrentHp = Mathf.Min(MaxHp, CurrentHp + res.finalDamage * SkillModifiers.lifestealOnCounter);
                }
            }

            if (res.wasBlocked && !res.brokeGuard) recentCount = 0;
            else if (!string.IsNullOrEmpty(finisherName)) recentCount = 0;
            else
            {
                if (recentCount < 3) recentLanded[recentCount++] = ActivePunch;
                else
                {
                    recentLanded[0] = recentLanded[1];
                    recentLanded[1] = recentLanded[2];
                    recentLanded[2] = ActivePunch;
                }
                comboChainTimer = 1.45f;
            }

            ComboCount++;
            float baseOd = (ActivePunch == PunchType.Special1 || ActivePunch == PunchType.Special2 || ActivePunch == PunchType.PartSignature)
                ? 0f
                : (8f + Stats.overdriveGain * 0.25f + (isSweetSpot ? 5f : 0f) + finisherOdBonus);
            AddOverdrive(baseOd * HypeOverdriveMult * SkillModifiers.overdriveGainMult);

            bool isHeavy = pendingChargeMult >= 1.15f
                || !string.IsNullOrEmpty(finisherName)
                || res.wasCrit
                || res.wasCounter
                || ActivePunch == PunchType.LeftHook
                || ActivePunch == PunchType.RightHook
                || ActivePunch == PunchType.Uppercut
                || ActivePunch == PunchType.Special1
                || ActivePunch == PunchType.Special2
                || ActivePunch == PunchType.PartSignature;

            float kbDist = res.knockbackForce;
            float wear = activeSig != null ? activeSig.armorShred : (isHeavy ? 22f : 11f);
            bool crackedNow = Opponent.ApplyZoneArmorDamage(res.hitZone, wear);
            res.crackedArmor = crackedNow;

            Opponent.ApplyKnockback(flatDelta, kbDist, isHeavy && kbDist > 0f);
            Opponent.ReceiveHit(res, ab, activeSig);
            OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
        }

        private bool ApplyZoneArmorDamage(ArmorZone zone, float wear)
        {
            bool crossed = false;
            if (zone == ArmorZone.Head && HeadArmor > 0f)
            {
                bool wasAbove = HeadArmor > 35f;
                HeadArmor = Mathf.Max(0f, HeadArmor - wear);
                if (wasAbove && HeadArmor <= 35f) crossed = true;
            }
            else if (zone == ArmorZone.Torso && TorsoArmor > 0f)
            {
                bool wasAbove = TorsoArmor > 35f;
                TorsoArmor = Mathf.Max(0f, TorsoArmor - wear);
                if (wasAbove && TorsoArmor <= 35f) crossed = true;
            }
            else if (zone == ArmorZone.Arms && ArmsArmor > 0f)
            {
                bool wasAbove = ArmsArmor > 35f;
                ArmsArmor = Mathf.Max(0f, ArmsArmor - wear);
                if (wasAbove && ArmsArmor <= 35f) crossed = true;
            }
            return crossed;
        }

        public void GrantCounterWindow(float duration)
        {
            counterWindowTimer = Mathf.Max(counterWindowTimer, duration);
        }

        public void AddOverdrive(float amount)
        {
            Overdrive = Mathf.Clamp(Overdrive + amount, 0f, 100f);
        }

        public void ReceiveHit(HitResolution res, CombatAbilityData incomingAbility, PartSignatureDef incomingSig = null)
        {
            CurrentHp = Mathf.Max(0f, CurrentHp - res.finalDamage);
            GuardStability = Mathf.Max(0f, GuardStability - res.guardDamage);
            AddOverdrive(res.wasBlocked ? 4f : 7f);
            ComboCount = 0;
            recentCount = 0;

            Visuals?.TriggerHitFlash(res.wasBlocked ? 0.35f : 1.0f);
            float hitIntensity = res.wasCrit || res.wasCounter || incomingSig != null ? 1.35f : 1.0f;
            Visuals?.SetHitReaction(res.hitDirection, hitIntensity);

            if (CurrentHp <= 0f)
            {
                KnockdownCount++;
                wantGuardHeld = false;
                if (KnockdownCount >= 3 || (!IsPlayer && KnockdownCount >= 2))
                {
                    SetState(FighterState.KO, 1.2f);
                }
                else
                {
                    SetState(FighterState.KnockedDown, 1.0f);
                }
                OnKnockedDown?.Invoke(this);
                return;
            }

            if (res.brokeGuard)
            {
                wantGuardHeld = false;
                GuardStability = 0f;
                SetState(FighterState.GuardBroken, 0.9f);
                return;
            }

            // Hyper-armor absorbs light stagger during armored Part Signatures
            if (HasHyperArmor && !res.brokeGuard)
            {
                return;
            }

            if (res.wasBlocked)
            {
                Visuals?.TriggerGuardRecoil(Mathf.Clamp01(res.guardDamage / 35f));
                return;
            }

            if (incomingSig != null && incomingSig.stunDuration > 0.25f)
            {
                SetState(FighterState.Stunned, incomingSig.stunDuration);
            }
            else if (incomingAbility != null && incomingAbility.stunDuration > 0.2f)
            {
                SetState(FighterState.Stunned, incomingAbility.stunDuration);
            }
            else
            {
                float stunTime = (res.wasCrit || res.wasCounter || Mathf.Abs(res.knockbackForce) >= 1.15f) ? 0.34f : 0.23f;
                SetState(FighterState.HitStun, stunTime);
            }
        }

        private void SetState(FighterState newState, float duration)
        {
            State = newState;
            stateTimer = 0f;
            stateDuration = Mathf.Max(0.05f, duration);
            Visuals?.SetCombatPose(State, ActivePunch, 0f, stateDuration);
        }
    }
}
