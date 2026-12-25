namespace ChaosSurvivors;

internal sealed record OverviewStatRow(string Label, string Value, bool Active, int Tone);

internal sealed record TownHubOverview(
    int OwnedMetaRanks,
    int MaxMetaRanks,
    long GoldToMaxAll,
    int CompletedRuns,
    long BankedGold,
    long NativeRupies,
    bool HasNativeRupies,
    int StartingRerolls,
    OverviewStatRow[] OffenseStats,
    OverviewStatRow[] DefenseUtilityStats,
    long NativeMsp = 0,
    bool HasNativeMsp = false);

internal sealed record AttackCodexEntry(
    int Index,
    UpgradeId Id,
    string Name,
    string EvolvedName,
    string ElementTag,
    string SynergyTag,
    string RoleTag,
    UpgradeId CatalystId,
    string CatalystName,
    string BaseDescription,
    string EvolutionDescription,
    string MechanicsNote,
    string MechanicsDetails,
    float BaseLv5CooldownSeconds,
    float EvolvedCooldownSeconds);

internal sealed record AttackStageSnapshot(
    int Stage,
    bool IsEvolved,
    string StageLabel,
    bool HasMetaBonuses,
    SpellScheduler.SpellPreviewMetrics Live,
    SpellScheduler.SpellPreviewMetrics BaseNoMeta,
    SpellScheduler.SpellPreviewMetrics Lv1Live,
    SpellScheduler.SpellPreviewMetrics Lv5Live,
    SpellScheduler.SpellPreviewMetrics EvolvedLive,
    ShopEffectLine[] DetailRows);

internal sealed record PassiveCodexEntry(
    int Index,
    UpgradeId Id,
    string Name,
    int MaxRank,
    string CategoryTag,
    string PerRankHeadline,
    string Description,
    string MechanicsNote,
    string MechanicsDetails,
    UpgradeId? EvolvesSpellId,
    string? EvolvesSpellName,
    string? EvolvedResultName);

internal sealed record PassiveRankSnapshot(
    int Rank,
    int MaxRank,
    bool HasMetaBonuses,
    ShopEffectLine[] CurrentRows,
    ShopEffectLine[] MaxRows);

internal sealed record RuneCodexEntry(
    int Index,
    RuneDefinition Def,
    long TotalCostToMax);

internal sealed record RuneStarSnapshot(
    int Stars,
    string SigilSprite,
    string Description,
    long StarPriceRupies,
    long CumulativePriceRupies,
    ShopEffectLine[] ScalingRows,
    ShopEffectLine[] MaxRows);

internal sealed record HeroMasteryCodexEntry(
    int Index,
    HeroMasteryKitInfo Hero,
    SkillMasteryDefinition[] Masteries,
    long TotalCostPerMasteryMsp,
    long TotalCostPerHeroMsp);

internal sealed record HeroMasteryInspectSnapshot(
    HeroMasteryKitInfo Hero,
    SkillMasteryDefinition Def,
    int Rank,
    string SigilSprite,
    string Description,
    long RankPriceMsp,
    long CumulativePriceMsp,
    SkillMasteryTierView[] Tiers,
    ShopEffectLine[] ScalingRows);

/// <summary>
/// Read-only field compendium &amp; expedition summary builder for the out-of-match Chaos++ Survivors Hub (F4 in town).
/// Derives every number directly from <see cref="MetaCatalog"/>, <see cref="Progression"/>, <see cref="SpellScheduler"/>,
/// <see cref="RuneCatalog"/>, and <see cref="SkillMasteryCatalog"/> so inspected stats never drift from live combat math.
/// </summary>
internal static class CodexCatalog
{
    public const int AttackInspectStageCount = 6; // 1..5 = Lv.1..Lv.5, 6 = Evolved

    public static readonly AttackCodexEntry[] Attacks = BuildAttacks();
    public static readonly PassiveCodexEntry[] Passives = BuildPassives();
    public static readonly RuneCodexEntry[] Runes = BuildRunes();
    public static readonly string[] RuneCategories = BuildRuneCategories();
    public static readonly HeroMasteryCodexEntry[] HeroMasteries = BuildHeroMasteries();
    public static readonly string[] MasteryStyles = ["Insight", "Essence", "Crux"];
    public static readonly string[] HeroElements = ["All", "Fire", "Water", "Earth", "Wind", "Light", "Dark", "Astral"];

    public static MetaProfile ReconstructMetaProfile(ShopEntry[]? entries, long bankedGold)
    {
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        if (entries is not null)
        {
            foreach (var e in entries)
                if (e.Rank > 0) ranks[e.Id] = e.Rank;
        }
        return new MetaProfile(bankedGold, ranks);
    }

