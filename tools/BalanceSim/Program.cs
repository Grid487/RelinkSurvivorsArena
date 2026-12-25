using System.Globalization;
using System.Text;
using System.Text.Json;
using ChaosSurvivors;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const int count = 500;
var root = new DirectoryInfo(AppContext.BaseDirectory);
while (!File.Exists(Path.Combine(root.FullName, "Contracts.cs"))) root = root.Parent!;
string outDir = Path.Combine(root.FullName, "tools", "BalanceSim", "out");
Directory.CreateDirectory(outDir);
if (args.Contains("--hyper", StringComparer.Ordinal))
{
    var hyperModel = BalanceModel.Suite[0];
    var hm = new StringBuilder();
    hm.AppendLine("# Chaos++ Survivors Hyper mode comparison (M0_Live, 500 shared seeds per bracket)");
    hm.AppendLine();
    hm.AppendLine("Normal = 1,800 s (7 slots at 240 s), Hyper = 900 s at pace 2 (7 slots at 120 s). Per-run values are medians; max bosses alive shows median of per-run peaks / p90 of peaks.");
    hm.AppendLine();
    hm.AppendLine("| Bracket | End level N→H | Boss kills N→H | Boss kill s N→H | Max alive p50 N→H (p90 H) | Mean alive N→H | Downs N→H | Gold N→H | Checks (kills/level/downs) |");
    hm.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---|");
    var hyperSummary = new List<object>();
    foreach (var bracket in Bracket.Suite)
    {
        var n = new Simulation.Result[count];
        var h = new Simulation.Result[count];
        Parallel.For(0, count, i =>
        {
            n[i] = Simulation.Run(bracket, hyperModel, Seed(i));
            h[i] = Simulation.Run(bracket, hyperModel, Seed(i), hyper: true);
        });
        double nLvl = Stats(n.Select(r => (double)r.FinalLevel))[1];
        double hLvl = Stats(h.Select(r => (double)r.FinalLevel))[1];
        double nKills = Stats(n.Select(r => (double)r.BossKills))[1];
        double hKills = Stats(h.Select(r => (double)r.BossKills))[1];
        double nBtk = Stats(n.Select(r => r.MedianBossKillSeconds))[1];
        double hBtk = Stats(h.Select(r => r.MedianBossKillSeconds))[1];
        double nMaxAlive = Stats(n.Select(r => r.MaxBossesAlive))[1];
        var hMaxAliveStats = Stats(h.Select(r => r.MaxBossesAlive));
        double nMeanAlive = Stats(n.Select(r => r.MeanBossesAlive))[1];
        double hMeanAlive = Stats(h.Select(r => r.MeanBossesAlive))[1];
        double nDowns = Stats(n.Select(r => (double)r.Downs))[1];
        double hDowns = Stats(h.Select(r => (double)r.Downs))[1];
        double nGold = Stats(n.Select(r => r.Gold))[1];
        double hGold = Stats(h.Select(r => r.Gold))[1];
        bool killsOk = nKills - hKills <= 1;
        bool levelOk = Math.Abs(hLvl - nLvl) <= 0.10 * nLvl;
        bool downsOk = nDowns > 0 ? hDowns <= 1.5 * nDowns : hDowns <= 1.0;
        string row = $"| {bracket.Name} | {nLvl:F0} → {hLvl:F0} | {nKills:F1} → {hKills:F1} | {nBtk:F1} → {hBtk:F1} | {nMaxAlive:F0} → {hMaxAliveStats[1]:F0} ({hMaxAliveStats[2]:F0}) | {nMeanAlive:F2} → {hMeanAlive:F2} | {nDowns:F0} → {hDowns:F0} | {nGold:F0} → {hGold:F0} | {(killsOk ? "ok" : "FAIL")}/{(levelOk ? "ok" : "FAIL")}/{(downsOk ? "ok" : "FAIL")} |";
        hm.AppendLine(row);
        Console.WriteLine(row);
        hyperSummary.Add(new { Bracket = bracket.Name, nLvl, hLvl, nKills, hKills, nBtk, hBtk, nMaxAlive, hMaxAlive = hMaxAliveStats, nMeanAlive, hMeanAlive, nDowns, hDowns, nGold, hGold, killsOk, levelOk, downsOk });
    }
    File.WriteAllText(Path.Combine(outDir, "hyper_report.md"), hm.ToString());
    File.WriteAllText(Path.Combine(outDir, "hyper_report.json"), JsonSerializer.Serialize(hyperSummary, new JsonSerializerOptions { WriteIndented = true }));
    return;
}
var rows = new List<object>();
var outcomes = new List<object>();
var voucherRows = new List<VoucherReportRow>();
int priceEx = RolanCatalog.ExCostVouchers;
int priceSpell = RolanCatalog.SpellModCostVouchers;
int priceSub0 = RolanCatalog.SubstatRollCost(0);
int priceSub1 = RolanCatalog.SubstatRollCost(1);
int priceSub2 = RolanCatalog.SubstatRollCost(2);
var voucherPrices = new
{
    ExCostVouchers = priceEx,
    SpellModCostVouchers = priceSpell,
    SubstatRollCost0Locks = priceSub0,
    SubstatRollCost1Lock = priceSub1,
    SubstatRollCost2Locks = priceSub2,
    StartingVouchers = Bridge.StartingVouchers
};
var medians = new Dictionary<(string, string), (double Boss, double Ttl, double Gold, double Downs)>();
var md = new StringBuilder("""
# Chaos++ Survivors live balance simulation

500 shared seeds per bracket/model, 1,800 simulated seconds per run. M0 uses the current production balance. Shop2 evaluates a lower large-party Rune purchase limit.

""");
var sink = MetaCatalog.All.Select(d => new { d.Title, d.MaxRank, Cost = Enumerable.Range(0, d.MaxRank).Sum(d.Price) }).ToArray();
long totalSink = sink.Sum(x => x.Cost);
long firstTen = sink.Where(x => x.MaxRank == 10).Min(x => x.Cost);
md.AppendLine($"Legacy has {sink.Sum(x => x.MaxRank)} ranks and costs {totalSink:N0} Gold. The least expensive rank-10 upgrade costs {firstTen:N0} Gold.");
md.AppendLine();
md.AppendLine("Native attacks assume pre-cap damage at 3.8x the baseline caps for a standard cadence and build, before attack, style, Might, and +/-20% hit variation. Lv.200 templates assume 80,000 mob and 3,500,000 boss HP, with shared +/-30% seed variation before spawn scaling and the signed 32-bit HP limit. The horde proxy replenishes 3.3 mobs/s. Candidate Gold payouts taper above 10,000 per run. A and B compress boss damage growth with Legacy Might while C preserves stronger scaling. Candidate XP discounts taper to zero by level 32. Rune normalization estimates the source mix from cumulative proc counts and current attack factors.");
md.AppendLine();
md.AppendLine("## A and E. Encounter and economy distributions");
md.AppendLine();
md.AppendLine("Cells contain p10 / p50 / p90. TTK uses damage during the preceding 60 seconds against current representative mob or boss HP. Peak burst is the modeled boss attack, before mitigation. TTL seconds divide burst-equivalent hits by 0.0792 landed boss hits/s. Active-play avoidance is assumed to be 78%, with 0.0374 landed hits/s against mobs. Damage shares are single-target potential before Gatekeeper exposure. Downs incur simulated recovery; the model continues through 30 minutes.");
md.AppendLine();
foreach (var model in BalanceModel.Suite)
foreach (var bracket in Bracket.Suite.Where(b => model.Name != "Shop2" || b.Party == 4))
{
    var results = new Simulation.Result[count];
    Parallel.For(0, count, i => results[i] = Simulation.Run(bracket, model, Seed(i)));
    md.AppendLine($"### {model.Name} / {bracket.Name}");
    md.AppendLine();
    md.AppendLine("| Metric | 3 min | 10 min | 20 min | 27 min | 29 min |");
    md.AppendLine("|---|---:|---:|---:|---:|---:|");
    for (int metric = 0; metric < Simulation.Metrics.Length; metric++)
    {
        int k = metric;
        var allMinutes = Enumerable.Range(1, 30).ToArray();
        var values = allMinutes.Select(i => Stats(results.Select(r => r.Snapshots[i - 1][k]))).ToArray();
        rows.Add(new { Model = model.Name, Bracket = bracket.Name, Metric = Simulation.Metrics[k], Minutes = allMinutes, Values = values });
        md.AppendLine($"| {Simulation.Metrics[k]} | {string.Join(" | ", Simulation.Minutes.Select(i => Format(values[i - 1])))} |");
    }
    var gold = Stats(results.Select(r => r.Gold));
    var levels = Stats(results.Select(r => (double)r.FinalLevel));
    var rupies = Stats(results.Select(r => (double)r.Rupies));
    var msp = Stats(results.Select(r => (double)r.Msp));
    var downs = Stats(results.Select(r => (double)r.Downs));
    var bossKills = Stats(results.Select(r => (double)r.BossKills));
    string[] pacingNames = ["Lv.2", "Lv.15", "First evolution", "Lv.30", "Lv.45"];
    var milestones = pacingNames.Select((name, i) => new
    {
        Name = name, Reached = results.Count(r => r.Milestones[i].HasValue),
        SecondsGivenReached = results.Any(r => r.Milestones[i].HasValue)
            ? Stats(results.Where(r => r.Milestones[i].HasValue).Select(r => r.Milestones[i]!.Value)) : null
    }).ToArray();
    double runsTen = Math.Ceiling(firstTen / Math.Max(1, gold[1]));
    double runsAll = Math.Ceiling(totalSink / Math.Max(1, gold[1]));
    md.AppendLine();
    md.AppendLine($"Final level {Format(levels)} · Gold {Format(gold)} · Rupies spent {Format(rupies)} · MSP spent {Format(msp)} · boss kills {Format(bossKills)} · downs {Format(downs)}.");
    md.AppendLine($"At median Gold per run, {runsTen:N0} runs to the cheapest rank 10 and {runsAll:N0} to max all. Gold rates are held constant for these projections.");
    md.AppendLine(string.Join(" · ", milestones.Select(m => $"{m.Name} {m.Reached}/{count}" +
        (m.SecondsGivenReached is null ? "" : $" ({Format(m.SecondsGivenReached)} s)"))));
    md.AppendLine();
    var vRows = results.Select(r => r.Vouchers).ToArray();
    var voucherRow = new VoucherReportRow(
        Model: model.Name,
        Bracket: bracket.Name,
        PerRunTotalSpent: Stats(vRows.Select(v => (double)v.TotalSpent)),
        PerRunTotalAttempts: Stats(vRows.Select(v => (double)v.TotalAttempts)),
        PerRunTotalRefusals: Stats(vRows.Select(v => (double)v.TotalRefusals)),
        PerRunRemaining: Stats(vRows.Select(v => (double)v.Remaining)),
        PerRunVisits: Stats(vRows.Select(v => (double)v.Visits)),
        PerRunVisitsWithSpend: Stats(vRows.Select(v => (double)v.VisitsWithSpend)),
        PerRunVisitsWithRefusal: Stats(vRows.Select(v => (double)v.VisitsWithRefusal)),
        PerRunMaxVisitSpent: Stats(vRows.Select(v => (double)v.MaxVisitSpent)),
        RunsWithSpend: vRows.Count(v => v.TotalSpent > 0),
        RunsWithRefusal: vRows.Count(v => v.TotalRefusals > 0),
        RunsDepleted: vRows.Count(v => v.Remaining == 0),
        TotalSpent: vRows.Sum(v => v.TotalSpent),
        TotalAttempts: vRows.Sum(v => v.TotalAttempts),
        TotalSuccesses: vRows.Sum(v => v.TotalSuccesses),
        TotalRefusals: vRows.Sum(v => v.TotalRefusals),
        ExSpent: vRows.Sum(v => v.ExSpent),
        ExAttempts: vRows.Sum(v => v.ExAttempts),
        ExSuccesses: vRows.Sum(v => v.ExSuccesses),
        ExRefusals: vRows.Sum(v => v.ExRefusals),
        SpellModSpent: vRows.Sum(v => v.SpellModSpent),
        SpellModAttempts: vRows.Sum(v => v.SpellModAttempts),
        SpellModSuccesses: vRows.Sum(v => v.SpellModSuccesses),
        SpellModRefusals: vRows.Sum(v => v.SpellModRefusals),
        SubstatSpent: vRows.Sum(v => v.SubstatSpent),
        SubstatAttempts: vRows.Sum(v => v.SubstatAttempts),
        SubstatSuccesses: vRows.Sum(v => v.SubstatSuccesses),
        SubstatRefusals: vRows.Sum(v => v.SubstatRefusals),
        Visits: vRows.Sum(v => v.Visits),
        VisitsWithSpend: vRows.Sum(v => v.VisitsWithSpend),
        VisitsWithRefusal: vRows.Sum(v => v.VisitsWithRefusal),
        MaxVisitSpent: vRows.Max(v => v.MaxVisitSpent));
    voucherRows.Add(voucherRow);
    outcomes.Add(new { Model = model.Name, Bracket = bracket.Name, gold, levels, rupies, msp, downs, bossKills, milestones, runsTen, runsAll, voucherPrices, vouchers = voucherRow });
    medians[(model.Name, bracket.Name)] = (Stats(results.Select(r => r.Snapshots[28][1]))[1],
        Stats(results.Select(r => r.Snapshots[28][5]))[1], gold[1], downs[1]);
    Console.WriteLine($"{model.Name} {bracket.Name} complete");
}
md.AppendLine();
md.AppendLine("## Rolan Transmarvel Voucher economy");
md.AppendLine();
md.AppendLine($"Every simulated run starts with {Bridge.StartingVouchers} Transmarvel Vouchers. Prices at run time: EX promotion {priceEx}, spell augment roll {priceSpell}, substat roll {priceSub0} (0 locks) / {priceSub1} (1 lock) / {priceSub2} (2 locks). Instrumentation only observes the spend calls; it does not change RNG or balance inputs.");
md.AppendLine();
md.AppendLine("Per-run cells are p10 / p50 / p90 over 500 seeds. Refusals count `TrySpendNativeItem` calls rejected for insufficient vouchers (including each retry in the visit loop). Depleted = runs that ended with 0 vouchers.");
md.AppendLine();
md.AppendLine("| Model | Bracket | Runs with spend | Runs with refusal | Runs depleted | Total spent / run | Attempts / run | Refusals / run | Remaining / run |");
md.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|");
foreach (var v in voucherRows)
    md.AppendLine($"| {v.Model} | {v.Bracket} | {v.RunsWithSpend}/500 | {v.RunsWithRefusal}/500 | {v.RunsDepleted}/500 | {Format(v.PerRunTotalSpent)} | {Format(v.PerRunTotalAttempts)} | {Format(v.PerRunTotalRefusals)} | {Format(v.PerRunRemaining)} |");
