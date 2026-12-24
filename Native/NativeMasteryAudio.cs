using System.Diagnostics;
using System.Numerics;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge
{
    private readonly record struct MasterySound(string Bank, string Event, double DelaySeconds = 0,
        string? StopEvent = null, double StopAfterSeconds = 0, bool EmbeddedMedia = false);
    private readonly record struct MasterySoundBanks(uint Events, uint Media);

    private static MasterySound? MasterySoundFor(MarkerKind kind) => kind switch
    {
        MarkerKind.MasteryRosettaBriar => new("em2200", "em2200_atk_sp_counter_impact"),
        MarkerKind.MasteryRosettaLash => new("pl0600", "pl0600_ab_perfumetrace_vanish"),
        MarkerKind.MasteryCharlottaBeam => new("em1805", "em1805_atk_lightbreath_s"),
        MarkerKind.MasteryCharlottaPulse => new("em1805", "em1805_atk_judgelight_blast"),
        MarkerKind.MasteryGhandagozaShockwave => new("em180x", "em1800_atk_fireball_explosion"),
        MarkerKind.MasteryGhandagozaFlamePalm => new("pl1500", "pl1500_hit_ab_original_impact", 55.0 / 60),
        MarkerKind.MasteryNarmayaCrescent => new("wp1400", "wp1400_mov_set2_1"),
        MarkerKind.MasteryLancelotIceBurst => new("em7300", "em7300_atk_p_iceblock_impact"),
        MarkerKind.MasteryVaneEruption => new("em2000_02_00_00", "em2000_ex_charge_nomal"),
        MarkerKind.MasteryVaneCounter => new("em0500", "em0500_atk_jumpatk_land"),
        MarkerKind.MasteryPercivalWave => new("em7100_02_00_00", "em7100_ex_fireball_exp"),
        MarkerKind.MasteryPercivalVortex => new("em1801", "em1801_fireball_exp_point_start"),
        MarkerKind.MasterySiegfriedWyrmCleave => new("em2200", "em2200_atk_sp_counter_impact"),
        MarkerKind.MasteryRackamOverpressure => new("wp0500", "wp0500_atk_sp_bom_vanish_s"),
        MarkerKind.MasteryRackamPiercingRound => new("wp0300", "wp0300_ab_collateral_point_start"),
        MarkerKind.MasteryIoPrismaticVortex => new("wp0400", "wp0400_concentration_point_start"),
        MarkerKind.MasteryCoreShockBlast => new("core_02_00_00", "core_summon_start_m"),
        MarkerKind.MasteryYodarhaEcho or MarkerKind.MasteryYodarhaSever =>
            new("em7200", "em7200_atk_slash_groundcrack", 0.15),
        MarkerKind.MasteryZetaDive =>
            new("pl1600", "pl1600_ab_02_point_start", StopEvent: "pl1600_ab_02_point_end", StopAfterSeconds: 1.63),
        MarkerKind.ProtoBahamut =>
            new("so0300_02_00_00", "so0300_summon", EmbeddedMedia: true),
        MarkerKind.ProtoBahamutEvo =>
            new("so0400_02_00_00", "so0400_summon", EmbeddedMedia: true),
        _ when MasteryPresentation.TryGet(kind, out var authored) &&
            authored.SoundBank is { } bank && authored.SoundEvent is { } sound =>
            new(bank, sound, StopEvent: authored.StopEvent, StopAfterSeconds: authored.StopAfterSeconds, EmbeddedMedia: authored.EmbeddedMedia),
        _ => null
    };

    private readonly Dictionary<string, MasterySoundBanks> _masterySoundBanks = new(StringComparer.Ordinal);

    private bool TryPlayMasterySound(ActiveEffect effect, nint behavior, MarkerKind marker, Vector3 audioOffset, long now)
    {
        if (MasterySoundFor(marker) is not { } sound) return false;
        effect.MasterySoundBank = sound.Bank;
        if (!_masterySoundBanks.ContainsKey(sound.Bank))
        {
            // Most Wwise files separate event definitions from their media; self-contained banks embed DATA directly.
            uint media = sound.EmbeddedMedia ? 0u : LoadNamedSoundBank(sound.Bank + "_m");
            _masterySoundBanks.Add(sound.Bank, new(LoadNamedSoundBank(sound.Bank), media));
        }
        if (sound.DelaySeconds <= 0)
            PlayNamedAudio(behavior, sound.Event, audioOffset);

        string? delayed = sound.DelaySeconds > 0 ? sound.Event : sound.StopEvent;
        if (delayed is { } cue)
        {
            double delay = sound.DelaySeconds > 0 ? sound.DelaySeconds : sound.StopAfterSeconds;
            effect.DelayedMasterySound = cue;
            effect.DelayedMasterySoundAt = now + (long)(delay * Stopwatch.Frequency);
            effect.MasteryAudioOffset = audioOffset;
        }
        return true;
    }

    private void ReleaseMasterySoundBanksWhenIdle()
    {
        if (_masterySoundBanks.Count == 0) return;
        foreach (string bank in _masterySoundBanks.Keys.ToArray())
        {
            if (_activeEffects.Any(effect => effect.MasterySoundBank == bank && !ConfirmedEffectDead(effect.Handle)))
                continue;
            if (!_masterySoundBanks.Remove(bank, out var banks)) continue;
            if (banks.Events != 0)
                ((delegate* unmanaged<uint, nint, int>)_symbols.UnloadSoundBank)(banks.Events, 0);
            if (banks.Media != 0)
                ((delegate* unmanaged<uint, nint, int>)_symbols.UnloadSoundBank)(banks.Media, 0);
        }
    }
}
