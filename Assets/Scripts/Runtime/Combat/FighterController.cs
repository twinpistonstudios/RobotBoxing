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

        public float CurrentHp { get; private set; }
        public float MaxHp => Mathf.Max(1f, Stats.maxHp);
        public float CurrentStamina { get; private set; }
        public float MaxStamina => Mathf.Max(20f, Stats.stamina);
        public float GuardStability { get; private set; }
        public float MaxGuardStability => RigWeightClass == WeightClass.Heavy ? 115f : 100f;
        public float Overdrive { get; private set; }
        public int ComboCount { get; private set; }
        public int KnockdownCount { get; private set; }
        public bool IsOverheated { get; private set; }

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

        public RobotBuilder Builder { get; private set; }
        public RobotVisualController Visuals { get; private set; }
        public FighterController Opponent { get; set; }
        public Transform CameraBasisTransform { get; set; }

        public Vector2 MoveInput { get; set; }
        public bool IsLockedOn { get; set; }
        public bool IsDashing => dashTimer > 0f;
        public bool IsDashInvulnerable => dashTimer > 0.05f;
        public float CurrentMoveSpeedNormalized { get; private set; }
        public Vector3 CurrentWorldVelocity { get; private set; }
        public Vector2 LocalVelocityNormalized { get; private set; }
        public float MovementSpeedMultiplier { get; set; } = 1f;
        public float DistanceToOpponent => Opponent != null ? Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(Opponent.transform.position.x, 0f, Opponent.transform.position.z)) : 99f;
        public int DamageTier { get { float pct = MaxHp > 0f ? CurrentHp / MaxHp : 1f; return pct < 0.28f ? 2 : (pct < 0.55f ? 1 : 0); } }
        public float HypeStaminaRegenMult { get; set; } = 1f;
        public float HypeOverdriveMult { get; set; } = 1f;

        public const float RingBoundary = 6.0f;
        public const float MinSeparation = 1.38f;
        private const float InputBufferWindow = 0.28f;

        public event Action<FighterController, PunchType> OnPunchSwung;
        public event Action<FighterController, FighterController, PunchType, HitResolution> OnAttackLanded;
        public event Action<FighterController> OnKnockedDown;
        public event Action<FighterController> OnOverheated;
        public event Action<FighterController> OnFighterDashed;
        public event Action<FighterController, float> OnWallSlam;

        private float stateTimer;
        private float stateDuration = 0.25f;
        private float guardEnterTime = -10f;
        private float counterWindowTimer;
        private float overheatTimer;
        private bool strikeEvaluated;
        private bool wantGuardHeld;
        private float windupOverride = -1f;
        private float pendingChargeMult = 1f;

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
            dashTimer = 0f;
            dashCooldownTimer = 0f;
            recentCount = 0;
            hasBufferedInput = false;
            pendingChargeMult = 1f;
            State = FighterState.Idle;

            Builder = GetComponent<RobotBuilder>();
            Visuals = GetComponent<RobotVisualController>();
            Visuals.Initialize(false);
            Visuals.SetCombatPose(FighterState.Idle, PunchType.LeftJab, 0f, 0.2f);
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
            counterWindowTimer = 0f;
            hasBufferedInput = false;
            wantGuardHeld = false;
            roundAtkMult = 1f;
            roundStamRegenBonus = 0f;
            currentMoveVelocity = Vector3.zero;
            dashTimer = 0f;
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
            dashTimer = 0f;
            SetState(FighterState.Idle, 0.25f);
        }

        public void SetVictoryPose()
        {
            wantGuardHeld = false;
            SetState(FighterState.Victory, 1.0f);
        }

        public bool CanAct()
        {
            return State == FighterState.Idle || State == FighterState.Guarding || State == FighterState.Recovery;
        }

        private bool CanActOrHitCancel()
        {
            return CanAct() || (State == FighterState.StrikeActive && strikeEvaluated && stateTimer >= stateDuration * 0.72f);
        }

        public bool TryDash(Vector2 inputDir)
        {
            if (IsOverheated || dashCooldownTimer > 0f || State == FighterState.KO || State == FighterState.KnockedDown || State == FighterState.Stunned)
                return false;
            if (CurrentStamina < 12f) return false;

            wantGuardHeld = false;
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
            dashCooldownTimer = RigWeightClass == WeightClass.Light ? 0.85f : (RigWeightClass == WeightClass.Medium ? 1.05f : 1.30f);
            OnFighterDashed?.Invoke(this);
            return true;
        }

        public bool RequestPunch(PunchType punch, float chargeMult = 1f)
        {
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
            if (CurrentStamina < 10f) return false;

            wantGuardHeld = false;
            CurrentStamina -= 10f;
            SetState(left ? FighterState.SlipLeft : FighterState.SlipRight, 0.34f);
            return true;
        }

        public bool TryStartPunch(PunchType punch, float customWindup = -1f, float chargeMult = 1f)
        {
            if (!CanActOrHitCancel()) return false;

            if (punch == PunchType.Special1 || punch == PunchType.Special2)
            {
                var ab = punch == PunchType.Special1 ? Special1 : Special2;
                float cost = ab != null ? ab.overdriveCost : 50f;
                if (Overdrive < cost) return false;
                Overdrive -= cost;
            }
            else
            {
                if (IsOverheated) return false;
                float stamCost = CombatCalculator.GetPunchStaminaCost(punch);
                CurrentStamina -= stamCost;
                if (CurrentStamina <= 0f)
                {
                    CurrentStamina = 0f;
                    TriggerOverheat();
                }
            }

            wantGuardHeld = false;
            ActivePunch = punch;
            strikeEvaluated = false;
            windupOverride = customWindup;
            pendingChargeMult = Mathf.Clamp(chargeMult, 1f, 1.60f);
            float windup = customWindup > 0f ? customWindup : CombatCalculator.GetWindupDuration(punch, Stats.speed);
            SetState(FighterState.Windup, windup);
            return true;
        }

        private void TriggerOverheat()
        {
            IsOverheated = true;
            overheatTimer = 1.65f;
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
            else if (State == FighterState.Idle || State == FighterState.Guarding)
            {
                float regen = (18f + (PassiveMod != null ? PassiveMod.passiveStaminaRegenBonus : 0f) + roundStamRegenBonus)
                    * HypeStaminaRegenMult
                    * (State == FighterState.Guarding ? 0.35f : 1f);
                CurrentStamina = Mathf.Min(MaxStamina, CurrentStamina + regen * dt);
                if (State == FighterState.Idle)
                {
                    GuardStability = Mathf.Min(MaxGuardStability, GuardStability + 14f * dt);
                }
            }

            stateTimer += dt;

            if (State == FighterState.Windup && stateTimer >= stateDuration)
            {
                SetState(FighterState.StrikeActive, 0.14f);
                OnPunchSwung?.Invoke(this, ActivePunch);
            }
            else if (State == FighterState.StrikeActive)
            {
                if (!strikeEvaluated && stateTimer >= stateDuration * 0.45f)
                {
                    strikeEvaluated = true;
                    EvaluateStrikeImpact();
                }
                if (stateTimer >= stateDuration)
                {
                    SetState(FighterState.Recovery, 0.16f);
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
            float weightFactor = RigWeightClass == WeightClass.Light ? 1.08f : (RigWeightClass == WeightClass.Heavy ? 0.90f : 1.0f);
            float baseSpeed = (1.76f + Mathf.Clamp(Stats.speed, 0f, 90f) * 0.011f) * MovementSpeedMultiplier * weightFactor;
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
                pos += dashDir * (6.2f * dt);
                currentMoveVelocity = dashDir * baseSpeed;
            }
            else
            {
                float accelRate = desiredVel.sqrMagnitude > currentMoveVelocity.sqrMagnitude ? 7.2f : 8.6f;
                currentMoveVelocity = Vector3.MoveTowards(currentMoveVelocity, desiredVel, accelRate * dt);
                pos += currentMoveVelocity * dt;
            }

            // Free-Roam turning: face movement direction while roaming freely; lock onto opponent during Guard / Attacks / LockOn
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

            if (State == FighterState.SlipLeft) pos -= oppRight * (1.70f * dt);
            else if (State == FighterState.SlipRight) pos += oppRight * (1.70f * dt);

            if ((State == FighterState.Windup || (State == FighterState.StrikeActive && StateProgress < 0.45f)) && dist > 1.55f && dist < 3.65f)
            {
                pos += oppForward * (1.65f * dt);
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

        public void ApplyKnockback(Vector3 worldDir, float distance, bool canWallSlam = false)
        {
            if (worldDir.sqrMagnitude < 0.0001f || distance <= 0f) return;
            float resist = RigWeightClass == WeightClass.Heavy ? 0.78f : (RigWeightClass == WeightClass.Light ? 1.15f : 1.0f);
            Vector3 flat = new Vector3(worldDir.x, 0f, worldDir.z).normalized;
            Vector3 rawPos = transform.position + flat * (distance * resist);

            bool hitWall = canWallSlam && (Mathf.Abs(rawPos.x) >= RingBoundary - 0.05f || Mathf.Abs(rawPos.z) >= RingBoundary - 0.05f);
            rawPos.x = Mathf.Clamp(rawPos.x, -RingBoundary, RingBoundary);
            rawPos.z = Mathf.Clamp(rawPos.z, -RingBoundary, RingBoundary);
            rawPos.y = 0f;
            transform.position = rawPos;

            if (hitWall && State != FighterState.KO && State != FighterState.KnockedDown)
            {
                // Bounce back inward off cage mesh with bonus Wall-Slam damage & brief stun
                Vector3 bounceDir = new Vector3(-Mathf.Sign(rawPos.x) * (Mathf.Abs(rawPos.x) >= RingBoundary - 0.08f ? 1f : 0f), 0f, -Mathf.Sign(rawPos.z) * (Mathf.Abs(rawPos.z) >= RingBoundary - 0.08f ? 1f : 0f));
                if (bounceDir.sqrMagnitude > 0.01f)
                {
                    transform.position += bounceDir.normalized * 0.65f;
                }
                float slamDmg = 18f;
                CurrentHp = Mathf.Max(1f, CurrentHp - slamDmg);
                SetState(FighterState.Stunned, 0.75f);
                OnWallSlam?.Invoke(this, slamDmg);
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

            Vector3 flatDelta = Opponent.transform.position - transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;
            float reach = (ActivePunch == PunchType.Special1 || ActivePunch == PunchType.Special2)
                ? 3.05f
                : (ActivePunch == PunchType.Uppercut ? 2.55f : 2.68f);
            if (dist > reach)
            {
                ComboCount = 0;
                recentCount = 0;
                return;
            }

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

            ArmorZone zone = Opponent.State == FighterState.Guarding ? ArmorZone.Arms : CombatCalculator.GetHitZone(ActivePunch);
            bool zoneCracked = (zone == ArmorZone.Head && Opponent.HeadArmor <= 35f)
                || (zone == ArmorZone.Torso && Opponent.TorsoArmor <= 35f)
                || (zone == ArmorZone.Arms && Opponent.ArmsArmor <= 35f);

            bool parryWindow = Opponent.State == FighterState.Guarding && (Time.time - Opponent.guardEnterTime <= 0.25f);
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
                zoneCracked);

            if (res.wasDodged)
            {
                Opponent.GrantCounterWindow(1.5f);
                Opponent.AddOverdrive(14f);
                ComboCount = 0;
                recentCount = 0;
                OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
                return;
            }

            if (res.wasParried)
            {
                Opponent.GrantCounterWindow(1.6f);
                Opponent.AddOverdrive(24f);
                ComboCount = 0;
                recentCount = 0;
                SetState(FighterState.Stunned, 0.95f);
                OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
                return;
            }

            if (HasCounterWindow) counterWindowTimer = 0f;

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
            float baseOd = (ActivePunch == PunchType.Special1 || ActivePunch == PunchType.Special2)
                ? 0f
                : (8f + Stats.overdriveGain * 0.25f + (isSweetSpot ? 5f : 0f) + finisherOdBonus);
            AddOverdrive(baseOd * HypeOverdriveMult);

            bool isHeavy = pendingChargeMult >= 1.15f || !string.IsNullOrEmpty(finisherName) || res.wasCrit || res.wasCounter || ActivePunch == PunchType.Uppercut || ActivePunch == PunchType.Special1 || ActivePunch == PunchType.Special2;
            float kbDist = res.wasBlocked ? 0.16f : (isHeavy ? 0.85f * pendingChargeMult : 0.28f);

            bool crackedNow = Opponent.ApplyZoneArmorDamage(res.hitZone, isHeavy ? 22f : 11f);
            res.crackedArmor = crackedNow;

            Opponent.ApplyKnockback(flatDelta, kbDist, isHeavy);
            Opponent.ReceiveHit(res, ab);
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

        public void ReceiveHit(HitResolution res, CombatAbilityData incomingAbility)
        {
            CurrentHp = Mathf.Max(0f, CurrentHp - res.finalDamage);
            GuardStability = Mathf.Max(0f, GuardStability - res.guardDamage);
            AddOverdrive(res.wasBlocked ? 4f : 7f);
            ComboCount = 0;
            recentCount = 0;

            Visuals?.TriggerHitFlash(res.wasBlocked ? 0.35f : 1.0f);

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
            }
            else if (!res.wasBlocked)
            {
                if (incomingAbility != null && incomingAbility.stunDuration > 0.2f)
                {
                    SetState(FighterState.Stunned, incomingAbility.stunDuration);
                }
                else
                {
                    SetState(FighterState.HitStun, res.wasCrit || res.wasCounter ? 0.34f : 0.22f);
                }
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
