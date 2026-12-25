using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

internal sealed partial class SurvivorOverlay
{
    private readonly List<(Vector4 Rect, int Index)> _exchangeCatRects = new(8);
    private readonly List<(Vector4 Rect, int Index)> _exchangeRowRects = new(16);
    private readonly List<(Vector4 Rect, int Delta)> _exchangeStepRects = new(8);
    private Vector4 _exchangeSearchRect;
    private Vector4 _exchangeClearSearchRect;
    private Vector4 _exchangeRarityRect;
    private Vector4 _exchangeBuyRect;
    private Vector4 _exchangeScrollTrackRect;

    private int _exchangeCategory;
    private int _exchangeRarityFilter; // 0 = All, 1..5 = Rarity ★
    private string _exchangeSearch = string.Empty;
    private bool _exchangeSearchFocused;
    private float _exchangeCaretBlink;
    private int _exchangeSelected;
    private int _exchangeScroll;
    private int _exchangeVisible = 9;
    private bool _exchangeScrollFollow = true;
    private bool _exchangeScrollDragging;
    private int _exchangeQuantity = 1;
    private int _exchangeCatHovered = -1;
    private int _exchangeStepHovered = -1;
    private bool _exchangeRarityHovered;
    private bool _exchangeBuyHovered;
    private int _exchangeRepeatVk;
    private float _exchangeRepeatTimer;

    private static readonly (string Label, int Delta)[] ExchangeStepButtons =
    [
        ("-10", -10),
        ("-1", -1),
        ("+1", 1),
        ("+10", 10),
        ("+50", 50),
        ("MAX", int.MaxValue),
    ];

