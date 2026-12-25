using System.Numerics;
using System.Runtime.InteropServices;

namespace ChaosSurvivors.Ui;

internal sealed partial class SurvivorOverlay
{
    [Flags]
    private enum Controls
    {
        None = 0,
        Left = 1 << 0,
        Right = 1 << 1,
        Up = 1 << 2,
        Down = 1 << 3,
        Confirm = 1 << 4,
        Reroll = 1 << 5,
        Key1 = 1 << 6,
        Key2 = 1 << 7,
        Key3 = 1 << 8,
        Key4 = 1 << 9,
        Key5 = 1 << 10,
        Key6 = 1 << 11,
        Meta = 1 << 12,
        Close = 1 << 13,
        MouseLeft = 1 << 14,
        TabPrev = 1 << 15,
        TabNext = 1 << 16,
        WagerAccept = 1 << 17,
        LockSlot = 1 << 18,
        Details = 1 << 19,
        MouseRight = 1 << 20
    }

    private static bool _hasXInput = true;
    private bool _inputFaultLogged;
    private Vector2 _lastMouse = new(-1, -1);
    private int _combatHovered = -1;
    private bool _shopBuyHovered;
    private OpeningConfirmGuard _openingConfirmGuard;
    private int _wheelAccum;

    private int ReadWheelSteps()
    {
        _wheelAccum += InputBlock.ConsumeMouseWheelDelta();
        const int WheelDetent = 120;
        int steps = _wheelAccum / WheelDetent;
        if (steps != 0) _wheelAccum -= steps * WheelDetent;
        return steps; // > 0 = wheel up (decrease scroll), < 0 = wheel down (increase scroll)
    }

    private void PollInput(HudState? hud, bool town, bool modalActive, bool canOpenModal, Vector2 displaySize, float dt)
    {
        try
        {
            PollInputCore(hud, town, modalActive, canOpenModal, displaySize, dt);
        }
        catch (Exception error)
        {
            _pendingCommand = null;
            if (!_inputFaultLogged)
            {
                _inputFaultLogged = true;
                Log.Warn($"Survivor overlay input polling faulted. {error.GetType().Name} {error.Message}");
            }
        }
    }

