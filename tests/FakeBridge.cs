using System.Numerics;
using ChaosSurvivors;

internal sealed class FakeBridge : IGameBridge
{
    private static readonly Vector3 Center = new(0, 0, 10);
    private readonly Dictionary<ActorKey, Actor> _actors = new();
    private readonly Dictionary<int, int> _pending = new();
    private readonly Queue<HudCommand> _nativeConfluxCommands = new();
    private readonly Dictionary<int, FakeChest> _chests = new();
    private readonly Dictionary<int, FakeXpShard> _xpShards = new();
    private readonly Dictionary<int, FakeSierokarte> _sierokartes = new();
    private readonly Dictionary<int, FakeSierokarte> _historiaths = new();
    private readonly Dictionary<int, FakeSierokarte> _rolans = new();
    private readonly Queue<CombatEvent> _combatEvents = new();
    private readonly Queue<int> _bulwarkGuardProcs = new();
    private RolanDefenseLedger? _rolanDefense;
    private readonly PartyMemberRuntimeMods[] _memberMods = new PartyMemberRuntimeMods[4];
    private int _generation;
    private int _frameCount;
    private int _nextChestId;
    private int _nextXpShardId;
    private int _nextSieroId;
    private int _nextHistoriathId;
    private int _nextRolanId;

    public bool HasPhysicalTreasureChests { get; set; }
    public bool FailPhysicalChestSpawn { get; set; }
    public int PhysicalChestsSpawned { get; private set; }
    public int PhysicalChestsOpened { get; private set; }
    public int PhysicalChestsRetired { get; private set; }
    public bool HasPhysicalXpShards { get; set; }
    public bool FailPhysicalXpShard { get; set; }
    public int PhysicalXpShardsSpawned { get; private set; }
    public int PhysicalXpShardsUpdated { get; private set; }
    public int PhysicalXpShardsRetired { get; private set; }
    public bool HasPhysicalSierokarte { get; set; }
    public int SierokarteSpawned { get; private set; }
    public int SierokarteRetired { get; private set; }
    public Vector3? ActiveSierokartePosition => _sierokartes.Values.Select(s => (Vector3?)s.Position).FirstOrDefault();
    public bool HasPhysicalHistoriath { get; set; }
    public int HistoriathSpawned { get; private set; }
    public int HistoriathRetired { get; private set; }
    public Vector3? ActiveHistoriathPosition => _historiaths.Values.Select(s => (Vector3?)s.Position).FirstOrDefault();
    public bool HasPhysicalRolan { get; set; }
    public int RolanSpawned { get; private set; }
    public int RolanRetired { get; private set; }
    public Vector3? ActiveRolanPosition => _rolans.Values.Select(s => (Vector3?)s.Position).FirstOrDefault();
    public Dictionary<ActorKey, EnemyVulnerabilityBucket> VulnerabilityBuckets { get; } = new();
    public bool SummonActive { get; set; }
    public PartyMemberRuntimeMods[] LastMemberMods => _memberMods;
    public string? GameDirectory { get; set; }
    public long NativeRupies { get; set; } = 66_000_000;
    public bool HasNativeRupies { get; set; } = true;
    public long NativeMsp { get; set; } = 150_000;
    public bool HasNativeMsp { get; set; } = true;
    public bool FailNativeGrants { get; set; }
    public Dictionary<uint, int> ItemStock { get; } = new();
    public Dictionary<uint, int> ItemMaxStock { get; } = new();
    public List<(int Slot, float Fraction)> PartyHeals { get; } = new();
    public float SummonGaugeBonusAdded { get; private set; }
    public PartyMemberInfo[]? PartyMembers { get; set; }
    public bool GreenPotionsFull { get; set; }
    public int GreenPotionsGranted { get; private set; }

