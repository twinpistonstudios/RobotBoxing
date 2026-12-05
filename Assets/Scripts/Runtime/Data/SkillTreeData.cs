using System;
using System.Collections.Generic;
using UnityEngine;

namespace IronKnuckle.Data
{
    [Serializable]
    public class SkillNodeDef
    {
        public string id;
        public string displayName;
        public string description;
        public SkillBranch branch;
        public int tier; // 1..3
        public string prerequisiteId;
        public int costSkillPoints;
        public int costScrap;

        // Combat & stat bonuses
        public float damagePct;
        public float heavyDamagePct;
        public float guardBreakPct;
        public float knockbackPct;
        public float wallSlamBonusPct;
        public float maxHpPct;
        public float guardStabilityBonus;
        public float parryWindowBonus;
        public float slipCounterBonus;
        public float staminaRegenPct;
        public float moveSpeedPct;
        public float dashCooldownPct;
        public float antiSpamReductionPct;
        public float lifestealOnCounterPct;
        public float overdriveGainPct;
    }

    [Serializable]
    public class PartSignatureDef
    {
        public string id;
        public string requiredPartId;
        public string modelCode;
        public string displayName;
        public string shortLabel;
        public string description;
        public SignatureEffectKind effectKind;
        public int costSkillPoints;
        public int costScrap;

        public float overdriveCost = 28f;
        public float staminaCost = 22f;
        public float cooldown = 5.5f;
        public float damageMultiplier = 1.65f;
        public float windupSec = 0.34f;
        public float activeSec = 0.22f;
        public float recoverySec = 0.30f;
        public float reachMeters = 2.75f;
        public float knockbackForce = 1.6f; // Negative values pull opponent toward attacker!
        public float guardDamage = 36f;
        public float stunDuration = 0.45f;
        public float armorShred = 24f;
        public bool grantsHyperArmor;
        public float selfHealPct;
        public float selfOverdriveGain;
        public float selfGuardRestore;
    }

    [Serializable]
    public struct CombatSkillModifiers
    {
        public float damageMult;
        public float heavyDamageMult;
        public float guardBreakMult;
        public float knockbackMult;
        public float wallSlamBonus;
        public float maxHpMult;
        public float guardStabilityBonus;
        public float parryWindowBonus;
        public float slipCounterBonus;
        public float staminaRegenMult;
        public float moveSpeedMult;
        public float dashCooldownMult;
        public float antiSpamReduction;
        public float lifestealOnCounter;
        public float overdriveGainMult;

        public static CombatSkillModifiers Identity => new CombatSkillModifiers
        {
            damageMult = 1f,
            heavyDamageMult = 1f,
            guardBreakMult = 1f,
            knockbackMult = 1f,
            wallSlamBonus = 0f,
            maxHpMult = 1f,
            guardStabilityBonus = 0f,
            parryWindowBonus = 0f,
            slipCounterBonus = 0f,
            staminaRegenMult = 1f,
            moveSpeedMult = 1f,
            dashCooldownMult = 1f,
            antiSpamReduction = 0f,
            lifestealOnCounter = 0f,
            overdriveGainMult = 1f
        };
    }

    public static class SkillTreeCatalog
    {
        private static readonly List<SkillNodeDef> Nodes = BuildNodes();

        public static IReadOnlyList<SkillNodeDef> All => Nodes;

