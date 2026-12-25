namespace ChaosSurvivors;

internal enum VfxBankChannel : byte
{
    SkillSlot = 0,
    SpecialLapide = 1,
    SpecialPhantom = 2,
    SpecialWorld = 3,
}

internal readonly record struct VfxBankRequest(uint ObjectId, VfxBankChannel Channel);

internal enum WorldPropPreloadKind : byte
{
    XpCrystal = 0,
    TreasureChest = 1,
    Sierokarte = 2,
    Historiath = 3,
    WagerAltar = 4,
    Rolan = 5,
}

/// <summary>
/// Pure, testable scheduling and ownership policy preventing opening-wave freezes:
/// 1) Never calls <c>ObjReadWithAppend::Release</c> on an unready asset during live gameplay
///    (GBFR 2.1.1 <c>0x142900700</c> blocks the main thread in <c>WaitForJob</c> <c>0x142326070</c> on refcount 0).
/// 2) Loads attack/rune/mastery VFX banks strictly on demand (when acquired or cast), serialized 1-at-a-time,
///    instead of dumping 43+ unowned hero/boss archives (~1.69 GiB) into <c>LoadObject</c> on Wave 1.
/// 3) Staggers the 9 lightweight <c>EarlyMobs</c> and 6 world props so zero bursts land on the opening spawn frame.
/// </summary>
internal static class VfxWarmupPolicy
{
    internal const uint LapideBankId = 0x28000u;
    internal const uint PhantomFlurryBankId = 0x10d4a00u;
    internal const uint WorldSphereBankId = 0x28300u;
    internal const uint GatekeeperBankId = 0x10d1200u;
    internal const uint ResonanceRingBankId = 0x23100u;
    internal const uint ProtoBahamutBankId = 0x10d0300u;
    internal const uint ProtoBahamutEvoBankId = 0x10d0400u;
    internal const uint ProtoBahamutExplosionBankId = 0x28401u;
    internal const uint RolanArmorExBankId = 0x10000u;        // pl0000: RuneAdamantBulwark shield reflect
    internal const uint RolanMartialForceExBankId = 0x22200u; // em2200: MasterySiegfriedWyrmCleave Vanguard Cleave
    internal const uint RolanVitalityExBankId = 0x10d0200u;   // so0200: MasteryIoRolanPillar Second Wind / Resonance Echo
    internal const uint CoreBankId = 0x7c0000u;

    internal const int EarlyMobPreloadIntervalFrames = 2;
    internal const int EarlyMobHeadStartCount = 4;
    internal const int OpeningEnemyCreateThreshold = 8;
    internal const int OpeningMaxCreatesPerFrame = 1;
    internal const int SteadyMaxCreatesPerFrame = 2;
    internal const int SteadyMaxLoadsPerFrame = 2;
    internal const int DemandedVfxCooldownFrames = 4;
    internal const double InFlightVfxTimeoutSeconds = 2.0;
    internal const double WorldPropInFlightTimeoutSeconds = 3.0;

    internal static VfxBankRequest RequestForBankId(uint bankObjectId) => bankObjectId switch
    {
        LapideBankId => new(LapideBankId, VfxBankChannel.SpecialLapide),
        PhantomFlurryBankId => new(PhantomFlurryBankId, VfxBankChannel.SpecialPhantom),
        WorldSphereBankId => new(WorldSphereBankId, VfxBankChannel.SpecialWorld),
        _ => new(bankObjectId, VfxBankChannel.SkillSlot)
    };

    internal static int MaxCreatesForContextCount(int contextEnemiesCreated, bool isTraining) =>
        isTraining ? SteadyMaxCreatesPerFrame
            : contextEnemiesCreated < OpeningEnemyCreateThreshold ? OpeningMaxCreatesPerFrame : SteadyMaxCreatesPerFrame;

