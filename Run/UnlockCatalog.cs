namespace ChaosSurvivors;

internal enum UnlockCategory
{
    Attacks = 0,
    Passives = 1,
    Runes = 2,
    Encounters = 3,
    Legacy = 4,
}

internal readonly record struct UnlockProgressStats(
    int CompletedRuns,
    int TotalKills,
    int TotalBossesDefeated,
    int TotalChestsOpened,
    int TotalEvolutions,
    int TotalRunesPurchased,
    int TotalLegacyRanks,
    int TotalMimicKills,
    int BestSurvivalSeconds,
    int BestLevel,
    int BestSingleRunKills,
    int BestSingleRunEvolutions,
    long BestRunGold,
    int CurrentRunKills = 0,
    int CurrentRunBosses = 0,
    int CurrentRunLevel = 0,
    int CurrentRunSurvivalSeconds = 0,
    int CurrentRunEvolutions = 0,
    long CurrentRunGold = 0,
    bool CurrentRunVictory = false,
    int TotalVictories = 0);

internal sealed record UnlockDef(
    string Id,
    string Title,
    string Category,
    UnlockCategory CategoryKind,
    string RewardLabel,
    string ConditionText,
    string IconKey,
    Func<UnlockProgressStats, (long Current, long Target)> Measure,
    UpgradeId[]? UnlocksUpgrades = null,
    RuneId[]? UnlocksRunes = null,
    string[]? UnlocksMetaIds = null,
    string? UnlocksEncounter = null);

/// <summary>
/// Vampire Survivors-style progression unlocks earned through challenges and milestones.
/// Starter spells, passives, runes, legacy upgrades, and Sierokarte are available from Run 1;
/// completing milestones unlocks new weapons, passives, rune packs, encounters, and advanced legacy upgrades.
/// </summary>
internal static class UnlockCatalog
{
    public const string EncounterHistoriath = "encounter_historiath";
    public const string EncounterWager = "encounter_wager";
    public const string EncounterRolan = "encounter_rolan";
    public const int ProtoBahamutUnlockEvolutions = 12;

    public static readonly string[] Categories = ["All", "Attacks", "Passives", "Runes", "Encounters", "Shop"];

