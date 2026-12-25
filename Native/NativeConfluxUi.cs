using System.Text;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

// Safe Native Conflux (EndlessBuffDebuff, view hash 0xbe3b93a2) bridge.
// Hooks are activated once at startup and gated with a volatile flag (never live-patched during gameplay).
// ConfirmBuff is intercepted and returns immediately without calling the vanilla acquire/save/trophy paths
// (0x14092a120, 0x14092b7c0, 0x140798400), guaranteeing zero vanilla save or trophy contamination.
internal sealed unsafe class NativeConfluxUi
{
    private const uint EndlessBuffDebuffViewHash = 0xbe3b93a2u;
    private const uint EmptyBuffSentinel = 0x887ae0b0u;
    private const int BuffTableMapOffset = 0x3100;
    private const int ConfirmTriggerOffset = 0x3469;
    private const int SelectedBuffOffset = 0x18;
    private const int RemainingPicksOffset = 0x24;
    private const int ActiveViewsBeginOffset = 0x40;
    private const int ActiveViewsEndOffset = 0x48;
    private const int PendingViewsBeginOffset = 0xd8;
    private const int PendingViewsEndOffset = 0xe0;

    [Function(CallingConventions.Microsoft)]
    private delegate void RollBuffsFn(nint endlessMgr, nint outVecU32, int remainingPicks, int count);

    [Function(CallingConventions.Microsoft)]
    private delegate void PopulateBuffCardFn(nint card, uint buffIdHash);

    [Function(CallingConventions.Microsoft)]
    private delegate void ConfirmBuffFn(nint controller);

    private sealed record QueuedCommand(HudCommand Value);

    private readonly NativeSymbols _symbols;
    private readonly Action<string> _log;
    private IHook<RollBuffsFn>? _rollHook;
    private IHook<PopulateBuffCardFn>? _populateHook;
    private IHook<ConfirmBuffFn>? _confirmHook;

    private volatile bool _active;
    private int _offerId;
    private UpgradeCard[] _cards = [];
    private readonly uint[] _placeholderIds = new uint[3];
    private QueuedCommand? _pendingCommand;

    public bool IsAvailable { get; private set; }

    public NativeConfluxUi(NativeSymbols symbols, Action<string> log)
    {
        _symbols = symbols;
        _log = log;
    }

    public void Install(IReloadedHooks hooks)
    {
        if (!_symbols.ConfluxVerified) return;
        try
        {
            (_rollHook = hooks.CreateHook<RollBuffsFn>(OnRollBuffs, (long)_symbols.RollBuffs)).Activate();
            (_populateHook = hooks.CreateHook<PopulateBuffCardFn>(OnPopulateBuffCard, (long)_symbols.PopulateBuffCard)).Activate();
            (_confirmHook = hooks.CreateHook<ConfirmBuffFn>(OnConfirmBuff, (long)_symbols.ConfirmBuff)).Activate();
            IsAvailable = true;
        }
        catch (Exception e)
        {
            _log($"native Conflux UI hook setup failed ({e.GetType().Name}: {e.Message}); falling back to ImGui");
            IsAvailable = false;
        }
    }

    public bool TryOpenOffer(int offerId, UpgradeCard[] cards, int rerolls)
    {
        if (!IsAvailable || cards is null || cards.Length < 3) return false;
        try
        {
            if (!ReadMemory(_symbols.EndlessModeManager, out nint endlessMgr) || (nuint)endlessMgr <= 0x10000 ||
                !ReadMemory(_symbols.EndlessUiState, out nint uiState) || (nuint)uiState <= 0x10000 ||
                !ReadMemory(_symbols.UiViewManager, out nint uiViewMgr) || (nuint)uiViewMgr <= 0x10000)
                return false;

            if (!TryReadPlaceholderBuffIds(endlessMgr, _placeholderIds))
                return false;

            _offerId = offerId;
            _cards = cards;
            Interlocked.Exchange(ref _pendingCommand, null);

            // Reset UI selection state for a clean single-pick offer.
            if (ReadMemory(uiState + SelectedBuffOffset, out uint _))
                *(uint*)(uiState + SelectedBuffOffset) = EmptyBuffSentinel;
            if (ReadMemory(uiState + RemainingPicksOffset, out int _))
                *(int*)(uiState + RemainingPicksOffset) = 1;

            _active = true;
            ((delegate* unmanaged<nint, uint, nint, nint, void>)_symbols.OpenView)(uiViewMgr, EndlessBuffDebuffViewHash, 0, 0);

            if (!IsViewActiveOrPending(uiViewMgr))
            {
                _active = false;
                return false;
            }
            return true;
        }
        catch (Exception e)
        {
            _active = false;
            _log($"native Conflux offer open failed ({e.GetType().Name}: {e.Message}); falling back to ImGui");
            return false;
        }
    }

