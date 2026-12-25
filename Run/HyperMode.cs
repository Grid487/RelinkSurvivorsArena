namespace ChaosSurvivors;

/// <summary>Named constants and pure schedule helpers for 15-minute Hyper mode.</summary>
internal static class HyperMode
{
    public const int Pace = 2;
    public const int RunDurationSeconds = RunDirector.DefaultDurationSeconds / 2; // 900 s

    public const int TimedChestIntervalSeconds = 45;         // 90 s normal
    public const int RareTreasureCooldownSeconds = 15;       // 30 s normal
    public const int RareTreasureChanceMultiplier = 2;
    public const int RareTreasureMaxThresholdPer10000 = 150; // same per-mob roll cap as normal (1.5%)
    public const int FinaleSeconds = 45;                     // 90 s normal
    public const int FinalVaultSecondsBeforeEnd = 30;        // 60 s normal
    public const int BossQueueLifetimeSeconds = 75;          // 150 s normal

    public const float XpMultiplier = 2.0f;
    public const float GoldMultiplier = 1.5f;
    public const double ExpectedGoldFractionOfNormal = 0.75; // victory rank judges gold / 0.75

    public const float BossHpMultiplier = 1.00f;
    public const float MobHpMultiplier = 1.00f;
    public const float EnemyDamageMultiplier = 1.15f;
    public const float EnemyCooldownRateMultiplier = 1.15f;

    public const int MerchantStaySeconds = 20;
    public const int MerchantCycleStandard = 75;
    public const int MerchantCycleVeryHard = 66;
    public const int MerchantCycleInsanity = 60;
    public const int MerchantCycleUltimate = 60;

    public static int CycleSeconds(QuestDifficulty difficulty) => difficulty switch
    {
        QuestDifficulty.Standard => MerchantCycleStandard,
        QuestDifficulty.VeryHard => MerchantCycleVeryHard,
        QuestDifficulty.Insanity => MerchantCycleInsanity,
        _ => MerchantCycleUltimate,
    };

    public static int SierokarteOffsetSeconds(int cycleSeconds) => 0;
    public static int HistoriathOffsetSeconds(int cycleSeconds) => cycleSeconds / 3;
    public static int RolanOffsetSeconds(int cycleSeconds) => 2 * cycleSeconds / 3;

    /// <summary>Rolan slot (k*C + 2C/3, k &gt;= 1) nearest to half the normal anchor time.</summary>
    public static int RolanAnchorSeconds(QuestDifficulty difficulty, int normalAnchorSeconds)
    {
        int c = CycleSeconds(difficulty);
        int offset = RolanOffsetSeconds(c);
        int target = normalAnchorSeconds / 2;
        int best = c + offset;
        int bestDiff = Math.Abs(best - target);
        for (int k = 2; k <= 40; k++)
        {
            int slot = k * c + offset;
            int diff = Math.Abs(slot - target);
            if (diff < bestDiff)
            {
                best = slot;
                bestDiff = diff;
            }
        }
        return best;
    }

    public static int RunDurationSecondsFor(int normalDurationSeconds) => Math.Max(1, normalDurationSeconds / 2);
}
