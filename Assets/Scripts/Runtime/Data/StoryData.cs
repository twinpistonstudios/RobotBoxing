using System;
using System.Collections.Generic;

namespace IronKnuckle.Data
{
    [Serializable]
    public class StoryDialogueLine
    {
        public string speakerName;
        public string portraitFile;
        public string text;

        public StoryDialogueLine() { }

        public StoryDialogueLine(string speaker, string portrait, string line)
        {
            speakerName = speaker;
            portraitFile = portrait;
            text = line;
        }
    }

    [Serializable]
    public class StoryQuestDef
    {
        public string id;
        public int chapterIndex;
        public string chapterTitle;
        public string questTitle;
        public string objectiveText;
        public StoryQuestType questType;
        public string targetId;
        public int targetCount = 1;
        public int rewardScrap = 200;
        public int rewardShards = 10;
        public int rewardXp = 80;
        public string rewardPartOrSkeletonId;
        public StoryDialogueLine[] introLines;
        public StoryDialogueLine[] completeLines;
    }

    public static class StoryCampaignCatalog
    {
        private static List<StoryQuestDef> cached;

        public static List<StoryQuestDef> GetAllQuests()
        {
            if (cached != null) return cached;

            cached = new List<StoryQuestDef>
            {
                // ==============================================================
                // CHAPTER 1: SCRAPYARD AWAKENING
                // ==============================================================
                new StoryQuestDef
                {
                    id = "sq_01_vex_wake",
                    chapterIndex = 1,
                    chapterTitle = "CH.1: SCRAPYARD AWAKENING",
                    questTitle = "Grease & Blood",
                    objectiveText = "Speak with Chief Mechanic Vex at the Scrap Forge.",
                    questType = StoryQuestType.TalkToNPC,
                    targetId = "npc_vex",
                    targetCount = 1,
                    rewardScrap = 180,
                    rewardShards = 8,
                    rewardXp = 70,
                    rewardPartOrSkeletonId = "head_crt_retro",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "The Iron Syndicate torched our convoy last night and stole half our hydraulic rigs."),
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "You've got a rusted Brawler chassis and two heavy fists. Come find me at the Scrap Forge out in the Wasteland.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Good, your servos are still humming! Bolt this salvaged CRT-Optic dome onto your dome and sweep the yard for scrap.")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_02_loot_yard",
                    chapterIndex = 1,
                    chapterTitle = "CH.1: SCRAPYARD AWAKENING",
                    questTitle = "Dune Scavenger",
                    objectiveText = "Loot 2 Salvage Crates scattered across the Wasteland compound.",
                    questType = StoryQuestType.LootCrates,
                    targetId = "",
                    targetCount = 2,
                    rewardScrap = 240,
                    rewardShards = 12,
                    rewardXp = 90,
                    rewardPartOrSkeletonId = "larm_wreckball",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Raiders dropped iron crates around the canyon perimeter. Grab at least two before the rust storms bury 'em.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Solid haul! Look what was buried under the oil drums — a genuine Wrecking Ball gauntlet!")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_03_rustpit_cup",
                    chapterIndex = 1,
                    chapterTitle = "CH.1: SCRAPYARD AWAKENING",
                    questTitle = "Champion of the Rustpit",
                    objectiveText = "Enter and win the 4-Bot 'Rustpit Rookie Cup' Tournament.",
                    questType = StoryQuestType.WinTournament,
                    targetId = "tourn_rustpit_cup",
                    targetCount = 1,
                    rewardScrap = 360,
                    rewardShards = 18,
                    rewardXp = 140,
                    rewardPartOrSkeletonId = "skel_scrap_exo",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Step into the Rustpit Cage and flatten Crankjaw's rookie bracket. Take the belt and they'll have to notice us.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "THE RUSTPIT ROARS YOUR NAME! Take this welded Scrap Exo-Rig chassis — next stop is the Gasworks.")
                    }
                },

                // ==============================================================
                // CHAPTER 2: FUEL & FURY
                // ==============================================================
                new StoryQuestDef
                {
                    id = "sq_04_crankjaw_deal",
                    chapterIndex = 2,
                    chapterTitle = "CH.2: FUEL & FURY",
                    questTitle = "The Diesel Broker",
                    objectiveText = "Track down Crankjaw at the Gasworks Refinery gate.",
                    questType = StoryQuestType.TalkToNPC,
                    targetId = "npc_crankjaw",
                    targetCount = 1,
                    rewardScrap = 220,
                    rewardShards = 10,
                    rewardXp = 95,
                    rewardPartOrSkeletonId = "core_v8pipes",
                    introLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "So Vex's shiny pet thinks it can box? Come sniff the fumes over at the Gasworks Refinery, scrapheap!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "Haha! You don't flinch! Bolt on my spare V8 Exhaust Pack — you'll need the lung power for the Refinery Pit.")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_05_forge_upgrade",
                    chapterIndex = 2,
                    chapterTitle = "CH.2: FUEL & FURY",
                    questTitle = "Tempered Rivets",
                    objectiveText = "Upgrade any 2 robot parts or frames inside the Scrap Forge.",
                    questType = StoryQuestType.UpgradePart,
                    targetId = "",
                    targetCount = 2,
                    rewardScrap = 280,
                    rewardShards = 14,
                    rewardXp = 110,
                    rewardPartOrSkeletonId = "torso_v8engine",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Factory chrome snaps under Refinery brawlers. Head to the Scrap Forge and weld upgrades onto two parts.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Now she purrs like a war rig! Here's a V8 Supercharger torso straight off an old road tanker.")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_06_gasworks_brawl",
                    chapterIndex = 2,
                    chapterTitle = "CH.2: FUEL & FURY",
                    questTitle = "Burn the Refinery",
                    objectiveText = "Win the 'Gasworks Oil Brawl' Tournament.",
                    questType = StoryQuestType.WinTournament,
                    targetId = "tourn_gasworks_brawl",
                    targetCount = 1,
                    rewardScrap = 480,
                    rewardShards = 24,
                    rewardXp = 175,
                    rewardPartOrSkeletonId = "rarm_jackhammer",
                    introLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "Eight cylinders, boiling grease, zero mercy. Win my Gasworks Brawl and the Syndicate War-Rigs will start sweating.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "You cracked steel hulls open all night! Keep the Jackhammer Right gauntlet — you earned the thunder.")
                    }
                },

                // ==============================================================
                // CHAPTER 3: HIGHWAY OF STEEL
                // ==============================================================
                new StoryQuestDef
                {
                    id = "sq_07_valkyrie_ambush",
                    chapterIndex = 3,
                    chapterTitle = "CH.3: HIGHWAY OF STEEL",
                    questTitle = "Convoy Intercept",
                    objectiveText = "Meet Raider Scout Valkyrie on the Red Canyon ridge.",
                    questType = StoryQuestType.TalkToNPC,
                    targetId = "npc_valkyrie",
                    targetCount = 1,
                    rewardScrap = 320,
                    rewardShards = 15,
                    rewardXp = 130,
                    rewardPartOrSkeletonId = "legs_piston_hopper",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Warlord Krom's convoy is rolling through Red Canyon. Meet me by the canyon gate if you want a shot at his lieutenants.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Good timing. Strip these Piston Hopper legs onto your frame — you'll need agile footwork in the canyon dust.")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_08_counters",
                    chapterIndex = 3,
                    chapterTitle = "CH.3: HIGHWAY OF STEEL",
                    questTitle = "Slip the Haymaker",
                    objectiveText = "Score 8 Counter or Parry hits across any Arena matches.",
                    questType = StoryQuestType.ScoreCounters,
                    targetId = "",
                    targetCount = 8,
                    rewardScrap = 380,
                    rewardShards = 18,
                    rewardXp = 150,
                    rewardPartOrSkeletonId = "head_gladiator",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Heavy bruisers telegraph wide. Use your Dash or Slip right through their hooks and punish with clean Counters.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Textbook reflexes! Wear this Arena Gladiator helm — strikes fear into convoy bullies.")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_09_canyon_gauntlet",
                    chapterIndex = 3,
                    chapterTitle = "CH.3: HIGHWAY OF STEEL",
                    questTitle = "Red Canyon Takedown",
                    objectiveText = "Conquer the 8-Bot 'Red Canyon Convoy' Championship.",
                    questType = StoryQuestType.WinTournament,
                    targetId = "tourn_red_canyon",
                    targetCount = 1,
                    rewardScrap = 640,
                    rewardShards = 30,
                    rewardXp = 220,
                    rewardPartOrSkeletonId = "skel_furnace",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "An 8-fighter gauntlet on red canyon stone. Three rounds of knockout madness. Tear through the whole bracket!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Eight contenders smashed into scrap! Vex pulled a Furnace Piston Frame straight from their lead war-rig!")
                    }
                },

                // ==============================================================
                // CHAPTER 4: SYNDICATE SABOTAGE
                // ==============================================================
                new StoryQuestDef
                {
                    id = "sq_10_loot_supply",
                    chapterIndex = 4,
                    chapterTitle = "CH.4: SYNDICATE SABOTAGE",
                    questTitle = "Raiding the War Cache",
                    objectiveText = "Loot a total of 5 Salvage Crates across the Wasteland.",
                    questType = StoryQuestType.LootCrates,
                    targetId = "",
                    targetCount = 5,
                    rewardScrap = 440,
                    rewardShards = 22,
                    rewardXp = 180,
                    rewardPartOrSkeletonId = "larm_drill",
                    introLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "Krom stashed war crates behind every wreck in the sector. Clean out five crates before his scavengers retrieve 'em!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "We hit the motherlode! Look at the rotary cone on this Auger Drill Left gauntlet — tears guard bars like paper!")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_11_power_up",
                    chapterIndex = 4,
                    chapterTitle = "CH.4: SYNDICATE SABOTAGE",
                    questTitle = "War-Rig Overhaul",
                    objectiveText = "Raise your Robot Power Rating to at least 420.",
                    questType = StoryQuestType.ReachPowerRating,
                    targetId = "",
                    targetCount = 420,
                    rewardScrap = 520,
                    rewardShards = 26,
                    rewardXp = 200,
                    rewardPartOrSkeletonId = "torso_furnace",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "The Iron Warlords pack serious tonnage. Weld stronger parts and tune your chassis to 420+ Power Rating.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "420+ PWR! Now strap this pressurized Furnace Boiler torso on — you're built like a siege locomotive.")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_12_iron_masters",
                    chapterIndex = 4,
                    chapterTitle = "CH.4: SYNDICATE SABOTAGE",
                    questTitle = "Shatter the Foundry",
                    objectiveText = "Win the 'Iron Foundry Masters' Championship.",
                    questType = StoryQuestType.WinTournament,
                    targetId = "tourn_foundry_masters",
                    targetCount = 1,
                    rewardScrap = 820,
                    rewardShards = 40,
                    rewardXp = 260,
                    rewardPartOrSkeletonId = "skel_dreadnought",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Every Syndicate champion trains in the Foundry Masters. Break their bracket and nothing stands between us and the Citadel!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "YOU TOOK THE FOUNDRY CROWN! Behold the colossal Dreadnought skeleton frame — forged from fallen bosses!")
                    }
                },

                // ==============================================================
                // CHAPTER 5: FALL OF THE CITADEL
                // ==============================================================
                new StoryQuestDef
                {
                    id = "sq_13_krom_challenge",
                    chapterIndex = 5,
                    chapterTitle = "CH.5: FALL OF THE CITADEL",
                    questTitle = "Before the Warlord",
                    objectiveText = "Confront Warlord Krom at the Citadel Thunderdome gate.",
                    questType = StoryQuestType.TalkToNPC,
                    targetId = "npc_krom",
                    targetCount = 1,
                    rewardScrap = 600,
                    rewardShards = 28,
                    rewardXp = 220,
                    rewardPartOrSkeletonId = "core_fusion",
                    introLines = new[]
                    {
                        new StoryDialogueLine("WARLORD KROM", "npc_krom.png", "You dare limp up to the Citadel gates, rust-rat? Step beneath the Thunderdome chains and speak to your doom!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("WARLORD KROM", "npc_krom.png", "Hmph. At least you bring iron! Have Vex wire this Fusion Stack — I want you at full steam when I flatten you.")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_14_pilot_vet",
                    chapterIndex = 5,
                    chapterTitle = "CH.5: FALL OF THE CITADEL",
                    questTitle = "Wasteland Legend",
                    objectiveText = "Reach Pilot Rank Level 4 through combat XP & contracts.",
                    questType = StoryQuestType.ReachPilotLevel,
                    targetId = "",
                    targetCount = 4,
                    rewardScrap = 750,
                    rewardShards = 35,
                    rewardXp = 250,
                    rewardPartOrSkeletonId = "head_overlord",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Before facing Krom's grand finale, sharpen your pilot instincts to Level 4. Every punch, counter, and bracket win counts.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Pilot Rank 4 achieved! Bolt on this Dreadnought Overlord helm and storm the Thunderdome!")
                    }
                },
                new StoryQuestDef
                {
                    id = "sq_15_thunderdome",
                    chapterIndex = 5,
                    chapterTitle = "CH.5: FALL OF THE CITADEL",
                    questTitle = "Two Bots Enter, One Rolls Out",
                    objectiveText = "Win the 'Citadel Thunderdome Finals' Championship.",
                    questType = StoryQuestType.WinTournament,
                    targetId = "tourn_citadel_finals",
                    targetCount = 1,
                    rewardScrap = 1500,
                    rewardShards = 75,
                    rewardXp = 500,
                    rewardPartOrSkeletonId = "skel_apex_sovereign",
                    introLines = new[]
                    {
                        new StoryDialogueLine("WARLORD KROM", "npc_krom.png", "EIGHT WARLORDS. ONE THUNDERDOME. SHOW ME WHAT YOUR WASTELAND IRON CAN ENDURE!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "YOU DID IT! The Citadel belongs to the free scavengers! Take the Supreme Apex Sovereign Frame — the Endless Pit awaits true immortals!")
                    }
                }
            };

            return cached;
        }
    }
}