    public static readonly UnlockDef[] All =
    [
        // ---- Attacks (10 unlockable weapons; 6 starter weapons always unlocked) ----
        new("atk_skyfall", "Skybound Initiate", "Attacks", UnlockCategory.Attacks,
            "Attack · Skyfall", "Reach Level 18 in a single run.", "Skyfall",
            s => (Math.Max(s.BestLevel, s.CurrentRunLevel), 18),
            UnlocksUpgrades: [UpgradeId.Skyfall]),

        new("atk_phantom_flurry", "Gale Chaser", "Attacks", UnlockCategory.Attacks,
            "Attack · Phantom Flurry", "Defeat 3,500 enemies total across runs.", "Phantom Flurry",
            s => (s.TotalKills, 3_500),
            UnlocksUpgrades: [UpgradeId.PhantomFlurry]),

        new("atk_primal_call", "Primal Awakening", "Attacks", UnlockCategory.Attacks,
            "Attack · Primal Call", "Defeat 10 Bosses total across runs.", "Primal Call",
            s => (s.TotalBossesDefeated, 10),
            UnlocksUpgrades: [UpgradeId.PrimalCall]),

        new("atk_world_sphere", "Arcarum Scholar", "Attacks", UnlockCategory.Attacks,
            "Attack · World Sphere", "Evolve 4 Attack spells total across runs.", "World Sphere",
            s => (s.TotalEvolutions, 4),
            UnlocksUpgrades: [UpgradeId.WorldSphere]),

        new("atk_gatekeeper_spin", "Blade Tempest", "Attacks", UnlockCategory.Attacks,
            "Attack · Gatekeeper Spin", "Survive 6:00 in a single run.", "Gatekeeper Spin",
            s => (Math.Max(s.BestSurvivalSeconds, s.CurrentRunSurvivalSeconds), 360),
            UnlocksUpgrades: [UpgradeId.GatekeeperSpin]),

        new("atk_event_horizon", "Singularity Seeker", "Attacks", UnlockCategory.Attacks,
            "Attack · Event Horizon", "Open 100 Treasure Chests total.", "Event Horizon",
            s => (s.TotalChestsOpened, 100),
            UnlocksUpgrades: [UpgradeId.EventHorizon]),

        new("atk_prism_fracture", "Prismatic Vault", "Attacks", UnlockCategory.Attacks,
            "Attack · Prism Fracture", "Earn 10,000 Gold in a single run.", "Prism Fracture",
            s => (Math.Max(s.BestRunGold, s.CurrentRunGold), 10_000),
            UnlocksUpgrades: [UpgradeId.PrismFracture]),

        new("atk_stormcaller", "Thunderlord", "Attacks", UnlockCategory.Attacks,
            "Attack · Stormcaller", "Defeat 10,000 enemies total across runs.", "Stormcaller",
            s => (s.TotalKills, 10_000),
            UnlocksUpgrades: [UpgradeId.Stormcaller]),

        new("atk_resonance_ring", "Harmonic Pulse", "Attacks", UnlockCategory.Attacks,
            "Attack · Resonance Ring", "Survive 12:00 in a single run.", "Resonance Ring",
            s => (Math.Max(s.BestSurvivalSeconds, s.CurrentRunSurvivalSeconds), 720),
            UnlocksUpgrades: [UpgradeId.ResonanceRing]),

        new("atk_proto_bahamut", "Wings of the Sky", "Attacks", UnlockCategory.Attacks,
            "Union · Proto Bahamut", "Evolve 12 attack spells in total, across runs.", "Proto Bahamut",
            s => (s.TotalEvolutions, ProtoBahamutUnlockEvolutions),
            UnlocksUpgrades: [UpgradeId.ProtoBahamut]),

        // ---- Passives (6 unlockable passives; 7 starter passives always unlocked) ----
        new("pas_duplicator", "Twin Barrage", "Passives", UnlockCategory.Passives,
            "Passive · Duplicator", "Reach Level 32 in a single run.", "Duplicator",
            s => (Math.Max(s.BestLevel, s.CurrentRunLevel), 32),
            UnlocksUpgrades: [UpgradeId.Amount]),

        new("pas_skybound", "Skybound Overdrive", "Passives", UnlockCategory.Passives,
            "Passive · Skybound Surge", "Survive 10:00 in a single run.", "Skybound Surge",
            s => (Math.Max(s.BestSurvivalSeconds, s.CurrentRunSurvivalSeconds), 600),
            UnlocksUpgrades: [UpgradeId.Skybound]),

        new("pas_arcane_arts", "Arcane Adept", "Passives", UnlockCategory.Passives,
            "Passive · Arcane Arts", "Evolve 7 Attack spells total across runs.", "Arcane Arts",
            s => (s.TotalEvolutions, 7),
            UnlocksUpgrades: [UpgradeId.ArcaneArts]),

        new("pas_primal_resonance", "Astral Bond", "Passives", UnlockCategory.Passives,
            "Passive · Primal Resonance", "Defeat 8 Bosses total across runs.", "Primal Resonance",
            s => (s.TotalBossesDefeated, 8),
            UnlocksUpgrades: [UpgradeId.PrimalResonance]),

        new("pas_martial_force", "Relentless Vanguard", "Passives", UnlockCategory.Passives,
            "Passive · Martial Force", "Defeat 2,000 enemies in a single run.", "Martial Force",
            s => (Math.Max(s.BestSingleRunKills, s.CurrentRunKills), 2_000),
            UnlocksUpgrades: [UpgradeId.MartialForce]),

        new("pas_spell_echo", "Echoes of Eternity", "Passives", UnlockCategory.Passives,
            "Passive · Spell Echo", "Survive 15:00 in a single run or win a run.", "Spell Echo",
            s => (s.TotalVictories > 0 || s.CurrentRunVictory ? 900 : Math.Max(s.BestSurvivalSeconds, s.CurrentRunSurvivalSeconds), 900),
            UnlocksUpgrades: [UpgradeId.SpellEcho]),

        // ---- Runes (4 packs unlocking 7 advanced Sierokarte Runes; 6 starter Runes always unlocked) ----
        new("rune_storm_frost", "Storm & Frost", "Runes", UnlockCategory.Runes,
            "Runes · Tempest Surge & Glacial Nova", "Purchase 4 Runes from Sierokarte.", "Tempest Surge",
            s => (s.TotalRunesPurchased, 4),
            UnlocksRunes: [RuneId.TempestSurge, RuneId.GlacialNova]),

        new("rune_grim_harvester", "Grim Harvester", "Runes", UnlockCategory.Runes,
            "Runes · Executioner's Mark & Reaper's Harvest", "Defeat 20 Bosses total across runs.", "Executioner's Mark",
            s => (s.TotalBossesDefeated, 20),
            UnlocksRunes: [RuneId.ExecutionersMark, RuneId.ReapersHarvest]),

        new("rune_blood_shadow", "Blood & Starlight", "Runes", UnlockCategory.Runes,
            "Runes · Berserker's Heart & Astral Overdrive", "Reach Level 38 in a single run.", "Berserker's Heart",
            s => (Math.Max(s.BestLevel, s.CurrentRunLevel), 38),
            UnlocksRunes: [RuneId.BerserkersHeart, RuneId.AstralOverdrive]),

        new("rune_adamant_bulwark", "Unbreakable Bastion", "Runes", UnlockCategory.Runes,
            "Rune · Adamant Bulwark", "Win 3 runs.", "Aegis Plate",
            s => (s.TotalVictories, 3),
            UnlocksRunes: [RuneId.AdamantBulwark]),

        // ---- Encounters (3 major in-run systems) ----
        new("enc_historiath", "Seeker of Truth", "Encounters", UnlockCategory.Encounters,
            "Encounter · Historiath's Mastery Atelier", "Survive 8:00 in a single run.", "Arcane Arts",
            s => (Math.Max(s.BestSurvivalSeconds, s.CurrentRunSurvivalSeconds), 480),
            UnlocksEncounter: EncounterHistoriath),

        new("enc_wager_altar", "Lady Luck's Favor", "Encounters", UnlockCategory.Encounters,
            "Encounter · Altars of Fortune (Wagers)", "Earn 5,000 Gold in a single run.", "Fortune",
            s => (Math.Max(s.BestRunGold, s.CurrentRunGold), 5_000),
            UnlocksEncounter: EncounterWager),

        new("enc_rolan", "Astral Artificer", "Encounters", UnlockCategory.Encounters,
            "Encounter · Rolan's Astral Forge", "Win 2 runs.", "Primal Resonance",
            s => (s.TotalVictories, 2),
            UnlocksEncounter: EncounterRolan),

        // ---- Shop (1 milestone unlocking the 6 advanced Shop upgrades) ----
        new("leg_advanced_shop", "Legacy of the Skyfarers", "Shop", UnlockCategory.Legacy,
            "Shop · 6 Advanced Upgrades", "Purchase 30 Shop upgrade ranks.", "Might",
            s => (s.TotalLegacyRanks, 30),
            UnlocksMetaIds: [MetaIds.SkillPower, MetaIds.SummonPower, MetaIds.Duplicator, MetaIds.Armor, MetaIds.Skybound, MetaIds.Multicast]),
    ];

