namespace IronKnuckle.Data
{
    public enum PartSlot
    {
        Head = 0,
        Torso = 1,
        LeftArm = 2,
        RightArm = 3,
        Legs = 4,
        Core = 5
    }

    public enum PartRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3
    }

    public enum RobotBrand
    {
        Scrapworks = 0,
        VoltTech = 1,
        TitanForge = 2,
        MantisLabs = 3,
        PyroCore = 4,
        ApexCorp = 5
    }

    public enum SurfaceFinish
    {
        PaintedMatte = 0,
        BrushedChrome = 1,
        CarbonFiber = 2,
        HazardIndustrial = 3,
        NeonCircuit = 4,
        BattleScarred = 5,
        HexStealth = 6,
        DamascusShogun = 7,
        MagmaCracked = 8,
        ChampCarbonGold = 9
    }

    public enum PunchType
    {
        LeftJab = 0,
        RightCross = 1,
        LeftHook = 2,
        RightHook = 3,
        Uppercut = 4,
        Special1 = 5,
        Special2 = 6
    }

    public enum FighterState
    {
        Idle = 0,
        Windup = 1,
        StrikeActive = 2,
        Recovery = 3,
        Guarding = 4,
        SlipLeft = 5,
        SlipRight = 6,
        HitStun = 7,
        GuardBroken = 8,
        Stunned = 9,
        KnockedDown = 10,
        KO = 11,
        Victory = 12
    }

    public enum AIStyle
    {
        Swarmer = 0,
        OutBoxer = 1,
        Slugger = 2,
        CounterPuncher = 3
    }

    public enum VisorExpression
    {
        Neutral = 0,
        Angry = 1,
        Hit = 2,
        Stunned = 3,
        KO = 4,
        Victory = 5
    }

    /// <summary>Fight venues. Each one is its own scene (see ArenaCatalog).</summary>
    public enum ArenaType
    {
        SteelDome = 0,   // championship stadium
        RustBarn = 1,    // wooden rodeo barn, crowd at the fence
        ScrapPit = 2     // underground cage in a scrapyard warehouse
    }

    public static class ArenaCatalog
    {
        public const int Count = 3;

        public static string SceneName(ArenaType a)
        {
            switch (a)
            {
                case ArenaType.RustBarn: return "Arena_Barn";
                case ArenaType.ScrapPit: return "Arena_Pit";
                default: return "Arena";
            }
        }

        public static string DisplayName(ArenaType a)
        {
            switch (a)
            {
                case ArenaType.RustBarn: return "RUST BARN";
                case ArenaType.ScrapPit: return "SCRAP PIT";
                default: return "STEEL DOME";
            }
        }

        public static string Description(ArenaType a)
        {
            switch (a)
            {
                case ArenaType.RustBarn: return "Country rodeo barn. Log fence ring, hay on the dirt, neon over the bar and a rowdy crowd at the rails.";
                case ArenaType.ScrapPit: return "Illegal underground cage fight in a scrapyard warehouse. Chain-link, steam and fans hanging off the catwalks.";
                default: return "The championship stadium. Thousands in the stands, a hanging video cube and broadcast lights.";
            }
        }

        /// <summary>Career venues climb from the street to the big show.</summary>
        public static ArenaType ForLeague(int leagueIndex)
        {
            if (leagueIndex <= 0) return ArenaType.ScrapPit;
            if (leagueIndex == 1) return ArenaType.RustBarn;
            return ArenaType.SteelDome;
        }
    }
}
