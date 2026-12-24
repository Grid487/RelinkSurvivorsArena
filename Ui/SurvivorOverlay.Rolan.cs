using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

internal sealed partial class SurvivorOverlay
{
    private enum ForgeTarget { None, Tab, Row, Slot, Goodwill, Primary, Leave, Compare, Details }
    private readonly record struct ForgeHit(ForgeTarget Target, int Index = 0);
    private readonly List<(Vector4 Rect, ForgeHit Hit)> _rolanHits = new(20);
    private ForgeHit _rolanHover;
    private int _rolanShopId = -1, _rolanTab, _rolanSelected, _rolanSlot, _rolanCompare;
    private int _rolanScroll, _rolanPendingTab;
    private bool _rolanFollow = true, _rolanDragging;
    private Vector4 _rolanTrack;
    private const int ForgeRows = 6;
    // Preview-only A/B: inline textual deltas vs. semantic rims with a small descriptor.
    internal bool PreviewForgeInlineDiff { get; set; }
    private static readonly string[] ForgeTabs = ["EX Ascension", "Passive Substats", "Spell Augments"];
    private int _lastRolanCutInId;
    private float _rolanPostRevealElapsed;
    internal float? PreviewForgePostRevealSeconds { get; set; }
    private readonly bool[] _rolanSeenEx = new bool[Progression.PassiveCount];
    private int _rolanExBurstPassive = -1;
    private float _rolanExBurstElapsed = 99f;
    private const float ExAscensionBurstSeconds = 1.85f;
    /// <summary>The bloom's flash peaks here. It starts late enough for the ascension sound to land on that frame.</summary>
    private const float ExBloomPeakSeconds = 0.18f;
    internal const float ExBloomStart = ExBloomPeakSeconds - UiCue.AscensionLatency;
    internal int? PreviewForgeExBurstPassive { get; set; }
    internal float? PreviewForgeExBurstSeconds { get; set; }
    private float _rolanCutInElapsed = 99f;

    private void DrawRolanPortrait(ImDrawListPtr dl, Vector2 c, float radius, float s, float alpha = 1f)
    {
        Glow(dl, c, radius * 1.42f, Fade(CyanBright, 0.42f * alpha));
        dl.AddCircleFilled(c, radius, Fade(Sapphire, alpha), 64);
        _ui?.Fit(dl, "shop_gene_circle01_add", c - new Vector2(radius * 1.18f), c + new Vector2(radius * 1.18f), Fade(CyanBright, 0.36f * alpha));
        if (_rolanPortrait is { Srv: not 0, Height: > 0 } portrait)
        {
            // The voice texture has transparent headroom and an off-centre bust. Crop the
            // square in texture space so the shoulders end at the rim of the medallion.
            float inverseAspect = (float)portrait.Height / portrait.Width;
            var uvCenter = new Vector2(0.5f + 0.095f * inverseAspect, 0.57f);
            var uvHalf = new Vector2(inverseAspect, 1) * 0.422f;
            var half = new Vector2(radius - 2 * s);
            dl.AddImageRounded(portrait.Srv, c - half, c + half, uvCenter - uvHalf, uvCenter + uvHalf, Fade(0xffffffff, alpha), radius);
        }
        else Crest(dl, c, radius * 0.65f, Fade(GoldBright, alpha), s);
        dl.AddCircle(c, radius, Fade(Gold, alpha), 64, 2.4f * s);
        dl.AddCircle(c, radius - 3f * s, Fade(Ivory, 0.85f * alpha), 64, s);
        DrawSparkle(dl, c + new Vector2(0.78f, 0.6f) * radius, 7f * s, Fade(Ivory, alpha));
    }

    private void DrawRolanCutIn(ImDrawListPtr dl, Vector2 screen, float s, HudState hud)
    {
        if (!hud.RolanPresent || hud.RolanCutInId <= 0 || hud.RolanRemainingSeconds <= 0)
        {
            _lastRolanCutInId = 0;
            return;
        }
        if (_lastRolanCutInId != hud.RolanCutInId)
        {
            _lastRolanCutInId = hud.RolanCutInId;
            _rolanCutInElapsed = 0;
        }
        if (!SierokarteCutInTiming.IsActive(_rolanCutInElapsed)) return;
        _rolanCutInElapsed += ImGui.GetIO().DeltaTime;
        SierokarteCutInTiming.Evaluate(_rolanCutInElapsed, out var enter, out var exit, out var a, out var flash, out var sweep);
        if (a <= 0.01f) return;
        float x = screen.X / 2 - (504f + (1 - enter) * 1040f - exit * 680f) * s;
        Vector2 P(float u, float v) => new(x + u * s, (218 + v) * s);
        var p = P(43, 0);
        var q = P(872, 0);
        var b = P(829, 128);
        var l = P(0, 128);
        FadePlate(dl, P(-140, 9), P(1000, 128), Fade(Plate, a * 0.55f), 0.25f, 0.25f);
        var shadow = new Vector2(0, 7 * s);
        dl.AddQuadFilled(p + shadow, q + shadow, b + shadow, l + shadow, Fade(Tint(Navy18, 176), a));
        QuadGradient(dl, p, q, b, l, Fade(Sapphire, a), Fade(Blue43, a), Fade(Blue27, a), Fade(Plate, a));
        // The portrait remains visible; the narrow ivory rail carries the forge signature.
        QuadGradient(dl, P(43, 0), P(242, 0), P(199, 128), l,
            Fade(Blue32, a), Fade(Blue43, a), Fade(Sapphire, a), Fade(Plate, a));
        dl.AddQuad(p, q, b, l, Fade(GoldBright, a), 2f * s);
        dl.AddLine(P(248, 1), P(205, 127), Fade(Ivory, a), 2f * s);
        dl.AddLine(P(245, 122), P(822, 122), Fade(CyanBright, a * 0.55f), s);
        if (sweep > 0.01f && sweep < 0.99f)
        {
            float xSweep = 245 + 495 * sweep;
            QuadGradient(dl, P(xSweep, 3), P(xSweep + 94, 3), P(xSweep + 52, 124), P(xSweep - 42, 124),
                Fade(Ivory, 0), Fade(Ivory, a * 0.20f), Fade(Ivory, a * 0.20f), Fade(Ivory, 0));
        }
        _ui?.Center(dl, "shop_gene_flare01_add", P(250 + sweep * 528, 0), 1.15f * s, Fade(Ivory, a * (0.6f + flash * 0.4f)));
        _ui?.Center(dl, "shop_gene_particle01_add", P(758, 59), 0.6f * s, Fade(CyanBright, 0.55f * a));
        DrawRolanPortrait(dl, P(123, 64), (74 + 6 * (1 - enter) + 4 * flash) * s, s, a);
        var tag = P(256, 14);
        float tagW = HexTag(dl, tag, "ASTRAL ARTIFICER", s, Fade(InkCyan, a), Fade(Sapphire, a), Fade(CyanBright, a), Fade(Ivory, a));
        HexTag(dl, tag + new Vector2(tagW + 10 * s, 0), $"OPEN  {(int)MathF.Ceiling(hud.RolanRemainingSeconds)}s", s,
            Fade(Amber60, a), Fade(GoldDeep, a), Fade(GoldBright, a), Fade(Ivory, a));
        HudLabel(dl, _title, Font.Title36 * s, P(255, 41), Fade(Ivory, a), "ROLAN HAS ARRIVED!", s, true);
        Text(dl, _body, Font.Value * s, P(257, 89), Fade(HudText, a), "Astral Forge open   ·   Approach Rolan on the map.");
        DrawSparkle(dl, q, (7f + flash * 5f) * s, Fade(Ivory, a));
    }

    // Keep the backend's sparse passive/spell indices for commands. A first blessing can also
    // grant a new passive when the player arrives with no passives at all.
    private static RolanPassiveEntryView[] ForgePassives(RolanShopState shop, int tab)
    {
        if (tab == 0 && shop.GoodwillAvailable && !shop.Passives.Any(p => p.Owned)) return shop.Passives;
        return shop.Passives.Where(p => p.Owned).ToArray();
    }

    private bool SyncRolanShop(RolanShopState? shop)
    {
        int id = shop?.ShopId ?? -1;
        int pending = shop?.PendingSubstatRoll is not null ? 1 : shop?.PendingSpellModRoll is not null ? 2 : 0;
        if (id == _rolanShopId && pending == _rolanPendingTab) return false;
        if (id != _rolanShopId)
        {
            _rolanShopId = id;
            _rolanTab = _rolanSelected = _rolanScroll = _rolanSlot = 0;
            Array.Clear(_rolanSeenEx);
            _rolanExBurstPassive = -1;
            _rolanExBurstElapsed = 99f;
            if (shop is not null)
            {
                foreach (var p in shop.Passives)
                    if ((uint)p.PassiveIndex < (uint)_rolanSeenEx.Length)
                        _rolanSeenEx[p.PassiveIndex] = p.IsEx;
                _rolanSelected = Math.Max(0, Array.FindIndex(ForgePassives(shop, 0), p => p.CanPromoteEx));
            }
        }
        _rolanPendingTab = pending;
        _rolanPostRevealElapsed = 0;
        if (pending > 0 && shop is not null)
        {
            _rolanTab = pending;
            _rolanSelected = Math.Max(0, pending == 1
                ? Array.FindIndex(ForgePassives(shop, 1), p => p.PassiveIndex == shop.PendingSubstatRoll!.PassiveIndex)
                : Array.FindIndex(shop.EvolvedSpells, e => e.SpellIndex == shop.PendingSpellModRoll!.SpellIndex));
        }
        _rolanCompare = 0; // A new offer always starts with Keep Old selected.
        _rolanFollow = true;
        _rolanDragging = false;
        _rolanHover = default;
        _rolanHits.Clear();
        _rolanTrack = default;
        _pendingCommand = null;
        _wheelAccum = 0;
        InputBlock.ConsumeMouseWheelDelta();
        return true; // sample held input on both sides of every comparison
    }

    private static bool CanLock(RolanPassiveEntryView p, int slot) =>
        (uint)slot < p.Substats.Length && p.Substats[slot].Value > 0 &&
        (p.Substats[slot].Locked || p.LockedCount < RolanCatalog.MaxLockedSubstatSlots);