    private void PollInputCore(HudState? hud, bool town, bool modalActive, bool canOpenModal, Vector2 displaySize, float dt)
    {
        if (_shopExitHeld != Controls.None)
        {
            _pendingCommand = null;
            return;
        }
        // Do NOT intercept or consume upgrade keys while Native Conflux UI is active.
        if (hud is not null && !town && hud.UsingNativeConfluxUi && hud.ActiveRolanShop is null)
        {
            _pendingCommand = null;
            _offerId = hud.Cards.Length > 0 ? hud.OfferId : -1;
            _offerAnimElapsed = 0f;
            _lastControls = Controls.None;
            return;
        }

        var runeShop = modalActive && !town ? hud?.ActiveRuneShop : null;
        var hasRuneShop = runeShop is not null;
        var masteryShop = modalActive && !town && !hasRuneShop ? hud?.ActiveMasteryShop : null;
        var hasMasteryShop = masteryShop is not null;
        var rolanShop = modalActive && !town && !hasRuneShop && !hasMasteryShop ? hud?.ActiveRolanShop : null;
        var hasNpcShop = hasRuneShop || hasMasteryShop || rolanShop is not null;
        var wager = modalActive && !town && !hasNpcShop ? hud?.ActiveWager : null;
        var hasWagerModal = wager is not null;
        var wagerCeremony = modalActive && !town && !hasNpcShop && !hasWagerModal ? hud?.ActiveWagerCeremony : null;
        var hasWagerCeremony = wagerCeremony is not null;
        var treasure = modalActive && !town && !hasNpcShop && !hasWagerModal && !hasWagerCeremony ? hud?.ActiveTreasure : null;
        var hasTreasure = treasure is not null;
        var hasCards = modalActive && !hasNpcShop && !hasTreasure && !hasWagerModal && !hasWagerCeremony && hud is { Cards.Length: > 0 };
        var allowRightClickClose = town && hasCards && hud!.MetaOpenedFromNativeMenu;
        var hasVictorySummary = modalActive && !town && !hasNpcShop && !hasTreasure && !hasCards && !hasWagerModal && !hasWagerCeremony && hud?.VictorySummary is not null;
        var briefingOpen = !town && !hasNpcShop && !hasTreasure && !hasVictorySummary && !hasWagerModal && !hasWagerCeremony && hud is { BriefingOpen: true };
        // An owned live modal takes the shared reveal clocks back from F7. Invalidate
        // preview identities even when the live ceremony happens to use the same ID.
        bool modalTransitioned = modalActive && IsAnimPreviewActive;
        var diffSelect = modalActive && town ? hud?.ActiveDifficultySelect : null;
        if (diffSelect is null)
        {
            _diffPromptId = -1;
        }
        else if (diffSelect.PromptId != _diffPromptId)
        {
            _diffPromptId = diffSelect.PromptId;
            _diffSelected = Math.Clamp((int)diffSelect.SelectedDifficulty, 0, DifficultyCatalog.Count - 1);
            _diffHyper = diffSelect.HyperSelected;
            _diffHovered = -1;
            _diffConfirmHovered = false;
            _diffCancelHovered = false;
            _diffFullHovered = _diffHyperHovered = false;
            _lastMouse = ReadMouseInDisplaySpace(displaySize);
            _pendingCommand = null;
            modalTransitioned = true;
        }
        if (modalTransitioned)
        {
            ClearAnimPreview(); // leave the studio dock available after the live modal
            _offerId = _treasureId = _wagerAltarId = _wagerCeremonyId = -1;
            _victoryOpen = false;
            _pendingCommand = null;
        }
        var runeShopId = hasRuneShop ? runeShop!.ShopId : -1;
        if (runeShopId != _runeShopId)
        {
            _runeShopId = runeShopId;
            _runeSelected = 0;
            _runePartyTabHovered = -1;
            _runeBuyHovered = false;
            _runeLeaveHovered = false;
            _briefingHoveredKey = null;
            _briefingPartyTabHovered = -1;
            _pendingCommand = null;
            modalTransitioned = true;
        }
        var masteryShopId = hasMasteryShop ? masteryShop!.ShopId : -1;
        if (masteryShopId != _masteryShopId)
        {
            _masteryShopId = masteryShopId;
            _masterySelected = 0;
            _masteryPartyTabHovered = -1;
            _masteryBuyHovered = false;
            _masteryLeaveHovered = false;
            _briefingHoveredKey = null;
            _briefingPartyTabHovered = -1;
            _pendingCommand = null;
            modalTransitioned = true;
        }
        if (SyncRolanShop(rolanShop ?? _animPreviewRoll)) modalTransitioned = true;
        var treasureId = hasTreasure ? treasure!.CeremonyId : -1;
        if (treasureId != _treasureId)
        {
            _treasureId = treasureId;
            _treasureAnimElapsed = 0f;
            _treasureClaimHovered = false;
            _pendingCommand = null;
            modalTransitioned = true;
        }
        var wagerAltarId = hasWagerModal ? wager!.AltarId : -1;
        if (wagerAltarId != _wagerAltarId)
        {
            _wagerAltarId = wagerAltarId;
            _wagerAnimElapsed = 0f;
            _wagerAcceptHovered = false;
            _wagerDeclineHovered = false;
            _pendingCommand = null;
            modalTransitioned = true;
        }
        var wagerCeremonyId = hasWagerCeremony ? wagerCeremony!.CeremonyId : -1;
        if (wagerCeremonyId != _wagerCeremonyId)
        {
            _wagerCeremonyId = wagerCeremonyId;
            _wagerCeremonyAnimElapsed = 0f;
            _wagerLastTickSector = -1;
            _wagerPegKickAge = 99f;
            _wagerCeremonyClaimHovered = false;
            _pendingCommand = null;
            modalTransitioned = true;
        }
        if (hasVictorySummary != _victoryOpen && !IsAnimPreviewActive)
        {
            _victoryOpen = hasVictorySummary;
            _victoryAnimElapsed = 0f;
            _victoryClaimHovered = false;
            _pendingCommand = null;
            if (hasVictorySummary)
                modalTransitioned = true;
        }
        var offer = hasCards ? hud!.OfferId : -1;
        if (offer != _offerId)
        {
            // Keep the Folca Legacy Shop cursor on the same permanent upgrade across repeated purchases;
            // reset selection and card-reveal timer on every in-combat upgrade offer.
            bool preserveTownSelection = town && _offerId != -1 && offer != -1;
            _offerId = offer;
            _offerAnimElapsed = 0f;
            _combatHovered = -1;
            _draftRerollHovered = false;
            _shopBuyHovered = false;
            _shopTabHovered = -1;
            _hubNavHovered = -1;
            _hubQuickHovered = -1;
            _updateLinkHovered = _updateLinkPressed = false;
            _hubStageHovered = -1;
            _hubRuneCatHovered = -1;
            _hubMasteryStyleHovered = -1;
            _wheelAccum = 0;
            InputBlock.ConsumeMouseWheelDelta();
            _shopScrollDragging = false;
            _hubScrollDragging = false;
            if (!preserveTownSelection)
            {
                _hubTab = TownHubTab.Overview;
                _hubQuickFocus = 0;
                _selected = 0;
                _shopCategory = 0;
                _shopScroll = 0;
                _shopScrollFollow = true;
                _attackSelected = 0;
                _attackScroll = 0;
                _attackScrollFollow = true;
                _attackStage = 1;
                _passiveSelected = 0;
                _passiveScroll = 0;
                _passiveScrollFollow = true;
                _passiveStage = 1;
                _runeCodexCategory = 0;
                _runeCodexSelected = 0;
                _runeCodexScroll = 0;
                _runeCodexScrollFollow = true;
                _runeCodexStars = 1;
                ResetRolanCodex(0);
                _unlockCategory = _unlockSelected = _unlockScroll = 0;
                _unlockFollow = true;
                _musicSelected = _musicScroll = 0;
                _musicFollow = true;
                _musicBtnHovered = -1;
                _masteryCodexElement = 0;
                _masteryCodexHeroIndex = 0;
                _masteryCodexScroll = 0;
                _masteryCodexScrollFollow = true;
                _masteryCodexStyleIdx = 0;
                _masteryCodexRank = SkillMasteryCatalog.MaxRank;
            }
            _pendingCommand = null;
            modalTransitioned = true;
        }
        if (modalTransitioned)
        {
            if (town && hasCards)
            {
                if (!IsAnimPreviewActive)
                    _openingConfirmGuard.Arm(ReadOpeningConfirmMask());
            }
            else
            {
                _openingConfirmGuard.Clear();
            }
            _lastControls = ReadControls(town, briefingOpen, hasCards, hasTreasure, hasNpcShop, hasVictorySummary: hasVictorySummary, hasWagerModal: hasWagerModal, hasWagerCeremony: hasWagerCeremony, hasRolanShop: rolanShop is not null, allowRightClickClose: allowRightClickClose);
            return;
        }

        if (GetForegroundWindow() != _window)
        {
            _openingConfirmGuard.Clear();
            _combatHovered = -1;
            _draftRerollHovered = false;
            _shopBuyHovered = false;
            _shopTabHovered = -1;
            _hubNavHovered = -1;
            _hubQuickHovered = -1;
            _updateLinkHovered = _updateLinkPressed = false;
            _hubStageHovered = -1;
            _hubRuneCatHovered = -1;
            _hubMasteryStyleHovered = -1;
            _treasureClaimHovered = false;
            _victoryClaimHovered = false;
            _wagerAcceptHovered = false;
            _wagerDeclineHovered = false;
            _wagerCeremonyClaimHovered = false;
            _diffHovered = -1;
            _diffConfirmHovered = false;
            _diffCancelHovered = false;
            _diffFullHovered = _diffHyperHovered = false;
            _animDebugHoveredBtn = null;
            _runePartyTabHovered = -1;
            _runeBuyHovered = false;
            _runeLeaveHovered = false;
            _masteryPartyTabHovered = -1;
            _masteryBuyHovered = false;
            _masteryLeaveHovered = false;
            _briefingHoveredKey = null;
            _briefingPartyTabHovered = -1;
            _pendingCommand = null;
            _rolanHover = default;
            _rolanDragging = false;
            _lastF3Down = false;
            _lastF6Down = false;
            _lastF7Down = false;
            _lastF5Down = false;
            _vfxHoveredBtn = null;
            _trainingHoveredBtn = null;
            _trainingSaveAsk = null;
            _musicBtnHovered = -1;
            _vfxNotepadFocused = false;
            _vfxNotepadDragging = false;
            ReleaseTextInputProperty();
            _vfxRepeatVk = 0;
            _wheelAccum = 0;
            InputBlock.ConsumeMouseWheelDelta();
            _shopScrollDragging = false;
            _hubScrollDragging = false;
            Array.Clear(_vfxPrevKeys);
            _lastControls = ReadControls(town, briefingOpen, hasCards, hasTreasure, hasNpcShop, _vfxDebugOpen, hasVictorySummary, hasWagerModal, hasWagerCeremony, _animDebugOpen, rolanShop is not null, _trainingDockOpen, allowRightClickClose);
            return;
        }

        // Advance modal reveal clocks while focused (preserve local clocks while F7 Animation Studio previews own them).
        if (!IsAnimPreviewActive)
        {
            if (hasTreasure && dt > 0f)
                _treasureAnimElapsed = MathF.Min(30f, _treasureAnimElapsed + dt);
            else if (!hasTreasure)
                _treasureAnimElapsed = 0f;
            if (hasWagerModal && dt > 0f)
                _wagerAnimElapsed = MathF.Min(30f, _wagerAnimElapsed + dt);
            else if (!hasWagerModal)
            {
                _wagerAnimElapsed = 0f;
                _wagerAcceptHovered = false;
                _wagerDeclineHovered = false;
            }
            if (hasWagerCeremony && dt > 0f)
            {
                _wagerCeremonyAnimElapsed = MathF.Min(30f, _wagerCeremonyAnimElapsed + dt);
                _wagerPegKickAge = MathF.Min(99f, _wagerPegKickAge + dt);
            }
            else if (!hasWagerCeremony)
            {
                _wagerCeremonyAnimElapsed = 0f;
                _wagerPegKickAge = 99f;
                _wagerCeremonyClaimHovered = false;
            }
            if (hasVictorySummary && dt > 0f)
                _victoryAnimElapsed = MathF.Min(30f, _victoryAnimElapsed + dt);
            else if (!hasVictorySummary)
                _victoryClaimHovered = false;

            if (hasCards && !town && dt > 0f)
                _offerAnimElapsed = MathF.Min(10f, _offerAnimElapsed + dt);
            else if (!hasCards)
                _offerAnimElapsed = 0f;
        }

        // F3 toggles the live on-screen diagnostics overlay immediately without interrupting combat or upgrade keys.
        var f3Down = !town && hud is not null && Down(0x72);
        if (f3Down && !_lastF3Down)
            _diagnosticsOpen = !_diagnosticsOpen;
        _lastF3Down = f3Down;

        // F6 / F7 are toggled in Render() so they work in EVERY game state (Folca, Training, any mission, or Survivors).
        bool anyLiveModal = diffSelect is not null || hasNpcShop || hasWagerModal || hasWagerCeremony || hasTreasure || hasCards || briefingOpen || hasVictorySummary;
        bool animDebugActive = _animDebugOpen && !anyLiveModal;
        bool vfxActive = _vfxDebugOpen && !anyLiveModal && !animDebugActive;
        bool trainingDockActive = hud?.Sandbox is { Active: true } && _trainingDockOpen && !anyLiveModal && !vfxActive && !animDebugActive;
        if (!vfxActive)
            _vfxHoveredBtn = null;
        else
            PollVfxDebugInput(displaySize, dt);
        if (!animDebugActive)
            _animDebugHoveredBtn = null;
        if (!trainingDockActive)
            _trainingHoveredBtn = null;

        // Always sample physical held state (including MouseLeft during the reveal) so a held/spammed attack click
        // never produces a false edge press the instant the reveal completes.
        var held = ReadControls(town, briefingOpen, hasCards, hasTreasure, hasNpcShop, vfxActive || trainingDockActive, hasVictorySummary, hasWagerModal, hasWagerCeremony, animDebugActive, rolanShop is not null, trainingDockActive, allowRightClickClose);
        var pressed = held & ~_lastControls;
        _lastControls = held;
        var wheelSteps = ReadWheelSteps();

        if (animDebugActive)
        {
            PollAnimDebugInput(displaySize, pressed, dt);
            return;
        }

        if (diffSelect is not null)
        {
            PollDifficultySelectInput(diffSelect, pressed, held, ReadMouseInDisplaySpace(displaySize), displaySize);
            if (held != Controls.None || _pendingCommand is not { } diffCmd) return;
            _pendingCommand = null;
            post(diffCmd);
            return;
        }

        if (trainingDockActive)
            PollTrainingDockInput(ReadMouseInDisplaySpace(displaySize), pressed, wheelSteps);

        if (hasRuneShop)
        {
            PollRuneShopInput(runeShop!, pressed, displaySize);
            if (held != Controls.None || _pendingCommand is not { } runeCmd) return;
            _pendingCommand = null;
            post(runeCmd);
            return;
        }

        if (hasMasteryShop)
        {
            PollMasteryShopInput(masteryShop!, pressed, displaySize);
            if (held != Controls.None || _pendingCommand is not { } masteryCmd) return;
            _pendingCommand = null;
            post(masteryCmd);
            return;
        }

        if (rolanShop is not null)
        {
            PollRolanShopInput(rolanShop, pressed, held, wheelSteps, ReadMouseInDisplaySpace(displaySize));
            return;
        }

        if (hasWagerModal)
        {
            var wagerState = wager!;
            var wagerMouse = ReadMouseInDisplaySpace(displaySize);
            bool guardOpen = _wagerAnimElapsed >= WagerSystem.OpenGuardSeconds && wagerState.Stake >= WagerSystem.MinStake;
            bool prevAcc = _wagerAcceptHovered, prevDec = _wagerDeclineHovered;
            _wagerAcceptHovered = guardOpen && Inside(_wagerAcceptRect, wagerMouse);
            _wagerDeclineHovered = _wagerDeclineRect.Z > _wagerDeclineRect.X && Inside(_wagerDeclineRect, wagerMouse);
            if ((_wagerAcceptHovered && !prevAcc) || (_wagerDeclineHovered && !prevDec))
                PlayHoverSfx();
            if ((pressed & Controls.Close) != 0 || ((pressed & Controls.MouseLeft) != 0 && _wagerDeclineHovered))
                _pendingCommand = new(wagerState.AltarId, HudAction.DeclineWager, 0);
            else if (guardOpen && ((pressed & Controls.WagerAccept) != 0 || ((pressed & Controls.MouseLeft) != 0 && _wagerAcceptHovered)))
                _pendingCommand = new(wagerState.AltarId, HudAction.AcceptWager, 0);
            if (held != Controls.None || _pendingCommand is not { } wagerCmd) return;
            _pendingCommand = null;
            post(wagerCmd);
            return;
        }

        if (hasWagerCeremony)
        {
            var cer = wagerCeremony!;
            var mousePos = ReadMouseInDisplaySpace(displaySize);
            bool claimReady = WagerRevealTiming.IsClaimReady(_wagerCeremonyAnimElapsed);
            bool prevHov = _wagerCeremonyClaimHovered;
            _wagerCeremonyClaimHovered = claimReady && Inside(_wagerCeremonyClaimRect, mousePos);
            if (_wagerCeremonyClaimHovered && !prevHov)
                PlayHoverSfx();

            bool anyAdvance = (pressed & (Controls.Confirm | Controls.Close | Controls.Key1 | Controls.MouseLeft)) != 0;
            if (anyAdvance)
            {
                if (WagerRevealTiming.CanSkip(_wagerCeremonyAnimElapsed))
                    SkipWager();
                else if (claimReady)
                    _pendingCommand = new(cer.CeremonyId, HudAction.DismissWagerCeremony, 0);
            }
            if (held != Controls.None || _pendingCommand is not { } cerCmd) return;
            _pendingCommand = null;
            post(cerCmd);
            return;
        }

        if (hasTreasure)
        {
            var itemsCount = treasure!.Items.Length;
            var mousePos = ReadMouseInDisplaySpace(displaySize);
            var claimReady = TreasureRevealTiming.IsClaimReady(_treasureAnimElapsed, treasure.Tier, itemsCount);
            _treasureClaimHovered = claimReady &&
                mousePos.X >= _treasureClaimRect.X && mousePos.X <= _treasureClaimRect.Z &&
                mousePos.Y >= _treasureClaimRect.Y && mousePos.Y <= _treasureClaimRect.W;

            var anyAdvance = (pressed & (Controls.Confirm | Controls.Close | Controls.Key1 | Controls.MouseLeft)) != 0;
            if (anyAdvance)
            {
                if (TreasureRevealTiming.CanSkip(_treasureAnimElapsed, treasure.Tier, itemsCount))
                {
                    SkipTreasure(treasure);
                }
                else if (claimReady)
                {
                    _pendingCommand = new(treasure.CeremonyId, HudAction.DismissTreasure, 0);
                }
            }
            if (held != Controls.None || _pendingCommand is not { } treasureCmd) return;
            _pendingCommand = null;
            post(treasureCmd);
            return;
        }

        if (hasVictorySummary)
        {
            var mousePos = ReadMouseInDisplaySpace(displaySize);
            bool claimReady = VictoryRevealTiming.IsClaimReady(_victoryAnimElapsed);
            bool prevHov = _victoryClaimHovered;
            _victoryClaimHovered = claimReady && _victoryClaimRect.Z > _victoryClaimRect.X && Inside(_victoryClaimRect, mousePos);
            if (_victoryClaimHovered && !prevHov)
                PlayHoverSfx();

            bool keyAdvance = (pressed & (Controls.Confirm | Controls.Close | Controls.Key1)) != 0;
            bool clickAdvance = (pressed & Controls.MouseLeft) != 0 && (!claimReady || _victoryClaimHovered);
            if (keyAdvance || clickAdvance)
            {
                if (VictoryRevealTiming.CanSkip(_victoryAnimElapsed))
                    SkipVictory();
                else if (claimReady)
                    _pendingCommand = new HudCommand(0, HudAction.DismissVictorySummary, 0);
            }
            if (held != Controls.None || _pendingCommand is not { } victoryCmd) return;
            _pendingCommand = null;
            post(victoryCmd);
            return;
        }

        if (!(hasCards && town))
            _openingConfirmGuard.Clear();
        if (hasCards && town)
        {
            if (_openingConfirmGuard.IsActive)
            {
                int stillHeld = _openingConfirmGuard.Update(ReadOpeningConfirmMask());
                if ((stillHeld & (OpeningConfirmGuard.Enter | OpeningConfirmGuard.PadA)) != 0)
                    pressed &= ~Controls.Confirm;
                if ((stillHeld & OpeningConfirmGuard.MouseLeft) != 0)
                    pressed &= ~Controls.MouseLeft;
            }
            PollTownHubInput(hud!, offer, pressed, held, wheelSteps, displaySize);
        }
        else if (briefingOpen)
        {
            _combatHovered = -1;
            _draftRerollHovered = false;
            PollBriefingInput(hud!, pressed, displaySize);
        }
        else if (hasCards)
        {
            _briefingHoveredKey = null;
            _briefingPartyTabHovered = -1;
            var cards = hud!.Cards.Length;
            _selected = Math.Clamp(_selected, 0, cards - 1);
            var canReroll = hud.Rerolls > 0 && hud.RerollAvailable;

            // Lock out mouse hover and click selection during the in-combat card reveal animation.
            var mouseReady = UpgradeRevealTiming.IsMouseReady(town, _offerAnimElapsed, cards);
            if (mouseReady)
            {
                var mouseNow = ReadMouseInDisplaySpace(displaySize);
                var prevHovered = _combatHovered;
                var prevRerollHovered = _draftRerollHovered;
                var hovered = HitTestMouse(displaySize);
                _combatHovered = hovered >= 0 && hovered < cards ? hovered : -1;
                var overReroll = Inside(_draftRerollRect, mouseNow);
                _draftRerollHovered = canReroll && overReroll;

                if (_combatHovered >= 0 && _combatHovered != prevHovered)
                    PlayHoverSfx();
                else if (_draftRerollHovered && !prevRerollHovered)
                    PlayHoverSfx();

                if (hovered >= 0 && hovered < cards)
                {
                    if (Vector2.DistanceSquared(mouseNow, _lastMouse) > 1f)
                    {
                        _selected = hovered;
                        _lastMouse = mouseNow;
                    }
                    if ((pressed & Controls.MouseLeft) != 0)
                    {
                        _selected = hovered;
                        _pendingCommand = new(offer, HudAction.Select, hovered);
                    }
                }
                else if (overReroll && (pressed & Controls.MouseLeft) != 0)
                {
                    if (canReroll && _pendingCommand is null)
                    {
                        PlaySfx(SfxDecide);
                        _pendingCommand = new(offer, HudAction.Reroll, 0);
                    }
                    else if (!canReroll)
                    {
                        PlaySfx(SfxError);
                    }
                }
            }
            else
            {
                _combatHovered = -1;
                _draftRerollHovered = false;
            }

            var shortcut = ReadShortcutIndex(pressed);
            if (_pendingCommand is null && shortcut >= 0 && shortcut < cards)
            {
                _selected = shortcut;
                _pendingCommand = new(offer, HudAction.Select, shortcut);
            }
            else if (_pendingCommand is null && (pressed & Controls.Reroll) != 0)
            {
                if (canReroll)
                {
                    PlaySfx(SfxDecide);
                    _pendingCommand = new(offer, HudAction.Reroll, 0);
                }
                else
                {
                    PlaySfx(SfxError);
                }
            }
        }
        else
        {
            _combatHovered = -1;
            _draftRerollHovered = false;
            _briefingHoveredKey = null;
            _briefingPartyTabHovered = -1;
        }

        if (town && (pressed & Controls.Meta) != 0 && (modalActive || canOpenModal) &&
            !(_hubTab == TownHubTab.Exchange && _exchangeSearchFocused))
        {
            _vfxDebugOpen = false;
            _vfxAutoRepeat = false;
            _vfxNotepadFocused = false;
            _vfxNotepadDragging = false;
            _exchangeSearchFocused = false;
            ReleaseTextInputProperty();
            _pendingCommand = new(offer, modalActive ? HudAction.CloseMeta : HudAction.OpenMeta, 0);
        }
        bool rightClickClose = OpeningConfirmGuard.ShouldRightClickCloseTownHub(
            town,
            hasCards,
            hud?.MetaOpenedFromNativeMenu == true,
            (pressed & Controls.MouseRight) != 0,
            ReadMouseInDisplaySpace(displaySize),
            displaySize);
        if (town && modalActive && ((pressed & Controls.Close) != 0 || rightClickClose))
        {
            if (_hubTab == TownHubTab.Exchange && _exchangeSearchFocused)
                _exchangeSearchFocused = false;
            else
                _pendingCommand = new(offer, HudAction.CloseMeta, 0);
        }
        else if (vfxActive && (pressed & Controls.Close) != 0)
        {
            if (!HandleVfxEscape())
            {
                _vfxDebugOpen = false;
                _vfxLoopMode = 0;
                _vfxAutoRepeat = false;
                _vfxNotepadFocused = false;
                _vfxNotepadDragging = false;
                ReleaseTextInputProperty();
                PlaySfx(SfxHover);
            }
        }
        else if (trainingDockActive && (pressed & Controls.Close) != 0)
        {
            // Esc takes back an open question first, then hides the window.
            if (_trainingSaveAsk is not null) _trainingSaveAsk = null;
            else CloseTrainingDock();
            PlaySfx(UiCue.Close);
        }

        // In-quest F4 pause briefing toggle (including during Level Up draft so players can inspect their loadout/evolution pairs).
        if (!town && hud is not null && !hasNpcShop && !hasTreasure && !hasWagerModal && !hasWagerCeremony && !hasVictorySummary)
        {
            if ((pressed & Controls.Meta) != 0 && (briefingOpen || hasCards || canOpenModal))
            {
                _vfxDebugOpen = false;
                _vfxAutoRepeat = false;
                _vfxNotepadFocused = false;
                _vfxNotepadDragging = false;
                ReleaseTextInputProperty();
                _pendingCommand = new(hud.OfferId, HudAction.ToggleBriefing, 0);
            }
            else if (briefingOpen && (pressed & Controls.Close) != 0)
                _pendingCommand = new(hud.OfferId, HudAction.ToggleBriefing, 0);
        }

        // Dispatch only after release so the held confirm button cannot flow straight into combat.
        if (held != Controls.None || _pendingCommand is not { } command) return;
        _pendingCommand = null;
        if (!town && command.Action == HudAction.Select) NotePickedCard(command.Choice);
        post(command);
    }

