using System.Numerics;

namespace ChaosSurvivors;

internal enum WagerResultKind
{
    None = 0,
    Win = 1,
    Push = 2,
    Bust = 3,
}

internal readonly record struct WagerOutcome(
    WagerResultKind Kind,
    long Stake,
    long Payout,
    long NetGold,
    bool SpawnCursedWave,
    int CelebrationKind)
{
    /// <summary>Strict Anti-LDW: only a positive net Gold result may celebrate.</summary>
    public bool IsCelebratory => CelebrationKind > 0 && NetGold > 0;
}

internal sealed class WagerSystem
{
    /// <summary>Altar appearance times in seconds: 06:30, 14:30, 22:15.</summary>
    public static readonly int[] AltarScheduleSeconds = [390, 870, 1335];

    public const int AltarDurationTicks = 25 * RunDirector.TicksPerSecond;
    public const float AltarInteractRadius = 4.5f;
    public const long BaseStake = 120;
    public const long MinStake = 20;
    public const int WinChancePct = 42;
    public const int PushChancePct = 25;
    public const int BustChancePct = 33;
    public const double ExpectedMultiplier = 1.09;
    public const int CursedWaveExtraMobs = 6;
    public const int CursedWaveDurationTicks = 20 * RunDirector.TicksPerSecond;
    public const float OpenGuardSeconds = 0.40f;

    private readonly RunRandom _rng;
    private int _altarExpiresTick;

    public WagerSystem(RunRandom rng) => _rng = rng ?? throw new ArgumentNullException(nameof(rng));

    public bool AltarPresent { get; private set; }
    public Vector3 AltarPosition { get; private set; }
    public int AltarId { get; private set; }
    public bool AltarAppearedThisTick { get; private set; }
    public bool AltarExpiredThisTick { get; private set; }
    public int Attempts { get; private set; }
    public int Wins { get; private set; }
    public int Pushes { get; private set; }
    public int Busts { get; private set; }
    public long NetGold { get; private set; }
    public long BestWin { get; private set; }

    public static long ComputeStake(long currentRunGold, int fortuneRank, int metaGoldGainPct)
    {
        long desired = (long)Math.Round(BaseStake * (100 + 15 * fortuneRank + metaGoldGainPct) / 100.0);
        long stake = Math.Min(Math.Max(0L, currentRunGold), desired);
        return stake < MinStake ? 0 : stake;
    }

    public static WagerOutcome Roll(long stake, RunRandom rng)
    {
        if (stake <= 0)
            throw new ArgumentOutOfRangeException(nameof(stake), "Stake must be positive.");
        int r = rng.Next(100);
        if (r < WinChancePct)
        {
            long payout = stake * 2;
            long net = stake;
            return new WagerOutcome(WagerResultKind.Win, stake, payout, net, SpawnCursedWave: false, CelebrationKind: net > 0 ? 1 : 0);
        }
        if (r < WinChancePct + PushChancePct)
            return new WagerOutcome(WagerResultKind.Push, stake, stake, 0, SpawnCursedWave: false, CelebrationKind: 0);
        return new WagerOutcome(WagerResultKind.Bust, stake, 0, -stake, SpawnCursedWave: true, CelebrationKind: 0);
    }

    public float AltarRemainingSeconds(int tick)
    {
        if (!AltarPresent)
            return 0f;
        float remaining = (_altarExpiresTick - tick) / (float)RunDirector.TicksPerSecond;
        return Math.Clamp(remaining, 0f, AltarDurationTicks / (float)RunDirector.TicksPerSecond);
    }

    public void Reset()
    {
        AltarPresent = false;
        AltarPosition = default;
        AltarId = 0;
        AltarAppearedThisTick = false;
        AltarExpiredThisTick = false;
        _altarExpiresTick = 0;
        Attempts = 0;
        Wins = 0;
        Pushes = 0;
        Busts = 0;
        NetGold = 0;
        BestWin = 0;
    }

    public void Step(Vector3 player, int tick, int durationSeconds, Func<Vector3, Vector3> pickPos, int pace = 1)
    {
        AltarAppearedThisTick = false;
        AltarExpiredThisTick = false;

        if (AltarPresent && tick >= _altarExpiresTick)
        {
            AltarPresent = false;
            AltarExpiredThisTick = true;
        }

        if (AltarPresent)
            return;

        for (int i = 0; i < AltarScheduleSeconds.Length; i++)
        {
            int slotSec = AltarScheduleSeconds[i];
            int slotTick = slotSec * RunDirector.TicksPerSecond / Math.Max(1, pace);
            if (slotTick / (double)RunDirector.TicksPerSecond >= durationSeconds - 60)
                continue;
            if (tick != slotTick)
                continue;
            AltarPresent = true;
            AltarId++;
            AltarPosition = pickPos(player);
            _altarExpiresTick = tick + AltarDurationTicks;
            AltarAppearedThisTick = true;
            return;
        }
    }

    public void DismissActiveAltar()
    {
        AltarPresent = false;
        _altarExpiresTick = 0;
    }

    public WagerOutcome ResolveWager(long stake)
    {
        var outcome = Roll(stake, _rng);
        Attempts++;
        switch (outcome.Kind)
        {
            case WagerResultKind.Win: Wins++; break;
            case WagerResultKind.Push: Pushes++; break;
            case WagerResultKind.Bust: Busts++; break;
        }
        NetGold += outcome.NetGold;
        if (outcome.NetGold > BestWin)
            BestWin = outcome.NetGold;
        AltarPresent = false;
        _altarExpiresTick = 0;
        return outcome;
    }
}