    private void PollRolanShopInput(RolanShopState shop, Controls pressed, Controls held, int wheelSteps, Vector2 mouse)
    {
        // Post on release like the other NPCs. Never carry a held click or pad action
        // across the transition from a paid roll to its result.
        if (_pendingCommand is { } command)
        {
            if (held == Controls.None)
            {
                _pendingCommand = null;
                if (command.OfferId == shop.ShopId)
                {
                    if (command is { Action: HudAction.RolanResolveSubstatRoll or HudAction.RolanResolveSpellModRoll, Choice: 1 })
                        _rolanEquipAt = _animTime;
                    post(command);
                }
            }
            return;
        }
        bool clicked = pressed.HasFlag(Controls.MouseLeft);
        bool moved = Vector2.DistanceSquared(mouse, _lastMouse) > 1;
        _lastMouse = mouse;
        var hit = _rolanHits.Find(h => Inside(h.Rect, mouse)).Hit;
        if (hit != _rolanHover && hit.Target != ForgeTarget.None) PlayHoverSfx();
        _rolanHover = hit;
        bool Click(ForgeTarget target) => clicked && hit.Target == target;
        void Send(HudAction action, int choice, bool enabled = true)
        {
            if (!enabled) { PlaySfx(SfxError); return; }
            _pendingCommand = new(shop.ShopId, action, choice);
        }
        int horizontal = pressed.HasFlag(Controls.Left) ? -1 : pressed.HasFlag(Controls.Right) ? 1 : 0;
        if (shop.ShopRollRevealProgress >= 1f && ForgeHasDetails && (pressed.HasFlag(Controls.Details) || Click(ForgeTarget.Details)))
        {
            ToggleDetails();
            return;
        }
        if (_rolanPendingTab != 0)
        {
            if (shop.ShopRollRevealProgress < 1f)
            {
                // Post once on the fresh edge. A held skip cannot become a comparison choice.
                if (clicked || pressed.HasFlag(Controls.Confirm) || pressed.HasFlag(Controls.Close))
                    post(new(shop.ShopId, HudAction.SkipRolanRollReveal, 0));
                return;
            }
            if (hit.Target == ForgeTarget.Compare && (clicked || moved)) _rolanCompare = hit.Index;
            if (horizontal != 0) { _rolanCompare ^= 1; PlayHoverSfx(); }
            bool keep = pressed.HasFlag(Controls.Close);
            if (keep || Click(ForgeTarget.Compare) || pressed.HasFlag(Controls.Confirm))
                Send(_rolanPendingTab == 1 ? HudAction.RolanResolveSubstatRoll : HudAction.RolanResolveSpellModRoll, keep ? 0 : _rolanCompare);
            return;
        }
        if (pressed.HasFlag(Controls.Close) || Click(ForgeTarget.Leave))
        {
            Send(HudAction.RolanLeave, 0);
            return;
        }
        int tab = Click(ForgeTarget.Tab) ? hit.Index : pressed.HasFlag(Controls.TabNext) ? (_rolanTab + 1) % 3 :
            pressed.HasFlag(Controls.TabPrev) ? (_rolanTab + 2) % 3 : _rolanTab;
        if (tab != _rolanTab)
        {
            if (tab == 2 || _rolanTab == 2) _rolanSelected = 0;
            _rolanTab = tab;
            _rolanScroll = _rolanSlot = 0;
            _rolanFollow = true;
            _rolanDragging = false;
            PlaySfx(SfxTab);
            return;
        }
        if (_rolanTab != 0 && !shop.Phase2Unlocked) return;
        var passives = ForgePassives(shop, _rolanTab);
        int count = _rolanTab == 2 ? shop.EvolvedSpells.Length : passives.Length;
        if (count == 0) return;
        int prev = _rolanSelected;
        _rolanSelected = Math.Clamp(prev, 0, count - 1);
        if (hit.Target == ForgeTarget.Row && (clicked || moved) && hit.Index < count && !_rolanDragging)
        {
            _rolanSelected = hit.Index;
            if (clicked && prev == hit.Index) PlaySfx(SfxHover);
        }
        int delta = pressed.HasFlag(Controls.Up) ? -1 : pressed.HasFlag(Controls.Down) ? 1 : 0;
        if (delta != 0)
        {
            _rolanSelected = (_rolanSelected + delta + count) % count;
            _rolanFollow = true;
        }
        ApplyListScroll(count, ForgeRows, wheelSteps, mouse, clicked, held.HasFlag(Controls.MouseLeft),
            _rolanTrack, ref _rolanScroll, ref _rolanFollow, ref _rolanDragging);
        if (count <= ForgeRows && wheelSteps != 0) _rolanSelected = Math.Clamp(_rolanSelected - wheelSteps, 0, count - 1);
        if (!_rolanFollow) _rolanSelected = Math.Clamp(_rolanSelected, _rolanScroll, Math.Min(count, _rolanScroll + ForgeRows) - 1);
        if (_rolanSelected != prev) { _rolanSlot = 0; PlayHoverSfx(); }
        bool confirm = pressed.HasFlag(Controls.Confirm) || Click(ForgeTarget.Primary);
        if (_rolanTab == 2)
        {
            var spell = shop.EvolvedSpells[_rolanSelected];
            if (confirm) Send(HudAction.RolanRollSpellMod, spell.SpellIndex, spell.CanRoll);
            return;
        }
        var passive = passives[_rolanSelected];
        if (_rolanTab == 0)
        {
            if (shop.GoodwillAvailable && (pressed.HasFlag(Controls.Reroll) || Click(ForgeTarget.Goodwill)))
                Send(HudAction.RolanGoodwillRank, passive.PassiveIndex, !passive.IsMaxed);
            else if (confirm) Send(HudAction.RolanPromoteEx, passive.PassiveIndex, passive.CanPromoteEx);
            return;
        }
        if (horizontal != 0) { _rolanSlot = (_rolanSlot + horizontal + 3) % 3; PlayHoverSfx(); }
        if (hit.Target == ForgeTarget.Slot && (moved || clicked)) _rolanSlot = hit.Index;
        if (pressed.HasFlag(Controls.LockSlot) || Click(ForgeTarget.Slot))
            Send(HudAction.RolanToggleSubstatLock, passive.PassiveIndex * 3 + _rolanSlot, CanLock(passive, _rolanSlot));
        else if (confirm) Send(HudAction.RolanRollSubstats, passive.PassiveIndex, passive.CanRollSubstats);
    }

    private void ForgeRegion(Vector2 p, Vector2 q, ForgeHit hit) =>
        _rolanHits.Add((new(p.X, p.Y, q.X, q.Y), hit));

    private static string VoucherPrice(int cost) => cost == 0 ? "Free" : cost == 1 ? "1 Voucher" : $"{cost} Vouchers";
    private static string VoucherPriceLower(int cost) => cost == 0 ? "free" : cost == 1 ? "1 voucher" : $"{cost} vouchers";

    private static uint GradeColor(RolanTier tier) => tier switch
    {
        RolanTier.B => Green54,
        RolanTier.A => Blue54,
        RolanTier.S => Violet54,
        RolanTier.SPlus => Rose53,
        RolanTier.SPlusPlus => Amber60,
        _ => Slate55
    };

    private void GradeBadge(ImDrawListPtr dl, Vector2 c, RolanTier grade, float s)
    {
        uint col = GradeColor(grade);
        var rare = grade >= RolanTier.S;
        // Use the same tier metal and glint vocabulary as the Union Showcase; the
        // text always remains legible on the procedural plate if an atlas is absent.
        var metal = StyleFor(grade == RolanTier.SPlusPlus ? CardRung.Transcendent : CardRung.Union, false);
        uint trim = rare ? metal.MetalRim : Fade(CyanBright, 0.74f);
        var half = new Vector2(32, 16) * s;
        var p = c - half; var q = c + half;
        dl.AddRectFilledMultiColor(p, q, col, Lerp(col, Ink, 0.23f), Lerp(col, Plate, 0.48f), col);
        string plate = grade >= RolanTier.SPlus ? "cmn_win_assist_plate13" : rare ? "cmn_win_assist_plate08" : "cmn_win_assist_plate07";
        _ui?.Fit(dl, plate, p, q, Fade(col, 0.50f));
        dl.AddRect(p, q, Fade(trim, rare ? 0.85f : 0.45f), 2 * s, ImDrawFlags.None, (rare ? 1.4f : 1f) * s);
        dl.AddLine(new(p.X + s, p.Y + s), new(q.X - s, p.Y + s), trim, (rare ? 1.8f : 1f) * s);
        if (rare)
        {
            dl.AddLine(new(p.X + s, q.Y - s), new(q.X - s, q.Y - s), trim, s);
            _ui?.Fit(dl, grade == RolanTier.SPlusPlus ? "rslt_cmn_icon_sss01_bg01" : "rslt_cmn_icon_ss01_bg01",
                c - new Vector2(15 * s), c + new Vector2(15 * s), Fade(Ivory, 0.24f));
            if (grade >= RolanTier.SPlus)
            {
                DrawSparkle(dl, new(q.X - 3 * s, p.Y + 2 * s), (grade == RolanTier.SPlusPlus ? 6 : 4) * s, GoldBright);
                if (grade == RolanTier.SPlusPlus) DrawSparkle(dl, new(p.X + 3 * s, q.Y - s), 4 * s, metal.Sheen);
            }
        }
        Center(dl, _body, Font.Value * s, c - new Vector2(0, 10f * s), HudText, RolanCatalog.TierLabel(grade));
    }

    private void DrawForgeButton(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, ForgeHit hit, string label,
        bool enabled = true, bool focus = false)
    {
        ForgeRegion(p, q, hit);
        bool hovered = enabled && _rolanHover == hit;
        bool selected = enabled && (focus || hovered);
        if (selected) SelectionBar(dl, p, q, s);
        else
        {
            uint top = enabled ? Blue43 : Blue66;
            uint bot = enabled ? Blue27 : Slate55;
            dl.AddRectFilledMultiColor(p, q, top, top, bot, bot);
            dl.AddRect(p, q, enabled ? Fade(CyanBright, 0.42f) : Fade(HudSoft, 0.45f), 2 * s, ImDrawFlags.None, 1.2f * s);
            dl.AddLine(new(p.X + s, p.Y + s), new(q.X - s, p.Y + s), enabled ? GoldBright : HudSoft, 1.6f * s);
            dl.AddLine(new(p.X + s, q.Y - s), new(q.X - s, q.Y - s), Fade(CyanBright, enabled ? 0.65f : 0.35f), 1.3f * s);
        }
        if (enabled && (hit.Target == ForgeTarget.Primary || (hit.Target == ForgeTarget.Compare && hit.Index == 1 && selected)))
            dl.AddLine(p + new Vector2(2 * s, 2 * s), new(q.X - 2 * s, p.Y + 2 * s), GoldBright, 2 * s);
        if (hovered)
            DrawDiamond(dl, new(p.X + 16 * s, (p.Y + q.Y) / 2), 4 * s, 4 * s, Ivory);
        var c = (p + q) / 2;
        float fs = Font.Lead * s;
        TextBold(dl, _body, fs, c - new Vector2(Measure(_body, fs, label).X / 2, fs * 0.54f),
            enabled ? HudText : Slate94, label, 0.55f * s);
    }

    private void DrawForgeHeader(ImDrawListPtr dl, Vector2 size, float s, RolanShopState shop)
    {
        const string title = "Rolan's Astral Forge";
        bool sandbox = shop.ExPromotionLimit == 0;
        MenuHeader(dl, size, s, title, sandbox ? "Training Sandbox   ·   All forging is free."
            : "Spend Transmarvel Vouchers on upgrades that last for this run.");
        DrawRolanPortrait(dl, new Vector2(57, 50) * s, 32 * s, s);
        string budget = sandbox ? "Unlimited" : $"{shop.ExPromotionsUsed} / {shop.ExPromotionLimit}";
        string rolls = shop.RollLimit == 0 ? "Unlimited" : $"{shop.RollsUsed} / {shop.RollLimit}";
        string balance = sandbox ? "Free" : shop.UsingRealVouchers ? shop.VouchersOwned.ToString("N0") : "--";
        ShopClockHeader(dl, size, s, title, shop.ShopSessionRemainingSeconds, shop.ShopSessionTotalSeconds,
            shop.ShopSessionResolutionGrace, [("VOUCHERS", balance), ("EX", budget), ("ROLLS", rolls)]);

        float margin = 64f * s;
        float width = size.X - 2 * margin;
        float tabW = Math.Min(320 * s, width * 0.197f);
        Vector2 P(float x, float y) => new(margin + x * s, y * s);
        for (int i = 0; i < ForgeTabs.Length; i++)
        {
            float x = (tabW / s + 7) * i;
            var a = P(x, 133);
            var b = P(x + tabW / s, 185);
            var hit = new ForgeHit(ForgeTarget.Tab, i);
            bool active = i == _rolanTab;
            bool locked = i != 0 && !shop.Phase2Unlocked;
            if (_rolanPendingTab == 0) ForgeRegion(a, b, hit);
            bool hover = _rolanHover == hit && _rolanPendingTab == 0;
            uint lo = active ? Sapphire : locked ? Slate90 : hover ? Slate92 : Slate95;
            uint hi = active ? Blue43 : Lerp(lo, Ivory, 0.42f);
            dl.AddRectFilledMultiColor(a, b, hi, hi, lo, lo);
            dl.AddRect(a, b, active ? Fade(CyanBright, 0.55f) : Fade(InkSoft, 0.35f), 2 * s, ImDrawFlags.None, 1.2f * s);
            dl.AddLine(new(a.X + s, a.Y + s), new(b.X - s, a.Y + s), active ? GoldBright : Fade(InkSoft, 0.60f), 1.4f * s);
            if (active || hover)
            {
                dl.AddLine(new(a.X + s, b.Y - s), new(b.X - s, b.Y - s), active ? CyanBright : InkCyan, 2 * s);
                if (active) DrawDiamond(dl, new((a.X + b.X) / 2, b.Y + 4 * s), 4 * s, 3 * s, InkCyan);
            }
            if (locked)
            {
                var c = new Vector2(a.X + 34 * s, (a.Y + b.Y) / 2);
                if (_ui?.Fit(dl, "cmn_win_lock01", c - new Vector2(12 * s), c + new Vector2(12 * s), active ? Ivory : InkSoft) != true)
                    DrawDiamond(dl, c, 5 * s, 7 * s, active ? Ivory : InkSoft);
            }
            Center(dl, _body, Font.Head24 * s, new((a.X + b.X) / 2 + (locked ? 8 * s : 0), a.Y + 12 * s),
                active ? Ivory : locked ? InkSoft : Ink, ForgeTabs[i]);
        }
        if (shop.FortuneExFloorActive)
            HexTag(dl, new(margin + 3 * (tabW + 7 * s) + 12 * s, 148 * s), "FORTUNE EX  ·  GRADE B OR BETTER", s, Amber68, GoldDeep, GoldBright, Ivory);
        var edge = size.X - margin;
        if (_rolanPendingTab == 0) DrawForgeButton(dl, new(edge - 190 * s, 133 * s), new(edge, 185 * s), s, new(ForgeTarget.Leave), "Leave");
        else AlignRight(dl, _body, Font.Value * s, new(edge, 150 * s), Ink, shop.ShopSessionResolutionGrace ? "Final decision" : "Choose one");
    }

