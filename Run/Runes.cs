using System.Numerics;

namespace ChaosSurvivors;

internal sealed record RuneDefinition(
    RuneId Id,
    string Name,
    string Category,
    string SigilPrefix,
    string SkillSprite,
    string TriggerLabel,
    string ShortRule,
    float BaseChancePercent,
    float ChancePerStar,
    float BaseAtkMult,
    float AtkMultPerStar,
    float RadiusMeters,
    float BaseCooldownSeconds,
    float CooldownDeltaPerStar,
    float BaseHealFraction = 0f,
    float HealPerStar = 0f,
    float BaseSummonGauge = 0f,
    float SummonGaugePerStar = 0f,
    int BaseExtraCount = 0,
    int ExtraCountPerStar = 0,
    bool AppliesGlaciate = false,
    float Lv5CooldownSeconds = 0f);

internal static class RuneCatalog
{
    public const int MaxSlotsPerMember = 6;
    public const int MaxStars = 5;
    public const int OffersPerVisit = 4;
    public const long MysterySigilFlatPrice = 275_000;

    /// <summary>Balanced per-meetup Rune purchase cap shared across the party (2 for 1-2p, 3 for 3-4p).</summary>
    public static int VisitPurchaseLimitForParty(int partyCount) =>
        Math.Clamp(partyCount, 1, 4) >= 3 ? 3 : 2;

    // Priced for veteran Relink players (e.g. 66M Rupies): 350K -> 1.8M per star (4.8M total to 5★ one Rune).
    // A full 30-min run with multiple Sierokarte visits makes a noticeable ~3M-12M dent without bankrupting the wallet.
    private static readonly long[] StarPrices = [350_000, 550_000, 850_000, 1_250_000, 1_800_000];

    public static readonly RuneDefinition[] All =
    [
        new(RuneId.ExplosiveCounter, "Explosive Counter", "Defense", "cmn_icequ_03", "cmn_icskill_02_00",
            "On Damaged", "When damaged, chance to trigger a 7m Io flame explosion.",
            BaseChancePercent: 18f, ChancePerStar: 6f,
            BaseAtkMult: 66.5f, AtkMultPerStar: 28.1f,
            RadiusMeters: 7.0f, BaseCooldownSeconds: 4.5f, CooldownDeltaPerStar: 0f,
            Lv5CooldownSeconds: 3.2f),

        new(RuneId.CrimsonRetribution, "Umbral Retribution", "Attack", "cmn_icequ_02", "cmn_icskill_02_02",
            "On Crit Hit", "Critical hits can unleash Id's dark umbral explosion.",
            BaseChancePercent: 18f, ChancePerStar: 5f,
            BaseAtkMult: 28f, AtkMultPerStar: 12f,
            RadiusMeters: 5.5f, BaseCooldownSeconds: 4.0f, CooldownDeltaPerStar: 0f,
            Lv5CooldownSeconds: 2.8f),

        new(RuneId.TempestSurge, "Tempest Surge", "Attack", "cmn_icequ_02", "cmn_icskill_02_05",
            "On Skill Hit", "Character skills can conjure a 2.4s Furycane cyclone hitting every 0.4s.",
            BaseChancePercent: 25f, ChancePerStar: 7.5f,
            BaseAtkMult: 8.0f, AtkMultPerStar: 3.4f,
            RadiusMeters: 6.5f, BaseCooldownSeconds: 6.0f, CooldownDeltaPerStar: 0f,
            Lv5CooldownSeconds: 4.2f),

        new(RuneId.AegisPulse, "Aegis Pulse", "Defense", "cmn_icequ_03", "cmn_icskill_03_00",
            "On Damaged", "When hit, frost barrier heals and Glaciates attackers.",
            BaseChancePercent: 20f, ChancePerStar: 7f,
            BaseAtkMult: 24f, AtkMultPerStar: 10.4f,
            RadiusMeters: 6.0f, BaseCooldownSeconds: 8.0f, CooldownDeltaPerStar: 0f,
            BaseHealFraction: 0.04f, HealPerStar: 0.015f, AppliesGlaciate: true,
            Lv5CooldownSeconds: 6.0f),

        new(RuneId.SiphoningFang, "Siphoning Fang", "Support", "cmn_icequ_04", "cmn_icskill_03_05",
            "On Crit Hit", "Critical hits trigger Fediel's dark malice burst and siphon life.",
            BaseChancePercent: 22f, ChancePerStar: 7f,
            BaseAtkMult: 25.6f, AtkMultPerStar: 11.2f,
            RadiusMeters: 4.5f, BaseCooldownSeconds: 3.5f, CooldownDeltaPerStar: 0f,
            BaseHealFraction: 0.015f, HealPerStar: 0.005f,
            Lv5CooldownSeconds: 2.5f),

        new(RuneId.ChainLightning, "Chain Lightning", "Special", "cmn_icequ_05", "cmn_icskill_02_08",
            "On Hit", "Attacks can call Io's lightning bolts across several foes within 10m.",
            BaseChancePercent: 12f, ChancePerStar: 4f,
            BaseAtkMult: 32f, AtkMultPerStar: 14f,
            RadiusMeters: 10.0f, BaseCooldownSeconds: 4.5f, CooldownDeltaPerStar: 0f,
            BaseExtraCount: 3, ExtraCountPerStar: 1,
            Lv5CooldownSeconds: 3.2f),

        new(RuneId.ExecutionersMark, "Executioner's Mark", "Attack", "cmn_icequ_02", "cmn_icskill_02_10",
            "On Hit (40% HP or less)", "Hitting weakened foes triggers Fediel's dark execution burst.",
            BaseChancePercent: 30f, ChancePerStar: 10f,
            BaseAtkMult: 48f, AtkMultPerStar: 20f,
            RadiusMeters: 5.0f, BaseCooldownSeconds: 5.0f, CooldownDeltaPerStar: 0f,
            Lv5CooldownSeconds: 3.5f),

        new(RuneId.PrimalEcho, "Primal Echo", "Special", "cmn_icequ_05", "cmn_icskill_05_00",
            "On SBA Hit", "Skybound Arts trigger Sandalphon's 11m supernova and boost Summon Gauge.",
            BaseChancePercent: 100f, ChancePerStar: 0f,
            BaseAtkMult: 88f, AtkMultPerStar: 36f,
            RadiusMeters: 11.0f, BaseCooldownSeconds: 10.0f, CooldownDeltaPerStar: 0f,
            BaseSummonGauge: 0.10f, SummonGaugePerStar: 0.03f,
            Lv5CooldownSeconds: 7.5f),

        new(RuneId.BerserkersHeart, "Berserker's Heart", "Trait", "cmn_icequ_01", "cmn_icskill_01_02",
            "On Hit (55% HP or less)", "Fighting wounded unleashes Id's Godmight fury burst and lifesteal.",
            BaseChancePercent: 25f, ChancePerStar: 7.5f,
            BaseAtkMult: 44f, AtkMultPerStar: 20f,
            RadiusMeters: 6.5f, BaseCooldownSeconds: 5.0f, CooldownDeltaPerStar: 0f,
            BaseHealFraction: 0.025f, HealPerStar: 0.0075f,
            Lv5CooldownSeconds: 3.5f),

        new(RuneId.GlacialNova, "Glacial Nova", "Defense", "cmn_icequ_03", "cmn_icskill_03_10",
            "Periodic (within 7m)", "Periodically emits Lancelot's 8m frost nova that Glaciates foes.",
            BaseChancePercent: 100f, ChancePerStar: 0f,
            BaseAtkMult: 32f, AtkMultPerStar: 14.4f,
            RadiusMeters: 8.0f, BaseCooldownSeconds: 12.0f, CooldownDeltaPerStar: -1.0f,
            AppliesGlaciate: true),

        new(RuneId.ReapersHarvest, "Reaper's Harvest", "Trait", "cmn_icequ_01", "cmn_icskill_04_02",
            "On Enemy KO (within 14m)", "Nearby defeated foes can erupt into Fediel's 6m cursed blast.",
            BaseChancePercent: 22f, ChancePerStar: 7f,
            BaseAtkMult: 66.5f, AtkMultPerStar: 28.1f,
            RadiusMeters: 6.0f, BaseCooldownSeconds: 2.5f, CooldownDeltaPerStar: 0f,
            Lv5CooldownSeconds: 2.0f),

        new(RuneId.AstralOverdrive, "Astral Overdrive", "Special", "cmn_icequ_05", "cmn_icskill_05_04",
            "Every Few Hits", "Repeated strikes call Io's 8m Stargaze burst and heal.",
            BaseChancePercent: 100f, ChancePerStar: 0f,
            BaseAtkMult: 36f, AtkMultPerStar: 16f,
            RadiusMeters: 8.0f, BaseCooldownSeconds: 5.5f, CooldownDeltaPerStar: 0f,
            BaseHealFraction: 0.03f, HealPerStar: 0.00875f,
            BaseExtraCount: 16, ExtraCountPerStar: -2,
            Lv5CooldownSeconds: 3.8f),

        new(RuneId.AdamantBulwark, "Adamant Bulwark", "Defense", "cmn_icequ_03", "cmn_icskill_03_00",
            "Passive + On Damaged", "+DEF, stacking +DEF per hit taken, and a chance to heavily cut incoming damage.",
            BaseChancePercent: 25f, ChancePerStar: 10f,
            BaseAtkMult: 0f, AtkMultPerStar: 0f,
            RadiusMeters: 0f, BaseCooldownSeconds: 8.0f, CooldownDeltaPerStar: -1.0f),
    ];

    public static RuneDefinition Get(RuneId id) => All[(int)id];

