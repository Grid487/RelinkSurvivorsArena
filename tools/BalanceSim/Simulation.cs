using System.Numerics;
using ChaosSurvivors;

internal sealed record VoucherTotals(
    int Initial, int Remaining, int TotalSpent, int TotalAttempts, int TotalSuccesses, int TotalRefusals,
    int ExSpent, int ExAttempts, int ExSuccesses, int ExRefusals,
    int SpellModSpent, int SpellModAttempts, int SpellModSuccesses, int SpellModRefusals,
    int SubstatSpent, int SubstatAttempts, int SubstatSuccesses, int SubstatRefusals,
    int Visits, int VisitsWithSpend, int VisitsWithRefusal, int MaxVisitSpent);

internal static class Simulation
{
    public static readonly int[] Minutes = [3, 10, 20, 27, 29];
    public static readonly string[] Metrics =
    [
        "MobTTK", "BossTTK", "EHP", "PeakBurst", "TTLHits", "TTLSeconds", "Level", "Gold",
        "NativeShare", "SpellShare", "RuneShare", "MasteryShare", "NativeCapBoundPct", "SpellCapBoundPct",
        "EffectiveDEF", "SpellCDR", "CapMultiplier"
    ];
    private static readonly uint[] HeroIds = SkillMasteryCatalog.Heroes.Select(h => h.PrimaryObjectId).Where(id => id != 0).ToArray();
    private static readonly Action<string> Quiet = _ => { };
    private static readonly uint[] Flags =
    [
        0, CritOverflow.HitChargedAttackFlag, CritOverflow.HitComboFinisherFlag, CritOverflow.HitSkillAttackFlag,
        CritOverflow.HitLinkAttackFlag, CritOverflow.HitSbaAttackFlag, 0
    ];
    private static readonly double[][] Rates = [[1.7,.18,.30,.27,.035,.011,.018], [4.5,.09,.30,.43,.035,.011,.018], [.65,.42,.12,.19,.035,.011,.018]];
    private static readonly double[][] Motion = [[3,8,9,8,19,90,60], [1.7,4,6,5,19,90,60], [4,17,14,12,19,90,60]];
    internal static readonly double[] HitCaps = [75_000, 260_000, 220_000, 250_000, 450_000, 2_200_000, 900_000];
    internal const double NativeRawToCap = 3.8;
    internal const double BossHitArrival = .36 * .22;
    private const double MobHitArrival = .17 * .22;

    internal sealed record Result(double[][] Snapshots, double?[] Milestones, int FinalLevel, double Gold, long Rupies, long Msp, int BossKills, int Downs, VoucherTotals Vouchers,
        double MedianBossKillSeconds = 0, double MaxBossesAlive = 0, double MeanBossesAlive = 0);

    private static void RecordVoucherDelta(Bridge bridge, int spentBefore, int attemptsBefore, int refusalsBefore,
        ref int spent, ref int attempts, ref int successes, ref int refusals)
    {
        int spentDelta = bridge.VouchersSpent - spentBefore;
        int attemptsDelta = bridge.VoucherSpendAttempts - attemptsBefore;
        int refusalsDelta = bridge.VoucherSpendRefusals - refusalsBefore;
        spent += spentDelta;
        attempts += attemptsDelta;
        refusals += refusalsDelta;
        successes += attemptsDelta - refusalsDelta;
    }

