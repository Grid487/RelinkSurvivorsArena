using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

// The hub's push buttons, state tags and claim marker, built from Relink's own hex plates.
// References (ui/layouts, 1080p units):
//   limitbonus/prefabs/lb_skilltree_info01  "acquire" control: a hex plate with the button glyph left of its label
//   common/window/prefabs/window_chami01    con_guide01: hex plate plus the additive plate03_add01 that breathes to ask for a press
//   cmn_main_new + cmn_main_new_eff01       the amber "something new" diamond and its ring, used by 127 layouts
// Gold = a reward to take, navy = an ordinary action. A plate that cannot be pressed has no shadow and no light.
internal sealed unsafe partial class SurvivorOverlay
{
    private enum PlateTone { Claim, Action }

    private readonly record struct PlateState(bool Enabled = true, bool Focused = false, bool Hovered = false, bool Pressed = false)
    {
        public bool Lit => Enabled && (Focused || Hovered);
    }

    /// <summary>A hexagon with pointed ends: the drawn stand-in for the game's plates.</summary>
    private static void HexShape(ImDrawListPtr dl, Vector2 min, Vector2 max, uint top, uint bottom, uint rim, float thickness)
    {
        float mid = (min.Y + max.Y) * 0.5f, cut = MathF.Min((max.Y - min.Y) * 0.42f, (max.X - min.X) * 0.5f);
        Vector2 l = new(min.X, mid), r = new(max.X, mid), tl = new(min.X + cut, min.Y), tr = new(max.X - cut, min.Y),
            br = new(max.X - cut, max.Y), bl = new(min.X + cut, max.Y);
        if (((top | bottom) >> 24) != 0)
        {
            uint centre = Lerp(top, bottom, 0.5f);
            QuadGradient(dl, tl, tr, r, l, top, top, centre, centre);
            QuadGradient(dl, l, r, br, bl, centre, centre, bottom, bottom);
        }
        if (thickness <= 0) return;
        dl.AddLine(l, tl, rim, thickness);
        dl.AddLine(tl, tr, rim, thickness);
        dl.AddLine(tr, r, rim, thickness);
        dl.AddLine(r, br, rim, thickness);
        dl.AddLine(br, bl, rim, thickness);
        dl.AddLine(bl, l, rim, thickness);
    }

    /// <summary>
    /// Draws a button body and returns where its label goes: the ink colour and the pressed-down offset.
    /// The hit rectangle is always <paramref name="min"/>..<paramref name="max"/>; only the art moves.
    /// </summary>
    private (uint Ink, Vector2 Offset) ButtonPlate(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, PlateTone tone, PlateState state)
    {
        bool claim = tone == PlateTone.Claim;
        string plate = claim ? "cmn_win_assist_plate09" : "cmn_win_assist_plate10";
        bool native = _ui?.Ready(plate) == true;
        bool pressed = state.Enabled && state.Pressed;
        var offset = new Vector2(0, pressed ? 2f * s : 0f);
        uint light = claim ? GoldBright : CyanBright;

        void Body(Vector2 a, Vector2 b, uint tint, uint top, uint bottom, uint rim)
        {
            if (!native || !_ui!.ThreeH(dl, plate, a, b, tint)) HexShape(dl, a, b, top, bottom, rim, 1.4f * s);
        }

        if (state.Enabled)
        {
            float glow = state.Lit ? 0.8f + 0.2f * Breath : claim ? 0.2f + 0.35f * Breath : 0f;
            if (pressed) glow = 0f;
            var grow = new Vector2(7f, 6f) * s;
            if (glow > 0 && _ui?.ThreeH(dl, "cmn_win_assist_plate03_add01", min - grow, max + grow, Fade(light, glow)) != true)
                Glow(dl, (min + max) * 0.5f, (max.X - min.X) * 0.5f, Fade(light, glow * 0.3f));
            // Cast shadow: what separates something to press from the flat tags beside it.
            var drop = new Vector2(0, (pressed ? 2.5f : 4f) * s);
            uint shade = Tint(Navy12, 125);
            Body(min + drop, max + drop, shade, shade, shade, 0);
        }

        var p = min + offset;
        var q = max + offset;
        // The navy plate's face is translucent; a dark base keeps its label readable over frost.
        if (!claim && native)
            HexShape(dl, p + new Vector2(3f * s), q - new Vector2(3f * s), Tint(state.Enabled ? Blue27 : Slate55, 205),
                Tint(state.Enabled ? Navy26 : Slate55, 205), 0, 0);
        uint white = !state.Enabled ? Tint(Slate75, 235) : !pressed ? White : claim ? Amber86 : Slate81;
        Body(p, q, white,
            !state.Enabled ? Slate60 : claim ? Amber87b : Blue43,
            !state.Enabled ? Slate55 : claim ? Amber74 : Blue27,
            !state.Enabled ? Slate81 : claim ? Ivory : CyanBright);

        if (state.Lit && !pressed)
        {
            // The game lights the chosen item by adding its own glow plate over it.
            _ui?.ThreeH(dl, "cmn_win_assist_plate03_add01", p, q, Fade(light, 0.6f));
            // Two rims: the bright one reads on blue and dark ground, the saturated one on frost and parchment.
            HexShape(dl, p - new Vector2(4f, 3.5f) * s, q + new Vector2(4f, 3.5f) * s, 0, 0, claim ? Amber82 : InkCyan, 2f * s);
            HexShape(dl, p - new Vector2(2f * s), q + new Vector2(2f * s), 0, 0, Fade(claim ? Ivory : CyanBright, 0.95f), 1.5f * s);
            float mid = (p.Y + q.Y) * 0.5f;
            DrawSparkle(dl, new(p.X, mid), (6f + 3f * Breath) * s, claim ? Ivory : CyanBright);
            DrawSparkle(dl, new(q.X, mid), (9f - 3f * Breath) * s, claim ? Ivory : CyanBright);
        }
        return (!state.Enabled ? HudSoft : claim ? Umber16 : HudText, offset);
    }