    private ExchangeOfferView[] ExchangeView(HudState hud)
    {
        var offers = hud.ExchangeShop?.Offers ?? [];
        if (offers.Length == 0) return [];
        _exchangeCategory = Math.Clamp(_exchangeCategory, 0, ExchangeCatalog.Categories.Length - 1);
        string? cat = _exchangeCategory == 0 ? null : ExchangeCatalog.Categories[_exchangeCategory];
        string query = _exchangeSearch.Trim();
        bool hasQuery = query.Length > 0;

        var filtered = new List<ExchangeOfferView>(offers.Length);
        foreach (var o in offers)
        {
            if (cat is not null && !string.Equals(o.Item.Category, cat, StringComparison.Ordinal))
                continue;
            if (_exchangeRarityFilter > 0 && o.Item.Rarity != _exchangeRarityFilter)
                continue;
            if (hasQuery &&
                !o.Item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !o.Item.Category.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !o.Item.Code.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            filtered.Add(o);
        }
        return filtered.ToArray();
    }

    private static (string Label, uint L, uint R, uint Rim, uint Accent) ExchangeRarityStyle(int rarity) => rarity switch
    {
        1 => ("COMMON", Slate46, Slate36, Slate87b, Blue66),
        2 => ("UNCOMMON", Green54, Green41, Green84, Green65),
        3 => ("RARE", Blue54, Blue37, CyanBright, Blue63),
        4 => ("EPIC", Violet54, Violet42, Violet84, Violet63),
        _ => ("LEGENDARY", Amber68, Amber55, GoldBright, Amber74),
    };

    private static long MaxRoomForOffer(ExchangeOfferView offer) =>
        Math.Max(0L, (offer.MaxStock - offer.Owned) / Math.Max(1, offer.Item.YieldPerUnit));

    private static int MaxAllowedExchangeQuantity(ExchangeOfferView offer, long bankedGold)
    {
        long afford = offer.Item.GoldCostPerUnit > 0 ? bankedGold / offer.Item.GoldCostPerUnit : 0;
        long room = MaxRoomForOffer(offer);
        return (int)Math.Clamp(Math.Min(afford, room), 1L, 999L);
    }

    internal static string FormatExchangeButtonItemName(ExchangeCatalogItem item) => item.Kind switch
    {
        ExchangeKind.Rupies => "Rupies",
        ExchangeKind.Msp => "MSP",
        _ => StripTrailingBundleSuffix(item.Name),
    };

    private static string StripTrailingBundleSuffix(string name)
    {
        if (!name.EndsWith(')')) return name;
        int open = name.LastIndexOf(" (x", StringComparison.Ordinal);
        if (open <= 0) return name;
        var span = name.AsSpan(open + 3, name.Length - open - 4);
        if (span.IsEmpty) return name;
        foreach (char ch in span)
            if (ch is not (>= '0' and <= '9' or ',')) return name;
        return name[..open];
    }

    private static void DrawExchangeInlineItemIcon(ImDrawListPtr dl, Vector2 center, float size, ExchangeCatalogItem item, uint rarAccent, float alpha)
    {
        if (s_ui is { } kit && kit.TryGet(item.SpriteName, out var sp))
        {
            var img = sp.Image;
            float aspect = img.X / Math.Max(1f, img.Y);
            float drawH = size;
            float drawW = drawH * aspect;
            if (drawW > size)
            {
                drawW = size;
                drawH = drawW / Math.Max(0.1f, aspect);
            }
            var a = new Vector2(center.X - drawW * 0.5f, center.Y - drawH * 0.5f);
            var b = new Vector2(center.X + drawW * 0.5f, center.Y + drawH * 0.5f);
            ImageRect(kit, dl, item.SpriteName, sp, a, b, Fade(White, alpha));
            return;
        }
        DrawDiamond(dl, center, size * 0.34f, size * 0.34f, Fade(rarAccent, alpha));
    }

    private void DrawExchangeConfirmButton(ImDrawListPtr dl, Vector2 btnMin, Vector2 btnMax, float s,
        ExchangeCatalogItem selItem, uint rarAcc, long totalCost, long totalYield, long bankedGold,
        long room, bool atCap, bool overCap, bool affordableQty, bool canExchange)
    {
        float bh = btnMax.Y - btnMin.Y;
        float midY = btnMin.Y + bh * 0.5f;
        float availW = (btnMax.X - btnMin.X) - 28f * s;
        float keysW = canExchange ? MeasureKeycap("Enter", s) + 4f * s + MeasurePadGlyph("A", s) + 12f * s : 0f;
        string itemName = FormatExchangeButtonItemName(selItem);
        float iconAlpha = canExchange ? 1f : 0.78f;

        if (atCap)
        {
            const string capPrefix = "At maximum capacity  ·  ";
            float lsz = Font.Lead * s;
            float iconSz = lsz * 1.18f;
            float iconGap = 6f * s;
            float prefW = Measure(_body, lsz, capPrefix).X;
            string fitItem = FitText(_body, lsz, itemName, Math.Max(32f * s, availW - prefW - iconSz - iconGap));
            float itemW = Measure(_body, lsz, fitItem).X;
            float totalW = prefW + iconSz + iconGap + itemW;
            float x = (btnMin.X + btnMax.X) * 0.5f - totalW * 0.5f;
            float ty = midY - lsz * 0.5f - 1f * s;
            TextBold(dl, _body, lsz, new Vector2(x, ty), InkGold, capPrefix, s);
            x += prefW;
            DrawExchangeInlineItemIcon(dl, new Vector2(x + iconSz * 0.5f, midY), iconSz, selItem, rarAcc, iconAlpha);
            x += iconSz + iconGap;
            TextBold(dl, _body, lsz, new Vector2(x, ty), InkGold, fitItem, s);
            return;
        }

        const string leadText = "Exchange ";
        string costText = $"{totalCost:N0} Gold for ";
        string amountText = $"+{totalYield:N0} ";
        string suffix = overCap ? $"  (max qty {room:N0})"
            : !affordableQty ? $"  (need {totalCost - bankedGold:N0} more)"
            : string.Empty;

        // Pick the largest shared token size that shows the full item name; truncate only the item name if still tight.
        float chosenSize = Font.Body * s;
        foreach (float candidate in new[] { Font.Lead, Font.Value, Font.Body })
        {
            float sz = candidate * s;
            float iSz = sz * 1.18f;
            float iGap = 5f * s;
            float needed = keysW
                + Measure(_body, sz, leadText).X
                + iSz + iGap + Measure(_body, sz, costText).X
                + iSz + iGap + Measure(_body, sz, amountText + itemName).X
                + (suffix.Length > 0 ? Measure(_body, sz, suffix).X : 0f);
            if (needed <= availW)
            {
                chosenSize = sz;
                break;
            }
        }

        float iconSize = chosenSize * 1.18f;
        float iconGap2 = 5f * s;
        float leadW = Measure(_body, chosenSize, leadText).X;
        float costW = Measure(_body, chosenSize, costText).X;
        float amtW = Measure(_body, chosenSize, amountText).X;
        float suffixW = suffix.Length > 0 ? Measure(_body, chosenSize, suffix).X : 0f;
        float fixedW = keysW + leadW + iconSize + iconGap2 + costW + iconSize + iconGap2 + amtW + suffixW;
        string fitName = FitText(_body, chosenSize, itemName, Math.Max(32f * s, availW - fixedW));
        float nameW = Measure(_body, chosenSize, fitName).X;
        float curX = (btnMin.X + btnMax.X) * 0.5f - (fixedW + nameW) * 0.5f;
        float textY = midY - chosenSize * 0.5f - 1f * s;
        uint mainInk = canExchange ? White : Ink;

        if (canExchange)
        {
            float kx = curX;
            kx += Keycap(dl, new Vector2(kx, midY), "Enter", s) + 4f * s;
            PadGlyph(dl, new Vector2(kx, midY), "A", s);
            curX += keysW;
        }

        TextBold(dl, _body, chosenSize, new Vector2(curX, textY), mainInk, leadText, s);
        curX += leadW;

        // NativeCoin draws cmn_main_coin01 at r * 2.3f visible diameter.
        Coin(dl, new Vector2(curX + iconSize * 0.5f, midY), iconSize / 2.3f, s, iconAlpha);
        curX += iconSize + iconGap2;

        TextBold(dl, _body, chosenSize, new Vector2(curX, textY), mainInk, costText, s);
        curX += costW;

        DrawExchangeInlineItemIcon(dl, new Vector2(curX + iconSize * 0.5f, midY), iconSize, selItem, rarAcc, iconAlpha);
        curX += iconSize + iconGap2;

        TextBold(dl, _body, chosenSize, new Vector2(curX, textY), mainInk, amountText + fitName, s);
        curX += amtW + nameW;

        if (suffix.Length > 0)
            TextBold(dl, _body, chosenSize, new Vector2(curX, textY), InkRed, suffix, s);
    }

    private void DrawHubExchangeTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, HudState hud)
    {
        _exchangeCatRects.Clear();
        _exchangeRowRects.Clear();
        _exchangeStepRects.Clear();
        _exchangeSearchRect = default;
        _exchangeClearSearchRect = default;
        _exchangeRarityRect = default;
        _exchangeBuyRect = default;
        _exchangeScrollTrackRect = default;

        float leftX = 64f * s;
        float listW = Math.Min(740f * s, size.X * 0.43f);

        // 1. Category Filter Strip
        DrawHubFilters(dl, leftX, top, listW, s, ExchangeCatalog.Categories, _exchangeCategory, _exchangeCatHovered, _exchangeCatRects);

        // 2. Search Input Box + Rarity Cycle Chip
        float searchY = top + 38f * s;
        float searchH = 34f * s;
        float rarW = 104f * s;
        float searchW = listW - rarW - 8f * s;
        var sMin = new Vector2(leftX, searchY);
        var sMax = new Vector2(leftX + searchW, searchY + searchH);
        _exchangeSearchRect = new Vector4(sMin.X, sMin.Y, sMax.X, sMax.Y);

        dl.AddRectFilled(sMin, sMax, _exchangeSearchFocused ? Tint(White, 245) : Tint(Gray98, 218), 3f * s);
        dl.AddRect(sMin, sMax, _exchangeSearchFocused ? InkCyan : Fade(InkFaint, 0.72f), 3f * s, ImDrawFlags.None, (_exchangeSearchFocused ? 1.8f : 1.1f) * s);

        float keyX = sMin.X + 8f * s;
        keyX += Keycap(dl, new Vector2(keyX, searchY + searchH * 0.5f), "F", s) + 8f * s;
        bool showPlaceholder = string.IsNullOrEmpty(_exchangeSearch) && !_exchangeSearchFocused;
        string displayQuery = showPlaceholder
            ? $"Search {hud.ExchangeShop?.Offers.Length ?? 0} materials"
            : _exchangeSearch;
        float clearReserve = string.IsNullOrEmpty(_exchangeSearch) ? 10f * s : 32f * s;
        string fitQuery = FitText(_body, Font.Label * s, displayQuery, Math.Max(40f * s, sMax.X - keyX - clearReserve));
        Text(dl, _body, Font.Label * s, new Vector2(keyX, searchY + (searchH - 16f * s) * 0.5f - 1f * s),
            showPlaceholder ? InkSoft : Ink, fitQuery);

        if (_exchangeSearchFocused && ((int)(_exchangeCaretBlink * 2.2f) % 2 == 0))
        {
            float cx = Math.Min(sMax.X - clearReserve, keyX + Measure(_body, Font.Label * s, fitQuery).X + 2f * s);
            dl.AddLine(new Vector2(cx, searchY + 7f * s), new Vector2(cx, searchY + searchH - 7f * s), InkCyan, 1.8f * s);
        }

        if (!string.IsNullOrEmpty(_exchangeSearch))
        {
            var cMin = new Vector2(sMax.X - 28f * s, searchY + 4f * s);
            var cMax = new Vector2(sMax.X - 4f * s, searchY + searchH - 4f * s);
            _exchangeClearSearchRect = new Vector4(cMin.X, cMin.Y, cMax.X, cMax.Y);
            dl.AddRectFilled(cMin, cMax, Tint(Slate93, 185), 2f * s);
            Center(dl, _body, Font.Label * s, new Vector2((cMin.X + cMax.X) * 0.5f, searchY + 8f * s), InkSoft, "x");
        }

        var rMin = new Vector2(sMax.X + 8f * s, searchY);
        var rMax = new Vector2(leftX + listW, searchY + searchH);
        _exchangeRarityRect = new Vector4(rMin.X, rMin.Y, rMax.X, rMax.Y);
        string rarLabel = _exchangeRarityFilter == 0 ? "All ★" : $"Only ★{_exchangeRarityFilter}";
        if (_exchangeRarityFilter > 0)
        {
            var (_, rL, rR, rRim, _) = ExchangeRarityStyle(_exchangeRarityFilter);
            dl.AddRectFilledMultiColor(rMin, rMax, rL, rR, rR, rL);
            dl.AddRect(rMin, rMax, _exchangeRarityHovered ? GoldBright : rRim, 3f * s, ImDrawFlags.None, 1.3f * s);
            Center(dl, _body, Font.Label * s, new Vector2((rMin.X + rMax.X) * 0.5f, searchY + 8f * s), HudText, rarLabel);
        }
        else
        {
            dl.AddRectFilled(rMin, rMax, _exchangeRarityHovered ? Tint(Slate92, 245) : Tint(Gray98, 214), 3f * s);
            dl.AddRect(rMin, rMax, _exchangeRarityHovered ? InkCyan : Fade(InkFaint, 0.7f), 3f * s, ImDrawFlags.None, 1.1f * s);
            Center(dl, _body, Font.Label * s, new Vector2((rMin.X + rMax.X) * 0.5f, searchY + 8f * s), Ink, rarLabel);
        }

        // 3. Scrollable Catalog List
        var view = ExchangeView(hud);
        float listTop = searchY + searchH + 10f * s;
        float rowH = 58f * s;
        float rowStep = 64f * s;
        int visible = Math.Max(1, (int)((bot - listTop + 6f * s) / rowStep));
        _exchangeVisible = visible;
        if (view.Length > 0)
        {
            _exchangeSelected = Math.Clamp(_exchangeSelected, 0, view.Length - 1);
            if (_exchangeScrollFollow)
            {
                if (_exchangeSelected < _exchangeScroll) _exchangeScroll = _exchangeSelected;
                if (_exchangeSelected >= _exchangeScroll + visible) _exchangeScroll = _exchangeSelected - visible + 1;
            }
            _exchangeScroll = Math.Clamp(_exchangeScroll, 0, Math.Max(0, view.Length - visible));
        }
        else
        {
            _exchangeSelected = 0;
            _exchangeScroll = 0;
        }

        for (int row = 0; row < visible && _exchangeScroll + row < view.Length; row++)
        {
            int i = _exchangeScroll + row;
            var offer = view[i];
            var item = offer.Item;
            bool sel = i == _exchangeSelected;
            var p = new Vector2(leftX, listTop + row * rowStep);
            var q = p + new Vector2(listW, rowH);
            _exchangeRowRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));

