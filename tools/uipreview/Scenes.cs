using ChaosSurvivors;

/// <summary>Representative HUD states for the offline preview (values mirror a mid/late 30-minute run).</summary>
internal static class Scenes
{
    private static readonly SlotSummary[] EarlyAttacks =
    [
        new("Lapide", 2, 5, false, true, 6.5f, 30.9f),
        new("Frost Burst", 1, 5, false, true, 0f, 24.0f),
    ];

    private static readonly SlotSummary[] EarlyPassives =
    [
        new("Arcane Haste", 1, 5, false, false),
    ];

    private static readonly SlotSummary[] LateAttacks =
    [
        new("Tempest of Seven", 5, 5, true, true, 4.2f, 22.4f,
            "Heavier light swords fall over a wider area, then burst.",
            [new("Power", "98.4x ATK", "98.4x ATK"), new("Damage Cap", "54.20M", "54.20M"), new("Cooldown", "22.4s", "22.4s"), new("Blast Radius", "8.4m", "8.4m"), new("Strikes", "4", "4")],
            "Catalyst: Astral Might  ·  Evolved"),
        new("Frost Burst", 5, 5, false, true, 0f, 24.0f,
            "Icy water bursts hit several nearby foes at once.",
            [new("Power", "54.6x ATK", "54.6x ATK"), new("Damage Cap", "26.64M", "26.64M"), new("Cooldown", "19.0s", "19.0s"), new("Blast Radius", "5.5m", "5.5m")],
            "Max rank! Ready to evolve into Glacial Volley"),
        new("Whirlwind", 3, 5, false, true, 9.1f, 17.3f,
            "A wide burst of wind erupts around you.",
            [new("Power", "38.2x ATK", "38.2x ATK"), new("Damage Cap", "14.90M", "14.90M"), new("Cooldown", "14.9s", "14.9s"), new("Blast Radius", "8.8m", "8.8m")],
            "Catalyst: Tempest Reach  >  Eye of the Storm"),
        new("Abyssal Chain", 4, 5, false, true, 15.5f, 20.6f,
            "A dark blast that can jump to more nearby foes.",
            [new("Power", "64.1x ATK", "64.1x ATK"), new("Damage Cap", "29.10M", "29.10M"), new("Cooldown", "17.0s", "17.0s"), new("Blast Radius", "4.8m", "4.8m"), new("Chain Chance", "58% (+20% per jump)", "58% (+20% per jump)")],
            "Catalyst: Duplicator  >  Eclipse Singularity"),
        new("Flame Pillar", 2, 5, false, true, 1.2f, 34.4f,
            "Powerful fire blasts erupt on nearby foes. Where they overlap, every one hits in full.",
            [new("Power", "55.0x ATK", "55.0x ATK"), new("Damage Cap", "22.10M", "22.10M"), new("Cooldown", "30.8s", "30.8s"), new("Blast Radius", "5.9m", "5.9m")],
            "Catalyst: Vitality  >  Solar Cataclysm"),
        new("World Sphere", 3, 5, false, true, 11.4f, 23.1f,
            "The World's spheres hit foes for 4s with Frostbite, then collapse.",
            [new("Power / Tick", "24.8x ATK", "24.8x ATK"), new("Damage Cap", "10.60M", "10.60M"), new("Cooldown", "23.1s", "23.1s"), new("Blast Radius", "6.9m", "6.9m"), new("DoT / Duration", "4x · 0.5s/4.0s + Frostbite", "4x · 0.5s/4.0s + Frostbite")],
            "Catalyst: Spell Echo  >  Arcarum Sphere"),
    ];

    private static readonly SlotSummary[] LatePassives =
    [
        new("Astral Might", 5, 5, false, false,
            Description: "Raises the party's ATK and damage cap for every hit and spell.",
            Stats: [new("Party Attack", "+105%", "+105%"), new("Damage Cap", "+630%", "+630%")],
            Footnote: "Catalyst for Lapide  >  Tempest of Seven"),
        new("Arcane Haste", 3, 5, false, false,
            Description: "Spells and skills come back sooner, and the SBA gauge fills faster.",
            Stats: [new("Spell & Skill CD", "-21%", "-21%"), new("SBA Gain", "+63%", "+63%")],
            Footnote: "Catalyst for Frost Burst  >  Glacial Volley"),
        new("Tempest Reach", 2, 5, false, false,
            Description: "Makes every spell's blast wider.",
            Stats: [new("Spell Radius", "+34%", "+34%")],
            Footnote: "Catalyst for Whirlwind  >  Eye of the Storm"),
        new("Duplicator", 3, 3, false, false,
            Description: "Spells strike more times, and some spells hit harder.",
            Stats: [new("Extra Strikes", "+3", "+3"), new("Abyssal Chain", "+18%", "+18%")],
            Footnote: "Catalyst for Abyssal Chain  >  Eclipse Singularity"),
        new("Spell Echo", 2, 5, false, false,
            Description: "Each spell has a chance to cast again for free. World Sphere gains power.",
            Stats: [new("Multicast Chance", "+24%", "+24%"), new("World Sphere", "+12%", "+12%")],
            Footnote: "Catalyst for World Sphere  >  Arcarum Sphere"),
        new("Vitality", 4, 5, false, false,
            Description: "More HP, stronger and more frequent crits, and slow healing.",
            Stats: [new("Party Max HP", "+39%", "+39%"), new("Crit Rate", "+32%", "+32%"), new("Crit Damage", "+60%", "+60%")],
            Footnote: "Catalyst for Flame Pillar  >  Solar Cataclysm"),
    ];

