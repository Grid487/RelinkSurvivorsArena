using System.Numerics;
using System.Runtime.InteropServices;

namespace ChaosSurvivors;

internal readonly record struct LiveEnemy(ActorKey Key, Vector3 Position, bool IsBoss = false);
internal readonly record struct DefeatedEnemy(int Model, int BossSlot, Vector3 Position);

internal sealed class Encounters
{
    internal static readonly Vector3 ArenaCenter = new(0f, 0f, 10f);
    internal const float SafeRadius = 28f;

    internal const int FullRunTicks = RunDirector.DefaultDurationSeconds * RunDirector.TicksPerSecond;
    // Horde density reaches full EnemyLimit (300) at 3 minutes remaining (27:00 elapsed = 1620s).
    internal const int HordePeakTicks = (RunDirector.DefaultDurationSeconds - 180) * RunDirector.TicksPerSecond;
    // Custom enemy HP multiplier reaches 11.5x on top of natural level/base scaling at 1 minute remaining (29:00 elapsed = 1740s).
    internal const int CustomHpPeakTicks = (RunDirector.DefaultDurationSeconds - 60) * RunDirector.TicksPerSecond;
    internal const float MaxCustomHpMultiplier = 11.5f;
    internal const int BossIntervalSeconds = 240;
    private const int BossInterval = BossIntervalSeconds * RunDirector.TicksPerSecond;
    internal static int BossSlotCount => BossWeights.Length;
    private const int BossQueueLifetime = 150 * RunDirector.TicksPerSecond;
    private const int LoadTimeout = 10 * RunDirector.TicksPerSecond;
    private const int MaxConcurrentMobSpawns = 24;
    private const int MobRecycleAgeTicks = 25 * RunDirector.TicksPerSecond;
    private const float MobRecycleDistanceSquared = 38f * 38f;
    private const float MobPlayerProtectDistanceSquared = 20f * 20f;
    private const float MobOutOfBoundsRadiusSquared = (SafeRadius + 10f) * (SafeRadius + 10f);

    // 23 verified leak-free non-boss standard enemies (ZERO bosses or minibosses; verified vs enemy.tbl / quest_boss_param.tbl).
    internal static readonly int[] EarlyMobs = [0x0000, 0x0001, 0x0002, 0x0003, 0x0004, 0x0100, 0x0200, 0x0300, 0x0600];
    internal static readonly int[] MidMobs = [0x0101, 0x0201, 0x0400, 0x0800, 0x0801, 0x0802, 0x1000, 0x1002];
    internal static readonly int[] HighMobs = [0x0804, 0x0805, 0x1001, 0x1003, 0x1004, 0x1005];
    internal static readonly int[] EliteMobs = [0x0101, 0x0400, 0x0804, 0x0805, 0x1003, 0x1004, 0x1005];

    // 3 verified leak-free non-boss minibosses (isBoss: false in enemy.tbl) appearing at low weight alongside trash hordes.
    internal static readonly int[] MiniBosses = [0x0701, 0x0705, 0x2600]; // Cyaegha, Ahriman, Cobra

    // All 5 special Slimes (isBoss: false in enemy.tbl) appearing at a small 3% rare-roll rate across the run:
    // Silverslime 40%, Goldslime 35%, King Silverslime 10%, King Goldslime 10%, Prismatic Slime 5%.
    internal static readonly int[] RareSlimes = [0x0601, 0x0602, 0x0603, 0x0604, 0x0605];
    internal const int RareSlimeChancePct = 3;
    internal const int MiniBossEarlyChancePct = 0;  // 0-5 min
    internal const int MiniBossMidChancePct = 4;    // 5-12 min
    internal const int MiniBossHighChancePct = 6;   // 12-21 min
    internal const int MiniBossLateChancePct = 8;   // 21-30 min

    // 23 verified p701-safe bosses across 4 escalating tiers (0x8000 spawns as the Seofon & Tweyen duo with 0x8100).
    internal static readonly int[] EarlyBosses = [0x0005, 0x0102, 0x0500, 0x0501, 0x0502, 0x0706];
    internal static readonly int[] MidBosses = [0x0103, 0x1700, 0x1800, 0x2000, 0x2100, 0x3100];
    internal static readonly int[] HighBosses = [0x2200, 0x2300, 0x2400, 0x7200, 0x7300];
    internal static readonly int[] EndgameBosses = [0x7600, 0x7700, 0x8000, 0x8200, 0x8300];

