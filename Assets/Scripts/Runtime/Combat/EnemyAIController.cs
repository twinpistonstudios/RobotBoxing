using System.Collections.Generic;
using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// Opponent brain. Each style keeps its own preferred distance, circles the player, steps in to
    /// attack only when its punches can actually reach, and steers away from the ropes and corners.
    /// </summary>
    public class EnemyAIController : MonoBehaviour
    {
        public FighterController aiFighter;
        public bool aiEnabled = true;
        [Tooltip("Must match CombatManager.ringHalfExtent.")]
        public float ringHalfExtent = 3.85f;

        private AIStyle style = AIStyle.Swarmer;
        private float difficulty = 0.35f;
        private float thinkTimer = 0.8f;
        private float guardReleaseTimer;
        private readonly Queue<PunchType> comboQueue = new Queue<PunchType>();

        private float strafeSign = 1f;
        private float strafeTimer;
        private float retreatTimer;
        private float pressureTimer;

        public void Configure(AIStyle aiStyle, float aiDifficulty)
        {
            style = aiStyle;
            difficulty = Mathf.Clamp(aiDifficulty, 0.1f, 1.0f);
            thinkTimer = 0.7f;
            comboQueue.Clear();
        }

        private float PreferredRange
        {
            get
            {
                switch (style)
                {
                    case AIStyle.Swarmer: return 1.3f;
                    case AIStyle.Slugger: return 1.4f;
                    case AIStyle.CounterPuncher: return 1.75f;
                    case AIStyle.OutBoxer: return 2.05f;
                    default: return 1.6f;
                }
            }
        }

        private void Update()
        {
            if (aiFighter == null) return;
            if (!aiEnabled || aiFighter.Opponent == null)
            {
                return;
            }
            if (aiFighter.State == FighterState.KO || aiFighter.State == FighterState.KnockedDown || aiFighter.State == FighterState.Victory)
            {
                aiFighter.SetMoveDirection(Vector3.zero);
                return;
            }

            float dt = Time.deltaTime;
            var player = aiFighter.Opponent;
            float dist = aiFighter.DistanceToOpponent;

            UpdateMovement(dt, player, dist);

            if (guardReleaseTimer > 0f)
            {
                guardReleaseTimer -= dt;
                if (guardReleaseTimer <= 0f) aiFighter.SetGuardHeld(false);
            }

            if (!aiFighter.CanAct()) return;

            // Reactive defence only when the player's punch can actually reach.
            if (player.State == FighterState.Windup && guardReleaseTimer <= 0f &&
                dist <= CombatCalculator.GetPunchReach(player.ActivePunch) + 0.2f)
            {
                float reactChance = difficulty * (style == AIStyle.CounterPuncher ? 0.75f : style == AIStyle.OutBoxer ? 0.55f : 0.35f);
                // Hurt robots turtle up more.
                float hpPct = aiFighter.CurrentHp / aiFighter.MaxHp;
                reactChance *= 1f + (1f - hpPct) * 0.8f;
                if (Random.value < reactChance * dt * 12f)
                {
                    if (style == AIStyle.CounterPuncher || style == AIStyle.OutBoxer)
                    {
                        if (Random.value < 0.55f && aiFighter.TrySlip(Random.value > 0.5f))
                        {
                            thinkTimer = 0.35f;
                            return;
                        }
                        // Out-boxers like to step back out of range behind their guard.
                        if (style == AIStyle.OutBoxer && Random.value < 0.4f) retreatTimer = 0.5f;
                    }
                    aiFighter.SetGuardHeld(true);
                    guardReleaseTimer = Random.Range(0.42f, 0.75f);
                    return;
                }
            }

            // Punish a whiff / counter window immediately.
            if (aiFighter.HasCounterWindow && dist <= CombatCalculator.GetPunchReach(PunchType.RightCross))
            {
                aiFighter.TryStartPunch(PunchType.RightCross, GetReadableWindup(PunchType.RightCross) * 0.8f);
                comboQueue.Clear();
                thinkTimer = 0.3f;
                return;
            }

            // Punish an opening: the player whiffed (recovering with no combo), is stunned or guard-broken.
            bool playerOpen = (player.State == FighterState.Recovery && player.ComboCount == 0) ||
                              player.State == FighterState.Stunned || player.State == FighterState.GuardBroken;
            if (playerOpen && dist <= CombatCalculator.GetPunchReach(PunchType.RightCross) &&
                Random.value < difficulty * dt * 14f)
            {
                var punish = dist <= CombatCalculator.GetPunchReach(PunchType.Uppercut) && Random.value < 0.45f
                    ? PunchType.Uppercut : PunchType.RightCross;
                if (aiFighter.TryStartPunch(punish, GetReadableWindup(punish) * 0.85f))
                {
                    comboQueue.Clear();
                    if (difficulty > 0.5f) comboQueue.Enqueue(PunchType.LeftHook);
                    pressureTimer = 0.8f;
                    thinkTimer = 0.3f;
                    return;
                }
            }

            if (comboQueue.Count > 0)
            {
                var nextPunch = comboQueue.Peek();
                if (dist <= CombatCalculator.GetPunchReach(nextPunch) - 0.05f)
                {
                    comboQueue.Dequeue();
                    aiFighter.TryStartPunch(nextPunch, GetReadableWindup(nextPunch));
                    thinkTimer = 0.18f;
                }
                else if (pressureTimer <= 0f)
                {
                    // Opponent slipped away mid-combo: give up on the rest.
                    comboQueue.Clear();
                }
                return;
            }

            thinkTimer -= dt;
            if (thinkTimer > 0f) return;

            // Tired: back off and recover instead of throwing more.
            if (aiFighter.CurrentStamina < aiFighter.MaxStamina * 0.22f || aiFighter.IsOverheated)
            {
                retreatTimer = 1.2f;
                thinkTimer = 0.8f;
                return;
            }

            if (aiFighter.Special1 != null && aiFighter.Overdrive >= aiFighter.Special1.overdriveCost &&
                dist <= CombatCalculator.GetPunchReach(PunchType.Special1) && Random.value < 0.75f)
            {
                aiFighter.TryStartPunch(PunchType.Special1, Mathf.Lerp(0.62f, 0.42f, difficulty));
                thinkTimer = Mathf.Lerp(1.3f, 0.75f, difficulty);
                return;
            }

            QueueNextCombo();
            pressureTimer = 1.4f; // walk in for this long to land the combo
            thinkTimer = Mathf.Lerp(1.45f, 0.55f, difficulty);
        }

        private void UpdateMovement(float dt, FighterController player, float dist)
        {
            if (retreatTimer > 0f) retreatTimer -= dt;
            if (pressureTimer > 0f) pressureTimer -= dt;

            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeTimer = Random.Range(0.9f, 2.4f);
                if (Random.value < 0.55f) strafeSign = -strafeSign;
            }

            Vector3 self = aiFighter.transform.position;
            Vector3 toPlayer = player.transform.position - self;
            toPlayer.y = 0f;
            Vector3 fwd = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : aiFighter.transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            float want = PreferredRange;
            if (comboQueue.Count > 0 || pressureTimer > 0f)
            {
                PunchType next = comboQueue.Count > 0 ? comboQueue.Peek() : PunchType.LeftJab;
                want = CombatCalculator.GetPunchReach(next) - 0.25f;
            }
            if (retreatTimer > 0f) want = 2.8f;

            float approach = Mathf.Clamp((dist - want) * 1.6f, -1f, 1f);

            // Circle more when at range, less when brawling.
            float circle = style == AIStyle.OutBoxer ? 0.7f : style == AIStyle.CounterPuncher ? 0.5f : 0.3f;
            if (Mathf.Abs(dist - want) > 0.6f) circle *= 0.5f;
            if (!aiFighter.CanMove()) circle = 0f;

            Vector3 move = fwd * approach + right * (strafeSign * circle);

            // Steer away from the ropes; corners are where the AI gets trapped.
            float margin = 0.9f;
            Vector3 avoid = Vector3.zero;
            if (self.x > ringHalfExtent - margin) avoid.x -= (self.x - (ringHalfExtent - margin)) / margin;
            if (self.x < -ringHalfExtent + margin) avoid.x += (-ringHalfExtent + margin - self.x) / margin;
            if (self.z > ringHalfExtent - margin) avoid.z -= (self.z - (ringHalfExtent - margin)) / margin;
            if (self.z < -ringHalfExtent + margin) avoid.z += (-ringHalfExtent + margin - self.z) / margin;
            if (avoid.sqrMagnitude > 0.0001f)
            {
                move += avoid * 1.4f;
                // Swap the circling direction if it is pushing into the ropes.
                if (Vector3.Dot(right * strafeSign, avoid) < 0f) strafeSign = -strafeSign;
            }

            // Lower difficulty robots move a little slower and more hesitantly.
            float effort = Mathf.Lerp(0.65f, 1f, difficulty);
            aiFighter.SetMoveDirection(Vector3.ClampMagnitude(move, 1f) * effort);
        }

        private float GetReadableWindup(PunchType punch)
        {
            // Generous readable telegraphs for mobile fairness, faster at high leagues
            float slowFactor = Mathf.Lerp(1.45f, 0.92f, difficulty);
            return CombatCalculator.GetWindupDuration(punch, aiFighter.Stats.speed) * slowFactor;
        }

        private void QueueNextCombo()
        {
            float r = Random.value;
            switch (style)
            {
                case AIStyle.Swarmer:
                    comboQueue.Enqueue(PunchType.LeftJab);
                    comboQueue.Enqueue(PunchType.RightCross);
                    if (r < 0.6f) comboQueue.Enqueue(PunchType.LeftHook);
                    break;
                case AIStyle.OutBoxer:
                    comboQueue.Enqueue(PunchType.LeftJab);
                    if (r < 0.5f) comboQueue.Enqueue(PunchType.RightCross);
                    break;
                case AIStyle.Slugger:
                    if (r < 0.45f) comboQueue.Enqueue(PunchType.Uppercut);
                    else
                    {
                        comboQueue.Enqueue(PunchType.LeftHook);
                        comboQueue.Enqueue(PunchType.RightHook);
                    }
                    break;
                case AIStyle.CounterPuncher:
                    comboQueue.Enqueue(PunchType.RightCross);
                    if (r < 0.65f) comboQueue.Enqueue(PunchType.Uppercut);
                    break;
            }
        }
    }
}
