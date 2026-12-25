using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Standalone in-game Animation Studio Debug Menu (toggled with F7 in any game state, or from the
/// F5 Training Sandbox Events tab). Runs 100% overlay-locally on synthetic preview state: never writes
/// to MetaProfileStore, Gold, Rupies, MSP, or RunDirector, and yields immediately if a live combat modal opens.
/// </summary>
internal sealed partial class SurvivorOverlay
{
    private enum AnimPreviewKind
    {
        None = 0,
        WagerModal = 1,
        WagerCeremony = 2,
        Victory = 3,
        Treasure = 4,
        Draft = 5,
        SierokarteCutIn = 6,
        HistoriathCutIn = 7,
        RolanRoll = 8,
        BossCutIn = 9,
    }

    private readonly record struct AnimHitButton(string Id, Vector4 Rect, Action OnClick);

    private bool _animDebugOpen;
    private bool _lastF7Down;
    private AnimPreviewKind _animPreviewKind;
    private float _animPreviewSpeed = 1.0f;
    private bool _animPreviewPaused;
    private int _animPreviewWagerMode; // 0 = Random (42/25/33), 1 = Force Win, 2 = Force Push, 3 = Force Bust
    private bool _animPreviewVictoryNewBest = true;
    private bool _animPreviewVictoryHasWager = true;
    private int _animPreviewSeq = 9000;
    private string _animPreviewTitle = string.Empty;
    private string? _animDebugHoveredBtn;
    private readonly List<AnimHitButton> _animDebugButtons = new(48);
    private readonly List<AnimHitButton> _animTransportButtons = new(12);
    private Vector4 _animTransportRect;

    private WagerModalState? _animPreviewWagerModal;
    private WagerCeremony? _animPreviewWagerCeremony;
    private RunHighlightSummary? _animPreviewVictory;
    private TreasureCeremony? _animPreviewTreasure;
    private HudState? _animPreviewDraft;
    private float _animPreviewCutInElapsed;
    private int _animPreviewBossIndex;
    private RolanShopState? _animPreviewRoll;
    private RollRevealClock _animPreviewRollClock;
    private float _animPreviewRollAfter;
    private int _animPreviewRollsLeft;
    private bool _animPreviewRollSubstats;
    private readonly RunRandom _animPreviewRng = new(Environment.TickCount);

    internal bool AnimDebugOpen
    {
        get => _animDebugOpen;
        set
        {
            _animDebugOpen = value;
            if (!value) ClearAnimPreview();
        }
    }

    private bool IsAnimPreviewActive => _animDebugOpen && _animPreviewKind != AnimPreviewKind.None;

    internal void OpenAnimDebugStudio()
    {
        _animDebugOpen = true;
        _trainingDockOpen = false;
        _vfxDebugOpen = false;
        ClearAnimPreview();
        PlaySfx(SfxTab);
    }

    private void ClearAnimPreview()
    {
        _animPreviewKind = AnimPreviewKind.None;
        _animPreviewPaused = false;
        _animPreviewTitle = string.Empty;
        _animPreviewWagerModal = null;
        _animPreviewWagerCeremony = null;
        _animPreviewVictory = null;
        _animPreviewTreasure = null;
        _animPreviewDraft = null;
        _animPreviewRoll = null;
        _animPreviewRollsLeft = 0;
        _animPreviewCutInElapsed = 0f;
        _animTransportRect = default;
        _animTransportButtons.Clear();
    }

    private void LaunchWagerModalPreview(bool lowGold)
    {
        _animPreviewSeq++;
        _animPreviewKind = AnimPreviewKind.WagerModal;
        _animPreviewPaused = false;
        _animPreviewTitle = lowGold ? "Wager Modal (Low Gold)" : "Altar of Fortune (Interactive)";
        _animPreviewWagerModal = new WagerModalState(
            AltarId: _animPreviewSeq,
            Stake: lowGold ? 0 : 192,
            CurrentRunGold: lowGold ? 12 : 6_420,
            WinChancePct: WagerSystem.WinChancePct,
            PushChancePct: WagerSystem.PushChancePct,
            BustChancePct: WagerSystem.BustChancePct,
            ExpectedMultiplier: WagerSystem.ExpectedMultiplier,
            CursedWaveSeconds: WagerSystem.CursedWaveDurationTicks / RunDirector.TicksPerSecond,
            CursedWaveExtraMobs: WagerSystem.CursedWaveExtraMobs,
            OpenGuardSeconds: WagerSystem.OpenGuardSeconds);
        _wagerAltarId = _animPreviewSeq;
        _wagerAnimElapsed = 0f;
        _wagerAcceptHovered = false;
        _wagerDeclineHovered = false;
        PlaySfx(UiCue.Open);
    }

    private void LaunchWagerCeremonyPreview(WagerResultKind? forcedOutcome = null)
    {
        _animPreviewSeq++;
        WagerResultKind outcome;
        if (forcedOutcome is { } f)
            outcome = f;
        else if (_animPreviewWagerMode == 1)
            outcome = WagerResultKind.Win;
        else if (_animPreviewWagerMode == 2)
            outcome = WagerResultKind.Push;
        else if (_animPreviewWagerMode == 3)
            outcome = WagerResultKind.Bust;
        else
        {
            int roll = Random.Shared.Next(100);
            outcome = roll < WagerSystem.WinChancePct ? WagerResultKind.Win
                : roll < WagerSystem.WinChancePct + WagerSystem.PushChancePct ? WagerResultKind.Push
                : WagerResultKind.Bust;
        }

        const long stake = 192;
        const long goldBefore = 6_420;
        long payout = outcome == WagerResultKind.Win ? stake * 2 : outcome == WagerResultKind.Push ? stake : 0;
        long net = outcome == WagerResultKind.Win ? stake : outcome == WagerResultKind.Bust ? -stake : 0;
        _animPreviewKind = AnimPreviewKind.WagerCeremony;
        _animPreviewPaused = false;
        _animPreviewTitle = $"Wager Wheel: {outcome.ToString().ToUpperInvariant()}";
        _animPreviewWagerCeremony = new WagerCeremony(
            CeremonyId: _animPreviewSeq,
            AltarId: _animPreviewSeq,
            Outcome: outcome,
            Stake: stake,
            Payout: payout,
            NetGold: net,
            GoldBefore: goldBefore,
            GoldAfter: goldBefore + net,
            SpawnCursedWave: outcome == WagerResultKind.Bust,
            CursedWaveSeconds: WagerSystem.CursedWaveDurationTicks / RunDirector.TicksPerSecond,
            CursedWaveExtraMobs: WagerSystem.CursedWaveExtraMobs,
            CelebrationKind: outcome == WagerResultKind.Win ? 1 : 0,
            VisualSeed: _animPreviewSeq * 1337 + (int)outcome * 71);
        _wagerCeremonyId = _animPreviewSeq;
        _wagerCeremonyAnimElapsed = 0f;
        _wagerLastTickSector = -1;
        _wagerPegKickAge = 99f;
        _wagerCeremonyClaimHovered = false;
        PlaySfx(SfxDecide);
    }

    private void LaunchVictoryPreview(string rank)
    {
        _animPreviewSeq++;
        long gold = rank switch
        {
            "SSS" => 21_640,
            "SS" => 17_850,
            "S" => 13_420,
            "A" => 9_840,
            "B" => 6_210,
            _ => 3_420,
        };
        bool newBest = _animPreviewVictoryNewBest;
        long prevBest = newBest ? Math.Max(0, gold - 2_180) : gold + 4_500;
        _animPreviewKind = AnimPreviewKind.Victory;
        _animPreviewPaused = false;
        _animPreviewTitle = $"Victory Screen ({rank})";
        _animPreviewVictory = new RunHighlightSummary(
            Rank: rank,
            TotalGold: gold,
            PreviousBestGold: prevBest,
            IsNewBestGold: newBest,
            PeakHit: rank is "SSS" or "SS" ? 42_180_000 : rank is "S" or "A" ? 13_595_342 : 412_000,
            BiggestChestGold: rank is "SSS" or "SS" ? 1_120 : rank is "S" or "A" ? 760 : 150,
            MimicsSlain: rank is "SSS" or "SS" ? 4 : rank == "S" ? 3 : rank == "A" ? 1 : 0,
            SupplyVaults: rank is "SSS" or "SS" ? 7 : rank == "S" ? 5 : rank == "A" ? 2 : 0,
            FeversTriggered: rank is "SSS" or "SS" ? 16 : rank == "S" ? 9 : rank == "A" ? 4 : 1,
            ChestsOpened: rank is "SSS" or "SS" ? 47 : rank == "S" ? 26 : rank == "A" ? 14 : 6,
            TripleChests: rank is "SSS" or "SS" ? 8 : rank == "S" ? 4 : rank == "A" ? 1 : 0,
            MegaChests: rank is "SSS" ? 3 : rank is "SS" or "S" ? 2 : 0,
            WagerNetGold: _animPreviewVictoryHasWager ? (rank is "C" or "B" ? -192 : 384) : 0,
            WagerWins: _animPreviewVictoryHasWager ? (rank is "C" or "B" ? 0 : 2) : 0,
            WagerPushes: _animPreviewVictoryHasWager ? 1 : 0,
            WagerBusts: _animPreviewVictoryHasWager ? 1 : 0);
        _victoryOpen = true;
        _victoryAnimElapsed = 0f;
        _victoryClaimHovered = false;
        PlaySfx(UiCue.Open);
    }

    private void LaunchTreasurePreview(int actualTier, int visualShellTier = 0)
    {
        _animPreviewSeq++;
        bool fakeout = visualShellTier > 0 && visualShellTier < actualTier;
        var items = actualTier >= 5
            ? new TreasurePrizeItem[]
            {
                new("Lapide", "Tempest of Seven", "EVOLVED", IsSpecial: true, IsEvolution: true),
                new("Skyfall", "Skyfall", "RANK 4"),
                new("Astral Might", "Astral Might", "RANK 5"),
                new("Spell Echo", "Spell Echo", "RANK 3"),
                new("Green Potion", "Green Potion", "RESTORE", IsHealing: true),
            }
            : actualTier >= 3
                ? new TreasurePrizeItem[]
                {
                    new("Whirlwind", "Whirlwind", "RANK 4"),
                    new("Arcane Haste", "Arcane Haste", "RANK 3"),
                    new("Green Potion", "Green Potion", "RESTORE", IsHealing: true),
                }
                : new TreasurePrizeItem[]
                {
                    new("Flame Pillar", "Flame Pillar", "RANK 3"),
                };
        _animPreviewKind = AnimPreviewKind.Treasure;
        _animPreviewPaused = false;
        _animPreviewTitle = fakeout ? $"Chest Fakeout {visualShellTier}× → {actualTier}×" : $"Treasure Chest {actualTier}×";
        _animPreviewTreasure = new TreasureCeremony(
            CeremonyId: _animPreviewSeq,
            Tier: actualTier,
            GoldAwarded: actualTier >= 5 ? 920 : actualTier >= 3 ? 310 : 95,
            RerollsAdded: actualTier >= 5 ? 2 : actualTier >= 3 ? 1 : 0,
            OpensDraftAfter: false,
            Items: items,
            VisualShellTier: fakeout ? visualShellTier : actualTier,
            IsFakeout: fakeout,
            FakeoutCrackSeconds: fakeout ? TreasureRevealTiming.FakeoutCrackSecondsFor(actualTier) : 0f);
        _treasureId = _animPreviewSeq;
        _treasureAnimElapsed = 0f;
        _treasureClaimHovered = false;
        PlaySfx(SfxDecide);
    }

    private void LaunchDraftPreview()
    {
        _animPreviewSeq++;
        _animPreviewKind = AnimPreviewKind.Draft;
        _animPreviewPaused = false;
        _animPreviewTitle = "Draft Flip (Foil Overcharge + Evolution)";
        _animPreviewDraft = new HudState(
            Visible: true,
            Status: "Preview",
            ActiveSeconds: 840,
            DurationSeconds: 1800,
            Level: 24,
            Experience: 0,
            NextLevelExperience: 100,
            Enemies: 42,
            Bosses: 1,
            PartyCount: 1,
            Gold: 6_420,
            BankedGold: 18_500,
            OfferId: _animPreviewSeq,
            Rerolls: 3,
            RerollAvailable: true,
            Cards:
            [
                new UpgradeCard("Skyfall", "Call Bahamut's judgment from above.", 2, "Attack", IsEvolution: false, MaxRank: 5,
                    Stats: [new ShopEffectLine("Power", "18.0x", "28.5x"), new ShopEffectLine("Radius", "6.2m", "7.4m")],
                    IsOvercharged: true),
                new UpgradeCard("Tempest of Seven", "Evolved Lapide: relentless twin-phase skyfall blades.", 5, "Evolution", IsEvolution: true, MaxRank: 5,
                    Stats: [new ShopEffectLine("Power", "34.0x", "52.0x"), new ShopEffectLine("Cooldown", "6.2s", "5.4s")]),
                new UpgradeCard("Spell Echo", "Chance for spells to echo after 0.4s.", 3, "Passive", IsEvolution: false, MaxRank: 5,
                    Stats: [new ShopEffectLine("Multicast", "30%", "40%")]),
            ],
            Markers: [],
            AttackSlots: [],
            PassiveSlots: []);
        _offerId = _animPreviewSeq;
        _offerAnimElapsed = 0f;
        _combatHovered = -1;
        _draftRerollHovered = false;
        PlaySfx(UiCue.LevelUp);
    }

    private void LaunchCutInPreview(bool historiath)
    {
        _animPreviewSeq++;
        _animPreviewKind = historiath ? AnimPreviewKind.HistoriathCutIn : AnimPreviewKind.SierokarteCutIn;
        _animPreviewPaused = false;
        _animPreviewTitle = historiath ? "Historiath Arrival Cut-In" : "Sierokarte Arrival Cut-In";
        _animPreviewCutInElapsed = 0f;
        PlaySfx(UiCue.Event);
    }

    /// <summary>Steps through every boss in the pools, so each piece of art can be checked without waiting for a spawn.</summary>
    private void LaunchBossCutInPreview()
    {
        int[][] pools = [Encounters.EarlyBosses, Encounters.MidBosses, Encounters.HighBosses, Encounters.EndgameBosses];
        int[] models = pools.SelectMany(pool => pool).Distinct().ToArray();
        int index = _animPreviewBossIndex++ % models.Length;
        int model = models[index], partner = model == 0x8000 ? 0x8100 : 0;
        _animPreviewSeq++;
        _animPreviewKind = AnimPreviewKind.BossCutIn;
        _animPreviewPaused = false;
        _animPreviewTitle = $"Boss Arrival: {Encounters.BossName(model)}";
        _animPreviewCutInElapsed = 0f;
        StartBossCutIn(new BossCutInState(_animPreviewSeq, model, Encounters.BossName(model), partner,
            partner == 0 ? null : Encounters.BossName(partner), 300, index % 7 + 1, 7));
        _bossCutInElapsed = 99f; // the studio clock drives the frame, not the live one
        PlaySfx(UiCue.BossArrival);
    }

    /// <summary>Shows one Rolan roll on the real shop screen, on the same plan and sounds a paid roll uses.</summary>
    private void LaunchRollPreview(RolanTier grade, int rollsLeft = 0)
    {
        _animPreviewRoll = BuildRollPreview(++_animPreviewSeq, grade, _animPreviewRollSubstats);
        _animPreviewKind = AnimPreviewKind.RolanRoll;
        _animPreviewPaused = false;
        _animPreviewRollsLeft = rollsLeft;
        _animPreviewTitle = $"Rolan roll {RolanCatalog.TierLabel(grade)}  ·  {RollRevealPlan.Selected}" +
            (rollsLeft > 0 ? $"  ·  {rollsLeft} to go" : "");
        StartRollPreviewClock(RollRevealPlan.For(grade, RollRevealPlan.Selected));
    }

    private void StartRollPreviewClock(RollRevealPlan plan)
    {
        _animPreviewRollClock.Start(plan);
        _animPreviewRollAfter = 0;
        PlayRollPreviewCues();
    }

    private void PlayRollPreviewCues()
    {
        while (_animPreviewRollClock.TryTakeCue(out var cue, _animPreviewSpeed)) PlaySfx(cue);
    }

    internal static RolanShopState BuildRollPreview(int shopId, RolanTier grade, bool substats)
    {
        var forge = new RolanState();
        var progression = new Progression(new RunRandom(302), default) { Rolan = forge };
        foreach (var id in new[] { UpgradeId.Might, UpgradeId.Haste, UpgradeId.Armor })
            progression.SetPassiveSandbox(id, Progression.MaxRank(id));
        foreach (var id in new[] { UpgradeId.Lapide, UpgradeId.Whirlwind, UpgradeId.ProtoBahamut })
            progression.SetSpellSandbox(id, 5, true);
        forge.BeginVisit(progression, isAnchorVisit: false);
        RolanSubstatRoll Slot(RolanSubstatKind kind, RolanTier tier) => new(kind, tier, RolanCatalog.GetSubstat(kind).TierValues[(int)tier]);
        int armor = (int)UpgradeId.Armor - Progression.SpellCount;
        forge.SetSubstatDirect(armor, 0, Slot(RolanSubstatKind.MaxHpPct, RolanTier.B));
        forge.SetSubstatDirect(armor, 1, Slot(RolanSubstatKind.Armor, RolanTier.C));
        forge.SetSubstatDirect(armor, 2, Slot(RolanSubstatKind.CritRate, RolanTier.B));
        forge.SetSpellModDirect(UpgradeId.ProtoBahamut, new(RolanSpellModKind.SbaDynamo, RolanTier.B, 0.8f));
        var shop = forge.BuildShopState(shopId, progression, 1264, true, ExchangeCatalog.TransmarvelVoucherFallbackId,
            ExchangeCatalog.TransmarvelVoucherFallbackSprite, true, 0, "", 0);
        if (substats)
        {
            var low = (RolanTier)Math.Min((int)grade, (int)RolanTier.B);
            return shop with
            {
                PendingSubstatRoll = new(armor, "Aegis Plate", forge.GetSubstats(armor),
                    [Slot(RolanSubstatKind.CritRate, RolanTier.C), Slot(RolanSubstatKind.DamageCap, grade), Slot(RolanSubstatKind.MaxHpPct, low)])
            };
        }
        var entry = shop.EvolvedSpells.First(e => e.UpgradeId == UpgradeId.ProtoBahamut);
        var candidate = new RolanSpellModRoll(RolanSpellModKind.AegisWeave, grade,
            RolanCatalog.GetSpellMod(RolanSpellModKind.AegisWeave)!.TierValues[(int)grade]);
        return shop with
        {
            PendingSpellModRoll = new(entry.SpellIndex, entry.EvolvedName, entry.CurrentMod, entry.CurrentModName, entry.CurrentModSummary,
                candidate, "", RolanCatalog.FormatSpellModSummary(candidate, entry.CastProcCoeff))
        };
    }

    private void DrawRollPreview(ImDrawListPtr dl, Vector2 size, float s, RolanShopState shop)
    {
        PreviewForgePostRevealSeconds = _animPreviewRollAfter;
        DrawRolanShop(dl, size, s, shop with
        {
            ShopRollRevealProgress = _animPreviewRollClock.Progress, ShopRollReveal = _animPreviewRollClock.Plan
        });
        PreviewForgePostRevealSeconds = null;
    }

    private void ReplayCurrentAnimPreview()
    {
        _animPreviewPaused = false;
        switch (_animPreviewKind)
        {
            case AnimPreviewKind.WagerModal:
                _wagerAnimElapsed = 0f;
                PlaySfx(UiCue.Open);
                break;
            case AnimPreviewKind.WagerCeremony:
                _wagerCeremonyAnimElapsed = 0f;
                _wagerLastTickSector = -1;
                _wagerPegKickAge = 99f;
                PlaySfx(SfxDecide);
                break;
            case AnimPreviewKind.Victory:
                _victoryAnimElapsed = 0f;
                PlaySfx(UiCue.Open);
                break;
            case AnimPreviewKind.Treasure:
                _treasureAnimElapsed = 0f;
                PlaySfx(SfxDecide);
                break;
            case AnimPreviewKind.Draft:
                _offerAnimElapsed = 0f;
                PlaySfx(UiCue.LevelUp);
                break;
            case AnimPreviewKind.RolanRoll:
                StartRollPreviewClock(_animPreviewRollClock.Plan!);
                break;
            case AnimPreviewKind.SierokarteCutIn:
            case AnimPreviewKind.HistoriathCutIn:
            case AnimPreviewKind.BossCutIn:
                _animPreviewCutInElapsed = 0f;
                PlaySfx(UiCue.Event);
                break;
        }
    }

    private void PollAnimDebugInput(Vector2 displaySize, Controls pressed, float dt)
    {
        var mouse = ReadMouseInDisplaySpace(displaySize);
        float effDt = _animPreviewPaused ? 0f : dt * _animPreviewSpeed;

        // 1. Check floating transport bar first while a preview is running (clicks here never skip/dismiss the preview).
        bool overTransport = _animPreviewKind != AnimPreviewKind.None && Inside(_animTransportRect, mouse);
        if (_animPreviewKind != AnimPreviewKind.None)
        {
            string? tHover = null;
            AnimHitButton? tHit = null;
            for (int i = 0; i < _animTransportButtons.Count; i++)
            {
                if (Inside(_animTransportButtons[i].Rect, mouse))
                {
                    tHover = _animTransportButtons[i].Id;
                    tHit = _animTransportButtons[i];
                    break;
                }
            }
            if (tHover is not null && tHover != _animDebugHoveredBtn)
                PlayHoverSfx();
            if (tHover is not null)
                _animDebugHoveredBtn = tHover;
            else if (overTransport)
                _animDebugHoveredBtn = null;

            if ((pressed & Controls.MouseLeft) != 0 && tHit is { } clickedTransport)
            {
                clickedTransport.OnClick();
                return;
            }
            if (overTransport)
                return;

            // Advance the active preview's timeline cleanly with playback speed & pause.
            switch (_animPreviewKind)
            {
                case AnimPreviewKind.WagerModal:
                {
                    if (effDt > 0f) _wagerAnimElapsed = MathF.Min(30f, _wagerAnimElapsed + effDt);
                    var wm = _animPreviewWagerModal!;
                    bool guardOpen = _wagerAnimElapsed >= wm.OpenGuardSeconds && wm.Stake >= WagerSystem.MinStake;
                    bool prevAcc = _wagerAcceptHovered, prevDec = _wagerDeclineHovered;
                    _wagerAcceptHovered = guardOpen && Inside(_wagerAcceptRect, mouse);
                    _wagerDeclineHovered = Inside(_wagerDeclineRect, mouse);
                    if ((_wagerAcceptHovered && !prevAcc) || (_wagerDeclineHovered && !prevDec)) PlayHoverSfx();

                    if ((pressed & Controls.Close) != 0 || ((pressed & Controls.MouseLeft) != 0 && _wagerDeclineHovered))
                    {
                        PlaySfx(UiCue.Close);
                        ClearAnimPreview();
                    }
                    else if (guardOpen && ((pressed & Controls.WagerAccept) != 0 || ((pressed & Controls.MouseLeft) != 0 && _wagerAcceptHovered)))
                    {
                        // Interactive round-trip: Stake transitions immediately into the Fate Wheel Ceremony!
                        LaunchWagerCeremonyPreview();
                    }
                    return;
                }
                case AnimPreviewKind.WagerCeremony:
                {
                    if (effDt > 0f)
                    {
                        _wagerCeremonyAnimElapsed = MathF.Min(30f, _wagerCeremonyAnimElapsed + effDt);
                        _wagerPegKickAge = MathF.Min(99f, _wagerPegKickAge + effDt);
                    }
                    bool claimReady = WagerRevealTiming.IsClaimReady(_wagerCeremonyAnimElapsed);
                    bool prevHov = _wagerCeremonyClaimHovered;
                    _wagerCeremonyClaimHovered = claimReady && Inside(_wagerCeremonyClaimRect, mouse);
                    if (_wagerCeremonyClaimHovered && !prevHov) PlayHoverSfx();

                    bool anyAdvance = (pressed & (Controls.Confirm | Controls.Close | Controls.Key1 | Controls.MouseLeft)) != 0;
                    if (anyAdvance)
                    {
                        if (WagerRevealTiming.CanSkip(_wagerCeremonyAnimElapsed))
                            SkipWager();
                        else if (claimReady || (pressed & Controls.Close) != 0)
                        {
                            PlaySfx(UiCue.Close);
                            ClearAnimPreview();
                        }
                    }
                    return;
                }
                case AnimPreviewKind.Victory:
                {
                    if (effDt > 0f) _victoryAnimElapsed = MathF.Min(30f, _victoryAnimElapsed + effDt);
                    bool claimReady = VictoryRevealTiming.IsClaimReady(_victoryAnimElapsed);
                    bool prevHov = _victoryClaimHovered;
                    _victoryClaimHovered = claimReady && Inside(_victoryClaimRect, mouse);
                    if (_victoryClaimHovered && !prevHov) PlayHoverSfx();

                    bool keyAdvance = (pressed & (Controls.Confirm | Controls.Close | Controls.Key1)) != 0;
                    bool clickAdvance = (pressed & Controls.MouseLeft) != 0 && (!claimReady || _victoryClaimHovered);
                    if (keyAdvance || clickAdvance)
                    {
                        if (VictoryRevealTiming.CanSkip(_victoryAnimElapsed))
                            SkipVictory();
                        else if (claimReady || (pressed & Controls.Close) != 0)
                        {
                            PlaySfx(SfxDecide);
                            ClearAnimPreview();
                        }
                    }
                    return;
                }
                case AnimPreviewKind.Treasure:
                {
                    if (effDt > 0f) _treasureAnimElapsed = MathF.Min(30f, _treasureAnimElapsed + effDt);
                    var tc = _animPreviewTreasure!;
                    bool claimReady = TreasureRevealTiming.IsClaimReady(_treasureAnimElapsed, tc.Tier, tc.Items.Length);
                    bool prevHov = _treasureClaimHovered;
                    _treasureClaimHovered = claimReady && Inside(_treasureClaimRect, mouse);
                    if (_treasureClaimHovered && !prevHov) PlayHoverSfx();

                    bool anyAdvance = (pressed & (Controls.Confirm | Controls.Close | Controls.Key1 | Controls.MouseLeft)) != 0;
                    if (anyAdvance)
                    {
                        if (TreasureRevealTiming.CanSkip(_treasureAnimElapsed, tc.Tier, tc.Items.Length))
                            SkipTreasure(tc);
                        else if (claimReady || (pressed & Controls.Close) != 0)
                        {
                            PlaySfx(SfxDecide);
                            ClearAnimPreview();
                        }
                    }
                    return;
                }
                case AnimPreviewKind.Draft:
                {
                    if (effDt > 0f) _offerAnimElapsed = MathF.Min(10f, _offerAnimElapsed + effDt);
                    var hovered = HitTestMouse(displaySize);
                    _combatHovered = hovered;
                    if ((pressed & (Controls.Close | Controls.MouseLeft)) != 0 && (_offerAnimElapsed >= 0.35f || (pressed & Controls.Close) != 0))
                    {
                        PlaySfx(UiCue.Close);
                        ClearAnimPreview();
                    }
                    return;
                }
                case AnimPreviewKind.RolanRoll:
                {
                    if (effDt > 0f) _animPreviewRollAfter += (float)_animPreviewRollClock.Advance(effDt);
                    if ((pressed & Controls.Close) != 0)
                    {
                        PlaySfx(UiCue.Close);
                        ClearAnimPreview();
                        return;
                    }
                    if ((pressed & (Controls.Confirm | Controls.MouseLeft)) != 0)
                    {
                        if (_animPreviewRollClock.Running) _animPreviewRollClock.Skip();
                        else LaunchRollPreview(_animPreviewRollClock.Plan!.Grade, _animPreviewRollsLeft);
                    }
                    PlayRollPreviewCues();
                    if (_animPreviewRollsLeft > 0 && _animPreviewRollAfter >= 0.25f)
                        LaunchRollPreview(RolanCatalog.RollTier(_animPreviewRng, minBTier: false), _animPreviewRollsLeft - 1);
                    return;
                }
                case AnimPreviewKind.SierokarteCutIn:
                case AnimPreviewKind.HistoriathCutIn:
                case AnimPreviewKind.BossCutIn:
                {
                    if (effDt > 0f)
                        _animPreviewCutInElapsed += effDt;
                    if ((pressed & Controls.Close) != 0 || _animPreviewCutInElapsed >= SierokarteCutInTiming.TotalSeconds + 0.35f)
                        ClearAnimPreview();
                    return;
                }
            }
        }

        // 2. Dock button hit-testing when browsing the F7 Animation Studio panel.
        if ((pressed & Controls.Close) != 0)
        {
            _animDebugOpen = false;
            ClearAnimPreview();
            PlaySfx(UiCue.Close);
            return;
        }

        string? hoveredBtn = null;
        AnimHitButton? hit = null;
        for (int i = 0; i < _animDebugButtons.Count; i++)
        {
            if (Inside(_animDebugButtons[i].Rect, mouse))
            {
                hoveredBtn = _animDebugButtons[i].Id;
                hit = _animDebugButtons[i];
                break;
            }
        }
        if (hoveredBtn is not null && hoveredBtn != _animDebugHoveredBtn)
            PlayHoverSfx();
        _animDebugHoveredBtn = hoveredBtn;
        if ((pressed & Controls.MouseLeft) != 0 && hit is { } clicked)
            clicked.OnClick();
    }

    private void DrawAnimDebugOverlay(ImDrawListPtr dl, Vector2 size, float s)
    {
        _animDebugButtons.Clear();
        _animTransportButtons.Clear();
        _animTransportRect = default;

        // If a preview animation is running, render it full-screen + floating mini playback bar + single pointer on top.
        if (_animPreviewKind != AnimPreviewKind.None)
        {
            switch (_animPreviewKind)
            {
                case AnimPreviewKind.WagerModal when _animPreviewWagerModal is { } wm:
                    DrawWagerModal(dl, size, s, wm, drawPointer: false);
                    break;
                case AnimPreviewKind.WagerCeremony when _animPreviewWagerCeremony is { } wc:
                    DrawWagerCeremony(dl, size, s, wc, drawPointer: false);
                    break;
                case AnimPreviewKind.Victory when _animPreviewVictory is { } vs:
                    DrawVictorySummary(dl, size, s, vs, drawPointer: false);
                    break;
                case AnimPreviewKind.Treasure when _animPreviewTreasure is { } tc:
                    DrawTreasureCeremony(dl, size, s, tc, drawPointer: false);
                    break;
                case AnimPreviewKind.Draft when _animPreviewDraft is { } dh:
                    DrawDraft(dl, size, s, dh, drawPointer: false);
                    break;
                case AnimPreviewKind.RolanRoll when _animPreviewRoll is { } roll:
                    DrawRollPreview(dl, size, s, roll);
                    break;
                case AnimPreviewKind.SierokarteCutIn:
                    DrawSierokarteCutInFrame(dl, size, s, _animPreviewCutInElapsed, 30f);
                    break;
                case AnimPreviewKind.HistoriathCutIn:
                    DrawHistoriathCutInFrame(dl, size, s, _animPreviewCutInElapsed, 30f);
                    break;
                case AnimPreviewKind.BossCutIn when _bossCutIn is { } boss:
                    DrawBossCutInFrame(dl, size, s, _animPreviewCutInElapsed, boss);
                    break;
            }
            DrawAnimTransportBar(dl, s);
            var pm = ReadMouseInDisplaySpace(size);
            if (!SystemCursorVisible() && pm.X >= 0 && pm.Y >= 0 && pm.X <= size.X && pm.Y <= size.Y)
                Pointer(dl, pm, s);
            return;
        }

        // Right-side sleek Animation Studio Debug Dock.
        float panelW = Math.Min(450f * s, size.X * 0.40f);
        float margin = 18f * s;
        float panelH = Math.Min(800f * s, size.Y - 60f * s);
        var min = new Vector2(size.X - panelW - margin, (size.Y - panelH) * 0.5f);
        var max = min + new Vector2(panelW, panelH);

        DockPanel(dl, min, max, s);

        float pad = 18f * s;
        float ix0 = min.X + pad;
        float ix1 = max.X - pad;
        float iw = ix1 - ix0;
        float y = min.Y + 12f * s;
        float gap = 6f * s;

        TextBold(dl, _title, Font.Head26 * s, new Vector2(ix0, y - 3f * s), HudText, "Animation Studio", 0.7f * s);
        DrawAnimBtn(dl, _animDebugButtons, "ad:close", new Vector2(ix1 - 84f * s, y), new Vector2(ix1, y + 26f * s), s, "Close (F7)", DockTone.Plain, false, () =>
        {
            _animDebugOpen = false;
            ClearAnimPreview();
            PlaySfx(UiCue.Close);
        });
        y += 38f * s;

        // Playback speed row.
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(ix0, y + 4f * s), HudSoft, "SPEED", 1f * s);
        float spX = ix0 + 56f * s;
        float spW = (ix1 - spX - gap * 2f) / 3f;
        float spH = 24f * s;
        float[] speeds = [0.25f, 0.5f, 1.0f];
        string[] speedLabels = ["0.25×", "0.5×", "1×"];
        for (int i = 0; i < speeds.Length; i++)
        {
            float spVal = speeds[i];
            var bMin = new Vector2(spX + i * (spW + gap), y);
            DrawAnimBtn(dl, _animDebugButtons, $"ad:spd:{i}", bMin, bMin + new Vector2(spW, spH), s, speedLabels[i],
                DockTone.Plain, MathF.Abs(_animPreviewSpeed - spVal) < 0.01f, () => { _animPreviewSpeed = spVal; PlaySfx(SfxTab); });
        }
        y += spH + 12f * s;

        // Rolan's roll: pick how strong the reveal is, then judge it here or on real rolls.
        y = DockSection(dl, ix0, ix1, y, s, "Rolan's roll", "Strength also applies to real rolls");
        float rollW = (iw - gap * 2f) / 3f;
        foreach (var level in Enum.GetValues<RevealIntensity>())
        {
            var bMin = new Vector2(ix0 + (int)level * (rollW + gap), y);
            DrawAnimBtn(dl, _animDebugButtons, $"ad:rint:{level}", bMin, bMin + new Vector2(rollW, 26f * s), s, level.ToString(),
                DockTone.Plain, RollRevealPlan.Selected == level, () => { RollRevealPlan.Selected = level; PlaySfx(SfxTab); });
        }
        y += 26f * s + gap;
        float tierW = (iw - gap * 5f) / 6f;
        foreach (var tier in Enum.GetValues<RolanTier>())
        {
            var bMin = new Vector2(ix0 + (int)tier * (tierW + gap), y);
            DrawAnimBtn(dl, _animDebugButtons, $"ad:rt:{tier}", bMin, bMin + new Vector2(tierW, 30f * s), s, RolanCatalog.TierLabel(tier),
                DockTone.Action, false, () => LaunchRollPreview(tier));
        }
        y += 30f * s + gap;
        DrawAnimBtn(dl, _animDebugButtons, "ad:rkind", new Vector2(ix0, y), new Vector2(ix0 + (iw - gap) * 0.5f, y + 26f * s), s,
            _animPreviewRollSubstats ? "Showing: 3 substats" : "Showing: spell augment", DockTone.Plain, false,
            () => { _animPreviewRollSubstats = !_animPreviewRollSubstats; PlaySfx(SfxTab); });
        DrawAnimBtn(dl, _animDebugButtons, "ad:r20", new Vector2(ix0 + (iw + gap) * 0.5f, y), new Vector2(ix1, y + 26f * s), s,
            "20 rolls at real odds", DockTone.Action, false,
            () => LaunchRollPreview(RolanCatalog.RollTier(_animPreviewRng, minBTier: false), 19));
        y += 26f * s + 14f * s;

        // Section 1: Altar of Fortune Wager (Modal + Fate Wheel Reveal)
        y = DockSection(dl, ix0, ix1, y, s, "Wager altar");

        string[] wagerModes = ["Real odds", "Win", "Push", "Lose"];
        float wmW = (iw - gap * 3f) / 4f;
        float wmH = 24f * s;
        for (int i = 0; i < wagerModes.Length; i++)
        {
            int idx = i;
            var bMin = new Vector2(ix0 + i * (wmW + gap), y);
            DrawAnimBtn(dl, _animDebugButtons, $"ad:wmode:{i}", bMin, bMin + new Vector2(wmW, wmH), s, wagerModes[i],
                DockTone.Plain, _animPreviewWagerMode == idx,
                () => { _animPreviewWagerMode = idx; PlaySfx(SfxTab); });
        }
        y += wmH + gap;

        float halfW = (iw - gap) * 0.5f;
        float btnH = 32f * s;
        DrawAnimBtn(dl, _animDebugButtons, "ad:wmodal", new Vector2(ix0, y), new Vector2(ix0 + halfW, y + btnH), s, "Altar", DockTone.Action, false,
            () => LaunchWagerModalPreview(lowGold: false));
        DrawAnimBtn(dl, _animDebugButtons, "ad:wlow", new Vector2(ix0 + halfW + gap, y), new Vector2(ix1, y + btnH), s, "Altar, too little gold", DockTone.Action, false,
            () => LaunchWagerModalPreview(lowGold: true));
        y += btnH + gap;

        float thirdW = (iw - gap * 2f) / 3f;
        DrawAnimBtn(dl, _animDebugButtons, "ad:wwin", new Vector2(ix0, y), new Vector2(ix0 + thirdW, y + btnH), s, "Wheel: Win", DockTone.Action, false,
            () => LaunchWagerCeremonyPreview(WagerResultKind.Win));
        DrawAnimBtn(dl, _animDebugButtons, "ad:wpush", new Vector2(ix0 + thirdW + gap, y), new Vector2(ix0 + thirdW * 2f + gap, y + btnH), s, "Wheel: Push", DockTone.Action, false,
            () => LaunchWagerCeremonyPreview(WagerResultKind.Push));
        DrawAnimBtn(dl, _animDebugButtons, "ad:wbust", new Vector2(ix0 + (thirdW + gap) * 2f, y), new Vector2(ix1, y + btnH), s, "Wheel: Lose", DockTone.Action, false,
            () => LaunchWagerCeremonyPreview(WagerResultKind.Bust));
        y += btnH + 14f * s;

        // Section 2: Victory / End Screen (All 6 Grades + Toggles)
        y = DockSection(dl, ix0, ix1, y, s, "Victory screen");

        DrawAnimBtn(dl, _animDebugButtons, "ad:vbest", new Vector2(ix0, y), new Vector2(ix0 + halfW, y + 25f * s), s,
            _animPreviewVictoryNewBest ? "New best gold: On" : "New best gold: Off",
            DockTone.Plain, _animPreviewVictoryNewBest,
            () => { _animPreviewVictoryNewBest = !_animPreviewVictoryNewBest; PlaySfx(SfxTab); });
        DrawAnimBtn(dl, _animDebugButtons, "ad:vwager", new Vector2(ix0 + halfW + gap, y), new Vector2(ix1, y + 25f * s), s,
            _animPreviewVictoryHasWager ? "Wager row: On" : "Wager row: Off",
            DockTone.Plain, _animPreviewVictoryHasWager,
            () => { _animPreviewVictoryHasWager = !_animPreviewVictoryHasWager; PlaySfx(SfxTab); });
        y += 25f * s + gap;

        (string Code, string Label)[] grades =
        [
            ("SSS", "Rank S++"),
            ("SS", "Rank S+"),
            ("S", "Rank S"),
            ("A", "Rank A"),
            ("B", "Rank B"),
            ("C", "Rank C"),
        ];
        for (int i = 0; i < grades.Length; i++)
        {
            var g = grades[i];
            int row = i / 3, col = i % 3;
            var bMin = new Vector2(ix0 + col * (thirdW + gap), y + row * (30f * s + gap));
            DrawAnimBtn(dl, _animDebugButtons, $"ad:v:{g.Code}", bMin, bMin + new Vector2(thirdW, 30f * s), s, g.Label, DockTone.Action, false,
                () => LaunchVictoryPreview(g.Code));
        }
        y += 2 * (30f * s + gap) + 10f * s;

        // Section 3: Treasure Chests & Fakeouts
        y = DockSection(dl, ix0, ix1, y, s, "Treasure chests");

        DrawAnimBtn(dl, _animDebugButtons, "ad:t1", new Vector2(ix0, y), new Vector2(ix0 + thirdW, y + 30f * s), s, "Chest 1×", DockTone.Action, false,
            () => LaunchTreasurePreview(1));
        DrawAnimBtn(dl, _animDebugButtons, "ad:t3", new Vector2(ix0 + thirdW + gap, y), new Vector2(ix0 + thirdW * 2f + gap, y + 30f * s), s, "Chest 3×", DockTone.Action, false,
            () => LaunchTreasurePreview(3));
        DrawAnimBtn(dl, _animDebugButtons, "ad:t5", new Vector2(ix0 + (thirdW + gap) * 2f, y), new Vector2(ix1, y + 30f * s), s, "Chest 5×", DockTone.Action, false,
            () => LaunchTreasurePreview(5));
        y += 30f * s + gap;

        DrawAnimBtn(dl, _animDebugButtons, "ad:tf13", new Vector2(ix0, y), new Vector2(ix0 + halfW, y + 30f * s), s, "Upgrade 1× to 3×", DockTone.Action, false,
            () => LaunchTreasurePreview(3, visualShellTier: 1));
        DrawAnimBtn(dl, _animDebugButtons, "ad:tf35", new Vector2(ix0 + halfW + gap, y), new Vector2(ix1, y + 30f * s), s, "Upgrade 3× to 5×", DockTone.Action, false,
            () => LaunchTreasurePreview(5, visualShellTier: 3));
        y += 30f * s + 14f * s;

        // Section 4: Draft & Merchant Cut-Ins
        y = DockSection(dl, ix0, ix1, y, s, "Draft and arrivals");

        DrawAnimBtn(dl, _animDebugButtons, "ad:draft", new Vector2(ix0, y), new Vector2(ix0 + halfW, y + 30f * s), s, "Evolution draft", DockTone.Action, false,
            LaunchDraftPreview);
        DrawAnimBtn(dl, _animDebugButtons, "ad:boss", new Vector2(ix0 + halfW + gap, y), new Vector2(ix1, y + 30f * s), s, "Next boss arrives", DockTone.Action, false,
            LaunchBossCutInPreview);
        y += 30f * s + gap;
        DrawAnimBtn(dl, _animDebugButtons, "ad:siero", new Vector2(ix0, y), new Vector2(ix0 + halfW, y + 30f * s), s, "Sierokarte arrives", DockTone.Action, false,
            () => LaunchCutInPreview(historiath: false));
        DrawAnimBtn(dl, _animDebugButtons, "ad:hist", new Vector2(ix0 + halfW + gap, y), new Vector2(ix1, y + 30f * s), s, "Historiath arrives", DockTone.Action, false,
            () => LaunchCutInPreview(historiath: true));

        // Footer safety note
        float foot = max.Y - 32f * s;
        dl.AddLine(new Vector2(ix0, foot), new Vector2(ix1, foot), Fade(HudSoft, 0.45f), s);
        Text(dl, _small, Font.Caption * s, new Vector2(ix0, foot + 6f * s), Green, "Preview only, nothing is spent or saved");
        AlignRight(dl, _small, Font.Caption * s, new Vector2(ix1, foot + 6f * s), HudSoft, "F7 or Esc Close");

        var mouse = ReadMouseInDisplaySpace(size);
        if (!SystemCursorVisible() && mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            Pointer(dl, mouse, s);
    }

    private void DrawAnimTransportBar(ImDrawListPtr dl, float s)
    {
        float clock = _animPreviewKind switch
        {
            AnimPreviewKind.WagerModal => _wagerAnimElapsed,
            AnimPreviewKind.WagerCeremony => _wagerCeremonyAnimElapsed,
            AnimPreviewKind.Victory => _victoryAnimElapsed,
            AnimPreviewKind.Treasure => _treasureAnimElapsed,
            AnimPreviewKind.Draft => _offerAnimElapsed,
            AnimPreviewKind.RolanRoll => _animPreviewRollClock.Elapsed + _animPreviewRollAfter,
            _ => _animPreviewCutInElapsed,
        };
        var min = new Vector2(18f * s, 16f * s);
        float barW = 472f * s;
        float barH = 62f * s;
        var max = min + new Vector2(barW, barH);
        _animTransportRect = new Vector4(min.X, min.Y, max.X, max.Y);

        DockPanel(dl, min, max, s);
        TextSpaced(dl, _small, Font.Caption * s, new Vector2(min.X + 10f * s, min.Y + 6f * s), GoldBright,
            FitText(_small, Font.Caption * s, $"PREVIEW · {_animPreviewTitle.ToUpperInvariant()}", barW - 96f * s), 1.2f * s);
        AlignRight(dl, _small, Font.Caption * s, new Vector2(max.X - 10f * s, min.Y + 5f * s), CyanBright, $"{clock:0.00}s");

        float bx = min.X + 10f * s;
        float by = min.Y + 27f * s;
        float bh = 26f * s;
        float g = 5f * s;

        (string Id, string Lbl, float W, DockTone Tone, bool Act, Action Click)[] controls =
        [
            ("tr:025", "0.25×", 48f * s, DockTone.Plain, MathF.Abs(_animPreviewSpeed - 0.25f) < 0.01f, () => { _animPreviewSpeed = 0.25f; PlaySfx(SfxTab); }),
            ("tr:050", "0.5×", 46f * s, DockTone.Plain, MathF.Abs(_animPreviewSpeed - 0.5f) < 0.01f, () => { _animPreviewSpeed = 0.5f; PlaySfx(SfxTab); }),
            ("tr:100", "1.0×", 46f * s, DockTone.Plain, MathF.Abs(_animPreviewSpeed - 1.0f) < 0.01f, () => { _animPreviewSpeed = 1.0f; PlaySfx(SfxTab); }),
            ("tr:pause", _animPreviewPaused ? "Play" : "Pause", 64f * s, DockTone.Action, _animPreviewPaused, () => { _animPreviewPaused = !_animPreviewPaused; PlaySfx(SfxHover); }),
            ("tr:rep", "Replay", 68f * s, DockTone.Action, false, ReplayCurrentAnimPreview),
            ("tr:back", "Back (F7)", 148f * s, DockTone.Danger, false, () => { PlaySfx(UiCue.Close); ClearAnimPreview(); }),
        ];

        foreach (var c in controls)
        {
            var bMin = new Vector2(bx, by);
            DrawAnimBtn(dl, _animTransportButtons, c.Id, bMin, bMin + new Vector2(c.W, bh), s, c.Lbl, c.Tone, c.Act, c.Click);
            bx += c.W + g;
        }
    }

    private void DrawAnimBtn(ImDrawListPtr dl, List<AnimHitButton> list, string id, Vector2 min, Vector2 max, float s, string label,
        DockTone tone, bool active, Action onClick)
    {
        list.Add(new AnimHitButton(id, new Vector4(min.X, min.Y, max.X, max.Y), onClick));
        DockButton(dl, min, max, s, label, tone, active, _animDebugHoveredBtn == id);
    }
}
