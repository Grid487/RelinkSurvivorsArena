using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;

namespace ChaosSurvivors;

/// <summary>
/// Keeps game input away from Relink while a Survivors menu is open (level-up draft, treasure, F4 briefing, Legacy Shop),
/// so Esc, Enter, Space, pad buttons and mouse clicks only reach the menu. Ported from Chaos++ Skyfarer Arena Round 39,
/// where the input paths of 2.1.1 were verified in the exe:
///  1. DirectInput8 keyboard/mouse (and any DirectInput controller), read with GetDeviceState / GetDeviceData;
///  2. XInput (<c>XINPUT9_1_0!XInputGetState</c>) for pads;
///  3. Win32 reads from the exe: GetAsyncKeyState / GetKeyState / GetKeyboardState.
/// DirectInput is hooked on the dinput8 device implementation (slots 9 and 10, taken from a throwaway keyboard device);
/// the Win32 and XInput calls are redirected in the EXE's import table only, so the overlay's own direct user32 and
/// xinput1_4 bindings still see the real keys. The mouse cursor is left to <see cref="CursorUnlock"/>.
///
/// While blocked: keyboard/mouse states read released with no motion, buffered DirectInput events are dropped, joysticks
/// hold a neutral snapshot, XInput pads read neutral with a shifted packet number, toggle-key states are kept. After a
/// menu closes the block stays on until every menu key held at close is released (capped at <see cref="ReleaseGateMaxMs"/>),
/// so the key that closed the menu never arrives at the game as a fresh press. Movement and keys held since before a
/// paused menu pass through all of this (InputBlock.Held.cs), so the hero never stops for a level-up or a chest. Chains
/// cleanly with Skyfarer Arena's own blocker when both mods are loaded (each passes through to whatever was in the slot
/// before it).
/// </summary>
internal static unsafe partial class InputBlock
{
    [Function(CallingConventions.Microsoft)] public delegate int GetDeviceStateFn(nint device, uint cbData, nint data);
    [Function(CallingConventions.Microsoft)] public delegate int GetDeviceDataFn(nint device, uint cbObjectData, nint rgdod, uint* inOut, uint flags);
    [Function(CallingConventions.Microsoft)] public delegate void InputUpdateFn();

    // Relink 2.1.1 per-frame input update (called once per frame from the main loop at 0x140146904, no arguments).
    // It reads the DirectInput mouse (DIMOUSESTATE2 at 0x14065d406) into the mouse object held at global
    // 0x1470321e0: buttons +0x2c..+0x38, cursor +0x3c/+0x40, wheel +0x44, movement delta +0x48/+0x4c (what the camera
    // turns by). When the game itself suppresses input (mask 0x1471b067c & 0x26, e.g. window focus lost) it clears that
    // object at 0x14065d60f; the hook applies the same clear after the update while a Survivors menu is open.
    private const uint InputUpdateRva = 0x66eae0;
    private const uint InputUpdateCallRva = 0x146904;       // call 0x14066eae0; mov rcx,rsi
    private const string InputUpdateCall = "E8D78152004889F1";
    private const uint MouseObjectLoadRva = 0x66f866;       // mov r14, [rip+...] -> 0x14712be40
    private const string MouseObjectLoad = "4C8B35D3C5AB06";
    private const uint MouseObjectGlobalRva = 0x712be40;
    private const uint MouseWheelStoreRva = 0x67030e;       // mov [r14+44h],r9d (DIMOUSESTATE2.lZ)
    private const string MouseWheelStore = "45894E44";
    private const int MouseWheelOffset = 0x44;
    private const uint MouseSuppressRva = 0x66fc0f;         // the game's own suppressed-mouse clear
    private const string MouseSuppress = "C5F9EFC0C4C17A7F463CC4C17A7F462C49C7464B0000000041C646530141C746540000000041C646610041884660";

    internal const long ReleaseGateMaxMs = 1500;
    private const int DiKeyboardStateSize = 256;
    private const int DiMouseStateSize = 16;
    private const int DiMouseState2Size = 20;
    private const int DiJoyStateSize = 80;
    private const int DiJoyState2Size = 272;
    private const int GwlPWndProc = -4;
    private const uint WmMouseWheel = 0x020A;
    private const uint WmMouseHWheel = 0x020E;