    public static TownHubOverview BuildOverview(
        ShopEntry[]? entries,
        long bankedGold,
        long nativeRupies,
        bool hasNativeRupies,
        int completedRuns,
        long nativeMsp = 0,
        bool hasNativeMsp = false)
    {
        var meta = ReconstructMetaProfile(entries, bankedGold);
        var totals = MetaCatalog.Totals(meta);

        int owned = 0;
        int maxRanks = 0;
        long costToMax = 0;
        foreach (var def in MetaCatalog.All)
        {
            int r = Math.Clamp(meta.Rank(def.Id), 0, def.MaxRank);
            owned += r;
            maxRanks += def.MaxRank;
            for (int k = r; k < def.MaxRank; k++)
                costToMax += def.Price(k);
        }

        float atkPct = totals[(int)MetaStat.Attack] * 100f;
        float capPct = totals[(int)MetaStat.DamageCap];
        float cdrPct = totals[(int)MetaStat.CooldownReduction] * 100f;
        float sbaGainPct = cdrPct * 3f;
        float sbaDmg = totals[(int)MetaStat.SbaDamage];
        float areaPct = totals[(int)MetaStat.Area] * 100f;
        int extraStrikes = (int)totals[(int)MetaStat.Amount];
        float multicastPct = totals[(int)MetaStat.MulticastChance];
        float skillDmg = totals[(int)MetaStat.SkillDamage];
        float skillCap = totals[(int)MetaStat.SkillCap];
        float summonDmg = totals[(int)MetaStat.SummonDamage];

        float maxHpPct = totals[(int)MetaStat.MaxHp] * 100f;
        float armorPct = totals[(int)MetaStat.Armor];
        float critRate = totals[(int)MetaStat.CritRate];
        float critDmg = totals[(int)MetaStat.CritDamage];
        float regenPct = totals[(int)MetaStat.Regeneration] * 100f;
        float pickup = 3.5f + totals[(int)MetaStat.PickupRadius];
        float xpGain = totals[(int)MetaStat.ExperienceGain];
        float goldGain = totals[(int)MetaStat.GoldGain];
        float luckPct = totals[(int)MetaStat.Luck] * 100f;
        int extraRerolls = (int)totals[(int)MetaStat.StartingRerolls];

        // Tone: 0 = muted/default, 1 = cyan (offense/speed), 2 = gold (fortune/crit/rewards), 3 = green (defense/HP)
        OverviewStatRow[] offense =
        [
            new("Party Attack", $"+{atkPct:0.#}%", atkPct > 0f, 1),
            new("Damage Cap", $"+{capPct:0.#}%", capPct > 0f, 1),
            new("Spell & Skill Cooldowns", cdrPct > 0f ? $"-{cdrPct:0.#}%" : "0%", cdrPct > 0f, 1),
            new("SBA Gain / Damage", $"+{sbaGainPct:0.#}% / +{sbaDmg:0.#}%", sbaGainPct > 0f || sbaDmg > 0f, 2),
            new("Spell Area / Strikes", $"+{areaPct:0.#}% / +{extraStrikes}", areaPct > 0f || extraStrikes > 0, 1),
            new("Multicast Chance", $"+{multicastPct:0.#}%", multicastPct > 0f, 2),
            new("Skill Damage / Cap", $"+{skillDmg:0.#}% / +{skillCap:0.#}%", skillDmg > 0f || skillCap > 0f, 1),
            new("Summon Damage", $"+{summonDmg:0.#}%", summonDmg > 0f, 2),
        ];

        OverviewStatRow[] defenseUtility =
        [
            new("Party Max HP", $"+{maxHpPct:0.#}%", maxHpPct > 0f, 3),
            new("Party DEF", $"+{armorPct:0.#}%", armorPct > 0f, 3),
            new("Crit Rate / Damage", $"+{critRate:0.#}% / +{critDmg:0.#}%", critRate > 0f || critDmg > 0f, 2),
            new("HP Regeneration", $"{regenPct:0.00}% per second", regenPct > 0f, 3),
            new("Pickup Radius", $"{pickup:0.00} m", totals[(int)MetaStat.PickupRadius] > 0f, 1),
            new("XP / Gold Gain", $"+{xpGain:0.#}% / +{goldGain:0.#}%", xpGain > 0f || goldGain > 0f, 2),
            new("Luck & Jackpot Odds", $"+{luckPct:0.#}%", luckPct > 0f, 2),
            new("Starting Rerolls", $"{1 + extraRerolls}", extraRerolls > 0, 2),
        ];

        return new TownHubOverview(
            OwnedMetaRanks: owned,
            MaxMetaRanks: maxRanks,
            GoldToMaxAll: costToMax,
            CompletedRuns: Math.Max(0, completedRuns),
            BankedGold: Math.Max(0, bankedGold),
            NativeRupies: Math.Max(0, nativeRupies),
            HasNativeRupies: hasNativeRupies,
            StartingRerolls: 1 + extraRerolls,
            OffenseStats: offense,
            DefenseUtilityStats: defenseUtility,
            NativeMsp: Math.Max(0, nativeMsp),
            HasNativeMsp: hasNativeMsp);
    }