    /// <summary>
    /// Earliest background-preload delay (seconds after quest combat readiness) for each world prop.
    /// Every delay sits well past Wave 1 and well before the earliest possible Hyper arrival
    /// (Sierokarte 60s, Historiath 80s, Rolan 100s, Wager Altar 195s). Explicit live spawns always bypass the delay.
    /// </summary>
    internal static double BackgroundPreloadDelaySeconds(WorldPropPreloadKind kind) => kind switch
    {
        WorldPropPreloadKind.XpCrystal => 0.5,
        WorldPropPreloadKind.TreasureChest => 6.0,
        WorldPropPreloadKind.Sierokarte => 12.0,
        WorldPropPreloadKind.Historiath => 20.0,
        WorldPropPreloadKind.WagerAltar => 28.0,
        WorldPropPreloadKind.Rolan => 36.0,
        _ => 36.0
    };

    /// <summary>Returns the VFX bank request(s) needed by an owned auto-cast attack spell.</summary>
    internal static ReadOnlySpan<VfxBankRequest> BanksForAttack(UpgradeId upgrade) => upgrade switch
    {
        UpgradeId.Lapide => LapideBanks,
        UpgradeId.PhantomFlurry => PhantomBanks,
        UpgradeId.WorldSphere or UpgradeId.EventHorizon or UpgradeId.PrismFracture or UpgradeId.Stormcaller => WorldBanks,
        UpgradeId.GatekeeperSpin => GatekeeperBanks,
        UpgradeId.ResonanceRing => ResonanceBanks,
        UpgradeId.ProtoBahamut => ProtoBahamutBanks,
        _ => []
    };

    /// <summary>Returns the skill-slot VFX bank object ID needed by an installed Rune (0 if core-only).</summary>
    internal static uint BankObjectIdForRune(RuneId rune) => rune switch
    {
        RuneId.ExplosiveCounter or RuneId.ChainLightning or RuneId.AstralOverdrive => 0x10400u, // pl0400 (Io)
        RuneId.CrimsonRetribution or RuneId.BerserkersHeart => 0x11900u,                        // pl1900 (Id)
        RuneId.TempestSurge => 0x27200u,                                                        // em7200 (Furycane)
        RuneId.AegisPulse or RuneId.GlacialNova => 0x10800u,                                    // pl0800 (Lancelot)
        RuneId.SiphoningFang or RuneId.ExecutionersMark or RuneId.ReapersHarvest => 0x12900u,   // pl2900 (Fediel)
        RuneId.PrimalEcho => 0x12100u,                                                          // pl2100 (Sandalphon)
        RuneId.AdamantBulwark => 0x10000u,                                                      // pl0000 (Gran)
        _ => 0u
    };

    /// <summary>
    /// Returns all non-core skill-slot VFX bank object IDs used by <paramref name="kit"/> across its Masteries.
    /// Verified against <see cref="MasteryPresentation"/> and <c>SkillMasteries.Engine.cs</c> by unit tests.
    /// </summary>
    internal static ReadOnlySpan<uint> BankObjectIdsForMasteryKit(HeroMasteryKit kit) => kit switch
    {
        HeroMasteryKit.Beatrix => BeatrixBanks,
        HeroMasteryKit.Cagliostro => CagliostroBanks,
        HeroMasteryKit.Captain => CaptainBanks,
        HeroMasteryKit.Charlotta => CharlottaBanks,
        HeroMasteryKit.Eugen => EugenBanks,
        HeroMasteryKit.Eustace => EustaceBanks,
        HeroMasteryKit.Fediel => FedielBanks,
        HeroMasteryKit.Ferry => FerryBanks,
        HeroMasteryKit.Fraux => FrauxBanks,
        HeroMasteryKit.Gallanza => GallanzaBanks,
        HeroMasteryKit.Ghandagoza => GhandagozaBanks,
        HeroMasteryKit.Id => IdBanks,
        HeroMasteryKit.Io => IoBanks,
        HeroMasteryKit.Katalina => KatalinaBanks,
        HeroMasteryKit.Lancelot => LancelotBanks,
        HeroMasteryKit.Maglielle => MaglielleBanks,
        HeroMasteryKit.Narmaya => NarmayaBanks,
        HeroMasteryKit.Percival => PercivalBanks,
        HeroMasteryKit.Rackam => RackamBanks,
        HeroMasteryKit.Rosetta => RosettaBanks,
        HeroMasteryKit.Sandalphon => SandalphonBanks,
        HeroMasteryKit.Seofon => SeofonBanks,
        HeroMasteryKit.Siegfried => SiegfriedBanks,
        HeroMasteryKit.Tweyen => TweyenBanks,
        HeroMasteryKit.Vane => VaneBanks,
        HeroMasteryKit.Vaseraga => VaseragaBanks,
        HeroMasteryKit.Yodarha => YodarhaBanks,
        HeroMasteryKit.Zeta => ZetaBanks,
        _ => []
    };