    private static volatile bool s_enabled = true;
    private static volatile bool s_menuOpen;
    private static volatile bool s_releaseGate;
    private static long s_releaseGateStartMs;
    private static int s_epoch;
    private static readonly object s_snapGate = new();
    private static readonly Dictionary<nint, (int Epoch, byte[] State)> s_joySnapshots = [];
    private static readonly bool[] s_gateKeys = new bool[256];
    private static volatile bool s_gateSnapTaken;
    private static uint s_gatePad;

    private static readonly List<IHook<GetDeviceStateFn>> s_stateHooks = [];
    private static readonly List<IHook<GetDeviceDataFn>> s_dataHooks = [];
    private static readonly List<GetDeviceStateFn> s_stateDetours = [];
    private static readonly List<GetDeviceDataFn> s_dataDetours = [];

    private static IHook<InputUpdateFn>? s_inputUpdateHook;
    private static InputUpdateFn? s_inputUpdateDetour;
    private static nint s_mouseObjectGlobal;
    private static int s_mouseClearLogged;
    private static int s_mouseWheelLogged;
    private static delegate* unmanaged<int, short> s_getAsyncKeyState;
    private static delegate* unmanaged<int, short> s_getKeyState;
    private static delegate* unmanaged<byte*, int> s_getKeyboardState;
    private static delegate* unmanaged<uint, byte*, uint> s_xinputGetState;

    private static bool s_installed;
    private static int s_blockLogged;
    private static int s_mouseWheelDelta;

    private static readonly object s_wndProcGate = new();
    private static nint s_hookedWindow;
    private static nint s_installedWindow;
    private static nint s_prevWndProc;
    private static nint s_wndProcDetourPtr;
    private static int s_wndProcUnicode;

    /// <summary>True while game input is withheld (menu open, or keys from the closing press still held).</summary>
    public static bool Blocked => s_enabled && (s_menuOpen || s_releaseGate);

    public static bool Installed => s_installed;

    internal static bool HasWindowHook => Volatile.Read(ref s_hookedWindow) != 0;

    /// <summary>
    /// Drains and returns accumulated raw mouse wheel delta (+120 per notch up, -120 per notch down)
    /// captured while a Survivors menu is open.
    /// </summary>
    public static int ConsumeMouseWheelDelta() => Interlocked.Exchange(ref s_mouseWheelDelta, 0);

    /// <summary>Config switch (<c>BlockGameInputInMenus</c>); off = never block.</summary>
    public static void SetEnabled(bool enabled) => s_enabled = enabled;

    /// <summary>Render thread: a Survivors menu opened or closed. <paramref name="handBack"/>: the menu itself is already
    /// gone and combat runs again, but its closing key is still down, so only movement goes through.</summary>
    public static void SetMenuOpen(bool open, bool handBack = false)
    {
        s_handBack = open && handBack;
        if (open)
        {
            if (!s_menuOpen && !s_releaseGate) Interlocked.Increment(ref s_epoch);
            if (!s_menuOpen)
            {
                Interlocked.Exchange(ref s_mouseWheelDelta, 0);
                s_gateSnapTaken = false;
            }
            s_menuOpen = true;   // no unblocked gap when a new menu replaces a release gate
            s_releaseGate = false;
        }
        else if (s_menuOpen)
        {
            Volatile.Write(ref s_releaseGateStartMs, Environment.TickCount64);
            s_releaseGate = true;   // set before clearing open: never a gap where the closing key leaks
            s_menuOpen = false;
            Interlocked.Exchange(ref s_mouseWheelDelta, 0);
        }
    }

