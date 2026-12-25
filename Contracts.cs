using System.Numerics;

namespace ChaosSurvivors;

internal readonly record struct ActorKey(nint Object, nint Generation);
internal readonly record struct ActorSample(Vector3 Position, long HitPoints, long MaxHitPoints = 1);
internal readonly record struct PartyPassiveStats(
    float MightBonus,
    float DamageCapBonus,
    float MaxHpBonus,
    float ArmorBonus,
    float CritRateBonus,
    float CritDamageBonus,
    float RecoveryPerSecond,
    float AbilityCooldownReductionBonus = 0f,
    float SbaGainBonus = 0f,
    float SbaDamageBonus = 0f,
    float SkillDamageBonus = 0f,
    float SkillCapBonus = 0f,
    float SummonDamageBonus = 0f,
    float MulticastChanceBonus = 0f,
    float NormalAttackDamageBonus = 0f);

internal readonly record struct PartyMemberInfo(
    int Slot,
    string Name,
    Vector3 Position,
    int Attack,
    long HitPoints,
    long MaxHitPoints,
    bool Alive,
    uint HeroObjectId = 0);

internal enum CombatEventKind { Hit, CritHit, SkillHit, SbaHit, Damaged }

/// <summary>
/// PE-verified Relink 2.0.6 universal player status IDs (<c>BehaviorPlayerBase+0xae0 ExStatus</c>,
/// factory table <c>0x145abb980</c>). Every entry is BehaviorPlayerBase-safe across all 29 heroes
/// (and playable bosses) and renders its authentic native icon + timer under the healthbar.
/// </summary>
internal enum NativePlayerStatusKind
{
    AttackUp = 0,         // StatusAttackBuff (0): ATK UP (fraction)
    DefUp = 1,            // StatusDeffenceBuff (1): DEF UP (fraction)
    DmgCut = 4,           // StatusDamageCutBuff (4): DMG Cut (fraction)
    Regen = 5,            // StatusRegeneBuff (5): Regen HoT (fraction)
    SuppDmg = 7,          // StatusDoubleAttackBuff (7): Supplementary DMG (fraction)
    StoutHeart = 8,       // StatusHyperArmorBuff (8): Stout Heart super-armor
    MirrorImage = 9,      // StatusIllusionBuff (9): Mirror Image dodge charges
    Veil = 17,            // StatusVeil (17): Veil ailment immunity
    Drain = 18,           // StatusDrainAttackBuff (18): Drain lifesteal (fraction)
    CritRateUp = 23,      // StatusCriticalRateBuff (23): Crit Rate UP (fraction)
    Phantasmagoria = 33,  // StatusPhantasmaGoria (33): Cagliostro Phantasmagoria
    Barrier = 41,         // StatusBarrier (41): Barrier HP shield (flat HP)
    AmplifyDmg = 42,      // StatusAmplifyDamageBuff (42): Amplify DMG (fraction)
    DamageCapUp = 56,     // StatusDamageLimitBuff (56): DMG Cap UP (fraction)
    SkillDmgUp = 84,      // StatusAbilityAttackBuff (84): Skill DMG UP (fraction)
}

internal readonly record struct CombatEvent(
    int PartySlot,
    CombatEventKind Kind,
    Vector3 MemberPosition,
    Vector3 TargetPosition,
    int Amount,
    bool IsCrit = false,
    uint AttackFlags = 0);

internal readonly record struct PlayerBuildStats(
    int Attack,
    float CritRate,
    float CritDamage,
    float SkillDamageBonus,
    float SkillCapBonus,
    float NormalCapBonus,
    float OvermasteryBonus,
    float SupplementaryChance);

internal readonly record struct PartyMemberRuntimeMods(
    float DefBonus = 0f,
    float DefCapCeiling = 65f,
    float SkillCdrBonus = 0f,
    float SkillCapBonus = 0f,
    float SbaGainBonus = 0f,
    float CritRateBonus = 0f,
    float CritDamageBonus = 0f,
    float NormalPostCapBonusPercent = 0f,
    float SkillPostCapBonusPercent = 0f,
    float SbaPostCapBonusPercent = 0f,
    float IncomingDamageReductionFraction = 0f,
    float BulwarkChancePercent = 0f,
    float BulwarkReductionFraction = 0f,
    int BulwarkCooldownTicks = 0,
    float ChargedPostCapBonusPercent = 0f,
    float FinisherPostCapBonusPercent = 0f,
    float RangedPostCapBonusPercent = 0f,
    float LinkPostCapBonusPercent = 0f,
    float NormalCapBonus = 0f,
    float SbaCapBonus = 0f,
    float SummonDamageBonusPercent = 0f,
    bool EugenChargedTriShot = false,
    int TweyenMultilockExtraArrows = 0,
    bool AutoPerfectTiming = false,
    bool IoFastCharge = false,
    float PostCapDamageBonusPercent = 0f,
    bool HasRolanAegisReflect = false,
    bool HasRolanSecondWind = false,
    float RolanShieldFraction = 0f);

/// <summary>
/// Suppresses confirm keys/buttons (<c>Enter</c>, <c>Space</c>, <c>MouseLeft</c>, gamepad <c>A</c>)
/// that were already held when the Hub opened from the native ESC Main Menu until each one is released.
/// </summary>
internal struct OpeningConfirmGuard
{
    public const int Enter = 1 << 0;
    public const int Space = 1 << 1;
    public const int MouseLeft = 1 << 2;
    public const int PadA = 1 << 3;

    private int _heldMask;

    public readonly bool IsActive => _heldMask != 0;
    public readonly bool IsSuppressed(int mask) => (_heldMask & mask) != 0;
    public void Arm(int currentlyHeldMask) => _heldMask = currentlyHeldMask;
    public void Clear() => _heldMask = 0;

    public int Update(int currentlyHeldMask)
    {
        _heldMask &= currentlyHeldMask;
        return _heldMask;
    }

    /// <summary>
    /// Right-clicking inside the Town Hub acts identically to <c>Esc</c> (returning to the native ESC Main Menu)
    /// only when the Hub was opened from the native ESC Main Menu—never when opened via <c>F4</c> or outside the viewport.
    /// </summary>
    public static bool ShouldRightClickCloseTownHub(
        bool town,
        bool hasTownHub,
        bool openedFromNativeMenu,
        bool rightClickPressed,
        Vector2 mousePos,
        Vector2 displaySize) =>
        town && hasTownHub && openedFromNativeMenu && rightClickPressed &&
        displaySize.X > 0f && displaySize.Y > 0f &&
        mousePos.X >= 0f && mousePos.Y >= 0f &&
        mousePos.X <= displaySize.X && mousePos.Y <= displaySize.Y;
}

internal readonly record struct GameFrame(
    bool InQuest,
    bool Ready,
    bool CombatAllowed,
    bool PermanentDefeat,
    Vector3 PlayerPosition,
    int PlayerAttack,
    int PartyCount = 1,
    bool CanOpenMeta = false,
    int? NativeTimerRaw = null,
    byte? NativeTimerFlag = null,
    PlayerBuildStats Build = default,
    bool SummonsRefreshed = false,
    PartyMemberInfo[]? PartyMembers = null,
    long NativeRupies = 0,
    bool HasNativeRupies = false,
    string LocationName = "",
    bool IsTraining = false,
    bool SummonActive = false,
    long NativeMsp = 0,
    bool HasNativeMsp = false,
    // In town after ordering at the Quest Counter: the difficulty selector may open even over the game's own menu.
    bool CanPickDifficulty = false,
    bool NativeMenuOpen = false,
    // True only when the root ESC Main Menu (ControllerPauseTop, not a submenu) is open in offline town.
    bool EscMainMenuOpen = false);

internal enum SpawnStatus { Waiting, Spawned, Rejected }

internal enum TreasureChestVisualState { Unavailable, Pending, Ready, Opening }

// Stage and placement callbacks run on the same game thread. A ticket acknowledges
// the actual native VFX start, not merely the queued spawn request.
internal enum SpellVisualState { Pending, Started, Unavailable }
internal sealed class SpellVisualTicket
{
    public SpellVisualState State { get; set; }
    public bool ImpactRequested { get; set; }
    public Vector3? TrackedPosition { get; set; }
}

internal struct FrozenTimerClock
{
    private long _lastTimestamp;
    private bool _wasFrozen;

    public void Reset()
    {
        _lastTimestamp = 0;
        _wasFrozen = false;
    }

    public long Advance(long now, bool frozen)
    {
        long elapsed = _lastTimestamp == 0 ? 0 : Math.Max(0, now - _lastTimestamp);
        _lastTimestamp = now;
        long shift = elapsed > 0 && (frozen || _wasFrozen) ? elapsed : 0;
        _wasFrozen = frozen;
        return shift;
    }
}

internal static class CritOverflow
{
    public const float MaxExcessPercent = 2000f;
    // Matches DamagePopup's 999,999,999 display ceiling (0x3b9ac9ff) and leaves >2.14x headroom for
    // DamageApply's pre-vt[21] vt[20] multiplier (which does not update HitParam+0xd4) and post-vt[21]
    // vt[22] / HitParam+0x154 multipliers so vcvttss2si never overflows int32 into a 1-damage clamp.
    public const double MaxSafeNativeDamage = 999_999_999.0;
    // HitParam+0xec bits 44 (0x1000) & 60 (0x10000000): fixed/direct-damage hits skipped by ExPlAttack::vt[21] (0x1409c3c6e).
    public const uint HitSkipPostCapMask = 0x10001000u;
    // HitParam+0xf0 attack category flags (PE-verified in CalcDamageMult 0x141f43e80 & ExPlAttack::vt[11] 0x1409c205d).
    public const uint HitChargedAttackFlag = 0x00000002u; // bit 1: Charged Attack (TXT_SKILL_008_00)
    public const uint HitRangedAttackFlag = 0x00000008u;  // bit 3: Ranged Attack (TXT_SKILL_018_00)
    public const uint HitComboFinisherFlag = 0x00000020u; // bit 5: Combo Finisher (TXT_SKILL_017_00)
    public const uint HitThrowAttackFlag = 0x00000040u;   // bit 6: Throw Attack (TXT_SKILL_012_00)
    public const uint HitSkillAttackFlag = 0x00010000u;   // bit 16: Character Skill (TXT_SKILL_083_00)
    public const uint HitLinkAttackFlag = 0x00020000u;    // bit 17: Link Attack (TXT_SKILL_009_00)
    public const uint HitSbaAttackFlag = 0x00040000u;     // bit 18: Skybound Art (SBA)
    public static bool IsNormalWeaponHit(uint attackTypeFlags) =>
        (attackTypeFlags & (HitChargedAttackFlag | HitThrowAttackFlag | HitSkillAttackFlag | HitLinkAttackFlag | HitSbaAttackFlag)) == 0;

