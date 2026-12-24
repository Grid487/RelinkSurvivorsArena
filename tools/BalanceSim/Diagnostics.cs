using System.Numerics;
using System.Text;
using ChaosSurvivors;

internal static class Diagnostics
{
    private sealed record Entry(string Group, string Name, int Rank, long Cost, double Single, double Horde,
        double Sustain, double Utility, double Triggers, string Effects);

    public static object Catalog(StringBuilder md)
    {
        var entries = new List<Entry>();
        var p = new Progression(new RunRandom(123), new MetaProfile(0));
        for (int i = 0; i < Progression.SpellCount; i++)
        foreach (var (rank, evo) in Enumerable.Range(1, 5).Select(r => (r, false)).Append((5, true)))
        {
            var id = (UpgradeId)i;
            var m = SpellScheduler.PreviewMetrics(id, rank, evo, p);
            double hit = Math.Min(20500 * m.AttackMultiplier, m.DamageCap) / m.CooldownSeconds * SpellMath.Pulses(id, evo);
            double single = id == UpgradeId.GatekeeperSpin ? hit * m.TargetCount : hit;
            double horde = hit * m.TargetCount * Math.Clamp(m.RadiusMeters / 3.8, 1, 4);
            if (id == UpgradeId.AbyssalChain) horde += hit * m.ChainFirstHopPercent / 100 * 1.2;
            entries.Add(new("Spell", id + (evo ? " evolved" : ""), evo ? 6 : rank, evo ? 6 : rank,
                single, horde, 0, (m.AppliesGlaciate ? 1 : 0) + (m.AppliesFrostbite ? 1 : 0), 60 / m.CooldownSeconds,
                $"cap {m.DamageCap:N0}, ATK ×{m.AttackMultiplier:F2}, radius {m.RadiusMeters:F2}"));
        }
        for (int i = Progression.SpellCount; i < Progression.SpellCount + Progression.PassiveCount; i++)
        {
            var id = (UpgradeId)i;
            for (int rank = 1; rank <= Progression.MaxRank(id); rank++)
            {
                p.SetPassiveSandbox(id, rank);
                entries.Add(ProfileEntry("Passive", id.ToString(), rank, rank, p,
                    string.Join(", ", p.BuildPassiveStatsPreview(id, rank - 1, rank).Select(e => $"{e.Label} {e.Next}"))));
            }
            p.ClearPassivesSandbox();
        }
        foreach (var d in MetaCatalog.All)
        {
            for (int rank = 1; rank <= d.MaxRank; rank++)
            {
                var profile = new MetaProfile(0, new Dictionary<string,int> { [d.Id] = rank });
                entries.Add(ProfileEntry("Legacy", d.Title, rank, Enumerable.Range(0, rank).Sum(d.Price),
                    new Progression(new RunRandom(123), profile), string.Join(", ", d.Effects.Select(e => $"{e.Stat} {e.At(rank)}"))));
            }
        }
        foreach (var rune in RuneCatalog.All)
        for (int rank = 1; rank <= 5; rank++)
            entries.Add(Probe("Rune", rune.Name, rank, Enumerable.Range(1, rank).Sum(RuneCatalog.PriceForStar),
                0x10000, rune, SkillMasteryStyle.Insight, rune.TriggerLabel));
        foreach (var hero in SkillMasteryCatalog.Heroes)
        foreach (SkillMasteryStyle style in Enum.GetValues<SkillMasteryStyle>())
        for (int rank = 1; rank <= 3; rank++)
        {
            var def = hero.GetStyle(style);
            entries.Add(Probe("Mastery", $"{hero.Name} / {def.Name}", rank, Enumerable.Range(1, rank).Sum(SkillMasteryCatalog.PriceForRank),
                hero.PrimaryObjectId, null, style, $"{def.TriggerLabel} · {def.Tier1Desc} · {def.Tier2Desc} · {def.Tier3Desc}"));
        }

