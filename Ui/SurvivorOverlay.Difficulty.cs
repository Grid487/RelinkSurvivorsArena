using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Town quest difficulty selector (opened from the Quest Counter prompt or F4 flow).
/// Left column: four escalating tier cards with custom Relink borders (even when locked as "???").
/// Right column: sealed lock panel for locked tiers (no modifiers leaked) or the full threat + merchant
/// perk sheet with exact values for unlocked tiers, plus Confirm / Cancel actions.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private int _diffPromptId = -1;
    private int _diffSelected;
    private int _diffHovered = -1;
    private bool _diffConfirmHovered;
    private bool _diffCancelHovered;
    private readonly Vector4[] _diffCardRects = new Vector4[DifficultyCatalog.Count];
    private Vector4 _diffConfirmRect;
    private Vector4 _diffCancelRect;
    private bool _diffHyper;
    private bool _diffFullHovered;
    private bool _diffHyperHovered;
    private Vector4 _diffFullRect;
    private Vector4 _diffHyperRect;

    private void DrawDifficultySelect(ImDrawListPtr dl, Vector2 size, float s, DifficultySelectState state, string townName)
    {
        _cardRectCount = 0;
        _diffConfirmRect = default;
        _diffCancelRect = default;
        _diffFullRect = default;
        _diffHyperRect = default;
        Array.Clear(_diffCardRects);

        DrawF4Header(dl, size, s, "Select Difficulty", "Forgotten Sky  ·  Choose your challenge before embarking.",
            string.IsNullOrWhiteSpace(townName) ? "QUEST COUNTER" : townName.ToUpperInvariant());

        float contentTop = 126f * s;
        float contentBot = size.Y - 68f * s;
        float leftX = 64f * s;
        float rightEdge = size.X - 64f * s;
        float gap = 28f * s;
        float leftW = MathF.Round((rightEdge - leftX - gap) * 0.39f);
        float rightX = leftX + leftW + gap;

        _diffSelected = Math.Clamp(_diffSelected, 0, DifficultyCatalog.Count - 1);
        float cardGap = 24f * s;
        float cardH = (contentBot - contentTop - cardGap * (DifficultyCatalog.Count - 1)) / DifficultyCatalog.Count;

        for (int i = 0; i < DifficultyCatalog.Count; i++)
        {
            var spec = DifficultyCatalog.Get((QuestDifficulty)i, _diffHyper);
            var p = new Vector2(leftX, contentTop + i * (cardH + cardGap));
            var q = new Vector2(leftX + leftW, p.Y + cardH);
            _diffCardRects[i] = new Vector4(p.X, p.Y, q.X, q.Y);
            bool unlocked = DifficultyCatalog.IsUnlocked(spec.Id, state.HighestUnlocked, state.EnforceUnlocks);
            bool cleared = (int)spec.Id <= state.HighestCleared;
            bool selected = i == _diffSelected;
            bool hovered = i == _diffHovered;
            DrawDifficultyTierBorder(dl, p, q, spec.Id, selected, hovered, unlocked, s);
            DrawDifficultyCardContent(dl, p, q, s, spec, unlocked, cleared, selected);
        }

        DrawDifficultyInfoPanel(dl, new Vector2(rightX, contentTop), new Vector2(rightEdge, contentBot), s, state, _diffSelected);

        bool selectedUnlocked = DifficultyCatalog.IsUnlocked((QuestDifficulty)_diffSelected, state.HighestUnlocked, state.EnforceUnlocks);
        var prompts = new List<Prompt>(4)
        {
            new(["W", "S", "^", "v", "(Dpad)"], "Select"),
            new(["R", "(Y)"], _diffHyper ? "Full Run" : "Hyper", selectedUnlocked),
            new(["Enter", "(A)"], "Confirm", selectedUnlocked),
            new(["Esc", "(B)"], state.FromQuestCounter ? "Cancel Quest" : "Close"),
        };
        LegendBar(dl, size, s, prompts);

        var mouse = ReadMouseInDisplaySpace(size);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            Pointer(dl, mouse, s);
    }

    // ---- Left column: tier cards ----

    private void DrawDifficultyCardContent(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, DifficultySpec spec, bool unlocked, bool cleared, bool selected)
    {
        float h = q.Y - p.Y;
        float midY = (p.Y + q.Y) * 0.5f;
        DrawDifficultyEmblem(dl, new Vector2(p.X + 44f * s, midY), spec.Id, unlocked, selected, s);

        float tx = p.X + 82f * s;
        float right = q.X - 24f * s;
        float blockH = 52f * s;
        float titleY = p.Y + (h - blockH) * 0.5f - 2f * s;

        uint titleCol, subCol;
        if (!unlocked)
        {
            titleCol = Slate89;
            subCol = Slate75;
        }
        else
        {
            switch (spec.Id)
            {
                case QuestDifficulty.VeryHard: titleCol = HudText; subCol = Amber93b; break;
                case QuestDifficulty.Insanity: titleCol = HudText; subCol = Rose87; break;
                case QuestDifficulty.Ultimate: titleCol = HudText; subCol = Violet88; break;
                default: titleCol = Ink; subCol = InkSoft; break;
            }
        }

        string title = unlocked ? spec.Name : "???";
        string status = !unlocked ? "LOCKED" : cleared ? "CLEARED" : "AVAILABLE";
        float tagW = MeasureHexTag(status, s);
        float titleSize = Font.Head28 * s;
        float titleAvail = MathF.Max(40f * s, right - tx - tagW - 12f * s);
        TextBold(dl, _body, titleSize, new Vector2(tx, titleY), titleCol, FitText(_body, titleSize, title, titleAvail), s * 0.75f);

        var tagPos = new Vector2(right - tagW, titleY + 2f * s);
        if (!unlocked)
            HexTag(dl, tagPos, status, s, Slate46, Navy26, Slate87, HudText);
        else if (cleared)
            HexTag(dl, tagPos, status, s, Amber74, GoldDeep, GoldBright, Ivory);
        else
            HexTag(dl, tagPos, status, s, Blue43, Blue32, CyanBright, HudText);

        string subtitle = unlocked
            ? $"HP {spec.EnemyHpMultiplier * (_diffHyper ? HyperMode.MobHpMultiplier : 1f):0.##}x  ·  DMG {spec.EnemyDamageMultiplier:0.##}x  ·  "
                + (_diffHyper ? $"Gold {spec.RewardsMultiplier * HyperMode.GoldMultiplier:0.##}x" : $"Rewards {spec.RewardsMultiplier:0.##}x")
            : "Clear the preceding difficulty to reveal";
        float subSize = Font.Caption * s;
        Text(dl, _small, subSize, new Vector2(tx, titleY + 38f * s), subCol, FitText(_small, subSize, subtitle, MathF.Max(40f * s, right - tx)));
    }

    private void DrawDifficultyEmblem(ImDrawListPtr dl, Vector2 c, QuestDifficulty tier, bool unlocked, bool selected, float s)
    {
        float rx = 15f * s, ry = 19f * s;
        if (!unlocked)
        {
            uint accent = TierBorderAccent(tier);
            DrawDiamond(dl, c + new Vector2(0, 2f * s), rx + 2f * s, ry + 2f * s, Fade(Tint(Navy12, 255), 0.45f));
            DrawDiamond(dl, c, rx, ry, Tint(Navy18, 235), accent, 1.6f * s);
            DrawDiamond(dl, c, rx * 0.68f, ry * 0.68f, Tint(Navy12, 220), Fade(accent, 0.65f), 1f * s);
            if (_ui?.Fit(dl, "cmn_win_lock01", c - new Vector2(8f * s), c + new Vector2(8f * s), Slate89) != true)
            {
                dl.AddCircle(c - new Vector2(0, 2.5f * s), 3.2f * s, Slate89, 12, 1.4f * s);
                dl.AddRectFilled(c + new Vector2(-3.2f * s, 0f), c + new Vector2(3.2f * s, 5f * s), Slate89, 1.2f * s);
            }
            return;
        }

        uint fill, rim, core;
        switch (tier)
        {
            case QuestDifficulty.VeryHard: fill = Amber55; rim = GoldBright; core = Gold; break;
            case QuestDifficulty.Insanity: fill = Crimson; rim = CrimsonBright; core = Gold; break;
            case QuestDifficulty.Ultimate: fill = Violet48; rim = GoldBright; core = CrimsonBright; break;
            default: fill = Blue43; rim = selected ? CyanBright : InkCyan; core = GoldBright; break;
        }
        if (selected || tier == QuestDifficulty.Ultimate)
            Glow(dl, c, 26f * s, Fade(rim, selected ? 0.42f + 0.18f * Breath : 0.25f), 18);
        DrawDiamond(dl, c + new Vector2(0, 2f * s), rx, ry, Fade(Tint(Navy12, 255), 0.35f));
        DrawDiamond(dl, c, rx, ry, Tint(fill, 242), rim, 1.7f * s);
        DrawDiamond(dl, c, rx * 0.62f, ry * 0.62f, Tint(Navy12, 190), Fade(rim, 0.8f), 1f * s);
        DrawDiamond(dl, c, rx * 0.34f, ry * 0.34f, core, rim, 0.9f * s);
        if (tier == QuestDifficulty.Ultimate)
            DrawSparkle(dl, c + new Vector2(rx * 0.55f, -ry * 0.55f), (5f + 1.5f * Breath) * s, GoldBright, 0.5f);
    }

    /// <summary>Four escalating Relink card borders: frosted Standard, forged Very Hard armor, spiked Insanity, sovereign Ultimate.</summary>
    private void DrawDifficultyTierBorder(ImDrawListPtr dl, Vector2 min, Vector2 max, QuestDifficulty tier, bool selected, bool hovered, bool unlocked, float s)
    {
        float midX = (min.X + max.X) * 0.5f;
        float midY = (min.Y + max.Y) * 0.5f;
        float dim = unlocked ? 1f : 0.9f;
        uint barCol, pipCol;

        switch (tier)
        {
            case QuestDifficulty.VeryHard:
            {
                dl.AddRectFilled(min + new Vector2(0, 5f * s), max + new Vector2(0, 9f * s), Tint(Navy12, 110), 3f * s);
                QuadGradient(dl, min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y),
                    Fade(Tint(Blue27, 248), dim), Fade(Tint(Blue32, 250), dim), Fade(Tint(Blue22, 252), dim), Fade(Tint(Blue27, 250), dim));
                dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.30f),
                    Fade(Amber74, 0.22f * dim), Fade(Amber74, 0.16f * dim), Fade(Amber74, 0f), Fade(Amber74, 0f));
                if (selected || hovered)
                    dl.AddRectFilled(min, max, Fade(White, selected ? 0.10f : 0.055f), 2f * s);
                dl.AddRect(min - new Vector2(2f * s), max + new Vector2(2f * s), Fade(Amber74, selected ? 0.88f : 0.58f), 2f * s, ImDrawFlags.None, 1.1f * s);
                dl.AddRect(min, max, selected ? GoldBright : Gold, 2f * s, ImDrawFlags.None, selected ? 2.4f * s : 1.9f * s);
                dl.AddRect(min + new Vector2(6f * s), max - new Vector2(6f * s), Fade(GoldBright, selected ? 0.9f : 0.64f), 2f * s, ImDrawFlags.None, 1.2f * s);
                dl.AddRect(min + new Vector2(10f * s), max - new Vector2(10f * s), Fade(Amber74, 0.5f), 2f * s, ImDrawFlags.None, 1f * s);
                DrawChamferCorner(dl, new Vector2(min.X, min.Y), 1f, 1f, s, Amber74, GoldBright);
                DrawChamferCorner(dl, new Vector2(max.X, min.Y), -1f, 1f, s, Amber74, GoldBright);
                DrawChamferCorner(dl, new Vector2(min.X, max.Y), 1f, -1f, s, Amber74, GoldBright);
                DrawChamferCorner(dl, new Vector2(max.X, max.Y), -1f, -1f, s, Amber74, GoldBright);
                // Left & right midpoint gold diamonds.
                DrawDiamond(dl, new Vector2(min.X, midY), 7f * s, 10f * s, Gold, GoldBright, 1.3f * s);
                DrawDiamond(dl, new Vector2(min.X, midY), 3f * s, 4.5f * s, Tint(Navy12, 220));
                DrawDiamond(dl, new Vector2(max.X, midY), 7f * s, 10f * s, Gold, GoldBright, 1.3f * s);
                DrawDiamond(dl, new Vector2(max.X, midY), 3f * s, 4.5f * s, Tint(Navy12, 220));
                barCol = GoldBright; pipCol = GoldBright;
                break;
            }
            case QuestDifficulty.Insanity:
            {
                dl.AddRectFilled(min + new Vector2(0, 5f * s), max + new Vector2(0, 9f * s), Tint(Navy12, 120), 3f * s);
                QuadGradient(dl, min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y),
                    Fade(Tint(Rose24, 250), dim), Fade(Tint(Rose29, 252), dim), Fade(Tint(Navy18, 252), dim), Fade(Tint(Rose24, 250), dim));
                dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.34f),
                    Fade(Crimson, 0.30f * dim), Fade(Crimson, 0.14f * dim), Fade(Crimson, 0f), Fade(Crimson, 0f));
                if (selected || hovered)
                    dl.AddRectFilled(min, max, Fade(White, selected ? 0.10f : 0.055f), 2f * s);
                uint pulse = Fade(CrimsonBright, (0.45f + 0.35f * Breath) * dim);
                dl.AddRect(min - new Vector2(1.5f * s), max + new Vector2(1.5f * s), pulse, 2f * s, ImDrawFlags.None, selected ? 3.2f * s : 2.4f * s);
                dl.AddRect(min, max, selected ? CrimsonBright : Crimson, 2f * s, ImDrawFlags.None, 2.4f * s);
                dl.AddRect(min + new Vector2(3.5f * s), max - new Vector2(3.5f * s), Fade(CrimsonBright, selected ? 0.9f : 0.66f), 2f * s, ImDrawFlags.None, 1.4f * s);
                dl.AddRect(min + new Vector2(8f * s), max - new Vector2(8f * s), Fade(Gold, selected ? 0.9f : 0.62f), 2f * s, ImDrawFlags.None, 1.1f * s);
                DrawBarbCorner(dl, new Vector2(min.X, min.Y), -1f, -1f, s);
                DrawBarbCorner(dl, new Vector2(max.X, min.Y), 1f, -1f, s);
                DrawBarbCorner(dl, new Vector2(min.X, max.Y), -1f, 1f, s);
                DrawBarbCorner(dl, new Vector2(max.X, max.Y), 1f, 1f, s);
                DrawCenterBarb(dl, new Vector2(midX, min.Y), -1f, s);
                DrawCenterBarb(dl, new Vector2(midX, max.Y), 1f, s);
                barCol = CrimsonBright; pipCol = GoldBright;
                break;
            }
            case QuestDifficulty.Ultimate:
            {
                float aura = 0.45f + 0.4f * Breath;
                dl.AddRectFilled(min + new Vector2(0, 6f * s), max + new Vector2(0, 11f * s), Tint(Navy12, 135), 3f * s);
                dl.AddRect(min - new Vector2(3f * s), max + new Vector2(3f * s), Fade(CrimsonBright, aura * 0.42f * dim), 3f * s, ImDrawFlags.None, 4f * s);
                dl.AddRect(min - new Vector2(1f * s), max + new Vector2(1f * s), Fade(GoldBright, (0.35f + 0.35f * Breath) * dim), 2f * s, ImDrawFlags.None, 2.2f * s);
                QuadGradient(dl, min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y),
                    Fade(Tint(Navy12, 252), dim), Fade(Tint(Violet27, 250), dim), Fade(Tint(Rose29, 252), dim), Fade(Tint(Navy12, 254), dim));
                dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.34f),
                    Fade(Violet70, 0.24f * dim), Fade(CrimsonBright, 0.12f * dim), Fade(Violet70, 0f), Fade(Violet70, 0f));
                dl.AddRectFilledMultiColor(min, new Vector2(min.X + (max.X - min.X) * 0.30f, max.Y),
                    Fade(Rose61, 0.20f * dim), Fade(Rose61, 0f), Fade(Rose61, 0f), Fade(Rose61, 0.20f * dim));
                if (selected || hovered)
                    dl.AddRectFilled(min, max, Fade(White, selected ? 0.11f : 0.055f), 2f * s);
                dl.AddRect(min, max, GoldBright, 2f * s, ImDrawFlags.None, 2.6f * s);
                dl.AddRect(min + new Vector2(3.5f * s), max - new Vector2(3.5f * s), CrimsonBright, 2f * s, ImDrawFlags.None, 1.6f * s);
                dl.AddRect(min + new Vector2(9f * s), max - new Vector2(9f * s), Fade(Violet70, 0.88f), 2f * s, ImDrawFlags.None, 1.1f * s);
                dl.AddRect(min + new Vector2(13f * s), max - new Vector2(13f * s), Fade(CyanBright, 0.58f), 2f * s, ImDrawFlags.None, 0.8f * s);
                DrawUltimateCorner(dl, new Vector2(min.X, min.Y), 1f, 1f, s);
                DrawUltimateCorner(dl, new Vector2(max.X, min.Y), -1f, 1f, s);
                DrawUltimateCorner(dl, new Vector2(min.X, max.Y), 1f, -1f, s);
                DrawUltimateCorner(dl, new Vector2(max.X, max.Y), -1f, -1f, s);
                DrawUltimateApex(dl, new Vector2(midX, min.Y), -1f, s);
                DrawUltimateApex(dl, new Vector2(midX, max.Y), 1f, s);
                barCol = GoldBright; pipCol = CyanBright;
                break;
            }
            default:
            {
                if (selected)
                {
                    float selPulse = 0.5f + 0.3f * Breath;
                    dl.AddRect(min - new Vector2(2.5f * s), max + new Vector2(2.5f * s), Fade(Cyan, selPulse), 3f * s, ImDrawFlags.None, 2.4f * s);
                    FrostPanel(dl, min, max, s, Frost.Selected);
                }
                else
                {
                    FrostPanel(dl, min, max, s, unlocked ? Frost.Normal : Frost.Dim);
                }
                if (hovered && !selected) dl.AddRectFilled(min, max, Fade(White, 0.075f), 2f * s);
                dl.AddRect(min, max, selected ? CyanBright : Fade(InkSoft, 0.82f), 2f * s, ImDrawFlags.None, selected ? 2.2f * s : 1.3f * s);
                DrawOrnateFrame(dl, min, max, 0, selected ? InkCyan : Fade(InkSoft, 0.72f), s, 6f, 30f);
                float d = 12f * s;
                uint tipCol = selected ? InkCyan : Fade(InkSoft, 0.8f);
                uint tipRim = Fade(Tint(White, 220), 0.75f);
                DrawDiamond(dl, new Vector2(min.X + d, min.Y + d), 3.6f * s, 3.6f * s, tipCol, tipRim, 0.8f * s);
                DrawDiamond(dl, new Vector2(max.X - d, min.Y + d), 3.6f * s, 3.6f * s, tipCol, tipRim, 0.8f * s);
                DrawDiamond(dl, new Vector2(min.X + d, max.Y - d), 3.6f * s, 3.6f * s, tipCol, tipRim, 0.8f * s);
                DrawDiamond(dl, new Vector2(max.X - d, max.Y - d), 3.6f * s, 3.6f * s, tipCol, tipRim, 0.8f * s);
                barCol = InkCyan; pipCol = InkCyan;
                break;
            }
        }

        if (selected)
        {
            dl.AddRectFilled(new Vector2(min.X + 11f * s, min.Y + 28f * s), new Vector2(min.X + 15f * s, max.Y - 28f * s), barCol);
            dl.AddRectFilled(new Vector2(min.X + 15f * s, min.Y + 34f * s), new Vector2(min.X + 16f * s, max.Y - 34f * s), Fade(Tint(White, 255), 0.7f));
            float pipInset = (tier == QuestDifficulty.Standard ? 26f : 32f) * s;
            float pr = (4.2f + 0.9f * Breath) * s;
            var pips = new[]
            {
                new Vector2(min.X + pipInset, min.Y + pipInset),
                new Vector2(max.X - pipInset, min.Y + pipInset),
                new Vector2(min.X + pipInset, max.Y - pipInset),
                new Vector2(max.X - pipInset, max.Y - pipInset),
            };
            foreach (var c in pips)
            {
                Glow(dl, c, 12f * s, Fade(pipCol, 0.35f + 0.25f * Breath), 14);
                DrawDiamond(dl, c, pr, pr, pipCol, Fade(Tint(White, 235), 0.9f), 1f * s);
            }
        }
        else if (hovered)
        {
            float pipInset = (tier == QuestDifficulty.Standard ? 26f : 32f) * s;
            float pr = 3.2f * s;
            uint rim = Fade(Tint(White, 200), 0.7f);
            DrawDiamond(dl, new Vector2(min.X + pipInset, min.Y + pipInset), pr, pr, Fade(pipCol, 0.8f), rim, 0.8f * s);
            DrawDiamond(dl, new Vector2(max.X - pipInset, min.Y + pipInset), pr, pr, Fade(pipCol, 0.8f), rim, 0.8f * s);
            DrawDiamond(dl, new Vector2(min.X + pipInset, max.Y - pipInset), pr, pr, Fade(pipCol, 0.8f), rim, 0.8f * s);
            DrawDiamond(dl, new Vector2(max.X - pipInset, max.Y - pipInset), pr, pr, Fade(pipCol, 0.8f), rim, 0.8f * s);
        }
    }

    private static void DrawChamferCorner(ImDrawListPtr dl, Vector2 corner, float sx, float sy, float s, uint metal, uint bright)
    {
        Vector2 P(float x, float y) => corner + new Vector2(sx * x, sy * y) * s;
        dl.AddLine(P(24f, 2f), P(2f, 24f), bright, 2.2f * s);
        dl.AddLine(P(2f, 22f), P(2f, 54f), metal, 2.0f * s);
        dl.AddLine(P(22f, 2f), P(54f, 2f), metal, 2.0f * s);
        dl.AddLine(P(28f, 8f), P(8f, 28f), Fade(bright, 0.55f), 1.1f * s);
        DrawDiamond(dl, P(12f, 12f), 3.2f * s, 3.2f * s, bright, metal, 0.9f * s);
    }

    private static void DrawBarbCorner(ImDrawListPtr dl, Vector2 corner, float ox, float oy, float s)
    {
        var tip = corner + new Vector2(ox * 10f, oy * 10f) * s;
        var b1 = corner + new Vector2(-ox * 17f, 0f) * s;
        var b2 = corner + new Vector2(0f, -oy * 17f) * s;
        dl.AddTriangleFilled(b1, b2, tip, CrimsonBright);
        dl.AddLine(b1, tip, Crimson, 1.2f * s);
        dl.AddLine(b2, tip, Crimson, 1.2f * s);
        var itip = corner + new Vector2(-ox * 22f, -oy * 22f) * s;
        var ib1 = corner + new Vector2(-ox * 5f, -oy * 15f) * s;
        var ib2 = corner + new Vector2(-ox * 15f, -oy * 5f) * s;
        dl.AddTriangleFilled(ib1, ib2, itip, Fade(Gold, 0.92f));
    }

    private static void DrawCenterBarb(ImDrawListPtr dl, Vector2 c, float oy, float s)
    {
        var tip = c + new Vector2(0, oy * 10f) * s;
        var b0 = c + new Vector2(-13f * s, 0);
        var b1 = c + new Vector2(13f * s, 0);
        dl.AddTriangleFilled(b0, b1, tip, CrimsonBright);
        dl.AddLine(b0, tip, Crimson, 1.2f * s);
        dl.AddLine(b1, tip, Crimson, 1.2f * s);
        var itip = c + new Vector2(0, -oy * 15f * s);
        dl.AddTriangleFilled(c + new Vector2(-8f * s, 0), c + new Vector2(8f * s, 0), itip, Fade(Gold, 0.9f));
    }

    private void DrawUltimateCorner(ImDrawListPtr dl, Vector2 corner, float sx, float sy, float s)
    {
        Vector2 P(float x, float y) => corner + new Vector2(sx * x, sy * y) * s;
        dl.AddLine(P(4f, 4f), P(30f, 4f), GoldBright, 2.2f * s);
        dl.AddLine(P(4f, 4f), P(4f, 30f), GoldBright, 2.2f * s);
        dl.AddLine(P(10f, 10f), P(24f, 10f), CrimsonBright, 1.2f * s);
        dl.AddLine(P(10f, 10f), P(10f, 24f), CrimsonBright, 1.2f * s);
        dl.AddLine(P(14f, 14f), P(26f, 26f), Fade(Violet70, 0.8f), 1.1f * s);
        var star = P(24f, 24f);
        Glow(dl, star, 12f * s, Fade(GoldBright, 0.45f + 0.25f * Breath), 14);
        DrawDiamond(dl, star, 5.5f * s, 5.5f * s, Crimson, GoldBright, 1.3f * s);
        DrawDiamond(dl, star, 2.4f * s, 2.4f * s, GoldBright);
        DrawSparkle(dl, P(40f, 10f), (4.5f + 1.5f * Breath) * s, GoldBright, 0.5f);
        DrawSparkle(dl, P(10f, 40f), (4f + 1.5f * (1f - Breath)) * s, Violet93, 0.45f);
    }

    private static void DrawUltimateApex(ImDrawListPtr dl, Vector2 c, float oy, float s)
    {
        DrawDiamond(dl, c + new Vector2(0, 2f * s), 9f * s, 12f * s, Tint(Navy12, 180));
        DrawDiamond(dl, c, 9f * s, 12f * s, Tint(Violet27, 245), GoldBright, 1.6f * s);
        DrawDiamond(dl, c, 4f * s, 5.5f * s, CrimsonBright, GoldBright, 1f * s);
        var tipC = c + new Vector2(0, oy * 6f * s);
        DrawDiamond(dl, tipC, 5f * s, 5.5f * s, Crimson, GoldBright, 1.3f * s);
        DrawDiamond(dl, tipC, 2f * s, 2.2f * s, GoldBright);
        DrawDiamond(dl, c + new Vector2(-18f * s, 0), 3.5f * s, 3.5f * s, GoldBright, CrimsonBright, 0.9f * s);
        DrawDiamond(dl, c + new Vector2(18f * s, 0), 3.5f * s, 3.5f * s, GoldBright, CrimsonBright, 0.9f * s);
    }

    // ---- Right column: information panel ----

    private static uint TierBorderAccent(QuestDifficulty tier) => tier switch
    {
        QuestDifficulty.VeryHard => GoldBright,
        QuestDifficulty.Insanity => CrimsonBright,
        QuestDifficulty.Ultimate => GoldBright,
        _ => InkCyan,
    };

    private static uint TierPanelAccent(QuestDifficulty tier) => tier switch
    {
        QuestDifficulty.VeryHard => InkGold,
        QuestDifficulty.Insanity => InkRed,
        QuestDifficulty.Ultimate => InkGold,
        _ => InkCyan,
    };

    private static (uint Left, uint Right, uint Rim) TierTagColors(QuestDifficulty tier) => tier switch
    {
        QuestDifficulty.VeryHard => (Amber74, Amber55, GoldBright),
        QuestDifficulty.Insanity => (Crimson, Rose34, CrimsonBright),
        QuestDifficulty.Ultimate => (Violet48, Rose29, GoldBright),
        _ => (Blue43, Blue32, CyanBright),
    };

    private void DrawDifficultyInfoPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, DifficultySelectState state, int index)
    {
        var spec = DifficultyCatalog.Get((QuestDifficulty)Math.Clamp(index, 0, DifficultyCatalog.Count - 1), _diffHyper);
        bool unlocked = DifficultyCatalog.IsUnlocked(spec.Id, state.HighestUnlocked, state.EnforceUnlocks);
        uint accent = unlocked ? TierPanelAccent(spec.Id) : Fade(InkFaint, 0.9f);
        FrostPanel(dl, min, max, s, unlocked && spec.Id == QuestDifficulty.Ultimate ? Frost.Gold : Frost.Normal);
        DrawOrnateFrame(dl, min, max, 0, Fade(accent, unlocked ? 0.82f : 0.7f), s, 6f, 34f);
        float w = max.X - min.X;
        float h = max.Y - min.Y;
        DrawDamask(dl, new Vector2(max.X - w * 0.2f, min.Y + h * 0.42f), w * 0.44f, h * 0.66f, Tint(Blue66, 22), 1.4f * s);

        float ex0 = min.X + 32f * s;
        float ex1 = max.X - 32f * s;
        float innerW = ex1 - ex0;

        if (!unlocked)
        {
            DrawLockedDifficultyPanel(dl, min, max, ex0, ex1, innerW, s, spec, state);
            return;
        }

        bool cleared = (int)spec.Id <= state.HighestCleared;
        var tagCols = TierTagColors(spec.Id);
        string tierTag = spec.Name.ToUpperInvariant();
        float tagW = MeasureHexTag(tierTag, s);
        float titleSize = Font.Title32 * s;
        TextBold(dl, _title, titleSize, new Vector2(ex0, min.Y + 26f * s), Ink,
            FitText(_title, titleSize, spec.Name, innerW - tagW - (_diffHyper ? 140f : 40f) * s), s);

        float tagY = min.Y + 32f * s;
        float tagRight = ex1;
        if (cleared)
        {
            const string clearedLabel = "CLEARED";
            float cw = MeasureHexTag(clearedLabel, s);
            HexTag(dl, new Vector2(tagRight - cw, tagY), clearedLabel, s, Amber74, GoldDeep, GoldBright, Ivory);
            tagRight -= cw + 8f * s;
        }
        HexTag(dl, new Vector2(tagRight - tagW, tagY), tierTag, s, tagCols.Left, tagCols.Right, tagCols.Rim, HudText);
        if (_diffHyper)
            DrawHyperTag(dl, new Vector2(tagRight - tagW - 8f * s - MeasureHexTag("HYPER", s), tagY), s);

        DrawDiamond(dl, new Vector2(ex0 + 5f * s, min.Y + 80f * s), 4.5f * s, 4.5f * s, accent);
        float taglineSize = Font.Body * s;
        Text(dl, _body, taglineSize, new Vector2(ex0 + 18f * s, min.Y + 68f * s), InkSoft,
            FitText(_body, taglineSize, _diffHyper ? HyperTagline : spec.Tagline, innerW - 24f * s));

        DrawOrnateRule(dl, new Vector2(ex0, min.Y + 100f * s), new Vector2(ex1, min.Y + 100f * s), Fade(accent, 0.65f), 1.2f * s, s);

        // Section 1: Combat & Rewards
        float y = SectionTab(dl, new Vector2(ex0 - 4f * s, min.Y + 112f * s), "Combat & Rewards", ex1, s,
            spec.Id == QuestDifficulty.Standard && !_diffHyper ? "Baseline values" : "Exact modifiers") + 2f * s;
        float rowH = 33f * s;
        bool hpUp = spec.EnemyHpMultiplier > 1.0001f;
        bool dmgUp = spec.EnemyDamageMultiplier > 1.0001f;
        bool hostUp = spec.EnemyCoolTimeRate > 1.0001f || spec.ExtraMobAttackTokens > 0;
        bool rewardUp = spec.RewardsMultiplier > 1.0001f;

        string hpText = hpUp
            ? $"{spec.EnemyHpMultiplier:0.00}x  (+{(spec.EnemyHpMultiplier - 1f) * 100f:0}%)"
            : "Base (1.00x)";
        if (_diffHyper && (MathF.Abs(HyperMode.MobHpMultiplier - 1f) > 0.0001f || MathF.Abs(HyperMode.BossHpMultiplier - 1f) > 0.0001f))
        {
            hpText = $"Foes {spec.EnemyHpMultiplier * HyperMode.MobHpMultiplier:0.00}x  ·  Bosses {spec.EnemyHpMultiplier * HyperMode.BossHpMultiplier:0.00}x";
        }
        uint hpCol = hpUp ? InkRed : Ink;
        LeaderRow(dl, ex0, ex1, y, rowH, "Enemy HP", hpText, InkSoft, hpCol, s, hpUp ? hpCol : 0);
        y += rowH;

        string dmgText = dmgUp
            ? $"{spec.EnemyDamageMultiplier:0.00}x  (+{(spec.EnemyDamageMultiplier - 1f) * 100f:0}%)"
            : "Base (1.00x)";
        uint dmgCol = dmgUp ? InkRed : Ink;
        LeaderRow(dl, ex0, ex1, y, rowH, "Enemy Damage", dmgText, InkSoft, dmgCol, s, dmgUp ? dmgCol : 0);
        y += rowH;

        string hostText = hostUp
            ? $"+{(spec.EnemyCoolTimeRate - 1f) * 100f:0}% Attack Rate  ·  +{spec.ExtraMobAttackTokens} Attackers"
            : "Base";
        uint hostCol = hostUp ? InkRed : Ink;
        LeaderRow(dl, ex0, ex1, y, rowH, "Enemy Hostility", hostText, InkSoft, hostCol, s, hostUp ? hostCol : 0);
        y += rowH;

        string rewardText = rewardUp
            ? $"{spec.RewardsMultiplier:0.00}x Gold & XP  (+{(spec.RewardsMultiplier - 1f) * 100f:0}%)"
            : "Base (1.00x Gold & XP)";
        if (_diffHyper)
        {
            rewardUp = true;
            rewardText = $"{spec.RewardsMultiplier * HyperMode.GoldMultiplier:0.00}x Gold  ·  {spec.RewardsMultiplier * HyperMode.XpMultiplier:0.00}x XP";
        }
        uint rewardCol = rewardUp ? InkGold : Ink;
        LeaderRow(dl, ex0, ex1, y, rowH, "Quest Rewards", rewardText, InkSoft, rewardCol, s, rewardUp ? rewardCol : 0);

        // Section 2: Merchant Perks · Prices Unchanged
        y = SectionTab(dl, new Vector2(ex0 - 4f * s, min.Y + 294f * s), "Merchant Perks  ·  Prices Unchanged", ex1, s) + 2f * s;
        float npcRowH = 29f * s;
        bool fasterVisits = spec.Id != QuestDifficulty.Standard;

        DrawMerchantHeader(dl, ex0, ex1, ref y, s, "Sierokarte  (Runes)", "Same Rupie prices", InkCyan);
        LeaderRow(dl, ex0, ex1, y, npcRowH, "Visit cadence", $"Every {F4Time(spec.SierokarteIntervalSeconds)}", InkSoft,
            fasterVisits ? InkCyan : Ink, s, fasterVisits ? InkCyan : 0);
        y += npcRowH;
        bool multiStock = spec.SierokarteMaxPerItem > 1;
        LeaderRow(dl, ex0, ex1, y, npcRowH, "Purchases per Rune offer", $"{spec.SierokarteMaxPerItem} per item", InkSoft,
            multiStock ? InkGreen : Ink, s, multiStock ? InkGreen : 0);
        y += npcRowH;
        int sieroBonus = spec.SierokarteBonusVisits;
        string sieroVisit = sieroBonus == 0
            ? "2 (1-2p) / 3 (3-4p)"
            : $"{2 + sieroBonus} (1-2p) / {3 + sieroBonus} (3-4p)  (+{sieroBonus})";
        LeaderRow(dl, ex0, ex1, y, npcRowH, "Purchases per visit", sieroVisit, InkSoft,
            sieroBonus > 0 ? InkCyan : Ink, s, sieroBonus > 0 ? InkCyan : 0);
        y += npcRowH;

        DrawMerchantHeader(dl, ex0, ex1, ref y, s, "Historiath  (Masteries)", "Same MSP prices", Plum42);
        LeaderRow(dl, ex0, ex1, y, npcRowH, "Visit cadence",
            $"First {F4Time(spec.HistoriathFirstSeconds)}, every {F4Time(spec.HistoriathIntervalSeconds)}", InkSoft,
            fasterVisits ? InkCyan : Ink, s, fasterVisits ? InkCyan : 0);
        y += npcRowH;
        int histBonus = spec.HistoriathBonusVisits;
        string histVisit = histBonus == 0
            ? "2 (1-2p) / 3 (3-4p)"
            : $"{2 + histBonus} (1-2p) / {3 + histBonus} (3-4p)  (+{histBonus})";
        LeaderRow(dl, ex0, ex1, y, npcRowH, "Purchases per visit", histVisit, InkSoft,
            histBonus > 0 ? InkCyan : Ink, s, histBonus > 0 ? InkCyan : 0);
        y += npcRowH;

        DrawMerchantHeader(dl, ex0, ex1, ref y, s, "Rolan  (Astral Forge)", "Same Voucher prices", InkGold);
        LeaderRow(dl, ex0, ex1, y, npcRowH, "Arrival & Phase 2",
            $"Anchor {F4Time(spec.RolanAnchorElapsedSeconds)}  ·  Ph2 {F4Time(spec.RolanPhase2UnlockElapsedSeconds)}  ·  Every {F4Time(spec.RolanCadenceIntervalSeconds)}",
            InkSoft, fasterVisits ? InkCyan : Ink, s, fasterVisits ? InkCyan : 0);
        y += npcRowH;
        LeaderRow(dl, ex0, ex1, y, npcRowH, "Visit limits",
            $"{spec.RolanMaxExPerVisit} EX  ·  {spec.RolanMaxRollsPerVisit} Rolls per visit", InkSoft,
            fasterVisits ? InkGold : Ink, s, fasterVisits ? InkGold : 0);

        float btnH = 46f * s;
        float btnBot = max.Y - 26f * s;
        float btnTop = btnBot - btnH;
        DrawRunLengthPicker(dl, ex0, ex1, btnTop - 172f * s, btnTop - 18f * s, s);
        DrawDifficultyActionBar(dl, ex0, ex1, btnTop, btnBot, s, true,
            state.FromQuestCounter ? "Accept Quest" : "Confirm Difficulty",
            state.FromQuestCounter ? "Cancel Quest" : "Close");
    }

    private static readonly string HyperTagline =
        $"The full trial in {F4Time(HyperMode.RunDurationSeconds)}: twice the pace, same seven bosses.";

    /// <summary>Hyper is a run format, not a difficulty tier, so it gets its own hot orange instead of a tier colour.</summary>
    private float DrawHyperTag(ImDrawListPtr dl, Vector2 pos, float s, float alpha = 1f) =>
        HexTag(dl, pos, "HYPER", s, Fade(Bronze62, alpha), Fade(Red43, alpha), Fade(Amber89, alpha), Fade(HudText, alpha), exactColors: true);

    /// <summary>Full run or Hyper, side by side. The active half is lit; R / Y or a click switches.</summary>
    private void DrawRunLengthPicker(ImDrawListPtr dl, float x0, float x1, float top, float bot, float s)
    {
        float y = SectionTab(dl, new Vector2(x0 - 4f * s, top), "Run Length", x1, s, "Works on every difficulty") + 8f * s;
        float gap = 14f * s, w = (x1 - x0 - gap) * 0.5f;
        int fullInterval = Encounters.BossIntervalSeconds, hyperInterval = Encounters.BossIntervalSeconds / HyperMode.Pace;
        Vector4 Option(float x, bool hyper, bool active, bool hovered, string name, int seconds, string detail)
        {
            var p = new Vector2(x, y);
            var q = new Vector2(x + w, bot);
            uint title, body, clock;
            if (active)
            {
                uint left = hyper ? Rose29 : Blue32, right = hyper ? Bronze32 : Blue43;
                uint rim = hyper ? Amber89 : CyanBright;
                dl.AddRect(p - new Vector2(2f * s), q + new Vector2(2f * s), Fade(hyper ? Bronze72 : Cyan, 0.4f + 0.3f * Breath), 3f * s, ImDrawFlags.None, 2.4f * s);
                dl.AddRectFilledMultiColor(p, q, left, right, right, left);
                if (hyper)
                {
                    // Speed streaks run through the lit Hyper half.
                    dl.PushClipRect(p, q, true);
                    for (int i = 0; i < 7; i++)
                    {
                        float len = (90f + i * 23f % 70f) * s;
                        float travel = (_animTime * (210f + i * 37f) + i * 131f) * s % (w + len * 2f) - len;
                        float ly = p.Y + (q.Y - p.Y) * (i % 2 == 0 ? 0.06f + i * 0.02f : 0.80f + i * 0.03f); // above and below the words
                        QuadGradient(dl, new(p.X + travel, ly), new(p.X + travel + len, ly), new(p.X + travel + len, ly + 1.6f * s), new(p.X + travel, ly + 1.6f * s),
                            Fade(Bronze72, 0f), Fade(Amber87, 0.5f), Fade(Amber87, 0.5f), Fade(Bronze72, 0f));
                    }
                    dl.PopClipRect();
                }
                dl.AddRect(p, q, rim, 2f * s, ImDrawFlags.None, 1.8f * s);
                title = HudText; body = hyper ? Amber93b : HudSoft; clock = hyper ? Amber89 : CyanBright;
            }
            else
            {
                dl.AddRectFilled(p, q, Tint(White, hovered ? (byte)150 : (byte)92), 2f * s);
                dl.AddRect(p, q, Fade(InkSoft, hovered ? 0.95f : 0.55f), 2f * s, ImDrawFlags.None, 1.2f * s);
                title = Ink; body = InkSoft; clock = InkSoft;
            }
            float pad = 18f * s, titleSize = Font.Head24 * s, clockSize = Font.Head28 * s, bodySize = Font.Label * s;
            float block = titleSize + bodySize + 12f * s, ty = (p.Y + q.Y - block) * 0.5f - 2f * s;
            string time = F4Time(seconds);
            float tw = Measure(_title, clockSize, time).X;
            TextBold(dl, _title, titleSize, new Vector2(p.X + pad, ty), title, name, s * 0.7f);
            TextBold(dl, _title, clockSize, new Vector2(q.X - pad - tw, ty - 3f * s), clock, time, s * 0.7f);
            Text(dl, _body, bodySize, new Vector2(p.X + pad, ty + titleSize + 10f * s), body, FitText(_body, bodySize, detail, w - pad * 2f));
            return new Vector4(p.X, p.Y, q.X, q.Y);
        }
        _diffFullRect = Option(x0, false, !_diffHyper, _diffFullHovered, "Full Run", RunDirector.DefaultDurationSeconds,
            $"A boss every {F4Time(fullInterval)}");
        _diffHyperRect = Option(x0 + w + gap, true, _diffHyper, _diffHyperHovered, "Hyper", HyperMode.RunDurationSeconds,
            $"A boss every {F4Time(hyperInterval)}  ·  {HyperMode.XpMultiplier:0.#}x XP  ·  {HyperMode.GoldMultiplier:0.#}x Gold");
    }

    private void DrawLockedDifficultyPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float ex0, float ex1, float innerW, float s,
        DifficultySpec spec, DifficultySelectState state)
    {
        float cx = (min.X + max.X) * 0.5f;
        DrawSealedCrest(dl, new Vector2(cx, min.Y + 148f * s), spec.Id, s);

        float titleSize = Font.Title36 * s;
        string mystery = "???";
        float mw = Measure(_title, titleSize, mystery).X;
        TextBold(dl, _title, titleSize, new Vector2(cx - mw * 0.5f, min.Y + 232f * s), Ink, mystery, s);

        const string lockLabel = "LOCKED";
        float lockW = MeasureHexTag(lockLabel, s);
        HexTag(dl, new Vector2(cx - lockW * 0.5f, min.Y + 288f * s), lockLabel, s, Slate46, Navy26, Slate87, HudText, exactColors: true);

        DrawOrnateRule(dl, new Vector2(cx - innerW * 0.30f, min.Y + 340f * s), new Vector2(cx + innerW * 0.30f, min.Y + 340f * s),
            Fade(InkFaint, 0.75f), 1.2f * s, s);

        string requirement = string.IsNullOrWhiteSpace(spec.UnlockRequirementText) ? "Locked" : spec.UnlockRequirementText;
        Center(dl, _body, Font.Head24 * s, new Vector2(cx, min.Y + 368f * s), Ink, requirement);
        Paragraph(dl, _body, Font.Body * s, new Vector2(cx - innerW * 0.36f, min.Y + 412f * s), innerW * 0.72f, InkSoft,
            "Complete the preceding difficulty to reveal its threat profile and merchant perks.", 1.3f, 3, centered: true);

        float btnH = 46f * s;
        float btnBot = max.Y - 26f * s;
        float btnTop = btnBot - btnH;
        DrawDifficultyActionBar(dl, ex0, ex1, btnTop, btnBot, s, false, "Locked",
            state.FromQuestCounter ? "Cancel Quest" : "Close");
    }

    private void DrawMerchantHeader(ImDrawListPtr dl, float x0, float x1, ref float y, float s, string name, string note, uint col)
    {
        float fs = Font.Label * s;
        DrawDiamond(dl, new Vector2(x0 + 5f * s, y + 14f * s), 4f * s, 4f * s, col);
        TextBold(dl, _body, fs, new Vector2(x0 + 16f * s, y + 5f * s), col, name, s * 0.55f);
        if (!string.IsNullOrEmpty(note))
            AlignRight(dl, _small, Font.Caption * s, new Vector2(x1, y + 7f * s), InkSoft, note);
        y += 27f * s;
    }

    private void DrawSealedCrest(ImDrawListPtr dl, Vector2 c, QuestDifficulty tier, float s)
    {
        uint accent = TierBorderAccent(tier);
        Glow(dl, c, 88f * s, Fade(accent, 0.34f + 0.14f * Breath), 24);
        DrawDiamond(dl, c, 58f * s, 62f * s, Fade(Tint(Navy12, 255), 0.25f));
        DrawDiamond(dl, c, 52f * s, 56f * s, Tint(Blue32, 236), accent, 2.2f * s);
        DrawDiamond(dl, c, 40f * s, 43f * s, Tint(Navy18, 244), Fade(accent, 0.85f), 1.4f * s);
        DrawDiamond(dl, c, 27f * s, 29f * s, 0, Fade(accent, 0.55f), 1.1f * s);
        if (_ui?.Fit(dl, "cmn_win_lock01", c - new Vector2(20f * s), c + new Vector2(20f * s), Slate92) != true)
        {
            dl.AddCircle(c - new Vector2(0, 6f * s), 8f * s, Slate92, 20, 3.2f * s);
            dl.AddRectFilled(c + new Vector2(-10f * s, 0f), c + new Vector2(10f * s, 17f * s), Slate92, 3f * s);
            dl.AddCircleFilled(c + new Vector2(0, 7f * s), 2.6f * s, Tint(Navy18, 230), 10);
        }
        DrawSparkle(dl, c + new Vector2(-34f * s, -36f * s), (6f + 2f * Breath) * s, GoldBright, 0.5f);
        DrawSparkle(dl, c + new Vector2(36f * s, 32f * s), 5f * s, Fade(accent, 0.9f), 0.45f);
    }

    private void DrawDifficultyActionBar(ImDrawListPtr dl, float x0, float x1, float top, float bot, float s,
        bool enabled, string confirmLabel, string cancelLabel)
    {
        float gap = 16f * s;
        float totalW = x1 - x0;
        float cancelW = Math.Clamp(totalW * 0.27f, 170f * s, 270f * s);
        float confirmW = totalW - cancelW - gap;
        var cMin = new Vector2(x0, top);
        var cMax = new Vector2(x0 + confirmW, bot);
        var xMin = new Vector2(x1 - cancelW, top);
        var xMax = new Vector2(x1, bot);
        _diffConfirmRect = new Vector4(cMin.X, cMin.Y, cMax.X, cMax.Y);
        _diffCancelRect = new Vector4(xMin.X, xMin.Y, xMax.X, xMax.Y);
        float h = bot - top;
        float midY = (top + bot) * 0.5f;

        if (enabled)
        {
            if (_diffConfirmHovered)
                Glow(dl, (cMin + cMax) * 0.5f, confirmW * 0.52f, Fade(CyanBright, 0.26f), 20);
            SelectionBar(dl, cMin, cMax, s);
            if (_diffConfirmHovered) dl.AddRectFilled(cMin, cMax, Fade(White, 0.17f), 2f * s);
            var keysW = MeasureKeycap("Enter", s) + 4f * s + MeasurePadGlyph("A", s) + 12f * s;
            float lsz = Font.Value * s;
            float lw = Measure(_body, lsz, confirmLabel).X;
            float startX = (cMin.X + cMax.X) * 0.5f - (keysW + lw) * 0.5f;
            float kx = startX;
            kx += Keycap(dl, new Vector2(kx, midY), "Enter", s) + 4f * s;
            PadGlyph(dl, new Vector2(kx, midY), "A", s);
            TextBold(dl, _body, lsz, new Vector2(startX + keysW, top + (h - lsz) * 0.5f - 1f * s), White, confirmLabel, s);
        }
        else
        {
            dl.AddRectFilledMultiColor(cMin, cMax, Tint(Slate87, 224), Tint(Slate87, 224), Tint(Slate81, 224), Tint(Slate81, 224));
            dl.AddRect(cMin, cMax, Fade(Slate75, 220), 2f * s, ImDrawFlags.None, 1.2f * s);
            const string label = "Locked";
            float lsz = Font.Value * s;
            float lw = Measure(_body, lsz, label).X;
            float sx = (cMin.X + cMax.X) * 0.5f - (22f * s + lw) * 0.5f;
            DrawDiamond(dl, new Vector2(sx + 6f * s, midY), 6f * s, 7.5f * s, Fade(InkSoft, 0.85f), Fade(InkSoft, 0.9f), 1f * s);
            TextBold(dl, _body, lsz, new Vector2(sx + 22f * s, top + (h - lsz) * 0.5f - 1f * s), InkSoft, label, s);
        }

        // Cancel / Back button (always active)
        if (_diffCancelHovered)
            Glow(dl, (xMin + xMax) * 0.5f, cancelW * 0.55f, Fade(GoldBright, 0.22f), 16);
        dl.AddRectFilledMultiColor(xMin, xMax, Tint(Blue32, 228), Tint(Blue32, 228), Tint(Navy26, 236), Tint(Navy26, 236));
        dl.AddRect(xMin, xMax, _diffCancelHovered ? GoldBright : Fade(Slate87b, 0.7f), 2f * s, ImDrawFlags.None,
            _diffCancelHovered ? 1.8f * s : 1.2f * s);
        if (_diffCancelHovered) dl.AddRectFilled(xMin, xMax, Fade(White, 0.09f), 2f * s);
        var cKeysW = MeasureKeycap("Esc", s) + 4f * s + MeasurePadGlyph("B", s) + 10f * s;
        float csz = Font.Body * s;
        float clw = Measure(_body, csz, cancelLabel).X;
        float cStart = (xMin.X + xMax.X) * 0.5f - (cKeysW + clw) * 0.5f;
        float cx = cStart;
        cx += Keycap(dl, new Vector2(cx, midY), "Esc", s) + 4f * s;
        PadGlyph(dl, new Vector2(cx, midY), "B", s);
        TextBold(dl, _body, csz, new Vector2(cStart + cKeysW, top + (h - csz) * 0.5f - 1f * s), HudText, cancelLabel, s);
    }
}