    /// <summary>
    /// Render thread, every frame: lifts the post-close gate once every menu key, mouse button and pad control held when the
    /// menu closed has been released (keys pressed afterwards do not extend it), or after the cap. Keys no menu reads, and
    /// keys the game already sees as held, never hold it up. <paramref name="isHeld"/> must read the PHYSICAL key (the
    /// overlay binds user32 directly, not through the patched import table).
    /// </summary>
    public static void PumpReleaseGate(Func<int, bool> isHeld, Func<uint>? readPad = null)
    {
        if (!s_releaseGate || s_menuOpen) { s_gateSnapTaken = false; return; }
        var pad = readPad?.Invoke() ?? 0u;
        if (!s_gateSnapTaken)
        {
            Array.Clear(s_gateKeys);
            foreach (var vk in s_mouseVks) s_gateKeys[vk] = isHeld(vk);
            foreach (var (vk, _) in s_menuKeys) s_gateKeys[vk] = isHeld(vk) && !ShownKey(vk);
            s_gatePad = pad;
            s_gatePad &= ~ShownPad();
            s_gateSnapTaken = true;   // published last: the input thread reads the two sets above once this is set
        }
        s_gatePad &= pad;   // only controls held at close can extend the gate
        var anyHeld = s_gatePad != 0;
        for (var vk = 1; vk < 255; vk++)
        {
            if (!s_gateKeys[vk]) continue;
            if (isHeld(vk)) anyHeld = true;
            else s_gateKeys[vk] = false;
        }
        var elapsed = Environment.TickCount64 - Volatile.Read(ref s_releaseGateStartMs);
        if (!anyHeld || elapsed >= ReleaseGateMaxMs)
        {
            s_releaseGate = false;
            s_gateSnapTaken = false;
        }
    }

    /// <summary>Drops any block (graphics reset, mod unload).</summary>
    public static void Reset()
    {
        s_menuOpen = false;
        s_releaseGate = false;
        s_carry = s_handBack = false;
        s_gateSnapTaken = false;
        s_gatePad = 0;
        Interlocked.Exchange(ref s_mouseWheelDelta, 0);
    }

    /// <summary>
    /// Subclasses the game window once to capture Win32 WM_MOUSEWHEEL directly (reliable in town cursor mode and
    /// when DirectInput8 mouse reads are unacquired or omit wheel deltas) and swallow wheel messages while blocked.
    /// </summary>
    public static void AttachWindow(nint hwnd)
    {
        if (hwnd == 0 || Volatile.Read(ref s_hookedWindow) == hwnd) return;
        lock (s_wndProcGate)
        {
            if (Volatile.Read(ref s_hookedWindow) == hwnd) return;
            if (Volatile.Read(ref s_hookedWindow) != 0) DetachWindowLocked();

            if (Volatile.Read(ref s_installedWindow) == hwnd && Volatile.Read(ref s_prevWndProc) != 0)
            {
                Volatile.Write(ref s_hookedWindow, hwnd);
                return;
            }
            if (Volatile.Read(ref s_installedWindow) != 0)
                DetachWindowLocked();

            var isUnicode = IsWindowUnicode(hwnd);
            var seeded = isUnicode ? GetWindowLongPtrW(hwnd, GwlPWndProc) : GetWindowLongPtrA(hwnd, GwlPWndProc);
            var detour = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WndProcDetour;
            Volatile.Write(ref s_wndProcUnicode, isUnicode ? 1 : 0);
            Volatile.Write(ref s_wndProcDetourPtr, detour);
            if (seeded == detour)
            {
                Volatile.Write(ref s_installedWindow, hwnd);
                Volatile.Write(ref s_hookedWindow, hwnd);
                return;
            }
            // Seed prior WndProc BEFORE SetWindowLongPtr so any message dispatched mid-swap forwards safely.
            if (seeded != 0) Volatile.Write(ref s_prevWndProc, seeded);
            var prev = isUnicode
                ? SetWindowLongPtrW(hwnd, GwlPWndProc, detour)
                : SetWindowLongPtrA(hwnd, GwlPWndProc, detour);
            if (prev == 0)
            {
                if (Volatile.Read(ref s_installedWindow) == 0) Volatile.Write(ref s_prevWndProc, 0);
                Log.Warn($"input block: SetWindowLongPtr failed on hwnd 0x{hwnd:x}; mouse wheel will use DirectInput fallback");
                return;
            }
            Volatile.Write(ref s_prevWndProc, prev);
            Volatile.Write(ref s_installedWindow, hwnd);
            Volatile.Write(ref s_hookedWindow, hwnd);
            Log.Info($"input block: WndProc subclassed on hwnd 0x{hwnd:x} ({(isUnicode ? "Unicode" : "ANSI")}) for mouse wheel");
        }
    }

