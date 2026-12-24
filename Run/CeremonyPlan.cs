namespace ChaosSurvivors;

/// <summary>The sounds of one full-screen ceremony, timed to its animation. <paramref name="Hit"/> is the
/// one sound a skip still plays; the rest only makes sense while the animation runs.</summary>
internal sealed record CeremonyPlan(RevealCue[] Cues, int Hit)
{
    /// <summary>The lid is the hit. Big chests add a light tick per prize, and the first evolution inside
    /// gets the evolution cue as it lands.</summary>
    public static CeremonyPlan Chest(int tier, ReadOnlySpan<TreasurePrizeItem> items)
    {
        float lidLatency = tier >= 5 ? 0.24f : tier >= 3 ? 0.40f : 0.10f;
        var cues = new List<RevealCue> { new(TreasureRevealTiming.BurstStart(tier), lidLatency, UiCue.ChestHit(tier)) };
        int hit = 0;
        for (int i = 0; i < items.Length; i++)
        {
            float lands = TreasureRevealTiming.ItemLandTime(tier, i);
            if (items[i].IsEvolution && hit == 0)
            {
                hit = cues.Count;
                cues.Add(new(lands, UiCue.EvolutionLatency, UiCue.Evolution));
            }
            else if (tier >= 3) cues.Add(new(lands, 0.03f, UiCue.ItemTick));
        }
        return new([.. cues], hit);
    }

    /// <summary>The same rank cues as Rolan's grades, so an S sounds like an S everywhere.</summary>
    public static CeremonyPlan Victory(string rank, bool newBest)
    {
        var grade = rank switch
        {
            "SSS" => RolanTier.SPlusPlus, "SS" => RolanTier.SPlus, "S" => RolanTier.S,
            "A" => RolanTier.A, "B" => RolanTier.B, _ => RolanTier.C
        };
        var (sound, latency) = RollRevealPlan.HitCue(grade);
        var stamp = new RevealCue(VictoryRevealTiming.RankImpactSeconds, latency, sound);
        return new(newBest ? [stamp, new(VictoryRevealTiming.NewBestPopStart, 0f, UiCue.Notice)] : [stamp], 0);
    }

    /// <summary>A win starts only once the wheel has locked, so its swell never gives the result away.</summary>
    public static CeremonyPlan Wager(WagerCeremony ceremony)
    {
        const float at = WagerRevealTiming.RevealImpactSeconds;
        return new([ceremony.IsCelebratory && ceremony.Outcome == WagerResultKind.Win
            ? new(at, at - WagerRevealTiming.LockInSeconds, UiCue.RewardBig)
            : new(at, 0f, ceremony.Outcome == WagerResultKind.Bust ? UiCue.Loss : UiCue.Cancel)], 0);
    }
}

/// <summary>Hands out each sound of a ceremony once. Restarts by itself when a new ceremony begins.</summary>
internal struct CeremonyClock
{
    private CeremonyPlan? _plan;
    private int _id, _next, _end;
    private float _last;

    public readonly bool NeedsPlan(int id, float elapsed) => _plan is null || id != _id || elapsed < _last;

    public void Start(int id, CeremonyPlan plan) => (_plan, _id, _next, _end, _last) = (plan, id, 0, plan.Cues.Length, 0f);

    /// <summary>The picture jumps to its end: play the hit if it is still to come, and nothing else.</summary>
    public void Skip()
    {
        if (_plan is not { } plan) return;
        if (_next <= plan.Hit) (_next, _end) = (plan.Hit, plan.Hit + 1);
        else _end = _next;
    }

    public bool TryTakeCue(float elapsed, out string sound, float speed = 1f)
    {
        sound = "";
        _last = elapsed;
        if (_plan is not { } plan || _next >= _end || elapsed + 1e-4f < plan.Cues[_next].PostAt(speed)) return false;
        sound = plan.Cues[_next++].Sound;
        return true;
    }
}
