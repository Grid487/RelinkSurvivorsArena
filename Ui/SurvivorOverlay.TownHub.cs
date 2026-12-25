using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Out-of-match Chaos++ Survivors Hub (opened via F4 in Folca or Seedhollow).
/// Built strictly to NATIVE_UI_STYLE_GUIDE.md: blurred live scene + frosted white panels with ps_cmn_frame01 scroll
/// borders, navy Ink typography (PF DIN Text Pro), luminous cyan selection bars, slanted dark tabs, chrome italic
/// numerals (&gt;=28 px), native common_icon_equip/skill sigils, white keycaps + real pad glyphs in the bottom LegendBar.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private enum TownHubTab
    {
        Overview = 0,
        LegacyShop = 1,
        Exchange = 2,
        Attacks = 3,
        Passives = 4,
        Runes = 5,
        Masteries = 6,
        Rolan = 7,
        Unlocks = 8,
        Music = 9,
    }

    private readonly record struct HubQuickJump(
        Vector4 Rect,
        TownHubTab TargetTab,
        int TargetIndex = -1,
        int TargetStage = -1);

    private const int HubTabCount = (int)TownHubTab.Music + 1;
    private int _unlockCategory, _unlockSelected, _unlockScroll, _unlockVisible;
    private bool _unlockFollow = true;
    private readonly List<(Vector4 Rect, int CatalogIndex)> _unlockClaimRects = new(24);
    private Vector4 _unlockDetailClaimRect;
    private int _unlockClaimHovered = -1;
    private bool _unlockDetailClaimHovered;
    private int _musicSelected, _musicScroll, _musicVisible = 10;
    private bool _musicFollow = true;
    private Vector4 _musicToggleRect, _musicPreviewRect, _musicAllRect, _musicDefaultRect;
    private int _musicBtnHovered = -1;

    private TownHubTab _hubTab = TownHubTab.Overview;
    private readonly List<(Vector4 Rect, TownHubTab Tab)> _hubNavRects = new(HubTabCount);
    private readonly List<HubQuickJump> _hubQuickJumps = new(16);
    private readonly List<(Vector4 Rect, int Stage)> _hubStageRects = new(8);
    private readonly List<(Vector4 Rect, int Row)> _hubListRects = new(16);
    private readonly List<(Vector4 Rect, int Category)> _hubRuneCatRects = new(8);
    private readonly List<(Vector4 Rect, int StyleIdx)> _hubMasteryStyleRects = new(3);

    private int _hubNavHovered = -1;
    private int _hubQuickHovered = -1;
    private int _hubQuickFocus;
    /// <summary>The <see cref="_hubQuickFocus"/> value that selects the update notice, above every quick jump.</summary>
    private const int UpdateLinkFocus = -1;
    private Vector4 _updateLinkRect;
    private bool _updateLinkHovered, _updateLinkPressed;
    /// <summary>Opens a web page for the player. The update notice is a link only when this and a page are set.</summary>
    public Action<string>? OpenPage { get; init; }
    private int _hubStageHovered = -1;
    private int _hubRuneCatHovered = -1;
    private int _hubMasteryStyleHovered = -1;

    private int _shopVisible = 10;
    private bool _shopScrollFollow = true;
    private Vector4 _shopScrollTrackRect;
    private bool _shopScrollDragging;

    private int _attackSelected;
    private int _attackScroll;
    private int _attackVisible = 10;
    private bool _attackScrollFollow = true;
    private int _attackStage = 1;

    private int _passiveSelected;
    private int _passiveScroll;
    private int _passiveVisible = 12;
    private bool _passiveScrollFollow = true;
    private int _passiveStage = 1;

    private int _runeCodexCategory;
    private int _runeCodexSelected;
    private int _runeCodexScroll;
    private int _runeCodexVisible = 12;
    private bool _runeCodexScrollFollow = true;
    private int _runeCodexStars = 1;

    private int _masteryCodexElement;
    private int _masteryCodexHeroIndex;
    private int _masteryCodexScroll;
    private int _masteryCodexVisible = 10;
    private bool _masteryCodexScrollFollow = true;
    private int _masteryCodexStyleIdx;
    private int _masteryCodexRank = SkillMasteryCatalog.MaxRank;

    private Vector4 _hubScrollTrackRect;
    private bool _hubScrollDragging;

    private void DrawTownHub(ImDrawListPtr dl, Vector2 size, float s, HudState hud)
    {
        _cardRectCount = 0;
        _shopRowRects.Clear();
        _shopTabRects.Clear();
        _shopBuyRect = default;
        _shopScrollTrackRect = default;
        _hubScrollTrackRect = default;
        _hubNavRects.Clear();
        _hubQuickJumps.Clear();
        _updateLinkRect = default;
        _hubStageRects.Clear();
        _detailsRect = default;
        _hubListRects.Clear();
        _hubRuneCatRects.Clear();
        _hubMasteryStyleRects.Clear();
        _unlockClaimRects.Clear();
        _unlockDetailClaimRect = default;
        _musicToggleRect = _musicPreviewRect = _musicAllRect = _musicDefaultRect = default;

        var entries = hud.ShopEntries ?? [];
        var meta = CodexCatalog.ReconstructMetaProfile(entries, hud.BankedGold);
        var overview = CodexCatalog.BuildOverview(entries, hud.BankedGold, hud.NativeRupies, hud.HasNativeRupies, hud.CompletedRuns, hud.NativeMsp, hud.HasNativeMsp);
        var townLabel = string.IsNullOrWhiteSpace(hud.TownName) ? "Folca" : hud.TownName;
        var subtitle = PayoutNotice(hud.Payout, inTown: true) ?? _hubTab switch
        {
            TownHubTab.Unlocks => hud.Unlocks?.Enforced == false
                ? "All rewards are available while progression requirements are disabled."
                : "Complete challenges, then claim each reward with UNLOCK.",
            TownHubTab.Music => hud.StageMusic?.Message ?? "Choose 1 track to loop all run, or multiple tracks to shuffle after each finishes.",
            TownHubTab.LegacyShop => "Spend banked gold on upgrades that carry over to every run.",
            TownHubTab.Exchange => "Exchange banked gold for Rupies, MSP, or any material in your save.",
            TownHubTab.Attacks => "Compare spell ranks and discover each evolution's catalyst.",
            TownHubTab.Passives => "Compare passive effects and find the spells they evolve.",
            TownHubTab.Runes => "Compare Sierokarte's runes by effect, quality and price.",
            TownHubTab.Rolan => "Explore Rolan's EX Keystones, substat grades and spell augments.",
            TownHubTab.Masteries => "Preview each hero's mastery tiers before visiting Historiath.",
            _ => "Forgotten Sky  ·  Review your starting bonuses and plan your build.",
        };
        // The third Legacy purchase can earn a reward here, with no combat HUD present.
        // Keep the wallet and the purchase target clear by using the subtitle lane.
        bool showUnlock = hud.UnlockToast is not null && hud.Payout == EarnedGoldPayoutState.None;
        DrawF4Header(dl, size, s, "Chaos++ Survivors", showUnlock ? "" : subtitle, townLabel.ToUpperInvariant());
        if (showUnlock) DrawUnlockToast(dl, size, s, hud.UnlockToast, inTown: true);
        else if (hud.UnlockToast is null) _shownUnlock = null;

        var capsuleItems = new List<(string Label, string Value)>(5)
        {
            ("GOLD", $"{hud.BankedGold:N0}"),
        };
        if (hud.HasNativeRupies)
            capsuleItems.Add(("RUPIES", $"{hud.NativeRupies:N0}"));
        if (hud.HasNativeMsp)
            capsuleItems.Add(("MSP", $"{hud.NativeMsp:N0}"));
        if (hud.HasNativeVouchers || _hubTab == TownHubTab.Rolan)
            capsuleItems.Add(("VOUCHERS", hud.HasNativeVouchers ? $"{hud.NativeVouchers:N0}" : "--"));
        capsuleItems.Add(("RUNS", $"{overview.CompletedRuns}"));
        InfoCapsule(dl, size.X - 48f * s, 30f * s, s, capsuleItems);

        DrawHubNavigationBar(dl, size, s, overview, hud.ExchangeShop?.Offers.Length ?? 0, hud.Unlocks, hud.StageMusic);

        float contentTop = 172f * s;
        float contentBot = size.Y - 64f * s;

        switch (_hubTab)
        {
            case TownHubTab.Overview:
                DrawHubOverviewTab(dl, size, s, contentTop, contentBot, overview, hud.Trophies, hud.AvailableUpdateVersion,
                    OpenPage is not null && hud.AvailableUpdatePage is not null);
                break;
            case TownHubTab.LegacyShop:
                DrawHubLegacyShopTab(dl, size, s, contentTop, contentBot, hud);
                break;
            case TownHubTab.Exchange:
                DrawHubExchangeTab(dl, size, s, contentTop, contentBot, hud);
                break;
            case TownHubTab.Attacks:
                DrawHubAttacksTab(dl, size, s, contentTop, contentBot, meta);
                break;
            case TownHubTab.Passives:
                DrawHubPassivesTab(dl, size, s, contentTop, contentBot, meta);
                break;
            case TownHubTab.Runes:
                DrawHubRunesTab(dl, size, s, contentTop, contentBot, hud);
                break;
            case TownHubTab.Rolan:
                DrawHubRolanTab(dl, size, s, contentTop, contentBot);
                break;
            case TownHubTab.Unlocks:
                DrawHubUnlocks(dl, size, s, contentTop, contentBot, hud.Unlocks);
                break;
            case TownHubTab.Music:
                DrawHubMusicTab(dl, size, s, contentTop, contentBot, hud.StageMusic);
                break;
            case TownHubTab.Masteries:
                DrawHubMasteriesTab(dl, size, s, contentTop, contentBot, hud);
                break;
        }

        DrawHubLegendBar(dl, size, s, hud);

        var mouse = ReadMouseInDisplaySpace(size);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            Pointer(dl, mouse, s);
    }

    // ---- Top Hub Navigation Ribbon ----

    // Both F4 contexts share a title treatment, but never the diagnostic title/rank tags.
    private void DrawF4Header(ImDrawListPtr dl, Vector2 size, float s, string title, string subtitle, string tag)
    {
        if (!_blurReady) dl.AddRectFilled(Vector2.Zero, size, Slate93);
        MenuBackdrop(dl, size, 1f);
        var white = Tint(Gray98, 196);
        var clear = Fade(white, 0f);
        dl.AddRectFilledMultiColor(Vector2.Zero, new Vector2(size.X, 155f * s), white, white, clear, clear);

        var crest = new Vector2(88f, 54f) * s;
        if (_ui?.Fit(dl, "cmn_win_category02", crest - new Vector2(36f * s), crest + new Vector2(36f * s), Ink) != true)
            Crest(dl, crest, 23f * s, InkSoft, s);
        var tx = 136f * s;
        TextBold(dl, _title, Font.Screen48 * s, new Vector2(tx, 14f * s), Ink, title, s);
        var tagX = tx + Measure(_title, Font.Screen48 * s, title).X + 18f * s;
        HexTag(dl, new Vector2(tagX, 32f * s), tag, s,
            Blue37, Blue27, GoldBright, HudText);
        Text(dl, _body, Font.Value * s, new Vector2(tx + 2f * s, 68f * s), Ink, subtitle);
        DrawOrnateRule(dl, new Vector2(54f * s, 100f * s), new Vector2(size.X - 54f * s, 100f * s), InkSoft, 1.2f * s, s);
    }

    private void DrawHubNavigationBar(ImDrawListPtr dl, Vector2 size, float s, TownHubOverview overview, int exchangeCount, UnlockSummaryView? unlocks, StageMusicState? music = null)
    {
        var y = 114f * s;
        var h = 43f * s;
        var mid = y + h * 0.5f;
        var x = 64f * s;
        x += Keycap(dl, new Vector2(x, mid), "Q", s) + 5f * s;
        x += PadGlyph(dl, new Vector2(x, mid), "LT", s) + 14f * s;
        var end = size.X - 64f * s - MeasureKeycap("E", s) - MeasurePadGlyph("RT", s) - 19f * s;

        int musicSelected = music?.SelectedIds.Length ?? 1;
        (TownHubTab Tab, string Label, string Badge, string Icon)[] tabs =
        [
            (TownHubTab.Overview, "Overview", "", "cmn_win_category02"),
            (TownHubTab.LegacyShop, "Shop", $"{overview.OwnedMetaRanks}/{overview.MaxMetaRanks}", "cmn_main_coin01"),
            (TownHubTab.Exchange, "Exchange", exchangeCount > 0 ? $"{exchangeCount}" : "", "ps_cmn_icon33_03"),
            (TownHubTab.Attacks, "Attacks", $"{CodexCatalog.Attacks.Length}", "ps_cmn_icon17_03"),
            (TownHubTab.Passives, "Passives", $"{CodexCatalog.Passives.Length}", "cmn_win_category05"),
            (TownHubTab.Runes, "Runes", $"{CodexCatalog.Runes.Length}", "ps_cmn_icon18_03"),
            (TownHubTab.Masteries, "Masteries", $"{CodexCatalog.HeroMasteries.Length}", "ps_cmn_icon02_03"),
            (TownHubTab.Rolan, "Rolan", "", "ps_cmn_icon35_03"),
            (TownHubTab.Unlocks, "Unlocks", unlocks is null ? "" : $"{unlocks.UnlockedCount}/{unlocks.TotalCount}", "ps_cmn_icon03_03"),
            (TownHubTab.Music, "Music", $"{musicSelected}/{StageMusicCatalog.All.Length}", "cmn_win_category06"),
        ];
        float gap = 4f * s;
        // Share spare space after measuring each label so all ten tabs stay on one row at 720p and 1080p.
        float available = end - x - gap * (tabs.Length - 1);
        float BadgeWidth(string badge) => badge.Length == 0 ? 0 : Measure(_body, Font.Caption * s, badge).X + 8 * s;
        float ClaimBadgeWidth(int count) => count <= 0 ? 0 : Math.Max(26f * s, Measure(_body, Font.Caption * s, count.ToString()).X + 14 * s);
        int ClaimableFor(TownHubTab tab) => tab == TownHubTab.Unlocks ? unlocks?.ClaimableCount ?? 0 : 0;
        float ClaimExtraWidth(TownHubTab tab, int claimable, float bw) =>
            claimable <= 0 ? 0 : (bw > 0 ? 5f * s : 8f * s) + ClaimBadgeWidth(claimable);
        Span<float> widths = stackalloc float[HubTabCount];
        float required = 0;
        for (int i = 0; i < tabs.Length; i++)
        {
            float bw = BadgeWidth(tabs[i].Badge);
            widths[i] = Measure(_body, Font.Body * s, tabs[i].Label).X + bw + ClaimExtraWidth(tabs[i].Tab, ClaimableFor(tabs[i].Tab), bw) + 46 * s;
            required += widths[i];
        }
        for (int i = 0; i < tabs.Length; i++)
        {
            var (tab, label, badge, icon) = tabs[i];
            float w = widths[i] + (available - required) / tabs.Length;
            bool active = tab == _hubTab;
            bool hover = i == _hubNavHovered && !active;
            var p = new Vector2(x, y);
            var q = new Vector2(x + w, y + h);
            var tl = p + new Vector2(11f * s, 0);
            var tr = new Vector2(q.X, p.Y);
            var br = q - new Vector2(11f * s, 0);
            var bl = new Vector2(p.X, q.Y);
            if (active)
            {
                QuadGradient(dl, tl, tr, br, bl, Blue37, Blue43, Blue32, Navy26);
                dl.AddLine(tl, tr, GoldBright, 1.6f * s);
                dl.AddLine(bl, br, CyanBright, 2.4f * s);
                DrawDiamond(dl, new Vector2(x + w * 0.5f, q.Y + 6f * s), 4.5f * s, 4f * s, InkCyan);
            }
            else
            {
                dl.AddQuadFilled(tl, tr, br, bl, hover ? Tint(Slate92, 246) : Tint(Gray98, 198));
                dl.AddQuad(tl, tr, br, bl, hover ? InkCyan : Fade(InkSoft, 0.46f), 1.1f * s);
            }
            uint ink = active ? HudText : Ink;
            float fs = Font.Body * s;
            float bw = BadgeWidth(badge);
            int claimable = ClaimableFor(tab);
            float claimExtra = ClaimExtraWidth(tab, claimable, bw);
            float room = w - bw - claimExtra - 46f * s;
            fs *= Math.Min(1f, room / Math.Max(1f, Measure(_body, fs, label).X));
            float lw = Measure(_body, fs, label).X;
            float contentW = 28f * s + lw + bw + claimExtra;
            float ix = x + (w - contentW) * 0.5f;
            var c = new Vector2(ix + 11f * s, mid);
            if (_ui?.Fit(dl, icon, c - new Vector2(11.5f * s), c + new Vector2(11.5f * s),
                    active || tab == TownHubTab.LegacyShop ? 0xffffffffu : InkSoft) != true)
                DrawDiamond(dl, c, 4.5f * s, 5.5f * s, active ? GoldBright : InkCyan);
            TextBold(dl, _body, fs, new Vector2(ix + 28f * s, mid - fs * 0.54f), ink, label, s * (active ? 0.8f : 0.4f));
            if (bw > 0)
                Text(dl, _body, Font.Caption * s, new Vector2(ix + lw + 36f * s, mid - 7f * s), active ? GoldBright : InkSoft, badge);
            if (claimable > 0)
            {
                float claimGap = bw > 0 ? 5f * s : 8f * s;
                float pillLeft = ix + 28f * s + lw + bw + claimGap;
                float pillW = ClaimBadgeWidth(claimable);
                ClaimMarker(dl, new Vector2(pillLeft + pillW * 0.5f, mid), s, claimable.ToString());
            }

            _hubNavRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), tab));
            x += w + gap;
        }
        x = end + 14f * s;
        x += PadGlyph(dl, new Vector2(x, mid), "RT", s) + 5f * s;
        Keycap(dl, new Vector2(x, mid), "E", s);
    }

    private static string F4Time(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    // ---- Tab 0: Overview (Expedition Command) ----

    /// <summary>
    /// The update notice, made hard to miss: the gold UPDATE plate swells and settles once a second, and every two
    /// seconds a flash crosses the plate and runs on along the bar, throwing sparks. The message itself never moves.
    /// With <paramref name="link"/> the whole bar is a link, named at its right end.
    /// </summary>
    private void DrawUpdateAvailableBanner(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, string availableVersion, bool link)
    {
        const float SwellSeconds = Motion.Breath * 0.5f, SwellSize = 0.24f;
        float midY = (min.Y + max.Y) * 0.5f;
        float cycle = _animTime / Motion.Breath % 1f;
        float swell = 0.5f - 0.5f * MathF.Cos(_animTime * MathF.Tau / SwellSeconds);
        float plateSweep = cycle / 0.30f, barSweep = (cycle - 0.20f) / 0.55f;

        dl.AddRectFilledMultiColor(min, max, Tint(Blue32, 248), Tint(Blue49, 248), Tint(Blue49, 248), Tint(Blue32, 248));
        bool lit = link && _hubQuickFocus == UpdateLinkFocus;
        if (lit) dl.AddRectFilled(min, max, Fade(CyanBright, _updateLinkPressed ? 0.30f : 0.16f));
        var rim = new Vector2(0, 2f * s);
        dl.AddRectFilled(min - rim, new Vector2(max.X, min.Y) + rim, Fade(GoldBright, 0.35f * swell));
        dl.AddRectFilled(new Vector2(min.X, max.Y) - rim, max + rim, Fade(GoldBright, 0.35f * swell));
        dl.AddLine(min, new Vector2(max.X, min.Y), GoldBright, 1.6f * s);
        dl.AddLine(new Vector2(min.X, max.Y), max, GoldBright, 1.6f * s);

        const string tag = "UPDATE";
        float fs = Font.Value * s, tagFs = Font.Value * s;
        var half = new Vector2(Measure(_body, tagFs, tag).X * 0.5f + 25f * s, 17f * s);
        // Room for the plate at its largest, so it never touches the message.
        var plate = new Vector2(min.X + 16f * s + half.X * (1f + SwellSize), midY);
        float textX = plate.X + half.X * (1f + SwellSize) + 34f * s;
        string message = $"Update for ver. {availableVersion} is available!";
        float textEnd = textX + Measure(_body, fs, message).X;

        // Flash along the bar, under the message so the words stay readable.
        if (barSweep is > 0f and < 1f)
        {
            float x = float.Lerp(min.X, max.X, barSweep), fade = MathF.Sin(barSweep * MathF.PI);
            dl.PushClipRect(min, max, true);
            LightBand(dl, new Vector2(x, midY), (max.Y - min.Y) * 0.5f, 90f * s, 16f * s, 0f, Fade(GoldBright, 0.6f * fade));
            LightBand(dl, new Vector2(x, midY), (max.Y - min.Y) * 0.5f, 22f * s, 16f * s, 0f, Fade(White, 0.9f * fade));
            dl.PopClipRect();
        }
        TextBold(dl, _body, fs, new Vector2(textX, midY - fs * 0.55f), HudText, message, s * 0.75f);

        float starsEnd = max.X - 24f * s;
        if (link)
        {
            const string label = "Get it on Nexus Mods";
            float w = Measure(_body, fs, label).X, x = max.X - 52f * s - w;
            uint ink = lit ? White : GoldBright;
            TextBold(dl, _body, fs, new Vector2(x, midY - fs * 0.55f), ink, label, s * 0.75f);
            dl.AddLine(new Vector2(x, midY + fs * 0.62f), new Vector2(x + w, midY + fs * 0.62f), ink, (lit ? 2f : 1.2f) * s);
            var tip = new Vector2(max.X - 24f * s, midY);
            dl.AddLine(tip - new Vector2(8f, 7f) * s, tip, ink, 2.4f * s);
            dl.AddLine(tip + new Vector2(-8f, 7f) * s, tip, ink, 2.4f * s);
            if (lit) dl.AddRect(min, max, White, 0f, ImDrawFlags.None, 2f * s);
            starsEnd = x - 40f * s;
        }

        // Stars twinkle along the free part of the bar.
        const int Stars = 7;
        for (int i = 0; i < Stars; i++)
        {
            float x = float.Lerp(textEnd + 50f * s, starsEnd, i / (Stars - 1f));
            float shine = MathF.Pow(MathF.Max(0f, MathF.Sin((_animTime / Motion.Breath + i * 0.37f) * MathF.Tau)), 3f);
            var star = new Vector2(x, midY + (i % 2 == 0 ? -6f : 7f) * s * (i == Stars - 1 ? 0f : 1f));
            DrawDiamond(dl, star, 2f * s, 2.8f * s, Fade(GoldBright, 0.55f));
            DrawSparkle(dl, star, (4f + 10f * shine) * s, Fade(GoldBright, shine));
        }

        Glow(dl, plate, half.X * (1.25f + 0.25f * swell), Fade(GoldBright, 0.22f + 0.33f * swell));
        int from = dl.VtxBuffer.Size;
        ButtonPlate(dl, plate - half, plate + half, s, PlateTone.Claim, new PlateState());
        // Polished gold over the plate's dark metal, with a bright upper edge.
        var face = half - new Vector2(4f, 3f) * s;
        HexShape(dl, plate - face, plate + face, Cream95c, Amber82, Ivory, 1.4f * s);
        if (plateSweep is > 0f and < 1f)
        {
            float x = float.Lerp(plate.X - half.X, plate.X + half.X, plateSweep);
            LightBand(dl, new Vector2(x, midY), face.Y, 30f * s, 9f * s, face.X, White, plate.X);
        }
        TextBold(dl, _body, tagFs, new Vector2(plate.X - half.X + 25f * s, midY - tagFs * 0.45f), Umber16, tag, 0.8f * s);
        WarpVertices(dl, from, plate, 1f + SwellSize * swell, 1f);

        // Sparks thrown off the plate as the flash leaves it.
        const int Sparks = 12;
        var reach = half * (1f + SwellSize * swell);
        for (int i = 0; i < Sparks; i++)
        {
            float age = (cycle + i * 0.381966f) % 1f / 0.45f;
            if (age >= 1f) continue;
            float angle = i * 2.399963f;
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var at = plate + dir * reach * (0.9f + 0.28f * EaseOutCubic(age));
            DrawSparkle(dl, at, (3f + 7f * MathF.Sin(age * MathF.PI)) * s, Fade(i % 3 == 0 ? White : GoldBright, 1f - age * age));
        }
    }

    /// <summary>
    /// A slanted band of light with soft edges. With <paramref name="hexHalf"/> set it is trimmed to a pointed plate of
    /// that half width around <paramref name="hexX"/>.
    /// </summary>
    private static void LightBand(ImDrawListPtr dl, Vector2 at, float halfH, float halfW, float slant, float hexHalf, uint col, float hexX = 0f)
    {
        int rows = Math.Clamp((int)MathF.Ceiling(halfH * 2f), 8, 96); // about one per pixel, so slants stay smooth
        uint clear = Fade(col, 0f);
        for (int row = 0; row < rows; row++)
        {
            float t0 = -1f + 2f * row / rows, t1 = -1f + 2f * (row + 1) / rows;
            float y0 = at.Y + t0 * halfH, y1 = at.Y + t1 * halfH;
            float shift = -slant * (t0 + t1) * 0.5f, c = at.X + shift, l = c - halfW, r = c + halfW;
            float lo = float.MinValue, hi = float.MaxValue;
            if (hexHalf > 0f)
            {
                float inset = halfH * 0.84f * MathF.Max(MathF.Abs(t0), MathF.Abs(t1));
                lo = hexX - hexHalf + inset;
                hi = hexX + hexHalf - inset;
            }
            void Half(float a, float b, bool rising)
            {
                float x0 = MathF.Max(a, lo), x1 = MathF.Min(b, hi);
                if (x1 <= x0) return;
                uint At(float x) => Lerp(clear, col, rising ? (x - a) / (b - a) : (b - x) / (b - a));
                dl.AddRectFilledMultiColor(new Vector2(x0, y0), new Vector2(x1, y1), At(x0), At(x1), At(x1), At(x0));
            }
            Half(l, c, true);
            Half(c, r, false);
        }
    }

    private void DrawHubOverviewTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, TownHubOverview ov, TrophySummary? trophies = null,
        string? availableUpdateVersion = null, bool updateLink = false)
    {
        float leftX = 64f * s;
        float rightEdge = size.X - 64f * s;
        float gap = 30f * s;
        float totalW = rightEdge - leftX;
        float leftW = MathF.Round((totalW - gap) * 0.535f);
        float rightX = leftX + leftW + gap;
        float rightW = rightEdge - rightX;

        if (!string.IsNullOrWhiteSpace(availableUpdateVersion))
        {
            float bannerH = 42f * s;
            DrawUpdateAvailableBanner(dl, new Vector2(leftX, top), new Vector2(rightEdge, top + bannerH), s, availableUpdateVersion, updateLink);
            if (updateLink) _updateLinkRect = new Vector4(leftX, top, rightEdge, top + bannerH);
            top += bannerH + 12f * s;
        }

        // The wallet and completed runs stay in the header. Give permanent progression one
        // focal point with live rank progress and a single, unmistakable way into the shop.
        float heroH = 166f * s;
        var a = new Vector2(leftX, top);
        var b = a + new Vector2(leftW, heroH);
        dl.AddRectFilledMultiColor(a, b, Tint(Blue32, 254), Tint(Blue49, 254),
            Tint(Blue32, 254), Tint(Blue27, 254));
        var seal = new Vector2(a.X + 92f * s, (a.Y + b.Y) * 0.5f);
        float radius = 50f * s;
        _ui?.Fit(dl, "shop_gene_circle01_add", seal - new Vector2(radius * 1.34f), seal + new Vector2(radius * 1.34f), Tint(Sky86, 168));
        if (_ui?.Fit(dl, "cmn_win_category01", seal - new Vector2(radius * 0.84f), seal + new Vector2(radius * 0.84f), GoldBright) != true)
            Crest(dl, seal, radius * 0.65f, GoldBright, s);
        DrawOrnateFrame(dl, a, b, 0, Fade(GoldBright, 0.86f), s, 6f, 31f);
        float textX = a.X + 177f * s;
        float gaugeEnd = b.X - 302f * s;
        TextSpaced(dl, _small, Font.Label * s, new Vector2(textX, a.Y + 22f * s), GoldBright, "PERMANENT UPGRADES", 2f * s);
        string ranks = ov.OwnedMetaRanks.ToString();
        ChromeText(dl, _num, Font.Title40 * s, new Vector2(textX, a.Y + 46f * s), ranks, 1f,
            Cream99, Amber81, Tint(Navy26, 245), 1.4f * s);
        float rw = MathF.Max(Measure(_num, Font.Title40 * s, ranks).X, ChromeNumberWidth(ranks, 39f * s * 1.3f));
        Text(dl, _body, Font.Lead * s, new Vector2(textX + rw + 14f * s, a.Y + 61f * s), HudText, $"/ {ov.MaxMetaRanks} ranks unlocked");
        float fraction = ov.MaxMetaRanks > 0 ? (float)ov.OwnedMetaRanks / ov.MaxMetaRanks : 0f;
        Gauge(dl, textX, gaugeEnd, a.Y + 103f * s, 7f * s, Math.Clamp(fraction, 0f, 1f), Sky68, CyanBright, s);
        string remaining = ov.GoldToMaxAll > 0 ? $"{ov.GoldToMaxAll:N0} gold to unlock all ranks" : "Every Shop rank bought";
        Text(dl, _body, Font.Body * s, new Vector2(textX, a.Y + 120f * s), HudText, remaining);

        var button = new Vector2(b.X - 263f * s, a.Y + 26f * s);
        var end = new Vector2(b.X - 32f * s, a.Y + 76f * s);
        int shop = RegisterQuickJump(new Vector4(button.X, button.Y, end.X, end.Y), TownHubTab.LegacyShop);
        PlateButton(dl, button, end, s, "Shop", Font.Value * s, PlateTone.Action, new(Focused: shop == _hubQuickFocus),
            icon: "cmn_main_coin01");

        var exBtn = new Vector2(b.X - 263f * s, a.Y + 88f * s);
        var exEnd = new Vector2(b.X - 32f * s, a.Y + 138f * s);
        int exJump = RegisterQuickJump(new Vector4(exBtn.X, exBtn.Y, exEnd.X, exEnd.Y), TownHubTab.Exchange);
        PlateButton(dl, exBtn, exEnd, s, "Exchange Shop", Font.Value * s, PlateTone.Action, new(Focused: exJump == _hubQuickFocus),
            icon: "ps_cmn_icon33_03");

        // ---- Main Left Panel: Active Starting Bonuses + Codex Quick Access ----
        var statMin = new Vector2(leftX, top + heroH + 18f * s);
        var statMax = new Vector2(leftX + leftW, bot);
        FrostPanel(dl, statMin, statMax, s, Frost.Normal);
        DrawOrnateFrame(dl, statMin, statMax, 0, Fade(InkFaint, 0.78f), s, 6f, 30f);
        DrawDamask(dl, new Vector2(statMax.X - leftW * 0.18f, statMin.Y + (statMax.Y - statMin.Y) * 0.45f), leftW * 0.42f, (statMax.Y - statMin.Y) * 0.65f, Tint(Blue66, 22), 1.4f * s);

        float padX = 28f * s;
        float sy = SectionTab(dl, new Vector2(statMin.X + padX - 4f * s, statMin.Y + 20f * s), "Starting Bonuses", statMax.X - padX, s, "From your Shop ranks") + 6f * s;

        float innerW = leftW - padX * 2f;
        float innerGap = 32f * s;
        float colW = (innerW - innerGap) * 0.5f;
        float col1X0 = statMin.X + padX;
        float col1X1 = col1X0 + colW;
        float col2X0 = col1X1 + innerGap;
        float col2X1 = statMax.X - padX;

        DrawDiamond(dl, new Vector2(col1X0 + 5f * s, sy + 9f * s), 4f * s, 4f * s, InkCyan);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(col1X0 + 16f * s, sy + 2f * s), InkCyan, "OFFENSE & SPELLS", 1.4f * s);
        DrawDiamond(dl, new Vector2(col2X0 + 5f * s, sy + 9f * s), 4f * s, 4f * s, InkGreen);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(col2X0 + 16f * s, sy + 2f * s), InkGreen, "DEFENSE, CRIT & UTILITY", 1.4f * s);
        sy += 26f * s;

        float midRuleX = col1X1 + innerGap * 0.5f;
        int statRows = Math.Max(ov.OffenseStats.Length, ov.DefenseUtilityStats.Length);
        // Reserve the bottom band for the Trophies & Records bar; the stat grid and compendium cards stay above it.
        float trophiesH = 74f * s;
        float trophiesGap = 10f * s;
        float trophiesTop = statMax.Y - 16f * s - trophiesH;
        float qBottom = trophiesTop - trophiesGap;
        float qTabY = qBottom - 197f * s;
        float rowH = Math.Min(48f * s, (qTabY - 14f * s - sy) / Math.Max(1, statRows));
        dl.AddLine(new Vector2(midRuleX, sy + 4f * s), new Vector2(midRuleX, sy + statRows * rowH - 6f * s), Fade(InkFaint, 0.35f), 1f * s);

        for (int i = 0; i < ov.OffenseStats.Length; i++)
        {
            var r = ov.OffenseStats[i];
            uint vc = !r.Active ? InkSoft : r.Tone == 2 ? InkGold : InkCyan;
            LeaderRow(dl, col1X0, col1X1, sy + i * rowH, rowH, r.Label, r.Value, InkSoft, vc, s, r.Active ? vc : 0);
        }
        for (int i = 0; i < ov.DefenseUtilityStats.Length; i++)
        {
            var r = ov.DefenseUtilityStats[i];
            uint vc = !r.Active ? InkSoft : r.Tone == 3 ? InkGreen : r.Tone == 2 ? InkGold : InkCyan;
            LeaderRow(dl, col2X0, col2X1, sy + i * rowH, rowH, r.Label, r.Value, InkSoft, vc, s, r.Active ? vc : 0);
        }

        // Four equal destinations, paired with the four tab labels above. Distribute
        // available height between the stats and icons on taller displays.
        float qTop = SectionTab(dl, new Vector2(statMin.X + padX - 4f * s, qTabY), "Field Compendium", statMax.X - padX, s) + 4f * s;
        float qH = qBottom - qTop;
        float qGap = 12f * s;

        (TownHubTab Tab, string Title, string Sub, string IconKey)[] cards =
        [
            (TownHubTab.Attacks, "Attacks", "Spells & evolutions", "Lapide"),
            (TownHubTab.Passives, "Passives", "Effects & catalysts", "Astral Might"),
            (TownHubTab.Runes, "Runes", "Star quality & cost", "cmn_icequ_05_04_ex01"),
            (TownHubTab.Masteries, "Masteries", "Hero skills & tiers", "cmn_icequ_05_04_chr_plus"),
        ];
        float qW = (innerW - qGap * (cards.Length - 1)) / cards.Length;
        for (int i = 0; i < cards.Length; i++)
        {
            var p = new Vector2(col1X0 + i * (qW + qGap), qTop);
            var q = p + new Vector2(qW, qH);
            int idx = RegisterQuickJump(new Vector4(p.X, p.Y, q.X, q.Y), cards[i].Tab);
            bool focused = idx == _hubQuickFocus;
            if (focused) SelectionBar(dl, p, q, s);
            else if (_ui?.NineSlice(dl, "ps_cmn_base53", p, q, 0.85f * s, 0xffffffffu) != true)
                FrostPanel(dl, p, q, s, Frost.Normal, shadow: false);

            float icSz = Math.Min(67f * s, qH - 80f * s);
            var icCenter = new Vector2((p.X + q.X) * 0.5f, p.Y + 14f * s + icSz * 0.5f);
            if (cards[i].Tab == TownHubTab.Runes)
                DrawRuneIcon(dl, icCenter, icSz, cards[i].IconKey, "cmn_icskill_05_00", "Special", 5, s, 1f);
            else if (cards[i].Tab == TownHubTab.Masteries)
                DrawMasteryIcon(dl, icCenter, icSz, cards[i].IconKey, "cmn_icskill_05_01", SkillMasteryStyle.Essence, 3, s, 1f);
            else
                Icon(dl, cards[i].IconKey, icCenter - new Vector2(icSz * 0.5f), icSz, AccentFor(cards[i].IconKey));

            Center(dl, _body, Font.Lead * s, new Vector2(icCenter.X, q.Y - 64f * s), focused ? HudText : Ink, cards[i].Title);
            Center(dl, _body, Font.Label * s, new Vector2(icCenter.X, q.Y - 35f * s), focused ? HudText : InkSoft, cards[i].Sub);
        }

        // ---- Trophies & Records bar (profile-backed lifetime tallies + chest pity) ----
        var tr = trophies ?? new TrophySummary(ov.CompletedRuns, 0, 0, 0, 0, 0, RewardOdds.HardPity3, 0, RewardOdds.HardPity5);
        var tMin = new Vector2(col1X0, trophiesTop);
        var tMax = new Vector2(col2X1, statMax.Y - 16f * s);
        FrostRow(dl, tMin, tMax);
        dl.AddRect(tMin, tMax, Fade(InkGold, 0.45f), 3f * s, ImDrawFlags.None, 1f * s);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(tMin.X + 12f * s, tMin.Y + 7f * s), InkGold, "TROPHIES & RECORDS", 1.5f * s);
        AlignRight(dl, _small, Font.Caption * s, new Vector2(tMax.X - 12f * s, tMin.Y + 7f * s), InkSoft, $"Completed Runs {tr.CompletedRuns:N0}");

        var tColW = (tMax.X - tMin.X - 24f * s) / 4f;
        (string Label, string Value)[] records =
        [
            ("Bosses", $"{tr.TotalBossesDefeated:N0}"),
            ("Mimics", $"{tr.TotalMimicKills:N0}"),
            ("Best Gold", tr.BestRunGold > 0 ? $"{tr.BestRunGold:N0}" : "—"),
            ("Best Wager", tr.BestWagerWin > 0 ? $"{tr.BestWagerWin:N0}" : "—"),
        ];
        for (int i = 0; i < records.Length; i++)
        {
            var cx0 = tMin.X + 12f * s + i * tColW;
            var lbl = records[i].Label.ToUpperInvariant();
            TextSpaced(dl, _small, Font.Caption * s, new Vector2(cx0, tMin.Y + 25f * s), InkSoft, lbl, 1.2f * s);
            var lw = MeasureSpaced(_small, Font.Caption * s, lbl, 1.2f * s);
            var val = FitText(_body, Font.Label * s, records[i].Value, Math.Max(20f * s, tColW - lw - 16f * s));
            TextBold(dl, _body, Font.Label * s, new Vector2(cx0 + lw + 7f * s, tMin.Y + 22f * s), i == 3 && tr.BestWagerWin > 0 ? InkGold : Ink, val, s * 0.75f);
        }

        // Chest pity dry-count pips (3x gold, 5x cyan), matching the combat HUD micro-row.
        {
            int hard3 = Math.Max(1, tr.Hard3);
            int hard5 = Math.Max(1, tr.Hard5);
            float pipLabelSize = Font.Caption * s;
            float p3Step = 6.6f * s, p3Rx = 2.0f * s, p3Ry = 2.9f * s;
            float p5Step = 4.4f * s, p5Rx = 1.5f * s, p5Ry = 2.3f * s;
            float l3W = Measure(_small, pipLabelSize, "3×").X;
            float l5W = Measure(_small, pipLabelSize, "5×").X;
            float g3W = l3W + 4f * s + (hard3 - 1) * p3Step + p3Rx * 2f;
            float g5W = l5W + 4f * s + (hard5 - 1) * p5Step + p5Rx * 2f;
            float gGap = 20f * s;
            float px = tMin.X + (tMax.X - tMin.X - (g3W + gGap + g5W)) * 0.5f;
            float py = tMin.Y + 58f * s;
            Text(dl, _small, pipLabelSize, new Vector2(px, py - pipLabelSize * 0.56f), InkGold, "3×");
            px += l3W + 4f * s + p3Rx;
            for (int i = 0; i < hard3; i++)
            {
                var c = new Vector2(px + i * p3Step, py);
                if (i < tr.Dry3) DrawDiamond(dl, c, p3Rx, p3Ry, InkGold, Fade(Tint(White, 210), 0.9f), 0.7f * s);
                else DrawDiamond(dl, c, p3Rx, p3Ry, 0, Fade(InkGold, 0.4f), 0.7f * s);
            }
            px += (hard3 - 1) * p3Step + p3Rx + gGap;
            Text(dl, _small, pipLabelSize, new Vector2(px, py - pipLabelSize * 0.56f), InkCyan, "5×");
            px += l5W + 4f * s + p5Rx;
            for (int i = 0; i < hard5; i++)
            {
                var c = new Vector2(px + i * p5Step, py);
                if (i < tr.Dry5) DrawDiamond(dl, c, p5Rx, p5Ry, InkCyan, Fade(Tint(White, 210), 0.9f), 0.6f * s);
                else DrawDiamond(dl, c, p5Rx, p5Ry, 0, Fade(InkCyan, 0.4f), 0.6f * s);
            }
        }

        // ---- Right column: standard expedition rules and evolution recipes ----
        var rMin = new Vector2(rightX, top);
        var rMax = new Vector2(rightEdge, bot);
        FrostPanel(dl, rMin, rMax, s, Frost.Normal);
        DrawOrnateFrame(dl, rMin, rMax, 0, Fade(InkFaint, 0.78f), s, 6f, 30f);
        DrawDamask(dl, new Vector2(rMax.X - rightW * 0.2f, rMin.Y + (rMax.Y - rMin.Y) * 0.36f), rightW * 0.48f, (rMax.Y - rMin.Y) * 0.62f, Tint(Blue66, 22), 1.4f * s);

        float rx0 = rMin.X + 28f * s;
        float rx1 = rMax.X - 28f * s;
        float ry = SectionTab(dl, new Vector2(rx0 - 4f * s, rMin.Y + 20f * s), "Expedition Rules", rx1, s, "Full run  ·  Offline party") + 2f * s;

        (string Label, string Val, uint Col)[] rules =
        [
            ("Survive", $"{F4Time(RunDirector.DefaultDurationSeconds)}  ·  {Encounters.BossSlotCount} boss waves", InkCyan),
            ("Horde", "Up to 300 foes  ·  Lv. 240-360", Ink),
            ("Bosses", $"Every {F4Time(Encounters.BossIntervalSeconds)}  ·  Lv. 250-400", InkRed),
            ("Loadout", "6 attacks  ·  6 passives  ·  6 runes  ·  3 masteries", Ink),
            ("First possible visits", $"Sierokarte {F4Time(RunDirector.SierokarteIntervalTicks / RunDirector.TicksPerSecond)}  ·  Historiath {F4Time(RunDirector.HistoriathFirstTick / RunDirector.TicksPerSecond)}", InkGold),
            ("Purchases per visit", "2 for 1-2 members  ·  3 for 3-4 members", InkGold),
            ("Critical rate above 100%", "Excess converts to damage", InkGold),
        ];
        float ruleH = 34f * s;
        foreach (var (lbl, val, col) in rules)
        {
            LeaderRow(dl, rx0, rx1, ry, ruleH, lbl, val, InkSoft, col, s, col);
            ry += ruleH;
        }

        ry = SectionTab(dl, new Vector2(rx0 - 4f * s, ry + 14f * s), "Spell Evolutions", rx1, s, "Lv. 5 spell  +  Rank 1 catalyst") + 6f * s;

        float evoGapX = 12f * s;
        float evoGapY = 7f * s;
        float evoW = (rx1 - rx0 - evoGapX) * 0.5f;
        float availEvoH = rMax.Y - 24f * s - ry;
        int evoRows = Math.Max(1, (CodexCatalog.Attacks.Length + 1) / 2);
        float evoH = MathF.Min(90f * s, (availEvoH - evoGapY * (evoRows - 1)) / evoRows);

        for (int i = 0; i < CodexCatalog.Attacks.Length; i++)
        {
            var atk = CodexCatalog.Attacks[i];
            int col = i % 2;
            int row = i / 2;
            var p = new Vector2(rx0 + col * (evoW + evoGapX), ry + row * (evoH + evoGapY));
            var q = p + new Vector2(evoW, evoH);
            int qIdx = RegisterQuickJump(new Vector4(p.X, p.Y, q.X, q.Y), TownHubTab.Attacks, atk.Index, CodexCatalog.AttackInspectStageCount);
            bool focused = qIdx == _hubQuickFocus;
            if (focused) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q);

            float ic = Math.Min(58f * s, evoH - 14f * s);
            float mid = (p.Y + q.Y) * 0.5f;
            Icon(dl, atk.EvolvedName, new Vector2(p.X + 10f * s, mid - ic * 0.5f), ic, AccentFor(atk.EvolvedName));
            float tx = p.X + 21f * s + ic;
            float maxTw = q.X - tx - 10f * s;
            bool isUnion = atk.Id == UpgradeId.ProtoBahamut;
            TextBold(dl, _body, Font.Value * s, new Vector2(tx, mid - 22f * s), focused ? HudText : isUnion ? Blue51 : InkGold,
                FitText(_body, Font.Value * s, atk.EvolvedName, maxTw), s * 0.65f);
            string pair = isUnion
                ? $"2 evolved attacks + {atk.CatalystName}"
                : $"{atk.Name} + {atk.CatalystName}";
            Text(dl, _body, Font.Label * s, new Vector2(tx, mid + 4f * s), focused ? HudText : isUnion ? Violet42 : Ink,
                FitText(_body, Font.Label * s, pair, maxTw));
        }
        if (CodexCatalog.Attacks.Length % 2 == 1)
        {
            float x = rx1 - evoW * 0.5f;
            float y = ry + (evoRows - 1) * (evoH + evoGapY) + evoH * 0.5f;
            DrawOrnateRule(dl, new Vector2(x - 128f * s, y - 11f * s), new Vector2(x + 128f * s, y - 11f * s), Fade(InkSoft, 0.8f), 1f * s, s);
            Center(dl, _body, Font.Label * s, new Vector2(x, y), InkSoft, "Choose an evolution at level up.");
        }
    }

    // ---- Unlocks ----

    private UnlockEntryView[] UnlockView(UnlockSummaryView? summary)
    {
        var entries = summary?.Entries ?? [];
        return _unlockCategory == 0 ? entries :
            entries.Where(e => e.Category == UnlockCatalog.Categories[_unlockCategory]).ToArray();
    }

    private static float UnlockFraction(UnlockEntryView entry) =>
        Math.Clamp((float)entry.CurrentProgress / Math.Max(1L, entry.TargetProgress), 0, 1);

    private static string UnlockProgress(UnlockEntryView entry) =>
        string.IsNullOrWhiteSpace(entry.ProgressText) ? $"{entry.CurrentProgress:N0} / {entry.TargetProgress:N0}" : entry.ProgressText;

    private void UnlockBadge(ImDrawListPtr dl, Vector2 center, float s, bool unlocked) => StateTag(dl, center, s, unlocked);

    // Claimable rows and the detail panel share one action control: a gold UNLOCK button while pending,
    // a static LOCKED tag before the challenge is met, and a static UNLOCKED tag once claimed.
    private void UnlockAction(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, UnlockEntryView e, bool focused, bool hovered, bool large)
    {
        if (e.State != UnlockState.Claimable)
        {
            StateTag(dl, (min + max) * 0.5f, s * (large ? 1.25f : 1f), e.State == UnlockState.Claimed);
            return;
        }
        PlateButton(dl, min, max, s, "UNLOCK", (large ? Font.Lead : Font.Body) * s, PlateTone.Claim,
            new(Focused: focused, Hovered: hovered, Pressed: ClaimHeld(e.CatalogIndex) || PreviewClaimHeld == e.CatalogIndex),
            confirmKeys: large);
    }

    /// <summary>Preview tool only: the catalog index whose UNLOCK button is drawn held down.</summary>
    internal static int PreviewClaimHeld = -1;

    /// <summary>A claim is sent when the button or key is released, so a waiting claim is the held-down state.</summary>
    private bool ClaimHeld(int catalogIndex) =>
        _pendingCommand is { Action: HudAction.ClaimUnlock } command && command.Choice == catalogIndex;

    private void DrawHubUnlocks(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, UnlockSummaryView? summary)
    {
        float x = 64 * s, end = size.X - x, w = Math.Min(994 * s, size.X * 0.52f);
        if (summary is null)
        {
            Center(dl, _body, Font.Head24 * s, new(size.X / 2, (top + bot) / 2), InkSoft, "Unlock progress is unavailable.");
            return;
        }
        float fraction = Math.Clamp((float)summary.UnlockedCount / Math.Max(1, summary.TotalCount), 0, 1);
        var banner = new Vector2(x, top + 8 * s);
        var corner = new Vector2(end, top + 80 * s);
        var skew = new Vector2(21 * s, 0);
        QuadGradient(dl, banner + skew, new(end, banner.Y), corner - skew, new(x, corner.Y),
            Sapphire, Blue43, Blue27, Plate);
        dl.AddLine(banner + skew, new(end, banner.Y), GoldBright, 1.5f * s);
        float middle = (banner.Y + corner.Y) / 2;
        DrawDiamond(dl, new(x + 46 * s, middle), 10 * s, 13 * s, Gold, Ivory, s);
        DrawSparkle(dl, new(x + 46 * s, middle), 8 * s, Ivory);
        TextBold(dl, _body, Font.Head24 * s, new(x + 71 * s, middle - 14 * s), Ivory, "Challenge Progress", s);
        Gauge(dl, x + 324 * s, end - 346 * s, middle, 14 * s, fraction, GoldDeep, GoldBright, s);
        AlignRight(dl, _body, Font.Head24 * s, new(end - 42 * s, middle - 13 * s), Ivory,
            $"{summary.UnlockedCount} / {summary.TotalCount} Unlocked  ·  {fraction * 100:0}%");

        top += 103 * s;
        DrawHubFilters(dl, x, top, w, s, UnlockCatalog.Categories, _unlockCategory, _hubRuneCatHovered, _hubRuneCatRects);
        var view = UnlockView(summary);
        float start = top + 48 * s;
        if (view.Length == 0)
        {
            Text(dl, _body, Font.Value * s, new(x, start), InkSoft, "No challenges in this category.");
            return;
        }
        int visible = _unlockVisible = Math.Max(1, (int)MathF.Round((bot - start) / (98 * s)));
        float step = (bot - start + 6 * s) / visible;
        _unlockSelected = Math.Clamp(_unlockSelected, 0, view.Length - 1);
        if (_unlockFollow) _unlockScroll = Math.Clamp(_unlockScroll, _unlockSelected - visible + 1, _unlockSelected);
        _unlockScroll = Math.Clamp(_unlockScroll, 0, Math.Max(0, view.Length - visible));
        for (int row = 0; row < visible && row + _unlockScroll < view.Length; row++)
        {
            int index = row + _unlockScroll;
            var e = view[index];
            bool locked = e.State == UnlockState.Locked;
            bool rewardTone = !locked;
            var p = new Vector2(x, start + row * step);
            var q = p + new Vector2(w, step - 6 * s);
            _hubListRects.Add((new(p.X, p.Y, q.X, q.Y), index));
            bool active = index == _unlockSelected;
            if (active) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q, locked ? 0.82f : 1f);
            float cy = (p.Y + q.Y) / 2;
            var ic = new Vector2(x + 49 * s, cy);
            if (rewardTone) Glow(dl, ic, 42 * s, Fade(GoldBright, 0.78f));
            UnlockIcon(dl, e.IconKey, ic, 58 * s, s, rewardTone || active ? 1 : 0.68f);
            if (locked) DrawUnlockLock(dl, ic + new Vector2(20, 18) * s, 12 * s, s);
            float actionW = 144f * s, actionH = 40f * s;
            float actionRight = q.X - 24f * s;
            float actionLeft = actionRight - actionW;
            float progressRight = actionLeft - 16f * s;
            float tx = x + 94 * s;
            float textMax = Math.Max(80f * s, progressRight - 228f * s - tx - 16f * s);
            TextBold(dl, _body, Font.Head24 * s, new(tx, cy - 27 * s), active ? HudText : Ink,
                FitText(_body, Font.Head24 * s, e.Title, textMax), s * 0.75f);
            Text(dl, _body, Font.Body * s, new(tx, cy + 5 * s), active ? HudText : InkSoft,
                FitText(_body, Font.Body * s, e.ConditionText, textMax));
            var aMin = new Vector2(actionLeft, cy - actionH * 0.5f);
            var aMax = new Vector2(actionRight, cy + actionH * 0.5f);
            if (e.State == UnlockState.Claimable)
                _unlockClaimRects.Add((new Vector4(aMin.X, aMin.Y, aMax.X, aMax.Y), e.CatalogIndex));
            UnlockAction(dl, aMin, aMax, s, e, active, _unlockClaimHovered == e.CatalogIndex, large: false);
            AlignRight(dl, _body, Font.Body * s, new(progressRight, cy - 24 * s), active ? HudText : Ink, UnlockProgress(e));
            Gauge(dl, progressRight - 228 * s, progressRight, cy + 17 * s, 8 * s, UnlockFraction(e),
                rewardTone ? GoldDeep : InkCyan, rewardTone ? GoldBright : CyanBright, s);
        }
        _hubScrollTrackRect = DrawListScrollbar(dl, x + w + 10 * s, start, bot, s, view.Length, visible, _unlockScroll, _hubScrollDragging);
        DrawUnlockDetail(dl, new(x + w + 40 * s, top), new(end, bot), s, view[_unlockSelected]);
    }

    private void DrawUnlockLock(ImDrawListPtr dl, Vector2 c, float r, float s)
    {
        dl.AddCircleFilled(c, r, Sapphire, 24);
        dl.AddCircle(c, r, GoldBright, 24, s);
        if (_ui?.Fit(dl, "cmn_win_lock01", c - new Vector2(r * 0.72f), c + new Vector2(r * 0.72f), Ivory) != true)
        {
            dl.AddCircle(c - new Vector2(0, r * 0.2f), r * 0.32f, Ivory, 12, 2 * s);
            dl.AddRectFilled(c - new Vector2(r * 0.42f, 0), c + new Vector2(r * 0.42f, r * 0.46f), Ivory);
        }
    }

    private void DrawUnlockDetail(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, UnlockEntryView e)
    {
        bool earned = e.State == UnlockState.Claimed;
        bool locked = e.State == UnlockState.Locked;
        bool rewardTone = !locked;
        uint accent = rewardTone ? InkGold : InkCyan;
        float cx = (p.X + q.X) / 2, left = p.X + 44 * s, right = q.X - 44 * s;
        FrostPanel(dl, p, q, s, rewardTone ? Frost.Gold : Frost.Normal);
        DrawOrnateFrame(dl, p, q, 0, Fade(accent, 0.75f), s, 6, 36);
        var c = new Vector2(cx, p.Y + 158 * s);
        DrawDamask(dl, c, (q.X - p.X) * 0.83f, 220 * s, Fade(accent, 0.12f), 1.5f * s);
        RibbonPlate(dl, new(cx, p.Y + 52 * s), 238 * s, 27 * s, e.Category.ToUpperInvariant(), s, Ivory,
            rewardTone ? GoldBright : CyanBright, lit: rewardTone ? 2 : 1);
        Glow(dl, c, 106 * s, Fade(rewardTone ? GoldBright : CyanBright, 0.46f));
        dl.AddCircle(c, 66 * s, Fade(accent, 0.5f), 64, s);
        DrawDiamond(dl, c, 75 * s, 75 * s, 0, Fade(accent, 0.42f), 1.5f * s);
        UnlockIcon(dl, e.IconKey, c, 112 * s, s, 1);
        if (locked) DrawUnlockLock(dl, c + new Vector2(49, 49) * s, 20 * s, s);
        else if (earned) DrawSparkle(dl, c + new Vector2(48, -46) * s, 11 * s, GoldBright);
        Center(dl, _title, Font.Title40 * s, new(cx, p.Y + 246 * s), Ink, e.Title);
        float actionW = 272f * s, actionH = 50f * s;
        float actionMidY = p.Y + 321f * s;
        var aMin = new Vector2(cx - actionW * 0.5f, actionMidY - actionH * 0.5f);
        var aMax = new Vector2(cx + actionW * 0.5f, actionMidY + actionH * 0.5f);
        if (e.State == UnlockState.Claimable)
            _unlockDetailClaimRect = new Vector4(aMin.X, aMin.Y, aMax.X, aMax.Y);
        UnlockAction(dl, aMin, aMax, s, e, false, _unlockDetailClaimHovered, large: true);

        float y = SectionTab(dl, new(left, p.Y + 360 * s), "Reward", right, s);
        TextBold(dl, _body, Font.Head24 * s, new(left + 12 * s, y + 6 * s), accent, e.RewardLabel, s * 0.7f);
        y = SectionTab(dl, new(left, p.Y + 472 * s), "Challenge", right, s);
        Paragraph(dl, _body, Font.Lead * s, new(left + 12 * s, y + 6 * s), right - left - 24 * s, Ink, e.ConditionText);
        DrawOrnateRule(dl, new(left, q.Y - 128 * s), new(right, q.Y - 128 * s), Fade(accent, 0.6f), s, s);
        TextSpaced(dl, _small, Font.Label * s, new(left, q.Y - 96 * s), InkSoft, "PROGRESS", 1.5f * s);
        AlignRight(dl, _body, Font.Head24 * s, new(right, q.Y - 102 * s), accent, UnlockProgress(e));
        Gauge(dl, left, right, q.Y - 49 * s, 12 * s, UnlockFraction(e),
            earned ? GoldDeep : InkCyan, earned ? GoldBright : CyanBright, s);
    }

    // ---- Tab 1: Legacy Shop ----

    private void DrawHubLegacyShopTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, HudState hud)
    {
        var categories = ShopCategories(hud);
        var view = ShopView(hud);
        _selected = view.Length == 0 ? 0 : Math.Clamp(_selected, 0, view.Length - 1);

        var leftX = 64f * s;
        var listW = Math.Min(720f * s, size.X * 0.40f);
        var listTop = top;
        if (categories.Length > 1)
        {
            float keyWidth = MeasureKeycap("<", s) + 8f * s;
            Keycap(dl, new Vector2(leftX, top + 15f * s), "<", s);
            DrawHubFilters(dl, leftX + keyWidth, top, listW - keyWidth * 2f, s, categories, _shopCategory, _shopTabHovered, _shopTabRects);
            Keycap(dl, new Vector2(leftX + listW - MeasureKeycap(">", s), top + 15f * s), ">", s);
            listTop += 46f * s;
        }

        var rowH = 74f * s;
        var rowStep = 80f * s;
        var visible = Math.Max(1, (int)((bot - listTop + 6f * s) / rowStep));
        _shopVisible = visible;
        if (_shopScrollFollow)
        {
            if (_selected < _shopScroll) _shopScroll = _selected;
            if (_selected >= _shopScroll + visible) _shopScroll = _selected - visible + 1;
        }
        _shopScroll = Math.Clamp(_shopScroll, 0, Math.Max(0, view.Length - visible));
        for (int row = 0; row < visible && _shopScroll + row < view.Length; row++)
        {
            int i = _shopScroll + row;
            var e = view[i];
            var p = new Vector2(leftX, listTop + row * rowStep);
            var q = p + new Vector2(listW, rowH);
            _shopRowRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));
            ShopRow(dl, p, q, s, e, i == _selected, hud.BankedGold);
        }
        float trackBot = listTop + visible * rowStep - (rowStep - rowH);
        _shopScrollTrackRect = DrawListScrollbar(dl, leftX + listW + 10f * s, listTop, trackBot, s, view.Length, visible, _shopScroll, _shopScrollDragging);
        if (view.Length == 0)
            Text(dl, _body, Font.Value * s, new Vector2(leftX + 20f * s, listTop + 20f * s), InkSoft, "No upgrades in this category.");

        var dMin = new Vector2(leftX + listW + 36f * s, top);
        var dMax = new Vector2(size.X - 64f * s, bot);
        if (view.Length > 0)
            ShopDetail(dl, dMin, dMax, s, view[_selected], hud);
    }

    // ---- Tab 2: Attack Spells & Evolutions Grimoire ----

    private void DrawHubAttacksTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, MetaProfile meta)
    {
        var attacks = CodexCatalog.Attacks;
        _attackSelected = Math.Clamp(_attackSelected, 0, attacks.Length - 1);
        _attackStage = Math.Clamp(_attackStage, 1, CodexCatalog.AttackInspectStageCount);

        float leftX = 64f * s;
        float listW = Math.Min(690f * s, size.X * 0.39f);

        // Subheader above list
        DrawDiamond(dl, new Vector2(leftX + 6f * s, top + 12f * s), 4f * s, 4f * s, InkCyan);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(leftX + 18f * s, top + 5f * s), Ink, $"AUTO-CAST ATTACK SPELLS ({attacks.Length})", 1.5f * s);
        AlignRight(dl, _small, Font.Caption * s, new Vector2(leftX + listW, top + 4f * s), Ink, "Up to 6 active per run");

        float listTop = top + 30f * s;
        float rowH = 74f * s;
        float rowStep = 80f * s;
        int visible = Math.Max(1, (int)((bot - listTop + 6f * s) / rowStep));
        _attackVisible = visible;
        if (_attackScrollFollow)
        {
            if (_attackSelected < _attackScroll) _attackScroll = _attackSelected;
            if (_attackSelected >= _attackScroll + visible) _attackScroll = _attackSelected - visible + 1;
        }
        _attackScroll = Math.Clamp(_attackScroll, 0, Math.Max(0, attacks.Length - visible));

        for (int row = 0; row < visible && _attackScroll + row < attacks.Length; row++)
        {
            int i = _attackScroll + row;
            var a = attacks[i];
            bool sel = i == _attackSelected;
            var p = new Vector2(leftX, listTop + row * rowStep);
            var q = p + new Vector2(listW, rowH);
            _hubListRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));

            if (sel) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q);

            float icSz = rowH - 14f * s;
            string icKey = sel && _attackStage >= CodexCatalog.AttackInspectStageCount ? a.EvolvedName : a.Name;
            Icon(dl, icKey, new Vector2(p.X + 10f * s, p.Y + 7f * s), icSz, AccentFor(icKey));

            float tx = p.X + 22f * s + icSz;
            bool isUnionRow = a.Id == UpgradeId.ProtoBahamut;
            uint titleCol = sel ? White : isUnionRow ? Violet36 : Ink;
            uint evoCol = sel ? Cream98 : isUnionRow ? Violet48 : InkGold;
            uint subCol = sel ? Slate98 : InkSoft;

            TextBold(dl, _body, Font.Value * s, new Vector2(tx, p.Y + 10f * s), titleCol, a.Name, s * 0.7f);
            if (isUnionRow)
            {
                float nw = Measure(_body, Font.Value * s, a.Name).X;
                HexTag(dl, new Vector2(tx + nw + 10f * s, p.Y + 11f * s), "UNION", s,
                    Violet54, Violet42, Amber92, HudText);
            }
            Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + rowH - 27f * s), evoCol,
                isUnionRow ? $"Union · Transcends: {a.EvolvedName}" : $"Evolved: {a.EvolvedName}");

            float rx = q.X - 16f * s;
            AlignRight(dl, _small, Font.Caption * s, new Vector2(rx, p.Y + 13f * s), subCol, $"Catalyst: {a.CatalystName}");
            AlignRight(dl, _small, Font.Caption * s, new Vector2(rx, p.Y + rowH - 27f * s), sel ? White : InkCyan,
                $"CD {a.BaseLv5CooldownSeconds:0.0}s  >  {a.EvolvedCooldownSeconds:0.0}s");
        }
        _hubScrollTrackRect = DrawListScrollbar(dl, leftX + listW + 10f * s, listTop, listTop + visible * rowStep - (rowStep - rowH), s, attacks.Length, visible, _attackScroll, _hubScrollDragging);

        // ---- Right Detail Panel ----
        var dMin = new Vector2(leftX + listW + 36f * s, top);
        var dMax = new Vector2(size.X - 64f * s, bot);
        var entry = attacks[_attackSelected];
        var snap = CodexCatalog.InspectAttack(entry, _attackStage, meta);
        bool gold = snap.IsEvolved;
        var rung = RungForSpell(entry.Name, snap.IsEvolved);
        var st = StyleFor(rung, selected: false);

        FrostPanel(dl, dMin, dMax, s, rung, selected: false);
        if (rung is CardRung.Union or CardRung.Transcendent)
            DrawFiligreeCorners(dl, dMin, dMax, s, rung, selected: false);
        else
            DrawOrnateFrame(dl, dMin, dMax, 0, gold ? Fade(InkGold, 0.85f) : Fade(InkFaint, 0.8f), s, 6f, 34f);
        float w = dMax.X - dMin.X;
        DrawDamask(dl, new Vector2(dMax.X - w * 0.22f, dMin.Y + (dMax.Y - dMin.Y) * 0.42f), w * 0.48f, (dMax.Y - dMin.Y) * 0.68f,
            rung is CardRung.Union or CardRung.Transcendent ? st.Damask : gold ? Tint(Amber68, 30) : Tint(Blue66, 26), 1.5f * s);
        if (rung is CardRung.Union or CardRung.Transcendent)
            DrawFoilSheen(dl, dMin, dMax, s, rung, selected: false, alpha: 0.75f);

        string heroTitle = gold ? entry.EvolvedName : entry.Name;
        var accent = AccentFor(heroTitle);
        var ic = new Vector2(dMin.X + 94f * s, dMin.Y + 92f * s);
        if (rung is CardRung.Union or CardRung.Transcendent)
        {
            DrawUnionCrestBack(dl, ic, s, rung, selected: false, laurelScale: 0.40f);
            Icon(dl, heroTitle, ic - new Vector2(52f * s), 104f * s, accent);
            DrawUnionOrbitMotes(dl, ic, s, rung, frontPass: true);
        }
        else
        {
            Glow(dl, ic, 84f * s, Fade(gold ? GoldBright : accent, 0.55f), 28);
            dl.AddCircle(ic, 62f * s, Fade(gold ? InkGold : InkFaint, 0.55f), 44, 1.2f * s);
            Icon(dl, heroTitle, ic - new Vector2(52f * s), 104f * s, accent);
            if (gold)
            {
                DrawSparkle(dl, ic + new Vector2(-46f * s, -44f * s), 10f * s, GoldBright, 0.6f);
                DrawSparkle(dl, ic + new Vector2(46f * s, 40f * s), 8f * s, Tint(White, 240), 0.5f);
            }
        }

        float tx0 = dMin.X + 184f * s;
        float maxTitleW = dMax.X - tx0 - 36f * s;
        float tsz = Math.Min(Font.Title36 * s, Font.Title36 * s * maxTitleW / Math.Max(1f, Measure(_title, Font.Title36 * s, heroTitle).X));
        TextBold(dl, _title, tsz, new Vector2(tx0, dMin.Y + 28f * s), st.InkTitle, heroTitle, s);

        float tagY = dMin.Y + 74f * s;
        float tagX = tx0;
        if (rung == CardRung.Transcendent)
            tagX += HexTag(dl, new Vector2(tagX, tagY), "TRANSCENDENT FORM", s, Blue57, Blue41, Slate97, HudText) + 8f * s;
        else if (rung == CardRung.Union)
            tagX += HexTag(dl, new Vector2(tagX, tagY), "UNION SUMMON", s, Violet54, Violet42, Amber92, HudText) + 8f * s;
        else if (gold)
            tagX += HexTag(dl, new Vector2(tagX, tagY), "EVOLVED FORM", s, Amber74, Amber60, GoldBright, HudText) + 8f * s;
        tagX += HexTag(dl, new Vector2(tagX, tagY), entry.ElementTag, s, Blue43, Blue32, Blue89, HudText) + 8f * s;
        tagX += HexTag(dl, new Vector2(tagX, tagY), entry.SynergyTag, s, Blue49, Blue37, CyanBright, HudText) + 8f * s;
        HexTag(dl, new Vector2(tagX, tagY), entry.RoleTag, s, Slate46, Blue32, Slate89, HudText);

        string subForm = rung == CardRung.Transcendent
            ? $"Transcended from {entry.Name} (Lv.5) + {entry.CatalystName}"
            : rung == CardRung.Union
                ? $"Union Form (fuses 2 evolved attacks)  ·  Transcends into {entry.EvolvedName} with {entry.CatalystName}"
                : gold
                    ? $"Evolved from {entry.Name} (Lv.5) + {entry.CatalystName}"
                    : $"Base Form  ·  Evolves into {entry.EvolvedName} with {entry.CatalystName}";
        Text(dl, _body, Font.Label * s, new Vector2(tx0, dMin.Y + 112f * s), rung is CardRung.Union or CardRung.Transcendent ? st.InkAccent : gold ? InkGold : InkSoft, subForm);

        // Interactive Rank Inspector Selector (Lv 1 .. Lv 5 + EVOLVED)
        float ex0 = dMin.X + 36f * s;
        float ex1 = dMax.X - 36f * s;
        float stageY = dMin.Y + 158f * s;
        string[] stageLabels = ["Lv 1", "Lv 2", "Lv 3", "Lv 4", "Lv 5", "EVOLVED"];
        DrawStageSelectorBar(dl, ex0, ex1, stageY, s, stageLabels, _attackStage - 1, goldLast: true);

        // Description + Mechanics Note
        string desc = gold ? entry.EvolutionDescription : entry.BaseDescription;
        float py = Paragraph(dl, _body, Font.Body * s, new Vector2(ex0, stageY + 46f * s), ex1 - ex0, Ink, desc, 1.28f, 2);
        py = Paragraph(dl, _small, Font.Label * s, new Vector2(ex0, py + 2f * s), ex1 - ex0, InkSoft, _details ? entry.MechanicsDetails : entry.MechanicsNote, 1.26f, _details ? 3 : 2);
        _detailsRect = DetailsChip(dl, dMin + new Vector2(w - 36f * s, 18f * s), s, _detailsHovered);

        // Section 1: Combat Metrics at Inspected Stage
        string rightNote = snap.HasMetaBonuses ? "Base  >  With your Shop bonuses" : "Base values (no Shop bonuses owned)";
        float y = SectionTab(dl, new Vector2(ex0 - 4f * s, py + 12f * s), $"Combat Metrics  ({snap.StageLabel})", ex1, s, rightNote) + 2f * s;
        float lh = snap.DetailRows.Length > 5 ? 31f * s : 35f * s;
        foreach (var line in snap.DetailRows)
        {
            bool changed = snap.HasMetaBonuses && !string.Equals(line.Current, line.Next, StringComparison.Ordinal);
            if (changed)
                EffectRow(dl, ex0, ex1, y, lh, s, line, maxed: false);
            else
                LeaderRow(dl, ex0, ex1, y, lh, line.Label, line.Next, InkSoft, gold ? InkGold : InkCyan, s, gold ? InkGold : InkCyan);
            y += lh;
        }

        // Section 2: Growth Curve Comparison (Lv 1 -> Lv 5 -> Evolved)
        float catCardH = 74f * s;
        float catTop = dMax.Y - 24f * s - catCardH;
        if (y + 154f * s < catTop)
        {
            y = SectionTab(dl, new Vector2(ex0 - 4f * s, y + 10f * s), "Growth Overview  (Lv 1  >  Lv 5  >  Evolved)", ex1, s,
                snap.HasMetaBonuses ? "With your Shop bonuses" : "Base scaling") + 4f * s;
            DrawAttackGrowthTable(dl, ex0, ex1, y, catTop - 14f * s, s, snap);
        }

        // Bottom Card: Evolution Catalyst (clickable jump to Passives tab)
        var catMin = new Vector2(ex0, catTop);
        var catMax = new Vector2(ex1, catTop + catCardH);
        dl.AddRectFilled(catMin, catMax, gold ? Tint(Amber93b, 195) : Tint(Slate95, 185), 4f * s);
        dl.AddRect(catMin, catMax, Fade(gold ? InkGold : InkCyan, 0.55f), 4f * s, ImDrawFlags.None, 1.2f * s);

        float cIc = catCardH - 18f * s;
        Icon(dl, entry.CatalystName, new Vector2(catMin.X + 12f * s, catMin.Y + 9f * s), cIc, AccentFor(entry.CatalystName));
        float ctx = catMin.X + 24f * s + cIc;
        TextBold(dl, _body, Font.Body * s, new Vector2(ctx, catMin.Y + 12f * s), gold ? InkGold : Ink, $"Evolution Catalyst: {entry.CatalystName}", s * 0.7f);
        Text(dl, _small, Font.Caption * s, new Vector2(ctx, catMin.Y + 40f * s), InkSoft,
            $"Raise {entry.Name} to Lv.5 and own 1 rank of {entry.CatalystName} to unlock {entry.EvolvedName} on Level Up.");

        int catalystIdx = Array.FindIndex(CodexCatalog.Passives, p => p.Id == entry.CatalystId);
        if (catalystIdx >= 0)
            DrawQuickPill(dl, new Vector2(catMax.X - 156f * s, catMin.Y + (catCardH - 32f * s) * 0.5f), 142f * s, 32f * s, s, "Inspect Passive", TownHubTab.Passives, catalystIdx, 1);
    }

    private void DrawAttackGrowthTable(ImDrawListPtr dl, float x0, float x1, float top, float maxBot, float s, AttackStageSnapshot snap)
    {
        float w = x1 - x0;
        float col1 = x0 + w * 0.36f;
        float col2 = x0 + w * 0.58f;
        float col3 = x0 + w * 0.80f;

        float headerH = 26f * s;
        float rowH = 30f * s;
        (string Metric, string Lv1, string Lv5, string Evo)[] rows =
        [
            ("Power", $"{snap.Lv1Live.AttackMultiplier:0.0}x ATK", $"{snap.Lv5Live.AttackMultiplier:0.0}x ATK", $"{snap.EvolvedLive.AttackMultiplier:0.0}x ATK"),
            ("Damage Cap", Progression.FormatCompact(snap.Lv1Live.DamageCap), Progression.FormatCompact(snap.Lv5Live.DamageCap), Progression.FormatCompact(snap.EvolvedLive.DamageCap)),
            ("Cooldown", $"{snap.Lv1Live.CooldownSeconds:0.0}s", $"{snap.Lv5Live.CooldownSeconds:0.0}s", $"{snap.EvolvedLive.CooldownSeconds:0.0}s"),
            ("Blast Radius", $"{snap.Lv1Live.RadiusMeters:0.0}m", $"{snap.Lv5Live.RadiusMeters:0.0}m", $"{snap.EvolvedLive.RadiusMeters:0.0}m"),
        ];

        float tableH = Math.Min(maxBot - top, headerH + rows.Length * rowH + 6f * s);
        if (tableH < headerH + rowH) return;

        var tMin = new Vector2(x0, top);
        var tMax = new Vector2(x1, top + tableH);
        dl.AddRectFilled(tMin, tMax, Tint(White, 130), 3f * s);
        dl.AddRect(tMin, tMax, Fade(InkFaint, 0.55f), 3f * s, ImDrawFlags.None, 1f * s);
        dl.AddRectFilled(tMin, new Vector2(x1, top + headerH), Tint(Blue32, 220), 3f * s, ImDrawFlags.RoundCornersTop);

        float hy = top + (headerH - 13.5f * s) * 0.5f - 0.5f * s;
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(x0 + 14f * s, hy), HudText, "METRIC", 1.3f * s);
        Center(dl, _small, Font.Caption * s, new Vector2((col1 + col2) * 0.5f, hy), HudSoft, "LV 1");
        Center(dl, _small, Font.Caption * s, new Vector2((col2 + col3) * 0.5f, hy), CyanBright, "LV 5");
        Center(dl, _small, Font.Caption * s, new Vector2((col3 + x1) * 0.5f, hy), GoldBright, "EVOLVED");

        float ry = top + headerH + 2f * s;
        for (int i = 0; i < rows.Length && ry + rowH <= tMax.Y + 1f; i++)
        {
            if (i % 2 == 1)
                dl.AddRectFilled(new Vector2(x0 + 1f, ry), new Vector2(x1 - 1f, ry + rowH), Tint(Slate93, 95));
            float ty = ry + (rowH - 15.5f * s) * 0.5f - 0.5f * s;
            Text(dl, _body, Font.Label * s, new Vector2(x0 + 14f * s, ty), InkSoft, rows[i].Metric);
            Center(dl, _body, Font.Label * s, new Vector2((col1 + col2) * 0.5f, ty), Ink, rows[i].Lv1);
            Center(dl, _body, Font.Label * s, new Vector2((col2 + col3) * 0.5f, ty), InkCyan, rows[i].Lv5);
            Center(dl, _body, Font.Label * s, new Vector2((col3 + x1) * 0.5f, ty), InkGold, rows[i].Evo);
            ry += rowH;
        }
    }

    // ---- Tab 3: Passive Skills Compendium ----

    private void DrawHubPassivesTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, MetaProfile meta)
    {
        var passives = CodexCatalog.Passives;
        _passiveSelected = Math.Clamp(_passiveSelected, 0, passives.Length - 1);
        var entry = passives[_passiveSelected];
        _passiveStage = Math.Clamp(_passiveStage, 1, entry.MaxRank);

        float leftX = 64f * s;
        float listW = Math.Min(690f * s, size.X * 0.39f);

        DrawDiamond(dl, new Vector2(leftX + 6f * s, top + 12f * s), 4f * s, 4f * s, InkGold);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(leftX + 18f * s, top + 5f * s), Ink, $"PASSIVE SKILLS ({passives.Length})", 1.5f * s);
        AlignRight(dl, _small, Font.Caption * s, new Vector2(leftX + listW, top + 4f * s), Ink, "Up to 6 active per run");

        float listTop = top + 30f * s;
        float rowH = 62f * s;
        float rowStep = 68f * s;
        int visible = Math.Max(1, (int)((bot - listTop + 6f * s) / rowStep));
        _passiveVisible = visible;
        if (_passiveScrollFollow)
        {
            if (_passiveSelected < _passiveScroll) _passiveScroll = _passiveSelected;
            if (_passiveSelected >= _passiveScroll + visible) _passiveScroll = _passiveSelected - visible + 1;
        }
        _passiveScroll = Math.Clamp(_passiveScroll, 0, Math.Max(0, passives.Length - visible));

        for (int row = 0; row < visible && _passiveScroll + row < passives.Length; row++)
        {
            int i = _passiveScroll + row;
            var pDef = passives[i];
            bool sel = i == _passiveSelected;
            var p = new Vector2(leftX, listTop + row * rowStep);
            var q = p + new Vector2(listW, rowH);
            _hubListRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));

            if (sel) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q);

            float icSz = rowH - 12f * s;
            Icon(dl, pDef.Name, new Vector2(p.X + 10f * s, p.Y + 6f * s), icSz, AccentFor(pDef.Name));
            float tx = p.X + 20f * s + icSz;
            TextBold(dl, _body, Font.Value * s, new Vector2(tx, p.Y + 8f * s), sel ? White : Ink, pDef.Name, s * 0.7f);
            Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + rowH - 23f * s), sel ? Slate97 : InkSoft, pDef.PerRankHeadline);

            float rx = q.X - 14f * s;
            string maxTxt = $"Max Lv {pDef.MaxRank}";
            AlignRight(dl, _small, Font.Caption * s, new Vector2(rx, p.Y + 10f * s), sel ? White : InkCyan, maxTxt);
            if (pDef.EvolvesSpellId is not null)
            {
                var evolvedAll = Progression.GetSpellsEvolvedBy(pDef.Id);
                string evTxt = evolvedAll.Length > 1
                    ? $"Evolves {pDef.EvolvesSpellName} +{evolvedAll.Length - 1}"
                    : $"Evolves {pDef.EvolvesSpellName}";
                if (sel) AlignRight(dl, _small, Font.Caption * s, new Vector2(rx + 1f * s, p.Y + rowH - 22f * s), Tint(Blue27, 150), evTxt);
                AlignRight(dl, _small, Font.Caption * s, new Vector2(rx, p.Y + rowH - 23f * s), sel ? Cream98 : InkGold, evTxt);
            }
            else
                AlignRight(dl, _small, Font.Caption * s, new Vector2(rx, p.Y + rowH - 23f * s), sel ? Slate95b : InkSoft, "Economy & Utility");
        }
        _hubScrollTrackRect = DrawListScrollbar(dl, leftX + listW + 10f * s, listTop, listTop + visible * rowStep - (rowStep - rowH), s, passives.Length, visible, _passiveScroll, _hubScrollDragging);

        // ---- Right Detail Panel ----
        var dMin = new Vector2(leftX + listW + 36f * s, top);
        var dMax = new Vector2(size.X - 64f * s, bot);
        var snap = CodexCatalog.InspectPassive(entry, _passiveStage, meta);

        FrostPanel(dl, dMin, dMax, s, Frost.Normal);
        DrawOrnateFrame(dl, dMin, dMax, 0, Fade(InkFaint, 0.8f), s, 6f, 34f);
        float w = dMax.X - dMin.X;
        DrawDamask(dl, new Vector2(dMax.X - w * 0.22f, dMin.Y + (dMax.Y - dMin.Y) * 0.42f), w * 0.48f, (dMax.Y - dMin.Y) * 0.68f, Tint(Blue66, 26), 1.5f * s);

        var accent = AccentFor(entry.Name);
        var ic = new Vector2(dMin.X + 94f * s, dMin.Y + 92f * s);
        Glow(dl, ic, 84f * s, Fade(accent, 0.52f), 28);
        dl.AddCircle(ic, 62f * s, Fade(InkFaint, 0.5f), 44, 1.2f * s);
        Icon(dl, entry.Name, ic - new Vector2(52f * s), 104f * s, accent);

        float tx0 = dMin.X + 184f * s;
        TextBold(dl, _title, Font.Title36 * s, new Vector2(tx0, dMin.Y + 28f * s), Ink, entry.Name, s);

        float tagY = dMin.Y + 74f * s;
        float tagX = tx0;
        var (catL, catR, catRim) = entry.CategoryTag switch
        {
            "OFFENSE" => (Bronze62, Bronze32, GoldBright),
            "DEFENSE" => (Green54, Green41, Green),
            "SYNERGY" => (Violet54, Violet42, Violet84),
            _ => (Blue49, Blue37, CyanBright),
        };
        tagX += HexTag(dl, new Vector2(tagX, tagY), entry.CategoryTag, s, catL, catR, catRim, HudText) + 8f * s;
        if (entry.EvolvesSpellId is not null)
            HexTag(dl, new Vector2(tagX, tagY), "EVOLUTION CATALYST", s, Amber74, Amber60, GoldBright, HudText);

        // Inspected rank chrome numeral & diamond pips
        float ry = dMin.Y + 108f * s;
        Text(dl, _body, Font.Body * s, new Vector2(tx0, ry + 8f * s), InkSoft, "Inspecting Rank");
        float rxNum = tx0 + Measure(_body, Font.Body * s, "Inspecting Rank").X + 12f * s;
        string rkTxt = snap.Rank.ToString();
        ChromeText(dl, _num, Font.Title32 * s, new Vector2(rxNum, ry - 4f * s), rkTxt, 1f, Blue63, Blue41, Tint(White, 230), 1.2f * s);
        float rkW = MathF.Max(Measure(_num, Font.Title32 * s, rkTxt).X, ChromeNumberWidth(rkTxt, 32f * s * 1.3f));
        Text(dl, _body, Font.Body * s, new Vector2(rxNum + rkW + 10f * s, ry + 8f * s), InkSoft, $"/ {entry.MaxRank}");
        RankPips(dl, new Vector2(rxNum + rkW + 58f * s, ry + 18f * s), entry.MaxRank, snap.Rank, -1, 5f * s, s, InkCyan, Fade(InkFaint, 0.9f), Cyan, centered: false);

        float ex0 = dMin.X + 36f * s;
        float ex1 = dMax.X - 36f * s;
        float stageY = dMin.Y + 158f * s;
        var stageLabels = new string[entry.MaxRank];
        for (int k = 0; k < entry.MaxRank; k++)
            stageLabels[k] = k == entry.MaxRank - 1 ? $"Lv {k + 1} MAX" : $"Lv {k + 1}";
        DrawStageSelectorBar(dl, ex0, ex1, stageY, s, stageLabels, snap.Rank - 1, goldLast: true);

        float py = Paragraph(dl, _body, Font.Body * s, new Vector2(ex0, stageY + 46f * s), ex1 - ex0, Ink, entry.Description, 1.30f, 2);

        // Mechanics highlight box
        var noteMin = new Vector2(ex0, py + 8f * s);
        string note = _details ? entry.MechanicsDetails : entry.MechanicsNote;
        _detailsRect = DetailsChip(dl, dMin + new Vector2(w - 36f * s, 18f * s), s, _detailsHovered);
        float noteTextH = MathF.Max(22f * s, Wrap(_small, Font.Label * s, note, ex1 - ex0 - 32f * s).Count * 15f * s * 1.28f);
        var noteMax = new Vector2(ex1, noteMin.Y + noteTextH + 18f * s);
        dl.AddRectFilled(noteMin, noteMax, Tint(Slate94, 165), 3f * s);
        dl.AddRectFilled(noteMin, new Vector2(noteMin.X + 4f * s, noteMax.Y), InkCyan, 2f * s);
        Paragraph(dl, _small, Font.Label * s, noteMin + new Vector2(16f * s, 9f * s), ex1 - ex0 - 28f * s, Ink, note, 1.28f, 3);

        // Section 1: Scaling at Inspected Rank
        float y = SectionTab(dl, new Vector2(ex0 - 4f * s, noteMax.Y + 14f * s), $"Scaling at Lv {snap.Rank}", ex1, s,
            snap.HasMetaBonuses ? "Start with Shop bonuses  >  This rank" : "Start  >  This rank") + 2f * s;
        float lh = 37f * s;
        float pairCardH = 84f * s;
        float pairTop = dMax.Y - 24f * s - pairCardH;
        foreach (var line in snap.CurrentRows)
        {
            if (y + lh > pairTop - 16f * s) break;
            EffectRow(dl, ex0, ex1, y, lh, s, line, maxed: false);
            y += lh;
        }

        // Section 2: Maximum Rank Totals
        if (snap.Rank < entry.MaxRank && snap.MaxRows.Length > 0 && y + 54f * s + lh <= pairTop - 10f * s)
        {
            y = SectionTab(dl, new Vector2(ex0 - 4f * s, y + 12f * s), $"At Maximum Rank  (Lv {entry.MaxRank})", ex1, s,
                snap.HasMetaBonuses ? "Includes your Shop bonuses" : "Full in-run value") + 2f * s;
            foreach (var line in snap.MaxRows)
            {
                if (y + lh > pairTop - 10f * s) break;
                LeaderRow(dl, ex0, ex1, y, lh, line.Label, line.Next, InkSoft, InkGold, s, InkGold);
                y += lh;
            }
        }

        // Bottom Card: Evolution Pairing (clickable jump straight to evolved spell in Attacks tab!)
        var pMin = new Vector2(ex0, pairTop);
        var pMax = new Vector2(ex1, pairTop + pairCardH);
        bool isCatalyst = entry.EvolvesSpellId is not null;
        dl.AddRectFilled(pMin, pMax, isCatalyst ? Tint(Amber94b, 195) : Tint(Slate95, 175), 4f * s);
        dl.AddRect(pMin, pMax, Fade(isCatalyst ? InkGold : InkFaint, 0.65f), 4f * s, ImDrawFlags.None, 1.2f * s);

        if (isCatalyst)
        {
            var evolvedAll = Progression.GetSpellsEvolvedBy(entry.Id);
            float icS = pairCardH - 18f * s;
            Icon(dl, entry.EvolvedResultName!, new Vector2(pMin.X + 12f * s, pMin.Y + 9f * s), icS, AccentFor(entry.EvolvedResultName!));
            float ptx = pMin.X + 24f * s + icS;
            string pairHeadline = evolvedAll.Length > 1
                ? $"Evolution Pairings: {string.Join("  ·  ", evolvedAll.Select(id => $"{Progression.GetDisplayName(id)} > {Progression.GetEvolutionName(id)}"))}"
                : $"Evolution Pairing: {entry.EvolvesSpellName}  >  {entry.EvolvedResultName}";
            string pairBody = evolvedAll.Length > 1
                ? $"Owning Lv.1 of {entry.Name} unlocks both evolutions once each spell reaches Lv.5."
                : $"Owning at least Lv.1 of {entry.Name} unlocks {entry.EvolvedResultName} once {entry.EvolvesSpellName} hits Lv.5.";
            TextBold(dl, _body, Font.Body * s, new Vector2(ptx, pMin.Y + 14f * s), InkGold,
                FitText(_body, Font.Body * s, pairHeadline, pMax.X - ptx - 178f * s), s * 0.7f);
            Text(dl, _small, Font.Caption * s, new Vector2(ptx, pMin.Y + 46f * s), InkSoft,
                FitText(_small, Font.Caption * s, pairBody, pMax.X - ptx - 178f * s));

            DrawQuickPill(dl, new Vector2(pMax.X - 164f * s, pMin.Y + (pairCardH - 34f * s) * 0.5f), 150f * s, 34f * s, s,
                "Inspect Evolution", TownHubTab.Attacks, (int)entry.EvolvesSpellId!.Value, CodexCatalog.AttackInspectStageCount);
        }
        else
        {
            DrawDiamond(dl, new Vector2(pMin.X + 26f * s, pMin.Y + pairCardH * 0.5f), 10f * s, 10f * s, Fade(InkCyan, 0.25f), InkCyan, 1.5f * s);
            TextBold(dl, _body, Font.Body * s, new Vector2(pMin.X + 48f * s, pMin.Y + 16f * s), Ink, "Pure Utility & Progression Passive", s * 0.7f);
            Text(dl, _small, Font.Caption * s, new Vector2(pMin.X + 48f * s, pMin.Y + 46f * s), InkSoft,
                "Does not pair with an Evolution catalyst; dedicates a slot to faster leveling, gold banking, and treasure jackpots.");
        }
    }

    // ---- Tab 4: Sierokarte's Conditional Runes Compendium ----

    private RuneCodexEntry[] FilteredRunes()
    {
        var cats = CodexCatalog.RuneCategories;
        _runeCodexCategory = Math.Clamp(_runeCodexCategory, 0, cats.Length - 1);
        if (_runeCodexCategory == 0) return CodexCatalog.Runes;
        var want = cats[_runeCodexCategory];
        return CodexCatalog.Runes.Where(r => r.Def.Category == want).ToArray();
    }

    private void DrawHubRunesTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, HudState hud)
    {
        var cats = CodexCatalog.RuneCategories;
        var view = FilteredRunes();
        _runeCodexSelected = view.Length == 0 ? 0 : Math.Clamp(_runeCodexSelected, 0, view.Length - 1);
        _runeCodexStars = Math.Clamp(_runeCodexStars, 1, RuneCatalog.MaxStars);

        float leftX = 64f * s;
        float listW = Math.Min(700f * s, size.X * 0.40f);

        DrawHubFilters(dl, leftX, top, listW, s, cats, _runeCodexCategory, _hubRuneCatHovered, _hubRuneCatRects);
        float listTop = top + 42f * s;
        float rowH = 58f * s;
        float rowStep = 63f * s;
        int visible = Math.Max(1, (int)((bot - listTop + 5f * s) / rowStep));
        _runeCodexVisible = visible;
        if (_runeCodexScrollFollow)
        {
            if (_runeCodexSelected < _runeCodexScroll) _runeCodexScroll = _runeCodexSelected;
            if (_runeCodexSelected >= _runeCodexScroll + visible) _runeCodexScroll = _runeCodexSelected - visible + 1;
        }
        _runeCodexScroll = Math.Clamp(_runeCodexScroll, 0, Math.Max(0, view.Length - visible));

        for (int row = 0; row < visible && _runeCodexScroll + row < view.Length; row++)
        {
            int i = _runeCodexScroll + row;
            var rEntry = view[i];
            var def = rEntry.Def;
            bool sel = i == _runeCodexSelected;
            var p = new Vector2(leftX, listTop + row * rowStep);
            var q = p + new Vector2(listW, rowH);
            _hubListRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));

            if (sel) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q);

            int iconStar = _runeCodexStars;
            string sigil = RuneCatalog.SigilSpriteFor(def, iconStar);
            DrawRuneIcon(dl, new Vector2(p.X + 32f * s, p.Y + rowH * 0.5f), 42f * s, sigil, def.SkillSprite, def.Category, iconStar, s, 1f);

            float tx = p.X + 64f * s;
            TextBold(dl, _body, Font.Body * s, new Vector2(tx, p.Y + 7f * s), sel ? White : Ink, def.Name, s * 0.7f);
            Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + rowH - 21f * s), sel ? Slate97 : InkSoft, def.TriggerLabel);

            float rx = q.X - 14f * s;
            uint catCol = RuneCategoryInk(def.Category);
            string catUp = def.Category.ToUpperInvariant();
            AlignRight(dl, _small, Font.Caption * s, new Vector2(rx, p.Y + 10f * s), sel ? Cream98 : Lerp(catCol, Ink, 0.28f), catUp);
            string rangeTxt = def.RadiusMeters > 0.1f ? $"{def.RadiusMeters:0.#}m" : "Self";
            AlignRight(dl, _small, Font.Caption * s, new Vector2(rx, p.Y + rowH - 21f * s), sel ? White : InkCyan,
                $"{RuneCatalog.CooldownAt(def, _runeCodexStars):0.#}s CD  ·  {rangeTxt}");
        }
        _hubScrollTrackRect = DrawListScrollbar(dl, leftX + listW + 10f * s, listTop, listTop + visible * rowStep - (rowStep - rowH), s, view.Length, visible, _runeCodexScroll, _hubScrollDragging);

        // ---- Right Detail Panel ----
        if (view.Length == 0) return;
        var selectedEntry = view[_runeCodexSelected];
        var selectedDef = selectedEntry.Def;
        var snap = CodexCatalog.InspectRune(selectedEntry, _runeCodexStars);
        bool maxStar = snap.Stars >= RuneCatalog.MaxStars;

        var dMin = new Vector2(leftX + listW + 36f * s, top);
        var dMax = new Vector2(size.X - 64f * s, bot);
        FrostPanel(dl, dMin, dMax, s, maxStar ? Frost.Gold : Frost.Normal);
        DrawOrnateFrame(dl, dMin, dMax, 0, maxStar ? Fade(InkGold, 0.88f) : Fade(InkFaint, 0.8f), s, 6f, 34f);
        float w = dMax.X - dMin.X;
        DrawDamask(dl, new Vector2(dMax.X - w * 0.22f, dMin.Y + (dMax.Y - dMin.Y) * 0.42f), w * 0.48f, (dMax.Y - dMin.Y) * 0.68f,
            maxStar ? Tint(Amber68, 30) : Tint(Blue66, 26), 1.5f * s);

        var catTint = RuneCategoryColor(selectedDef.Category);
        var ic = new Vector2(dMin.X + 94f * s, dMin.Y + 92f * s);
        Glow(dl, ic, 84f * s, Fade(maxStar ? CyanBright : catTint, 0.55f), 28);
        dl.AddCircle(ic, 62f * s, Fade(maxStar ? InkGold : InkFaint, 0.55f), 44, 1.2f * s);
        DrawRuneIcon(dl, ic, 106f * s, snap.SigilSprite, selectedDef.SkillSprite, selectedDef.Category, snap.Stars, s, 1f);
        if (maxStar)
        {
            DrawSparkle(dl, ic + new Vector2(-46f * s, -44f * s), 10f * s, GoldBright, 0.6f);
            DrawSparkle(dl, ic + new Vector2(46f * s, 40f * s), 9f * s, CyanBright, 0.55f);
        }

        float tx0 = dMin.X + 184f * s;
        TextBold(dl, _title, Font.Title36 * s, new Vector2(tx0, dMin.Y + 26f * s), maxStar ? InkGold : Ink, selectedDef.Name, s);

        float tagY = dMin.Y + 72f * s;
        float tagX = tx0;
        var cDark = Lerp(catTint, Navy26, 0.45f);
        tagX += HexTag(dl, new Vector2(tagX, tagY), selectedDef.Category.ToUpperInvariant(), s, catTint, cDark, Tint(White, 220), HudText) + 8f * s;
        tagX += HexTag(dl, new Vector2(tagX, tagY), selectedDef.TriggerLabel.ToUpperInvariant(), s, Blue43, Blue32, CyanBright, HudText) + 8f * s;
        if (maxStar)
            HexTag(dl, new Vector2(tagX, tagY), "EX SIGIL · MAX", s, Amber74, Amber60, GoldBright, HudText);

        // Star quality readout + diamond stars
        float sy = dMin.Y + 110f * s;
        Text(dl, _body, Font.Body * s, new Vector2(tx0, sy + 6f * s), InkSoft, "Quality");
        float starX = tx0 + Measure(_body, Font.Body * s, "Quality").X + 14f * s;
        float starW = DrawRuneStars(dl, new Vector2(starX, sy + 16f * s), RuneCatalog.MaxStars, snap.Stars, snap.Stars - 1, 6.2f * s, s, onDark: false);
        TextBold(dl, _body, Font.Body * s, new Vector2(starX + starW + 10f * s, sy + 6f * s), maxStar ? InkGold : InkCyan,
            maxStar ? "Tier 5 (MAX)" : $"Tier {snap.Stars} / 5", s * 0.7f);

        // Interactive Star Quality Inspector Selector (1 .. 5)
        float ex0 = dMin.X + 36f * s;
        float ex1 = dMax.X - 36f * s;
        float stageY = dMin.Y + 158f * s;
        string[] starLabels = ["Star 1", "Star 2", "Star 3", "Star 4", "Star 5 MAX"];
        DrawStageSelectorBar(dl, ex0, ex1, stageY, s, starLabels, snap.Stars - 1, goldLast: true);

        // Live description at selected star tier + party-slot mechanics note
        float py = Paragraph(dl, _body, Font.Body * s, new Vector2(ex0, stageY + 46f * s), ex1 - ex0, Ink, snap.Description, 1.30f, 3);
        var rNoteMin = new Vector2(ex0, py + 6f * s);
        var rNoteMax = new Vector2(ex1, rNoteMin.Y + 38f * s);
        dl.AddRectFilled(rNoteMin, rNoteMax, maxStar ? Tint(Amber94b, 180) : Tint(Slate94, 165), 3f * s);
        dl.AddRectFilled(rNoteMin, new Vector2(rNoteMin.X + 4f * s, rNoteMax.Y), maxStar ? InkGold : InkCyan, 2f * s);
        Text(dl, _small, Font.Caption * s, rNoteMin + new Vector2(16f * s, 10f * s), Ink,
            $"Trigger: {selectedDef.TriggerLabel}  ·  Installed per party member (independent triggers & cooldowns; up to 6 Runes each).");

        // Section 1: Scaling at selected Star Quality
        string rightHeader = snap.Stars == 1 ? "Base 1-Star stats" : snap.Stars == 5 ? "1-Star  >  5-Star MAX" : $"1-Star  >  Star {snap.Stars}";
        float y = SectionTab(dl, new Vector2(ex0 - 4f * s, rNoteMax.Y + 12f * s), $"Rune Scaling  (Star {snap.Stars})", ex1, s, rightHeader) + 2f * s;
        float lh = 35f * s;
        float shopBoxTop = dMax.Y - 242f * s;
        foreach (var line in snap.ScalingRows)
        {
            if (y + lh > shopBoxTop - 10f * s) break;
            bool changed = snap.Stars > 1 && !string.Equals(line.Current, line.Next, StringComparison.Ordinal);
            if (changed)
                EffectRow(dl, ex0, ex1, y, lh, s, line, maxed: false);
            else
                LeaderRow(dl, ex0, ex1, y, lh, line.Label, line.Next, InkSoft, maxStar ? InkGold : InkCyan, s, maxStar ? InkGold : InkCyan);
            y += lh;
        }

        // Section 2: Sierokarte's Knickknack Shack - Rupie Cost Schedule & Visit Limits
        float sy2 = SectionTab(dl, new Vector2(ex0 - 4f * s, shopBoxTop), "Sierokarte's Knickknack Shack", ex1, s, "Paid in Rupies") + 4f * s;

        // 5-Star Rupie Cost Ladder (each box clickable to inspect that star tier!)
        float ladderGap = 8f * s;
        float boxW = (ex1 - ex0 - ladderGap * 4f) / 5f;
        float boxH = 54f * s;
        for (int star = 1; star <= RuneCatalog.MaxStars; star++)
        {
            var bMin = new Vector2(ex0 + (star - 1) * (boxW + ladderGap), sy2);
            var bMax = bMin + new Vector2(boxW, boxH);
            bool active = star == snap.Stars;
            bool isFive = star == RuneCatalog.MaxStars;

            if (active) SelectionBar(dl, bMin, bMax, s);
            else
            {
                dl.AddRectFilled(bMin, bMax, isFive ? Tint(Cream95b, 190) : Tint(Slate97, 185), 3f * s);
                dl.AddRect(bMin, bMax, Fade(isFive ? InkGold : InkFaint, 0.7f), 3f * s, ImDrawFlags.None, 1f * s);
            }

            float bcx = (bMin.X + bMax.X) * 0.5f;
            Center(dl, _small, Font.Caption * s, new Vector2(bcx, bMin.Y + 6f * s), active ? Cream99 : isFive ? InkGold : InkSoft, $"STAR {star}");
            string priceStr = FormatShortRupies(RuneCatalog.PriceForStar(star));
            Center(dl, _body, Font.Body * s, new Vector2(bcx, bMin.Y + 25f * s), active ? White : Ink, priceStr);

            // Register box as clickable stage button so clicking a price step inspects that star directly.
            _hubStageRects.Add((new Vector4(bMin.X, bMin.Y, bMax.X, bMax.Y), star));
        }

        float footY = sy2 + boxH + 8f * s;
        float footRowH = 29f * s;
        LeaderRow(dl, ex0, ex1, footY, footRowH, $"Cumulative to Star {snap.Stars}  (Full 5-Star: {selectedEntry.TotalCostToMax:N0})",
            $"{snap.CumulativePriceRupies:N0} Rupies", InkSoft, InkGold, s, Gold);

        string walletTxt = hud.HasNativeRupies
            ? $"{hud.NativeRupies:N0} Rupies"
            : "Read live in Folca / Seedhollow";
        uint walletCol = hud.HasNativeRupies
            ? (hud.NativeRupies >= snap.CumulativePriceRupies ? InkGreen : InkRed)
            : InkSoft;
        LeaderRow(dl, ex0, ex1, footY + footRowH, footRowH, "Your Rupie Wallet", walletTxt, InkSoft, walletCol, s, Gold);
        LeaderRow(dl, ex0, ex1, footY + footRowH * 2f, footRowH, "Visit Purchase Limit",
            "2 per visit, or 3 with 3-4 players", InkSoft, InkGold, s, Gold);
        LeaderRow(dl, ex0, ex1, footY + footRowH * 3f, footRowH, "Shop Visits",
            $"Chance every {F4Time(RunDirector.SierokarteIntervalTicks / RunDirector.TicksPerSecond)}  ·  {RunDirector.SierokarteDurationTicks / RunDirector.TicksPerSecond}s stay  ·  {RuneCatalog.MaxSlotsPerMember} Rune slots each", InkSoft, Ink, s, InkCyan);
    }

    // ---- Tab 5: Hero Skill Masteries Codex (29 Hero Kits · 3 Masteries · 3 Progressive Tiers · MSP) ----

    private HeroMasteryCodexEntry[] FilteredHeroMasteries()
    {
        var elements = CodexCatalog.HeroElements;
        _masteryCodexElement = Math.Clamp(_masteryCodexElement, 0, elements.Length - 1);
        if (_masteryCodexElement == 0)
            return CodexCatalog.HeroMasteries;
        var want = elements[_masteryCodexElement];
        return CodexCatalog.HeroMasteries
            .Where(h => string.Equals(h.Hero.Element, want, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private void DrawHubMasteriesTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, HudState hud)
    {
        float leftX = 64f * s;
        float listW = Math.Min(690f * s, size.X * 0.385f);

        DrawHubFilters(dl, leftX, top, listW, s, CodexCatalog.HeroElements, _masteryCodexElement, _hubRuneCatHovered, _hubRuneCatRects);
        float listTop = top + 42f * s;
        var view = FilteredHeroMasteries();
        if (view.Length == 0) return;

        _masteryCodexHeroIndex = Math.Clamp(_masteryCodexHeroIndex, 0, view.Length - 1);
        float rowH = 62f * s;
        float rowStep = 67f * s;
        int visible = Math.Max(1, (int)((bot - listTop + 5f * s) / rowStep));
        _masteryCodexVisible = visible;
        int maxScroll = Math.Max(0, view.Length - visible);
        if (_masteryCodexScrollFollow)
        {
            if (_masteryCodexHeroIndex < _masteryCodexScroll) _masteryCodexScroll = _masteryCodexHeroIndex;
            if (_masteryCodexHeroIndex >= _masteryCodexScroll + visible) _masteryCodexScroll = _masteryCodexHeroIndex - visible + 1;
        }
        _masteryCodexScroll = Math.Clamp(_masteryCodexScroll, 0, maxScroll);

        for (int i = 0; i < visible && _masteryCodexScroll + i < view.Length; i++)
        {
            int idx = _masteryCodexScroll + i;
            var entry = view[idx];
            var hero = entry.Hero;
            var p = new Vector2(leftX, listTop + i * rowStep);
            var q = p + new Vector2(listW, rowH);
            bool sel = idx == _masteryCodexHeroIndex;
            _hubListRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), idx));

            if (sel) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q);

            var ink = sel ? White : Ink;
            var soft = sel ? Slate97 : InkSoft;
            float portSz = rowH - 12f * s;
            var portCenter = new Vector2(p.X + 10f * s + portSz * 1.2f, p.Y + rowH * 0.5f);
            DrawHeroPortrait(dl, portCenter, portSz, hero.PortraitKey, hero.Element, s, aspectRatio: 2.4f);

            float tx = p.X + 22f * s + portSz * 2.4f;
            var elCol = ElementColor(hero.Element);
            var elDark = Lerp(elCol, Navy18, 0.45f);
            string elLbl = hero.Element.ToUpperInvariant();
            float elTagW = MeasureHexTag(elLbl, s);
            float rightPad = elTagW + 24f * s;
            float maxTextW = Math.Max(100f * s, (q.X - tx) - rightPad);

            TextBold(dl, _body, Font.Body * s, new Vector2(tx, p.Y + 7f * s), ink, FitText(_body, Font.Body * s, hero.RosterTitle, maxTextW), s * 0.65f);
            string kitSummary = $"{hero.Insight.Name}  ·  {hero.Essence.Name}  ·  {hero.Crux.Name}";
            Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + rowH - 25f * s), soft, FitText(_small, Font.Caption * s, kitSummary, maxTextW));

            HexTag(dl, new Vector2(q.X - 12f * s - elTagW, p.Y + rowH * 0.5f - 9f * s), elLbl, s, elCol, elDark, Tint(White, 215), HudText);
        }

        float trackBot = listTop + visible * rowStep - (rowStep - rowH);
        _hubScrollTrackRect = DrawListScrollbar(dl, leftX + listW + 10f * s, listTop, trackBot, s, view.Length, visible, _masteryCodexScroll, _hubScrollDragging);

        // ---- Right Detail Panel: Hero Banner + 3 Style Tabs + 3 Progressive Tier Cards + MSP Ladder ----
        var selectedHeroEntry = view[_masteryCodexHeroIndex];
        var selectedHero = selectedHeroEntry.Hero;
        _masteryCodexStyleIdx = Math.Clamp(_masteryCodexStyleIdx, 0, SkillMasteryCatalog.MaxSlotsPerMember - 1);
        _masteryCodexRank = Math.Clamp(_masteryCodexRank, 1, SkillMasteryCatalog.MaxRank);
        var activeStyle = (SkillMasteryStyle)_masteryCodexStyleIdx;
        var snap = CodexCatalog.InspectHeroMastery(selectedHero.Kit, activeStyle, _masteryCodexRank);
        var selectedDef = snap.Def;
        var styleTint = MasteryStyleColor(activeStyle);
        var heroElCol = ElementColor(selectedHero.Element);
        bool maxRk = snap.Rank >= SkillMasteryCatalog.MaxRank;

        var dMin = new Vector2(leftX + listW + 34f * s, top);
        var dMax = new Vector2(size.X - 64f * s, bot);
        float w = dMax.X - dMin.X;
        FrostPanel(dl, dMin, dMax, s, maxRk ? Frost.Gold : Frost.Normal);
        DrawOrnateFrame(dl, dMin, dMax, 0, maxRk ? Fade(InkGold, 0.85f) : Fade(Violet54, 0.78f), s, 6f, 34f);
        DrawDamask(dl, new Vector2(dMax.X - w * 0.22f, dMin.Y + (dMax.Y - dMin.Y) * 0.42f), w * 0.48f, (dMax.Y - dMin.Y) * 0.68f,
            maxRk ? Tint(Amber68, 26) : Tint(Violet61, 26), 1.5f * s);

        float ex0 = dMin.X + 30f * s;
        float ex1 = dMax.X - 30f * s;
        float innerW = ex1 - ex0;

        // 1. Hero Header Banner
        float portSzHero = 74f * s;
        var heroPortCenter = new Vector2(ex0 + portSzHero * 1.2f, dMin.Y + 20f * s + portSzHero * 0.5f);
        Glow(dl, heroPortCenter, portSzHero * 0.72f, Fade(heroElCol, 0.46f), 20);
        DrawHeroPortrait(dl, heroPortCenter, portSzHero, selectedHero.PortraitKey, selectedHero.Element, s, aspectRatio: 2.4f);

        float htx = ex0 + portSzHero * 2.4f + 18f * s;
        float hMaxW = ex1 - htx;
        string heroTitleFit = FitText(_title, Font.Title32 * s, selectedHero.RosterTitle, hMaxW);
        TextBold(dl, _title, Font.Title32 * s, new Vector2(htx, dMin.Y + 18f * s), Ink, heroTitleFit, s);

        float hTagY = dMin.Y + 56f * s;
        float hTagX = htx;
        hTagX += HexTag(dl, new Vector2(hTagX, hTagY), selectedHero.Element.ToUpperInvariant(), s, heroElCol, Lerp(heroElCol, Navy18, 0.46f), Tint(White, 220), HudText) + 7f * s;
        Text(dl, _body, Font.Label * s, new Vector2(hTagX, hTagY), InkSoft,
            FitText(_body, Font.Label * s, $"Skybound Art: {selectedHero.SkyboundArt}", ex1 - hTagX));

        // 2. Horizontal 3-Style Selector Pills ([Insight: <Name>], [Essence: <Name>], [Crux: <Name>])
        float styleBarY = dMin.Y + 106f * s;
        float styleBarH = 42f * s;
        float styleMidY = styleBarY + styleBarH * 0.5f;
        float sx = ex0;
        sx += Keycap(dl, new Vector2(sx, styleMidY), "<", s) + 3f * s;
        sx += PadGlyph(dl, new Vector2(sx, styleMidY), "LB", s) + 8f * s;
        float rightCtrlW = MeasurePadGlyph("RB", s) + 3f * s + MeasureKeycap(">", s) + 8f * s;
        float pillsAvailW = Math.Max(180f * s, (ex1 - rightCtrlW) - sx);
        float pillGap = 8f * s;
        float pillW = (pillsAvailW - pillGap * 2f) / 3f;

        for (int stIdx = 0; stIdx < 3; stIdx++)
        {
            var st = (SkillMasteryStyle)stIdx;
            var def = selectedHero.GetStyle(st);
            var pMin = new Vector2(sx + stIdx * (pillW + pillGap), styleBarY);
            var pMax = pMin + new Vector2(pillW, styleBarH);
            bool active = stIdx == _masteryCodexStyleIdx;
            bool hovered = stIdx == _hubMasteryStyleHovered && !active;
            var stCol = MasteryStyleColor(st);

            if (active)
            {
                QuadGradient(dl, pMin, new Vector2(pMax.X, pMin.Y), pMax, new Vector2(pMin.X, pMax.Y),
                    Tint(Violet27, 246), Lerp(stCol, Blue22, 0.55f),
                    Tint(Navy18, 248), Tint(Blue22, 248));
                dl.AddRect(pMin, pMax, GoldBright, 3f * s, ImDrawFlags.None, 1.5f * s);
            }
            else
            {
                dl.AddRectFilled(pMin, pMax, hovered ? Tint(Violet89b, 225) : Tint(Slate97, 185), 3f * s);
                dl.AddRect(pMin, pMax, hovered ? stCol : Fade(InkFaint, 0.65f), 3f * s, ImDrawFlags.None, 1.1f * s);
            }
            dl.AddRectFilled(pMin, new Vector2(pMin.X + 4f * s, pMax.Y), stCol, 2f * s);

            string stLbl = SkillMasteryCatalog.StyleLabel(st).ToUpperInvariant();
            TextSpaced(dl, _small, Font.Caption * s, new Vector2(pMin.X + 12f * s, pMin.Y + 3f * s), active ? GoldBright : InkSoft, stLbl, 1.1f * s);
            TextBold(dl, _body, Font.Label * s, new Vector2(pMin.X + 12f * s, pMin.Y + 18f * s), active ? HudText : Ink,
                FitText(_body, Font.Label * s, def.Name, pillW - 20f * s), s * 0.45f);
            _hubMasteryStyleRects.Add((new Vector4(pMin.X, pMin.Y, pMax.X, pMax.Y), stIdx));
        }

        float rCtrlX = ex1 - rightCtrlW + 8f * s;
        rCtrlX += PadGlyph(dl, new Vector2(rCtrlX, styleMidY), "RB", s) + 3f * s;
        Keycap(dl, new Vector2(rCtrlX, styleMidY), ">", s);

        // 3. Selected Mastery Title + Trigger Banner
        float mHdrY = styleBarY + styleBarH + 12f * s;
        float mIconSz = 50f * s;
        DrawMasteryIcon(dl, new Vector2(ex0 + mIconSz * 0.5f, mHdrY + mIconSz * 0.5f), mIconSz, snap.SigilSprite, selectedDef.SkillSprite, activeStyle, snap.Rank, s, 1f);
        float mtx = ex0 + mIconSz + 14f * s;
        TextBold(dl, _body, Font.Lead * s, new Vector2(mtx, mHdrY + 2f * s), maxRk ? InkGold : Ink, FitText(_body, Font.Lead * s, selectedDef.Name, ex1 - mtx - 180f * s), s * 0.7f);
        Text(dl, _small, Font.Caption * s, new Vector2(mtx, mHdrY + 29f * s), InkSoft, FitText(_small, Font.Caption * s, selectedDef.ShortRule, ex1 - mtx));
        float trigW = MeasureHexTag(selectedDef.TriggerLabel.ToUpperInvariant(), s);
        HexTag(dl, new Vector2(ex1 - trigW, mHdrY + 3f * s), selectedDef.TriggerLabel.ToUpperInvariant(), s, Blue43, Blue32, CyanBright, HudText);

        // 4. All 3 Progressive Tier Cards (Tier I / Tier II / Tier III) simultaneously visible
        float shopBoxTop = dMax.Y - 204f * s;
        float cardsTop = mHdrY + mIconSz + 10f * s;
        var tiers = snap.Tiers ?? [];
        int tierCount = Math.Max(1, tiers.Length);
        float cardGap = 8f * s;
        float availCardsH = Math.Max(160f * s, shopBoxTop - 10f * s - cardsTop);
        float tierCardH = (availCardsH - cardGap * (tierCount - 1)) / tierCount;

        for (int i = 0; i < tiers.Length; i++)
        {
            var t = tiers[i];
            var cMin = new Vector2(ex0, cardsTop + i * (tierCardH + cardGap));
            var cMax = new Vector2(ex1, cMin.Y + tierCardH);
            int state = t.Tier == snap.Rank ? 2 : 0;
            bool hovered = _hubStageHovered == t.Tier && state != 2;
            DrawMasteryTierCard(dl, cMin, cMax, s, t, state, freeSandbox: false, styleTint, hovered, preview: true);
            _hubStageRects.Add((new Vector4(cMin.X, cMin.Y, cMax.X, cMax.Y), t.Tier));
        }

        // 5. Historiath MSP Ladder (2,250 / 5,250 / 10,500 MSP) + Live MSP Wallet + Per-Visit Limits
        float sy2 = SectionTab(dl, new Vector2(ex0 - 4f * s, shopBoxTop), "Historiath's Skill Mastery Atelier (MSP)", ex1, s,
            $"{SkillMasteryCatalog.TotalCostPerMasteryMsp:N0}/Mastery  ·  {SkillMasteryCatalog.TotalCostPerHeroMsp:N0}/Hero") + 4f * s;

        float ladderGap = 10f * s;
        float boxW = (innerW - ladderGap * 2f) / 3f;
        float boxH = 50f * s;
        for (int rk = 1; rk <= SkillMasteryCatalog.MaxRank; rk++)
        {
            var bMin = new Vector2(ex0 + (rk - 1) * (boxW + ladderGap), sy2);
            var bMax = bMin + new Vector2(boxW, boxH);
            bool active = rk == snap.Rank;
            bool isThree = rk == SkillMasteryCatalog.MaxRank;

            if (active) SelectionBar(dl, bMin, bMax, s);
            else
            {
                dl.AddRectFilled(bMin, bMax, isThree ? Tint(Cream95b, 190) : Tint(Violet96, 185), 3f * s);
                dl.AddRect(bMin, bMax, Fade(isThree ? InkGold : InkFaint, 0.7f), 3f * s, ImDrawFlags.None, 1f * s);
            }

            float bcx = (bMin.X + bMax.X) * 0.5f;
            Center(dl, _small, Font.Caption * s, new Vector2(bcx, bMin.Y + 5f * s), active ? Cream99 : isThree ? InkGold : InkSoft, $"TIER {RomanTier(rk)}");
            string priceStr = $"{SkillMasteryCatalog.PriceForRank(rk):N0} MSP";
            Center(dl, _body, Font.Label * s, new Vector2(bcx, bMin.Y + 23f * s), active ? White : Ink, priceStr);
            _hubStageRects.Add((new Vector4(bMin.X, bMin.Y, bMax.X, bMax.Y), rk));
        }

        float footY = sy2 + boxH + 6f * s;
        float footRowH = 30f * s;
        LeaderRow(dl, ex0, ex1, footY, footRowH,
            $"Total through Tier {RomanTier(snap.Rank)}",
            $"{snap.CumulativePriceMsp:N0} MSP", InkSoft, Violet54, s, Violet63);

        string walletTxt = hud.HasNativeMsp
            ? $"{hud.NativeMsp:N0} MSP"
            : "Read live in Folca / Seedhollow";
        uint walletCol = hud.HasNativeMsp
            ? (hud.NativeMsp >= snap.CumulativePriceMsp ? InkGreen : InkRed)
            : InkSoft;
        LeaderRow(dl, ex0, ex1, footY + footRowH, footRowH, "Your MSP Wallet", walletTxt, InkSoft, walletCol, s, Violet63);
        LeaderRow(dl, ex0, ex1, footY + footRowH * 2f, footRowH, "Merchant Visits",
            $"From {F4Time(RunDirector.HistoriathFirstTick / RunDirector.TicksPerSecond)}, every {F4Time(RunDirector.HistoriathIntervalTicks / RunDirector.TicksPerSecond)}  ·  {RunDirector.HistoriathDurationTicks / RunDirector.TicksPerSecond}s stay  ·  2-3 purchases", InkSoft, InkGold, s, Gold);
    }

    // ---- Shared Hub Subcomponents ----

    // Consistent sub-navigation for shop categories, rune types and hero elements.
    // Reserve equal padding, not equal widths, so the longest label keeps its room.
    private int _rolanCategory, _rolanCodexSelected, _rolanCodexScroll, _rolanCodexVisible;
    private bool _rolanCodexFollow = true;

    private int RolanCodexCount => _rolanCategory switch
    {
        1 => RolanCatalog.Substats.Length,
        2 => RolanCatalog.SpellMods.Length,
        _ => RolanCatalog.ExKeystones.Length
    };

    private void ResetRolanCodex(int category)
    {
        _rolanCategory = category;
        _rolanCodexSelected = _rolanCodexScroll = 0;
        _rolanCodexFollow = true;
        _hubScrollDragging = false;
    }

    private void PollRolanCodexInput(Controls pressed, Vector2 mouse, bool moved, bool clicked, bool down, int wheel)
    {
        int hover = -1;
        foreach (var (rect, index) in _hubRuneCatRects)
            if (Inside(rect, mouse)) { hover = index; break; }
        if (hover >= 0 && hover != _rolanCategory && hover != _hubRuneCatHovered) PlayHoverSfx();
        _hubRuneCatHovered = hover;
        int category = clicked && hover >= 0 ? hover : pressed.HasFlag(Controls.Left) ? (_rolanCategory + 2) % 3 :
            (pressed & (Controls.Right | Controls.Reroll)) != 0 ? (_rolanCategory + 1) % 3 : _rolanCategory;
        if (category != _rolanCategory)
        {
            ResetRolanCodex(category);
            PlaySfx(SfxTab);
            _lastMouse = mouse;
            return;
        }
        int count = RolanCodexCount;
        int delta = pressed.HasFlag(Controls.Up) ? -1 : pressed.HasFlag(Controls.Down) ? 1 : 0;
        if (delta != 0)
        {
            _rolanCodexSelected = (_rolanCodexSelected + delta + count) % count;
            _rolanCodexFollow = true;
            PlayHoverSfx();
        }
        ApplyListScroll(count, _rolanCodexVisible, wheel, mouse, clicked, down, _hubScrollTrackRect,
            ref _rolanCodexScroll, ref _rolanCodexFollow, ref _hubScrollDragging);
        int stage = 0;
        HandleStageAndListMouse(mouse, moved, clicked, count, ref _rolanCodexSelected, ref stage, 0);
    }

    private void DrawHubRolanTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot)
    {
        float left = 64 * s;
        float listW = 696 * s;
        var labels = new[] { $"EX Keystones ({RolanCatalog.ExKeystones.Length})",
            $"Passive Substats ({RolanCatalog.Substats.Length})", $"Spell Augments ({RolanCatalog.SpellMods.Length})" };
        DrawHubFilters(dl, left, top, listW, s, labels, _rolanCategory, _hubRuneCatHovered, _hubRuneCatRects);
        float start = top + 45 * s;
        int count = RolanCodexCount;
        int visible = _rolanCodexVisible = Math.Clamp((int)((bot - start) / (86 * s)), 1, 9);
        float step = (bot - start + 5 * s) / visible;
        _rolanCodexSelected = Math.Clamp(_rolanCodexSelected, 0, count - 1);
        if (_rolanCodexFollow)
            _rolanCodexScroll = Math.Clamp(_rolanCodexScroll, _rolanCodexSelected - visible + 1, _rolanCodexSelected);
        _rolanCodexScroll = Math.Clamp(_rolanCodexScroll, 0, Math.Max(0, count - visible));
        for (int row = 0; row < visible && row + _rolanCodexScroll < count; row++)
        {
            int i = row + _rolanCodexScroll;
            var a = new Vector2(left, start + row * step);
            var b = a + new Vector2(listW, step - 5 * s);
            _hubListRects.Add((new(a.X, a.Y, b.X, b.Y), i));
            bool sel = i == _rolanCodexSelected;
            if (sel) SelectionBar(dl, a, b, s);
            else FrostRow(dl, a, b);
            var c = new Vector2(a.X + 46 * s, (a.Y + b.Y) / 2);
            string title, sub, tag;
            if (_rolanCategory == 0)
            {
                var key = RolanCatalog.ExKeystones[i];
                title = key.PassiveName;
                sub = key.KeystoneName;
                tag = $"Lv. {Progression.MaxRank(key.PassiveId)}  >  EX";
                Icon(dl, title, c - new Vector2(30 * s), 60 * s, AccentFor(title));
            }
            else
            {
                DrawDiamond(dl, c, 23 * s, 24 * s, sel ? Sapphire : Fade(Sapphire, 0.9f), Gold, 1.5f * s);
                Center(dl, _num, Font.Value * s, c - new Vector2(0, 10 * s), Ivory, $"{i + 1:00}");
                if (_rolanCategory == 1)
                {
                    var aDef = RolanCatalog.Substats[i];
                    title = aDef.Name;
                    sub = $"{RolanCatalog.FormatSubstatValue(aDef.Kind, aDef.TierValues[0])}  to  {RolanCatalog.FormatSubstatValue(aDef.Kind, aDef.TierValues[^1])}";
                    tag = "C  -  S++";
                }
                else
                {
                    var mod = RolanCatalog.SpellMods[i];
                    title = mod.Name;
                    sub = mod.TriggerLabel;
                    tag = mod.MaxStacks > 1 ? $"Up to {mod.MaxStacks} stacks" : "Single effect";
                }
            }
            TextBold(dl, _body, Font.Head24 * s, new(c.X + 46 * s, c.Y - 28 * s), sel ? HudText : Ink, title, s * 0.6f);
            Text(dl, _body, Font.Body * s, new(c.X + 47 * s, c.Y + 6 * s), sel ? CyanBright : InkSoft, sub);
            AlignRight(dl, _body, Font.Body * s, new(b.X - 24 * s, c.Y - 10 * s), sel ? Ivory : InkCyan, tag);
        }
        _hubScrollTrackRect = DrawListScrollbar(dl, left + listW + 10 * s, start, bot, s, count, visible, _rolanCodexScroll, _hubScrollDragging);

        var p = new Vector2(left + listW + 36 * s, top);
        var q = new Vector2(size.X - left, bot);
        FrostPanel(dl, p, q, s, Frost.Normal);
        DrawDamask(dl, new(q.X - 210 * s, top + 285 * s), 430 * s, 470 * s, Fade(InkSoft, 0.09f), 1.4f * s);
        float x0 = p.X + 42 * s, x1 = q.X - 42 * s;
        float w = x1 - x0;
        float Y(float y) => top + y * s;
        var icon = new Vector2(x0 + 66 * s, Y(101));
        int idx = _rolanCodexSelected;
        DrawRolanPortrait(dl, new(x1 - 68 * s, Y(100)), 60 * s, s);
        if (_rolanCategory == 0)
        {
            var key = RolanCatalog.ExKeystones[idx];
            Glow(dl, icon, 82 * s, Fade(AccentFor(key.PassiveName), 0.35f));
            Icon(dl, key.PassiveName, icon - new Vector2(59 * s), 118 * s, AccentFor(key.PassiveName));
            TextBold(dl, _title, Font.Title40 * s, new(x0 + 155 * s, Y(53)), Ink, key.PassiveName + " EX", s);
            Text(dl, _body, Font.Lead * s, new(x0 + 156 * s, Y(108)), InkSoft,
                $"Requires Lv. {Progression.MaxRank(key.PassiveId)}   ·   {VoucherPrice(RolanCatalog.ExCostVouchers)}");
            SectionTab(dl, new(x0, Y(195)), "EX Stat Bonus", x1, s);
            TextBold(dl, _body, Font.Head26 * s, new(x0 + 12 * s, Y(247)), InkCyan, key.ExStatStep, 0.6f * s);
            DrawKeystoneCard(dl, new(x0, Y(315)), new(x1, Y(539)), s, key.KeystoneName, _details ? key.Details : key.Description);
            _detailsRect = DetailsChip(dl, new(x1 - 146 * s, Y(146)), s, _detailsHovered);
            SectionTab(dl, new(x0, Y(588)), "Rolan's Astral Forge", x1, s, "Second half of the run");
            Paragraph(dl, _body, Font.Lead * s, new(x0 + 10 * s, Y(646)), w - 20 * s, Ink,
                $"Rolan can raise {DifficultyCatalog.All[0].RolanMaxExPerVisit} passive at max level to EX on each visit, or {DifficultyCatalog.All[1].RolanMaxExPerVisit} above Standard difficulty. If none are ready on his first visit, he gives one free passive rank.");
            Text(dl, _body, Font.Value * s, new(x0 + 10 * s, Y(766)), InkGold, "Upgrades last for this run. They cost Transmarvel Vouchers from your own inventory.");
            return;
        }

        var affix = _rolanCategory == 1 ? RolanCatalog.Substats[idx] : null;
        var aug = _rolanCategory == 2 ? RolanCatalog.SpellMods[idx] : null;
        TextSpaced(dl, _small, Font.Label * s, new(x0, Y(35)), InkGold, affix != null ? "PASSIVE SUBSTAT" : "SPELL AUGMENT", 2.5f * s);
        TextBold(dl, _title, Font.Title40 * s, new(x0, Y(68)), Ink, affix?.Name ?? aug!.Name, s);
        Text(dl, _body, Font.Value * s, new(x0, Y(128)), InkSoft, affix is not null
            ? "Each roll replaces up to three unlocked slots." : $"{aug!.TriggerLabel}   ·   {VoucherPrice(RolanCatalog.SpellModCostVouchers)} per roll");
        SectionTab(dl, new(x0, Y(191)), "Grade", x1, s, "Base chance");
        for (int j = 0; j < RolanCatalog.TierLabels.Length; j++)
        {
            var tier = (RolanTier)j;
            var a = new Vector2(x0, Y(232 + j * 65));
            FrostRow(dl, a, new(x1, a.Y + 60 * s));
            GradeBadge(dl, a + new Vector2(51, 30) * s, tier, s);
            string effect = affix != null ? RolanCatalog.FormatSubstatValue(affix.Kind, affix.TierValues[j]) :
                $"{RolanCatalog.ShownValue(aug!, aug!.TierValues[j], 1f):0.#}%";
            Text(dl, _body, Font.Value * s, a + new Vector2(108, 18) * s, Ink, effect);
            AlignRight(dl, _body, Font.Value * s, new(x1 - 19 * s, a.Y + 18 * s), InkCyan, $"{RolanCatalog.TierWeights[j]}%");
        }
        // Same focused-card chrome and trigger vocabulary as the in-run smithy.
        ForgeCardChrome(dl, new(x0, Y(638)), new(x1, Y(755)), s, false);
        float triggerW = HexTag(dl, new(x0 + 22 * s, Y(652)), affix is null ? aug!.TriggerLabel.ToUpperInvariant() : "SLOT LOCKS",
            s, InkCyan, Sapphire, CyanBright, Ivory);
        Text(dl, _body, Font.Body * s, new(x0 + 35 * s + triggerW, Y(652)), InkSoft,
            $"Opens at 10:00 remaining   ·   {RolanCatalog.MaxRollsPerVisit} rolls per visit");
        Paragraph(dl, _body, Font.Value * s, new(x0 + 23 * s, Y(691)), w - 46 * s, Ink, affix is not null
            ? $"Lock up to two effects. A roll costs {VoucherPriceLower(RolanCatalog.SubstatRollCost(0))} with no locks, {VoucherPriceLower(RolanCatalog.SubstatRollCost(1))} with one lock and {VoucherPriceLower(RolanCatalog.SubstatRollCost(2))} with two."
            : !_details ? RolanCatalog.EffectRange(aug!) : aug!.ScalesWithCast
                ? aug.Details + " Slow spells make this stronger, fast spells weaker." : aug.Details, 1.20f, 2);
        if (affix is null) _detailsRect = DetailsChip(dl, new(x1 - 146 * s, Y(146)), s, _detailsHovered);
        Text(dl, _body, Font.Value * s, new(x0 + 10 * s, Y(777)), InkGold, "With Fortune EX, grade C never appears and the higher grades share its chance.");
    }

    private void DrawHubFilters(ImDrawListPtr dl, float x, float top, float width, float s,
        string[] labels, int selected, int hovered, List<(Vector4 Rect, int Index)> hits)
    {
        if (labels.Length == 0) return;
        float fs = (labels.Length > 6 ? Font.Label : Font.Body) * s;
        float gap = 3f * s;
        float remaining = width - gap * (labels.Length - 1);
        foreach (var label in labels) remaining -= Measure(_body, fs, label).X;
        float pad = remaining / labels.Length;
        for (int i = 0; i < labels.Length; i++)
        {
            bool active = i == selected;
            float w = Measure(_body, fs, labels[i]).X + pad;
            var p = new Vector2(x, top);
            var q = new Vector2(x + w, top + 30f * s);
            dl.AddQuadFilled(p + new Vector2(8f * s, 0), new Vector2(q.X, p.Y),
                q - new Vector2(8f * s, 0), new Vector2(p.X, q.Y),
                active ? Tint(Blue32, 248) : hovered == i ? Tint(Slate92, 245) : Tint(Gray98, 214));
            var middle = (p + q) * 0.5f;
            Center(dl, _body, fs, middle - new Vector2(0, fs * 0.54f), active ? GoldBright : Ink, labels[i]);
            if (active) DrawDiamond(dl, new Vector2(middle.X, q.Y + 5f * s), 3.5f * s, 3.5f * s, InkCyan);
            hits.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));
            x += w + gap;
        }
    }

    private void DrawStageSelectorBar(ImDrawListPtr dl, float x0, float x1, float y, float s, string[] labels, int activeIndex, bool goldLast)
    {
        float h = 32f * s;
        float midY = y + h * 0.5f;
        float lx = x0;
        lx += Keycap(dl, new Vector2(lx, midY), "<", s) + 4f * s;
        lx += PadGlyph(dl, new Vector2(lx, midY), "LB", s) + 10f * s;

        float rightControlsW = MeasurePadGlyph("RB", s) + 4f * s + MeasureKeycap(">", s) + 10f * s;
        float availW = Math.Max(120f * s, (x1 - rightControlsW) - lx);
        float gap = 6f * s;
        float pillW = (availW - gap * (labels.Length - 1)) / labels.Length;

        for (int i = 0; i < labels.Length; i++)
        {
            var pMin = new Vector2(lx + i * (pillW + gap), y);
            var pMax = pMin + new Vector2(pillW, h);
            int stageVal = i + 1;
            bool active = i == activeIndex;
            bool hovered = _hubStageHovered == stageVal && !active;
            bool isGold = goldLast && i == labels.Length - 1;

            if (active)
            {
                SelectionBar(dl, pMin, pMax, s);
                if (isGold)
                    dl.AddLine(new Vector2(pMin.X + 6f * s, pMax.Y - 3f * s), pMax - new Vector2(6f * s, 3f * s), GoldBright, 3f * s);
            }
            else
            {
                FrostRow(dl, pMin, pMax, hovered ? 1 : 0.85f);
                if (isGold || hovered)
                    dl.AddRect(pMin, pMax, hovered ? InkCyan : Fade(InkGold, 0.7f), 1f * s, ImDrawFlags.None, 1.2f * s);
            }

            float fsz = Font.Body * s;
            uint txtCol = active ? White : isGold ? InkGold : hovered ? Ink : InkSoft;
            var fit = FitText(_body, fsz, labels[i], pillW - 8f * s);
            Center(dl, _body, fsz, new Vector2((pMin.X + pMax.X) * 0.5f, pMin.Y + (h - fsz) * 0.5f - 1f * s), txtCol, fit);
            _hubStageRects.Add((new Vector4(pMin.X, pMin.Y, pMax.X, pMax.Y), stageVal));
        }

        float rx = x1 - rightControlsW + 10f * s;
        rx += PadGlyph(dl, new Vector2(rx, midY), "RB", s) + 4f * s;
        Keycap(dl, new Vector2(rx, midY), ">", s);
    }

    private int RegisterQuickJump(Vector4 rect, TownHubTab tab, int index = -1, int stage = -1)
    {
        int id = _hubQuickJumps.Count;
        _hubQuickJumps.Add(new HubQuickJump(rect, tab, index, stage));
        return id;
    }

    private void DrawQuickPill(ImDrawListPtr dl, Vector2 min, float w, float h, float s, string label, TownHubTab targetTab, int targetIndex = -1, int targetStage = -1)
    {
        var max = min + new Vector2(w, h);
        int idx = RegisterQuickJump(new Vector4(min.X, min.Y, max.X, max.Y), targetTab, targetIndex, targetStage);
        PlateButton(dl, min, max, s, label, Font.Caption * s, PlateTone.Action, new(Hovered: idx == _hubQuickHovered));
    }

    private static Vector4 DrawListScrollbar(ImDrawListPtr dl, float sx, float trackTop, float trackBot, float s, int total, int visible, int scroll, bool active = false)
    {
        if (total <= visible || trackBot <= trackTop) return default;
        float barW = (active ? 6f : 4f) * s;
        float bx = sx - (active ? 1f * s : 0f);
        dl.AddRectFilled(new Vector2(bx, trackTop), new Vector2(bx + barW, trackBot), Tint(Blue66, (byte)(active ? 135 : 90)), 2.5f * s);
        var span = trackBot - trackTop;
        var thumbH = Math.Max(28f * s, span * visible / total);
        var thumbY = trackTop + (span - thumbH) * (scroll / (float)Math.Max(1, total - visible));
        dl.AddRectFilled(new Vector2(bx, thumbY), new Vector2(bx + barW, thumbY + thumbH), active ? CyanBright : InkCyan, 2.5f * s);
        return new Vector4(sx - 10f * s, trackTop, sx + 14f * s, trackBot);
    }

    // ---- Tab 9: Stage Music Playlist ----

    private void DrawHubMusicTab(ImDrawListPtr dl, Vector2 size, float s, float top, float bot, StageMusicState? music)
    {
        var tracks = StageMusicCatalog.All;
        var selectedIds = music?.SelectedIds ?? [StageMusicCatalog.DefaultId];
        var selectedSet = new HashSet<string>(selectedIds, StringComparer.OrdinalIgnoreCase);
        string? previewingId = music?.PreviewingId;

        _musicSelected = Math.Clamp(_musicSelected, 0, tracks.Length - 1);
        float leftX = 64f * s;
        float listW = Math.Min(760f * s, size.X * 0.43f);

        DrawDiamond(dl, new Vector2(leftX + 6f * s, top + 12f * s), 4f * s, 4f * s, InkGold);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(leftX + 18f * s, top + 5f * s), Ink,
            $"STAGE MUSIC POOL ({selectedSet.Count} / {tracks.Length} ACTIVE)", 1.5f * s);
        AlignRight(dl, _small, Font.Caption * s, new Vector2(leftX + listW, top + 4f * s), Ink,
            selectedSet.Count <= 1 ? "Single-track loop" : "Full-length shuffle");

        float listTop = top + 30f * s;
        float rowH = 60f * s;
        float rowStep = 66f * s;
        int visible = Math.Max(1, (int)((bot - listTop + 6f * s) / rowStep));
        _musicVisible = visible;
        if (_musicFollow)
        {
            if (_musicSelected < _musicScroll) _musicScroll = _musicSelected;
            if (_musicSelected >= _musicScroll + visible) _musicScroll = _musicSelected - visible + 1;
        }
        _musicScroll = Math.Clamp(_musicScroll, 0, Math.Max(0, tracks.Length - visible));

        for (int row = 0; row < visible && _musicScroll + row < tracks.Length; row++)
        {
            int i = _musicScroll + row;
            var track = tracks[i];
            bool sel = i == _musicSelected;
            bool active = selectedSet.Contains(track.Id);
            bool preview = string.Equals(previewingId, track.Id, StringComparison.OrdinalIgnoreCase);
            var p = new Vector2(leftX, listTop + row * rowStep);
            var q = p + new Vector2(listW, rowH);
            _hubListRects.Add((new Vector4(p.X, p.Y, q.X, q.Y), i));

            if (sel) SelectionBar(dl, p, q, s);
            else FrostRow(dl, p, q);
            if (active)
                dl.AddRectFilled(p + new Vector2(2 * s, 5 * s), new Vector2(p.X + 5.5f * s, q.Y - 5 * s),
                    sel ? GoldBright : InkGold, 2 * s);

            // Checkbox badge
            var cbMin = p + new Vector2(18f * s, (rowH - 22f * s) * 0.5f);
            var cbMax = cbMin + new Vector2(22f * s, 22f * s);
            dl.AddRectFilled(cbMin, cbMax, active ? (sel ? GoldBright : Blue49) : Tint(Slate97, 210), 3f * s);
            dl.AddRect(cbMin, cbMax, active ? (sel ? Ivory : GoldBright) : Fade(InkSoft, 0.7f), 3f * s, ImDrawFlags.None, 1.4f * s);
            if (active)
            {
                var c1 = cbMin + new Vector2(5f, 11.5f) * s;
                var c2 = cbMin + new Vector2(9.5f, 16f) * s;
                var c3 = cbMin + new Vector2(17f, 6.5f) * s;
                uint tickCol = sel ? Ink : Ivory;
                dl.AddLine(c1, c2, tickCol, 2.4f * s);
                dl.AddLine(c2, c3, tickCol, 2.4f * s);
            }

            float tx = cbMax.X + 14f * s;
            float durW = 68f * s + (preview ? 88f * s : 0f);
            string title = FitText(_body, Font.Body * s, track.Title, Math.Max(80f * s, listW - (tx - p.X) - durW - 22f * s));
            string sub = FitText(_small, Font.Caption * s, track.Subtitle, Math.Max(80f * s, listW - (tx - p.X) - durW - 22f * s));
            TextBold(dl, _body, Font.Body * s, new Vector2(tx, p.Y + 8f * s), sel ? White : Ink, title, s * 0.7f);
            Text(dl, _small, Font.Caption * s, new Vector2(tx, p.Y + rowH - 22f * s), sel ? Slate95b : InkSoft, sub);

            float rx = q.X - 16f * s;
            string durTxt = StageMusicCatalog.FormatDuration(track.DurationSeconds);
            AlignRight(dl, _body, Font.Body * s, new Vector2(rx, p.Y + (rowH - 18f * s) * 0.5f),
                sel ? GoldBright : active ? InkCyan : InkSoft, durTxt);
            if (preview)
            {
                float pw = MeasureHexTag("PLAYING", s);
                HexTag(dl, new Vector2(rx - 54f * s - pw, p.Y + (rowH - 20f * s) * 0.5f), "PLAYING", s,
                    Amber74, GoldDeep, Ivory, Ivory);
            }
        }
        _hubScrollTrackRect = DrawListScrollbar(dl, leftX + listW + 10f * s, listTop,
            listTop + visible * rowStep - (rowStep - rowH), s, tracks.Length, visible, _musicScroll, _hubScrollDragging);

        // ---- Right Detail Panel ----
        var dMin = new Vector2(leftX + listW + 36f * s, top);
        var dMax = new Vector2(size.X - 64f * s, bot);
        FrostPanel(dl, dMin, dMax, s, Frost.Normal);
        DrawOrnateFrame(dl, dMin, dMax, 0, Fade(InkFaint, 0.8f), s, 6f, 34f);
        float w = dMax.X - dMin.X;
        DrawDamask(dl, new Vector2(dMax.X - w * 0.22f, dMin.Y + (dMax.Y - dMin.Y) * 0.40f),
            w * 0.45f, (dMax.Y - dMin.Y) * 0.60f, Tint(Blue66, 24), 1.4f * s);

        var current = tracks[_musicSelected];
        bool isSelected = selectedSet.Contains(current.Id);
        bool isPreviewing = string.Equals(previewingId, current.Id, StringComparison.OrdinalIgnoreCase);

        float ex0 = dMin.X + 36f * s;
        float ex1 = dMax.X - 36f * s;
        float ey = dMin.Y + 28f * s;
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(ex0, ey), InkGold, "STAGE SOUNDTRACK", 2.2f * s);
        TextBold(dl, _title, Font.Title36 * s, new Vector2(ex0, ey + 24f * s), Ink, FitText(_title, Font.Title36 * s, current.Title, ex1 - ex0), s);
        Text(dl, _body, Font.Value * s, new Vector2(ex0, ey + 74f * s), InkSoft, current.Subtitle);

        float tagY = ey + 108f * s;
        float tagX = ex0;
        tagX += HexTag(dl, new Vector2(tagX, tagY), isSelected ? "IN PLAYLIST" : "NOT SELECTED", s,
            isSelected ? Amber74 : Slate60,
            isSelected ? GoldDeep : Slate46,
            isSelected ? GoldBright : HudSoft, Ivory) + 10f * s;
        tagX += HexTag(dl, new Vector2(tagX, tagY), $"LENGTH  {StageMusicCatalog.FormatDuration(current.DurationSeconds)}", s,
            Blue49, Blue32, CyanBright, HudText) + 10f * s;
        if (isPreviewing)
            HexTag(dl, new Vector2(tagX, tagY), "PREVIEWING LIVE", s, Green60, Green41, Green, Ivory);

        float y = SectionTab(dl, new Vector2(ex0 - 4f * s, tagY + 46f * s), "How It Plays", ex1, s,
            selectedSet.Count <= 1 ? "Single Track" : $"{selectedSet.Count} Tracks Active") + 6f * s;
        float lh = 34f * s;
        LeaderRow(dl, ex0, ex1, y, lh, "Playback Mode",
            selectedSet.Count <= 1 ? "Repeats this track" : "Shuffled, each track once before any repeats",
            InkSoft, selectedSet.Count <= 1 ? InkCyan : InkGold, s, InkGold);
        y += lh;
        LeaderRow(dl, ex0, ex1, y, lh, "Track Duration",
            StageMusicCatalog.FormatDuration(current.DurationSeconds),
            InkSoft, Ink, s, InkCyan);
        y += lh;
        y += 10f * s;

        // Playlist preview summary box
        float totalPlaylistSecs = 0f;
        var names = new List<string>(selectedIds.Length);
        foreach (var id in selectedIds)
        {
            if (StageMusicCatalog.Find(id) is { } t)
            {
                totalPlaylistSecs += t.DurationSeconds;
                names.Add(t.Title);
            }
        }
        y = SectionTab(dl, new Vector2(ex0 - 4f * s, y), "Active Playlist", ex1, s,
            $"Total cycle {StageMusicCatalog.FormatDuration(totalPlaylistSecs)}") + 8f * s;
        string joined = string.Join("  ·  ", names);
        Paragraph(dl, _body, Font.Body * s, new Vector2(ex0, y), ex1 - ex0, Ink, joined, 1.32f, 4);

        // Action buttons pinned cleanly to the bottom of the detail panel
        float btnH = 48f * s;
        float subBtnH = 40f * s;
        float btnGap = 12f * s;
        float bottomY = dMax.Y - 24f * s;
        float subTop = bottomY - subBtnH;
        float mainTop = subTop - btnGap - btnH;
        float halfW = (ex1 - ex0 - btnGap) * 0.5f;

        void MusicButton(Vector2 p0, Vector2 p1, int btnId, string label, bool primary, bool enabled = true)
        {
            PlateButton(dl, p0, p1, s, label, (primary ? Font.Value : Font.Label) * s, PlateTone.Action,
                new(Enabled: enabled, Hovered: _musicBtnHovered == btnId));
        }

        _musicToggleRect = new Vector4(ex0, mainTop, ex0 + halfW, mainTop + btnH);
        _musicPreviewRect = new Vector4(ex0 + halfW + btnGap, mainTop, ex1, mainTop + btnH);
        _musicAllRect = new Vector4(ex0, subTop, ex0 + halfW, subTop + subBtnH);
        _musicDefaultRect = new Vector4(ex0 + halfW + btnGap, subTop, ex1, subTop + subBtnH);

        bool canRemove = !isSelected || selectedSet.Count > 1;
        MusicButton(new(ex0, mainTop), new(ex0 + halfW, mainTop + btnH), 0,
            isSelected ? "Remove from Playlist" : "Add to Playlist", primary: true, enabled: canRemove);
        MusicButton(new(ex0 + halfW + btnGap, mainTop), new(ex1, mainTop + btnH), 1,
            isPreviewing ? "Stop Preview" : "Preview Track", primary: true, enabled: music?.AudioReady ?? false);
        MusicButton(new(ex0, subTop), new(ex0 + halfW, subTop + subBtnH), 2,
            $"Select All ({tracks.Length})", primary: false, enabled: selectedSet.Count < tracks.Length);
        MusicButton(new(ex0 + halfW + btnGap, subTop), new(ex1, subTop + subBtnH), 3,
            "Default Only", primary: false, enabled: !(selectedSet.Count == 1 && selectedSet.Contains(StageMusicCatalog.DefaultId)));
    }

    private void DrawHubLegendBar(ImDrawListPtr dl, Vector2 size, float s, HudState hud)
    {
        var prompts = new List<Prompt>(5)
        {
            new(["Q", "E", "(LT)", "(RT)"], "Switch Tab"),
        };

        switch (_hubTab)
        {
            case TownHubTab.Overview:
                prompts.Add(new(["<", "^", "v", ">", "(Dpad)"], "Select"));
                prompts.Add(new(["Enter", "(A)"], _hubQuickFocus switch { UpdateLinkFocus => "Open Nexus Mods", 0 => "Open Shop", _ => "Inspect" }));
                break;
            case TownHubTab.LegacyShop:
            {
                var categories = ShopCategories(hud);
                var view = ShopView(hud);
                prompts.Add(new(["^", "v", "(UpDown)"], "Select"));
                if (categories.Length > 1) prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Category"));
                if (view.Length > 0 && view[Math.Clamp(_selected, 0, view.Length - 1)] is { Locked: false } entry)
                    prompts.Add(new(["Enter", "(A)"], "Purchase", !entry.Maxed && entry.Affordable));
                break;
            }
            case TownHubTab.Exchange:
                prompts.Add(new(["^", "v", "(UpDown)"], "Item"));
                prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Qty"));
                prompts.Add(new(["F"], "Search"));
                prompts.Add(new(["R", "(Y)"], "Category"));
                prompts.Add(new(["Enter", "(A)"], "Exchange"));
                break;
            case TownHubTab.Attacks:
            case TownHubTab.Passives:
                prompts.Add(new(["^", "v", "(UpDown)"], "Select"));
                prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Rank"));
                if (_hubQuickJumps.Count > 0)
                    prompts.Add(new(["R", "(Y)"], _hubTab == TownHubTab.Attacks ? "Catalyst" : "Evolution"));
                if (_hubTab == TownHubTab.Attacks) prompts.Add(new(["Enter", "(A)"], "Toggle Evolution"));
                break;
            case TownHubTab.Runes:
                prompts.Add(new(["^", "v", "(UpDown)"], "Rune"));
                prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Stars"));
                prompts.Add(new(["R", "(Y)"], "Filter"));
                prompts.Add(new(["Enter", "(A)"], "Min / Max"));
                break;
            case TownHubTab.Unlocks:
            {
                prompts.Add(new(["^", "v", "(UpDown)"], "Select"));
                prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Category"));
                var view = UnlockView(hud.Unlocks);
                if (view.Length > 0 && view[Math.Clamp(_unlockSelected, 0, view.Length - 1)].State == UnlockState.Claimable)
                    prompts.Add(new(["Enter", "(A)"], "Unlock"));
                break;
            }
            case TownHubTab.Rolan:
                prompts.Add(new(["^", "v", "(UpDown)"], "Select"));
                prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Category"));
                break;
            case TownHubTab.Music:
                prompts.Add(new(["^", "v", "(UpDown)"], "Track"));
                prompts.Add(new(["Enter", "(A)"], "Toggle Track"));
                prompts.Add(new(["R", "(Y)"], "Preview", hud.StageMusic?.AudioReady ?? false));
                break;
            case TownHubTab.Masteries:
                prompts.Add(new(["^", "v", "(UpDown)"], "Hero"));
                prompts.Add(new(["<", ">", "(LB)", "(RB)"], "Style"));
                prompts.Add(new(["R", "(Y)"], "Element"));
                prompts.Add(new(["Enter", "(A)"], "Tier"));
                break;
        }

        if (_detailsRect != default) prompts.Add(DetailsPrompt);
        prompts.Add(new(["F4", "Esc", "(B)"], "Close"));
        LegendBar(dl, size, s, prompts);
    }

    private static string FormatShortRupies(long rupies) => rupies switch
    {
        >= 1_000_000 => $"{rupies / 1_000_000.0:0.##}M",
        >= 1_000 => $"{rupies / 1_000.0:0.#}K",
        _ => $"{rupies:N0}",
    };
}