    // Time-weighted probability table (Early, Mid, High, Endgame; sums to 100) for boss slots 1..7 (04:00..28:00).
    private static readonly (int Early, int Mid, int High, int Endgame)[] BossWeights =
    [
        (80, 20, 0, 0),   // Slot 1 (04:00, Lv.250)
        (50, 40, 10, 0),  // Slot 2 (08:00, Lv.275)
        (25, 45, 25, 5),  // Slot 3 (12:00, Lv.300)
        (10, 35, 35, 20), // Slot 4 (16:00, Lv.325)
        (0, 20, 40, 40),  // Slot 5 (20:00, Lv.350)
        (0, 5, 25, 70),   // Slot 6 (24:00, Lv.375)
        (0, 0, 10, 90)    // Slot 7 (28:00, Lv.400)
    ];

    private readonly RunRandom _random;
    private readonly int _enemyLimit;
    private readonly int _bossLimit;
    private readonly Action<string> _log;
    private readonly Func<int> _newRequest;
    private readonly List<Actor> _actors;
    private readonly List<LiveEnemy> _live;
    private readonly List<DefeatedEnemy> _deaths;
    private readonly Queue<BossSlot> _bossQueue = new(BossWeights.Length);
    private readonly List<Request> _mobs = new(MaxConcurrentMobSpawns);
    private Request? _boss;
    private Request? _bossPartner;
    private int _mobDue;
    private int _bossDue;
    private int _nextSlot = 1;
    private int _lastBossModel;
    private int _mobFailures;
    private int _bossFailures;
    private int _bossPartnerFailures;
    private int _pendingPartnerModel;
    private int _pendingPartnerSlot;
    private int _spawned;
    private int _retired;
    private int _peakAllocated;
    private int _cursedExtraMobs;
    private int _cursedExpiresTick;
    private readonly float _difficultyHpMultiplier;
    private readonly int _pace;
    private readonly float _bossHpScale;
    private readonly float _mobHpScale;

    public Encounters(RunRandom random, int enemyLimit, int bossLimit, Func<int> newRequest, Action<string> log,
        float difficultyHpMultiplier = 1f, int pace = 1, float bossHpScale = 1f, float mobHpScale = 1f)
    {
        _random = random;
        _enemyLimit = enemyLimit;
        _bossLimit = bossLimit;
        _newRequest = newRequest;
        _log = log;
        _difficultyHpMultiplier = float.IsFinite(difficultyHpMultiplier) ? Math.Max(0.1f, difficultyHpMultiplier) : 1f;
        _pace = Math.Max(1, pace);
        _bossHpScale = bossHpScale;
        _mobHpScale = mobHpScale;
        _actors = new List<Actor>(enemyLimit);
        _live = new List<LiveEnemy>(enemyLimit);
        _deaths = new List<DefeatedEnemy>(enemyLimit);
    }

    public int Alive => _live.Count;
    public int BossesDefeated { get; private set; }
    public int LastBossTtkTicks { get; private set; }
    public long TotalBossTtkTicks { get; private set; }
    public int Bosses { get; private set; }
    public int Defeated { get; private set; }
    public int Recycled { get; private set; }
    public bool BossSpawnedThisTick { get; private set; }
    public int LastSpawnedBossModel { get; private set; }
    public int LastSpawnedBossPartnerModel { get; private set; }
    public int LastSpawnedBossLevel { get; private set; }
    public int LastSpawnedBossSlot { get; private set; }
    public int Allocated => _actors.Count + _mobs.Count + (_boss is null ? 0 : 1) + (_bossPartner is null ? 0 : 1);
    public ReadOnlySpan<LiveEnemy> Live => CollectionsMarshal.AsSpan(_live);
    public ReadOnlySpan<DefeatedEnemy> Deaths => CollectionsMarshal.AsSpan(_deaths);

