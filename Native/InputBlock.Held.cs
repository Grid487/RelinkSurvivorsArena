using System.Runtime.InteropServices;

namespace ChaosSurvivors;

/// <summary>
/// Keeps the hero moving through a Survivors menu. Relink rebuilds the movement stick from the held keys on every stage
/// update with no smoothing, and its input update runs before the stage update of the same frame. One blanked frame after
/// a menu closes is therefore a released stick, and the hero plays the stop animation.
///
/// The rules, per key and pad control:
///  - A paused menu (the stage is frozen) still lets movement through, and any key the game was last shown as held and
///    that is still down. The game never sees those released, so nothing restarts when combat resumes.
///  - A menu over a running stage (town Hub, developer docks) withholds everything, as before.
///  - After a menu closes, only the menu's own keys that are still down are withheld, until each is released.
/// </summary>
internal static unsafe partial class InputBlock
{
    /// <summary>Stage updates that a menu may stay up after combat resumed (the render thread closes it a frame or two
    /// later) before it counts as a menu over a running stage.</summary>
    internal const int CarryStageTicks = 30;

    private const uint PadLeftTrigger = 1u << 16, PadRightTrigger = 1u << 17;
    private const byte PadTriggerThreshold = 30;

    // Every key that can act in a Survivors menu, as (virtual key, DirectInput code). WASD is never in this table.
    private static readonly (byte Vk, byte Dik)[] s_menuKeys = BuildMenuKeys();
    private static readonly byte[] s_mouseVks = [0x01, 0x02, 0x04, 0x05, 0x06];

    // What the game was given at its last keyboard and pad read. Written by the game's input thread only.
    private static readonly bool[] s_shownKeys = new bool[DiKeyboardStateSize];
    private static readonly uint[] s_shownPad = new uint[4];

    private static volatile bool s_carry;      // the open menu froze the stage, so held input carries through it
    private static volatile bool s_handBack;   // the menu is gone and only waits for its closing key to come up
    private static int s_unfrozenTicks;

    /// <summary>Game thread, every stage update: whether this update is frozen behind a Survivors menu.</summary>
    public static void NoteStage(bool frozen)
    {
        if (frozen)
        {
            s_unfrozenTicks = 0;
            s_carry = true;
        }
        else if (s_carry && (!Blocked || (s_menuOpen && ++s_unfrozenTicks > CarryStageTicks)))
            s_carry = false;
    }

    // DirectInput codes are key positions, so W A S D also covers Z Q S D on AZERTY keyboards.
    private static bool IsMoveKey(int dik) => dik is 0x11 or 0x1E or 0x1F or 0x20;

    /// <summary>Whether movement reaches the game while input is blocked.</summary>
    private static bool MovementLive(bool menuOpen) => !menuOpen || s_carry || s_handBack;

    /// <summary>Game input thread: filters one 256-byte DirectInput keyboard state in place.</summary>
    internal static void FilterKeyboard(byte* keys)
    {
        if (Blocked)
        {
            if (s_menuOpen)
            {
                var live = MovementLive(menuOpen: true);
                for (var dik = 0; dik < DiKeyboardStateSize; dik++)
                    if (!live || !(IsMoveKey(dik) || s_shownKeys[dik])) keys[dik] = 0;
            }
            else
            {
                var snapped = s_gateSnapTaken;
                foreach (var (vk, dik) in s_menuKeys)
                    if (!s_shownKeys[dik] && (!snapped || s_gateKeys[vk])) keys[dik] = 0;
            }
        }
        for (var dik = 0; dik < DiKeyboardStateSize; dik++) s_shownKeys[dik] = (keys[dik] & 0x80) != 0;
    }

    /// <summary>A failed read gives the game no keys at all.</summary>
    private static void ForgetKeyboard() => Array.Clear(s_shownKeys);

