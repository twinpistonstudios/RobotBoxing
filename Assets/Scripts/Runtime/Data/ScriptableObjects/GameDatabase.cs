using System.Collections.Generic;
using UnityEngine;

namespace IronKnuckle.Data
{
    [CreateAssetMenu(menuName = "IronKnuckle/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public List<RobotSkeletonData> skeletons = new List<RobotSkeletonData>();
        public List<RobotPartData> parts = new List<RobotPartData>();
        public List<RobotPresetData> presets = new List<RobotPresetData>();
        public List<CombatAbilityData> abilities = new List<CombatAbilityData>();
        public List<ColorSchemeData> colorSchemes = new List<ColorSchemeData>();
        public List<OpponentData> opponents = new List<OpponentData>();
        public List<TournamentData> tournaments = new List<TournamentData>();

        [Header("Shared Robot Meshes & Materials")]
        public Mesh visorScreenMesh;
        public Mesh pelvisMesh;
        public Mesh shoulderPadMesh;
        public Mesh upperArmMesh;
        public Material robotBaseMaterial;
        public Material gunmetalBaseMaterial;
        public Material emissiveBaseMaterial;
        public Material trimBaseMaterial;
        public Material visorBaseMaterial;

        [Header("Surface Finishes, Normal & Mask Maps")]
        public Texture2D armorNormalMap;
        public Texture2D[] surfaceFinishTextures = new Texture2D[10];
        public Texture2D[] surfaceFinishNormalMaps = new Texture2D[10];
        public Texture2D[] surfaceFinishMaskMaps = new Texture2D[10];

        public static readonly string[] LeagueNames =
        {
            "Rustpit Scrap Cage",
            "Gasworks Oil Refinery",
            "Red Canyon Convoy",
            "Citadel Thunderdome"
        };

        public static string GetArenaDisplayName(ArenaTheme theme)
        {
            switch (theme)
            {
                case ArenaTheme.RustpitCage: return "RUSTPIT SCRAP CAGE";
                case ArenaTheme.GasworksRefinery: return "GASWORKS REFINERY";
                case ArenaTheme.RedCanyonConvoy: return "RED CANYON CONVOY";
                case ArenaTheme.CitadelThunderdome: return "CITADEL THUNDERDOME";
                case ArenaTheme.SolarSaltFlats: return "SOLAR SALT FLATS";
                case ArenaTheme.SunkenSubwayPit: return "SUNKEN SUBWAY PIT";
                case ArenaTheme.UndergroundBloodRing: return "UNDERGROUND BLOOD RING";
                default: return theme.ToString().ToUpperInvariant();
            }
        }

        public static string GetMutatorDisplayName(UndergroundMutator mutator)
        {
            switch (mutator)
            {
                case UndergroundMutator.HighVoltageRing: return "HIGH-VOLTAGE WALLS (1.5x CAGE DMG)";
                case UndergroundMutator.NoGuardBrawl: return "NO-GUARD BRAWL (FRAGILE BLOCKS)";
                case UndergroundMutator.TurboAgility: return "TURBO AGILITY (+22% SPD & STAM)";
                case UndergroundMutator.DoubleStakes: return "DOUBLE STAKES (2x SCRAP PAYOUT)";
                case UndergroundMutator.IronEndurance: return "IRON ENDURANCE (+25% MAX HP)";
                default: return "STANDARD RULES";
            }
        }

        public static readonly string[] FinishNames =
        {
            "Painted Matte",
            "Brushed Chrome",
            "Carbon Fiber",
            "Hazard Industrial",
            "Neon Circuit",
            "Battle-Scarred Steel",
            "Hex Stealth",
            "Damascus Shogun",
            "Magma Cracked",
            "Champion Gold-Quilt"
        };

        public static readonly int[] FinishCosts = { 0, 140, 200, 180, 280, 240, 310, 340, 420, 560 };

        public static string GetBrandDisplayName(RobotBrand brand)
        {
            switch (brand)
            {
                case RobotBrand.Scrapworks: return "SCRAPWORKS";
                case RobotBrand.VoltTech: return "VOLT-TECH";
                case RobotBrand.TitanForge: return "TITANFORGE";
                case RobotBrand.MantisLabs: return "MANTIS LABS";
                case RobotBrand.PyroCore: return "PYROCORE";
                case RobotBrand.ApexCorp: return "APEX CORP";
                case RobotBrand.NomadAero: return "NOMAD AERO";
                case RobotBrand.SyndicateBlack: return "BLACK SYNDICATE";
                default: return brand.ToString().ToUpperInvariant();
            }
        }

        public static string GetBrandSetSummary(RobotBrand brand, int count)
        {
            string bonus;
            switch (brand)
            {
                case RobotBrand.Scrapworks: bonus = "+25 HP / +5 DEF (3pc)  |  +60 HP / +12 DEF (6pc)"; break;
                case RobotBrand.VoltTech: bonus = "+10 SPD / +12 OD (3pc)  |  +22 SPD / +26 OD (6pc)"; break;
                case RobotBrand.TitanForge: bonus = "+14 ATK / +10 DEF (3pc)  |  +32 ATK / +24 DEF (6pc)"; break;
                case RobotBrand.MantisLabs: bonus = "+12 SPD / +6% CRIT (3pc)  |  +24 SPD / +14% CRIT (6pc)"; break;
                case RobotBrand.PyroCore: bonus = "+18 ATK / +20 STM (3pc)  |  +40 ATK / +45 STM (6pc)"; break;
                case RobotBrand.ApexCorp: bonus = "+40 HP / +18 ATK (3pc)  |  +90 HP / +40 ATK / +15 SPD (6pc)"; break;
                case RobotBrand.NomadAero: bonus = "+14 SPD / +18 STM (3pc)  |  +28 SPD / +38 STM / +10% CRIT (6pc)"; break;
                case RobotBrand.SyndicateBlack: bonus = "+16 ATK / +6% CRIT (3pc)  |  +38 ATK / +15% CRIT / +24 OD (6pc)"; break;
                default: bonus = ""; break;
            }
            return $"{GetBrandDisplayName(brand)} ({count}/6): {bonus}";
        }

        public Texture2D GetFinishTexture(int index)
        {
            if (surfaceFinishTextures == null || surfaceFinishTextures.Length == 0) return null;
            int idx = Mathf.Clamp(index, 0, surfaceFinishTextures.Length - 1);
            return surfaceFinishTextures[idx];
        }

        public Texture2D GetFinishNormalMap(int index)
        {
            if (surfaceFinishNormalMaps == null || surfaceFinishNormalMaps.Length == 0) return armorNormalMap;
            int idx = Mathf.Clamp(index, 0, surfaceFinishNormalMaps.Length - 1);
            return surfaceFinishNormalMaps[idx] != null ? surfaceFinishNormalMaps[idx] : armorNormalMap;
        }

        public Texture2D GetFinishMaskMap(int index)
        {
            if (surfaceFinishMaskMaps == null || surfaceFinishMaskMaps.Length == 0) return null;
            int idx = Mathf.Clamp(index, 0, surfaceFinishMaskMaps.Length - 1);
            return surfaceFinishMaskMaps[idx];
        }

        public RobotSkeletonData GetSkeleton(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < skeletons.Count; i++)
                {
                    if (skeletons[i] != null && skeletons[i].id == id) return skeletons[i];
                }
            }
            return skeletons.Count > 0 ? skeletons[0] : null;
        }

