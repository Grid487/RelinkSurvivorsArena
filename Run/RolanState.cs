using System.Numerics;

namespace ChaosSurvivors;

internal readonly record struct RolanSubstatTotals(
    float MaxHpBonus,
    float ArmorBonus,
    float RecoveryPerSecond,
    float MightBonus,
    float DamageCapBonus,
    float NormalAttackDamageBonus,
    float SkillDamageBonus,
    float SbaDamageBonus,
    float SummonDamageBonus,
    float CritRateBonus,
    float CritDamageBonus,
    float CooldownReductionPct,
    float AreaBonus);

/// <summary>
/// Full per-run Rolan domain state: Passive EX promotion flags, 3-slot passive substats with slot locking,
/// non-destructive pending Keep Old / Equip New offers, evolved-spell support modifiers, managed per-member
/// ShieldHp pool (50% Max HP cap, 3s hold + 4%/s decay), and all 13 EX Keystone + 10 Spell Modifier runtime hooks.
/// </summary>
internal sealed class RolanState
{
    public const int PassiveCount = Progression.PassiveCount;
    public const int SpellCount = Progression.SpellCount;
    private const int GlaciateStatusId = 1004;
    private const float GlaciateDurationSeconds = 3.0f;
    private const int RendingMarkSourceBase = 100;
    private const int MartialForceMarkSourceId = 200;

    private sealed class PendingSubstatOffer(int passiveIndex, RolanSubstatRoll[] currentSlots, RolanSubstatRoll[] candidateSlots)
    {
        public readonly int PassiveIndex = passiveIndex;
        public readonly RolanSubstatRoll[] CurrentSlots = currentSlots;
        public readonly RolanSubstatRoll[] CandidateSlots = candidateSlots;
    }

    private sealed class PendingSpellModOffer(int spellIndex, RolanSpellModRoll? currentMod, RolanSpellModRoll candidateMod)
    {
        public readonly int SpellIndex = spellIndex;
        public readonly RolanSpellModRoll? CurrentMod = currentMod;
        public readonly RolanSpellModRoll CandidateMod = candidateMod;
    }

    private readonly bool[] _passiveEx = new bool[PassiveCount];
    private readonly RolanSubstatRoll[,] _substats = new RolanSubstatRoll[PassiveCount, RolanCatalog.SubstatSlotsPerPassive];
    private readonly RolanSpellModRoll?[] _spellMods = new RolanSpellModRoll?[SpellCount];
    private PendingSubstatOffer? _pendingSubstat;
    private PendingSpellModOffer? _pendingSpellMod;

    // Visit budget & goodwill state
    private int _visitExUsed;
    private int _visitRollsUsed;
    private int _visitMaxEx = RolanCatalog.MaxExPromotionsPerVisit;
    private int _visitMaxRolls = RolanCatalog.MaxRollsPerVisit;
    private bool _goodwillAvailable;
    private bool _goodwillClaimed;

    // Managed per-member ShieldHp pool (4 party slots)
    private RolanDefenseLedger _defense = new();
    private readonly int[] _shieldLastGrantTick = new int[4];
    private readonly double[] _shieldDecayCarry = new double[4];
    private int _nextAegisWeaveTick;

    // EX Keystone runtime timers / counters
    private int _totalAutoCasts;
    private int _chronoPulseNextTick;
    private int _chronoPulseCdrUntilTick;
    private int _pickupCounter;
    private int _harvestStacks;
    private int _harvestExpiresTick;
    private int _nextVacuumTick;
    private int _astralResurgenceUntilTick;
    private int _astralResetNextTick;
    private int _conduitNextCastTick;
    private int _conduitSkillStacks;
    private int _conduitSkillExpiresTick;
    private bool _conduitFreeCastPending;
    private int _nextBossSummonRefundTick;
    private readonly int[] _normalHitCounts = new int[4];
    private readonly int[] _vanguardCleaveNextTick = new int[4];
    private readonly Dictionary<ActorKey, int> _horizonRimIcd = [];
    private readonly Dictionary<ActorKey, int> _resonanceEchoIcd = [];

    // Spell Modifier runtime timers / counters
    private readonly int[] _siphonPulseNextTick = new int[SpellCount];
    private readonly int[] _sbaDynamoNextTick = new int[SpellCount];
    private readonly int[] _chronoSparkNextTick = new int[SpellCount];
    private readonly int[] _overclockNextTick = new int[SpellCount];
    private readonly int[] _overclockStacks = new int[SpellCount];
    private readonly int[] _overclockExpiresTick = new int[SpellCount];
    private int _sbaDynamoBonusUntilTick;
    private float _sbaDynamoBonusPct;
    private int _chronoSparkCdrUntilTick;
    private float _chronoSparkCdrBonusPct;
    private int _chainDetonationNextTick;
    private readonly Dictionary<ActorKey, int> _frostbindIcd = [];
    private readonly Dictionary<ActorKey, int> _frostbindAfflictedUntil = [];
    private readonly Dictionary<ActorKey, EnemyVulnerabilityBucket> _managedVulnerabilities = [];
    private uint _procRng = 0x7F4A7C15u;

    public bool FreeSandboxShop { get; set; }
    public int VisitExUsed => _visitExUsed;
    public int VisitRollsUsed => _visitRollsUsed;
    public bool GoodwillAvailable => _goodwillAvailable && !_goodwillClaimed;
    public bool HasPendingRoll => _pendingSubstat is not null || _pendingSpellMod is not null;
    public RolanTier PendingRollGrade => _pendingSpellMod is { } mod ? mod.CandidateMod.Tier
        : RollRevealPlan.BestGrade(_pendingSubstat?.CandidateSlots);
    public long DamageDealt { get; private set; }
    public int ChronoPulsesTriggered { get; private set; }
    public int EchoConvergenceVolleys { get; private set; }
    public int VanguardCleavesTriggered { get; private set; }
    public int ChainDetonationsTriggered { get; private set; }
    public int AegisReflectsTriggered { get; private set; }
    public int SecondWindsTriggered { get; private set; }
    public int HarvestStacks => _harvestStacks;
    public int ConduitSkillStacks => _conduitSkillStacks;
    public bool AstralResurgenceActiveAt(int tick) => tick < _astralResurgenceUntilTick;

    public void Reset()
    {
        Array.Clear(_passiveEx);
        Array.Clear(_substats);
        Array.Clear(_spellMods);
        _pendingSubstat = null;
        _pendingSpellMod = null;
        _visitExUsed = 0;
        _visitRollsUsed = 0;
        _visitMaxEx = RolanCatalog.MaxExPromotionsPerVisit;
        _visitMaxRolls = RolanCatalog.MaxRollsPerVisit;
        _goodwillAvailable = false;
        _goodwillClaimed = false;
        _defense.Retire();
        _defense = new();
        Array.Clear(_shieldLastGrantTick);
        Array.Clear(_shieldDecayCarry);
        _nextAegisWeaveTick = 0;
        _totalAutoCasts = 0;
        _chronoPulseNextTick = 0;
        _chronoPulseCdrUntilTick = 0;
        _pickupCounter = 0;
        _harvestStacks = 0;
        _harvestExpiresTick = 0;
        _nextVacuumTick = 0;
        _astralResurgenceUntilTick = 0;
        _astralResetNextTick = 0;
        _conduitNextCastTick = 0;
        _conduitSkillStacks = 0;
        _conduitSkillExpiresTick = 0;
        _conduitFreeCastPending = false;
        _nextBossSummonRefundTick = 0;
        Array.Clear(_normalHitCounts);
        Array.Clear(_vanguardCleaveNextTick);
        _horizonRimIcd.Clear();
        _resonanceEchoIcd.Clear();
        Array.Clear(_siphonPulseNextTick);
        Array.Clear(_sbaDynamoNextTick);
        Array.Clear(_chronoSparkNextTick);
        Array.Clear(_overclockNextTick);
        Array.Clear(_overclockStacks);
        Array.Clear(_overclockExpiresTick);
        _sbaDynamoBonusUntilTick = 0;
        _sbaDynamoBonusPct = 0f;
        _chronoSparkCdrUntilTick = 0;
        _chronoSparkCdrBonusPct = 0f;
        _chainDetonationNextTick = 0;
        _frostbindIcd.Clear();
        _frostbindAfflictedUntil.Clear();
        _managedVulnerabilities.Clear();
        DamageDealt = 0;
        ChronoPulsesTriggered = 0;
        EchoConvergenceVolleys = 0;
        VanguardCleavesTriggered = 0;
        ChainDetonationsTriggered = 0;
        AegisReflectsTriggered = 0;
        SecondWindsTriggered = 0;
    }

