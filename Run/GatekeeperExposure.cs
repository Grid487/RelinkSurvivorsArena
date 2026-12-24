namespace ChaosSurvivors;

internal readonly record struct GatekeeperExposure(int Stacks, long ExpiresAt)
{
    public const int PercentPerStack = 8;
    public const int MaxStacks = 10;
    public const int DurationSeconds = 8;
    public static string EffectText => $"+{PercentPerStack}% per hit (max +{PercentPerStack * MaxStacks}%, {DurationSeconds}s)";

    public int StacksAt(long now) => now < ExpiresAt ? Stacks : 0;

    public GatekeeperExposure OnHit(long now, long timeUnitsPerSecond) =>
        new(Math.Min(StacksAt(now) + 1, MaxStacks), now + DurationSeconds * timeUnitsPerSecond);

    public static ulong ScaleDamage(ulong damage, int stacks)
    {
        if (damage >= int.MaxValue) return damage;
        return Math.Min((ulong)int.MaxValue, (damage * (uint)(100 + PercentPerStack * stacks) + 50) / 100);
    }
}

/// <summary>
/// Unified per-enemy vulnerability pool combining <see cref="GatekeeperExposure"/> (+8%/stack, max +80%)
/// and Rolan <c>Rending Mark</c> (+4%..+10%/stack, max 6 stacks, 0.6s per-target per-spell ICD, 6.0s refresh)
/// under a hard combined ceiling of +120% Enemy Damage Taken (2.20x), clamped safely against <see cref="int.MaxValue"/>.
/// </summary>
internal sealed class EnemyVulnerabilityBucket
{
    public const int MaxCombinedVulnerabilityPercent = 120;

    private struct SourceStack
    {
        public int Stacks;
        public int PercentPerStack;
        public long ExpiresAt;
        public long NextAllowedAt;
    }

    private GatekeeperExposure _gatekeeper;
    private Dictionary<int, SourceStack>? _sources;

    public int GatekeeperStacksAt(long now) => _gatekeeper.StacksAt(now);

    public void AddGatekeeperHit(long now, long timeUnitsPerSecond) =>
        _gatekeeper = _gatekeeper.OnHit(now, timeUnitsPerSecond);

    public bool AddVulnerabilityHit(
        int sourceId,
        int percentPerStack,
        int maxStacks,
        double durationSeconds,
        double icdSeconds,
        long now,
        long timeUnitsPerSecond)
    {
        if (percentPerStack <= 0 || maxStacks <= 0 || durationSeconds <= 0)
            return false;
        _sources ??= new Dictionary<int, SourceStack>(4);
        _sources.TryGetValue(sourceId, out var entry);
        if (icdSeconds > 0 && now < entry.NextAllowedAt)
            return false;
        int curStacks = now < entry.ExpiresAt ? entry.Stacks : 0;
        entry.Stacks = Math.Min(curStacks + 1, maxStacks);
        entry.PercentPerStack = Math.Max(entry.PercentPerStack, percentPerStack);
        entry.ExpiresAt = now + (long)Math.Round(durationSeconds * timeUnitsPerSecond);
        entry.NextAllowedAt = icdSeconds > 0 ? now + (long)Math.Round(icdSeconds * timeUnitsPerSecond) : now;
        _sources[sourceId] = entry;
        return true;
    }

    public int TotalVulnerabilityPercentAt(long now)
    {
        int total = _gatekeeper.StacksAt(now) * GatekeeperExposure.PercentPerStack;
        if (_sources is not null)
        {
            foreach (var entry in _sources.Values)
            {
                if (now < entry.ExpiresAt && entry.Stacks > 0 && entry.PercentPerStack > 0)
                    total += entry.Stacks * entry.PercentPerStack;
            }
        }
        return Math.Clamp(total, 0, MaxCombinedVulnerabilityPercent);
    }

    public ulong ScaleDamageAt(ulong damage, long now) =>
        ScaleDamageByPercent(damage, TotalVulnerabilityPercentAt(now));

    public static ulong ScaleDamageByPercent(ulong damage, int vulnerabilityPercent)
    {
        if (damage == 0 || vulnerabilityPercent <= 0)
            return damage;
        int clampedPct = Math.Clamp(vulnerabilityPercent, 0, MaxCombinedVulnerabilityPercent);
        if (damage >= int.MaxValue)
            return damage;
        ulong numerator;
        try
        {
            numerator = checked(damage * (uint)(100 + clampedPct) + 50UL);
        }
        catch (OverflowException)
        {
            return (ulong)int.MaxValue;
        }
        return Math.Min((ulong)int.MaxValue, numerator / 100UL);
    }
}
