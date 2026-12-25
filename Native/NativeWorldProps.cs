using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge
{
    private const uint XpCrystalObjectId = 0xf5162u;    // BaLyriaCrystal (ba5162 glowing 3D crystal mesh)
    private const uint SierokarteObjectId = 0x10a0200u; // Np0200 (real Sierokarte NPC model, NormalNpcWeapon)
    private const uint HistoriathObjectId = 0x10a0400u; // Np0400 (real Historiath NPC model, Np0400 vtable 0x5e23230)
    private const uint RolanObjectId = 0x10a0301u;      // Np0301 (Folca village Rolan NPC model, Np0301 vtable 0x5e2c4b0)
    private const uint BaRouletteObjectId = 0x0fb100u;  // BaRoulette (Conflux roulette wheel, bab100, vtable 0x5eae8a0)
    private const int MaxXpCreatesPerFrame = 4;
    private const int MaxXpRetiresPerFrame = 8;
    private const int MoneyWalletRupiesOffset = 0x30;
    private const int MoneyWalletMspOffset = 0x98;
    private const int MoneyWalletSpinlockOffset = 0x600;
    private const int MoneyWalletMspSpinlockOffset = 0x604;
    private const int BehaviorObjectIdOffset = 0x1fc;

    private sealed class PhysicalXpShard
    {
        public int Id;
        public nint Context;
        public Vector3 Position;
        public int Experience;
        public float Phase;
        public float LastScale;
        public EntityHandle Handle;
        public nint Behavior;
        public bool Ready;
        public bool Unavailable;
        public long RetireAt;
        public int RetireAttempts;
    }

    private sealed class PhysicalSierokarte
    {
        public int Id;
        public nint Context;
        public Vector3 Position;
        public EntityHandle Handle;
        public nint Behavior;
        public bool Ready;
        public bool Unavailable;
        public long RetireAt;
        public int RetireAttempts;
    }

    private readonly Dictionary<int, PhysicalXpShard> _xpShards = [];
    private readonly List<int> _retiredXpIds = new(32);
    private readonly Dictionary<int, PhysicalSierokarte> _sierokartes = [];
    private readonly List<int> _retiredSieroIds = new(4);
    private readonly Dictionary<int, PhysicalSierokarte> _historiaths = [];
    private readonly List<int> _retiredHistoriathIds = new(4);
    private readonly Dictionary<int, PhysicalSierokarte> _wagerAltars = [];
    private readonly List<int> _retiredWagerAltarIds = new(4);
    private readonly Dictionary<int, PhysicalSierokarte> _rolans = [];
    private readonly List<int> _retiredRolanIds = new(4);
    private nint _rolanAsset;
    private int _nextRolanId;
    private bool _rolanLoadAttempted, _rolanSpawnLogged;
    private readonly ConcurrentQueue<CombatEvent> _combatEvents = new();
    private readonly ConcurrentQueue<int> _bulwarkGuardProcs = new();
    private RolanDefenseLedger? _rolanDefense;
    private readonly PartyMemberRuntimeMods[] _memberMods = new PartyMemberRuntimeMods[4];
    private readonly int[] _bulwarkNextReadyTick = new int[4];
    private volatile int _memberModsCurrentTick;
    private uint _bulwarkRng = 0x5A17C0DEu;
    private readonly Dictionary<nint, string> _partyNameCache = [];
    private readonly Dictionary<nint, uint> _partyObjectIdCache = [];
    private nint _xpCrystalAsset;
    private nint _sierokarteAsset;
    private nint _historiathAsset;
    private nint _wagerAltarAsset;
    private int _nextXpShardId;
    private int _nextSierokarteId;
    private int _nextHistoriathId;
    private int _nextWagerAltarId;
    private bool _xpLoadAttempted, _xpSpawnLogged;
    private bool _sieroLoadAttempted, _sieroSpawnLogged;
    private bool _historiathLoadAttempted, _historiathSpawnLogged;
    private bool _wagerAltarLoadAttempted, _wagerAltarSpawnLogged;
    private int _xpLoadAttempts, _sieroLoadAttempts, _historiathLoadAttempts, _wagerAltarLoadAttempts, _rolanLoadAttempts;
    private double _xpSpinTime;

    public bool HasPhysicalXpShards => _symbols.XpCrystalVerified;
    public bool HasPhysicalSierokarte => _symbols.SierokarteVerified;
    public bool HasPhysicalHistoriath => _symbols.HistoriathVerified;
    public bool HasPhysicalRolan => _symbols.RolanVerified;

    private static float XpShardScaleFor(int experience) =>
        experience >= 100 ? 0.44f : experience >= 25 ? 0.32f : 0.24f;

    public int SpawnXpShard(Vector3 position, int experience)
    {
        nint ownerCtx = ActiveOwnerContext;
        if (!OnStageThread || !_symbols.XpCrystalVerified || ownerCtx == 0 || !IsCombatFrame || _ending || !Encounters.ValidPosition(position))
            return 0;
        int id = ++_nextXpShardId;
        var pos = _trainingActive
            ? new Vector3(position.X, position.Y + 0.45f, position.Z)
            : new Vector3(ClampTreasureChestPosition(position).X, 0.45f, ClampTreasureChestPosition(position).Z);
        _xpShards[id] = new PhysicalXpShard
        {
            Id = id,
            Context = ownerCtx,
            Position = pos,
            Experience = Math.Max(1, experience),
            Phase = (id * 1.6180339f) % (MathF.PI * 2f),
            LastScale = XpShardScaleFor(experience),
        };
        return id;
    }

    public void UpdateXpShard(int shardId, Vector3 position, int experience)
    {
        if (!OnStageThread || !_xpShards.TryGetValue(shardId, out var shard) || shard.RetireAt != 0)
            return;
        shard.Experience = Math.Max(1, experience);
        if (Encounters.ValidPosition(position))
        {
            shard.Position = _trainingActive
                ? new Vector3(position.X, position.Y + 0.45f, position.Z)
                : new Vector3(ClampTreasureChestPosition(position).X, 0.45f, ClampTreasureChestPosition(position).Z);
        }
        float desiredScale = XpShardScaleFor(shard.Experience);
        if (shard.Ready && MathF.Abs(desiredScale - shard.LastScale) > 0.02f &&
            shard.Behavior != 0 && Live(shard.Handle))
        {
            shard.LastScale = desiredScale;
            TrySetModelScale(shard.Behavior, new Vector3(desiredScale));
        }
    }

    public bool IsXpShardReady(int shardId) =>
        _xpShards.TryGetValue(shardId, out var shard) && shard.Ready && !shard.Unavailable && shard.RetireAt == 0;

    public void RetireXpShard(int shardId)
    {
        if (!_xpShards.TryGetValue(shardId, out var shard)) return;
        shard.Ready = false;
        if (shard.Handle.Object == 0)
        {
            _xpShards.Remove(shardId);
            return;
        }
        shard.RetireAt = Stopwatch.GetTimestamp();
    }

    private void RetireAllXpShards(nint context, bool allowBlocking = false)
    {
        var now = Stopwatch.GetTimestamp();
        _retiredXpIds.Clear();
        foreach (var (id, shard) in _xpShards)
        {
            if (shard.Context != context) continue;
            if (shard.Handle.Object == 0)
                _retiredXpIds.Add(id);
            else
            {
                shard.Ready = false;
                shard.RetireAt = now;
            }
        }
        foreach (var id in _retiredXpIds) _xpShards.Remove(id);
        _xpLoadAttempted = _xpSpawnLogged = false;
        _xpLoadAttempts = 0;
        ReleaseXpCrystalAssetWhenIdle(allowBlocking);
    }

    private void ReleaseXpCrystalAssetWhenIdle(bool allowBlocking = false)
    {
        if (_xpShards.Values.Any(s => s.Handle.Object != 0 && !ConfirmedEffectDead(s.Handle))) return;
        var asset = _xpCrystalAsset;
        _xpCrystalAsset = 0;
        ClearTrackedWorldProp(asset);
        ReleaseAssetSafely(asset, allowBlocking);
    }

    private void PumpXpShards(nint context, bool frozen)
    {
        if (!_symbols.XpCrystalVerified) return;

        bool allowLoads = context != 0 && !_ending && !_faulted && (context != TrainingContextSentinel || _trainingActive);
        if (allowLoads && !_xpLoadAttempted && CanCreateObject())
        {
            bool urgent = _xpShards.Count > 0;
            if (urgent || CanStartBackgroundWorldPropPreload(WorldPropPreloadKind.XpCrystal))
                TryStartWorldPropLoad(XpCrystalObjectId, ref _xpCrystalAsset, ref _xpLoadAttempted, ref _xpLoadAttempts, trackBackground: !urgent);
        }

        if (_xpShards.Count == 0)
        {
            if (context == 0) ReleaseXpCrystalAssetWhenIdle();
            return;
        }

        if (!frozen) _xpSpinTime += 1.0 / 60.0;

        bool assetReady = _xpCrystalAsset != 0 &&
            TryAssetSlots(_xpCrystalAsset, out var readyFn, out _) &&
            ((delegate* unmanaged<nint, byte>)readyFn)(_xpCrystalAsset) != 0;
        bool canCreate = !frozen && !_ending && context != 0 && assetReady && CanCreateObject();
        int created = 0;
        int retired = 0;
        var now = Stopwatch.GetTimestamp();
        _retiredXpIds.Clear();

        foreach (var (id, shard) in _xpShards)
        {
            if (shard.Handle.Object == 0)
            {
                if (shard.Unavailable || shard.Context != context || _ending || shard.RetireAt != 0)
                {
                    _retiredXpIds.Add(id);
                    continue;
                }
                if (canCreate && created < MaxXpCreatesPerFrame)
                {
                    TryCreatePhysicalXpShard(shard);
                    created++;
                }
                continue;
            }

            if (!Live(shard.Handle))
            {
                if (ConfirmedEffectDead(shard.Handle))
                    _retiredXpIds.Add(id);
                continue;
            }

            if (shard.RetireAt != 0)
            {
                if (now >= shard.RetireAt && (shard.Context != context || !frozen) && retired < MaxXpRetiresPerFrame)
                {
                    shard.RetireAt = now + Stopwatch.Frequency / 2;
                    shard.RetireAttempts++;
                    ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(shard.Handle.Object);
                    if (shard.RetireAttempts >= 6) shard.RetireAt = now + Stopwatch.Frequency * 3;
                    retired++;
                }
                continue;
            }

            // Gently hover and spin live 3D XP crystals on the arena floor.
            if (!frozen && shard.Ready && shard.Behavior != 0 &&
                ReadMemory(shard.Handle.Object + ObjectBehavior, out nint actualBeh) && actualBeh == shard.Behavior)
            {
                float t = (float)_xpSpinTime;
                float bobY = shard.Position.Y - 0.03f + 0.14f * MathF.Sin(t * 3.1f + shard.Phase);
                float yaw = (t * 2.1f + shard.Phase) % (MathF.PI * 2f);
                TrySetModelPosRot(shard.Behavior, new Vector3(shard.Position.X, bobY, shard.Position.Z), new Vector3(0f, yaw, 0f));
            }
        }

        foreach (var id in _retiredXpIds) _xpShards.Remove(id);
        if (context == 0) ReleaseXpCrystalAssetWhenIdle();
    }

    private void TryCreatePhysicalXpShard(PhysicalXpShard shard)
    {
        try
        {
            nint asset = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&asset, XpCrystalObjectId, 0);
            if (asset == 0 && _xpCrystalAsset != 0 &&
                ReadMemory(_xpCrystalAsset, out nint aVt) && _symbols.IsVtable(aVt) &&
                ReadMemory(aVt + 0x60, out nint addRefFn) && _symbols.IsCode(addRefFn))
            {
                ((delegate* unmanaged<nint, void>)addRefFn)(_xpCrystalAsset);
                asset = _xpCrystalAsset;
            }
            if (asset == 0) return;

            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            var site = shard.Position;
            (transform[16], transform[17], transform[18], transform[19]) = (site.X, site.Y, site.Z, 1f);
            transform[21] = shard.Phase;
            transform[23] = 1f;
            float sc = XpShardScaleFor(shard.Experience);
            shard.LastScale = sc;
            (transform[24], transform[25], transform[26], transform[27]) = (sc, sc, sc, 1f);
            *(ushort*)(desc + 0x78) = ushort.MaxValue;
            *(int*)(desc + 0x8c) = -1;
            *(int*)(desc + 0x90) = -1;
            *(long*)(desc + 0x98) = -1;
            *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
            *(ulong*)(desc + 0xa8) = 0xffffffff;
            *(long*)(desc + 0xb8) = -2;

            nint* name = stackalloc nint[2] { _symbols.XpCrystalName, 0xe }; // "BaLyriaCrystal"
            var owned = asset;
            var obj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
            if (owned != 0) ReleaseAssetSafely(owned);
            if (obj == 0) return;

            if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle) ||
                !ReadMemory(obj + ObjectBehavior, out nint beh) ||
                !ReadMemory(beh, out nint vt) || vt != _symbols.BaLyriaCrystalVtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
                shard.Unavailable = true;
                return;
            }

            DisableChestTargetability(beh);
            TrySetModelScale(beh, new Vector3(sc));
            shard.Handle = handle;
            shard.Behavior = beh;
            shard.Ready = true;
            if (!_xpSpawnLogged)
            {
                _xpSpawnLogged = true;
                _log($"physical XP shards: spawned native BaLyriaCrystal (0xf5162, scale {sc:F2}, handle {handle.Index})");
            }
        }
        catch (Exception e)
        {
            _log($"physical XP shard spawn fault ({e.GetType().Name}: {e.Message})");
            shard.Unavailable = true;
        }
    }

    // ---- Physical 3D Sierokarte Traveling Merchant (Np0400, 0x10a0400) ----

    public int SpawnSierokarte(Vector3 position)
    {
        nint ownerCtx = ActiveOwnerContext;
        if (!OnStageThread || !_symbols.SierokarteVerified || ownerCtx == 0 || !IsCombatFrame || _ending || !Encounters.ValidPosition(position))
            return 0;
        int id = ++_nextSierokarteId;
        var pos = _trainingActive
            ? position
            : new Vector3(ClampTreasureChestPosition(position).X, 0f, ClampTreasureChestPosition(position).Z);
        _sierokartes[id] = new PhysicalSierokarte
        {
            Id = id,
            Context = ownerCtx,
            Position = pos,
        };
        return id;
    }

    public bool TryGetSierokartePosition(int merchantId, out Vector3 position)
    {
        position = default;
        if (!_sierokartes.TryGetValue(merchantId, out var npc)) return false;
        if (npc.Ready && npc.Behavior != 0 && Live(npc.Handle) && TryPosition(npc.Behavior, out var livePos))
        {
            npc.Position = livePos;
            position = livePos;
            return true;
        }
        position = npc.Position;
        return Encounters.ValidPosition(position);
    }

    public bool IsSierokarteReady(int merchantId) =>
        _sierokartes.TryGetValue(merchantId, out var npc) && npc.Ready && !npc.Unavailable && npc.RetireAt == 0;

    public void RetireSierokarte(int merchantId)
    {
        if (!_sierokartes.TryGetValue(merchantId, out var npc)) return;
        npc.Ready = false;
        if (npc.Handle.Object == 0)
        {
            _sierokartes.Remove(merchantId);
            return;
        }
        npc.RetireAt = Stopwatch.GetTimestamp();
    }

    private void RetireAllSierokarte(nint context, bool allowBlocking = false)
    {
        var now = Stopwatch.GetTimestamp();
        _retiredSieroIds.Clear();
        foreach (var (id, npc) in _sierokartes)
        {
            if (npc.Context != context) continue;
            if (npc.Handle.Object == 0)
                _retiredSieroIds.Add(id);
            else
            {
                npc.Ready = false;
                npc.RetireAt = now;
            }
        }
        foreach (var id in _retiredSieroIds) _sierokartes.Remove(id);
        _sieroLoadAttempted = _sieroSpawnLogged = false;
        _sieroLoadAttempts = 0;
        ReleaseSierokarteAssetWhenIdle(allowBlocking);
    }

    private void ReleaseSierokarteAssetWhenIdle(bool allowBlocking = false)
    {
        if (_sierokartes.Values.Any(n => n.Handle.Object != 0 && !ConfirmedEffectDead(n.Handle))) return;
        var asset = _sierokarteAsset;
        _sierokarteAsset = 0;
        ClearTrackedWorldProp(asset);
        ReleaseAssetSafely(asset, allowBlocking);
    }

    private void PumpSierokarte(nint context, bool frozen)
    {
        if (!_symbols.SierokarteVerified) return;

        bool allowLoads = context != 0 && !_ending && !_faulted && (context != TrainingContextSentinel || _trainingActive);
        if (allowLoads && !_sieroLoadAttempted && CanCreateObject())
        {
            bool urgent = _sierokartes.Count > 0;
            if (urgent || CanStartBackgroundWorldPropPreload(WorldPropPreloadKind.Sierokarte))
                TryStartWorldPropLoad(SierokarteObjectId, ref _sierokarteAsset, ref _sieroLoadAttempted, ref _sieroLoadAttempts, trackBackground: !urgent);
        }

        if (_sierokartes.Count == 0)
        {
            if (context == 0) ReleaseSierokarteAssetWhenIdle();
            return;
        }

        bool assetReady = _sierokarteAsset != 0 &&
            TryAssetSlots(_sierokarteAsset, out var readyFn, out _) &&
            ((delegate* unmanaged<nint, byte>)readyFn)(_sierokarteAsset) != 0;
        bool canCreate = !frozen && !_ending && context != 0 && assetReady && CanCreateObject();
        var now = Stopwatch.GetTimestamp();
        _retiredSieroIds.Clear();

        foreach (var (id, npc) in _sierokartes)
        {
            if (npc.Handle.Object == 0)
            {
                if (npc.Unavailable || npc.Context != context || _ending || npc.RetireAt != 0)
                {
                    _retiredSieroIds.Add(id);
                    continue;
                }
                if (canCreate)
                    TryCreatePhysicalSierokarte(npc);
                continue;
            }

            if (!Live(npc.Handle))
            {
                if (ConfirmedEffectDead(npc.Handle))
                    _retiredSieroIds.Add(id);
                continue;
            }

            if (npc.RetireAt != 0)
            {
                if (now >= npc.RetireAt && (npc.Context != context || !frozen))
                {
                    npc.RetireAt = now + Stopwatch.Frequency / 2;
                    npc.RetireAttempts++;
                    ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(npc.Handle.Object);
                    if (npc.RetireAttempts >= 6) npc.RetireAt = now + Stopwatch.Frequency * 3;
                }
                continue;
            }

            // Keep Sierokarte grounded and facing toward the player.
            if (!frozen && npc.Ready && npc.Behavior != 0 &&
                ReadMemory(npc.Handle.Object + ObjectBehavior, out nint actualBeh) && actualBeh == npc.Behavior &&
                Encounters.ValidPosition(Frame.PlayerPosition))
            {
                float yaw = MathF.Atan2(Frame.PlayerPosition.X - npc.Position.X, Frame.PlayerPosition.Z - npc.Position.Z);
                TrySetModelPos(npc.Behavior, npc.Position);
                TrySetModelRot(npc.Behavior, new Vector3(0f, yaw, 0f));
            }
        }

        foreach (var id in _retiredSieroIds) _sierokartes.Remove(id);
        if (context == 0) ReleaseSierokarteAssetWhenIdle();
    }

    private void TryCreatePhysicalSierokarte(PhysicalSierokarte npc)
    {
        try
        {
            nint asset = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&asset, SierokarteObjectId, 0);
            if (asset == 0 && _sierokarteAsset != 0 &&
                ReadMemory(_sierokarteAsset, out nint aVt) && _symbols.IsVtable(aVt) &&
                ReadMemory(aVt + 0x60, out nint addRefFn) && _symbols.IsCode(addRefFn))
            {
                ((delegate* unmanaged<nint, void>)addRefFn)(_sierokarteAsset);
                asset = _sierokarteAsset;
            }
            if (asset == 0) return;

            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            var site = npc.Position;
            (transform[16], transform[17], transform[18], transform[19]) = (site.X, site.Y, site.Z, 1f);
            transform[21] = MathF.Atan2(Frame.PlayerPosition.X - site.X, Frame.PlayerPosition.Z - site.Z);
            transform[23] = 1f;
            transform[24] = transform[25] = transform[26] = transform[27] = 1f;
            *(ushort*)(desc + 0x78) = ushort.MaxValue;
            *(int*)(desc + 0x8c) = -1;
            *(int*)(desc + 0x90) = -1;
            *(long*)(desc + 0x98) = -1;
            *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
            *(ulong*)(desc + 0xa8) = 0xffffffff;
            *(long*)(desc + 0xb8) = -2;

            nint* name = stackalloc nint[2] { _symbols.SierokarteName, 15 }; // "NormalNpcWeapon"
            var owned = asset;
            var obj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
            if (owned != 0) ReleaseAssetSafely(owned);
            if (obj == 0) return;

            if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle) ||
                !ReadMemory(obj + ObjectBehavior, out nint beh) ||
                !ReadMemory(beh, out nint vt) || vt != _symbols.NormalNpcWeaponVtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
                npc.Unavailable = true;
                return;
            }

            DisableChestTargetability(beh);
            npc.Handle = handle;
            npc.Behavior = beh;
            npc.Ready = true;
            if (!_sieroSpawnLogged)
            {
                _sieroSpawnLogged = true;
                _log($"sierokarte merchant: spawned native Np0200 NormalNpcWeapon (0x10a0200, handle {handle.Index})");
            }
        }
        catch (Exception e)
        {
            _log($"sierokarte merchant spawn fault ({e.GetType().Name}: {e.Message})");
            npc.Unavailable = true;
        }
    }

    // ---- Physical 3D Historiath Traveling Skill Master (Np0400, 0x10a0400) ----

    public int SpawnHistoriath(Vector3 position)
    {
        nint ownerCtx = ActiveOwnerContext;
        if (!OnStageThread || !_symbols.HistoriathVerified || ownerCtx == 0 || !IsCombatFrame || _ending || !Encounters.ValidPosition(position))
            return 0;
        int id = ++_nextHistoriathId;
        var pos = _trainingActive
            ? position
            : new Vector3(ClampTreasureChestPosition(position).X, 0f, ClampTreasureChestPosition(position).Z);
        _historiaths[id] = new PhysicalSierokarte
        {
            Id = id,
            Context = ownerCtx,
            Position = pos,
        };
        return id;
    }

    public bool TryGetHistoriathPosition(int merchantId, out Vector3 position)
    {
        position = default;
        if (!_historiaths.TryGetValue(merchantId, out var npc)) return false;
        if (npc.Ready && npc.Behavior != 0 && Live(npc.Handle) && TryPosition(npc.Behavior, out var livePos))
        {
            npc.Position = livePos;
            position = livePos;
            return true;
        }
        position = npc.Position;
        return Encounters.ValidPosition(position);
    }

    public bool IsHistoriathReady(int merchantId) =>
        _historiaths.TryGetValue(merchantId, out var npc) && npc.Ready && !npc.Unavailable && npc.RetireAt == 0;

    public void RetireHistoriath(int merchantId)
    {
        if (!_historiaths.TryGetValue(merchantId, out var npc)) return;
        npc.Ready = false;
        if (npc.Handle.Object == 0)
        {
            _historiaths.Remove(merchantId);
            return;
        }
        npc.RetireAt = Stopwatch.GetTimestamp();
    }

    private void RetireAllHistoriath(nint context, bool allowBlocking = false)
    {
        var now = Stopwatch.GetTimestamp();
        _retiredHistoriathIds.Clear();
        foreach (var (id, npc) in _historiaths)
        {
            if (npc.Context != context) continue;
            if (npc.Handle.Object == 0)
                _retiredHistoriathIds.Add(id);
            else
            {
                npc.Ready = false;
                npc.RetireAt = now;
            }
        }
        foreach (var id in _retiredHistoriathIds) _historiaths.Remove(id);
        _historiathLoadAttempted = _historiathSpawnLogged = false;
        _historiathLoadAttempts = 0;
        ReleaseHistoriathAssetWhenIdle(allowBlocking);
    }

    private void ReleaseHistoriathAssetWhenIdle(bool allowBlocking = false)
    {
        if (_historiaths.Values.Any(n => n.Handle.Object != 0 && !ConfirmedEffectDead(n.Handle))) return;
        var asset = _historiathAsset;
        _historiathAsset = 0;
        ClearTrackedWorldProp(asset);
        ReleaseAssetSafely(asset, allowBlocking);
    }

    private void PumpHistoriath(nint context, bool frozen)
    {
        if (!_symbols.HistoriathVerified) return;

        bool allowLoads = context != 0 && !_ending && !_faulted && (context != TrainingContextSentinel || _trainingActive);
        if (allowLoads && !_historiathLoadAttempted && CanCreateObject())
        {
            bool urgent = _historiaths.Count > 0;
            if (urgent || CanStartBackgroundWorldPropPreload(WorldPropPreloadKind.Historiath))
                TryStartWorldPropLoad(HistoriathObjectId, ref _historiathAsset, ref _historiathLoadAttempted, ref _historiathLoadAttempts, trackBackground: !urgent);
        }

        if (_historiaths.Count == 0)
        {
            if (context == 0) ReleaseHistoriathAssetWhenIdle();
            return;
        }

        bool assetReady = _historiathAsset != 0 &&
            TryAssetSlots(_historiathAsset, out var readyFn, out _) &&
            ((delegate* unmanaged<nint, byte>)readyFn)(_historiathAsset) != 0;
        bool canCreate = !frozen && !_ending && context != 0 && assetReady && CanCreateObject();
        var now = Stopwatch.GetTimestamp();
        _retiredHistoriathIds.Clear();

        foreach (var (id, npc) in _historiaths)
        {
            if (npc.Handle.Object == 0)
            {
                if (npc.Unavailable || npc.Context != context || _ending || npc.RetireAt != 0)
                {
                    _retiredHistoriathIds.Add(id);
                    continue;
                }
                if (canCreate)
                    TryCreatePhysicalHistoriath(npc);
                continue;
            }

            if (!Live(npc.Handle))
            {
                if (ConfirmedEffectDead(npc.Handle))
                    _retiredHistoriathIds.Add(id);
                continue;
            }

            if (npc.RetireAt != 0)
            {
                if (now >= npc.RetireAt && (npc.Context != context || !frozen))
                {
                    npc.RetireAt = now + Stopwatch.Frequency / 2;
                    npc.RetireAttempts++;
                    ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(npc.Handle.Object);
                    if (npc.RetireAttempts >= 6) npc.RetireAt = now + Stopwatch.Frequency * 3;
                }
                continue;
            }

            // Keep Historiath grounded and facing toward the player.
            if (!frozen && npc.Ready && npc.Behavior != 0 &&
                ReadMemory(npc.Handle.Object + ObjectBehavior, out nint actualBeh) && actualBeh == npc.Behavior &&
                Encounters.ValidPosition(Frame.PlayerPosition))
            {
                float yaw = MathF.Atan2(Frame.PlayerPosition.X - npc.Position.X, Frame.PlayerPosition.Z - npc.Position.Z);
                TrySetModelPos(npc.Behavior, npc.Position);
                TrySetModelRot(npc.Behavior, new Vector3(0f, yaw, 0f));
            }
        }

        foreach (var id in _retiredHistoriathIds) _historiaths.Remove(id);
        if (context == 0) ReleaseHistoriathAssetWhenIdle();
    }

    private void TryCreatePhysicalHistoriath(PhysicalSierokarte npc)
    {
        try
        {
            nint asset = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&asset, HistoriathObjectId, 0);
            if (asset == 0 && _historiathAsset != 0 &&
                ReadMemory(_historiathAsset, out nint aVt) && _symbols.IsVtable(aVt) &&
                ReadMemory(aVt + 0x60, out nint addRefFn) && _symbols.IsCode(addRefFn))
            {
                ((delegate* unmanaged<nint, void>)addRefFn)(_historiathAsset);
                asset = _historiathAsset;
            }
            if (asset == 0) return;

            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            var site = npc.Position;
            (transform[16], transform[17], transform[18], transform[19]) = (site.X, site.Y, site.Z, 1f);
            transform[21] = MathF.Atan2(Frame.PlayerPosition.X - site.X, Frame.PlayerPosition.Z - site.Z);
            transform[23] = 1f;
            transform[24] = transform[25] = transform[26] = transform[27] = 1f;
            *(ushort*)(desc + 0x78) = ushort.MaxValue;
            *(int*)(desc + 0x8c) = -1;
            *(int*)(desc + 0x90) = -1;
            *(long*)(desc + 0x98) = -1;
            *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
            *(ulong*)(desc + 0xa8) = 0xffffffff;
            *(long*)(desc + 0xb8) = -2;

            nint* name = stackalloc nint[2] { _symbols.HistoriathName, 6 }; // "Np0400"
            var owned = asset;
            var obj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
            if (owned != 0) ReleaseAssetSafely(owned);
            if (obj == 0) return;

            if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle) ||
                !ReadMemory(obj + ObjectBehavior, out nint beh) ||
                !ReadMemory(beh, out nint vt) || vt != _symbols.Np0400Vtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
                npc.Unavailable = true;
                return;
            }

            DisableChestTargetability(beh);
            npc.Handle = handle;
            npc.Behavior = beh;
            npc.Ready = true;
            if (!_historiathSpawnLogged)
            {
                _historiathSpawnLogged = true;
                _log($"historiath skill master: spawned native Np0400 (0x10a0400, handle {handle.Index})");
            }
        }
        catch (Exception e)
        {
            _log($"historiath skill master spawn fault ({e.GetType().Name}: {e.Message})");
            npc.Unavailable = true;
        }
    }

    // ---- Physical 3D Conflux Roulette Wheel for the Wager Altar (BaRoulette, 0xfb100) ----

    public int SpawnWagerAltar(Vector3 position)
    {
        nint ownerCtx = ActiveOwnerContext;
        if (!OnStageThread || !_symbols.BaRouletteVerified || ownerCtx == 0 || !IsCombatFrame || _ending || !Encounters.ValidPosition(position))
            return 0;
        int id = ++_nextWagerAltarId;
        var pos = _trainingActive
            ? position
            : new Vector3(ClampTreasureChestPosition(position).X, 0f, ClampTreasureChestPosition(position).Z);
        _wagerAltars[id] = new PhysicalSierokarte
        {
            Id = id,
            Context = ownerCtx,
            Position = pos,
        };
        return id;
    }

    public void RetireWagerAltar(int altarId)
    {
        if (!_wagerAltars.TryGetValue(altarId, out var altar)) return;
        altar.Ready = false;
        if (altar.Handle.Object == 0)
        {
            _wagerAltars.Remove(altarId);
            return;
        }
        altar.RetireAt = Stopwatch.GetTimestamp();
    }

    private void RetireAllWagerAltars(nint context, bool allowBlocking = false)
    {
        var now = Stopwatch.GetTimestamp();
        _retiredWagerAltarIds.Clear();
        foreach (var (id, altar) in _wagerAltars)
        {
            if (altar.Context != context) continue;
            if (altar.Handle.Object == 0)
                _retiredWagerAltarIds.Add(id);
            else
            {
                altar.Ready = false;
                altar.RetireAt = now;
            }
        }
        foreach (var id in _retiredWagerAltarIds) _wagerAltars.Remove(id);
        _wagerAltarLoadAttempted = _wagerAltarSpawnLogged = false;
        _wagerAltarLoadAttempts = 0;
        ReleaseWagerAltarAssetWhenIdle(allowBlocking);
    }

    private void ReleaseWagerAltarAssetWhenIdle(bool allowBlocking = false)
    {
        if (_wagerAltars.Values.Any(a => a.Handle.Object != 0 && !ConfirmedEffectDead(a.Handle))) return;
        var asset = _wagerAltarAsset;
        _wagerAltarAsset = 0;
        ClearTrackedWorldProp(asset);
        ReleaseAssetSafely(asset, allowBlocking);
    }

    private void PumpWagerAltars(nint context, bool frozen)
    {
        if (!_symbols.BaRouletteVerified) return;

        bool allowLoads = context != 0 && !_ending && !_faulted && (context != TrainingContextSentinel || _trainingActive);
        if (allowLoads && !_wagerAltarLoadAttempted && CanCreateObject())
        {
            bool urgent = _wagerAltars.Count > 0;
            if (urgent || CanStartBackgroundWorldPropPreload(WorldPropPreloadKind.WagerAltar))
                TryStartWorldPropLoad(BaRouletteObjectId, ref _wagerAltarAsset, ref _wagerAltarLoadAttempted, ref _wagerAltarLoadAttempts, trackBackground: !urgent);
        }

        if (_wagerAltars.Count == 0)
        {
            if (context == 0) ReleaseWagerAltarAssetWhenIdle();
            return;
        }

        bool assetReady = _wagerAltarAsset != 0 &&
            TryAssetSlots(_wagerAltarAsset, out var readyFn, out _) &&
            ((delegate* unmanaged<nint, byte>)readyFn)(_wagerAltarAsset) != 0;
        var now = Stopwatch.GetTimestamp();
        bool canCreate = !frozen && CanCreateObject();
        _retiredWagerAltarIds.Clear();

        foreach (var (id, altar) in _wagerAltars)
        {
            if (altar.Handle.Object == 0)
            {
                if (altar.Context != context || _ending || altar.Unavailable)
                {
                    _retiredWagerAltarIds.Add(id);
                    continue;
                }
                if (assetReady && canCreate)
                    TryCreatePhysicalWagerAltar(altar);
                continue;
            }

            if (!Live(altar.Handle))
            {
                if (ConfirmedEffectDead(altar.Handle))
                    _retiredWagerAltarIds.Add(id);
                continue;
            }

            if (altar.RetireAt != 0 && now >= altar.RetireAt && (altar.Context != context || !frozen))
            {
                altar.RetireAt = now + Stopwatch.Frequency / 2;
                altar.RetireAttempts++;
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(altar.Handle.Object);
                if (altar.RetireAttempts >= 6) altar.RetireAt = now + Stopwatch.Frequency * 3;
                continue;
            }

            if (altar.Ready && altar.Behavior != 0 &&
                ReadMemory(altar.Behavior, out nint vt) && vt == _symbols.BaRouletteVtable)
            {
                TrySetModelPos(altar.Behavior, altar.Position);
                if (Encounters.ValidPosition(Frame.PlayerPosition))
                {
                    float yaw = MathF.Atan2(Frame.PlayerPosition.X - altar.Position.X, Frame.PlayerPosition.Z - altar.Position.Z);
                    TrySetModelRot(altar.Behavior, new Vector3(0f, yaw, 0f));
                }
                TryUpdateModelMatrix(altar.Behavior);
            }
        }

        foreach (var id in _retiredWagerAltarIds) _wagerAltars.Remove(id);
        if (context == 0) ReleaseWagerAltarAssetWhenIdle();
    }

    private void TryCreatePhysicalWagerAltar(PhysicalSierokarte altar)
    {
        try
        {
            nint asset = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&asset, BaRouletteObjectId, 0);
            if (asset == 0 && _wagerAltarAsset != 0 &&
                ReadMemory(_wagerAltarAsset, out nint aVt) && _symbols.IsVtable(aVt) &&
                ReadMemory(aVt + 0x60, out nint addRefFn) && _symbols.IsCode(addRefFn))
            {
                ((delegate* unmanaged<nint, void>)addRefFn)(_wagerAltarAsset);
                asset = _wagerAltarAsset;
            }
            if (asset == 0) return;

            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            var site = altar.Position;
            (transform[16], transform[17], transform[18], transform[19]) = (site.X, site.Y, site.Z, 1f);
            transform[21] = MathF.Atan2(Frame.PlayerPosition.X - site.X, Frame.PlayerPosition.Z - site.Z);
            transform[23] = 1f;
            transform[24] = transform[25] = transform[26] = transform[27] = 1f;
            *(ushort*)(desc + 0x78) = ushort.MaxValue;
            *(int*)(desc + 0x8c) = -1;
            *(int*)(desc + 0x90) = -1;
            *(long*)(desc + 0x98) = -1;
            *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
            *(ulong*)(desc + 0xa8) = 0xffffffff;
            *(long*)(desc + 0xb8) = -2;

            nint* name = stackalloc nint[2] { _symbols.BaRouletteName, 10 }; // "BaRoulette"
            var owned = asset;
            var obj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
            if (owned != 0) ReleaseAssetSafely(owned);
            if (obj == 0) return;

            if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle) ||
                !ReadMemory(obj + ObjectBehavior, out nint beh) ||
                !ReadMemory(beh, out nint vt) || vt != _symbols.BaRouletteVtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
                altar.Unavailable = true;
                return;
            }

            DisableChestTargetability(beh);
            altar.Handle = handle;
            altar.Behavior = beh;
            altar.Ready = true;
            if (!_wagerAltarSpawnLogged)
            {
                _wagerAltarSpawnLogged = true;
                _log($"wager altar: spawned native BaRoulette (0xfb100 / bab100, handle {handle.Index})");
            }
        }
        catch (Exception e)
        {
            _log($"wager altar BaRoulette spawn fault ({e.GetType().Name}: {e.Message})");
            altar.Unavailable = true;
        }
    }

    // ---- Physical 3D Folca Rolan Traveling Artificer (Np0301, 0x10a0301) ----

    public int SpawnRolan(Vector3 position)
    {
        nint ownerCtx = ActiveOwnerContext;
        if (!OnStageThread || !_symbols.RolanVerified || ownerCtx == 0 || !IsCombatFrame || _ending || !Encounters.ValidPosition(position))
            return 0;
        int id = ++_nextRolanId;
        var pos = _trainingActive
            ? position
            : new Vector3(ClampTreasureChestPosition(position).X, 0f, ClampTreasureChestPosition(position).Z);
        _rolans[id] = new PhysicalSierokarte
        {
            Id = id,
            Context = ownerCtx,
            Position = pos,
        };
        return id;
    }

    public bool TryGetRolanPosition(int merchantId, out Vector3 position)
    {
        position = default;
        if (!_rolans.TryGetValue(merchantId, out var npc)) return false;
        if (npc.Ready && npc.Behavior != 0 && Live(npc.Handle) && TryPosition(npc.Behavior, out var livePos))
        {
            npc.Position = livePos;
            position = livePos;
            return true;
        }
        position = npc.Position;
        return Encounters.ValidPosition(position);
    }

    public bool IsRolanReady(int merchantId) =>
        _rolans.TryGetValue(merchantId, out var npc) && npc.Ready && !npc.Unavailable && npc.RetireAt == 0;

    public void RetireRolan(int merchantId)
    {
        if (!_rolans.TryGetValue(merchantId, out var npc)) return;
        npc.Ready = false;
        if (npc.Handle.Object == 0)
        {
            _rolans.Remove(merchantId);
            return;
        }
        npc.RetireAt = Stopwatch.GetTimestamp();
    }

    private void RetireAllRolan(nint context, bool allowBlocking = false)
    {
        var now = Stopwatch.GetTimestamp();
        _retiredRolanIds.Clear();
        foreach (var (id, npc) in _rolans)
        {
            if (npc.Context != context) continue;
            if (npc.Handle.Object == 0)
                _retiredRolanIds.Add(id);
            else
            {
                npc.Ready = false;
                npc.RetireAt = now;
            }
        }
        foreach (var id in _retiredRolanIds) _rolans.Remove(id);
        _rolanLoadAttempted = _rolanSpawnLogged = false;
        _rolanLoadAttempts = 0;
        ReleaseRolanAssetWhenIdle(allowBlocking);
    }

    private void ReleaseRolanAssetWhenIdle(bool allowBlocking = false)
    {
        if (_rolans.Values.Any(n => n.Handle.Object != 0 && !ConfirmedEffectDead(n.Handle))) return;
        var asset = _rolanAsset;
        _rolanAsset = 0;
        ClearTrackedWorldProp(asset);
        ReleaseAssetSafely(asset, allowBlocking);
    }

    /// <summary>
    /// Purges confirmed-dead world-prop entries and releases idle prop assets after leaving a quest or training session.
    /// Prevents all 6 <c>ObjReadWithAppend</c> prop handles from leaking when entities outlive <c>LeaveContext()</c> by a few frames.
    /// </summary>
    private void PruneInactiveWorldProps()
    {
        if (_treasureChests.Count > 0)
        {
            _retiredChestIds.Clear();
            foreach (var (id, c) in _treasureChests)
                if (c.Handle.Object == 0 || ConfirmedEffectDead(c.Handle)) _retiredChestIds.Add(id);
            foreach (var id in _retiredChestIds) _treasureChests.Remove(id);
        }
        if (_xpShards.Count > 0)
        {
            _retiredXpIds.Clear();
            foreach (var (id, s) in _xpShards)
                if (s.Handle.Object == 0 || ConfirmedEffectDead(s.Handle)) _retiredXpIds.Add(id);
            foreach (var id in _retiredXpIds) _xpShards.Remove(id);
        }
        if (_sierokartes.Count > 0)
        {
            _retiredSieroIds.Clear();
            foreach (var (id, n) in _sierokartes)
                if (n.Handle.Object == 0 || ConfirmedEffectDead(n.Handle)) _retiredSieroIds.Add(id);
            foreach (var id in _retiredSieroIds) _sierokartes.Remove(id);
        }
        if (_historiaths.Count > 0)
        {
            _retiredHistoriathIds.Clear();
            foreach (var (id, n) in _historiaths)
                if (n.Handle.Object == 0 || ConfirmedEffectDead(n.Handle)) _retiredHistoriathIds.Add(id);
            foreach (var id in _retiredHistoriathIds) _historiaths.Remove(id);
        }
        if (_wagerAltars.Count > 0)
        {
            _retiredWagerAltarIds.Clear();
            foreach (var (id, a) in _wagerAltars)
                if (a.Handle.Object == 0 || ConfirmedEffectDead(a.Handle)) _retiredWagerAltarIds.Add(id);
            foreach (var id in _retiredWagerAltarIds) _wagerAltars.Remove(id);
        }
        if (_rolans.Count > 0)
        {
            _retiredRolanIds.Clear();
            foreach (var (id, n) in _rolans)
                if (n.Handle.Object == 0 || ConfirmedEffectDead(n.Handle)) _retiredRolanIds.Add(id);
            foreach (var id in _retiredRolanIds) _rolans.Remove(id);
        }

        if (_treasureChestAsset != 0) ReleaseTreasureChestAssetWhenIdle();
        if (_xpCrystalAsset != 0) ReleaseXpCrystalAssetWhenIdle();
        if (_sierokarteAsset != 0) ReleaseSierokarteAssetWhenIdle();
        if (_historiathAsset != 0) ReleaseHistoriathAssetWhenIdle();
        if (_wagerAltarAsset != 0) ReleaseWagerAltarAssetWhenIdle();
        if (_rolanAsset != 0) ReleaseRolanAssetWhenIdle();
    }

    private void PumpRolanBeacons(nint context, bool frozen)
    {
        if (!_symbols.RolanVerified) return;

        bool allowLoads = context != 0 && !_ending && !_faulted && (context != TrainingContextSentinel || _trainingActive);
        if (allowLoads && !_rolanLoadAttempted && CanCreateObject())
        {
            bool urgent = _rolans.Count > 0;
            if (urgent || CanStartBackgroundWorldPropPreload(WorldPropPreloadKind.Rolan))
                TryStartWorldPropLoad(RolanObjectId, ref _rolanAsset, ref _rolanLoadAttempted, ref _rolanLoadAttempts, trackBackground: !urgent);
        }

        if (_rolans.Count == 0)
        {
            if (context == 0) ReleaseRolanAssetWhenIdle();
            return;
        }

        bool assetReady = _rolanAsset != 0 &&
            TryAssetSlots(_rolanAsset, out var readyFn, out _) &&
            ((delegate* unmanaged<nint, byte>)readyFn)(_rolanAsset) != 0;
        bool canCreate = !frozen && !_ending && context != 0 && assetReady && CanCreateObject();
        var now = Stopwatch.GetTimestamp();
        _retiredRolanIds.Clear();

        foreach (var (id, npc) in _rolans)
        {
            if (npc.Handle.Object == 0)
            {
                if (npc.Unavailable || npc.Context != context || _ending || npc.RetireAt != 0)
                {
                    _retiredRolanIds.Add(id);
                    continue;
                }
                if (canCreate)
                    TryCreatePhysicalRolan(npc);
                continue;
            }

            if (!Live(npc.Handle))
            {
                if (ConfirmedEffectDead(npc.Handle))
                    _retiredRolanIds.Add(id);
                continue;
            }

            if (npc.RetireAt != 0)
            {
                if (now >= npc.RetireAt && (npc.Context != context || !frozen))
                {
                    npc.RetireAt = now + Stopwatch.Frequency / 2;
                    npc.RetireAttempts++;
                    ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(npc.Handle.Object);
                    if (npc.RetireAttempts >= 6) npc.RetireAt = now + Stopwatch.Frequency * 3;
                }
                continue;
            }

            // Keep Folca Rolan grounded and facing toward the player.
            if (!frozen && npc.Ready && npc.Behavior != 0 &&
                ReadMemory(npc.Handle.Object + ObjectBehavior, out nint actualBeh) && actualBeh == npc.Behavior &&
                Encounters.ValidPosition(Frame.PlayerPosition))
            {
                float yaw = MathF.Atan2(Frame.PlayerPosition.X - npc.Position.X, Frame.PlayerPosition.Z - npc.Position.Z);
                TrySetModelPos(npc.Behavior, npc.Position);
                TrySetModelRot(npc.Behavior, new Vector3(0f, yaw, 0f));
            }
        }

        foreach (var id in _retiredRolanIds) _rolans.Remove(id);
        if (context == 0) ReleaseRolanAssetWhenIdle();
    }

    private void TryCreatePhysicalRolan(PhysicalSierokarte npc)
    {
        try
        {
            nint asset = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&asset, RolanObjectId, 0);
            if (asset == 0 && _rolanAsset != 0 &&
                ReadMemory(_rolanAsset, out nint aVt) && _symbols.IsVtable(aVt) &&
                ReadMemory(aVt + 0x60, out nint addRefFn) && _symbols.IsCode(addRefFn))
            {
                ((delegate* unmanaged<nint, void>)addRefFn)(_rolanAsset);
                asset = _rolanAsset;
            }
            if (asset == 0) return;

            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            var site = npc.Position;
            (transform[16], transform[17], transform[18], transform[19]) = (site.X, site.Y, site.Z, 1f);
            transform[21] = MathF.Atan2(Frame.PlayerPosition.X - site.X, Frame.PlayerPosition.Z - site.Z);
            transform[23] = 1f;
            transform[24] = transform[25] = transform[26] = transform[27] = 1f;
            *(ushort*)(desc + 0x78) = ushort.MaxValue;
            *(int*)(desc + 0x8c) = -1;
            *(int*)(desc + 0x90) = -1;
            *(long*)(desc + 0x98) = -1;
            *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
            *(ulong*)(desc + 0xa8) = 0xffffffff;
            *(long*)(desc + 0xb8) = -2;

            nint* name = stackalloc nint[2] { _symbols.RolanName, 6 }; // "Np0301"
            var owned = asset;
            var obj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
            if (owned != 0) ReleaseAssetSafely(owned);
            if (obj == 0) return;

            if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle) ||
                !ReadMemory(obj + ObjectBehavior, out nint beh) ||
                !ReadMemory(beh, out nint vt) || vt != _symbols.Np0301Vtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
                npc.Unavailable = true;
                return;
            }

            DisableChestTargetability(beh);
            npc.Handle = handle;
            npc.Behavior = beh;
            npc.Ready = true;
            if (!_rolanSpawnLogged)
            {
                _rolanSpawnLogged = true;
                _log($"rolan artificer: spawned native Folca Np0301 (0x10a0301, handle {handle.Index})");
            }
        }
        catch (Exception e)
        {
            _log($"rolan artificer Np0301 spawn fault ({e.GetType().Name}: {e.Message})");
            npc.Unavailable = true;
        }
    }

    // ---- ModelImpl Transform Helpers (16-byte aligned, Crash Rule #2) ----

    private void TrySetModelPos(nint behavior, Vector3 pos)
    {
        if (!TryModel(behavior, out _, out var model, out var table) ||
            !ReadMemory(table + 0xe8, out nint setPos) || !_symbols.IsCode(setPos)) return;
        var raw = stackalloc byte[31];
        var aligned = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
        *aligned = new Vector4(pos, 1f);
        ((delegate* unmanaged<nint, Vector4*, void>)setPos)(model, aligned);
    }

    private void TrySetModelPosRot(nint behavior, Vector3 pos, Vector3 rot)
    {
        if (!TryModel(behavior, out _, out var model, out var table) ||
            !ReadMemory(table + 0xe8, out nint setPos) || !_symbols.IsCode(setPos) ||
            !ReadMemory(table + 0x148, out nint setRot) || !_symbols.IsCode(setRot)) return;
        var raw = stackalloc byte[31];
        var aligned = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
        *aligned = new Vector4(pos, 1f);
        ((delegate* unmanaged<nint, Vector4*, void>)setPos)(model, aligned);
        *aligned = new Vector4(rot, 1f);
        ((delegate* unmanaged<nint, Vector4*, void>)setRot)(model, aligned);
    }

    private void TrySetModelScale(nint behavior, Vector3 scale)
    {
        if (!TryModel(behavior, out _, out var model, out var table) ||
            !ReadMemory(table + 0x118, out nint setScale) || !_symbols.IsCode(setScale)) return;
        var raw = stackalloc byte[31];
        var aligned = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
        *aligned = new Vector4(scale, 1f);
        ((delegate* unmanaged<nint, Vector4*, void>)setScale)(model, aligned);
    }

    private void TrySetModelRot(nint behavior, Vector3 rot)
    {
        if (!TryModel(behavior, out _, out var model, out var table) ||
            !ReadMemory(table + 0x148, out nint setRot) || !_symbols.IsCode(setRot)) return;
        var raw = stackalloc byte[31];
        var aligned = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
        *aligned = new Vector4(rot, 1f);
        ((delegate* unmanaged<nint, Vector4*, void>)setRot)(model, aligned);
    }

    // Commits ModelImpl local TRS (+0xd0 pos, +0xf0 scale, +0x110 Euler rot) into the cached world
    // matrix (+0x90..+0xc0) via ModelImpl::vt+0x60(model, 0), matching BehaviorShot::PostUpdate
    // (0x1427b2295) and ShotVfxAction (0x140e67460). Ete00c::PostUpdate never calls vt+0x60, so
    // moving an Ete00c anchor via TrySetModelPos alone leaves Emitter_UpdateAttachMat's
    // GetJointWorldMatrix (+0xb0 -> model+0x90) frozen at the spawn point.
    private void TryUpdateModelMatrix(nint behavior)
    {
        if (!TryModel(behavior, out _, out var model, out var table) ||
            !ReadMemory(table + 0x60, out nint updateMatrix) || !_symbols.IsCode(updateMatrix)) return;
        ((delegate* unmanaged<nint, byte, void>)updateMatrix)(model, 0);
    }

    // ---- Real Game Rupies Wallet (0x147c491b0 + 0x30, AddRupies 0x140382750) ----

    public long GetNativeRupies()
    {
        if (!_symbols.RupieWalletVerified) return 0;
        try
        {
            if (!ReadMemory(_symbols.MoneyWallet, out nint wallet) || (nuint)wallet <= 0x10000)
                return 0;
            if (!ReadMemory(wallet + MoneyWalletRupiesOffset, out int rupies))
                return 0;
            return Math.Max(0, rupies);
        }
        catch { return 0; }
    }

    public bool TrySpendNativeRupies(long cost)
    {
        if (!OnStageThread || !_symbols.RupieWalletVerified || cost <= 0 || cost > int.MaxValue)
            return false;
        try
        {
            if (!ReadMemory(_symbols.MoneyWallet, out nint wallet) || (nuint)wallet <= 0x10000)
                return false;
            if (!ReadMemory(wallet + MoneyWalletRupiesOffset, out int current) || current < cost)
                return false;
            // Source type 0xff skips Rupie-Tycoon bonus multipliers; negative delta atomically deducts & marks SaveData dirty.
            ((delegate* unmanaged<nint, int, byte, int>)_symbols.AddRupies)(wallet, -(int)cost, 0xff);
            return true;
        }
        catch (Exception e)
        {
            _log($"rupie spend fault ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    // ---- Real Game MSP Wallet (0x147c491b0 + 0x98, AddMsp 0x1403836c0, cap 9,999,999) ----

    public long GetNativeMsp()
    {
        if (!_symbols.MspWalletVerified) return 0;
        try
        {
            if (!ReadMemory(_symbols.MoneyWallet, out nint wallet) || (nuint)wallet <= 0x10000)
                return 0;
            if (!ReadMemory(wallet + MoneyWalletMspOffset, out int msp))
                return 0;
            return Math.Max(0, msp);
        }
        catch { return 0; }
    }

    public bool TrySpendNativeMsp(long cost)
    {
        if (!OnStageThread || !_symbols.MspWalletVerified || cost <= 0 || cost > int.MaxValue)
            return false;
        try
        {
            if (!ReadMemory(_symbols.MoneyWallet, out nint wallet) || (nuint)wallet <= 0x10000)
                return false;
            if (!ReadMemory(wallet + MoneyWalletMspOffset, out int current) || current < cost)
                return false;
            // Source type 0xff skips Fast Learner bonus scaling; negative delta locks +0x5dc, clamps [0, 0x98967f],
            // marks SaveData dirty (0x140798400), and notifies all live HUD observers.
            ((delegate* unmanaged<nint, int, byte, int>)_symbols.AddMsp)(wallet, -(int)cost, 0xff);
            return true;
        }
        catch (Exception e)
        {
            _log($"msp spend fault ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    private const int MaxNativeRupies = 999_999_999;
    private const int MaxNativeMsp = 9_999_999;

    public bool TryGrantNativeRupies(int amount, out long newBalance)
    {
        newBalance = GetNativeRupies();
        if (!OnStageThread || !_symbols.RupieWalletVerified || amount <= 0)
            return false;
        try
        {
            if (!ReadMemory(_symbols.MoneyWallet, out nint wallet) || (nuint)wallet <= 0x10000)
                return false;
            if (!ReadMemory(wallet + MoneyWalletRupiesOffset, out int current) || current < 0 ||
                current >= MaxNativeRupies || (long)current + amount > MaxNativeRupies)
                return false;
            ((delegate* unmanaged<nint, int, byte, int>)_symbols.AddRupies)(wallet, amount, 0xff);
            newBalance = GetNativeRupies();
            return newBalance > current;
        }
        catch (Exception e)
        {
            _log($"rupie grant fault ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    public bool TryGrantNativeMsp(int amount, out long newBalance)
    {
        newBalance = GetNativeMsp();
        if (!OnStageThread || !_symbols.MspWalletVerified || amount <= 0)
            return false;
        try
        {
            if (!ReadMemory(_symbols.MoneyWallet, out nint wallet) || (nuint)wallet <= 0x10000)
                return false;
            if (!ReadMemory(wallet + MoneyWalletMspOffset, out int current) || current < 0 ||
                current >= MaxNativeMsp || (long)current + amount > MaxNativeMsp)
                return false;
            ((delegate* unmanaged<nint, int, byte, int>)_symbols.AddMsp)(wallet, amount, 0xff);
            newBalance = GetNativeMsp();
            return newBalance > current;
        }
        catch (Exception e)
        {
            _log($"msp grant fault ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    public bool TryGetNativeItemStock(uint itemId, out int owned, out int maxCount)
    {
        owned = 0;
        maxCount = 0;
        if (!OnGameThread || !_symbols.ItemExchangeVerified || itemId == 0)
            return false;
        try
        {
            if (!ReadMemory(_symbols.ItemManager, out nint itemMgr) || (nuint)itemMgr <= 0x10000)
                return false;
            owned = Math.Max(0, ((delegate* unmanaged<nint, uint, int>)_symbols.ItemGetCount)(itemMgr, itemId));
            maxCount = Math.Max(0, ((delegate* unmanaged<nint, uint, int>)_symbols.ItemGetMaxCount)(itemMgr, itemId));
            return maxCount > 0;
        }
        catch { return false; }
    }

    public bool TryGrantNativeItem(uint itemId, int quantity, out int newOwned, out int maxCount)
    {
        newOwned = 0;
        maxCount = 0;
        if (!OnStageThread || !_symbols.ItemExchangeVerified || itemId == 0 || quantity <= 0)
            return false;
        try
        {
            if (!ReadMemory(_symbols.ItemManager, out nint itemMgr) || (nuint)itemMgr <= 0x10000)
                return false;
            int before = Math.Max(0, ((delegate* unmanaged<nint, uint, int>)_symbols.ItemGetCount)(itemMgr, itemId));
            maxCount = Math.Max(0, ((delegate* unmanaged<nint, uint, int>)_symbols.ItemGetMaxCount)(itemMgr, itemId));
            if (maxCount <= 0 || before + quantity > maxCount)
            {
                newOwned = before;
                return false;
            }
            int overflow = ((delegate* unmanaged<nint, uint, int, int>)_symbols.ItemGetOverflow)(itemMgr, itemId, quantity);
            if (overflow > 0)
            {
                newOwned = before;
                return false;
            }
            ((delegate* unmanaged<nint, uint, int, byte, void>)_symbols.ItemAdd)(itemMgr, itemId, quantity, 1);
            newOwned = Math.Max(0, ((delegate* unmanaged<nint, uint, int>)_symbols.ItemGetCount)(itemMgr, itemId));
            return newOwned > before;
        }
        catch (Exception e)
        {
            _log($"item grant fault id=0x{itemId:x} ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    public bool TrySpendNativeItem(uint itemId, int quantity, out int newOwned)
    {
        newOwned = 0;
        if (!OnStageThread || !_symbols.ItemSpendVerified || itemId == 0 || quantity <= 0)
            return false;
        try
        {
            if (!ReadMemory(_symbols.ItemManager, out nint itemMgr) || (nuint)itemMgr <= 0x10000)
                return false;
            int before = Math.Max(0, ((delegate* unmanaged<nint, uint, int>)_symbols.ItemGetCount)(itemMgr, itemId));
            if (before < quantity)
            {
                newOwned = before;
                return false;
            }
            // PE-verified on GBFR 2.1.1 (0x350fb0): negative delta deducts atomically under +0x94dd0 spinlock,
            // clamps [0, maxCount], marks SaveData dirty (0x7ab730), skips positive-grant timestamp/toast, and notifies HUD.
            ((delegate* unmanaged<nint, uint, int, byte, void>)_symbols.ItemAdd)(itemMgr, itemId, -quantity, 0);
            newOwned = Math.Max(0, ((delegate* unmanaged<nint, uint, int>)_symbols.ItemGetCount)(itemMgr, itemId));
            return newOwned < before;
        }
        catch (Exception e)
        {
            _log($"item spend fault id=0x{itemId:x} ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    // ---- Party Member Inspection, Healing, Summon Gauge Boost & Rune Combat Events ----

    private PartyMemberInfo[] BuildPartyMembersSnapshot(ReadOnlySpan<PartySlot> party)
    {
        if (party.IsEmpty) return [];
        var result = new PartyMemberInfo[party.Length];
        for (int i = 0; i < party.Length; i++)
        {
            var slot = party[i];
            var owner = slot.StatOwner;
            string name = ResolvePartyMemberName(slot.Behavior, i);
            uint heroObjectId = ResolvePartyHeroObjectId(owner, slot.Behavior);
            Vector3 pos = TryPosition(slot.Behavior, out var p) ? p : Vector3.Zero;
            int atk = ReadMemory(owner + StatAtkOffset, out int a) ? Math.Max(0, a) : 0;
            long hp = ReadMemory(owner + ExHp + 0x10, out ulong cur) ? (long)Math.Min(cur, (ulong)long.MaxValue) : 0;
            long maxHp = ReadMemory(owner + ExHp + 0x18, out ulong mx) ? (long)Math.Clamp(mx, 1UL, (ulong)long.MaxValue) : 1;
            result[i] = new PartyMemberInfo(i, name, pos, atk, hp, maxHp, hp > 0, heroObjectId);
        }
        return result;
    }

    private static uint NormalizeHeroObjectId(uint rawId)
    {
        if (rawId is >= 0x10000u and <= 0x129FFu)
            rawId &= ~0xFu; // Normalize costume variants (pl0001/pl0101/pl2801) & story variants (pl190a).
        if (rawId == 0x12000u)
            rawId = 0x11900u; // Id Dragonform (Pl2000) -> Id (Pl1900).
        return rawId;
    }

    private uint ResolvePartyHeroObjectId(nint statOwner, nint behavior)
    {
        if (_symbols.HeroObjectIdVerified)
        {
            if (statOwner != 0 && ReadMemory(statOwner + BehaviorObjectIdOffset, out uint ownerId) && ownerId != 0 && ownerId != uint.MaxValue)
                return NormalizeHeroObjectId(ownerId);
            if (behavior != 0 && behavior != statOwner && ReadMemory(behavior + BehaviorObjectIdOffset, out uint behId) && behId != 0 && behId != uint.MaxValue)
                return NormalizeHeroObjectId(behId);
        }
        // Fallback: derive ObjectId from MSVC RTTI class name (cached per vtable).
        nint target = statOwner != 0 ? statOwner : behavior;
        if (target == 0 || !ReadMemory(target, out nint vt) || !_symbols.IsVtable(vt))
            return 0;
        if (_partyObjectIdCache.TryGetValue(vt, out uint cached))
            return cached;
        uint resolved = ResolveRttiObjectId(vt);
        _partyObjectIdCache[vt] = resolved;
        return resolved;
    }

    private uint ResolveRttiObjectId(nint vtable)
    {
        if (!ReadMemory(vtable - 8, out nint col) || (nuint)col <= 0x10000 ||
            !ReadMemory(col + 12, out uint tdRva) || tdRva == 0)
            return 0;
        var tdNameAddr = _symbols.At(tdRva) + 16;
        Span<byte> buf = stackalloc byte[48];
        int len = 0;
        for (; len < buf.Length; len++)
        {
            if (!ReadMemory(tdNameAddr + len, out byte b) || b == 0) break;
            buf[len] = b;
        }
        if (len < 6) return 0;
        string mangled = Encoding.ASCII.GetString(buf[..len]);
        if (mangled.StartsWith(".?AV", StringComparison.Ordinal)) mangled = mangled[4..];
        int endIdx = mangled.IndexOf("@@", StringComparison.Ordinal);
        if (endIdx > 0) mangled = mangled[..endIdx];
        if (mangled.Length >= 6 && mangled.StartsWith("Pl", StringComparison.OrdinalIgnoreCase) &&
            uint.TryParse(mangled.AsSpan(2, 4), System.Globalization.NumberStyles.HexNumber, null, out uint plId))
        {
            return NormalizeHeroObjectId(0x10000u + plId);
        }
        if (mangled.Length >= 6 && mangled.StartsWith("Em", StringComparison.OrdinalIgnoreCase) &&
            uint.TryParse(mangled.AsSpan(2, 4), System.Globalization.NumberStyles.HexNumber, null, out uint emId))
        {
            return 0x20000u + emId;
        }
        return 0;
    }

    private string ResolvePartyMemberName(nint behavior, int slotIndex)
    {
        if (behavior == 0 || !ReadMemory(behavior, out nint vt) || !_symbols.IsVtable(vt))
            return slotIndex == 0 ? "Captain" : $"Ally {slotIndex + 1}";
        if (_partyNameCache.TryGetValue(vt, out var cached))
            return cached;
        string resolved = ResolveRttiCharacterName(vt) ?? (slotIndex == 0 ? "Captain" : $"Ally {slotIndex + 1}");
        _partyNameCache[vt] = resolved;
        return resolved;
    }

    private string? ResolveRttiCharacterName(nint vtable)
    {
        if (!ReadMemory(vtable - 8, out nint col) || (nuint)col <= 0x10000 ||
            !ReadMemory(col + 12, out uint tdRva) || tdRva == 0)
            return null;
        var tdNameAddr = _symbols.At(tdRva) + 16;
        Span<byte> buf = stackalloc byte[48];
        int len = 0;
        for (; len < buf.Length; len++)
        {
            if (!ReadMemory(tdNameAddr + len, out byte b) || b == 0) break;
            buf[len] = b;
        }
        if (len < 6) return null;
        string mangled = Encoding.ASCII.GetString(buf[..len]);
        // Strip ".?AV" prefix and "@@" suffix -> e.g. "Pl2200" or "Em2000"
        if (mangled.StartsWith(".?AV", StringComparison.Ordinal)) mangled = mangled[4..];
        int endIdx = mangled.IndexOf("@@", StringComparison.Ordinal);
        if (endIdx > 0) mangled = mangled[..endIdx];
        if (mangled.Length >= 6 && mangled.StartsWith("Pl", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(mangled.AsSpan(2, 4), System.Globalization.NumberStyles.HexNumber, null, out int plId))
        {
            return plId switch
            {
                0x0000 => "Gran", 0x0100 => "Djeeta", 0x0200 => "Katalina", 0x0300 => "Rackam",
                0x0400 => "Io", 0x0500 => "Eugen", 0x0600 => "Rosetta", 0x0700 => "Ferry",
                0x0800 => "Lancelot", 0x0900 => "Vane", 0x1000 => "Percival", 0x1100 => "Siegfried",
                0x1200 => "Charlotta", 0x1300 => "Yodarha", 0x1400 => "Narmaya", 0x1500 => "Ghandagoza",
                0x1600 => "Zeta", 0x1700 => "Vaseraga", 0x1800 => "Cagliostro", 0x1900 or 0x2000 => "Id",
                0x2100 => "Sandalphon", 0x2200 => "Seofon", 0x2300 => "Tweyen", 0x2400 => "Gallanza",
                0x2500 => "Maglielle", 0x2600 => "Beatrix", 0x2700 => "Eustace", 0x2800 => "Fraux",
                0x2900 => "Fediel", _ => $"Pl{plId:x4}"
            };
        }
        if (mangled.Length >= 6 && mangled.StartsWith("Em", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(mangled.AsSpan(2, 4), System.Globalization.NumberStyles.HexNumber, null, out int emId))
        {
            return Encounters.BossName(emId);
        }
        return null;
    }

    public bool HealPartyMember(int partySlot, float maxHpFraction)
    {
        if (!OnStageThread || !IsCombatFrame || !Frame.Ready || _ending || maxHpFraction <= 0f)
            return false;
        try
        {
            Span<PartySlot> party = stackalloc PartySlot[4];
            int count = EnumerateParty(party);
            if ((uint)partySlot >= (uint)count) return false;
            var member = party[partySlot];
            var owner = member.StatOwner;
            if (!ReadMemory(owner + ExHp + 0x10, out ulong curHp) || curHp == 0 ||
                !ReadMemory(owner + ExHp + 0x18, out ulong maxHp) || maxHp <= 1)
                return false;
            ulong delta = (ulong)Math.Max(1.0, Math.Round(maxHp * Math.Clamp(maxHpFraction, 0f, 1f)));
            ulong nextHp = Math.Min(maxHp, curHp + delta);
            if (nextHp == curHp) return false;
            *(ulong*)(owner + ExHp + 0x10) = nextHp;
            if (member.Behavior != owner && ReadMemory(member.Behavior + ExHp + 0x10, out ulong fhp) && fhp > 0)
                *(ulong*)(member.Behavior + ExHp + 0x10) = nextHp;
            return true;
        }
        catch { return false; }
    }

    public void AddSummonGaugeFraction(float stockFraction)
    {
        if (!OnStageThread || !_symbols.SummonSystemVerified || !IsCombatFrame || _ending ||
            !float.IsFinite(stockFraction) || stockFraction <= 0f)
            return;
        try
        {
            if (!ReadMemory(_symbols.SummonManager, out nint mgr) || (nuint)mgr <= 0x10000) return;
            var mtx = mgr + 0x10;
            if (((delegate* unmanaged<nint, int>)_symbols.MtxLock)(mtx) != 0) return;
            try
            {
                if (*(int*)(mgr + 0x5c) == int.MaxValue) return;
                float threshold = *(float*)(mgr + 0x1fbc);
                if (!float.IsFinite(threshold) || threshold <= 0f) threshold = 1500f;
                float delta = threshold * Math.Clamp(stockFraction, 0f, 1f);
                if (_summonGaugeAddHook is not null)
                    _summonGaugeAddHook.OriginalFunction(mgr + 0x1fb0, delta);
                else
                    ((delegate* unmanaged<nint, float, void>)_symbols.SummonGaugeAddPoint)(mgr + 0x1fb0, delta);
            }
            finally
            {
                ((delegate* unmanaged<nint, void>)_symbols.MtxUnlock)(mtx);
            }
        }
        catch { /* Keep native summon gauge safe. */ }
    }

    private void EnqueueCombatEvent(nint partyBehavior, CombatEventKind kind, int amount, Vector3 targetPos, bool isCrit = false, uint attackFlags = 0)
    {
        if (_combatEvents.Count >= 96) return;
        int slot = ResolvePartySlotIndex(partyBehavior);
        if (slot < 0) return;
        Vector3 memberPos = TryPosition(partyBehavior, out var mp) ? mp : Frame.PlayerPosition;
        if (!Encounters.ValidPosition(targetPos) || targetPos.LengthSquared() <= 0.001f)
            targetPos = memberPos;
        _combatEvents.Enqueue(new CombatEvent(slot, kind, memberPos, targetPos, amount, isCrit, attackFlags));
    }

    private int ResolvePartySlotIndex(nint behavior)
    {
        if (behavior == 0) return -1;
        var slots = Volatile.Read(ref _partySlotBehaviors);
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Behavior == behavior || slots[i].StatOwner == behavior)
                return slots[i].Slot;
        }
        return -1;
    }

    public int DrainCombatEvents(Span<CombatEvent> buffer)
    {
        int count = 0;
        while (count < buffer.Length && _combatEvents.TryDequeue(out var ev))
            buffer[count++] = ev;
        return count;
    }

    private void ClearCombatEvents()
    {
        while (_combatEvents.TryDequeue(out _)) { }
        while (_bulwarkGuardProcs.TryDequeue(out _)) { }
        Interlocked.Exchange(ref _rolanDefense, null)?.Retire();
        Array.Clear(_memberMods);
        Array.Clear(_bulwarkNextReadyTick);
        _memberModsCurrentTick = 0;
    }

    public void BindRolanDefense(RolanDefenseLedger defense) => Volatile.Write(ref _rolanDefense, defense);

    public void SyncPartyMemberMods(ReadOnlySpan<PartyMemberRuntimeMods> mods, int currentTick)
    {
        _memberModsCurrentTick = currentTick;
        int n = Math.Min(mods.Length, _memberMods.Length);
        for (int i = 0; i < n; i++)
            _memberMods[i] = mods[i];
        for (int i = n; i < _memberMods.Length; i++)
            _memberMods[i] = default;
    }

    public int DrainBulwarkGuardProcs(Span<int> partySlots)
    {
        int count = 0;
        while (count < partySlots.Length && _bulwarkGuardProcs.TryDequeue(out int slot))
            partySlots[count++] = slot;
        return count;
    }

    private PartyMemberRuntimeMods ReadMemberMods(int slot) =>
        (uint)slot < (uint)_memberMods.Length ? _memberMods[slot] : default;

    private int ApplyIncomingDamageModifiers(int slot, int incomingDamage, nint victimBehavior = 0)
    {
        if (incomingDamage <= 0 || (uint)slot >= (uint)_memberMods.Length)
            return incomingDamage;
        var defense = Volatile.Read(ref _rolanDefense); // Pin one run for the entire hit.
        int damage = incomingDamage;
        var mod = _memberMods[slot];
        if (damage > 1)
        {
            double scale = 1.0;
            if (float.IsFinite(mod.IncomingDamageReductionFraction) && mod.IncomingDamageReductionFraction > 0f)
                scale *= 1.0 - Math.Clamp(mod.IncomingDamageReductionFraction, 0f, 0.50f);

            if (mod.BulwarkChancePercent > 0f && mod.BulwarkReductionFraction > 0f)
            {
                int tick = _memberModsCurrentTick;
                int nextReady = Volatile.Read(ref _bulwarkNextReadyTick[slot]);
                if (tick >= nextReady)
                {
                    bool procs = mod.BulwarkChancePercent >= 100f;
                    if (!procs)
                    {
                        uint x = _bulwarkRng;
                        x ^= x << 13;
                        x ^= x >> 17;
                        x ^= x << 5;
                        _bulwarkRng = x == 0 ? 0x5A17C0DEu : x;
                        float roll = (x & 0x00FFFFFFu) / 16777216f * 100f;
                        procs = roll < mod.BulwarkChancePercent;
                    }
                    if (procs && Interlocked.CompareExchange(ref _bulwarkNextReadyTick[slot], tick + Math.Max(1, mod.BulwarkCooldownTicks), nextReady) == nextReady)
                    {
                        scale *= 1.0 - Math.Clamp(mod.BulwarkReductionFraction, 0f, 0.50f);
                        if (_bulwarkGuardProcs.Count < 32)
                            _bulwarkGuardProcs.Enqueue(slot);
                    }
                }
            }

            if (scale < 0.999)
            {
                scale = Math.Max(0.35, scale);
                damage = Math.Max(1, (int)Math.Round(damage * scale));
            }
        }

        if (defense is null) return damage;
        if (damage > 0 && defense.Shield(slot) > 0)
        {
            Vector3 pos = victimBehavior != 0 && TryPosition(victimBehavior, out var vp) ? vp : Frame.PlayerPosition;
            damage -= defense.Absorb(slot, damage, pos);
        }

        // Phase 2 Vitality EX (Phoenix Overbloom) Second Wind lethal save (90s ICD):
        // Prevents lethal hit, restores HP to 35% Max HP, and notifies RolanState for 3s 50% DR + 8m purge.
        if (damage > 0 && defense.CanSave(slot) && victimBehavior != 0)
        {
            nint statOwner = TryResolveStatOwner(victimBehavior, out var resolved) ? resolved : victimBehavior;
            if (ReadMemory(statOwner + ExHp + 0x10, out ulong curHp) && curHp > 0 && (ulong)damage >= curHp)
            {
                Vector3 pos = TryPosition(victimBehavior, out var vp) ? vp : Frame.PlayerPosition;
                if (defense.TrySave(slot, damage, pos))
                {
                    ulong liveMax = ReadMemory(statOwner + ExHp + 0x18, out ulong mx) && mx > 1
                        ? mx
                        : (ulong)Math.Max(1L, defense.MaxHp(slot));
                    ulong healTarget = Math.Max(1UL, (ulong)Math.Round(liveMax * 0.35));
                    if (healTarget > curHp)
                    {
                        *(ulong*)(statOwner + ExHp + 0x10) = healTarget;
                        if (victimBehavior != statOwner && ReadMemory(victimBehavior + ExHp + 0x10, out ulong fhp) && fhp > 0)
                            *(ulong*)(victimBehavior + ExHp + 0x10) = healTarget;
                    }
                    damage = 0;
                }
            }
        }

        return damage;
    }
}