    public bool IsEx(UpgradeId passiveId)
    {
        int idx = (int)passiveId - Progression.SpellCount;
        return (uint)idx < (uint)_passiveEx.Length && _passiveEx[idx];
    }

    public bool IsExIndex(int passiveIndex) =>
        (uint)passiveIndex < (uint)_passiveEx.Length && _passiveEx[passiveIndex];

    public RolanSpellModRoll? GetSpellMod(UpgradeId spellId)
    {
        int idx = (int)spellId;
        return (uint)idx < (uint)_spellMods.Length ? _spellMods[idx] : null;
    }

    public RolanSubstatRoll[] GetSubstats(int passiveIndex)
    {
        var arr = new RolanSubstatRoll[RolanCatalog.SubstatSlotsPerPassive];
        if ((uint)passiveIndex >= (uint)PassiveCount) return arr;
        for (int s = 0; s < arr.Length; s++)
            arr[s] = _substats[passiveIndex, s];
        return arr;
    }

    public int GetLockedCount(int passiveIndex)
    {
        if ((uint)passiveIndex >= (uint)PassiveCount) return 0;
        int locked = 0;
        for (int s = 0; s < RolanCatalog.SubstatSlotsPerPassive; s++)
            if (_substats[passiveIndex, s].Value > 0f && _substats[passiveIndex, s].Locked)
                locked++;
        return locked;
    }

    public void BeginVisit(
        Progression progression,
        bool isAnchorVisit,
        int maxExPerVisit = RolanCatalog.MaxExPromotionsPerVisit,
        int maxRollsPerVisit = RolanCatalog.MaxRollsPerVisit)
    {
        _visitExUsed = 0;
        _visitRollsUsed = 0;
        _visitMaxEx = Math.Max(1, maxExPerVisit);
        _visitMaxRolls = Math.Max(1, maxRollsPerVisit);
        _pendingSubstat = null;
        _pendingSpellMod = null;
        if (isAnchorVisit && !_goodwillClaimed)
        {
            int maxed = 0;
            for (int i = 0; i < PassiveCount; i++)
            {
                var id = (UpgradeId)(Progression.SpellCount + i);
                if (progression.Rank(id) >= Progression.MaxRank(id))
                    maxed++;
            }
            _goodwillAvailable = maxed == 0;
        }
        else
        {
            _goodwillAvailable = false;
        }
    }

    public void EndVisit()
    {
        // Keep Old is the safe default if a modal closes unexpectedly without committing a pending roll.
        _pendingSubstat = null;
        _pendingSpellMod = null;
        _goodwillAvailable = false;
    }

    public bool TryPromoteEx(
        int passiveIndex,
        Progression progression,
        IGameBridge game,
        uint voucherItemId,
        out string message,
        out int messageKind)
    {
        if (HasPendingRoll)
        {
            message = "Choose Keep Old or Equip New first.";
            messageKind = 2;
            return false;
        }
        if ((uint)passiveIndex >= (uint)PassiveCount)
        {
            message = "Invalid passive selection.";
            messageKind = 2;
            return false;
        }
        var id = (UpgradeId)(Progression.SpellCount + passiveIndex);
        var keystone = RolanCatalog.GetKeystoneByIndex(passiveIndex);
        if (_passiveEx[passiveIndex])
        {
            message = $"{keystone.PassiveName} is already EX.";
            messageKind = 2;
            return false;
        }
        int rank = progression.Rank(id);
        int maxRank = Progression.MaxRank(id);
        if (rank < maxRank)
        {
            message = $"{keystone.PassiveName} must reach Lv.{maxRank} before it can become EX (now Lv.{rank}).";
            messageKind = 2;
            return false;
        }
        if (!FreeSandboxShop && _visitExUsed >= _visitMaxEx)
        {
            message = $"Visit limit reached ({_visitMaxEx} EX promotions per visit).";
            messageKind = 2;
            return false;
        }
        int cost = FreeSandboxShop ? 0 : RolanCatalog.ExCostVouchers;
        if (cost > 0 && !game.TrySpendNativeItem(voucherItemId, cost, out _))
        {
            message = $"Need {cost} Transmarvel Vouchers to raise {keystone.PassiveName} to EX.";
            messageKind = 2;
            return false;
        }

        _passiveEx[passiveIndex] = true;
        _visitExUsed++;
        message = $"{keystone.PassiveName} EX awakened: {keystone.KeystoneName}!";
        messageKind = 1;
        return true;
    }

    public bool TryClaimGoodwillRank(
        int passiveIndex,
        Progression progression,
        out string message,
        out int messageKind)
    {
        if (!GoodwillAvailable)
        {
            message = "Rolan has no free rank to give on this visit.";
            messageKind = 2;
            return false;
        }
        if ((uint)passiveIndex >= (uint)PassiveCount)
        {
            message = "Choose a passive first.";
            messageKind = 2;
            return false;
        }
        var id = (UpgradeId)(Progression.SpellCount + passiveIndex);
        int rank = progression.Rank(id);
        int maxRank = Progression.MaxRank(id);
        if (rank >= maxRank)
        {
            message = $"{Progression.GetDisplayName(id)} is already at max rank.";
            messageKind = 2;
            return false;
        }
        if (rank == 0 && progression.OwnedPassiveCount >= Progression.MaxPassiveSlots)
        {
            message = "All 6 passive slots are full — choose an owned passive to raise.";
            messageKind = 2;
            return false;
        }
        progression.GrantFreePassiveRank(id);
        _goodwillClaimed = true;
        _goodwillAvailable = false;
        message = $"Rolan's Goodwill: {Progression.GetDisplayName(id)} raised to Lv.{progression.Rank(id)}!";
        messageKind = 1;
        return true;
    }

    public bool TryToggleSubstatLock(int passiveIndex, int slotIndex, out string message, out int messageKind)
    {
        if (HasPendingRoll)
        {
            message = "Choose Keep Old or Equip New before changing locks.";
            messageKind = 2;
            return false;
        }
        if ((uint)passiveIndex >= (uint)PassiveCount || (uint)slotIndex >= (uint)RolanCatalog.SubstatSlotsPerPassive)
        {
            message = "Invalid substat slot.";
            messageKind = 2;
            return false;
        }
        var cur = _substats[passiveIndex, slotIndex];
        if (cur.Value <= 0f)
        {
            message = "Roll substats on this passive before locking a slot.";
            messageKind = 2;
            return false;
        }
        if (!cur.Locked && GetLockedCount(passiveIndex) >= RolanCatalog.MaxLockedSubstatSlots)
        {
            message = $"At most {RolanCatalog.MaxLockedSubstatSlots} substat slots can be locked per passive.";
            messageKind = 2;
            return false;
        }
        _substats[passiveIndex, slotIndex] = cur with { Locked = !cur.Locked };
        message = !cur.Locked
            ? $"Locked slot {slotIndex + 1} ({RolanCatalog.GetSubstat(cur.Kind).ShortLabel} {RolanCatalog.TierLabel(cur.Tier)})."
            : $"Unlocked slot {slotIndex + 1}.";
        messageKind = 0;
        return true;
    }

