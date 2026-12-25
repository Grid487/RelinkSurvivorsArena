namespace ChaosSurvivors;

internal enum QuestDifficulty
{
    Standard = 0,
    VeryHard = 1,
    Insanity = 2,
    Ultimate = 3,
}

internal sealed record DifficultySpec(
    QuestDifficulty Id,
    string Name,
    string Tagline,
    string UnlockRequirementText,
    float EnemyHpMultiplier,
    float EnemyDamageMultiplier,
    float EnemyCoolTimeRate,
    int ExtraMobAttackTokens,
    float RewardsMultiplier,
    int SierokarteIntervalSeconds,
    int SierokarteMaxPerItem,
    int SierokarteBonusVisits,
    int HistoriathFirstSeconds,
    int HistoriathIntervalSeconds,
    int HistoriathBonusVisits,
    int RolanAnchorElapsedSeconds,
    int RolanPhase2UnlockElapsedSeconds,
    int RolanCadenceStartElapsedSeconds,
    int RolanCadenceIntervalSeconds,
    int RolanMaxExPerVisit,
    int RolanMaxRollsPerVisit,
    int MerchantStaySeconds = 30,
    bool IsHyper = false);

internal static class DifficultyCatalog
{
    public const int Count = 4;

    public static readonly DifficultySpec[] All =
    [
        new DifficultySpec(
            Id: QuestDifficulty.Standard,
            Name: "Standard",
            Tagline: "The baseline 30-minute survival trial.",
            UnlockRequirementText: "",
            EnemyHpMultiplier: 1.00f,
            EnemyDamageMultiplier: 1.00f,
            EnemyCoolTimeRate: 1.00f,
            ExtraMobAttackTokens: 0,
            RewardsMultiplier: 1.00f,
            SierokarteIntervalSeconds: 120,
            SierokarteMaxPerItem: 1,
            SierokarteBonusVisits: 0,
            HistoriathFirstSeconds: 180,
            HistoriathIntervalSeconds: 120,
            HistoriathBonusVisits: 0,
            RolanAnchorElapsedSeconds: 900,
            RolanPhase2UnlockElapsedSeconds: 1200,
            RolanCadenceStartElapsedSeconds: 1050,
            RolanCadenceIntervalSeconds: 120,
            RolanMaxExPerVisit: 1,
            RolanMaxRollsPerVisit: 8),
        new DifficultySpec(
            Id: QuestDifficulty.VeryHard,
            Name: "Very Hard",
            Tagline: "Hardened foes and faster merchant visits.",
            UnlockRequirementText: "Clear Standard to unlock",
            EnemyHpMultiplier: 1.75f,
            EnemyDamageMultiplier: 1.40f,
            EnemyCoolTimeRate: 1.35f,
            ExtraMobAttackTokens: 6,
            RewardsMultiplier: 1.50f,
            SierokarteIntervalSeconds: 90,
            SierokarteMaxPerItem: 2,
            SierokarteBonusVisits: 1,
            HistoriathFirstSeconds: 135,
            HistoriathIntervalSeconds: 90,
            HistoriathBonusVisits: 1,
            RolanAnchorElapsedSeconds: 720,
            RolanPhase2UnlockElapsedSeconds: 960,
            RolanCadenceStartElapsedSeconds: 835,
            RolanCadenceIntervalSeconds: 90,
            RolanMaxExPerVisit: 2,
            RolanMaxRollsPerVisit: 12),
        new DifficultySpec(
            Id: QuestDifficulty.Insanity,
            Name: "Insanity",
            Tagline: "Relentless aggression with double-stock shops.",
            UnlockRequirementText: "Clear Very Hard to unlock",
            EnemyHpMultiplier: 3.00f,
            EnemyDamageMultiplier: 1.85f,
            EnemyCoolTimeRate: 1.75f,
            ExtraMobAttackTokens: 14,
            RewardsMultiplier: 2.25f,
            SierokarteIntervalSeconds: 70,
            SierokarteMaxPerItem: 2,
            SierokarteBonusVisits: 2,
            HistoriathFirstSeconds: 105,
            HistoriathIntervalSeconds: 70,
            HistoriathBonusVisits: 2,
            RolanAnchorElapsedSeconds: 540,
            RolanPhase2UnlockElapsedSeconds: 780,
            RolanCadenceStartElapsedSeconds: 635,
            RolanCadenceIntervalSeconds: 70,
            RolanMaxExPerVisit: 2,
            RolanMaxRollsPerVisit: 16),
        new DifficultySpec(
            Id: QuestDifficulty.Ultimate,
            Name: "Ultimate",
            Tagline: "Cataclysmic onslaught. Maximum merchant access.",
            UnlockRequirementText: "Clear Insanity to unlock",
            EnemyHpMultiplier: 5.00f,
            EnemyDamageMultiplier: 2.50f,
            EnemyCoolTimeRate: 2.25f,
            ExtraMobAttackTokens: 26,
            RewardsMultiplier: 3.50f,
            SierokarteIntervalSeconds: 55,
            SierokarteMaxPerItem: 3,
            SierokarteBonusVisits: 3,
            HistoriathFirstSeconds: 82,
            HistoriathIntervalSeconds: 55,
            HistoriathBonusVisits: 3,
            RolanAnchorElapsedSeconds: 360,
            RolanPhase2UnlockElapsedSeconds: 600,
            RolanCadenceStartElapsedSeconds: 440,
            RolanCadenceIntervalSeconds: 55,
            RolanMaxExPerVisit: 2,
            RolanMaxRollsPerVisit: 24),
    ];

