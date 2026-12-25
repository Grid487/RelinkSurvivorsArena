using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

internal sealed unsafe partial class NativeBridge : IGameBridge
{
    private const int QuestId = 0x40a332;
    internal const uint ArenaPhase = TrainingGate.ArenaPhase;
    internal const uint FolcaPhase = TrainingGate.FolcaPhase;
    internal const uint SeedhollowPhase = TrainingGate.SeedhollowPhase;
    internal const uint TrainingPhase = TrainingGate.TrainingPhase;
    internal const int TrainingQuestId = TrainingGate.TrainingQuestId;   // Sir Barrold Practice
    private const int PlayerStatGetterSlot = 322;     // BehaviorPlayerBase vtable slot of the stat-block getter (2.1.1)
    private const int Pl2000LinkedHandleOffset = 0x1ce50; // Pl2000 (Id Dragon Form): linked Pl1900 EntityHandle (2.1.1)
    private uint _lastDummyScanPhase;
    private const nint TrainingContextSentinel = 0x5452; // Permanently unmapped <0x10000 sentinel (never collides with heap QuestContext)
    private const int ObjectBehavior = 0x70;
    private const int ObjectHandle = 0x38;
    private const int ExHp = 0x150;
    private const int MaxSafePlayerMaxHp = 999_999_999;    // Safely below 2^31/2 so Relink's float32 vcvtsi2ss->vcvttss2si (0x140bcce88 / 0x1409e798f) never overflows to 0x80000000 -> 1
    private const int ExStatusOffset = 0xae0;            // BehaviorPlayerBase+0xae0 ExStatus subobject (vtable 0x1454e7f28 / slot0 0x140aef770)
    private const int MasteryStatusOriginTagBase = 0x7600; // Unique Chaos Survivors origin tag range (never collides with Relink skill/sigil IDs)

    // Player runtime stat offsets (BehaviorPlayerBase stat block at +0x153b0, verified v2.1.1)
    private const int StatMaxHpOffset = 0x153b4;
    private const int StatAtkOffset = 0x153b8;
    private const int StatDefOffset = 0x153bc;
    private const int StatCritRateOffset = 0x153c4;     // StatBlock + 0x14 (Crit Rate %)
    private const int StatSkillDmgOffset = 0x153d4;
    private const int StatNormalCapOffset = 0x153d8;
    private const int StatSkillCapOffset = 0x153e0;
    private const int StatSbaCapOffset = 0x153e4;
    private const int OvermasterySkillOffset = 0x1ad1c;
    private const int OvermasteryAtkOffset = 0x1ad20;
    private const int StatCritDmgOffset = 0x1ad24;      // StatBlock + 0x5974 (Crit Damage bonus %, read by CalcCritDmg)
    private const int StatAbilityCdrOffset = 0x1ad70;   // StatBlock + 0x59c0 (skill cooldown reduction %)
    private const int StatSbaGainOffset = 0x1ad88;      // StatBlock + 0x59d8 (SBA gain speed bonus %)
    private const int SigilListHeadOffset = 0x1b140;
    private const int StatMaxHpCacheOffset = 0x1b2a0; // StatBlock + 0x5ef0 (verified in StatBlock::Recalc 0xa3b73a, 2.1.1)
    private const int StatAtkCacheOffset = 0x1b2a4;   // StatBlock + 0x5ef4

    // HitParam offsets inside DamageApply / ExPlAttack (verified v2.0.6)
    private const int HitPositionOffset = 0x90;           // World hit position Vector4 (verified in ExDamage::vt[7] 0x141fba840; +0x80 is local knockback dir)
    private const int HitDamageOffset = 0xd4;
    private const int HitFlagsHiOffset = 0xec;            // Upper 32 bits of HitParam+0xe8 flags (0x10001000 skipped by vt[21] at 0x1409c3c6e)
    private const int HitAttackTypeFlagsOffset = 0xf0;    // Attack category flags (0x40000 = SBA hit, verified at 0x1409c206f)
    private const int HitIsCritOffset = 0x15d;
    private const int HitCritRateFracOffset = 0x2d8;    // Written by ExPlAttack::vt[11] at 0x1409c1b8a (1.0f = 100%)

    // Global Survivors quest camera framing: zoomed further back & elevated for wider horde visibility.
    private const float QuestCameraBackOffset = 17.5f;
    private const float QuestCameraHeightOffset = 9.5f;
    private const float QuestCameraTargetHeightOffset = 0.75f;
    internal const float SurvivorsDamageNumberScale = 0.5f;

    // QuestSystem result offsets (verified v2.0.6)
    private const int QsResultQuestIdOffset = 0x238;
    private const int QsRankOffset = 0xad4; // 0=C, 1=B, 2=A, 3=S, 4=S+, 5=S++
    private const int ForcedRankSPlus = 4;
    private const uint ExecuteReadWrite = 0x40;

    [Function(CallingConventions.Microsoft)]
    private delegate void Update(nint self);

    [Function(CallingConventions.Microsoft)]
    private delegate int FlowStateFn(nint self);

    [Function(CallingConventions.Microsoft)]
    private delegate void InholeAddFn(nint self, nint pullVec);

    [Function(CallingConventions.Microsoft)]
    private delegate nint PlacementUpdate(nint self, nint argument, nint r8, nint r9);

    [Function(CallingConventions.Microsoft)]
    private delegate void CommitViewProjFn(nint pRenderCam, float* pos, float* target, float* up, float rollRad, byte updateAudio, byte copyPrevMats);

    [Function(CallingConventions.Microsoft)]
    private delegate float PostCapDamageMultFn(nint exAttack, nint hitParam);

    [Function(CallingConventions.Microsoft)]
    private delegate byte NetSyncInitFn(nint self);

    [Function(CallingConventions.Microsoft)]
    private delegate int GetPlayerMaxHpFn(nint behavior);

    [Function(CallingConventions.Microsoft)]
    private delegate void HpBarUpdateFn(nint controller, float newRatio);

    [Function(CallingConventions.Microsoft)]
    private delegate void SummonGaugeAddPointFn(nint gauge, float delta);

    [Function(CallingConventions.Microsoft)]
    private delegate nint ExPlDamageApplyFn(nint exDamage, nint hitParam, int flag);

    [Function(CallingConventions.Microsoft)]
    private delegate void ExPlDamageModifyFn(nint exDamage, nint hitParam, int* pDamage, int flag);

    [Function(CallingConventions.Microsoft)]
    private delegate nint DamageApplyFn(nint victimExDamage, nint hitParam, nint r8, nint r9);

    [Function(CallingConventions.Microsoft)]
    private delegate byte RequestActionFn(nint behavior, int actionId, int branchKind, byte r9b, byte allowBranch);

    [Function(CallingConventions.Microsoft)]
    private delegate int Pl1100SelectComboFn(nint behavior, int branchKind, int nextActionId, int currentActionId);

    [Function(CallingConventions.Microsoft)]
    private delegate float IoScaleCastTimeFn(nint exCastSpell, float duration);

    [Function(CallingConventions.Microsoft)]
    private delegate ulong GetMinHpFn(nint behavior);

    [Function(CallingConventions.Microsoft)]
    private delegate void BehaviorPlayerCreateShotFn(nint behavior, nint shotParam, int shotId, nint ownerTag);

    [Function(CallingConventions.Microsoft)]
    private delegate void DamagePopupFn(byte* param);

    [Function(CallingConventions.Microsoft)]
    private delegate int BgmPostEventFn(byte* eventName, uint flags);

    [Function(CallingConventions.Microsoft)]
    private delegate uint WwisePostEventByNameFn(byte* eventName, nint gameObj, uint flags);

    [Function(CallingConventions.Microsoft)]
    private delegate uint PlaySeByNameFn(byte* eventName, uint a2, nint a3);

    [Function(CallingConventions.Microsoft)]
    private delegate void PlayQuestStartTelopFn();

    [Function(CallingConventions.Microsoft)]
    private delegate void OrderQuestFn(nint questCounterMgr, int questId);

    [Function(CallingConventions.Microsoft)]
    private delegate void ExEmCoolTimeUpdateFn(nint coolTime, float dt);

    private readonly record struct GaugeTweenSnapshot(bool Active, float Start, float Elapsed, float Duration, float Delay);

    private readonly record struct PartySlot(int Slot, EntityHandle Handle, nint Behavior, nint StatOwner);

    private sealed class PartyBaseline
    {
        public required EntityHandle StatHandle;
        public required nint StatOwner;
        public required ulong BaseMaxHp;
        public required int BaseStatMaxHp;
        public required int BaseAtk;
        public required float BaseDef;
        public required float BaseCritRate;
        public required float BaseCritDmg;
        public required float BaseSkillDmg;
        public required float BaseNormalCap;
        public required float BaseSkillCap;
        public required float BaseSbaCap;
        public required float BaseAbilityCdr;
        public required float BaseSbaGain;
        public ulong LastAppliedMaxHp;
        public ulong LastObservedHp;
        public double RecoveryCarry;
        public double RegenPulseTimer;
        public double DamageGraceTimer;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct StatusAddResult
    {
        [FieldOffset(0)] public byte WasExisting;
        [FieldOffset(8)] public nint StatusPtr;
    }

    private readonly NativeSymbols _symbols;
    private readonly Action<IGameBridge, double> _onFrame;
    private readonly Action<string> _log;
    private readonly NativeConfluxUi _conflux;
    private readonly NativeMainMenu _mainMenu;
    private readonly Dictionary<ActorKey, PartyBaseline> _partyBaselines = [];
    private readonly HashSet<NativePlayerStatusKind>[] _appliedMasteryStatuses = [[], [], [], []];
    private readonly Dictionary<int, int>[] _appliedUniqueStatusStacks = [new(), new(), new(), new()];
    private bool _firstNativeMasteryStatusLogged;
    private IHook<Update>? _stageHook, _treeHook, _camAppHook, _netSyncSendHpHook;
    private IHook<FlowStateFn>? _resultEnterHook;
    private IHook<InholeAddFn>? _inholeAddHook, _netSyncSlot20Hook, _netSyncSlot16Hook, _netSyncSlot18Hook, _netSyncSlot23Hook;
    private IHook<NetSyncInitFn>? _netSyncEmInitHook, _netSyncPlInitHook;
    private IHook<PlacementUpdate>? _placementHook, _pairHook;
    private IHook<CommitViewProjFn>? _commitViewProjHook;
    private IHook<PostCapDamageMultFn>? _postCapDamageMultHook, _getCritDamageMultHook, _summonPostCapMultHook;
    private IHook<ExPlDamageApplyFn>? _exPlDamageApplyHook;
    private IHook<ExPlDamageModifyFn>? _exPlDamageModifyHook;
    private IHook<DamageApplyFn>? _damageApplyHook;
    private IHook<RequestActionFn>? _requestActionHook;
    private IHook<Pl1100SelectComboFn>? _pl1100SelectComboHook;
    private IHook<IoScaleCastTimeFn>? _ioScaleCastTimeHook;
    private IHook<GetMinHpFn>? _em7600GetMinHpHook;
    private IHook<GetPlayerMaxHpFn>? _playerMaxHpHook;
    private IHook<HpBarUpdateFn>? _hpBarHealHook, _hpBarDamageHook;
    private IHook<SummonGaugeAddPointFn>? _summonGaugeAddHook;
    private IHook<BehaviorPlayerCreateShotFn>? _createShotHook;
    private IHook<DamagePopupFn>? _damagePopupHook;
    private IHook<BgmPostEventFn>? _bgmPostEventHook;
    private IHook<WwisePostEventByNameFn>? _wwisePostEventHook;
    private IHook<PlaySeByNameFn>? _playSeByNameHook;
    private IHook<PlayQuestStartTelopFn>? _playQuestStartTelopHook;
    private IHook<OrderQuestFn>? _orderQuestHook;
    private IHook<ExEmCoolTimeUpdateFn>? _emCoolTimeUpdateHook;
    private int _questCounterPromptPending;
    private volatile bool _questCounterOrdered; // from the order until the player leaves town
    private volatile bool _inTownForMenu;
    private volatile float _enemyDamageMultiplier = 1f;
    private volatile float _enemyCoolTimeRate = 1f;
    private volatile int _extraMobAttackTokens;
    private int _mobTokensGrantedThisFrame;
    private volatile bool _em7600Present;
    private bool _em7600BgmSuppressedLogged;
    private uint _lastLoggedTownPhase;
    private sealed record TownBgmCapture(uint Phase, string EventName);
    private nint _stageBgmOverrideAnsi;
    private string? _stageBgmOverrideName;
    private readonly Dictionary<string, nint> _bgmAnsiCache = new(StringComparer.Ordinal);
    private TownBgmCapture? _lastTownBgm;
    private long _nextBgmRedirectLogMs;
    private bool _disposed;
    [ThreadStatic] private static bool t_invokingStageBgm;
    private bool _questStartTelopPlayed, _questStartTelopDeferred, _invokingQuestStartTelop;
    private long _questReadyAt;
    private nint[] _partyBehaviorPtrs = [];
    private (int Slot, nint Behavior, nint StatOwner)[] _partySlotBehaviors = [];
    private int _netSyncNullGuards;
    private string _activeHooksSummary = string.Empty;
    [ThreadStatic] private static bool t_inSurvivorsCamGame;
    [ThreadStatic] private static nint t_survivorsCamApp;
    [ThreadStatic] private static nint t_deferredCritHitParam;
    [ThreadStatic] private static float t_deferredCritDmgFrac;
    [ThreadStatic] private static nint t_currentDamageVictimBeh;
    [ThreadStatic] private static bool t_inExtraShot;
    private readonly int[] _tweyenMultilockCastPending = new int[4];
    private readonly int[] _ioMaxChargeArmed = new int[4];
    private readonly HashSet<ulong> _pl1100LoggedTransitions = [];
    private int _stageThread;
    private bool _updatingStage, _pumpingPlacement, _paused, _ready, _unsupported, _faulted, _ending;
    private bool _damageUncapPatched, _playerEnteredArena, _summonsRefreshedBannerPending, _summonActive;
    private volatile bool _placementActive, _carriersActive, _combatHooksActive;
    private volatile float _sbaDamageBonusPercent;
    private volatile float _skillDamageBonusPercent;
    private volatile float _summonDamageBonusPercent;
    private volatile float _normalAttackDamageBonusPercent;
    private bool _reportedParty, _reportedStage, _playerEstablished;
    private bool _trainingAvailable, _trainingActive, _trainingCameraZoom, _trainingCleanupPending;
    // Objects a faulted session left behind. The bridge is off, but its horde must not outlive the restored party stats.
    private nint _faultCleanupContext;
    private uint _faultCleanupPhase;
    private EntityHandle _trainingDummyHandle;
    private nint _trainingDummyBeh, _trainingDummyHpVt, _trainingDummyDamageFn;
    private Vector3 _trainingDummyPos;
    private ulong _trainingDummyMaxHp = 1;
    private long _nextDummyScan;
    private int _reportedSignals;
    private long _lastFrame;
    private long _directorFrame, _directorFrameCount; // nonzero only while the run director handles one frame (see TryRead)
    private nint _context;
    private nint _player;
    private nint _playerObject;

    private nint ActiveOwnerContext => _trainingActive ? TrainingContextSentinel : _context;
    private bool IsCombatSessionActive => _trainingActive ? (_trainingAvailable && !_faulted && !_unsupported) : ScopedQuest(_context);
    private bool IsCombatFrame => Frame.InQuest || (_trainingActive && Frame.IsTraining);

    public GameFrame Frame { get; private set; }
    public string? GameDirectory { get; } = Path.GetDirectoryName(Environment.ProcessPath);
    public bool CanPause => true;
    public bool CanDamage => _symbols.DamageVerified;
    public bool CanUseNativeConfluxUi => _conflux.IsAvailable;
    public bool HasPhysicalTreasureChests => _symbols.TreasureChestVerified;
    public bool SupportsNativePlayerStatuses => _symbols.PlayerStatusVerified;
    public bool CanInsertMainMenu => _inTownForMenu && !_faulted && !_unsupported;

    public void InstallMainMenuHooks(
        IReloadedHooks hooks,
        Func<bool> canInsert,
        Func<bool> shouldShowBadge,
        Func<string>? describeIneligible = null) =>
        _mainMenu.InstallHooks(hooks, canInsert, shouldShowBadge, describeIneligible);
    private bool OnGameThread => Volatile.Read(ref _stageThread) == GetCurrentThreadId();
    private bool OnStageThread => _updatingStage && OnGameThread;

    private NativeBridge(NativeSymbols symbols, Action<IGameBridge, double> onFrame, Action<string> log)
    {
        _symbols = symbols;
        _onFrame = onFrame;
        _log = log;
        _pendingEffects = new EffectPlacement(LoadCombatAnchor, IsAssetReady, WaitingForSpellBank,
            TryCreateSpellEffect, ReleaseAssetHandle, log);
        _conflux = new NativeConfluxUi(symbols, log);
        _mainMenu = NativeMainMenu.CreateForCurrentProcess(log);
        BindRoster();
    }