    public bool TryRollSubstats(
        int passiveIndex,
        bool phase2Unlocked,
        Progression progression,
        IGameBridge game,
        uint voucherItemId,
        RunRandom rng,
        out string message,
        out int messageKind,
        double phase2SecondsUntilUnlock = 1200.0)
    {
        if (!phase2Unlocked)
        {
            message = $"Passive Substats open in {FormatUnlockCountdown(phase2SecondsUntilUnlock)}.";
            messageKind = 2;
            return false;
        }
        if (HasPendingRoll)
        {
            message = "Choose Keep Old or Equip New before rolling again.";
            messageKind = 2;
            return false;
        }
        if ((uint)passiveIndex >= (uint)PassiveCount)
        {
            message = "Invalid passive selection.";
            messageKind = 2;
            return false;
        }
        var id = (UpgradeId)(Progression.SpellCount + passiveIndex);
        if (progression.Rank(id) <= 0)
        {
            message = $"Own {Progression.GetDisplayName(id)} before rolling substats on it.";
            messageKind = 2;
            return false;
        }
        if (!FreeSandboxShop && _visitRollsUsed >= _visitMaxRolls)
        {
            message = $"Visit roll limit reached ({_visitMaxRolls}/{_visitMaxRolls}).";
            messageKind = 2;
            return false;
        }

        int lockedCount = GetLockedCount(passiveIndex);
        int cost = FreeSandboxShop ? 0 : RolanCatalog.SubstatRollCost(lockedCount);
        if (cost > 0 && !game.TrySpendNativeItem(voucherItemId, cost, out _))
        {
            message = $"Need {cost} Transmarvel Voucher{(cost == 1 ? "" : "s")} to roll substats ({lockedCount} locked).";
            messageKind = 2;
            return false;
        }

        bool minBTier = IsEx(UpgradeId.Fortune);
        var current = GetSubstats(passiveIndex);
        var candidate = new RolanSubstatRoll[RolanCatalog.SubstatSlotsPerPassive];
        for (int s = 0; s < candidate.Length; s++)
        {
            if (current[s].Value > 0f && current[s].Locked)
                candidate[s] = current[s];
            else
                candidate[s] = RolanCatalog.RollSubstat(rng, minBTier, locked: false);
        }

        _pendingSubstat = new PendingSubstatOffer(passiveIndex, current, candidate);
        _visitRollsUsed++;
        message = $"Rolled new substats for {Progression.GetDisplayName(id)} — choose Keep Old or Equip New.";
        messageKind = 0;
        return true;
    }

    public bool TryResolveSubstatRoll(bool equipNew, out string message, out int messageKind)
    {
        if (_pendingSubstat is not { } offer)
        {
            message = "There is no roll to decide on.";
            messageKind = 2;
            return false;
        }
        if (equipNew)
        {
            for (int s = 0; s < RolanCatalog.SubstatSlotsPerPassive; s++)
                _substats[offer.PassiveIndex, s] = offer.CandidateSlots[s];
            message = $"Equipped new substats on {RolanCatalog.GetKeystoneByIndex(offer.PassiveIndex).PassiveName}!";
            messageKind = 1;
        }
        else
        {
            message = $"Kept your substats on {RolanCatalog.GetKeystoneByIndex(offer.PassiveIndex).PassiveName}.";
            messageKind = 0;
        }
        _pendingSubstat = null;
        return true;
    }

    public bool TryRollSpellMod(
        int spellIndex,
        bool phase2Unlocked,
        Progression progression,
        IGameBridge game,
        uint voucherItemId,
        RunRandom rng,
        out string message,
        out int messageKind,
        double phase2SecondsUntilUnlock = 1200.0)
    {
        if (!phase2Unlocked)
        {
            message = $"Spell Augments open in {FormatUnlockCountdown(phase2SecondsUntilUnlock)}.";
            messageKind = 2;
            return false;
        }
        if (HasPendingRoll)
        {
            message = "Choose Keep Old or Equip New before rolling again.";
            messageKind = 2;
            return false;
        }
        if ((uint)spellIndex >= (uint)SpellCount)
        {
            message = "Invalid spell selection.";
            messageKind = 2;
            return false;
        }
        var id = (UpgradeId)spellIndex;
        if (!progression.Evolved(id))
        {
            message = $"{Progression.GetDisplayName(id)} must be evolved first.";
            messageKind = 2;
            return false;
        }
        if (!FreeSandboxShop && _visitRollsUsed >= _visitMaxRolls)
        {
            message = $"Visit roll limit reached ({_visitMaxRolls}/{_visitMaxRolls}).";
            messageKind = 2;
            return false;
        }
        int cost = FreeSandboxShop ? 0 : RolanCatalog.SpellModCostVouchers;
        if (cost > 0 && !game.TrySpendNativeItem(voucherItemId, cost, out _))
        {
            message = $"Need {cost} Transmarvel Vouchers to roll an augment.";
            messageKind = 2;
            return false;
        }

        bool minBTier = IsEx(UpgradeId.Fortune);
        var candidate = RolanCatalog.RollSpellModifier(rng, minBTier);
        _pendingSpellMod = new PendingSpellModOffer(spellIndex, _spellMods[spellIndex], candidate);
        _visitRollsUsed++;
        string modName = RolanCatalog.GetSpellMod(candidate.Kind)?.Name ?? candidate.Kind.ToString();
        message = $"Rolled {modName} ({RolanCatalog.TierLabel(candidate.Tier)}) for {Progression.GetEvolutionName(id)} — Keep Old or Equip New.";
        messageKind = 0;
        return true;
    }

    public bool TryResolveSpellModRoll(bool equipNew, out string message, out int messageKind)
    {
        if (_pendingSpellMod is not { } offer)
        {
            message = "There is no roll to decide on.";
            messageKind = 2;
            return false;
        }
        var id = (UpgradeId)offer.SpellIndex;
        if (equipNew)
        {
            _spellMods[offer.SpellIndex] = offer.CandidateMod;
            string modName = RolanCatalog.GetSpellMod(offer.CandidateMod.Kind)?.Name ?? offer.CandidateMod.Kind.ToString();
            message = $"Equipped {modName} ({RolanCatalog.TierLabel(offer.CandidateMod.Tier)}) on {Progression.GetEvolutionName(id)}!";
            messageKind = 1;
        }
        else
        {
            message = $"Kept your augment on {Progression.GetEvolutionName(id)}.";
            messageKind = 0;
        }
        _pendingSpellMod = null;
        return true;
    }

    // ---- Sandbox Direct Mutators ----

    public void SetExSandbox(UpgradeId passiveId, bool enabled)
    {
        int idx = (int)passiveId - Progression.SpellCount;
        if ((uint)idx < (uint)_passiveEx.Length)
            _passiveEx[idx] = enabled;
    }

    public bool ToggleAllPassivesExSandbox(Progression progression)
    {
        bool allEx = true;
        for (int i = 0; i < PassiveCount; i++)
        {
            if (!_passiveEx[i]) { allEx = false; break; }
        }
        bool target = !allEx;
        if (target)
            progression.MaxAllPassivesSandbox();
        for (int i = 0; i < PassiveCount; i++)
            _passiveEx[i] = target;
        return target;
    }

    public void SetSubstatDirect(int passiveIndex, int slotIndex, RolanSubstatRoll roll)
    {
        if ((uint)passiveIndex < (uint)PassiveCount && (uint)slotIndex < (uint)RolanCatalog.SubstatSlotsPerPassive)
            _substats[passiveIndex, slotIndex] = roll;
    }

    public void SetSpellModDirect(UpgradeId spellId, RolanSpellModRoll? roll)
    {
        int idx = (int)spellId;
        if ((uint)idx < (uint)_spellMods.Length)
            _spellMods[idx] = roll;
    }

    // ---- Stat Aggregation ----