    // Pure-defense scaling helpers for Adamant Bulwark (1★ -> 5★).
    public static float BulwarkBaseDefAt(int stars) => 4f + (Math.Clamp(stars, 1, MaxStars) - 1) * 2f;            // 4% -> 12%
    public static float BulwarkDefPerHitAt(int stars) => 1.5f + (Math.Clamp(stars, 1, MaxStars) - 1) * 0.35f;     // 1.5% -> 2.9%
    public static float BulwarkMaxStackDefAt(int stars) => 10f + (Math.Clamp(stars, 1, MaxStars) - 1) * 3f;      // 10% -> 22%
    public static float BulwarkDamageCutAt(int stars) => 0.25f + (Math.Clamp(stars, 1, MaxStars) - 1) * 0.04f;   // 25% -> 41%

    internal static MarkerKind VfxMarkerFor(RuneId id) => id switch
    {
        RuneId.ExplosiveCounter => MarkerKind.RuneExplosiveCounter,
        RuneId.CrimsonRetribution => MarkerKind.RuneCrimsonRetribution,
        RuneId.TempestSurge => MarkerKind.RuneTempestSurge,
        RuneId.AegisPulse => MarkerKind.RuneAegisPulse,
        RuneId.SiphoningFang => MarkerKind.RuneSiphoningFang,
        RuneId.ChainLightning => MarkerKind.RuneChainLightning,
        RuneId.ExecutionersMark => MarkerKind.RuneExecutionersMark,
        RuneId.PrimalEcho => MarkerKind.RunePrimalEcho,
        RuneId.BerserkersHeart => MarkerKind.RuneBerserkersHeart,
        RuneId.GlacialNova => MarkerKind.RuneGlacialNova,
        RuneId.ReapersHarvest => MarkerKind.RuneReapersHarvest,
        RuneId.AstralOverdrive => MarkerKind.RuneAstralOverdrive,
        RuneId.AdamantBulwark => MarkerKind.RuneAdamantBulwark,
        _ => MarkerKind.RuneProc
    };

    internal static int VfxTierFor(RuneId id, int stars) => id switch
    {
        RuneId.PrimalEcho or RuneId.BerserkersHeart => 3,
        RuneId.ExplosiveCounter or RuneId.TempestSurge or RuneId.ExecutionersMark or RuneId.GlacialNova or RuneId.ReapersHarvest or RuneId.AstralOverdrive => 2,
        _ => 1
    };

    public static long PriceForStar(int nextStar) =>
        StarPrices[Math.Clamp(nextStar, 1, MaxStars) - 1];

    public static string SigilSpriteFor(RuneDefinition def, int stars)
    {
        string suffix = Math.Clamp(stars, 1, MaxStars) switch
        {
            1 => "_00",
            2 => "_01",
            3 => "_02",
            4 => "_03",
            _ => "_04_ex01"
        };
        return def.SigilPrefix + suffix;
    }

    public static float ChanceAt(RuneDefinition def, int stars) =>
        Math.Clamp(def.BaseChancePercent + (Math.Clamp(stars, 1, MaxStars) - 1) * def.ChancePerStar, 0f, 100f);

    public static float AtkMultAt(RuneDefinition def, int stars) =>
        def.BaseAtkMult + (Math.Clamp(stars, 1, MaxStars) - 1) * def.AtkMultPerStar;

    public static float CooldownAt(RuneDefinition def, int stars)
    {
        int s = Math.Clamp(stars, 1, MaxStars);
        if (s == MaxStars && def.Lv5CooldownSeconds > 0f)
            return Math.Max(1.0f, def.Lv5CooldownSeconds);
        return Math.Max(1.0f, def.BaseCooldownSeconds + (s - 1) * def.CooldownDeltaPerStar);
    }

    public static float HealFractionAt(RuneDefinition def, int stars) =>
        def.BaseHealFraction + (Math.Clamp(stars, 1, MaxStars) - 1) * def.HealPerStar;

    public static float SummonGaugeAt(RuneDefinition def, int stars) =>
        def.BaseSummonGauge + (Math.Clamp(stars, 1, MaxStars) - 1) * def.SummonGaugePerStar;

    public static int ExtraCountAt(RuneDefinition def, int stars) =>
        Math.Max(1, def.BaseExtraCount + (Math.Clamp(stars, 1, MaxStars) - 1) * def.ExtraCountPerStar);

    public static string FormatDescription(RuneDefinition def, int stars)
    {
        int s = Math.Clamp(stars, 1, MaxStars);
        float chance = ChanceAt(def, s);
        float mult = AtkMultAt(def, s);
        float cd = CooldownAt(def, s);
        return def.Id switch
        {
            RuneId.ExplosiveCounter => $"{chance:0.#}% chance on hit taken to trigger a {def.RadiusMeters:0.#}m blast for {mult:0.#}x ATK (once every {cd:0.#}s).",
            RuneId.CrimsonRetribution => $"{chance:0.#}% chance on crit for a {def.RadiusMeters:0.#}m dark umbral blast ({mult:0.#}x ATK, once every {cd:0.#}s).",
            RuneId.TempestSurge => $"{chance:0.#}% chance on skill hit to conjure a 2.4s {def.RadiusMeters:0.#}m cyclone dealing {mult:0.#}x ATK every 0.4s (6 hits, once every {cd:0.#}s).",
            RuneId.AegisPulse => $"{chance:0.#}% chance on hit taken to heal {HealFractionAt(def, s) * 100f:0.#}% HP & Glaciate {def.RadiusMeters:0.#}m (once every {cd:0.#}s).",
            RuneId.SiphoningFang => $"{chance:0.#}% chance on crit for a {def.RadiusMeters:0.#}m dark fang burst ({mult:0.#}x ATK) & +{HealFractionAt(def, s) * 100f:0.#}% HP (once every {cd:0.#}s).",
            RuneId.ChainLightning => $"{chance:0.#}% chance on hit to arc radiant lightning across up to {ExtraCountAt(def, s)} foes (10m) for {mult:0.#}x ATK (once every {cd:0.#}s).",
            RuneId.ExecutionersMark => $"{chance:0.#}% chance to blast a foe at 40% HP or less, hitting {def.RadiusMeters:0.#}m for {mult:0.#}x ATK (once every {cd:0.#}s).",
            RuneId.PrimalEcho => $"SBA hits unleash an {def.RadiusMeters:0.#}m supernova ({mult:0.#}x ATK) & +{SummonGaugeAt(def, s) * 100f:0.#}% Summon Gauge (once every {cd:0.#}s).",
            RuneId.BerserkersHeart => $"{chance:0.#}% chance on hit, while at 55% HP or less, for {mult:0.#}x ATK ({def.RadiusMeters:0.#}m) & +{HealFractionAt(def, s) * 100f:0.#}% HP (once every {cd:0.#}s).",
            RuneId.GlacialNova => $"Auto-pulses every {cd:0.#}s when a foe is within 7m: {def.RadiusMeters:0.#}m nova ({mult:0.#}x ATK) + Glaciate.",
            RuneId.ReapersHarvest => $"{chance:0.#}% chance when a foe dies within 14m to blast {def.RadiusMeters:0.#}m for {mult:0.#}x ATK (once every {cd:0.#}s).",
            RuneId.AstralOverdrive => $"Every {ExtraCountAt(def, s)} hits landed, blast {def.RadiusMeters:0.#}m for {mult:0.#}x ATK & heal {HealFractionAt(def, s) * 100f:0.#}% HP (once every {cd:0.#}s).",
            RuneId.AdamantBulwark => $"+{BulwarkBaseDefAt(s):0.#}% DEF; each hit taken adds +{BulwarkDefPerHitAt(s):0.#}% DEF (max +{BulwarkMaxStackDefAt(s):0.#}%); {chance:0.#}% chance to cut incoming DMG by {BulwarkDamageCutAt(s) * 100f:0.#}% (once every {cd:0.#}s).",
            _ => def.ShortRule
        };
    }

    public static ShopEffectLine[] BuildEffects(RuneDefinition def, int currentStars, int nextStars)
    {
        var lines = new List<ShopEffectLine>(5);
        string Cur(string text) => currentStars <= 0 ? "New" : text;

        if (def.Id == RuneId.AdamantBulwark)
        {
            int curS = Math.Max(1, currentStars);
            lines.Add(new ShopEffectLine("Base DEF", Cur($"+{BulwarkBaseDefAt(curS):0.#}%"), $"+{BulwarkBaseDefAt(nextStars):0.#}%"));
            lines.Add(new ShopEffectLine("DEF / Hit Taken", Cur($"+{BulwarkDefPerHitAt(curS):0.#}% (max +{BulwarkMaxStackDefAt(curS):0.#}%)"), $"+{BulwarkDefPerHitAt(nextStars):0.#}% (max +{BulwarkMaxStackDefAt(nextStars):0.#}%)"));
            lines.Add(new ShopEffectLine("Guard Cut", Cur($"{ChanceAt(def, curS):0.#}%: -{BulwarkDamageCutAt(curS) * 100f:0.#}% DMG"), $"{ChanceAt(def, nextStars):0.#}%: -{BulwarkDamageCutAt(nextStars) * 100f:0.#}% DMG"));
            lines.Add(new ShopEffectLine("Guard Cooldown", Cur($"{CooldownAt(def, curS):0.#}s"), $"{CooldownAt(def, nextStars):0.#}s"));
            return lines.ToArray();
        }

        if (def.BaseChancePercent < 100f || def.ChancePerStar > 0f)
        {
            lines.Add(new ShopEffectLine(
                "Chance",
                Cur($"{ChanceAt(def, Math.Max(1, currentStars)):0.#}%"),
                $"{ChanceAt(def, nextStars):0.#}%"));
        }
        if (def.Id == RuneId.AstralOverdrive)
        {
            lines.Add(new ShopEffectLine(
                "Hits Required",
                Cur($"{ExtraCountAt(def, Math.Max(1, currentStars))} hits"),
                $"{ExtraCountAt(def, nextStars)} hits"));
        }
        else if (def.Id == RuneId.ChainLightning)
        {
            lines.Add(new ShopEffectLine(
                "Arc Targets",
                Cur($"{ExtraCountAt(def, Math.Max(1, currentStars))}"),
                $"{ExtraCountAt(def, nextStars)}"));
        }

        if (def.Id == RuneId.TempestSurge)
        {
            int curS = Math.Max(1, currentStars);
            lines.Add(new ShopEffectLine(
                "Cyclone Hit",
                Cur($"{AtkMultAt(def, curS):0.#}x ATK, 6 hits"),
                $"{AtkMultAt(def, nextStars):0.#}x ATK, 6 hits"));
        }
        else
        {
            lines.Add(new ShopEffectLine(
                "Blast Power",
                Cur($"{AtkMultAt(def, Math.Max(1, currentStars)):0.#}x ATK"),
                $"{AtkMultAt(def, nextStars):0.#}x ATK"));
        }

        if (def.BaseHealFraction > 0f)
        {
            lines.Add(new ShopEffectLine(
                "Heal",
                Cur($"{HealFractionAt(def, Math.Max(1, currentStars)) * 100f:0.#}% HP"),
                $"{HealFractionAt(def, nextStars) * 100f:0.#}% HP"));
        }
        if (def.BaseSummonGauge > 0f)
        {
            lines.Add(new ShopEffectLine(
                "Summon Gauge",
                Cur($"+{SummonGaugeAt(def, Math.Max(1, currentStars)) * 100f:0.#}%"),
                $"+{SummonGaugeAt(def, nextStars) * 100f:0.#}%"));
        }

        lines.Add(new ShopEffectLine(
            "Cooldown",
            Cur($"{CooldownAt(def, Math.Max(1, currentStars)):0.#}s"),
            $"{CooldownAt(def, nextStars):0.#}s"));

        return lines.ToArray();
    }
}