        var rows = entries.Select(e =>
        {
            var prior = entries.FirstOrDefault(p => p.Group == e.Group && p.Name == e.Name && p.Rank == e.Rank - 1);
            if (e.Group == "Spell" && e.Rank == 6) prior = entries.First(p => p.Group == e.Group && p.Name + " evolved" == e.Name && p.Rank == 5);
            var peers = entries.Where(p => p.Group == e.Group && p.Rank == e.Rank).ToArray();
            var dominant = peers.Where(p => p.Cost <= e.Cost && p.Single >= e.Single && p.Horde >= e.Horde &&
                p.Sustain >= e.Sustain && p.Utility >= e.Utility &&
                (p.Cost < e.Cost || p.Single > e.Single || p.Horde > e.Horde || p.Sustain > e.Sustain || p.Utility > e.Utility))
                .Select(p => p.Name).ToArray();
            double marginal = e.Single - (prior?.Single ?? 0);
            return new
            {
                e.Group, e.Name, e.Rank, e.Cost, e.Single, e.Horde, e.Sustain, e.Utility, e.Triggers, e.Effects,
                MarginalSingle = marginal, PerCurrency = marginal / Math.Max(1, e.Cost - (prior?.Cost ?? 0)),
                StrictlyDominatedByInProbe = dominant.Length == 0 ? null : dominant,
                RoiOutlier = e.Single / Math.Max(1, e.Cost) > 2 * peers.Select(p => p.Single / Math.Max(1, p.Cost)).Order().ElementAt(peers.Length / 2) && e.Single > 0,
                HitRateOutlier = e.Triggers > 2 * peers.Select(p => p.Triggers).Order().ElementAt(peers.Length / 2) && e.Triggers > 0
            };
        }).ToArray();
        md.AppendLine("## C. Catalog cost and dominance probes");
        md.AppendLine();
        md.AppendLine("Standalone rank/tier probes use equal synthetic windows and compare only within a category and rank at equal or lower cumulative cost. DPS is single-target and aggregate horde, sustain and utility are context-dependent proxy scores. Strict dominance here means weakly better on every measured objective and strictly better on at least one. Trigger counts are per minute. A zero can mean the synthetic scenario did not trigger a mechanic. Rune and mastery tests use live managed dispatch against eight fixed target proxies; native status and summon effects are only represented where surfaced by managed modifiers or catalog data.");
        md.AppendLine();
        md.AppendLine("| Group | Upgrade | Rank | Cost | ST DPS | Horde DPS | Sustain | Utility | DPS / next currency | Triggers | Flags |");
        md.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---|");
        foreach (var e in rows)
            md.AppendLine($"| {e.Group} | {e.Name} | {e.Rank} | {e.Cost} | {e.Single:F0} | {e.Horde:F0} | {e.Sustain:F2} | {e.Utility:F2} | {e.PerCurrency:F3} | {e.Triggers:F1} | {(e.StrictlyDominatedByInProbe is null ? "" : "Dominated by " + string.Join(", ", e.StrictlyDominatedByInProbe))}{(e.RoiOutlier ? " ROI" : "")}{(e.HitRateOutlier ? " hit rate" : "")} |");
        md.AppendLine();
        return rows;
    }

    private static Entry ProfileEntry(string group, string name, int rank, long cost, Progression p, string effects)
    {
        var baseline = new Progression(new RunRandom(123), new MetaProfile(0));
        var current = ProfileDamage(p);
        var initial = ProfileDamage(baseline);
        var stats = p.ComputePartyStats();
        double sustain = (1 + stats.MaxHpBonus) / (1 - Math.Min(65, 23 + stats.ArmorBonus) / 100)
            + stats.RecoveryPerSecond * 10;
        return new(group, name, rank, cost, current.Single - initial.Single, current.Horde - initial.Horde,
            sustain - 1 / .77, p.Luck - baseline.Luck + (p.PickupRadius - baseline.PickupRadius) / 3.5,
            0, effects);
    }

