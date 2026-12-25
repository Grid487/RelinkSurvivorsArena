using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;

namespace ChaosSurvivors;

/// <summary>
/// Genuine native GBFR 2.1.1 <c>MenuPauseTop</c> entry (<c>Chaos++ Survivors</c>) using the proven 7-hook
/// no-allocation architecture (plus verified read-only <c>ControllerPauseTop</c> open-state probe).
/// No native allocations, prefab edits, global text-table edits, or fake overlay drawing.
/// </summary>
internal sealed unsafe class NativeMainMenu : IDisposable
{
    // Verified GBFR 2.1.1 (Steam build 26700131):
    internal const string VerifiedExeSha256 = "05D5145ACE3A6F8CB42DFB2FF0FC83BA4607DD821BC5A701F4DEC124F5642F92";
    internal const int Carrier = 1;
    internal const uint CarrierText = 0x9bab31f0u;
    internal const uint EmptyHash = 0x887ae0b0u;
    internal const int BadgeShowState = 0x10;
    internal const string Label = "Chaos++ Survivors";

    internal const string BuildSig = "4157415641554154565755534883ec68";
    internal const string SizeSig = "415741564154565755534883ec204889";
    internal const string VisualSig = "4157415641554154565755534883ec28";
    internal const string LookupSig = "56448b59304521c3488b71184c89d848";
    internal const string MetadataSig = "564883ec504889d64489442424488d05";
    internal const string DispatchSig = "4157415641545657534881ec88000000";
    internal const string AlternateSig = "56574881ec1801000085d20f88860100";
    internal const string BuildSizeCallSig = "e86c9285ff80be40030000000f84db00";
    internal const string BadgeSetterSig = "56574883ec2889d74889ce488b412048";

    internal readonly record struct HookTargetSpec(string Name, long Va, string ExpectedHex);

    internal enum LiveCodeState
    {
        Invalid,
        Clean,
        DetouredNearJmp,
        DetouredIndirectJmp,
        DetouredAbsIndirectJmp,
        DetouredPushRet,
    }

    // Verified directly from MenuPauseTop::Build's mode bitmask table at 0x14604b300 (bit 1 = 0x0002) in v2.1.1.
    // Note: id=1 (Carrier) is modes 6/10 only, and id=8 moved to mode 13 in v2.1.1 (shifting old 8..11 -> 9..12).
    // Standard offline town mode 1 emits a strictly ascending subset of [0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12];
    // 20 and 25 also carry bit 1 when their conditional flags are active.
    private static readonly int[] ModeOneAllowedIds = [0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 20, 25];

    // MenuPauseTop hook / vtable / global addresses (v2.1.1).
    internal const long ImageBaseVa = 0x140000000;
    internal const long BuildVa = 0x1431f0460;
    internal const long SizeVa = 0x142a49af0;
    internal const long VisualVa = 0x143d34730;
    internal const long LookupVa = 0x1402aee90;
    internal const long MetadataVa = 0x143d34a70;
    internal const long DispatchVa = 0x143d34b90;
    internal const long AlternateVa = 0x143d35030;
    internal const long BuildSizeCallVa = 0x1431f087f;
    internal const long BadgeSetterVa = 0x143a05800;
    internal const long MenuVtableVa = 0x14604b0b0;
    private const long PauseMgrGlobalVa = 0x147d4e8e0;

    internal static readonly HookTargetSpec[] HookTargets =
    [
        new("Build", BuildVa, BuildSig),
        new("Size", SizeVa, SizeSig),
        new("Visual", VisualVa, VisualSig),
        new("Lookup", LookupVa, LookupSig),
        new("Metadata", MetadataVa, MetadataSig),
        new("Dispatch", DispatchVa, DispatchSig),
        new("Alternate", AlternateVa, AlternateSig),
    ];

    // Read-only ControllerPauseTop open-state probe (v2.1.1).
    private const uint PauseTopContainerHash = 0x54f6fb50u;
    private const int ControllerPauseTopVtableRva = 0x5d36218;
    private const int UiManagerGlobalRva = 0x7d29108;
    private const int FindUiContainerRva = 0xaa2d40;
    private const int PauseMenuStateGlobalRva = 0x7d4e948;

    private const int CtrlEnableBitsOffset = 0x20;
    private const uint CtrlEnableBothMask = 0x6u;
    private const int CtrlStateOffset = 0x188;
    private const int CtrlStateOpen = 2;
    private const int PauseStateIsTopOffset = 0x2f;

    private const long OpenRequestTtlMs = 1000;

    private readonly nint _base;
    private readonly uint _textStart;
    private readonly uint _textEnd;
    private readonly nint _controllerVtable;
    private readonly nint _uiManagerGlobal;
    private readonly nint _findUiContainer;
    private readonly nint _pauseMenuStateGlobal;
    private readonly string? _exePath;
    private readonly Action<string>? _log;
    private readonly bool _probeVerified;

    private readonly List<object> _roots = [];
    private Func<bool>? _canInsert;
    private Func<bool>? _shouldShowBadge;
    private Func<string>? _describeIneligible;
    private Action<nint, int>? _badgeSetter;
    private nint _label;
    private int _labelByteLength;
    private volatile bool _enabled;
    private bool _hooksInstalled;
    private nint _insertedMenu;
    private int _insertedRow = -1;
    private long _openRequestUntilMs;
    private string? _lastDiagnostic;

    [ThreadStatic] private static nint t_buildMenu;
    [ThreadStatic] private static bool t_customVisual;

    [Function(CallingConventions.Microsoft)] private delegate void BuildFn(nint controller);
    [Function(CallingConventions.Microsoft)] private delegate void SizeFn(nint menu, int count, byte refresh);
    [Function(CallingConventions.Microsoft)] private delegate void VisualFn(nint menu, nint row, int index);
    [Function(CallingConventions.Microsoft)] private delegate nint LookupFn(nint manager, nint output, uint key, uint subkey);
    [Function(CallingConventions.Microsoft)] private delegate void MetadataFn(nint menu, nint output, int index);
    [Function(CallingConventions.Microsoft)] private delegate void DispatchFn(nint menu, int index);