    public static AttackStageSnapshot InspectAttack(AttackCodexEntry entry, int stage, MetaProfile meta)
    {
        int clamped = Math.Clamp(stage, 1, AttackInspectStageCount);
        bool evolved = clamped >= AttackInspectStageCount;
        int rank = Math.Min(clamped, Progression.SpellMaxRank);

        var liveProg = new Progression(new RunRandom(1), meta);
        var baseProg = new Progression(new RunRandom(1), new MetaProfile(0));
        bool hasMeta = meta.Ranks.Values.Any(v => v > 0);

        var live = SpellScheduler.PreviewMetrics(entry.Id, rank, evolved, liveProg);
        var noMeta = SpellScheduler.PreviewMetrics(entry.Id, rank, evolved, baseProg);
        var lv1 = SpellScheduler.PreviewMetrics(entry.Id, 1, evolved: false, liveProg);
        var lv5 = SpellScheduler.PreviewMetrics(entry.Id, Progression.SpellMaxRank, evolved: false, liveProg);
        var evo = SpellScheduler.PreviewMetrics(entry.Id, Progression.SpellMaxRank, evolved: true, liveProg);

        var rows = new List<ShopEffectLine>(5)
        {
            new("Power", $"{noMeta.AttackMultiplier:0.0}x ATK", $"{live.AttackMultiplier:0.0}x ATK"),
            new("Damage Cap", Progression.FormatCompact(noMeta.DamageCap), Progression.FormatCompact(live.DamageCap)),
            new("Cooldown", $"{noMeta.CooldownSeconds:0.0}s", $"{live.CooldownSeconds:0.0}s"),
            new("Blast Radius", $"{noMeta.RadiusMeters:0.0}m", $"{live.RadiusMeters:0.0}m"),
        };
        if (entry.Id == UpgradeId.AbyssalChain)
        {
            rows.Add(new ShopEffectLine(
                "Chain Chance",
                $"{noMeta.ChainFirstHopPercent:0}% (+{noMeta.ChainEscalationPercent:0}% per jump)",
                $"{live.ChainFirstHopPercent:0}% (+{live.ChainEscalationPercent:0}% per jump)"));
        }
        else if (entry.Id == UpgradeId.PhantomFlurry)
        {
            rows.Add(new ShopEffectLine(evolved ? "Tornadoes" : "Wind Gusts", $"{noMeta.TargetCount}", $"{live.TargetCount}"));
            string dot = evolved ? "Every 0.4s for 4s" : "Every 0.4s for 2.8s";
            rows.Add(new ShopEffectLine("Wind Hits", dot, dot));
        }
        else if (entry.Id == UpgradeId.GatekeeperSpin)
        {
            rows.Add(new ShopEffectLine("Slashes", $"{noMeta.TargetCount}", $"{live.TargetCount}"));
            if (evolved)
                rows.Add(new ShopEffectLine("Damage Taken", GatekeeperExposure.EffectText, GatekeeperExposure.EffectText));
        }
        else if (entry.Id == UpgradeId.WorldSphere)
        {
            rows.Add(new ShopEffectLine("Spheres", $"{noMeta.TargetCount}", $"{live.TargetCount}"));
            string cc = evolved ? "Every 0.5s for 5.5s, then freezes" : "Every 0.5s for 4s";
            rows.Add(new ShopEffectLine("Sphere Hits", cc, cc));
        }
        else if (entry.Id == UpgradeId.EventHorizon)
        {
            rows.Add(new ShopEffectLine("Black Holes", $"{noMeta.TargetCount}", $"{live.TargetCount}"));
            string vx = evolved ? "4 pulls, then a freezing burst" : "3 pulls, then a burst";
            rows.Add(new ShopEffectLine("Black Hole", vx, vx));
        }
        else if (entry.Id == UpgradeId.PrismFracture)
        {
            rows.Add(new ShopEffectLine("Strikes", $"{noMeta.TargetCount}", $"{live.TargetCount}"));
            string sp = evolved ? "+50%" : "+25%";
            rows.Add(new ShopEffectLine("Extra Crit Rate", sp, sp));
        }
        else if (entry.Id == UpgradeId.Stormcaller)
        {
            rows.Add(new ShopEffectLine("Strikes", $"{noMeta.TargetCount}", $"{live.TargetCount}"));
            string st = evolved ? "Bolt, then a thunderclap" : "One bolt";
            rows.Add(new ShopEffectLine("Lightning", st, st));
        }
        else if (entry.Id == UpgradeId.ResonanceRing)
        {
            string wv = evolved ? "3 fast waves" : "3 waves";
            rows.Add(new ShopEffectLine("Shockwaves", wv, wv));
        }
        else if (entry.Id == UpgradeId.ProtoBahamut)
        {
            string pb = evolved ? "9 hits, then a colossal burst" : "9 hits, then a burst";
            rows.Add(new ShopEffectLine("Union Beam", pb, pb));
        }
        else
        {
            if (live.TargetCount > 1)
                rows.Add(new ShopEffectLine("Strikes", $"{noMeta.TargetCount}", $"{live.TargetCount}"));
            if (entry.Id == UpgradeId.Lapide)
                rows.Add(new ShopEffectLine("Damage Split", "40% impact, 60% burst", "40% impact, 60% burst"));
            if (live.AppliesGlaciate)
                rows.Add(new ShopEffectLine("Status", "Glaciate for 3s", "Glaciate for 3s"));
        }

        return new AttackStageSnapshot(
            Stage: clamped,
            IsEvolved: evolved,
            StageLabel: evolved ? "EVOLVED" : $"Lv {rank}",
            HasMetaBonuses: hasMeta,
            Live: live,
            BaseNoMeta: noMeta,
            Lv1Live: lv1,
            Lv5Live: lv5,
            EvolvedLive: evo,
            DetailRows: rows.ToArray());
    }

