using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge
{
    private readonly record struct ExposureEntry(EntityHandle Handle, EnemyVulnerabilityBucket Bucket);

    private readonly ConcurrentDictionary<nint, ExposureEntry> _gatekeeperExposures = new();
    private long _gatekeeperFrozenTime;
    private IReloadedHooks? _gatekeeperHookFactory;
    private IHook<SubtractHpFn>? _gatekeeperHpHook;
    private IHook<TrainingDummyHitFn>? _gatekeeperDummyHook;

    // ExHp[16] runs after the hit cap and is also reached from direct Survivor enemy damage.
    // The immortal training dummy records the hit before ExHp[16], so use its outer entry for that actor.
    [Function(CallingConventions.Microsoft)]
    private delegate ulong SubtractHpFn(nint hp, ulong amount, int keepAlive);
    [Function(CallingConventions.Microsoft)]
    private delegate void TrainingDummyHitFn(nint hp, ulong amount, int keepAlive);

    private bool TryResolveVulnerabilityTarget(ActorKey actor, out nint hp, out EntityHandle handle)
    {
        hp = 0;
        handle = default;
        if (!OnStageThread || !_combatHooksActive) return false;
        if (_trainingActive && actor == _trainingDummyHandle.Key && DummyMatches())
        {
            hp = _trainingDummyBeh + ExHp;
            handle = _trainingDummyHandle;
            return true;
        }
        if (_actors.TryGetValue(actor, out var enemy) && enemy.Context == ActiveOwnerContext &&
            enemy.RetireAt == 0 && ActorMatches(enemy))
        {
            hp = enemy.Behavior + ExHp;
            handle = enemy.Handle;
            return true;
        }
        return false;
    }

    private void EnsureVulnerabilityHooks()
    {
        if (_gatekeeperHookFactory is not { } hooks) return;
        _gatekeeperHookFactory = null;
        try
        {
            if (_symbols.GatekeeperHpSubtract != 0)
            {
                _gatekeeperHpHook = hooks.CreateHook<SubtractHpFn>(OnGatekeeperHpSubtract, (long)_symbols.GatekeeperHpSubtract);
                _gatekeeperHpHook.Activate();
            }
            if (_symbols.GatekeeperDummyDamage != 0)
            {
                _gatekeeperDummyHook = hooks.CreateHook<TrainingDummyHitFn>(OnGatekeeperDummyHit, (long)_symbols.GatekeeperDummyDamage);
                _gatekeeperDummyHook.Activate();
            }
        }
        catch (Exception e) { _log($"Enemy vulnerability binding failed: {e.Message}"); }
    }

    private EnemyVulnerabilityBucket GetOrCreateVulnerabilityBucket(nint hp, EntityHandle handle)
    {
        if (_gatekeeperExposures.TryGetValue(hp, out var existing) && existing.Handle == handle)
            return existing.Bucket;
        var created = new EnemyVulnerabilityBucket();
        _gatekeeperExposures[hp] = new(handle, created);
        return created;
    }

    public void AddGatekeeperExposure(ActorKey actor)
    {
        if (!TryResolveVulnerabilityTarget(actor, out var hp, out var handle)) return;
        EnsureVulnerabilityHooks();
        long now = GatekeeperCombatTime();
        var bucket = GetOrCreateVulnerabilityBucket(hp, handle);
        lock (bucket)
            bucket.AddGatekeeperHit(now, Stopwatch.Frequency);
    }

    public void AddEnemyVulnerability(ActorKey actor, int sourceId, int percentPerStack, int maxStacks, float durationSeconds, float icdSeconds)
    {
        if (!TryResolveVulnerabilityTarget(actor, out var hp, out var handle)) return;
        EnsureVulnerabilityHooks();
        long now = GatekeeperCombatTime();
        var bucket = GetOrCreateVulnerabilityBucket(hp, handle);
        lock (bucket)
            bucket.AddVulnerabilityHit(sourceId, percentPerStack, maxStacks, durationSeconds, icdSeconds, now, Stopwatch.Frequency);
    }

    private long GatekeeperCombatTime() => Stopwatch.GetTimestamp() - Volatile.Read(ref _gatekeeperFrozenTime);

    private ulong ScaleGatekeeperDamage(nint hp, ulong amount)
    {
        if (amount > 0 && _combatHooksActive && _gatekeeperExposures.TryGetValue(hp, out var entry))
        {
            int vulnPct;
            lock (entry.Bucket)
                vulnPct = entry.Bucket.TotalVulnerabilityPercentAt(GatekeeperCombatTime());
            if (vulnPct > 0 && Live(entry.Handle) &&
                ReadMemory(entry.Handle.Object + ObjectBehavior, out nint behavior) && behavior + ExHp == hp)
                return EnemyVulnerabilityBucket.ScaleDamageByPercent(amount, vulnPct);
        }
        return amount;
    }

    private ulong OnGatekeeperHpSubtract(nint hp, ulong amount, int keepAlive)
    {
        try
        {
            if (_gatekeeperDummyHook is null || !_trainingActive || hp != _trainingDummyBeh + ExHp)
                amount = ScaleGatekeeperDamage(hp, amount);
        }
        catch { /* Preserve the original damage path on unexpected native state. */ }
        return _gatekeeperHpHook!.OriginalFunction(hp, amount, keepAlive);
    }

    private void OnGatekeeperDummyHit(nint hp, ulong amount, int keepAlive)
    {
        try { amount = ScaleGatekeeperDamage(hp, amount); }
        catch { /* Preserve the original damage path on unexpected native state. */ }
        _gatekeeperDummyHook!.OriginalFunction(hp, amount, keepAlive);
    }

    private uint _gatekeeperSoundBank;
    private bool _gatekeeperSoundAttempted;

    private void EnsureGatekeeperSoundBank()
    {
        if (_gatekeeperSoundAttempted || _gatekeeperSoundBank != 0) return;
        _gatekeeperSoundAttempted = true;
        _gatekeeperSoundBank = LoadNamedSoundBank("so1200_02_00_00");
    }

    private uint LoadNamedSoundBank(string bank)
    {
        if (_symbols.LoadSoundBankCopy == 0 || _symbols.UnloadSoundBank == 0 ||
            Path.GetDirectoryName(Environment.ProcessPath) is not { } gameDir) return 0;
        try
        {
            var data = File.ReadAllBytes(Path.Combine(gameDir, "data", "sound", "SE", bank + ".bnk"));
            var bytes = NativeMemory.AlignedAlloc((nuint)data.Length, 32);
            try
            {
                data.CopyTo(new Span<byte>(bytes, data.Length));
                uint bankId = 0;
                int result = ((delegate* unmanaged<void*, uint, uint*, int>)_symbols.LoadSoundBankCopy)(bytes, (uint)data.Length, &bankId);
                _log($"Sound bank {bank}: load returned {result} (bank 0x{bankId:x})");
                return result == 1 ? bankId : 0;
            }
            finally { NativeMemory.AlignedFree(bytes); }
        }
        catch (Exception e)
        {
            _log($"Sound bank {bank} unavailable: {e.Message}");
            return 0;
        }
    }

    private void ReleaseGatekeeperSoundBankWhenIdle()
    {
        if (_activeEffects.Any(effect => effect.TrackedRuneBankObjectId == GatekeeperObjectId && !ConfirmedEffectDead(effect.Handle)))
            return;
        if (_gatekeeperSoundBank != 0)
        {
            ((delegate* unmanaged<uint, nint, int>)_symbols.UnloadSoundBank)(_gatekeeperSoundBank, 0);
            _gatekeeperSoundBank = 0;
        }
        _gatekeeperSoundAttempted = false;
    }
}