    public static string BossName(int model) => model switch
    {
        0x0005 => "Goblin Warrior",
        0x0102 => "Gerasene",
        0x0103 => "Scarmiglione",
        0x0500 => "Quakadile",
        0x0501 => "Blizzadile",
        0x0502 => "Infernadile",
        0x0706 => "Nazarbonju",
        0x1700 => "Behemoth",
        0x1800 => "Ancient Dragon",
        0x2000 => "Gallanza",
        0x2100 => "Maglielle",
        0x3100 => "Pyet-A",
        0x2200 => "Id",
        0x2300 => "Dragonform Id",
        0x2400 => "Lilith",
        0x7200 => "Furycane",
        0x7300 => "Managarmr",
        0x7600 => "Bahamut Versa",
        0x7700 => "Lucilius",
        0x8000 => "Seofon",
        0x8100 => "Tweyen",
        0x8200 => "Beelzebub",
        0x8300 => "The World",
        _ => $"Em{model:x4}"
    };

    public void Observe(IGameBridge game) => Observe(game, new Vector3(float.NaN), 0);

    public void Observe(IGameBridge game, Vector3 playerPosition, int tick)
    {
        _live.Clear();
        _deaths.Clear();
        Bosses = 0;
        bool canRecycle = ValidPosition(playerPosition) && tick > 0;
        for (int i = 0; i < _actors.Count;)
        {
            var actor = _actors[i];
            if (!game.TryRead(actor.Key, out var sample))
            {
                _actors.RemoveAt(i);
                _retired++;
                continue;
            }
            i++;
            if (actor.Retiring)
                continue;
            var position = ValidPosition(sample.Position) ? sample.Position : actor.SpawnPosition;
            if (sample.HitPoints > 0)
            {
                if (canRecycle && actor.BossSlot == 0 && tick - actor.SpawnTick >= MobRecycleAgeTicks)
                {
                    float dx = position.X - ArenaCenter.X;
                    float dz = position.Z - ArenaCenter.Z;
                    float distToPlayerSq = Vector3.DistanceSquared(position, playerPosition);
                    bool fellOffArena = MathF.Abs(position.Y - ArenaCenter.Y) > 15f;
                    bool tooFarFromPlayer = distToPlayerSq > MobRecycleDistanceSquared;
                    // Guard horizontal OOB recycling near the player so mobs fighting on the p701 south
                    // arrival platform (0.18, 0, -35.54 -> 45.5m from ArenaCenter) do not pop out of existence.
                    bool outOfArenaStraggler = dx * dx + dz * dz > MobOutOfBoundsRadiusSquared &&
                        distToPlayerSq > MobPlayerProtectDistanceSquared;
                    if (fellOffArena || tooFarFromPlayer || outOfArenaStraggler)
                    {
                        _actors[i - 1] = actor with { Retiring = true };
                        Recycled++;
                        game.Retire(actor.Key);
                        continue;
                    }
                }
                _live.Add(new LiveEnemy(actor.Key, position, actor.BossSlot > 0 || Array.IndexOf(MiniBosses, actor.Model) >= 0));
                if (actor.BossSlot > 0)
                {
                    Bosses++;
                }
                continue;
            }
            _actors[i - 1] = actor with { Retiring = true };
            _deaths.Add(new DefeatedEnemy(actor.Model, actor.BossSlot, position));
            Defeated++;
            if (actor.BossSlot > 0)
            {
                BossesDefeated++;
                LastBossTtkTicks = tick - actor.SpawnTick;
                TotalBossTtkTicks += LastBossTtkTicks;
                _log($"boss defeated slot={actor.BossSlot} model=em{actor.Model:x4}");
            }
            game.Retire(actor.Key);
        }
    }

    public static float PartyHealthMultiplier(int partyCount) =>
        1f + 0.65f * Math.Max(0, partyCount - 1);

    internal const float BossHealthMultiplier = 2.3f;
    internal const float BossAttackMultiplier = 1.50f;

    public static double EnemyAttackScale(int level)
    {
        // Post-Rolan / Unlockables balance pass (-18% ATK ramp so FreshLockedSolo survives minutes 20-29 while keeping endgame lethal):
        var lvlOver = (double)Math.Max(0, level - 200);
        return 0.82 * (3.2 + lvlOver * 0.032 + lvlOver * lvlOver * 0.00050 + lvlOver * lvlOver * lvlOver * 0.0000142);
    }