    public static PassiveRankSnapshot InspectPassive(PassiveCodexEntry entry, int rank, MetaProfile meta)
    {
        int clamped = Math.Clamp(rank, 1, entry.MaxRank);
        var prog = new Progression(new RunRandom(1), meta);
        bool hasMeta = meta.Ranks.Values.Any(v => v > 0);
        var currentRows = prog.BuildPassiveStatsPreview(entry.Id, 0, clamped);
        var maxRows = prog.BuildPassiveStatsPreview(entry.Id, clamped, entry.MaxRank);
        return new PassiveRankSnapshot(clamped, entry.MaxRank, hasMeta, currentRows, maxRows);
    }

    public static RuneStarSnapshot InspectRune(RuneCodexEntry entry, int stars)
    {
        int s = Math.Clamp(stars, 1, RuneCatalog.MaxStars);
        var def = entry.Def;
        long starPrice = RuneCatalog.PriceForStar(s);
        long cumulative = 0;
        for (int k = 1; k <= s; k++)
            cumulative += RuneCatalog.PriceForStar(k);

        var scalingRows = BuildRuneComparisonRows(def, fromStars: 1, toStars: s);
        var maxRows = BuildRuneComparisonRows(def, fromStars: s, toStars: RuneCatalog.MaxStars);
        return new RuneStarSnapshot(
            Stars: s,
            SigilSprite: RuneCatalog.SigilSpriteFor(def, s),
            Description: RuneCatalog.FormatDescription(def, s),
            StarPriceRupies: starPrice,
            CumulativePriceRupies: cumulative,
            ScalingRows: scalingRows,
            MaxRows: maxRows);
    }