    public bool InQuest { get; set; } = true;
    public bool IsTraining { get; set; }
    public bool TrainingSandboxActive { get; private set; }
    public bool TrainingCameraZoom { get; private set; }
    public bool HasTrainingDummy { get; set; } = true;
    public ActorKey TrainingDummyKey { get; } = new(0x2700, 1);
    public Vector3 TrainingDummyPosition { get; set; } = new(4f, 12.5f, 16f);
    public int TrainingDummyDamageCount { get; private set; }
    public (int Slot, float Fraction)? LastSetPartyHpFraction { get; private set; }
    public bool Ready { get; set; } = true;
    public bool BlockCombat { get; set; }
    public bool NativeMenuOpen { get; set; }
    public bool PermanentDefeat { get; set; }
    public bool InTown { get; set; }
    public int PartyCount { get; set; } = 1;
    public bool CanPause { get; set; } = true;
    public bool CanDamage { get; set; } = true;
    public bool CanUseNativeConfluxUi { get; set; }
    public bool NativeConfluxAcceptOpen { get; set; } = true;
    public bool ClearAccepted { get; set; } = true;
    public bool WaitForever { get; set; }
    public bool ReportLogicalCombatDuringPause { get; set; }
    public bool Paused { get; private set; }
    public bool NaturalKills { get; set; } = true;
    public bool HoldBosses { get; set; }
    public int Attack { get; set; } = 150;
    public PlayerBuildStats Build { get; set; }
    public int ClearCalls { get; private set; }
    public int PauseAcquires { get; private set; }
    public int PauseReleases { get; private set; }
    public int RetireCalls { get; private set; }
    public int DamageCalls { get; private set; }
    public bool RefuseDamage { get; set; }
    public int RefusedDamageCalls { get; private set; }
    public List<int> DamageAmounts { get; } = new();
    public Dictionary<ActorKey, int> GatekeeperStacks { get; } = new();
    public bool NativeDamageNumbers { get; set; }
    public int CancelCalls { get; private set; }
    public int PartyPassiveCalls { get; private set; }
    public PartyPassiveStats LastPartyPassives { get; private set; }
    public bool NativeConfluxOpen { get; private set; }
    public int NativeConfluxOpens { get; private set; }
    public int NativeConfluxCloses { get; private set; }
    public int NativeConfluxOfferId { get; private set; }
    public UpgradeCard[] LastNativeConfluxCards { get; private set; } = [];
    public int Pending => _pending.Count;
    public int Actors => _actors.Count;
    public int MaxAllocated { get; private set; }
    public int MaxBosses { get; private set; }
    public List<(int Id, int Model, int Level, float Scale, int Frame)> Spawned { get; } = new();
    public List<(int Id, int Model)> SpawnCalls { get; } = new();
    public List<(ActorKey Actor, int StatusId, float Seconds)> StatusCalls { get; } = new();
    public List<(MarkerKind Spell, float Radius, float AttackRate, int Level)> SpellEffects { get; } = new();
    public List<string> UiSounds { get; } = new();
    public List<(MarkerKind Kind, int Tier, Vector3 Position)> SpellSounds { get; } = new();
    public List<Vector3> EffectPositions { get; } = new();
    public List<SpellVisualTicket> VisualTickets { get; } = new();
    public bool DelayVisualStart { get; set; }
    public bool SummonsRefreshed { get; set; }
    public Vector3 PlayerPosition { get; set; } = Center;

    public GameFrame Frame => new(
        InQuest,
        Ready,
        (InQuest || (IsTraining && TrainingSandboxActive)) && Ready && !BlockCombat && !PermanentDefeat && (!Paused || ReportLogicalCombatDuringPause),
        PermanentDefeat,
        PlayerPosition,
        Attack,
        PartyCount,
        InTown,
        Build: Build,
        SummonsRefreshed: SummonsRefreshed,
        PartyMembers: PartyMembers,
        NativeRupies: NativeRupies,
        HasNativeRupies: HasNativeRupies,
        LocationName: IsTraining ? "Grandcypher Deck" : "",
        IsTraining: IsTraining,
        SummonActive: SummonActive,
        NativeMsp: NativeMsp,
        HasNativeMsp: HasNativeMsp,
        NativeMenuOpen: NativeMenuOpen);

    public void QueueCombatEvent(CombatEvent ev) => _combatEvents.Enqueue(ev);
    public void QueueBulwarkGuardProc(int slot) => _bulwarkGuardProcs.Enqueue(slot);

