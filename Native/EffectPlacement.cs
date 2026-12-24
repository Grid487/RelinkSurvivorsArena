using System.Diagnostics;
using System.Numerics;

namespace ChaosSurvivors;

internal sealed class PendingEffect(
    MarkerKind spell,
    Vector3 position,
    float radius,
    float attackRate,
    int level,
    long enqueuedAt,
    bool playSound,
    SpellVisualTicket ticket,
    uint customBankObjectId = 0,
    int customEffectId = -1,
    string? customAudioEvent = null,
    double customLifetimeSeconds = 0.0)
{
    public readonly MarkerKind Spell = spell;
    public readonly Vector3 Position = position;
    public readonly float Radius = radius;
    public readonly float AttackRate = attackRate;
    public readonly int Level = level;
    public int Trace;
    public long EnqueuedAt = enqueuedAt;
    public readonly bool PlaySound = playSound;
    public readonly SpellVisualTicket Ticket = ticket;
    public readonly uint CustomBankObjectId = customBankObjectId;
    public readonly int CustomEffectId = customEffectId;
    public readonly string? CustomAudioEvent = customAudioEvent;
    public readonly double CustomLifetimeSeconds = customLifetimeSeconds;
    /// <summary>Facing for directional effects (slashes, shots): atan2(dir.X, dir.Z). 0 = authored orientation.</summary>
    public float YawRadians { get; init; }
    /// <summary>Projectile velocity (m/s, world). Zero for static effects.</summary>
    public Vector3 Velocity { get; init; }
    public float TravelSeconds { get; init; }
}

// The scheduler owns damage. This placement-only queue owns at most ONE not-yet-transferred
// chainburst reference and never replays a native creation attempt, even after refusal.
internal sealed class EffectPlacement(
    Func<nint> acquire, Func<nint, bool> ready, Func<PendingEffect, bool> bankLoading,
    EffectPlacement.Create create, Action<nint> release, Action<string> log)
{
    internal delegate void Create(PendingEffect effect, ref nint owned);
    private readonly Queue<PendingEffect> _queue = [];
    private readonly HashSet<MarkerKind> _traced = [];
    private nint _anchor;
    private long _retryAt;
    private bool _reportedFailure;
    public int Count => _queue.Count;

    public void Enqueue(PendingEffect effect)
    {
        effect.Ticket.State = SpellVisualState.Pending;
        _queue.Enqueue(effect);
        if (_traced.Count < 24 && _traced.Add(effect.Spell))
        {
            effect.Trace = _traced.Count;
            log($"attack FX #{effect.Trace} {effect.Spell}: queued");
        }
    }

    public void Pump(int capacity, long now)
    {
        // Inspect each original entry at most once. A cold optional bank must not stall
        // other casts. Expiration/cancellation still run when all active slots are full.
        bool waiting = false;
        for (int i = _queue.Count; i > 0; i--)
        {
            var effect = _queue.Dequeue();
            if (effect.Ticket.State != SpellVisualState.Pending)
            {
                Report(effect, "canceled");
                continue;
            }
            if (now - effect.EnqueuedAt > Stopwatch.Frequency)
            {
                effect.Ticket.State = SpellVisualState.Unavailable;
                Report(effect, "expired before creation");
                continue;
            }
            if (capacity <= 0 || waiting || bankLoading(effect))
            {
                _queue.Enqueue(effect);
                continue;
            }
            if (_anchor == 0 && now >= _retryAt)
            {
                _anchor = acquire();
                _retryAt = _anchor == 0 ? now + Stopwatch.Frequency / 10 : 0;
            }
            if (_anchor == 0 || !ready(_anchor))
            {
                waiting = true;
                _queue.Enqueue(effect);
                continue;
            }
            capacity--;
            var owned = _anchor;
            _anchor = 0;
            try { create(effect, ref owned); }
            finally
            {
                if (owned != 0) release(owned); // CreateObject zeroes a consumed input.
                if (effect.Ticket.State == SpellVisualState.Pending)
                    effect.Ticket.State = SpellVisualState.Unavailable;
            }
            Report(effect, effect.Ticket.State == SpellVisualState.Started ? "EST started" : "creation declined");
        }
        if (_queue.Count == 0) ReleasePendingAnchor();
    }

    private void Report(PendingEffect effect, string outcome)
    {
        bool failed = effect.Ticket.State != SpellVisualState.Started;
        if (effect.Trace != 0 || (failed && !_reportedFailure))
            log($"attack FX {(effect.Trace == 0 ? "" : "#" + effect.Trace + " ")}{effect.Spell}: {outcome}");
        _reportedFailure |= failed;
    }

    public void ShiftTimers(long elapsed)
    {
        foreach (var pending in _queue) pending.EnqueuedAt += elapsed;
    }

    private void ReleasePendingAnchor()
    {
        var owned = _anchor;
        _anchor = 0;
        _retryAt = 0;
        if (owned != 0) release(owned);
    }

    public void Clear()
    {
        while (_queue.TryDequeue(out var effect)) effect.Ticket.State = SpellVisualState.Unavailable;
        _traced.Clear();
        _reportedFailure = false;
        ReleasePendingAnchor();
    }
}