    private static ShopEffectLine[] BuildRuneComparisonRows(RuneDefinition def, int fromStars, int toStars)
    {
        var lines = new List<ShopEffectLine>(6);
        if (def.Id == RuneId.AdamantBulwark)
        {
            lines.Add(new("Base DEF", $"+{RuneCatalog.BulwarkBaseDefAt(fromStars):0.#}%", $"+{RuneCatalog.BulwarkBaseDefAt(toStars):0.#}%"));
            lines.Add(new("DEF per Hit Taken", $"+{RuneCatalog.BulwarkDefPerHitAt(fromStars):0.#}%", $"+{RuneCatalog.BulwarkDefPerHitAt(toStars):0.#}%"));
            lines.Add(new("Most DEF from Hits", $"+{RuneCatalog.BulwarkMaxStackDefAt(fromStars):0.#}%", $"+{RuneCatalog.BulwarkMaxStackDefAt(toStars):0.#}%"));
            lines.Add(new("Guard Chance", $"{RuneCatalog.ChanceAt(def, fromStars):0.#}%", $"{RuneCatalog.ChanceAt(def, toStars):0.#}%"));
            lines.Add(new("Damage Cut", $"-{RuneCatalog.BulwarkDamageCutAt(fromStars) * 100f:0.#}%", $"-{RuneCatalog.BulwarkDamageCutAt(toStars) * 100f:0.#}%"));
            lines.Add(new("Guard Cooldown", $"{RuneCatalog.CooldownAt(def, fromStars):0.#}s", $"{RuneCatalog.CooldownAt(def, toStars):0.#}s"));
            return lines.ToArray();
        }
        if (def.BaseChancePercent < 100f || def.ChancePerStar > 0f)
            lines.Add(new("Chance", $"{RuneCatalog.ChanceAt(def, fromStars):0.#}%", $"{RuneCatalog.ChanceAt(def, toStars):0.#}%"));
        if (def.Id == RuneId.AstralOverdrive)
            lines.Add(new("Hits Required", $"{RuneCatalog.ExtraCountAt(def, fromStars)} hits", $"{RuneCatalog.ExtraCountAt(def, toStars)} hits"));
        else if (def.Id == RuneId.ChainLightning)
            lines.Add(new("Arc Targets", $"{RuneCatalog.ExtraCountAt(def, fromStars)}", $"{RuneCatalog.ExtraCountAt(def, toStars)}"));
        if (def.Id == RuneId.TempestSurge)
        {
            lines.Add(new("Power per Hit", $"{RuneCatalog.AtkMultAt(def, fromStars):0.#}x ATK", $"{RuneCatalog.AtkMultAt(def, toStars):0.#}x ATK"));
            lines.Add(new("Cyclone Total (6 hits)", $"{RuneCatalog.AtkMultAt(def, fromStars) * 6f:0.#}x ATK", $"{RuneCatalog.AtkMultAt(def, toStars) * 6f:0.#}x ATK"));
        }
        else
        {
            lines.Add(new("Blast Power", $"{RuneCatalog.AtkMultAt(def, fromStars):0.#}x ATK", $"{RuneCatalog.AtkMultAt(def, toStars):0.#}x ATK"));
        }
        lines.Add(new("Blast Radius", $"{def.RadiusMeters:0.#}m", $"{def.RadiusMeters:0.#}m"));
        if (def.BaseHealFraction > 0f)
            lines.Add(new("Party Heal", $"{RuneCatalog.HealFractionAt(def, fromStars) * 100f:0.#}% HP", $"{RuneCatalog.HealFractionAt(def, toStars) * 100f:0.#}% HP"));
        if (def.BaseSummonGauge > 0f)
            lines.Add(new("Summon Gauge", $"+{RuneCatalog.SummonGaugeAt(def, fromStars) * 100f:0.#}%", $"+{RuneCatalog.SummonGaugeAt(def, toStars) * 100f:0.#}%"));
        float curCd = RuneCatalog.CooldownAt(def, fromStars);
        float nextCd = RuneCatalog.CooldownAt(def, toStars);
        if (toStars < RuneCatalog.MaxStars && def.Lv5CooldownSeconds > 0f)
        {
            // Keep Current == Next so Stars 1..4 show a neutral row (no fake upgrade arrow) while advertising the 5★ CD cut.
            string cdLabel = $"{curCd:0.#}s (5★: {def.Lv5CooldownSeconds:0.#}s)";
            lines.Add(new("Cooldown", cdLabel, cdLabel));
        }
        else
        {
            lines.Add(new("Cooldown", $"{curCd:0.#}s", $"{nextCd:0.#}s"));
        }
        if (def.AppliesGlaciate)
            lines.Add(new("Status", "Glaciate for 3s", "Glaciate for 3s"));
        return lines.ToArray();
    }

    public static HeroMasteryInspectSnapshot InspectHeroMastery(int heroIndex, SkillMasteryStyle style, int rank)
    {
        var entry = HeroMasteries[Math.Clamp(heroIndex, 0, HeroMasteries.Length - 1)];
        return InspectHeroMastery(entry.Hero.Kit, style, rank);
    }

    public static HeroMasteryInspectSnapshot InspectHeroMastery(HeroMasteryKit kit, SkillMasteryStyle style, int rank)
    {
        var hero = SkillMasteryCatalog.GetHero(kit);
        var def = hero.GetStyle(style);
        int rk = Math.Clamp(rank, 1, SkillMasteryCatalog.MaxRank);

        long cumulative = 0;
        for (int r = 1; r <= rk; r++)
            cumulative += SkillMasteryCatalog.PriceForRank(r);

        return new HeroMasteryInspectSnapshot(
            Hero: hero,
            Def: def,
            Rank: rk,
            SigilSprite: SkillMasteryCatalog.SigilSpriteFor(def, rk),
            Description: SkillMasteryCatalog.FormatDescription(def, rk),
            RankPriceMsp: SkillMasteryCatalog.PriceForRank(rk),
            CumulativePriceMsp: cumulative,
            Tiers: SkillMasteryCatalog.BuildTiers(def),
            ScalingRows: SkillMasteryCatalog.BuildEffects(def, rk - 1, rk));
    }