    public static double EnemyAttackScale(int level, bool isBoss) =>
        EnemyAttackScale(level) * (isBoss ? BossAttackMultiplier : 1.0);

    public void Maintain(IGameBridge game, Vector3 player, int tick, int partyCount = 1)
    {
        BossSpawnedThisTick = false;
        LastSpawnedBossPartnerModel = 0;
        LastSpawnedBossSlot = 0;
        if (!ValidPosition(player))
            return;
        float partyHpMult = PartyHealthMultiplier(partyCount);
        if (_nextSlot <= BossWeights.Length && tick * _pace >= _nextSlot * BossInterval)
        {
            int model = PickBoss(_nextSlot);
            int partner = DuoPartner(model);
            _lastBossModel = model;
            _bossQueue.Enqueue(new BossSlot(_nextSlot, model, partner, tick + BossQueueLifetime / _pace));
            string partnerInfo = partner != 0 ? $" partner=em{partner:x4}" : string.Empty;
            _log($"boss queued slot={_nextSlot} model=em{model:x4}{partnerInfo} level={BossLevel(_nextSlot)} active={tick / RunDirector.TicksPerSecond}s");
            _nextSlot++;
        }
        MaintainBosses(game, player, tick, partyHpMult);
        MaintainMobs(game, player, tick, partyHpMult);
        _peakAllocated = Math.Max(_peakAllocated, Allocated);
    }

    private static int DuoPartner(int model) => model switch
    {
        0x8000 => 0x8100, // Seofon + Tweyen duo boss fight
        0x8100 => 0x8000, // Tweyen + Seofon duo boss fight
        _ => 0
    };

    private void MaintainBosses(IGameBridge game, Vector3 player, int tick, float partyHpMult)
    {
        if (_bossPartner is not null)
        {
            var partnerResult = StepRequest(game, ref _bossPartner, tick, isPartner: true);
            if (partnerResult == SpawnStatus.Rejected && ++_bossPartnerFailures < 3)
            {
                if (_bossPartner is null && _pendingPartnerModel != 0 && Allocated < _enemyLimit)
                    _bossPartner = NewRequest(_pendingPartnerModel, _pendingPartnerSlot, player, tick, partyHpMult, isDuo: true);
            }
            else if (partnerResult != SpawnStatus.Waiting)
            {
                _bossPartnerFailures = 0;
                _pendingPartnerModel = 0;
                _pendingPartnerSlot = 0;
            }
        }

        if (_bossQueue.TryPeek(out var expired) && tick >= expired.ExpiresAt)
        {
            Cancel(game, ref _boss);
            _bossQueue.Dequeue();
            _bossFailures = 0;
            _log($"boss slot expired slot={expired.Number} model=em{expired.Model:x4}");
        }
        if (!_bossQueue.TryPeek(out var next) || tick < _bossDue)
            return;
        if (_boss is null)
        {
            if (_actors.Count(actor => actor.BossSlot > 0) >= _bossLimit)
                return;
            // If the mob horde is sitting at full _enemyLimit, retire the farthest non-boss mob so stacked bosses
            // (including Seofon & Tweyen duo) are never blocked from spawning on schedule.
            int needed = next.PartnerModel != 0 ? 2 : 1;
            while (Allocated + needed > _enemyLimit && TryEvictFarthestMob(game, player)) { }
            if (Allocated >= _enemyLimit)
                return;
            _boss = NewRequest(next.Model, next.Number, player, tick, partyHpMult, isDuo: next.PartnerModel != 0);
        }
        _bossDue = tick + 2;
        var result = StepRequest(game, ref _boss, tick);
        if (result == SpawnStatus.Waiting)
            return;
        if (result == SpawnStatus.Rejected && ++_bossFailures < 3)
        {
            _bossDue = tick + RunDirector.TicksPerSecond;
            return;
        }
        _bossQueue.Dequeue();
        _bossFailures = 0;
        if (result == SpawnStatus.Spawned && next.PartnerModel != 0)
        {
            while (Allocated >= _enemyLimit && TryEvictFarthestMob(game, player)) { }
            if (Allocated >= _enemyLimit) return;
            LastSpawnedBossPartnerModel = next.PartnerModel;
            _pendingPartnerModel = next.PartnerModel;
            _pendingPartnerSlot = next.Number;
            _bossPartnerFailures = 0;
            _bossPartner = NewRequest(next.PartnerModel, next.Number, player, tick, partyHpMult, isDuo: true);
            var partnerInit = StepRequest(game, ref _bossPartner, tick, isPartner: true);
            if (partnerInit == SpawnStatus.Spawned)
            {
                _pendingPartnerModel = 0;
                _pendingPartnerSlot = 0;
            }
        }
        if (result == SpawnStatus.Rejected)
            _log($"boss slot skipped slot={next.Number} model=em{next.Model:x4} after three refusals");
    }

