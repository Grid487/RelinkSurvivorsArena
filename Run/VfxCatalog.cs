using System.Globalization;

namespace ChaosSurvivors;

internal sealed record VfxBankEntry(
    string Category,
    string BankCode,
    uint ObjectId,
    string OwnerName,
    int[] EffectIds);

internal readonly record struct VfxPreviewRequest(
    uint BankObjectId,
    string BankCode,
    string OwnerName,
    int EffectId,
    float DistanceMeters,
    float HeightMeters);

internal sealed record VfxDebugState(
    string StatusText,
    int StatusKind,
    int ActivePreviewCount,
    string LoadedBankCode);

internal static class VfxCatalog
{
    public static readonly string[] Categories = ["Core", "Characters", "Bosses", "Summons"];
    public static readonly string[] TierFilters = ["All", "Big 5k+", "Atk 2k", "Skill 5k", "SBA 7k+"];

    public static int[] FilterEffectIds(VfxBankEntry? bank, int filterIdx)
    {
        if (bank is null || bank.EffectIds.Length == 0) return [];
        if (filterIdx <= 0 || bank.BankCode.Equals("core", StringComparison.OrdinalIgnoreCase))
            return bank.EffectIds;
        var filtered = new List<int>(bank.EffectIds.Length);
        foreach (int id in bank.EffectIds)
        {
            bool match = filterIdx switch
            {
                1 => id >= 5000 && id < 9000,   // Big 5k+ (skills, specials, link, SBA, finishers)
                2 => id is >= 2000 and < 3000,  // Atk 2k
                3 => id is >= 5000 and < 6000,  // Skill 5k
                4 => id is >= 7000 and < 9000,  // SBA / Finisher / Phase 7k-8k
                _ => true
            };
            if (match) filtered.Add(id);
        }
        return filtered.ToArray();
    }
    private static readonly object s_gate = new();
    private static VfxBankEntry[]? s_all;
    private static Dictionary<string, VfxBankEntry[]>? s_byCategory;
    private static int s_totalEffects;

    private static readonly object s_dataGate = new();
    private static Dictionary<(string Bank, int Id), VfxDataName>? s_data;

    private readonly record struct VfxDataName(string Name, string Description, string Confidence);

