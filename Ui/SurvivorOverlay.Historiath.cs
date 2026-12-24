using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Historiath's traveling Skill Mastery Atelier — Endless Ragnarok-inspired Skill Board Masteries
/// (Insight / Essence / Crux) that reshape how each party member's Relink skills, normal combos,
/// SBAs, and Primal Summons interact.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private readonly List<(Vector4 Rect, int Row)> _masteryRowRects = new(8);
    private readonly List<(Vector4 Rect, int Slot)> _masteryPartyTabRects = new(4);
    private Vector4 _masteryBuyRect;
    private Vector4 _masteryLeaveRect;
    private int _masteryShopId = -1;
    private int _masterySelected;
    private int _masteryPartyTabHovered = -1;
    private bool _masteryBuyHovered;
    private bool _masteryLeaveHovered;
    private int _lastHistoriathCutInId;
    private float _historiathCutInElapsed = 99f;

    /// <summary>
    /// Non-blocking celestial violet/gold arrival cut-in banner when Historiath appears on the map.
    /// Uses native Historiath portrait (cmn_chrvo_np0400_00.wtb) and shop_gene additive flares.
    /// </summary>
    private void DrawHistoriathCutIn(ImDrawListPtr dl, Vector2 screen, float s, HudState hud)
    {
        var dt = ImGui.GetIO().DeltaTime;
        if (hud.HistoriathCutInId != _lastHistoriathCutInId)
        {
            _lastHistoriathCutInId = hud.HistoriathCutInId;
            if (hud.HistoriathCutInId > 0)
                _historiathCutInElapsed = 0f;
        }
        if (!SierokarteCutInTiming.IsActive(_historiathCutInElapsed))
            return;

        DrawHistoriathCutInFrame(dl, screen, s, _historiathCutInElapsed,
            hud.HistoriathRemainingSeconds > 0.1f ? hud.HistoriathRemainingSeconds : 30f);
        _historiathCutInElapsed += dt;
    }

    private void DrawHistoriathCutInFrame(ImDrawListPtr dl, Vector2 screen, float s, float elapsed, float remainingSeconds)
    {
        SierokarteCutInTiming.Evaluate(elapsed, out float enterT, out float exitT, out float alpha, out float flashAlpha, out float sweepFrac);
        if (alpha <= 0.01f) return;

        var violetBright = Violet76;
        var violetMid = Violet54;

        float bandH = 128f * s;
        float bandW = Math.Min(920f * s, screen.X * 0.68f);
        float centerY = 224f * s;
        float slideX = -(1f - enterT) * (bandW + 140f * s) + exitT * (screen.X * 0.35f);
        float left = screen.X * 0.5f - bandW * 0.5f + slideX;
        float top = centerY - bandH * 0.5f;
        float right = left + bandW;
        float bot = top + bandH;
        float skew = 34f * s;

        if (flashAlpha > 0.02f)
        {
            float fh = bandH * (0.45f + 0.55f * flashAlpha);
            QuadGradient(dl,
                new Vector2(0f, centerY - fh * 0.5f), new Vector2(screen.X, centerY - fh * 0.5f),
                new Vector2(screen.X, centerY + fh * 0.5f), new Vector2(0f, centerY + fh * 0.5f),
                Fade(violetBright, 0f), Fade(violetBright, 0.24f * flashAlpha),
                Fade(violetBright, 0.24f * flashAlpha), Fade(violetBright, 0f));
        }

        // Angled Relink cut-in backing plate (deep indigo -> astral violet with warm gold trim).
        var p0 = new Vector2(left + skew, top);
        var p1 = new Vector2(right, top);
        var p2 = new Vector2(right - skew, bot);
        var p3 = new Vector2(left, bot);
        dl.AddQuadFilled(p0 + new Vector2(0, 6f * s), p1 + new Vector2(0, 6f * s), p2 + new Vector2(0, 6f * s), p3 + new Vector2(0, 6f * s), Fade(Tint(Navy12, 175), alpha));
        QuadGradient(dl, p0, p1, p2, p3,
            Fade(Tint(Blue22, 238), alpha), Fade(Tint(Violet27, 226), alpha),
            Fade(Tint(Navy18, 236), alpha), Fade(Tint(Navy18, 244), alpha));

        if (sweepFrac > 0.01f && sweepFrac < 0.99f)
        {
            float sx = float.Lerp(left + skew, right - 40f * s, sweepFrac);
            float sw = 110f * s;
            dl.PushClipRect(new Vector2(left, top), new Vector2(right, bot), true);
            QuadGradient(dl,
                new Vector2(sx, top), new Vector2(sx + sw, top),
                new Vector2(sx + sw - skew, bot), new Vector2(sx - skew, bot),
                Fade(violetBright, 0f), Fade(Violet93, 0.38f * alpha),
                Fade(Violet93, 0.38f * alpha), Fade(violetBright, 0f));
            dl.PopClipRect();
        }

        var portraitCenter = new Vector2(left + 122f * s, centerY - 6f * s);
        Glow(dl, portraitCenter, 108f * s, Fade(violetBright, 0.52f * alpha), 24);
        if (_ui is { } kit)
        {
            if (kit.Ready("shop_gene_circle01_add"))
                kit.Center(dl, "shop_gene_circle01_add", portraitCenter, 0.62f * s, Fade(violetBright, 0.55f * alpha));
            if (kit.Ready("shop_gene_flare01_add"))
                kit.Center(dl, "shop_gene_flare01_add", new Vector2(left + bandW * 0.45f, top + 2f * s), 1.05f * s, Fade(GoldBright, (0.42f + 0.38f * flashAlpha) * alpha));
            if (kit.Ready("shop_gene_particle01_add"))
                kit.Center(dl, "shop_gene_particle01_add", new Vector2(right - 130f * s, centerY), 0.55f * s, Fade(violetBright, 0.5f * alpha));
        }

        dl.AddLine(p0, p1, Fade(violetBright, 0.95f * alpha), 2.4f * s);
        dl.AddLine(p3, p2, Fade(GoldBright, 0.85f * alpha), 2.0f * s);
        dl.AddLine(p0, p3, Fade(violetBright, 0.9f * alpha), 2.2f * s);
        dl.AddLine(p1, p2, Fade(GoldBright, 0.75f * alpha), 1.8f * s);

        float portSize = 152f * s;
        float popScale = 1f + 0.06f * (1f - enterT);
        if (_historiathPortraitSrv != 0 && _historiathPortraitW > 0 && _historiathPortraitH > 0)
        {
            float aspect = _historiathPortraitW / (float)_historiathPortraitH;
            float drawH = portSize * popScale;
            float drawW = drawH * aspect;
            var imMin = new Vector2(portraitCenter.X - drawW * 0.5f, centerY - drawH * 0.54f);
            var imMax = imMin + new Vector2(drawW, drawH);
            dl.AddImage(_historiathPortraitSrv, imMin, imMax, Vector2.Zero, Vector2.One, Fade(White, alpha));
        }
        else
        {
            DrawDiamond(dl, portraitCenter, 54f * s, 54f * s, Fade(Tint(Blue22, 238), alpha), Fade(violetBright, alpha), 2.2f * s);
            DrawSparkle(dl, portraitCenter, 28f * s, Fade(GoldBright, alpha), 0.55f);
        }

        float tx = left + 224f * s;
        float tagY = top + 16f * s;
        var tagW = HexTag(dl, new Vector2(tx, tagY), "CONFLUX ARCHIVIST", s,
            Fade(violetMid, alpha), Fade(Violet42, alpha), Fade(violetBright, alpha), Fade(HudText, alpha));
        var timerTag = $"OPEN  {(int)MathF.Ceiling(remainingSeconds)}s";
        HexTag(dl, new Vector2(tx + tagW + 10f * s, tagY), timerTag, s,
            Fade(Amber68, alpha), Fade(Amber50, alpha), Fade(GoldBright, alpha), Fade(HudText, alpha));

        HudLabel(dl, _title, Font.Title36 * s, new Vector2(tx, top + 44f * s), Fade(violetBright, alpha), "HISTORIATH HAS ARRIVED!", s, bold: true);
        Text(dl, _body, Font.Body * s, new Vector2(tx, top + 88f * s), Fade(HudText, alpha), "Skill Mastery Atelier Open  ·  Approach her to awaken party Skill Masteries");

        DrawSparkle(dl, p0 + new Vector2(10f * s, 2f * s), (10f + 3f * flashAlpha) * s, Fade(White, alpha), 0.5f);
        DrawSparkle(dl, p2 - new Vector2(12f * s, 4f * s), 8f * s, Fade(GoldBright, alpha), 0.45f);
    }

    private void DrawMasteryShop(ImDrawListPtr dl, Vector2 size, float s, HudState hud, HistoriathShopState shop)
    {
        _cardRectCount = 0;
        _masteryRowRects.Clear();
        _masteryPartyTabRects.Clear();
        _masteryBuyRect = default;
        _masteryLeaveRect = default;

        bool freeSandbox = !shop.UsingRealMsp;
        MenuBackdrop(dl, size, 1f);
        var subtitle = freeSandbox
            ? "Training Sandbox Atelier  ·  Awaken & master Hero Skill Masteries for free"
            : "Skill Board Atelier  ·  Awaken & upgrade Hero Skill Masteries with MSP";
        MenuHeader(dl, size, s, "Historiath's Skill Mastery Atelier", subtitle);

        var party = shop.Party ?? [];
        int activeSlot = party.Length > 0 ? Math.Clamp(shop.SelectedPartySlot, 0, party.Length - 1) : 0;
        var activeMember = party.Length > 0
            ? party[activeSlot]
            : new PartyMemberMasteriesView(
                0, "Leader", 0, HeroMasteryKit.Skyfarer, "Skyfarer", "Astral", string.Empty,
                0, SkillMasteryCatalog.MaxSlotsPerMember, 0, SkillMasteryCatalog.MaxTotalRankPerMember, []);

        bool hasVisitLimit = shop.VisitPurchaseLimit > 0;
        int visitsLeft = hasVisitLimit ? Math.Max(0, shop.VisitPurchaseLimit - shop.VisitPurchasesUsed) : 0;
        bool visitLimitReached = hasVisitLimit && shop.VisitPurchasesUsed >= shop.VisitPurchaseLimit;
        string visitText = hasVisitLimit ? $"{visitsLeft} / {shop.VisitPurchaseLimit} LEFT" : "UNLIMITED";

        ShopClockHeader(dl, size, s, "Historiath's Skill Mastery Atelier", shop.ShopSessionRemainingSeconds, shop.ShopSessionTotalSeconds, false,
        [
            ("MSP", freeSandbox ? "SANDBOX FREE" : $"{shop.NativeMsp:N0}"),
            ("PURCHASES", visitText),
            ("HERO", activeMember.Name),
            ("BOARD", $"{activeMember.TotalRank} / {activeMember.MaxTotalRank}"),
        ]);

        var offers = shop.Offers ?? [];
        _masterySelected = offers.Length == 0 ? 0 : Math.Clamp(_masterySelected, 0, offers.Length - 1);

        var leftX = 64f * s;
        var listW = Math.Min(736f * s, size.X * 0.42f);
        var top = 128f * s;

        // ---- party member selector tabs (with hero portraits) ----
        if (party.Length > 0)
        {
            var tx = leftX;
            var ty = top + 2f * s;
            float tabH = 36f * s;
            if (party.Length > 1)
                tx += Keycap(dl, new Vector2(tx, ty + tabH * 0.5f), "<", s) + 10f * s;
            for (int i = 0; i < party.Length; i++)
            {
                var m = party[i];
                var label = $"{m.Name} ({m.TotalRank}/{m.MaxTotalRank})";
                var fsz = Font.Label * s;
                float portSz = 24f * s;
                var lw = Measure(_body, fsz, label).X + portSz + 32f * s;
                var tmin = new Vector2(tx, ty);
                var tmax = new Vector2(tx + lw, ty + tabH);
                bool active = i == activeSlot;
                if (active)
                {
                    dl.AddQuadFilled(tmin + new Vector2(10f * s, 0), new Vector2(tmax.X, tmin.Y), new Vector2(tmax.X - 10f * s, tmax.Y), new Vector2(tmin.X, tmax.Y), Tint(Violet27, 244));
                    dl.AddLine(tmin + new Vector2(10f * s, 0), new Vector2(tmax.X, tmin.Y), Fade(GoldBright, 0.8f), 1.4f * s);
                    DrawHeroPortrait(dl, new Vector2(tmin.X + 24f * s, ty + tabH * 0.5f), portSz, m.PortraitKey, m.Element, s, 1f);
                    TextBold(dl, _body, fsz, new Vector2(tmin.X + 40f * s, ty + (tabH - fsz) * 0.5f - 1f * s), GoldBright, label, s * 0.5f);
                    DrawDiamond(dl, new Vector2((tmin.X + tmax.X) * 0.5f, tmax.Y + 7f * s), 3.2f * s, 3.2f * s, Violet70);
                }
                else
                {
                    bool hovered = i == _masteryPartyTabHovered;
                    if (hovered)
                        dl.AddQuadFilled(tmin + new Vector2(10f * s, 0), new Vector2(tmax.X, tmin.Y), new Vector2(tmax.X - 10f * s, tmax.Y), new Vector2(tmin.X, tmax.Y), Tint(Violet88, 165));
                    DrawHeroPortrait(dl, new Vector2(tmin.X + 24f * s, ty + tabH * 0.5f), portSz, m.PortraitKey, m.Element, s, hovered ? 0.95f : 0.78f);
                    Text(dl, _body, fsz, new Vector2(tmin.X + 40f * s, ty + (tabH - fsz) * 0.5f - 1f * s), Ink, label);
                }
                _masteryPartyTabRects.Add((new Vector4(tmin.X, tmin.Y, tmax.X, tmax.Y), m.Slot));
                tx += lw + 4f * s;
            }
            if (party.Length > 1)
                Keycap(dl, new Vector2(tx + 8f * s, ty + tabH * 0.5f), ">", s);
            top += 54f * s;
        }

        // ---- Active Hero Kit Banner above the 3 Hero-Specific Masteries ----
        float bannerH = 68f * s;
        var bnrMin = new Vector2(leftX, top);
        var bnrMax = new Vector2(leftX + listW, top + bannerH);
        var elCol = ElementColor(activeMember.Element);
        FrostPanel(dl, bnrMin, bnrMax, s, Frost.Normal);
        dl.AddRectFilled(bnrMin, new Vector2(bnrMin.X + 5f * s, bnrMax.Y), elCol, 2f * s);
        dl.AddRect(bnrMin, bnrMax, Fade(elCol, 0.62f), 3f * s, ImDrawFlags.None, 1.2f * s);

        float heroPortSz = 52f * s;
        DrawHeroPortrait(dl, new Vector2(bnrMin.X + 16f * s + heroPortSz * 0.5f, bnrMin.Y + bannerH * 0.5f), heroPortSz, activeMember.PortraitKey, activeMember.Element, s);
        float htx = bnrMin.X + 28f * s + heroPortSz;
        string heroHeading = string.Equals(activeMember.Name, activeMember.HeroTitle, StringComparison.OrdinalIgnoreCase)
            ? activeMember.Name
            : $"{activeMember.Name}  ·  {activeMember.HeroTitle} Kit";
        TextBold(dl, _body, Font.Lead * s, new Vector2(htx, bnrMin.Y + 10f * s), Ink, FitText(_body, Font.Lead * s, heroHeading, listW - (htx - leftX) - 180f * s), s * 0.7f);

        float bTagY = bnrMin.Y + 38f * s;
        var elDark = Lerp(elCol, Navy18, 0.45f);
        float elW = HexTag(dl, new Vector2(htx, bTagY), activeMember.Element.ToUpperInvariant(), s, elCol, elDark, Tint(White, 220), HudText);
        HexTag(dl, new Vector2(htx + elW + 8f * s, bTagY), "3 HERO MASTERIES", s, Violet42, Violet27, Violet84, HudText);

        AlignRight(dl, _body, Font.Body * s, new Vector2(bnrMax.X - 16f * s, bnrMin.Y + 13f * s), InkGold, $"{activeMember.TotalRank} / {activeMember.MaxTotalRank} Tiers");
        AlignRight(dl, _small, Font.Caption * s, new Vector2(bnrMax.X - 16f * s, bnrMin.Y + 40f * s), InkSoft, $"{activeMember.EquippedCount} / {activeMember.MaxSlots} Awakened");
        top += bannerH + 14f * s;

        // ---- 3 Hero-Specific Skill Mastery offer rows (Insight / Essence / Crux) ----
        var rowH = 136f * s;
        var rowStep = 148f * s;
        for (int i = 0; i < offers.Length; i++)
        {
            var offer = offers[i];
            var p = new Vector2(leftX, top + i * rowStep);
            var q = p + new Vector2(listW, rowH);
            _masteryRowRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));
            DrawMasteryOfferRow(dl, p, q, s, offer, i == _masterySelected, freeSandbox, visitLimitReached,
                SinceGain(Watched.MasteryRank, shop.ShopId * 64 + activeSlot * 16 + i, offer.CurrentRank));
        }

        // Leave Atelier secondary button under the 3 Mastery rows
        var leaveTop = top + Math.Max(3, offers.Length) * rowStep + 14f * s;
        var leaveMaxY = Math.Min(size.Y - 74f * s, leaveTop + 48f * s);
        if (leaveMaxY - leaveTop >= 32f * s)
        {
            var lMin = new Vector2(leftX, leaveTop);
            var lMax = new Vector2(leftX + 260f * s, leaveMaxY);
            _masteryLeaveRect = new Vector4(lMin.X, lMin.Y, lMax.X, lMax.Y);
            DrawMasteryLeaveButton(dl, lMin, lMax, s, _masteryLeaveHovered);
        }

        // ---- detail panel (right column: all 3 progressive tier cards) ----
        var dMin = new Vector2(leftX + listW + 40f * s, 128f * s);
        var dMax = new Vector2(size.X - 64f * s, size.Y - 74f * s);
        if (offers.Length > 0)
            DrawMasteryDetailPanel(dl, dMin, dMax, s, offers[_masterySelected], activeMember, shop);

        var prompts = new List<Prompt> { new(["^", "v"], "Select Mastery") };
        if (party.Length > 1) prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Party Member"));
        var canBuy = offers.Length > 0 && offers[_masterySelected].CanInstall && !visitLimitReached;
        prompts.Add(new(["Enter", "(A)"], "Awaken / Upgrade", canBuy));
        prompts.Add(new(["Esc", "(B)"], "Leave Atelier"));
        LegendBar(dl, size, s, prompts);

        var mouse = ReadMouseInDisplaySpace(size);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            Pointer(dl, mouse, s);
        _ = hud;
    }

    private void DrawMasteryOfferRow(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, SkillMasteryOfferView offer, bool selected, bool freeSandbox, bool visitLimitReached,
        (float Pop, float Light) gain)
    {
        var h = q.Y - p.Y;
        bool maxed = offer.CurrentRank >= offer.MaxRank;
        bool limitBlocked = !maxed && (visitLimitReached || string.Equals(offer.BlockReason, "Visit Limit Reached", StringComparison.OrdinalIgnoreCase));
        bool canInstall = offer.CanInstall && !visitLimitReached;

        if (selected) SelectionBar(dl, p, q, s);
        else FrostRow(dl, p, q, limitBlocked ? 0.72f : 1f);
        DrawGainLight(dl, p, q, s, gain.Light);

        var styleCol = MasteryStyleColor(offer.Style);
        if (!selected)
            dl.AddRectFilled(p, new Vector2(p.X + 4f * s, q.Y), maxed ? InkGold : styleCol, 2f * s);

        var ink = selected ? White : Ink;
        var soft = selected ? Slate97 : InkSoft;
        var iconSize = Math.Min(86f * s, h - 28f * s);
        var ic = new Vector2(p.X + 18f * s + iconSize * 0.5f, p.Y + h * 0.5f);
        DrawMasteryIcon(dl, ic, iconSize, offer.SigilSprite, offer.SkillSprite, offer.Style, Math.Max(1, offer.CurrentRank > 0 ? offer.CurrentRank : offer.NextRank), s, limitBlocked ? 0.68f : offer.CurrentRank > 0 || selected ? 1f : 0.85f);

        var tx = p.X + 32f * s + iconSize;
        float rightReserved = 152f * s;
        float maxTextW = Math.Max(120f * s, q.X - tx - rightReserved);

        var styleText = SkillMasteryCatalog.StyleLabel(offer.Style).ToUpperInvariant();
        var stDark = Lerp(styleCol, Navy18, 0.45f);
        float stW = HexTag(dl, new Vector2(tx, p.Y + 12f * s), styleText, s, styleCol, stDark, Tint(White, 215), HudText);
        TextBold(dl, _body, Font.Lead * s, new Vector2(tx + stW + 10f * s, p.Y + 10f * s), ink,
            FitText(_body, Font.Lead * s, offer.Name, maxTextW - stW - 10f * s), s * 0.7f);

        Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + 42f * s), soft, FitText(_small, Font.Caption * s, offer.TriggerLabel, maxTextW));

        string tierLine;
        if (maxed)
        {
            tierLine = "All 3 Progressive Tiers Mastered";
        }
        else
        {
            int nextIdx = Math.Clamp(offer.NextRank - 1, 0, Math.Max(0, offer.Tiers.Length - 1));
            string nextTitle = offer.Tiers.Length > 0 ? offer.Tiers[nextIdx].Title : $"Tier {RomanTier(offer.NextRank)}";
            tierLine = $"Next Tier {RomanTier(offer.NextRank)}: {nextTitle}";
        }
        Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + 64f * s), selected ? GoldBright : maxed ? InkGold : InkCyan, FitText(_small, Font.Caption * s, tierLine, maxTextW));

        var pipsY = p.Y + h - 24f * s;
        int pipsFrom = dl.VtxBuffer.Size;
        var pipsW = DrawMasteryRankPips(dl, new Vector2(tx, pipsY), offer.MaxRank, offer.CurrentRank, canInstall ? offer.NextRank - 1 : -1, 6.2f * s, s, selected);
        var rankCaption = offer.CurrentRank == 0
            ? "AWAKEN  ·  TIER I"
            : maxed
                ? "MASTERED  ·  TIER III"
                : $"TIER {RomanTier(offer.CurrentRank)}  >  TIER {RomanTier(offer.NextRank)}";
        Text(dl, _small, Font.Caption * s, new Vector2(tx + pipsW + 10f * s, pipsY - 8f * s),
            offer.CurrentRank > 0 && !maxed ? (selected ? GoldBright : InkGold) : soft, rankCaption);
        WarpVertices(dl, pipsFrom, new(tx, pipsY), GainPop(gain.Pop), 1f);

        var right = q.X - 18f * s;
        if (maxed)
        {
            var tw = MeasureHexTag("MAX TIER III", s);
            HexTag(dl, new Vector2(right - tw, p.Y + h * 0.5f - 11f * s), "MAX TIER III", s, Amber74, Amber60, Amber94, HudText);
        }
        else if (limitBlocked)
        {
            var tw = MeasureHexTag("LIMIT", s);
            HexTag(dl, new Vector2(right - tw, p.Y + h * 0.5f - 18f * s), "LIMIT", s, Red43, Rose34, Rose87, HudText);
            AlignRight(dl, _small, Font.Caption * s, new Vector2(right, p.Y + h * 0.5f + 10f * s), selected ? Rose93 : InkRed, "Visit Limit Reached");
        }
        else if (freeSandbox)
        {
            var tw = MeasureHexTag("SANDBOX FREE", s);
            HexTag(dl, new Vector2(right - tw, p.Y + h * 0.5f - 11f * s), "SANDBOX FREE", s, Blue54, Blue37, CyanBright, HudText);
        }
        else
        {
            var price = $"{offer.PriceMsp:N0} MSP";
            var pcol = offer.Affordable ? (selected ? White : Ink) : (selected ? Rose90b : InkRed);
            var pw = Measure(_body, Font.Value * s, price).X;
            TextBold(dl, _body, Font.Value * s, new Vector2(right - pw, p.Y + h * 0.5f - 12f * s), pcol, price, s * 0.7f);
            DrawMspGem(dl, new Vector2(right - pw - 14f * s, p.Y + h * 0.5f), 8.5f * s, s);
            if (!canInstall && !string.IsNullOrEmpty(offer.BlockReason))
                AlignRight(dl, _small, Font.Caption * s, new Vector2(right, p.Y + h * 0.5f + 13f * s), selected ? Rose93 : InkRed, offer.BlockReason);
        }
    }

    private void DrawMasteryDetailPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, SkillMasteryOfferView offer, PartyMemberMasteriesView member, HistoriathShopState shop)
    {
        bool maxed = offer.CurrentRank >= offer.MaxRank;
        bool isMaxTarget = maxed || offer.NextRank >= offer.MaxRank;
        FrostPanel(dl, min, max, s, maxed ? Frost.Gold : Frost.Normal);
        DrawOrnateFrame(dl, min, max, 0, isMaxTarget ? Fade(InkGold, 0.85f) : Fade(Violet54, 0.78f), s, 6f, 34f);
        var w = max.X - min.X;
        DrawDamask(dl, new Vector2(max.X - w * 0.22f, min.Y + (max.Y - min.Y) * 0.42f), w * 0.5f, (max.Y - min.Y) * 0.7f, Tint(Violet61, 26), 1.6f * s);

        var styleTint = MasteryStyleColor(offer.Style);
        var ic = new Vector2(min.X + 76f * s, min.Y + 74f * s);
        Glow(dl, ic, 64f * s, Fade(maxed ? GoldBright : styleTint, 0.52f), 24);
        dl.AddCircle(ic, 48f * s, Fade(maxed ? InkGold : InkFaint, 0.48f), 40, 1f * s);
        DrawMasteryIcon(dl, ic, 84f * s, offer.SigilSprite, offer.SkillSprite, offer.Style, offer.NextRank, s, 1f);

        var tx = min.X + 144f * s;
        var titleMaxW = max.X - tx - 32f * s;
        var titleFit = FitText(_title, Font.Title32 * s, offer.Name, titleMaxW);
        TextBold(dl, _title, Font.Title32 * s, new Vector2(tx, min.Y + 22f * s), maxed ? InkGold : Ink, titleFit, s);

        var tagY = min.Y + 64f * s;
        var stDark = Lerp(styleTint, Navy18, 0.48f);
        float tagX = tx;
        tagX += HexTag(dl, new Vector2(tagX, tagY), SkillMasteryCatalog.StyleLabel(offer.Style).ToUpperInvariant(), s, styleTint, stDark, Tint(White, 220), HudText) + 8f * s;
        tagX += HexTag(dl, new Vector2(tagX, tagY), offer.TriggerLabel.ToUpperInvariant(), s, Blue43, Blue32, CyanBright, HudText) + 8f * s;
        var elCol = ElementColor(member.Element);
        HexTag(dl, new Vector2(tagX, tagY), member.HeroTitle.ToUpperInvariant(), s, elCol, Lerp(elCol, Navy18, 0.48f), Tint(White, 220), HudText);

        var rankY = min.Y + 98f * s;
        var rankLabel = offer.CurrentRank == 0
            ? "Unawakened  >  Tier I"
            : maxed
                ? "Mastered  (Tier III / III)"
                : $"Tier {RomanTier(offer.CurrentRank)}  >  Tier {RomanTier(offer.NextRank)}";
        Text(dl, _body, Font.Label * s, new Vector2(tx, rankY), maxed ? InkGold : InkSoft, rankLabel);
        float rlW = Measure(_body, Font.Label * s, rankLabel).X;
        DrawMasteryRankPips(dl, new Vector2(tx + rlW + 14f * s, rankY + 9f * s), offer.MaxRank, offer.CurrentRank, offer.CanInstall ? offer.NextRank - 1 : -1, 6f * s, s, onDark: false);

        var ex0 = min.X + 34f * s;
        var ex1 = max.X - 34f * s;
        float summaryY = min.Y + 132f * s;
        Text(dl, _small, Font.Caption * s, new Vector2(ex0, summaryY), InkSoft, FitText(_small, Font.Caption * s, offer.Description, ex1 - ex0));

        // ---- 3 Progressive Tier Cards (Tier I / Tier II / Tier III) ----
        var buttonTop = max.Y - 98f * s;
        var costTop = buttonTop - 72f * s;
        float cardsTop = SectionTab(dl, new Vector2(ex0 - 6f * s, summaryY + 24f * s),
            "Progressive Mastery Tiers (Cumulative)", ex1, s, "Every Tier Unlocks a New Mechanic") + 6f * s;

        bool freeSandbox = !shop.UsingRealMsp;
        var tiers = offer.Tiers ?? [];
        int tierCount = Math.Max(1, tiers.Length);
        float cardGap = 10f * s;
        float availCardsH = Math.Max(180f * s, costTop - 10f * s - cardsTop);
        float tierCardH = (availCardsH - cardGap * (tierCount - 1)) / tierCount;

        for (int i = 0; i < tiers.Length; i++)
        {
            var t = tiers[i];
            var cMin = new Vector2(ex0, cardsTop + i * (tierCardH + cardGap));
            var cMax = new Vector2(ex1, cMin.Y + tierCardH);
            int state = t.Tier <= offer.CurrentRank ? 1
                : (!maxed && t.Tier == offer.NextRank) ? 2
                : 0;
            DrawMasteryTierCard(dl, cMin, cMax, s, t, state, freeSandbox, styleTint);
        }

        bool hasVisitLimit = shop.VisitPurchaseLimit > 0;
        bool visitLimitReached = hasVisitLimit && shop.VisitPurchasesUsed >= shop.VisitPurchaseLimit;
        bool canInstall = offer.CanInstall && !visitLimitReached;
        bool isLimitBlocked = !maxed && (visitLimitReached || string.Equals(offer.BlockReason, "Visit Limit Reached", StringComparison.OrdinalIgnoreCase));

        // ---- Cost & MSP Wallet ----
        var costText = maxed
            ? "-"
            : freeSandbox
                ? "0 MSP (Sandbox Free)"
                : $"{offer.PriceMsp:N0} MSP";
        LeaderRow(dl, ex0, ex1, costTop, 32f * s, "Cost", costText, InkSoft,
            maxed ? InkSoft : offer.Affordable ? Ink : InkRed, s, Violet63);
        var walletAfter = freeSandbox
            ? "Sandbox Mode (MSP untouched)"
            : !canInstall || offer.PriceMsp <= 0
                ? $"{shop.NativeMsp:N0} MSP"
                : $"{shop.NativeMsp:N0}  >  {shop.NativeMsp - offer.PriceMsp:N0} MSP";
        LeaderRow(dl, ex0, ex1, costTop + 32f * s, 32f * s, "MSP Wallet", walletAfter, InkSoft, Ink, s, Violet63);

        // ---- Awaken / Upgrade / Max button ----
        var bMin = new Vector2(ex0, buttonTop);
        var bMax = new Vector2(ex1, max.Y - 38f * s);
        _masteryBuyRect = new Vector4(bMin.X, bMin.Y, bMax.X, bMax.Y);
        if (canInstall)
        {
            SelectionBar(dl, bMin, bMax, s);
            if (_masteryBuyHovered) dl.AddRectFilled(bMin, bMax, Tint(White, 42), 2f * s);
        }
        else if (isLimitBlocked)
        {
            dl.AddRectFilledMultiColor(bMin, bMax, Tint(Rose90, 228), Tint(Rose90, 228), Tint(Slate87, 228), Tint(Slate87, 228));
            dl.AddRect(bMin, bMax, Fade(InkRed, 0.72f), 2f * s, ImDrawFlags.None, 1.2f * s);
        }
        else
        {
            dl.AddRectFilledMultiColor(bMin, bMax, Tint(Slate87, 220), Tint(Slate87, 220), Tint(Slate81, 220), Tint(Slate81, 220));
            dl.AddRect(bMin, bMax, Tint(Slate75, 220), 2f * s, ImDrawFlags.None, 1f * s);
        }

        var btnLabel = canInstall
            ? (offer.CurrentRank switch
            {
                0 => $"Awaken Tier I on {member.Name}",
                1 => $"Refine to Tier II on {member.Name}",
                _ => $"Master Tier III on {member.Name}"
            })
            : maxed
                ? "Mastered (Tier III)"
                : isLimitBlocked
                    ? (hasVisitLimit ? $"Visit Limit Reached  ({shop.VisitPurchasesUsed} / {shop.VisitPurchaseLimit})" : "Visit Limit Reached")
                    : (offer.BlockReason ?? "Unavailable");
        var bh = bMax.Y - bMin.Y;
        var lsz = Font.Value * s;
        var lw = Measure(_body, lsz, btnLabel).X;
        var keysW = canInstall ? MeasureKeycap("Enter", s) + 4f * s + MeasurePadGlyph("A", s) + 12f * s : 0f;
        var startX = (bMin.X + bMax.X) * 0.5f - (keysW + lw) * 0.5f;
        if (canInstall)
        {
            var kx = startX;
            kx += Keycap(dl, new Vector2(kx, bMin.Y + bh * 0.5f), "Enter", s) + 4f * s;
            PadGlyph(dl, new Vector2(kx, bMin.Y + bh * 0.5f), "A", s);
        }
        TextBold(dl, _body, lsz, new Vector2(startX + keysW, bMin.Y + (bh - lsz) * 0.5f - 1f * s),
            canInstall ? White : isLimitBlocked ? InkRed : InkSoft, btnLabel, s);

        if (!string.IsNullOrEmpty(shop.Message))
        {
            var msgY = bMax.Y + 7f * s;
            var mcol = shop.MessageKind == 1 ? InkGreen : shop.MessageKind == 2 ? InkRed : InkSoft;
            var fit = FitText(_body, Font.Label * s, shop.Message, w - 80f * s);
            var mw = Measure(_body, Font.Label * s, fit).X;
            var mx = (bMin.X + bMax.X) * 0.5f - mw * 0.5f;
            if (shop.MessageKind != 0)
                DrawDiamond(dl, new Vector2(mx - 10f * s, msgY + 8f * s), 3.6f * s, 3.6f * s, mcol);
            Text(dl, _body, Font.Label * s, new Vector2(mx, msgY), mcol, fit);
        }
    }

    /// <summary>
    /// Shared progressive Tier card renderer used by Historiath's Atelier and the Town Hub Hero Masteries Codex.
    /// <paramref name="state"/>: 0 = locked/preview, 1 = active/owned, 2 = next unlock / highlighted.
    /// </summary>
    private void DrawMasteryTierCard(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, SkillMasteryTierView tier, int state, bool freeSandbox, uint styleTint, bool hovered = false, bool preview = false)
    {
        bool isThree = tier.Tier >= SkillMasteryCatalog.MaxRank;
        uint accent = isThree ? InkGold : styleTint;
        uint bgTop, bgBot, borderCol, leftBar;
        float borderThick = 1.2f * s;

        if (state == 2) // Next Unlock / Highlighted
        {
            bgTop = isThree ? Tint(Cream97, 242) : Tint(Slate97, 242);
            bgBot = isThree ? Tint(Amber94b, 242) : Tint(Slate93, 242);
            borderCol = isThree ? GoldBright : InkCyan;
            leftBar = isThree ? InkGold : InkCyan;
            borderThick = 1.8f * s;
        }
        else if (state == 1) // Active / Unlocked
        {
            bgTop = isThree ? Tint(Cream97, 228) : Tint(Violet96, 228);
            bgBot = isThree ? Tint(Amber94b, 228) : Tint(Violet93b, 228);
            borderCol = Fade(accent, 0.78f);
            leftBar = accent;
        }
        else // Locked / Preview
        {
            bgTop = hovered ? Tint(Slate97, 215) : Tint(Slate95, 178);
            bgBot = hovered ? Tint(Slate94, 215) : Tint(Slate93, 178);
            borderCol = hovered ? Fade(InkCyan, 0.75f) : Fade(InkFaint, 0.58f);
            leftBar = Fade(accent, hovered ? 0.85f : 0.45f);
        }

        dl.AddRectFilledMultiColor(min, max, bgTop, bgTop, bgBot, bgBot);
        dl.AddRectFilled(min, new Vector2(min.X + 4.5f * s, max.Y), leftBar, 2f * s);
        dl.AddRect(min, max, borderCol, 4f * s, ImDrawFlags.None, borderThick);

        float padX = 14f * s;
        float padY = 8f * s;
        float cardH = max.Y - min.Y;
        string tierRoman = RomanTier(tier.Tier);
        string verb = tier.Tier switch { 1 => "AWAKEN", 2 => "REFINE", _ => "MASTER" };

        string badgeText;
        uint bL, bR, bRim, bTxt;
        if (state == 1)
        {
            badgeText = "ACTIVE";
            bL = isThree ? Amber74 : Green54;
            bR = isThree ? Amber55 : Green41;
            bRim = isThree ? GoldBright : Green91;
            bTxt = HudText;
        }
        else if (state == 2)
        {
            badgeText = preview ? $"PREVIEW · {tier.CostMsp:N0} MSP"
                : freeSandbox ? "NEXT · FREE" : $"NEXT · {tier.CostMsp:N0} MSP";
            bL = isThree ? Amber68 : Blue54;
            bR = isThree ? Amber55 : Blue43;
            bRim = isThree ? GoldBright : CyanBright;
            bTxt = HudText;
        }
        else
        {
            badgeText = freeSandbox ? "PREVIEW · FREE" : $"{tier.CostMsp:N0} MSP";
            bL = Tint(Slate55, 210);
            bR = Tint(Slate46, 210);
            bRim = Tint(Slate81, 200);
            bTxt = HudText;
        }

        float badgeW = MeasureHexTag(badgeText, s);
        HexTag(dl, new Vector2(max.X - padX - badgeW, min.Y + padY - 1f * s), badgeText, s, bL, bR, bRim, bTxt);

        string header = $"TIER {tierRoman} · {verb}  -  {tier.Title}";
        float hdrMaxW = Math.Max(80f * s, (max.X - min.X) - padX * 2f - badgeW - 12f * s);
        uint hdrCol = state == 0 ? InkSoft : isThree ? InkGold : Ink;
        TextBold(dl, _body, Font.Label * s, new Vector2(min.X + padX, min.Y + padY), hdrCol, FitText(_body, Font.Label * s, header, hdrMaxW), s * 0.55f);

        float descTop = min.Y + padY + 25f * s;
        float availDescH = Math.Max(18f * s, max.Y - padY - descTop);
        float descSz = preview || cardH >= 130f * s ? Font.Label * s : Font.Caption * s;
        float lineStep = descSz * 1.24f;
        int maxLines = Math.Clamp((int)MathF.Floor(availDescH / Math.Max(1f, lineStep)), 1, 5);
        Paragraph(dl, _small, descSz, new Vector2(min.X + padX, descTop), (max.X - min.X) - padX * 2f,
            state == 0 ? InkSoft : Ink, tier.Description, 1.24f, maxLines);
    }

    private static string RomanTier(int tier) => tier switch
    {
        1 => "I",
        2 => "II",
        _ => "III",
    };

    private void DrawMasteryLeaveButton(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, bool hovered)
    {
        var h = max.Y - min.Y;
        if (hovered)
        {
            SelectionBar(dl, min, max, s);
        }
        else
        {
            dl.AddRectFilledMultiColor(min, max, Tint(Violet27, 228), Tint(Violet27, 228), Tint(Navy18, 238), Tint(Blue22, 238));
            dl.AddRect(min, max, Fade(Violet78, 0.72f), 2f * s, ImDrawFlags.None, 1.2f * s);
        }
        var label = "Leave Atelier";
        var lsz = Font.Body * s;
        var keyW = MeasureKeycap("Esc", s) + 10f * s;
        var lw = Measure(_body, lsz, label).X;
        var sx = (min.X + max.X) * 0.5f - (keyW + lw) * 0.5f;
        Keycap(dl, new Vector2(sx, min.Y + h * 0.5f), "Esc", s);
        TextBold(dl, _body, lsz, new Vector2(sx + keyW, min.Y + (h - lsz) * 0.5f - 1f * s), White, label, s * 0.7f);
    }

    private static void DrawMasteryIcon(ImDrawListPtr dl, Vector2 center, float size, string sigilSprite, string skillSprite, SkillMasteryStyle style, int rank, float s, float alpha)
    {
        var col = MasteryStyleColor(style);
        if (rank >= SkillMasteryCatalog.MaxRank)
            Glow(dl, center, size * 0.68f, Fade(GoldBright, 0.45f * alpha), 20);
        if (DrawNativeRuneSigil(dl, center, size, sigilSprite, skillSprite, alpha))
            return;

        var r = size * 0.44f;
        Glow(dl, center, r * 1.45f, Fade(col, 0.38f * alpha), 18);
        DrawDiamond(dl, center, r, r, Fade(Lerp(col, Navy18, 0.38f), alpha), Fade(rank >= SkillMasteryCatalog.MaxRank ? GoldBright : col, alpha), 1.6f * s);
        DrawDiamond(dl, center, r * 0.66f, r * 0.66f, Fade(col, 0.92f * alpha), Fade(Tint(White, 210), alpha), 1f * s);
        DrawSparkle(dl, center - new Vector2(r * 0.22f, r * 0.22f), r * 0.32f, Fade(White, alpha), 0.5f);
    }

    private static float DrawMasteryRankPips(ImDrawListPtr dl, Vector2 leftCenter, int max, int filled, int highlight, float r, float s, bool onDark)
    {
        float step = r * 2.8f;
        var accent = Violet63;
        for (int i = 0; i < max; i++)
        {
            var c = new Vector2(leftCenter.X + r + i * step, leftCenter.Y);
            if (i == highlight)
            {
                Glow(dl, c, r * 2.6f, Fade(GoldBright, 0.65f), 14);
                DrawDiamond(dl, c, r * 1.15f, r * 1.15f, GoldBright, Tint(White, 235), 1.1f * s);
            }
            else if (i < filled)
            {
                DrawDiamond(dl, c, r, r, onDark ? GoldBright : accent, Tint(White, 170), 0.8f * s);
            }
            else
            {
                DrawDiamond(dl, c, r * 0.9f, r * 0.9f, 0, onDark ? Tint(White, 130) : Fade(InkFaint, 0.85f), 1f * s);
            }
        }
        return max * step;
    }

    private static uint MasteryStyleColor(SkillMasteryStyle style) => style switch
    {
        SkillMasteryStyle.Insight => Blue73,
        SkillMasteryStyle.Essence => Violet65,
        SkillMasteryStyle.Crux => Bronze75,
        _ => Violet70,
    };
}