    public RolanSubstatTotals ComputeSubstatTotals(Progression progression)
    {
        float maxHpPct = 0f, armor = 0f, regenPct = 0f, atkPct = 0f, dmgCap = 0f;
        float normalDmg = 0f, skillDmg = 0f, sbaDmg = 0f, summonDmg = 0f;
        float critRate = 0f, critDmg = 0f, cdrPct = 0f, areaPct = 0f;

        for (int p = 0; p < PassiveCount; p++)
        {
            var id = (UpgradeId)(Progression.SpellCount + p);
            if (progression.Rank(id) <= 0) continue;
            for (int s = 0; s < RolanCatalog.SubstatSlotsPerPassive; s++)
            {
                var roll = _substats[p, s];
                if (roll.Value <= 0f) continue;
                switch (roll.Kind)
                {
                    case RolanSubstatKind.MaxHpPct: maxHpPct += roll.Value; break;
                    case RolanSubstatKind.Armor: armor += roll.Value; break;
                    case RolanSubstatKind.HpRegen: regenPct += roll.Value; break;
                    case RolanSubstatKind.Attack: atkPct += roll.Value; break;
                    case RolanSubstatKind.DamageCap: dmgCap += roll.Value; break;
                    case RolanSubstatKind.NormalAttackDmg: normalDmg += roll.Value; break;
                    case RolanSubstatKind.SkillDmg: skillDmg += roll.Value; break;
                    case RolanSubstatKind.SbaDmg: sbaDmg += roll.Value; break;
                    case RolanSubstatKind.SummonDmg: summonDmg += roll.Value; break;
                    case RolanSubstatKind.CritRate: critRate += roll.Value; break;
                    case RolanSubstatKind.CritDamage: critDmg += roll.Value; break;
                    case RolanSubstatKind.CooldownReduction: cdrPct += roll.Value; break;
                    case RolanSubstatKind.Area: areaPct += roll.Value; break;
                }
            }
        }

        return new RolanSubstatTotals(
            MaxHpBonus: maxHpPct / 100f,
            ArmorBonus: armor,
            RecoveryPerSecond: regenPct / 100f,
            MightBonus: atkPct / 100f,
            DamageCapBonus: dmgCap,
            NormalAttackDamageBonus: normalDmg,
            SkillDamageBonus: skillDmg,
            SbaDamageBonus: sbaDmg,
            SummonDamageBonus: summonDmg,
            CritRateBonus: critRate,
            CritDamageBonus: critDmg,
            CooldownReductionPct: cdrPct,
            AreaBonus: areaPct / 100f);
    }

    public float HarvestMightBonusAt(int tick) =>
        IsEx(UpgradeId.Magnetism) && tick < _harvestExpiresTick ? _harvestStacks * 0.02f : 0f;

    public float HarvestHasteBonusPctAt(int tick) =>
        IsEx(UpgradeId.Magnetism) && tick < _harvestExpiresTick ? _harvestStacks * 1.0f : 0f;

    public float MightExPostCapBonusPercent(float totalDamageCapBonus) =>
        IsEx(UpgradeId.Might) ? Math.Clamp((totalDamageCapBonus - 200f) * 0.15f, 0f, 60f) : 0f;

    public float FortuneExGoldPostCapBonusPercent(long runGold) =>
        IsEx(UpgradeId.Fortune) && runGold > 0 ? Math.Clamp((float)(runGold / 500L), 0f, 40f) : 0f;

    public float AegisExShieldedCapBonus(int partyCount)
    {
        if (!IsEx(UpgradeId.Armor)) return 0f;
        int n = Math.Clamp(partyCount, 1, 4);
        for (int i = 0; i < n; i++)
            if (_defense.Shield(i) > 0) return 25f;
        return 0f;
    }

    // ---- Managed ShieldHp Pool & Vitality EX / Aegis Plate EX ----

    public long GetShieldHp(int slot) => (uint)slot < 4u ? _defense.Shield(slot) : 0L;
    public long GetMemberMaxHp(int slot) => (uint)slot < 4u ? _defense.MaxHp(slot) : 1L;

    public float GetShieldFraction(int slot)
    {
        if ((uint)slot >= 4u) return 0f;
        long max = Math.Max(1L, _defense.MaxHp(slot));
        return Math.Clamp((float)((double)_defense.Shield(slot) / max), 0f, RolanCatalog.ShieldMaxFraction);
    }

    public float[] SnapshotShieldFractions(int partyCount)
    {
        int n = Math.Clamp(partyCount, 1, 4);
        var arr = new float[n];
        for (int i = 0; i < n; i++)
            arr[i] = GetShieldFraction(i);
        return arr;
    }

    public void SetMemberMaxHp(int slot, long maxHp)
    {
        if ((uint)slot >= 4u) return;
        _defense.SetMaxHp(slot, maxHp);
    }

    public long GrantShieldFraction(int slot, float maxHpFraction, int tick)
    {
        if ((uint)slot >= 4u || !float.IsFinite(maxHpFraction) || maxHpFraction <= 0f)
            return 0L;
        long maxHp = Math.Max(1L, _defense.MaxHp(slot));
        long cap = (long)Math.Floor(maxHp * RolanCatalog.ShieldMaxFraction);
        if (cap <= 0) return 0L;
        long add = (long)Math.Max(1.0, Math.Round(maxHp * maxHpFraction));
        long granted = _defense.Grant(slot, add);
        _shieldLastGrantTick[slot] = tick;
        _shieldDecayCarry[slot] = 0.0;
        return granted;
    }

    public long GrantShieldOverheal(int slot, long overhealHp, int tick)
    {
        if (!IsEx(UpgradeId.Vitality) || (uint)slot >= 4u || overhealHp <= 0)
            return 0L;
        long maxHp = Math.Max(1L, _defense.MaxHp(slot));
        long cap = (long)Math.Floor(maxHp * RolanCatalog.ShieldMaxFraction);
        long add = overhealHp / 2;
        if (add <= 0 || cap <= 0) return 0L;
        long granted = _defense.Grant(slot, add);
        _shieldLastGrantTick[slot] = tick;
        _shieldDecayCarry[slot] = 0.0;
        return granted;
    }

    /// <summary>
    /// Pure managed incoming-hit resolver (shield consumption after Armor/DR + Vitality EX Second Wind)
    /// mirroring <c>NativeWorldProps.ApplyIncomingDamageModifiers</c> for BalanceSim and RunChecks.
    /// </summary>
    public int ApplyManagedIncomingHit(int slot, int incomingAfterDr, long currentHp, int tick, out int absorbedByShield, out bool secondWindTriggered)
    {
        absorbedByShield = 0;
        secondWindTriggered = false;
        if ((uint)slot >= 4u || incomingAfterDr <= 0)
            return Math.Max(0, incomingAfterDr);

        int damage = incomingAfterDr;
        if (_defense.WindDrActive(slot, tick))
            damage = Math.Max(1, (int)Math.Round(damage * (1f - RolanCatalog.SecondWindDrFraction)));

        absorbedByShield = _defense.Absorb(slot, damage, null);
        damage -= absorbedByShield;

        if (damage > 0 && IsEx(UpgradeId.Vitality) && currentHp > 0 &&
            damage >= currentHp && _defense.TrySaveManaged(slot, tick))
        {
            secondWindTriggered = true;
            SecondWindsTriggered++;
            damage = 0;
        }

        return Math.Max(0, damage);
    }

    public void StepTick(
        IGameBridge game,
        GameFrame frame,
        Progression progression,
        ReadOnlySpan<LiveEnemy> live,
        ReadOnlySpan<DefeatedEnemy> deaths,
        ReadOnlySpan<CombatEvent> combatEvents,
        int bossCount,
        int tick,
        double dtSeconds,
        SpellScheduler? spells = null,
        Action<string>? log = null)
    {
        int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, 4);
        if (frame.PartyMembers is { Length: > 0 } members)
        {
            for (int i = 0; i < Math.Min(members.Length, 4); i++)
                if (members[i].MaxHitPoints > 1)
                    SetMemberMaxHp(i, members[i].MaxHitPoints);
        }

        // Expire Harvest Momentum & Conduit stacks cleanly
        if (_harvestStacks > 0 && tick >= _harvestExpiresTick)
            _harvestStacks = 0;
        if (_conduitSkillStacks > 0 && tick >= _conduitSkillExpiresTick)
            _conduitSkillStacks = 0;

