using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Paused menus in Relink's menu style: level-up draft (party-card layout), F4 briefing (party/gear screen), and the
/// Folca Legacy Shop (shop list + detail panel, built to take any number of catalog entries).
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private readonly List<(Vector4 Rect, int Row)> _shopRowRects = new(16);
    private readonly List<(Vector4 Rect, int Tab)> _shopTabRects = new(8);
    private readonly List<(Vector4 Rect, int Slot)> _briefingPartyTabRects = new(4);
    private readonly List<BriefingHoverItem> _briefingHoverItems = new(20);
    private Vector4 _shopBuyRect;
    private Vector4 _draftRerollRect;
    private bool _draftRerollHovered;
    private int _shopTabHovered = -1;
    private int _shopCategory;
    private int _shopScroll;
    private int _briefingRunePartySlot;
    private int _briefingPartyTabHovered = -1;
    private string? _briefingHoveredKey;
    internal string? PreviewBriefingHoverKey { get; set; }
    private Vector2 _briefingMousePos = new(-1f, -1f);

    private readonly record struct BriefingHoverItem(
        string Key,
        Vector4 Rect,
        SlotSummary? Slot,
        RuneSlotView? Rune,
        string OwnerName,
        SkillMasterySlotView? Mastery = null);

    // ---- level-up draft ----

    private void DrawDraft(ImDrawListPtr dl, Vector2 size, float s, HudState hud, bool drawPointer = true)
    {
        var cards = hud.Cards;
        var count = Math.Min(cards.Length, _cardRects.Length);
        _cardRectCount = count;
        _draftRerollRect = default;
        if (count == 0) return;

        var mouseReady = UpgradeRevealTiming.IsMouseReady(false, _offerAnimElapsed, count);
        var fade = Math.Clamp(_offerAnimElapsed / UpgradeRevealTiming.BackdropFadeSeconds, 0f, 1f);
        MenuBackdrop(dl, size, fade);
        var bounty = count == 1 && string.Equals(cards[0].Category, "Gold", StringComparison.OrdinalIgnoreCase);
        MenuHeader(dl, size, s, bounty ? "Skyfarer's Bounty" : "Level Up", bounty ? "Every blessing is at its limit. Take gold instead." : "Choose one blessing", fade);
        var remaining = (int)Math.Ceiling(Math.Clamp(hud.DurationSeconds - hud.ActiveSeconds, 0, Math.Max(0, hud.DurationSeconds)));
        InfoCapsule(dl, size.X - 48f * s, 30f * s, s,
        [
            ("LEVEL", $"{Math.Max(1, hud.Level)}"),
            ("REROLLS", $"{hud.Rerolls}"),
            ("GOLD", $"{hud.Gold:N0}"),
            ("TIME", $"{remaining / 60:00}:{remaining % 60:00}"),
        ], fade);

        var mid = size.X * 0.5f;
        var columns = count > 3 ? 3 : count;
        var rows = (count + columns - 1) / columns;
        var compact = rows > 1;
        (_draftCards, _draftCompact) = (cards, compact);
        var cardW = (compact ? 360f : 420f) * s;
        var cardH = (compact ? 350f : 566f) * s;
        var gapX = 36f * s;
        var gapY = 52f * s;
        cardW = Math.Min(cardW, (size.X * 0.92f - (columns - 1) * gapX) / columns);
        var gridTop = 166f * s;

        for (var index = 0; index < count; index++)
        {
            var row = index / columns;
            var col = index % columns;
            var rowCount = Math.Min(columns, count - row * columns);
            var rowLeft = mid - (cardW * rowCount + gapX * (rowCount - 1)) * 0.5f;
            var p = new Vector2(rowLeft + col * (cardW + gapX), gridTop + row * (cardH + gapY));
            var q = p + new Vector2(cardW, cardH);
            _cardRects[index] = new Vector4(p.X, p.Y, q.X, q.Y);

            var card = cards[index];
            var rung = ResolveCardRung(card);
            var lead = UpgradeRevealTiming.CardLeadAlpha(false, _offerAnimElapsed, index);
            if (lead <= 0.01f) continue;
            var progress = UpgradeRevealTiming.CardProgress(false, _offerAnimElapsed, index);
            UpgradeRevealTiming.EvaluateCardFlip(progress, out var scaleX, out var showFace, out var rise, out var shimmer);
            var riseY = rise * 40f * s;
            var cx = p.X + cardW * 0.5f;
            var half = Math.Max(2f * s, cardW * 0.5f * scaleX);
            var animP = new Vector2(cx - half, p.Y + riseY);
            var animQ = new Vector2(cx + half, q.Y + riseY);

            if (!showFace)
            {
                DrawCardBack(dl, animP, animQ, s, rung, lead, shimmer);
                continue;
            }

            var selected = (mouseReady && index == _combatHovered) ||
                           (_pendingCommand is { Action: HudAction.Select } pending && pending.Choice == index);
            var clipped = progress < 0.999f;
            if (clipped) dl.PushClipRect(animP - new Vector2(20f * s, 44f * s), animQ + new Vector2(20f * s, 20f * s), true);
            try { DrawDraftCard(dl, new Vector2(p.X, p.Y + riseY), new Vector2(q.X, q.Y + riseY), s, index, card, selected, compact); }
            finally { if (clipped) dl.PopClipRect(); }

            if (shimmer > 0.01f)
            {
                float u = Math.Clamp((progress - 0.45f) / 0.55f, 0f, 1f);
                var iconPos = new Vector2(cx, animP.Y + 90f * s);
                if (rung == CardRung.Transcendent)
                {
                    float pw = (animQ.X - animP.X) * 0.18f;
                    uint pClear = Fade(Slate95b, 0f);
                    uint pCore = Fade(Slate95b, 0.50f * shimmer);
                    QuadGradient(dl, new Vector2(cx - pw, animP.Y - 30f * s), new Vector2(cx, animP.Y - 30f * s),
                        new Vector2(cx, animQ.Y), new Vector2(cx - pw, animQ.Y), pClear, pCore, pCore, pClear);
                    QuadGradient(dl, new Vector2(cx, animP.Y - 30f * s), new Vector2(cx + pw, animP.Y - 30f * s),
                        new Vector2(cx + pw, animQ.Y), new Vector2(cx, animQ.Y), pCore, pClear, pClear, pCore);
                    dl.AddRectFilled(animP, animQ, Fade(Slate92, shimmer * 0.55f), 2f * s);
                    if (_ui is { } kit && kit.Ready("shop_gene_circle01_add"))
                    {
                        kit.Center(dl, "shop_gene_circle01_add", iconPos, (0.3f + 1.1f * EaseOutCubic(u)) * s, Fade(Blue79, 1f - u));
                        if (u > 0.15f)
                        {
                            float u2 = Math.Clamp((u - 0.15f) / 0.85f, 0f, 1f);
                            kit.Center(dl, "shop_gene_circle01_add", iconPos, (0.25f + 1.25f * EaseOutCubic(u2)) * s, Fade(White, (1f - u2) * 0.85f));
                        }
                    }
                    Vector2[] corners = [animP + new Vector2(12, 12) * s, new Vector2(animQ.X - 12f * s, animP.Y + 12f * s),
                        new Vector2(animP.X + 12f * s, animQ.Y - 12f * s), animQ - new Vector2(12, 12) * s];
                    foreach (var pt in corners)
                    {
                        if (_ui is { } sk && sk.Ready("cmn_win_effect02_add"))
                            sk.Center(dl, "cmn_win_effect02_add", pt, 0.9f * shimmer * s, Fade(White, shimmer));
                        else
                            DrawSparkle(dl, pt, 14f * shimmer * s, Tint(Slate92, 240), 0.6f);
                    }
                }
                else if (rung == CardRung.Union)
                {
                    dl.AddRectFilled(animP, animQ, Fade(Violet84, shimmer * 0.45f), 2f * s);
                    if (_ui is { } kit && kit.Ready("shop_gene_circle01_add"))
                        kit.Center(dl, "shop_gene_circle01_add", iconPos, (0.3f + 1.1f * EaseOutCubic(u)) * s, Fade(Violet76, 1f - u));
                    DrawSparkle(dl, animP + new Vector2(14, 14) * s, 15f * shimmer * s, GoldBright, 0.65f);
                    DrawSparkle(dl, new Vector2(animQ.X - 14f * s, animP.Y + 14f * s), 12f * shimmer * s, GoldBright, 0.55f);
                    DrawSparkle(dl, animQ - new Vector2(14, 14) * s, 14f * shimmer * s, Violet84, 0.6f);
                }
                else
                {
                    dl.AddRectFilled(animP, animQ, Fade(card.IsEvolution ? GoldBright : White, shimmer * 0.42f), 2f * s);
                    DrawSparkle(dl, animP + new Vector2(14, 14) * s, 14f * shimmer * s, Tint(White, 240), 0.6f);
                    DrawSparkle(dl, animQ - new Vector2(14, 14) * s, 11f * shimmer * s, card.IsEvolution ? GoldBright : CyanBright, 0.5f);
                }
            }
        }

        var gridBottom = gridTop + rows * cardH + (rows - 1) * gapY;
        var chipsTop = gridBottom + 26f * s;

        // Interactive cursor-hoverable & clickable Reroll button (replaces numpad-only reroll feel while keeping Num4).
        if (!bounty)
        {
            var canReroll = hud.Rerolls > 0 && hud.RerollAvailable;
            var btnW = 310f * s;
            var btnH = 46f * s;
            var bMin = new Vector2(mid - btnW * 0.5f, gridBottom + 18f * s);
            var bMax = bMin + new Vector2(btnW, btnH);
            _draftRerollRect = new Vector4(bMin.X, bMin.Y, bMax.X, bMax.Y);
            DrawDraftRerollButton(dl, bMin, bMax, s, hud.Rerolls, canReroll, mouseReady && _draftRerollHovered, fade);
            chipsTop = bMax.Y + 18f * s;
        }

        StatChips(dl, new Vector2(mid, chipsTop), s, hud, fade);

        if (!mouseReady)
        {
            var frac = UpgradeRevealTiming.RevealFraction(false, _offerAnimElapsed, count);
            LegendBar(dl, size, s, [new Prompt([], "Revealing blessings...", false)], fade);
            var barY = size.Y - 6f * s;
            dl.AddRectFilled(new Vector2(0, barY), new Vector2(size.X * frac, size.Y), Fade(Cyan, 0.8f));
        }
        else
        {
            var keys = count <= 1 ? new[] { "Num1" } : Enumerable.Range(1, Math.Min(count, 3)).Select(i => $"Num{i}").ToArray();
            var canReroll = !bounty && hud.Rerolls > 0 && hud.RerollAvailable;
            var prompts = new List<Prompt>
            {
                new(["Click"], "Choose Blessing"),
                new(keys, "Quick Select"),
            };
            if (!bounty)
                prompts.Add(new(["Click", "Num4"], $"Reroll ({hud.Rerolls})", canReroll));
            prompts.Add(new(["F4"], "Loadout"));
            LegendBar(dl, size, s, prompts);
        }

        if (drawPointer)
        {
            var mouse = ReadMouseInDisplaySpace(size);
            if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
                Pointer(dl, mouse, s, mouseReady ? 1f : 0.35f);
        }
    }

    private void DrawDraftRerollButton(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, int rerolls, bool enabled, bool hovered, float alpha)
    {
        var h = max.Y - min.Y;
        var midY = min.Y + h * 0.5f;
        if (enabled && hovered)
        {
            Glow(dl, (min + max) * 0.5f, (max.X - min.X) * 0.56f, Fade(CyanBright, 0.35f * alpha), 20);
            SelectionBar(dl, min, max, s);
            dl.AddRectFilled(min, max, Fade(White, 0.14f * alpha), 2f * s);
        }
        else if (enabled)
        {
            dl.AddRectFilledMultiColor(min, max,
                Fade(Tint(Blue32, 232), alpha), Fade(Tint(Blue37, 232), alpha),
                Fade(Tint(Blue27, 240), alpha), Fade(Tint(Blue27, 240), alpha));
            dl.AddRect(min, max, Fade(CyanBright, 0.65f * alpha), 2f * s, ImDrawFlags.None, 1.3f * s);
            dl.AddLine(min + new Vector2(10f * s, 2f * s), new Vector2(max.X - 10f * s, min.Y + 2f * s), Fade(White, 0.25f * alpha), 1f * s);
        }
        else
        {
            dl.AddRectFilledMultiColor(min, max,
                Fade(Tint(Slate87, 170), alpha), Fade(Tint(Slate87, 170), alpha),
                Fade(Tint(Slate81, 180), alpha), Fade(Tint(Slate81, 180), alpha));
            dl.AddRect(min, max, Fade(Tint(Slate75, 180), alpha), 2f * s, ImDrawFlags.None, 1f * s);
        }

        var label = enabled ? $"Reroll Blessings  ({rerolls})"
            : rerolls <= 0 ? "No Rerolls Remaining"
            : "All Choices Shown";
        var lsz = Font.Value * s;
        var lw = Measure(_body, lsz, label).X;
        var keyW = enabled ? MeasureKeycap("Num4", s) + 12f * s : 0f;
        var diamW = enabled ? 18f * s : 0f;
        var startX = (min.X + max.X) * 0.5f - (diamW + lw + keyW) * 0.5f;
        if (enabled)
            DrawDiamond(dl, new Vector2(startX + 5f * s, midY), 5f * s, 5f * s, hovered ? GoldBright : CyanBright, Tint(White, 220), 1f * s);
        TextBold(dl, _body, lsz, new Vector2(startX + diamW, min.Y + (h - lsz) * 0.5f - 1f * s),
            enabled ? Fade(White, alpha) : Fade(InkSoft, alpha), label, s * 0.8f);
        if (enabled)
            Keycap(dl, new Vector2(startX + diamW + lw + 12f * s, midY), "Num4", s);
    }

    private void DrawDraftCard(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, int index, UpgradeCard card, bool selected, bool compact)
    {
        var w = q.X - p.X;
        var h = q.Y - p.Y;
        var cx = p.X + w * 0.5f;
        var evolution = card.IsEvolution;
        var bounty = string.Equals(card.Category, "Gold", StringComparison.OrdinalIgnoreCase);
        var rung = ResolveCardRung(card);
        var st = StyleFor(rung, selected);
        var isMythic = rung is CardRung.Union or CardRung.Transcendent;
        var gold = rung == CardRung.Evolution;
        var accent = AccentFor(card.Title);

        // 1. Standing / hover outer aura for Union and Transcendent Showcase cards.
        if (isMythic)
        {
            if (selected)
            {
                bool trans = rung == CardRung.Transcendent;
                float[] pads = trans ? [6f, 11f, 17f] : [6f, 10f, 15f];
                float[] alphas = trans ? [0.34f, 0.18f, 0.09f] : [0.30f, 0.16f, 0.08f];
                for (int a = 0; a < 3; a++)
                    dl.AddRect(p - new Vector2(pads[a] * s), q + new Vector2(pads[a] * s), Fade(st.AuraCol, alphas[a]), 6f * s, ImDrawFlags.None, 3.2f * s);
            }
            else if (rung == CardRung.Transcendent)
            {
                dl.AddRect(p - new Vector2(6f * s), q + new Vector2(6f * s), Fade(st.AuraCol, 0.10f), 6f * s, ImDrawFlags.None, 3.0f * s);
                dl.AddRect(p - new Vector2(11f * s), q + new Vector2(11f * s), Fade(st.AuraCol, 0.05f), 7f * s, ImDrawFlags.None, 2.5f * s);
            }
        }

        // 2. Frost surface, aurora band (Transcendent), metal rim, frame01 & frame02 inner bevel.
        FrostPanel(dl, p, q, s, rung, selected);

        // 3. Damask watermark — clipped above the stat table so it never cuts through metric rows.
        if ((st.Damask & 0xFF000000u) != 0)
        {
            float damaskClipY = compact ? p.Y + h * 0.58f : p.Y + 325f * s;
            dl.PushClipRect(p + new Vector2(4f * s), new Vector2(q.X - 4f * s, Math.Min(q.Y - 4f * s, damaskClipY)), true);
            try
            {
                DrawDamask(dl, new Vector2(cx, p.Y + h * 0.44f), w * 0.86f, h * 0.76f, st.Damask, 1.6f * s);
            }
            finally { dl.PopClipRect(); }
        }

        // 4. Foil sheen (Union / Transcendent).
        if (isMythic)
            DrawFoilSheen(dl, p, q, s, rung, selected);

        // 5. Hover outer rims + ornate / filigree corners.
        if (selected && (st.SelOuterRim & 0xFF000000u) != 0)
        {
            dl.AddRect(p - new Vector2(3f * s), q + new Vector2(3f * s), st.SelOuterRim, 4f * s, ImDrawFlags.None, 3f * s);
            if ((st.SelGoldRim & 0xFF000000u) != 0)
                dl.AddRect(p - new Vector2(5f * s), q + new Vector2(5f * s), st.SelGoldRim, 5f * s, ImDrawFlags.None, 1f * s);
        }
        if (isMythic)
            DrawFiligreeCorners(dl, p, q, s, rung, selected);
        else
            DrawOrnateFrame(dl, p, q, 0, gold ? Fade(InkGold, 0.75f) : selected ? Tint(White, 220) : Fade(InkFaint, 0.8f), s, 6f, 30f);

        if (card.IsOvercharged && !evolution)
        {
            // Shimmering cyan-gold foil: +1 rank on upgrades, +25% Gold on Skyfarer's Bounty.
            var shim = 0.5f + 0.5f * MathF.Sin(_animTime * 3.4f + index * 0.9f);
            var foil = Lerp(CyanBright, GoldBright, shim);
            var inner0 = p + new Vector2(5f * s);
            var inner1 = q - new Vector2(5f * s);
            dl.AddRect(inner0, inner1, Fade(foil, 0.90f), 4f * s, ImDrawFlags.None, 2.0f * s);
            DrawDiamond(dl, inner0, 4.5f * s, 4.5f * s, foil, Tint(White, 220), 0.9f * s);
            DrawDiamond(dl, new Vector2(inner1.X, inner0.Y), 4.5f * s, 4.5f * s, foil, Tint(White, 220), 0.9f * s);
            DrawDiamond(dl, new Vector2(inner0.X, inner1.Y), 4.5f * s, 4.5f * s, foil, Tint(White, 220), 0.9f * s);
            DrawDiamond(dl, inner1, 4.5f * s, 4.5f * s, foil, Tint(White, 220), 0.9f * s);
            var tag = bounty ? "OVERCHARGED  +25%" : "OVERCHARGED  +1";
            var tagW = MeasureHexTag(tag, s);
            HexTag(dl, new Vector2(q.X - tagW - 10f * s, p.Y + 10f * s), tag, s,
                Sky60, Amber68, Amber94, Slate98);
        }

        // 6. Ribbon plate & Union/Transcendent crown above the card.
        var ribbon = rung switch
        {
            CardRung.Transcendent => "TRANSCENDENT UNION",
            CardRung.Union => card.Rank <= 1 ? "UNION" : "UNION  ·  RANK UP",
            _ => card.Category.ToUpperInvariant() switch
            {
                "NEW ATTACK" => "NEW ATTACK",
                "ATTACK" => "ATTACK  ·  RANK UP",
                "NEW PASSIVE" => "NEW PASSIVE",
                "PASSIVE" => "PASSIVE  ·  RANK UP",
                "EVOLUTION" => "EVOLUTION",
                "GOLD" => "BOUNTY",
                var other => other,
            }
        };
        var ribbonCentre = new Vector2(cx, p.Y - 24f * s);
        var ribbonW = Math.Min(w * 0.84f, 290f * s);
        var ribbonH = 25f * s;
        RibbonPlate(dl, ribbonCentre, ribbonW, ribbonH, ribbon, s, st.RibbonText, st.RibbonRim, lit: st.RibbonLit, hovered: selected);
        if (isMythic)
            DrawUnionCrown(dl, ribbonCentre, ribbonH, s, rung, selected);

        Keycap(dl, new Vector2(p.X + 14f * s, p.Y + 24f * s), $"Num{index + 1}", s);

        if (compact)
        {
            var iconC = new Vector2(p.X + 64f * s, p.Y + 94f * s);
            if (isMythic)
            {
                DrawUnionCrestBack(dl, iconC, s, rung, selected, laurelScale: 0.28f);
                Icon(dl, card.Title, iconC - new Vector2(38f * s), 76f * s, accent);
                DrawUnionOrbitMotes(dl, iconC, s, rung, frontPass: true);
            }
            else
            {
                Glow(dl, iconC, 56f * s, Fade(accent, 0.45f), 24);
                Icon(dl, card.Title, iconC - new Vector2(38f * s), 76f * s, accent);
            }
            var tx = p.X + 118f * s;
            var tsz = Math.Min(Font.Head24 * s, Font.Head24 * s * (w - 138f * s) / Math.Max(1f, Measure(_body, Font.Head24 * s, card.Title).X));
            TextBold(dl, _body, tsz, new Vector2(tx, p.Y + 64f * s), st.InkTitle, card.Title, s);
            DrawCardRank(dl, new Vector2(tx + 60f * s, p.Y + 108f * s), s, card, rung, st);
            var nextY = Paragraph(dl, _body, Font.Label * s, new Vector2(p.X + 22f * s, p.Y + 146f * s), w - 44f * s, st.InkBody, card.Description, 1.25f, 2);
            if (card.Stats is { Length: > 0 } cStats)
                DrawDraftStatTable(dl, p.X + 20f * s, q.X - 20f * s, nextY + 6f * s, q.Y - 14f * s, s, cStats, rung, st);
            return;
        }

        // 7. Crest back layer -> Icon -> Front orbiting motes.
        var ic = new Vector2(cx, p.Y + 90f * s);
        if (isMythic)
        {
            DrawUnionCrestBack(dl, ic, s, rung, selected, laurelScale: 0.36f);
            Icon(dl, card.Title, ic - new Vector2(45f * s), 90f * s, accent);
            DrawUnionOrbitMotes(dl, ic, s, rung, frontPass: true);
        }
        else
        {
            Glow(dl, ic, 76f * s, Fade(accent, selected ? 0.6f : 0.42f), 26);
            dl.AddCircle(ic, 56f * s, Fade(gold ? InkGold : InkFaint, 0.45f), 44, 1f * s);
            DrawDiamond(dl, ic, 64f * s, 64f * s, 0, Fade(gold ? InkGold : InkFaint, 0.3f), 1f * s);
            Icon(dl, card.Title, ic - new Vector2(45f * s), 90f * s, accent);
            if (evolution) DrawSparkle(dl, ic + new Vector2(44f * s, -44f * s), (9f + 2.5f * MathF.Sin(_animTime * 4f)) * s, GoldBright, 0.6f);
        }

        // 8. Title, divider, rank pips, dynamic line-budget description, stat table & footer pill.
        var tsize = Math.Min(Font.Head26 * s, Font.Head26 * s * (w - 44f * s) / Math.Max(1f, Measure(_body, Font.Head26 * s, card.Title).X));
        var tw = Measure(_body, tsize, card.Title).X;
        TextBold(dl, _body, tsize, new Vector2(cx - tw * 0.5f, p.Y + 158f * s), st.InkTitle, card.Title, s);
        DrawChevronRule(dl, p.X + 24f * s, q.X - 24f * s, p.Y + 196f * s, Fade(isMythic ? st.InkAccent : gold ? InkGold : InkFaint, 0.8f), s);
        DrawCardRank(dl, new Vector2(cx, p.Y + 216f * s), s, card, rung, st);

        var footerTop = q.Y - 40f * s;
        var lineH = 15.5f * s * 1.24f;
        var statCount = card.Stats?.Length ?? 0;
        var tableH = statCount > 0 ? Math.Min(statCount, 5) * 31f * s + 16f * s : 0f;
        var descMaxLines = Math.Clamp((int)((footerTop - 16f * s - tableH - (p.Y + 250f * s)) / lineH), 2, 4);
        var descBottom = Paragraph(dl, _body, Font.Label * s, new Vector2(p.X + 24f * s, p.Y + 250f * s), w - 48f * s, st.InkBody, card.Description, 1.24f, descMaxLines);
        if (card.Stats is { Length: > 0 } stats)
        {
            DrawDraftStatTable(dl, p.X + 20f * s, q.X - 20f * s, descBottom + 10f * s, footerTop - 6f * s, s, stats, rung, st);
        }

        if (!string.IsNullOrWhiteSpace(card.Footnote))
        {
            var fsz = Font.Caption * s;
            var fit = FitText(_small, fsz, card.Footnote, w - 48f * s);
            var fw = Measure(_small, fsz, fit).X;
            var pillMin = new Vector2(p.X + 20f * s, footerTop);
            var pillMax = new Vector2(q.X - 20f * s, q.Y - 12f * s);
            dl.AddRectFilledMultiColor(pillMin, pillMax, st.PillL, st.PillR, st.PillR, st.PillL);
            dl.AddRect(pillMin, pillMax, st.PillRim, 3f * s, ImDrawFlags.None, 1f * s);
            if ((st.PillInnerRim & 0xFF000000u) != 0)
                dl.AddRect(pillMin + new Vector2(1.5f * s), pillMax - new Vector2(1.5f * s), st.PillInnerRim, 2f * s, ImDrawFlags.None, 1f * s);
            Text(dl, _small, fsz, new Vector2(cx - fw * 0.5f, pillMin.Y + (pillMax.Y - pillMin.Y - fsz) * 0.5f - 0.5f * s),
                st.PillInk, fit);
        }
        else if (selected)
        {
            var hint = "CLICK TO SELECT";
            var hsz = Font.Caption * s;
            var hw = MeasureSpaced(_small, hsz, hint, 1.8f * s);
            TextSpaced(dl, _small, hsz, new Vector2(cx - hw * 0.5f, q.Y - 28f * s), st.InkAccent, hint, 1.8f * s);
        }
    }

    /// <summary>Frosted inset stat breakdown showing exact before -> after numbers on a level-up card.</summary>
    private void DrawDraftStatTable(ImDrawListPtr dl, float x0, float x1, float y0, float yMax, float s, ShopEffectLine[] stats, CardRung rung, RungStyle st)
    {
        var rowH = 31f * s;
        var padY = 8f * s;
        var maxRows = Math.Min(stats.Length, Math.Max(1, (int)((yMax - y0 - padY * 2f) / rowH)));
        var boxH = maxRows * rowH + padY * 2f;
        var min = new Vector2(x0, y0);
        var max = new Vector2(x1, Math.Min(yMax, y0 + boxH));

        dl.AddRectFilledMultiColor(min, max, st.TableTop, st.TableTop, st.TableBot, st.TableBot);
        dl.AddRect(min, max, st.TableRim, 3f * s, ImDrawFlags.None, 1f * s);

        var ix0 = x0 + 12f * s;
        var ix1 = x1 - 12f * s;
        var y = y0 + padY;
        for (int i = 0; i < maxRows; i++)
        {
            var line = stats[i];
            var cy = y + rowH * 0.5f;
            var lsz = Font.Label * s;
            var vsz = Font.Label * s;
            var curSz = Font.Caption * s;
            bool specialTransRow = rung == CardRung.Transcendent &&
                (string.Equals(line.Label, "Transcendent", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(line.Label, "Beam", StringComparison.OrdinalIgnoreCase));
            var rowAccent = specialTransRow ? InkGold : st.InkAccent;
            var bulletCol = specialTransRow ? InkGold : st.Bullet;
            DrawDiamond(dl, new Vector2(ix0 + 4f * s, cy), 3.2f * s, 3.2f * s, bulletCol);
            Text(dl, _body, lsz, new Vector2(ix0 + 14f * s, cy - lsz * 0.5f - 0.5f * s), st.InkBody, line.Label);

            bool unchanged = string.Equals(line.Current, line.Next, StringComparison.Ordinal) ||
                             string.Equals(line.Current, "—", StringComparison.Ordinal) ||
                             string.Equals(line.Current, "New", StringComparison.Ordinal);
            var nextCol = unchanged && string.Equals(line.Current, line.Next, StringComparison.Ordinal) ? st.InkTitle : rowAccent;
            var nw = Measure(_body, vsz, line.Next).X;
            TextBold(dl, _body, vsz, new Vector2(ix1 - nw, cy - vsz * 0.5f - 1f * s), nextCol, line.Next, s * 0.65f);
            var right = ix1 - nw - 8f * s;

            if (!unchanged)
            {
                var arrowTip = new Vector2(right, cy);
                dl.AddTriangleFilled(arrowTip, arrowTip + new Vector2(-6f * s, -4f * s), arrowTip + new Vector2(-6f * s, 4f * s), rowAccent);
                right -= 12f * s;
                var cw = Measure(_body, curSz, line.Current).X;
                Text(dl, _body, curSz, new Vector2(right - cw, cy - curSz * 0.5f - 0.5f * s), st.InkCaption, line.Current);
                right -= cw + 8f * s;
            }

            var dotsFrom = ix0 + 14f * s + Measure(_body, lsz, line.Label).X + 8f * s;
            for (var x = dotsFrom; x < right - 2f * s; x += 5.5f * s)
                dl.AddCircleFilled(new Vector2(x, cy + 2f * s), 0.8f * s, Fade(st.InkCaption, 0.7f), 4);

            y += rowH;
        }
    }

    /// <summary>Rank pips (owned ranks filled, the rank this card grants glowing) and a caption under them.</summary>
    private void DrawCardRank(ImDrawListPtr dl, Vector2 centre, float s, UpgradeCard card, CardRung rung, RungStyle st)
    {
        if (string.Equals(card.Category, "Gold", StringComparison.OrdinalIgnoreCase))
        {
            Coin(dl, centre, 11f * s, s);
            return;
        }
        var max = card.MaxRank > 0 ? card.MaxRank : Progression.SpellMaxRank;
        string caption;
        if (rung == CardRung.Transcendent)
        {
            RankPips(dl, centre, max, max, -1, 4.5f * s, s, Blue51, Fade(st.InkCaption, 0.85f), Blue84);
            caption = "MAX RANK  ·  TRANSCENDS";
        }
        else if (card.IsEvolution)
        {
            RankPips(dl, centre, max, max, -1, 4.5f * s, s, InkGold, InkFaint, GoldBright);
            caption = "MAX RANK  ·  EVOLVES";
        }
        else if (rung == CardRung.Union)
        {
            var rank = Math.Clamp(card.Rank, 1, max);
            int before = card.IsOvercharged ? Math.Max(0, rank - 2) : rank - 1;
            RankPips(dl, centre, max, before, before, 4.5f * s, s, Violet48, Fade(Violet61, 0.65f), Violet76);
            caption = rank == 1 ? "UNION  ·  NEW" : $"RANK {before}  >  {rank}  OF {max}";
        }
        else
        {
            var rank = Math.Clamp(card.Rank, 1, max);
            int before = card.IsOvercharged ? Math.Max(0, rank - 2) : rank - 1;
            RankPips(dl, centre, max, before, before, 4.5f * s, s, Ink, Fade(InkFaint, 0.9f), Cyan);
            caption = before == 0 && card.IsOvercharged
                ? $"NEW  ·  0 > {rank}  OF {max}"
                : rank == 1
                    ? "NEW"
                    : $"RANK {before}  >  {rank}  OF {max}";
        }
        var csz = Font.Caption * s;
        var cw = MeasureSpaced(_small, csz, caption, 1.6f * s);
        uint capCol = rung is CardRung.Union or CardRung.Transcendent ? st.InkAccent : rung == CardRung.Evolution ? InkGold : card.Rank == 1 ? InkCyan : InkSoft;
        TextSpaced(dl, _small, csz, new Vector2(centre.X - cw * 0.5f, centre.Y + 12f * s), capCol, caption, 1.6f * s);
    }

    private static readonly (float X, float Y)[] TranscendentBackStars =
    [
        (0.16f, 0.12f), (0.82f, 0.14f), (0.30f, 0.22f), (0.72f, 0.25f),
        (0.14f, 0.36f), (0.86f, 0.39f), (0.22f, 0.54f), (0.78f, 0.58f),
        (0.15f, 0.72f), (0.84f, 0.70f), (0.34f, 0.80f), (0.68f, 0.82f),
        (0.24f, 0.90f), (0.76f, 0.91f),
    ];

    private void DrawCardBack(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, CardRung rung, float alpha, float shimmer)
    {
        var w = q.X - p.X;
        var h = q.Y - p.Y;
        var c = (p + q) * 0.5f;
        bool evolved = rung == CardRung.Evolution;
        dl.AddRectFilled(p + new Vector2(0, 6) * s, q + new Vector2(0, 10) * s, Fade(Tint(Navy18, 90), alpha), 3f * s);

        if (rung == CardRung.Transcendent)
        {
            var midY = p.Y + h * 0.5f;
            dl.AddRectFilledMultiColor(p, new Vector2(q.X, midY),
                Fade(Tint(Blue51, 248), alpha), Fade(Tint(Blue51, 248), alpha),
                Fade(Tint(Blue34, 248), alpha), Fade(Tint(Blue34, 248), alpha));
            dl.AddRectFilledMultiColor(new Vector2(p.X, midY), q,
                Fade(Tint(Blue34, 248), alpha), Fade(Tint(Blue34, 248), alpha),
                Fade(Tint(Blue22, 250), alpha), Fade(Tint(Blue22, 250), alpha));
        }
        else if (rung == CardRung.Union)
        {
            dl.AddRectFilledMultiColor(p, q,
                Fade(Tint(Violet42, 246), alpha), Fade(Tint(Violet42, 246), alpha),
                Fade(Tint(Violet27, 248), alpha), Fade(Tint(Violet27, 248), alpha));
        }
        else
        {
            var top = evolved ? Tint(Amber60, 246) : Tint(Blue43, 246);
            var bot = evolved ? Tint(Amber42, 248) : Tint(Blue27, 248);
            dl.AddRectFilledMultiColor(p, q, Fade(top, alpha), Fade(top, alpha), Fade(bot, alpha), Fade(bot, alpha));
        }

        dl.PushClipRect(p, q, true);
        try
        {
            if (w > 18f * s)
            {
                if (rung == CardRung.Transcendent)
                {
                    DrawDamask(dl, c, Math.Min(w * 0.9f, 320f * s), h * 0.8f, Fade(Tint(Blue89, 65), alpha), 1.5f * s);
                    for (int i = 0; i < TranscendentBackStars.Length; i++)
                    {
                        var (sx, sy) = TranscendentBackStars[i];
                        float tw = 0.4f + 0.6f * (0.5f + 0.5f * MathF.Sin(_animTime * 3f + i));
                        dl.AddCircleFilled(new Vector2(p.X + w * sx, p.Y + h * sy), (1.8f + 1.0f * tw) * s, Fade(Slate95b, alpha * tw), 6);
                    }
                    float scaleX = Math.Clamp(w / (420f * s), 0.1f, 1f);
                    if (_ui is { } kit && kit.Ready("shop_gene_circle01_add"))
                        kit.Center(dl, "shop_gene_circle01_add", c, 0.36f * scaleX * s, Fade(Blue79, 0.55f * alpha));
                    if (_ui is { } lk && lk.Ready("rslt_cmn_icon_sss01_bg01"))
                        lk.Center(dl, "rslt_cmn_icon_sss01_bg01", c, 0.30f * scaleX * s, Fade(White, alpha));
                    else
                        DrawDiamond(dl, c, Math.Min(w * 0.3f, 60f * s), Math.Min(w * 0.3f, 60f * s), Fade(Tint(Blue89, 45), alpha), Fade(Slate97, 0.9f * alpha), 1.5f * s);
                }
                else if (rung == CardRung.Union)
                {
                    DrawDamask(dl, c, Math.Min(w * 0.9f, 320f * s), h * 0.8f, Fade(Tint(Amber92, 70), alpha), 1.5f * s);
                    float scaleX = Math.Clamp(w / (420f * s), 0.1f, 1f);
                    if (_ui is { } lk && lk.Ready("rslt_cmn_icon_ss01_bg01"))
                        lk.Center(dl, "rslt_cmn_icon_ss01_bg01", c, 0.30f * scaleX * s, Fade(White, alpha));
                    else
                        DrawDiamond(dl, c, Math.Min(w * 0.3f, 60f * s), Math.Min(w * 0.3f, 60f * s), Fade(Tint(Violet78, 40), alpha), Fade(GoldBright, 0.88f * alpha), 1.5f * s);
                }
                else
                {
                    DrawDamask(dl, c, Math.Min(w * 0.9f, 320f * s), h * 0.8f, Fade(Tint(White, 70), alpha), 1.5f * s);
                    var r = Math.Min(w * 0.3f, 60f * s);
                    DrawDiamond(dl, c, r, r, Fade(Tint(White, 30), alpha), Fade(evolved ? GoldBright : CyanBright, 0.85f * alpha), 1.5f * s);
                    DrawSparkle(dl, c, Math.Min(w * 0.16f, 24f * s), Fade(White, alpha), 0.45f);
                }
            }
        }
        finally { dl.PopClipRect(); }

        if (rung == CardRung.Transcendent)
        {
            DrawOrnateFrame(dl, p, q, Fade(Slate97, (0.8f + 0.2f * shimmer) * alpha), Fade(Tint(White, 230), alpha), s, 6f, 28f);
            if (w > 90f * s) DrawFiligreeCorners(dl, p, q, s, rung, selected: false);
        }
        else if (rung == CardRung.Union)
        {
            DrawOrnateFrame(dl, p, q, Fade(GoldBright, (0.75f + 0.25f * shimmer) * alpha), Fade(Tint(Amber92, 225), alpha), s, 6f, 28f);
            if (w > 90f * s) DrawFiligreeCorners(dl, p, q, s, rung, selected: false);
        }
        else
        {
            DrawOrnateFrame(dl, p, q, Fade(evolved ? GoldBright : CyanBright, (0.7f + 0.3f * shimmer) * alpha), Fade(Tint(White, 200), alpha), s, 6f, 28f);
        }
        if (shimmer > 0.01f) dl.AddRectFilled(p, q, Fade(White, shimmer * 0.3f * alpha), 2f * s);
    }

    /// <summary>Frosted strip of the run's current Survivor stats, centred under the cards.</summary>
    private void StatChips(ImDrawListPtr dl, Vector2 centreTop, float s, HudState hud, float alpha)
    {
        var party = hud.PartyStats;
        var crit = hud.BuildStats.CritRate > 0 ? $"{hud.BuildStats.CritRate:0}%" : $"+{party.CritRateBonus:0}%";
        (string Label, string Value)[] chips =
        [
            ("ATK", $"+{party.MightBonus * 100f:0}%"),
            ("DMG CAP", $"+{party.DamageCapBonus:0}%"),
            ("COOLDOWN", $"-{MathF.Max(0f, (1f - hud.SpellCooldownScale) * 100f):0}%"),
            ("AREA", $"+{MathF.Max(0f, (hud.SpellAreaScale - 1f) * 100f):0}%"),
            ("STRIKES", $"+{hud.SpellBonusAmount}"),
            ("MULTICAST", $"{party.MulticastChanceBonus:0}%"),
            ("PICKUP", $"{hud.PickupRadius:0.0} m"),
            ("LUCK", $"+{MathF.Max(0f, (hud.Luck - 1f) * 100f):0}%"),
            ("CRIT", crit),
        ];
        var lsz = Font.Caption * s;
        var vsz = Font.Body * s;
        var pad = 18f * s;
        var widths = chips.Select(c => Math.Max(MeasureSpaced(_small, lsz, c.Label, 1.4f * s), Measure(_body, vsz, c.Value).X)).ToArray();
        var total = widths.Sum() + pad * 2f * chips.Length;
        var h = 50f * s;
        var min = new Vector2(centreTop.X - total * 0.5f, centreTop.Y);
        var max = min + new Vector2(total, h);
        dl.AddRectFilledMultiColor(min, max, Fade(Tint(Gray98, 200), alpha), Fade(Tint(Gray98, 200), alpha), Fade(Tint(Slate95, 210), alpha), Fade(Tint(Slate95, 210), alpha));
        dl.AddRect(min, max, Fade(Tint(Slate81, 200), alpha), 2f * s, ImDrawFlags.None, 1f * s);
        var x = min.X;
        for (int i = 0; i < chips.Length; i++)
        {
            var cw = widths[i] + pad * 2f;
            var ccx = x + cw * 0.5f;
            var lw = MeasureSpaced(_small, lsz, chips[i].Label, 1.4f * s);
            TextSpaced(dl, _small, lsz, new Vector2(ccx - lw * 0.5f, min.Y + 7f * s), Fade(InkFaint, alpha), chips[i].Label, 1.4f * s);
            var vw = Measure(_body, vsz, chips[i].Value).X;
            TextBold(dl, _body, vsz, new Vector2(ccx - vw * 0.5f, min.Y + 22f * s), Fade(Ink, alpha), chips[i].Value, s * 0.7f);
            if (i > 0) dl.AddLine(new Vector2(x, min.Y + 10f * s), new Vector2(x, max.Y - 10f * s), Fade(Tint(Slate81, 200), alpha), 1f * s);
            x += cw;
        }
    }

    // ---- F4 briefing (pause) ----

    private void DrawBriefing(ImDrawListPtr dl, Vector2 size, float s, HudState hud)
    {
        _briefingPartyTabRects.Clear();
        _briefingHoverItems.Clear();

        DrawF4Header(dl, size, s, "Run Briefing",
            hud.Cards.Length > 0 ? "Inspect your loadout before choosing a blessing." : "Inspect your loadout and party bonuses.",
            hud.Cards.Length > 0 ? "LEVEL UP" : "PAUSED");
        int elapsed = (int)Math.Floor(Math.Max(0, hud.ActiveSeconds));
        int dur = Math.Max(1, hud.DurationSeconds);
        InfoCapsule(dl, size.X - 48f * s, 30f * s, s,
        [
            ("TIME", F4Time(elapsed)),
            ("LEVEL", $"{Math.Max(1, hud.Level)}"),
            ("KO", $"{hud.Defeated:N0}"),
            ("GOLD", $"{hud.Gold:N0}"),
            ("PARTY", hud.PartyCount > 1 ? $"{hud.PartyCount}" : "Solo"),
        ]);

        var top = 122f * s;
        var leftX = 64f * s;
        var leftW = Math.Min(820f * s, size.X * 0.46f);
        var attacks = hud.AttackSlots ?? [];
        var passives = hud.PassiveSlots ?? [];
        var activeHoverKey = _briefingHoveredKey ?? PreviewBriefingHoverKey;
        var y = SectionTab(dl, new Vector2(leftX, top), "Attacks", leftX + leftW, s, $"{attacks.Length} / {SlotRowCapacity}");
        var rowH = Math.Min(60f * s, (size.Y - 516f * s) / (SlotRowCapacity * 2));
        for (int i = 0; i < SlotRowCapacity; i++)
        {
            var slot = i < attacks.Length ? attacks[i] : null;
            string key = $"atk:{i}";
            bool hovered = slot is not null && activeHoverKey == key;
            var rect = new Vector4(leftX, y, leftX + leftW, y + rowH - 3f * s);
            if (slot is not null)
                _briefingHoverItems.Add(new BriefingHoverItem(key, rect, slot, null, string.Empty));
            BriefingSlotRow(dl, new Vector2(leftX, y), leftW, rowH - 3f * s, s, slot, isAttack: true, hovered);
            y += rowH;
        }
        y += 8f * s;
        y = SectionTab(dl, new Vector2(leftX, y), "Passives", leftX + leftW, s, $"{passives.Length} / {SlotRowCapacity}");
        for (int i = 0; i < SlotRowCapacity; i++)
        {
            var slot = i < passives.Length ? passives[i] : null;
            string key = $"pas:{i}";
            bool hovered = slot is not null && activeHoverKey == key;
            var rect = new Vector4(leftX, y, leftX + leftW, y + rowH - 3f * s);
            if (slot is not null)
                _briefingHoverItems.Add(new BriefingHoverItem(key, rect, slot, null, string.Empty));
            BriefingSlotRow(dl, new Vector2(leftX, y), leftW, rowH - 3f * s, s, slot, isAttack: false, hovered);
            y += rowH;
        }

        // ---- Party Runes & Skill Masteries section ----
        y += 8f * s;
        var partyRunes = hud.PartyRunes ?? [];
        var partyMasteries = hud.PartyMasteries ?? [];
        int totalRunes = partyRunes.Sum(m => m.EquippedCount);
        int totalMasteries = partyMasteries.Sum(m => m.EquippedCount);
        int partyLen = Math.Max(partyRunes.Length, partyMasteries.Length);
        _briefingRunePartySlot = partyLen > 0 ? Math.Clamp(_briefingRunePartySlot, 0, partyLen - 1) : 0;
        var activeMember = _briefingRunePartySlot < partyRunes.Length
            ? partyRunes[_briefingRunePartySlot]
            : new PartyMemberRunesView(0, "Leader", 0, RuneCatalog.MaxSlotsPerMember, []);
        var activeMasteryMember = _briefingRunePartySlot < partyMasteries.Length
            ? partyMasteries[_briefingRunePartySlot]
            : new PartyMemberMasteriesView(
                0, activeMember.Name, 0, HeroMasteryKit.Skyfarer, "Skyfarer", "Astral", string.Empty,
                0, SkillMasteryCatalog.MaxSlotsPerMember, 0, SkillMasteryCatalog.MaxTotalRankPerMember, []);
        y = SectionTab(dl, new Vector2(leftX, y), "Runes & Masteries", leftX + leftW, s,
            FitText(_body, Font.Body * s, $"{activeMasteryMember.HeroTitle}  ·  {activeMember.EquippedCount} runes  ·  {activeMasteryMember.EquippedCount} masteries", leftW - 265f * s));

        if (partyLen > 0)
        {
            var tx = leftX;
            var ty = y + 2f * s;
            if (partyLen > 1)
                tx += Keycap(dl, new Vector2(tx, ty + 12f * s), "<", s) + 8f * s;
            float tabWidth = (leftW - (partyLen > 1 ? 70f * s : 0) - (partyLen - 1) * 4f * s) / partyLen;
            for (int m = 0; m < partyLen; m++)
            {
                string mName = m < partyRunes.Length ? partyRunes[m].Name : partyMasteries[m].Name;
                var fsz = Font.Label * s;
                var lw = Math.Min(tabWidth, 200f * s);
                var label = FitText(_body, fsz, mName, lw - 24f * s);
                var tmin = new Vector2(tx, ty);
                var tmax = new Vector2(tx + lw, ty + 27f * s);
                bool active = m == _briefingRunePartySlot;
                if (active)
                {
                    dl.AddQuadFilled(tmin + new Vector2(8f * s, 0), new Vector2(tmax.X, tmin.Y), new Vector2(tmax.X - 8f * s, tmax.Y), new Vector2(tmin.X, tmax.Y), Tint(Blue32, 238));
                    Center(dl, _body, fsz, new Vector2(tx + lw * 0.5f, ty + 4f * s), GoldBright, label);
                }
                else
                {
                    dl.AddQuadFilled(tmin + new Vector2(8f * s, 0), new Vector2(tmax.X, tmin.Y), new Vector2(tmax.X - 8f * s, tmax.Y), new Vector2(tmin.X, tmax.Y),
                        m == _briefingPartyTabHovered ? Tint(Blue89, 245) : Tint(Gray98, 202));
                    Center(dl, _body, fsz, new Vector2(tx + lw * 0.5f, ty + 4f * s), Ink, label);
                }
                _briefingPartyTabRects.Add((new Vector4(tmin.X, tmin.Y, tmax.X, tmax.Y), m));
                tx += lw + 4f * s;
            }
            if (partyLen > 1)
                Keycap(dl, new Vector2(tx + 6f * s, ty + 12f * s), ">", s);
            y += 34f * s;
        }

        float bottomAvail = Math.Max(110f * s, size.Y - 76f * s - y);
        float runeSlotH = Math.Clamp(bottomAvail * 0.50f, 54f * s, 72f * s);
        // 6 interactive Rune cards for the selected party member
        int maxSlots = Math.Max(1, activeMember.MaxSlots);
        float runeGap = 7f * s;
        float runeSlotW = (leftW - runeGap * (maxSlots - 1)) / maxSlots;
        var memberRunes = activeMember.Runes ?? [];
        for (int r = 0; r < maxSlots; r++)
        {
            var rp = new Vector2(leftX + r * (runeSlotW + runeGap), y);
            var rq = rp + new Vector2(runeSlotW, runeSlotH);
            var rc = (rp + rq) * 0.5f;
            if (r < memberRunes.Length)
            {
                var rune = memberRunes[r];
                string rKey = $"rune:{_briefingRunePartySlot}:{r}";
                bool hovered = activeHoverKey == rKey;
                _briefingHoverItems.Add(new BriefingHoverItem(rKey, new Vector4(rp.X, rp.Y, rq.X, rq.Y), null, rune, activeMember.Name));
                bool maxStar = rune.Stars >= RuneCatalog.MaxStars;
                if (hovered)
                {
                    SelectionBar(dl, rp, rq, s);
                    dl.AddRect(rp, rq, maxStar ? GoldBright : CyanBright, 4f * s, ImDrawFlags.None, 1.8f * s);
                }
                else
                {
                    dl.AddRectFilled(rp, rq, maxStar ? Tint(Cream97, 224) : Tint(Slate98, 220), 4f * s);
                    dl.AddRect(rp, rq, maxStar ? Fade(InkGold, 0.85f) : Fade(InkCyan, 0.65f), 4f * s, ImDrawFlags.None, 1.2f * s);
                }
                DrawRuneIcon(dl, new Vector2(rc.X, rp.Y + runeSlotH * 0.30f), Math.Min(30f * s, runeSlotH * 0.42f),
                    rune.SigilSprite, rune.SkillSprite, rune.Category, rune.Stars, s, 1f);
                var shortName = FitText(_small, Font.Caption * s, rune.Name, runeSlotW - 6f * s);
                Center(dl, _small, Font.Caption * s, new Vector2(rc.X, rp.Y + runeSlotH * 0.52f), hovered ? White : Ink, shortName);
                Center(dl, _small, Font.Caption * s, new Vector2(rc.X, rp.Y + runeSlotH * 0.74f),
                    hovered ? GoldBright : rune.CooldownRemaining > 0.05f ? InkSoft : maxStar ? InkGold : InkCyan,
                    rune.CooldownRemaining > 0.05f ? $"{rune.Stars}★ · {rune.CooldownRemaining:0.0}s" : $"{rune.Stars}★");
            }
            else
            {
                dl.AddRectFilled(rp, rq, Tint(Slate93, 125), 4f * s);
                dl.AddRect(rp, rq, Fade(InkFaint, 0.55f), 4f * s, ImDrawFlags.None, 1f * s);
                DrawDiamond(dl, rc, 8f * s, 8f * s, 0, Fade(InkFaint, 0.6f), 1f * s);
            }
        }
        y += runeSlotH + 7f * s;

        // 3 interactive Hero-Specific Skill Mastery cards (Insight / Essence / Crux) for the selected party member
        int maxMasterySlots = Math.Max(1, activeMasteryMember.MaxSlots);
        float mastGap = 9f * s;
        float mastSlotW = (leftW - mastGap * (maxMasterySlots - 1)) / maxMasterySlots;
        float mastSlotH = Math.Clamp(size.Y - 74f * s - y, 50f * s, 66f * s);
        var memberMasteries = activeMasteryMember.Masteries ?? [];
        for (int mi = 0; mi < maxMasterySlots; mi++)
        {
            var mp = new Vector2(leftX + mi * (mastSlotW + mastGap), y);
            var mq = mp + new Vector2(mastSlotW, mastSlotH);
            var mc = (mp + mq) * 0.5f;
            if (mi < memberMasteries.Length)
            {
                var mas = memberMasteries[mi];
                string mKey = $"mas:{_briefingRunePartySlot}:{mi}";
                bool hovered = activeHoverKey == mKey;
                _briefingHoverItems.Add(new BriefingHoverItem(mKey, new Vector4(mp.X, mp.Y, mq.X, mq.Y), null, null, activeMasteryMember.Name, mas));
                bool unlocked = mas.Rank > 0;
                bool maxRk = mas.Rank >= mas.MaxRank;
                var stCol = MasteryStyleColor(mas.Style);
                if (hovered)
                {
                    SelectionBar(dl, mp, mq, s);
                    dl.AddRect(mp, mq, maxRk ? GoldBright : unlocked ? Violet76 : CyanBright, 4f * s, ImDrawFlags.None, 1.8f * s);
                }
                else if (unlocked)
                {
                    dl.AddRectFilled(mp, mq, maxRk ? Tint(Cream97, 228) : Tint(Violet96, 228), 4f * s);
                    dl.AddRectFilled(mp, new Vector2(mp.X + 3.5f * s, mq.Y), maxRk ? InkGold : stCol, 2f * s);
                    dl.AddRect(mp, mq, maxRk ? Fade(InkGold, 0.85f) : Fade(stCol, 0.72f), 4f * s, ImDrawFlags.None, 1.2f * s);
                }
                else
                {
                    dl.AddRectFilled(mp, mq, Tint(Slate94, 155), 4f * s);
                    dl.AddRect(mp, mq, Fade(InkFaint, 0.55f), 4f * s, ImDrawFlags.None, 1f * s);
                }
                DrawMasteryIcon(dl, new Vector2(mp.X + 26f * s, mc.Y), Math.Min(36f * s, mastSlotH - 12f * s),
                    mas.SigilSprite, mas.SkillSprite, mas.Style, Math.Max(1, mas.Rank), s, unlocked || hovered ? 1f : 0.45f);
                float mtx = mp.X + 50f * s;
                float mMaxW = mq.X - mtx - 8f * s;
                string topTitle = mas.Name;
                TextBold(dl, _small, Font.Caption * s, new Vector2(mtx, mp.Y + 9f * s),
                    hovered ? White : unlocked ? (maxRk ? InkGold : Ink) : InkSoft,
                    FitText(_small, Font.Caption * s, topTitle, mMaxW), s * 0.35f);
                string sub = unlocked
                    ? (string.IsNullOrEmpty(mas.StatusText)
                        ? $"Tier {RomanTier(mas.Rank)} · {SkillMasteryCatalog.StyleLabel(mas.Style)}"
                        : $"Tier {RomanTier(mas.Rank)} · {mas.StatusText}")
                    : $"{SkillMasteryCatalog.StyleLabel(mas.Style)} · Unawakened";
                Text(dl, _small, Font.Caption * s, new Vector2(mtx, mp.Y + mastSlotH - 22f * s),
                    hovered ? GoldBright : unlocked ? (maxRk ? InkGold : InkCyan) : InkSoft,
                    FitText(_small, Font.Caption * s, sub, mMaxW));
            }
            else
            {
                dl.AddRectFilled(mp, mq, Tint(Violet93b, 125), 4f * s);
                dl.AddRect(mp, mq, Fade(InkFaint, 0.55f), 4f * s, ImDrawFlags.None, 1f * s);
                Center(dl, _small, Font.Caption * s, new Vector2(mc.X, mc.Y - 6f * s), InkSoft, "Empty Mastery");
            }
        }

        // ---- right column stats panel ----
        var rightX = leftX + leftW + 48f * s;
        var rightW = size.X - 64f * s - rightX;
        var panelMin = new Vector2(rightX, top);
        var panelMax = new Vector2(rightX + rightW, size.Y - 74f * s);
        FrostPanel(dl, panelMin, panelMax, s, Frost.Normal);
        DrawOrnateFrame(dl, panelMin, panelMax, 0, Fade(InkFaint, 0.8f), s, 6f, 34f);
        DrawDamask(dl, (panelMin + panelMax) * 0.5f, rightW * 0.8f, (panelMax.Y - panelMin.Y) * 0.8f, Tint(Blue66, 26), 1.6f * s);

        var stats = hud.PartyStats;
        var build = hud.BuildStats;
        float cdrPct = MathF.Max(0f, (1f - hud.SpellCooldownScale) * 100f);
        float partyHpMult = 1f + 0.33f * Math.Max(0, hud.PartyCount - 1);
        float excessCritPct = CritOverflow.ExcessPercent(build.CritRate);
        var crit = excessCritPct > 0f ? $"{build.CritRate:0.#}%  (+{excessCritPct:0.#}% damage)" : $"{build.CritRate:0.#}%";

        var px = panelMin.X + 34f * s;
        var pw = rightW - 68f * s;
        var sy = SectionTab(dl, new Vector2(px - 6f * s, panelMin.Y + 26f * s), "Offense & Spells", px + pw, s) + 2f * s;
        int exCount = passives.Count(slot => slot.IsEx);
        int subCount = passives.Sum(slot => slot.Substats?.Count(roll => roll.Value > 0) ?? 0);
        int augCount = attacks.Count(slot => slot.SpellModTier.HasValue);
        bool forged = exCount + subCount + augCount > 0;
        var lh = (forged ? 25.5f : 27f) * s;
        (string Label, string Value, uint Col, uint Mark)[] offense =
        [
            ("Base Attack", build.Attack > 0 ? $"{build.Attack:N0}" : "-", Ink, Bronze62),
            ("Attack Bonus", $"+{stats.MightBonus * 100f:0.#}%", InkGold, 0),
            ("Damage Cap", $"+{stats.DamageCapBonus:0.#}%", InkGold, 0),
            ("Crit Rate", crit, excessCritPct > 0f ? InkGold : Ink, 0),
            ("Crit Damage Bonus", $"+{stats.CritDamageBonus:0.#}%", Ink, 0),
            ("Spell & Skill Cooldowns", $"-{cdrPct:0.#}%", InkCyan, 0),
            ("SBA Gain  /  SBA Damage", $"+{stats.SbaGainBonus:0.#}%  /  +{stats.SbaDamageBonus:0.#}%", stats.SbaDamageBonus > 0 ? InkGold : InkCyan, 0),
            ("Skill  /  Summon Damage", $"+{stats.SkillDamageBonus:0.#}%  /  +{stats.SummonDamageBonus:0.#}%", (stats.SkillDamageBonus > 0 || stats.SummonDamageBonus > 0) ? InkGold : InkCyan, 0),
            ("Spell Area  /  Extra Strikes", $"{hud.SpellAreaScale * 100f:0.#}%  /  +{hud.SpellBonusAmount}", InkCyan, 0),
            ("Spell Multicast Chance", $"{stats.MulticastChanceBonus:0.#}%", stats.MulticastChanceBonus > 0f ? InkGold : InkSoft, 0),
        ];
        foreach (var r in offense)
        {
            LeaderRow(dl, px, px + pw, sy, lh, r.Label, r.Value, InkSoft, r.Col, s, r.Mark);
            sy += lh;
        }
        sy += 12f * s;
        sy = SectionTab(dl, new Vector2(px - 6f * s, sy), "Defense & Expedition", px + pw, s) + 2f * s;
        (string Label, string Value, uint Col, uint Mark)[] defense =
        [
            ("Party Max HP", $"+{stats.MaxHpBonus * 100f:0.#}%", InkGreen, Green60),
            ("DEF", $"+{stats.ArmorBonus:0.#}%", InkGold, 0),
            ("HP Regeneration", $"{stats.RecoveryPerSecond * 100f:0.00}% / s", InkGreen, 0),
            ("Pickup Radius", $"{hud.PickupRadius:0.0} m", InkCyan, 0),
            ("Luck", $"+{MathF.Max(0f, (hud.Luck - 1f) * 100f):0.#}%", InkGold, 0),
            ("Rerolls", $"{hud.Rerolls}", Ink, 0),
            ("Party Runes / Masteries", $"{totalRunes} Runes  /  {totalMasteries} Masteries", (totalRunes > 0 || totalMasteries > 0) ? InkGold : InkSoft, 0),
            ("Enemy HP (party scaling)", $"{partyHpMult:0.00}x", hud.PartyCount > 1 ? InkRed : InkSoft, 0),
        ];
        foreach (var r in defense)
        {
            if (sy + lh > panelMax.Y - 14f * s) break;
            LeaderRow(dl, px, px + pw, sy, lh, r.Label, r.Value, InkSoft, r.Col, s, r.Mark);
            sy += lh;
        }

        if (forged)
        {
            LeaderRow(dl, px, px + pw, sy, lh, "Rolan Forge",
                $"{exCount} EX  ·  {subCount} Substats  ·  {augCount} Augments", InkSoft, InkGold, s, InkGold);
            sy += lh;
        }

        // Progress uses the active duration, including custom shorter runs.
        float progressY = panelMax.Y - 114f * s;
        if (hud.Rewards is { } rw)
        {
            sy += 8f * s;
            if (sy + lh <= progressY - 6f * s)
            {
                sy = SectionTab(dl, new Vector2(px - 6f * s, sy), "Luck & Chest Odds", px + pw, s) + 2f * s;
                (string Label, string Value, uint Col, uint Mark)[] luck =
                [
                    ("3x Triple Chest", $"{rw.Current3Pct:0.#}%   ·   guaranteed within {Math.Max(1, rw.Hard3 - rw.Dry3)}", InkGold, 0),
                    ("5x Mega Chest", $"{rw.Current5Pct:0.#}%   ·   guaranteed within {Math.Max(1, rw.Hard5 - rw.Dry5)}", InkCyan, 0),
                    ("Mimics / Vaults", $"{rw.MimicsSlain} slain  /  {rw.SupplyVaults} vaults ({rw.VaultKillProgress}/{rw.VaultKillTarget})", (rw.MimicsSlain > 0 || rw.SupplyVaults > 0) ? InkGold : InkSoft, 0),
                    ("Fever Gauge", rw.FeverActive ? $"ACTIVE ({rw.FeverRemainingSeconds:0.#}s)" : $"{rw.FeverMeter:0.#}%", rw.FeverActive ? InkGold : Ink, 0),
                ];
                foreach (var r in luck)
                {
                    if (sy + lh > progressY - 6f * s) break;
                    LeaderRow(dl, px, px + pw, sy, lh, r.Label, r.Value, InkSoft, r.Col, s, r.Mark);
                    sy += lh;
                }
            }
        }

        if (progressY > sy + 8f * s)
        {
            DrawOrnateRule(dl, new Vector2(px, progressY), new Vector2(px + pw, progressY), Fade(InkSoft, 0.65f), 1f * s, s);
            TextSpaced(dl, _small, Font.Label * s, new Vector2(px, progressY + 24f * s), Ink, "SURVIVAL OBJECTIVE", 1.5f * s);
            AlignRight(dl, _body, Font.Lead * s, new Vector2(px + pw, progressY + 20f * s), InkCyan,
                $"{F4Time(Math.Max(0, dur - elapsed))} remaining  /  {F4Time(dur)}");
            Gauge(dl, px, px + pw, progressY + 65f * s, 10f * s, Math.Clamp((float)elapsed / dur, 0f, 1f),
                Blue63, CyanBright, s);
        }

        // Keep every loadout slot visible during inspection. Only the stat sheet dims.
        if (activeHoverKey is not null)
        {
            foreach (var item in _briefingHoverItems)
            {
                if (item.Key == activeHoverKey)
                {
                    dl.AddRectFilled(panelMin, panelMax, Tint(Blue27, 202));
                    DrawBriefingHoverCard(dl, size, s, item, (panelMin + panelMax) * 0.5f, hud);
                    break;
                }
            }
        }

        var prompts = new List<Prompt>
        {
            new(["^", "v", "(UpDown)"], "Inspect"),
            new(["Enter", "(A)"], activeHoverKey is null ? "Inspect Loadout" : "Show Stats"),
        };
        if (partyLen > 1)
            prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Party Member"));
        prompts.Add(new(["F4", "Esc", "(B)"], hud.Cards.Length > 0 ? "Back to Draft" : "Resume"));
        LegendBar(dl, size, s, prompts);

        var mouse = _briefingMousePos.X >= 0 ? _briefingMousePos : ReadMouseInDisplaySpace(size);
        if (PreviewBriefingHoverKey is null && !SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            Pointer(dl, mouse, s);
    }

    // The passive preview rows describe rank-only effects. For EX, use the actual HUD
    // totals so caps, overflow, Legacy ranks and active affixes are reflected together.
    private static ShopEffectLine[] LiveExStats(string name, HudState hud)
    {
        var party = hud.PartyStats;
        static ShopEffectLine Value(string label, string text) => new(label, text, text);
        static ShopEffectLine Bonus(string label, float amount) => Value(label, $"+{amount:0.##}%");
        var hp = Bonus("Party Max HP", party.MaxHpBonus * 100);
        return name switch
        {
            "Astral Might" => [Bonus("Party Attack", party.MightBonus * 100), Bonus("Damage Cap", party.DamageCapBonus)],
            "Arcane Haste" => [Value("Spell & Skill CD", $"-{party.AbilityCooldownReductionBonus:0.##}%"), Bonus("SBA Gain", party.SbaGainBonus)],
            "Tempest Reach" => [Bonus("Spell Radius", (hud.SpellAreaScale - 1) * 100)],
            "Duplicator" => [Value("Extra Strikes", $"+{hud.SpellBonusAmount}")],
            "Magnetism" => [Value("Pickup Radius", $"{hud.PickupRadius:0.0} m")],
            "Fortune" => [Bonus("Luck", (hud.Luck - 1) * 100)],
            "Aegis Plate" => [Bonus("Party DEF", party.ArmorBonus), hp],
            "Vitality" => [hp, Bonus("Crit Rate", party.CritRateBonus), Bonus("Crit Damage", party.CritDamageBonus),
                Value("HP Regen", $"{party.RecoveryPerSecond * 100:0.00}% / s")],
            "Skybound Surge" => [Bonus("SBA Damage", party.SbaDamageBonus)],
            "Arcane Arts" => [Bonus("Skill DMG", party.SkillDamageBonus), Bonus("Skill DMG Cap", party.SkillCapBonus)],
            "Primal Resonance" => [Bonus("Summon DMG", party.SummonDamageBonus)],
            "Spell Echo" => [Bonus("Multicast Chance", party.MulticastChanceBonus)],
            "Martial Force" => [Bonus("Normal Attack DMG", party.NormalAttackDamageBonus)],
            _ => []
        };
    }

    private void DrawBriefingHoverCard(ImDrawListPtr dl, Vector2 screen, float s, BriefingHoverItem item, Vector2 center, HudState hud)
    {
        bool isRune = item.Rune is not null;
        bool isMastery = item.Mastery is not null;
        var slot = item.Slot;
        var rune = item.Rune;
        var mas = item.Mastery;

        if (isMastery)
        {
            DrawBriefingMasteryHoverCard(dl, screen, s, center, item.OwnerName, mas!);
            return;
        }

        var stats = isRune ? rune!.Effects ?? [] : slot!.IsEx ? LiveExStats(slot.Name, hud) : slot.Stats ?? [];
        bool hasFoot = isRune || !string.IsNullOrWhiteSpace(slot?.Footnote);
        bool ex = slot?.IsEx == true;
        bool augmented = slot?.SpellModTier is not null;
        var rolls = slot?.Substats;
        var rung = isRune ? (rune!.Stars >= RuneCatalog.MaxStars ? CardRung.Evolution : CardRung.Normal)
            : ex ? CardRung.Evolution : RungForSpell(slot!.Name, slot.Evolved);
        bool isMythic = rung is CardRung.Union or CardRung.Transcendent;
        var st = StyleFor(rung, selected: isMythic);
        string title = isRune ? rune!.Name : slot!.Name;
        string desc = isRune ? rune!.Summary : !string.IsNullOrWhiteSpace(slot!.Description)
            ? slot.Description : slot.IsAttack ? "Auto-cast Survivor attack spell." : PassiveEffect(slot.Name, slot.Rank);
        string forgeText = ex ? slot!.ExKeystoneDetail ?? "" : slot?.SpellModSummary ?? "";

        // Measure once in the same font and width used for drawing. Scale the entire layout
        // together if an unusually long description or several affixes need extra height.
        float width = isMythic || augmented || ex || rolls is { Length: > 0 } ? 672 : 610;
        float header = isMythic ? 211 : 96;
        var description = Wrap(_body, Font.Body * s, desc, (width - 48) * s);
        var detail = Wrap(_body, Font.Body * s, forgeText, (width - 80) * s);
        float tableH = stats.Length == 0 ? 0 : 28 + stats.Length * 31 + (ex ? 22 : 0);
        float forgeH = augmented || ex ? 90 + detail.Count * 21 + (ex ? 24 : 0) : 0;
        float rollsH = rolls is { Length: > 0 } ? 48 + rolls.Length * 38 : 0;
        float height = header + description.Count * 21 + tableH + forgeH + rollsH + (hasFoot ? 54 : 24);
        float roof = (isMythic ? 184 : 140) * s, floor = screen.Y - 94 * s;
        s = Math.Min(s, Math.Min((floor - roof) / height, (screen.X - center.X - 84 * s) * 2 / width));
        var cardW = width * s;
        var cardH = height * s;
        var p = new Vector2(center.X - cardW / 2, Math.Clamp(center.Y - cardH / 2, roof, Math.Max(roof, floor - cardH)));
        var q = p + new Vector2(cardW, cardH);
        float cx = center.X;
        if (isMythic)
        {
            BriefingShowcase(dl, p, q, s, rung, true, compact: false);
            var ribbon = new Vector2(cx, p.Y - 22 * s);
            RibbonPlate(dl, ribbon, 304 * s, 27 * s, rung == CardRung.Union ? "UNION SUMMON" : "TRANSCENDENT UNION",
                s, st.RibbonText, st.RibbonRim, lit: st.RibbonLit, hovered: true);
            DrawUnionCrown(dl, ribbon, 27 * s, s, rung, true);
            var crest = new Vector2(cx, p.Y + 85 * s);
            DrawUnionCrestBack(dl, crest, s, rung, true);
            Icon(dl, title, crest - new Vector2(44 * s), 88 * s, AccentFor(title));
            DrawUnionOrbitMotes(dl, crest, s, rung, frontPass: true);
            var label = rung == CardRung.Union ? $"{title}   ·   Lv {slot!.Rank}" : title;
            float tw = Measure(_title, Font.Head28 * s, label).X;
            TextBold(dl, _title, Font.Head28 * s, new(cx - tw / 2, p.Y + 158 * s), st.InkTitle, label, s);
        }
        else
        {
            FrostPanel(dl, p, q, s, rung);
            DrawOrnateFrame(dl, p, q, 0, Fade(st.InkAccent, 0.82f), s, 5f, 26f);
            var iconC = p + new Vector2(48 * s);
            Glow(dl, iconC, 42 * s, Fade(isRune ? RuneCategoryColor(rune!.Category) : AccentFor(title), 0.45f), 20);
            if (isRune) DrawRuneIcon(dl, iconC, 66 * s, rune!.SigilSprite, rune.SkillSprite, rune.Category, rune.Stars, s, 1);
            else Icon(dl, title, iconC - new Vector2(30 * s), 60 * s, AccentFor(title));
            float tx = p.X + 94 * s;
            float tsz = Font.Head24 * s * Math.Min(1, (cardW - 114 * s) / Math.Max(1, Measure(_body, Font.Head24 * s, title).X));
            TextBold(dl, _body, tsz, new(tx, p.Y + 18 * s), st.InkTitle, title, s * 0.75f);
            var category = isRune ? $"RUNE · {rune!.Category.ToUpperInvariant()}" : ex ? "PASSIVE EX"
                : slot!.Evolved ? "EVOLVED ATTACK" : slot.IsAttack ? "ATTACK SPELL" : "PASSIVE";
            var rank = isRune ? $"{rune!.Stars}★ / {RuneCatalog.MaxStars}★" : slot!.Evolved ? "MAX" : $"LV {slot.Rank} / {Math.Max(1, slot.MaxRank)}";
            var tag = new Vector2(tx, p.Y + 50 * s);
            var tagW = HexTag(dl, tag, category, s, rung == CardRung.Evolution ? Amber74 : InkCyan,
                rung == CardRung.Evolution ? GoldDeep : Sapphire, st.RibbonRim, HudText);
            HexTag(dl, tag + new Vector2(tagW + 8 * s, 0), rank, s, InkCyan, Sapphire, CyanBright, HudText);
        }
        float left = p.X + 22 * s, right = q.X - 22 * s;
        float y = p.Y + header * s;
        DrawChevronRule(dl, left, right, y - 10 * s, Fade(st.InkAccent, 0.7f), s);
        foreach (string line in description)
        {
            Text(dl, _body, Font.Body * s, new(left + 2 * s, y), st.InkBody, line);
            y += 21 * s;
        }
        if (stats.Length > 0)
        {
            if (ex)
                TextSpaced(dl, _small, Font.Caption * s, new(left, y + 9 * s), InkGold, "LIVE PARTY BONUSES", 1.3f * s);
            DrawDraftStatTable(dl, left, right, y + (ex ? 32 : 10) * s, y + tableH * s, s, stats, rung, st);
            y += tableH * s;
        }
        if (augmented || ex)
        {
            var a = new Vector2(left, y + 10 * s);
            var b = new Vector2(right, y + forgeH * s);
            var tone = ex ? InkGold : GradeColor(slot!.SpellModTier!.Value);
            dl.AddRectFilledMultiColor(a, b, Tint(White, 236), st.TableTop, st.TableBot, st.TableTop);
            dl.AddRect(a, b, Fade(tone, 0.65f), 3 * s, ImDrawFlags.None, s);
            dl.AddRectFilled(a, new(left + 4 * s, b.Y), tone);
            TextSpaced(dl, _small, Font.Caption * s, a + new Vector2(18, 9) * s, tone,
                ex ? "EX KEYSTONE" : "ROLAN AUGMENT", 1.5f * s);
            if (ex)
            {
                TextBold(dl, _body, Font.Head24 * s, a + new Vector2(18, 29) * s, Ink, slot!.ExKeystoneName ?? title, 0.7f * s);
                Text(dl, _body, Font.Body * s, a + new Vector2(18, 57) * s, InkGold, slot.ExStatStep ?? "");
            }
            else
            {
                var grade = slot!.SpellModTier!.Value;
                GradeBadge(dl, a + new Vector2(48, 46) * s, grade, 0.94f * s);
                string name = slot.SpellModBadge ?? "Augment";
                var suffix = " " + RolanCatalog.TierLabel(grade);
                if (name.EndsWith(suffix, StringComparison.Ordinal)) name = name[..^suffix.Length];
                TextBold(dl, _body, Font.Lead * s, a + new Vector2(94, 33) * s, Ink, name, 0.7f * s);
                if (slot.SpellModTrigger is { Length: > 0 } trigger)
                {
                    string tag = trigger.ToUpperInvariant();
                    HexTag(dl, new(right - 16 * s - MeasureHexTag(tag, s), a.Y + 35 * s), tag, s,
                        InkCyan, Sapphire, CyanBright, HudText);
                }
            }
            float lineY = a.Y + (ex ? 91 : 67) * s;
            foreach (string line in detail)
            {
                Text(dl, _body, Font.Body * s, new(left + 18 * s, lineY), InkSoft, line);
                lineY += 21 * s;
            }
            y = b.Y;
        }
        if (rolls is { Length: > 0 })
        {
            SectionTab(dl, new(left, y + 10 * s), "Rolled Substats", right, s);
            y += 48 * s;
            foreach (var roll in rolls)
            {
                FrostRow(dl, new(left, y), new(right, y + 36 * s));
                DrawAffix(dl, new(left + 16 * s, y + 18 * s), right - left - 32 * s, s * 0.84f, roll, false, false);
                y += 38 * s;
            }
        }
        float footTop = q.Y - 42 * s;
        if (hasFoot)
        {
            string foot = isRune
                ? $"Installed on {item.OwnerName}  ·  {rune!.TriggerLabel}  ·  {rune.CooldownText}"
                : slot!.Footnote!;
            var fit = FitText(_small, Font.Caption * s, foot, cardW - 40f * s);
            var fw = Measure(_small, Font.Caption * s, fit).X;
            var pillMin = new Vector2(p.X + 18f * s, footTop);
            var pillMax = new Vector2(q.X - 18f * s, q.Y - 12f * s);
            dl.AddRectFilledMultiColor(pillMin, pillMax, st.PillL, st.PillR, st.PillR, st.PillL);
            dl.AddRect(pillMin, pillMax, st.PillRim, 3f * s, ImDrawFlags.None, 1f * s);
            if ((st.PillInnerRim & 0xFF000000u) != 0)
                dl.AddRect(pillMin + new Vector2(1.5f * s), pillMax - new Vector2(1.5f * s), st.PillInnerRim, 2f * s, ImDrawFlags.None, 1f * s);
            Text(dl, _small, Font.Caption * s, new Vector2((pillMin.X + pillMax.X - fw) * 0.5f, pillMin.Y + (pillMax.Y - pillMin.Y - 13f * s) * 0.5f - 0.5f * s),
                st.PillInk, fit);
        }
    }

    private void DrawBriefingMasteryHoverCard(ImDrawListPtr dl, Vector2 screen, float s, Vector2 center, string ownerName, SkillMasterySlotView mas)
    {
        var tiers = mas.Tiers is { Length: > 0 }
            ? mas.Tiers
            : SkillMasteryCatalog.BuildTiers(SkillMasteryCatalog.Get(mas.HeroKit, mas.Style));
        var hero = SkillMasteryCatalog.GetHero(mas.HeroKit);
        var styleTint = MasteryStyleColor(mas.Style);
        bool gold = mas.Rank >= mas.MaxRank;

        float cardW = 660f * s;
        float textW = cardW - 56f * s;
        float descSz = Font.Label * s;
        float lineH = descSz * 1.24f;
        var tierHeights = new float[tiers.Length];
        float tiersTotalH = 0f;
        for (int i = 0; i < tiers.Length; i++)
        {
            int lines = Math.Clamp(Wrap(_small, descSz, tiers[i].Description, textW).Count, 1, 4);
            tierHeights[i] = 32f * s + lines * lineH + 10f * s;
            tiersTotalH += tierHeights[i] + (i > 0 ? 7f * s : 0f);
        }

        float headerH = 98f * s;
        float footH = 44f * s;
        float cardH = Math.Min(screen.Y - 140f * s, headerH + tiersTotalH + footH + 18f * s);

        var p = center - new Vector2(cardW, cardH) * 0.5f;
        var q = p + new Vector2(cardW, cardH);

        dl.AddRectFilled(p + new Vector2(0, 8f * s), q + new Vector2(0, 12f * s), Tint(Navy12, 138), 4f * s);
        FrostPanel(dl, p, q, s, gold ? Frost.Gold : Frost.Selected);
        DrawOrnateFrame(dl, p, q, 0, gold ? Fade(InkGold, 0.88f) : Fade(styleTint, 0.85f), s, 5f, 26f);

        var iconC = new Vector2(p.X + 46f * s, p.Y + 46f * s);
        Glow(dl, iconC, 40f * s, Fade(gold ? GoldBright : styleTint, 0.5f), 18);
        DrawMasteryIcon(dl, iconC, 62f * s, mas.SigilSprite, mas.SkillSprite, mas.Style, Math.Max(1, mas.Rank), s, mas.Rank > 0 ? 1f : 0.65f);

        float tx = p.X + 90f * s;
        float tsz = Math.Min(Font.Head24 * s, Font.Head24 * s * (cardW - 108f * s) / Math.Max(1f, Measure(_body, Font.Head24 * s, mas.Name).X));
        TextBold(dl, _body, tsz, new Vector2(tx, p.Y + 16f * s), gold ? InkGold : Ink, mas.Name, s * 0.75f);

        float tagY = p.Y + 48f * s;
        var stDark = Lerp(styleTint, Navy18, 0.45f);
        float tagX = tx;
        tagX += HexTag(dl, new Vector2(tagX, tagY), $"{hero.Name.ToUpperInvariant()} · {SkillMasteryCatalog.StyleLabel(mas.Style).ToUpperInvariant()}", s,
            styleTint, stDark, Tint(White, 220), HudText) + 7f * s;
        string rkTag = mas.Rank > 0 ? $"TIER {RomanTier(mas.Rank)} / III" : "UNAWAKENED";
        HexTag(dl, new Vector2(tagX, tagY), rkTag, s,
            gold ? Amber74 : mas.Rank > 0 ? Blue54 : Slate55,
            gold ? Amber60 : mas.Rank > 0 ? Blue37 : Slate46,
            gold ? GoldBright : CyanBright, HudText);

        DrawChevronRule(dl, p.X + 18f * s, q.X - 18f * s, p.Y + 84f * s, Fade(gold ? InkGold : InkFaint, 0.75f), s);

        float cy = p.Y + 94f * s;
        float footTop = q.Y - 40f * s;
        for (int i = 0; i < tiers.Length; i++)
        {
            var t = tiers[i];
            float bh = Math.Min(tierHeights[i], footTop - 8f * s - cy);
            if (bh < 36f * s) break;
            var bMin = new Vector2(p.X + 18f * s, cy);
            var bMax = new Vector2(q.X - 18f * s, cy + bh);
            bool unlocked = t.Tier <= mas.Rank;
            bool isThree = t.Tier >= mas.MaxRank;
            uint accent = isThree ? InkGold : styleTint;

            dl.AddRectFilled(bMin, bMax, unlocked ? (isThree ? Tint(Cream97, 225) : Tint(Violet96, 225)) : Tint(Slate95, 160), 3f * s);
            dl.AddRectFilled(bMin, new Vector2(bMin.X + 3.5f * s, bMax.Y), unlocked ? accent : Fade(InkFaint, 0.65f), 2f * s);
            dl.AddRect(bMin, bMax, unlocked ? Fade(accent, 0.78f) : Fade(InkFaint, 0.45f), 3f * s, ImDrawFlags.None, 1f * s);

            string stBadge = unlocked ? "ACTIVE" : $"{t.CostMsp:N0} MSP";
            float bw = Measure(_small, Font.Caption * s, stBadge).X;
            AlignRight(dl, _small, Font.Caption * s, new Vector2(bMax.X - 8f * s, bMin.Y + 6f * s), unlocked ? (isThree ? InkGold : InkGreen) : InkSoft, stBadge);
            string hdr = $"T{t.Tier} · {t.Title}";
            TextBold(dl, _small, Font.Caption * s, new Vector2(bMin.X + 10f * s, bMin.Y + 5f * s), unlocked ? (isThree ? InkGold : Ink) : InkSoft,
                FitText(_small, Font.Caption * s, hdr, (bMax.X - bMin.X) - bw - 26f * s), s * 0.35f);

            int maxLines = Math.Clamp((int)MathF.Floor((bh - 26f * s) / Math.Max(1f, lineH)), 1, 4);
            Paragraph(dl, _small, descSz, new Vector2(bMin.X + 10f * s, bMin.Y + 23f * s), (bMax.X - bMin.X) - 18f * s,
                unlocked ? Ink : InkSoft, t.Description, 1.24f, maxLines);

            cy += bh + 7f * s;
        }

        string foot = mas.Rank > 0
            ? $"{ownerName}  ·  {mas.TriggerLabel}{(string.IsNullOrEmpty(mas.StatusText) ? "" : $"  ·  {mas.StatusText}")}  ·  Procs: {mas.TriggerCount}"
            : $"{ownerName}  ·  {mas.TriggerLabel}  ·  Awaken at Historiath (MSP)";
        var fit = FitText(_small, Font.Caption * s, foot, cardW - 40f * s);
        var fw = Measure(_small, Font.Caption * s, fit).X;
        var pillMin = new Vector2(p.X + 18f * s, footTop);
        var pillMax = new Vector2(q.X - 18f * s, q.Y - 12f * s);
        dl.AddRectFilled(pillMin, pillMax, gold ? Tint(Amber91b, 185) : Tint(Slate93, 175), 3f * s);
        dl.AddRect(pillMin, pillMax, Fade(gold ? InkGold : styleTint, 0.55f), 3f * s, ImDrawFlags.None, 1f * s);
        Text(dl, _small, Font.Caption * s, new Vector2((pillMin.X + pillMax.X - fw) * 0.5f, pillMin.Y + (pillMax.Y - pillMin.Y - 12.5f * s) * 0.5f - 0.5f * s),
            gold ? InkGold : Ink, fit);
    }

    private void BriefingShowcase(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, CardRung rung, bool selected, bool compact)
    {
        var st = StyleFor(rung, selected);
        var mid = (p + q) / 2;
        float trim = compact ? s * 0.45f : s;
        float pulse = 0.5f + 0.5f * MathF.Sin(_animTime * 4.2f);
        if (selected)
        {
            for (int i = 1; i <= 3; i++)
            {
                var pad = new Vector2((3 + 4 * i) * trim, compact ? i * s : (3 + 4 * i) * s);
                dl.AddRect(p - pad, q + pad, Fade(st.AuraCol, (0.49f + pulse * 0.18f) / i), 4 * trim, ImDrawFlags.None, 4 * trim);
            }
        }
        FrostPanel(dl, p, q, trim, rung, selected, shadow: !compact);
        float bottom = compact ? q.Y : p.Y + 183 * s;
        dl.PushClipRect(p + new Vector2(3 * trim), new(q.X - 3 * trim, bottom - 3 * trim), true);
        try
        {
            // A cool jewel band silhouettes the pale rays and metalwork against the frost.
            uint tone = rung == CardRung.Union ? Violet48 : Blue51;
            uint mist = Fade(tone, 0);
            if (compact)
            {
                var edge = Fade(tone, selected ? 0.58f : 0.28f);
                dl.AddRectFilledMultiColor(p, new(q.X, mid.Y), edge, edge, mist, mist);
                dl.AddRectFilledMultiColor(new(p.X, mid.Y), q, mist, mist, edge, edge);
            }
            else
            {
                uint band = Fade(tone, 0.48f);
                dl.AddRectFilledMultiColor(p, new(q.X, bottom), band, band, mist, mist);
                var ic = new Vector2(mid.X, p.Y + 85 * s);
                Glow(dl, ic, 142 * s, Fade(tone, 0.76f));
                float rayScale = 1.7f * s;
                if (rung == CardRung.Union) DrawUnionWingRays(dl, ic, rayScale);
                else DrawTranscendentAstralRays(dl, ic, rayScale, selected);
            }
            DrawDamask(dl, new(mid.X, compact ? mid.Y : p.Y + 100 * s), (q.X - p.X) * 0.83f,
                (compact ? 142 : 330) * s, st.Damask, 1.5f * s);
        }
        finally { dl.PopClipRect(); }
        DrawFoilSheen(dl, p, q, s, rung, selected);
        if (selected)
        {
            dl.AddRect(p - new Vector2(3 * trim), q + new Vector2(3 * trim), st.SelOuterRim, 4 * trim, ImDrawFlags.None, 2.6f * trim);
            dl.AddRect(p - new Vector2(5 * trim), q + new Vector2(5 * trim), st.SelGoldRim, 4 * trim, ImDrawFlags.None, 1.4f * trim);
        }
        DrawFiligreeCorners(dl, p, q, trim, rung, selected);
    }

    private void BriefingSlotRow(ImDrawListPtr dl, Vector2 p, float w, float h, float s, SlotSummary? slot, bool isAttack, bool hovered = false)
    {
        var q = p + new Vector2(w, h);
        if (slot is null)
        {
            FrostRow(dl, p, q, 0.55f);
            DrawDiamond(dl, new Vector2(p.X + 24f * s, p.Y + h * 0.5f), 12f * s, 12f * s, 0, Fade(InkFaint, 0.7f), 1f * s);
            Text(dl, _body, Font.Label * s, new Vector2(p.X + 52f * s, p.Y + (h - 16f * s) * 0.5f - 1f * s), InkSoft, isAttack ? "Empty attack slot" : "Empty passive slot");
            return;
        }
        var rung = RungForSpell(slot.Name, slot.Evolved);
        var st = StyleFor(rung, hovered);
        bool mythic = rung is CardRung.Union or CardRung.Transcendent;
        if (mythic)
            BriefingShowcase(dl, p + new Vector2(0, 2 * s), q - new Vector2(0, 2 * s), s, rung, hovered, compact: true);
        else if (hovered)
            SelectionBar(dl, p, q, s);
        else
        {
            FrostRow(dl, p, q);
            if (slot.Evolved)
                dl.AddRectFilledMultiColor(p, q, Tint(Amber95, 120), Tint(Amber95, 20), Tint(Amber95, 20), Tint(Amber95, 120));
        }
        var inkCol = mythic ? st.InkTitle : hovered ? HudText : slot.Evolved ? InkGold : Ink;
        var detailCol = mythic ? st.InkTitle : hovered ? Ivory : isAttack ? InkCyan : InkSoft;
        float cy = p.Y + h / 2;
        var iconSize = h - (mythic ? 9 : 6) * s;
        var ic = new Vector2(p.X + (mythic ? 44 * s : 8 * s + iconSize / 2), cy);
        float crestScale = h / 158;
        if (mythic) DrawUnionCrestBack(dl, ic, crestScale, rung, hovered);
        Icon(dl, slot.Name, ic - new Vector2(iconSize / 2), iconSize, AccentFor(slot.Name));
        if (mythic) DrawUnionOrbitMotes(dl, ic, crestScale, rung, frontPass: true);
        var nx = mythic ? p.X + 84 * s : p.X + 16 * s + iconSize;
        TextBold(dl, _body, Font.Body * s, new(nx, cy - 10.75f * s), inkCol, slot.Name, s * 0.7f);
        if (mythic)
        {
            var ribbon = new Vector2(p.X + 397 * s, cy + 2 * s);
            RibbonPlate(dl, ribbon, 166 * s, 19 * s, rung == CardRung.Union ? "UNION" : "TRANSCENDENT",
                s * 0.80f, st.RibbonText, st.RibbonRim, lit: st.RibbonLit, hovered: hovered);
            DrawUnionCrown(dl, ribbon - new Vector2(0, 2 * s), 19 * s, s * 0.43f, rung, hovered);
        }

        var right = q.X - (mythic ? 24 : 14) * s;
        string detail = isAttack
            ? (slot.CooldownTotal > 0 ? $"{slot.CooldownTotal:0.0}s CD" : "")
            : PassiveEffect(slot.Name, slot.Rank, slot.IsEx);
        if (!string.IsNullOrEmpty(detail))
        {
            AlignRight(dl, _body, Font.Label * s, new(right, cy - 8.5f * s), detailCol, detail);
            right -= Measure(_body, Font.Label * s, detail).X + 20f * s;
        }
        if (!isAttack && slot.Substats is { Length: > 0 } rolls)
        {
            for (int i = rolls.Length - 1; i >= 0; i--)
            {
                if (rolls[i].Value <= 0) continue;
                GradeBadge(dl, new(right - 21 * s, cy), rolls[i].Tier, 0.66f * s);
                right -= 46 * s;
            }
            right -= 8 * s;
        }
        var max = Math.Max(1, slot.MaxRank);
        if (slot.SpellModTier is { } grade)
        {
            var tag = $"AUGMENT  {RolanCatalog.TierLabel(grade)}";
            var tone = GradeColor(grade);
            HexTag(dl, new(right - MeasureHexTag(tag, s), cy - 12 * s), tag, s, tone, Lerp(tone, Ink, 0.38f),
                grade >= RolanTier.S ? GoldBright : Ivory, HudText, exactColors: true);
        }
        else if (slot.Evolved || slot.IsEx)
        {
            var tag = slot.IsEx ? "EX" : "EVOLVED";
            HexTag(dl, new(right - MeasureHexTag(tag, s), cy - 12 * s), tag, s,
                Amber74, Amber60, Amber94, HudText);
        }
        else
        {
            var pr = 3.8f * s;
            var width = (max - 1) * pr * 2.6f + pr * 2f;
            RankPips(dl, new Vector2(right - width, p.Y + h * 0.5f), max, slot.Rank, -1, pr, s,
                mythic ? st.InkAccent : hovered ? HudText : isAttack ? InkCyan : InkGold,
                hovered ? Tint(White, 140) : Fade(InkFaint, 0.9f), Cyan, centered: false);
            var lv = $"Lv {slot.Rank}";
            AlignRight(dl, _body, Font.Label * s, new Vector2(right - width - 10f * s, p.Y + (h - 15f * s) * 0.5f - 1f * s), mythic ? st.InkTitle : hovered ? HudText : InkSoft, lv);
        }
    }

    // Slot contribution only. The party sheet also includes Legacy, overflow and rolled affixes.
    private static string PassiveEffect(string name, int rank, bool ex = false)
    {
        int effective = ex ? rank + 1 : rank;
        return name switch
        {
            "Astral Might" => $"+{effective * 20}% ATK  /  +{effective * 100}% Cap",
            "Arcane Haste" => $"-{effective * 5}% CD  /  +{effective * 15}% SBA",
            "Tempest Reach" => $"+{effective * 15}% area",
            "Duplicator" => $"+{effective} strikes",
            "Magnetism" => $"+{rank * 0.9f + (ex ? 1.2f : 0):0.0} m pickup",
            "Fortune" => $"+{rank * 15 + (ex ? 20 : 0)}% luck",
            "Aegis Plate" => $"+{effective * 5}% DEF  /  +{effective * 12}% HP",
            "Vitality" => $"+{effective * 6}% HP  /  +{effective * 8}% crit",
            "Skybound Surge" => $"+{effective * Progression.SbaDamageBonusPerRank:0.#}% SBA damage",
            "Arcane Arts" => $"+{effective * Progression.SkillDamageBonusPerRank:0.#}% Skill DMG  /  +{effective * Progression.SkillCapBonusPerRank:0.#}% Cap",
            "Primal Resonance" => $"+{effective * Progression.SummonDamageBonusPerRank:0.#}% Summon DMG",
            "Spell Echo" => $"+{effective * 10}% multicast",
            "Martial Force" => $"+{effective * Progression.NormalAttackBonusPerRank:0.#}% Normal ATK DMG",
            _ => ""
        };
    }

    // ---- Folca Legacy Shop ----

    /// <summary>"All" plus each catalog category, in catalog order.</summary>
    private static string[] ShopCategories(HudState hud)
    {
        var entries = hud.ShopEntries ?? [];
        var list = new List<string> { "All" };
        foreach (var e in entries)
            if (!list.Contains(e.Category)) list.Add(e.Category);
        return list.Count > 2 ? list.ToArray() : ["All"];
    }

    private ShopEntry[] ShopView(HudState hud)
    {
        var entries = hud.ShopEntries ?? [];
        var categories = ShopCategories(hud);
        _shopCategory = Math.Clamp(_shopCategory, 0, categories.Length - 1);
        return _shopCategory == 0 ? entries : entries.Where(e => e.Category == categories[_shopCategory]).ToArray();
    }

    private void ShopRow(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, ShopEntry e, bool selected, long bank)
    {
        var h = q.Y - p.Y;
        if (selected) SelectionBar(dl, p, q, s);
        else FrostRow(dl, p, q, e.Locked ? 0.66f : 1f);
        var gain = SinceGain(Watched.ShopRank, e.Title.GetHashCode(StringComparison.Ordinal), e.Rank);
        DrawGainLight(dl, p, q, s, gain.Light);
        var ink = selected ? HudText : e.Locked ? InkSoft : Ink;
        var soft = selected ? Slate97 : InkSoft;
        var iconSize = h - 16f * s;
        Icon(dl, e.IconKey, new Vector2(p.X + 12f * s, p.Y + 8f * s), iconSize, AccentFor(e.Title), e.Locked ? 0.55f : 1);
        if (e.Locked) DrawUnlockLock(dl, new(p.X + iconSize, q.Y - 18 * s), 13 * s, s);
        var tx = p.X + 26f * s + iconSize;
        TextBold(dl, _body, Font.Lead * s, new Vector2(tx, p.Y + 11f * s), ink, e.Title, s * 0.7f);
        if (e.Locked)
        {
            UnlockBadge(dl, new(q.X - 76 * s, p.Y + h / 2), s, false);
            Text(dl, _body, Font.Label * s, new(tx, q.Y - 31 * s), soft,
                FitText(_body, Font.Label * s, e.UnlockCondition ?? "Complete the challenge in Unlocks.", q.X - tx - 148 * s));
            return;
        }
        var pipsY = p.Y + h - 22f * s;
        int rankFrom = dl.VtxBuffer.Size;
        if (e.MaxRank <= 12)
        {
            var w = RankPips(dl, new Vector2(tx, pipsY), e.MaxRank, e.Rank, -1, 3.8f * s, s,
                selected ? White : InkCyan, selected ? Tint(White, 150) : Fade(InkFaint, 0.9f), Cyan, centered: false);
            Text(dl, _small, Font.Label * s, new Vector2(tx + w + 12f * s, pipsY - 9f * s), soft, $"{e.Rank} / {e.MaxRank}");
        }
        else Text(dl, _small, Font.Label * s, new Vector2(tx, pipsY - 9f * s), soft, $"Rank {e.Rank} / {e.MaxRank}");
        WarpVertices(dl, rankFrom, new(tx, pipsY), GainPop(gain.Pop), 1f);

        var right = q.X - 18f * s;
        if (e.Maxed)
        {
            var tw = MeasureHexTag("MAX", s);
            HexTag(dl, new Vector2(right - tw, p.Y + h * 0.5f - 11f * s), "MAX", s, Amber74, Amber60, Amber94, HudText);
        }
        else
        {
            var price = $"{e.Price:N0}";
            var pcol = e.Affordable ? ink : selected ? Rose93 : InkRed;
            var pw = Measure(_body, Font.Lead * s, price).X;
            TextBold(dl, _body, Font.Lead * s, new Vector2(right - pw, p.Y + h * 0.5f - 13f * s), pcol, price, s * 0.7f);
            Coin(dl, new Vector2(right - pw - 16f * s, p.Y + h * 0.5f), 9f * s, s);
        }
        _ = bank;
    }

    private void ShopDetail(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, ShopEntry e, HudState hud)
    {
        FrostPanel(dl, min, max, s, Frost.Normal);
        DrawOrnateFrame(dl, min, max, 0, Fade(InkFaint, 0.8f), s, 6f, 34f);
        var w = max.X - min.X;
        DrawDamask(dl, new Vector2(max.X - w * 0.22f, min.Y + (max.Y - min.Y) * 0.42f), w * 0.5f, (max.Y - min.Y) * 0.7f, Tint(Blue66, 28), 1.6f * s);
        var accent = AccentFor(e.Title);

        var ic = new Vector2(min.X + 110f * s, min.Y + 108f * s);
        Glow(dl, ic, 96f * s, Fade(accent, 0.5f), 28);
        dl.AddCircle(ic, 70f * s, Fade(InkFaint, 0.45f), 48, 1f * s);
        Icon(dl, e.IconKey, ic - new Vector2(58f * s), 116f * s, accent);

        var tx = min.X + 210f * s;
        TextBold(dl, _title, Font.Title40 * s, new Vector2(tx, min.Y + 40f * s), Ink, e.Title, s);
        var titleW = Measure(_title, Font.Title40 * s, e.Title).X;
        HexTag(dl, new Vector2(tx + titleW + 16f * s, min.Y + 54f * s), e.Category.ToUpperInvariant(), s, Blue37, Blue32, Blue84, HudText);

        // Rank: chrome italic numeral, then pips.
        var rankLabelY = min.Y + 98f * s;
        Text(dl, _body, Font.Body * s, new Vector2(tx, rankLabelY + 8f * s), InkSoft, "Rank");
        var rx = tx + Measure(_body, Font.Body * s, "Rank").X + 10f * s;
        var rank = e.Rank.ToString();
        ChromeText(dl, _num, Font.Title36 * s, new Vector2(rx, rankLabelY - 4f * s), rank, 1f, Blue63, Blue41, Tint(White, 230), 1.2f * s);
        var rw = MathF.Max(Measure(_num, Font.Title36 * s, rank).X, ChromeNumberWidth(rank, 34f * s * 1.3f));
        Text(dl, _body, Font.Body * s, new Vector2(rx + rw + 8f * s, rankLabelY + 8f * s), InkSoft, $"/ {e.MaxRank}");
        if (e.MaxRank <= 20)
            RankPips(dl, new Vector2(tx, rankLabelY + 56f * s), e.MaxRank, e.Rank, e.Maxed ? -1 : e.Rank, 5.4f * s, s, InkCyan, Fade(InkFaint, 0.9f), Cyan, centered: false);

        var py = Paragraph(dl, _body, Font.Value * s, new Vector2(min.X + 44f * s, min.Y + 214f * s), w - 88f * s, InkSoft, e.Summary, 1.34f, 4);

        var ex0 = min.X + 44f * s;
        var ex1 = max.X - 44f * s;
        var y = SectionTab(dl, new Vector2(ex0 - 6f * s, py + 14f * s), e.Maxed ? "Effects  (maximum rank)" : "Effects  (now  >  next rank)", ex1, s) + 2f * s;
        var lh = 38f * s;
        var buttonTop = max.Y - 104f * s;
        foreach (var line in e.Effects)
        {
            if (y + lh > buttonTop - 92f * s) break;
            EffectRow(dl, ex0, ex1, y, lh, s, line, e.Maxed);
            y += lh;
        }
        if (!e.Maxed && e.MaxTotals.Length > 0 && y + 52f * s + lh <= buttonTop - 92f * s)
        {
            y = SectionTab(dl, new Vector2(ex0 - 6f * s, y + 14f * s), $"At Rank {e.MaxRank}", ex1, s, $"{e.CostToMax:N0} gold for the remaining ranks") + 2f * s;
            foreach (var (maxLabel, maxValue) in e.MaxTotals)
            {
                if (y + lh > buttonTop - 92f * s) break;
                LeaderRow(dl, ex0, ex1, y, lh, maxLabel, maxValue, InkSoft, InkGold, s, InkGold);
                y += lh;
            }
        }

        if (e.Locked)
        {
            _shopBuyRect = default;
            var a = new Vector2(ex0, buttonTop - 72 * s);
            var b = new Vector2(ex1, max.Y - 40 * s);
            dl.AddRectFilledMultiColor(a, b, Slate94, Slate97, Slate89, Slate93);
            DrawOrnateFrame(dl, a, b, 0, Fade(InkSoft, 0.55f), s, 4, 26);
            DrawUnlockLock(dl, a + new Vector2(67, 68) * s, 36 * s, s);
            UnlockBadge(dl, a + new Vector2(173, 41) * s, 1.1f * s, false);
            Text(dl, _body, Font.Body * s, a + new Vector2(239, 30) * s, InkSoft, "Unlocks  ·  Shop");
            Paragraph(dl, _body, Font.Head24 * s, a + new Vector2(122, 72) * s, b.X - a.X - 150 * s, Ink,
                e.UnlockCondition ?? "Complete its challenge in the Unlocks tab.");
            return;
        }

        // Cost rows sit just above the purchase button.
        var cy = buttonTop - 86f * s;
        var cost = e.Maxed ? "-" : $"{e.Price:N0}";
        LeaderRow(dl, ex0, ex1, cy, 36f * s, "Cost", cost, InkSoft, e.Maxed ? InkSoft : e.Affordable ? Ink : InkRed, s, e.Maxed ? 0 : Gold);
        var after = e.Maxed || !e.Affordable ? $"{hud.BankedGold:N0}" : $"{hud.BankedGold:N0}  >  {hud.BankedGold - e.Price:N0}";
        LeaderRow(dl, ex0, ex1, cy + 36f * s, 36f * s, "Banked gold", after, InkSoft, Ink, s, Gold);

        var bMin = new Vector2(ex0, buttonTop);
        var bMax = new Vector2(ex1, max.Y - 40f * s);
        _shopBuyRect = new Vector4(bMin.X, bMin.Y, bMax.X, bMax.Y);
        var canBuy = !e.Maxed && e.Affordable;
        if (canBuy)
        {
            SelectionBar(dl, bMin, bMax, s);
            if (_shopBuyHovered) dl.AddRect(bMin, bMax, GoldBright, 2f * s, ImDrawFlags.None, 2f * s);
        }
        else
        {
            dl.AddRectFilledMultiColor(bMin, bMax, Tint(Slate87, 220), Tint(Slate87, 220), Tint(Slate81, 220), Tint(Slate81, 220));
            dl.AddRect(bMin, bMax, Tint(Slate75, 220), 2f * s, ImDrawFlags.None, 1f * s);
        }
        var label = e.Maxed ? "Maximum rank reached"
            : e.Affordable ? $"Purchase Rank {e.Rank + 1}"
            : $"Need {e.Price - hud.BankedGold:N0} more gold";
        var bh = bMax.Y - bMin.Y;
        var lsz = Font.Lead * s;
        var lw = Measure(_body, lsz, label).X;
        var keysW = canBuy ? MeasureKeycap("Enter", s) + 4f * s + MeasurePadGlyph("A", s) + 14f * s : 0f;
        var startX = (bMin.X + bMax.X) * 0.5f - (keysW + lw) * 0.5f;
        if (canBuy)
        {
            var kx = startX;
            kx += Keycap(dl, new Vector2(kx, bMin.Y + bh * 0.5f), "Enter", s) + 4f * s;
            PadGlyph(dl, new Vector2(kx, bMin.Y + bh * 0.5f), "A", s);
        }
        TextBold(dl, _body, lsz, new Vector2(startX + keysW, bMin.Y + (bh - lsz) * 0.5f - 1f * s), canBuy ? White : InkSoft, label, s);

        if (hud.ShopMessageKind != 0 && !string.IsNullOrEmpty(hud.Status))
        {
            var good = hud.ShopMessageKind == 1;
            var msgY = bMax.Y + 8f * s;
            var mcol = good ? InkGreen : InkRed;
            var mw = Measure(_body, Font.Label * s, hud.Status).X;
            var mx = (bMin.X + bMax.X) * 0.5f - mw * 0.5f;
            DrawDiamond(dl, new Vector2(mx - 12f * s, msgY + 9f * s), 4f * s, 4f * s, mcol);
            Text(dl, _body, Font.Label * s, new Vector2(mx, msgY), mcol, hud.Status);
        }
    }

    private void EffectRow(ImDrawListPtr dl, float x0, float x1, float y, float h, float s, ShopEffectLine line, bool maxed)
    {
        var fsz = Font.Body * s;
        var ty = y + (h - fsz) * 0.5f - 1f * s;
        DrawDiamond(dl, new Vector2(x0 + 5f * s, y + h * 0.5f), 4f * s, 4f * s, InkCyan);
        Text(dl, _body, fsz, new Vector2(x0 + 18f * s, ty), InkSoft, line.Label);
        var next = maxed ? line.Current : line.Next;
        // A value that stays the same is shown once in plain ink, never as an upgrade.
        bool same = !maxed && string.Equals(line.Current, line.Next, StringComparison.Ordinal);
        var nw = Measure(_body, Font.Value * s, next).X;
        TextBold(dl, _body, Font.Value * s, new Vector2(x1 - nw, y + (h - 20f * s) * 0.5f - 1.5f * s), maxed ? InkGold : same ? Ink : InkCyan, next, s * 0.7f);
        var right = x1 - nw - 12f * s;
        if (!maxed && !same)
        {
            var a = new Vector2(right - 8f * s, y + h * 0.5f);
            dl.AddTriangleFilled(a + new Vector2(8f * s, 0), a + new Vector2(0, -5f * s), a + new Vector2(0, 5f * s), InkCyan);
            right -= 20f * s;
            var cw = Measure(_body, Font.Body * s, line.Current).X;
            Text(dl, _body, Font.Body * s, new Vector2(right - cw, ty), InkSoft, line.Current);
            right -= cw + 10f * s;
        }
        var dotsFrom = x0 + 18f * s + Measure(_body, fsz, line.Label).X + 10f * s;
        for (var x = dotsFrom; x < right; x += 6f * s)
            dl.AddCircleFilled(new Vector2(x, y + h * 0.5f + 3f * s), 0.9f * s, Fade(InkFaint, 0.8f), 4);
    }
}
