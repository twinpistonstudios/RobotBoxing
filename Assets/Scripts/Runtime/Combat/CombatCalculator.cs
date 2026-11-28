using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Combat
{
    public struct HitResolution
    {
        public float finalDamage;
        public float guardDamage;
        public bool wasBlocked;
        public bool wasParried;
        public bool wasDodged;
        public bool wasCrit;
        public bool wasCounter;
        public bool wasSweetSpot;
        public bool brokeGuard;
        public string comboFinisherName;
        public ArmorZone hitZone;
        public bool crackedArmor;
        public bool wallSlammed;
    }

    public static class CombatCalculator
    {
        public static ArmorZone GetHitZone(PunchType punch)
        {
            switch (punch)
            {
                case PunchType.LeftHook:
                case PunchType.RightHook:
                case PunchType.Uppercut:
                    return ArmorZone.Head;
                default:
                    return ArmorZone.Torso;
            }
        }

        public static float GetPunchBaseMultiplier(PunchType punch, CombatAbilityData ability = null)
        {
            if ((punch == PunchType.Special1 || punch == PunchType.Special2) && ability != null)
            {
                return Mathf.Max(1.2f, ability.damageMultiplier);
            }

            switch (punch)
            {
                case PunchType.LeftJab: return 0.85f;
                case PunchType.RightCross: return 1.15f;
                case PunchType.LeftHook: return 1.35f;
                case PunchType.RightHook: return 1.40f;
                case PunchType.Uppercut: return 1.70f;
                case PunchType.Special1: return 2.15f;
                case PunchType.Special2: return 2.35f;
                default: return 1.0f;
            }
        }

        public static float GetPunchStaminaCost(PunchType punch)
        {
            switch (punch)
            {
                case PunchType.LeftJab: return 8f;
                case PunchType.RightCross: return 12f;
                case PunchType.LeftHook: return 16f;
                case PunchType.RightHook: return 16f;
                case PunchType.Uppercut: return 24f;
                case PunchType.Special1:
                case PunchType.Special2: return 0f;
                default: return 10f;
            }
        }

        public static float GetWindupDuration(PunchType punch, float attackerSpeed)
        {
            float speedFactor = Mathf.Clamp(1.15f - attackerSpeed * 0.0045f, 0.58f, 1.15f);
            float baseTime;
            switch (punch)
            {
                case PunchType.LeftJab: baseTime = 0.16f; break;
                case PunchType.RightCross: baseTime = 0.22f; break;
                case PunchType.LeftHook:
                case PunchType.RightHook: baseTime = 0.29f; break;
                case PunchType.Uppercut: baseTime = 0.36f; break;
                case PunchType.Special1:
                case PunchType.Special2: baseTime = 0.42f; break;
                default: baseTime = 0.24f; break;
            }
            return baseTime * speedFactor;
        }

        public static bool CanDodgePunch(PunchType punch, FighterState defenderState)
        {
            if (defenderState != FighterState.SlipLeft && defenderState != FighterState.SlipRight)
                return false;
            if (punch == PunchType.Special2) return false;
            return true;
        }

        public static HitResolution ResolveHit(
            RobotStats attacker,
            RobotStats defender,
            PunchType punch,
            FighterState defenderState,
            bool defenderPerfectParryWindow,
            bool attackerCounterWindow,
            int attackerCombo,
            float defenderGuardStability,
            float passiveCounterBonus,
            float critRoll01,
            CombatAbilityData specialAbility = null,
            bool isSweetSpot = false,
            float comboFinisherMult = 1f,
            string comboFinisherName = null,
            float chargeMult = 1f,
            bool targetZoneCracked = false)
        {
            var res = new HitResolution
            {
                hitZone = defenderState == FighterState.Guarding ? ArmorZone.Arms : GetHitZone(punch)
            };

            if (CanDodgePunch(punch, defenderState))
            {
                res.wasDodged = true;
                return res;
            }

            if (defenderState == FighterState.Guarding && defenderPerfectParryWindow)
            {
                res.wasParried = true;
                return res;
            }

            float punchMult = GetPunchBaseMultiplier(punch, specialAbility);
            float comboMult = 1f + Mathf.Min(attackerCombo, 6) * 0.08f;
            float counterMult = attackerCounterWindow ? (1.65f + passiveCounterBonus) : 1f;
            float sweetMult = isSweetSpot ? 1.18f : 1f;
            float finisherMult = Mathf.Max(1f, comboFinisherMult);
            float charged = Mathf.Clamp(chargeMult, 1f, 1.60f);
            float armorWeakMult = targetZoneCracked ? 1.15f : 1f;
            bool isCrit = critRoll01 < Mathf.Clamp(attacker.critChance + (attackerCounterWindow ? 0.20f : 0f), 0f, 0.90f);
            float critMult = isCrit ? 1.50f : 1f;

            float defMitigation = 100f / (100f + Mathf.Max(0f, defender.defense) * 1.4f);
            float raw = Mathf.Max(4f, attacker.attack * punchMult * comboMult * counterMult * sweetMult * finisherMult * charged * armorWeakMult * critMult * defMitigation);

            res.wasCrit = isCrit;
            res.wasCounter = attackerCounterWindow;
            res.wasSweetSpot = isSweetSpot;
            res.comboFinisherName = comboFinisherName;

            if (defenderState == FighterState.Guarding)
            {
                res.wasBlocked = true;
                float guardBreakMult = (1f + (specialAbility != null ? specialAbility.guardBreakBonus : 0f)) * charged;
                float guardDmg = (18f + punchMult * 14f) * guardBreakMult;
                res.guardDamage = guardDmg;

                if (defenderGuardStability - guardDmg <= 0f)
                {
                    res.brokeGuard = true;
                    res.finalDamage = Mathf.Round(raw * 0.65f);
                }
                else
                {
                    res.finalDamage = Mathf.Max(1f, Mathf.Round(raw * 0.24f));
                }
            }
            else
            {
                float stunnedBonus = (defenderState == FighterState.Stunned || defenderState == FighterState.GuardBroken) ? 1.25f : 1f;
                res.finalDamage = Mathf.Max(2f, Mathf.Round(raw * stunnedBonus));
            }

            return res;
        }
    }
}