    /// <summary>
    /// Quest difficulty selector input: W/S, Up/Down or D-pad moves the highlighted tier (locked tiers remain
    /// inspectable), R/Y or a click picks Full Run or Hyper, Enter/A or Confirm accepts an unlocked tier, Esc/B or Cancel backs out, and mouse hover/click
    /// drives the tier cards and both action buttons.
    /// </summary>
    private void PollDifficultySelectInput(DifficultySelectState state, Controls pressed, Controls held, Vector2 mouse, Vector2 displaySize)
    {
        _diffSelected = Math.Clamp(_diffSelected, 0, DifficultyCatalog.Count - 1);
        bool IsUnlocked(int index) => DifficultyCatalog.IsUnlocked((QuestDifficulty)index, state.HighestUnlocked, state.EnforceUnlocks);

        if ((pressed & Controls.Up) != 0)
        {
            _diffSelected = (_diffSelected + DifficultyCatalog.Count - 1) % DifficultyCatalog.Count;
            PlaySfx(SfxHover);
        }
        if ((pressed & Controls.Down) != 0)
        {
            _diffSelected = (_diffSelected + 1) % DifficultyCatalog.Count;
            PlaySfx(SfxHover);
        }

        void SetHyper(bool hyper)
        {
            if (_diffHyper == hyper) return;
            _diffHyper = hyper;
            PlaySfx(SfxTab);
        }
        if ((pressed & Controls.Reroll) != 0)
        {
            if (IsUnlocked(_diffSelected)) SetHyper(!_diffHyper);
            else PlaySfx(SfxError);
        }

        int selectedBeforeMouse = _diffSelected;
        bool moved = Vector2.DistanceSquared(mouse, _lastMouse) > 1f;
        bool clicked = (pressed & Controls.MouseLeft) != 0;

        int hovered = -1;
        for (int i = 0; i < DifficultyCatalog.Count; i++)
        {
            if (Inside(_diffCardRects[i], mouse)) { hovered = i; break; }
        }
        if (moved)
        {
            bool hoverChanged = hovered != _diffHovered;
            _diffHovered = hovered;
            bool confirmOver = Inside(_diffConfirmRect, mouse);
            bool cancelOver = Inside(_diffCancelRect, mouse);
            bool fullOver = Inside(_diffFullRect, mouse), hyperOver = Inside(_diffHyperRect, mouse);
            bool buttonEnter = (confirmOver && !_diffConfirmHovered) || (cancelOver && !_diffCancelHovered)
                || (fullOver && !_diffFullHovered) || (hyperOver && !_diffHyperHovered);
            _diffFullHovered = fullOver;
            _diffHyperHovered = hyperOver;
            _diffConfirmHovered = confirmOver;
            _diffCancelHovered = cancelOver;
            if (hovered >= 0 && hovered != _diffSelected)
            {
                _diffSelected = hovered;
                PlayHoverSfx();
            }
            else if (hoverChanged && hovered >= 0)
            {
                PlayHoverSfx();
            }
            if (buttonEnter) PlayHoverSfx();
            _lastMouse = mouse;
        }

        if (clicked && _pendingCommand is null)
        {
            int clickedCard = -1;
            for (int i = 0; i < DifficultyCatalog.Count; i++)
            {
                if (Inside(_diffCardRects[i], mouse)) { clickedCard = i; break; }
            }
            if (clickedCard >= 0)
            {
                if (clickedCard == _diffSelected && clickedCard == selectedBeforeMouse)
                {
                    if (IsUnlocked(clickedCard))
                    {
                        PlaySfx(SfxDecide);
                        _pendingCommand = new HudCommand(state.PromptId, HudAction.ConfirmDifficulty, clickedCard, Hyper: _diffHyper);
                    }
                    else
                    {
                        PlaySfx(SfxError);
                    }
                }
                else
                {
                    _diffSelected = clickedCard;
                    _diffHovered = clickedCard;
                    PlayHoverSfx();
                }
                return;
            }
            if (Inside(_diffFullRect, mouse) || Inside(_diffHyperRect, mouse))
            {
                SetHyper(Inside(_diffHyperRect, mouse));
                return;
            }
            if (Inside(_diffConfirmRect, mouse))
            {
                _diffConfirmHovered = true;
                if (IsUnlocked(_diffSelected))
                {
                    PlaySfx(SfxDecide);
                    _pendingCommand = new HudCommand(state.PromptId, HudAction.ConfirmDifficulty, _diffSelected, Hyper: _diffHyper);
                }
                else
                {
                    PlaySfx(SfxError);
                }
                return;
            }
            if (Inside(_diffCancelRect, mouse))
            {
                _diffCancelHovered = true;
                PlaySfx(UiCue.Cancel);
                _pendingCommand = new HudCommand(state.PromptId, HudAction.CancelDifficulty, 0);
                return;
            }
        }

        if ((pressed & Controls.Confirm) != 0 && _pendingCommand is null)
        {
            if (IsUnlocked(_diffSelected))
            {
                PlaySfx(SfxDecide);
                _pendingCommand = new HudCommand(state.PromptId, HudAction.ConfirmDifficulty, _diffSelected, Hyper: _diffHyper);
            }
            else
            {
                PlaySfx(SfxError);
            }
            return;
        }
        if ((pressed & Controls.Close) != 0 && _pendingCommand is null)
        {
            PlaySfx(UiCue.Cancel);
            _pendingCommand = new HudCommand(state.PromptId, HudAction.CancelDifficulty, 0);
        }
        _ = held;
        _ = displaySize;
    }