    public int SimulateIncomingDamage(int slot, int rawDamage, bool forceBulwarkProc = false)
    {
        if ((uint)slot >= (uint)_memberMods.Length || rawDamage <= 0) return rawDamage;
        var defense = Volatile.Read(ref _rolanDefense);
        var mod = _memberMods[slot];
        float mult = Math.Clamp(1f - Math.Clamp(mod.IncomingDamageReductionFraction, 0f, 0.50f), 0.35f, 1f);
        if (forceBulwarkProc && mod.BulwarkChancePercent > 0f && mod.BulwarkReductionFraction > 0f)
        {
            mult = Math.Max(0.35f, mult * Math.Clamp(1f - Math.Clamp(mod.BulwarkReductionFraction, 0f, 0.50f), 0.35f, 1f));
            _bulwarkGuardProcs.Enqueue(slot);
        }
        int afterDr = Math.Max(1, (int)MathF.Round(rawDamage * mult));
        if (defense is null) return afterDr;
        afterDr -= defense.Absorb(slot, afterDr, PlayerPosition);
        if (afterDr > 0 && PartyMembers is not null && slot < PartyMembers.Length &&
            PartyMembers[slot].HitPoints > 0 && afterDr >= PartyMembers[slot].HitPoints &&
            defense.TrySave(slot, afterDr, PartyMembers[slot].Position))
        {
            var m = PartyMembers[slot];
            long targetHp = Math.Max(1L, (long)Math.Round(m.MaxHitPoints * 0.35));
            PartyMembers[slot] = m with { HitPoints = Math.Max(m.HitPoints, targetHp) };
            return 0;
        }
        return afterDr;
    }

    public void QueueNativeConfluxCommand(HudCommand command) => _nativeConfluxCommands.Enqueue(command);

    public void Advance()
    {
        _frameCount++;
        foreach (var (key, actor) in _actors.ToArray())
        {
            if (actor.Retirement > 0)
            {
                if (--actor.Retirement == 0)
                    _actors.Remove(key);
                continue;
            }
            if (!Frame.CombatAllowed || Paused)
                continue;
            actor.Age++;
            if (actor.Age >= 3)
                actor.Position = Center + new Vector3(1, 0, 1);
            if (NaturalKills && actor.Age >= (IsBoss(actor.Model) ? 35 : 12) && !(HoldBosses && IsBoss(actor.Model)))
                actor.HitPoints = 0;
        }
    }

    public void KillAll() => KillWhere(static _ => true);
    public void KillBosses() => KillWhere(IsBoss);

    private void KillWhere(Func<int, bool> matches)
    {
        foreach (var actor in _actors.Values)
        {
            if (matches(actor.Model))
                actor.HitPoints = 0;
        }
    }

    public SpawnStatus Spawn(int requestId, int modelId, Vector3 position, int level, float healthScale, out ActorKey actor)
    {
        if (!Frame.CombatAllowed || Paused)
            throw new InvalidOperationException("Spawn attempted outside active combat.");
        SpawnCalls.Add((requestId, modelId));
        int polls = _pending.TryGetValue(requestId, out var existing) ? existing + 1 : 1;
        _pending[requestId] = polls;
        MaxAllocated = Math.Max(MaxAllocated, _pending.Count + _actors.Count);
        actor = default;
        if (WaitForever || polls < 2)
            return SpawnStatus.Waiting;
        _pending.Remove(requestId);
        actor = new ActorKey(++_generation, _generation);
        _actors.Add(actor, new Actor(modelId, position, IsBoss(modelId) ? 10_000 : 250));
        MaxBosses = Math.Max(MaxBosses, _actors.Values.Count(inWorld => IsBoss(inWorld.Model)));
        Spawned.Add((requestId, modelId, level, healthScale, _frameCount));
        return SpawnStatus.Spawned;
    }

    public void CancelSpawn(int requestId)
    {
        _pending.Remove(requestId);
        CancelCalls++;
    }

    public void MoveActor(ActorKey actor, Vector3 position) => _actors[actor].Position = position;

    public void SetActorHitPoints(ActorKey actor, long hp) => _actors[actor].HitPoints = Math.Max(0, hp);

    public bool TryRead(ActorKey actor, out ActorSample sample)
    {
        if (IsTraining && TrainingSandboxActive && HasTrainingDummy && actor == TrainingDummyKey)
        {
            sample = new ActorSample(TrainingDummyPosition, 999_999_999, 999_999_999);
            return true;
        }
        if (_actors.TryGetValue(actor, out var found))
        {
            sample = new ActorSample(found.Position, found.HitPoints, found.MaxHitPoints);
            return true;
        }
        sample = default;
        return false;
    }

    public void Retire(ActorKey actor)
    {
        RetireCalls++;
        if (_actors.TryGetValue(actor, out var found) && found.Retirement == 0)
            found.Retirement = 4;
    }

    public bool SetUpgradePause(bool paused)
    {
        if (paused && !CanPause)
            return false;
        Paused = paused;
        if (paused)
            PauseAcquires++;
        else
            PauseReleases++;
        return true;
    }

