using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Robot
{
    /// <summary>
    /// Animates Seri A modular boxing mechs across showcase, locomotion, directional hit reactions, signature attacks, and telegraph VFX.
    /// </summary>
    [RequireComponent(typeof(RobotBuilder))]
    public class RobotVisualController : MonoBehaviour
    {
        private RobotBuilder builder;

        private FighterState visualState = FighterState.Idle;
        private PunchType activePunch = PunchType.LeftJab;
        private SignatureEffectKind activeSignature = SignatureEffectKind.HookPull;
        private HitDirection lastHitDirection = HitDirection.Center;
        private float hitReactionStrength = 1f;
        private float hitShakeTimer;
        private float guardRecoilTimer;

        private float stateTimer;
        private float stateDuration = 0.25f;
        private float hitFlash;
        private float bouncePop;
        private float idlePhase;
        private bool isShowcaseMode;
        private bool isAcrobaticRig;
        public bool IsAcrobaticRig
        {
            get => isAcrobaticRig;
            set => isAcrobaticRig = value;
        }
        private bool playingDemoCombo;
        private float demoTimer;
        private float moveSpeedNorm;
        private Vector2 moveVelocityNorm;
        private float walkPhase;
        private float kineticTime;

        private GameObject telegraphRing;
        private Renderer telegraphRenderer;
        private Material telegraphMat;

        public void SetMoveSpeed(float norm) => moveSpeedNorm = Mathf.Clamp01(norm);
        public void SetMoveVelocity(Vector2 localVelNorm) => moveVelocityNorm = Vector2.ClampMagnitude(localVelNorm, 1.25f);
        public void SetActiveSignature(SignatureEffectKind kind) => activeSignature = kind;

        public void SetHitReaction(HitDirection direction, float intensity = 1f)
        {
            lastHitDirection = direction;
            hitReactionStrength = Mathf.Clamp(intensity, 0.5f, 1.8f);
            hitShakeTimer = 0.16f;
        }

        public void TriggerGuardRecoil(float intensity = 0.7f)
        {
            guardRecoilTimer = Mathf.Clamp(intensity, 0.25f, 1f) * 0.18f;
        }

        public void Initialize(bool showcaseMode = false)
        {
            builder = GetComponent<RobotBuilder>();
            isShowcaseMode = showcaseMode;
            idlePhase = Random.Range(0f, 6.28f);

            if (!showcaseMode && telegraphRing == null)
            {
                telegraphRing = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                telegraphRing.name = "TelegraphGlow";
                var col = telegraphRing.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                telegraphRenderer = telegraphRing.GetComponent<Renderer>();
                telegraphMat = new Material(shader);
                telegraphRenderer.sharedMaterial = telegraphMat;
                telegraphRing.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (telegraphMat != null)
            {
                if (Application.isPlaying) Destroy(telegraphMat);
                else DestroyImmediate(telegraphMat);
                telegraphMat = null;
            }
        }

        public void TriggerPartSwapBounce() => bouncePop = 1f;

        public void TriggerDemoCombo()
        {
            playingDemoCombo = true;
            demoTimer = 0f;
        }

        public void TriggerHitFlash(float intensity = 1f) => hitFlash = Mathf.Clamp01(intensity);

        public void SetCombatPose(FighterState state, PunchType punch, float normalizedProgress, float duration)
        {
            if (visualState != state)
            {
                visualState = state;
                stateTimer = 0f;
            }
            activePunch = punch;
            stateDuration = Mathf.Max(0.05f, duration);
            stateTimer = normalizedProgress * stateDuration;
            UpdateVisorAndTelegraph(normalizedProgress);
        }

        private void UpdateVisorAndTelegraph(float norm)
        {
            if (builder == null) return;

            if (visualState == FighterState.Idle || visualState == FighterState.Recovery)
            {
                builder.RestoreBaseVisorColor();
            }
            else
            {
                Color glow = new Color(1.0f, 0.55f, 0.14f);
                float boost = 1.85f;
                switch (visualState)
                {
                    case FighterState.Windup:
                    case FighterState.StrikeActive:
                        glow = activePunch == PunchType.PartSignature
                            ? new Color(1.0f, 0.85f, 0.18f)
                            : new Color(1.0f, 0.28f, 0.08f);
                        boost = activePunch == PunchType.PartSignature ? 2.9f : 2.4f;
                        break;
                    case FighterState.HitStun:
                    case FighterState.GuardBroken:
                        glow = new Color(1.0f, 0.18f, 0.18f);
                        boost = 2.2f;
                        break;
                    case FighterState.Stunned:
                    case FighterState.KnockedDown:
                        glow = new Color(1.0f, 0.78f, 0.16f);
                        boost = 1.7f;
                        break;
                    case FighterState.KO:
                        glow = new Color(0.24f, 0.10f, 0.08f);
                        boost = 0.65f;
                        break;
                    case FighterState.Victory:
                        glow = new Color(0.32f, 1.0f, 0.45f);
                        boost = 2.2f;
                        break;
                }
                builder.SetVisorExpressionColor(glow, boost);
            }

            if (telegraphRing != null && telegraphMat != null)
            {
                bool showTele = visualState == FighterState.Windup;
                telegraphRing.SetActive(showTele);
                if (showTele)
                {
                    Transform tip;
                    if (activePunch == PunchType.PartSignature && (activeSignature == SignatureEffectKind.IronHeadbutt))
                        tip = builder.HeadPivot != null ? builder.HeadPivot : builder.TorsoPivot;
                    else if (activePunch == PunchType.PartSignature && (activeSignature == SignatureEffectKind.ThermalBlast || activeSignature == SignatureEffectKind.SteamOverclock || activeSignature == SignatureEffectKind.AirCannon))
                        tip = builder.TorsoPivot != null ? builder.TorsoPivot : builder.RightGloveTip;
                    else if (activePunch == PunchType.PartSignature && activeSignature == SignatureEffectKind.BucklerParryBash)
                        tip = builder.LeftGloveTip;
                    else
                    {
                        bool isLeft = activePunch == PunchType.LeftJab || activePunch == PunchType.LeftHook;
                        tip = isLeft ? builder.LeftGloveTip : builder.RightGloveTip;
                    }

                    if (tip != null)
                    {
                        telegraphRing.transform.position = tip.position;
                        float basePulse = activePunch == PunchType.PartSignature ? 0.36f : 0.28f;
                        float pulse = basePulse + Mathf.Sin(norm * Mathf.PI) * 0.24f;
                        telegraphRing.transform.localScale = Vector3.one * pulse;
                        Color c;
                        if (activePunch == PunchType.PartSignature)
                            c = new Color(0.22f, 0.96f, 1.0f, 0.92f);
                        else if (activePunch == PunchType.Uppercut || activePunch == PunchType.Special1 || activePunch == PunchType.Special2)
                            c = new Color(1f, 0.18f, 0.18f, 0.88f);
                        else if (activePunch == PunchType.LeftHook || activePunch == PunchType.RightHook)
                            c = new Color(1f, 0.54f, 0.08f, 0.90f);
                        else
                            c = new Color(1f, 0.92f, 0.2f, 0.78f);
                        telegraphMat.color = c;
                    }
                }
            }

            bool emitL = visualState == FighterState.StrikeActive && (activePunch == PunchType.LeftJab || activePunch == PunchType.LeftHook || activePunch == PunchType.Special1 || activePunch == PunchType.Special2 || activePunch == PunchType.PartSignature);
            bool emitR = visualState == FighterState.StrikeActive && (activePunch == PunchType.RightCross || activePunch == PunchType.RightHook || activePunch == PunchType.Uppercut || activePunch == PunchType.Special1 || activePunch == PunchType.Special2 || activePunch == PunchType.PartSignature);
            builder.SetTrailsEmitting(emitL, emitR);
        }

        private void LateUpdate()
        {
            if (builder == null || builder.PelvisPivot == null) return;

            if (playingDemoCombo)
            {
                demoTimer += Time.deltaTime;
                if (demoTimer < 0.25f)
                    SetCombatPose(FighterState.StrikeActive, PunchType.LeftJab, demoTimer / 0.25f, 0.25f);
                else if (demoTimer < 0.55f)
                    SetCombatPose(FighterState.StrikeActive, PunchType.RightCross, (demoTimer - 0.25f) / 0.30f, 0.30f);
                else if (demoTimer < 0.95f)
                    SetCombatPose(FighterState.StrikeActive, PunchType.Uppercut, (demoTimer - 0.55f) / 0.40f, 0.40f);
                else
                {
                    playingDemoCombo = false;
                    SetCombatPose(FighterState.Idle, PunchType.LeftJab, 0f, 0.2f);
                }
            }

            float dt = Time.deltaTime;
            idlePhase += dt * (isShowcaseMode ? 2.4f : 4.2f);
            float t = stateDuration > 0.001f ? Mathf.Clamp01(stateTimer / stateDuration) : 0f;

            if (hitShakeTimer > 0f) hitShakeTimer = Mathf.Max(0f, hitShakeTimer - dt);
            if (guardRecoilTimer > 0f) guardRecoilTimer = Mathf.Max(0f, guardRecoilTimer - dt);

            if (hitFlash > 0f)
            {
                hitFlash = Mathf.Max(0f, hitFlash - dt * 6.5f);
                builder.SetHitFlash(hitFlash);
            }
            if (bouncePop > 0f)
            {
                bouncePop = Mathf.Max(0f, bouncePop - dt * 4.5f);
                float s = 1f + Mathf.Sin(bouncePop * Mathf.PI) * 0.12f;
                transform.localScale = Vector3.one * (builder.BaseRigScale * s);
            }
            else
            {
                transform.localScale = Vector3.one * builder.BaseRigScale;
            }

            UpdateModularMechPoses(t);
            UpdateKineticParts(dt);
        }

        public void UpdateKineticParts(float dt)
        {
            if (dt <= 0f) return;
            if (builder == null) builder = GetComponent<RobotBuilder>();
            if (builder == null) return;
            var kinetics = builder.ActiveKineticParts;
            if (kinetics == null || kinetics.Count == 0) return;

            kineticTime += dt;

            bool isKO = visualState == FighterState.KO || visualState == FighterState.KnockedDown;
            bool isHit = visualState == FighterState.HitStun || visualState == FighterState.GuardBroken;
            bool isGuard = visualState == FighterState.Guarding;
            bool isWindup = visualState == FighterState.Windup;
            bool isStrike = visualState == FighterState.StrikeActive;
            bool isSig = activePunch == PunchType.PartSignature;

            bool isLeftPunch = activePunch == PunchType.LeftJab ||
                               activePunch == PunchType.LeftHook ||
                               activePunch == PunchType.Special2 ||
                               (isSig && (activeSignature == SignatureEffectKind.GuardShatter ||
                                          activeSignature == SignatureEffectKind.BucklerParryBash));
            bool isRightPunch = activePunch == PunchType.RightCross ||
                                activePunch == PunchType.RightHook ||
                                activePunch == PunchType.Uppercut ||
                                activePunch == PunchType.Special1 ||
                                activePunch == PunchType.Special2 ||
                                (isSig && (activeSignature == SignatureEffectKind.HookPull ||
                                           activeSignature == SignatureEffectKind.GuardShatter ||
                                           activeSignature == SignatureEffectKind.ChainHaymaker ||
                                           activeSignature == SignatureEffectKind.LeapHook));

            float exertion;
            if (isKO) exertion = 0.05f;
            else if (isHit) exertion = 0.5f;
            else if (isStrike) exertion = isSig ? 1.2f : 1.0f;
            else if (isWindup) exertion = 0.75f;
            else if (isShowcaseMode) exertion = playingDemoCombo ? 0.85f : 0.15f;
            else exertion = 0.25f + moveSpeedNorm * 0.35f;

            float blend = 1f - Mathf.Exp(-14f * dt);

            for (int i = 0; i < kinetics.Count; i++)
            {
                var k = kinetics[i];
                if (k == null || k.transform == null || k.spec == null) continue;

                Vector3 axis = k.spec.localAxis.sqrMagnitude > 0.0001f ? k.spec.localAxis.normalized : Vector3.forward;
                float targetDrive;
                switch (k.spec.reactTrigger)
                {
                    case KineticReactTrigger.Always:
                        targetDrive = 0.25f + exertion * 0.4f;
                        break;
                    case KineticReactTrigger.LeftPunch:
                        targetDrive = (isStrike && isLeftPunch) ? 1.0f
                            : (isWindup && isLeftPunch) ? -0.35f
                            : (playingDemoCombo ? Mathf.Max(0f, Mathf.Sin(demoTimer * 6f)) : 0f);
                        break;
                    case KineticReactTrigger.RightPunch:
                        targetDrive = (isStrike && isRightPunch) ? 1.0f
                            : (isWindup && isRightPunch) ? -0.35f
                            : (playingDemoCombo ? Mathf.Max(0f, -Mathf.Sin(demoTimer * 6f)) : 0f);
                        break;
                    case KineticReactTrigger.GuardBrace:
                        targetDrive = isGuard
                            ? (1.0f + (guardRecoilTimer > 0f ? 0.35f : 0f))
                            : ((isStrike && isSig && activeSignature == SignatureEffectKind.BucklerParryBash) ? 1.0f : 0f);
                        break;
                    case KineticReactTrigger.LegLoad:
                        targetDrive = Mathf.Clamp01(0.18f + moveSpeedNorm * 0.45f
                            + ((isWindup && isSig && activeSignature == SignatureEffectKind.LeapHook) ? 0.85f : 0f)
                            + (isHit ? 0.45f : 0f)
                            - ((isStrike && isSig && activeSignature == SignatureEffectKind.LeapHook) ? 0.45f : 0f));
                        break;
                    default: // CombatExertion
                        targetDrive = exertion;
                        break;
                }

                k.smoothedDrive = Mathf.Lerp(k.smoothedDrive, targetDrive, blend);

                switch (k.spec.motionType)
                {
                    case KineticMotionType.Spin:
                    {
                        float speed = isKO
                            ? k.spec.idleSpeed * 0.08f
                            : (k.spec.idleSpeed + k.spec.combatAmplitude * Mathf.Abs(k.smoothedDrive));
                        if (isHit) speed *= -0.45f;
                        k.spinAngle = (k.spinAngle + speed * dt) % 360f;
                        k.transform.localRotation = k.baseLocalRot * Quaternion.AngleAxis(k.spinAngle, axis);
                        break;
                    }
                    case KineticMotionType.HingeFlutter:
                    {
                        float wave = Mathf.Sin(kineticTime * k.spec.idleSpeed + k.spec.phaseOffset + (k.isMirrored ? Mathf.PI : 0f));
                        float angle = wave * k.spec.idleAmplitude + k.smoothedDrive * k.spec.combatAmplitude;
                        if (k.spec.clampPositive) angle = Mathf.Max(0f, angle);
                        k.transform.localRotation = k.baseLocalRot * Quaternion.AngleAxis(angle, axis);
                        break;
                    }
                    case KineticMotionType.PistonPump:
                    {
                        float wave = Mathf.Sin(kineticTime * k.spec.idleSpeed + k.spec.phaseOffset + (k.isMirrored ? Mathf.PI : 0f));
                        float offset = wave * k.spec.idleAmplitude + k.smoothedDrive * k.spec.combatAmplitude;
                        if (k.spec.clampPositive) offset = Mathf.Max(0f, offset);
                        k.transform.localPosition = k.baseLocalPos + axis * offset;
                        break;
                    }
                    case KineticMotionType.CoilCompress:
                    {
                        float legWave = moveSpeedNorm > 0.04f
                            ? Mathf.Sin(walkPhase + (k.isMirrored ? Mathf.PI : 0f))
                            : Mathf.Sin(kineticTime * k.spec.idleSpeed + k.spec.phaseOffset);
                        float comp = Mathf.Clamp(legWave * k.spec.idleAmplitude + k.smoothedDrive * k.spec.combatAmplitude, -0.08f, 0.28f);
                        Vector3 sc = k.baseLocalScale;
                        sc.x *= 1f + (1f - Mathf.Abs(axis.x)) * comp * 0.14f - Mathf.Abs(axis.x) * comp;
                        sc.y *= 1f + (1f - Mathf.Abs(axis.y)) * comp * 0.14f - Mathf.Abs(axis.y) * comp;
                        sc.z *= 1f + (1f - Mathf.Abs(axis.z)) * comp * 0.14f - Mathf.Abs(axis.z) * comp;
                        k.transform.localScale = sc;
                        break;
                    }
                }
            }
        }

        private void UpdateModularMechPoses(float t)
        {
            float baseY = builder.BasePelvisHeight > 0.1f ? builder.BasePelvisHeight : 0.96f;
            float bob = Mathf.Sin(idlePhase) * 0.026f;
            Vector3 pelvisPos = new Vector3(0f, baseY + bob, 0f);
            Vector3 pelvisRot = isShowcaseMode ? new Vector3(0f, 14f, 0f) : new Vector3(0f, 18f, 0f);
            Vector3 torsoRot = isShowcaseMode ? new Vector3(4f, -8f, 0f) : new Vector3(8f, -12f, 0f);
            Vector3 headRot = isShowcaseMode ? new Vector3(-2f, -4f, 0f) : new Vector3(-4f, -6f, 0f);

            // Forearms in Seri A point along +Z at local zero; slight shoulder forward tilt & elbow lift forms natural boxing guard.
            Vector3 lShoulderRot = isShowcaseMode ? new Vector3(-12f, 14f, 10f) : new Vector3(-18f, 18f, 10f);
            Vector3 lElbowRot = isShowcaseMode ? new Vector3(-18f, 16f, 0f) : new Vector3(-24f, 20f, 0f);
            Vector3 rShoulderRot = isShowcaseMode ? new Vector3(-16f, -14f, -10f) : new Vector3(-22f, -18f, -10f);
            Vector3 rElbowRot = isShowcaseMode ? new Vector3(-22f, -16f, 0f) : new Vector3(-28f, -20f, 0f);
            Vector3 lLegRot = new Vector3(-6f, 0f, 0f);
            Vector3 rLegRot = new Vector3(8f, 0f, 0f);

            float guardBob = Mathf.Sin(idlePhase * 2f) * (isShowcaseMode ? 2.2f : 3.8f);
            lShoulderRot.x += guardBob;
            rShoulderRot.x -= guardBob;

            if (moveSpeedNorm > 0.04f && (visualState == FighterState.Idle || visualState == FighterState.Guarding || visualState == FighterState.Recovery))
            {
                walkPhase += Time.deltaTime * (4.8f + moveSpeedNorm * 2.5f);
                float stride = Mathf.Sin(walkPhase) * 20f * moveSpeedNorm;
                float stomp = Mathf.Abs(Mathf.Sin(walkPhase));
                lLegRot.x += stride;
                rLegRot.x -= stride;
                pelvisPos.y -= (1f - stomp) * 0.045f * moveSpeedNorm;
                torsoRot.x += moveVelocityNorm.y * 8f;
                torsoRot.z += -moveVelocityNorm.x * 10f;
                pelvisRot.z += -moveVelocityNorm.x * 4f;
            }

            switch (visualState)
            {
                case FighterState.Guarding:
                    float gr = guardRecoilTimer > 0f ? Mathf.Sin((guardRecoilTimer / 0.18f) * Mathf.PI) : 0f;
                    torsoRot = new Vector3(12f - 14f * gr, 0f, 0f);
                    pelvisPos.y = baseY - 0.06f;
                    pelvisPos.z = -0.10f * gr;
                    lShoulderRot = new Vector3(-34f + 10f * gr, 26f, 6f);
                    lElbowRot = new Vector3(-32f, 32f, 0f);
                    rShoulderRot = new Vector3(-34f + 10f * gr, -26f, -6f);
                    rElbowRot = new Vector3(-32f, -32f, 0f);
                    break;

                case FighterState.SlipLeft:
                {
                    float sl = Mathf.Sin(t * Mathf.PI);
                    if (isAcrobaticRig)
                    {
                        pelvisPos.x = -0.58f * sl;
                        pelvisPos.y = Mathf.Lerp(baseY, 0.36f, sl);
                        pelvisRot = new Vector3(12f * sl, 18f, t * 360f);
                        torsoRot = new Vector3(38f * sl, -10f, 0f);
                        headRot = new Vector3(18f * sl, 0f, 0f);
                        lShoulderRot = new Vector3(-48f * sl, 28f, 24f);
                        lElbowRot = new Vector3(-75f * sl, 0f, 0f);
                        rShoulderRot = new Vector3(-48f * sl, -28f, -24f);
                        rElbowRot = new Vector3(-75f * sl, 0f, 0f);
                        lLegRot = new Vector3(-62f * sl, 0f, 8f);
                        rLegRot = new Vector3(-62f * sl, 0f, -8f);
                    }
                    else
                    {
                        pelvisPos.x = -0.34f * sl;
                        pelvisPos.y = baseY - 0.14f * sl;
                        torsoRot = new Vector3(16f, -18f, 24f * sl);
                        headRot = new Vector3(-6f, 14f, -10f * sl);
                    }
                    break;
                }

                case FighterState.SlipRight:
                {
                    float sr = Mathf.Sin(t * Mathf.PI);
                    if (isAcrobaticRig)
                    {
                        pelvisPos.x = 0.58f * sr;
                        pelvisPos.y = Mathf.Lerp(baseY, 0.36f, sr);
                        pelvisRot = new Vector3(12f * sr, 18f, -t * 360f);
                        torsoRot = new Vector3(38f * sr, 10f, 0f);
                        headRot = new Vector3(18f * sr, 0f, 0f);
                        lShoulderRot = new Vector3(-48f * sr, 28f, 24f);
                        lElbowRot = new Vector3(-75f * sr, 0f, 0f);
                        rShoulderRot = new Vector3(-48f * sr, -28f, -24f);
                        rElbowRot = new Vector3(-75f * sr, 0f, 0f);
                        lLegRot = new Vector3(-62f * sr, 0f, 8f);
                        rLegRot = new Vector3(-62f * sr, 0f, -8f);
                    }
                    else
                    {
                        pelvisPos.x = 0.34f * sr;
                        pelvisPos.y = baseY - 0.14f * sr;
                        torsoRot = new Vector3(16f, 18f, -24f * sr);
                        headRot = new Vector3(-6f, -14f, 10f * sr);
                    }
                    break;
                }

                case FighterState.Windup:
                    ApplyWindupPose(baseY, t, ref pelvisPos, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot);
                    break;

                case FighterState.StrikeActive:
                    ApplyStrikePose(baseY, t, ref pelvisPos, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot);
                    break;

                case FighterState.Recovery:
                    ApplyStrikePose(baseY, (1f - t) * 0.45f, ref pelvisPos, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot);
                    break;

                case FighterState.HitStun:
                {
                    float recoil = Mathf.Sin(t * Mathf.PI) * hitReactionStrength;
                    float rattle = hitShakeTimer > 0f ? Mathf.Sin(Time.time * 75f) * 0.035f : 0f;
                    pelvisPos.x += rattle;

                    switch (lastHitDirection)
                    {
                        case HitDirection.FromLeft:
                            pelvisPos.z = -0.22f * recoil;
                            pelvisPos.x += 0.10f * recoil;
                            pelvisRot = new Vector3(-12f * recoil, 16f, -10f * recoil);
                            torsoRot = new Vector3(-20f * recoil, 32f * recoil, -18f * recoil);
                            headRot = new Vector3(-22f * recoil, 42f * recoil, -16f * recoil);
                            lLegRot = new Vector3(24f * recoil, 0f, -6f);
                            rLegRot = new Vector3(-16f * recoil, 0f, 6f);
                            break;
                        case HitDirection.FromRight:
                            pelvisPos.z = -0.22f * recoil;
                            pelvisPos.x -= 0.10f * recoil;
                            pelvisRot = new Vector3(-12f * recoil, 16f, 10f * recoil);
                            torsoRot = new Vector3(-20f * recoil, -32f * recoil, 18f * recoil);
                            headRot = new Vector3(-22f * recoil, -42f * recoil, 16f * recoil);
                            lLegRot = new Vector3(-16f * recoil, 0f, -6f);
                            rLegRot = new Vector3(24f * recoil, 0f, 6f);
                            break;
                        case HitDirection.Uppercut:
                            pelvisPos.y = baseY + 0.08f * recoil;
                            pelvisPos.z = -0.24f * recoil;
                            pelvisRot = new Vector3(-18f * recoil, 12f, 0f);
                            torsoRot = new Vector3(-34f * recoil, 10f * recoil, 0f);
                            headRot = new Vector3(-48f * recoil, 14f * recoil, 0f);
                            break;
                        case HitDirection.HookPull:
                            // Yanked abruptly FORWARD off balance by the meathook!
                            pelvisPos.z = 0.28f * recoil;
                            pelvisPos.y = baseY - 0.10f * recoil;
                            pelvisRot = new Vector3(14f * recoil, -12f * recoil, 0f);
                            torsoRot = new Vector3(32f * recoil, -20f * recoil, 10f * recoil);
                            headRot = new Vector3(24f * recoil, -14f * recoil, 0f);
                            break;
                        default:
                            pelvisPos.z = -0.25f * recoil;
                            pelvisRot = new Vector3(-12f * recoil, 14f, 0f);
                            torsoRot = new Vector3(-26f * recoil, 14f * recoil, 0f);
                            headRot = new Vector3(-30f * recoil, 16f * recoil, 0f);
                            lLegRot = new Vector3(20f * recoil, 0f, 0f);
                            rLegRot = new Vector3(-14f * recoil, 0f, 0f);
                            break;
                    }
                    lShoulderRot.x += 22f * recoil;
                    lShoulderRot.z += 16f * recoil;
                    rShoulderRot.x += 22f * recoil;
                    rShoulderRot.z -= 16f * recoil;
                    break;
                }

                case FighterState.GuardBroken:
                    float gb = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.z = -0.20f * gb;
                    torsoRot = new Vector3(-22f * gb, 0f, 0f);
                    lShoulderRot = new Vector3(-12f, -26f, 38f);
                    lElbowRot = new Vector3(14f, 0f, 0f);
                    rShoulderRot = new Vector3(-12f, 26f, -38f);
                    rElbowRot = new Vector3(14f, 0f, 0f);
                    break;

                case FighterState.Stunned:
                    float sway = Mathf.Sin(Time.time * 9.5f);
                    pelvisPos.x = sway * 0.09f;
                    torsoRot = new Vector3(-8f, sway * 16f, sway * 16f);
                    headRot = new Vector3(10f, sway * 24f, -sway * 18f);
                    lShoulderRot = new Vector3(-10f, 8f, 24f);
                    lElbowRot = new Vector3(-12f, 0f, 0f);
                    rShoulderRot = new Vector3(-10f, -8f, -24f);
                    rElbowRot = new Vector3(-12f, 0f, 0f);
                    lLegRot = new Vector3(sway * 12f, 0f, 0f);
                    rLegRot = new Vector3(-sway * 12f, 0f, 0f);
                    break;

                case FighterState.KnockedDown:
                case FighterState.KO:
                    float fall = Mathf.Clamp01(t * 1.45f);
                    pelvisPos = Vector3.Lerp(new Vector3(0f, baseY, 0f), new Vector3(0f, 0.24f, -0.55f), fall);
                    pelvisRot = Vector3.Lerp(Vector3.zero, new Vector3(-84f, 0f, 12f), fall);
                    torsoRot = new Vector3(-10f * fall, 0f, 0f);
                    lShoulderRot = new Vector3(-8f, 16f, 36f * fall);
                    rShoulderRot = new Vector3(-8f, -16f, -36f * fall);
                    break;

                case FighterState.Victory:
                    float pump = Mathf.Abs(Mathf.Sin(Time.time * 5.2f));
                    pelvisPos.y = baseY + pump * 0.08f;
                    torsoRot = new Vector3(-8f, Mathf.Sin(Time.time * 2.5f) * 14f, 0f);
                    lShoulderRot = new Vector3(-148f + pump * 16f, 10f, 18f);
                    lElbowRot = new Vector3(-16f, 0f, 0f);
                    rShoulderRot = new Vector3(-148f + (1f - pump) * 16f, -10f, -18f);
                    rElbowRot = new Vector3(-16f, 0f, 0f);
                    break;
            }

            bool doingAcrobaticRoll = isAcrobaticRig && (visualState == FighterState.SlipLeft || visualState == FighterState.SlipRight);
            float lerpSpeed = Application.isPlaying
                ? Time.deltaTime * (doingAcrobaticRoll ? 22f : ((visualState == FighterState.StrikeActive || visualState == FighterState.HitStun) ? 24f : 13.5f))
                : 1f;
            builder.PelvisPivot.localPosition = Vector3.Lerp(builder.PelvisPivot.localPosition, pelvisPos, lerpSpeed);
            builder.PelvisPivot.localRotation = doingAcrobaticRoll
                ? Quaternion.Euler(pelvisRot)
                : Quaternion.Slerp(builder.PelvisPivot.localRotation, Quaternion.Euler(pelvisRot), lerpSpeed);
            builder.TorsoPivot.localRotation = Quaternion.Slerp(builder.TorsoPivot.localRotation, Quaternion.Euler(torsoRot), lerpSpeed);
            builder.HeadPivot.localRotation = Quaternion.Slerp(builder.HeadPivot.localRotation, Quaternion.Euler(headRot), lerpSpeed);
            builder.LeftShoulderPivot.localRotation = Quaternion.Slerp(builder.LeftShoulderPivot.localRotation, Quaternion.Euler(lShoulderRot), lerpSpeed);
            builder.LeftElbowPivot.localRotation = Quaternion.Slerp(builder.LeftElbowPivot.localRotation, Quaternion.Euler(lElbowRot), lerpSpeed);
            builder.RightShoulderPivot.localRotation = Quaternion.Slerp(builder.RightShoulderPivot.localRotation, Quaternion.Euler(rShoulderRot), lerpSpeed);
            builder.RightElbowPivot.localRotation = Quaternion.Slerp(builder.RightElbowPivot.localRotation, Quaternion.Euler(rElbowRot), lerpSpeed);
            builder.LeftLegPivot.localRotation = Quaternion.Slerp(builder.LeftLegPivot.localRotation, Quaternion.Euler(lLegRot), lerpSpeed);
            builder.RightLegPivot.localRotation = Quaternion.Slerp(builder.RightLegPivot.localRotation, Quaternion.Euler(rLegRot), lerpSpeed);
        }

        private void ApplyWindupPose(float baseY, float t, ref Vector3 pelvisPos, ref Vector3 torsoRot,
            ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl)
        {
            switch (activePunch)
            {
                case PunchType.LeftJab:
                    torsoRot = new Vector3(8f, -22f * t, 0f);
                    lSh = new Vector3(-16f, 12f, 16f * t);
                    lEl = new Vector3(-38f, 18f, 0f);
                    break;
                case PunchType.RightCross:
                    torsoRot = new Vector3(10f, 28f * t, 0f);
                    rSh = new Vector3(-12f, -26f * t, -18f * t);
                    rEl = new Vector3(-42f, -16f, 0f);
                    break;
                case PunchType.LeftHook:
                    torsoRot = new Vector3(12f, -42f * t, 12f * t);
                    lSh = new Vector3(-36f, -38f * t, 52f * t);
                    lEl = new Vector3(-10f, 20f, 0f);
                    break;
                case PunchType.RightHook:
                    torsoRot = new Vector3(12f, 42f * t, -12f * t);
                    rSh = new Vector3(-36f, 38f * t, -52f * t);
                    rEl = new Vector3(-10f, -20f, 0f);
                    break;
                case PunchType.Uppercut:
                case PunchType.Special1:
                    pelvisPos.y = baseY - 0.16f * t;
                    torsoRot = new Vector3(22f * t, 24f * t, 0f);
                    rSh = new Vector3(16f, -16f, -18f);
                    rEl = new Vector3(-14f, 0f, 0f);
                    break;
                case PunchType.Special2:
                    pelvisPos.y = baseY - 0.14f * t;
                    torsoRot = new Vector3(18f * t, 0f, 0f);
                    break;
                case PunchType.PartSignature:
                    ApplySignatureWindup(baseY, t, ref pelvisPos, ref torsoRot, ref lSh, ref lEl, ref rSh, ref rEl);
                    break;
            }
        }

        private void ApplyStrikePose(float baseY, float t, ref Vector3 pelvisPos, ref Vector3 torsoRot,
            ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl)
        {
            float snap = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
            pelvisPos.z = 0.22f * snap;
            switch (activePunch)
            {
                case PunchType.LeftJab:
                    torsoRot = new Vector3(12f, 22f * snap, 0f);
                    lSh = new Vector3(-82f, 8f, 6f);
                    lEl = new Vector3(76f, 0f, 0f);
                    break;
                case PunchType.RightCross:
                    torsoRot = new Vector3(14f, -34f * snap, 0f);
                    rSh = new Vector3(-84f, -8f, -6f);
                    rEl = new Vector3(78f, 0f, 0f);
                    break;
                case PunchType.LeftHook:
                    torsoRot = new Vector3(10f, 44f * snap, -8f * snap);
                    lSh = new Vector3(-58f, 36f * snap, 54f);
                    lEl = new Vector3(22f, 46f, 0f);
                    break;
                case PunchType.RightHook:
                    torsoRot = new Vector3(10f, -44f * snap, 8f * snap);
                    rSh = new Vector3(-58f, -36f * snap, -54f);
                    rEl = new Vector3(22f, -46f, 0f);
                    break;
                case PunchType.Uppercut:
                case PunchType.Special1:
                    pelvisPos.y = baseY + 0.08f;
                    torsoRot = new Vector3(-16f * snap, -22f * snap, 0f);
                    rSh = new Vector3(-68f * snap, -12f, -10f);
                    rEl = new Vector3(-14f, 0f, 0f);
                    break;
                case PunchType.Special2:
                    float flurry = Mathf.Sin(t * Mathf.PI * 4f);
                    torsoRot = new Vector3(14f, flurry * 28f, 0f);
                    lSh = new Vector3(-80f, 12f, 8f);
                    lEl = new Vector3(flurry > 0f ? 70f : -12f, 0f, 0f);
                    rSh = new Vector3(-80f, -12f, -8f);
                    rEl = new Vector3(flurry <= 0f ? 70f : -12f, 0f, 0f);
                    break;
                case PunchType.PartSignature:
                    ApplySignatureStrike(baseY, t, snap, ref pelvisPos, ref torsoRot, ref lSh, ref lEl, ref rSh, ref rEl);
                    break;
            }
        }

        private void ApplySignatureWindup(float baseY, float t, ref Vector3 pelvisPos, ref Vector3 torsoRot,
            ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl)
        {
            switch (activeSignature)
            {
                case SignatureEffectKind.HookPull: // 06 Kanca Kollu: wide arcing hook chamber out to the side
                case SignatureEffectKind.WhipSnare:
                case SignatureEffectKind.ChainHaymaker:
                    pelvisPos.y = baseY - 0.12f * t;
                    torsoRot = new Vector3(14f, 52f * t, -16f * t);
                    rSh = new Vector3(-42f, 62f * t, -68f * t);
                    rEl = new Vector3(-8f, -24f, 0f);
                    lSh = new Vector3(-28f, 22f, 12f);
                    break;
                case SignatureEffectKind.LeapHook: // 11 Yaylı Bacak / 27 Kanatlı: deep coil crouch before spring jump
                case SignatureEffectKind.AeroDiveKick:
                    pelvisPos.y = baseY - 0.30f * t;
                    torsoRot = new Vector3(28f * t, 36f * t, 0f);
                    rSh = new Vector3(12f, 28f * t, -48f * t);
                    break;
                case SignatureEffectKind.GuardShatter: // 14 Kriko Yumruk: twin-piston pullback
                case SignatureEffectKind.WindbreakerSlash:
                case SignatureEffectKind.OpticalSnipe:
                    pelvisPos.y = baseY - 0.16f * t;
                    torsoRot = new Vector3(-8f * t, 38f * t, 0f);
                    lSh = new Vector3(18f * t, 14f, 24f * t);
                    lEl = new Vector3(-56f, 0f, 0f);
                    rSh = new Vector3(24f * t, -22f, -34f * t);
                    rEl = new Vector3(-62f, 0f, 0f);
                    break;
                case SignatureEffectKind.BladeCyclone:
                case SignatureEffectKind.TurboOverboost:
                    pelvisPos.y = baseY - 0.22f * t;
                    torsoRot = new Vector3(22f * t, -45f * t, 0f);
                    lSh = new Vector3(-34f, 44f * t, 54f * t);
                    rSh = new Vector3(-34f, -44f * t, -54f * t);
                    break;
                case SignatureEffectKind.IronHeadbutt: // 08 Perçinli Kask / 18 Akrep: arch torso backward
                case SignatureEffectKind.ScorpionTailLash:
                    pelvisPos.z = -0.16f * t;
                    torsoRot = new Vector3(-34f * t, 0f, 0f);
                    lSh = new Vector3(-8f, 12f, 28f * t);
                    rSh = new Vector3(-8f, -12f, -28f * t);
                    break;
                case SignatureEffectKind.BucklerParryBash: // 13 Kafes Maske: raise left buckler forward
                    pelvisPos.y = baseY - 0.10f * t;
                    torsoRot = new Vector3(12f, -28f * t, 0f);
                    lSh = new Vector3(-56f, 38f, 16f);
                    lEl = new Vector3(-42f, 32f, 0f);
                    break;
                case SignatureEffectKind.SteamOverclock:
                case SignatureEffectKind.ThermalBlast:
                case SignatureEffectKind.AirCannon:
                case SignatureEffectKind.FortressShield:
                    pelvisPos.y = baseY - 0.15f * t;
                    torsoRot = new Vector3(18f * t, 0f, 0f);
                    lSh = new Vector3(-20f, 18f, 40f * t);
                    rSh = new Vector3(-20f, -18f, -40f * t);
                    break;
                default:
                    pelvisPos.y = baseY - 0.14f * t;
                    torsoRot = new Vector3(16f, 34f * t, 0f);
                    rSh = new Vector3(-22f, -32f * t, -24f * t);
                    break;
            }
        }

        private void ApplySignatureStrike(float baseY, float t, float snap, ref Vector3 pelvisPos, ref Vector3 torsoRot,
            ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl)
        {
            switch (activeSignature)
            {
                case SignatureEffectKind.HookPull:
                case SignatureEffectKind.WhipSnare:
                {
                    float arc = Mathf.Clamp01(t / 0.55f);
                    float yank = Mathf.Clamp01((t - 0.55f) / 0.45f);
                    pelvisPos.z = 0.28f * (1f - yank * 0.85f);
                    torsoRot = new Vector3(12f, Mathf.Lerp(52f, -68f, arc) + 28f * yank, 12f * arc);
                    rSh = new Vector3(-68f, Mathf.Lerp(58f, -52f, arc), -62f * (1f - 0.4f * yank));
                    rEl = new Vector3(Mathf.Lerp(26f, -38f, yank), Mathf.Lerp(-54f, -18f, yank), 0f);
                    break;
                }
                case SignatureEffectKind.ChainHaymaker:
                case SignatureEffectKind.WindbreakerSlash:
                    pelvisPos.z = 0.30f * snap;
                    torsoRot = new Vector3(14f, -68f * snap, 16f * snap);
                    rSh = new Vector3(-74f, -48f * snap, -58f);
                    rEl = new Vector3(44f, -46f, 0f);
                    break;
                case SignatureEffectKind.LeapHook:
                case SignatureEffectKind.AeroDiveKick:
                    float airArc = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.y = baseY + 0.48f * airArc;
                    pelvisPos.z = 0.40f * snap;
                    torsoRot = new Vector3(22f, -54f * snap, 14f * snap);
                    rSh = new Vector3(-68f, -42f * snap, -54f);
                    rEl = new Vector3(26f, -42f, 0f);
                    break;
                case SignatureEffectKind.BladeCyclone:
                    pelvisPos.z = 0.28f * snap;
                    torsoRot = new Vector3(16f, t * 360f, 0f);
                    lSh = new Vector3(-64f, -20f, 68f);
                    rSh = new Vector3(-64f, 20f, -68f);
                    lEl = new Vector3(42f, 0f, 0f);
                    rEl = new Vector3(42f, 0f, 0f);
                    break;
                case SignatureEffectKind.TurboOverboost:
                    pelvisPos.z = 0.42f * snap;
                    torsoRot = new Vector3(24f * snap, -36f * snap, 0f);
                    lSh = new Vector3(-84f, 10f, 6f);
                    rSh = new Vector3(-86f, -10f, -6f);
                    rEl = new Vector3(84f, 0f, 0f);
                    break;
                case SignatureEffectKind.GuardShatter:
                case SignatureEffectKind.OpticalSnipe:
                    pelvisPos.z = 0.34f * snap;
                    torsoRot = new Vector3(18f * snap, 0f, 0f);
                    lSh = new Vector3(-86f, 6f, 4f);
                    lEl = new Vector3(82f, 0f, 0f);
                    rSh = new Vector3(-86f, -6f, -4f);
                    rEl = new Vector3(82f, 0f, 0f);
                    break;
                case SignatureEffectKind.IronHeadbutt:
                case SignatureEffectKind.ScorpionTailLash:
                    pelvisPos.z = 0.34f * snap;
                    torsoRot = new Vector3(52f * snap, 0f, 0f);
                    lSh = new Vector3(14f, 16f, 28f);
                    rSh = new Vector3(14f, -16f, -28f);
                    break;
                case SignatureEffectKind.BucklerParryBash:
                    pelvisPos.z = 0.30f * snap;
                    torsoRot = new Vector3(14f, 38f * snap, -8f * snap);
                    lSh = new Vector3(-78f, 24f, 12f);
                    lEl = new Vector3(54f, 20f, 0f);
                    break;
                case SignatureEffectKind.SteamOverclock:
                case SignatureEffectKind.ThermalBlast:
                case SignatureEffectKind.AirCannon:
                case SignatureEffectKind.FortressShield:
                    pelvisPos.z = 0.24f * snap;
                    torsoRot = new Vector3(-14f * snap, 0f, 0f);
                    lSh = new Vector3(-42f, -38f * snap, 68f * snap);
                    rSh = new Vector3(-42f, 38f * snap, -68f * snap);
                    break;
                default:
                    float seq = Mathf.Sin(t * Mathf.PI * 3f);
                    torsoRot = new Vector3(14f, seq * 32f, 0f);
                    lSh = new Vector3(-82f, 10f, 6f);
                    lEl = new Vector3(seq > 0f ? 74f : -12f, 0f, 0f);
                    rSh = new Vector3(-82f, -10f, -6f);
                    rEl = new Vector3(seq <= 0f ? 74f : -12f, 0f, 0f);
                    break;
            }
        }
    }
}
