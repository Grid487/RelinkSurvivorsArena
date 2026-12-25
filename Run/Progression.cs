namespace ChaosSurvivors;

internal sealed class RunRandom
{
    private uint _state;

    public RunRandom(int seed) => _state = seed == 0 ? 0x6d2b79f5u : unchecked((uint)seed);

    public int Next(int maxExclusive)
    {
        _state ^= _state << 13;
        _state ^= _state >> 17;
        _state ^= _state << 5;
        return (int)((ulong)_state * (uint)maxExclusive >> 32);
    }
}

internal enum UpgradeId
{
    // Auto-cast attack spells (up to 6 slots per run)
    Lapide,
    SwordBarrage,
    Whirlwind,
    AbyssalChain,
    FlamePillar,
    EarthShatter,
    Skyfall,
    PhantomFlurry,
    PrimalCall,
    WorldSphere,
    GatekeeperSpin,
    EventHorizon,
    PrismFracture,
    Stormcaller,
    ResonanceRing,
    ProtoBahamut,

    // Passives (up to 6 slots per run)
    Might,
    Haste,
    Area,
    Amount,
    Magnetism,
    Fortune,
    Armor,
    Vitality,
    Skybound,
    ArcaneArts,
    PrimalResonance,
    SpellEcho,
    MartialForce
}

internal readonly record struct TreasureBoxResult(
    int RollCount,
    string[] Evolutions,
    string[] InstantUpgrades,
    int BonusGold,
    bool OpenedChoice,
    int RerollsAdded = 0,
    int GreenPotionsRolled = 0,
    int GreenPotionsAdded = 0,
    int GreenPotionsOverflow = 0,
    int VisualShellTier = 0,
    bool IsFakeout = false);

internal sealed class Progression
{
    public const int SpellCount = (int)UpgradeId.Might;
    public const int PassiveCount = (int)UpgradeId.MartialForce + 1 - SpellCount;
    public const int NormalAttackBonusPerRank = 130;
    public const float SbaDamageBonusPerRank = 200f;
    public const float SkillDamageBonusPerRank = 55f;
    public const float SkillCapBonusPerRank = 40f;
    public const float SummonDamageBonusPerRank = 340f;
    public const int MaxAttackSlots = 6;
    public const int MaxPassiveSlots = 6;
    public const int SpellMaxRank = 5;
    public const int PassiveMaxRank = 5;
    public const int TranscendPrimalResonanceRank = PassiveMaxRank;
    public const int TranscendOtherEvolvedAttacks = 2;
    public const int TranscendBossesDefeated = 4;
    public const int DuplicatorMaxRank = 3;
    public const int GoldBountyBaseGold = 150;
    public const double OverchargeBaseChance = 0.10;
    public const double OverchargeSoftStep = 0.02;
    public const int OverchargeHardPity = 16;
    private const int MaxRerolls = 6;

    public static int MaxRank(UpgradeId id) => (int)id < SpellCount
        ? SpellMaxRank
        : (id == UpgradeId.Amount ? DuplicatorMaxRank : PassiveMaxRank);

    private static readonly UpgradeId[] Ids = Enum.GetValues<UpgradeId>();
    private static readonly UpgradeId[] Catalysts =
    [
        UpgradeId.Might,           // Lapide -> Tempest of Seven
        UpgradeId.Haste,           // Frost Burst (SwordBarrage) -> Glacial Volley
        UpgradeId.Area,            // Whirlwind -> Eye of the Storm
        UpgradeId.Amount,          // AbyssalChain -> Eclipse Singularity
        UpgradeId.Vitality,        // FlamePillar -> Solar Cataclysm
        UpgradeId.Armor,           // EarthShatter -> Tectonic Ruin
        UpgradeId.Skybound,        // Skyfall -> Bahamut's Judgment
        UpgradeId.ArcaneArts,      // PhantomFlurry -> Aetherial Tempest
        UpgradeId.PrimalResonance, // PrimalCall -> Astral Sovereign
        UpgradeId.SpellEcho,       // WorldSphere -> Arcarum Sphere
        UpgradeId.MartialForce,    // Gatekeeper Spin -> Storm-Mane Requiem
        UpgradeId.Magnetism,       // Event Horizon -> Singularity Collapse
        UpgradeId.Fortune,         // Prism Fracture -> Kaleidoscope Ruin
        UpgradeId.Haste,           // Stormcaller -> Tempest Judgment (shared with Frost Burst)
        UpgradeId.Area,            // Resonance Ring -> Overdrive Pulse (shared with Whirlwind)
        UpgradeId.PrimalResonance  // Proto Bahamut -> Transcendent Blue (shared with Primal Call)
    ];
    private static readonly string[] Evolutions =
    [
        "Tempest of Seven",
        "Glacial Volley",
        "Eye of the Storm",
        "Eclipse Singularity",
        "Solar Cataclysm",
        "Tectonic Ruin",
        "Bahamut's Judgment",
        "Aetherial Tempest",
        "Astral Sovereign",
        "Arcarum Sphere",
        "Storm-Mane Requiem",
        "Singularity Collapse",
        "Kaleidoscope Ruin",
        "Tempest Judgment",
        "Overdrive Pulse",
        "Transcendent Blue"
    ];

    private readonly RunRandom _random;
    private readonly RunRandom _rewardRng;
    private readonly RunRandom _overchargeRng;
    private readonly float[] _metaStats;
    private readonly int[] _ranks = new int[Ids.Length];
    private readonly bool[] _evolved = new bool[SpellCount];
    private ulong _runEvolvedMask;
    private OfferEntry[] _choices = [];
    private ChestPityState _chestPity;
    private int _chestsOpened;
    private int _tripleChestsOpened;
    private int _megaChestsOpened;
    private int _goldRemainder;
    private int _experienceRemainder;
    private uint _potionRollSeq;
    private int _overchargeDry;

    public Progression(RunRandom random, MetaProfile meta, ChestPityState initialPity = default, int rewardSeed = 0x51F7D23D)
    {
        _random = random;
        _metaStats = MetaCatalog.Totals(meta);
        _ranks[(int)UpgradeId.Lapide] = 1;
        Rerolls = Math.Min(MaxRerolls, 1 + (int)Meta(MetaStat.StartingRerolls));
        _chestPity = initialPity;
        _rewardRng = new RunRandom(rewardSeed);
        // Derived stream keeps draft foil Overcharge parity independent of chest rolls on _rewardRng.
        _overchargeRng = new RunRandom(unchecked(rewardSeed ^ 0x5A17C0DE));
    }

    public ChestPityState ChestPity => _chestPity;
    public int ChestsOpened => _chestsOpened;
    public int TripleChestsOpened => _tripleChestsOpened;
    public int MegaChestsOpened => _megaChestsOpened;
    internal RolanState? Rolan { get; set; }
    internal Func<UpgradeId, bool>? IsUpgradeUnlocked { get; set; }
    internal int CurrentTick { get; set; }
    internal int ActivePartyCount { get; set; } = 1;
    public RewardOddsSnapshot GetRewardOddsSnapshot() => RewardOdds.Snapshot(Luck, _chestPity, Rolan?.IsEx(UpgradeId.Fortune) == true);

    public int Level { get; private set; } = 1;
    public int Experience { get; private set; }
    // Quadratic XP curve with gentle early-level easing (-18% at Lv.1 tapering to 0% by Lv.32)
    // so fresh accounts with locked pools reach early evolutions consistently without inflating endgame levels.
    public int NextLevelExperience
    {
        get
        {
            double raw = 20.0 + 16.0 * (Level - 1) + Level * Level * 1.55;
            double earlyDiscount = 0.18 * Math.Clamp((32 - Level) / 31.0, 0.0, 1.0);
            return (int)Math.Clamp(Math.Round(raw * (1.0 - earlyDiscount)), 10.0, 25_000.0);
        }
    }
    public int Rerolls { get; private set; }
    public bool CanReroll => Rerolls > 0 && _choices.Length > 0 && CollectEligible(stackalloc OfferEntry[Ids.Length]) > 3;
    public int PendingChoices { get; private set; }
    public long LastGoldAward { get; private set; }
    public int OverchargeDry => _overchargeDry;
    public UpgradeCard[] Cards { get; private set; } = [];