    private void DrawRolanShop(ImDrawListPtr dl, Vector2 size, float s, RolanShopState shop)
    {
        _rolanHits.Clear();
        _rolanTrack = default;
        UpdateRolanExAscensionTracker(shop);
        if (!_blurReady) dl.AddRectFilled(Vector2.Zero, size, Slate94);
        MenuBackdrop(dl, size, 1);
        DrawForgeHeader(dl, size, s, shop);
        // Horizontal safe edges match all three NPCs. Fit the 2:1 body columns into the
        // actual space between the tab rail and footer, independently of the header.
        float chrome = s, left = 64 * chrome, top = 209 * chrome;
        float width = size.X - 2 * left, bottom = size.Y - 150 * chrome;
        const float columnUnits = 560 + 35 + 1065;
        s = Math.Min(width / columnUnits, (bottom - top) / 656f);
        float spare = Math.Max(0, width - columnUnits * s);
        Vector2 P(float x, float y) => new(left + x * s + (x >= 595 ? spare * (x - 595) / 1065f : 0),
            top + (y - 228) * s);
        Vector2 detailOrigin = P(634, 424) + new Vector2(spare * 0.45f, 0);
        bool locked = !shop.Phase2Unlocked && _rolanTab > 0;
        bool spellTab = _rolanTab == 2;
        var passives = ForgePassives(shop, _rolanTab);
        int count = spellTab ? shop.EvolvedSpells.Length : passives.Length;
        _rolanSelected = Math.Clamp(_rolanSelected, 0, Math.Max(0, count - 1));
        var prompts = new List<Prompt>(6);
        if (_rolanPendingTab == 0) prompts.Add(new(["Q", "E", "(LT)", "(RT)"], "Tab"));
        if (locked || count == 0)
        {
            FrostPanel(dl, P(0, 228), P(1660, 884), s, Frost.Normal);
            var c = P(830, 417);
            DrawDamask(dl, c, 535 * s, 330 * s, Fade(InkGold, 0.16f), 1.6f * s);
            DrawRolanPortrait(dl, c, 88 * s, s);
            string title = locked ? "Not open yet" : spellTab ? "No evolved spells" : "No passives yet";
            string hint = locked ? "Substats and augments open when 10:00 remains." : spellTab
                ? "Evolve a spell with its catalyst before rolling an augment." : "Choose a passive at level-up, then visit Rolan again.";
            Center(dl, _title, Font.Title40 * s, P(830, 550), Ink, title);
            Center(dl, _body, Font.Head24 * s, P(830, 620), InkSoft, hint);
            if (locked)
            {
                string timer = F4Time((int)Math.Ceiling(shop.Phase2RemainingSeconds));
                RibbonPlate(dl, P(830, 719), 385 * s, 58 * s, "", s, Ivory, Gold);
                Text(dl, _body, Font.Lead * s, P(719, 707), HudText, "Opens in");
                if (ChromeNumber(dl, timer, P(845, 703), 32 * s) < 0)
                    Text(dl, _body, Font.Head28 * s, P(845, 703), Ivory, timer);
            }
        }
        else
        {
            DrawForgeRows(dl, P(0, 228), s, shop, passives, count);
            FrostPanel(dl, P(595, 228), P(1660, 884), s, Frost.Normal);
            DrawDamask(dl, P(1445, 539), 420 * s, 455 * s, Fade(InkCyan, 0.08f), 1.4f * s);
            var passive = spellTab ? null : passives[_rolanSelected];
            var spell = spellTab ? shop.EvolvedSpells[_rolanSelected] : null;
            string name = passive?.Name ?? spell!.EvolvedName;
            var ic = P(691, 315);
            float hBurst = 0, hFlash = 0, hAmbient = 0, hTime = 0;
            bool headerEx = passive is not null && EvaluateExAscension(passive.PassiveIndex, passive.IsEx,
                out hBurst, out hFlash, out hAmbient, out hTime);
            if (headerEx)
            {
                DrawExEmblemBloom(dl, ic, s, hBurst, hFlash, hAmbient, hTime);
            }
            else
            {
                Glow(dl, ic, 82 * s, Fade(AccentFor(name), 0.3f));
                dl.AddCircle(ic, 60 * s, Fade(InkGold, 0.5f), 48, 1.3f * s);
            }
            Icon(dl, name, ic - new Vector2(54 * s), 108 * s, AccentFor(name));
            if (headerEx)
            {
                float rimEnergy = Math.Min(1f, hAmbient * 1.4f + hBurst);
                dl.AddCircle(ic, 60 * s, Fade(GoldBright, 0.72f + 0.28f * rimEnergy), 48, (1.8f + 1.4f * hBurst) * s);
                dl.AddCircle(ic, 64 * s, Fade(Ivory, 0.35f + 0.55f * hBurst), 48, 1.2f * s);
                DrawSparkle(dl, ic + new Vector2(44, -44) * s, (8f + 10f * hBurst) * s, Fade(Ivory, 0.78f + 0.22f * rimEnergy));
                if (hBurst > 0.02f)
                    DrawSparkle(dl, ic + new Vector2(-46, 40) * s, (6f + 8f * hBurst) * s, Fade(GoldBright, hBurst));
            }
            TextBold(dl, _title, Font.Title40 * s, P(779, 268), Ink, name, s);
            string caption = passive is null ? "Evolved spell" : passive.IsEx ? "EX passive" : $"Passive   ·   Lv. {passive.Rank} / {passive.MaxRank}";
            Text(dl, _body, Font.Lead * s, P(782, 325), headerEx ? InkGold : InkSoft, caption);
            if (spell is not null)
            {
                string power = $"ON-CAST POWER  {spell.CastProcCoeff * 100f:0}%";
                HexTag(dl, P(1621, 301) - new Vector2(MeasureHexTag(power, s), 0), power, s, InkCyan, Sapphire, CyanBright, HudText);
            }
            else if (_rolanTab == 1)
                HexTag(dl, P(1390, 301), $"LOCKED  {passive!.LockedCount} / 2", s, Amber81, GoldDeep, GoldBright, Ivory);
            else if (headerEx)
            {
                var exBadgePos = P(1394, 301);
                if (hBurst > 0.02f)
                    Glow(dl, exBadgePos + new Vector2(78, 14) * s, (54 + 34 * hBurst) * s, Fade(GoldBright, 0.42f * hBurst), 18);
                HexTag(dl, exBadgePos, "EX ASCENDED", s, Amber81, GoldDeep, hBurst > 0.02f ? Ivory : GoldBright, Ivory);
                DrawSparkle(dl, exBadgePos + new Vector2(154, 4) * s, (6f + 7f * hBurst) * s, Fade(Ivory, 0.72f + 0.28f * hBurst));
            }
            DrawOrnateRule(dl, P(634, 394), P(1621, 394), Fade(InkSoft, 0.64f), 1.2f * s, s);
            if (ForgeHasDetails && shop.ShopRollRevealProgress >= 1f)
            {
                var chip = DetailsChip(dl, P(1621, 351), s, _rolanHover.Target == ForgeTarget.Details);
                ForgeRegion(new(chip.X, chip.Y), new(chip.Z, chip.W), new(ForgeTarget.Details));
            }
            if (_rolanPendingTab != 0)
            {
                DrawForgeComparison(dl, detailOrigin, s, shop, spell?.CastProcCoeff ?? 1);
                if (shop.ShopRollRevealProgress < 1f) prompts.Add(new(["Click", "Enter", "(A)"], "Skip reveal"));
                else
                {
                    prompts.Add(new(["<", ">", "(LeftRight)"], "Choose"));
                    prompts.Add(new(["Enter", "(A)"], "Confirm"));
                    prompts.Add(new(["Esc", "(B)"], "Keep Old"));
                    if (ForgeHasDetails) prompts.Add(DetailsPrompt);
                }
            }
            else
            {
                prompts.Add(new(["^", "v", "(UpDown)"], "Select"));
                DrawForgeDetail(dl, detailOrigin - new Vector2(0, 5 * s), s, shop, passive, spell, prompts);
            }
        }
        if (_rolanPendingTab == 0) prompts.Add(new(["Esc", "(B)"], "Leave"));
        float footerY = size.Y - 107 * chrome;
        FadePlate(dl, new(left, footerY), new(size.X - left, footerY + 52 * chrome), Tint(Blue27, 218), 0.15f, 0.15f);
        string msg = shop.ShopSessionResolutionGrace ? "DECIDE NOW   ·   Keep Old or Equip New. If time runs out, your current effects stay equipped."
            : shop.ShopRollRevealProgress < 1f && _rolanPendingTab != 0 ? "Revealing the roll   ·   Click or confirm to skip. The shop clock is paused."
            : _rolanPendingTab == 0 ? shop.Message : shop.RollLimit == 0
            ? "Choose which effects to keep. Training rolls are free."
            : "The roll is complete. Keeping your current effects will not refund the cost.";
        Center(dl, _body, Font.Lead * chrome, new(size.X / 2, footerY + 13 * chrome), shop.ShopSessionResolutionGrace || shop.MessageKind == 2 ? CrimsonBright : shop.MessageKind == 1 ? GoldBright : HudText,
            FitText(_body, Font.Lead * chrome, msg, width - 60 * chrome));
        LegendBar(dl, size, chrome, prompts);
        var mouse = ReadMouseInDisplaySpace(size);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            Pointer(dl, mouse, s);
    }