    private static readonly Dictionary<(string Bank, int Id), string> s_knownLabels = new()
    {
        [("core", 0x8c)] = "Fire Burst Lv1",
        [("core", 0x8d)] = "Fire Burst Lv2",
        [("core", 0x8e)] = "Fire Burst Lv3",
        [("core", 0x8f)] = "Water Burst Lv1",
        [("core", 0x90)] = "Water Burst Lv2",
        [("core", 0x91)] = "Water Burst Lv3",
        [("core", 0x92)] = "Earth Burst Lv1",
        [("core", 0x93)] = "Earth Burst Lv2",
        [("core", 0x94)] = "Earth Burst Lv3",
        [("core", 0x95)] = "Wind Burst Lv1",
        [("core", 0x96)] = "Wind Burst Lv2",
        [("core", 0x97)] = "Wind Burst Lv3",
        [("core", 0x98)] = "Light Burst Lv1",
        [("core", 0x99)] = "Light Burst Lv2",
        [("core", 0x9a)] = "Light Burst Lv3",
        [("core", 0x9b)] = "Dark Burst Lv1",
        [("core", 0x9c)] = "Dark Burst Lv2",
        [("core", 0x9d)] = "Dark Burst Lv3",
        [("core", 0x82)] = "Golden burst (treasure chest)",
        [("em8000", 5500)] = "Lapide Sword Fall",
        [("em8000", 5520)] = "Lapide Sword Impact",
        [("so4a00", 11)] = "Phantom Flurry Gust",
        [("so4a00", 12)] = "Phantom Flurry Gust End",
        [("so4a00", 100)] = "Aetherial Tempest Tornado",
        [("so4a00", 101)] = "Aetherial Tempest End",
        [("em8300", 5211)] = "World Sphere Tier 1 Bubble",
        [("em8300", 5217)] = "World Sphere Tier 1 End",
        [("so1200", 29)] = "Gatekeeper Spin Slash",
        [("so1200", 30)] = "Gatekeeper Spin Finisher",
        [("em8300", 5210)] = "Arcarum Sphere Tier 2 Bubble",
        [("em8300", 5216)] = "Arcarum Sphere Tier 2 End",
        [("pl0000", 5200)] = "Rune: Adamant Bulwark (Gran Phalanx Shield)",
        [("pl0400", 5023)] = "Rune: Explosive Counter (Io Explosion)",
        [("pl0400", 5010)] = "Rune: Chain Lightning (Io Lightning)",
        [("pl0400", 512)] = "Rune: Astral Overdrive (Io Stargaze III)",
        [("pl1900", 5540)] = "Rune: Umbral Retribution (Id Umbral Burst Lv2)",
        [("pl1900", 5555)] = "Rune: Berserker's Heart (Id Godmight Burst)",
        [("pl2100", 5502)] = "Rune: Primal Echo (Sandalphon Supernova)",
        [("pl2900", 11)] = "Rune: Siphoning Fang (Fediel Malice Finish)",
        [("pl2900", 221)] = "Rune: Executioner's Mark (Fediel Finish Ball)",
        [("pl2900", 5441)] = "Rune: Reaper's Harvest (Fediel Cursed Eruption)",
        [("pl0800", 5341)] = "Rune: Aegis Pulse (Lancelot Vogen Ice Burst)",
        [("pl0800", 5342)] = "Rune: Glacial Nova (Lancelot Vogen Ice Nova)",
        [("em7200", 5801)] = "Rune: Tempest Surge (Furycane Sustained Cyclone)",
        [("pl1400", 5200)] = "Mastery: Sakura Flash (Narmaya Butterfly Burst)",
        [("pl1400", 5300)] = "Mastery: Crescent Rend (Narmaya Setsuna Slash)",
        [("pl1800", 5400)] = "Mastery: Alchemy Collapse (Cagliostro Transmutation)",
        [("pl1800", 5100)] = "Mastery: Ouroboros Sigil (Cagliostro Alchemy Circle)",
        [("pl2200", 5800)] = "Mastery: Spirit Tempest (Seofon Avatar Sword Storm)",
        [("pl2200", 6200)] = "Mastery: Astral Edge (Seofon Tempest Blade Ring)",
        [("pl1600", 5300)] = "Mastery: Crimson Flare (Zeta Arvess Spear Blast)",
        [("pl1600", 5400)] = "Mastery: Inferno Lances (Zeta Blazing Lance Barrage)",
        [("em7700", 5000)] = "Mastery: Paradise Judgment (Lucilius Phosphorus Pillar)",
        [("em7700", 2400)] = "Mastery: Orbital Void (Lucilius Dark Aether Pulse)",
        [("em3100", 5000)] = "Mastery: Plasma Surge (Pyet-A Electric Plasma Burst)",
        [("em3100", 7000)] = "Mastery: Aether Barrage (Pyet-A Radiant Beam Volley)",
        [("so9200", 2100)] = "Mastery: Chaos Legion (Beelzebub Summon Cataclysm)",
        [("so9200", 2200)] = "Mastery: Abyssal Karma (Beelzebub Summon Void Rend)",
        [("so4b00", 110)] = "Mastery: Glacial Howl (Managarmr Summon Frost Nova)",
        [("so4b00", 112)] = "Mastery: Frost Fang (Managarmr Summon Ice Shatter)",
        [("em2000", 8114)] = "Mastery: Spearquake Surge (Gallanza Overdrive Spear Eruption)",
        [("em2000", 8116)] = "Mastery: Cataclysmic Finale (Gallanza Proud Stomp Explosion)",
        [("pl2400", 1100)] = "Mastery: Relentless Vortex (Gallanza Spin Tremor)",
        [("core", 52)] = "Mastery: Shock Impact (Core Arc / Ordnance Blast)",
        [("pl2700", 5632)] = "Mastery: Overvolt Thunder Explosion (Eustace Aim Blast)",
        [("pl0500", 3100)] = "Mastery: Demolition Chain (Eugen Big Bomb Blast)",
        [("pl0500", 5710)] = "Mastery: Caustic Haze (Eugen Poison Cloud)",
        [("em0005", 18)] = "Mastery: Slayer Shockwave (Goblin Warrior Shield-Slam Rocks)",
        [("em0005", 3002)] = "Mastery: Ebon Counter (Goblin Warrior Overdrive Rocks)",
        [("em2200", 2090)] = "Mastery: Wyrm Cleave (Id Rush-Slash Wave, travels)",
        [("em7300", 2020)] = "Mastery: Frostbite Echo (Managarmr Tail Slash, charge-up skipped)",
        [("em7300", 1000)] = "Mastery: Frost Sigil Burst (Managarmr Ice Burst, charge-up skipped)",
        [("pl0500", 1051)] = "Mastery: Overpressure Round (Eugen Blast, anchor follow)",
        [("pl0300", 5510)] = "Mastery: Mortar Volley (Rackam Collateral Shell, piercing)",
        [("pl0300", 5520)] = "Mastery: Powderkeg Counter (Rackam Collateral Explosion)",
        [("pl0400", 5075)] = "Mastery: Starlight Conduit (Io Flowery Seven Impact)",
        [("pl0400", 5076)] = "Mastery: Celestial Nova (Io Flowery Seven Empowered Impact)",
        [("pl0400", 5040)] = "Mastery: Prismatic Vortex (Io Gravity Orb)",
    };