    public const float MaxSbaBonusPercent = 2000f;
    public const float MaxSkillBonusPercent = 2000f;
    public const float MaxSummonBonusPercent = 4000f;
    public const float MaxCombinedTypeBonusPercent = 1200f;
    // Effectively uncapped Crit Damage bonus fraction (e.g., 1.20 = +120% crit dmg => 2.20x post-cap);
    // bounded only by finite-float sanity while MaxSafeNativeDamage protects native int32 conversion.
    public const float MaxCritDamageFraction = 100f;

    public static float ExcessPercent(float totalCritRatePercent) =>
        float.IsFinite(totalCritRatePercent) && totalCritRatePercent > 100f
            ? Math.Clamp(totalCritRatePercent - 100f, 0f, MaxExcessPercent)
            : 0f;

    public static double PostCapMultiplier(float totalCritRatePercent) =>
        1.0 + ExcessPercent(totalCritRatePercent) / 100.0;

    public static float ComputeSummonPostCapMultiplier(float originalMult, float summonDamageBonusPercent)
    {
        if (!float.IsFinite(originalMult) || originalMult <= 0f ||
            !float.IsFinite(summonDamageBonusPercent) || summonDamageBonusPercent <= 0f)
            return originalMult;
        float clamped = Math.Clamp(summonDamageBonusPercent, 0f, MaxSummonBonusPercent);
        return (float)((double)originalMult * (1.0 + clamped / 100.0));
    }

    public static float ComputeNativePostCapMultiplier(
        float originalMult,
        byte isCrit,
        float critRateFraction,
        int postCapDamage,
        uint hitFlagsHi = 0,
        uint attackTypeFlags = 0,
        float sbaDamageBonusPercent = 0f,
        float critDamageFraction = 0f,
        float skillDamageBonusPercent = 0f,
        float normalDamageBonusPercent = 0f,
        float chargedDamageBonusPercent = 0f,
        float finisherDamageBonusPercent = 0f,
        float rangedDamageBonusPercent = 0f,
        float linkDamageBonusPercent = 0f)
    {
        if (!float.IsFinite(originalMult) || originalMult <= 0f ||
            (hitFlagsHi & HitSkipPostCapMask) != 0)
            return originalMult;

        double bonusFactor = 1.0;
        if (isCrit != 0 && float.IsFinite(critDamageFraction) && critDamageFraction > 0f)
        {
            float critDmg = Math.Clamp(critDamageFraction, 0f, MaxCritDamageFraction);
            bonusFactor *= 1.0 + critDmg;
        }
        if (isCrit != 0 && float.IsFinite(critRateFraction) && critRateFraction > 1.0f)
        {
            float excessFrac = Math.Clamp(critRateFraction - 1.0f, 0f, MaxExcessPercent / 100f);
            bonusFactor *= 1.0 + excessFrac;
        }

        double typeBonusPct = 0.0;
        if ((attackTypeFlags & HitSbaAttackFlag) != 0)
        {
            if (float.IsFinite(sbaDamageBonusPercent) && sbaDamageBonusPercent > 0f)
                typeBonusPct += Math.Clamp(sbaDamageBonusPercent, 0f, MaxSbaBonusPercent);
        }
        else if ((attackTypeFlags & HitSkillAttackFlag) != 0)
        {
            if (float.IsFinite(skillDamageBonusPercent) && skillDamageBonusPercent > 0f)
                typeBonusPct += Math.Clamp(skillDamageBonusPercent, 0f, MaxSkillBonusPercent);
        }
        else
        {
            if (float.IsFinite(normalDamageBonusPercent) && normalDamageBonusPercent > 0f)
                typeBonusPct += Math.Clamp(normalDamageBonusPercent, 0f, MaxSkillBonusPercent);
        }

        bool hasSubType = false;
        if ((attackTypeFlags & HitChargedAttackFlag) != 0 &&
            float.IsFinite(chargedDamageBonusPercent) && chargedDamageBonusPercent > 0f)
        {
            typeBonusPct += Math.Clamp(chargedDamageBonusPercent, 0f, MaxCombinedTypeBonusPercent);
            hasSubType = true;
        }
        if ((attackTypeFlags & HitComboFinisherFlag) != 0 &&
            float.IsFinite(finisherDamageBonusPercent) && finisherDamageBonusPercent > 0f)
        {
            typeBonusPct += Math.Clamp(finisherDamageBonusPercent, 0f, MaxCombinedTypeBonusPercent);
            hasSubType = true;
        }
        if ((attackTypeFlags & HitRangedAttackFlag) != 0 &&
            float.IsFinite(rangedDamageBonusPercent) && rangedDamageBonusPercent > 0f)
        {
            typeBonusPct += Math.Clamp(rangedDamageBonusPercent, 0f, MaxCombinedTypeBonusPercent);
            hasSubType = true;
        }
        if ((attackTypeFlags & HitLinkAttackFlag) != 0 &&
            float.IsFinite(linkDamageBonusPercent) && linkDamageBonusPercent > 0f)
        {
            typeBonusPct += Math.Clamp(linkDamageBonusPercent, 0f, MaxCombinedTypeBonusPercent);
            hasSubType = true;
        }

        if (typeBonusPct > 0.0)
        {
            double cap = hasSubType ? MaxCombinedTypeBonusPercent : MaxSbaBonusPercent;
            if (typeBonusPct > cap) typeBonusPct = cap;
            bonusFactor *= 1.0 + typeBonusPct / 100.0;
        }
        if (bonusFactor <= 1.0)
            return originalMult;

        double combined = (double)originalMult * bonusFactor;
        if (postCapDamage > 0)
        {
            float postCapF = postCapDamage;
            float candidate = (float)combined;
            if ((double)postCapDamage * candidate > MaxSafeNativeDamage ||
                (double)(postCapF * candidate) > MaxSafeNativeDamage)
            {
                float clamped = (float)Math.Max((double)originalMult, MaxSafeNativeDamage / postCapDamage);
                while (clamped > originalMult &&
                    ((double)postCapDamage * clamped > MaxSafeNativeDamage ||
                     (double)(postCapF * clamped) > MaxSafeNativeDamage))
                    clamped = MathF.BitDecrement(clamped);
                return clamped;
            }
            return candidate;
        }
        return (float)combined;
    }

    public static float ApplyMultiplicativeCap(float baseAndSurvivorsCapPct, float masteryCapBonusPct)
    {
        float basePct = float.IsFinite(baseAndSurvivorsCapPct) ? Math.Max(0f, baseAndSurvivorsCapPct) : 0f;
        float masteryPct = float.IsFinite(masteryCapBonusPct) ? Math.Max(0f, masteryCapBonusPct) : 0f;
        if (masteryPct <= 0f) return basePct;
        return Math.Min(50_000f, (100f + basePct) * (1f + masteryPct / 100f) - 100f);
    }
}

internal static class SummonRefreshLogic
{
    // Relink 2.0.6 SummonGauge thresholds are [1500, 1500, 1500] (3 stocks max).
    // 50% charge pace in Chaos Survivors arena: 60s per full passive stock (~25 pts/s at 1500)
    // and 0.5x scaling on native SummonGauge::AddPoint combat charge gains.
    public const float ChargeRateScale = 0.5f;
    public const float SecondsPerStock = 60.0f;
    public const float MaxStepSeconds = 0.1f;

    // Verified from CheckSummonEnd@quest@stage (0x1432196b0): state at SummonManager+0x3e4 is active in 2..6.
    public static bool IsSummonActive(int summonState) => (uint)(summonState - 2) <= 4u;

    public static float ScaleNativeChargeDelta(float delta) =>
        float.IsFinite(delta) && delta > 0f ? delta * ChargeRateScale : delta;

    public static float ComputePassiveGaugeDelta(
        double dtSeconds,
        float stockThreshold,
        int currentStock,
        int maxStock,
        bool summonActive)
    {
        if (summonActive || maxStock <= 0 || currentStock >= maxStock ||
            !double.IsFinite(dtSeconds) || dtSeconds <= 0 ||
            !float.IsFinite(stockThreshold) || stockThreshold <= 0f)
            return 0f;
        float step = Math.Min((float)dtSeconds, MaxStepSeconds);
        return step * (stockThreshold / SecondsPerStock);
    }

    // Refresh all summon slots (matching Conflux ResetSummonInfoInSerialBossBattle / SetupEquippedSlot)
    // once every equipped summon slot is marked used AND no summon is currently active on the field.
    public static bool ShouldRefreshAllSummons(int equippedMask, int usedMask, bool summonActive)
    {
        int equipped = equippedMask & 0xF;
        if (summonActive || equipped == 0)
            return false;
        return (usedMask & equipped) == equipped;
    }
}

/// <summary>
/// Pure timing and animation curve helper for the in-combat level-up card reveal.
/// Mouse hover and click inputs stay locked until <see cref="IsMouseReady"/> becomes true so rapid LMB
/// attack mashing cannot accidentally pick an upgrade the instant a level-up triggers.
/// </summary>
internal static class UpgradeRevealTiming
{
    public const float BackdropFadeSeconds = 0.16f;
    public const float CardStartOffsetSeconds = 0.08f;
    public const float CardStaggerSeconds = 0.11f;
    public const float CardFlipDurationSeconds = 0.34f;
    public const float PostFlipSettleSeconds = 0.08f;

    public static float TotalRevealDuration(int cardCount)
    {
        var count = Math.Clamp(cardCount, 1, 6);
        return CardStartOffsetSeconds + (count - 1) * CardStaggerSeconds + CardFlipDurationSeconds + PostFlipSettleSeconds;
    }

    public static bool IsMouseReady(bool town, float elapsedSeconds, int cardCount) =>
        town || elapsedSeconds >= TotalRevealDuration(cardCount);

    public static float RevealFraction(bool town, float elapsedSeconds, int cardCount)
    {
        if (town) return 1f;
        var total = TotalRevealDuration(cardCount);
        return total > 0f ? Math.Clamp(elapsedSeconds / total, 0f, 1f) : 1f;
    }

    public static float CardLeadAlpha(bool town, float elapsedSeconds, int cardIndex)
    {
        if (town) return 1f;
        var start = CardStartOffsetSeconds + Math.Max(0, cardIndex) * CardStaggerSeconds;
        return Math.Clamp((elapsedSeconds - (start - 0.06f)) / 0.08f, 0f, 1f);
    }

    public static float CardProgress(bool town, float elapsedSeconds, int cardIndex)
    {
        if (town) return 1f;
        var start = CardStartOffsetSeconds + Math.Max(0, cardIndex) * CardStaggerSeconds;
        return Math.Clamp((elapsedSeconds - start) / CardFlipDurationSeconds, 0f, 1f);
    }