    private void DrawForgeRows(ImDrawListPtr dl, Vector2 origin, float s, RolanShopState shop, RolanPassiveEntryView[] passives, int count)
    {
        Vector2 P(float x, float y) => origin + new Vector2(x, y) * s;
        bool spells = _rolanTab == 2;
        string heading = spells ? "Evolved Spells" : passives[0].Owned ? "Owned Passives" : "Choose a Passive";
        SectionTab(dl, origin, heading, P(560, 0).X, s, $"{_rolanSelected + 1} / {count}");
        if (_rolanFollow) _rolanScroll = Math.Clamp(_rolanScroll, _rolanSelected - ForgeRows + 1, _rolanSelected);
        _rolanScroll = Math.Clamp(_rolanScroll, 0, Math.Max(0, count - ForgeRows));
        for (int row = 0; row < ForgeRows && row + _rolanScroll < count; ++row)
        {
            int i = row + _rolanScroll;
            float y = 44 + row * 103;
            var a = P(0, y);
            var b = P(560, y + 95);
            if (_rolanPendingTab == 0) ForgeRegion(a, b, new(ForgeTarget.Row, i));
            bool sel = i == _rolanSelected;
            if (sel) SelectionBar(dl, a, b, s);
            else FrostRow(dl, a, b);
            if (_rolanPendingTab == 0 && _rolanHover == new ForgeHit(ForgeTarget.Row, i))
                dl.AddLine(a + new Vector2(3 * s, 8 * s), new(a.X + 3 * s, b.Y - 8 * s), sel ? Ivory : InkCyan, 2 * s);
            var passive = spells ? null : passives[i];
            var spell = spells ? shop.EvolvedSpells[i] : null;
            float rBurst = 0, rFlash = 0, rAmbient = 0, rTime = 0;
            bool rowEx = passive is not null && EvaluateExAscension(passive.PassiveIndex, passive.IsEx,
                out rBurst, out rFlash, out rAmbient, out rTime);
            if (rowEx)
                DrawExRowHighlight(dl, a, b, s, sel, rBurst, rFlash, rAmbient, rTime);
            string name = passive?.Name ?? spell!.EvolvedName;
            Icon(dl, name, P(18, y + 15), 65 * s, AccentFor(name));
            TextBold(dl, _body, Font.Head24 * s, P(100, y + 17), sel ? HudText : Ink, name, 0.7f * s);
            string line = spell is not null ? ModName(spell.CurrentMod) :
                _rolanTab == 1 ? $"{passive!.Substats.Count(r => r.Value > 0)} / 3 bonuses   ·   {passive.LockedCount} locked" : passive!.KeystoneName;
            Text(dl, _body, Font.Body * s, P(101, y + 54), sel ? CyanBright : InkSoft, line);
            if (passive is not null)
            {
                string rank = passive.IsEx ? "EX" : passive.IsMaxed ? "MAX" : $"Lv. {passive.Rank}/{passive.MaxRank}";
                uint tint = passive.IsEx ? Amber81 : passive.IsMaxed ? InkCyan : InkSoft;
                var tagPos = P(540, y + 34) - new Vector2(MeasureHexTag(rank, s), 0);
                if (rowEx && rBurst > 0.02f)
                    Glow(dl, tagPos + new Vector2(22, 12) * s, (34 + 26 * rBurst) * s, Fade(GoldBright, 0.65f * rBurst), 16);
                HexTag(dl, tagPos, rank, s, tint,
                    Lerp(tint, Plate, 0.35f), rowEx && rBurst > 0.02f ? Ivory : Ivory, HudText);
                if (rowEx)
                    DrawSparkle(dl, tagPos + new Vector2(MeasureHexTag(rank, s) - 2 * s, 2 * s),
                        (4.5f + 7f * rBurst) * s, Fade(Ivory, 0.65f + 0.35f * rBurst));
            }
            else if (spell!.CurrentMod is { Kind: not RolanSpellModKind.None } mod)
                GradeBadge(dl, P(498, y + 47), mod.Tier, s);
        }
        _rolanTrack = DrawListScrollbar(dl, P(574, 0).X, P(0, 44).Y, P(0, 654).Y, s, count, ForgeRows, _rolanScroll, _rolanDragging);
    }

    private static string ModName(RolanSpellModRoll? roll) =>
        roll is { } r && RolanCatalog.GetSpellMod(r.Kind) is { } def ? def.Name : "No augment";

    private static void ForgeCardChrome(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, bool keystone)
    {
        FrostPanel(dl, p, q, s, keystone ? Frost.Gold : Frost.Normal, shadow: false);
        uint filigree = keystone ? InkGold : InkCyan;
        var inset = new Vector2(8 * s);
        if (!NativeFrame2(dl, p + inset, q - inset, Fade(filigree, 0.49f), 0.50f * s))
            DrawOrnateFrame(dl, p + inset, q - inset, Fade(filigree, 0.32f), Fade(filigree, 0.49f), 0.58f * s);
        var h = Math.Min(120 * s, (q.Y - p.Y) * 0.72f);
        DrawDamask(dl, new(q.X - h * 0.66f, (p.Y + q.Y) / 2), h * 1.14f, h, Fade(filigree, 0.10f), s);
    }

    private void DrawKeystoneCard(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, string name, string description,
        bool isEx = false, float burst = 0f, float flash = 0f, float ambient = 0f, float burstTime = 0f)
    {
        ForgeCardChrome(dl, p, q, s, true);
        if (isEx)
            DrawExKeystoneBloom(dl, p, q, s, burst, flash, ambient, burstTime);
        var inset = p + new Vector2(33, 23) * s;
        TextSpaced(dl, _small, Font.Label * s, inset, InkGold, "KEYSTONE", 2.3f * s);
        if (isEx)
        {
            const string badge = "EX AWAKENED";
            float bw = MeasureHexTag(badge, s);
            var bp = new Vector2(q.X - bw - 56 * s, p.Y + 18 * s);
            HexTag(dl, bp, badge, s, Amber74, GoldDeep, burst > 0.02f ? Ivory : GoldBright, Ivory);
        }
        TextBold(dl, _title, Font.Head28 * s, inset + new Vector2(0, 25 * s), Ink, name, 0.7f * s);
        Paragraph(dl, _body, Font.Lead * s, inset + new Vector2(0, 73 * s), q.X - p.X - 72 * s, Ink, description, 1.27f, 3);
        DrawSparkle(dl, new(q.X - 35 * s, p.Y + 35 * s), (14 + 8 * burst) * s, isEx ? GoldBright : GoldDeep);
    }

    private void UpdateRolanExAscensionTracker(RolanShopState shop)
    {
        if (_rolanExBurstElapsed < ExAscensionBurstSeconds)
            _rolanExBurstElapsed += Math.Min(0.1f, ImGui.GetIO().DeltaTime);
        foreach (var p in shop.Passives)
        {
            if ((uint)p.PassiveIndex >= (uint)_rolanSeenEx.Length) continue;
            if (p.IsEx && !_rolanSeenEx[p.PassiveIndex])
            {
                _rolanSeenEx[p.PassiveIndex] = true;
                _rolanExBurstPassive = p.PassiveIndex;
                _rolanExBurstElapsed = ExBloomStart;
            }
            else if (!p.IsEx)
            {
                _rolanSeenEx[p.PassiveIndex] = false;
            }
        }
    }

    private bool EvaluateExAscension(int passiveIndex, bool isEx, out float burst, out float flash, out float ambient, out float time)
    {
        burst = flash = ambient = time = 0f;
        if (!isEx) return false;
        float pulse = 0.5f + 0.5f * MathF.Sin(_animTime * 3.4f);
        ambient = 0.17f + 0.11f * pulse;
        int activePassive = PreviewForgeExBurstPassive ?? _rolanExBurstPassive;
        float elapsed = PreviewForgeExBurstSeconds ?? _rolanExBurstElapsed;
        if (passiveIndex == activePassive && elapsed >= 0f && elapsed < ExAscensionBurstSeconds)
        {
            time = elapsed;
            float rise = EaseOutCubic(Math.Clamp(time / 0.24f, 0f, 1f));
            float fallT = Math.Clamp((time - 0.30f) / (ExAscensionBurstSeconds - 0.30f), 0f, 1f);
            float fall = fallT * fallT * (3f - 2f * fallT);
            burst = rise * (1f - fall);
            flash = time < 2 * ExBloomPeakSeconds ? MathF.Sin(Math.Clamp(time / (2 * ExBloomPeakSeconds), 0f, 1f) * MathF.PI) : 0f;
        }
        return true;
    }

    private void DrawExEmblemBloom(ImDrawListPtr dl, Vector2 c, float s, float burst, float flash, float ambient, float time)
    {
        uint goldGlow = Amber82;
        uint white = White;
        float energy = Math.Max(burst, ambient);
        Glow(dl, c, (96 + 44 * burst) * s, Fade(goldGlow, energy * 0.85f), 28);
        Glow(dl, c, (68 + 22 * burst) * s, Fade(Ivory, energy * 0.90f), 24);
        if (_ui is { } kit)
        {
            if (kit.Ready("rslt_cmn_icon_sss01_bg01"))
                kit.Center(dl, "rslt_cmn_icon_sss01_bg01", c, (0.37f + 0.10f * burst) * s, Fade(Ivory, 0.38f + 0.56f * energy));
            if (burst > 0.01f && kit.Ready("shop_gene_flare01_add"))
                kit.Center(dl, "shop_gene_flare01_add", c, (0.55f + 0.55f * burst) * s, Fade(Ivory, burst * 0.92f));
        }
        if (burst > 0.01f)
        {
            const int rays = 20;
            for (int i = 0; i < rays; i++)
            {
                float angle = i * MathF.Tau / rays + time * 0.42f;
                var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                float len = (74f + (i % 3) * 18f) * s * (0.45f + 0.72f * burst);
                var tip = c + dir * len;
                var wing = new Vector2(-dir.Y, dir.X) * len * (i % 2 == 0 ? 0.085f : 0.032f);
                uint beam = i % 5 == 0 ? CyanBright : i % 2 == 0 ? white : GoldBright;
                TriangleGradient(dl, c, tip - wing, tip + wing, Fade(beam, burst * 0.92f), Fade(beam, 0), Fade(beam, 0));
            }
            for (int r = 0; r < 2; r++)
            {
                float phase = Math.Clamp((time - r * 0.14f) / 0.82f, 0f, 1f);
                if (phase is <= 0f or >= 1f) continue;
                float rad = (44f + 78f * EaseOutCubic(phase)) * s;
                uint col = Fade(r == 0 ? white : GoldBright, burst * (1f - phase));
                _ui?.Fit(dl, "shop_gene_circle01_add", c - new Vector2(rad), c + new Vector2(rad), col);
                dl.AddCircle(c, rad * 0.86f, col, 64, (2.2f - phase) * s);
            }
            if (flash > 0.02f)
                _ui?.Fit(dl, "cmn_win_effect02_add", c - new Vector2(88 * s), c + new Vector2(88 * s), Fade(white, flash * 0.9f));
        }
    }

    private void DrawExRowHighlight(ImDrawListPtr dl, Vector2 a, Vector2 b, float s, bool selected,
        float burst, float flash, float ambient, float time)
    {
        float energy = Math.Max(burst, ambient);
        var h = b.Y - a.Y;
        var w = b.X - a.X;
        dl.PushClipRect(a, b, true);
        try
        {
            if (burst > 0.01f)
            {
                uint warm = Fade(Amber87, (selected ? 0.34f : 0.28f) * burst);
                dl.AddRectFilledMultiColor(a, b, Fade(warm, 0.25f), warm, warm, Fade(warm, 0.18f));
                float sweepT = Math.Clamp(time / 0.72f, 0f, 1f);
                if (sweepT is > 0f and < 1f)
                {
                    float band = w * 0.16f;
                    float slant = h * 0.50f;
                    var peak = new Vector2(float.Lerp(a.X - band, b.X + slant + band, sweepT), a.Y);
                    var foot = peak + new Vector2(-slant, h);
                    var dx = new Vector2(band, 0);
                    uint hot = Fade(Ivory, 0.65f * burst);
                    uint clear = Fade(Ivory, 0f);
                    QuadGradient(dl, peak - dx, peak, foot, foot - dx, clear, hot, hot, clear);
                    QuadGradient(dl, peak, peak + dx, foot + dx, foot, hot, clear, clear, hot);
                }
                if (flash > 0.02f)
                    dl.AddRectFilled(a, b, Fade(Ivory, flash * 0.22f));
            }
            dl.AddRectFilled(a + new Vector2(2 * s, 4 * s), new Vector2(a.X + 5.5f * s, b.Y - 4 * s),
                Fade(GoldBright, 0.72f + 0.28f * energy), 2 * s);
            if (burst > 0.01f)
            {
                dl.AddRect(a, b, Fade(GoldBright, 0.90f * burst), 3 * s, ImDrawFlags.None, 2.4f * s);
                dl.AddRect(a + new Vector2(2 * s), b - new Vector2(2 * s), Fade(Ivory, 0.78f * burst), 2 * s, ImDrawFlags.None, 1.4f * s);
            }
        }
        finally { dl.PopClipRect(); }
    }