md.AppendLine();
md.AppendLine("Action and visit totals summed across all 500 runs (attempts = successes + refusals). Max visit spend shows per-run p10 / p50 / p90 and the single highest visit in parentheses.");
md.AppendLine();
md.AppendLine("| Model | Bracket | EX spent | EX ok | EX refused | Spell spent | Spell ok | Spell refused | Substat spent | Substat ok | Substat refused | Visits | Visits with spend | Visits with refusal | Max visit spend |");
md.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
foreach (var v in voucherRows)
    md.AppendLine($"| {v.Model} | {v.Bracket} | {v.ExSpent:N0} | {v.ExSuccesses:N0} | {v.ExRefusals:N0} | {v.SpellModSpent:N0} | {v.SpellModSuccesses:N0} | {v.SpellModRefusals:N0} | {v.SubstatSpent:N0} | {v.SubstatSuccesses:N0} | {v.SubstatRefusals:N0} | {v.Visits:N0} | {v.VisitsWithSpend:N0} | {v.VisitsWithRefusal:N0} | {Format(v.PerRunMaxVisitSpent)} ({v.MaxVisitSpent}) |");
md.AppendLine();
var audit = Audit.Build(root.FullName, md);
var roster = Diagnostics.Catalog(md);
var sensitivity = Diagnostics.Sensitivity(md, Seed);
md.AppendLine("## Candidate comparison");
md.AppendLine();
md.AppendLine("| Model | FreshLocked boss TTK / TTL (s) | Fresh boss TTK / TTL (s) | Max boss TTK / TTL (s) | Fresh ÷ Max boss TTK | Mid4p ÷ MidSolo boss TTK | FreshLocked / Fresh downs | Fresh / Max Gold |");
md.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
foreach (var model in BalanceModel.Suite)
{
    var fl = medians[(model.Name, "FreshLockedSolo")];
    var f = medians[(model.Name, "FreshSolo")];
    var x = medians[(model.Name, "MaxSolo")];
    var mid = medians[(model.Name, "MidSolo")];
    var party = medians[(model.Name, "Mid4p")];
    md.AppendLine($"| {model.Name} | {fl.Boss:F1} / {fl.Ttl:F2} | {f.Boss:F1} / {f.Ttl:F2} | {x.Boss:F1} / {x.Ttl:F2} | {f.Boss/x.Boss:F2} | {party.Boss/mid.Boss:F2} | {fl.Downs:F0} / {f.Downs:F0} | {f.Gold:F0} / {x.Gold:F0} |");
}