    private static PartyMemberRunesView[] SamplePartyRunes()
    {
        var d0 = RuneCatalog.Get(RuneId.ExplosiveCounter);
        var d1 = RuneCatalog.Get(RuneId.CrimsonRetribution);
        var d2 = RuneCatalog.Get(RuneId.PrimalEcho);
        var d3 = RuneCatalog.Get(RuneId.GlacialNova);
        static RuneSlotView Make(RuneDefinition d, int stars, float cdRem = 0f) => new(
            d.Id, d.Name, d.Category, RuneCatalog.SigilSpriteFor(d, stars), d.SkillSprite, stars,
            RuneCatalog.FormatDescription(d, stars), d.TriggerLabel, $"{RuneCatalog.CooldownAt(d, stars):0.#}s CD",
            RuneCatalog.BuildEffects(d, stars, stars),
            CooldownRemaining: cdRem,
            CooldownTotal: RuneCatalog.CooldownAt(d, stars));
        return
        [
            new(0, "Gran", 3, RuneCatalog.MaxSlotsPerMember, [Make(d0, 5), Make(d1, 3, cdRem: 2.8f), Make(d2, 2)]),
            new(1, "Narmaya", 2, RuneCatalog.MaxSlotsPerMember, [Make(d1, 4), Make(d3, 2)]),
            new(2, "Gallanza", 1, RuneCatalog.MaxSlotsPerMember, [Make(d0, 3)]),
            new(3, "Seofon", 1, RuneCatalog.MaxSlotsPerMember, [Make(d2, 5)]),
        ];
    }