    public static NativeBridge? Install(IReloadedHooks hooks, Action<IGameBridge, double> onFrame, Action<string> log, bool enableNativeConfluxUi)
    {
        try
        {
            var symbols = NativeSymbols.Resolve(log);
            if (symbols is null) return null;
            var bridge = new NativeBridge(symbols, onFrame, log);
            if (bridge._roster.Count == 0)
            {
                log("no supported enemy class bindings were found");
                return null;
            }
            // Assign first, activate second: the game may call a detour from another thread the moment it is live.
            (bridge._treeHook = hooks.CreateHook<Update>(bridge.OnTreeUpdate, (long)symbols.TreeUpdate)).Activate();
            (bridge._placementHook = hooks.CreateHook<PlacementUpdate>(bridge.OnPlacementUpdate, (long)symbols.PlacementUpdate)).Activate();
            (bridge._pairHook = hooks.CreateHook<PlacementUpdate>(bridge.OnHitPair, (long)symbols.HitPairTest)).Activate();
            if (symbols.CameraAppUpdate != 0 && symbols.CommitViewProj != 0)
            {
                (bridge._camAppHook = hooks.CreateHook<Update>(bridge.OnCameraAppUpdate, (long)symbols.CameraAppUpdate)).Activate();
                (bridge._commitViewProjHook = hooks.CreateHook<CommitViewProjFn>(bridge.OnCommitViewProj, (long)symbols.CommitViewProj)).Activate();
            }
            if (symbols.ExPlayerInholeAdd != 0)
                (bridge._inholeAddHook = hooks.CreateHook<InholeAddFn>(bridge.OnExPlayerInholeAdd, (long)symbols.ExPlayerInholeAdd)).Activate();
            if (symbols.ReceptionQuestResultEnter != 0)
                (bridge._resultEnterHook = hooks.CreateHook<FlowStateFn>(bridge.OnReceptionQuestResultEnter, (long)symbols.ReceptionQuestResultEnter)).Activate();
            bridge._gatekeeperHookFactory = hooks;
            if (symbols.ExPlAttackPostCapMult != 0)
                (bridge._postCapDamageMultHook = hooks.CreateHook<PostCapDamageMultFn>(bridge.OnPostCapDamageMult, (long)symbols.ExPlAttackPostCapMult)).Activate();
            if (symbols.GetCritDamageMult != 0 && bridge._postCapDamageMultHook is not null)
                (bridge._getCritDamageMultHook = hooks.CreateHook<PostCapDamageMultFn>(bridge.OnGetCritDamageMult, (long)symbols.GetCritDamageMult)).Activate();
            if (symbols.SummonExAttackPostCapMult != 0)
                (bridge._summonPostCapMultHook = hooks.CreateHook<PostCapDamageMultFn>(bridge.OnSummonPostCapDamageMult, (long)symbols.SummonExAttackPostCapMult)).Activate();
            if (symbols.ExPlDamageApply != 0)
                (bridge._exPlDamageApplyHook = hooks.CreateHook<ExPlDamageApplyFn>(bridge.OnExPlDamageApply, (long)symbols.ExPlDamageApply)).Activate();
            if (symbols.ExPlDamageModify != 0)
                (bridge._exPlDamageModifyHook = hooks.CreateHook<ExPlDamageModifyFn>(bridge.OnExPlDamageModify, (long)symbols.ExPlDamageModify)).Activate();
            if (symbols.DamageApply != 0)
                (bridge._damageApplyHook = hooks.CreateHook<DamageApplyFn>(bridge.OnDamageApply, (long)symbols.DamageApply)).Activate();
            if (symbols.RequestAction != 0)
                (bridge._requestActionHook = hooks.CreateHook<RequestActionFn>(bridge.OnRequestAction, (long)symbols.RequestAction)).Activate();
            if (symbols.Pl1100SelectComboAction != 0)
                (bridge._pl1100SelectComboHook = hooks.CreateHook<Pl1100SelectComboFn>(bridge.OnPl1100SelectComboAction, (long)symbols.Pl1100SelectComboAction)).Activate();
            if (symbols.IoScaleCastTime != 0)
                (bridge._ioScaleCastTimeHook = hooks.CreateHook<IoScaleCastTimeFn>(bridge.OnIoScaleCastTime, (long)symbols.IoScaleCastTime)).Activate();
            if (symbols.Em7600HpClampFixVerified && symbols.Em7600GetMinHp != 0)
                (bridge._em7600GetMinHpHook = hooks.CreateHook<GetMinHpFn>(bridge.OnEm7600GetMinHp, (long)symbols.Em7600GetMinHp)).Activate();
            if (symbols.PlayerMaxHpFormula != 0)
                (bridge._playerMaxHpHook = hooks.CreateHook<GetPlayerMaxHpFn>(bridge.OnGetPlayerMaxHp, (long)symbols.PlayerMaxHpFormula)).Activate();
            if (symbols.HpBarUpdateHeal != 0)
                (bridge._hpBarHealHook = hooks.CreateHook<HpBarUpdateFn>(bridge.OnHpBarUpdateHeal, (long)symbols.HpBarUpdateHeal)).Activate();
            if (symbols.HpBarUpdateDamage != 0)
                (bridge._hpBarDamageHook = hooks.CreateHook<HpBarUpdateFn>(bridge.OnHpBarUpdateDamage, (long)symbols.HpBarUpdateDamage)).Activate();
            if (symbols.SummonSystemVerified && symbols.SummonGaugeAddPoint != 0)
                (bridge._summonGaugeAddHook = hooks.CreateHook<SummonGaugeAddPointFn>(bridge.OnSummonGaugeAddPoint, (long)symbols.SummonGaugeAddPoint)).Activate();
            if (symbols.BehaviorPlayerCreateShot != 0)
                (bridge._createShotHook = hooks.CreateHook<BehaviorPlayerCreateShotFn>(bridge.OnBehaviorPlayerCreateShot, (long)symbols.BehaviorPlayerCreateShot)).Activate();
            if (symbols.DamagePopupScaleVerified && symbols.DamagePopup != 0)
                (bridge._damagePopupHook = hooks.CreateHook<DamagePopupFn>(bridge.OnDamagePopup, (long)symbols.DamagePopup)).Activate();
            if (symbols.BgmPostEvent != 0)
                (bridge._bgmPostEventHook = hooks.CreateHook<BgmPostEventFn>(bridge.OnBgmPostEvent, (long)symbols.BgmPostEvent)).Activate();
            if (symbols.WwisePostEventByName != 0)
                (bridge._wwisePostEventHook = hooks.CreateHook<WwisePostEventByNameFn>(bridge.OnWwisePostEventByName, (long)symbols.WwisePostEventByName)).Activate();
            if (symbols.PlaySeByName != 0)
                (bridge._playSeByNameHook = hooks.CreateHook<PlaySeByNameFn>(bridge.OnPlaySeByName, (long)symbols.PlaySeByName)).Activate();
            if (symbols.PlayQuestStartTelop != 0)
                (bridge._playQuestStartTelopHook = hooks.CreateHook<PlayQuestStartTelopFn>(bridge.OnPlayQuestStartTelop, (long)symbols.PlayQuestStartTelop)).Activate();
            if (symbols.QuestCounterVerified && symbols.OrderQuest != 0)
                (bridge._orderQuestHook = hooks.CreateHook<OrderQuestFn>(bridge.OnOrderQuest, (long)symbols.OrderQuest)).Activate();
            if (symbols.EmCoolTimeVerified && symbols.ExEmCoolTimeUpdate != 0)
                (bridge._emCoolTimeUpdateHook = hooks.CreateHook<ExEmCoolTimeUpdateFn>(bridge.OnExEmCoolTimeUpdate, (long)symbols.ExEmCoolTimeUpdate)).Activate();
            if (symbols.NetSyncSendHp != 0)
                (bridge._netSyncSendHpHook = hooks.CreateHook<Update>(bridge.OnNetSyncSendHp, (long)symbols.NetSyncSendHp)).Activate();
            if (symbols.NetSyncSlot20 != 0)
                (bridge._netSyncSlot20Hook = hooks.CreateHook<InholeAddFn>(bridge.OnNetSyncSlot20, (long)symbols.NetSyncSlot20)).Activate();
            if (symbols.NetSyncSlot16 != 0)
                (bridge._netSyncSlot16Hook = hooks.CreateHook<InholeAddFn>(bridge.OnNetSyncSlot16, (long)symbols.NetSyncSlot16)).Activate();
            if (symbols.NetSyncSlot18 != 0)
                (bridge._netSyncSlot18Hook = hooks.CreateHook<InholeAddFn>(bridge.OnNetSyncSlot18, (long)symbols.NetSyncSlot18)).Activate();
            if (symbols.NetSyncSlot23 != 0)
                (bridge._netSyncSlot23Hook = hooks.CreateHook<InholeAddFn>(bridge.OnNetSyncSlot23, (long)symbols.NetSyncSlot23)).Activate();
            if (symbols.NetSyncEmInit != 0)
                (bridge._netSyncEmInitHook = hooks.CreateHook<NetSyncInitFn>(bridge.OnNetSyncEmInit, (long)symbols.NetSyncEmInit)).Activate();
            if (symbols.NetSyncPlInit != 0)
                (bridge._netSyncPlInitHook = hooks.CreateHook<NetSyncInitFn>(bridge.OnNetSyncPlInit, (long)symbols.NetSyncPlInit)).Activate();
            bridge._stageHook = hooks.CreateHook<Update>(bridge.OnStageUpdate, (long)symbols.StageUpdate);
            if (enableNativeConfluxUi) bridge._conflux.Install(hooks);
            bridge._stageHook.Activate();
            var netGuards = (bridge._netSyncSendHpHook is not null ? 1 : 0) + (bridge._netSyncSlot20Hook is not null ? 1 : 0) +
                (bridge._netSyncSlot16Hook is not null ? 1 : 0) + (bridge._netSyncSlot18Hook is not null ? 1 : 0) +
                (bridge._netSyncSlot23Hook is not null ? 1 : 0) + (bridge._netSyncEmInitHook is not null ? 1 : 0) +
                (bridge._netSyncPlInitHook is not null ? 1 : 0);
            var hpTweenHooks = (bridge._hpBarHealHook is not null ? 1 : 0) + (bridge._hpBarDamageHook is not null ? 1 : 0);
            bridge._activeHooksSummary =
                $"{(symbols.DamageUncapVerified ? "Uncap " : "")}{(bridge._postCapDamageMultHook is not null ? "Crit/SBA " : "")}" +
                $"{(bridge._playerMaxHpHook is not null ? (hpTweenHooks == 2 ? "HpBar+Tween " : "HpBar ") : "")}{(symbols.EmAttackModeVerified ? "BossAI " : "")}" +
                $"{(netGuards > 0 ? $"NetGuard({netGuards}) " : "")}{(bridge._commitViewProjHook is not null ? "Cam " : "")}" +
                $"{(bridge._requestActionHook is not null ? "AutoJust " : "")}{(bridge._ioScaleCastTimeHook is not null ? "IoFastCast " : "")}" +
                $"{(bridge._damageApplyHook is not null ? "VictimPos " : "")}" +
                $"{(bridge._inholeAddHook is not null ? "Inhole " : "")}{(bridge._resultEnterHook is not null ? "RankS+" : "")}".Trim();
            log($"native 2.1.1 bindings ready for {QuestId:x6}/p{ArenaPhase:x3}; roster {bridge._roster.Count}, pause {bridge.CanPause}, damage {bridge.CanDamage}, uncap {symbols.DamageUncapVerified}, critOverflow {bridge._postCapDamageMultHook is not null}, critDmgUncap {bridge._getCritDamageMultHook is not null}, summonDmg {bridge._summonPostCapMultHook is not null}, runeEvents {bridge._exPlDamageApplyHook is not null}, dmgReduce {bridge._exPlDamageModifyHook is not null}, victimPos {bridge._damageApplyHook is not null}, autoJust {bridge._requestActionHook is not null}, pl1100Just {bridge._pl1100SelectComboHook is not null}, ioFastCast {bridge._ioScaleCastTimeHook is not null}, eugenTriShot {bridge._createShotHook is not null}, versaFix {bridge._em7600GetMinHpHook is not null}, hpBar {bridge._playerMaxHpHook is not null}, hpTween {hpTweenHooks}/2, bossAttackMode {symbols.EmAttackModeVerified}, netGuards {netGuards}/7, vfx {symbols.SpellEffectsVerified}, chest3d {symbols.TreasureChestVerified}, xp3d {symbols.XpCrystalVerified}, siero3d {symbols.SierokarteVerified}, historiath3d {symbols.HistoriathVerified}, rolan3d {symbols.RolanVerified}, roulette3d {symbols.BaRouletteVerified}, rupies {symbols.RupieWalletVerified}, msp {symbols.MspWalletVerified}, itemExchange {symbols.ItemExchangeVerified}, itemSpend {symbols.ItemSpendVerified}, dmgPopupScale {bridge._damagePopupHook is not null}, bgmGuard {bridge._bgmPostEventHook is not null && bridge._wwisePostEventHook is not null}, questStartTelop {bridge._playQuestStartTelopHook is not null}, questCounter {bridge._orderQuestHook is not null}, emCoolTime {bridge._emCoolTimeUpdateHook is not null}, heroId {symbols.HeroObjectIdVerified}, atkFlags {symbols.AttackCategoryFlagsVerified}, potionGrant {symbols.PotionGrantVerified}, conflux {bridge.CanUseNativeConfluxUi}, projection {symbols.CameraProject != 0}, camOffset {bridge._commitViewProjHook is not null}, inholeGuard {bridge._inholeAddHook is not null}, rankSPlus {bridge._resultEnterHook is not null}, skillCdr {symbols.AbilityCooldownStatVerified}, sbaGain {symbols.SbaGainStatVerified}");
            return bridge;
        }
        catch (Exception e)
        {
            log($"native bridge installation failed ({e.GetType().Name}: {e.Message})");
            return null;
        }
    }

    private void OnStageUpdate(nint stage)
    {
        var thread = GetCurrentThreadId();
        Interlocked.CompareExchange(ref _stageThread, thread, 0);
        if (_updatingStage || !OnGameThread)
        {
            _stageHook!.OriginalFunction(stage);
            return;
        }
        _updatingStage = true;
        var freeze = false;
        long stageStart = (_context != 0 || _trainingActive) ? Stopwatch.GetTimestamp() : 0;
        try
        {
            PumpStage();
            if (_paused && IsCombatFrame && Frame.Ready && !Frame.PermanentDefeat && !StageBlocked())
            {
                if (TryActiveCamera(out var camera) && ReadMemory(camera + 0x1b0, out byte active) && active != 0)
                    ((delegate* unmanaged<void>)_symbols.CameraUpdate)();
                freeze = true;
            }
            if (stageStart != 0 && _slowStageLogs < 5)
            {
                double stageMs = Stopwatch.GetElapsedTime(stageStart, Stopwatch.GetTimestamp()).TotalMilliseconds;
                if (stageMs >= 40.0)
                {
                    _slowStageLogs++;
                    _log($"hitch diagnostic (OnStageUpdate #{_slowStageLogs}): {stageMs:F1}ms (actors={_actors.Count}, created={_contextEnemiesCreated}, paused={_paused})");
                }
            }
        }
        catch (Exception e)
        {
            Fault(e);
        }
        finally
        {
            InputBlock.NoteStage(freeze);
            try { if (!freeze) _stageHook!.OriginalFunction(stage); }
            finally { _updatingStage = false; }
        }
    }

    private nint OnPlacementUpdate(nint self, nint argument, nint r8, nint r9)
    {
        // Sibling of StageUpdate in the main frame; its native caller owns spawn-safe TLS.
        bool needVfx = HasVfxDebugWork;
        bool needDeferredReleases = _deferredAssetReleaser.PendingCount > 0;
        if ((!_placementActive && !needVfx && !needDeferredReleases && _faultCleanupContext == 0) || !OnGameThread || _pumpingPlacement)
            return _placementHook!.OriginalFunction(self, argument, r8, r9);
        _pumpingPlacement = true;
        try
        {
            bool blocked = StageBlocked();
            nint ownerCtx = ActiveOwnerContext;
            if (ownerCtx != 0 && IsCombatSessionActive)
            {
                bool inQuest = _context != 0 && ScopedQuest(_context);
                bool frozen = (blocked || _paused) && !_ending;
                ShiftFrozenTimers(ownerCtx, frozen);
                if (!blocked)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    double reqMs = 0, fxMs = 0, earlyMs = 0, vfxQMs = 0, propsMs = 0, defRelMs = 0;
                    bool canCreate = CanCreateObject();
                    if (canCreate)
                    {
                        if (inQuest && !_ending)
                        {
                            long tEarly = Stopwatch.GetTimestamp();
                            PumpEarlyMobPreload();
                            earlyMs = Stopwatch.GetElapsedTime(tEarly, Stopwatch.GetTimestamp()).TotalMilliseconds;
                        }
                        if (!_ending && !_faulted && !_unsupported && _symbols.SpellEffectsVerified)
                        {
                            long tVfxQ = Stopwatch.GetTimestamp();
                            PumpDemandedVfxBanks();
                            vfxQMs = Stopwatch.GetElapsedTime(tVfxQ, Stopwatch.GetTimestamp()).TotalMilliseconds;
                        }
                    }
                    if (!_faulted && !_unsupported && IsCombatFrame)
                    {
                        if (inQuest) UpdateCarriers();
                        if (!_ending && Frame.CombatAllowed && !_paused)
                        {
                            long tReq = Stopwatch.GetTimestamp();
                            PumpRequests();
                            long tFx = Stopwatch.GetTimestamp();
                            reqMs = Stopwatch.GetElapsedTime(tReq, tFx).TotalMilliseconds;
                            PumpPendingEffects();
                            fxMs = Stopwatch.GetElapsedTime(tFx, Stopwatch.GetTimestamp()).TotalMilliseconds;
                            PumpDragonFormWakeups(ownerCtx);
                            if (inQuest) PumpStrayEnemyLevels();
                        }
                    }
                    if (canCreate)
                    {
                        PumpRetirement(ownerCtx, frozen);
                        PumpActiveEffects(ownerCtx, frozen);
                        long tProps = Stopwatch.GetTimestamp();
                        PumpTreasureChests(ownerCtx, frozen);
                        PumpXpShards(ownerCtx, frozen);
                        PumpSierokarte(ownerCtx, frozen);
                        PumpHistoriath(ownerCtx, frozen);
                        PumpRolanBeacons(ownerCtx, frozen);
                        PumpWagerAltars(ownerCtx, frozen);
                        propsMs = Stopwatch.GetElapsedTime(tProps, Stopwatch.GetTimestamp()).TotalMilliseconds;
                    }
                    long tDef = Stopwatch.GetTimestamp();
                    PumpDeferredAssetReleases();
                    long tEnd = Stopwatch.GetTimestamp();
                    defRelMs = Stopwatch.GetElapsedTime(tDef, tEnd).TotalMilliseconds;
                    double totalMs = Stopwatch.GetElapsedTime(t0, tEnd).TotalMilliseconds;
                    if (totalMs >= 40.0 && _slowPlacementLogs < 5)
                    {
                        _slowPlacementLogs++;
                        _log($"hitch diagnostic (OnPlacementUpdate #{_slowPlacementLogs}): {totalMs:F1}ms (req={reqMs:F1}ms, fx={fxMs:F1}ms, early={earlyMs:F1}ms, vfxQ={vfxQMs:F1}ms, props={propsMs:F1}ms, defRel={defRelMs:F1}ms, actors={_actors.Count}, created={_contextEnemiesCreated})");
                    }
                }
            }
            else if (_trainingCleanupPending && !blocked && CanCreateObject())
            {
                PumpSessionCleanup(TrainingContextSentinel);
                if (!HasPendingObjects(TrainingContextSentinel))
                {
                    _trainingCleanupPending = false;
                    if (_context == 0 && !_trainingActive)
                        _placementActive = false;
                }
            }
            else if (_faultCleanupContext != 0)
            {
                PumpFaultCleanup(blocked);
            }
            else if (!blocked)
            {
                PumpDeferredAssetReleases();
            }
            if (needVfx && !blocked)
            {
                bool vfxFrozen = ActiveOwnerContext != 0 && _paused && !_ending;
                PumpVfxDebug(vfxFrozen);
            }
        }
        catch (Exception e) { Fault(e); }
        finally { _pumpingPlacement = false; }
        return _placementHook!.OriginalFunction(self, argument, r8, r9);
    }

