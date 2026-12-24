using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Combat HUD in Relink's layout. The stock HUD owns the corners (party top-left, lock-on boss bar top-centre from
/// y ~95, objective and Time Left top-right, notifications mid-left, item wheel bottom-left, skill palette bottom-right),
/// so the Survivors HUD only uses the free bands: a slim run cluster above the boss bar, the loadout strip along the
/// bottom centre, and toasts on the right under the objective.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private const int SlotRowCapacity = 6;
    private const float TownHintSeconds = 10f;
    private const float ToastSeconds = 4.5f;
    private readonly Vector4[] _cardRects = new Vector4[12];
    private int _cardRectCount;
    private string _toastText = string.Empty;
    private int _toastKind;
    private float _toastAge = 99f;
    private bool _toastLive;
    private UnlockToastView? _shownUnlock;
    private float _unlockAge;

    private void Draw(Vector2 size, HudState hud, bool modalActive, bool town, bool nativeConfluxActive)
    {
        var draw = ImGui.GetForegroundDrawList();
        var scale = Math.Clamp(Math.Min(size.X / 1920f, size.Y / 1080f), 0.55f, 2f);

        if (town)
        {
            if (modalActive && hud.ActiveDifficultySelect is { } diffSelect)
                DrawDifficultySelect(draw, size, scale, diffSelect, hud.TownName);
            else if (modalActive) DrawTownHub(draw, size, scale, hud);
            else _cardRectCount = 0;
            return;
        }

        var offerOpen = modalActive || nativeConfluxActive;
        if (!offerOpen)
            DrawMarkers(draw, size, scale, hud.Markers ?? []);

        var menuOpen = modalActive && (hud.ActiveRuneShop is not null || hud.ActiveMasteryShop is not null || hud.ActiveRolanShop is not null || hud.ActiveWager is not null || hud.ActiveWagerCeremony is not null || hud.ActiveTreasure is not null || hud.Cards.Length > 0 || hud.BriefingOpen || hud.VictorySummary is not null);
        if (!menuOpen)
        {
            if (!_animDebugOpen || !IsAnimPreviewActive)
            {
                DrawRunCluster(draw, size, scale, hud);
                DrawPartyShields(draw, scale, hud);
                DrawLoadout(draw, size, scale, hud.AttackSlots ?? [], hud.PassiveSlots ?? [], hud.PartyRunes);
                DrawCustomMasteryStatuses(draw, size, scale, hud.CustomMasteryStatuses);
                DrawSierokarteCutIn(draw, size, scale, hud);
                DrawHistoriathCutIn(draw, size, scale, hud);
                DrawRolanCutIn(draw, size, scale, hud);
                DrawToast(draw, size, scale, offerOpen ? string.Empty : hud.Banner, hud.BannerKind);
                if (!offerOpen) DrawUnlockToast(draw, size, scale, hud.UnlockToast);
                if (_diagnosticsOpen)
                    DrawDiagnostics(draw, size, scale, hud);
            }
            if (_animDebugOpen)
                DrawAnimDebugOverlay(draw, size, scale);
            else if (_vfxDebugOpen)
                DrawVfxDebugPanel(draw, size, scale);
            else if (hud.Sandbox is { Active: true } sandbox)
            {
                if (_trainingDockOpen)
                    DrawTrainingDock(draw, size, scale, hud, sandbox);
                else
                    DrawTrainingCollapsedBadge(draw, size, scale, sandbox);
            }
            DrawPayoutNotice(draw, size, scale, hud.Payout, 236f * scale);
        }

        if (modalActive)
        {
            if (hud.ActiveRuneShop is { } runeShop)
            {
                _cardRectCount = 0;
                DrawRuneShop(draw, size, scale, hud, runeShop);
            }
            else if (hud.ActiveMasteryShop is { } masteryShop)
            {
                _cardRectCount = 0;
                DrawMasteryShop(draw, size, scale, hud, masteryShop);
            }
            else if (hud.ActiveRolanShop is { } rolanShop)
            {
                _cardRectCount = 0;
                DrawRolanShop(draw, size, scale, rolanShop);
            }
            else if (hud.ActiveWager is { } wager)
            {
                _cardRectCount = 0;
                DrawWagerModal(draw, size, scale, wager);
            }
            else if (hud.ActiveWagerCeremony is { } wagerCeremony)
            {
                _cardRectCount = 0;
                DrawWagerCeremony(draw, size, scale, wagerCeremony);
            }
            else if (hud.ActiveTreasure is { } treasure)
            {
                _cardRectCount = 0;
                DrawTreasureCeremony(draw, size, scale, treasure);
            }
            else if (hud.BriefingOpen && !nativeConfluxActive)
            {
                _cardRectCount = 0;
                DrawBriefing(draw, size, scale, hud);
            }
            else if (hud.Cards.Length > 0)
                DrawDraft(draw, size, scale, hud);
            else if (hud.VictorySummary is { } victorySummary)
            {
                _cardRectCount = 0;
                DrawVictorySummary(draw, size, scale, victorySummary, payout: hud.Payout);
            }
            else
                _cardRectCount = 0;
        }
        else
            _cardRectCount = 0;
        DrawPickedCard(draw, scale);
    }

    private static string? PayoutNotice(EarnedGoldPayoutState payout, bool inTown) => payout switch
    {
        EarnedGoldPayoutState.Queued => inTown ? "Gold pending. Reopen F4 to retry." : "Gold pending. Open F4 in town to retry.",
        EarnedGoldPayoutState.Unsaved => inTown ? "Gold not saved. Keep Relink open; reopen F4 to retry."
            : "Gold not saved. Keep Relink open; open F4 in town to retry.",
        _ => null,
    };

    private void DrawPayoutNotice(ImDrawListPtr dl, Vector2 size, float s, EarnedGoldPayoutState payout, float top)
    {
        if (PayoutNotice(payout, inTown: false) is not { } text) return;
        var col = payout == EarnedGoldPayoutState.Unsaved ? CrimsonBright : GoldBright;
        float fs = Font.Head24 * s;
        var textSize = Measure(_body, fs, text);
        var pos = new Vector2((size.X - textSize.X) * 0.5f, top + 8f * s);
        var min = new Vector2(pos.X - 24f * s, top);
        var max = new Vector2(pos.X + textSize.X + 24f * s, top + 40f * s);
        FadePlate(dl, min, max, Tint(Navy18, 232), 0.12f, 0.12f);
        DrawOrnateRule(dl, new Vector2(min.X + 8f * s, max.Y), new Vector2(max.X - 8f * s, max.Y), col, s, s);
        HudLabel(dl, _body, fs, pos, HudText, text, s, bold: true);
    }

    // ---- top-centre run cluster: survival clock, foes/bosses, gold, level + XP ----

    private void DrawRunCluster(ImDrawListPtr dl, Vector2 screen, float s, HudState hud)
    {
        var cx = screen.X * 0.5f;
        var y0 = 6f * s;
        var halfW = 392f * s;

        // Translucent plate fading out to both sides, with a gold rule underneath (objective-panel style).
        FadePlate(dl, new Vector2(cx - halfW, y0), new Vector2(cx + halfW, y0 + 54f * s), Tint(Navy18, 188), 0.4f, 0.4f);
        DrawOrnateRule(dl, new Vector2(cx - halfW * 0.82f, y0 + 54f * s), new Vector2(cx + halfW * 0.82f, y0 + 54f * s), Fade(Gold, 0.55f), 1.1f * s, s);

        // Centre: state caption and the countdown to victory (the stock "Time Left" counts the quest limit instead).
        var remaining = (int)Math.Ceiling(Math.Clamp(hud.DurationSeconds - hud.ActiveSeconds, 0, Math.Max(0, hud.DurationSeconds)));
        var (caption, captionCol) = RunCaption(hud);
        var capSize = Font.Caption * s;
        var capW = MeasureSpaced(_small, capSize, caption, 2.2f * s);
        TextSpaced(dl, _small, capSize, new Vector2(cx - capW * 0.5f, y0 + 2f * s), captionCol, caption, 2.2f * s, Fade(HudShadow, 0.8f));
        var clock = $"{remaining / 60:00}:{remaining % 60:00}";
        var clockSize = Font.Title36 * s;
        var clockW = Measure(_body, clockSize, clock).X;
        HudLabel(dl, _body, clockSize, new Vector2(cx - clockW * 0.5f, y0 + 14f * s), remaining <= 60 && hud.Status == "Combat" ? GoldBright : HudText, clock, s, bold: true);

        // Difficulty tag sits in the free left lane of the top plate, clear of the clock, wings and stock boss bar.
        if (hud.ActiveDifficulty != QuestDifficulty.Standard)
        {
            var (diffLabel, diffLeft, diffRight, diffRim) = hud.ActiveDifficulty switch
            {
                QuestDifficulty.VeryHard => ("VERY HARD", Amber74, Amber55, GoldBright),
                QuestDifficulty.Insanity => ("INSANITY", Crimson, Rose34, CrimsonBright),
                QuestDifficulty.Ultimate => ("ULTIMATE", Violet48, Rose29, GoldBright),
                _ => ("STANDARD", Blue43, Blue32, CyanBright),
            };
            HexTag(dl, new Vector2(cx - halfW + 18f * s, y0 + 2f * s), diffLabel, s, diffLeft, diffRight, diffRim, HudText, exactColors: true);
        }

        // Left wing: foes and bosses.
        var lx = cx - 96f * s;
        var line1 = y0 + 9f * s;
        var line2 = y0 + 33f * s;
        var foes = $"{hud.Enemies:N0}";
        var foesW = Measure(_body, Font.Lead * s, foes).X;
        HudLabel(dl, _body, Font.Lead * s, new Vector2(lx - foesW, line1), HudText, foes, s, bold: true);
        var foesLabelW = MeasureSpaced(_small, Font.Caption * s, "FOES", 1.6f * s);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(lx - foesW - 8f * s - foesLabelW, line1 + 6f * s), HudMuted, "FOES", 1.6f * s, Fade(HudShadow, 0.8f));
        CrossedBlades(dl, new Vector2(lx - foesW - 24f * s - foesLabelW, line1 + 12f * s), 7f * s, HudSoft, s);
        var bossText = BossLine(hud);
        var bossCol = hud.Bosses > 0 ? CrimsonBright : HudMuted;
        var bossW = Measure(_small, Font.Label * s, bossText).X;
        HudLabel(dl, _small, Font.Label * s, new Vector2(lx - bossW, line2), bossCol, bossText, s);
        if (hud.Bosses > 0) DrawDiamond(dl, new Vector2(lx - bossW - 9f * s, line2 + 8f * s), 4f * s, 4f * s, Crimson, CrimsonBright, 1f * s);

        // Right wing: gold and defeated count.
        var rx = cx + 96f * s;
        Coin(dl, new Vector2(rx + 8f * s, line1 + 12f * s), 8f * s, s);
        HudLabel(dl, _body, Font.Lead * s, new Vector2(rx + 22f * s, line1), GoldBright, $"{hud.Gold:N0}", s, bold: true);
        var ko = $"KO {hud.Defeated:N0}" + (hud.PartyCount > 1 ? $"  ·  Party {hud.PartyCount}" : string.Empty);
        HudLabel(dl, _small, Font.Label * s, new Vector2(rx + 2f * s, line2), HudMuted, ko, s);

        // Level diamond and XP bar (chevron-tipped like the stock gauges).
        var barY = y0 + 66f * s;
        var bx0 = cx - 330f * s;
        var bx1 = cx + 360f * s;
        var ratio = hud.NextLevelExperience > 0 ? Math.Clamp((float)hud.Experience / hud.NextLevelExperience, 0, 1) : 0;
        bool feverActive = hud.Rewards is { FeverActive: true };
        Gauge(dl, bx0, bx1, barY, 5f * s, ratio,
            feverActive ? Bronze72 : Blue63,
            feverActive ? Amber91 : Sky91, s);
        if (feverActive)
        {
            var pulse = 0.55f + 0.25f * MathF.Sin(_animTime * 6.5f);
            dl.AddRect(new Vector2(bx0 - 3f * s, barY - 6f * s), new Vector2(bx1 + 3f * s, barY + 6f * s), Fade(Amber87, pulse * 0.55f), 5f * s, ImDrawFlags.None, 4f * s);
            dl.AddRect(new Vector2(bx0 - 1f * s, barY - 4f * s), new Vector2(bx1 + 1f * s, barY + 4f * s), Fade(Amber93c, pulse * 0.85f), 4f * s, ImDrawFlags.None, 1.1f * s);
        }
        LevelDiamond(dl, new Vector2(bx0 - 22f * s, barY), 15f * s, Math.Max(1, hud.Level), s);

        if (hud.Rewards is { } rw)
        {
            // Endowed-progress pity pips: slim micro-row centered at y = 83*s, ending above y = 88*s (boss bar owns y >= 95*s).
            int hard3 = Math.Max(1, rw.Hard3);
            int hard5 = Math.Max(1, rw.Hard5);
            const float pipAlpha = 0.80f;
            var pipSize = Font.Caption * s;
            var pipY = 83f * s;
            var pipLabelY = pipY - pipSize * 0.56f;
            var label3W = Measure(_small, pipSize, "3×").X;
            var label5W = Measure(_small, pipSize, "5×").X;
            float d3Step = 6.5f * s, d5Step = 4.5f * s;
            float d3Rx = 2.1f * s, d3Ry = 3.0f * s;
            float d5Rx = 1.6f * s, d5Ry = 2.4f * s;
            float group3W = label3W + 4f * s + (hard3 - 1) * d3Step + d3Rx * 2f;
            float group5W = label5W + 4f * s + (hard5 - 1) * d5Step + d5Rx * 2f;
            float groupGap = 14f * s;
            var pipX = cx - (group3W + groupGap + group5W) * 0.5f;
            Text(dl, _small, pipSize, new Vector2(pipX, pipLabelY), Fade(GoldBright, pipAlpha), "3×");
            pipX += label3W + 4f * s + d3Rx;
            float pulse3 = 0.85f + 0.15f * MathF.Sin(_animTime * 6f);
            float pulse5 = 0.85f + 0.15f * MathF.Sin(_animTime * 6f);
            bool ready3 = rw.Dry3 >= rw.Hard3;
            bool ready5 = rw.Dry5 >= rw.Hard5;
            for (int i = 0; i < hard3; i++)
            {
                var c = new Vector2(pipX + i * d3Step, pipY);
                if (i < rw.Dry3)
                    DrawDiamond(dl, c, d3Rx, d3Ry, Fade(GoldBright, ready3 ? pulse3 : pipAlpha), Fade(Tint(White, 245), ready3 ? pulse3 : pipAlpha), 0.8f * s);
                else
                    DrawDiamond(dl, c, d3Rx, d3Ry, 0, Fade(Gold, 0.34f * pipAlpha), 0.8f * s);
            }
            pipX += (hard3 - 1) * d3Step + d3Rx + groupGap;
            Text(dl, _small, pipSize, new Vector2(pipX, pipLabelY), Fade(CyanBright, pipAlpha), "5×");
            pipX += label5W + 4f * s + d5Rx;
            for (int i = 0; i < hard5; i++)
            {
                var c = new Vector2(pipX + i * d5Step, pipY);
                if (i < rw.Dry5)
                    DrawDiamond(dl, c, d5Rx, d5Ry, Fade(CyanBright, ready5 ? pulse5 : pipAlpha), Fade(Tint(White, 245), ready5 ? pulse5 : pipAlpha), 0.7f * s);
                else
                    DrawDiamond(dl, c, d5Rx, d5Ry, 0, Fade(Cyan, 0.34f * pipAlpha), 0.7f * s);
            }
        }

        var pills = new List<(string Text, uint Plate, uint TextCol)>();
        if (hud.Rewards is { MimicPresent: true, MimicRemainingSeconds: > 0.1f } mimicReward)
            pills.Add(($"GOLDEN SLIME  ·  {(int)MathF.Ceiling(mimicReward.MimicRemainingSeconds)}s", Tint(Umber25, 210), GoldBright));
        if (hud.SierokartePresent && hud.SierokarteRemainingSeconds > 0.1f)
            pills.Add(($"SIEROKARTE NEARBY  ·  {(int)MathF.Ceiling(hud.SierokarteRemainingSeconds)}s", Tint(Umber25, 200), GoldBright));
        if (hud.RolanPresent && hud.RolanRemainingSeconds > 0.1f)
            pills.Add(($"ROLAN NEARBY  ·  {(int)MathF.Ceiling(hud.RolanRemainingSeconds)}s", Tint(Blue27, 222), GoldBright));
        if (hud.HistoriathPresent && hud.HistoriathRemainingSeconds > 0.1f)
            pills.Add(($"HISTORIATH NEARBY  ·  {(int)MathF.Ceiling(hud.HistoriathRemainingSeconds)}s", Tint(Blue22, 208), Violet78));
        if (hud.Rewards is { WagerAltarPresent: true, WagerAltarRemainingSeconds: > 0.1f } wagerReward)
            pills.Add(($"WAGER ALTAR  ·  {(int)MathF.Ceiling(wagerReward.WagerAltarRemainingSeconds)}s", Tint(Rose24, 218), Bronze83));
        if (pills.Count > 0)
        {
            float PillWidth(string text) => MeasureSpaced(_small, Font.Caption * s, text, 1.8f * s) + 88f * s;
            void DrawPill((string Text, uint Plate, uint TextCol) pill, float x, float y, float width)
            {
                FadePlate(dl, new Vector2(x, y), new Vector2(x + width, y + 24f * s), pill.Plate, 0.25f, 0.25f);
                TextSpaced(dl, _small, Font.Caption * s, new Vector2(x + 44f * s, y + 5f * s), pill.TextCol, pill.Text, 1.8f * s, Fade(HudShadow, 0.9f));
            }
            if (pills.Count >= 3)
            {
                float columnGap = 12f * s;
                for (int rowStart = 0; rowStart < pills.Count; rowStart += 2)
                {
                    int rowCount = Math.Min(2, pills.Count - rowStart);
                    float w0 = PillWidth(pills[rowStart].Text);
                    float w1 = rowCount > 1 ? PillWidth(pills[rowStart + 1].Text) : 0f;
                    float totalW = rowCount > 1 ? w0 + columnGap + w1 : w0;
                    float x = cx - totalW * 0.5f;
                    float y = 148f * s + (rowStart / 2) * 28f * s;
                    DrawPill(pills[rowStart], x, y, w0);
                    if (rowCount > 1)
                        DrawPill(pills[rowStart + 1], x + w0 + columnGap, y, w1);
                }
            }
            else
            {
                for (int i = 0; i < pills.Count; i++)
                {
                    float w = PillWidth(pills[i].Text);
                    DrawPill(pills[i], cx - w * 0.5f, 148f * s + i * 28f * s, w);
                }
            }
        }
    }

    private static (string Caption, uint Color) RunCaption(HudState hud)
    {
        if (hud.Sandbox?.Active == true) return ("TRAINING SANDBOX", GoldBright);
        var status = hud.Status ?? string.Empty;
        if (status.StartsWith("Get ready", StringComparison.Ordinal)) return ("GET READY", GoldBright);
        if (status.StartsWith("Survived", StringComparison.Ordinal)) return ("VICTORY", GoldBright);
        if (status.StartsWith("Defeated", StringComparison.Ordinal)) return ("DEFEATED", CrimsonBright);
        if (status.StartsWith("Run ended", StringComparison.Ordinal)) return ("RUN ENDED", HudMuted);
        if (status.StartsWith("Loading", StringComparison.Ordinal)) return ("LOADING", HudMuted);
        if (status.Contains("Manual attacks", StringComparison.Ordinal)) return ("SURVIVE  ·  SPELLS OFFLINE", GoldBright);
        if (status.Contains("Waiting for player", StringComparison.Ordinal)) return ("SURVIVE  ·  READING STATS", HudMuted);
        if (hud.Rewards is { FeverActive: true } rw)
            return rw.FinaleActive
                ? ("FINALE · FEVER", GoldBright)
                : ($"FEVER · {(int)MathF.Ceiling(rw.FeverRemainingSeconds)}s", Amber90);
        return ("SURVIVE", Fade(CyanBright, 0.9f));
    }

    private static string BossLine(HudState hud)
    {
        if (hud.Sandbox?.Active == true)
            return hud.Sandbox.DummyFound ? "Sir Barrold Ready" : "Training Deck";
        int active = (int)Math.Floor(Math.Max(0, hud.ActiveSeconds));
        int interval = Encounters.BossIntervalSeconds;
        int nextBossSlot = active / interval + 1;
        bool more = nextBossSlot <= Encounters.BossSlotCount && nextBossSlot * interval < hud.DurationSeconds && hud.Status == "Combat";
        int until = Math.Max(0, nextBossSlot * interval - active);
        var next = more ? $"{until / 60:00}:{until % 60:00}" : "";
        if (hud.Bosses > 0)
            return more ? $"Boss {hud.Bosses}  ·  next {next}" : $"Boss {hud.Bosses}";
        return more ? $"Boss in {next}" : (hud.Status == "Combat" ? "Final stand" : "");
    }

    private static void CrossedBlades(ImDrawListPtr dl, Vector2 c, float r, uint col, float s)
    {
        dl.AddLine(c + new Vector2(-r, -r), c + new Vector2(r, r), Fade(HudShadow, 0.7f), 3.2f * s);
        dl.AddLine(c + new Vector2(r, -r), c + new Vector2(-r, r), Fade(HudShadow, 0.7f), 3.2f * s);
        dl.AddLine(c + new Vector2(-r, -r), c + new Vector2(r, r), col, 1.6f * s);
        dl.AddLine(c + new Vector2(r, -r), c + new Vector2(-r, r), col, 1.6f * s);
        dl.AddLine(c + new Vector2(-r * 0.7f, r * 0.2f), c + new Vector2(-r * 0.2f, r * 0.7f), GoldBright, 1.4f * s);
        dl.AddLine(c + new Vector2(r * 0.7f, r * 0.2f), c + new Vector2(r * 0.2f, r * 0.7f), GoldBright, 1.4f * s);
    }

    /// <summary>Thin chevron-ended gauge with a dark track and a two-tone fill (stock HP/SBA bar style).</summary>
    private static void Gauge(ImDrawListPtr dl, float x0, float x1, float y, float h, float ratio, uint fillA, uint fillB, float s)
    {
        var tip = h * 1.2f;
        var top = y - h * 0.5f;
        var bot = y + h * 0.5f;
        dl.AddQuadFilled(new Vector2(x0, y), new Vector2(x0 + tip, top - 1.5f * s), new Vector2(x1 - tip, top - 1.5f * s), new Vector2(x1, y), Tint(Navy12, 190));
        dl.AddQuadFilled(new Vector2(x0, y), new Vector2(x0 + tip, bot + 1.5f * s), new Vector2(x1 - tip, bot + 1.5f * s), new Vector2(x1, y), Tint(Navy12, 190));
        if (ratio > 0.002f)
        {
            var fx = float.Lerp(x0 + tip, x1 - tip, ratio);
            QuadGradient(dl, new Vector2(x0 + tip, top), new Vector2(fx, top), new Vector2(fx, bot), new Vector2(x0 + tip, bot), fillA, fillB, fillB, fillA);
            dl.AddTriangleFilled(new Vector2(x0 + tip * 0.35f, y), new Vector2(x0 + tip, top), new Vector2(x0 + tip, bot), fillA);
            dl.AddLine(new Vector2(x0 + tip, top + 0.5f), new Vector2(fx, top + 0.5f), Tint(White, 120), 1f);
            DrawSparkle(dl, new Vector2(fx, y), 5f * s, Tint(White, 220), 0.5f);
        }
        dl.AddLine(new Vector2(x0, y), new Vector2(x0 + tip, top - 1.5f * s), Tint(Blue84, 120), 1f);
        dl.AddLine(new Vector2(x1 - tip, top - 1.5f * s), new Vector2(x1, y), Tint(Blue84, 120), 1f);
    }

    /// <summary>Blue level diamond with a chrome italic numeral (the party screen's "Lvl 300" badge).</summary>
    private void LevelDiamond(ImDrawListPtr dl, Vector2 c, float r, int level, float s)
    {
        DrawDiamond(dl, c + new Vector2(0, 2f * s), r * 1.12f, r * 1.12f, Tint(Navy12, 120));
        QuadGradient(dl, c + new Vector2(0, -r), c + new Vector2(r, 0), c + new Vector2(0, r), c + new Vector2(-r, 0),
            Tint(Blue79, 250), Tint(Blue57, 250), Tint(Blue41, 250), Tint(Blue63, 250));
        DrawDiamond(dl, c, r, r, 0, Tint(Slate97, 235), 1.3f * s);
        DrawDiamond(dl, c, r * 0.78f, r * 0.78f, 0, Tint(White, 70), 1f * s);
        var txt = level.ToString();
        var fsz = (txt.Length >= 3 ? 15f : 18f) * s;
        var tw = Measure(_num, fsz, txt);
        ChromeText(dl, _num, fsz, c - tw * 0.5f + new Vector2(0, 0.5f * s), txt, 1f, White, Slate92, Tint(Blue27, 230), 1.1f * s);
    }

    // Relink draws HP itself. Use the top edge of its 1080p gauges (the leader has a wider plate).
    // Shield fractions are relative to max HP, so a capped shield covers half the gauge.
    private static void DrawPartyShields(ImDrawListPtr dl, float s, HudState hud)
    {
        var party = hud.PartyShieldFractions;
        for (int i = 0; i < Math.Min(4, Math.Max(1, party?.Length ?? 0)); i++)
        {
            float fraction = party is not null && i < party.Length ? party[i] : 0;
            if (i == 0 && hud.LeaderShieldFraction > 0) fraction = hud.LeaderShieldFraction;
            if (!(fraction > 0)) continue;
            float x = (i == 0 ? 153 : 140) * s;
            float y = (i == 0 ? 97 : 212 + (i - 1) * 100) * s;
            float end = x + Math.Max(3f, (i == 0 ? 366 : 198) * Math.Min(fraction, RolanCatalog.ShieldMaxFraction)) * s;
            float h = (i == 0 ? 5 : 3.5f) * s;
            dl.AddRectFilled(new(x - s, y - s), new(end + s, y + h + s), Plate);
            dl.AddRectFilledMultiColor(new(x, y), new(end, y + h), CyanBright, HudText, Cyan, InkCyan);
            DrawDiamond(dl, new(end, y + h * 0.5f), h * 0.8f, h, GoldBright, GoldDeep, s);
        }
    }

    // ---- bottom-centre loadout: 6 attack + 6 passive + 6 rune diamonds ----

    private void DrawLoadout(ImDrawListPtr dl, Vector2 screen, float s, SlotSummary[] attacks, SlotSummary[] passives, PartyMemberRunesView[]? partyRunes)
    {
        var icon = 40f * s;
        var step = 46f * s;
        var groupGap = 28f * s;
        var groupW = (SlotRowCapacity - 1) * step + icon;
        var total = groupW * 3f + groupGap * 2f;
        var x0 = screen.X * 0.5f - total * 0.5f;
        var iconTop = screen.Y - 24f * s - icon;
        var labelY = iconTop - 17f * s;

        FadePlate(dl, new Vector2(x0 - 60f * s, labelY - 6f * s), new Vector2(x0 + total + 60f * s, screen.Y), Tint(Navy18, 126), 0.18f, 0.18f, 0f, topEdge: false);

        DrawSlotGroup(dl, x0, iconTop, labelY, icon, step, s, "ATTACKS", attacks, isAttack: true);
        var mid1X = x0 + groupW + groupGap * 0.5f;
        dl.AddLine(new Vector2(mid1X, iconTop + 4f * s), new Vector2(mid1X, iconTop + icon + 8f * s), Fade(Gold, 0.35f), 1f * s);

        var passX = x0 + groupW + groupGap;
        DrawSlotGroup(dl, passX, iconTop, labelY, icon, step, s, "PASSIVES", passives, isAttack: false);
        var mid2X = passX + groupW + groupGap * 0.5f;
        dl.AddLine(new Vector2(mid2X, iconTop + 4f * s), new Vector2(mid2X, iconTop + icon + 8f * s), Fade(Gold, 0.35f), 1f * s);

        var runeX = passX + groupW + groupGap;
        DrawHudRuneGroup(dl, runeX, iconTop, labelY, icon, step, s, partyRunes);
    }

    // ---- custom Survivors Mastery status strip (above bottom-centre loadout, clear of stock HUD zones) ----

    private void DrawCustomMasteryStatuses(ImDrawListPtr dl, Vector2 screen, float s, CustomMasteryStatusView[]? statuses)
    {
        if (statuses is null || statuses.Length == 0)
            return;

        int count = Math.Min(statuses.Length, 6);
        var badgeH = 38f * s;
        var gap = 8f * s;
        var iconBox = 26f * s;
        var padL = 7f * s;
        var padR = 10f * s;
        var nameSize = Font.Caption * s;
        var metaSize = Font.Caption * s;

        Span<float> widths = stackalloc float[6];
        float totalW = 0f;
        for (int i = 0; i < count; i++)
        {
            var st = statuses[i];
            var nameW = Measure(_small, nameSize, st.Name).X;
            string meta = FormatCustomStatusMeta(st);
            var metaW = string.IsNullOrEmpty(meta) ? 0f : Measure(_body, metaSize, meta).X + 8f * s;
            float w = Math.Clamp(padL + iconBox + 7f * s + nameW + metaW + padR, 112f * s, 212f * s);
            widths[i] = w;
            totalW += w + (i > 0 ? gap : 0f);
        }

        // Bottom-centre loadout FadePlate starts at screen.Y - 87*s (1080p: y=993), so park cleanly at y=946..984.
        var stripBot = screen.Y - 96f * s;
        var stripTop = stripBot - badgeH;
        var x = screen.X * 0.5f - totalW * 0.5f;

        FadePlate(dl, new Vector2(x - 36f * s, stripTop - 4f * s), new Vector2(x + totalW + 36f * s, stripBot + 4f * s),
            Tint(Navy12, 118), 0.14f, 0.14f, 0f, topEdge: false);

        var kit = s_ui;
        for (int i = 0; i < count; i++)
        {
            var st = statuses[i];
            float w = widths[i];
            var min = new Vector2(x, stripTop);
            var max = new Vector2(x + w, stripBot);
            var accent = CustomStatusToneColor(st.Tone);
            bool maxed = st.MaxStacks > 0 && st.Stacks >= st.MaxStacks;
            var borderCol = maxed ? GoldBright : Fade(accent, 0.85f);

            // Translucent navy-slate Relink status plate with subtle top sheen.
            dl.AddRectFilled(min + new Vector2(0, 1.5f * s), max + new Vector2(0, 1.5f * s), Tint(Navy12, 140), 4f * s);
            dl.AddRectFilledMultiColor(min, max,
                Tint(Navy18, 224), Tint(Navy18, 224),
                Tint(Navy18, 232), Tint(Navy18, 232));
            dl.AddRectFilled(min, new Vector2(min.X + 3f * s, max.Y), maxed ? GoldBright : accent);
            dl.AddRect(min, max, borderCol, 3f * s, ImDrawFlags.None, (maxed ? 1.45f : 1.05f) * s);

            // Framed Relink common_icon_skill emblem.
            var icMin = new Vector2(min.X + padL, min.Y + (badgeH - iconBox) * 0.5f);
            var icMax = icMin + new Vector2(iconBox, iconBox);
            var icCenter = (icMin + icMax) * 0.5f;
            dl.AddRectFilled(icMin, icMax, Tint(Navy18, 220), 3f * s);
            if (kit is not null && !string.IsNullOrEmpty(st.SkillSprite) && kit.TryGet(st.SkillSprite, out var sp))
            {
                ImageRect(kit, dl, st.SkillSprite, sp, icMin + new Vector2(1.5f * s), icMax - new Vector2(1.5f * s), Tint(White, 248));
            }
            else
            {
                DrawDiamond(dl, icCenter, iconBox * 0.36f, iconBox * 0.36f, Fade(accent, 0.85f), Tint(White, 220), 1f * s);
            }
            dl.AddRect(icMin, icMax, Fade(borderCol, 0.8f), 3f * s, ImDrawFlags.None, 1f * s);
            if (st.IsPartyAura)
                DrawDiamond(dl, new Vector2(icMax.X - 2f * s, icMin.Y + 2f * s), 3.4f * s, 3.4f * s, GoldBright, Tint(Umber16, 230), 0.9f * s);

            // Status name + stack/timer badge.
            string meta = FormatCustomStatusMeta(st);
            var metaW = string.IsNullOrEmpty(meta) ? 0f : Measure(_body, metaSize, meta).X;
            float tx = icMax.X + 7f * s;
            float nameMaxW = MathF.Max(30f * s, max.X - padR - tx - (metaW > 0f ? metaW + 6f * s : 0f));
            var fittedName = FitText(_small, nameSize, st.Name, nameMaxW);
            HudLabel(dl, _small, nameSize, new Vector2(tx, min.Y + (badgeH - nameSize) * 0.5f - 1.5f * s),
                maxed ? GoldBright : HudText, fittedName, s);

            if (!string.IsNullOrEmpty(meta))
            {
                uint metaCol = st.Stacks > 0
                    ? (maxed ? GoldBright : accent)
                    : (st.RemainingSeconds > 0f && st.RemainingSeconds <= 2.0f ? CrimsonBright : CyanBright);
                HudLabel(dl, _body, metaSize, new Vector2(max.X - padR - metaW, min.Y + (badgeH - metaSize) * 0.5f - 1.5f * s),
                    metaCol, meta, s, bold: true);
            }

            // Slim bottom duration / stack-fill progress bar.
            float frac = 0f;
            if (st.MaxDurationSeconds > 0.05f && st.RemainingSeconds > 0f)
                frac = Math.Clamp(st.RemainingSeconds / st.MaxDurationSeconds, 0f, 1f);
            else if (st.MaxStacks > 0 && st.Stacks > 0)
                frac = Math.Clamp(st.Stacks / (float)st.MaxStacks, 0f, 1f);

            if (frac > 0.01f)
            {
                float barY0 = max.Y - 3f * s;
                float barX0 = min.X + 3f * s;
                float barX1 = max.X - 1f * s;
                dl.AddRectFilled(new Vector2(barX0, barY0), new Vector2(barX1, max.Y - 0.5f * s), Tint(Navy12, 200));
                float fillX = float.Lerp(barX0, barX1, frac);
                var fillCol = maxed ? GoldBright : accent;
                dl.AddRectFilled(new Vector2(barX0, barY0), new Vector2(fillX, max.Y - 0.5f * s), fillCol);
            }

            x += w + gap;
        }
    }

    private static string FormatCustomStatusMeta(CustomMasteryStatusView st)
    {
        if (st.Stacks > 0)
            return st.MaxStacks > 0 ? $"{st.Stacks}/{st.MaxStacks}" : $"x{st.Stacks}";
        if (st.RemainingSeconds > 0.05f)
            return st.RemainingSeconds >= 10f ? $"{(int)MathF.Ceiling(st.RemainingSeconds)}s" : $"{st.RemainingSeconds:0.0}s";
        return st.IsPartyAura ? "PARTY" : "ON";
    }

    private static uint CustomStatusToneColor(int tone) => tone switch
    {
        1 => GoldBright,
        2 => Red69,
        3 => Violet76,
        4 => Green,
        5 => Sky86,
        _ => CyanBright
    };

    private void DrawHudRuneGroup(ImDrawListPtr dl, float x0, float iconTop, float labelY, float icon, float step, float s, PartyMemberRunesView[]? partyRunes)
    {
        var accent = Violet78;
        var leaderRunes = partyRunes is { Length: > 0 } ? (partyRunes[0].Runes ?? []) : [];
        int allyRunes = 0;
        if (partyRunes is { Length: > 1 })
        {
            for (int m = 1; m < partyRunes.Length; m++)
                allyRunes += partyRunes[m].EquippedCount;
        }
        var lw = TextSpaced(dl, _small, Font.Caption * s, new Vector2(x0, labelY), Fade(accent, 0.94f), "RUNES", 2f * s, Fade(HudShadow, 0.8f));
        var countLabel = allyRunes > 0 ? $"{leaderRunes.Length}/{SlotRowCapacity} (+{allyRunes})" : $"{leaderRunes.Length}/{SlotRowCapacity}";
        var countW = Measure(_small, Font.Caption * s, countLabel).X;
        Text(dl, _small, Font.Caption * s, new Vector2(x0 + lw + 8f * s, labelY - 1f * s), allyRunes > 0 ? GoldBright : HudMuted, countLabel);
        var ruleStart = x0 + lw + 16f * s + countW;
        var ruleEnd = x0 + (SlotRowCapacity - 1) * step + icon;
        if (ruleEnd > ruleStart + 8f * s)
            dl.AddRectFilledMultiColor(new Vector2(ruleStart, labelY + 6f * s), new Vector2(ruleEnd, labelY + 7f * s),
                Fade(accent, 0.45f), Fade(accent, 0f), Fade(accent, 0f), Fade(accent, 0.45f));

        for (int i = 0; i < SlotRowCapacity; i++)
        {
            var pos = new Vector2(x0 + i * step, iconTop);
            var c = pos + new Vector2(icon * 0.5f);
            var r = icon * 0.5f;
            if (i >= leaderRunes.Length)
            {
                DrawDiamond(dl, c, r * 0.9f, r * 0.9f, Tint(Navy18, 110), Tint(Violet88, 70), 1f * s);
                DrawDiamond(dl, c, 2.3f * s, 2.3f * s, Tint(Violet88, 80));
                continue;
            }

            var rune = leaderRunes[i];
            bool maxStar = rune.Stars >= RuneCatalog.MaxStars;
            var frame = maxStar ? CyanBright : GoldBright;
            DrawDiamond(dl, c + new Vector2(0, 2f * s), r * 1.02f, r * 1.02f, Tint(Navy12, 145));
            DrawDiamond(dl, c, r, r, Tint(Navy18, 215));
            if (maxStar)
                Glow(dl, c, r * 1.55f, Fade(CyanBright, 0.36f + 0.14f * MathF.Sin(_animTime * 3.2f)), 18);
            DrawRuneIcon(dl, c, icon * 0.86f, rune.SigilSprite, rune.SkillSprite, rune.Category, rune.Stars, s, 1f);
            if (rune.CooldownTotal > 0f && rune.CooldownRemaining > 0.05f)
            {
                var frac = Math.Clamp(rune.CooldownRemaining / rune.CooldownTotal, 0f, 1f);
                dl.PushClipRect(new Vector2(c.X - r - 2f, c.Y - r - 2f), new Vector2(c.X + r + 2f, c.Y - r + 2f * r * frac), true);
                DrawDiamond(dl, c, r, r, Tint(Navy12, 185));
                dl.PopClipRect();
                var secs = rune.CooldownRemaining >= 1f
                    ? ((int)MathF.Ceiling(rune.CooldownRemaining)).ToString()
                    : $"{rune.CooldownRemaining:0.0}";
                var tw = Measure(_body, Font.Label * s, secs).X;
                HudLabel(dl, _body, Font.Label * s, new Vector2(c.X - tw * 0.5f, c.Y - 9.5f * s), HudText, secs, s, bold: true);
            }
            DrawDiamond(dl, c, r, r, 0, frame, (maxStar ? 1.9f : 1.35f) * s);
            if (maxStar)
                DrawSparkle(dl, c + new Vector2(r * 0.70f, -r * 0.70f), 5.5f * s, CyanBright, 0.5f);

            RankPips(dl, new Vector2(c.X, iconTop + icon + 9f * s), RuneCatalog.MaxStars, rune.Stars, -1, 2.4f * s, s,
                maxStar ? CyanBright : GoldBright, Tint(Slate89, 100), GoldBright);
        }
    }

    private void DrawSlotGroup(ImDrawListPtr dl, float x0, float iconTop, float labelY, float icon, float step, float s,
        string label, SlotSummary[] slots, bool isAttack)
    {
        var accent = isAttack ? CyanBright : GoldBright;
        var lw = TextSpaced(dl, _small, Font.Caption * s, new Vector2(x0, labelY), Fade(accent, 0.9f), label, 2f * s, Fade(HudShadow, 0.8f));
        var count = slots.Count(x => x is not null);
        Text(dl, _small, Font.Caption * s, new Vector2(x0 + lw + 8f * s, labelY - 1f * s), HudMuted, $"{count}/{SlotRowCapacity}");
        dl.AddRectFilledMultiColor(new Vector2(x0 + lw + 40f * s, labelY + 6f * s), new Vector2(x0 + (SlotRowCapacity - 1) * step + icon, labelY + 7f * s),
            Fade(accent, 0.45f), Fade(accent, 0f), Fade(accent, 0f), Fade(accent, 0.45f));

        for (int i = 0; i < SlotRowCapacity; i++)
        {
            var pos = new Vector2(x0 + i * step, iconTop);
            var c = pos + new Vector2(icon * 0.5f);
            var r = icon * 0.5f;
            var slot = i < slots.Length ? slots[i] : null;
            if (slot is null)
            {
                DrawDiamond(dl, c, r * 0.9f, r * 0.9f, Tint(Navy18, 110), Tint(Slate89, 70), 1f * s);
                DrawDiamond(dl, c, 2.5f * s, 2.5f * s, Tint(Slate89, 80));
                continue;
            }

            var rung = isAttack ? RungForSpell(slot.Name, slot.Evolved) : CardRung.Normal;
            var frame = rung switch
            {
                CardRung.Transcendent => Slate95,
                CardRung.Union => Violet76,
                CardRung.Evolution => GoldBright,
                _ => isAttack ? Cyan : Gold,
            };
            DrawDiamond(dl, c + new Vector2(0, 2f * s), r * 1.02f, r * 1.02f, Tint(Navy12, 140));
            DrawDiamond(dl, c, r, r, Tint(Navy18, 210));
            if (rung == CardRung.Transcendent)
                Glow(dl, c, r * 1.75f, Fade(Blue79, 0.36f + 0.12f * MathF.Sin(_animTime * 3f)), 20);
            else if (rung == CardRung.Union)
                Glow(dl, c, r * 1.65f, Fade(Violet70, 0.32f + 0.10f * MathF.Sin(_animTime * 3f)), 20);
            else if (slot.Evolved)
                Glow(dl, c, r * 1.6f, Fade(GoldBright, 0.4f + 0.15f * MathF.Sin(_animTime * 3f)), 20);
            Icon(dl, slot.Name, pos + new Vector2(icon * 0.06f), icon * 0.88f, AccentFor(slot.Name));

            if (isAttack && slot.CooldownTotal > 0 && slot.CooldownRemaining > 0.05f)
            {
                var frac = Math.Clamp(slot.CooldownRemaining / slot.CooldownTotal, 0f, 1f);
                dl.PushClipRect(new Vector2(c.X - r - 2f, c.Y - r - 2f), new Vector2(c.X + r + 2f, c.Y - r + 2f * r * frac), true);
                DrawDiamond(dl, c, r, r, Tint(Navy12, 175));
                dl.PopClipRect();
                var secs = ((int)Math.Ceiling(slot.CooldownRemaining)).ToString();
                var tw = Measure(_body, Font.Body * s, secs).X;
                HudLabel(dl, _body, Font.Body * s, new Vector2(c.X - tw * 0.5f, c.Y - 10f * s), HudText, secs, s, bold: true);
            }

            float frameThick = rung == CardRung.Transcendent ? 2.2f : (rung == CardRung.Union || slot.Evolved ? 2f : 1.4f);
            DrawDiamond(dl, c, r, r, 0, frame, frameThick * s);
            if (rung == CardRung.Transcendent)
            {
                DrawDiamond(dl, c, r + 3f * s, r + 3f * s, 0, Fade(Blue79, 0.60f), 1.1f * s);
                DrawDiamond(dl, c, r + 6f * s, r + 6f * s, 0, Fade(Blue79, 0.30f), 1f * s);
                var tip = c + new Vector2(r * 0.72f, -r * 0.72f);
                if (_ui is { } kit && kit.Ready("cmn_win_effect02_add"))
                    kit.Center(dl, "cmn_win_effect02_add", tip, 0.34f * s, Tint(White, 235));
                else
                    DrawSparkle(dl, tip, 6.5f * s, Slate92, 0.55f);
            }
            else if (rung == CardRung.Union)
            {
                DrawDiamond(dl, c, r + 3f * s, r + 3f * s, 0, Fade(Amber92, 0.55f), 1f * s);
                dl.AddCircleFilled(new Vector2(c.X - 3.5f * s, c.Y - r - 4.5f * s), 2f * s, Tint(Amber92, 235), 8);
                dl.AddCircleFilled(new Vector2(c.X + 3.5f * s, c.Y - r - 4.5f * s), 2f * s, Tint(Amber92, 235), 8);
            }
            else if (slot.Evolved)
            {
                DrawDiamond(dl, c, r + 3f * s, r + 3f * s, 0, Fade(GoldBright, 0.55f), 1f * s);
                DrawSparkle(dl, c + new Vector2(r * 0.72f, -r * 0.72f), 6f * s, GoldBright, 0.5f);
            }

            if (slot.IsEx || (slot.Evolved && !string.IsNullOrEmpty(slot.SpellModBadge)))
            {
                var mod = slot.SpellModBadge ?? string.Empty;
                var badge = slot.IsEx ? "EX" : mod[(mod.LastIndexOf(' ') + 1)..];
                var tint = slot.IsEx ? GoldBright : rung == CardRung.Transcendent ? Slate92 : CyanBright;
                var mid = new Vector2(c.X, iconTop + icon + 10f * s);
                FadePlate(dl, mid - new Vector2(22, 9) * s, mid + new Vector2(22, 9) * s, Plate, 0.19f, 0.19f);
                var fs = Font.Caption * s;
                HudLabel(dl, _small, fs, mid - new Vector2(Measure(_small, fs, badge).X * 0.5f, fs * 0.54f), tint, badge, s, bold: true);
                continue;
            }
            var maxRank = Math.Max(1, slot.MaxRank);
            var pipFilled = rung switch
            {
                CardRung.Transcendent => Blue79,
                CardRung.Union => Violet76,
                CardRung.Evolution => GoldBright,
                _ => accent,
            };
            RankPips(dl, new Vector2(c.X, iconTop + icon + 9f * s), maxRank, slot.Evolved ? maxRank : slot.Rank, -1, 2.6f * s, s,
                pipFilled, Tint(Slate89, 110), pipFilled);
        }
    }

    // ---- right-side toast (boss arrivals, treasure, evolutions, summon refresh) ----

    private void UnlockIcon(ImDrawListPtr dl, string key, Vector2 center, float size, float s, float alpha)
    {
        foreach (var rune in RuneCatalog.All)
        {
            if (rune.Name != key) continue;
            DrawRuneIcon(dl, center, size, RuneCatalog.SigilSpriteFor(rune, 1), rune.SkillSprite, rune.Category, 1, s, alpha);
            return;
        }
        Icon(dl, key, center - new Vector2(size / 2), size, AccentFor(key), alpha);
    }

    // Keep a short visual tail if the source expires between frames. A queued reward
    // immediately takes the same lane, below the objective and ordinary run banner.
    private void DrawUnlockToast(ImDrawListPtr dl, Vector2 screen, float s, UnlockToastView? toast, bool inTown = false)
    {
        if (toast is not null && toast.ToastId != _shownUnlock?.ToastId)
        {
            _shownUnlock = toast;
            _unlockAge = 0;
        }
        if (_shownUnlock is not { } item) return;
        _unlockAge += ImGui.GetIO().DeltaTime;
        const float lifetime = 5;
        if (toast is null) _unlockAge = Math.Max(_unlockAge, lifetime - 0.32f);
        if (_unlockAge >= lifetime)
        {
            if (toast is null) _shownUnlock = null;
            return;
        }
        float enter = EaseOutCubic(_unlockAge / 0.32f);
        float exit = Math.Clamp((_unlockAge - lifetime + 0.36f) / 0.36f, 0, 1);
        float a = enter * (1 - exit);
        bool claimedToast = item.Kind == UnlockToastKind.Claimed;
        string tag = claimedToast ? "UNLOCKED" : "CLAIMABLE";
        uint tagFill = claimedToast ? Amber68 : Red48;
        uint tagEdge = claimedToast ? GoldDeep : Red43;
        uint tagRim = claimedToast ? GoldBright : CrimsonBright;
        if (inTown)
        {
            var pos = new Vector2(142 + 30 * (1 - enter), 66) * s;
            UnlockIcon(dl, item.IconKey, pos + new Vector2(8, 11) * s, 28 * s, s, a);
            pos.X += 30 * s;
            pos.X += HexTag(dl, pos, tag, s, Fade(tagFill, a), Fade(tagEdge, a),
                Fade(tagRim, a), Fade(Ivory, a), exactColors: true) + 12 * s;
            TextBold(dl, _body, Font.Value * s, pos, Fade(Sapphire, a), $"{item.Title}   ·   {item.RewardLabel}", 0.6f * s);
            return;
        }
        float x = screen.X - (544 - 104 * (1 - enter + exit * exit)) * s;
        Vector2 P(float u, float v) => new(x + u * s, (378 + v) * s);
        var tl = P(30, 0); var tr = P(518, 0); var br = P(518, 110); var bl = P(0, 110);
        FadePlate(dl, P(-48, 5), P(531, 116), Fade(Plate, 0.72f * a), 0.28f, 0.05f);
        QuadGradient(dl, tl, tr, br, bl, Fade(Sapphire, a), Fade(Blue37, a),
            Fade(Blue22, a), Fade(Blue27, a));
        dl.AddQuad(tl, tr, br, bl, Fade(Gold, a), 1.6f * s);
        dl.AddLine(P(32, 3), P(516, 3), Fade(Ivory, a * 0.68f), s);
        dl.AddLine(P(124, 34), P(493, 34), Fade(GoldBright, 0.52f * a), s);
        var ic = P(63, 54);
        Glow(dl, ic, 78 * s, Fade(GoldBright, a * 0.48f));
        _ui?.Fit(dl, "shop_gene_circle01_add", ic - new Vector2(63 * s), ic + new Vector2(63 * s), Fade(Ivory, a));
        DrawDiamond(dl, ic, 49 * s, 49 * s, Fade(Sapphire, a), Fade(GoldBright, a), 1.5f * s);
        UnlockIcon(dl, item.IconKey, ic, 82 * s, s, a);
        DrawSparkle(dl, P(92, 24), (8 + 3 * MathF.Sin(_unlockAge * 5)) * s, Fade(Ivory, a));
        DrawSparkle(dl, P(32, 84), 6 * s, Fade(GoldBright, a));
        float sweep = Math.Clamp(_unlockAge / 0.86f, 0, 1);
        var glint = P(38 + 476 * sweep, 1);
        _ui?.Center(dl, "shop_gene_flare01_add", glint, 0.9f * s, Fade(Ivory, a * (1 - sweep)));
        TextSpaced(dl, _small, Font.Label * s, P(126, 10), Fade(claimedToast ? GoldBright : CrimsonBright, a), tag, 2.8f * s, Fade(HudShadow, a));
        HudLabel(dl, _body, Font.Head26 * s, P(124, 39), Fade(HudText, a), item.Title, s, bold: true);
        float fs = Font.Value * s;
        fs *= Math.Min(1, 369 * s / Math.Max(1, Measure(_body, fs, item.RewardLabel).X));
        HudLabel(dl, _body, fs, P(126, 76), Fade(Ivory, a), item.RewardLabel, s);
    }

    private void DrawToast(ImDrawListPtr dl, Vector2 screen, float s, string banner, int kind)
    {
        var dt = ImGui.GetIO().DeltaTime;
        if (!string.IsNullOrWhiteSpace(banner))
        {
            if (!_toastLive || banner != _toastText)
            {
                _toastText = banner;
                _toastKind = kind;
                _toastAge = 0f;
            }
            _toastLive = true;
            _toastAge = Math.Min(_toastAge + dt, ToastSeconds - 0.35f);
        }
        else
        {
            if (_toastLive) _toastAge = Math.Max(_toastAge, ToastSeconds - 0.35f);
            _toastLive = false;
            _toastAge += dt;
        }
        if (string.IsNullOrEmpty(_toastText) || _toastAge >= ToastSeconds) return;

        var enter = EaseOutCubic(_toastAge / 0.28f);
        var exit = Math.Clamp((ToastSeconds - _toastAge) / 0.35f, 0f, 1f);
        var alpha = Math.Min(enter, exit);

        var (title, body) = SplitBanner(_toastText);
        var accent = _toastKind switch { 1 => Crimson, 3 => Gold, 2 => Green, _ => Cyan };
        var accentBright = _toastKind switch { 1 => CrimsonBright, 3 => GoldBright, 2 => Green, _ => CyanBright };
        var bodySize = Font.Value * s;
        var bodyText = FitText(_body, bodySize, body, 420f * s);
        var w = Math.Max(340f * s, Measure(_body, bodySize, bodyText).X + 96f * s);
        var h = 58f * s;
        var right = screen.X - 26f * s + (1f - enter) * 60f * s;
        var top = 292f * s;
        var min = new Vector2(right - w, top);
        var max = new Vector2(right, top + h);

        FadePlate(dl, min, max, Fade(Tint(Navy18, 210), alpha), 0.38f, 0f, 14f * s);
        QuadGradient(dl, new Vector2(min.X + w * 0.3f, max.Y - 1.5f * s), new Vector2(max.X, max.Y - 1.5f * s), new Vector2(max.X, max.Y), new Vector2(min.X + w * 0.3f, max.Y),
            Fade(accent, 0f), Fade(accent, alpha), Fade(accent, alpha), Fade(accent, 0f));
        dl.AddRectFilled(new Vector2(max.X - 4f * s, min.Y), max, Fade(accentBright, alpha));
        var ic = new Vector2(max.X - 34f * s, min.Y + h * 0.5f);
        Glow(dl, ic, 22f * s, Fade(accent, 0.5f * alpha), 16);
        DrawDiamond(dl, ic, 11f * s, 11f * s, Fade(Lerp(accent, Black, 0.35f), alpha), Fade(accentBright, alpha), 1.4f * s);
        DrawSparkle(dl, ic, 8f * s, Fade(White, alpha), 0.4f);

        var textRight = ic.X - 22f * s;
        var titleSize = Font.Caption * s;
        var titleW = MeasureSpaced(_small, titleSize, title, 2f * s);
        TextSpaced(dl, _small, titleSize, new Vector2(textRight - titleW, min.Y + 9f * s), Fade(accentBright, alpha), title, 2f * s, Fade(HudShadow, alpha));
        var bw = Measure(_body, bodySize, bodyText).X;
        HudLabel(dl, _body, bodySize, new Vector2(textRight - bw, min.Y + 25f * s), Fade(HudText, alpha), bodyText, s);
    }

    private static (string Title, string Body) SplitBanner(string banner)
    {
        var parts = banner.Split(" · ", 2, StringSplitOptions.TrimEntries);
        if (parts.Length == 2 && parts[0].Length <= 32) return (parts[0].ToUpperInvariant(), parts[1]);
        return ("NOTICE", banner);
    }

    // ---- world markers (XP gems, treasure, spell cues, fallback damage numbers) ----

    private void DrawMarkers(ImDrawListPtr draw, Vector2 size, float scale, HudMarker[] markers)
    {
        foreach (var marker in markers)
        {
            var p = marker.Normalized;
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) continue;
            if (marker.Kind == MarkerKind.Sierokarte)
            {
                var clamped = new Vector2(Math.Clamp(p.X, 0.06f, 0.94f), Math.Clamp(p.Y, 0.10f, 0.88f)) * size;
                var pulse = 0.7f + 0.3f * MathF.Sin(_animTime * 4.5f);
                var r = 16f * scale;
                Glow(draw, clamped, r * 2.4f, Fade(GoldBright, 0.45f * pulse), 18);
                DrawDiamond(draw, clamped, r, r * 1.15f, Tint(Umber25, 220), GoldBright, 2.0f * scale);
                Coin(draw, clamped, 8f * scale, scale);
                var sec = (int)MathF.Ceiling(Math.Clamp(marker.Strength, 0f, 1f) * 30f);
                var lbl = $"SIERO {sec}s";
                var lw = Measure(_small, Font.Caption * scale, lbl).X;
                HudLabel(draw, _small, Font.Caption * scale, new Vector2(clamped.X - lw * 0.5f, clamped.Y + r + 3f * scale), GoldBright, lbl, scale, bold: true);
                continue;
            }
            if (marker.Kind == MarkerKind.Rolan)
            {
                var c = new Vector2(Math.Clamp(p.X, 0.06f, 0.94f), Math.Clamp(p.Y, 0.1f, 0.86f)) * size;
                float t = Math.Clamp(marker.Strength, 0f, 1f);
                float r = 22f * scale;
                Glow(draw, c, 2f * r, Fade(Cyan, 0.4f), 24);
                draw.AddCircle(c, r, HudShadow, 48, 4f * scale);
                if (t > 0)
                {
                    draw.PathArcTo(c, r, -MathF.PI / 2, MathF.Tau * t - MathF.PI / 2, 48);
                    draw.PathStroke(GoldBright, ImDrawFlags.None, 2.3f * scale);
                }
                DrawDiamond(draw, c, 14f * scale, 18f * scale, Tint(Blue34, 246), Gold, 2f * scale);
                DrawSparkle(draw, c, (8f + MathF.Sin(_animTime * 4f)) * scale, CyanBright);
                string label = $"ROLAN  {(int)MathF.Ceiling(t * RolanCatalog.StayDurationSeconds)}s";
                var w = Measure(_small, Font.Label * scale, label).X;
                HudLabel(draw, _small, Font.Label * scale, c + new Vector2(-w / 2, r + 3f * scale), GoldBright, label, scale, true);
                continue;
            }
            if (marker.Kind == MarkerKind.Historiath)
            {
                var clamped = new Vector2(Math.Clamp(p.X, 0.06f, 0.94f), Math.Clamp(p.Y, 0.10f, 0.88f)) * size;
                var pulse = 0.7f + 0.3f * MathF.Sin(_animTime * 4.2f + 1.2f);
                var r = 16f * scale;
                var violet = Violet76;
                Glow(draw, clamped, r * 2.4f, Fade(violet, 0.48f * pulse), 18);
                DrawDiamond(draw, clamped, r, r * 1.15f, Tint(Blue22, 226), violet, 2.0f * scale);
                DrawSparkle(draw, clamped, 9f * scale, GoldBright, 0.55f);
                var sec = (int)MathF.Ceiling(Math.Clamp(marker.Strength, 0f, 1f) * 30f);
                var lbl = $"HISTORIATH {sec}s";
                var lw = Measure(_small, Font.Caption * scale, lbl).X;
                HudLabel(draw, _small, Font.Caption * scale, new Vector2(clamped.X - lw * 0.5f, clamped.Y + r + 3f * scale), violet, lbl, scale, bold: true);
                continue;
            }
            if (marker.Kind == MarkerKind.GoldenMimic)
            {
                var clamped = new Vector2(Math.Clamp(p.X, 0.06f, 0.94f), Math.Clamp(p.Y, 0.10f, 0.88f)) * size;
                var pulse = 0.7f + 0.3f * MathF.Sin(_animTime * 5.2f + 0.6f);
                var r = 17f * scale;
                Glow(draw, clamped, r * 2.6f, Fade(GoldBright, 0.52f * pulse), 18);
                DrawDiamond(draw, clamped, r, r * 1.15f, Tint(Umber25, 228), GoldBright, 2.0f * scale);
                Coin(draw, clamped, 8f * scale, scale);
                var sec = (int)MathF.Ceiling(Math.Clamp(marker.Strength, 0f, 1f) * 18f);
                var lbl = $"MIMIC {sec}s";
                var lw = Measure(_small, Font.Caption * scale, lbl).X;
                HudLabel(draw, _small, Font.Caption * scale, new Vector2(clamped.X - lw * 0.5f, clamped.Y + r + 3f * scale), GoldBright, lbl, scale, bold: true);
                continue;
            }
            if (marker.Kind == MarkerKind.WagerAltar)
            {
                var clamped = new Vector2(Math.Clamp(p.X, 0.06f, 0.94f), Math.Clamp(p.Y, 0.10f, 0.88f)) * size;
                var pulse = 0.7f + 0.3f * MathF.Sin(_animTime * 4.8f + 0.9f);
                var r = 17f * scale;
                var amber = Amber87;
                Glow(draw, clamped, r * 2.6f, Fade(amber, 0.5f * pulse), 18);
                DrawDiamond(draw, clamped, r, r * 1.15f, Tint(Umber25, 228), amber, 2.0f * scale);
                Coin(draw, clamped, 8f * scale, scale);
                var sec = (int)MathF.Ceiling(Math.Clamp(marker.Strength, 0f, 1f) * 25f);
                var lbl = $"ALTAR {sec}s";
                var lw = Measure(_small, Font.Caption * scale, lbl).X;
                HudLabel(draw, _small, Font.Caption * scale, new Vector2(clamped.X - lw * 0.5f, clamped.Y + r + 3f * scale), amber, lbl, scale, bold: true);
                continue;
            }
            if (p.X is < 0 or > 1 || p.Y is < 0 or > 1) continue;
            p *= size;
            if (marker.Kind == MarkerKind.ExperiencePickup)
            {
                var strength = float.IsFinite(marker.Strength) ? Math.Clamp(marker.Strength, 0, 1) : 0;
                var ringR = (9f + 22f * (1f - strength)) * scale;
                draw.AddCircle(p, ringR, Fade(Cyan, strength * 0.72f), 20, 2.0f * scale);
                DrawSparkle(draw, p, (9f * strength + 3f) * scale, Fade(CyanBright, strength), 0.55f);
                continue;
            }
            if (marker.Kind is MarkerKind.Experience or MarkerKind.Treasure)
            {
                var treasure = marker.Kind == MarkerKind.Treasure;
                var r = (treasure ? 12 : 6.5f) * scale;
                var color = treasure ? GoldBright : Cyan;
                Glow(draw, p, r * 2.2f, Fade(color, 0.35f), 14);
                DrawDiamond(draw, p, r * 0.76f, r, color, Tint(White, 230), treasure ? 1.4f * scale : 0.9f * scale);
                if (treasure) DrawSparkle(draw, p - new Vector2(0, r * 1.1f), 6f * scale, GoldBright, 0.45f);
                continue;
            }
            if (marker.Damage > 0)
            {
                var alpha = Math.Clamp(marker.Strength * 2f, 0f, 1f);
                p.Y -= (1f - marker.Strength) * 36f * scale;
                var txt = marker.Damage.ToString();
                var fsz = Font.Head28 * scale;
                var tw = Measure(_num, fsz, txt).X;
                ChromeText(draw, _num, fsz, new Vector2(p.X - tw * 0.5f, p.Y), txt, alpha, White, Sky86, Tint(Blue22, 220), 1.3f * scale);
            }
            else DrawSpellCue(draw, p, scale, marker);
        }
    }

    private static void DrawSpellCue(ImDrawListPtr draw, Vector2 p, float scale, HudMarker marker)
    {
        var strength = float.IsFinite(marker.Strength) ? Math.Clamp(marker.Strength, 0, 1) : 0;
        var baseCol = marker.Kind switch
        {
            MarkerKind.Lapide => Violet76,
            MarkerKind.SwordBarrage => Blue79,
            MarkerKind.Whirlwind => Green81,
            MarkerKind.AbyssalChain => Violet70,
            MarkerKind.FlamePillar => Bronze72,
            MarkerKind.EarthShatter => Amber74,
            MarkerKind.Skyfall => Amber90,
            MarkerKind.GatekeeperSpin => Bronze83,
            MarkerKind.PhantomFlurry => Green84,
            MarkerKind.PrimalCall => Violet70,
            MarkerKind.WorldSphere => Sky82,
            MarkerKind.EventHorizon => Violet63,
            MarkerKind.PrismFracture => Violet84,
            MarkerKind.Stormcaller => Amber91,
            MarkerKind.ResonanceRing => Sky86,
            MarkerKind.ProtoBahamut => Violet63,
            MarkerKind.ProtoBahamutEvo => Sky82,
            MarkerKind.RuneProc or MarkerKind.RuneExplosiveCounter or MarkerKind.RuneBerserkersHeart => Bronze72,
            MarkerKind.RuneCrimsonRetribution => Violet65,
            MarkerKind.RuneAdamantBulwark => Amber81,
            MarkerKind.RuneAegisPulse or MarkerKind.RuneGlacialNova => Sky82,
            MarkerKind.RuneTempestSurge => Green84,
            MarkerKind.RuneChainLightning or MarkerKind.RunePrimalEcho or MarkerKind.RuneAstralOverdrive => Amber93c,
            MarkerKind.RuneSiphoningFang or MarkerKind.RuneExecutionersMark or MarkerKind.RuneReapersHarvest => Violet70,
            MarkerKind.MasterySakuraFlash => Rose77,
            MarkerKind.MasteryCrescentRend => Plum80,
            MarkerKind.MasteryAlchemyCollapse => Amber82,
            MarkerKind.MasteryOuroborosSigil => Amber81,
            MarkerKind.MasterySpiritTempest => Teal83,
            MarkerKind.MasteryAstralEdge => Green84,
            MarkerKind.MasteryCrimsonFlare => Red69,
            MarkerKind.MasteryInfernoLances => Bronze72,
            MarkerKind.MasteryParadiseJudgment => Amber89,
            MarkerKind.MasteryOrbitalVoid => Plum61,
            MarkerKind.MasteryPlasmaSurge => Sky87,
            MarkerKind.MasteryAetherBarrage => Blue84,
            MarkerKind.MasteryChaosLegion => Rose61,
            MarkerKind.MasteryAbyssalKarma => Violet63,
            MarkerKind.MasteryGlacialHowl => Sky87,
            MarkerKind.MasteryFrostFang => Sky86,
            MarkerKind.MasteryGallanzaSpearSurge => Bronze75,
            MarkerKind.MasteryGallanzaCataclysm => Red69,
            MarkerKind.MasteryGallanzaSpinTremor => Amber81,
            MarkerKind.MasteryCoreShockBlast => Sky87,
            MarkerKind.MasteryEustaceThunderBurst => Amber91,
            MarkerKind.MasteryEugenDemolition => Bronze72,
            MarkerKind.MasteryEugenCausticHaze => Green83,
            MarkerKind.MasterySiegfriedRockBurst or MarkerKind.MasterySiegfriedEbonQuake => Amber74,
            MarkerKind.MasterySiegfriedWyrmCleave => Violet63,
            MarkerKind.MasteryLancelotIceBurst => Sky86,
            MarkerKind.MasteryRosettaBriar or MarkerKind.MasteryRosettaLash or MarkerKind.MasteryNarmayaCrescent => Violet76,
            MarkerKind.MasteryCharlottaBeam or MarkerKind.MasteryCharlottaPulse => Amber93c,
            MarkerKind.MasteryGhandagozaShockwave or MarkerKind.MasteryGhandagozaFlamePalm or
            MarkerKind.MasteryPercivalWave or MarkerKind.MasteryPercivalVortex => Bronze76,
            MarkerKind.MasteryVaneEruption or MarkerKind.MasteryVaneCounter => Amber80,
            MarkerKind.MasteryKatalinaFrostSlash or MarkerKind.MasteryKatalinaGlacialBurst => Sky86,
            MarkerKind.MasteryRackamOverpressure or MarkerKind.MasteryRackamPiercingRound or MarkerKind.MasteryRackamPowderkeg => Bronze72,
            MarkerKind.MasteryIoStarlightPulse or MarkerKind.MasteryIoCelestialNova => Amber93c,
            MarkerKind.MasteryIoFlameBurst => Red69,
            MarkerKind.MasteryIoStormBolt => Blue84,
            MarkerKind.MasteryIoPrismaticVortex => Violet76,
            _ => GoldBright
        };
        var color = Fade(baseCol, Math.Clamp(strength, 0.15f, 1f) * 0.9f);
        var glow = Fade(baseCol, Math.Clamp(strength, 0.15f, 1f) * 0.24f);
        var r = (13 + 17 * (1 - strength)) * scale;

        switch (marker.Kind)
        {
            case MarkerKind.Lapide:
                draw.AddCircleFilled(p, r * 0.9f, glow, 14);
                DrawDiamond(draw, p, r * 0.55f, r * 1.3f, 0, color, 2.2f * scale);
                DrawSparkle(draw, p, r * 0.75f, color, 0.35f);
                break;
            case MarkerKind.SwordBarrage:
                draw.AddLine(p + new Vector2(-r * 0.7f, r), p + new Vector2(r * 0.7f, -r), color, 3 * scale);
                draw.AddLine(p + new Vector2(-r * 0.2f, r), p + new Vector2(r, -r * 0.65f), color, 1.5f * scale);
                draw.AddLine(p + new Vector2(-r * 0.9f, r * 0.35f), p + new Vector2(r * 0.3f, -r), color, 1.5f * scale);
                break;
            case MarkerKind.Whirlwind:
                draw.AddCircle(p, r, color, 22, 2.2f * scale);
                draw.AddCircle(p, r * 0.66f, color, 18, 1.3f * scale);
                break;
            case MarkerKind.AbyssalChain:
                draw.AddCircleFilled(p, r * 0.88f, glow, 18);
                draw.AddCircle(p, r * 0.92f, color, 18, 2.2f * scale);
                draw.AddLine(p + new Vector2(-r * 0.85f, -r * 0.35f), p + new Vector2(0f, r * 0.15f), GoldBright, 2.0f * scale);
                draw.AddLine(p + new Vector2(0f, r * 0.15f), p + new Vector2(r * 0.85f, -r * 0.25f), GoldBright, 2.0f * scale);
                DrawSparkle(draw, p, r * 0.65f, color, 0.45f);
                break;
            case MarkerKind.FlamePillar:
                draw.AddCircleFilled(p, r * 0.85f, glow, 16);
                draw.AddCircle(p, r, color, 18, 2.2f * scale);
                DrawDiamond(draw, p, r * 0.44f, r * 0.9f, color);
                break;
            case MarkerKind.EarthShatter:
                draw.AddCircle(p, r, color, 6, 2.4f * scale);
                for (var i = 0; i < 6; i++)
                {
                    var angle = i * (MathF.Tau / 6f);
                    var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    draw.AddLine(p + dir * (r * 0.45f), p + dir * (r * 1.18f), color, 1.6f * scale);
                }
                break;
            case MarkerKind.Skyfall:
                draw.AddCircleFilled(p, r * 0.95f, glow, 16);
                draw.AddCircle(p, r * 1.05f, color, 20, 2.2f * scale);
                DrawSparkle(draw, p, r * 1.15f, GoldBright, 0.55f);
                break;
            case MarkerKind.PhantomFlurry:
                draw.AddCircleFilled(p, r * 0.78f, glow, 18);
                draw.AddCircle(p, r * 1.02f, color, 22, 2.2f * scale);
                draw.AddCircle(p, r * 0.58f, Fade(CyanBright, strength * 0.85f), 16, 1.5f * scale);
                DrawDiamond(draw, p, r * 0.35f, r * 0.85f, 0, color, 1.4f * scale);
                break;
            case MarkerKind.PrimalCall:
                draw.AddCircleFilled(p, r * 0.92f, glow, 18);
                draw.AddCircle(p, r * 0.98f, color, 20, 2.4f * scale);
                DrawDiamond(draw, p, r * 0.72f, r * 0.72f, 0, GoldBright, 1.5f * scale);
                DrawSparkle(draw, p, r * 0.95f, color, 0.5f);
                break;
            case MarkerKind.WorldSphere:
                draw.AddCircleFilled(p, r * 1.05f, glow, 24);
                draw.AddCircle(p, r * 1.08f, color, 26, 2.4f * scale);
                draw.AddCircle(p, r * 0.72f, Fade(CyanBright, strength * 0.75f), 22, 1.4f * scale);
                draw.AddCircleFilled(p + new Vector2(-r * 0.34f, -r * 0.34f), r * 0.16f, Fade(White, strength * 0.8f), 10);
                break;
            case MarkerKind.EventHorizon:
                draw.AddCircleFilled(p, r * 0.70f, Fade(Navy18, strength * 0.88f), 22);
                draw.AddCircle(p, r * 1.05f, color, 24, 2.4f * scale);
                draw.AddCircle(p, r * 0.68f, Fade(Rose72, strength * 0.85f), 20, 1.5f * scale);
                break;
            case MarkerKind.PrismFracture:
                draw.AddCircleFilled(p, r * 0.84f, glow, 18);
                DrawDiamond(draw, p, r * 0.50f, r * 1.15f, 0, color, 2.1f * scale);
                DrawDiamond(draw, p, r * 1.15f, r * 0.50f, 0, Fade(White, strength * 0.85f), 1.4f * scale);
                DrawSparkle(draw, p, r * 0.80f, color, 0.45f);
                break;
            case MarkerKind.Stormcaller:
                draw.AddCircleFilled(p, r * 0.88f, glow, 18);
                draw.AddLine(p + new Vector2(-r * 0.18f, -r * 1.25f), p + new Vector2(r * 0.22f, -r * 0.10f), Fade(White, strength * 0.95f), 2.8f * scale);
                draw.AddLine(p + new Vector2(r * 0.22f, -r * 0.10f), p + new Vector2(-r * 0.20f, r * 0.15f), color, 2.6f * scale);
                draw.AddLine(p + new Vector2(-r * 0.20f, r * 0.15f), p + new Vector2(r * 0.16f, r * 1.22f), Fade(White, strength * 0.95f), 2.6f * scale);
                break;
            case MarkerKind.ResonanceRing:
                draw.AddCircle(p, r * 1.12f, color, 26, 2.2f * scale);
                draw.AddCircle(p, r * 0.78f, Fade(CyanBright, strength * 0.82f), 22, 1.5f * scale);
                draw.AddCircle(p, r * 0.42f, Fade(White, strength * 0.75f), 16, 1.1f * scale);
                break;
            case MarkerKind.ProtoBahamut:
            case MarkerKind.ProtoBahamutEvo:
                draw.AddCircleFilled(p, r * 1.15f, glow, 24);
                draw.AddCircle(p, r * 1.18f, color, 26, 2.8f * scale);
                DrawDiamond(draw, p, r * 0.78f, r * 0.78f, 0, GoldBright, 1.8f * scale);
                DrawSparkle(draw, p, r * 1.15f, color, 0.55f);
                break;
            case MarkerKind.RuneProc:
            case MarkerKind.RuneExplosiveCounter:
            case MarkerKind.RuneCrimsonRetribution:
            case MarkerKind.RuneTempestSurge:
            case MarkerKind.RuneAegisPulse:
            case MarkerKind.RuneSiphoningFang:
            case MarkerKind.RuneChainLightning:
            case MarkerKind.RuneExecutionersMark:
            case MarkerKind.RunePrimalEcho:
            case MarkerKind.RuneBerserkersHeart:
            case MarkerKind.RuneGlacialNova:
            case MarkerKind.RuneReapersHarvest:
            case MarkerKind.RuneAstralOverdrive:
            case MarkerKind.RuneAdamantBulwark:
                draw.AddCircleFilled(p, r * 0.78f, glow, 16);
                draw.AddCircle(p, r * 0.90f, color, 18, 2.0f * scale);
                DrawDiamond(draw, p, r * 0.42f, r * 0.72f, 0, GoldBright, 1.3f * scale);
                DrawSparkle(draw, p, r * 0.65f, color, 0.4f);
                break;
            case MarkerKind.MasterySakuraFlash:
                draw.AddCircleFilled(p, r * 0.88f, glow, 18);
                draw.AddLine(p + new Vector2(-r * 1.05f, r * 0.72f), p + new Vector2(r * 1.05f, -r * 0.72f), Fade(Plum97, strength * 0.95f), 2.8f * scale);
                DrawDiamond(draw, p + new Vector2(-r * 0.48f, -r * 0.44f), r * 0.24f, r * 0.14f, color);
                DrawDiamond(draw, p + new Vector2(r * 0.48f, r * 0.44f), r * 0.24f, r * 0.14f, color);
                DrawSparkle(draw, p, r * 0.82f, Fade(CrimsonBright, strength * 0.9f), 0.45f);
                break;
            case MarkerKind.MasteryCrescentRend:
                draw.AddCircleFilled(p, r * 0.76f, glow, 16);
                draw.AddCircle(p, r * 0.96f, color, 20, 1.8f * scale);
                draw.AddLine(p + new Vector2(-r * 0.92f, r * 0.84f), p + new Vector2(r * 0.92f, -r * 0.84f), Fade(White, strength * 0.92f), 2.8f * scale);
                draw.AddLine(p + new Vector2(-r * 0.56f, r * 0.98f), p + new Vector2(r * 0.98f, -r * 0.48f), color, 1.6f * scale);
                break;
            case MarkerKind.MasteryAlchemyCollapse:
                draw.AddCircleFilled(p, r * 0.92f, glow, 18);
                draw.AddCircle(p, r * 1.02f, color, 6, 2.4f * scale);
                DrawDiamond(draw, p, r * 0.62f, r * 0.62f, 0, Fade(GoldBright, strength * 0.95f), 1.6f * scale);
                DrawSparkle(draw, p, r * 0.88f, color, 0.5f);
                break;
            case MarkerKind.MasteryOuroborosSigil:
                draw.AddCircleFilled(p, r * 0.84f, glow, 20);
                draw.AddCircle(p, r * 1.04f, color, 24, 2.2f * scale);
                draw.AddCircle(p, r * 0.66f, Fade(GoldBright, strength * 0.88f), 20, 1.4f * scale);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * (MathF.Tau / 4f);
                    var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    DrawDiamond(draw, p + dir * (r * 0.85f), r * 0.16f, r * 0.16f, color);
                }
                break;
            case MarkerKind.MasterySpiritTempest:
                draw.AddCircleFilled(p, r * 0.92f, glow, 20);
                draw.AddCircle(p, r * 1.02f, color, 22, 2.2f * scale);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * (MathF.Tau / 4f) + 0.4f;
                    var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    draw.AddLine(p + dir * (r * 0.25f), p + dir * (r * 1.18f), Fade(GoldBright, strength * 0.92f), 2.1f * scale);
                }
                DrawSparkle(draw, p, r * 0.72f, Fade(White, strength * 0.9f), 0.45f);
                break;
            case MarkerKind.MasteryAstralEdge:
                draw.AddCircleFilled(p, r * 0.82f, glow, 18);
                draw.AddCircle(p, r * 0.96f, color, 20, 2.0f * scale);
                draw.AddLine(p + new Vector2(-r * 0.82f, -r * 0.82f), p + new Vector2(r * 0.82f, r * 0.82f), Fade(GoldBright, strength * 0.9f), 2.0f * scale);
                draw.AddLine(p + new Vector2(-r * 0.82f, r * 0.82f), p + new Vector2(r * 0.82f, -r * 0.82f), color, 2.2f * scale);
                DrawDiamond(draw, p, r * 0.34f, r * 0.34f, Fade(GoldBright, strength * 0.95f));
                break;
            case MarkerKind.MasteryCrimsonFlare:
                draw.AddCircleFilled(p, r * 0.95f, glow, 18);
                draw.AddCircle(p, r * 0.92f, color, 18, 2.2f * scale);
                DrawDiamond(draw, p, r * 0.32f, r * 1.24f, color, Fade(GoldBright, strength * 0.95f), 1.5f * scale);
                draw.AddLine(p + new Vector2(-r * 0.72f, 0f), p + new Vector2(r * 0.72f, 0f), Fade(GoldBright, strength * 0.9f), 2.0f * scale);
                break;
            case MarkerKind.MasteryInfernoLances:
                draw.AddCircleFilled(p, r * 0.86f, glow, 16);
                draw.AddCircle(p, r * 0.88f, color, 18, 1.8f * scale);
                draw.AddLine(p + new Vector2(-r * 0.88f, r * 0.88f), p + new Vector2(r * 0.88f, -r * 0.88f), color, 2.6f * scale);
                draw.AddLine(p + new Vector2(-r * 0.98f, r * 0.28f), p + new Vector2(r * 0.98f, -r * 0.28f), Fade(GoldBright, strength * 0.88f), 1.8f * scale);
                draw.AddLine(p + new Vector2(-r * 0.28f, r * 0.98f), p + new Vector2(r * 0.28f, -r * 0.98f), Fade(GoldBright, strength * 0.88f), 1.8f * scale);
                break;
            case MarkerKind.MasteryParadiseJudgment:
                draw.AddCircleFilled(p, r * 1.06f, glow, 22);
                draw.AddCircle(p, r * 1.12f, color, 24, 2.5f * scale);
                draw.AddCircle(p, r * 0.72f, Fade(CrimsonBright, strength * 0.88f), 20, 1.7f * scale);
                DrawDiamond(draw, p, r * 0.36f, r * 1.16f, 0, color, 1.7f * scale);
                DrawDiamond(draw, p, r * 1.16f, r * 0.36f, 0, color, 1.7f * scale);
                DrawSparkle(draw, p, r * 0.98f, Fade(White, strength * 0.95f), 0.55f);
                break;
            case MarkerKind.MasteryOrbitalVoid:
                draw.AddCircleFilled(p, r * 0.54f, Fade(Navy18, strength * 0.82f), 16);
                draw.AddCircle(p, r * 1.04f, color, 22, 2.2f * scale);
                DrawDiamond(draw, p, r * 1.16f, r * 0.42f, 0, Fade(CrimsonBright, strength * 0.88f), 1.5f * scale);
                DrawDiamond(draw, p, r * 0.42f, r * 1.16f, 0, color, 1.5f * scale);
                break;
            case MarkerKind.MasteryPlasmaSurge:
                draw.AddCircleFilled(p, r * 0.86f, glow, 18);
                draw.AddCircle(p, r * 0.98f, color, 20, 2.2f * scale);
                draw.AddLine(p + new Vector2(-r * 0.82f, -r * 0.52f), p + new Vector2(-r * 0.14f, r * 0.14f), Fade(GoldBright, strength * 0.95f), 2.4f * scale);
                draw.AddLine(p + new Vector2(-r * 0.14f, r * 0.14f), p + new Vector2(r * 0.18f, -r * 0.22f), Fade(White, strength * 0.95f), 2.4f * scale);
                draw.AddLine(p + new Vector2(r * 0.18f, -r * 0.22f), p + new Vector2(r * 0.86f, r * 0.48f), Fade(GoldBright, strength * 0.95f), 2.4f * scale);
                break;
            case MarkerKind.MasteryAetherBarrage:
                draw.AddCircleFilled(p, r * 0.82f, glow, 18);
                draw.AddCircle(p, r * 0.92f, color, 20, 1.9f * scale);
                draw.AddLine(p + new Vector2(-r * 0.95f, -r * 0.34f), p + new Vector2(r * 0.95f, -r * 0.34f), Fade(White, strength * 0.9f), 2.2f * scale);
                draw.AddLine(p + new Vector2(-r * 1.05f, 0f), p + new Vector2(r * 1.05f, 0f), color, 2.6f * scale);
                draw.AddLine(p + new Vector2(-r * 0.95f, r * 0.34f), p + new Vector2(r * 0.95f, r * 0.34f), Fade(White, strength * 0.9f), 2.2f * scale);
                break;
            case MarkerKind.MasteryChaosLegion:
                draw.AddCircleFilled(p, r * 0.72f, Fade(Umber16, strength * 0.85f), 18);
                draw.AddCircle(p, r * 1.06f, color, 18, 2.6f * scale);
                draw.AddLine(p + new Vector2(-r * 0.92f, -r * 0.92f), p + new Vector2(r * 0.92f, r * 0.92f), color, 2.6f * scale);
                draw.AddLine(p + new Vector2(-r * 0.92f, r * 0.92f), p + new Vector2(r * 0.92f, -r * 0.92f), Fade(Violet65, strength * 0.92f), 2.2f * scale);
                DrawDiamond(draw, p, r * 0.44f, r * 0.44f, 0, color, 1.5f * scale);
                break;
            case MarkerKind.MasteryAbyssalKarma:
                draw.AddCircleFilled(p, r * 0.68f, Fade(Navy18, strength * 0.82f), 16);
                draw.AddCircle(p, r * 0.98f, color, 20, 2.3f * scale);
                draw.AddCircle(p, r * 0.62f, Fade(Violet84, strength * 0.82f), 16, 1.4f * scale);
                draw.AddLine(p + new Vector2(0f, -r * 1.12f), p + new Vector2(0f, r * 1.12f), color, 2.2f * scale);
                DrawSparkle(draw, p, r * 0.72f, color, 0.45f);
                break;
            case MarkerKind.MasteryGlacialHowl:
                draw.AddCircleFilled(p, r * 0.92f, glow, 18);
                draw.AddCircle(p, r * 0.96f, color, 6, 2.2f * scale);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * (MathF.PI / 3f);
                    var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    draw.AddLine(p - dir * (r * 1.08f), p + dir * (r * 1.08f), Fade(Slate98, strength * 0.92f), 1.8f * scale);
                }
                break;
            case MarkerKind.MasteryFrostFang:
                draw.AddCircleFilled(p, r * 0.80f, glow, 16);
                draw.AddLine(p + new Vector2(-r * 0.82f, -r * 0.62f), p + new Vector2(0f, -r * 0.08f), color, 2.4f * scale);
                draw.AddLine(p + new Vector2(r * 0.82f, -r * 0.62f), p + new Vector2(0f, -r * 0.08f), color, 2.4f * scale);
                draw.AddLine(p + new Vector2(-r * 0.82f, r * 0.62f), p + new Vector2(0f, r * 0.08f), color, 2.4f * scale);
                draw.AddLine(p + new Vector2(r * 0.82f, r * 0.62f), p + new Vector2(0f, r * 0.08f), color, 2.4f * scale);
                DrawDiamond(draw, p, r * 0.42f, r * 0.78f, 0, Fade(Slate98, strength * 0.95f), 1.5f * scale);
                break;
            case MarkerKind.MasteryGallanzaSpearSurge:
                draw.AddCircleFilled(p, r * 0.94f, glow, 18);
                draw.AddCircle(p, r * 1.04f, color, 8, 2.5f * scale);
                draw.AddLine(p + new Vector2(0f, -r * 1.25f), p + new Vector2(0f, r * 1.15f), Fade(GoldBright, strength * 0.95f), 2.8f * scale);
                DrawDiamond(draw, p, r * 0.42f, r * 0.88f, 0, color, 1.8f * scale);
                break;
            case MarkerKind.MasteryGallanzaCataclysm:
                draw.AddCircleFilled(p, r * 1.14f, glow, 22);
                draw.AddCircle(p, r * 1.18f, color, 24, 2.8f * scale);
                draw.AddCircle(p, r * 0.76f, Fade(GoldBright, strength * 0.92f), 20, 1.8f * scale);
                for (var i = 0; i < 6; i++)
                {
                    var angle = i * (MathF.Tau / 6f);
                    var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    draw.AddLine(p + dir * (r * 0.36f), p + dir * (r * 1.32f), Fade(GoldBright, strength * 0.9f), 2.0f * scale);
                }
                DrawSparkle(draw, p, r * 0.98f, Fade(Cream97, strength * 0.95f), 0.55f);
                break;
            case MarkerKind.MasteryGallanzaSpinTremor:
                draw.AddCircleFilled(p, r * 0.96f, glow, 20);
                draw.AddCircle(p, r * 1.06f, color, 20, 2.4f * scale);
                draw.AddCircle(p, r * 0.64f, Fade(GoldBright, strength * 0.88f), 16, 1.6f * scale);
                break;
            case MarkerKind.MasteryCoreShockBlast:
                draw.AddCircleFilled(p, r * 0.90f, glow, 18);
                draw.AddCircle(p, r * 1.00f, color, 20, 2.3f * scale);
                DrawSparkle(draw, p, r * 0.88f, Fade(White, strength * 0.95f), 0.5f);
                break;
            case MarkerKind.MasteryEustaceThunderBurst:
                draw.AddCircleFilled(p, r * 0.94f, glow, 18);
                draw.AddCircle(p, r * 1.04f, color, 20, 2.4f * scale);
                draw.AddLine(p + new Vector2(-r * 0.78f, -r * 0.64f), p + new Vector2(r * 0.12f, r * 0.08f), Fade(White, strength * 0.95f), 2.6f * scale);
                draw.AddLine(p + new Vector2(r * 0.12f, r * 0.08f), p + new Vector2(-r * 0.16f, r * 0.22f), color, 2.4f * scale);
                draw.AddLine(p + new Vector2(-r * 0.16f, r * 0.22f), p + new Vector2(r * 0.78f, r * 0.72f), Fade(White, strength * 0.95f), 2.6f * scale);
                break;
            case MarkerKind.MasteryEugenDemolition:
                draw.AddCircleFilled(p, r * 1.08f, glow, 20);
                draw.AddCircle(p, r * 1.12f, color, 22, 2.6f * scale);
                DrawDiamond(draw, p, r * 0.68f, r * 0.68f, 0, Fade(GoldBright, strength * 0.92f), 1.8f * scale);
                DrawSparkle(draw, p, r * 0.92f, Fade(Amber95, strength * 0.95f), 0.55f);
                break;
            case MarkerKind.MasteryEugenCausticHaze:
                draw.AddCircleFilled(p, r * 1.02f, glow, 22);
                draw.AddCircle(p, r * 1.04f, color, 22, 2.0f * scale);
                draw.AddCircle(p, r * 0.68f, Fade(Green93, strength * 0.80f), 18, 1.4f * scale);
                break;
            default:
                draw.AddCircle(p, r, color, 8, 2 * scale);
                break;
        }
    }

    // ---- F3 diagnostics (right side, between the objective block and the skill palette) ----

    private void DrawDiagnostics(ImDrawListPtr draw, Vector2 size, float scale, HudState hud)
    {
        var d = hud.Diagnostics;
        int rem = (int)Math.Ceiling(Math.Clamp(hud.DurationSeconds - hud.ActiveSeconds, 0, Math.Max(0, hud.DurationSeconds)));
        int elapsed = (int)Math.Floor(Math.Max(0, hud.ActiveSeconds));
        float excessCrit = CritOverflow.ExcessPercent(hud.BuildStats.CritRate);
        float partyHpMult = 1f + 0.33f * Math.Max(0, hud.PartyCount - 1);
        float customHpMult = Encounters.CustomHpScaleAt((int)Math.Round(Math.Max(0, hud.ActiveSeconds) * RunDirector.TicksPerSecond));
        uint ok = Green, warn = GoldBright, bad = CrimsonBright;

        (string Key, string Val, uint Col)[] rows =
        [
            ("FPS / Frame", $"{d.Fps:0.0} fps  ({d.FrameMeanMs:0.0} / p95 {d.FrameP95Ms} / p99 {d.FrameP99Ms} ms)", d.FrameMeanMs > 33f ? bad : d.FrameMeanMs > 22f ? warn : ok),
            ("Memory / VRAM", $"Priv {d.PrivateMiB} / WS {d.WorkingMiB} / GPU {(d.GpuLocalMiB > 0 ? $"{d.GpuLocalMiB} MiB" : "n/a")}", HudText),
            ("Horde Living/Tgt", $"{hud.Enemies} / {d.TargetMobs}  (Cap {d.EnemyLimit}, Boss {hud.Bosses})", hud.Enemies >= 250 ? warn : CyanBright),
            ("Tracked / Pending", $"{d.AllocatedActors} alloc  /  {d.PendingSpawns} pending  /  {d.RecycledMobs} recycled", HudSoft),
            ("Entity Table", d.EntityTableCapacity > 0 ? $"{d.EntityTableUsed:N0} / {d.EntityTableCapacity:N0} slots" : "scanning...", d.EntityTableUsed > 4000 ? bad : HudSoft),
            ("Spawn Lifecycle", $"Created {d.TotalCreated:N0}  /  Retired {d.TotalRetired:N0}  /  KO {hud.Defeated:N0}", HudSoft),
            ("Wave Scaling", $"Lv.{d.WaveMobLevel}  /  ATK {d.EnemyAtkMult:0.0}x  /  HP {partyHpMult * customHpMult:0.00}x ({customHpMult:0.0}x)", GoldBright),
            ("Spells / VFX", $"Casts {d.SpellCasts}  Hits {d.SpellHits}  Ref {d.SpellRefused}  |  VFX {d.ActiveVfx} (+{d.PendingVfx}q)", CyanBright),
            ("Audio SE Pools", d.SeCapacity > 0 || d.EmitterCapacity > 0 ? $"SE {d.SeUsed}/{d.SeCapacity}  |  3D {d.EmitterUsed}/{d.EmitterCapacity}" : "n/a",
                (d.SeCapacity > 0 && d.SeUsed >= d.SeCapacity * 0.80f) || (d.EmitterCapacity > 0 && d.EmitterUsed >= d.EmitterCapacity * 0.80f)
                    ? bad
                    : (d.SeCapacity > 0 && d.SeUsed >= d.SeCapacity * 0.60f) || (d.EmitterCapacity > 0 && d.EmitterUsed >= d.EmitterCapacity * 0.60f)
                        ? warn : ok),
            ("Player Offense", $"ATK {hud.BuildStats.Attack:N0}  Crit {hud.BuildStats.CritRate:0.#}%{(excessCrit > 0 ? $" (+{excessCrit:0.#}%)" : "")}  SBA +{hud.PartyStats.SbaDamageBonus:0}%", GoldBright),
            ("Crash/Leak Guards", $"NetSync {d.NetSyncNullGuards}  |  Stray +{d.StrayPromoted} / -{d.StrayDeadCleaned} dead", d.NetSyncNullGuards > 0 ? warn : ok),
            ("Timer / Seed", $"{elapsed / 60:00}:{elapsed % 60:00} (-{rem / 60:00}:{rem % 60:00})  Seed {d.RunSeed}", HudMuted),
            ("Active Hooks", string.IsNullOrEmpty(d.ActiveHooks) ? "-" : d.ActiveHooks, HudMuted),
        ];

        var w = Math.Min(430f * scale, size.X * 0.42f);
        var headerH = 28f * scale;
        var rowH = 19f * scale;
        var h = headerH + rows.Length * rowH + 12f * scale;
        var min = new Vector2(size.X - w - 22f * scale, 470f * scale);
        var max = min + new Vector2(w, h);

        FadePlate(draw, min, max, Tint(Navy18, 200), 0.12f, 0f, 10f * scale);
        draw.AddRectFilled(new Vector2(max.X - 3f * scale, min.Y), max, Fade(Cyan, 0.8f));
        var titleW = TextSpaced(draw, _small, Font.Caption * scale, new Vector2(min.X + 24f * scale, min.Y + 8f * scale), CyanBright, "LIVE DIAGNOSTICS", 2f * scale);
        DrawDiamond(draw, new Vector2(min.X + 16f * scale, min.Y + 14f * scale), 3.5f * scale, 3.5f * scale, Cyan);
        AlignRight(draw, _small, Font.Caption * scale, new Vector2(max.X - 14f * scale, min.Y + 6f * scale), HudMuted, "F3  hide");
        draw.AddLine(new Vector2(min.X + 22f * scale, min.Y + headerH), new Vector2(max.X - 10f * scale, min.Y + headerH), Fade(Cyan, 0.35f), scale);

        var y = min.Y + headerH + 5f * scale;
        var fsz = Font.Caption * scale;
        for (int i = 0; i < rows.Length; i++)
        {
            Text(draw, _small, fsz, new Vector2(min.X + 22f * scale, y), HudMuted, rows[i].Key);
            var maxValW = w - 150f * scale;
            AlignRight(draw, _small, fsz, new Vector2(max.X - 14f * scale, y), rows[i].Col, FitText(_small, fsz, rows[i].Val, maxValW));
            y += rowH;
        }
        _ = titleW;
    }

    // ---- town prompt ----

    private void DrawTownHint(ImDrawListPtr dl, Vector2 screen, float s)
    {
        var fadeIn = Math.Clamp(_townHintAge / 0.4f, 0f, 1f);
        var fadeOut = Math.Clamp((TownHintSeconds - _townHintAge) / 0.8f, 0f, 1f);
        var alpha = Math.Min(fadeIn, fadeOut);
        if (alpha <= 0.01f) return;
        var y = screen.Y * 0.6f;
        var x = 26f * s;
        var keyW = MeasureKeycap("F4", s);
        var label = "Chaos++ Survivors Hub";
        var sub = "Shop  ·  Music  ·  Attacks  ·  Passives  ·  Runes  ·  Masteries";
        var w = keyW + 30f * s + Math.Max(Measure(_body, Font.Value * s, label).X, Measure(_small, Font.Caption * s, sub).X) + 40f * s;
        var h = 52f * s;
        FadePlate(dl, new Vector2(x - 26f * s, y), new Vector2(x + w, y + h), Fade(Tint(Navy18, 190), alpha), 0f, 0.35f, 12f * s);
        dl.AddRectFilled(new Vector2(x - 26f * s, y), new Vector2(x - 23f * s, y + h), Fade(Gold, alpha));
        Keycap(dl, new Vector2(x, y + h * 0.5f), "F4", s, alpha);
        HudLabel(dl, _body, Font.Value * s, new Vector2(x + keyW + 12f * s, y + 6f * s), Fade(GoldBright, alpha), label, s, bold: true);
        Text(dl, _small, Font.Caption * s, new Vector2(x + keyW + 12f * s, y + 30f * s), Fade(HudSoft, alpha), sub);
    }
}
