namespace ChaosSurvivors;

internal enum MasteryElement { Fire, Water, Earth, Wind, Light, Dark }

internal readonly record struct MasteryEffect(
    uint BankId, int EffectId, double Lifetime, MasteryElement Element,
    bool FollowAnchor = false, float PlaybackRate = 1f,
    string? SoundBank = null, string? SoundEvent = null,
    string? StopEvent = null, double StopAfterSeconds = 0, bool EmbeddedMedia = false);

internal static class MasteryPresentation
{
    // Use the source move's impact when damage resolves at a target. Play
    // sustained ESTs for zones and keep their anchors until the last pulse.
    private static readonly Dictionary<MarkerKind, MasteryEffect> Effects = new()
    {
        [MarkerKind.MasteryFerryWisp] = new(0x10400, 101, 2.2, MasteryElement.Light,
            SoundBank: "wp0400", SoundEvent: "wp0400_atk_shoot_vanish_s"),
        [MarkerKind.MasteryFerryVolley] = new(0x10700, 5620, 2.6, MasteryElement.Light, FollowAnchor: true,
            SoundBank: "pl0700", SoundEvent: "pl0700_ab_slow_point_start"),
        [MarkerKind.MasteryFerryLash] = new(0x10700, 3020, 3.5, MasteryElement.Light,
            SoundBank: "pl0700", SoundEvent: "pl0700_ab_slow_point_start"),
        [MarkerKind.MasteryFerryEcho] = new(0x10700, 3510, 1.1, MasteryElement.Light,
            SoundBank: "pl0700", SoundEvent: "pl0700_ab_slow_point_start"),

        [MarkerKind.MasteryYodarhaEcho] = new(0x27200, 9300, 2.1, MasteryElement.Wind, FollowAnchor: true),
        [MarkerKind.MasteryYodarhaSever] = new(0x27200, 9300, 2.1, MasteryElement.Wind, FollowAnchor: true),
        [MarkerKind.MasteryYodarhaFlash] = new(0x27200, 5997, 2.0, MasteryElement.Wind, FollowAnchor: true,
            SoundBank: "em7200", SoundEvent: "em7200_dmg_armor_break"),

        [MarkerKind.MasteryZetaDive] = new(0x11600, 5200, 2.3, MasteryElement.Fire),
        [MarkerKind.MasteryZetaLance] = new(0x11600, 3015, 1.9, MasteryElement.Fire, FollowAnchor: true,
            SoundBank: "pl1600", SoundEvent: "pl1600_ab_07_point_start"),
        [MarkerKind.MasteryZetaVengeance] = new(0x10300, 5520, 4.6, MasteryElement.Fire,
            SoundBank: "wp0300", SoundEvent: "wp0300_ab_collateral_vanish"),

        [MarkerKind.MasteryVaseragaCleave] = new(0x11700, 2800, 1.3, MasteryElement.Dark,
            SoundBank: "pl1700", SoundEvent: "pl1700_ab_netherwrath_start_lv2"),
        [MarkerKind.MasteryVaseragaReap] = new(0x21806, 2930, 2.1, MasteryElement.Dark,
            SoundBank: "em1806", SoundEvent: "em1806_seed_vanish_point_start"),
        [MarkerKind.MasteryVaseragaWave] = new(0x27310, 9400, 0.35, MasteryElement.Dark,
            SoundBank: "em7310", SoundEvent: "em7310_atk_ddust_exp"),
        [MarkerKind.MasteryVaseragaNova] = new(0x21806, 2521, 2.6, MasteryElement.Dark,
            SoundBank: "em1806", SoundEvent: "em1806_darkball_blast_circle_start"),

        [MarkerKind.MasteryCagliostroTrap] = new(0x11800, 5420, 3.1, MasteryElement.Earth, PlaybackRate: 0.5f,
            SoundBank: "pl1800", SoundEvent: "pl1800_ab_disruption_explosion_point_start"),

        [MarkerKind.MasteryIdAether] = new(0x22300, 5031, 3.0, MasteryElement.Dark,
            SoundBank: "em2300", SoundEvent: "em2300_energy_lp"),
        [MarkerKind.MasteryIdApex] = new(0x22300, 8255, 2.2, MasteryElement.Dark,
            SoundBank: "em2300", SoundEvent: "em2300_atk_jumpingsmash_sign"),
        [MarkerKind.MasteryIdDrakeLash] = new(0x22300, 2040, 1.6, MasteryElement.Dark,
            SoundBank: "em2300", SoundEvent: "em2300_atk_jumpingsmash_sign"),
        [MarkerKind.MasteryIdDragonNova] = new(0x22300, 5150, 3.5, MasteryElement.Dark,
            SoundBank: "em2300", SoundEvent: "em2300_atk_jumpingsmash_sign"),
        [MarkerKind.MasteryIdSiphon] = new(0x22200, 5030, 2.3, MasteryElement.Dark,
            SoundBank: "em2200", SoundEvent: "em2200_kusabi_appear"),

        [MarkerKind.MasterySandalphonRay] = new(0x21805, 2310, 1.8, MasteryElement.Light,
            SoundBank: "em1805", SoundEvent: "em1805_lightning_impact_point_start"),
        [MarkerKind.MasterySandalphonDawn] = new(0x21805, 2880, 1.9, MasteryElement.Light,
            SoundBank: "em1805", SoundEvent: "em1805_lightning_impact_point_start"),
        [MarkerKind.MasterySandalphonToll] = new(0x27300, 9400, 4.4, MasteryElement.Water,
            SoundBank: "em7300", SoundEvent: "em7300_icewave_circle_start"),
        [MarkerKind.MasterySandalphonFinalToll] = new(0x27300, 9100, 4.5, MasteryElement.Water, FollowAnchor: true,
            SoundBank: "em7300", SoundEvent: "em7300_atk_p_iceblock_impact"),

        [MarkerKind.MasterySeofonSwordfall] = new(0x28000, 3688, 3.3, MasteryElement.Wind,
            SoundBank: "em8000_02_00_00", SoundEvent: "em8000_ougi_god_appear"),
        [MarkerKind.MasterySeofonBlade] = new(0x12200, 3237, 2.9, MasteryElement.Wind,
            SoundBank: "pl2200_01_02_00", SoundEvent: "pl2200_ab_02_start"),
        [MarkerKind.MasterySeofonPillar] = new(0x12200, 6006, 2.4, MasteryElement.Wind,
            SoundBank: "pl2200_01_02_00", SoundEvent: "pl2200_mskill_finish"),

        [MarkerKind.MasteryTweyenPrism] = new(0x28100, 7100, 1.3, MasteryElement.Light,
            SoundBank: "pl2300_01_02_00", SoundEvent: "pl2300_ab_add_palsy_point_start"),
        [MarkerKind.MasteryTweyenCascade] = new(0x28100, 5601, 1.3, MasteryElement.Light,
            SoundBank: "em8100_02_00_00", SoundEvent: "em8100_ougi_fin_shoot"),
        [MarkerKind.MasteryTweyenStormbow] = new(0x28100, 8330, 1.3, MasteryElement.Light,
            SoundBank: "pl2300_01_02_00", SoundEvent: "pl2300_ab_08_ground_hit_point_start"),
        [MarkerKind.MasteryTweyenIceExplosion] = new(0x20103, 5103, 1.8, MasteryElement.Water,
            SoundBank: "em7300", SoundEvent: "em7300_atk_p_icewave_impact"),

        [MarkerKind.MasteryMaglielleBlade] = new(0x12500, 3233, 2.1, MasteryElement.Light,
            SoundBank: "wp2500_02_00_00", SoundEvent: "wp2500_atk_sp_fin_set_lv3"),
        [MarkerKind.MasteryMaglielleRefrain] = new(0x12500, 3223, 2.1, MasteryElement.Light,
            SoundBank: "wp2500_02_00_00", SoundEvent: "wp2500_atk_sp_fin_set_lv2"),
        [MarkerKind.MasteryMaglielleRain] = new(0x27700, 9100, 2.3, MasteryElement.Light,
            SoundBank: "em7700_01_01_00", SoundEvent: "em7700_atk_iblis_slash_point_start"),
        [MarkerKind.MasteryMaglielleChime] = new(0x27300, 9100, 4.5, MasteryElement.Water, FollowAnchor: true,
            SoundBank: "em7300", SoundEvent: "em7300_atk_p_iceblock_impact"),

        [MarkerKind.MasteryFrostWave] = new(0x27300, 9400, 4.4, MasteryElement.Water,
            SoundBank: "em7300", SoundEvent: "em7300_icewave_circle_start"),
        [MarkerKind.MasteryIceShatter] = new(0x10800, 5342, 1.7, MasteryElement.Water,
            SoundBank: "pl0800", SoundEvent: "pl0800_attack_lvup"),
        [MarkerKind.MasteryBeatrixRelay] = new(0x27300, 9100, 4.5, MasteryElement.Water, FollowAnchor: true,
            SoundBank: "em7300", SoundEvent: "em7300_atk_p_iceblock_impact"),
        [MarkerKind.MasteryBeatrixChill] = new(0x27300, 1301, 3.0, MasteryElement.Water,
            SoundBank: "em7300", SoundEvent: "em7300_atk_p_icewave_impact"),

        [MarkerKind.MasteryFrauxHeel] = new(0x27700, 9158, 1.6, MasteryElement.Fire,
            SoundBank: "pl2800_02_00_00", SoundEvent: "pl2800_ab_02_exp"),
        [MarkerKind.MasteryFrauxBurn] = new(0x21801, 9021, 3.0, MasteryElement.Fire, PlaybackRate: 0.8f,
            SoundBank: "em1801", SoundEvent: "em1801_fireball_exp_point_start"),
        [MarkerKind.MasteryFrauxIgnition] = new(0x12800, 5702, 2.4, MasteryElement.Fire,
            SoundBank: "pl2800_02_00_00", SoundEvent: "pl2800_ab_08_exp"),

        [MarkerKind.MasteryFedielClaw] = new(0x12000, 2320, 1.2, MasteryElement.Dark,
            SoundBank: "wp2900_02_00_00", SoundEvent: "wp2900_atk_sp_deathball_ground_hit"),
        [MarkerKind.MasteryFedielOrb] = new(0x28300, 4089, 0.9, MasteryElement.Dark,
            SoundBank: "wp2900_02_00_00", SoundEvent: "wp2900_ab_8_finish_lv2"),
        [MarkerKind.MasteryFedielMire] = new(0x21806, 2625, 5.0, MasteryElement.Dark,
            SoundBank: "em1806", SoundEvent: "em1806_seed_vanish_point_start"),
        [MarkerKind.MasteryFedielEruption] = new(0x21806, 2511, 2.2, MasteryElement.Dark,
            SoundBank: "em1806", SoundEvent: "em1806_darkball_exp_point_start"),
        [MarkerKind.MasteryFedielRetaliation] = new(0x21806, 1124, 1.6, MasteryElement.Dark,
            SoundBank: "em1806", SoundEvent: "em1806_darkball_blast_circle_start"),

        [MarkerKind.MasterySkyfarerEcho] = new(0x7c0000, 0x98, 2.2, MasteryElement.Light,
            SoundBank: "core_02_00_00", SoundEvent: "core_summon_start_m"),
        [MarkerKind.MasterySkyfarerSplash] = new(0x7c0000, 0x9b, 3.0, MasteryElement.Dark,
            SoundBank: "core_02_00_00", SoundEvent: "core_summon_start_l"),

        [MarkerKind.MasteryRackamSalvoBurst] = new(0x7c0000, 0x33, 1.4, MasteryElement.Fire,
            SoundBank: "core_02_00_00", SoundEvent: "core_summon_start_m"),
        [MarkerKind.MasteryIoRolanPillar] = new(0x10d0200, 5100, 1.2, MasteryElement.Light,
            SoundBank: "so0200_02_00_00", SoundEvent: "so0200_ab_pillar_vanish",
            StopEvent: "so0200_ab_pillar_vanish_stop", StopAfterSeconds: 0.75, EmbeddedMedia: true),
        [MarkerKind.MasteryIoLogosEcho] = new(0x28401, 9040, 2.4, MasteryElement.Light,
            SoundBank: "em8400_02_00_00", SoundEvent: "em8400_atk_spbeam_ground_hit")
    };

    public static bool TryGet(MarkerKind kind, out MasteryEffect effect) => Effects.TryGetValue(kind, out effect);
}