    private void PumpStage()
    {
        Volatile.Write(ref _mobTokensGrantedThisFrame, 0);
        var now = Stopwatch.GetTimestamp();
        var dt = _lastFrame == 0 ? 0 : Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds;
        _lastFrame = now;

        var current = CurrentContext(out var id);
        var isTarget = current != 0 && id == QuestId;
        var phase = ReadMemory(_symbols.Phase, out uint loaded) ? loaded : 0;
        var offline = IsOffline();
        var blocked = StageBlocked();
        ObserveVfxDebugPhase(phase);
        if (HasVfxDebugWork && !blocked && CanCreateObject())
            PumpVfxDebug(_context != 0 && _paused && !_ending);

        if (_context != 0 && (!isTarget || current != _context || phase != ArenaPhase))
        {
            LeaveContext();
            Publish(default, 0);
            dt = 0;
        }
        PruneActors();
        PruneInactiveEffects();
        if (!blocked) PumpDeferredAssetReleases();

        if (!isTarget || phase != ArenaPhase || !offline || _faulted || _unsupported)
        {
            if (isTarget && !_reportedStage && phase != 0 && phase != ArenaPhase && !blocked)
            {
                _reportedStage = true;
                _log($"quest {QuestId:x6} is waiting for p{ArenaPhase:x3}; observed p{phase:x3}");
            }
            if (isTarget && !offline && !_reportedParty && !blocked)
            {
                _reportedParty = true;
                _log("Survivors requires an initialized offline session");
            }
            if (_context != 0 && !offline) LeaveContext();

            // Sir Barrold Practice / Training mode on Grandcypher Deck (pe90 / Em2700)
            bool trainingCandidate = IsTrainingCandidate(isTarget, offline, _faulted, _unsupported, phase, current != 0, id);
            if (phase != _lastDummyScanPhase)
            {
                _lastDummyScanPhase = phase;
                _nextDummyScan = 0;
            }
            bool dummyLive = trainingCandidate && RefreshTrainingDummy();
            bool inTrainingStage = trainingCandidate && (phase == TrainingPhase || dummyLive);
            _trainingAvailable = inTrainingStage;
            if (!inTrainingStage)
            {
                if (_trainingActive) LeaveTrainingSandbox(stageExit: true);
                ClearTrainingDummy(resetScanTimer: false);
                bool isTown = TrainingGate.IsTownPhase(phase);
                bool hasPlayer = isTown && TryGetPlayer(out _, out _);
                var canShop = isTown && !blocked && offline && current == 0 && hasPlayer;
                if (!isTown) _questCounterOrdered = false;
                // The counter's own menu can count as "blocked", so an ordered quest only waits for fades and loads.
                bool canPickDifficulty = canShop || (_questCounterOrdered && isTown && offline && current == 0 && hasPlayer && !StageLoading());
                if (_questCounterOrdered && canPickDifficulty && !canShop && Volatile.Read(ref _questCounterPromptPending) != 0)
                    _log("quest counter menu blocks town menus; opening the difficulty selector over it");
                if (isTown && phase != _lastLoggedTownPhase && canShop)
                {
                    _lastLoggedTownPhase = phase;
                    _log($"town: {TrainingGate.TownNameForPhase(phase)} (0x{phase:x3}) ready for F4 hub");
                }
                else if (!isTown)
                {
                    _lastLoggedTownPhase = 0;
                }
                bool inTownSafe = isTown && offline && current == 0 && hasPlayer && !StageLoading();
                _inTownForMenu = inTownSafe;
                if (!inTownSafe)
                    _mainMenu.TryConsumeOpenRequest();
                bool escMenuOpen = inTownSafe && (_mainMenu.IsMenuOpen() || _mainMenu.HasPendingOpenRequest);
                bool canReadWallet = canShop || escMenuOpen;
                long townRupies = canReadWallet ? GetNativeRupies() : 0;
                bool hasTownRupies = canReadWallet && _symbols.RupieWalletVerified;
                long townMsp = canReadWallet ? GetNativeMsp() : 0;
                bool hasTownMsp = canReadWallet && _symbols.MspWalletVerified;
                string townName = TrainingGate.TownNameForPhase(phase);
                Publish(new GameFrame(false, false, false, false, default, 0, PartyCount: 1, CanOpenMeta: canShop,
                    NativeRupies: townRupies, HasNativeRupies: hasTownRupies, LocationName: townName,
                    NativeMsp: townMsp, HasNativeMsp: hasTownMsp,
                    CanPickDifficulty: canPickDifficulty,
                    EscMainMenuOpen: escMenuOpen), canReadWallet ? dt : 0);
                return;
            }
            _inTownForMenu = false;
            _mainMenu.TryConsumeOpenRequest();

            if (_trainingActive)
            {
                ShiftFrozenTimers(TrainingContextSentinel, blocked || _paused);
                Span<PartySlot> tParty = stackalloc PartySlot[4];
                var tPartyCount = EnumerateParty(tParty);
                var tPartySnapshot = BuildPartyMembersSnapshot(tParty[..tPartyCount]);
                UpdatePartySlotLookup(tParty[..tPartyCount]);
                var tPlayerAvail = TryGetPlayer(out _player, out _playerObject);
                var tPlayerPos = Vector3.Zero;
                var tPosReady = tPlayerAvail && TryPosition(_player, out tPlayerPos);
                var tBuild = tPlayerAvail ? ReadPlayerBuildStats(_player) : default;
                var tAttack = tBuild.Attack;
                var tStanding = tPlayerAvail && ReadMemory(_player + ExHp + 0x10, out ulong tHp) && tHp != 0;
                var tReady = tPosReady && tStanding && tAttack > 0;
                var tCanFight = tReady && !blocked && !_faulted;
                _popupBudget = 64;
                _combatHooksActive = tCanFight;
                Publish(new GameFrame(
                    InQuest: false,
                    Ready: tReady,
                    CombatAllowed: tCanFight,
                    PermanentDefeat: false,
                    PlayerPosition: tPlayerPos,
                    PlayerAttack: tAttack,
                    PartyCount: Math.Max(1, tPartyCount),
                    CanOpenMeta: false,
                    Build: tBuild,
                    PartyMembers: tPartySnapshot,
                    NativeRupies: GetNativeRupies(),
                    HasNativeRupies: _symbols.RupieWalletVerified,
                    LocationName: "Grandcypher Deck",
                    IsTraining: true,
                    NativeMsp: GetNativeMsp(),
                    HasNativeMsp: _symbols.MspWalletVerified,
                    NativeMenuOpen: blocked), dt);
                if (_trainingActive)
                    ShiftFrozenTimers(TrainingContextSentinel, StageBlocked() || _paused);
                return;
            }

            var trainingReady = !blocked && TryGetPlayer(out _, out _);
            Publish(new GameFrame(
                InQuest: false,
                Ready: trainingReady,
                CombatAllowed: false,
                PermanentDefeat: false,
                PlayerPosition: default,
                PlayerAttack: 0,
                PartyCount: 1,
                CanOpenMeta: false,
                NativeRupies: trainingReady ? GetNativeRupies() : 0,
                HasNativeRupies: trainingReady && _symbols.RupieWalletVerified,
                LocationName: "Grandcypher Deck",
                IsTraining: trainingReady,
                NativeMsp: trainingReady ? GetNativeMsp() : 0,
                HasNativeMsp: trainingReady && _symbols.MspWalletVerified), trainingReady ? dt : 0);
            return;
        }

        _inTownForMenu = false;
        _mainMenu.TryConsumeOpenRequest();
        if (_trainingActive) LeaveTrainingSandbox(stageExit: true);
        ClearTrainingDummy(resetScanTimer: true);

        if (_context == 0)
        {
            if (!TryGetPlayer(out _, out _))
            {
                Publish(default, 0);
                return;
            }
            _context = current;
            _ready = _ending = _paused = _playerEnteredArena = _summonsRefreshedBannerPending = false;
            _reportedParty = _playerEstablished = false;
            _reportedSignals = 0;
            _questReadyAt = 0;
            _contextEnemiesCreated = 0;
            _earlyMobPreloadIndex = 0;
            _earlyMobPreloadCooldown = 0;
            _activeWorldPropAsset = 0;
            _activeWorldPropStartedAt = 0;
            _openingWaveLogged = false;
            _slowPlacementLogs = 0;
            _slowStageLogs = 0;
            _vfxBankQueue.Reset();
            _latestWaveMobLevel = 240;
            _nextStrayLevelSweep = 0;
            ResetFrozenTimerState();
            dt = 0;
            if (!ArmSignals(current))
            {
                _unsupported = true;
                _log("quest signal slot could not be acquired; Survivors runtime withheld");
                Publish(default, 0);
                return;
            }
            SetDamageUncap(true);
            _placementActive = true;
            _log($"entered offline quest {QuestId:x6}/p{ArenaPhase:x3}; holding native completion during staging");
        }

        // PumpStage runs every frame even when native Esc/Options menus (StageBlocked) skip OnPlacementUpdate.
        // Keeping ShiftFrozenTimers idempotent across both hooks prevents load/VFX/retirement timeouts on resume.
        ShiftFrozenTimers(_context, (blocked || _paused) && !_ending);

        Span<PartySlot> party = stackalloc PartySlot[4];
        var partyCount = EnumerateParty(party);
        var partySnapshot = BuildPartyMembersSnapshot(party[..partyCount]);
        UpdatePartySlotLookup(party[..partyCount]);
        var playerAvailable = TryGetPlayer(out _player, out _playerObject);
        _playerEstablished |= playerAvailable;
        var playerPosition = Vector3.Zero;
        var positionReady = playerAvailable && TryPosition(_player, out playerPosition);
        var build = playerAvailable ? ReadPlayerBuildStats(_player) : default;
        var attack = build.Attack;
        var standing = playerAvailable && ReadMemory(_player + ExHp + 0x10, out ulong playerHp) && playerHp != 0;
        var defeated = _ready && !_ending && ReadMemory(_symbols.GameOver, out uint gameOver) && gameOver == 2;

        int? timerRaw = null;
        byte? timerFlag = null;
        if (_symbols.QuestTimerVerified)
        {
            if (ReadMemory(current + 0x34, out int raw)) timerRaw = raw;
            if (ReadMemory(current + 0x3c, out byte flag)) timerFlag = flag;
        }
        // Wait until the native quest timer starts (flag != 0) so combat never starts during the intro cutscene.
        var questControlActive = !_symbols.QuestTimerVerified || (timerFlag is byte tf && tf != 0);
        PumpQuestClockWatchdog();

        // Dynamic carrier isolation: never deadlock waiting for a fixed number of donor golems.
        var stageReady = positionReady && standing && attack > 0 && !blocked && questControlActive;
        if (!_ready && stageReady)
        {
            _ready = true;
            _questReadyAt = now;
            _log($"player ready for combat (party size {Math.Max(1, partyCount)}, ATK={attack}, Crit={build.CritRate:F0}%, SkillCap=+{build.SkillCapBonus:F0}%)");
        }
        if (_ready && !_ending && !blocked && questControlActive && !_questStartTelopPlayed &&
            _playQuestStartTelopHook is not null && IsQuestStartTelopReady())
        {
            _questStartTelopPlayed = true;
            _invokingQuestStartTelop = true;
            try
            {
                _playQuestStartTelopHook.OriginalFunction();
            }
            finally
            {
                _invokingQuestStartTelop = false;
            }
            _log($"quest start telop: played native Chaos QUEST START banner and SFX{(_questStartTelopDeferred ? " (deferred until fade-in cleared)" : "")}");
        }

        var canFight = _ready && !_ending && !_faulted && !blocked && standing && positionReady && !defeated && questControlActive;
        if (canFight && _player != 0)
            GuardPlayerArenaBounds(_player, ref playerPosition);
        if (canFight && !_paused && dt > 0)
            PumpSummonSystem(dt);
        var summonsRefreshed = _summonsRefreshedBannerPending;
        _summonsRefreshedBannerPending = false;
        var observedSignals = Volatile.Read(ref _observedSignals);
        if (_ending && observedSignals != _reportedSignals)
        {
            _reportedSignals = observedSignals;
            _log($"native quest observed {BitOperations.PopCount((uint)observedSignals)}/2 victory conditions");
        }
        _popupBudget = 64;
        _combatHooksActive = _context != 0 && !_ending && !_faulted && _ready && _playerEstablished;
        Publish(new GameFrame(
            InQuest: _playerEstablished,
            Ready: _ready && _playerEstablished,
            CombatAllowed: canFight,
            PermanentDefeat: defeated,
            PlayerPosition: playerPosition,
            PlayerAttack: attack,
            PartyCount: Math.Max(1, partyCount),
            CanOpenMeta: false,
            NativeTimerRaw: _playerEstablished ? timerRaw : null,
            NativeTimerFlag: _playerEstablished ? timerFlag : null,
            Build: build,
            SummonsRefreshed: summonsRefreshed,
            PartyMembers: partySnapshot,
            NativeRupies: GetNativeRupies(),
            HasNativeRupies: _symbols.RupieWalletVerified,
            SummonActive: _summonActive,
            NativeMsp: GetNativeMsp(),
            HasNativeMsp: _symbols.MspWalletVerified,
            NativeMenuOpen: blocked), dt);
        if (_context != 0)
            ShiftFrozenTimers(_context, (StageBlocked() || _paused) && !_ending);
    }

    private void Publish(GameFrame frame, double dt)
    {
        var previous = Frame;
        Frame = frame;
        if (previous.InQuest || frame.InQuest || previous.CanOpenMeta || frame.CanOpenMeta ||
            previous.CanPickDifficulty || frame.CanPickDifficulty || previous.IsTraining || frame.IsTraining ||
            previous.EscMainMenuOpen || frame.EscMainMenuOpen)
        {
            _directorFrame = ++_directorFrameCount;
            try { _onFrame(this, dt); }
            finally { _directorFrame = 0; }
        }
    }

    private void LeaveContext()
    {
        var old = _context;
        _combatHooksActive = false;
        Volatile.Write(ref _partyBehaviorPtrs, []);
        Volatile.Write(ref _partySlotBehaviors, []);
        Volatile.Write(ref _bossBehaviorPtrs, []);
        _sbaDamageBonusPercent = 0f;
        _skillDamageBonusPercent = 0f;
        _summonDamageBonusPercent = 0f;
        _normalAttackDamageBonusPercent = 0f;
        _gatekeeperExposures.Clear();
        Volatile.Write(ref _gatekeeperFrozenTime, 0);
        _paused = _ending = _ready = _playerEstablished = _playerEnteredArena = _summonsRefreshedBannerPending = false;
        _questStartTelopPlayed = _questStartTelopDeferred = false;
        _questReadyAt = 0;
        _contextEnemiesCreated = 0;
        _earlyMobPreloadIndex = 0;
        _earlyMobPreloadCooldown = 0;
        _activeWorldPropAsset = 0;
        _activeWorldPropStartedAt = 0;
        _openingWaveLogged = false;
        _slowPlacementLogs = 0;
        _slowStageLogs = 0;
        _player = 0;
        _playerObject = 0;
        _latestWaveMobLevel = 240;
        _conflux.CloseOffer();
        SetDamageUncap(false);
        RestorePartyBaselines();
        StopRequests(old, allowBlocking: true);
        ReleaseEarlyMobPreloadAssets(allowBlocking: true);
        ClearPendingEffects(allowBlocking: true);
        RetireAllTreasureChests(old, allowBlocking: true);
        RetireAllXpShards(old, allowBlocking: true);
        RetireAllSierokarte(old, allowBlocking: true);
        RetireAllHistoriath(old, allowBlocking: true);
        RetireAllRolan(old, allowBlocking: true);
        RetireAllWagerAltars(old, allowBlocking: true);
        RetireAllVfxDebug(old, allowBlocking: true);
        FlushDeferredAssetReleases();
        ClearCombatEvents();
        ReleaseSignals();
        RestoreCarriers(ScopedQuest(old));
        foreach (var actor in _actors.Values)
            if (actor.Context == old && actor.RetireAt == 0) actor.RetireAt = Stopwatch.GetTimestamp();
        foreach (var effect in _activeEffects)
            if (effect.Context == old) effect.RetireAt = Stopwatch.GetTimestamp();
        _context = 0;
        Volatile.Write(ref _stageBgmOverrideAnsi, 0);
        ForgetQuestClock();
        _reportedParty = _reportedStage = false;
        _unsupported = false;
        _placementActive = false;
        _log("left Survivors quest; released completion hold, combat pause, and party stat baselines");
    }

    private void Fault(Exception e)
    {
        _combatHooksActive = false;
        Volatile.Write(ref _partyBehaviorPtrs, []);
        Volatile.Write(ref _partySlotBehaviors, []);
        Volatile.Write(ref _bossBehaviorPtrs, []);
        _sbaDamageBonusPercent = 0f;
        _skillDamageBonusPercent = 0f;
        _summonDamageBonusPercent = 0f;
        _normalAttackDamageBonusPercent = 0f;
        _gatekeeperExposures.Clear();
        Volatile.Write(ref _gatekeeperFrozenTime, 0);
        _paused = false;
        _faultCleanupContext = 0; // a second fault (in the cleanup itself) ends the cleanup instead of repeating every frame
        if (_faulted) return;
        _faulted = true;
        _log($"native quest bridge disabled after {e.GetType().Name}: {e.Message}");
        try
        {
            _inTownForMenu = false;
            _mainMenu.TryConsumeOpenRequest();
            var cleanupCtx = _trainingActive || _trainingCleanupPending ? TrainingContextSentinel : _context;
            if (_trainingActive) LeaveTrainingSandbox(stageExit: true);
            var faultCtx = _context;
            _activeWorldPropAsset = 0;
            _activeWorldPropStartedAt = 0;
            _conflux.CloseOffer();
            SetDamageUncap(false);
            RestorePartyBaselines();
            StopRequests(faultCtx, allowBlocking: true);
            ReleaseEarlyMobPreloadAssets(allowBlocking: true);
            ClearPendingEffects(allowBlocking: true);
            RetireAllTreasureChests(faultCtx, allowBlocking: true);
            RetireAllXpShards(faultCtx, allowBlocking: true);
            RetireAllSierokarte(faultCtx, allowBlocking: true);
            RetireAllHistoriath(faultCtx, allowBlocking: true);
            RetireAllRolan(faultCtx, allowBlocking: true);
            RetireAllWagerAltars(faultCtx, allowBlocking: true);
            RetireAllVfxDebug(faultCtx, allowBlocking: true);
            FlushDeferredAssetReleases();
            ReleaseSignals();
            RestoreCarriers(ScopedQuest(faultCtx));
            foreach (var actor in _actors.Values)
                if (actor.Context == faultCtx && actor.RetireAt == 0) actor.RetireAt = Stopwatch.GetTimestamp();
            foreach (var effect in _activeEffects)
                if (effect.Context == faultCtx) effect.RetireAt = Stopwatch.GetTimestamp();
            if (cleanupCtx != 0 && ReadMemory(_symbols.Phase, out _faultCleanupPhase))
                _faultCleanupContext = cleanupCtx;
        }
        catch (Exception cleanup) { _log($"native cleanup fault ({cleanup.GetType().Name}: {cleanup.Message})"); }
        finally
        {
            _trainingCleanupPending = false;
            _context = 0;
            _placementActive = false;
        }
    }

    /// <summary>Destroys what a faulted session created while its stage is still up. It creates and loads nothing.</summary>
    private void PumpFaultCleanup(bool blocked)
    {
        nint context = _faultCleanupContext;
        // The game destroys the rest itself once the stage or quest is gone.
        if (!ReadMemory(_symbols.Phase, out uint phase) || phase != _faultCleanupPhase ||
            (context != TrainingContextSentinel && CurrentContext(out _) != context))
        {
            _faultCleanupContext = 0;
            return;
        }
        if (blocked || !CanCreateObject()) return;
        PumpSessionCleanup(context);
        if (HasPendingObjects(context)) return;
        _faultCleanupContext = 0;
        _log("removed the enemies and props of the faulted session");
    }

    private void PumpSessionCleanup(nint context)
    {
        PumpRetirement(context, frozen: false);
        PumpActiveEffects(context, frozen: false);
        PumpTreasureChests(context, frozen: false);
        PumpXpShards(context, frozen: false);
        PumpSierokarte(context, frozen: false);
        PumpHistoriath(context, frozen: false);
        PumpRolanBeacons(context, frozen: false);
        PumpWagerAltars(context, frozen: false);
        PumpDeferredAssetReleases();
    }

    private nint CurrentContext(out int id)
    {
        id = 0;
        return ReadMemory(_symbols.QuestSystem, out nint system) && ReadMemory(system + 0x210, out nint context) &&
            ReadMemory(context + 0x40, out id) ? context : 0;
    }

    private bool IsOffline() => ReadMemory(_symbols.ManualManager, out nint manager) &&
        ReadMemory(manager + 4, out int state) && state == 0;

    private bool ScopedQuest(nint context) => context != 0 && CurrentContext(out var id) == context && id == QuestId &&
        ReadMemory(_symbols.Phase, out uint phase) && phase == ArenaPhase && IsOffline();

    private bool StageBlocked() => !ReadMemory(_symbols.StageFade, out nint fade) || (nuint)fade <= 0x10000 ||
        !ReadMemory(_symbols.GameFlagsA, out nint flagsA) || !ReadMemory(flagsA + 0x14, out byte stopped) || (stopped & 1) != 0 ||
        !ReadMemory(_symbols.GameFlagsB, out nint flagsB) || !ReadMemory(flagsB + 0x0a, out byte load) || (load & 1) != 0 ||
        !ReadMemory(_symbols.GameFlagsB, out nint flagsB2) || !ReadMemory(flagsB2 + 0x0e, out byte move) || (move & 1) != 0 ||
        !ReadMemory(flagsB2 + 0x28, out byte menu) || (menu & 1) != 0;

    /// <summary>The load, fade and stage-move half of <see cref="StageBlocked"/>, without its pause and menu flags.</summary>
    private bool StageLoading() => !ReadMemory(_symbols.StageFade, out nint fade) || (nuint)fade <= 0x10000 ||
        !ReadMemory(_symbols.GameFlagsB, out nint flags) || !ReadMemory(flags + 0x0a, out byte load) || (load & 1) != 0 ||
        !ReadMemory(flags + 0x0e, out byte move) || (move & 1) != 0;

    private bool IsQuestStartTelopReady()
    {
        if (!OnGameThread || StageBlocked()) return false;
        if (_symbols.HudManager != 0)
        {
            if (!ReadMemory(_symbols.HudManager, out nint hudMgr) || (nuint)hudMgr <= 0x10000 ||
                !ReadMemory(hudMgr + 0xfc0, out int hudOverride) || hudOverride != -1 ||
                !ReadMemory(hudMgr + 0xfb8, out int hudMode) || hudMode == 0x0a)
                return false;
        }
        if (_symbols.FadeManager != 0)
        {
            if (!ReadMemory(_symbols.FadeManager, out nint fadeMgr) || (nuint)fadeMgr <= 0x10000 ||
                !ReadMemory(fadeMgr + 0x758, out nint fadeBegin) ||
                !ReadMemory(fadeMgr + 0x760, out nint fadeEnd) ||
                fadeBegin != fadeEnd)
                return false;
        }
        if (_symbols.UiManager != 0 && _symbols.FindUiContainer != 0)
        {
            if (!ReadMemory(_symbols.UiManager, out nint uiMgr) || (nuint)uiMgr <= 0x10000)
                return false;
            nint container = 0;
            ((delegate* unmanaged<nint, nint*, uint, nint>)_symbols.FindUiContainer)(uiMgr, &container, 0xfe401f35u);
            if ((nuint)container <= 0x10000 ||
                !ReadMemory(container + 0x18, out nint begin) ||
                !ReadMemory(container + 0x20, out nint end) ||
                begin == end)
                return false;
        }
        return true;
    }

    private void OnPlayQuestStartTelop()
    {
        if (_invokingQuestStartTelop)
        {
            _playQuestStartTelopHook!.OriginalFunction();
            return;
        }
        if (CurrentContext(out var id) != 0 && id == QuestId &&
            ReadMemory(_symbols.Phase, out uint phase) && phase == ArenaPhase)
        {
            if (!IsQuestStartTelopReady())
            {
                if (!_questStartTelopDeferred)
                {
                    _questStartTelopDeferred = true;
                    _log("quest start telop: deferred premature call until fade-in and HUD are ready");
                }
                return;
            }
            _questStartTelopPlayed = true;
        }
        _playQuestStartTelopHook!.OriginalFunction();
    }

    private bool TryGetPlayer(out nint behavior, out nint obj)
    {
        behavior = 0;
        obj = 0;
        if (!ReadMemory(_symbols.PartyHandles, out EntityHandle player) || !Live(player) ||
            !ReadMemory(player.Object + ObjectBehavior, out behavior) || !TryPlayerStatGetter(behavior, out var getter) ||
            getter == 0 || (getter != _symbols.PlayerStatBlockGetter && getter != _symbols.Pl2000StatBlockGetter))
            return false;
        obj = player.Object;
        return true;
    }

    private int EnumerateParty(Span<PartySlot> slots)
    {
        var count = 0;
        for (var slot = 0; slot < 4 && count < slots.Length; slot++)
        {
            if (!ReadMemory(_symbols.PartyHandles + slot * sizeof(EntityHandle), out EntityHandle handle) || !Live(handle))
                continue;
            if (!ReadMemory(handle.Object + ObjectBehavior, out nint behavior) || !TryResolveStatOwner(behavior, out var statOwner))
                continue;
            slots[count++] = new PartySlot(slot, handle, behavior, statOwner);
        }
        return count;
    }