    /// <summary>
    /// Out-of-match Chaos++ Survivors Hub input: Q/E/Tab/LT/RT or click switch top-level Hub tabs, quick-jump buttons
    /// cross-link Overview/Attacks/Passives/Runes, and each tab provides full keyboard, gamepad, and mouse inspection.
    /// </summary>
    private void PollTownHubInput(HudState hud, int offer, Controls pressed, Controls held, int wheelSteps, Vector2 displaySize)
    {
        var mouse = ReadMouseInDisplaySpace(displaySize);
        bool moved = Vector2.DistanceSquared(mouse, _lastMouse) > 1f;
        bool clicked = (pressed & Controls.MouseLeft) != 0;
        bool mouseDown = (held & Controls.MouseLeft) != 0;

        // Top-level Hub tabs via Q/E/Tab/LT/RT (suppressed while typing into the Exchange search bar)
        if (!(_hubTab == TownHubTab.Exchange && _exchangeSearchFocused))
        {
            int tabIdx = (int)_hubTab;
            if ((pressed & Controls.TabPrev) != 0) tabIdx = (tabIdx + HubTabCount - 1) % HubTabCount;
            if ((pressed & Controls.TabNext) != 0) tabIdx = (tabIdx + 1) % HubTabCount;
            if (tabIdx != (int)_hubTab)
            {
                SwitchHubTab((TownHubTab)tabIdx);
                if (moved) _lastMouse = mouse;
                return;
            }
        }

        // Hover / click top Hub navigation ribbon
        int navHover = -1;
        for (int i = 0; i < _hubNavRects.Count; i++)
        {
            if (Inside(_hubNavRects[i].Rect, mouse)) { navHover = i; break; }
        }
        if (navHover >= 0 && navHover != _hubNavHovered && _hubNavRects[navHover].Tab != _hubTab)
            PlayHoverSfx();
        _hubNavHovered = navHover;
        if (clicked && navHover >= 0)
        {
            var target = _hubNavRects[navHover].Tab;
            if (target != _hubTab) SwitchHubTab(target);
            else PlaySfx(SfxHover);
            if (moved) _lastMouse = mouse;
            return;
        }

        // Hover / click cross-tab Quick Jump buttons (Overview cards, Evolution pairings, Inspect Passive / Evolution)
        int quickHover = -1;
        for (int i = 0; i < _hubQuickJumps.Count; i++)
        {
            if (Inside(_hubQuickJumps[i].Rect, mouse)) { quickHover = i; break; }
        }
        if (quickHover >= 0 && quickHover != _hubQuickHovered)
            PlayHoverSfx();
        _hubQuickHovered = quickHover;
        // Mouse motion transfers focus; a parked pointer must not undo a pad selection.
        if (_hubTab == TownHubTab.Overview && _hubQuickJumps.Count > 0)
        {
            bool hasLink = _updateLinkRect != default;
            bool linkHover = hasLink && Inside(_updateLinkRect, mouse);
            if (linkHover && !_updateLinkHovered) PlayHoverSfx();
            _updateLinkHovered = linkHover;
            _hubQuickFocus = Math.Clamp(_hubQuickFocus, hasLink ? UpdateLinkFocus : 0, _hubQuickJumps.Count - 1);
            if ((moved || clicked) && quickHover >= 0) _hubQuickFocus = quickHover;
            else if ((moved || clicked) && linkHover) _hubQuickFocus = UpdateLinkFocus;
            int next = NextOverviewFocus(pressed);
            if (next != _hubQuickFocus) PlayHoverSfx();
            _hubQuickFocus = next;

            // The browser takes the keyboard from the game, so it opens once the button is let go.
            if (_updateLinkPressed && held == Controls.None)
            {
                _updateLinkPressed = false;
                if (hasLink && hud.AvailableUpdatePage is { } page) OpenPage?.Invoke(page);
            }
            else if (hasLink && (clicked && linkHover || _hubQuickFocus == UpdateLinkFocus && (pressed & Controls.Confirm) != 0))
            {
                _updateLinkPressed = true;
                PlaySfx(SfxDecide);
                if (moved) _lastMouse = mouse;
                return;
            }
        }

        int activate = clicked ? quickHover : -1;
        if (_hubTab == TownHubTab.Overview && (pressed & Controls.Confirm) != 0)
            activate = _hubQuickFocus;
        else if (_hubTab is TownHubTab.Attacks or TownHubTab.Passives && (pressed & Controls.Reroll) != 0)
            activate = 0; // Inspect the currently displayed catalyst or evolution, never purchase.
        if (activate >= 0 && activate < _hubQuickJumps.Count)
        {
            var jump = _hubQuickJumps[activate];
            SwitchHubTab(jump.TargetTab);
            if (jump.TargetTab == TownHubTab.Attacks)
            {
                if (jump.TargetIndex >= 0 && jump.TargetIndex < CodexCatalog.Attacks.Length)
                {
                    _attackSelected = jump.TargetIndex;
                    _attackScrollFollow = true;
                }
                if (jump.TargetStage >= 1)
                    _attackStage = Math.Clamp(jump.TargetStage, 1, CodexCatalog.AttackInspectStageCount);
            }
            else if (jump.TargetTab == TownHubTab.Passives)
            {
                if (jump.TargetIndex >= 0 && jump.TargetIndex < CodexCatalog.Passives.Length)
                {
                    _passiveSelected = jump.TargetIndex;
                    _passiveScrollFollow = true;
                    _passiveStage = jump.TargetStage >= 1
                        ? Math.Clamp(jump.TargetStage, 1, CodexCatalog.Passives[_passiveSelected].MaxRank)
                        : 1;
                }
            }
            if (moved) _lastMouse = mouse;
            return;
        }

        // Only the tabs with a formula behind their plain text draw this rectangle.
        bool detailsHover = Inside(_detailsRect, mouse);
        if (detailsHover && !_detailsHovered) PlayHoverSfx();
        _detailsHovered = detailsHover;
        if (_detailsRect != default && ((pressed & Controls.Details) != 0 || clicked && detailsHover))
        {
            ToggleDetails();
            if (moved) _lastMouse = mouse;
            return;
        }

        // Per-tab interaction
        switch (_hubTab)
        {
            case TownHubTab.Overview:
                _shopBuyHovered = false;
                _shopTabHovered = -1;
                _hubStageHovered = -1;
                _hubRuneCatHovered = -1;
                if (moved) _lastMouse = mouse;
                break;

            case TownHubTab.LegacyShop:
                _hubStageHovered = -1;
                _hubRuneCatHovered = -1;
                _hubScrollDragging = false;
                PollShopInput(hud, offer, pressed, mouseDown, wheelSteps, displaySize);
                break;

            case TownHubTab.Exchange:
                _shopBuyHovered = false;
                _shopTabHovered = -1;
                _hubStageHovered = -1;
                _hubRuneCatHovered = -1;
                _hubScrollDragging = false;
                PollHubExchangeInput(hud, offer, pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;

            case TownHubTab.Attacks:
                _shopBuyHovered = false;
                _shopTabHovered = -1;
                _shopScrollDragging = false;
                _hubRuneCatHovered = -1;
                PollCodexAttacksInput(pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;

            case TownHubTab.Passives:
                _shopBuyHovered = false;
                _shopTabHovered = -1;
                _shopScrollDragging = false;
                _hubRuneCatHovered = -1;
                PollCodexPassivesInput(pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;

            case TownHubTab.Runes:
                _shopBuyHovered = false;
                _shopTabHovered = -1;
                _shopScrollDragging = false;
                PollCodexRunesInput(pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;

            case TownHubTab.Unlocks:
                PollUnlockInput(hud.Unlocks, offer, pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;

            case TownHubTab.Music:
                PollMusicInput(hud, offer, pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;

            case TownHubTab.Rolan:
                PollRolanCodexInput(pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;

            case TownHubTab.Masteries:
                _shopBuyHovered = false;
                _shopTabHovered = -1;
                _shopScrollDragging = false;
                PollCodexMasteriesInput(pressed, mouse, moved, clicked, mouseDown, wheelSteps);
                break;
        }
    }

    private void PollUnlockInput(UnlockSummaryView? summary, int offer, Controls pressed, Vector2 mouse, bool moved, bool clicked, bool down, int wheel)
    {
        int categories = UnlockCatalog.Categories.Length;
        int hover = -1;
        foreach (var (rect, index) in _hubRuneCatRects)
            if (Inside(rect, mouse)) { hover = index; break; }
        if (hover >= 0 && hover != _unlockCategory && hover != _hubRuneCatHovered) PlayHoverSfx();
        _hubRuneCatHovered = hover;
        int shift = (pressed & Controls.Left) != 0 ? -1 : (pressed & (Controls.Right | Controls.Reroll)) != 0 ? 1 : 0;
        int category = clicked && hover >= 0 ? hover : (_unlockCategory + shift + categories) % categories;
        if (category != _unlockCategory)
        {
            _unlockCategory = category;
            _unlockSelected = _unlockScroll = 0;
            _unlockFollow = true;
            _hubScrollDragging = false;
            _unlockClaimHovered = -1;
            _unlockDetailClaimHovered = false;
            _lastMouse = mouse;
            PlaySfx(SfxTab);
            return;
        }
        var view = UnlockView(summary);
        int count = view.Length;
        if (count == 0)
        {
            _unlockClaimHovered = -1;
            _unlockDetailClaimHovered = false;
            return;
        }
        _unlockSelected = Math.Clamp(_unlockSelected, 0, count - 1);

        int claimHover = -1;
        foreach (var (rect, catalogIndex) in _unlockClaimRects)
            if (Inside(rect, mouse)) { claimHover = catalogIndex; break; }
        bool detailHover = _unlockDetailClaimRect != default && Inside(_unlockDetailClaimRect, mouse);
        if ((claimHover >= 0 && claimHover != _unlockClaimHovered) || (detailHover && !_unlockDetailClaimHovered))
            PlayHoverSfx();
        _unlockClaimHovered = claimHover;
        _unlockDetailClaimHovered = detailHover;
        if (clicked && _pendingCommand is null)
        {
            if (claimHover >= 0)
            {
                int row = Array.FindIndex(view, entry => entry.CatalogIndex == claimHover);
                if (row >= 0 && view[row].State == UnlockState.Claimable)
                {
                    _unlockSelected = row;
                    _unlockFollow = true;
                    _pendingCommand = new HudCommand(offer, HudAction.ClaimUnlock, claimHover);
                    if (moved) _lastMouse = mouse;
                    return;
                }
            }
            else if (detailHover && view[_unlockSelected].State == UnlockState.Claimable)
            {
                _pendingCommand = new HudCommand(offer, HudAction.ClaimUnlock, view[_unlockSelected].CatalogIndex);
                if (moved) _lastMouse = mouse;
                return;
            }
        }

        int delta = (pressed & Controls.Up) != 0 ? -1 : (pressed & Controls.Down) != 0 ? 1 : 0;
        if (delta != 0)
        {
            _unlockSelected = (_unlockSelected + delta + count) % count;
            _unlockFollow = true;
            PlayHoverSfx();
        }
        ApplyListScroll(count, _unlockVisible, wheel, mouse, clicked, down, _hubScrollTrackRect,
            ref _unlockScroll, ref _unlockFollow, ref _hubScrollDragging);
        if (!_unlockFollow && _unlockVisible > 0)
            _unlockSelected = Math.Clamp(_unlockSelected, _unlockScroll, Math.Min(count, _unlockScroll + _unlockVisible) - 1);
        int unusedStage = 0;
        HandleStageAndListMouse(mouse, moved, clicked, count, ref _unlockSelected, ref unusedStage, 0);

        if ((pressed & Controls.Confirm) != 0 && _pendingCommand is null &&
            view[_unlockSelected].State == UnlockState.Claimable)
            _pendingCommand = new HudCommand(offer, HudAction.ClaimUnlock, view[_unlockSelected].CatalogIndex);
    }

    private void PollMusicInput(HudState hud, int offer, Controls pressed, Vector2 mouse, bool moved, bool clicked, bool down, int wheel)
    {
        var tracks = StageMusicCatalog.All;
        int count = tracks.Length;
        if (count == 0) return;
        _musicSelected = Math.Clamp(_musicSelected, 0, count - 1);

        var music = hud.StageMusic;
        var selectedIds = music?.SelectedIds ?? [StageMusicCatalog.DefaultId];
        var selectedSet = new HashSet<string>(selectedIds, StringComparer.OrdinalIgnoreCase);
        bool curSelected = selectedSet.Contains(tracks[_musicSelected].Id);
        bool canToggle = !curSelected || selectedSet.Count > 1;
        bool canPreview = music?.AudioReady ?? false;
        bool canSelectAll = selectedSet.Count < count;
        bool canReset = !(selectedSet.Count == 1 && selectedSet.Contains(StageMusicCatalog.DefaultId));

        int rawHover = Inside(_musicToggleRect, mouse) ? 0
            : Inside(_musicPreviewRect, mouse) ? 1
            : Inside(_musicAllRect, mouse) ? 2
            : Inside(_musicDefaultRect, mouse) ? 3
            : -1;
        bool btnEnabled = rawHover switch
        {
            0 => canToggle,
            1 => canPreview,
            2 => canSelectAll,
            3 => canReset,
            _ => false
        };
        int btnHover = btnEnabled ? rawHover : -1;
        if (btnHover >= 0 && btnHover != _musicBtnHovered) PlayHoverSfx();
        _musicBtnHovered = btnHover;

        if (clicked && btnHover >= 0)
        {
            if (btnHover == 0) post(new(offer, HudAction.ToggleStageMusic, _musicSelected));
            else if (btnHover == 1) post(new(offer, HudAction.PreviewStageMusic, _musicSelected));
            else if (btnHover == 2) post(new(offer, HudAction.SelectAllStageMusic, 0));
            else if (btnHover == 3) post(new(offer, HudAction.ResetStageMusic, 0));
            _lastMouse = mouse;
            return;
        }

        int delta = (pressed & Controls.Up) != 0 ? -1 : (pressed & Controls.Down) != 0 ? 1 : 0;
        if (delta != 0)
        {
            _musicSelected = (_musicSelected + delta + count) % count;
            _musicFollow = true;
            PlayHoverSfx();
        }
        ApplyListScroll(count, _musicVisible, wheel, mouse, clicked, down, _hubScrollTrackRect,
            ref _musicScroll, ref _musicFollow, ref _hubScrollDragging);
        if (!_musicFollow && _musicVisible > 0)
            _musicSelected = Math.Clamp(_musicSelected, _musicScroll, Math.Min(count, _musicScroll + _musicVisible) - 1);

        int prev = _musicSelected;
        int clickedRow = -1;
        foreach (var (rect, row) in _hubListRects)
        {
            if (!Inside(rect, mouse)) continue;
            if (moved || clicked) _musicSelected = Math.Clamp(row, 0, count - 1);
            if (clicked) clickedRow = row;
            break;
        }
        if (_musicSelected != prev) PlayHoverSfx();
        if (clickedRow >= 0)
            post(new(offer, HudAction.ToggleStageMusic, _musicSelected));
        else if ((pressed & Controls.Confirm) != 0)
            post(new(offer, HudAction.ToggleStageMusic, _musicSelected));
        else if ((pressed & Controls.Reroll) != 0 && (hud.StageMusic?.AudioReady ?? false))
            post(new(offer, HudAction.PreviewStageMusic, _musicSelected));
        if (moved) _lastMouse = mouse;
    }

    // DrawHubOverviewTab registers the shop, a horizontal compendium and finally a
    // two-column recipe grid. Keep every destination reachable, including an odd final row.
    private int NextOverviewFocus(Controls pressed)
    {
        int idx = _hubQuickFocus;
        int end = _hubQuickJumps.Count - 1;
        int firstRecipe = _hubQuickJumps.FindIndex(jump => jump.TargetStage > 0);
        if (firstRecipe < 0) firstRecipe = end + 1;
        int lastBook = firstRecipe - 1;
        if (idx == UpdateLinkFocus) return (pressed & Controls.Down) != 0 ? 0 : idx;
        if (idx == 0)
        {
            if ((pressed & Controls.Up) != 0 && _updateLinkRect != default) return UpdateLinkFocus;
            if ((pressed & Controls.Down) != 0) return Math.Min(1, end);
            if ((pressed & Controls.Right) != 0) return Math.Min(firstRecipe, end);
        }
        else if (idx == 1 && firstRecipe > 2)
        {
            if ((pressed & Controls.Up) != 0) return 0;
            if ((pressed & Controls.Down) != 0) return 2;
            if ((pressed & Controls.Right) != 0) return Math.Min(firstRecipe, end);
        }
        else if (idx < firstRecipe)
        {
            if ((pressed & Controls.Up) != 0) return firstRecipe > 2 ? 1 : 0;
            if ((pressed & Controls.Left) != 0) return idx - 1;
            if ((pressed & Controls.Right) != 0)
                return idx == lastBook && firstRecipe <= end ? end - ((end - firstRecipe) % 2) : Math.Min(idx + 1, end);
        }
        else
        {
            int cell = idx - firstRecipe;
            if ((pressed & Controls.Up) != 0) return cell < 2 ? 0 : idx - 2;
            if ((pressed & Controls.Down) != 0 && idx < end) return Math.Min(idx + 2, end);
            if ((pressed & Controls.Left) != 0) return cell % 2 == 1 ? idx - 1 : cell < 2 ? 0 : lastBook;
            if ((pressed & Controls.Right) != 0 && cell % 2 == 0) return Math.Min(idx + 1, end);
        }
        return idx;
    }

    private void SwitchHubTab(TownHubTab next)
    {
        _hubTab = next;
        _hubQuickFocus = 0;
        _hubQuickHovered = -1;
        _updateLinkHovered = _updateLinkPressed = false;
        _hubStageHovered = -1;
        _hubRuneCatHovered = -1;
        _hubMasteryStyleHovered = -1;
        _shopBuyHovered = false;
        _shopTabHovered = -1;
        _shopScrollDragging = false;
        _unlockClaimHovered = -1;
        _unlockDetailClaimHovered = false;
        _hubScrollDragging = false;
        _exchangeSearchFocused = false;
        _exchangeScrollDragging = false;
        _exchangeCatHovered = -1;
        _exchangeStepHovered = -1;
        _exchangeRarityHovered = false;
        _exchangeBuyHovered = false;
        _musicBtnHovered = -1;
        _wheelAccum = 0;
        PlaySfx(SfxTab);
    }

    private void ApplyListScroll(int total, int visible, int wheelSteps, Vector2 mouse, bool clicked, bool mouseDown,
        Vector4 trackRect, ref int scroll, ref bool followSelection, ref bool dragging)
    {
        int maxScroll = Math.Max(0, total - Math.Max(1, visible));
        if (maxScroll <= 0)
        {
            dragging = false;
            return;
        }
        if (wheelSteps != 0)
        {
            int next = Math.Clamp(scroll - wheelSteps, 0, maxScroll);
            if (next != scroll)
            {
                scroll = next;
                followSelection = false;
                PlayHoverSfx();
            }
        }
        if (!mouseDown)
            dragging = false;
        else if (clicked && trackRect.W > trackRect.Y && Inside(trackRect, mouse))
            dragging = true;

        if (dragging && trackRect.W > trackRect.Y)
        {
            float t = Math.Clamp((mouse.Y - trackRect.Y) / Math.Max(1f, trackRect.W - trackRect.Y), 0f, 1f);
            int next = Math.Clamp((int)MathF.Round(t * maxScroll), 0, maxScroll);
            if (next != scroll)
            {
                scroll = next;
                followSelection = false;
                PlayHoverSfx();
            }
        }
    }

    private void PollCodexAttacksInput(Controls pressed, Vector2 mouse, bool moved, bool clicked, bool mouseDown, int wheelSteps)
    {
        int count = CodexCatalog.Attacks.Length;
        _attackSelected = Math.Clamp(_attackSelected, 0, count - 1);
        int selBefore = _attackSelected;
        if ((pressed & Controls.Up) != 0) _attackSelected = (_attackSelected + count - 1) % count;
        if ((pressed & Controls.Down) != 0) _attackSelected = (_attackSelected + 1) % count;
        int sc = ReadShortcutIndex(pressed);
        if (sc >= 0 && _attackScroll + sc < count) _attackSelected = _attackScroll + sc;
        if (_attackSelected != selBefore) { _attackScrollFollow = true; PlayHoverSfx(); }

        int stageBefore = _attackStage;
        if ((pressed & Controls.Left) != 0) _attackStage = _attackStage <= 1 ? CodexCatalog.AttackInspectStageCount : _attackStage - 1;
        if ((pressed & Controls.Right) != 0) _attackStage = _attackStage >= CodexCatalog.AttackInspectStageCount ? 1 : _attackStage + 1;
        if ((pressed & Controls.Confirm) != 0)
            _attackStage = _attackStage >= CodexCatalog.AttackInspectStageCount ? Progression.SpellMaxRank : CodexCatalog.AttackInspectStageCount;
        if (_attackStage != stageBefore) PlaySfx(SfxTab);

        ApplyListScroll(count, _attackVisible, wheelSteps, mouse, clicked, mouseDown, _hubScrollTrackRect,
            ref _attackScroll, ref _attackScrollFollow, ref _hubScrollDragging);
        HandleStageAndListMouse(mouse, moved, clicked, count, ref _attackSelected, ref _attackStage, CodexCatalog.AttackInspectStageCount);
    }

    private void PollCodexPassivesInput(Controls pressed, Vector2 mouse, bool moved, bool clicked, bool mouseDown, int wheelSteps)
    {
        int count = CodexCatalog.Passives.Length;
        _passiveSelected = Math.Clamp(_passiveSelected, 0, count - 1);
        int selBefore = _passiveSelected;
        if ((pressed & Controls.Up) != 0) _passiveSelected = (_passiveSelected + count - 1) % count;
        if ((pressed & Controls.Down) != 0) _passiveSelected = (_passiveSelected + 1) % count;
        int sc = ReadShortcutIndex(pressed);
        if (sc >= 0 && _passiveScroll + sc < count) _passiveSelected = _passiveScroll + sc;
        int maxRank = CodexCatalog.Passives[_passiveSelected].MaxRank;
        _passiveStage = Math.Clamp(_passiveStage, 1, maxRank);
        if (_passiveSelected != selBefore) { _passiveScrollFollow = true; PlayHoverSfx(); }

        int stageBefore = _passiveStage;
        if ((pressed & Controls.Left) != 0) _passiveStage = _passiveStage <= 1 ? maxRank : _passiveStage - 1;
        if ((pressed & Controls.Right) != 0) _passiveStage = _passiveStage >= maxRank ? 1 : _passiveStage + 1;
        if ((pressed & Controls.Confirm) != 0) _passiveStage = _passiveStage >= maxRank ? 1 : maxRank;
        if (_passiveStage != stageBefore) PlaySfx(SfxTab);

        ApplyListScroll(count, _passiveVisible, wheelSteps, mouse, clicked, mouseDown, _hubScrollTrackRect,
            ref _passiveScroll, ref _passiveScrollFollow, ref _hubScrollDragging);
        HandleStageAndListMouse(mouse, moved, clicked, count, ref _passiveSelected, ref _passiveStage, maxRank);
    }

    private void PollCodexRunesInput(Controls pressed, Vector2 mouse, bool moved, bool clicked, bool mouseDown, int wheelSteps)
    {
        int catHovered = -1;
        foreach (var (rect, cat) in _hubRuneCatRects)
        {
            if (Inside(rect, mouse)) { catHovered = cat; break; }
        }
        if (catHovered >= 0 && catHovered != _hubRuneCatHovered && catHovered != _runeCodexCategory)
            PlayHoverSfx();
        _hubRuneCatHovered = catHovered;
        bool cycle = (pressed & Controls.Reroll) != 0;
        if (cycle) catHovered = (_runeCodexCategory + 1) % CodexCatalog.RuneCategories.Length;
        if ((clicked || cycle) && catHovered >= 0)
        {
            if (catHovered != _runeCodexCategory)
            {
                _runeCodexCategory = catHovered;
                _runeCodexSelected = 0;
                _runeCodexScroll = 0;
                _runeCodexScrollFollow = true;
                PlaySfx(SfxTab);
            }
            else PlaySfx(SfxHover);
            if (moved) _lastMouse = mouse;
            return;
        }

        var view = FilteredRunes();
        int count = view.Length;
        if (count == 0) { if (moved) _lastMouse = mouse; return; }
        _runeCodexSelected = Math.Clamp(_runeCodexSelected, 0, count - 1);
        int selBefore = _runeCodexSelected;
        if ((pressed & Controls.Up) != 0) _runeCodexSelected = (_runeCodexSelected + count - 1) % count;
        if ((pressed & Controls.Down) != 0) _runeCodexSelected = (_runeCodexSelected + 1) % count;
        int sc = ReadShortcutIndex(pressed);
        if (sc >= 0 && _runeCodexScroll + sc < count) _runeCodexSelected = _runeCodexScroll + sc;
        if (_runeCodexSelected != selBefore) { _runeCodexScrollFollow = true; PlayHoverSfx(); }

        int starBefore = _runeCodexStars;
        if ((pressed & Controls.Left) != 0) _runeCodexStars = _runeCodexStars <= 1 ? RuneCatalog.MaxStars : _runeCodexStars - 1;
        if ((pressed & Controls.Right) != 0) _runeCodexStars = _runeCodexStars >= RuneCatalog.MaxStars ? 1 : _runeCodexStars + 1;
        if ((pressed & Controls.Confirm) != 0) _runeCodexStars = _runeCodexStars >= RuneCatalog.MaxStars ? 1 : RuneCatalog.MaxStars;
        if (_runeCodexStars != starBefore) PlaySfx(SfxTab);

        ApplyListScroll(count, _runeCodexVisible, wheelSteps, mouse, clicked, mouseDown, _hubScrollTrackRect,
            ref _runeCodexScroll, ref _runeCodexScrollFollow, ref _hubScrollDragging);
        HandleStageAndListMouse(mouse, moved, clicked, count, ref _runeCodexSelected, ref _runeCodexStars, RuneCatalog.MaxStars);
    }

    private void PollCodexMasteriesInput(Controls pressed, Vector2 mouse, bool moved, bool clicked, bool mouseDown, int wheelSteps)
    {
        int elHovered = -1;
        foreach (var (rect, elIdx) in _hubRuneCatRects)
        {
            if (Inside(rect, mouse)) { elHovered = elIdx; break; }
        }
        if (elHovered >= 0 && elHovered != _hubRuneCatHovered && elHovered != _masteryCodexElement)
            PlayHoverSfx();
        _hubRuneCatHovered = elHovered;
        bool cycle = (pressed & Controls.Reroll) != 0;
        if (cycle) elHovered = (_masteryCodexElement + 1) % CodexCatalog.HeroElements.Length;
        if ((clicked || cycle) && elHovered >= 0)
        {
            if (elHovered != _masteryCodexElement)
            {
                _masteryCodexElement = elHovered;
                _masteryCodexHeroIndex = 0;
                _masteryCodexScroll = 0;
                _masteryCodexScrollFollow = true;
                PlaySfx(SfxTab);
            }
            else PlaySfx(SfxHover);
            if (moved) _lastMouse = mouse;
            return;
        }

        int styleHovered = -1;
        foreach (var (rect, stIdx) in _hubMasteryStyleRects)
        {
            if (Inside(rect, mouse)) { styleHovered = stIdx; break; }
        }
        if (styleHovered >= 0 && styleHovered != _hubMasteryStyleHovered && styleHovered != _masteryCodexStyleIdx)
            PlayHoverSfx();
        _hubMasteryStyleHovered = styleHovered;
        if (clicked && styleHovered >= 0)
        {
            if (styleHovered != _masteryCodexStyleIdx)
            {
                _masteryCodexStyleIdx = styleHovered;
                PlaySfx(SfxTab);
            }
            else PlaySfx(SfxHover);
            if (moved) _lastMouse = mouse;
            return;
        }

        var view = FilteredHeroMasteries();
        int count = view.Length;
        if (count == 0) { if (moved) _lastMouse = mouse; return; }
        _masteryCodexHeroIndex = Math.Clamp(_masteryCodexHeroIndex, 0, count - 1);
        int selBefore = _masteryCodexHeroIndex;
        if ((pressed & Controls.Up) != 0) _masteryCodexHeroIndex = (_masteryCodexHeroIndex + count - 1) % count;
        if ((pressed & Controls.Down) != 0) _masteryCodexHeroIndex = (_masteryCodexHeroIndex + 1) % count;
        int sc = ReadShortcutIndex(pressed);
        if (sc >= 0 && _masteryCodexScroll + sc < count) _masteryCodexHeroIndex = _masteryCodexScroll + sc;
        if (_masteryCodexHeroIndex != selBefore) { _masteryCodexScrollFollow = true; PlayHoverSfx(); }

        int styleBefore = _masteryCodexStyleIdx;
        if ((pressed & Controls.Left) != 0) _masteryCodexStyleIdx = (_masteryCodexStyleIdx + SkillMasteryCatalog.MaxSlotsPerMember - 1) % SkillMasteryCatalog.MaxSlotsPerMember;
        if ((pressed & Controls.Right) != 0) _masteryCodexStyleIdx = (_masteryCodexStyleIdx + 1) % SkillMasteryCatalog.MaxSlotsPerMember;
        if (_masteryCodexStyleIdx != styleBefore) PlaySfx(SfxTab);

        int rankBefore = _masteryCodexRank;
        if ((pressed & Controls.Confirm) != 0) _masteryCodexRank = _masteryCodexRank >= SkillMasteryCatalog.MaxRank ? 1 : _masteryCodexRank + 1;
        if (_masteryCodexRank != rankBefore) PlaySfx(SfxTab);

        ApplyListScroll(count, _masteryCodexVisible, wheelSteps, mouse, clicked, mouseDown, _hubScrollTrackRect,
            ref _masteryCodexScroll, ref _masteryCodexScrollFollow, ref _hubScrollDragging);
        HandleStageAndListMouse(mouse, moved, clicked, count, ref _masteryCodexHeroIndex, ref _masteryCodexRank, SkillMasteryCatalog.MaxRank);
    }

    private void HandleStageAndListMouse(Vector2 mouse, bool moved, bool clicked, int count, ref int selected, ref int stage, int maxStage)
    {
        int stageHovered = -1;
        foreach (var (rect, st) in _hubStageRects)
        {
            if (Inside(rect, mouse)) { stageHovered = st; break; }
        }
        if (stageHovered >= 1 && stageHovered != _hubStageHovered && stageHovered != stage)
            PlayHoverSfx();
        _hubStageHovered = stageHovered;

        if (clicked && stageHovered >= 1 && stageHovered <= maxStage)
        {
            if (stageHovered != stage)
            {
                stage = stageHovered;
                PlaySfx(SfxTab);
            }
            else PlaySfx(SfxHover);
            if (moved) _lastMouse = mouse;
            return;
        }

        foreach (var (rect, row) in _hubListRects)
        {
            if (!Inside(rect, mouse) || row >= count) continue;
            if (moved || clicked)
            {
                if (selected != row)
                {
                    selected = row;
                    PlayHoverSfx();
                }
                else if (clicked)
                {
                    PlaySfx(SfxHover);
                }
            }
            break;
        }
        if (moved) _lastMouse = mouse;
    }

    /// <summary>
    /// Legacy Shop: Up/Down move the selection (mouse hover selects a row), Left/Right/LB/RB switch category, number
    /// keys jump to a row, and only Enter, pad A or a click on the purchase button buys. Purchases send the entry's
    /// catalog index, so the list can hold any number of entries.
    /// </summary>
    private void PollShopInput(HudState hud, int offer, Controls pressed, bool mouseDown, int wheelSteps, Vector2 displaySize)
    {
        var categories = ShopCategories(hud);
        if (categories.Length > 1)
        {
            int before = _shopCategory;
            if ((pressed & Controls.Left) != 0) _shopCategory = (_shopCategory + categories.Length - 1) % categories.Length;
            if ((pressed & Controls.Right) != 0) _shopCategory = (_shopCategory + 1) % categories.Length;
            if (before != _shopCategory)
            {
                _selected = 0;
                _shopScroll = 0;
                _shopScrollFollow = true;
                PlaySfx(SfxTab);
            }
        }
        var view = ShopView(hud);
        if (view.Length == 0) return;
        _selected = Math.Clamp(_selected, 0, view.Length - 1);
        int selectedBefore = _selected;
        if ((pressed & Controls.Up) != 0) _selected = (_selected + view.Length - 1) % view.Length;
        if ((pressed & Controls.Down) != 0) _selected = (_selected + 1) % view.Length;
        var shortcut = ReadShortcutIndex(pressed);
        if (shortcut >= 0 && _shopScroll + shortcut < view.Length) _selected = _shopScroll + shortcut;
        if (_selected != selectedBefore)
        {
            _shopScrollFollow = true;
            PlayHoverSfx();
        }

        var mouse = ReadMouseInDisplaySpace(displaySize);
        var moved = Vector2.DistanceSquared(mouse, _lastMouse) > 1f;
        var clicked = (pressed & Controls.MouseLeft) != 0;
        ApplyListScroll(view.Length, _shopVisible, wheelSteps, mouse, clicked, mouseDown, _shopScrollTrackRect,
            ref _shopScroll, ref _shopScrollFollow, ref _shopScrollDragging);

        var prevBuyHovered = _shopBuyHovered;
        _shopBuyHovered = _shopBuyRect.Z > _shopBuyRect.X && Inside(_shopBuyRect, mouse);
        if (_shopBuyHovered && !prevBuyHovered)
            PlayHoverSfx();

        int tabHovered = -1;
        foreach (var (rect, tab) in _shopTabRects)
        {
            if (Inside(rect, mouse))
            {
                tabHovered = tab;
                break;
            }
        }
        if (tabHovered >= 0 && tabHovered != _shopTabHovered && tabHovered != _shopCategory)
            PlayHoverSfx();
        _shopTabHovered = tabHovered;

        foreach (var (rect, row) in _shopRowRects)
        {
            if (!Inside(rect, mouse) || row >= view.Length) continue;
            if (moved || clicked)
            {
                if (_selected != row)
                {
                    _selected = row;
                    PlayHoverSfx();
                }
                else if (clicked)
                {
                    PlaySfx(SfxHover);
                }
            }
            break;
        }
        if (clicked && tabHovered >= 0)
        {
            if (tabHovered != _shopCategory)
            {
                _shopCategory = tabHovered;
                _selected = 0;
                _shopScroll = 0;
                _shopScrollFollow = true;
                PlaySfx(SfxTab);
                return;
            }
            PlaySfx(SfxHover);
        }
        if (moved) _lastMouse = mouse;

        var entry = view[Math.Clamp(_selected, 0, view.Length - 1)];
        var buy = (pressed & Controls.Confirm) != 0 || ((pressed & Controls.MouseLeft) != 0 && _shopBuyHovered);
        if (buy && !entry.Locked && _pendingCommand is null)
            _pendingCommand = new(offer, HudAction.Select, entry.Index);
    }

    private void PollRuneShopInput(SierokarteShopState shop, Controls pressed, Vector2 displaySize)
    {
        var party = shop.Party ?? [];
        var offers = shop.Offers ?? [];
        if (party.Length > 1 && _pendingCommand is null)
        {
            int nextSlot = shop.SelectedPartySlot;
            if ((pressed & Controls.Left) != 0) nextSlot = (shop.SelectedPartySlot + party.Length - 1) % party.Length;
            if ((pressed & Controls.Right) != 0) nextSlot = (shop.SelectedPartySlot + 1) % party.Length;
            if (nextSlot != shop.SelectedPartySlot)
            {
                PlaySfx(SfxTab);
                _pendingCommand = new(shop.ShopId, HudAction.SelectRunePartySlot, party[nextSlot].Slot);
                return;
            }
        }

        if (offers.Length > 0)
        {
            _runeSelected = Math.Clamp(_runeSelected, 0, offers.Length - 1);
            int before = _runeSelected;
            if ((pressed & Controls.Up) != 0) _runeSelected = (_runeSelected + offers.Length - 1) % offers.Length;
            if ((pressed & Controls.Down) != 0) _runeSelected = (_runeSelected + 1) % offers.Length;
            int shortcut = ReadShortcutIndex(pressed);
            if (shortcut >= 0 && shortcut < offers.Length) _runeSelected = shortcut;
            if (_runeSelected != before) PlayHoverSfx();
        }

        var mouse = ReadMouseInDisplaySpace(displaySize);
        bool moved = Vector2.DistanceSquared(mouse, _lastMouse) > 1f;
        bool prevBuy = _runeBuyHovered;
        bool prevLeave = _runeLeaveHovered;
        _runeBuyHovered = Inside(_runeBuyRect, mouse);
        _runeLeaveHovered = Inside(_runeLeaveRect, mouse);
        if ((_runeBuyHovered && !prevBuy) || (_runeLeaveHovered && !prevLeave))
            PlayHoverSfx();

        int tabHovered = -1;
        foreach (var (rect, slot) in _runePartyTabRects)
        {
            if (Inside(rect, mouse)) { tabHovered = slot; break; }
        }
        if (tabHovered >= 0 && tabHovered != _runePartyTabHovered && tabHovered != shop.SelectedPartySlot)
            PlayHoverSfx();
        _runePartyTabHovered = tabHovered;

        foreach (var (rect, row) in _runeRowRects)
        {
            if (!Inside(rect, mouse) || row >= offers.Length) continue;
            if (moved || (pressed & Controls.MouseLeft) != 0)
            {
                if (_runeSelected != row)
                {
                    _runeSelected = row;
                    PlayHoverSfx();
                }
            }
            break;
        }
        if (moved) _lastMouse = mouse;

        if ((pressed & Controls.MouseLeft) != 0 && tabHovered >= 0 && _pendingCommand is null)
        {
            if (tabHovered != shop.SelectedPartySlot)
            {
                PlaySfx(SfxTab);
                _pendingCommand = new(shop.ShopId, HudAction.SelectRunePartySlot, tabHovered);
            }
            return;
        }

        if (((pressed & Controls.Close) != 0 || ((pressed & Controls.MouseLeft) != 0 && _runeLeaveHovered)) && _pendingCommand is null)
        {
            _pendingCommand = new(shop.ShopId, HudAction.CloseRuneShop, 0);
            return;
        }

        if (offers.Length > 0 && _pendingCommand is null &&
            ((pressed & Controls.Confirm) != 0 || ((pressed & Controls.MouseLeft) != 0 && _runeBuyHovered)))
        {
            _pendingCommand = new(shop.ShopId, HudAction.BuyRune, offers[_runeSelected].OfferIndex);
        }
    }

    private void PollMasteryShopInput(HistoriathShopState shop, Controls pressed, Vector2 displaySize)
    {
        var party = shop.Party ?? [];
        var offers = shop.Offers ?? [];
        if (party.Length > 1 && _pendingCommand is null)
        {
            int nextSlot = shop.SelectedPartySlot;
            if ((pressed & Controls.Left) != 0) nextSlot = (shop.SelectedPartySlot + party.Length - 1) % party.Length;
            if ((pressed & Controls.Right) != 0) nextSlot = (shop.SelectedPartySlot + 1) % party.Length;
            if (nextSlot != shop.SelectedPartySlot)
            {
                PlaySfx(SfxTab);
                _pendingCommand = new(shop.ShopId, HudAction.SelectMasteryPartySlot, party[nextSlot].Slot);
                return;
            }
        }

        if (offers.Length > 0)
        {
            _masterySelected = Math.Clamp(_masterySelected, 0, offers.Length - 1);
            int before = _masterySelected;
            if ((pressed & Controls.Up) != 0) _masterySelected = (_masterySelected + offers.Length - 1) % offers.Length;
            if ((pressed & Controls.Down) != 0) _masterySelected = (_masterySelected + 1) % offers.Length;
            int shortcut = ReadShortcutIndex(pressed);
            if (shortcut >= 0 && shortcut < offers.Length) _masterySelected = shortcut;
            if (_masterySelected != before) PlayHoverSfx();
        }

        var mouse = ReadMouseInDisplaySpace(displaySize);
        bool moved = Vector2.DistanceSquared(mouse, _lastMouse) > 1f;
        bool prevBuy = _masteryBuyHovered;
        bool prevLeave = _masteryLeaveHovered;
        _masteryBuyHovered = Inside(_masteryBuyRect, mouse);
        _masteryLeaveHovered = Inside(_masteryLeaveRect, mouse);
        if ((_masteryBuyHovered && !prevBuy) || (_masteryLeaveHovered && !prevLeave))
            PlayHoverSfx();

        int tabHovered = -1;
        foreach (var (rect, slot) in _masteryPartyTabRects)
        {
            if (Inside(rect, mouse)) { tabHovered = slot; break; }
        }
        if (tabHovered >= 0 && tabHovered != _masteryPartyTabHovered && tabHovered != shop.SelectedPartySlot)
            PlayHoverSfx();
        _masteryPartyTabHovered = tabHovered;

        foreach (var (rect, row) in _masteryRowRects)
        {
            if (!Inside(rect, mouse) || row >= offers.Length) continue;
            if (moved || (pressed & Controls.MouseLeft) != 0)
            {
                if (_masterySelected != row)
                {
                    _masterySelected = row;
                    PlayHoverSfx();
                }
            }
            break;
        }
        if (moved) _lastMouse = mouse;

        if ((pressed & Controls.MouseLeft) != 0 && tabHovered >= 0 && _pendingCommand is null)
        {
            if (tabHovered != shop.SelectedPartySlot)
            {
                PlaySfx(SfxTab);
                _pendingCommand = new(shop.ShopId, HudAction.SelectMasteryPartySlot, tabHovered);
            }
            return;
        }

        if (((pressed & Controls.Close) != 0 || ((pressed & Controls.MouseLeft) != 0 && _masteryLeaveHovered)) && _pendingCommand is null)
        {
            _pendingCommand = new(shop.ShopId, HudAction.CloseMasteryShop, 0);
            return;
        }

        if (offers.Length > 0 && _pendingCommand is null &&
            ((pressed & Controls.Confirm) != 0 || ((pressed & Controls.MouseLeft) != 0 && _masteryBuyHovered)))
        {
            _pendingCommand = new(shop.ShopId, HudAction.BuyMastery, offers[_masterySelected].OfferIndex);
        }
    }

    private void PollBriefingInput(HudState hud, Controls pressed, Vector2 displaySize)
    {
        int previousSlot = _briefingRunePartySlot;
        int partyLen = Math.Max(hud.PartyRunes?.Length ?? 0, hud.PartyMasteries?.Length ?? 0);
        if (partyLen > 1)
        {
            int next = _briefingRunePartySlot;
            if ((pressed & Controls.Left) != 0) next = (_briefingRunePartySlot + partyLen - 1) % partyLen;
            if ((pressed & Controls.Right) != 0) next = (_briefingRunePartySlot + 1) % partyLen;
            if (next != _briefingRunePartySlot)
            {
                _briefingRunePartySlot = next;
                PlaySfx(SfxTab);
            }
        }
        else
        {
            _briefingRunePartySlot = 0;
        }

        var mouse = ReadMouseInDisplaySpace(displaySize);
        int tabHovered = -1;
        foreach (var (rect, slot) in _briefingPartyTabRects)
        {
            if (Inside(rect, mouse)) { tabHovered = slot; break; }
        }
        if (tabHovered >= 0 && tabHovered != _briefingPartyTabHovered && tabHovered != _briefingRunePartySlot)
            PlayHoverSfx();
        _briefingPartyTabHovered = tabHovered;

        if ((pressed & Controls.MouseLeft) != 0 && tabHovered >= 0)
        {
            if (tabHovered != _briefingRunePartySlot)
            {
                _briefingRunePartySlot = tabHovered;
                PlaySfx(SfxTab);
            }
        }

        bool moved = Vector2.DistanceSquared(mouse, _briefingMousePos) > 1f;
        _briefingMousePos = mouse;
        if (previousSlot != _briefingRunePartySlot)
        {
            // Hit areas still refer to the old member until the next draw.
            _briefingHoveredKey = null;
            return;
        }
        if ((pressed & Controls.Confirm) != 0 && _briefingHoveredKey is not null)
        {
            _briefingHoveredKey = null;
            return;
        }

        string? hoveredKey = null;
        if ((pressed & (Controls.Up | Controls.Down | Controls.Confirm)) != 0)
        {
            // The first position shows the full stat sheet, followed by populated slots
            // only. Moving past either end returns to stats instead of trapping focus.
            int count = _briefingHoverItems.Count + 1;
            int current = _briefingHoverItems.FindIndex(item => item.Key == _briefingHoveredKey) + 1;
            int next = (current + ((pressed & Controls.Up) != 0 ? count - 1 : 1)) % count;
            if (next != 0) hoveredKey = _briefingHoverItems[next - 1].Key;
        }
        else if (moved || (pressed & Controls.MouseLeft) != 0)
        {
            foreach (var item in _briefingHoverItems)
            {
                if (Inside(item.Rect, mouse)) { hoveredKey = item.Key; break; }
            }
        }
        else return;

        if (hoveredKey is not null && hoveredKey != _briefingHoveredKey) PlayHoverSfx();
        _briefingHoveredKey = hoveredKey;
    }

    private static bool Inside(Vector4 rect, Vector2 p) =>
        rect.Z > rect.X && p.X >= rect.X && p.X <= rect.Z && p.Y >= rect.Y && p.Y <= rect.W;

    private int HitTestMouse(Vector2 displaySize)
    {
        if (_cardRectCount <= 0 || displaySize.X <= 0 || displaySize.Y <= 0) return -1;
        var pos = ReadMouseInDisplaySpace(displaySize);
        if (pos.X < 0 || pos.Y < 0) return -1;
        for (var i = 0; i < _cardRectCount; i++)
        {
            var r = _cardRects[i];
            if (pos.X >= r.X && pos.X <= r.Z && pos.Y >= r.Y && pos.Y <= r.W)
                return i;
        }
        return -1;
    }

    private Vector2 ReadMouseInDisplaySpace(Vector2 displaySize)
    {
        if (_window == 0 || !GetCursorPos(out var pt) || !ScreenToClient(_window, ref pt))
            return new Vector2(-1, -1);
        var client = ReadClientSize(_window);
        if (client.X <= 0 || client.Y <= 0) return new Vector2(pt.X, pt.Y);
        return new Vector2(pt.X * (displaySize.X / client.X), pt.Y * (displaySize.Y / client.Y));
    }

    private static int ReadShortcutIndex(Controls pressed)
    {
        if ((pressed & Controls.Key1) != 0) return 0;
        if ((pressed & Controls.Key2) != 0) return 1;
        if ((pressed & Controls.Key3) != 0) return 2;
        if ((pressed & Controls.Key4) != 0) return 3;
        if ((pressed & Controls.Key5) != 0) return 4;
        if ((pressed & Controls.Key6) != 0) return 5;
        return -1;
    }

    private static Controls ReadControls(bool town, bool briefingOpen, bool hasCards, bool hasTreasure = false, bool hasRuneShop = false, bool vfxDebugOpen = false, bool hasVictorySummary = false, bool hasWagerModal = false, bool hasWagerCeremony = false, bool animDebugOpen = false, bool hasRolanShop = false, bool trainingDock = false, bool allowRightClickClose = false)
    {
        if (animDebugOpen)
        {
            var adMask = Controls.None;
            if (Down(0x01)) adMask |= Controls.MouseLeft;
            if (Down(0x46)) adMask |= Controls.WagerAccept;
            if (Down(0x20) || Down(0x0d)) adMask |= Controls.Confirm;
            if (Down(0x1b)) adMask |= Controls.Close;
            if (Down(0x61)) adMask |= Controls.Key1;
            var adPad = PadButtons();
            if ((adPad & 0x1000) != 0) adMask |= Controls.Confirm;
            if ((adPad & 0x2000) != 0) adMask |= Controls.Close;
            return adMask;
        }
        if (!town && !hasRuneShop)
        {
            if (hasWagerModal)
            {
                // Altar wager modal: sample every combat key so nothing leaks into Relink, but only F (guarded),
                // Esc/Pad B, and rect-hovered mouse clicks can ever become a wager command. Space/Enter/Pad A never accept.
                var wagerMask = Controls.None;
                if (Down(0x46)) wagerMask |= Controls.WagerAccept;           // F
                if (Down(0x1b)) wagerMask |= Controls.Close;                 // Esc declines
                if (Down(0x01)) wagerMask |= Controls.MouseLeft;             // rect-gated in PollInputCore
                if (Down(0x20) || Down(0x0d)) wagerMask |= Controls.Confirm; // Space / Enter sampled, ignored
                var wagerPad = PadButtons();
                if ((wagerPad & 0x1000) != 0) wagerMask |= Controls.Confirm; // Pad A sampled, ignored
                if ((wagerPad & 0x2000) != 0) wagerMask |= Controls.Close;   // Pad B declines
                return wagerMask;
            }
            // Numpad 1-4 remain the only keyboard keys for combat upgrade selection; left-click is also enabled on open upgrade cards.
            var mask = CombatUpgradeKeys.Read(Down);
            var run = Controls.None;
            if ((mask & 1) != 0) run |= Controls.Key1;
            if ((mask & 2) != 0) run |= Controls.Key2;
            if ((mask & 4) != 0) run |= Controls.Key3;
            if ((mask & 8) != 0) run |= Controls.Reroll;
            if ((hasCards || hasTreasure || hasWagerCeremony || hasVictorySummary || briefingOpen || vfxDebugOpen) && Down(0x01)) run |= Controls.MouseLeft;
            if (briefingOpen)
            {
                var bPad = PadButtons();
                if (Down(0x25) || (bPad & 0x0004) != 0 || (bPad & 0x0100) != 0) run |= Controls.Left;
                if (Down(0x27) || (bPad & 0x0008) != 0 || (bPad & 0x0200) != 0) run |= Controls.Right;
                if (Down(0x26) || (bPad & 0x0001) != 0) run |= Controls.Up;
                if (Down(0x28) || (bPad & 0x0002) != 0) run |= Controls.Down;
                if (Down(0x0d) || (bPad & 0x1000) != 0) run |= Controls.Confirm;
                if ((bPad & 0x2000) != 0) run |= Controls.Close;
            }
            if (hasTreasure || hasWagerCeremony || hasVictorySummary)
            {
                if (Down(0x20) || Down(0x0d)) run |= Controls.Confirm; // Space / Enter skip or claim
                if (Down(0x1b)) run |= Controls.Close;                 // Esc skip or claim
                var tPad = PadButtons();
                if ((tPad & 0x1000) != 0) run |= Controls.Confirm;     // Pad A
                if ((tPad & 0x2000) != 0) run |= Controls.Close;       // Pad B
            }
            if (trainingDock)
            {
                var dock = ReadPadState();
                if (Down(0x25) || (dock.Buttons & 0x0004) != 0) run |= Controls.Left;
                if (Down(0x27) || (dock.Buttons & 0x0008) != 0) run |= Controls.Right;
                if (Down(0x26) || (dock.Buttons & 0x0001) != 0) run |= Controls.Up;
                if (Down(0x28) || (dock.Buttons & 0x0002) != 0) run |= Controls.Down;
                if (Down(0x51) || dock.LeftTrigger > 128) run |= Controls.TabPrev;
                if (Down(0x45) || dock.RightTrigger > 128) run |= Controls.TabNext;
                if (Down(0x0d) || (dock.Buttons & 0x1000) != 0) run |= Controls.Confirm;
                if ((dock.Buttons & 0x2000) != 0) run |= Controls.Close;
            }
            if (Down(0x73)) run |= Controls.Meta; // F4 briefing toggle
            if ((briefingOpen || vfxDebugOpen) && Down(0x1b)) run |= Controls.Close; // Esc closes briefing or VFX debug dock
            return run;
        }
        var padState = ReadPadState();
        var pad = padState.Buttons;
        var result = Controls.None;
        // Left/Right (and LB/RB) switch sub-categories / rank or star inspectors; Q/E/Tab (and LT/RT) switch Hub tabs; Up/Down move through lists.
        if (Down(0x25) || (pad & 0x0004) != 0 || (pad & 0x0100) != 0) result |= Controls.Left;
        if (Down(0x27) || (pad & 0x0008) != 0 || (pad & 0x0200) != 0) result |= Controls.Right;
        if (Down(0x26) || Down(0x57) || (pad & 0x0001) != 0) result |= Controls.Up;
        if (Down(0x28) || Down(0x53) || (pad & 0x0002) != 0) result |= Controls.Down;
        if (hasRolanShop && (Down(0x58) || (pad & 0x4000) != 0)) result |= Controls.LockSlot;
        if ((town || hasRolanShop) && (Down(0x56) || (pad & 0x0080) != 0)) result |= Controls.Details; // V / right stick
        if ((town || hasRolanShop) && (Down(0x51) || padState.LeftTrigger > 128)) result |= Controls.TabPrev;
        if ((town || hasRolanShop) && (Down(0x45) || Down(0x09) || padState.RightTrigger > 128)) result |= Controls.TabNext;
        if (Down(0x0d) || (hasRuneShop && Down(0x20)) || (pad & 0x1000) != 0) result |= Controls.Confirm;
        if (Down(0x52) || (pad & 0x8000) != 0) result |= Controls.Reroll;
        if (Down(0x31) || Down(0x61)) result |= Controls.Key1;
        if (Down(0x32) || Down(0x62)) result |= Controls.Key2;
        if (Down(0x33) || Down(0x63)) result |= Controls.Key3;
        if (Down(0x34) || Down(0x64)) result |= Controls.Key4;
        if (Down(0x35) || Down(0x65)) result |= Controls.Key5;
        if (Down(0x36) || Down(0x66)) result |= Controls.Key6;
        if (Down(0x73)) result |= Controls.Meta;
        if (Down(0x1b) || (pad & 0x2000) != 0) result |= Controls.Close;
        if (Down(0x01)) result |= Controls.MouseLeft;
        if (allowRightClickClose && Down(0x02)) result |= Controls.MouseRight;
        return result;
    }

    private static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private static int ReadOpeningConfirmMask()
    {
        int mask = 0;
        if (Down(0x0d)) mask |= OpeningConfirmGuard.Enter;
        if (Down(0x20)) mask |= OpeningConfirmGuard.Space;
        if (Down(0x01)) mask |= OpeningConfirmGuard.MouseLeft;
        if ((PadButtons() & 0x1000) != 0) mask |= OpeningConfirmGuard.PadA;
        return mask;
    }

    private static ushort PadButtons() => ReadPadState().Buttons;

    private static PadState ReadPadState()
    {
        if (!_hasXInput) return default;
        try
        {
            for (uint index = 0; index < 4; index++)
                if (XInputGetState(index, out var state) == 0) return state;
        }
        catch (DllNotFoundException) { _hasXInput = false; }
        catch (EntryPointNotFoundException) { _hasXInput = false; }
        catch (Exception) { return default; }
        return default;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PadState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [LibraryImport("user32.dll")] private static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")] private static partial short GetAsyncKeyState(int key);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetCursorPos(out Point point);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ScreenToClient(nint window, ref Point point);
    [LibraryImport("xinput1_4.dll")] private static partial uint XInputGetState(uint index, out PadState state);
}
