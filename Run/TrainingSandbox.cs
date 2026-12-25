using System.Numerics;
using System.Runtime.InteropServices;

namespace ChaosSurvivors;

internal sealed class TrainingSandbox
{
    private const double TickSeconds = 1.0 / RunDirector.TicksPerSecond;
    private const int BannerLifetimeTicks = 45;
    private const int MaxSandboxMobs = 24;
    private const int SpawnTimeoutTicks = 120;

    private const string SfxXpPickup = UiCue.Move;
    private const string SfxLevelUp = UiCue.Open;
    private const string SfxMenuClose = UiCue.Close;
    private const string SfxChestPickup = UiCue.Confirm;
    private const string SfxRefused = UiCue.Refused;

    internal static readonly (int ModelId, string Name)[] TestBosses =
    [
        (0x0500, "Quakadile"),
        (0x1700, "Behemoth"),
        (0x1800, "Ancient Dragon"),
        (0x2000, "Gallanza"),
        (0x3100, "Pyet-A"),
        (0x8000, "Seofon"),
        (0x7600, "Bahamut Versa"),
        (0x7700, "Lucilius"),
        (0x8300, "The World"),
    ];

    private sealed record SandboxActor(ActorKey Key, int ModelId, bool IsBoss, Vector3 LastPosition);
    private sealed class PendingMob(int requestId, int modelId, bool isBoss, Vector3 position, int level, float scale, int startedTick)
    {
        public readonly int RequestId = requestId;
        public readonly int ModelId = modelId;
        public readonly bool IsBoss = isBoss;
        public readonly Vector3 Position = position;
        public readonly int Level = level;
        public readonly float Scale = scale;
        public readonly int StartedTick = startedTick;
    }

    private readonly MetaProfileStore _profile;
    private readonly Func<int> _newRequest;
    private readonly Action<string> _log;
    private readonly List<SandboxActor> _spawned = new(MaxSandboxMobs);
    private int _bossCutInId;
    private BossCutInState? _bossCutIn;
    private readonly List<PendingMob> _pendingSpawns = new(16);
    private readonly List<LiveEnemy> _live = new(MaxSandboxMobs + 1);
    private readonly List<DefeatedEnemy> _deaths = new(16);
    private readonly List<HudMarker> _markers = new(96);
    private readonly Queue<TreasureCeremony> _treasureQueue = new();
    private readonly RuneLoadout _runes = new() { FreeSandboxShop = true };
    private readonly SkillMasteryLoadout _masteries = new() { FreeSandboxShop = true };
    private OwnedVfxWarmupTracker _vfxWarmup;
    private readonly ShopSession _forgeReveal = new(); // F5: unlimited decision time, same skippable reveal
    private readonly RolanState _rolan = new() { FreeSandboxShop = true };
    private readonly CombatEvent[] _combatEventBuffer = new CombatEvent[64];
    private bool _rolanShopOpen;
    private bool _rolanPhase2Open;
    private int _rolanShopId;
    private string _rolanShopMessage = "Sandbox Astral Forge  ·  All EX Promotions & Rolls are FREE!";
    private int _rolanShopMessageKind;
    private RunRandom? _rolanRng;

    private bool _active;
    private bool _cameraZoomEnabled;
    private bool _pauseOwned;
    private bool _briefingOpen;
    private bool _runeShopOpen;
    private int _runeShopId;
    private int _selectedRunePartySlot;
    private string _runeShopMessage = "Sandbox Knickknack Shack  ·  All Runes are FREE to install!";
    private int _runeShopMessageKind;
    private int _sieroMerchantId;
    private Vector3 _sieroPosition;
    private int _sieroExpiresTick;
    private int _sieroCutInId;
    private bool _masteryShopOpen;
    private int _masteryShopId;
    private int _selectedMasteryPartySlot;
    private string _masteryShopMessage = "Sandbox Mastery Atelier  ·  All Skill Masteries are FREE to unlock!";
    private int _masteryShopMessageKind;
    private int _historiathMerchantId;
    private Vector3 _historiathPosition;
    private int _historiathExpiresTick;
    private int _historiathCutInId;
    private int _offerId = 10_000;
    private int _treasureCeremonyId = 10_000;
    private int _activeTicks;
    private int _defeated;
    private int _sandboxBossesDefeated;
    private int _nextXpSfxTick;
    private long _sandboxGold;
    private double _carry;
    private string _bannerText = string.Empty;
    private int _bannerKind;
    private int _bannerExpiresTick;
    private string _statusNote = "Press F5 to start Survivors training.";
    private TreasureCeremony? _activeTreasure;

    private RunRandom? _random;
    private Progression? _progression;
    private PickupField? _pickups;
    private SpellScheduler? _spells;

    public TrainingSandbox(MetaProfileStore profile, Func<int> newRequest, Action<string> log)
    {
        _profile = profile;
        _newRequest = newRequest;
        _log = log;
    }

    public bool IsActive => _active;

    public void Leave(IGameBridge game)
    {
        if (!_active) return;
        Disable(game);
    }

    public HudState Tick(
        IGameBridge game,
        GameFrame frame,
        double elapsed,
        HudCommand? hudCommand,
        TrainingCommand? trainingCommand,
        bool overlayUiAvailable)
    {
        // All sandbox controls (including Disable) belong to the overlay. Give the
        // deck back to the game on UI loss, even with a draft, shop or briefing up.
        if (!overlayUiAvailable)
        {
            Leave(game);
            return BuildInactiveHud(frame);
        }

        if (trainingCommand is { Kind: TrainingCommandKind.Enable } && !_active)
        {
            if (Enable(game))
            {
                game.PlayUiSound(SfxLevelUp);
                SetBanner("TRAINING SANDBOX ACTIVE  ·  F5 toggles control dock", kind: 2);
            }
        }
        else if (trainingCommand is { Kind: TrainingCommandKind.Disable } && _active)
        {
            game.PlayUiSound(SfxMenuClose);
            Disable(game);
        }

        if (!_active)
            return BuildInactiveHud(frame);

        if (trainingCommand is { } cmd && cmd.Kind is not (TrainingCommandKind.Enable or TrainingCommandKind.Disable))
            HandleTrainingCommand(game, frame, cmd);

        _forgeReveal.Advance(elapsed, _rolan.HasPendingRoll);
        bool wasPaused = _pauseOwned;
        UpdateModals(game, hudCommand, overlayUiAvailable, frame.CombatAllowed);
        _vfxWarmup.Sync(game, frame, _progression, _runes, _masteries, _rolan);

        if (frame.Ready && frame.CombatAllowed && !wasPaused && !_pauseOwned && !_briefingOpen)
        {
            if (elapsed > 0 && _progression is not null)
                game.ApplyPartyPassives(_progression.ComputePartyStats(), elapsed);

            _carry += elapsed;
            while (_carry + 1e-9 >= TickSeconds)
            {
                _carry = Math.Max(0, _carry - TickSeconds);
                StepSandboxCombat(game, frame, overlayUiAvailable);
                if (_pauseOwned || _briefingOpen)
                    break;
            }
            _vfxWarmup.Sync(game, frame, _progression, _runes, _masteries, _rolan);
        }

        return BuildActiveHud(game, frame);
    }