    /// <summary>Restores the previous WndProc when safe (overlay disposal / device reset).</summary>
    public static void DetachWindow()
    {
        lock (s_wndProcGate) DetachWindowLocked();
    }

    private static void DetachWindowLocked()
    {
        var hwnd = Volatile.Read(ref s_installedWindow);
        Volatile.Write(ref s_hookedWindow, 0);
        if (hwnd == 0) return;
        var prev = Volatile.Read(ref s_prevWndProc);
        var detour = Volatile.Read(ref s_wndProcDetourPtr);
        var isUnicode = Volatile.Read(ref s_wndProcUnicode) != 0;
        if (!IsWindow(hwnd))
        {
            Volatile.Write(ref s_prevWndProc, 0);
            Volatile.Write(ref s_installedWindow, 0);
            return;
        }
        var current = isUnicode ? GetWindowLongPtrW(hwnd, GwlPWndProc) : GetWindowLongPtrA(hwnd, GwlPWndProc);
        if (current == detour && prev != 0)
        {
            if (isUnicode) SetWindowLongPtrW(hwnd, GwlPWndProc, prev);
            else SetWindowLongPtrA(hwnd, GwlPWndProc, prev);
            Volatile.Write(ref s_prevWndProc, 0);
            Volatile.Write(ref s_installedWindow, 0);
        }
        // If another mod subclassed after us, leave s_prevWndProc intact so WndProcDetour keeps forwarding cleanly.
    }

    /// <summary>
    /// Handles Win32 WM_MOUSEWHEEL / WM_MOUSEHWHEEL for the game window. Returns true when the message should be
    /// swallowed so the underlying game camera/UI does not react.
    /// </summary>
    internal static bool ProcessWindowWheelMessage(uint msg, nint wParam, bool focused)
    {
        if (msg != WmMouseWheel && msg != WmMouseHWheel) return false;
        if (!focused) return false;
        var menuOpen = s_menuOpen;
        if (msg == WmMouseWheel && menuOpen)
        {
            var delta = (short)(((ulong)(nuint)wParam >> 16) & 0xFFFF);
            CaptureMouseWheel(delta);
        }
        return s_enabled && (menuOpen || s_releaseGate);
    }

    [UnmanagedCallersOnly]
    private static nint WndProcDetour(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        try
        {
            if (hwnd != 0 && Volatile.Read(ref s_hookedWindow) == hwnd &&
                (msg == WmMouseWheel || msg == WmMouseHWheel) &&
                ProcessWindowWheelMessage(msg, wParam, GetForegroundWindow() == hwnd))
                return 0;
        }
        catch { /* never fault the game's window procedure */ }
        var prev = Volatile.Read(ref s_prevWndProc);
        var isUnicode = Volatile.Read(ref s_wndProcUnicode) != 0;
        if (prev != 0)
            return isUnicode ? CallWindowProcW(prev, hwnd, msg, wParam, lParam) : CallWindowProcA(prev, hwnd, msg, wParam, lParam);
        return isUnicode ? DefWindowProcW(hwnd, msg, wParam, lParam) : DefWindowProcA(hwnd, msg, wParam, lParam);
    }

    // ---- install (loader thread) ----