    private static readonly VfxBankRequest[] LapideBanks = [new(LapideBankId, VfxBankChannel.SpecialLapide)];
    private static readonly VfxBankRequest[] PhantomBanks = [new(PhantomFlurryBankId, VfxBankChannel.SpecialPhantom)];
    private static readonly VfxBankRequest[] WorldBanks = [new(WorldSphereBankId, VfxBankChannel.SpecialWorld)];
    private static readonly VfxBankRequest[] GatekeeperBanks = [new(GatekeeperBankId, VfxBankChannel.SkillSlot)];
    private static readonly VfxBankRequest[] ResonanceBanks = [new(ResonanceRingBankId, VfxBankChannel.SkillSlot)];
    private static readonly VfxBankRequest[] ProtoBahamutBanks =
    [
        new(ProtoBahamutBankId, VfxBankChannel.SkillSlot),
        new(ProtoBahamutEvoBankId, VfxBankChannel.SkillSlot),
        new(ProtoBahamutExplosionBankId, VfxBankChannel.SkillSlot),
    ];

    private static readonly uint[] BeatrixBanks = [0x27300u];
    private static readonly uint[] CagliostroBanks = [0x10800u, 0x11800u];
    private static readonly uint[] CaptainBanks = [0x11400u, 0x11800u];
    private static readonly uint[] CharlottaBanks = [0x21805u, 0x27700u];
    private static readonly uint[] EugenBanks = [0x10500u, 0x11600u, 0x10d4b00u];
    private static readonly uint[] EustaceBanks = [0x12700u, 0x23100u];
    private static readonly uint[] FedielBanks = [0x12000u, 0x21806u, 0x28300u];
    private static readonly uint[] FerryBanks = [0x10400u, 0x10700u];
    private static readonly uint[] FrauxBanks = [0x12800u, 0x21801u, 0x27700u];
    private static readonly uint[] GallanzaBanks = [0x12400u, 0x22000u];
    private static readonly uint[] GhandagozaBanks = [0x11500u, 0x21800u];
    private static readonly uint[] IdBanks = [0x22200u, 0x22300u];
    private static readonly uint[] IoBanks = [0x10400u, 0x28401u, 0x10d0200u];
    private static readonly uint[] KatalinaBanks = [0x27300u, 0x10d4b00u];
    private static readonly uint[] LancelotBanks = [0x27300u, 0x10d4b00u];
    private static readonly uint[] MaglielleBanks = [0x12500u, 0x27300u, 0x27700u];
    private static readonly uint[] NarmayaBanks = [0x11400u];
    private static readonly uint[] PercivalBanks = [0x11600u, 0x21801u, 0x27100u];
    private static readonly uint[] RackamBanks = [0x10300u, 0x10500u];
    private static readonly uint[] RosettaBanks = [0x10600u, 0x22200u];
    private static readonly uint[] SandalphonBanks = [0x21805u, 0x27300u];
    private static readonly uint[] SeofonBanks = [0x12200u, 0x28000u];
    private static readonly uint[] SiegfriedBanks = [0x20005u, 0x22200u];
    private static readonly uint[] TweyenBanks = [0x20103u, 0x28100u];
    private static readonly uint[] VaneBanks = [0x20500u, 0x22000u];
    private static readonly uint[] VaseragaBanks = [0x11700u, 0x21806u, 0x27310u];
    private static readonly uint[] YodarhaBanks = [0x27200u];
    private static readonly uint[] ZetaBanks = [0x10300u, 0x11600u];
}

/// <summary>
/// Holds native <c>ObjReadWithAppend</c> asset handles whose refcount drop would otherwise block the main thread
/// inside <c>WaitForJob</c> (<c>0x142326070</c>) if released while still loading. Drains only once ready, with an
/// explicit blocking flush for quest/sandbox teardown so zero handles ever leak.
/// </summary>
internal sealed class DeferredAssetReleaser
{
    private readonly List<nint> _pending = new(16);