    public static VfxBankEntry[] All
    {
        get
        {
            EnsureLoaded();
            return s_all!;
        }
    }

    public static VfxBankEntry[] ByCategory(string category)
    {
        EnsureLoaded();
        return s_byCategory!.TryGetValue(category, out var list) ? list : [];
    }

    /// <summary>Total effect IDs across every embedded bank (the picker's catalog size).</summary>
    public static int TotalEffectCount
    {
        get
        {
            EnsureLoaded();
            return s_totalEffects;
        }
    }

    /// <summary>Human-readable bank family derived from the bank code prefix.</summary>
    public static string BankKind(string bankCode)
    {
        if (bankCode.Equals("core", StringComparison.OrdinalIgnoreCase)) return "Shared / core";
        if (bankCode.StartsWith("pl", StringComparison.OrdinalIgnoreCase)) return "Playable character";
        if (bankCode.StartsWith("em", StringComparison.OrdinalIgnoreCase)) return "Enemy / boss";
        if (bankCode.StartsWith("so", StringComparison.OrdinalIgnoreCase)) return "Summon";
        return "Action bank";
    }

    /// <summary>One-line explanation of what the selected category contains.</summary>
    public static string CategoryHint(string category) => category switch
    {
        "Core" => "Shared bursts, chain bursts and system effects used by many banks.",
        "Characters" => "Playable character banks (pl####): combos, skills and SBA.",
        "Bosses" => "Enemy and boss banks (em####): attacks, specials and phase effects.",
        "Summons" => "Summon banks (so#### / 0x10d####): summon actions and finishers.",
        _ => "Effect bank."
    };

    /// <summary>
    /// Best-effort meaning of an effect ID from its numeric tier. The owner and bank are exact;
    /// this tier is a heuristic over the game's action-ID ranges, shown as "likely".
    /// </summary>
    public static string TierLabel(string bankCode, int effectId)
    {
        if (bankCode.Equals("core", StringComparison.OrdinalIgnoreCase))
            return "shared / generic effect";

        bool player = bankCode.StartsWith("pl", StringComparison.OrdinalIgnoreCase);
        bool summon = bankCode.StartsWith("so", StringComparison.OrdinalIgnoreCase);
        string special = player ? "skill / ability" : summon ? "summon action" : "special / phase";

        return effectId switch
        {
            < 100 => "movement / idle / system",
            < 1000 => "misc / reaction / prop",
            < 2000 => "action set 1xxx",
            < 3000 => "combo / attack",
            < 4000 => "action set 3xxx",
            < 5000 => "action set 4xxx",
            < 6000 => special,
            < 7000 => "action set 6xxx",
            < 8000 => player ? "link attack / special" : "special / phase",
            < 9000 => player ? "SBA / finisher" : "finisher / phase",
            _ => "system / common"
        };
    }