    private static readonly DifficultySpec[] HyperAll = BuildHyperAll();

    public static DifficultySpec Get(QuestDifficulty difficulty) => Get(difficulty, hyper: false);

    public static DifficultySpec Get(QuestDifficulty difficulty, bool hyper)
    {
        int index = Math.Clamp((int)difficulty, 0, Count - 1);
        return hyper ? HyperAll[index] : All[index];
    }

    private static DifficultySpec[] BuildHyperAll()
    {
        var hyper = new DifficultySpec[Count];
        for (int i = 0; i < Count; i++)
        {
            var b = All[i];
            int c = HyperMode.CycleSeconds(b.Id);
            int sieroOffset = HyperMode.SierokarteOffsetSeconds(c);
            int histOffset = HyperMode.HistoriathOffsetSeconds(c);
            int rolanOffset = HyperMode.RolanOffsetSeconds(c);
            hyper[i] = b with
            {
                Tagline = "15-minute Hyper trial: twice the pace, same seven bosses.",
                EnemyDamageMultiplier = b.EnemyDamageMultiplier * HyperMode.EnemyDamageMultiplier,
                EnemyCoolTimeRate = b.EnemyCoolTimeRate * HyperMode.EnemyCooldownRateMultiplier,
                SierokarteIntervalSeconds = c,
                SierokarteBonusVisits = b.SierokarteBonusVisits + 1,
                // Cycle k (k = 1, 2, ...) slots: Sierokarte k*C + 0, Historiath k*C + C/3, Rolan k*C + 2C/3.
                HistoriathFirstSeconds = c + histOffset,
                HistoriathIntervalSeconds = c,
                HistoriathBonusVisits = b.HistoriathBonusVisits + 1,
                RolanAnchorElapsedSeconds = HyperMode.RolanAnchorSeconds(b.Id, b.RolanAnchorElapsedSeconds),
                RolanPhase2UnlockElapsedSeconds = b.RolanPhase2UnlockElapsedSeconds / 2,
                RolanCadenceStartElapsedSeconds = c + rolanOffset + sieroOffset,
                RolanCadenceIntervalSeconds = c,
                MerchantStaySeconds = HyperMode.MerchantStaySeconds,
                IsHyper = true,
            };
        }
        return hyper;
    }

    public static bool IsUnlocked(QuestDifficulty difficulty, int highestUnlocked, bool enforceUnlocks) =>
        !enforceUnlocks || (int)difficulty <= Math.Clamp(highestUnlocked, 0, Count - 1);

    public static long RolanPhase2UnlockTick(DifficultySpec spec, int durationSeconds)
    {
        int safeDuration = Math.Max(1, durationSeconds);
        if (spec.IsHyper)
            return spec.RolanPhase2UnlockElapsedSeconds * (long)RunDirector.TicksPerSecond * safeDuration / HyperMode.RunDurationSeconds;
        if (spec.Id != QuestDifficulty.Standard)
        {
            if (safeDuration >= 1800)
                return spec.RolanPhase2UnlockElapsedSeconds * (long)RunDirector.TicksPerSecond;
            return (1800L - (1800L - spec.RolanPhase2UnlockElapsedSeconds) * safeDuration / 1800L) * RunDirector.TicksPerSecond;
        }
        return Math.Max(0, (safeDuration * RunDirector.TicksPerSecond) - RolanCatalog.Phase2UnlockRemainingSeconds * RunDirector.TicksPerSecond + 1);
    }

    public static bool IsRolanPhase2Unlocked(DifficultySpec spec, int activeTicks, int durationSeconds)
    {
        if (spec.IsHyper)
            return activeTicks >= RolanPhase2UnlockTick(spec, durationSeconds);
        if (spec.Id == QuestDifficulty.Standard)
            return RolanCatalog.IsPhase2Unlocked(activeTicks, durationSeconds);
        if (durationSeconds >= 1800)
            return activeTicks >= spec.RolanPhase2UnlockElapsedSeconds * RunDirector.TicksPerSecond;
        // Shorter custom runs scale the remaining-time window proportionally to run length.
        long totalTicks = Math.Max(1, durationSeconds) * (long)RunDirector.TicksPerSecond;
        long remainingTicks = totalTicks - activeTicks;
        long unlockRemainingTicks = (1800L - spec.RolanPhase2UnlockElapsedSeconds) * RunDirector.TicksPerSecond;
        return remainingTicks * 1800L < unlockRemainingTicks * Math.Max(1, durationSeconds);
    }
}
