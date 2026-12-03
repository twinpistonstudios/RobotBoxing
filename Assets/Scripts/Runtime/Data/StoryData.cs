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
                    rewardPartOrSkeletonId = "head_a08",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "The Iron Syndicate torched our convoy last night and stole half our hydraulic rigs."),
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "You've got a rusted Seri A-01 Wasteland chassis and two heavy fists. Come find me at the Scrap Forge out in the Wasteland.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Good, your servos are still humming! Bolt this riveted A-08 combat helmet onto your frame and sweep the yard for scrap.")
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
                    rewardPartOrSkeletonId = "larm_a06",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Raiders dropped iron crates around the canyon perimeter. Grab at least two before the rust storms bury 'em.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Solid haul! Look what was buried under the oil drums — a genuine Hurdaci A-06 heavy left gauntlet!")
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
                    rewardPartOrSkeletonId = "skel_a02",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Step into the Rustpit Cage and flatten Crankjaw's rookie bracket. Take the belt and they'll have to notice us.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "THE RUSTPIT ROARS YOUR NAME! Take this welded Ironbrawl Mk-IV A-02 skeleton frame — next stop is the Gasworks.")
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
                    rewardPartOrSkeletonId = "core_a09",
                    introLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "So Vex's shiny pet thinks it can box? Come sniff the fumes over at the Gasworks Refinery, scrapheap!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "Haha! You don't flinch! Bolt on my spare A-09 Twin-Compressor Pack — you'll need the lung power for the Refinery Pit.")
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
                    rewardPartOrSkeletonId = "torso_a12",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Factory chrome snaps under Refinery brawlers. Head to the Scrap Forge and weld upgrades onto two parts.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Now she purrs like a war rig! Here's a ribbed Oil-Drum A-12 torso welded straight off a road tanker.")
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
                    rewardPartOrSkeletonId = "rarm_a06",
                    introLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "Eight cylinders, boiling grease, zero mercy. Win my Gasworks Brawl and the Syndicate War-Rigs will start sweating.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "You cracked steel hulls open all night! Keep the Forged Tow-Hook A-06 right arm — you earned the iron bite.")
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
                    rewardPartOrSkeletonId = "legs_a11",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Warlord Krom's convoy is rolling through Red Canyon. Meet me by the canyon gate if you want a shot at his lieutenants.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Good timing. Mount these Coil-Suspension A-11 legs onto your frame — you'll need hydraulic shock absorption in the canyon dust.")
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
                    rewardPartOrSkeletonId = "head_a13",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Heavy bruisers telegraph wide. Use your Dash or Slip right through their hooks and punish with clean Counters.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Textbook reflexes! Wear this Slatted Face-Cage A-13 helm — strikes fear into convoy bullies.")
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
                    rewardPartOrSkeletonId = "skel_a07",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "An 8-fighter gauntlet on red canyon stone. Three rounds of knockout madness. Tear through the whole bracket!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Eight contenders smashed into scrap! Vex pulled a Desert Radiator A-07 skeleton frame straight from their lead war-rig!")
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
                    rewardPartOrSkeletonId = "torso_a07",
                    introLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "Krom stashed war crates behind every wreck in the sector. Clean out five crates before his scavengers retrieve 'em!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("CRANKJAW", "npc_crankjaw.png", "We hit the motherlode! Look at the heavy grille on this Desert Radiator A-07 torso — shrugs off punches all night!")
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
                    rewardPartOrSkeletonId = "rarm_a14",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "The Iron Warlords pack serious tonnage. Weld stronger parts and tune your chassis to 420+ Power Rating.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "420+ PWR! Now bolt this hydraulic Jack-Fist A-14 right gauntlet on — crushes steel guard plates flat.")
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
                    rewardPartOrSkeletonId = "head_a10",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "Every Syndicate champion trains in the Foundry Masters. Break their bracket and nothing stands between us and the Citadel!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "YOU TOOK THE FOUNDRY CROWN! Take this hardened Chisel-Jaw A-10 head — forged from fallen champions!")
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
                    rewardPartOrSkeletonId = "skel_a14",
                    introLines = new[]
                    {
                        new StoryDialogueLine("WARLORD KROM", "npc_krom.png", "You dare limp up to the Citadel gates, rust-rat? Step beneath the Thunderdome chains and speak to your doom!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("WARLORD KROM", "npc_krom.png", "Hmph. At least you bring iron! Have Vex mount this Jack-Fist A-14 heavy frame — I want you at full pressure when I flatten you.")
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
                    rewardPartOrSkeletonId = "larm_a14",
                    introLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Before facing Krom's grand finale, sharpen your pilot instincts to Level 4. Every punch, counter, and bracket win counts.")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VALKYRIE SIX", "npc_valkyrie.png", "Pilot Rank 4 achieved! Complete the pair with this Jack-Fist A-14 left gauntlet and storm the Thunderdome!")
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
                    rewardPartOrSkeletonId = "skel_a15",
                    introLines = new[]
                    {
                        new StoryDialogueLine("WARLORD KROM", "npc_krom.png", "EIGHT WARLORDS. ONE THUNDERDOME. SHOW ME WHAT YOUR WASTELAND IRON CAN ENDURE!")
                    },
                    completeLines = new[]
                    {
                        new StoryDialogueLine("VEX 'SPANNER'", "npc_vex.png", "YOU DID IT! The Citadel belongs to the free scavengers! Take the Supreme Sandstorm-Eye A-15 Frame — the Endless Pit awaits true immortals!")
                    }
                }
            };

            return cached;
        }
    }
}