    /// <summary>Compact tier tag for the effect grid.</summary>
    public static string ShortTier(string bankCode, int effectId)
    {
        if (bankCode.Equals("core", StringComparison.OrdinalIgnoreCase)) return "CORE";
        bool player = bankCode.StartsWith("pl", StringComparison.OrdinalIgnoreCase);
        return effectId switch
        {
            < 100 => "MOVE",
            < 1000 => "MISC",
            < 2000 => "ACT1",
            < 3000 => "ATK",
            < 4000 => "ACT3",
            < 5000 => "ACT4",
            < 6000 => "SKILL",
            < 7000 => "ACT6",
            < 8000 => player ? "LINK" : "PHASE",
            < 9000 => player ? "SBA" : "FIN",
            _ => "SYS"
        };
    }

    /// <summary>Known hand label if one exists, otherwise the data-derived name, otherwise the heuristic tier description.</summary>
    public static string DescribeEffect(VfxBankEntry bank, int effectId)
    {
        string? known = KnownLabel(bank.BankCode, effectId);
        if (!string.IsNullOrWhiteSpace(known)) return known;
        string? data = DataLabel(bank.BankCode, effectId);
        return string.IsNullOrWhiteSpace(data) ? TierLabel(bank.BankCode, effectId) : data;
    }

    public static string? KnownLabel(string bankCode, int effectId) =>
        s_knownLabels.TryGetValue((bankCode, effectId), out var label) ? label : null;

    /// <summary>Hand labels, exposed so RunChecks can prove they still take priority over the data names.</summary>
    public static IReadOnlyDictionary<(string Bank, int Id), string> KnownLabels => s_knownLabels;

    /// <summary>Number of loaded data-derived names (one row per catalog effect, 15,206 on the shipped build).</summary>
    public static int DataRowCount
    {
        get
        {
            EnsureDataLoaded();
            return s_data!.Count;
        }
    }

    /// <summary>Generated name for a catalog effect, or null when the data pass has no row for it.</summary>
    public static string? DataLabel(string bankCode, int effectId) =>
        TryGetDataName(bankCode, effectId, out var entry) ? entry.Name : null;

    /// <summary>Longer one-line description behind <see cref="DataLabel"/> (layers, textures, shape).</summary>
    public static string? DataDescription(string bankCode, int effectId) =>
        TryGetDataName(bankCode, effectId, out var entry) ? entry.Description : null;

    /// <summary>Data confidence: high, medium, low, or none (the row's name is then "unresolved").</summary>
    public static string? DataConfidence(string bankCode, int effectId) =>
        TryGetDataName(bankCode, effectId, out var entry) ? entry.Confidence : null;

    public static string FormatPickLine(VfxBankEntry bank, int effectId, float distanceMeters, float heightMeters)
    {
        string? note = KnownLabel(bank.BankCode, effectId);
        string notePart = string.IsNullOrEmpty(note) ? string.Empty : $" Note=\"{note}\"";
        string kind = BankKind(bank.BankCode);
        string tier = TierLabel(bank.BankCode, effectId);
        string? data = DataLabel(bank.BankCode, effectId);
        string dataPart = string.IsNullOrEmpty(data) ? string.Empty : $" Data=\"{data}\" Conf={DataConfidence(bank.BankCode, effectId) ?? "none"}";
        return $"[VFX_PICK] Category={bank.Category} Owner=\"{bank.OwnerName}\" Bank={bank.BankCode} (0x{bank.ObjectId:x}) EstId={effectId} (0x{effectId:x}) Dist={distanceMeters:0.0}m Height={heightMeters:0.0}m{notePart} Kind=\"{kind}\" Tier=\"{tier}\"{dataPart}";
    }

