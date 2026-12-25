namespace ChaosSurvivors;

internal sealed record RolanExKeystoneDef(
    int PassiveIndex,
    UpgradeId PassiveId,
    string PassiveName,
    string ExStatStep,
    string KeystoneName,
    string Description,
    string Details,
    string HookSurface);

internal sealed record RolanSubstatDef(
    RolanSubstatKind Kind,
    string Name,
    string ShortLabel,
    int Weight,
    float[] TierValues,
    string UnitSuffix,
    string Channel);

internal sealed record RolanSpellModDef(
    RolanSpellModKind Kind,
    string Name,
    string TriggerLabel,
    float[] TierValues,
    string Effect,
    string Details,
    bool ScalesWithCast = false,
    float ShownPerPoint = 1f,
    int MaxStacks = 1,
    float DurationSeconds = 0f,
    float IcdSeconds = 0f);

/// <summary>
/// Authoritative Rolan endgame encounter catalog: 13 Passive EX Keystones, 13 Passive Substat Affixes
/// across C..S++ tiers, 10 Evolved-Spell Support Modifiers with CastProcCoeff normalization,
/// Transmarvel Voucher costs, visit budgets, and phase/cadence constants.
/// </summary>
internal static class RolanCatalog
{
    // Single source of truth for every Transmarvel Voucher price (spend checks, block reasons,
    // UI copy, previews, tests and docs derive from these constants). The x10 multiplier was
    // requested as a Chaos++ Survivors economy knob; visit limits, voucher cap (99,999) and
    // native atomic spending are unchanged.
    public const int VoucherCostMultiplier = 10;
    public const int ExCostVouchers = 3 * VoucherCostMultiplier;
    public const int SpellModCostVouchers = 2 * VoucherCostMultiplier;
    public const int SubstatRollCostNoLocks = 1 * VoucherCostMultiplier;
    public const int SubstatRollCostOneLock = 2 * VoucherCostMultiplier;
    public const int SubstatRollCostTwoLocks = 4 * VoucherCostMultiplier;
    public const int MaxExPromotionsPerVisit = 1;
    public const int MaxRollsPerVisit = 8;
    public const int SubstatSlotsPerPassive = 3;
    public const int MaxLockedSubstatSlots = 2;

    // Schedule constants (30:00 standard run):
    // - Guaranteed 15:00 anchor (900s remaining / 900s elapsed; Historiath yields her single 15:00 slot once).
    // - Probabilistic :30 slots every 2 minutes thereafter: 17:30, 19:30, 21:30, 23:30, 25:30, 27:30 (zero overlap).
    // - Phase 2 unlocks strictly at <10:00 remaining (elapsed > 20:00 on a 30:00 run).
    public const int AnchorRemainingSeconds = 900;
    public const int AnchorElapsedSeconds = 900;
    public const int AnchorTick = AnchorElapsedSeconds * RunDirector.TicksPerSecond;
    public const int Phase2UnlockRemainingSeconds = 600;
    public const int CadenceStartElapsedSeconds = 1050; // 17:30
    public const int CadenceIntervalSeconds = 120;      // every 2 minutes (:30 slots)
    public const int StayDurationSeconds = 30;
    public const int StayDurationTicks = StayDurationSeconds * RunDirector.TicksPerSecond;
    public const float InteractRadius = 4.5f;
    public const float BaseSpawnChance = 0.60f;
    public const float MaxSpawnChance = 0.80f;
    public const int PityMissLimit = 1;

    // Managed Shield & Vulnerability policy constants:
    public const float ShieldMaxFraction = 0.50f;
    public const float ShieldHoldSeconds = 3.0f;
    public const int ShieldHoldTicks = 30;
    public const float ShieldDecayFractionPerSecond = 0.04f;
    public const int AegisWeaveIntervalTicks = 100; // 10.0s
    public const int AegisReflectIcdTicks = 20;     // 2.0s
    public const float AegisReflectRadius = 6.0f;
    public const float AegisReflectMultiplier = 3.0f;
    public const int SecondWindIcdTicks = 900;      // 90.0s
    public const int SecondWindDrTicks = 30;        // 3.0s
    public const float SecondWindDrFraction = 0.50f;
    public const float SecondWindHealFraction = 0.35f;
    public const float SecondWindPurgeRadius = 8.0f;
    public const int CombinedVulnerabilityCapPercent = EnemyVulnerabilityBucket.MaxCombinedVulnerabilityPercent; // +120%