        public static SkillNodeDef Get(string id)
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].id == id) return Nodes[i];
            }
            return null;
        }

        public static List<SkillNodeDef> GetByBranch(SkillBranch branch)
        {
            var list = new List<SkillNodeDef>();
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].branch == branch) list.Add(Nodes[i]);
            }
            return list;
        }

        public static CombatSkillModifiers Evaluate(IReadOnlyList<string> unlockedIds)
        {
            var m = CombatSkillModifiers.Identity;
            if (unlockedIds == null) return m;
            for (int i = 0; i < unlockedIds.Count; i++)
            {
                var n = Get(unlockedIds[i]);
                if (n == null) continue;
                m.damageMult += n.damagePct;
                m.heavyDamageMult += n.heavyDamagePct;
                m.guardBreakMult += n.guardBreakPct;
                m.knockbackMult += n.knockbackPct;
                m.wallSlamBonus += n.wallSlamBonusPct;
                m.maxHpMult += n.maxHpPct;
                m.guardStabilityBonus += n.guardStabilityBonus;
                m.parryWindowBonus += n.parryWindowBonus;
                m.slipCounterBonus += n.slipCounterBonus;
                m.staminaRegenMult += n.staminaRegenPct;
                m.moveSpeedMult += n.moveSpeedPct;
                m.dashCooldownMult = Mathf.Max(0.55f, m.dashCooldownMult - n.dashCooldownPct);
                m.antiSpamReduction = Mathf.Clamp(m.antiSpamReduction + n.antiSpamReductionPct, 0f, 0.70f);
                m.lifestealOnCounter += n.lifestealOnCounterPct;
                m.overdriveGainMult += n.overdriveGainPct;
            }
            return m;
        }

        private static List<SkillNodeDef> BuildNodes()
        {
            return new List<SkillNodeDef>
            {
                // ---- DEMOLITION BRANCH (Power, Stagger & Cage Wall Slams) ----
                new SkillNodeDef
                {
                    id = "skill_demo_pistons", displayName = "HEAVY PISTONS",
                    description = "+8% All Punch Damage & +10% Impact Knockback.",
                    branch = SkillBranch.Demolition, tier = 1, prerequisiteId = "",
                    costSkillPoints = 1, costScrap = 180,
                    damagePct = 0.08f, knockbackPct = 0.10f
                },
                new SkillNodeDef
                {
                    id = "skill_demo_sledge", displayName = "SLEDGEHAMMER KNUCKLES",
                    description = "+14% Hook, Uppercut & Signature Damage.",
                    branch = SkillBranch.Demolition, tier = 1, prerequisiteId = "skill_demo_pistons",
                    costSkillPoints = 1, costScrap = 260,
                    heavyDamagePct = 0.14f
                },
                new SkillNodeDef
                {
                    id = "skill_demo_breaker", displayName = "ARMOR CRACKER",
                    description = "+28% Guard Break & Localized Armor Wear per strike.",
                    branch = SkillBranch.Demolition, tier = 2, prerequisiteId = "skill_demo_sledge",
                    costSkillPoints = 2, costScrap = 420,
                    guardBreakPct = 0.28f
                },
                new SkillNodeDef
                {
                    id = "skill_demo_wallslam", displayName = "CAGE CRUSHER",
                    description = "+25% Knockback Push & +45% Cage Wall-Slam Bonus Damage.",
                    branch = SkillBranch.Demolition, tier = 2, prerequisiteId = "skill_demo_breaker",
                    costSkillPoints = 2, costScrap = 540,
                    knockbackPct = 0.25f, wallSlamBonusPct = 0.45f
                },
                new SkillNodeDef
                {
                    id = "skill_demo_seismic", displayName = "SEISMIC FINISHER",
                    description = "+15% Base Damage, +18% Heavy Damage & +20% Overdrive Gain.",
                    branch = SkillBranch.Demolition, tier = 3, prerequisiteId = "skill_demo_wallslam",
                    costSkillPoints = 3, costScrap = 850,
                    damagePct = 0.15f, heavyDamagePct = 0.18f, overdriveGainPct = 0.20f
                },

                // ---- IRON DEFENSE BRANCH (Chassis HP, Guard Stability & Iron Parry) ----
                new SkillNodeDef
                {
                    id = "skill_def_frame", displayName = "REINFORCED CHASSIS",
                    description = "+10% Max Hull Integrity (HP) in combat.",
                    branch = SkillBranch.IronDefense, tier = 1, prerequisiteId = "",
                    costSkillPoints = 1, costScrap = 180,
                    maxHpPct = 0.10f
                },
                new SkillNodeDef
                {
                    id = "skill_def_parry", displayName = "IRON PARRY TIMING",
                    description = "+0.10s Timed Guard Parry Window to shove attackers back.",
                    branch = SkillBranch.IronDefense, tier = 1, prerequisiteId = "skill_def_frame",
                    costSkillPoints = 1, costScrap = 260,
                    parryWindowBonus = 0.10f
                },
                new SkillNodeDef
                {
                    id = "skill_def_posture", displayName = "POSTURE ANCHOR",
                    description = "+30 Guard Stability against heavy hooks & uppercuts.",
                    branch = SkillBranch.IronDefense, tier = 2, prerequisiteId = "skill_def_parry",
                    costSkillPoints = 2, costScrap = 420,
                    guardStabilityBonus = 30f
                },
                new SkillNodeDef
                {
                    id = "skill_def_reactive", displayName = "REACTIVE PLATING",
                    description = "Counter strikes & Parries siphon +8% HP Repair back.",
                    branch = SkillBranch.IronDefense, tier = 2, prerequisiteId = "skill_def_posture",
                    costSkillPoints = 2, costScrap = 540,
                    lifestealOnCounterPct = 0.08f
                },
                new SkillNodeDef
                {
                    id = "skill_def_bastion", displayName = "UNBREAKABLE BASTION",
                    description = "+14% Max HP, +40 Guard Stability & +0.08s Parry Window.",
                    branch = SkillBranch.IronDefense, tier = 3, prerequisiteId = "skill_def_reactive",
                    costSkillPoints = 3, costScrap = 850,
                    maxHpPct = 0.14f, guardStabilityBonus = 40f, parryWindowBonus = 0.08f
                },

                // ---- SCRAP-FU & MOBILITY BRANCH (Footwork, Directional Slip, Stamina Rhythm) ----
                new SkillNodeDef
                {
                    id = "skill_mob_footwork", displayName = "HYDRAULIC FOOTWORK",
                    description = "+12% Ring Footwork Speed & 15% Faster Hydraulic Dash Cooldown.",
                    branch = SkillBranch.ScrapFu, tier = 1, prerequisiteId = "",
                    costSkillPoints = 1, costScrap = 180,
                    moveSpeedPct = 0.12f, dashCooldownPct = 0.15f
                },
                new SkillNodeDef
                {
                    id = "skill_mob_slip", displayName = "RAZOR SLIP REFLEX",
                    description = "+22% Counter Damage after a clean Directional Slip or Parry.",
                    branch = SkillBranch.ScrapFu, tier = 1, prerequisiteId = "skill_mob_footwork",
                    costSkillPoints = 1, costScrap = 260,
                    slipCounterBonus = 0.22f
                },
                new SkillNodeDef
                {
                    id = "skill_mob_cardio", displayName = "CARDIO CONDENSERS",
                    description = "+28% Stamina Recovery Rate across exchanges.",
                    branch = SkillBranch.ScrapFu, tier = 2, prerequisiteId = "skill_mob_slip",
                    costSkillPoints = 2, costScrap = 420,
                    staminaRegenPct = 0.28f
                },
                new SkillNodeDef
                {
                    id = "skill_mob_rhythm", displayName = "RHYTHM DISCIPLINE",
                    description = "Reduces Anti-Spam chain stamina penalty by 45%.",
                    branch = SkillBranch.ScrapFu, tier = 2, prerequisiteId = "skill_mob_cardio",
                    costSkillPoints = 2, costScrap = 540,
                    antiSpamReductionPct = 0.45f
                },
                new SkillNodeDef
                {
                    id = "skill_mob_surge", displayName = "COUNTER-SURGE CORE",
                    description = "+35% Overdrive Gain, +25% Counter Bonus & 15% Dash Cooldown.",
                    branch = SkillBranch.ScrapFu, tier = 3, prerequisiteId = "skill_mob_rhythm",
                    costSkillPoints = 3, costScrap = 850,
                    overdriveGainPct = 0.35f, slipCounterBonus = 0.25f, dashCooldownPct = 0.15f
                }
            };
        }
    }

    public static class SeriASignatureCatalog
    {
        private static readonly List<PartSignatureDef> Signatures = BuildSignatures();

        public static IReadOnlyList<PartSignatureDef> All => Signatures;

        public static PartSignatureDef GetById(string id)
        {
            for (int i = 0; i < Signatures.Count; i++)
            {
                if (Signatures[i].id == id) return Signatures[i];
            }
            return null;
        }

        public static PartSignatureDef GetByPartId(string partId)
        {
            if (string.IsNullOrEmpty(partId)) return null;
            for (int i = 0; i < Signatures.Count; i++)
            {
                if (Signatures[i].requiredPartId == partId) return Signatures[i];
            }
            return null;
        }

        public static PartSignatureDef ResolveBestSignatureForLoadout(
            string headId, string torsoId, string leftArmId, string rightArmId, string legsId, string coreId,
            Func<string, bool> isUnlockedCheck)
        {
            // Check offensive arms first, then core, torso, head, legs so specialized weapons take priority
            string[] orderedSlots = { rightArmId, leftArmId, coreId, torsoId, headId, legsId };
            for (int i = 0; i < orderedSlots.Length; i++)
            {
                var sig = GetByPartId(orderedSlots[i]);
                if (sig != null && (isUnlockedCheck == null || isUnlockedCheck(sig.id)))
                {
                    return sig;
                }
            }
            return null;
        }

        private static List<PartSignatureDef> BuildSignatures()
        {
            return new List<PartSignatureDef>
            {
                new PartSignatureDef
                {
                    id = "sig_a01_steam_vent", requiredPartId = "torso_a01", modelCode = "a01",
                    displayName = "VALVE STEAM OVERCLOCK", shortLabel = "STEAM VENT",
                    description = "Seri-01 Hurda Vana: Releases scorching boiler pressure that blasts foes back and vents +20 Overdrive & +25% Guard.",
                    effectKind = SignatureEffectKind.SteamOverclock,
                    costSkillPoints = 1, costScrap = 160,
                    overdriveCost = 20f, staminaCost = 16f, cooldown = 5.0f,
                    damageMultiplier = 1.48f, windupSec = 0.28f, activeSec = 0.22f, recoverySec = 0.24f,
                    reachMeters = 2.65f, knockbackForce = 2.1f, guardDamage = 32f, stunDuration = 0.45f,
                    armorShred = 22f, selfOverdriveGain = 14f, selfGuardRestore = 25f
                },
                new PartSignatureDef
                {
                    id = "sig_a02_diesel_cross", requiredPartId = "core_a02", modelCode = "a02",
                    displayName = "DIESEL AFTERBURN CROSS", shortLabel = "DIESEL CROSS",
                    description = "Seri-02 Ironbrawl: Ignites dorsal diesel exhaust to fire a high-velocity piston cross with massive shove.",
                    effectKind = SignatureEffectKind.BurnCross,
                    costSkillPoints = 1, costScrap = 220,
                    overdriveCost = 26f, staminaCost = 20f, cooldown = 5.5f,
                    damageMultiplier = 1.72f, windupSec = 0.30f, activeSec = 0.20f, recoverySec = 0.28f,
                    reachMeters = 2.95f, knockbackForce = 2.4f, guardDamage = 34f, stunDuration = 0.42f, armorShred = 26f
                },
                new PartSignatureDef
                {
                    id = "sig_a03_rollcage_ram", requiredPartId = "torso_a03", modelCode = "a03",
                    displayName = "BASTION ROLL-CAGE RAM", shortLabel = "CAGE RAM",
                    description = "Seri-03 Bastion: Braces heavy roll-cage with Hyper-Armor and slams straight through counter fire.",
                    effectKind = SignatureEffectKind.HyperArmorRam,
                    costSkillPoints = 1, costScrap = 260,
                    overdriveCost = 25f, staminaCost = 22f, cooldown = 6.0f,
                    damageMultiplier = 1.62f, windupSec = 0.34f, activeSec = 0.24f, recoverySec = 0.28f,
                    reachMeters = 2.75f, knockbackForce = 2.6f, guardDamage = 48f, stunDuration = 0.55f,
                    armorShred = 28f, grantsHyperArmor = true
                },
                new PartSignatureDef
                {
                    id = "sig_a04_chain_haymaker", requiredPartId = "rarm_a04", modelCode = "a04",
                    displayName = "IRONCLAD CHAIN HAYMAKER", shortLabel = "HAYMAKER",
                    description = "Seri-04 Zincirli: Swings the heavy chain-wrapped gauntlet in a brutal wrecking-ball arc.",
                    effectKind = SignatureEffectKind.ChainHaymaker,
                    costSkillPoints = 2, costScrap = 320,
                    overdriveCost = 30f, staminaCost = 24f, cooldown = 6.0f,
                    damageMultiplier = 1.92f, windupSec = 0.40f, activeSec = 0.22f, recoverySec = 0.34f,
                    reachMeters = 2.65f, knockbackForce = 2.7f, guardDamage = 44f, stunDuration = 0.55f, armorShred = 32f
                },
                new PartSignatureDef
                {
                    id = "sig_a05_muffler_flurry", requiredPartId = "legs_a05", modelCode = "a05",
                    displayName = "MUFFLER SIDESTEP FLURRY", shortLabel = "MUFFLER FLURRY",
                    description = "Seri-05 Susturucu: Snap-closes distance on overdrive pistons to land a rapid-fire twin combo.",
                    effectKind = SignatureEffectKind.SidestepFlurry,
                    costSkillPoints = 1, costScrap = 280,
                    overdriveCost = 22f, staminaCost = 18f, cooldown = 4.6f,
                    damageMultiplier = 1.56f, windupSec = 0.24f, activeSec = 0.26f, recoverySec = 0.22f,
                    reachMeters = 3.05f, knockbackForce = 1.4f, guardDamage = 30f, stunDuration = 0.40f, armorShred = 20f
                },
                new PartSignatureDef
                {
                    id = "sig_a06_meathook_yank", requiredPartId = "rarm_a06", modelCode = "a06",
                    displayName = "MEATHOOK YANK", shortLabel = "KANCA ÇEKİŞ",
                    description = "Seri-06 Kanca Kollu: Kavisli dev kanca ile rakibi yakalayıp kendine doğru çeker ve 0.75s sersemletir!",
                    effectKind = SignatureEffectKind.HookPull,
                    costSkillPoints = 1, costScrap = 240,
                    overdriveCost = 24f, staminaCost = 20f, cooldown = 5.2f,
                    damageMultiplier = 1.58f, windupSec = 0.32f, activeSec = 0.24f, recoverySec = 0.24f,
                    reachMeters = 3.25f, knockbackForce = -2.4f, guardDamage = 42f, stunDuration = 0.75f, armorShred = 26f
                },
                new PartSignatureDef
                {
                    id = "sig_a07_radiator_blast", requiredPartId = "torso_a07", modelCode = "a07",
                    displayName = "RADIATOR THERMAL BLAST", shortLabel = "ISI PATLAMASI",
                    description = "Seri-07 Radyatörlü: Superheats chest core and unleashes an unblockable close-range thermal shockwave.",
                    effectKind = SignatureEffectKind.ThermalBlast,
                    costSkillPoints = 2, costScrap = 360,
                    overdriveCost = 30f, staminaCost = 22f, cooldown = 6.2f,
                    damageMultiplier = 1.78f, windupSec = 0.34f, activeSec = 0.22f, recoverySec = 0.30f,
                    reachMeters = 2.65f, knockbackForce = 2.3f, guardDamage = 65f, stunDuration = 0.55f, armorShred = 42f
                },
                new PartSignatureDef
                {
                    id = "sig_a08_ironhead_butt", requiredPartId = "head_a08", modelCode = "a08",
                    displayName = "RIVETED IRONHEAD BUTT", shortLabel = "KAFA DARBESİ",
                    description = "Seri-08 Perçinli Kask: Drives the studded steel skull straight into the opponent's guard, shattering poise.",
                    effectKind = SignatureEffectKind.IronHeadbutt,
                    costSkillPoints = 2, costScrap = 380,
                    overdriveCost = 26f, staminaCost = 20f, cooldown = 5.8f,
                    damageMultiplier = 1.75f, windupSec = 0.30f, activeSec = 0.18f, recoverySec = 0.28f,
                    reachMeters = 2.45f, knockbackForce = 1.9f, guardDamage = 72f, stunDuration = 0.80f,
                    armorShred = 36f, grantsHyperArmor = true
                },
                new PartSignatureDef
                {
                    id = "sig_a09_air_cannon", requiredPartId = "core_a09", modelCode = "a09",
                    displayName = "COMPRESSOR AIR-CANNON", shortLabel = "BASINÇ TOPU",
                    description = "Seri-09 Kompresörlü: Fires a long-range (3.5m) pneumatic air-shock blast that launches opponents back.",
                    effectKind = SignatureEffectKind.AirCannon,
                    costSkillPoints = 2, costScrap = 400,
                    overdriveCost = 28f, staminaCost = 18f, cooldown = 5.6f,
                    damageMultiplier = 1.65f, windupSec = 0.30f, activeSec = 0.20f, recoverySec = 0.28f,
                    reachMeters = 3.55f, knockbackForce = 2.95f, guardDamage = 40f, stunDuration = 0.50f, armorShred = 24f
                },
                new PartSignatureDef
                {
                    id = "sig_a10_chisel_cut", requiredPartId = "head_a10", modelCode = "a10",
                    displayName = "CHISEL-JAW RISING CUT", shortLabel = "KESKİ ÇENE",
                    description = "Seri-10 Keski Çeneli: Precision serrated uppercut arc that slices deep through armor plating.",
                    effectKind = SignatureEffectKind.RisingCut,
                    costSkillPoints = 2, costScrap = 420,
                    overdriveCost = 26f, staminaCost = 22f, cooldown = 5.4f,
                    damageMultiplier = 1.84f, windupSec = 0.34f, activeSec = 0.22f, recoverySec = 0.30f,
                    reachMeters = 2.55f, knockbackForce = 1.75f, guardDamage = 48f, stunDuration = 0.52f, armorShred = 46f
                },
                new PartSignatureDef
                {
                    id = "sig_a11_spring_leap", requiredPartId = "legs_a11", modelCode = "a11",
                    displayName = "COIL-SPRING LEAP HOOK", shortLabel = "YAYLI SIÇRAMA",
                    description = "Seri-11 Yaylı Bacak: Coils heavy suspension springs and catapults 3.3m into a thunderous flying hook!",
                    effectKind = SignatureEffectKind.LeapHook,
                    costSkillPoints = 2, costScrap = 440,
                    overdriveCost = 28f, staminaCost = 24f, cooldown = 5.5f,
                    damageMultiplier = 1.82f, windupSec = 0.34f, activeSec = 0.24f, recoverySec = 0.30f,
                    reachMeters = 3.35f, knockbackForce = 2.25f, guardDamage = 42f, stunDuration = 0.58f, armorShred = 28f
                },
                new PartSignatureDef
                {
                    id = "sig_a12_oildrum_fortress", requiredPartId = "torso_a12", modelCode = "a12",
                    displayName = "OIL-DRUM FORTRESS", shortLabel = "VARİL ZIRH",
                    description = "Seri-12 Yağ Varili: Hyper-armor barrel slam that restores +9% Hull HP and +40 Guard Stability.",
                    effectKind = SignatureEffectKind.FortressShield,
                    costSkillPoints = 2, costScrap = 460,
                    overdriveCost = 30f, staminaCost = 20f, cooldown = 6.5f,
                    damageMultiplier = 1.60f, windupSec = 0.32f, activeSec = 0.24f, recoverySec = 0.28f,
                    reachMeters = 2.65f, knockbackForce = 2.15f, guardDamage = 45f, stunDuration = 0.50f,
                    armorShred = 22f, grantsHyperArmor = true, selfHealPct = 0.09f, selfGuardRestore = 40f
                },
                new PartSignatureDef
                {
                    id = "sig_a13_buckler_bash", requiredPartId = "larm_a13", modelCode = "a13",
                    displayName = "RIOT BUCKLER PARRY-BASH", shortLabel = "KALKAN ÇARPMA",
                    description = "Seri-13 Kafes Maske: Braces left buckler (hyper-armor) and rams forward for a heavy 0.85s stun!",
                    effectKind = SignatureEffectKind.BucklerParryBash,
                    costSkillPoints = 2, costScrap = 480,
                    overdriveCost = 26f, staminaCost = 20f, cooldown = 5.4f,
                    damageMultiplier = 1.68f, windupSec = 0.26f, activeSec = 0.22f, recoverySec = 0.26f,
                    reachMeters = 2.70f, knockbackForce = 2.4f, guardDamage = 62f, stunDuration = 0.85f,
                    armorShred = 30f, grantsHyperArmor = true
                },
                new PartSignatureDef
                {
                    id = "sig_a14_hydraulic_piledriver", requiredPartId = "rarm_a14", modelCode = "a14",
                    displayName = "HYDRAULIC PILEDRIVER", shortLabel = "KRİKO ÇAKICI",
                    description = "Seri-14 Kriko Yumruk: Twin-jackhammer piston thrust that annihilates guard and blasts foes across the cage.",
                    effectKind = SignatureEffectKind.GuardShatter,
                    costSkillPoints = 3, costScrap = 620,
                    overdriveCost = 34f, staminaCost = 26f, cooldown = 6.5f,
                    damageMultiplier = 2.08f, windupSec = 0.40f, activeSec = 0.22f, recoverySec = 0.34f,
                    reachMeters = 2.85f, knockbackForce = 3.2f, guardDamage = 90f, stunDuration = 0.70f,
                    armorShred = 48f, grantsHyperArmor = true
                },
                new PartSignatureDef
                {
                    id = "sig_a15_sandstorm_barrage", requiredPartId = "rarm_a15", modelCode = "a15",
                    displayName = "SANDSTORM APEX BARRAGE", shortLabel = "KUM FIRTINASI",
                    description = "Seri-15 Apex Boksör: Blistering high-speed multi-knuckle finisher with +20 Overdrive siphon.",
                    effectKind = SignatureEffectKind.ApexBarrage,
                    costSkillPoints = 3, costScrap = 700,
                    overdriveCost = 32f, staminaCost = 22f, cooldown = 5.5f,
                    damageMultiplier = 1.98f, windupSec = 0.28f, activeSec = 0.28f, recoverySec = 0.26f,
                    reachMeters = 3.00f, knockbackForce = 2.35f, guardDamage = 56f, stunDuration = 0.60f,
                    armorShred = 38f, selfOverdriveGain = 18f
                },
                // ---- SERI B & BLACK MARKET SIGNATURES ----
                new PartSignatureDef
                {
                    id = "sig_b16_jackal_rush", requiredPartId = "legs_b16", modelCode = "b16",
                    displayName = "JACKAL DUST BLITZ", shortLabel = "ÇAKAL ATILIMI",
                    description = "Seri-B16 Çakal: Low-profile sprint lunge ending in a razor counter-snap.",
                    effectKind = SignatureEffectKind.SidestepFlurry,
                    costSkillPoints = 1, costScrap = 240,
                    overdriveCost = 20f, staminaCost = 14f, cooldown = 4.4f,
                    damageMultiplier = 1.54f, windupSec = 0.22f, activeSec = 0.22f, recoverySec = 0.20f,
                    reachMeters = 3.10f, knockbackForce = 1.45f, guardDamage = 28f, stunDuration = 0.40f, armorShred = 22f
                },
                new PartSignatureDef
                {
                    id = "sig_b17_windbreaker", requiredPartId = "rarm_b17", modelCode = "b17",
                    displayName = "WINDBREAKER BLADE CLEAVE", shortLabel = "RÜZGAR BIÇAĞI",
                    description = "Kaçak B-17 Rüzgar Kırıcı: Extends high-frequency gauntlet blade, shredding 55% armor & slicing guard.",
                    effectKind = SignatureEffectKind.WindbreakerSlash,
                    costSkillPoints = 2, costScrap = 450,
                    overdriveCost = 24f, staminaCost = 16f, cooldown = 4.8f,
                    damageMultiplier = 1.94f, windupSec = 0.24f, activeSec = 0.20f, recoverySec = 0.22f,
                    reachMeters = 3.20f, knockbackForce = 1.85f, guardDamage = 64f, stunDuration = 0.55f, armorShred = 55f
                },
                new PartSignatureDef
                {
                    id = "sig_b18_scorpion_lash", requiredPartId = "core_b18", modelCode = "b18",
                    displayName = "SCORPION TAIL STINGER", shortLabel = "AKREP İĞNESİ",
                    description = "Seri-B18 Akrep: Overhead articulated stinger whip that inflicts lethal shock stun.",
                    effectKind = SignatureEffectKind.ScorpionTailLash,
                    costSkillPoints = 1, costScrap = 280,
                    overdriveCost = 24f, staminaCost = 16f, cooldown = 5.0f,
                    damageMultiplier = 1.72f, windupSec = 0.26f, activeSec = 0.22f, recoverySec = 0.24f,
                    reachMeters = 3.30f, knockbackForce = 1.65f, guardDamage = 38f, stunDuration = 0.72f, armorShred = 34f
                },
                new PartSignatureDef
                {
                    id = "sig_b19_curved_slice", requiredPartId = "torso_b19", modelCode = "b19",
                    displayName = "AERO-RADIATOR COUNTER", shortLabel = "ISI AKIŞI",
                    description = "Seri-B19 Kavisli: Vents back radiator fins to trigger +20 Overdrive & Guard restoration.",
                    effectKind = SignatureEffectKind.SteamOverclock,
                    costSkillPoints = 1, costScrap = 310,
                    overdriveCost = 20f, staminaCost = 15f, cooldown = 4.9f,
                    damageMultiplier = 1.56f, windupSec = 0.24f, activeSec = 0.20f, recoverySec = 0.22f,
                    reachMeters = 2.80f, knockbackForce = 1.9f, guardDamage = 34f, stunDuration = 0.45f,
                    armorShred = 24f, selfOverdriveGain = 16f, selfGuardRestore = 25f
                },
                new PartSignatureDef
                {
                    id = "sig_b20_optic_snipe", requiredPartId = "head_b20", modelCode = "b20",
                    displayName = "TWIN-VISOR PINPOINT", shortLabel = "NİŞAN DARBESİ",
                    description = "Seri-B20 İzcilik: Locks micro-fractures in enemy plating for a razor precision cross.",
                    effectKind = SignatureEffectKind.OpticalSnipe,
                    costSkillPoints = 1, costScrap = 340,
                    overdriveCost = 22f, staminaCost = 16f, cooldown = 4.8f,
                    damageMultiplier = 1.78f, windupSec = 0.24f, activeSec = 0.18f, recoverySec = 0.22f,
                    reachMeters = 3.05f, knockbackForce = 1.85f, guardDamage = 40f, stunDuration = 0.50f, armorShred = 44f
                },
                new PartSignatureDef
                {
                    id = "sig_b21_rally_blitz", requiredPartId = "torso_b21", modelCode = "b21",
                    displayName = "RALLY HEADLAMP DAZZLE", shortLabel = "FAR BASKINI",
                    description = "Seri-B21 Rallici: Blinding dual-lamp flash lunge staggering foes wide open.",
                    effectKind = SignatureEffectKind.OpticalSnipe,
                    costSkillPoints = 2, costScrap = 380,
                    overdriveCost = 24f, staminaCost = 16f, cooldown = 5.0f,
                    damageMultiplier = 1.72f, windupSec = 0.24f, activeSec = 0.20f, recoverySec = 0.22f,
                    reachMeters = 3.10f, knockbackForce = 1.95f, guardDamage = 44f, stunDuration = 0.68f, armorShred = 30f
                },
                new PartSignatureDef
                {
                    id = "sig_b22_blade_cyclone", requiredPartId = "rarm_b22", modelCode = "b22",
                    displayName = "TWIN BLADE CYCLONE", shortLabel = "BIÇAK KASIRGASI",
                    description = "Seri-B22 Bıçak Kollu: Spinning twin-forearm blade whirlwind carving through defense.",
                    effectKind = SignatureEffectKind.BladeCyclone,
                    costSkillPoints = 2, costScrap = 430,
                    overdriveCost = 26f, staminaCost = 18f, cooldown = 4.9f,
                    damageMultiplier = 1.88f, windupSec = 0.25f, activeSec = 0.26f, recoverySec = 0.22f,
                    reachMeters = 3.00f, knockbackForce = 2.0f, guardDamage = 58f, stunDuration = 0.55f, armorShred = 48f
                },
                new PartSignatureDef
                {
                    id = "sig_b23_signal_disrupt", requiredPartId = "core_b23", modelCode = "b23",
                    displayName = "PULSE WHIP DISRUPTOR", shortLabel = "SİNYAL ŞOKU",
                    description = "Seri-B23 Antenli: Twin whip-antennas arc electromagnetic pulse, breaking guard cleanly.",
                    effectKind = SignatureEffectKind.AirCannon,
                    costSkillPoints = 2, costScrap = 460,
                    overdriveCost = 25f, staminaCost = 16f, cooldown = 5.1f,
                    damageMultiplier = 1.66f, windupSec = 0.26f, activeSec = 0.20f, recoverySec = 0.24f,
                    reachMeters = 3.45f, knockbackForce = 2.55f, guardDamage = 56f, stunDuration = 0.62f, armorShred = 28f
                },
                new PartSignatureDef
                {
                    id = "sig_b24_fox_step", requiredPartId = "legs_b24", modelCode = "b24",
                    displayName = "DESERT FOX DASH-STRIKE", shortLabel = "TİLKİ SIÇRAYIŞI",
                    description = "Seri-B24 Çöl Tilkisi: Ultra-agile low-gravity pounce landing fast twin counters.",
                    effectKind = SignatureEffectKind.AeroDiveKick,
                    costSkillPoints = 2, costScrap = 500,
                    overdriveCost = 24f, staminaCost = 16f, cooldown = 4.5f,
                    damageMultiplier = 1.76f, windupSec = 0.24f, activeSec = 0.22f, recoverySec = 0.20f,
                    reachMeters = 3.35f, knockbackForce = 2.1f, guardDamage = 38f, stunDuration = 0.50f, armorShred = 30f
                },
                new PartSignatureDef
                {
                    id = "sig_b25_turbo_overboost", requiredPartId = "core_b25", modelCode = "b25",
                    displayName = "TURBO IMPELLER OVERBOOST", shortLabel = "TURBO BOOST",
                    description = "Seri-B25 Turbo: Spools dorsal compressor fan to supersonic RPM for +22 Overdrive & jet strike.",
                    effectKind = SignatureEffectKind.TurboOverboost,
                    costSkillPoints = 2, costScrap = 560,
                    overdriveCost = 26f, staminaCost = 16f, cooldown = 5.0f,
                    damageMultiplier = 1.84f, windupSec = 0.24f, activeSec = 0.22f, recoverySec = 0.22f,
                    reachMeters = 3.25f, knockbackForce = 2.35f, guardDamage = 46f, stunDuration = 0.54f,
                    armorShred = 34f, selfOverdriveGain = 22f
                },
                new PartSignatureDef
                {
                    id = "sig_b26_whip_snare", requiredPartId = "rarm_b26", modelCode = "b26",
                    displayName = "HYDRAULIC WHIP SNARE", shortLabel = "KIRBAÇ ÇEKİŞ",
                    description = "Seri-B26 Kırbaç Kablolu: Lashes armored hydraulic cable at 3.5m to yank & stun opponents.",
                    effectKind = SignatureEffectKind.WhipSnare,
                    costSkillPoints = 2, costScrap = 610,
                    overdriveCost = 28f, staminaCost = 18f, cooldown = 5.2f,
                    damageMultiplier = 1.82f, windupSec = 0.28f, activeSec = 0.22f, recoverySec = 0.24f,
                    reachMeters = 3.50f, knockbackForce = -2.35f, guardDamage = 48f, stunDuration = 0.80f, armorShred = 32f
                },
                new PartSignatureDef
                {
                    id = "sig_b27_aero_dive", requiredPartId = "core_b27", modelCode = "b27",
                    displayName = "V-WING SUPERSONIC DIVE", shortLabel = "KANAT DALIŞI",
                    description = "Seri-B27 V-Kanatlı: Snaps V-spoiler wings into dive configuration for an explosive flying impact.",
                    effectKind = SignatureEffectKind.AeroDiveKick,
                    costSkillPoints = 3, costScrap = 680,
                    overdriveCost = 28f, staminaCost = 18f, cooldown = 5.0f,
                    damageMultiplier = 1.94f, windupSec = 0.26f, activeSec = 0.24f, recoverySec = 0.24f,
                    reachMeters = 3.45f, knockbackForce = 2.65f, guardDamage = 52f, stunDuration = 0.65f, armorShred = 36f
                },
                new PartSignatureDef
                {
                    id = "sig_b28_lens_sniper", requiredPartId = "head_b28", modelCode = "b28",
                    displayName = "TELEPHOTO WEAKPOINT LOCK", shortLabel = "LENS KİLİDİ",
                    description = "Seri-B28 Çift Lensli: Twin rotating telephoto optics lock micro-gaps for devastating armor shred.",
                    effectKind = SignatureEffectKind.OpticalSnipe,
                    costSkillPoints = 3, costScrap = 740,
                    overdriveCost = 28f, staminaCost = 18f, cooldown = 5.0f,
                    damageMultiplier = 1.96f, windupSec = 0.26f, activeSec = 0.20f, recoverySec = 0.24f,
                    reachMeters = 3.15f, knockbackForce = 2.15f, guardDamage = 54f, stunDuration = 0.60f, armorShred = 58f
                },
                new PartSignatureDef
                {
                    id = "sig_b29_acrobat_tempest", requiredPartId = "torso_b29", modelCode = "b29",
                    displayName = "SCALE-ARMOR TEMPEST", shortLabel = "AKROBAT FIRTINA",
                    description = "Seri-B29 İnce Akrobat: Unchains whirlwind acrobat strikes while recovering stamina & guard.",
                    effectKind = SignatureEffectKind.BladeCyclone,
                    costSkillPoints = 3, costScrap = 800,
                    overdriveCost = 30f, staminaCost = 16f, cooldown = 5.0f,
                    damageMultiplier = 1.92f, windupSec = 0.24f, activeSec = 0.28f, recoverySec = 0.22f,
                    reachMeters = 3.15f, knockbackForce = 2.25f, guardDamage = 56f, stunDuration = 0.58f,
                    armorShred = 42f, selfGuardRestore = 30f
                },
                new PartSignatureDef
                {
                    id = "sig_b30_sandskimmer_apex", requiredPartId = "legs_b30", modelCode = "b30",
                    displayName = "SAND-SKIMMER OVERDRIVE", shortLabel = "KUM KAYICI",
                    description = "Seri-B30 Kum Kayıcı: Apex Seri-B high-speed thruster skate barrage across the entire ring!",
                    effectKind = SignatureEffectKind.TurboOverboost,
                    costSkillPoints = 3, costScrap = 880,
                    overdriveCost = 32f, staminaCost = 18f, cooldown = 5.2f,
                    damageMultiplier = 2.02f, windupSec = 0.26f, activeSec = 0.26f, recoverySec = 0.24f,
                    reachMeters = 3.55f, knockbackForce = 2.70f, guardDamage = 60f, stunDuration = 0.65f,
                    armorShred = 46f, selfOverdriveGain = 20f
                }
            };
        }
    }
}
