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

        public float CurrentHp { get; private set; }
        public float MaxHp => Mathf.Max(1f, Stats.maxHp);
        public float CurrentStamina { get; private set; }
        public float MaxStamina => Mathf.Max(20f, Stats.stamina);
        public float GuardStability { get; private set; }
        public float MaxGuardStability => 100f;
        public float Overdrive { get; private set; }
        public int ComboCount { get; private set; }
        public int KnockdownCount { get; private set; }
        public bool IsOverheated { get; private set; }

        public FighterState State { get; private set; } = FighterState.Idle;
        public PunchType ActivePunch { get; private set; }
        public bool HasCounterWindow => counterWindowTimer > 0f;
        public float StateProgress => stateDuration > 0.001f ? Mathf.Clamp01(stateTimer / stateDuration) : 0f;

        public CombatAbilityData Special1 { get; private set; }
        public CombatAbilityData Special2 { get; private set; }
        public CombatAbilityData PassiveMod { get; private set; }

        public RobotBuilder Builder { get; private set; }
        public RobotVisualController Visuals { get; private set; }
        private FighterController opponent;
        public FighterController Opponent
        {
            get => opponent;
            set
            {
                opponent = value;
                if (Visuals != null) Visuals.lookTarget = value != null ? value.transform : null;
            }
        }

        /// <summary>World-space velocity from walking this frame (m/s, horizontal).</summary>
        public Vector3 MoveVelocity { get; private set; }

        /// <summary>Horizontal distance to the opponent's root, or +inf if there is none.</summary>
        public float DistanceToOpponent
        {
            get
            {
                if (Opponent == null) return float.PositiveInfinity;
                Vector3 d = Opponent.transform.position - transform.position;
                d.y = 0f;
                return d.magnitude;
            }
        }

        public event Action<FighterController, FighterController, PunchType, HitResolution> OnAttackLanded;
        public event Action<FighterController, PunchType> OnAttackWhiffed;
        public event Action<FighterController> OnKnockedDown;
        public event Action<FighterController> OnOverheated;

        private float stateTimer;
        private float stateDuration = 0.25f;
        private float guardEnterTime = -10f;
        private float counterWindowTimer;
        private float overheatTimer;
        private bool strikeEvaluated;
        private bool wantGuardHeld;

        // Input buffer: a punch pressed while still busy fires as soon as the fighter can act again.
        public const float PunchBufferWindow = 0.4f;
        private PunchType bufferedPunch;
        private float bufferTimer;
        private float chainTimer;           // >0 right after a clean hit: next punch winds up faster

        private Vector3 moveInput;          // desired world-space direction, magnitude 0..1
        private Vector3 knockbackVelocity;  // decays every tick
        private Vector3 dashVelocity;       // slip side-step
        private float combatTime;           // local clock (respects hit-stop & pause)

        // ------------------------------------------------------------------ online
        private NetSession proxy;

        /// <summary>True on an online client: commands go to the host instead of moving this robot.</summary>
        public bool IsNetProxy => proxy != null;

        public void MakeNetProxy(NetSession session) => proxy = session;

        private static NetAction ToNetAction(PunchType p)
        {
            switch (p)
            {
                case PunchType.LeftJab: return NetAction.Jab;
                case PunchType.RightCross: return NetAction.Cross;
                case PunchType.LeftHook: return NetAction.LeftHook;
                case PunchType.RightHook: return NetAction.RightHook;
                case PunchType.Uppercut: return NetAction.Uppercut;
                case PunchType.Special1: return NetAction.Special1;
                default: return NetAction.Special2;
            }
        }

        public NetFighterState CaptureNetState()
        {
            return new NetFighterState
            {
                position = transform.position,
                yaw = transform.eulerAngles.y,
                state = State,
                punch = ActivePunch,
                progress = StateProgress,
                duration = stateDuration,
                hp = CurrentHp,
                stamina = CurrentStamina,
                guard = GuardStability,
                overdrive = Overdrive,
                combo = ComboCount,
                knockdowns = KnockdownCount,
                overheated = IsOverheated,
                velocity = MoveVelocity
            };
        }

        /// <summary>Client side: eases this robot toward the host's authoritative state.</summary>
        public void ApplyNetState(NetFighterState s, float dt)
        {
            float k = dt >= 1f ? 1f : 1f - Mathf.Exp(-18f * dt);
            transform.position = Vector3.Lerp(transform.position, s.position, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, s.yaw, 0f), k);
            State = s.state;
            ActivePunch = s.punch;
            stateDuration = Mathf.Max(0.05f, s.duration);
            stateTimer = s.progress * stateDuration;
            CurrentHp = s.hp;
            CurrentStamina = s.stamina;
            GuardStability = s.guard;
            Overdrive = s.overdrive;
            ComboCount = s.combo;
            KnockdownCount = s.knockdowns;
            IsOverheated = s.overheated;
            MoveVelocity = s.velocity;
            if (Visuals != null)
            {
                Visuals.SetCombatPose(State, ActivePunch, StateProgress, stateDuration);
                Vector3 local = transform.InverseTransformDirection(MoveVelocity);
                float maxSpeed = CombatCalculator.GetMoveSpeed(Stats.speed);
                Visuals.SetLocomotion(new Vector2(local.x, local.z) / Mathf.Max(0.5f, maxSpeed));
            }
        }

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
            Special1 = special1;
            Special2 = special2;
            PassiveMod = passive;

            CurrentHp = MaxHp;
            CurrentStamina = MaxStamina;
            GuardStability = MaxGuardStability;
            Overdrive = 0f;
            ComboCount = 0;
            KnockdownCount = 0;
            IsOverheated = false;
            counterWindowTimer = 0f;
            wantGuardHeld = false;
            moveInput = Vector3.zero;
            knockbackVelocity = Vector3.zero;
            dashVelocity = Vector3.zero;
            MoveVelocity = Vector3.zero;
            State = FighterState.Idle;

            Builder = GetComponent<RobotBuilder>();
            Visuals = GetComponent<RobotVisualController>();
            Visuals.Initialize(false);
            if (opponent != null) Visuals.lookTarget = opponent.transform;
            Visuals.SetCombatPose(FighterState.Idle, PunchType.LeftJab, 0f, 0.2f);
        }

        public void Rename(string newName) => FighterName = newName;

        /// <summary>Trailer / test helper: sets health directly (clamped to 1..MaxHp).</summary>
        public void DebugSetHealth(float hp) => CurrentHp = Mathf.Clamp(hp, 1f, MaxHp);

        public void ResetForNewRound(bool fullHealth = false)
        {
            if (fullHealth) CurrentHp = MaxHp;
            else CurrentHp = Mathf.Min(MaxHp, CurrentHp + MaxHp * 0.15f);

            CurrentStamina = MaxStamina;
            GuardStability = MaxGuardStability;
            IsOverheated = false;
            ComboCount = 0;
            counterWindowTimer = 0f;
            wantGuardHeld = false;
            StopAllMotion();
            SetState(FighterState.Idle, 0.2f);
        }

        public void RecoverFromKnockdown(float healthFraction = 0.28f)
        {
            CurrentHp = Mathf.Max(20f, MaxHp * healthFraction);
            CurrentStamina = MaxStamina * 0.85f;
            GuardStability = MaxGuardStability;
            IsOverheated = false;
            wantGuardHeld = false;
            StopAllMotion();
            SetState(FighterState.Idle, 0.25f);
        }

        /// <summary>Finishes the fighter without raising OnKnockedDown (used when a reboot count runs out).</summary>
        public void ForceKO()
        {
            CurrentHp = 0f;
            wantGuardHeld = false;
            StopAllMotion();
            SetState(FighterState.KO, 1.2f);
        }

        public void SetVictoryPose()
        {
            wantGuardHeld = false;
            StopAllMotion();
            SetState(FighterState.Victory, 1.0f);
        }

        public void StopAllMotion()
        {
            bufferTimer = 0f;
            chainTimer = 0f;
            moveInput = Vector3.zero;
            knockbackVelocity = Vector3.zero;
            dashVelocity = Vector3.zero;
            MoveVelocity = Vector3.zero;
            Visuals?.SetLocomotion(Vector2.zero);
        }

        /// <summary>Teleport to a spot and face the opponent immediately (round start).</summary>
        public void PlaceAt(Vector3 position)
        {
            transform.position = position;
            StopAllMotion();
            FaceOpponent(1f);
        }

        public bool CanAct()
        {
            return State == FighterState.Idle || State == FighterState.Guarding || State == FighterState.Recovery;
        }

        public bool CanMove()
        {
            return State == FighterState.Idle || State == FighterState.Guarding || State == FighterState.Recovery;
        }

        /// <summary>Desired movement direction in world space (y ignored). Magnitude 0..1.</summary>
        public void SetMoveDirection(Vector3 worldDirection)
        {
            if (proxy != null)
            {
                proxy.SetLocalMove(new Vector2(worldDirection.x, worldDirection.z));
                return;
            }
            worldDirection.y = 0f;
            moveInput = Vector3.ClampMagnitude(worldDirection, 1f);
        }

        public void SetGuardHeld(bool held)
        {
            if (proxy != null)
            {
                proxy.SetLocalGuard(held);
                return;
            }
            wantGuardHeld = held;
            if (held && (State == FighterState.Idle || State == FighterState.Recovery))
            {
                guardEnterTime = combatTime;
                SetState(FighterState.Guarding, 0.2f);
            }
            else if (!held && State == FighterState.Guarding)
            {
                SetState(FighterState.Idle, 0.15f);
            }
        }

        public bool TrySlip(bool left)
        {
            if (proxy != null)
            {
                proxy.SendAction(left ? NetAction.SlipLeft : NetAction.SlipRight);
                return true;
            }
            if (IsOverheated || !CanAct()) return false;
            if (CurrentStamina < 10f) return false;

            wantGuardHeld = false;
            CurrentStamina -= 10f;
            SetState(left ? FighterState.SlipLeft : FighterState.SlipRight, 0.34f);

            // Quick side-step so dodging also repositions the robot inside the ring.
            Vector3 side = left ? -transform.right : transform.right;
            dashVelocity = side * 2.4f;
            return true;
        }

        /// <summary>
        /// Like <see cref="TryStartPunch"/>, but if the fighter is mid-punch or recovering the press is kept
        /// for <see cref="PunchBufferWindow"/> seconds instead of being dropped. Returns true if thrown or queued.
        /// </summary>
        public bool PressPunch(PunchType punch)
        {
            if (proxy != null)
            {
                proxy.SendAction(ToNetAction(punch));
                return true;
            }
            if (TryStartPunch(punch)) return true;
            bool busyButRecovering = State == FighterState.Windup || State == FighterState.StrikeActive ||
                                     State == FighterState.HitStun || State == FighterState.SlipLeft || State == FighterState.SlipRight;
            if (!busyButRecovering) return false;
            bufferedPunch = punch;
            bufferTimer = PunchBufferWindow;
            return true;
        }

        public void ClearBufferedInput() => bufferTimer = 0f;

        public bool TryStartPunch(PunchType punch, float customWindup = -1f)
        {
            if (proxy != null)
            {
                proxy.SendAction(ToNetAction(punch));
                return true;
            }
            if (!CanAct()) return false;

            if (punch == PunchType.Special1 || punch == PunchType.Special2)
            {
                var ab = punch == PunchType.Special1 ? Special1 : Special2;
                if (ab == null) return false;
                float cost = ab.overdriveCost;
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
            float windup = customWindup > 0f ? customWindup : CombatCalculator.GetWindupDuration(punch, Stats.speed);
            // Flowing combos: a follow-up right after a clean hit comes out quicker.
            if (chainTimer > 0f) windup *= 0.78f;
            chainTimer = 0f;
            bufferTimer = 0f;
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
            combatTime += dt;

            if (State == FighterState.KO || State == FighterState.Victory || State == FighterState.KnockedDown)
            {
                stateTimer += dt;
                MoveVelocity = Vector3.zero;
                Visuals?.SetLocomotion(Vector2.zero);
                Visuals?.SetCombatPose(State, ActivePunch, StateProgress, stateDuration);
                return;
            }

            if (counterWindowTimer > 0f) counterWindowTimer = Mathf.Max(0f, counterWindowTimer - dt);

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
                float regen = (18f + (PassiveMod != null ? PassiveMod.passiveStaminaRegenBonus : 0f)) * (State == FighterState.Guarding ? 0.35f : 1f);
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
            }
            else if (State == FighterState.StrikeActive)
            {
                if (!strikeEvaluated && stateTimer >= stateDuration * 0.45f)
                {
                    strikeEvaluated = true;
                    EvaluateStrikeImpact();
                }
                if (State == FighterState.StrikeActive && stateTimer >= stateDuration)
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
                        guardEnterTime = combatTime;
                        SetState(FighterState.Guarding, 0.2f);
                    }
                    else
                    {
                        SetState(FighterState.Idle, 0.2f);
                    }
                }
            }

            if (chainTimer > 0f) chainTimer -= dt;
            if (bufferTimer > 0f)
            {
                bufferTimer -= dt;
                if (CanAct()) TryStartPunch(bufferedPunch); // clears the buffer when thrown
            }

            TickMovement(dt);
            Visuals?.SetCombatPose(State, ActivePunch, StateProgress, stateDuration);
        }

        private void TickMovement(float dt)
        {
            Vector3 walk = Vector3.zero;
            if (CanMove() && moveInput.sqrMagnitude > 0.0025f)
            {
                float speed = CombatCalculator.GetMoveSpeed(Stats.speed);
                if (State == FighterState.Guarding) speed *= 0.55f;
                if (IsOverheated) speed *= 0.6f;
                walk = moveInput * speed;
            }
            // Small forward lunge while a punch is being thrown.
            else if (State == FighterState.StrikeActive && Opponent != null && DistanceToOpponent > 1.2f)
            {
                walk = transform.forward * 1.1f;
            }

            MoveVelocity = Vector3.Lerp(MoveVelocity, walk, 1f - Mathf.Exp(-14f * dt));

            Vector3 delta = (MoveVelocity + knockbackVelocity + dashVelocity) * dt;
            delta.y = 0f;
            transform.position += delta;

            knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, 1f - Mathf.Exp(-9f * dt));
            dashVelocity = Vector3.Lerp(dashVelocity, Vector3.zero, 1f - Mathf.Exp(-10f * dt));

            FaceOpponent(1f - Mathf.Exp(-12f * dt));

            if (Visuals != null)
            {
                Vector3 local = transform.InverseTransformDirection(MoveVelocity);
                float maxSpeed = CombatCalculator.GetMoveSpeed(Stats.speed);
                Visuals.SetLocomotion(new Vector2(local.x, local.z) / Mathf.Max(0.5f, maxSpeed));
            }
        }

        private void FaceOpponent(float t)
        {
            if (Opponent == null) return;
            Vector3 dir = Opponent.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), t);
        }

        /// <summary>Keeps the fighter inside a square ring centred on the world origin.</summary>
        public void ClampToRing(float halfExtent)
        {
            Vector3 p = transform.position;
            bool hitRope = false;
            if (p.x > halfExtent) { p.x = halfExtent; hitRope = true; }
            if (p.x < -halfExtent) { p.x = -halfExtent; hitRope = true; }
            if (p.z > halfExtent) { p.z = halfExtent; hitRope = true; }
            if (p.z < -halfExtent) { p.z = -halfExtent; hitRope = true; }
            transform.position = p;
            if (hitRope)
            {
                // Ropes absorb knockback instead of letting it accumulate against the edge.
                knockbackVelocity *= 0.25f;
                dashVelocity *= 0.25f;
            }
        }

        /// <summary>Keeps the fighter inside a round ring (octagon fence / cage) centred on the origin.</summary>
        public void ClampToCircle(float radius)
        {
            Vector3 p = transform.position;
            Vector2 flat = new Vector2(p.x, p.z);
            if (flat.magnitude <= radius) return;
            flat = flat.normalized * radius;
            transform.position = new Vector3(flat.x, p.y, flat.y);
            knockbackVelocity *= 0.25f;
            dashVelocity *= 0.25f;
        }

        public void Push(Vector3 worldDelta)
        {
            worldDelta.y = 0f;
            transform.position += worldDelta;
        }

        private void EvaluateStrikeImpact()
        {
            if (Opponent == null || Opponent.State == FighterState.KO || Opponent.State == FighterState.KnockedDown) return;

            // Out of reach: the punch whiffs. Combo resets, stamina is already spent.
            if (DistanceToOpponent > CombatCalculator.GetPunchReach(ActivePunch))
            {
                ComboCount = 0;
                OnAttackWhiffed?.Invoke(this, ActivePunch);
                return;
            }

            CombatAbilityData ab = null;
            if (ActivePunch == PunchType.Special1) ab = Special1;
            else if (ActivePunch == PunchType.Special2) ab = Special2;

            bool parryWindow = Opponent.State == FighterState.Guarding && (Opponent.combatTime - Opponent.guardEnterTime <= 0.25f);
            float passiveCounter = PassiveMod != null ? PassiveMod.passiveCounterDamageBonus : 0f;

            var res = CombatCalculator.ResolveHit(
                Stats,
                Opponent.Stats,
                ActivePunch,
                Opponent.State,
                parryWindow,
                HasCounterWindow,
                ComboCount,
                Opponent.GuardStability,
                passiveCounter,
                UnityEngine.Random.value,
                ab);

            if (res.wasDodged)
            {
                Opponent.GrantCounterWindow(1.5f);
                Opponent.AddOverdrive(14f);
                ComboCount = 0;
                OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
                return;
            }

            if (res.wasParried)
            {
                Opponent.GrantCounterWindow(1.6f);
                Opponent.AddOverdrive(24f);
                ComboCount = 0;
                SetState(FighterState.Stunned, 0.95f);
                OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
                return;
            }

            if (HasCounterWindow) counterWindowTimer = 0f;

            ComboCount++;
            if (!res.wasBlocked) chainTimer = 0.45f;
            float odGain = (ActivePunch == PunchType.Special1 || ActivePunch == PunchType.Special2) ? 0f : (8f + Stats.overdriveGain * 0.25f);
            AddOverdrive(odGain);

            Vector3 pushDir = Opponent.transform.position - transform.position;
            pushDir.y = 0f;
            pushDir = pushDir.sqrMagnitude > 0.0001f ? pushDir.normalized : transform.forward;
            Opponent.ApplyKnockback(pushDir * CombatCalculator.GetKnockbackDistance(ActivePunch, res.wasBlocked, res.wasCrit));

            // Physical reaction scales with how hard the shot really was.
            float impact = CombatCalculator.GetPunchBaseMultiplier(ActivePunch, ab) * 0.55f;
            if (res.wasCrit || res.wasCounter) impact *= 1.4f;
            if (res.wasBlocked) impact *= res.brokeGuard ? 0.8f : 0.35f;
            Opponent.Visuals?.ApplyImpact(pushDir, impact, ActivePunch);

            Opponent.ReceiveHit(res, ab);
            OnAttackLanded?.Invoke(this, Opponent, ActivePunch, res);
        }

        /// <summary>Pushes the fighter by roughly <paramref name="displacement"/> metres over a few frames.</summary>
        public void ApplyKnockback(Vector3 displacement)
        {
            displacement.y = 0f;
            // Integral of v*e^(-9t) is v/9, so this velocity travels ~displacement in total.
            knockbackVelocity += displacement * 9f;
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
            if (State == FighterState.KO || State == FighterState.KnockedDown) return;

            CurrentHp = Mathf.Max(0f, CurrentHp - res.finalDamage);
            GuardStability = Mathf.Max(0f, GuardStability - res.guardDamage);
            AddOverdrive(res.wasBlocked ? 4f : 7f);
            ComboCount = 0;

            Visuals?.TriggerHitFlash(res.wasBlocked ? 0.35f : 1.0f);

            if (CurrentHp <= 0f)
            {
                KnockdownCount++;
                wantGuardHeld = false;
                moveInput = Vector3.zero;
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