    // Live SpellScheduler evolved cooldowns span 31.275s..63.45s (median ~45.5s).
    // ReferenceEvoCooldownSeconds = 45.0f preserves true CastProcCoeff differentiation [0.70..1.41] across all 16 spells,
    // while CastProcCoeffForCooldown(cd, 3.2f) exposes the exact prototype formula clamp(cd / ref, 0.35, 1.50).
    public const float ReferenceEvoCooldownSeconds = 45.0f;
    public const float MinCastProcCoeff = 0.35f;
    public const float MaxCastProcCoeff = 1.50f;

    public static readonly int[] TierWeights = [32, 28, 20, 12, 6, 2];
    public static readonly float[] TierMultipliers = [1.00f, 1.35f, 1.75f, 2.25f, 2.80f, 3.50f];
    public static readonly string[] TierLabels = ["C", "B", "A", "S", "S+", "S++"];

    public static string TierLabel(RolanTier tier) =>
        (uint)tier < (uint)TierLabels.Length ? TierLabels[(int)tier] : "C";

    public static int SubstatRollCost(int lockedCount) => lockedCount switch
    {
        <= 0 => SubstatRollCostNoLocks,
        1 => SubstatRollCostOneLock,
        _ => SubstatRollCostTwoLocks,
    };

    public static bool IsPhase2Unlocked(int activeTicks, int durationSeconds)
    {
        int totalTicks = Math.Max(1, durationSeconds) * RunDirector.TicksPerSecond;
        int remainingTicks = totalTicks - activeTicks;
        return remainingTicks < Phase2UnlockRemainingSeconds * RunDirector.TicksPerSecond;
    }

    public static double Phase2RemainingSeconds(int activeTicks, int durationSeconds)
    {
        int totalTicks = Math.Max(1, durationSeconds) * RunDirector.TicksPerSecond;
        int unlockTick = Math.Max(0, totalTicks - Phase2UnlockRemainingSeconds * RunDirector.TicksPerSecond + 1);
        int remTicks = Math.Max(0, unlockTick - activeTicks);
        return remTicks / (double)RunDirector.TicksPerSecond;
    }

    public static float CastProcCoeffForCooldown(float baseEvoCooldownSeconds, float referenceSeconds = 3.2f)
    {
        if (!float.IsFinite(baseEvoCooldownSeconds) || baseEvoCooldownSeconds <= 0f)
            return MinCastProcCoeff;
        float denom = float.IsFinite(referenceSeconds) && referenceSeconds > 0.1f ? referenceSeconds : 3.2f;
        return Math.Clamp(baseEvoCooldownSeconds / denom, MinCastProcCoeff, MaxCastProcCoeff);
    }

    public static float CastProcCoeff(UpgradeId spellId)
    {
        if ((int)spellId < 0 || (int)spellId >= Progression.SpellCount)
            return 1.0f;
        float evoCd = SpellScheduler.BaseCooldownForRank(spellId, Progression.SpellMaxRank, evolved: true);
        return CastProcCoeffForCooldown(evoCd, ReferenceEvoCooldownSeconds);
    }

    public static RolanTier RollTier(RunRandom rng, bool minBTier)
    {
        int start = minBTier ? (int)RolanTier.B : (int)RolanTier.C;
        int total = 0;
        for (int i = start; i < TierWeights.Length; i++)
            total += TierWeights[i];
        int roll = rng.Next(total);
        int acc = 0;
        for (int i = start; i < TierWeights.Length; i++)
        {
            acc += TierWeights[i];
            if (roll < acc) return (RolanTier)i;
        }
        return RolanTier.SPlusPlus;
    }

    public static RolanSubstatRoll RollSubstat(RunRandom rng, bool minBTier, bool locked = false)
    {
        int totalWeight = 0;
        for (int i = 0; i < Substats.Length; i++)
            totalWeight += Substats[i].Weight;
        int pick = rng.Next(totalWeight);
        int acc = 0;
        RolanSubstatDef chosen = Substats[0];
        for (int i = 0; i < Substats.Length; i++)
        {
            acc += Substats[i].Weight;
            if (pick < acc) { chosen = Substats[i]; break; }
        }
        var tier = RollTier(rng, minBTier);
        return new RolanSubstatRoll(chosen.Kind, tier, chosen.TierValues[(int)tier], locked);
    }