    private bool Enable(IGameBridge game)
    {
        if (!game.SetTrainingSandboxActive(true))
        {
            _statusNote = "Training can't start on this stage.";
            return false;
        }
        _profile.Refresh();
        _active = true;
        _cameraZoomEnabled = false;
        _pauseOwned = false;
        _briefingOpen = false;
        _runeShopOpen = false;
        _activeTreasure = null;
        _treasureQueue.Clear();
        _spawned.Clear();
        _bossCutIn = null;
        _pendingSpawns.Clear();
        _live.Clear();
        _deaths.Clear();
        _activeTicks = 0;
        _defeated = 0;
        _sandboxBossesDefeated = 0;
        _nextXpSfxTick = 0;
        _sandboxGold = 0;
        _carry = 0;
        _sieroMerchantId = 0;
        _sieroExpiresTick = 0;
        _historiathMerchantId = 0;
        _historiathExpiresTick = 0;
        _masteryShopOpen = false;
        _random = new RunRandom(0x54524149);
        _rolanRng = new RunRandom(0x524F4C4E);
        _rolan.Reset();
        _rolan.FreeSandboxShop = true;
        _rolanShopOpen = false;
        _rolanPhase2Open = false;
        _progression = new Progression(_random, _profile.Snapshot) { Rolan = _rolan };
        _pickups = new PickupField();
        _spells = new SpellScheduler(MaxSandboxMobs + 4);
        _runes.Reset();
        _runes.FreeSandboxShop = true;
        _masteries.Reset();
        _masteries.FreeSandboxShop = true;
        _vfxWarmup.Reset();
        _vfxWarmup.Sync(game, game.Frame, _progression, _runes, _masteries, _rolan);
        _statusNote = "Training has started. Pick a tab and try something.";
        _log("training sandbox enabled (isolated from MetaProfile & Rupies)");
        return true;
    }

    private void Disable(IGameBridge game)
    {
        if (!_active) return;
        if (_pauseOwned)
        {
            game.SetUpgradePause(false);
            _pauseOwned = false;
        }
        ClearSpawnedEnemies(game);
        RetireActiveSierokarte(game);
        RetireActiveHistoriath(game);
        _pickups?.Cleanup(game);
        game.SetTrainingCameraZoom(false);
        game.SetTrainingSandboxActive(false);
        _active = false;
        _cameraZoomEnabled = false;
        _briefingOpen = false;
        _runeShopOpen = false;
        _masteryShopOpen = false;
        _rolanShopOpen = false;
        _rolanPhase2Open = false;
        _rolan.Reset();
        _activeTreasure = null;
        _treasureQueue.Clear();
        _progression = null;
        _pickups = null;
        _spells = null;
        _random = null;
        _runes.Reset();
        _masteries.ClearAllNativeStatuses(game);
        _masteries.Reset();
        _vfxWarmup.Reset();
        _statusNote = "Training has ended.";
        _log("training sandbox disabled");
    }

