namespace ChaosSurvivors;

internal struct ChestPityState
{
    public int Dry3;
    public int Dry5;
}

internal readonly record struct RewardOddsSnapshot(
    float Nominal3Pct,
    float Current3Pct,
    int Dry3,
    int Hard3,
    float Nominal5Pct,
    float Current5Pct,
    int Dry5,
    int Hard5);

/// <summary>
/// Pure reward odds: PRD chest tiers with soft/hard pity, fakeout shells, vault bonuses, and run grade.
/// </summary>
internal static class RewardOdds
{
    public const int SoftPity3 = 7;
    public const double SoftStep3 = 0.08;
    public const int HardPity3 = 11;
    public const int SoftPity5 = 16;
    public const double SoftStep5 = 0.06;
    public const int HardPity5 = 24;
    public const double PassiveMobGoldScale = 0.73;
    public const int Fakeout3ChancePct = 25;
    public const int Fakeout5ChancePct = 40;

    private const int PrdBinarySearchSteps = 44;
    private static readonly Dictionary<int, double> PrdCache = new();
    private static readonly object PrdGate = new();

    public static double NominalTripleChance(float luck, bool fortuneEx = false)
    {
        double raw = Math.Clamp(0.08 * luck, 0.08, 0.45);
        return fortuneEx ? Math.Clamp(raw * 1.15, 0.08, 0.55) : raw;
    }

    public static double NominalMegaChance(float luck, bool fortuneEx = false)
    {
        double raw = Math.Clamp(0.02 + 0.02 * Math.Max(0.0, luck - 1.0), 0.02, 0.18);
        return fortuneEx ? Math.Clamp(raw * 1.15, 0.02, 0.24) : raw;
    }

    public static double SolvePrdC(double targetProbability)
    {
        if (double.IsNaN(targetProbability)) return 0.0;
        double clamped = Math.Clamp(targetProbability, 0.0, 1.0);
        int key = (int)Math.Round(clamped * 10_000.0);
        if (key <= 0) return 0.0;
        if (key >= 10_000) return 1.0;

        lock (PrdGate)
        {
            if (PrdCache.TryGetValue(key, out double cached))
                return cached;
        }

        double target = key / 10_000.0;
        double low = 0.0;
        double high = 1.0;
        for (int step = 0; step < PrdBinarySearchSteps; step++)
        {
            double mid = (low + high) * 0.5;
            double rate = 1.0 / ExpectedAttempts(mid);
            if (rate < target)
                low = mid;
            else
                high = mid;
        }

        double result = (low + high) * 0.5;
        lock (PrdGate)
            PrdCache[key] = result;
        return result;
    }

    private static double ExpectedAttempts(double c)
    {
        if (c <= 0.0) return double.PositiveInfinity;
        double expected = 0.0;
        double survival = 1.0;
        int maxAttempts = (int)Math.Ceiling(1.0 / c);
        for (int n = 1; n <= maxAttempts && survival > 0.0; n++)
        {
            expected += survival;
            double p = Math.Min(1.0, c * n);
            survival *= 1.0 - p;
        }
        return expected;
    }

    public static double CurrentChance(double nominal, int dryCount, int softStart, double softStep, int hardLimit)
    {
        if (dryCount >= hardLimit) return 1.0;
        double chance = SolvePrdC(nominal) * (dryCount + 1);
        if (dryCount >= softStart)
            chance += softStep * (dryCount - softStart + 1);
        return Math.Clamp(chance, 0.0, 1.0);
    }

    public static int RollChestTier(float luck, ref ChestPityState pity, RunRandom rng, bool guaranteeAtLeastTriple = false, bool fortuneEx = false)
    {
        double p5 = CurrentChance(NominalMegaChance(luck, fortuneEx), pity.Dry5, SoftPity5, SoftStep5, HardPity5);
        if (rng.Next(10_000) < (int)Math.Round(p5 * 10_000.0))
        {
            pity.Dry5 = 0;
            pity.Dry3 = 0;
            return 5;
        }

        double p3 = guaranteeAtLeastTriple
            ? 1.0
            : CurrentChance(NominalTripleChance(luck, fortuneEx), pity.Dry3, SoftPity3, SoftStep3, HardPity3);
        if (p3 >= 1.0 || rng.Next(10_000) < (int)Math.Round(p3 * 10_000.0))
        {
            pity.Dry3 = 0;
            pity.Dry5++;
            return 3;
        }

        pity.Dry3++;
        pity.Dry5++;
        return 1;
    }

    public static int VaultBonusGold(int baseGold, int rollCount) =>
        rollCount >= 5 ? Math.Max(350, baseGold * 8) : rollCount >= 3 ? Math.Max(60, baseGold * 2) : 0;

    public static void RollFakeout(int actualTier, RunRandom rng, out int visualShellTier, out bool isFakeout)
    {
        if (actualTier >= 5 && rng.Next(100) < Fakeout5ChancePct)
        {
            visualShellTier = 3;
            isFakeout = true;
            return;
        }
        if (actualTier == 3 && rng.Next(100) < Fakeout3ChancePct)
        {
            visualShellTier = 1;
            isFakeout = true;
            return;
        }
        visualShellTier = actualTier;
        isFakeout = false;
    }

    public static string GradeRunRank(long totalGold) => totalGold switch
    {
        >= 20_000 => "SSS",
        >= 16_000 => "SS",
        >= 12_000 => "S",
        >= 8_000 => "A",
        >= 4_000 => "B",
        _ => "C"
    };

    public static RewardOddsSnapshot Snapshot(float luck, ChestPityState pity, bool fortuneEx = false)
    {
        double nominal3 = NominalTripleChance(luck, fortuneEx);
        double nominal5 = NominalMegaChance(luck, fortuneEx);
        return new RewardOddsSnapshot(
            (float)(nominal3 * 100.0),
            (float)(CurrentChance(nominal3, pity.Dry3, SoftPity3, SoftStep3, HardPity3) * 100.0),
            pity.Dry3,
            HardPity3,
            (float)(nominal5 * 100.0),
            (float)(CurrentChance(nominal5, pity.Dry5, SoftPity5, SoftStep5, HardPity5) * 100.0),
            pity.Dry5,
            HardPity5);
    }
}
