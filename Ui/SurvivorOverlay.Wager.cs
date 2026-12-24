using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Altar of Fortune wager offer modal and casino-gacha fate-wheel reveal ceremony
/// (<see cref="WagerRevealTiming"/>). Preserves strict Anti-LDW separation: celebratory gold light rays,
/// native bursts, coin fountain, and triumph chime fire ONLY on positive net Gold wins; Push settles in
/// clean cool frost with zero celebration; Bust fractures in crimson with the incoming mini-wave alert.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private int _wagerCeremonyId = -1;
    private float _wagerCeremonyAnimElapsed;
    private int _wagerLastTickSector = -1;
    private float _wagerLastTickAt = -1f;
    private float _wagerPegKickAge = 99f;
    private CeremonyClock _wagerCues;
    private Vector4 _wagerCeremonyClaimRect;
    private bool _wagerCeremonyClaimHovered;

    /// <summary>Altar of Fortune wager modal: unbanked run Gold only, explicit odds, guarded accept, visible software cursor.</summary>
    private void DrawWagerModal(ImDrawListPtr dl, Vector2 size, float s, WagerModalState wager, bool drawPointer = true)
    {
        var enter = Math.Clamp(_wagerAnimElapsed / 0.24f, 0f, 1f);
        var ease = EaseOutCubic(enter);
        var pop = float.Lerp(0.94f, 1.0f, EaseOutBack(enter));
        var rise = (1f - ease) * 18f * s;

        var midX = size.X * 0.5f;
        var midY = size.Y * 0.5f + rise;
        MenuBackdrop(dl, size, Math.Clamp(_wagerAnimElapsed / 0.18f, 0f, 1f), dark: true);

        var cardW = 820f * s * pop;
        var cardH = 600f * s * pop;
        var min = new Vector2(midX - cardW * 0.5f, midY - cardH * 0.5f);
        var max = new Vector2(midX + cardW * 0.5f, midY + cardH * 0.5f);
        FrostPanel(dl, min, max, s, Frost.Gold, ease);
        DrawOrnateFrame(dl, min, max, 0, Fade(InkGold, 0.9f * ease), s, 8f, 44f);
        DrawDamask(dl, new Vector2(midX, min.Y + cardH * 0.46f), cardW * 0.74f, cardH * 0.56f, Fade(Tint(Amber68, 30), ease), 1.6f * s);

        RibbonPlate(dl, new Vector2(midX, min.Y + 52f * s), 370f * s, 40f * s, "ALTAR OF FORTUNE", s, Cream99b, Fade(GoldBright, 0.9f), lit: 2, alpha: ease);

        var sub = "Wager unbanked run Gold on a sealed fortune. Banked Gold is never at risk.";
        var subSize = Font.Body * s;
        var subW = Measure(_body, subSize, sub).X;
        Text(dl, _body, subSize, new Vector2(midX - subW * 0.5f, min.Y + 86f * s), Fade(InkSoft, ease), sub);

        // Stake readout: unbanked run Gold only (use true chrome width so coin never crowds italic numerals).
        var stakeLabel = "STAKE  ·  UNBANKED RUN GOLD";
        var slW = MeasureSpaced(_small, Font.Caption * s, stakeLabel, 2.2f * s);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(midX - slW * 0.5f, min.Y + 124f * s), Fade(InkGold, ease), stakeLabel, 2.2f * s);
        var stakeTxt = $"{wager.Stake:N0}";
        var stakeSize = Font.Screen48 * s;
        var fontStakeW = Measure(_num, stakeSize, stakeTxt).X;
        var chromeStakeW = ChromeNumberWidth(stakeTxt, stakeSize * 1.3f);
        var visualStakeW = MathF.Max(fontStakeW, chromeStakeW);
        var stakeBlockW = 38f * s + visualStakeW;
        var blockLeft = midX - stakeBlockW * 0.5f;
        Coin(dl, new Vector2(blockLeft + 14f * s, min.Y + 184f * s), 13f * s, s, ease);
        var chromeShift = MathF.Max(0f, (visualStakeW - fontStakeW) * 0.5f);
        ChromeText(dl, _num, stakeSize, new Vector2(blockLeft + 38f * s + chromeShift, min.Y + 152f * s), stakeTxt, ease,
            wager.Stake > 0 ? Cream99 : Slate90,
            wager.Stake > 0 ? Amber81 : Slate75,
            Tint(Bronze32, 235), 1.8f * s);
        var runGoldLine = $"Run Gold: {wager.CurrentRunGold:N0}  ·  Banked Gold is safe";
        var rgW = Measure(_small, Font.Caption * s, runGoldLine).X;
        Text(dl, _small, Font.Caption * s, new Vector2(midX - rgW * 0.5f, min.Y + 214f * s), Fade(InkSoft, ease), runGoldLine);

        // Odds panel.
        var boxMin = new Vector2(min.X + 62f * s, min.Y + 250f * s);
        var boxMax = new Vector2(max.X - 62f * s, min.Y + 404f * s);
        dl.AddRectFilledMultiColor(boxMin, boxMax,
            Fade(Tint(Cream98b, 185), ease), Fade(Tint(Cream98b, 185), ease),
            Fade(Tint(Cream93, 195), ease), Fade(Tint(Cream93, 195), ease));
        dl.AddRect(boxMin, boxMax, Fade(InkGold, 0.55f * ease), 4f * s, ImDrawFlags.None, 1.1f * s);

        long expectedAvg = (long)Math.Round(wager.Stake * (wager.WinChancePct - wager.BustChancePct) / 100.0);
        string evSign = expectedAvg >= 0 ? "+" : "-";
        var lines = new (string Text, uint Col, float Size)[]
        {
            ($"{wager.WinChancePct}% WIN  ·  You gain {wager.Stake:N0} Gold", InkGreen, Font.Body * s),
            ($"{wager.PushChancePct}% PUSH  ·  Your stake comes back", InkSoft, Font.Body * s),
            ($"{wager.BustChancePct}% BUST  ·  You lose {wager.Stake:N0} Gold and {wager.CursedWaveExtraMobs} extra foes come for {wager.CursedWaveSeconds}s", InkRed, Font.Body * s),
            ($"Average result: {evSign}{Math.Abs(expectedAvg):N0} Gold per wager", InkGold, Font.Label * s),
        };
        var ly = boxMin.Y + 12f * s;
        foreach (var line in lines)
        {
            var fit = FitText(_body, line.Size, line.Text, boxMax.X - boxMin.X - 36f * s);
            DrawDiamond(dl, new Vector2(boxMin.X + 22f * s, ly + line.Size * 0.52f), 4f * s, 4f * s, Fade(line.Col, ease));
            Text(dl, _body, line.Size, new Vector2(boxMin.X + 36f * s, ly), Fade(line.Col, ease), fit);
            ly += line.Size + 14f * s;
        }

        if (wager.Stake < WagerSystem.MinStake)
        {
            var warn = $"Stake too low — minimum wager is {WagerSystem.MinStake} Gold.";
            var ww = Measure(_body, Font.Label * s, warn).X;
            TextBold(dl, _body, Font.Label * s, new Vector2(midX - ww * 0.5f, boxMax.Y + 14f * s), Fade(InkRed, ease), warn, s * 0.8f);
        }

        // Action row: Decline (default, Esc / Pad B) and guarded Accept (F / rect-hovered mouse only).
        var btnH = 50f * s;
        var acceptW = 360f * s;
        var declineW = 212f * s;
        var gap = 14f * s;
        var rowW = declineW + gap + acceptW;
        var rowX = midX - rowW * 0.5f;
        var btnY = max.Y - 86f * s;
        var decMin = new Vector2(rowX, btnY);
        var decMax = decMin + new Vector2(declineW, btnH);
        var accMin = new Vector2(rowX + declineW + gap, btnY);
        var accMax = accMin + new Vector2(acceptW, btnH);
        _wagerDeclineRect = new Vector4(decMin.X, decMin.Y, decMax.X, decMax.Y);
        _wagerAcceptRect = new Vector4(accMin.X, accMin.Y, accMax.X, accMax.Y);
        bool canStake = wager.Stake >= WagerSystem.MinStake;
        bool guardReady = _wagerAnimElapsed >= wager.OpenGuardSeconds;

        // Decline (default button, dark with cyan rim).
        dl.AddRectFilled(decMin, decMax, Fade(Tint(Blue27, 228), ease), 4f * s);
        dl.AddRect(decMin, decMax, Fade(_wagerDeclineHovered ? White : CyanBright, (_wagerDeclineHovered ? 0.96f : 0.72f) * ease), 4f * s, ImDrawFlags.None, (_wagerDeclineHovered ? 1.8f : 1.4f) * s);
        if (_wagerDeclineHovered) dl.AddRectFilled(decMin, decMax, Fade(Tint(White, 44), ease), 4f * s);
        {
            const string decLabel = "Decline";
            var dsz = Font.Value * s;
            var keysW = MeasureKeycap("Esc", s) + 4f * s + MeasurePadGlyph("B", s) + 10f * s;
            var contentW = keysW + Measure(_body, dsz, decLabel).X;
            var dx = (decMin.X + decMax.X) * 0.5f - contentW * 0.5f;
            var ky = decMin.Y + btnH * 0.5f;
            dx += Keycap(dl, new Vector2(dx, ky), "Esc", s, ease) + 4f * s;
            dx += PadGlyph(dl, new Vector2(dx, ky), "B", s, ease) + 10f * s;
            TextBold(dl, _body, dsz, new Vector2(dx, decMin.Y + (btnH - dsz) * 0.5f - 1f * s), Fade(Slate97, ease), decLabel, s);
        }

        // Accept button: guarded by OpenGuardSeconds + MinStake in PollInputCore.
        if (canStake && guardReady)
        {
            if (_wagerAcceptHovered)
                Glow(dl, (accMin + accMax) * 0.5f, (accMax.X - accMin.X) * 0.55f, Fade(CyanBright, 0.30f * ease), 20);
            SelectionBar(dl, accMin, accMax, s);
            if (_wagerAcceptHovered) dl.AddRectFilled(accMin, accMax, Tint(White, 46), 2f * s);
        }
        else if (canStake)
        {
            dl.AddRectFilled(accMin, accMax, Fade(Tint(Blue43, 210), ease), 4f * s);
            dl.AddRect(accMin, accMax, Fade(CyanBright, 0.55f * ease), 4f * s, ImDrawFlags.None, 1.2f * s);
            float arm = wager.OpenGuardSeconds > 0f ? Math.Clamp(_wagerAnimElapsed / wager.OpenGuardSeconds, 0f, 1f) : 1f;
            if (arm > 0f)
                dl.AddRectFilled(new Vector2(accMin.X, accMax.Y - 6f * s), new Vector2(accMin.X + (accMax.X - accMin.X) * arm, accMax.Y), Fade(CyanBright, 0.92f * ease), 2f * s);
        }
        else
        {
            dl.AddRectFilledMultiColor(accMin, accMax,
                Fade(Tint(Slate87, 220), ease), Fade(Tint(Slate87, 220), ease),
                Fade(Tint(Slate81, 220), ease), Fade(Tint(Slate81, 220), ease));
            dl.AddRect(accMin, accMax, Fade(Tint(Slate75, 220), ease), 2f * s, ImDrawFlags.None, 1f * s);
        }
        {
            var accLabel = canStake ? $"Stake {wager.Stake:N0} Gold" : "Stake Too Low";
            var asz = Font.Value * s;
            var keysW = canStake ? MeasureKeycap("F", s) + 4f * s + MeasureKeycap("Mouse", s) + 12f * s : 0f;
            var contentW = keysW + Measure(_body, asz, accLabel).X;
            var ax = (accMin.X + accMax.X) * 0.5f - contentW * 0.5f;
            var ky = accMin.Y + btnH * 0.5f;
            if (canStake)
            {
                ax += Keycap(dl, new Vector2(ax, ky), "F", s, ease) + 4f * s;
                ax += Keycap(dl, new Vector2(ax, ky), "Mouse", s, ease) + 12f * s;
            }
            TextBold(dl, _body, asz, new Vector2(ax, accMin.Y + (btnH - asz) * 0.5f - 1f * s),
                Fade(canStake ? White : InkSoft, ease), accLabel, s);
        }

        LegendBar(dl, size, s,
        [
            new Prompt(["F", "Mouse"], canStake ? $"Accept Wager  (Stake {wager.Stake:N0} Gold)" : "Accept Wager  (Stake too low)", canStake),
            new Prompt(["Esc", "(B)"], "Decline"),
        ], ease);

        // Software cursor parity: always render the Relink pointer when the OS cursor is hidden in combat.
        if (drawPointer)
        {
            var mouse = ReadMouseInDisplaySpace(size);
            if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
                Pointer(dl, mouse, s, guardReady ? 1f : 0.72f);
        }
    }

    /// <summary>
    /// High-production Relink casino-gacha fate-wheel reveal ceremony for Altar of Fortune wagers.
    /// Visual sectors match true 42% Win / 25% Push / 33% Bust probabilities; celebratory spectacle fires
    /// strictly when <see cref="WagerCeremony.IsCelebratory"/> is true.
    /// </summary>
    private void DrawWagerCeremony(ImDrawListPtr dl, Vector2 size, float s, WagerCeremony ceremony, bool drawPointer = true)
    {
        var elapsed = _wagerCeremonyAnimElapsed;
        var midX = size.X * 0.5f;
        var fadeIn = Math.Clamp(elapsed / 0.22f, 0f, 1f);
        var introPop = EaseOutBack(Math.Clamp(elapsed / WagerRevealTiming.IntroSeconds, 0f, 1f));
        var targetDeg = WagerRevealTiming.TargetLandingDegrees(ceremony.Outcome, ceremony.VisualSeed);
        var wheelAngle = WagerRevealTiming.WheelAngleDegrees(elapsed, targetDeg);
        var currentSector = WagerRevealTiming.SectorAtPointer(wheelAngle);
        var spinSpeed = WagerRevealTiming.SpinSpeedNormalized(elapsed);
        bool impacted = elapsed >= WagerRevealTiming.RevealImpactSeconds;
        float postImpact = MathF.Max(0f, elapsed - WagerRevealTiming.RevealImpactSeconds);
        float impactProg = WagerRevealTiming.ImpactProgress(elapsed);
        bool isWin = ceremony.IsCelebratory && ceremony.Outcome == WagerResultKind.Win;
        bool isBust = ceremony.Outcome == WagerResultKind.Bust;

        // Discrete decelerating peg clicks while spinning + honest one-shot outcome SFX at RevealImpactSeconds.
        if (!impacted && elapsed >= WagerRevealTiming.SpinStartSeconds && elapsed < WagerRevealTiming.LockInSeconds + 0.05f)
        {
            if (_wagerLastTickSector >= 0 && currentSector.Index != _wagerLastTickSector)
            {
                _wagerPegKickAge = 0f;
                // Full speed passes 50 pegs a second. Cap the clicks, so they still slow down but never buzz.
                if (elapsed < _wagerLastTickAt || elapsed - _wagerLastTickAt >= 0.055f)
                {
                    _wagerLastTickAt = elapsed;
                    PlaySfx(SfxHover);
                }
            }
            _wagerLastTickSector = currentSector.Index;
        }
        else if (_wagerLastTickSector < 0)
        {
            _wagerLastTickSector = currentSector.Index;
        }

        if (_wagerCues.NeedsPlan(ceremony.CeremonyId, elapsed)) _wagerCues.Start(ceremony.CeremonyId, CeremonyPlan.Wager(ceremony));
        PlayCeremonyCues(ref _wagerCues, elapsed);

        MenuBackdrop(dl, size, fadeIn, dark: true);

        // Damped impact shake ONLY on Bust (solemn fracture recoil, zero celebratory bounce).
        var shakeOffset = Vector2.Zero;
        if (impacted && isBust && postImpact < 0.38f)
        {
            float decay = MathF.Exp(-postImpact * 11f);
            shakeOffset = new Vector2(MathF.Sin(postImpact * 64f) * 8.0f * decay * s, MathF.Cos(postImpact * 51f) * 3.5f * decay * s);
        }

        var wheelCenter = new Vector2(midX, size.Y * 0.445f) + shakeOffset;
        var baseRadius = 164f * s;
        var radius = baseRadius * MathF.Max(0.05f, introPop);

        // ---- Atmospheric stage layer behind the wheel ----
        if (!impacted)
        {
            // Arcane astrolabe halo + decelerating geometric compass rings & speed streaks during spin.
            Glow(dl, wheelCenter, (226f + 46f * spinSpeed) * s, Fade(GoldBright, fadeIn * (0.14f + 0.13f * spinSpeed)), 36);
            float haloR = radius + (24f + 6f * MathF.Sin(elapsed * 4.2f)) * s;
            dl.AddCircle(wheelCenter, haloR, Fade(GoldBright, fadeIn * (0.28f + 0.20f * spinSpeed)), 64, 1.4f * s);
            dl.AddCircle(wheelCenter, haloR + 10f * s, Fade(CyanBright, fadeIn * spinSpeed * 0.32f), 64, 1.1f * s);
            if (_ui is { } kit)
            {
                if (spinSpeed > 0.05f)
                    kit.Center(dl, "shop_gene_effect04_add", wheelCenter, 1.42f * s, Fade(GoldBright, fadeIn * spinSpeed * 0.38f));
                kit.Center(dl, "shop_gene_effect02_add", wheelCenter, 1.75f * s, Fade(GoldBright, fadeIn * 0.28f));
            }
        }
        else if (isWin)
        {
            // WIN ONLY (strict Anti-LDW): soft white-gold & emerald-gold rays + native shockwave + coin fountain.
            const int rayCount = 24;
            var raySpin = postImpact * 0.18f;
            var rayPower = 0.24f + 0.28f * MathF.Exp(-postImpact * 2.2f);
            var rayLen = MathF.Max(size.X, size.Y) * 0.62f;
            for (int i = 0; i < rayCount; i++)
            {
                var a = raySpin + i * (MathF.Tau / rayCount);
                var half = (MathF.Tau / rayCount) * (i % 2 == 0 ? 0.22f : 0.11f);
                var col = i % 3 == 0 ? White : i % 2 == 0 ? GoldBright : Green89;
                var core = Fade(col, rayPower * (i % 2 == 0 ? 0.85f : 0.55f));
                TriangleGradient(dl, wheelCenter,
                    wheelCenter + new Vector2(MathF.Cos(a - half), MathF.Sin(a - half)) * rayLen,
                    wheelCenter + new Vector2(MathF.Cos(a + half), MathF.Sin(a + half)) * rayLen,
                    core, Fade(col, 0f), Fade(col, 0f));
            }
            Glow(dl, wheelCenter, (250f + 85f * impactProg) * s, Fade(GoldBright, 0.32f + 0.18f * MathF.Exp(-postImpact * 2.5f)), 40);
            float winRingR = radius + (24f + 5f * MathF.Sin(postImpact * 3.5f)) * s;
            dl.AddCircle(wheelCenter, winRingR, Fade(GoldBright, 0.55f), 64, 1.8f * s);
            dl.AddCircle(wheelCenter, winRingR + 10f * s, Fade(Cream99, 0.26f), 64, 1.1f * s);

            if (_ui is { } kit)
            {
                kit.Center(dl, "shop_gene_particle01_add", wheelCenter, 1.15f * s, Fade(GoldBright, 0.45f));
                if (postImpact < 0.72f)
                {
                    float sw = postImpact / 0.72f;
                    float inv = 1f - sw;
                    kit.Center(dl, "rslt_cmn_icon_box_effect01", wheelCenter, (0.9f + 2.8f * EaseOutCubic(sw)) * s, Fade(White, inv));
                    kit.Center(dl, "rslt_cmn_icon_box_effect02", wheelCenter, (1.4f + 1.3f * sw) * s, Fade(GoldBright, inv * inv));
                    kit.Center(dl, "shop_gene_effect05_add", wheelCenter, (0.85f + 0.55f * EaseOutCubic(sw)) * s, Fade(GoldBright, inv * 0.75f));
                }
            }
            else if (postImpact < 0.72f)
            {
                float sw = postImpact / 0.72f;
                float inv = 1f - sw;
                dl.AddCircle(wheelCenter, (radius + sw * 310f * s), Fade(GoldBright, inv * 0.85f), 64, (4.5f * inv + 1f) * s);
            }
        }
        else if (isBust)
        {
            // BUST (strict Anti-LDW): crimson warning vignette & fracture seams, zero gold rays or sparkles.
            float pulse = MathF.Exp(-postImpact * 2.6f);
            Glow(dl, wheelCenter, (220f + 120f * pulse) * s, Fade(Crimson, 0.22f + 0.28f * pulse), 36);
            if (postImpact < 0.60f)
            {
                float t = postImpact / 0.60f;
                float inv = 1f - t;
                dl.AddCircle(wheelCenter, radius + t * 185f * s, Fade(CrimsonBright, inv * 0.72f), 48, (3.2f * inv + 1f) * s);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * (MathF.Tau / 8f) + 0.22f;
                    var p0 = wheelCenter + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (radius * 0.42f);
                    var pMid = wheelCenter + new Vector2(MathF.Cos(a + 0.08f), MathF.Sin(a + 0.08f)) * (radius * (0.78f + 0.22f * t));
                    var p1 = wheelCenter + new Vector2(MathF.Cos(a - 0.04f), MathF.Sin(a - 0.04f)) * (radius * (1.08f + 0.35f * t));
                    dl.AddLine(p0, pMid, Fade(CrimsonBright, inv * 0.88f), (2.6f * inv + 1f) * s);
                    dl.AddLine(pMid, p1, Fade(Rose61, inv * 0.75f), (1.8f * inv + 0.8f) * s);
                }
            }
        }
        else
        {
            // PUSH (strict Anti-LDW): calm cool frost-silver ring settle, zero rays/coins/celebration.
            Glow(dl, wheelCenter, 210f * s, Fade(Slate81, 0.16f), 32);
            if (postImpact < 0.50f)
            {
                float t = postImpact / 0.50f;
                float inv = 1f - t;
                dl.AddCircle(wheelCenter, radius + t * 95f * s, Fade(Slate89, inv * 0.55f), 48, (2.2f * inv + 0.8f) * s);
            }
        }

        // ---- Header title ribbon ----
        var titleY = 50f * s;
        string headerTitle = !impacted ? "ALTAR OF FORTUNE"
            : isWin ? "FORTUNE FAVORS YOU!"
            : isBust ? "FORTUNE SHATTERED"
            : "SEAL RETURNED";
        string headerSub = !impacted ? $"FATE WHEEL TURNS  ·  STAKE {ceremony.Stake:N0} GOLD"
            : isWin ? $"STAKE DOUBLED  ·  +{ceremony.NetGold:N0} GOLD"
            : isBust ? $"BUST  ·  -{ceremony.Stake:N0} GOLD  ·  CURSED WAVE INCOMING"
            : "PUSH  ·  STAKE RETURNED";
        uint titleCol = !impacted ? GoldBright : isWin ? GoldBright : isBust ? CrimsonBright : Slate94;
        uint ruleCol = !impacted ? Gold : isWin ? GoldBright : isBust ? Crimson : Slate75;

        var tsz = Font.Title40 * s;
        var tw = MeasureSpaced(_title, tsz, headerTitle, 3.8f * s);
        FadePlate(dl, new Vector2(midX - tw * 0.5f - 150f * s, titleY - 10f * s), new Vector2(midX + tw * 0.5f + 150f * s, titleY + 52f * s),
            Fade(Tint(Navy18, 175), fadeIn), 0.3f, 0.3f, 0f);
        TextSpaced(dl, _title, tsz, new Vector2(midX - tw * 0.5f, titleY), Fade(titleCol, fadeIn), headerTitle, 3.8f * s, Fade(HudShadow, fadeIn));
        DrawOrnateRule(dl, new Vector2(midX - tw * 0.5f - 110f * s, titleY + 50f * s), new Vector2(midX + tw * 0.5f + 110f * s, titleY + 50f * s),
            Fade(ruleCol, fadeIn), 1.4f * s, s);
        var stw = MeasureSpaced(_small, Font.Caption * s, headerSub, 2.2f * s);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(midX - stw * 0.5f, titleY + 60f * s), Fade(isBust && impacted ? CrimsonBright : isWin && impacted ? GoldBright : HudSoft, fadeIn), headerSub, 2.2f * s);

        // ---- Coin fountain behind/around wheel ONLY on Win ----
        if (impacted && isWin)
            DrawWagerWinCoins(dl, wheelCenter, postImpact, s, ceremony.VisualSeed);

        // ---- The Ornate Relink Astrolabe Fate Wheel ----
        DrawWagerWheel(dl, wheelCenter, radius, wheelAngle, currentSector.Index, ceremony, impacted, postImpact, fadeIn, s, spinSpeed);

        // ---- Result Plaque (or live odds strip while spinning) ----
        var plaqueTop = wheelCenter.Y + baseRadius + 34f * s;
        DrawWagerResultPlaque(dl, midX, plaqueTop, ceremony, elapsed, impacted, postImpact, fadeIn, s);

        // ---- Claim button & Legend ----
        bool claimReady = WagerRevealTiming.IsClaimReady(elapsed);
        bool canSkip = WagerRevealTiming.CanSkip(elapsed);
        DrawWagerCeremonyClaim(dl, size, s, ceremony, claimReady, canSkip);

        if (drawPointer)
        {
            var mouse = ReadMouseInDisplaySpace(size);
            if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
                Pointer(dl, mouse, s, claimReady || canSkip ? 1f : 0.45f);
        }
    }

    private void DrawWagerWheel(
        ImDrawListPtr dl,
        Vector2 c,
        float radius,
        float wheelAngleDeg,
        int activeSectorIndex,
        WagerCeremony ceremony,
        bool impacted,
        float postImpact,
        float alpha,
        float s,
        float spinSpeed)
    {
        // Motion blur: at speed the wedges run together. Separate colours would strobe above three flashes a second.
        float blur = Math.Clamp(spinSpeed * 2.2f, 0f, 1f);
        const float Deg2Rad = MathF.PI / 180f;
        var bezelR = radius + 16f * s;

        // Ground shadow & outer ornate navy-gold compass housing.
        dl.AddCircleFilled(c + new Vector2(0, 6f * s), bezelR + 4f * s, Fade(Tint(Navy12, 175), alpha), 64);
        dl.AddCircleFilled(c, bezelR, Fade(Tint(Navy18, 246), alpha), 64);
        dl.AddCircle(c, bezelR, Fade(GoldBright, 0.92f * alpha), 64, 2.6f * s);
        dl.AddCircle(c, bezelR - 4.5f * s, Fade(GoldDeep, 0.85f * alpha), 64, 1.2f * s);
        dl.AddCircle(c, radius + 2f * s, Fade(Gold, 0.85f * alpha), 64, 1.6f * s);

        // Cardinal diamond studs on outer housing (E/S/W; N hosts the hinged pointer).
        for (int k = 1; k < 4; k++)
        {
            float a = -MathF.PI * 0.5f + k * (MathF.PI * 0.5f);
            var p = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (bezelR - 2f * s);
            DrawDiamond(dl, p, 5.5f * s, 5.5f * s, Fade(GoldBright, alpha), Fade(Umber25, alpha), 1.1f * s);
        }

        // 12 true-proportion wedges: 4x Win (37.8° = 42%), 4x Push (22.5° = 25%), 4x Bust (29.7° = 33%).
        var sectors = WagerRevealTiming.Sectors;
        for (int i = 0; i < sectors.Length; i++)
        {
            var sec = sectors[i];
            bool active = i == activeSectorIndex;
            bool lockFlash = active && impacted;
            float a0 = -MathF.PI * 0.5f + (sec.StartDeg + wheelAngleDeg) * Deg2Rad;
            float a1 = -MathF.PI * 0.5f + (sec.StartDeg + sec.SweepDeg + wheelAngleDeg) * Deg2Rad;

            var (innerCol, outerCol, rimCol, label) = sec.Outcome switch
            {
                WagerResultKind.Win => (Green41, Green65, GoldBright, "2×"),
                WagerResultKind.Bust => (Rose34, Red48, CrimsonBright, "0×"),
                _ => (Slate36, Slate55, Slate89, "1×"),
            };
            if (blur > 0f)
            {
                innerCol = Lerp(innerCol, Slate36, blur * 0.92f);
                outerCol = Lerp(outerCol, Slate55, blur * 0.92f);
                rimCol = Lerp(rimCol, GoldBright, blur);
            }
            if (active)
            {
                float boost = (lockFlash ? 0.34f : 0.22f) * (1f - blur);
                innerCol = Lerp(innerCol, rimCol, boost * 0.7f);
                outerCol = Lerp(outerCol, White, boost);
            }
            else if (impacted)
            {
                // Dim non-winning wedges slightly after lock-in so the landed wedge reads immediately.
                innerCol = Lerp(innerCol, Navy18, 0.36f);
                outerCol = Lerp(outerCol, Navy18, 0.32f);
            }

            const int subSteps = 6;
            for (int step = 0; step < subSteps; step++)
            {
                float t0 = a0 + (a1 - a0) * (step / (float)subSteps);
                float t1 = a0 + (a1 - a0) * ((step + 1) / (float)subSteps);
                var p0 = c + new Vector2(MathF.Cos(t0), MathF.Sin(t0)) * radius;
                var p1 = c + new Vector2(MathF.Cos(t1), MathF.Sin(t1)) * radius;
                TriangleGradient(dl, c, p0, p1, Fade(innerCol, alpha), Fade(outerCol, alpha), Fade(outerCol, alpha));
                // Subtle luminous outer rim arc on active sector.
                if (active)
                {
                    var r0 = c + new Vector2(MathF.Cos(t0), MathF.Sin(t0)) * (radius - 5f * s);
                    var r1 = c + new Vector2(MathF.Cos(t1), MathF.Sin(t1)) * (radius - 5f * s);
                    QuadGradient(dl, r0, p0, p1, r1, Fade(rimCol, 0.35f * alpha * (1f - blur)), Fade(rimCol, 0.95f * alpha * (1f - blur)), Fade(rimCol, 0.95f * alpha * (1f - blur)), Fade(rimCol, 0.35f * alpha * (1f - blur)));
                }
            }

            // Sector multiplier badge (2× / 1× / 0×) centered radially in the wedge.
            float midA = (a0 + a1) * 0.5f;
            var lblCenter = c + new Vector2(MathF.Cos(midA), MathF.Sin(midA)) * (radius * 0.72f);
            var fsz = (active ? Font.Value : Font.Label) * s;
            var lsz = Measure(_body, fsz, label);
            uint txtCol = active ? White : sec.Outcome == WagerResultKind.Win ? GoldBright : sec.Outcome == WagerResultKind.Bust ? Rose90b : Slate94;
            HudLabel(dl, _body, fsz, lblCenter - lsz * 0.5f, Fade(txtCol, (impacted && !active ? 0.62f * alpha : alpha) * (1f - 0.8f * blur)), label, s * 0.8f, bold: active);
        }

        // Gold spoke dividers & 12 brass diamond pegs around the perimeter.
        for (int i = 0; i < sectors.Length; i++)
        {
            float a = -MathF.PI * 0.5f + (sectors[i].StartDeg + wheelAngleDeg) * Deg2Rad;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            dl.AddLine(c + dir * (radius * 0.34f), c + dir * radius, Fade(GoldBright, 0.72f * alpha), 1.5f * s);
            var peg = c + dir * (radius + 3f * s);
            DrawDiamond(dl, peg, 4.2f * s, 4.2f * s, Fade(Amber97, alpha), Fade(GoldDeep, alpha), 1.1f * s);
        }

        // Inner frosted-navy astrolabe hub medallion.
        float hubR = radius * 0.355f;
        dl.AddCircleFilled(c + new Vector2(0, 2f * s), hubR + 2f * s, Fade(Tint(Navy12, 190), alpha), 36);
        dl.AddCircleFilled(c, hubR, Fade(Tint(Navy18, 248), alpha), 36);
        uint hubRim = !impacted ? GoldBright : ceremony.IsCelebratory ? GoldBright : ceremony.Outcome == WagerResultKind.Bust ? CrimsonBright : Slate87b;
        dl.AddCircle(c, hubR, Fade(hubRim, alpha), 36, 2.4f * s);
        dl.AddCircle(c, hubR - 5f * s, Fade(hubRim, 0.45f * alpha), 32, 1.1f * s);
        DrawDiamond(dl, c, hubR * 0.72f, hubR * 0.72f, 0, Fade(hubRim, 0.30f * alpha), 1.0f * s);

        if (!impacted)
        {
            Coin(dl, c - new Vector2(0, 12f * s), 12f * s, s, alpha);
            var stakeLbl = $"{ceremony.Stake:N0} G";
            var sw = Measure(_body, Font.Body * s, stakeLbl).X;
            HudLabel(dl, _body, Font.Body * s, new Vector2(c.X - sw * 0.5f, c.Y + 8f * s), Fade(GoldBright, alpha), stakeLbl, s, bold: true);
        }
        else
        {
            float hubPop = EaseOutBack(Math.Clamp(postImpact / 0.24f, 0f, 1f));
            string multTxt = ceremony.Outcome == WagerResultKind.Win ? "2.0×" : ceremony.Outcome == WagerResultKind.Bust ? "0×" : "1.0×";
            var msz = Font.Title36 * s * float.Lerp(0.65f, 1.0f, hubPop);
            var mDim = Measure(_num, msz, multTxt);
            var (mTop, mBot) = ceremony.IsCelebratory
                ? (Cream99, Gold)
                : ceremony.Outcome == WagerResultKind.Bust
                    ? (Rose90b, Crimson)
                    : (Gray98, Slate81);
            ChromeText(dl, _num, msz, c - mDim * 0.5f, multTxt, alpha, mTop, mBot, Tint(Navy18, 240), 1.5f * s);
        }

        // Hinged 12-o'clock Relink diamond pointer needle (kicks back when pegs pass under it).
        float kickRad = _wagerPegKickAge < 0.12f
            ? -0.24f * MathF.Sin((_wagerPegKickAge / 0.12f) * MathF.PI)
            : 0f;
        var pivot = new Vector2(c.X, c.Y - bezelR - 6f * s);
        Vector2 Rot(float x, float y)
        {
            float cs = MathF.Cos(kickRad), sn = MathF.Sin(kickRad);
            return pivot + new Vector2(x * cs - y * sn, x * sn + y * cs);
        }
        var nTop = Rot(0f, -10f * s);
        var nRight = Rot(14f * s, 6f * s);
        var nTip = Rot(0f, 34f * s);
        var nLeft = Rot(-14f * s, 6f * s);
        var sh = new Vector2(0f, 3f * s);
        dl.AddQuadFilled(nTop + sh, nRight + sh, nTip + sh, nLeft + sh, Fade(Tint(Navy12, 180), alpha));
        dl.AddQuadFilled(nTop, nRight, nTip, nLeft, Fade(Cream99, alpha));
        dl.AddQuad(nTop, nRight, nTip, nLeft, Fade(GoldDeep, alpha), 1.8f * s);
        DrawDiamond(dl, Rot(0f, 7f * s), 5.5f * s, 7.5f * s, Fade(hubRim, alpha), Fade(Tint(White, 220), alpha), 1.0f * s);
        if (impacted && ceremony.IsCelebratory)
            DrawSparkle(dl, nTip, (8f + 3f * MathF.Sin(postImpact * 6f)) * s, GoldBright, 0.7f);
    }

    private void DrawWagerWinCoins(ImDrawListPtr dl, Vector2 origin, float postImpact, float s, int seed)
    {
        const int count = 36;
        var gravity = 580f * s;
        for (int i = 0; i < count; i++)
        {
            uint h = (uint)(seed * 73856093 ^ i * 19349663 ^ 0x27d4eb2d);
            h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
            var r1 = (h & 0xFFFF) / 65535f;
            var r2 = ((h >> 16) & 0xFFFF) / 65535f;
            var delay = (i % 6) * 0.045f;
            var life = 1.55f + r2 * 0.75f;
            var t = (postImpact - delay) % life;
            if (postImpact < delay || t < 0f || postImpact - t > 2.0f) continue;
            var angle = -MathF.PI * 0.5f + (r1 - 0.5f) * 1.55f;
            var speed = (280f + r2 * 310f) * s;
            var pos = new Vector2(origin.X + MathF.Cos(angle) * speed * t, origin.Y + MathF.Sin(angle) * speed * t + 0.5f * gravity * t * t);
            var alpha = Math.Clamp(1f - (t / life) * (t / life), 0f, 1f);
            if (alpha <= 0.04f) continue;
            if (i % 4 == 0)
            {
                var sp = i % 8 == 0 ? "cmn_win_effect06_add" : "cmn_win_effect04_add";
                if (_ui is not { } fx || !fx.Center(dl, sp, pos, (0.20f + 0.15f * r2) * s, Fade(GoldBright, alpha)))
                    DrawSparkle(dl, pos, (4.5f + 4.5f * r2) * s, Fade(GoldBright, alpha), 0.5f);
                continue;
            }
            var coinR = (6.5f + 3.2f * r2) * s;
            var spinX = MathF.Max(0.22f, MathF.Abs(MathF.Cos(t * (7f + r1 * 8f) + i)));
            var radii = new Vector2(coinR * spinX, coinR);
            if (_ui is { } kit && kit.Image(dl, "cmn_main_coin01", pos - radii * 1.25f, pos + radii * 1.25f, Fade(White, alpha)))
                continue;
            dl.AddEllipseFilled(pos, radii, Fade(Gold, alpha), 0f, 14);
            dl.AddEllipse(pos, radii, Fade(GoldBright, alpha), 0f, 14, 1.3f * s);
        }
    }

    private void DrawWagerResultPlaque(ImDrawListPtr dl, float midX, float topY, WagerCeremony ceremony, float elapsed, bool impacted, float postImpact, float fadeIn, float s)
    {
        if (!impacted)
        {
            // Honest live odds strip beneath the spinning wheel.
            var info = $"42% WIN (2.0×)   ·   25% PUSH (1.0×)   ·   33% BUST (0×)   ·   STAKE {ceremony.Stake:N0} G";
            var iw = Measure(_small, Font.Caption * s, info).X;
            var w = Math.Max(520f * s, iw + 84f * s);
            var h = 42f * s;
            var pMin = new Vector2(midX - w * 0.5f, topY + 18f * s);
            var pMax = pMin + new Vector2(w, h);
            FadePlate(dl, pMin, pMax, Fade(Tint(Navy18, 198), fadeIn), 0.18f, 0.18f, 10f * s);
            Text(dl, _small, Font.Caption * s, new Vector2(midX - iw * 0.5f, pMin.Y + (h - 14.5f * s) * 0.5f), Fade(HudSoft, fadeIn), info);
            return;
        }

        float pT = Math.Clamp(postImpact / 0.28f, 0f, 1f);
        float pop = EaseOutBack(pT);
        float alpha = Math.Clamp(pT * 2.2f, 0f, 1f);
        float wCard = 580f * s * float.Lerp(0.86f, 1.0f, pop);
        float hCard = 114f * s * float.Lerp(0.86f, 1.0f, pop);
        var center = new Vector2(midX, topY + 58f * s);
        var min = center - new Vector2(wCard * 0.5f, hCard * 0.5f);
        var max = center + new Vector2(wCard * 0.5f, hCard * 0.5f);

        bool isWin = ceremony.IsCelebratory && ceremony.Outcome == WagerResultKind.Win;
        bool isBust = ceremony.Outcome == WagerResultKind.Bust;

        var frostStyle = isWin ? Frost.Gold : isBust ? Frost.Dim : Frost.Normal;
        FrostPanel(dl, min, max, s, frostStyle, alpha);
        DrawOrnateFrame(dl, min, max, 0, Fade(isWin ? InkGold : isBust ? InkRed : InkFaint, 0.9f * alpha), s, 5f, 24f);
        if (isWin && postImpact < 0.65f && _ui is { } kit)
            kit.Center(dl, "shop_gene_flare01_add", new Vector2(midX, min.Y + 4f * s), 1.25f * s, Fade(GoldBright, (1f - postImpact / 0.65f) * 0.85f));

        // Net Gold delta readout (rolls smoothly after impact).
        long shownNet = WagerRevealTiming.DisplayedNetGold(elapsed, ceremony.NetGold);
        string deltaTxt = isWin ? $"+{shownNet:N0}" : isBust ? $"-{Math.Abs(shownNet):N0}" : "0";
        string suffix = isWin ? "GOLD WON" : isBust ? "GOLD LOST" : "GOLD NET  ·  STAKE RETURNED";
        var numSize = Font.Title40 * s;
        var fontNumW = Measure(_num, numSize, deltaTxt).X;
        var chromeNumW = ChromeNumberWidth(deltaTxt, numSize * 1.3f);
        var visualNumW = MathF.Max(fontNumW, chromeNumW);
        var sufSize = Font.Label * s;
        var sufW = MeasureSpaced(_small, sufSize, suffix, 1.8f * s);
        var rowW = 30f * s + visualNumW + 18f * s + sufW;
        var rx = midX - rowW * 0.5f;
        var rowMidY = min.Y + 42f * s;

        Coin(dl, new Vector2(rx + 12f * s, rowMidY), 12f * s, s, alpha);
        var (cTop, cBot) = isWin ? (Cream99, Amber81)
            : isBust ? (Rose90b, Red54)
            : (Slate97, Slate75);
        var shift = MathF.Max(0f, (visualNumW - fontNumW) * 0.5f);
        float numYOffset = deltaTxt == "0" ? numSize * 0.46f : numSize * 0.54f;
        ChromeText(dl, _num, numSize, new Vector2(rx + 30f * s + shift, rowMidY - numYOffset), deltaTxt, alpha, cTop, cBot, Tint(Umber25, 235), 1.6f * s);
        TextSpaced(dl, _small, sufSize, new Vector2(rx + 30f * s + visualNumW + 18f * s, rowMidY - sufSize * 0.45f),
            Fade(isWin ? InkGold : isBust ? InkRed : InkSoft, alpha), suffix, 1.8f * s);

        // Sub-line: updated Run Gold + Bust mini-wave warning tag (zero celebration on Push/Bust).
        if (isBust && ceremony.SpawnCursedWave)
        {
            var tagText = $"CURSED WAVE · {ceremony.CursedWaveSeconds}S (+{ceremony.CursedWaveExtraMobs} FOES)";
            var tagW = MeasureHexTag(tagText, s);
            var runTxt = $"Run Gold: {ceremony.GoldAfter:N0}";
            var runW = Measure(_small, Font.Caption * s, runTxt).X;
            var totalSub = runW + 16f * s + tagW;
            var sx = midX - totalSub * 0.5f;
            var sy = max.Y - 34f * s;
            Text(dl, _small, Font.Caption * s, new Vector2(sx, sy + 4f * s), Fade(InkSoft, alpha), runTxt);
            HexTag(dl, new Vector2(sx + runW + 16f * s, sy), tagText, s,
                Fade(Red54, alpha), Fade(Red43, alpha),
                Fade(Rose90b, alpha), Fade(White, alpha));
        }
        else
        {
            var subLine = $"Run Gold: {ceremony.GoldAfter:N0}  ·  Banked Gold untouched";
            var sw = Measure(_small, Font.Caption * s, subLine).X;
            Text(dl, _small, Font.Caption * s, new Vector2(midX - sw * 0.5f, max.Y - 32f * s), Fade(InkSoft, alpha), subLine);
        }
    }

    private void DrawWagerCeremonyClaim(ImDrawListPtr dl, Vector2 size, float s, WagerCeremony ceremony, bool claimReady, bool canSkip)
    {
        if (claimReady)
        {
            bool isWin = ceremony.IsCelebratory && ceremony.Outcome == WagerResultKind.Win;
            bool isBust = ceremony.Outcome == WagerResultKind.Bust;
            var label = isWin ? $"Claim +{ceremony.NetGold:N0} Gold" : isBust ? "Brace for Wave" : "Continue";
            var lsz = Font.Lead * s;
            var keysW = MeasureKeycap("Space", s) + 4f * s + MeasureKeycap("Mouse", s) + 4f * s + MeasurePadGlyph("A", s) + 14f * s;
            var w = Math.Max(380f * s, keysW + Measure(_body, lsz, label).X + 80f * s);
            var h = 50f * s;
            var min = new Vector2(size.X * 0.5f - w * 0.5f, size.Y - 46f * s - h - 20f * s);
            var max = min + new Vector2(w, h);
            _wagerCeremonyClaimRect = new Vector4(min.X, min.Y, max.X, max.Y);

            if (isWin)
            {
                SelectionBar(dl, min, max, s);
                if (_wagerCeremonyClaimHovered) dl.AddRectFilled(min, max, Tint(White, 46), 2f * s);
            }
            else if (isBust)
            {
                dl.AddRectFilledMultiColor(min, max, Tint(Rose34, 240), Tint(Red43, 240), Tint(Rose34, 244), Tint(Rose29, 244));
                dl.AddRect(min, max, Fade(_wagerCeremonyClaimHovered ? White : CrimsonBright, 0.92f), 3f * s, ImDrawFlags.None, 1.6f * s);
                if (_wagerCeremonyClaimHovered) dl.AddRectFilled(min, max, Tint(White, 36), 3f * s);
            }
            else
            {
                dl.AddRectFilledMultiColor(min, max, Tint(Blue32, 238), Tint(Blue37, 238), Tint(Blue27, 242), Tint(Navy26, 242));
                dl.AddRect(min, max, Fade(_wagerCeremonyClaimHovered ? White : CyanBright, 0.85f), 3f * s, ImDrawFlags.None, 1.5f * s);
                if (_wagerCeremonyClaimHovered) dl.AddRectFilled(min, max, Tint(White, 36), 3f * s);
            }

            var x = size.X * 0.5f - (keysW + Measure(_body, lsz, label).X) * 0.5f;
            var ky = min.Y + h * 0.5f;
            x += Keycap(dl, new Vector2(x, ky), "Space", s) + 4f * s;
            x += Keycap(dl, new Vector2(x, ky), "Mouse", s) + 4f * s;
            x += PadGlyph(dl, new Vector2(x, ky), "A", s) + 14f * s;
            TextBold(dl, _body, lsz, new Vector2(x, min.Y + (h - lsz) * 0.5f - 1f * s), White, label, s);
            LegendBar(dl, size, s, [new Prompt(["Mouse", "Space", "Enter", "(A)"], isWin ? "Claim" : "Continue")]);
            return;
        }

        _wagerCeremonyClaimRect = default;
        LegendBar(dl, size, s, [new Prompt(["Mouse", "Space", "Enter"], "Skip reveal", canSkip)]);
    }
}