    private static AttackCodexEntry[] BuildAttacks()
    {
        var list = new AttackCodexEntry[Progression.SpellCount];
        for (int i = 0; i < Progression.SpellCount; i++)
        {
            var id = (UpgradeId)i;
            var catalyst = Progression.GetCatalyst(id);
            var (element, synergy, role, note, details) = id switch
            {
                UpgradeId.Lapide => ("LIGHT", "STARTER SPELL", "SWORD PILLARS",
                    "You always start a run with it. Swords fall on up to 4 foes, then burst.",
                    "Reach is 18m, or 24m evolved. The sword deals 40% of the damage 0.2s after the cast and the burst deals 60% at 1.3s."),
                UpgradeId.SwordBarrage => ("WATER", "FREEZES WHEN EVOLVED", "MULTI-BURST",
                    "Hits up to 4 nearby foes at once. The evolved form widens the blasts and freezes.",
                    "Each foe is hit by its own burst. Evolved bursts inflict Glaciate for 3s."),
                UpgradeId.Whirlwind => ("WIND", "AREA & DUPLICATOR", "AROUND YOU",
                    "Bursts around you whenever foes are close. Duplicator makes it stronger.",
                    "Extra strikes add 10% power each instead of a second burst."),
                UpgradeId.AbyssalChain => ("DARK", "CASCADING CHAIN", "CHAIN BLAST",
                    "Each blast can jump to another foe. The evolved form ends long chains in a big burst.",
                    "The chance drops with every jump. Each jump deals 20% more damage, or 30% evolved. Evolved chains of 3 jumps or more end in a wider blast at 1.5 times the damage."),
                UpgradeId.FlamePillar => ("FIRE", "OVERLAPS STACK", "HIGH BURST",
                    "The highest base power and damage cap. Overlapping blasts all hit the same foe.",
                    "Every blast deals full damage, so packed groups and large bosses take several at once."),
                UpgradeId.EarthShatter => ("EARTH", "FREEZES", "AROUND YOU",
                    "Freezes every foe around you. Duplicator makes it stronger.",
                    "Inflicts Glaciate for 3s. Extra strikes add 10% power each instead of a second blast."),
                UpgradeId.Skyfall => ("LIGHT", "SBA SYNERGY", "BOSS HUNTER",
                    "Its first strike always hits the foe with the most HP. Skybound Surge makes it stronger.",
                    $"Gains {Progression.SbaDamageBonusPerRank * SpellScheduler.SkyfallSbaSynergyRate * 100.0:0.#}% power for each rank of Skybound Surge."),
                UpgradeId.PhantomFlurry => ("WIND", "SKILL SYNERGY", "WIND / TORNADO",
                    "Leaves winds that keep cutting foes, then collapse. Skill damage makes it stronger.",
                    "Base: 6 hits over 2.8s, then a collapse at 1.5 times the damage. Evolved: 9 hits over 4s, then 2 times the damage."),
                UpgradeId.PrimalCall => ("DARK", "SUMMON SYNERGY", "BOSS HUNTER",
                    "Its first strike always hits the foe with the most HP. Summon damage makes it stronger.",
                    $"Gains {SpellScheduler.SummonAttackSynergyRate * 10_000.0:0.#}% of your summon damage bonus so primal summons lead the way."),
                UpgradeId.GatekeeperSpin => ("PHYSICAL", "STACKING EXPOSURE", "RADIAL SLASHES",
                    "The spin follows you. Duplicator adds slashes. Evolved cuts make foes take more damage from the whole party.",
                    "It evolves with Martial Force. Exposure from this spell counts toward the shared +120% damage-taken limit."),
                UpgradeId.WorldSphere => ("WATER", "MULTICAST SYNERGY", "STANDING SPHERE",
                    "Leaves a sphere that keeps hitting foes, then collapses. Spell Echo makes it stronger.",
                    "Base: hits every 0.5s for 4s, then a collapse at 1.5 times the damage. Evolved: 5.5s, then 2 times the damage and Glaciate."),
                UpgradeId.EventHorizon => ("DARK", "MAGNETISM SYNERGY", "BLACK HOLE",
                    "Black holes pull foes in, then collapse. Magnetism makes it stronger.",
                    "Base: 3 pulses 0.3s apart, then a collapse at 2 times the damage. Evolved: 4 pulses, 2.8 times the damage and Glaciate for 3s. Gains 8% power for each rank of Magnetism."),
                UpgradeId.PrismFracture => ("LIGHT", "LUCK & CRIT SYNERGY", "SHARD BURST",
                    "Shards strike first, then the ground shatters. It crits more often, and luck makes it stronger.",
                    "Base: 60% damage at 0.2s, 40% at 0.6s, +25% crit rate. Evolved: 65% and 55%, +50% crit rate."),
                UpgradeId.Stormcaller => ("LIGHTNING", "CASTS OFTEN", "LIGHTNING STRIKE",
                    "Drops bolts over a wide area. The evolved form adds a heavy thunderclap.",
                    "Evolved: a bolt for 45% damage at 0.5s, then a thunderclap for 75% at 1.3s. It shares the Arcane Haste catalyst with Frost Burst."),
                UpgradeId.ResonanceRing => ("LIGHT", "DUPLICATOR SYNERGY", "EXPANDING RING",
                    "Three waves spread out from you. The evolved form is faster and wider.",
                    "Base waves land at 0.3s, 0.8s and 1.3s; evolved at 0.2s, 0.5s and 0.8s. Extra strikes add 10% power each. It shares the Tempest Reach catalyst with Whirlwind."),
                UpgradeId.ProtoBahamut => ("ASTRAL", "SUMMON SYNERGY", "GROWING BEAM",
                    "Made by fusing two evolved attacks. The beam grows as it burns, then bursts. Summon damage makes it stronger.",
                    $"Base: 9 hits while the beam grows from 7m to 11m, then a burst at 3 times the damage. Evolved (Transcendent Blue, needs Primal Resonance Lv.5, 2 other evolved attacks and 4 bosses defeated): starts at 9m, burst at 3.5 times the damage. Gains {SpellScheduler.SummonAttackSynergyRate * 10_000.0:0.#}% of your summon damage bonus so primal summons lead the way."),
                _ => ("ASTRAL", "SPELL", "SPELL", string.Empty, string.Empty)
            };
            list[i] = new AttackCodexEntry(
                Index: i,
                Id: id,
                Name: Progression.GetDisplayName(id),
                EvolvedName: Progression.GetEvolutionName(id),
                ElementTag: element,
                SynergyTag: synergy,
                RoleTag: role,
                CatalystId: catalyst,
                CatalystName: Progression.GetDisplayName(catalyst),
                BaseDescription: Progression.GetBaseDescription(id),
                EvolutionDescription: Progression.GetEvolutionDescription(id),
                MechanicsNote: note,
                MechanicsDetails: details,
                BaseLv5CooldownSeconds: SpellScheduler.BaseCooldownForRank(id, Progression.SpellMaxRank, evolved: false),
                EvolvedCooldownSeconds: SpellScheduler.BaseCooldownForRank(id, Progression.SpellMaxRank, evolved: true));
        }
        return list;
    }