    private static readonly Dictionary<UpgradeId, UnlockDef> UpgradeGates;
    private static readonly Dictionary<RuneId, UnlockDef> RuneGates;
    private static readonly Dictionary<string, UnlockDef> MetaGates;
    private static readonly Dictionary<string, UnlockDef> EncounterGates;
    private static readonly Dictionary<string, UnlockDef> ById;

    static UnlockCatalog()
    {
        UpgradeGates = new Dictionary<UpgradeId, UnlockDef>();
        RuneGates = new Dictionary<RuneId, UnlockDef>();
        MetaGates = new Dictionary<string, UnlockDef>(StringComparer.Ordinal);
        EncounterGates = new Dictionary<string, UnlockDef>(StringComparer.Ordinal);
        ById = new Dictionary<string, UnlockDef>(StringComparer.Ordinal);
        foreach (var def in All)
        {
            ById[def.Id] = def;
            if (def.UnlocksUpgrades is not null)
                foreach (var u in def.UnlocksUpgrades) UpgradeGates[u] = def;
            if (def.UnlocksRunes is not null)
                foreach (var r in def.UnlocksRunes) RuneGates[r] = def;
            if (def.UnlocksMetaIds is not null)
                foreach (var m in def.UnlocksMetaIds) MetaGates[m] = def;
            if (!string.IsNullOrEmpty(def.UnlocksEncounter))
                EncounterGates[def.UnlocksEncounter] = def;
        }
    }

    public static UnlockDef? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>The one rule for every unlock surface: disabled progression grants everything, claimed wins
    /// over a stale pending id, then a recorded claimable id, otherwise locked.</summary>
    public static UnlockState StateOf(UnlockDef def, IReadOnlySet<string> claimed, IReadOnlySet<string> claimable, bool enforced) =>
        !enforced || claimed.Contains(def.Id) ? UnlockState.Claimed
        : claimable.Contains(def.Id) ? UnlockState.Claimable
        : UnlockState.Locked;