    private bool TryPlayerStatGetter(nint behavior, out nint getter)
    {
        getter = 0;
        return ReadMemory(behavior, out nint table) && _symbols.IsVtable(table) && ReadMemory(table + PlayerStatGetterSlot * 8, out getter);
    }

    private bool TryResolveStatOwner(nint behavior, out nint statOwner)
    {
        statOwner = 0;
        if (!TryPlayerStatGetter(behavior, out var getter)) return false;
        if (getter == _symbols.PlayerStatBlockGetter)
        {
            statOwner = behavior;
            return true;
        }
        // Pl2000 (Id Dragon Form) delegates its stat getter to the linked Pl1900 behavior.
        if (getter == _symbols.Pl2000StatBlockGetter)
        {
            if (ReadMemory(behavior + Pl2000LinkedHandleOffset, out EntityHandle link) && Live(link) &&
                ReadMemory(link.Object + ObjectBehavior, out nint linked) && TryPlayerStatGetter(linked, out var linkedGetter) &&
                linkedGetter == _symbols.PlayerStatBlockGetter)
            {
                statOwner = linked;
                return true;
            }
            statOwner = behavior;
            return true;
        }
        return false;
    }

    private PlayerBuildStats ReadPlayerBuildStats(nint behavior)
    {
        var target = TryResolveStatOwner(behavior, out var owner) ? owner : behavior;
        var attack = ReadMemory(target + StatAtkOffset, out int atk) ? Math.Max(0, atk) : 0;
        var critRate = _symbols.CritRateStatVerified && ReadMemory(target + StatCritRateOffset, out float cr) && float.IsFinite(cr)
            ? Math.Clamp(cr, 0f, 1000f) : 0f;
        var critDmg = _symbols.CritDamageStatVerified && ReadMemory(target + StatCritDmgOffset, out float cd) && float.IsFinite(cd)
            ? Math.Max(0f, cd) : 0f;
        var skillDmg = ReadMemory(target + StatSkillDmgOffset, out float sd) && float.IsFinite(sd) ? Math.Clamp(sd, 0f, 500f) : 0f;
        var normalCap = ReadMemory(target + StatNormalCapOffset, out float nc) && float.IsFinite(nc) ? Math.Clamp(nc, 0f, 500f) : 0f;
        var skillCap = ReadMemory(target + StatSkillCapOffset, out float sc) && float.IsFinite(sc) ? Math.Clamp(sc, 0f, 500f) : 0f;
        // Scheduler applies Survivor Might and cap progression separately; don't multiply the same native buff twice.
        foreach (var baseline in _partyBaselines.Values)
        {
            if (baseline.StatOwner != target || !Live(baseline.StatHandle)) continue;
            attack = Math.Max(0, baseline.BaseAtk);
            skillDmg = Math.Clamp(baseline.BaseSkillDmg, 0f, 500f);
            normalCap = Math.Clamp(baseline.BaseNormalCap, 0f, 500f);
            skillCap = Math.Clamp(baseline.BaseSkillCap, 0f, 500f);
            break;
        }
        var omSkill = ReadMemory(target + OvermasterySkillOffset, out float oms) && float.IsFinite(oms) ? Math.Clamp(oms, 0f, 100f) : 0f;
        var omAtk = ReadMemory(target + OvermasteryAtkOffset, out float oma) && float.IsFinite(oma) ? Math.Clamp(oma, 0f, 100f) : 0f;

        // Read equipped sigil count/tier from behavior+0x1adb0 for Supplementary Damage scaling (endgame builds carry high sigil counts).
        var suppChance = 0f;
        if (ReadMemory(target + SigilListHeadOffset, out nint head) && (nuint)head > 0x10000 &&
            ReadMemory(head, out nint node) && (nuint)node > 0x10000)
        {
            var activeTraits = 0;
            for (var step = 0; step < 64 && node != head && (nuint)node > 0x10000; step++)
            {
                if (!ReadMemory(node, out nint next)) break;
                if (ReadMemory(node + 0x14, out int traitLevel) && traitLevel > 0)
                    activeTraits += Math.Min(traitLevel, 45);
                node = next;
            }
            // Scales smoothly up to 100% supplementary proc rate on maxed endgame sigil setups (~200+ combined trait levels).
            suppChance = Math.Clamp(activeTraits / 220f, 0f, 1f);
        }

        return new PlayerBuildStats(attack, critRate, critDmg, skillDmg, skillCap, normalCap, omSkill + omAtk, suppChance);
    }

    public void ApplyPartyPassives(PartyPassiveStats stats, double dtSeconds)
    {
        if (!OnStageThread || !IsCombatFrame || !Frame.Ready || !IsCombatSessionActive) return;
        try
        {
            Span<PartySlot> party = stackalloc PartySlot[4];
            var count = EnumerateParty(party);
            Span<PartySlot> initializedParty = stackalloc PartySlot[4];
            var initializedCount = 0;
            float memberSummonBonus = 0f;
            for (var i = 0; i < count; i++)
                memberSummonBonus += Math.Max(0f, ReadMemberMods(i).SummonDamageBonusPercent);
            var summonDmgBonusTotal = Math.Max(0f, stats.SummonDamageBonus) + Math.Clamp(memberSummonBonus, 0f, 150f);
            _sbaDamageBonusPercent = Math.Max(0f, stats.SbaDamageBonus);
            _skillDamageBonusPercent = Math.Max(0f, stats.SkillDamageBonus);
            _summonDamageBonusPercent = summonDmgBonusTotal;
            _normalAttackDamageBonusPercent = Math.Max(0f, stats.NormalAttackDamageBonus);

            for (var i = 0; i < count; i++)
            {
                var member = party[i];
                var owner = member.StatOwner;
                var ownerKey = member.Handle.Key;
                if (member.Behavior != owner && ReadMemory(member.Behavior + Pl2000LinkedHandleOffset, out EntityHandle linkedHandle) && Live(linkedHandle))
                    ownerKey = linkedHandle.Key;

                if (!_partyBaselines.TryGetValue(ownerKey, out var baseline) || baseline.StatOwner != owner)
                {
                    if (!TrySnapshotBaseline(member.Behavior == owner ? member.Handle : ResolveOwnerHandle(member), owner, out baseline))
                        continue;
                    _partyBaselines[ownerKey] = baseline;
                }

                // Scale ExHp+0x18 from BaseMaxHp and StatMaxHp from BaseStatMaxHp independently so native
                // percentage HP buffs/debuffs (Aegis, Tyranny, food) are never double-applied in PlayerMaxHpFormula.
                // If MaxHpBonus is 0 and Relink natively recalculated HP (e.g. gear/sigil swap in Sandbox),
                // absorb the new live max HP into the baseline instead of fighting UpdatePlayerMaxHp.
                var maxHpBonus = Math.Max(0f, stats.MaxHpBonus);
                if (maxHpBonus <= 0f &&
                    ReadMemory(owner + ExHp + 0x18, out ulong liveMaxNow) && liveMaxNow > 1)
                {
                    if (liveMaxNow != baseline.LastAppliedMaxHp)
                    {
                        baseline.BaseMaxHp = Math.Min(liveMaxNow, (ulong)MaxSafePlayerMaxHp);
                        baseline.LastAppliedMaxHp = baseline.BaseMaxHp;
                        if (ReadMemory(owner + StatMaxHpOffset, out int liveStatMaxNow) && liveStatMaxNow > 1)
                            baseline.BaseStatMaxHp = Math.Min(liveStatMaxNow, MaxSafePlayerMaxHp);
                    }
                    else if (baseline.LastAppliedMaxHp != baseline.BaseMaxHp && baseline.BaseMaxHp > 1 && baseline.BaseStatMaxHp > 1)
                    {
                        // MaxHpBonus dropped back to 0 (e.g. Sandbox passives cleared): restore native baseline HP cleanly.
                        WriteIntSafe(owner + StatMaxHpOffset, baseline.BaseStatMaxHp);
                        WriteIntSafe(owner + StatMaxHpCacheOffset, baseline.BaseStatMaxHp);
                        *(ulong*)(owner + ExHp + 0x18) = baseline.BaseMaxHp;
                        baseline.LastAppliedMaxHp = baseline.BaseMaxHp;
                    }
                }

                if (maxHpBonus > 0f)
                    initializedParty[initializedCount++] = member;

                // Idempotent recompute from unmodified baselines
                var atk = (int)Math.Clamp(Math.Round(baseline.BaseAtk * (1.0 + Math.Max(0f, stats.MightBonus))), 1, 999_999);
                WriteIntSafe(owner + StatAtkOffset, atk);
                WriteIntSafe(owner + StatAtkCacheOffset, atk);

                var memberMod = ReadMemberMods(i);
                var capBonus = Math.Max(0f, stats.DamageCapBonus);
                var sbaDmgBonus = Math.Max(0f, stats.SbaDamageBonus);
                var skillDmgBonus = Math.Max(0f, stats.SkillDamageBonus);
                var normalCapBonus = Math.Max(0f, memberMod.NormalCapBonus);
                var sbaCapBonus = Math.Max(0f, memberMod.SbaCapBonus);
                WriteFloatSafe(owner + StatSkillDmgOffset, baseline.BaseSkillDmg + skillDmgBonus);
                // Mastery cap bonuses multiply the base + Survivors damage cap rather than stacking additively.
                WriteFloatSafe(owner + StatNormalCapOffset, CritOverflow.ApplyMultiplicativeCap(baseline.BaseNormalCap + capBonus, normalCapBonus));
                WriteFloatSafe(owner + StatSkillCapOffset, CritOverflow.ApplyMultiplicativeCap(baseline.BaseSkillCap + capBonus + Math.Max(0f, stats.SkillCapBonus), memberMod.SkillCapBonus));
                WriteFloatSafe(owner + StatSbaCapOffset, CritOverflow.ApplyMultiplicativeCap(baseline.BaseSbaCap + capBonus + sbaDmgBonus, sbaCapBonus));

                var defCeiling = Math.Clamp(memberMod.DefCapCeiling, DefenseScaling.BaselineCeiling, 68f);
                var def = DefenseScaling.EffectiveDefensePercent(baseline.BaseDef + stats.ArmorBonus + Math.Max(0f, memberMod.DefBonus), defCeiling);
                WriteFloatSafe(owner + StatDefOffset, def);

                if (_symbols.AbilityCooldownStatVerified)
                {
                    var abilityCdr = Math.Clamp(baseline.BaseAbilityCdr + stats.AbilityCooldownReductionBonus + Math.Max(0f, memberMod.SkillCdrBonus), 0f, 85f);
                    WriteFloatSafe(owner + StatAbilityCdrOffset, abilityCdr);
                }

                if (_symbols.SbaGainStatVerified)
                {
                    var sbaGain = Math.Clamp(baseline.BaseSbaGain + stats.SbaGainBonus + Math.Max(0f, memberMod.SbaGainBonus), 0f, 450f);
                    WriteFloatSafe(owner + StatSbaGainOffset, sbaGain);
                }

                if (_symbols.CritRateStatVerified)
                {
                    // Do not clamp at 100%: excess crit rate above 100% becomes +% post-cap bonus damage.
                    var critRate = Math.Clamp(baseline.BaseCritRate + stats.CritRateBonus + Math.Max(0f, memberMod.CritRateBonus), 0f, 1000f);
                    WriteFloatSafe(owner + StatCritRateOffset, critRate);
                }

                if (_symbols.CritDamageStatVerified)
                {
                    var critDmg = baseline.BaseCritDmg + Math.Max(0f, stats.CritDamageBonus) + Math.Max(0f, memberMod.CritDamageBonus);
                    WriteFloatSafe(owner + StatCritDmgOffset, critDmg);
                }

                var hpMult = 1.0 + maxHpBonus;
                var newMaxHp = (ulong)Math.Clamp(Math.Round(baseline.BaseMaxHp * hpMult), 2, MaxSafePlayerMaxHp);
                var statMaxHp = (int)Math.Clamp(Math.Round(baseline.BaseStatMaxHp * hpMult), 2, MaxSafePlayerMaxHp);
                if (maxHpBonus > 0f)
                {
                    WriteIntSafe(owner + StatMaxHpOffset, statMaxHp);
                    WriteIntSafe(owner + StatMaxHpCacheOffset, statMaxHp);
                }

                if (ReadMemory(owner + ExHp + 0x10, out ulong curHp) && ReadMemory(owner + ExHp + 0x18, out ulong prevLiveMax))
                {
                    if (prevLiveMax <= 1)
                        continue; // Never clamp an uninitialized ExHp actor down to 1.
                    if (maxHpBonus > 0f && prevLiveMax != newMaxHp)
                        *(ulong*)(owner + ExHp + 0x18) = newMaxHp;
                    ulong effectiveMaxHp = maxHpBonus > 0f ? newMaxHp : prevLiveMax;
                    var prevApplied = baseline.LastAppliedMaxHp > 1 ? baseline.LastAppliedMaxHp : prevLiveMax;
                    var updatedHp = curHp;
                    if (updatedHp > 0)
                    {
                        if (effectiveMaxHp > prevApplied)
                            updatedHp = Math.Min(effectiveMaxHp, updatedHp + (effectiveMaxHp - prevApplied));
                        if (!_paused && dtSeconds > 0)
                        {
                            var heal = HealthBarRatio.StepRegenPulse(
                                updatedHp,
                                effectiveMaxHp,
                                stats.RecoveryPerSecond,
                                dtSeconds,
                                ref baseline.RecoveryCarry,
                                ref baseline.RegenPulseTimer,
                                ref baseline.DamageGraceTimer,
                                ref baseline.LastObservedHp);
                            if (heal > 0)
                                updatedHp = Math.Min(effectiveMaxHp, updatedHp + heal);
                        }
                        if (updatedHp > effectiveMaxHp) updatedHp = effectiveMaxHp;
                        if (updatedHp != curHp)
                            *(ulong*)(owner + ExHp + 0x10) = updatedHp;
                    }
                    else
                    {
                        baseline.LastObservedHp = 0;
                        baseline.RecoveryCarry = 0;
                        baseline.RegenPulseTimer = 0;
                        baseline.DamageGraceTimer = 0;
                    }
                    baseline.LastAppliedMaxHp = effectiveMaxHp;

                    // Mirror ExHp onto Pl2000 Dragon Form when active so linked form stays synced.
                    if (member.Behavior != owner &&
                        ReadMemory(member.Behavior + ExHp + 0x10, out ulong formHp) &&
                        ReadMemory(member.Behavior + ExHp + 0x18, out ulong formMax) && formMax > 1)
                    {
                        if (maxHpBonus > 0f && formMax != effectiveMaxHp)
                            *(ulong*)(member.Behavior + ExHp + 0x18) = effectiveMaxHp;
                        if (formHp > 0)
                        {
                            var targetFormHp = Math.Min(effectiveMaxHp, updatedHp > 0 ? updatedHp : formHp);
                            if (targetFormHp != formHp)
                                *(ulong*)(member.Behavior + ExHp + 0x10) = targetFormHp;
                        }
                    }
                }
            }
            RefreshPartyBehaviorSnapshot(initializedParty[..initializedCount]);
        }
        catch (Exception e)
        {
            _log($"party passive sync fault ({e.GetType().Name}: {e.Message})");
        }
    }

    private EntityHandle ResolveOwnerHandle(PartySlot member) =>
        ReadMemory(member.Behavior + Pl2000LinkedHandleOffset, out EntityHandle linked) && Live(linked) ? linked : member.Handle;

    private static bool TrySnapshotBaseline(EntityHandle handle, nint owner, out PartyBaseline baseline)
    {
        baseline = null!;
        // BehaviorPlayerBase ctor initializes ExHp+0x18 to 1 and StatBlock+0x04 to 0 before UpdatePlayerMaxHp runs;
        // wait until Relink finishes initializing real max HP (>1) before snapshotting any baseline.
        if (!ReadMemory(owner + ExHp + 0x18, out ulong maxHp) || maxHp <= 1 ||
            !ReadMemory(owner + StatMaxHpOffset, out int statMaxHp) || statMaxHp <= 1 ||
            !ReadMemory(owner + StatAtkOffset, out int atk) || atk <= 0 ||
            !ReadMemory(owner + StatDefOffset, out float def) ||
            !ReadMemory(owner + StatNormalCapOffset, out float normalCap) ||
            !ReadMemory(owner + StatSkillCapOffset, out float skillCap) ||
            !ReadMemory(owner + StatSbaCapOffset, out float sbaCap))
            return false;
        var critRate = ReadMemory(owner + StatCritRateOffset, out float cr) && float.IsFinite(cr) ? cr : 0f;
        var critDmg = ReadMemory(owner + StatCritDmgOffset, out float cd) && float.IsFinite(cd) ? cd : 0f;
        var skillDmg = ReadMemory(owner + StatSkillDmgOffset, out float sd) && float.IsFinite(sd) ? sd : 0f;
        var abilityCdr = ReadMemory(owner + StatAbilityCdrOffset, out float cdr) && float.IsFinite(cdr) ? cdr : 0f;
        var sbaGain = ReadMemory(owner + StatSbaGainOffset, out float sba) && float.IsFinite(sba) ? sba : 0f;
        baseline = new PartyBaseline
        {
            StatHandle = handle,
            StatOwner = owner,
            BaseMaxHp = maxHp,
            BaseStatMaxHp = statMaxHp,
            BaseAtk = atk,
            BaseDef = def,
            BaseCritRate = critRate,
            BaseCritDmg = critDmg,
            BaseSkillDmg = skillDmg,
            BaseNormalCap = normalCap,
            BaseSkillCap = skillCap,
            BaseSbaCap = sbaCap,
            BaseAbilityCdr = abilityCdr,
            BaseSbaGain = sbaGain,
            LastAppliedMaxHp = maxHp
        };
        return true;
    }

    private void RestorePartyBaselines()
    {
        ClearAllAppliedMasteryStatuses();
        if (_partyBaselines.Count == 0) return;
        try
        {
            foreach (var baseline in _partyBaselines.Values)
            {
                if (!Live(baseline.StatHandle)) continue;
                if (!ReadMemory(baseline.StatHandle.Object + ObjectBehavior, out nint actual) || actual != baseline.StatOwner) continue;
                var owner = baseline.StatOwner;
                WriteIntSafe(owner + StatAtkOffset, baseline.BaseAtk);
                WriteIntSafe(owner + StatAtkCacheOffset, baseline.BaseAtk);
                if (baseline.BaseStatMaxHp > 1)
                {
                    WriteIntSafe(owner + StatMaxHpOffset, baseline.BaseStatMaxHp);
                    WriteIntSafe(owner + StatMaxHpCacheOffset, baseline.BaseStatMaxHp);
                }
                WriteFloatSafe(owner + StatDefOffset, baseline.BaseDef);
                if (_symbols.CritRateStatVerified)
                    WriteFloatSafe(owner + StatCritRateOffset, baseline.BaseCritRate);
                if (_symbols.CritDamageStatVerified)
                    WriteFloatSafe(owner + StatCritDmgOffset, baseline.BaseCritDmg);
                WriteFloatSafe(owner + StatSkillDmgOffset, baseline.BaseSkillDmg);
                WriteFloatSafe(owner + StatNormalCapOffset, baseline.BaseNormalCap);
                WriteFloatSafe(owner + StatSkillCapOffset, baseline.BaseSkillCap);
                WriteFloatSafe(owner + StatSbaCapOffset, baseline.BaseSbaCap);
                if (_symbols.AbilityCooldownStatVerified)
                    WriteFloatSafe(owner + StatAbilityCdrOffset, baseline.BaseAbilityCdr);
                if (_symbols.SbaGainStatVerified)
                    WriteFloatSafe(owner + StatSbaGainOffset, baseline.BaseSbaGain);
                if (baseline.BaseMaxHp > 1 && ReadMemory(owner + ExHp + 0x10, out ulong curHp))
                {
                    *(ulong*)(owner + ExHp + 0x18) = baseline.BaseMaxHp;
                    if (curHp > baseline.BaseMaxHp) *(ulong*)(owner + ExHp + 0x10) = baseline.BaseMaxHp;
                }
            }
        }
        catch { /* Best-effort restore on quest exit. */ }
        finally
        {
            _partyBaselines.Clear();
        }
    }

    private static void WriteIntSafe(nint address, int value)
    {
        if (ReadMemory(address, out int _)) *(int*)address = value;
    }

    private static void WriteFloatSafe(nint address, float value)
    {
        if (ReadMemory(address, out float _)) *(float*)address = value;
    }

    private bool TryResolvePartyExStatus(int partySlot, out nint exStatus, out nint sourceObj)
    {
        exStatus = 0;
        sourceObj = 0;
        if ((uint)partySlot >= 4u || !_symbols.PlayerStatusVerified) return false;
        Span<PartySlot> party = stackalloc PartySlot[4];
        // partySlot is the position in GameFrame.PartyMembers (live members, no gaps), as in every other party call.
        int count = EnumerateParty(party);
        if (partySlot >= count) return false;
        var beh = party[partySlot].Behavior;
        var obj = party[partySlot].Handle.Object;
        if ((nuint)beh <= 0x10000 || (nuint)obj <= 0x10000) return false;
        nint candidate = beh + ExStatusOffset;
        if (!ReadMemory(candidate, out nint vt) || !_symbols.IsVtable(vt) ||
            !ReadMemory(vt, out nint slot0) || slot0 != _symbols.ExStatusSlot0)
            return false;
        exStatus = candidate;
        sourceObj = obj;
        return true;
    }