    public static void Install(IReloadedHooks hooks)
    {
        if (s_installed) return;
        try
        {
            var exe = GetModuleHandleW(null);
            var patched = new List<string>();
            fixed (delegate* unmanaged<int, short>* p = &s_getAsyncKeyState)
                if (PatchIat(exe, "USER32.dll", "GetAsyncKeyState", (nint)(delegate* unmanaged<int, short>)&GetAsyncKeyStateDetour, (nint*)p))
                    patched.Add("GetAsyncKeyState");
            fixed (delegate* unmanaged<int, short>* p = &s_getKeyState)
                if (PatchIat(exe, "USER32.dll", "GetKeyState", (nint)(delegate* unmanaged<int, short>)&GetKeyStateDetour, (nint*)p))
                    patched.Add("GetKeyState");
            fixed (delegate* unmanaged<byte*, int>* p = &s_getKeyboardState)
                if (PatchIat(exe, "USER32.dll", "GetKeyboardState", (nint)(delegate* unmanaged<byte*, int>)&GetKeyboardStateDetour, (nint*)p))
                    patched.Add("GetKeyboardState");
            foreach (var xinputDll in new[] { "XINPUT9_1_0.dll", "XINPUT1_4.dll", "XINPUT1_3.dll" })
            {
                if (s_xinputGetState != null) break;
                fixed (delegate* unmanaged<uint, byte*, uint>* p = &s_xinputGetState)
                    if (PatchIat(exe, xinputDll, "XInputGetState", (nint)(delegate* unmanaged<uint, byte*, uint>)&XInputGetStateDetour, (nint*)p))
                        patched.Add(xinputDll + "!XInputGetState");
            }

            var diHooked = 0;
            try { diHooked = HookDirectInput(hooks, exe); }
            catch (Exception e) { Log.Warn($"input block: DirectInput hook failed ({e.GetType().Name}: {e.Message}); keyboard/mouse may still reach the game"); }

            var mouseHooked = false;
            try { mouseHooked = HookInputUpdate(hooks, exe); }
            catch (Exception e) { Log.Warn($"input block: native mouse hook failed ({e.GetType().Name}: {e.Message})"); }

            s_installed = patched.Count > 0 || diHooked > 0 || mouseHooked;
            Log.Info($"input block: {(s_installed ? "installed" : "NOT installed")} - exe imports [{string.Join(", ", patched)}], " +
                     $"DirectInput read functions hooked: {diHooked}, native mouse clear {(mouseHooked ? "on" : "off")} " +
                     "(game input withheld while a Survivors menu is open)");
        }
        catch (Exception error)
        {
            Log.Warn($"input block installation failed ({error.GetType().Name}: {error.Message}); menus will not block game input");
        }
    }

    private static int HookDirectInput(IReloadedHooks hooks, nint hinst)
    {
        var dinput = GetModuleHandleW("dinput8.dll");
        if (dinput == 0) dinput = LoadLibraryW("dinput8.dll");
        if (dinput == 0) return 0;
        var create = (delegate* unmanaged<nint, uint, Guid*, nint*, nint, int>)GetProcAddress(dinput, "DirectInput8Create");
        if (create == null) return 0;

        var seenState = new HashSet<nint>();
        var seenData = new HashSet<nint>();
        // IID_IDirectInput8A (the game's) and IID_IDirectInput8W: hook both device vtables' read slots (deduped).
        foreach (var iid in new[] { new Guid("BF798030-483A-4DA2-AA99-5D64ED369700"), new Guid("BF798031-483A-4DA2-AA99-5D64ED369700") })
        {
            nint di = 0;
            var localIid = iid;
            if (create(hinst, 0x0800, &localIid, &di, 0) < 0 || di == 0) continue;
            try
            {
                var keyboard = new Guid("6F1D2B61-D5A0-11CF-BFC7-444553540000");
                nint dev = 0;
                var diVt = *(nint**)di;
                var createDevice = (delegate* unmanaged<nint, Guid*, nint*, nint, int>)diVt[3];
                if (createDevice(di, &keyboard, &dev, 0) < 0 || dev == 0) continue;
                try
                {
                    var devVt = *(nint**)dev;
                    seenState.Add(devVt[9]);    // IDirectInputDevice8::GetDeviceState
                    seenData.Add(devVt[10]);    // IDirectInputDevice8::GetDeviceData
                }
                finally { Release(dev); }
            }
            finally { Release(di); }
        }

        var count = 0;
        foreach (var fn in seenState)
        {
            if (fn == 0) continue;
            GetDeviceStateFn? detour = null;
            IHook<GetDeviceStateFn>? hook = null;
            detour = (dev, cb, data) => OnGetDeviceState(hook!, dev, cb, data);
            hook = hooks.CreateHook(detour, (long)fn);
            hook.Activate();
            s_stateDetours.Add(detour);
            s_stateHooks.Add(hook);
            count++;
        }
        foreach (var fn in seenData)
        {
            if (fn == 0) continue;
            GetDeviceDataFn? detour = null;
            IHook<GetDeviceDataFn>? hook = null;
            detour = (dev, cbObj, rgdod, inOut, flags) => OnGetDeviceData(hook!, dev, cbObj, rgdod, inOut, flags);
            hook = hooks.CreateHook(detour, (long)fn);
            hook.Activate();
            s_dataDetours.Add(detour);
            s_dataHooks.Add(hook);
            count++;
        }
        return count;
    }