    private static (double Single, double Horde) ProfileDamage(Progression p)
    {
        var s = p.ComputePartyStats();
        double normalCap = Simulation.HitCaps[0];
        double skillCap = Simulation.HitCaps[3];
        double normal = 1.7 * Math.Min(normalCap * Simulation.NativeRawToCap * p.Might, normalCap * p.DamageCapScale)
            * (1 + s.NormalAttackDamageBonus / 100d);
        double skill = .27 * Math.Min(skillCap * Simulation.NativeRawToCap * p.Might,
            skillCap * (p.DamageCapScale + s.SkillCapBonus / 100d)) * (1 + s.SkillDamageBonus / 100d) / p.Cooldown;
        double summonCap = Simulation.HitCaps[6];
        double summon = .018 * Math.Min(summonCap * Simulation.NativeRawToCap * p.Might, summonCap * p.DamageCapScale)
            * (1 + s.SummonDamageBonus / 100d);
        double sbaCap = Simulation.HitCaps[5];
        double sba = .011 * Math.Min(sbaCap * Simulation.NativeRawToCap * p.Might,
            sbaCap * (p.DamageCapScale + s.SbaDamageBonus / 100d)) *
            (1 + s.SbaDamageBonus / 100d) * (1 + s.SbaGainBonus / 100d);
        double single = (normal + skill + sba) * SpellMath.PostCrit(80 + s.CritRateBonus, 65 + s.CritDamageBonus) + summon;
        double horde = single * 1.55;
        UpgradeId[] spells = [UpgradeId.Lapide, UpgradeId.FlamePillar, UpgradeId.Whirlwind];
        foreach (var id in spells)
        {
            const int rank = 2;
            var spell = SpellScheduler.PreviewMetrics(id, rank, false, p);
            double dps = Math.Min(20500 * spell.AttackMultiplier * 1.35, spell.DamageCap * 1.425)
                / spell.CooldownSeconds * (1 + p.MulticastChance)
                * SpellMath.PostCrit(80 + s.CritRateBonus + 5 * (p.Luck - 1), 65 + s.CritDamageBonus);
            single += dps * (id == UpgradeId.FlamePillar ? 1 + .18 * (spell.TargetCount - 1) : 1);
            horde += dps * spell.TargetCount * spell.RadiusMeters / 3.8;
        }
        return (single, horde);
    }