    private void DrawExKeystoneBloom(ImDrawListPtr dl, Vector2 p, Vector2 q, float s,
        float burst, float flash, float ambient, float time)
    {
        float energy = Math.Max(burst, ambient);
        if (energy < 0.002f) return;

        float w = q.X - p.X, h = q.Y - p.Y;
        var c = p + new Vector2(w * 0.85f, h * 0.50f);
        float radius = Math.Min(w * 0.24f, h * 0.62f);
        uint goldLight = Amber82;
        uint white = White;
        var rim = new Vector2(2 * s);

        if (burst > 0.02f)
        {
            // Soft standing gilded aura bleeding just outside the Keystone card during promotion.
            dl.AddRect(p - new Vector2(5 * s), q + new Vector2(5 * s), Fade(goldLight, 0.34f * burst), 6 * s, ImDrawFlags.None, 4.2f * s);
            dl.AddRect(p - new Vector2(10 * s), q + new Vector2(10 * s), Fade(Ivory, 0.16f * burst), 8 * s, ImDrawFlags.None, 3.0f * s);
        }

        dl.PushClipRect(p - rim, q + rim, true);
        try
        {
            // Warm gilded gradient keeps the right crest glowing brightly while text on the left stays crisp.
            uint warmRight = Fade(Amber82, energy * 0.38f);
            uint warmLeft = Fade(Amber93, energy * 0.14f);
            dl.AddRectFilledMultiColor(p, q, warmLeft, warmRight, warmRight, warmLeft);
            if (flash > 0.01f)
                dl.AddRectFilled(p, q, Fade(Ivory, flash * 0.22f));

            Glow(dl, c, radius * (1.75f + 0.55f * burst), Fade(goldLight, energy * 0.82f), 28);
            Glow(dl, c, radius * (0.95f + 0.25f * burst), Fade(Ivory, energy * 0.94f), 24);
            if (_ui is { } kit && kit.Ready("rslt_cmn_icon_sss01_bg01"))
                kit.Center(dl, "rslt_cmn_icon_sss01_bg01", c, (0.40f + 0.20f * burst) * s, Fade(Ivory, 0.18f + 0.44f * burst));

            if (burst > 0.005f)
            {
                float attack = EaseOutCubic(Math.Clamp(time / 0.26f, 0f, 1f));
                const int rays = 28;
                for (int i = 0; i < rays; i++)
                {
                    float angle = i * MathF.Tau / rays + time * 0.34f;
                    var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    float len = radius * (1.20f + (i * 7 % 11) * 0.13f) * attack;
                    var tip = c + dir * len;
                    var wing = new Vector2(-dir.Y, dir.X) * len * (i % 3 == 0 ? 0.088f : 0.026f);
                    uint beam = i % 5 == 0 ? CyanBright : i % 2 == 0 ? white : GoldBright;
                    TriangleGradient(dl, c, tip - wing, tip + wing, Fade(beam, burst * 0.92f), Fade(beam, 0), Fade(beam, 0));
                }
                for (int i = 0; i < 3; i++)
                {
                    float phase = Math.Clamp((time - 0.12f * i) / 0.96f, 0f, 1f);
                    if (phase is <= 0f or >= 1f) continue;
                    float rad = radius * (0.18f + 1.85f * MathF.Sqrt(phase));
                    uint ring = Fade(i == 0 ? white : i == 1 ? GoldBright : CyanBright, burst * (1f - phase));
                    _ui?.Fit(dl, "shop_gene_circle01_add", c - new Vector2(rad), c + new Vector2(rad), ring);
                    dl.AddCircle(c, rad * 0.88f, ring, 64, (2.2f - 1.1f * phase) * s);
                }
                var flareExt = new Vector2(radius * 1.45f);
                _ui?.Fit(dl, "shop_gene_flare01_add", c - flareExt, c + flareExt, Fade(Ivory, burst * 0.95f));
                var burstExt = new Vector2(radius * 1.05f);
                _ui?.Fit(dl, "cmn_win_effect02_add", c - burstExt, c + burstExt, Fade(white, burst));
                Glow(dl, c, radius * 0.56f, Fade(white, burst));
                DrawSparkle(dl, c, radius * 0.68f * burst, Fade(white, burst));
            }

            // Dual diagonal specular sheen during promotion, then a gentle repeating EX shimmer.
            void Sweep(float t, float opacity, float band)
            {
                if (t is <= 0f or >= 1f || opacity <= 0.002f) return;
                float slant = h * 0.60f;
                var peak = new Vector2(float.Lerp(p.X - band, q.X + slant + band, t), p.Y);
                var foot = peak + new Vector2(-slant, h);
                var dx = new Vector2(band, 0);
                uint hot = Fade(white, opacity), clear = Fade(white, 0f);
                QuadGradient(dl, peak - dx, peak, foot, foot - dx, clear, hot, hot, clear);
                QuadGradient(dl, peak, peak + dx, foot + dx, foot, hot, clear, clear, hot);
            }
            if (burst > 0.01f && time < 1.05f)
            {
                float st = time / 1.05f;
                Sweep(st, 0.68f * burst, w * 0.095f);
                Sweep(st - 0.11f, 0.85f * burst, w * 0.030f);
            }
            else
            {
                float ambientSweep = ((_animTime * 0.32f) % 1.45f);
                if (ambientSweep < 1f)
                    Sweep(ambientSweep, ambient * 0.55f, w * 0.065f);
            }

            // 32 radiant four-point sparkles during burst, settling to 10 graceful ambient EX sparkles.
            int sparkCount = burst > 0.02f ? 32 : 10;
            float spreadScale = burst > 0.02f ? (0.42f + 0.68f * EaseOutCubic(Math.Clamp(time / 0.55f, 0f, 1f))) : 1f;
            for (int i = 0; i < sparkCount; i++)
            {
                float phase = i * 2.39996f;
                float spread = 0.24f + (i * 13 % 19) / 21f;
                float twinkle = 0.5f + 0.5f * MathF.Sin(phase + time * 4.8f + _animTime * 2.2f);
                float driftY = burst > 0.02f ? -14f * s * (time / ExAscensionBurstSeconds) * ((i % 3) + 1) * 0.4f : 0f;
                var pos = c + new Vector2(
                    MathF.Cos(phase) * (i % 2 == 0 ? w * 0.72f : w * 0.36f) * spread * spreadScale,
                    MathF.Sin(phase) * h * 0.50f * spread * spreadScale + driftY);
                pos = Vector2.Clamp(pos, p + new Vector2(10 * s), q - new Vector2(10 * s));
                float r = (3.0f + (i % 5) * 1.4f) * s * (0.65f + 0.65f * twinkle) * (burst > 0.02f ? 1.15f : 0.75f);
                uint tint = i % 6 == 0 ? CyanBright : i % 2 == 0 ? GoldBright : white;
                Glow(dl, pos, r * 1.9f, Fade(goldLight, energy * 0.72f), 10);
                DrawSparkle(dl, pos, r, Fade(tint, Math.Min(1f, energy * (0.65f + twinkle))), 0.68f);
            }

            // Triple gilded highlight rim.
            float border = Math.Min(1f, burst + ambient * 2.1f);
            dl.AddRect(p, q, Fade(goldLight, border), 3 * s, ImDrawFlags.None, (2.2f + 2.0f * burst) * s);
            dl.AddRect(p + rim, q - rim, Fade(GoldBright, border), 2 * s, ImDrawFlags.None, (1.6f + 1.0f * burst) * s);
            dl.AddRect(p + rim * 2.6f, q - rim * 2.6f, Fade(Ivory, 0.55f * border + 0.45f * burst), 2 * s, ImDrawFlags.None, 1.3f * s);
        }
        finally { dl.PopClipRect(); }

        // Corner star flares on all four corners.
        float cornerFlare = (7f + 11f * burst) * s * energy;
        DrawSparkle(dl, p + rim, cornerFlare, Ivory);
        DrawSparkle(dl, q - rim, cornerFlare, Ivory);
        DrawSparkle(dl, new(q.X - rim.X, p.Y + rim.Y), cornerFlare * 0.85f, GoldBright);
        DrawSparkle(dl, new(p.X + rim.X, q.Y - rim.Y), cornerFlare * 0.85f, GoldBright);
    }

