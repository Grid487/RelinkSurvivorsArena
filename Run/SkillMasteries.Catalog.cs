namespace ChaosSurvivors;

internal sealed record SkillMasteryDefinition(
    HeroMasteryKit HeroKit,
    SkillMasteryStyle Style,
    string Name,
    string SigilPrefix,
    string SkillSprite,
    string TriggerLabel,
    string ShortRule,
    string Tier1Title,
    string Tier1Desc,
    string Tier2Title,
    string Tier2Desc,
    string Tier3Title,
    string Tier3Desc);

internal sealed record HeroMasteryKitInfo(
    HeroMasteryKit Kit,
    uint PrimaryObjectId,
    string Code,
    string Name,
    string RosterTitle,
    string Element,
    string SkyboundArt,
    string PortraitKey,
    SkillMasteryDefinition Insight,
    SkillMasteryDefinition Essence,
    SkillMasteryDefinition Crux)
{
    public SkillMasteryDefinition GetStyle(SkillMasteryStyle style) => style switch
    {
        SkillMasteryStyle.Insight => Insight,
        SkillMasteryStyle.Essence => Essence,
        _ => Crux
    };
}

/// <summary>
/// Original, character-faithful Survivors Skill Mastery catalog for Historiath's Atelier (Relink 2.0.6).
/// Every Mastery uses its own custom status stacks and mechanics designed to COEXIST alongside each hero's
/// native Relink Master Traits without overriding or colliding with native <c>mspl*</c> status IDs.
/// Covers all 29 official playable heroes (28 bespoke kits; Gran &amp; Djeeta share Captain while keeping
/// distinct names and portraits; Id Dragonform 0x12000 normalizes to Id 0x11900) plus a Skyfarer fallback
/// kit for modded playable bosses. Every Mastery has 3 cumulative Tiers, each unlocking a distinct mechanic.
/// </summary>
internal static class SkillMasteryCatalog
{
    public const int MaxSlotsPerMember = 3;
    public const int MaxRank = 3;
    public const int MaxTotalRankPerMember = MaxSlotsPerMember * MaxRank;
    public const int HeroKitCount = 29;

    // Calibrated to Relink 2.0.6 MSP economy (cap 9,999,999; 1.5x scaled: 2,250 / 5,250 / 10,500 = 18,000 per Mastery, 54,000 per hero).
    private static readonly long[] RankPricesMsp = [2_250, 5_250, 10_500];

    public const long TotalCostPerMasteryMsp = 18_000;
    public const long TotalCostPerHeroMsp = 54_000;

    /// <summary>Balanced per-meetup Mastery upgrade cap shared across the party (2 for 1-2p, 3 for 3-4p).</summary>
    public static int VisitPurchaseLimitForParty(int partyCount) =>
        Math.Clamp(partyCount, 1, 4) >= 3 ? 3 : 2;

    public static readonly HeroMasteryKitInfo[] Heroes = BuildHeroes();
    public static readonly SkillMasteryDefinition[] All = BuildAllDefinitions(Heroes);

    public static HeroMasteryKit ResolveKit(uint heroObjectId)
    {
        if (heroObjectId == 0) return HeroMasteryKit.Skyfarer;
        uint normalized = heroObjectId is >= 0x10000u and <= 0x129FFu
            ? (heroObjectId & ~0xFu)
            : heroObjectId;
        if (normalized == 0x12000u) normalized = 0x11900u; // Id Dragonform -> Id

        return normalized switch
        {
            0x10000u or 0x10100u => HeroMasteryKit.Captain,
            0x10200u => HeroMasteryKit.Katalina,
            0x10300u => HeroMasteryKit.Rackam,
            0x10400u => HeroMasteryKit.Io,
            0x10500u => HeroMasteryKit.Eugen,
            0x10600u => HeroMasteryKit.Rosetta,
            0x10700u => HeroMasteryKit.Ferry,
            0x10800u => HeroMasteryKit.Lancelot,
            0x10900u => HeroMasteryKit.Vane,
            0x11000u => HeroMasteryKit.Percival,
            0x11100u => HeroMasteryKit.Siegfried,
            0x11200u => HeroMasteryKit.Charlotta,
            0x11300u => HeroMasteryKit.Yodarha,
            0x11400u => HeroMasteryKit.Narmaya,
            0x11500u => HeroMasteryKit.Ghandagoza,
            0x11600u => HeroMasteryKit.Zeta,
            0x11700u => HeroMasteryKit.Vaseraga,
            0x11800u => HeroMasteryKit.Cagliostro,
            0x11900u => HeroMasteryKit.Id,
            0x12100u => HeroMasteryKit.Sandalphon,
            0x12200u => HeroMasteryKit.Seofon,
            0x12300u => HeroMasteryKit.Tweyen,
            0x12400u => HeroMasteryKit.Gallanza,
            0x12500u => HeroMasteryKit.Maglielle,
            0x12600u => HeroMasteryKit.Beatrix,
            0x12700u => HeroMasteryKit.Eustace,
            0x12800u => HeroMasteryKit.Fraux,
            0x12900u => HeroMasteryKit.Fediel,
            _ => HeroMasteryKit.Skyfarer
        };
    }

    public static string ResolvePortraitKey(uint heroObjectId, HeroMasteryKit kit)
    {
        uint normalized = heroObjectId is >= 0x10000u and <= 0x129FFu
            ? (heroObjectId & ~0xFu)
            : heroObjectId;
        if (normalized == 0x10100u) return "pl0100"; // Djeeta
        if (normalized == 0x10000u) return "pl0000"; // Gran
        return GetHero(kit).PortraitKey;
    }

    public static HeroMasteryKitInfo GetHero(HeroMasteryKit kit) =>
        Heroes[Math.Clamp((int)kit, 0, Heroes.Length - 1)];

    public static SkillMasteryDefinition Get(HeroMasteryKit kit, SkillMasteryStyle style) =>
        GetHero(kit).GetStyle(style);

    public static SkillMasteryDefinition[] GetForHero(HeroMasteryKit kit)
    {
        var hero = GetHero(kit);
        return [hero.Insight, hero.Essence, hero.Crux];
    }

    public static string StyleLabel(SkillMasteryStyle style) => style switch
    {
        SkillMasteryStyle.Insight => "Insight",
        SkillMasteryStyle.Essence => "Essence",
        SkillMasteryStyle.Crux => "Crux",
        _ => "Style"
    };

    public static long PriceForRank(int nextRank) =>
        RankPricesMsp[Math.Clamp(nextRank, 1, MaxRank) - 1];

    public static string SigilSpriteFor(SkillMasteryDefinition def, int rank)
    {
        string suffix = Math.Clamp(rank, 1, MaxRank) switch
        {
            1 => "_01",
            2 => "_03",
            _ => "_04_ex01"
        };
        return def.SigilPrefix + suffix;
    }

    public static SkillMasteryTierView[] BuildTiers(SkillMasteryDefinition def) =>
    [
        new(1, def.Tier1Title, RankPricesMsp[0], def.Tier1Desc),
        new(2, def.Tier2Title, RankPricesMsp[1], def.Tier2Desc),
        new(3, def.Tier3Title, RankPricesMsp[2], def.Tier3Desc),
    ];

    public static string FormatDescription(SkillMasteryDefinition def, int rank)
    {
        int r = Math.Clamp(rank, 1, MaxRank);
        return r switch
        {
            1 => def.Tier1Desc,
            2 => $"{def.Tier1Desc} [T2] {def.Tier2Desc}",
            _ => $"{def.Tier1Desc} [T2] {def.Tier2Desc} [T3] {def.Tier3Desc}"
        };
    }

    public static ShopEffectLine[] BuildEffects(SkillMasteryDefinition def, int currentRank, int nextRank)
    {
        int cur = Math.Clamp(currentRank, 0, MaxRank);
        int nxt = Math.Clamp(nextRank, 1, MaxRank);
        string State(int tier, string title) =>
            cur >= tier ? $"Active ({title})" : nxt >= tier ? $"Unlock: {title}" : $"Locked ({title})";

        return
        [
            new("Tier I (2,250 MSP)", cur >= 1 ? def.Tier1Title : "Locked", State(1, def.Tier1Title)),
            new("Tier II (5,250 MSP)", cur >= 2 ? def.Tier2Title : "Locked", State(2, def.Tier2Title)),
            new("Tier III (10,500 MSP)", cur >= 3 ? def.Tier3Title : "Locked", State(3, def.Tier3Title)),
        ];
    }

    private static SkillMasteryDefinition[] BuildAllDefinitions(HeroMasteryKitInfo[] heroes)
    {
        var all = new SkillMasteryDefinition[heroes.Length * 3];
        for (int i = 0; i < heroes.Length; i++)
        {
            all[i * 3 + 0] = heroes[i].Insight;
            all[i * 3 + 1] = heroes[i].Essence;
            all[i * 3 + 2] = heroes[i].Crux;
        }
        return all;
    }

