using System.Runtime.InteropServices;

namespace ChaosSurvivors;

/// <summary>
/// Releases Relink's per-frame mid-screen mouse re-centering (<c>SetCursorPos</c> / <c>ClipCursor</c>) while
/// the upgrade draft or Folca Legacy Shop overlay is open, while feeding the game's own <c>GetCursorPos</c>
/// calls the frozen center coordinate so camera mouse-look sees zero delta both during and immediately after close.
/// Patches only the main EXE's <c>USER32.dll</c> import table; the overlay's own direct <c>user32.dll</c>
/// P/Invoke reads the real physical cursor position.
/// </summary>
internal static unsafe partial class CursorUnlock
{
    private const long PostCloseRecenterGraceMs = 150;

    private static delegate* unmanaged<int, int, int> s_setCursorPos;
    private static delegate* unmanaged<int*, int> s_getCursorPos;
    private static delegate* unmanaged<nint, int> s_clipCursor;

    private static volatile bool s_installed;
    private static volatile bool s_free;
    private static long s_recenterUntilMs;
    private static int s_epoch;
    private static int s_lockedEpoch = -1;
    private static int s_lockedX, s_lockedY;

    public static bool Installed => s_installed;

    public static void Install()
    {
        if (s_installed) return;
        try
        {
            var exe = GetModuleHandleW(null);
            if (exe == 0) return;

            var patched = new List<string>(3);
            fixed (delegate* unmanaged<int, int, int>* p = &s_setCursorPos)
                if (PatchIat(exe, "USER32.dll", "SetCursorPos", (nint)(delegate* unmanaged<int, int, int>)&SetCursorPosDetour, (nint*)p))
                    patched.Add("SetCursorPos");
            fixed (delegate* unmanaged<int*, int>* p = &s_getCursorPos)
                if (PatchIat(exe, "USER32.dll", "GetCursorPos", (nint)(delegate* unmanaged<int*, int>)&GetCursorPosDetour, (nint*)p))
                    patched.Add("GetCursorPos");
            fixed (delegate* unmanaged<nint, int>* p = &s_clipCursor)
                if (PatchIat(exe, "USER32.dll", "ClipCursor", (nint)(delegate* unmanaged<nint, int>)&ClipCursorDetour, (nint*)p))
                    patched.Add("ClipCursor");

            s_installed = patched.Count > 0;
            Log.Info($"cursor unlock: {(s_installed ? "installed" : "NOT installed")} — exe imports [{string.Join(", ", patched)}]");
        }
        catch (Exception error)
        {
            Log.Warn($"cursor unlock installation failed ({error.GetType().Name}: {error.Message})");
        }
    }

    public static void SetFree(bool free)
    {
        if (!s_installed) return;
        if (free)
        {
            if (!s_free)
            {
                Interlocked.Increment(ref s_epoch);
                Volatile.Write(ref s_recenterUntilMs, 0);
                s_free = true;
                // Release any active center/window clip rect so the cursor can move freely over all upgrade cards.
                if (s_clipCursor != null)
                {
                    try { s_clipCursor(0); } catch { /* best-effort */ }
                }
            }
        }
        else if (s_free)
        {
            // Keep GetCursorPos returning the frozen center point briefly until the game's first SetCursorPos
            // re-centers the physical cursor, preventing any single-frame camera snap when resuming combat.
            Volatile.Write(ref s_recenterUntilMs, Environment.TickCount64 + PostCloseRecenterGraceMs);
            s_free = false;
        }
    }

    public static void Reset()
    {
        s_free = false;
        Volatile.Write(ref s_recenterUntilMs, 0);
    }

    [UnmanagedCallersOnly]
    private static int SetCursorPosDetour(int x, int y)
    {
        if (s_free)
        {
            // Record the game's intended re-center point without snapping the physical OS cursor back to center.
            s_lockedX = x;
            s_lockedY = y;
            Volatile.Write(ref s_lockedEpoch, Volatile.Read(ref s_epoch));
            return 1;
        }

        // Passing through SetCursorPos after closing ends the post-close grace window immediately.
        if (Volatile.Read(ref s_recenterUntilMs) != 0)
            Volatile.Write(ref s_recenterUntilMs, 0);
        return s_setCursorPos(x, y);
    }

    [UnmanagedCallersOnly]
    private static int GetCursorPosDetour(int* point)
    {
        if (point == null) return s_getCursorPos(point);
        var free = s_free;
        var inGrace = !free && Volatile.Read(ref s_recenterUntilMs) is > 0 and var until && Environment.TickCount64 < until;
        if (!free && !inGrace)
        {
            if (Volatile.Read(ref s_recenterUntilMs) != 0)
                Volatile.Write(ref s_recenterUntilMs, 0);
            return s_getCursorPos(point);
        }

        var epoch = Volatile.Read(ref s_epoch);
        if (Volatile.Read(ref s_lockedEpoch) != epoch)
        {
            int* real = stackalloc int[2];
            if (s_getCursorPos(real) == 0) return 0;
            s_lockedX = real[0];
            s_lockedY = real[1];
            Volatile.Write(ref s_lockedEpoch, epoch);
        }
        point[0] = s_lockedX;
        point[1] = s_lockedY;
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int ClipCursorDetour(nint rect)
    {
        // Ignore non-null clip rectangles while the upgrade overlay owns the cursor so it can never be trapped at center.
        if (s_free && rect != 0) return 1;
        return s_clipCursor(rect);
    }

    private static bool PatchIat(nint module, string dll, string function, nint detour, nint* originalTarget)
    {
        if (module == 0 || detour == 0 || originalTarget == null) return false;
        var b = (byte*)module;
        if (*(ushort*)b != 0x5A4D) return false;
        var nt = b + *(int*)(b + 0x3C);
        if (*(uint*)nt != 0x4550) return false;
        var opt = nt + 24;
        if (*(ushort*)opt != 0x20B) return false; // PE32+
        var importRva = *(uint*)(opt + 112 + 8);  // IMAGE_DIRECTORY_ENTRY_IMPORT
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
                if ((lookup[i] & 0x8000000000000000UL) != 0) continue; // by ordinal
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

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial nint GetModuleHandleW(string? name);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool VirtualProtect(nint address, nuint size, uint protect, out uint old);
}