md.AppendLine();
md.AppendLine();
md.AppendLine("### Enemy template HP stress check");
md.AppendLine();
md.AppendLine("24 paired FreshSolo seeds per condition keep the intrinsic +/-30% variation and multiply both templates by 0.5, 1.0, or 1.5. Minute-29 median TTK includes changes in leveling as well as the native HP clamp.");
md.AppendLine();
md.AppendLine("| Model | Half HP TTK (s) | Baseline TTK (s) | 1.5x HP TTK (s) |");
md.AppendLine("|---|---:|---:|---:|");
var hpStress = BalanceModel.Suite.Select(model => new
{
    Model = model.Name,
    Conditions = new[] { .5, 1, 1.5 }.Select(multiplier => new
    {
        Multiplier = multiplier,
        BossTtk = Stats(Enumerable.Range(0, 24).AsParallel().Select(i =>
            Simulation.Run(Bracket.Suite[0], model with { TemplateHpMultiplier = multiplier }, Seed(i)).Snapshots[28][1]))
    }).ToArray()
}).ToArray();
foreach (var entry in hpStress)
    md.AppendLine($"| {entry.Model} | {string.Join(" | ", entry.Conditions.Select(c => c.BossTtk[1].ToString("F1")))} |");
File.WriteAllText(Path.Combine(outDir, "live_report.md"), md.ToString());
File.WriteAllText(Path.Combine(outDir, "live_report.json"), JsonSerializer.Serialize(new
{
    SourceCommit = "1c90d03", VoucherPrices = voucherPrices, VoucherSummaries = voucherRows, Seeds = Enumerable.Range(0, count).Select(Seed), Runs = count * medians.Count,
    Models = BalanceModel.Suite, Brackets = Bracket.Suite, sink, totalSink, firstTen, rows, outcomes, audit, roster, sensitivity, hpStress
}, new JsonSerializerOptions { WriteIndented = true, IgnoreReadOnlyProperties = false }));