    public static void EvaluateCardFlip(float progress, out float scaleX, out bool showFace, out float riseFraction, out float shimmer)
    {
        var t = Math.Clamp(progress, 0f, 1f);
        var inv = 1f - t;
        riseFraction = inv * inv * inv;

        if (t < 0.45f)
        {
            var u = t / 0.45f;
            scaleX = Math.Clamp(1f - u * u, 0.02f, 1f);
            showFace = false;
            shimmer = u * 0.35f;
        }
        else
        {
            var u = (t - 0.45f) / 0.55f;
            var invU = 1f - u;
            scaleX = Math.Clamp(1f - invU * invU * invU, 0.02f, 1f);
            showFace = true;
            shimmer = MathF.Sin(u * MathF.PI) * (1f - u * 0.35f);
        }
    }
}

/// <summary>
/// Resolves the player HUD max-HP denominator (<c>PlayerMaxHpFormula</c> at <c>0x140bccd40</c>) from
/// live <c>ExHp+0x18</c>, paces Vitality/Meta regen into discrete pulses, and preserves in-flight
/// <c>ui::component::Gauge</c> tweens so <c>Tween::Update</c> (<c>0x140787750</c>, which evaluates
/// <c>t = (elapsed - delay) / duration</c> before incrementing <c>elapsed += dt</c>) never freezes
/// the green HP bar at a stale snapshot under continuous healing or rapid multi-hit damage.
/// </summary>
internal static class HealthBarRatio
{
    // ControllerPlParameter01::UpdateHpBarHeal (0x14260bee0) uses a 0.25s delay + 0.25s tween (0.50s total),
    // and UpdateHpBarDamage (0x14260c030) uses a 0.25s green drop + 0.25s red trail delay (0.50s total).
    // Pulsing custom regen every 0.75s (with a 0.55s post-damage grace pause) matches native Relink HoT cadence
    // while preserving 100% of accumulated HP/s.
    public const double RegenPulseIntervalSeconds = 0.75;
    public const double DamageRegenGraceSeconds = 0.55;

    public static int ResolveMaxHp(int formulaMaxHp, ulong liveExHpMax)
    {
        // BehaviorPlayerBase constructor (0x140982351) initializes ExHp+0x18 to 1 before UpdatePlayerMaxHp
        // (0x1409e7920) calls PlayerMaxHpFormula (0x140bccd40). Never return that uninitialized 1 when the
        // formula computes a real max HP, or UpdatePlayerMaxHp will overwrite both HP and Max HP to 1.
        if (liveExHpMax > 1)
            return (int)Math.Min(liveExHpMax, int.MaxValue);
        return Math.Max(1, formulaMaxHp);
    }

    public static ulong StepRegenPulse(
        ulong curHp,
        ulong maxHp,
        float recoveryPerSecond,
        double dtSeconds,
        ref double carry,
        ref double pulseTimer,
        ref double damageGraceTimer,
        ref ulong lastObservedHp)
    {
        if (curHp == 0 || maxHp == 0)
        {
            carry = 0;
            pulseTimer = 0;
            damageGraceTimer = 0;
            lastObservedHp = curHp;
            return 0;
        }

        if (lastObservedHp > 0 && curHp < lastObservedHp)
        {
            damageGraceTimer = Math.Max(damageGraceTimer, DamageRegenGraceSeconds);
            pulseTimer = 0;
        }

        if (curHp >= maxHp)
        {
            carry = 0;
            pulseTimer = 0;
            damageGraceTimer = 0;
            lastObservedHp = curHp;
            return 0;
        }

        if (!double.IsFinite(dtSeconds) || dtSeconds <= 0 ||
            !float.IsFinite(recoveryPerSecond) || recoveryPerSecond <= 0f)
        {
            lastObservedHp = curHp;
            return 0;
        }

        carry += maxHp * (double)recoveryPerSecond * dtSeconds;
        if (damageGraceTimer > 0)
        {
            damageGraceTimer = Math.Max(0, damageGraceTimer - dtSeconds);
            lastObservedHp = curHp;
            return 0;
        }

        pulseTimer += dtSeconds;
        if (pulseTimer < RegenPulseIntervalSeconds || carry < 1.0)
        {
            lastObservedHp = curHp;
            return 0;
        }

        pulseTimer = 0;
        var heal = (ulong)Math.Floor(carry);
        var missing = maxHp - curHp;
        if (heal > missing)
        {
            heal = missing;
            carry = 0;
        }
        else
        {
            carry -= heal;
        }
        lastObservedHp = curHp + heal;
        return heal;
    }

    public static bool CanPreserveActiveTween(byte active, float elapsed, float duration, float newTarget) =>
        active != 0 &&
        float.IsFinite(elapsed) && elapsed >= 0f &&
        float.IsFinite(duration) && duration > 0f &&
        float.IsFinite(newTarget);

    public static float ClampRatio(float ratio) =>
        float.IsFinite(ratio) ? Math.Clamp(ratio, 0f, 1f) : 0f;

    public static float MergeTweenDelay(float previousDelay, float freshDelay)
    {
        float prev = float.IsFinite(previousDelay) && previousDelay >= 0f ? previousDelay : 0f;
        float fresh = float.IsFinite(freshDelay) && freshDelay >= 0f ? freshDelay : 0f;
        return Math.Min(prev, fresh);
    }
}

/// <summary>
/// Pure animation timeline and phase evaluator for the Vampire Survivors-style treasure chest opening ceremony.
/// </summary>
internal static class TreasureRevealTiming
{
    public const float ChestDropSeconds = 0.28f;
    public const float ShakeEndSeconds = 0.85f;
    public const float BurstEndSeconds = 1.32f;
    public const float ItemStaggerSeconds = 0.40f;
    public const float ItemPopSeconds = 0.46f;
    public const float ItemLandFraction = 0.72f;
    public const float GoldRollDurationSeconds = 0.65f;
    public const float SkipMinElapsedSeconds = 0.35f;
    public const float ClaimGuardSeconds = 0.22f;

    public static float BurstStart(int tier) => tier >= 5 ? 1.05f : tier >= 3 ? 0.92f : 0.42f;
    public static float DropDuration(int tier) => tier >= 3 ? ChestDropSeconds : 0.22f;
    public static float ItemsStartOffset(int tier) => tier >= 3 ? 0.44f : 0.20f;
    public static float ItemsStart(int tier) => BurstStart(tier) + ItemsStartOffset(tier);
    public static float ItemPopDuration(int tier) => tier >= 3 ? ItemPopSeconds : 0.34f;
    public static float SkipMinSeconds(int tier) => tier >= 5 ? 0.45f : tier >= 3 ? 0.35f : 0.20f;
    public static float FakeoutCrackSecondsFor(int actualTier) => actualTier >= 5 ? 0.65f : actualTier >= 3 ? 0.45f : 0f;

    public static float ItemStartTime(int tier, int index) =>
        ItemsStart(tier) + Math.Max(0, index) * ItemStaggerSeconds;

    /// <summary>When a prize reaches full size on its card.</summary>
    public static float ItemLandTime(int tier, int index) => ItemStartTime(tier, index) + ItemPopDuration(tier) * ItemLandFraction;

    public static float FullRevealSeconds(int tier, int itemCount)
    {
        if (tier <= 1 && itemCount <= 1) return 1.15f;
        int count = Math.Max(1, itemCount);
        return ItemsStart(tier) + (count - 1) * ItemStaggerSeconds + ItemPopDuration(tier) + 0.20f;
    }

    public static bool CanSkip(float elapsedSeconds, int tier, int itemCount) =>
        elapsedSeconds >= SkipMinSeconds(tier) && elapsedSeconds < FullRevealSeconds(tier, itemCount);

    public static bool IsClaimReady(float elapsedSeconds, int tier, int itemCount) =>
        elapsedSeconds >= FullRevealSeconds(tier, itemCount) + ClaimGuardSeconds;

    public static float ShakeIntensity(float elapsedSeconds, int tier)
    {
        float burst = BurstStart(tier);
        float drop = DropDuration(tier);
        if (elapsedSeconds < drop || elapsedSeconds >= burst) return 0f;
        float u = (elapsedSeconds - drop) / Math.Max(0.01f, burst - drop);
        float mult = tier >= 5 ? 1.6f : tier >= 3 ? 1.3f : 1.0f;
        return u * u * mult;
    }

    public static float LidOpenFraction(float elapsedSeconds, int tier)
    {
        float burst = BurstStart(tier);
        if (elapsedSeconds < burst) return 0f;
        float u = Math.Clamp((elapsedSeconds - burst) / 0.26f, 0f, 1f);
        float inv = 1f - u;
        return 1f - inv * inv * inv;
    }

    public static float ItemProgress(float elapsedSeconds, int tier, int index)
    {
        float start = ItemStartTime(tier, index);
        if (elapsedSeconds < start) return 0f;
        return Math.Clamp((elapsedSeconds - start) / ItemPopDuration(tier), 0f, 1f);
    }

    public static int RevealedItemCount(float elapsedSeconds, int tier, int itemCount)
    {
        int revealed = 0;
        for (int i = 0; i < itemCount; i++)
            if (elapsedSeconds >= ItemStartTime(tier, i)) revealed++;
        return revealed;
    }

    public static long DisplayedGold(float elapsedSeconds, int tier, int itemCount, long totalGold)
    {
        if (totalGold <= 0) return 0;
        float start = BurstStart(tier) + 0.12f;
        float end = Math.Max(start + GoldRollDurationSeconds, FullRevealSeconds(tier, itemCount) - 0.05f);
        if (elapsedSeconds <= start) return 0;
        float u = Math.Clamp((elapsedSeconds - start) / Math.Max(0.05f, end - start), 0f, 1f);
        float eased = 1f - (1f - u) * (1f - u);
        return (long)Math.Round(totalGold * eased);
    }
}

/// <summary>
/// Pure animation timeline evaluator for the non-blocking Sierokarte arrival cut-in banner.
/// </summary>
internal static class SierokarteCutInTiming
{
    public const float EnterSeconds = 0.34f;
    public const float HoldEndSeconds = 3.05f;
    public const float TotalSeconds = 3.60f;

    public static bool IsActive(float elapsedSeconds) =>
        float.IsFinite(elapsedSeconds) && elapsedSeconds >= 0f && elapsedSeconds < TotalSeconds;

