using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge
{
    private const uint CoreEstBankObjectId = 0x7c0000u;
    private const double VfxDebugEffectLifetimeSeconds = 6.0;
    private const double VfxDebugBankLoadTimeoutSeconds = 8.0;
    private const int MaxVfxDebugActive = 16;

    private sealed class VfxDebugBank(uint objectId, string code, nint asset, long loadedAt)
    {
        public readonly uint ObjectId = objectId;
        public readonly string Code = code;
        public nint Asset = asset;
        public readonly long LoadedAt = loadedAt;
    }

    private sealed class ActiveDebugVfx(uint phase, EntityHandle handle, uint bankObjectId, long retireAt)
    {
        public readonly uint Phase = phase;
        public readonly EntityHandle Handle = handle;
        public readonly uint BankObjectId = bankObjectId;
        public long RetireAt = retireAt;
        public int Attempts;
    }

    private readonly ConcurrentQueue<VfxPreviewRequest> _vfxDebugQueue = new();
    private readonly List<ActiveDebugVfx> _vfxDebugActive = new(MaxVfxDebugActive);
    private readonly List<VfxDebugBank> _vfxDebugRetiringBanks = new(4);
    private VfxDebugBank? _vfxDebugCurrentBank;
    private nint _vfxDebugAnchorAsset;
    private uint _vfxDebugPhase;
    private VfxPreviewRequest? _vfxDebugWaiting;
    private long _vfxDebugWaitingStarted;
    private volatile bool _vfxDebugClearRequested;
    private volatile bool _vfxDebugHasWork;
    private VfxDebugState _vfxDebugState = new("Select an effect and click Play", 0, 0, "core");

    private bool HasVfxDebugWork => _vfxDebugHasWork;

    public VfxDebugState GetVfxDebugState() => Volatile.Read(ref _vfxDebugState);

    public void QueueVfxPreview(VfxPreviewRequest request)
    {
        if (!_symbols.SpellEffectsVerified)
        {
            PublishVfxDebugState("Native EST VFX bindings unavailable", 2);
            return;
        }
        // Keep queue fresh so rapid clicking previews the latest selection without backlog.
        while (_vfxDebugQueue.Count >= 4 && _vfxDebugQueue.TryDequeue(out _)) { }
        _vfxDebugQueue.Enqueue(request);
        _vfxDebugHasWork = true;
    }

    public void RequestClearVfxDebug()
    {
        _vfxDebugClearRequested = true;
        _vfxDebugHasWork = true;
    }

    private void ObserveVfxDebugPhase(uint phase)
    {
        if (phase == _vfxDebugPhase) return;
        if (_vfxDebugPhase != 0)
        {
            if (HasVfxDebugWork)
                RetireAllVfxDebug(0, allowBlocking: true);
            // Flush any deferred releases before crossing into a new stage phase so unready handles never span stages.
            if (_context == 0 && !_trainingActive)
                FlushDeferredAssetReleases();
        }
        _vfxDebugPhase = phase;
    }

    private void PublishVfxDebugState(string text, int kind)
    {
        string loaded = _vfxDebugCurrentBank?.Code ?? "core";
        Volatile.Write(ref _vfxDebugState, new VfxDebugState(text, kind, _vfxDebugActive.Count, loaded));
    }

    private void UpdateVfxDebugWorkFlag()
    {
        _vfxDebugHasWork = !_vfxDebugQueue.IsEmpty ||
            _vfxDebugClearRequested ||
            _vfxDebugWaiting is not null ||
            _vfxDebugActive.Count > 0 ||
            _vfxDebugCurrentBank is not null ||
            _vfxDebugRetiringBanks.Count > 0 ||
            _vfxDebugAnchorAsset != 0;
    }

    private void PumpVfxDebug(bool frozen)
    {
        if (!_symbols.SpellEffectsVerified || _symbols.EstExists == 0)
        {
            _vfxDebugHasWork = false;
            return;
        }

        var now = Stopwatch.GetTimestamp();
        uint curPhase = ReadMemory(_symbols.Phase, out uint p) ? p : 0;
        ObserveVfxDebugPhase(curPhase);

        if (_vfxDebugClearRequested)
        {
            _vfxDebugClearRequested = false;
            while (_vfxDebugQueue.TryDequeue(out _)) { }
            _vfxDebugWaiting = null;
            foreach (var eff in _vfxDebugActive)
                eff.RetireAt = now;
            PublishVfxDebugState("Cleared active previews", 0);
        }

        // Retire expired debug Ete00c anchors.
        int retired = 0;
        bool canDestroy = CanCreateObject();
        for (int i = _vfxDebugActive.Count - 1; i >= 0; i--)
        {
            var eff = _vfxDebugActive[i];
            if (!Live(eff.Handle))
            {
                if (ConfirmedEffectDead(eff.Handle))
                    _vfxDebugActive.RemoveAt(i);
                continue;
            }
            if (canDestroy && now >= eff.RetireAt && (eff.Phase != curPhase || !frozen) && retired < 4)
            {
                eff.RetireAt = now + Stopwatch.Frequency / 2;
                eff.Attempts++;
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(eff.Handle.Object);
                if (eff.Attempts >= 6) eff.RetireAt = now + Stopwatch.Frequency * 3;
                retired++;
            }
        }

        // Release retiring banks and fallback anchor asset only after active effects referencing them are confirmed dead.
        ReleaseRetiredVfxDebugBanks();
        if (_vfxDebugActive.Count == 0 && _vfxDebugWaiting is null && _vfxDebugQueue.IsEmpty && _vfxDebugAnchorAsset != 0)
        {
            // Keep anchor cached while phase stays active; only release on phase change / RetireAllVfxDebug.
        }

        if (frozen || !canDestroy || curPhase == 0)
        {
            UpdateVfxDebugWorkFlag();
            return;
        }

        // Grab newest queued request (replaces any stale waiting request).
        while (_vfxDebugQueue.TryDequeue(out var next))
        {
            _vfxDebugWaiting = next;
            _vfxDebugWaitingStarted = now;
        }

        if (_vfxDebugWaiting is not { } req)
        {
            UpdateVfxDebugWorkFlag();
            return;
        }

        // Ensure player character is live in the current scene (Folca, Training, any mission, or Survivors).
        if (!TryGetPlayer(out nint playerBeh, out _) || !TryPosition(playerBeh, out Vector3 playerPos) || !Encounters.ValidPosition(playerPos))
        {
            _vfxDebugWaiting = null;
            PublishVfxDebugState("No active player character in this scene", 2);
            UpdateVfxDebugWorkFlag();
            return;
        }

        // Ensure Ete00c (0x4e00c) anchor asset is available even in towns/training where it may not be pre-resident.
        if (!EnsureVfxAnchorAssetReady(now, out nint anchorAsset))
        {
            if (Stopwatch.GetElapsedTime(_vfxDebugWaitingStarted, now).TotalSeconds > VfxDebugBankLoadTimeoutSeconds)
            {
                _vfxDebugWaiting = null;
                PublishVfxDebugState("Timed out loading Ete00c anchor asset", 2);
            }
            UpdateVfxDebugWorkFlag();
            return;
        }

        // Ensure bank asset is loaded when previewing non-core banks (pl####, em####, so####).
        if (req.BankObjectId != CoreEstBankObjectId)
        {
            if (_vfxDebugCurrentBank is null || _vfxDebugCurrentBank.ObjectId != req.BankObjectId)
            {
                ReleaseAssetHandle(anchorAsset);
                if (_vfxDebugCurrentBank is not null)
                    _vfxDebugRetiringBanks.Add(_vfxDebugCurrentBank);
                nint asset = 0;
                ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&asset, req.BankObjectId, 0);
                if (asset == 0)
                {
                    _vfxDebugCurrentBank = null;
                    _vfxDebugWaiting = null;
                    PublishVfxDebugState($"LoadObject refused {req.BankCode} (0x{req.BankObjectId:x})", 2);
                    UpdateVfxDebugWorkFlag();
                    return;
                }
                _vfxDebugCurrentBank = new VfxDebugBank(req.BankObjectId, req.BankCode, asset, now);
                PublishVfxDebugState($"Loading {req.BankCode} ({req.OwnerName})...", 0);
                UpdateVfxDebugWorkFlag();
                return;
            }

            bool ready = _vfxDebugCurrentBank.Asset != 0 &&
                TryAssetSlots(_vfxDebugCurrentBank.Asset, out var readyFn, out _) &&
                ((delegate* unmanaged<nint, byte>)readyFn)(_vfxDebugCurrentBank.Asset) != 0;
            if (!ready)
            {
                ReleaseAssetHandle(anchorAsset);
                if (Stopwatch.GetElapsedTime(_vfxDebugWaitingStarted, now).TotalSeconds > VfxDebugBankLoadTimeoutSeconds)
                {
                    _vfxDebugWaiting = null;
                    PublishVfxDebugState($"Timed out loading bank {req.BankCode}", 2);
                }
                UpdateVfxDebugWorkFlag();
                return;
            }
        }

        _vfxDebugWaiting = null;
        if (!HasEst(req.BankObjectId, req.EffectId))
        {
            ReleaseAssetHandle(anchorAsset);
            PublishVfxDebugState($"EST #{req.EffectId} (0x{req.EffectId:x}) not in {req.BankCode}", 2);
            UpdateVfxDebugWorkFlag();
            return;
        }

        if (_vfxDebugActive.Count >= MaxVfxDebugActive)
            _vfxDebugActive[0].RetireAt = now;

        TrySpawnVfxDebugInFront(req, playerPos, curPhase, anchorAsset);
        UpdateVfxDebugWorkFlag();
    }

    private bool EnsureVfxAnchorAssetReady(long now, out nint ownedAsset)
    {
        ownedAsset = 0;
        nint resident = 0;
        ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadResidentAsset)(&resident, ChainBurstObjectId, 0);
        if (resident != 0)
        {
            ownedAsset = resident;
            return true;
        }

        if (_vfxDebugAnchorAsset == 0)
        {
            nint loaded = 0;
            ((delegate* unmanaged<nint*, uint, uint, nint*>)_symbols.LoadObject)(&loaded, ChainBurstObjectId, 0);
            _vfxDebugAnchorAsset = loaded;
            if (_vfxDebugAnchorAsset != 0)
                PublishVfxDebugState("Loading VFX anchor (chainburst)...", 0);
            return false;
        }

        if (!TryAssetSlots(_vfxDebugAnchorAsset, out var readyFn, out _) ||
            ((delegate* unmanaged<nint, byte>)readyFn)(_vfxDebugAnchorAsset) == 0)
            return false;

        if (ReadMemory(_vfxDebugAnchorAsset, out nint aVt) && _symbols.IsVtable(aVt) &&
            ReadMemory(aVt + 0x60, out nint addRefFn) && _symbols.IsCode(addRefFn))
        {
            ((delegate* unmanaged<nint, void>)addRefFn)(_vfxDebugAnchorAsset);
            ownedAsset = _vfxDebugAnchorAsset;
            return true;
        }
        _ = now;
        return false;
    }

    private void ReleaseAssetHandle(nint asset) => ReleaseAssetSafely(asset);

    private void TrySpawnVfxDebugInFront(VfxPreviewRequest req, Vector3 playerPos, uint phase, nint anchorAsset)
    {
        var owned = anchorAsset;
        try
        {
            Vector3 forward = ReadCameraForwardHorizontal();
            float dist = Math.Clamp(req.DistanceMeters, 1.5f, 22f);
            float height = Math.Clamp(req.HeightMeters, -1f, 8f);
            Vector3 site = new(playerPos.X + forward.X * dist, playerPos.Y + height, playerPos.Z + forward.Z * dist);
            float yaw = MathF.Atan2(forward.X, forward.Z);

            // Origin-anchored pure-identity Ete00c (0,0,0) with yaw+site in SpawnSpellEstVfx mat so BOTH
            // jointId == -2 and jointId >= -1 EST records stay 100% visible at exact 1 * site facing camera yaw.
            // Node-following effects (IsFollowAnchorEffect, e.g. pl0500 #1051) instead get the Ete00c at the site (Mode B),
            // because placed at the origin they render at the map origin.
            bool followAnchor = IsFollowAnchorEffect(req.BankObjectId, req.EffectId);
            var anchorAt = followAnchor ? site : Vector3.Zero;
            var scratch = stackalloc byte[0xcf];
            var desc = (byte*)(((nuint)scratch + 15) & ~(nuint)15);
            NativeMemory.Clear(desc, 0xc0);
            var transform = (float*)desc;
            transform[0] = transform[5] = transform[10] = transform[15] = 1f;
            (transform[16], transform[17], transform[18], transform[19]) = (anchorAt.X, anchorAt.Y, anchorAt.Z, 1f);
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
            var eteObj = ((delegate* unmanaged<nint, nint*, nint*, byte*, nint>)_symbols.CreateObject)(_symbols.ObjectManager, name, &owned, desc);
            ReleaseAssetHandle(owned);
            owned = 0;
            if (eteObj == 0)
            {
                PublishVfxDebugState("CreateObject refused preview anchor", 2);
                return;
            }

            if (!ReadMemory(eteObj + ObjectHandle, out EntityHandle handle) || handle.Object != eteObj || !Live(handle) ||
                !ReadMemory(eteObj + ObjectBehavior, out nint eteBh) ||
                !ReadMemory(eteBh, out nint vtable) || vtable != _symbols.Ete00cVtable)
            {
                ((delegate* unmanaged<nint, void>)_symbols.DestroyObject)(eteObj);
                PublishVfxDebugState("Preview anchor vtable mismatch", 2);
                return;
            }

            if (ReadMemory(eteBh + 0x6dc, out float _) && ReadMemory(eteBh + 0x6e0, out float _))
            {
                *(float*)(eteBh + 0x6dc) = 12f;
                *(float*)(eteBh + 0x6e0) = 12f;
            }

            var now = Stopwatch.GetTimestamp();
            var entry = new ActiveDebugVfx(phase, handle, req.BankObjectId,
                now + (long)(VfxDebugEffectLifetimeSeconds * Stopwatch.Frequency));
            _vfxDebugActive.Add(entry);

            bool anchorRotated = followAnchor && MathF.Abs(yaw) > 0.0001f && float.IsFinite(yaw);
            if (anchorRotated)
            {
                TrySetModelRot(eteBh, new Vector3(0f, yaw, 0f));
                TryUpdateModelMatrix(eteBh);
            }
            if (SpawnSpellEstVfx(eteBh, req.BankObjectId, req.EffectId, site, attachToAnchor: followAnchor, yawRadians: anchorRotated ? 0f : yaw))
            {
                PublishVfxDebugState($"Playing {req.BankCode} #{req.EffectId} (0x{req.EffectId:x}) at {dist:0.0}m{(followAnchor ? " (anchor follow)" : "")}", 1);
            }
            else
            {
                entry.RetireAt = now;
                PublishVfxDebugState($"SpawnEstVfx declined {req.BankCode} #{req.EffectId}", 2);
            }
        }
        catch (Exception e)
        {
            ReleaseAssetHandle(owned);
            PublishVfxDebugState($"Preview fault: {e.GetType().Name}", 2);
            _log($"vfx debug preview fault ({e.GetType().Name}: {e.Message})");
        }
    }

    private Vector3 ReadCameraForwardHorizontal()
    {
        if (TryActiveCamera(out var cam) &&
            ReadMemory(cam + 0x10, out Vector3 camPos) &&
            ReadMemory(cam + 0x20, out Vector3 camTgt))
        {
            var dir = camTgt - camPos;
            dir.Y = 0f;
            float lenSq = dir.LengthSquared();
            if (float.IsFinite(lenSq) && lenSq > 0.001f)
                return dir / MathF.Sqrt(lenSq);
        }
        return new Vector3(0f, 0f, 1f);
    }

    private void RetireAllVfxDebug(nint context, bool allowBlocking = false)
    {
        _ = context;
        var now = Stopwatch.GetTimestamp();
        while (_vfxDebugQueue.TryDequeue(out _)) { }
        _vfxDebugWaiting = null;
        foreach (var eff in _vfxDebugActive)
            eff.RetireAt = now;
        if (_vfxDebugCurrentBank is not null)
        {
            _vfxDebugRetiringBanks.Add(_vfxDebugCurrentBank);
            _vfxDebugCurrentBank = null;
        }
        if (_vfxDebugAnchorAsset != 0 && !_vfxDebugActive.Any(e => !ConfirmedEffectDead(e.Handle)))
        {
            ReleaseAssetSafely(_vfxDebugAnchorAsset, allowBlocking);
            _vfxDebugAnchorAsset = 0;
        }
        ReleaseRetiredVfxDebugBanks(allowBlocking);
        UpdateVfxDebugWorkFlag();
    }

    private void ReleaseRetiredVfxDebugBanks(bool allowBlocking = false)
    {
        for (int i = _vfxDebugRetiringBanks.Count - 1; i >= 0; i--)
        {
            var bank = _vfxDebugRetiringBanks[i];
            if (_vfxDebugActive.Any(e => e.BankObjectId == bank.ObjectId && !ConfirmedEffectDead(e.Handle)))
                continue;
            var asset = bank.Asset;
            bank.Asset = 0;
            ReleaseAssetSafely(asset, allowBlocking);
            _vfxDebugRetiringBanks.RemoveAt(i);
        }
    }
}