        // 1. Citadel Aegis (Armor EX): weave 20% Max HP shield every 10s
        if (IsEx(UpgradeId.Armor) && tick >= _nextAegisWeaveTick)
        {
            _nextAegisWeaveTick = tick + RolanCatalog.AegisWeaveIntervalTicks;
            for (int slot = 0; slot < partyCount; slot++)
            {
                bool alive = frame.PartyMembers is null || slot >= frame.PartyMembers.Length || frame.PartyMembers[slot].Alive;
                if (alive)
                    GrantShieldFraction(slot, 0.20f, tick);
            }
        }

        // 2. Shield hold (3.0s) + decay (4%/s)
        for (int slot = 0; slot < partyCount; slot++)
        {
            if (_defense.Shield(slot) <= 0) { _shieldDecayCarry[slot] = 0.0; continue; }
            if (tick - _shieldLastGrantTick[slot] < RolanCatalog.ShieldHoldTicks) continue;
            double decay = _defense.MaxHp(slot) * 0.04 * dtSeconds + _shieldDecayCarry[slot];
            long whole = (long)Math.Floor(decay + 1e-9);
            _shieldDecayCarry[slot] = Math.Max(0.0, decay - whole);
            if (whole > 0)
                _defense.Decay(slot, whole);
        }

        // 3. Sovereign Awakening (Primal Resonance EX): refund 15% Summon Gauge on boss kill or every 45s in boss combat
        if (IsEx(UpgradeId.PrimalResonance))
        {
            bool bossKilled = false;
            foreach (var d in deaths)
                if (d.BossSlot > 0) { bossKilled = true; break; }
            if (bossKilled)
            {
                game.AddSummonGaugeFraction(0.15f);
            }
            else if (bossCount > 0 && tick >= _nextBossSummonRefundTick)
            {
                _nextBossSummonRefundTick = tick + 450; // 45s
                game.AddSummonGaugeFraction(0.15f);
            }
        }

        // 4. Process native combat events for Skybound EX, Arcane Arts EX, Martial Force EX
        foreach (var ev in combatEvents)
        {
            int slot = Math.Clamp(ev.PartySlot, 0, 3);
            bool isSba = ev.Kind == CombatEventKind.SbaHit || (ev.AttackFlags & CritOverflow.HitSbaAttackFlag) != 0;
            bool isSkill = !isSba && (ev.Kind == CombatEventKind.SkillHit || (ev.AttackFlags & CritOverflow.HitSkillAttackFlag) != 0);
            bool isNormal = ev.Kind is CombatEventKind.Hit or CombatEventKind.CritHit && CritOverflow.IsNormalWeaponHit(ev.AttackFlags);

            // Skybound Surge EX (Astral Chainburst): SBA grants 12s Astral Resurgence & resets Skyfall / Proto Bahamut CD (20s ICD)
            if (isSba && IsEx(UpgradeId.Skybound))
            {
                _astralResurgenceUntilTick = tick + 120; // 12.0s
                if (tick >= _astralResetNextTick)
                {
                    _astralResetNextTick = tick + 200; // 20.0s ICD
                    spells?.ResetCooldown(UpgradeId.Skyfall);
                    spells?.ResetCooldown(UpgradeId.ProtoBahamut);
                }
            }

            // Arcane Arts EX (Spellweaver's Conduit): native Skill fires free synchronized cast of lowest-CD auto-cast spell (2.5s ICD)
            if (isSkill && IsEx(UpgradeId.ArcaneArts) && tick >= _conduitNextCastTick)
            {
                _conduitNextCastTick = tick + 25; // 2.5s ICD
                _conduitFreeCastPending = true;
            }

            // Martial Force EX (Relentless Vanguard): every 8th Normal Attack hit unleashes 5m Vanguard Cleave (1.5s ICD) + marks +15% Normal DMG Taken (6s)
            if (isNormal && IsEx(UpgradeId.MartialForce))
            {
                _normalHitCounts[slot]++;
                if (_normalHitCounts[slot] >= 8 && tick >= _vanguardCleaveNextTick[slot])
                {
                    _normalHitCounts[slot] = 0;
                    _vanguardCleaveNextTick[slot] = tick + 15; // 1.5s ICD
                    VanguardCleavesTriggered++;
                    var site = Encounters.ValidPosition(ev.TargetPosition) ? ev.TargetPosition : ev.MemberPosition;
                    int cleaveDmg = ComputeVanguardCleaveDamage(frame, progression);
                    TriggerAreaBurst(game, live, site, 5.0f, cleaveDmg, MarkerKind.MasterySiegfriedWyrmCleave, tick,
                        applyGlaciate: false, applyVulnerabilityPct: 15, vulnSourceId: MartialForceMarkSourceId, vulnMaxStacks: 1, vulnDuration: 6.0f);
                }
            }
        }