    private static PassiveCodexEntry[] BuildPassives()
    {
        var ids = Enum.GetValues<UpgradeId>();
        var list = new List<PassiveCodexEntry>(ids.Length - Progression.SpellCount);
        int idx = 0;
        for (int i = Progression.SpellCount; i < ids.Length; i++)
        {
            var id = ids[i];
            var evolves = Progression.GetSpellEvolvedBy(id);
            var (cat, headline, note, details) = id switch
            {
                UpgradeId.Might => ("OFFENSE", "+20% ATK · +100% damage cap per rank",
                    "Helps everything the party does: normal attacks, skills, SBAs and spells.",
                    $"Everyone starts a run with +{Progression.BaseArenaDamageCapBonus:0}% damage cap."),
                UpgradeId.Haste => ("OFFENSE", "-5% cooldowns · +15% SBA gain per rank",
                    "Spells and skills come back sooner, and the SBA gauge fills faster.",
                    "Cooldowns can drop by 60% at most. SBA gain rises 3% for every 1% of cooldown cut, and anything past 60% becomes ATK at half value."),
                UpgradeId.Area => ("OFFENSE", "+15% spell area per rank",
                    "Makes every spell's blast wider.",
                    "Adds together with Area from the Shop."),
                UpgradeId.Amount => ("OFFENSE", "+1 strike per rank (up to Lv. 3)",
                    "Spells hit more spots at once. Abyssal Chain jumps more often, and spells around you hit harder.",
                    "Whirlwind, Earth Shatter and Resonance Ring gain 10% power per extra strike. Strikes past a spell's limit add 12% damage each."),
                UpgradeId.Magnetism => ("UTILITY", "+0.9m pickup radius · +12% XP per rank",
                    "Pulls XP and treasure in from farther away, so you level up sooner. Evolves Event Horizon.",
                    "Event Horizon also gains 8% power for each rank."),
                UpgradeId.Fortune => ("UTILITY", "+15% gold · +15% luck per rank",
                    "More gold and XP, better drops and better chests. Evolves Prism Fracture.",
                    "XP rises 8% per rank. Luck raises rare chest, Green Potion, triple and jackpot chances, and Prism Fracture's power."),
                UpgradeId.Armor => ("DEFENSE", "+5% DEF · +12% max HP per rank",
                    "The party takes less damage and has more HP for the late waves.",
                    "DEF stops at 80%. Anything past that becomes max HP at half value."),
                UpgradeId.Vitality => ("DEFENSE", "+6% HP · +8% crit rate · +15% crit damage",
                    "More HP and slow healing, plus stronger and more frequent crits.",
                    "Heals 0.2% HP per second per rank. Crit rate past 100% becomes extra damage that ignores the damage cap."),
                UpgradeId.Skybound => ("SYNERGY", $"+{Progression.SbaDamageBonusPerRank:0.#}% SBA damage per rank",
                    "Skybound Arts hit far harder, and Skyfall gains power.",
                    "The bonus is added after the damage cap."),
                UpgradeId.ArcaneArts => ("SYNERGY", $"+{Progression.SkillDamageBonusPerRank:0.#}% skill damage · +{Progression.SkillCapBonusPerRank:0.#}% skill cap per rank",
                    "Party skills hit far harder, and Phantom Flurry gains power.",
                    $"The skill damage is added after the damage cap. Phantom Flurry gains {SpellScheduler.PhantomFlurrySkillSynergyRate * 10_000.0:0.#}% of it."),
                UpgradeId.PrimalResonance => ("SYNERGY", $"+{Progression.SummonDamageBonusPerRank:0.#}% summon damage per rank",
                    "Primal summons hit far harder; Primal Call and Proto Bahamut gain a reduced share.",
                    $"The bonus is added after the damage cap and stops at +{CritOverflow.MaxSummonBonusPercent:N0}%. Anything past that becomes ATK at half value. Attack skills (Primal Call and Proto Bahamut) gain {SpellScheduler.SummonAttackSynergyRate * 10_000.0:0.#}% of it."),
                UpgradeId.MartialForce => ("OFFENSE", $"+{Progression.NormalAttackBonusPerRank}% normal attack damage per rank",
                    "Helps melee, ranged and combo finisher hits. Evolves Gatekeeper Spin.",
                    "The bonus is added after the damage cap."),
                UpgradeId.SpellEcho => ("SYNERGY", "+10% multicast chance per rank",
                    "Each spell has a chance to cast again for free. World Sphere gains power.",
                    "The echo follows 0.4s later and picks new targets. World Sphere gains half of your multicast chance as power."),
                _ => ("PASSIVE", string.Empty, string.Empty, string.Empty)
            };
            list.Add(new PassiveCodexEntry(
                Index: idx++,
                Id: id,
                Name: Progression.GetDisplayName(id),
                MaxRank: Progression.MaxRank(id),
                CategoryTag: cat,
                PerRankHeadline: headline,
                Description: Progression.GetBaseDescription(id),
                MechanicsNote: note,
                MechanicsDetails: details,
                EvolvesSpellId: evolves,
                EvolvesSpellName: evolves is { } s ? Progression.GetDisplayName(s) : null,
                EvolvedResultName: evolves is { } s2 ? Progression.GetEvolutionName(s2) : null));
        }
        return list.ToArray();
    }

