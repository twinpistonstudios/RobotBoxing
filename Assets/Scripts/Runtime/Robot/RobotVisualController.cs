using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Robot
{
    [RequireComponent(typeof(RobotBuilder))]
    public class RobotVisualController : MonoBehaviour
    {
        private RobotBuilder builder;

        private FighterState visualState = FighterState.Idle;
        private PunchType activePunch = PunchType.LeftJab;
        private float stateTimer;
        private float stateDuration = 0.25f;
        private float hitFlash;
        private float bouncePop;
        private float idlePhase;
        private bool isShowcaseMode;
        private bool playingDemoCombo;
        private float demoTimer;

        // Footwork
        private Vector2 locomotion;      // x = strafe right, y = forward, roughly -1..1
        private Vector2 smoothedLoco;
        private float walkPhase;

        // Hit reactions: damped springs that snap the head / torso away from an impact and wobble back.
        private Vector3 headImpact, headImpactVel;
        private Vector3 torsoImpact, torsoImpactVel;
        private Vector3 pelvisImpact, pelvisImpactVel;
        private float koFallSide = 1f;

        /// <summary>Optional: the head turns slightly to keep the opponent in view.</summary>
        public Transform lookTarget;

        // Telegraph ring around attacking glove
        private GameObject telegraphRing;
        private Renderer telegraphRenderer;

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
                telegraphRing.transform.SetParent(transform, false);
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                telegraphRenderer = telegraphRing.GetComponent<Renderer>();
                telegraphRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                telegraphRenderer.sharedMaterial = new Material(shader);
                telegraphRing.SetActive(false);
            }
        }

        /// <summary>Local-space walking velocity normalised by max speed (x = right, y = forward).</summary>
        public void SetLocomotion(Vector2 normalizedLocalVelocity)
        {
            locomotion = Vector2.ClampMagnitude(normalizedLocalVelocity, 1.2f);
        }

        public void TriggerPartSwapBounce()
        {
            bouncePop = 1f;
        }

        public void TriggerDemoCombo()
        {
            playingDemoCombo = true;
            demoTimer = 0f;
        }

        /// <summary>
        /// Kicks the reaction springs. <paramref name="worldDir"/> points from attacker to this robot;
        /// strength ~0.3 for a blocked jab up to ~1.5 for a critical uppercut.
        /// </summary>
        public void ApplyImpact(Vector3 worldDir, float strength, PunchType punch)
        {
            Vector3 local = transform.InverseTransformDirection(worldDir);
            local.y = 0f;
            float side = Mathf.Clamp(local.x, -1f, 1f);
            bool upper = punch == PunchType.Uppercut || punch == PunchType.Special1;
            bool hook = punch == PunchType.LeftHook || punch == PunchType.RightHook;

            // degrees per second injected into the springs
            float k = 520f * strength;
            headImpactVel += new Vector3(upper ? -k * 1.3f : -k * 0.75f, (hook ? -side * k * 1.2f : -side * k * 0.35f), side * k * 0.4f);
            torsoImpactVel += new Vector3(-k * 0.35f, -side * k * 0.45f, side * k * 0.2f);
            pelvisImpactVel += new Vector3(0f, 0f, -1.1f * strength);
            koFallSide = side >= 0f ? 1f : -1f;
        }

        private static void StepSpring(ref Vector3 x, ref Vector3 v, float dt, float stiffness, float damping)
        {
            // semi-implicit Euler, stable for the small dt range we see (hit-stop clamps dt near 0)
            v += (-stiffness * x - damping * v) * dt;
            x += v * dt;
        }

        public void TriggerHitFlash(float intensity = 1f)
        {
            hitFlash = Mathf.Clamp01(intensity) * 0.6f;
        }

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
            var visor = builder.VisorController;
            if (visor != null)
            {
                switch (visualState)
                {
                    case FighterState.Windup:
                    case FighterState.StrikeActive:
                        visor.ApplyExpression(VisorExpression.Angry);
                        break;
                    case FighterState.HitStun:
                    case FighterState.GuardBroken:
                        visor.ApplyExpression(VisorExpression.Hit);
                        break;
                    case FighterState.Stunned:
                    case FighterState.KnockedDown:
                        visor.ApplyExpression(VisorExpression.Stunned);
                        break;
                    case FighterState.KO:
                        visor.ApplyExpression(VisorExpression.KO);
                        break;
                    case FighterState.Victory:
                        visor.ApplyExpression(VisorExpression.Victory);
                        break;
                    default:
                        visor.ApplyExpression(VisorExpression.Neutral);
                        break;
                }
            }

            if (telegraphRing != null)
            {
                bool showTele = visualState == FighterState.Windup;
                telegraphRing.SetActive(showTele);
                if (showTele)
                {
                    bool isLeft = activePunch == PunchType.LeftJab || activePunch == PunchType.LeftHook;
                    Transform tip = isLeft ? builder.LeftGloveTip : builder.RightGloveTip;
                    if (tip != null)
                    {
                        telegraphRing.transform.position = tip.position;
                        float pulse = 0.28f + Mathf.Sin(norm * Mathf.PI) * 0.22f;
                        telegraphRing.transform.localScale = Vector3.one * pulse;
                        Color c = (activePunch == PunchType.Uppercut || activePunch == PunchType.Special1 || activePunch == PunchType.Special2)
                            ? new Color(1f, 0.18f, 0.18f, 0.85f)
                            : (activePunch == PunchType.LeftHook || activePunch == PunchType.RightHook
                                ? new Color(1f, 0.6f, 0.1f, 0.85f)
                                : new Color(1f, 0.92f, 0.2f, 0.8f));
                        telegraphRenderer.sharedMaterial.color = c;
                    }
                }
            }

            bool emitL = visualState == FighterState.StrikeActive && (activePunch == PunchType.LeftJab || activePunch == PunchType.LeftHook || activePunch == PunchType.Special1 || activePunch == PunchType.Special2);
            bool emitR = visualState == FighterState.StrikeActive && (activePunch == PunchType.RightCross || activePunch == PunchType.RightHook || activePunch == PunchType.Uppercut || activePunch == PunchType.Special1 || activePunch == PunchType.Special2);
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

            idlePhase += Time.deltaTime * (isShowcaseMode ? 2.4f : 4.2f);
            float t = stateDuration > 0.001f ? Mathf.Clamp01(stateTimer / stateDuration) : 0f;

            // Decay hit flash & swap bounce
            if (hitFlash > 0f)
            {
                hitFlash = Mathf.Max(0f, hitFlash - IronKnuckle.Combat.CinemaTime.Delta * 9f);
                builder.SetHitFlash(hitFlash);
            }
            if (bouncePop > 0f)
            {
                bouncePop = Mathf.Max(0f, bouncePop - Time.deltaTime * 4.5f);
                float s = 1f + Mathf.Sin(bouncePop * Mathf.PI) * 0.12f;
                transform.localScale = Vector3.one * s;
            }
            else
            {
                transform.localScale = Vector3.one;
            }

            // Base boxing stance targets
            float bob = Mathf.Sin(idlePhase) * 0.035f;
            Vector3 pelvisPos = new Vector3(0f, builder.BasePelvisHeight + bob, 0f);
            Vector3 pelvisRot = new Vector3(0f, 18f, 0f);
            Vector3 torsoRot = new Vector3(8f, -12f, 0f);
            Vector3 headRot = new Vector3(-4f, -6f, 0f);
            Vector3 lShoulderRot = new Vector3(-68f, 22f, 10f);
            Vector3 lElbowRot = new Vector3(-72f, 0f, 0f);
            Vector3 rShoulderRot = new Vector3(-68f, -22f, -10f);
            Vector3 rElbowRot = new Vector3(-78f, 0f, 0f);
            Vector3 lLegRot = new Vector3(-6f, 0f, 0f);
            Vector3 rLegRot = new Vector3(8f, 0f, 0f);

            float guardBob = Mathf.Sin(idlePhase * 2f) * 4f;
            lShoulderRot.x += guardBob;
            rShoulderRot.x -= guardBob;

            // Boxer footwork: legs swing from the hip, body bobs and leans into the step.
            smoothedLoco = Vector2.Lerp(smoothedLoco, locomotion, 1f - Mathf.Exp(-12f * Time.deltaTime));
            float moveAmt = Mathf.Clamp01(smoothedLoco.magnitude);
            if (moveAmt > 0.02f)
            {
                walkPhase += Time.deltaTime * Mathf.Lerp(6f, 11f, moveAmt);
                float swing = Mathf.Sin(walkPhase);
                float fwdAmt = smoothedLoco.y;
                float sideAmt = smoothedLoco.x;
                lLegRot.x += -swing * 26f * fwdAmt;
                rLegRot.x += swing * 26f * fwdAmt;
                lLegRot.z += -Mathf.Max(0f, swing) * 14f * sideAmt;
                rLegRot.z += -Mathf.Max(0f, -swing) * 14f * sideAmt;
                pelvisPos.y += -Mathf.Abs(Mathf.Cos(walkPhase)) * 0.045f * moveAmt;
                torsoRot.x += fwdAmt * 6f;
                torsoRot.z += -sideAmt * 5f;
            }
            else
            {
                walkPhase = 0f;
            }

            switch (visualState)
            {
                case FighterState.Guarding:
                    torsoRot = new Vector3(14f, 0f, 0f);
                    pelvisPos.y = 0.82f;
                    lShoulderRot = new Vector3(-92f, 36f, 8f);
                    lElbowRot = new Vector3(-92f, 0f, 0f);
                    rShoulderRot = new Vector3(-92f, -36f, -8f);
                    rElbowRot = new Vector3(-92f, 0f, 0f);
                    break;

                case FighterState.SlipLeft:
                    float sl = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.x = -0.36f * sl;
                    pelvisPos.y = builder.BasePelvisHeight - 0.14f * sl;
                    torsoRot = new Vector3(16f, -18f, 24f * sl);
                    headRot = new Vector3(-6f, 14f, -10f * sl);
                    break;

                case FighterState.SlipRight:
                    float sr = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.x = 0.36f * sr;
                    pelvisPos.y = builder.BasePelvisHeight - 0.14f * sr;
                    torsoRot = new Vector3(16f, 18f, -24f * sr);
                    headRot = new Vector3(-6f, -14f, 10f * sr);
                    break;

                case FighterState.Windup:
                    ApplyWindupPose(t, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot, ref pelvisPos);
                    break;

                case FighterState.StrikeActive:
                    ApplyStrikePose(t, ref pelvisPos, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot);
                    break;

                case FighterState.Recovery:
                    float rec = 1f - t;
                    ApplyStrikePose(rec * 0.45f, ref pelvisPos, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot);
                    break;

                case FighterState.HitStun:
                    float recoil = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.z = -0.18f * recoil;
                    torsoRot = new Vector3(-24f * recoil, 15f * recoil, 0f);
                    headRot = new Vector3(-32f * recoil, 18f * recoil, 0f);
                    lShoulderRot.x += 28f * recoil;
                    rShoulderRot.x += 28f * recoil;
                    break;

                case FighterState.GuardBroken:
                    float gb = Mathf.Sin(t * Mathf.PI);
                    torsoRot = new Vector3(-18f * gb, 0f, 0f);
                    lShoulderRot = new Vector3(-30f, -45f, 35f);
                    rShoulderRot = new Vector3(-30f, 45f, -35f);
                    break;

                case FighterState.Stunned:
                    float sway = Mathf.Sin(Time.time * 9f);
                    torsoRot = new Vector3(-6f, sway * 14f, sway * 16f);
                    headRot = new Vector3(10f, sway * 22f, -sway * 18f);
                    lShoulderRot = new Vector3(-32f, 10f, 18f);
                    rShoulderRot = new Vector3(-32f, -10f, -18f);
                    break;

                case FighterState.KnockedDown:
                case FighterState.KO:
                    float fall = visualState == FighterState.KO ? Mathf.Clamp01(t * 1.4f) : Mathf.Clamp01(t * 1.5f);
                    // fall with gravity (ease-in) and a small bounce when the chassis hits the canvas
                    float g = fall * fall;
                    float bounce = fall >= 1f ? 0f : Mathf.Max(0f, Mathf.Sin((fall - 0.7f) / 0.3f * Mathf.PI)) * 0.06f * (fall > 0.7f ? 1f : 0f);
                    pelvisPos = Vector3.Lerp(new Vector3(0f, builder.BasePelvisHeight, 0f), new Vector3(0.12f * koFallSide, 0.24f, -0.55f), g) + Vector3.up * bounce;
                    pelvisRot = Vector3.Lerp(Vector3.zero, new Vector3(-84f, 0f, 12f * koFallSide), g);
                    torsoRot = new Vector3(-10f * fall, 0f, 0f);
                    lShoulderRot = new Vector3(-15f, 20f, 40f * fall);
                    rShoulderRot = new Vector3(-15f, -20f, -40f * fall);
                    break;

                case FighterState.Victory:
                    float pump = Mathf.Abs(Mathf.Sin(Time.time * 5.2f));
                    pelvisPos.y = builder.BasePelvisHeight + pump * 0.08f;
                    torsoRot = new Vector3(-8f, Mathf.Sin(Time.time * 2.5f) * 14f, 0f);
                    lShoulderRot = new Vector3(-155f + pump * 20f, 10f, 18f);
                    lElbowRot = new Vector3(-25f, 0f, 0f);
                    rShoulderRot = new Vector3(-155f + (1f - pump) * 20f, -10f, -18f);
                    rElbowRot = new Vector3(-25f, 0f, 0f);
                    break;
            }

            // Weight shift: hips turn into straight punches and hooks, the rear foot drives.
            if (visualState == FighterState.StrikeActive || visualState == FighterState.Windup)
            {
                pelvisRot.y += torsoRot.y * 0.45f;
                if (visualState == FighterState.StrikeActive)
                {
                    bool rightHand = activePunch == PunchType.RightCross || activePunch == PunchType.RightHook || activePunch == PunchType.Uppercut;
                    if (rightHand) rLegRot.x -= 14f * Mathf.Sin(t * Mathf.PI); else lLegRot.x += 8f * Mathf.Sin(t * Mathf.PI);
                }
            }

            // Breathing + servo idle so a standing robot never looks frozen.
            if (visualState == FighterState.Idle || visualState == FighterState.Guarding)
            {
                torsoRot.x += Mathf.Sin(idlePhase * 0.5f) * 1.6f;
                headRot.y += Mathf.Sin(idlePhase * 0.31f) * 2.5f;
            }

            // Keep the eyes on the opponent.
            if (lookTarget != null && builder.HeadPivot != null && visualState != FighterState.KO && visualState != FighterState.KnockedDown)
            {
                Vector3 toT = transform.InverseTransformPoint(lookTarget.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(toT.x, Mathf.Max(0.1f, toT.z)) * Mathf.Rad2Deg, -25f, 25f);
                headRot.y += yaw - torsoRot.y * 0.6f;
            }

            // Hit-reaction springs (unscaled so hit-stop freezes the pose, then the head snaps).
            float sdt = Mathf.Min(Time.deltaTime, 0.05f);
            StepSpring(ref headImpact, ref headImpactVel, sdt, 210f, 13f);
            StepSpring(ref torsoImpact, ref torsoImpactVel, sdt, 150f, 12f);
            StepSpring(ref pelvisImpact, ref pelvisImpactVel, sdt, 120f, 11f);
            headRot += Vector3.ClampMagnitude(headImpact, 55f);
            torsoRot += Vector3.ClampMagnitude(torsoImpact, 30f);
            pelvisPos += Vector3.ClampMagnitude(pelvisImpact * 0.12f, 0.25f);

            // Punches snap out fast, recoveries and falls are heavier.
            float rate;
            switch (visualState)
            {
                case FighterState.StrikeActive: rate = 42f; break;
                case FighterState.Windup: rate = 26f; break;
                case FighterState.HitStun:
                case FighterState.GuardBroken: rate = 30f; break;
                case FighterState.Recovery: rate = 13f; break;
                case FighterState.KO:
                case FighterState.KnockedDown: rate = 9f; break;
                default: rate = 16f; break;
            }
            float lerpSpeed = 1f - Mathf.Exp(-rate * Time.deltaTime);
            builder.PelvisPivot.localPosition = Vector3.Lerp(builder.PelvisPivot.localPosition, pelvisPos, lerpSpeed);
            builder.PelvisPivot.localRotation = Quaternion.Slerp(builder.PelvisPivot.localRotation, Quaternion.Euler(pelvisRot), lerpSpeed);
            builder.TorsoPivot.localRotation = Quaternion.Slerp(builder.TorsoPivot.localRotation, Quaternion.Euler(torsoRot), lerpSpeed);
            builder.HeadPivot.localRotation = Quaternion.Slerp(builder.HeadPivot.localRotation, Quaternion.Euler(headRot), lerpSpeed);
            builder.LeftShoulderPivot.localRotation = Quaternion.Slerp(builder.LeftShoulderPivot.localRotation, Quaternion.Euler(lShoulderRot), lerpSpeed);
            builder.LeftElbowPivot.localRotation = Quaternion.Slerp(builder.LeftElbowPivot.localRotation, Quaternion.Euler(lElbowRot), lerpSpeed);
            builder.RightShoulderPivot.localRotation = Quaternion.Slerp(builder.RightShoulderPivot.localRotation, Quaternion.Euler(rShoulderRot), lerpSpeed);
            builder.RightElbowPivot.localRotation = Quaternion.Slerp(builder.RightElbowPivot.localRotation, Quaternion.Euler(rElbowRot), lerpSpeed);
            builder.LeftLegPivot.localRotation = Quaternion.Slerp(builder.LeftLegPivot.localRotation, Quaternion.Euler(lLegRot), lerpSpeed);
            builder.RightLegPivot.localRotation = Quaternion.Slerp(builder.RightLegPivot.localRotation, Quaternion.Euler(rLegRot), lerpSpeed);
        }

        private void ApplyWindupPose(float t, ref Vector3 torsoRot, ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl, ref Vector3 pelvisPos)
        {
            switch (activePunch)
            {
                case PunchType.LeftJab:
                    torsoRot = new Vector3(8f, -22f * t, 0f);
                    lSh = new Vector3(-62f, 10f, 22f * t);
                    lEl = new Vector3(-98f, 0f, 0f);
                    break;
                case PunchType.RightCross:
                    torsoRot = new Vector3(10f, 28f * t, 0f);
                    rSh = new Vector3(-55f, -35f * t, -25f * t);
                    rEl = new Vector3(-102f, 0f, 0f);
                    break;
                case PunchType.LeftHook:
                    torsoRot = new Vector3(12f, -38f * t, 10f * t);
                    lSh = new Vector3(-76f, -55f * t, 60f * t);
                    lEl = new Vector3(-82f, 0f, 0f);
                    break;
                case PunchType.RightHook:
                    torsoRot = new Vector3(12f, 38f * t, -10f * t);
                    rSh = new Vector3(-76f, 55f * t, -60f * t);
                    rEl = new Vector3(-82f, 0f, 0f);
                    break;
                case PunchType.Uppercut:
                case PunchType.Special1:
                    pelvisPos.y = builder.BasePelvisHeight - 0.16f * t;
                    torsoRot = new Vector3(22f * t, 24f * t, 0f);
                    rSh = new Vector3(-15f, -15f, -22f);
                    rEl = new Vector3(-105f, 0f, 0f);
                    break;
                case PunchType.Special2:
                    pelvisPos.y = builder.BasePelvisHeight - 0.14f * t;
                    torsoRot = new Vector3(18f * t, 0f, 0f);
                    lSh = new Vector3(-35f, 40f * t, 45f * t);
                    rSh = new Vector3(-35f, -40f * t, -45f * t);
                    break;
            }
        }

        private void ApplyStrikePose(float t, ref Vector3 pelvisPos, ref Vector3 torsoRot, ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl)
        {
            float snap = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
            pelvisPos.z = 0.22f * snap;

            switch (activePunch)
            {
                case PunchType.LeftJab:
                    torsoRot = new Vector3(12f, 22f * snap, 0f);
                    lSh = new Vector3(-88f, 6f, 4f);
                    lEl = new Vector3(-6f, 0f, 0f);
                    break;
                case PunchType.RightCross:
                    torsoRot = new Vector3(14f, -34f * snap, 0f);
                    rSh = new Vector3(-90f, -6f, -4f);
                    rEl = new Vector3(-5f, 0f, 0f);
                    break;
                case PunchType.LeftHook:
                    torsoRot = new Vector3(10f, 42f * snap, -8f * snap);
                    lSh = new Vector3(-86f, 48f * snap, 25f);
                    lEl = new Vector3(-65f, 0f, 0f);
                    break;
                case PunchType.RightHook:
                    torsoRot = new Vector3(10f, -42f * snap, 8f * snap);
                    rSh = new Vector3(-86f, -48f * snap, -25f);
                    rEl = new Vector3(-65f, 0f, 0f);
                    break;
                case PunchType.Uppercut:
                case PunchType.Special1:
                    pelvisPos.y = 0.96f;
                    torsoRot = new Vector3(-16f * snap, -22f * snap, 0f);
                    rSh = new Vector3(-135f * snap, -12f, -6f);
                    rEl = new Vector3(-45f, 0f, 0f);
                    break;
                case PunchType.Special2:
                    float flurry = Mathf.Sin(t * Mathf.PI * 4f);
                    torsoRot = new Vector3(14f, flurry * 28f, 0f);
                    lSh = new Vector3(-92f, 12f, 6f);
                    lEl = new Vector3(flurry > 0 ? -6f : -75f, 0f, 0f);
                    rSh = new Vector3(-92f, -12f, -6f);
                    rEl = new Vector3(flurry <= 0 ? -6f : -75f, 0f, 0f);
                    break;
            }
        }
    }
}