    /// <summary>Hooks the game's per-frame input update. The caller and mouse code identify Relink 2.1.1 even when
    /// Playable Bosses or Skyfarer already detoured the entry. Reloaded chains the hooks at that entry.</summary>
    private static bool HookInputUpdate(IReloadedHooks hooks, nint exe)
    {
        if (!CodeMatches(exe + (nint)InputUpdateCallRva, InputUpdateCall) ||
            !CodeMatches(exe + (nint)MouseObjectLoadRva, MouseObjectLoad) ||
            !CodeMatches(exe + (nint)MouseWheelStoreRva, MouseWheelStore) ||
            !CodeMatches(exe + (nint)MouseSuppressRva, MouseSuppress))
        {
            Log.Warn("input block: native mouse path does not match 2.1.1; mouse movement or clicks may reach the game in menus");
            return false;
        }
        s_mouseObjectGlobal = exe + (nint)MouseObjectGlobalRva;
        s_inputUpdateDetour = OnInputUpdate;
        s_inputUpdateHook = hooks.CreateHook(s_inputUpdateDetour, (long)(exe + (nint)InputUpdateRva));
        s_inputUpdateHook.Activate();
        return true;
    }

    private static void OnInputUpdate()
    {
        s_inputUpdateHook!.OriginalFunction();
        var menuOpen = s_menuOpen;
        if (!MouseWithheld()) return;
        try
        {
            var mouse = *(byte**)s_mouseObjectGlobal;
            if ((nuint)mouse <= 0x10000) return;
            // If the DirectInput read hook ran, it already captured lZ and zeroed it before this copy.
            int wheel = menuOpen ? *(int*)(mouse + MouseWheelOffset) : 0;
            ClearMouseState(mouse);
            CaptureNativeMouseWheel(wheel);
            if (Interlocked.Exchange(ref s_mouseClearLogged, 1) == 0)
                Log.Info("input block: native mouse movement and buttons cleared (said once)");
        }
        catch { /* never fault the game's main loop */ }
    }

    /// <summary>
    /// Fallback wheel capture for DirectInput / native mouse+0x44 when the Win32 WndProc hook is not attached.
    /// Suppressed while WndProc is active so a single physical notch is never double-counted.
    /// </summary>
    internal static void CaptureNativeMouseWheel(int delta)
    {
        if (Volatile.Read(ref s_hookedWindow) != 0) return;
        CaptureMouseWheel(delta);
    }

    private static void CaptureMouseWheel(int delta)
    {
        if (delta == 0 || !s_menuOpen) return;
        Interlocked.Add(ref s_mouseWheelDelta, delta);
        if (Interlocked.Exchange(ref s_mouseWheelLogged, 1) == 0)
            Log.Info($"input block: captured menu mouse wheel delta {delta} (said once)");
    }

    /// <summary>The game's own suppressed-mouse state (0x14065d60f): buttons, edges, cursor, wheel and movement delta
    /// zeroed, the "no movement" flag set, previous buttons cleared, the input-allowed flags off.</summary>
    private static void ClearMouseState(byte* mouse)
    {
        new Span<byte>(mouse + 0x2c, 0x27).Clear();   // +0x2c..+0x52 (the game clears +0x2c/16, +0x3c/16, +0x4b/8)
        mouse[0x53] = 1;
        *(uint*)(mouse + 0x54) = 0;
        mouse[0x60] = mouse[0x61] = 0;
    }

    private static bool CodeMatches(nint address, string hex)
    {
        var expected = Convert.FromHexString(hex);
        var actual = (byte*)address;
        for (int i = 0; i < expected.Length; i++)
            if (actual[i] != expected[i]) return false;
        return true;
    }

    // ---- DirectInput detours (game input thread) ----