    public static void Evaluate(float elapsedSeconds, out float enterT, out float exitT, out float alpha, out float flashAlpha, out float sweepFraction)
    {
        if (!IsActive(elapsedSeconds))
        {
            enterT = 0f; exitT = 1f; alpha = 0f; flashAlpha = 0f; sweepFraction = 1f;
            return;
        }
        float rawEnter = Math.Clamp(elapsedSeconds / EnterSeconds, 0f, 1f);
        float invE = 1f - rawEnter;
        enterT = 1f - invE * invE * invE;

        float rawExit = elapsedSeconds > HoldEndSeconds
            ? Math.Clamp((elapsedSeconds - HoldEndSeconds) / (TotalSeconds - HoldEndSeconds), 0f, 1f)
            : 0f;
        exitT = rawExit * rawExit * rawExit;

        alpha = Math.Clamp(MathF.Min(enterT, 1f - exitT), 0f, 1f);
        flashAlpha = elapsedSeconds < 0.65f
            ? MathF.Sin(Math.Clamp(elapsedSeconds / 0.65f, 0f, 1f) * MathF.PI)
            : 0f;
        sweepFraction = Math.Clamp((elapsedSeconds - 0.18f) / 1.15f, 0f, 1f);
    }
}

internal sealed record TreasurePrizeItem(string IconKey, string Title, string Badge, bool IsSpecial = false, bool IsHealing = false,
    bool IsEvolution = false);

internal sealed record TreasureCeremony(
    int CeremonyId,
    int Tier,
    long GoldAwarded,
    int RerollsAdded,
    bool OpensDraftAfter,
    TreasurePrizeItem[] Items,
    int VisualShellTier = 0,
    bool IsFakeout = false,
    float FakeoutCrackSeconds = 0f);

/// <summary>
/// Pure animation timeline and outcome-wheel coordinate math for the Wager Altar reveal ceremony.
/// All methods are deterministic and never consume run RNG state.
/// </summary>
internal static class WagerRevealTiming
{
    public const float IntroSeconds = 0.28f;
    public const float SpinStartSeconds = 0.28f;
    public const float SpinDurationSeconds = 2.05f;
    public const float LockInSeconds = SpinStartSeconds + SpinDurationSeconds;
    public const float RevealImpactSeconds = 2.48f;
    public const float GoldRollDurationSeconds = 0.62f;
    public const float FullRevealSeconds = 3.25f;
    public const float SkipMinSeconds = 0.30f;
    public const float ClaimGuardSeconds = 0.20f;
    public const int SectorCount = 12;
    public const int FullSpins = 5;

    public readonly record struct WheelSector(int Index, WagerResultKind Outcome, float StartDeg, float SweepDeg);

    public static readonly WheelSector[] Sectors = BuildSectors();

    private static WheelSector[] BuildSectors()
    {
        var sectors = new WheelSector[SectorCount];
        float cursor = 0f;
        for (int i = 0; i < SectorCount; i++)
        {
            int slot = i % 3;
            WagerResultKind outcome = slot == 0 ? WagerResultKind.Win : slot == 1 ? WagerResultKind.Push : WagerResultKind.Bust;
            float sweep = i == SectorCount - 1
                ? 360f - cursor
                : slot == 0 ? 37.8f : slot == 1 ? 22.5f : 29.7f;
            sectors[i] = new WheelSector(i, outcome, cursor, sweep);
            cursor += sweep;
        }
        return sectors;
    }

    public static float TargetLandingDegrees(WagerResultKind outcome, int visualSeed)
    {
        if (outcome == WagerResultKind.None)
            outcome = WagerResultKind.Push;
        uint h = unchecked((uint)visualSeed * 2654435761u);
        h ^= h >> 16;
        h = unchecked(h * 0x45d9f3bu);
        h ^= h >> 16;
        int copy = (int)(h & 3u);
        int slot = outcome == WagerResultKind.Win ? 0 : outcome == WagerResultKind.Push ? 1 : 2;
        var sec = Sectors[copy * 3 + slot];
        float frac = ((h >> 8) & 0xFFFFu) / 65535f;
        return sec.StartDeg + sec.SweepDeg * (0.16f + 0.68f * frac);
    }

    public static float LocalWheelDegreesAtPointer(float wheelAngleDeg)
    {
        float m = wheelAngleDeg % 360f;
        if (m < 0f) m += 360f;
        float local = 360f - m;
        return local >= 360f ? 0f : local;
    }

    public static float WheelAngleDegrees(float elapsedSeconds, float targetLandingDeg)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= SpinStartSeconds)
            return 0f;
        float landing = (targetLandingDeg % 360f + 360f) % 360f;
        float totalRotation = FullSpins * 360f + ((360f - landing) % 360f);
        if (elapsedSeconds < LockInSeconds)
        {
            float u = (elapsedSeconds - SpinStartSeconds) / SpinDurationSeconds;
            float ease = 1f - MathF.Pow(1f - u, 4.5f);
            return totalRotation * ease;
        }
        float t = elapsedSeconds - LockInSeconds;
        float settle = t < 0.22f ? MathF.Sin(t * 28f) * MathF.Exp(-t * 14f) * 1.15f : 0f;
        return totalRotation + settle;
    }

    public static WheelSector SectorAtPointer(float wheelAngleDeg)
    {
        float local = LocalWheelDegreesAtPointer(wheelAngleDeg);
        foreach (var s in Sectors)
            if (local >= s.StartDeg && local < s.StartDeg + s.SweepDeg)
                return s;
        return Sectors[^1];
    }

    public static int SectorIndexAtPointer(float wheelAngleDeg) => SectorAtPointer(wheelAngleDeg).Index;

    public static float SpinSpeedNormalized(float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= SpinStartSeconds || elapsedSeconds >= LockInSeconds)
            return 0f;
        float u = (elapsedSeconds - SpinStartSeconds) / SpinDurationSeconds;
        return MathF.Pow(1f - u, 3.5f);
    }

    public static float ImpactProgress(float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= RevealImpactSeconds)
            return 0f;
        return Math.Clamp((elapsedSeconds - RevealImpactSeconds) / 0.55f, 0f, 1f);
    }

    public static bool CanSkip(float elapsedSeconds) =>
        float.IsFinite(elapsedSeconds) && elapsedSeconds >= SkipMinSeconds && elapsedSeconds < FullRevealSeconds;

    public static bool IsClaimReady(float elapsedSeconds) =>
        float.IsFinite(elapsedSeconds) && elapsedSeconds >= FullRevealSeconds + ClaimGuardSeconds;

    public static long DisplayedNetGold(float elapsedSeconds, long netGold)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= RevealImpactSeconds || netGold == 0)
            return 0;
        float u = Math.Clamp((elapsedSeconds - RevealImpactSeconds) / GoldRollDurationSeconds, 0f, 1f);
        float eased = 1f - (1f - u) * (1f - u);
        return (long)Math.Round(netGold * eased);
    }
}

internal sealed record WagerCeremony(
    int CeremonyId,
    int AltarId,
    WagerResultKind Outcome,
    long Stake,
    long Payout,
    long NetGold,
    long GoldBefore,
    long GoldAfter,
    bool SpawnCursedWave,
    int CursedWaveSeconds,
    int CursedWaveExtraMobs,
    int CelebrationKind,
    int VisualSeed)
{
    /// <summary>Strict Anti-LDW: only positive net Gold outcomes may trigger celebratory visuals or audio.</summary>
    public bool IsCelebratory => CelebrationKind > 0 && NetGold > 0;
}

/// <summary>
/// Pure animation timeline evaluator for the Victory summary card reveal.
/// </summary>
internal static class VictoryRevealTiming
{
    public const float BackdropFadeSeconds = 0.22f;
    public const float CardEnterStart = 0.05f;
    public const float CardEnterDuration = 0.32f;
    public const float RibbonStart = 0.16f;
    public const float RibbonDuration = 0.26f;
    public const float RankStampStart = 0.26f;
    public const float RankStampDuration = 0.26f;
    public const float RankImpactSeconds = RankStampStart + RankStampDuration;
    public const float GoldRollStart = 0.48f;
    public const float GoldRollDuration = 0.72f;
    public const float NewBestPopStart = 1.18f;
    public const float NewBestPopDuration = 0.28f;
    public const float RowsStart = 0.62f;
    public const float RowStagger = 0.085f;
    public const float RowDuration = 0.24f;
    public const float ButtonStart = 1.32f;
    public const float ButtonDuration = 0.26f;
    public const float FullRevealSeconds = 1.65f;
    public const float SkipMinSeconds = 0.25f;
    public const float ClaimGuardSeconds = 0.18f;

    public static float BackdropAlpha(float elapsed) => !float.IsFinite(elapsed) ? 0f : Math.Clamp(elapsed / BackdropFadeSeconds, 0f, 1f);

    public static float CardProgress(float elapsed) => !float.IsFinite(elapsed) ? 0f : Math.Clamp((elapsed - CardEnterStart) / CardEnterDuration, 0f, 1f);

    public static float RibbonProgress(float elapsed) => !float.IsFinite(elapsed) ? 0f : Math.Clamp((elapsed - RibbonStart) / RibbonDuration, 0f, 1f);

    public static float RankStampProgress(float elapsed) => !float.IsFinite(elapsed) ? 0f : Math.Clamp((elapsed - RankStampStart) / RankStampDuration, 0f, 1f);

    public static float RankStarProgress(float elapsed, int starIndex) =>
        !float.IsFinite(elapsed)
            ? 0f
            : Math.Clamp((elapsed - (RankImpactSeconds + 0.04f + Math.Max(0, starIndex) * 0.06f)) / 0.20f, 0f, 1f);

    public static long DisplayedGold(float elapsed, long totalGold)
    {
        if (totalGold <= 0 || !float.IsFinite(elapsed) || elapsed <= GoldRollStart)
            return 0;
        float u = Math.Clamp((elapsed - GoldRollStart) / GoldRollDuration, 0f, 1f);
        float eased = 1f - (1f - u) * (1f - u);
        return (long)Math.Round(totalGold * eased);
    }

    public static float NewBestProgress(float elapsed) => !float.IsFinite(elapsed) ? 0f : Math.Clamp((elapsed - NewBestPopStart) / NewBestPopDuration, 0f, 1f);

    public static float RowProgress(float elapsed, int rowIndex) =>
        !float.IsFinite(elapsed)
            ? 0f
            : Math.Clamp((elapsed - (RowsStart + Math.Max(0, rowIndex) * RowStagger)) / RowDuration, 0f, 1f);

    public static float ButtonProgress(float elapsed) => !float.IsFinite(elapsed) ? 0f : Math.Clamp((elapsed - ButtonStart) / ButtonDuration, 0f, 1f);

    public static bool CanSkip(float elapsed) => float.IsFinite(elapsed) && elapsed >= SkipMinSeconds && elapsed < FullRevealSeconds;