    public bool TryPollCommand(out HudCommand command)
    {
        var queued = Interlocked.Exchange(ref _pendingCommand, null);
        if (queued is not null)
        {
            command = queued.Value;
            return true;
        }
        command = default;
        return false;
    }

    public void CloseOffer()
    {
        if (!IsAvailable) return;
        _active = false;
        Interlocked.Exchange(ref _pendingCommand, null);
        try
        {
            if (_symbols.EndlessUiState != 0 &&
                ReadMemory(_symbols.EndlessUiState, out nint uiState) && (nuint)uiState > 0x10000 &&
                ReadMemory(uiState + RemainingPicksOffset, out int _))
            {
                *(int*)(uiState + RemainingPicksOffset) = 0;
            }
            if (_symbols.EndlessModeManager != 0 &&
                ReadMemory(_symbols.EndlessModeManager, out nint endlessMgr) && (nuint)endlessMgr > 0x10000 &&
                ReadMemory(endlessMgr + ConfirmTriggerOffset, out byte _))
            {
                *(byte*)(endlessMgr + ConfirmTriggerOffset) = 0;
            }
        }
        catch { /* Best-effort UI state reset. */ }
    }

    private void OnRollBuffs(nint endlessMgr, nint outVecU32, int remainingPicks, int count)
    {
        try
        {
            _rollHook!.OriginalFunction(endlessMgr, outVecU32, remainingPicks, count);
            if (!_active) return;
            if ((nuint)outVecU32 <= 0x10000) return;
            if (!ReadMemory(outVecU32, out nint begin) || !ReadMemory(outVecU32 + 8, out nint end)) return;
            var entries = (int)((end - begin) / sizeof(uint));
            if ((nuint)begin <= 0x10000 || entries < 3) return;
            var dst = (uint*)begin;
            dst[0] = _placeholderIds[0];
            dst[1] = _placeholderIds[1];
            dst[2] = _placeholderIds[2];
        }
        catch { /* Leave engine vector intact on fault. */ }
    }

    private void OnPopulateBuffCard(nint card, uint buffIdHash)
    {
        try
        {
            if (!_active)
            {
                _populateHook!.OriginalFunction(card, buffIdHash);
                return;
            }
            // Do not call OriginalFunction while active so 0x144352678 -> 0x140798400 (save dirty flag) never fires.
            var idx = Array.IndexOf(_placeholderIds, buffIdHash);
            var cards = _cards;
            if (idx < 0 || idx >= cards.Length) return;
            var upgrade = cards[idx];
            var text = upgrade.IsEvolution
                ? $"[EVOLUTION] {upgrade.Title}\n{upgrade.Description}"
                : $"{upgrade.Title} (Lv.{upgrade.Rank})\n{upgrade.Description}";
            TryWriteCardText(card, text);
        }
        catch { /* Preserve populated card layout on text-write fault. */ }
    }