    private static int OnGetDeviceState(IHook<GetDeviceStateFn> hook, nint device, uint cbData, nint data)
    {
        var hr = hook.OriginalFunction(device, cbData, data);
        try
        {
            if (cbData == DiKeyboardStateSize)
            {
                if (hr < 0 || data == 0) { ForgetKeyboard(); return hr; }
                if (Blocked) NoteBlocked();
                FilterKeyboard((byte*)data);
                return hr;
            }
            if (hr < 0 || data == 0 || !Blocked) return hr;
            if (s_menuOpen && cbData is DiMouseStateSize or DiMouseState2Size)
                CaptureNativeMouseWheel(*(int*)((byte*)data + 8));
            NoteBlocked();
            NeutralizeDeviceState(device, data, (int)cbData);
        }
        catch { /* never fault the game's input thread */ }
        return hr;
    }

    private static int OnGetDeviceData(IHook<GetDeviceDataFn> hook, nint device, uint cbObjectData, nint rgdod, uint* inOut, uint flags)
    {
        var hr = hook.OriginalFunction(device, cbObjectData, rgdod, inOut, flags);   // drains the buffer
        if (hr >= 0 && inOut != null && Blocked)
        {
            try
            {
                if (s_menuOpen && Volatile.Read(ref s_hookedWindow) == 0 && rgdod != 0 && cbObjectData >= 16)
                {
                    var count = *inOut;
                    for (uint i = 0; i < count; i++)
                    {
                        var entry = (byte*)(rgdod + (nint)(i * cbObjectData));
                        if (*(uint*)entry == 8u) // DIMOFS_Z (mouse wheel)
                            CaptureNativeMouseWheel(*(int*)(entry + 4));
                    }
                }
            }
            catch { /* never fault the game's input thread */ }
            *inOut = 0;                                                              // ...and the game receives no events
        }
        return hr;
    }

    /// <summary>Mouse: all released, no motion. Other devices (DirectInput controllers): a per-device neutral snapshot
    /// taken at the first blocked read (buttons released, POV hats centred, axes as they rested), with the real left
    /// stick while movement carries through. Keyboards go through <see cref="FilterKeyboard"/> instead.</summary>
    internal static void NeutralizeDeviceState(nint device, nint dataPtr, int size)
    {
        var data = (byte*)dataPtr;
        if (size is DiMouseStateSize or DiMouseState2Size || size <= 0)
        {
            if (size > 0 && MouseWithheld()) new Span<byte>(data, size).Clear();
            return;
        }
        var menuOpen = s_menuOpen;
        if (!menuOpen && s_gateSnapTaken && s_gatePad == 0) return;   // the closing press came from another device
        var carryStick = size is DiJoyStateSize or DiJoyState2Size && MovementLive(menuOpen);
        var leftStick = carryStick ? *(long*)data : 0;                // DIJOYSTATE lX, lY
        var epoch = Volatile.Read(ref s_epoch);
        byte[] snap;
        lock (s_snapGate)
        {
            if (!s_joySnapshots.TryGetValue(device, out var entry) || entry.Epoch != epoch || entry.State.Length != size)
            {
                var fresh = new Span<byte>(data, size).ToArray();
                if (size is DiJoyStateSize or DiJoyState2Size)
                {
                    for (var p = 0; p < 4; p++) BitConverter.TryWriteBytes(fresh.AsSpan(32 + p * 4, 4), uint.MaxValue);
                    fresh.AsSpan(48, size == DiJoyStateSize ? 32 : 128).Clear();
                }
                entry = (epoch, fresh);
                s_joySnapshots[device] = entry;
            }
            snap = entry.State;
        }
        snap.AsSpan().CopyTo(new Span<byte>(data, size));
        if (carryStick) *(long*)data = leftStick;
    }

    // ---- exe import detours (game threads) ----

    [UnmanagedCallersOnly]
    private static short GetAsyncKeyStateDetour(int vk)
    {
        if (KeyWithheld(vk)) { NoteBlocked(); return 0; }
        return s_getAsyncKeyState(vk);
    }

    [UnmanagedCallersOnly]
    private static short GetKeyStateDetour(int vk)
    {
        var real = s_getKeyState(vk);
        return KeyWithheld(vk) ? (short)(real & 0x0001) : real;   // keep only the toggle bit (Caps/Num/Scroll lock)
    }

    [UnmanagedCallersOnly]
    private static int GetKeyboardStateDetour(byte* state)
    {
        var ok = s_getKeyboardState(state);
        if (ok != 0 && state != null && Blocked)
            for (var i = 0; i < 256; i++)
                if (KeyWithheld(i)) state[i] &= 0x01;
        return ok;
    }