            if (sel) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q);
            var gain = SinceGain(Watched.ExchangeOwned, unchecked((int)item.ItemId * 31 + (int)item.Kind), offer.Owned);
            DrawGainLight(dl, p, q, s, gain.Light);

            var (_, _, _, _, rarAccent) = ExchangeRarityStyle(item.Rarity);
            float icSz = rowH - 12f * s;
            var icMin = new Vector2(p.X + 10f * s, p.Y + 6f * s);
            var icMax = icMin + new Vector2(icSz);
            dl.AddRectFilled(icMin, icMax, Tint(Blue27, sel ? (byte)165 : (byte)205), 3f * s);
            dl.AddRect(icMin, icMax, Fade(rarAccent, 0.78f), 3f * s, ImDrawFlags.None, 1.1f * s);
            if (_ui?.Fit(dl, item.SpriteName, icMin + new Vector2(3f * s), icMax - new Vector2(3f * s), 0xffffffffu) != true)
                DrawDiamond(dl, (icMin + icMax) * 0.5f, icSz * 0.28f, icSz * 0.28f, rarAccent);

            float tx = icMax.X + 12f * s;
            string priceStr = $"{item.GoldCostPerUnit:N0}";
            float priceW = Measure(_body, Font.Value * s, priceStr).X + 28f * s;
            float nameMaxW = Math.Max(80f * s, q.X - tx - priceW - 14f * s);
            TextBold(dl, _body, Font.Body * s, new Vector2(tx, p.Y + 7f * s), sel ? White : Ink,
                FitText(_body, Font.Body * s, item.Name, nameMaxW), s * 0.65f);

            string ownedTxt = item.Kind == ExchangeKind.Material
                ? $"{item.Category}  ·  ★{item.Rarity}  ·  Owned {offer.Owned:N0}/{offer.MaxStock:N0}"
                : $"{item.Category}  ·  Wallet {offer.Owned:N0}";
            int ownedFrom = dl.VtxBuffer.Size;
            Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + rowH - 22f * s), sel ? Slate97 : InkSoft,
                FitText(_small, Font.Caption * s, ownedTxt, nameMaxW));
            WarpVertices(dl, ownedFrom, new(tx, p.Y + rowH - 15f * s), GainPop(gain.Pop), 1f);

            bool affordable = hud.BankedGold >= item.GoldCostPerUnit;
            bool capped = MaxRoomForOffer(offer) <= 0;
            uint pCol = capped ? (sel ? Amber95 : InkGold)
                : affordable ? (sel ? White : Ink)
                : (sel ? Rose90b : InkRed);
            AlignRight(dl, _body, Font.Value * s, new Vector2(q.X - 14f * s, p.Y + rowH * 0.5f - 10f * s), pCol, priceStr);
            Coin(dl, new Vector2(q.X - 14f * s - Measure(_body, Font.Value * s, priceStr).X - 13f * s, p.Y + rowH * 0.5f), 8f * s, s);
        }

        if (view.Length == 0)
        {
            var eMin = new Vector2(leftX, listTop);
            var eMax = new Vector2(leftX + listW, listTop + 96f * s);
            FrostRow(dl, eMin, eMax);
            Center(dl, _body, Font.Value * s, new Vector2((eMin.X + eMax.X) * 0.5f, eMin.Y + 34f * s), InkSoft,
                "No matching materials found. Clear search or switch category.");
        }

        _exchangeScrollTrackRect = DrawListScrollbar(dl, leftX + listW + 10f * s, listTop,
            listTop + visible * rowStep - (rowStep - rowH), s, view.Length, visible, _exchangeScroll, _exchangeScrollDragging);

        // 4. Right Detail & Checkout Panel
        var dMin = new Vector2(leftX + listW + 36f * s, top);
        var dMax = new Vector2(size.X - 64f * s, bot);
        FrostPanel(dl, dMin, dMax, s, Frost.Normal);
        DrawOrnateFrame(dl, dMin, dMax, 0, Fade(InkFaint, 0.8f), s, 6f, 34f);
        float w = dMax.X - dMin.X;
        DrawDamask(dl, new Vector2(dMax.X - w * 0.22f, dMin.Y + (dMax.Y - dMin.Y) * 0.42f), w * 0.48f, (dMax.Y - dMin.Y) * 0.68f, Tint(Blue66, 26), 1.5f * s);

        if (view.Length == 0) return;

        var selOffer = view[_exchangeSelected];
        var selItem = selOffer.Item;
        var (rarLabelTag, rarL, rarR, rarRim, rarAcc) = ExchangeRarityStyle(selItem.Rarity);

        var ic = new Vector2(dMin.X + 96f * s, dMin.Y + 94f * s);
        Glow(dl, ic, 84f * s, Fade(rarAcc, 0.50f), 28);
        dl.AddCircleFilled(ic, 60f * s, Tint(Blue27, 224), 44);
        dl.AddCircle(ic, 60f * s, Fade(rarAcc, 0.85f), 44, 1.5f * s);
        _ui?.Fit(dl, selItem.SpriteName + "_glow", ic - new Vector2(56f * s), ic + new Vector2(56f * s), Fade(rarAcc, 0.55f));
        if (_ui?.Fit(dl, selItem.SpriteName, ic - new Vector2(46f * s), ic + new Vector2(46f * s), 0xffffffffu) != true)
            DrawDiamond(dl, ic, 30f * s, 30f * s, rarAcc);

        float tx0 = dMin.X + 186f * s;
        float titleMaxW = dMax.X - tx0 - 30f * s;
        TextBold(dl, _title, Font.Title36 * s, new Vector2(tx0, dMin.Y + 26f * s), Ink,
            FitText(_title, Font.Title36 * s, selItem.Name, titleMaxW), s);

        float tagY = dMin.Y + 72f * s;
        float tagX = tx0;
        tagX += HexTag(dl, new Vector2(tagX, tagY), selItem.Category.ToUpperInvariant(), s, Blue43, Blue32, CyanBright, HudText) + 8f * s;
        HexTag(dl, new Vector2(tagX, tagY), $"{rarLabelTag}  ·  ★{selItem.Rarity}", s, rarL, rarR, rarRim, HudText);

        string unitSub = selItem.Kind == ExchangeKind.Material
            ? $"You can hold {selOffer.MaxStock:N0}" + (selItem.YieldPerUnit > 1 ? $"  ·  +{selItem.YieldPerUnit:N0} per bundle" : string.Empty)
            : $"Goes straight to your wallet  ·  +{selItem.YieldPerUnit:N0} per unit";
        Text(dl, _body, Font.Label * s, new Vector2(tx0, dMin.Y + 112f * s), InkSoft, unitSub);

        float ex0 = dMin.X + 38f * s;
        float ex1 = dMax.X - 38f * s;
        float descY = dMin.Y + 170f * s;
        float py = Paragraph(dl, _body, Font.Body * s, new Vector2(ex0, descY), ex1 - ex0, Ink,
            string.IsNullOrWhiteSpace(selItem.Description) ? "Exchange banked Survivors Gold for this item directly into your main save." : selItem.Description,
            1.30f, 3);

        // Quantity & Summary math
        long room = MaxRoomForOffer(selOffer);
        int maxAllowed = MaxAllowedExchangeQuantity(selOffer, hud.BankedGold);
        _exchangeQuantity = Math.Clamp(_exchangeQuantity, 1, 999);
        long totalCost = (long)selItem.GoldCostPerUnit * _exchangeQuantity;
        long totalYield = (long)selItem.YieldPerUnit * _exchangeQuantity;
        bool atCap = room <= 0;
        bool overCap = !atCap && _exchangeQuantity > room;
        bool affordableQty = hud.BankedGold >= totalCost;
        bool canExchange = !atCap && !overCap && affordableQty;

        float y = SectionTab(dl, new Vector2(ex0 - 4f * s, py + 14f * s), "Exchange Summary", ex1, s,
            selItem.Kind == ExchangeKind.Material ? "Added directly to inventory" : "Added directly to wallet") + 4f * s;
        float lh = 36f * s;
        string ownedNow = selItem.Kind == ExchangeKind.Material
            ? $"{selOffer.Owned:N0} / {selOffer.MaxStock:N0}"
            : $"{selOffer.Owned:N0}";
        string ownedAfter = canExchange
            ? $"{ownedNow}  >  {selOffer.Owned + totalYield:N0}"
            : ownedNow;
        LeaderRow(dl, ex0, ex1, y, lh, selItem.Kind == ExchangeKind.Material ? "Inventory Stock" : "Wallet Balance",
            ownedAfter, InkSoft, canExchange ? InkGreen : (atCap ? InkGold : Ink), s, InkCyan);
        y += lh;

        string rateStr = selItem.Kind == ExchangeKind.Material
            ? selItem.YieldPerUnit > 1
                ? $"{selItem.GoldCostPerUnit:N0} Gold / {selItem.YieldPerUnit:N0}"
                : $"{selItem.GoldCostPerUnit:N0} Gold / each"
            : $"{selItem.GoldCostPerUnit:N0} Gold / {selItem.YieldPerUnit:N0}";
        LeaderRow(dl, ex0, ex1, y, lh, "Exchange Rate", rateStr, InkSoft, Ink, s, Gold);
        y += lh;

        string yieldStr = selItem.Kind == ExchangeKind.Material
            ? selItem.YieldPerUnit > 1
                ? $"+{totalYield:N0} ({_exchangeQuantity}x bundle)"
                : $"{_exchangeQuantity}x {selItem.Name}"
            : $"+{totalYield:N0} {(selItem.Kind == ExchangeKind.Rupies ? "Rupies" : "MSP")}";
        LeaderRow(dl, ex0, ex1, y, lh, "You Receive", yieldStr, InkSoft, InkCyan, s, InkCyan);
        y += lh;

        LeaderRow(dl, ex0, ex1, y, lh, "Total Cost", $"{totalCost:N0} Gold", InkSoft, affordableQty ? Ink : InkRed, s, Gold);
        y += lh;

        string bankAfter = affordableQty
            ? $"{hud.BankedGold:N0}  >  {hud.BankedGold - totalCost:N0}"
            : $"{hud.BankedGold:N0}";
        LeaderRow(dl, ex0, ex1, y, lh, "Banked Gold", bankAfter, InkSoft, affordableQty ? Ink : InkRed, s, Gold);

        // Quantity Stepper Bar above primary button
        float buttonTop = dMax.Y - 104f * s;
        float stepperY = buttonTop - 56f * s;
        float stepperH = 38f * s;
        float qtyBadgeW = 112f * s;
        float stepGap = 6f * s;
        float stepBtnW = (ex1 - ex0 - qtyBadgeW - stepGap * ExchangeStepButtons.Length) / ExchangeStepButtons.Length;

        float sx = ex0;
        var qMin = new Vector2(sx, stepperY);
        var qMax = new Vector2(sx + qtyBadgeW, stepperY + stepperH);
        dl.AddRectFilled(qMin, qMax, Tint(Blue32, 240), 3f * s);
        dl.AddRect(qMin, qMax, GoldBright, 3f * s, ImDrawFlags.None, 1.3f * s);
        Center(dl, _body, Font.Value * s, new Vector2((qMin.X + qMax.X) * 0.5f, stepperY + 9f * s), GoldBright, $"QTY x{_exchangeQuantity}");
        sx += qtyBadgeW + stepGap;

        for (int b = 0; b < ExchangeStepButtons.Length; b++)
        {
            var (lbl, delta) = ExchangeStepButtons[b];
            var bMin = new Vector2(sx, stepperY);
            var bMax = bMin + new Vector2(stepBtnW, stepperH);
            bool hovered = _exchangeStepHovered == b;
            _exchangeStepRects.Add((new Vector4(bMin.X, bMin.Y, bMax.X, bMax.Y), delta == int.MaxValue ? -maxAllowed : delta));
            if (hovered) SelectionBar(dl, bMin, bMax, s);
            else FrostRow(dl, bMin, bMax, 0.92f);
            Center(dl, _body, Font.Body * s, new Vector2((bMin.X + bMax.X) * 0.5f, stepperY + 10f * s),
                hovered ? White : (delta == int.MaxValue ? InkGold : Ink), lbl);
            sx += stepBtnW + stepGap;
        }

        // Primary Confirm Button
        var btnMin = new Vector2(ex0, buttonTop);
        var btnMax = new Vector2(ex1, dMax.Y - 40f * s);
        _exchangeBuyRect = new Vector4(btnMin.X, btnMin.Y, btnMax.X, btnMax.Y);
        if (canExchange)
        {
            SelectionBar(dl, btnMin, btnMax, s);
            if (_exchangeBuyHovered) dl.AddRect(btnMin, btnMax, GoldBright, 2f * s, ImDrawFlags.None, 2f * s);
        }
        else
        {
            dl.AddRectFilledMultiColor(btnMin, btnMax, Tint(Slate87, 220), Tint(Slate87, 220), Tint(Slate81, 220), Tint(Slate81, 220));
            dl.AddRect(btnMin, btnMax, Tint(Slate75, 220), 2f * s, ImDrawFlags.None, 1f * s);
        }

        DrawExchangeConfirmButton(dl, btnMin, btnMax, s, selItem, rarAcc, totalCost, totalYield,
            hud.BankedGold, room, atCap, overCap, affordableQty, canExchange);

        // Status Feedback Line
        var exShop = hud.ExchangeShop;
        if (exShop is not null && exShop.MessageKind != 0 && !string.IsNullOrEmpty(exShop.Message))
        {
            bool good = exShop.MessageKind == 1;
            float msgY = btnMax.Y + 8f * s;
            uint mcol = good ? InkGreen : InkRed;
            string fitMsg = FitText(_body, Font.Label * s, exShop.Message, ex1 - ex0 - 24f * s);
            float mw = Measure(_body, Font.Label * s, fitMsg).X;
            float mx = (btnMin.X + btnMax.X) * 0.5f - mw * 0.5f;
            DrawDiamond(dl, new Vector2(mx - 12f * s, msgY + 9f * s), 4f * s, 4f * s, mcol);
            Text(dl, _body, Font.Label * s, new Vector2(mx, msgY), mcol, fitMsg);
        }
    }

    private void PollHubExchangeInput(HudState hud, int offer, Controls pressed, Vector2 mouse, bool moved, bool clicked, bool mouseDown, int wheelSteps)
    {
        _exchangeCaretBlink += 1f / 60f;

        if (clicked)
        {
            if (Inside(_exchangeClearSearchRect, mouse))
            {
                _exchangeSearch = string.Empty;
                _exchangeSelected = 0;
                _exchangeScroll = 0;
                _exchangeScrollFollow = true;
                _exchangeSearchFocused = true;
                PlaySfx(SfxHover);
                if (moved) _lastMouse = mouse;
                return;
            }
            bool hitSearch = Inside(_exchangeSearchRect, mouse);
            if (hitSearch != _exchangeSearchFocused)
            {
                _exchangeSearchFocused = hitSearch;
                PlaySfx(hitSearch ? SfxTab : SfxHover);
            }
            if (hitSearch)
            {
                if (moved) _lastMouse = mouse;
                return;
            }
        }

        if (!_exchangeSearchFocused && Down(0x46)) // F key focuses search
        {
            if (_exchangeRepeatVk != 0x46)
            {
                _exchangeRepeatVk = 0x46;
                _exchangeSearchFocused = true;
                PlaySfx(SfxTab);
                return;
            }
        }
        else if (_exchangeRepeatVk == 0x46 && !Down(0x46))
        {
            _exchangeRepeatVk = 0;
        }

        if (_exchangeSearchFocused)
        {
            PollExchangeSearchTyping(pressed);
            if (wheelSteps != 0)
            {
                var searchView = ExchangeView(hud);
                ApplyListScroll(searchView.Length, _exchangeVisible, wheelSteps, mouse, clicked: false, mouseDown: false,
                    _exchangeScrollTrackRect, ref _exchangeScroll, ref _exchangeScrollFollow, ref _exchangeScrollDragging);
            }
            if (moved) _lastMouse = mouse;
            return;
        }

        int catHovered = -1;
        foreach (var (rect, cat) in _exchangeCatRects)
            if (Inside(rect, mouse)) { catHovered = cat; break; }
        if (catHovered >= 0 && catHovered != _exchangeCatHovered && catHovered != _exchangeCategory)
            PlayHoverSfx();
        _exchangeCatHovered = catHovered;

        bool cycleCat = (pressed & Controls.Reroll) != 0;
        if (cycleCat) catHovered = (_exchangeCategory + 1) % ExchangeCatalog.Categories.Length;
        if ((clicked || cycleCat) && catHovered >= 0)
        {
            if (catHovered != _exchangeCategory)
            {
                _exchangeCategory = catHovered;
                _exchangeSelected = 0;
                _exchangeScroll = 0;
                _exchangeScrollFollow = true;
                PlaySfx(SfxTab);
            }
            else PlaySfx(SfxHover);
            if (moved) _lastMouse = mouse;
            return;
        }

        _exchangeRarityHovered = Inside(_exchangeRarityRect, mouse);
        if (clicked && _exchangeRarityHovered)
        {
            _exchangeRarityFilter = (_exchangeRarityFilter + 1) % 6;
            _exchangeSelected = 0;
            _exchangeScroll = 0;
            _exchangeScrollFollow = true;
            PlaySfx(SfxTab);
            if (moved) _lastMouse = mouse;
            return;
        }

        var view = ExchangeView(hud);
        if (view.Length == 0)
        {
            if (moved) _lastMouse = mouse;
            return;
        }

        _exchangeSelected = Math.Clamp(_exchangeSelected, 0, view.Length - 1);
        int selBefore = _exchangeSelected;
        if ((pressed & Controls.Up) != 0) _exchangeSelected = (_exchangeSelected + view.Length - 1) % view.Length;
        if ((pressed & Controls.Down) != 0) _exchangeSelected = (_exchangeSelected + 1) % view.Length;
        if (_exchangeSelected != selBefore) { _exchangeScrollFollow = true; PlayHoverSfx(); }

        ApplyListScroll(view.Length, _exchangeVisible, wheelSteps, mouse, clicked, mouseDown, _exchangeScrollTrackRect,
            ref _exchangeScroll, ref _exchangeScrollFollow, ref _exchangeScrollDragging);

        foreach (var (rect, row) in _exchangeRowRects)
        {
            if (!Inside(rect, mouse) || row >= view.Length) continue;
            if (moved || clicked)
            {
                if (_exchangeSelected != row)
                {
                    _exchangeSelected = row;
                    PlayHoverSfx();
                }
                else if (clicked) PlaySfx(SfxHover);
            }
            break;
        }

        var selOffer = view[_exchangeSelected];
        int maxAllowed = MaxAllowedExchangeQuantity(selOffer, hud.BankedGold);
        int qtyBefore = _exchangeQuantity;
        if ((pressed & Controls.Left) != 0) _exchangeQuantity = Math.Max(1, _exchangeQuantity - 1);
        if ((pressed & Controls.Right) != 0) _exchangeQuantity = Math.Min(999, _exchangeQuantity + 1);
        if (_exchangeQuantity != qtyBefore) PlaySfx(SfxTab);

        int stepHover = -1;
        for (int b = 0; b < _exchangeStepRects.Count; b++)
            if (Inside(_exchangeStepRects[b].Rect, mouse)) { stepHover = b; break; }
        if (stepHover >= 0 && stepHover != _exchangeStepHovered) PlayHoverSfx();
        _exchangeStepHovered = stepHover;

        if (clicked && stepHover >= 0)
        {
            int delta = _exchangeStepRects[stepHover].Delta;
            if (stepHover == ExchangeStepButtons.Length - 1) // MAX button
                _exchangeQuantity = maxAllowed;
            else
                _exchangeQuantity = Math.Clamp(_exchangeQuantity + delta, 1, 999);
            PlaySfx(SfxTab);
            if (moved) _lastMouse = mouse;
            return;
        }

        bool prevBuyHover = _exchangeBuyHovered;
        _exchangeBuyHovered = Inside(_exchangeBuyRect, mouse);
        if (_exchangeBuyHovered && !prevBuyHover) PlayHoverSfx();

        bool confirm = (pressed & Controls.Confirm) != 0 || (clicked && _exchangeBuyHovered);
        if (confirm && _pendingCommand is null)
            _pendingCommand = new(offer, HudAction.ExchangeBuy, 0, selOffer.Item.ItemId, _exchangeQuantity);

        if (moved) _lastMouse = mouse;
    }

    private void PollExchangeSearchTyping(Controls pressed)
    {
        if ((pressed & Controls.Confirm) != 0)
        {
            _exchangeSearchFocused = false;
            PlaySfx(SfxHover);
            return;
        }

        bool shift = Down(0x10) || Down(0xA0) || Down(0xA1);
        int activeVk = 0;
        if (Down(0x08)) activeVk = 0x08; // Backspace
        else if (Down(0x20)) activeVk = 0x20; // Space
        else
        {
            for (int vk = 0x30; vk <= 0x39; vk++) if (Down(vk)) { activeVk = vk; break; }
            if (activeVk == 0)
                for (int vk = 0x41; vk <= 0x5A; vk++) if (Down(vk)) { activeVk = vk; break; }
            if (activeVk == 0 && Down(0xBD)) activeVk = 0xBD; // '-' / '_'
        }

        if (activeVk == 0)
        {
            _exchangeRepeatVk = 0;
            _exchangeRepeatTimer = 0f;
            return;
        }

        bool fire = false;
        if (activeVk != _exchangeRepeatVk)
        {
            _exchangeRepeatVk = activeVk;
            _exchangeRepeatTimer = 0f;
            fire = true;
        }
        else
        {
            _exchangeRepeatTimer += 1f / 60f;
            if (_exchangeRepeatTimer >= NoteKeyRepeatDelay)
            {
                _exchangeRepeatTimer -= NoteKeyRepeatRate;
                fire = true;
            }
        }
        if (!fire) return;

        bool changed = false;
        if (activeVk == 0x08)
        {
            if (_exchangeSearch.Length > 0)
            {
                _exchangeSearch = _exchangeSearch[..^1];
                changed = true;
            }
        }
        else if (_exchangeSearch.Length < 40)
        {
            char ch = activeVk switch
            {
                0x20 => ' ',
                0xBD => shift ? '_' : '-',
                >= 0x30 and <= 0x39 => (char)activeVk,
                >= 0x41 and <= 0x5A => (char)(shift ? activeVk : activeVk + 32),
                _ => '\0'
            };
            if (ch != '\0')
            {
                _exchangeSearch += ch;
                changed = true;
            }
        }

        if (changed)
        {
            _exchangeSelected = 0;
            _exchangeScroll = 0;
            _exchangeScrollFollow = true;
            PlayHoverSfx();
        }
    }
}
