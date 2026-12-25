namespace ChaosSurvivors;

/// <summary>
/// The run-side stat channels a permanent (Folca Legacy Shop) upgrade can feed. Each channel is read by
/// <see cref="Progression"/>; values are stored in the units noted here.
/// </summary>
internal enum MetaStat
{
    /// <summary>Party ATK, fraction (0.05 = +5%).</summary>
    Attack,
    /// <summary>Damage cap, percent (30 = +30%).</summary>
    DamageCap,
    /// <summary>Spell and skill cooldown reduction, fraction (0.02 = -2%). SBA gain follows at 3:1.</summary>
    CooldownReduction,
    /// <summary>Spell area, fraction.</summary>
    Area,
    /// <summary>Pickup radius, metres.</summary>
    PickupRadius,
    /// <summary>XP gain, percent.</summary>
    ExperienceGain,
    /// <summary>Gold gain, percent.</summary>
    GoldGain,
    /// <summary>Luck, fraction.</summary>
    Luck,
    /// <summary>Party max HP, fraction.</summary>
    MaxHp,
    /// <summary>Crit rate, percent points.</summary>
    CritRate,
    /// <summary>Crit damage, percent points.</summary>
    CritDamage,
    /// <summary>HP regeneration, fraction of max HP per second.</summary>
    Regeneration,
    /// <summary>Extra rerolls at the start of a run, whole rerolls.</summary>
    StartingRerolls,
    /// <summary>Character Skill damage bonus, percent points.</summary>
    SkillDamage,
    /// <summary>Character Skill damage cap bonus, percent points.</summary>
    SkillCap,
    /// <summary>Summon post-cap damage bonus, percent points.</summary>
    SummonDamage,
    /// <summary>Extra spell strikes (matches Duplicator passive), whole strikes.</summary>
    Amount,
    /// <summary>Party DEF bonus (flat damage cut), percent points.</summary>
    Armor,
    /// <summary>Skybound Art post-cap damage bonus, percent points.</summary>
    SbaDamage,
    /// <summary>Auto-cast spell Multicast Chance, percent points.</summary>
    MulticastChance,
}

/// <summary>One stat contribution: <paramref name="PerRank"/> for every <paramref name="EveryRanks"/> ranks owned.</summary>
internal readonly record struct MetaEffect(MetaStat Stat, float PerRank, int EveryRanks = 1)
{
    public float At(int rank) => EveryRanks <= 1 ? PerRank * rank : PerRank * (rank / EveryRanks);
}

/// <summary>
/// One permanent upgrade sold in the Folca Legacy Shop. The <see cref="Id"/> is the save-file key and must never change
/// once shipped. Price for the next rank is <c>BasePrice * (rank + 1)^2</c>.
/// </summary>
internal sealed record MetaUpgradeDef(
    string Id,
    string Title,
    string Category,
    string IconKey,
    string Summary,
    int MaxRank,
    int BasePrice,
    MetaEffect[] Effects)
{
    public long Price(int rank) => (long)BasePrice * (rank + 1) * (rank + 1);
}

/// <summary>Stable save keys of the shipped upgrades.</summary>
internal static class MetaIds
{
    public const string Might = "might";
    public const string Haste = "haste";
    public const string Area = "area";
    public const string Magnetism = "magnetism";
    public const string Fortune = "fortune";
    public const string Vitality = "vitality";
    public const string SkillPower = "skill_power";
    public const string SummonPower = "summon_power";
    public const string Duplicator = "duplicator";
    public const string Armor = "armor";
    public const string Skybound = "skybound";
    public const string Multicast = "multicast";
}

/// <summary>
/// The Legacy Shop catalog. To add an upgrade, append a <see cref="MetaUpgradeDef"/> to <see cref="All"/>: saving,
/// pricing, the shop list, effect previews and the run bonuses come from this entry. A new kind of bonus needs a new
/// <see cref="MetaStat"/> value, a label in <see cref="Describe"/>, and a read of <c>MetaStats[stat]</c> in
/// <see cref="Progression"/>.
/// </summary>
internal static class MetaCatalog
{
    public const int LegacyDamageCapPerRank = 35;