    public bool Damage(ActorKey actor, int amount, out int dealt, out bool nativeNumber)
    {
        nativeNumber = NativeDamageNumbers;
        dealt = 0;
        if (!Frame.CombatAllowed || Paused || !CanDamage || amount <= 0)
            throw new InvalidOperationException("Damage attempted against an ineligible actor or during pause.");
        if (RefuseDamage)
        {
            RefusedDamageCalls++;
            nativeNumber = false;
            return false;
        }
        if (VulnerabilityBuckets.TryGetValue(actor, out var bucket))
            amount = (int)bucket.ScaleDamageAt((uint)amount, Math.Max(1, _frameCount));
        else
            amount = (int)GatekeeperExposure.ScaleDamage((uint)amount, GatekeeperStacks.GetValueOrDefault(actor));
        if (IsTraining && TrainingSandboxActive && HasTrainingDummy && actor == TrainingDummyKey)
        {
            DamageCalls++;
            TrainingDummyDamageCount++;
            DamageAmounts.Add(amount);
            dealt = amount;
            return true;
        }
        if (!_actors.TryGetValue(actor, out var target) || target.Retirement > 0 || target.HitPoints <= 0)
            throw new InvalidOperationException("Damage attempted against an ineligible actor or during pause.");
        DamageCalls++;
        DamageAmounts.Add(amount);
        dealt = (int)Math.Min(target.HitPoints, amount);
        target.HitPoints = Math.Max(0, target.HitPoints - amount);
        return true;
    }

    public void AddGatekeeperExposure(ActorKey actor)
    {
        GatekeeperStacks[actor] = Math.Min(GatekeeperStacks.GetValueOrDefault(actor) + 1, GatekeeperExposure.MaxStacks);
        if (!VulnerabilityBuckets.TryGetValue(actor, out var b))
            VulnerabilityBuckets[actor] = b = new EnemyVulnerabilityBucket();
        b.AddGatekeeperHit(Math.Max(1, _frameCount), RunDirector.TicksPerSecond);
    }

    public void AddEnemyVulnerability(ActorKey actor, int sourceId, int percentPerStack, int maxStacks, float durationSeconds, float icdSeconds)
    {
        if (!VulnerabilityBuckets.TryGetValue(actor, out var b))
            VulnerabilityBuckets[actor] = b = new EnemyVulnerabilityBucket();
        b.AddVulnerabilityHit(sourceId, percentPerStack, maxStacks, durationSeconds, icdSeconds, Math.Max(1, _frameCount), RunDirector.TicksPerSecond);
    }