    public void ApplyPartyStatus(int partySlot, NativePlayerStatusKind status, float durationSeconds, float value = 0f)
    {
        if (!OnStageThread || !_symbols.PlayerStatusVerified || !Frame.CombatAllowed || _paused || !IsCombatSessionActive ||
            (uint)partySlot >= 4u || !float.IsFinite(durationSeconds) || durationSeconds <= 0f || !float.IsFinite(value))
            return;
        if (!TryResolvePartyExStatus(partySlot, out var exStatus, out var sourceObj))
            return;

        int originTag = MasteryStatusOriginTagBase + (int)status;
        float dur = Math.Clamp(durationSeconds, 0.5f, 120f);
        try
        {
            switch (status)
            {
                case NativePlayerStatusKind.StoutHeart:
                    ((delegate* unmanaged<nint, nint, float, int, int, void>)_symbols.ExStatusAddStoutHeart)(
                        exStatus, sourceObj, dur, originTag, 0);
                    break;
                case NativePlayerStatusKind.DmgCut:
                    ((delegate* unmanaged<nint, nint, float, float, int, int, byte, byte, byte>)_symbols.ExStatusAddDmgCut)(
                        exStatus, sourceObj, dur, Math.Clamp(value, 0.05f, 0.70f), originTag, 1, 0, 1);
                    break;
                case NativePlayerStatusKind.Veil:
                    ((delegate* unmanaged<nint, nint, float, int, int, byte, byte, void>)_symbols.ExStatusAddVeil)(
                        exStatus, sourceObj, dur, originTag, 1, 0, 1);
                    break;
                case NativePlayerStatusKind.Barrier:
                    ((delegate* unmanaged<nint, nint, float, int, int, void>)_symbols.ExStatusAddBarrier)(
                        exStatus, sourceObj, Math.Clamp(value, 500f, 250_000f), originTag, 0);
                    break;
                case NativePlayerStatusKind.MirrorImage:
                    ((delegate* unmanaged<nint, nint, int, int, float, void>)_symbols.ExStatusAddMirrorImage)(
                        exStatus, sourceObj, originTag, 1, dur);
                    break;
                case NativePlayerStatusKind.AttackUp:
                case NativePlayerStatusKind.SkillDmgUp:
                case NativePlayerStatusKind.DamageCapUp:
                case NativePlayerStatusKind.AmplifyDmg:
                case NativePlayerStatusKind.Phantasmagoria:
                    // Display-only advertised generic/signature status icons: exact post-cap & cap math is already
                    // applied in PartyMemberRuntimeMods, so passing value=0f renders the authentic HUD icon + timer
                    // with zero native double-dipping.
                    ((delegate* unmanaged<nint, int, nint, float, float, int, int, void>)_symbols.ExStatusAddGeneric)(
                        exStatus, (int)status, sourceObj, dur, 0f, originTag, 0);
                    break;
                default:
                    ((delegate* unmanaged<nint, int, nint, float, float, int, int, void>)_symbols.ExStatusAddGeneric)(
                        exStatus, (int)status, sourceObj, dur, Math.Clamp(value, 0.01f, 2.0f), originTag, 0);
                    break;
            }
            _appliedMasteryStatuses[partySlot].Add(status);
            if (!_firstNativeMasteryStatusLogged)
            {
                _firstNativeMasteryStatusLogged = true;
                _log($"mastery native status: applied {status} (id={(int)status}) to slot {partySlot} dur={dur:0.0}s val={value:0.###}");
            }
        }
        catch (Exception e)
        {
            _log($"mastery native status apply fault ({status}: {e.GetType().Name}: {e.Message})");
        }
    }

    public void ClearPartyStatus(int partySlot, NativePlayerStatusKind status)
    {
        if (!OnStageThread || !_symbols.PlayerStatusVerified || (uint)partySlot >= 4u)
            return;
        _appliedMasteryStatuses[partySlot].Remove(status);
        if (!TryResolvePartyExStatus(partySlot, out var exStatus, out var sourceObj))
            return;
        try
        {
            int originTag = MasteryStatusOriginTagBase + (int)status;
            ((delegate* unmanaged<nint, int, float, nint, int, byte, byte, void>)_symbols.ExStatusSetRemainingTime)(
                exStatus, (int)status, 0f, sourceObj, originTag, 0, 0);
        }
        catch { /* Best-effort tagged expiry; never touch native skill/sigil buffs. */ }
    }

    public void ApplyPartyUniqueStatus(int partySlot, int statusId, float durationSeconds, int stacks, int maxStacks, bool isStackable, float value = 0f)
    {
        if (!OnStageThread || !_symbols.PlayerStatusVerified || !Frame.CombatAllowed || _paused || !IsCombatSessionActive ||
            (uint)partySlot >= 4u || statusId < 0 || statusId > 200 || !float.IsFinite(durationSeconds) || durationSeconds <= 0f || !float.IsFinite(value))
            return;
        if (!TryResolvePartyExStatus(partySlot, out var exStatus, out var sourceObj))
            return;

        int originTag = MasteryStatusOriginTagBase + statusId;
        float dur = Math.Clamp(durationSeconds, 0.5f, 120f);
        try
        {
            if (isStackable)
            {
                int clampedMax = Math.Clamp(maxStacks, 1, 99);
                int clampedStacks = Math.Clamp(stacks, 1, clampedMax);
                var map = _appliedUniqueStatusStacks[partySlot];
                bool hadPrev = map.TryGetValue(statusId, out int prevStacks);
                int delta = hadPrev ? clampedStacks - prevStacks : clampedStacks;
                byte showPopup = (!hadPrev || clampedStacks != prevStacks) ? (byte)1 : (byte)0;

                var addFn = (delegate* unmanaged<nint, StatusAddResult*, int, nint, float, int, int, float, float, int, int, byte, byte, byte, byte, byte, byte, byte, void>)_symbols.ExStatusAddStackable;
                StatusAddResult res = default;
                addFn(exStatus, &res, statusId, sourceObj, dur, clampedMax, delta, value, 0f, originTag, 0,
                    0, 1, 0, 0, 0, 0, showPopup);

                // Verify live stack count at [status+0x58] (e.g. if Relink recreated an expired status while hadPrev was true)
                // and silently reconcile any drift in one follow-up call so the HUD badge always matches exact live stacks.
                if ((nuint)res.StatusPtr > 0x10000 &&
                    ReadMemory(res.StatusPtr + 0x58, out int actualStacks) &&
                    actualStacks != clampedStacks)
                {
                    StatusAddResult fixRes = default;
                    addFn(exStatus, &fixRes, statusId, sourceObj, dur, clampedMax, clampedStacks - actualStacks, value, 0f, originTag, 0,
                        0, 1, 0, 0, 0, 0, 0);
                }

                map[statusId] = clampedStacks;
                if (!_firstNativeMasteryStatusLogged)
                {
                    _firstNativeMasteryStatusLogged = true;
                    _log($"mastery native status: applied unique stackable id={statusId} stacks={clampedStacks}/{clampedMax} to slot {partySlot} dur={dur:0.0}s");
                }
            }
            else
            {
                ((delegate* unmanaged<nint, int, nint, float, float, int, int, void>)_symbols.ExStatusAddGeneric)(
                    exStatus, statusId, sourceObj, dur, Math.Clamp(value, 0f, 2.0f), originTag, 0);
                _appliedUniqueStatusStacks[partySlot][statusId] = 1;
                if (!_firstNativeMasteryStatusLogged)
                {
                    _firstNativeMasteryStatusLogged = true;
                    _log($"mastery native status: applied unique id={statusId} to slot {partySlot} dur={dur:0.0}s");
                }
            }
        }
        catch (Exception e)
        {
            _log($"mastery native unique status apply fault (id={statusId}: {e.GetType().Name}: {e.Message})");
        }
    }

    public void ClearPartyUniqueStatus(int partySlot, int statusId)
    {
        if (!OnStageThread || !_symbols.PlayerStatusVerified || (uint)partySlot >= 4u || statusId < 0)
            return;
        _appliedUniqueStatusStacks[partySlot].Remove(statusId);
        if (!TryResolvePartyExStatus(partySlot, out var exStatus, out var sourceObj))
            return;
        try
        {
            int originTag = MasteryStatusOriginTagBase + statusId;
            ((delegate* unmanaged<nint, int, float, nint, int, byte, byte, void>)_symbols.ExStatusSetRemainingTime)(
                exStatus, statusId, 0f, sourceObj, originTag, 0, 0);
        }
        catch { /* Best-effort tagged expiry; never touch native skill/sigil buffs. */ }
    }

    private void ClearAllAppliedMasteryStatuses()
    {
        _firstNativeMasteryStatusLogged = false;
        if (!_symbols.PlayerStatusVerified || !OnGameThread)
        {
            for (int s = 0; s < 4; s++)
            {
                _appliedMasteryStatuses[s].Clear();
                _appliedUniqueStatusStacks[s].Clear();
            }
            return;
        }
        for (int slot = 0; slot < 4; slot++)
        {
            if (_appliedMasteryStatuses[slot].Count == 0 && _appliedUniqueStatusStacks[slot].Count == 0) continue;
            if (TryResolvePartyExStatus(slot, out var exStatus, out var sourceObj))
            {
                foreach (var st in _appliedMasteryStatuses[slot])
                {
                    try
                    {
                        int originTag = MasteryStatusOriginTagBase + (int)st;
                        ((delegate* unmanaged<nint, int, float, nint, int, byte, byte, void>)_symbols.ExStatusSetRemainingTime)(
                            exStatus, (int)st, 0f, sourceObj, originTag, 0, 0);
                    }
                    catch { /* Best-effort cleanup on quest/sandbox exit. */ }
                }
                foreach (var statusId in _appliedUniqueStatusStacks[slot].Keys)
                {
                    try
                    {
                        int originTag = MasteryStatusOriginTagBase + statusId;
                        ((delegate* unmanaged<nint, int, float, nint, int, byte, byte, void>)_symbols.ExStatusSetRemainingTime)(
                            exStatus, statusId, 0f, sourceObj, originTag, 0, 0);
                    }
                    catch { /* Best-effort cleanup on quest/sandbox exit. */ }
                }
            }
            _appliedMasteryStatuses[slot].Clear();
            _appliedUniqueStatusStacks[slot].Clear();
        }
    }

    private (int SeUsed, int SeCap, int EmitUsed, int EmitCap) ReadAudioPoolStats()
    {
        int seCap = 0, seUsed = 0, emCap = 0, emUsed = 0;
        if (_symbols.SeInstancePool != 0 &&
            ReadMemory(_symbols.SeInstancePool + 0x28, out uint sc) &&
            ReadMemory(_symbols.SeInstancePool + 0x2c, out uint su) && sc <= 100_000)
        {
            seCap = (int)sc;
            seUsed = (int)Math.Min(su, sc);
        }
        if (_symbols.SeEmitterPool != 0 &&
            ReadMemory(_symbols.SeEmitterPool, out uint ec) &&
            ReadMemory(_symbols.SeEmitterPool + 4, out uint eu) && ec <= 100_000)
        {
            emCap = (int)ec;
            emUsed = (int)Math.Min(eu, ec);
        }
        return (seUsed, seCap, emUsed, emCap);
    }

    private bool IsSePoolCongested(float threshold)
    {
        var (seUsed, seCap, emUsed, emCap) = ReadAudioPoolStats();
        return (seCap > 0 && seUsed >= seCap * threshold) || (emCap > 0 && emUsed >= emCap * threshold);
    }

    public void PlayUiSound(string soundName)
    {
        if (!OnGameThread || _symbols.PlaySeByName == 0 || string.IsNullOrWhiteSpace(soundName) || IsSePoolCongested(0.85f)) return;
        try
        {
            var len = Encoding.ASCII.GetByteCount(soundName);
            if (len <= 0 || len >= 255) return;
            var buffer = stackalloc byte[len + 1];
            Encoding.ASCII.GetBytes(soundName, new Span<byte>(buffer, len));
            buffer[len] = 0;
            if (_playSeByNameHook is not null)
                _playSeByNameHook.OriginalFunction(buffer, 0u, 0);
            else
                ((delegate* unmanaged<nint, uint, nint, void>)_symbols.PlaySeByName)((nint)buffer, 0u, 0);
        }
        catch { /* Never let an audio trigger fault gameplay. */ }
    }

    public bool TryOpenNativeConfluxOffer(int offerId, UpgradeCard[] cards, int rerolls) =>
        OnStageThread && Frame.InQuest && _conflux.TryOpenOffer(offerId, cards, rerolls);

    public bool TryPollNativeConfluxCommand(out HudCommand command) =>
        _conflux.TryPollCommand(out command);

    public void CloseNativeConfluxOffer() => _conflux.CloseOffer();

    private void RefreshPartyBehaviorSnapshot(ReadOnlySpan<PartySlot> party)
    {
        Span<nint> next = stackalloc nint[8];
        var len = 0;
        for (var i = 0; i < party.Length; i++)
        {
            var b = party[i].Behavior;
            if (b != 0 && !next[..len].Contains(b)) next[len++] = b;
            var o = party[i].StatOwner;
            if (o != 0 && !next[..len].Contains(o)) next[len++] = o;
        }
        var current = Volatile.Read(ref _partyBehaviorPtrs);
        if (current.Length == len && current.AsSpan().SequenceEqual(next[..len]))
            return;
        Volatile.Write(ref _partyBehaviorPtrs, len == 0 ? [] : next[..len].ToArray());
    }

    private int OnGetPlayerMaxHp(nint behavior)
    {
        var original = _playerMaxHpHook!.OriginalFunction(behavior);
        if (!_combatHooksActive || (nuint)behavior <= 0x10000)
            return original;
        try
        {
            var partyPtrs = Volatile.Read(ref _partyBehaviorPtrs);
            for (var i = 0; i < partyPtrs.Length; i++)
            {
                if (partyPtrs[i] != behavior) continue;
                if (ReadMemory(behavior + ExHp + 0x18, out ulong liveMaxHp) && liveMaxHp > 1)
                    return HealthBarRatio.ResolveMaxHp(original, Math.Min(liveMaxHp, (ulong)MaxSafePlayerMaxHp));
                break;
            }
        }
        catch { /* Keep native player HUD max HP safe on unexpected actor state. */ }
        return original;
    }

    // ui::component::Gauge tween layout (verified from Gauge::Update 0x142999290 -> Tween::Update 0x140787750):
    // +0x28 currentVisual, +0x2c start, +0x30 target, +0x34 tweenCurrent, +0x3c elapsed, +0x40 duration, +0x44 delay, +0x48 active.
    // Because Tween::Update evaluates t = (elapsed - delay) / duration BEFORE adding dt, restarting elapsed = 0.0f on consecutive
    // frames (e.g., Drain sigil, HoT, or multi-hit damage) pins the green HP bar at its stale start value until pause/Esc snaps it.
    private static GaugeTweenSnapshot SnapshotActiveGaugeTween(nint gauge, float newRatio)
    {
        if ((nuint)gauge <= 0x10000) return default;
        if (!ReadMemory(gauge + 0x48, out byte active) || active == 0) return default;
        if (!ReadMemory(gauge + 0x2c, out float start) ||
            !ReadMemory(gauge + 0x3c, out float elapsed) ||
            !ReadMemory(gauge + 0x40, out float duration) ||
            !ReadMemory(gauge + 0x44, out float delay))
            return default;
        if (!HealthBarRatio.CanPreserveActiveTween(active, elapsed, duration, newRatio) || !float.IsFinite(start))
            return default;
        return new GaugeTweenSnapshot(true, start, elapsed, duration, delay);
    }

    private static void RestoreActiveGaugeTween(nint gauge, in GaugeTweenSnapshot snap, float newRatio)
    {
        if (!snap.Active || (nuint)gauge <= 0x10000) return;
        if (!ReadMemory(gauge + 0x48, out byte activeAfter) || activeAfter == 0) return;
        var clamped = HealthBarRatio.ClampRatio(newRatio);
        var freshDelay = ReadMemory(gauge + 0x44, out float d) ? d : 0f;
        *(float*)(gauge + 0x2c) = snap.Start;
        *(float*)(gauge + 0x30) = clamped;
        *(float*)(gauge + 0x3c) = snap.Elapsed;
        *(float*)(gauge + 0x40) = snap.Duration;
        *(float*)(gauge + 0x44) = HealthBarRatio.MergeTweenDelay(snap.Delay, freshDelay);
    }

    private void OnHpBarUpdateHeal(nint controller, float newRatio)
    {
        if (!_combatHooksActive || (nuint)controller <= 0x10000)
        {
            _hpBarHealHook!.OriginalFunction(controller, newRatio);
            return;
        }
        nint green = 0, trail = 0;
        GaugeTweenSnapshot greenSnap = default, trailSnap = default;
        try
        {
            if (ReadMemory(controller + 0x258, out green))
                greenSnap = SnapshotActiveGaugeTween(green, newRatio);
            if (ReadMemory(controller + 0x278, out trail))
                trailSnap = SnapshotActiveGaugeTween(trail, newRatio);
        }
        catch { greenSnap = default; trailSnap = default; }

        _hpBarHealHook!.OriginalFunction(controller, newRatio);

        try
        {
            RestoreActiveGaugeTween(green, in greenSnap, newRatio);
            RestoreActiveGaugeTween(trail, in trailSnap, newRatio);
        }
        catch { /* Keep HUD gauge updates fault-isolated. */ }
    }

    private void OnHpBarUpdateDamage(nint controller, float newRatio)
    {
        if (!_combatHooksActive || (nuint)controller <= 0x10000)
        {
            _hpBarDamageHook!.OriginalFunction(controller, newRatio);
            return;
        }
        nint green = 0, trail = 0;
        GaugeTweenSnapshot greenSnap = default, trailSnap = default;
        try
        {
            if (ReadMemory(controller + 0x258, out green))
                greenSnap = SnapshotActiveGaugeTween(green, newRatio);
            if (ReadMemory(controller + 0x278, out trail))
                trailSnap = SnapshotActiveGaugeTween(trail, newRatio);
        }
        catch { greenSnap = default; trailSnap = default; }

        _hpBarDamageHook!.OriginalFunction(controller, newRatio);

        try
        {
            RestoreActiveGaugeTween(green, in greenSnap, newRatio);
            RestoreActiveGaugeTween(trail, in trailSnap, newRatio);
        }
        catch { /* Keep HUD gauge updates fault-isolated. */ }
    }

    private float OnGetCritDamageMult(nint calcCtx, nint hitParam)
    {
        var trueCritDmgFrac = _getCritDamageMultHook!.OriginalFunction(calcCtx, hitParam);
        if (!_combatHooksActive || (nuint)hitParam <= 0x10000 || !float.IsFinite(trueCritDmgFrac) || trueCritDmgFrac <= 0f)
            return trueCritDmgFrac;
        try
        {
            if (ReadMemory(hitParam + HitFlagsHiOffset, out uint flagsHi) &&
                (flagsHi & CritOverflow.HitSkipPostCapMask) == 0)
            {
                // Defer Crit Damage from pre-cap (where Damage Cap swallows it) to post-cap OnPostCapDamageMult
                // so Crit Damage is truly uncapped in Chaos Survivors without double-counting on sub-cap hits.
                t_deferredCritHitParam = hitParam;
                t_deferredCritDmgFrac = trueCritDmgFrac;
                return 0f;
            }
        }
        catch { /* Keep native crit damage safe on unexpected hit state. */ }
        return trueCritDmgFrac;
    }