    public int PendingCount => _pending.Count;

    public bool ReleaseOrDefer(nint asset, Func<nint, bool> isReady, Action<nint> release, bool allowBlocking = false)
    {
        if (asset == 0) return false;
        if (allowBlocking || isReady(asset))
        {
            release(asset);
            return true;
        }
        // Duplicate pointers are allowed here because each call owns a distinct refcount increment (e.g., two
        // canceled spawn requests for the same model hold refcount += 2 and must emit two Release() calls).
        _pending.Add(asset);
        return false;
    }

    public int Pump(Func<nint, bool> isReady, Action<nint> release, int maxPerFrame = 2)
    {
        if (_pending.Count == 0 || maxPerFrame <= 0) return 0;
        int released = 0;
        for (int i = _pending.Count - 1; i >= 0 && released < maxPerFrame; i--)
        {
            var asset = _pending[i];
            if (!isReady(asset)) continue;
            _pending.RemoveAt(i);
            release(asset);
            released++;
        }
        return released;
    }

    public int FlushAll(Action<nint> release)
    {
        int released = 0;
        while (_pending.Count > 0)
        {
            int last = _pending.Count - 1;
            var asset = _pending[last];
            _pending.RemoveAt(last);
            release(asset);
            released++;
        }
        return released;
    }
}

internal enum VfxBankStartOutcome : byte
{
    Failed = 0,
    Started = 1,
    AlreadyReady = 2,
    RetryLater = 3,
}

/// <summary>
/// Serialized 1-at-a-time VFX bank demand queue. Never starts a second <c>LoadObject</c> until the active
/// in-flight bank finishes loading (or hits its failsafe timeout), preventing multi-archive I/O &amp; VRAM storms.
/// </summary>
internal sealed class DemandedVfxBankQueue
{
    private readonly Queue<VfxBankRequest> _queue = new(16);
    private readonly HashSet<VfxBankRequest> _queuedOrStarted = [];
    private VfxBankRequest? _inFlight;
    private long _inFlightStartedAt;
    private int _cooldownFrames;

    public int QueuedCount => _queue.Count;
    public bool HasInFlight => _inFlight is not null;
    public int TotalDemanded => _queuedOrStarted.Count;

    public bool IsPendingOrLoading(VfxBankRequest request) =>
        _inFlight == request || _queue.Contains(request);

    public bool Enqueue(VfxBankRequest request)
    {
        if (request.ObjectId == 0 || request.ObjectId == VfxWarmupPolicy.CoreBankId)
            return false;
        if (!_queuedOrStarted.Add(request))
            return false;
        _queue.Enqueue(request);
        return true;
    }

    /// <summary>
    /// Advances the queue by at most one <paramref name="startLoad"/> call.
    /// </summary>
    public bool Pump(
        long nowTimestamp,
        long timestampFrequency,
        Func<VfxBankRequest, bool> isReady,
        Func<VfxBankRequest, VfxBankStartOutcome> startLoad)
    {
        if (_inFlight is { } active)
        {
            double elapsed = timestampFrequency > 0
                ? Math.Max(0.0, (nowTimestamp - _inFlightStartedAt) / (double)timestampFrequency)
                : VfxWarmupPolicy.InFlightVfxTimeoutSeconds;
            if (!isReady(active) && elapsed < VfxWarmupPolicy.InFlightVfxTimeoutSeconds)
                return false;
            _inFlight = null;
            _cooldownFrames = VfxWarmupPolicy.DemandedVfxCooldownFrames;
            return false;
        }

        if (_cooldownFrames > 0)
        {
            _cooldownFrames--;
            return false;
        }

        while (_queue.Count > 0)
        {
            var next = _queue.Dequeue();
            if (isReady(next)) continue;
            switch (startLoad(next))
            {
                case VfxBankStartOutcome.Started:
                    if (!isReady(next))
                    {
                        _inFlight = next;
                        _inFlightStartedAt = nowTimestamp;
                    }
                    else
                    {
                        _cooldownFrames = VfxWarmupPolicy.DemandedVfxCooldownFrames;
                    }
                    return true;
                case VfxBankStartOutcome.AlreadyReady:
                    _cooldownFrames = VfxWarmupPolicy.DemandedVfxCooldownFrames;
                    return true;
                case VfxBankStartOutcome.RetryLater:
                    _queue.Enqueue(next);
                    _cooldownFrames = VfxWarmupPolicy.DemandedVfxCooldownFrames;
                    return false;
            }
        }
        return false;
    }