    public int OwnedAttackCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < SpellCount; i++)
                if (_ranks[i] > 0) count++;
            return count;
        }
    }

    /// <summary>Counts evolved attack spells eligible as Union fusion fodder (excludes Proto Bahamut itself).</summary>
    public int EvolvedAttackCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < SpellCount; i++)
                if (i != (int)UpgradeId.ProtoBahamut && _evolved[i]) count++;
            return count;
        }
    }

    private string UnionFodderPreview()
    {
        int found = 0;
        string first = "", second = "";
        for (int i = 0; i < SpellCount; i++)
        {
            if (i == (int)UpgradeId.ProtoBahamut || !_evolved[i]) continue;
            if (found == 0) first = Evolutions[i];
            else { second = Evolutions[i]; break; }
            found++;
        }
        return string.IsNullOrEmpty(second) ? "Requires 2 evolved attacks" : $"Fuses {first} + {second}";
    }

    public int OwnedPassiveCount
    {
        get
        {
            int count = 0;
            for (int i = SpellCount; i < Ids.Length; i++)
                if (_ranks[i] > 0) count++;
            return count;
        }
    }

    /// <summary>Total Legacy Shop bonus on one stat channel (see <see cref="MetaStat"/> for units).</summary>
    public float Meta(MetaStat stat) => _metaStats[(int)stat];
    private int MetaPercent(MetaStat stat) => (int)MathF.Round(Meta(stat));

    private int EffectivePassiveRank(UpgradeId id) => Rank(id) + (Rolan?.IsEx(id) == true ? 1 : 0);
    private RolanSubstatTotals Substats => Rolan?.ComputeSubstatTotals(this) ?? default;

    public float PickupRadius => 3.5f + 0.9f * Rank(UpgradeId.Magnetism) + (Rolan?.IsEx(UpgradeId.Magnetism) == true ? 1.2f : 0f) + Meta(MetaStat.PickupRadius);
    public float Might => 1f + ComputePartyStats().MightBonus;
    public const float BaseArenaDamageCapBonus = 50f;
    public float DamageCapScale => 1f + ComputePartyStats().DamageCapBonus / 100f;
    public float Cooldown
    {
        get
        {
            var subs = Substats;
            float harvestHaste = Rolan?.HarvestHasteBonusPctAt(CurrentTick) ?? 0f;
            float rawCdrPct = 5f * EffectivePassiveRank(UpgradeId.Haste) + Meta(MetaStat.CooldownReduction) * 100f + subs.CooldownReductionPct + harvestHaste;
            return Math.Max(0.40f, 1f - Math.Min(60f, rawCdrPct) / 100f);
        }
    }
    public float AreaScale => 1f + 0.15f * EffectivePassiveRank(UpgradeId.Area) + Meta(MetaStat.Area) + Substats.AreaBonus;
    public int BonusAmount => EffectivePassiveRank(UpgradeId.Amount) + (int)Meta(MetaStat.Amount);
    public float Luck => 1f + 0.15f * Rank(UpgradeId.Fortune) + (Rolan?.IsEx(UpgradeId.Fortune) == true ? 0.20f : 0f) + Meta(MetaStat.Luck);
    public float SbaDamageBonus => SbaDamageBonusPerRank * EffectivePassiveRank(UpgradeId.Skybound) + Meta(MetaStat.SbaDamage) + Substats.SbaDamageBonus;
    public float SkillDamageBonus => SkillDamageBonusPerRank * EffectivePassiveRank(UpgradeId.ArcaneArts) + Meta(MetaStat.SkillDamage) + Substats.SkillDamageBonus;
    public float SkillCapBonus => SkillCapBonusPerRank * EffectivePassiveRank(UpgradeId.ArcaneArts) + Meta(MetaStat.SkillCap);
    public float SummonDamageBonus => Math.Min(CritOverflow.MaxSummonBonusPercent, SummonDamageBonusPerRank * EffectivePassiveRank(UpgradeId.PrimalResonance) + Meta(MetaStat.SummonDamage) + Substats.SummonDamageBonus);
    public float RawMulticastChance => Math.Max(0f, 0.10f * EffectivePassiveRank(UpgradeId.SpellEcho) + Meta(MetaStat.MulticastChance) / 100f);
    public float MulticastChance => Math.Clamp(RawMulticastChance, 0f, 1f);
    public float ThirdEchoChance => Rolan?.IsEx(UpgradeId.SpellEcho) == true && RawMulticastChance > 1f
        ? Math.Clamp(RawMulticastChance - 1f, 0f, 1f)
        : 0f;

    public int Rank(UpgradeId id) => _ranks[(int)id];
    public bool Evolved(UpgradeId id) => (int)id < SpellCount && _evolved[(int)id];

    /// <summary>Bosses defeated in this run (or sandbox); gates Transcendent Blue.</summary>
    public int BossesDefeated { get; set; }

    /// <summary>Distinct Attack spells evolved at any point this run, including ones later fused into Proto Bahamut.</summary>
    public int RunEvolutionCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < SpellCount; i++)
                if ((_runEvolvedMask & (1UL << i)) != 0) count++;
            return count;
        }
    }

    public bool CanEvolve(int index)
    {
        if (index < 0 || index >= SpellCount || _evolved[index] || _ranks[index] < SpellMaxRank)
            return false;
        if (index != (int)UpgradeId.ProtoBahamut)
            return Rank(Catalysts[index]) >= 1;
        return Rank(UpgradeId.PrimalResonance) >= TranscendPrimalResonanceRank &&
               EvolvedAttackCount >= TranscendOtherEvolvedAttacks &&
               BossesDefeated >= TranscendBossesDefeated;
    }

    private string TranscendProgressText() =>
        $"Transcends: Resonance {Math.Min(Rank(UpgradeId.PrimalResonance), TranscendPrimalResonanceRank)}/{TranscendPrimalResonanceRank} · " +
        $"Evolved {Math.Min(EvolvedAttackCount, TranscendOtherEvolvedAttacks)}/{TranscendOtherEvolvedAttacks} · " +
        $"Bosses {Math.Min(BossesDefeated, TranscendBossesDefeated)}/{TranscendBossesDefeated}";

    private string TranscendFootnote() =>
        CanEvolve((int)UpgradeId.ProtoBahamut) ? "Ready to evolve into Transcendent Blue" : TranscendProgressText();

    internal void GrantFreePassiveRank(UpgradeId id)
    {
        int i = (int)id;
        if (i >= SpellCount && i < Ids.Length && _ranks[i] < MaxRank(id))
            _ranks[i]++;
    }

    public PartyPassiveStats ComputePartyStats()
    {
        var subs = Substats;
        float harvestMight = Rolan?.HarvestMightBonusAt(CurrentTick) ?? 0f;
        float harvestHastePct = Rolan?.HarvestHasteBonusPctAt(CurrentTick) ?? 0f;

        // Cooldown Reduction (hard cap 60%; overflow converts at 50% efficiency to Might, plus Haste EX overflow -> 2x SBA Gain)
        float rawCdrPct = 5f * EffectivePassiveRank(UpgradeId.Haste) + Meta(MetaStat.CooldownReduction) * 100f + subs.CooldownReductionPct + harvestHastePct;
        float spellCdrPct = Math.Clamp(rawCdrPct, 0f, 60f);
        float cdrOverflowPct = Math.Max(0f, rawCdrPct - 60f);
        float hasteExOverflowSba = Rolan?.IsEx(UpgradeId.Haste) == true ? Math.Min(5f, cdrOverflowPct) * 2f : 0f;
        float overflowMightFromCdr = cdrOverflowPct * 0.5f / 100f;

        // Summon DMG (hard cap CritOverflow.MaxSummonBonusPercent; overflow converts at 50% efficiency to Might)
        float rawSummon = SummonDamageBonusPerRank * EffectivePassiveRank(UpgradeId.PrimalResonance) + Meta(MetaStat.SummonDamage) + subs.SummonDamageBonus;
        float summonBonus = Math.Min(CritOverflow.MaxSummonBonusPercent, rawSummon);
        float overflowMightFromSummon = Math.Max(0f, rawSummon - CritOverflow.MaxSummonBonusPercent) * 0.5f / 100f;

        // Armor (80 DEF ceiling; overflow converts at 50% efficiency to Max HP %)
        float rawArmor = 5f * EffectivePassiveRank(UpgradeId.Armor) + Meta(MetaStat.Armor) + subs.ArmorBonus;
        float armorBonus = Math.Min(80f, rawArmor);
        float overflowMaxHpFromArmor = Math.Max(0f, rawArmor - 80f) * 0.5f / 100f;

        float aegisShieldedCap = Rolan?.AegisExShieldedCapBonus(ActivePartyCount) ?? 0f;

        return new(
            MightBonus: 0.20f * EffectivePassiveRank(UpgradeId.Might) + Meta(MetaStat.Attack) + subs.MightBonus + harvestMight + overflowMightFromCdr + overflowMightFromSummon,
            DamageCapBonus: BaseArenaDamageCapBonus + 100f * EffectivePassiveRank(UpgradeId.Might) + Meta(MetaStat.DamageCap) + subs.DamageCapBonus + aegisShieldedCap,
            MaxHpBonus: 0.12f * EffectivePassiveRank(UpgradeId.Armor) + 0.06f * EffectivePassiveRank(UpgradeId.Vitality) + Meta(MetaStat.MaxHp) + subs.MaxHpBonus + overflowMaxHpFromArmor,
            ArmorBonus: armorBonus,
            CritRateBonus: 8f * EffectivePassiveRank(UpgradeId.Vitality) + Meta(MetaStat.CritRate) + subs.CritRateBonus,
            CritDamageBonus: 15f * EffectivePassiveRank(UpgradeId.Vitality) + Meta(MetaStat.CritDamage) + subs.CritDamageBonus,
            RecoveryPerSecond: 0.002f * EffectivePassiveRank(UpgradeId.Vitality) + Meta(MetaStat.Regeneration) + subs.RecoveryPerSecond,
            AbilityCooldownReductionBonus: spellCdrPct,
            SbaGainBonus: spellCdrPct * 3f + hasteExOverflowSba,
            SbaDamageBonus: SbaDamageBonusPerRank * EffectivePassiveRank(UpgradeId.Skybound) + Meta(MetaStat.SbaDamage) + subs.SbaDamageBonus,
            SkillDamageBonus: SkillDamageBonusPerRank * EffectivePassiveRank(UpgradeId.ArcaneArts) + Meta(MetaStat.SkillDamage) + subs.SkillDamageBonus,
            SkillCapBonus: SkillCapBonusPerRank * EffectivePassiveRank(UpgradeId.ArcaneArts) + Meta(MetaStat.SkillCap),
            SummonDamageBonus: summonBonus,
            MulticastChanceBonus: MulticastChance * 100f,
            NormalAttackDamageBonus: NormalAttackBonusPerRank * EffectivePassiveRank(UpgradeId.MartialForce) + subs.NormalAttackDamageBonus);
    }

    public SlotSummary[] AttackSlotSummaries()
    {
        var list = new List<SlotSummary>(MaxAttackSlots);
        for (int i = 0; i < SpellCount; i++)
        {
            if (_ranks[i] <= 0) continue;
            var id = (UpgradeId)i;
            bool evolved = _evolved[i];
            string name = evolved ? Evolutions[i] : DisplayName(id);
            string desc = evolved ? EvolutionDescription(id) : BaseDescription(id);
            var stats = BuildCurrentSpellStats(id, _ranks[i], evolved);
            string footnote = evolved
                ? $"Catalyst: {DisplayName(Catalysts[i])}  ·  Evolved"
                : id == UpgradeId.ProtoBahamut
                    ? TranscendFootnote()
                    : _ranks[i] >= SpellMaxRank
                        ? (CanEvolve(i) ? $"Ready to evolve into {Evolutions[i]}" : $"Evolves into {Evolutions[i]} with {DisplayName(Catalysts[i])}")
                        : $"Catalyst: {DisplayName(Catalysts[i])}  >  {Evolutions[i]}";
            string? spellModBadge = null;
            RolanTier? spellModTier = null;
            string? spellModSummary = null;
            string? spellModTrigger = null;
            if (evolved && Rolan?.GetSpellMod(id) is { Kind: not RolanSpellModKind.None } sm)
            {
                var def = RolanCatalog.GetSpellMod(sm.Kind);
                spellModBadge = $"{def?.Name} {RolanCatalog.TierLabel(sm.Tier)}";
                spellModTier = sm.Tier;
                spellModTrigger = def?.TriggerLabel;
                spellModSummary = RolanCatalog.FormatSpellModSummary(sm, RolanCatalog.CastProcCoeff(id));
            }
            list.Add(new SlotSummary(name, _ranks[i], SpellMaxRank, evolved, IsAttack: true,
                Description: desc, Stats: stats, Footnote: footnote, SpellModBadge: spellModBadge,
                SpellModTier: spellModTier, SpellModSummary: spellModSummary, SpellModTrigger: spellModTrigger));
        }
        return list.ToArray();
    }

    public SlotSummary[] PassiveSlotSummaries()
    {
        var list = new List<SlotSummary>(MaxPassiveSlots);
        for (int i = SpellCount; i < Ids.Length; i++)
        {
            if (_ranks[i] <= 0) continue;
            var id = (UpgradeId)i;
            string desc = BaseDescription(id);
            var stats = BuildPassiveStats(id, _ranks[i], _ranks[i]);
            string? footnote = null;
            var evolvedSpells = new List<string>(2);
            for (int s = 0; s < SpellCount; s++)
            {
                if (Catalysts[s] == id)
                    evolvedSpells.Add($"{DisplayName((UpgradeId)s)} > {Evolutions[s]}");
            }
            if (evolvedSpells.Count > 0)
                footnote = $"Catalyst for {string.Join("  ·  ", evolvedSpells)}";
            bool isEx = Rolan?.IsEx(id) == true;
            string? exKeystoneName = null;
            string? exKeystoneDetail = null;
            string? exStatStep = null;
            if (isEx)
            {
                var exDef = RolanCatalog.GetKeystone(id);
                exKeystoneName = exDef.KeystoneName;
                exKeystoneDetail = exDef.Description;
                exStatStep = exDef.ExStatStep;
            }
            RolanSubstatRoll[]? substats = null;
            if (Rolan is not null)
            {
                var slots = Rolan.GetSubstats(i - SpellCount);
                if (slots.Any(s => s.Value > 0))
                    substats = slots;
            }
            list.Add(new SlotSummary(DisplayName(id), _ranks[i], MaxRank(id), Evolved: false, IsAttack: false,
                Description: desc, Stats: stats, Footnote: footnote, IsEx: isEx,
                ExKeystoneName: exKeystoneName, ExKeystoneDetail: exKeystoneDetail, ExStatStep: exStatStep,
                Substats: substats));
        }
        return list.ToArray();
    }

    private ShopEffectLine[] BuildCurrentSpellStats(UpgradeId id, int rank, bool evolved)
    {
        var cur = SpellScheduler.PreviewMetrics(id, rank, evolved, this);
        var lines = new List<ShopEffectLine>(5)
        {
            new("Power", $"{cur.AttackMultiplier:0.0}x ATK", $"{cur.AttackMultiplier:0.0}x ATK"),
            new("Damage Cap", FormatCompactNumber(cur.DamageCap), FormatCompactNumber(cur.DamageCap)),
            new("Cooldown", $"{cur.CooldownSeconds:0.0}s", $"{cur.CooldownSeconds:0.0}s"),
            new("Blast Radius", $"{cur.RadiusMeters:0.0}m", $"{cur.RadiusMeters:0.0}m"),
        };
        if (id == UpgradeId.AbyssalChain)
            lines.Add(new("Chain Chance", $"{cur.ChainFirstHopPercent:0}% (+{cur.ChainEscalationPercent:0}% per jump)", $"{cur.ChainFirstHopPercent:0}% (+{cur.ChainEscalationPercent:0}% per jump)"));
        else if (id == UpgradeId.PhantomFlurry)
            lines.Add(new("Winds", $"{cur.TargetCount} for {(evolved ? "4s" : "2.8s")}",
                $"{cur.TargetCount} for {(evolved ? "4s" : "2.8s")}"));
        else if (id == UpgradeId.WorldSphere)
            lines.Add(new("Spheres", $"{cur.TargetCount} for {(evolved ? "5.5s, freezes" : "4s")}",
                $"{cur.TargetCount} for {(evolved ? "5.5s, freezes" : "4s")}"));
        else if (id == UpgradeId.EventHorizon)
            lines.Add(new("Black Holes", $"{cur.TargetCount}{(evolved ? ", freezes" : "")}",
                $"{cur.TargetCount}{(evolved ? ", freezes" : "")}"));
        else if (id == UpgradeId.PrismFracture)
        {
            lines.Add(new("Strikes", $"{cur.TargetCount}",
                $"{cur.TargetCount}"));
            lines.Add(new("Extra Crit Rate", evolved ? "+50%" : "+25%", evolved ? "+50%" : "+25%"));
        }
        else if (id == UpgradeId.Stormcaller)
            lines.Add(new("Bolts", $"{cur.TargetCount}",
                $"{cur.TargetCount}"));
        else if (id == UpgradeId.ResonanceRing)
            lines.Add(new("Waves", evolved ? "3, fast" : "3",
                evolved ? "3, fast" : "3"));
        else if (id == UpgradeId.ProtoBahamut)
            lines.Add(new("Beam", evolved ? "9 hits + huge burst" : "9 hits + burst",
                evolved ? "9 hits + huge burst" : "9 hits + burst"));
        else if (id == UpgradeId.GatekeeperSpin)
        {
            lines.Add(new("Slashes", $"{cur.TargetCount}", $"{cur.TargetCount}"));
            if (evolved)
                lines.Add(new("Damage Taken", GatekeeperExposure.EffectText, GatekeeperExposure.EffectText));
        }
        else if (cur.TargetCount > 1 && cur.AppliesGlaciate)
            lines.Add(new("Strikes", $"{cur.TargetCount} · Glaciate 3s", $"{cur.TargetCount} · Glaciate 3s"));
        else if (cur.TargetCount > 1)
            lines.Add(new("Strikes", $"{cur.TargetCount}", $"{cur.TargetCount}"));
        else if (cur.AppliesGlaciate)
            lines.Add(new("Status", "Glaciate 3s", "Glaciate 3s"));
        return lines.ToArray();
    }

    public long GoldReward(int amount)
    {
        long scaled = (long)amount * (100 + 15 * Rank(UpgradeId.Fortune) + MetaPercent(MetaStat.GoldGain)) + _goldRemainder;
        _goldRemainder = (int)(scaled % 100);
        return scaled / 100;
    }

    public long GoldRewardScaled(int amount, double multiplier)
    {
        long scaled = (long)Math.Round(amount * (100 + 15 * Rank(UpgradeId.Fortune) + MetaPercent(MetaStat.GoldGain)) * multiplier) + _goldRemainder;
        _goldRemainder = (int)(scaled % 100);
        return scaled / 100;
    }

    public void AddExperience(int amount)
    {
        long scaled = (long)amount * (100 + 12 * Rank(UpgradeId.Magnetism) + 8 * Rank(UpgradeId.Fortune) +
            MetaPercent(MetaStat.ExperienceGain)) + _experienceRemainder;
        _experienceRemainder = (int)(scaled % 100);
        Experience += (int)Math.Min(scaled / 100, 1_000_000);
        while (Experience >= NextLevelExperience)
        {
            Experience -= NextLevelExperience;
            Level++;
            PendingChoices++;
        }
    }

    public string FormatStatsSummary()
    {
        var party = ComputePartyStats();
        int mightPct = (int)MathF.Round((Might - 1f) * 100f);
        int cdrPct = (int)MathF.Round((1f - Cooldown) * 100f);
        int sbaPct = (int)MathF.Round(party.SbaGainBonus);
        int areaPct = (int)MathF.Round((AreaScale - 1f) * 100f);
        int luckPct = (int)MathF.Round((Luck - 1f) * 100f);
        string sbaDmgPart = party.SbaDamageBonus > 0f ? $"  |  SBA Dmg +{party.SbaDamageBonus:0}%" : string.Empty;
        string skillDmgPart = party.SkillDamageBonus > 0f ? $"  |  Skill +{party.SkillDamageBonus:0}%" : string.Empty;
        string normalDmgPart = party.NormalAttackDamageBonus > 0f ? $"  |  Normal DMG +{party.NormalAttackDamageBonus:0}%" : string.Empty;
        string summonDmgPart = party.SummonDamageBonus > 0f ? $"  |  Summon +{party.SummonDamageBonus:0}%" : string.Empty;
        string multicastPart = party.MulticastChanceBonus > 0f ? $"  |  Multicast +{party.MulticastChanceBonus:0}%" : string.Empty;
        return $"Might +{mightPct}%  |  CDR -{cdrPct}%  |  SBA +{sbaPct}%{sbaDmgPart}{skillDmgPart}{normalDmgPart}{summonDmgPart}{multicastPart}  |  Area +{areaPct}%  |  Amount +{BonusAmount}  |  " +
               $"Pickup {PickupRadius:0.0}m  |  Luck +{luckPct}%  |  DEF +{party.ArmorBonus:0}%  |  Crit +{party.CritRateBonus:0}%";
    }

    public string? CollectTreasure()
    {
        Rerolls = Math.Min(MaxRerolls, Rerolls + 1);
        // Evolutions are never auto-granted on pickup; player must pick them on the level-up screen.
        if (HasAnyEligibleOffer())
            PendingChoices++;
        return null;
    }

    public TreasureBoxResult CollectTreasureBox(int baseGold, bool guaranteeAtLeastTriple = false)
    {
        int rerollsBefore = Rerolls;
        Rerolls = Math.Min(MaxRerolls, Rerolls + 1);
        int rerollsAdded = Rerolls - rerollsBefore;
        int rolls = RewardOdds.RollChestTier(Luck, ref _chestPity, _rewardRng, guaranteeAtLeastTriple, Rolan?.IsEx(UpgradeId.Fortune) == true);
        _chestsOpened++;
        if (rolls >= 3) _tripleChestsOpened++;
        if (rolls >= 5) _megaChestsOpened++;
        RewardOdds.RollFakeout(rolls, _rewardRng, out int visualShellTier, out bool isFakeout);
        // 35% base chance (up to 55% with Luck) to also include a bonus Green Potion card.
        // Derived via splitmix32 hash so it stays independent of jackpot thresholds without shifting main run RNG.
        int potionThreshold = (int)Math.Round(Math.Clamp(0.35f + 0.10f * Math.Max(0f, Luck - 1f), 0.35f, 0.55f) * 1000f);
        uint h = unchecked((uint)rolls + ++_potionRollSeq * 0x9e3779b9u + (uint)Level * 0x85ebca6bu);
        h ^= h >> 16;
        h *= 0x85ebca6bu;
        h ^= h >> 13;
        h *= 0xc2b2ae35u;
        h ^= h >> 16;
        int greenPotionsRolled = (int)(h % 1000u) < potionThreshold ? 1 : 0;

        var upgrades = new List<string>(rolls);
        int bonusGold = rolls > 1 ? RewardOdds.VaultBonusGold(baseGold, rolls) : 0;
        bool openedChoice = false;

        // Evolutions only occur when explicitly selected on the level-up screen (never auto-evolved by chests).
        if (rolls == 1)
        {
            if (HasAnyEligibleOffer())
            {
                PendingChoices++;
                openedChoice = true;
            }
            else
            {
                bonusGold = 25;
            }
            return new TreasureBoxResult(1, [], [], bonusGold, openedChoice, rerollsAdded, greenPotionsRolled,
                VisualShellTier: visualShellTier, IsFakeout: isFakeout);
        }

        for (int i = 0; i < rolls; i++)
        {
            if (TryUpgradeOne() is { } upgraded)
                upgrades.Add(upgraded);
            else
                bonusGold += 25;
        }
        if (upgrades.Count == 0 && HasAnyEligibleOffer())
        {
            PendingChoices++;
            openedChoice = true;
        }
        return new TreasureBoxResult(rolls, [], upgrades.ToArray(), bonusGold, openedChoice, rerollsAdded, greenPotionsRolled,
            VisualShellTier: visualShellTier, IsFakeout: isFakeout);
    }

    private string? TryUpgradeOne()
    {
        Span<int> owned = stackalloc int[Ids.Length];
        int count = 0;
        for (int i = 0; i < SpellCount; i++)
            if (_ranks[i] > 0 && _ranks[i] < SpellMaxRank) owned[count++] = i;
        for (int i = SpellCount; i < Ids.Length; i++)
            if (_ranks[i] > 0 && _ranks[i] < MaxRank((UpgradeId)i)) owned[count++] = i;
        if (count == 0)
        {
            int ownedAttacks = OwnedAttackCount;
            int ownedPassives = OwnedPassiveCount;
            for (int i = 0; i < SpellCount; i++)
                if (i != (int)UpgradeId.ProtoBahamut && _ranks[i] == 0 && ownedAttacks < MaxAttackSlots &&
                    (IsUpgradeUnlocked?.Invoke((UpgradeId)i) ?? true)) owned[count++] = i;
            for (int i = SpellCount; i < Ids.Length; i++)
                if (_ranks[i] == 0 && ownedPassives < MaxPassiveSlots &&
                    (IsUpgradeUnlocked?.Invoke((UpgradeId)i) ?? true)) owned[count++] = i;
        }
        if (count == 0) return null;
        int picked = owned[_random.Next(count)];
        _ranks[picked]++;
        return $"{DisplayName((UpgradeId)picked)} Lv.{_ranks[picked]}";
    }

    private bool HasAnyEligibleOffer()
    {
        int ownedAttacks = OwnedAttackCount;
        int ownedPassives = OwnedPassiveCount;
        int evolvedCount = EvolvedAttackCount;
        for (int i = 0; i < SpellCount; i++)
        {
            var id = (UpgradeId)i;
            if (i == (int)UpgradeId.ProtoBahamut && _ranks[i] == 0)
            {
                if (evolvedCount >= 2 && (IsUpgradeUnlocked?.Invoke(id) ?? true)) return true;
                continue;
            }
            if (_ranks[i] == 0 && ownedAttacks < MaxAttackSlots && (IsUpgradeUnlocked?.Invoke(id) ?? true)) return true;
            if (_ranks[i] > 0 && _ranks[i] < SpellMaxRank) return true;
            if (CanEvolve(i)) return true;
        }
        for (int i = SpellCount; i < Ids.Length; i++)
        {
            var id = (UpgradeId)i;
            if (_ranks[i] == 0 && ownedPassives < MaxPassiveSlots && (IsUpgradeUnlocked?.Invoke(id) ?? true)) return true;
            if (_ranks[i] > 0 && _ranks[i] < MaxRank(id)) return true;
        }
        return false;
    }

    private int CollectEligible(Span<OfferEntry> eligible)
    {
        int ownedAttacks = OwnedAttackCount;
        int ownedPassives = OwnedPassiveCount;
        int evolvedCount = EvolvedAttackCount;
        int count = 0;
        for (int i = 0; i < SpellCount; i++)
        {
            var id = (UpgradeId)i;
            int rank = _ranks[i];
            if (i == (int)UpgradeId.ProtoBahamut && rank == 0)
            {
                if (evolvedCount >= 2 && (IsUpgradeUnlocked?.Invoke(id) ?? true))
                    eligible[count++] = new OfferEntry(UpgradeId.ProtoBahamut, IsEvolution: false);
                continue;
            }
            if (rank == 0)
            {
                if (ownedAttacks < MaxAttackSlots && (IsUpgradeUnlocked?.Invoke(id) ?? true))
                    eligible[count++] = new OfferEntry(id, IsEvolution: false);
            }
            else if (rank < SpellMaxRank)
            {
                eligible[count++] = new OfferEntry(id, IsEvolution: false);
            }
            else if (CanEvolve(i))
            {
                eligible[count++] = new OfferEntry(id, IsEvolution: true);
            }
        }
        for (int i = SpellCount; i < Ids.Length; i++)
        {
            var id = (UpgradeId)i;
            int rank = _ranks[i];
            if (rank == 0)
            {
                if (ownedPassives < MaxPassiveSlots && (IsUpgradeUnlocked?.Invoke(id) ?? true))
                    eligible[count++] = new OfferEntry(id, IsEvolution: false);
            }
            else if (rank < MaxRank(id))
            {
                eligible[count++] = new OfferEntry(id, IsEvolution: false);
            }
        }
        return count;
    }

    public bool Offer(bool reroll = false)
    {
        if (PendingChoices == 0 || (reroll && (Rerolls == 0 || _choices.Length == 0)))
            return false;

        Span<OfferEntry> eligible = stackalloc OfferEntry[Ids.Length];
        int count = CollectEligible(eligible);

        if (count == 0)
        {
            if (reroll)
                return false;
            int goldBonusPct = 15 * Rank(UpgradeId.Fortune) + MetaPercent(MetaStat.GoldGain);
            long previewGold = (long)GoldBountyBaseGold * (100 + goldBonusPct) / 100;
            bool overcharged = RollOvercharge();
            if (overcharged)
                previewGold = previewGold * 125 / 100;
            _choices = [new OfferEntry(default, IsEvolution: false, IsGoldBounty: true, IsOvercharged: overcharged)];
            Cards = [new UpgradeCard(
                "Skyfarer's Bounty",
                $"Every upgrade is at max. Take {previewGold:N0} Gold instead.",
                0,
                "Gold",
                IsEvolution: false,
                Stats:
                [
                    new ShopEffectLine("Gold Reward", "—", $"+{previewGold:N0}"),
                    new ShopEffectLine("Fortune Bonus", $"+{goldBonusPct}%", $"+{goldBonusPct}%")
                ],
                IsOvercharged: overcharged,
                Rung: CardRung.Evolution)];
            return true;
        }
        if (reroll && count <= 3)
            return false;

        int choices = Math.Min(3, count);
        for (int i = 0; i < choices; i++)
        {
            int next = i + _random.Next(count - i);
            (eligible[i], eligible[next]) = (eligible[next], eligible[i]);
        }
        if (reroll)
        {
            bool sameSet = _choices.Length == choices;
            if (sameSet)
            {
                for (int i = 0; i < choices; i++)
                {
                    bool found = false;
                    for (int j = 0; j < choices; j++)
                    {
                        if (_choices[i] == eligible[j])
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        sameSet = false;
                        break;
                    }
                }
            }
            if (sameSet)
                eligible[0] = eligible[choices];
            Rerolls--;
        }

        _choices = eligible[..choices].ToArray();
        var overchargeCandidates = new List<int>(choices);
        for (int i = 0; i < choices; i++)
        {
            var entry = _choices[i];
            bool isUnionUnlock = entry.Id == UpgradeId.ProtoBahamut && Rank(entry.Id) == 0;
            if (!entry.IsEvolution && !isUnionUnlock && MaxRank(entry.Id) - Rank(entry.Id) >= 2)
                overchargeCandidates.Add(i);
        }
        if (overchargeCandidates.Count > 0 && RollOvercharge())
        {
            int pick = overchargeCandidates[_overchargeRng.Next(overchargeCandidates.Count)];
            _choices[pick] = _choices[pick] with { IsOvercharged = true };
        }
        Cards = new UpgradeCard[choices];
        for (int i = 0; i < choices; i++)
            Cards[i] = Describe(_choices[i]);
        return true;
    }

    private bool RollOvercharge()
    {
        double p = _overchargeDry >= OverchargeHardPity
            ? 1.0
            : Math.Min(1.0, OverchargeBaseChance + _overchargeDry * OverchargeSoftStep);
        int threshold = (int)Math.Round(p * 10_000.0);
        if (_overchargeRng.Next(10_000) < threshold)
        {
            _overchargeDry = 0;
            return true;
        }
        _overchargeDry++;
        return false;
    }

    public bool Select(int choice)
    {
        LastGoldAward = 0;
        if ((uint)choice >= (uint)_choices.Length)
            return false;
        var selected = _choices[choice];
        if (selected.IsGoldBounty)
            LastGoldAward = selected.IsOvercharged ? GoldReward(GoldBountyBaseGold) * 125 / 100 : GoldReward(GoldBountyBaseGold);
        else if (selected.IsEvolution)
        {
            _evolved[(int)selected.Id] = true;
            _runEvolvedMask |= 1UL << (int)selected.Id;
        }
        else if (selected.Id == UpgradeId.ProtoBahamut && _ranks[(int)UpgradeId.ProtoBahamut] == 0)
        {
            int fused = 0;
            for (int j = 0; j < SpellCount && fused < 2; j++)
            {
                if (j == (int)UpgradeId.ProtoBahamut || !_evolved[j]) continue;
                _ranks[j] = 0;
                _evolved[j] = false;
                fused++;
            }
            _ranks[(int)UpgradeId.ProtoBahamut] = 1;
        }
        else if (selected.IsOvercharged)
            _ranks[(int)selected.Id] = Math.Min(MaxRank(selected.Id), _ranks[(int)selected.Id] + 2);
        else
            _ranks[(int)selected.Id]++;
        PendingChoices--;
        _choices = [];
        Cards = [];
        return true;
    }

    private UpgradeCard Describe(OfferEntry entry)
    {
        var id = entry.Id;
        int index = (int)id;
        if (entry.IsEvolution)
        {
            string evoDesc = EvolutionDescription(id);
            var evoStats = BuildSpellStats(id, SpellMaxRank, SpellMaxRank, evolvedBefore: false, evolvedAfter: true);
            string evoFootnote = id == UpgradeId.ProtoBahamut
                ? TranscendProgressText()
                : $"Catalyst: {DisplayName(Catalysts[index])}  ·  Permanent Evolution";
            var evoRung = id == UpgradeId.ProtoBahamut ? CardRung.Transcendent : CardRung.Evolution;
            return new UpgradeCard(Evolutions[index], evoDesc, SpellMaxRank + 1, "Evolution", IsEvolution: true, MaxRank: SpellMaxRank,
                Stats: evoStats, Footnote: evoFootnote, Rung: evoRung);
        }

        int rank = Rank(id);
        int afterRank = entry.IsOvercharged ? Math.Min(MaxRank(id), rank + 2) : rank + 1;
        bool isAttack = index < SpellCount;
        bool isUnionUnlock = id == UpgradeId.ProtoBahamut && rank == 0;
        string category = isUnionUnlock
            ? "Union"
            : isAttack
                ? (rank == 0 ? "New Attack" : "Attack")
                : (rank == 0 ? "New Passive" : "Passive");
        string title = DisplayName(id);
        string description = BaseDescription(id);

        var stats = isAttack
            ? BuildSpellStats(id, rank, afterRank, evolvedBefore: false, evolvedAfter: false)
            : BuildPassiveStats(id, rank, afterRank);

        string? footnote = null;
        if (isUnionUnlock)
        {
            footnote = UnionFodderPreview();
        }
        else if (isAttack && id == UpgradeId.ProtoBahamut)
        {
            footnote = TranscendFootnote();
        }
        else if (isAttack)
        {
            var catalyst = Catalysts[index];
            if (rank == SpellMaxRank - 1)
            {
                footnote = Rank(catalyst) >= 1
                    ? $"Max rank! Ready to evolve into {Evolutions[index]}"
                    : $"Evolves into {Evolutions[index]} with {DisplayName(catalyst)}";
            }
            else
            {
                footnote = $"Catalyst: {DisplayName(catalyst)}  >  {Evolutions[index]}";
            }
        }
        else
        {
            var evolvesList = new List<string>(2);
            for (int s = 0; s < SpellCount; s++)
            {
                if (Catalysts[s] == id)
                    evolvesList.Add($"{DisplayName((UpgradeId)s)} > {Evolutions[s]}");
            }
            if (evolvesList.Count > 0)
                footnote = $"Evolves {string.Join("  ·  ", evolvesList)}";
        }
        var cardRung = id == UpgradeId.ProtoBahamut ? CardRung.Union : CardRung.Normal;
        return new UpgradeCard(title, description, afterRank, category, IsEvolution: false, MaxRank: MaxRank(id),
            Stats: stats, Footnote: footnote, IsOvercharged: entry.IsOvercharged, Rung: cardRung);
    }

    private ShopEffectLine[] BuildSpellStats(UpgradeId id, int beforeRank, int afterRank, bool evolvedBefore, bool evolvedAfter)
    {
        var next = SpellScheduler.PreviewMetrics(id, afterRank, evolvedAfter, this);
        var lines = new List<ShopEffectLine>(5);
        if (beforeRank == 0)
        {
            lines.Add(new ShopEffectLine("Power", "New", $"{next.AttackMultiplier:0.0}x ATK"));
            lines.Add(new ShopEffectLine("Damage Cap", "New", FormatCompactNumber(next.DamageCap)));
            lines.Add(new ShopEffectLine("Cooldown", "—", $"{next.CooldownSeconds:0.0}s"));
            lines.Add(new ShopEffectLine("Blast Radius", "—", $"{next.RadiusMeters:0.0}m"));
            if (id == UpgradeId.AbyssalChain)
                lines.Add(new ShopEffectLine("Chain Chance", "—", $"{next.ChainFirstHopPercent:0}% (+{next.ChainEscalationPercent:0}% per jump)"));
            else if (id == UpgradeId.PhantomFlurry)
                lines.Add(new ShopEffectLine("Winds", "—", $"{next.TargetCount} for 2.8s"));
            else if (id == UpgradeId.WorldSphere)
                lines.Add(new ShopEffectLine("Spheres", "—", $"{next.TargetCount} for 4s"));
            else if (id == UpgradeId.EventHorizon)
                lines.Add(new ShopEffectLine("Black Holes", "—", $"{next.TargetCount}"));
            else if (id == UpgradeId.PrismFracture)
            {
                lines.Add(new ShopEffectLine("Strikes", "—", $"{next.TargetCount}"));
                lines.Add(new ShopEffectLine("Extra Crit Rate", "—", "+25%"));
            }
            else if (id == UpgradeId.Stormcaller)
                lines.Add(new ShopEffectLine("Strikes", "—", $"{next.TargetCount} bolts"));
            else if (id == UpgradeId.ResonanceRing)
                lines.Add(new ShopEffectLine("Waves", "—", "3"));
            else if (id == UpgradeId.ProtoBahamut)
                lines.Add(new ShopEffectLine("Beam", "—", "9 hits + burst"));
            else if (id == UpgradeId.GatekeeperSpin)
                lines.Add(new ShopEffectLine("Slashes", "—", $"{next.TargetCount}"));
            else if (next.TargetCount > 1 && next.AppliesGlaciate)
                lines.Add(new ShopEffectLine("Strikes", "—", $"{next.TargetCount} · Glaciate 3s"));
            else if (next.TargetCount > 1)
                lines.Add(new ShopEffectLine("Strikes", "—", $"{next.TargetCount}"));
            else if (next.AppliesGlaciate)
                lines.Add(new ShopEffectLine("Status", "—", "Glaciate 3s"));
            return lines.ToArray();
        }

        var prev = SpellScheduler.PreviewMetrics(id, beforeRank, evolvedBefore, this);
        double pctGain = prev.AttackMultiplier > 0 ? (next.AttackMultiplier / prev.AttackMultiplier - 1.0) * 100.0 : 0;
        string nextPower = pctGain >= 1.0
            ? $"{next.AttackMultiplier:0.0}x (+{pctGain:0}%)"
            : $"{next.AttackMultiplier:0.0}x ATK";
        lines.Add(new ShopEffectLine("Power", $"{prev.AttackMultiplier:0.0}x", nextPower));
        lines.Add(new ShopEffectLine("Damage Cap", FormatCompactNumber(prev.DamageCap), FormatCompactNumber(next.DamageCap)));
        if (MathF.Abs(prev.CooldownSeconds - next.CooldownSeconds) >= 0.05f)
            lines.Add(new ShopEffectLine("Cooldown", $"{prev.CooldownSeconds:0.0}s", $"{next.CooldownSeconds:0.0}s"));
        if (MathF.Abs(prev.RadiusMeters - next.RadiusMeters) >= 0.05f)
            lines.Add(new ShopEffectLine("Blast Radius", $"{prev.RadiusMeters:0.0}m", $"{next.RadiusMeters:0.0}m"));
        if (id == UpgradeId.AbyssalChain)
        {
            string curChain = $"{prev.ChainFirstHopPercent:0}%";
            string nxtChain = evolvedAfter
                ? $"{next.ChainFirstHopPercent:0}% (+30% per jump)"
                : $"{next.ChainFirstHopPercent:0}%";
            lines.Add(new ShopEffectLine("Chain Chance", curChain, nxtChain));
        }
        else if (id == UpgradeId.PhantomFlurry && evolvedAfter && !evolvedBefore)
        {
            lines.Add(new ShopEffectLine("Lasts", "2.8s", "4s"));
        }
        else if (id == UpgradeId.WorldSphere && evolvedAfter && !evolvedBefore)
        {
            lines.Add(new ShopEffectLine("Lasts", "4s", "5.5s, freezes"));
        }
        else if (id == UpgradeId.EventHorizon && evolvedAfter && !evolvedBefore)
        {
            lines.Add(new ShopEffectLine("Black Hole", "3 pulls", "4 pulls, freezes"));
        }
        else if (id == UpgradeId.PrismFracture && evolvedAfter && !evolvedBefore)
        {
            lines.Add(new ShopEffectLine("Extra Crit Rate", "+25%", "+50%"));
        }
        else if (id == UpgradeId.Stormcaller && evolvedAfter && !evolvedBefore)
        {
            lines.Add(new ShopEffectLine("Thunder", "Bolt", "Bolt + thunderclap"));
        }
        else if (id == UpgradeId.ResonanceRing && evolvedAfter && !evolvedBefore)
        {
            lines.Add(new ShopEffectLine("Waves", "3", "3, fast"));
        }
        else if (id == UpgradeId.ProtoBahamut && evolvedAfter && !evolvedBefore)
        {
            lines.Add(new ShopEffectLine("Beam", "9 hits + burst", "9 hits + huge burst"));
        }
        else if (id == UpgradeId.GatekeeperSpin)
        {
            lines.Add(new ShopEffectLine("Slashes", $"{prev.TargetCount}", $"{next.TargetCount}"));
            if (evolvedAfter && !evolvedBefore)
                lines.Add(new ShopEffectLine("Damage Taken", "—", GatekeeperExposure.EffectText));
        }
        else if (next.AppliesGlaciate && !prev.AppliesGlaciate)
        {
            lines.Add(new ShopEffectLine("Status", "None", "Glaciate 3s"));
        }
        else if (next.TargetCount != prev.TargetCount)
        {
            lines.Add(new ShopEffectLine("Strikes", $"{prev.TargetCount}", $"{next.TargetCount}"));
        }
        else if (lines.Count < 4)
        {
            lines.Add(new ShopEffectLine("Cooldown", $"{prev.CooldownSeconds:0.0}s", $"{next.CooldownSeconds:0.0}s"));
        }
        return lines.ToArray();
    }

    private ShopEffectLine[] BuildPassiveStats(UpgradeId id, int beforeRank, int afterRank)
    {
        static string Pct(double v) => $"+{v:0.#}%";
        return id switch
        {
            UpgradeId.Might =>
            [
                new("Party Attack", Pct((beforeRank * 0.20 + Meta(MetaStat.Attack)) * 100.0), Pct((afterRank * 0.20 + Meta(MetaStat.Attack)) * 100.0)),
                new("Damage Cap", Pct(BaseArenaDamageCapBonus + beforeRank * 100.0 + Meta(MetaStat.DamageCap)), Pct(BaseArenaDamageCapBonus + afterRank * 100.0 + Meta(MetaStat.DamageCap))),
            ],
            UpgradeId.Haste =>
            [
                new("Cooldowns", $"-{Math.Min(60.0, (beforeRank * 0.05 + Meta(MetaStat.CooldownReduction)) * 100.0):0.#}%",
                    $"-{Math.Min(60.0, (afterRank * 0.05 + Meta(MetaStat.CooldownReduction)) * 100.0):0.#}%"),
                new("SBA Gain", Pct(Math.Min(60.0, (beforeRank * 0.05 + Meta(MetaStat.CooldownReduction)) * 100.0) * 3.0),
                    Pct(Math.Min(60.0, (afterRank * 0.05 + Meta(MetaStat.CooldownReduction)) * 100.0) * 3.0)),
            ],
            UpgradeId.Area =>
            [
                new("Spell Radius", Pct((beforeRank * 0.15 + Meta(MetaStat.Area)) * 100.0), Pct((afterRank * 0.15 + Meta(MetaStat.Area)) * 100.0)),
            ],
            UpgradeId.Amount =>
            [
                new("Extra Strikes", $"+{beforeRank + (int)Meta(MetaStat.Amount)}", $"+{afterRank + (int)Meta(MetaStat.Amount)}"),
                new("Abyssal Chain", Pct((beforeRank + Meta(MetaStat.Amount)) * 6.0), Pct((afterRank + Meta(MetaStat.Amount)) * 6.0)),
                new("AOE Self-Pulse", Pct((beforeRank + Meta(MetaStat.Amount)) * 10.0), Pct((afterRank + Meta(MetaStat.Amount)) * 10.0)),
            ],
            UpgradeId.Magnetism =>
            [
                new("Pickup Radius", $"{3.5f + 0.9f * beforeRank + Meta(MetaStat.PickupRadius):0.0}m",
                    $"{3.5f + 0.9f * afterRank + Meta(MetaStat.PickupRadius):0.0}m"),
                new("XP Gain", Pct(beforeRank * 12 + Rank(UpgradeId.Fortune) * 8 + MetaPercent(MetaStat.ExperienceGain)),
                    Pct(afterRank * 12 + Rank(UpgradeId.Fortune) * 8 + MetaPercent(MetaStat.ExperienceGain))),
                new("Event Horizon", Pct(beforeRank * 8.0), Pct(afterRank * 8.0)),
            ],
            UpgradeId.Fortune =>
            [
                new("Gold Gain", Pct(beforeRank * 15 + MetaPercent(MetaStat.GoldGain)), Pct(afterRank * 15 + MetaPercent(MetaStat.GoldGain))),
                new("Luck & Jackpots", Pct((beforeRank * 0.15 + Meta(MetaStat.Luck)) * 100.0), Pct((afterRank * 0.15 + Meta(MetaStat.Luck)) * 100.0)),
                new("XP Gain", Pct(Rank(UpgradeId.Magnetism) * 12 + beforeRank * 8 + MetaPercent(MetaStat.ExperienceGain)),
                    Pct(Rank(UpgradeId.Magnetism) * 12 + afterRank * 8 + MetaPercent(MetaStat.ExperienceGain))),
                new("Prism Fracture", Pct((beforeRank * 0.15 + Meta(MetaStat.Luck)) * 12.0), Pct((afterRank * 0.15 + Meta(MetaStat.Luck)) * 12.0)),
            ],
            UpgradeId.Armor =>
            [
                new("Party DEF", Pct(beforeRank * 5.0 + Meta(MetaStat.Armor)), Pct(afterRank * 5.0 + Meta(MetaStat.Armor))),
                new("Party Max HP", Pct((beforeRank * 0.12 + Rank(UpgradeId.Vitality) * 0.06 + Meta(MetaStat.MaxHp)) * 100.0),
                    Pct((afterRank * 0.12 + Rank(UpgradeId.Vitality) * 0.06 + Meta(MetaStat.MaxHp)) * 100.0)),
            ],
            UpgradeId.Vitality =>
            [
                new("Party Max HP", Pct((Rank(UpgradeId.Armor) * 0.12 + beforeRank * 0.06 + Meta(MetaStat.MaxHp)) * 100.0),
                    Pct((Rank(UpgradeId.Armor) * 0.12 + afterRank * 0.06 + Meta(MetaStat.MaxHp)) * 100.0)),
                new("Crit Rate", Pct(beforeRank * 8.0 + Meta(MetaStat.CritRate)), Pct(afterRank * 8.0 + Meta(MetaStat.CritRate))),
                new("Crit Damage", Pct(beforeRank * 15.0 + Meta(MetaStat.CritDamage)), Pct(afterRank * 15.0 + Meta(MetaStat.CritDamage))),
                new("HP Regen", $"{(beforeRank * 0.002 + Meta(MetaStat.Regeneration)) * 100.0:0.00}% / s",
                    $"{(afterRank * 0.002 + Meta(MetaStat.Regeneration)) * 100.0:0.00}% / s"),
            ],
            UpgradeId.Skybound =>
            [
                new("SBA Damage", Pct(beforeRank * SbaDamageBonusPerRank + Meta(MetaStat.SbaDamage)), Pct(afterRank * SbaDamageBonusPerRank + Meta(MetaStat.SbaDamage))),
                new("Skyfall Power", Pct((beforeRank * SbaDamageBonusPerRank + Meta(MetaStat.SbaDamage)) * (SpellScheduler.SkyfallSbaSynergyRate * 100.0)), Pct((afterRank * SbaDamageBonusPerRank + Meta(MetaStat.SbaDamage)) * (SpellScheduler.SkyfallSbaSynergyRate * 100.0))),
            ],
            UpgradeId.ArcaneArts =>
            [
                new("Skill Damage", Pct(beforeRank * SkillDamageBonusPerRank + Meta(MetaStat.SkillDamage)), Pct(afterRank * SkillDamageBonusPerRank + Meta(MetaStat.SkillDamage))),
                new("Skill Damage Cap", Pct(beforeRank * SkillCapBonusPerRank + Meta(MetaStat.SkillCap)), Pct(afterRank * SkillCapBonusPerRank + Meta(MetaStat.SkillCap))),
                new("Phantom Flurry", Pct((beforeRank * SkillDamageBonusPerRank + Meta(MetaStat.SkillDamage)) * (SpellScheduler.PhantomFlurrySkillSynergyRate * 100.0)), Pct((afterRank * SkillDamageBonusPerRank + Meta(MetaStat.SkillDamage)) * (SpellScheduler.PhantomFlurrySkillSynergyRate * 100.0))),
            ],
            UpgradeId.PrimalResonance =>
            [
                new("Summon Damage", Pct(beforeRank * SummonDamageBonusPerRank + Meta(MetaStat.SummonDamage)), Pct(afterRank * SummonDamageBonusPerRank + Meta(MetaStat.SummonDamage))),
                new("Primal Call / Bahamut", Pct((beforeRank * SummonDamageBonusPerRank + Meta(MetaStat.SummonDamage)) * (SpellScheduler.SummonAttackSynergyRate * 100.0)), Pct((afterRank * SummonDamageBonusPerRank + Meta(MetaStat.SummonDamage)) * (SpellScheduler.SummonAttackSynergyRate * 100.0))),
            ],
            UpgradeId.MartialForce =>
            [
                new("Normal Attack Damage", Pct(beforeRank * NormalAttackBonusPerRank), Pct(afterRank * NormalAttackBonusPerRank)),
            ],
            UpgradeId.SpellEcho =>
            [
                new("Multicast Chance", Pct(Math.Min(100.0, beforeRank * 10.0 + Meta(MetaStat.MulticastChance))),
                    Pct(Math.Min(100.0, afterRank * 10.0 + Meta(MetaStat.MulticastChance)))),
                new("World Sphere", Pct(Math.Min(100.0, beforeRank * 10.0 + Meta(MetaStat.MulticastChance)) * 0.5),
                    Pct(Math.Min(100.0, afterRank * 10.0 + Meta(MetaStat.MulticastChance)) * 0.5)),
            ],
            _ => []
        };
    }

    private static string FormatCompactNumber(double value) => value switch
    {
        >= 1_000_000_000 => $"{value / 1_000_000_000.0:0.00}B",
        >= 1_000_000 => $"{value / 1_000_000.0:0.00}M",
        >= 1_000 => $"{value / 1_000.0:0.0}K",
        _ => $"{value:0}"
    };

    private static string EvolutionDescription(UpgradeId id) => id switch
    {
        UpgradeId.Lapide => "Heavier light swords fall over a wider area, then burst.",
        UpgradeId.SwordBarrage => "Wider water bursts hit nearby foes and freeze them with Glaciate.",
        UpgradeId.Whirlwind => "A huge burst of wind erupts around you.",
        UpgradeId.AbyssalChain => "Wider dark blasts jump between foes more often. Long chains end in an extra burst.",
        UpgradeId.FlamePillar => "Massive fire blasts erupt on foes. Where they overlap, every one hits in full.",
        UpgradeId.EarthShatter => "A sweeping quake around you freezes foes with Glaciate.",
        UpgradeId.Skyfall => "Devastating light blasts strike the foe with the most HP first.",
        UpgradeId.PhantomFlurry => "Furycane tornadoes shred foes for 4s, then collapse for heavy damage.",
        UpgradeId.PrimalCall => "Massive dark blasts strike the foes with the most HP. Summon damage makes them stronger.",
        UpgradeId.WorldSphere => "The World's spheres hit foes for 5.5s with Frostbite, then collapse and freeze them.",
        UpgradeId.GatekeeperSpin => $"Carves more powerful slashes around you. Each hit adds +{GatekeeperExposure.PercentPerStack}% damage taken to that foe for {GatekeeperExposure.DurationSeconds}s, up to +{GatekeeperExposure.PercentPerStack * GatekeeperExposure.MaxStacks}%.",
        UpgradeId.EventHorizon => "Wider black holes pull foes in, then implode and freeze them. Magnetism makes them stronger.",
        UpgradeId.PrismFracture => "Massive glass shards and aftershocks strike foes with +50% crit rate. Luck makes them stronger.",
        UpgradeId.Stormcaller => "Colossal bolts strike over a very wide area, each followed by a heavy thunderclap.",
        UpgradeId.ResonanceRing => "Three fast, wide shockwaves burst out from you.",
        UpgradeId.ProtoBahamut => "Proto Bahamut's beam starts wider and ends in a colossal burst. Requires Primal Resonance Lv.5, 2 other evolved attacks and 4 bosses defeated.",
        _ => string.Empty
    };

    private static string BaseDescription(UpgradeId id) => id switch
    {
        UpgradeId.Lapide => "Swords of light fall on nearby foes, then burst.",
        UpgradeId.SwordBarrage => "Icy water bursts hit several nearby foes at once.",
        UpgradeId.Whirlwind => "A wide burst of wind erupts around you.",
        UpgradeId.AbyssalChain => "A dark blast that can jump to more nearby foes.",
        UpgradeId.FlamePillar => "Powerful fire blasts erupt on nearby foes. Where they overlap, every one hits in full.",
        UpgradeId.EarthShatter => "A heavy quake around you freezes foes with Glaciate.",
        UpgradeId.Skyfall => "Light bursts strike the foe with the most HP first. SBA damage makes them stronger.",
        UpgradeId.PhantomFlurry => "Winds slash foes for 2.8s, then collapse. Skill damage makes them stronger.",
        UpgradeId.PrimalCall => $"Dark blasts strike the foe with the most HP first. Gains {SpellScheduler.SummonAttackSynergyRate * 10_000.0:0.#}% of your summon damage bonus.",
        UpgradeId.WorldSphere => "The World's spheres hit foes for 4s with Frostbite, then collapse.",
        UpgradeId.GatekeeperSpin => "Spinning slashes sweep around you. Each rank adds a slash and widens the sweep.",
        UpgradeId.EventHorizon => "Black holes pull nearby foes in, then collapse. Magnetism makes them stronger.",
        UpgradeId.PrismFracture => "Glass shards and an aftershock strike foes with +25% crit rate. Luck makes them stronger.",
        UpgradeId.Stormcaller => "Lightning strikes nearby foes. The bolts grow at Lv. 4.",
        UpgradeId.ResonanceRing => "Three waves spread out from you, one after another.",
        UpgradeId.ProtoBahamut => $"Fuses 2 evolved attacks. Proto Bahamut's growing beam ends in a massive burst. Gains {SpellScheduler.SummonAttackSynergyRate * 10_000.0:0.#}% of your summon damage bonus.",
        UpgradeId.MartialForce => $"The party's normal attacks deal +{NormalAttackBonusPerRank}% damage per rank.",
        UpgradeId.Might => "Raises the party's ATK and damage cap for every hit and spell.",
        UpgradeId.Haste => "Spells and skills come back sooner, and the SBA gauge fills faster.",
        UpgradeId.Area => "Makes every spell's blast wider.",
        UpgradeId.Amount => "Spells strike more times, and some spells hit harder.",
        UpgradeId.Magnetism => "Pulls XP gems in from farther away and raises XP gained.",
        UpgradeId.Fortune => "More gold and XP, and better chests and drops.",
        UpgradeId.Armor => "The party takes less damage and has more HP.",
        UpgradeId.Vitality => "More HP, stronger and more frequent crits, and slow healing.",
        UpgradeId.Skybound => "Skybound Arts deal far more damage. Skyfall gains power.",
        UpgradeId.ArcaneArts => "Party skills deal far more damage with a higher cap. Phantom Flurry gains power.",
        UpgradeId.PrimalResonance => $"Primal summons deal far more damage. Primal Call and Proto Bahamut gain {SpellScheduler.SummonAttackSynergyRate * 10_000.0:0.#}% of that bonus.",
        UpgradeId.SpellEcho => "Each spell has a chance to cast again for free. World Sphere gains power.",
        _ => string.Empty
    };

    private static string DisplayName(UpgradeId id) => id switch
    {
        UpgradeId.Lapide => "Lapide",
        UpgradeId.SwordBarrage => "Frost Burst",
        UpgradeId.Whirlwind => "Whirlwind",
        UpgradeId.AbyssalChain => "Abyssal Chain",
        UpgradeId.FlamePillar => "Flame Pillar",
        UpgradeId.EarthShatter => "Earth Shatter",
        UpgradeId.Skyfall => "Skyfall",
        UpgradeId.PhantomFlurry => "Phantom Flurry",
        UpgradeId.PrimalCall => "Primal Call",
        UpgradeId.WorldSphere => "World Sphere",
        UpgradeId.GatekeeperSpin => "Gatekeeper Spin",
        UpgradeId.EventHorizon => "Event Horizon",
        UpgradeId.PrismFracture => "Prism Fracture",
        UpgradeId.Stormcaller => "Stormcaller",
        UpgradeId.ResonanceRing => "Resonance Ring",
        UpgradeId.ProtoBahamut => "Proto Bahamut",
        UpgradeId.MartialForce => "Martial Force",
        UpgradeId.Might => "Astral Might",
        UpgradeId.Haste => "Arcane Haste",
        UpgradeId.Area => "Tempest Reach",
        UpgradeId.Amount => "Duplicator",
        UpgradeId.Magnetism => "Magnetism",
        UpgradeId.Fortune => "Fortune",
        UpgradeId.Armor => "Aegis Plate",
        UpgradeId.Vitality => "Vitality",
        UpgradeId.Skybound => "Skybound Surge",
        UpgradeId.ArcaneArts => "Arcane Arts",
        UpgradeId.PrimalResonance => "Primal Resonance",
        UpgradeId.SpellEcho => "Spell Echo",
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    internal static string GetDisplayName(UpgradeId id) => DisplayName(id);
    internal static string GetBaseDescription(UpgradeId id) => BaseDescription(id);
    internal static string GetEvolutionName(UpgradeId id) => Evolutions[(int)id];
    internal static string GetEvolutionDescription(UpgradeId id) => EvolutionDescription(id);
    internal static UpgradeId GetCatalyst(UpgradeId id) => Catalysts[(int)id];
    internal static string FormatCompact(double value) => FormatCompactNumber(value);
    internal ShopEffectLine[] BuildPassiveStatsPreview(UpgradeId id, int beforeRank, int afterRank) => BuildPassiveStats(id, beforeRank, afterRank);

    internal static UpgradeId? GetSpellEvolvedBy(UpgradeId passiveId)
    {
        for (int s = 0; s < SpellCount; s++)
            if (Catalysts[s] == passiveId) return (UpgradeId)s;
        return null;
    }

    internal static UpgradeId[] GetSpellsEvolvedBy(UpgradeId passiveId)
    {
        var list = new List<UpgradeId>(2);
        for (int s = 0; s < SpellCount; s++)
            if (Catalysts[s] == passiveId) list.Add((UpgradeId)s);
        return list.ToArray();
    }

    // ---- Training Sandbox Direct Mutators (isolated from real runs) ----

    internal void SetSpellSandbox(UpgradeId id, int rank, bool evolved)
    {
        int i = (int)id;
        if (i < 0 || i >= SpellCount) return;
        int clamped = Math.Clamp(rank, 0, SpellMaxRank);
        if (evolved) clamped = SpellMaxRank;
        _ranks[i] = clamped;
        _evolved[i] = evolved && clamped >= SpellMaxRank;
        if (_evolved[i])
            _runEvolvedMask |= 1UL << i;
    }

    internal void SetPassiveSandbox(UpgradeId id, int rank)
    {
        int i = (int)id;
        if (i < SpellCount || i >= Ids.Length) return;
        _ranks[i] = Math.Clamp(rank, 0, MaxRank(id));
    }

    internal void ClearSpellsSandbox()
    {
        for (int i = 0; i < SpellCount; i++)
        {
            _ranks[i] = 0;
            _evolved[i] = false;
        }
    }

    internal void ClearPassivesSandbox()
    {
        for (int i = SpellCount; i < Ids.Length; i++)
            _ranks[i] = 0;
    }

    internal void MaxAllPassivesSandbox()
    {
        for (int i = SpellCount; i < Ids.Length; i++)
            _ranks[i] = MaxRank((UpgradeId)i);
    }

    internal bool ForceOfferSandbox()
    {
        if (PendingChoices <= 0) PendingChoices = 1;
        return Offer();
    }

    internal int[] SnapshotSpellRanks()
    {
        var arr = new int[SpellCount];
        Array.Copy(_ranks, 0, arr, 0, SpellCount);
        return arr;
    }

    internal bool[] SnapshotSpellEvolved()
    {
        var arr = new bool[SpellCount];
        Array.Copy(_evolved, 0, arr, 0, SpellCount);
        return arr;
    }

    internal int[] SnapshotPassiveRanks()
    {
        int count = Ids.Length - SpellCount;
        var arr = new int[count];
        Array.Copy(_ranks, SpellCount, arr, 0, count);
        return arr;
    }

    private readonly record struct OfferEntry(UpgradeId Id, bool IsEvolution, bool IsGoldBounty = false, bool IsOvercharged = false);
}
