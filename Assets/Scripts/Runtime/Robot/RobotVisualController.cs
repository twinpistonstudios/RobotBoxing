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
        private float moveSpeedNorm;
        private Vector2 moveVelocityNorm;
        private float walkPhase;

        public void SetMoveSpeed(float norm) => moveSpeedNorm = Mathf.Clamp01(norm);
        public void SetMoveVelocity(Vector2 localVelNorm) => moveVelocityNorm = Vector2.ClampMagnitude(localVelNorm, 1.25f);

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
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                telegraphRenderer = telegraphRing.GetComponent<Renderer>();
                telegraphRenderer.sharedMaterial = new Material(shader);
                telegraphRing.SetActive(false);
            }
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

        public void TriggerHitFlash(float intensity = 1f)
        {
            hitFlash = Mathf.Clamp01(intensity);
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

            float baseY = builder.BasePelvisHeight > 0.1f ? builder.BasePelvisHeight : 0.88f;

            // Decay hit flash & swap bounce
            if (hitFlash > 0f)
            {
                hitFlash = Mathf.Max(0f, hitFlash - Time.deltaTime * 6.5f);
                builder.SetHitFlash(hitFlash);
            }
            if (bouncePop > 0f)
            {
                bouncePop = Mathf.Max(0f, bouncePop - Time.deltaTime * 4.5f);
                float s = 1f + Mathf.Sin(bouncePop * Mathf.PI) * 0.12f;
                transform.localScale = Vector3.one * (builder.BaseRigScale * s);
            }
            else
            {
                transform.localScale = Vector3.one * builder.BaseRigScale;
            }

            // Base boxing stance targets (note: glove meshes point +Z, upper_arm points -Y, so elbow rx=0 bends forearm 90 deg forward!)
            float bob = Mathf.Sin(idlePhase) * 0.032f;
            Vector3 pelvisPos = new Vector3(0f, baseY + bob, 0f);
            Vector3 pelvisRot = isShowcaseMode ? new Vector3(0f, 16f, 0f) : new Vector3(0f, 18f, 0f);
            Vector3 torsoRot = isShowcaseMode ? new Vector3(4f, -10f, 0f) : new Vector3(8f, -12f, 0f);
            Vector3 headRot = isShowcaseMode ? new Vector3(-2f, -6f, 0f) : new Vector3(-4f, -6f, 0f);
            Vector3 lShoulderRot = isShowcaseMode ? new Vector3(-14f, 16f, 16f) : new Vector3(-20f, 20f, 14f);
            Vector3 lElbowRot = isShowcaseMode ? new Vector3(-24f, 18f, 0f) : new Vector3(-32f, 22f, 0f);
            Vector3 rShoulderRot = isShowcaseMode ? new Vector3(-18f, -16f, -16f) : new Vector3(-24f, -20f, -14f);
            Vector3 rElbowRot = isShowcaseMode ? new Vector3(-30f, -18f, 0f) : new Vector3(-38f, -22f, 0f);
            Vector3 lLegRot = new Vector3(-6f, 0f, 0f);
            Vector3 rLegRot = new Vector3(8f, 0f, 0f);

            float guardBob = Mathf.Sin(idlePhase * 2f) * (isShowcaseMode ? 2.5f : 4f);
            lShoulderRot.x += guardBob;
            rShoulderRot.x -= guardBob;

            if (moveSpeedNorm > 0.04f && (visualState == FighterState.Idle || visualState == FighterState.Guarding || visualState == FighterState.Recovery))
            {
                walkPhase += Time.deltaTime * (4.8f + moveSpeedNorm * 2.5f);
                float stride = Mathf.Sin(walkPhase) * 20f * moveSpeedNorm;
                float stomp = Mathf.Abs(Mathf.Sin(walkPhase));
                lLegRot.x += stride;
                rLegRot.x -= stride;
                pelvisPos.y -= (1f - stomp) * 0.048f * moveSpeedNorm;
                torsoRot.x += moveVelocityNorm.y * 8f;
                torsoRot.z += -moveVelocityNorm.x * 10f;
                pelvisRot.z += -moveVelocityNorm.x * 4f;
            }

            switch (visualState)
            {
                case FighterState.Guarding:
                    torsoRot = new Vector3(12f, 0f, 0f);
                    pelvisPos.y = baseY - 0.06f;
                    lShoulderRot = new Vector3(-34f, 28f, 8f);
                    lElbowRot = new Vector3(-34f, 34f, 0f);
                    rShoulderRot = new Vector3(-34f, -28f, -8f);
                    rElbowRot = new Vector3(-34f, -34f, 0f);
                    break;

                case FighterState.SlipLeft:
                    float sl = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.x = -0.36f * sl;
                    pelvisPos.y = baseY - 0.14f * sl;
                    torsoRot = new Vector3(16f, -18f, 24f * sl);
                    headRot = new Vector3(-6f, 14f, -10f * sl);
                    break;

                case FighterState.SlipRight:
                    float sr = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.x = 0.36f * sr;
                    pelvisPos.y = baseY - 0.14f * sr;
                    torsoRot = new Vector3(16f, 18f, -24f * sr);
                    headRot = new Vector3(-6f, -14f, 10f * sr);
                    break;

                case FighterState.Windup:
                    ApplyWindupPose(baseY, t, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot, ref pelvisPos);
                    break;

                case FighterState.StrikeActive:
                    ApplyStrikePose(baseY, t, ref pelvisPos, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot);
                    break;

                case FighterState.Recovery:
                    float rec = 1f - t;
                    ApplyStrikePose(baseY, rec * 0.45f, ref pelvisPos, ref torsoRot, ref lShoulderRot, ref lElbowRot, ref rShoulderRot, ref rElbowRot);
                    break;

                case FighterState.HitStun:
                    float recoil = Mathf.Sin(t * Mathf.PI);
                    pelvisPos.z = -0.18f * recoil;
                    torsoRot = new Vector3(-24f * recoil, 15f * recoil, 0f);
                    headRot = new Vector3(-32f * recoil, 18f * recoil, 0f);
                    lShoulderRot.x += 18f * recoil;
                    rShoulderRot.x += 18f * recoil;
                    lElbowRot = new Vector3(12f * recoil, 14f, 0f);
                    rElbowRot = new Vector3(12f * recoil, -14f, 0f);
                    break;

                case FighterState.GuardBroken:
                    float gb = Mathf.Sin(t * Mathf.PI);
                    torsoRot = new Vector3(-18f * gb, 0f, 0f);
                    lShoulderRot = new Vector3(-10f, -35f, 35f);
                    lElbowRot = new Vector3(22f, -10f, 0f);
                    rShoulderRot = new Vector3(-10f, 35f, -35f);
                    rElbowRot = new Vector3(22f, 10f, 0f);
                    break;

                case FighterState.Stunned:
                    float sway = Mathf.Sin(Time.time * 9f);
                    torsoRot = new Vector3(-6f, sway * 14f, sway * 16f);
                    headRot = new Vector3(10f, sway * 22f, -sway * 18f);
                    lShoulderRot = new Vector3(6f, 10f, 20f);
                    lElbowRot = new Vector3(18f, 0f, 0f);
                    rShoulderRot = new Vector3(6f, -10f, -20f);
                    rElbowRot = new Vector3(18f, 0f, 0f);
                    break;

                case FighterState.KnockedDown:
                case FighterState.KO:
                    float fall = visualState == FighterState.KO ? Mathf.Clamp01(t * 1.4f) : Mathf.Clamp01(t * 1.5f);
                    pelvisPos = Vector3.Lerp(new Vector3(0f, baseY, 0f), new Vector3(0f, 0.24f, -0.55f), fall);
                    pelvisRot = Vector3.Lerp(Vector3.zero, new Vector3(-84f, 0f, 12f), fall);
                    torsoRot = new Vector3(-10f * fall, 0f, 0f);
                    lShoulderRot = new Vector3(10f, 20f, 40f * fall);
                    lElbowRot = new Vector3(28f, 0f, 0f);
                    rShoulderRot = new Vector3(10f, -20f, -40f * fall);
                    rElbowRot = new Vector3(28f, 0f, 0f);
                    break;

                case FighterState.Victory:
                    float pump = Mathf.Abs(Mathf.Sin(Time.time * 5.2f));
                    pelvisPos.y = baseY + pump * 0.08f;
                    torsoRot = new Vector3(-8f, Mathf.Sin(Time.time * 2.5f) * 14f, 0f);
                    lShoulderRot = new Vector3(-152f + pump * 16f, 12f, 20f);
                    lElbowRot = new Vector3(68f, 0f, 0f);
                    rShoulderRot = new Vector3(-152f + (1f - pump) * 16f, -12f, -20f);
                    rElbowRot = new Vector3(68f, 0f, 0f);
                    break;
            }

            float lerpSpeed = Time.deltaTime * (visualState == FighterState.StrikeActive ? 24f : 13.5f);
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

        private void ApplyWindupPose(float baseY, float t, ref Vector3 torsoRot, ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl, ref Vector3 pelvisPos)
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
                    torsoRot = new Vector3(12f, -38f * t, 10f * t);
                    lSh = new Vector3(-36f, -34f * t, 48f * t);
                    lEl = new Vector3(-10f, 20f, 0f);
                    break;
                case PunchType.RightHook:
                    torsoRot = new Vector3(12f, 38f * t, -10f * t);
                    rSh = new Vector3(-36f, 34f * t, -48f * t);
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
                    lSh = new Vector3(-18f, 32f * t, 36f * t);
                    lEl = new Vector3(-28f, 18f, 0f);
                    rSh = new Vector3(-18f, -32f * t, -36f * t);
                    rEl = new Vector3(-28f, -18f, 0f);
                    break;
            }
        }

        private void ApplyStrikePose(float baseY, float t, ref Vector3 pelvisPos, ref Vector3 torsoRot, ref Vector3 lSh, ref Vector3 lEl, ref Vector3 rSh, ref Vector3 rEl)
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
                    torsoRot = new Vector3(10f, 42f * snap, -8f * snap);
                    lSh = new Vector3(-58f, 34f * snap, 52f);
                    lEl = new Vector3(22f, 46f, 0f);
                    break;
                case PunchType.RightHook:
                    torsoRot = new Vector3(10f, -42f * snap, 8f * snap);
                    rSh = new Vector3(-58f, -34f * snap, -52f);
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
                    lEl = new Vector3(flurry > 0 ? 74f : -34f, 0f, 0f);
                    rSh = new Vector3(-80f, -12f, -8f);
                    rEl = new Vector3(flurry <= 0 ? 74f : -34f, 0f, 0f);
                    break;
            }
        }
    }
}