internal sealed class RuneLoadout
{
    private const int MaxPartyMembers = 4;
    private const int GlaciateStatusId = 1004;
    private const float GlaciateDurationSeconds = 3.0f;
    private const int MaxEventsPerTick = 64;
    private const int VisualWaitTicks = 10;
    private const int MaxPendingBlasts = 24;
    private const int MaxPendingChains = 8;
    private const int MaxPendingDotZones = 12;
    internal const int TempestTickIntervalTicks = 4; // 0.4s per cyclone tick
    internal const int TempestTotalTicks = 6;        // 2.4s sustained Furycane cyclone (6 ticks x 0.4s)
    private const int ChainHopStaggerTicks = 2; // 0.2s stagger between lightning hops
    private const int CueLifetime = 10;
    private const float ChainTargetVerifyRadius = 5.0f;
    private const float ChainFallbackSplashRadius = 3.5f;

    private readonly List<InstalledRune>[] _members =
    [
        new(RuneCatalog.MaxSlotsPerMember),
        new(RuneCatalog.MaxSlotsPerMember),
        new(RuneCatalog.MaxSlotsPerMember),
        new(RuneCatalog.MaxSlotsPerMember),
    ];

    private readonly CombatEvent[] _eventBuffer = new CombatEvent[MaxEventsPerTick];
    private readonly int[] _bulwarkProcBuffer = new int[16];
    private readonly int[] _overdriveHits = new int[MaxPartyMembers];
    private readonly float[] _bulwarkStackedDef = new float[MaxPartyMembers];
    private readonly List<PendingBlast> _pendingBlasts = new(MaxPendingBlasts);
    private readonly List<PendingChain> _pendingChains = new(MaxPendingChains);
    private readonly List<PendingDotZone> _pendingDotZones = new(MaxPendingDotZones);
    private readonly RuneCue[] _cues = new RuneCue[48];
    private int _nextCue;
    private uint _rng = 0x517cc1b7u;
    private RuneId[] _visitShelf = [];
    private int[] _visitOfferPurchases = [];
    private RuneShelfTag[] _visitShelfTags = [];
    private int _visitCounter;
    private RunRandom _mysteryRng = new(0x4F1E9B2D);
    private int _visitPurchasesUsed;
    private int _visitPurchaseLimit;
    private int _visitPerItemLimit = 1;
    private int _totalProcs;
    private bool _firstProcLogged;

    public int TotalProcs => _totalProcs;
    public bool FreeSandboxShop { get; set; }
    public Func<RuneId, bool>? IsRuneUnlocked { get; set; }
    public int VisitPurchasesUsed => _visitPurchasesUsed;
    public int VisitPurchaseLimit => FreeSandboxShop ? 0 : _visitPurchaseLimit;

    public void SetRuneStarsSandbox(int partySlot, RuneId id, int stars)
    {
        if ((uint)partySlot >= (uint)_members.Length) return;
        var list = _members[partySlot];
        int clamped = Math.Clamp(stars, 0, RuneCatalog.MaxStars);
        int idx = list.FindIndex(r => r.Id == id);
        if (clamped == 0)
        {
            if (idx >= 0) list.RemoveAt(idx);
            return;
        }
        if (idx >= 0)
        {
            list[idx].Stars = clamped;
            list[idx].NextReadyTick = 0;
        }
        else if (list.Count < RuneCatalog.MaxSlotsPerMember)
        {
            list.Add(new InstalledRune(id, clamped));
        }
    }

    public void ResetAllCooldowns()
    {
        for (int m = 0; m < _members.Length; m++)
            foreach (var r in _members[m])
                r.NextReadyTick = 0;
    }

    public void ClearPartySlot(int partySlot)
    {
        if ((uint)partySlot >= (uint)_members.Length) return;
        _members[partySlot].Clear();
        _overdriveHits[partySlot] = 0;
        _bulwarkStackedDef[partySlot] = 0f;
    }

    public float GetBulwarkTotalDefBonus(int partySlot)
    {
        if ((uint)partySlot >= (uint)_members.Length) return 0f;
        int stars = GetStars(partySlot, RuneId.AdamantBulwark);
        if (stars <= 0) return 0f;
        return RuneCatalog.BulwarkBaseDefAt(stars) + Math.Min(_bulwarkStackedDef[partySlot], RuneCatalog.BulwarkMaxStackDefAt(stars));
    }

    public void PopulateMemberMods(Span<PartyMemberRuntimeMods> mods)
    {
        int n = Math.Min(mods.Length, _members.Length);
        for (int slot = 0; slot < n; slot++)
        {
            int bulwarkStars = GetStars(slot, RuneId.AdamantBulwark);
            if (bulwarkStars <= 0) continue;
            var def = RuneCatalog.Get(RuneId.AdamantBulwark);
            float baseDef = RuneCatalog.BulwarkBaseDefAt(bulwarkStars);
            float stacked = Math.Min(_bulwarkStackedDef[slot], RuneCatalog.BulwarkMaxStackDefAt(bulwarkStars));
            int cdTicks = Math.Max(2, (int)Math.Ceiling(RuneCatalog.CooldownAt(def, bulwarkStars) * RunDirector.TicksPerSecond));
            var cur = mods[slot];
            mods[slot] = cur with
            {
                DefBonus = cur.DefBonus + baseDef + stacked,
                DefCapCeiling = Math.Max(cur.DefCapCeiling, 62f),
                BulwarkChancePercent = RuneCatalog.ChanceAt(def, bulwarkStars),
                BulwarkReductionFraction = RuneCatalog.BulwarkDamageCutAt(bulwarkStars),
                BulwarkCooldownTicks = cdTicks
            };
        }
    }

    public int GetProcCount(int partySlot, RuneId id)
    {
        if ((uint)partySlot >= (uint)_members.Length) return 0;
        foreach (var r in _members[partySlot])
            if (r.Id == id) return r.Procs;
        return 0;
    }

    internal long DamageDealt { get; private set; }

    public void Reset()
    {
        DamageDealt = 0;
        for (int i = 0; i < _members.Length; i++)
        {
            _members[i].Clear();
            _overdriveHits[i] = 0;
            _bulwarkStackedDef[i] = 0f;
        }
        _visitShelf = [];
        _visitOfferPurchases = [];
        _visitShelfTags = [];
        _visitCounter = 0;
        _mysteryRng = new RunRandom(0x4F1E9B2D);
        _visitPurchasesUsed = 0;
        _visitPurchaseLimit = 0;
        _visitPerItemLimit = 1;
        _pendingBlasts.Clear();
        _pendingChains.Clear();
        _pendingDotZones.Clear();
        Array.Clear(_cues);
        _nextCue = 0;
        _totalProcs = 0;
        _firstProcLogged = false;
    }

    public int EquippedCount(int partySlot) =>
        (uint)partySlot < (uint)_members.Length ? _members[partySlot].Count : 0;

    public int GetStars(int partySlot, RuneId id)
    {
        if ((uint)partySlot >= (uint)_members.Length) return 0;
        foreach (var rune in _members[partySlot])
            if (rune.Id == id) return rune.Stars;
        return 0;
    }