    /// <summary>Game input thread: filters one XINPUT_STATE in place.
    /// { DWORD dwPacketNumber; XINPUT_GAMEPAD { WORD buttons; BYTE lt, rt; SHORT lx, ly, rx, ry; } }</summary>
    internal static void FilterPad(uint index, byte* state)
    {
        var slot = index & 3;
        if (Blocked)
        {
            var menuOpen = s_menuOpen;
            var live = MovementLive(menuOpen);
            var keep = live ? s_shownPad[slot] : 0u;
            if (!menuOpen && s_gateSnapTaken) keep |= ~s_gatePad;
            *(uint*)state = unchecked(*(uint*)state + 0x40000000u);
            *(ushort*)(state + 4) &= (ushort)keep;
            if ((keep & PadLeftTrigger) == 0) state[6] = 0;
            if ((keep & PadRightTrigger) == 0) state[7] = 0;
            if (!live) *(uint*)(state + 8) = 0;        // left stick
            if (menuOpen) *(uint*)(state + 12) = 0;    // right stick
        }
        s_shownPad[slot] = *(ushort*)(state + 4)
            | (state[6] > PadTriggerThreshold ? PadLeftTrigger : 0u)
            | (state[7] > PadTriggerThreshold ? PadRightTrigger : 0u);
    }

    private static void ForgetPad(uint index) => s_shownPad[index & 3] = 0;

    /// <summary>Whether the game already sees this menu key as held, so releasing the block cannot make it a new press.</summary>
    private static bool ShownKey(int vk)
    {
        foreach (var (menuVk, dik) in s_menuKeys)
            if (menuVk == vk && s_shownKeys[dik]) return true;
        return false;
    }

    private static uint ShownPad() => s_shownPad[0] | s_shownPad[1] | s_shownPad[2] | s_shownPad[3];

    /// <summary>The mouse is withheld as a whole: always in a menu, afterwards only while a button from the menu is down.</summary>
    private static bool MouseWithheld()
    {
        if (!Blocked) return false;
        if (s_menuOpen || !s_gateSnapTaken) return true;
        foreach (var vk in s_mouseVks)
            if (s_gateKeys[vk]) return true;
        return false;
    }

    /// <summary>For the exe's Win32 key reads, which it only falls back to without a DirectInput device.</summary>
    private static bool KeyWithheld(int vk) => Blocked && (s_menuOpen || !s_gateSnapTaken || s_gateKeys[vk & 0xFF]);

    private static (byte, byte)[] BuildMenuKeys()
    {
        var keys = new List<(byte Vk, byte Dik)>
        {
            (0x0D, 0x1C), (0x0D, 0x9C), (0x1B, 0x01), (0x20, 0x39), (0x09, 0x0F),                               // Enter, numpad Enter, Esc, Space, Tab
            (0x25, 0xCB), (0x26, 0xC8), (0x27, 0xCD), (0x28, 0xD0),                                             // arrows
            (0x31, 0x02), (0x32, 0x03), (0x33, 0x04), (0x34, 0x05), (0x35, 0x06), (0x36, 0x07),                 // 1-6
            (0x61, 0x4F), (0x62, 0x50), (0x63, 0x51), (0x64, 0x4B), (0x65, 0x4C), (0x66, 0x4D),                 // numpad 1-6
            (0x72, 0x3D), (0x73, 0x3E), (0x74, 0x3F), (0x75, 0x40), (0x76, 0x41)                                // F3-F7
        };
        // The menus read letters by name, so their position depends on the keyboard layout.
        foreach (var (vk, usDik) in new (byte, byte)[] { (0x45, 0x12), (0x46, 0x21), (0x51, 0x10), (0x52, 0x13), (0x56, 0x2F), (0x58, 0x2D) })
        {
            var scan = MapVirtualKeyW(vk, 0);
            keys.Add((vk, scan is > 0 and < 0x80 ? (byte)scan : usDik));
        }
        keys.RemoveAll(static key => IsMoveKey(key.Dik));
        return [.. keys];
    }

    [LibraryImport("user32.dll")] private static partial uint MapVirtualKeyW(uint code, uint mapType);
}