    public static RolanSpellModRoll RollSpellModifier(RunRandom rng, bool minBTier)
    {
        var def = SpellMods[rng.Next(SpellMods.Length)];
        var tier = RollTier(rng, minBTier);
        float primary = def.TierValues[(int)tier];
        float secondary = def.Kind == RolanSpellModKind.FrostbindTether ? 15f : 0f;
        return new RolanSpellModRoll(def.Kind, tier, primary, secondary);
    }

    // Description says what the player gets; Details holds limits, stacking and timers (V / R3 in the shop and in F4).
    private const string ShieldRules = "Shields from every source share one limit of 50% max HP. They hold for 3s, then fade by 4% of max HP per second.";

    public static readonly RolanExKeystoneDef[] ExKeystones =
    [
        new(0, UpgradeId.Might, "Astral Might", "+20% ATK, +100% damage cap", "Sovereign Overdrive",
            "Damage cap above +200% turns into extra damage, up to +60%. Your spells also hit bosses and minibosses 15% harder.",
            "Every 1% of damage cap above +200% adds 0.15% damage after the cap. The full +60% needs +600% damage cap.",
            "PartyPassiveStats + SpellScheduler"),
        new(1, UpgradeId.Haste, "Arcane Haste", "-5% cooldowns (past the 60% limit: double SBA gain)", "Chrono Cascade",
            "Every 5th spell cast brings your other spells back 1s sooner and cuts party skill cooldowns by 15% for 2.5s.",
            "Echoes and free casts count toward the 5. Happens at most once every 2.5s.",
            "SpellScheduler + NativeBridge"),
        new(2, UpgradeId.Area, "Tempest Reach", "+15% spell area", "Horizon Singularity",
            "Foes near the edge of a spell's blast take 35% more damage from it.",
            "The edge is the outer 35% of the blast radius. Each foe can take the bonus once every 1.5s.",
            "SpellScheduler"),
        new(3, UpgradeId.Amount, "Duplicator", "+1 extra strike", "Echo Convergence",
            "Strikes past a spell's limit add 22% damage each instead of 12%. Every 4th spell cast also fires an extra volley at the foe with the most HP within 18m.",
            "Echoes count toward the 4 casts, but only a normal cast fires the extra volley.",
            "SpellScheduler"),
        new(4, UpgradeId.Magnetism, "Magnetism", "+1.2m pickup radius", "Graviton Harvest",
            "Every 5 pickups give +2% ATK and -1% cooldowns for 8s, up to +30% ATK and -15% cooldowns. Every 10s, pickups within 35m fly to you.",
            "Up to 15 stacks. While you have stacks, any pickup restarts the 8s timer.",
            "PickupField + Progression"),
        new(5, UpgradeId.Fortune, "Fortune", "+20% luck", "Gilded Providence",
            "Rolan never rolls grade C. Every 500 Gold you hold adds +1% damage, up to +40%. Triple and jackpot chests are 15% more likely.",
            "The damage is added after the damage cap and drops if a wager costs you Gold. Grade C's chance is shared among the higher grades.",
            "RolanEngine + RewardOdds"),
        new(6, UpgradeId.Armor, "Aegis Plate", "+12% max HP, +5% DEF", "Citadel Aegis",
            "Every 10s the party gains a shield worth 20% of max HP. While anyone is shielded, the party has +25% damage cap, and damage a shield absorbs strikes foes within 6m for 3 times as much.",
            ShieldRules + " Each member strikes back at most once every 2s.",
            "ApplyIncomingDamageModifiers"),
        new(7, UpgradeId.Vitality, "Vitality", "+6% max HP, +8% crit rate, +15% crit damage, +0.2% HP per second", "Phoenix Overbloom",
            "Half of any healing past full HP becomes a shield. Once every 90s, a killing blow heals you for 35% HP instead, halves damage for 3s and blasts foes within 8m.",
            "Each party member has their own 90s timer. " + ShieldRules,
            "ApplyIncomingDamageModifiers + Heal"),
        new(8, UpgradeId.Skybound, "Skybound Surge", $"+{Progression.SbaDamageBonusPerRank:0.#}% SBA damage", "Astral Chainburst",
            "A Skybound Art gives 12s of +40% SBA gain and +35% spell damage, and makes Skyfall and Proto Bahamut ready at once.",
            "The two spells become ready at most once every 20s. The spell damage is added after the damage cap.",
            "NativeBridge SBA + SpellScheduler"),
        new(9, UpgradeId.ArcaneArts, "Arcane Arts", $"+{Progression.SkillDamageBonusPerRank:0.#}% skill damage, +{Progression.SkillCapBonusPerRank:0.#}% skill damage cap", "Spellweaver's Conduit",
            "Landing a skill casts one of your spells for free. Each spell hit adds +3% skill damage for 6s, up to +30%.",
            "The free cast uses your spell with the shortest cooldown, at most once every 2.5s. Every spell hit restarts the 6s timer.",
            "Skill Event + SpellScheduler"),
        new(10, UpgradeId.PrimalResonance, "Primal Resonance", $"+{Progression.SummonDamageBonusPerRank:0.#}% summon damage (limit +{CritOverflow.MaxSummonBonusPercent:N0}%)", "Sovereign Awakening",
            "Primal Call and Proto Bahamut hits explode for 35% of their damage within 7m. Boss kills refill 15% of the summon gauge, and so does every 45s of a boss fight.",
            "Each foe can set off one explosion per second. Summon damage past the limit becomes ATK at half value.",
            "SpellScheduler + Summon"),
        new(11, UpgradeId.SpellEcho, "Spell Echo", "+10% multicast chance", "Twin Paradox",
            "Echoed casts deal 25% more damage. Multicast chance past 100% becomes a chance for a third cast.",
            "At 120% multicast the third cast has a 20% chance. It deals 65% damage. For augments that work on cast, an echo is 1.5 times as strong.",
            "SpellScheduler"),
        new(12, UpgradeId.MartialForce, "Martial Force", $"+{Progression.NormalAttackBonusPerRank}% normal attack damage", "Relentless Vanguard",
            "Every 8th normal attack hit adds a 5m cleave. Foes it hits take 15% more damage from everyone for 6s.",
            "Hits are counted for each party member, with at most one cleave every 1.5s. The cleave grows with ATK, normal attack damage and damage cap.",
            "CombatEvents + VulnerabilityBucket"),
    ];