    public const string Offense = "Offense";
    public const string Utility = "Utility";
    public const string Defense = "Defense";

    public static readonly MetaUpgradeDef[] All =
    [
        new(MetaIds.Might, "Might", Offense, "Might",
            "Raises the whole party's ATK and damage cap.",
            10, 30, [new(MetaStat.Attack, 0.035f), new(MetaStat.DamageCap, LegacyDamageCapPerRank)]),
        new(MetaIds.Haste, "Haste", Offense, "Haste",
            "Shortens spell and skill cooldowns. SBA gain rises 3% for every 1% of cooldown cut.",
            10, 30, [new(MetaStat.CooldownReduction, 0.02f)]),
        new(MetaIds.Area, "Area", Offense, "Area",
            "Makes every spell's blast wider.",
            10, 30, [new(MetaStat.Area, 0.06f)]),
        new(MetaIds.Magnetism, "Magnetism", Utility, "Magnetism",
            "Pulls XP gems and treasure in from farther away and adds XP gain.",
            10, 30, [new(MetaStat.PickupRadius, 0.35f), new(MetaStat.ExperienceGain, 3f)]),
        new(MetaIds.Fortune, "Fortune", Utility, "Fortune",
            "More XP, gold and luck, plus one extra starting reroll every 3 ranks.",
            10, 30, [new(MetaStat.ExperienceGain, 4f), new(MetaStat.GoldGain, 3f), new(MetaStat.Luck, 0.04f), new(MetaStat.StartingRerolls, 1f, 3)]),
        new(MetaIds.Vitality, "Vitality", Defense, "Vitality",
            "Raises party max HP, crit rate and crit damage, with slow HP regeneration.",
            10, 30, [new(MetaStat.MaxHp, 0.03f), new(MetaStat.CritRate, 2f), new(MetaStat.CritDamage, 3f), new(MetaStat.Regeneration, 0.001f)]),
        new(MetaIds.SkillPower, "Arts Mastery", Offense, "Arcane Arts",
            "Raises the party's skill damage and skill damage cap.",
            10, 35, [new(MetaStat.SkillDamage, 6f), new(MetaStat.SkillCap, 8f)]),
        new(MetaIds.SummonPower, "Primal Pact", Offense, "Primal Resonance",
            "Primal summons deal far more damage. Primal Call and Proto Bahamut gain a reduced share.",
            10, 35, [new(MetaStat.SummonDamage, 130f)]),
        new(MetaIds.Duplicator, "Duplication", Offense, "Duplicator",
            "Spells start with extra strikes, and some spells hit harder.",
            2, 400, [new(MetaStat.Amount, 1f)]),
        new(MetaIds.Armor, "Aegis", Defense, "Aegis Plate",
            "The party takes less damage and has more HP.",
            10, 30, [new(MetaStat.Armor, 1.5f), new(MetaStat.MaxHp, 0.02f)]),
        new(MetaIds.Skybound, "Skybound", Offense, "Skybound Surge",
            "Skybound Arts deal far more damage, and Skyfall gains power.",
            10, 35, [new(MetaStat.SbaDamage, 55f)]),
        new(MetaIds.Multicast, "Echo Mastery", Offense, "Spell Echo",
            "Each spell gains a chance to cast again for free.",
            10, 35, [new(MetaStat.MulticastChance, 3f)]),
    ];

    private static readonly Dictionary<string, int> Index = BuildIndex();