    private IHook<BuildFn>? _build;
    private IHook<SizeFn>? _size;
    private IHook<VisualFn>? _visual;
    private IHook<LookupFn>? _lookup;
    private IHook<MetadataFn>? _metadata;
    private IHook<DispatchFn>? _dispatch;
    private IHook<DispatchFn>? _alternate;

    public bool IsProbeVerified => _probeVerified;
    public bool IsHookEnabled => _enabled;
    public bool HasPendingOpenRequest
    {
        get
        {
            long until = Volatile.Read(ref _openRequestUntilMs);
            return until != 0 && Environment.TickCount64 <= until;
        }
    }

    internal NativeMainMenu(
        nint imageBase,
        uint textStart,
        uint textEnd,
        nint controllerVtable,
        nint uiManagerGlobal,
        nint findUiContainer,
        nint pauseMenuStateGlobal,
        string? exePath,
        bool probeVerified,
        Action<string>? log)
    {
        _base = imageBase;
        _textStart = textStart;
        _textEnd = textEnd;
        _controllerVtable = controllerVtable;
        _uiManagerGlobal = uiManagerGlobal;
        _findUiContainer = findUiContainer;
        _pauseMenuStateGlobal = pauseMenuStateGlobal;
        _exePath = exePath;
        _probeVerified = probeVerified;
        _log = log;
    }