    private static PartyMemberMasteriesView[] SamplePartyMasteries()
    {
        var loadout = new SkillMasteryLoadout();
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 3);
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 2);
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Crux, 1);
        loadout.SetMasteryRankSandbox(1, SkillMasteryStyle.Insight, 2);
        loadout.SetMasteryRankSandbox(1, SkillMasteryStyle.Essence, 3);
        loadout.SetMasteryRankSandbox(2, SkillMasteryStyle.Insight, 3);
        loadout.SetMasteryRankSandbox(3, SkillMasteryStyle.Crux, 3);
        var fake = new FakeBridge
        {
            PartyCount = 4,
            NativeMsp = 185_400,
            HasNativeMsp = true,
            PartyMembers =
            [
                new(0, "Gran", Encounters.ArenaCenter, 24_500, 92_000, 100_000, true, 0x10000u),
                new(1, "Narmaya", Encounters.ArenaCenter, 28_400, 88_000, 95_000, true, 0x11400u),
                new(2, "Gallanza", Encounters.ArenaCenter, 34_000, 130_000, 140_000, true, 0x12400u),
                new(3, "Fediel", Encounters.ArenaCenter, 27_900, 94_000, 98_000, true, 0x12900u),
            ],
        };
        return loadout.BuildPartyViews(fake.Frame, currentTick: 100);
    }

    public static HudState Combat(bool early)
    {
        var party = new PartyPassiveStats(1.05f, 630f, 0.39f, 0f, 32f, 60f, 0.016f, 21f, 63f, 0f, MulticastChanceBonus: early ? 0f : 24f);
        var build = new PlayerBuildStats(96_209, 131f, 182f, 0f, 0f, 0f, 0f, 0f);
        var diag = new DiagnosticsSnapshot(58.7f, 17.0f, 21, 33, 8337, 3150, 2327, 280, 300, 211, 6, 10840, 10635, 67,
            6962, 60000, 434, 10938, 0, 10, 0, 292, 11.6f, 2291, 1821, 401, 877279442, "Uncap Crit/SBA NetGuard(7) Cam Inhole RankS+",
            SeUsed: 48, SeCapacity: 128, EmitterUsed: 21, EmitterCapacity: 64);
        return new HudState(
            Visible: true,
            Status: "Combat",
            ActiveSeconds: early ? 95.4 : 1080.5,
            DurationSeconds: 1800,
            Level: early ? 4 : 34,
            Experience: early ? 61 : 2140,
            NextLevelExperience: early ? 132 : 3172,
            Enemies: early ? 31 : 187,
            Bosses: early ? 0 : 2,
            PartyCount: early ? 1 : 4,
            Gold: early ? 145 : 16_614,
            BankedGold: 4_200,
            OfferId: 7,
            Rerolls: 2,
            Cards: [],
            Markers: [],
            AttackSlots: early ? EarlyAttacks : LateAttacks,
            PassiveSlots: early ? EarlyPassives : LatePassives,
            Banner: early ? "" : "BOSS APPROACHING · Ancient Dragon (Lv.310)",
            BannerKind: 1,
            StatsSummary: "Might +105%  |  CDR -21%  |  SBA +63%  |  Area +34%  |  Amount +3  |  Pickup 5.3m  |  Luck +19%  |  DEF +0%  |  Crit +32%",
            Defeated: early ? 42 : 10_659,
            BuildStats: build,
            PartyStats: party,
            SpellCooldownScale: early ? 0.95f : 0.79f,
            SpellAreaScale: early ? 1f : 1.34f,
            SpellBonusAmount: early ? 0 : 3,
            PickupRadius: early ? 3.5f : 5.3f,
            Luck: early ? 1f : 1.19f,
            Diagnostics: diag,
            PartyRunes: early ? null : SamplePartyRunes(),
            PartyMasteries: early ? null : SamplePartyMasteries(),
            CustomMasteryStatuses: early ? null : SampleCustomMasteryStatuses());
    }

    private static CustomMasteryStatusView[] SampleCustomMasteryStatuses() =>
    [
        new("Encore", "ENCORE", "cmn_icskill_02_02", 6, 8, 11.2f, 14f, Tone: 2),
        new("Torque", "TORQUE", "cmn_icskill_03_00", 4, 4, 9.4f, 12f, Tone: 1),
        new("Rampage", "RAMPAGE", "cmn_icskill_02_00", 0, 0, 5.8f, 8f, Tone: 2),
        new("Azure Crest", "AZURE", "cmn_icskill_03_10", 5, 5, 7.5f, 10f, Tone: 5, IsPartyAura: true),
    ];

    public static HudState Draft() => Combat(early: false) with
    {
        Status = "Choose an upgrade",
        Banner = "",
        OfferId = 21,
        RerollAvailable = true,
        Cards =
        [
            new(
                "Frost Burst",
                "Icy water bursts hit several nearby foes at once.",
                5,
                "Attack",
                MaxRank: 5,
                Stats:
                [
                    new("Power", "57.8x", "66.0x (+14%)"),
                    new("Damage Cap", "26.64M", "33.30M"),
                    new("Blast Radius", "5.1m", "5.5m"),
                    new("Cooldown", "19.0s", "19.0s"),
                ],
                Footnote: "Max rank! Ready to evolve into Glacial Volley"),
            new(
                "Eclipse Singularity",
                "Wider dark blasts jump between foes more often. Long chains end in an extra burst.",
                6,
                "Evolution",
                IsEvolution: true,
                MaxRank: 5,
                Stats:
                [
                    new("Power", "74.7x", "115.8x (+55%)"),
                    new("Damage Cap", "35.51M", "56.82M"),
                    new("Cooldown", "16.3s", "12.2s"),
                    new("Blast Radius", "4.8m", "6.7m"),
                    new("Chain Chance", "58%", "60% (+30% per jump)"),
                ],
                Footnote: "Catalyst: Duplicator  ·  Permanent Evolution"),
            new(
                "Vitality",
                "More HP, stronger and more frequent crits, and slow healing.",
                5,
                "Passive",
                MaxRank: 5,
                Stats:
                [
                    new("Party Max HP", "+39%", "+45%"),
                    new("Crit Rate", "+32%", "+40%"),
                    new("Crit Damage", "+60%", "+75%"),
                    new("HP Regen", "1.60%/s", "2.00%/s"),
                ],
                Footnote: "Evolves Flame Pillar  >  Solar Cataclysm"),
        ],
    };

    public static HudState Bounty() => Combat(early: false) with
    {
        Status = "Choose an upgrade",
        Banner = "",
        OfferId = 31,
        Rerolls = 0,
        Cards =
        [
            new(
                "Skyfarer's Bounty",
                "Every upgrade is at max. Take 210 Gold instead.",
                0,
                "Gold",
                Stats:
                [
                    new("Gold Reward", "—", "+210"),
                    new("Fortune Bonus", "+40%", "+40%"),
                ]),
        ],
    };

    public static HudState DraftUnion() => Combat(early: false) with
    {
        Status = "Choose an upgrade",
        Banner = "",
        OfferId = 140,
        Rerolls = 6,
        Cards =
        [
            new(
                "Magnetism",
                "Pulls XP gems in from farther away and raises XP gained.",
                3,
                "Passive",
                MaxRank: 5,
                Stats:
                [
                    new("Pickup Radius", "6.2m", "7.1m"),
                    new("XP Gain", "+36%", "+48%"),
                    new("Event Horizon", "+24%", "+32%"),
                ],
                Footnote: "Evolves Event Horizon > Singularity Collapse",
                Rung: CardRung.Normal),
            new(
                "Tempest of Seven",
                "Heavier light swords fall over a wider area, then burst.",
                6,
                "Evolution",
                IsEvolution: true,
                MaxRank: 5,
                Stats:
                [
                    new("Power", "98.4x", "152.5x (+55%)"),
                    new("Damage Cap", "54.20M", "86.72M"),
                    new("Cooldown", "22.4s", "19.7s"),
                    new("Blast Radius", "8.4m", "10.6m"),
                ],
                Footnote: "Catalyst: Astral Might  ·  Permanent Evolution",
                Rung: CardRung.Evolution),
            new(
                "Proto Bahamut",
                "Fuses 2 evolved attacks. Proto Bahamut's growing beam ends in a massive burst. Summon damage makes it stronger.",
                1,
                "Union",
                IsEvolution: false,
                MaxRank: 5,
                Stats:
                [
                    new("Power", "New", "303.8x ATK"),
                    new("Damage Cap", "New", "383.80M"),
                    new("Cooldown", "—", "31.2s"),
                    new("Blast Radius", "—", "15.6m"),
                    new("Beam", "—", "9 hits + burst"),
                ],
                Footnote: "Fuses Tempest of Seven + Eclipse Singularity",
                Rung: CardRung.Union),
        ],
    };

    public static HudState DraftTranscendent() => Combat(early: false) with
    {
        Status = "Choose an upgrade",
        Banner = "",
        OfferId = 141,
        Rerolls = 4,
        Cards =
        [
            new(
                "Stormcaller",
                "Lightning strikes nearby foes. The bolts grow at Lv. 4.",
                2,
                "Attack",
                MaxRank: 5,
                Stats:
                [
                    new("Power", "52.5x", "63.0x (+20%)"),
                    new("Damage Cap", "6.39M", "9.13M"),
                    new("Cooldown", "52.2s", "50.1s"),
                    new("Blast Radius", "3.6m", "3.9m"),
                ],
                Footnote: "Catalyst: Arcane Haste > Tempest Judgment",
                Rung: CardRung.Normal),
            new(
                "Proto Bahamut",
                "Fuses 2 evolved attacks. Proto Bahamut's growing beam ends in a massive burst. Summon damage makes it stronger.",
                4,
                "Attack",
                IsEvolution: false,
                MaxRank: 5,
                Stats:
                [
                    new("Power", "44.8x", "51.2x (+14%)"),
                    new("Damage Cap", "24.70M", "30.40M"),
                    new("Cooldown", "50.2s", "48.0s"),
                    new("Blast Radius", "11.0m", "11.0m"),
                    new("Beam", "9 hits + burst", "9 hits + burst"),
                ],
                Footnote: "Catalyst: Primal Resonance  >  Transcendent Blue",
                Rung: CardRung.Union),
            new(
                "Transcendent Blue",
                "Proto Bahamut's beam starts wider and ends in a colossal burst. Summon damage makes it stronger.",
                6,
                "Evolution",
                IsEvolution: true,
                MaxRank: 5,
                Stats:
                [
                    new("Power", "380.0x", "589.0x (+55%)"),
                    new("Damage Cap", "480.00M", "768.00M"),
                    new("Cooldown", "29.0s", "25.4s"),
                    new("Beam", "9 hits + burst", "9 hits + huge burst"),
                ],
                Footnote: "Catalyst: Primal Resonance  ·  Permanent Evolution",
                Rung: CardRung.Transcendent),
        ],
    };

    public static HudState CombatUnionHud()
    {
        var hud = Combat(early: false);
        var slots = hud.AttackSlots.ToArray();
        slots[0] = new SlotSummary(
            "Proto Bahamut", 4, 5, false, true, 0f, 31.2f,
            "Fuses 2 evolved attacks. Proto Bahamut's growing beam ends in a massive burst. Summon damage makes it stronger.",
            [new("Power", "303.8x ATK", "303.8x ATK"), new("Damage Cap", "383.80M", "383.80M")],
            "Catalyst: Primal Resonance  >  Transcendent Blue");
        slots[1] = new SlotSummary(
            "Transcendent Blue", 5, 5, true, true, 0f, 25.4f,
            "Proto Bahamut's beam starts wider and ends in a colossal burst. Summon damage makes it stronger.",
            [new("Power", "589.0x ATK", "589.0x ATK"), new("Damage Cap", "768.00M", "768.00M")],
            "Catalyst: Primal Resonance  ·  Transcended");
        return hud with { Banner = "", AttackSlots = slots };
    }

    public static HudState Treasure(int tier)
    {
        TreasurePrizeItem[] items = tier switch
        {
            >= 5 =>
            [
                new("Astral Might", "Astral Might", "Lv. 5"),
                new("Whirlwind", "Whirlwind", "Lv. 4"),
                new("Abyssal Chain", "Abyssal Chain", "Lv. 5"),
                new("Vitality", "Vitality", "Lv. 5"),
                new("Fortune", "Bonus Gold", "+75 Gold", IsSpecial: true),
                new("Green Potion", "Green Potion", "+1 Potion", IsHealing: true),
            ],
            >= 3 =>
            [
                new("Whirlwind", "Whirlwind", "Lv. 4"),
                new("Arcane Haste", "Arcane Haste", "Lv. 4"),
                new("Fortune", "Bonus Gold", "+40 Gold", IsSpecial: true),
            ],
            _ =>
            [
                new("Skyfarer's Bounty", "Blessing Draft", "Choose 1 of 3", IsSpecial: true),
                new("Green Potion", "Green Potion", "+1 Potion", IsHealing: true),
            ],
        };
        return Combat(early: false) with
        {
            Banner = "",
            ActiveTreasure = new TreasureCeremony(100 + tier, tier, tier >= 5 ? 1_240 : tier >= 3 ? 420 : 25, 1, tier == 1, items),
        };
    }

    public static HudState Shop(string projectRoot, bool locked = false)
    {
        var dir = Path.Combine(projectRoot, ".cache", "uipreview", (locked ? "profile-locked" : "profile") + Environment.ProcessId);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(dir, recursive: true); } catch (IOException) { } };
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        Directory.CreateDirectory(dir);
        var store = new MetaProfileStore(dir, _ => { });
        for (int r = 0; r < 6; r++)
            store.TryGrant(Guid.NewGuid(), 1_000);
        var director = new RunDirector(dir, new SurvivorSettings(1800, 300, 12, 1, EnforceUnlocks: locked), _ => { });
        var game = new FakeBridge
        {
            InQuest = false,
            InTown = true,
            GameDirectory = Path.GetFullPath(Path.Combine(projectRoot, "../..")),
            NativeRupies = 66_420_000,
            HasNativeRupies = true,
            NativeMsp = 185_400,
            HasNativeMsp = true,
        };
        var hud = Tick(director, game, new HudCommand(0, HudAction.OpenMeta, 0));
        // Buy a spread of ranks so the list shows varied states (affordable, expensive, maxed).
        int[] buys = locked ? [0, 1] : [0, 0, 0, 1, 1, 2, 4, 4, 4, 4, 5, 6, 7, 8, 9, 10, 11, 11];
        foreach (var index in buys)
            hud = Tick(director, game, new HudCommand(hud.OfferId, HudAction.Select, index));
        return hud;
    }

    private static int _difficultyPromptCounter;

    public static HudState TownHub(string projectRoot) => Shop(projectRoot) with { UnlockToast = null };

    public static HudState TownHubWithUpdate(string projectRoot) => TownHub(projectRoot) with
    {
        AvailableUpdateVersion = "1.1.0",
        AvailableUpdatePage = "https://www.nexusmods.com/granbluefantasyrelink/mods/932",
    };

    public static HudState DifficultySelect(int highestUnlocked, int highestCleared, QuestDifficulty selected, bool enforceUnlocks = true,
        bool fromQuestCounter = true, int promptId = 0)
    {
        int id = promptId > 0 ? promptId : ++_difficultyPromptCounter;
        var hud = Combat(early: false);
        return hud with
        {
            Visible = true,
            Status = "Town",
            Banner = "",
            TownName = "Folca",
            ShopEntries = [],
            ActiveDifficultySelect = new DifficultySelectState(id, selected, highestUnlocked, highestCleared, enforceUnlocks, fromQuestCounter),
            ActiveDifficulty = selected,
        };
    }

    public static HudState ForgeBriefing()
    {
        var forge = new RolanState();
        var run = new Progression(new RunRandom(328), default) { Rolan = forge };
        foreach (var id in new[] { UpgradeId.Lapide, UpgradeId.EarthShatter, UpgradeId.PrimalCall,
            UpgradeId.WorldSphere, UpgradeId.GatekeeperSpin, UpgradeId.ProtoBahamut })
            run.SetSpellSandbox(id, 5, id != UpgradeId.Lapide);
        foreach (var id in new[] { UpgradeId.Haste, UpgradeId.Armor, UpgradeId.Vitality,
            UpgradeId.ArcaneArts, UpgradeId.PrimalResonance, UpgradeId.SpellEcho })
            run.SetPassiveSandbox(id, Progression.MaxRank(id));
        forge.BeginVisit(run, isAnchorVisit: false);
        foreach (var id in new[] { UpgradeId.Armor, UpgradeId.Vitality })
        {
            forge.SetExSandbox(id, true);
            int index = (int)id - Progression.SpellCount;
            forge.SetSubstatDirect(index, 0, new(RolanSubstatKind.CritRate, RolanTier.A, 3.5f));
            forge.SetSubstatDirect(index, 1, new(RolanSubstatKind.CooldownReduction, RolanTier.S, 2.3f, Locked: true));
            forge.SetSubstatDirect(index, 2, new(RolanSubstatKind.DamageCap, RolanTier.SPlusPlus, 35, Locked: true));
        }
        forge.SetSpellModDirect(UpgradeId.EarthShatter, new(RolanSpellModKind.RendingMark, RolanTier.C, 4));
        forge.SetSpellModDirect(UpgradeId.PrimalCall, new(RolanSpellModKind.BossBreaker, RolanTier.S, 32));
        forge.SetSpellModDirect(UpgradeId.ProtoBahamut, new(RolanSpellModKind.ChronoSpark, RolanTier.SPlusPlus, 35));
        var attacks = run.AttackSlotSummaries();
        for (int i = 0; i < attacks.Length; i++)
            attacks[i] = attacks[i] with { CooldownTotal = 27 - 1.9f * i };
        return Combat(false) with
        {
            BriefingOpen = true, Banner = "", AttackSlots = attacks, PassiveSlots = run.PassiveSlotSummaries(),
            PartyStats = run.ComputePartyStats(), SpellCooldownScale = run.Cooldown,
            SpellAreaScale = run.AreaScale, SpellBonusAmount = run.BonusAmount
        };
    }

    public static HudState UnlockHub(string projectRoot, string[]? claimed = null, string[]? claimable = null, bool enforced = true)
    {
        var shop = Shop(projectRoot, locked: enforced);
        var progress = new UnlockProgressStats(shop.CompletedRuns, 872, 2, 3, 1, 1, 2, 0, 513, 21, 605, 1, 1250);
        var claimedSet = new HashSet<string>(claimed ?? [], StringComparer.Ordinal);
        var claimableSet = new HashSet<string>(claimable ?? [], StringComparer.Ordinal);
        return shop with { UnlockToast = null, Unlocks = UnlockCatalog.BuildSummary(progress, claimedSet, claimableSet, enforced) };
    }

    public static HudState ForgePeak(HudState hud, RolanTier tier)
    {
        var shop = hud.ActiveRolanShop!;
        var offer = shop.PendingSpellModRoll!;
        var def = RolanCatalog.GetSpellMod(offer.CandidateMod.Kind)!;
        var roll = offer.CandidateMod with { Tier = tier, PrimaryValue = def.TierValues[(int)tier] };
        var plan = RollRevealPlan.For(tier, RollRevealPlan.Selected);
        return hud with { ActiveRolanShop = shop with
        {
            ShopRollReveal = plan, ShopRollRevealProgress = (plan.Impact + 0.034f) / plan.UnlockAt,
            PendingSpellModRoll = offer with
            {
                CandidateMod = roll, CandidateModName = $"{def.Name} ({RolanCatalog.TierLabel(tier)})",
                CandidateModSummary = RolanCatalog.FormatSpellModSummary(roll)
            }
        }};
    }

    public static HudState RolanArrival()
    {
        var hud = Combat(early: false);
        var spells = hud.AttackSlots.ToArray();
        var passives = hud.PassiveSlots.ToArray();
        spells[0] = spells[0] with { SpellModBadge = "Aegis Weave S++", SpellModTier = RolanTier.SPlusPlus };
        passives[0] = passives[0] with { IsEx = true };
        passives[3] = passives[3] with { IsEx = true };
        return hud with
        {
            ActiveSeconds = 1411, Banner = "", AttackSlots = spells, PassiveSlots = passives,
            RolanPresent = true, RolanRemainingSeconds = 29, RolanCutInId = 14,
            PartyShieldFractions = [0.32f, 0.15f, 0f, 0.5f], LeaderShieldFraction = 0.32f,
            Markers = [new(new(0.68f, 0.56f), MarkerKind.Rolan, 29f / 30)]
        };
    }

    public static HudState RolanShop(bool phase2, bool goodwill = false, int comparison = 0)
    {
        var forge = new RolanState();
        var progression = new Progression(new RunRandom(302), default) { Rolan = forge };
        foreach (var id in new[] { UpgradeId.Might, UpgradeId.Haste, UpgradeId.Amount, UpgradeId.Fortune, UpgradeId.Armor, UpgradeId.SpellEcho })
        {
            int rank = id == UpgradeId.Haste ? 3 : id == UpgradeId.SpellEcho ? 2 : Progression.MaxRank(id);
            progression.SetPassiveSandbox(id, goodwill ? Math.Min(rank, Progression.MaxRank(id) - 1) : rank);
        }
        foreach (var id in new[] { UpgradeId.Lapide, UpgradeId.Whirlwind, UpgradeId.PrimalCall, UpgradeId.WorldSphere, UpgradeId.GatekeeperSpin, UpgradeId.ProtoBahamut })
            progression.SetSpellSandbox(id, 5, true);
        forge.BeginVisit(progression, isAnchorVisit: !phase2);
        if (phase2) forge.SetExSandbox(UpgradeId.Fortune, true);
        int armor = (int)UpgradeId.Armor - Progression.SpellCount;
        forge.SetSubstatDirect(armor, 0, new(RolanSubstatKind.MaxHpPct, RolanTier.SPlus, 8.4f, Locked: true));
        forge.SetSubstatDirect(armor, 1, new(RolanSubstatKind.Armor, RolanTier.C, 2));
        forge.SetSubstatDirect(armor, 2, new(RolanSubstatKind.CritRate, RolanTier.B, 2.7f));
        forge.SetSpellModDirect(UpgradeId.Lapide, new(RolanSpellModKind.RendingMark, RolanTier.S, 7));
        forge.SetSpellModDirect(UpgradeId.WorldSphere, new(RolanSpellModKind.FrostbindTether, RolanTier.A, 17, 15));
        forge.SetSpellModDirect(UpgradeId.ProtoBahamut, new(RolanSpellModKind.SbaDynamo, RolanTier.B, 0.8f));
        string message = goodwill ? "No maxed passives yet. Claim a free rank with Rolan's Goodwill." :
            phase2 ? "Choose an upgrade. Each roll gives you a choice between the old and new effects." :
            "Raise a passive at max level to EX to unlock its Keystone.";
        var shop = forge.BuildShopState(730 + comparison + (phase2 ? 10 : 0) + (goodwill ? 20 : 0), progression,
            1264, true, ExchangeCatalog.TransmarvelVoucherFallbackId, ExchangeCatalog.TransmarvelVoucherFallbackSprite,
            phase2, phase2 ? 0 : 300.1, message, 0);
        if (comparison == 1)
        {
            var slots = forge.GetSubstats(armor);
            shop = shop with
            {
                RollsUsed = 3, ExPromotionsUsed = 1,
                PendingSubstatRoll = new(armor, "Aegis Plate", slots, [slots[0],
                    new(RolanSubstatKind.DamageCap, RolanTier.SPlusPlus, 35), new(RolanSubstatKind.CritRate, RolanTier.A, 3.5f)])
            };
        }
        if (comparison == 2)
        {
            var entry = shop.EvolvedSpells[^1];
            var candidate = new RolanSpellModRoll(RolanSpellModKind.AegisWeave, RolanTier.SPlusPlus, 3.5f);
            shop = shop with
            {
                RollsUsed = 4, ExPromotionsUsed = 1,
                PendingSpellModRoll = new(entry.SpellIndex, entry.EvolvedName, entry.CurrentMod, entry.CurrentModName, entry.CurrentModSummary,
                    candidate, "Aegis Weave (S++)", RolanCatalog.FormatSpellModSummary(candidate, entry.CastProcCoeff))
            };
        }
        return Combat(false) with { ActiveSeconds = phase2 ? 1290 : 900, Banner = "", ActiveRolanShop = shop };
    }

    public static HudState SierokarteShop()
    {
        var partyMembers = new PartyMemberInfo[]
        {
            new(0, "Gran", Encounters.ArenaCenter, 24_500, 92_000, 100_000, true),
            new(1, "Narmaya", Encounters.ArenaCenter, 28_400, 88_000, 95_000, true),
            new(2, "Gallanza", Encounters.ArenaCenter, 34_000, 130_000, 140_000, true),
            new(3, "Seofon", Encounters.ArenaCenter, 27_900, 94_000, 98_000, true),
        };
        var fake = new FakeBridge
        {
            PartyCount = 4,
            PartyMembers = partyMembers,
            NativeRupies = 66_420_000,
            HasNativeRupies = true,
        };
        var loadout = new RuneLoadout();
        var rng = new RunRandom(19);
        // Seed 2 existing Runes on Gran so the preview shows both an Upgrade (1★ -> 2★) and New (1★) offers + equipped slots.
        loadout.RollVisitShelf(rng, 4);
        loadout.TryPurchaseOffer(0, 0, fake, out _, out _);
        loadout.TryPurchaseOffer(0, 1, fake, out _, out _);
        loadout.RollVisitShelf(rng, 4);
        loadout.TryPurchaseOffer(1, 0, fake, out _, out _);
        // Roll fresh visit shelf for display and buy 1 offer so the UI clearly shows 2 / 3 LEFT purchase limit counter.
        loadout.RollVisitShelf(rng, 4);
        loadout.TryPurchaseOffer(2, 0, fake, out _, out _);
        var shop = loadout.BuildShopState(
            shopId: 77,
            frame: fake.Frame,
            selectedPartySlot: 0,
            message: "Welcome to the Knickknack Shack! Install Runes on any party member (up to 3 per visit).",
            messageKind: 0);
        return Combat(early: false) with
        {
            Banner = "",
            ActiveRuneShop = shop,
            PartyRunes = shop.Party,
        };
    }

    public static HudState HistoriathShop()
    {
        var partyMembers = new PartyMemberInfo[]
        {
            new(0, "Gran", Encounters.ArenaCenter, 24_500, 92_000, 100_000, true, 0x10000u),
            new(1, "Narmaya", Encounters.ArenaCenter, 28_400, 88_000, 95_000, true, 0x11400u),
            new(2, "Gallanza", Encounters.ArenaCenter, 34_000, 130_000, 140_000, true, 0x12400u),
            new(3, "Fediel", Encounters.ArenaCenter, 27_900, 94_000, 98_000, true, 0x12900u),
        };
        var fake = new FakeBridge
        {
            PartyCount = 4,
            PartyMembers = partyMembers,
            NativeRupies = 66_420_000,
            HasNativeRupies = true,
            NativeMsp = 185_400,
            HasNativeMsp = true,
        };
        var loadout = new SkillMasteryLoadout();
        // Seed ranks so Narmaya (slot 1) simultaneously displays all 3 updated 1.5x MSP prices:
        // Insight Lv.1 -> 5,250 MSP, Essence Lv.2 -> 10,500 MSP, Crux Lv.0 -> 2,250 MSP!
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Insight, 1);
        loadout.SetMasteryRankSandbox(0, SkillMasteryStyle.Essence, 2);
        loadout.SetMasteryRankSandbox(1, SkillMasteryStyle.Insight, 1);
        loadout.SetMasteryRankSandbox(1, SkillMasteryStyle.Essence, 2);
        loadout.BeginVisit(4);
        // Spend 1 visit purchase on Gallanza so top capsule shows 2 / 3 LEFT cleanly.
        loadout.TryPurchaseStyle(2, (int)SkillMasteryStyle.Insight, fake.Frame, fake, out _, out _);
        var shop = loadout.BuildShopState(
            shopId: 88,
            frame: fake.Frame,
            selectedPartySlot: 1,
            message: "Welcome to the Conflux Atelier. Spend MSP to awaken each hero's unique Skill Masteries (3/visit).",
            messageKind: 0);
        return Combat(early: false) with
        {
            Banner = "",
            NativeMsp = fake.NativeMsp,
            HasNativeMsp = true,
            ActiveMasteryShop = shop,
            PartyMasteries = shop.Party,
        };
    }

    public static HudState HistoriathShopLimitReached()
    {
        var partyMembers = new PartyMemberInfo[]
        {
            new(0, "Gran", Encounters.ArenaCenter, 24_500, 92_000, 100_000, true, 0x10000u),
            new(1, "Narmaya", Encounters.ArenaCenter, 28_400, 88_000, 95_000, true, 0x11400u),
        };
        var fake = new FakeBridge
        {
            PartyCount = 2,
            PartyMembers = partyMembers,
            NativeMsp = 185_400,
            HasNativeMsp = true,
        };
        var loadout = new SkillMasteryLoadout();
        loadout.BeginVisit(2);
        loadout.TryPurchaseStyle(0, 0, fake.Frame, fake, out _, out _);
        loadout.TryPurchaseStyle(1, 0, fake.Frame, fake, out _, out _);
        var shop = loadout.BuildShopState(
            shopId: 89,
            frame: fake.Frame,
            selectedPartySlot: 1,
            message: "Visit limit reached (2/2 upgrades this meetup).",
            messageKind: 2);
        return Combat(early: false) with
        {
            Banner = "",
            PartyCount = 2,
            NativeMsp = fake.NativeMsp,
            HasNativeMsp = true,
            ActiveMasteryShop = shop,
            PartyMasteries = shop.Party,
        };
    }

    public static HudState TrainingSandbox(HeroMasteryKit? heroKit = null)
    {
        var baseCombat = Combat(early: false);
        int[] spellRanks = [5, 3, 2, 0, 4, 0, 5, 5, 0, 5];
        bool[] spellEvo = [true, false, false, false, false, false, false, true, false, true];
        int[] passiveRanks = [5, 5, 4, 3, 2, 3, 4, 5, 3, 5, 2, 5];
        var sandbox = new TrainingSandboxState(
            Available: true,
            Active: true,
            DummyFound: true,
            AutoCastEnabled: true,
            ForceMulticast: true,
            CameraZoomEnabled: false,
            SpellRanks: spellRanks,
            SpellEvolved: spellEvo,
            PassiveRanks: passiveRanks,
            SpawnedMobCount: 5,
            TotalRuneProcs: 14,
            SpellCasts: 28,
            SpellHits: 164,
            StatusNote: "Cast Arcarum Sphere at 6 foes.");
        if (heroKit is { } kit)
        {
            var hero = SkillMasteryCatalog.GetHero(kit);
            var player = new FakeBridge
            {
                PartyMembers = [new(0, hero.Name, Encounters.ArenaCenter, 24_000, 100_000, 100_000, true, hero.PrimaryObjectId)]
            };
            baseCombat = baseCombat with
            {
                PartyCount = 1,
                PartyMasteries = new SkillMasteryLoadout().BuildPartyViews(player.Frame, currentTick: 100),
            };
        }
        return baseCombat with
        {
            Status = "Training Sandbox",
            Banner = "",
            Enemies = 6,
            Bosses = 1,
            Sandbox = sandbox,
        };
    }

    private static HudState Tick(RunDirector director, FakeBridge game, HudCommand? command)
    {
        game.Advance();
        return director.Tick(game, 0.1, command, true);
    }
}
