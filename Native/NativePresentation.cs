using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge
{
    private bool _damagePopupLogged, _damagePopupFaulted;
    private int _popupBudget;

    // Engine's ordinary damage-number dispatcher, called by DamageApply's presentation path
    // at 0x141fb9d69. Its descriptor contains no entity pointers or borrowed resources.
    // 0x24 = incoming/other special style; 0x25 = player-source flag.
    private bool TryShowSpellDamage(Vector3 position, int damage)
    {
        if (!OnStageThread || _damagePopupFaulted || _symbols.DamagePopup == 0 || _symbols.DamagePopupManager == 0 || _symbols.DamagePopupEnabled == 0 ||
            _popupBudget <= 0 || damage <= 0 || !Encounters.ValidPosition(position) ||
            !ReadMemory(_symbols.DamagePopupEnabled, out byte initialized) || initialized != 1 ||
            !ReadMemory(_symbols.DamagePopupManager, out nint manager) || (nuint)manager <= 0x10000 ||
            !ReadMemory(_symbols.UiManager, out nint ui) || (nuint)ui <= 0x10000 ||
            !TryActiveCamera(out _)) return false;

        try
        {
            // Native dispatcher consumes only the aligned descriptor, including the four-component world position.
            byte* raw = stackalloc byte[0x3f];
            byte* param = (byte*)(((nuint)raw + 15) & ~(nuint)15);
            NativeMemory.Clear(param, 0x30);
            *(int*)param = damage;
            *(Vector4*)(param + 0x10) = new Vector4(position + new Vector3(0, 2.0f, 0), 1f);
            *(float*)(param + 0x20) = IsSurvivorsAudioScoped ? SurvivorsDamageNumberScale : 1f;
            param[0x25] = 1; // local player attack, not an incoming hit
            param[0x2c] = 1; // normal damage presentation
            _popupBudget--;
            if (_damagePopupHook is not null)
                _damagePopupHook.OriginalFunction(param);
            else
                ((delegate* unmanaged<byte*, void>)_symbols.DamagePopup)(param);
            if (!_damagePopupLogged)
            {
                _damagePopupLogged = true;
                _log("spell damage: dispatched ordinary native damage number");
            }
            return true;
        }
        catch (Exception e)
        {
            _damagePopupFaulted = true;
            _log($"native damage popup disabled after fault ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    // Same bank-key conversion and resource-existence check used by the native VFX wrapper
    // (0x140659cf7..0x140659d2c). No speculative effect IDs or calls on a missing bank.
    private bool HasEst(uint objectId, int effectId)
    {
        if (_symbols.ResolveEstBank == 0 || _symbols.EstExists == 0) return false;
        byte* raw = stackalloc byte[0x3f];
        uint* resolved = (uint*)(((nuint)raw + 15) & ~(nuint)15);
        NativeMemory.Clear(resolved, 0x30);
        ((delegate* unmanaged<nint, uint, void>)_symbols.ResolveEstBank)((nint)resolved, objectId);
        uint bank = resolved[3];
        if (bank == 0 || bank == uint.MaxValue) return false;
        uint* key = stackalloc uint[2] { bank == 0x7c0000 ? 1u : 2u, bank == 0x7c0000 ? 0u : bank };
        return ((delegate* unmanaged<uint*, int, int>)_symbols.EstExists)(key, effectId) != 0;
    }
}
