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
    int RolanMaxRollsPerVisit);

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
            RolanMaxExPerVisit: 2,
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
            RolanMaxExPerVisit: 3,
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
            RolanMaxExPerVisit: 4,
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
            RolanMaxExPerVisit: 6,
            RolanMaxRollsPerVisit: 24),
    ];

    public static DifficultySpec Get(QuestDifficulty difficulty)
    {
        int index = Math.Clamp((int)difficulty, 0, Count - 1);
        return All[index];
    }

    public static bool IsUnlocked(QuestDifficulty difficulty, int highestUnlocked, bool enforceUnlocks) =>
        !enforceUnlocks || (int)difficulty <= Math.Clamp(highestUnlocked, 0, Count - 1);

    public static bool IsRolanPhase2Unlocked(DifficultySpec spec, int activeTicks, int durationSeconds)
    {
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
