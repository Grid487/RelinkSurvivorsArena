namespace ChaosSurvivors;

internal enum RevealIntensity { Restrained, Strong, Maximum }

/// <summary>A sound whose loudest onset should land at <paramref name="HitAt"/>. The native event needs
/// <paramref name="Latency"/> seconds to reach that onset, so it is posted that much earlier.</summary>
internal readonly record struct RevealCue(float HitAt, float Latency, string Sound)
{
    public float PostAt(float speed = 1f) => Math.Max(0f, HitAt - Latency * speed);
}

/// <summary>The one timeline behind a Rolan roll. The run, the F5 sandbox, the F7 studio and the renderer
/// all read it, so picture and sound cannot drift apart. Seconds count from the accepted click.
/// Impact times follow the sigil shop: 0.467 s for a normal sigil and 0.767 s for a legendary one.</summary>
internal sealed record RollRevealPlan(RolanTier Grade, RevealIntensity Intensity, float Impact, RevealCue[] Cues)
{
    /// <summary>The choice opens this long after the hit. "Equip New" sits where "Roll" was, so without
    /// a guard a double click could equip a roll the player has not read.</summary>
    public const float ChoiceGuard = 0.15f;
    /// <summary>Index of the hit in <see cref="Cues"/>. Everything before it only builds up.</summary>
    public int Stinger => Cues.Length - 1;
    public float UnlockAt => Impact + ChoiceGuard;
    /// <summary>The player is in a hurry: the background stays lit, so fast repeats never strobe.</summary>
    public bool Skipped { get; init; }
    /// <summary>Where a skip lands: just early enough for the hit sound to meet the picture.</summary>
    public float SkipTo => Cues[Stinger].PostAt();

    /// <summary>The live intensity. F7 can change it for the session, so it can be judged on real rolls.</summary>
    public static RevealIntensity Selected { get; set; } = RevealIntensity.Strong;

    // Relink's rank cues map one to one onto the grades. Its C cue starts with half a second of silence,
    // so C uses the quiet sigil-list cue instead.
    internal static (string Sound, float Latency) HitCue(RolanTier grade) => grade switch
    {
        RolanTier.SPlusPlus => ("ui_system_rank_sss01_level_6", 0.11f),
        RolanTier.SPlus => ("ui_system_rank_ss01_level_5", 0.20f),
        RolanTier.S => ("ui_system_rank_s01_level_4", 0.11f),
        RolanTier.A => ("ui_system_rank_a01_level_3", 0.21f),
        RolanTier.B => ("ui_system_rank_b01_level_2", 0.34f),
        _ => ("ui_system_shop_gene_list01_other1", 0.05f)
    };

    private static readonly float[][] ImpactSeconds =
    [
        [0.36f, 0.36f, 0.36f, 0.36f, 0.36f, 0.36f],
        [0.30f, 0.38f, 0.467f, 0.60f, 0.70f, 0.767f],
        [0.40f, 0.50f, 0.65f, 0.82f, 1.05f, 1.05f]
    ];

    public static RollRevealPlan For(RolanTier grade, RevealIntensity intensity)
    {
        float impact = ImpactSeconds[(int)intensity][(int)grade];
        var (sound, latency) = HitCue(grade);
        var cues = new List<RevealCue>(3) { new(0, 0, UiCue.SoftConfirm) };
        // Maximum adds the sigil shop's own build-up. Its second onset is the one that meets the hit.
        if (intensity == RevealIntensity.Maximum && grade >= RolanTier.S)
            cues.Add(grade == RolanTier.S ? new(impact, 0.82f, "ui_system_shop_gene_get01_other3")
                : new(impact, 1.05f, "ui_system_shop_gene_get01_other5"));
        cues.Add(new(impact, latency, sound));
        return new(grade, intensity, impact, [.. cues]);
    }

    /// <summary>The best newly rolled grade. Locked slots carry over, so they never count as a win.</summary>
    public static RolanTier BestGrade(ReadOnlySpan<RolanSubstatRoll> rolled)
    {
        var best = RolanTier.C;
        foreach (var roll in rolled)
            if (!roll.Locked && roll.Value > 0 && roll.Tier > best) best = roll.Tier;
        return best;
    }

    /// <summary>When one of several rolled rows lands. The best row always lands last, on the hit.</summary>
    public float RowImpact(ReadOnlySpan<RolanSubstatRoll> rolled, int row)
    {
        int best = -1, after = 0;
        for (int i = 0; i < rolled.Length; i++)
            if (!rolled[i].Locked && rolled[i].Value > 0 && (best < 0 || rolled[i].Tier >= rolled[best].Tier)) best = i;
        if (row == best) return Impact;
        for (int i = row; i < rolled.Length; i++)
            if (i != best && !rolled[i].Locked && rolled[i].Value > 0) after++;
        return Impact - after * (Intensity == RevealIntensity.Restrained ? 0.05f : 0.09f);
    }
}

/// <summary>Plays a plan: owns the elapsed time and hands out each sound exactly once.</summary>
internal struct RollRevealClock
{
    private double _elapsed;
    private int _next;
    public RollRevealPlan? Plan { get; private set; }
    public readonly float Elapsed => (float)_elapsed;
    public readonly bool Running => Plan is { } plan && _elapsed < plan.UnlockAt;
    public readonly float Progress => Plan is { } plan ? (float)Math.Clamp(_elapsed / plan.UnlockAt, 0, 1) : 1f;

    public void Start(RollRevealPlan plan) => (Plan, _elapsed, _next) = (plan, 0, 0);
    public void Stop() => (Plan, _elapsed, _next) = (null, 0, 0);

    /// <returns>Seconds left over once the reveal has finished.</returns>
    public double Advance(double seconds)
    {
        if (!Running) return seconds;
        double used = Math.Min(seconds, Plan!.UnlockAt - _elapsed);
        _elapsed += used;
        if (Plan.UnlockAt - _elapsed < 1e-6) _elapsed = Plan.UnlockAt;
        return seconds - used;
    }

    /// <summary>Jumps to the hit. Build-up sounds that have not started are dropped; the hit still plays once.</summary>
    public void Skip()
    {
        if (!Running) return;
        _elapsed = Math.Max(_elapsed, Plan!.SkipTo);
        _next = Math.Max(_next, Plan.Stinger);
        Plan = Plan with { Skipped = true };
    }

    public bool TryTakeCue(out string sound, float speed = 1f)
    {
        sound = "";
        if (Plan is not { } plan || _next >= plan.Cues.Length || _elapsed + 1e-6 < plan.Cues[_next].PostAt(speed)) return false;
        sound = plan.Cues[_next++].Sound;
        return true;
    }
}