    private void HandleTrainingCommand(IGameBridge game, GameFrame frame, TrainingCommand cmd)
    {
        var progression = _progression!;
        var spells = _spells!;
        switch (cmd.Kind)
        {
            case TrainingCommandKind.SetSpellRank:
            {
                if (cmd.ParamA is >= 0 and < Progression.SpellCount)
                {
                    var id = (UpgradeId)cmd.ParamA;
                    int rank = Math.Clamp(cmd.ParamB, 0, Progression.SpellMaxRank);
                    bool keepEvo = rank >= Progression.SpellMaxRank && progression.Evolved(id) && cmd.ParamC != 0;
                    progression.SetSpellSandbox(id, rank, keepEvo);
                    spells.ResetCooldown(id);
                    game.PlayUiSound(SfxXpPickup);
                    _statusNote = rank == 0
                        ? $"Disabled {Progression.GetDisplayName(id)}."
                        : $"{Progression.GetDisplayName(id)} set to Lv.{rank}.";
                }
                break;
            }
            case TrainingCommandKind.ToggleSpellEvolved:
            {
                if (cmd.ParamA is >= 0 and < Progression.SpellCount)
                {
                    var id = (UpgradeId)cmd.ParamA;
                    bool nextEvo = !progression.Evolved(id);
                    progression.SetSpellSandbox(id, Progression.SpellMaxRank, nextEvo);
                    spells.ResetCooldown(id);
                    game.PlayUiSound(UiCue.Evolution);
                    _statusNote = nextEvo
                        ? $"Evolved {Progression.GetDisplayName(id)} into {Progression.GetEvolutionName(id)}!"
                        : $"Reverted {Progression.GetEvolutionName(id)} to Lv.5 {Progression.GetDisplayName(id)}.";
                }
                break;
            }
            case TrainingCommandKind.CastSpellNow:
            {
                if (cmd.ParamA is >= 0 and < Progression.SpellCount)
                {
                    var id = (UpgradeId)cmd.ParamA;
                    RefreshLiveEnemies(game);
                    if (_live.Count == 0)
                    {
                        _statusNote = "No target. Walk up to Sir Barrold or place some goblins.";
                        game.PlayUiSound(SfxRefused);
                    }
                    else
                    {
                        game.WarmupAttackVfx(id);
                        bool cast = spells.CastImmediate(game, frame, progression, CollectionsMarshal.AsSpan(_live), id, Math.Max(1, _activeTicks));
                        game.PlayUiSound(cast ? UiCue.Confirm : SfxRefused);
                        string name = progression.Evolved(id) ? Progression.GetEvolutionName(id) : Progression.GetDisplayName(id);
                        _statusNote = cast
                            ? $"Cast {name} at {_live.Count} {(_live.Count == 1 ? "foe" : "foes")}."
                            : $"{name} could not cast. Move closer to Sir Barrold or unpause.";
                    }
                }
                break;
            }
            case TrainingCommandKind.ResetAllSpellCooldowns:
                spells.ResetAllCooldowns();
                game.PlayUiSound(SfxXpPickup);
                _statusNote = "All spell cooldowns reset.";
                break;

            case TrainingCommandKind.ClearSpells:
                progression.ClearSpellsSandbox();
                spells.ResetAllCooldowns();
                game.PlayUiSound(SfxMenuClose);
                _statusNote = "Removed all spells.";
                break;

            case TrainingCommandKind.ToggleAutoCast:
                spells.AutoCastEnabled = !spells.AutoCastEnabled;
                game.PlayUiSound(SfxXpPickup);
                _statusNote = spells.AutoCastEnabled ? "Spells cast on their own." : "Spells wait for the Cast button.";
                break;

            case TrainingCommandKind.ToggleForceMulticast:
                spells.ForceMulticast = !spells.ForceMulticast;
                game.PlayUiSound(SfxXpPickup);
                _statusNote = spells.ForceMulticast ? "Every spell now echoes." : "Echoes use your real chance again.";
                break;

            case TrainingCommandKind.SetPassiveRank:
            {
                int idVal = cmd.ParamA;
                if (idVal >= Progression.SpellCount && idVal < Enum.GetValues<UpgradeId>().Length)
                {
                    var id = (UpgradeId)idVal;
                    int rank = Math.Clamp(cmd.ParamB, 0, Progression.MaxRank(id));
                    progression.SetPassiveSandbox(id, rank);
                    game.PlayUiSound(SfxXpPickup);
                    _statusNote = $"{Progression.GetDisplayName(id)} set to Lv.{rank}/{Progression.MaxRank(id)}.";
                }
                break;
            }
            case TrainingCommandKind.MaxAllPassives:
                progression.MaxAllPassivesSandbox();
                game.PlayUiSound(UiCue.Purchase);
                _statusNote = $"All {Progression.PassiveCount} passives are at max for the party.";
                break;

            case TrainingCommandKind.ClearPassives:
                progression.ClearPassivesSandbox();
                game.PlayUiSound(SfxMenuClose);
                _statusNote = "Removed all passives.";
                break;

            case TrainingCommandKind.SetRuneStars:
            {
                int slot = Math.Clamp(cmd.ParamA, 0, 3);
                if (cmd.ParamB >= 0 && cmd.ParamB < RuneCatalog.All.Length)
                {
                    var runeId = (RuneId)cmd.ParamB;
                    int stars = Math.Clamp(cmd.ParamC, 0, RuneCatalog.MaxStars);
                    int before = _runes.GetStars(slot, runeId);
                    _runes.SetRuneStarsSandbox(slot, runeId, stars);
                    int after = _runes.GetStars(slot, runeId);
                    if (stars > 0 && after == 0 && before == 0)
                    {
                        game.PlayUiSound(SfxRefused);
                        _statusNote = $"Slot {slot + 1} already has {RuneCatalog.MaxSlotsPerMember}/{RuneCatalog.MaxSlotsPerMember} Runes equipped.";
                    }
                    else
                    {
                        game.PlayUiSound(SfxXpPickup);
                        var def = RuneCatalog.Get(runeId);
                        _statusNote = after == 0
                            ? $"Removed {def.Name} from Member {slot + 1}."
                            : $"{def.Name} set to {after}★ on Member {slot + 1}.";
                    }
                }
                break;
            }
            case TrainingCommandKind.ResetAllRuneCooldowns:
                _runes.ResetAllCooldowns();
                game.PlayUiSound(SfxXpPickup);
                _statusNote = "All Rune cooldowns reset.";
                break;

            case TrainingCommandKind.ClearRunes:
            {
                int slot = Math.Clamp(cmd.ParamA, 0, 3);
                _runes.ClearPartySlot(slot);
                game.PlayUiSound(SfxMenuClose);
                _statusNote = $"Removed all runes from member {slot + 1}.";
                break;
            }
            case TrainingCommandKind.SimCombatEvent:
            {
                int slot = Math.Clamp(cmd.ParamA, 0, 3);
                var kind = Enum.IsDefined((CombatEventKind)cmd.ParamB) ? (CombatEventKind)cmd.ParamB : CombatEventKind.Hit;
                bool isCrit = (cmd.ParamC & 1) != 0 || kind == CombatEventKind.CritHit;
                uint attackFlags = (uint)(cmd.ParamC & ~1);
                if (kind == CombatEventKind.SkillHit)
                    attackFlags |= CritOverflow.HitSkillAttackFlag;
                else if (kind == CombatEventKind.SbaHit)
                    attackFlags |= CritOverflow.HitSbaAttackFlag;
                game.InjectSandboxCombatEvent(slot, kind, isCrit, attackFlags);
                game.PlayUiSound(SfxXpPickup);
                string tag = (attackFlags & CritOverflow.HitLinkAttackFlag) != 0 ? "Link Attack"
                    : (attackFlags & CritOverflow.HitChargedAttackFlag) != 0 ? "Charged"
                    : (attackFlags & CritOverflow.HitComboFinisherFlag) != 0 ? "Finisher"
                    : (attackFlags & CritOverflow.HitRangedAttackFlag) != 0 ? "Ranged"
                    : kind.ToString();
                _statusNote = $"Simulated {tag}{(isCrit && kind != CombatEventKind.CritHit ? " (Crit)" : "")} on Member {slot + 1}.";
                break;
            }
            case TrainingCommandKind.SimLowHp:
            {
                int slot = Math.Clamp(cmd.ParamA, 0, 3);
                float frac = Math.Clamp((cmd.ParamB > 0 ? cmd.ParamB : 40) / 100f, 0.05f, 1f);
                bool ok = game.SetPartyMemberHpFraction(slot, frac);
                game.PlayUiSound(ok ? SfxXpPickup : SfxRefused);
                _statusNote = ok
                    ? $"Set Member {slot + 1} HP to {(int)Math.Round(frac * 100f)}%."
                    : $"Could not set Member {slot + 1} HP.";
                break;
            }
            case TrainingCommandKind.SpawnGoblins:
            {
                int count = Math.Clamp(cmd.ParamA > 0 ? cmd.ParamA : 5, 1, 10);
                int queued = QueueSandboxMobs(game, frame, count, bossModelId: 0);
                game.PlayUiSound(queued > 0 ? UiCue.Confirm : SfxRefused);
                _statusNote = queued > 0
                    ? $"Spawning {queued} Goblins on the deck."
                    : $"Mob cap reached ({MaxSandboxMobs}) or player position unavailable.";
                break;
            }
            case TrainingCommandKind.SpawnBoss:
            {
                int modelId = cmd.ParamA > 0 ? cmd.ParamA : TestBosses[0].ModelId;
                int queued = QueueSandboxMobs(game, frame, 1, bossModelId: modelId);
                game.PlayUiSound(queued > 0 ? UiCue.BossArrival : SfxRefused);
                if (queued > 0)
                    _bossCutIn = new BossCutInState(++_bossCutInId, modelId, Encounters.BossName(modelId), 0, null, 200, 0, Encounters.BossSlotCount);
                _statusNote = queued > 0
                    ? $"Spawning {Encounters.BossName(modelId)} (Lv.200) on the deck."
                    : $"Could not spawn {Encounters.BossName(modelId)} (cap reached or position unavailable).";
                break;
            }
            case TrainingCommandKind.ClearSpawnedMobs:
                ClearSpawnedEnemies(game);
                game.PlayUiSound(SfxMenuClose);
                _statusNote = "Removed all foes. Sir Barrold stays.";
                break;

            case TrainingCommandKind.OpenDraft:
            {
                if (progression.ForceOfferSandbox())
                {
                    _offerId++;
                    _briefingOpen = false;
                    game.PlayUiSound(UiCue.LevelUp);
                    _statusNote = "Opened the level-up draft.";
                }
                else
                {
                    game.PlayUiSound(SfxRefused);
                    _statusNote = "Nothing left to draft.";
                }
                break;
            }
            case TrainingCommandKind.DropChest:
            {
                if (Encounters.ValidPosition(frame.PlayerPosition))
                {
                    Vector3 dropPos = ComputeDeckOffset(game, frame.PlayerPosition, 4.8f, angleOffset: 0f);
                    _pickups!.DropTreasure(dropPos, 50, game, Math.Max(1, _activeTicks));
                    game.PlayUiSound(UiCue.Event);
                    SetBanner("SANDBOX TREASURE CHEST  ·  Walk up to open!", kind: 2);
                    _statusNote = "A treasure chest is ahead. Walk up to open it.";
                }
                break;
            }
            case TrainingCommandKind.DropXpShards:
            {
                if (Encounters.ValidPosition(frame.PlayerPosition))
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * (MathF.Tau / 8f);
                        float dist = 3.8f + (i % 2) * 1.6f;
                        var pos = new Vector3(
                            frame.PlayerPosition.X + MathF.Cos(angle) * dist,
                            frame.PlayerPosition.Y,
                            frame.PlayerPosition.Z + MathF.Sin(angle) * dist);
                        _pickups!.DropGem(pos, i % 3 == 0 ? 110 : 30, game, Math.Max(1, _activeTicks));
                    }
                    game.PlayUiSound(SfxXpPickup);
                    _statusNote = "Dropped 8 XP shards around you.";
                }
                break;
            }
            case TrainingCommandKind.SummonSierokarte:
            {
                if (Encounters.ValidPosition(frame.PlayerPosition))
                {
                    RetireActiveSierokarte(game);
                    _sieroPosition = ComputeDeckOffset(game, frame.PlayerPosition, 5.2f, angleOffset: 0.45f);
                    _sieroMerchantId = game.HasPhysicalSierokarte ? game.SpawnSierokarte(_sieroPosition) : 0;
                    if (_sieroMerchantId != 0 && game.TryGetSierokartePosition(_sieroMerchantId, out var liveSiero))
                        _sieroPosition = liveSiero;
                    _sieroExpiresTick = Math.Max(1, _activeTicks) + RunDirector.SierokarteDurationTicks * 2;
                    _sieroCutInId++;
                    game.PlayUiSound(UiCue.Event);
                    SetBanner("SIEROKARTE SUMMONED  ·  Approach her for FREE Sandbox Runes!", kind: 3);
                    _statusNote = "Sierokarte is here. Walk up to her to open the free shop.";
                }
                break;
            }
            case TrainingCommandKind.ToggleCameraZoom:
                _cameraZoomEnabled = !_cameraZoomEnabled;
                game.SetTrainingCameraZoom(_cameraZoomEnabled);
                game.PlayUiSound(SfxXpPickup);
                _statusNote = _cameraZoomEnabled ? "Using the Survivors camera." : "Using the normal camera.";
                break;