    private float OnPostCapDamageMult(nint exAttack, nint hitParam)
    {
        var mult = _postCapDamageMultHook!.OriginalFunction(exAttack, hitParam);
        float deferredCritDmg = 0f;
        if (t_deferredCritHitParam == hitParam)
        {
            deferredCritDmg = t_deferredCritDmgFrac;
            t_deferredCritHitParam = 0;
            t_deferredCritDmgFrac = 0f;
        }
        if (!_combatHooksActive || (nuint)hitParam <= 0x10000)
            return mult;
        try
        {
            // One checked copy of the whole hit instead of six separate ones; this runs for every party hit.
            const int hitStart = HitPositionOffset, hitLength = HitCritRateFracOffset + sizeof(float) - hitStart;
            var hit = stackalloc byte[hitLength];
            if (!ReadBlock(hitParam + hitStart, hit, hitLength)) return mult;
            uint flagsHi = *(uint*)(hit + HitFlagsHiOffset - hitStart);
            if ((flagsHi & CritOverflow.HitSkipPostCapMask) != 0)
                return mult;

            byte isCrit = hit[HitIsCritOffset - hitStart];
            float critRateFrac = isCrit != 0 ? *(float*)(hit + HitCritRateFracOffset - hitStart) : 0f;
            float sbaBonus = _symbols.SbaHitFlagVerified ? _sbaDamageBonusPercent : 0f;
            float skillBonus = _symbols.SbaHitFlagVerified ? _skillDamageBonusPercent : 0f;
            float normalBonus = 0f;
            float chargedBonus = 0f;
            float finisherBonus = 0f;
            float rangedBonus = 0f;
            float linkBonus = 0f;
            bool attackTypeKnown = _symbols.SbaHitFlagVerified;
            uint atkTypeFlags = attackTypeKnown ? *(uint*)(hit + HitAttackTypeFlagsOffset - hitStart) : 0;
            int postCapDmg = *(int*)(hit + HitDamageOffset - hitStart);

            // Emit per-party-member offensive combat events for conditional Runes & Historiath Skill Masteries,
            // and blend per-member dynamic post-cap bonuses (Normal / Skill / SBA / Charged / Finisher / Ranged / Link).
            // HitParam+0x90 is the true world hit position (ExDamage::vt[7] 0x141fba840); pass IsCrit & AttackFlags alongside Skill/SBA.
            if ((nuint)exAttack > 0x10000)
            {
                nint attackerBeh = exAttack - 0xd00;
                int attackerSlot = ResolvePartySlotIndex(attackerBeh);
                if (attackerSlot >= 0)
                {
                    var memberMod = ReadMemberMods(attackerSlot);
                    if (attackTypeKnown && _symbols.AttackCategoryFlagsVerified && CritOverflow.IsNormalWeaponHit(atkTypeFlags))
                        normalBonus += _normalAttackDamageBonusPercent;
                    if (memberMod.NormalPostCapBonusPercent > 0f)
                        normalBonus += memberMod.NormalPostCapBonusPercent;
                    if (memberMod.PostCapDamageBonusPercent > 0f)
                    {
                        normalBonus += memberMod.PostCapDamageBonusPercent;
                        if (_symbols.SbaHitFlagVerified)
                        {
                            skillBonus += memberMod.PostCapDamageBonusPercent;
                            sbaBonus += memberMod.PostCapDamageBonusPercent;
                        }
                    }
                    if (_symbols.SbaHitFlagVerified && memberMod.SkillPostCapBonusPercent > 0f)
                        skillBonus += memberMod.SkillPostCapBonusPercent;
                    if (_symbols.SbaHitFlagVerified && memberMod.SbaPostCapBonusPercent > 0f)
                        sbaBonus += memberMod.SbaPostCapBonusPercent;
                    if (_symbols.AttackCategoryFlagsVerified)
                    {
                        if (memberMod.ChargedPostCapBonusPercent > 0f)
                            chargedBonus += memberMod.ChargedPostCapBonusPercent;
                        if (memberMod.FinisherPostCapBonusPercent > 0f)
                            finisherBonus += memberMod.FinisherPostCapBonusPercent;
                        if (memberMod.RangedPostCapBonusPercent > 0f)
                            rangedBonus += memberMod.RangedPostCapBonusPercent;
                        if (memberMod.LinkPostCapBonusPercent > 0f)
                            linkBonus += memberMod.LinkPostCapBonusPercent;
                    }
                }
                if (postCapDmg > 0)
                {
                    Vector3 hitPos = default;
                    var hpPos = *(Vector3*)(hit + HitPositionOffset - hitStart);
                    bool hasHpPos = Encounters.ValidPosition(hpPos) && hpPos.LengthSquared() > 0.001f;
                    if (hasHpPos)
                        hitPos = hpPos;
                    // For ranged/bullet hits, HitParam+0x90 can trace past the enemy onto the floor; prefer the victim Behavior position.
                    if (t_currentDamageVictimBeh != 0 && TryPosition(t_currentDamageVictimBeh, out Vector3 victimPos) &&
                        Encounters.ValidPosition(victimPos) && victimPos.LengthSquared() > 0.001f)
                    {
                        bool isRanged = (atkTypeFlags & CritOverflow.HitRangedAttackFlag) != 0;
                        float dx = hitPos.X - victimPos.X;
                        float dz = hitPos.Z - victimPos.Z;
                        if (!hasHpPos || isRanged || dx * dx + dz * dz > 36f)
                            hitPos = victimPos;
                    }
                    bool critHit = isCrit != 0;
                    CombatEventKind kind = (atkTypeFlags & CritOverflow.HitSbaAttackFlag) != 0 ? CombatEventKind.SbaHit
                        : (atkTypeFlags & CritOverflow.HitSkillAttackFlag) != 0 ? CombatEventKind.SkillHit
                        : critHit ? CombatEventKind.CritHit
                        : CombatEventKind.Hit;
                    EnqueueCombatEvent(attackerBeh, kind, postCapDmg, hitPos, critHit, atkTypeFlags);
                }
            }

            bool hasCritDmg = isCrit != 0 && deferredCritDmg > 0f;
            bool hasCritOverflow = isCrit != 0 && critRateFrac > 1.0f;
            bool hasNormalBonus = normalBonus > 0f && (atkTypeFlags & CritOverflow.HitSkillAttackFlag) == 0 && (atkTypeFlags & CritOverflow.HitSbaAttackFlag) == 0;
            bool hasSkillBonus = skillBonus > 0f && (atkTypeFlags & CritOverflow.HitSkillAttackFlag) != 0 && (atkTypeFlags & CritOverflow.HitSbaAttackFlag) == 0;
            bool hasSbaBonus = sbaBonus > 0f && (atkTypeFlags & CritOverflow.HitSbaAttackFlag) != 0;
            bool hasChargedBonus = chargedBonus > 0f && (atkTypeFlags & CritOverflow.HitChargedAttackFlag) != 0;
            bool hasFinisherBonus = finisherBonus > 0f && (atkTypeFlags & CritOverflow.HitComboFinisherFlag) != 0;
            bool hasRangedBonus = rangedBonus > 0f && (atkTypeFlags & CritOverflow.HitRangedAttackFlag) != 0;
            bool hasLinkBonus = linkBonus > 0f && (atkTypeFlags & CritOverflow.HitLinkAttackFlag) != 0;

            if (hasCritDmg || hasCritOverflow || hasNormalBonus || hasSkillBonus || hasSbaBonus ||
                hasChargedBonus || hasFinisherBonus || hasRangedBonus || hasLinkBonus)
            {
                return CritOverflow.ComputeNativePostCapMultiplier(
                    mult, isCrit, critRateFrac, postCapDmg, flagsHi, atkTypeFlags,
                    sbaBonus, deferredCritDmg, skillBonus, normalBonus,
                    chargedBonus, finisherBonus, rangedBonus, linkBonus);
            }
        }
        catch { /* Keep native damage multiplier safe on unexpected hit state. */ }
        return mult;
    }

    private float OnSummonPostCapDamageMult(nint exAttack, nint hitParam)
    {
        var mult = _summonPostCapMultHook!.OriginalFunction(exAttack, hitParam);
        if (!_combatHooksActive || _summonDamageBonusPercent <= 0f)
            return mult;
        try
        {
            return CritOverflow.ComputeSummonPostCapMultiplier(mult, _summonDamageBonusPercent);
        }
        catch { return mult; }
    }

    public void SetDifficultyModifiers(float enemyDamageMultiplier, float enemyCoolTimeRate, int extraMobAttackTokens)
    {
        _enemyDamageMultiplier = float.IsFinite(enemyDamageMultiplier) ? Math.Clamp(enemyDamageMultiplier, 0.25f, 20f) : 1f;
        _enemyCoolTimeRate = float.IsFinite(enemyCoolTimeRate) ? Math.Clamp(enemyCoolTimeRate, 0.25f, 8f) : 1f;
        _extraMobAttackTokens = Math.Clamp(extraMobAttackTokens, 0, 128);
    }

    public bool TryConsumeQuestCounterPrompt() =>
        Interlocked.Exchange(ref _questCounterPromptPending, 0) != 0;

    public bool TryConsumeNativeMenuOpen() =>
        _inTownForMenu && _mainMenu.TryConsumeOpenRequest();