    public static bool IsClaimReady(float elapsed) => float.IsFinite(elapsed) && elapsed >= FullRevealSeconds + ClaimGuardSeconds;
}

/// <summary>
/// Pure math for syncing Relink's native countdown timer (<c>QuestContext+0x34</c>, which counts down from
/// <c>QuestContext+0x30</c> toward <c>0</c> and fails the quest at <c>&lt;= FLT_EPSILON</c>) and HUD readout
/// (<c>QuestSystem+0xad0 - QuestSystem+0xac8</c>) with the Survivors countdown without ever timing out.
/// </summary>
internal static class QuestClockMath
{
    public const float MinSafeNativeRemainingSeconds = 1.0f;
    public const float MinRestoreRemainingSeconds = 60.0f;

    public static float ComputeSyncedNativeRemaining(double survivorsRemainingSeconds, float authoredLimitSeconds)
    {
        float limit = float.IsFinite(authoredLimitSeconds) && authoredLimitSeconds > MinSafeNativeRemainingSeconds
            ? authoredLimitSeconds
            : 3600f;
        float rem = double.IsFinite(survivorsRemainingSeconds) ? (float)Math.Max(0.0, survivorsRemainingSeconds) : 0f;
        return Math.Clamp(rem, MinSafeNativeRemainingSeconds, limit);
    }

    public static int ComputeHudElapsedSeconds(double survivorsRemainingSeconds, int hudLimitSeconds)
    {
        if (hudLimitSeconds <= 0) return 0;
        int displayedLeft = (int)Math.Ceiling(Math.Clamp(
            double.IsFinite(survivorsRemainingSeconds) ? survivorsRemainingSeconds : 0.0,
            0.0,
            hudLimitSeconds));
        return Math.Clamp(hudLimitSeconds - displayedLeft, 0, hudLimitSeconds);
    }

    public static float ComputeRestoredNativeRemaining(float authoredLimitSeconds, double activeElapsedSeconds)
    {
        float limit = float.IsFinite(authoredLimitSeconds) && authoredLimitSeconds > 0f ? authoredLimitSeconds : 3600f;
        float elapsed = double.IsFinite(activeElapsedSeconds) ? (float)Math.Max(0.0, activeElapsedSeconds) : 0f;
        float minFloor = Math.Min(MinRestoreRemainingSeconds, limit);
        return Math.Clamp(limit - elapsed, minFloor, limit);
    }
}

internal interface IGameBridge
{
    GameFrame Frame { get; }
    bool CanPause { get; }
    bool CanDamage { get; }
    bool CanUseNativeConfluxUi { get; }
    bool HasPhysicalTreasureChests => false;
    bool HasPhysicalXpShards => false;
    bool HasPhysicalSierokarte => false;
    bool HasPhysicalHistoriath => false;
    bool HasPhysicalRolan => false;
    bool SupportsNativePlayerStatuses => false;
    SpawnStatus Spawn(int requestId, int modelId, Vector3 position, int level, float healthScale, out ActorKey actor);
    void CancelSpawn(int requestId);
    bool TryRead(ActorKey actor, out ActorSample sample);
    void Retire(ActorKey actor);
    bool SetUpgradePause(bool paused);
    bool Damage(ActorKey actor, int amount, out int dealt, out bool nativeNumber);
    void AddGatekeeperExposure(ActorKey actor);
    void AddEnemyVulnerability(ActorKey actor, int sourceId, int percentPerStack, int maxStacks, float durationSeconds, float icdSeconds) { }
    void ApplyStatus(ActorKey actor, int statusId, float seconds);
    void ApplyPartyStatus(int partySlot, NativePlayerStatusKind status, float durationSeconds, float value = 0f) { }
    void ClearPartyStatus(int partySlot, NativePlayerStatusKind status) { }
    void ApplyPartyUniqueStatus(int partySlot, int statusId, float durationSeconds, int stacks, int maxStacks, bool isStackable, float value = 0f) { }
    void ClearPartyUniqueStatus(int partySlot, int statusId) { }
    SpellVisualTicket SpawnSpellEffect(MarkerKind spell, Vector3 position, float radius, float attackRate, int level, bool playSound = true);
    /// <summary>Like <see cref="SpawnSpellEffect"/>, but the effect faces <paramref name="yawRadians"/> (atan2(dir.X, dir.Z)).</summary>
    SpellVisualTicket SpawnSpellEffectFacing(MarkerKind spell, Vector3 position, float yawRadians, float radius, int level, bool playSound = true) =>
        SpawnSpellEffect(spell, position, radius, 1f, level, playSound);
    /// <summary>
    /// Spawns a travelling effect: it starts at <paramref name="origin"/>, faces <paramref name="direction"/> and moves along it at
    /// <paramref name="speed"/> m/s for <paramref name="travelSeconds"/>, like a native shot carrying its ShotVfxAction effect.
    /// The scheduler owns damage; this is visual only.
    /// </summary>
    SpellVisualTicket SpawnSpellProjectile(MarkerKind spell, Vector3 origin, Vector3 direction, float speed, float travelSeconds, bool playSound = true) =>
        SpawnSpellEffect(spell, origin, 2f, 1f, 1, playSound);
    void WarmupAttackVfx(UpgradeId upgrade) { }
    void WarmupRuneVfx(RuneId rune) { }
    void WarmupMasteryVfx(HeroMasteryKit kit) { }
    void WarmupVfxBank(uint objectId) { }
    int SpawnTreasureChest(Vector3 position) => 0;
    bool TryGetTreasureChestPosition(int chestId, out Vector3 position) { position = default; return false; }
    TreasureChestVisualState GetTreasureChestState(int chestId) => TreasureChestVisualState.Unavailable;
    bool OpenTreasureChest(int chestId) => false;
    void RetireTreasureChest(int chestId) { }
    int SpawnXpShard(Vector3 position, int experience) => 0;
    void UpdateXpShard(int shardId, Vector3 position, int experience) { }
    bool IsXpShardReady(int shardId) => false;
    void RetireXpShard(int shardId) { }
    int SpawnSierokarte(Vector3 position) => 0;
    bool TryGetSierokartePosition(int merchantId, out Vector3 position) { position = default; return false; }
    bool IsSierokarteReady(int merchantId) => false;
    void RetireSierokarte(int merchantId) { }
    int SpawnHistoriath(Vector3 position) => 0;
    bool TryGetHistoriathPosition(int merchantId, out Vector3 position) { position = default; return false; }
    bool IsHistoriathReady(int merchantId) => false;
    void RetireHistoriath(int merchantId) { }
    int SpawnRolan(Vector3 position) => 0;
    bool TryGetRolanPosition(int beaconId, out Vector3 position) { position = default; return false; }
    bool IsRolanReady(int beaconId) => false;
    void RetireRolan(int beaconId) { }
    int SpawnWagerAltar(Vector3 position) => 0;
    void RetireWagerAltar(int altarId) { }
    bool TryGrantGreenPotion(int count = 1) => false;
    string? GameDirectory => null;
    long GetNativeRupies() => 0;
    bool TrySpendNativeRupies(long cost) => false;
    bool TryGrantNativeRupies(int amount, out long newBalance) { newBalance = GetNativeRupies(); return false; }
    long GetNativeMsp() => 0;
    bool TrySpendNativeMsp(long cost) => false;
    bool TryGrantNativeMsp(int amount, out long newBalance) { newBalance = GetNativeMsp(); return false; }
    bool TryGetNativeItemStock(uint itemId, out int owned, out int maxCount) { owned = 0; maxCount = 0; return false; }
    bool TryGrantNativeItem(uint itemId, int quantity, out int newOwned, out int maxCount) { newOwned = 0; maxCount = 0; return false; }
    bool TrySpendNativeItem(uint itemId, int quantity, out int newOwned) { newOwned = 0; return false; }
    bool HealPartyMember(int partySlot, float maxHpFraction) => false;
    void AddSummonGaugeFraction(float stockFraction) { }
    int DrainCombatEvents(Span<CombatEvent> buffer) => 0;
    void SyncPartyMemberMods(ReadOnlySpan<PartyMemberRuntimeMods> mods, int currentTick) { }
    void BindRolanDefense(RolanDefenseLedger defense) { }
    bool TryConsumeTweyenMultilockCast(int partySlot) => false;
    bool TryConsumeIoMaxChargeHit(int partySlot) => false;
    int DrainBulwarkGuardProcs(Span<int> partySlots) => 0;
    bool SetTrainingSandboxActive(bool active) => false;
    void SetTrainingCameraZoom(bool enabled) { }
    bool TryGetTrainingDummy(out ActorKey key, out Vector3 position) { key = default; position = default; return false; }
    void InjectSandboxCombatEvent(int partySlot, CombatEventKind kind, bool isCrit, uint attackFlags = 0) { }
    bool SetPartyMemberHpFraction(int partySlot, float fraction) => false;
    void ApplyPartyPassives(PartyPassiveStats stats, double dtSeconds);
    void PlayUiSound(string soundName);
    bool StageBgmReady => false;
    void SetStageBgmOverride(string? eventName) { }
    bool PlayStageBgm(string eventName) => false;
    void RestoreTownBgm() { }
    bool TryOpenNativeConfluxOffer(int offerId, UpgradeCard[] cards, int rerolls);
    bool TryPollNativeConfluxCommand(out HudCommand command);
    void CloseNativeConfluxOffer();
    bool TryClear();
    bool TryProject(Vector3 position, out Vector2 normalized);
    /// <summary>
    /// Keeps the stock quest timer ("Time Left") equal to the Survivors countdown: <paramref name="remainingSeconds"/>
    /// while the run is staging or fighting, <c>null</c> once the run ends (restores the authored quest limit).
    /// </summary>
    void SyncQuestClock(double? remainingSeconds);
    void SetDifficultyModifiers(float enemyDamageMultiplier, float enemyCoolTimeRate, int extraMobAttackTokens) { }
    bool TryConsumeQuestCounterPrompt() => false;
    bool TryConsumeNativeMenuOpen() => false;
    bool CancelOrderedQuest() => false;
}

internal sealed record SurvivorSettings(
    int DurationSeconds,
    int EnemyLimit,
    int BossLimit,
    int? Seed,
    bool UseNativeConfluxUi = false,
    bool BlockGameInputInMenus = true,
    bool EnforceUnlocks = false,
    bool DeveloperTools = false,
    bool CheckForUpdates = true,
    string? UpdateManifestUrl = null);

internal enum CardRung { Normal, Evolution, Union, Transcendent }

internal sealed record UpgradeCard(
    string Title,
    string Description,
    int Rank,
    string Category = "",
    bool IsEvolution = false,
    int MaxRank = 0,
    ShopEffectLine[]? Stats = null,
    string? Footnote = null,
    bool IsOvercharged = false,
    CardRung Rung = CardRung.Normal);