    public static readonly RolanSubstatDef[] Substats =
    [
        new(RolanSubstatKind.MaxHpPct, "Max HP", "Max HP", 10, [3.0f, 4.1f, 5.3f, 6.8f, 8.4f, 10.5f], "%", "MaxHpBonus"),
        new(RolanSubstatKind.Armor, "Defense", "DEF", 10, [2.0f, 2.7f, 3.5f, 4.5f, 5.6f, 7.0f], "", "ArmorBonus"),
        new(RolanSubstatKind.HpRegen, "HP Regeneration", "HP Regen", 8, [0.08f, 0.11f, 0.14f, 0.18f, 0.22f, 0.28f], "% / s", "RecoveryPerSecond"),
        new(RolanSubstatKind.Attack, "Attack", "ATK", 10, [3.0f, 4.1f, 5.3f, 6.8f, 8.4f, 10.5f], "%", "MightBonus"),
        new(RolanSubstatKind.DamageCap, "Damage Cap", "Damage Cap", 9, [10f, 14f, 18f, 23f, 28f, 35f], "%", "DamageCapBonus"),
        new(RolanSubstatKind.NormalAttackDmg, "Normal Attack Damage", "Normal Attack", 9, [10f, 14f, 18f, 23f, 28f, 35f], "%", "NormalAttackDamageBonus"),
        new(RolanSubstatKind.SkillDmg, "Skill Damage", "Skill Damage", 9, [6f, 8f, 11f, 14f, 17f, 21f], "%", "SkillDamageBonus"),
        new(RolanSubstatKind.SbaDmg, "SBA Damage", "SBA Damage", 8, [25f, 34f, 44f, 56f, 70f, 88f], "%", "SbaDamageBonus"),
        new(RolanSubstatKind.SummonDmg, "Summon Damage", "Summon Damage", 8, [30f, 41f, 53f, 68f, 84f, 105f], "%", "SummonDamageBonus"),
        new(RolanSubstatKind.CritRate, "Crit Rate", "Crit Rate", 8, [2.0f, 2.7f, 3.5f, 4.5f, 5.6f, 7.0f], "%", "CritRateBonus"),
        new(RolanSubstatKind.CritDamage, "Crit Damage", "Crit Damage", 9, [4.0f, 5.4f, 7.0f, 9.0f, 11.2f, 14.0f], "%", "CritDamageBonus"),
        new(RolanSubstatKind.CooldownReduction, "Cooldown Reduction", "Cooldown Cut", 6, [1.0f, 1.4f, 1.8f, 2.3f, 2.8f, 3.5f], "%", "AbilityCooldownReductionBonus"),
        new(RolanSubstatKind.Area, "Spell Area", "Spell Area", 7, [2.5f, 3.4f, 4.4f, 5.6f, 7.0f, 8.8f], "%", "AreaScale"),
    ];