    private void DrawForgeDetail(ImDrawListPtr dl, Vector2 origin, float s, RolanShopState shop,
        RolanPassiveEntryView? passive, RolanSpellAugmentEntryView? spell, List<Prompt> prompts)
    {
        Vector2 P(float x, float y) => origin + new Vector2(x, y) * s;
        string action;
        string? reason;
        bool canAct;
        float settled = _animTime - _rolanEquipAt; // since "Equip New"
        if (spell is not null)
        {
            SectionTab(dl, origin, "Current Augment", P(987, 0).X, s, "One per evolved spell");
            int from = dl.VtxBuffer.Size;
            DrawAugment(dl, P(0, 45), P(987, 300), s, spell.CurrentMod, spell.CastProcCoeff);
            DrawGainLight(dl, P(0, 45), P(987, 300), s, settled, gold: false);
            WarpVertices(dl, from, P(493, 172), GainPop(settled, 0.03f), 1f);
            action = $"Roll Augment  ({VoucherPrice(spell.RollCostVouchers)})";
            canAct = spell.CanRoll;
            reason = spell.BlockReason;
        }
        else if (_rolanTab == 0)
        {
            var entry = passive!;
            bool isEx = EvaluateExAscension(entry.PassiveIndex, entry.IsEx,
                out float exBurst, out float exFlash, out float exAmbient, out float exTime);
            SectionTab(dl, origin, "EX Stat Bonus", P(987, 0).X, s, isEx ? "EX Active" : "");
            if (isEx)
            {
                var barP = P(0, 34);
                var barQ = P(987, 78);
                float barEnergy = Math.Max(exBurst, exAmbient);
                dl.AddRectFilledMultiColor(barP, barQ,
                    Fade(Amber95, 0.34f + 0.30f * exBurst),
                    Fade(Amber87, 0.14f + 0.34f * exBurst),
                    Fade(Amber87, 0.14f + 0.34f * exBurst),
                    Fade(Amber95, 0.34f + 0.30f * exBurst));
                dl.AddRectFilled(barP, new Vector2(barP.X + 4 * s, barQ.Y), Fade(GoldBright, 0.80f + 0.20f * barEnergy), 2 * s);
                dl.AddRect(barP, barQ, Fade(GoldBright, 0.55f + 0.45f * exBurst), 2 * s, ImDrawFlags.None, (1.2f + 1.0f * exBurst) * s);
                if (exBurst > 0.02f && exTime < 0.85f)
                {
                    float st = exTime / 0.85f;
                    float band = 120 * s;
                    var peak = new Vector2(float.Lerp(barP.X - band, barQ.X + band, st), barP.Y);
                    var foot = peak + new Vector2(-24 * s, barQ.Y - barP.Y);
                    var dx = new Vector2(band, 0);
                    uint hot = Fade(White, 0.65f * exBurst);
                    uint clear = Fade(White, 0f);
                    dl.PushClipRect(barP, barQ, true);
                    QuadGradient(dl, peak - dx, peak, foot, foot - dx, clear, hot, hot, clear);
                    QuadGradient(dl, peak, peak + dx, foot + dx, foot, hot, clear, clear, hot);
                    dl.PopClipRect();
                }
                DrawSparkle(dl, P(966, 56), (7 + 6 * exBurst) * s, Fade(Ivory, 0.72f + 0.28f * exBurst));
            }
            TextBold(dl, _body, Font.Head24 * s, P(14, 41), isEx ? InkGold : InkCyan, entry.ExStatStep, 0.6f * s);
            DrawKeystoneCard(dl, P(0, 88), P(987, 292), s, entry.KeystoneName, _details ? RolanCatalog.GetKeystoneByIndex(entry.PassiveIndex).Details : entry.KeystoneDescription,
                isEx, exBurst, exFlash, exAmbient, exTime);
            if (shop.GoodwillAvailable)
            {
                DrawForgeButton(dl, P(0, 355), P(467, 424), s, new(ForgeTarget.Goodwill), "Goodwill   ·   +1 rank free", !entry.IsMaxed);
                prompts.Add(new(["R", "(Y)"], "Goodwill", !entry.IsMaxed));
            }
            action = $"Raise to EX  ({VoucherPrice(shop.ExCostVouchers)})";
            canAct = entry.CanPromoteEx;
            reason = entry.ExBlockReason;
        }
        else
        {
            var entry = passive!;
            SectionTab(dl, origin, "Substat Slots", P(987, 0).X, s, "Lock up to two slots");
            for (int i = 0; i < RolanCatalog.SubstatSlotsPerPassive; i++)
            {
                var roll = entry.Substats.ElementAtOrDefault(i);
                float y = 48 + 79 * i;
                var a = P(0, y);
                var b = P(987, y + 71);
                bool sel = _rolanSlot == i;
                ForgeRegion(a, b, new(ForgeTarget.Slot, i));
                if (sel) SelectionBar(dl, a, b, s);
                else FrostRow(dl, a, b);
                Text(dl, _body, Font.Body * s, P(23, y + 25), sel ? CyanBright : InkSoft, $"0{i + 1}");
                int from = dl.VtxBuffer.Size;
                DrawAffix(dl, P(77, y + 35), 650 * s, s, roll, sel, false);
                if (!roll.Locked && roll.Value > 0)
                {
                    WarpVertices(dl, from, P(77, y + 35), GainPop(settled, 0.08f), 1f);
                    DrawGainLight(dl, a, b, s, settled, gold: false);
                }
                bool canLock = CanLock(entry, i);
                if (roll.Locked) dl.AddLine(a + new Vector2(5 * s, 5 * s), new(a.X + 5 * s, b.Y - 5 * s), sel ? GoldBright : InkGold, 3 * s);
                string label = roll.Locked ? "Locked   ·   Unlock" : canLock ? "Lock slot" : roll.Value > 0 ? "Two locks at most" : "";
                AlignRight(dl, _body, Font.Value * s, P(953, y + 23), roll.Locked ? (sel ? Ivory : InkGold) : canLock ? (sel ? HudText : InkCyan) : sel ? HudSoft : InkSoft, label);
            }
            Text(dl, _body, Font.Value * s, P(8, 300), InkSoft, shop.RollLimit == 0 ? "Locked effects carry over to the new roll." :
                $"Cost per roll:   {VoucherPriceLower(RolanCatalog.SubstatRollCost(0))}   ·   with 1 lock, {VoucherPriceLower(RolanCatalog.SubstatRollCost(1))}   ·   with 2 locks, {VoucherPriceLower(RolanCatalog.SubstatRollCost(2))}");
            prompts.Add(new(["<", ">", "(LeftRight)"], "Slot"));
            prompts.Add(new(["X", "(X)"], "Lock / Unlock", CanLock(entry, _rolanSlot)));
            action = $"Roll Substats  ({VoucherPrice(entry.RerollCostVouchers)})";
            canAct = entry.CanRollSubstats;
            reason = entry.SubstatBlockReason;
        }
        if (ForgeHasDetails) prompts.Add(DetailsPrompt);
        bool goodwill = shop.GoodwillAvailable && _rolanTab == 0;
        if (goodwill && reason != null) AlignRight(dl, _body, Font.Body * s, P(980, 312), InkSoft, reason);
        if (!goodwill)
        {
            if (_rolanTab != 1)
                Text(dl, _body, Font.Value * s, P(9, 316), InkSoft, _rolanTab == 0 ? "Adds the bonus and the Keystone above. Lasts for this run."
                    : "You see the new augment first, then choose which one to keep.");
            string info = reason ?? (_rolanTab == 1 ? "You choose after you see the roll." : "");
            Text(dl, _body, Font.Lead * s, P(9, 378), canAct ? InkSoft : InkRed, FitText(_body, Font.Lead * s, info, 468 * s));
        }
        DrawForgeButton(dl, P(489, 355), P(987, 424), s, new(ForgeTarget.Primary), action, canAct, canAct);
        prompts.Add(new(["Enter", "(A)"], _rolanTab == 0 ? "Raise to EX" : "Roll", canAct));
    }

    private void DrawAffix(ImDrawListPtr dl, Vector2 left, float w, float s, RolanSubstatRoll roll, bool selected, bool compact, RollMoment? moment = null)
    {
        if (roll.Value <= 0)
        {
            Text(dl, _body, Font.Value * s, left - new Vector2(0, 11 * s), selected ? HudText : InkSoft, "Empty slot");
            return;
        }
        int from = dl.VtxBuffer.Size;
        GradeBadge(dl, left + new Vector2(31 * s, 0), roll.Tier, s);
        PopBadge(dl, from, left + new Vector2(31 * s, 0), moment);
        from = dl.VtxBuffer.Size;
        var def = RolanCatalog.GetSubstat(roll.Kind);
        var value = RolanCatalog.FormatSubstatValue(roll.Kind, roll.Value);
        float fs = (compact ? Font.Value : Font.Lead) * s;
        var y = left.Y - fs * 0.54f;
        Text(dl, _body, fs, new(left.X + 77 * s, y), selected ? HudText : Ink, compact ? def.ShortLabel : def.Name);
        AlignRight(dl, _body, fs, new(left.X + w - 42 * s, y), selected ? Ivory : InkCyan, value);
        if (roll.Locked)
        {
            var c = left + new Vector2(w - 15 * s, 0);
            if (_ui?.Fit(dl, "cmn_win_lock01", c - new Vector2(15 * s), c + new Vector2(15 * s), selected ? Ivory : GoldDeep) != true)
                DrawDiamond(dl, c, 6 * s, 9 * s, Gold);
        }
        PopText(dl, from, left + new Vector2(77 * s, 0), moment);
    }

    // The badge carries the full pop; the words only lean into it, so they stay readable.
    private static void PopBadge(ImDrawListPtr dl, int from, Vector2 pivot, RollMoment? moment)
    {
        if (moment is { } m) WarpVertices(dl, from, pivot, m.Pop((0.55f + 0.85f * m.Strength) * m.Power), m.Alpha);
    }

    private static void PopText(ImDrawListPtr dl, int from, Vector2 pivot, RollMoment? moment)
    {
        if (moment is { } m) WarpVertices(dl, from, pivot, m.Pop((0.06f + 0.14f * m.Strength) * m.Power), m.Alpha);
    }

    private void DrawAugment(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, RolanSpellModRoll? roll, float coeff, RollMoment? moment = null)
    {
        ForgeCardChrome(dl, p, q, s, false);
        if (moment is { } reveal)
        {
            ForgeReveal(dl, p, q, s, reveal);
            if (!reveal.Shown) return;
        }
        var def = roll is { } r ? RolanCatalog.GetSpellMod(r.Kind) : null;
        int from = dl.VtxBuffer.Size;
        if (def is not null) GradeBadge(dl, p + new Vector2(57, 42) * s, roll!.Value.Tier, s);
        PopBadge(dl, from, p + new Vector2(57, 42) * s, moment);
        from = dl.VtxBuffer.Size;
        TextBold(dl, _body, Font.Head24 * s, p + new Vector2(def is null ? 26 : 104, 28) * s, Ink, ModName(roll), s * 0.6f);
        HexTag(dl, p + new Vector2(26, 66) * s, def?.TriggerLabel.ToUpperInvariant() ?? "EMPTY",
            s, InkCyan, Sapphire, CyanBright, Ivory);
        Paragraph(dl, _body, (_details ? Font.Value : Font.Lead) * s, p + new Vector2(26, 100) * s, q.X - p.X - 52 * s,
            Ink, RolanCatalog.FormatSpellModSummary(roll, coeff), 1.18f, 5);
        if (_details && def is not null)
        {
            string details = RolanCatalog.SpellModDetails(roll, coeff);
            float fs = Font.Label * s, w = q.X - p.X - 52 * s;
            float h = Math.Min(4, Wrap(_body, fs, details, w).Count) * fs * 1.2f;
            DrawChevronRule(dl, p.X + 24 * s, q.X - 24 * s, q.Y - h - 26 * s, Fade(InkFaint, 0.55f), s);
            Paragraph(dl, _body, fs, new(p.X + 26 * s, q.Y - h - 15 * s), w, InkSoft, details, 1.2f, 4);
        }
        PopText(dl, from, p + new Vector2(26, 100) * s, moment);
    }

    private enum ForgeDelta { Locked, Same, Fresh, Changed, HigherTier, LowerTier }

    private static ForgeDelta ForgeDiff(RolanSubstatRoll before, RolanSubstatRoll after)
    {
        if (before.Locked && after.Kind == before.Kind && after.Value == before.Value && after.Tier == before.Tier)
            return ForgeDelta.Locked;
        if (before.Value <= 0 && after.Value > 0) return ForgeDelta.Fresh;
        if (before == after) return ForgeDelta.Same;
        return CompareForgeTier(before.Tier, after.Tier);
    }

    private static ForgeDelta CompareForgeTier(RolanTier before, RolanTier after) =>
        after > before ? ForgeDelta.HigherTier : after < before ? ForgeDelta.LowerTier : ForgeDelta.Changed;

    private static ForgeDelta ForgeDiff(RolanSpellModRoll? before, RolanSpellModRoll after) =>
        before is not { Kind: not RolanSpellModKind.None } old ? ForgeDelta.Fresh
        : old == after ? ForgeDelta.Same : CompareForgeTier(old.Tier, after.Tier);

    private static string DeltaLabel(ForgeDelta delta) => delta switch
    {
        ForgeDelta.Locked => "LOCKED", ForgeDelta.Same => "NO CHANGE", ForgeDelta.Fresh => "NEW BONUS",
        ForgeDelta.HigherTier => "HIGHER GRADE", ForgeDelta.LowerTier => "LOWER GRADE", _ => "SAME GRADE, NEW EFFECT"
    };

    private static uint DeltaInk(ForgeDelta delta) => delta switch
    {
        ForgeDelta.HigherTier or ForgeDelta.Locked => InkGold,
        ForgeDelta.Same or ForgeDelta.LowerTier => InkSoft, _ => InkCyan
    };