    private bool TryEvictFarthestMob(IGameBridge game, Vector3 player)
    {
        int bestIdx = -1;
        float bestDistSq = -1f;
        for (int i = 0; i < _actors.Count; i++)
        {
            var actor = _actors[i];
            if (actor.BossSlot != 0 || actor.Retiring) continue;
            var pos = game.TryRead(actor.Key, out var sample) && ValidPosition(sample.Position) ? sample.Position : actor.SpawnPosition;
            float distSq = Vector3.DistanceSquared(pos, player);
            if (distSq > bestDistSq)
            {
                bestDistSq = distSq;
                bestIdx = i;
            }
        }
        if (bestIdx < 0) return false;
        var victim = _actors[bestIdx];
        game.Retire(victim.Key);
        _actors.RemoveAt(bestIdx);
        Recycled++;
        return true;
    }

    public void TriggerCursedWave(int extraMobs, int expiresTick)
    {
        _cursedExtraMobs = Math.Max(0, extraMobs);
        _cursedExpiresTick = Math.Max(_cursedExpiresTick, expiresTick);
    }

    public int TargetMobsAt(int tick)
    {
        float densityProgress = Math.Clamp((tick * _pace) / (float)HordePeakTicks, 0f, 1f);
        int cap = _enemyLimit <= 24 ? Math.Max(1, _enemyLimit - _bossLimit) : _enemyLimit;
        int startTarget = _enemyLimit <= 24 ? Math.Min(cap, 8) : Math.Min(cap, 18);
        int target = startTarget + (int)MathF.Round((cap - startTarget) * MathF.Pow(densityProgress, 1.15f));
        if (tick < _cursedExpiresTick)
            target += _cursedExtraMobs;
        return Math.Min(cap, target);
    }