    public static Result Run(Bracket b, BalanceModel model, int seed, bool hyper = false)
    {
        int pace = hyper ? HyperMode.Pace : 1;
        int durationSeconds = hyper ? HyperMode.RunDurationSeconds : 1800;
        var spec = DifficultyCatalog.Get(QuestDifficulty.Standard, hyper);
        double xpMult = hyper ? HyperMode.XpMultiplier : 1.0;
        double goldMult = hyper ? HyperMode.GoldMultiplier : 1.0;
        double bossHpMult = hyper ? HyperMode.BossHpMultiplier : 1.0;
        double mobHpMult = hyper ? HyperMode.MobHpMultiplier : 1.0;
        double arrivalMult = hyper ? HyperMode.EnemyCooldownRateMultiplier : 1.0;
        int bossIntervalSec = Encounters.BossIntervalSeconds / pace;
        int timedChestSec = hyper ? HyperMode.TimedChestIntervalSeconds : 90;
        int rareCooldownSec = hyper ? HyperMode.RareTreasureCooldownSeconds : 30;
        float rareChanceMult = hyper ? HyperMode.RareTreasureChanceMultiplier : 1f;
        var random = new RunRandom(seed);
        var drafts = new RunRandom(seed ^ 0x412342);
        var shops = new RunRandom(seed ^ 0x543462);
        var emptyUnlocks = new HashSet<string>(StringComparer.Ordinal);
        var p = new Progression(drafts, b.Profile)
        {
            IsUpgradeUnlocked = id => UnlockCatalog.IsUpgradeUnlocked(id, emptyUnlocks, b.EnforceUnlocks)
        };
        int metaRank = b.Profile.Rank(MetaIds.Might);
        var bridge = new Bridge(b.Rupies, b.Msp);
        var runes = new RuneLoadout
        {
            IsRuneUnlocked = id => UnlockCatalog.IsRuneUnlocked(id, emptyUnlocks, b.EnforceUnlocks)
        };
        var masteries = new SkillMasteryLoadout();
        bool rolanUnlocked = UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterRolan, emptyUnlocks, b.EnforceUnlocks);
        bool historiathUnlocked = UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterHistoriath, emptyUnlocks, b.EnforceUnlocks);
        RolanState? rolan = model.EnableRolan && rolanUnlocked ? new RolanState() : null;
        if (rolan is not null) p.Rolan = rolan;
        var rolanRng = new RunRandom(seed ^ 0x61B4A219);
        int rolanMisses = 0;
        int exSpent = 0, exAttempts = 0, exSuccesses = 0, exRefusals = 0;
        int spellSpent = 0, spellAttempts = 0, spellSuccesses = 0, spellRefusals = 0;
        int substatSpent = 0, substatAttempts = 0, substatSuccesses = 0, substatRefusals = 0;
        int visits = 0, visitsWithSpend = 0, visitsWithRefusal = 0, maxVisitSpent = 0;
        var members = new PartyMemberInfo[b.Party];
        var events = new CombatEvent[128];
        var mods = new PartyMemberRuntimeMods[4];
        var guardReady = new int[4];
        var cooldowns = new double[Progression.SpellCount];
        var summaries = new double[30][];
        var damage = new double[4];
        var milestones = new double?[5];
        double attack = 20500 * (.72 + Unit(random) * .56);
        double hp = 63000 * (.76 + Unit(random) * .48);
        double baseCrit = 66 + Unit(random) * 34;
        double baseCritDmg = 45 + Unit(random) * 45;
        double enemyHp = (.7 + Unit(random) * .6) * model.TemplateHpMultiplier;
        double enemyAtk = .75 + Unit(random) * .5;
        double xp = 0, gold = 0, mobWork = 0, bossDamage = 0, bossHealth = 0, windowHorde = 0;
        double playerHealth = 1, nativeHits = 0, nativeCapped = 0, spellHits = 0, spellCapped = 0;
        int kills = 0, downs = 0, rareReady = 0, sample = 0, bossSlot = 1, bossFightStartSec = 0, bossesAliveSum = 0, maxBossesAlive = 0;
        var bossKillDurations = new List<double>();
        var bosses = new Queue<(double Hp, int Slot)>();

        for (int slot = 0; slot < b.Party; slot++)
        {
            uint hero = slot == 0 ? b.Style switch { 1 => 0x10800, 2 => 0x11700, _ => 0x10000 } : HeroIds[shops.Next(HeroIds.Length)];
            members[slot] = new(slot, "Sim", Vector3.Zero, (int)attack, (long)hp, (long)hp, true, hero);
        }

        for (int sec = 1; sec <= durationSeconds; sec++)
        {
            int tick = sec * RunDirector.TicksPerSecond;
            int scheduleSec = sec * pace;
            p.CurrentTick = tick;
            p.ActivePartyCount = b.Party;
            bridge.Second = sec;
            var stats = p.ComputePartyStats();
            double cap = model.UsesLiveDamageCap ? p.DamageCapScale : model.CandidateDamageCap(p, metaRank);
            int currentSlot = Math.Clamp(sec / bossIntervalSec, 1, Encounters.BossSlotCount);
            int bossLevel = 250 + (int)Math.Round((currentSlot - 1) * 150d / (Encounters.BossSlotCount - 1));
            int mobLevel = Encounters.MobLevel(scheduleSec * RunDirector.TicksPerSecond);
            double mobHp = Math.Min(100_000_000_000d, 80_000 * enemyHp * Math.Clamp(model.HpScale(scheduleSec, b.Party, false), .1, 15_000) * mobHpMult * (1 + (mobLevel - 200) * .015));
            double currentBossHp = Math.Min(100_000_000_000d, 3_500_000 * enemyHp * Math.Clamp(model.HpScale(scheduleSec, b.Party, true), .1, 15_000) * bossHpMult * (1 + (bossLevel - 200) * .015));
            if (sec % bossIntervalSec == 0 && sec <= bossIntervalSec * Encounters.BossSlotCount)
            {
                bool duo = random.Next(19) == 0;
                double duoHp = Math.Min(100_000_000_000d, 3_500_000 * enemyHp * Math.Clamp(model.HpScale(scheduleSec, b.Party, true, true), .1, 15_000) * bossHpMult * (1 + (bossLevel - 200) * .015));
                bosses.Enqueue(((duo ? duoHp : currentBossHp), currentSlot));
                if (duo) bosses.Enqueue((duoHp, currentSlot));
            }
            if (bossHealth <= 0 && bosses.TryDequeue(out var boss))
            {
                (bossHealth, bossSlot) = boss;
                bossFightStartSec = sec;
            }
            int aliveBosses = bosses.Count + (bossHealth > 0 ? 1 : 0);
            bossesAliveSum += aliveBosses;
            maxBossesAlive = Math.Max(maxBossesAlive, aliveBosses);
            bridge.Frame = new(true, true, true, false, Vector3.Zero, (int)attack, b.Party,
                Build: new((int)attack, (float)baseCrit, (float)baseCritDmg, 25, 25, 35, 10, .24f),
                PartyMembers: members, NativeRupies: bridge.GetNativeRupies(), HasNativeRupies: true,
                NativeMsp: bridge.GetNativeMsp(), HasNativeMsp: true);

            int quota = b.Party >= 3 && model.Name == "Shop2" ? 2 : RuneCatalog.VisitPurchaseLimitForParty(b.Party);
            bool runeVisit = hyper
                ? sec % spec.SierokarteIntervalSeconds == 0 && sec + 10 < durationSeconds
                : sec % 120 == 0 && sec <= 1680;
            if (runeVisit)
            {
                runes.RollVisitShelf(shops, b.Party);
                for (int purchase = 0; purchase < quota; purchase++)
                    for (int attempt = 0; attempt < 12; attempt++)
                        if (runes.TryPurchaseOffer(shops.Next(b.Party), shops.Next(RuneCatalog.OffersPerVisit), bridge, out _, out _)) break;
            }
            if (historiathUnlocked && sec >= spec.HistoriathFirstSeconds &&
                (sec - spec.HistoriathFirstSeconds) % spec.HistoriathIntervalSeconds == 0 &&
                !(rolan is not null && sec == spec.RolanAnchorElapsedSeconds) &&
                (!hyper || sec + 10 < durationSeconds))
            {
                masteries.BeginVisit(b.Party);
                for (int purchase = 0; purchase < SkillMasteryCatalog.VisitPurchaseLimitForParty(b.Party); purchase++)
                    for (int attempt = 0; attempt < 12; attempt++)
                        if (masteries.TryPurchaseStyle(shops.Next(b.Party), shops.Next(3), bridge.Frame, bridge, out _, out _)) break;
            }
            if (rolan is not null)
            {
                bool isAnchor = sec == spec.RolanAnchorElapsedSeconds;
                bool isCadence = sec >= spec.RolanCadenceStartElapsedSeconds &&
                    (sec - spec.RolanCadenceStartElapsedSeconds) % spec.RolanCadenceIntervalSeconds == 0 && (!hyper || sec + 10 < durationSeconds);
                if (isAnchor || isCadence)
                {
                    bool spawn = isAnchor || rolanMisses >= RolanCatalog.PityMissLimit ||
                        rolanRng.Next(1000) < (int)Math.Round(Math.Clamp(0.60f + 0.15f * Math.Max(0f, p.Luck - 1f), 0.60f, 0.80f) * 1000f);
                    if (spawn)
                    {
                        rolanMisses = 0;
                        rolan.BeginVisit(p, isAnchor, spec.RolanMaxExPerVisit, spec.RolanMaxRollsPerVisit);
                        int visitSpentBefore = bridge.VouchersSpent;
                        int visitRefusalsBefore = bridge.VoucherSpendRefusals;
                        bool phase2 = DifficultyCatalog.IsRolanPhase2Unlocked(spec, tick, durationSeconds);
                        // Claim goodwill if no maxed passives on 15:00 anchor
                        if (rolan.GoodwillAvailable)
                        {
                            for (int pi = 0; pi < Progression.PassiveCount; pi++)
                            {
                                var pid = (UpgradeId)(Progression.SpellCount + pi);
                                if (p.Rank(pid) > 0 && p.Rank(pid) < Progression.MaxRank(pid))
                                {
                                    rolan.TryClaimGoodwillRank(pi, p, out _, out _);
                                    break;
                                }
                            }
                        }
                        // Promote up to 2 maxed passives to EX
                        for (int pi = 0; pi < Progression.PassiveCount && rolan.VisitExUsed < RolanCatalog.MaxExPromotionsPerVisit; pi++)
                        {
                            var pid = (UpgradeId)(Progression.SpellCount + pi);
                            if (p.Rank(pid) >= Progression.MaxRank(pid) && !rolan.IsExIndex(pi))
                            {
                                int spentBefore = bridge.VouchersSpent, attemptsBefore = bridge.VoucherSpendAttempts, refusalsBefore = bridge.VoucherSpendRefusals;
                                rolan.TryPromoteEx(pi, p, bridge, ExchangeCatalog.TransmarvelVoucherFallbackId, out _, out _);
                                RecordVoucherDelta(bridge, spentBefore, attemptsBefore, refusalsBefore, ref exSpent, ref exAttempts, ref exSuccesses, ref exRefusals);
                            }
                        }
                        // In Phase 2, roll spell modifiers for evolved spells first, then substats on owned passives
                        if (phase2)
                        {
                            for (int si = 0; si < Progression.SpellCount && rolan.VisitRollsUsed < RolanCatalog.MaxRollsPerVisit; si++)
                            {
                                var sid = (UpgradeId)si;
                                if (p.Evolved(sid) && rolan.GetSpellMod(sid) is null)
                                {
                                    int spentBefore = bridge.VouchersSpent, attemptsBefore = bridge.VoucherSpendAttempts, refusalsBefore = bridge.VoucherSpendRefusals;
                                    bool rolled = rolan.TryRollSpellMod(si, true, p, bridge, ExchangeCatalog.TransmarvelVoucherFallbackId, rolanRng, out _, out _);
                                    RecordVoucherDelta(bridge, spentBefore, attemptsBefore, refusalsBefore, ref spellSpent, ref spellAttempts, ref spellSuccesses, ref spellRefusals);
                                    if (rolled) rolan.TryResolveSpellModRoll(true, out _, out _);
                                }
                            }
                            for (int pi = 0; pi < Progression.PassiveCount && rolan.VisitRollsUsed < RolanCatalog.MaxRollsPerVisit; pi++)
                            {
                                var pid = (UpgradeId)(Progression.SpellCount + pi);
                                if (p.Rank(pid) > 0 && rolan.GetSubstats(pi)[0].Value <= 0f)
                                {
                                    int spentBefore = bridge.VouchersSpent, attemptsBefore = bridge.VoucherSpendAttempts, refusalsBefore = bridge.VoucherSpendRefusals;
                                    bool rolled = rolan.TryRollSubstats(pi, true, p, bridge, ExchangeCatalog.TransmarvelVoucherFallbackId, rolanRng, out _, out _);
                                    RecordVoucherDelta(bridge, spentBefore, attemptsBefore, refusalsBefore, ref substatSpent, ref substatAttempts, ref substatSuccesses, ref substatRefusals);
                                    if (rolled) rolan.TryResolveSubstatRoll(true, out _, out _);
                                }
                            }
                        }
                        int visitSpent = bridge.VouchersSpent - visitSpentBefore;
                        visits++;
                        if (visitSpent > 0) visitsWithSpend++;
                        if (bridge.VoucherSpendRefusals > visitRefusalsBefore) visitsWithRefusal++;
                        if (visitSpent > maxVisitSpent) maxVisitSpent = visitSpent;
                        rolan.EndVisit();
                    }
                    else
                    {
                        rolanMisses++;
                    }
                }
            }

            Array.Fill(mods, new PartyMemberRuntimeMods(DefCapCeiling: DefenseScaling.BaselineCeiling));
            runes.PopulateMemberMods(mods);
            masteries.PopulateMemberMods(bridge.Frame, mods, tick);
            rolan?.PopulateMemberMods(mods, p, (long)gold, tick);
            double rawDef = 23 + stats.ArmorBonus + mods[0].DefBonus;
            double ceiling = Math.Clamp(mods[0].DefCapCeiling, DefenseScaling.BaselineCeiling, 68f);
            if (model.Defense > 0)
            {
                ceiling = 78 + Math.Clamp((ceiling - 65) / 5, 0, 4);
                rawDef = rawDef > 63 ? 63 + (ceiling - 63) * (1 - Math.Exp(-(rawDef - 63) / (ceiling - 63))) : rawDef;
            }
            rawDef = DefenseScaling.EffectiveDefensePercent((float)rawDef, (float)ceiling);
            double ehp = hp * (1 + stats.MaxHpBonus + model.BaseHealthBonus) / ((1 - Math.Min(ceiling, rawDef) / 100) * (1 - Math.Clamp(mods[0].IncomingDamageReductionFraction, 0, .45)));
            double burst = Math.Min(120_000_000, 1750 * enemyAtk * model.EnemyAttack(bossLevel, true)) * 2.4;
            double mobBurst = Math.Min(120_000_000, 1750 * enemyAtk * model.EnemyAttack(mobLevel, false)) * 1.25;
            double arrival = (bossHealth > 0 ? BossHitArrival : MobHitArrival) * arrivalMult;
            double incoming = (bossHealth > 0 ? burst : mobBurst) * spec.EnemyDamageMultiplier;
            double landed = 0;
            double native = 0;
            int count = 0;
            for (int slot = 0; slot < b.Party; slot++)
            {
                int style = slot == 0 ? b.Style : slot % 3;
                var mod = mods[slot];
                double uptime = (slot == 0 ? .84 : .65 + .10 * Unit(random)) * (playerHealth <= 0 ? .12 : 1);
                float rate = Math.Clamp((float)baseCrit + stats.CritRateBonus + mod.CritRateBonus, 0, 1000);
                double cdr = Math.Clamp(stats.AbilityCooldownReductionBonus + mod.SkillCdrBonus, 0, 85);
                double sba = Math.Clamp(stats.SbaGainBonus + mod.SbaGainBonus, 0, 450);
                for (int type = 0; type < Flags.Length; type++)
                {
                    double cadence = Rates[style][type] * uptime * (type == 3 ? 1 / (1 - .01 * cdr) : type == 5 ? 1 + .01 * sba : 1);
                    int hits = (int)cadence + (Unit(random) < cadence % 1 ? 1 : 0);
                    for (int hit = 0; hit < hits; hit++)
                    {
                        bool crit = Unit(random) * 100 < rate;
                        double ceilingBonus = type switch
                        {
                            3 => stats.SkillCapBonus + mod.SkillCapBonus,
                            5 => stats.SbaDamageBonus + mod.SbaCapBonus,
                            0 or 1 or 2 or 4 => mod.NormalCapBonus,
                            _ => 0
                        };
                        double limit = HitCaps[type] * (cap + .01 * ceilingBonus);
                        double raw = HitCaps[type] * NativeRawToCap * (attack / 20500) * p.Might *
                            (Motion[style][type] / Motion[0][type]) * (.8 + .4 * Unit(random));
                        double critDamage = .01 * (baseCritDmg + stats.CritDamageBonus + mod.CritDamageBonus);
                        double typeBonus = type switch
                        {
                            3 => stats.SkillDamageBonus + mod.SkillPostCapBonusPercent,
                            5 => stats.SbaDamageBonus + mod.SbaPostCapBonusPercent,
                            6 => stats.SummonDamageBonus + mod.SummonDamageBonusPercent,
                            _ => stats.NormalAttackDamageBonus + mod.NormalPostCapBonusPercent
                        };
                        double post = type == 6
                            ? CritOverflow.ComputeSummonPostCapMultiplier(1, (float)typeBonus)
                            : CritOverflow.ComputeNativePostCapMultiplier(1, crit ? (byte)1 : (byte)0, rate / 100,
                                (int)Math.Min(raw, limit), attackTypeFlags: Flags[type],
                                sbaDamageBonusPercent: (float)typeBonus, critDamageFraction: (float)critDamage,
                                skillDamageBonusPercent: (float)typeBonus, normalDamageBonusPercent: (float)typeBonus,
                                chargedDamageBonusPercent: mod.ChargedPostCapBonusPercent,
                                finisherDamageBonusPercent: mod.FinisherPostCapBonusPercent, linkDamageBonusPercent: mod.LinkPostCapBonusPercent);
                        if (model.AdditivePostCap && crit && type != 6)
                        {
                            double overflow = CritOverflow.PostCapMultiplier(rate) - 1;
                            post = post / ((1 + critDamage) * (1 + overflow)) + critDamage + overflow;
                        }
                        int dealt = (int)Math.Min(int.MaxValue, Math.Min(raw, limit) * post);
                        native += dealt;
                        nativeHits++;
                        if (raw >= limit) nativeCapped++;
                        if (type != 6 && count < events.Length)
                        {
                            var kind = type == 3 ? CombatEventKind.SkillHit : type == 5 ? CombatEventKind.SbaHit : crit ? CombatEventKind.CritHit : CombatEventKind.Hit;
                            events[count++] = new(slot, kind, Vector3.Zero, Bridge.Targets[0].Position, dealt, crit, Flags[type]);
                        }
                    }
                }
                if (Unit(random) < arrival && count < events.Length)
                {
                    double cut = 1;
                    if (tick >= guardReady[slot] && Unit(random) * 100 < mod.BulwarkChancePercent)
                    {
                        cut -= model.Defense > 0 ? Math.Min(.25, mod.BulwarkReductionFraction) : mod.BulwarkReductionFraction;
                        guardReady[slot] = tick + mod.BulwarkCooldownTicks;
                        bridge.Guard(slot);
                    }
                    if (slot == 0) landed = incoming * (.32 + Unit(random) * .68) * cut / ehp;
                    events[count++] = new(slot, CombatEventKind.Damaged, Vector3.Zero, Bridge.Targets[0].Position, (int)incoming);
                }
            }

            var build = bridge.Frame.Build with
            {
                CritRate = Math.Clamp((float)baseCrit + stats.CritRateBonus + mods[0].CritRateBonus, 0, 1000),
                CritDamage = (float)baseCritDmg + stats.CritDamageBonus + mods[0].CritDamageBonus
            };
            bridge.Frame = bridge.Frame with { Build = build };
            bridge.BossDamage = bridge.HordeDamage = bridge.Healing = 0;
            runes.ProcessCombatEvents(bridge, bridge.Frame, p, Bridge.Targets, [], events.AsSpan(0, count), tick, Quiet);
            double procNormalization = model.Overflow > 0 ? b.Style switch { 1 => .72, 2 => 1.15, _ => 1 } : 1;
            double runeWeight = model.Overflow > 0 && bridge.HordeDamage + bridge.BossDamage > 0 ? RuneMixWeight(runes, b.Party) : 1;
            double runeDmg = bridge.BossDamage * model.RuneScale / .8 * procNormalization * runeWeight;
            double runeHorde = bridge.HordeDamage * model.RuneScale / .8 * procNormalization * runeWeight;
            bridge.BossDamage = bridge.HordeDamage = 0;
            masteries.ProcessCombatEvents(bridge, bridge.Frame, p, Bridge.Targets, [], events.AsSpan(0, count), tick);
            double masteryDmg = bridge.BossDamage * model.MasteryScale / .5 * procNormalization;
            double masteryHorde = bridge.HordeDamage * model.MasteryScale / .5 * procNormalization;
            if (rolan is not null)
            {
                rolan.StepTick(bridge, bridge.Frame, p, Bridge.Targets, [], events.AsSpan(0, count), bossHealth > 0 ? 1 : 0, tick, 1.0);
                if (landed > 0)
                {
                    long curHpEst = (long)Math.Max(1.0, hp * (1 + stats.MaxHpBonus) * Math.Max(0.01, playerHealth));
                    int hitRaw = (int)Math.Clamp(Math.Round(landed * hp * (1 + stats.MaxHpBonus)), 1, int.MaxValue);
                    int afterShield = rolan.ApplyManagedIncomingHit(0, hitRaw, curHpEst, tick, out _, out bool sw);
                    if (sw) playerHealth = 0.35;
                    landed = afterShield / Math.Max(1.0, hp * (1 + stats.MaxHpBonus));
                }
            }

            double spell = 0, spellHorde = 0;
            for (int i = 0; i < cooldowns.Length; i++)
            {
                var id = (UpgradeId)i;
                int rank = p.Rank(id);
                if (rank == 0 || cooldowns[i] > sec) continue;
                bool evo = p.Evolved(id);
                var s = SpellScheduler.PreviewMetrics(id, rank, evo, p);
                cooldowns[i] = sec + s.CooldownSeconds * model.SpellCooldown;
                var raw = attack * s.AttackMultiplier * (1 + (build.SkillDamageBonus + build.OvermasteryBonus) / 100d);
                var limit = s.DamageCap * cap / p.DamageCapScale * (1 + (build.SkillCapBonus + build.NormalCapBonus * .5) / 100d);
                double crit = build.CritRate + Math.Max(0, p.Luck - 1) * 5;
                double post = Unit(random) * 100 < crit ? 1.20 + build.CritDamage / 100 : 1;
                post *= CritOverflow.PostCapMultiplier((float)crit);
                if (Unit(random) < .24) post *= 1.2;
                double echoes = Math.Clamp(p.MulticastChance + (model.Echo - .12) * p.Rank(UpgradeId.SpellEcho), 0, 1);
                int casts = Unit(random) < echoes ? 2 : 1;
                spellHits += casts;
                if (raw >= limit) spellCapped += casts;
                double hit = Math.Min(raw, limit) * post * casts;
                int rawCenters = SpellMath.RawCenters(id, rank, p.BonusAmount, evo);
                int centers = id is UpgradeId.GatekeeperSpin or UpgradeId.ProtoBahamut or UpgradeId.ResonanceRing ? 1 : s.TargetCount;
                hit *= 1 + model.Overflow * Math.Max(0, rawCenters - centers);
                double strikes = SpellMath.Pulses(id, evo);
                if (id == UpgradeId.GatekeeperSpin)
                {
                    strikes = s.TargetCount;
                    for (int slash = 0; slash < s.TargetCount; slash++) bridge.AddGatekeeperExposure(Bridge.Targets[0].Key);
                }
                if (rolan is not null && evo && rolan.GetSpellMod(id) is { Kind: not RolanSpellModKind.None } sm)
                {
                    float coeff = RolanCatalog.CastProcCoeff(id);
                    if (sm.Kind == RolanSpellModKind.AegisWeave)
                        rolan.GrantShieldFraction(0, (sm.PrimaryValue / 100f) * coeff * casts, tick);
                    else if (sm.Kind == RolanSpellModKind.SiphonPulse)
                        bridge.HealPartyMember(0, (sm.PrimaryValue / 100f) * coeff);
                    else if (sm.Kind == RolanSpellModKind.RendingMark)
                        bridge.AddEnemyVulnerability(Bridge.Targets[0].Key, 100 + i, (int)MathF.Round(sm.PrimaryValue), 6, 6.0f, 0.6f);
                    else if (sm.Kind == RolanSpellModKind.BossBreaker)
                        hit *= 1.0 + sm.PrimaryValue / 100.0;
                    else if (sm.Kind == RolanSpellModKind.ExecutionersEdge && bossHealth > 0 && bossHealth <= currentBossHp * 0.40)
                        hit *= 1.0 + sm.PrimaryValue / 100.0;
                }
                if (id == UpgradeId.AbyssalChain)
                    for (int hop = 1; hop <= 8 && Unit(random) < SpellScheduler.ChainHopChance(evo, rank, p.BonusAmount, hop); hop++)
                        spellHorde += hit * (1 + hop * (evo ? .30 : .20));
                double normalized = model.SpellFloor * (model.Overflow == 0 ? 1 : id switch
                {
                    UpgradeId.GatekeeperSpin or UpgradeId.WorldSphere or UpgradeId.PhantomFlurry => .82,
                    UpgradeId.Whirlwind or UpgradeId.SwordBarrage or UpgradeId.EarthShatter => 1.30,
                    _ => 1
                });
                spell += hit * strikes * normalized * (id == UpgradeId.FlamePillar ? 1 + (centers - 1) * .18 : 1);
                spellHorde += hit * strikes * normalized * centers * Math.Clamp(s.RadiusMeters / 3.8, 1, 4);
            }

            double exposed = EnemyVulnerabilityBucket.ScaleDamageByPercent(10000, bridge.VulnerabilityPercent) / 10000d;
            double single = (native + spell + runeDmg + masteryDmg) * exposed;
            single *= 1 - model.MetaBossCompression * metaRank / 10;
            double horde = native * 1.55 + spellHorde + runeHorde + masteryHorde;
            damage[0] += native;
            damage[1] += spell;
            damage[2] += runeDmg;
            damage[3] += masteryDmg;
            bossDamage += single;
            windowHorde += horde;
            bool bossActive = bossHealth > 0;
            if (bossActive)
            {
                bossHealth -= single * .65;
                if (bossHealth <= 0)
                {
                    kills++;
                    bossKillDurations.Add(sec - bossFightStartSec);
                    xp += (30 + 6 * bossSlot) * xpMult;
                    gold += p.GoldReward(4 + 2 * bossSlot) + Chest(p, 18 + 4 * bossSlot);
                }
            }
            // Limit sustained kill credit to the rate at which the modeled pack is replenished.
            mobWork += Math.Min(3.3, horde / mobHp * (bossActive ? .35 : .87));
            int deaths = (int)mobWork;
            mobWork -= deaths;
            xp += deaths * Math.Max(2, (8 + scheduleSec / 75) / 2) * Math.Clamp(.57 + p.PickupRadius * .046, 0, 1) * xpMult;
            gold += p.GoldReward(deaths);
            float perMobRareChance = Math.Clamp(35 * p.Luck, 35, 150) * rareChanceMult;
            if (hyper) perMobRareChance = Math.Min(HyperMode.RareTreasureMaxThresholdPer10000, perMobRareChance);
            if (deaths > 0 && sec >= rareReady && random.Next(10000) < deaths * perMobRareChance)
            {
                gold += Chest(p, 18 + 3 * (scheduleSec / 90));
                rareReady = sec + rareCooldownSec;
            }
            if (sec % timedChestSec == 0) gold += Chest(p, 23 + 4 * (scheduleSec / 90));
            while (xp >= 1)
            {
                int needed = p.NextLevelExperience - p.Experience;
                double scale = model.XpQuad == 2 ? 1 : Math.Min(25000, 28 + 24 * (p.Level - 1) + p.Level * p.Level * model.XpQuad) / p.NextLevelExperience;
                double remainingEarlyCurve = Math.Clamp((32 - p.Level) / 31d, 0, 1);
                scale *= 1 - model.EarlyXpDiscount * remainingEarlyCurve;
                int grant = Math.Min(needed, (int)(xp / scale));
                if (grant == 0) break;
                p.AddExperience(grant);
                xp -= grant * scale;
                while (p.Offer())
                {
                    if (p.CanReroll && drafts.Next(5) == 0) p.Offer(true);
                    p.Select(drafts.Next(p.Cards.Length));
                    gold += p.LastGoldAward;
                }
            }
            int[] gates = [2, 15, 0, 30, 45];
            for (int i = 0; i < gates.Length; i++)
                if (milestones[i] is null && (i == 2 ? Enumerable.Range(0, cooldowns.Length).Any(j => p.Evolved((UpgradeId)j)) : p.Level >= gates[i]))
                    milestones[i] = sec;

            if (playerHealth <= 0) playerHealth = 1;
            playerHealth = Math.Min(1, playerHealth + stats.RecoveryPerSecond + bridge.Healing + .045) - landed;
            if (playerHealth <= 0) downs++;
            if (sec % 60 == 0)
            {
                if (sample < summaries.Length)
                {
                    double sum = Math.Max(1, damage.Sum());
                    summaries[sample++] =
                    [
                        mobHp * 60 / Math.Max(1, windowHorde), currentBossHp * 60 / Math.Max(1, bossDamage),
                        ehp, burst, ehp / burst, ehp / burst / BossHitArrival, p.Level, GoldPayout(gold, model),
                        100 * damage[0] / sum, 100 * damage[1] / sum, 100 * damage[2] / sum, 100 * damage[3] / sum,
                        100 * nativeCapped / Math.Max(1, nativeHits), 100 * spellCapped / Math.Max(1, spellHits),
                        Math.Min(rawDef, ceiling), 100 * (1 - p.Cooldown), cap
                    ];
                }
                Array.Clear(damage);
                bossDamage = windowHorde = nativeHits = nativeCapped = spellHits = spellCapped = 0;
            }
        }
        var vouchers = new VoucherTotals(
            Initial: bridge.InitialVouchers,
            Remaining: bridge.VouchersRemaining,
            TotalSpent: bridge.VouchersSpent,
            TotalAttempts: bridge.VoucherSpendAttempts,
            TotalSuccesses: bridge.VoucherSpendAttempts - bridge.VoucherSpendRefusals,
            TotalRefusals: bridge.VoucherSpendRefusals,
            ExSpent: exSpent, ExAttempts: exAttempts, ExSuccesses: exSuccesses, ExRefusals: exRefusals,
            SpellModSpent: spellSpent, SpellModAttempts: spellAttempts, SpellModSuccesses: spellSuccesses, SpellModRefusals: spellRefusals,
            SubstatSpent: substatSpent, SubstatAttempts: substatAttempts, SubstatSuccesses: substatSuccesses, SubstatRefusals: substatRefusals,
            Visits: visits, VisitsWithSpend: visitsWithSpend, VisitsWithRefusal: visitsWithRefusal, MaxVisitSpent: maxVisitSpent);
        double medianBossKill = bossKillDurations.Count == 0 ? 0 : bossKillDurations.Order().ElementAt(bossKillDurations.Count / 2);
        return new(summaries, milestones, p.Level, GoldPayout(gold * goldMult, model), b.Rupies - bridge.GetNativeRupies(), b.Msp - bridge.GetNativeMsp(), kills, downs, vouchers,
            medianBossKill, maxBossesAlive, bossesAliveSum / (double)durationSeconds);
    }

    // The bridge receives aggregate damage without a source ID. Estimate the mix
    // from observed proc counts weighted by each current rune's attack factor.
    private static double RuneMixWeight(RuneLoadout runes, int party)
    {
        double total = 0, normalized = 0;
        foreach (var def in RuneCatalog.All)
        {
            if (def.Id == RuneId.AdamantBulwark) continue;
            double factor = def.Id switch
            {
                RuneId.AstralOverdrive or RuneId.TempestSurge => .80,
                RuneId.ExplosiveCounter or RuneId.ReapersHarvest => 1.25,
                _ => 1
            };
            for (int slot = 0; slot < party; slot++)
            {
                int procs = runes.GetProcCount(slot, def.Id);
                if (procs == 0) continue;
                double weight = procs * RuneCatalog.AtkMultAt(def, runes.GetStars(slot, def.Id))
                    * (def.Id == RuneId.TempestSurge ? 6 : 1);
                total += weight;
                normalized += weight * factor;
            }
        }
        return total > 0 ? normalized / total : 1;
    }

    private static double GoldPayout(double gold, BalanceModel model)
    {
        double payout = gold * model.Gold;
        if (model.Overflow == 0 || payout <= 10_000) return payout;
        return 10_000 + 2_500 * Math.Log(1 + (payout - 10_000) / 2_500);
    }

    private static long Chest(Progression p, int gold) => p.GoldReward(gold + p.CollectTreasureBox(gold).BonusGold);

    internal static double Unit(RunRandom random) => random.Next(1_000_000) / 1_000_000d;
}