    public bool CancelOrderedQuest()
    {
        if (!OnStageThread || !_symbols.QuestCounterVerified || _symbols.QuestCounterManager == 0 || _symbols.DeleteOrderQuest == 0)
            return false;
        try
        {
            if (!ReadMemory(_symbols.QuestCounterManager, out nint mgr) || (nuint)mgr <= 0x10000)
                return false;
            ((delegate* unmanaged<nint, int, void>)_symbols.DeleteOrderQuest)(mgr, 0);
            _log($"cancelled ordered {QuestId:x6} quest after difficulty selection dismiss");
            return true;
        }
        catch (Exception e)
        {
            _log($"CancelOrderedQuest failed ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    private void OnOrderQuest(nint questCounterMgr, int questId)
    {
        _orderQuestHook!.OriginalFunction(questCounterMgr, questId);
        try
        {
            if (questId == QuestId && !Frame.InQuest && IsOffline())
            {
                Interlocked.Exchange(ref _questCounterPromptPending, 1);
                _questCounterOrdered = true;
                _log($"quest counter ordered {QuestId:x6} in town; opening difficulty selection");
            }
        }
        catch { /* Never interrupt native Quest Counter ordering. */ }
    }

    private void OnExEmCoolTimeUpdate(nint coolTime, float dt)
    {
        if (_combatHooksActive && _enemyCoolTimeRate > 1.001f && float.IsFinite(dt) && dt > 0f)
            dt *= _enemyCoolTimeRate;
        _emCoolTimeUpdateHook!.OriginalFunction(coolTime, dt);
    }

    private void OnExPlDamageModify(nint exDamage, nint hitParam, int* pDamage, int flag)
    {
        _exPlDamageModifyHook!.OriginalFunction(exDamage, hitParam, pDamage, flag);
        if (!_combatHooksActive || (nuint)exDamage <= 0x10000 || pDamage == null)
            return;
        try
        {
            int dmg = *pDamage;
            if (dmg > 0)
            {
                nint victimBeh = exDamage - 0xe80;
                int slot = ResolvePartySlotIndex(victimBeh);
                if (slot >= 0)
                {
                    float dmgMult = _enemyDamageMultiplier;
                    if (dmgMult > 1.001f)
                        dmg = (int)Math.Clamp(Math.Round((double)dmg * dmgMult), 1.0, int.MaxValue);
                    int reduced = ApplyIncomingDamageModifiers(slot, dmg, victimBeh);
                    if (reduced != *pDamage)
                        *pDamage = reduced;
                }
            }
        }
        catch { /* Keep native incoming damage safe on unexpected hit state. */ }
    }

    private nint OnExPlDamageApply(nint exDamage, nint hitParam, int flag)
    {
        var result = _exPlDamageApplyHook!.OriginalFunction(exDamage, hitParam, flag);
        if (!_combatHooksActive || (nuint)exDamage <= 0x10000 || (nuint)hitParam <= 0x10000)
            return result;
        try
        {
            int dmg = ReadMemory(hitParam + HitDamageOffset, out int d) ? d : 0;
            if (dmg > 0)
            {
                nint victimBeh = exDamage - 0xe80;
                Vector3 hitPos = ReadMemory(hitParam + HitPositionOffset, out Vector3 hpPos) && Encounters.ValidPosition(hpPos) && hpPos.LengthSquared() > 0.001f
                    ? hpPos : default;
                EnqueueCombatEvent(victimBeh, CombatEventKind.Damaged, dmg, hitPos);
            }
        }
        catch { /* Keep player damage handling fault-isolated. */ }
        return result;
    }

    private nint OnDamageApply(nint victimExDamage, nint hitParam, nint r8, nint r9)
    {
        nint prevVictim = t_currentDamageVictimBeh;
        nint victimBeh = 0;
        if (_combatHooksActive && (nuint)victimExDamage > 0x10000 &&
            ReadMemory(victimExDamage + 8, out nint holder) && (nuint)holder > 0x10000 &&
            ReadMemory(holder, out nint resolvedBeh) && (nuint)resolvedBeh > 0x10000)
        {
            victimBeh = resolvedBeh;
        }
        t_currentDamageVictimBeh = victimBeh;
        try { return _damageApplyHook!.OriginalFunction(victimExDamage, hitParam, r8, r9); }
        finally { t_currentDamageVictimBeh = prevVictim; }
    }

    private byte OnRequestAction(nint behavior, int actionId, int branchKind, byte r9b, byte allowBranch)
    {
        if (_combatHooksActive && allowBranch != 0 && (nuint)behavior > 0x10000)
        {
            try
            {
                int slot = ResolvePartySlotIndex(behavior);
                if (slot >= 0 && ReadMemberMods(slot).AutoPerfectTiming &&
                    ReadMemory(behavior + 0x1c100, out int pendingAction))
                {
                    // When a pending action swap is queued, RequestAction copies +0x1bda8 into +0x1ba48 before branching.
                    int xJustOff = pendingAction != -1 ? 0x1be14 : 0x1bab4;
                    int yJustOff = pendingAction != -1 ? 0x1be18 : 0x1bab8;
                    if (branchKind is 0 or 2 && ReadMemory(behavior + xJustOff, out int xJust) && xJust >= 0)
                        branchKind = 12;
                    else if (branchKind == 1 && ReadMemory(behavior + yJustOff, out int yJust) && yJust >= 0)
                        branchKind = 13;
                }
            }
            catch { /* Keep native action requests safe on unexpected behavior layout. */ }
        }
        return _requestActionHook!.OriginalFunction(behavior, actionId, branchKind, r9b, allowBranch);
    }

    private int OnPl1100SelectComboAction(nint behavior, int branchKind, int nextActionId, int currentActionId)
    {
        bool autoPerfect = false;
        if (_combatHooksActive && (nuint)behavior > 0x10000)
        {
            try
            {
                int slot = ResolvePartySlotIndex(behavior);
                if (slot >= 0 && ReadMemberMods(slot).AutoPerfectTiming)
                {
                    autoPerfect = true;
                    // Native Pl1100::vt[136] checks [beh+0x1ce30] >= 4 (Just streak) before promoting 0x72 -> 0x96.
                    if (ReadMemory(behavior + 0x1ce30, out int streak) && streak < 4)
                        *(int*)(behavior + 0x1ce30) = 4;
                }
            }
            catch { /* Keep native Siegfried combo selection safe. */ }
        }
        int chosen = _pl1100SelectComboHook!.OriginalFunction(behavior, branchKind, nextActionId, currentActionId);
        if (!autoPerfect)
            return chosen;
        try
        {
            int originalChosen = chosen;
            bool isFifthHit = currentActionId is 0x72 or 0xa4 or 0x7c or 0x68 ||
                              nextActionId is 0x72 or 0xa4 or 0x7c or 0x68 ||
                              chosen is 0x72 or 0xa4 or 0x7c or 0x68;
            if (isFifthHit && branchKind is 0 or 2 or 12)
                chosen = 0x96; // Siegfried All-Just 5th hit (Yj = 0xaa)
            else if ((currentActionId == 0x96 || nextActionId == 0xaa || chosen == 0xaa) && branchKind is 1 or 13)
                chosen = 0xaa; // Siegfried Final Execution
            lock (_pl1100LoggedTransitions)
            {
                if (_pl1100LoggedTransitions.Count >= 32) return chosen;
                ulong key = ((ulong)(uint)branchKind << 48) | ((ulong)(uint)(currentActionId & 0xFFFF) << 32) |
                            ((ulong)(uint)(nextActionId & 0xFFFF) << 16) | (uint)(chosen & 0xFFFF);
                if (_pl1100LoggedTransitions.Add(key))
                    _log($"pl1100 auto-just: cur=0x{currentActionId:x} next=0x{nextActionId:x} br={branchKind} orig=0x{originalChosen:x} -> 0x{chosen:x}");
            }
        }
        catch { /* Keep native Siegfried combo selection safe. */ }
        return chosen;
    }

    private float OnIoScaleCastTime(nint exCastSpell, float duration)
    {
        float scaled = _ioScaleCastTimeHook!.OriginalFunction(exCastSpell, duration);
        if (!_combatHooksActive || (nuint)exCastSpell <= 0x10000 || !float.IsFinite(duration) || duration <= 0f || !float.IsFinite(scaled))
            return scaled;
        try
        {
            nint beh = exCastSpell - 0x5420;
            int slot = ResolvePartySlotIndex(beh);
            if (slot >= 0)
            {
                // Latch max-level RMB charge once per cast when Io has full Mystic Vortex orbs (0x1cf18 >= 3).
                if (ReadMemory(beh + 0x1cf18, out int orbs))
                    Volatile.Write(ref _ioMaxChargeArmed[slot], orbs >= 3 ? 1 : 0);
                if (ReadMemberMods(slot).IoFastCharge)
                    return Math.Clamp(Math.Min(scaled * 0.50f, duration * 0.30f), Math.Max(0.05f, duration * 0.18f), scaled);
            }
        }
        catch { /* Keep native Io cast time safe. */ }
        return scaled;
    }

    internal static bool IsEugenChargedShot(string? shotName, int shotId, int isChargedFlag) =>
        shotId == 0x69 && isChargedFlag != 0 &&
        !string.IsNullOrEmpty(shotName) &&
        shotName.StartsWith("aimshot_charge", StringComparison.Ordinal);

    // PE-verified v2.1.1: Pl2300 loads "multilock_lv{0}" (this+0x1d970) at 0x34bcec5 and calls CreateShot(shotId=0xc8) at 0x34bcf4a.
    internal static bool IsTweyenMultilockShot(string? shotName, int shotId) =>
        shotId == 0xc8 && !string.IsNullOrEmpty(shotName) &&
        shotName.StartsWith("multilock_lv", StringComparison.Ordinal);

    public bool TryConsumeTweyenMultilockCast(int partySlot) =>
        (uint)partySlot < (uint)_tweyenMultilockCastPending.Length &&
        Interlocked.Exchange(ref _tweyenMultilockCastPending[partySlot], 0) != 0;

    public bool TryConsumeIoMaxChargeHit(int partySlot) =>
        (uint)partySlot < (uint)_ioMaxChargeArmed.Length &&
        Interlocked.Exchange(ref _ioMaxChargeArmed[partySlot], 0) != 0;

    internal static (Vector3 LeftSpawn, Vector3 LeftTarget, Vector3 RightSpawn, Vector3 RightTarget) ComputeEugenTriShotOffsets(
        Vector3 origSpawn, Vector3 origTarget, bool hasTargetPos)
    {
        const float spawnSpread = 0.42f;
        const float targetSpread = 0.22f;
        Vector3 forward = hasTargetPos ? origTarget - origSpawn : Vector3.UnitZ;
        forward.Y = 0f;
        float lenSq = forward.LengthSquared();
        Vector3 right = lenSq > 1e-4f
            ? Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward / MathF.Sqrt(lenSq)))
            : Vector3.UnitX;
        var lSpawn = origSpawn - right * spawnSpread;
        var rSpawn = origSpawn + right * spawnSpread;
        var lTarget = hasTargetPos ? origTarget - right * targetSpread : origTarget;
        var rTarget = hasTargetPos ? origTarget + right * targetSpread : origTarget;
        return (lSpawn, lTarget, rSpawn, rTarget);
    }

    private static bool TryReadStdString(nint strPtr, out string value)
    {
        value = string.Empty;
        if ((nuint)strPtr <= 0x10000) return false;
        if (!ReadMemory(strPtr + 0x10, out ulong length) || !ReadMemory(strPtr + 0x18, out ulong capacity))
            return false;
        if (length == 0 || length > 128 || capacity < 15 || capacity > 4096 || length > capacity)
            return false;
        nint dataPtr = strPtr;
        if (capacity >= 16)
        {
            if (!ReadMemory(strPtr, out dataPtr) || (nuint)dataPtr <= 0x10000)
                return false;
        }
        Span<byte> buf = stackalloc byte[(int)length];
        for (int i = 0; i < (int)length; i++)
        {
            if (!ReadMemory(dataPtr + i, out byte b)) return false;
            buf[i] = b;
        }
        value = Encoding.ASCII.GetString(buf);
        return true;
    }

    private void OnBehaviorPlayerCreateShot(nint behavior, nint shotParam, int shotId, nint ownerTag)
    {
        _createShotHook!.OriginalFunction(behavior, shotParam, shotId, ownerTag);
        if (t_inExtraShot || !_combatHooksActive || (shotId != 0x69 && shotId != 0xc8) ||
            (nuint)behavior <= 0x10000 || (nuint)shotParam <= 0x10000)
            return;
        try
        {
            int slot = ResolvePartySlotIndex(behavior);
            if (slot < 0) return;
            var mods = ReadMemberMods(slot);

            if (shotId == 0x69)
            {
                if (!mods.EugenChargedTriShot) return;
                if (!ReadMemory(shotParam + 0xbc, out int isChargedFlag) || isChargedFlag == 0) return;
                if (!TryReadStdString(shotParam, out var shotName) || !IsEugenChargedShot(shotName, shotId, isChargedFlag))
                    return;
                FireSpreadCopies(behavior, shotParam, shotId, ownerTag, extraCount: 2);
            }
            else if (shotId == 0xc8)
            {
                int extra = Math.Clamp(mods.TweyenMultilockExtraArrows, 0, 2);
                if (extra <= 0) return;
                if (!TryReadStdString(shotParam, out var shotName) || !IsTweyenMultilockShot(shotName, shotId))
                    return;
                Interlocked.Exchange(ref _tweyenMultilockCastPending[slot], 1);
                FireSpreadCopies(behavior, shotParam, shotId, ownerTag, extraCount: extra);
            }
        }
        catch { /* Keep native shot spawning safe on unexpected shotParam layout. */ }
    }

    private void FireSpreadCopies(nint behavior, nint shotParam, int shotId, nint ownerTag, int extraCount)
    {
        if (!ReadMemory(shotParam + 0x50, out Vector4 origSpawn) ||
            !ReadMemory(shotParam + 0x70, out Vector4 origTarget) ||
            !ReadMemory(shotParam + 0x84, out byte shotFlags))
            return;

        bool hasTarget = (shotFlags & 4) != 0;
        var (lSpawn, lTarget, rSpawn, rTarget) = ComputeEugenTriShotOffsets(
            new Vector3(origSpawn.X, origSpawn.Y, origSpawn.Z),
            new Vector3(origTarget.X, origTarget.Y, origTarget.Z),
            hasTarget);

        t_inExtraShot = true;
        try
        {
            *(Vector4*)(shotParam + 0x50) = new Vector4(lSpawn, origSpawn.W);
            if (hasTarget) *(Vector4*)(shotParam + 0x70) = new Vector4(lTarget, origTarget.W);
            _createShotHook!.OriginalFunction(behavior, shotParam, shotId, ownerTag);

            if (extraCount >= 2)
            {
                *(Vector4*)(shotParam + 0x50) = new Vector4(rSpawn, origSpawn.W);
                if (hasTarget) *(Vector4*)(shotParam + 0x70) = new Vector4(rTarget, origTarget.W);
                _createShotHook!.OriginalFunction(behavior, shotParam, shotId, ownerTag);
            }
        }
        finally
        {
            *(Vector4*)(shotParam + 0x50) = origSpawn;
            *(Vector4*)(shotParam + 0x70) = origTarget;
            t_inExtraShot = false;
        }
    }

    private ulong OnEm7600GetMinHp(nint behavior)
    {
        // Survivor-spawned Bahamut Versa (Em7600) has no scripted story/raid phase transitions in p701;
        // returning 0 removes the native 50% / 1-HP phase clamp so he can be defeated cleanly.
        if (_combatHooksActive && (nuint)behavior > 0x10000)
        {
            var bosses = Volatile.Read(ref _bossBehaviorPtrs);
            for (int i = 0; i < bosses.Length; i++)
            {
                if (bosses[i] == behavior)
                    return 0UL;
            }
        }
        return _em7600GetMinHpHook!.OriginalFunction(behavior);
    }

    internal static bool ShouldSuppressSurvivorsBgmEvent(string eventName, bool em7600Active) =>
        SurvivorsAudioPolicy.ShouldSuppressBgmEvent(eventName, em7600Active);

    internal static bool ShouldSuppressSurvivorsSeEvent(string eventName) =>
        SurvivorsAudioPolicy.ShouldSuppressSeEvent(eventName);

    private bool IsSurvivorsAudioScoped => _context != 0 && Frame.InQuest && !_ending && !_faulted;

    private static string ReadBoundedAscii(byte* ptr, int maxLen = 96)
    {
        if (ptr == null || (nuint)ptr <= 0x10000) return string.Empty;
        int len = 0;
        while (len < maxLen && ptr[len] != 0) len++;
        return len > 0 ? Encoding.ASCII.GetString(ptr, len) : string.Empty;
    }

    private void OnDamagePopup(byte* param)
    {
        if (IsSurvivorsAudioScoped && param != null && (nuint)param > 0x10000)
        {
            float orig = *(float*)(param + 0x20);
            bool scaled = float.IsFinite(orig) && orig > 0f;
            if (scaled) *(float*)(param + 0x20) = orig * SurvivorsDamageNumberScale;
            try { _damagePopupHook!.OriginalFunction(param); }
            finally { if (scaled) *(float*)(param + 0x20) = orig; }
            return;
        }
        _damagePopupHook!.OriginalFunction(param);
    }

    public bool StageBgmReady =>
        _wwisePostEventHook is not null && _symbols.WwiseBgmObjGlobal != 0;

    private nint GetOrAllocBgmAnsi(string eventName)
    {
        if (_disposed || string.IsNullOrWhiteSpace(eventName)) return 0;
        lock (_bgmAnsiCache)
        {
            if (_disposed) return 0;
            if (!_bgmAnsiCache.TryGetValue(eventName, out var ptr))
            {
                ptr = Marshal.StringToHGlobalAnsi(eventName);
                _bgmAnsiCache[eventName] = ptr;
            }
            return ptr;
        }
    }

    public void SetStageBgmOverride(string? eventName)
    {
        if (_disposed) return;
        var ptr = string.IsNullOrWhiteSpace(eventName) ? 0 : GetOrAllocBgmAnsi(eventName);
        Volatile.Write(ref _stageBgmOverrideName, ptr == 0 ? null : eventName);
        Volatile.Write(ref _stageBgmOverrideAnsi, ptr);
    }

    public bool PlayStageBgm(string eventName)
    {
        if (_disposed || !StageBgmReady || string.IsNullOrWhiteSpace(eventName))
            return false;
        if (!ReadMemory(_symbols.WwiseBgmObjGlobal, out nint bgmObj) || (nuint)bgmObj <= 0x10000)
            return false;
        var ptr = GetOrAllocBgmAnsi(eventName);
        if (ptr == 0 || _disposed) return false;
        try
        {
            t_invokingStageBgm = true;
            _wwisePostEventHook!.OriginalFunction((byte*)ptr, bgmObj, 0x0c000000u);
            return true;
        }
        catch { return false; }
        finally { t_invokingStageBgm = false; }
    }

    public void RestoreTownBgm()
    {
        uint ph = ReadMemory(_symbols.Phase, out uint loaded) ? loaded : 0u;
        var cap = Volatile.Read(ref _lastTownBgm);
        var saved = TrainingGate.SelectTownBgmRestore(ph, cap?.Phase ?? 0, cap?.EventName);
        if (saved is not null)
            PlayStageBgm(saved);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _inTownForMenu = false;
        _mainMenu.Dispose();
        if (OnGameThread) FlushDeferredAssetReleases();
        Volatile.Write(ref _stageBgmOverrideAnsi, 0);
        Volatile.Write(ref _stageBgmOverrideName, null);
        // Detach the audio hooks before freeing their cached ANSI buffers so no hook can dereference a freed pointer.
        try { _wwisePostEventHook?.Disable(); } catch { }
        try { _bgmPostEventHook?.Disable(); } catch { }
        try { _playSeByNameHook?.Disable(); } catch { }
        lock (_bgmAnsiCache)
        {
            _disposed = true;
            foreach (var ptr in _bgmAnsiCache.Values)
            {
                if (ptr != 0)
                    Marshal.FreeHGlobal(ptr);
            }
            _bgmAnsiCache.Clear();
        }
    }

    private static bool IsCapturableTownBgmEvent(string name) =>
        name.StartsWith("BGM_St_", StringComparison.OrdinalIgnoreCase) &&
        !name.Contains("MainMenu", StringComparison.OrdinalIgnoreCase);

    private static bool ShouldRedirectStageBgmEvent(string eventName) =>
        eventName.StartsWith("BGM_Bt_", StringComparison.OrdinalIgnoreCase) ||
        eventName.StartsWith("BGM_St_", StringComparison.OrdinalIgnoreCase) ||
        eventName.StartsWith("BGM_Ev_", StringComparison.OrdinalIgnoreCase);

    private byte* ApplyStageBgmRedirect(byte* eventName, string name)
    {
        nint overrideAnsi = Volatile.Read(ref _stageBgmOverrideAnsi);
        string? overrideName = Volatile.Read(ref _stageBgmOverrideName);
        if (overrideAnsi == 0 || overrideName is null ||
            name.Equals(overrideName, StringComparison.OrdinalIgnoreCase) || !ShouldRedirectStageBgmEvent(name))
            return eventName;

        long nowMs = Environment.TickCount64;
        if (nowMs >= Volatile.Read(ref _nextBgmRedirectLogMs))
        {
            Volatile.Write(ref _nextBgmRedirectLogMs, nowMs + 5000);
            _log($"stage bgm: redirected {name} -> {overrideName}");
        }
        return (byte*)overrideAnsi;
    }

    private int OnBgmPostEvent(byte* eventName, uint flags)
    {
        try
        {
            string name = ReadBoundedAscii(eventName);
            if (!IsSurvivorsAudioScoped && !t_invokingStageBgm &&
                IsCapturableTownBgmEvent(name) &&
                ReadMemory(_symbols.Phase, out uint ph) && TrainingGate.IsTownPhase(ph))
            {
                Volatile.Write(ref _lastTownBgm, new TownBgmCapture(ph, name));
            }
            if (IsSurvivorsAudioScoped)
            {
                if (ShouldSuppressSurvivorsBgmEvent(name, _em7600Present))
                {
                    if (!_em7600BgmSuppressedLogged)
                    {
                        _em7600BgmSuppressedLogged = true;
                        _log($"bgm guard: suppressed Em7600 BGM event {name}");
                    }
                    return 1;
                }
                eventName = ApplyStageBgmRedirect(eventName, name);
            }
        }
        catch { /* Keep BGM event dispatch safe. */ }
        return _bgmPostEventHook!.OriginalFunction(eventName, flags);
    }

    private uint OnWwisePostEventByName(byte* eventName, nint gameObj, uint flags)
    {
        try
        {
            string name = ReadBoundedAscii(eventName);
            if (!IsSurvivorsAudioScoped && !t_invokingStageBgm &&
                IsCapturableTownBgmEvent(name) &&
                ReadMemory(_symbols.Phase, out uint ph) && TrainingGate.IsTownPhase(ph))
            {
                Volatile.Write(ref _lastTownBgm, new TownBgmCapture(ph, name));
            }
            if (IsSurvivorsAudioScoped)
            {
                if (ShouldSuppressSurvivorsBgmEvent(name, _em7600Present))
                    return 0u;
                eventName = ApplyStageBgmRedirect(eventName, name);
            }
        }
        catch { /* Keep Wwise BGM event dispatch safe. */ }
        return _wwisePostEventHook!.OriginalFunction(eventName, gameObj, flags);
    }

    private uint OnPlaySeByName(byte* eventName, uint a2, nint a3)
    {
        try
        {
            if (IsSurvivorsAudioScoped && ShouldSuppressSurvivorsSeEvent(ReadBoundedAscii(eventName)))
                return 0u;
        }
        catch { /* Keep SE event dispatch safe. */ }
        return _playSeByNameHook!.OriginalFunction(eventName, a2, a3);
    }

    private void UpdatePartySlotLookup(ReadOnlySpan<PartySlot> party)
    {
        if (party.IsEmpty)
        {
            Volatile.Write(ref _partySlotBehaviors, []);
            return;
        }
        var next = new (int Slot, nint Behavior, nint StatOwner)[party.Length];
        for (int i = 0; i < party.Length; i++)
            next[i] = (i, party[i].Behavior, party[i].StatOwner);
        Volatile.Write(ref _partySlotBehaviors, next);
    }

    private void OnExPlayerInholeAdd(nint self, nint pullVec)
    {
        // Prevent boss cutscene suction/vortex pulls (Managarmr, Beelzebub, etc.) from dragging players to the arena edge.
        if (_combatHooksActive)
            return;
        _inholeAddHook!.OriginalFunction(self, pullVec);
    }

    private bool HasValidNetSyncOwner(nint self)
    {
        if ((nuint)self > 0x10000 &&
            ReadMemory(self + 8, out nint netObj) && (nuint)netObj > 0x10000 &&
            ReadMemory(netObj, out nint inner) && (nuint)inner > 0x10000)
            return true;
        var count = Interlocked.Increment(ref _netSyncNullGuards);
        if (count == 1 || count % 100 == 0)
            _log($"NetworkSync null-owner dereference prevented (count={count})");
        return false;
    }

    private void OnNetSyncSendHp(nint self)
    {
        if (!HasValidNetSyncOwner(self)) return;
        _netSyncSendHpHook!.OriginalFunction(self);
    }

    private void OnNetSyncSlot20(nint self, nint arg)
    {
        if (!HasValidNetSyncOwner(self)) return;
        _netSyncSlot20Hook!.OriginalFunction(self, arg);
    }

    private void OnNetSyncSlot16(nint self, nint arg)
    {
        if (!HasValidNetSyncOwner(self)) return;
        _netSyncSlot16Hook!.OriginalFunction(self, arg);
    }

    private void OnNetSyncSlot18(nint self, nint arg)
    {
        if (!HasValidNetSyncOwner(self)) return;
        _netSyncSlot18Hook!.OriginalFunction(self, arg);
    }

    private void OnNetSyncSlot23(nint self, nint arg)
    {
        if (!HasValidNetSyncOwner(self)) return;
        _netSyncSlot23Hook!.OriginalFunction(self, arg);
    }

    private byte OnNetSyncEmInit(nint self) =>
        HasValidNetSyncOwner(self) ? _netSyncEmInitHook!.OriginalFunction(self) : (byte)0;

    private byte OnNetSyncPlInit(nint self) =>
        HasValidNetSyncOwner(self) ? _netSyncPlInitHook!.OriginalFunction(self) : (byte)0;

    public DiagnosticsSnapshot PopulateDiagnostics(DiagnosticsSnapshot baseDiag, float fps, float meanMs, int p95Ms, int p99Ms, long privateMiB, long workingMiB, long gpuMiB)
    {
        var (seUsed, seCap, emUsed, emCap) = ReadAudioPoolStats();
        return baseDiag with
        {
            Fps = fps,
            FrameMeanMs = meanMs,
            FrameP95Ms = p95Ms,
            FrameP99Ms = p99Ms,
            PrivateMiB = privateMiB,
            WorkingMiB = workingMiB,
            GpuLocalMiB = gpuMiB,
            PendingSpawns = _requests.Count,
            TotalCreated = _totalCreated,
            TotalRetired = _totalRetired,
            EntityTableUsed = _lastEntityTableUsed,
            EntityTableCapacity = _lastEntityTableCapacity,
            ActiveVfx = _activeEffects.Count,
            PendingVfx = _pendingEffects.Count,
            WaveMobLevel = Math.Max(baseDiag.WaveMobLevel, _latestWaveMobLevel),
            EnemyAtkMult = (float)Encounters.EnemyAttackScale(Math.Max(baseDiag.WaveMobLevel, _latestWaveMobLevel)),
            NetSyncNullGuards = Volatile.Read(ref _netSyncNullGuards),
            StrayPromoted = _strayPromoted,
            StrayDeadCleaned = _strayDeadCleaned,
            ActiveHooks = _activeHooksSummary,
            SeUsed = seUsed,
            SeCapacity = seCap,
            EmitterUsed = emUsed,
            EmitterCapacity = emCap
        };
    }

    private int OnReceptionQuestResultEnter(nint self)
    {
        try
        {
            if (ReadMemory(_symbols.QuestSystem, out nint qs) && (nuint)qs > 0x10000 &&
                ReadMemory(qs + QsResultQuestIdOffset, out int resultQuestId) && resultQuestId == QuestId &&
                ReadMemory(qs + QsRankOffset, out int _))
            {
                *(int*)(qs + QsRankOffset) = ForcedRankSPlus;
                _log($"forced quest clear rank to S+ ({ForcedRankSPlus}) for {QuestId:x6}");
            }
        }
        catch { /* Keep native quest result entry safe. */ }
        return _resultEnterHook!.OriginalFunction(self);
    }

    private void GuardPlayerArenaBounds(nint playerBehavior, ref Vector3 pos)
    {
        // p701 / r710 (Forgotten Sky) native collision cylinder (st7/r710/r710.col Mesh 0) is a 60.0m-radius
        // 24-gon centered at world (0, 0, 0) (inscribed apothem 59.49m; r710 navmesh edge 59.02-59.27m).
        // Trigger at the 60.0m physical wall so normal movement reaches the real barrier with zero early margin,
        // while boss pulls/clips past the wall or off-height are placed cleanly back inside the walkable floor.
        const float triggerRadius = 60.0f;
        const float clampRadius = 58.8f;
        var dx = pos.X;
        var dz = pos.Z;
        var horizDistSq = dx * dx + dz * dz;
        if (!_playerEnteredArena)
        {
            if (horizDistSq <= triggerRadius * triggerRadius)
                _playerEnteredArena = true;
            return;
        }
        var outHoriz = horizDistSq > triggerRadius * triggerRadius;
        var outVert = MathF.Abs(pos.Y) > 14f;
        if (!outHoriz && !outVert) return;
        var safePos = pos;
        if (outHoriz)
        {
            var scale = clampRadius / MathF.Sqrt(horizDistSq);
            safePos.X = dx * scale;
            safePos.Z = dz * scale;
        }
        if (outVert)
            safePos.Y = 0f;
        if (TryModel(playerBehavior, out _, out var model, out var table) &&
            ReadMemory(table + 0xe8, out nint setPos) && _symbols.IsCode(setPos))
        {
            var raw = stackalloc byte[31];
            var aligned = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
            *aligned = new Vector4(safePos, 1f);
            ((delegate* unmanaged<nint, Vector4*, void>)setPos)(model, aligned);
            pos = safePos;
        }
    }

    private const uint GreenPotionItemId = 0x3916849cu; // Cure Potion (verified from AddCurePotionAction 0x141b0975e)

    public bool TryGrantGreenPotion(int count = 1)
    {
        if (!OnStageThread || !_symbols.PotionGrantVerified || !IsCombatFrame || _ending || count <= 0)
            return false;
        try
        {
            if (!ReadMemory(_symbols.ItemManager, out nint itemMgr) || (nuint)itemMgr <= 0x10000)
                return false;
            int overflow = ((delegate* unmanaged<nint, uint, int, int>)_symbols.ItemGetOverflow)(itemMgr, GreenPotionItemId, count);
            if (overflow >= count)
                return false;
            ((delegate* unmanaged<nint, uint, int, byte, void>)_symbols.ItemAdd)(itemMgr, GreenPotionItemId, count, 1);
            return true;
        }
        catch (Exception e)
        {
            _log($"green potion grant fault ({e.GetType().Name}: {e.Message})");
            return false;
        }
    }

    private void OnSummonGaugeAddPoint(nint gauge, float delta)
    {
        if (_combatHooksActive && float.IsFinite(delta) && delta > 0f)
        {
            try
            {
                if (ReadMemory(_symbols.SummonManager, out nint mgr) && (nuint)mgr > 0x10000 && gauge == mgr + 0x1fb0)
                    delta = SummonRefreshLogic.ScaleNativeChargeDelta(delta);
            }
            catch { /* Keep native summon gauge safe on unexpected state. */ }
        }
        _summonGaugeAddHook!.OriginalFunction(gauge, delta);
    }

    private void PumpSummonSystem(double dt)
    {
        if (!_symbols.SummonSystemVerified) return;
        try
        {
            if (!ReadMemory(_symbols.SummonManager, out nint mgr) || (nuint)mgr <= 0x10000 ||
                !ReadMemory(_symbols.SummonDataManager, out nint dataMgr) || (nuint)dataMgr <= 0x10000)
                return;

            // Active summon state at SummonManager+0x3e4 (CheckSummonEnd 0x1432196b0: active in 2..6).
            var summonActive = ReadMemory(mgr + 0x444, out int summonState) &&
                SummonRefreshLogic.IsSummonActive(summonState);
            _summonActive = summonActive;

            int equippedMask = 0;
            for (int slot = 0; slot < 4; slot++)
            {
                if (ReadMemory(dataMgr + 0x280 + slot * 4, out int summonId) && summonId != 0)
                    equippedMask |= 1 << slot;
            }

            // Acquire SummonManager's native std::mutex at +0x10 (same lock used by AddGauge & HUD).
            var mtx = mgr + 0x10;
            if (((delegate* unmanaged<nint, int>)_symbols.MtxLock)(mtx) != 0)
                return;

            bool refreshed = false;
            try
            {
                if (*(int*)(mgr + 0x5c) == int.MaxValue)
                    return;

                // 1. Passive summon gauge fill via native SummonGauge::AddPoint (0x142032880).
                int currentStock = *(int*)(mgr + 0x1fb0);
                int maxStock = *(int*)(mgr + 0x1fb4);
                float threshold = *(float*)(mgr + 0x1fbc);
                nint vecBegin = *(nint*)(mgr + 0x20b0);
                nint vecEnd = *(nint*)(mgr + 0x20b8);
                if (vecBegin != vecEnd && (nuint)vecBegin > 0x10000 && vecEnd > vecBegin)
                {
                    long count = (vecEnd - vecBegin) >> 2;
                    if (count > 0 && count <= 32)
                    {
                        int idx = Math.Clamp(currentStock, 0, (int)count - 1);
                        threshold = *(float*)(vecBegin + idx * 4);
                    }
                }
                float delta = SummonRefreshLogic.ComputePassiveGaugeDelta(
                    dt, threshold, currentStock, maxStock, summonActive);
                if (delta > 0f)
                {
                    if (_summonGaugeAddHook is not null)
                        _summonGaugeAddHook.OriginalFunction(mgr + 0x1fb0, delta);
                    else
                        ((delegate* unmanaged<nint, float, void>)_symbols.SummonGaugeAddPoint)(mgr + 0x1fb0, delta);
                }

                // 2. Conflux-style refresh: once all equipped summons are used and the last summon finishes,
                // reset all slot used-flags at SummonManager+0x1ccc..+0x1ccf (matching ResetSummonInfoInSerialBossBattle).
                int usedMask = 0;
                for (int slot = 0; slot < 4; slot++)
                {
                    if (*(byte*)(mgr + 0x1ccc + slot) != 0)
                        usedMask |= 1 << slot;
                }
                if (SummonRefreshLogic.ShouldRefreshAllSummons(equippedMask, usedMask, summonActive))
                {
                    for (int slot = 0; slot < 4; slot++)
                        *(byte*)(mgr + 0x1ccc + slot) = 0;
                    refreshed = true;
                }
            }
            finally
            {
                ((delegate* unmanaged<nint, void>)_symbols.MtxUnlock)(mtx);
            }

            if (refreshed)
            {
                _summonsRefreshedBannerPending = true;
                _log($"conflux summon refresh: restored all equipped summon slots (mask=0x{equippedMask:x})");
            }
        }
        catch { /* Keep native summon updates fault-isolated. */ }
    }

    private void SetDamageUncap(bool enable)
    {
        if (!_symbols.DamageUncapVerified || _damageUncapPatched == enable) return;
        try
        {
            // Patch the 6 verified 99,999,999 (0x5f5e0ff/0x5f5e100) immediates in DamageApply to int.MaxValue while inside 40a332.
            nint patchA = _symbols.DamageCapPatchA;
            nint patchB = _symbols.DamageCapPatchB;
            int cmpVal = enable ? int.MaxValue : 100_000_000;
            int capVal = enable ? int.MaxValue : 99_999_999;

            if (VirtualProtect(patchA, 24, ExecuteReadWrite, out var oldProtA) != 0)
            {
                try
                {
                    *(int*)(patchA + 1) = cmpVal;   // cmp eax, ...
                    *(int*)(patchA + 13) = capVal;  // mov [rsi+0xd4], ...
                    *(int*)(patchA + 18) = capVal;  // mov eax, ...
                    FlushInstructionCache(-1, patchA, 24);
                }
                finally { VirtualProtect(patchA, 24, oldProtA, out _); }
            }
            if (VirtualProtect(patchB, 42, ExecuteReadWrite, out var oldProtB) != 0)
            {
                try
                {
                    *(int*)(patchB + 6) = cmpVal;   // cmp [rsi+0xd4], ...
                    *(int*)(patchB + 18) = capVal;  // mov [rsi+0xd4], ...
                    *(int*)(patchB + 37) = capVal;  // mov [rsi+0x2bc], ...
                    FlushInstructionCache(-1, patchB, 42);
                }
                finally { VirtualProtect(patchB, 42, oldProtB, out _); }
            }
            _damageUncapPatched = enable;
        }
        catch (Exception e)
        {
            _log($"damage uncap patch {(enable ? "apply" : "restore")} failed ({e.GetType().Name}: {e.Message})");
        }
    }

    private void OnCameraAppUpdate(nint cameraApp)
    {
        var prevInGame = t_inSurvivorsCamGame;
        var prevCam = t_survivorsCamApp;
        try
        {
            var isLiveSurvivorsCam = _symbols.CameraGame != 0 && cameraApp == _symbols.CameraGame &&
                !_ending && !_faulted && Frame.Ready && !StageBlocked() &&
                ((_context != 0 && Frame.InQuest) || (_trainingActive && _trainingCameraZoom && Frame.IsTraining));
            t_inSurvivorsCamGame = isLiveSurvivorsCam;
            t_survivorsCamApp = isLiveSurvivorsCam ? cameraApp : 0;
        }
        catch
        {
            t_inSurvivorsCamGame = false;
            t_survivorsCamApp = 0;
        }
        try
        {
            _camAppHook!.OriginalFunction(cameraApp);
        }
        finally
        {
            t_inSurvivorsCamGame = prevInGame;
            t_survivorsCamApp = prevCam;
        }
    }

    private void OnCommitViewProj(nint pRenderCam, float* pos, float* target, float* up, float rollRad, byte updateAudio, byte copyPrevMats)
    {
        if (t_inSurvivorsCamGame && pos != null && target != null)
        {
            try
            {
                var curPos = new Vector3(pos[0], pos[1], pos[2]);
                var curTgt = new Vector3(target[0], target[1], target[2]);
                var fromTgt = curPos - curTgt;
                if (float.IsFinite(curPos.X) && float.IsFinite(curPos.Y) && float.IsFinite(curPos.Z) &&
                    float.IsFinite(curTgt.X) && float.IsFinite(curTgt.Y) && float.IsFinite(curTgt.Z) &&
                    fromTgt.LengthSquared() > 0.04f)
                {
                    var dir = Vector3.Normalize(fromTgt);
                    var newPos = curPos + dir * QuestCameraBackOffset + new Vector3(0f, QuestCameraHeightOffset, 0f);
                    var newTgt = curTgt + new Vector3(0f, QuestCameraTargetHeightOffset, 0f);

                    var rawPos = stackalloc byte[31];
                    var alignedPos = (float*)(((nuint)rawPos + 15) & ~(nuint)15);
                    alignedPos[0] = newPos.X; alignedPos[1] = newPos.Y; alignedPos[2] = newPos.Z; alignedPos[3] = 1f;

                    var rawTgt = stackalloc byte[31];
                    var alignedTgt = (float*)(((nuint)rawTgt + 15) & ~(nuint)15);
                    alignedTgt[0] = newTgt.X; alignedTgt[1] = newTgt.Y; alignedTgt[2] = newTgt.Z; alignedTgt[3] = 1f;

                    // Keep cCameraApp's committed pose synced for LOD/shadows/audio while leaving internal +0x100/+0x110 untouched.
                    var camApp = t_survivorsCamApp;
                    if ((nuint)camApp > 0x10000 && ((nuint)camApp & 0xF) == 0 && ReadMemory(camApp + 0x54, out float _))
                    {
                        var pCommittedPos = (float*)(camApp + 0x10);
                        pCommittedPos[0] = newPos.X; pCommittedPos[1] = newPos.Y; pCommittedPos[2] = newPos.Z; pCommittedPos[3] = 1f;
                        var pCommittedTgt = (float*)(camApp + 0x20);
                        pCommittedTgt[0] = newTgt.X; pCommittedTgt[1] = newTgt.Y; pCommittedTgt[2] = newTgt.Z; pCommittedTgt[3] = 1f;
                        if (_symbols.UpdateCameraAngles != 0)
                            ((delegate* unmanaged<nint, void>)_symbols.UpdateCameraAngles)(camApp);
                    }

                    _commitViewProjHook!.OriginalFunction(pRenderCam, alignedPos, alignedTgt, up, rollRad, updateAudio, copyPrevMats);
                    return;
                }
            }
            catch { /* Fall through to unmodified native camera commit. */ }
        }
        _commitViewProjHook!.OriginalFunction(pRenderCam, pos, target, up, rollRad, updateAudio, copyPrevMats);
    }

    private bool TryActiveCamera(out nint camera)
    {
        camera = 0;
        return ReadMemory(_symbols.CameraIndex, out int index) && index is >= 0 and < 12 &&
            ReadMemory(_symbols.CameraTable + index * 8, out camera) && (nuint)camera > 0x10000;
    }

    public bool SetUpgradePause(bool paused)
    {
        if (!OnStageThread) return false;
        if (!paused)
        {
            _paused = false;
            return true;
        }
        if (!IsCombatFrame || !Frame.CombatAllowed || !IsCombatSessionActive)
            return false;
        _paused = true;
        return true;
    }

    public bool TryProject(Vector3 position, out Vector2 normalized)
    {
        normalized = default;
        if (!OnStageThread || !IsCombatFrame || _symbols.CameraProject == 0 ||
            !ReadMemory(_symbols.CameraIndex, out int mode) || mode != 0 ||
            !TryActiveCamera(out var camera) || _symbols.CameraGame == 0 || camera != _symbols.CameraGame ||
            !ReadMemory(camera + 0x60, out nint view) || !ReadMemory(view + 0x9a8, out int x) || !ReadMemory(view + 0x9ac, out int y) ||
            !ReadMemory(view + 0x9b0, out int width) || !ReadMemory(view + 0x9b4, out int height) || width <= 0 || height <= 0) return false;
        var raw = stackalloc byte[47];
        var aligned = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
        aligned[0] = new Vector4(position, 1f);
        if (((delegate* unmanaged<nint, Vector4*, Vector4*, int>)_symbols.CameraProject)(camera, aligned + 1, aligned) == 0)
            return false;
        normalized = new((aligned[1].X - x) / width, (aligned[1].Y - y) / height);
        return normalized.X is >= 0 and <= 1 && normalized.Y is >= 0 and <= 1;
    }

    private bool TryPosition(nint behavior, out Vector3 position)
    {
        position = default;
        return ReadMemory(behavior + 0x28, out nint part) && TryPartPosition(part, out position);
    }

    private bool TryPartPosition(nint part, out Vector3 position)
    {
        position = default;
        if (!ReadMemory(part + 8, out nint model) || !ReadMemory(model, out nint table) || !_symbols.IsVtable(table) ||
            !ReadMemory(table + 0x110, out nint get) || !_symbols.IsCode(get)) return false;
        var raw = stackalloc byte[31];
        var aligned = (Vector4*)(((nuint)raw + 15) & ~(nuint)15);
        *aligned = new Vector4(float.NaN);
        ((delegate* unmanaged<nint, Vector4*, void>)get)(model, aligned);
        position = new(aligned->X, aligned->Y, aligned->Z);
        return float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }

    private bool TryModel(nint behavior, out nint part, out nint model, out nint table)
    {
        part = model = table = 0;
        return ReadMemory(behavior + 0x28, out part) && ReadMemory(part + 8, out model) &&
            ReadMemory(model, out table) && _symbols.IsVtable(table);
    }

    // ---- Sir Barrold Training Sandbox (Grandcypher Deck pe90 / Em2700) ----

    public bool SetTrainingSandboxActive(bool active)
    {
        if (!OnStageThread) return false;
        if (!active)
        {
            LeaveTrainingSandbox();
            return true;
        }
        if (!_trainingAvailable || _context != 0 || _faulted || _unsupported)
            return false;
        if (_trainingActive) return true;
        _trainingActive = true;
        _trainingEnteredAt = Stopwatch.GetTimestamp();
        _trainingCleanupPending = false;
        _activeWorldPropAsset = 0;
        _activeWorldPropStartedAt = 0;
        _slowPlacementLogs = 0;
        _slowStageLogs = 0;
        _vfxBankQueue.Reset();
        _paused = false;
        _ending = false;
        ResetFrozenTimerState();
        SetDamageUncap(true);
        _placementActive = true;
        _combatHooksActive = true;
        RefreshTrainingDummy(force: true);
        _log($"entered Chaos++ Survivors Training Sandbox (pe90; Sir Barrold={(_trainingDummyHandle.Object != 0 ? "found" : "pending")})");
        return true;
    }

    public void SetTrainingCameraZoom(bool enabled)
    {
        if (!OnStageThread) return;
        _trainingCameraZoom = enabled && _trainingActive;
    }

    public bool TryGetTrainingDummy(out ActorKey key, out Vector3 position)
    {
        key = default;
        position = default;
        if (!_trainingActive || _trainingDummyHandle.Object == 0 || !DummyMatches())
            return false;
        if (TryPosition(_trainingDummyBeh, out var pos))
            _trainingDummyPos = pos;
        key = _trainingDummyHandle.Key;
        position = _trainingDummyPos;
        return Encounters.ValidPosition(position);
    }

    public void InjectSandboxCombatEvent(int partySlot, CombatEventKind kind, bool isCrit, uint attackFlags = 0)
    {
        if (!OnStageThread || !_trainingActive || !Frame.IsTraining) return;
        Vector3 memberPos = Frame.PlayerPosition;
        if (Frame.PartyMembers is { Length: > 0 } members)
        {
            int idx = Math.Clamp(partySlot, 0, members.Length - 1);
            if (Encounters.ValidPosition(members[idx].Position))
                memberPos = members[idx].Position;
            partySlot = idx;
        }
        else
        {
            partySlot = 0;
        }
        Vector3 targetPos = TryGetTrainingDummy(out _, out var dpos)
            ? dpos
            : memberPos + new Vector3(0f, 0f, 3.5f);
        uint resolvedFlags = attackFlags;
        if (kind == CombatEventKind.SkillHit) resolvedFlags |= CritOverflow.HitSkillAttackFlag;
        if (kind == CombatEventKind.SbaHit) resolvedFlags |= CritOverflow.HitSbaAttackFlag;
        if (_combatEvents.Count < 96)
            _combatEvents.Enqueue(new CombatEvent(partySlot, kind, memberPos, targetPos, 25000, isCrit || kind == CombatEventKind.CritHit, resolvedFlags));
    }

    public bool SetPartyMemberHpFraction(int partySlot, float fraction)
    {
        if (!OnStageThread || !_trainingActive || !Frame.IsTraining) return false;
        try
        {
            Span<PartySlot> party = stackalloc PartySlot[4];
            int count = EnumerateParty(party);
            if ((uint)partySlot >= (uint)count) return false;
            var member = party[partySlot];
            var owner = member.StatOwner;
            if (!ReadMemory(owner + ExHp + 0x18, out ulong maxHp) || maxHp <= 1)
                return false;
            ulong targetHp = (ulong)Math.Clamp(Math.Round(maxHp * Math.Clamp(fraction, 0.05f, 1f)), 1.0, (double)maxHp);
            *(ulong*)(owner + ExHp + 0x10) = targetHp;
            if (member.Behavior != owner && ReadMemory(member.Behavior + ExHp + 0x10, out ulong _))
                *(ulong*)(member.Behavior + ExHp + 0x10) = targetHp;
            return true;
        }
        catch { return false; }
    }

    private void LeaveTrainingSandbox(bool stageExit = false)
    {
        if (!_trainingActive) return;
        _trainingActive = false;
        _trainingEnteredAt = 0;
        _trainingCameraZoom = false;
        _activeWorldPropAsset = 0;
        _activeWorldPropStartedAt = 0;
        _combatHooksActive = false;
        Volatile.Write(ref _partyBehaviorPtrs, []);
        Volatile.Write(ref _partySlotBehaviors, []);
        Volatile.Write(ref _bossBehaviorPtrs, []);
        _sbaDamageBonusPercent = 0f;
        _skillDamageBonusPercent = 0f;
        _summonDamageBonusPercent = 0f;
        _normalAttackDamageBonusPercent = 0f;
        _gatekeeperExposures.Clear();
        Volatile.Write(ref _gatekeeperFrozenTime, 0);
        _paused = false;
        _conflux.CloseOffer();
        SetDamageUncap(false);
        RestorePartyBaselines();
        StopRequests(TrainingContextSentinel, allowBlocking: stageExit);
        ClearPendingEffects(allowBlocking: stageExit);
        RetireAllTreasureChests(TrainingContextSentinel, allowBlocking: stageExit);
        RetireAllXpShards(TrainingContextSentinel, allowBlocking: stageExit);
        RetireAllSierokarte(TrainingContextSentinel, allowBlocking: stageExit);
        RetireAllHistoriath(TrainingContextSentinel, allowBlocking: stageExit);
        RetireAllRolan(TrainingContextSentinel, allowBlocking: stageExit);
        RetireAllWagerAltars(TrainingContextSentinel, allowBlocking: stageExit);
        if (stageExit) FlushDeferredAssetReleases();
        ClearCombatEvents();
        var now = Stopwatch.GetTimestamp();
        foreach (var actor in _actors.Values)
            if (actor.Context == TrainingContextSentinel && actor.RetireAt == 0) actor.RetireAt = now;
        foreach (var effect in _activeEffects)
            if (effect.Context == TrainingContextSentinel) effect.RetireAt = now;
        _trainingCleanupPending = !stageExit && HasPendingObjects(TrainingContextSentinel);
        _placementActive = _context != 0 || _trainingCleanupPending;
        _log($"exited Chaos++ Survivors Training Sandbox{(stageExit ? " (stage exit)" : "")}; restored party baselines and scheduled sandbox cleanup");
    }

    private bool HasPendingObjects(nint context)
    {
        foreach (var actor in _actors.Values)
            if (actor.Context == context) return true;
        foreach (var effect in _activeEffects)
            if (effect.Context == context) return true;
        foreach (var chest in _treasureChests.Values)
            if (chest.Context == context) return true;
        foreach (var shard in _xpShards.Values)
            if (shard.Context == context) return true;
        foreach (var npc in _sierokartes.Values)
            if (npc.Context == context) return true;
        foreach (var npc in _historiaths.Values)
            if (npc.Context == context) return true;
        foreach (var b in _rolans.Values)
            if (b.Context == context) return true;
        foreach (var a in _wagerAltars.Values)
            if (a.Context == context) return true;
        return false;
    }

    private bool DummyMatches() =>
        _trainingDummyHandle.Object != 0 &&
        _trainingDummyBeh != 0 &&
        Live(_trainingDummyHandle) &&
        ReadMemory(_trainingDummyHandle.Object + ObjectBehavior, out nint actual) && actual == _trainingDummyBeh &&
        ReadMemory(actual, out nint vt) && vt == _symbols.Em2700Vtable &&
        ReadMemory(actual + ExHp, out nint hpVt) && hpVt == _trainingDummyHpVt;

    private void ClearTrainingDummy(bool resetScanTimer = false)
    {
        _trainingDummyHandle = default;
        _trainingDummyBeh = 0;
        _trainingDummyHpVt = 0;
        _trainingDummyDamageFn = 0;
        _trainingDummyPos = default;
        _trainingDummyMaxHp = 1;
        if (resetScanTimer) _nextDummyScan = 0;   // resetting it on every failed scan forced a full EntityTable walk each frame
    }

    /// <summary>Only the Sir Barrold practice stage, or an unknown stage with no quest, can host the training dummy.</summary>
    internal static bool IsTrainingCandidate(bool isTarget, bool offline, bool faulted, bool unsupported,
        uint phase, bool hasQuestContext, int questId) =>
        TrainingGate.IsCandidate(isTarget, offline, faulted, unsupported, phase, hasQuestContext, questId);

    private bool RefreshTrainingDummy(bool force = false)
    {
        if (_symbols.Em2700Vtable == 0) return false;
        if (_trainingDummyHandle.Object != 0 && DummyMatches())
        {
            if (TryPosition(_trainingDummyBeh, out var p)) _trainingDummyPos = p;
            return true;
        }
        var now = Stopwatch.GetTimestamp();
        if (!force && now < _nextDummyScan) return false;
        _nextDummyScan = now + (_lastDummyScanPhase == TrainingPhase ? Stopwatch.Frequency / 4 : Stopwatch.Frequency);
        if (!TryEntityTable(out var objects, out var generations, out var capacity)) return false;
        var count = (int)capacity;
        if (_scannedObjects.Length < count)
        {
            _scannedObjects = new nint[count];
            _scannedGens = new nint[count];
        }
        if (!ReadArray(objects, _scannedObjects, count) || !ReadArray(generations, _scannedGens, count)) return false;

        for (int slot = 0; slot < count; slot++)
        {
            if (_scannedGens[slot] == 0) continue;
            var obj = _scannedObjects[slot];
            if ((nuint)obj <= 0x10000) continue;
            if (!ReadMemory(obj + ObjectBehavior, out nint beh) || (nuint)beh <= 0x10000) continue;
            if (!ReadMemory(beh, out nint vt) || vt != _symbols.Em2700Vtable) continue;
            if (!ReadMemory(obj + ObjectHandle, out EntityHandle handle) || handle.Object != obj || !Live(handle)) continue;
            if (!ReadMemory(beh + ExHp, out nint hpVt) || !_symbols.IsVtable(hpVt) ||
                !ReadMemory(hpVt + 0x50, out nint dmgFn) || !_symbols.IsCode(dmgFn))
                continue;
            _trainingDummyHandle = handle;
            _trainingDummyBeh = beh;
            _trainingDummyHpVt = hpVt;
            _trainingDummyDamageFn = dmgFn;
            if (TryPosition(beh, out var pos)) _trainingDummyPos = pos;
            if (ReadMemory(beh + ExHp + 0x18, out ulong mx) && mx > 0) _trainingDummyMaxHp = mx;
            return true;
        }
        _trainingDummyHandle = default;
        _trainingDummyBeh = 0;
        _trainingDummyHpVt = 0;
        _trainingDummyDamageFn = 0;
        return false;
    }
}
