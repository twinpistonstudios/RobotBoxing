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
        ApexCorp = 5,
        NomadAero = 6,
        SyndicateBlack = 7
    }

    public enum RobotSeries
    {
        SeriA = 0,
        SeriB = 1,
        BlackMarket = 2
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
        Special2 = 6,
        PartSignature = 7
    }

    public enum HitDirection
    {
        Center = 0,
        FromLeft = 1,
        FromRight = 2,
        Uppercut = 3,
        HookPull = 4
    }

    public enum SkillBranch
    {
        Demolition = 0,
        IronDefense = 1,
        ScrapFu = 2
    }

    public enum SignatureEffectKind
    {
        HookPull = 0,
        GuardShatter = 1,
        SteamOverclock = 2,
        BurnCross = 3,
        HyperArmorRam = 4,
        ChainHaymaker = 5,
        SidestepFlurry = 6,
        ThermalBlast = 7,
        IronHeadbutt = 8,
        AirCannon = 9,
        RisingCut = 10,
        LeapHook = 11,
        FortressShield = 12,
        BucklerParryBash = 13,
        ApexBarrage = 14,
        ScorpionTailLash = 15,
        WindbreakerSlash = 16,
        TurboOverboost = 17,
        WhipSnare = 18,
        BladeCyclone = 19,
        AeroDiveKick = 20,
        OpticalSnipe = 21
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

    public enum ArenaTheme
    {
        RustpitCage = 0,
        GasworksRefinery = 1,
        RedCanyonConvoy = 2,
        CitadelThunderdome = 3,
        SolarSaltFlats = 4,
        SunkenSubwayPit = 5,
        UndergroundBloodRing = 6
    }

    public enum UndergroundMutator
    {
        None = 0,
        HighVoltageRing = 1,
        NoGuardBrawl = 2,
        TurboAgility = 3,
        DoubleStakes = 4,
        IronEndurance = 5
    }

    public enum WeightClass
    {
        Light = 0,
        Medium = 1,
        Heavy = 2
    }

    public enum StoryQuestType
    {
        TalkToNPC = 0,
        LootCrates = 1,
        WinTournament = 2,
        UpgradePart = 3,
        ScoreCounters = 4,
        ReachPilotLevel = 5,
        ReachPowerRating = 6
    }

    public enum ArmorZone
    {
        Head = 0,
        Torso = 1,
        Arms = 2
    }

    public enum KineticMotionType
    {
        Spin = 0,
        HingeFlutter = 1,
        PistonPump = 2,
        CoilCompress = 3
    }

    public enum KineticReactTrigger
    {
        Always = 0,
        CombatExertion = 1,
        LeftPunch = 2,
        RightPunch = 3,
        GuardBrace = 4,
        LegLoad = 5
    }
}
