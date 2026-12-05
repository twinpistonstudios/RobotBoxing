using IronKnuckle.Data;
using UnityEngine;

namespace IronKnuckle.Combat
{
    public struct PunchFrameProfile
    {
        public float windup;
        public float active;
        public float recovery;
        public float reach;
        public float staminaCost;
        public float baseKnockback;
        public HitDirection hitDir;
    }

    public struct HitResolution
    {
        public float finalDamage;
        public float guardDamage;
        public bool wasBlocked;
        public bool wasParried;
        public bool wasDodged;
        public bool wasWrongSlipGraze;
        public bool wasCrit;
        public bool wasCounter;
        public bool wasSweetSpot;
        public bool brokeGuard;
        public string comboFinisherName;
        public ArmorZone hitZone;
        public HitDirection hitDirection;
        public float knockbackForce;
        public bool crackedArmor;
        public bool wallSlammed;
    }

    public static class CombatCalculator
    {
        public static ArmorZone GetHitZone(PunchType punch, PartSignatureDef sig = null)
        {
            if (punch == PunchType.PartSignature && sig != null)
            {
                if (sig.effectKind == SignatureEffectKind.IronHeadbutt ||
                    sig.effectKind == SignatureEffectKind.RisingCut ||
                    sig.effectKind == SignatureEffectKind.LeapHook ||
                    sig.effectKind == SignatureEffectKind.HookPull ||
                    sig.effectKind == SignatureEffectKind.OpticalSnipe ||
                    sig.effectKind == SignatureEffectKind.AeroDiveKick ||
                    sig.effectKind == SignatureEffectKind.WhipSnare)
                {
                    return ArmorZone.Head;
                }
                return ArmorZone.Torso;
            }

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

        public static HitDirection GetHitDirection(PunchType punch, PartSignatureDef sig = null)
        {
            if (punch == PunchType.PartSignature && sig != null)
            {
                if (sig.effectKind == SignatureEffectKind.HookPull || sig.effectKind == SignatureEffectKind.WhipSnare) return HitDirection.HookPull;
                if (sig.effectKind == SignatureEffectKind.RisingCut || sig.effectKind == SignatureEffectKind.AeroDiveKick) return HitDirection.Uppercut;
                if (sig.effectKind == SignatureEffectKind.ChainHaymaker || sig.effectKind == SignatureEffectKind.LeapHook || sig.effectKind == SignatureEffectKind.BladeCyclone) return HitDirection.FromRight;
                if (sig.effectKind == SignatureEffectKind.BucklerParryBash) return HitDirection.FromLeft;
                return HitDirection.Center;
            }

            switch (punch)
            {
                case PunchType.LeftJab:
                case PunchType.LeftHook:
                    return HitDirection.FromLeft;
                case PunchType.RightHook:
                    return HitDirection.FromRight;
                case PunchType.Uppercut:
                case PunchType.Special1:
                    return HitDirection.Uppercut;
                default:
                    return HitDirection.Center;
            }
        }

        public static PunchFrameProfile GetPunchFrameProfile(PunchType punch, float attackerSpeed, PartSignatureDef sig = null)
        {
            float speedFactor = Mathf.Clamp(1.15f - attackerSpeed * 0.0045f, 0.58f, 1.15f);
            if (punch == PunchType.PartSignature && sig != null)
            {
                return new PunchFrameProfile
                {
                    windup = sig.windupSec * Mathf.Lerp(speedFactor, 1f, 0.45f),
                    active = sig.activeSec,
                    recovery = sig.recoverySec,
                    reach = sig.reachMeters,
                    staminaCost = sig.staminaCost,
                    baseKnockback = sig.knockbackForce,
                    hitDir = GetHitDirection(punch, sig)
                };
            }

            switch (punch)
            {
                case PunchType.LeftJab:
                    return new PunchFrameProfile
                    {
                        windup = 0.16f * speedFactor,
                        active = 0.13f,
                        recovery = 0.16f,
                        reach = 2.48f,
                        staminaCost = 8f,
                        baseKnockback = 0.34f,
                        hitDir = HitDirection.FromLeft
                    };
                case PunchType.RightCross:
                    return new PunchFrameProfile
                    {
                        windup = 0.24f * speedFactor,
                        active = 0.16f,
                        recovery = 0.22f,
                        reach = 2.65f,
                        staminaCost = 12f,
                        baseKnockback = 0.72f,
                        hitDir = HitDirection.Center
                    };
                case PunchType.LeftHook:
                    return new PunchFrameProfile
                    {
                        windup = 0.32f * speedFactor,
                        active = 0.19f,
                        recovery = 0.28f,
                        reach = 2.45f,
                        staminaCost = 16f,
                        baseKnockback = 1.15f,
                        hitDir = HitDirection.FromLeft
                    };
                case PunchType.RightHook:
                    return new PunchFrameProfile
                    {
                        windup = 0.34f * speedFactor,
                        active = 0.19f,
                        recovery = 0.29f,
                        reach = 2.45f,
                        staminaCost = 17f,
                        baseKnockback = 1.25f,
                        hitDir = HitDirection.FromRight
                    };
                case PunchType.Uppercut:
                    return new PunchFrameProfile
                    {
                        windup = 0.40f * speedFactor,
                        active = 0.22f,
                        recovery = 0.34f,
                        reach = 2.30f,
                        staminaCost = 24f,
                        baseKnockback = 1.45f,
                        hitDir = HitDirection.Uppercut
                    };
                case PunchType.Special1:
                case PunchType.Special2:
                    return new PunchFrameProfile
                    {
                        windup = 0.42f * speedFactor,
                        active = 0.28f,
                        recovery = 0.34f,
                        reach = 3.25f,
                        staminaCost = 0f,
                        baseKnockback = 2.35f,
                        hitDir = punch == PunchType.Special1 ? HitDirection.Uppercut : HitDirection.Center
                    };
                default:
                    return new PunchFrameProfile
                    {
                        windup = 0.24f * speedFactor,
                        active = 0.16f,
                        recovery = 0.20f,
                        reach = 2.55f,
                        staminaCost = 10f,
                        baseKnockback = 0.50f,
                        hitDir = HitDirection.Center
                    };
            }
        }

        public static float GetPunchBaseMultiplier(PunchType punch, CombatAbilityData ability = null, PartSignatureDef sig = null)
        {
            if (punch == PunchType.PartSignature && sig != null)
            {
                return Mathf.Max(1.30f, sig.damageMultiplier);
            }
            if ((punch == PunchType.Special1 || punch == PunchType.Special2) && ability != null)
            {
                return Mathf.Max(1.45f, ability.damageMultiplier);
            }

            switch (punch)
            {
                case PunchType.LeftJab: return 0.85f;
                case PunchType.RightCross: return 1.15f;
                case PunchType.LeftHook: return 1.35f;
                case PunchType.RightHook: return 1.40f;
                case PunchType.Uppercut: return 1.70f;
                case PunchType.Special1: return 2.30f;
                case PunchType.Special2: return 2.50f;
                case PunchType.PartSignature: return 1.85f;
                default: return 1.0f;
            }
        }

        public static float GetPunchStaminaCost(PunchType punch, PartSignatureDef sig = null)
        {
            if (punch == PunchType.PartSignature && sig != null) return sig.staminaCost;
            switch (punch)
            {
                case PunchType.LeftJab: return 8f;
                case PunchType.RightCross: return 12f;
                case PunchType.LeftHook: return 16f;
                case PunchType.RightHook: return 17f;
                case PunchType.Uppercut: return 24f;
                case PunchType.Special1:
                case PunchType.Special2: return 0f;
                case PunchType.PartSignature: return 20f;
                default: return 10f;
            }
        }

        public static float GetWindupDuration(PunchType punch, float attackerSpeed, PartSignatureDef sig = null)
        {
            return GetPunchFrameProfile(punch, attackerSpeed, sig).windup;
        }

        public static bool CanDodgePunch(PunchType punch, FighterState defenderState)
        {
            return CanDodgePunch(punch, defenderState, null, out _);
        }

        public static bool CanDodgePunch(PunchType punch, FighterState defenderState, PartSignatureDef sig, out bool wrongDirectionGraze)
        {
            wrongDirectionGraze = false;
            if (defenderState != FighterState.SlipLeft && defenderState != FighterState.SlipRight)
                return false;

            if (punch == PunchType.Special2)
                return false;

            // Directional Hook Rule: LeftHook sweeps from attacker's left -> SlipRight dodges cleanly; SlipLeft leans INTO it!
            if (punch == PunchType.LeftHook)
            {
                if (defenderState == FighterState.SlipRight) return true;
                wrongDirectionGraze = true;
                return false;
            }
            if (punch == PunchType.RightHook)
            {
                if (defenderState == FighterState.SlipLeft) return true;
                wrongDirectionGraze = true;
                return false;
            }

            if (punch == PunchType.PartSignature && sig != null)
            {
                if (sig.effectKind == SignatureEffectKind.ThermalBlast || sig.effectKind == SignatureEffectKind.BladeCyclone)
                    return false;
                if (sig.effectKind == SignatureEffectKind.HookPull || sig.effectKind == SignatureEffectKind.ChainHaymaker
                    || sig.effectKind == SignatureEffectKind.LeapHook || sig.effectKind == SignatureEffectKind.WhipSnare)
                {
                    if (defenderState == FighterState.SlipLeft) return true;
                    wrongDirectionGraze = true;
                    return false;
                }
            }

            // Straight punches (Jab, Cross, Uppercut) & straight specials can be slipped either way cleanly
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
            bool targetZoneCracked = false,
            CombatSkillModifiers? skillMods = null,
            PartSignatureDef activeSignature = null)
        {
            CombatSkillModifiers mods = skillMods ?? CombatSkillModifiers.Identity;
            HitDirection hitDir = GetHitDirection(punch, activeSignature);

            var res = new HitResolution
            {
                hitZone = defenderState == FighterState.Guarding ? ArmorZone.Arms : GetHitZone(punch, activeSignature),
                hitDirection = hitDir,
                knockbackForce = GetPunchFrameProfile(punch, attacker.speed, activeSignature).baseKnockback
            };

            if (CanDodgePunch(punch, defenderState, activeSignature, out bool wrongSlipGraze))
            {
                res.wasDodged = true;
                res.knockbackForce = 0f;
                return res;
            }
            res.wasWrongSlipGraze = wrongSlipGraze;

            if (defenderState == FighterState.Guarding && defenderPerfectParryWindow)
            {
                res.wasParried = true;
                res.knockbackForce = 0f;
                return res;
            }

            float punchMult = GetPunchBaseMultiplier(punch, specialAbility, activeSignature);
            float comboMult = 1f + Mathf.Min(attackerCombo, 6) * 0.08f;
            float counterMult = attackerCounterWindow ? (1.65f + passiveCounterBonus + mods.slipCounterBonus) : 1f;
            float sweetMult = isSweetSpot ? 1.18f : 1f;
            float finisherMult = Mathf.Max(1f, comboFinisherMult);
            float charged = Mathf.Clamp(chargeMult, 1f, 1.60f);
            float armorWeakMult = targetZoneCracked ? 1.15f : 1f;
            bool isHeavyType = punch == PunchType.LeftHook || punch == PunchType.RightHook || punch == PunchType.Uppercut || punch == PunchType.PartSignature || charged >= 1.15f;
            float skillDmgMult = mods.damageMult * (isHeavyType ? mods.heavyDamageMult : 1f);

            bool isCrit = critRoll01 < Mathf.Clamp(attacker.critChance + (attackerCounterWindow ? 0.20f : 0f), 0f, 0.90f);
            float critMult = isCrit ? 1.50f : 1f;

            float defMitigation = 100f / (100f + Mathf.Max(0f, defender.defense) * 1.4f);
            float raw = Mathf.Max(4f, attacker.attack * punchMult * comboMult * counterMult * sweetMult * finisherMult * charged * armorWeakMult * skillDmgMult * critMult * defMitigation);

            res.wasCrit = isCrit;
            res.wasCounter = attackerCounterWindow;
            res.wasSweetSpot = isSweetSpot;
            res.comboFinisherName = comboFinisherName;

            if (defenderState == FighterState.Guarding)
            {
                res.wasBlocked = true;
                float guardBreakMult = (1f + (specialAbility != null ? specialAbility.guardBreakBonus : 0f)) * charged * mods.guardBreakMult;
                float baseGuardDmg = (punch == PunchType.PartSignature && activeSignature != null)
                    ? activeSignature.guardDamage
                    : (18f + punchMult * 14f);
                float guardDmg = baseGuardDmg * guardBreakMult;
                res.guardDamage = guardDmg;

                if (defenderGuardStability - guardDmg <= 0f)
                {
                    res.brokeGuard = true;
                    res.finalDamage = Mathf.Round(raw * 0.65f);
                }
                else
                {
                    res.finalDamage = Mathf.Max(1f, Mathf.Round(raw * 0.24f));
                    res.knockbackForce *= 0.42f;
                }
            }
            else if (wrongSlipGraze)
            {
                // Punishes blindly mashing Slip in the wrong direction vs a Hook arc
                res.finalDamage = Mathf.Max(2f, Mathf.Round(raw * 0.58f));
                res.knockbackForce *= 0.85f;
            }
            else
            {
                float stunnedBonus = (defenderState == FighterState.Stunned || defenderState == FighterState.GuardBroken) ? 1.25f : 1f;
                res.finalDamage = Mathf.Max(2f, Mathf.Round(raw * stunnedBonus));
            }

            if (res.knockbackForce > 0f)
            {
                res.knockbackForce *= charged * mods.knockbackMult;
            }

            return res;
        }
    }
}