    private void ForgeDiffMarker(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, ForgeDelta delta, bool tall, RolanTier? oldTier, RolanTier newTier)
    {
        bool quiet = delta is ForgeDelta.Same or ForgeDelta.Locked;
        uint tone = DeltaInk(delta);
        float sy = tall ? q.Y + 12 * s : q.Y - 23 * s, x = p.X + 26 * s;
        if (PreviewForgeInlineDiff)
        {
            string grades = oldTier is { } old && old != newTier
                ? $"{RolanCatalog.TierLabel(old)} > {RolanCatalog.TierLabel(newTier)}   /   " : "";
            TextSpaced(dl, _small, Font.Caption * s, new(x, sy), tone, grades + DeltaLabel(delta), 0.9f * s);
            return;
        }
        if (!quiet)
        {
            uint rim = delta == ForgeDelta.HigherTier ? Gold : delta == ForgeDelta.LowerTier ? Fade(InkSoft, 0.6f) : Fade(InkCyan, 0.72f);
            dl.AddRect(p + new Vector2(3 * s), q - new Vector2(3 * s), rim, 0, ImDrawFlags.None, 1.25f * s);
            dl.AddLine(new(p.X + 5 * s, p.Y + 7 * s), new(p.X + 5 * s, q.Y - 7 * s), rim, 3 * s);
        }
        if (tall) return; // one card: the verdict line says it
        if (delta == ForgeDelta.HigherTier || delta == ForgeDelta.LowerTier)
        {
            var c = new Vector2(x + 4 * s, sy + 7 * s);
            float f = delta == ForgeDelta.HigherTier ? 1 : -1;
            dl.AddTriangleFilled(c + new Vector2(0, -4 * f) * s, c + new Vector2(-4, 3 * f) * s, c + new Vector2(4, 3 * f) * s, tone);
            x += 14 * s;
        }
        else if (delta == ForgeDelta.Locked)
        {
            var c = new Vector2(x + 6 * s, sy + 8 * s);
            if (_ui?.Fit(dl, "cmn_win_lock01", c - new Vector2(8 * s), c + new Vector2(8 * s), InkGold) != true)
                DrawDiamond(dl, c, 4 * s, 5 * s, InkGold);
            x += 18 * s;
        }
        string was = oldTier is { } before && before != newTier ? $"   {RolanCatalog.TierLabel(before)} > {RolanCatalog.TierLabel(newTier)}" : "";
        TextSpaced(dl, _small, Font.Caption * s, new(x, sy), tone, DeltaLabel(delta) + was, 1.1f * s);
    }

    /// <summary>One plain line above the buttons: is the new roll better?</summary>
    private static (string Text, uint Ink) ForgeVerdict(RolanShopState shop, float coeff)
    {
        if (shop.PendingSpellModRoll is { } aug)
        {
            var now = aug.CandidateMod;
            if (aug.CurrentMod is not { Kind: not RolanSpellModKind.None } old) return ("Nothing is equipped here yet, so any augment is a gain.", InkCyan);
            if (old == now) return ("The same augment at the same grade.", InkSoft);
            string grades = $"{RolanCatalog.TierLabel(old.Tier)} > {RolanCatalog.TierLabel(now.Tier)}";
            if (old.Kind == now.Kind && RolanCatalog.GetSpellMod(now.Kind) is { } def)
                return ($"The same effect, {(now.PrimaryValue > old.PrimaryValue ? "stronger" : "weaker")}: " +
                    $"{RolanCatalog.ShownValue(def, old.PrimaryValue, coeff):0.#}% > {RolanCatalog.ShownValue(def, now.PrimaryValue, coeff):0.#}%", now.PrimaryValue > old.PrimaryValue ? InkGold : InkSoft);
            return now.Tier > old.Tier ? ($"A different effect at a higher grade ({grades}).", InkGold)
                : now.Tier < old.Tier ? ($"A different effect at a lower grade ({grades}).", InkSoft)
                : ("A different effect at the same grade.", InkCyan);
        }
        if (shop.PendingSubstatRoll is not { } sub) return ("", InkSoft);
        int better = 0, worse = 0, even = 0, locked = 0;
        for (int i = 0; i < RolanCatalog.SubstatSlotsPerPassive; i++)
            switch (ForgeDiff(sub.CurrentSlots.ElementAtOrDefault(i), sub.CandidateSlots.ElementAtOrDefault(i)))
            {
                case ForgeDelta.HigherTier or ForgeDelta.Fresh: better++; break;
                case ForgeDelta.LowerTier: worse++; break;
                case ForgeDelta.Locked: locked++; break;
                default: even++; break;
            }
        var parts = new List<string>(4);
        if (better > 0) parts.Add($"{better} better");
        if (worse > 0) parts.Add($"{worse} worse");
        if (even > 0) parts.Add($"{even} even");
        if (locked > 0) parts.Add($"{locked} locked");
        return ("New roll by grade:   " + string.Join("   ·   ", parts), better > worse ? InkGold : better < worse ? InkSoft : InkCyan);
    }

    private bool ForgeHasDetails => _rolanTab != 1;

    /// <summary>One card or row of a roll. <c>Since</c> counts from its own hit: negative while the light gathers.</summary>
    private readonly record struct RollMoment(RollRevealPlan Plan, RolanTier Grade, float Since, float Impact, bool Hero)
    {
        public bool Shown => Since >= -PopLead;
        public float Approach => Math.Clamp(1 + Since / Impact, 0, 1);
        public float Strength => (int)Grade / 5f;
        public float Power => (Plan.Intensity switch { RevealIntensity.Restrained => 0.62f, RevealIntensity.Strong => 1f, _ => Plan.Skipped ? 1f : 1.3f })
            * (Hero ? 1f : 0.6f);
        /// <summary>The sigil shop's pop: 0.2 &gt; 0.8 &gt; 1.2 &gt; 1.0 over 0.13 s, softened by <paramref name="amount"/>.</summary>
        public float Pop(float amount)
        {
            float size = Since < -0.017f ? float.Lerp(0.2f, 0.8f, (Since + PopLead) / 0.016f)
                : Since < 0.033f ? float.Lerp(0.8f, 1.2f, (Since + 0.017f) / 0.05f)
                : Since < 0.1f ? float.Lerp(1.2f, 1f, (Since - 0.033f) / 0.067f) : 1f;
            return 1 + (size - 1) * amount;
        }
        public float Alpha => Math.Clamp((Since + PopLead) / 0.067f, 0, 1);
        private const float PopLead = 0.033f;
    }

    private RollMoment ForgeMoment(RollRevealPlan plan, RolanTier grade, float elapsed, float impact) =>
        new(plan, grade, elapsed - impact, Math.Max(0.05f, impact), impact >= plan.Impact && grade == plan.Grade);

    // Scale and fade everything drawn since `from`, so a finished card can pop as one piece.
    private static unsafe void WarpVertices(ImDrawListPtr dl, int from, Vector2 pivot, float scale, float alpha, Vector2 shift = default)
    {
        if (scale == 1f && alpha >= 1f && shift == default) return;
        var v = (ImDrawVert*)dl.VtxBuffer.Data;
        for (int i = from; i < dl.VtxBuffer.Size; i++)
        {
            v[i].pos = pivot + (v[i].pos - pivot) * scale + shift;
            v[i].col = Fade(v[i].col, alpha);
        }
    }

    private static (uint Light, uint Edge, int Sparks, int Rings, int Rays) ForgeLight(RolanTier grade) => grade switch
    {
        RolanTier.B => (Green73, Green92, 6, 0, 0),
        RolanTier.A => (Blue66b, Sky91, 10, 1, 0),
        RolanTier.S => (Violet63, Amber89, 16, 1, 12),
        RolanTier.SPlus => (Rose61, Cream95c, 24, 2, 18),
        RolanTier.SPlusPlus => (Amber82, Amber97, 36, 3, 26),
        _ => (Sky76, Teal92, 4, 0, 0)
    };

    /// <summary>How far the rest of the shop steps back while a rare roll gathers. The sigil shop dims to 0.6.</summary>
    private static float ForgeDim(RollRevealPlan plan, float elapsed)
    {
        float peak = plan.Skipped || plan.Intensity == RevealIntensity.Restrained || plan.Grade < RolanTier.S ? 0
            : (plan.Intensity == RevealIntensity.Strong ? 0.18f : 0.40f) + 0.10f * (plan.Grade - RolanTier.S);
        if (peak <= 0) return 0;
        float rise = Math.Clamp((elapsed / plan.Impact - 0.35f) / 0.5f, 0, 1);
        float fall = Math.Clamp((elapsed - plan.Impact - 0.10f) / 0.40f, 0, 1);
        return peak * rise * rise * (3 - 2 * rise) * (1 - fall);
    }

    // Light gathers, neutral at first. Only a rare grade lets its colour show before the hit, so a low
    // roll never pretends to be a win.
    private void ForgeGather(ImDrawListPtr dl, Vector2 c, float radius, float s, RollMoment m, uint light)
    {
        float a = m.Approach, power = m.Power;
        float late = m.Plan.Intensity == RevealIntensity.Restrained || m.Grade < RolanTier.S ? 0 : Math.Clamp((a - 0.55f) / 0.4f, 0, 1);
        uint tone = Lerp(Sky86, light, late);
        Glow(dl, c, radius * (0.35f + 0.75f * a), Fade(tone, (0.16f + 0.50f * a * a) * Math.Min(1, power)));
        float ring = radius * (1.55f - 1.15f * a * a);
        _ui?.Fit(dl, "shop_gene_circle02_add", c - new Vector2(ring), c + new Vector2(ring), Fade(tone, 0.65f * a * Math.Min(1, power)));
        int streaks = (int)(10 * power);
        for (int i = 0; i < streaks; i++)
        {
            float travel = (i * 0.618034f % 1 + a * (1.1f + 0.5f * a)) % 1;
            float angle = i * 2.39996f;
            var dir = new Vector2(MathF.Cos(angle) * 1.7f, MathF.Sin(angle));
            var head = c + dir * radius * (1.35f - 1.25f * travel);
            float glow = a * MathF.Sin(travel * MathF.PI);
            var tail = head + dir * radius * 0.16f * (0.4f + a);
            var side = Vector2.Normalize(new Vector2(-dir.Y, dir.X)) * 1.6f * s;
            TriangleGradient(dl, head - side, head + side, tail, Fade(Ivory, glow), Fade(Ivory, glow), Fade(tone, 0));
            DrawSparkle(dl, head, (1.8f + 1.6f * a) * s, Fade(tone, glow), 0.5f);
        }
    }

