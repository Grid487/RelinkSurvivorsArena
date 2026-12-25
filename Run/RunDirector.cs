using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ChaosSurvivors;

internal sealed class RunDirector
{
    internal const int TicksPerSecond = 10;
    internal const int DefaultDurationSeconds = 30 * 60;
    private const double TickSeconds = 1.0 / TicksPerSecond;
    private const double StagingSeconds = 1.0;
    private const int TimedTreasureIntervalTicks = 90 * TicksPerSecond;
    private const int RareTreasureCooldownTicks = 30 * TicksPerSecond;
    internal const int SierokarteIntervalTicks = 120 * TicksPerSecond;
    internal const int SierokarteDurationTicks = 30 * TicksPerSecond;
    internal const float SierokarteInteractRadius = 4.5f;
    internal const int HistoriathFirstTick = 180 * TicksPerSecond;     // 3:00, then 5:00, 7:00... (never collides with Sierokarte 2:00, 4:00, 6:00)
    internal const int HistoriathIntervalTicks = 120 * TicksPerSecond;
    internal const int HistoriathDurationTicks = 30 * TicksPerSecond;
    private const int BannerLifetimeTicks = 45;
    private const int RetryLimit = 3;
    private const int XpPickupSfxCooldownTicks = 4;

    private int PaceFactor => _runHyper ? HyperMode.Pace : 1;
    private int MerchantStayTicks => _runSpec.MerchantStaySeconds * TicksPerSecond;

    private const string SfxXpPickup = UiCue.Move;
    private const string SfxLevelUp = UiCue.Open;
    private const string SfxMenuClose = UiCue.Close;
    private const string SfxChestPickup = UiCue.Confirm;
    private const string SfxRefused = UiCue.Refused;

    private readonly SurvivorSettings _settings;
    private readonly MetaProfileStore _profile;
    private readonly Action<string> _log;
    private readonly TrainingSandbox _sandbox;
    private readonly PendingRewardStore _payouts;
    private readonly Queue<TreasureCeremony> _treasureQueue = new();
    private readonly List<HudMarker> _markers = new(144);
    private readonly int _baseDuration;
    private int _duration;
    private readonly int _enemyLimit;
    private readonly int _bossLimit;
    private RunPhase _phase;
    private Guid _runId;
    private RunRandom? _random;
    private Encounters? _encounters;
    private long _nativeDamage;
    private int _peakIncomingHit;
    private int _peakDealtHit;
    private readonly FeverState _fever = new();
    private readonly List<LiveEnemy> _liveWithMimic = new(304);
    private FieldEvents? _fieldEvents;
    private bool _finaleTriggered;
    private bool _finalVaultDropped;
    private long _biggestChestGold;
    private RunHighlightSummary? _victorySummary;
    private double _victoryShownWallTime;
    private bool _victoryDismissed;
    private long _leaderMaxHp;
    private int _balanceScope;
    private int _bossesDefeated;
    private double _lastBossTtk;
    private double _averageBossTtk;

    internal BalanceTelemetrySnapshot BalanceSnapshot => new(
        _balanceScope, _nativeDamage, _spells?.DamageDealt ?? 0, _runes.DamageDealt,
        _masteries.DamageDealt, _bossesDefeated, _lastBossTtk, _averageBossTtk,
        _peakIncomingHit, _leaderMaxHp, _progression?.Level ?? 0, _gold);
    private Progression? _progression;
    private PickupField? _pickups;
    private SpellScheduler? _spells;
    private readonly RuneLoadout _runes = new();
    private readonly SkillMasteryLoadout _masteries = new();
    private OwnedVfxWarmupTracker _vfxWarmup;
    private readonly ShopSession _shopSession = new();
    private readonly RolanState _rolan = new();
    private readonly CombatEvent[] _combatEventBuffer = new CombatEvent[64];
    private RunRandom? _rolanRng;
    private int _rolanBeaconId;
    private Vector3 _rolanPosition;
    private int _rolanExpiresTick;
    private int _rolanMisses;
    private int _rolanCutInId;
    private bool _rolanIsAnchorVisit;
    private bool _rolanShopOpen;
    private int _rolanShopId;
    private string _rolanShopMessage = "Rolan's Astral Forge. Ascend maxed passives to EX with Transmarvel Vouchers.";
    private int _rolanShopMessageKind;
    private ExchangeCatalogItem? _voucherItem;
    private int _sieroMerchantId;
    private Vector3 _sieroPosition;
    private int _sieroExpiresTick;
    private int _sieroMisses;
    private int _sieroCutInId;
    private bool _runeShopOpen;
    private int _runeShopId;
    private int _selectedRunePartySlot;
    private string _runeShopMessage = "Welcome to the Knickknack Shack! Install Runes on any party member.";
    private int _runeShopMessageKind;
    private int _historiathMerchantId;
    private Vector3 _historiathPosition;
    private int _historiathExpiresTick;
    private int _historiathMisses;
    private int _historiathCutInId;
    private bool _masteryShopOpen;
    private int _masteryShopId;
    private int _selectedMasteryPartySlot;
    private string _masteryShopMessage = "Seek the Conflux's truth. Unlock Skill Masteries for any party member.";
    private int _masteryShopMessageKind;
    private WagerSystem? _wagers;
    private bool _wagerOpen;
    private int _wagerOpenAltarId;
    private int _activeWagerAltarPropId;
    private WagerCeremony? _activeWagerCeremony;
    private int _wagerCeremonyId;
    private int _activeTicks;
    private int _bossCutInId;
    private BossCutInState? _bossCutIn;
    private int _nextXpSfxTick;
    private double _lastEventCueWallTime = double.NegativeInfinity;
    private int _nextRareTreasureTick;
    private int _runRunesPurchased;
    private int _runSyncedKills;
    private int _runSyncedBosses;
    private int _runSyncedChests;
    private int _runSyncedEvolutions;
    private int _runSyncedRunes;
    private bool _runSyncedVictory;
    private int _lastUnlockEvalTick;
    private readonly Queue<(UnlockDef Def, UnlockToastKind Kind)> _unlockToastQueue = new();
    private UnlockToastView? _activeUnlockToast;
    private double _unlockToastExpiresWallTime;
    private int _unlockToastId;
    private const double UnlockToastDurationSeconds = 5.0;
    private string _bannerText = string.Empty;
    private int _bannerKind;
    private int _bannerExpiresTick;
    private int _requestId;
    private int _offerId;
    private long _gold;
    private double _stageElapsed;
    private double _carry;
    private double _wallTime;
    private double _nextClearAttempt;
    private int _clearAttempts;
    private bool _clearAccepted;
    private bool _pauseOwned;
    private bool _pauseAttempted;
    private int _pauseReleaseAttempts;
    private bool _usingNativeConfluxUi;
    private int _currentSeed;
    private int _nativeConfluxOfferId;
    private int _nativeConfluxAttemptedOfferId;
    private bool? _damageAvailable;
    private int _previousDefeated;
    private bool _metaOpen;
    private bool _metaOpenedFromNativeMenu;
    private volatile bool _hasClaimableUnlocks;
    public bool HasClaimableUnlocks => _settings.EnforceUnlocks && _hasClaimableUnlocks;
    private void SyncClaimableBadge() => _hasClaimableUnlocks = _profile.ClaimableIds.Count > 0;
    private QuestDifficulty _selectedDifficulty = QuestDifficulty.Standard;
    private QuestDifficulty _runDifficulty = QuestDifficulty.Standard;
    private bool _selectedHyper;
    private bool _runHyper;
    private DifficultySpec _runSpec = DifficultyCatalog.Get(QuestDifficulty.Standard);
    private bool _difficultySelectOpen;
    private int _difficultyPromptId;
    private bool _difficultyFromQuestCounter;
    private bool _briefingOpen;
    private TreasureCeremony? _activeTreasure;
    private int _treasureCeremonyId;
    private UpgradeCard[] _metaCards = [];
    private ShopEntry[] _shopEntries = [];
    private readonly StageMusicPlaylist _stageMusic = new();
    private RunRandom? _stageMusicRng;
    private bool _stageMusicStarted;
    private double _nextMusicRetryWallTime;
    private readonly HashSet<string> _failedMusicLogged = new(StringComparer.OrdinalIgnoreCase);
    private string? _musicPreviewingId;
    private string _musicMessage = "Pick 1 track to loop all run, or multiple tracks to shuffle as each finishes.";
    private int _musicMessageKind;
    private string _metaMessage = "Permanent upgrades";
    private int _metaMessageKind;
    private ExchangeCatalogItem[]? _exchangeCatalog;
    private ExchangeOfferView[] _exchangeOffers = [];
    private string _exchangeMessage = "Exchange banked Survivors Gold for Rupies, MSP, or materials.";
    private int _exchangeMessageKind;

    public RunDirector(string modDirectory, SurvivorSettings settings, Action<string> log)
    {
        _settings = settings;
        _log = log;
        _baseDuration = Math.Clamp(settings.DurationSeconds, 1, DefaultDurationSeconds);
        _duration = _baseDuration;
        _enemyLimit = Math.Clamp(settings.EnemyLimit, 2, 300);
        _bossLimit = Math.Clamp(settings.BossLimit, 1, _enemyLimit - 1);
        _profile = new MetaProfileStore(modDirectory, log);
        SyncClaimableBadge();
        _payouts = new PendingRewardStore(modDirectory, _profile, log);
        _sandbox = new TrainingSandbox(_profile, () => ++_requestId, log);
    }

    public HudState Tick(IGameBridge game, double seconds, HudCommand? command, bool upgradeUiAvailable = true, TrainingCommand? trainingCommand = null)
    {
        double elapsed = double.IsFinite(seconds) ? Math.Clamp(seconds, 0, 0.5) : 0;
        _wallTime += elapsed;
        AdvanceUnlockToast();
        _payouts.Tick(_wallTime);
        var frame = game.Frame;
        if (!frame.InQuest)
        {
            LeaveScope(game, clearMusicPreview: frame.IsTraining);
            if (frame.IsTraining)
            {
                _metaOpen = false;
                _metaOpenedFromNativeMenu = false;
                return _sandbox.Tick(game, frame, elapsed, command, trainingCommand, upgradeUiAvailable);
            }
            _sandbox.Leave(game);
            return Town(game, (frame.CanOpenMeta || frame.EscMainMenuOpen) && upgradeUiAvailable,
                (frame.CanOpenMeta || frame.CanPickDifficulty) && upgradeUiAvailable, command);
        }

        _sandbox.Leave(game);
        _metaOpen = false;
        _metaOpenedFromNativeMenu = false;
        // A difficulty prompt or native menu open request means nothing once the quest is running.
        _difficultySelectOpen = false;
        _difficultyFromQuestCounter = false;
        game.TryConsumeQuestCounterPrompt();
        game.TryConsumeNativeMenuOpen();
        if (_musicPreviewingId is not null)
        {
            _musicPreviewingId = null;
        }
        if (_phase == RunPhase.Inactive)
            EnterScope(game);

        if (_phase == RunPhase.Victory)
        {
            CloseNativeConflux(game);
            ReleasePause(game);
            if (upgradeUiAvailable && command is { Action: HudAction.DismissVictorySummary } && !_victoryDismissed)
            {
                _victoryDismissed = true;
                game.PlayUiSound(UiCue.Confirm);
            }
            bool victoryTimedOut = _wallTime - _victoryShownWallTime >= 10.0;
            if (_victoryDismissed || victoryTimedOut)
                _victorySummary = null;
            if (frame.Ready && (!upgradeUiAvailable || _victoryDismissed || victoryTimedOut))
                TryClear(game);
            return Snapshot(game, frame);
        }
        if (_phase is RunPhase.Defeat or RunPhase.Abandoned)
        {
            CloseNativeConflux(game);
            ReleasePause(game);
            return Snapshot(game, frame);
        }

        if (frame.PermanentDefeat && _encounters is not null)
        {
            Finish(game, RunPhase.Defeat);
            return Snapshot(game, frame);
        }
        // Music keeps playing natively through loading, shops, drafts, briefing, Esc and fades: advance it
        // once per real in-quest frame on every path, never in the combat catch-up loop or after Finish.
        AdvanceStageMusic(game, seconds);

        if (!frame.Ready)
        {
            if (_encounters is not null)
                Finish(game, RunPhase.Abandoned);
            else
            {
                _phase = RunPhase.Loading;
                _stageElapsed = 0;
            }
            return Snapshot(game, frame);
        }
        if (_phase is RunPhase.Loading or RunPhase.Staging)
        {
            _phase = RunPhase.Staging;
            if (frame.CombatAllowed)
                _stageElapsed += elapsed;
            if (_stageElapsed + 1e-9 >= StagingSeconds)
                StartCombat(game);
            return Snapshot(game, frame);
        }

        // Advance once per real frame, never in the combat catch-up loop. The command
        // for an expired modal is discarded, not delivered to the next UI or combat.
        if (AdvanceNpcShop(game, seconds, ref command))
            return Snapshot(game, frame);

        bool wasPaused = _pauseOwned;
        ReportDamageStatus(game.CanDamage && frame.PlayerAttack > 0);
        UpdateUpgrades(game, command, upgradeUiAvailable, frame.CombatAllowed);
        _vfxWarmup.Sync(game, frame, _progression, _runes, _masteries, _rolan);
        if (frame.CombatAllowed && !wasPaused && !_pauseOwned && !_briefingOpen && !_wagerOpen && _activeWagerCeremony is null)
        {
            if (frame.SummonsRefreshed)
            {
                PlayEventCue(game);
                SetBanner("SUMMONS REFRESHED  ·  All summon uses restored!", kind: 2);
            }
            if (elapsed > 0 && _progression is not null)
                game.ApplyPartyPassives(_progression.ComputePartyStats(), elapsed);

            _carry += elapsed;
            while (_carry + 1e-9 >= TickSeconds)
            {
                _carry = Math.Max(0, _carry - TickSeconds);
                StepCombat(game, frame, upgradeUiAvailable);
                if (_pauseOwned || _briefingOpen || _wagerOpen || _activeWagerCeremony is not null || _phase == RunPhase.Victory)
                    break;
            }
            _vfxWarmup.Sync(game, frame, _progression, _runes, _masteries, _rolan);
        }
        return Snapshot(game, frame);
    }

    private void EnterScope(IGameBridge game)
    {
        _shopSession.Close();
        _profile.Refresh();
        SyncClaimableBadge();
        LatchRunMode();
        _bossCutIn = null;
        int musicSeed = _settings.Seed.HasValue ? unchecked(_settings.Seed.Value ^ 0x2B49A71D) : RandomNumberGenerator.GetInt32(int.MaxValue);
        _stageMusicRng = new RunRandom(musicSeed);
        _stageMusic.BeginRun(_profile.StageMusicIds, _stageMusicRng);
        _stageMusicStarted = false;
        _nextMusicRetryWallTime = 0;
        _failedMusicLogged.Clear();
        game.SetStageBgmOverride(null);
        _balanceScope++;
        _nativeDamage = 0;
        _peakIncomingHit = 0;
        _peakDealtHit = 0;
        _fever.Reset();
        _fieldEvents = null;
        _finaleTriggered = false;
        _finalVaultDropped = false;
        _biggestChestGold = 0;
        _victorySummary = null;
        _victoryShownWallTime = 0;
        _victoryDismissed = false;
        _liveWithMimic.Clear();
        _leaderMaxHp = 0;
        _bossesDefeated = 0;
        _lastBossTtk = 0;
        _averageBossTtk = 0;
        _phase = RunPhase.Loading;
        _stageElapsed = 0;
        _activeTicks = 0;
        _nextXpSfxTick = 0;
        _nextRareTreasureTick = 0;
        _runRunesPurchased = 0;
        _runSyncedKills = 0;
        _runSyncedBosses = 0;
        _runSyncedChests = 0;
        _runSyncedEvolutions = 0;
        _runSyncedRunes = 0;
        _runSyncedVictory = false;
        _lastUnlockEvalTick = 0;
        _bannerText = string.Empty;
        _bannerKind = 0;
        _bannerExpiresTick = 0;
        _random = null;
        _progression = null;
        _spells = null;
        _carry = 0;
        _gold = 0;
        _previousDefeated = 0;
        _clearAttempts = 0;
        _clearAccepted = false;
        _damageAvailable = null;
        _usingNativeConfluxUi = false;
        _briefingOpen = false;
        _activeTreasure = null;
        _treasureQueue.Clear();
        _runes.Reset();
        _masteries.Reset();
        _vfxWarmup.Reset();
        _rolan.Reset();
        _rolanRng = null;
        _rolanBeaconId = 0;
        _rolanExpiresTick = 0;
        _rolanMisses = 0;
        _rolanCutInId = 0;
        _rolanIsAnchorVisit = false;
        _rolanShopOpen = false;
        _rolanShopMessage = "Rolan's Astral Forge. Ascend maxed passives to EX with Transmarvel Vouchers.";
        _rolanShopMessageKind = 0;
        _sieroMerchantId = 0;
        _sieroExpiresTick = 0;
        _sieroMisses = 0;
        _sieroCutInId = 0;
        _runeShopOpen = false;
        _selectedRunePartySlot = 0;
        _runeShopMessage = "Welcome to the Knickknack Shack! Install Runes on any party member.";
        _runeShopMessageKind = 0;
        _historiathMerchantId = 0;
        _historiathExpiresTick = 0;
        _historiathMisses = 0;
        _historiathCutInId = 0;
        _masteryShopOpen = false;
        _selectedMasteryPartySlot = 0;
        _masteryShopMessage = "Seek the Conflux's truth. Unlock Skill Masteries for any party member.";
        _masteryShopMessageKind = 0;
        _wagers = null;
        _wagerOpen = false;
        _wagerOpenAltarId = 0;
        _activeWagerAltarPropId = 0;
        _activeWagerCeremony = null;
        _nativeConfluxOfferId = 0;
        _nativeConfluxAttemptedOfferId = 0;
        _runId = Guid.NewGuid();
        _payouts.Tick(_wallTime, force: true);
        _log($"run loading id={_runId:N}");
    }

