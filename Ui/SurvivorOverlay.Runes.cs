using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Sierokarte's traveling Knickknack Shack — Rune Emporium UI.
/// Follows Relink's native frosted-menu visual language (NATIVE_UI_STYLE_GUIDE.md):
/// blurred live backdrop, bright frosted panels with ps_cmn_frame01 scroll borders,
/// native common_icon_equip sigil gems &amp; common_icon_skill emblems, shimmering cyan
/// selection bar, party member selector tabs, and Rupie wallet pricing.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private readonly List<(Vector4 Rect, int Row)> _runeRowRects = new(8);
    private readonly List<(Vector4 Rect, int Slot)> _runePartyTabRects = new(4);
    private Vector4 _runeBuyRect;
    private Vector4 _runeLeaveRect;
    private int _runeShopId = -1;
    private int _runeSelected;
    private int _runePartyTabHovered = -1;
    private bool _runeBuyHovered;
    private bool _runeLeaveHovered;
    private int _lastSieroCutInId;
    private float _sieroCutInElapsed = 99f;

    /// <summary>
    /// Non-blocking Relink-styled arrival cut-in banner when Sierokarte spawns on the map.
    /// Slides in from the left with native Sierokarte portrait (cmn_chrvo_np0200_00.wtb) and shop_gene flares.
    /// </summary>
    private void DrawSierokarteCutIn(ImDrawListPtr dl, Vector2 screen, float s, HudState hud)
    {
        var dt = ImGui.GetIO().DeltaTime;
        if (hud.SierokarteCutInId != _lastSieroCutInId)
        {
            _lastSieroCutInId = hud.SierokarteCutInId;
            if (hud.SierokarteCutInId > 0)
                _sieroCutInElapsed = 0f;
        }
        if (!SierokarteCutInTiming.IsActive(_sieroCutInElapsed))
            return;

        DrawSierokarteCutInFrame(dl, screen, s, _sieroCutInElapsed, hud.SierokarteRemainingSeconds > 0.1f ? hud.SierokarteRemainingSeconds : 30f);
        _sieroCutInElapsed += dt;
    }

    private void DrawSierokarteCutInFrame(ImDrawListPtr dl, Vector2 screen, float s, float elapsed, float remainingSeconds)
    {
        SierokarteCutInTiming.Evaluate(elapsed, out float enterT, out float exitT, out float alpha, out float flashAlpha, out float sweepFrac);
        if (alpha <= 0.01f) return;

        float bandH = 128f * s;
        float bandW = Math.Min(920f * s, screen.X * 0.68f);
        float centerY = 224f * s;
        float slideX = -(1f - enterT) * (bandW + 140f * s) + exitT * (screen.X * 0.35f);
        float left = screen.X * 0.5f - bandW * 0.5f + slideX;
        float top = centerY - bandH * 0.5f;
        float right = left + bandW;
        float bot = top + bandH;
        float skew = 34f * s;

        // Subtle golden flash ribbon spanning across screen on arrival impact.
        if (flashAlpha > 0.02f)
        {
            float fh = bandH * (0.45f + 0.55f * flashAlpha);
            QuadGradient(dl,
                new Vector2(0f, centerY - fh * 0.5f), new Vector2(screen.X, centerY - fh * 0.5f),
                new Vector2(screen.X, centerY + fh * 0.5f), new Vector2(0f, centerY + fh * 0.5f),
                Fade(GoldBright, 0f), Fade(GoldBright, 0.24f * flashAlpha),
                Fade(GoldBright, 0.24f * flashAlpha), Fade(GoldBright, 0f));
        }

        // Angled Relink cut-in backing plate (deep navy -> royal blue with warm gold accents).
        var p0 = new Vector2(left + skew, top);
        var p1 = new Vector2(right, top);
        var p2 = new Vector2(right - skew, bot);
        var p3 = new Vector2(left, bot);
        dl.AddQuadFilled(p0 + new Vector2(0, 6f * s), p1 + new Vector2(0, 6f * s), p2 + new Vector2(0, 6f * s), p3 + new Vector2(0, 6f * s), Fade(Tint(Navy12, 170), alpha));
        QuadGradient(dl, p0, p1, p2, p3,
            Fade(Tint(Blue22, 236), alpha), Fade(Tint(Blue32, 224), alpha),
            Fade(Tint(Navy18, 234), alpha), Fade(Tint(Navy18, 242), alpha));

        // Animated gold light sweep inside the slanted banner.
        if (sweepFrac > 0.01f && sweepFrac < 0.99f)
        {
            float sx = float.Lerp(left + skew, right - 40f * s, sweepFrac);
            float sw = 110f * s;
            dl.PushClipRect(new Vector2(left, top), new Vector2(right, bot), true);
            QuadGradient(dl,
                new Vector2(sx, top), new Vector2(sx + sw, top),
                new Vector2(sx + sw - skew, bot), new Vector2(sx - skew, bot),
                Fade(GoldBright, 0f), Fade(Amber97, 0.38f * alpha),
                Fade(Amber97, 0.38f * alpha), Fade(GoldBright, 0f));
            dl.PopClipRect();
        }

        // Native shop_gene additive circle & flare behind portrait.
        var portraitCenter = new Vector2(left + 122f * s, centerY - 6f * s);
        Glow(dl, portraitCenter, 108f * s, Fade(GoldBright, 0.50f * alpha), 24);
        if (_ui is { } kit)
        {
            if (kit.Ready("shop_gene_circle01_add"))
                kit.Center(dl, "shop_gene_circle01_add", portraitCenter, 0.62f * s, Fade(GoldBright, 0.55f * alpha));
            if (kit.Ready("shop_gene_flare01_add"))
                kit.Center(dl, "shop_gene_flare01_add", new Vector2(left + bandW * 0.45f, top + 2f * s), 1.05f * s, Fade(GoldBright, (0.45f + 0.4f * flashAlpha) * alpha));
            if (kit.Ready("shop_gene_particle01_add"))
                kit.Center(dl, "shop_gene_particle01_add", new Vector2(right - 130f * s, centerY), 0.55f * s, Fade(Amber97, 0.5f * alpha));
        }

        // Gold border trim along top and bottom edges of the slanted cut-in.
        dl.AddLine(p0, p1, Fade(GoldBright, 0.95f * alpha), 2.4f * s);
        dl.AddLine(p3, p2, Fade(Gold, 0.85f * alpha), 2.0f * s);
        dl.AddLine(p0, p3, Fade(GoldBright, 0.9f * alpha), 2.2f * s);
        dl.AddLine(p1, p2, Fade(CyanBright, 0.7f * alpha), 1.8f * s);

        // Portrait frame on the left (native cmn_chrvo_np0200_00.wtb portrait if loaded, else golden medallion).
        float portSize = 152f * s;
        float popScale = 1f + 0.06f * (1f - enterT);
        var pMin = portraitCenter - new Vector2(portSize * 0.5f * popScale, portSize * 0.52f * popScale);
        var pMax = portraitCenter + new Vector2(portSize * 0.5f * popScale, portSize * 0.48f * popScale);
        if (_sieroPortraitSrv != 0 && _sieroPortraitW > 0 && _sieroPortraitH > 0)
        {
            float aspect = _sieroPortraitW / (float)_sieroPortraitH;
            float drawH = portSize * popScale;
            float drawW = drawH * aspect;
            var imMin = new Vector2(portraitCenter.X - drawW * 0.5f, centerY - drawH * 0.54f);
            var imMax = imMin + new Vector2(drawW, drawH);
            dl.AddImage(_sieroPortraitSrv, imMin, imMax, Vector2.Zero, Vector2.One, Fade(White, alpha));
        }
        else
        {
            DrawDiamond(dl, portraitCenter, 54f * s, 54f * s, Fade(Tint(Umber25, 236), alpha), Fade(GoldBright, alpha), 2.2f * s);
            Coin(dl, portraitCenter, 26f * s, s, alpha);
        }
        _ = pMin; _ = pMax;

        // Text column to the right of Sierokarte's portrait.
        float tx = left + 224f * s;
        float tagY = top + 16f * s;
        var tagW = HexTag(dl, new Vector2(tx, tagY), "TRAVELING MERCHANT", s,
            Fade(Amber74, alpha), Fade(Amber55, alpha), Fade(GoldBright, alpha), Fade(HudText, alpha));
        var timerTag = $"OPEN  {(int)MathF.Ceiling(remainingSeconds)}s";
        HexTag(dl, new Vector2(tx + tagW + 10f * s, tagY), timerTag, s,
            Fade(Blue49, alpha), Fade(Blue37, alpha), Fade(CyanBright, alpha), Fade(HudText, alpha));

        HudLabel(dl, _title, Font.Title36 * s, new Vector2(tx, top + 44f * s), Fade(GoldBright, alpha), "SIEROKARTE HAS ARRIVED!", s, bold: true);
        Text(dl, _body, Font.Body * s, new Vector2(tx, top + 88f * s), Fade(HudText, alpha), "Knickknack Shack Open  ·  Approach her on the map to install Runes");

        // Crisp decorative sparkles.
        DrawSparkle(dl, p0 + new Vector2(10f * s, 2f * s), (10f + 3f * flashAlpha) * s, Fade(White, alpha), 0.5f);
        DrawSparkle(dl, p2 - new Vector2(12f * s, 4f * s), 8f * s, Fade(GoldBright, alpha), 0.45f);
    }

    private void DrawRuneShop(ImDrawListPtr dl, Vector2 size, float s, HudState hud, SierokarteShopState shop)
    {
        _cardRectCount = 0;
        _runeRowRects.Clear();
        _runePartyTabRects.Clear();
        _runeBuyRect = default;
        _runeLeaveRect = default;

        MenuBackdrop(dl, size, 1f);
        MenuHeader(dl, size, s, "Sierokarte's Rune Emporium", "Knickknack Shack  ·  Install & upgrade Runes per party member with Rupies");

        var party = shop.Party ?? [];
        int activeSlot = party.Length > 0 ? Math.Clamp(shop.SelectedPartySlot, 0, party.Length - 1) : 0;
        var activeMember = party.Length > 0
            ? party[activeSlot]
            : new PartyMemberRunesView(0, "Leader", 0, RuneCatalog.MaxSlotsPerMember, []);

        bool hasVisitLimit = shop.VisitPurchaseLimit > 0;
        int visitsLeft = hasVisitLimit ? Math.Max(0, shop.VisitPurchaseLimit - shop.VisitPurchasesUsed) : 0;
        bool visitLimitReached = hasVisitLimit && shop.VisitPurchasesUsed >= shop.VisitPurchaseLimit;
        string visitText = hasVisitLimit ? $"{visitsLeft} / {shop.VisitPurchaseLimit} LEFT" : "UNLIMITED";

        ShopClockHeader(dl, size, s, "Sierokarte's Rune Emporium", shop.ShopSessionRemainingSeconds, shop.ShopSessionTotalSeconds, false,
        [
            ("RUPIES", $"{shop.NativeRupies:N0}"),
            ("PURCHASES", visitText),
            ("MEMBER", activeMember.Name),
            ("RUNES", $"{activeMember.EquippedCount} / {activeMember.MaxSlots}"),
        ]);

        var offers = shop.Offers ?? [];
        _runeSelected = offers.Length == 0 ? 0 : Math.Clamp(_runeSelected, 0, offers.Length - 1);

        var leftX = 64f * s;
        var listW = Math.Min(736f * s, size.X * 0.42f);
        var top = 132f * s;

        // ---- party member selector tabs ----
        if (party.Length > 0)
        {
            var tx = leftX;
            var ty = top + 2f * s;
            if (party.Length > 1)
                tx += Keycap(dl, new Vector2(tx, ty + 16f * s), "<", s) + 10f * s;
            for (int i = 0; i < party.Length; i++)
            {
                var m = party[i];
                var label = $"{m.Name} ({m.EquippedCount}/{m.MaxSlots})";
                var fsz = Font.Body * s;
                var lw = Measure(_body, fsz, label).X + 28f * s;
                var tmin = new Vector2(tx, ty);
                var tmax = new Vector2(tx + lw, ty + 32f * s);
                bool active = i == activeSlot;
                if (active)
                {
                    dl.AddQuadFilled(tmin + new Vector2(10f * s, 0), new Vector2(tmax.X, tmin.Y), new Vector2(tmax.X - 10f * s, tmax.Y), new Vector2(tmin.X, tmax.Y), Tint(Blue32, 240));
                    Text(dl, _body, fsz, tmin + new Vector2(14f * s, 5f * s), GoldBright, label);
                    DrawDiamond(dl, new Vector2((tmin.X + tmax.X) * 0.5f, tmax.Y + 8f * s), 3.2f * s, 3.2f * s, InkCyan);
                }
                else
                {
                    if (i == _runePartyTabHovered)
                        dl.AddQuadFilled(tmin + new Vector2(10f * s, 0), new Vector2(tmax.X, tmin.Y), new Vector2(tmax.X - 10f * s, tmax.Y), new Vector2(tmin.X, tmax.Y), Tint(Slate87b, 145));
                    Text(dl, _body, fsz, tmin + new Vector2(14f * s, 5f * s), Ink, label);
                }
                _runePartyTabRects.Add((new Vector4(tmin.X, tmin.Y, tmax.X, tmax.Y), m.Slot));
                tx += lw + 4f * s;
            }
            if (party.Length > 1)
                Keycap(dl, new Vector2(tx + 8f * s, ty + 16f * s), ">", s);
            top += 52f * s;
        }

        // ---- 4 Rune offer rows ----
        var rowH = 112f * s;
        var rowStep = 122f * s;
        for (int i = 0; i < offers.Length; i++)
        {
            var offer = offers[i];
            var p = new Vector2(leftX, top + i * rowStep);
            var q = p + new Vector2(listW, rowH);
            _runeRowRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));
            DrawRuneOfferRow(dl, p, q, s, offer, i == _runeSelected, visitLimitReached,
                SinceGain(Watched.RuneStars, shop.ShopId * 64 + activeSlot * 16 + i, offer.CurrentStars + (offer.BlockReason == "Purchased" ? 10 : 0)));
        }

        // Leave Shack secondary button under offers
        var leaveTop = top + Math.Max(4, offers.Length) * rowStep + 14f * s;
        var leaveMaxY = Math.Min(size.Y - 74f * s, leaveTop + 48f * s);
        if (leaveMaxY - leaveTop >= 32f * s)
        {
            var lMin = new Vector2(leftX, leaveTop);
            var lMax = new Vector2(leftX + 260f * s, leaveMaxY);
            _runeLeaveRect = new Vector4(lMin.X, lMin.Y, lMax.X, lMax.Y);
            DrawRuneLeaveButton(dl, lMin, lMax, s, _runeLeaveHovered);
        }

        // ---- detail panel (right column) ----
        var dMin = new Vector2(leftX + listW + 40f * s, 132f * s);
        var dMax = new Vector2(size.X - 64f * s, size.Y - 74f * s);
        if (offers.Length > 0)
            DrawRuneDetailPanel(dl, dMin, dMax, s, offers[_runeSelected], activeMember, shop);

        var prompts = new List<Prompt> { new(["^", "v"], "Select Rune") };
        if (party.Length > 1) prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Party Member"));
        var canBuy = offers.Length > 0 && offers[_runeSelected].CanInstall && !visitLimitReached;
        prompts.Add(new(["Enter", "(A)"], "Purchase", canBuy));
        prompts.Add(new(["Esc", "(B)"], "Leave Shack"));
        LegendBar(dl, size, s, prompts);

        var mouse = ReadMouseInDisplaySpace(size);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            Pointer(dl, mouse, s);
        _ = hud;
    }

    private void DrawRuneOfferRow(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, RuneOfferView offer, bool selected, bool visitLimitReached,
        (float Pop, float Light) gain)
    {
        var h = q.Y - p.Y;
        bool purchased = offer.BlockReason == "Purchased";
        bool maxed = offer.CurrentStars >= RuneCatalog.MaxStars;
        bool limitBlocked = !purchased && !maxed && (visitLimitReached || string.Equals(offer.BlockReason, "Visit Limit Reached", StringComparison.OrdinalIgnoreCase));
        bool canInstall = offer.CanInstall && !visitLimitReached;

        if (selected) SelectionBar(dl, p, q, s);
        else FrostRow(dl, p, q, purchased ? 0.65f : limitBlocked ? 0.72f : 1f);
        DrawGainLight(dl, p, q, s, gain.Light);
        if (!selected && offer.ShelfTag == RuneShelfTag.Mystery50)
            dl.AddRectFilled(p, q, Tint(Violet46, 26), 2f * s);

        var ink = selected ? White : Ink;
        var soft = selected ? Slate97 : InkSoft;
        var iconSize = h - 22f * s;
        var ic = new Vector2(p.X + 14f * s + iconSize * 0.5f, p.Y + h * 0.5f);
        DrawRuneIcon(dl, ic, iconSize, offer.SigilSprite, offer.SkillSprite, offer.Category, offer.NextStars, s, purchased ? 0.6f : limitBlocked ? 0.68f : 1f);

        var tx = p.X + 28f * s + iconSize;
        TextBold(dl, _body, Font.Lead * s, new Vector2(tx, p.Y + 12f * s), ink, offer.Name, s * 0.7f);

        // Trigger + cooldown subtitle
        var meta = $"{offer.TriggerLabel}  ·  {offer.CooldownText}";
        Text(dl, _small, Font.Label * s, new Vector2(tx, p.Y + 42f * s), soft, meta);

        // Star pips + upgrade indicator
        var starsY = p.Y + h - 24f * s;
        int starsFrom = dl.VtxBuffer.Size;
        var starW = DrawRuneStars(dl, new Vector2(tx, starsY), RuneCatalog.MaxStars, offer.CurrentStars, canInstall ? offer.NextStars - 1 : -1, 5.2f * s, s, selected);
        var starCaption = offer.ShelfTag == RuneShelfTag.Mystery50
            ? "+1★ RANDOM"
            : offer.CurrentStars == 0
                ? "NEW  ·  1★"
                : maxed
                    ? "MAX  5★"
                    : $"UPGRADE  {offer.CurrentStars}★ > {offer.NextStars}★";
        Text(dl, _small, Font.Caption * s, new Vector2(tx + starW + 10f * s, starsY - 8f * s),
            offer.CurrentStars > 0 && !maxed ? (selected ? GoldBright : InkGold) : soft, starCaption);
        WarpVertices(dl, starsFrom, new(tx, starsY), GainPop(gain.Pop), 1f);

        // Price or status tag on right
        var right = q.X - 18f * s;
        bool showStock = offer.MaxPurchasesPerItem > 1 && !purchased;
        int itemLeft = Math.Max(0, offer.MaxPurchasesPerItem - offer.PurchaseCount);
        string stockLabel = $"STOCK {itemLeft}/{offer.MaxPurchasesPerItem}";
        float stockW = showStock ? MeasureHexTag(stockLabel, s) : 0f;
        if (!purchased && !maxed && offer.ShelfTag == RuneShelfTag.Discount25)
        {
            var sw = MeasureHexTag("-25% SALE", s);
            HexTag(dl, new Vector2(right - sw, p.Y + 6f * s), "-25% SALE", s, Amber74, Amber60, Amber94, HudText);
        }
        else if (!purchased && !maxed && offer.ShelfTag == RuneShelfTag.Mystery50)
        {
            var mw = MeasureHexTag("MYSTERY -50%", s);
            HexTag(dl, new Vector2(right - mw, p.Y + 6f * s), "MYSTERY -50%", s, Violet46, Sky60, Violet88, HudText);
            if (!string.IsNullOrEmpty(offer.MysteryPoolText))
                AlignRight(dl, _small, Font.Caption * s, new Vector2(right - (showStock ? stockW + 10f * s : 0f), p.Y + h - 22f * s),
                    selected ? Violet88 : Violet46, offer.MysteryPoolText);
        }
        if (showStock)
        {
            HexTag(dl, new Vector2(right - stockW, p.Y + h - 28f * s), stockLabel, s, Green54, Green41, Green91, HudText);
        }
        if (purchased)
        {
            var tw = MeasureHexTag("BOUGHT", s);
            HexTag(dl, new Vector2(right - tw, p.Y + h * 0.5f - 11f * s), "BOUGHT", s, Green54, Green41, Green91, HudText);
        }
        else if (maxed)
        {
            var tw = MeasureHexTag("MAX 5★", s);
            HexTag(dl, new Vector2(right - tw, p.Y + h * 0.5f - 11f * s), "MAX 5★", s, Amber74, Amber60, Amber94, HudText);
        }
        else if (limitBlocked)
        {
            var tw = MeasureHexTag("LIMIT", s);
            HexTag(dl, new Vector2(right - tw, p.Y + h * 0.5f - 18f * s), "LIMIT", s, Red43, Rose34, Rose87, HudText);
            AlignRight(dl, _small, Font.Caption * s, new Vector2(right, p.Y + h * 0.5f + 10f * s), selected ? Rose93 : InkRed, "Visit Limit Reached");
        }
        else
        {
            var price = $"{offer.PriceRupies:N0}";
            var pcol = offer.Affordable ? ink : selected ? Rose93 : InkRed;
            var pw = Measure(_body, Font.Lead * s, price).X;
            TextBold(dl, _body, Font.Lead * s, new Vector2(right - pw, p.Y + h * 0.5f - 13f * s), pcol, price, s * 0.7f);
            Coin(dl, new Vector2(right - pw - 15f * s, p.Y + h * 0.5f), 9f * s, s);
            if (!canInstall && !string.IsNullOrEmpty(offer.BlockReason))
                AlignRight(dl, _small, Font.Caption * s, new Vector2(right, p.Y + h * 0.5f + 13f * s), selected ? Rose93 : InkRed, offer.BlockReason);
        }
    }

    private void DrawRuneDetailPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, RuneOfferView offer, PartyMemberRunesView member, SierokarteShopState shop)
    {
        FrostPanel(dl, min, max, s, offer.NextStars >= RuneCatalog.MaxStars ? Frost.Gold : Frost.Normal);
        DrawOrnateFrame(dl, min, max, 0, offer.NextStars >= RuneCatalog.MaxStars ? Fade(InkGold, 0.8f) : Fade(InkFaint, 0.8f), s, 6f, 34f);
        var w = max.X - min.X;
        DrawDamask(dl, new Vector2(max.X - w * 0.22f, min.Y + (max.Y - min.Y) * 0.42f), w * 0.5f, (max.Y - min.Y) * 0.7f, Tint(Blue66, 26), 1.6f * s);

        var accent = RuneCategoryColor(offer.Category);
        var ic = new Vector2(min.X + 98f * s, min.Y + 98f * s);
        Glow(dl, ic, 84f * s, Fade(accent, 0.48f), 26);
        dl.AddCircle(ic, 62f * s, Fade(InkFaint, 0.45f), 44, 1f * s);
        DrawRuneIcon(dl, ic, 108f * s, offer.SigilSprite, offer.SkillSprite, offer.Category, offer.NextStars, s, 1f);

        var tx = min.X + 186f * s;
        var titleMaxW = max.X - tx - 32f * s;
        var titleFit = FitText(_title, Font.Title36 * s, offer.Name, titleMaxW);
        TextBold(dl, _title, Font.Title36 * s, new Vector2(tx, min.Y + 34f * s), Ink, titleFit, s);

        // Category + Trigger tags
        var tagY = min.Y + 84f * s;
        var catW = HexTag(dl, new Vector2(tx, tagY), offer.Category.ToUpperInvariant(), s, Blue37, Blue32, Blue84, HudText);
        var trigW = HexTag(dl, new Vector2(tx + catW + 10f * s, tagY), offer.TriggerLabel.ToUpperInvariant(), s, Blue54, Blue43, Slate92, HudText);
        var shelfTagX = tx + catW + trigW + 20f * s;
        if (offer.ShelfTag == RuneShelfTag.Discount25)
            HexTag(dl, new Vector2(shelfTagX, tagY), "-25% SALE", s, Amber74, Amber60, Amber94, HudText);
        else if (offer.ShelfTag == RuneShelfTag.Mystery50)
            HexTag(dl, new Vector2(shelfTagX, tagY), "MYSTERY -50%", s, Violet46, Sky60, Violet88, HudText);

        // Star quality row
        var starY = min.Y + 128f * s;
        bool isMystery = offer.ShelfTag == RuneShelfTag.Mystery50;
        var starLabel = isMystery
            ? "Effect: A new Rune, or +1★ on one you own"
            : offer.CurrentStars == 0 ? "Quality: 1★ (New)" : $"Quality: {offer.CurrentStars}★  >  {offer.NextStars}★";
        Text(dl, _body, Font.Body * s, new Vector2(tx, starY), InkSoft, starLabel);
        if (!isMystery)
            DrawRuneStars(dl, new Vector2(tx, starY + 32f * s), RuneCatalog.MaxStars, offer.CurrentStars, offer.CanInstall ? offer.NextStars - 1 : -1, 6.2f * s, s, onDark: false);

        var py = Paragraph(dl, _body, Font.Body * s, new Vector2(min.X + 40f * s, min.Y + 190f * s), w - 80f * s, InkSoft, offer.Description, 1.3f, 3);
        if (offer.ShelfTag == RuneShelfTag.Mystery50 && !string.IsNullOrEmpty(offer.MysteryPoolText))
        {
            var poolText = $"Inside: {offer.MysteryPoolText}";
            DrawDiamond(dl, new Vector2(min.X + 46f * s, py + 11f * s), 4f * s, 4f * s, InkCyan);
            Text(dl, _body, Font.Label * s, new Vector2(min.X + 58f * s, py + 1f * s), InkCyan, poolText);
            py += 26f * s;
        }

        var ex0 = min.X + 40f * s;
        var ex1 = max.X - 40f * s;
        var y = SectionTab(dl, new Vector2(ex0 - 6f * s, py + 10f * s),
            isMystery ? "Mystery Sigil Rules" : offer.CurrentStars == 0 ? "Rune Effect  (1★)" : $"Upgrade Scaling  ({offer.CurrentStars}★  >  {offer.NextStars}★)", ex1, s) + 2f * s;
        var lh = 34f * s;
        var buttonTop = max.Y - 102f * s;
        var costTop = buttonTop - 78f * s;

        if (isMystery)
        {
            (string Label, string Value)[] rules =
            [
                ("Flat Price", $"{RuneCatalog.MysterySigilFlatPrice:N0} Rupies, whatever is inside"),
                ("Chance", "The same for every Rune"),
                ("Runes at 5★", "Never inside"),
                ("You Get", "A new Rune, or +1★ on one you own"),
            ];
            foreach (var rule in rules)
            {
                if (y + lh > costTop - 130f * s) break;
                LeaderRow(dl, ex0, ex1, y, lh, rule.Label, rule.Value, InkSoft, Ink, s);
                y += lh;
            }
        }
        else
        {
            foreach (var line in offer.Effects)
            {
                if (y + lh > costTop - 130f * s) break;
                EffectRow(dl, ex0, ex1, y, lh, s, line, maxed: offer.CurrentStars >= RuneCatalog.MaxStars);
                y += lh;
            }
            var runeDef = RuneCatalog.Get(offer.Id);
            if (offer.NextStars < RuneCatalog.MaxStars && runeDef.Lv5CooldownSeconds > 0f && y + lh <= costTop - 130f * s)
            {
                LeaderRow(dl, ex0, ex1, y, lh, "Star 5 Bonus",
                    $"Cooldown {RuneCatalog.CooldownAt(runeDef, RuneCatalog.MaxStars - 1):0.#}s > {runeDef.Lv5CooldownSeconds:0.#}s",
                    InkSoft, InkGold, s, InkGold);
                y += lh;
            }
        }

        // Member's 6 equipped Rune slots
        var slotsHeaderY = Math.Max(y + 10f * s, costTop - 128f * s);
        if (slotsHeaderY + 102f * s <= costTop)
        {
            var sy = SectionTab(dl, new Vector2(ex0 - 6f * s, slotsHeaderY), $"{member.Name}'s Installed Runes", ex1, s, $"{member.EquippedCount} / {member.MaxSlots}");
            DrawMemberRuneSlots(dl, ex0, ex1, sy + 2f * s, 76f * s, s, member);
        }

        bool hasVisitLimit = shop.VisitPurchaseLimit > 0;
        bool visitLimitReached = hasVisitLimit && shop.VisitPurchasesUsed >= shop.VisitPurchaseLimit;
        bool canInstall = offer.CanInstall && !visitLimitReached;
        bool isLimitBlocked = offer.BlockReason != "Purchased" && offer.CurrentStars < RuneCatalog.MaxStars
            && (visitLimitReached || string.Equals(offer.BlockReason, "Visit Limit Reached", StringComparison.OrdinalIgnoreCase));

        // Cost & Rupie balance
        var costText = offer.CurrentStars >= RuneCatalog.MaxStars ? "-" : $"{offer.PriceRupies:N0} Rupies";
        if (offer.ShelfTag == RuneShelfTag.Discount25 && offer.CurrentStars < RuneCatalog.MaxStars)
        {
            long origPrice = RuneCatalog.PriceForStar(offer.NextStars);
            costText = $"{offer.PriceRupies:N0} Rupies  (-25%, was {origPrice:N0})";
        }
        LeaderRow(dl, ex0, ex1, costTop, 34f * s, "Cost", costText, InkSoft,
            offer.CurrentStars >= RuneCatalog.MaxStars ? InkSoft : offer.Affordable ? Ink : InkRed, s, Gold);
        var walletAfter = !canInstall || offer.PriceRupies <= 0
            ? $"{shop.NativeRupies:N0}"
            : $"{shop.NativeRupies:N0}  >  {shop.NativeRupies - offer.PriceRupies:N0}";
        LeaderRow(dl, ex0, ex1, costTop + 34f * s, 34f * s, "Rupies (Wallet)", walletAfter, InkSoft, Ink, s, Gold);

        // Purchase button
        var bMin = new Vector2(ex0, buttonTop);
        var bMax = new Vector2(ex1, max.Y - 40f * s);
        _runeBuyRect = new Vector4(bMin.X, bMin.Y, bMax.X, bMax.Y);
        if (canInstall)
        {
            SelectionBar(dl, bMin, bMax, s);
            if (_runeBuyHovered) dl.AddRectFilled(bMin, bMax, Tint(White, 42), 2f * s);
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
            ? (offer.ShelfTag == RuneShelfTag.Mystery50
                ? $"Unseal on {member.Name}  (+1★ Random)"
                : offer.CurrentStars == 0 ? $"Install on {member.Name}  (1★)" : $"Upgrade {member.Name}'s Rune to {offer.NextStars}★")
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
            var msgY = bMax.Y + 8f * s;
            var mcol = shop.MessageKind == 1 ? InkGreen : shop.MessageKind == 2 ? InkRed : InkSoft;
            var fit = FitText(_body, Font.Label * s, shop.Message, w - 80f * s);
            var mw = Measure(_body, Font.Label * s, fit).X;
            var mx = (bMin.X + bMax.X) * 0.5f - mw * 0.5f;
            if (shop.MessageKind != 0)
                DrawDiamond(dl, new Vector2(mx - 10f * s, msgY + 8f * s), 3.6f * s, 3.6f * s, mcol);
            Text(dl, _body, Font.Label * s, new Vector2(mx, msgY), mcol, fit);
        }
    }

    private void DrawMemberRuneSlots(ImDrawListPtr dl, float x0, float x1, float y, float h, float s, PartyMemberRunesView member)
    {
        int total = Math.Max(1, member.MaxSlots);
        float gap = 8f * s;
        float slotW = (x1 - x0 - gap * (total - 1)) / total;
        var runes = member.Runes ?? [];
        for (int i = 0; i < total; i++)
        {
            var p = new Vector2(x0 + i * (slotW + gap), y);
            var q = p + new Vector2(slotW, h);
            var c = (p + q) * 0.5f;
            if (i < runes.Length)
            {
                var r = runes[i];
                bool maxStar = r.Stars >= RuneCatalog.MaxStars;
                dl.AddRectFilled(p, q, maxStar ? Tint(Cream97, 215) : Tint(Slate98, 215), 4f * s);
                dl.AddRect(p, q, maxStar ? Fade(InkGold, 0.85f) : Fade(InkCyan, 0.65f), 4f * s, ImDrawFlags.None, 1.2f * s);
                DrawRuneIcon(dl, new Vector2(c.X, p.Y + 21f * s), 32f * s, r.SigilSprite, r.SkillSprite, r.Category, r.Stars, s, 1f);
                var shortName = FitText(_small, Font.Caption * s, r.Name, slotW - 8f * s);
                Center(dl, _small, Font.Caption * s, new Vector2(c.X, p.Y + 41f * s), Ink, shortName);
                var starTxt = $"{r.Stars}★";
                Center(dl, _small, Font.Caption * s, new Vector2(c.X, p.Y + 56f * s), maxStar ? InkGold : InkCyan, starTxt);
            }
            else
            {
                dl.AddRectFilled(p, q, Tint(Slate93, 130), 4f * s);
                dl.AddRect(p, q, Fade(InkFaint, 0.55f), 4f * s, ImDrawFlags.None, 1f * s);
                DrawDiamond(dl, c, 9f * s, 9f * s, 0, Fade(InkFaint, 0.6f), 1f * s);
            }
        }
    }

    private void DrawRuneLeaveButton(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, bool hovered)
    {
        var h = max.Y - min.Y;
        if (hovered)
        {
            SelectionBar(dl, min, max, s);
        }
        else
        {
            dl.AddRectFilledMultiColor(min, max, Tint(Blue32, 224), Tint(Blue32, 224), Tint(Navy26, 234), Tint(Navy26, 234));
            dl.AddRect(min, max, Fade(Slate87b, 0.7f), 2f * s, ImDrawFlags.None, 1.2f * s);
        }
        var label = "Leave Shack";
        var lsz = Font.Body * s;
        var keyW = MeasureKeycap("Esc", s) + 10f * s;
        var lw = Measure(_body, lsz, label).X;
        var sx = (min.X + max.X) * 0.5f - (keyW + lw) * 0.5f;
        Keycap(dl, new Vector2(sx, min.Y + h * 0.5f), "Esc", s);
        TextBold(dl, _body, lsz, new Vector2(sx + keyW, min.Y + (h - lsz) * 0.5f - 1f * s), White, label, s * 0.7f);
    }

    private static void DrawRuneIcon(ImDrawListPtr dl, Vector2 center, float size, string sigilSprite, string skillSprite, string category, int stars, float s, float alpha)
    {
        if (stars >= RuneCatalog.MaxStars)
            Glow(dl, center, size * 0.66f, Fade(CyanBright, 0.42f * alpha), 20);
        if (DrawNativeRuneSigil(dl, center, size, sigilSprite, skillSprite, alpha))
            return;

        // Rule 2 procedural fallback: faceted Relink sigil crystal matching the category color & star quality.
        var col = RuneCategoryColor(category);
        var r = size * 0.44f;
        Glow(dl, center, r * 1.45f, Fade(col, 0.35f * alpha), 18);
        DrawDiamond(dl, center, r, r, Fade(Lerp(col, Navy18, 0.35f), alpha), Fade(stars >= 5 ? CyanBright : GoldBright, alpha), 1.6f * s);
        DrawDiamond(dl, center, r * 0.68f, r * 0.68f, Fade(col, 0.9f * alpha), Fade(Tint(White, 210), alpha), 1f * s);
        DrawSparkle(dl, center - new Vector2(r * 0.22f, r * 0.22f), r * 0.32f, Fade(White, alpha), 0.5f);
    }

    private static float DrawRuneStars(ImDrawListPtr dl, Vector2 leftCenter, int max, int filled, int highlight, float r, float s, bool onDark)
    {
        float step = r * 2.5f;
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
                DrawDiamond(dl, c, r, r, onDark ? GoldBright : InkGold, Tint(White, 160), 0.8f * s);
            }
            else
            {
                DrawDiamond(dl, c, r * 0.9f, r * 0.9f, 0, onDark ? Tint(White, 130) : Fade(InkFaint, 0.85f), 1f * s);
            }
        }
        return max * step;
    }

    /// <summary>The same five families, dark enough to read as words on frost.</summary>
    private static uint RuneCategoryInk(string category) => category switch
    {
        "Attack" => InkGold,
        "Defense" => InkCyan,
        "Support" => Plum42,
        "Special" => Violet42,
        _ => Amber42,
    };

    private static uint RuneCategoryColor(string category) => category switch
    {
        "Attack" => Bronze72,
        "Defense" => Sky76,
        "Support" => Rose72,
        "Special" => Violet70,
        _ => Amber81,
    };
}