    [UnmanagedCallersOnly]
    private static uint XInputGetStateDetour(uint index, byte* state)
    {
        var rc = s_xinputGetState(index, state);
        if (rc == 0 && state != null) FilterPad(index, state);
        else ForgetPad(index);
        return rc;
    }

    private static void NoteBlocked()
    {
        if (Interlocked.Exchange(ref s_blockLogged, 1) == 0)
            Log.Info("input block: game input is being withheld while a Survivors menu is open (said once)");
    }

    // ---- import table patching ----

    /// <summary>Redirects one named import of <paramref name="module"/> (PE32+) to <paramref name="detour"/>.</summary>
    internal static bool PatchIat(nint module, string dll, string function, nint detour, nint* originalTarget)
    {
        if (module == 0 || detour == 0 || originalTarget == null) return false;
        var b = (byte*)module;
        if (*(ushort*)b != 0x5A4D) return false;
        var nt = b + *(int*)(b + 0x3C);
        if (*(uint*)nt != 0x4550) return false;
        var opt = nt + 24;
        if (*(ushort*)opt != 0x20B) return false;
        var importRva = *(uint*)(opt + 112 + 8);
        if (importRva == 0) return false;
        for (var desc = b + importRva; *(uint*)(desc + 12) != 0; desc += 20)
        {
            var name = Marshal.PtrToStringAnsi((nint)(b + *(uint*)(desc + 12)));
            if (!string.Equals(name, dll, StringComparison.OrdinalIgnoreCase)) continue;
            var lookupRva = *(uint*)desc != 0 ? *(uint*)desc : *(uint*)(desc + 16);
            var lookup = (ulong*)(b + lookupRva);
            var slots = (nint*)(b + *(uint*)(desc + 16));
            for (var i = 0; lookup[i] != 0; i++)
            {
                if ((lookup[i] & 0x8000000000000000UL) != 0) continue;
                var fn = Marshal.PtrToStringAnsi((nint)(b + (uint)lookup[i] + 2));
                if (fn != function) continue;
                var slot = &slots[i];
                if (!VirtualProtect((nint)slot, 8, 0x04, out var old)) return false;
                var orig = *slot;
                if (orig != 0)
                {
                    Volatile.Write(ref *originalTarget, orig);
                    Interlocked.Exchange(ref *slot, detour);
                }
                VirtualProtect((nint)slot, 8, old, out _);
                return orig != 0;
            }
        }
        return false;
    }

    private static void Release(nint com)
    {
        if (com == 0) return;
        var release = (delegate* unmanaged<nint, uint>)(*(nint**)com)[2];
        release(com);
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial nint GetModuleHandleW(string? name);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial nint LoadLibraryW(string name);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf8)] private static partial nint GetProcAddress(nint module, string name);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool VirtualProtect(nint address, nuint size, uint protect, out uint old);
    [LibraryImport("user32.dll")] private static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindow(nint hwnd);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowUnicode(nint hwnd);
    [LibraryImport("user32.dll")] private static partial nint GetWindowLongPtrW(nint hwnd, int index);
    [LibraryImport("user32.dll")] private static partial nint GetWindowLongPtrA(nint hwnd, int index);
    [LibraryImport("user32.dll")] private static partial nint SetWindowLongPtrW(nint hwnd, int index, nint newLong);
    [LibraryImport("user32.dll")] private static partial nint SetWindowLongPtrA(nint hwnd, int index, nint newLong);
    [LibraryImport("user32.dll")] private static partial nint CallWindowProcW(nint prevWndFunc, nint hwnd, uint msg, nint wParam, nint lParam);
    [LibraryImport("user32.dll")] private static partial nint CallWindowProcA(nint prevWndFunc, nint hwnd, uint msg, nint wParam, nint lParam);
    [LibraryImport("user32.dll")] private static partial nint DefWindowProcW(nint hwnd, uint msg, nint wParam, nint lParam);
    [LibraryImport("user32.dll")] private static partial nint DefWindowProcA(nint hwnd, uint msg, nint wParam, nint lParam);
}