        public RobotPartData GetPart(string id)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] != null && parts[i].id == id) return parts[i];
            }
            return null;
        }

        public List<RobotPartData> GetPartsBySlot(PartSlot slot)
        {
            var list = new List<RobotPartData>();
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] != null && parts[i].slot == slot) list.Add(parts[i]);
            }
            return list;
        }

        public List<RobotPartData> GetBlackMarketParts()
        {
            var list = new List<RobotPartData>();
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] != null && (parts[i].isBlackMarket || parts[i].series == RobotSeries.BlackMarket))
                    list.Add(parts[i]);
            }
            return list;
        }

        public RobotPresetData GetPreset(string id)
        {
            for (int i = 0; i < presets.Count; i++)
            {
                if (presets[i] != null && presets[i].id == id) return presets[i];
            }
            return null;
        }

        public CombatAbilityData GetAbility(string id)
        {
            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] != null && abilities[i].id == id) return abilities[i];
            }
            return null;
        }

        public ColorSchemeData GetColorScheme(string id)
        {
            for (int i = 0; i < colorSchemes.Count; i++)
            {
                if (colorSchemes[i] != null && colorSchemes[i].id == id) return colorSchemes[i];
            }
            return colorSchemes.Count > 0 ? colorSchemes[0] : null;
        }

        public TournamentData GetTournament(string id)
        {
            if (tournaments == null) return null;
            for (int i = 0; i < tournaments.Count; i++)
            {
                if (tournaments[i] != null && tournaments[i].id == id) return tournaments[i];
            }
            return null;
        }

        public OpponentData GetOpponent(string id)
        {
            for (int i = 0; i < opponents.Count; i++)
            {
                if (opponents[i] != null && opponents[i].id == id) return opponents[i];
            }
            return null;
        }

        public List<OpponentData> GetOpponentsInLeague(int leagueIndex)
        {
            var list = new List<OpponentData>();
            for (int i = 0; i < opponents.Count; i++)
            {
                if (opponents[i] != null && !opponents[i].isUnderground && opponents[i].leagueIndex == leagueIndex)
                    list.Add(opponents[i]);
            }
            list.Sort((a, b) => a.matchIndex.CompareTo(b.matchIndex));
            return list;
        }

        public List<OpponentData> GetUndergroundOpponents()
        {
            var list = new List<OpponentData>();
            for (int i = 0; i < opponents.Count; i++)
            {
                if (opponents[i] != null && opponents[i].isUnderground)
                    list.Add(opponents[i]);
            }
            list.Sort((a, b) => a.matchIndex.CompareTo(b.matchIndex));
            return list;
        }
    }
}