    private void OnConfirmBuff(nint controller)
    {
        try
        {
            if (!_active)
            {
                _confirmHook!.OriginalFunction(controller);
                return;
            }
            // Intentionally DO NOT call OriginalFunction: bypasses 0x14092a120 (apply Conflux buff),
            // 0x14092b7c0 (save-record mutation + trophy 0x51), and 0x140798400 (dirty save flag).
            var choice = 0;
            if (ReadMemory(_symbols.EndlessUiState, out nint uiState) && (nuint)uiState > 0x10000)
            {
                if (ReadMemory(uiState + SelectedBuffOffset, out uint selected))
                {
                    var mapped = Array.IndexOf(_placeholderIds, selected);
                    if (mapped >= 0) choice = mapped;
                }
                if (ReadMemory(uiState + RemainingPicksOffset, out int _))
                    *(int*)(uiState + RemainingPicksOffset) = 0;
            }
            if (ReadMemory(_symbols.EndlessModeManager, out nint endlessMgr) && (nuint)endlessMgr > 0x10000 &&
                ReadMemory(endlessMgr + ConfirmTriggerOffset, out byte _))
            {
                *(byte*)(endlessMgr + ConfirmTriggerOffset) = 0;
            }
            Interlocked.Exchange(ref _pendingCommand, new QueuedCommand(new HudCommand(_offerId, HudAction.Select, choice)));
            _active = false;
        }
        catch (Exception e)
        {
            _active = false;
            _log($"native Conflux confirm fault ({e.GetType().Name}: {e.Message})");
        }
    }

    private void TryWriteCardText(nint card, string text)
    {
        // SetUiText (0x1429f54d0) expects (textWidget*, StringView*{char*, ulong}, uint 0x887ae0b0, int -1)
        // on a resolved child text widget, not ItemEndlessBuffCard* directly. Until child widget offsets
        // on ItemEndlessBuffCard are verified, do not invoke SetUiText with an unverified pointer.
        _ = card;
        _ = text;
    }

    private static bool TryReadPlaceholderBuffIds(nint endlessMgr, uint[] dest)
    {
        if (!ReadMemory(endlessMgr + BuffTableMapOffset, out nint head) || (nuint)head <= 0x10000 ||
            !ReadMemory(endlessMgr + BuffTableMapOffset + 8, out ulong size) || size < 3)
            return false;
        if (!ReadMemory(head, out nint node) || (nuint)node <= 0x10000) return false;

        var found = 0;
        for (var step = 0; step < 64 && found < dest.Length && node != head && (nuint)node > 0x10000; step++)
        {
            if (!ReadMemory(node, out nint next)) break;
            if (ReadMemory(node + 0x10, out uint key) && key != 0 && key != EmptyBuffSentinel)
            {
                var duplicate = false;
                for (var j = 0; j < found; j++)
                    if (dest[j] == key) { duplicate = true; break; }
                if (!duplicate) dest[found++] = key;
            }
            node = next;
        }
        return found == dest.Length;
    }

    private static bool IsViewActiveOrPending(nint uiViewMgr)
    {
        // Active view list: +0x40..+0x48, stride 0x20, view ptr at entry+0, hash at [view+0x148]
        if (ReadMemory(uiViewMgr + ActiveViewsBeginOffset, out nint activeBegin) &&
            ReadMemory(uiViewMgr + ActiveViewsEndOffset, out nint activeEnd) &&
            (nuint)activeBegin > 0x10000 && activeEnd >= activeBegin)
        {
            var count = Math.Min(64, (int)((activeEnd - activeBegin) / 0x20));
            for (var i = 0; i < count; i++)
            {
                if (ReadMemory(activeBegin + i * 0x20, out nint view) && (nuint)view > 0x10000 &&
                    ReadMemory(view + 0x148, out uint hash) && hash == EndlessBuffDebuffViewHash)
                    return true;
            }
        }
        // Pending queue: +0xd8..+0xe0, stride 0x48; scan each entry for EndlessBuffDebuffViewHash
        if (ReadMemory(uiViewMgr + PendingViewsBeginOffset, out nint pendingBegin) &&
            ReadMemory(uiViewMgr + PendingViewsEndOffset, out nint pendingEnd) &&
            (nuint)pendingBegin > 0x10000 && pendingEnd > pendingBegin)
        {
            var pendingCount = Math.Min(32, (int)((pendingEnd - pendingBegin) / 0x48));
            for (var i = 0; i < pendingCount; i++)
            {
                var entry = pendingBegin + i * 0x48;
                for (var off = 0; off < 0x48; off += 4)
                    if (ReadMemory(entry + off, out uint val) && val == EndlessBuffDebuffViewHash)
                        return true;
            }
        }
        return false;
    }
}
