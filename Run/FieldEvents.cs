using System.Numerics;

namespace ChaosSurvivors;

/// <summary>
/// Isolated field-event controller for Supply Vault kill milestones and the Golden Mimic Bounty.
/// </summary>
internal sealed class FieldEvents
{
    public const int MimicModelId = 0x0600; // verified EarlyMobs Slime class (em0600)
    public const int MimicFleeTicks = 18 * RunDirector.TicksPerSecond;
    public const int VaultMinKills = 850;
    public const int VaultMaxKills = 1450;
    public const int MimicMinDelayTicks = 210 * RunDirector.TicksPerSecond;
    public const int MimicMaxDelayTicks = 420 * RunDirector.TicksPerSecond;

    private const int MimicSpawnChancePct = 70;
    private const int PendingMimicTimeoutTicks = 100;
    private const int MimicAppearGraceTicks = 20;
    private const float MimicSpawnMinRadius = 14f;
    private const float MimicSpawnMaxRadius = 18f;
    private const float MimicBaseHealthScale = 1.4f;

    private readonly RunRandom _rng;
    private readonly Func<int> _newRequest;
    private readonly Action<string> _log;
    private readonly float _difficultyHpMultiplier;
    private readonly int _pace;
    private readonly float _mobHpScale;

    private int _vaultBaseKills;
    private int _nextMimicTick;
    private bool _hasMimic;
    private ActorKey _mimicKey;
    private Vector3 _mimicPos;
    private int _mimicSpawnTick;
    private int _mimicExpiresTick;
    private int _pendingMimicId;
    private Vector3 _pendingMimicPos;
    private float _pendingMimicScale;
    private int _pendingMimicStartTick;
    private int _mimicFailures;
    private int _mimicMisses;

    public FieldEvents(RunRandom rng, Func<int> newRequest, Action<string> log, float difficultyHpMultiplier = 1f,
        int pace = 1, float mobHpScale = 1f)
    {
        _pace = Math.Max(1, pace);
        _mobHpScale = mobHpScale;
        _rng = rng;
        _newRequest = newRequest;
        _log = log;
        _difficultyHpMultiplier = float.IsFinite(difficultyHpMultiplier) ? Math.Max(0.1f, difficultyHpMultiplier) : 1f;
        Reset();
    }

    public int VaultsSpawned { get; private set; }
    public int MimicsSlain { get; private set; }
    public int TotalMobKills { get; private set; }
    public int NextVaultKills { get; private set; }
    public int KillsTowardVault => Math.Max(0, TotalMobKills - _vaultBaseKills);
    public bool MimicPresent => _hasMimic;
    public Vector3 MimicPosition => _mimicPos;
    public bool TryGetMimicLiveEnemy(out LiveEnemy enemy)
    {
        if (_hasMimic)
        {
            enemy = new LiveEnemy(_mimicKey, _mimicPos);
            return true;
        }
        enemy = default;
        return false;
    }
    public int MimicCutInId { get; private set; }
    public bool MimicAlertThisTick { get; private set; }
    public bool MimicEscapedThisTick { get; private set; }
    public bool MimicKilledThisTick { get; private set; }
    public int LastMimicGoldBase { get; private set; }
    public bool VaultTriggeredThisTick { get; private set; }

    public float MimicRemainingSeconds(int tick) =>
        _hasMimic ? MathF.Max(0f, (_mimicExpiresTick - tick) / (float)RunDirector.TicksPerSecond) : 0f;

    public void Reset()
    {
        NextVaultKills = VaultKillRoll();
        _vaultBaseKills = 0;
        _nextMimicTick = MimicDelayRoll();
        VaultsSpawned = 0;
        MimicsSlain = 0;
        TotalMobKills = 0;
        MimicCutInId = 0;
        MimicAlertThisTick = false;
        MimicEscapedThisTick = false;
        MimicKilledThisTick = false;
        LastMimicGoldBase = 0;
        VaultTriggeredThisTick = false;
        _hasMimic = false;
        _mimicKey = default;
        _mimicPos = default;
        _mimicSpawnTick = 0;
        _mimicExpiresTick = 0;
        _pendingMimicId = 0;
        _pendingMimicPos = default;
        _pendingMimicScale = MimicBaseHealthScale;
        _pendingMimicStartTick = 0;
        _mimicFailures = 0;
        _mimicMisses = 0;
    }

    public void Step(IGameBridge game, Vector3 player, int tick, int partyCount, int mobKillsThisTick, bool canSpawnMimic = true, int durationSeconds = RunDirector.DefaultDurationSeconds)
    {
        MimicAlertThisTick = false;
        MimicEscapedThisTick = false;
        MimicKilledThisTick = false;
        VaultTriggeredThisTick = false;
        LastMimicGoldBase = 0;

        if (mobKillsThisTick > 0)
            TotalMobKills += mobKillsThisTick;
        while (TotalMobKills >= NextVaultKills)
        {
            VaultTriggeredThisTick = true;
            _vaultBaseKills = NextVaultKills;
            NextVaultKills += VaultKillRoll();
            VaultsSpawned++;
            _log($"supply vault triggered kills={TotalMobKills} vaults={VaultsSpawned}");
        }

        if (_hasMimic)
        {
            StepActiveMimic(game, tick);
            return;
        }

        if (_pendingMimicId != 0)
        {
            StepPendingMimic(game, tick);
            return;
        }

        if (canSpawnMimic)
            TryScheduleMimic(player, tick, partyCount, durationSeconds);
    }