/// <summary>One Legacy Shop line: a stat's total at the owned rank and after the next purchase.</summary>
internal readonly record struct ShopEffectLine(string Label, string Current, string Next);

/// <summary>One Legacy Shop entry as the overlay shows it. <see cref="Index"/> is the catalog index a purchase sends.</summary>
internal sealed record ShopEntry(
    int Index,
    string Id,
    string Title,
    string Category,
    string IconKey,
    string Summary,
    int Rank,
    int MaxRank,
    long Price,
    bool Affordable,
    ShopEffectLine[] Effects)
{
    public bool Maxed => Rank >= MaxRank;
    /// <summary>Each effect's total at the max rank (label, value), for the shop's planning section.</summary>
    public (string Label, string Value)[] MaxTotals { get; init; } = [];
    /// <summary>Gold needed to buy every remaining rank.</summary>
    public long CostToMax { get; init; }
    /// <summary>True when locked behind an uncompleted progression unlock milestone.</summary>
    public bool Locked { get; init; }
    /// <summary>Human-readable challenge required to unlock this shop entry when <see cref="Locked"/> is true.</summary>
    public string? UnlockCondition { get; init; }
}
internal sealed record SlotSummary(
    string Name,
    int Rank,
    int MaxRank,
    bool Evolved,
    bool IsAttack,
    float CooldownRemaining = 0,
    float CooldownTotal = 0,
    string Description = "",
    ShopEffectLine[]? Stats = null,
    string? Footnote = null,
    bool IsEx = false,
    string? SpellModBadge = null,
    RolanTier? SpellModTier = null,
    string? SpellModSummary = null,
    string? SpellModTrigger = null,
    string? ExKeystoneName = null,
    string? ExKeystoneDetail = null,
    string? ExStatStep = null,
    RolanSubstatRoll[]? Substats = null);

internal enum UnlockState
{
    Locked = 0,
    Claimable = 1,
    Claimed = 2,
}

internal enum UnlockToastKind
{
    Claimable = 0,
    Claimed = 1,
}

internal sealed record UnlockEntryView(
    string Id,
    string Title,
    string Category,
    string RewardLabel,
    string ConditionText,
    string IconKey,
    bool Unlocked,
    long CurrentProgress,
    long TargetProgress,
    string ProgressText,
    UnlockState State,
    int CatalogIndex);

internal sealed record UnlockSummaryView(
    int UnlockedCount,
    int ClaimableCount,
    int TotalCount,
    bool Enforced,
    UnlockEntryView[] Entries);

internal sealed record UnlockToastView(
    int ToastId,
    string Title,
    string RewardLabel,
    string ConditionText,
    string IconKey,
    UnlockToastKind Kind = UnlockToastKind.Claimed);

internal enum MarkerKind
{
    Experience,
    ExperiencePickup,
    Treasure,
    Sierokarte,
    Historiath,
    RuneProc,
    RuneExplosiveCounter,
    RuneCrimsonRetribution,
    RuneTempestSurge,
    RuneAegisPulse,
    RuneSiphoningFang,
    RuneChainLightning,
    RuneExecutionersMark,
    RunePrimalEcho,
    RuneBerserkersHeart,
    RuneGlacialNova,
    RuneReapersHarvest,
    RuneAstralOverdrive,
    RuneAdamantBulwark,
    Lapide,
    SwordBarrage,
    Whirlwind,
    AbyssalChain,
    FlamePillar,
    EarthShatter,
    Skyfall,
    PhantomFlurry,
    PrimalCall,
    WorldSphere,
    EventHorizon,
    PrismFracture,
    Stormcaller,
    ResonanceRing,
    ProtoBahamut,
    ProtoBahamutEvo,
    MasterySakuraFlash,
    MasteryCrescentRend,
    MasteryAlchemyCollapse,
    MasteryOuroborosSigil,
    MasterySpiritTempest,
    MasteryAstralEdge,
    MasteryCrimsonFlare,
    MasteryInfernoLances,
    MasteryParadiseJudgment,
    MasteryOrbitalVoid,
    MasteryPlasmaSurge,
    MasteryAetherBarrage,
    MasteryChaosLegion,
    MasteryAbyssalKarma,
    MasteryGlacialHowl,
    MasteryFrostFang,
    MasteryGallanzaSpearSurge,
    MasteryGallanzaCataclysm,
    MasteryGallanzaSpinTremor,
    MasteryCoreShockBlast,
    MasteryEustaceThunderBurst,
    MasteryEugenDemolition,
    MasteryEugenCausticHaze,
    // 2026-11-28 hero-matched Mastery VFX (data.i-verified; see MODLOG).
    MasterySiegfriedRockBurst,     // em0005 #18   Goblin Warrior shield-slam rock burst (Siegfried M1 T3)
    MasterySiegfriedWyrmCleave,    // em2200 #2090 Id rush-slash wave, travels forward like Id's shot (Siegfried M2 T2)
    MasterySiegfriedEbonQuake,     // em0005 #3002 Goblin Warrior overdrive rock burst (Siegfried M3 T3)
    MasteryKatalinaFrostSlash,     // em7300 #2020 Managarmr tail slash, charge-up skipped (Katalina M2 T1)
    MasteryKatalinaGlacialBurst,   // em7300 #1000 Managarmr ice burst, charge-up skipped (Katalina M2 T2)
    MasteryRackamOverpressure,     // pl0500 #1051 Eugen blast, follows its anchor
    MasteryRackamSalvoBurst,       // core #51 (0x33) common fire burst for Rackam Salvo Overclock T3
    MasteryIoRolanPillar,          // so0200 #5100 (0x13ec) Rolan light pillar for Io Astral Leyline T3 (Rackam M1 T2)
    MasteryIoLogosEcho,            // em8401 #9040 (delay-stripped #40) instant 12m explosion for Io Astral Leyline T3 max-charge RMB
    MasteryRackamPiercingRound,    // pl0300 #5510 Rackam Collateral shell as a piercing projectile (Rackam M2 T2)
    MasteryRackamPowderkeg,        // pl0300 #5520 Rackam Collateral explosion (Rackam M3 T2)
    MasteryIoStarlightPulse,       // pl0400 #5075 Io Flowery Seven meteor impact (Io M1 T2)
    MasteryIoFlameBurst,           // pl0400 #5023 Io Explosion fire/ice blast (Io M2 T2 Frost -> Flame)
    MasteryIoStormBolt,            // pl0400 #5010 Io Lightning strike, wind-up skipped (Io M2 T2 Flame -> Storm)
    MasteryIoPrismaticVortex,      // pl0400 #5040 Io Gravity orb (Io M2 T3)
    MasteryIoCelestialNova,        // pl0400 #5076 Io Flowery Seven empowered impact (Io M3 T3)
    GatekeeperSpin,
    MasteryRosettaBriar,
    MasteryRosettaLash,
    MasteryCharlottaBeam,
    MasteryCharlottaPulse,
    MasteryGhandagozaShockwave,
    MasteryGhandagozaFlamePalm,
    MasteryNarmayaCrescent,
    MasteryLancelotIceBurst,
    MasteryVaneEruption,
    MasteryVaneCounter,
    MasteryPercivalWave,
    MasteryPercivalVortex,
    MasteryFerryWisp,
    MasteryFerryVolley,
    MasteryFerryLash,
    MasteryFerryEcho,
    MasteryYodarhaEcho,
    MasteryYodarhaSever,
    MasteryYodarhaFlash,
    MasteryZetaDive,
    MasteryZetaLance,
    MasteryZetaVengeance,
    MasteryVaseragaCleave,
    MasteryVaseragaReap,
    MasteryVaseragaWave,
    MasteryVaseragaNova,
    MasteryCagliostroTrap,
    MasteryIdAether,
    MasteryIdApex,
    MasteryIdDrakeLash,
    MasteryIdDragonNova,
    MasteryIdSiphon,
    MasterySandalphonRay,
    MasterySandalphonDawn,
    MasterySandalphonToll,
    MasterySandalphonFinalToll,
    MasterySeofonSwordfall,
    MasterySeofonBlade,
    MasterySeofonPillar,
    MasteryTweyenPrism,
    MasteryTweyenCascade,
    MasteryTweyenStormbow,
    MasteryTweyenIceExplosion,
    MasteryMaglielleBlade,
    MasteryMaglielleRefrain,
    MasteryMaglielleRain,
    MasteryMaglielleChime,
    MasteryFrostWave,
    MasteryIceShatter,
    MasteryBeatrixRelay,
    MasteryBeatrixChill,
    MasteryFrauxHeel,
    MasteryFrauxBurn,
    MasteryFrauxIgnition,
    MasteryFedielClaw,
    MasteryFedielOrb,
    MasteryFedielMire,
    MasteryFedielEruption,
    MasteryFedielRetaliation,
    MasterySkyfarerEcho,
    MasterySkyfarerSplash,
    GoldenMimic,
    WagerAltar,
    Rolan,
}

internal readonly record struct HudMarker(Vector2 Normalized, MarkerKind Kind, float Strength = 1, int Damage = 0);
internal enum HudAction
{
    Select, Reroll, OpenMeta, CloseMeta, ToggleBriefing, DismissTreasure,
    BuyRune, SelectRunePartySlot, CloseRuneShop,
    BuyMastery, SelectMasteryPartySlot, CloseMasteryShop,
    ExchangeBuy, DismissVictorySummary, AcceptWager, DeclineWager, DismissWagerCeremony,
    RolanPromoteEx, RolanToggleSubstatLock, RolanRollSubstats, RolanResolveSubstatRoll,
    RolanRollSpellMod, RolanResolveSpellModRoll, RolanGoodwillRank, RolanLeave, SkipRolanRollReveal,
    ToggleStageMusic, SelectAllStageMusic, ResetStageMusic, PreviewStageMusic, StopStageMusicPreview,
    ConfirmDifficulty, CancelDifficulty, OpenDifficultySelect, ClaimUnlock
}
internal readonly record struct HudCommand(int OfferId, HudAction Action, int Choice, uint ItemId = 0, int Quantity = 1, bool Hyper = false);

internal sealed record DifficultySelectState(
    int PromptId,
    QuestDifficulty SelectedDifficulty,
    int HighestUnlocked,
    int HighestCleared,
    bool EnforceUnlocks,
    bool FromQuestCounter,
    bool HyperSelected = false);

internal enum RolanTier { C = 0, B = 1, A = 2, S = 3, SPlus = 4, SPlusPlus = 5 }