    public bool StageBgmReady { get; set; } = true;
    public bool FailStageBgmPlay { get; set; }
    public HashSet<string> FailStageBgmEvents { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? LastStageBgmOverride { get; private set; }
    public List<string> PlayedStageBgms { get; } = [];
    public List<string> StageBgmPlayAttempts { get; } = [];
    public int TownBgmRestores { get; private set; }
    public void SetStageBgmOverride(string? eventName) => LastStageBgmOverride = eventName;
    public bool PlayStageBgm(string eventName)
    {
        StageBgmPlayAttempts.Add(eventName);
        if (!StageBgmReady || string.IsNullOrWhiteSpace(eventName) || FailStageBgmPlay || FailStageBgmEvents.Contains(eventName)) return false;
        PlayedStageBgms.Add(eventName);
        return true;
    }
    public void RestoreTownBgm() => TownBgmRestores++;

    public void ApplyStatus(ActorKey actor, int statusId, float seconds)
    {
        if (!Frame.CombatAllowed || Paused)
            throw new InvalidOperationException("Status applied outside active combat.");
        StatusCalls.Add((actor, statusId, seconds));
    }

    public bool SupportsNativePlayerStatuses { get; set; } = true;
    public List<(int Slot, NativePlayerStatusKind Status, float Duration, float Value)> PartyStatusCalls { get; } = new();
    public List<(int Slot, NativePlayerStatusKind Status)> PartyStatusClears { get; } = new();
    public Dictionary<(int Slot, NativePlayerStatusKind Status), (float Duration, float Value)> ActivePartyStatuses { get; } = new();
    public List<(int Slot, int StatusId, float Duration, int Stacks, int MaxStacks, bool IsStackable, float Value)> UniquePartyStatusCalls { get; } = new();
    public List<(int Slot, int StatusId)> UniquePartyStatusClears { get; } = new();
    public Dictionary<(int Slot, int StatusId), (float Duration, int Stacks, int MaxStacks, bool IsStackable, float Value)> ActiveUniquePartyStatuses { get; } = new();

    public void ApplyPartyStatus(int partySlot, NativePlayerStatusKind status, float durationSeconds, float value = 0f)
    {
        if (!SupportsNativePlayerStatuses) return;
        PartyStatusCalls.Add((partySlot, status, durationSeconds, value));
        ActivePartyStatuses[(partySlot, status)] = (durationSeconds, value);
    }

    public void ClearPartyStatus(int partySlot, NativePlayerStatusKind status)
    {
        if (!SupportsNativePlayerStatuses) return;
        PartyStatusClears.Add((partySlot, status));
        ActivePartyStatuses.Remove((partySlot, status));
    }

    public void ApplyPartyUniqueStatus(int partySlot, int statusId, float durationSeconds, int stacks, int maxStacks, bool isStackable, float value = 0f)
    {
        if (!SupportsNativePlayerStatuses) return;
        UniquePartyStatusCalls.Add((partySlot, statusId, durationSeconds, stacks, maxStacks, isStackable, value));
        ActiveUniquePartyStatuses[(partySlot, statusId)] = (durationSeconds, stacks, maxStacks, isStackable, value);
    }

    public void ClearPartyUniqueStatus(int partySlot, int statusId)
    {
        if (!SupportsNativePlayerStatuses) return;
        UniquePartyStatusClears.Add((partySlot, statusId));
        ActiveUniquePartyStatuses.Remove((partySlot, statusId));
    }

    public bool EffectLimitReached { get; set; }

    public SpellVisualTicket SpawnSpellEffect(MarkerKind spell, Vector3 position, float radius, float attackRate, int level, bool playSound = true)
    {
        if (!Frame.CombatAllowed || Paused)
            throw new InvalidOperationException("Spell effect spawned outside active combat.");
        if (EffectLimitReached)
        {
            var unavailable = new SpellVisualTicket { State = SpellVisualState.Unavailable };
            VisualTickets.Add(unavailable);
            return unavailable;
        }
        SpellEffects.Add((spell, radius, attackRate, level));
        EffectPositions.Add(position);
        if (playSound) SpellSounds.Add((spell, level, position));
        var ticket = new SpellVisualTicket { State = DelayVisualStart ? SpellVisualState.Pending : SpellVisualState.Started };
        VisualTickets.Add(ticket);
        return ticket;
    }

    public void ApplyPartyPassives(PartyPassiveStats stats, double dtSeconds)
    {
        if (!Frame.CombatAllowed || Paused || dtSeconds <= 0)
            throw new InvalidOperationException("Party passives applied outside active combat.");
        PartyPassiveCalls++;
        LastPartyPassives = stats;
    }

    public void PlayUiSound(string soundName) => UiSounds.Add(soundName);
    public List<double?> QuestClockSyncs { get; } = new();
    public void SyncQuestClock(double? remainingSeconds) => QuestClockSyncs.Add(remainingSeconds);

    public bool TryOpenNativeConfluxOffer(int offerId, UpgradeCard[] cards, int rerolls)
    {
        NativeConfluxOpens++;
        if (!CanUseNativeConfluxUi || !NativeConfluxAcceptOpen || cards.Length < 3)
            return false;
        NativeConfluxOpen = true;
        NativeConfluxOfferId = offerId;
        LastNativeConfluxCards = cards;
        return true;
    }

    public bool TryPollNativeConfluxCommand(out HudCommand command)
    {
        if (NativeConfluxOpen && _nativeConfluxCommands.TryDequeue(out command))
            return true;
        command = default;
        return false;
    }

    public void CloseNativeConfluxOffer()
    {
        NativeConfluxCloses++;
        NativeConfluxOpen = false;
        _nativeConfluxCommands.Clear();
    }

    public bool TryClear()
    {
        ClearCalls++;
        if (ClearCalls == 1) QuestClockAtFirstClear = QuestClockSyncs.Count > 0 ? QuestClockSyncs[^1] : -1;
        return ClearAccepted;
    }

    /// <summary>The last quest-clock sync before the first native clear (null = authored limit restored).</summary>
    public double? QuestClockAtFirstClear { get; private set; } = -1;

    public bool TryProject(Vector3 position, out Vector2 normalized)
    {
        normalized = new Vector2(0.5f + position.X / 30, 0.5f - (position.Z - 10) / 30);
        return true;
    }

    public int SpawnTreasureChest(Vector3 position)
    {
        if (!HasPhysicalTreasureChests) return 0;
        var id = ++_nextChestId;
        PhysicalChestsSpawned++;
        const float maxChestRadius = 56.5f;
        var dx = position.X;
        var dz = position.Z;
        var distSq = dx * dx + dz * dz;
        if (distSq > maxChestRadius * maxChestRadius)
        {
            var scale = maxChestRadius / MathF.Sqrt(distSq);
            dx *= scale;
            dz *= scale;
        }
        var floorPos = new Vector3(dx, 0f, dz);
        _chests[id] = new FakeChest(floorPos, FailPhysicalChestSpawn ? TreasureChestVisualState.Unavailable : TreasureChestVisualState.Ready);
        return id;
    }

    public bool TryGetTreasureChestPosition(int chestId, out Vector3 position)
    {
        if (_chests.TryGetValue(chestId, out var c))
        {
            position = c.Position;
            return true;
        }
        position = default;
        return false;
    }

    public TreasureChestVisualState GetTreasureChestState(int chestId) =>
        _chests.TryGetValue(chestId, out var c) ? c.State : TreasureChestVisualState.Unavailable;

    public bool OpenTreasureChest(int chestId)
    {
        if (!_chests.TryGetValue(chestId, out var c) || c.State != TreasureChestVisualState.Ready)
            return false;
        c.State = TreasureChestVisualState.Opening;
        PhysicalChestsOpened++;
        return true;
    }

    public void RetireTreasureChest(int chestId)
    {
        if (_chests.Remove(chestId))
            PhysicalChestsRetired++;
    }

    public bool TryGrantGreenPotion(int count = 1)
    {
        if (GreenPotionsFull || count <= 0) return false;
        GreenPotionsGranted += count;
        return true;
    }

    public int SpawnXpShard(Vector3 position, int experience)
    {
        if (!HasPhysicalXpShards) return 0;
        int id = ++_nextXpShardId;
        PhysicalXpShardsSpawned++;
        _xpShards[id] = new FakeXpShard(position, experience, !FailPhysicalXpShard);
        return id;
    }

    public void UpdateXpShard(int shardId, Vector3 position, int experience)
    {
        if (_xpShards.TryGetValue(shardId, out var s))
        {
            s.Position = position;
            s.Experience = experience;
            PhysicalXpShardsUpdated++;
        }
    }

    public bool IsXpShardReady(int shardId) =>
        _xpShards.TryGetValue(shardId, out var s) && s.Ready;

    public void RetireXpShard(int shardId)
    {
        if (_xpShards.Remove(shardId))
            PhysicalXpShardsRetired++;
    }

    public int SpawnSierokarte(Vector3 position)
    {
        if (!HasPhysicalSierokarte) return 0;
        int id = ++_nextSieroId;
        SierokarteSpawned++;
        _sierokartes[id] = new FakeSierokarte(position);
        return id;
    }

    public bool TryGetSierokartePosition(int merchantId, out Vector3 position)
    {
        if (_sierokartes.TryGetValue(merchantId, out var s)) { position = s.Position; return true; }
        position = default;
        return false;
    }

    public bool IsSierokarteReady(int merchantId) => _sierokartes.ContainsKey(merchantId);

    public void RetireSierokarte(int merchantId)
    {
        if (_sierokartes.Remove(merchantId))
            SierokarteRetired++;
    }

    public int SpawnHistoriath(Vector3 position)
    {
        if (!HasPhysicalHistoriath) return 0;
        int id = ++_nextHistoriathId;
        HistoriathSpawned++;
        _historiaths[id] = new FakeSierokarte(position);
        return id;
    }

    public bool TryGetHistoriathPosition(int npcId, out Vector3 position)
    {
        if (_historiaths.TryGetValue(npcId, out var h)) { position = h.Position; return true; }
        position = default;
        return false;
    }

    public bool IsHistoriathReady(int npcId) => _historiaths.ContainsKey(npcId);

    public void RetireHistoriath(int npcId)
    {
        if (_historiaths.Remove(npcId))
            HistoriathRetired++;
    }

    public int SpawnRolan(Vector3 position)
    {
        if (!HasPhysicalRolan) return 0;
        int id = ++_nextRolanId;
        RolanSpawned++;
        _rolans[id] = new FakeSierokarte(position);
        return id;
    }

    public bool TryGetRolanPosition(int beaconId, out Vector3 position)
    {
        if (_rolans.TryGetValue(beaconId, out var r)) { position = r.Position; return true; }
        position = default;
        return false;
    }

    public bool IsRolanReady(int beaconId) => _rolans.ContainsKey(beaconId);

    public void RetireRolan(int beaconId)
    {
        if (_rolans.Remove(beaconId))
            RolanRetired++;
    }

    public void BindRolanDefense(RolanDefenseLedger defense) => Volatile.Write(ref _rolanDefense, defense);

    public void SyncPartyMemberMods(ReadOnlySpan<PartyMemberRuntimeMods> mods, int currentTick = 0)
    {
        for (int i = 0; i < _memberMods.Length; i++)
            _memberMods[i] = i < mods.Length ? mods[i] : default;
    }

    public int DrainBulwarkGuardProcs(Span<int> partySlots)
    {
        int count = 0;
        while (count < partySlots.Length && _bulwarkGuardProcs.TryDequeue(out int slot))
            partySlots[count++] = slot;
        return count;
    }

    public long GetNativeRupies() => NativeRupies;

    public bool TrySpendNativeRupies(long cost)
    {
        if (!HasNativeRupies || cost <= 0 || NativeRupies < cost) return false;
        NativeRupies -= cost;
        return true;
    }

    public long GetNativeMsp() => NativeMsp;

    public bool TrySpendNativeMsp(long cost)
    {
        if (!HasNativeMsp || cost <= 0 || NativeMsp < cost) return false;
        NativeMsp -= cost;
        return true;
    }

    public bool TryGrantNativeRupies(int amount, out long newBalance)
    {
        newBalance = NativeRupies;
        if (FailNativeGrants || !HasNativeRupies || amount <= 0 || NativeRupies + amount > 999_999_999) return false;
        NativeRupies += amount;
        newBalance = NativeRupies;
        return true;
    }

    public bool TryGrantNativeMsp(int amount, out long newBalance)
    {
        newBalance = NativeMsp;
        if (FailNativeGrants || !HasNativeMsp || amount <= 0 || NativeMsp + amount > 9_999_999) return false;
        NativeMsp += amount;
        newBalance = NativeMsp;
        return true;
    }

    public bool TryGetNativeItemStock(uint itemId, out int owned, out int maxCount)
    {
        owned = ItemStock.GetValueOrDefault(itemId, 0);
        maxCount = ItemMaxStock.GetValueOrDefault(itemId, 999);
        return itemId != 0 && maxCount > 0;
    }

    public bool TryGrantNativeItem(uint itemId, int quantity, out int newOwned, out int maxCount)
    {
        newOwned = ItemStock.GetValueOrDefault(itemId, 0);
        maxCount = ItemMaxStock.GetValueOrDefault(itemId, 999);
        if (FailNativeGrants || itemId == 0 || quantity <= 0 || newOwned + quantity > maxCount) return false;
        newOwned += quantity;
        ItemStock[itemId] = newOwned;
        return true;
    }

    public bool TrySpendNativeItem(uint itemId, int quantity, out int newOwned)
    {
        newOwned = ItemStock.GetValueOrDefault(itemId, 0);
        if (FailNativeGrants || itemId == 0 || quantity <= 0 || newOwned < quantity) return false;
        newOwned -= quantity;
        ItemStock[itemId] = newOwned;
        return true;
    }

    public bool HealPartyMember(int partySlot, float maxHpFraction)
    {
        PartyHeals.Add((partySlot, maxHpFraction));
        return true;
    }

    public void AddSummonGaugeFraction(float stockFraction) => SummonGaugeBonusAdded += stockFraction;

    public int DrainCombatEvents(Span<CombatEvent> buffer)
    {
        int count = 0;
        while (count < buffer.Length && _combatEvents.TryDequeue(out var ev))
            buffer[count++] = ev;
        return count;
    }

    public bool SetTrainingSandboxActive(bool active)
    {
        if (active && (!IsTraining || InQuest)) return false;
        TrainingSandboxActive = active;
        if (!active) TrainingCameraZoom = false;
        return true;
    }

    public void SetTrainingCameraZoom(bool enabled) => TrainingCameraZoom = enabled && TrainingSandboxActive;

    public bool TryGetTrainingDummy(out ActorKey key, out Vector3 position)
    {
        if (IsTraining && TrainingSandboxActive && HasTrainingDummy)
        {
            key = TrainingDummyKey;
            position = TrainingDummyPosition;
            return true;
        }
        key = default;
        position = default;
        return false;
    }

    private readonly bool[] _tweyenMultilockPending = new bool[4];

    public void QueueTweyenMultilockCast(int partySlot)
    {
        if ((uint)partySlot < 4u) _tweyenMultilockPending[partySlot] = true;
    }

    public bool TryConsumeTweyenMultilockCast(int partySlot)
    {
        if ((uint)partySlot >= 4u || !_tweyenMultilockPending[partySlot]) return false;
        _tweyenMultilockPending[partySlot] = false;
        return true;
    }

    private readonly bool[] _ioMaxChargePending = new bool[4];
    public void QueueIoMaxChargeHit(int partySlot)
    {
        if ((uint)partySlot < 4u) _ioMaxChargePending[partySlot] = true;
    }
    public bool TryConsumeIoMaxChargeHit(int partySlot)
    {
        if ((uint)partySlot >= 4u || !_ioMaxChargePending[partySlot]) return false;
        _ioMaxChargePending[partySlot] = false;
        return true;
    }

    public int WagerAltarsSpawned { get; private set; }
    public int WagerAltarsRetired { get; private set; }
    private int _nextWagerAltarId;
    public List<UpgradeId> WarmedAttacks { get; } = [];
    public List<RuneId> WarmedRunes { get; } = [];
    public List<HeroMasteryKit> WarmedMasteryKits { get; } = [];
    public List<uint> WarmedVfxBanks { get; } = [];

    public void WarmupAttackVfx(UpgradeId upgrade) => WarmedAttacks.Add(upgrade);
    public void WarmupRuneVfx(RuneId rune) => WarmedRunes.Add(rune);
    public void WarmupMasteryVfx(HeroMasteryKit kit) => WarmedMasteryKits.Add(kit);
    public void WarmupVfxBank(uint objectId) => WarmedVfxBanks.Add(objectId);

    public Vector3? LastWagerAltarPosition { get; private set; }
    public int SpawnWagerAltar(Vector3 position) { WagerAltarsSpawned++; LastWagerAltarPosition = position; return ++_nextWagerAltarId; }
    public void RetireWagerAltar(int propId) { if (propId > 0) WagerAltarsRetired++; }

    public void InjectSandboxCombatEvent(int partySlot, CombatEventKind kind, bool isCrit, uint attackFlags = 0)
    {
        Vector3 target = HasTrainingDummy ? TrainingDummyPosition : PlayerPosition + new Vector3(0, 0, 3f);
        _combatEvents.Enqueue(new CombatEvent(partySlot, kind, PlayerPosition, target, 25000, isCrit || kind == CombatEventKind.CritHit, attackFlags));
    }

    public bool SetPartyMemberHpFraction(int partySlot, float fraction)
    {
        LastSetPartyHpFraction = (partySlot, fraction);
        if (PartyMembers is not null && (uint)partySlot < (uint)PartyMembers.Length)
        {
            var m = PartyMembers[partySlot];
            long nextHp = (long)Math.Max(1, Math.Round(m.MaxHitPoints * Math.Clamp(fraction, 0.05f, 1f)));
            PartyMembers[partySlot] = m with { HitPoints = nextHp };
            return true;
        }
        return true;
    }

    private sealed class FakeXpShard(Vector3 position, int experience, bool ready)
    {
        public Vector3 Position { get; set; } = position;
        public int Experience { get; set; } = experience;
        public bool Ready { get; } = ready;
    }

    private sealed class FakeSierokarte(Vector3 position)
    {
        public Vector3 Position { get; } = position;
    }

    private sealed class FakeChest(Vector3 position, TreasureChestVisualState state)
    {
        public Vector3 Position { get; } = position;
        public TreasureChestVisualState State { get; set; } = state;
    }

    public static bool IsBoss(int model) => model is
        0x0005 or 0x0102 or 0x0103 or 0x0500 or 0x0501 or 0x0502 or 0x0706 or
        0x1700 or 0x1800 or 0x2000 or 0x2100 or 0x3100 or
        0x2200 or 0x2300 or 0x2400 or 0x7200 or 0x7300 or
        0x7600 or 0x7700 or 0x8000 or 0x8100 or 0x8200 or 0x8300;

    private sealed class Actor(int model, Vector3 position, long hitPoints)
    {
        public int Model { get; } = model;
        public Vector3 Position = position;
        public long MaxHitPoints { get; } = hitPoints;
        public long HitPoints = hitPoints;
        public int Age;
        public int Retirement;
    }
}