static int Seed(int i) => unchecked((i + 1) * (int)0x9e3779b9);
static double[] Stats(IEnumerable<double> values)
{
    var sorted = values.Order().ToArray();
    return new[] { .1, .5, .9 }.Select(p =>
    {
        double i = (sorted.Length - 1) * p;
        return sorted[(int)i] + (sorted[(int)Math.Ceiling(i)] - sorted[(int)i]) * (i % 1);
    }).ToArray();
}
static string Format(double[] values) => string.Join(" / ", values.Select(v => v.ToString("N2")));

internal sealed record VoucherReportRow(
    string Model, string Bracket,
    double[] PerRunTotalSpent, double[] PerRunTotalAttempts, double[] PerRunTotalRefusals, double[] PerRunRemaining,
    double[] PerRunVisits, double[] PerRunVisitsWithSpend, double[] PerRunVisitsWithRefusal, double[] PerRunMaxVisitSpent,
    int RunsWithSpend, int RunsWithRefusal, int RunsDepleted,
    int TotalSpent, int TotalAttempts, int TotalSuccesses, int TotalRefusals,
    int ExSpent, int ExAttempts, int ExSuccesses, int ExRefusals,
    int SpellModSpent, int SpellModAttempts, int SpellModSuccesses, int SpellModRefusals,
    int SubstatSpent, int SubstatAttempts, int SubstatSuccesses, int SubstatRefusals,
    int Visits, int VisitsWithSpend, int VisitsWithRefusal, int MaxVisitSpent);