    public static readonly RolanSpellModDef[] SpellMods =
    [
        new(RolanSpellModKind.RendingMark, "Rending Mark", "On Hit", [4f, 5f, 6f, 7f, 8f, 10f],
            "Each hit makes the foe take +{0:0}% damage for 6s, up to 6 times.",
            "This spell marks the same foe at most once every 0.6s, and each mark restarts the 6s. All damage-taken marks together stop at +120%.",
            MaxStacks: 6, DurationSeconds: 6.0f, IcdSeconds: 0.6f),
        new(RolanSpellModKind.AegisWeave, "Aegis Weave", "On Cast", [1.5f, 1.9f, 2.3f, 2.7f, 3.1f, 3.5f],
            "Each cast shields the party for {0:0.0}% of max HP.",
            ShieldRules, ScalesWithCast: true, DurationSeconds: 3.0f),
        new(RolanSpellModKind.SiphonPulse, "Siphon Pulse", "On Cast", [0.8f, 1.0f, 1.3f, 1.6f, 1.9f, 2.2f],
            "Each cast heals the party for {0:0.0}% of max HP.",
            "Heals at most once every 0.8s. With Vitality EX, healing past full HP becomes a shield.", ScalesWithCast: true, IcdSeconds: 0.8f),
        new(RolanSpellModKind.SbaDynamo, "SBA Dynamo", "On Cast", [0.6f, 0.8f, 1.0f, 1.3f, 1.5f, 1.8f],
            "Each cast gives the party +{0:0.#}% SBA gain for 4s.",
            "A new cast keeps half of the last bonus and adds its own, up to +60%. Works at most once every second.",
            ScalesWithCast: true, ShownPerPoint: 10f, DurationSeconds: 4.0f, IcdSeconds: 1.0f),
        new(RolanSpellModKind.ChronoSpark, "Chrono Spark", "On Cast", [12f, 16f, 20f, 25f, 30f, 35f],
            "Each cast has a {0:0}% chance to bring your other spells back 0.5s sooner and cut party skill cooldowns by 12% for 4s.",
            "The chance is rolled at most once every 1.5s.", ScalesWithCast: true, DurationSeconds: 4.0f, IcdSeconds: 1.5f),
        new(RolanSpellModKind.ExecutionersEdge, "Executioner's Edge", "On Hit", [18f, 24f, 31f, 38f, 46f, 55f],
            "Deals {0:0}% more damage to foes at 40% HP or less.",
            "Multiplies with every other damage bonus."),
        new(RolanSpellModKind.BossBreaker, "Boss Breaker", "On Hit", [15f, 20f, 26f, 32f, 38f, 45f],
            "Deals {0:0}% more damage to bosses and minibosses.",
            "Multiplies with every other damage bonus."),
        new(RolanSpellModKind.FrostbindTether, "Frostbind Tether", "On Hit", [10f, 13f, 17f, 21f, 24f, 28f],
            "Each hit has a {0:0}% chance to freeze the foe with Glaciate for 3s. This spell deals 15% more damage to foes it froze.",
            "The same foe can be frozen this way once every 3s.", DurationSeconds: 3.0f, IcdSeconds: 3.0f),
        new(RolanSpellModKind.ChainDetonation, "Chain Detonation", "On Kill", [8f, 10f, 13f, 16f, 19f, 22f],
            "Foes this spell kills explode for {0:0}% of their max HP within 5m.",
            "An explosion deals at most 3 times the spell's damage cap, with at most one every 0.3s.", IcdSeconds: 0.25f),
        new(RolanSpellModKind.OverclockSurge, "Overclock Surge", "On Cast", [4f, 5.5f, 7f, 8.5f, 10f, 12f],
            "Each cast adds +{0:0.#}% damage to this spell for 8s, up to 5 times.",
            "Gains at most one stack every 0.8s, and each cast restarts the 8s.", MaxStacks: 5, DurationSeconds: 8.0f, IcdSeconds: 0.8f),
    ];