    private static RuneCodexEntry[] BuildRunes()
    {
        long totalToMax = 0;
        for (int star = 1; star <= RuneCatalog.MaxStars; star++)
            totalToMax += RuneCatalog.PriceForStar(star);

        var list = new RuneCodexEntry[RuneCatalog.All.Length];
        for (int i = 0; i < RuneCatalog.All.Length; i++)
            list[i] = new RuneCodexEntry(i, RuneCatalog.All[i], totalToMax);
        return list;
    }

    private static string[] BuildRuneCategories()
    {
        string[] preferredOrder = ["Attack", "Defense", "Support", "Special", "Trait"];
        var cats = new List<string> { "All" };
        foreach (var cat in preferredOrder)
            if (RuneCatalog.All.Any(d => d.Category == cat)) cats.Add(cat);
        foreach (var def in RuneCatalog.All)
            if (!cats.Contains(def.Category)) cats.Add(def.Category);
        return cats.ToArray();
    }

    private static HeroMasteryCodexEntry[] BuildHeroMasteries()
    {
        var heroes = SkillMasteryCatalog.Heroes;
        var list = new HeroMasteryCodexEntry[heroes.Length];
        for (int i = 0; i < heroes.Length; i++)
        {
            var hero = heroes[i];
            list[i] = new HeroMasteryCodexEntry(
                Index: i,
                Hero: hero,
                Masteries: [hero.Insight, hero.Essence, hero.Crux],
                TotalCostPerMasteryMsp: SkillMasteryCatalog.TotalCostPerMasteryMsp,
                TotalCostPerHeroMsp: SkillMasteryCatalog.TotalCostPerHeroMsp);
        }
        return list;
    }
}