        // The bridge receives the run identity, never a copy of balances or a stale readiness flag.
        Span<RolanNativeEvent> nativeBuf = stackalloc RolanNativeEvent[RolanDefenseLedger.FeedbackCapacity];
        int nEvents = _defense.Advance(tick, IsEx(UpgradeId.Armor), IsEx(UpgradeId.Vitality), nativeBuf);
        game.BindRolanDefense(_defense);
        for (int i = 0; i < nEvents; i++)
        {
            var nev = nativeBuf[i];
            int slot = Math.Clamp(nev.PartySlot, 0, 3);
            if (nev.Kind == RolanNativeEventKind.ShieldAbsorbed)
            {
                AegisReflectsTriggered++;
                int reflectDmg = (int)Math.Clamp(Math.Round(nev.Amount * (double)RolanCatalog.AegisReflectMultiplier), 1, int.MaxValue);
                var site = Encounters.ValidPosition(nev.MemberPosition) ? nev.MemberPosition : frame.PlayerPosition;
                TriggerAreaBurst(game, live, site, RolanCatalog.AegisReflectRadius, reflectDmg, MarkerKind.RuneAdamantBulwark, tick);
            }
            else if (nev.Kind == RolanNativeEventKind.SecondWindTriggered)
            {
                SecondWindsTriggered++;
                var site = Encounters.ValidPosition(nev.MemberPosition) ? nev.MemberPosition : frame.PlayerPosition;
                int purgeDmg = (int)Math.Clamp(Math.Round(Math.Max(1000, frame.PlayerAttack) * 28.0 * progression.Might), 1, 25_000_000);
                TriggerAreaBurst(game, live, site, RolanCatalog.SecondWindPurgeRadius, purgeDmg, MarkerKind.MasteryIoRolanPillar, tick, applyGlaciate: true);
                log?.Invoke($"rolan vitality EX Second Wind saved slot {slot} at tick {tick}");
            }
        }
    }

    public bool TryConsumeConduitFreeCast()
    {
        if (!_conduitFreeCastPending) return false;
        _conduitFreeCastPending = false;
        return true;
    }

    public void OnPickupsCollected(int gemCount, int tick)
    {
        if (!IsEx(UpgradeId.Magnetism) || gemCount <= 0) return;
        _pickupCounter += gemCount;
        int added = _pickupCounter / 5;
        if (added > 0)
        {
            _pickupCounter %= 5;
            _harvestStacks = Math.Min(15, _harvestStacks + added);
            _harvestExpiresTick = tick + 80; // 8.0s
        }
        else if (_harvestStacks > 0)
        {
            _harvestExpiresTick = tick + 80;
        }
    }

    public bool ShouldVacuumPickups(int tick)
    {
        if (!IsEx(UpgradeId.Magnetism) || tick < _nextVacuumTick) return false;
        _nextVacuumTick = tick + 100; // every 10s
        return true;
    }

    /// <summary>
    /// Populates dynamic Rolan EX & Spell-Modifier buffs onto <see cref="PartyMemberRuntimeMods"/>.
    /// </summary>
    public void PopulateMemberMods(Span<PartyMemberRuntimeMods> mods, Progression progression, long runGold, int tick)
    {
        var partyStats = progression.ComputePartyStats();
        float globalPostCap = MightExPostCapBonusPercent(partyStats.DamageCapBonus) +
                              FortuneExGoldPostCapBonusPercent(runGold);
        float sbaGainBonus = 0f;
        if (IsEx(UpgradeId.Skybound) && tick < _astralResurgenceUntilTick)
            sbaGainBonus += 40f;
        if (tick < _sbaDynamoBonusUntilTick)
            sbaGainBonus += _sbaDynamoBonusPct;

        float skillCdrBonus = 0f;
        if (tick < _chronoPulseCdrUntilTick)
            skillCdrBonus += 15f;
        if (tick < _chronoSparkCdrUntilTick)
            skillCdrBonus += _chronoSparkCdrBonusPct;

        float conduitSkillBonus = IsEx(UpgradeId.ArcaneArts) && tick < _conduitSkillExpiresTick
            ? _conduitSkillStacks * 3f
            : 0f;

        bool hasAegis = IsEx(UpgradeId.Armor);
        bool hasVitality = IsEx(UpgradeId.Vitality);

        for (int i = 0; i < Math.Min(mods.Length, 4); i++)
        {
            var m = mods[i];
            float swDr = _defense.WindDrActive(i, tick) ? RolanCatalog.SecondWindDrFraction : 0f;
            float combinedDr = Math.Max(m.IncomingDamageReductionFraction, swDr);
            mods[i] = m with
            {
                SkillCdrBonus = m.SkillCdrBonus + skillCdrBonus,
                SbaGainBonus = m.SbaGainBonus + sbaGainBonus,
                SkillPostCapBonusPercent = m.SkillPostCapBonusPercent + conduitSkillBonus,
                IncomingDamageReductionFraction = combinedDr,
                PostCapDamageBonusPercent = m.PostCapDamageBonusPercent + globalPostCap,
                HasRolanAegisReflect = hasAegis && _defense.CanReflect(i, tick),
                HasRolanSecondWind = hasVitality && _defense.WindReadyAt(i, tick),
                RolanShieldFraction = GetShieldFraction(i),
            };
        }
    }

    // ---- SpellScheduler Integration Hooks (OnCast / OnHit / OnKill) ----

    public void OnAutoCastFired(
        UpgradeId spellId,
        bool isEcho,
        IGameBridge game,
        GameFrame frame,
        Progression progression,
        SpellScheduler scheduler,
        int tick,
        out bool fireEchoConvergenceVolley)
    {
        fireEchoConvergenceVolley = false;
        _totalAutoCasts++;

        // Arcane Haste EX (Chrono Cascade): every 5th auto-cast shaves 1.0s off all other auto-cast CDs & boosts native Skill CDR (2.5s ICD)
        if (IsEx(UpgradeId.Haste) && _totalAutoCasts % 5 == 0 && tick >= _chronoPulseNextTick)
        {
            _chronoPulseNextTick = tick + 25; // 2.5s ICD
            _chronoPulseCdrUntilTick = tick + 25;
            ChronoPulsesTriggered++;
            scheduler.ShaveOtherCooldowns(spellId, 10); // 1.0s
        }

        // Duplicator EX (Echo Convergence): every 4th cast fires an extra volley at highest-HP foe in 18m
        if (!isEcho && IsEx(UpgradeId.Amount) && _totalAutoCasts % 4 == 0)
        {
            EchoConvergenceVolleys++;
            fireEchoConvergenceVolley = true;
        }

        // Evolved-Spell Support Modifiers (On Cast): counts multicast & duplicate casts, scaled by CastProcCoeff
        int sIdx = (int)spellId;
        if ((uint)sIdx >= (uint)SpellCount || !progression.Evolved(spellId))
            return;
        if (_spellMods[sIdx] is not { Kind: not RolanSpellModKind.None } mod)
            return;

        float echoMult = isEcho && IsEx(UpgradeId.SpellEcho) ? 1.5f : 1.0f;
        float coeff = RolanCatalog.CastProcCoeff(spellId) * echoMult;
        int partyCount = Math.Clamp(Math.Max(frame.PartyCount, frame.PartyMembers?.Length ?? 1), 1, 4);

        switch (mod.Kind)
        {
            case RolanSpellModKind.AegisWeave:
            {
                float shieldFrac = (mod.PrimaryValue / 100f) * coeff;
                for (int slot = 0; slot < partyCount; slot++)
                    GrantShieldFraction(slot, shieldFrac, tick);
                break;
            }
            case RolanSpellModKind.SiphonPulse:
            {
                if (tick < _siphonPulseNextTick[sIdx]) break;
                _siphonPulseNextTick[sIdx] = tick + 8; // 0.8s ICD
                float healFrac = (mod.PrimaryValue / 100f) * coeff;
                for (int slot = 0; slot < partyCount; slot++)
                {
                    long beforeHp = frame.PartyMembers is not null && slot < frame.PartyMembers.Length ? frame.PartyMembers[slot].HitPoints : 0;
                    long maxHp = frame.PartyMembers is not null && slot < frame.PartyMembers.Length ? Math.Max(1, frame.PartyMembers[slot].MaxHitPoints) : _defense.MaxHp(slot);
                    long intended = (long)Math.Round(maxHp * healFrac);
                    game.HealPartyMember(slot, healFrac);
                    if (IsEx(UpgradeId.Vitality) && beforeHp > 0 && beforeHp + intended > maxHp)
                        GrantShieldOverheal(slot, (beforeHp + intended) - maxHp, tick);
                }
                break;
            }
            case RolanSpellModKind.SbaDynamo:
            {
                if (tick < _sbaDynamoNextTick[sIdx]) break;
                _sbaDynamoNextTick[sIdx] = tick + 10; // 1.0s ICD
                // Convert instant SBA gauge surge into a short high-value SBA Gain burst (+10x pct over 4s).
                _sbaDynamoBonusPct = Math.Min(60f, _sbaDynamoBonusPct * 0.5f + mod.PrimaryValue * coeff * 10f);
                _sbaDynamoBonusUntilTick = tick + 40;
                break;
            }
            case RolanSpellModKind.ChronoSpark:
            {
                if (tick < _chronoSparkNextTick[sIdx]) break;
                _chronoSparkNextTick[sIdx] = tick + 15; // 1.5s ICD
                float chance = Math.Clamp((mod.PrimaryValue / 100f) * coeff, 0f, 1f);
                if (NextUnitFloat() < chance)
                {
                    _chronoSparkCdrBonusPct = Math.Min(25f, 12f);
                    _chronoSparkCdrUntilTick = tick + 40;
                    scheduler.ShaveOtherCooldowns(spellId, 5); // 0.5s
                }
                break;
            }
            case RolanSpellModKind.OverclockSurge:
            {
                if (tick < _overclockNextTick[sIdx]) break;
                _overclockNextTick[sIdx] = tick + 8; // 0.8s ICD
                int cur = tick < _overclockExpiresTick[sIdx] ? _overclockStacks[sIdx] : 0;
                _overclockStacks[sIdx] = Math.Min(5, cur + 1);
                _overclockExpiresTick[sIdx] = tick + 80; // 8.0s refresh
                break;
            }
        }
    }

    public double EvaluateAutoCastHitMultiplier(
        UpgradeId spellId,
        bool isEcho,
        bool isThirdEcho,
        ActorKey targetKey,
        ActorSample sample,
        Vector3 sitePos,
        float radius,
        bool isBossOrMiniboss,
        IGameBridge game,
        int tick,
        out bool applyGlaciate,
        out bool triggerResonanceEcho)
    {
        applyGlaciate = false;
        triggerResonanceEcho = false;
        double mult = 1.0;

        // Spell Echo EX (Twin Paradox): +25% mult DMG on echoes; 3rd echo at 65% power
        if (isThirdEcho)
            mult *= 0.65;
        else if (isEcho && IsEx(UpgradeId.SpellEcho))
            mult *= 1.25;

        // Astral Might EX (Sovereign Overdrive): auto-cast spells ignore 15% boss DR
        if (isBossOrMiniboss && IsEx(UpgradeId.Might))
            mult *= 1.15;

        // Skybound Surge EX (Astral Chainburst): +35% post-cap auto-cast DMG during Astral Resurgence
        if (IsEx(UpgradeId.Skybound) && tick < _astralResurgenceUntilTick)
            mult *= 1.35;

        // Tempest Reach EX (Horizon Singularity): outer 35% rim of AoE takes +35% mult DMG (1.5s target ICD)
        if (IsEx(UpgradeId.Area) && radius > 0.1f)
        {
            float dx = sample.Position.X - sitePos.X;
            float dz = sample.Position.Z - sitePos.Z;
            float distSq = dx * dx + dz * dz;
            float innerRim = radius * 0.65f;
            if (distSq >= innerRim * innerRim && (!_horizonRimIcd.TryGetValue(targetKey, out int nextOk) || tick >= nextOk))
            {
                _horizonRimIcd[targetKey] = tick + 15; // 1.5s ICD
                mult *= 1.35;
            }
        }

        // Arcane Arts EX (Spellweaver's Conduit): auto-cast hits stack +3% Skill DMG (max +30%, 6s)
        if (IsEx(UpgradeId.ArcaneArts))
        {
            int cur = tick < _conduitSkillExpiresTick ? _conduitSkillStacks : 0;
            _conduitSkillStacks = Math.Min(10, cur + 1);
            _conduitSkillExpiresTick = tick + 60; // 6.0s
        }

        // Primal Resonance EX (Sovereign Awakening): Primal/Summon spell hits trigger 7m Resonance Echo (+35% hit DMG, 1.0s target ICD)
        if (IsEx(UpgradeId.PrimalResonance) && spellId is UpgradeId.PrimalCall or UpgradeId.ProtoBahamut)
        {
            if (!_resonanceEchoIcd.TryGetValue(targetKey, out int nextEcho) || tick >= nextEcho)
            {
                _resonanceEchoIcd[targetKey] = tick + 10; // 1.0s ICD
                triggerResonanceEcho = true;
            }
        }

        // Evolved-Spell Support Modifiers (On Hit & Overclock Surge)
        int sIdx = (int)spellId;
        if ((uint)sIdx < (uint)SpellCount && _spellMods[sIdx] is { Kind: not RolanSpellModKind.None } mod)
        {
            switch (mod.Kind)
            {
                case RolanSpellModKind.OverclockSurge:
                {
                    if (tick < _overclockExpiresTick[sIdx] && _overclockStacks[sIdx] > 0)
                        mult *= 1.0 + (_overclockStacks[sIdx] * mod.PrimaryValue) / 100.0;
                    break;
                }
                case RolanSpellModKind.RendingMark:
                {
                    int pctPerStack = Math.Max(1, (int)MathF.Round(mod.PrimaryValue));
                    game.AddEnemyVulnerability(targetKey, RendingMarkSourceBase + sIdx, pctPerStack, 6, 6.0f, 0.6f);
                    // Also record in managed mirror for deterministic diagnostics
                    if (!_managedVulnerabilities.TryGetValue(targetKey, out var bucket))
                    {
                        bucket = new EnemyVulnerabilityBucket();
                        _managedVulnerabilities[targetKey] = bucket;
                    }
                    bucket.AddVulnerabilityHit(RendingMarkSourceBase + sIdx, pctPerStack, 6, 6.0, 0.6, tick, RunDirector.TicksPerSecond);
                    break;
                }
                case RolanSpellModKind.ExecutionersEdge:
                {
                    if (sample.MaxHitPoints > 0 && sample.HitPoints * 100L <= sample.MaxHitPoints * 40L)
                        mult *= 1.0 + mod.PrimaryValue / 100.0;
                    break;
                }
                case RolanSpellModKind.BossBreaker:
                {
                    if (isBossOrMiniboss)
                        mult *= 1.0 + mod.PrimaryValue / 100.0;
                    break;
                }
                case RolanSpellModKind.FrostbindTether:
                {
                    if (_frostbindAfflictedUntil.TryGetValue(targetKey, out int until) && tick < until)
                        mult *= 1.15; // +15% Crit Rate equivalent bonus vs afflicted
                    if ((!_frostbindIcd.TryGetValue(targetKey, out int nextOk) || tick >= nextOk) &&
                        NextUnitFloat() * 100f < mod.PrimaryValue)
                    {
                        _frostbindIcd[targetKey] = tick + 30;       // 3.0s target ICD
                        _frostbindAfflictedUntil[targetKey] = tick + 30;
                        applyGlaciate = true;
                    }
                    break;
                }
            }
        }

        return mult;
    }

    public void OnAutoCastKill(
        UpgradeId spellId,
        Vector3 deathPos,
        long slainMaxHp,
        int spellDamageCap,
        IGameBridge game,
        ReadOnlySpan<LiveEnemy> live,
        int tick)
    {
        int sIdx = (int)spellId;
        if ((uint)sIdx >= (uint)SpellCount) return;
        if (_spellMods[sIdx] is not { Kind: RolanSpellModKind.ChainDetonation } mod) return;
        if (tick < _chainDetonationNextTick) return;
        _chainDetonationNextTick = tick + 3; // 0.25s global ICD (rounded to 3 ticks at 10 Hz)
        ChainDetonationsTriggered++;
        long raw = (long)Math.Round(Math.Max(1L, slainMaxHp) * (mod.PrimaryValue / 100.0));
        long cap = Math.Max(10_000L, (long)Math.Max(1, spellDamageCap) * 3L);
        int dmg = (int)Math.Clamp(Math.Min(raw, cap), 1L, int.MaxValue);
        TriggerAreaBurst(game, live, deathPos, 5.0f, dmg, MarkerKind.MasteryCoreShockBlast, tick);
    }

    public void TriggerResonanceEchoBurst(
        IGameBridge game,
        ReadOnlySpan<LiveEnemy> live,
        Vector3 center,
        int sourceHitDamage,
        int tick)
    {
        int echoDmg = (int)Math.Clamp(Math.Round(Math.Max(1, sourceHitDamage) * 0.35), 1, int.MaxValue);
        TriggerAreaBurst(game, live, center, 7.0f, echoDmg, MarkerKind.MasteryIoRolanPillar, tick);
    }

    private int ComputeVanguardCleaveDamage(GameFrame frame, Progression progression)
    {
        var party = progression.ComputePartyStats();
        int atk = Math.Max(100, frame.PlayerAttack);
        double normalMult = 1.0 + party.NormalAttackDamageBonus / 100.0;
        double capMult = progression.DamageCapScale;
        double raw = atk * 22.0 * progression.Might * normalMult;
        double cap = 4_500_000.0 * capMult * normalMult;
        return (int)Math.Clamp(Math.Min(raw, cap), 1.0, int.MaxValue);
    }

    private void TriggerAreaBurst(
        IGameBridge game,
        ReadOnlySpan<LiveEnemy> live,
        Vector3 center,
        float radius,
        int damage,
        MarkerKind marker,
        int tick,
        bool applyGlaciate = false,
        int applyVulnerabilityPct = 0,
        int vulnSourceId = 0,
        int vulnMaxStacks = 1,
        float vulnDuration = 0f)
    {
        if (!game.CanDamage || damage <= 0 || !Encounters.ValidPosition(center)) return;
        game.SpawnSpellEffect(marker, center, radius, 1f, 2, playSound: true);
        float radSq = radius * radius;
        foreach (var target in live)
        {
            float dx = target.Position.X - center.X;
            float dz = target.Position.Z - center.Z;
            if (dx * dx + dz * dz > radSq) continue;
            if (!game.TryRead(target.Key, out var sample) || sample.HitPoints <= 0) continue;
            if (!game.Damage(target.Key, damage, out int dealt, out _)) continue;
            DamageDealt += Math.Max(0, dealt);
            if (applyGlaciate)
                game.ApplyStatus(target.Key, GlaciateStatusId, GlaciateDurationSeconds);
            if (applyVulnerabilityPct > 0 && vulnSourceId > 0)
                game.AddEnemyVulnerability(target.Key, vulnSourceId, applyVulnerabilityPct, vulnMaxStacks, vulnDuration, 0f);
        }
    }

    private static string FormatUnlockCountdown(double seconds)
    {
        int total = Math.Max(1, (int)Math.Ceiling(seconds));
        return $"{total / 60}:{total % 60:00}";
    }

    // ---- HUD Snapshot Builder ----

    public RolanShopState BuildShopState(
        int shopId,
        Progression progression,
        int vouchersOwned,
        bool usingRealVouchers,
        uint voucherItemId,
        string voucherSpriteName,
        bool phase2Unlocked,
        double phase2RemainingSeconds,
        string message,
        int messageKind)
    {
        int exCost = FreeSandboxShop ? 0 : RolanCatalog.ExCostVouchers;
        int spellCost = FreeSandboxShop ? 0 : RolanCatalog.SpellModCostVouchers;
        int exLimit = FreeSandboxShop ? 0 : _visitMaxEx;
        int rollLimit = FreeSandboxShop ? 0 : _visitMaxRolls;
        bool exBudgetLeft = FreeSandboxShop || _visitExUsed < _visitMaxEx;
        bool rollBudgetLeft = FreeSandboxShop || _visitRollsUsed < _visitMaxRolls;

        var passives = new RolanPassiveEntryView[PassiveCount];
        for (int i = 0; i < PassiveCount; i++)
        {
            var id = (UpgradeId)(Progression.SpellCount + i);
            var def = RolanCatalog.GetKeystoneByIndex(i);
            int rank = progression.Rank(id);
            int maxRank = Progression.MaxRank(id);
            bool owned = rank > 0;
            bool maxed = rank >= maxRank;
            bool isEx = _passiveEx[i];

            string? exBlock = null;
            if (HasPendingRoll) exBlock = "Decide on your roll first";
            else if (isEx) exBlock = "Already EX. It lasts for this run.";
            else if (!owned) exBlock = "You do not own this passive";
            else if (!maxed) exBlock = $"Needs Lv. {maxRank}";
            else if (!exBudgetLeft) exBlock = "Limit reached for this visit";
            else if (!FreeSandboxShop && vouchersOwned < exCost) exBlock = $"Needs {exCost} Vouchers";

            var subs = GetSubstats(i);
            int locked = GetLockedCount(i);
            int subCost = FreeSandboxShop ? 0 : RolanCatalog.SubstatRollCost(locked);
            string? subBlock = null;
            if (!phase2Unlocked) subBlock = $"Opens in {FormatUnlockCountdown(phase2RemainingSeconds)}";
            else if (HasPendingRoll) subBlock = "Decide on your roll first";
            else if (!owned) subBlock = "You do not own this passive";
            else if (!rollBudgetLeft) subBlock = "Limit reached for this visit";
            else if (!FreeSandboxShop && vouchersOwned < subCost) subBlock = $"Needs {subCost} Voucher{(subCost == 1 ? "" : "s")}";

            passives[i] = new RolanPassiveEntryView(
                PassiveIndex: i,
                UpgradeId: id,
                Name: def.PassiveName,
                Rank: rank,
                MaxRank: maxRank,
                Owned: owned,
                IsMaxed: maxed,
                IsEx: isEx,
                CanPromoteEx: exBlock is null,
                ExBlockReason: exBlock,
                ExStatStep: def.ExStatStep,
                KeystoneName: def.KeystoneName,
                KeystoneDescription: def.Description,
                Substats: subs,
                LockedCount: locked,
                RerollCostVouchers: subCost,
                CanRollSubstats: subBlock is null,
                SubstatBlockReason: subBlock);
        }

        var evolvedList = new List<RolanSpellAugmentEntryView>(Progression.MaxAttackSlots);
        for (int s = 0; s < SpellCount; s++)
        {
            var id = (UpgradeId)s;
            if (!progression.Evolved(id)) continue;
            float coeff = RolanCatalog.CastProcCoeff(id);
            var curMod = _spellMods[s];
            string curName = curMod is { Kind: not RolanSpellModKind.None } cm
                ? $"{RolanCatalog.GetSpellMod(cm.Kind)?.Name ?? cm.Kind.ToString()} ({RolanCatalog.TierLabel(cm.Tier)})"
                : "None";
            string curSummary = RolanCatalog.FormatSpellModSummary(curMod, coeff);
            string? block = null;
            if (!phase2Unlocked) block = $"Opens in {FormatUnlockCountdown(phase2RemainingSeconds)}";
            else if (HasPendingRoll) block = "Decide on your roll first";
            else if (!rollBudgetLeft) block = "Limit reached for this visit";
            else if (!FreeSandboxShop && vouchersOwned < spellCost) block = $"Needs {spellCost} Vouchers";

            evolvedList.Add(new RolanSpellAugmentEntryView(
                SpellIndex: s,
                UpgradeId: id,
                EvolvedName: Progression.GetEvolutionName(id),
                CastProcCoeff: coeff,
                CurrentMod: curMod,
                CurrentModName: curName,
                CurrentModSummary: curSummary,
                RollCostVouchers: spellCost,
                CanRoll: block is null,
                BlockReason: block));
        }

        RolanPendingSubstatOfferView? pendingSub = _pendingSubstat is { } ps
            ? new RolanPendingSubstatOfferView(
                ps.PassiveIndex,
                RolanCatalog.GetKeystoneByIndex(ps.PassiveIndex).PassiveName,
                ps.CurrentSlots,
                ps.CandidateSlots)
            : null;

        RolanPendingSpellModOfferView? pendingMod = null;
        if (_pendingSpellMod is { } pm)
        {
            var sid = (UpgradeId)pm.SpellIndex;
            float coeff = RolanCatalog.CastProcCoeff(sid);
            string curName = pm.CurrentMod is { Kind: not RolanSpellModKind.None } cm
                ? $"{RolanCatalog.GetSpellMod(cm.Kind)?.Name ?? cm.Kind.ToString()} ({RolanCatalog.TierLabel(cm.Tier)})"
                : "None";
            string candName = $"{RolanCatalog.GetSpellMod(pm.CandidateMod.Kind)?.Name ?? pm.CandidateMod.Kind.ToString()} ({RolanCatalog.TierLabel(pm.CandidateMod.Tier)})";
            pendingMod = new RolanPendingSpellModOfferView(
                pm.SpellIndex,
                Progression.GetEvolutionName(sid),
                pm.CurrentMod,
                curName,
                RolanCatalog.FormatSpellModSummary(pm.CurrentMod, coeff),
                pm.CandidateMod,
                candName,
                RolanCatalog.FormatSpellModSummary(pm.CandidateMod, coeff));
        }

        return new RolanShopState(
            ShopId: shopId,
            VouchersOwned: vouchersOwned,
            UsingRealVouchers: usingRealVouchers && !FreeSandboxShop,
            VoucherItemId: voucherItemId,
            VoucherSpriteName: voucherSpriteName,
            Phase2Unlocked: phase2Unlocked,
            Phase2RemainingSeconds: phase2RemainingSeconds,
            ExPromotionsUsed: _visitExUsed,
            ExPromotionLimit: exLimit,
            RollsUsed: _visitRollsUsed,
            RollLimit: rollLimit,
            ExCostVouchers: exCost,
            SpellModCostVouchers: spellCost,
            FortuneExFloorActive: IsEx(UpgradeId.Fortune),
            GoodwillAvailable: GoodwillAvailable,
            Passives: passives,
            EvolvedSpells: evolvedList.ToArray(),
            PendingSubstatRoll: pendingSub,
            PendingSpellModRoll: pendingMod,
            Message: message,
            MessageKind: messageKind);
    }

    private float NextUnitFloat()
    {
        _procRng ^= _procRng << 13;
        _procRng ^= _procRng >> 17;
        _procRng ^= _procRng << 5;
        return (_procRng & 0x00FFFFFFu) / 16777216f;
    }
}