    private void StartCombat(IGameBridge game)
    {
        _profile.Refresh();
        SyncClaimableBadge();
        LatchRunMode();
        var difficulty = _runSpec;
        int pace = PaceFactor;
        int seed = _settings.Seed ?? RandomNumberGenerator.GetInt32(int.MaxValue);
        _currentSeed = seed;
        _random = new RunRandom(seed);
        _encounters = new Encounters(_random, _enemyLimit, _bossLimit, () => ++_requestId, _log, difficulty.EnemyHpMultiplier,
            pace, _runHyper ? HyperMode.BossHpMultiplier : 1f, _runHyper ? HyperMode.MobHpMultiplier : 1f);
        _progression = new Progression(_random, _profile.Snapshot, _profile.ChestPity, unchecked(seed ^ 0x51F7D23D))
        {
            Rolan = _rolan,
            IsUpgradeUnlocked = id => UnlockCatalog.IsUpgradeUnlocked(id, _profile.UnlockedIds, _settings.EnforceUnlocks)
        };
        _runes.IsRuneUnlocked = id => UnlockCatalog.IsRuneUnlocked(id, _profile.UnlockedIds, _settings.EnforceUnlocks);
        _rolan.Reset();
        _rolanRng = new RunRandom(unchecked(seed ^ 0x61B4A219));
        _fieldEvents = new FieldEvents(new RunRandom(unchecked(seed ^ 0x7A2B9C11)), () => ++_requestId, _log, difficulty.EnemyHpMultiplier,
            pace, _runHyper ? HyperMode.MobHpMultiplier : 1f);
        _wagers = new WagerSystem(new RunRandom(unchecked(seed ^ 0x3C9E2F51)));
        _pickups = new PickupField();
        _spells = new SpellScheduler(_enemyLimit);
        _phase = RunPhase.Combat;
        _vfxWarmup.Reset();
        _vfxWarmup.Sync(game, game.Frame, _progression, _runes, _masteries, _rolan);
        game.SetDifficultyModifiers(difficulty.EnemyDamageMultiplier, difficulty.EnemyCoolTimeRate, difficulty.ExtraMobAttackTokens);
        _log($"run combat id={_runId:N} seed={seed} duration={_duration}s actors={_enemyLimit} bosses={_bossLimit} difficulty={_runDifficulty} hyper={_runHyper}");
    }

    private void LatchRunMode()
    {
        _runDifficulty = DifficultyCatalog.IsUnlocked(_selectedDifficulty, _profile.HighestDifficultyUnlocked, _settings.EnforceUnlocks)
            ? _selectedDifficulty
            : QuestDifficulty.Standard;
        _runHyper = _selectedHyper;
        _duration = _runHyper ? HyperMode.RunDurationSecondsFor(_baseDuration) : _baseDuration;
        _runSpec = DifficultyCatalog.Get(_runDifficulty, _runHyper);
    }

    private float CurrentRewardsMultiplier => _runSpec.RewardsMultiplier;

    private float CurrentXpMultiplier => CurrentRewardsMultiplier * (_runHyper ? HyperMode.XpMultiplier : 1f);
    private float CurrentGoldMultiplier => CurrentRewardsMultiplier * (_runHyper ? HyperMode.GoldMultiplier : 1f);

    private int ScaleRewardXp(int baseXp)
    {
        float multiplier = CurrentXpMultiplier;
        return multiplier > 1.001f ? (int)Math.Round(baseXp * (double)multiplier) : baseXp;
    }

    private int ScaleRewardGold(int baseGold)
    {
        float multiplier = CurrentGoldMultiplier;
        return multiplier > 1.001f ? (int)Math.Round(baseGold * (double)multiplier) : baseGold;
    }

    private long ScaleRewardGold(long baseGold)
    {
        float multiplier = CurrentGoldMultiplier;
        return multiplier > 1.001f ? (long)Math.Round(baseGold * (double)multiplier) : baseGold;
    }

    private void StepCombat(IGameBridge game, GameFrame frame, bool upgradeUiAvailable)
    {
        _activeTicks++;
        _fever.Step(TickSeconds);
        var encounters = _encounters!;
        var progression = _progression!;
        var pickups = _pickups!;
        progression.CurrentTick = _activeTicks;
        progression.ActivePartyCount = Math.Max(1, frame.PartyCount);
        encounters.Observe(game, frame.PlayerPosition, _activeTicks);
        int scheduleTick = _activeTicks * PaceFactor;
        int rareTreasureThreshold = (int)Math.Round(Math.Clamp(35f * progression.Luck, 35f, 150f));
        int effectiveRareThreshold = _runHyper
            ? Math.Min(HyperMode.RareTreasureMaxThresholdPer10000, rareTreasureThreshold * HyperMode.RareTreasureChanceMultiplier)
            : rareTreasureThreshold;
        int timedTreasureIntervalTicks = _runHyper ? HyperMode.TimedChestIntervalSeconds * TicksPerSecond : TimedTreasureIntervalTicks;
        int rareTreasureCooldownTicks = _runHyper ? HyperMode.RareTreasureCooldownSeconds * TicksPerSecond : RareTreasureCooldownTicks;
        int mobKills = 0;
        int bossKills = 0;
        foreach (var enemy in encounters.Deaths)
        {
            // XP gain paced for 30-minute runs (7 boss slots -> 36..72 XP; mob XP steps every 75s up to 16 XP/mob at 30:00).
            int baseExperience = enemy.BossSlot > 0 ? 30 + 6 * enemy.BossSlot : Math.Max(2, (8 + scheduleTick / (75 * TicksPerSecond)) / 2);
            pickups.DropGem(enemy.Position, ScaleRewardXp(baseExperience), game, _activeTicks);
            if (enemy.BossSlot > 0)
            {
                _gold += ScaleRewardGold(progression.GoldReward(4 + 2 * enemy.BossSlot));
                bossKills++;
            }
            else
            {
                _gold += ScaleRewardGold(progression.GoldRewardScaled(1, RewardOdds.PassiveMobGoldScale * _fever.MobGoldFactor));
                mobKills++;
            }
            if (enemy.BossSlot > 0)
                pickups.DropTreasure(enemy.Position, ScaleRewardGold(18 + 4 * enemy.BossSlot), game, _activeTicks);
            else if (_activeTicks >= _nextRareTreasureTick && _random!.Next(10_000) < effectiveRareThreshold)
            {
                _nextRareTreasureTick = _activeTicks + rareTreasureCooldownTicks;
                pickups.DropTreasure(enemy.Position, ScaleRewardGold(18 + 3 * (scheduleTick / TimedTreasureIntervalTicks)), game, _activeTicks);
            }
        }
        if (mobKills > 0 || bossKills > 0)
            _fever.AddCharge(mobKills * FeverState.MobKillGain + bossKills * FeverState.BossKillGain);
        if (_fever.JustIgnited)
        {
            PlayEventCue(game);
            SetBanner("FEVER IGNITED  ·  +20% Spell Haste & +30% Mob Gold!", kind: 3);
        }
        _spells!.ExternalCooldownMultiplier = _fever.SpellCooldownMultiplier;

        _fieldEvents!.Step(game, frame.PlayerPosition, _activeTicks, Math.Max(1, frame.PartyCount), mobKills,
            canSpawnMimic: encounters.Allocated < _enemyLimit, durationSeconds: _duration);
        float chestDropDistance = Math.Clamp(Math.Max(9f, progression.PickupRadius + 3.5f), 9f, 18f);
        if (_fieldEvents.VaultTriggeredThisTick && Encounters.ValidPosition(frame.PlayerPosition))
        {
            Vector3 vaultPos = PickTimedTreasurePosition(frame.PlayerPosition, chestDropDistance);
            int vaultGold = ScaleRewardGold(38 + 4 * (scheduleTick / TimedTreasureIntervalTicks));
            pickups.DropTreasure(vaultPos, vaultGold, game, _activeTicks);
            PlayEventCue(game);
            SetBanner("SUPPLY VAULT  ·  Kill milestone chest dropped!", kind: 2);
            _log($"supply vault chest dropped active={_activeTicks / TicksPerSecond}s gold={vaultGold}");
        }
        if (_fieldEvents.MimicAlertThisTick)
        {
            PlayEventCue(game);
            SetBanner("GOLDEN SLIME SPOTTED  ·  18s to defeat for 3x+ chest!", kind: 3);
        }
        if (_fieldEvents.MimicKilledThisTick)
        {
            int mimicBaseGold = _fieldEvents.LastMimicGoldBase;
            _gold += ScaleRewardGold(progression.GoldReward(mimicBaseGold));
            pickups.DropTreasure(_fieldEvents.MimicPosition, ScaleRewardGold(40 + 4 * (scheduleTick / TimedTreasureIntervalTicks)), game, _activeTicks, guaranteeTriple: true);
            _fever.AddCharge(FeverState.MimicKillGain);
            if (_fever.JustIgnited)
            {
                PlayEventCue(game);
                SetBanner("FEVER IGNITED  ·  +20% Spell Haste & +30% Mob Gold!", kind: 3);
            }
            PlayEventCue(game);
            SetBanner($"GOLDEN SLIME DEFEATED  ·  +{mimicBaseGold} base Gold & 3x+ Chest!", kind: 3);
        }
        if (_fieldEvents.MimicEscapedThisTick)
            SetBanner("GOLDEN SLIME ESCAPED", kind: 0);

        if (_duration >= 180)
        {
            int finaleSeconds = _runHyper ? HyperMode.FinaleSeconds : 90;
            int finalVaultSeconds = _runHyper ? HyperMode.FinalVaultSecondsBeforeEnd : 60;
            if (_activeTicks == (_duration - finaleSeconds) * TicksPerSecond && !_finaleTriggered)
            {
                _finaleTriggered = true;
                _fever.ForceIgnite(finaleSeconds);
                PlayEventCue(game);
                SetBanner($"SKYFALL FINALE  ·  {finaleSeconds} SECONDS TO SURVIVE!", kind: 3);
            }
            if (_activeTicks == (_duration - finalVaultSeconds) * TicksPerSecond && !_finalVaultDropped && Encounters.ValidPosition(frame.PlayerPosition))
            {
                _finalVaultDropped = true;
                Vector3 vaultPos = PickTimedTreasurePosition(frame.PlayerPosition, chestDropDistance);
                pickups.DropTreasure(vaultPos, ScaleRewardGold(60), game, _activeTicks, guaranteeTriple: true);
                SetBanner("FINAL VAULT  ·  Claim the 3x+ treasure chest!", kind: 3);
            }
        }

        if (_activeTicks % timedTreasureIntervalTicks == 0 && Encounters.ValidPosition(frame.PlayerPosition))
        {
            Vector3 chestPos = PickTimedTreasurePosition(frame.PlayerPosition, chestDropDistance);
            int chestGold = ScaleRewardGold(23 + 4 * (scheduleTick / TimedTreasureIntervalTicks));
            pickups.DropTreasure(chestPos, chestGold, game, _activeTicks);
            _log($"timed treasure dropped active={_activeTicks / TicksPerSecond}s gold={chestGold}");
        }

        if (_wagers is not null && _activeTicks > 0 && !_wagerOpen &&
            UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterWager, _profile.UnlockedIds, _settings.EnforceUnlocks))
        {
            _wagers.Step(frame.PlayerPosition, _activeTicks, _duration, pos => PickTimedTreasurePosition(pos, 15f), PaceFactor);
            if (_wagers.AltarAppearedThisTick)
            {
                RetireActiveWagerAltar(game);
                _activeWagerAltarPropId = game.SpawnWagerAltar(_wagers.AltarPosition);
                PlayEventCue(game);
                SetBanner("ALTAR OF FORTUNE  ·  Approach within 25s for an optional Gold wager!", kind: 2);
            }
            if (_wagers.AltarExpiredThisTick)
            {
                RetireActiveWagerAltar(game);
                SetBanner("ALTAR OF FORTUNE FADED", kind: 0);
            }
            if (_wagers.AltarPresent && upgradeUiAvailable && _activeTreasure is null && _activeWagerCeremony is null &&
                progression.Cards.Length == 0 && Encounters.ValidPosition(frame.PlayerPosition))
            {
                long stake = WagerSystem.ComputeStake(_gold, progression.Rank(UpgradeId.Fortune), (int)MathF.Round(progression.Meta(MetaStat.GoldGain)));
                if (stake > 0 &&
                    Vector3.DistanceSquared(frame.PlayerPosition, _wagers.AltarPosition) <= WagerSystem.AltarInteractRadius * WagerSystem.AltarInteractRadius)
                {
                    _wagerOpen = true;
                    _wagerOpenAltarId = _wagers.AltarId;
                    game.PlayUiSound(SfxLevelUp);
                }
            }
        }

        // Expire any departing traveling NPCs before checking new arrivals on boundary ticks (zero overlap).
        if (_sieroExpiresTick > 0 && _activeTicks >= _sieroExpiresTick && !_runeShopOpen)
        {
            RetireActiveSierokarte(game);
            SetBanner("SIEROKARTE DEPARTED  ·  She will return later with more Runes.", kind: 0);
            _log($"sierokarte expired active={_activeTicks / TicksPerSecond}s");
        }
        if (_historiathExpiresTick > 0 && _activeTicks >= _historiathExpiresTick && !_masteryShopOpen)
        {
            RetireActiveHistoriath(game);
            SetBanner("HISTORIATH DEPARTED  ·  She will return with more Skill Masteries.", kind: 0);
            _log($"historiath expired active={_activeTicks / TicksPerSecond}s");
        }
        if (_rolanExpiresTick > 0 && _activeTicks >= _rolanExpiresTick && !_rolanShopOpen)
        {
            RetireActiveRolan(game);
            SetBanner("ROLAN DEPARTED  ·  His beacon will return later.", kind: 0);
            _log($"rolan expired active={_activeTicks / TicksPerSecond}s");
        }

        StepSierokarte(game, frame, progression, upgradeUiAvailable);
        StepHistoriath(game, frame, progression, upgradeUiAvailable);
        StepRolan(game, frame, progression, upgradeUiAvailable);

        if (Encounters.ValidPosition(frame.PlayerPosition))
        {
            var outcome = pickups.Collect(frame.PlayerPosition, progression, _activeTicks, _log, game);
            if (outcome.GemsCollected > 0)
                _rolan.OnPickupsCollected(outcome.GemsCollected, _activeTicks);
            if (_rolan.ShouldVacuumPickups(_activeTicks))
            {
                int vacuumed = pickups.VacuumGemsWithin(frame.PlayerPosition, 35f, progression, _activeTicks, game);
                if (vacuumed > 0)
                    _rolan.OnPickupsCollected(vacuumed, _activeTicks);
            }
            _gold += outcome.Gold;
            if (outcome.StartedOpeningTreasure)
                game.PlayUiSound(SfxChestPickup);
            if (outcome.CollectedTreasure)
            {
                _biggestChestGold = Math.Max(_biggestChestGold, outcome.Gold);
                ShowTreasureBanner(outcome);
                // The ceremony sounds its own lid; without one the reward is heard here.
                if (upgradeUiAvailable && outcome.Treasure is { })
                    _treasureQueue.Enqueue(BuildTreasureCeremony(outcome, ref _treasureCeremonyId));
                else
                    game.PlayUiSound(TreasureCue(outcome));
            }
            else if (outcome.LeveledUp)
                game.PlayUiSound(UiCue.LevelUp);
            else if (outcome.PickedUpXp && _activeTicks >= _nextXpSfxTick)
            {
                game.PlayUiSound(SfxXpPickup);
                _nextXpSfxTick = _activeTicks + XpPickupSfxCooldownTicks;
            }
        }

        if (_activeTicks >= _duration * TicksPerSecond)
        {
            Finish(game, RunPhase.Victory);
            if (!upgradeUiAvailable)
                TryClear(game);
            return;
        }

        progression.BossesDefeated = encounters.BossesDefeated;
        UpdateUpgrades(game, null, upgradeUiAvailable, combatAllowed: true);
        if (_pauseOwned || _wagerOpen || _activeWagerCeremony is not null)
            return;

        encounters.Maintain(game, frame.PlayerPosition, _activeTicks, Math.Max(1, frame.PartyCount));
        if (encounters.BossSpawnedThisTick)
        {
            game.PlayUiSound(UiCue.BossArrival);
            int partnerModel = encounters.LastSpawnedBossPartnerModel;
            _bossCutIn = new BossCutInState(
                ++_bossCutInId,
                encounters.LastSpawnedBossModel,
                Encounters.BossName(encounters.LastSpawnedBossModel),
                partnerModel,
                partnerModel != 0 ? Encounters.BossName(partnerModel) : null,
                encounters.LastSpawnedBossLevel,
                encounters.LastSpawnedBossSlot,
                Encounters.BossSlotCount);
        }