    public static RolanExKeystoneDef GetKeystone(UpgradeId passiveId) =>
        ExKeystones[Math.Clamp((int)passiveId - Progression.SpellCount, 0, ExKeystones.Length - 1)];

    public static RolanExKeystoneDef GetKeystoneByIndex(int passiveIndex) =>
        ExKeystones[Math.Clamp(passiveIndex, 0, ExKeystones.Length - 1)];

    public static RolanSubstatDef GetSubstat(RolanSubstatKind kind) =>
        Substats[Math.Clamp((int)kind, 0, Substats.Length - 1)];

    public static RolanSpellModDef? GetSpellMod(RolanSpellModKind kind) =>
        kind is >= RolanSpellModKind.RendingMark and <= RolanSpellModKind.OverclockSurge
            ? SpellMods[(int)kind - 1]
            : null;

    public static string FormatSubstatValue(RolanSubstatKind kind, float value)
    {
        var def = GetSubstat(kind);
        return kind switch
        {
            RolanSubstatKind.HpRegen => $"+{value:0.00}{def.UnitSuffix}",
            RolanSubstatKind.DamageCap or RolanSubstatKind.NormalAttackDmg or RolanSubstatKind.SkillDmg or
            RolanSubstatKind.SbaDmg or RolanSubstatKind.SummonDmg => $"+{value:0}{def.UnitSuffix}",
            _ => $"+{value:0.#}{def.UnitSuffix}",
        };
    }

    /// <summary>What an augment does on this spell, with the spell's own strength already worked in.</summary>
    public static string FormatSpellModSummary(RolanSpellModRoll? roll, float castProcCoeff = 1f)
    {
        if (roll is not { Kind: not RolanSpellModKind.None } r || GetSpellMod(r.Kind) is not { } def)
            return "No augment equipped.";
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, def.Effect, ShownValue(def, r.PrimaryValue, castProcCoeff));
    }

    /// <summary>The effect line for every grade at once: "10% to 28%".</summary>
    public static string EffectRange(RolanSpellModDef def) =>
        System.Text.RegularExpressions.Regex.Replace(def.Effect, @"\{0:[^}]*\}%",
            FormattableString.Invariant($"{ShownValue(def, def.TierValues[0], 1f):0.#}% to {ShownValue(def, def.TierValues[^1], 1f):0.#}%"));

    /// <summary>The number in the effect line. Chances stop at 100%, as the engine does.</summary>
    public static float ShownValue(RolanSpellModDef def, float value, float castProcCoeff)
    {
        float shown = value * def.ShownPerPoint * (def.ScalesWithCast ? castProcCoeff : 1f);
        return def.Kind == RolanSpellModKind.ChronoSpark ? Math.Min(100f, shown) : shown;
    }

    /// <summary>Limits and timers, plus why this spell's number differs from the grade's base value.</summary>
    public static string SpellModDetails(RolanSpellModRoll? roll, float castProcCoeff = 1f)
    {
        if (roll is not { Kind: not RolanSpellModKind.None } r || GetSpellMod(r.Kind) is not { } def)
            return "";
        if (!def.ScalesWithCast || MathF.Abs(castProcCoeff - 1f) < 0.01f) return def.Details;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{(castProcCoeff > 1f ? "Slow" : "Fast")} spell: {MathF.Abs(castProcCoeff - 1f) * 100f:0}% {(castProcCoeff > 1f ? "stronger" : "weaker")} than the base {r.PrimaryValue * def.ShownPerPoint:0.##}%. {def.Details}");
    }
}