    public static UnlockState StateOf(string id, IReadOnlySet<string> claimed, IReadOnlySet<string> claimable, bool enforced) =>
        Find(id) is { } def ? StateOf(def, claimed, claimable, enforced) : UnlockState.Locked;

    public static bool IsGranted(string id, IReadOnlySet<string> claimed, bool enforce) =>
        !enforce || claimed.Contains(id);

    public static bool IsUpgradeUnlocked(UpgradeId id, IReadOnlySet<string> claimed, bool enforce) =>
        !enforce || !UpgradeGates.TryGetValue(id, out var gate) || IsGranted(gate.Id, claimed, enforce);

    public static string? GetUpgradeLockCondition(UpgradeId id, IReadOnlySet<string> claimed, bool enforce) =>
        enforce && UpgradeGates.TryGetValue(id, out var gate) && !claimed.Contains(gate.Id) ? gate.ConditionText : null;

    public static bool IsRuneUnlocked(RuneId id, IReadOnlySet<string> claimed, bool enforce) =>
        !enforce || !RuneGates.TryGetValue(id, out var gate) || IsGranted(gate.Id, claimed, enforce);

    public static string? GetRuneLockCondition(RuneId id, IReadOnlySet<string> claimed, bool enforce) =>
        enforce && RuneGates.TryGetValue(id, out var gate) && !claimed.Contains(gate.Id) ? gate.ConditionText : null;

    public static bool IsMetaUnlocked(string metaId, IReadOnlySet<string> claimed, bool enforce) =>
        !enforce || !MetaGates.TryGetValue(metaId, out var gate) || IsGranted(gate.Id, claimed, enforce);

    public static string? GetMetaLockCondition(string metaId, IReadOnlySet<string> claimed, bool enforce) =>
        enforce && MetaGates.TryGetValue(metaId, out var gate) && !claimed.Contains(gate.Id) ? gate.ConditionText : null;

    public static bool IsEncounterUnlocked(string encounterKey, IReadOnlySet<string> claimed, bool enforce) =>
        !enforce || !EncounterGates.TryGetValue(encounterKey, out var gate) || IsGranted(gate.Id, claimed, enforce);

    public static List<UnlockDef> EvaluateNewlyUnlocked(UnlockProgressStats stats, IReadOnlySet<string> claimed, IReadOnlySet<string> claimable)
    {
        var earned = new List<UnlockDef>();
        foreach (var def in All)
        {
            if (claimed.Contains(def.Id) || claimable.Contains(def.Id)) continue;
            var (cur, target) = def.Measure(stats);
            if (cur >= target)
                earned.Add(def);
        }
        return earned;
    }

    public static UnlockSummaryView BuildSummary(UnlockProgressStats stats, IReadOnlySet<string> claimed, IReadOnlySet<string> claimable, bool enforced)
    {
        var entries = new UnlockEntryView[All.Length];
        int unlockedCount = 0;
        int claimableCount = 0;
        for (int i = 0; i < All.Length; i++)
        {
            var def = All[i];
            var (cur, target) = def.Measure(stats);
            var state = StateOf(def, claimed, claimable, enforced);
            if (state == UnlockState.Claimed) unlockedCount++;
            else if (state == UnlockState.Claimable) claimableCount++;
            bool isUnlocked = state == UnlockState.Claimed;
            long clamped = Math.Clamp(cur, 0, target);
            long shown = state == UnlockState.Locked ? clamped : target;
            entries[i] = new UnlockEntryView(
                Id: def.Id,
                Title: def.Title,
                Category: def.Category,
                RewardLabel: def.RewardLabel,
                ConditionText: def.ConditionText,
                IconKey: def.IconKey,
                Unlocked: isUnlocked,
                CurrentProgress: shown,
                TargetProgress: target,
                ProgressText: FormatProgress(def, shown, target),
                State: state,
                CatalogIndex: i);
        }
        return new UnlockSummaryView(unlockedCount, claimableCount, All.Length, enforced, entries);
    }

    private static string FormatProgress(UnlockDef def, long current, long target)
    {
        if (def.ConditionText.Contains(":00", StringComparison.Ordinal))
            return $"{current / 60}:{current % 60:00} / {target / 60}:{target % 60:00}";
        return $"{current:N0} / {target:N0}";
    }
}
