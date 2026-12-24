using System.Numerics;

namespace ChaosSurvivors;

/// <summary>One run's defense balance, shared by the director and damage callbacks. The gate never
/// encloses game calls. An old callback holds only its retired ledger, not a handle into the next run.</summary>
internal sealed class RolanDefenseLedger
{
    private const int Slots = 4;
    public const int FeedbackCapacity = Slots * 2;
    private readonly object _gate = new();
    private readonly long[] _shield = new long[Slots];
    private readonly long[] _maxHp = [100_000, 100_000, 100_000, 100_000];
    private readonly int[] _nextReflect = new int[Slots], _nextWind = new int[Slots], _windDrUntil = new int[Slots];
    // At most one eligible reflect and one lethal save per member per poll (each has an ICD).
    // Ordinary shield debits do not allocate a record or rely on any queue.
    private readonly RolanNativeEvent?[] _reflect = new RolanNativeEvent?[Slots], _wind = new RolanNativeEvent?[Slots];
    private bool _retired, _vitality;
    private int _tick;

    public void Retire() { lock (_gate) _retired = true; }
    public long Shield(int slot) => Volatile.Read(ref _shield[slot]);
    public long MaxHp(int slot) => Volatile.Read(ref _maxHp[slot]);
    private long Cap(int slot) => (long)Math.Floor(_maxHp[slot] * RolanCatalog.ShieldMaxFraction);

    public void SetMaxHp(int slot, long hp)
    {
        lock (_gate)
        {
            if (_retired) return;
            _maxHp[slot] = Math.Max(1L, hp);
            _shield[slot] = Math.Min(_shield[slot], Cap(slot));
        }
    }

    public long Grant(int slot, long amount)
    {
        lock (_gate)
        {
            if (_retired) return 0;
            long granted = Math.Clamp(amount, 0L, Cap(slot) - _shield[slot]);
            _shield[slot] += granted;
            return granted;
        }
    }

    public void Decay(int slot, long amount)
    {
        lock (_gate)
            if (!_retired) _shield[slot] -= Math.Min(_shield[slot], amount);
    }

    public int Absorb(int slot, int damage, Vector3? memberPosition)
    {
        lock (_gate)
        {
            if (_retired) return 0;
            int taken = (int)Math.Min(_shield[slot], damage);
            _shield[slot] -= taken;
            if (taken > 0 && memberPosition is { } pos)
                _reflect[slot] ??= new(slot, RolanNativeEventKind.ShieldAbsorbed, taken, pos);
            return taken;
        }
    }

    public bool CanReflect(int slot, int tick)
    {
        lock (_gate) return !_retired && tick >= _nextReflect[slot];
    }

    public bool WindReadyAt(int slot, int tick)
    {
        lock (_gate) return WindReady(slot, tick);
    }

    private bool WindReady(int slot, int tick) =>
        !_retired && _wind[slot] is null && tick >= _nextWind[slot];

    public bool WindDrActive(int slot, int tick)
    {
        lock (_gate) return tick < _windDrUntil[slot];
    }

    public bool CanSave(int slot)
    {
        if (!Volatile.Read(ref _vitality)) return false;
        lock (_gate) return _vitality && WindReady(slot, _tick);
    }

    public bool TrySave(int slot, int damage, Vector3 pos)
    {
        lock (_gate)
        {
            if (!_vitality || !WindReady(slot, _tick)) return false;
            _wind[slot] = new(slot, RolanNativeEventKind.SecondWindTriggered, damage, pos);
            return true;
        }
    }

    // The offline managed resolver handles its own effects immediately, without a later native poll.
    public bool TrySaveManaged(int slot, int tick)
    {
        lock (_gate)
        {
            if (!WindReady(slot, tick)) return false;
            StartWindCooldown(slot, tick);
            return true;
        }
    }

    private void StartWindCooldown(int slot, int tick)
    {
        _nextWind[slot] = tick + RolanCatalog.SecondWindIcdTicks;
        _windDrUntil[slot] = tick + RolanCatalog.SecondWindDrTicks;
    }

    // Consume the latches and establish their cooldowns in the same transaction; a callback before,
    // during or after this poll can never spend the same save twice. The returned records drive effects only.
    public int Advance(int tick, bool armor, bool vitality, Span<RolanNativeEvent> feedback)
    {
        if (feedback.Length < FeedbackCapacity) throw new ArgumentException("Need two records per slot.", nameof(feedback));
        lock (_gate)
        {
            if (_retired) return 0;
            _tick = tick;
            _vitality = vitality;
            int count = 0;
            for (int i = 0; i < Slots; i++)
            {
                if (_reflect[i] is { } reflect && armor && tick >= _nextReflect[i])
                {
                    _nextReflect[i] = tick + RolanCatalog.AegisReflectIcdTicks;
                    feedback[count++] = reflect;
                }
                _reflect[i] = null;
                if (_wind[i] is { } wind)
                {
                    StartWindCooldown(i, tick);
                    feedback[count++] = wind;
                    _wind[i] = null;
                }
            }
            return count;
        }
    }
}