    private static Entry Probe(string group, string name, int rank, long cost, uint hero, RuneDefinition? rune,
        SkillMasteryStyle style, string effects)
    {
        var bridge = new Bridge(0, 0);
        var progression = new Progression(new RunRandom(1234), new MetaProfile(0));
        var runes = new RuneLoadout();
        var masteries = new SkillMasteryLoadout();
        if (rune is null) masteries.SetMasteryRankSandbox(0, style, rank);
        else runes.SetRuneStarsSandbox(0, rune.Id, rank);
        bridge.Frame = new(true, true, true, false, Vector3.Zero, 20500,
            Build: new(20500, 80, 65, 25, 25, 35, 10, .24f),
            PartyMembers: [new(0, "Probe", Vector3.Zero, 20500, 48000, 63000, true, hero)]);
        double single = 0, horde = 0, sustain = 0;
        var mod = new PartyMemberRuntimeMods[4];
        var ev = new CombatEvent[5];
        for (int step = 1; step <= 600; step++)
        {
            int phase = (step - 1) % 100;
            bridge.TargetHealthFraction = phase < 30 ? .30 : 1;
            int movement = step % 60;
            var position = new Vector3(.6f * (movement < 30 ? Math.Min(movement, 10) : 10 - Math.Min(movement - 30, 10)), 0, 0);
            bridge.Frame = bridge.Frame with { PlayerPosition = position };
            bridge.Frame.PartyMembers![0] = bridge.Frame.PartyMembers[0] with
            {
                Position = position,
                HitPoints = phase is >= 35 and < 65 ? 28_350 : 63_000
            };
            int period = step % 10;
            int count = 0;
            if (period is 1 or 4 or 7)
                ev[count++] = new(0, period == 4 ? CombatEventKind.CritHit : CombatEventKind.Hit,
                    position, Bridge.Targets[0].Position, 280000, period == 4);
            if (period is 0 or 2 or 3 or 6 or 9)
            {
                var flags = period switch
                {
                    0 => CritOverflow.HitChargedAttackFlag,
                    2 => CritOverflow.HitRangedAttackFlag,
                    3 => CritOverflow.HitComboFinisherFlag,
                    6 => CritOverflow.HitSkillAttackFlag,
                    _ => CritOverflow.HitLinkAttackFlag
                };
                ev[count++] = new(0, period == 6 ? CombatEventKind.SkillHit : CombatEventKind.CritHit,
                    Vector3.Zero, Bridge.Targets[0].Position, 360000, true, flags);
            }
            if (step % 31 == 0) ev[count++] = new(0, CombatEventKind.Damaged, Vector3.Zero, Bridge.Targets[0].Position, 12000);
            if (step % 113 == 0) ev[count++] = new(0, CombatEventKind.SbaHit, Vector3.Zero, Bridge.Targets[0].Position,
                1200000, true, CritOverflow.HitSbaAttackFlag);
            ReadOnlySpan<DefeatedEnemy> deaths = step % 47 == 0 ? [new(1, 0, Bridge.Targets[1].Position)] : [];
            bridge.BossDamage = bridge.HordeDamage = bridge.Healing = 0;
            runes.ProcessCombatEvents(bridge, bridge.Frame, progression, Bridge.Targets, deaths, ev.AsSpan(0, count), step, _ => { });
            masteries.ProcessCombatEvents(bridge, bridge.Frame, progression, Bridge.Targets, deaths, ev.AsSpan(0, count), step);
            Array.Fill(mod, new PartyMemberRuntimeMods(DefCapCeiling: 65));
            runes.PopulateMemberMods(mod);
            masteries.PopulateMemberMods(bridge.Frame, mod, step);
            var m = mod[0];
            double buff = 150000 * (m.NormalPostCapBonusPercent + m.SkillPostCapBonusPercent +
                m.SbaPostCapBonusPercent + m.ChargedPostCapBonusPercent + m.FinisherPostCapBonusPercent +
                m.LinkPostCapBonusPercent) / 100;
            single += bridge.BossDamage + buff / 10;
            horde += bridge.HordeDamage + buff / 10;
            sustain += bridge.Healing + (m.DefBonus / 100 + m.IncomingDamageReductionFraction +
                m.BulwarkChancePercent / 100 * m.BulwarkReductionFraction) / 10;
        }
        return new(group, name, rank, cost, single / 60, horde / 60, sustain / 60, bridge.Control / 60,
            runes.TotalProcs + masteries.TotalTriggers, effects.Replace("|", "/"));
    }

