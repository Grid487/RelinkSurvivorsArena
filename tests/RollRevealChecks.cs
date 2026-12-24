using ChaosSurvivors;

internal static class RollRevealChecks
{
    public static void Run()
    {
        var tiers = Enum.GetValues<RolanTier>();
        foreach (var intensity in Enum.GetValues<RevealIntensity>())
        {
            var hits = tiers.Select(t => RollRevealPlan.For(t, intensity)).ToArray();
            Check(hits.Select(p => p.Cues[p.Stinger].Sound).Distinct().Count() == tiers.Length, "Two grades share a hit sound.");
            for (int i = 1; i < hits.Length; i++) Check(hits[i].Impact >= hits[i - 1].Impact, "A better grade must never build up for less time.");
            foreach (var plan in hits)
            {
                string at = $"{intensity} {plan.Grade}";
                Check(plan.UnlockAt <= 1.21f, at + " holds the choice too long.");
                Check(plan.Cues.All(c => c.Sound != UiCue.Refused && c.HitAt <= plan.Impact), at + " plays a refusal or a late sound.");
                Check(plan.Cues.Zip(plan.Cues.Skip(1)).All(p => p.First.PostAt() <= p.Second.PostAt()), at + " posts sounds out of order.");
                Check(plan.Grade >= RolanTier.S || plan.Cues.Length == 2, at + " dresses a low grade up as a win.");
                float hit = plan.Cues[plan.Stinger].PostAt() + plan.Cues[plan.Stinger].Latency;
                Check(Math.Abs(hit - plan.Impact) < 0.001f, at + $" sounds {hit - plan.Impact:0.000}s away from the picture.");

                // Played through, skipped at any moment, or hammered: exactly one hit, and the click once.
                for (int skipFrame = -1; skipFrame < 80; skipFrame += skipFrame < 0 ? 1 : 3)
                {
                    var clock = new RollRevealClock();
                    clock.Start(plan);
                    var played = new List<string>();
                    int openedAt = -1;
                    for (int f = 0; f < 120; f++)
                    {
                        if (f > 0) clock.Advance(1 / 60d);
                        if (skipFrame >= 0 && f >= skipFrame) clock.Skip();
                        while (clock.TryTakeCue(out var cue)) played.Add(cue);
                        if (!clock.Running && openedAt < 0) openedAt = f;
                    }
                    string how = $"{at}, skip at frame {skipFrame}";
                    Check(played.Count(c => c == plan.Cues[plan.Stinger].Sound) == 1, how + ": the hit must sound exactly once.");
                    Check(played.Count == played.Distinct().Count(), how + ": a sound repeated.");
                    Check(openedAt >= 0 && openedAt <= Math.Ceiling(plan.UnlockAt * 60) + 1, how + ": the choice never opened.");
                    if (skipFrame >= 0) Check(openedAt - skipFrame <= 31, how + ": a skip kept the player waiting.");
                }
            }
        }

        // Locked slots are not wins, and the best new row always lands on the hit.
        RolanSubstatRoll[] rolled = [new(RolanSubstatKind.CritRate, RolanTier.SPlusPlus, 5, Locked: true),
            new(RolanSubstatKind.DamageCap, RolanTier.A, 5), new(RolanSubstatKind.MaxHpPct, RolanTier.C, 2)];
        Check(RollRevealPlan.BestGrade(rolled) == RolanTier.A, "A locked slot counted as a new win.");
        Check(RollRevealPlan.BestGrade(null) == RolanTier.C, "An empty roll must be the lowest grade.");
        foreach (var intensity in Enum.GetValues<RevealIntensity>())
        {
            var plan = RollRevealPlan.For(RolanTier.A, intensity);
            Check(plan.RowImpact(rolled, 1) == plan.Impact && plan.RowImpact(rolled, 2) is > 0.05f and var low && low < plan.Impact, "Rows land in the wrong order.");
        }

        // The shop clock waits for the reveal, and leaving mid-reveal silences it.
        var shop = new ShopSession();
        shop.Open(NpcShop.Rolan);
        for (int i = 0; i < 749; i++) shop.Advance(0.1, false);
        shop.BeginRollReveal(RolanTier.SPlusPlus);
        float left = shop.Remaining;
        for (int i = 0; i < 6; i++)
        {
            Check(shop.Advance(0.1, true) == ShopClockEvent.None && shop.Remaining == left && shop.Revealing, "Time ran out during a reveal.");
            while (shop.TryTakeRevealCue(out _)) { }
        }
        shop.Close();
        for (int i = 0; i < 20; i++) shop.Advance(0.1, false);
        Check(!shop.Revealing && shop.RevealPlan is null && !shop.TryTakeRevealCue(out _), "A closed shop finished its reveal.");
        shop.Open(NpcShop.Rolan);
        Check(shop.RevealProgress == 1 && !shop.TryTakeRevealCue(out _), "A new visit inherited the last reveal.");
    }

    static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