    // Render between frost and text. Locked slots never present as newly won rolls.
    private void ForgeReveal(ImDrawListPtr dl, Vector2 p, Vector2 q, float s, RollMoment m)
    {
        var (light, edge, sparks, rings, rays) = ForgeLight(m.Grade);
        bool rare = m.Grade >= RolanTier.S, jackpot = m.Grade == RolanTier.SPlusPlus;
        bool restrained = m.Plan.Intensity == RevealIntensity.Restrained, maximum = m.Plan is { Intensity: RevealIntensity.Maximum, Skipped: false };
        float strength = m.Strength, power = m.Power;
        if (restrained) (sparks, rings, rays) = (sparks / 2, Math.Min(1, rings), rays / 2);
        else if (maximum) (sparks, rings, rays) = (sparks * 3 / 2, rare ? rings + 1 : rings, rays * 4 / 3);
        float w = q.X - p.X, h = q.Y - p.Y;
        bool compact = h < 120 * s;
        var c = p + new Vector2(w * (compact ? 0.62f : 0.80f), h * (compact ? 0.52f : 0.58f));
        float radius = Math.Min(w * 0.30f, h * 0.61f) * (0.58f + strength * 0.42f);
        var white = White;
        uint metal = m.Grade == RolanTier.S || jackpot ? GoldBright : edge;
        var rim = new Vector2(2 * s);
        if (m.Since < 0)
        {
            dl.PushClipRect(p - rim, q + rim, true);
            ForgeGather(dl, c, Math.Min(w * 0.30f, h * 0.61f), s, m, light);
            dl.PopClipRect();
        }
        float since = Math.Max(0, m.Since);
        float attack = m.Since < 0 ? 0 : 0.55f + 0.45f * EaseOutCubic(since / 0.12f);
        float fall = Math.Clamp(since / ((0.42f + 0.46f * strength) * (restrained ? 0.8f : maximum ? 1.2f : 1f)), 0, 1);
        float burst = attack * (1 - fall * fall * (3 - 2 * fall)) * Math.Min(1, power);
        float pulse = 0.5f + 0.5f * MathF.Sin(_animTime * 3.8f);
        float ambient = rare ? (0.13f + 0.11f * pulse) * attack : 0;
        float energy = Math.Max(burst, ambient);
        // Relink's flash: up in 0.05 s, 0.4 at most, gone 0.1 s after the hit.
        float flash = m.Since < 0 ? Math.Clamp(1 + m.Since / 0.05f, 0, 1) : Math.Clamp(1 - since / 0.1f, 0, 1);
        flash *= 0.4f * (0.3f + 0.7f * strength) * Math.Min(1, power);
        if (flash > 0) dl.AddRectFilled(p, q, Fade(Ivory, flash));
        if (energy < 0.002f) return;

        bool escapes = m.Hero && (maximum && rare || !restrained && jackpot);
        if (escapes && burst > 0.002f)
            for (int i = 0; i < (maximum ? 2 : 1); i++)
            {
                float phase = Math.Clamp((since - 0.05f * i) / (0.30f + 0.1f * i), 0, 1);
                float r = radius * (0.9f + 2.5f * MathF.Sqrt(phase));
                _ui?.Fit(dl, "shop_gene_circle01_add", c - new Vector2(r), c + new Vector2(r), Fade(i == 0 ? edge : light, 0.45f * (1 - phase)));
            }
        dl.PushClipRect(p - rim, q + rim, true);
        try
        {
            // A saturated penumbra keeps the additive ivory core visible over bright frost.
            uint shade = Fade(GradeColor(m.Grade), energy * (0.23f + 0.19f * strength));
            dl.AddRectFilledMultiColor(p, q, Fade(shade, 0.28f), shade, shade, Fade(shade, 0.18f));
            Glow(dl, c, radius * 1.65f, Fade(light, energy * 0.86f));
            Glow(dl, c, radius * 0.84f, Fade(edge, energy));
            if (burst > 0.002f)
            {
                for (int i = 0; i < rays; i++)
                {
                    float angle = i * MathF.Tau / rays + since * 0.56f;
                    var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    float length = radius * (1.1f + (i * 7 % 11) * 0.11f) * attack;
                    var tip = c + dir * length;
                    var wing = new Vector2(-dir.Y, dir.X) * length * (i % 3 == 0 ? 0.083f : 0.024f);
                    uint beam = i % 2 == 0 ? white : jackpot && i % 5 == 0 ? CyanBright : metal;
                    TriangleGradient(dl, c, tip - wing, tip + wing, Fade(beam, burst), Fade(beam, 0), Fade(beam, 0));
                }
                for (int i = 0; i < rings; i++)
                {
                    float phase = Math.Clamp((since - 0.05f * i) / (0.30f + 0.06f * i), 0, 1);
                    if (phase is <= 0 or >= 1) continue;
                    float r = radius * (0.3f + 1.4f * MathF.Sqrt(phase));
                    uint ring = Fade(i % 2 == 0 ? white : metal, burst * (1 - phase));
                    _ui?.Fit(dl, "shop_gene_circle01_add", c - new Vector2(r), c + new Vector2(r), ring);
                    dl.AddCircle(c, r * 0.86f, ring, 64, s * (1.7f - phase));
                }
                if (m.Grade >= RolanTier.A)
                {
                    var ext = new Vector2(radius * 1.35f);
                    _ui?.Fit(dl, "shop_gene_flare01_add", c - ext, c + ext, Fade(edge, burst));
                }
                if (rare)
                {
                    var ext = new Vector2(radius * 0.91f);
                    _ui?.Fit(dl, "cmn_win_effect02_add", c - ext, c + ext, Fade(white, burst));
                }
                Glow(dl, c, radius * 0.52f, Fade(white, burst));
                DrawSparkle(dl, c, radius * 0.60f * burst, Fade(white, burst));
            }

            // Split specular bands into two gradient halves. Rare cards repeat a soft glint.
            void Sweep(float t, float opacity, float band)
            {
                if (t is <= 0 or >= 1) return;
                float slant = h * 0.54f;
                var peak = new Vector2(float.Lerp(p.X - band, q.X + slant + band, t), p.Y);
                var foot = peak + new Vector2(-slant, h);
                var dx = new Vector2(band, 0);
                uint hot = Fade(white, opacity), clear = Fade(white, 0);
                QuadGradient(dl, peak - dx, peak, foot, foot - dx, clear, hot, hot, clear);
                QuadGradient(dl, peak, peak + dx, foot + dx, foot, hot, clear, clear, hot);
            }
            const float firstSweep = 0.42f;
            bool first = since < firstSweep;
            float sweep = first ? since / firstSweep : (since - firstSweep) / 2.8f % 1 * 2;
            Sweep(sweep, first ? 0.26f * burst : ambient, w * 0.11f); // faint: a stronger band reads as a second flash
            if (jackpot) Sweep(sweep - 0.115f, first ? 0.34f * burst : ambient, w * 0.035f);

            // Stable phases keep the same stars moving out from the bloom on every frame.
            for (int i = 0; i < sparks; i++)
            {
                float phase = i * 2.39996f;
                float spread = 0.28f + (i * 13 % 19) / 24f;
                float twinkle = 0.5f + 0.5f * MathF.Sin(phase + since * 9 + _animTime * 1.6f);
                var pos = c + new Vector2(MathF.Cos(phase) * (i % 2 == 0 ? w * 0.58f : w * 0.33f),
                    MathF.Sin(phase) * h * 0.52f) * spread * (0.2f + 0.85f * attack + 0.16f * fall);
                pos = Vector2.Clamp(pos, p + new Vector2(6 * s), q - new Vector2(6 * s));
                float r = (2.6f + (i % 5) * 1.25f) * s * (0.7f + strength * 0.65f) * (0.64f + 0.66f * twinkle);
                uint tint = i % 2 == 0 ? metal : white;
                Glow(dl, pos, r * 1.9f, Fade(light, energy * 0.82f), 10);
                DrawSparkle(dl, pos, r, Fade(tint, Math.Min(1, energy * (0.65f + twinkle))), 0.65f);
            }
            float border = Math.Min(1, energy + ambient * 1.8f);
            dl.AddRect(p, q, Fade(light, border), 3 * s, ImDrawFlags.None, (2 + strength * 2) * s);
            if (m.Grade >= RolanTier.A)
                dl.AddRect(p + rim, q - rim, Fade(metal, border), 2 * s, ImDrawFlags.None, 2 * s);
            if (jackpot)
                dl.AddRect(p + rim * 3, q - rim * 3, Fade(Ivory, border), 2 * s, ImDrawFlags.None, 1.6f * s);
        }
        finally { dl.PopClipRect(); }

        if (!rare) return;
        float flare = (6 + 8 * strength) * s * energy;
        DrawSparkle(dl, p + rim, flare, Ivory);
        DrawSparkle(dl, q - rim, flare, Ivory);
        DrawSparkle(dl, new(q.X - rim.X, p.Y + rim.Y), flare * 0.78f, metal);
        DrawSparkle(dl, new(p.X + rim.X, q.Y - rim.Y), flare * 0.78f, metal);
    }

    private void DrawForgeComparison(ImDrawListPtr dl, Vector2 origin, float s, RolanShopState shop, float coeff)
    {
        float reveal = Math.Clamp(shop.ShopRollRevealProgress, 0f, 1f);
        _rolanPostRevealElapsed = reveal < 1 ? 0 : PreviewForgePostRevealSeconds ??
            _rolanPostRevealElapsed + Math.Min(0.1f, ImGui.GetIO().DeltaTime);
        var plan = shop.ShopRollReveal ?? RollRevealPlan.For(shop.PendingSpellModRoll?.CandidateMod.Tier
            ?? RollRevealPlan.BestGrade(shop.PendingSubstatRoll?.CandidateSlots), RollRevealPlan.Selected);
        float elapsed = reveal * plan.UnlockAt + _rolanPostRevealElapsed;
        int rolledFrom = 0;
        for (int i = 0; i < 2; i++)
        {
            if (i == 1)
            {
                if (ForgeDim(plan, elapsed) is > 0 and var dim)
                    dl.AddRectFilled(Vector2.Zero, ImGui.GetIO().DisplaySize, Fade(Navy12, dim));
                rolledFrom = dl.VtxBuffer.Size;
            }
            bool keep = i == 0, selected = i == _rolanCompare;
            Vector2 P(float x, float y) => origin + new Vector2(x + i * 508, y) * s;
            SectionTab(dl, P(0, 0), keep ? "Current" : "New Roll", P(479, 0).X, s, keep ? "Equipped now" : "Not equipped yet");
            if (shop.PendingSubstatRoll is { } sub)
            {
                for (int j = 0; j < RolanCatalog.SubstatSlotsPerPassive; j++)
                {
                    var old = sub.CurrentSlots.ElementAtOrDefault(j);
                    var candidate = sub.CandidateSlots.ElementAtOrDefault(j);
                    var delta = ForgeDiff(old, candidate);
                    var roll = keep ? old : candidate;
                    var y = 49 + 92 * j;
                    var p = P(0, y); var q = P(479, y + 83);
                    FrostRow(dl, p, q);
                    RollMoment? moment = keep || delta == ForgeDelta.Locked || roll.Value <= 0 ? null
                        : ForgeMoment(plan, roll.Tier, elapsed, plan.RowImpact(sub.CandidateSlots, j));
                    if (moment is { } row)
                    {
                        ForgeReveal(dl, p, q, s, row);
                        if (!row.Shown) continue;
                    }
                    DrawAffix(dl, P(24, y + (keep ? 41 : 32)), 432 * s, s, roll, false, true, moment);
                    if (!keep)
                    {
                        if (!PreviewForgeInlineDiff && delta is (ForgeDelta.Same or ForgeDelta.Locked))
                            dl.AddRectFilled(p + new Vector2(5 * s), q - new Vector2(5 * s), Tint(Slate95, 64));
                        ForgeDiffMarker(dl, p, q, s, delta, false, old.Value > 0 ? old.Tier : null, candidate.Tier);
                    }
                }
            }
            else if (shop.PendingSpellModRoll is { } spell)
            {
                var p = P(0, 49); var q = P(479, 307);
                var delta = ForgeDiff(spell.CurrentMod, spell.CandidateMod);
                RollMoment? moment = keep ? null : ForgeMoment(plan, spell.CandidateMod.Tier, elapsed, plan.Impact);
                DrawAugment(dl, p, q, s, keep ? spell.CurrentMod : spell.CandidateMod, coeff, moment);
                if (moment is { Shown: true })
                {
                    if (!PreviewForgeInlineDiff && delta == ForgeDelta.Same)
                        dl.AddRectFilled(p + new Vector2(5 * s), q - new Vector2(5 * s), Tint(Slate95, 64));
                    ForgeDiffMarker(dl, p, q, s, delta, true, spell.CurrentMod?.Tier, spell.CandidateMod.Tier);
                }
            }
            DrawForgeButton(dl, P(0, 350), P(479, 419), s, new(ForgeTarget.Compare, i),
                keep ? "Keep Old" : "Equip New", reveal >= 1f, selected);
        }
        if (elapsed >= plan.UnlockAt - 0.12f)
        {
            var (verdict, ink) = ForgeVerdict(shop, coeff);
            var mid = origin + new Vector2(493, shop.PendingSpellModRoll is null ? 322 : 329) * s;
            Center(dl, _body, Font.Value * s, mid, Fade(ink, Math.Clamp((elapsed - plan.UnlockAt + 0.12f) / 0.12f, 0, 1)), verdict);
        }
        // Maximum only: the new column recoils for a fifth of a second on S+ and S++.
        float after = elapsed - plan.Impact;
        if (plan is { Intensity: RevealIntensity.Maximum, Skipped: false, Grade: >= RolanTier.SPlus } && after is >= 0 and < 0.2f)
            WarpVertices(dl, rolledFrom, default, 1f, 1f,
                new Vector2(MathF.Sin(after * 95), MathF.Cos(after * 70)) * 4.5f * s * (1 - after / 0.2f));
    }
}