internal enum RolanSubstatKind
{
    MaxHpPct = 0,
    Armor = 1,
    HpRegen = 2,
    Attack = 3,
    DamageCap = 4,
    NormalAttackDmg = 5,
    SkillDmg = 6,
    SbaDmg = 7,
    SummonDmg = 8,
    CritRate = 9,
    CritDamage = 10,
    CooldownReduction = 11,
    Area = 12,
}

internal enum RolanSpellModKind
{
    None = 0,
    RendingMark = 1,
    AegisWeave = 2,
    SiphonPulse = 3,
    SbaDynamo = 4,
    ChronoSpark = 5,
    ExecutionersEdge = 6,
    BossBreaker = 7,
    FrostbindTether = 8,
    ChainDetonation = 9,
    OverclockSurge = 10,
}

internal enum RolanNativeEventKind
{
    ShieldAbsorbed = 0,
    SecondWindTriggered = 1,
}

internal readonly record struct RolanNativeEvent(
    int PartySlot,
    RolanNativeEventKind Kind,
    int Amount,
    Vector3 MemberPosition);

internal readonly record struct RolanSubstatRoll(
    RolanSubstatKind Kind,
    RolanTier Tier,
    float Value,
    bool Locked = false);

internal readonly record struct RolanSpellModRoll(
    RolanSpellModKind Kind,
    RolanTier Tier,
    float PrimaryValue,
    float SecondaryValue = 0f);

internal sealed record RolanPassiveEntryView(
    int PassiveIndex,
    UpgradeId UpgradeId,
    string Name,
    int Rank,
    int MaxRank,
    bool Owned,
    bool IsMaxed,
    bool IsEx,
    bool CanPromoteEx,
    string? ExBlockReason,
    string ExStatStep,
    string KeystoneName,
    string KeystoneDescription,
    RolanSubstatRoll[] Substats,
    int LockedCount,
    int RerollCostVouchers,
    bool CanRollSubstats,
    string? SubstatBlockReason);

internal sealed record RolanPendingSubstatOfferView(
    int PassiveIndex,
    string PassiveName,
    RolanSubstatRoll[] CurrentSlots,
    RolanSubstatRoll[] CandidateSlots);

internal sealed record RolanSpellAugmentEntryView(
    int SpellIndex,
    UpgradeId UpgradeId,
    string EvolvedName,
    float CastProcCoeff,
    RolanSpellModRoll? CurrentMod,
    string CurrentModName,
    string CurrentModSummary,
    int RollCostVouchers,
    bool CanRoll,
    string? BlockReason);

internal sealed record RolanPendingSpellModOfferView(
    int SpellIndex,
    string EvolvedName,
    RolanSpellModRoll? CurrentMod,
    string CurrentModName,
    string CurrentModSummary,
    RolanSpellModRoll CandidateMod,
    string CandidateModName,
    string CandidateModSummary);

internal sealed record RolanShopState(
    int ShopId,
    int VouchersOwned,
    bool UsingRealVouchers,
    uint VoucherItemId,
    string VoucherSpriteName,
    bool Phase2Unlocked,
    double Phase2RemainingSeconds,
    int ExPromotionsUsed,
    int ExPromotionLimit,
    int RollsUsed,
    int RollLimit,
    int ExCostVouchers,
    int SpellModCostVouchers,
    bool FortuneExFloorActive,
    bool GoodwillAvailable,
    RolanPassiveEntryView[] Passives,
    RolanSpellAugmentEntryView[] EvolvedSpells,
    RolanPendingSubstatOfferView? PendingSubstatRoll,
    RolanPendingSpellModOfferView? PendingSpellModRoll,
    string Message,
    int MessageKind,
    float ShopSessionRemainingSeconds = 0,
    float ShopSessionTotalSeconds = 0,
    bool ShopSessionResolutionGrace = false,
    float ShopRollRevealProgress = 1,
    RollRevealPlan? ShopRollReveal = null);

internal enum ExchangeKind { Rupies = 0, Msp = 1, Material = 2 }

internal sealed record ExchangeCatalogItem(
    uint ItemId,
    string Code,
    string Name,
    string Description,
    string Category,
    int Rarity,
    int GoldCostPerUnit,
    int YieldPerUnit,
    string SpriteName,
    int DefaultMaxStock,
    int SortOrder,
    ExchangeKind Kind);

internal sealed record ExchangeOfferView(
    ExchangeCatalogItem Item,
    long Owned,
    long MaxStock);

internal sealed record ExchangeShopState(
    ExchangeOfferView[] Offers,
    string Message,
    int MessageKind,
    bool LiveWalletReady);

internal enum RuneId
{
    ExplosiveCounter = 0,
    CrimsonRetribution = 1,
    TempestSurge = 2,
    AegisPulse = 3,
    SiphoningFang = 4,
    ChainLightning = 5,
    ExecutionersMark = 6,
    PrimalEcho = 7,
    BerserkersHeart = 8,
    GlacialNova = 9,
    ReapersHarvest = 10,
    AstralOverdrive = 11,
    AdamantBulwark = 12,
}

internal enum SkillMasteryStyle { Insight = 0, Essence = 1, Crux = 2 }

internal enum HeroMasteryKit
{
    Captain = 0,     // Gran (0x10000) & Djeeta (0x10100)
    Katalina = 1,    // pl0200 (0x10200)
    Rackam = 2,      // pl0300 (0x10300)
    Io = 3,          // pl0400 (0x10400)
    Eugen = 4,       // pl0500 (0x10500)
    Rosetta = 5,     // pl0600 (0x10600)
    Ferry = 6,       // pl0700 (0x10700)
    Lancelot = 7,    // pl0800 (0x10800)
    Vane = 8,        // pl0900 (0x10900)
    Percival = 9,    // pl1000 (0x11000)
    Siegfried = 10,  // pl1100 (0x11100)
    Charlotta = 11,  // pl1200 (0x11200)
    Yodarha = 12,    // pl1300 (0x11300)
    Narmaya = 13,    // pl1400 (0x11400)
    Ghandagoza = 14, // pl1500 (0x11500)
    Zeta = 15,       // pl1600 (0x11600)
    Vaseraga = 16,   // pl1700 (0x11700)
    Cagliostro = 17, // pl1800 (0x11800)
    Id = 18,         // pl1900 (0x11900, + pl2000 0x12000 Dragonform)
    Sandalphon = 19, // pl2100 (0x12100)
    Seofon = 20,     // pl2200 (0x12200)
    Tweyen = 21,     // pl2300 (0x12300)
    Gallanza = 22,   // pl2400 (0x12400)
    Maglielle = 23,  // pl2500 (0x12500)
    Beatrix = 24,    // pl2600 (0x12600)
    Eustace = 25,    // pl2700 (0x12700)
    Fraux = 26,      // pl2800 (0x12800)
    Fediel = 27,     // pl2900 (0x12900)
    Skyfarer = 28,   // Fallback for modded playable bosses / unknown ObjectIds
}

internal sealed record SkillMasteryTierView(
    int Tier,
    string Title,
    long CostMsp,
    string Description);

internal sealed record SkillMasterySlotView(
    HeroMasteryKit HeroKit,
    SkillMasteryStyle Style,
    string Name,
    string SigilSprite,
    string SkillSprite,
    int Rank,
    int MaxRank,
    string Summary,
    string TriggerLabel = "",
    string StatusText = "",
    SkillMasteryTierView[]? Tiers = null,
    ShopEffectLine[]? Effects = null,
    int ActiveStacks = 0,
    float ActiveWindowRemaining = 0f,
    int TriggerCount = 0);

/// <summary>
/// Live custom Survivors Mastery status badge displayed on the combat HUD with its own name,
/// native Relink skill icon, exact stack count, and remaining timer (zero collision with Relink's
/// native hero-unique <c>ExStatus</c> IDs).
/// </summary>
internal sealed record CustomMasteryStatusView(
    string Name,
    string ShortLabel,
    string SkillSprite,
    int Stacks,
    int MaxStacks,
    float RemainingSeconds,
    float MaxDurationSeconds,
    int Tone = 0,
    bool IsPartyAura = false);

internal sealed record SkillMasteryOfferView(
    int OfferIndex,
    HeroMasteryKit HeroKit,
    SkillMasteryStyle Style,
    string Name,
    string SigilSprite,
    string SkillSprite,
    int CurrentRank,
    int NextRank,
    int MaxRank,
    long PriceMsp,
    bool Affordable,
    bool CanInstall,
    string? BlockReason,
    string TriggerLabel,
    string Description,
    SkillMasteryTierView[] Tiers,
    ShopEffectLine[] Effects);

internal sealed record PartyMemberMasteriesView(
    int Slot,
    string Name,
    uint HeroObjectId,
    HeroMasteryKit HeroKit,
    string HeroTitle,
    string Element,
    string PortraitKey,
    int EquippedCount,
    int MaxSlots,
    int TotalRank,
    int MaxTotalRank,
    SkillMasterySlotView[] Masteries);

internal sealed record HistoriathShopState(
    int ShopId,
    long NativeMsp,
    bool UsingRealMsp,
    int SelectedPartySlot,
    PartyMemberMasteriesView[] Party,
    SkillMasteryOfferView[] Offers,
    string Message,
    int MessageKind,
    int VisitPurchasesUsed = 0,
    int VisitPurchaseLimit = 0,
    float ShopSessionRemainingSeconds = 0,
    float ShopSessionTotalSeconds = 0);

internal sealed record RuneSlotView(
    RuneId Id,
    string Name,
    string Category,
    string SigilSprite,
    string SkillSprite,
    int Stars,
    string Summary,
    string TriggerLabel = "",
    string CooldownText = "",
    ShopEffectLine[]? Effects = null,
    float CooldownRemaining = 0f,
    float CooldownTotal = 0f,
    int ProcCount = 0);

internal enum TrainingCommandKind
{
    Enable = 0,
    Disable = 1,
    SetSpellRank = 2,
    ToggleSpellEvolved = 3,
    CastSpellNow = 4,
    ResetAllSpellCooldowns = 5,
    ClearSpells = 6,
    ToggleAutoCast = 7,
    ToggleForceMulticast = 8,
    SetPassiveRank = 9,
    MaxAllPassives = 10,
    ClearPassives = 11,
    SetRuneStars = 12,
    ResetAllRuneCooldowns = 13,
    ClearRunes = 14,
    SimCombatEvent = 15,
    SimLowHp = 16,
    SpawnGoblins = 17,
    SpawnBoss = 18,
    ClearSpawnedMobs = 19,
    OpenDraft = 20,
    DropChest = 21,
    DropXpShards = 22,
    SummonSierokarte = 23,
    ToggleCameraZoom = 24,
    SummonHistoriath = 25,
    SetMasteryRank = 26,
    ClearMasteries = 27,
    OpenRolanPhase1 = 28,
    OpenRolanPhase2 = 29,
    ToggleAllPassivesEx = 30,
    ResetMetaProgress = 31,
    MaxMetaProgress = 32,
}

