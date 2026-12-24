using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Treasure chest ceremony (timeline in <see cref="TreasureRevealTiming"/>): the chest drops and trembles, the lid pops
/// in a burst of light, the prizes arc out one by one onto frosted cards, the gold counter rolls up, then a confirm bar
/// claims the rewards. Styled after Relink's reward moments: a dark blurred scene, soft white-gold and cyan light
/// (no full-screen rainbow), DIN titles on a ribbon, chrome italic numerals.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private void DrawTreasureCeremony(ImDrawListPtr draw, Vector2 size, float s, TreasureCeremony ceremony, bool drawPointer = true)
    {
        var elapsed = _treasureAnimElapsed;
        var tier = ceremony.Tier;
        int displayTier = ceremony.IsFakeout && ceremony.FakeoutCrackSeconds > 0f && elapsed < ceremony.FakeoutCrackSeconds
            ? ceremony.VisualShellTier
            : tier;
        var items = ceremony.Items;
        var midX = size.X * 0.5f;
        var burstStart = TreasureRevealTiming.BurstStart(tier);
        if (_treasureCues.NeedsPlan(ceremony.CeremonyId, elapsed)) _treasureCues.Start(ceremony.CeremonyId, CeremonyPlan.Chest(tier, items));
        PlayCeremonyCues(ref _treasureCues, elapsed);
        var lidOpen = TreasureRevealTiming.LidOpenFraction(elapsed, tier);
        var postBurst = MathF.Max(0f, elapsed - burstStart);
        var fadeIn = Math.Clamp(elapsed / 0.22f, 0f, 1f);
        var (light, lightBright) = TierLight(displayTier);

        MenuBackdrop(draw, size, fadeIn, dark: true);

        // Light rays from the chest that fade to nothing (stronger once the lid pops).
        var chestHome = new Vector2(midX, size.Y * 0.66f);
        var rayCount = tier >= 5 ? 28 : tier >= 3 ? 22 : 16;
        var spin = elapsed * (tier >= 5 ? 0.20f : 0.13f);
        var power = fadeIn * (0.10f + 0.22f * lidOpen + (postBurst > 0f ? 0.25f * MathF.Exp(-postBurst * 2.4f) : 0f));
        var len = MathF.Max(size.X, size.Y) * (0.55f + 0.15f * lidOpen);
        for (int i = 0; i < rayCount; i++)
        {
            var a = spin + i * (MathF.Tau / rayCount);
            var half = (MathF.Tau / rayCount) * (i % 2 == 0 ? 0.22f : 0.12f);
            var col = i % 3 == 0 ? White : i % 2 == 0 ? lightBright : light;
            var core = Fade(col, power * (i % 2 == 0 ? 0.9f : 0.6f));
            TriangleGradient(draw, chestHome,
                chestHome + new Vector2(MathF.Cos(a - half), MathF.Sin(a - half)) * len,
                chestHome + new Vector2(MathF.Cos(a + half), MathF.Sin(a + half)) * len,
                core, Fade(col, 0f), Fade(col, 0f));
        }
        Glow(draw, chestHome - new Vector2(0, 20f * s), (180f + 140f * lidOpen) * s, Fade(lightBright, fadeIn * (0.18f + 0.3f * lidOpen)), 40);

        if (postBurst > 0f && postBurst < 0.7f && !NativeChestBurst(draw, chestHome - new Vector2(0, 16f * s), postBurst, tier, s))
        {
            var sw = postBurst / 0.7f;
            var inv = 1f - sw;
            var ringR = (40f + sw * (tier >= 5 ? 460f : tier >= 3 ? 380f : 300f)) * s;
            draw.AddCircle(chestHome - new Vector2(0, 16f * s), ringR, Fade(lightBright, inv * 0.85f), 64, (5f * inv + 1f) * s);
            Glow(draw, chestHome - new Vector2(0, 16f * s), ringR * 0.55f, Fade(Cream99, inv * inv * 0.55f), 32);
        }

        // Title ribbon.
        var hasPotion = items.Any(it => it.IsHealing);
        var title = displayTier >= 5 ? "GRAND TREASURE" : displayTier >= 3 ? "TRIPLE TREASURE" : "TREASURE";
        var subtitle = displayTier >= 3
            ? $"{items.Length} rewards"
            : hasPotion
                ? (ceremony.OpensDraftAfter ? "A blessing & green potion await" : "Skyfarer's spoils & green potion")
                : ceremony.OpensDraftAfter ? "A blessing awaits" : "Skyfarer's spoils";
        var titleY = 86f * s;
        var tsz = Font.Title40 * s;
        var tw = MeasureSpaced(_title, tsz, title, 4f * s);
        FadePlate(draw, new Vector2(midX - tw * 0.5f - 160f * s, titleY - 12f * s), new Vector2(midX + tw * 0.5f + 160f * s, titleY + 56f * s), Fade(Tint(Navy18, 170), fadeIn), 0.3f, 0.3f, 0f);
        TextSpaced(draw, _title, tsz, new Vector2(midX - tw * 0.5f, titleY), Fade(displayTier >= 3 ? GoldBright : HudText, fadeIn), title, 4f * s, Fade(HudShadow, fadeIn));
        DrawOrnateRule(draw, new Vector2(midX - tw * 0.5f - 120f * s, titleY + 54f * s), new Vector2(midX + tw * 0.5f + 120f * s, titleY + 54f * s), Fade(Gold, fadeIn), 1.4f * s, s);
        var stw = MeasureSpaced(_small, Font.Caption * s, subtitle.ToUpperInvariant(), 2.4f * s);
        TextSpaced(draw, _small, Font.Caption * s, new Vector2(midX - stw * 0.5f, titleY + 64f * s), Fade(light, fadeIn), subtitle.ToUpperInvariant(), 2.4f * s);

        if (postBurst > 0f)
            DrawTreasureCoins(draw, chestHome - new Vector2(0, 26f * s), postBurst, tier, s, ceremony.CeremonyId);

        DrawChest(draw, chestHome, elapsed, lidOpen, tier, displayTier, s);

        // Fake-out crack: the honest lower-tier shell splits open with a gold/cyan seam burst before the real tier shows.
        float crackAt = ceremony.IsFakeout ? ceremony.FakeoutCrackSeconds : 0f;
        if (crackAt > 0f && elapsed >= crackAt && elapsed < crackAt + 0.45f)
        {
            var ct = (elapsed - crackAt) / 0.45f;
            var inv = 1f - ct;
            var burstC = chestHome - new Vector2(0f, 14f * s);
            Glow(draw, burstC, (70f + 150f * ct) * s, Fade(Amber93, inv * 0.65f), 24);
            for (int k = 0; k < 10; k++)
            {
                var a = k * (MathF.Tau / 10f) + 0.35f;
                var inner = burstC + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.55f) * (26f + 18f * ct) * s;
                var outer = burstC + new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.55f) * (60f + 95f * ct) * s;
                var seamCol = k % 2 == 0 ? Amber93c : Sky88;
                draw.AddLine(inner, outer, Fade(seamCol, inv * 0.9f), (3.2f * inv + 1f) * s);
            }
            draw.AddCircle(burstC, (34f + 120f * ct) * s, Fade(Amber97, inv * 0.8f), 40, (3.5f * inv + 1f) * s);
            for (int k = 0; k < 8; k++)
            {
                var a = k * (MathF.Tau / 8f) + ct * 1.2f;
                var dist = (36f + 120f * ct) * s;
                var p = burstC + new Vector2(MathF.Cos(a) * dist, MathF.Sin(a) * dist * 0.65f);
                DrawSparkle(draw, p, (5f + 7f * inv) * s, k % 2 == 0 ? GoldBright : Sky91, 0.6f * inv);
            }
        }

        DrawTreasurePrizes(draw, size, chestHome - new Vector2(0, 36f * s), elapsed, tier, items, s);

        var plaqueY = chestHome.Y + 108f * s;
        var shownGold = TreasureRevealTiming.DisplayedGold(elapsed, tier, items.Length, ceremony.GoldAwarded);
        DrawTreasureGold(draw, midX, plaqueY, shownGold, ceremony.RerollsAdded, lidOpen, s);

        var claimReady = TreasureRevealTiming.IsClaimReady(elapsed, tier, items.Length);
        var canSkip = TreasureRevealTiming.CanSkip(elapsed, tier, items.Length);
        DrawTreasureClaim(draw, size, s, claimReady, canSkip, ceremony.OpensDraftAfter);

        if (drawPointer)
        {
            var mouse = ReadMouseInDisplaySpace(size);
            if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
                Pointer(draw, mouse, s, claimReady || canSkip ? 1f : 0.35f);
        }
    }

    private static (uint Light, uint Bright) TierLight(int tier) => tier >= 5
        ? (Sky88, Amber97)
        : tier >= 3 ? (Gold, GoldBright) : (Cyan, CyanBright);

    private void DrawChest(ImDrawListPtr dl, Vector2 home, float elapsed, float lidOpen, int tier, int visualTier, float s)
    {
        var dropT = Math.Clamp(elapsed / TreasureRevealTiming.DropDuration(tier), 0f, 1f);
        var dropY = (1f - EaseOutBack(dropT)) * -170f * s;
        var shake = TreasureRevealTiming.ShakeIntensity(elapsed, tier);
        var shakeX = shake > 0f ? MathF.Sin(elapsed * 58f) * 8f * shake * s : 0f;
        var shakeY = shake > 0f ? MathF.Cos(elapsed * 43f) * 3.5f * shake * s : 0f;
        var c = home + new Vector2(shakeX, dropY + shakeY);
        var w = 168f * s;
        var h = 92f * s;
        var hw = w * 0.5f;

        // Palette: silver-blue (1x), gold (3x), white-gold with cyan glints (5x).
        var (woodTop, woodBot, trim, trimHi, gem) = visualTier >= 5
            ? (Cream93, Cream71, Amber81, Amber97, Sky87)
            : visualTier >= 3
                ? (Red43b, Rose29, Amber81, GoldBright, Red70)
                : (Blue37, Blue27, Slate87b, HudText, Blue79);

        dl.AddEllipseFilled(home + new Vector2(0, h * 0.62f + 10f * s), new Vector2(hw * 1.15f, 14f * s), Tint(Navy12, 150), 0f, 28);
        Glow(dl, c, (110f + 50f * shake + 60f * lidOpen) * s, Fade(trimHi, 0.18f + 0.3f * shake + 0.3f * lidOpen), 32);

        // The game's own result-screen reward chest (closed, then lid and body pieces), drawn when its sprites are ready.
        if (DrawNativeChest(dl, c, c.Y + h * 0.62f, elapsed, lidOpen, visualTier, s))
        {
            if (shake > 0.1f)
                for (int k = 0; k < 4; k++)
                {
                    var a = elapsed * 6f + k * (MathF.Tau / 4f);
                    DrawSparkle(dl, c + new Vector2(MathF.Cos(a) * hw, MathF.Sin(a) * h * 0.5f), (6f + 8f * shake) * s, trimHi, 0.7f);
                }
            return;
        }

        var bodyTop = c.Y - h * 0.1f;
        var bodyBot = c.Y + h * 0.62f;
        var lidBase = bodyTop;

        // Open lid hinged back, with light pouring out of the chest.
        if (lidOpen > 0.01f)
        {
            var lift = lidOpen * 50f * s;
            var backMin = new Vector2(c.X - hw * 0.92f, lidBase - lift - 30f * s * lidOpen);
            var backMax = new Vector2(c.X + hw * 0.92f, lidBase - lift * 0.2f);
            dl.AddRectFilledMultiColor(backMin, backMax, woodBot, woodBot, Lerp(woodBot, Black, 0.4f), Lerp(woodBot, Black, 0.4f));
            dl.AddRect(backMin, backMax, trim, 8f * s, ImDrawFlags.RoundCornersTop, 2.2f * s);
            QuadGradient(dl, new Vector2(c.X - hw * 0.9f, lidBase + 8f * s), new Vector2(c.X + hw * 0.9f, lidBase + 8f * s),
                new Vector2(c.X + hw * 1.6f, lidBase - 260f * s * lidOpen), new Vector2(c.X - hw * 1.6f, lidBase - 260f * s * lidOpen),
                Fade(Cream99, 0.85f * lidOpen), Fade(Cream99, 0.85f * lidOpen), Fade(trimHi, 0f), Fade(trimHi, 0f));
            dl.AddRectFilled(new Vector2(c.X - hw * 0.9f, lidBase - 6f * s * lidOpen), new Vector2(c.X + hw * 0.9f, lidBase + 10f * s), Fade(Cream99, lidOpen));
        }

        // Body with planks, banding and corner plates.
        dl.AddRectFilledMultiColor(new Vector2(c.X - hw, bodyTop), new Vector2(c.X + hw, bodyBot), woodTop, woodTop, woodBot, woodBot);
        for (int i = 1; i < 3; i++)
        {
            var py = bodyTop + (bodyBot - bodyTop) * i / 3f;
            dl.AddLine(new Vector2(c.X - hw + 4f * s, py), new Vector2(c.X + hw - 4f * s, py), Fade(Black, 0.25f), 1f * s);
        }
        foreach (var bx in new[] { c.X - hw * 0.62f, c.X + hw * 0.62f })
        {
            dl.AddRectFilled(new Vector2(bx - 7f * s, bodyTop), new Vector2(bx + 7f * s, bodyBot), trim);
            dl.AddLine(new Vector2(bx - 3f * s, bodyTop + 2f * s), new Vector2(bx - 3f * s, bodyBot - 2f * s), trimHi, 1.2f * s);
        }
        dl.AddRect(new Vector2(c.X - hw, bodyTop), new Vector2(c.X + hw, bodyBot), trim, 6f * s, ImDrawFlags.RoundCornersBottom, 2.4f * s);

        // Closed dome lid (fades as it pops).
        if (lidOpen < 0.98f)
        {
            var a = 1f - lidOpen;
            var lift = lidOpen * 26f * s;
            var lidC = new Vector2(c.X, lidBase - lift);
            dl.PathArcTo(lidC, hw * 1.02f, MathF.PI, MathF.Tau, 28);
            dl.PathFillConvex(Fade(woodTop, a));
            dl.PathArcTo(lidC, hw * 1.02f, MathF.PI, MathF.Tau, 28);
            dl.PathStroke(Fade(trim, a), ImDrawFlags.None, 2.4f * s);
            dl.AddLine(new Vector2(c.X - hw * 1.02f, lidC.Y), new Vector2(c.X + hw * 1.02f, lidC.Y), Fade(trim, a), 2.4f * s);
            foreach (var bx in new[] { -0.62f, 0.62f })
            {
                var x = c.X + hw * bx;
                var dy = MathF.Sqrt(MathF.Max(0f, 1f - bx * bx)) * hw * 1.02f;
                dl.AddQuadFilled(new Vector2(x - 7f * s, lidC.Y), new Vector2(x + 7f * s, lidC.Y), new Vector2(x + 7f * s, lidC.Y - dy + 6f * s), new Vector2(x - 7f * s, lidC.Y - dy + 6f * s), Fade(trim, a));
            }
            dl.AddBezierQuadratic(new Vector2(c.X - hw * 0.7f, lidC.Y - hw * 0.55f), new Vector2(c.X, lidC.Y - hw * 0.95f), new Vector2(c.X + hw * 0.2f, lidC.Y - hw * 0.8f), Fade(Tint(White, 90), a), 3f * s, 16);
        }

        // Lip trim and jewelled clasp.
        dl.AddRectFilled(new Vector2(c.X - hw - 3f * s, bodyTop - 3f * s), new Vector2(c.X + hw + 3f * s, bodyTop + 6f * s), trim, 2f * s);
        dl.AddLine(new Vector2(c.X - hw, bodyTop - 1f * s), new Vector2(c.X + hw, bodyTop - 1f * s), trimHi, 1.4f * s);
        var lockC = new Vector2(c.X, bodyTop + 14f * s);
        DrawDiamond(dl, lockC, 15f * s, 19f * s, Navy18, trimHi, 2f * s);
        DrawDiamond(dl, lockC, 8f * s, 11f * s, gem, Tint(White, 220), 1.2f * s);
        DrawSparkle(dl, lockC - new Vector2(3f * s, 5f * s), 5f * s, Tint(White, 220), 0.4f);

        if (shake > 0.1f)
            for (int k = 0; k < 4; k++)
            {
                var a = elapsed * 6f + k * (MathF.Tau / 4f);
                DrawSparkle(dl, c + new Vector2(MathF.Cos(a) * hw, MathF.Sin(a) * h * 0.5f), (6f + 8f * shake) * s, trimHi, 0.7f);
            }
    }

    private void DrawTreasureCoins(ImDrawListPtr dl, Vector2 origin, float postBurst, int tier, float s, int seed)
    {
        var count = tier >= 5 ? 48 : tier >= 3 ? 34 : 20;
        var gravity = 560f * s;
        for (int i = 0; i < count; i++)
        {
            uint h = (uint)(seed * 73856093 ^ i * 19349663 ^ 0x5bd1e995);
            h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
            var r1 = (h & 0xFFFF) / 65535f;
            var r2 = ((h >> 16) & 0xFFFF) / 65535f;
            var delay = (i % 7) * 0.055f;
            var life = 1.65f + r2 * 0.85f;
            var t = (postBurst - delay) % life;
            if (postBurst < delay || t < 0f || postBurst - t > 2.2f) continue;
            var angle = -MathF.PI * 0.5f + (r1 - 0.5f) * 1.4f;
            var speed = (290f + r2 * (tier >= 5 ? 340f : 260f)) * s;
            var pos = new Vector2(origin.X + MathF.Cos(angle) * speed * t, origin.Y + MathF.Sin(angle) * speed * t + 0.5f * gravity * t * t);
            var alpha = Math.Clamp(1f - (t / life) * (t / life), 0f, 1f);
            if (alpha <= 0.04f) continue;
            if (i % 4 == 0)
            {
                var cyan = tier >= 5 && i % 8 == 0;
                var sparkle = cyan ? "cmn_win_effect06_add" : "cmn_win_effect04_add";
                if (_ui is not { } fx || !fx.Center(dl, sparkle, pos, (0.20f + 0.16f * r2) * s, Fade(cyan ? White : GoldBright, alpha)))
                    DrawSparkle(dl, pos, (4.5f + 4.5f * r2) * s, Fade(cyan ? CyanBright : GoldBright, alpha), 0.5f);
                continue;
            }
            var coinR = (6.5f + 3.5f * r2) * s;
            var spinX = MathF.Max(0.22f, MathF.Abs(MathF.Cos(t * (7f + r1 * 8f) + i)));
            var radii = new Vector2(coinR * spinX, coinR);
            // The game's rupie coin, squashed horizontally to spin.
            if (_ui is { } kit && kit.Image(dl, "cmn_main_coin01", pos - radii * 1.25f, pos + radii * 1.25f, Fade(White, alpha)))
                continue;
            dl.AddEllipseFilled(pos, radii, Fade(Gold, alpha), 0f, 14);
            dl.AddEllipse(pos, radii, Fade(GoldBright, alpha), 0f, 14, 1.3f * s);
        }
    }

    private void DrawTreasurePrizes(ImDrawListPtr dl, Vector2 size, Vector2 chestMouth, float elapsed, int tier, TreasurePrizeItem[] items, float s)
    {
        var count = items.Length;
        if (count == 0) return;
        var midX = size.X * 0.5f;
        var rowY = size.Y * 0.375f;
        var cardW = (count >= 6 ? 186f : count >= 5 ? 196f : count >= 3 ? 220f : 250f) * s;
        var cardH = 196f * s;
        var gap = (count >= 6 ? 16f : count >= 5 ? 18f : 26f) * s;
        var totalW = count * cardW + (count - 1) * gap;
        var startX = midX - totalW * 0.5f;

        for (int i = 0; i < count; i++)
        {
            var prog = TreasureRevealTiming.ItemProgress(elapsed, tier, i);
            if (prog <= 0.001f) continue;
            var item = items[i];
            var ease = EaseOutCubic(prog);
            var norm = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f) * 2f;
            var arch = count >= 3 ? norm * norm * (count >= 5 ? 22f : 14f) * s : 0f;
            var dest = new Vector2(startX + i * (cardW + gap) + cardW * 0.5f, rowY + arch);
            var centre = Vector2.Lerp(chestMouth, dest, ease) - new Vector2(0, MathF.Sin(prog * MathF.PI) * 80f * s);
            const float land = TreasureRevealTiming.ItemLandFraction;
            float peak = item.IsEvolution ? 1.2f : 1.08f;
            var pop = prog < land ? float.Lerp(0.2f, peak, prog / land) : float.Lerp(peak, 1f, (prog - land) / (1f - land));
            var halfSize = new Vector2(cardW, cardH) * 0.5f * pop;
            var p = centre - halfSize;
            var q = centre + halfSize;
            var alpha = Math.Clamp(prog * 2.4f, 0f, 1f);

            if (prog < 0.85f)
            {
                var popCol = item.IsSpecial ? GoldBright : item.IsHealing ? Green85 : CyanBright;
                Glow(dl, centre, cardW * 0.7f, Fade(popCol, MathF.Sin(prog / 0.85f * MathF.PI) * 0.55f), 28);
            }

            FrostPanel(dl, p, q, s, item.IsSpecial ? Frost.Gold : Frost.Normal, alpha);
            var frameCol = item.IsSpecial ? InkGold : item.IsHealing ? Green65 : InkFaint;
            DrawOrnateFrame(dl, p, q, 0, Fade(frameCol, 0.8f * alpha), s, 5f, 22f);

            var iconSize = 74f * s * pop;
            var iconPos = new Vector2(centre.X - iconSize * 0.5f, p.Y + 20f * s * pop);
            Glow(dl, iconPos + new Vector2(iconSize * 0.5f), iconSize * 0.8f, Fade(AccentFor(item.IconKey), 0.45f * alpha), 20);
            Icon(dl, item.IconKey, iconPos, iconSize, AccentFor(item.IconKey), alpha);

            if (item.IsEvolution)
            {
                float since = elapsed - TreasureRevealTiming.ItemLandTime(tier, i);
                DrawGainLight(dl, p, q, s, since);
                if (since is >= 0f and < 0.5f)
                {
                    float ring = cardW * (0.45f + 0.75f * EaseOutCubic(since / 0.5f));
                    _ui?.Fit(dl, "shop_gene_circle01_add", centre - new Vector2(ring), centre + new Vector2(ring), Fade(GoldBright, 1f - since / 0.5f));
                }
            }

            if (pop > 0.55f)
            {
                var tsz = (count >= 5 ? 18f : 19f) * s;
                var title = FitText(_body, tsz, item.Title, cardW - 24f * s);
                var ttw = Measure(_body, tsz, title).X;
                var titleCol = item.IsSpecial ? InkGold : item.IsHealing ? Green46 : Ink;
                TextBold(dl, _body, tsz, new Vector2(centre.X - ttw * 0.5f, iconPos.Y + iconSize + 10f * s * pop), Fade(titleCol, alpha), title, s * 0.7f);
                var tagW = MeasureHexTag(item.Badge, s);
                var tagTop = item.IsSpecial ? Amber74 : item.IsHealing ? Green65 : Blue54;
                var tagBot = item.IsSpecial ? Amber60 : item.IsHealing ? Green46 : Blue43;
                HexTag(dl, new Vector2(centre.X - tagW * 0.5f, q.Y - 34f * s * pop), item.Badge, s,
                    Fade(tagTop, alpha), Fade(tagBot, alpha),
                    Fade(Tint(White, 200), alpha), Fade(HudText, alpha));
            }
            if (prog >= 0.99f)
            {
                var tw = 0.5f + 0.5f * MathF.Sin(_animTime * 4.5f + i * 1.3f);
                var sparkCol = item.IsSpecial ? GoldBright : item.IsHealing ? Green88 : CyanBright;
                DrawSparkle(dl, p + new Vector2(12f * s, 12f * s), (5f + 3f * tw) * s, sparkCol, 0.5f);
            }
        }
    }

    private void DrawTreasureGold(ImDrawListPtr dl, float midX, float y, long shownGold, int rerollsAdded, float lidOpen, float s)
    {
        var alpha = Math.Clamp(lidOpen * 1.4f, 0f, 1f);
        if (alpha <= 0.02f) return;
        var gold = $"+{shownGold:N0}";
        var gsz = Font.Title36 * s;
        var gw = Measure(_num, gsz, gold).X;
        var extra = rerollsAdded > 0 ? $"+{rerollsAdded} reroll" : string.Empty;
        var ew = string.IsNullOrEmpty(extra) ? 0f : Measure(_body, Font.Body * s, extra).X + 30f * s;
        var total = 28f * s + gw + ew;
        var min = new Vector2(midX - total * 0.5f - 60f * s, y - 26f * s);
        var max = new Vector2(midX + total * 0.5f + 60f * s, y + 26f * s);
        FadePlate(dl, min, max, Fade(Tint(Navy18, 200), alpha), 0.35f, 0.35f);
        var x = midX - total * 0.5f;
        Coin(dl, new Vector2(x + 11f * s, y), 11f * s, s, alpha);
        ChromeText(dl, _num, gsz, new Vector2(x + 28f * s, y - gsz * 0.62f), gold, alpha, Cream98, Amber87, Tint(Bronze32, 230), 1.4f * s);
        if (ew > 0)
        {
            var ex = x + 28f * s + gw + 30f * s;
            DrawDiamond(dl, new Vector2(ex - 14f * s, y), 4f * s, 4f * s, Fade(CyanBright, alpha));
            HudLabel(dl, _body, Font.Body * s, new Vector2(ex, y - 11f * s), Fade(CyanBright, alpha), extra, s);
        }
    }

    private void DrawTreasureClaim(ImDrawListPtr dl, Vector2 size, float s, bool claimReady, bool canSkip, bool opensDraft)
    {
        if (claimReady)
        {
            var label = opensDraft ? "Claim and choose a blessing" : "Claim rewards";
            var lsz = Font.Lead * s;
            var keysW = MeasureKeycap("Space", s) + 4f * s + MeasurePadGlyph("A", s) + 14f * s;
            var w = Math.Max(380f * s, keysW + Measure(_body, lsz, label).X + 80f * s);
            var h = 52f * s;
            var min = new Vector2(size.X * 0.5f - w * 0.5f, size.Y - 46f * s - h - 22f * s);
            var max = min + new Vector2(w, h);
            _treasureClaimRect = new Vector4(min.X, min.Y, max.X, max.Y);
            SelectionBar(dl, min, max, s);
            if (_treasureClaimHovered) dl.AddRectFilled(min, max, Tint(White, 46), 2f * s);
            var x = size.X * 0.5f - (keysW + Measure(_body, lsz, label).X) * 0.5f;
            x += Keycap(dl, new Vector2(x, min.Y + h * 0.5f), "Space", s) + 4f * s;
            x += PadGlyph(dl, new Vector2(x, min.Y + h * 0.5f), "A", s) + 14f * s;
            TextBold(dl, _body, lsz, new Vector2(x, min.Y + (h - lsz) * 0.5f - 1f * s), White, label, s);
            LegendBar(dl, size, s, [new Prompt(["Mouse", "Space", "Enter", "Num1"], "Claim")]);
            return;
        }
        _treasureClaimRect = default;
        LegendBar(dl, size, s, [new Prompt(["Mouse", "Space"], "Skip animation", canSkip)]);
    }
}
