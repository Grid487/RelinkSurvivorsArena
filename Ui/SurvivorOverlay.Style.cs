using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Relink's visual language, shared by the combat HUD and the menus. Sources: the user's in-game captures of the stock
/// HUD and the atlas study recorded in Chaos++ Skyfarer Arena Round 39 (<c>ui/atlas/pause_party</c>, <c>hud_linklevel</c>,
/// <c>hud_emparameter</c>, <c>hud_chainchance</c>); nothing from the game's files is shipped.
/// <list type="bullet">
/// <item>Combat HUD: no opaque slabs. White DIN text with a soft dark halo floats over translucent plates that fade out
/// sideways; cyan marks the player/Link, gold marks SBA and rewards, crimson marks enemies. Elements hug the screen
/// corners and edges and keep the centre clear.</item>
/// <item>Menus: the paused scene blurred under a pale frosted wash; frosted white cards with navy ink, a cyan
/// selection bar with white rim and sparkles, dark ribbon plates with gold ends, slanted section tabs, diamond rank pips,
/// chrome italic numerals for levels and big numbers, white keycaps in a dark legend strip along the bottom.</item>
/// </list>
/// The game's Latin UI face is PF DIN Text Pro; Windows Bahnschrift (DIN) stands in, Palatino Bold Italic stands in for
/// the chrome italic numerals.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private static uint Fade(uint col, float a) =>
        (col & 0x00FFFFFFu) | ((uint)Math.Clamp((int)(((col >> 24) & 0xFF) * a), 0, 255) << 24);

    private static uint Lerp(uint a, uint b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        uint Ch(int sh) => (uint)Math.Clamp((int)MathF.Round(((a >> sh) & 0xFF) + ((((b >> sh) & 0xFF) - (float)((a >> sh) & 0xFF)) * t)), 0, 255);
        return Ch(0) | (Ch(8) << 8) | (Ch(16) << 16) | (Ch(24) << 24);
    }

    private static float EaseOutCubic(float t) { t = Math.Clamp(t, 0f, 1f); return 1f - MathF.Pow(1f - t, 3f); }

    private static float EaseOutBack(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * MathF.Pow(t - 1f, 3f) + c1 * MathF.Pow(t - 1f, 2f);
    }

    // ---- text ----

    private static Vector2 Measure(ImFontPtr font, float size, string value)
    {
        if (string.IsNullOrEmpty(value)) return Vector2.Zero;
        unsafe { if (font.NativePtr == null) return ImGui.CalcTextSize(value) * (size / ImGui.GetFontSize()); }
        return font.CalcTextSizeA(size, float.MaxValue, 0f, value);
    }

    private static string FitText(ImFontPtr font, float size, string value, float maxWidth)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (Measure(font, size, value).X <= maxWidth) return value;
        const string ellipsis = "...";
        var len = value.Length;
        while (len > 1 && Measure(font, size, value[..len] + ellipsis).X > maxWidth)
            len--;
        return len <= 1 ? value[..1] : value[..len].TrimEnd() + ellipsis;
    }

    /// <summary>Preview tool only: every string drawn, with its pixel size, box and colour.</summary>
    internal static Action<float, Vector2, Vector2, Vector4, uint, string>? PreviewText = null;

    private static void Text(ImDrawListPtr draw, ImFontPtr font, float size, Vector2 origin, uint color, string value)
    {
        if ((color & 0xFF000000u) == 0 || string.IsNullOrEmpty(value)) return;
        PreviewText?.Invoke(size, origin, Measure(font, size, value), new Vector4(draw.GetClipRectMin(), draw.GetClipRectMax().X, draw.GetClipRectMax().Y), color, value);
        draw.AddText(font, size, origin, color, value);
    }

    /// <summary>Faux-medium weight: Bahnschrift loads at Regular, so headings are struck twice a hair apart.</summary>
    private static void TextBold(ImDrawListPtr draw, ImFontPtr font, float size, Vector2 origin, uint color, string value, float s)
    {
        Text(draw, font, size, origin, color, value);
        Text(draw, font, size, origin + new Vector2(0.6f * s, 0f), color, value);
    }

    /// <summary>The stock HUD's text treatment: white face with a soft dark halo, readable over any scene.</summary>
    private static void HudLabel(ImDrawListPtr draw, ImFontPtr font, float size, Vector2 origin, uint color, string value, float s, bool bold = false)
    {
        if (string.IsNullOrEmpty(value)) return;
        float a = ((color >> 24) & 0xFF) / 255f;
        var halo = Fade(HudShadow, 0.55f * a);
        var o = 1.1f * s;
        Text(draw, font, size, origin + new Vector2(-o, 0), halo, value);
        Text(draw, font, size, origin + new Vector2(o, 0), halo, value);
        Text(draw, font, size, origin + new Vector2(0, -o), halo, value);
        Text(draw, font, size, origin + new Vector2(0, o * 1.4f), Fade(HudShadow, 0.85f * a), value);
        if (bold) TextBold(draw, font, size, origin, color, value, s);
        else Text(draw, font, size, origin, color, value);
    }

    private static void Center(ImDrawListPtr draw, ImFontPtr font, float size, Vector2 origin, uint color, string value) =>
        Text(draw, font, size, origin - new Vector2(Measure(font, size, value).X / 2, 0), color, value);

    private static void AlignRight(ImDrawListPtr draw, ImFontPtr font, float size, Vector2 origin, uint color, string value) =>
        Text(draw, font, size, origin - new Vector2(Measure(font, size, value).X, 0), color, value);

    private static float MeasureSpaced(ImFontPtr font, float size, string text, float spacing)
    {
        var w = 0f;
        foreach (var ch in text) w += Measure(font, size, ch.ToString()).X + spacing;
        return Math.Max(0f, w - spacing);
    }

    /// <summary>Letter-spaced caps (ribbon plates, section labels). Returns the drawn width.</summary>
    private static float TextSpaced(ImDrawListPtr dl, ImFontPtr font, float size, Vector2 pos, uint col, string text, float spacing, uint shadow = 0)
    {
        var x = pos.X;
        foreach (var ch in text)
        {
            var s = ch.ToString();
            if (shadow != 0) Text(dl, font, size, new Vector2(x + 1f, pos.Y + 1f), shadow, s);
            Text(dl, font, size, new Vector2(x, pos.Y), col, s);
            x += Measure(font, size, s).X + spacing;
        }
        return Math.Max(0f, x - pos.X - spacing);
    }

    /// <summary>Chrome italic numerals (Lvl digits, LINK %, damage): dark outline, cool base, bright upper half.</summary>
    private static void ChromeText(ImDrawListPtr dl, ImFontPtr font, float size, Vector2 pos, string text, float alpha,
        uint top, uint bottom, uint outline, float outlinePx)
    {
        if (string.IsNullOrEmpty(text) || alpha <= 0.01f) return;
        var sz = Measure(font, size, text);
        // The game's own chrome italic numerals (hud_lnklv_num), centred in the box the stand-in font would fill.
        // Below ~28 px the unmipped sprites lose their chrome highlights, so small numerals keep the outlined font.
        if (size >= 28f && s_ui is { } kit && kit.CanDrawNumber(text))
        {
            var h = size * 1.3f;
            var nw = kit.NumberWidth(text, h);
            var asc = font.Ascent * size / Math.Max(1f, font.FontSize);
            var at = new Vector2(pos.X + (sz.X - nw) * 0.5f, pos.Y + asc - 0.785f * h);
            var shade = Fade(outline, alpha * 0.6f);
            kit.Number(dl, text, at + new Vector2(outlinePx * 0.8f, outlinePx * 1.3f), h, shade, shade);
            kit.Number(dl, text, at, h, Fade(Lerp(bottom, White, 0.45f), alpha), Fade(Lerp(top, bottom, 0.35f), alpha));
            return;
        }
        var o = Fade(outline, alpha);
        for (var i = 0; i < 8; i++)
        {
            var a = i * MathF.PI / 4f;
            Text(dl, font, size, pos + new Vector2(MathF.Cos(a), MathF.Sin(a)) * outlinePx, o, text);
        }
        Text(dl, font, size, pos, Fade(bottom, alpha), text);
        dl.PushClipRect(pos - new Vector2(4f, 4f), pos + new Vector2(sz.X + 8f, sz.Y * 0.54f), true);
        Text(dl, font, size, pos, Fade(top, alpha), text);
        dl.PopClipRect();
    }

    /// <summary>Greedy word wrap into lines no wider than <paramref name="width"/>.</summary>
    private static List<string> Wrap(ImFontPtr font, float size, string text, float width)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return lines;
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Measure(font, size, candidate).X > width)
            {
                lines.Add(line);
                line = word;
            }
            else line = candidate;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    /// <summary>Draws wrapped text and returns the y below it. Lines past <paramref name="maxLines"/> end in "...".</summary>
    private static float Paragraph(ImDrawListPtr dl, ImFontPtr font, float size, Vector2 pos, float width, uint col, string text,
        float lineGap = 1.28f, int maxLines = 99, bool centered = false)
    {
        var lines = Wrap(font, size, text, width);
        var y = pos.Y;
        for (int i = 0; i < lines.Count && i < maxLines; i++)
        {
            var line = i == maxLines - 1 && lines.Count > maxLines ? FitText(font, size, lines[i] + " ...", width) : lines[i];
            if (centered) Center(dl, font, size, new Vector2(pos.X + width * 0.5f, y), col, line);
            else Text(dl, font, size, new Vector2(pos.X, y), col, line);
            y += size * lineGap;
        }
        return y;
    }

    // ---- geometry ----

    /// <summary>Quad with a colour per corner (ImGui only offers per-corner colour on axis-aligned rects).</summary>
    private static void QuadGradient(ImDrawListPtr dl, Vector2 a, Vector2 b, Vector2 c, Vector2 d, uint ca, uint cb, uint cc, uint cd)
    {
        if (((ca | cb | cc | cd) & 0xFF000000u) == 0) return;
        var uv = ImGui.GetFontTexUvWhitePixel();
        dl.PrimReserve(6, 4);
        var idx = (ushort)dl._VtxCurrentIdx;
        dl.PrimWriteIdx(idx); dl.PrimWriteIdx((ushort)(idx + 1)); dl.PrimWriteIdx((ushort)(idx + 2));
        dl.PrimWriteIdx(idx); dl.PrimWriteIdx((ushort)(idx + 2)); dl.PrimWriteIdx((ushort)(idx + 3));
        dl.PrimWriteVtx(a, uv, ca);
        dl.PrimWriteVtx(b, uv, cb);
        dl.PrimWriteVtx(c, uv, cc);
        dl.PrimWriteVtx(d, uv, cd);
    }

    /// <summary>Triangle with a colour per vertex (light rays that fade to nothing).</summary>
    private static void TriangleGradient(ImDrawListPtr dl, Vector2 a, Vector2 b, Vector2 c, uint ca, uint cb, uint cc)
    {
        if (((ca | cb | cc) & 0xFF000000u) == 0) return;
        var uv = ImGui.GetFontTexUvWhitePixel();
        dl.PrimReserve(3, 3);
        var idx = (ushort)dl._VtxCurrentIdx;
        dl.PrimWriteIdx(idx); dl.PrimWriteIdx((ushort)(idx + 1)); dl.PrimWriteIdx((ushort)(idx + 2));
        dl.PrimWriteVtx(a, uv, ca);
        dl.PrimWriteVtx(b, uv, cb);
        dl.PrimWriteVtx(c, uv, cc);
    }

    /// <summary>Soft radial glow made of a fan whose rim is fully transparent.</summary>
    private static void Glow(ImDrawListPtr dl, Vector2 c, float r, uint col, int segments = 32)
    {
        if ((col & 0xFF000000u) == 0 || r <= 0.5f) return;
        var rim = Fade(col, 0f);
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments, a1 = (i + 1) * MathF.Tau / segments;
            TriangleGradient(dl, c, c + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * r, c + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * r, col, rim, rim);
        }
    }

    /// <summary>
    /// Translucent plate that fades out toward its ends (the stock "Lock On" / skill-name plates), with an optional
    /// slant on each end and a thin bright top edge.
    /// </summary>
    private static void FadePlate(ImDrawListPtr dl, Vector2 min, Vector2 max, uint col, float fadeLeft, float fadeRight, float slant = 0f, bool topEdge = true)
    {
        var w = max.X - min.X;
        var lw = Math.Clamp(fadeLeft, 0f, 1f) * w;
        var rw = Math.Clamp(fadeRight, 0f, 1f) * w;
        var clear = Fade(col, 0f);
        var a = new Vector2(min.X + slant, min.Y);
        var b = new Vector2(min.X, max.Y);
        var la = new Vector2(min.X + lw + slant, min.Y);
        var lb = new Vector2(min.X + lw, max.Y);
        var ra = new Vector2(max.X - rw, min.Y);
        var rb = new Vector2(max.X - rw - slant, max.Y);
        var c = new Vector2(max.X, min.Y);
        var d = new Vector2(max.X - slant, max.Y);
        if (lw > 0) QuadGradient(dl, a, la, lb, b, clear, col, col, clear);
        QuadGradient(dl, la, ra, rb, lb, col, col, col, col);
        if (rw > 0) QuadGradient(dl, ra, c, d, rb, col, clear, clear, col);
        if (topEdge)
        {
            var edge = Tint(White, (byte)Math.Clamp(((col >> 24) & 0xFF) * 0.42f, 0, 255));
            QuadGradient(dl, a, la, la + new Vector2(0, 1f), a + new Vector2(0, 1f), Fade(edge, 0f), edge, edge, Fade(edge, 0f));
            QuadGradient(dl, la, ra, ra + new Vector2(0, 1f), la + new Vector2(0, 1f), edge, edge, edge, edge);
            QuadGradient(dl, ra, c, c + new Vector2(0, 1f), ra + new Vector2(0, 1f), edge, Fade(edge, 0f), Fade(edge, 0f), edge);
        }
    }

    private static void DrawDiamond(ImDrawListPtr dl, Vector2 center, float rx, float ry, uint fillCol, uint borderCol = 0, float thickness = 1.4f)
    {
        var top = new Vector2(center.X, center.Y - ry);
        var right = new Vector2(center.X + rx, center.Y);
        var bottom = new Vector2(center.X, center.Y + ry);
        var left = new Vector2(center.X - rx, center.Y);
        if ((fillCol & 0xFF000000u) != 0) dl.AddQuadFilled(top, right, bottom, left, fillCol);
        if ((borderCol & 0xFF000000u) != 0) dl.AddQuad(top, right, bottom, left, borderCol, thickness);
    }

    /// <summary>4-point star sparkle with a soft core (the atlases' flare stars).</summary>
    private static void DrawSparkle(ImDrawListPtr dl, Vector2 c, float r, uint col, float glowAlpha = 0.35f)
    {
        if (r <= 0.2f || (col & 0xFF000000u) == 0) return;
        dl.AddCircleFilled(c, r * 0.55f, Fade(col, glowAlpha * 0.6f), 12);
        dl.AddQuadFilled(c + new Vector2(0, -r), c + new Vector2(r * 0.16f, 0), c + new Vector2(0, r), c + new Vector2(-r * 0.16f, 0), col);
        dl.AddQuadFilled(c + new Vector2(-r, 0), c + new Vector2(0, -r * 0.16f), c + new Vector2(r, 0), c + new Vector2(0, r * 0.16f), col);
        dl.AddCircleFilled(c, r * 0.16f, Tint(White, (byte)((col >> 24) & 0xFF)), 8);
    }

    /// <summary>A rule with tapered ends and a centre diamond (objective underline style).</summary>
    private static void DrawOrnateRule(ImDrawListPtr dl, Vector2 a, Vector2 b, uint col, float thick, float s, bool centreDiamond = true)
    {
        if (NativeRule(dl, a, b, col, s, centreDiamond)) return;
        var mid = (a + b) * 0.5f;
        var len = b.X - a.X;
        var fadeW = Math.Min(len * 0.25f, 140f * s);
        dl.AddRectFilledMultiColor(new Vector2(a.X, a.Y - thick * 0.5f), new Vector2(a.X + fadeW, a.Y + thick * 0.5f), Fade(col, 0f), col, col, Fade(col, 0f));
        dl.AddRectFilled(new Vector2(a.X + fadeW, a.Y - thick * 0.5f), new Vector2(b.X - fadeW, b.Y + thick * 0.5f), col);
        dl.AddRectFilledMultiColor(new Vector2(b.X - fadeW, b.Y - thick * 0.5f), new Vector2(b.X, b.Y + thick * 0.5f), col, Fade(col, 0f), Fade(col, 0f), col);
        if (centreDiamond) DrawDiamond(dl, mid, 4f * s, 4f * s, col);
    }

    /// <summary>Chevron-tipped line (the boss HP bar frame and the name underline in the party screen).</summary>
    private static void DrawChevronRule(ImDrawListPtr dl, float x0, float x1, float y, uint col, float s)
    {
        var t = 1.2f * s;
        dl.AddRectFilled(new Vector2(x0 + 9f * s, y - t * 0.5f), new Vector2(x1 - 9f * s, y + t * 0.5f), col);
        dl.AddTriangleFilled(new Vector2(x0, y), new Vector2(x0 + 10f * s, y - 3.6f * s), new Vector2(x0 + 10f * s, y + 3.6f * s), col);
        dl.AddTriangleFilled(new Vector2(x1, y), new Vector2(x1 - 10f * s, y + 3.6f * s), new Vector2(x1 - 10f * s, y - 3.6f * s), col);
    }

    /// <summary>Scroll-curl corner flourish (the pause_party card frame corners).</summary>
    private static void DrawCornerFlourish(ImDrawListPtr dl, Vector2 corner, float sx, float sy, float size, uint col, float thick)
    {
        Vector2 P(float x, float y) => corner + new Vector2(x * sx, y * sy) * size;
        dl.AddLine(P(0.06f, 0.92f), P(0.06f, 0.06f), col, thick);
        dl.AddLine(P(0.06f, 0.06f), P(0.92f, 0.06f), col, thick);
        dl.AddBezierCubic(P(0.95f, 0.06f), P(0.62f, 0.06f), P(0.42f, 0.16f), P(0.46f, 0.30f), col, thick, 12);
        dl.AddBezierCubic(P(0.46f, 0.30f), P(0.49f, 0.40f), P(0.62f, 0.36f), P(0.58f, 0.27f), col, thick, 8);
        dl.AddBezierCubic(P(0.06f, 0.95f), P(0.06f, 0.62f), P(0.16f, 0.42f), P(0.30f, 0.46f), col, thick, 12);
        dl.AddBezierCubic(P(0.30f, 0.46f), P(0.40f, 0.49f), P(0.36f, 0.62f), P(0.27f, 0.58f), col, thick, 8);
    }

    private static void DrawOrnateFrame(ImDrawListPtr dl, Vector2 min, Vector2 max, uint line, uint flourish, float s, float inset = 6f, float size = 34f)
    {
        var i = inset * s;
        if ((line & 0xFF000000u) != 0) dl.AddRect(min, max, line, 2f * s, ImDrawFlags.None, 1.2f * s);
        var fs = Math.Min(size * s, Math.Min(max.X - min.X, max.Y - min.Y) * 0.3f);
        if (NativeFrame(dl, min + new Vector2(i * 0.5f), max - new Vector2(i * 0.5f), flourish, fs / 34f)) return;
        DrawCornerFlourish(dl, new Vector2(min.X + i, min.Y + i), 1f, 1f, fs, flourish, 1.1f * s);
        DrawCornerFlourish(dl, new Vector2(max.X - i, min.Y + i), -1f, 1f, fs, flourish, 1.1f * s);
        DrawCornerFlourish(dl, new Vector2(min.X + i, max.Y - i), 1f, -1f, fs, flourish, 1.1f * s);
        DrawCornerFlourish(dl, new Vector2(max.X - i, max.Y - i), -1f, -1f, fs, flourish, 1.1f * s);
    }

    /// <summary>Symmetric damask watermark (the selected party card's ornament), mirrored about x = centre.</summary>
    private static void DrawDamask(ImDrawListPtr dl, Vector2 centre, float w, float h, uint col, float thick)
    {
        if ((col & 0xFF000000u) == 0) return;
        var top = centre.Y - h * 0.5f;
        for (var side = -1; side <= 1; side += 2)
        {
            Vector2 P(float x, float y) => new(centre.X + side * x * w * 0.5f, top + y * h);
            dl.AddBezierCubic(P(0f, 0.14f), P(0.48f, -0.04f), P(0.80f, 0.34f), P(0.28f, 0.60f), col, thick, 20);
            dl.AddBezierCubic(P(0.28f, 0.60f), P(0.08f, 0.70f), P(0.14f, 0.88f), P(0f, 0.97f), col, thick, 16);
            dl.AddBezierCubic(P(0f, 0.30f), P(0.22f, 0.24f), P(0.38f, 0.40f), P(0.24f, 0.48f), col, thick, 14);
            dl.AddBezierCubic(P(0.10f, 0.10f), P(0.30f, -0.03f), P(0.58f, 0.04f), P(0.64f, 0.18f), col, thick, 14);
            dl.AddBezierCubic(P(0.40f, 0.54f), P(0.64f, 0.53f), P(0.82f, 0.70f), P(0.94f, 0.62f), col, thick, 14);
            dl.AddBezierCubic(P(0f, 0.70f), P(0.20f, 0.73f), P(0.32f, 0.85f), P(0.21f, 0.95f), col, thick, 14);
        }
        dl.AddLine(new Vector2(centre.X, top + h * 0.04f), new Vector2(centre.X, top + h * 0.98f), col, thick);
        DrawDiamond(dl, new Vector2(centre.X, top + h * 0.30f), w * 0.035f, h * 0.03f, col);
        DrawDiamond(dl, new Vector2(centre.X, top + h * 0.62f), w * 0.045f, h * 0.04f, col);
    }

    // ---- menu components ----

    private enum Frost { Normal, Selected, Gold, Dim }

    private readonly record struct RungStyle(
        uint T0, uint T1, uint B0, uint B1,
        uint Rim, uint MetalRim, uint InnerMetalRim,
        uint FrameTint, uint InnerBevel, uint Damask,
        uint InkTitle, uint InkBody, uint InkAccent, uint InkCaption,
        uint Glow, float GlowAlpha, uint GlowAlt, float GlowAltAlpha,
        uint Mote, uint Sheen, float SheenAlpha,
        uint TableTop, uint TableBot, uint TableRim, uint Bullet,
        uint PillL, uint PillR, uint PillRim, uint PillInnerRim, uint PillInk,
        uint RibbonText, uint RibbonRim, int RibbonLit,
        uint SelOuterRim, uint SelGoldRim, uint AuraCol);

    private static CardRung RungForSpell(string? name, bool evolved)
    {
        if (string.IsNullOrEmpty(name)) return evolved ? CardRung.Evolution : CardRung.Normal;
        if (name.Contains("Transcendent Blue", StringComparison.OrdinalIgnoreCase))
            return CardRung.Transcendent;
        if (name.Contains("Proto Bahamut", StringComparison.OrdinalIgnoreCase))
            return evolved ? CardRung.Transcendent : CardRung.Union;
        return evolved ? CardRung.Evolution : CardRung.Normal;
    }

    private static CardRung ResolveCardRung(UpgradeCard card)
    {
        if (card.Rung != CardRung.Normal) return card.Rung;
        if (string.Equals(card.Category, "Gold", StringComparison.OrdinalIgnoreCase)) return CardRung.Evolution;
        if (string.Equals(card.Category, "Union", StringComparison.OrdinalIgnoreCase))
            return card.IsEvolution ? CardRung.Transcendent : CardRung.Union;
        return RungForSpell(card.Title, card.IsEvolution);
    }

    private static RungStyle StyleFor(CardRung rung, bool selected) => rung switch
    {
        CardRung.Union => selected
            ? new RungStyle(
                T0: Tint(Violet95, 250), T1: Tint(Violet91, 250),
                B0: Tint(Violet78, 250), B1: Tint(Violet76, 250),
                Rim: Tint(Violet78, 240), MetalRim: Tint(Amber92, 235), InnerMetalRim: 0,
                FrameTint: Tint(Amber81, 245), InnerBevel: Tint(Violet70, 210), Damask: Tint(White, 90),
                InkTitle: Violet36, InkBody: Violet42b, InkAccent: Violet48, InkCaption: Violet55,
                Glow: Violet70, GlowAlpha: 0.62f, GlowAlt: 0, GlowAltAlpha: 0f,
                Mote: Amber92, Sheen: Cream99b, SheenAlpha: 0.22f,
                TableTop: Tint(Gray98, 215), TableBot: Tint(Violet93b, 222), TableRim: Tint(Violet61, 140), Bullet: Violet54,
                PillL: Tint(Violet91, 210), PillR: Tint(Cream95, 210), PillRim: Tint(Amber81, 230), PillInnerRim: 0, PillInk: Violet42,
                RibbonText: GoldBright, RibbonRim: GoldBright, RibbonLit: 3,
                SelOuterRim: Tint(Violet78, 200), SelGoldRim: Tint(Amber92, 170), AuraCol: Violet70)
            : new RungStyle(
                T0: Tint(Violet97, 246), T1: Tint(Violet95, 246),
                B0: Tint(Violet88, 248), B1: Tint(Violet84, 248),
                Rim: Tint(Violet70, 235), MetalRim: Tint(Amber74, 210), InnerMetalRim: 0,
                FrameTint: Tint(Amber68, 235), InnerBevel: Tint(Violet61, 170), Damask: Tint(Violet61, 34),
                InkTitle: Violet36, InkBody: Violet42b, InkAccent: Violet48, InkCaption: Violet55,
                Glow: Violet70, GlowAlpha: 0.42f, GlowAlt: 0, GlowAltAlpha: 0f,
                Mote: Amber92, Sheen: Cream99b, SheenAlpha: 0.16f,
                TableTop: Tint(Gray98, 215), TableBot: Tint(Violet93b, 222), TableRim: Tint(Violet61, 140), Bullet: Violet54,
                PillL: Tint(Violet91, 210), PillR: Tint(Cream95, 210), PillRim: Tint(Amber68, 200), PillInnerRim: 0, PillInk: Violet42,
                RibbonText: Cream98b, RibbonRim: Amber92, RibbonLit: 3,
                SelOuterRim: 0, SelGoldRim: 0, AuraCol: Violet70),

        CardRung.Transcendent => selected
            ? new RungStyle(
                T0: Tint(Slate98, 252), T1: Tint(Slate93, 252),
                B0: Tint(Blue79, 252), B1: Tint(Blue73, 252),
                Rim: Tint(White, 248), MetalRim: Tint(White, 250), InnerMetalRim: Tint(Amber93, 220),
                FrameTint: Tint(White, 245), InnerBevel: Tint(Amber81, 230), Damask: Tint(White, 96),
                InkTitle: Blue34, InkBody: Blue43, InkAccent: Blue51, InkCaption: Blue54,
                Glow: Blue79, GlowAlpha: 0.66f, GlowAlt: Violet76, GlowAltAlpha: 0.30f,
                Mote: Slate92, Sheen: Slate98, SheenAlpha: 0.30f,
                TableTop: Tint(Gray98, 218), TableBot: Tint(Slate94, 226), TableRim: Tint(Blue63, 150), Bullet: Blue51,
                PillL: Tint(Slate94, 215), PillR: Tint(Slate97, 215), PillRim: Tint(Blue89, 235), PillInnerRim: Tint(Amber81, 175), PillInk: Blue41,
                RibbonText: White, RibbonRim: Slate97, RibbonLit: 4,
                SelOuterRim: Tint(Blue89, 220), SelGoldRim: Tint(Amber93, 180), AuraCol: Blue79)
            : new RungStyle(
                T0: Tint(Gray98, 248), T1: Tint(Slate95, 248),
                B0: Tint(Slate87b, 250), B1: Tint(Blue79, 250),
                Rim: Tint(Slate97, 240), MetalRim: Tint(Slate97, 240), InnerMetalRim: Tint(Amber81, 200),
                FrameTint: Tint(White, 240), InnerBevel: Tint(Amber81, 190), Damask: Tint(Blue63, 30),
                InkTitle: Blue34, InkBody: Blue43, InkAccent: Blue51, InkCaption: Blue54,
                Glow: Blue79, GlowAlpha: 0.48f, GlowAlt: Violet76, GlowAltAlpha: 0.22f,
                Mote: Slate92, Sheen: Slate98, SheenAlpha: 0.24f,
                TableTop: Tint(Gray98, 218), TableBot: Tint(Slate94, 226), TableRim: Tint(Blue63, 150), Bullet: Blue51,
                PillL: Tint(Slate94, 215), PillR: Tint(Slate97, 215), PillRim: Tint(Blue79, 220), PillInnerRim: Tint(Amber81, 160), PillInk: Blue41,
                RibbonText: White, RibbonRim: Slate97, RibbonLit: 4,
                SelOuterRim: 0, SelGoldRim: 0, AuraCol: Blue79),

        CardRung.Evolution => new RungStyle(
            T0: Tint(Cream98b, 246), T1: Tint(Cream99b, 246),
            B0: Tint(Amber91b, 248), B1: Tint(Amber86, 248),
            Rim: Tint(Amber74, 240), MetalRim: 0, InnerMetalRim: 0,
            FrameTint: Tint(Amber74, 230), InnerBevel: 0, Damask: selected ? Tint(White, 90) : 0,
            InkTitle: InkGold, InkBody: InkSoft, InkAccent: InkGold, InkCaption: InkGold,
            Glow: GoldBright, GlowAlpha: selected ? 0.60f : 0.42f, GlowAlt: 0, GlowAltAlpha: 0f,
            Mote: GoldBright, Sheen: 0, SheenAlpha: 0f,
            TableTop: Tint(Cream98b, 185), TableBot: Tint(Cream93, 195), TableRim: Fade(InkGold, 0.55f), Bullet: InkGold,
            PillL: Tint(Amber91b, 175), PillR: Tint(Amber91b, 175), PillRim: Fade(InkGold, 0.45f), PillInnerRim: 0, PillInk: InkGold,
            RibbonText: GoldBright, RibbonRim: GoldBright, RibbonLit: 2,
            SelOuterRim: Fade(GoldBright, 0.7f), SelGoldRim: 0, AuraCol: 0),

        _ => selected
            ? new RungStyle(
                T0: Tint(Sky86, 246), T1: Tint(Slate92, 246),
                B0: Tint(Blue79, 248), B1: Tint(Blue73, 248),
                Rim: Tint(White, 240), MetalRim: 0, InnerMetalRim: 0,
                FrameTint: Tint(White, 235), InnerBevel: 0, Damask: Tint(White, 110),
                InkTitle: Ink, InkBody: InkSoft, InkAccent: InkCyan, InkCaption: InkSoft,
                Glow: CyanBright, GlowAlpha: 0.60f, GlowAlt: 0, GlowAltAlpha: 0f,
                Mote: CyanBright, Sheen: 0, SheenAlpha: 0f,
                TableTop: Tint(HudText, 175), TableBot: Tint(Slate95, 185), TableRim: Fade(InkFaint, 0.55f), Bullet: InkCyan,
                PillL: Tint(Slate93, 150), PillR: Tint(Slate93, 150), PillRim: Fade(InkCyan, 0.45f), PillInnerRim: 0, PillInk: InkCyan,
                RibbonText: HudText, RibbonRim: CyanBright, RibbonLit: 1,
                SelOuterRim: Tint(Sky87, 150), SelGoldRim: 0, AuraCol: 0)
            : new RungStyle(
                T0: Tint(White, 238), T1: Tint(Gray98, 236),
                B0: Tint(Slate94, 240), B1: Tint(Slate93, 240),
                Rim: Tint(Slate81, 220), MetalRim: 0, InnerMetalRim: 0,
                FrameTint: Tint(Blue66, 210), InnerBevel: 0, Damask: 0,
                InkTitle: Ink, InkBody: InkSoft, InkAccent: InkCyan, InkCaption: InkSoft,
                Glow: Cyan, GlowAlpha: 0.42f, GlowAlt: 0, GlowAltAlpha: 0f,
                Mote: CyanBright, Sheen: 0, SheenAlpha: 0f,
                TableTop: Tint(HudText, 175), TableBot: Tint(Slate95, 185), TableRim: Fade(InkFaint, 0.55f), Bullet: InkCyan,
                PillL: Tint(Slate93, 150), PillR: Tint(Slate93, 150), PillRim: Fade(InkCyan, 0.45f), PillInnerRim: 0, PillInk: InkCyan,
                RibbonText: HudText, RibbonRim: Slate81, RibbonLit: 0,
                SelOuterRim: 0, SelGoldRim: 0, AuraCol: 0),
    };

    /// <summary>Rung-aware frosted panel with optional aurora band, metal rim, and double/triple bevel frames.</summary>
    private static void FrostPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, CardRung rung, bool selected = false, float alpha = 1f, bool shadow = true)
    {
        if (rung is CardRung.Normal or CardRung.Evolution)
        {
            FrostPanel(dl, min, max, s, rung == CardRung.Evolution ? Frost.Gold : selected ? Frost.Selected : Frost.Normal, alpha, shadow);
            return;
        }
        var st = StyleFor(rung, selected);
        if (shadow)
            dl.AddRectFilled(min + new Vector2(0, 6f * s), max + new Vector2(0, 11f * s), Fade(Tint(Navy18, 88), alpha), 4f * s);
        dl.AddRectFilledMultiColor(min, max, Fade(st.T0, alpha), Fade(st.T1, alpha), Fade(st.B1, alpha), Fade(st.B0, alpha));
        dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.24f),
            Fade(Tint(White, 80), alpha), Fade(Tint(White, 80), alpha), Fade(Tint(White, 0), alpha), Fade(Tint(White, 0), alpha));
        if (rung == CardRung.Transcendent)
        {
            byte aurA = (byte)(selected ? 80 : 56);
            dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.30f),
                Fade(Tint(Violet78, aurA), alpha), Fade(Tint(Sky86, aurA), alpha),
                Fade(Tint(Sky86, 0), alpha), Fade(Tint(Violet78, 0), alpha));
        }
        dl.AddRect(min, max, Fade(st.Rim, alpha * 0.85f), 2f * s, ImDrawFlags.None, (selected ? 1.8f : 1.2f) * s);
        if ((st.MetalRim & 0xFF000000u) != 0)
            dl.AddRect(min - new Vector2(2f * s), max + new Vector2(2f * s), Fade(st.MetalRim, alpha), 3f * s, ImDrawFlags.None, 2f * s);
        if ((st.InnerMetalRim & 0xFF000000u) != 0)
            dl.AddRect(min + new Vector2(3f * s), max - new Vector2(3f * s), Fade(st.InnerMetalRim, alpha), 2f * s, ImDrawFlags.None, 1f * s);
        NativeFrame(dl, min + new Vector2(4f * s), max - new Vector2(4f * s), Fade(st.FrameTint, alpha), 0.62f * s);
        if ((st.InnerBevel & 0xFF000000u) != 0)
        {
            if (!NativeFrame2(dl, min + new Vector2(10f * s), max - new Vector2(10f * s), Fade(st.InnerBevel, alpha), 0.56f * s))
                dl.AddRect(min + new Vector2(10f * s), max - new Vector2(10f * s), Fade(st.InnerBevel, alpha * 0.75f), 2f * s, ImDrawFlags.None, 1f * s);
        }
    }

    private static void DrawFiligreeCorner(ImDrawListPtr dl, Vector2 c, float sx, float sy, float s, uint metal, uint inner, bool triple = false)
    {
        Vector2 P(float x, float y) => c + new Vector2(x * sx, y * sy) * s;
        if (triple)
        {
            dl.AddLine(P(-4f, 34f), P(-4f, -4f), Fade(metal, 0.70f), 1.1f * s);
            dl.AddLine(P(-4f, -4f), P(34f, -4f), Fade(metal, 0.70f), 1.1f * s);
        }
        dl.AddLine(P(0f, 30f), P(0f, 0f), metal, 1.6f * s);
        dl.AddLine(P(0f, 0f), P(30f, 0f), metal, 1.6f * s);
        dl.AddLine(P(4f, 24f), P(4f, 4f), inner, 1.0f * s);
        dl.AddLine(P(4f, 4f), P(24f, 4f), inner, 1.0f * s);
        DrawDiamond(dl, P(34f, 0f), 3.2f * s, 2.4f * s, metal);
        DrawDiamond(dl, P(0f, 34f), 2.4f * s, 3.2f * s, metal);
        DrawDiamond(dl, P(4f, 4f), 4f * s, 4f * s, inner, metal, 1f * s);
        dl.AddBezierCubic(P(8f, 8f), P(18f, 8f), P(20f, 16f), P(13f, 17f), metal, 1f * s, 10);
    }

    private static void DrawFiligreeCorners(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, CardRung rung, bool selected)
    {
        bool trans = rung == CardRung.Transcendent;
        uint metal = trans
            ? (selected ? Tint(White, 245) : Tint(Slate97, 235))
            : (selected ? Tint(Amber92, 240) : Tint(Amber74, 225));
        uint inner = trans
            ? (selected ? Tint(Amber93, 235) : Tint(Amber81, 215))
            : (selected ? Tint(Violet70, 225) : Tint(Violet61, 205));
        var a = p - new Vector2(2f * s);
        var b = q + new Vector2(2f * s);
        DrawFiligreeCorner(dl, new Vector2(a.X, a.Y), 1f, 1f, s, metal, inner, trans);
        DrawFiligreeCorner(dl, new Vector2(b.X, a.Y), -1f, 1f, s, metal, inner, trans);
        DrawFiligreeCorner(dl, new Vector2(a.X, b.Y), 1f, -1f, s, metal, inner, trans);
        DrawFiligreeCorner(dl, new Vector2(b.X, b.Y), -1f, -1f, s, metal, inner, trans);
    }

    private static void DrawUnionWingRays(ImDrawListPtr dl, Vector2 ic, float s, float alpha = 1f)
    {
        uint baseCol = Fade(Amber81, 0.55f * alpha);
        uint tipCol = Fade(Amber81, 0f);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int k = 0; k < 3; k++)
            {
                float deg = -90f + side * (38f + 16f * k);
                float rad = deg * (MathF.PI / 180f);
                var dir = new Vector2(MathF.Cos(rad), MathF.Sin(rad));
                var perp = new Vector2(-dir.Y, dir.X);
                float len = (78f - 12f * k) * s;
                var b0 = ic + dir * (26f * s) + perp * (6f * s);
                var b1 = ic + dir * (26f * s) - perp * (6f * s);
                var tip = ic + dir * len;
                TriangleGradient(dl, b0, b1, tip, baseCol, baseCol, tipCol);
            }
        }
    }

    private void DrawTranscendentAstralRays(ImDrawListPtr dl, Vector2 ic, float s, bool selected, float alpha = 1f)
    {
        float speed = selected ? 0.24f : 0.12f;
        float baseAngle = _animTime * speed;
        uint c0 = Fade(Blue84, (selected ? 0.44f : 0.35f) * alpha);
        uint c1 = Fade(Blue84, 0f);
        for (int i = 0; i < 8; i++)
        {
            float a = baseAngle + i * (MathF.Tau / 8f);
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var perp = new Vector2(-dir.Y, dir.X);
            float len = ((i & 1) == 0 ? 70f : 46f) * s;
            var b0 = ic + dir * (20f * s) + perp * (5f * s);
            var b1 = ic + dir * (20f * s) - perp * (5f * s);
            TriangleGradient(dl, b0, b1, ic + dir * len, c0, c0, c1);
        }
    }

    private void DrawFoilSheen(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, CardRung rung, bool selected, float alpha = 1f)
    {
        var st = StyleFor(rung, selected);
        if (st.SheenAlpha <= 0f) return;
        float period = rung == CardRung.Transcendent
            ? (selected ? 1.8f : 3.2f)
            : (selected ? 2.6f : 4.5f);
        float u = (_animTime % period) / period;
        dl.PushClipRect(p, q, true);
        try
        {
            if (u < 0.45f)
            {
                float t = u / 0.45f;
                float ease = t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2f) * 0.5f;
                float w = q.X - p.X;
                float h = q.Y - p.Y;
                float bandW = w * 0.22f;
                float slant = h * 0.35f;
                float x = (p.X - 0.6f * w) + (1.8f * w) * ease;
                uint clear = Fade(st.Sheen, 0f);
                uint peak = Fade(st.Sheen, st.SheenAlpha * alpha);
                QuadGradient(dl,
                    new Vector2(x, p.Y), new Vector2(x + bandW * 0.5f, p.Y),
                    new Vector2(x + bandW * 0.5f - slant, q.Y), new Vector2(x - slant, q.Y),
                    clear, peak, peak, clear);
                QuadGradient(dl,
                    new Vector2(x + bandW * 0.5f, p.Y), new Vector2(x + bandW, p.Y),
                    new Vector2(x + bandW - slant, q.Y), new Vector2(x + bandW * 0.5f - slant, q.Y),
                    peak, clear, clear, peak);
            }
            if (rung == CardRung.Transcendent && selected)
            {
                float ph = 0.5f + 0.5f * MathF.Sin(_animTime * 2.8f);
                uint edgeL = Fade(Lerp(Violet78, Sky88, ph), alpha);
                uint edgeR = Fade(Lerp(Sky88, Slate98, ph), alpha);
                dl.AddRectFilledMultiColor(p, new Vector2(q.X, p.Y + 2f * s), edgeL, edgeR, edgeR, edgeL);
            }
        }
        finally { dl.PopClipRect(); }
    }

    private void DrawUnionOrbitMotes(ImDrawListPtr dl, Vector2 ic, float s, CardRung rung, bool frontPass, float alpha = 1f)
    {
        bool trans = rung == CardRung.Transcendent;
        int n = trans ? 4 : 2;
        float period = trans ? 5f : 6f;
        const float tilt = -12f * (MathF.PI / 180f);
        float ct = MathF.Cos(tilt), st = MathF.Sin(tilt);
        var kit = _ui;
        bool hasBlueStar = trans && kit is not null && kit.Ready("cmn_win_effect02_add");

        for (int i = 0; i < n; i++)
        {
            float a = _animTime * (MathF.Tau / period) + i * (MathF.Tau / n);
            float sa = MathF.Sin(a);
            if ((sa > 0f) != frontPass) continue;
            float ox = MathF.Cos(a) * 74f * s;
            float oy = sa * 20f * s - 6f * s;
            var pos = ic + new Vector2(ox * ct - oy * st, ox * st + oy * ct);
            float sc = 0.7f + 0.3f * sa;
            float al = (0.55f + 0.45f * sa) * alpha;
            bool isGoldMote = !trans || i == n - 1;
            if (!isGoldMote && hasBlueStar)
            {
                kit!.Center(dl, "cmn_win_effect02_add", pos, 0.30f * sc * s, Fade(White, al));
            }
            else
            {
                uint col = isGoldMote ? Amber92 : Slate92;
                DrawSparkle(dl, pos, (isGoldMote ? 7.5f : 8.5f) * sc * s, Fade(col, al), 0.55f);
            }
        }
    }

    private void DrawUnionCrestBack(ImDrawListPtr dl, Vector2 ic, float s, CardRung rung, bool selected, float laurelScale = 0.36f, float alpha = 1f)
    {
        var st = StyleFor(rung, selected);
        DrawUnionOrbitMotes(dl, ic, s, rung, frontPass: false, alpha);
        if (rung == CardRung.Union)
            DrawUnionWingRays(dl, ic, s, alpha);
        else
            DrawTranscendentAstralRays(dl, ic, s, selected, alpha);

        var kit = _ui;
        if (kit is not null && kit.Ready("shop_gene_circle01_add"))
        {
            if (rung == CardRung.Transcendent)
            {
                float ringS = (0.42f + 0.02f * MathF.Sin(_animTime * (selected ? 4.4f : 2.2f))) * (laurelScale / 0.36f) * s;
                kit.Center(dl, "shop_gene_circle01_add", ic, ringS, Fade(Blue79, (selected ? 0.62f : 0.45f) * alpha));
            }
            else if (selected)
            {
                float ringS = 0.40f * (laurelScale / 0.36f) * s;
                kit.Center(dl, "shop_gene_circle01_add", ic, ringS, Fade(Violet76, 0.40f * alpha));
            }
        }

        string laurel = rung == CardRung.Transcendent ? "rslt_cmn_icon_sss01_bg01" : "rslt_cmn_icon_ss01_bg01";
        if (kit is not null && kit.Ready(laurel))
        {
            kit.Center(dl, laurel, ic, laurelScale * s, Fade(White, alpha));
        }
        else
        {
            dl.AddCircle(ic, 58f * s * (laurelScale / 0.36f), Fade(st.MetalRim, 0.65f * alpha), 44, 1.5f * s);
            DrawDiamond(dl, ic, 66f * s * (laurelScale / 0.36f), 66f * s * (laurelScale / 0.36f), 0, Fade(st.Rim, 0.55f * alpha), 1.3f * s);
        }

        if ((st.GlowAlt & 0xFF000000u) != 0 && st.GlowAltAlpha > 0f)
            Glow(dl, ic, 98f * s * (laurelScale / 0.36f), Fade(st.GlowAlt, st.GlowAltAlpha * alpha), 28);
        Glow(dl, ic, 76f * s * (laurelScale / 0.36f), Fade(st.Glow, st.GlowAlpha * alpha), 28);
    }

    private void DrawUnionCrown(ImDrawListPtr dl, Vector2 ribbonCentre, float ribbonH, float s, CardRung rung, bool selected, float alpha = 1f)
    {
        float topY = ribbonCentre.Y - ribbonH * 0.5f - 4f * s;
        if (rung == CardRung.Union)
        {
            uint metal = Fade(selected ? GoldBright : Amber92, alpha);
            DrawDiamond(dl, new Vector2(ribbonCentre.X, topY), 5f * s, 6f * s, metal, Fade(Violet48, alpha), 1f * s);
            dl.AddCircleFilled(new Vector2(ribbonCentre.X - 11f * s, topY + 2f * s), 2.5f * s, metal, 8);
            dl.AddCircleFilled(new Vector2(ribbonCentre.X + 11f * s, topY + 2f * s), 2.5f * s, metal, 8);
        }
        else if (rung == CardRung.Transcendent)
        {
            var crownC = new Vector2(ribbonCentre.X, topY - 1f * s);
            if (_ui is { } kit && kit.Ready("cmn_win_effect02_add"))
                kit.Center(dl, "cmn_win_effect02_add", crownC, 0.70f * s, Fade(White, alpha * (selected ? 0.95f : 0.78f)));
            uint plat = Fade(Gray98, alpha);
            uint goldRim = Fade(selected ? GoldBright : Amber81, alpha);
            DrawDiamond(dl, crownC + new Vector2(-12f * s, 2f * s), 4f * s, 5f * s, plat, goldRim, 1f * s);
            DrawDiamond(dl, crownC + new Vector2(12f * s, 2f * s), 4f * s, 5f * s, plat, goldRim, 1f * s);
            DrawDiamond(dl, crownC, 7f * s, 9f * s, plat, goldRim, 1.3f * s);
        }
    }

    /// <summary>Frosted card body (party/sigil cards): pale gradient, hairline rim, optional damask watermark.</summary>
    private static void FrostPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, Frost style, float alpha = 1f, bool shadow = true)
    {
        if (shadow)
            dl.AddRectFilled(min + new Vector2(0, 5f * s), max + new Vector2(0, 9f * s), Fade(Tint(Navy18, 70), alpha), 4f * s);
        var (t0, t1, b0, b1, rim) = style switch
        {
            Frost.Selected => (Tint(Sky86, 246), Tint(Slate92, 246), Tint(Blue79, 248), Tint(Blue73, 248), Tint(White, 240)),
            Frost.Gold => (Tint(Cream98b, 246), Tint(Cream99b, 246), Tint(Amber91b, 248), Tint(Amber86, 248), Tint(Amber74, 240)),
            Frost.Dim => (Tint(Slate94, 214), Tint(Slate95, 214), Tint(Slate87, 220), Tint(Slate87, 220), Tint(Slate81, 200)),
            _ => (Tint(White, 238), Tint(Gray98, 236), Tint(Slate94, 240), Tint(Slate93, 240), Tint(Slate81, 220)),
        };
        dl.AddRectFilledMultiColor(min, max, Fade(t0, alpha), Fade(t1, alpha), Fade(b1, alpha), Fade(b0, alpha));
        dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.22f),
            Fade(Tint(White, 70), alpha), Fade(Tint(White, 70), alpha), Fade(Tint(White, 0), alpha), Fade(Tint(White, 0), alpha));
        dl.AddRect(min, max, Fade(rim, alpha * 0.75f), 2f * s, ImDrawFlags.None, (style == Frost.Selected ? 1.8f : 1.1f) * s);
        // The game's pause-card frame: scroll corners joined by hairlines, inset from the rim.
        var frameTint = style switch
        {
            Frost.Selected => Tint(White, 235),
            Frost.Gold => Tint(Amber74, 230),
            Frost.Dim => Tint(Slate75, 170),
            _ => Tint(Blue66, 210),
        };
        NativeFrame(dl, min + new Vector2(4f * s), max - new Vector2(4f * s), Fade(frameTint, alpha), 0.62f * s);
    }

    /// <summary>Luminous cyan selection bar with white rim and end sparkles (the focused list row).</summary>
    /// <remarks>The game's bar is bright cyan under dark ink; ours carries white words, so a cobalt core sits over it. White on
    /// the bare bar measured 1.3:1 to 1.9:1.</remarks>
    private void SelectionBar(ImDrawListPtr dl, Vector2 p, Vector2 q, float s)
    {
        var inset = new Vector2(3f * s, (q.Y - p.Y) / 12f);
        SelectionLight(dl, p + inset, q - inset, s);
        uint a = Tint(Blue34, 188), b = Tint(Blue43, 175);
        dl.AddRectFilledMultiColor(p + new Vector2(3f * s), q - new Vector2(3f * s), a, b, b, a);
    }

    private void SelectionLight(ImDrawListPtr dl, Vector2 min, Vector2 max, float s)
    {
        if (NativeSelectionBar(dl, min, max, s)) return;
        dl.AddRect(min - new Vector2(2f * s), max + new Vector2(2f * s), Tint(Sky82, 70), 4f * s, ImDrawFlags.None, 4f * s);
        dl.AddRectFilledMultiColor(min, max, Tint(Blue73, 245), Tint(Sky87, 245), Tint(Sky82, 245), Tint(Sky68, 245));
        dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.45f), Tint(White, 70), Tint(White, 70), Tint(White, 0), Tint(White, 0));
        dl.AddRect(min, max, Tint(White, 235), 2f * s, ImDrawFlags.None, 1.4f * s);
        var tw = Breath;
        DrawSparkle(dl, new Vector2(min.X + 3f * s, min.Y + 4f * s), (6f + 3f * tw) * s, Tint(White, 235));
        DrawSparkle(dl, new Vector2(max.X - 5f * s, max.Y - 5f * s), (5f + 3f * (1f - tw)) * s, Tint(White, 220));
    }

    /// <summary>Frosted list row (unfocused).</summary>
    private static void FrostRow(ImDrawListPtr dl, Vector2 min, Vector2 max, float alpha = 1f)
    {
        if (NativeFrostRow(dl, min, max, alpha))
        {
            dl.AddLine(new Vector2(min.X, max.Y - 0.5f), new Vector2(max.X, max.Y - 0.5f), Fade(Tint(Slate81, 110), alpha), 1f);
            return;
        }
        dl.AddRectFilledMultiColor(min, max, Fade(Tint(White, 196), alpha), Fade(Tint(Gray98, 172), alpha), Fade(Tint(Slate97, 172), alpha), Fade(Tint(Slate98, 196), alpha));
        dl.AddLine(new Vector2(min.X, max.Y - 0.5f), new Vector2(max.X, max.Y - 0.5f), Fade(Tint(Slate81, 160), alpha), 1f);
        dl.AddLine(new Vector2(min.X, min.Y + 0.5f), new Vector2(max.X, min.Y + 0.5f), Fade(Tint(White, 180), alpha), 1f);
    }

    /// <summary>Dark metallic ribbon plate with scroll ends (the "SKYFARER 1" plate above a party card).</summary>
    private void RibbonPlate(ImDrawListPtr dl, Vector2 centre, float w, float h, string text, float s, uint textCol, uint rim, int lit = 0, float alpha = 1f, bool hovered = false)
    {
        var hw = w * 0.5f;
        var hh = h * 0.5f;
        var tip = h * 0.45f;
        var l = centre.X - hw;
        var r = centre.X + hw;
        var (top, bot) = lit switch
        {
            1 => (Tint(Blue54, 240), Tint(Blue37, 245)),
            2 => (Tint(Amber55, 242), Tint(Amber42, 246)),
            3 => (Tint(Violet48, 242), Tint(Violet27, 246)),
            4 => (Tint(Blue57, 244), Tint(Blue34, 248)),
            _ => (Tint(Slate46, 238), Tint(Navy26, 245)),
        };
        top = Fade(top, alpha); bot = Fade(bot, alpha); rim = Fade(rim, alpha);
        if (NativeRibbon(dl, centre, w, h, lit, alpha, _animTime, hovered))
        {
            if (lit is 3 or 4)
            {
                for (var side = -1; side <= 1; side += 2)
                {
                    var ex = side < 0 ? l : r;
                    Vector2 W(float x, float y) => new(ex + side * x * h, centre.Y + y * h);
                    dl.AddBezierCubic(W(0.05f, 0f), W(0.45f, -0.05f), W(0.55f, -0.55f), W(0.30f, -0.52f), rim, 1.3f * s, 10);
                    dl.AddBezierCubic(W(0.05f, 0f), W(0.45f, 0.05f), W(0.55f, 0.55f), W(0.30f, 0.52f), rim, 1.3f * s, 10);
                    dl.AddCircleFilled(W(0.78f, 0f), 2.0f * s, rim, 8);
                }
                if (hovered && lit == 3)
                {
                    DrawSparkle(dl, new Vector2(l, centre.Y), 7f * s, Fade(GoldBright, alpha), 0.5f);
                    DrawSparkle(dl, new Vector2(r, centre.Y), 7f * s, Fade(GoldBright, alpha), 0.5f);
                }
            }
            var nsz = Math.Min(Font.Caption * s, h * 0.6f);
            var ntw = MeasureSpaced(_small, nsz, text, 1.8f * s);
            TextSpaced(dl, _small, nsz, new Vector2(centre.X - ntw * 0.5f, centre.Y - nsz * 0.56f), Fade(lit == 2 ? Cream99b : textCol, alpha), text, 1.8f * s, Fade(Tint(Black, 150), alpha));
            return;
        }
        dl.AddRectFilledMultiColor(new Vector2(l + tip, centre.Y - hh), new Vector2(r - tip, centre.Y + hh), top, top, bot, bot);
        dl.AddTriangleFilled(new Vector2(l, centre.Y), new Vector2(l + tip, centre.Y - hh), new Vector2(l + tip, centre.Y + hh), Lerp(top, bot, 0.5f));
        dl.AddTriangleFilled(new Vector2(r, centre.Y), new Vector2(r - tip, centre.Y + hh), new Vector2(r - tip, centre.Y - hh), Lerp(top, bot, 0.5f));
        dl.AddLine(new Vector2(l + tip, centre.Y - hh + 1.5f * s), new Vector2(r - tip, centre.Y - hh + 1.5f * s), Fade(Tint(White, 46), alpha), 1f);
        Span<Vector2> pts = stackalloc Vector2[6];
        pts[0] = new Vector2(l, centre.Y); pts[1] = new Vector2(l + tip, centre.Y - hh); pts[2] = new Vector2(r - tip, centre.Y - hh);
        pts[3] = new Vector2(r, centre.Y); pts[4] = new Vector2(r - tip, centre.Y + hh); pts[5] = new Vector2(l + tip, centre.Y + hh);
        dl.AddPolyline(ref pts[0], 6, rim, ImDrawFlags.Closed, 1.2f * s);
        for (var side = -1; side <= 1; side += 2)
        {
            var ex = side < 0 ? l : r;
            Vector2 W(float x, float y) => new(ex + side * x * h, centre.Y + y * h);
            dl.AddBezierCubic(W(0.05f, 0f), W(0.45f, -0.05f), W(0.55f, -0.55f), W(0.30f, -0.52f), rim, 1.2f * s, 10);
            dl.AddBezierCubic(W(0.05f, 0f), W(0.45f, 0.05f), W(0.55f, 0.55f), W(0.30f, 0.52f), rim, 1.2f * s, 10);
            dl.AddCircleFilled(W(0.78f, 0f), 1.8f * s, rim, 8);
        }
        var fsz = Math.Min(Font.Caption * s, h * 0.6f);
        var tw = MeasureSpaced(_small, fsz, text, 1.8f * s);
        TextSpaced(dl, _small, fsz, new Vector2(centre.X - tw * 0.5f, centre.Y - fsz * 0.56f), Fade(textCol, alpha), text, 1.8f * s, Fade(Tint(Black, 120), alpha));
    }

    /// <summary>Dark slanted section header tab with a hairline running to <paramref name="lineEndX"/>.</summary>
    private float SectionTab(ImDrawListPtr dl, Vector2 pos, string text, float lineEndX, float s, string right = "")
    {
        var fsz = Font.Body * s;
        var tw = Measure(_body, fsz, text).X;
        var h = 28f * s;
        var w = tw + 36f * s;
        var slant = 12f * s;
        if (!NativeSectionTab(dl, pos, pos + new Vector2(w + slant + 46f * s, h), Tint(Slate36, 245)))
        {
            dl.AddQuadFilled(pos + new Vector2(slant, 0), pos + new Vector2(w, 0), pos + new Vector2(w + slant, h), pos + new Vector2(0, h), Tint(Slate36, 240));
            dl.AddLine(pos + new Vector2(slant, 1f), pos + new Vector2(w, 1f), Tint(White, 50), 1f);
        }
        dl.AddLine(new Vector2(pos.X + w + slant, pos.Y + h - 0.5f), new Vector2(lineEndX, pos.Y + h - 0.5f), Tint(Slate36, 200), 1.2f * s);
        Text(dl, _body, fsz, pos + new Vector2(18f * s, (h - fsz) * 0.5f - 1f * s), HudText, text);
        if (!string.IsNullOrEmpty(right))
            AlignRight(dl, _small, Font.Label * s, new Vector2(lineEndX - 4f * s, pos.Y + (h - 15f * s) * 0.5f - 2f * s), Ink, right);
        return pos.Y + h + 8f * s;
    }

    /// <summary>Hexagon tag (the LEGENDARY / CHAOS++ pill). Returns its width.</summary>
    private float HexTag(ImDrawListPtr dl, Vector2 pos, string text, float s, uint left, uint right, uint rim, uint textCol, float fsz = Font.Caption, bool exactColors = false)
    {
        var size = fsz * s;
        var tw = MeasureSpaced(_small, size, text, 1.4f * s);
        var h = size + 10f * s;
        var tip = h * 0.42f;
        var w = tw + tip * 2f + 16f * s;
        var y = pos.Y + h * 0.5f;
        // Native plates quantize the palette. Use the same drawn silhouette for exact tier colors.
        if (!exactColors && NativeHexPlate(dl, pos - new Vector2(0, 2f * s), pos + new Vector2(w, h + 2f * s), left, right))
        {
            TextSpaced(dl, _small, size, pos + new Vector2(tip + 8f * s, (h - size) * 0.5f - 1f * s), textCol, text, 1.4f * s, Tint(Black, 120));
            return w;
        }
        dl.AddRectFilledMultiColor(pos + new Vector2(tip, 0), pos + new Vector2(w - tip, h), left, right, right, left);
        dl.AddTriangleFilled(new Vector2(pos.X, y), pos + new Vector2(tip, 0), pos + new Vector2(tip, h), left);
        dl.AddTriangleFilled(new Vector2(pos.X + w, y), pos + new Vector2(w - tip, h), pos + new Vector2(w - tip, 0), right);
        Span<Vector2> pts = stackalloc Vector2[6];
        pts[0] = new Vector2(pos.X, y); pts[1] = pos + new Vector2(tip, 0); pts[2] = pos + new Vector2(w - tip, 0);
        pts[3] = new Vector2(pos.X + w, y); pts[4] = pos + new Vector2(w - tip, h); pts[5] = pos + new Vector2(tip, h);
        dl.AddPolyline(ref pts[0], 6, rim, ImDrawFlags.Closed, 1.2f * s);
        TextSpaced(dl, _small, size, pos + new Vector2(tip + 8f * s, (h - size) * 0.5f - 1f * s), textCol, text, 1.4f * s, Tint(Black, 90));
        return w;
    }

    private float MeasureHexTag(string text, float s, float fsz = Font.Caption)
    {
        var size = fsz * s;
        var h = size + 10f * s;
        return MeasureSpaced(_small, size, text, 1.4f * s) + h * 0.84f + 16f * s;
    }

    /// <summary>Row of rank diamonds: owned ranks filled, <paramref name="highlight"/> (0-based) glowing as the next rank.</summary>
    private static float RankPips(ImDrawListPtr dl, Vector2 centre, int max, int filled, int highlight, float r, float s,
        uint fill, uint empty, uint glow, bool centered = true)
    {
        if (max <= 0) return 0f;
        var step = r * 2.6f;
        var width = (max - 1) * step;
        var x0 = centered ? centre.X - width * 0.5f : centre.X + r;
        for (int i = 0; i < max; i++)
        {
            var c = new Vector2(x0 + i * step, centre.Y);
            if (i == highlight)
            {
                Glow(dl, c, r * 3.2f, Fade(glow, 0.55f), 16);
                DrawDiamond(dl, c, r * 1.15f, r * 1.15f, glow, Tint(White, 230), 1.1f * s);
            }
            else if (i < filled) DrawDiamond(dl, c, r, r, fill);
            else DrawDiamond(dl, c, r, r, 0, empty, 1f * s);
        }
        return width + r * 2f;
    }

    /// <summary>White keycap. Tokens "&lt;", "&gt;", "^", "v" draw arrows, "Mouse" draws a mouse with the left button lit.</summary>
    private float Keycap(ImDrawListPtr dl, Vector2 centreLeft, string key, float s, float alpha = 1f)
    {
        var h = 24f * s;
        var fsz = Font.Caption * s;
        var glyph = key is "<" or ">" or "^" or "v" or "Mouse";
        var tw = glyph ? 0f : Measure(_small, fsz, key).X;
        var w = glyph || key.Length == 1 ? h : tw + 16f * s;
        var min = new Vector2(centreLeft.X, centreLeft.Y - h * 0.5f);
        var max = min + new Vector2(w, h);
        if (!NativeKeycap(dl, min, max, s, alpha))
        {
            dl.AddRectFilled(min + new Vector2(0, 1.5f * s), max + new Vector2(0, 1.5f * s), Fade(Tint(Navy18, 120), alpha), 5f * s);
            dl.AddRectFilledMultiColor(min, max, Fade(White, alpha), Fade(White, alpha), Fade(Slate90, alpha), Fade(Slate90, alpha));
            dl.AddRect(min, max, Fade(Tint(Slate60, 230), alpha), 5f * s, ImDrawFlags.None, 1f * s);
        }
        var c = (min + max) * 0.5f;
        var ink = Fade(Blue32, alpha);
        var a = 5.5f * s;
        switch (key)
        {
            case "<": dl.AddTriangleFilled(c + new Vector2(-a, 0), c + new Vector2(a * 0.6f, -a), c + new Vector2(a * 0.6f, a), ink); break;
            case ">": dl.AddTriangleFilled(c + new Vector2(a, 0), c + new Vector2(-a * 0.6f, a), c + new Vector2(-a * 0.6f, -a), ink); break;
            case "^": dl.AddTriangleFilled(c + new Vector2(0, -a), c + new Vector2(a, a * 0.6f), c + new Vector2(-a, a * 0.6f), ink); break;
            case "v": dl.AddTriangleFilled(c + new Vector2(0, a), c + new Vector2(-a, -a * 0.6f), c + new Vector2(a, -a * 0.6f), ink); break;
            case "Mouse":
                var body0 = c + new Vector2(-5f * s, -7.5f * s);
                var body1 = c + new Vector2(5f * s, 7.5f * s);
                dl.AddRect(body0, body1, ink, 5f * s, ImDrawFlags.None, 1.4f * s);
                dl.AddRectFilled(body0, new Vector2(c.X, c.Y - 1f * s), Fade(Blue63, alpha), 5f * s, ImDrawFlags.RoundCornersTopLeft);
                dl.AddLine(new Vector2(c.X, body0.Y), new Vector2(c.X, c.Y - 1f * s), ink, 1.2f * s);
                break;
            default:
                Text(dl, _small, fsz, new Vector2(c.X - tw * 0.5f, c.Y - fsz * 0.55f), ink, key);
                break;
        }
        return w;
    }

    private float MeasureKeycap(string key, float s)
    {
        var h = 24f * s;
        if (key is "<" or ">" or "^" or "v" or "Mouse" || key.Length == 1) return h;
        return Measure(_small, Font.Caption * s, key).X + 16f * s;
    }

    /// <summary>Gamepad face/shoulder button glyph (A green, B red, X blue, Y yellow; LB/RB pills).</summary>
    private float PadGlyph(ImDrawListPtr dl, Vector2 centreLeft, string btn, float s, float alpha = 1f)
    {
        var h = 22f * s;
        var native = NativePadGlyph(dl, centreLeft, btn, 26f * s, alpha);
        if (native > 0) return native;
        var fsz = Font.Caption * s;
        var tw = Measure(_small, fsz, btn).X;
        var w = Math.Max(h, tw + 12f * s);
        var min = new Vector2(centreLeft.X, centreLeft.Y - h * 0.5f);
        var max = min + new Vector2(w, h);
        var bg = btn switch
        {
            "A" => Green60,
            "B" => Red54,
            "X" => Blue57,
            "Y" => Amber74,
            _ => Slate36,
        };
        var radius = btn.Length == 1 ? h * 0.5f : 6f * s;
        dl.AddRectFilled(min, max, Fade(bg, alpha), radius);
        dl.AddRect(min, max, Fade(Tint(White, 195), alpha), radius, ImDrawFlags.None, 1f * s);
        var c = (min + max) * 0.5f;
        Text(dl, _small, fsz, new Vector2(c.X - tw * 0.5f, c.Y - fsz * 0.54f), Fade(White, alpha), btn);
        return w;
    }

    private float MeasurePadGlyph(string btn, float s) =>
        MeasureNativePadGlyph(btn, 26f * s) is var n && n > 0 ? n : Math.Max(22f * s, Measure(_small, Font.Caption * s, btn).X + 12f * s);

    /// <summary>One legend entry: keycaps, then optional pad glyphs (tokens in parentheses), then the label.</summary>
    private readonly record struct Prompt(string[] Keys, string Label, bool Enabled = true);

    /// <summary>Plain results by default; limits, timers and formulas on request. One switch for every screen that has them.</summary>
    private bool _details;
    private bool _detailsHovered;
    private Vector4 _detailsRect;
    private Prompt DetailsPrompt => new(["V", "(R3)"], _details ? "Hide details" : "Details");

    private void ToggleDetails()
    {
        _details = !_details;
        PlaySfx(SfxTab);
    }

    /// <summary>The same switch for the mouse. Returns its rectangle.</summary>
    private Vector4 DetailsChip(ImDrawListPtr dl, Vector2 topRight, float s, bool hovered)
    {
        string label = _details ? "Hide details" : "Details";
        float fs = Font.Label * s, w = Measure(_body, fs, label).X + 28 * s;
        var p = topRight - new Vector2(w, 0);
        var q = topRight + new Vector2(0, 28 * s);
        dl.AddRectFilled(p, q, _details ? Blue43 : hovered ? Slate92 : Tint(White, 200), 2 * s);
        dl.AddRect(p, q, hovered ? InkCyan : Fade(InkSoft, 0.55f), 2 * s, ImDrawFlags.None, 1.2f * s);
        Text(dl, _body, fs, p + new Vector2(14 * s, 14 * s - fs * 0.56f), _details ? HudText : Ink, label);
        return new(p.X, p.Y, q.X, q.Y);
    }

    private float MeasurePrompt(Prompt p, float s)
    {
        var w = 0f;
        foreach (var k in p.Keys)
            w += (k.StartsWith('(') ? MeasurePadGlyph(k.Trim('(', ')'), s) : MeasureKeycap(k, s)) + 4f * s;
        return w + 4f * s + Measure(_body, Font.Body * s, p.Label).X;
    }

    private float DrawPrompt(ImDrawListPtr dl, Vector2 centreLeft, Prompt p, float s, uint labelCol)
    {
        var x = centreLeft.X;
        var alpha = p.Enabled ? 1f : 0.45f;
        foreach (var k in p.Keys)
            x += (k.StartsWith('(') ? PadGlyph(dl, new Vector2(x, centreLeft.Y), k.Trim('(', ')'), s, alpha) : Keycap(dl, new Vector2(x, centreLeft.Y), k, s, alpha)) + 4f * s;
        x += 4f * s;
        Text(dl, _body, Font.Body * s, new Vector2(x, centreLeft.Y - 17f * s * 0.56f), Fade(labelCol, alpha), p.Label);
        return x + Measure(_body, Font.Body * s, p.Label).X - centreLeft.X;
    }

    /// <summary>The bottom legend strip of every Relink menu: a dark band fading in from the left, prompts right-aligned.</summary>
    private void LegendBar(ImDrawListPtr dl, Vector2 size, float s, IReadOnlyList<Prompt> prompts, float alpha = 1f)
    {
        var h = 46f * s;
        var y0 = size.Y - h;
        var band = Fade(Tint(Navy18, 220), alpha);
        var ramp0 = size.X * 0.08f;
        var ramp1 = size.X * 0.55f;
        dl.AddRectFilledMultiColor(new Vector2(ramp0, y0), new Vector2(ramp1, size.Y), Fade(band, 0f), band, band, Fade(band, 0f));
        dl.AddRectFilled(new Vector2(ramp1, y0), size, band);
        var edge = Fade(Tint(White, 46), alpha);
        dl.AddRectFilledMultiColor(new Vector2(ramp0, y0), new Vector2(ramp1, y0 + 1f), Fade(edge, 0f), edge, edge, Fade(edge, 0f));
        dl.AddRectFilled(new Vector2(ramp1, y0), new Vector2(size.X, y0 + 1f), edge);
        var gap = 30f * s;
        var total = 0f;
        foreach (var p in prompts) total += MeasurePrompt(p, s) + gap;
        var x = size.X - 36f * s - (total - gap);
        foreach (var p in prompts)
            x += DrawPrompt(dl, new Vector2(x, y0 + h * 0.5f), p, s, Fade(HudText, alpha)) + gap;
    }

    /// <summary>Dark slanted information capsule in a menu's top-right corner ("◆ ARENA  Dahli Relicbelt").</summary>
    private float InfoCapsule(ImDrawListPtr dl, float rightX, float y, float s, IReadOnlyList<(string Label, string Value)> items, float alpha = 1f)
    {
        var lsz = Font.Caption * s;
        var vsz = Font.Value * s;
        var pad = 22f * s;
        var gap = 26f * s;
        var widths = new float[items.Count];
        var total = pad * 2f;
        for (int i = 0; i < items.Count; i++)
        {
            widths[i] = 12f * s + MeasureSpaced(_small, lsz, items[i].Label, 1.3f * s) + 8f * s + Measure(_body, vsz, items[i].Value).X;
            total += widths[i] + (i > 0 ? gap : 0f);
        }
        var h = 40f * s;
        var x0 = rightX - total;
        var slant = 14f * s;
        dl.AddQuadFilled(new Vector2(x0 + slant, y), new Vector2(rightX, y), new Vector2(rightX, y + h), new Vector2(x0, y + h), Fade(Tint(Navy26, 232), alpha));
        dl.AddLine(new Vector2(x0 + slant, y + 1f), new Vector2(rightX, y + 1f), Fade(Tint(White, 46), alpha), 1f);
        dl.AddLine(new Vector2(x0, y + h), new Vector2(rightX, y + h), Fade(Gold, 0.6f * alpha), 1.2f * s);
        var x = x0 + pad;
        for (int i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                dl.AddLine(new Vector2(x - gap * 0.5f + 3f * s, y + 9f * s), new Vector2(x - gap * 0.5f - 3f * s, y + h - 9f * s), Fade(Tint(Blue66, 160), alpha), 1f * s);
            }
            DrawDiamond(dl, new Vector2(x + 3f * s, y + h * 0.5f), 3.2f * s, 3.2f * s, Fade(Gold, alpha));
            var lx = x + 12f * s;
            var lw = TextSpaced(dl, _small, lsz, new Vector2(lx, y + (h - lsz) * 0.5f), Fade(Slate75, alpha), items[i].Label, 1.3f * s);
            Text(dl, _body, vsz, new Vector2(lx + lw + 8f * s, y + (h - vsz) * 0.5f - 1f * s), Fade(HudText, alpha), items[i].Value);
            x += widths[i] + gap;
        }
        return x0;
    }

    /// <summary>Astrolabe crest drawn beside menu titles.</summary>
    private static void Crest(ImDrawListPtr dl, Vector2 c, float r, uint col, float s)
    {
        dl.AddCircle(c, r, col, 40, 1.2f * s);
        dl.AddCircle(c, r * 0.62f, Fade(col, 0.7f), 32, 1f * s);
        dl.AddLine(c + new Vector2(-r * 1.25f, 0), c + new Vector2(r * 1.25f, 0), Fade(col, 0.6f), 1f * s);
        dl.AddLine(c + new Vector2(0, -r * 1.25f), c + new Vector2(0, r * 1.25f), Fade(col, 0.6f), 1f * s);
        dl.AddLine(c + new Vector2(-r * 0.75f, -r * 0.75f), c + new Vector2(r * 1.05f, r * 0.62f), Fade(col, 0.8f), 1.2f * s);
        DrawDiamond(dl, c + new Vector2(r * 1.05f, r * 0.62f), 3f * s, 3f * s, col);
    }

    /// <summary>Menu title block in the top-left: crest, DIN title, CHAOS++ tag, subtitle, and a rule across the screen.</summary>
    private void MenuHeader(ImDrawListPtr dl, Vector2 size, float s, string title, string subtitle, float alpha = 1f)
    {
        var x = 52f * s;
        Crest(dl, new Vector2(x + 6f * s, 50f * s), 26f * s, Fade(Tint(Blue66, 210), alpha), s);
        var tsz = Font.Screen48 * s;
        var tx = x + 52f * s;
        TextBold(dl, _title, tsz, new Vector2(tx, 22f * s), Fade(Ink, alpha), title, s);
        var tw = Measure(_title, tsz, title).X;
        HexTag(dl, new Vector2(tx + tw + 16f * s, 38f * s), "CHAOS++", s, Fade(Tint(Red54, 240), alpha), Fade(Tint(Plum42, 240), alpha), Fade(Tint(Rose89, 230), alpha), Fade(HudText, alpha));
        if (!string.IsNullOrEmpty(subtitle))
            Text(dl, _body, Font.Body * s, new Vector2(tx + 2f * s, 76f * s), Fade(Ink, alpha), subtitle);
        var ry = 108f * s;
        dl.AddRectFilledMultiColor(new Vector2(x, ry), new Vector2(size.X - x, ry + 1.2f * s),
            Fade(Tint(Blue66, 200), alpha), Fade(Tint(Blue66, 60), alpha), Fade(Tint(Blue66, 60), alpha), Fade(Tint(Blue66, 200), alpha));
    }

    /// <summary>Blurred live scene under a pale frosted wash (falls back to an opaque frosted wash).</summary>
    private void MenuBackdrop(ImDrawListPtr dl, Vector2 size, float alpha, bool dark = false)
    {
        if (_blurReady)
        {
            var a = (byte)Math.Clamp((int)(255 * alpha), 0, 255);
            dl.AddImage(_blur.Fine, Vector2.Zero, size, Vector2.Zero, Vector2.One, Tint(White, a));
            dl.AddImage(_blur.Coarse, Vector2.Zero, size, Vector2.Zero, Vector2.One, Tint(White, (byte)(a * 0.6f)));
        }
        if (dark)
        {
            var top = Fade(Tint(Navy18, _blurReady ? (byte)178 : (byte)236), alpha);
            var bot = Fade(Tint(Navy12, _blurReady ? (byte)206 : (byte)244), alpha);
            dl.AddRectFilledMultiColor(Vector2.Zero, size, top, top, bot, bot);
            return;
        }
        var t0 = Fade(Tint(Slate94, _blurReady ? (byte)150 : (byte)238), alpha);
        var t1 = Fade(Tint(Slate93, _blurReady ? (byte)138 : (byte)238), alpha);
        var b0 = Fade(Tint(Slate87b, _blurReady ? (byte)170 : (byte)242), alpha);
        dl.AddRectFilledMultiColor(Vector2.Zero, size, t0, t1, b0, b0);
        dl.AddRectFilledMultiColor(Vector2.Zero, new Vector2(size.X, size.Y * 0.18f), Fade(Tint(HudText, 120), alpha), Fade(Tint(HudText, 120), alpha), Fade(Tint(HudText, 0), alpha), Fade(Tint(HudText, 0), alpha));
    }

    /// <summary>Dotted-leader stat row: label ......... value (the party card's HP/ATK rows).</summary>
    private void LeaderRow(ImDrawListPtr dl, float x0, float x1, float y, float h, string label, string value, uint labelCol, uint valueCol, float s, uint marker = 0)
    {
        var fsz = Font.Body * s;
        var ty = y + (h - fsz) * 0.5f - 1f * s;
        var lx = x0;
        if ((marker & 0xFF000000u) != 0)
        {
            DrawDiamond(dl, new Vector2(x0 + 5f * s, y + h * 0.5f), 4.5f * s, 4.5f * s, marker);
            lx += 16f * s;
        }
        Text(dl, _body, fsz, new Vector2(lx, ty), labelCol, label);
        var vw = Measure(_body, Font.Value * s, value).X;
        TextBold(dl, _body, Font.Value * s, new Vector2(x1 - vw, y + (h - 19f * s) * 0.5f - 1.5f * s), valueCol, value, s * 0.7f);
        var dotsFrom = lx + Measure(_body, fsz, label).X + 10f * s;
        var dotsTo = x1 - vw - 10f * s;
        for (var x = dotsFrom; x < dotsTo; x += 6f * s)
            dl.AddCircleFilled(new Vector2(x, y + h * 0.5f + 3f * s), 0.9f * s, Fade(InkFaint, 0.8f), 4);
    }

    /// <summary>Gold rupie coin.</summary>
    private static void Coin(ImDrawListPtr dl, Vector2 c, float r, float s, float alpha = 1f)
    {
        if (NativeCoin(dl, c, r, alpha)) return;
        dl.AddCircleFilled(c + new Vector2(0, 1f * s), r, Fade(Tint(Bronze32, 150), alpha), 18);
        dl.AddCircleFilled(c, r, Fade(Gold, alpha), 18);
        dl.AddCircle(c, r, Fade(GoldBright, alpha), 18, 1.2f * s);
        dl.AddCircle(c, r * 0.62f, Fade(GoldDeep, alpha), 16, 1f * s);
        DrawDiamond(dl, c, r * 0.24f, r * 0.40f, Fade(GoldBright, alpha));
    }

    /// <summary>Native ability sprite, Relink-styled potion crest, else a lettered diamond crest.</summary>
    private void Icon(ImDrawListPtr dl, string key, Vector2 pos, float size, uint accent, float alpha = 1f)
    {
        if (DrawNativeSpellIcon(dl, key, pos, size, alpha)) return;
        if (key.Contains("Potion", StringComparison.OrdinalIgnoreCase))
        {
            DrawGreenPotionIcon(dl, pos, size, alpha);
            return;
        }
        var c = pos + new Vector2(size * 0.5f);
        var r = size * 0.46f;
        DrawDiamond(dl, c, r, r, Fade(Lerp(accent, Navy26, 0.35f), alpha), Fade(Tint(White, 220), alpha), 1.4f);
        DrawDiamond(dl, c, r * 0.72f, r * 0.72f, 0, Fade(Tint(White, 120), alpha), 1f);
        var letter = string.IsNullOrEmpty(key) ? "?" : key[..1].ToUpperInvariant();
        var fsz = size * 0.42f;
        var lw = Measure(_body, fsz, letter);
        Text(dl, _body, fsz, c - lw * 0.5f - new Vector2(0, size * 0.02f), Fade(White, alpha), letter);
    }

    /// <summary>Relink's actual native Green Potion sprite (common_icon_item/cmn_icitm_icon01) with procedural fallback.</summary>
    private static void DrawGreenPotionIcon(ImDrawListPtr dl, Vector2 pos, float size, float alpha)
    {
        if (DrawNativeGreenPotion(dl, pos, size, alpha)) return;
        var c = pos + new Vector2(size * 0.5f);
        var r = size * 0.48f;
        // Diamond crest backdrop matching Relink ability icon silhouette.
        DrawDiamond(dl, c, r, r, Fade(Tint(Green30, 245), alpha), Fade(Tint(Green95, 240), alpha), MathF.Max(1.4f, size * 0.028f));
        DrawDiamond(dl, c, r * 0.86f, r * 0.86f, Fade(Tint(Green41, 220), alpha), Fade(Tint(Green89, 170), alpha), MathF.Max(1f, size * 0.018f));
        Glow(dl, c + new Vector2(0, size * 0.04f), r * 0.78f, Fade(Green85, 0.48f * alpha), 20);

        // Potion flask geometry inside the diamond.
        var bodyCenter = c + new Vector2(0, size * 0.085f);
        var bodyR = size * 0.195f;
        // Soft drop shadow & outer glass rim.
        dl.AddCircleFilled(bodyCenter + new Vector2(0, size * 0.02f), bodyR * 1.06f, Fade(Tint(Umber16, 170), alpha), 24);
        dl.AddCircleFilled(bodyCenter, bodyR, Fade(Tint(Green54, 245), alpha), 24);
        // Bright emerald healing liquid fill (lower two-thirds + glowing core).
        dl.AddCircleFilled(bodyCenter + new Vector2(0, bodyR * 0.12f), bodyR * 0.82f, Fade(Green81, alpha), 24);
        dl.AddCircleFilled(bodyCenter + new Vector2(-bodyR * 0.18f, bodyR * 0.05f), bodyR * 0.48f, Fade(Tint(Green92b, 235), alpha), 20);
        // Glass bottle rim & specular gleam.
        dl.AddCircle(bodyCenter, bodyR, Fade(Tint(Green97, 235), alpha), 24, MathF.Max(1.2f, size * 0.022f));
        dl.AddCircleFilled(bodyCenter + new Vector2(-bodyR * 0.36f, -bodyR * 0.30f), bodyR * 0.22f, Fade(Tint(White, 225), alpha), 12);

        // Flask neck, gold collar, and cork stopper.
        var neckW = size * 0.068f;
        var neckTop = bodyCenter.Y - bodyR * 1.48f;
        var neckBot = bodyCenter.Y - bodyR * 0.78f;
        dl.AddRectFilled(new Vector2(c.X - neckW, neckTop), new Vector2(c.X + neckW, neckBot), Fade(Tint(Green92c, 235), alpha), size * 0.015f);
        dl.AddRect(new Vector2(c.X - neckW, neckTop), new Vector2(c.X + neckW, neckBot), Fade(Tint(Green98, 240), alpha), size * 0.015f, ImDrawFlags.None, MathF.Max(1f, size * 0.016f));
        // Golden neck collar ring.
        var collarW = size * 0.095f;
        dl.AddRectFilled(new Vector2(c.X - collarW, neckTop - size * 0.012f), new Vector2(c.X + collarW, neckTop + size * 0.036f), Fade(Gold, alpha), size * 0.015f);
        dl.AddLine(new Vector2(c.X - collarW, neckTop), new Vector2(c.X + collarW, neckTop), Fade(GoldBright, alpha), MathF.Max(1f, size * 0.016f));
        // Cork stopper.
        var corkW = size * 0.062f;
        dl.AddRectFilled(new Vector2(c.X - corkW, neckTop - size * 0.082f), new Vector2(c.X + corkW, neckTop - size * 0.012f), Fade(Amber68, alpha), size * 0.018f);
        dl.AddRect(new Vector2(c.X - corkW, neckTop - size * 0.082f), new Vector2(c.X + corkW, neckTop - size * 0.012f), Fade(Tint(Amber86, 230), alpha), size * 0.018f, ImDrawFlags.None, MathF.Max(1f, size * 0.014f));

        // Healing cross/sparkle glint beside the flask.
        DrawSparkle(dl, c + new Vector2(r * 0.42f, -r * 0.24f), size * 0.095f, Fade(Tint(Green97, 245), alpha), 0.5f);
        DrawSparkle(dl, c + new Vector2(-r * 0.40f, -r * 0.10f), size * 0.06f, Fade(GoldBright, 0.85f * alpha), 0.5f);
    }

    /// <summary>Accent colour per upgrade family (matches the native sprites' dominant hue).</summary>
    private static uint AccentFor(string title)
    {
        static bool Has(string t, string v) => t.Contains(v, StringComparison.OrdinalIgnoreCase);
        if (Has(title, "Potion")) return Green81;
        if (Has(title, "Lapide") || Has(title, "Tempest of Seven")) return Violet76;
        if (Has(title, "Frost") || Has(title, "Sword") || Has(title, "Glacial")) return Blue79;
        if (Has(title, "World") || Has(title, "Arcarum")) return Sky82;
        if (Has(title, "Event Horizon") || Has(title, "Singularity Collapse")) return Violet63;
        if (Has(title, "Prism Fracture") || Has(title, "Kaleidoscope")) return Violet84;
        if (Has(title, "Stormcaller") || Has(title, "Tempest Judgment")) return Amber91;
        if (Has(title, "Resonance Ring") || Has(title, "Overdrive Pulse")) return Sky86;
        if (Has(title, "Spell Echo") || Has(title, "Echo Mastery")) return Violet78;
        if (Has(title, "Whirlwind") || Has(title, "Eye of the Storm")) return Green81;
        if (Has(title, "Abyssal") || Has(title, "Singularity")) return Violet70;
        if (Has(title, "Flame") || Has(title, "Solar")) return Bronze72;
        if (Has(title, "Earth") || Has(title, "Tectonic")) return Amber81;
        if (Has(title, "Proto Bahamut")) return Violet70;
        if (Has(title, "Transcendent Blue")) return Blue79;
        if (Has(title, "Skyfall") || Has(title, "Bahamut") || Has(title, "Skybound") || Has(title, "Bounty") || Has(title, "Fortune")) return Amber89;
        if (Has(title, "Phantom") || Has(title, "Aetherial") || Has(title, "Arcane Arts") || Has(title, "Arts Mastery")) return Green84;
        if (Has(title, "Primal") || Has(title, "Astral Sovereign")) return Violet70;
        if (Has(title, "Might")) return Red70;
        if (Has(title, "Haste")) return Blue79;
        if (Has(title, "Area") || Has(title, "Reach") || Has(title, "Magnet")) return Teal83;
        if (Has(title, "Aegis") || Has(title, "Armor")) return Amber81;
        if (Has(title, "Vitality")) return Green81;
        if (Has(title, "Duplicat")) return Bronze75;
        return Blue84;
    }

    /// <summary>Relink menu pointer: cream arrow with a gold rim and a soft cyan glow.</summary>
    private static void Pointer(ImDrawListPtr dl, Vector2 tip, float s, float alpha = 1f)
    {
        var p1 = tip + new Vector2(0f, 21f * s);
        var p2 = tip + new Vector2(6f * s, 15f * s);
        var p3 = tip + new Vector2(15f * s, 15.5f * s);
        Glow(dl, tip + new Vector2(5f * s, 9f * s), 16f * s, Fade(Tint(Sky87, 90), alpha), 16);
        var sh = new Vector2(1.5f * s, 2f * s);
        dl.AddQuadFilled(tip + sh, p1 + sh, p2 + sh, p3 + sh, Fade(Tint(Navy18, 170), alpha));
        dl.AddQuadFilled(tip, p1, p2, p3, Fade(Cream99b, alpha));
        dl.AddQuad(tip, p1, p2, p3, Fade(GoldDeep, alpha), 1.4f * s);
    }

    /// <summary>True when Windows is drawing its own cursor (so the overlay should not draw a second one).</summary>
    private static bool SystemCursorVisible()
    {
        var info = new CursorInfo { Size = Marshal.SizeOf<CursorInfo>() };
        return GetCursorInfo(ref info) && (info.Flags & 1) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorInfo { public int Size; public int Flags; public nint Cursor; public int X, Y; }

    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetCursorInfo(ref CursorInfo info);
}