        ReadOnlySpan<LiveEnemy> liveEnemies = encounters.Live;
        if (_fieldEvents.TryGetMimicLiveEnemy(out var mimicEnemy))
        {
            _liveWithMimic.Clear();
            _liveWithMimic.AddRange(encounters.Live);
            _liveWithMimic.Add(mimicEnemy);
            liveEnemies = CollectionsMarshal.AsSpan(_liveWithMimic);
        }
        _spells!.Cast(game, frame, progression, liveEnemies, _activeTicks);
        int drainedEvents = game.DrainCombatEvents(_combatEventBuffer);
        var eventSpan = _combatEventBuffer.AsSpan(0, drainedEvents);
        foreach (var combatEvent in eventSpan)
        {
            if (combatEvent.Kind != CombatEventKind.Damaged)
            {
                _nativeDamage += Math.Max(0, combatEvent.Amount);
                _peakDealtHit = Math.Max(_peakDealtHit, combatEvent.Amount);
            }
            else if (combatEvent.PartySlot == 0)
                _peakIncomingHit = Math.Max(_peakIncomingHit, combatEvent.Amount);
        }
        if (frame.PartyMembers is { Length: > 0 } members)
            foreach (var member in members)
                if (member.Slot == 0)
                {
                    _leaderMaxHp = member.MaxHitPoints;
                    break;
                }
        _bossesDefeated = encounters.BossesDefeated;
        progression.BossesDefeated = encounters.BossesDefeated;
        _lastBossTtk = encounters.LastBossTtkTicks * TickSeconds;
        _averageBossTtk = _bossesDefeated > 0 ? encounters.TotalBossTtkTicks * TickSeconds / _bossesDefeated : 0;
        _runes.ProcessCombatEvents(game, frame, progression, liveEnemies, encounters.Deaths, eventSpan, _activeTicks, _log);
        _masteries.ProcessCombatEvents(game, frame, progression, liveEnemies, encounters.Deaths, eventSpan, _activeTicks, _log);
        _rolan.StepTick(game, frame, progression, liveEnemies, encounters.Deaths, eventSpan, encounters.Bosses, _activeTicks, TickSeconds, _spells, _log);
        SyncPartyMemberMods(game, frame);
        if (_activeTicks - _lastUnlockEvalTick >= TicksPerSecond)
        {
            _lastUnlockEvalTick = _activeTicks;
            EvaluateUnlocks(game);
        }
        if (_activeTicks % (60 * TicksPerSecond) == 0)
        {
            _log($"run sample active={_activeTicks / TicksPerSecond}s living={encounters.Alive} " +
                $"bosses={encounters.Bosses} allocated={encounters.Allocated} defeated={encounters.Defeated} " +
                $"level={progression.Level} party={Math.Max(1, frame.PartyCount)} " +
                $"casts={_spells.Casts} hits={_spells.Hits} refused={_spells.Refused} runeProcs={_runes.TotalProcs} masteryProcs={_masteries.TotalTriggers}");
        }
    }

    private bool AdvanceNpcShop(IGameBridge game, double seconds, ref HudCommand? command)
    {
        var shop = _shopSession.Shop;
        switch (_shopSession.Advance(seconds, shop == NpcShop.Rolan && _rolan.HasPendingRoll))
        {
            case ShopClockEvent.BeginGrace:
                command = null; // a pre-grace click cannot resolve a newly shown warning
                _rolanShopMessage = "DECIDE NOW  ·  Keep Old or Equip New within 10s.";
                _rolanShopMessageKind = 2;
                game.PlayUiSound(SfxXpPickup);
                break;
            case ShopClockEvent.CriticalSecond:
                if (command is null) game.PlayUiSound(SfxXpPickup);
                break;
            case ShopClockEvent.Expired:
                command = null;
                bool keptOld = shop == NpcShop.Rolan && _rolan.HasPendingRoll;
                string reason = keptOld ? "Time expired  ·  Kept the old roll." : $"{shop} visit ended  ·  Time expired.";
                if (shop == NpcShop.Sierokarte) CloseSierokarteShop(game);
                else if (shop == NpcShop.Historiath) CloseHistoriathShop(game);
                else if (shop == NpcShop.Rolan) CloseRolanShop(game); // EndVisit discards candidates; wallet unchanged
                game.PlayUiSound(SfxMenuClose);
                _log($"shop timeout npc={shop}: {reason}");
                SetBanner(reason, kind: keptOld ? 2 : 0);
                ReleasePause(game);
                _pauseAttempted = false;
                _phase = RunPhase.Combat;
                return true;
        }
        return false;
    }

    private void UpdateUpgrades(IGameBridge game, HudCommand? command, bool overlayUiAvailable, bool combatAllowed)
    {
        var progression = _progression!;
        bool nativeAllowed = _settings.UseNativeConfluxUi && game.CanUseNativeConfluxUi;
        bool anyUiAvailable = overlayUiAvailable || nativeAllowed;

        HudCommand? activeCommand = command;
        if (_usingNativeConfluxUi && game.TryPollNativeConfluxCommand(out var nativeCmd))
            activeCommand = nativeCmd;

        if (!anyUiAvailable)
        {
            _activeTreasure = null;
            _treasureQueue.Clear();
            CloseSierokarteShop(game);
            CloseHistoriathShop(game);
            CloseRolanShop(game);
            _wagerOpen = false;
            _activeWagerCeremony = null;
            _wagers?.DismissActiveAltar();
            RetireActiveWagerAltar(game);
            while (progression.PendingChoices > 0)
            {
                progression.BossesDefeated = _encounters?.BossesDefeated ?? _bossesDefeated;
                if (progression.Cards.Length == 0 && !progression.Offer())
                    break;
                if (progression.Select(0) && progression.LastGoldAward > 0)
                    _gold += ScaleRewardGold(progression.LastGoldAward);
            }
        }
        else
        {
            if (_runeShopOpen)
            {
                if (!overlayUiAvailable)
                {
                    CloseSierokarteShop(game);
                }
                else
                {
                    if (activeCommand is { } runeCmd && runeCmd.OfferId == _runeShopId)
                    {
                        if (runeCmd.Action == HudAction.CloseRuneShop)
                        {
                            game.PlayUiSound(SfxMenuClose);
                            CloseSierokarteShop(game);
                        }
                        else if (runeCmd.Action == HudAction.SelectRunePartySlot)
                        {
                            int maxMembers = Math.Clamp(Math.Max(game.Frame.PartyCount, game.Frame.PartyMembers?.Length ?? 1), 1, 4);
                            _selectedRunePartySlot = Math.Clamp(runeCmd.Choice, 0, maxMembers - 1);
                            game.PlayUiSound(SfxXpPickup);
                        }
                        else if (runeCmd.Action == HudAction.BuyRune)
                        {
                            if (_runes.TryPurchaseOffer(_selectedRunePartySlot, runeCmd.Choice, game, out var msg, out var kind))
                            {
                                _runRunesPurchased++;
                                _shopSession.CompletePurchase();
                                game.PlayUiSound(UiCue.Purchase);
                                SyncPartyMemberMods(game, game.Frame);
                                EvaluateUnlocks(game);
                                _log($"rune bought slot={_selectedRunePartySlot} offer={runeCmd.Choice}: {msg}");
                            }
                            else
                            {
                                game.PlayUiSound(SfxRefused);
                            }
                            _runeShopMessage = msg;
                            _runeShopMessageKind = kind;
                        }
                    }
                    if (_runeShopOpen)
                    {
                        _briefingOpen = false;
                        _phase = RunPhase.Upgrade;
                        if (!_pauseOwned && !_pauseAttempted && combatAllowed)
                        {
                            _pauseAttempted = true;
                            _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                            _pauseReleaseAttempts = 0;
                        }
                        return;
                    }
                }
            }

            if (_masteryShopOpen)
            {
                if (!overlayUiAvailable)
                {
                    CloseHistoriathShop(game);
                }
                else
                {
                    if (activeCommand is { } mCmd && mCmd.OfferId == _masteryShopId)
                    {
                        if (mCmd.Action == HudAction.CloseMasteryShop)
                        {
                            game.PlayUiSound(SfxMenuClose);
                            CloseHistoriathShop(game);
                        }
                        else if (mCmd.Action == HudAction.SelectMasteryPartySlot)
                        {
                            int maxMembers = Math.Clamp(Math.Max(game.Frame.PartyCount, game.Frame.PartyMembers?.Length ?? 1), 1, 4);
                            _selectedMasteryPartySlot = Math.Clamp(mCmd.Choice, 0, maxMembers - 1);
                            game.PlayUiSound(SfxXpPickup);
                        }
                        else if (mCmd.Action == HudAction.BuyMastery)
                        {
                            if (_masteries.TryPurchaseStyle(_selectedMasteryPartySlot, mCmd.Choice, game.Frame, game, out var msg, out var kind))
                            {
                                _shopSession.CompletePurchase();
                                game.PlayUiSound(UiCue.Learn);
                                SyncPartyMemberMods(game, game.Frame);
                                _log($"skill mastery learned slot={_selectedMasteryPartySlot} style={mCmd.Choice}: {msg}");
                            }
                            else
                            {
                                game.PlayUiSound(SfxRefused);
                            }
                            _masteryShopMessage = msg;
                            _masteryShopMessageKind = kind;
                        }
                    }
                    if (_masteryShopOpen)
                    {
                        _briefingOpen = false;
                        _phase = RunPhase.Upgrade;
                        if (!_pauseOwned && !_pauseAttempted && combatAllowed)
                        {
                            _pauseAttempted = true;
                            _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                            _pauseReleaseAttempts = 0;
                        }
                        return;
                    }
                }
            }

            if (_rolanShopOpen)
            {
                if (!overlayUiAvailable)
                {
                    CloseRolanShop(game);
                }
                else
                {
                    if (activeCommand is { } revealCmd && revealCmd.OfferId == _rolanShopId && _shopSession.Revealing)
                    {
                        if (revealCmd.Action == HudAction.SkipRolanRollReveal)
                            _shopSession.SkipRollReveal();
                        activeCommand = null; // skip must never also equip the candidate
                    }
                    if (_shopSession.InGrace && activeCommand?.Action is not (HudAction.RolanResolveSubstatRoll or HudAction.RolanResolveSpellModRoll))
                        activeCommand = null;
                    if (activeCommand is { } rCmd && rCmd.OfferId == _rolanShopId)
                    {
                        var voucher = EnsureTransmarvelVoucher(game);
                        bool phase2 = DifficultyCatalog.IsRolanPhase2Unlocked(_runSpec, _activeTicks, _duration);
                        bool changed = false;
                        string msg = _rolanShopMessage;
                        int kind = _rolanShopMessageKind;
                        switch (rCmd.Action)
                        {
                            case HudAction.RolanLeave:
                                game.PlayUiSound(SfxMenuClose);
                                CloseRolanShop(game);
                                break;
                            case HudAction.RolanPromoteEx:
                                changed = _rolan.TryPromoteEx(rCmd.Choice, progression, game, voucher.ItemId, out msg, out kind);
                                game.PlayUiSound(changed ? UiCue.Ascension : SfxRefused);
                                if (changed)
                                {
                                    SyncPartyMemberMods(game, game.Frame);
                                    _shopSession.CompletePurchase();
                                    _log($"rolan EX promoted passive={rCmd.Choice}: {msg}");
                                }
                                break;
                            case HudAction.RolanGoodwillRank:
                                changed = _rolan.TryClaimGoodwillRank(rCmd.Choice, progression, out msg, out kind);
                                game.PlayUiSound(changed ? UiCue.Purchase : SfxRefused);
                                break;
                            case HudAction.RolanToggleSubstatLock:
                                changed = _rolan.TryToggleSubstatLock(rCmd.Choice / RolanCatalog.SubstatSlotsPerPassive,
                                    rCmd.Choice % RolanCatalog.SubstatSlotsPerPassive, out msg, out kind);
                                game.PlayUiSound(changed ? UiCue.Toggle : SfxRefused);
                                break;
                            case HudAction.RolanRollSubstats:
                                changed = _rolan.TryRollSubstats(rCmd.Choice, phase2, progression, game, voucher.ItemId, _rolanRng!, out msg, out kind, SecondsUntilRolanPhase2Exact(_runSpec));
                                if (changed)
                                {
                                    _shopSession.CompletePurchase();
                                    _shopSession.BeginRollReveal(_rolan.PendingRollGrade);
                                }
                                else game.PlayUiSound(SfxRefused);
                                break;
                            case HudAction.RolanResolveSubstatRoll:
                                changed = _rolan.TryResolveSubstatRoll(rCmd.Choice != 0, out msg, out kind);
                                game.PlayUiSound(changed ? (rCmd.Choice != 0 ? UiCue.Equip : SfxMenuClose) : SfxRefused);
                                if (changed) SyncPartyMemberMods(game, game.Frame);
                                break;
                            case HudAction.RolanRollSpellMod:
                                changed = _rolan.TryRollSpellMod(rCmd.Choice, phase2, progression, game, voucher.ItemId, _rolanRng!, out msg, out kind, SecondsUntilRolanPhase2Exact(_runSpec));
                                if (changed)
                                {
                                    _shopSession.CompletePurchase();
                                    _shopSession.BeginRollReveal(_rolan.PendingRollGrade);
                                }
                                else game.PlayUiSound(SfxRefused);
                                break;
                            case HudAction.RolanResolveSpellModRoll:
                                changed = _rolan.TryResolveSpellModRoll(rCmd.Choice != 0, out msg, out kind);
                                game.PlayUiSound(changed ? (rCmd.Choice != 0 ? UiCue.Equip : SfxMenuClose) : SfxRefused);
                                break;
                        }
                        if (_shopSession.InGrace && changed && !_rolan.HasPendingRoll)
                        {
                            SetBanner(msg, kind);
                            _log($"rolan grace resolved: {msg}");
                            CloseRolanShop(game);
                        }
                        if (_rolanShopOpen)
                        {
                            _rolanShopMessage = msg;
                            _rolanShopMessageKind = kind;
                        }
                    }
                    while (_shopSession.TryTakeRevealCue(out var revealCue)) game.PlayUiSound(revealCue);
                    if (_rolanShopOpen)
                    {
                        _briefingOpen = false;
                        _phase = RunPhase.Upgrade;
                        if (!_pauseOwned && !_pauseAttempted && combatAllowed)
                        {
                            _pauseAttempted = true;
                            _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                            _pauseReleaseAttempts = 0;
                        }
                        return;
                    }
                }
            }

            if (_wagerOpen)
            {
                if (!overlayUiAvailable)
                {
                    _wagerOpen = false;
                    _wagers?.DismissActiveAltar();
                    RetireActiveWagerAltar(game);
                }
                else
                {
                    if (activeCommand is { } wagerCmd && wagerCmd.OfferId == _wagerOpenAltarId && _wagers is not null)
                    {
                        if (wagerCmd.Action == HudAction.DeclineWager)
                        {
                            _wagerOpen = false;
                            _wagers.DismissActiveAltar();
                            RetireActiveWagerAltar(game);
                            game.PlayUiSound(SfxMenuClose);
                            SetBanner("WAGER DECLINED", kind: 0);
                        }
                        else if (wagerCmd.Action == HudAction.AcceptWager)
                        {
                            long stake = WagerSystem.ComputeStake(_gold, progression.Rank(UpgradeId.Fortune), (int)MathF.Round(progression.Meta(MetaStat.GoldGain)));
                            if (stake >= WagerSystem.MinStake)
                            {
                                long goldBefore = _gold;
                                var outcome = _wagers.ResolveWager(stake);
                                RetireActiveWagerAltar(game);
                                _gold = Math.Max(0, _gold + outcome.NetGold);
                                _wagerOpen = false;
                                switch (outcome.Kind)
                                {
                                    case WagerResultKind.Win:
                                        if (!overlayUiAvailable)
                                            game.PlayUiSound(UiCue.RewardBig);
                                        SetBanner($"ALTAR WIN  ·  +{outcome.NetGold:N0} Gold (2.0×)!", kind: 3);
                                        break;
                                    case WagerResultKind.Push:
                                        if (!overlayUiAvailable)
                                            game.PlayUiSound(SfxMenuClose);
                                        SetBanner("ALTAR PUSH  ·  Stake returned", kind: 0);
                                        break;
                                    case WagerResultKind.Bust:
                                        if (!overlayUiAvailable)
                                            game.PlayUiSound(UiCue.Loss);
                                        _encounters?.TriggerCursedWave(WagerSystem.CursedWaveExtraMobs, _activeTicks + WagerSystem.CursedWaveDurationTicks);
                                        SetBanner($"ALTAR BUST  ·  -{outcome.Stake:N0} Gold, extra foes for 20s", kind: 1);
                                        break;
                                }
                                _log($"wager resolved kind={outcome.Kind} stake={outcome.Stake} net={outcome.NetGold} gold={_gold}");
                                if (overlayUiAvailable)
                                {
                                    // Neutral accept cue only: never spoil Win/Push/Bust before the wheel stops.
                                    game.PlayUiSound(SfxChestPickup);
                                    _wagerCeremonyId++;
                                    int visualSeed = unchecked(_wagerCeremonyId * 73856093 ^ _currentSeed * 19349663 ^ (int)(stake & 0x7FFFFFFF));
                                    _activeWagerCeremony = new WagerCeremony(
                                        CeremonyId: _wagerCeremonyId,
                                        AltarId: _wagerOpenAltarId,
                                        Outcome: outcome.Kind,
                                        Stake: outcome.Stake,
                                        Payout: outcome.Payout,
                                        NetGold: outcome.NetGold,
                                        GoldBefore: goldBefore,
                                        GoldAfter: _gold,
                                        SpawnCursedWave: outcome.SpawnCursedWave,
                                        CursedWaveSeconds: WagerSystem.CursedWaveDurationTicks / TicksPerSecond,
                                        CursedWaveExtraMobs: WagerSystem.CursedWaveExtraMobs,
                                        CelebrationKind: outcome.CelebrationKind,
                                        VisualSeed: visualSeed);
                                }
                                else
                                {
                                    _activeWagerCeremony = null;
                                }
                            }
                            else
                            {
                                game.PlayUiSound(SfxRefused);
                            }
                        }
                    }
                    if (_wagerOpen)
                    {
                        _briefingOpen = false;
                        _phase = RunPhase.Upgrade;
                        if (!_pauseOwned && !_pauseAttempted && combatAllowed)
                        {
                            _pauseAttempted = true;
                            _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                            _pauseReleaseAttempts = 0;
                        }
                        return;
                    }
                }
            }

            if (!overlayUiAvailable)
            {
                _activeWagerCeremony = null;
            }
            else if (_activeWagerCeremony is { } activeCeremony)
            {
                if (activeCommand is { Action: HudAction.DismissWagerCeremony } dismissWager &&
                    dismissWager.OfferId == activeCeremony.CeremonyId)
                {
                    _activeWagerCeremony = null;
                    game.PlayUiSound(SfxMenuClose);
                    switch (activeCeremony.Outcome)
                    {
                        case WagerResultKind.Win:
                            SetBanner($"ALTAR WIN  ·  +{activeCeremony.NetGold:N0} Gold (2.0×)!", kind: 3);
                            break;
                        case WagerResultKind.Push:
                            SetBanner("ALTAR PUSH  ·  Stake returned", kind: 0);
                            break;
                        case WagerResultKind.Bust:
                            SetBanner($"ALTAR BUST  ·  -{activeCeremony.Stake:N0} Gold, extra foes for {activeCeremony.CursedWaveSeconds}s", kind: 1);
                            break;
                    }
                }
                if (_activeWagerCeremony is not null)
                {
                    _briefingOpen = false;
                    _phase = RunPhase.Upgrade;
                    if (!_pauseOwned && !_pauseAttempted && combatAllowed)
                    {
                        _pauseAttempted = true;
                        _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                        _pauseReleaseAttempts = 0;
                    }
                    return;
                }
            }

            if (_activeTreasure is not null && activeCommand is { Action: HudAction.DismissTreasure } dismiss &&
                dismiss.OfferId == _activeTreasure.CeremonyId)
            {
                _activeTreasure = null;
                game.PlayUiSound(UiCue.Confirm);
            }
            if (_activeTreasure is null && _treasureQueue.Count > 0 && progression.Cards.Length == 0 &&
                overlayUiAvailable && (combatAllowed || _pauseOwned))
            {
                _activeTreasure = _treasureQueue.Dequeue();
                _briefingOpen = false;
            }
            if (!overlayUiAvailable)
            {
                _activeTreasure = null;
                _treasureQueue.Clear();
            }
            if (_activeTreasure is not null)
            {
                _briefingOpen = false;
                _phase = RunPhase.Upgrade;
                if (!_pauseOwned && !_pauseAttempted && combatAllowed)
                {
                    _pauseAttempted = true;
                    _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                    _pauseReleaseAttempts = 0;
                }
                return;
            }
            if (progression.Cards.Length > 0)
            {
                if (!overlayUiAvailable || _usingNativeConfluxUi)
                    _briefingOpen = false;
                else if (activeCommand is { Action: HudAction.ToggleBriefing })
                {
                    _briefingOpen = !_briefingOpen;
                    game.PlayUiSound(_briefingOpen ? SfxLevelUp : SfxMenuClose);
                }
            }
            if (progression.Cards.Length > 0 && !_briefingOpen && activeCommand is { } request && request.OfferId == _offerId)
            {
                var chosenCard = request.Action == HudAction.Select && (uint)request.Choice < (uint)progression.Cards.Length
                    ? progression.Cards[request.Choice]
                    : null;
                if (request.Action == HudAction.Select && progression.Select(request.Choice))
                {
                    game.PlayUiSound(chosenCard is { IsEvolution: true } ? UiCue.Evolution : UiCue.Equip);
                    if (progression.LastGoldAward > 0)
                    {
                        long bountyGold = ScaleRewardGold(progression.LastGoldAward);
                        _gold += bountyGold;
                        SetBanner($"SKYFARER'S BOUNTY  ·  +{bountyGold:N0} Gold", kind: 2);
                    }
                    else if (chosenCard is { IsEvolution: true })
                    {
                        _log($"evolution acquired: {chosenCard.Title}");
                        SetBanner($"EVOLUTION UNLOCKED  ·  {chosenCard.Title}!", kind: 3);
                    }
                    CloseNativeConflux(game);
                }
                else if (request.Action == HudAction.Reroll && progression.Offer(reroll: true))
                {
                    _offerId++; // the overlay already confirmed the click
                    CloseNativeConflux(game);
                }
            }
        }

        if (anyUiAvailable && progression.PendingChoices > 0 && progression.Cards.Length == 0 &&
            (combatAllowed || _pauseOwned) && progression.Offer())
        {
            _offerId++;
            _briefingOpen = false;
        }

        if (progression.Cards.Length == 0)
        {
            CloseNativeConflux(game);
            // Native Conflux can show draft cards, never the F4 briefing. Do not retain
            // a logical or native pause for a panel the player can no longer close.
            if (!overlayUiAvailable)
                _briefingOpen = false;
            else if (activeCommand is { Action: HudAction.ToggleBriefing })
            {
                _briefingOpen = !_briefingOpen;
                game.PlayUiSound(_briefingOpen ? SfxLevelUp : SfxMenuClose);
            }
            if (_briefingOpen)
            {
                _phase = RunPhase.Combat;
                if (!_pauseOwned && !_pauseAttempted && combatAllowed)
                {
                    _pauseAttempted = true;
                    _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                    _pauseReleaseAttempts = 0;
                }
                return;
            }
            ReleasePause(game);
            _pauseAttempted = false;
            _phase = RunPhase.Combat;
            return;
        }
        if (!overlayUiAvailable || _usingNativeConfluxUi)
            _briefingOpen = false;

        _phase = RunPhase.Upgrade;
        if (!_pauseOwned && !_pauseAttempted && combatAllowed)
        {
            _pauseAttempted = true;
            _pauseOwned = game.CanPause && game.SetUpgradePause(true);
            _pauseReleaseAttempts = 0;
            if (!_pauseOwned)
                _log("upgrade menu opened while combat remains active");
        }

        if (nativeAllowed && _nativeConfluxAttemptedOfferId != _offerId)
        {
            _nativeConfluxAttemptedOfferId = _offerId;
            if (_usingNativeConfluxUi)
                game.CloseNativeConfluxOffer();
            if (game.TryOpenNativeConfluxOffer(_offerId, progression.Cards, progression.Rerolls))
            {
                _usingNativeConfluxUi = true;
                _nativeConfluxOfferId = _offerId;
            }
            else
            {
                _usingNativeConfluxUi = false;
                _nativeConfluxOfferId = 0;
                if (!overlayUiAvailable)
                {
                    progression.Select(0);
                    ReleasePause(game);
                    _pauseAttempted = false;
                    _phase = RunPhase.Combat;
                }
            }
        }
    }

    private void CloseNativeConflux(IGameBridge game)
    {
        if (!_usingNativeConfluxUi)
            return;
        _usingNativeConfluxUi = false;
        _briefingOpen = false;
        _nativeConfluxOfferId = 0;
        game.CloseNativeConfluxOffer();
    }

    private void RetireActiveWagerAltar(IGameBridge game)
    {
        if (_activeWagerAltarPropId > 0)
        {
            game.RetireWagerAltar(_activeWagerAltarPropId);
            _activeWagerAltarPropId = 0;
        }
    }

    private void Finish(IGameBridge game, RunPhase outcome)
    {
        // Give the stock quest timer back its authored limit before any native clear records the remaining time.
        game.SyncQuestClock(null);
        game.SetDifficultyModifiers(1f, 1f, 0);
        // Release stage BGM override immediately so Victory / Defeat / Abandon fanfares are never redirected.
        game.SetStageBgmOverride(null);
        _stageMusic.Reset();
        _stageMusicStarted = false;
        _nextMusicRetryWallTime = 0;
        CloseNativeConflux(game);
        CloseSierokarteShop(game);
        RetireActiveSierokarte(game);
        CloseHistoriathShop(game);
        RetireActiveHistoriath(game);
        CloseRolanShop(game);
        RetireActiveRolan(game);
        RetireActiveWagerAltar(game);
        _masteries.ClearAllNativeStatuses(game);
        _briefingOpen = false;
        _bossCutIn = null;
        _wagerOpen = false;
        _activeWagerCeremony = null;
        _activeTreasure = null;
        _treasureQueue.Clear();
        ReleasePause(game);
        var encounters = _encounters!;
        _previousDefeated = encounters.Defeated;
        long previousBestGold = _profile.BestRunGold;
        int mimicsSlain = _fieldEvents?.MimicsSlain ?? 0;
        int vaultsSpawned = _fieldEvents?.VaultsSpawned ?? 0;
        _fieldEvents?.Cleanup(game);
        encounters.Cleanup(game);
        _pickups?.Cleanup(game);
        _encounters = null;
        _pickups = null;
        _phase = outcome;
        _payouts.Earn(_runId, _gold);
        _payouts.Tick(_wallTime);
        if (outcome is RunPhase.Victory or RunPhase.Defeat)
        {
            int bossesDelta = Math.Max(0, _bossesDefeated - _runSyncedBosses);
            int victoryDelta = outcome == RunPhase.Victory && !_runSyncedVictory ? 1 : 0;
            if (_profile.TrySaveRunMeta(_progression!.ChestPity, mimicsSlain, _gold,
                bossesDefeatedAdded: bossesDelta, wagerWin: _wagers?.BestWin ?? 0, victoriesAdded: victoryDelta))
            {
                _runSyncedBosses = _bossesDefeated;
                if (victoryDelta > 0) _runSyncedVictory = true;
            }
        }
        EvaluateUnlocks(game, forcePersist: true, isVictory: outcome == RunPhase.Victory);
        if (outcome == RunPhase.Victory)
        {
            _profile.TryRecordDifficultyClear(_runDifficulty);
            var difficulty = _runSpec;
            _victorySummary = new RunHighlightSummary(
                Rank: RewardOdds.GradeRunRank(_runHyper ? (long)Math.Round(_gold / HyperMode.ExpectedGoldFractionOfNormal) : _gold),
                TotalGold: _gold,
                PreviousBestGold: previousBestGold,
                IsNewBestGold: _gold > previousBestGold && _gold > 0,
                PeakHit: _peakDealtHit,
                BiggestChestGold: _biggestChestGold,
                MimicsSlain: mimicsSlain,
                SupplyVaults: vaultsSpawned,
                FeversTriggered: _fever.FeverCount,
                ChestsOpened: _progression!.ChestsOpened,
                TripleChests: _progression.TripleChestsOpened,
                MegaChests: _progression.MegaChestsOpened,
                WagerNetGold: _wagers?.NetGold ?? 0,
                WagerWins: _wagers?.Wins ?? 0,
                WagerPushes: _wagers?.Pushes ?? 0,
                WagerBusts: _wagers?.Busts ?? 0,
                Difficulty: _runDifficulty,
                RewardsMultiplier: difficulty.RewardsMultiplier,
                Hyper: _runHyper);
            _victoryShownWallTime = _wallTime;
            _victoryDismissed = false;
        }

        _log($"run {outcome.ToString().ToLowerInvariant()} id={_runId:N} active={_activeTicks * TickSeconds:F1}s " +
            $"defeated={_previousDefeated} level={_progression!.Level} reward={_gold}");
        _payouts.Tick(_wallTime);
        _nextClearAttempt = _wallTime;
    }

    private void TryClear(IGameBridge game)
    {
        if (_clearAccepted || _clearAttempts >= RetryLimit || _wallTime < _nextClearAttempt)
            return;
        _clearAttempts++;
        _nextClearAttempt = _wallTime + 1;
        _clearAccepted = game.TryClear();
        if (_clearAccepted || _clearAttempts == RetryLimit)
            _log($"native quest clear accepted={_clearAccepted} attempts={_clearAttempts}");
    }

    public void Release(IGameBridge game)
    {
        _sandbox.Leave(game);
        LeaveScope(game);
        _payouts.CloseScan();
        _metaOpen = false;
    }

    private void AdvanceStageMusic(IGameBridge game, double seconds)
    {
        if (_phase is RunPhase.Inactive or RunPhase.Victory or RunPhase.Defeat or RunPhase.Abandoned)
            return;

        EnsureStageBgmStarted(game);
        if (!_stageMusicStarted || _stageMusicRng is not { } musicRng)
            return;

        if (_stageMusic.Advance(seconds, musicRng, track => TryPlayStageTrack(game, track, "rotation"), out var rotatedTrack) &&
            rotatedTrack is { } nextTrack)
        {
            game.SetStageBgmOverride(nextTrack.EventName);
            _nextMusicRetryWallTime = 0;
            _log($"stage bgm: rotated to {nextTrack.Title} ({nextTrack.EventName}, {nextTrack.DurationSeconds:0.0}s)");
        }
    }

    private bool TryPlayStageTrack(IGameBridge game, StageMusicTrack track, string reason)
    {
        if (_wallTime + 1e-9 < _nextMusicRetryWallTime)
            return false;
        _nextMusicRetryWallTime = _wallTime + 1.0;
        bool played;
        try { played = game.PlayStageBgm(track.EventName); }
        catch { played = false; }
        if (played)
            return true;

        if (_failedMusicLogged.Add(track.EventName))
            _log($"stage bgm: failed to play {track.Title} ({track.EventName}) on {reason}; keeping previous music and retrying every 1s");
        return false;
    }

    private void EnsureStageBgmStarted(IGameBridge game)
    {
        if (_stageMusicStarted || !_stageMusic.Active)
            return;
        var track = _stageMusic.Current;
        // Forgotten Sky is the quest's own native BGM, so arming the redirect override starts it on the next native post.
        if (track.Id.Equals(StageMusicCatalog.DefaultId, StringComparison.Ordinal))
        {
            game.SetStageBgmOverride(track.EventName);
            _stageMusicStarted = true;
            _nextMusicRetryWallTime = 0;
            _log($"stage bgm: started {track.Title} ({track.EventName}, {track.DurationSeconds:0.0}s; pool={_stageMusic.Pool.Count})");
            return;
        }
        if (!TryPlayStageTrack(game, track, "start"))
            return;
        game.SetStageBgmOverride(track.EventName);
        _stageMusicStarted = true;
        _nextMusicRetryWallTime = 0;
        _log($"stage bgm: started {track.Title} ({track.EventName}, {track.DurationSeconds:0.0}s; pool={_stageMusic.Pool.Count})");
    }

    private void LeaveScope(IGameBridge game, bool clearMusicPreview = true)
    {
        CloseNativeConflux(game);
        game.SetDifficultyModifiers(1f, 1f, 0);
        game.SetStageBgmOverride(null);
        _stageMusic.Reset();
        _stageMusicStarted = false;
        _nextMusicRetryWallTime = 0;
        if (clearMusicPreview && _musicPreviewingId is not null)
        {
            _musicPreviewingId = null;
            var f = game.Frame;
            if (!f.InQuest && !f.IsTraining)
                game.RestoreTownBgm();
        }
        if (_encounters is not null)
            Finish(game, RunPhase.Abandoned);
        if (_phase != RunPhase.Inactive)
        {
            _log($"run scope released id={_runId:N}");
            _phase = RunPhase.Inactive;
        }
        _activeTicks = 0;
        _gold = 0;
        _previousDefeated = 0;
        _bossesDefeated = 0;
        _runRunesPurchased = 0;
        _runSyncedKills = 0;
        _runSyncedBosses = 0;
        _runSyncedChests = 0;
        _runSyncedEvolutions = 0;
        _runSyncedRunes = 0;
        _runSyncedVictory = false;
        _progression = null;
        ReleasePause(game);
        _runHyper = false;
        _bossCutIn = null;
        _duration = _baseDuration;
        _runSpec = DifficultyCatalog.Get(QuestDifficulty.Standard, _runHyper);
    }

    private void ReleasePause(IGameBridge game)
    {
        if (!_pauseOwned || _pauseReleaseAttempts >= RetryLimit)
            return;
        if (game.SetUpgradePause(false))
        {
            _pauseOwned = false;
            _pauseReleaseAttempts = 0;
        }
        else if (++_pauseReleaseAttempts == RetryLimit)
            _log("native upgrade pause release was refused three times");
    }

    private void ReportDamageStatus(bool available)
    {
        if (_damageAvailable == available)
            return;
        _damageAvailable = available;
        _log(available ? "automatic spell damage available" : "automatic spell damage waiting for native capability and player stats");
    }

    private HudState Town(IGameBridge game, bool allowed, bool pickAllowed, HudCommand? command)
    {
        bool nativeOpen = game.TryConsumeNativeMenuOpen();
        if (pickAllowed && !_difficultySelectOpen && game.TryConsumeQuestCounterPrompt())
        {
            if (_musicPreviewingId is not null)
            {
                game.RestoreTownBgm();
                _musicPreviewingId = null;
            }
            _metaOpen = false;
            _metaOpenedFromNativeMenu = false;
            _profile.Refresh();
            SyncClaimableBadge();
            if (!DifficultyCatalog.IsUnlocked(_selectedDifficulty, _profile.HighestDifficultyUnlocked, _settings.EnforceUnlocks))
                _selectedDifficulty = QuestDifficulty.Standard;
            _difficultySelectOpen = true;
            _difficultyPromptId++;
            _difficultyFromQuestCounter = true;
            game.PlayUiSound(SfxLevelUp);
            _log("difficulty selector opened from the quest counter");
        }
        else if ((!allowed && !(pickAllowed && _difficultySelectOpen)) || command?.Action == HudAction.CloseMeta)
        {
            if (_musicPreviewingId is not null)
            {
                game.RestoreTownBgm();
                _musicPreviewingId = null;
            }
            if (_metaOpen && command?.Action == HudAction.CloseMeta)
                game.PlayUiSound(SfxMenuClose);
            _metaOpen = false;
            _metaOpenedFromNativeMenu = false;
            if (!pickAllowed)
            {
                if (_difficultySelectOpen)
                    _log($"difficulty selector dropped: town menus unavailable; keeping {_selectedDifficulty}");
                _difficultySelectOpen = false;
                _difficultyFromQuestCounter = false;
            }
        }
        else if (command?.Action == HudAction.OpenDifficultySelect)
        {
            if (_musicPreviewingId is not null)
            {
                game.RestoreTownBgm();
                _musicPreviewingId = null;
            }
            _metaOpen = false;
            _metaOpenedFromNativeMenu = false;
            _profile.Refresh();
            SyncClaimableBadge();
            if (!DifficultyCatalog.IsUnlocked(_selectedDifficulty, _profile.HighestDifficultyUnlocked, _settings.EnforceUnlocks))
                _selectedDifficulty = QuestDifficulty.Standard;
            _difficultySelectOpen = true;
            _difficultyFromQuestCounter = false;
            _difficultyPromptId++;
            game.PlayUiSound(SfxLevelUp);
        }
        else if (command?.Action == HudAction.ConfirmDifficulty)
        {
            if (_difficultySelectOpen)
            {
                int choice = command.Value.Choice;
                if ((uint)choice >= (uint)DifficultyCatalog.Count ||
                    !DifficultyCatalog.IsUnlocked((QuestDifficulty)choice, _profile.HighestDifficultyUnlocked, _settings.EnforceUnlocks))
                {
                    game.PlayUiSound(SfxRefused);
                }
                else
                {
                    _selectedDifficulty = (QuestDifficulty)choice;
                    _selectedHyper = command.Value.Hyper;
                    _difficultySelectOpen = false;
                    _difficultyFromQuestCounter = false;
                    game.PlayUiSound(UiCue.Confirm);
                    _log($"difficulty selected: {_selectedDifficulty} hyper={_selectedHyper}");
                }
            }
        }
        else if (command?.Action == HudAction.CancelDifficulty)
        {
            if (_difficultySelectOpen)
            {
                if (_difficultyFromQuestCounter)
                    game.CancelOrderedQuest();
                _difficultySelectOpen = false;
                _difficultyFromQuestCounter = false;
                game.PlayUiSound(UiCue.Cancel);
            }
        }
        else if (nativeOpen || command?.Action == HudAction.OpenMeta)
        {
            if (!_metaOpen)
            {
                game.PlayUiSound(SfxLevelUp);
                _metaOpenedFromNativeMenu = nativeOpen;
            }
            else if (nativeOpen)
            {
                _metaOpenedFromNativeMenu = true;
            }
            _difficultySelectOpen = false;
            _difficultyFromQuestCounter = false;
            _metaOpen = true;
            _metaMessage = "Permanent upgrades";
            _metaMessageKind = 0;
            _exchangeMessage = "Exchange banked Survivors Gold for Rupies, MSP, or materials.";
            _exchangeMessageKind = 0;
            _musicMessage = "Pick 1 track to loop all run, or multiple tracks to shuffle as each finishes.";
            _musicMessageKind = 0;
            _payouts.Tick(_wallTime, force: true);
            _profile.Refresh();
            SyncClaimableBadge();
            EvaluateUnlocks(game);
            SyncClaimableBadge();
            RefreshMetaCards();
            RefreshExchangeStock(game);
        }
        else if (_metaOpen && command is { Action: HudAction.ClaimUnlock } claimReq &&
                 (uint)claimReq.Choice < (uint)UnlockCatalog.All.Length)
        {
            var def = UnlockCatalog.All[claimReq.Choice];
            bool alreadyClaimed = false;
            bool claimedNow = _settings.EnforceUnlocks && _profile.TryClaimUnlock(def.Id, out alreadyClaimed);
            if (claimedNow)
            {
                SyncClaimableBadge();
                _metaMessage = $"{def.Title} unlocked · {def.RewardLabel}";
                _metaMessageKind = 1;
                _unlockToastQueue.Enqueue((def, UnlockToastKind.Claimed));
                if (_activeUnlockToast is null)
                    AdvanceUnlockToast();
                game.PlayUiSound(UiCue.Notice);
                RefreshMetaCards();
                _log($"unlock claimed id={def.Id} title=\"{def.Title}\" reward=\"{def.RewardLabel}\"");
            }
            else
            {
                game.PlayUiSound(SfxRefused);
                _metaMessage = alreadyClaimed ? $"{def.Title} is already unlocked" : "That reward is not ready to unlock";
                _metaMessageKind = alreadyClaimed ? 0 : 2;
            }
        }
        else if (_metaOpen && command is { Action: HudAction.ToggleStageMusic } toggleMusic &&
                 (uint)toggleMusic.Choice < (uint)StageMusicCatalog.All.Length)
        {
            var track = StageMusicCatalog.All[toggleMusic.Choice];
            if (_profile.TryToggleStageMusic(track.Id, out bool selected, out int count))
            {
                game.PlayUiSound(UiCue.Toggle);
                _musicMessage = selected
                    ? $"Added {track.Title} ({count} selected)."
                    : $"Removed {track.Title} ({count} selected).";
                _musicMessageKind = 1;
            }
            else
            {
                game.PlayUiSound(SfxRefused);
                _musicMessage = "Keep at least one track selected for stage music.";
                _musicMessageKind = 2;
            }
        }
        else if (_metaOpen && command is { Action: HudAction.SelectAllStageMusic })
        {
            if (_profile.TrySelectAllStageMusic())
            {
                game.PlayUiSound(UiCue.Toggle);
                _musicMessage = $"Selected all {StageMusicCatalog.All.Length} tracks for full-length shuffle rotation.";
                _musicMessageKind = 1;
            }
        }
        else if (_metaOpen && command is { Action: HudAction.ResetStageMusic })
        {
            if (_profile.TryResetStageMusic())
            {
                game.PlayUiSound(UiCue.Toggle);
                _musicMessage = $"Reset to {StageMusicCatalog.Default.Title} only.";
                _musicMessageKind = 1;
            }
        }
        else if (_metaOpen && command is { Action: HudAction.PreviewStageMusic } prevMusic &&
                 (uint)prevMusic.Choice < (uint)StageMusicCatalog.All.Length)
        {
            var track = StageMusicCatalog.All[prevMusic.Choice];
            if (string.Equals(_musicPreviewingId, track.Id, StringComparison.OrdinalIgnoreCase))
            {
                game.RestoreTownBgm();
                _musicPreviewingId = null;
                game.PlayUiSound(SfxMenuClose);
                _musicMessage = "Stopped preview and restored town music.";
                _musicMessageKind = 0;
            }
            else if (game.PlayStageBgm(track.EventName))
            {
                _musicPreviewingId = track.Id;
                game.PlayUiSound(UiCue.Confirm);
                _musicMessage = $"Previewing {track.Title} ({StageMusicCatalog.FormatDuration(track.DurationSeconds)}).";
                _musicMessageKind = 1;
            }
            else
            {
                game.PlayUiSound(SfxRefused);
                _musicMessage = "Live audio preview is only available in Folca or Seedhollow.";
                _musicMessageKind = 2;
            }
        }
        else if (_metaOpen && command is { Action: HudAction.StopStageMusicPreview })
        {
            if (_musicPreviewingId is not null)
            {
                game.RestoreTownBgm();
                _musicPreviewingId = null;
                game.PlayUiSound(SfxMenuClose);
                _musicMessage = "Stopped preview and restored town music.";
                _musicMessageKind = 0;
            }
        }
        else if (_metaOpen && command is { Action: HudAction.ExchangeBuy } exReq)
        {
            HandleExchangePurchase(game, exReq.ItemId, exReq.Quantity);
        }
        else if (_metaOpen && command is { Action: HudAction.Select } request && request.OfferId == _offerId &&
                 (uint)request.Choice < (uint)MetaCatalog.All.Length)
        {
            var def = MetaCatalog.All[request.Choice];
            int before = _profile.Snapshot.Rank(def.Id);
            string? lockCond = UnlockCatalog.GetMetaLockCondition(def.Id, _profile.UnlockedIds, _settings.EnforceUnlocks);
            if (lockCond is not null)
            {
                game.PlayUiSound(SfxRefused);
                _metaMessage = $"Locked · {lockCond}";
                _metaMessageKind = 2;
            }
            else if (_profile.TryPurchase(def.Id))
            {
                game.PlayUiSound(UiCue.Purchase);
                _metaMessage = $"{def.Title} raised to Rank {_profile.Snapshot.Rank(def.Id)}";
                _metaMessageKind = 1;
                EvaluateUnlocks(game);
            }
            else
            {
                game.PlayUiSound(SfxRefused);
                _metaMessage = before >= def.MaxRank ? $"{def.Title} is already at its maximum rank"
                    : _profile.Snapshot.Currency < def.Price(before) ? "Not enough banked gold"
                    : "Upgrade unavailable";
                _metaMessageKind = 2;
            }
            RefreshMetaCards();
        }
        var frame = game.Frame;
        int townVouchers = ReadNativeVouchers(game, out bool hasTownVouchers);
        return new HudState(
            // The overlay draws and takes input only for a visible state, and the difficulty selector is a menu of its own.
            Visible: _metaOpen || _difficultySelectOpen,
            Status: _metaOpen ? WithPayoutStatus(_metaMessage) : string.Empty,
            Payout: _payouts.State,
            ActiveSeconds: 0,
            DurationSeconds: _duration,
            Level: 0,
            Experience: 0,
            NextLevelExperience: 0,
            Enemies: 0,
            Bosses: 0,
            PartyCount: 1,
            Gold: 0,
            BankedGold: _profile.Snapshot.Currency,
            OfferId: _offerId,
            Rerolls: 0,
            Cards: _metaOpen ? _metaCards : [],
            Markers: [],
            AttackSlots: [],
            PassiveSlots: [],
            UsingNativeConfluxUi: false,
            ShopEntries: _metaOpen ? _shopEntries : [],
            ShopMessageKind: _metaOpen ? _metaMessageKind : 0,
            NativeRupies: frame.NativeRupies,
            HasNativeRupies: frame.HasNativeRupies,
            CompletedRuns: _profile.CompletedRunCount,
            TownName: string.IsNullOrEmpty(frame.LocationName) ? "Folca" : frame.LocationName,
            NativeMsp: frame.NativeMsp,
            HasNativeMsp: frame.HasNativeMsp,
            ExchangeShop: _metaOpen ? new ExchangeShopState(_exchangeOffers, _exchangeMessage, _exchangeMessageKind, frame.HasNativeRupies || frame.HasNativeMsp) : null,
            Trophies: new TrophySummary(
                _profile.CompletedRunCount,
                _profile.TotalBossesDefeated,
                _profile.TotalMimicKills,
                _profile.BestRunGold,
                _profile.BestWagerWin,
                _profile.ChestPity.Dry3,
                RewardOdds.HardPity3,
                _profile.ChestPity.Dry5,
                RewardOdds.HardPity5),
            NativeVouchers: townVouchers,
            HasNativeVouchers: hasTownVouchers,
            Unlocks: _metaOpen ? UnlockCatalog.BuildSummary(_profile.UnlockStats, _profile.UnlockedIds, _profile.ClaimableIds, _settings.EnforceUnlocks) : null,
            UnlockToast: _activeUnlockToast,
            StageMusic: _metaOpen ? new StageMusicState(_profile.StageMusicIds, _musicPreviewingId, _musicMessage, _musicMessageKind, game.StageBgmReady) : null,
            ActiveDifficultySelect: _difficultySelectOpen
                ? new DifficultySelectState(
                    _difficultyPromptId,
                    _selectedDifficulty,
                    _profile.HighestDifficultyUnlocked,
                    _profile.HighestDifficultyCleared,
                    _settings.EnforceUnlocks,
                    _difficultyFromQuestCounter,
                    _selectedHyper)
                : null,
            ActiveDifficulty: _phase == RunPhase.Inactive ? _selectedDifficulty : _runDifficulty,
            HyperMode: _selectedHyper,
            MetaOpenedFromNativeMenu: _metaOpen && _metaOpenedFromNativeMenu);
    }

    private ExchangeCatalogItem[] EnsureExchangeCatalog(IGameBridge game) =>
        _exchangeCatalog ??= ExchangeCatalog.Load(game.GameDirectory, _log);

    private ExchangeCatalogItem EnsureTransmarvelVoucher(IGameBridge game)
    {
        // Never trigger a synchronous 13.7 MB data.i + text.msg parse on the quest-entry frame just to read the
        // verified Transmarvel Voucher ID (0x58fc9b99). Use the loaded Exchange catalog if already present in town.
        _ = game;
        if (_exchangeCatalog is not null)
            return _voucherItem = ExchangeCatalog.ResolveTransmarvelVoucher(_exchangeCatalog);
        return _voucherItem ??= ExchangeCatalog.ResolveTransmarvelVoucher(null);
    }

    private int ReadNativeVouchers(IGameBridge game, out bool hasReal)
    {
        var voucher = EnsureTransmarvelVoucher(game);
        if (game.TryGetNativeItemStock(voucher.ItemId, out int owned, out int maxCount) && maxCount > 0)
        {
            hasReal = true;
            return Math.Max(0, owned);
        }
        hasReal = false;
        return 0;
    }

    private void RefreshExchangeStock(IGameBridge game)
    {
        var catalog = EnsureExchangeCatalog(game);
        var offers = new ExchangeOfferView[catalog.Length];
        long rupies = game.GetNativeRupies();
        long msp = game.GetNativeMsp();
        for (int i = 0; i < catalog.Length; i++)
        {
            var item = catalog[i];
            long owned = 0;
            long maxStock = item.DefaultMaxStock;
            switch (item.Kind)
            {
                case ExchangeKind.Rupies:
                    owned = rupies;
                    break;
                case ExchangeKind.Msp:
                    owned = msp;
                    break;
                default:
                    if (game.TryGetNativeItemStock(item.ItemId, out int cur, out int cap))
                    {
                        owned = cur;
                        maxStock = cap;
                    }
                    break;
            }
            offers[i] = new ExchangeOfferView(item, owned, maxStock);
        }
        _exchangeOffers = offers;
    }

    private void HandleExchangePurchase(IGameBridge game, uint itemId, int quantity)
    {
        var catalog = EnsureExchangeCatalog(game);
        int idx = Array.FindIndex(catalog, x => x.ItemId == itemId);
        if (idx < 0 || quantity < 1)
        {
            game.PlayUiSound(SfxRefused);
            _exchangeMessage = "Selected exchange item is unavailable.";
            _exchangeMessageKind = 2;
            return;
        }
        if (_exchangeOffers.Length != catalog.Length)
            RefreshExchangeStock(game);

        var item = catalog[idx];
        long totalCost;
        try { totalCost = checked((long)item.GoldCostPerUnit * quantity); }
        catch (OverflowException)
        {
            game.PlayUiSound(SfxRefused);
            _exchangeMessage = "Requested quantity exceeds maximum gold limit.";
            _exchangeMessageKind = 2;
            return;
        }

        if (_profile.Snapshot.Currency < totalCost)
        {
            game.PlayUiSound(SfxRefused);
            _exchangeMessage = $"Need {totalCost - _profile.Snapshot.Currency:N0} more banked Gold.";
            _exchangeMessageKind = 2;
            return;
        }

        long newOwned = 0;
        long maxStock = item.DefaultMaxStock;
        switch (item.Kind)
        {
            case ExchangeKind.Rupies:
            {
                long cur = game.GetNativeRupies();
                long yield;
                try { yield = checked((long)item.YieldPerUnit * quantity); }
                catch (OverflowException) { yield = long.MaxValue; }
                if (yield > int.MaxValue || cur + yield > maxStock)
                {
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "Rupie wallet cannot hold that much more.";
                    _exchangeMessageKind = 2;
                    return;
                }
                if (!_profile.TrySpendCurrency(totalCost))
                {
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "Not enough banked Gold.";
                    _exchangeMessageKind = 2;
                    return;
                }
                if (!game.TryGrantNativeRupies((int)yield, out newOwned))
                {
                    _profile.TryRefundCurrency(totalCost);
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "Rupie wallet unavailable; Gold refunded.";
                    _exchangeMessageKind = 2;
                    return;
                }
                _exchangeOffers[idx] = new ExchangeOfferView(item, newOwned, maxStock);
                _exchangeMessage = $"Exchanged +{yield:N0} Rupies (-{totalCost:N0} Gold)";
                break;
            }
            case ExchangeKind.Msp:
            {
                long cur = game.GetNativeMsp();
                long yield;
                try { yield = checked((long)item.YieldPerUnit * quantity); }
                catch (OverflowException) { yield = long.MaxValue; }
                if (yield > int.MaxValue || cur + yield > maxStock)
                {
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "MSP wallet cannot hold that much more.";
                    _exchangeMessageKind = 2;
                    return;
                }
                if (!_profile.TrySpendCurrency(totalCost))
                {
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "Not enough banked Gold.";
                    _exchangeMessageKind = 2;
                    return;
                }
                if (!game.TryGrantNativeMsp((int)yield, out newOwned))
                {
                    _profile.TryRefundCurrency(totalCost);
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "MSP wallet unavailable; Gold refunded.";
                    _exchangeMessageKind = 2;
                    return;
                }
                _exchangeOffers[idx] = new ExchangeOfferView(item, newOwned, maxStock);
                _exchangeMessage = $"Exchanged +{yield:N0} MSP (-{totalCost:N0} Gold)";
                break;
            }
            default:
            {
                if (!game.TryGetNativeItemStock(item.ItemId, out int cur, out int cap) || cap <= 0)
                {
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "Load into Folca / Seedhollow to exchange materials.";
                    _exchangeMessageKind = 2;
                    return;
                }
                maxStock = cap;
                int bundleSize = Math.Max(1, item.YieldPerUnit);
                long totalYield;
                try { totalYield = checked((long)bundleSize * quantity); }
                catch (OverflowException) { totalYield = long.MaxValue; }
                if (totalYield > int.MaxValue || cur + totalYield > cap)
                {
                    int roomBundles = Math.Max(0, (cap - cur) / bundleSize);
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = bundleSize > 1
                        ? (roomBundles == 0
                            ? $"{item.Name} cannot fit another bundle (cap {cap:N0})."
                            : $"Inventory can only hold {roomBundles:N0} more bundle(s) of {item.Name}.")
                        : (roomBundles == 0
                            ? $"{item.Name} is at inventory cap ({cap:N0})."
                            : $"Inventory can only hold {roomBundles:N0} more {item.Name}.");
                    _exchangeMessageKind = 2;
                    return;
                }
                if (!_profile.TrySpendCurrency(totalCost))
                {
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = "Not enough banked Gold.";
                    _exchangeMessageKind = 2;
                    return;
                }
                if (!game.TryGrantNativeItem(item.ItemId, (int)totalYield, out int grantedOwned, out int grantedCap))
                {
                    _profile.TryRefundCurrency(totalCost);
                    game.PlayUiSound(SfxRefused);
                    _exchangeMessage = $"Could not grant {item.Name}; Gold refunded.";
                    _exchangeMessageKind = 2;
                    return;
                }
                newOwned = grantedOwned;
                maxStock = grantedCap;
                _exchangeOffers[idx] = new ExchangeOfferView(item, newOwned, maxStock);
                _exchangeMessage = bundleSize > 1
                    ? $"Exchanged {quantity}x {item.Name} (+{totalYield:N0}, -{totalCost:N0} Gold)"
                    : $"Exchanged {quantity}x {item.Name} (-{totalCost:N0} Gold)";
                break;
            }
        }

        _exchangeMessageKind = 1;
        game.PlayUiSound(UiCue.Purchase);
        RefreshMetaCards();
        _log($"exchange: {quantity}x {item.Name} (id=0x{item.ItemId:x}) cost={totalCost} goldLeft={_profile.Snapshot.Currency} owned={newOwned}");
    }

    private void RefreshMetaCards()
    {
        var bank = _profile.Snapshot;
        _offerId++;
        var catalog = MetaCatalog.All;
        _metaCards = new UpgradeCard[catalog.Length];
        _shopEntries = new ShopEntry[catalog.Length];
        for (int i = 0; i < catalog.Length; i++)
        {
            var def = catalog[i];
            int rank = Math.Clamp(bank.Rank(def.Id), 0, def.MaxRank);
            bool maxed = rank >= def.MaxRank;
            long price = maxed ? 0 : def.Price(rank);
            var effects = new ShopEffectLine[def.Effects.Length];
            for (int e = 0; e < def.Effects.Length; e++)
            {
                var (label, current) = MetaCatalog.Describe(def.Effects[e], rank);
                var (_, next) = MetaCatalog.Describe(def.Effects[e], Math.Min(rank + 1, def.MaxRank));
                effects[e] = new ShopEffectLine(label, rank == 0 ? "None" : current, maxed ? current : next);
            }
            long costToMax = 0;
            for (int r = rank; r < def.MaxRank; r++) costToMax += def.Price(r);
            string? lockCond = UnlockCatalog.GetMetaLockCondition(def.Id, _profile.UnlockedIds, _settings.EnforceUnlocks);
            bool locked = lockCond is not null;
            _shopEntries[i] = new ShopEntry(i, def.Id, def.Title, def.Category, def.IconKey, def.Summary, rank, def.MaxRank,
                price, !locked && !maxed && bank.Currency >= price, effects)
            {
                MaxTotals = def.Effects.Select(e => MetaCatalog.Describe(e, def.MaxRank)).ToArray(),
                CostToMax = costToMax,
                Locked = locked,
                UnlockCondition = lockCond,
            };
            string cost = maxed ? "Maximum rank." : $"Cost {price:N0} gold.";
            _metaCards[i] = new UpgradeCard(def.Title, $"{MetaCatalog.PerRankText(def)} per rank. {cost}", rank, "Meta",
                IsEvolution: false, MaxRank: def.MaxRank);
        }
    }

    private HudState Snapshot(IGameBridge game, GameFrame frame)
    {
        var progression = _progression;
        _markers.Clear();
        if (frame.Ready && _encounters is not null)
        {
            _pickups!.AppendMarkers(game, _markers, _activeTicks);
            _spells!.AppendMarkers(game, _markers, _activeTicks);
            _runes.AppendMarkers(game, _markers, _activeTicks);
            _masteries.AppendMarkers(game, _markers, _activeTicks);
            if (_sieroExpiresTick > _activeTicks && !_runeShopOpen)
            {
                var pos = _sieroMerchantId != 0 && game.TryGetSierokartePosition(_sieroMerchantId, out var liveSiero)
                    ? liveSiero
                    : _sieroPosition;
                if (game.TryProject(pos + new Vector3(0f, 1.9f, 0f), out var norm))
                {
                    float remFrac = Math.Clamp((_sieroExpiresTick - _activeTicks) / (float)MerchantStayTicks, 0f, 1f);
                    _markers.Add(new HudMarker(norm, MarkerKind.Sierokarte, remFrac));
                }
            }
            if (_historiathExpiresTick > _activeTicks && !_masteryShopOpen)
            {
                var pos = _historiathMerchantId != 0 && game.TryGetHistoriathPosition(_historiathMerchantId, out var liveHist)
                    ? liveHist
                    : _historiathPosition;
                if (game.TryProject(pos + new Vector3(0f, 2.0f, 0f), out var norm))
                {
                    float remFrac = Math.Clamp((_historiathExpiresTick - _activeTicks) / (float)MerchantStayTicks, 0f, 1f);
                    _markers.Add(new HudMarker(norm, MarkerKind.Historiath, remFrac));
                }
            }
            if (_rolanExpiresTick > _activeTicks && !_rolanShopOpen)
            {
                var pos = _rolanBeaconId != 0 && game.TryGetRolanPosition(_rolanBeaconId, out var liveRolan)
                    ? liveRolan
                    : _rolanPosition;
                if (game.TryProject(pos + new Vector3(0f, 2.2f, 0f), out var norm))
                {
                    float remFrac = Math.Clamp((_rolanExpiresTick - _activeTicks) / (float)MerchantStayTicks, 0f, 1f);
                    _markers.Add(new HudMarker(norm, MarkerKind.Rolan, remFrac));
                }
            }
            if (_fieldEvents is { MimicPresent: true } &&
                game.TryProject(_fieldEvents.MimicPosition + new Vector3(0f, 1.6f, 0f), out var mimicNorm))
            {
                float remFrac = Math.Clamp(_fieldEvents.MimicRemainingSeconds(_activeTicks) / 18f, 0f, 1f);
                _markers.Add(new HudMarker(mimicNorm, MarkerKind.GoldenMimic, remFrac));
            }
            if (_wagers is { AltarPresent: true } && !_wagerOpen && _activeWagerCeremony is null &&
                game.TryProject(_wagers.AltarPosition + new Vector3(0f, 1.6f, 0f), out var altarNorm))
            {
                float remFrac = Math.Clamp(_wagers.AltarRemainingSeconds(_activeTicks) / 25f, 0f, 1f);
                _markers.Add(new HudMarker(altarNorm, MarkerKind.WagerAltar, remFrac));
            }
        }
        string status = _phase switch
        {
            RunPhase.Loading => "Loading the Forgotten Sky",
            RunPhase.Staging => $"Get ready · {Math.Ceiling(StagingSeconds - _stageElapsed - 1e-9)}s",
            RunPhase.Upgrade => _pauseOwned ? "Choose an upgrade" : "Choose an upgrade · Combat active",
            RunPhase.Victory when !_clearAccepted && _clearAttempts >= RetryLimit => "Survived · Native clear unavailable",
            RunPhase.Victory => "Survived",
            RunPhase.Defeat => "Defeated",
            RunPhase.Abandoned => "Run ended",
            _ when _briefingOpen => "Briefing",
            _ when !game.CanDamage => "Combat · Manual attacks",
            _ when frame.PlayerAttack <= 0 => "Combat · Waiting for player stats",
            _ => "Combat"
        };
        if (_phase is RunPhase.Victory or RunPhase.Defeat or RunPhase.Abandoned)
            status = WithPayoutStatus(status);

        if (frame.Ready && _phase is RunPhase.Staging or RunPhase.Combat or RunPhase.Upgrade)
            game.SyncQuestClock(Math.Max(0, _duration - _activeTicks * TickSeconds));
        else if (_phase is not (RunPhase.Staging or RunPhase.Combat or RunPhase.Upgrade))
            game.SyncQuestClock(null);

        bool bannerActive = !string.IsNullOrEmpty(_bannerText) && _activeTicks < _bannerExpiresTick;
        var partyStats = progression?.ComputePartyStats() ?? default;
        var buildStats = frame.Build.Attack > 0 || frame.PlayerAttack <= 0
            ? frame.Build
            : frame.Build with { Attack = frame.PlayerAttack };
        int waveLevel = Encounters.MobLevel(_activeTicks * PaceFactor);
        var diagnostics = new DiagnosticsSnapshot(
            Fps: 0f,
            FrameMeanMs: 0f,
            FrameP95Ms: 0,
            FrameP99Ms: 0,
            PrivateMiB: 0,
            WorkingMiB: 0,
            GpuLocalMiB: 0,
            TargetMobs: _encounters?.TargetMobsAt(_activeTicks) ?? 0,
            EnemyLimit: _enemyLimit,
            AllocatedActors: _encounters?.Allocated ?? 0,
            PendingSpawns: 0,
            TotalCreated: 0,
            TotalRetired: 0,
            RecycledMobs: _encounters?.Recycled ?? 0,
            EntityTableUsed: 0,
            EntityTableCapacity: 0,
            SpellCasts: _spells?.Casts ?? 0,
            SpellHits: _spells?.Hits ?? 0,
            SpellRefused: _spells?.Refused ?? 0,
            ActiveVfx: 0,
            PendingVfx: 0,
            WaveMobLevel: waveLevel,
            EnemyAtkMult: (float)Encounters.EnemyAttackScale(waveLevel),
            NetSyncNullGuards: 0,
            StrayPromoted: 0,
            StrayDeadCleaned: 0,
            RunSeed: _currentSeed,
            ActiveHooks: string.Empty);
        RewardHudState? rewards = null;
        if (_fieldEvents is { } fieldEvents && progression is not null)
        {
            var odds = progression.GetRewardOddsSnapshot();
            int vaultBaseKills = fieldEvents.TotalMobKills - fieldEvents.KillsTowardVault;
            rewards = new RewardHudState(
                FeverMeter: _fever.Meter,
                FeverActive: _fever.IsActive,
                FeverRemainingSeconds: _fever.RemainingSeconds,
                Dry3: odds.Dry3,
                Hard3: odds.Hard3,
                Dry5: odds.Dry5,
                Hard5: odds.Hard5,
                Nominal3Pct: odds.Nominal3Pct,
                Current3Pct: odds.Current3Pct,
                Nominal5Pct: odds.Nominal5Pct,
                Current5Pct: odds.Current5Pct,
                FinaleActive: _finaleTriggered,
                MimicPresent: fieldEvents.MimicPresent,
                MimicRemainingSeconds: fieldEvents.MimicPresent ? fieldEvents.MimicRemainingSeconds(_activeTicks) : 0f,
                MimicCutInId: fieldEvents.MimicCutInId,
                MimicsSlain: fieldEvents.MimicsSlain,
                SupplyVaults: fieldEvents.VaultsSpawned,
                VaultKillProgress: fieldEvents.KillsTowardVault,
                VaultKillTarget: fieldEvents.NextVaultKills > 0
                    ? Math.Max(1, fieldEvents.NextVaultKills - vaultBaseKills)
                    : 0,
                WagerAltarPresent: _wagers is { AltarPresent: true } && !_wagerOpen && _activeWagerCeremony is null,
                WagerAltarRemainingSeconds: _wagers is { AltarPresent: true } && !_wagerOpen && _activeWagerCeremony is null ? _wagers.AltarRemainingSeconds(_activeTicks) : 0f,
                WagerAttempts: _wagers?.Attempts ?? 0,
                WagerNetGold: _wagers?.NetGold ?? 0);
        }
        var voucherItem = EnsureTransmarvelVoucher(game);
        int nativeVouchers = ReadNativeVouchers(game, out bool hasNativeVouchers);
        var runDifficulty = _runSpec;
        bool rolanPhase2 = DifficultyCatalog.IsRolanPhase2Unlocked(runDifficulty, _activeTicks, _duration);
        double rolanPhase2Remaining = SecondsUntilRolanPhase2Exact(runDifficulty);
        float[] shieldFractions = _rolan.SnapshotShieldFractions(Math.Max(1, frame.PartyCount));
        return new HudState(
            Visible: true,
            Status: status,
            Payout: _phase is RunPhase.Victory or RunPhase.Defeat or RunPhase.Abandoned ? _payouts.State : EarnedGoldPayoutState.None,
            ActiveSeconds: _activeTicks * TickSeconds,
            DurationSeconds: _duration,
            Level: progression?.Level ?? 1,
            Experience: progression?.Experience ?? 0,
            NextLevelExperience: progression?.NextLevelExperience ?? 20,
            Enemies: _encounters?.Alive ?? 0,
            Bosses: _encounters?.Bosses ?? 0,
            PartyCount: Math.Max(1, frame.PartyCount),
            Gold: _gold,
            BankedGold: _profile.Snapshot.Currency,
            OfferId: _offerId,
            Rerolls: progression?.Rerolls ?? 0,
            Cards: _phase == RunPhase.Upgrade ? progression!.Cards : [],
            Markers: _markers.ToArray(),
            AttackSlots: progression is not null && _spells is not null ? _spells.AttackSlotSummaries(progression, _activeTicks) : [],
            PassiveSlots: progression?.PassiveSlotSummaries() ?? [],
            UsingNativeConfluxUi: _phase == RunPhase.Upgrade && _usingNativeConfluxUi,
            Banner: bannerActive ? _bannerText : string.Empty,
            BannerKind: bannerActive ? _bannerKind : 0,
            StatsSummary: progression?.FormatStatsSummary() ?? string.Empty,
            RerollAvailable: _phase == RunPhase.Upgrade && progression is { CanReroll: true },
            BriefingOpen: _briefingOpen && (_phase == RunPhase.Combat || (_phase == RunPhase.Upgrade && _activeTreasure is null && !_runeShopOpen && !_masteryShopOpen && !_rolanShopOpen && !_wagerOpen && _activeWagerCeremony is null && !_usingNativeConfluxUi)),
            Defeated: _encounters?.Defeated ?? _previousDefeated,
            BuildStats: buildStats,
            PartyStats: partyStats,
            SpellCooldownScale: progression?.Cooldown ?? 1f,
            SpellAreaScale: progression?.AreaScale ?? 1f,
            SpellBonusAmount: progression?.BonusAmount ?? 0,
            PickupRadius: progression?.PickupRadius ?? 3.5f,
            Luck: progression?.Luck ?? 1f,
            Diagnostics: diagnostics,
            ActiveTreasure: _activeTreasure,
            ActiveRuneShop: _runeShopOpen ? _runes.BuildShopState(_runeShopId, frame, _selectedRunePartySlot, _runeShopMessage, _runeShopMessageKind) with
                { ShopSessionRemainingSeconds = _shopSession.Remaining, ShopSessionTotalSeconds = _shopSession.Total } : null,
            PartyRunes: progression is not null ? _runes.BuildPartyViews(frame, _activeTicks) : null,
            SierokartePresent: _sieroExpiresTick > _activeTicks && !_runeShopOpen,
            SierokarteRemainingSeconds: _sieroExpiresTick > _activeTicks && !_runeShopOpen
                ? MathF.Max(0f, (_sieroExpiresTick - _activeTicks) * (float)TickSeconds)
                : 0f,
            SierokarteCutInId: _sieroCutInId,
            ActiveMasteryShop: _masteryShopOpen ? _masteries.BuildShopState(_masteryShopId, frame, _selectedMasteryPartySlot, _masteryShopMessage, _masteryShopMessageKind) with
                { ShopSessionRemainingSeconds = _shopSession.Remaining, ShopSessionTotalSeconds = _shopSession.Total } : null,
            PartyMasteries: progression is not null ? _masteries.BuildPartyViews(frame, _activeTicks) : null,
            HistoriathPresent: _historiathExpiresTick > _activeTicks && !_masteryShopOpen,
            HistoriathRemainingSeconds: _historiathExpiresTick > _activeTicks && !_masteryShopOpen
                ? MathF.Max(0f, (_historiathExpiresTick - _activeTicks) * (float)TickSeconds)
                : 0f,
            HistoriathCutInId: _historiathCutInId,
            NativeRupies: frame.NativeRupies,
            HasNativeRupies: frame.HasNativeRupies,
            NativeMsp: frame.NativeMsp,
            HasNativeMsp: frame.HasNativeMsp,
            CustomMasteryStatuses: progression is not null ? _masteries.BuildCustomMasteryStatuses(frame, _activeTicks) : null,
            Rewards: rewards,
            VictorySummary: _phase == RunPhase.Victory && !_victoryDismissed ? _victorySummary : null,
            ActiveWager: _wagerOpen && _wagers is not null && progression is not null
                ? new WagerModalState(
                    _wagerOpenAltarId,
                    WagerSystem.ComputeStake(_gold, progression.Rank(UpgradeId.Fortune), (int)MathF.Round(progression.Meta(MetaStat.GoldGain))),
                    _gold,
                    WagerSystem.WinChancePct,
                    WagerSystem.PushChancePct,
                    WagerSystem.BustChancePct,
                    WagerSystem.ExpectedMultiplier,
                    WagerSystem.CursedWaveDurationTicks / TicksPerSecond,
                    WagerSystem.CursedWaveExtraMobs,
                    WagerSystem.OpenGuardSeconds)
                : null,
            Trophies: null,
            ActiveWagerCeremony: _activeWagerCeremony,
            ActiveRolanShop: _rolanShopOpen && progression is not null
                ? _rolan.BuildShopState(
                    _rolanShopId,
                    progression,
                    nativeVouchers,
                    hasNativeVouchers,
                    voucherItem.ItemId,
                    voucherItem.SpriteName,
                    rolanPhase2,
                    rolanPhase2Remaining,
                    _rolanShopMessage,
                    _rolanShopMessageKind) with
                    {
                        ShopSessionRemainingSeconds = _shopSession.Remaining, ShopSessionTotalSeconds = _shopSession.Total,
                        ShopSessionResolutionGrace = _shopSession.InGrace, ShopRollRevealProgress = _shopSession.RevealProgress, ShopRollReveal = _shopSession.RevealPlan
                    }
                : null,
            RolanPresent: _rolanExpiresTick > _activeTicks && !_rolanShopOpen,
            RolanRemainingSeconds: _rolanExpiresTick > _activeTicks && !_rolanShopOpen
                ? MathF.Max(0f, (_rolanExpiresTick - _activeTicks) * (float)TickSeconds)
                : 0f,
            RolanCutInId: _rolanCutInId,
            NativeVouchers: nativeVouchers,
            HasNativeVouchers: hasNativeVouchers,
            PartyShieldFractions: shieldFractions,
            LeaderShieldFraction: shieldFractions.Length > 0 ? shieldFractions[0] : 0f,
            Unlocks: _phase is RunPhase.Victory or RunPhase.Defeat
                ? UnlockCatalog.BuildSummary(BuildLiveUnlockStats(_phase == RunPhase.Victory), _profile.UnlockedIds, _profile.ClaimableIds, _settings.EnforceUnlocks)
                : null,
            UnlockToast: _activeUnlockToast,
            ActiveDifficultySelect: null,
            ActiveDifficulty: _phase == RunPhase.Inactive ? _selectedDifficulty : _runDifficulty,
            NativeHudHidden: frame.NativeMenuOpen,
            HyperMode: _runHyper,
            BossIntervalSeconds: Encounters.BossIntervalSeconds / PaceFactor,
            MerchantStaySeconds: _runSpec.MerchantStaySeconds,
            BossCutIn: _bossCutIn);
    }

    private double SecondsUntilRolanPhase2Exact(DifficultySpec spec)
    {
        if (spec.IsHyper)
            return Math.Max(0.0, (DifficultyCatalog.RolanPhase2UnlockTick(spec, _duration) - _activeTicks) / (double)TicksPerSecond);
        if (spec.Id == QuestDifficulty.Standard)
            return RolanCatalog.Phase2RemainingSeconds(_activeTicks, _duration);
        return _duration >= 1800
            ? Math.Max(0.0, (spec.RolanPhase2UnlockElapsedSeconds * (long)TicksPerSecond - _activeTicks) / (double)TicksPerSecond)
            : Math.Max(0.0, (1800.0 - spec.RolanPhase2UnlockElapsedSeconds) / 1800.0 * _duration - _activeTicks / (double)TicksPerSecond);
    }

    private static string FormatClockSeconds(int totalSeconds) => $"{totalSeconds / 60}:{totalSeconds % 60:00}";

    internal static string FormatRolanPrePhase2Greeting(double secondsUntilUnlock) =>
        $"Raise a passive at max level to EX. Substats and augments open in {FormatClockSeconds(Math.Max(1, (int)Math.Ceiling(secondsUntilUnlock)))}.";

    private void StepSierokarte(IGameBridge game, GameFrame frame, Progression progression, bool upgradeUiAvailable)
    {
        if (_runeShopOpen || _masteryShopOpen || _rolanShopOpen) return;

        if (_sieroExpiresTick > 0)
        {
            if (_activeTicks >= _sieroExpiresTick)
            {
                RetireActiveSierokarte(game);
                SetBanner("SIEROKARTE DEPARTED  ·  She will return later with more Runes.", kind: 0);
                _log($"sierokarte expired active={_activeTicks / TicksPerSecond}s");
                return;
            }
            if (upgradeUiAvailable && _activeTreasure is null && _activeWagerCeremony is null && progression.Cards.Length == 0 && Encounters.ValidPosition(frame.PlayerPosition))
            {
                var pos = _sieroMerchantId != 0 && game.TryGetSierokartePosition(_sieroMerchantId, out var livePos)
                    ? livePos
                    : _sieroPosition;
                float dx = frame.PlayerPosition.X - pos.X;
                float dz = frame.PlayerPosition.Z - pos.Z;
                if (dx * dx + dz * dz <= SierokarteInteractRadius * SierokarteInteractRadius)
                {
                    _runeShopOpen = true;
                    _shopSession.Open(NpcShop.Sierokarte, _runes.FreeSandboxShop);
                    _runeShopId++;
                    _selectedRunePartySlot = 0;
                    _runeShopMessage = "Welcome to the Knickknack Shack! Install Runes on any party member.";
                    _runeShopMessageKind = 0;
                    var sieroDifficulty = _runSpec;
                    _runes.RollVisitShelf(_random!, Math.Max(1, frame.PartyCount),
                        sieroDifficulty.SierokarteBonusVisits, sieroDifficulty.SierokarteMaxPerItem);
                    game.PlayUiSound(SfxLevelUp);
                    _log($"sierokarte shop opened active={_activeTicks / TicksPerSecond}s rupies={frame.NativeRupies}");
                }
            }
            return;
        }

        // Every 2 minutes (1200 ticks), chance for Sierokarte to appear for 30 seconds (with 2-miss pity guarantee).
        int sieroIntervalTicks = _runSpec.SierokarteIntervalSeconds * TicksPerSecond;
        if (_activeTicks > 0 && sieroIntervalTicks > 0 && _activeTicks % sieroIntervalTicks == 0 &&
            _historiathExpiresTick <= _activeTicks &&
            _rolanExpiresTick <= _activeTicks &&
            _activeTicks + 10 * TicksPerSecond < _duration * TicksPerSecond &&
            Encounters.ValidPosition(frame.PlayerPosition))
        {
            int chance = (int)Math.Round(Math.Clamp(0.55f + 0.15f * Math.Max(0f, progression.Luck - 1f), 0.55f, 0.75f) * 1000f);
            bool spawn = _sieroMisses >= 2 || _random!.Next(1000) < chance;
            if (!spawn)
            {
                _sieroMisses++;
                _log($"sierokarte skipped at active={_activeTicks / TicksPerSecond}s misses={_sieroMisses}");
                return;
            }
            _sieroMisses = 0;
            _sieroPosition = PickTimedTreasurePosition(frame.PlayerPosition, 15f);
            _sieroMerchantId = game.HasPhysicalSierokarte ? game.SpawnSierokarte(_sieroPosition) : 0;
            if (_sieroMerchantId != 0 && game.TryGetSierokartePosition(_sieroMerchantId, out var placedPos))
                _sieroPosition = placedPos;
            _sieroExpiresTick = _activeTicks + MerchantStayTicks;
            _sieroCutInId++;
            PlayEventCue(game);
            SetBanner($"SIEROKARTE APPEARED  ·  Approach her within {_runSpec.MerchantStaySeconds}s for Runes!", kind: 3);
            _log($"sierokarte spawned active={_activeTicks / TicksPerSecond}s physical={_sieroMerchantId != 0}");
        }
    }

    private void CloseSierokarteShop(IGameBridge game)
    {
        if (!_runeShopOpen) return;
        _shopSession.Close();
        _runeShopOpen = false;
        RetireActiveSierokarte(game);
    }

    private void RetireActiveSierokarte(IGameBridge game)
    {
        if (_sieroMerchantId != 0)
        {
            game.RetireSierokarte(_sieroMerchantId);
            _sieroMerchantId = 0;
        }
        _sieroExpiresTick = 0;
    }

    private void StepHistoriath(IGameBridge game, GameFrame frame, Progression progression, bool upgradeUiAvailable)
    {
        if (_masteryShopOpen || _runeShopOpen || _rolanShopOpen) return;
        if (!UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterHistoriath, _profile.UnlockedIds, _settings.EnforceUnlocks))
            return;

        if (_historiathExpiresTick > 0)
        {
            if (_activeTicks >= _historiathExpiresTick)
            {
                RetireActiveHistoriath(game);
                SetBanner("HISTORIATH DEPARTED  ·  She will return with more Skill Masteries.", kind: 0);
                _log($"historiath expired active={_activeTicks / TicksPerSecond}s");
                return;
            }
            if (upgradeUiAvailable && _activeTreasure is null && _activeWagerCeremony is null && progression.Cards.Length == 0 && Encounters.ValidPosition(frame.PlayerPosition))
            {
                var pos = _historiathMerchantId != 0 && game.TryGetHistoriathPosition(_historiathMerchantId, out var livePos)
                    ? livePos
                    : _historiathPosition;
                float dx = frame.PlayerPosition.X - pos.X;
                float dz = frame.PlayerPosition.Z - pos.Z;
                if (dx * dx + dz * dz <= SierokarteInteractRadius * SierokarteInteractRadius)
                {
                    _masteryShopOpen = true;
                    _shopSession.Open(NpcShop.Historiath, _masteries.FreeSandboxShop);
                    _masteryShopId++;
                    _selectedMasteryPartySlot = 0;
                    _masteryShopMessage = "Seek the Conflux's truth. Awaken hero Skill Masteries with MSP.";
                    _masteryShopMessageKind = 0;
                    _masteries.BeginVisit(Math.Max(1, frame.PartyCount),
                        _runSpec.HistoriathBonusVisits);
                    game.PlayUiSound(SfxLevelUp);
                    _log($"historiath shop opened active={_activeTicks / TicksPerSecond}s msp={frame.NativeMsp}");
                }
            }
            return;
        }

        var histDifficulty = _runSpec;
        // Historiath yields her single anchor slot once to Rolan's guaranteed anchor.
        int histAnchorTick = histDifficulty.RolanAnchorElapsedSeconds * TicksPerSecond;
        if (!_runHyper && _activeTicks == histAnchorTick && _duration >= histDifficulty.RolanAnchorElapsedSeconds + 60)
            return;

        // Appears on a staggered cadence starting at the configured first visit so she never collides with Sierokarte.
        int histFirstTick = histDifficulty.HistoriathFirstSeconds * TicksPerSecond;
        int histIntervalTicks = histDifficulty.HistoriathIntervalSeconds * TicksPerSecond;
        if (histIntervalTicks > 0 && _activeTicks >= histFirstTick &&
            (_activeTicks - histFirstTick) % histIntervalTicks == 0 &&
            _sieroExpiresTick <= _activeTicks &&
            _rolanExpiresTick <= _activeTicks &&
            _activeTicks + 10 * TicksPerSecond < _duration * TicksPerSecond &&
            Encounters.ValidPosition(frame.PlayerPosition))
        {
            int chance = (int)Math.Round(Math.Clamp(0.60f + 0.15f * Math.Max(0f, progression.Luck - 1f), 0.60f, 0.80f) * 1000f);
            bool spawn = _historiathMisses >= 1 || _random!.Next(1000) < chance;
            if (!spawn)
            {
                _historiathMisses++;
                _log($"historiath skipped at active={_activeTicks / TicksPerSecond}s misses={_historiathMisses}");
                return;
            }
            _historiathMisses = 0;
            _historiathPosition = PickTimedTreasurePosition(frame.PlayerPosition, 15f);
            _historiathMerchantId = game.HasPhysicalHistoriath ? game.SpawnHistoriath(_historiathPosition) : 0;
            if (_historiathMerchantId != 0 && game.TryGetHistoriathPosition(_historiathMerchantId, out var placedPos))
                _historiathPosition = placedPos;
            _historiathExpiresTick = _activeTicks + MerchantStayTicks;
            _historiathCutInId++;
            PlayEventCue(game);
            SetBanner($"HISTORIATH APPEARED  ·  Approach her within {_runSpec.MerchantStaySeconds}s for Skill Masteries!", kind: 3);
            _log($"historiath spawned active={_activeTicks / TicksPerSecond}s physical={_historiathMerchantId != 0}");
        }
    }

    private void CloseHistoriathShop(IGameBridge game)
    {
        if (!_masteryShopOpen) return;
        _shopSession.Close();
        _masteryShopOpen = false;
        RetireActiveHistoriath(game);
    }

    private void RetireActiveHistoriath(IGameBridge game)
    {
        if (_historiathMerchantId != 0)
        {
            game.RetireHistoriath(_historiathMerchantId);
            _historiathMerchantId = 0;
        }
        _historiathExpiresTick = 0;
    }

    private void StepRolan(IGameBridge game, GameFrame frame, Progression progression, bool upgradeUiAvailable)
    {
        if (_rolanShopOpen || _runeShopOpen || _masteryShopOpen) return;
        if (!UnlockCatalog.IsEncounterUnlocked(UnlockCatalog.EncounterRolan, _profile.UnlockedIds, _settings.EnforceUnlocks))
            return;

        if (_rolanExpiresTick > 0)
        {
            if (_activeTicks >= _rolanExpiresTick)
            {
                RetireActiveRolan(game);
                SetBanner("ROLAN DEPARTED  ·  His beacon will return later.", kind: 0);
                _log($"rolan expired active={_activeTicks / TicksPerSecond}s");
                return;
            }
            if (upgradeUiAvailable && _activeTreasure is null && _activeWagerCeremony is null && progression.Cards.Length == 0 && Encounters.ValidPosition(frame.PlayerPosition))
            {
                var pos = _rolanBeaconId != 0 && game.TryGetRolanPosition(_rolanBeaconId, out var livePos)
                    ? livePos
                    : _rolanPosition;
                float dx = frame.PlayerPosition.X - pos.X;
                float dz = frame.PlayerPosition.Z - pos.Z;
                if (dx * dx + dz * dz <= RolanCatalog.InteractRadius * RolanCatalog.InteractRadius)
                {
                    _rolanShopOpen = true;
                    _shopSession.Open(NpcShop.Rolan, _rolan.FreeSandboxShop);
                    _rolanShopId++;
                    var rolanDifficulty = _runSpec;
                    _rolan.BeginVisit(progression, _rolanIsAnchorVisit,
                        rolanDifficulty.RolanMaxExPerVisit, rolanDifficulty.RolanMaxRollsPerVisit);
                    bool phase2 = DifficultyCatalog.IsRolanPhase2Unlocked(rolanDifficulty, _activeTicks, _duration);
                    _rolanShopMessage = _rolan.GoodwillAvailable
                        ? "No maxed passives yet — claim Rolan's free +1 passive rank blessing!"
                        : phase2
                            ? "Raise passives to EX, roll substats, and roll augments for evolved spells."
                            : FormatRolanPrePhase2Greeting(SecondsUntilRolanPhase2Exact(rolanDifficulty));
                    _rolanShopMessageKind = 0;
                    game.PlayUiSound(SfxLevelUp);
                    _log($"rolan shop opened active={_activeTicks / TicksPerSecond}s phase2={phase2} anchor={_rolanIsAnchorVisit}");
                }
            }
            return;
        }

        // Guaranteed anchor (900s elapsed = 15:00 remaining on Standard; Historiath yields that slot once),
        // followed by cadence slots with zero NPC overlap.
        var rolanSchedule = _runSpec;
        int rolanAnchorTick = rolanSchedule.RolanAnchorElapsedSeconds * TicksPerSecond;
        bool isAnchorSlot = _activeTicks == rolanAnchorTick;
        int cadenceStartTick = rolanSchedule.RolanCadenceStartElapsedSeconds * TicksPerSecond;
        int cadenceIntervalTicks = rolanSchedule.RolanCadenceIntervalSeconds * TicksPerSecond;
        bool isCadenceSlot = cadenceIntervalTicks > 0 && _activeTicks >= cadenceStartTick &&
            (_activeTicks - cadenceStartTick) % cadenceIntervalTicks == 0;

        if ((isAnchorSlot || isCadenceSlot) &&
            _sieroExpiresTick <= _activeTicks &&
            _historiathExpiresTick <= _activeTicks &&
            _activeTicks + 10 * TicksPerSecond < _duration * TicksPerSecond &&
            Encounters.ValidPosition(frame.PlayerPosition))
        {
            bool spawn = isAnchorSlot;
            if (!spawn)
            {
                int chance = (int)Math.Round(Math.Clamp(
                    RolanCatalog.BaseSpawnChance + 0.15f * Math.Max(0f, progression.Luck - 1f),
                    RolanCatalog.BaseSpawnChance,
                    RolanCatalog.MaxSpawnChance) * 1000f);
                spawn = _rolanMisses >= RolanCatalog.PityMissLimit || _rolanRng!.Next(1000) < chance;
            }
            if (!spawn)
            {
                _rolanMisses++;
                _log($"rolan skipped at active={_activeTicks / TicksPerSecond}s misses={_rolanMisses}");
                return;
            }
            _rolanMisses = 0;
            _rolanIsAnchorVisit = isAnchorSlot;
            _rolanPosition = PickTimedTreasurePosition(frame.PlayerPosition, 15f);
            _rolanBeaconId = game.HasPhysicalRolan ? game.SpawnRolan(_rolanPosition) : 0;
            if (_rolanBeaconId != 0 && game.TryGetRolanPosition(_rolanBeaconId, out var placedPos))
                _rolanPosition = placedPos;
            _rolanExpiresTick = _activeTicks + MerchantStayTicks;
            _rolanCutInId++;
            PlayEventCue(game);
            bool phase2 = DifficultyCatalog.IsRolanPhase2Unlocked(rolanSchedule, _activeTicks, _duration);
            SetBanner(phase2
                ? $"ROLAN APPEARED (PHASE 2)  ·  Approach his beacon within {_runSpec.MerchantStaySeconds}s for EX, Substats & Augments!"
                : $"ROLAN APPEARED  ·  Approach his beacon within {_runSpec.MerchantStaySeconds}s for Passive EX Ascension!", kind: 3);
            _log($"rolan spawned active={_activeTicks / TicksPerSecond}s anchor={isAnchorSlot} phase2={phase2} beacon={_rolanBeaconId != 0}");
        }
    }

    private void CloseRolanShop(IGameBridge game)
    {
        if (!_rolanShopOpen) return;
        _shopSession.Close();
        _rolanShopOpen = false;
        _rolan.EndVisit();
        RetireActiveRolan(game);
    }

    private void RetireActiveRolan(IGameBridge game)
    {
        if (_rolanBeaconId != 0)
        {
            game.RetireRolan(_rolanBeaconId);
            _rolanBeaconId = 0;
        }
        _rolanExpiresTick = 0;
    }

    private void SyncPartyMemberMods(IGameBridge game, GameFrame frame)
    {
        Span<PartyMemberRuntimeMods> mods = stackalloc PartyMemberRuntimeMods[4];
        _runes.PopulateMemberMods(mods);
        _masteries.PopulateMemberMods(frame, mods, _activeTicks, offloadNativeStatuses: game.SupportsNativePlayerStatuses);
        if (_progression is not null)
            _rolan.PopulateMemberMods(mods, _progression, _gold, _activeTicks);
        game.SyncPartyMemberMods(mods, _activeTicks);
        _masteries.SyncNativeStatuses(game, frame, _activeTicks);
    }

    private UnlockProgressStats BuildLiveUnlockStats(bool isVictory = false)
    {
        var saved = _profile.UnlockStats;
        if (_phase == RunPhase.Inactive)
            return saved;
        int curKills = _encounters?.Defeated ?? _previousDefeated;
        int curChests = _progression?.ChestsOpened ?? 0;
        int curEvos = _progression?.RunEvolutionCount ?? 0;
        int curLevel = _progression?.Level ?? 0;
        int curSurvival = (int)(_activeTicks * TickSeconds);
        int killsDelta = Math.Max(0, curKills - _runSyncedKills);
        int chestsDelta = Math.Max(0, curChests - _runSyncedChests);
        int evosDelta = Math.Max(0, curEvos - _runSyncedEvolutions);
        int runesDelta = Math.Max(0, _runRunesPurchased - _runSyncedRunes);
        return saved with
        {
            TotalKills = saved.TotalKills + killsDelta,
            TotalBossesDefeated = saved.TotalBossesDefeated + Math.Max(0, _bossesDefeated - _runSyncedBosses),
            TotalChestsOpened = saved.TotalChestsOpened + chestsDelta,
            TotalEvolutions = saved.TotalEvolutions + evosDelta,
            TotalRunesPurchased = saved.TotalRunesPurchased + runesDelta,
            CurrentRunKills = curKills,
            CurrentRunBosses = _bossesDefeated,
            CurrentRunLevel = curLevel,
            CurrentRunSurvivalSeconds = curSurvival,
            CurrentRunEvolutions = curEvos,
            CurrentRunGold = _gold,
            CurrentRunVictory = isVictory,
            TotalVictories = saved.TotalVictories + (isVictory && !_runSyncedVictory ? 1 : 0),
        };
    }

    private void EvaluateUnlocks(IGameBridge game, bool forcePersist = false, bool isVictory = false)
    {
        var live = BuildLiveUnlockStats(isVictory);
        var newly = UnlockCatalog.EvaluateNewlyUnlocked(live, _profile.UnlockedIds, _profile.ClaimableIds);
        if (newly.Count == 0 && !forcePersist)
            return;

        bool inRun = _phase != RunPhase.Inactive;
        int curKills = inRun ? live.CurrentRunKills : 0;
        int curChests = inRun ? (_progression?.ChestsOpened ?? 0) : 0;
        int curEvos = inRun ? live.CurrentRunEvolutions : 0;
        int killsDelta = inRun ? Math.Max(0, curKills - _runSyncedKills) : 0;
        int bossesDelta = inRun ? Math.Max(0, _bossesDefeated - _runSyncedBosses) : 0;
        int chestsDelta = inRun ? Math.Max(0, curChests - _runSyncedChests) : 0;
        int evosDelta = inRun ? Math.Max(0, curEvos - _runSyncedEvolutions) : 0;
        int runesDelta = inRun ? Math.Max(0, _runRunesPurchased - _runSyncedRunes) : 0;
        int victoriesDelta = inRun && isVictory && !_runSyncedVictory ? 1 : 0;
        bool stagedUnlocks = _settings.EnforceUnlocks;

        bool saved = _profile.TrySaveUnlockProgress(
            killsDelta, chestsDelta, evosDelta, runesDelta,
            inRun ? live.CurrentRunSurvivalSeconds : 0,
            inRun ? live.CurrentRunLevel : 0,
            curKills, curEvos,
            inRun ? live.CurrentRunGold : 0,
            stagedUnlocks ? null : newly.Select(u => u.Id),
            bossesAdded: bossesDelta,
            newClaimableIds: stagedUnlocks ? newly.Select(u => u.Id) : null,
            victoriesAdded: victoriesDelta);

        if (!saved)
            return;
        SyncClaimableBadge();

        if (inRun)
        {
            _runSyncedKills = curKills;
            _runSyncedBosses = _bossesDefeated;
            _runSyncedChests = curChests;
            _runSyncedEvolutions = curEvos;
            _runSyncedRunes = _runRunesPurchased;
            if (victoriesDelta > 0) _runSyncedVictory = true;
        }

        if (newly.Count > 0)
        {
            foreach (var u in newly)
            {
                if (stagedUnlocks)
                {
                    _unlockToastQueue.Enqueue((u, UnlockToastKind.Claimable));
                    _log($"unlock claimable id={u.Id} title=\"{u.Title}\" reward=\"{u.RewardLabel}\"");
                }
                else
                {
                    _log($"unlock earned id={u.Id} title=\"{u.Title}\" reward=\"{u.RewardLabel}\"");
                }
            }
            if (stagedUnlocks && _activeUnlockToast is null)
            {
                AdvanceUnlockToast();
                game.PlayUiSound(UiCue.Notice);
            }
        }
    }

    private void AdvanceUnlockToast()
    {
        if (_activeUnlockToast is not null && _wallTime >= _unlockToastExpiresWallTime)
            _activeUnlockToast = null;
        if (_activeUnlockToast is null && _unlockToastQueue.Count > 0)
        {
            var next = _unlockToastQueue.Dequeue();
            _activeUnlockToast = new UnlockToastView(++_unlockToastId, next.Def.Title, next.Def.RewardLabel,
                next.Def.ConditionText, next.Def.IconKey, next.Kind);
            _unlockToastExpiresWallTime = _wallTime + UnlockToastDurationSeconds;
        }
    }

    internal static string TreasureCue(CollectOutcome outcome) =>
        outcome.Evolution is not null ? UiCue.Evolution : UiCue.ChestHit(outcome.Treasure?.RollCount ?? 1);

    /// <summary>Several things can happen in one tick, such as a slime kill that also starts a fever.
    /// They share one sound; the banners still tell them apart.</summary>
    private void PlayEventCue(IGameBridge game)
    {
        if (_wallTime - _lastEventCueWallTime < 0.5) return;
        _lastEventCueWallTime = _wallTime;
        game.PlayUiSound(UiCue.Event);
    }

    internal static TreasureCeremony BuildTreasureCeremony(CollectOutcome outcome, ref int ceremonyId)
    {
        var box = outcome.Treasure!.Value;
        int tier = box.RollCount >= 5 ? 5 : box.RollCount >= 3 ? 3 : 1;
        var items = new List<TreasurePrizeItem>(Math.Max(1, box.RollCount));
        foreach (var evo in box.Evolutions)
            items.Add(new TreasurePrizeItem(evo, evo, "EVOLVED", IsSpecial: true, IsEvolution: true));
        foreach (var raw in box.InstantUpgrades)
        {
            int idx = raw.LastIndexOf(" Lv.", StringComparison.Ordinal);
            if (idx > 0)
            {
                string name = raw[..idx];
                string badge = raw[(idx + 1)..];
                items.Add(new TreasurePrizeItem(name, name, badge, IsSpecial: false));
            }
            else
            {
                items.Add(new TreasurePrizeItem(raw, raw, "UPGRADE", IsSpecial: false));
            }
        }
        if (items.Count == 0)
        {
            items.Add(box.OpenedChoice
                ? new TreasurePrizeItem("Skyfarer's Bounty", "Blessing Draft", "CHOOSE 1", IsSpecial: true)
                : new TreasurePrizeItem("Skyfarer's Bounty", "Skyfarer's Bounty", $"+{outcome.Gold:N0} G", IsSpecial: false));
        }
        else if (tier > 1)
        {
            while (items.Count < tier)
                items.Add(new TreasurePrizeItem("Skyfarer's Bounty", "Bonus Rupies", "+25 G", IsSpecial: false));
        }
        if (box.GreenPotionsAdded > 0)
        {
            string badge = box.GreenPotionsAdded == 1 ? "+1 Potion" : $"+{box.GreenPotionsAdded} Potions";
            items.Add(new TreasurePrizeItem("Green Potion", "Green Potion", badge, IsSpecial: false, IsHealing: true));
        }
        else if (box.GreenPotionsOverflow > 0)
        {
            int goldVal = box.GreenPotionsOverflow * 50;
            items.Add(new TreasurePrizeItem("Green Potion", "Green Potion", $"Max · +{goldVal} G", IsSpecial: false, IsHealing: true));
        }
        return new TreasureCeremony(
            CeremonyId: ++ceremonyId,
            Tier: tier,
            GoldAwarded: outcome.Gold,
            RerollsAdded: box.RerollsAdded,
            OpensDraftAfter: box.OpenedChoice,
            Items: items.ToArray(),
            VisualShellTier: box.VisualShellTier,
            IsFakeout: box.IsFakeout,
            FakeoutCrackSeconds: box.IsFakeout ? TreasureRevealTiming.FakeoutCrackSecondsFor(tier) : 0f);
    }

    private Vector3 PickTimedTreasurePosition(Vector3 player, float desiredDist)
    {
        // Deterministic inward candidate guarantees full desiredDist (> PickupRadius) even when player stands at the arena rim.
        var toCenter = Encounters.ArenaCenter - player;
        toCenter.Y = 0f;
        var inwardDir = toCenter.LengthSquared() > 1f ? Vector3.Normalize(toCenter) : new Vector3(1f, 0f, 0f);
        Vector3 best = Encounters.ClampToArena(new Vector3(
            player.X + inwardDir.X * desiredDist,
            player.Y,
            player.Z + inwardDir.Z * desiredDist));
        float bestDistSq = Vector3.DistanceSquared(best, player);
        float minDistSq = desiredDist * desiredDist * 0.75f;
        for (int i = 0; i < 4; i++)
        {
            float angle = _random!.Next(360) * (MathF.PI / 180f);
            var candidate = Encounters.ClampToArena(new Vector3(
                player.X + MathF.Cos(angle) * desiredDist,
                player.Y,
                player.Z + MathF.Sin(angle) * desiredDist));
            float distSq = Vector3.DistanceSquared(candidate, player);
            if (distSq >= minDistSq) return candidate;
            if (distSq > bestDistSq)
            {
                best = candidate;
                bestDistSq = distSq;
            }
        }
        return best;
    }

    internal static (string Text, int Kind) FormatTreasureBanner(CollectOutcome outcome)
    {
        if (outcome.Treasure is not { } box) return (string.Empty, 0);
        string potionSuffix = box.GreenPotionsAdded > 0
            ? (box.GreenPotionsAdded == 1 ? "  ·  +1 Green Potion" : $"  ·  +{box.GreenPotionsAdded} Green Potions")
            : string.Empty;
        if (box.RollCount > 1)
        {
            var allItems = box.Evolutions.Concat(box.InstantUpgrades).ToArray();
            string detail = string.Join(", ", allItems.Take(3));
            if (allItems.Length > 3) detail += $" +{allItems.Length - 3} more";
            string suffix = string.IsNullOrEmpty(detail) ? $"+{outcome.Gold:N0} Gold" : $"{detail} (+{outcome.Gold:N0}g)";
            return ($"TREASURE JACKPOT x{box.RollCount}!  ·  {suffix}{potionSuffix}", box.Evolutions.Length > 0 ? 3 : 2);
        }
        if (box.Evolutions.Length > 0)
        {
            string evoList = string.Join(", ", box.Evolutions.Take(3));
            if (box.Evolutions.Length > 3) evoList += $" +{box.Evolutions.Length - 3} more";
            string title = box.Evolutions.Length == 1 ? "EVOLUTION UNLOCKED" : "EVOLUTIONS UNLOCKED";
            return ($"{title}  ·  {evoList}! (+{outcome.Gold:N0}g){potionSuffix}", 3);
        }
        if (box.RerollsAdded > 0)
        {
            string rerollLabel = box.RerollsAdded == 1 ? "+1 Reroll" : $"+{box.RerollsAdded} Rerolls";
            return ($"TREASURE CHEST  ·  +{outcome.Gold:N0} Gold & {rerollLabel}{potionSuffix}", 2);
        }
        return ($"TREASURE CHEST  ·  +{outcome.Gold:N0} Gold{potionSuffix}", 2);
    }

    private void ShowTreasureBanner(CollectOutcome outcome)
    {
        var (text, kind) = FormatTreasureBanner(outcome);
        if (!string.IsNullOrEmpty(text))
            SetBanner(text, kind);
    }

    private void SetBanner(string text, int kind)
    {
        _bannerText = text;
        _bannerKind = kind;
        _bannerExpiresTick = _activeTicks + BannerLifetimeTicks;
    }

    private enum RunPhase { Inactive, Loading, Staging, Combat, Upgrade, Victory, Defeat, Abandoned }
    private string WithPayoutStatus(string status) => _payouts.Status is { Length: > 0 } pending ? $"{status} · {pending}" : status;
}
