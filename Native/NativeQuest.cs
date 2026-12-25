using System.Diagnostics;
using System.Runtime.InteropServices;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge
{
    // Authored 40a310 boss-death signals preserved in the 40a332 pack. ClearWithDrop remains owned by the quest FSM.
    private const ulong BossDeathA = 13759728189399929864UL;
    private const ulong BossDeathB = 15746989124546292871UL;
    private const int TreeOffset = 0x640;
    private const int LockOnOffset = 0x740;
    // ExEmAttackTarget@0x870 + 0x148 = behavior+0x9b8 (0=Attack, 1=TokenDeniedWait, 2=Idle, 3=Alert).
    private const int AttackModeOffset = 0x9b8;
    // Em7200 (Furycane): float MinHpClamp at +0x24c8 (0x142f1d530) & BlackBoard["Em7200_IsOK_SpecialArts"] hash 0xdc36a149.
    private const int Em7200MinHpClampOffset = 0x24c8;
    private const uint Em7200SpecialArtsBoolHash = 0xdc36a149u;
    // Em2200 (Human Id): byte alreadyTransformed at +0x2dd1 (0x142df6b31 / 0x142df2fe5).
    private const int Em2200TransformedOffset = 0x2dd1;
    // Em7600 (Bahamut Versa): int phase at +0x2294 (0=Phase 1 50% HP lock, 3=Final Phase; verified 0x142c06450 / 0x142c0ae75).
    private const int Em7600PhaseOffset = 0x2294;
    private const int Em7600FinalPhase = 3;
    private const uint ReadWrite = 0x04;

    private sealed class Carrier(EntityHandle handle, nint behavior)
    {
        public readonly EntityHandle Handle = handle;
        public readonly nint Behavior = behavior;
        public nint ModelPart, HudProvider, BodyShapes;
        public bool WasVisible;
        public int? LockGroup;
        public byte? LockFlag, SbaFlag, HudHidden, HudEnabled;
        public int[]? PushFlags;
        public bool Isolated;
    }

    private readonly List<Carrier> _carriers = [];
    private Carrier[] _carrierTrees = [];
    /// <summary>What each hit receiver's owner link points to, remembered between two carrier sweeps. The hit job uses several threads.</summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, nint> _hitLinkTargets = new();
    private nint[] _scannedObjects = [], _scannedGens = [];
    private long _nextCarrierSweep;
    private static NativeBridge? s_signalOwner;
    private nint _priorSignal, _signalContext;
    private int _signalObjective, _observedSignals;

    private void OnTreeUpdate(nint self)
    {
        try
        {
            if (_carriersActive)
            {
                var carriers = Volatile.Read(ref _carrierTrees);
                foreach (var carrier in carriers)
                    if (carrier.Behavior + TreeOffset == self && Volatile.Read(ref _signalObjective) != 0 && IsOffline() &&
                        Live(carrier.Handle) && ReadMemory(carrier.Handle.Object + ObjectBehavior, out nint behavior) && behavior == carrier.Behavior)
                        return;
            }
            // Keep Survivors-tracked bosses (especially Gallanza Em2000, whose BT gates all movement/attacks on
            // EmAttackModeCondition(checkMode_=0)) in active combat mode (0) even when the horde saturates
            // Relink's 100-point global Attack-Token Coordinator (0x1406d55a0), and clear companion-transform locks
            // on Furycane (Em7200 -> Em7201) and Human Id (Em2200 -> Em2300) so they never freeze waiting to transform.
            if (_combatHooksActive && (nuint)self > TreeOffset + 0x10000)
            {
                var bosses = Volatile.Read(ref _bossBehaviorPtrs);
                bool isBoss = false;
                for (var i = 0; i < bosses.Length; i++)
                {
                    var boss = bosses[i];
                    if (boss + TreeOffset != self) continue;
                    isBoss = true;
                    if (_symbols.EmAttackModeVerified && ReadMemory(boss + AttackModeOffset, out int mode) && mode != 0)
                        *(int*)(boss + AttackModeOffset) = 0;
                    ClearBossTransformLocks(boss);
                    break;
                }
                if (!isBoss && _symbols.EmAttackModeVerified && Volatile.Read(ref _mobTokensGrantedThisFrame) < _extraMobAttackTokens)
                {
                    var behavior = self - TreeOffset;
                    if (ReadMemory(behavior + AttackModeOffset, out int mobMode) && mobMode == 1 &&
                        ReadMemory(behavior, out nint vt) && _symbols.IsEmBehaviorBaseVtable(vt) &&
                        Interlocked.Increment(ref _mobTokensGrantedThisFrame) <= _extraMobAttackTokens)
                    {
                        *(int*)(behavior + AttackModeOffset) = 0;
                    }
                }
            }
        }
        catch { /* An unexpected carrier must pass through to the original tree update. */ }
        _treeHook!.OriginalFunction(self);
    }

    private void ClearBossTransformLocks(nint boss)
    {
        if (!ReadMemory(boss, out nint vtable)) return;
        if (vtable == _symbols.Em7200Vtable && _symbols.Em7200TransformFixVerified)
        {
            if (ReadMemory(boss + Em7200MinHpClampOffset, out float minHp) && minHp != 0f)
                *(float*)(boss + Em7200MinHpClampOffset) = 0f;

            // Follow Em7200's exact ExBlackBoard chain (0x142f18045..0x142f180b8):
            // boss+0x648 -> * -> +0x28 -> +0x18 -> +0x70 -> +0xc0 -> GetComponent([BlackBoardCompId]) -> +0x10.
            if (ReadMemory(_symbols.BlackBoardCompId, out int compId) && compId > 0 &&
                ReadMemory(boss + 0x648, out nint p0) && (nuint)p0 > 0x10000 &&
                ReadMemory(p0, out nint p1) && (nuint)p1 > 0x10000 &&
                ReadMemory(p1 + 0x28, out nint p2) && (nuint)p2 > 0x10000 &&
                ReadMemory(p2 + 0x18, out nint p3) && (nuint)p3 > 0x10000 &&
                ReadMemory(p3 + 0x70, out nint ownerBeh) && (nuint)ownerBeh > 0x10000)
            {
                var exBb = ((delegate* unmanaged<nint, int, nint>)_symbols.GetComponent)(ownerBeh + 0xc0, compId);
                if ((nuint)exBb > 0x10000)
                    ((delegate* unmanaged<nint, uint, byte, void>)_symbols.BlackBoardSetBool)(exBb + 0x10, Em7200SpecialArtsBoolHash, 0);
            }
        }
        else if (vtable == _symbols.Em2200Vtable && _symbols.Em2200TransformFixVerified)
        {
            if (ReadMemory(boss + Em2200TransformedOffset, out byte transformed) && transformed == 0)
                *(byte*)(boss + Em2200TransformedOffset) = 1;
        }
        else if (vtable == _symbols.Em7600Vtable && _symbols.Em7600HpClampFixVerified)
        {
            if (ReadMemory(boss + Em7600PhaseOffset, out int phase) && phase != Em7600FinalPhase)
                *(int*)(boss + Em7600PhaseOffset) = Em7600FinalPhase;
        }
    }

    private nint OnHitPair(nint count, nint entries, nint attack, nint receiver)
    {
        try
        {
            if (_carriersActive)
            {
                var carriers = Volatile.Read(ref _carrierTrees);
                if (carriers.Length != 0 && Volatile.Read(ref _signalObjective) != 0 && (nuint)attack > 0x10000 && (nuint)receiver > 0x10000)
                {
                    // The hit job runs this for every attack x receiver pair, so checked reads here cost milliseconds.
                    // The two objects themselves are read directly, as the game does for every pair: the job loads
                    // attack+0x28 and +0x2b8 (0x6d5c53, 0x6d5c16) and this function loads from the receiver. What
                    // receiver+8 points to is only followed by the game for attacks with a fixed target (0x21fcba5), so
                    // that read stays checked, once per link and carrier sweep.
                    nint link = *(nint*)(receiver + 8);
                    if (!_hitLinkTargets.TryGetValue(link, out nint target))
                    {
                        ReadMemory(link, out target);
                        _hitLinkTargets.TryAdd(link, target);
                    }
                    nint root = *(nint*)(attack + 0x28);
                    nint owner = *(nint*)(attack + 0x2b8);
                    foreach (var carrier in carriers)
                        if ((carrier.Behavior == target || carrier.Handle.Object == root || carrier.Handle.Object == owner) &&
                            ScopedQuest(Volatile.Read(ref _signalContext)) && Live(carrier.Handle))
                            return 0;
                }
            }
        }
        catch { /* A failed carrier check leaves the native hit filter in charge. */ }
        return _pairHook!.OriginalFunction(count, entries, attack, receiver);
    }

    private void UpdateCarriers()
    {
        var now = Stopwatch.GetTimestamp();
        var changed = _carriers.RemoveAll(c => !Live(c.Handle)) != 0;
        if (_nextCarrierSweep <= now)
        {
            _nextCarrierSweep = now + Stopwatch.Frequency / 5;
            _hitLinkTargets.Clear(); // links are reused as enemies come and go
            if (TryEntityTable(out var objects, out var generations, out var capacity))
            {
                var count = (int)capacity;
                if (_scannedObjects.Length < count)
                {
                    _scannedObjects = new nint[count];
                    _scannedGens = new nint[count];
                }
                if (ReadArray(objects, _scannedObjects, count) && ReadArray(generations, _scannedGens, count))
                {
                    _entitySweep++;
                    for (var slot = 0; slot < count; slot++)
                    {
                        if (_scannedGens[slot] == 0) continue;
                        var obj = _scannedObjects[slot];
                        if ((nuint)obj <= 0x10000 || _actors.ContainsKey(new ActorKey(obj, _scannedGens[slot])) ||
                            !TryEnemyBehavior(slot, obj, _scannedGens[slot], out var behavior, out var table) || table != _symbols.CarrierVtable ||
                            !ReadMemory(behavior + 0x18, out long placement) || placement == -1) continue;
                        var handle = new EntityHandle((uint)slot + 1, 0, obj, _scannedGens[slot]);
                        if (!Live(handle) || _carriers.Any(carrier => carrier.Handle.Key == handle.Key)) continue;
                        _carriers.Add(new Carrier(handle, behavior));
                        changed = true;
                        _log($"isolating authored Em1500 carrier {handle.Index} (placement 0x{placement:x})");
                    }
                }
            }
        }
        if (changed)
        {
            Volatile.Write(ref _carrierTrees, _carriers.ToArray());
            _carriersActive = _carriers.Count > 0;
        }
        foreach (var carrier in _carriers)
            if (Live(carrier.Handle)) SetCarrierHidden(carrier, true);
    }

    private void RestoreCarriers(bool nativeSafe)
    {
        _carriersActive = false;
        Volatile.Write(ref _carrierTrees, []);
        if (nativeSafe)
            foreach (var carrier in _carriers)
                if (Live(carrier.Handle)) SetCarrierHidden(carrier, false);
        _carriers.Clear();
        _hitLinkTargets.Clear();
        _nextCarrierSweep = 0;
    }

    private void SetCarrierHidden(Carrier carrier, bool hide)
    {
        if (!ReadMemory(carrier.Handle.Object + ObjectBehavior, out nint current) || current != carrier.Behavior ||
            !ReadMemory(current, out nint carrierTable) || carrierTable != _symbols.CarrierVtable) return;
        var lockOn = UpdateCarrierTarget(carrier, hide);
        var collision = UpdateCarrierBody(carrier, hide);
        UpdateCarrierHud(carrier, hide);

        if (!TryModel(carrier.Behavior, out var part, out var model, out var table) ||
            !ReadMemory(part + 0x10, out uint flags) || !ReadMemory(table + 0x2c8, out nint visibility) || !_symbols.IsCode(visibility)) return;
        if (hide && (flags & 1) != 0)
        {
            carrier.ModelPart = part;
            carrier.WasVisible = true;
            *(uint*)(part + 0x10) = flags & ~1u;
            ((delegate* unmanaged<nint, byte, void>)visibility)(model, 0);
        }
        else if (!hide && carrier.WasVisible && carrier.ModelPart == part && (flags & 1) == 0)
        {
            var restored = flags | 1u;
            *(uint*)(part + 0x10) = restored;
            ((delegate* unmanaged<nint, byte, void>)visibility)(model, (restored & 0x280005) == 1 ? (byte)1 : (byte)0);
        }
        carrier.Isolated = hide && lockOn && collision;
    }

    private bool UpdateCarrierTarget(Carrier carrier, bool hide)
    {
        var target = carrier.Behavior + LockOnOffset;
        if (!ReadMemory(target, out nint vtable) || !_symbols.IsVtable(vtable) ||
            !ReadMemory(vtable + 7 * 8, out nint check) || check != _symbols.CarrierTargetCheck ||
            !ReadMemory(target + 8, out nint owner) || !ReadMemory(owner, out nint bound) || bound != carrier.Behavior ||
            !ReadMemory(carrier.Behavior + 0x28, out nint part) || !ReadMemory(part + 0x18, out nint obj) || obj != carrier.Handle.Object ||
            !ReadMemory(target + 0x10, out byte registered) || !ReadMemory(target + 0x40, out int group) || (uint)group > 1 ||
            !ReadMemory(target + 0x14, out byte lockable) || !ReadMemory(target + 0x15, out byte sba)) return false;
        if (hide)
        {
            if (carrier.LockGroup is null && registered != 0)
            {
                carrier.LockGroup = group;
                ((delegate* unmanaged<nint, int, void>)_symbols.RemoveTarget)(obj, group);
                ForgetCarrierLock(carrier);
            }
            if (lockable != 0) carrier.LockFlag = lockable;
            if (sba != 0) carrier.SbaFlag = sba;
            *(byte*)(target + 0x14) = 0;
            *(byte*)(target + 0x15) = 0;
        }
        else
        {
            if (carrier.LockGroup is int priorGroup)
                ((delegate* unmanaged<nint, int, void>)_symbols.RegisterTarget)(target, priorGroup);
            if (lockable == 0 && carrier.LockFlag is byte priorLock) *(byte*)(target + 0x14) = priorLock;
            if (sba == 0 && carrier.SbaFlag is byte priorSba) *(byte*)(target + 0x15) = priorSba;
        }
        return true;
    }

    private void ForgetCarrierLock(Carrier carrier)
    {
        if (_player == 0) return;
        ReadOnlySpan<int> possibleTargets = [0x2cd0, 0x2d10, 0x2d50, 0x2f10, 0x2f50];
        foreach (var offset in possibleTargets)
        {
            var address = _player + offset;
            if (!ReadMemory(address, out EntityHandle value) || value.Index != carrier.Handle.Index || value.Key != carrier.Handle.Key)
                continue;
            *(EntityHandle*)address = default;
        }
    }

    private void UpdateCarrierHud(Carrier carrier, bool hide)
    {
        if (hide && carrier.HudProvider == 0)
        {
            var handle = carrier.Handle;
            carrier.HudProvider = ((delegate* unmanaged<EntityHandle*, nint>)_symbols.GetHud)(&handle);
        }
        var hud = carrier.HudProvider;
        if ((nuint)hud <= 0x10000 || !ReadMemory(hud + 0x2c, out byte hidden) || !ReadMemory(hud + 0x2f, out byte enabled)) return;
        if (hide)
        {
            carrier.HudHidden ??= hidden;
            carrier.HudEnabled ??= enabled;
            *(byte*)(hud + 0x2c) = 1;
            *(byte*)(hud + 0x2f) = 0;
        }
        else
        {
            if (hidden == 1 && carrier.HudHidden is byte wasHidden) *(byte*)(hud + 0x2c) = wasHidden;
            if (enabled == 0 && carrier.HudEnabled is byte wasEnabled) *(byte*)(hud + 0x2f) = wasEnabled;
        }
    }

    private bool UpdateCarrierBody(Carrier carrier, bool hide)
    {
        var body = ((delegate* unmanaged<nint, nint>)_symbols.GetBody)(carrier.Handle.Object + ObjectHandle);
        if (!ReadMemory(body + 0x28, out nint shapes) || !ReadMemory(body + 0x38, out ulong rawCount) || rawCount > 64 || rawCount == 0 ||
            (nuint)shapes <= 0x10000) return false;
        var count = (int)rawCount;
        if (hide && (carrier.BodyShapes != shapes || carrier.PushFlags?.Length != count))
        {
            carrier.BodyShapes = shapes;
            carrier.PushFlags = new int[count];
        }
        if (carrier.BodyShapes != shapes || carrier.PushFlags?.Length != count) return false;
        for (var i = 0; i < count; i++)
        {
            var address = shapes + i * 0x190 + 0xc;
            if (!ReadMemory(address, out int flag)) return false;
            if (hide && flag != 0)
            {
                carrier.PushFlags[i] = flag;
                *(int*)address = 0;
            }
            else if (!hide && flag == 0) *(int*)address = carrier.PushFlags[i];
        }
        return true;
    }

    private static nint SignalDetour => (nint)(delegate* unmanaged<nint, byte>)&OnSignalCheck;

    private bool ArmSignals(nint context)
    {
        var slot = _symbols.SignalSlot;
        if (!ReadMemory(slot, out nint prior) || prior == 0 || prior == SignalDetour) return false;
        // Preserve any sibling mod's virtual slot entry and restore it when leaving.
        if (_symbols.IsCode(prior) && prior != _symbols.SignalCheck) return false;
        _priorSignal = prior;
        Volatile.Write(ref s_signalOwner, this);
        Volatile.Write(ref _signalContext, context);
        Interlocked.Exchange(ref _observedSignals, 0);
        if (NativeSymbols.VirtualProtect(slot, 8, ReadWrite, out var protection) == 0) return false;
        var swapped = Interlocked.CompareExchange(ref *(nint*)slot, SignalDetour, prior) == prior;
        NativeSymbols.VirtualProtect(slot, 8, protection, out _);
        if (swapped) Volatile.Write(ref _signalObjective, 1);
        return swapped;
    }

    private void ReleaseSignals()
    {
        Volatile.Write(ref _signalObjective, 0);
        Volatile.Write(ref _signalContext, 0);
        var slot = _symbols.SignalSlot;
        if (!ReadMemory(slot, out nint active) || active != SignalDetour || _priorSignal == 0) return;
        if (NativeSymbols.VirtualProtect(slot, 8, ReadWrite, out var protection) == 0) return;
        Interlocked.CompareExchange(ref *(nint*)slot, _priorSignal, SignalDetour);
        NativeSymbols.VirtualProtect(slot, 8, protection, out _);
    }

    [UnmanagedCallersOnly]
    private static byte OnSignalCheck(nint self)
    {
        byte original = 0;
        try
        {
            var bridge = Volatile.Read(ref s_signalOwner);
            if (bridge is null || bridge._priorSignal == 0) return 0;
            original = ((delegate* unmanaged<nint, byte>)bridge._priorSignal)(self);
            var objective = Volatile.Read(ref bridge._signalObjective);
            if (objective == 0 || (objective == 1 && original == 0)) return original;
            if (!bridge.ScopedQuest(Volatile.Read(ref bridge._signalContext)) ||
                !ReadMemory(self + 0x10, out nint fsm) || !ReadMemory(fsm + 8, out int id) || id != QuestId ||
                !ReadMemory(self + 0x28, out nint signal) || !ReadMemory(signal + 0x20, out ulong hash)) return original;
            var signalBit = hash switch { BossDeathA => 1, BossDeathB => 2, _ => 0 };
            if (signalBit == 0) return original;
            if (objective == 1) return 0;
            Interlocked.Or(ref bridge._observedSignals, signalBit);
            return 1;
        }
        catch { return original; }
    }

    public bool TryClear()
    {
        if (!OnStageThread || !Frame.InQuest || !Frame.Ready || Frame.PermanentDefeat || !ScopedQuest(_context) ||
            !ReadMemory(_symbols.SignalSlot, out nint installed) || installed != SignalDetour) return false;
        if (!_ending)
        {
            _ending = true;
            _combatHooksActive = false;
            _paused = false;
            _conflux.CloseOffer();
            StopRequests(_context, allowBlocking: false);
            ClearPendingEffects(allowBlocking: false);
            foreach (var actor in _actors.Values)
                if (actor.Context == _context) Retire(actor.Handle.Key);
            Volatile.Write(ref _signalObjective, 2);
            _log("survival timer reached victory; released both native boss-death conditions");
        }
        return true;
    }
}
