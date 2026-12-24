using ChaosSurvivors;

/// <summary>Chest, victory and wager sounds: on the picture, once each, one hit after a skip, and no loss dressed as a win.</summary>
internal static class CeremonyChecks
{
    public static void Run()
    {
        TreasurePrizeItem Plain(int i) => new("Whirlwind", "Item " + i, "Lv. 2");
        var evolution = new TreasurePrizeItem("Lapide", "Tempest of Seven", "EVOLVED", IsSpecial: true, IsEvolution: true);

        Check(new[] { 1, 3, 5 }.Select(UiCue.ChestHit).Distinct().Count() == 3, "Two chest sizes share a hit.");
        foreach (int tier in new[] { 1, 3, 5 })
            foreach (int evolved in new[] { 0, 1, 2 })
            {
                var items = Enumerable.Range(0, tier).Select(i => i < evolved ? evolution : Plain(i)).ToArray();
                var plan = CeremonyPlan.Chest(tier, items);
                string at = $"Chest x{tier} with {evolved} evolutions";
                Verify(plan, TreasureRevealTiming.FullRevealSeconds(tier, items.Length), TreasureRevealTiming.SkipMinSeconds(tier), at);
                Check(plan.Cues[0].HitAt == TreasureRevealTiming.BurstStart(tier), at + ": the lid is silent.");
                Check(plan.Cues.Count(c => c.Sound == UiCue.Evolution) == Math.Min(1, evolved), at + ": wrong number of evolution fanfares.");
                Check((plan.Cues[plan.Hit].Sound == UiCue.Evolution) == (evolved > 0), at + ": a skip would lose the best result.");
            }

        string[] ranks = ["C", "B", "A", "S", "SS", "SSS"];
        for (int i = 0; i < ranks.Length; i++)
            foreach (bool best in new[] { false, true })
            {
                var plan = CeremonyPlan.Victory(ranks[i], best);
                Verify(plan, VictoryRevealTiming.FullRevealSeconds, VictoryRevealTiming.SkipMinSeconds, $"Victory {ranks[i]}");
                Check(plan.Cues[0].Sound == RollRevealPlan.HitCue((RolanTier)i).Sound, $"Victory {ranks[i]} does not sound like Rolan's {ranks[i]}.");
                Check(plan.Cues.Length == (best ? 2 : 1), $"Victory {ranks[i]} new-best sound is wrong.");
            }

        foreach (var outcome in new[] { WagerResultKind.Win, WagerResultKind.Push, WagerResultKind.Bust })
        {
            long net = outcome == WagerResultKind.Win ? 100 : outcome == WagerResultKind.Bust ? -100 : 0;
            var plan = CeremonyPlan.Wager(new(1, 1, outcome, 100, 100 + net, net, 500, 500 + net, false, 20, 6, net > 0 ? 1 : 0, 7));
            Verify(plan, WagerRevealTiming.FullRevealSeconds, WagerRevealTiming.SkipMinSeconds, $"Wager {outcome}");
            Check((plan.Cues[0].Sound == UiCue.RewardBig) == (outcome == WagerResultKind.Win), $"Wager {outcome} uses the wrong kind of sound.");
            Check(plan.Cues[0].PostAt() >= WagerRevealTiming.LockInSeconds - 0.001f, $"Wager {outcome} gives itself away before the wheel stops.");
        }

        // The next chest in a queue starts from its own beginning, even with the same id.
        var clock = new CeremonyClock();
        var first = CeremonyPlan.Chest(1, [Plain(0)]);
        Check(clock.NeedsPlan(1, 0f), "A new clock must ask for a plan.");
        clock.Start(1, first);
        Check(Play(ref clock, 2f).Count == 1 && !clock.NeedsPlan(1, 2.1f), "The first chest lost its hit.");
        Check(clock.NeedsPlan(2, 2.1f) && clock.NeedsPlan(1, 0f), "The next chest would open in silence.");
        // Closing the screen before the hit: nothing is drawn any more, so nothing is left to play.
        clock.Start(3, first);
        Check(!clock.TryTakeCue(0.1f, out _), "The lid sounded before it opened.");

        Check(typeof(UiCue).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string)).GroupBy(f => (string)f.GetValue(null)!).All(g => g.Count() == 1), "Two sound roles share one event.");
    }

    private static void Verify(CeremonyPlan plan, float full, float skipMin, string at)
    {
        Check(plan.Cues.All(c => c.Sound != UiCue.Refused), at + " plays the refusal.");
        Check(plan.Cues.All(c => c.HitAt >= c.Latency - 0.001f && c.HitAt < full), at + " has a sound that cannot meet its picture.");
        Check(plan.Cues.Zip(plan.Cues.Skip(1)).All(p => p.First.PostAt() <= p.Second.PostAt()), at + " posts sounds out of order.");
        for (int skipFrame = -1; skipFrame < full * 60; skipFrame++)
        {
            if (skipFrame >= 0 && skipFrame / 60f < skipMin) continue;
            var clock = new CeremonyClock();
            clock.Start(1, plan);
            var before = new List<string>();
            var after = new List<string>();
            for (int f = 0; f < full * 60 + 30; f++)
            {
                bool skipped = skipFrame >= 0 && f >= skipFrame;
                if (f == skipFrame) clock.Skip();
                (skipped ? after : before).AddRange(Play(ref clock, skipped ? full + (f - skipFrame) / 60f : f / 60f));
            }
            string hit = plan.Cues[plan.Hit].Sound;
            Check(before.Concat(after).Count(c => c == hit) == 1, $"{at}, skip at frame {skipFrame}: the hit must sound exactly once.");
            Check(skipFrame >= 0 ? after.Count <= 1 : before.Count == plan.Cues.Length, $"{at}, skip at frame {skipFrame}: sounds pile up or go missing.");
        }
    }

    private static List<string> Play(ref CeremonyClock clock, float elapsed)
    {
        var played = new List<string>();
        while (clock.TryTakeCue(elapsed, out var sound)) played.Add(sound);
        return played;
    }

    static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