    public void ShiftTimestamps(long elapsed)
    {
        if (elapsed > 0 && _inFlight is not null)
            _inFlightStartedAt += elapsed;
    }

    public void Reset()
    {
        _queue.Clear();
        _queuedOrStarted.Clear();
        _inFlight = null;
        _inFlightStartedAt = 0;
        _cooldownFrames = 0;
    }
}

/// <summary>
/// Tracks owned attacks, runes, hero mastery kits, and Rolan EX/spell-mod banks per run/sandbox session
/// and emits idempotent on-demand <c>IGameBridge.Warmup*Vfx</c> calls only once an item is actually owned.
/// </summary>
internal struct OwnedVfxWarmupTracker
{
    private ulong _attackMask;
    private ulong _runeMask;
    private ulong _masteryKitMask;
    private uint _rolanMask;

    public void Reset()
    {
        _attackMask = 0;
        _runeMask = 0;
        _masteryKitMask = 0;
        _rolanMask = 0;
    }

    public void Sync(
        IGameBridge game,
        GameFrame frame,
        Progression? progression,
        RuneLoadout runes,
        SkillMasteryLoadout masteries,
        RolanState? rolan = null)
    {
        if (progression is not null)
        {
            for (int i = 0; i < Progression.SpellCount; i++)
            {
                var id = (UpgradeId)i;
                ulong bit = 1UL << i;
                if ((_attackMask & bit) == 0 && progression.Rank(id) > 0)
                {
                    _attackMask |= bit;
                    game.WarmupAttackVfx(id);
                }
            }
        }

        for (int slot = 0; slot < 4; slot++)
        {
            if (runes.EquippedCount(slot) > 0)
            {
                for (int r = 0; r < RuneCatalog.All.Length; r++)
                {
                    ulong bit = 1UL << r;
                    if ((_runeMask & bit) != 0) continue;
                    var runeId = RuneCatalog.All[r].Id;
                    if (runes.GetStars(slot, runeId) > 0)
                    {
                        _runeMask |= bit;
                        game.WarmupRuneVfx(runeId);
                    }
                }
            }

            if (masteries.EquippedCount(slot) > 0 && frame.PartyMembers is { } members)
            {
                for (int m = 0; m < members.Length; m++)
                {
                    if (members[m].Slot != slot) continue;
                    var kit = SkillMasteryCatalog.ResolveKit(members[m].HeroObjectId);
                    int kitIdx = (int)kit;
                    if ((uint)kitIdx < 64u)
                    {
                        ulong bit = 1UL << kitIdx;
                        if ((_masteryKitMask & bit) == 0)
                        {
                            _masteryKitMask |= bit;
                            game.WarmupMasteryVfx(kit);
                        }
                    }
                    break;
                }
            }
        }

        if (rolan is not null)
        {
            if ((_rolanMask & 1u) == 0 && rolan.IsEx(UpgradeId.Armor))
            {
                _rolanMask |= 1u;
                game.WarmupVfxBank(VfxWarmupPolicy.RolanArmorExBankId);
            }
            if ((_rolanMask & 2u) == 0 && rolan.IsEx(UpgradeId.MartialForce))
            {
                _rolanMask |= 2u;
                game.WarmupVfxBank(VfxWarmupPolicy.RolanMartialForceExBankId);
            }
            if ((_rolanMask & 4u) == 0 && (rolan.IsEx(UpgradeId.Vitality) || rolan.IsEx(UpgradeId.PrimalResonance)))
            {
                _rolanMask |= 4u;
                game.WarmupVfxBank(VfxWarmupPolicy.RolanVitalityExBankId);
            }
        }
    }
}
