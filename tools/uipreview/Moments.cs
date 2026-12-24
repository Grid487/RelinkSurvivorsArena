using ChaosSurvivors;
using ChaosSurvivors.Ui;

/// <summary>Renders every reward moment outside Rolan's rolls as a 60 fps clip, with the sounds the overlay really posts.
/// Scene filter "moments" or "moments:name part"; tools/moment_review.py then checks sync, overlap and flashing.</summary>
internal sealed class Moments(string outDir, int width, int height, Action<HudState, bool> show, Func<string, byte[]> read,
    Action<string, object> set, Action<string, object[]> call, List<string> sounds, string projectRoot, string only)
{
    private readonly List<string> _log = [];

    /// <param name="step">Sets the state for a time and returns what to show. Sounds the run itself plays go in <paramref name="run"/>.</param>
    private void Clip(string name, float seconds, float impact, Func<float, HudState> step, bool town = false, (float At, string Cue)[]? run = null, Action<float>? before = null)
    {
        if (only.Length > 0 && !name.Contains(only, StringComparison.OrdinalIgnoreCase)) return;
        var start = new System.Diagnostics.ProcessStartInfo(Environment.GetEnvironmentVariable("FFMPEG") ?? "ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {width}x{height} -r 60 -i - -c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv420p \"{Path.Combine(outDir, name + ".mp4")}\"")
            { RedirectStandardInput = true, UseShellExecute = false };
        using var ffmpeg = System.Diagnostics.Process.Start(start)!;
        void Frame(float t)
        {
            var hud = step(t);
            set("_animTime", 1000f + t);
            before?.Invoke(t);
            show(hud, town);
        }
        for (int i = 0; i < 4; i++) Frame(0); // latch the screen and stream its sprites in
        sounds.Clear();
        foreach (var (at, cue) in run ?? []) _log.Add(FormattableString.Invariant($"{name}\tcue\t{at:0.000}\t{cue}"));
        for (int f = 0; f < (int)(seconds * 60); f++)
        {
            Frame(f / 60f);
            foreach (var cue in sounds) _log.Add(FormattableString.Invariant($"{name}\tcue\t{f / 60f:0.000}\t{cue}"));
            sounds.Clear();
            ffmpeg.StandardInput.BaseStream.Write(read(name));
        }
        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        if (ffmpeg.ExitCode != 0) throw new InvalidOperationException("ffmpeg failed for " + name);
        _log.Add(FormattableString.Invariant($"{name}\timpact\t{impact:0.000}\t"));
        Console.WriteLine("wrote " + name);
    }

    public void Run()
    {
        var combat = Scenes.Combat(early: false) with { Banner = "" };
        foreach (int tier in new[] { 1, 3, 5 })
            foreach (string kind in tier == 1 ? new[] { "", "_evolution" } : ["", "_evolution", "_skip"])
            {
                var hud = Scenes.Treasure(tier);
                var chest = hud.ActiveTreasure!;
                if (kind == "_evolution") chest = chest with { Items = [new("Lapide", "Tempest of Seven", "EVOLVED", IsSpecial: true, IsEvolution: true), .. chest.Items.Skip(1)] };
                chest = chest with { CeremonyId = 700 + tier * 3 + kind.Length };
                hud = hud with { ActiveTreasure = chest };
                float full = TreasureRevealTiming.FullRevealSeconds(tier, chest.Items.Length);
                float skipAt = kind == "_skip" ? MathF.Ceiling(TreasureRevealTiming.SkipMinSeconds(tier) * 60) / 60f : 99f;
                float hit = kind == "_skip" ? skipAt : kind == "_evolution" ? TreasureRevealTiming.ItemLandTime(tier, 0) : TreasureRevealTiming.BurstStart(tier);
                bool skipped = false;
                Clip($"chest_{tier}{kind}", kind == "_skip" ? 2f : full + 0.6f, hit, t =>
                {
                    if (t >= skipAt && !skipped) { skipped = true; call("SkipTreasure", [chest]); }
                    set("_treasureAnimElapsed", t >= skipAt ? full + t - skipAt : t);
                    return hud;
                });
            }

        foreach (var (rank, id) in new[] { ("C", "c"), ("B", "b"), ("A", "a"), ("S", "s"), ("SS", "ss"), ("SSS", "sss") })
        {
            var hud = combat with { VictorySummary = new RunHighlightSummary(rank, 21_640, 18_000, rank == "SSS", 42_000_000, 1_120, 3, 5, 7, 25, 4, 2) };
            Clip("victory_" + id, 2.4f, VictoryRevealTiming.RankImpactSeconds, t => { set("_victoryAnimElapsed", t); return hud; });
        }

        foreach (var outcome in new[] { WagerResultKind.Win, WagerResultKind.Push, WagerResultKind.Bust })
        {
            long net = outcome == WagerResultKind.Win ? 192 : outcome == WagerResultKind.Bust ? -192 : 0;
            var hud = combat with { ActiveWagerCeremony = new WagerCeremony(800 + (int)outcome, 1, outcome, 192, 192 + net, net, 6_420, 6_420 + net,
                outcome == WagerResultKind.Bust, 20, 6, net > 0 ? 1 : 0, 1017 + 1012 * (int)outcome) };
            Clip("wager_" + outcome.ToString().ToLowerInvariant(), 3.6f, WagerRevealTiming.RevealImpactSeconds, t => { set("_wagerCeremonyAnimElapsed", t); return hud; });
        }

        var draft = Scenes.Draft();
        int evo = Array.FindIndex(draft.Cards, c => c.IsEvolution), plain = Array.FindIndex(draft.Cards, c => !c.IsEvolution);
        foreach (var (name, index) in new[] { ("pick_card", plain), ("pick_evolution", evo) })
        {
            if (index < 0) throw new InvalidOperationException("The draft fixture has no card for " + name);
            const float at = 0.25f;
            bool picked = false;
            Clip(name, 1.1f, at + (index == evo ? UiCue.EvolutionLatency : 0f), t =>
            {
                set("_offerAnimElapsed", 2f + t);
                return t < at ? draft : combat;
            }, run: [(at, index == evo ? UiCue.Evolution : UiCue.Equip)],
            before: t => { if (t >= at && !picked) { picked = true; call("NotePickedCard", [index]); } });
        }

        // Purchases: the screen sees only the new value, exactly as in the game.
        const float buy = 0.4f;
        int Bought(float t, int times, float every) => t < buy ? 0 : Math.Min(times, 1 + (int)((t - buy) / every));
        var shop = Scenes.Shop(projectRoot) with { UnlockToast = null };
        HudState ShopRank(int up) => shop with { ShopEntries = shop.ShopEntries!.Select((e, i) => i == 1 ? e with { Rank = Math.Min(e.MaxRank, 1 + up) } : e).ToArray() };
        HudState Exchange(int up) => shop with { ExchangeShop = shop.ExchangeShop! with { Offers = shop.ExchangeShop.Offers.Select(o => o with { Owned = 20 + up }).Take(12).ToArray() } };
        void Tab(string tab) { set("_hubTab", tab); set("_selected", 1); }
        Clip("buy_shop_rank", 1.2f, buy, t => { Tab("LegacyShop"); return ShopRank(Bought(t, 1, 1)); }, true, [(buy, UiCue.Purchase)]);
        Clip("buy_exchange", 1.2f, buy, t => { Tab("Exchange"); return Exchange(Bought(t, 1, 1)); }, true, [(buy, UiCue.Purchase)]);
        Clip("buy_exchange_x15_fast", 3f, buy, t => { Tab("Exchange"); return Exchange(Bought(t, 15, 0.15f)); }, true,
            [.. Enumerable.Range(0, 15).Select(i => (buy + i * 0.15f, UiCue.Purchase))]);
        var siero = Scenes.SierokarteShop();
        Clip("buy_rune", 1.2f, buy, t =>
        {
            set("_runeSelected", 1);
            return siero with { ActiveRuneShop = siero.ActiveRuneShop! with { Offers = siero.ActiveRuneShop.Offers.Select((o, i) =>
                i == 1 ? o with { CurrentStars = 1 + Bought(t, 1, 1), NextStars = 2 + Bought(t, 1, 1) } : o).ToArray() } };
        }, false, [(buy, UiCue.Purchase)]);
        var hist = Scenes.HistoriathShop();
        Clip("buy_mastery", 1.2f, buy, t =>
        {
            set("_masterySelected", 1);
            return hist with { ActiveMasteryShop = hist.ActiveMasteryShop! with { Offers = hist.ActiveMasteryShop.Offers.Select((o, i) =>
                i == 1 ? o with { CurrentRank = Bought(t, 1, 1), NextRank = 1 + Bought(t, 1, 1) } : o).ToArray() } };
        }, false, [(buy, UiCue.Learn)]);

        var forge = Scenes.RolanShop(true);
        var ex = forge.ActiveRolanShop!.Passives.First(p => p.IsEx);
        int exRow = Array.FindIndex(forge.ActiveRolanShop.Passives.Where(p => p.Owned).ToArray(), p => p.PassiveIndex == ex.PassiveIndex);
        const float promote = 0.3f;
        Clip("ex_ascension", 2.6f, promote + UiCue.AscensionLatency, t =>
        {
            set("_rolanTab", 0); set("_rolanSelected", exRow);
            set("PreviewForgeExBurstPassive", ex.PassiveIndex);
            set("PreviewForgeExBurstSeconds", t < promote ? -1f : t - promote + SurvivorOverlay.ExBloomStart);
            return forge;
        }, false, [(promote, UiCue.Ascension)]);
        set("PreviewForgeExBurstPassive", null!); set("PreviewForgeExBurstSeconds", null!);
        foreach (int tab in new[] { 1, 2 })
            Clip(tab == 1 ? "equip_substats" : "equip_augment", 1f, buy, t =>
            {
                set("_rolanTab", tab); set("_rolanSelected", tab == 1 ? 4 : 0); set("_rolanEquipAt", t < buy ? 0f : 1000f + buy);
                return forge;
            }, false, [(buy, UiCue.Equip)]);
        File.WriteAllLines(Path.Combine(outDir, $"moments_{(only.Length > 0 ? only : "all")}.tsv"), _log);
    }
}
