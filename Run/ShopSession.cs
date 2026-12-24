namespace ChaosSurvivors;

internal enum NpcShop { None, Sierokarte, Historiath, Rolan }
internal enum ShopClockEvent { None, CriticalSecond, BeginGrace, Expired }

/// <summary>A visit owns a bounded decision budget, not combat ticks. Total is all time awarded,
/// never more than the visit ceiling, even if the player keeps shopping near zero.</summary>
internal sealed class ShopSession
{
    private const double MaxFrameSeconds = 0.1;
    private const double GraceSeconds = 10;
    private double _left, _earned, _limit, _bonus;
    private RollRevealClock _reveal;
    public NpcShop Shop { get; private set; }
    public bool InGrace { get; private set; }
    public float Remaining => (float)_left;
    public float Total => (float)_earned;
    public float RevealProgress => _reveal.Progress;
    public RollRevealPlan? RevealPlan => _reveal.Plan;
    public bool Revealing => _reveal.Running;

    public void Open(NpcShop shop, bool unlimited = false)
    {
        Shop = shop;
        InGrace = false;
        _reveal.Stop();
        (_earned, _bonus, _limit) = (unlimited ? NpcShop.None : shop) switch
        {
            NpcShop.Sierokarte => (45d, 10d, 75d), // four rune offers
            NpcShop.Historiath => (60d, 10d, 90d), // more tiers and party comparisons
            NpcShop.Rolan => (75d, 12d, 120d),     // roll, lock, compare and resolve
            _ => (0d, 0d, 0d)
        };
        _left = _earned;
    }

    public void Close() => Open(NpcShop.None);
    public void CompletePurchase()
    {
        if (InGrace || _earned <= 0 || _left <= 0) return;
        double increment = Math.Min(_bonus, _limit - _earned);
        _earned += increment;
        _left += increment;
    }
    public void BeginRollReveal(RolanTier grade)
    {
        if (Shop == NpcShop.Rolan && !InGrace) _reveal.Start(RollRevealPlan.For(grade, RollRevealPlan.Selected));
    }
    public void SkipRollReveal() => _reveal.Skip();
    public bool TryTakeRevealCue(out string sound) => _reveal.TryTakeCue(out sound);

    // PumpStage provides a Stopwatch-based delta even while native upgrade pause is owned.
    // A debugger breakpoint or alt-tab cannot consume more than one normal update of the budget.
    public ShopClockEvent Advance(double seconds, bool hasPendingRoll)
    {
        if (Shop == NpcShop.None) return ShopClockEvent.None;
        double dt = double.IsFinite(seconds) ? Math.Clamp(seconds, 0, MaxFrameSeconds) : 0;
        dt = _reveal.Advance(dt);
        if (_earned <= 0 || dt <= 0) return ShopClockEvent.None;
        int previous = (int)Math.Ceiling(_left - 1e-8);
        _left = Math.Max(0, _left - dt);
        if (_left < 1e-8)
        {
            _left = 0;
            if (Shop == NpcShop.Rolan && hasPendingRoll && !InGrace)
            {
                InGrace = true;
                _left = _earned = GraceSeconds; // separate, one-time decision-only window
                return ShopClockEvent.BeginGrace;
            }
            return ShopClockEvent.Expired;
        }
        int current = (int)Math.Ceiling(_left - 1e-8);
        return current is >= 1 and <= 10 && current < previous ? ShopClockEvent.CriticalSecond : ShopClockEvent.None;
    }
}