    private void MaintainMobs(IGameBridge game, Vector3 player, int tick, float partyHpMult)
    {
        float progress = Math.Clamp((tick * _pace) / (float)FullRunTicks, 0f, 1f);
        int target = TargetMobsAt(tick);
        int maxConcurrent = _enemyLimit <= 24 ? 1 : Math.Clamp(target / 12 + 3, 3, MaxConcurrentMobSpawns);

        bool backedOff = false;
        // Always step existing in-flight requests every tick so loading mobs resolve promptly and
        // never sit idle across a spawn delay; only NEW mob queuing is gated by _mobDue.
        for (int i = _mobs.Count - 1; i >= 0; i--)
        {
            Request? req = _mobs[i];
            var result = StepRequest(game, ref req, tick);
            if (result == SpawnStatus.Waiting)
                continue;
            _mobs.RemoveAt(i);
            if (result == SpawnStatus.Spawned)
            {
                _mobFailures = 0;
            }
            else if (result == SpawnStatus.Rejected && ++_mobFailures >= 3)
            {
                _log($"horde feed backing off for 15s at active={tick / RunDirector.TicksPerSecond}s");
                for (int j = 0; j < _mobs.Count; j++)
                    game.CancelSpawn(_mobs[j].Id);
                _mobs.Clear();
                _mobFailures = 0;
                _mobDue = tick + 15 * RunDirector.TicksPerSecond;
                backedOff = true;
                break;
            }
        }

        if (backedOff || tick < _mobDue)
            return;

        // Count only LIVING mobs against target so fast kill rates (dead retiring corpses) never starve spawns.
        int existingMobs = _actors.Count(actor => actor.BossSlot == 0 && !actor.Retiring);
        int queuedThisTick = 0;
        // Deliberate per-pulse spawn caps so active combat creates real breathing room instead of instant cap refills,
        // with a small opening burst on the first combat tick so the arena populates right as QUEST START clears.
        bool openingBurst = _spawned == 0 && existingMobs == 0 && _mobs.Count == 0 && _enemyLimit > 24;
        int maxNewPerTick = _enemyLimit <= 24 ? 1
            : openingBurst ? 4
            : progress < 0.20f ? 2
            : progress < 0.43f ? 3
            : progress < 0.69f ? 4
            : progress < 0.89f ? 5
            : 6;
        int bossReserve = _bossQueue.Count > 0 || _boss is not null || _bossPartner is not null ? 2 : 0;
        int mobAllocCap = Math.Max(1, _enemyLimit - bossReserve);
        while (_mobs.Count < maxConcurrent && queuedThisTick < maxNewPerTick &&
               Allocated < mobAllocCap && existingMobs + _mobs.Count < target)
        {
            int model = PickMob(progress);
            var created = NewRequest(model, 0, player, tick, partyHpMult);
            Request? req = created;
            var result = StepRequest(game, ref req, tick);
            queuedThisTick++;
            if (result == SpawnStatus.Waiting)
            {
                _mobs.Add(created);
            }
            else if (result == SpawnStatus.Spawned)
            {
                _mobFailures = 0;
                existingMobs++;
            }
            else if (result == SpawnStatus.Rejected && ++_mobFailures >= 3)
            {
                _log($"horde feed backing off for 15s at active={tick / RunDirector.TicksPerSecond}s");
                for (int j = 0; j < _mobs.Count; j++)
                    game.CancelSpawn(_mobs[j].Id);
                _mobs.Clear();
                _mobFailures = 0;
                _mobDue = tick + 15 * RunDirector.TicksPerSecond;
                backedOff = true;
                break;
            }
        }

        if (!backedOff)
        {
            // Longer delays between mob spawn pulses (1.5s early -> 1.2s -> 0.9s -> 0.7s -> 0.5s final push)
            // so the horde builds gradually rather than immediately stacking straight up to the limit.
            int cadence = _enemyLimit > 24
                ? (progress < 0.20f ? 15
                    : progress < 0.43f ? 12
                    : progress < 0.69f ? 9
                    : progress < 0.89f ? 7
                    : 5)
                : (progress < 0.20f ? 10 : progress < 0.60f ? 7 : 5);
            _mobDue = tick + cadence;
        }
    }

    internal static float CustomHpScaleAt(int tick)
    {
        // Post-Rolan late-run HP curve (t^1.85): keeps early/mid-run accessible for fresh locked accounts while
        // peaking at 11.5x at 1 minute remaining (29:00 elapsed) to match Rolan Phase 2 EX/Substat/Augment power.
        float t = Math.Clamp(tick / (float)CustomHpPeakTicks, 0f, 1f);
        return 1.0f + (MaxCustomHpMultiplier - 1.0f) * MathF.Pow(t, 1.85f);
    }

    private Request NewRequest(int model, int bossSlot, Vector3 player, int tick, float partyHpMult = 1f, bool isDuo = false)
    {
        var position = PickSpawnPosition(player, bossSlot > 0);
        int scheduleTick = tick * _pace;
        int level = bossSlot > 0 ? BossLevel(bossSlot) : MobLevel(scheduleTick);
        float progress = Math.Clamp(scheduleTick / (float)FullRunTicks, 0f, 1f);
        float baseScale = bossSlot > 0
            ? Math.Min(13.5f, 3.2f + 10.3f * progress) * (isDuo ? 0.62f : 1f)
            : Math.Min(7.2f, 1.9f + 5.3f * progress);
        float customHpMult = CustomHpScaleAt(scheduleTick);
        float rebalance = bossSlot > 0 ? _bossHpScale : _mobHpScale;
        float scale = Math.Clamp(baseScale * (bossSlot > 0 ? BossHealthMultiplier : 1f) * customHpMult * partyHpMult * _difficultyHpMultiplier * rebalance, 0.1f, 75_000f);
        return new Request(_newRequest(), model, bossSlot, position, level, scale, tick + LoadTimeout);
    }