    /// <summary>Rolls 4 unique Runes for a Sierokarte visit, favoring upgradeable owned Runes so players can build toward 5★.</summary>
    public void RollVisitShelf(RunRandom random, int partyCount, int bonusVisitPurchases = 0, int maxPurchasesPerItem = 1)
    {
        int count = Math.Clamp(partyCount, 1, MaxPartyMembers);
        var upgradeable = new List<RuneId>(RuneCatalog.All.Length);
        var others = new List<RuneId>(RuneCatalog.All.Length);

        foreach (var def in RuneCatalog.All)
        {
            if (!FreeSandboxShop && IsRuneUnlocked is not null && !IsRuneUnlocked(def.Id))
                continue;
            bool anyUpgradeable = false;
            bool allMaxed = true;
            for (int m = 0; m < count; m++)
            {
                int stars = GetStars(m, def.Id);
                if (stars is > 0 and < RuneCatalog.MaxStars) anyUpgradeable = true;
                if (stars < RuneCatalog.MaxStars) allMaxed = false;
            }
            if (allMaxed) continue;
            if (anyUpgradeable) upgradeable.Add(def.Id);
            else others.Add(def.Id);
        }

        Shuffle(upgradeable, random);
        Shuffle(others, random);

        var shelf = new List<RuneId>(RuneCatalog.OffersPerVisit);
        // Up to 2 upgrade offers when owned runes are below 5★, rest fresh Runes from the 12-rune pool.
        int wantUpgrades = Math.Min(2, upgradeable.Count);
        for (int i = 0; i < wantUpgrades && shelf.Count < RuneCatalog.OffersPerVisit; i++)
            shelf.Add(upgradeable[i]);
        for (int i = 0; i < others.Count && shelf.Count < RuneCatalog.OffersPerVisit; i++)
            shelf.Add(others[i]);
        for (int i = wantUpgrades; i < upgradeable.Count && shelf.Count < RuneCatalog.OffersPerVisit; i++)
            shelf.Add(upgradeable[i]);

        // If every member somehow maxed every unlocked rune, show up to 4 unlocked showcase entries (marked MAX).
        if (shelf.Count == 0)
        {
            for (int i = 0; i < RuneCatalog.All.Length && shelf.Count < RuneCatalog.OffersPerVisit; i++)
            {
                var candidate = RuneCatalog.All[i].Id;
                if (!FreeSandboxShop && IsRuneUnlocked is not null && !IsRuneUnlocked(candidate))
                    continue;
                shelf.Add(candidate);
            }
        }

        _visitShelf = shelf.ToArray();
        _visitOfferPurchases = new int[_visitShelf.Length];
        _visitPurchasesUsed = 0;
        _visitPurchaseLimit = FreeSandboxShop ? 0 : RuneCatalog.VisitPurchaseLimitForParty(count) + Math.Max(0, bonusVisitPurchases);
        _visitPerItemLimit = FreeSandboxShop ? 0 : Math.Max(1, maxPurchasesPerItem);
        _visitShelfTags = new RuneShelfTag[_visitShelf.Length];
        _visitCounter++;
        if (!FreeSandboxShop && _visitShelf.Length >= 2)
        {
            uint h = unchecked((uint)_visitCounter * 0x9e3779b9u ^ (uint)count * 0x85ebca6bu);
            h ^= h >> 16;
            h *= 0x85ebca6bu;
            h ^= h >> 13;
            h *= 0xc2b2ae35u;
            h ^= h >> 16;
            _visitShelfTags[_visitShelf.Length - 1] = (h & 1u) == 0 ? RuneShelfTag.Discount25 : RuneShelfTag.Mystery50;
        }
    }

    private RuneShelfTag ShelfTagAt(int offerIndex) =>
        (uint)offerIndex < (uint)_visitShelfTags.Length ? _visitShelfTags[offerIndex] : RuneShelfTag.Normal;

    private List<RuneId> EligibleMysteryPool(int partySlot)
    {
        var pool = new List<RuneId>(RuneCatalog.All.Length);
        var list = _members[partySlot];
        for (int i = 0; i < RuneCatalog.All.Length; i++)
        {
            var id = RuneCatalog.All[i].Id;
            if (!FreeSandboxShop && IsRuneUnlocked is not null && !IsRuneUnlocked(id))
                continue;
            int curStars = GetStars(partySlot, id);
            if (curStars >= RuneCatalog.MaxStars) continue;
            if (curStars > 0 || list.Count < RuneCatalog.MaxSlotsPerMember)
                pool.Add(id);
        }
        return pool;
    }

    private long EffectiveOfferPrice(int offerIndex, int nextStars)
    {
        if (FreeSandboxShop) return 0;
        return ShelfTagAt(offerIndex) switch
        {
            RuneShelfTag.Mystery50 => RuneCatalog.MysterySigilFlatPrice,
            RuneShelfTag.Discount25 => (long)Math.Round(RuneCatalog.PriceForStar(nextStars) * 0.75),
            _ => RuneCatalog.PriceForStar(nextStars),
        };
    }

