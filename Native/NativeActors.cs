using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge
{
    private const int AllocationCap = 400;
    private const int PendingCap = 48;
    private const int MaxRetirementsPerFrame = 20;
    private const int MaxStrayDeadCleanupsPerSweep = 48;
    private const int MaxEffectCreatesPerFrame = 4;
    private const int MaxEffectRetirementsPerFrame = 4;
    private const int FastRetirementAttempts = 6;
    private const double LoadTimeout = 25;
    private const double NaturalDeathGrace = 2.0;
    private const double EffectLifetimeSeconds = 5.0;
    private const int MaxPendingEffects = 48;
    private const uint ChainBurstObjectId = 0x4e00c;
    private const uint LapideObjectId = 0x28000;
    private const int LapideSwordEffect = 5500;
    private const int LapideLandingEffect = 5520;
    private const uint GatekeeperObjectId = 0x10d1200; // so1200 (Storm-Mane Gatekeeper)
    private const uint PhantomFlurryObjectId = 0x10d4a00; // so4a00 (Furycane Nihilla)
    private const int PhantomGustStartEffect = 11;       // 0xb: small wind gust nihilla
    private const int PhantomGustEndEffect = 12;         // 0xc: small wind gust ending nihilla
    private const int PhantomTornadoStartEffect = 100;   // 0x64: tornado nihilla
    private const int PhantomTornadoEndEffect = 101;     // 0x65: tornado nihilla ending
    private const uint WorldSphereObjectId = 0x28300;    // em8300 (The World)
    private const int WorldBubbleBaseStartEffect = 5211; // 0x145b: the world bubble aoe tier 1
    private const int WorldBubbleBaseEndEffect = 5217;   // 0x1461: the world bubble aoe tier 1 end
    private const int WorldBubbleEvoStartEffect = 5210;  // 0x145a: the world bubble aoe tier 2
    private const int WorldBubbleEvoEndEffect = 5216;    // 0x1460: the world bubble aoe tier 2 end
    private const int EventHorizonStartEffect = 4090;    // 0xffa: The World black hole start
    private const int EventHorizonEndEffect = 4089;      // 0xff9: The World black hole end
    private const int PrismShardsBaseEffect = 2024;      // 0x7e8: glass shards explosion
    private const int PrismShardsEvoEffect = 3034;       // 0xbda: big glass shards explosion
    private const int PrismGroundShatterEffect = 2702;   // 0xa8e: ground glass shatter aftershock
    private const int StormBoltSmallEffect = 4232;       // 0x1088: lightning strike small
    private const int StormBoltMedEffect = 8051;         // 0x1f73: lightning strike medium
    private const int StormBoltEvoEffect = 8049;         // 0x1f71: delayed large lightning strike
    private const int ResonanceRingBaseEffect = 4019;    // 0xfb3: Pyet-A expanding ring shockwave
    private const int ResonanceRingEvoEffect = 4014;     // 0xfae: Pyet-A quicker expanding ring shockwave
    // Seven verified character/boss skill banks powering all 13 distinct Rune VFX (zero core chain-burst reuse):
    private const uint RuneGranObjectId = 0x10000;       // pl0000 (Gran): #5200 Phalanx Barrier Shield
    private const uint ProtoBahamutExplosionBankObjectId = 0x28401; // em8401: #9040 Logos Echo explosion (Transcendent Blue burst)
    private const uint RuneIoObjectId = 0x10400;         // pl0400 (Io): #5023 Fire Explosion, #5010 Lightning, #512 Stargaze III
    private const uint RuneIdObjectId = 0x11900;         // pl1900 (Id): #5540 Umbral Counter Burst Lv2, #5555 Godmight Burst Lv3 Super
    private const uint RuneSandalphonObjectId = 0x12100; // pl2100 (Sandalphon): #5502 Archangel Supernova Explosion
    private const uint RuneFedielObjectId = 0x12900;     // pl2900 (Fediel): #11 Malice Finish, #221 Finish Ball Fin, #5441 Cursed Eruption
    private const uint RuneLancelotObjectId = 0x10800;   // pl0800 (Lancelot): #5341 Vogen Ice Burst, #5342 Vogen Ice Nova
    private const uint RuneFurycaneObjectId = 0x27200;   // em7200 (Furycane): #5801 Sustained Whirlwind Cyclone (2.67s)
    // Twelve verified Hero/Boss/Summon skill banks (+ resident core #52) powering all 23 distinct Mastery VFX:
    private const uint MasteryNarmayaObjectId = 0x11400;          // pl1400 (Narmaya): #5200 Sakura Flash, #5300 Crescent Rend
    private const uint MasteryCagliostroObjectId = 0x11800;       // pl1800 (Cagliostro): #5400 Alchemy Collapse, #5100 Ouroboros Sigil
    private const uint MasterySeofonObjectId = 0x12200;           // pl2200 (Seofon): #5800 Spirit Tempest, #6200 Astral Edge
    private const uint MasteryZetaObjectId = 0x11600;             // pl1600 (Zeta): #5300 Crimson Flare, #5400 Inferno Lances
    private const uint MasteryGallanzaPlObjectId = 0x12400;       // pl2400 (Gallanza Pl): #1100 (0x44c) Cyclone Spin Tremor
    private const uint MasteryEustaceObjectId = 0x12700;          // pl2700 (Eustace): #5632 (0x1600) Overvolt Thunder Explosion
    private const uint MasteryEugenObjectId = 0x10500;            // pl0500 (Eugen): #3100 (0xc1c) Demolition Blast, #5710 (0x164e) Caustic Haze
    private const uint MasteryGallanzaObjectId = 0x22000;         // em2000 (Gallanza): #8114 (0x1fb2) Spearquake Surge, #8116 (0x1fb4) Cataclysm Explosion
    private const uint MasteryLuciliusObjectId = 0x27700;         // em7700 (Lucilius): #5000 Paradise Judgment, #2400 Orbital Void
    private const uint MasteryPyetAObjectId = 0x23100;            // em3100 (Pyet-A): #5000 Plasma Surge, #7000 Aether Barrage
    private const uint MasteryBeelzebubSummonObjectId = 0x10d9200;// so9200 (Beelzebub Summon): #2100 Chaos Legion, #2200 Abyssal Karma
    private const uint MasteryManagarmrSummonObjectId = 0x10d4b00;// so4b00 (Managarmr Summon): #110 Glacial Howl, #112 Frost Fang
    // 2026-11-28 hero-matched Mastery banks (Siegfried, Katalina, Rackam; Io reuses pl0400 and Rackam M1 reuses pl0500):
    private const uint MasteryGoblinWarriorObjectId = 0x20005;    // em0005 (Goblin Warrior): #18 shield-slam rock burst, #3002 overdrive rock burst
    private const uint MasteryIdHumanObjectId = 0x22200;          // em2200 (Id, human): #2090 rush-slash wave (ShotVfxAction, 14 m/s)
    private const uint MasteryManagarmrObjectId = 0x27300;        // em7300 (Managarmr): #2020 tail slash, #1000 ice burst
    private const uint MasteryRackamObjectId = 0x10300;           // pl0300 (Rackam): #5510 Collateral shell, #5520 Collateral explosion
    private const uint MasteryRosettaObjectId = 0x10600; // pl0600
    private const uint MasteryGhandagozaObjectId = 0x11500; // pl1500
    private const uint MasteryAncientDragonObjectId = 0x21800; // em1800
    private const uint MasteryVrazarekObjectId = 0x21801; // em1801
    private const uint MasteryRadisObjectId = 0x21805; // em1805
    private const uint MasteryQuakadileObjectId = 0x20500; // em0500
    private const uint MasteryVulkanBollaObjectId = 0x27100; // em7100
    private const int MaxActiveEffects = 64;
    private const uint TreasureChestObjectId = 0x0f5101; // ba5101_Gold (Quest-completion golden treasure chest)
    private const int MaxPhysicalChests = 32;
    private const int MaxChestCreatesPerFrame = 3;
    private const int BaTreasureBoxStateOffset = 0x40;
    private const int BaTreasureBoxInteractFlagOffset = 0x838;
    private nint _lapideAsset;
    private nint _phantomAsset;
    private nint _worldAsset;
    private nint _treasureChestAsset;
    private int _lapideLoadAttempts, _phantomLoadAttempts, _worldLoadAttempts, _treasureChestLoadAttempts;
    private bool _lapideLoadAttempted, _lapideMissingLogged, _lapideSpawnLogged, _lapideLandingLogged, _elemSpawnLogged;
    private bool _phantomLoadAttempted, _phantomMissingLogged, _phantomSpawnLogged, _phantomEndingLogged;
    private bool _worldLoadAttempted, _worldMissingLogged, _worldSpawnLogged, _worldEndingLogged;
    private bool _treasureChestLoadAttempted, _treasureChestSpawnLogged, _treasureChestOpenLogged;
    private bool _runeSkillVfxLogged, _masterySkillVfxLogged;

    private sealed class SkillVfxBankSlot(uint objectId, string code)
    {
        public readonly uint ObjectId = objectId;
        public readonly string Code = code;
        public nint Asset;
        public bool LoadAttempted;
        public int LoadAttempts;
        public bool MissingLogged;
    }

    private readonly SkillVfxBankSlot[] _skillVfxBanks =
    [
        new(GatekeeperObjectId, "so1200"),
        // 7 Rune banks
        new(RuneGranObjectId, "pl0000"),
        new(RuneIoObjectId, "pl0400"),
        new(RuneIdObjectId, "pl1900"),
        new(RuneSandalphonObjectId, "pl2100"),
        new(RuneFedielObjectId, "pl2900"),
        new(RuneLancelotObjectId, "pl0800"),
        new(RuneFurycaneObjectId, "em7200"),
        // 12 Mastery banks (7 Heroes + 3 Bosses + 2 Summons; core 0x7c0000 #52 is permanently resident)
        new(MasteryNarmayaObjectId, "pl1400"),
        new(MasteryCagliostroObjectId, "pl1800"),
        new(MasterySeofonObjectId, "pl2200"),
        new(MasteryZetaObjectId, "pl1600"),
        new(MasteryGallanzaPlObjectId, "pl2400"),
        new(MasteryEustaceObjectId, "pl2700"),
        new(MasteryEugenObjectId, "pl0500"),
        new(MasteryGallanzaObjectId, "em2000"),
        new(MasteryLuciliusObjectId, "em7700"),
        new(MasteryPyetAObjectId, "em3100"),
        new(MasteryBeelzebubSummonObjectId, "so9200"),
        new(MasteryManagarmrSummonObjectId, "so4b00"),
        new(MasteryGoblinWarriorObjectId, "em0005"),
        new(MasteryIdHumanObjectId, "em2200"),
        new(MasteryManagarmrObjectId, "em7300"),
        new(MasteryRackamObjectId, "pl0300"),
        new(MasteryRosettaObjectId, "pl0600"),
        new(MasteryGhandagozaObjectId, "pl1500"),
        new(MasteryAncientDragonObjectId, "em1800"),
        new(MasteryVrazarekObjectId, "em1801"),
        new(MasteryRadisObjectId, "em1805"),
        new(MasteryQuakadileObjectId, "em0500"),
        new(MasteryVulkanBollaObjectId, "em7100"),
        new(0x10700, "pl0700"),
        new(0x11700, "pl1700"),
        new(0x21806, "em1806"),
        new(0x27310, "em7310"),
        new(0x28100, "em8100"),
        new(0x20103, "em0103"),
        new(0x22300, "em2300"),
        new(0x12000, "pl2000"),
        new(0x12500, "pl2500"),
        new(0x12800, "pl2800"),
        new(0x10d0200u, "so0200"),
        new(0x28401u, "em8401"),
        new(0x10d0300u, "so0300"),
        new(0x10d0400u, "so0400"),
    ];
    private int _nextChestId;
    private FrozenTimerClock _frozenClock;

    // p701 (The Forgotten Sky) safe circular combat floor
    private static readonly Vector3 ArenaCenter = new(0f, 0f, 10f);
    private const float SafeRadius = 29f;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct EntityHandle(uint Index, uint Padding, nint Object, nint Generation)
    {
        public ActorKey Key => new(Object, Generation);
    }

    private sealed record RosterEntry(int ModelId, string Name, bool IsBoss);

    private sealed class Enemy(nint context, EntityHandle handle, int modelId, string name, nint behavior, nint vtable, nint healthVtable, nint damageFn)
    {
        public readonly nint Context = context;
        public readonly EntityHandle Handle = handle;
        public readonly int ModelId = modelId;
        public readonly string Name = name;
        public readonly nint Behavior = behavior;
        public readonly nint Vtable = vtable;
        public readonly nint HealthVtable = healthVtable;
        public readonly nint DamageFn = damageFn;
        public readonly long SpawnedAt = Stopwatch.GetTimestamp();
        public Vector3 Position;
        public ulong LastHp = 1;
        public ulong MaxHp = 1;
        /// <summary>The director frame <see cref="Position"/>, <see cref="LastHp"/> and <see cref="MaxHp"/> were read in; 0 forces a new read.</summary>
        public long SampledFrame;
        public long RetireAt;
        public int RetirementAttempts;
        public long DragonWakeDeadline;
    }

    private sealed class Request(nint context, int modelId, Vector3 position, int level, float scale, long started)
    {
        public readonly nint Context = context;
        public readonly int ModelId = modelId;
        public Vector3 Position = position;
        public readonly int Level = level;
        public readonly float Scale = scale;
        public long Started = started;
        public nint Asset;
        public SpawnStatus Status;
        public ActorKey Actor;
    }

    private sealed class ActiveEffect(nint context, EntityHandle handle, long retireAt)
    {
        public readonly nint Context = context;
        public readonly EntityHandle Handle = handle;
        public long RetireAt = retireAt;
        public int Attempts;
        public SpellVisualTicket? LandingTicket;
        public bool FollowPlayer;
        public bool UsesLapideBank;
        public bool UsesPhantomBank;
        public bool UsesWorldBank;
        public uint TrackedRuneBankObjectId;
        public MarkerKind FollowUpSpell;
        public uint FollowUpBankObjectId;
        public int FollowUpEffectId = -1;
        public string? FollowUpAudioEvent;
        public bool RetireOnFollowUp;
        public Vector3 Position;
        /// <summary>Projectile: world velocity applied to the Ete00c anchor every unfrozen frame until TravelRemaining runs out.</summary>
        public Vector3 Velocity;
        public float TravelRemaining;
        /// <summary>Charge-up skip: the effect controller whose playback rate (+0x154) is raised, and the frames left before it is restored.</summary>
        public nint SkipController;
        public nint SkipRefObj;
        public int SkipFramesLeft;
        public string? MasterySoundBank;
        public string? DelayedMasterySound;
        public long DelayedMasterySoundAt;
        public Vector3 MasteryAudioOffset;
    }

    private sealed class PhysicalChest(int id, nint context, Vector3 position)
    {
        public readonly int Id = id;
        public readonly nint Context = context;
        public readonly Vector3 Position = position;
        public EntityHandle Handle;
        public nint Behavior;
        public TreasureChestVisualState State = TreasureChestVisualState.Pending;
        public bool PendingOpen;
        public bool IdleLocked;
        public long RetireAt;
        public int RetireAttempts;
    }

    private readonly Dictionary<int, RosterEntry> _roster = [];
    private readonly Dictionary<int, Request> _requests = [];
    private readonly Dictionary<ActorKey, Enemy> _actors = [];
    private readonly List<ActorKey> _invalid = [];
    private readonly EffectPlacement _pendingEffects;
    private bool _effectFullLogged, _dummyDispatchLogged, _enemyDamageLogged;
    private readonly List<ActiveEffect> _activeEffects = [];
    private readonly Dictionary<int, PhysicalChest> _treasureChests = [];
    private readonly List<int> _retiredChestIds = [];
    private nint[] _bossBehaviorPtrs = [];
    private nint[] _pruneObjects = [], _pruneGens = [];
    private uint _pruneCapacity;
    private bool _pruneSnapshotValid;
    private int _totalCreated, _totalRetired;
    private readonly nint[] _earlyMobPreloadAssets = new nint[Encounters.EarlyMobs.Length];
    private readonly DeferredAssetReleaser _deferredAssetReleaser = new();
    private readonly DemandedVfxBankQueue _vfxBankQueue = new();
    private int _earlyMobPreloadIndex, _earlyMobPreloadCooldown;
    private nint _activeWorldPropAsset;
    private long _activeWorldPropStartedAt;
    private long _trainingEnteredAt;
    private int _contextEnemiesCreated;
    private bool _openingWaveLogged;
    private int _slowPlacementLogs, _slowStageLogs;
    private int _latestWaveMobLevel = 240;
    private int _strayPromoted, _strayDeadCleaned, _lastEntityTableUsed, _lastEntityTableCapacity;
    private long _nextStrayLevelSweep;

    private void BindRoster()
    {
        // 31 verified leak-free non-boss entries: 23 standard mobs + 5 rare Slimes + 3 minibosses (zero quest_boss_param bosses)
        int[] mobs = [
            0x0000, 0x0001, 0x0002, 0x0003, 0x0004,
            0x0100, 0x0101, 0x0200, 0x0201, 0x0300, 0x0400,
            0x0600, 0x0601, 0x0602, 0x0603, 0x0604, 0x0605,
            0x0701, 0x0705, 0x2600,
            0x0800, 0x0801, 0x0802, 0x0804, 0x0805,
            0x1000, 0x1001, 0x1002, 0x1003, 0x1004, 0x1005
        ];
        // 23 verified p701-compatible boss classes (includes Gerasene/Scarmiglione/Blizzadile/Infernadile)
        int[] bosses = [
            0x0005, 0x0102, 0x0103, 0x0500, 0x0501, 0x0502, 0x0706, 0x1700, 0x1800,
            0x2000, 0x2100, 0x3100, 0x2200, 0x2300, 0x2400, 0x7200, 0x7300,
            0x7600, 0x7700, 0x8000, 0x8100, 0x8200, 0x8300
        ];
        foreach (var id in mobs) _roster[id] = new RosterEntry(id, $"Em{id:x4}", IsBoss: false);
        foreach (var id in bosses) _roster[id] = new RosterEntry(id, $"Em{id:x4}", IsBoss: true);
    }

    private static Vector3 ClampArenaPosition(Vector3 position)
    {
        var dx = position.X - ArenaCenter.X;
        var dz = position.Z - ArenaCenter.Z;
        var distSq = dx * dx + dz * dz;
        if (distSq > SafeRadius * SafeRadius)
        {
            var scale = SafeRadius / MathF.Sqrt(distSq);
            dx *= scale;
            dz *= scale;
        }
        return new Vector3(ArenaCenter.X + dx, ArenaCenter.Y, ArenaCenter.Z + dz);
    }

    private bool TryResolveClearSpawnSite(ref Vector3 site)
    {
        float minPlayerSq = _trainingActive ? 4f : 9f;
        bool IsClear(Vector3 candidate)
        {
            if (Vector3.DistanceSquared(candidate, Frame.PlayerPosition) < minPlayerSq) return false;
            foreach (var request in _requests.Values)
                if (Vector3.DistanceSquared(candidate, request.Position) < 1f) return false;
            return true;
        }
        if (IsClear(site)) return true;
        for (int i = 0; i < 6; i++)
        {
            float angle = i * (MathF.Tau / 6f);
            var offset = new Vector3(MathF.Cos(angle) * 2.5f, 0f, MathF.Sin(angle) * 2.5f);
            var candidate = _trainingActive ? site + offset : ClampArenaPosition(site + offset);
            if (IsClear(candidate)) { site = candidate; return true; }
        }
        return false;
    }

    public SpawnStatus Spawn(int requestId, int modelId, Vector3 position, int level, float healthScale, out ActorKey actor)
    {
        actor = default;
        nint ownerCtx = ActiveOwnerContext;
        if (!OnStageThread || ownerCtx == 0 || !IsCombatFrame || !Frame.CombatAllowed || _ending || _paused || !_roster.ContainsKey(modelId) ||
            !float.IsFinite(healthScale) || !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z)) return SpawnStatus.Rejected;
        if (_requests.TryGetValue(requestId, out var existing))
        {
            if (existing.Status == SpawnStatus.Waiting) return SpawnStatus.Waiting;
            _requests.Remove(requestId);
            actor = existing.Actor;
            return existing.Status;
        }
        if (_actors.Count + _requests.Count >= AllocationCap || _requests.Count >= PendingCap) return SpawnStatus.Rejected;

        var site = _trainingActive ? position : ClampArenaPosition(position);
        if (!TryResolveClearSpawnSite(ref site)) return SpawnStatus.Rejected;

        _requests[requestId] = new Request(
            ownerCtx,
            modelId,
            site,
            Math.Clamp(level, 1, 500),
            Math.Clamp(healthScale, 0.1f, 15_000f),
            Stopwatch.GetTimestamp());
        if (modelId == 0x7600)
            _em7600Present = true;
        return SpawnStatus.Waiting;
    }

    public void CancelSpawn(int requestId)
    {
        if (!OnStageThread || !_requests.Remove(requestId, out var request)) return;
        ReleaseRequestAsset(request);
        if (request.Status == SpawnStatus.Spawned) Retire(request.Actor);
    }

    public bool TryRead(ActorKey actor, out ActorSample sample)
    {
        sample = default;
        if (!OnStageThread) return false;
        if (_trainingActive && _trainingDummyHandle.Object != 0 && actor == _trainingDummyHandle.Key && DummyMatches())
        {
            if (TryPosition(_trainingDummyBeh, out var dpos)) _trainingDummyPos = dpos;
            ulong dHp = ReadMemory(_trainingDummyBeh + ExHp + 0x10, out ulong curHp) && curHp > 0 ? curHp : _trainingDummyMaxHp;
            ulong dMax = ReadMemory(_trainingDummyBeh + ExHp + 0x18, out ulong mxHp) && mxHp > 0 ? mxHp : _trainingDummyMaxHp;
            _trainingDummyMaxHp = Math.Max(1UL, dMax);
            sample = new(_trainingDummyPos, (long)Math.Clamp(dHp, 1UL, (ulong)long.MaxValue), (long)Math.Clamp(_trainingDummyMaxHp, 1UL, (ulong)long.MaxValue));
            return true;
        }
        if (!_actors.TryGetValue(actor, out var enemy) || enemy.Context != ActiveOwnerContext) return false;
        bool live;
        if (_pruneSnapshotValid)
        {
            var idx = enemy.Handle.Index;
            live = idx != 0 && idx <= _pruneCapacity &&
                _pruneObjects[idx - 1] == enemy.Handle.Object &&
                _pruneGens[idx - 1] == enemy.Handle.Generation &&
                _pruneObjects[idx - 1] != 0;
        }
        else if (TryEntityTable(out var objects, out var generations, out var capacity) &&
                 TryMatch(enemy.Handle, objects, generations, capacity, out var matched))
        {
            live = matched;
        }
        else
        {
            live = true;
        }
        if (!live) return false;
        // Spells, runes and masteries all look at the same horde within one director frame. Enemies only move and lose
        // health in the game's own update, so one read per enemy and frame serves every caller; Damage refreshes the rest.
        if ((_directorFrame == 0 || enemy.SampledFrame != _directorFrame) &&
            ReadMemory(enemy.Handle.Object + ObjectBehavior, out nint actual) && actual == enemy.Behavior)
        {
            const int blockStart = 0x28, blockLength = ExHp + 0x20 - blockStart;
            var block = stackalloc byte[blockLength];
            if (ReadBlock(actual + blockStart, block, blockLength))
            {
                enemy.LastHp = *(ulong*)(block + ExHp + 0x10 - blockStart);
                ulong maxHp = *(ulong*)(block + ExHp + 0x18 - blockStart);
                if (maxHp > 0) enemy.MaxHp = maxHp;
                if (TryPartPosition(*(nint*)block, out var position)) enemy.Position = position;
                enemy.SampledFrame = _directorFrame;
            }
        }
        sample = new(enemy.Position, (long)Math.Min(enemy.LastHp, long.MaxValue), (long)Math.Clamp(enemy.MaxHp, 1UL, (ulong)long.MaxValue));
        return true;
    }

    public void Retire(ActorKey actor)
    {
        if (!(OnGameThread && (_updatingStage || _pumpingPlacement)) || !_actors.TryGetValue(actor, out var enemy) || enemy.RetireAt != 0) return;
        var now = Stopwatch.GetTimestamp();
        var dead = Live(enemy.Handle) && ReadMemory(enemy.Behavior + ExHp + 0x10, out ulong hp) && hp == 0;
        enemy.RetireAt = dead ? now + (long)(NaturalDeathGrace * Stopwatch.Frequency) : now;
    }

    public bool Damage(ActorKey actor, int amount, out int dealt, out bool nativeNumber)
    {
        dealt = 0;
        nativeNumber = false;
        if (!OnStageThread || !CanDamage || amount <= 0 || !Frame.CombatAllowed || _paused || !IsCombatSessionActive)
            return false;
        if (_trainingActive && _trainingDummyHandle.Object != 0 && actor == _trainingDummyHandle.Key && DummyMatches())
        {
            if (TryPosition(_trainingDummyBeh, out var dpos)) _trainingDummyPos = dpos;
            // The immortal dummy records a hit even when its HP stays constant. Do not
            // report a synthetic hit if no native call ran or this handle disappeared.
            if (_trainingDummyDamageFn == 0 || !ReadMemory(_trainingDummyBeh + ExHp + 0x10, out ulong dummyBefore) || dummyBefore == 0)
                return false;
            ((delegate* unmanaged<nint, ulong, int, void>)_trainingDummyDamageFn)(_trainingDummyBeh + ExHp, (uint)amount, 0);
            if (!DummyMatches() || !ReadMemory(_trainingDummyBeh + ExHp + 0x10, out ulong dummyAfter)) return false;
            if (dummyBefore > dummyAfter)
                dealt = (int)Math.Min(dummyBefore - dummyAfter, int.MaxValue);
            else
                dealt = _gatekeeperDummyHook is not null ? (int)ScaleGatekeeperDamage(_trainingDummyBeh + ExHp, (uint)amount) : amount;
            if (!_dummyDispatchLogged)
            {
                _dummyDispatchLogged = true;
                _log($"attack damage: Sir Barrold recorder called ({amount}); HP {dummyBefore} -> {dummyAfter}");
            }
            nativeNumber = TryShowSpellDamage(_trainingDummyPos, dealt);
            return true;
        }
        if (!_actors.TryGetValue(actor, out var enemy) || enemy.Context != ActiveOwnerContext || enemy.RetireAt != 0 ||
            !ActorMatches(enemy) || !ReadMemory(enemy.Behavior + ExHp + 0x10, out ulong before) || before == 0)
            return false;

        // Same ExHp[10] virtual as DamageApply, preserving each enemy class's native override.
        enemy.SampledFrame = 0;
        ((delegate* unmanaged<nint, ulong, int, void>)enemy.DamageFn)(enemy.Behavior + ExHp, (uint)amount, 0);
        if (!ActorMatches(enemy) || !ReadMemory(enemy.Behavior + ExHp + 0x10, out ulong after) || after >= before)
            return false;
        dealt = (int)Math.Min(before - after, int.MaxValue);
        if (!_enemyDamageLogged)
        {
            _enemyDamageLogged = true;
            _log($"attack damage: enemy {enemy.Handle.Index} HP {before} -> {after}");
        }
        nativeNumber = TryShowSpellDamage(enemy.Position, dealt);
        return true;
    }

    public void ApplyStatus(ActorKey actor, int statusId, float seconds)
    {
        if (!OnStageThread || _symbols.EmAddStatus == 0 || seconds <= 0 || !Frame.CombatAllowed || _paused || !IsCombatSessionActive)
            return;
        if (_trainingActive && _trainingDummyHandle.Object != 0 && actor == _trainingDummyHandle.Key && DummyMatches())
        {
            try
            {
                var sourceObj = _playerObject != 0 ? _playerObject : _trainingDummyHandle.Object;
                ((delegate* unmanaged<nint, nint, int, float, float, int, int, byte, int, byte, nint>)_symbols.EmAddStatus)(
                    _trainingDummyBeh, sourceObj, statusId, seconds, 1.0f, 100, 0, 0, 0, 0);
            }
            catch { /* Guard native status call against dummy state. */ }
            return;
        }
        if (!_actors.TryGetValue(actor, out var enemy) || enemy.Context != ActiveOwnerContext || enemy.RetireAt != 0 ||
            !ActorMatches(enemy))
            return;
        try
        {
            enemy.SampledFrame = 0;
            var sourceObj = _playerObject != 0 ? _playerObject : enemy.Handle.Object;
            ((delegate* unmanaged<nint, nint, int, float, float, int, int, byte, int, byte, nint>)_symbols.EmAddStatus)(
                enemy.Behavior, sourceObj, statusId, seconds, 1.0f, 100, 0, 0, 0, 0);
        }
        catch { /* Guard native status call against invalid enemy states. */ }
    }

    public SpellVisualTicket SpawnSpellEffect(MarkerKind spell, Vector3 position, float radius, float attackRate, int level, bool playSound = true) =>
        QueueSpellEffect(spell, position, radius, attackRate, level, playSound, 0f, Vector3.Zero, 0f);

    public SpellVisualTicket SpawnSpellEffectFacing(MarkerKind spell, Vector3 position, float yawRadians, float radius, int level, bool playSound = true) =>
        QueueSpellEffect(spell, position, radius, 1f, level, playSound, float.IsFinite(yawRadians) ? yawRadians : 0f, Vector3.Zero, 0f);

    public SpellVisualTicket SpawnSpellProjectile(MarkerKind spell, Vector3 origin, Vector3 direction, float speed, float travelSeconds, bool playSound = true)
    {
        var dir = new Vector3(direction.X, 0f, direction.Z);
        float len = dir.Length();
        if (!float.IsFinite(len) || len < 0.001f || !float.IsFinite(speed) || !float.IsFinite(travelSeconds))
            return SpawnSpellEffect(spell, origin, 2f, 1f, 1, playSound);
        dir /= len;
        float clampedSpeed = Math.Clamp(speed, 1f, 60f);
        float clampedTravel = Math.Clamp(travelSeconds, 0.1f, 4f);
        return QueueSpellEffect(spell, origin, 2f, 1f, 1, playSound, MathF.Atan2(dir.X, dir.Z), dir * clampedSpeed, clampedTravel);
    }

    private SpellVisualTicket QueueSpellEffect(MarkerKind spell, Vector3 position, float radius, float attackRate, int level, bool playSound,
        float yawRadians, Vector3 velocity, float travelSeconds)
    {
        var ticket = new SpellVisualTicket { State = SpellVisualState.Unavailable };
        if (!OnGameThread || !IsCombatFrame || !Frame.CombatAllowed || _paused || _ending || !_symbols.SpellEffectsVerified || !IsCombatSessionActive)
            return ticket;
        if (!Encounters.ValidPosition(position)) return ticket;
        var site = position; // enemy world position, not the spawn-floor clamp
        var clampedRadius = Math.Clamp(float.IsFinite(radius) ? radius : 3.5f, 1.5f, 18f);
        var clampedRate = Math.Clamp(float.IsFinite(attackRate) ? attackRate : 1.0f, 0.1f, 25f);
        var clampedTier = Math.Clamp(level, 1, 3);
        var effect = new PendingEffect(spell, site, clampedRadius, clampedRate, clampedTier, Stopwatch.GetTimestamp(), playSound, ticket)
        {
            YawRadians = yawRadians,
            Velocity = velocity,
            TravelSeconds = travelSeconds
        };

        // Always defer to placement, the native caller's creation-safe TLS.
        if (_pendingEffects.Count < MaxPendingEffects)
            _pendingEffects.Enqueue(effect);
        else if (!_effectFullLogged)
        {
            _effectFullLogged = true;
            _log($"attack FX {spell}: visual queue full; retaining scheduled impact");
        }
        return ticket;
    }

    public void WarmupAttackVfx(UpgradeId upgrade)
    {
        if (!OnGameThread || !_symbols.SpellEffectsVerified || _ending) return;
        foreach (var req in VfxWarmupPolicy.BanksForAttack(upgrade))
            _vfxBankQueue.Enqueue(req);
    }

    public void WarmupRuneVfx(RuneId rune)
    {
        if (!OnGameThread || !_symbols.SpellEffectsVerified || _ending) return;
        uint bankId = VfxWarmupPolicy.BankObjectIdForRune(rune);
        if (bankId != 0)
            _vfxBankQueue.Enqueue(VfxWarmupPolicy.RequestForBankId(bankId));
    }

    public void WarmupMasteryVfx(HeroMasteryKit kit)
    {
        if (!OnGameThread || !_symbols.SpellEffectsVerified || _ending) return;
        foreach (uint bankId in VfxWarmupPolicy.BankObjectIdsForMasteryKit(kit))
            _vfxBankQueue.Enqueue(VfxWarmupPolicy.RequestForBankId(bankId));
    }

    public void WarmupVfxBank(uint objectId)
    {
        if (!OnGameThread || !_symbols.SpellEffectsVerified || _ending || objectId == 0) return;
        _vfxBankQueue.Enqueue(VfxWarmupPolicy.RequestForBankId(objectId));
    }

    private void ReleaseAssetDirect(nint asset)
    {
        if (asset != 0 && TryAssetSlots(asset, out _, out var release))
            ((delegate* unmanaged<nint, void>)release)(asset);
    }

    private void ReleaseAssetSafely(nint asset, bool allowBlocking = false, string? invalidVtableLabel = null)
    {
        if (asset == 0) return;
        if (!TryAssetSlots(asset, out _, out _))
        {
            if (invalidVtableLabel is not null)
                _log($"{invalidVtableLabel} release refused: invalid asset vtable");
            return;
        }
        _deferredAssetReleaser.ReleaseOrDefer(asset, IsAssetReady, ReleaseAssetDirect, allowBlocking);
    }

    private void PumpDeferredAssetReleases()
    {
        if (_deferredAssetReleaser.PendingCount == 0) return;
        _deferredAssetReleaser.Pump(IsAssetReady, ReleaseAssetDirect, maxPerFrame: 2);
    }

    private void FlushDeferredAssetReleases()
    {
        if (_deferredAssetReleaser.PendingCount == 0) return;
        _deferredAssetReleaser.FlushAll(ReleaseAssetDirect);
    }

    private bool CanStartBackgroundWorldPropPreload(WorldPropPreloadKind kind)
    {
        if (_paused) return false;
        if (!_trainingActive && _earlyMobPreloadIndex < Encounters.EarlyMobs.Length)
            return false;
        var now = Stopwatch.GetTimestamp();
        long anchor = _trainingActive ? _trainingEnteredAt : _questReadyAt;
        if (anchor == 0) return false;
        if (Stopwatch.GetElapsedTime(anchor, now).TotalSeconds < VfxWarmupPolicy.BackgroundPreloadDelaySeconds(kind))
            return false;
        if (_activeWorldPropAsset != 0)
        {
            if (!IsAssetReady(_activeWorldPropAsset) &&
                Stopwatch.GetElapsedTime(_activeWorldPropStartedAt, now).TotalSeconds < VfxWarmupPolicy.WorldPropInFlightTimeoutSeconds)
                return false;
            _activeWorldPropAsset = 0;
            _activeWorldPropStartedAt = 0;
        }
        return true;
    }

    private void TrackWorldPropPreload(nint asset, bool trackBackground)
    {
        if (asset == 0 || IsAssetReady(asset)) return;
        // Never let an explicit urgent prop spawn overwrite a still-loading background prop tracker.
        if (!trackBackground && _activeWorldPropAsset != 0) return;
        _activeWorldPropAsset = asset;
        _activeWorldPropStartedAt = Stopwatch.GetTimestamp();
    }

    private void TryStartWorldPropLoad(uint objectId, ref nint assetField, ref bool loadAttempted, ref int loadAttempts, bool trackBackground)
    {
        if (loadAttempted) return;
        if (assetField != 0)
        {
            loadAttempted = true;
            return;
        }
        nint asset = 0;
        ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&asset, objectId, 0);
        assetField = asset;
        loadAttempts++;
        if (asset != 0)
        {
            loadAttempted = true;
            TrackWorldPropPreload(asset, trackBackground);
        }
        else if (loadAttempts >= 3)
        {
            loadAttempted = true;
        }
    }

    private void ClearTrackedWorldProp(nint asset)
    {
        if (asset != 0 && _activeWorldPropAsset == asset)
        {
            _activeWorldPropAsset = 0;
            _activeWorldPropStartedAt = 0;
        }
    }

    private void PumpEarlyMobPreload()
    {
        var models = Encounters.EarlyMobs;
        if (_earlyMobPreloadIndex >= models.Length) return;
        if (_earlyMobPreloadCooldown > 0)
        {
            _earlyMobPreloadCooldown--;
            return;
        }
        int idx = _earlyMobPreloadIndex++;
        if (_earlyMobPreloadAssets[idx] == 0)
        {
            nint asset = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&asset, 0x20000u + (uint)models[idx], 0);
            _earlyMobPreloadAssets[idx] = asset;
        }
        _earlyMobPreloadCooldown = Math.Max(0, VfxWarmupPolicy.EarlyMobPreloadIntervalFrames - 1);
        // Once the 4 opening-burst mobs enter Relink's FIFO loader, queue the starter attack bank (Lapide)
        // so it loads inside Staging even if a staging hitch compresses the countdown.
        if (_earlyMobPreloadIndex >= VfxWarmupPolicy.EarlyMobHeadStartCount && _symbols.SpellEffectsVerified)
            _vfxBankQueue.Enqueue(new VfxBankRequest(LapideObjectId, VfxBankChannel.SpecialLapide));
    }

    private void ReleaseEarlyMobPreloadAssets(bool allowBlocking = false)
    {
        for (int i = 0; i < _earlyMobPreloadAssets.Length; i++)
        {
            var asset = _earlyMobPreloadAssets[i];
            _earlyMobPreloadAssets[i] = 0;
            ReleaseAssetSafely(asset, allowBlocking);
        }
    }

    private void PumpDemandedVfxBanks()
    {
        if (!_symbols.SpellEffectsVerified || !CanCreateObject()) return;
        if (!_trainingActive && _earlyMobPreloadIndex < VfxWarmupPolicy.EarlyMobHeadStartCount) return;
        _vfxBankQueue.Pump(Stopwatch.GetTimestamp(), Stopwatch.Frequency, IsVfxBankRequestReady, StartVfxBankRequest);
    }

    private bool IsVfxBankRequestReady(VfxBankRequest req) => req.Channel switch
    {
        VfxBankChannel.SpecialLapide => IsAssetReady(_lapideAsset),
        VfxBankChannel.SpecialPhantom => IsAssetReady(_phantomAsset),
        VfxBankChannel.SpecialWorld => IsAssetReady(_worldAsset),
        VfxBankChannel.SkillSlot => FindSkillVfxBank(req.ObjectId) is { Asset: var a } && IsAssetReady(a),
        _ => true
    };

    private VfxBankStartOutcome StartSpecialVfxBank(uint objectId, ref nint assetField, ref bool attempted, ref int attempts)
    {
        if (assetField != 0)
            return IsAssetReady(assetField) ? VfxBankStartOutcome.AlreadyReady : VfxBankStartOutcome.Started;
        if (attempted) return VfxBankStartOutcome.Failed;
        nint asset = 0;
        ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&asset, objectId, 0);
        assetField = asset;
        attempts++;
        if (asset != 0)
        {
            attempted = true;
            return IsAssetReady(asset) ? VfxBankStartOutcome.AlreadyReady : VfxBankStartOutcome.Started;
        }
        if (attempts >= 3)
        {
            attempted = true;
            return VfxBankStartOutcome.Failed;
        }
        return VfxBankStartOutcome.RetryLater;
    }

    private VfxBankStartOutcome StartVfxBankRequest(VfxBankRequest req) => req.Channel switch
    {
        VfxBankChannel.SpecialLapide => StartSpecialVfxBank(LapideObjectId, ref _lapideAsset, ref _lapideLoadAttempted, ref _lapideLoadAttempts),
        VfxBankChannel.SpecialPhantom => StartSpecialVfxBank(PhantomFlurryObjectId, ref _phantomAsset, ref _phantomLoadAttempted, ref _phantomLoadAttempts),
        VfxBankChannel.SpecialWorld => StartSpecialVfxBank(WorldSphereObjectId, ref _worldAsset, ref _worldLoadAttempted, ref _worldLoadAttempts),
        VfxBankChannel.SkillSlot => StartSkillSlotVfxBank(req.ObjectId),
        _ => VfxBankStartOutcome.Failed
    };

    private VfxBankStartOutcome StartSkillSlotVfxBank(uint objectId)
    {
        var slot = FindSkillVfxBank(objectId);
        if (slot is null) return VfxBankStartOutcome.Failed;
        if (slot.Asset != 0)
            return IsAssetReady(slot.Asset) ? VfxBankStartOutcome.AlreadyReady : VfxBankStartOutcome.Started;
        if (slot.LoadAttempted) return VfxBankStartOutcome.Failed;
        RequestSkillVfxBank(slot);
        if (slot.Asset != 0)
            return IsAssetReady(slot.Asset) ? VfxBankStartOutcome.AlreadyReady : VfxBankStartOutcome.Started;
        return slot.LoadAttempted ? VfxBankStartOutcome.Failed : VfxBankStartOutcome.RetryLater;
    }

    private void PumpPendingEffects()
    {
        if (!_symbols.SpellEffectsVerified || !CanCreateObject()) return;
        _pendingEffects.Pump(Math.Min(MaxEffectCreatesPerFrame, MaxActiveEffects - _activeEffects.Count), Stopwatch.GetTimestamp());
    }

    private nint LoadCombatAnchor()
    {
        nint asset = 0;
        ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&asset, ChainBurstObjectId, 0);
        // Just like the gallery, request an owned load when the resident lookup misses.
        if (asset == 0)
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&asset, ChainBurstObjectId, 0);
        return asset;
    }

    private bool WaitingForSpellBank(PendingEffect effect)
    {
        // Only Lapide and GatekeeperSpin require a specific bank in live runs; other casts have an elemental fallback.
        if (effect.Spell == MarkerKind.Lapide)
        {
            var req = new VfxBankRequest(LapideObjectId, VfxBankChannel.SpecialLapide);
            if (_lapideAsset == 0 && !_lapideLoadAttempted)
                _vfxBankQueue.Enqueue(req);
            return (_lapideAsset != 0 && !IsAssetReady(_lapideAsset)) || _vfxBankQueue.IsPendingOrLoading(req);
        }
        if (effect.Spell == MarkerKind.GatekeeperSpin)
        {
            var req = new VfxBankRequest(GatekeeperObjectId, VfxBankChannel.SkillSlot);
            var slot = FindSkillVfxBank(GatekeeperObjectId);
            if (slot is not null && slot.Asset == 0 && !slot.LoadAttempted)
                _vfxBankQueue.Enqueue(req);
            nint bank = slot?.Asset ?? 0;
            return (bank != 0 && !IsAssetReady(bank)) || _vfxBankQueue.IsPendingOrLoading(req);
        }
        // In Training Sandbox, hold immediate CAST preview clicks briefly while their demanded bank loads
        // so clicking CAST on an unowned spell shows its real VFX on click #1 instead of an elemental fallback.
        if (_trainingActive && effect.CustomBankObjectId == 0)
        {
            uint bankId = effect.Spell switch
            {
                MarkerKind.PhantomFlurry => PhantomFlurryObjectId,
                MarkerKind.WorldSphere or MarkerKind.EventHorizon or MarkerKind.PrismFracture or MarkerKind.Stormcaller => WorldSphereObjectId,
                MarkerKind.ResonanceRing => MasteryPyetAObjectId,
                MarkerKind.ProtoBahamut => VfxWarmupPolicy.ProtoBahamutBankId,
                MarkerKind.ProtoBahamutEvo => VfxWarmupPolicy.ProtoBahamutEvoBankId,
                _ => 0u
            };
            if (bankId != 0)
            {
                var req = VfxWarmupPolicy.RequestForBankId(bankId);
                return !IsVfxBankRequestReady(req) && _vfxBankQueue.IsPendingOrLoading(req);
            }
        }
        return false;
    }

    private void RequestSkillVfxBank(SkillVfxBankSlot slot)
    {
        if (slot.LoadAttempted) return;
        if (slot.Asset != 0)
        {
            slot.LoadAttempted = true;
            return;
        }
        nint asset = 0;
        ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&asset, slot.ObjectId, 0);
        slot.Asset = asset;
        slot.LoadAttempts++;
        // Retry transient zero returns up to 3 times on the preload cadence before latching attempted.
        if (asset != 0 || slot.LoadAttempts >= 3)
            slot.LoadAttempted = true;
    }

    private void ClearPendingEffects(bool allowBlocking = false)
    {
        _pendingEffects.Clear();
        _vfxBankQueue.Reset();
        _effectFullLogged = _dummyDispatchLogged = _enemyDamageLogged = false;
        ResetFrozenTimerState();
        // The native effect may still refer to the bank until its owning anchor is gone.
        _lapideLoadAttempts = _phantomLoadAttempts = _worldLoadAttempts = 0;
        _lapideLoadAttempted = _lapideMissingLogged = _lapideSpawnLogged = _lapideLandingLogged = _elemSpawnLogged = false;
        _phantomLoadAttempted = _phantomMissingLogged = _phantomSpawnLogged = _phantomEndingLogged = false;
        _worldLoadAttempted = _worldMissingLogged = _worldSpawnLogged = _worldEndingLogged = false;
        _runeSkillVfxLogged = _masterySkillVfxLogged = false;
        for (int b = 0; b < _skillVfxBanks.Length; b++)
        {
            _skillVfxBanks[b].LoadAttempted = _skillVfxBanks[b].MissingLogged = false;
            _skillVfxBanks[b].LoadAttempts = 0;
        }
        ReleaseLapideAssetWhenIdle(allowBlocking);
        ReleasePhantomAssetWhenIdle(allowBlocking);
        ReleaseWorldAssetWhenIdle(allowBlocking);
        ReleaseSkillVfxBankAssetsWhenIdle(allowBlocking);
        ReleaseGatekeeperSoundBankWhenIdle();
        ReleaseMasterySoundBanksWhenIdle();
    }

    private void ReleaseSkillVfxBankAssetsWhenIdle(bool allowBlocking = false)
    {
        for (int b = 0; b < _skillVfxBanks.Length; b++)
        {
            var slot = _skillVfxBanks[b];
            if (slot.Asset == 0) continue;
            if (_activeEffects.Any(e => e.TrackedRuneBankObjectId == slot.ObjectId && !ConfirmedEffectDead(e.Handle)))
                continue;
            var asset = slot.Asset;
            slot.Asset = 0;
            ReleaseAssetSafely(asset, allowBlocking, $"Skill VFX bank {slot.Code}");
        }
    }

    private SkillVfxBankSlot? FindSkillVfxBank(uint objectId)
    {
        for (int b = 0; b < _skillVfxBanks.Length; b++)
            if (_skillVfxBanks[b].ObjectId == objectId)
                return _skillVfxBanks[b];
        return null;
    }

    internal static bool TryMapRuneSkillVfx(MarkerKind spell, out uint bankObjectId, out int effectId, out double lifetimeSeconds)
    {
        switch (spell)
        {
            case MarkerKind.RuneExplosiveCounter:
                bankObjectId = RuneIoObjectId; effectId = 5023; lifetimeSeconds = 6.2; return true; // Io Fire Explosion
            case MarkerKind.RuneCrimsonRetribution:
                bankObjectId = RuneIdObjectId; effectId = 5540; lifetimeSeconds = 2.6; return true; // Id Umbral Counter Burst Lv2
            case MarkerKind.RuneTempestSurge:
                bankObjectId = RuneFurycaneObjectId; effectId = 5801; lifetimeSeconds = 3.1; return true; // Furycane Sustained Cyclone (2.67s)
            case MarkerKind.RuneAegisPulse:
                bankObjectId = RuneLancelotObjectId; effectId = 5341; lifetimeSeconds = 2.6; return true; // Lancelot Vogen Ice Burst
            case MarkerKind.RuneSiphoningFang:
                bankObjectId = RuneFedielObjectId; effectId = 11; lifetimeSeconds = 3.2; return true; // Fediel Malice Finish (1.05s)
            case MarkerKind.RuneChainLightning:
                bankObjectId = RuneIoObjectId; effectId = 5010; lifetimeSeconds = 4.0; return true; // Io Lightning Bolt (1.0s)
            case MarkerKind.RuneExecutionersMark:
                bankObjectId = RuneFedielObjectId; effectId = 221; lifetimeSeconds = 2.4; return true; // Fediel Finish Ball Fin
            case MarkerKind.RunePrimalEcho:
                bankObjectId = RuneSandalphonObjectId; effectId = 5502; lifetimeSeconds = 4.2; return true; // Sandalphon Explosion (51 recs)
            case MarkerKind.RuneBerserkersHeart:
                bankObjectId = RuneIdObjectId; effectId = 5555; lifetimeSeconds = 2.6; return true; // Id Godmight Counter Burst Lv3 Super
            case MarkerKind.RuneGlacialNova:
                bankObjectId = RuneLancelotObjectId; effectId = 5342; lifetimeSeconds = 2.6; return true; // Lancelot Vogen Ice Nova
            case MarkerKind.RuneReapersHarvest:
                bankObjectId = RuneFedielObjectId; effectId = 5441; lifetimeSeconds = 4.0; return true; // Fediel Ability 05 Cursed Eruption
            case MarkerKind.RuneAstralOverdrive:
                bankObjectId = RuneIoObjectId; effectId = 512; lifetimeSeconds = 3.4; return true; // Io Stargaze III (1.15s)
            case MarkerKind.RuneAdamantBulwark:
                bankObjectId = RuneGranObjectId; effectId = 5200; lifetimeSeconds = 2.4; return true; // Gran Phalanx Barrier Shield
            default:
                bankObjectId = 0; effectId = -1; lifetimeSeconds = 0.0; return false;
        }
    }

    internal static bool TryMapMasterySkillVfx(MarkerKind spell, out uint bankObjectId, out int effectId, out double lifetimeSeconds)
    {
        if (MasteryPresentation.TryGet(spell, out var authored))
        {
            (bankObjectId, effectId, lifetimeSeconds) = (authored.BankId, authored.EffectId, authored.Lifetime);
            return true;
        }

        switch (spell)
        {
            case MarkerKind.MasterySakuraFlash:
                bankObjectId = MasteryNarmayaObjectId; effectId = 5200; lifetimeSeconds = 3.8; return true;          // Narmaya Butterfly Burst (3.33s)
            case MarkerKind.MasteryCrescentRend:
                bankObjectId = MasteryNarmayaObjectId; effectId = 5300; lifetimeSeconds = 3.1; return true;          // Narmaya Setsuna Slash (2.67s)
            case MarkerKind.MasteryAlchemyCollapse:
                bankObjectId = MasteryCagliostroObjectId; effectId = 5400; lifetimeSeconds = 2.5; return true;       // Cagliostro Collapse (2.00s)
            case MarkerKind.MasteryOuroborosSigil:
                bankObjectId = MasteryCagliostroObjectId; effectId = 5100; lifetimeSeconds = 2.5; return true;       // Cagliostro Alchemy Circle (2.00s)
            case MarkerKind.MasterySpiritTempest:
                bankObjectId = MasterySeofonObjectId; effectId = 5800; lifetimeSeconds = 2.2; return true;           // Seofon Avatar Sword Storm (1.67s)
            case MarkerKind.MasteryAstralEdge:
                bankObjectId = MasterySeofonObjectId; effectId = 6200; lifetimeSeconds = 3.0; return true;           // Seofon Tempest Blade Ring (2.50s)
            case MarkerKind.MasteryCrimsonFlare:
                bankObjectId = MasteryZetaObjectId; effectId = 5300; lifetimeSeconds = 2.3; return true;             // Zeta Arvess Spear Blast (1.72s)
            case MarkerKind.MasteryInfernoLances:
                bankObjectId = MasteryZetaObjectId; effectId = 5400; lifetimeSeconds = 2.0; return true;             // Zeta Blazing Lance Barrage (1.50s)
            case MarkerKind.MasteryParadiseJudgment:
                bankObjectId = MasteryLuciliusObjectId; effectId = 5000; lifetimeSeconds = 3.8; return true;         // Lucilius Phosphorus Pillar (3.33s)
            case MarkerKind.MasteryOrbitalVoid:
                bankObjectId = MasteryLuciliusObjectId; effectId = 2400; lifetimeSeconds = 1.8; return true;         // Lucilius Dark Aether Pulse (1.08s)
            case MarkerKind.MasteryPlasmaSurge:
                bankObjectId = MasteryPyetAObjectId; effectId = 5000; lifetimeSeconds = 3.1; return true;            // Pyet-A Electric Plasma Burst (2.67s)
            case MarkerKind.MasteryAetherBarrage:
                bankObjectId = MasteryPyetAObjectId; effectId = 7000; lifetimeSeconds = 2.1; return true;            // Pyet-A Radiant Beam Volley (1.50s)
            case MarkerKind.MasteryChaosLegion:
                bankObjectId = MasteryBeelzebubSummonObjectId; effectId = 2100; lifetimeSeconds = 3.0; return true;  // Beelzebub Summon Cataclysm (2.50s)
            case MarkerKind.MasteryAbyssalKarma:
                bankObjectId = MasteryBeelzebubSummonObjectId; effectId = 2200; lifetimeSeconds = 2.4; return true;  // Beelzebub Summon Void Rend (1.83s)
            case MarkerKind.MasteryGlacialHowl:
                bankObjectId = MasteryManagarmrSummonObjectId; effectId = 110; lifetimeSeconds = 3.1; return true;   // Managarmr Summon Frost Nova (2.67s)
            case MarkerKind.MasteryFrostFang:
                bankObjectId = MasteryManagarmrSummonObjectId; effectId = 112; lifetimeSeconds = 3.0; return true;   // Managarmr Summon Ice Shatter (2.50s)
            case MarkerKind.MasteryGallanzaSpearSurge:
                bankObjectId = MasteryGallanzaObjectId; effectId = 8114; lifetimeSeconds = 2.6; return true;         // Gallanza (em2000) #8114 (0x1fb2) Spearquake Surge (2.00s, 41 recs)
            case MarkerKind.MasteryGallanzaCataclysm:
                bankObjectId = MasteryGallanzaObjectId; effectId = 8116; lifetimeSeconds = 6.2; return true;         // Gallanza (em2000) #8116 (0x1fb4) Cataclysm Explosion (5.83s, 80 recs)
            case MarkerKind.MasteryGallanzaSpinTremor:
                bankObjectId = MasteryGallanzaPlObjectId; effectId = 1100; lifetimeSeconds = 4.6; return true;       // Gallanza (pl2400) #1100 (0x44c) Cyclone Spin Tremor (4.17s, 37 recs)
            case MarkerKind.MasteryCoreShockBlast:
                bankObjectId = 0x7c0000u; effectId = 52; lifetimeSeconds = 2.5; return true;                         // Common/Core #52 (0x34) Shock Impact Blast (2.00s via core/0051)
            case MarkerKind.MasteryEustaceThunderBurst:
                bankObjectId = MasteryEustaceObjectId; effectId = 5632; lifetimeSeconds = 1.8; return true;          // Eustace (pl2700) #5632 (0x1600) Thunder Explosion (0.83s, 25 recs)
            case MarkerKind.MasteryEugenDemolition:
                bankObjectId = MasteryEugenObjectId; effectId = 3100; lifetimeSeconds = 3.0; return true;            // Eugen (pl0500) #3100 (0xc1c) Big Bomb Demolition (2.50s, 35 recs)
            case MarkerKind.MasteryEugenCausticHaze:
                bankObjectId = MasteryEugenObjectId; effectId = 5710; lifetimeSeconds = 3.3; return true;            // Eugen (pl0500) #5710 (0x164e) Caustic Haze Cloud (2.83s, 20 recs)
            // 2026-11-28 hero-matched Mastery VFX. Lifetimes are the anchor's life after any charge-up skip.
            case MarkerKind.MasterySiegfriedRockBurst:
                bankObjectId = MasteryGoblinWarriorObjectId; effectId = 18; lifetimeSeconds = 1.6; return true;      // em0005 #18 (0x12) shield-slam rock burst (62f)
            case MarkerKind.MasterySiegfriedWyrmCleave:
                bankObjectId = MasteryIdHumanObjectId; effectId = 2090; lifetimeSeconds = 1.5; return true;          // em2200 #2090 (0x82a) rush-slash wave (looping; projectile life = travel + 0.15s)
            case MarkerKind.MasterySiegfriedEbonQuake:
                bankObjectId = MasteryGoblinWarriorObjectId; effectId = 3002; lifetimeSeconds = 3.0; return true;    // em0005 #3002 (0xbba) overdrive rock burst (160f)
            case MarkerKind.MasteryKatalinaFrostSlash:
                bankObjectId = MasteryManagarmrObjectId; effectId = 2020; lifetimeSeconds = 2.4; return true;        // em7300 #2020 (0x7e4) tail slash (223f, charge-up skipped)
            case MarkerKind.MasteryKatalinaGlacialBurst:
                bankObjectId = MasteryManagarmrObjectId; effectId = 1000; lifetimeSeconds = 3.0; return true;        // em7300 #1000 (0x3e8) ice burst (burst at 60f, charge-up skipped)
            case MarkerKind.MasteryRackamOverpressure:
                bankObjectId = MasteryEugenObjectId; effectId = 1051; lifetimeSeconds = 4.0; return true;            // pl0500 #1051 (0x41b) blast (280f, follows its anchor)
            case MarkerKind.MasteryRackamPiercingRound:
                bankObjectId = MasteryRackamObjectId; effectId = 5510; lifetimeSeconds = 1.5; return true;           // pl0300 #5510 (0x1586) Collateral shell (projectile life = travel + 0.15s)
            case MarkerKind.MasteryRackamPowderkeg:
                bankObjectId = MasteryRackamObjectId; effectId = 5520; lifetimeSeconds = 3.6; return true;           // pl0300 #5520 (0x1590) Collateral explosion (260f)
            case MarkerKind.MasteryIoStarlightPulse:
                bankObjectId = RuneIoObjectId; effectId = 5075; lifetimeSeconds = 1.5; return true;                  // pl0400 #5075 (0x13d3) Flowery Seven impact (50f)
            case MarkerKind.MasteryIoFlameBurst:
                bankObjectId = RuneIoObjectId; effectId = 5023; lifetimeSeconds = 4.0; return true;                  // pl0400 #5023 (0x139f) Explosion fire/ice blast
            case MarkerKind.MasteryIoStormBolt:
                bankObjectId = RuneIoObjectId; effectId = 5010; lifetimeSeconds = 2.6; return true;                  // pl0400 #5010 (0x1392) Lightning strike (wind-up skipped)
            case MarkerKind.MasteryIoPrismaticVortex:
                bankObjectId = RuneIoObjectId; effectId = 5040; lifetimeSeconds = 3.2; return true;                  // pl0400 #5040 (0x13b0) Gravity orb (DoT zone)
            case MarkerKind.MasteryIoCelestialNova:
                bankObjectId = RuneIoObjectId; effectId = 5076; lifetimeSeconds = 2.2; return true;                  // pl0400 #5076 (0x13d4) Flowery Seven empowered impact (90f)
            case MarkerKind.MasteryRosettaBriar:
                bankObjectId = MasteryIdHumanObjectId; effectId = 5030; lifetimeSeconds = 2.2; return true;
            case MarkerKind.MasteryRosettaLash:
                bankObjectId = MasteryRosettaObjectId; effectId = 9323; lifetimeSeconds = 1.8; return true;
            case MarkerKind.MasteryCharlottaBeam:
                bankObjectId = MasteryRadisObjectId; effectId = 9110; lifetimeSeconds = 1.9; return true;
            case MarkerKind.MasteryCharlottaPulse:
                bankObjectId = MasteryRadisObjectId; effectId = 2230; lifetimeSeconds = 3.7; return true;
            case MarkerKind.MasteryGhandagozaShockwave:
                bankObjectId = MasteryAncientDragonObjectId; effectId = 18; lifetimeSeconds = 4.7; return true;
            case MarkerKind.MasteryGhandagozaFlamePalm:
                bankObjectId = MasteryGhandagozaObjectId; effectId = 5003; lifetimeSeconds = 3.3; return true;
            case MarkerKind.MasteryNarmayaCrescent:
                bankObjectId = MasteryNarmayaObjectId; effectId = 9051; lifetimeSeconds = 1.5; return true;
            case MarkerKind.MasteryLancelotIceBurst:
                bankObjectId = MasteryManagarmrObjectId; effectId = 9100; lifetimeSeconds = 4.5; return true;
            case MarkerKind.MasteryVaneEruption:
                bankObjectId = MasteryGallanzaObjectId; effectId = 9207; lifetimeSeconds = 2.4; return true;
            case MarkerKind.MasteryVaneCounter:
                bankObjectId = MasteryQuakadileObjectId; effectId = 2094; lifetimeSeconds = 1.5; return true;
            case MarkerKind.MasteryPercivalWave:
                bankObjectId = MasteryVulkanBollaObjectId; effectId = 56; lifetimeSeconds = 2.6; return true;
            case MarkerKind.MasteryPercivalVortex:
                bankObjectId = MasteryVrazarekObjectId; effectId = 2019; lifetimeSeconds = 2.6; return true;
            default:
                bankObjectId = 0; effectId = -1; lifetimeSeconds = 0.0; return false;
        }
    }

    /// <summary>How a Mastery effect is spawned when its timeline or attachment is not a plain burst.</summary>
    /// <param name="FollowAnchor">Mode B: the Ete00c anchor sits at the site and the effect follows it (projectiles, node-only effects).</param>
    /// <param name="SkipFrames">Authored 60 fps frames fast-forwarded at spawn (charge-up / wind-up the Mastery should not show).</param>
    internal readonly record struct MasteryVfxProfile(bool FollowAnchor, int SkipFrames);

    // Default charge-up skips, from each effect's own timeline (EMIF+0x08 start frames) and its owner's sound track:
    //  em7300 #2020: em7300_11d0 spawns it at 0.50s, plays em7300_atk_s_tail_glow at 0.83s and the slash at 1.10s/1.30s -> slash from ~36f.
    //  em7300 #1000: the only late records (the burst) start at 60f.
    //  pl0400 #5010: the strike records start at 60/61f (Io's lightning FSM deals damage after 1.0s).
    internal const int KatalinaFrostSlashSkipFrames = 34;
    internal const int KatalinaGlacialBurstSkipFrames = 58;
    internal const int IoStormBoltSkipFrames = 56;
    // em7700 #2100: sword-slash wave r[24] starts at frame 70 -> skip 68f straight into the slashes.
    internal const int LuciliusSwordRainSkipFrames = 68;
    // em8401 #40 -> #9040: keep all 65 records (preserves PART+0x14 parent links) and fast-forward 38f past wind-up into the frame 40..50 explosion.
    internal const int IoLogosEchoSkipFrames = 38;
    internal const float ChargeSkipPlaybackRate = 12f;

    private static volatile IReadOnlyDictionary<string, int> _vfxSkipOverrides = new Dictionary<string, int>();

    /// <summary>Optional survivors.config.json <c>MasteryVfxSkipFrames</c> overrides, keyed "bank/effect" (for example "em7300/2020").</summary>
    internal static void SetVfxSkipOverrides(IReadOnlyDictionary<string, int> overrides) =>
        _vfxSkipOverrides = new Dictionary<string, int>(overrides, StringComparer.OrdinalIgnoreCase);

    private static int SkipFramesFor(string key, int fallback) =>
        _vfxSkipOverrides.TryGetValue(key, out int frames) ? Math.Clamp(frames, 0, 240) : fallback;

    internal static MasteryVfxProfile MasteryVfxSpawnProfile(MarkerKind spell) => spell switch
    {
        MarkerKind.MasteryRosettaLash or MarkerKind.MasteryCharlottaBeam or MarkerKind.MasteryCharlottaPulse or
        MarkerKind.MasteryLancelotIceBurst or MarkerKind.MasteryVaneCounter => new(true, 0),
        MarkerKind.MasteryKatalinaFrostSlash => new(false, SkipFramesFor("em7300/2020", KatalinaFrostSlashSkipFrames)),
        MarkerKind.MasteryKatalinaGlacialBurst => new(false, SkipFramesFor("em7300/1000", KatalinaGlacialBurstSkipFrames)),
        MarkerKind.MasteryIoStormBolt => new(false, SkipFramesFor("pl0400/5010", IoStormBoltSkipFrames)),
        MarkerKind.MasteryIoLogosEcho => new(false, SkipFramesFor("em8401/9040", IoLogosEchoSkipFrames)),
        MarkerKind.MasteryMaglielleRain => new(false, SkipFramesFor("em7700/9100", LuciliusSwordRainSkipFrames)),
        MarkerKind.MasteryRackamOverpressure => new(true, 0),
        MarkerKind.MasterySiegfriedWyrmCleave or MarkerKind.MasteryRackamPiercingRound => new(true, 0),
        _ when MasteryPresentation.TryGet(spell, out var authored) => new(authored.FollowAnchor, 0),
        _ => default
    };

    /// <summary>
    /// Effects that follow their Ete00c node instead of the spawn matrix. Placed in Mode A (node at the map origin) they render at
    /// the origin; the user saw pl0500 #1051 do exactly that in the F6 picker. Mode B puts the node at the site.
    /// </summary>
    internal static bool IsFollowAnchorEffect(uint bankObjectId, int effectId) =>
        (bankObjectId == GatekeeperObjectId && effectId is 29 or 30) ||
        bankObjectId == MasteryEugenObjectId && effectId == 1051;

    private void ReleaseLapideAssetWhenIdle(bool allowBlocking = false)
    {
        // Unknown entity-table state is not proof that a bank consumer has died.
        if (_activeEffects.Any(e => e.UsesLapideBank && !ConfirmedEffectDead(e.Handle))) return;
        var asset = _lapideAsset;
        _lapideAsset = 0;
        ReleaseAssetSafely(asset, allowBlocking, "Lapide asset");
    }

    private void ReleasePhantomAssetWhenIdle(bool allowBlocking = false)
    {
        if (_activeEffects.Any(e => e.UsesPhantomBank && !ConfirmedEffectDead(e.Handle))) return;
        var asset = _phantomAsset;
        _phantomAsset = 0;
        ReleaseAssetSafely(asset, allowBlocking, "Phantom Flurry (so4a00) asset");
    }

    private void ReleaseWorldAssetWhenIdle(bool allowBlocking = false)
    {
        if (_activeEffects.Any(e => e.UsesWorldBank && !ConfirmedEffectDead(e.Handle))) return;
        var asset = _worldAsset;
        _worldAsset = 0;
        ReleaseAssetSafely(asset, allowBlocking, "World Sphere (em8300) asset");
    }

    private bool IsAssetReady(nint asset) =>
        asset != 0 && TryAssetSlots(asset, out var ready, out _) && ((delegate* unmanaged<nint, byte>)ready)(asset) != 0;

    private void TryCreateSpellEffect(PendingEffect effect, ref nint owned)
    {
        if (!_symbols.SpellEffectsVerified || _symbols.ResolveEstBank == 0 || _symbols.SpawnEstVfx == 0 || !CanCreateObject()) return;
        try
        {
            bool isCustom = effect.CustomBankObjectId != 0 && effect.CustomEffectId >= 0;
            bool gatekeeper = !isCustom && effect.Spell == MarkerKind.GatekeeperSpin;
            bool lapide = !isCustom && effect.Spell == MarkerKind.Lapide;
            bool phantom = !isCustom && effect.Spell == MarkerKind.PhantomFlurry;
            bool phantomEvolved = phantom && effect.Level >= 3;
            bool worldSphere = !isCustom && effect.Spell == MarkerKind.WorldSphere;
            bool worldEvolved = worldSphere && effect.Level >= 3;
            bool eventHorizon = !isCustom && effect.Spell == MarkerKind.EventHorizon;
            bool prismFracture = !isCustom && effect.Spell == MarkerKind.PrismFracture;
            bool stormcaller = !isCustom && effect.Spell == MarkerKind.Stormcaller;
            bool resonanceRing = !isCustom && effect.Spell == MarkerKind.ResonanceRing;
            bool protoBahamut = !isCustom && effect.Spell is MarkerKind.ProtoBahamut or MarkerKind.ProtoBahamutEvo;
            if (!isCustom && effect.Spell == MarkerKind.ProtoBahamutEvo)
            {
                // Request Io's explosion bank via the serialized demand queue before Transcendent Blue's burst needs it.
                var echoBank = FindSkillVfxBank(ProtoBahamutExplosionBankObjectId);
                if (echoBank is not null && echoBank.Asset == 0 && !echoBank.LoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(ProtoBahamutExplosionBankObjectId, VfxBankChannel.SkillSlot));
            }
            bool usesLapideBank = lapide;
            bool usesPhantomBank = (isCustom && effect.CustomBankObjectId == PhantomFlurryObjectId);
            bool usesWorldBank = (isCustom && effect.CustomBankObjectId == WorldSphereObjectId);
            uint trackedRuneBankId = 0;
            bool isMasteryVfx = false;
            double runeVfxLifetime = 0.0;

            uint effectBank;
            int effectId;
            string? explicitAudio = effect.CustomAudioEvent;

            if (isCustom)
            {
                effectBank = effect.CustomBankObjectId;
                effectId = effect.CustomEffectId;
                if (usesPhantomBank && (!IsAssetReady(_phantomAsset) || !HasEst(effectBank, effectId)))
                    return;
                if (usesWorldBank && (!IsAssetReady(_worldAsset) || !HasEst(effectBank, effectId)))
                    return;
            }
            else if (lapide)
            {
                effectBank = LapideObjectId;
                effectId = LapideSwordEffect;
                if (_lapideAsset == 0 && !_lapideLoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(LapideObjectId, VfxBankChannel.SpecialLapide));
                if (!IsAssetReady(_lapideAsset) || !HasEst(effectBank, effectId))
                {
                    if (!_lapideMissingLogged) { _lapideMissingLogged = true; _log("em8000 native sword bank not ready; skipping substitute burst"); }
                    return;
                }
            }
            else if (phantom)
            {
                if (_phantomAsset == 0 && !_phantomLoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(PhantomFlurryObjectId, VfxBankChannel.SpecialPhantom));
                int startEst = phantomEvolved ? PhantomTornadoStartEffect : PhantomGustStartEffect;
                if (IsAssetReady(_phantomAsset) && HasEst(PhantomFlurryObjectId, startEst))
                {
                    effectBank = PhantomFlurryObjectId;
                    effectId = startEst;
                    usesPhantomBank = true;
                    explicitAudio = effect.PlaySound
                        ? (phantomEvolved ? "core_chainburst_wind_lv2" : "core_chainburst_wind_lv1")
                        : null;
                }
                else
                {
                    if (!_phantomMissingLogged) { _phantomMissingLogged = true; _log("so4a00 Furycane Nihilla bank not ready; using wind burst fallback until loaded"); }
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (worldSphere)
            {
                if (_worldAsset == 0 && !_worldLoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(WorldSphereObjectId, VfxBankChannel.SpecialWorld));
                int startEst = worldEvolved ? WorldBubbleEvoStartEffect : WorldBubbleBaseStartEffect;
                if (IsAssetReady(_worldAsset) && HasEst(WorldSphereObjectId, startEst))
                {
                    effectBank = WorldSphereObjectId;
                    effectId = startEst;
                    usesWorldBank = true;
                    explicitAudio = effect.PlaySound
                        ? (worldEvolved ? "core_chainburst_water_lv2" : "core_chainburst_water_lv1")
                        : null;
                }
                else
                {
                    if (!_worldMissingLogged) { _worldMissingLogged = true; _log("em8300 The World bank not ready; using water burst fallback until loaded"); }
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (eventHorizon)
            {
                if (_worldAsset == 0 && !_worldLoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(WorldSphereObjectId, VfxBankChannel.SpecialWorld));
                if (IsAssetReady(_worldAsset) && HasEst(WorldSphereObjectId, EventHorizonStartEffect))
                {
                    effectBank = WorldSphereObjectId;
                    effectId = EventHorizonStartEffect;
                    usesWorldBank = true;
                    runeVfxLifetime = effect.Level >= 3 ? 2.4 : 2.1;
                    explicitAudio = effect.PlaySound
                        ? (effect.Level >= 3 ? "core_chainburst_dark_lv2" : "core_chainburst_dark_lv1")
                        : null;
                }
                else
                {
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (prismFracture)
            {
                if (_worldAsset == 0 && !_worldLoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(WorldSphereObjectId, VfxBankChannel.SpecialWorld));
                int shardEst = effect.Level >= 3 ? PrismShardsEvoEffect : PrismShardsBaseEffect;
                if (IsAssetReady(_worldAsset) && HasEst(WorldSphereObjectId, shardEst))
                {
                    effectBank = WorldSphereObjectId;
                    effectId = shardEst;
                    usesWorldBank = true;
                    runeVfxLifetime = 2.4;
                    explicitAudio = effect.PlaySound
                        ? (effect.Level >= 3 ? "core_chainburst_light_lv2" : "core_chainburst_light_lv1")
                        : null;
                }
                else
                {
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (stormcaller)
            {
                if (_worldAsset == 0 && !_worldLoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(WorldSphereObjectId, VfxBankChannel.SpecialWorld));
                int boltEst = effect.Level >= 3 ? StormBoltEvoEffect : effect.Level >= 2 ? StormBoltMedEffect : StormBoltSmallEffect;
                if (IsAssetReady(_worldAsset) && HasEst(WorldSphereObjectId, boltEst))
                {
                    effectBank = WorldSphereObjectId;
                    effectId = boltEst;
                    usesWorldBank = true;
                    runeVfxLifetime = effect.Level >= 3 ? 3.2 : 1.8;
                    explicitAudio = effect.PlaySound
                        ? (effect.Level >= 3 ? "core_chainburst_light_lv3" : effect.Level >= 2 ? "core_chainburst_light_lv2" : "core_chainburst_light_lv1")
                        : null;
                }
                else
                {
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (resonanceRing)
            {
                int ringEst = effect.Level >= 3 ? ResonanceRingEvoEffect : ResonanceRingBaseEffect;
                var bankSlot = FindSkillVfxBank(MasteryPyetAObjectId);
                if (bankSlot is not null && bankSlot.Asset == 0 && !bankSlot.LoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(MasteryPyetAObjectId, VfxBankChannel.SkillSlot));
                if (bankSlot is not null && IsAssetReady(bankSlot.Asset) && HasEst(MasteryPyetAObjectId, ringEst))
                {
                    effectBank = MasteryPyetAObjectId;
                    effectId = ringEst;
                    trackedRuneBankId = MasteryPyetAObjectId;
                    runeVfxLifetime = effect.Level >= 3 ? 1.8 : 2.5;
                    explicitAudio = effect.PlaySound
                        ? (effect.Level >= 3 ? "core_chainburst_light_lv3" : "core_chainburst_light_lv2")
                        : null;
                }
                else
                {
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (protoBahamut)
            {
                bool evo = effect.Spell == MarkerKind.ProtoBahamutEvo;
                uint pbBank = evo ? 0x10d0400u : 0x10d0300u;
                var bankSlot = FindSkillVfxBank(pbBank);
                if (bankSlot is not null && bankSlot.Asset == 0 && !bankSlot.LoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(pbBank, VfxBankChannel.SkillSlot));
                if (bankSlot is not null && IsAssetReady(bankSlot.Asset) && HasEst(pbBank, 9200))
                {
                    effectBank = pbBank;
                    effectId = 9200;
                    trackedRuneBankId = pbBank;
                    runeVfxLifetime = evo ? 5.0 : 4.8;
                }
                else
                {
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (gatekeeper)
            {
                effectBank = GatekeeperObjectId;
                effectId = effect.Level == 2 ? 30 : 29;
                var bankSlot = FindSkillVfxBank(effectBank)!;
                if (bankSlot.Asset == 0 && !bankSlot.LoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(effectBank, VfxBankChannel.SkillSlot));
                if (!IsAssetReady(bankSlot.Asset) || !HasEst(effectBank, effectId)) return;
                trackedRuneBankId = effectBank;
                runeVfxLifetime = 1.25;
                explicitAudio = effect.Level == 2 ? "so1200_atk_swing_l" : "so1200_atk_swing_m";
            }
            else if (TryMapRuneSkillVfx(effect.Spell, out uint runeBankObjId, out int runeEstId, out double runeLife))
            {
                var bankSlot = FindSkillVfxBank(runeBankObjId);
                if (bankSlot is not null && bankSlot.Asset == 0 && !bankSlot.LoadAttempted)
                    _vfxBankQueue.Enqueue(new VfxBankRequest(runeBankObjId, VfxBankChannel.SkillSlot));
                if (bankSlot is not null && IsAssetReady(bankSlot.Asset) && HasEst(runeBankObjId, runeEstId))
                {
                    effectBank = runeBankObjId;
                    effectId = runeEstId;
                    trackedRuneBankId = runeBankObjId;
                    runeVfxLifetime = runeLife;
                }
                else
                {
                    if (bankSlot is not null && !bankSlot.MissingLogged)
                    {
                        bankSlot.MissingLogged = true;
                        _log($"Rune VFX bank {bankSlot.Code} (0x{runeBankObjId:x}) not ready yet; using elemental fallback until loaded");
                    }
                    effectBank = 0x7c0000u;
                    effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                }
            }
            else if (TryMapMasterySkillVfx(effect.Spell, out uint masteryBankObjId, out int masteryEstId, out double masteryLife))
            {
                if (masteryBankObjId == 0x7c0000u)
                {
                    if (HasEst(0x7c0000u, masteryEstId))
                    {
                        effectBank = 0x7c0000u;
                        effectId = masteryEstId;
                        isMasteryVfx = true;
                        runeVfxLifetime = masteryLife;
                    }
                    else
                    {
                        effectBank = 0x7c0000u;
                        effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                    }
                }
                else if (masteryBankObjId == LapideObjectId)
                {
                    if (_lapideAsset == 0 && !_lapideLoadAttempted)
                        _vfxBankQueue.Enqueue(new VfxBankRequest(LapideObjectId, VfxBankChannel.SpecialLapide));
                    if (IsAssetReady(_lapideAsset) && HasEst(LapideObjectId, masteryEstId))
                    {
                        effectBank = LapideObjectId;
                        effectId = masteryEstId;
                        usesLapideBank = true;
                        isMasteryVfx = true;
                        runeVfxLifetime = masteryLife;
                    }
                    else
                    {
                        effectBank = 0x7c0000u;
                        effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                    }
                }
                else if (masteryBankObjId == WorldSphereObjectId)
                {
                    if (_worldAsset == 0 && !_worldLoadAttempted)
                        _vfxBankQueue.Enqueue(new VfxBankRequest(WorldSphereObjectId, VfxBankChannel.SpecialWorld));
                    if (IsAssetReady(_worldAsset) && HasEst(WorldSphereObjectId, masteryEstId))
                    {
                        effectBank = WorldSphereObjectId;
                        effectId = masteryEstId;
                        usesWorldBank = true;
                        isMasteryVfx = true;
                        runeVfxLifetime = masteryLife;
                    }
                    else
                    {
                        effectBank = 0x7c0000u;
                        effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                    }
                }
                else
                {
                    var bankSlot = FindSkillVfxBank(masteryBankObjId);
                    if (bankSlot is not null && bankSlot.Asset == 0 && !bankSlot.LoadAttempted)
                        _vfxBankQueue.Enqueue(new VfxBankRequest(masteryBankObjId, VfxBankChannel.SkillSlot));
                    if (bankSlot is not null && IsAssetReady(bankSlot.Asset) && HasEst(masteryBankObjId, masteryEstId))
                    {
                        effectBank = masteryBankObjId;
                        effectId = masteryEstId;
                        trackedRuneBankId = masteryBankObjId;
                        isMasteryVfx = true;
                        runeVfxLifetime = masteryLife;
                    }
                    else
                    {
                        if (bankSlot is not null && !bankSlot.MissingLogged)
                        {
                            bankSlot.MissingLogged = true;
                            _log($"Mastery VFX bank {bankSlot.Code} (0x{masteryBankObjId:x}) not ready yet; using elemental fallback until loaded");
                        }
                        effectBank = 0x7c0000u;
                        effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
                    }
                }
            }
            else
            {
                effectBank = 0x7c0000u;
                effectId = MapSpellVisual(effect.Spell).BaseBurstId + Math.Clamp(effect.Level, 1, 3) - 1;
            }

            // Mode B (attachToAnchor=true) for Mastery projectiles (em2200 #2090, pl0300 #5510:
            // the effects Id's and Rackam's shots carry) and for node-only effects (pl0500 #1051).
            // Mode A (attachToAnchor=false) for all static/burst/mixed-jointId VFX (Attack Spells including WorldSphere, Runes, Masteries):
            // places Ete00c at pure-identity world origin (0,0,0) with param+0x98=1, param+0xa0=node, mat[12..14]=worldPos
            // so AttachTarget_IsValid (0x1432fd030) ALWAYS returns 1 AND both jointId==-2 and jointId>=-1 render at 1*worldPos!
            var masteryProfile = isMasteryVfx ? MasteryVfxSpawnProfile(effect.Spell) : default;
            bool projectile = isMasteryVfx && masteryProfile.FollowAnchor && effect.Velocity != Vector3.Zero && effect.TravelSeconds > 0f;
            if (projectile)
                runeVfxLifetime = effect.TravelSeconds + 0.15;
            bool attachToAnchor = gatekeeper || resonanceRing || (isMasteryVfx && masteryProfile.FollowAnchor);
            var (anchorPos, _, _, _) = ResolveEstSpawnTransform(attachToAnchor, effect.Position);

            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            (transform[16], transform[17], transform[18], transform[19]) = (anchorPos.X, anchorPos.Y, anchorPos.Z, 1f);
            transform[23] = 1f;
            transform[24] = transform[25] = transform[26] = transform[27] = 1f;
            *(ushort*)(desc + 0x78) = ushort.MaxValue;
            *(int*)(desc + 0x8c) = -1;
            *(int*)(desc + 0x90) = -1;
            *(long*)(desc + 0x98) = -1;
            *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
            *(ulong*)(desc + 0xa8) = 0xffffffff;
            *(long*)(desc + 0xb8) = -2;

            nint* name = stackalloc nint[2] { _symbols.ChainBurstName, 0xa };
            nint eteObj;
            fixed (nint* transfer = &owned)
                eteObj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, transfer, desc);
            if (eteObj == 0) return;

            if (!ReadMemory(eteObj + ObjectHandle, out EntityHandle handle) || handle.Object != eteObj || !Live(handle) ||
                !ReadMemory(eteObj + ObjectBehavior, out nint eteBh) ||
                !ReadMemory(eteBh, out nint vtable) || vtable != _symbols.Ete00cVtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(eteObj);
                return;
            }

            // Spawn a visual-only EST attached to the Ete00c anchor; the scheduler owns damage.
            // Keep Ete00c's delay countdown (+0x6dc/+0x6e0) above our lifetime so Ete00c::Update turns model
            // visibility on (0x1422c903d) and returns cleanly without running hitboxes, vibration, or early self-destruct.
            if (ReadMemory(eteBh + 0x6dc, out float _) && ReadMemory(eteBh + 0x6e0, out float _))
            {
                *(float*)(eteBh + 0x6dc) = 10f;
                *(float*)(eteBh + 0x6e0) = 10f;
            }
            var now = Stopwatch.GetTimestamp();
            var lifetime = effect.CustomLifetimeSeconds > 0.0
                ? effect.CustomLifetimeSeconds
                : (runeVfxLifetime > 0.0
                    ? runeVfxLifetime
                    : (worldEvolved ? 8.5 : worldSphere ? 7.0 : phantomEvolved ? 6.5 : phantom ? 5.0 : lapide || effect.PlaySound ? EffectLifetimeSeconds : 4.0));
            var retireAt = now + (long)(lifetime * Stopwatch.Frequency);
            // Register ownership before any native EST call.
            var active = new ActiveEffect(ActiveOwnerContext, handle, retireAt)
            {
                UsesLapideBank = usesLapideBank,
                UsesPhantomBank = usesPhantomBank,
                UsesWorldBank = usesWorldBank,
                TrackedRuneBankObjectId = trackedRuneBankId,
                Position = effect.Position
            };
            _activeEffects.Add(active);
            float visualScale = effect.Spell switch
            {
                MarkerKind.GatekeeperSpin => effect.Radius / SpellScheduler.GatekeeperBaseRadius,
                MarkerKind.MasteryVaneEruption when isMasteryVfx => effect.Radius / 6.5f,
                _ => 1f
            };
            float playbackRate = isMasteryVfx && MasteryPresentation.TryGet(effect.Spell, out var authored)
                ? authored.PlaybackRate : 1f;
            bool anchorRotated = attachToAnchor && MathF.Abs(effect.YawRadians) > 0.0001f && float.IsFinite(effect.YawRadians);
            if (anchorRotated)
            {
                TrySetModelRot(eteBh, new Vector3(0f, effect.YawRadians, 0f));
                TryUpdateModelMatrix(eteBh);
            }
            bool spawned = SpawnSpellEstVfx(eteBh, effectBank, effectId, effect.Position, attachToAnchor,
                anchorRotated ? 0f : effect.YawRadians, visualScale, playbackRate);
            if (spawned)
                effect.Ticket.State = SpellVisualState.Started;
            else
                active.RetireAt = now;
            if (spawned && projectile)
            {
                active.Velocity = effect.Velocity;
                active.TravelRemaining = effect.TravelSeconds;
            }
            if (spawned && masteryProfile.SkipFrames > 0)
                BeginChargeSkip(active, eteBh, effectBank, effectId, masteryProfile.SkipFrames);
            if ((gatekeeper || resonanceRing) && spawned)
            {
                active.FollowPlayer = true;
                if (gatekeeper) EnsureGatekeeperSoundBank();
            }
            else if (eventHorizon && usesWorldBank && spawned)
            {
                active.LandingTicket = effect.Ticket;
                active.FollowUpSpell = MarkerKind.EventHorizon;
                active.FollowUpBankObjectId = WorldSphereObjectId;
                active.FollowUpEffectId = EventHorizonEndEffect;
                active.FollowUpAudioEvent = effect.PlaySound
                    ? (effect.Level >= 3 ? "core_chainburst_dark_lv3" : "core_chainburst_dark_lv2")
                    : null;
                active.RetireOnFollowUp = true;
            }
            else if (prismFracture && usesWorldBank && spawned)
            {
                active.LandingTicket = effect.Ticket;
                active.FollowUpSpell = MarkerKind.PrismFracture;
                active.FollowUpBankObjectId = WorldSphereObjectId;
                active.FollowUpEffectId = PrismGroundShatterEffect;
                active.FollowUpAudioEvent = effect.PlaySound
                    ? (effect.Level >= 3 ? "core_chainburst_light_lv3" : "core_chainburst_light_lv2")
                    : null;
                active.RetireOnFollowUp = false;
            }
            else if (lapide && spawned)
            {
                active.LandingTicket = effect.Ticket;
                active.FollowUpSpell = MarkerKind.Lapide;
                active.FollowUpBankObjectId = LapideObjectId;
                active.FollowUpEffectId = LapideLandingEffect;
                if (!_lapideSpawnLogged) { _lapideSpawnLogged = true; _log("Lapide: spawned native em8000 effect 5500 (origin-anchored)"); }
            }
            else if (lapide && !_lapideMissingLogged) { _lapideMissingLogged = true; _log("Lapide native EST spawn declined"); }
            else if (phantom && usesPhantomBank && spawned)
            {
                active.LandingTicket = effect.Ticket;
                active.FollowUpSpell = MarkerKind.PhantomFlurry;
                active.FollowUpBankObjectId = PhantomFlurryObjectId;
                active.FollowUpEffectId = phantomEvolved ? PhantomTornadoEndEffect : PhantomGustEndEffect;
                active.FollowUpAudioEvent = effect.PlaySound
                    ? (phantomEvolved ? "core_chainburst_wind_lv3" : "core_chainburst_wind_lv2")
                    : null;
                active.RetireOnFollowUp = true;
                if (!_phantomSpawnLogged)
                {
                    _phantomSpawnLogged = true;
                    _log($"Phantom Flurry: spawned native so4a00 (Furycane Nihilla) effect #{effectId} (0x{effectId:x})");
                }
            }
            else if (worldSphere && usesWorldBank && spawned)
            {
                active.LandingTicket = effect.Ticket;
                active.FollowUpSpell = MarkerKind.WorldSphere;
                active.FollowUpBankObjectId = WorldSphereObjectId;
                active.FollowUpEffectId = worldEvolved ? WorldBubbleEvoEndEffect : WorldBubbleBaseEndEffect;
                active.FollowUpAudioEvent = effect.PlaySound
                    ? (worldEvolved ? "core_chainburst_water_lv3" : "core_chainburst_water_lv2")
                    : null;
                active.RetireOnFollowUp = true;
                if (!_worldSpawnLogged)
                {
                    _worldSpawnLogged = true;
                    _log($"World Sphere: spawned native em8300 (The World) bubble effect #{effectId} (0x{effectId:x})");
                }
            }
            else if (isCustom && usesPhantomBank && spawned && !_phantomEndingLogged)
            {
                _phantomEndingLogged = true;
                _log($"Phantom Flurry: spawned native so4a00 ending effect #{effectId} (0x{effectId:x})");
            }
            else if (isCustom && usesWorldBank && spawned && !_worldEndingLogged)
            {
                _worldEndingLogged = true;
                _log($"World Sphere: spawned native em8300 bubble ending effect #{effectId} (0x{effectId:x})");
            }
            else if (trackedRuneBankId != 0 && isMasteryVfx && spawned && !_masterySkillVfxLogged)
            {
                _masterySkillVfxLogged = true;
                _log($"Mastery skill VFX: spawned native bank 0x{trackedRuneBankId:x} EST #{effectId} (0x{effectId:x}) for {effect.Spell}");
            }
            else if (trackedRuneBankId != 0 && !isMasteryVfx && spawned && !_runeSkillVfxLogged)
            {
                _runeSkillVfxLogged = true;
                _log($"Rune skill VFX: spawned native bank 0x{trackedRuneBankId:x} EST #{effectId} (0x{effectId:x}) for {effect.Spell}");
            }
            else if (!lapide && !usesPhantomBank && !usesWorldBank && trackedRuneBankId == 0 && spawned && !_elemSpawnLogged)
            {
                _elemSpawnLogged = true;
                _log($"spell VFX: spawned native chainburst EST 0x{effectId:x} (origin-anchored)");
            }
            if (spawned && effect.PlaySound)
            {
                // Place 3D audio at exact worldPos (for origin-anchored Ete00c at (0,0,0), pass worldPos as local offset).
                var audioOffset = attachToAnchor ? Vector3.Zero : effect.Position;
                if (!string.IsNullOrEmpty(explicitAudio))
                    PlayNamedAudio(eteBh, explicitAudio, audioOffset);
                else if (!TryPlayMasterySound(active, eteBh, effect.Spell, audioOffset, now))
                    PlaySpellAudio(eteBh, effect.Spell, effect.Level, audioOffset);
            }
        }
        catch (Exception e)
        {
            _log($"spell VFX spawn fault ({e.GetType().Name}: {e.Message})");
        }
    }

    private void PlaySpellAudio(nint behavior, MarkerKind kind, int level, Vector3 audioOffset = default)
    {
        if (MasteryPresentation.TryGet(kind, out var authored))
        {
            PlayNamedAudio(behavior, $"core_chainburst_{authored.Element.ToString().ToLowerInvariant()}_lv{Math.Clamp(level, 1, 3)}", audioOffset);
            return;
        }

        string element = kind switch
        {
            MarkerKind.Lapide => "light", MarkerKind.SwordBarrage => "water",
            MarkerKind.Whirlwind => "wind", MarkerKind.AbyssalChain => "dark",
            MarkerKind.FlamePillar => "fire", MarkerKind.EarthShatter => "earth",
            MarkerKind.Skyfall => "light",
            MarkerKind.PhantomFlurry => "wind",
            MarkerKind.PrimalCall => "dark",
            MarkerKind.WorldSphere => "water",
            MarkerKind.EventHorizon => "dark",
            MarkerKind.PrismFracture or MarkerKind.Stormcaller or MarkerKind.ResonanceRing or MarkerKind.ProtoBahamutEvo => "light",
            MarkerKind.ProtoBahamut => "dark",
            MarkerKind.RuneProc or MarkerKind.RuneExplosiveCounter or MarkerKind.RuneBerserkersHeart or MarkerKind.MasteryCrimsonFlare or MarkerKind.MasteryInfernoLances or MarkerKind.MasteryEugenDemolition or MarkerKind.MasteryRackamSalvoBurst => "fire",
            MarkerKind.RuneAegisPulse or MarkerKind.RuneGlacialNova or MarkerKind.MasteryGlacialHowl or MarkerKind.MasteryFrostFang => "water",
            MarkerKind.RuneTempestSurge or MarkerKind.MasterySakuraFlash or MarkerKind.MasteryCrescentRend or MarkerKind.MasterySpiritTempest or MarkerKind.MasteryAstralEdge => "wind",
            MarkerKind.RuneChainLightning or MarkerKind.RunePrimalEcho or MarkerKind.RuneAstralOverdrive or MarkerKind.MasteryParadiseJudgment or MarkerKind.MasteryPlasmaSurge or MarkerKind.MasteryAetherBarrage or MarkerKind.MasteryCoreShockBlast or MarkerKind.MasteryEustaceThunderBurst => "light",
            MarkerKind.RuneCrimsonRetribution or MarkerKind.RuneSiphoningFang or MarkerKind.RuneExecutionersMark or MarkerKind.RuneReapersHarvest or MarkerKind.MasteryOrbitalVoid or MarkerKind.MasteryChaosLegion or MarkerKind.MasteryAbyssalKarma or MarkerKind.MasteryEugenCausticHaze => "dark",
            MarkerKind.RuneAdamantBulwark or MarkerKind.MasteryAlchemyCollapse or MarkerKind.MasteryOuroborosSigil or MarkerKind.MasteryGallanzaSpearSurge or MarkerKind.MasteryGallanzaCataclysm or MarkerKind.MasteryGallanzaSpinTremor => "earth",
            _ => "light"
        };
        // Hero-matched Mastery sounds: each owner's own event (from its FSM ShotSeAction / seq_edit_se track) plus a resident
        // core chain-burst event, so the cue is heard even when the owner's sound bank is not loaded.
        string[]? named = kind switch
        {
            MarkerKind.MasterySiegfriedRockBurst => ["em0005_atk_shield_slam_l", "core_chainburst_earth_lv2"],
            MarkerKind.MasterySiegfriedEbonQuake => ["em0005_atk_od_shield_break", "core_chainburst_earth_lv3"],
            MarkerKind.MasteryKatalinaFrostSlash => ["em7300_atk_s_slash_cmn_m", "core_chainburst_water_lv1"],
            MarkerKind.MasteryKatalinaGlacialBurst => ["em7300_atk_s_slash_cmn_l", "core_chainburst_water_lv2"],
            MarkerKind.MasteryRackamPowderkeg => ["wp0300_ab_collateral_vanish", "core_chainburst_fire_lv3"],
            MarkerKind.MasteryIoStarlightPulse => ["wp0400_ab_floweryseven_vanish", "core_chainburst_light_lv1"],
            MarkerKind.MasteryIoFlameBurst => ["pl0400_ab_fire_ice_exp", "core_chainburst_fire_lv2"],
            MarkerKind.MasteryIoStormBolt => ["wp0400_ab_lightning_start", "core_chainburst_light_lv1"],
            MarkerKind.MasteryIoCelestialNova => ["wp0400_ab_floweryseven_vanish_upper", "core_chainburst_light_lv3"],
            _ => null
        };
        if (named is not null)
        {
            foreach (var name in named) PlayNamedAudio(behavior, name, audioOffset);
            return;
        }
        if (kind == MarkerKind.MasteryGallanzaSpearSurge)
        {
            PlayNamedAudio(behavior, "em2000_atk_spear_impact", audioOffset);
            PlayNamedAudio(behavior, "core_chainburst_earth_lv2", audioOffset);
            return;
        }
        if (kind == MarkerKind.MasteryGallanzaCataclysm)
        {
            PlayNamedAudio(behavior, "em2000_atk_AI4_spear_stomp_exp", audioOffset);
            PlayNamedAudio(behavior, "core_chainburst_earth_lv3", audioOffset);
            return;
        }
        if (kind == MarkerKind.MasteryGallanzaSpinTremor)
        {
            PlayNamedAudio(behavior, "pl2400_atk_spm_just_ll", audioOffset);
            PlayNamedAudio(behavior, "wp2400_mov_in_ground_hit", audioOffset);
            PlayNamedAudio(behavior, "core_chainburst_earth_lv2", audioOffset);
            return;
        }
        if (kind == MarkerKind.MasteryCoreShockBlast)
        {
            PlayNamedAudio(behavior, "core_chainburst_light_lv2", audioOffset);
            return;
        }
        if (kind == MarkerKind.MasteryEustaceThunderBurst)
        {
            PlayNamedAudio(behavior, "wp2700_ab_7_vanish_l", audioOffset);
            PlayNamedAudio(behavior, "core_chainburst_light_lv2", audioOffset);
            return;
        }
        if (kind == MarkerKind.MasteryEugenDemolition)
        {
            PlayNamedAudio(behavior, "wp0500_atk_sp_bom_vanish_l", audioOffset);
            PlayNamedAudio(behavior, "core_chainburst_fire_lv3", audioOffset);
            return;
        }
        if (kind == MarkerKind.MasteryEugenCausticHaze)
        {
            PlayNamedAudio(behavior, "wp0500_ab_paralysisbom_vanish", audioOffset);
            PlayNamedAudio(behavior, "core_chainburst_dark_lv2", audioOffset);
            return;
        }
        PlayNamedAudio(behavior, $"core_chainburst_{element}_lv{Math.Clamp(level, 1, 3)}", audioOffset);
    }

    private void PlayNamedAudio(nint behavior, string name, Vector3 audioOffset = default)
    {
        // Back off non-essential spell SFX when Wwise SE / 3D emitter pools are heavily loaded so combat SFX never starves.
        if (IsSePoolCongested(0.80f)) return;
        // Original Ete00c audio path, verified by the native chain-burst caller and sibling HeroSba.
        // Its object owns the voice and retires after the visual; no native damage setup.
        if (_symbols.Ete00cPlayVfx == 0 || _symbols.StdStringAssignCstr == 0 ||
            !ReadMemory(behavior + 0x940, out ulong oldCapacity) || oldCapacity < 15 || oldCapacity > 4096 ||
            !ReadMemory(behavior + 0x9a0, out int _)) return;
        var bytes = stackalloc byte[64];
        int len = Encoding.ASCII.GetBytes(name, new Span<byte>(bytes, 63));
        bytes[len] = 0;
        // Native SpecialArtsManager sets the local-source audio controller index to zero.
        *(int*)(behavior + 0x9a0) = 0;
        ((delegate* unmanaged<nint, nint, nint>)_symbols.StdStringAssignCstr)(behavior + 0x928, (nint)bytes);
        if (!ReadMemory(behavior + 0x940, out ulong capacity) || capacity < (ulong)len || capacity > 4096 ||
            !ReadMemory(behavior + 0x938, out ulong length) || length != (ulong)len) return;
        nint cstr = behavior + 0x928;
        if (capacity >= 16 && (!ReadMemory(cstr, out cstr) || (nuint)cstr <= 0x10000)) return;
        byte* raw = stackalloc byte[31];
        var offset = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
        *offset = new Vector4(audioOffset.X, audioOffset.Y, audioOffset.Z, 1f);
        ((delegate* unmanaged<nint, nint, nint, int, int, nint, ulong, ulong, void>)_symbols.Ete00cPlayVfx)(
            behavior + 0x998, cstr, behavior, -1, 0, (nint)offset, 0, 0);
    }

    /// <summary>
    /// PE-verified (Relink 2.0.6 SpawnEstVfx 0x1420c6e90 -> SpawnEstVfx_inner 0x1420c7050 -> AttachTarget_IsValid 0x1432fd030
    /// -> Effect::Init 0x143300e90 -> Emitter_UpdateAttachMat 0x142389050 -> Render 0x14238f146) spawn transform rule:
    /// Passing param+0x98 = 0 leaves attachMode == 3 with null handle/subhandle, causing AttachTarget_IsValid (0x1432fd030)
    /// to return 0 and all 27 emitter/spawner callers (0x1445366ce, 0x14453d143, etc.) to emit zero particles!
    /// Therefore BOTH modes MUST attach to a real live Ete00c node (param+0x98 = 1, param+0xa0 = eteNode):
    /// - Mode A (attachToAnchor == false): static/burst/mixed-jointId VFX (Attack Spells, Runes, Masteries, F6 Inspector).
    ///   Ete00c anchor is placed at pure-identity origin (0,0,0) and mat[12..14] = worldPos:
    ///     * jointId == -2 records read [effect+0x680] (mat) = 1 * worldPos (never (0,0,0));
    ///     * jointId >= -1 records compute boneMat(Identity @ 0,0,0) * mat(worldPos) = 1 * worldPos (never 2 * worldPos);
    ///     * AttachTarget_IsValid returns 1 -> Effect::Init sets [effect+0x1c] |= 0x10 -> 100% visible!
    /// - Mode B (attachToAnchor == true): moving WorldSphere bubbles (em8300 #5211/#5210, 100% jointId == -1).
    ///   Ete00c anchor is placed at worldPos and updated via TrySetModelPos, with mat[12..14] = (0,0,0), so particles glide
    ///   smoothly at exact 1 * trackedPos without double-translating by initial worldPos.
    /// </summary>
    internal static (Vector3 AnchorPos, int AttachCount, bool AttachNode, Vector3 MatTranslation) ResolveEstSpawnTransform(bool attachToAnchor, Vector3 worldPos) =>
        attachToAnchor
            ? (worldPos, 1, true, Vector3.Zero)
            : (Vector3.Zero, 1, true, worldPos);

    // Effect controller playback rate. SpawnEstVfx copies param+0x108 into ctrl+0x154 (0x1420cdcd0..0x1420cdcdc), and every
    // emitter's per-frame time step multiplies by it (0x14238cd5d, called first thing by the emitter update 0x143301190), so a
    // value written after spawn takes effect on the next frame. The controller is reached from the Ete00c's effect refObj:
    // AddEffectToRefObj (0x1407a3bf0) pushes the root esp to [[refObj+0x20]+0x28]; esp+0x3e0 -> record descriptor; +0x20 -> ctrl;
    // ctrl+0x38 holds the refObj back (0x1420cde71), which is the check that we found the right controller.
    private const int EffectCtrlRefObj = 0x38;
    private const int EffectCtrlPlaybackRate = 0x154;
    private bool _chargeSkipLogged, _chargeSkipFailLogged;

    private static bool TryFindEffectController(nint eteBh, out nint refObj, out nint ctrl)
    {
        ctrl = 0;
        if (!ReadMemory(eteBh + 0x4f0, out refObj) || (nuint)refObj <= 0x10000) return false;
        if (!ReadMemory(refObj + 0x20, out nint list) || (nuint)list <= 0x10000) return false;
        if (!ReadMemory(list + 0x28, out nint esp) || (nuint)esp <= 0x10000) return false;
        if (!ReadMemory(esp + 0x3e0, out nint desc) || (nuint)desc <= 0x10000) return false;
        if (!ReadMemory(desc + 0x20, out ctrl) || (nuint)ctrl <= 0x10000) return false;
        if (!ReadMemory(ctrl + EffectCtrlRefObj, out nint back) || back != refObj) return false;
        return ReadMemory(ctrl + EffectCtrlPlaybackRate, out float rate) && float.IsFinite(rate) && MathF.Abs(rate - 1f) < 0.001f;
    }

    /// <summary>
    /// Fast-forwards the first <paramref name="skipFrames"/> authored frames (a charge-up or wind-up) by raising the effect's own
    /// playback rate for a few frames; <see cref="PumpActiveEffects"/> restores 1.0. If the controller cannot be proven, the
    /// effect simply plays from frame 0.
    /// </summary>
    private void BeginChargeSkip(ActiveEffect active, nint eteBh, uint bankObjectId, int effectId, int skipFrames)
    {
        if (!TryFindEffectController(eteBh, out nint refObj, out nint ctrl))
        {
            if (!_chargeSkipFailLogged)
            {
                _chargeSkipFailLogged = true;
                _log($"charge-up skip: effect controller not proven for 0x{bankObjectId:x} #{effectId}; playing it from frame 0");
            }
            return;
        }
        *(float*)(ctrl + EffectCtrlPlaybackRate) = ChargeSkipPlaybackRate;
        active.SkipController = ctrl;
        active.SkipRefObj = refObj;
        active.SkipFramesLeft = Math.Max(1, (int)MathF.Ceiling(skipFrames / ChargeSkipPlaybackRate));
        if (!_chargeSkipLogged)
        {
            _chargeSkipLogged = true;
            _log($"charge-up skip: 0x{bankObjectId:x} #{effectId} fast-forwarding {skipFrames}f at {ChargeSkipPlaybackRate:0}x ({active.SkipFramesLeft} frames)");
        }
    }

    private static void EndChargeSkip(ActiveEffect eff)
    {
        var ctrl = eff.SkipController;
        eff.SkipController = 0;
        eff.SkipFramesLeft = 0;
        if (ctrl == 0) return;
        if (ReadMemory(ctrl + EffectCtrlRefObj, out nint back) && back == eff.SkipRefObj &&
            ReadMemory(ctrl + EffectCtrlPlaybackRate, out float rate) && MathF.Abs(rate - ChargeSkipPlaybackRate) < 0.001f)
            *(float*)(ctrl + EffectCtrlPlaybackRate) = 1f;
    }

    private bool SpawnSpellEstVfx(nint eteBh, uint objectId, int effectId, Vector3 worldPos, bool attachToAnchor = false,
        float yawRadians = 0f, float scale = 1f, float playbackRate = 1f)
    {
        if (_symbols.ResolveEstBank == 0 || _symbols.SpawnEstVfx == 0 || effectId < 0)
            return false;

        var (_, attachCount, attachNode, matPos) = ResolveEstSpawnTransform(attachToAnchor, worldPos);
        nint node = 0;
        if (attachNode)
        {
            if (!ReadMemory(eteBh + 0x28, out nint holder) || (nuint)holder <= 0x10000 ||
                !ReadMemory(holder + 0x18, out node) || (nuint)node <= 0x10000)
                return false;
        }

        var paramRaw = stackalloc byte[0x12f];
        var param = (byte*)(((nuint)paramRaw + 15) & ~(nuint)15);
        var matRaw = stackalloc byte[0x4f];
        var mat = (float*)(((nuint)matRaw + 15) & ~(nuint)15);
        var keyRaw = stackalloc byte[31];
        var bankKey = (uint*)(((nuint)keyRaw + 15) & ~(nuint)15);

        NativeMemory.Clear(param, 0x120);
        try
        {
            *(uint*)(param + 0x08) = 0x80000000u;
            // Always bind param+0x20 to Ete00c's effect-controller refObj (+0x4f0) so destroying Ete00c cleanly stops
            // and releases the effect in both Mode A and Mode B via AddEffectToRefObj (0x1407a3bf0).
            if (_symbols.ReleaseRefPtr != 0 &&
                ReadMemory(eteBh + 0x4f0, out nint refObj) && (nuint)refObj > 0x10000 &&
                ReadMemory(refObj + 8, out int _))
            {
                Interlocked.Increment(ref *(int*)(refObj + 8));
                *(nint*)(param + 0x20) = refObj;
            }

            *(float*)(param + 0x30) = scale;
            var paramMat = (float*)(param + 0x40);
            paramMat[0] = 1f; paramMat[5] = 1f; paramMat[10] = 1f; paramMat[15] = 1f;
            *(ushort*)(param + 0x80) = 0xfffe;
            *(int*)(param + 0x98) = attachCount;
            *(nint*)(param + 0xa0) = attachNode ? node : 0;
            *(param + 0xf0) = 0xff;
            *(float*)(param + 0x108) = playbackRate;
            *(ulong*)(param + 0x118) = 0xffffffffUL;

            NativeMemory.Clear(mat, 0x40);
            ((delegate* unmanaged<nint, uint, void>)_symbols.ResolveEstBank)((nint)mat, objectId);
            var bankVal = *(uint*)((byte*)mat + 0x0c);
            bankKey[0] = bankVal != 0x7c0000u ? 2u : 1u;
            bankKey[1] = bankVal != 0x7c0000u ? bankVal : 0u;

            NativeMemory.Clear(mat, 0x40);
            if (MathF.Abs(yawRadians) > 0.0001f && float.IsFinite(yawRadians))
            {
                float c = MathF.Cos(yawRadians);
                float s = MathF.Sin(yawRadians);
                mat[0] = c; mat[2] = -s;
                mat[5] = 1f;
                mat[8] = s; mat[10] = c;
            }
            else
            {
                mat[0] = 1f; mat[5] = 1f; mat[10] = 1f;
            }
            mat[12] = matPos.X; mat[13] = matPos.Y; mat[14] = matPos.Z; mat[15] = 1f;

            return ((delegate* unmanaged<nint, int, nint, nint, int>)_symbols.SpawnEstVfx)(
                (nint)bankKey, effectId, (nint)mat, (nint)param) != 0;
        }
        finally
        {
            if (_symbols.ReleaseRefPtr != 0)
            {
                var toRelease = *(nint*)(param + 0x20);
                *(nint*)(param + 0x20) = 0;
                if (toRelease != 0)
                    ((delegate* unmanaged<nint, void>)_symbols.ReleaseRefPtr)(toRelease);
            }
        }
    }

    private static (int Elem, int BaseBurstId) MapSpellVisual(MarkerKind spell) => spell switch
    {
        MarkerKind.SwordBarrage => (1, 0x8f),  // Water/Frost burst
        MarkerKind.Whirlwind => (3, 0x95),     // Wind burst
        MarkerKind.AbyssalChain => (5, 0x9b),  // Dark void chain-burst
        MarkerKind.FlamePillar => (0, 0x8c),   // Fire burst
        MarkerKind.EarthShatter => (2, 0x92),  // Earth burst
        MarkerKind.Skyfall => (4, 0x98),       // Light skybound burst
        MarkerKind.PhantomFlurry => (3, 0x95), // Wind/Blade arts burst
        MarkerKind.PrimalCall => (5, 0x9b),    // Astral/Primal dark-light burst
        MarkerKind.WorldSphere => (1, 0x8f),   // World bubble water fallback
        MarkerKind.EventHorizon => (5, 0x9b),  // Gravity vortex dark fallback
        MarkerKind.PrismFracture or MarkerKind.Stormcaller or MarkerKind.ResonanceRing or MarkerKind.ProtoBahamutEvo => (4, 0x98), // Light/lightning/ring fallback
        MarkerKind.ProtoBahamut => (5, 0x9b),  // Proto Bahamut dark fallback
        MarkerKind.RuneProc or MarkerKind.RuneExplosiveCounter or MarkerKind.RuneBerserkersHeart or MarkerKind.MasteryCrimsonFlare or MarkerKind.MasteryInfernoLances or MarkerKind.MasteryEugenDemolition or MarkerKind.MasteryRackamSalvoBurst => (0, 0x8c), // Fire fallback
        MarkerKind.RuneAegisPulse or MarkerKind.RuneGlacialNova or MarkerKind.MasteryGlacialHowl or MarkerKind.MasteryFrostFang => (1, 0x8f), // Frost/Water fallback
        MarkerKind.RuneAdamantBulwark or MarkerKind.MasteryAlchemyCollapse or MarkerKind.MasteryOuroborosSigil or MarkerKind.MasteryGallanzaSpearSurge or MarkerKind.MasteryGallanzaCataclysm or MarkerKind.MasteryGallanzaSpinTremor => (2, 0x92), // Earth fallback
        MarkerKind.RuneTempestSurge or MarkerKind.MasterySakuraFlash or MarkerKind.MasteryCrescentRend or MarkerKind.MasterySpiritTempest or MarkerKind.MasteryAstralEdge => (3, 0x95), // Wind/Blade fallback
        MarkerKind.RuneChainLightning or MarkerKind.RunePrimalEcho or MarkerKind.RuneAstralOverdrive or MarkerKind.MasteryParadiseJudgment or MarkerKind.MasteryPlasmaSurge or MarkerKind.MasteryAetherBarrage or MarkerKind.MasteryCoreShockBlast or MarkerKind.MasteryEustaceThunderBurst => (4, 0x98), // Light/Lightning fallback
        MarkerKind.RuneCrimsonRetribution or MarkerKind.RuneSiphoningFang or MarkerKind.RuneExecutionersMark or MarkerKind.RuneReapersHarvest or MarkerKind.MasteryOrbitalVoid or MarkerKind.MasteryChaosLegion or MarkerKind.MasteryAbyssalKarma or MarkerKind.MasteryEugenCausticHaze => (5, 0x9b), // Dark/Chaos fallback
        MarkerKind.MasterySiegfriedRockBurst or MarkerKind.MasterySiegfriedEbonQuake => (2, 0x92),                                          // Earth fallback
        MarkerKind.MasterySiegfriedWyrmCleave => (5, 0x9b),                                                                                 // Dark fallback
        MarkerKind.MasteryKatalinaFrostSlash or MarkerKind.MasteryKatalinaGlacialBurst or MarkerKind.MasteryIoPrismaticVortex => (1, 0x8f), // Water fallback
        MarkerKind.MasteryRackamOverpressure or MarkerKind.MasteryRackamPiercingRound or MarkerKind.MasteryRackamPowderkeg or
            MarkerKind.MasteryIoFlameBurst => (0, 0x8c),                                                                                    // Fire fallback
        MarkerKind.MasteryIoStarlightPulse or MarkerKind.MasteryIoStormBolt or MarkerKind.MasteryIoCelestialNova => (4, 0x98),              // Light fallback
        _ when MasteryPresentation.TryGet(spell, out var authored) => ((int)authored.Element, 0x8c + 3 * (int)authored.Element),
        _ => throw new ArgumentOutOfRangeException(nameof(spell))
    };

    private static double ComputeEnemyAtkScale(int level, bool isBoss = false) => Encounters.EnemyAttackScale(level, isBoss);

    private void ResetFrozenTimerState() => _frozenClock.Reset();

    private void ShiftFrozenTimers(nint context, bool frozen)
    {
        long elapsed = _frozenClock.Advance(Stopwatch.GetTimestamp(), frozen);
        if (elapsed <= 0) return;
        Interlocked.Add(ref _gatekeeperFrozenTime, elapsed);
        foreach (var enemy in _actors.Values)
        {
            if (enemy.Context != context) continue;
            if (enemy.RetireAt != 0) enemy.RetireAt += elapsed;
            if (enemy.DragonWakeDeadline != 0) enemy.DragonWakeDeadline += elapsed;
        }
        foreach (var effect in _activeEffects)
        {
            if (effect.Context != context) continue;
            effect.RetireAt += elapsed;
            if (effect.DelayedMasterySound is not null)
                effect.DelayedMasterySoundAt += elapsed;
        }
        _pendingEffects.ShiftTimers(elapsed);
        _vfxBankQueue.ShiftTimestamps(elapsed);
        if (_activeWorldPropAsset != 0 && _activeWorldPropStartedAt != 0)
            _activeWorldPropStartedAt += elapsed;
        if (context == _context && _questReadyAt != 0)
            _questReadyAt += elapsed;
        if (context == TrainingContextSentinel && _trainingEnteredAt != 0)
            _trainingEnteredAt += elapsed;
        foreach (var request in _requests.Values)
            if (request.Context == context)
                request.Started += elapsed;
        foreach (var chest in _treasureChests.Values)
            if (chest.Context == context && chest.RetireAt != 0)
                chest.RetireAt += elapsed;
    }

    private long _lastEffectPumpAt;

    private void PumpActiveEffects(nint context, bool frozen)
    {
        var now = Stopwatch.GetTimestamp();
        float frameDt = _lastEffectPumpAt != 0
            ? Math.Clamp((float)Stopwatch.GetElapsedTime(_lastEffectPumpAt, now).TotalSeconds, 0.001f, 0.1f)
            : 1f / 60f;
        _lastEffectPumpAt = now;
        float trackAlpha = 1f - MathF.Exp(-8.5f * frameDt);
        int retiredEffects = 0;
        for (var i = _activeEffects.Count - 1; i >= 0; i--)
        {
            var eff = _activeEffects[i];
            if (!Live(eff.Handle))
            {
                if (ConfirmedEffectDead(eff.Handle)) _activeEffects.RemoveAt(i);
                continue;
            }
            // Charge-up skip: count real (unfrozen) frames, then put the effect back to its authored speed.
            if (eff.SkipController != 0 && eff.Context == context && !frozen && --eff.SkipFramesLeft <= 0)
                EndChargeSkip(eff);
            if (eff.DelayedMasterySound is { } sound && eff.Context == context && !frozen && !_ending &&
                Frame.CombatAllowed && now >= eff.DelayedMasterySoundAt && now < eff.RetireAt)
            {
                eff.DelayedMasterySound = null;
                if (ReadMemory(eff.Handle.Object + ObjectBehavior, out nint audioBehavior) &&
                    ReadMemory(audioBehavior, out nint audioVtable) && audioVtable == _symbols.Ete00cVtable)
                    PlayNamedAudio(audioBehavior, sound, eff.MasteryAudioOffset);
            }
            // Projectile: carry the Ete00c anchor (Mode B) along its straight path, like a native ShotMoveStraightAction.
            if (eff.TravelRemaining > 0f && eff.Context == context && !frozen && !_ending && Frame.CombatAllowed && now < eff.RetireAt)
            {
                float step = Math.Min(frameDt, eff.TravelRemaining);
                eff.TravelRemaining -= step;
                eff.Position += eff.Velocity * step;
                if (ReadMemory(eff.Handle.Object + ObjectBehavior, out nint projBh) &&
                    ReadMemory(projBh, out nint projVt) && projVt == _symbols.Ete00cVtable)
                {
                    TrySetModelPos(projBh, eff.Position);
                    TryUpdateModelMatrix(projBh);
                }
            }
            if (eff.Context == context && !frozen && !_ending && Frame.CombatAllowed && now < eff.RetireAt &&
                eff.FollowPlayer && Encounters.ValidPosition(Frame.PlayerPosition))
            {
                // The slash tracks the current player position.
                eff.Position = Frame.PlayerPosition;
                if (ReadMemory(eff.Handle.Object + ObjectBehavior, out nint trackBh) &&
                    ReadMemory(trackBh, out nint trackVt) && trackVt == _symbols.Ete00cVtable)
                {
                    TrySetModelPos(trackBh, eff.Position);
                    TryUpdateModelMatrix(trackBh);
                }
            }
            if (eff.Context == context && !frozen && !_ending && Frame.CombatAllowed && eff.LandingTicket?.ImpactRequested == true && now < eff.RetireAt)
            {
                eff.LandingTicket = null;
                if (eff.FollowUpBankObjectId != 0 && eff.FollowUpEffectId >= 0 && eff.FollowUpSpell != MarkerKind.Lapide)
                {
                    // Queue ending collapse / aftershock on the placement-safe TLS.
                    // Retire the parent anchor immediately only when RetireOnFollowUp is requested (gust/tornado/bubble/black hole).
                    if (eff.RetireOnFollowUp)
                        eff.RetireAt = now;
                    if (_pendingEffects.Count < MaxPendingEffects)
                    {
                        var endTicket = new SpellVisualTicket { State = SpellVisualState.Pending };
                        bool isEvoEnd = eff.FollowUpEffectId is PhantomTornadoEndEffect or WorldBubbleEvoEndEffect;
                        double endLife = eff.FollowUpEffectId switch
                        {
                            EventHorizonEndEffect => 1.4,
                            PrismGroundShatterEffect => 1.8,
                            WorldBubbleBaseEndEffect or WorldBubbleEvoEndEffect => 3.4,
                            _ => 3.2
                        };
                        _pendingEffects.Enqueue(new PendingEffect(
                            eff.FollowUpSpell != default ? eff.FollowUpSpell : MarkerKind.PhantomFlurry,
                            eff.Position,
                            radius: 5f,
                            attackRate: 1f,
                            level: isEvoEnd ? 3 : 2,
                            enqueuedAt: now,
                            playSound: !string.IsNullOrEmpty(eff.FollowUpAudioEvent),
                            ticket: endTicket,
                            customBankObjectId: eff.FollowUpBankObjectId,
                            customEffectId: eff.FollowUpEffectId,
                            customAudioEvent: eff.FollowUpAudioEvent,
                            customLifetimeSeconds: endLife));
                    }
                }
                else if (ReadMemory(eff.Handle.Object + ObjectBehavior, out nint bh) && ReadMemory(bh, out nint vt) && vt == _symbols.Ete00cVtable &&
                    IsAssetReady(_lapideAsset) && HasEst(LapideObjectId, LapideLandingEffect) &&
                    SpawnSpellEstVfx(bh, LapideObjectId, LapideLandingEffect, eff.Position, attachToAnchor: false) && !_lapideLandingLogged)
                {
                    _lapideLandingLogged = true;
                    _log("Lapide: spawned native em8000 landing effect 5520 (origin-anchored)");
                }
            }
            if (now >= eff.RetireAt && (eff.Context != context || !frozen) && retiredEffects < MaxEffectRetirementsPerFrame)
            {
                eff.RetireAt = now + Stopwatch.Frequency / 2;
                eff.Attempts++;
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(eff.Handle.Object);
                // Keep live handles tracked; never forget an object solely because retirement was refused.
                if (eff.Attempts >= 6) eff.RetireAt = now + Stopwatch.Frequency * 3;
                retiredEffects++;
            }
        }
    }

    private bool ConfirmedEffectDead(EntityHandle handle) =>
        TryEntityTable(out var objects, out var generations, out var capacity) &&
        TryMatch(handle, objects, generations, capacity, out bool live) && !live;

    private static Vector3 ClampTreasureChestPosition(Vector3 position)
    {
        // p701 walkable floor is a 60.0m-radius 24-gon centered at world (0, 0, 0) (navmesh edge ~59.0m).
        // Keep physical chests on the walkable floor near the true drop site instead of pulling them
        // inward to the 29m enemy-spawn ring, which previously desynced 3D chests from their trigger spot.
        const float maxChestRadius = 56.5f;
        var dx = float.IsFinite(position.X) ? position.X : 0f;
        var dz = float.IsFinite(position.Z) ? position.Z : 0f;
        var distSq = dx * dx + dz * dz;
        if (distSq > maxChestRadius * maxChestRadius)
        {
            var scale = maxChestRadius / MathF.Sqrt(distSq);
            dx *= scale;
            dz *= scale;
        }
        return new Vector3(dx, 0f, dz);
    }

    public int SpawnTreasureChest(Vector3 position)
    {
        nint ownerCtx = ActiveOwnerContext;
        if (!OnStageThread || !_symbols.TreasureChestVerified || ownerCtx == 0 || !IsCombatFrame || _ending ||
            !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
            return 0;
        if (_treasureChests.Count >= MaxPhysicalChests)
            return 0;
        var site = _trainingActive ? position : ClampTreasureChestPosition(position);
        var id = ++_nextChestId;
        _treasureChests[id] = new PhysicalChest(id, ownerCtx, site);
        return id;
    }

    public bool TryGetTreasureChestPosition(int chestId, out Vector3 position)
    {
        position = default;
        if (chestId <= 0 || !_treasureChests.TryGetValue(chestId, out var chest) || chest.Context != ActiveOwnerContext)
            return false;
        if (chest.Handle.Object != 0 && chest.Behavior != 0 && Live(chest.Handle) &&
            TryPosition(chest.Behavior, out var livePos))
        {
            position = livePos;
            return true;
        }
        position = chest.Position;
        return true;
    }

    public TreasureChestVisualState GetTreasureChestState(int chestId)
    {
        if (chestId <= 0 || !_treasureChests.TryGetValue(chestId, out var chest) || chest.Context != ActiveOwnerContext)
            return TreasureChestVisualState.Unavailable;
        if (chest.State is TreasureChestVisualState.Ready or TreasureChestVisualState.Opening && !Live(chest.Handle))
            return TreasureChestVisualState.Unavailable;
        return chest.State;
    }

    public bool OpenTreasureChest(int chestId)
    {
        if (!OnStageThread || chestId <= 0 || !_treasureChests.TryGetValue(chestId, out var chest) ||
            chest.Context != ActiveOwnerContext || chest.State != TreasureChestVisualState.Ready || !Live(chest.Handle))
            return false;
        chest.PendingOpen = true;
        chest.State = TreasureChestVisualState.Opening;
        return true;
    }

    public void RetireTreasureChest(int chestId)
    {
        if (chestId <= 0 || !_treasureChests.TryGetValue(chestId, out var chest))
            return;
        if (chest.Handle.Object == 0)
        {
            _treasureChests.Remove(chestId);
            return;
        }
        // Keep the opened physical chest visible briefly (1.5s after closing the Treasure UI) before cleanly retiring it.
        var targetRetire = Stopwatch.GetTimestamp() + (long)(1.5 * Stopwatch.Frequency);
        if (chest.RetireAt == 0 || targetRetire < chest.RetireAt)
            chest.RetireAt = targetRetire;
    }

    private void RetireAllTreasureChests(nint context, bool allowBlocking = false)
    {
        var now = Stopwatch.GetTimestamp();
        _retiredChestIds.Clear();
        foreach (var (id, chest) in _treasureChests)
        {
            if (chest.Context != context) continue;
            if (chest.Handle.Object == 0)
                _retiredChestIds.Add(id);
            else
            {
                chest.PendingOpen = false;
                chest.RetireAt = now;
            }
        }
        foreach (var id in _retiredChestIds) _treasureChests.Remove(id);
        _treasureChestLoadAttempted = _treasureChestSpawnLogged = _treasureChestOpenLogged = false;
        _treasureChestLoadAttempts = 0;
        ReleaseTreasureChestAssetWhenIdle(allowBlocking);
    }

    private void ReleaseTreasureChestAssetWhenIdle(bool allowBlocking = false)
    {
        if (_treasureChests.Values.Any(c => c.Handle.Object != 0 && !ConfirmedEffectDead(c.Handle))) return;
        var asset = _treasureChestAsset;
        _treasureChestAsset = 0;
        ClearTrackedWorldProp(asset);
        ReleaseAssetSafely(asset, allowBlocking);
    }

    private void PumpTreasureChests(nint context, bool frozen)
    {
        if (!_symbols.TreasureChestVerified) return;

        // Stagger ba5101_Gold (0xf5101) well past Wave 1 unless an explicit chest already spawned.
        // Never start fresh loads during _trainingCleanupPending teardown (context == TrainingContextSentinel && !_trainingActive).
        bool allowLoads = context != 0 && !_ending && !_faulted && (context != TrainingContextSentinel || _trainingActive);
        if (allowLoads && !_treasureChestLoadAttempted && CanCreateObject())
        {
            bool urgent = _treasureChests.Count > 0;
            if (urgent || CanStartBackgroundWorldPropPreload(WorldPropPreloadKind.TreasureChest))
                TryStartWorldPropLoad(TreasureChestObjectId, ref _treasureChestAsset, ref _treasureChestLoadAttempted, ref _treasureChestLoadAttempts, trackBackground: !urgent);
        }

        if (_treasureChests.Count == 0)
        {
            if (context == 0) ReleaseTreasureChestAssetWhenIdle();
            return;
        }

        bool assetReady = _treasureChestAsset != 0 &&
            TryAssetSlots(_treasureChestAsset, out var readyFn, out _) &&
            ((delegate* unmanaged<nint, byte>)readyFn)(_treasureChestAsset) != 0;
        bool canCreate = !frozen && !_ending && context != 0 && assetReady && CanCreateObject();
        int created = 0;
        int retired = 0;
        var now = Stopwatch.GetTimestamp();
        _retiredChestIds.Clear();

        foreach (var (id, chest) in _treasureChests)
        {
            if (chest.State == TreasureChestVisualState.Pending)
            {
                if (chest.Context != context || _ending)
                {
                    _retiredChestIds.Add(id);
                    continue;
                }
                if (canCreate && created < MaxChestCreatesPerFrame)
                {
                    TryCreatePhysicalChest(chest);
                    created++;
                }
                continue;
            }

            if (chest.Handle.Object == 0 || !Live(chest.Handle))
            {
                if (chest.Handle.Object == 0 || ConfirmedEffectDead(chest.Handle))
                    _retiredChestIds.Add(id);
                continue;
            }

            var beh = chest.Behavior;
            bool validBeh = beh != 0 &&
                ReadMemory(chest.Handle.Object + ObjectBehavior, out nint actualBeh) && actualBeh == beh &&
                ReadMemory(beh, out nint vt) && vt == _symbols.BaTreasureBoxVtable;

            if (validBeh && chest.Context == context)
            {
                // Suppress native [F] Open prompt every frame so proximity auto-open drives the chest seamlessly.
                if (ReadMemory(beh + BaTreasureBoxInteractFlagOffset, out byte interact) && interact != 0)
                    *(byte*)(beh + BaTreasureBoxInteractFlagOffset) = 0;

                // Once State 0 (drop-in appear animation) finishes and enters State 1 (closed idle), park state at 4
                // so BaTreasureBox::Update (0x143226541) can never auto-trigger GrantNativeReward (vt[121]),
                // and disable ExHp targetability so stray attacks/AI never hit or lock onto the chest.
                if (!chest.IdleLocked && ReadMemory(beh + BaTreasureBoxStateOffset, out int state) && state == 1)
                {
                    *(int*)(beh + BaTreasureBoxStateOffset) = 4;
                    DisableChestTargetability(beh);
                    chest.IdleLocked = true;
                }

                // Trigger native opening animation (Motion 5) + golden burst VFX (0130.est) via BaTreasureBox::vt[120] (0x143227490).
                if (chest.PendingOpen && !frozen && !_ending)
                {
                    chest.PendingOpen = false;
                    try
                    {
                        *(int*)(beh + BaTreasureBoxStateOffset) = 4;
                        *(byte*)(beh + BaTreasureBoxInteractFlagOffset) = 0;
                        ((delegate* unmanaged<nint, byte, void>)_symbols.TreasureChestPlayOpen)(beh, 1);
                        *(int*)(beh + BaTreasureBoxStateOffset) = 4;
                        *(byte*)(beh + BaTreasureBoxInteractFlagOffset) = 0;
                        if (!_treasureChestOpenLogged)
                        {
                            _treasureChestOpenLogged = true;
                            _log("physical treasure chest: triggered native ba5101 opening animation (Motion 5 + 0130.est)");
                        }
                    }
                    catch (Exception e)
                    {
                        _log($"physical treasure chest open fault ({e.GetType().Name}: {e.Message})");
                    }
                }
            }

            if (chest.RetireAt != 0 && now >= chest.RetireAt && (chest.Context != context || !frozen) && retired < MaxEffectRetirementsPerFrame)
            {
                chest.RetireAt = now + Stopwatch.Frequency / 2;
                chest.RetireAttempts++;
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(chest.Handle.Object);
                if (chest.RetireAttempts >= 6) chest.RetireAt = now + Stopwatch.Frequency * 3;
                retired++;
            }
        }

        foreach (var id in _retiredChestIds)
            _treasureChests.Remove(id);
        if (context == 0)
            ReleaseTreasureChestAssetWhenIdle();
    }

    private void TryCreatePhysicalChest(PhysicalChest chest)
    {
        try
        {
            nint asset = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&asset, TreasureChestObjectId, 0);
            if (asset == 0 && _treasureChestAsset != 0 &&
                ReadMemory(_treasureChestAsset, out nint aVt) && _symbols.IsVtable(aVt) &&
                ReadMemory(aVt + 0x60, out nint addRefFn) && _symbols.IsCode(addRefFn))
            {
                ((delegate* unmanaged<nint, void>)addRefFn)(_treasureChestAsset);
                asset = _treasureChestAsset;
            }
            if (asset == 0) return;

            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            var site = chest.Position;
            (transform[16], transform[17], transform[18], transform[19]) = (site.X, site.Y, site.Z, 1f);
            // Face the chest lid toward the player at spawn so its opening animation blooms directly toward them.
            transform[21] = MathF.Atan2(Frame.PlayerPosition.X - site.X, Frame.PlayerPosition.Z - site.Z);
            transform[23] = 1f;
            transform[24] = transform[25] = transform[26] = transform[27] = 1f;
            *(ushort*)(desc + 0x78) = ushort.MaxValue;
            *(int*)(desc + 0x84) = 2; // Exact QuestSystem type for 0xf5101 (0x141fcd1e4): drop-in Motion 3 -> idle shimmer.
            *(int*)(desc + 0x8c) = -1;
            *(int*)(desc + 0x90) = -1;
            *(long*)(desc + 0x98) = -1;
            *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
            *(ulong*)(desc + 0xa8) = 0xffffffff;
            *(long*)(desc + 0xb8) = -2;

            nint* name = stackalloc nint[2] { _symbols.TreasureChestName, 0xf };
            var owned = asset;
            var obj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
            if (owned != 0) ReleaseAssetSafely(owned);
            if (obj == 0) return;

            if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle) ||
                !ReadMemory(obj + ObjectBehavior, out nint beh) ||
                !ReadMemory(beh, out nint vt) || vt != _symbols.BaTreasureBoxVtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
                chest.State = TreasureChestVisualState.Unavailable;
                return;
            }

            if (ReadMemory(beh + BaTreasureBoxInteractFlagOffset, out byte _))
                *(byte*)(beh + BaTreasureBoxInteractFlagOffset) = 0;
            DisableChestTargetability(beh);

            chest.Handle = handle;
            chest.Behavior = beh;
            chest.State = TreasureChestVisualState.Ready;
            if (!_treasureChestSpawnLogged)
            {
                _treasureChestSpawnLogged = true;
                _log($"physical treasure chest: spawned native ba5101_Gold (handle {handle.Index})");
            }
        }
        catch (Exception e)
        {
            _log($"physical treasure chest spawn fault ({e.GetType().Name}: {e.Message})");
            chest.State = TreasureChestVisualState.Unavailable;
        }
    }

    private void DisableChestTargetability(nint behavior)
    {
        if (ReadMemory(behavior + ExHp, out nint hpVt) && _symbols.IsVtable(hpVt) &&
            ReadMemory(hpVt + 0x78, out nint clearTargetFn) && _symbols.IsCode(clearTargetFn))
            ((delegate* unmanaged<nint, ulong, byte, void>)clearTargetFn)(behavior + ExHp, 0, 0);
    }

    private void PruneInactiveEffects()
    {
        for (int i = _activeEffects.Count - 1; i >= 0; i--)
            if (ConfirmedEffectDead(_activeEffects[i].Handle)) _activeEffects.RemoveAt(i);
        if (_context == 0 && !_trainingActive)
        {
            ReleaseLapideAssetWhenIdle();
            ReleasePhantomAssetWhenIdle();
            ReleaseWorldAssetWhenIdle();
            ReleaseSkillVfxBankAssetsWhenIdle();
            ReleaseGatekeeperSoundBankWhenIdle();
            ReleaseMasterySoundBanksWhenIdle();
            PruneInactiveWorldProps();
        }
    }

    private (nint Object, nint Generation)[] _notEnemySlots = [];
    private int _entitySweep;

    /// <summary>
    /// The behaviour and vtable of an entity slot when it is an enemy. Slots already seen holding something else (weapons,
    /// shots, effects, props) are skipped without a read until they are reused, apart from one recheck every 8 sweeps.
    /// </summary>
    private bool TryEnemyBehavior(int slot, nint obj, nint generation, out nint behavior, out nint vtable)
    {
        behavior = vtable = 0;
        if (_notEnemySlots.Length <= slot) Array.Resize(ref _notEnemySlots, Math.Max(slot + 1, _scannedObjects.Length));
        if (_notEnemySlots[slot] == (obj, generation) && ((slot + _entitySweep) & 7) != 0) return false;
        if (!ReadMemory(obj + ObjectBehavior, out behavior) || (nuint)behavior <= 0x10000 ||
            !ReadMemory(behavior, out vtable) || !_symbols.IsVtable(vtable)) return false;
        bool enemy = vtable == _symbols.CarrierVtable || _symbols.IsEmBehaviorBaseVtable(vtable);
        _notEnemySlots[slot] = enemy ? default : (obj, generation);
        return enemy;
    }

    private void PumpStrayEnemyLevels()
    {
        if (_symbols.EmBehaviorBaseTypeDescRva == 0) return;
        var now = Stopwatch.GetTimestamp();
        if (now < _nextStrayLevelSweep || _latestWaveMobLevel <= 200) return;
        _nextStrayLevelSweep = now + Stopwatch.Frequency / 2;
        if (!TryEntityTable(out var objects, out var generations, out var capacity)) return;
        var count = (int)capacity;
        if (_scannedObjects.Length < count)
        {
            _scannedObjects = new nint[count];
            _scannedGens = new nint[count];
        }
        if (!ReadArray(objects, _scannedObjects, count) || !ReadArray(generations, _scannedGens, count)) return;

        var targetLevel = _latestWaveMobLevel;
        var atkScale = ComputeEnemyAtkScale(targetLevel);
        var canDestroy = CanCreateObject();
        var deadCleaned = 0;
        var usedSlots = 0;

        _entitySweep++;
        for (var slot = 0; slot < count; slot++)
        {
            if (_scannedGens[slot] == 0) continue;
            var obj = _scannedObjects[slot];
            if ((nuint)obj <= 0x10000) continue;
            usedSlots++;
            if (_actors.ContainsKey(new ActorKey(obj, _scannedGens[slot]))) continue;
            if (!TryEnemyBehavior(slot, obj, _scannedGens[slot], out var behavior, out var vt) || vt == _symbols.CarrierVtable) continue;
            // Require verified EmBehaviorBase + live ExHp + valid status param object
            // (prevents ever touching shots like Pl2400DaigassenShot, Ete00c, weapons, or gimmicks).
            if (!ReadMemory(behavior + ExHp, out nint hpVt) || !_symbols.IsVtable(hpVt) ||
                !ReadMemory(behavior + ExHp + 0x10, out ulong hp))
                continue;
            if (hp == 0)
            {
                // Clean up dead untracked EmBehaviorBase sub-entities (e.g., dismounted Em0800/Em0801 riders or summons)
                // so they cannot leak thousands of entity/NetworkObject handles during long 300-enemy runs.
                if (canDestroy && deadCleaned < MaxStrayDeadCleanupsPerSweep)
                {
                    ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
                    deadCleaned++;
                    _strayDeadCleaned++;
                }
                continue;
            }
            if (!ReadMemory(behavior + 0x1598, out nint paramTbl) || (nuint)paramTbl <= 0x10000 ||
                !ReadMemory(paramTbl, out nint paramVt) || !_symbols.IsVtable(paramVt) ||
                !ReadMemory(behavior + 0x15d8, out int curLevel) || curLevel <= 0 || curLevel > 200)
                continue;
            *(int*)(behavior + 0x15d8) = targetLevel;
            _strayPromoted++;
            if (ReadMemory(behavior + 0x15b0, out int atk) && atk > 0)
            {
                var scaledAtk = (int)Math.Clamp(Math.Round(atk * atkScale), atk, 120_000_000);
                *(int*)(behavior + 0x15b0) = scaledAtk;
            }
        }
        _lastEntityTableUsed = usedSlots;
        _lastEntityTableCapacity = count;
    }

    private void PumpDragonFormWakeups(nint context)
    {
        if (_symbols.DragonFormToggle == 0 || _actors.Count == 0) return;
        var now = Stopwatch.GetTimestamp();
        foreach (var enemy in _actors.Values)
        {
            if (enemy.Context != context || enemy.DragonWakeDeadline == 0) continue;
            if (now > enemy.DragonWakeDeadline || !ActorMatches(enemy))
            {
                enemy.DragonWakeDeadline = 0;
                continue;
            }
            if (TryModel(enemy.Behavior, out var part, out _, out _) &&
                ReadMemory(part + 0x10, out uint flags) && (flags & 1) == 0)
            {
                try
                {
                    ((delegate* unmanaged<nint, void>)_symbols.DragonFormToggle)(enemy.Behavior);
                }
                catch { /* Keep gameplay safe if Em2300 toggle fails. */ }
                enemy.DragonWakeDeadline = 0;
            }
        }
    }

    private void PumpRequests()
    {
        var now = Stopwatch.GetTimestamp();
        var canCreate = CanCreateObject();
        var startedLoads = 0;
        var createdCount = 0;
        int maxCreates = VfxWarmupPolicy.MaxCreatesForContextCount(_contextEnemiesCreated, _trainingActive);
        nint ownerCtx = ActiveOwnerContext;
        foreach (var request in _requests.Values)
        {
            if (request.Status != SpawnStatus.Waiting || request.Context != ownerCtx) continue;
            if (Stopwatch.GetElapsedTime(request.Started, now).TotalSeconds >= LoadTimeout)
            {
                Reject(request, "asset or creation readiness timed out");
                continue;
            }
            if (canCreate && request.Asset == 0 && startedLoads < VfxWarmupPolicy.SteadyMaxLoadsPerFrame)
            {
                startedLoads++;
                nint asset = 0;
                ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&asset, 0x20000u + (uint)request.ModelId, 0);
                request.Asset = asset;
                if (asset == 0) Reject(request, "the game returned no asset request");
            }
            if (request.Asset == 0 || !canCreate || createdCount >= maxCreates || !TryAssetSlots(request.Asset, out var ready, out _) ||
                ((delegate* unmanaged<nint, byte>)ready)(request.Asset) == 0) continue;
            float minDistSq = _trainingActive ? 4f : 9f;
            if (Vector3.DistanceSquared(request.Position, Frame.PlayerPosition) < minDistSq)
            {
                if (_trainingActive)
                {
                    var away = request.Position - Frame.PlayerPosition;
                    away.Y = 0;
                    away = away.LengthSquared() > 0.04f ? Vector3.Normalize(away) : new Vector3(1f, 0f, 0f);
                    request.Position = new Vector3(Frame.PlayerPosition.X + away.X * 4f, request.Position.Y, Frame.PlayerPosition.Z + away.Z * 4f);
                }
                else
                {
                    // Player ran onto the reserved spawn spot while the asset loaded: nudge safely away instead of stalling until timeout.
                    var away = ArenaCenter - Frame.PlayerPosition;
                    away.Y = 0;
                    away = away.LengthSquared() > 0.25f ? Vector3.Normalize(away) : new Vector3(1f, 0f, 0f);
                    var nudged = ClampArenaPosition(Frame.PlayerPosition + away * 14f);
                    if (Vector3.DistanceSquared(nudged, Frame.PlayerPosition) < 9f)
                        nudged = ClampArenaPosition(Frame.PlayerPosition - away * 14f);
                    request.Position = nudged;
                }
            }
            createdCount++;
            CreateEnemy(request);
        }
    }

    private void CreateEnemy(Request request)
    {
        var scratch = stackalloc byte[0xcf];
        var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
        NativeMemory.Clear(desc, 0xc0);
        var transform = (float*)desc;
        transform[0] = transform[5] = transform[10] = transform[15] = 1f;
        var site = request.Position;
        (transform[16], transform[17], transform[18], transform[19]) = (site.X, site.Y, site.Z, 1f);
        transform[21] = MathF.Atan2(Frame.PlayerPosition.X - site.X, Frame.PlayerPosition.Z - site.Z);
        transform[24] = transform[25] = transform[26] = transform[27] = 1f;
        *(ushort*)(desc + 0x78) = ushort.MaxValue;
        *(int*)(desc + 0x88) = 0x40;
        *(int*)(desc + 0x8c) = -1;
        *(int*)(desc + 0x90) = -1;
        *(long*)(desc + 0x98) = -1;
        *(ulong*)(desc + 0xa0) = 0xffffffff00000001;
        *(ulong*)(desc + 0xa8) = 0xffffffff;
        *(long*)(desc + 0xb8) = -2;

        nint* name = stackalloc nint[2] { _symbols.EnemyMemberName, 0x16 };
        var owned = request.Asset;
        var obj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
        request.Asset = owned;
        ReleaseRequestAsset(request);
        if (obj == 0)
        {
            Reject(request, "native creation refused");
            return;
        }

        if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle) ||
            !ReadMemory(obj + ObjectBehavior, out nint behavior) ||
            !ReadMemory(behavior, out nint vtable) || !_symbols.IsVtable(vtable) ||
            (_symbols.EmBehaviorBaseTypeDescRva != 0 && !_symbols.IsEmBehaviorBaseVtable(vtable)) ||
            !ReadMemory(behavior + ExHp, out nint hpTable) || !_symbols.IsVtable(hpTable) ||
            !ReadMemory(hpTable + 0x50, out nint damageFn) || !_symbols.IsCode(damageFn))
        {
            Reject(request, "created object did not publish valid behavior/ExHp vtables");
            ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(obj);
            return;
        }

        var entry = _roster[request.ModelId];
        var enemy = new Enemy(request.Context, handle, request.ModelId, entry.Name, behavior, vtable, hpTable, damageFn)
        {
            Position = request.Position,
            DragonWakeDeadline = request.ModelId == 0x2300 ? Stopwatch.GetTimestamp() + (long)(1.5 * Stopwatch.Frequency) : 0
        };
        _actors[handle.Key] = enemy;

        if (!ReadMemory(behavior + 0x1598, out nint parameters) || (nuint)parameters <= 0x10000)
        {
            Retire(handle.Key);
            Reject(request, "created object lacked status parameter table");
            return;
        }

        var setupLevel = Math.Clamp(request.Level, 1, 200);
        ((delegate* unmanaged<nint, int, int, void>)_symbols.SetupStatus)(behavior, setupLevel, 0);
        if (!ReadMemory(behavior + ExHp + 0x18, out ulong baseHp) || baseHp == 0 ||
            !ReadMemory(behavior + 0x15b0, out int atk) || atk <= 0)
        {
            Retire(handle.Key);
            Reject(request, "native setup supplied invalid basic stats");
            return;
        }

        // Support Chaos++ levels above 200 (240..400+) by writing displayed/status level and scaling ATK steeply
        // across the 30-minute run (mobs ~8.8x at Lv.240 -> ~206x at Lv.400; bosses x1.85 higher).
        if (request.Level > 200)
        {
            if (!_roster[request.ModelId].IsBoss && request.Level > _latestWaveMobLevel)
                _latestWaveMobLevel = request.Level;
            if (ReadMemory(behavior + 0x15d8, out int _))
                *(int*)(behavior + 0x15d8) = request.Level;
            var atkScale = ComputeEnemyAtkScale(request.Level, entry.IsBoss);
            var scaledAtk = (int)Math.Clamp(Math.Round(atk * atkScale), atk, 120_000_000);
            *(int*)(behavior + 0x15b0) = scaledAtk;
        }

        var finalScale = request.Scale * (request.Level > 200 ? (float)(1.0 + (request.Level - 200) * 0.015) : 1f);
        if (Math.Abs(finalScale - 1f) > 0.001f)
        {
            var scaled = (ulong)Math.Clamp(baseHp * (double)finalScale, 1d, 100_000_000_000d);
            if (ReadMemory(vtable + 0x470, out nint initHp) && _symbols.IsCode(initHp))
            {
                ((delegate* unmanaged<nint, ulong, void>)initHp)(behavior, scaled);
            }
            else if (ReadMemory(hpTable + 0x70, out nint setMax) && _symbols.IsCode(setMax) &&
                     ReadMemory(hpTable + 0x78, out nint setCur) && _symbols.IsCode(setCur))
            {
                ((delegate* unmanaged<nint, ulong, void>)setMax)(behavior + ExHp, scaled);
                ((delegate* unmanaged<nint, ulong, void>)setCur)(behavior + ExHp, scaled);
            }
        }

        if (ReadMemory(behavior + ExHp + 0x10, out ulong initializedHp)) enemy.LastHp = initializedHp;
        if (ReadMemory(behavior + ExHp + 0x18, out ulong initializedMaxHp) && initializedMaxHp > 0) enemy.MaxHp = initializedMaxHp;
        if (entry.IsBoss)
        {
            if (_symbols.EmAttackModeVerified && ReadMemory(behavior + AttackModeOffset, out int _))
                *(int*)(behavior + AttackModeOffset) = 0;
            if (vtable == _symbols.Em7200Vtable && _symbols.Em7200TransformFixVerified && ReadMemory(behavior + Em7200MinHpClampOffset, out float _))
                *(float*)(behavior + Em7200MinHpClampOffset) = 0f;
            else if (vtable == _symbols.Em2200Vtable && _symbols.Em2200TransformFixVerified && ReadMemory(behavior + Em2200TransformedOffset, out byte _))
                *(byte*)(behavior + Em2200TransformedOffset) = 1;
            else if (vtable == _symbols.Em7600Vtable && _symbols.Em7600HpClampFixVerified && ReadMemory(behavior + Em7600PhaseOffset, out int _))
            {
                *(int*)(behavior + Em7600PhaseOffset) = Em7600FinalPhase;
                if (_symbols.Em7600BgmRefCountVerified && ReadMemory(_symbols.Em7600BgmRefCount, out int bgmRef) && bgmRef != 0)
                    *(int*)_symbols.Em7600BgmRefCount = 0;
            }
            RefreshBossBehaviorSnapshot();
        }
        request.Actor = handle.Key;
        request.Status = SpawnStatus.Spawned;
        _totalCreated++;
        if (request.Context == _context && _context != 0)
        {
            _contextEnemiesCreated++;
            if (_contextEnemiesCreated == 4 && !_openingWaveLogged && _questReadyAt != 0)
            {
                _openingWaveLogged = true;
                double readyMs = Stopwatch.GetElapsedTime(_questReadyAt, Stopwatch.GetTimestamp()).TotalMilliseconds;
                _log($"opening wave ready: 4 enemies created in {readyMs:F0}ms (earlyMobPreload={_earlyMobPreloadIndex}/{Encounters.EarlyMobs.Length}, demandedVfx={_vfxBankQueue.TotalDemanded}, deferredReleases={_deferredAssetReleaser.PendingCount})");
            }
        }
        if (_totalCreated <= 8 || _totalCreated % 50 == 0)
            _log($"spawned {entry.Name} Lv.{request.Level} as handle {handle.Index}; {_totalCreated} created, {_actors.Count} active");
    }

    private void Reject(Request request, string reason)
    {
        ReleaseRequestAsset(request);
        request.Status = SpawnStatus.Rejected;
        _log($"em{request.ModelId:x4} spawn rejected ({reason})");
    }

    private void StopRequests(nint context, bool allowBlocking = false)
    {
        foreach (var request in _requests.Values)
            if (request.Context == context) ReleaseRequestAsset(request, allowBlocking);
        _requests.Clear();
        RefreshBossBehaviorSnapshot();
    }

    private bool TryAssetSlots(nint asset, out nint ready, out nint release)
    {
        ready = release = 0;
        return ReadMemory(asset, out nint table) && _symbols.IsVtable(table) && ReadMemory(table + 0x10, out ready) &&
            ReadMemory(table + 0x68, out release) && _symbols.IsCode(ready) && _symbols.IsCode(release);
    }

    private void ReleaseRequestAsset(Request request, bool allowBlocking = false)
    {
        var asset = request.Asset;
        request.Asset = 0;
        ReleaseAssetSafely(asset, allowBlocking, $"ObjRead for em{request.ModelId:x4}");
    }

    private bool ActorMatches(Enemy enemy) => Live(enemy.Handle) &&
        ReadMemory(enemy.Handle.Object + ObjectBehavior, out nint current) && current == enemy.Behavior &&
        ReadMemory(current, out nint vtable) && vtable == enemy.Vtable &&
        ReadMemory(current + ExHp, out nint hpTable) && hpTable == enemy.HealthVtable;

    private void PruneActors()
    {
        _pruneSnapshotValid = false;
        if (_actors.Count == 0 || !TryEntityTable(out var objects, out var generations, out var capacity)) return;
        var count = (int)capacity;
        if (_pruneObjects.Length < count)
        {
            _pruneObjects = new nint[count];
            _pruneGens = new nint[count];
        }
        if (!ReadArray(objects, _pruneObjects, count) || !ReadArray(generations, _pruneGens, count)) return;
        _pruneCapacity = capacity;
        _pruneSnapshotValid = true;

        _invalid.Clear();
        foreach (var (key, enemy) in _actors)
        {
            var idx = enemy.Handle.Index;
            var live = idx != 0 && idx <= capacity &&
                _pruneObjects[idx - 1] == enemy.Handle.Object &&
                _pruneGens[idx - 1] == enemy.Handle.Generation &&
                _pruneObjects[idx - 1] != 0;
            if (!live) _invalid.Add(key);
        }
        bool bossRemoved = false;
        foreach (var key in _invalid)
        {
            if (_actors.Remove(key, out var removed))
            {
                nint hp = removed.Behavior + ExHp;
                if (_gatekeeperExposures.TryGetValue(hp, out var exposure) && exposure.Handle == removed.Handle)
                    _gatekeeperExposures.TryRemove(hp, out _);
                if (_roster.TryGetValue(removed.ModelId, out var entry) && entry.IsBoss)
                    bossRemoved = true;
            }
            _totalRetired++;
            if (_totalRetired % 50 == 0) _log($"{_totalRetired} Survivor-owned handles retired; {_actors.Count} active");
        }
        if (bossRemoved) RefreshBossBehaviorSnapshot();
    }

    private void RefreshBossBehaviorSnapshot()
    {
        Span<nint> bosses = stackalloc nint[24];
        var len = 0;
        bool hasVersa = false;
        nint ownerCtx = ActiveOwnerContext;
        foreach (var enemy in _actors.Values)
        {
            if (enemy.Context != ownerCtx || enemy.Behavior == 0) continue;
            if (enemy.ModelId == 0x7600) hasVersa = true;
            if (enemy.RetireAt != 0) continue;
            if (_roster.TryGetValue(enemy.ModelId, out var entry) && entry.IsBoss && len < bosses.Length)
                bosses[len++] = enemy.Behavior;
        }
        if (!hasVersa)
        {
            foreach (var req in _requests.Values)
                if (req.Context == ownerCtx && req.ModelId == 0x7600) { hasVersa = true; break; }
        }
        _em7600Present = hasVersa;
        Volatile.Write(ref _bossBehaviorPtrs, len == 0 ? [] : bosses[..len].ToArray());
    }

    private void PumpRetirement(nint context, bool frozen)
    {
        if (frozen) return;
        var now = Stopwatch.GetTimestamp();
        var retiredThisFrame = 0;
        foreach (var enemy in _actors.Values)
        {
            if (enemy.Context != context || enemy.RetireAt == 0 || now < enemy.RetireAt || !Live(enemy.Handle)) continue;
            enemy.RetirementAttempts++;
            var backoff = enemy.RetirementAttempts <= FastRetirementAttempts
                ? Stopwatch.Frequency / 2
                : Stopwatch.Frequency * 3;
            enemy.RetireAt = now + backoff;
            ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(enemy.Handle.Object);
            if (enemy.RetirementAttempts == FastRetirementAttempts && Live(enemy.Handle))
                _log($"handle {enemy.Handle.Index} retained after {FastRetirementAttempts} retirement requests; retrying every 3s");
            if (++retiredThisFrame >= MaxRetirementsPerFrame)
                break;
        }
    }

    private bool Live(EntityHandle handle) => handle.Index != 0 && handle.Object != 0 &&
        TryEntityTable(out var objects, out var generations, out var capacity) &&
        TryMatch(handle, objects, generations, capacity, out var valid) && valid;

    private bool TryEntityTable(out nint objects, out nint generations, out uint capacity)
    {
        objects = generations = 0;
        capacity = 0;
        var header = stackalloc nint[6]; // table+0x20: objects, capacity, ..., generations at +0x48
        if (!ReadMemory(_symbols.EntityTable, out nint table) || !ReadBlock(table + 0x20, header, 6 * sizeof(nint))) return false;
        objects = header[0];
        capacity = *(uint*)(header + 1);
        generations = header[5];
        return capacity is > 0 and <= 1 << 20 && (nuint)objects > 0x10000 && (nuint)generations > 0x10000;
    }

    private static bool TryMatch(EntityHandle handle, nint objects, nint generations, uint capacity, out bool live)
    {
        live = false;
        if (handle.Index == 0 || handle.Index > capacity) return true;
        var offset = (int)((handle.Index - 1) * 8);
        if (!ReadMemory(objects + offset, out nint obj) || !ReadMemory(generations + offset, out nint generation)) return false;
        live = obj == handle.Object && generation == handle.Generation && obj != 0;
        return true;
    }

    private bool CanCreateObject()
    {
        if (!ReadMemory(_symbols.ObjectManager + 0x218, out byte closed) || closed != 0 ||
            !ReadMemory(_symbols.TlsIndex, out uint index) || index >= 64) return false;
        var info = stackalloc nint[6];
        return NtQueryInformationThread(-2, 0, info, 48, null) == 0 &&
            ReadMemory(info[1] + 0x58, out nint slots) && ReadMemory(slots + (int)index * 8, out nint block) &&
            ReadMemory(block + 0x1639, out byte allowed) && allowed != 0;
    }
}