    private static Dictionary<string, int> BuildIndex()
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < All.Length; i++)
        {
            var def = All[i];
            if (string.IsNullOrWhiteSpace(def.Id) || def.MaxRank < 1 || def.BasePrice < 0 || !map.TryAdd(def.Id, i))
                throw new InvalidOperationException($"Invalid or duplicate Legacy Shop entry '{def.Id}'.");
        }
        return map;
    }

    public static int IndexOf(string id) => Index.TryGetValue(id, out int index) ? index : -1;

    public static MetaUpgradeDef? Find(string id) => Index.TryGetValue(id, out int index) ? All[index] : null;

    public static IReadOnlyList<string> Categories { get; } = All.Select(d => d.Category).Distinct().ToArray();

    /// <summary>Sums every owned upgrade's contribution per <see cref="MetaStat"/> (ranks clamped to each entry's max).</summary>
    public static float[] Totals(MetaProfile profile)
    {
        var totals = new float[Enum.GetValues<MetaStat>().Length];
        foreach (var def in All)
        {
            int rank = Math.Clamp(profile.Rank(def.Id), 0, def.MaxRank);
            if (rank == 0) continue;
            foreach (var effect in def.Effects)
                totals[(int)effect.Stat] += effect.At(rank);
        }
        return totals;
    }

    /// <summary>Label and formatted value of one effect at <paramref name="rank"/> (for the shop's effect preview).</summary>
    public static (string Label, string Value) Describe(MetaEffect effect, int rank)
    {
        float v = effect.At(rank);
        return effect.Stat switch
        {
            MetaStat.Attack => ("Party ATK", $"+{v * 100f:0.#}%"),
            MetaStat.DamageCap => ("Damage Cap", $"+{v:0.#}%"),
            MetaStat.CooldownReduction => ("Spell & Skill Cooldowns", $"-{v * 100f:0.#}%"),
            MetaStat.Area => ("Spell Area", $"+{v * 100f:0.#}%"),
            MetaStat.PickupRadius => ("Pickup Radius", $"+{v:0.##} m"),
            MetaStat.ExperienceGain => ("XP Gain", $"+{v:0.#}%"),
            MetaStat.GoldGain => ("Gold Gain", $"+{v:0.#}%"),
            MetaStat.Luck => ("Luck", $"+{v * 100f:0.#}%"),
            MetaStat.MaxHp => ("Party Max HP", $"+{v * 100f:0.#}%"),
            MetaStat.CritRate => ("Crit Rate", $"+{v:0.#}%"),
            MetaStat.CritDamage => ("Crit Damage", $"+{v:0.#}%"),
            MetaStat.Regeneration => ("HP Regeneration", $"{v * 100f:0.0#}% / s"),
            MetaStat.StartingRerolls => ("Starting Rerolls", $"+{v:0}"),
            MetaStat.SkillDamage => ("Skill Damage", $"+{v:0.#}%"),
            MetaStat.SkillCap => ("Skill Damage Cap", $"+{v:0.#}%"),
            MetaStat.SummonDamage => ("Summon Damage", $"+{v:0.#}%"),
            MetaStat.Amount => ("Extra Strikes", $"+{v:0}"),
            MetaStat.Armor => ("Party DEF", $"+{v:0.#}%"),
            MetaStat.SbaDamage => ("SBA Damage", $"+{v:0.#}%"),
            MetaStat.MulticastChance => ("Multicast Chance", $"+{v:0.#}%"),
            _ => (effect.Stat.ToString(), $"{v:0.##}"),
        };
    }

    /// <summary>One-line per-rank summary, e.g. "+3.5% Party ATK & +35% Damage Cap per rank".</summary>
    public static string PerRankText(MetaUpgradeDef def)
    {
        var parts = new List<string>(def.Effects.Length);
        foreach (var effect in def.Effects)
        {
            var (label, value) = Describe(effect with { EveryRanks = 1 }, 1);
            parts.Add(effect.EveryRanks > 1 ? $"{value} {label} every {effect.EveryRanks} ranks" : $"{value} {label}");
        }
        return string.Join(", ", parts);
    }
}