    private static HeroMasteryKitInfo[] BuildHeroes() =>
    [
        // 0. Captain (Gran pl0000 & Djeeta pl0100)
        new(HeroMasteryKit.Captain, 0x10000u, "pl0000 / pl0100", "Captain", "Captain (Gran / Djeeta)", "Wind", "Tempest Blade", "pl0000",
            new(HeroMasteryKit.Captain, SkillMasteryStyle.Insight, "Skybound Cadence", "cmn_icequ_01", "cmn_icskill_01_02",
                "Finisher / Charged > Skill", "Build Skycrest Lv.1-4 to accelerate Skills, unleash Crescent waves, and enter Skyline Surge.",
                "Skycrest Lv.1-4", "Combo Finishers and Charged Attacks build Skycrest (Lv.1-4, 10s): +7.5% Skill DMG and -6% skill cooldowns per stack.",
                "Tempest Floor", "Skycrest never drops below Lv.2; casting a Skill at Lv.4 unleashes a 6m windwave (once every 1.5s) and resets to Lv.2.",
                "Skyline Surge", "Charged Attacks at Skycrest Lv.4 extend +4s and grant 6s Skyline Surge (+25% Skill Cap, +18% Normal/Finisher DMG); heavy hits (15% HP or more) drop to Lv.2."),
            new(HeroMasteryKit.Captain, SkillMasteryStyle.Essence, "Grandcypher Medicae", "cmn_icequ_04", "cmn_icskill_03_05",
                "Skill Party Heal", "Skills mend the crew, stack Medicae offense, and radiate Triage Light to wounded allies.",
                "Field Triage", "Skill hits heal the entire party for 3.5% Max HP (once every 2.5s) and stack Medicae (max 3, 12s: +9% Normal/Skill DMG per stack).",
                "Triage Light", "Healing any ally below 70% HP empowers the entire party for 8s (+20% Crit Rate and +12.5% Skill DMG).",
                "Chief Apothecary", "Raises Medicae max to 5 (+9% DMG and +8% Skill Cap per stack); Skills at 5 stacks grant -20% skill cooldowns (4s) and heal the lowest ally +5% HP (once every 3s)."),
            new(HeroMasteryKit.Captain, SkillMasteryStyle.Crux, "Vanguard Oath", "cmn_icequ_03", "cmn_icskill_03_00",
                "Skill > Ward > Punish", "Aegis Ward cuts incoming hits, builds permanent Oathguard, and primes Oathbreaker Skills.",
                "Aegis Ward", "Skill hits raise 4s Aegis Ward (-25% DMG taken); taking hits while warded builds permanent Oathguard (max 5: +4% DEF per stack, 75% ceiling).",
                "Oathguard Counter", "Oathguard max rises to 8 and adds +5% Normal/Skill DMG per stack; taking a hit at 8 stacks blasts 5.5m (once every 2s) and gives party +10% DEF (6s).",
                "Oathbreaker", "Taking damage during Aegis Ward grants -40% skill cooldowns (5s) and primes your next Skill for +55% Skill DMG after the cap.")),

        // 1. Katalina (pl0200)
        new(HeroMasteryKit.Katalina, 0x10200u, "pl0200", "Katalina", "Katalina", "Water", "Blades of Frost", "pl0200",
            new(HeroMasteryKit.Katalina, SkillMasteryStyle.Insight, "Glacial Pactkeeper", "cmn_icequ_01", "cmn_icskill_05_04",
                "Pactfire > Vow", "Fill Pactfire Gauge with Finishers and Skills to sustain Frostbound Vow and stack Twinbrand.",
                "Frostbound Vow", "Combo Finishers (+25) and Skills (+20) fill Pactfire (0-100); at 100, Frostbound Vow lasts 10s (+28% Skill DMG, +25% Skill Cap).",
                "Permafrost Extension", "While Frostbound Vow is active, Skill hits extend Vow +1.2s (max +8s) and inflict Frostbite (6s) in 5m.",
                "Twinbrand Finale", "Every 3s in Vow stacks Twinbrand (max 5: +9% Normal/Finisher/Skill DMG per stack); Link & SBA hits add +2.5s Vow and Glaciate 5.5m (2.5s, once every 4s)."),
            new(HeroMasteryKit.Katalina, SkillMasteryStyle.Essence, "Covenant Echo", "cmn_icequ_02", "cmn_icskill_02_02",
                "Echo Cuts & Frost Sigils", "Trigger glacial echo cuts and spend 3 Frost Sigil charges on explosive Finisher bursts.",
                "Frostbite Echo", "Every 3rd Normal/Crit hit calls a glacial echo cut (4.5m, once every 1.2s).",
                "Frost Sigils", "Skill hits load 3 Frost Sigils (8s); Combo Finishers spend 1 Sigil for +40% Finisher DMG and a 5m frost burst (once every 1s).",
                "Covenant Crest", "Spending all 3 Frost Sigils within 8s triggers 6s Covenant Crest (+25% Crit Rate, +25% Crit DMG) and adds +3% Summon Gauge."),
            new(HeroMasteryKit.Katalina, SkillMasteryStyle.Crux, "Azure Bastion", "cmn_icequ_03", "cmn_icskill_03_10",
                "Party Ward & Frost Aura", "Project Azure Wall across the party, stack Azure Crest, and splash frost on ally Skills.",
                "Azure Wall", "Skill hits grant the entire party 4s Azure Wall (-18% DMG taken) and stack party Azure Crest (max 3, 10s: +7.5% Skill DMG and +6% DEF per stack).",
                "Glacial Mending", "Raises Azure Crest max to 5 and Skill refreshes heal the entire party for 3% Max HP (once every 3s).",
                "Frostbite Ripples", "At 5 Azure Crest stacks, every party member's Skill hits splash 4.5m frost ripples (once every 2s per ally) and Katalina gains +45% SBA Gain.")),

        // 2. Rackam (pl0300)
        new(HeroMasteryKit.Rackam, 0x10300u, "pl0300", "Rackam", "Rackam", "Fire", "Piercing Punishment", "pl0300",
            new(HeroMasteryKit.Rackam, SkillMasteryStyle.Insight, "Ignition Chamber", "cmn_icequ_01", "cmn_icskill_02_00",
                "Chamber Heat > Charged", "Pressurize Chamber Heat with ranged fire to unleash Overpressure blasts and ready your skills.",
                "Chamber Pressure", "Ranged and Crit hits build Chamber Heat (0-100, +12/hit); at 50+ Heat, Charged Attacks gain +28% Charged DMG and +25% Crit Rate.",
                "Overpressure Round", "Skill and Link hits add +30 Heat and prime Overpressure: next Charged Attack deals +48% Charged DMG and blasts 5.5m.",
                "Thermal Recycle", "Spending Overpressure grants -45% skill cooldowns (5s) and a 40% chance (once every 3s) to keep 50 Heat and re-prime Overpressure."),
            new(HeroMasteryKit.Rackam, SkillMasteryStyle.Essence, "Salvo Overclock", "cmn_icequ_02", "cmn_icskill_02_05",
                "Salvo Heat Barrage", "Ramp Salvo Heat on ranged volleys to fire staggered mortar barrages and ignite Redline.",
                "Salvo Heat", "Ranged hits stack Salvo Heat (max 10, 6s: +4% Ranged DMG and -3% skill cooldowns per stack).",
                "Mortar Volley", "Skill hits at 6+ Salvo Heat fire 3 piercing shells 0.3s apart that tear through every foe in a 21m line (once every 2.5s) and grant +25% Skill Cap (5s).",
                "Redline Salvo", "Charged Attacks at 10 Salvo Heat ignite 6s Redline (+32% Ranged/Skill DMG; Ranged Crits echo 3.5m blasts, once every 0.8s)."),
            new(HeroMasteryKit.Rackam, SkillMasteryStyle.Crux, "Powderkeg Grit", "cmn_icequ_05", "cmn_icskill_02_08",
                "Low-HP & Blast Ward", "Thrive under fire with Powderkeg scaling, retaliation blasts, and a 1-hit Powder Ward.",
                "Under Fire", "Fighting at 65% HP or less activates Under Fire (+30% Skill/Charged DMG and +18% Crit DMG).",
                "Powderkeg Counter", "Taking damage triggers a 7m Powderkeg blast (once every 4s) and grants -35% skill cooldowns for 5s.",
                "Powder Ward", "Skill hits arm a 1-hit Powder Ward (-50% next hit, once every 6s); absorbing a hit heals 8% Max HP and primes your next Skill for +65% DMG.")),

        // 3. Io (pl0400)
        new(HeroMasteryKit.Io, 0x10400u, "pl0400", "Io", "Io", "Light", "Elemental Gust", "pl0400",
            new(HeroMasteryKit.Io, SkillMasteryStyle.Insight, "Astral Leyline", "cmn_icequ_01", "cmn_icskill_05_00",
                "Stationary Casting", "Anchor an Astral Leyline underfoot to stack Starlight pulses and accelerate Summons.",
                "Leyline Anchor", "Standing in place anywhere for 1.0s raises Astral Leyline (+22% Charged DMG and +20% Skill Cap).",
                "Starlight Conduit", "In Leyline, dramatically increases spell charging speed; landing a Charged Attack stacks Starlight (max 4, 14s: +12.5% Charged/Skill DMG, +8% Crit DMG per stack) and fires a 6m pulse (once every 2s).",
                "Floating Sanctum", "At 4 Starlight stacks, Leyline persists 4s while moving and Charged Attacks add +4% Summon Gauge, +40% SBA Gain (6s), and rain 10 Rolan light pillar explosions (3.5m) on enemies near the target (once every 3s). Max-charge RMB (3 orbs) hits also detonate a huge 12m Logos Echo explosion (instant, once per cast)."),
            new(HeroMasteryKit.Io, SkillMasteryStyle.Essence, "Prismatic Tri-Cycle", "cmn_icequ_02", "cmn_icskill_02_08",
                "3-Element Skill Cycle", "Cycle Skills through Frost, Flame, and Storm to detonate escalating elemental reactions.",
                "Tri-Cycle Weave", "Skill hits cycle Frost > Flame > Storm (10s window), granting +18% Skill DMG and +15% Skill Cap.",
                "Thermal & Tempest", "Frost > Flame blasts 6m (+ Frostbite); Flame > Storm chains lightning across 4 foes in 9m (once every 1.5s).",
                "Prismatic Vortex", "Completing Storm > Frost conjures a 3s Prismatic Vortex (5.5m, 5 hits + Glaciate finish) and -35% skill cooldowns (6s)."),
            new(HeroMasteryKit.Io, SkillMasteryStyle.Crux, "Sevenfold Choir", "cmn_icequ_05", "cmn_icskill_04_02",
                "4 Orbs > 7-Hit Burst", "Store 4 Choir Orbs to conduct an escalating 7-hit Crescendo finale.",
                "Choir Orbs", "Charged Attacks grant -25% skill cooldowns (5s) and store Choir Orbs (max 4).",
                "Crescendo Chain", "At 4 orbs, your next Skill starts 5s Crescendo: each Skill hit ramps +15% stacking Skill DMG (up to 7 hits = +105%).",
                "Celestial Nova", "Reaching the 7th hit detonates a 7.5m light nova, heals the entire party 6% Max HP, and grants +25% SBA DMG (10s).")),

        // 4. Eugen (pl0500)
        new(HeroMasteryKit.Eugen, 0x10500u, "pl0500", "Eugen", "Eugen", "Earth", "Die Antikenkanone", "pl0500",
            new(HeroMasteryKit.Eugen, SkillMasteryStyle.Insight, "Ballistic Sightline", "cmn_icequ_01", "cmn_icskill_02_00",
                "Long-Range (9m or more)", "Lock Sightline from 9m+ to supercharge Skills and fire triple Charged Attack projectiles.",
                "Sightline Lock", "Charged and Ranged hits from 9m or more stack Sightline (max 3, 10s: +11% Charged/Ranged DMG and -10% skill cooldowns per stack).",
                "Ordnance Strike", "At 3 Sightline stacks, your next Skill deals +50% Skill DMG, +25% Skill Cap, and blasts 5m.",
                "Tri-Chamber Shot", "Charged Attacks natively fire 3 projectiles instead of 1 (with 50% chance to preserve Sightline Lv.3)."),
            new(HeroMasteryKit.Eugen, SkillMasteryStyle.Essence, "Sapper Charges", "cmn_icequ_02", "cmn_icskill_02_02",
                "Ranged > Melee Detonate", "Plant up to 3 Sapper Charges from range, then detonate them all with a close-range strike.",
                "Field Satchels", "Ranged and Skill hits plant Sapper Charges onto targets (max 3 charges, 10s).",
                "Blast Shock", "Close-range hits (within 5.5m) or Finishers detonate all charges in 6.5m (once every 2s) and grant 6s Blast Shock (+20% Crit DMG).",
                "Demolition Chain", "Detonating a full 3-charge stack boosts blast DMG by +75%, grants +20% Crit Rate (6s), and adds +2.5% Summon Gauge."),
            new(HeroMasteryKit.Eugen, SkillMasteryStyle.Crux, "Caustic Munitions", "cmn_icequ_04", "cmn_icskill_03_05",
                "Caustic Cloud damage", "Deploy lingering Caustic Haze fields, extend them with gunfire, and detonate toxin blasts.",
                "Caustic Haze", "Skill hits deploy a 5.5m Caustic Haze damage zone (4.0s, hits every 0.5s, once every 3s).",
                "Fume Saturation", "While Caustic Haze is active, gain +20% Ranged/Skill DMG and Ranged hits extend the haze +0.5s (max +4s).",
                "Toxin Detonation", "Every 10th Skill hit or SBA blasts 8m (+ Glaciate 2.5s) and grants +35% Crit Rate and -40% skill cooldowns (6s).")),

        // 5. Rosetta (pl0600)
        new(HeroMasteryKit.Rosetta, 0x10600u, "pl0600", "Rosetta", "Rosetta", "Dark", "Sullen Rose", "pl0600",
            new(HeroMasteryKit.Rosetta, SkillMasteryStyle.Insight, "Briar Dominion", "cmn_icequ_01", "cmn_icskill_02_05",
                "Briar Tier 1-4 & Waltz", "Grow Tier 4 Briar Patches and weave Finishers into Skills for Nightshade eruptions.",
                "Briar Tier 1-4", "Skill hits grow Briar Tier (Lv.1-4, 12s), summoning a 6.5m thorn damage zone hitting every 0.8s (once every 4s).",
                "Nightshade Waltz", "Alternating a Combo Finisher into a Skill blooms Nightshade Waltz (6s: +42% Skill DMG and +25% Skill Cap).",
                "Thornguard Bloom", "At Briar Tier 4, Skill hits erupt a 7.5m dark blast (-45% skill cooldowns 5s, once every 3s); heavy hits (18% HP or more) drop 2 tiers."),
            new(HeroMasteryKit.Rosetta, SkillMasteryStyle.Essence, "Sylvan Canopy", "cmn_icequ_04", "cmn_icskill_03_05",
                "Finisher Party Canopy", "Trigger party Canopy buffs on Finishers and shelter allies beneath blooming petals.",
                "Canopy Aura", "Combo Finishers grant the entire party Canopy (max 3, 8s: +6% Normal/Skill DMG and +6% DEF per stack).",
                "Dewdrop Mend", "While Canopy is active, Skills inflict Frostbite (6s) in 6m and heal allies within 12m for 3% Max HP (once every 3s).",
                "Emerald Shelter", "At 3 Canopy stacks, the entire party gains -20% skill cooldowns, +20% Crit Rate, and -15% incoming DMG."),
            new(HeroMasteryKit.Rosetta, SkillMasteryStyle.Crux, "Bramble Sovereign", "cmn_icequ_03", "cmn_icskill_03_00",
                "Bramble Stacks & Lashes", "Stack Bramble for cooldown cuts and DEF, unleash draining lashes, and awaken Thorn Empress.",
                "Bramble Weave", "Skill and Finisher hits stack Bramble (max 6, 10s: -5% skill cooldowns and +4% DEF per stack).",
                "Siphoning Lash", "At 4+ Bramble stacks, every 3rd hit lashes 5.5m (once every 1.2s) and heals Rosetta 2.5% Max HP.",
                "Thorn Empress", "Landing 6 Siphoning Lashes awakens 8s Thorn Empress (+32% Crit DMG, +38% Skill DMG, and -30% incoming DMG).")),

        // 6. Ferry (pl0700)
        new(HeroMasteryKit.Ferry, 0x10700u, "pl0700", "Ferry", "Ferry", "Light", "Aetheryte Requiescat", "pl0700",
            new(HeroMasteryKit.Ferry, SkillMasteryStyle.Insight, "Lantern Choir", "cmn_icequ_01", "cmn_icskill_05_04",
                "3 Choir Wisps", "Call up to 3 autonomous Choir Wisps that fire bolts and unleash synchronized volleys.",
                "Choir Wisps", "Charged, Skill, and Link hits summon up to 3 Choir Wisps (12s) that fire 4.5m spirit bolts every 1.2s.",
                "Choir Volley", "With all 3 Wisps active, Combo Finishers command a synchronized 6m barrage (once every 2.5s).",
                "Wisp Chorus", "Maintaining 3 Wisps ramps Wisp Chorus every 2s (max 5: +9% Normal/Charged/Skill DMG, +6% Crit DMG per stack) and +3% Summon Gauge/4s."),
            new(HeroMasteryKit.Ferry, SkillMasteryStyle.Essence, "Phantom Rhythm", "cmn_icequ_02", "cmn_icskill_02_02",
                "Lash Tempo > Spend", "Build Lash Tempo on rapid strikes, spend into Soulbound, and ignite Ghostly Tempo.",
                "Lash Tempo", "Normal and Crit hits build Lash Tempo (max 9, 8s: +5% Normal/Ranged DMG and +3% DEF per stack).",
                "Soulbound Snap", "Skill hits consume Lash Tempo for 8s Soulbound (+7% Crit Rate and +5% Skill DMG per 2 stacks) and lash 5.5m (once every 1.5s).",
                "Ghostly Tempo", "Reaching 9 Tempo (or landing a Link Attack) ignites 6s Ghostly Tempo (+48% Normal/Finisher DMG, +25% Crit DMG, echoes every 2nd hit)."),
            new(HeroMasteryKit.Ferry, SkillMasteryStyle.Crux, "Wraithweave Boon", "cmn_icequ_04", "cmn_icskill_03_05",
                "Party Wraithweave", "Weave party-wide Wraithweave, heal with Soul Mending, and shield allies on SBA and Link.",
                "Wraithweave", "Skill hits weave Wraithweave across the entire party (max 5, 12s: +4% Normal/Skill DMG and +8% SBA Gain per stack).",
                "Soul Mending", "At 5 Wraithweave stacks, Skill hits heal the entire party 6% Max HP (once every 4s) and grant +15% party Skill Cap (8s).",
                "Spectral Aegis", "At 5 Wraithweave stacks, SBA and Link hits grant the entire party -30% incoming DMG (6s) and +28% party SBA DMG (10s).")),

        // 7. Lancelot (pl0800)
        new(HeroMasteryKit.Lancelot, 0x10800u, "pl0800", "Lancelot", "Lancelot", "Water", "Weissfluegel", "pl0800",
            new(HeroMasteryKit.Lancelot, SkillMasteryStyle.Insight, "Rimeblade Cadence", "cmn_icequ_01", "cmn_icskill_03_10",
                "Rime Edge 5 > Finisher", "Build Rime Edge Lv.5 for empowered Finishers, ignite Twin Frost, and Glaciate-shatter foes.",
                "Rime Edge", "Normal/Crit hits stack Rime Edge (Lv.1-5, 5s); at Lv.5, your next Finisher deals +38% Finisher DMG + 5m frost slash.",
                "Twin Frost", "Landing a Lv.5 Finisher grants 6s Twin Frost (+35% Skill DMG and +20% Skill Cap).",
                "Glacial Shatter", "Landing a Skill during Twin Frost shatters 5.5m with Frostbite + Glaciate (2.5s, once every 4s) and restores Rime Edge Lv.3."),
            new(HeroMasteryKit.Lancelot, SkillMasteryStyle.Essence, "Zephyr Footwork", "cmn_icequ_02", "cmn_icskill_01_02",
                "Dash Ward & Blade Poise", "Reposition to arm Mirage Step, build permanent Blade Poise, and echo double Finishers.",
                "Mirage Step", "Moving 4m or more within 2s arms Mirage Step (Mirror Image + -45% next incoming hit, once every 5s).",
                "Blade Poise", "Fighting unscathed for 4s (or Link Attacks) stacks permanent Blade Poise (max 6: +6% Normal/Finisher DMG, +5% Crit per stack; heavy hits drop 2).",
                "Twin-Edge Echo", "At 6 Blade Poise stacks, every Combo Finisher echoes 0.25s later (4.5m, once every 1.5s) and heals 3% Max HP."),
            new(HeroMasteryKit.Lancelot, SkillMasteryStyle.Crux, "Hoarfrost Overdrive", "cmn_icequ_05", "cmn_icskill_02_08",
                "High-Speed Frost Tempo", "Shorten skill cooldowns through rapid hits and ignite high-risk Cryo Surge.",
                "Frost Tempo", "Normal/Crit hits stack Frost Tempo (max 8, 5s: -4% skill cooldowns and +3% Normal DMG per stack).",
                "Rime Pulse", "Skill hits extend Frost Tempo to 7s and emit a 5m frost pulse (+ Frostbite, once every 2s).",
                "Cryo Surge", "Crit hits have a 4% chance to emit a 5m Frostbite pulse. At 8 Tempo, Crit hits also trigger 4s Cryo Surge (-45% skill cooldowns and +30% Skill DMG). Taking damage resets Tempo.")),

        // 8. Vane (pl0900)
        new(HeroMasteryKit.Vane, 0x10900u, "pl0900", "Vane", "Vane", "Water", "Loewenbein: Jagd", "pl0900",
            new(HeroMasteryKit.Vane, SkillMasteryStyle.Insight, "Aegis Bastion", "cmn_icequ_03", "cmn_icskill_03_00",
                "Ward & Finisher Drain", "Maintain Bastion Ward, drain HP on Finishers, and erupt at full health.",
                "Bastion Ward", "Grants +12% DEF (80% ceiling) and arms Bastion Ward (-35% next incoming hit + Barrier, recharges every 10s).",
                "Stalwart Vigor", "Combo Finishers heal Vane 4% Max HP (once every 2s) and stack Stalwart (max 6, 14s: +7.5% Normal/Finisher DMG and +8% Skill Cap per stack).",
                "Full-Health Eruption", "Reaching 95% HP or more with 4+ Stalwart re-arms Bastion Ward and erupts in a 9m radius (+20% Skill DMG 6s, once every 4s)."),
            new(HeroMasteryKit.Vane, SkillMasteryStyle.Essence, "Shieldbrother Banner", "cmn_icequ_04", "cmn_icskill_03_05",
                "Party Banner & Sanctum", "Share Vanguard Banner with allies, scale with party size, and raise Sanctum Wall.",
                "Vanguard Banner", "Skill hits grant the entire party 7s Vanguard Banner (+12% DEF and +10% Normal/Skill DMG).",
                "Fellowship", "Fellowship grants Vane +10% Skill/Finisher DMG and +7.5% Crit DMG per living party member (minimum 2x in solo play).",
                "Sanctum Wall", "Every 3rd Skill hit grants the entire party Sanctum Wall for 6s at any distance (-30% incoming DMG, -30% skill cooldowns, once every 12s)."),
            new(HeroMasteryKit.Vane, SkillMasteryStyle.Crux, "Unbreakable Grit", "cmn_icequ_05", "cmn_icskill_02_00",
                "Hit Taken > Iron Grit", "Convert incoming blows into permanent Iron Grit, retaliatory cleaves, and Finisher sustain.",
                "Iron Grit", "Taking damage or landing Link Attacks builds permanent Iron Grit (max 8: +5% Normal/Finisher DMG and +3% DEF per stack).",
                "Halberd Counter", "At 4+ Iron Grit, cut incoming DMG by -25% and retaliate on hit taken with a 5.5m cleave (once every 2.5s).",
                "Halberd Finisher", "At 8 Iron Grit, Combo Finishers deal +45% Finisher DMG, heal 5% Max HP, and add +3.5% Summon Gauge (once every 3s).")),

        // 9. Percival (pl1000)
        new(HeroMasteryKit.Percival, 0x11000u, "pl1000", "Percival", "Percival", "Fire", "Lohenwolf", "pl1000",
            new(HeroMasteryKit.Percival, SkillMasteryStyle.Insight, "Sovereign Temper", "cmn_icequ_01", "cmn_icskill_02_00",
                "Skill and Charged Loop", "Weave Skills into Charged strikes and ignite Crown Flame Waves.",
                "Tempered Blade", "Skill hits grant 8s Tempered Blade: your next Charged Attack deals +42% Charged DMG and +30% Crit Rate.",
                "Crown Ignition", "Landing a Charged Attack grants 6s Crown Ignition (+30% Skill DMG, +25% Skill Cap, and -35% skill cooldowns).",
                "Scarlet Wave", "Completing Skill > Charged > Skill erupts a 6.5m fire wave (once every 2s) and grants +25% SBA DMG (10s)."),
            new(HeroMasteryKit.Percival, SkillMasteryStyle.Essence, "Cinder Forge", "cmn_icequ_02", "cmn_icskill_02_02",
                "Charged Stacks > Skill", "Forge up to 8 Cinder Stacks to unleash a blazing Ashfall Detonation.",
                "Forged Cinder", "Charged and Link hits forge Cinder (max 5, 12s: +10% Skill DMG per stack; Skills spend 1 stack).",
                "Stoked Furnace", "Raises Cinder max to 8 (+10% Skill DMG, +10% Skill Cap per stack); taking damage grants +2 stacks (once every 3s).",
                "Ashfall Detonation", "Skills stop spending stacks below 8; at 8 stacks, next Skill spends all for total +110% Skill DMG (replaces stack bonus) + 7.5m blast."),
            new(HeroMasteryKit.Percival, SkillMasteryStyle.Crux, "Ember Guard", "cmn_icequ_03", "cmn_icskill_03_00",
                "Guard > Pyre Crest", "Brace with Ember Mail on Finishers/Charges to stack permanent Pyre Crest vortices.",
                "Ember Mail", "Combo Finishers and Charged Attacks raise 4s Ember Mail (+15% DEF and -25% incoming DMG).",
                "Pyre Crest", "Taking damage during Ember Mail (or Link Attacks) builds permanent Pyre Crest (max 6: +6% Charged/Skill DMG, +5% Crit DMG per stack).",
                "Cinder Vortex", "At 6 Pyre Crest stacks, Charged Attacks conjure a 2.4s 6m fire vortex (4 hits, once every 4s) and +30% SBA Gain (6s).")),

        // 10. Siegfried (pl1100)
        new(HeroMasteryKit.Siegfried, 0x11100u, "pl1100", "Siegfried", "Siegfried", "Earth", "Schwarze Faenge", "pl1100",
            new(HeroMasteryKit.Siegfried, SkillMasteryStyle.Insight, "Flawless Execution", "cmn_icequ_01", "cmn_icskill_01_02",
                "Auto-Perfect Timing > Beat 1-7", "Every combo input counts as Perfect Timing (including All-Just 5th & Final Execution) while stacking Wyrmbeat.",
                "Flawless Rhythm", "All combo inputs count as Perfect Timing (Just), including All-Just 5th hit and Final Execution. Combo Finishers build Wyrmbeat (max 5, 12s: +9% Normal/Finisher DMG, +6% Crit DMG per stack).",
                "Steadfast Rhythm", "Max rises to 7 (+8% multiplicative Normal Cap, +4% DEF per stack) and stops decaying; taking a heavy hit (15% HP or more) drops 3 stacks.",
                "Perfect Execution", "Reaching 7 stacks triggers 6s Perfect Execution (+50% Normal/Finisher DMG, +40% Crit Rate, 5.5m Finisher shockwaves, once every 1.5s), then settles to 4."),
            new(HeroMasteryKit.Siegfried, SkillMasteryStyle.Essence, "Obsidian Edge", "cmn_icequ_02", "cmn_icskill_02_02",
                "Finisher > Obsidian Edge", "Convert Combo Finishers into Obsidian Edge Skill power, cooldown cuts, and persistent 3-stack mastery.",
                "Obsidian Edge", "Combo Finishers prime Obsidian Edge (+32% Skill DMG and +20% Skill Cap on your next Skill).",
                "Wyrm Cleave", "Combo Finishers also surge -30% skill cooldowns (5s) and loose a cleaving wave that flies 17m forward, piercing every foe in a 4m lane (once every 1.5s).",
                "Unyielding Edge", "Obsidian Edge stacks up to 3 and is no longer spent by Skills (+22% Skill DMG, +15% Skill Cap, -15% skill cooldowns per stack; heavy hits 15% HP or more reset)."),
            new(HeroMasteryKit.Siegfried, SkillMasteryStyle.Crux, "Bloodsworn Counter", "cmn_icequ_05", "cmn_icskill_03_00",
                "Enmity & Ebon Stance", "Scale power as HP drops, stack permanent Bloodsworn, and punish attackers with Ebon Stance.",
                "Wyrmblood Grit", "Missing HP scales up to +35% Skill/Finisher DMG and +20% DEF (max at 40% HP or less).",
                "Bloodsworn Vow", "Taking damage or Link Attacks builds permanent Bloodsworn (max 6: +6% Finisher/Skill DMG, +4% Crit DMG per stack) and heals 3% HP (once every 2.5s).",
                "Ebon Counter", "At 6 Bloodsworn, Skills raise 4s Ebon Stance (-35% DMG taken); getting hit blasts 6m (once every 3s) and grants -40% skill cooldowns (5s).")),

        // 11. Charlotta (pl1200)
        new(HeroMasteryKit.Charlotta, 0x11200u, "pl1200", "Charlotta", "Charlotta", "Light", "Noble Execution", "pl1200",
            new(HeroMasteryKit.Charlotta, SkillMasteryStyle.Insight, "Lumiel Crown", "cmn_icequ_01", "cmn_icskill_01_02",
                "Skill > Crown Rank", "Ignite Crown Rank with Skills, climb to Lv.4 through rapid combos, and call Radiant Beams.",
                "Crown Rank", "Skill hits ignite Crown Rank Lv.1 (8s: +22% Normal DMG and +20% Normal Cap).",
                "Royal Ascent", "Every 5 Normal/Crit hits during Crown Rank raises it up to Lv.4 (+11% Normal/Finisher DMG, +10% Crit/lv); heavy hits (15% HP or more) reset it.",
                "Radiant Beam", "Crown Rank never drops below Lv.1; at Lv.4, every 4th Normal/Crit hit drops a 5m radiant beam (once every 1.5s)."),
            new(HeroMasteryKit.Charlotta, SkillMasteryStyle.Essence, "Vanguard Gallop", "cmn_icequ_02", "cmn_icskill_02_00",
                "Mobile Rush > Finisher", "Stay on the move to stack Gallop, guard on Skills, and unleash Knight's Finale.",
                "Gallop Momentum", "Normal/Finisher hits while moving (2m or more in 2s) stack Gallop (max 6, 10s: +7% Normal/Finisher DMG, +4% DEF per stack).",
                "Shield Bash", "Skill hits during Gallop grant 3s -30% DMG taken and bash 5m (once every 2s).",
                "Knight's Finale", "At 6 Gallop stacks, Combo Finishers deal +45% Finisher DMG, grant +22% Crit DMG (5s), and add +3% Summon Gauge (once every 2.5s)."),
            new(HeroMasteryKit.Charlotta, SkillMasteryStyle.Crux, "Radiant Bulwark", "cmn_icequ_03", "cmn_icskill_03_00",
                "Skill Rhythm & Aegis", "Chain Skills for radiant pulses, activate Knight's Aegis, and surge into Valor Peak.",
                "Lumiel Cadence", "Skill hits grant -18% skill cooldowns and +25% SBA Gain for 6s, and every 2nd Skill emits a 4.5m radiant pulse (once every 2s).",
                "Knight's Aegis", "Skill hits trigger 4s Knight's Aegis (-45% DMG taken, once every 8s); when Aegis ends, gain 6s Valor Peak (+32% Normal/Skill DMG, +25% Crit Rate).",
                "Valor Escalation", "Landing Skills during Aegis extends it +1.0s (max +4s) and empowers each successive Skill by +20% stacking DMG (up to +80%).")),

        // 12. Yodarha (pl1300)
        new(HeroMasteryKit.Yodarha, 0x11300u, "pl1300", "Yodarha", "Yodarha", "Wind", "Ultimate Flash", "pl1300",
            new(HeroMasteryKit.Yodarha, SkillMasteryStyle.Insight, "Mistblade Seals", "cmn_icequ_01", "cmn_icskill_02_05",
                "3 Mist Seals > Spend", "Gather 3 Mist Seals on Finishers to unleash Gale Sever Waves and Mirage Echoes.",
                "Mist Seals", "Combo Finishers generate Mist Seals (1-3, 12s): +15% Normal/Skill Cap and +10% Skill DMG per seal.",
                "Gale Sever", "At 3 Mist Seals, your next Skill spends all 3 for total +60% Skill DMG (replaces per-seal bonus) + 6m wind slash.",
                "Mirage Echo", "Spending 3 Seals primes your next 2 Finishers (5s) for +50% Finisher DMG + 0.2s delayed echoes; heavy hits (15% HP or more) strip 1 seal."),
            new(HeroMasteryKit.Yodarha, SkillMasteryStyle.Essence, "Gale Stride", "cmn_icequ_02", "cmn_icskill_02_08",
                "Untouchable cooldown cuts Rush", "Chain Skills and Finishers to keep Gale Stride blazing at extreme cooldown speed.",
                "Gale Stride", "Skill hits grant 6s Gale Stride (-28% skill cooldowns and +12.5% Normal DMG).",
                "Endless Flow", "Combo Finishers during Gale Stride extend it +2.5s and add +30% Crit Rate and +20% Crit DMG.",
                "Windwalker", "Gale Stride stays permanent while unscathed and Finishers surge +45% burst cooldown cuts +35% Skill DMG (4s); taking damage breaks Stride for 4s."),
            new(HeroMasteryKit.Yodarha, SkillMasteryStyle.Crux, "Riposte Mastery", "cmn_icequ_05", "cmn_icskill_04_02",
                "Finisher Ward > SBA", "Guard after Finishers to build permanent Retort and unleash massive SBA finishes.",
                "Riposte Ward", "Combo Finishers raise 3s Riposte Ward (-35% incoming DMG).",
                "Retort", "Absorbing hits during Ward (or Link Attacks) builds permanent Retort (max 6: +7% Normal/Skill/SBA DMG, +4% Crit DMG per stack; unguarded hits drop 2).",
                "Final Flash", "At 6 Retort stacks, SBA hits deal +68% SBA DMG after the cap and unleash a 7.5m wind slash.")),

        // 13. Narmaya (pl1400)
        new(HeroMasteryKit.Narmaya, 0x11400u, "pl1400", "Narmaya", "Narmaya", "Dark", "Butterfly Effect: Moonrise", "pl1400",
            new(HeroMasteryKit.Narmaya, SkillMasteryStyle.Insight, "Dual Blossom", "cmn_icequ_01", "cmn_icskill_02_02",
                "Moonbloom and Windpetal", "Weave between Moonbloom and Windpetal forms for petal slashes and Twin Blossom.",
                "Blossom Form", "Charged/Skill hits enter Moonbloom (8s: +28% Charged/Skill DMG, +20% Skill Cap); Normal/Finisher enter Windpetal (8s: +22% Normal/Finisher DMG, +25% Crit).",
                "Petal Cross", "Shifting forms (Moonbloom and Windpetal) triggers a 5m petal slash (once every 1.5s) and -20% skill cooldowns (5s).",
                "Twin Blossom", "Shifting activates 6s Twin Blossom (both forms active +15% Crit DMG); landing 6 hits without shifting ends Twin Blossom."),
            new(HeroMasteryKit.Narmaya, SkillMasteryStyle.Essence, "Six-Petal Sever", "cmn_icequ_02", "cmn_icskill_05_00",
                "6 Moths > Crescent", "Summon 6 Blossom Moths to empower Crescent Sever and enter no-spend Prism Bloom.",
                "Blossom Moths", "Normal, Finisher, and Link hits summon Blossom Moths (max 6, 12s: +6% Skill DMG and +6% Skill Cap each).",
                "Crescent Sever", "At 6 Moths, your next Skill spends all 6 for total +75% Skill DMG (replaces per-moth bonus) + 6m dark crescent.",
                "Prism Bloom", "At 6 Moths gain -35% skill cooldowns; Link & SBA hits ignite 7s Prism Bloom (Skills keep all 6 Moths and deal +42% extra Skill DMG)."),
            new(HeroMasteryKit.Narmaya, SkillMasteryStyle.Crux, "Moonlit Veil", "cmn_icequ_03", "cmn_icskill_03_00",
                "Petal Ward & Counter", "Raise Moonlit Veil on Skills to chill foes and build damage with Blossom Counter.",
                "Moonlit Veil", "Skill hits grant 6s Moonlit Veil (+15% DEF, -25% next incoming hit, and +20% Crit Rate).",
                "Frost Petal", "During Moonlit Veil, Charged and Finisher hits inflict Frostbite (6s) in 5m and grant +22% Crit DMG.",
                "Blossom Counter", "Taking damage during Moonlit Veil heals 5% Max HP, adds a stacking +50% DMG bonus, and grants +50% SBA Gain (6s, once every 3s). Each proc refreshes the bonus.")),

        // 14. Ghandagoza (pl1500)
        new(HeroMasteryKit.Ghandagoza, 0x11500u, "pl1500", "Ghandagoza", "Ghandagoza", "Fire", "Fist of the Red Lotus", "pl1500",
            new(HeroMasteryKit.Ghandagoza, SkillMasteryStyle.Insight, "Perfect Furnace", "cmn_icequ_01", "cmn_icskill_02_00",
                "Furnace 10 > Charged", "Stoke Inner Furnace up to 10 to detonate Shockwaves and Titan Haymakers.",
                "Inner Furnace", "All combo inputs count as Perfect Timing (Just). Normal, Finisher, and Link hits stack Furnace (0-10, 14s): Charged Attacks gain +8% Charged DMG per stack (spent on Charge).",
                "Furnace Shockwave", "Furnace never drops below 3 and grants +20% multiplicative Normal Cap; releasing a Charged Attack at 7+ Furnace blasts 7m (once every 2s).",
                "Titan Haymaker", "At 10 Furnace, your next Charged Attack deals total +120% Charged DMG (replaces stack bonus), blasts 8m, and keeps 5 Furnace."),
            new(HeroMasteryKit.Ghandagoza, SkillMasteryStyle.Essence, "Indomitable Fist", "cmn_icequ_03", "cmn_icskill_03_00",
                "Enmity & Iron Guard", "Grow deadlier while wounded, harden in Iron Guard, and retaliate with Shoulder Check.",
                "Brawler's Grit", "Fighting below 80% HP scales +12.5% up to +48% Normal/Charged/Skill DMG (max at 35% HP or less).",
                "Iron Guard", "Skill hits raise 6s Iron Guard (+22% DEF up to 80% ceiling and -30% incoming DMG).",
                "Shoulder Check", "Taking damage during Iron Guard erupts a 6.5m fire blast (once every 2.5s), heals 5% Max HP, and grants +22% Crit DMG (6s)."),
            new(HeroMasteryKit.Ghandagoza, SkillMasteryStyle.Crux, "Blazing Ki", "cmn_icequ_02", "cmn_icskill_02_08",
                "Cooldown Cuts & Flame Palm", "Turn Charged strikes into shorter skill cooldowns and weave explosive Flame Palm echoes.",
                "Ki Flow", "Charged Attacks convert recent hits into -10% to -40% skill cooldowns for 6s.",
                "Ki Surge", "Skills gain +25% Skill DMG and +20% Skill Cap, adding +2 Furnace (if Insight unlocked) or +12.5% Charged DMG (6s).",
                "Flame Palm Echo", "Skill hits prime a 5.5m flame palm that explodes 0.9s later (once every 1.5s) and grant +3% Summon Gauge and +40% SBA Gain (6s).")),

        // 15. Zeta (pl1600)
        new(HeroMasteryKit.Zeta, 0x11600u, "pl1600", "Zeta", "Zeta", "Fire", "Resolute Strike", "pl1600",
            new(HeroMasteryKit.Zeta, SkillMasteryStyle.Insight, "Skyward Spiral", "cmn_icequ_01", "cmn_icskill_01_02",
                "Consecutive Rapid Hits", "Chain rapid strikes to build Spiral 1-5, detonate Dive Blasts, and hold Apex Dive.",
                "Skyward Spiral", "Consecutive Normal/Crit hits within 1.8s stack Spiral (1-5): +7% Normal/Finisher DMG and +6% Crit Rate per stack.",
                "Dive Blast", "Combo Finishers at 3+ Spiral rain spears over 5.5m, dealing damage in 6 pulses (once every 1.5s) and granting +18% Crit DMG (6s).",
                "Apex Dive", "Reaching 5 Spiral activates Apex Dive (+40% Finisher DMG, +25% Normal Cap; Finishers hold at 3 Spiral); taking damage resets Spiral."),
            new(HeroMasteryKit.Zeta, SkillMasteryStyle.Essence, "Crimson Weave", "cmn_icequ_02", "cmn_icskill_02_02",
                "Finisher and Skill Weave", "Ping-pong between Combo Finishers and Skills for rapid cooldown cuts and Flare Apex strikes.",
                "Lance Cadence", "Combo Finishers cut skill cooldowns by 12% for 6s, up to 3 times (-36%).",
                "Lance Follow-Up", "Skill hits prime your next Combo Finisher for +42% Finisher DMG and a 5.5m crimson lance (once every 2s).",
                "Flare Apex", "Landing a Combo Finisher primes your next Skill for +58% Skill DMG and +30% Skill Cap."),
            new(HeroMasteryKit.Zeta, SkillMasteryStyle.Crux, "Valkyrie Brand", "cmn_icequ_05", "cmn_icskill_02_10",
                "Mark & Retaliation", "Brand foes with Valkyrie Brand, build permanent Vengeance, and execute with crimson blasts.",
                "Valkyrie Brand", "Finishers and Skills brand the nearest foe for 10s: while branded, gain +15% Crit DMG and +12.5% Finisher/Skill DMG.",
                "Crimson Vengeance", "Taking damage or Link Attacks stacks permanent Vengeance (max 5: +8% Finisher/Skill DMG, +4% DEF per stack) and blasts 6m on hit taken (once every 3s).",
                "Brand Execution", "At 5 Vengeance stacks, hitting a Finisher or Skill while Brand is active blasts 7m (once every 3s) and heals 4% Max HP.")),

        // 16. Vaseraga (pl1700)
        new(HeroMasteryKit.Vaseraga, 0x11700u, "pl1700", "Vaseraga", "Vaseraga", "Dark", "Bloody Moon", "pl1700",
            new(HeroMasteryKit.Vaseraga, SkillMasteryStyle.Insight, "Reaper's Momentum", "cmn_icequ_01", "cmn_icskill_02_02",
                "Reaper Gauge & Momentum", "Fill Reaper Gauge for Dread Surge, build run-long Momentum, and extend with Scythe cleaves.",
                "Dread Surge", "Charged Attacks (+35) fill Reaper Gauge (0-100); at 100, gain 10s Dread Surge (+28% Normal/Charged DMG, +18% DEF up to 80%).",
                "Reaper Momentum", "Every 3 Charged/Skill hits landed in the run grants permanent Momentum (max 10: +3% Charged/Finisher DMG and +4% Normal Cap/rank).",
                "Scythe Extension", "Combo Finishers during Dread Surge extend it +2.5s (max +10s) and cleave 7m (once every 2s)."),
            new(HeroMasteryKit.Vaseraga, SkillMasteryStyle.Essence, "Ebon Harvest", "cmn_icequ_02", "cmn_icskill_02_00",
                "Combo > Charged Scythe", "Prime Soul Reap from combos, stack Harvest Edge, and shatter foes with Ebon Waves.",
                "Soul Reap", "Landing 3 Normal/Finisher hits primes Soul Reap (8s): next Charged Attack deals +32% Charged DMG and explodes 5m (once every 1.5s).",
                "Harvest Edge", "Landing Charged Attacks stacks Harvest Edge (max 4, 8s: +7.5% Charged DMG and -12% skill cooldowns per stack).",
                "Ebon Wave", "At 4 Harvest Edge stacks, Charged Attacks unleash a 7m dark wave (+ Frostbite, once every 2s) and heal 4% Max HP."),
            new(HeroMasteryKit.Vaseraga, SkillMasteryStyle.Crux, "Deathless Bulwark", "cmn_icequ_03", "cmn_icskill_03_00",
                "Dreadplate > Soulfang", "Brace through blows with Dreadplate to forge permanent Soulfang stacks.",
                "Dreadplate", "Charged and Skill hits raise 4s Dreadplate (-35% incoming DMG).",
                "Soulfang", "Taking damage during Dreadplate (or Link Attacks) stacks permanent Soulfang (max 6: +7.5% Skill DMG, +8% Skill Cap, -6% skill cooldowns per stack).",
                "Undying Nova", "At 6 Soulfang stacks, taking damage erupts a 7.5m dark nova (once every 3s) and grants +32% SBA DMG (10s).")),

        // 17. Cagliostro (pl1800)
        new(HeroMasteryKit.Cagliostro, 0x11800u, "pl1800", "Cagliostro", "Cagliostro", "Earth", "Ars Magna", "pl1800",
            new(HeroMasteryKit.Cagliostro, SkillMasteryStyle.Insight, "Hermetic Formula", "cmn_icequ_01", "cmn_icskill_02_08",
                "Finisher > Transmute", "Weave Finishers into Charged bursts, plant Transmute Traps, and reach Magnum Opus.",
                "Prime Formula", "Combo Finishers prime your next Charged Attack (8s) for +38% Charged DMG and +30% Crit Rate.",
                "Transmute Trap", "Finishers and Skills inflict Frostbite (6s) and plant a 3.0s Transmute Trap damage (5m, 4 hits, once every 3s).",
                "Magnum Opus", "Every Trap adds 1 Formula (max 4); at 4, enter 7s Magnum Opus (+42% Charged/Skill DMG, -40% skill cooldowns, Charged Glaciate 2.5s, once every 4s)."),
            new(HeroMasteryKit.Cagliostro, SkillMasteryStyle.Essence, "Alkahest Detonator", "cmn_icequ_02", "cmn_icskill_02_00",
                "Sigils & Alkahest Stacks", "Drop delayed Alkahest Sigils, charge stacks with Skills, and detonate transmutations.",
                "Unstable Sigil", "Charged Attacks place an unstable Sigil that blasts 5m 0.5s later (once every 1.8s) and grants +18% Crit DMG (6s).",
                "Alkahest Stacks", "Skill hits stack Alkahest (max 4, 12s: +18% Charged DMG and +12% Skill Cap per stack; spent on next Charged Attack).",
                "Grand Catalyst", "Spending 3+ Alkahest stacks blasts 7m, adds +3% Summon Gauge, and grants -35% skill cooldowns (5s)."),
            new(HeroMasteryKit.Cagliostro, SkillMasteryStyle.Crux, "Philosopher's Elixir", "cmn_icequ_04", "cmn_icskill_03_05",
                "Overheal Shield & Potions", "Heal or overheal-shield the party, empower healthy allies, and synthesize Green Potions.",
                "Elixir Ward", "Skill hits heal the entire party 4% Max HP (once every 3s); allies at 90% HP or more instead receive an 8s Elixir Shield (-25% next hit).",
                "Golden Aura", "Party members at 80% HP or more gain Golden Aura (+25% Crit Rate, +18% Crit DMG, and +12% DEF).",
                "Potion Synthesis", "Charged Attacks while 80% HP or more grant the entire party -30% skill cooldowns (5s) and synthesize +1 Green Potion (once every 60s).")),

        // 18. Id (pl1900, normalized from pl2000 Dragonform)
        new(HeroMasteryKit.Id, 0x11900u, "pl1900", "Id", "Id", "Dark", "Dead Weight", "pl1900",
            new(HeroMasteryKit.Id, SkillMasteryStyle.Insight, "Aetherial Ascent", "cmn_icequ_01", "cmn_icskill_02_02",
                "Ascent 1-10 > Apex", "Build Ascent through Skills and Finishers to unleash Aether Apex.",
                "Ascent Stacks", "Skill hits stack Ascent (max 6, 14s: +6% Normal/Finisher/Skill DMG per stack).",
                "Aether Floor", "Starts at Lv.3 (max 10, +6% Skill Cap per stack); every 3rd Skill or Link surges +2 stacks, blasts 5.5m (once every 2s), and heals 3% HP.",
                "Aether Apex", "Combo Finishers also add +1 stack; reaching Lv.10 triggers 8s Aether Apex (+45% Normal/Finisher/Skill DMG, +20% Crit DMG, 6.5m Finisher blasts)."),
            new(HeroMasteryKit.Id, SkillMasteryStyle.Essence, "Wyrmfire Conduit", "cmn_icequ_05", "cmn_icskill_05_00",
                "Conduit > Wyrmfire", "Fill Conduit Gauge to ignite Wyrmfire and unleash blazing dragon cataclysms.",
                "Wyrmfire Surge", "Normal (+8), Finisher (+20), and Link (+40) hits fill Conduit (0-100); at 100, Wyrmfire lasts 12s (+32% Normal/Skill DMG, +25% Skill Cap).",
                "Drake Lash", "During Wyrmfire, Combo Finishers grant -35% skill cooldowns (4s) and lash 6m dark flames (once every 1.5s).",
                "Cataclysmic Nova", "During Wyrmfire, Skill or SBA hits detonate an 8m dragon nova (once every 4s) +25% SBA DMG and +4% Summon Gauge."),
            new(HeroMasteryKit.Id, SkillMasteryStyle.Crux, "Vengeful Aegis", "cmn_icequ_03", "cmn_icskill_02_10",
                "Aether Guard & Drain", "Weave Charged/Skill guards for counter cooldown cuts and unleash draining bursts.",
                "Aether Guard", "Charged and Skill hits grant 6s Aether Guard (+22% Charged/Skill DMG and +20% Crit Rate).",
                "Counter Impulse", "While Aether Guard is active, cut incoming DMG by -35%; taking damage triggers 4s -45% skill cooldowns and +28% Crit DMG (once every 3s).",
                "Siphoning Ruin", "Every 3rd Finisher or Charged Attack erupts 6.5m (+ Frostbite, once every 2.5s) and heals 4% Max HP.")),

        // 19. Sandalphon (pl2100)
        new(HeroMasteryKit.Sandalphon, 0x12100u, "pl2100", "Sandalphon", "Sandalphon", "Light", "Ain Soph Aur", "pl2100",
            new(HeroMasteryKit.Sandalphon, SkillMasteryStyle.Insight, "Flawless Cadence", "cmn_icequ_01", "cmn_icskill_05_00",
                "Finisher > Pinion", "Awaken Radiant Pinion on Finishers, call down a light ray, and finish with a radiant strike.",
                "Radiant Pinion", "All combo inputs count as Perfect Timing (Just). Combo Finishers grant 12s Pinion (+30% Normal/Skill DMG) and -20% skill cooldowns (5s).",
                "Seraphic Ray", "During Pinion, Finishers extend Pinion +1.2s (max +6s), drop 6 x 4m light rays (half dmg each; 1 centered, 5 scattered, overlap allowed; once every 1.5s), and grant +25% multiplicative Skill Cap, +30% Crit Rate, +45% SBA Gain.",
                "Dawn Judgement", "Skills or SBAs during Pinion drop a 7.5m radiant strike (once every 4s); ending Pinion grants -30% skill cooldowns (4s)."),
            new(HeroMasteryKit.Sandalphon, SkillMasteryStyle.Essence, "Sanctuary Hymn", "cmn_icequ_04", "cmn_icskill_05_04",
                "Hymn Lv.1-3 & Summons", "Stack Sanctuary Hymn on Finishers to mend allies and supercharge Primal Summons.",
                "Hymn Lv.1-3", "Combo Finishers raise Hymn (14s): Lv.1 heals 3% HP/3s, Lv.2 +20% Normal/Skill DMG, Lv.3 +18% Crit DMG.",
                "Sanctuary Chorus", "While Radiant Pinion or a Primal Summon is active, Hymn shares +10% Skill DMG, +15% Crit Rate, and heals with the entire party.",
                "Primal Benediction", "At Hymn Lv.3, grant +25% party Summon DMG, +38% SBA DMG, and +4% Summon Gauge per Skill hit (once every 2.5s)."),
            new(HeroMasteryKit.Sandalphon, SkillMasteryStyle.Crux, "Chime of Judgment", "cmn_icequ_05", "cmn_icskill_04_02",
                "Chime Lv.1-5 > Toll", "Ring Chime with Skills, toll it to Lv.5 with attacks, and shatter foes with radiant light.",
                "Judgment Chime", "Skill hits ring Chime Lv.1 (10s: +12.5% Skill/Charged DMG) and inflict Frostbite (6s) in 5.5m.",
                "Resonant Toll", "Every 4 hits while Chime is active raises Chime +1 Lv (max 5), emits an expanding frost ring (5m to 30m over 3.5s, 5m band, once per enemy per wave; once every 1.5s), and extends duration +2s.",
                "Final Toll", "At Chime Lv.5, next Skill or Charged Attack deals total +70% DMG (replaces Chime base) + 8m explosion (+ Glaciate 2.5s), then resets.")),

        // 20. Seofon (pl2200)
        new(HeroMasteryKit.Seofon, 0x12200u, "pl2200", "Seofon", "Seofon", "Wind", "Cien Mil Espadas", "pl2200",
            new(HeroMasteryKit.Seofon, SkillMasteryStyle.Insight, "Bladebound Echo", "cmn_icequ_01", "cmn_icskill_02_05",
                "Blade Aura > Phantom", "Build Blade Aura Lv.3 to summon Tempest Phantom and ramp Swordfall barrages.",
                "Blade Aura Lv.1-3", "Finishers and Skills raise Blade Aura (Lv.1-3, 10s: +11% Finisher/Skill DMG and +15% SBA Gain/lv).",
                "Tempest Phantom", "At Blade Aura Lv.3, Finishers and Link Attacks awaken Tempest Phantom for 8s (+28% Finisher/Skill DMG, +25% Skill Cap, +3% Summon Gauge).",
                "Swordfall Finale", "Every 2s in Phantom stacks Swordfall (max 4: +10% Finisher/Skill/SBA DMG per stack); Finishers drop 7.5m swords (once every 3s) and keep Lv.2 Aura."),
            new(HeroMasteryKit.Seofon, SkillMasteryStyle.Essence, "Gale Arsenal", "cmn_icequ_02", "cmn_icskill_02_08",
                "Falling Spirit Blades", "Rain falling blades on Skills and unleash twin sword pillars after SBA.",
                "Falling Blade", "Skill hits gain +20% Skill DMG and drop a falling blade 0.25s later (4.5m, once every 1.5s).",
                "Arsenal Focus", "Skill hits grant 5s Arsenal Focus (+20% Skill Cap, -25% incoming DMG, and +25% Crit Rate).",
                "Twin Pillar Gale", "For 10s after an SBA (or during Phantom), Skills gain +45% Skill DMG, -40% skill cooldowns, and rain 2 staggered sword pillars (once every 1.5s)."),
            new(HeroMasteryKit.Seofon, SkillMasteryStyle.Crux, "Twin Horizon", "cmn_icequ_05", "cmn_icskill_04_02",
                "Skyward + Starcrest", "Alternate Finishers and Skills to align custom Skyward & Starcrest stacks into Horizon Zenith.",
                "Swordman's Poise", "Alternating Normal/Finisher and Skill hits heals Seofon 3% Max HP (once every 2.5s) and grants 4s -20% incoming DMG.",
                "Skyward & Starcrest", "Finishers stack Skyward (max 4, 12s: +10% Normal/Skill Cap per stack) while Skills stack Starcrest (max 4, 12s: +9% Normal/Skill DMG per stack).",
                "Horizon Zenith", "Aligning Skyward 4 and Starcrest 4 triggers 8s Horizon Zenith (-55% skill cooldowns, +40% Skill DMG, +50% party SBA DMG), then resets both to 1.")),

        // 21. Tweyen (pl2300)
        new(HeroMasteryKit.Tweyen, 0x12300u, "pl2300", "Tweyen", "Tweyen", "Light", "Asteroid Jaeger", "pl2300",
            new(HeroMasteryKit.Tweyen, SkillMasteryStyle.Insight, "Multilock Tempest", "cmn_icequ_01", "cmn_icskill_02_08",
                "Enhanced Multilock Hail", "Fire extra native Multilock Hail arrows and detonate them in radiant blasts.",
                "Twin Hail", "Native Multilock Hail fires +1 extra arrow; Ranged and Charged hits stack Hail Focus (max 5, 10s: +6% Charged/Ranged DMG and +6% Crit Rate/lv).",
                "Explosive Hail", "Casting Multilock Hail arms a 4s Explosive Hail window (6 blasts): Ranged/Charged hits explode in 4.5m (once every 0.3s).",
                "Starlight Hailstorm", "Multilock Hail fires +2 extra arrows; Explosive Hail blasts widen to 6m Starlight Cascades (+50% power, Frostbite 6s) and grant -25% skill cooldowns (4s)."),
            new(HeroMasteryKit.Tweyen, SkillMasteryStyle.Essence, "Starfall Quiver", "cmn_icequ_02", "cmn_icskill_02_10",
                "Quiver 1-8 > Shatter", "Spread Frostbite to load 8 custom Quiver stacks for an explosive Glaciate volley.",
                "Frost Quiver", "Skill hits inflict Frostbite (6s) in 5.5m and stack Quiver (max 5, 12s: +10% Skill DMG per stack).",
                "Keen Fletcher", "Raises Quiver max to 8 (+10% Skill DMG, +8% Skill Cap per stack), and Ranged Crits add +1 stack (once every 1s).",
                "Starfall Volley", "At 8 Quiver stacks, next Skill deals total +90% Skill DMG (replaces stack bonus) + 6.5m Glaciate shatter and -50% skill cooldowns (5s)."),
            new(HeroMasteryKit.Tweyen, SkillMasteryStyle.Crux, "Astral Huntress", "cmn_icequ_04", "cmn_icskill_04_02",
                "Drain, Stormbow & Aura", "Drain HP on ranged fire, call Stormbow after SBA, and bestow Astral Blessing.",
                "Huntress Drain", "Grants -15% skill cooldowns; Ranged and Charged hits heal Tweyen 2% Max HP (once every 2s).",
                "Starbow & Stormbow", "Every 8 hits stacks Starbow (Lv.1-5, 15s: +9% Skill/SBA DMG, +6% Crit DMG/lv); SBA ignites 10s Stormbow (+32% Skill DMG + 4-foe chains).",
                "Astral Blessing", "Casting a Skill or SBA at Starbow Lv.5 buffs the entire party for 10s (+15% DEF, +25% Crit Rate, +18% Normal/Skill DMG, and 4s -30% shield).")),

        // 22. Gallanza (pl2400) — Fully tailored to LMB combos, rapid multi-tick RMB spin (NO charged attacks!), Finishers, Skills, Link, SBA + #8114/#8116!
        new(HeroMasteryKit.Gallanza, 0x12400u, "pl2400", "Gallanza", "Gallanza", "Earth", "Storming Death", "pl2400",
            new(HeroMasteryKit.Gallanza, SkillMasteryStyle.Insight, "Silverblood Rampage", "cmn_icequ_01", "cmn_icskill_02_00",
                "Bloodfury 10 > Rampage", "Build Bloodfury to erupt Spearquake surges and extend Rampage on KOs.",
                "Bloodfury Drive", "Normal and Finisher hits stack Bloodfury (1-10, 10s: +3% Normal/Finisher DMG and +3% Crit Rate per stack).",
                "Spearquake Surge", "Reaching 10 Bloodfury erupts a 6m Spearquake (once every 2.5s) and ignites 8s Rampage (+25% Normal/Skill DMG, +20% Crit DMG); heavy hits (18% HP or more) trim 2.5s.",
                "Warhound Extension", "During Rampage, every 5th attack erupts another 6m Spearquake (once every 1.8s), and enemy KOs or Link Attacks extend Rampage +2.0s (max +8s)."),
            new(HeroMasteryKit.Gallanza, SkillMasteryStyle.Essence, "Cyclone Juggernaut", "cmn_icequ_02", "cmn_icskill_03_00",
                "Rapid Multi-Hit Spin", "Fuel Spin Momentum with high hit counts from rapid spinning attacks to stack Iron Torque.",
                "Spin Momentum", "Landing 12 attack hits within 6s heals 4% Max HP (once every 2.5s), raises 4s -25% DMG cut, and stacks Torque (max 4, 12s: +7.5% Normal/Finisher DMG, +6% DEF per stack).",
                "Relentless Vortex", "At 2+ Torque stacks, every 10 attack hits unleashes a 6m seismic tremor (once every 2s) and grants -25% skill cooldowns (5s).",
                "Overrev Juggernaut", "At 4 Torque stacks, Combo Finishers or Skills ignite 6s Overrev (+30% Crit Rate, +30% Normal/Skill DMG, +25% Skill Cap) and refresh Torque."),
            new(HeroMasteryKit.Gallanza, SkillMasteryStyle.Crux, "Curtain Call", "cmn_icequ_05", "cmn_icskill_02_02",
                "Encore 1-8 > Cataclysm", "Build custom Encore stacks through disciplined pacing to unleash a colossal Cataclysmic explosion.",
                "Encore Fever", "Skill hits (once every 1.2s) and every 6th attack hit build custom Encore (max 5, 14s: +8% Skill DMG per stack; coexists cleanly with native traits).",
                "Arena Ovations", "Raises Encore max to 8 (+8% Skill DMG, +7% Skill Cap per stack), and Combo Finishers surge -20% skill cooldowns (5s) + 1 Encore (once every 1.5s).",
                "Cataclysmic Finale", "At 8 Encore stacks, your next Skill spends all 8 for total +105% Skill DMG (replaces stack bonus), triggers an 8.5m Cataclysm explosion, and adds +5% Summon Gauge.")),

        // 23. Maglielle (pl2500)
        new(HeroMasteryKit.Maglielle, 0x12500u, "pl2500", "Maglielle", "Maglielle", "Light", "Symphony Superior", "pl2500",
            new(HeroMasteryKit.Maglielle, SkillMasteryStyle.Insight, "Blade Concerto", "cmn_icequ_01", "cmn_icskill_02_05",
                "Tempo > Encore Waltz", "Fill Tempo Gauge with sword volleys to enter Encore Waltz and inspire the party.",
                "Encore Waltz", "Finishers and Ranged hits fill Tempo (+20) and slash 5m (once every 1.5s); at 100, Encore Waltz activates 10s (+28% Ranged/Finisher DMG, +15% Crit DMG).",
                "Refrain Chain", "During Waltz, Finishers drop 3 magic swords on the target and enemies within 8m (once every 1.5s) and stack Refrain (max 3: +10% Finisher DMG, +10% Crit per stack).",
                "Grand Finale", "Landing a Skill or Finisher during the final 4s of Waltz buffs the entire party for 8s (+22% Skill DMG, +20% Skill Cap, +25% SBA Gain)."),
            new(HeroMasteryKit.Maglielle, SkillMasteryStyle.Essence, "Arcane Arsenal", "cmn_icequ_02", "cmn_icskill_02_08",
                "Spellblade & Sword Rain", "Stack Spellblade with Skills, heal wounded allies, and conjure Sword Rain damage fields.",
                "Spellblade", "Skill hits stack Spellblade (max 4, 12s: +10% Skill DMG, +10% Skill Cap per stack) and add +25 Tempo (or +25% SBA Gain 6s if Insight unawakened).",
                "Harmonic Mend", "At 2+ Spellblade stacks, Skills heal the lowest-HP ally 4% Max HP (once every 2.5s) and strike 5m (once every 2s).",
                "Sword Rain", "Finishers and Ranged hits (once every 1.5s) surge -38% skill cooldowns (5s) and unleash omnidirectional sword slashes (3.0s, 6m, 5 hits, once every 4s)."),
            new(HeroMasteryKit.Maglielle, SkillMasteryStyle.Crux, "Aegis Carillon", "cmn_icequ_03", "cmn_icskill_03_00",
                "Unbroken Carillon Ward", "Weave Carillon Wards for high offense while intact and shatter attackers on break.",
                "Carillon Ward", "Grants +12% DEF; every 6 hits weaves Carillon Ward (-35% next incoming hit + Barrier, once every 6s).",
                "Poised Blades", "While Carillon Ward is intact, gain +28% Ranged/Skill/Finisher DMG and +25% Crit Rate (taking damage consumes the ward).",
                "Shatter Chime", "Shattering Carillon Ward on hit taken explodes 6.5m (+ Glaciate 2s) and grants -35% skill cooldowns (5s).")),

        // 24. Beatrix (pl2600) — NO charged attacks!
        new(HeroMasteryKit.Beatrix, 0x12600u, "pl2600", "Beatrix", "Beatrix", "Water", "Immortal Assault", "pl2600",
            new(HeroMasteryKit.Beatrix, SkillMasteryStyle.Insight, "Chrono Fang", "cmn_icequ_01", "cmn_icskill_03_10",
                "Chrono Gauge > Frost Rift", "Fill Chrono Gauge on Finishers to enter Frost Rift and extend it with Skills.",
                "Frost Rift", "Combo Finishers fill Chrono Gauge (+25, 0-100); at 100, Frost Rift activates 10s (+28% Normal/Finisher DMG, -30% skill cooldowns).",
                "Rime Slash", "During Frost Rift, gain +30% Normal/Skill Cap and Finishers splash 5m frost waves (+ Frostbite, once every 1.5s).",
                "Rift Edge", "During Frost Rift, Skill hits extend Rift +1.5s (max +8s) and stack Rift Edge (max 5: +10% Crit DMG per stack)."),
            new(HeroMasteryKit.Beatrix, SkillMasteryStyle.Essence, "Pendulum Triad", "cmn_icequ_04", "cmn_icskill_05_04",
                "Triad Cycle > Convergence", "Ride the 6s rotating Triad Pendulum, lock all 3 Seals with Finishers, and unleash Convergence.",
                "Triad Cycle", "Cycles every 6s: Offense (+28% Normal/Skill DMG) > Guard (+20% DEF, -25% DMG taken) > Mending (4% HP/2s, +25% Crit Rate).",
                "Seal Lock", "Combo Finishers lock the active phase's 12s Seal (Offense: +30% SBA DMG; Guard: +25% Skill Cap; Mending: +22% Normal DMG).",
                "Triad Convergence", "Locking all 3 Seals activates 8s Convergence: all 3 modes active simultaneously +40% Finisher DMG and 6m frost echoes (once every 1.5s)."),
            new(HeroMasteryKit.Beatrix, SkillMasteryStyle.Crux, "Frostbite Relay", "cmn_icequ_02", "cmn_icskill_02_08",
                "3-Hit Escalating Relay", "Chain 3 Skill hits within 4s for escalating damage, arc blasts, and Glaciate finishers.",
                "Relay Link", "Skill hits gain +18% Skill DMG, +18% Skill Cap, and open a 4s Relay window.",
                "Tri-Strike Surge", "Chaining 3 Skill hits within 4s escalates +18% > +38% > +62% Skill DMG and blasts 6m on the 3rd hit (once every 2.5s).",
                "Chill Surge", "Completing a 3-hit Relay grants 6s Chill Surge (-45% skill cooldowns, +35% Crit Rate) and primes your next Skill to Glaciate 5.5m (2.5s, once every 4s).")),

        // 25. Eustace (pl2700)
        new(HeroMasteryKit.Eustace, 0x12700u, "pl2700", "Eustace", "Eustace", "Wind", "Dead-End Shot", "pl2700",
            new(HeroMasteryKit.Eustace, SkillMasteryStyle.Insight, "Close-Quarters Breach", "cmn_icequ_01", "cmn_icskill_02_00",
                "Point-Blank (within 8m)", "Fight at close range for Breach power, Tactical Wards, and 3-Shell Spread blasts.",
                "Breach Fire", "Ranged and Charged hits at within 8m grant 3s Breach (+28% Ranged/Charged DMG and +20% Crit Rate).",
                "Breach Ward", "Point-Blank Charged Shots (within 8m) arm Breach Ward (-35% next incoming hit, once every 5s) and blast 4.5m (once every 1.5s).",
                "Buckshot Spread", "Point-Blank Charged Shots (within 7m) fire a 3-target spread across 6m (once every 1.5s) and +28% Crit DMG (4s)."),
            new(HeroMasteryKit.Eustace, SkillMasteryStyle.Essence, "Arc Capacitor", "cmn_icequ_02", "cmn_icskill_02_08",
                "Charged > Arc Chains", "Charge Arc Cells, chain lightning on Skills, and detonate Static Locks.",
                "Arc Cell", "Charged Attacks surge -25% skill cooldowns (5s) and store Arc Cells (max 3).",
                "Arc Discharge", "Skill hits spend 1 Cell to arc lightning across 4 foes in 9m (once every 2s) and grant +25% Skill Cap (5s).",
                "Static Detonator", "Skill hits set an 8s Static Lock; Charged or Skill hits during the lock detonate 6.5m (-35% skill cooldowns 4s, once every 2.5s)."),
            new(HeroMasteryKit.Eustace, SkillMasteryStyle.Crux, "Overvolt Chamber", "cmn_icequ_05", "cmn_icskill_01_02",
                "4th Shot > Overvolt", "Load Overvolt shells, build no-hit Overvolt streaks, and fire an Overcharged Magazine.",
                "Overvolt Shell", "Every 4th Ranged/Charged hit loads an Overvolt Shell: next Charged deals +30% Charged DMG, +20% Normal Cap (5s), and blasts 4.5m (once every 1.5s).",
                "Overvolt Streak", "Charged Attacks stack Overvolt (max 5, 12s: +9% Charged/Ranged/Skill DMG, +4% Crit DMG per stack; taking damage resets all stacks).",
                "Volt Magazine", "Reaching 5 stacks loads a 7s Volt Magazine (no decay, +40% Crit Rate, +45% Charged/Ranged DMG, Ranged hits trigger a thunder explosion, once every 0.8s).")),

        // 26. Fraux (pl2800) — NO charged attacks!
        new(HeroMasteryKit.Fraux, 0x12800u, "pl2800", "Fraux", "Fraux", "Fire", "Devilish Rumble", "pl2800",
            new(HeroMasteryKit.Fraux, SkillMasteryStyle.Insight, "Scarlet Pendulum", "cmn_icequ_01", "cmn_icskill_02_02",
                "Crimson and Obsidian", "Fill both Crimson and Obsidian gauges, flip-kick between stances, and ignite Twin Flame.",
                "Pendulum Stances", "Normal/Finisher hits enter Crimson (+12 gauge, +22% Normal/Finisher DMG); Skill/Link hits enter Obsidian (+22 gauge, +22% Skill DMG) for 8s.",
                "Heel Flare", "Flipping between Crimson and Obsidian launches a 5.5m blast (once every 1.5s) and grants +25% Crit Rate (5s).",
                "Twin Flame", "Filling both gauges to 100 triggers 8s Twin Flame: Normal/Finisher hits burn a 3s 5m damage (4 hits, once every 2s) and Skills gain +42% DMG."),
            new(HeroMasteryKit.Fraux, SkillMasteryStyle.Essence, "Cinder Vigor", "cmn_icequ_04", "cmn_icskill_03_05",
                "6-Hit Vigor Charges", "Earn 3 Vigor Charges every 6 hits for guarded, healing, party-buffing Skills.",
                "Vigor Charges", "Every 6 attack hits grants 3 Vigor Charges; each Skill hit spends 1 charge for +32% Skill DMG and +20% Skill Cap.",
                "Ember Guard", "While Vigor Charges remain, cut incoming DMG by -38% and heal 3.5% Max HP per Skill hit (once every 2s).",
                "Vigor Boon", "Spending Vigor radiates 8s Vigor Boon to the entire party (+12.5% Normal/Skill DMG, +15% Crit Rate) and inflicts Frostbite in 6m."),
            new(HeroMasteryKit.Fraux, SkillMasteryStyle.Crux, "Inferno Wager", "cmn_icequ_05", "cmn_icskill_02_00",
                "Wager > Ignition Strike", "Embrace danger for Inferno Wager, condense 8 hits into Ignition Strikes, and ignite Rumble Apex.",
                "Inferno Wager", "Fighting at 75% HP or less or within 5s of taking damage activates Inferno Wager (+25% Skill/SBA DMG and +15% DEF).",
                "Ignition Strike", "Every 8 attack hits primes 1 Ignition Strike: next Skill deals +75% Skill DMG and detonates a 7m flame burst.",
                "Rumble Apex", "Unleashing an Ignition Strike triggers 7s Rumble Apex (+28% Crit DMG, +50% SBA Gain, +48% SBA DMG, and +4% Summon Gauge, once every 4s).")),

        // 27. Fediel (pl2900) — NO charged attacks!
        new(HeroMasteryKit.Fediel, 0x12900u, "pl2900", "Fediel", "Fediel", "Dark", "Cursed Stakes", "pl2900",
            new(HeroMasteryKit.Fediel, SkillMasteryStyle.Insight, "Duskstep Claws", "cmn_icequ_01", "cmn_icskill_02_10",
                "Duskstep > Void Orbs", "Reposition to prime Duskstep Finishers, stack Blight Claws, and unleash 3 Void Orbs.",
                "Duskstep", "Moving 3m or more within 2s primes Duskstep (6s): next Finisher deals +32% Finisher DMG, +20% Normal Cap (5s), and blasts 4.5m (once every 1.5s).",
                "Blight Claws", "Normal/Crit hits stack Blight Claws (max 6, 8s: +9% Finisher DMG and +6% Crit Rate per stack; spent on next Combo Finisher).",
                "Tri-Void Orbs", "Spending 4+ Blight Claws unleashes 3 staggered 5m Void Orbs over 0.6s (once every 2s) and heals 4% Max HP."),
            new(HeroMasteryKit.Fediel, SkillMasteryStyle.Essence, "Mire of Ruin", "cmn_icequ_02", "cmn_icskill_03_05",
                "Ruin Mire damage Zone", "Open corrosive Ruin Mire zones, extend them with claws, and detonate Glaciate blasts.",
                "Ruin Mire", "Skill hits open a 6.5m Ruin Mire damage zone (5.0s, hits every 0.5s + Frostbite, once every 4s).",
                "Creeping Mire", "Normal/Crit hits while Ruin Mire is active surge -30% skill cooldowns (4s) and extend the Mire +0.5s per hit (max +4s).",
                "Mire Eruption", "Finishers or Skills within 7m of Ruin Mire detonate a 6.5m dark blast (+ Glaciate 2s, once every 2.5s)."),
            new(HeroMasteryKit.Fediel, SkillMasteryStyle.Crux, "Abyssal Pact", "cmn_icequ_05", "cmn_icskill_02_02",
                "Veil > Dread Counter", "Spread Frostbite Veil, empower Skills with Finishers, and counter with Abyssal Retaliation.",
                "Abyss Veil", "Skill hits inflict Frostbite (6s) in 5.5m (once every 2.5s) and grant 6s Abyss Veil (+18% Skill DMG and +20% Skill Cap).",
                "Shadow Grace", "Combo Finishers grant 6s Shadow Grace (+32% Skill DMG and +20% Crit DMG).",
                "Dread & Retaliation", "Hits stack Dread (max 6, 6s: -9% skill cooldowns, +12% SBA Gain per stack; heavy hits 15% HP or more reset); taking damage within 3s of a Skill blasts 6m (once every 3s).")),

        // 28. Skyfarer / Freelancer Fallback (Modded Playable Bosses & Unknown ObjectIds)
        new(HeroMasteryKit.Skyfarer, 0u, "Freelancer", "Skyfarer", "Skyfarer (Modded / Boss)", "Astral", "Astral Resonance", "",
            new(HeroMasteryKit.Skyfarer, SkillMasteryStyle.Insight, "Astral Cadence", "cmn_icequ_01", "cmn_icskill_01_02",
                "Skill > Normal > Zenith", "Universal mastery for modded bosses: weave Astral Flow, Echoes, and Zenith Overdrive.",
                "Astral Flow", "Skill hits grant 6s Astral Flow (+20% Normal DMG, +18% Skill Cap); landing 5 Normal/Crit hits primes your next Skill for +45% Skill DMG.",
                "Astral Echo", "Primed Skill hits echo a 6m Astral Strike 0.25s later (once every 1.5s) and surge -30% skill cooldowns (5s).",
                "Zenith Tempo", "Skill and Crit hits stack Zenith (max 10, 8s: +4% Skill DMG, +3% Crit DMG per stack); hitting 10 triggers 6s Overdrive (+38% Skill DMG, +30% Crit)."),
            new(HeroMasteryKit.Skyfarer, SkillMasteryStyle.Essence, "Primal Convergence", "cmn_icequ_04", "cmn_icskill_05_04",
                "Skill > Summon / SBA", "Feed Primal Summon Gauge and unleash explosive Skill overdrive during Summons or post-SBA.",
                "Primal Charge", "Skill hits add +2.5% Summon Gauge (once every 2s) and grant +50% SBA Gain (6s).",
                "Convergence Surge", "While a Primal Summon is active or for 12s after an SBA, Skills gain +52% Skill DMG, +45% Skill Cap, and -45% skill cooldowns.",
                "Primal Splashes", "During Convergence, Skill hits splash 5.5m (once every 1s) and SBA hits deal +55% SBA DMG after the cap."),
            new(HeroMasteryKit.Skyfarer, SkillMasteryStyle.Crux, "Horizon Bulwark", "cmn_icequ_03", "cmn_icskill_03_00",
                "Guard > Vengeance > Arts", "Sustain and guard on Skills, punish attackers with Vengeance, and build unhurt Horizon Arts.",
                "Horizon Guard", "Skill hits heal 3.5% Max HP (once every 2s) and raise 4s Horizon Guard (-30% incoming DMG).",
                "Bulwark Vengeance", "Taking damage during Guard primes your next Skill for +72% Skill DMG and grants -45% skill cooldowns (5s).",
                "Horizon Arts", "Every 2s unhurt builds Horizon Arts Lv.1-4 (+10% Skill/SBA DMG, +6% DEF/lv); heavy hits (15% HP or more) drop 2 levels while Skills restore +1.")),
    ];
}