            case TrainingCommandKind.SummonHistoriath:
            {
                if (Encounters.ValidPosition(frame.PlayerPosition))
                {
                    RetireActiveHistoriath(game);
                    _historiathPosition = ComputeDeckOffset(game, frame.PlayerPosition, 5.2f, angleOffset: -0.45f);
                    _historiathMerchantId = game.HasPhysicalHistoriath ? game.SpawnHistoriath(_historiathPosition) : 0;
                    if (_historiathMerchantId != 0 && game.TryGetHistoriathPosition(_historiathMerchantId, out var liveHist))
                        _historiathPosition = liveHist;
                    _historiathExpiresTick = Math.Max(1, _activeTicks) + RunDirector.HistoriathDurationTicks * 2;
                    _historiathCutInId++;
                    game.PlayUiSound(UiCue.Event);
                    SetBanner("HISTORIATH SUMMONED  ·  Approach her for FREE Skill Masteries!", kind: 3);
                    _statusNote = "Historiath is here. Walk up to her to open the free shop.";
                }
                break;
            }
            case TrainingCommandKind.SetMasteryRank:
            {
                int slot = Math.Clamp(cmd.ParamA, 0, 3);
                if (cmd.ParamB >= 0 && cmd.ParamB < SkillMasteryCatalog.MaxSlotsPerMember)
                {
                    var style = (SkillMasteryStyle)cmd.ParamB;
                    int rank = Math.Clamp(cmd.ParamC, 0, SkillMasteryCatalog.MaxRank);
                    _masteries.SetMasteryRankSandbox(slot, style, rank);
                    int after = _masteries.GetRank(slot, style);
                    SyncSandboxMemberMods(game, frame);
                    game.PlayUiSound(SfxXpPickup);
                    var member = frame.PartyMembers is not null && slot < frame.PartyMembers.Length
                        ? frame.PartyMembers[slot]
                        : default;
                    var kit = SkillMasteryCatalog.ResolveKit(member.HeroObjectId);
                    var def = SkillMasteryCatalog.Get(kit, style);
                    string memberName = !string.IsNullOrEmpty(member.Name) ? member.Name : $"Member {slot + 1}";
                    _statusNote = after == 0
                        ? $"Cleared {def.Name} on {memberName}."
                        : $"{def.Name} set to Tier {after} on {memberName}.";
                }
                break;
            }
            case TrainingCommandKind.ClearMasteries:
            {
                int slot = Math.Clamp(cmd.ParamA, 0, 3);
                _masteries.ClearPartySlot(slot, game);
                SyncSandboxMemberMods(game, frame);
                game.PlayUiSound(SfxMenuClose);
                _statusNote = $"Removed all masteries from member {slot + 1}.";
                break;
            }
            case TrainingCommandKind.OpenRolanPhase1:
            case TrainingCommandKind.OpenRolanPhase2:
            {
                _runeShopOpen = false;
                _masteryShopOpen = false;
                _rolanShopOpen = true;
                _rolanPhase2Open = cmd.Kind == TrainingCommandKind.OpenRolanPhase2;
                _rolanShopId++;
                _rolan.BeginVisit(progression, isAnchorVisit: false);
                _forgeReveal.Open(NpcShop.Rolan, unlimited: true);
                _rolanShopMessage = _rolanPhase2Open
                    ? "Training: everything here is free and nothing is saved."
                    : "Training: raising passives to EX is free and nothing is saved.";
                _rolanShopMessageKind = 0;
                game.PlayUiSound(SfxLevelUp);
                _statusNote = _rolanPhase2Open ? "Opened Rolan's full shop. Everything is free." : "Opened Rolan's early shop. Everything is free.";
                break;
            }
            case TrainingCommandKind.ToggleAllPassivesEx:
            {
                bool enabled = _rolan.ToggleAllPassivesExSandbox(progression);
                SyncSandboxMemberMods(game, frame);
                game.PlayUiSound(enabled ? UiCue.Ascension : SfxMenuClose);
                _statusNote = enabled
                    ? $"All {Progression.PassiveCount} Passives maxed & ascended to EX!"
                    : "Cleared EX ascension from all Passives.";
                break;
            }
            case TrainingCommandKind.ResetMetaProgress:
            {
                if (_profile.TryResetAllProgress())
                {
                    game.PlayUiSound(SfxMenuClose);
                    _statusNote = "Your Survivors progress was erased.";
                    _log("training sandbox: reset real Survivors meta progress to fresh profile");
                }
                else
                {
                    game.PlayUiSound(SfxRefused);
                    _statusNote = "Couldn't erase it. The save file is in use.";
                }
                break;
            }
            case TrainingCommandKind.MaxMetaProgress:
            {
                if (_profile.TryMaxAllProgress())
                {
                    game.PlayUiSound(UiCue.Purchase);
                    int maxRanks = MetaCatalog.All.Sum(m => m.MaxRank);
                    _statusNote = "Your Survivors progress is now at max.";
                    _log($"training sandbox: maxed real Survivors meta progress ({maxRanks} shop ranks, {UnlockCatalog.All.Length} unlocks, gold={_profile.Snapshot.Currency})");
                }
                else
                {
                    game.PlayUiSound(SfxRefused);
                    _statusNote = "Couldn't change it. The save file is in use.";
                }
                break;
            }
        }
    }

    private void StepSandboxCombat(IGameBridge game, GameFrame frame, bool overlayUiAvailable)
    {
        _activeTicks++;
        var progression = _progression!;
        var pickups = _pickups!;
        progression.CurrentTick = _activeTicks;
        progression.ActivePartyCount = Math.Max(1, frame.PartyCount);

        PumpPendingSpawns(game);
        RefreshLiveEnemies(game);

        foreach (var dead in _deaths)
        {
            _defeated++;
            pickups.DropGem(dead.Position, dead.BossSlot > 0 ? 60 : 14, game, _activeTicks);
            if (dead.BossSlot > 0)
            {
                _sandboxBossesDefeated++;
                pickups.DropTreasure(dead.Position, 40, game, _activeTicks);
            }
        }
        progression.BossesDefeated = _sandboxBossesDefeated;

        StepSierokarte(game, frame, overlayUiAvailable);
        StepHistoriath(game, frame, overlayUiAvailable);

        if (Encounters.ValidPosition(frame.PlayerPosition))
        {
            var outcome = pickups.Collect(frame.PlayerPosition, progression, _activeTicks, _log, game);
            _sandboxGold += outcome.Gold;
            if (outcome.StartedOpeningTreasure)
                game.PlayUiSound(SfxChestPickup);
            if (outcome.CollectedTreasure)
            {
                var (text, kind) = RunDirector.FormatTreasureBanner(outcome);
                if (!string.IsNullOrEmpty(text)) SetBanner(text, kind);
                if (overlayUiAvailable && outcome.Treasure is { })
                    _treasureQueue.Enqueue(RunDirector.BuildTreasureCeremony(outcome, ref _treasureCeremonyId));
                else
                    game.PlayUiSound(RunDirector.TreasureCue(outcome));
            }
            else if (outcome.LeveledUp)
                game.PlayUiSound(UiCue.LevelUp);
            else if (outcome.PickedUpXp && _activeTicks >= _nextXpSfxTick)
            {
                game.PlayUiSound(SfxXpPickup);
                _nextXpSfxTick = _activeTicks + 4;
            }
        }

        UpdateModals(game, null, overlayUiAvailable, combatAllowed: true);
        if (_pauseOwned) return;

        var liveSpan = CollectionsMarshal.AsSpan(_live);
        var deathSpan = CollectionsMarshal.AsSpan(_deaths);
        _spells!.Cast(game, frame, progression, liveSpan, _activeTicks);
        int drainedEvents = game.DrainCombatEvents(_combatEventBuffer);
        var eventSpan = _combatEventBuffer.AsSpan(0, drainedEvents);
        _runes.ProcessCombatEvents(game, frame, progression, liveSpan, deathSpan, eventSpan, _activeTicks, _log);
        _masteries.ProcessCombatEvents(game, frame, progression, liveSpan, deathSpan, eventSpan, _activeTicks, _log);
        int sandboxBosses = 0;
        foreach (var a in _spawned) if (a.IsBoss) sandboxBosses++;
        _rolan.StepTick(game, frame, progression, liveSpan, deathSpan, eventSpan, sandboxBosses, _activeTicks, TickSeconds, _spells, _log);
        SyncSandboxMemberMods(game, frame);
    }

    private void UpdateModals(IGameBridge game, HudCommand? command, bool overlayUiAvailable, bool combatAllowed)
    {
        var progression = _progression!;
        if (_runeShopOpen)
        {
            if (command is { } runeCmd && runeCmd.OfferId == _runeShopId)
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
                        game.PlayUiSound(UiCue.Purchase);
                    else
                        game.PlayUiSound(SfxRefused);
                    _runeShopMessage = msg;
                    _runeShopMessageKind = kind;
                }
            }
            if (_runeShopOpen)
            {
                _briefingOpen = false;
                if (!_pauseOwned && combatAllowed)
                    _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                return;
            }
        }

        if (_masteryShopOpen)
        {
            if (command is { } mCmd && mCmd.OfferId == _masteryShopId)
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
                        game.PlayUiSound(UiCue.Learn);
                        SyncSandboxMemberMods(game, game.Frame);
                    }
                    else
                        game.PlayUiSound(SfxRefused);
                    _masteryShopMessage = msg;
                    _masteryShopMessageKind = kind;
                }
            }
            if (_masteryShopOpen)
            {
                _briefingOpen = false;
                if (!_pauseOwned && combatAllowed)
                    _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                return;
            }
        }

        if (_rolanShopOpen)
        {
            if (command is { } revealCmd && revealCmd.OfferId == _rolanShopId && _forgeReveal.Revealing)
            {
                if (revealCmd.Action == HudAction.SkipRolanRollReveal) _forgeReveal.SkipRollReveal();
                command = null;
            }
            if (command is { } rCmd && rCmd.OfferId == _rolanShopId)
            {
                string msg = _rolanShopMessage;
                int kind = _rolanShopMessageKind;
                bool changed = false;
                switch (rCmd.Action)
                {
                    case HudAction.RolanLeave:
                        game.PlayUiSound(SfxMenuClose);
                        _rolanShopOpen = false;
                        _rolan.EndVisit();
                        break;
                    case HudAction.RolanPromoteEx:
                        changed = _rolan.TryPromoteEx(rCmd.Choice, progression, game, ExchangeCatalog.TransmarvelVoucherFallbackId, out msg, out kind);
                        game.PlayUiSound(changed ? UiCue.Ascension : SfxRefused);
                        if (changed) SyncSandboxMemberMods(game, game.Frame);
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
                        changed = _rolan.TryRollSubstats(rCmd.Choice, _rolanPhase2Open, progression, game,
                            ExchangeCatalog.TransmarvelVoucherFallbackId, _rolanRng!, out msg, out kind);
                        if (changed) _forgeReveal.BeginRollReveal(_rolan.PendingRollGrade);
                        else game.PlayUiSound(SfxRefused);
                        break;
                    case HudAction.RolanResolveSubstatRoll:
                        changed = _rolan.TryResolveSubstatRoll(rCmd.Choice != 0, out msg, out kind);
                        game.PlayUiSound(changed ? (rCmd.Choice != 0 ? UiCue.Equip : SfxMenuClose) : SfxRefused);
                        if (changed) SyncSandboxMemberMods(game, game.Frame);
                        break;
                    case HudAction.RolanRollSpellMod:
                        changed = _rolan.TryRollSpellMod(rCmd.Choice, _rolanPhase2Open, progression, game,
                            ExchangeCatalog.TransmarvelVoucherFallbackId, _rolanRng!, out msg, out kind);
                        if (changed) _forgeReveal.BeginRollReveal(_rolan.PendingRollGrade);
                        else game.PlayUiSound(SfxRefused);
                        break;
                    case HudAction.RolanResolveSpellModRoll:
                        changed = _rolan.TryResolveSpellModRoll(rCmd.Choice != 0, out msg, out kind);
                        game.PlayUiSound(changed ? (rCmd.Choice != 0 ? UiCue.Equip : SfxMenuClose) : SfxRefused);
                        break;
                }
                if (_rolanShopOpen)
                {
                    _rolanShopMessage = msg;
                    _rolanShopMessageKind = kind;
                }
            }
            if (_rolanShopOpen)
            {
                while (_forgeReveal.TryTakeRevealCue(out var revealCue)) game.PlayUiSound(revealCue);
                _briefingOpen = false;
                if (!_pauseOwned && combatAllowed)
                    _pauseOwned = game.CanPause && game.SetUpgradePause(true);
                return;
            }
        }

        if (_activeTreasure is not null && command is { Action: HudAction.DismissTreasure } dismiss &&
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
        if (_activeTreasure is not null)
        {
            _briefingOpen = false;
            if (!_pauseOwned && combatAllowed)
                _pauseOwned = game.CanPause && game.SetUpgradePause(true);
            return;
        }

        if (progression.Cards.Length > 0)
        {
            if (!overlayUiAvailable)
                _briefingOpen = false;
            else if (command is { Action: HudAction.ToggleBriefing })
            {
                _briefingOpen = !_briefingOpen;
                game.PlayUiSound(_briefingOpen ? SfxLevelUp : SfxMenuClose);
            }
        }

        if (progression.Cards.Length > 0 && !_briefingOpen && command is { } request && request.OfferId == _offerId)
        {
            var chosenCard = request.Action == HudAction.Select && (uint)request.Choice < (uint)progression.Cards.Length
                ? progression.Cards[request.Choice]
                : null;
            if (request.Action == HudAction.Select && progression.Select(request.Choice))
            {
                game.PlayUiSound(chosenCard is { IsEvolution: true } ? UiCue.Evolution : UiCue.Equip);
                if (progression.LastGoldAward > 0)
                {
                    _sandboxGold += progression.LastGoldAward;
                    SetBanner($"SKYFARER'S BOUNTY  ·  +{progression.LastGoldAward:N0} Gold (Sandbox)", kind: 2);
                }
                else if (chosenCard is { IsEvolution: true })
                    SetBanner($"EVOLUTION UNLOCKED  ·  {chosenCard.Title}!", kind: 3);
            }
            else if (request.Action == HudAction.Reroll && progression.Offer(reroll: true))
            {
                _offerId++; // the overlay already confirmed the click
            }
        }

        if (overlayUiAvailable && progression.PendingChoices > 0 && progression.Cards.Length == 0 &&
            (combatAllowed || _pauseOwned) && progression.Offer())
        {
            _offerId++;
            _briefingOpen = false;
        }

        if (progression.Cards.Length > 0)
        {
            if (!overlayUiAvailable)
                _briefingOpen = false;
            if (!_pauseOwned && combatAllowed)
                _pauseOwned = game.CanPause && game.SetUpgradePause(true);
            return;
        }

        if (overlayUiAvailable && command is { Action: HudAction.ToggleBriefing })
        {
            _briefingOpen = !_briefingOpen;
            game.PlayUiSound(_briefingOpen ? SfxLevelUp : SfxMenuClose);
        }
        if (_briefingOpen)
        {
            if (!_pauseOwned && combatAllowed)
                _pauseOwned = game.CanPause && game.SetUpgradePause(true);
            return;
        }

        if (_pauseOwned)
        {
            if (game.SetUpgradePause(false))
                _pauseOwned = false;
        }
    }

    private void StepSierokarte(IGameBridge game, GameFrame frame, bool overlayUiAvailable)
    {
        if (_runeShopOpen || _sieroExpiresTick <= 0) return;
        if (_activeTicks >= _sieroExpiresTick)
        {
            RetireActiveSierokarte(game);
            return;
        }
        if (overlayUiAvailable && _activeTreasure is null && _progression!.Cards.Length == 0 && Encounters.ValidPosition(frame.PlayerPosition))
        {
            var pos = _sieroMerchantId != 0 && game.TryGetSierokartePosition(_sieroMerchantId, out var livePos)
                ? livePos
                : _sieroPosition;
            float dx = frame.PlayerPosition.X - pos.X;
            float dz = frame.PlayerPosition.Z - pos.Z;
            if (dx * dx + dz * dz <= RunDirector.SierokarteInteractRadius * RunDirector.SierokarteInteractRadius)
            {
                _runeShopOpen = true;
                _runeShopId++;
                _selectedRunePartySlot = 0;
                _runeShopMessage = "Sandbox Knickknack Shack  ·  All Runes are FREE to install!";
                _runeShopMessageKind = 0;
                _runes.RollVisitShelf(_random!, Math.Max(1, frame.PartyCount));
                game.PlayUiSound(SfxLevelUp);
            }
        }
    }

    private void CloseSierokarteShop(IGameBridge game)
    {
        if (!_runeShopOpen) return;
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

    private void StepHistoriath(IGameBridge game, GameFrame frame, bool overlayUiAvailable)
    {
        if (_masteryShopOpen || _runeShopOpen || _historiathExpiresTick <= 0) return;
        if (_activeTicks >= _historiathExpiresTick)
        {
            RetireActiveHistoriath(game);
            return;
        }
        if (overlayUiAvailable && _activeTreasure is null && _progression!.Cards.Length == 0 && Encounters.ValidPosition(frame.PlayerPosition))
        {
            var pos = _historiathMerchantId != 0 && game.TryGetHistoriathPosition(_historiathMerchantId, out var livePos)
                ? livePos
                : _historiathPosition;
            float dx = frame.PlayerPosition.X - pos.X;
            float dz = frame.PlayerPosition.Z - pos.Z;
            if (dx * dx + dz * dz <= RunDirector.SierokarteInteractRadius * RunDirector.SierokarteInteractRadius)
            {
                _masteryShopOpen = true;
                _masteryShopId++;
                _selectedMasteryPartySlot = 0;
                _masteryShopMessage = "Sandbox Mastery Atelier  ·  All hero Skill Masteries are FREE to awaken!";
                _masteryShopMessageKind = 0;
                _masteries.BeginVisit(Math.Max(1, frame.PartyCount));
                game.PlayUiSound(SfxLevelUp);
            }
        }
    }

    private void CloseHistoriathShop(IGameBridge game)
    {
        if (!_masteryShopOpen) return;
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

    private void SyncSandboxMemberMods(IGameBridge game, GameFrame frame)
    {
        Span<PartyMemberRuntimeMods> mods = stackalloc PartyMemberRuntimeMods[4];
        _runes.PopulateMemberMods(mods);
        _masteries.PopulateMemberMods(frame, mods, _activeTicks, offloadNativeStatuses: game.SupportsNativePlayerStatuses);
        if (_progression is not null)
            _rolan.PopulateMemberMods(mods, _progression, _sandboxGold, _activeTicks);
        game.SyncPartyMemberMods(mods, _activeTicks);
        _masteries.SyncNativeStatuses(game, frame, _activeTicks);
    }

    private int QueueSandboxMobs(IGameBridge game, GameFrame frame, int count, int bossModelId)
    {
        if (!frame.CombatAllowed || _pauseOwned || !Encounters.ValidPosition(frame.PlayerPosition)) return 0;
        int slotsFree = MaxSandboxMobs - (_spawned.Count + _pendingSpawns.Count);
        if (slotsFree <= 0) return 0;
        int toQueue = Math.Min(count, slotsFree);

        Vector3 anchor = game.TryGetTrainingDummy(out _, out var dummyPos)
            ? dummyPos
            : frame.PlayerPosition + new Vector3(0f, 0f, 5.5f);
        float deckY = frame.PlayerPosition.Y;

        int[] goblinModels = [0x0000, 0x0001, 0x0002, 0x0003, 0x0004];
        int queued = 0;
        for (int i = 0; i < toQueue; i++)
        {
            int model = bossModelId > 0 ? bossModelId : goblinModels[_random!.Next(goblinModels.Length)];
            float angle = (i * (MathF.Tau / Math.Max(1, toQueue))) + (_activeTicks % 12) * 0.35f;
            float dist = bossModelId > 0 ? 5.5f : 3.6f + (i % 3) * 1.1f;
            var pos = new Vector3(anchor.X + MathF.Cos(angle) * dist, deckY, anchor.Z + MathF.Sin(angle) * dist);
            if (Vector3.DistanceSquared(pos, frame.PlayerPosition) < 9f)
                pos = ComputeDeckOffset(game, frame.PlayerPosition, 5.2f, angle);
            int reqId = _newRequest();
            var req = new PendingMob(reqId, model, isBoss: bossModelId > 0, pos, level: 200, scale: bossModelId > 0 ? 0.8f : 1.0f, _activeTicks);
            var status = game.Spawn(req.RequestId, req.ModelId, req.Position, req.Level, req.Scale, out var key);
            if (status == SpawnStatus.Spawned)
            {
                _spawned.Add(new SandboxActor(key, req.ModelId, req.IsBoss, req.Position));
                queued++;
            }
            else if (status == SpawnStatus.Waiting)
            {
                _pendingSpawns.Add(req);
                queued++;
            }
        }
        return queued;
    }

    private void PumpPendingSpawns(IGameBridge game)
    {
        for (int i = _pendingSpawns.Count - 1; i >= 0; i--)
        {
            var req = _pendingSpawns[i];
            if (_activeTicks - req.StartedTick > SpawnTimeoutTicks)
            {
                game.CancelSpawn(req.RequestId);
                _pendingSpawns.RemoveAt(i);
                continue;
            }
            var status = game.Spawn(req.RequestId, req.ModelId, req.Position, req.Level, req.Scale, out var key);
            if (status == SpawnStatus.Spawned)
            {
                _spawned.Add(new SandboxActor(key, req.ModelId, req.IsBoss, req.Position));
                _pendingSpawns.RemoveAt(i);
            }
            else if (status == SpawnStatus.Rejected)
            {
                _pendingSpawns.RemoveAt(i);
            }
        }
    }

    private void RefreshLiveEnemies(IGameBridge game)
    {
        _live.Clear();
        _deaths.Clear();
        if (game.TryGetTrainingDummy(out var dummyKey, out var dummyPos))
            _live.Add(new LiveEnemy(dummyKey, dummyPos));

        for (int i = _spawned.Count - 1; i >= 0; i--)
        {
            var actor = _spawned[i];
            if (!game.TryRead(actor.Key, out var sample))
            {
                _spawned.RemoveAt(i);
                continue;
            }
            var pos = Encounters.ValidPosition(sample.Position) ? sample.Position : actor.LastPosition;
            if (sample.HitPoints <= 0)
            {
                _deaths.Add(new DefeatedEnemy(actor.ModelId, actor.IsBoss ? 1 : 0, pos));
                game.Retire(actor.Key);
                _spawned.RemoveAt(i);
                continue;
            }
            _spawned[i] = actor with { LastPosition = pos };
            _live.Add(new LiveEnemy(actor.Key, pos));
        }
    }

    private void ClearSpawnedEnemies(IGameBridge game)
    {
        foreach (var req in _pendingSpawns)
            game.CancelSpawn(req.RequestId);
        _pendingSpawns.Clear();
        foreach (var actor in _spawned)
            game.Retire(actor.Key);
        _spawned.Clear();
        _live.Clear();
        _deaths.Clear();
    }

    private static Vector3 ComputeDeckOffset(IGameBridge game, Vector3 playerPos, float distance, float angleOffset)
    {
        Vector3 dir = new(0f, 0f, 1f);
        if (game.TryGetTrainingDummy(out _, out var dummyPos))
        {
            var delta = dummyPos - playerPos;
            delta.Y = 0f;
            if (delta.LengthSquared() > 0.25f)
                dir = Vector3.Normalize(delta);
        }
        float c = MathF.Cos(angleOffset);
        float s = MathF.Sin(angleOffset);
        var rotated = new Vector3(dir.X * c - dir.Z * s, 0f, dir.X * s + dir.Z * c);
        return new Vector3(playerPos.X + rotated.X * distance, playerPos.Y, playerPos.Z + rotated.Z * distance);
    }

    private void SetBanner(string text, int kind)
    {
        _bannerText = text;
        _bannerKind = kind;
        _bannerExpiresTick = _activeTicks + BannerLifetimeTicks;
    }

    private HudState BuildInactiveHud(GameFrame frame) =>
        new(
            Visible: false,
            Status: string.Empty,
            ActiveSeconds: 0,
            DurationSeconds: RunDirector.DefaultDurationSeconds,
            Level: 0,
            Experience: 0,
            NextLevelExperience: 0,
            Enemies: 0,
            Bosses: 0,
            PartyCount: Math.Max(1, frame.PartyCount),
            Gold: 0,
            BankedGold: _profile.Snapshot.Currency,
            OfferId: _offerId,
            Rerolls: 0,
            Cards: [],
            Markers: [],
            AttackSlots: [],
            PassiveSlots: [],
            NativeRupies: frame.NativeRupies,
            HasNativeRupies: frame.HasNativeRupies,
            CompletedRuns: _profile.CompletedRunCount,
            TownName: string.IsNullOrEmpty(frame.LocationName) ? "Grandcypher Deck" : frame.LocationName,
            Sandbox: new TrainingSandboxState(
                Available: true,
                Active: false,
                DummyFound: false,
                AutoCastEnabled: true,
                ForceMulticast: false,
                CameraZoomEnabled: false,
                SpellRanks: [],
                SpellEvolved: [],
                PassiveRanks: [],
                SpawnedMobCount: 0,
                TotalRuneProcs: 0,
                SpellCasts: 0,
                SpellHits: 0,
                StatusNote: _statusNote),
            NativeMsp: frame.NativeMsp,
            HasNativeMsp: frame.HasNativeMsp,
            CustomMasteryStatuses: _masteries.BuildCustomMasteryStatuses(frame, _activeTicks),
            NativeHudHidden: frame.NativeMenuOpen,
            BossCutIn: _bossCutIn);

    private HudState BuildActiveHud(IGameBridge game, GameFrame frame)
    {
        var progression = _progression!;
        var spells = _spells!;
        _markers.Clear();
        if (frame.Ready)
        {
            _pickups!.AppendMarkers(game, _markers, _activeTicks);
            spells.AppendMarkers(game, _markers, _activeTicks);
            _runes.AppendMarkers(game, _markers, _activeTicks);
            _masteries.AppendMarkers(game, _markers, _activeTicks);
            if (_sieroExpiresTick > _activeTicks && !_runeShopOpen)
            {
                var pos = _sieroMerchantId != 0 && game.TryGetSierokartePosition(_sieroMerchantId, out var liveSiero)
                    ? liveSiero
                    : _sieroPosition;
                if (game.TryProject(pos + new Vector3(0f, 1.9f, 0f), out var norm))
                {
                    float remFrac = Math.Clamp((_sieroExpiresTick - _activeTicks) / (float)(RunDirector.SierokarteDurationTicks * 2), 0f, 1f);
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
                    float remFrac = Math.Clamp((_historiathExpiresTick - _activeTicks) / (float)(RunDirector.HistoriathDurationTicks * 2), 0f, 1f);
                    _markers.Add(new HudMarker(norm, MarkerKind.Historiath, remFrac));
                }
            }
        }

        int bossCount = 0;
        foreach (var a in _spawned) if (a.IsBoss) bossCount++;
        bool dummyFound = game.TryGetTrainingDummy(out _, out _);
        bool bannerActive = !string.IsNullOrEmpty(_bannerText) && _activeTicks < _bannerExpiresTick;
        var partyStats = progression.ComputePartyStats();
        var buildStats = frame.Build.Attack > 0 || frame.PlayerAttack <= 0
            ? frame.Build
            : frame.Build with { Attack = frame.PlayerAttack };

        var sandboxState = new TrainingSandboxState(
            Available: true,
            Active: true,
            DummyFound: dummyFound,
            AutoCastEnabled: spells.AutoCastEnabled,
            ForceMulticast: spells.ForceMulticast,
            CameraZoomEnabled: _cameraZoomEnabled,
            SpellRanks: progression.SnapshotSpellRanks(),
            SpellEvolved: progression.SnapshotSpellEvolved(),
            PassiveRanks: progression.SnapshotPassiveRanks(),
            SpawnedMobCount: _spawned.Count + _pendingSpawns.Count,
            TotalRuneProcs: _runes.TotalProcs,
            SpellCasts: spells.Casts,
            SpellHits: spells.Hits,
            StatusNote: _statusNote);

        return new HudState(
            Visible: true,
            Status: progression.Cards.Length > 0 ? "Training Sandbox · Draft" : _briefingOpen ? "Training Sandbox · Briefing" : "Training Sandbox",
            ActiveSeconds: _activeTicks * TickSeconds,
            DurationSeconds: RunDirector.DefaultDurationSeconds,
            Level: progression.Level,
            Experience: progression.Experience,
            NextLevelExperience: progression.NextLevelExperience,
            Enemies: _spawned.Count + (dummyFound ? 1 : 0),
            Bosses: bossCount,
            PartyCount: Math.Max(1, frame.PartyCount),
            Gold: _sandboxGold,
            BankedGold: _profile.Snapshot.Currency,
            OfferId: _offerId,
            Rerolls: progression.Rerolls,
            Cards: progression.Cards,
            Markers: _markers.ToArray(),
            AttackSlots: spells.AttackSlotSummaries(progression, _activeTicks),
            PassiveSlots: progression.PassiveSlotSummaries(),
            UsingNativeConfluxUi: false,
            Banner: bannerActive ? _bannerText : string.Empty,
            BannerKind: bannerActive ? _bannerKind : 0,
            StatsSummary: progression.FormatStatsSummary(),
            RerollAvailable: progression.Cards.Length > 0 && progression.CanReroll,
            BriefingOpen: _briefingOpen && _activeTreasure is null && !_runeShopOpen && !_masteryShopOpen && !_rolanShopOpen,
            Defeated: _defeated,
            BuildStats: buildStats,
            PartyStats: partyStats,
            SpellCooldownScale: progression.Cooldown,
            SpellAreaScale: progression.AreaScale,
            SpellBonusAmount: progression.BonusAmount,
            PickupRadius: progression.PickupRadius,
            Luck: progression.Luck,
            ActiveTreasure: _activeTreasure,
            ActiveRuneShop: _runeShopOpen ? _runes.BuildShopState(_runeShopId, frame, _selectedRunePartySlot, _runeShopMessage, _runeShopMessageKind) : null,
            PartyRunes: _runes.BuildPartyViews(frame, _activeTicks),
            SierokartePresent: _sieroExpiresTick > _activeTicks && !_runeShopOpen,
            SierokarteRemainingSeconds: _sieroExpiresTick > _activeTicks && !_runeShopOpen
                ? MathF.Max(0f, (_sieroExpiresTick - _activeTicks) * (float)TickSeconds)
                : 0f,
            SierokarteCutInId: _sieroCutInId,
            NativeRupies: frame.NativeRupies,
            HasNativeRupies: frame.HasNativeRupies,
            CompletedRuns: _profile.CompletedRunCount,
            TownName: "Grandcypher Deck",
            Sandbox: sandboxState,
            ActiveMasteryShop: _masteryShopOpen ? _masteries.BuildShopState(_masteryShopId, frame, _selectedMasteryPartySlot, _masteryShopMessage, _masteryShopMessageKind) : null,
            PartyMasteries: _masteries.BuildPartyViews(frame, _activeTicks),
            HistoriathPresent: _historiathExpiresTick > _activeTicks && !_masteryShopOpen,
            HistoriathRemainingSeconds: _historiathExpiresTick > _activeTicks && !_masteryShopOpen
                ? MathF.Max(0f, (_historiathExpiresTick - _activeTicks) * (float)TickSeconds)
                : 0f,
            HistoriathCutInId: _historiathCutInId,
            NativeMsp: frame.NativeMsp,
            HasNativeMsp: frame.HasNativeMsp,
            CustomMasteryStatuses: _masteries.BuildCustomMasteryStatuses(frame, _activeTicks),
            ActiveRolanShop: _rolanShopOpen
                ? _rolan.BuildShopState(
                    _rolanShopId,
                    progression,
                    vouchersOwned: 999,
                    usingRealVouchers: false,
                    voucherItemId: ExchangeCatalog.TransmarvelVoucherFallbackId,
                    voucherSpriteName: ExchangeCatalog.TransmarvelVoucherFallbackSprite,
                    phase2Unlocked: _rolanPhase2Open,
                    phase2RemainingSeconds: _rolanPhase2Open ? 0.0 : 300.0,
                    message: _rolanShopMessage,
                    messageKind: _rolanShopMessageKind) with { ShopRollRevealProgress = _forgeReveal.RevealProgress, ShopRollReveal = _forgeReveal.RevealPlan }
                : null,
            PartyShieldFractions: _rolan.SnapshotShieldFractions(Math.Max(1, frame.PartyCount)),
            LeaderShieldFraction: _rolan.GetShieldFraction(0),
            NativeHudHidden: frame.NativeMenuOpen,
            BossCutIn: _bossCutIn);
    }
}