    public static object Sensitivity(StringBuilder md, Func<int,int> seed)
    {
        (string Name, Func<BalanceModel, BalanceModel> Perturb)[] parameters =
        [
            ("LegacyDamageCapPerRank", m => m with { LegacyCap = 2.4 }),
            ("LegacyDamageCapPerRank removal", m => m with { LegacyCap = 0 }),
            ("InRunMightCapPerRank", m => m with { RunCap = .96 }),
            ("CustomHpScaleMax", m => m with { HpMax = 16 }),
            ("CustomHpExponent", m => m with { HpExponent = 1.32 }),
            ("EnemyAttackScaleMult", m => m with { AttackMult = 1.4 }),
            ("EnemyAttackCubicCoeff", m => m with { AttackCubic = .0000052 }),
            ("PartyHpStepPerMember", m => m with { PartyStep = .264 }),
            ("SpellBaseCooldownScale", m => m with { SpellCooldown = .8 }),
            ("MulticastChancePerRank", m => m with { Echo = .096 }),
            ("RuneDamageScale", m => m with { RuneScale = .64 }),
            ("MasteryDamageOutputScale", m => m with { MasteryScale = .4 }),
            ("BulwarkDefCeilingAndCut", m => m with { Defense = .8 }),
            ("NextLevelXpQuadCoeff", m => m with { XpQuad = 1.6 }),
            ("MaxCenters", m => m with { Centers = 3 })
        ];
        const int blocks = 6;
        var jobs = new List<(int A, int B)> { (-1, -1) };
        jobs.AddRange(Enumerable.Range(0, parameters.Length).Select(i => (i, -1)));
        for (int i = 0; i < parameters.Length; i++)
            for (int j = i + 1; j < parameters.Length; j++) jobs.Add((i, j));
        var output = new double[jobs.Count][][];
        Parallel.For(0, jobs.Count, j =>
        {
            var (a, b) = jobs[j];
            var samples = new double[blocks][];
            for (int k = 0; k < blocks; k++)
            {
                var m = BalanceModel.Suite[0] with { HpMax = k % 2 == 0 ? 20 : 22, AttackMult = k < 3 ? 1.75 : 1.6 };
                if (a >= 0) m = parameters[a].Perturb(m);
                if (b >= 0) m = parameters[b].Perturb(m);
                var fresh = Simulation.Run(Bracket.Suite[0], m, seed(k)).Snapshots[28];
                var max = Simulation.Run(Bracket.Suite[2], m, seed(k)).Snapshots[28];
                var party = Simulation.Run(Bracket.Suite[3], m, seed(k)).Snapshots[28];
                samples[k] = [Math.Log(party[1]), Math.Log(party[5]), Math.Log(fresh[1] / max[1])];
            }
            output[j] = samples;
        });
        var effects = jobs.Skip(1).Select((job, index) =>
        {
            var (a, b) = job;
            var averages = new double[3];
            var abs = new double[3];
            for (int k = 0; k < blocks; k++)
            for (int metric = 0; metric < 3; metric++)
            {
                double delta = b < 0 ? output[index + 1][k][metric] - output[0][k][metric] :
                    output[index + 1][k][metric] - output[a + 1][k][metric] - output[b + 1][k][metric] + output[0][k][metric];
                averages[metric] += delta / blocks;
                abs[metric] += Math.Abs(delta) / blocks;
            }
            return new { First = parameters[a].Name, Second = b < 0 ? null : parameters[b].Name, SignedLogEffect = averages, MeanAbsoluteLogEffect = abs };
        }).ToArray();
        string[] objectives = ["Mid4p boss TTK", "Mid4p player TTL", "FreshSolo / MaxSolo boss TTK"];
        md.AppendLine("## D. Paired sensitivity screen");
        md.AppendLine();
        md.AppendLine("Six paired seed/background blocks with alternate HP and ATK backgrounds. One-factor effects are log ratios. Two-factor effects subtract both one-factor log changes from the joint log change. Rank uses mean absolute log effect across blocks. This screen prioritizes follow-up. The Legacy cap removal row is a full ablation, while the standard Legacy cap row is a 20% reduction.");
        for (int metric = 0; metric < objectives.Length; metric++)
        {
            int k = metric;
            md.AppendLine();
            md.AppendLine($"### {objectives[metric]}");
            md.AppendLine();
            foreach (var e in effects.Where(e => e.Second is null).OrderByDescending(e => e.MeanAbsoluteLogEffect[k])
                         .Concat(effects.Where(e => e.Second is not null).OrderByDescending(e => e.MeanAbsoluteLogEffect[k]).Take(5)))
                md.AppendLine($"- {e.First}{(e.Second is null ? "" : " × " + e.Second)} · {e.MeanAbsoluteLogEffect[k]:F4} absolute, {e.SignedLogEffect[k]:+0.0000;-0.0000;0.0000} signed");
        }
        md.AppendLine();
        return new { Blocks = blocks, Objectives = objectives, Effects = effects };
    }
}


