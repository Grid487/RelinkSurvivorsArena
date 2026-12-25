using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// High-production Relink-authentic Victory Summary modal (<see cref="VictoryRevealTiming"/>):
/// staggered bouncy entrance, Relink's native result rank emblems (<c>rslt_cmn_icon_*01</c> placed from
/// the exact <c>rank_*01.prfb</c> coordinates with procedural fallback), chrome Gold counter roll-up with
/// collision-free <c>ChromeNumberWidth</c> spacing, honest <c>NEW BEST GOLD!</c> celebration, staggered
/// stat rows, and full software cursor parity.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private bool _victoryOpen;
    private float _victoryAnimElapsed;
    private CeremonyClock _victoryCues;

    private void DrawVictorySummary(ImDrawListPtr dl, Vector2 size, float s, RunHighlightSummary summary,
        bool drawPointer = true, EarnedGoldPayoutState payout = EarnedGoldPayoutState.None)
    {
        var elapsed = _victoryAnimElapsed;
        var midX = size.X * 0.5f;
        var midY = size.Y * 0.5f;
        var rank = string.IsNullOrEmpty(summary.Rank) ? "C" : summary.Rank;
        bool highRank = rank is "SSS" or "SS" or "S";

        // Relink's own rank cue meets the stamp; an earned new best follows it.
        if (_victoryCues.NeedsPlan(0, elapsed)) _victoryCues.Start(0, CeremonyPlan.Victory(rank, summary.IsNewBestGold));
        PlayCeremonyCues(ref _victoryCues, elapsed);

        // 1. Dark blurred backdrop + restrained grade-scaled rays behind the card (strict Relink palette, no rainbow).
        var bgAlpha = VictoryRevealTiming.BackdropAlpha(elapsed);
        MenuBackdrop(dl, size, bgAlpha, dark: true);

        var (rankCol, rankBright, rankDeep) = rank switch
        {
            "SSS" => (Blue79, Slate98, Blue41),
            "SS" => (Violet78, Violet96, Violet36),
            "S" => (Amber89, Amber97, Amber55),
            "A" => (Blue84, Slate98, Blue49),
            "B" => (Bronze73, Cream95c, Red43b),
            _ => (Slate81, Slate95, Slate46),
        };

        if (highRank && elapsed > VictoryRevealTiming.RankStampStart)
        {
            float postStamp = MathF.Max(0f, elapsed - VictoryRevealTiming.RankImpactSeconds);
            float rayAlpha = Math.Clamp((elapsed - VictoryRevealTiming.RankStampStart) / 0.35f, 0f, 1f) *
                             (0.11f + (postStamp > 0f ? 0.12f * MathF.Exp(-postStamp * 2.2f) : 0f));
            const int rays = 16;
            float spin = elapsed * 0.11f;
            float len = MathF.Max(size.X, size.Y) * 0.58f;
            var rayOrigin = new Vector2(midX, midY - 24f * s);
            for (int i = 0; i < rays; i++)
            {
                float a = spin + i * (MathF.Tau / rays);
                float half = (MathF.Tau / rays) * (i % 2 == 0 ? 0.20f : 0.11f);
                uint col = i % 2 == 0 ? Cream99b : rankBright;
                TriangleGradient(dl, rayOrigin,
                    rayOrigin + new Vector2(MathF.Cos(a - half), MathF.Sin(a - half)) * len,
                    rayOrigin + new Vector2(MathF.Cos(a + half), MathF.Sin(a + half)) * len,
                    Fade(col, rayAlpha), Fade(col, 0f), Fade(col, 0f));
            }
        }

        // The save notice does not wait for the card entrance or interact with Continue.
        DrawPayoutNotice(dl, size, s, payout, 148f * s);

        // 2. Bouncy Frost.Gold card entrance.
        var cardProg = VictoryRevealTiming.CardProgress(elapsed);
        if (cardProg <= 0.001f)
        {
            _victoryClaimRect = default;
            LegendBar(dl, size, s, [new Prompt(["Mouse", "Space"], "Skip animation", false)], bgAlpha);
            return;
        }
        var cardEase = EaseOutCubic(cardProg);
        var cardBounce = EaseOutBack(cardProg);
        var cardScale = float.Lerp(0.88f, 1.0f, cardBounce);
        var cardRise = (1f - cardEase) * 32f * s;
        var cardAlpha = Math.Clamp(cardProg * 2.4f, 0f, 1f);

        var cardW = 880f * s * cardScale;
        var cardH = 612f * s * cardScale;
        var cardCenter = new Vector2(midX, midY + cardRise);
        var min = cardCenter - new Vector2(cardW * 0.5f, cardH * 0.5f);
        var max = cardCenter + new Vector2(cardW * 0.5f, cardH * 0.5f);
        FrostPanel(dl, min, max, s, Frost.Gold, cardAlpha);
        DrawOrnateFrame(dl, min, max, 0, Fade(InkGold, 0.92f * cardAlpha), s, 8f, 44f);
        DrawDamask(dl, new Vector2(midX, min.Y + cardH * 0.44f), cardW * 0.72f, cardH * 0.56f, Fade(Tint(Amber68, 30), cardAlpha), 1.6f * s);

        // 3. "SURVIVED" gold ribbon with elastic pop & lens flare sweep.
        var ribProg = VictoryRevealTiming.RibbonProgress(elapsed);
        if (ribProg > 0.001f)
        {
            var ribScale = float.Lerp(0.80f, 1.0f, EaseOutBack(ribProg));
            var ribAlpha = Math.Clamp(ribProg * 2.2f, 0f, 1f);
            var ribCenter = new Vector2(midX, min.Y + 52f * s);
            RibbonPlate(dl, ribCenter, 344f * s * ribScale, 40f * s * ribScale, "SURVIVED", s,
                Cream99b, Fade(GoldBright, 0.92f), lit: 2, alpha: ribAlpha);
            if (ribProg > 0.25f && ribProg < 1.0f && _ui is { } kit)
            {
                float sweep = (ribProg - 0.25f) / 0.75f;
                float flareA = MathF.Sin(sweep * MathF.PI) * 0.85f;
                kit.Center(dl, "shop_gene_flare01_add",
                    new Vector2(ribCenter.X + (sweep - 0.5f) * 260f * s, ribCenter.Y), 0.78f * s, Fade(GoldBright, flareA));
            }
        }

        // 4. Native Relink Result Rank Emblem Stamp (exact prefab layout + procedural fallback).
        var badgeC = new Vector2(min.X + 168f * s, min.Y + 162f * s);
        var stampProg = VictoryRevealTiming.RankStampProgress(elapsed);
        if (stampProg > 0.001f)
        {
            // Oversized dramatic stamp down -> slight squash -> crisp settle to 1.0.
            float stampScale = stampProg < 0.78f
                ? float.Lerp(1.82f, 0.94f, EaseOutCubic(stampProg / 0.78f))
                : float.Lerp(0.94f, 1.00f, EaseOutBack((stampProg - 0.78f) / 0.22f));
            float stampAlpha = Math.Clamp(stampProg * 2.6f, 0f, 1f);
            float postStamp = MathF.Max(0f, elapsed - VictoryRevealTiming.RankImpactSeconds);
            float pulse = 0.78f + 0.22f * MathF.Sin(_animTime * 3.4f);

            Glow(dl, badgeC, 96f * s, Fade(rankCol, (highRank ? 0.24f : 0.16f) * pulse * stampAlpha), 28);

            if (postStamp > 0f && postStamp < 0.52f)
            {
                float sw = postStamp / 0.52f;
                float inv = 1f - sw;
                if (highRank && _ui is { } fx && fx.Ready("rslt_cmn_icon_box_effect01"))
                {
                    fx.Center(dl, "rslt_cmn_icon_box_effect01", badgeC, (1.10f + 0.60f * EaseOutCubic(sw)) * s, Fade(rankBright, inv * 0.9f));
                    fx.Center(dl, "rslt_cmn_icon_box_effect02", badgeC, (1.00f + 0.45f * sw) * s, Fade(GoldBright, inv * inv * 0.85f));
                }
                else
                {
                    dl.AddCircle(badgeC, (78f + 56f * EaseOutCubic(sw)) * s, Fade(rankBright, inv * 0.75f), 40, (3.2f * inv + 0.8f) * s);
                }
            }

            if (!DrawNativeRankEmblem(dl, badgeC, rank, elapsed, stampScale, stampAlpha, s))
            {
                // Procedural Relink diamond fallback (matches original silhouette if sprites are still streaming).
                float rx = 74f * s * stampScale;
                float ry = 82f * s * stampScale;
                DrawDiamond(dl, badgeC + new Vector2(0, 3f * s), rx, ry, Fade(Tint(Navy18, 110), stampAlpha));
                QuadGradient(dl, badgeC + new Vector2(0, -ry * 0.95f), badgeC + new Vector2(rx * 0.92f, 0),
                    badgeC + new Vector2(0, ry * 0.95f), badgeC + new Vector2(-rx * 0.92f, 0),
                    Fade(rankBright, 0.98f * stampAlpha), Fade(rankCol, 0.98f * stampAlpha),
                    Fade(rankDeep, 0.98f * stampAlpha), Fade(Lerp(rankCol, rankDeep, 0.45f), 0.98f * stampAlpha));
                DrawDiamond(dl, badgeC, rx, ry, 0, Fade(Tint(White, 235), stampAlpha), 2.4f * s);
                DrawDiamond(dl, badgeC, rx * 0.81f, ry * 0.83f, 0, Fade(Tint(White, 120), 0.9f * stampAlpha), 1.2f * s);
                var rankSize = (rank.Length >= 3 ? 44f : rank.Length == 2 ? 52f : 60f) * s * stampScale;
                var rankSz = Measure(_num, rankSize, rank);
                ChromeText(dl, _num, rankSize, badgeC - rankSz * 0.5f, rank, stampAlpha,
                    White, rankBright, Tint(Umber16, 235), 1.8f * s);
            }
        }

        // 5. Total Gold Counter Roll-up + Collision-Free NEW BEST GOLD! pop.
        var goldX = min.X + 312f * s;
        var goldLabelY = min.Y + 98f * s;
        float goldFade = Math.Clamp((elapsed - (VictoryRevealTiming.GoldRollStart - 0.14f)) / 0.20f, 0f, 1f);
        if (goldFade > 0.01f)
        {
            TextSpaced(dl, _small, Font.Caption * s, new Vector2(goldX, goldLabelY), Fade(InkSoft, goldFade), "TOTAL GOLD", 2.2f * s);
            long shownGold = VictoryRevealTiming.DisplayedGold(elapsed, summary.TotalGold);
            var goldTxt = $"{shownGold:N0}";
            var finalTxt = $"{summary.TotalGold:N0}";
            float finishElapsed = elapsed - (VictoryRevealTiming.GoldRollStart + VictoryRevealTiming.GoldRollDuration);
            float finishPop = finishElapsed is >= 0f and < 0.22f
                ? 1f + 0.065f * MathF.Sin((finishElapsed / 0.22f) * MathF.PI)
                : 1f;
            var goldSize = Font.Screen48 * s * finishPop;
            var baseGoldSize = Font.Screen48 * s;

            // Measure TRUE visual chrome width so the coin and NEW BEST GOLD! tag never crowd italic sprites.
            float fontFinalW = Measure(_num, baseGoldSize, finalTxt).X;
            float chromeFinalW = ChromeNumberWidth(finalTxt, baseGoldSize * 1.3f);
            float visualFinalW = MathF.Max(fontFinalW, chromeFinalW);

            float fontNowW = Measure(_num, goldSize, goldTxt).X;
            float chromeNowW = ChromeNumberWidth(goldTxt, goldSize * 1.3f);
            float visualNowW = MathF.Max(fontNowW, chromeNowW);
            float leftShift = MathF.Max(0f, (visualNowW - fontNowW) * 0.5f);

            Coin(dl, new Vector2(goldX + 16f * s, goldLabelY + 62f * s), 14.5f * s, s, goldFade);
            ChromeText(dl, _num, goldSize, new Vector2(goldX + 46f * s + leftShift, goldLabelY + 33f * s - (goldSize - baseGoldSize) * 0.5f),
                goldTxt, goldFade, Cream99, Amber81, Tint(Bronze32, 235), 1.8f * s);

            if (summary.IsNewBestGold)
            {
                var bestProg = VictoryRevealTiming.NewBestProgress(elapsed);
                if (bestProg > 0.001f)
                {
                    float tagScale = float.Lerp(0.55f, 1.0f, EaseOutBack(bestProg));
                    float tagAlpha = Math.Clamp(bestProg * 2.5f, 0f, 1f);
                    const string bestLabel = "NEW BEST GOLD!";
                    float tagW = MeasureHexTag(bestLabel, s);
                    float desiredX = goldX + 46f * s + visualFinalW + 22f * s;
                    float maxTagX = max.X - 42f * s - tagW;
                    float tagX = MathF.Min(desiredX, maxTagX);
                    float tagY = desiredX <= maxTagX ? goldLabelY + 48f * s : goldLabelY + 98f * s;
                    var tagPos = new Vector2(tagX + tagW * 0.5f * (1f - tagScale), tagY + 12f * s * (1f - tagScale));
                    HexTag(dl, tagPos, bestLabel, s * tagScale,
                        Fade(Amber81, tagAlpha), Fade(Amber68, tagAlpha),
                        Fade(Amber97, tagAlpha), Fade(White, tagAlpha));

                    float postBest = MathF.Max(0f, elapsed - VictoryRevealTiming.NewBestPopStart);
                    if (postBest < 0.65f && _ui is { } kit)
                        kit.Center(dl, "shop_gene_flare01_add", new Vector2(tagX + tagW * 0.5f, tagY + 12f * s), 0.72f * s, Fade(GoldBright, (1f - postBest / 0.65f) * 0.8f));
                    float tw = 0.5f + 0.5f * MathF.Sin(_animTime * 4.8f);
                    DrawSparkle(dl, new Vector2(tagX - 4f * s, tagY + 2f * s), (5f + 3f * tw) * s, Fade(GoldBright, tagAlpha), 0.6f);
                    DrawSparkle(dl, new Vector2(tagX + tagW + 3f * s, tagY + 20f * s), (4.5f + 2.5f * (1f - tw)) * s, Fade(Cream99, tagAlpha), 0.55f);
                }
            }
            else if (summary.PreviousBestGold > 0)
            {
                Text(dl, _small, Font.Caption * s, new Vector2(goldX + 46f * s, goldLabelY + 98f * s), Fade(InkSoft, goldFade), $"Best {summary.PreviousBestGold:N0}");
            }
        }

        // 6. Ornate rule expanding cleanly from center + staggered 2-column stats grid.
        var gridTop = min.Y + 274f * s;
        var colW = (cardW - 144f * s) * 0.5f;
        var colX0 = min.X + 60f * s;
        var colX1 = colX0 + colW + 24f * s;
        var rowH = 46f * s;

        var left = new List<(string Label, string Value, uint Col)>
        {
            ("Peak Hit", summary.PeakHit > 0 ? $"{summary.PeakHit:N0}" : "—", InkGold),
            ("Biggest Chest", summary.BiggestChestGold > 0 ? $"{summary.BiggestChestGold:N0} G" : "—", InkGold),
            ("Chests (3x / 5x)", $"{summary.ChestsOpened}  ({summary.TripleChests} / {summary.MegaChests})", InkCyan),
        };
        var right = new List<(string Label, string Value, uint Col)>
        {
            ("Mimics Slain", $"{summary.MimicsSlain}", summary.MimicsSlain > 0 ? InkGold : InkSoft),
            ("Supply Vaults", $"{summary.SupplyVaults}", summary.SupplyVaults > 0 ? InkGold : InkSoft),
            ("Fevers", $"{summary.FeversTriggered}", summary.FeversTriggered > 0 ? InkGold : InkSoft),
        };
        if (summary.WagerWins + summary.WagerPushes + summary.WagerBusts > 0)
        {
            long wagerNet = summary.WagerNetGold;
            string netText = wagerNet > 0 ? $"+{wagerNet:N0}" : wagerNet < 0 ? $"-{Math.Abs(wagerNet):N0}" : "0";
            uint netCol = wagerNet > 0 ? InkGold : wagerNet < 0 ? InkRed : InkSoft;
            left.Add(("Wager Gold", netText, netCol));
            right.Add(("Wagers Won", $"{summary.WagerWins} of {summary.WagerWins + summary.WagerPushes + summary.WagerBusts}", summary.WagerWins > 0 ? InkGold : InkSoft));
        }

        float ruleProg = EaseOutCubic(Math.Clamp((elapsed - 0.50f) / 0.28f, 0f, 1f));
        if (ruleProg > 0.01f)
        {
            float halfSpan = (cardW - 120f * s) * 0.5f * ruleProg;
            DrawOrnateRule(dl, new Vector2(midX - halfSpan, gridTop - 16f * s), new Vector2(midX + halfSpan, gridTop - 16f * s),
                Fade(InkFaint, 0.68f * ruleProg), 1.1f * s, s);
        }

        int rowCount = Math.Max(left.Count, right.Count);
        for (int i = 0; i < rowCount; i++)
        {
            float rp = VictoryRevealTiming.RowProgress(elapsed, i);
            if (rp <= 0.001f) continue;
            float rEase = EaseOutCubic(rp);
            float slideX = (1f - rEase) * -18f * s;
            var y = gridTop + i * rowH;
            if (i < left.Count)
                LeaderRow(dl, colX0 + slideX, colX0 + colW + slideX, y, rowH, left[i].Label, left[i].Value,
                    Fade(InkSoft, rEase), Fade(left[i].Col, rEase), s);
            if (i < right.Count)
                LeaderRow(dl, colX1 + slideX, colX1 + colW + slideX, y, rowH, right[i].Label, right[i].Value,
                    Fade(InkSoft, rEase), Fade(right[i].Col, rEase), s);
        }

        // Cleared difficulty + rewards multiplier badge (hidden on a Standard full run).
        if (summary.Difficulty != QuestDifficulty.Standard || summary.Hyper)
        {
            float diffAlpha = EaseOutCubic(Math.Clamp((elapsed - 0.55f) / 0.28f, 0f, 1f));
            if (diffAlpha > 0.01f)
            {
                var diffSpec = DifficultyCatalog.Get(summary.Difficulty);
                string diffText = $"{diffSpec.Name.ToUpperInvariant()}  ·  {summary.RewardsMultiplier:0.##}x REWARDS";
                if (summary.Hyper) diffText = $"HYPER  ·  {diffSpec.Name.ToUpperInvariant()}  ·  {summary.RewardsMultiplier * HyperMode.GoldMultiplier:0.##}x GOLD";
                float tagW = MeasureHexTag(diffText, s);
                float tagH = Font.Caption * s + 10f * s;
                var tagPos = new Vector2(midX - tagW * 0.5f, min.Y + 482f * s);
                var (tierL, tierR, tierRim) = summary.Difficulty switch
                {
                    QuestDifficulty.VeryHard => (Amber74, Amber55, GoldBright),
                    QuestDifficulty.Insanity => (Crimson, Rose34, CrimsonBright),
                    QuestDifficulty.Ultimate => (Violet48, Rose29, GoldBright),
                    _ => (Blue43, Blue32, CyanBright),
                };
                HexTag(dl, tagPos, diffText, s, Fade(tierL, diffAlpha), Fade(tierR, diffAlpha), Fade(tierRim, diffAlpha),
                    Fade(HudText, diffAlpha), exactColors: true);
                float midTagY = tagPos.Y + tagH * 0.5f;
                DrawDiamond(dl, new Vector2(tagPos.X - 16f * s, midTagY), 5f * s, 6.5f * s, Fade(tierRim, diffAlpha), Fade(GoldBright, diffAlpha), 1f * s);
                DrawDiamond(dl, new Vector2(tagPos.X + tagW + 16f * s, midTagY), 5f * s, 6.5f * s, Fade(tierRim, diffAlpha), Fade(GoldBright, diffAlpha), 1f * s);
                if (summary.Difficulty == QuestDifficulty.Ultimate)
                {
                    DrawSparkle(dl, new Vector2(tagPos.X - 30f * s, midTagY - 8f * s), 5.5f * s, Fade(GoldBright, diffAlpha), 0.5f);
                    DrawSparkle(dl, new Vector2(tagPos.X + tagW + 30f * s, midTagY + 7f * s), 5f * s, Fade(GoldBright, diffAlpha), 0.5f);
                }
            }
        }

        // 7. Bouncy Continue button + Legend + visible software pointer.
        bool claimReady = VictoryRevealTiming.IsClaimReady(elapsed);
        bool canSkip = VictoryRevealTiming.CanSkip(elapsed);
        var btnProg = VictoryRevealTiming.ButtonProgress(elapsed);
        if (btnProg > 0.001f)
        {
            float btnBounce = EaseOutBack(btnProg);
            float btnAlpha = Math.Clamp(btnProg * 2.2f, 0f, 1f);
            const string claimLabel = "Continue";
            var btnW = Math.Max(380f * s, Measure(_body, Font.Lead * s, claimLabel).X + 320f * s) * float.Lerp(0.88f, 1.0f, btnBounce);
            var btnH = 50f * s * float.Lerp(0.88f, 1.0f, btnBounce);
            var btnCenter = new Vector2(midX, max.Y - 59f * s);
            var btnMin = btnCenter - new Vector2(btnW * 0.5f, btnH * 0.5f);
            var btnMax = btnCenter + new Vector2(btnW * 0.5f, btnH * 0.5f);
            _victoryClaimRect = claimReady ? new Vector4(btnMin.X, btnMin.Y, btnMax.X, btnMax.Y) : default;

            if (claimReady && _victoryClaimHovered)
                Glow(dl, btnCenter, btnW * 0.52f, Fade(CyanBright, 0.28f), 20);
            SelectionBar(dl, btnMin, btnMax, s);
            if (claimReady && _victoryClaimHovered)
                dl.AddRectFilled(btnMin, btnMax, Tint(White, 46), 2f * s);

            var keysW = MeasureKeycap("Space", s) + 4f * s + MeasureKeycap("Enter", s) + 4f * s + MeasureKeycap("Mouse", s) + 4f * s + MeasurePadGlyph("A", s);
            var contentW = keysW + 14f * s + Measure(_body, Font.Lead * s, claimLabel).X;
            var x = midX - contentW * 0.5f;
            var ky = btnCenter.Y;
            x += Keycap(dl, new Vector2(x, ky), "Space", s, btnAlpha) + 4f * s;
            x += Keycap(dl, new Vector2(x, ky), "Enter", s, btnAlpha) + 4f * s;
            x += Keycap(dl, new Vector2(x, ky), "Mouse", s, btnAlpha) + 4f * s;
            x += PadGlyph(dl, new Vector2(x, ky), "A", s, btnAlpha) + 14f * s;
            TextBold(dl, _body, Font.Lead * s, new Vector2(x, btnCenter.Y - 11.5f * s), Fade(White, btnAlpha), claimLabel, s);
        }
        else
        {
            _victoryClaimRect = default;
        }

        LegendBar(dl, size, s, claimReady
            ? [new Prompt(["Mouse", "Space", "Enter", "(A)"], "Continue")]
            : [new Prompt(["Mouse", "Space"], "Skip animation", canSkip)], bgAlpha);

        if (drawPointer)
        {
            var mouse = ReadMouseInDisplaySpace(size);
            if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
                Pointer(dl, mouse, s, claimReady || canSkip ? 1f : 0.45f);
        }
    }

    /// <summary>
    /// Draws Relink's actual result-screen rank emblem (<c>rslt_cmn_icon_*01</c>) composited from the exact
    /// 1080p coordinates in <c>ui/layouts/result/result_commom/prefabs/rank_*01.prfb</c>. Returns false until
    /// the grade's sprites are uploaded so the procedural diamond fallback stays active.
    /// </summary>
    private bool DrawNativeRankEmblem(ImDrawListPtr dl, Vector2 center, string rank, float elapsed, float stampScale, float alpha, float s)
    {
        var kit = _ui;
        if (kit is null) return false;

        var (bgSprite, ribbonSprite, letterSprite, starSprite, letterOffset, stars) = rank switch
        {
            "SSS" => (
                "rslt_cmn_icon_sss01_bg01",
                "rslt_cmn_icon_sss01_bg02",
                "rslt_cmn_icon_sss01",
                "rslt_cmn_icon_sss01_star01",
                new Vector2(1f, -15.5f),
                new[]
                {
                    new Vector2(-53.5f, 101.5f), new Vector2(0f, 99f), new Vector2(51.5f, 101.5f),
                    new Vector2(-30.5f, 141.5f), new Vector2(31f, 141.5f),
                }),
            "SS" => (
                "rslt_cmn_icon_ss01_bg01",
                "rslt_cmn_icon_sss01_bg02",
                "rslt_cmn_icon_ss01",
                "rslt_cmn_icon_ss01_star01",
                new Vector2(3f, -16f),
                new[]
                {
                    new Vector2(-81f, 114f), new Vector2(-30f, 114f),
                    new Vector2(30f, 114f), new Vector2(79.5f, 114f),
                }),
            "S" => (
                "rslt_cmn_icon_s01_bg01",
                "rslt_cmn_icon_s01_bg02",
                "rslt_cmn_icon_s01",
                "rslt_cmn_icon_s01_star01",
                new Vector2(-6.5f, -14f),
                new[] { new Vector2(-53f, 114f), new Vector2(1f, 114f), new Vector2(52f, 114f) }),
            "A" => (
                "rslt_cmn_icon_a01_bg01",
                "rslt_cmn_icon_a01_bg02",
                "rslt_cmn_icon_a01",
                "rslt_cmn_icon_a01_star01",
                new Vector2(0f, -19f),
                new[] { new Vector2(1f, 114f) }),
            "B" => (
                "rslt_cmn_icon_b01_bg01",
                "rslt_cmn_icon_b01_bg02",
                "rslt_cmn_icon_b01",
                "rslt_cmn_icon_b01_star01",
                new Vector2(0f, -10f),
                new[] { new Vector2(1f, 114f) }),
            _ => (
                "rslt_cmn_icon_c01_bg01",
                string.Empty,
                "rslt_cmn_icon_c01",
                string.Empty,
                new Vector2(-9.5f, 0f),
                Array.Empty<Vector2>()),
        };

        if (!kit.Ready(bgSprite) || !kit.Ready(letterSprite))
            return false;
        if (!string.IsNullOrEmpty(ribbonSprite) && !kit.Ready(ribbonSprite))
            return false;

        // 378px native 1080p laurel diamond scaled to ~158px at 1080p so it sits comfortably above the stats rule.
        float k = 0.42f * s * stampScale;
        uint white = Fade(White, alpha);

        kit.Center(dl, bgSprite, center, k, white);
        if (!string.IsNullOrEmpty(ribbonSprite))
            kit.Center(dl, ribbonSprite, center + new Vector2(0f, 77f) * k, k, white);
        kit.Center(dl, letterSprite, center + letterOffset * k, k, white);

        if (!string.IsNullOrEmpty(starSprite) && kit.Ready(starSprite))
        {
            for (int i = 0; i < stars.Length; i++)
            {
                float sp = VictoryRevealTiming.RankStarProgress(elapsed, i);
                if (sp <= 0.001f) continue;
                float sk = float.Lerp(0.15f, 1.0f, EaseOutBack(sp)) * k * 0.68f;
                float sa = Math.Clamp(sp * 2.4f, 0f, 1f) * alpha;
                var pos = center + stars[i] * k;
                kit.Center(dl, starSprite, pos, sk, Fade(White, sa));
                if (sp > 0.35f && sp < 0.95f)
                    DrawSparkle(dl, pos, 7f * s * (1f - MathF.Abs(sp - 0.65f) / 0.30f), Fade(Cream99, sa), 0.6f);
            }
        }
        return true;
    }
}