    private Vector3 PickSpawnPosition(Vector3 player, bool isBoss)
    {
        float minDistSq = isBoss ? 144f : 64f;
        Vector3 best = ClampToArena(player + new Vector3(16f, 0f, 0f));
        float bestDistSq = -1f;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            float angle = _random.Next(360) * (MathF.PI / 180f);
            float radius = isBoss ? (17f + _random.Next(6)) : (10f + _random.Next(11));
            var candidate = ClampToArena(new Vector3(
                player.X + MathF.Cos(angle) * radius,
                MathF.Abs(player.Y - ArenaCenter.Y) <= 5f ? player.Y : ArenaCenter.Y,
                player.Z + MathF.Sin(angle) * radius));
            float distSq = Vector3.DistanceSquared(candidate, player);
            if (distSq >= minDistSq)
                return candidate;
            if (distSq > bestDistSq)
            {
                best = candidate;
                bestDistSq = distSq;
            }
        }
        return best;
    }

    internal static Vector3 ClampToArena(Vector3 position)
    {
        float dx = position.X - ArenaCenter.X;
        float dz = position.Z - ArenaCenter.Z;
        float distSq = dx * dx + dz * dz;
        float x = position.X;
        float z = position.Z;
        if (distSq > SafeRadius * SafeRadius)
        {
            float scale = SafeRadius / MathF.Sqrt(distSq);
            x = ArenaCenter.X + dx * scale;
            z = ArenaCenter.Z + dz * scale;
        }
        float y = MathF.Abs(position.Y - ArenaCenter.Y) <= 5f ? position.Y : ArenaCenter.Y;
        return new Vector3(x, y, z);
    }

    private SpawnStatus StepRequest(IGameBridge game, ref Request? pending, int tick, bool isPartner = false)
    {
        var request = pending!.Value;
        if (tick >= request.ExpiresAt)
        {
            Cancel(game, ref pending);
            _log($"spawn timed out request={request.Id} model=em{request.Model:x4}");
            return SpawnStatus.Rejected;
        }
        var result = game.Spawn(request.Id, request.Model, request.Position, request.Level, request.HealthScale, out var key);
        if (result == SpawnStatus.Waiting)
            return result;
        pending = null;
        if (result != SpawnStatus.Spawned)
        {
            game.CancelSpawn(request.Id);
            return result;
        }
        if (key.Object == 0 || _actors.Any(actor => actor.Key == key))
        {
            _log($"spawn returned invalid or duplicate handle request={request.Id} model=em{request.Model:x4}");
            return SpawnStatus.Rejected;
        }
        _actors.Add(new Actor(key, request.Model, request.BossSlot, request.Level, request.Position, tick, false));
        _spawned++;
        if (request.BossSlot > 0)
        {
            if (!isPartner)
            {
                BossSpawnedThisTick = true;
                LastSpawnedBossModel = request.Model;
                LastSpawnedBossLevel = request.Level;
                LastSpawnedBossSlot = request.BossSlot;
            }
            _log($"boss spawned slot={request.BossSlot} model=em{request.Model:x4} name={BossName(request.Model)} level={request.Level} scale={request.HealthScale:F2}");
        }
        return result;
    }

    internal int PickMob(float progress)
    {
        // Small rare slime roll (3% total): Silverslime 40%, Goldslime 35%, King Silver 10%, King Gold 10%, Prismatic 5%.
        if (_random.Next(100) < RareSlimeChancePct)
        {
            int sr = _random.Next(100);
            if (sr < 40) return RareSlimes[0]; // 0x0601 Silverslime (1.20% overall)
            if (sr < 75) return RareSlimes[1]; // 0x0602 Goldslime (1.05% overall)
            if (sr < 85) return RareSlimes[2]; // 0x0603 King Silverslime (0.30% overall)
            if (sr < 95) return RareSlimes[3]; // 0x0604 King Goldslime (0.30% overall)
            return RareSlimes[4];              // 0x0605 Prismatic Slime (0.15% overall)
        }

        // Low-weight non-boss minibosses (Cyaegha, Ahriman, Cobra) mixed into the horde after 5:00.
        int miniChance = progress < 0.17f ? MiniBossEarlyChancePct
            : progress < 0.40f ? MiniBossMidChancePct
            : progress < 0.69f ? MiniBossHighChancePct
            : MiniBossLateChancePct;
        if (miniChance > 0 && _random.Next(100) < miniChance)
            return MiniBosses[_random.Next(MiniBosses.Length)];

        int roll = _random.Next(100);
        if (progress < 0.17f) // 0-5 min
            return EarlyMobs[_random.Next(EarlyMobs.Length)];
        if (progress < 0.40f) // 5-12 min
            return roll < 55
                ? EarlyMobs[_random.Next(EarlyMobs.Length)]
                : MidMobs[_random.Next(MidMobs.Length)];
        if (progress < 0.69f) // 12-21 min
        {
            if (roll < 25) return EarlyMobs[_random.Next(EarlyMobs.Length)];
            if (roll < 65) return MidMobs[_random.Next(MidMobs.Length)];
            return HighMobs[_random.Next(HighMobs.Length)];
        }
        // 21-30 min
        if (roll < 15) return EarlyMobs[_random.Next(EarlyMobs.Length)];
        if (roll < 40) return MidMobs[_random.Next(MidMobs.Length)];
        if (roll < 80) return HighMobs[_random.Next(HighMobs.Length)];
        return EliteMobs[_random.Next(EliteMobs.Length)];
    }

    private int PickBoss(int slot)
    {
        var weights = BossWeights[Math.Clamp(slot - 1, 0, BossWeights.Length - 1)];
        int roll = _random.Next(100);
        int[] pool;
        if (roll < weights.Early)
            pool = EarlyBosses;
        else if (roll < weights.Early + weights.Mid)
            pool = MidBosses;
        else if (roll < weights.Early + weights.Mid + weights.High)
            pool = HighBosses;
        else
            pool = EndgameBosses;

        int picked = pool[_random.Next(pool.Length)];
        if (pool.Length > 1 && picked == _lastBossModel)
            picked = pool[(_random.Next(pool.Length - 1) + 1 + Array.IndexOf(pool, picked)) % pool.Length];
        return picked;
    }

    internal static int MobLevel(int tick)
    {
        double progress = Math.Clamp(tick / (double)FullRunTicks, 0.0, 1.0);
        return 240 + (int)Math.Round(progress * 120.0);
    }

    private static int BossLevel(int slot)
    {
        int clamped = Math.Clamp(slot, 1, BossWeights.Length);
        return 250 + (int)Math.Round((clamped - 1) * (150.0 / (BossWeights.Length - 1)));
    }

    public static bool ValidPosition(Vector3 position) =>
        float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);

    public void Cleanup(IGameBridge game)
    {
        Cancel(game, ref _boss);
        Cancel(game, ref _bossPartner);
        for (int i = 0; i < _mobs.Count; i++)
            game.CancelSpawn(_mobs[i].Id);
        _mobs.Clear();
        int queuedRetirement = 0;
        foreach (var actor in _actors)
        {
            if (actor.Retiring)
                continue;
            game.Retire(actor.Key);
            queuedRetirement++;
        }
        _log($"encounter cleanup spawned={_spawned} defeated={Defeated} invalidated={_retired} " +
            $"tracked={_actors.Count} retirementQueued={queuedRetirement} peakAllocated={_peakAllocated}");
        _actors.Clear();
        _live.Clear();
        _deaths.Clear();
        _bossQueue.Clear();
        Bosses = 0;
        BossSpawnedThisTick = false;
        LastSpawnedBossPartnerModel = 0;
        LastSpawnedBossSlot = 0;
        _pendingPartnerModel = 0;
        _pendingPartnerSlot = 0;
        _bossPartnerFailures = 0;
        _cursedExtraMobs = 0;
        _cursedExpiresTick = 0;
    }

    private static void Cancel(IGameBridge game, ref Request? pending)
    {
        if (pending is { } request)
            game.CancelSpawn(request.Id);
        pending = null;
    }

    private readonly record struct BossSlot(int Number, int Model, int PartnerModel, int ExpiresAt);
    private readonly record struct Request(int Id, int Model, int BossSlot, Vector3 Position, int Level, float HealthScale, int ExpiresAt);
    private readonly record struct Actor(ActorKey Key, int Model, int BossSlot, int Level, Vector3 SpawnPosition, int SpawnTick, bool Retiring);
}
