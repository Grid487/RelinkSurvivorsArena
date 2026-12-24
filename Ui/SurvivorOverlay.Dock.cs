using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>The compact side window shared by F5 training and the F6/F7 tools: one panel, one section header, one row and one
/// button, in the dark glass and ivory of Relink's own combat HUD, because it
/// stays open over the live fight.</summary>
internal sealed unsafe partial class SurvivorOverlay
{
    /// <summary>What a dock button does, told by colour: Plain changes a value, Action opens or places something, Reward is a
    /// maximum or an evolution, Danger removes something.</summary>
    private enum DockTone { Plain, Action, Reward, Danger }

    private enum DockRowState { Off, On, Max }

    private static void DockPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float s)
    {
        dl.AddRectFilled(min + new Vector2(0, 5f * s), max + new Vector2(0, 9f * s), Tint(Navy18, 70), 4f * s);
        dl.AddRectFilledMultiColor(min, max, Tint(Blue22, 240), Tint(Blue22, 240), Tint(Navy18, 244), Tint(Navy18, 244));
        dl.AddRect(min, max, Fade(Gold, 0.55f), 2f * s, ImDrawFlags.None, 1.2f * s);
        NativeFrame(dl, min + new Vector2(4f * s), max - new Vector2(4f * s), Fade(HudMuted, 0.6f), 0.62f * s);
    }

    /// <summary>Header tab with a hairline. Returns the y below it.</summary>
    private float DockSection(ImDrawListPtr dl, float x0, float x1, float y, float s, string text, string right = "", uint rightCol = 0)
    {
        float fs = Font.Label * s, h = 24f * s, w = Measure(_body, fs, text).X + 30f * s;
        uint plate = Tint(Blue34, 235);
        if (!NativeSectionTab(dl, new(x0, y), new(x0 + w + 44f * s, y + h), plate))
            dl.AddRectFilled(new(x0, y), new(x0 + w, y + h), plate);
        dl.AddLine(new(x0 + w, y + h - 0.5f), new(x1, y + h - 0.5f), plate, 1.2f * s);
        Text(dl, _body, fs, new(x0 + 15f * s, y + (h - fs) * 0.5f - s), HudText, text);
        if (right.Length > 0)
            AlignRight(dl, _small, Font.Caption * s, new(x1 - 2f * s, y + 5f * s), rightCol != 0 ? rightCol : HudSoft, right);
        return y + h + 7f * s;
    }

    private static void DockRow(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, DockRowState state)
    {
        dl.AddRectFilled(min, max, state == DockRowState.Max ? Tint(Umber25, 215) : state == DockRowState.On ? Tint(Blue32, 190) : Tint(Navy26, 120), 2f * s);
        if (state != DockRowState.Off)
            dl.AddRectFilled(min, new(min.X + 3f * s, max.Y), state == DockRowState.Max ? Gold : Cyan);
    }

    private static uint DockRowText(DockRowState state) => state == DockRowState.Off ? HudSoft : state == DockRowState.Max ? GoldBright : HudText;

    /// <summary>A rectangular button. Hover and focus change its light, never its shape.</summary>
    private void DockButton(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, string label, DockTone tone, bool active, bool hot, float font = Font.Caption)
    {
        uint text;
        if (hot)
        {
            SelectionBar(dl, min, max, s);
            text = White;
        }
        else if (active)
        {
            var (hi, lo) = tone == DockTone.Reward ? (Amber55, Amber42) : tone == DockTone.Danger ? (Red48, Red43) : (Blue54, Blue43);
            dl.AddRectFilledMultiColor(min, max, hi, hi, lo, lo);
            dl.AddLine(new(min.X + s, min.Y + s), new(max.X - s, min.Y + s), tone == DockTone.Reward ? GoldBright : CyanBright, 1.4f * s);
            text = HudText;
        }
        else if (tone == DockTone.Action)
        {
            dl.AddRectFilledMultiColor(min, max, Blue43, Blue43, Blue27, Blue27);
            dl.AddRect(min, max, Fade(CyanBright, 0.42f), 2f * s, ImDrawFlags.None, 1.1f * s);
            dl.AddLine(new(min.X + s, min.Y + s), new(max.X - s, min.Y + s), GoldBright, 1.4f * s);
            text = HudText;
        }
        else
        {
            uint rim = tone == DockTone.Danger ? CrimsonBright : tone == DockTone.Reward ? GoldBright : HudSoft;
            dl.AddRectFilled(min, max, Tint(Navy26, 215), 2f * s);
            dl.AddRect(min, max, Fade(rim, 0.55f), 2f * s, ImDrawFlags.None, 1.1f * s);
            text = tone == DockTone.Danger ? CrimsonBright : tone == DockTone.Reward ? GoldBright : HudText;
        }
        float fs = font * s;
        string fit = FitText(_body, fs, label, Math.Max(10f, max.X - min.X - 6f * s));
        var c = (min + max) * 0.5f;
        Text(dl, _body, fs, c - new Vector2(Measure(_body, fs, fit).X * 0.5f, fs * 0.56f), text, fit);
    }

    private static void DockScrollbar(ImDrawListPtr dl, float x0, float x1, float top, float bottom, float s, float scroll, float limit, float contentHeight)
    {
        if (limit <= 0) return;
        float view = bottom - top;
        float thumb = Math.Min(view, Math.Max(18f * s, view * view / contentHeight));
        float y = top + (view - thumb) * (scroll / limit);
        dl.AddRectFilled(new(x0, top), new(x1, bottom), Fade(HudSoft, 0.22f), 2f * s);
        dl.AddRectFilled(new(x0, y), new(x1, y + thumb), Cyan, 2f * s);
    }
}
