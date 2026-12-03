using System.Collections.Generic;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Combat
{
    public class EnemyAIController : MonoBehaviour
    {
        private enum TacticalState
        {
            CutOffRing,
            HoldAndTrade,
            CircleAndFeint,
            BaitAndCounter,
            NeutralReset,
            StaminaRecovery
        }

        public FighterController aiFighter;
        public bool aiEnabled = true;

        private AIStyle style = AIStyle.Swarmer;
        private float difficulty = 0.35f;
        private bool isSparringMode;
        private TacticalState tactic = TacticalState.NeutralReset;
        private float tacticTimer = 1.6f;
        private float thinkTimer = 0.7f;
        private float guardReleaseTimer;
        private float strafeDir = 1f;
        private float strafeSwitchTimer = 1.8f;
        private float exchangeTimer;

        // Player habit adaptation tracking
        private float playerGuardHoldTimer;
        private int playerRecentPunches;
        private float punchResetTimer;

        private readonly Queue<PunchType> comboQueue = new Queue<PunchType>();

        public void Configure(AIStyle aiStyle, float aiDifficulty, bool sparring = false)
        {
            style = aiStyle;
            difficulty = Mathf.Clamp(aiDifficulty, 0.1f, 1.0f);
            isSparringMode = sparring;
            thinkTimer = sparring ? 1.15f : 0.72f;
            tacticTimer = sparring ? 1.50f : 1.35f;
            exchangeTimer = 0f;
            strafeDir = Random.value > 0.5f ? 1f : -1f;
            strafeSwitchTimer = Random.Range(1.6f, 2.8f);
            comboQueue.Clear();

            if (aiFighter != null)
            {
                // Player moves faster than AI so spacing and disengagement are always achievable
                aiFighter.MovementSpeedMultiplier = sparring ? 0.72f : Mathf.Lerp(0.75f, 0.88f, difficulty);
            }

            if (sparring) tactic = TacticalState.NeutralReset;
            else PickInitialTactic();
        }

        private void PickInitialTactic()
        {
            switch (style)
            {
                case AIStyle.Swarmer: tactic = TacticalState.CutOffRing; break;
                case AIStyle.OutBoxer: tactic = TacticalState.CircleAndFeint; break;
                case AIStyle.Slugger: tactic = TacticalState.HoldAndTrade; break;
                case AIStyle.CounterPuncher: tactic = TacticalState.BaitAndCounter; break;
            }
        }

        private void Update()
        {
            if (aiFighter == null || aiFighter.Opponent == null) return;
            if (!aiEnabled || aiFighter.State == FighterState.KO || aiFighter.State == FighterState.KnockedDown || aiFighter.State == FighterState.Victory)
            {
                aiFighter.MoveInput = Vector2.zero;
                return;
            }

            UpdatePlayerTelemetry(Time.deltaTime);
            UpdateTacticalState(Time.deltaTime);
            ExecuteTacticalFootwork();

            if (guardReleaseTimer > 0f)
            {
                guardReleaseTimer -= Time.deltaTime;
                if (guardReleaseTimer <= 0f) aiFighter.SetGuardHeld(false);
            }

            if (!aiFighter.CanAct()) return;

            var player = aiFighter.Opponent;
            Vector3 flatDelta = player.transform.position - aiFighter.transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;

            // Reactive defense if player winds up in range
            if (dist <= 2.85f && player.State == FighterState.Windup && guardReleaseTimer <= 0f)
            {
                float spamBonus = Mathf.Clamp(playerRecentPunches * 0.08f, 0f, 0.25f);
                float baseReact = isSparringMode ? 0.24f : (style == AIStyle.CounterPuncher ? 0.74f : style == AIStyle.OutBoxer ? 0.56f : 0.34f);
                float reactChance = (difficulty * baseReact) + spamBonus;
                if (Random.value < reactChance * Time.deltaTime * 11f)
                {
                    if (!isSparringMode && (style == AIStyle.CounterPuncher || style == AIStyle.OutBoxer || tactic == TacticalState.BaitAndCounter) && Random.value < 0.55f)
                    {
                        if (difficulty >= 0.60f && Random.value < 0.45f && aiFighter.TryDash(new Vector2(strafeDir, -0.35f)))
                        {
                            thinkTimer = 0.25f;
                            return;
                        }
                        if (aiFighter.TrySlip(Random.value > 0.5f))
                        {
                            comboQueue.Clear();
                            comboQueue.Enqueue(PunchType.Uppercut);
                            thinkTimer = 0.16f;
                            return;
                        }
                    }
                    aiFighter.SetGuardHeld(true);
                    guardReleaseTimer = Random.Range(0.42f, 0.75f);
                    return;
                }
            }

            // Do not attack while intentionally resetting spacing or recovering stamina
            if (tactic == TacticalState.NeutralReset || tactic == TacticalState.StaminaRecovery) return;
            if (dist > 2.38f) return;

            // Punish player Guard-Break / Stun / Overheat openings
            if (!isSparringMode && (player.State == FighterState.Stunned || player.State == FighterState.GuardBroken || player.IsOverheated) && comboQueue.Count == 0)
            {
                comboQueue.Enqueue(PunchType.LeftHook);
                comboQueue.Enqueue(PunchType.Uppercut);
                thinkTimer = 0.08f;
            }

            if (comboQueue.Count > 0)
            {
                var nextPunch = comboQueue.Dequeue();
                float windup = GetReadableWindup(nextPunch);
                if (aiFighter.TryStartPunch(nextPunch, windup))
                {
                    thinkTimer = isSparringMode ? 0.26f : 0.18f;
                    if (comboQueue.Count == 0)
                    {
                        // Natural boxing breathing room after completing a combo
                        tactic = TacticalState.NeutralReset;
                        tacticTimer = isSparringMode ? Random.Range(2.1f, 3.0f) : Random.Range(1.2f, 2.0f);
                        exchangeTimer = 0f;
                    }
                }
                return;
            }

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f) return;

            if (!isSparringMode && playerGuardHoldTimer > 0.75f)
            {
                comboQueue.Enqueue(PunchType.LeftHook);
                comboQueue.Enqueue(PunchType.Uppercut);
                playerGuardHoldTimer = 0f;
                thinkTimer = 0.38f;
                return;
            }

            if (!isSparringMode && aiFighter.CanUsePartSignature() && Random.value < 0.36f)
            {
                aiFighter.TryUsePartSignature();
                thinkTimer = Mathf.Lerp(1.55f, 0.95f, difficulty);
                return;
            }

            if (!isSparringMode && aiFighter.Special1 != null && aiFighter.Overdrive >= aiFighter.Special1.overdriveCost && Random.value < 0.72f)
            {
                aiFighter.TryStartPunch(PunchType.Special1, Mathf.Lerp(0.62f, 0.42f, difficulty));
                thinkTimer = Mathf.Lerp(1.35f, 0.80f, difficulty);
                return;
            }

            QueuePatternCombo();
            thinkTimer = isSparringMode ? Random.Range(1.35f, 1.85f) : Mathf.Lerp(1.40f, 0.58f, difficulty);
        }

        private void UpdatePlayerTelemetry(float dt)
        {
            var player = aiFighter.Opponent;
            if (player.State == FighterState.Guarding) playerGuardHoldTimer += dt;
            else playerGuardHoldTimer = Mathf.Max(0f, playerGuardHoldTimer - dt * 1.5f);

            if (player.State == FighterState.Windup && player.StateProgress < 0.15f)
            {
                playerRecentPunches++;
            }

            punchResetTimer += dt;
            if (punchResetTimer >= 3.0f)
            {
                punchResetTimer = 0f;
                playerRecentPunches = 0;
            }

            strafeSwitchTimer -= dt;
            if (strafeSwitchTimer <= 0f)
            {
                strafeSwitchTimer = Random.Range(1.8f, 3.0f);
                strafeDir = -strafeDir;
            }
        }

        private void UpdateTacticalState(float dt)
        {
            var player = aiFighter.Opponent;
            float aiStamPct = aiFighter.CurrentStamina / aiFighter.MaxStamina;
            Vector3 flatToPlayer = player.transform.position - aiFighter.transform.position;
            flatToPlayer.y = 0f;
            float dist = flatToPlayer.magnitude;

            if (aiFighter.IsOverheated || aiStamPct < 0.25f)
            {
                tactic = TacticalState.StaminaRecovery;
                return;
            }

            if (dist < 2.25f && tactic != TacticalState.NeutralReset && tactic != TacticalState.StaminaRecovery)
            {
                exchangeTimer += dt;
                float maxExchange = isSparringMode ? 2.2f : Mathf.Lerp(2.8f, 4.2f, difficulty);
                if (exchangeTimer >= maxExchange || aiStamPct < 0.44f)
                {
                    exchangeTimer = 0f;
                    tactic = TacticalState.NeutralReset;
                    tacticTimer = isSparringMode ? Random.Range(2.2f, 3.2f) : Random.Range(1.4f, 2.1f);
                    return;
                }
            }
            else
            {
                exchangeTimer = Mathf.Max(0f, exchangeTimer - dt * 0.6f);
            }

            if (!isSparringMode && (player.State == FighterState.Stunned || player.State == FighterState.GuardBroken || player.IsOverheated))
            {
                tactic = TacticalState.HoldAndTrade;
                return;
            }

            tacticTimer -= dt;
            if (tacticTimer > 0f) return;

            tacticTimer = isSparringMode ? Random.Range(1.8f, 2.8f) : Random.Range(1.4f, 2.4f);
            float r = Random.value;

            if (isSparringMode)
            {
                // Sparring cycles cleanly between neutral footwork, light probing, and breathing resets
                tactic = r < 0.45f ? TacticalState.NeutralReset : (r < 0.80f ? TacticalState.CircleAndFeint : TacticalState.HoldAndTrade);
                return;
            }

            switch (style)
            {
                case AIStyle.Swarmer:
                    tactic = r < 0.48f ? TacticalState.CutOffRing : (r < 0.82f ? TacticalState.HoldAndTrade : TacticalState.NeutralReset);
                    break;
                case AIStyle.OutBoxer:
                    tactic = r < 0.45f ? TacticalState.CircleAndFeint : (r < 0.78f ? TacticalState.NeutralReset : TacticalState.CutOffRing);
                    break;
                case AIStyle.Slugger:
                    tactic = r < 0.55f ? TacticalState.HoldAndTrade : (r < 0.82f ? TacticalState.CutOffRing : TacticalState.NeutralReset);
                    break;
                case AIStyle.CounterPuncher:
                    tactic = r < 0.45f ? TacticalState.BaitAndCounter : (r < 0.78f ? TacticalState.CircleAndFeint : TacticalState.NeutralReset);
                    break;
            }
        }

        private void ExecuteTacticalFootwork()
        {
            var player = aiFighter.Opponent;
            Vector3 flatToPlayer = player.transform.position - aiFighter.transform.position;
            flatToPlayer.y = 0f;
            float dist = flatToPlayer.magnitude;
            Vector3 fightForward = dist > 0.01f ? flatToPlayer / dist : aiFighter.transform.forward;
            Vector3 fightRight = Vector3.Cross(Vector3.up, fightForward).normalized;

            bool playerBackingAway = Vector3.Dot(player.CurrentWorldVelocity, -fightForward) > 0.30f;

            float forwardMove = 0f;
            float strafeMove = 0f;

            switch (tactic)
            {
                case TacticalState.NeutralReset:
                {
                    // Step back calmly into neutral (2.45m - 3.05m) so player gets breathing room and clear range control
                    strafeMove = strafeDir * 0.44f;
                    forwardMove = dist < 2.38f ? -0.68f : (dist > 3.25f ? 0.42f : 0f);
                    break;
                }
                case TacticalState.CutOffRing:
                {
                    float latVel = Vector3.Dot(player.CurrentWorldVelocity, fightRight);
                    strafeMove = Mathf.Abs(latVel) > 0.28f ? Mathf.Sign(latVel) * 0.62f : strafeDir * 0.42f;
                    forwardMove = dist > 2.05f ? (playerBackingAway ? 0.48f : 0.78f) : (dist < 1.55f ? -0.18f : 0.15f);
                    break;
                }
                case TacticalState.HoldAndTrade:
                {
                    forwardMove = (playerBackingAway && dist > 2.20f) ? 0.25f : (dist > 1.92f ? 0.72f : (dist < 1.52f ? -0.15f : 0f));
                    strafeMove = strafeDir * 0.22f;
                    break;
                }
                case TacticalState.CircleAndFeint:
                {
                    strafeMove = strafeDir * 0.76f;
                    if (playerBackingAway && dist > 2.25f) forwardMove = 0f;
                    else forwardMove = dist > 2.48f ? 0.58f : (dist < 1.88f ? -0.35f : 0f);
                    break;
                }
                case TacticalState.BaitAndCounter:
                {
                    strafeMove = strafeDir * 0.52f;
                    if (playerBackingAway && dist > 2.25f) forwardMove = 0f;
                    else forwardMove = dist > 2.35f ? 0.55f : (dist < 1.92f ? -0.42f : 0f);
                    break;
                }
                case TacticalState.StaminaRecovery:
                {
                    forwardMove = dist < 2.75f ? -0.68f : 0f;
                    strafeMove = strafeDir * 0.58f;
                    if (!aiFighter.IsOverheated && aiFighter.CurrentStamina / aiFighter.MaxStamina > 0.45f)
                    {
                        tactic = TacticalState.NeutralReset;
                        tacticTimer = 1.4f;
                    }
                    break;
                }
            }

            aiFighter.MoveInput = Vector2.ClampMagnitude(new Vector2(strafeMove, forwardMove), 1f);
        }

        private float GetReadableWindup(PunchType punch)
        {
            float slowFactor = isSparringMode ? 1.45f : Mathf.Lerp(1.42f, 0.94f, difficulty);
            return CombatCalculator.GetWindupDuration(punch, aiFighter.Stats.speed) * slowFactor;
        }

        private void QueuePatternCombo()
        {
            float r = Random.value;
            if (isSparringMode)
            {
                comboQueue.Enqueue(PunchType.LeftJab);
                if (r < 0.50f) comboQueue.Enqueue(PunchType.RightCross);
                return;
            }

            switch (style)
            {
                case AIStyle.Swarmer:
                    comboQueue.Enqueue(PunchType.LeftJab);
                    comboQueue.Enqueue(PunchType.RightCross);
                    if (r < 0.65f) comboQueue.Enqueue(PunchType.LeftHook);
                    break;
                case AIStyle.OutBoxer:
                    comboQueue.Enqueue(PunchType.LeftJab);
                    comboQueue.Enqueue(PunchType.LeftJab);
                    if (r < 0.60f) comboQueue.Enqueue(PunchType.RightCross);
                    break;
                case AIStyle.Slugger:
                    if (r < 0.45f)
                    {
                        comboQueue.Enqueue(PunchType.RightHook);
                        comboQueue.Enqueue(PunchType.Uppercut);
                    }
                    else
                    {
                        comboQueue.Enqueue(PunchType.LeftHook);
                        comboQueue.Enqueue(PunchType.RightHook);
                    }
                    break;
                case AIStyle.CounterPuncher:
                    comboQueue.Enqueue(PunchType.LeftJab);
                    if (r < 0.65f) comboQueue.Enqueue(PunchType.Uppercut);
                    else comboQueue.Enqueue(PunchType.RightCross);
                    break;
            }
        }
    }
}
