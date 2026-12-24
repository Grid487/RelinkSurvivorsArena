namespace ChaosSurvivors;

/// <summary>
/// Pure state machine for the Survivors Fever meter: charges from kills, ignites at full charge for a
/// timed haste/gold window, then recovers before slowly decaying while idle.
/// </summary>
internal sealed class FeverState
{
    public const float MeterMax = 100f;
    public const float DefaultDurationSeconds = 15f;
    public const float RecoveryCooldownSeconds = 6f;
    public const float IdleGraceSeconds = 3f;
    public const float DecayPerSecond = 2.0f;
    public const float MobKillGain = 0.35f;
    public const float BossKillGain = 15f;
    public const float MimicKillGain = 25f;
    public const float SpellHasteFactor = 1.20f;
    public const float MobGoldMultiplier = 1.30f;

    public float Meter { get; private set; }
    public bool IsActive { get; private set; }
    public float RemainingSeconds { get; private set; }
    public float RecoverySeconds { get; private set; }
    public int FeverCount { get; private set; }
    public bool JustIgnited { get; private set; }
    private float _idleSeconds;

    public float SpellCooldownMultiplier => IsActive ? 1f / SpellHasteFactor : 1f;
    public double MobGoldFactor => IsActive ? MobGoldMultiplier : 1.0;

    public void Reset()
    {
        Meter = 0f;
        IsActive = false;
        RemainingSeconds = 0f;
        RecoverySeconds = 0f;
        FeverCount = 0;
        JustIgnited = false;
        _idleSeconds = 0f;
    }

    public void AddCharge(float amount)
    {
        if (amount <= 0f) return;
        _idleSeconds = 0f;
        if (IsActive || RecoverySeconds > 0f) return;
        Meter = Math.Min(MeterMax, Meter + amount);
        if (Meter >= MeterMax)
            Ignite(DefaultDurationSeconds);
    }

    public void ForceIgnite(float durationSeconds = DefaultDurationSeconds)
    {
        bool wasActive = IsActive;
        IsActive = true;
        RemainingSeconds = Math.Max(RemainingSeconds, durationSeconds);
        Meter = MeterMax;
        RecoverySeconds = 0f;
        _idleSeconds = 0f;
        if (!wasActive)
        {
            FeverCount++;
            JustIgnited = true;
        }
    }

    public void Step(double dtSeconds)
    {
        JustIgnited = false;
        float dt = double.IsFinite(dtSeconds) ? (float)Math.Clamp(dtSeconds, 0.0, 0.5) : 0f;
        if (IsActive)
        {
            RemainingSeconds -= dt;
            if (RemainingSeconds <= 0f)
            {
                IsActive = false;
                RemainingSeconds = 0f;
                Meter = 0f;
                RecoverySeconds = RecoveryCooldownSeconds;
            }
            return;
        }

        if (RecoverySeconds > 0f)
        {
            RecoverySeconds = Math.Max(0f, RecoverySeconds - dt);
            return;
        }

        _idleSeconds += dt;
        if (_idleSeconds >= IdleGraceSeconds)
            Meter = Math.Max(0f, Meter - DecayPerSecond * dt);
    }

    private void Ignite(float durationSeconds)
    {
        IsActive = true;
        RemainingSeconds = Math.Max(0f, durationSeconds);
        Meter = MeterMax;
        RecoverySeconds = 0f;
        _idleSeconds = 0f;
        FeverCount++;
        JustIgnited = true;
    }
}