    public static NativeMainMenu CreateForCurrentProcess(Action<string>? log = null)
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            var module = process.MainModule;
            if (module is null ||
                !string.Equals(module.ModuleName, "granblue_fantasy_relink.exe", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrEmpty(module.FileName))
            {
                log?.Invoke("native-main-menu: disabled (unexpected process module)");
                return new NativeMainMenu(0, 0, 0, 0, 0, 0, 0, null, false, log);
            }

            var b = module.BaseAddress;
            TryReadTextSection(module.FileName, out uint textStart, out uint textEnd);
            bool probeOk = VerifyOnDiskExecutable(module.FileName);
            if (!probeOk)
                log?.Invoke("native-main-menu: ControllerPauseTop read-only probe signatures did not match GBFR 2.1.1");
            return new NativeMainMenu(
                b,
                textStart,
                textEnd,
                b + ControllerPauseTopVtableRva,
                b + UiManagerGlobalRva,
                b + FindUiContainerRva,
                b + PauseMenuStateGlobalRva,
                module.FileName,
                probeOk,
                log);
        }
        catch (Exception ex)
        {
            log?.Invoke($"native-main-menu: init failed ({ex.GetType().Name}: {ex.Message})");
            return new NativeMainMenu(0, 0, 0, 0, 0, 0, 0, null, false, log);
        }
    }

    public void InstallHooks(
        IReloadedHooks hooks,
        Func<bool> canInsert,
        Func<bool> shouldShowBadge,
        Func<string>? describeIneligible = null)
    {
        if (_hooksInstalled) return;
        _hooksInstalled = true;
        _canInsert = canInsert;
        _shouldShowBadge = shouldShowBadge;
        _describeIneligible = describeIneligible;
        try
        {
            if (_base == 0 || string.IsNullOrEmpty(_exePath) || !File.Exists(_exePath))
            {
                _log?.Invoke("native-main-menu: hooks disabled (executable path unavailable); F4 unchanged");
                return;
            }
            if (!VerifyExeSha256(_exePath))
            {
                _log?.Invoke("native-main-menu: executable SHA-256 mismatch; hooks disabled, F4 unchanged");
                return;
            }
            if (!VerifyOnDiskHookTargets(_exePath, out bool badgeSetterDiskOk, out string? diskFailure))
            {
                _log?.Invoke($"native-main-menu: {diskFailure ?? "on-disk signature mismatch"}; hooks disabled, F4 unchanged");
                return;
            }
            if (!VerifyLiveHookTargets(out int detouredCount, out string? liveFailure))
            {
                _log?.Invoke($"native-main-menu: {liveFailure ?? "live hook target mismatch"}; hooks disabled, F4 unchanged");
                return;
            }

            // Optional authentic native '!' / New badge helper (0x143a05800).
            if (badgeSetterDiskOk)
            {
                nint badgeAddr = At(BadgeSetterVa);
                var badgeExpected = Convert.FromHexString(BadgeSetterSig);
                if (IsCode(badgeAddr) && IsCode(badgeAddr + badgeExpected.Length - 1) &&
                    InspectLiveCodeTarget(badgeAddr, badgeExpected, out _) != LiveCodeState.Invalid)
                {
                    var badgeFn = (delegate* unmanaged<nint, int, void>)badgeAddr;
                    _badgeSetter = (widget, state) => badgeFn(widget, state);
                }
            }

            // Process-lifetime UTF-8 buffer. Native text assignment copies the string view.
            var labelBytes = Encoding.UTF8.GetBytes(Label);
            _label = Marshal.AllocHGlobal(labelBytes.Length + 1);
            Marshal.Copy(labelBytes, 0, _label, labelBytes.Length);
            Marshal.WriteByte(_label, labelBytes.Length, 0);
            _labelByteLength = labelBytes.Length;

            _lookup = Make<LookupFn>(hooks, Lookup, LookupVa);
            _visual = Make<VisualFn>(hooks, Visual, VisualVa);
            _metadata = Make<MetadataFn>(hooks, Metadata, MetadataVa);
            _dispatch = Make<DispatchFn>(hooks, Dispatch, DispatchVa);
            _alternate = Make<DispatchFn>(hooks, Alternate, AlternateVa);
            _size = Make<SizeFn>(hooks, Size, SizeVa);
            _build = Make<BuildFn>(hooks, Build, BuildVa);

            // Consumer hooks become active BEFORE any producer can insert a row.
            _lookup.Activate();
            _visual.Activate();
            _metadata.Activate();
            _dispatch.Activate();
            _alternate.Activate();
            _size.Activate();
            _build.Activate();

            _enabled = true;
            _log?.Invoke($"native-main-menu: genuine MenuPauseTop entry armed (v2.1.1, mode 1, badge={_badgeSetter is not null}, liveDetours={detouredCount}/{HookTargets.Length})");
        }
        catch (Exception ex)
        {
            _enabled = false;
            _log?.Invoke($"native-main-menu: disabled ({ex.GetType().Name}: {ex.Message})");
        }
    }

    public void RequestOpen() =>
        Interlocked.Exchange(ref _openRequestUntilMs, Environment.TickCount64 + OpenRequestTtlMs);

    public bool TryConsumeOpenRequest()
    {
        long until = Interlocked.Exchange(ref _openRequestUntilMs, 0);
        return until != 0 && Environment.TickCount64 <= until;
    }

    public void Dispose()
    {
        _enabled = false;
        Volatile.Write(ref _openRequestUntilMs, 0);
        Volatile.Write(ref _insertedMenu, 0);
        Volatile.Write(ref _insertedRow, -1);
        Volatile.Write(ref _lastDiagnostic, null);
        try { _build?.Disable(); } catch { }
        try { _size?.Disable(); } catch { }
        try { _alternate?.Disable(); } catch { }
        try { _dispatch?.Disable(); } catch { }
        try { _metadata?.Disable(); } catch { }
        try { _visual?.Disable(); } catch { }
        try { _lookup?.Disable(); } catch { }
        // Intentionally retain _label for process lifetime so no native string view can ever dangle.
    }

    /// <summary>Read-only check: true only when the root ESC Main Menu (<c>ControllerPauseTop</c>) is open.</summary>
    public bool IsMenuOpen()
    {
        if (!_probeVerified) return false;
        if (!TryRead(_pauseMenuStateGlobal, out nint pauseState) || (nuint)pauseState <= 0x10000 ||
            !TryReadByte(pauseState + PauseStateIsTopOffset, out byte isTop) || isTop == 0)
            return false;
        if (!TryRead(_uiManagerGlobal, out nint uiMgr) || (nuint)uiMgr <= 0x10000)
            return false;

        nint container = 0;
        ((delegate* unmanaged<nint, nint*, uint, void>)_findUiContainer)(uiMgr, &container, PauseTopContainerHash);
        if ((nuint)container <= 0x10000 ||
            !TryRead(container + 0x18, out nint begin) ||
            !TryRead(container + 0x20, out nint end) ||
            (nuint)begin <= 0x10000 || end <= begin)
            return false;

        int entries = (int)Math.Min(64, (end - begin) / 0x10);
        for (int i = 0; i < entries; i++)
        {
            if (!TryRead(begin + i * 0x10, out nint comp) || (nuint)comp <= 0x10000)
                continue;
            if (!TryRead(comp, out nint vt) || vt != _controllerVtable)
                continue;
            if (!TryReadInt(comp + CtrlStateOffset, out int ctrlState) || ctrlState != CtrlStateOpen)
                return false;
            if (!TryReadUInt(comp + CtrlEnableBitsOffset, out uint enableBits) ||
                (enableBits & CtrlEnableBothMask) != CtrlEnableBothMask)
                return false;
            return true;
        }
        return false;
    }

    private IHook<T> Make<T>(IReloadedHooks hooks, T fn, long va) where T : Delegate
    {
        _roots.Add(fn);
        return hooks.CreateHook(fn, (long)At(va));
    }

    private nint At(long va) => _base + (nint)(va - ImageBaseVa);

    private bool IsCode(nint address)
    {
        long rel = address - _base;
        return _textEnd > _textStart && rel >= _textStart && rel < _textEnd;
    }

    internal static bool VerifyExeSha256(string executablePath)
    {
        if (string.IsNullOrEmpty(executablePath) || !File.Exists(executablePath)) return false;
        using var exe = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Convert.ToHexString(SHA256.HashData(exe)).Equals(VerifiedExeSha256, StringComparison.Ordinal);
    }

    /// <summary>
    /// Verifies all 7 hook prologues, <c>BuildSizeCallVa</c>, <c>MenuVtableVa</c> (+0xb0/+0xb8/+0xe8/+0xf0),
    /// and optional <c>BadgeSetterVa</c> against the on-disk PE file so sibling mods already hooking live prologues
    /// never invalidate verification.
    /// </summary>
    internal static bool VerifyOnDiskHookTargets(
        string executablePath,
        out bool badgeSetterVerified,
        out string? failureReason)
    {
        badgeSetterVerified = false;
        failureReason = null;
        if (string.IsNullOrEmpty(executablePath) || !File.Exists(executablePath))
        {
            failureReason = "on-disk executable missing";
            return false;
        }
        using var stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (!TryReadPeLayout(stream, out ulong peImageBase, out var sections))
        {
            failureReason = "invalid PE header";
            return false;
        }

        bool MatchVa(long va, string hex)
        {
            var expected = Convert.FromHexString(hex);
            Span<byte> actual = stackalloc byte[expected.Length];
            return ReadPeRva(stream, sections, (uint)(va - ImageBaseVa), actual) && actual.SequenceEqual(expected);
        }

        bool MatchPtr(long vtableVa, int offset, long expectedTargetVa)
        {
            Span<byte> buf = stackalloc byte[8];
            if (!ReadPeRva(stream, sections, (uint)(vtableVa + offset - ImageBaseVa), buf)) return false;
            return MemoryMarshal.Read<ulong>(buf) == peImageBase + (ulong)(expectedTargetVa - ImageBaseVa);
        }

        foreach (var spec in HookTargets)
        {
            if (!MatchVa(spec.Va, spec.ExpectedHex))
            {
                failureReason = $"on-disk {spec.Name} signature mismatch at 0x{spec.Va:x}";
                return false;
            }
        }
        if (!MatchVa(BuildSizeCallVa, BuildSizeCallSig))
        {
            failureReason = $"on-disk BuildSizeCall signature mismatch at 0x{BuildSizeCallVa:x}";
            return false;
        }
        if (!MatchPtr(MenuVtableVa, 0xb0, VisualVa) ||
            !MatchPtr(MenuVtableVa, 0xb8, MetadataVa) ||
            !MatchPtr(MenuVtableVa, 0xe8, DispatchVa) ||
            !MatchPtr(MenuVtableVa, 0xf0, AlternateVa))
        {
            failureReason = $"on-disk MenuPauseTop vtable mismatch at 0x{MenuVtableVa:x}";
            return false;
        }

        badgeSetterVerified = MatchVa(BadgeSetterVa, BadgeSetterSig);
        return true;
    }

    /// <summary>
    /// Inspects live executable bytes at <paramref name="address"/> to ensure Reloaded.Hooks can safely chain on top:
    /// accepts either the unmodified prologue or a valid x64 detour (<c>E9 rel32</c>, <c>FF 25 disp32</c>,
    /// Reloaded.Hooks <c>FF 24 25 abs32</c> (<c>jmp qword ptr [qword abs32]</c>), or
    /// <c>push lo32; mov [rsp+4], hi32; ret</c>) targeting readable memory.
    /// </summary>
    internal static LiveCodeState InspectLiveCodeTarget(nint address, ReadOnlySpan<byte> expected, out string detail)
    {
        if (expected.Length == 0 || (nuint)address <= 0x10000)
        {
            detail = "invalid address";
            return LiveCodeState.Invalid;
        }
        Span<byte> live = expected.Length <= 64 ? stackalloc byte[expected.Length] : new byte[expected.Length];
        if (!TryReadBytes(address, live))
        {
            detail = "unreadable";
            return LiveCodeState.Invalid;
        }
        if (live.SequenceEqual(expected))
        {
            detail = "clean";
            return LiveCodeState.Clean;
        }
        if (live.Length >= 5 && live[0] == 0xE9)
        {
            int rel32 = MemoryMarshal.Read<int>(live[1..5]);
            nint target = unchecked(address + 5 + rel32);
            if ((nuint)target > 0x10000 && TryReadByte(target, out _))
            {
                detail = $"E9->0x{(nuint)target:x}";
                return LiveCodeState.DetouredNearJmp;
            }
            detail = $"E9 invalid target 0x{(nuint)target:x}";
            return LiveCodeState.Invalid;
        }
        int rexOff = live[0] == 0x48 ? 1 : 0;
        if (live.Length >= rexOff + 6 && live[rexOff] == 0xFF && live[rexOff + 1] == 0x25)
        {
            int disp32 = MemoryMarshal.Read<int>(live[(rexOff + 2)..(rexOff + 6)]);
            nint ptrSlot = unchecked(address + rexOff + 6 + disp32);
            if ((nuint)ptrSlot > 0x10000 && TryRead(ptrSlot, out nint target) &&
                (nuint)target > 0x10000 && TryReadByte(target, out _))
            {
                detail = $"FF25->0x{(nuint)target:x}";
                return LiveCodeState.DetouredIndirectJmp;
            }
            detail = $"FF25 invalid target via 0x{(nuint)ptrSlot:x}";
            return LiveCodeState.Invalid;
        }
        if (live.Length >= rexOff + 7 && live[rexOff] == 0xFF && live[rexOff + 1] == 0x24 && live[rexOff + 2] == 0x25)
        {
            nint ptrSlot = MemoryMarshal.Read<int>(live[(rexOff + 3)..(rexOff + 7)]);
            if ((nuint)ptrSlot > 0x10000 && TryRead(ptrSlot, out nint target) &&
                (nuint)target > 0x10000 && TryReadByte(target, out _))
            {
                detail = $"FF2425[0x{(nuint)ptrSlot:x}]->0x{(nuint)target:x}";
                return LiveCodeState.DetouredAbsIndirectJmp;
            }
            detail = $"FF2425 invalid target via 0x{(nuint)ptrSlot:x}";
            return LiveCodeState.Invalid;
        }
        if (live.Length >= 14 &&
            live[0] == 0x68 &&
            live[5] == 0xC7 && live[6] == 0x44 && live[7] == 0x24 && live[8] == 0x04 &&
            live[13] == 0xC3)
        {
            uint lo = MemoryMarshal.Read<uint>(live[1..5]);
            uint hi = MemoryMarshal.Read<uint>(live[9..13]);
            nint target = unchecked((nint)((ulong)lo | ((ulong)hi << 32)));
            if ((nuint)target > 0x10000 && TryReadByte(target, out _))
            {
                detail = $"push-ret->0x{(nuint)target:x}";
                return LiveCodeState.DetouredPushRet;
            }
            detail = $"push-ret invalid target 0x{(nuint)target:x}";
            return LiveCodeState.Invalid;
        }
        detail = $"unexpected bytes {Convert.ToHexString(live)}";
        return LiveCodeState.Invalid;
    }

    internal bool VerifyLiveHookTargets(out int detouredCount, out string? failureReason)
    {
        detouredCount = 0;
        failureReason = null;

        foreach (var spec in HookTargets)
        {
            var expected = Convert.FromHexString(spec.ExpectedHex);
            nint addr = At(spec.Va);
            if (!IsCode(addr) || !IsCode(addr + expected.Length - 1))
            {
                failureReason = $"live {spec.Name} address 0x{(nuint)addr:x} outside .text";
                return false;
            }
            var state = InspectLiveCodeTarget(addr, expected, out string detail);
            if (state == LiveCodeState.Invalid)
            {
                failureReason = $"live {spec.Name} prologue unsafe for detour chaining ({detail})";
                return false;
            }
            if (state != LiveCodeState.Clean)
                detouredCount++;
        }

        var callExpected = Convert.FromHexString(BuildSizeCallSig);
        nint callAddr = At(BuildSizeCallVa);
        if (!IsCode(callAddr) || !IsCode(callAddr + callExpected.Length - 1))
        {
            failureReason = $"live BuildSizeCall address 0x{(nuint)callAddr:x} outside .text";
            return false;
        }
        Span<byte> liveCall = stackalloc byte[callExpected.Length];
        if (!TryReadBytes(callAddr, liveCall))
        {
            failureReason = "live BuildSizeCall unreadable";
            return false;
        }
        bool callOk = liveCall.SequenceEqual(callExpected);
        if (!callOk && liveCall[0] == 0xE8 && liveCall[5..].SequenceEqual(callExpected.AsSpan(5)))
        {
            nint callTarget = unchecked(callAddr + 5 + MemoryMarshal.Read<int>(liveCall[1..5]));
            callOk = (nuint)callTarget > 0x10000 && TryReadByte(callTarget, out _);
        }
        if (!callOk)
        {
            failureReason = $"live BuildSizeCall mismatch ({Convert.ToHexString(liveCall)})";
            return false;
        }

        var vt = At(MenuVtableVa);
        if (!TryRead(vt + 0xb0, out nint visual) || visual != At(VisualVa) ||
            !TryRead(vt + 0xb8, out nint metadata) || metadata != At(MetadataVa) ||
            !TryRead(vt + 0xe8, out nint dispatch) || dispatch != At(DispatchVa) ||
            !TryRead(vt + 0xf0, out nint alt) || alt != At(AlternateVa))
        {
            failureReason = "live MenuPauseTop vtable mismatch";
            return false;
        }

        return true;
    }

    private bool IsMenu(nint menu) => TryRead(menu, out nint vt) && vt == At(MenuVtableVa);

    private bool CanInsert()
    {
        try { return _canInsert?.Invoke() == true; }
        catch (Exception ex)
        {
            _log?.Invoke($"native-main-menu: eligibility check failed ({ex.Message})");
            return false;
        }
    }

    private bool ShouldShowBadge()
    {
        try { return _shouldShowBadge?.Invoke() == true; }
        catch { return false; }
    }

    private bool TryReadMode(out int mode, out byte submode)
    {
        mode = -1;
        submode = byte.MaxValue;
        if (!TryRead(At(PauseMgrGlobalVa), out nint g) || (nuint)g <= 0x10000) return false;
        return TryReadInt(g + 0xacc, out mode) && TryReadByte(g + 0x1109, out submode);
    }

    private bool ModeOne() => TryReadMode(out int mode, out byte submode) && mode == 1 && submode == 0;

    private static string FormatIds(nint begin, int count)
    {
        if ((nuint)begin <= 0x10000 || count < 0) return "<invalid>";
        if (count == 0) return string.Empty;
        int limit = Math.Min(count, 32);
        var sb = new StringBuilder(limit * 3);
        for (int i = 0; i < limit; i++)
        {
            if (i > 0) sb.Append(',');
            if (TryReadInt(begin + 4 * i, out int id)) sb.Append(id);
            else sb.Append('?');
        }
        if (count > limit) sb.Append(",...");
        return sb.ToString();
    }

    private static bool ContainsId(nint begin, int count, int target)
    {
        int limit = Math.Min(count, 32);
        for (int i = 0; i < limit; i++)
            if (TryReadInt(begin + 4 * i, out int id) && id == target)
                return true;
        return false;
    }

    private void LogDiagnosticOnce(string message)
    {
        if (!string.Equals(Interlocked.Exchange(ref _lastDiagnostic, message), message, StringComparison.Ordinal))
            _log?.Invoke(message);
    }

    private string DescribeIneligibleReason()
    {
        if (_describeIneligible is null) return "canInsert=false";
        try
        {
            string detail = _describeIneligible();
            return string.IsNullOrEmpty(detail) ? "canInsert=false" : $"canInsert=false({detail})";
        }
        catch { return "canInsert=false"; }
    }

    private static bool Vector(nint menu, int offset, int stride, int max, out nint begin, out int count, out int capacity)
    {
        begin = 0;
        count = 0;
        capacity = 0;
        if (!TryRead(menu + offset, out begin) ||
            !TryRead(menu + offset + 8, out nint end) ||
            !TryRead(menu + offset + 16, out nint cap) ||
            (nuint)begin <= 0x10000 || end < begin || cap < end)
            return false;
        long n = end - begin;
        long c = cap - begin;
        if (n % stride != 0 || c % stride != 0 || c > (long)stride * max)
            return false;
        count = (int)(n / stride);
        capacity = (int)(c / stride);
        return true;
    }

    internal static bool IsAllowedModeOnePrefix(nint begin, int count)
    {
        if (count < 1 || count > 12) return false;
        int prev = -1;
        for (int i = 0; i < count; i++)
        {
            if (!TryReadInt(begin + 4 * i, out int id)) return false;
            if (id == Carrier || id <= prev) return false;
            if (Array.BinarySearch(ModeOneAllowedIds, id) < 0) return false;
            prev = id;
        }
        return true;
    }

    private bool IsOwnRow(nint menu, int index)
    {
        nint insMenu = Volatile.Read(ref _insertedMenu);
        int insRow = Volatile.Read(ref _insertedRow);
        if (menu == 0 || menu != insMenu || index != insRow || index < 1 || !IsMenu(menu))
            return false;
        if (!Vector(menu, 0x348, 4, 32, out nint b, out int n, out _) || n <= index)
            return false;
        return TryReadInt(b + 4 * index, out int id) && id == Carrier && IsAllowedModeOnePrefix(b, index);
    }

    private void ClearOwnershipIfMenu(nint menu)
    {
        if (menu != 0 && menu == Volatile.Read(ref _insertedMenu))
        {
            Volatile.Write(ref _insertedMenu, 0);
            Volatile.Write(ref _insertedRow, -1);
        }
    }

    private void ApplyNativeBadge(nint row)
    {
        if (_badgeSetter is null || row == 0) return;
        if (!TryRead(row + 0x10, out nint widgetRoot) || (nuint)widgetRoot <= 0x10000)
            return;
        if (TryRead(widgetRoot + 0x48, out nint primary) && (nuint)primary > 0x10000)
            _badgeSetter(primary, BadgeShowState);
        if (TryRead(widgetRoot + 0x58, out nint begin) &&
            TryRead(widgetRoot + 0x60, out nint end) &&
            (nuint)begin > 0x10000 && end > begin)
        {
            long bytes = end - begin;
            if (bytes % 0x20 == 0 && bytes <= 0x20 * 16)
            {
                int count = (int)(bytes / 0x20);
                for (int i = 0; i < count; i++)
                {
                    if (TryRead(begin + i * 0x20 + 0x10, out nint sub) && (nuint)sub > 0x10000)
                        _badgeSetter(sub, BadgeShowState);
                }
            }
        }
    }

    private void Build(nint controller)
    {
        nint previous = t_buildMenu;
        t_buildMenu = 0;
        try
        {
            if (_enabled && TryRead(controller + 0x1b0, out nint menu) && IsMenu(menu))
            {
                t_buildMenu = menu;
                ClearOwnershipIfMenu(menu);
            }
        }
        catch (Exception ex) { _log?.Invoke($"native-main-menu Build: {ex.Message}"); }
        try { _build!.OriginalFunction(controller); }
        finally { t_buildMenu = previous; }
    }

    private void Size(nint menu, int count, byte refresh)
    {
        try
        {
            if (_enabled && menu != 0 && menu == t_buildMenu && refresh == 1)
            {
                ClearOwnershipIfMenu(menu);
                bool canInsert = CanInsert();
                bool modeReadOk = TryReadMode(out int mode, out byte submode);
                bool modeOne = modeReadOk && mode == 1 && submode == 0;
                bool isMenu = IsMenu(menu);
                bool idsVecOk = Vector(menu, 0x348, 4, 32, out nint b, out int n, out int cap);
                bool objVecOk = Vector(menu, 0x58, 0x48, 32, out nint objects, out int physical, out _);
                bool reservedReadOk = TryReadInt(menu + 0xa4, out int reserved);
                if (!reservedReadOk) reserved = -1;
                bool reservedOk = reservedReadOk && reserved == 0;
                bool allowedPrefix = idsVecOk && n >= 1 && IsAllowedModeOnePrefix(b, n);
                bool hasSpace = idsVecOk && objVecOk && n >= 1 && n < cap && n < physical;
                bool nodeOk = hasSpace && TryRead(objects + n * 0x48 + 0x10, out nint node) && (nuint)node > 0x10000;
                bool buttonOk = hasSpace && TryRead(objects + n * 0x48 + 0x30, out nint button) && (nuint)button > 0x10000;
                bool slotReady = hasSpace && reservedOk && nodeOk && buttonOk;
                string idsText = idsVecOk ? FormatIds(b, n) : "<invalid>";

                if (canInsert && modeOne && isMenu && idsVecOk && objVecOk && count == n && n >= 1 && allowedPrefix && slotReady)
                {
                    // Exact same operation as the native vector's no-reallocation push_back.
                    *(int*)(b + 4 * n) = Carrier;
                    *(nint*)(menu + 0x350) = b + 4 * (n + 1);
                    Volatile.Write(ref _insertedRow, n);
                    Volatile.Write(ref _insertedMenu, menu);
                    count = n + 1;
                    LogDiagnosticOnce(
                        $"native-main-menu: appended {Label} at row {n} (count={n}->{n + 1}, physical={physical}, cap={cap}, reserved={reserved}, mode={mode}, submode={submode}, b[0..{n}]=[{idsText}], no allocation)");
                }
                else
                {
                    var reasons = new List<string>(6);
                    if (!canInsert) reasons.Add(DescribeIneligibleReason());
                    if (!modeOne) reasons.Add(modeReadOk ? $"mode={mode}/submode={submode}(need 1/0)" : "mode-unreadable");
                    if (!isMenu) reasons.Add("vtable-mismatch");
                    if (!idsVecOk) reasons.Add("ids-vector-invalid");
                    else
                    {
                        if (count != n) reasons.Add($"count-mismatch(count={count},n={n})");
                        if (n < 1) reasons.Add("empty-ids");
                    }
                    if (!objVecOk) reasons.Add("objects-vector-invalid");
                    if (idsVecOk && n >= 1 && !allowedPrefix)
                        reasons.Add(ContainsId(b, n, Carrier) ? "carrier-already-present" : "prefix-not-allowed");
                    if (idsVecOk && n >= 1 && n >= cap) reasons.Add($"cap-full(n={n},cap={cap})");
                    if (idsVecOk && objVecOk && n >= 1 && n >= physical) reasons.Add($"physical-full(n={n},physical={physical})");
                    if (!reservedOk) reasons.Add($"reserved={reserved}");
                    if (hasSpace && (!nodeOk || !buttonOk)) reasons.Add($"slot-unready(node={nodeOk},button={buttonOk})");
                    if (reasons.Count == 0) reasons.Add("unknown");
                    LogDiagnosticOnce(
                        $"native-main-menu: skipped ({string.Join(", ", reasons)}; count={count}, n={n}, physical={physical}, cap={cap}, reserved={reserved}, mode={mode}, submode={submode}, b[0..{n}]=[{idsText}])");
                }
            }
        }
        catch (Exception ex) { _log?.Invoke($"native-main-menu Size: {ex.Message}"); }
        _size!.OriginalFunction(menu, count, refresh);
    }

    private void Visual(nint menu, nint row, int index)
    {
        bool previous = t_customVisual;
        bool isOwn = false;
        try
        {
            isOwn = _enabled && IsOwnRow(menu, index);
            t_customVisual = isOwn;
        }
        catch { t_customVisual = false; }
        try
        {
            try { _visual!.OriginalFunction(menu, row, index); }
            finally { t_customVisual = previous; }
            if (isOwn && ShouldShowBadge())
                ApplyNativeBadge(row);
        }
        catch (Exception ex) { _log?.Invoke($"native-main-menu Visual: {ex.Message}"); }
    }

    private nint Lookup(nint manager, nint output, uint key, uint subkey)
    {
        if (key != CarrierText || !t_customVisual || !_enabled)
            return _lookup!.OriginalFunction(manager, output, key, subkey);
        nint result = _lookup!.OriginalFunction(manager, output, key, subkey);
        try
        {
            if (output != 0 && TryRead(output, out _))
            {
                *(nint*)output = _label;
                *(nuint*)(output + 8) = (nuint)_labelByteLength;
            }
        }
        catch (Exception ex) { _log?.Invoke($"native-main-menu Lookup: {ex.Message}"); }
        return result;
    }

    private void Metadata(nint menu, nint output, int index)
    {
        try
        {
            if (_enabled && output != 0 && TryRead(output, out _) && IsOwnRow(menu, index))
            {
                // Suppress carrier's Party-related metadata so no native callback treats our row as Party.
                *(uint*)output = EmptyHash;
                return;
            }
        }
        catch (Exception ex) { _log?.Invoke($"native-main-menu Metadata: {ex.Message}"); }
        _metadata!.OriginalFunction(menu, output, index);
    }

    private void Dispatch(nint menu, int index)
    {
        try
        {
            if (_enabled && IsOwnRow(menu, index))
            {
                _log?.Invoke($"native-main-menu: {Label} confirmed at row {index}; requesting Hub");
                if (ModeOne() && CanInsert())
                    RequestOpen();
                return; // Never dispatch the carrier's vanilla action.
            }
        }
        catch (Exception ex) { _log?.Invoke($"native-main-menu Dispatch: {ex.Message}"); }
        _dispatch!.OriginalFunction(menu, index);
    }

    private void Alternate(nint menu, int index)
    {
        try
        {
            if (_enabled && IsOwnRow(menu, index))
                return;
        }
        catch (Exception ex) { _log?.Invoke($"native-main-menu Alternate: {ex.Message}"); }
        _alternate!.OriginalFunction(menu, index);
    }

    private static void TryReadTextSection(string executablePath, out uint textStart, out uint textEnd)
    {
        textStart = 0;
        textEnd = 0;
        using var stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Span<byte> header = stackalloc byte[64];
        if (stream.Read(header) != 64 || header[0] != 'M' || header[1] != 'Z') return;
        int peOffset = MemoryMarshal.Read<int>(header[0x3c..0x40]);
        if (peOffset <= 0) return;
        stream.Position = peOffset;
        Span<byte> pe = stackalloc byte[24];
        if (stream.Read(pe) != 24 || pe[0] != 'P' || pe[1] != 'E' || pe[2] != 0 || pe[3] != 0) return;
        ushort sectionCount = MemoryMarshal.Read<ushort>(pe[6..8]);
        ushort optSize = MemoryMarshal.Read<ushort>(pe[20..22]);
        if (sectionCount == 0 || sectionCount > 64 || optSize < 24) return;
        stream.Position = peOffset + 24 + optSize;
        Span<byte> secBuf = stackalloc byte[40];
        for (int i = 0; i < sectionCount; i++)
        {
            if (stream.Read(secBuf) != 40) return;
            uint vSize = MemoryMarshal.Read<uint>(secBuf[8..12]);
            uint rva = MemoryMarshal.Read<uint>(secBuf[12..16]);
            uint rawSize = MemoryMarshal.Read<uint>(secBuf[16..20]);
            uint chars = MemoryMarshal.Read<uint>(secBuf[36..40]);
            if ((chars & 0x20000000u) != 0 && secBuf[0] == '.' && secBuf[1] == 't' && secBuf[2] == 'e' && secBuf[3] == 'x' && secBuf[4] == 't')
            {
                textStart = rva;
                textEnd = rva + Math.Min(vSize, rawSize);
                return;
            }
        }
    }

    private readonly record struct PeSection(uint Rva, uint RawSize, uint RawPtr);

    private static bool TryReadPeLayout(FileStream stream, out ulong peImageBase, out PeSection[] sections)
    {
        peImageBase = 0;
        sections = [];
        stream.Position = 0;
        Span<byte> header = stackalloc byte[64];
        if (stream.Read(header) != 64 || header[0] != 'M' || header[1] != 'Z') return false;
        int peOffset = MemoryMarshal.Read<int>(header[0x3c..0x40]);
        if (peOffset <= 0) return false;
        stream.Position = peOffset;
        Span<byte> pe = stackalloc byte[24];
        if (stream.Read(pe) != 24 || pe[0] != 'P' || pe[1] != 'E' || pe[2] != 0 || pe[3] != 0) return false;
        ushort sectionCount = MemoryMarshal.Read<ushort>(pe[6..8]);
        ushort optSize = MemoryMarshal.Read<ushort>(pe[20..22]);
        if (sectionCount == 0 || sectionCount > 64 || optSize < 32) return false;

        stream.Position = peOffset + 24;
        Span<byte> opt = stackalloc byte[32];
        if (stream.Read(opt) != 32) return false;
        peImageBase = MemoryMarshal.Read<ulong>(opt[24..32]);

        sections = new PeSection[sectionCount];
        stream.Position = peOffset + 24 + optSize;
        Span<byte> secBuf = stackalloc byte[40];
        for (int i = 0; i < sectionCount; i++)
        {
            if (stream.Read(secBuf) != 40) return false;
            sections[i] = new PeSection(
                MemoryMarshal.Read<uint>(secBuf[12..16]),
                MemoryMarshal.Read<uint>(secBuf[16..20]),
                MemoryMarshal.Read<uint>(secBuf[20..24]));
        }
        return true;
    }

    private static bool ReadPeRva(FileStream stream, PeSection[] sections, uint rva, Span<byte> dest)
    {
        foreach (var sec in sections)
        {
            if (rva < sec.Rva || (ulong)rva + (ulong)dest.Length > (ulong)sec.Rva + sec.RawSize) continue;
            stream.Position = sec.RawPtr + (rva - sec.Rva);
            int read = 0;
            while (read < dest.Length)
            {
                int n = stream.Read(dest[read..]);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }
        return false;
    }

    /// <summary>Verifies every signature and RIP target used by <see cref="IsMenuOpen"/> against the on-disk PE file.</summary>
    internal static bool VerifyOnDiskExecutable(string executablePath)
    {
        if (string.IsNullOrEmpty(executablePath) || !File.Exists(executablePath)) return false;
        using var stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (!TryReadPeLayout(stream, out ulong peImageBase, out var sections)) return false;

        bool Match(uint rva, string hex)
        {
            var expected = Convert.FromHexString(hex);
            Span<byte> actual = stackalloc byte[expected.Length];
            return ReadPeRva(stream, sections, rva, actual) && actual.SequenceEqual(expected);
        }

        bool MatchRip(uint rva, string opcodeHex, int instrLen, uint expectedTargetRva)
        {
            var op = Convert.FromHexString(opcodeHex);
            Span<byte> buf = stackalloc byte[instrLen];
            if (!ReadPeRva(stream, sections, rva, buf) || !buf[..op.Length].SequenceEqual(op)) return false;
            int disp = MemoryMarshal.Read<int>(buf[(instrLen - 4)..instrLen]);
            return unchecked((uint)(rva + instrLen + disp)) == expectedTargetRva;
        }

        bool MatchPtr(uint rva, uint expectedTargetRva)
        {
            Span<byte> buf = stackalloc byte[8];
            if (!ReadPeRva(stream, sections, rva, buf)) return false;
            ulong va = MemoryMarshal.Read<ulong>(buf);
            return va == peImageBase + expectedTargetRva;
        }

        return Match(0x1d05820, "41565657534883ec384889ce488b0dd5380206488d54243041b850fbf654e8fdd4d9fe") &&
            MatchRip(0x1d0582c, "488b0d", 7, UiManagerGlobalRva) &&
            MatchRip(0x1d0583e, "e8", 5, FindUiContainerRva) &&
            Match(0x1d05860, "488b0b488b014889faff5010817c242cacc7dbe4740b") &&
            Match(FindUiContainerRva, "b801000000870185c07404f390ebf14883b9e80100000074") &&
            Match(0x1d00430, "488b0511e50406c6402f01c3") &&
            MatchRip(0x1d00430, "488b05", 7, PauseMenuStateGlobalRva) &&
            Match(0x1d00440, "807930007401c3488b05fae40406c6402f00c3") &&
            MatchRip(0x1d00447, "488b05", 7, PauseMenuStateGlobalRva) &&
            Match(0xc33230, "41565657534883ec284889ce488db9d0feffff8b415883f803") &&
            Match(0x31f0440, "4889d0c702acc7dbe4c3") &&
            Match(0x31f0486, "488bb1b0010000") &&
            MatchPtr(ControllerPauseTopVtableRva + 2 * 8, 0x31f0440) &&
            MatchPtr(ControllerPauseTopVtableRva + 17 * 8, 0x31f0460);
    }

    [DllImport("kernel32.dll")]
    private static extern int ReadProcessMemory(nint process, nint address, void* buffer, nint size, nint* read);

    private static bool TryRead(nint address, out nint value)
    {
        nint tmp = 0;
        bool ok = (nuint)address > 0x10000 && ReadProcessMemory(-1, address, &tmp, sizeof(nint), null) != 0;
        value = ok ? tmp : 0;
        return ok;
    }

    private static bool TryReadInt(nint address, out int value)
    {
        int tmp = 0;
        bool ok = (nuint)address > 0x10000 && ReadProcessMemory(-1, address, &tmp, sizeof(int), null) != 0;
        value = ok ? tmp : 0;
        return ok;
    }

    private static bool TryReadUInt(nint address, out uint value)
    {
        uint tmp = 0;
        bool ok = (nuint)address > 0x10000 && ReadProcessMemory(-1, address, &tmp, sizeof(uint), null) != 0;
        value = ok ? tmp : 0;
        return ok;
    }

    private static bool TryReadBytes(nint address, Span<byte> dest)
    {
        if ((nuint)address <= 0x10000 || dest.Length == 0) return false;
        fixed (byte* p = dest)
        {
            nint bytesRead = 0;
            return ReadProcessMemory(-1, address, p, dest.Length, &bytesRead) != 0 && bytesRead == dest.Length;
        }
    }

    private static bool TryReadByte(nint address, out byte value)
    {
        byte tmp = 0;
        bool ok = (nuint)address > 0x10000 && ReadProcessMemory(-1, address, &tmp, sizeof(byte), null) != 0;
        value = ok ? tmp : (byte)0;
        return ok;
    }
}
