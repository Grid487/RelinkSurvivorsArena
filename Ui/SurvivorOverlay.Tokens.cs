namespace ChaosSurvivors.Ui;

/// <summary>
/// The one set of colours, type sizes, spacing and motion every Survivors screen uses. Values marked "Relink" are read from
/// the game's own layout files (27,115 text elements and 6,037 animation clips; see research/UI_FAITHFUL_PASS.md).
/// Nothing outside this file may define a colour or a font size: tools/check_presentation.py enforces it. Sound roles live in
/// <see cref="UiCue"/>.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    /// <summary>Type scale in 1080p pixels. Relink authors text on a 3840x2160 canvas; 20, 24, 16, 18 and 22 are its most
    /// used menu sizes and 97 % of its menu text is 14 or larger, so 14 is the floor here.</summary>
    private static class Font
    {
        public const float Caption = 14f, Label = 16f, Body = 18f, Value = 20f, Lead = 22f;
        public const float Head24 = 24f, Head26 = 26f, Head28 = 28f, Title32 = 32f, Title36 = 36f, Title40 = 40f, Screen48 = 48f;
    }

    /// <summary>Shared distances in 1080p pixels.</summary>
    private static class Space
    {
        public const float Hair = 4f, Tight = 8f, Gap = 12f, Pad = 16f, Panel = 24f, Edge = 64f, Legend = 46f;
    }

    /// <summary>Relink's timings in seconds: windows fade in 167 ms and out faster, a selected button answers in 100 ms and
    /// breathes once every two seconds, and every reward pops to 1.2 and settles within 130 ms.</summary>
    private static class Motion
    {
        public const float In = 0.167f, Out = 0.1f, Pop = 0.13f, PopSize = 0.2f, Gain = 0.32f, Breath = 2f;
    }

    /// <summary>The selected-item breath: 0 to 1 and back once per <see cref="Motion.Breath"/>.</summary>
    private float Breath => 0.5f + 0.5f * MathF.Sin(_animTime * MathF.Tau / Motion.Breath);

    private static uint Tint(uint col, byte alpha) => (col & 0x00FFFFFFu) | ((uint)alpha << 24);

    // Colour carries meaning: cyan/blue = the player, a gain or the next value; gold = reward and rarity; green = HP and
    // defence; red = a cost, a loss, a refusal or an enemy. A stronger buff is never red.
    private const uint HudText = 0xFFF0FAFAu; // 250,250,240  primary text on dark: Relink ivory (9,205 text elements)
    private const uint HudSoft = 0xFFEEDCCCu; // 204,220,238  secondary text on dark
    private const uint HudMuted = 0xFFC8B9A0u; // 160,185,200  captions on dark (Relink, 50)
    private const uint HudShadow = 0xC8160802u; // 2,8,22,200  halo behind text over the live scene
    private const uint Cyan = 0xFFFFCC54u; // 84,204,255  player, Link, XP, selection
    private const uint CyanBright = 0xFFFFF4C4u; // 196,244,255  lit cyan edge or text on dark
    private const uint CyanDeep = 0xFF8C500Eu; // 14,80,140  cyan in shadow
    private const uint Gold = 0xFF68C0E6u; // 230,192,104  reward metal
    private const uint GoldBright = 0xFFB4F5FFu; // 255,245,180  reward text on dark (Relink, 85)
    private const uint GoldDeep = 0xFF286892u; // 146,104,40  gold in shadow
    private const uint Crimson = 0xFF4432DAu; // 218,50,68  enemies, bosses, danger
    private const uint CrimsonBright = 0xFF847AFFu; // 255,122,132  danger text on dark
    private const uint Green = 0xFF82D860u; // 96,216,130  HP, healing
    private const uint Ink = 0xFF503622u; // 34,54,80  primary text on frost
    private const uint InkSoft = 0xFF7D5F32u; // 50,95,125  secondary text on frost (Relink, 1,540)
    private const uint InkFaint = 0xFFB9A082u; // 130,160,185  leader dots and rules only, never words (Relink, 449)
    private const uint InkGold = 0xFF0A4182u; // 130,65,10  reward and gold values on light (Relink brown, 32)
    private const uint InkRed = 0xFF190AAFu; // 175,10,25  costs, losses, refusals on light (Relink, 123)
    private const uint InkGreen = 0xFF507D00u; // 0,125,80  defensive gains on light (Relink, 38)
    private const uint InkCyan = 0xFFC35500u; // 0,85,195  gains and next values on light (Relink, 26)
    private const uint Plate = 0xFF2E1C10u; // 16,28,46  dark plates and bands
    private const uint Sapphire = 0xFF673715u; // 21,55,103  dark-blue buttons and active tabs
    private const uint Ivory = 0xFFD9F7FFu; // 255,247,217  warm light

    // Art ramps: hue + lightness (0 black, 100 white). Panels, metals and light use these steps and nothing in between.
    private const uint Amber42 = 0xFF184860u, Amber50 = 0xFF165884u, Amber55 = 0xFF16629Au, Amber60 = 0xFF2074AAu,
        Amber68 = 0xFF2E8EBEu, Amber74 = 0xFF38A0D6u, Amber80 = 0xFF8BB8DAu, Amber81 = 0xFF60BAE2u,
        Amber82 = 0xFF18B5FFu, Amber86 = 0xFF96D0E8u, Amber87 = 0xFF52CCFFu, Amber87b = 0xFF74CCFFu,
        Amber89 = 0xFF64D5FFu, Amber90 = 0xFF78DCFFu, Amber91 = 0xFF60E0FFu, Amber91b = 0xFFB2E0F2u,
        Amber92 = 0xFF96E2FFu, Amber93c = 0xFF8CE8FFu, Amber93b = 0xFFBCE8F6u, Amber93 = 0xFFA0E8FFu,
        Amber94b = 0xFFC6ECF8u, Amber94 = 0xFFAAECFFu, Amber95 = 0xFFB4ECFFu, Amber97 = 0xFFC8F6FFu;
    private const uint Black = 0xFF000000u;
    private const uint Blue22 = 0xFF40160Au, Blue27 = 0xFF4C2610u, Blue32 = 0xFF56341Cu, Blue34 = 0xFF783014u,
        Blue37 = 0xFF6C421Cu, Blue41 = 0xFF964614u, Blue43 = 0xFF805218u, Blue49 = 0xFF966428u, Blue51 = 0xFFC8601Eu,
        Blue54 = 0xFFAE7618u, Blue57 = 0xFFD27828u, Blue63 = 0xFFD28C4Cu, Blue66b = 0xFFFF9427u,
        Blue66 = 0xFFBA9678u, Blue73 = 0xFFF0B246u, Blue79 = 0xFFFFC478u, Blue84 = 0xFFFFD296u, Blue89 = 0xFFFFE0B4u;
    private const uint Bronze32 = 0xFF082A4Au, Bronze62 = 0xFF1A64CEu, Bronze72 = 0xFF1C76FFu,
        Bronze73 = 0xFF6C92DEu, Bronze75 = 0xFF4494F2u, Bronze76 = 0xFF698DFFu, Bronze83 = 0xFF80B2FFu;
    private const uint Cream71 = 0xFF80A0B0u, Cream93 = 0xFFCCE8F4u, Cream95 = 0xFFD6ECF6u, Cream95c = 0xFFDAEBFFu,
        Cream95b = 0xFFD0F0FAu, Cream97 = 0xFFDAF6FFu, Cream98b = 0xFFE4F6FFu, Cream98 = 0xFFD6FAFFu,
        Cream99b = 0xFFF0FAFFu, Cream99 = 0xFFE8FCFFu;
    private const uint Gray98 = 0xFFFFFAF6u;
    private const uint Green30 = 0xFF2A360Eu, Green41 = 0xFF3A5816u, Green46 = 0xFF3E6A16u, Green54 = 0xFF568024u,
        Green60 = 0xFF489834u, Green65 = 0xFF6EA830u, Green73 = 0xFF80C240u, Green81 = 0xFF8CDC6Eu,
        Green83 = 0xFF60E28Eu, Green84 = 0xFFBAE860u, Green85 = 0xFF8EF048u, Green88 = 0xFFA4F86Eu,
        Green89 = 0xFFB2F684u, Green91 = 0xFFC8F4B0u, Green92 = 0xFFD3FF82u, Green92c = 0xFFD6F4BEu,
        Green92b = 0xFFC2FF9Cu, Green93 = 0xFF86FFBAu, Green95 = 0xFFEAF2E4u, Green97 = 0xFFEEFFE2u,
        Green98 = 0xFFF4FFEBu;
    private const uint Indigo70 = 0xFFEE9686u;
    private const uint Navy12 = 0xFF100602u, Navy18 = 0xFF241208u, Navy26 = 0xFF30241Eu;
    private const uint Plum42 = 0xFF781E78u, Plum61 = 0xFFA84CC6u, Plum80 = 0xFFE898F4u, Plum97 = 0xFFF8F0FFu;
    private const uint Red43b = 0xFF283A78u, Red43 = 0xFF2E228Eu, Red48 = 0xFF3A24A8u, Red54 = 0xFF3A36C0u,
        Red69 = 0xFF3E5CFFu, Red70 = 0xFF6E60FFu;
    private const uint Rose24 = 0xFF1C1034u, Rose29 = 0xFF1E164Au, Rose34 = 0xFF281E60u, Rose53 = 0xFF7644A6u,
        Rose61 = 0xFF6036E4u, Rose72 = 0xFFB276EAu, Rose74 = 0xFF8D7CFFu, Rose77 = 0xFFBA86FFu, Rose87 = 0xFFC8C2FFu,
        Rose89 = 0xFFDCC8FFu, Rose90 = 0xFFDAD6ECu, Rose90b = 0xFFD8D2FFu, Rose93 = 0xFFE2DCFFu;
    private const uint Sky60 = 0xFFAA8C34u, Sky68 = 0xFFD9A520u, Sky76 = 0xFFD6C64Au, Sky82 = 0xFFF8D65Au,
        Sky86 = 0xFFFFDC96u, Sky87 = 0xFFFFE47Au, Sky88 = 0xFFFFE696u, Sky91 = 0xFFFFECAAu;
    private const uint Slate36 = 0xFF4E3E32u, Slate46 = 0xFF6C584Au, Slate55 = 0xFF8A7262u, Slate60 = 0xFF9A826Eu,
        Slate75 = 0xFFC4B0A0u, Slate81 = 0xFFDCC4B0u, Slate87b = 0xFFF0D6BEu, Slate87 = 0xFFE2D6CEu,
        Slate89 = 0xFFF0DCC8u, Slate90 = 0xFFE8DED6u, Slate92 = 0xFFFFE8C8u, Slate93 = 0xFFF8E8DAu,
        Slate94 = 0xFFFAECE0u, Slate95b = 0xFFFFF2DCu, Slate95 = 0xFFFCF0E6u, Slate97 = 0xFFFFF6E8u,
        Slate98 = 0xFFFFFAECu;
    private const uint Teal83 = 0xFFD6E05Eu, Teal92 = 0xFFFFF698u;
    private const uint Umber16 = 0xFF040C12u, Umber25 = 0xFF122026u;
    private const uint Violet27 = 0xFF54182Cu, Violet36 = 0xFF801E48u, Violet42 = 0xFF962C5Cu,
        Violet42b = 0xFF764254u, Violet46 = 0xFFA84060u, Violet48 = 0xFFB83476u, Violet54 = 0xFFC84882u,
        Violet55 = 0xFFA86080u, Violet61 = 0xFFD26896u, Violet63 = 0xFFF0609Eu, Violet65 = 0xFFFF56BAu,
        Violet70 = 0xFFFF78BAu, Violet76 = 0xFFFF92CAu, Violet78 = 0xFFFAA6C6u, Violet84 = 0xFFFFB8E0u,
        Violet88 = 0xFFFFCEDCu, Violet89b = 0xFFF8D6DAu, Violet89 = 0xFFFFD0EAu, Violet91 = 0xFFFCDAEAu,
        Violet93 = 0xFFFFE0F4u, Violet93b = 0xFFFCE4EEu, Violet95 = 0xFFFFE9F0u, Violet96 = 0xFFFFEEF2u,
        Violet97 = 0xFFFFF3F8u;
    private const uint White = 0xFFFFFFFFu;
}