    private void StepActiveMimic(IGameBridge game, int tick)
    {
        bool readable = game.TryRead(_mimicKey, out var sample);
        if (readable)
        {
            if (Encounters.ValidPosition(sample.Position))
                _mimicPos = sample.Position;

            if (sample.HitPoints <= 0)
            {
                game.Retire(_mimicKey);
                MimicKilledThisTick = true;
                MimicsSlain++;
                LastMimicGoldBase = 140 + _rng.Next(81);
                _hasMimic = false;
                _mimicKey = default;
                ScheduleNextMimic(tick);
                _log($"golden mimic slain tick={tick} gold={LastMimicGoldBase}");
                return;
            }
        }

        if (tick >= _mimicExpiresTick)
        {
            game.Retire(_mimicKey);
            MimicEscapedThisTick = true;
            _hasMimic = false;
            _mimicKey = default;
            ScheduleNextMimic(tick);
            _log($"golden mimic escaped tick={tick}");
            return;
        }

        if (readable)
            return;

        if (tick > _mimicSpawnTick + MimicAppearGraceTicks)
        {
            _hasMimic = false;
            _mimicKey = default;
            ScheduleNextMimic(tick);
            _log($"golden mimic vanished tick={tick}");
        }
    }

    private void StepPendingMimic(IGameBridge game, int tick)
    {
        var status = game.Spawn(_pendingMimicId, MimicModelId, _pendingMimicPos, Encounters.MobLevel(tick * _pace), _pendingMimicScale, out var key);
        if (status == SpawnStatus.Waiting)
        {
            if (tick - _pendingMimicStartTick >= PendingMimicTimeoutTicks)
            {
                game.CancelSpawn(_pendingMimicId);
                _pendingMimicId = 0;
                HandleMimicSpawnFailure(tick, "timeout");
            }
            return;
        }

        if (status == SpawnStatus.Spawned)
        {
            if (key.Object != 0)
            {
                _hasMimic = true;
                _mimicKey = key;
                _mimicPos = _pendingMimicPos;
                _mimicSpawnTick = tick;
                _mimicExpiresTick = tick + MimicFleeTicks;
                MimicCutInId++;
                MimicAlertThisTick = true;
                _pendingMimicId = 0;
                _mimicFailures = 0;
                _log($"golden mimic spawned tick={tick} pos={_mimicPos.X:0.0},{_mimicPos.Z:0.0} scale={_pendingMimicScale:0.00}");
                return;
            }
            _pendingMimicId = 0;
            HandleMimicSpawnFailure(tick, "invalid");
            return;
        }

        game.CancelSpawn(_pendingMimicId);
        _pendingMimicId = 0;
        HandleMimicSpawnFailure(tick, "rejected");
    }

    private void HandleMimicSpawnFailure(int tick, string reason)
    {
        _mimicFailures++;
        _log($"golden mimic spawn {reason} tick={tick} failures={_mimicFailures}");
        if (_mimicFailures < 3) return;
        _mimicFailures = 0;
        VaultTriggeredThisTick = true;
        ScheduleNextMimic(tick);
        _log($"golden mimic spawn failed 3x; fallback supply vault tick={tick}");
    }

    private void TryScheduleMimic(Vector3 player, int tick, int partyCount, int durationSeconds)
    {
        int cutoffTick = Math.Max(0, durationSeconds - 30) * RunDirector.TicksPerSecond;
        if (tick < _nextMimicTick || !Encounters.ValidPosition(player) || tick >= cutoffTick)
            return;

        if (_mimicMisses < 1 && _rng.Next(100) >= MimicSpawnChancePct)
        {
            _mimicMisses++;
            ScheduleNextMimic(tick);
            return;
        }

        _mimicMisses = 0;
        float angle = _rng.Next(360) * (MathF.PI / 180f);
        float radius = MimicSpawnMinRadius + _rng.Next((int)(MimicSpawnMaxRadius - MimicSpawnMinRadius) + 1);
        Vector3 candidate = Encounters.ClampToArena(new Vector3(
            player.X + MathF.Cos(angle) * radius,
            player.Y,
            player.Z + MathF.Sin(angle) * radius));
        _pendingMimicId = _newRequest();
        _pendingMimicPos = candidate;
        _pendingMimicStartTick = tick;
        _pendingMimicScale = Math.Clamp(
            MimicBaseHealthScale * Encounters.PartyHealthMultiplier(partyCount) * Encounters.CustomHpScaleAt(tick * _pace) * _difficultyHpMultiplier * _mobHpScale,
            0.1f,
            75_000f);
    }

    private int VaultKillRoll() =>
        VaultMinKills / _pace + _rng.Next(VaultMaxKills / _pace - VaultMinKills / _pace + 1);

    private int MimicDelayRoll() =>
        MimicMinDelayTicks / _pace + _rng.Next(MimicMaxDelayTicks / _pace - MimicMinDelayTicks / _pace + 1);

    private void ScheduleNextMimic(int tick) =>
        _nextMimicTick = tick + MimicDelayRoll();

    public void Cleanup(IGameBridge game)
    {
        if (_pendingMimicId != 0)
        {
            game.CancelSpawn(_pendingMimicId);
            _pendingMimicId = 0;
        }
        if (_hasMimic)
        {
            game.Retire(_mimicKey);
            _hasMimic = false;
        }
        _mimicKey = default;
        _mimicPos = default;
        _mimicSpawnTick = 0;
        _mimicExpiresTick = 0;
        _pendingMimicPos = default;
        MimicAlertThisTick = false;
        MimicEscapedThisTick = false;
        MimicKilledThisTick = false;
        VaultTriggeredThisTick = false;
        LastMimicGoldBase = 0;
    }
}