internal readonly record struct TrainingCommand(
    TrainingCommandKind Kind,
    int ParamA = 0,
    int ParamB = 0,
    int ParamC = 0);

internal sealed record TrainingSandboxState(
    bool Available,
    bool Active,
    bool DummyFound,
    bool AutoCastEnabled,
    bool ForceMulticast,
    bool CameraZoomEnabled,
    int[] SpellRanks,
    bool[] SpellEvolved,
    int[] PassiveRanks,
    int SpawnedMobCount,
    int TotalRuneProcs,
    int SpellCasts,
    int SpellHits,
    string StatusNote);

internal sealed record RuneOfferView(
    int OfferIndex,
    RuneId Id,
    string Name,
    string Category,
    string SigilSprite,
    string SkillSprite,
    int CurrentStars,
    int NextStars,
    long PriceRupies,
    bool Affordable,
    bool CanInstall,
    string? BlockReason,
    string TriggerLabel,
    string CooldownText,
    string Description,
    ShopEffectLine[] Effects,
    RuneShelfTag ShelfTag = RuneShelfTag.Normal,
    string MysteryPoolText = "",
    int PurchaseCount = 0,
    int MaxPurchasesPerItem = 1);

internal enum RuneShelfTag { Normal = 0, Discount25 = 1, Mystery50 = 2 }

internal sealed record WagerModalState(
    int AltarId,
    long Stake,
    long CurrentRunGold,
    int WinChancePct,
    int PushChancePct,
    int BustChancePct,
    double ExpectedMultiplier,
    int CursedWaveSeconds,
    int CursedWaveExtraMobs,
    float OpenGuardSeconds);

internal readonly record struct TrophySummary(
    int CompletedRuns,
    int TotalBossesDefeated,
    int TotalMimicKills,
    long BestRunGold,
    long BestWagerWin,
    int Dry3,
    int Hard3,
    int Dry5,
    int Hard5);

internal sealed record PartyMemberRunesView(
    int Slot,
    string Name,
    int EquippedCount,
    int MaxSlots,
    RuneSlotView[] Runes);

internal sealed record SierokarteShopState(
    int ShopId,
    long NativeRupies,
    bool UsingRealRupies,
    int SelectedPartySlot,
    PartyMemberRunesView[] Party,
    RuneOfferView[] Offers,
    string Message,
    int MessageKind,
    int VisitPurchasesUsed = 0,
    int VisitPurchaseLimit = 0,
    float ShopSessionRemainingSeconds = 0,
    float ShopSessionTotalSeconds = 0);

internal readonly record struct DiagnosticsSnapshot(
    float Fps,
    float FrameMeanMs,
    int FrameP95Ms,
    int FrameP99Ms,
    long PrivateMiB,
    long WorkingMiB,
    long GpuLocalMiB,
    int TargetMobs,
    int EnemyLimit,
    int AllocatedActors,
    int PendingSpawns,
    int TotalCreated,
    int TotalRetired,
    int RecycledMobs,
    int EntityTableUsed,
    int EntityTableCapacity,
    int SpellCasts,
    int SpellHits,
    int SpellRefused,
    int ActiveVfx,
    int PendingVfx,
    int WaveMobLevel,
    float EnemyAtkMult,
    int NetSyncNullGuards,
    int StrayPromoted,
    int StrayDeadCleaned,
    int RunSeed,
    string ActiveHooks,
    int SeUsed = 0,
    int SeCapacity = 0,
    int EmitterUsed = 0,
    int EmitterCapacity = 0);

internal readonly record struct RunHighlightSummary(
    string Rank,
    long TotalGold,
    long PreviousBestGold,
    bool IsNewBestGold,
    int PeakHit,
    long BiggestChestGold,
    int MimicsSlain,
    int SupplyVaults,
    int FeversTriggered,
    int ChestsOpened,
    int TripleChests,
    int MegaChests,
    long WagerNetGold = 0,
    int WagerWins = 0,
    int WagerPushes = 0,
    int WagerBusts = 0,
    QuestDifficulty Difficulty = QuestDifficulty.Standard,
    float RewardsMultiplier = 1f,
    bool Hyper = false);

internal readonly record struct RewardHudState(
    float FeverMeter,
    bool FeverActive,
    float FeverRemainingSeconds,
    int Dry3,
    int Hard3,
    int Dry5,
    int Hard5,
    float Nominal3Pct,
    float Current3Pct,
    float Nominal5Pct,
    float Current5Pct,
    bool FinaleActive,
    bool MimicPresent,
    float MimicRemainingSeconds,
    int MimicCutInId,
    int MimicsSlain,
    int SupplyVaults,
    int VaultKillProgress,
    int VaultKillTarget,
    bool WagerAltarPresent = false,
    float WagerAltarRemainingSeconds = 0f,
    int WagerAttempts = 0,
    long WagerNetGold = 0);

internal sealed record BossCutInState(int Id, int Model, string Name, int PartnerModel, string? PartnerName, int Level, int Slot, int SlotCount);

internal sealed record StageMusicState(
    string[] SelectedIds,
    string? PreviewingId,
    string Message,
    int MessageKind,
    bool AudioReady);

internal sealed record HudState(
    bool Visible,
    string Status,
    double ActiveSeconds,
    int DurationSeconds,
    int Level,
    int Experience,
    int NextLevelExperience,
    int Enemies,
    int Bosses,
    int PartyCount,
    long Gold,
    long BankedGold,
    int OfferId,
    int Rerolls,
    UpgradeCard[] Cards,
    HudMarker[] Markers,
    SlotSummary[] AttackSlots,
    SlotSummary[] PassiveSlots,
    bool UsingNativeConfluxUi = false,
    string Banner = "",
    int BannerKind = 0,
    string StatsSummary = "",
    bool RerollAvailable = false,
    bool BriefingOpen = false,
    int Defeated = 0,
    PlayerBuildStats BuildStats = default,
    PartyPassiveStats PartyStats = default,
    float SpellCooldownScale = 1f,
    float SpellAreaScale = 1f,
    int SpellBonusAmount = 0,
    float PickupRadius = 3.5f,
    float Luck = 1f,
    DiagnosticsSnapshot Diagnostics = default,
    TreasureCeremony? ActiveTreasure = null,
    ShopEntry[]? ShopEntries = null,
    int ShopMessageKind = 0,
    SierokarteShopState? ActiveRuneShop = null,
    PartyMemberRunesView[]? PartyRunes = null,
    bool SierokartePresent = false,
    float SierokarteRemainingSeconds = 0f,
    int SierokarteCutInId = 0,
    long NativeRupies = 0,
    bool HasNativeRupies = false,
    int CompletedRuns = 0,
    string TownName = "",
    TrainingSandboxState? Sandbox = null,
    HistoriathShopState? ActiveMasteryShop = null,
    PartyMemberMasteriesView[]? PartyMasteries = null,
    bool HistoriathPresent = false,
    float HistoriathRemainingSeconds = 0f,
    int HistoriathCutInId = 0,
    long NativeMsp = 0,
    bool HasNativeMsp = false,
    CustomMasteryStatusView[]? CustomMasteryStatuses = null,
    ExchangeShopState? ExchangeShop = null,
    RewardHudState? Rewards = null,
    RunHighlightSummary? VictorySummary = null,
    WagerModalState? ActiveWager = null,
    TrophySummary? Trophies = null,
    WagerCeremony? ActiveWagerCeremony = null,
    RolanShopState? ActiveRolanShop = null,
    bool RolanPresent = false,
    float RolanRemainingSeconds = 0f,
    int RolanCutInId = 0,
    int NativeVouchers = 0,
    bool HasNativeVouchers = false,
    float[]? PartyShieldFractions = null,
    float LeaderShieldFraction = 0f,
    EarnedGoldPayoutState Payout = EarnedGoldPayoutState.None,
    UnlockSummaryView? Unlocks = null,
    UnlockToastView? UnlockToast = null,
    StageMusicState? StageMusic = null,
    string? AvailableUpdateVersion = null,
    string? AvailableUpdatePage = null,
    DifficultySelectState? ActiveDifficultySelect = null,
    QuestDifficulty ActiveDifficulty = QuestDifficulty.Standard,
    bool NativeHudHidden = false,
    bool HyperMode = false,
    int BossIntervalSeconds = Encounters.BossIntervalSeconds,
    int MerchantStaySeconds = 30,
    BossCutInState? BossCutIn = null,
    bool MetaOpenedFromNativeMenu = false);

internal static class DefenseScaling
{
    internal const float BaselineCeiling = 55f;
    internal const float SoftCapKnee = 42f;

    internal static float EffectiveDefensePercent(float rawDef, float ceiling)
    {
        if (rawDef <= SoftCapKnee)
            return Math.Max(0f, rawDef);

        float headroom = ceiling - SoftCapKnee;
        return Math.Clamp(SoftCapKnee + headroom * (1f - MathF.Exp(-(rawDef - SoftCapKnee) / headroom)), 0f, ceiling);
    }
}

internal readonly record struct BalanceTelemetrySnapshot(
    int Scope, long NativeDamage, long SpellDamage, long RuneDamage, long MasteryDamage,
    int BossesDefeated, double LastBossTtkSeconds, double AvgBossTtkSeconds,
    int PeakIncomingHit, long LeaderMaxHp, int Level, long Gold)
{
    internal static string FormatBalance(double activeSeconds, BalanceTelemetrySnapshot current, BalanceTelemetrySnapshot previous = default)
    {
        long native = current.NativeDamage - previous.NativeDamage;
        long spell = current.SpellDamage - previous.SpellDamage;
        long rune = current.RuneDamage - previous.RuneDamage;
        long mastery = current.MasteryDamage - previous.MasteryDamage;
        long total = native + spell + rune + mastery;
        double Share(long damage) => total > 0 ? 100.0 * damage / total : 0;
        double peak = current.LeaderMaxHp > 0 ? 100.0 * current.PeakIncomingHit / current.LeaderMaxHp : 0;
        return FormattableString.Invariant(
            $"balance active={activeSeconds:0.0}s lv={current.Level} gold={current.Gold} dmg={total / 1_000_000.0:0.0}M share=native:{Share(native):0}% spell:{Share(spell):0}% rune:{Share(rune):0}% mastery:{Share(mastery):0}% bosses={current.BossesDefeated} lastBossTtk={current.LastBossTtkSeconds:0.0}s avgBossTtk={current.AvgBossTtkSeconds:0.0}s peakHit={current.PeakIncomingHit}/{current.LeaderMaxHp} ({peak:0.0}%)");
    }
}