    private static bool TryGetDataName(string bankCode, int effectId, out VfxDataName entry)
    {
        EnsureDataLoaded();
        return s_data!.TryGetValue((bankCode.ToLowerInvariant(), effectId), out entry);
    }

    /// <summary>
    /// Loads the embedded data-derived names (Run/vfx_names.tsv, generated by tools/vfxnames/compose.py).
    /// Same lazy pattern as <see cref="EnsureLoaded"/>; any failure leaves an empty table so F6 still works.
    /// </summary>
    private static void EnsureDataLoaded()
    {
        if (s_data is not null) return;
        lock (s_dataGate)
        {
            if (s_data is not null) return;
            var names = new Dictionary<(string Bank, int Id), VfxDataName>(15206);
            try
            {
                var asm = typeof(VfxCatalog).Assembly;
                var res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("vfx_names.tsv", StringComparison.OrdinalIgnoreCase));
                if (res is not null)
                {
                    using var reader = new StreamReader(asm.GetManifestResourceStream(res)!);
                    while (reader.ReadLine() is { } line)
                    {
                        if (line.Length == 0 || line[0] == '#') continue;
                        var f = line.Split('\t');
                        if (f.Length < 5) continue;
                        if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || id < 0) continue;
                        string name = f[2].Trim();
                        if (name.Length == 0) continue;
                        names[(f[0].ToLowerInvariant(), id)] = new VfxDataName(name, f[3].Trim(), f[4].Trim().ToLowerInvariant());
                    }
                }
            }
            catch { /* Fall back to an empty table: hand labels and tier tags still render. */ }

            s_data = names;
        }
    }

    private static void EnsureLoaded()
    {
        if (s_all is not null) return;
        lock (s_gate)
        {
            if (s_all is not null) return;
            var entries = new List<VfxBankEntry>(180);
            try
            {
                var asm = typeof(VfxCatalog).Assembly;
                var res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("vfx_catalog.tsv", StringComparison.OrdinalIgnoreCase));
                if (res is not null)
                {
                    using var reader = new StreamReader(asm.GetManifestResourceStream(res)!);
                    while (reader.ReadLine() is { } line)
                    {
                        if (line.Length == 0 || line[0] == '#') continue;
                        var f = line.Split('\t');
                        if (f.Length < 5) continue;
                        if (!uint.TryParse(f[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint oid)) continue;
                        var idParts = f[4].Split(',', StringSplitOptions.RemoveEmptyEntries);
                        var ids = new List<int>(idParts.Length);
                        foreach (var p in idParts)
                            if (int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id >= 0)
                                ids.Add(id);
                        if (ids.Count == 0) continue;
                        entries.Add(new VfxBankEntry(f[0], f[1], oid, f[3], ids.ToArray()));
                    }
                }
            }
            catch { /* Fall back to minimal built-in Core list if resource missing. */ }

            if (entries.Count == 0)
            {
                entries.Add(new VfxBankEntry("Core", "core", 0x7c0000u, "Common / Chainburst",
                    [0x8c, 0x8d, 0x8e, 0x8f, 0x90, 0x91, 0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x98, 0x99, 0x9a, 0x9b, 0x9c, 0x9d]));
                entries.Add(new VfxBankEntry("Bosses", "em8000", 0x28000u, "Seofon (Boss)", [5500, 5520]));
            }

            s_all = entries.ToArray();
            s_totalEffects = 0;
            foreach (var entry in s_all)
                s_totalEffects += entry.EffectIds.Length;
            s_byCategory = new Dictionary<string, VfxBankEntry[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var cat in Categories)
                s_byCategory[cat] = entries.Where(e => string.Equals(e.Category, cat, StringComparison.OrdinalIgnoreCase)).ToArray();
        }
    }
}