    /// <summary>A complete button: plate, optional confirm glyphs and a centred label.</summary>
    private void PlateButton(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, string label, float fontSize,
        PlateTone tone, PlateState state, bool confirmKeys = false, string? icon = null)
    {
        var (ink, offset) = ButtonPlate(dl, min, max, s, tone, state);
        var c = (min + max) * 0.5f + offset;
        float keys = confirmKeys ? MeasureKeycap("Enter", s) + 4f * s + MeasurePadGlyph("A", s) + 10f * s : icon is not null ? fontSize * 1.3f + 8f * s : 0f;
        float cap = (max.Y - min.Y) * 0.55f;
        float room = max.X - min.X - cap * 2f - keys;
        float fs = fontSize * MathF.Min(1f, room / MathF.Max(1f, Measure(_body, fontSize, label).X));
        float width = Measure(_body, fs, label).X;
        float x = c.X - (keys + width) * 0.5f;
        if (confirmKeys)
        {
            float kx = x + Keycap(dl, new(x, c.Y), "Enter", s) + 4f * s;
            PadGlyph(dl, new(kx, c.Y), "A", s);
        }
        else if (icon is not null)
        {
            var half = new Vector2(fontSize * 0.65f);
            var ic = new Vector2(x + half.X, c.Y);
            if (_ui?.Fit(dl, icon, ic - half, ic + half) != true) DrawDiamond(dl, ic, half.X * 0.6f, half.Y * 0.75f, GoldBright);
        }
        TextBold(dl, _body, fs, new(x + keys, c.Y - fs * 0.45f), ink, label, 0.7f * s);
    }

    /// <summary>LOCKED / UNLOCKED: the same plate family, flat and unlit, with the game's padlock or check.</summary>
    private void StateTag(ImDrawListPtr dl, Vector2 centre, float s, bool unlocked)
    {
        string label = unlocked ? "UNLOCKED" : "LOCKED";
        string icon = unlocked ? "cmn_main_icon_check02" : "cmn_main_unlock04";
        string plate = unlocked ? "cmn_win_assist_plate04" : "cmn_win_assist_plate03";
        float fs = Font.Caption * s, h = 26f * s, iconW = 14f * s, gap = 5f * s;
        float text = Measure(_body, fs, label).X;
        float w = text + iconW + gap + h * 1.5f;
        var half = new Vector2(w, h) * 0.5f;
        if (_ui?.ThreeH(dl, plate, centre - half, centre + half, White) != true)
            HexShape(dl, centre - half, centre + half, unlocked ? Amber50 : Blue37, unlocked ? Amber42 : Navy26,
                unlocked ? Gold : HudSoft, 1.1f * s);
        float x = centre.X - (iconW + gap + text) * 0.5f;
        var ic = new Vector2(x + iconW * 0.5f, centre.Y);
        var ih = new Vector2(iconW * 0.5f);
        uint ink = unlocked ? GoldBright : HudSoft;
        if (_ui?.Fit(dl, icon, ic - ih, ic + ih, ink) != true) DrawDiamond(dl, ic, 4f * s, 5f * s, ink);
        Text(dl, _body, fs, new(x + iconW + gap, centre.Y - fs * 0.46f), HudText, label);
    }

    /// <summary>Rewards waiting: the game's amber "new" diamond and pulsing ring, holding a count instead of its "!".</summary>
    private void ClaimMarker(ImDrawListPtr dl, Vector2 centre, float s, string count)
    {
        float r = 15f * s;
        float pulse = _animTime / Motion.Breath % 1f;
        float ring = r * (1f + 0.45f * pulse);
        _ui?.Image(dl, "cmn_main_new_eff01", centre - new Vector2(ring), centre + new Vector2(ring), Fade(White, 1f - pulse));
        if (_ui?.Image(dl, "cmn_main_new", centre - new Vector2(r), centre + new Vector2(r)) != true)
            DrawDiamond(dl, centre, r * 0.92f, r * 0.92f, Umber16, Ivory, 1.4f * s);
        DrawDiamond(dl, centre, r * 0.74f, r * 0.74f, Amber82);
        float fs = Font.Caption * s;
        Center(dl, _body, fs, centre - new Vector2(0, fs * 0.47f), Umber16, count);
    }
}