    public bool TryPurchaseOffer(int partySlot, int offerIndex, IGameBridge game, out string message, out int messageKind)
    {
        messageKind = 2;
        if ((uint)partySlot >= (uint)_members.Length)
        {
            message = "Invalid party member.";
            return false;
        }
        if ((uint)offerIndex >= (uint)_visitShelf.Length)
        {
            message = "Invalid Rune offer.";
            return false;
        }
        if (_visitPerItemLimit > 0 && _visitOfferPurchases[offerIndex] >= _visitPerItemLimit)
        {
            message = _visitPerItemLimit > 1
                ? $"Item stock depleted ({_visitOfferPurchases[offerIndex]}/{_visitPerItemLimit} this visit)."
                : "Already purchased on this visit.";
            return false;
        }
        int effectiveLimit = FreeSandboxShop ? 0 : _visitPurchaseLimit;
        if (effectiveLimit > 0 && _visitPurchasesUsed >= effectiveLimit)
        {
            message = $"Visit limit reached ({_visitPurchasesUsed}/{effectiveLimit} purchases this meetup).";
            return false;
        }

        var shelfTag = ShelfTagAt(offerIndex);
        if (shelfTag == RuneShelfTag.Mystery50)
        {
            var pool = EligibleMysteryPool(partySlot);
            if (pool.Count == 0)
            {
                message = "This member has no Runes left to improve.";
                return false;
            }
            long mysteryPrice = FreeSandboxShop ? 0 : RuneCatalog.MysterySigilFlatPrice;
            if (!FreeSandboxShop)
            {
                long rupies = game.GetNativeRupies();
                if (rupies < mysteryPrice)
                {
                    message = $"Not enough Rupies ({mysteryPrice:N0} required).";
                    return false;
                }
                if (!game.TrySpendNativeRupies(mysteryPrice))
                {
                    message = "Rupie wallet unavailable.";
                    return false;
                }
            }
            var chosen = pool[_mysteryRng.Next(pool.Count)];
            var chosenDef = RuneCatalog.Get(chosen);
            var memberList = _members[partySlot];
            int chosenIdx = -1;
            for (int i = 0; i < memberList.Count; i++)
            {
                if (memberList[i].Id == chosen) { chosenIdx = i; break; }
            }
            int chosenStars;
            if (chosenIdx >= 0)
            {
                chosenStars = memberList[chosenIdx].Stars + 1;
                memberList[chosenIdx].Stars = chosenStars;
            }
            else
            {
                chosenStars = 1;
                memberList.Add(new InstalledRune(chosen, 1));
            }
            _visitOfferPurchases[offerIndex]++;
            _visitPurchasesUsed++;
            messageKind = 1;
            string unsealed = chosenIdx >= 0 ? $"{chosenDef.Name} to {chosenStars}★" : $"{chosenDef.Name} (1★)";
            message = FreeSandboxShop
                ? $"Unsealed {unsealed} [Sandbox Free]!"
                : $"Unsealed {unsealed} for {mysteryPrice:N0} Rupies!";
            return true;
        }

        var id = _visitShelf[offerIndex];
        var def = RuneCatalog.Get(id);
        if (!FreeSandboxShop && IsRuneUnlocked is not null && !IsRuneUnlocked(id))
        {
            message = $"{def.Name} is locked.";
            return false;
        }
        var list = _members[partySlot];
        int existingIdx = -1;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Id == id) { existingIdx = i; break; }
        }

        int currentStars = existingIdx >= 0 ? list[existingIdx].Stars : 0;
        if (currentStars >= RuneCatalog.MaxStars)
        {
            message = $"{def.Name} is already 5★ on this member.";
            return false;
        }
        if (existingIdx < 0 && list.Count >= RuneCatalog.MaxSlotsPerMember)
        {
            message = $"All {RuneCatalog.MaxSlotsPerMember} Rune slots are full on this member.";
            return false;
        }

        int nextStars = currentStars + 1;
        long price = EffectiveOfferPrice(offerIndex, nextStars);
        if (!FreeSandboxShop)
        {
            long rupies = game.GetNativeRupies();
            if (rupies < price)
            {
                message = $"Not enough Rupies ({price:N0} required).";
                return false;
            }
            if (!game.TrySpendNativeRupies(price))
            {
                message = "Rupie wallet unavailable.";
                return false;
            }
        }

        if (existingIdx >= 0)
            list[existingIdx].Stars = nextStars;
        else
            list.Add(new InstalledRune(id, nextStars));

        _visitOfferPurchases[offerIndex]++;
        _visitPurchasesUsed++;
        messageKind = 1;
        string discountSuffix = shelfTag == RuneShelfTag.Discount25 ? " [-25%]" : "";
        message = FreeSandboxShop
            ? (currentStars == 0 ? $"Installed {def.Name} (1★) [Sandbox Free]!" : $"Upgraded {def.Name} to {nextStars}★ [Sandbox Free]!")
            : (currentStars == 0
                ? $"Installed {def.Name} (1★) for {price:N0} Rupies!{discountSuffix}"
                : $"Upgraded {def.Name} to {nextStars}★ for {price:N0} Rupies!{discountSuffix}");
        return true;
    }

    public PartyMemberRunesView[] BuildPartyViews(GameFrame frame, int currentTick = 0)
    {
        int count = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, MaxPartyMembers);
        var views = new PartyMemberRunesView[count];
        for (int i = 0; i < count; i++)
        {
            string name = ResolveMemberName(frame, i);
            var list = _members[i];
            var runes = new RuneSlotView[list.Count];
            for (int r = 0; r < list.Count; r++)
            {
                var inst = list[r];
                var def = RuneCatalog.Get(inst.Id);
                float cdTotal = RuneCatalog.CooldownAt(def, inst.Stars);
                float cdRem = currentTick > 0 && inst.NextReadyTick > currentTick
                    ? (inst.NextReadyTick - currentTick) / (float)RunDirector.TicksPerSecond
                    : 0f;
                runes[r] = new RuneSlotView(
                    def.Id,
                    def.Name,
                    def.Category,
                    RuneCatalog.SigilSpriteFor(def, inst.Stars),
                    def.SkillSprite,
                    inst.Stars,
                    RuneCatalog.FormatDescription(def, inst.Stars),
                    def.TriggerLabel,
                    $"{cdTotal:0.#}s cooldown",
                    RuneCatalog.BuildEffects(def, inst.Stars, inst.Stars),
                    CooldownRemaining: cdRem,
                    CooldownTotal: cdTotal,
                    ProcCount: inst.Procs);
            }
            views[i] = new PartyMemberRunesView(i, name, list.Count, RuneCatalog.MaxSlotsPerMember, runes);
        }
        return views;
    }

    public SierokarteShopState BuildShopState(int shopId, GameFrame frame, int selectedPartySlot, string message, int messageKind)
    {
        var party = BuildPartyViews(frame);
        int slot = Math.Clamp(selectedPartySlot, 0, Math.Max(0, party.Length - 1));
        long rupies = frame.NativeRupies;
        int effectiveLimit = FreeSandboxShop ? 0 : _visitPurchaseLimit;
        bool visitLimitReached = effectiveLimit > 0 && _visitPurchasesUsed >= effectiveLimit;
        var offers = new RuneOfferView[_visitShelf.Length];
        for (int i = 0; i < _visitShelf.Length; i++)
        {
            var id = _visitShelf[i];
            var def = RuneCatalog.Get(id);
            int curStars = GetStars(slot, id);
            int boughtCount = _visitOfferPurchases[i];
            bool stockDepleted = _visitPerItemLimit > 0 && boughtCount >= _visitPerItemLimit;
            var shelfTag = ShelfTagAt(i);
            if (shelfTag == RuneShelfTag.Mystery50)
            {
                var pool = EligibleMysteryPool(slot);
                long mysteryPrice = FreeSandboxShop ? 0 : RuneCatalog.MysterySigilFlatPrice;
                bool mysteryAffordable = FreeSandboxShop || rupies >= mysteryPrice;
                bool mysteryCanInstall = !stockDepleted && !visitLimitReached && pool.Count > 0 && mysteryAffordable;
                string? mysteryBlockReason = stockDepleted ? "Purchased"
                    : visitLimitReached ? "Visit Limit Reached"
                    : pool.Count == 0 ? "No Runes Left"
                    : !mysteryAffordable ? "Not Enough Rupies"
                    : null;
                offers[i] = new RuneOfferView(
                    OfferIndex: i,
                    Id: id,
                    Name: "Mystery Sealed Sigil",
                    Category: "Mystery",
                    SigilSprite: RuneCatalog.SigilSpriteFor(def, 1),
                    SkillSprite: def.SkillSprite,
                    CurrentStars: 0,
                    NextStars: 1,
                    PriceRupies: mysteryPrice,
                    Affordable: mysteryAffordable,
                    CanInstall: mysteryCanInstall,
                    BlockReason: mysteryBlockReason,
                    TriggerLabel: "Sealed Sigil",
                    CooldownText: "Random +1★",
                    Description: "Holds 1 random Rune: a new one, or +1★ on one this member already has. Never a Rune that is already at 5★.",
                    Effects: [],
                    ShelfTag: RuneShelfTag.Mystery50,
                    MysteryPoolText: pool.Count > 0 ? $"1 of {pool.Count} Runes ({100f / pool.Count:0.#}% each)" : "Every Rune is at 5★",
                    PurchaseCount: boughtCount,
                    MaxPurchasesPerItem: Math.Max(1, _visitPerItemLimit));
                continue;
            }
            bool maxed = curStars >= RuneCatalog.MaxStars;
            bool slotsFull = curStars == 0 && _members[slot].Count >= RuneCatalog.MaxSlotsPerMember;
            int nextStars = maxed ? RuneCatalog.MaxStars : curStars + 1;
            long price = maxed ? 0 : EffectiveOfferPrice(i, nextStars);
            bool affordable = !maxed && (FreeSandboxShop || rupies >= price);
            bool canInstall = !stockDepleted && !visitLimitReached && !maxed && !slotsFull && affordable;
            string? blockReason = stockDepleted ? "Purchased"
                : visitLimitReached ? "Visit Limit Reached"
                : maxed ? "Max 5★"
                : slotsFull ? $"Slots Full ({RuneCatalog.MaxSlotsPerMember}/{RuneCatalog.MaxSlotsPerMember})"
                : !affordable ? "Not Enough Rupies"
                : null;

            offers[i] = new RuneOfferView(
                OfferIndex: i,
                Id: id,
                Name: def.Name,
                Category: def.Category,
                SigilSprite: RuneCatalog.SigilSpriteFor(def, nextStars),
                SkillSprite: def.SkillSprite,
                CurrentStars: curStars,
                NextStars: nextStars,
                PriceRupies: price,
                Affordable: affordable,
                CanInstall: canInstall,
                BlockReason: blockReason,
                TriggerLabel: def.TriggerLabel,
                CooldownText: $"{RuneCatalog.CooldownAt(def, nextStars):0.#}s cooldown",
                Description: RuneCatalog.FormatDescription(def, nextStars),
                Effects: RuneCatalog.BuildEffects(def, curStars, nextStars),
                ShelfTag: shelfTag,
                PurchaseCount: boughtCount,
                MaxPurchasesPerItem: Math.Max(1, _visitPerItemLimit));
        }

        return new SierokarteShopState(
            ShopId: shopId,
            NativeRupies: rupies,
            UsingRealRupies: frame.HasNativeRupies,
            SelectedPartySlot: slot,
            Party: party,
            Offers: offers,
            Message: message,
            MessageKind: messageKind,
            VisitPurchasesUsed: _visitPurchasesUsed,
            VisitPurchaseLimit: effectiveLimit);
    }

    public void ProcessCombat(
        IGameBridge game,
        GameFrame frame,
        Progression progression,
        ReadOnlySpan<LiveEnemy> live,
        ReadOnlySpan<DefeatedEnemy> deaths,
        int tick,
        Action<string> log)
    {
        int drained = game.DrainCombatEvents(_eventBuffer);
        ProcessCombatEvents(game, frame, progression, live, deaths, _eventBuffer.AsSpan(0, drained), tick, log);
    }

    public void ProcessCombatEvents(
        IGameBridge game,
        GameFrame frame,
        Progression progression,
        ReadOnlySpan<LiveEnemy> live,
        ReadOnlySpan<DefeatedEnemy> deaths,
        ReadOnlySpan<CombatEvent> events,
        int tick,
        Action<string> log)
    {
        if (!game.CanDamage || !frame.CombatAllowed)
            return;

        // Resolve due Rune VFX detonations, cyclone DoT ticks, and chain hops before processing new events.
        ResolvePendingEffects(game, live, tick);

        // Drain live pre-HP Adamant Bulwark Guard procs fired inside ExPlDamage::vt[15] (0x1409b4b40)
        // so the Phalanx shield VFX spawns and HUD cooldown updates immediately.
        int bulwarkProcs = game.DrainBulwarkGuardProcs(_bulwarkProcBuffer);
        for (int bp = 0; bp < bulwarkProcs; bp++)
        {
            int slot = _bulwarkProcBuffer[bp];
            if ((uint)slot >= (uint)_members.Length) continue;
            var equipped = _members[slot];
            for (int r = 0; r < equipped.Count; r++)
            {
                var inst = equipped[r];
                if (inst.Id != RuneId.AdamantBulwark) continue;
                var def = RuneCatalog.Get(RuneId.AdamantBulwark);
                float cdSeconds = RuneCatalog.CooldownAt(def, inst.Stars);
                inst.NextReadyTick = tick + Math.Max(2, (int)Math.Ceiling(cdSeconds * RunDirector.TicksPerSecond));
                inst.Procs++;
                _totalProcs++;
                var member = ResolveMemberInfo(frame, slot);
                if (Encounters.ValidPosition(member.Position))
                    game.SpawnSpellEffect(MarkerKind.RuneAdamantBulwark, member.Position, 3.5f, 1f, 1, playSound: true);
                break;
            }
        }

        for (int e = 0; e < events.Length; e++)
        {
            var ev = events[e];
            if ((uint)ev.PartySlot >= (uint)_members.Length) continue;
            var equipped = _members[ev.PartySlot];
            if (equipped.Count == 0) continue;

            var member = ResolveMemberInfo(frame, ev.PartySlot);
            int memberAtk = Math.Max(1, member.Attack > 0 ? member.Attack : frame.PlayerAttack);
            Vector3 site = Encounters.ValidPosition(ev.TargetPosition) ? ev.TargetPosition
                : Encounters.ValidPosition(ev.MemberPosition) ? ev.MemberPosition
                : member.Position;

            bool isAttackHit = ev.Kind is CombatEventKind.Hit or CombatEventKind.CritHit or CombatEventKind.SkillHit or CombatEventKind.SbaHit;
            bool isCritHit = ev.Kind == CombatEventKind.CritHit || ev.IsCrit;
            if (isAttackHit)
                _overdriveHits[ev.PartySlot]++;

            for (int r = 0; r < equipped.Count; r++)
            {
                var inst = equipped[r];
                var def = RuneCatalog.Get(inst.Id);

                // Adamant Bulwark stacking DEF triggers on EVERY hit taken (independent of Guard proc cooldown).
                if (inst.Id == RuneId.AdamantBulwark)
                {
                    if (ev.Kind == CombatEventKind.Damaged)
                    {
                        float maxStack = RuneCatalog.BulwarkMaxStackDefAt(inst.Stars);
                        _bulwarkStackedDef[ev.PartySlot] = Math.Min(maxStack, _bulwarkStackedDef[ev.PartySlot] + RuneCatalog.BulwarkDefPerHitAt(inst.Stars));
                        // Fallback trigger path for synthetic sandbox/test Damaged events when ExPlDamage::vt[15] did not fire natively.
                        if (tick >= inst.NextReadyTick && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                        {
                            float cdSeconds = RuneCatalog.CooldownAt(def, inst.Stars);
                            inst.NextReadyTick = tick + Math.Max(2, (int)Math.Ceiling(cdSeconds * RunDirector.TicksPerSecond));
                            inst.Procs++;
                            _totalProcs++;
                            if (Encounters.ValidPosition(member.Position))
                                game.SpawnSpellEffect(MarkerKind.RuneAdamantBulwark, member.Position, 3.5f, 1f, 1, playSound: true);
                        }
                    }
                    continue;
                }

                if (tick < inst.NextReadyTick) continue;
                switch (inst.Id)
                {
                    case RuneId.ExplosiveCounter:
                        if (ev.Kind == CombatEventKind.Damaged && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                            QueueBlast(game, frame, def, inst, ev.PartySlot, member.Position, memberAtk, progression, tick, delayedHealFraction: 0f, log);
                        break;
                    case RuneId.AegisPulse:
                        if (ev.Kind == CombatEventKind.Damaged && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                        {
                            // Defensive barrier heals immediately on hit taken; frost counter-blast + Glaciate detonate on the frost burst frame.
                            if (QueueBlast(game, frame, def, inst, ev.PartySlot, member.Position, memberAtk, progression, tick, delayedHealFraction: 0f, log))
                                game.HealPartyMember(ev.PartySlot, RuneCatalog.HealFractionAt(def, inst.Stars));
                        }
                        break;
                    case RuneId.CrimsonRetribution:
                        if (isCritHit && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                            QueueBlast(game, frame, def, inst, ev.PartySlot, site, memberAtk, progression, tick, delayedHealFraction: 0f, log);
                        break;
                    case RuneId.SiphoningFang:
                        if (isCritHit && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                            QueueBlast(game, frame, def, inst, ev.PartySlot, site, memberAtk, progression, tick, delayedHealFraction: RuneCatalog.HealFractionAt(def, inst.Stars), log);
                        break;
                    case RuneId.TempestSurge:
                        if (ev.Kind == CombatEventKind.SkillHit && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                            QueueDotZone(game, frame, def, inst, ev.PartySlot, site, memberAtk, progression, tick, log);
                        break;
                    case RuneId.PrimalEcho:
                        if (ev.Kind == CombatEventKind.SbaHit)
                        {
                            // Summon Gauge boost fires immediately on SBA; 11m radiant supernova detonates on Sandalphon's explosion frame.
                            if (QueueBlast(game, frame, def, inst, ev.PartySlot, site, memberAtk, progression, tick, delayedHealFraction: 0f, log))
                                game.AddSummonGaugeFraction(RuneCatalog.SummonGaugeAt(def, inst.Stars));
                        }
                        break;
                    case RuneId.ChainLightning:
                        if (isAttackHit && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                            QueueChainArc(game, frame, def, inst, ev.PartySlot, site, memberAtk, progression, live, tick, log);
                        break;
                    case RuneId.ExecutionersMark:
                        if (isAttackHit
                            && HasEnemyWithin(game, live, site, 6.0f, 0.40f)
                            && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                            QueueBlast(game, frame, def, inst, ev.PartySlot, site, memberAtk, progression, tick, delayedHealFraction: 0f, log);
                        break;
                    case RuneId.BerserkersHeart:
                        if (isAttackHit
                            && member.MaxHitPoints > 0 && member.HitPoints * 100 <= member.MaxHitPoints * 55
                            && RollChance(RuneCatalog.ChanceAt(def, inst.Stars)))
                            QueueBlast(game, frame, def, inst, ev.PartySlot, member.Position, memberAtk, progression, tick, delayedHealFraction: RuneCatalog.HealFractionAt(def, inst.Stars), log);
                        break;
                    case RuneId.AstralOverdrive:
                        if (isAttackHit)
                        {
                            int needed = RuneCatalog.ExtraCountAt(def, inst.Stars);
                            if (_overdriveHits[ev.PartySlot] >= needed)
                            {
                                if (QueueBlast(game, frame, def, inst, ev.PartySlot, site, memberAtk, progression, tick, delayedHealFraction: RuneCatalog.HealFractionAt(def, inst.Stars), log))
                                    _overdriveHits[ev.PartySlot] = 0;
                            }
                        }
                        break;
                }
            }
        }

        // Periodic Glacial Nova + On-KO Reaper's Harvest per party member.
        int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, MaxPartyMembers);
        for (int slot = 0; slot < partyCount; slot++)
        {
            var equipped = _members[slot];
            if (equipped.Count == 0) continue;
            var member = ResolveMemberInfo(frame, slot);
            if (!member.Alive || !Encounters.ValidPosition(member.Position)) continue;
            int memberAtk = Math.Max(1, member.Attack > 0 ? member.Attack : frame.PlayerAttack);

            for (int r = 0; r < equipped.Count; r++)
            {
                var inst = equipped[r];
                if (tick < inst.NextReadyTick) continue;
                var def = RuneCatalog.Get(inst.Id);

                if (inst.Id == RuneId.GlacialNova && !live.IsEmpty && HasEnemyWithin(game, live, member.Position, 7.0f))
                {
                    QueueBlast(game, frame, def, inst, slot, member.Position, memberAtk, progression, tick, delayedHealFraction: 0f, log);
                }
                else if (inst.Id == RuneId.ReapersHarvest && !deaths.IsEmpty)
                {
                    for (int d = 0; d < deaths.Length; d++)
                    {
                        float ddx = deaths[d].Position.X - member.Position.X;
                        float ddz = deaths[d].Position.Z - member.Position.Z;
                        if (ddx * ddx + ddz * ddz > 14f * 14f) continue;
                        if (!RollChance(RuneCatalog.ChanceAt(def, inst.Stars))) continue;
                        QueueBlast(game, frame, def, inst, slot, deaths[d].Position, memberAtk, progression, tick, delayedHealFraction: 0f, log);
                        break;
                    }
                }
            }
        }
    }

    // A cooldown records an admitted attack, not a request rejected by a full queue.
    // VFX availability is independent: an accepted impact still resolves without visuals.
    private void CommitAttackProc(RuneDefinition def, InstalledRune inst, int tick)
    {
        float cdSeconds = RuneCatalog.CooldownAt(def, inst.Stars);
        inst.NextReadyTick = tick + Math.Max(2, (int)Math.Ceiling(cdSeconds * RunDirector.TicksPerSecond));
        inst.Procs++;
        _totalProcs++;
    }

    private bool QueueBlast(
        IGameBridge game,
        GameFrame frame,
        RuneDefinition def,
        InstalledRune inst,
        int partySlot,
        Vector3 center,
        int memberAtk,
        Progression progression,
        int tick,
        float delayedHealFraction,
        Action<string> log)
    {
        if (!Encounters.ValidPosition(center) || _pendingBlasts.Count >= MaxPendingBlasts) return false;
        int dmg = ComputeRuneDamage(frame, memberAtk, def, inst.Stars, progression);

        var marker = RuneCatalog.VfxMarkerFor(def.Id);
        int tier = RuneCatalog.VfxTierFor(def.Id, inst.Stars);
        int delayTicks = SpellScheduler.ImpactDelayTicks(marker, tier);
        var ticket = game.SpawnSpellEffect(marker, center, def.RadiusMeters, 1f, tier, playSound: true);
        int dueTick = ticket.State != SpellVisualState.Pending ? tick + delayTicks : 0;

        _pendingBlasts.Add(new PendingBlast(
            def.Id,
            marker,
            center,
            def.RadiusMeters,
            dmg,
            def.AppliesGlaciate,
            partySlot,
            delayedHealFraction,
            tick,
            delayTicks,
            ticket)
        { DueTick = dueTick });
        CommitAttackProc(def, inst, tick);

        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            log($"rune proc: {def.Name} ({inst.Stars}★) on slot={partySlot} vfx={marker} tier={tier} at ({center.X:0.0},{center.Z:0.0}) dmg={dmg} delay={delayTicks / 10f:0.0}s");
        }
        return true;
    }

    private void QueueDotZone(
        IGameBridge game,
        GameFrame frame,
        RuneDefinition def,
        InstalledRune inst,
        int partySlot,
        Vector3 center,
        int memberAtk,
        Progression progression,
        int tick,
        Action<string> log)
    {
        if (!Encounters.ValidPosition(center) || _pendingDotZones.Count >= MaxPendingDotZones) return;
        int perTickDmg = ComputeRuneDamage(frame, memberAtk, def, inst.Stars, progression, capScale: 0.30);

        var marker = RuneCatalog.VfxMarkerFor(def.Id);
        int tier = RuneCatalog.VfxTierFor(def.Id, inst.Stars);
        var ticket = game.SpawnSpellEffect(marker, center, def.RadiusMeters, 1f, tier, playSound: true);
        int startTick = ticket.State != SpellVisualState.Pending ? tick : 0;

        _pendingDotZones.Add(new PendingDotZone(
            marker,
            center,
            def.RadiusMeters,
            perTickDmg,
            tick,
            TempestTickIntervalTicks,
            TempestTotalTicks,
            ticket)
        { StartTick = startTick });
        CommitAttackProc(def, inst, tick);

        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            log($"rune proc: {def.Name} ({inst.Stars}★) on slot={partySlot} vfx={marker} cyclone 6x0.4s at ({center.X:0.0},{center.Z:0.0}) dmg/tick={perTickDmg}");
        }
    }

    private void QueueChainArc(
        IGameBridge game,
        GameFrame frame,
        RuneDefinition def,
        InstalledRune inst,
        int partySlot,
        Vector3 center,
        int memberAtk,
        Progression progression,
        ReadOnlySpan<LiveEnemy> live,
        int tick,
        Action<string> log)
    {
        if (!Encounters.ValidPosition(center) || live.IsEmpty) return;
        if (!TryPickNearestUnvisitedEnemy(game, live, center, def.RadiusMeters, visited: null, out var firstKey, out var firstPos))
            return;

        if (_pendingChains.Count >= MaxPendingChains)
            return;

        int maxTargets = RuneCatalog.ExtraCountAt(def, inst.Stars);
        int dmg = ComputeRuneDamage(frame, memberAtk, def, inst.Stars, progression);
        const int tier = 1;
        int delayTicks = SpellScheduler.ImpactDelayTicks(MarkerKind.RuneChainLightning, tier);
        var hops = new ChainHop[maxTargets];
        hops[0] = new ChainHop(firstKey, firstPos, tick)
        {
            Visual = game.SpawnSpellEffect(MarkerKind.RuneChainLightning, firstPos, ChainFallbackSplashRadius, 1f, tier, playSound: true)
        };
        if (hops[0].Visual!.State != SpellVisualState.Pending)
            hops[0].DueTick = tick + delayTicks;
        for (int h = 1; h < maxTargets; h++)
            hops[h] = new ChainHop(default, firstPos, tick + h * ChainHopStaggerTicks);

        var chain = new PendingChain(hops, def.RadiusMeters, dmg, delayTicks, firstPos);
        chain.VisitedKeys.Add(firstKey);
        _pendingChains.Add(chain);
        CommitAttackProc(def, inst, tick);

        if (!_firstProcLogged)
        {
            _firstProcLogged = true;
            log($"rune proc: {def.Name} ({inst.Stars}★) on slot={partySlot} vfx=RuneChainLightning hops<={maxTargets} at ({firstPos.X:0.0},{firstPos.Z:0.0}) dmg={dmg}");
        }
    }

    private void ResolvePendingEffects(IGameBridge game, ReadOnlySpan<LiveEnemy> live, int tick)
    {
        // 1. Standard elemental Rune blasts (Fire / Frost / Wind / Light / Dark).
        for (int b = 0; b < _pendingBlasts.Count;)
        {
            var blast = _pendingBlasts[b];
            if (blast.DueTick == 0)
            {
                if (blast.Visual.State == SpellVisualState.Pending && tick - blast.QueuedTick < VisualWaitTicks)
                {
                    b++;
                    continue;
                }
                if (blast.Visual.State == SpellVisualState.Pending)
                    blast.Visual.State = SpellVisualState.Unavailable;
                blast.DueTick = tick + blast.DelayTicks;
            }
            if (tick < blast.DueTick)
            {
                b++;
                continue;
            }

            _pendingBlasts.RemoveAt(b);
            ApplyBlastExplosion(game, live, blast, tick);
        }

        // 2. Staggered Chain Lightning Light-burst arcs.
        for (int c = 0; c < _pendingChains.Count;)
        {
            var chain = _pendingChains[c];
            bool anyOutstanding = false;
            for (int h = 0; h < chain.Hops.Length; h++)
            {
                var hop = chain.Hops[h];
                if (hop.Resolved) continue;

                if (hop.Visual is null)
                {
                    if (tick < hop.SpawnTick)
                    {
                        anyOutstanding = true;
                        continue;
                    }
                    if (!TryPickNearestUnvisitedEnemy(game, live, chain.LastHopPos, chain.ArcRange, chain.VisitedKeys, out var nextKey, out var nextPos))
                    {
                        for (int rest = h; rest < chain.Hops.Length; rest++)
                            chain.Hops[rest].Resolved = true;
                        break;
                    }
                    hop.TargetKey = nextKey;
                    hop.Position = nextPos;
                    chain.LastHopPos = nextPos;
                    chain.VisitedKeys.Add(nextKey);
                    hop.Visual = game.SpawnSpellEffect(MarkerKind.RuneChainLightning, nextPos, ChainFallbackSplashRadius, 1f, 1, playSound: false);
                    if (hop.Visual.State != SpellVisualState.Pending)
                        hop.DueTick = tick + chain.DelayTicks;
                    anyOutstanding = true;
                    continue;
                }

                if (hop.DueTick == 0)
                {
                    if (hop.Visual.State == SpellVisualState.Pending && tick - hop.SpawnTick < VisualWaitTicks)
                    {
                        anyOutstanding = true;
                        continue;
                    }
                    if (hop.Visual.State == SpellVisualState.Pending)
                        hop.Visual.State = SpellVisualState.Unavailable;
                    hop.DueTick = tick + chain.DelayTicks;
                }

                if (tick < hop.DueTick)
                {
                    anyOutstanding = true;
                    continue;
                }

                hop.Resolved = true;
                ApplyChainHopHit(game, live, chain, hop, tick);
            }

            if (anyOutstanding) c++;
            else _pendingChains.RemoveAt(c);
        }

        // 3. Sustained multi-tick cyclone DoT zones (Tempest Surge: 6 ticks every 0.4s over 2.4s).
        for (int z = 0; z < _pendingDotZones.Count;)
        {
            var zone = _pendingDotZones[z];
            if (zone.StartTick == 0)
            {
                if (zone.Visual.State == SpellVisualState.Pending && tick - zone.QueuedTick < VisualWaitTicks)
                {
                    z++;
                    continue;
                }
                if (zone.Visual.State == SpellVisualState.Pending)
                    zone.Visual.State = SpellVisualState.Unavailable;
                zone.StartTick = tick;
            }

            while (zone.PulsesDelivered < zone.TotalPulses)
            {
                int due = zone.StartTick + (zone.PulsesDelivered + 1) * zone.IntervalTicks;
                if (tick < due) break;
                zone.PulsesDelivered++;
                ApplyAreaPulse(game, live, zone.Center, zone.Radius, zone.DamagePerTick, zone.Kind, appliesGlaciate: false, tick);
            }

            if (zone.PulsesDelivered >= zone.TotalPulses)
                _pendingDotZones.RemoveAt(z);
            else
                z++;
        }
    }

    private void ApplyBlastExplosion(IGameBridge game, ReadOnlySpan<LiveEnemy> live, PendingBlast blast, int tick)
    {
        ApplyAreaPulse(game, live, blast.Center, blast.Radius, blast.Damage, blast.Kind, blast.AppliesGlaciate, tick);
        if (blast.DelayedHealFraction > 0f)
            game.HealPartyMember(blast.PartySlot, blast.DelayedHealFraction);
    }

    private void ApplyAreaPulse(IGameBridge game, ReadOnlySpan<LiveEnemy> live, Vector3 center, float radius, int damage, MarkerKind kind, bool appliesGlaciate, int tick)
    {
        float radSq = radius * radius;
        float broadSq = (radius + 4f) * (radius + 4f);
        for (int i = 0; i < live.Length; i++)
        {
            float cdx = live[i].Position.X - center.X;
            float cdz = live[i].Position.Z - center.Z;
            if (cdx * cdx + cdz * cdz > broadSq) continue;
            if (!game.TryRead(live[i].Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
            float dx = sample.Position.X - center.X;
            float dz = sample.Position.Z - center.Z;
            if (dx * dx + dz * dz > radSq) continue;
            if (game.Damage(live[i].Key, damage, out int dealt, out bool nativeNumber))
            {
                if (appliesGlaciate)
                    game.ApplyStatus(live[i].Key, GlaciateStatusId, GlaciateDurationSeconds);
                DamageDealt += Math.Max(0, dealt);
                if (!nativeNumber && dealt > 0)
                {
                    _cues[_nextCue] = new RuneCue(sample.Position, kind, tick, dealt);
                    _nextCue = (_nextCue + 1) % _cues.Length;
                }
            }
        }
    }

    private void ApplyChainHopHit(IGameBridge game, ReadOnlySpan<LiveEnemy> live, PendingChain chain, ChainHop hop, int tick)
    {
        ActorKey targetKey = default;
        Vector3 hitPos = default;
        if (hop.TargetKey.Object != 0 &&
            !chain.DamagedKeys.Contains(hop.TargetKey) &&
            game.TryRead(hop.TargetKey, out var directSample) &&
            directSample.HitPoints > 0 &&
            Encounters.ValidPosition(directSample.Position))
        {
            float ddx = directSample.Position.X - hop.Position.X;
            float ddz = directSample.Position.Z - hop.Position.Z;
            if (ddx * ddx + ddz * ddz <= ChainTargetVerifyRadius * ChainTargetVerifyRadius)
            {
                targetKey = hop.TargetKey;
                hitPos = directSample.Position;
            }
        }

        // If the locked mob died in flight during the 1.0s arc charge, fall back to a nearby unhit enemy inside a 3.5m splash.
        if (targetKey.Object == 0 &&
            TryPickNearestUnvisitedEnemy(game, live, hop.Position, ChainFallbackSplashRadius, chain.DamagedKeys, out var splashKey, out var splashPos))
        {
            targetKey = splashKey;
            hitPos = splashPos;
        }

        if (targetKey.Object != 0 && game.Damage(targetKey, chain.Damage, out int dealt, out bool nativeNumber))
        {
            chain.DamagedKeys.Add(targetKey);
            DamageDealt += Math.Max(0, dealt);
            if (!nativeNumber && dealt > 0)
            {
                _cues[_nextCue] = new RuneCue(hitPos, MarkerKind.RuneChainLightning, tick, dealt);
                _nextCue = (_nextCue + 1) % _cues.Length;
            }
        }
    }

    public void AppendMarkers(IGameBridge game, List<HudMarker> output, int tick)
    {
        for (int i = 0; i < _pendingBlasts.Count; i++)
        {
            var b = _pendingBlasts[i];
            if (b.Visual.State == SpellVisualState.Unavailable && game.TryProject(b.Center, out var norm))
                output.Add(new HudMarker(norm, b.Kind, 0.65f));
        }
        for (int i = 0; i < _pendingDotZones.Count; i++)
        {
            var z = _pendingDotZones[i];
            if (z.Visual.State == SpellVisualState.Unavailable && game.TryProject(z.Center, out var norm))
                output.Add(new HudMarker(norm, z.Kind, 0.65f));
        }
        for (int c = 0; c < _pendingChains.Count; c++)
        {
            var hops = _pendingChains[c].Hops;
            for (int h = 0; h < hops.Length; h++)
            {
                var hop = hops[h];
                if (!hop.Resolved && hop.Visual?.State == SpellVisualState.Unavailable && game.TryProject(hop.Position, out var norm))
                    output.Add(new HudMarker(norm, MarkerKind.RuneChainLightning, 0.65f));
            }
        }
        for (int i = 0; i < _cues.Length; i++)
        {
            var cue = _cues[i];
            int age = tick - cue.SpawnTick;
            if (cue.SpawnTick > 0 && age >= 0 && age < CueLifetime)
            {
                float strength = 1f - age / (float)CueLifetime;
                if (game.TryProject(cue.Position + new Vector3(0, 2.0f, 0), out var normalized))
                    output.Add(new HudMarker(normalized, cue.Kind, strength, cue.Damage));
            }
        }
    }

    private static bool TryPickNearestUnvisitedEnemy(
        IGameBridge game,
        ReadOnlySpan<LiveEnemy> live,
        Vector3 origin,
        float maxRadiusMeters,
        HashSet<ActorKey>? visited,
        out ActorKey chosenKey,
        out Vector3 chosenPos)
    {
        chosenKey = default;
        chosenPos = default;
        float radSq = maxRadiusMeters * maxRadiusMeters;
        float broadSq = (maxRadiusMeters + 4f) * (maxRadiusMeters + 4f);
        float bestDistSq = float.MaxValue;
        bool found = false;
        for (int i = 0; i < live.Length; i++)
        {
            var enemy = live[i];
            if (visited is not null && visited.Contains(enemy.Key)) continue;
            float cdx = enemy.Position.X - origin.X;
            float cdz = enemy.Position.Z - origin.Z;
            if (cdx * cdx + cdz * cdz > broadSq) continue;
            if (!game.TryRead(enemy.Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position))
                continue;
            float dx = sample.Position.X - origin.X;
            float dz = sample.Position.Z - origin.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq <= radSq && distSq < bestDistSq)
            {
                bestDistSq = distSq;
                chosenKey = enemy.Key;
                chosenPos = sample.Position;
                found = true;
            }
        }
        return found;
    }

    private sealed class PendingBlast(
        RuneId id,
        MarkerKind kind,
        Vector3 center,
        float radius,
        int damage,
        bool appliesGlaciate,
        int partySlot,
        float delayedHealFraction,
        int queuedTick,
        int delayTicks,
        SpellVisualTicket visual)
    {
        public readonly RuneId Id = id;
        public readonly MarkerKind Kind = kind;
        public readonly Vector3 Center = center;
        public readonly float Radius = radius;
        public readonly int Damage = damage;
        public readonly bool AppliesGlaciate = appliesGlaciate;
        public readonly int PartySlot = partySlot;
        public readonly float DelayedHealFraction = delayedHealFraction;
        public readonly int QueuedTick = queuedTick;
        public readonly int DelayTicks = delayTicks;
        public readonly SpellVisualTicket Visual = visual;
        public int DueTick;
    }

    private sealed class ChainHop(ActorKey targetKey, Vector3 position, int spawnTick)
    {
        public ActorKey TargetKey = targetKey;
        public Vector3 Position = position;
        public readonly int SpawnTick = spawnTick;
        public SpellVisualTicket? Visual;
        public int DueTick;
        public bool Resolved;
    }

    private sealed class PendingChain(ChainHop[] hops, float arcRange, int damage, int delayTicks, Vector3 lastHopPos)
    {
        public readonly ChainHop[] Hops = hops;
        public readonly float ArcRange = arcRange;
        public readonly int Damage = damage;
        public readonly int DelayTicks = delayTicks;
        public Vector3 LastHopPos = lastHopPos;
        public HashSet<ActorKey> VisitedKeys { get; } = [];
        public HashSet<ActorKey> DamagedKeys { get; } = [];
    }

    private sealed class PendingDotZone(
        MarkerKind kind,
        Vector3 center,
        float radius,
        int damagePerTick,
        int queuedTick,
        int intervalTicks,
        int totalPulses,
        SpellVisualTicket visual)
    {
        public readonly MarkerKind Kind = kind;
        public readonly Vector3 Center = center;
        public readonly float Radius = radius;
        public readonly int DamagePerTick = damagePerTick;
        public readonly int QueuedTick = queuedTick;
        public readonly int IntervalTicks = intervalTicks;
        public readonly int TotalPulses = totalPulses;
        public readonly SpellVisualTicket Visual = visual;
        public int StartTick;
        public int PulsesDelivered;
    }

    private readonly record struct RuneCue(Vector3 Position, MarkerKind Kind, int SpawnTick, int Damage);

    internal static int ComputeRuneDamage(int memberAtk, RuneDefinition def, int stars, Progression progression) =>
        ComputeRuneDamageCore(default, memberAtk, def, stars, progression, rollUnit: null);

    private int ComputeRuneDamage(GameFrame frame, int memberAtk, RuneDefinition def, int stars, Progression progression, double capScale = 1.0) =>
        ComputeRuneDamageCore(frame.Build, memberAtk, def, stars, progression, NextUnitFloat, capScale);

    internal static int ComputeRuneDamageCore(
        PlayerBuildStats build,
        int memberAtk,
        RuneDefinition def,
        int stars,
        Progression progression,
        Func<float>? rollUnit,
        double capScale = 1.0)
    {
        int clampedStars = Math.Clamp(stars, 1, RuneCatalog.MaxStars);
        double atkMult = RuneCatalog.AtkMultAt(def, clampedStars);
        double skillBonusMult = 1.0 + (Math.Max(0f, build.SkillDamageBonus) + Math.Max(0f, build.OvermasteryBonus)) / 100.0;
        double raw = Math.Max(1, memberAtk) * atkMult * progression.Might * skillBonusMult;

        // Scale cap generously across 1★-5★ + real Relink Skill/Normal Cap & Might (-20% vs pre-nerf 4.5M -> 3.6M).
        double capMult = 1.0 + (Math.Max(0f, build.SkillCapBonus) + Math.Max(0f, build.NormalCapBonus) * 0.5) / 100.0;
        double cap = 3_600_000.0 * Math.Max(0.1, capScale) * capMult * progression.DamageCapScale * (1.0 + (clampedStars - 1) * 0.75);
        double hit = Math.Min(raw, cap);

        // Apply Crit + uncapped Crit Damage, Excess Crit Rate (>100%) overflow, and Supplementary Damage post-cap (matching SpellScheduler).
        float luckCritBonus = Math.Max(0f, progression.Luck - 1f) * 5f;
        float totalCritRate = Math.Max(0f, build.CritRate) + luckCritBonus;
        float critChance = Math.Clamp(totalCritRate, 0f, 100f);
        bool didCrit = critChance >= 100f || (critChance > 0f && rollUnit is not null && rollUnit() * 100f < critChance);
        if (didCrit)
            hit *= 1.20 + Math.Max(0.0, build.CritDamage) / 100.0;

        double excessCritMult = CritOverflow.PostCapMultiplier(totalCritRate);
        if (excessCritMult > 1.0)
            hit *= excessCritMult;

        if (build.SupplementaryChance > 0f && rollUnit is not null && rollUnit() < build.SupplementaryChance)
            hit *= 1.20;

        return (int)Math.Clamp(Math.Round(hit), 1, int.MaxValue);
    }

    private float NextUnitFloat()
    {
        _rng ^= _rng << 13;
        _rng ^= _rng >> 17;
        _rng ^= _rng << 5;
        return (_rng & 0x00FFFFFFu) / 16777216f;
    }

    private static bool HasEnemyWithin(IGameBridge game, ReadOnlySpan<LiveEnemy> live, Vector3 center, float radius,
        float? maxHpFraction = null)
    {
        // Earlier attacks can kill a target in this very tick. The cached snapshot
        // is a broad phase only; recheck its generation, HP and current position.
        float radSq = radius * radius;
        float broadSq = (radius + 4f) * (radius + 4f);
        for (int i = 0; i < live.Length; i++)
        {
            float cdx = live[i].Position.X - center.X;
            float cdz = live[i].Position.Z - center.Z;
            if (cdx * cdx + cdz * cdz > broadSq) continue;
            if (!game.TryRead(live[i].Key, out var sample) || sample.HitPoints <= 0 || !Encounters.ValidPosition(sample.Position)) continue;
            float dx = sample.Position.X - center.X;
            float dz = sample.Position.Z - center.Z;
            if (dx * dx + dz * dz > radSq) continue;
            if (maxHpFraction is null || (sample.MaxHitPoints > 0 && sample.HitPoints / (double)sample.MaxHitPoints <= maxHpFraction))
                return true;
        }
        return false;
    }

    private static PartyMemberInfo ResolveMemberInfo(GameFrame frame, int slot)
    {
        if (frame.PartyMembers is { } members)
        {
            for (int i = 0; i < members.Length; i++)
                if (members[i].Slot == slot) return members[i];
        }
        return new PartyMemberInfo(slot, ResolveMemberName(frame, slot), frame.PlayerPosition, frame.PlayerAttack, 100, 100, true);
    }

    private static string ResolveMemberName(GameFrame frame, int slot)
    {
        if (frame.PartyMembers is { } members)
        {
            for (int i = 0; i < members.Length; i++)
                if (members[i].Slot == slot && !string.IsNullOrWhiteSpace(members[i].Name))
                    return members[i].Name;
        }
        return slot == 0 ? "Leader (You)" : $"Ally {slot + 1}";
    }

    private bool RollChance(float percent)
    {
        if (percent >= 100f) return true;
        if (percent <= 0f) return false;
        _rng ^= _rng << 13;
        _rng ^= _rng >> 17;
        _rng ^= _rng << 5;
        float roll = (_rng & 0x00FFFFFFu) / 16777216f * 100f;
        return roll < percent;
    }

    private static void Shuffle<T>(List<T> list, RunRandom random)
    {
        for (int i = 0; i < list.Count - 1; i++)
        {
            int j = i + random.Next(list.Count - i);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private sealed class InstalledRune(RuneId id, int stars)
    {
        public RuneId Id { get; } = id;
        public int Stars { get; set; } = stars;
        public int NextReadyTick { get; set; }
        public int Procs { get; set; }
    }
}
