using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace ChaosSurvivors;

// GBFR 2.1.1. Verifies signatures against the on-disk PE image so sibling mods hooking live prologues
// (such as ExHp[16] SubtractHp at 0x1f75ec0) never invalidate symbol resolution.
internal sealed unsafe partial class NativeSymbols
{
    private readonly record struct PeSection(uint VirtualAddress, uint VirtualSize, uint RawPointer, uint RawSize);

    private readonly uint _imageSize;
    private readonly ulong _peImageBase;
    private readonly (uint Start, uint End) _text;
    private readonly (uint Start, uint End) _rdata;
    private readonly (uint Start, uint End) _data;
    private readonly PeSection[] _sections;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, bool> _emVtableCache = new(); // behaviour trees may update on worker threads
    private FileStream? _diskStream;

    public nint Base { get; }

    // Core quest, stage, party, and spawning symbols
    public nint StageUpdate, PlacementUpdate, TreeUpdate, HitPairTest, QuestSystem, ManualManager, Phase,
        EntityTable, PartyHandles, GameFlagsA, GameFlagsB, StageFade, GameOver,
        CreateObject, LoadObject, DestroyObject, ObjectManager, EnemyMemberName, TlsIndex, SetupStatus, StatusRow,
        CarrierVtable, CarrierTargetCheck, RegisterTarget, RemoveTarget, GetBody, GetHud,
        SignalSlot, SignalCheck, PlayerStatBlockGetter, Pl2000StatBlockGetter;

    // Optional camera, combat helper, VFX/SFX, quest rank, and Conflux UI symbols
    public nint CameraGame;
    public nint CameraIndex, CameraTable, CameraUpdate, CameraProject, CameraAppUpdate, CommitViewProj, UpdateCameraAngles;
    public nint DragonFormToggle, EmTeleport, EmAddStatus, ExPlayerInholeAdd, ReceptionQuestResultEnter;
    public nint ExStatusAddGeneric, ExStatusAddStackable, ExStatusAddDmgCut, ExStatusAddStoutHeart, ExStatusAddVeil,
        ExStatusAddBarrier, ExStatusAddMirrorImage, ExStatusSetRemainingTime, ExStatusSlot0;
    public nint GatekeeperHpSubtract, GatekeeperDummyDamage, LoadSoundBankCopy, UnloadSoundBank;
    public nint DamageCapPatchA, DamageCapPatchB, ExPlAttackPostCapMult, GetCritDamageMult, SummonExAttackPostCapMult, ExPlDamageApply, ExPlDamageModify, DamageApply, PlayerMaxHpFormula, HpBarUpdateHeal, HpBarUpdateDamage, BehaviorPlayerCreateShot;
    public nint RequestAction, Pl1100SelectComboAction, IoScaleCastTime;
    public nint SummonManager, SummonDataManager, SummonGaugeAddPoint, MtxLock, MtxUnlock;
    public nint Em7200Vtable, Em2200Vtable, Em7600Vtable, Em2700Vtable, Em7600GetMinHp, BlackBoardCompId, GetComponent, BlackBoardSetBool;
    public nint NetSyncSendHp, NetSyncSlot20, NetSyncSlot16, NetSyncSlot18, NetSyncSlot23, NetSyncEmInit, NetSyncPlInit;
    public nint LoadResidentAsset, ChainBurstName, Ete00cVtable, Ete00cPlayVfx, StdStringAssignCstr,
        ResolveEstBank, SpawnEstVfx, ReleaseRefPtr, PlaySeByName, EstExists, SeEmitterPool, SeInstancePool, SeHandlePool;
    public nint BaTreasureBoxVtable, TreasureChestName, TreasureChestPlayOpen;
    public nint BaLyriaCrystalVtable, XpCrystalName;
    public nint NormalNpcWeaponVtable, SierokarteName;
    public nint Np0400Vtable, HistoriathName;
    public nint Np0301Vtable, RolanName;
    public nint BaRouletteVtable, BaRouletteName;
    public nint MoneyWallet, AddRupies, AddMsp;
    public nint ItemManager, ItemGetOverflow, ItemAdd, ItemGetCount, ItemGetMaxCount;
    public nint BgmPostEvent, WwisePostEventByName, WwiseBgmObjGlobal, Em7600BgmRefCount;
    public nint DamagePopup, DamagePopupManager, DamagePopupEnabled, UiManager, HudManager, FindUiContainer, EmHpVtable, EmHpBind;
    public nint PlayQuestStartTelop, FadeManager;
    public nint QuestCounterManager, OrderQuest, DeleteOrderQuest, ExEmCoolTimeUpdate;
#pragma warning disable CS0649 // legacy Conflux bindings are retired on 2.1.1 and stay unassigned
    public nint EndlessModeManager, EndlessUiState, UiViewManager, OpenView, RollBuffs, PopulateBuffCard, SetUiText, ConfirmBuff;
#pragma warning restore CS0649
    public uint EmBehaviorBaseTypeDescRva { get; private set; }

    public bool DamageVerified { get; private set; }
    public bool DamageUncapVerified { get; private set; }
    public bool QuestTimerVerified { get; private set; }
    public bool SpellEffectsVerified { get; private set; }
    public bool ConfluxVerified { get; private set; }
    public bool AbilityCooldownStatVerified { get; private set; }
    public bool SbaGainStatVerified { get; private set; }
    public bool SbaHitFlagVerified { get; private set; }
    public bool CritRateStatVerified { get; private set; }
    public bool CritDamageStatVerified { get; private set; }
    public bool EmAttackModeVerified { get; private set; }
    public bool SummonSystemVerified { get; private set; }
    public bool Em7200TransformFixVerified { get; private set; }
    public bool Em2200TransformFixVerified { get; private set; }
    public bool Em7600HpClampFixVerified { get; private set; }
    public bool Em7600BgmRefCountVerified { get; private set; }
    public bool DamagePopupScaleVerified { get; private set; }
    public bool TreasureChestVerified { get; private set; }
    public bool XpCrystalVerified { get; private set; }
    public bool SierokarteVerified { get; private set; }
    public bool HistoriathVerified { get; private set; }
    public bool RolanVerified { get; private set; }
    public bool BaRouletteVerified { get; private set; }
    public bool RupieWalletVerified { get; private set; }
    public bool MspWalletVerified { get; private set; }
    public bool HeroObjectIdVerified { get; private set; }
    public bool AttackCategoryFlagsVerified { get; private set; }
    public bool PotionGrantVerified { get; private set; }
    public bool ItemExchangeVerified { get; private set; }
    public bool ItemSpendVerified { get; private set; }
    public bool PlayerStatusVerified { get; private set; }
    public bool AutoPerfectTimingVerified { get; private set; }
    public bool IoFastChargeVerified { get; private set; }
    public bool DamageVictimPositionVerified { get; private set; }
    public bool QuestCounterVerified { get; private set; }
    public bool EmCoolTimeVerified { get; private set; }

    private NativeSymbols(nint image, string? executablePath)
    {
        Base = image;
        var pe = image + *(int*)(image + 0x3c);
        var count = *(ushort*)(pe + 6);
        var optional = pe + 24;
        _peImageBase = *(ulong*)(optional + 24);
        _imageSize = *(uint*)(optional + 56);
        var section = optional + *(ushort*)(pe + 20);
        _sections = new PeSection[count];
        for (int i = 0; i < count; i++, section += 40)
        {
            var name = Encoding.ASCII.GetString((byte*)section, 8).TrimEnd('\0');
            var vsize = *(uint*)(section + 8);
            var rva = *(uint*)(section + 12);
            var rawSize = *(uint*)(section + 16);
            var rawPtr = *(uint*)(section + 20);
            _sections[i] = new PeSection(rva, vsize, rawPtr, rawSize);
            var end = Math.Min(_imageSize, rva + vsize);
            if (name == ".text") _text = (rva, end);
            if (name == ".rdata") _rdata = (rva, end);
            if (name == ".data") _data = (rva, end);
        }

        if (!string.IsNullOrEmpty(executablePath) && File.Exists(executablePath))
        {
            try
            {
                var stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                Span<byte> hdr = stackalloc byte[8];
                stream.Position = 0x3c;
                if (stream.Read(hdr[..4]) == 4)
                {
                    var diskPe = MemoryMarshal.Read<int>(hdr[..4]);
                    stream.Position = diskPe + 24 + 24;
                    if (stream.Read(hdr) == 8)
                    {
                        _peImageBase = MemoryMarshal.Read<ulong>(hdr);
                        _diskStream = stream;
                    }
                    else
                    {
                        stream.Dispose();
                    }
                }
                else
                {
                    stream.Dispose();
                }
            }
            catch
            {
                _diskStream?.Dispose();
                _diskStream = null;
            }
        }
    }

    public nint At(uint rva) => (nint)((nuint)Base + rva);
    public bool IsCode(nint address) => address - Base >= _text.Start && address - Base < _text.End;
    public bool IsVtable(nint address) => (address & 7) == 0 && address - Base >= _rdata.Start + 8 && address - Base < _rdata.End;
    private bool IsInImage(uint rva) => rva < _imageSize;

    public static NativeSymbols? Resolve(Action<string> log)
    {
        using var process = Process.GetCurrentProcess();
        var module = process.MainModule;
        if (module is null || !module.ModuleName.Equals("granblue_fantasy_relink.exe", StringComparison.OrdinalIgnoreCase))
        {
            log("native bindings require the Granblue Fantasy: Relink 2.1.1 executable");
            return null;
        }

        var s = new NativeSymbols(module.BaseAddress, module.FileName);
        try
        {
            if (s._diskStream is null)
                log("on-disk executable stream unavailable; falling back to live memory verification");
            if (!s.ResolveCore(log)) return null;
            s.ResolveOptional(log);
            s.EnableDirectImageReads(log);
            return s;
        }
        finally
        {
            s._diskStream?.Dispose();
            s._diskStream = null;
        }
    }

    private bool ResolveCore(Action<string> log)
    {
        var stageShape = Matches(0x172306, "F6401401751B") && Matches(0x172313, "F64028017533") &&
            Rip(0x172322, "E9", 5, 0x172400) != 0;
        if (stageShape) StageUpdate = Code(0x172230);
        GameFlagsA = Rip(0x1722ff, "488B05", 7, 0x712bec8);
        GameFlagsB = Rip(0x17230c, "488B05", 7, 0x712bea0);
        StageFade = Rip(0x17234c, "488B0D", 7, 0x7d2c670);
        // Loaded-stage manager update. The nearby 675913 call is element cleanup, not a frame pump.
        // Check both caller arguments, its continuation, and use of those arguments inside the callee.
        if (Rip(0x676194, "488B0D", 7, 0x7bb0e50) != 0 && Matches(0x67619b, "4889DA") &&
            Matches(0x6761a3, "807E0C00") && Matches(0x97fc46, "488955B84889CE4C8B7920"))
            PlacementUpdate = Rip(0x67619e, "E8", 5, 0x97fc10);
        QuestSystem = Slot(0x5651218, "ActiveQuestCondition@BT", 5, 0xde32a0) != 0 &&
            Matches(0x6256ec, "488B8910020000") && Matches(0x625709, "8B4040")
            ? Rip(0xde32af, "488B0D", 7, 0x7d596d0) : 0;
        ManualManager = Slot(0x56287a8, "EmSetManualPlayerTargetAction@BT", 9, 0xd5a520) != 0 &&
            Matches(0xd5a541, "8B400483F803") ? Rip(0xd5a53a, "488B05", 7, 0x7d596b0) : 0;
        Phase = Slot(0x5d4aeb8, "PreparedPlacements@quest@stage", 4, 0x328bf60) != 0
            ? Rip(0x328bf6d, "8B0D", 6, 0x7caa0f8) : 0;
        PartyHandles = Slot(0x5d446c8, "SetPlayerInputLimitSummary@quest@stage", 1, 0x327d3f0) != 0
            ? Rip(0x327d414, "4C8D2D", 7, 0x712f900) : 0;
        EntityTable = Rip(0x327d481, "4C8B0D", 7, 0x711a548);
        GameOver = Slot(0x5d41968, "GameOver@quest@stage", 1, 0x3274de0) != 0 && Matches(0x3274e79, "02000000")
            ? Rip(0x3274e73, "C705", 10, 0x7d23390) : 0;
        LoadObject = Rip(0xb13d8c, "E8", 5, 0xa58d70);
        CreateObject = Rip(0x3b19035, "E8", 5, 0x231c00);
        ObjectManager = Rip(0x3b1901f, "488D0D", 7, 0x7d2c370);
        EnemyMemberName = Rip(0x3b1900c, "488D05", 7, 0x62ac64f);
        if (!Matches(0x62ac64f, "706C6163656D656E745F656E656D795F6D656D62657200")) EnemyMemberName = 0;
        TlsIndex = Rip(0x231c35, "8B05", 6, 0x710ad88);
        DestroyObject = Rip(0xd3b6b8, "E9", 5, 0x229f00);
        SetupStatus = Matches(0xb626b9, "418D40FF83F806B803000000410F42C08991D81500008981DC150000") ? Code(0xb626b0) : 0;
        StatusRow = SetupStatus != 0 ? Rip(0xb626ee, "E8", 5, 0xb62430) : 0;
        if (StatusRow == 0) StatusRow = Code(0xb62430);
        TreeUpdate = Matches(0xb3d751, "488D8E40060000") ? Rip(0xb3d758, "E8", 5, 0x223e3b0) : 0;
        HitPairTest = Rip(0x6d5cbd, "E8", 5, 0x21fcb10);
        CarrierVtable = Vtable(0x5c2ea38, "Em1500");
        CarrierTargetCheck = Slot(0x55d5dd0, "ExEMLockOn", 7, 0x209eef0);
        RegisterTarget = Rip(0x9e86d1, "E8", 5, 0x209e240);
        RemoveTarget = Slot(0x55a5d08, "ExLockOn", 6, 0x209e220) != 0
            ? Rip(0x209e237, "E9", 5, 0x6ff920) : 0;
        GetBody = Slot(0x5648f98, "CollisionScaleAction@BT", 10, 0xdcc160) != 0
            ? Rip(0xdcc1eb, "E8", 5, 0xd41e40) : 0;
        GetHud = Rip(0x6ee15b, "4C8B05", 7, 0x711a548) != 0 ? Code(0x6ee150) : 0;
        SignalSlot = Vtable(0x5d4a2d8, "RecvSignal@quest@stage") is var table && table != 0 ? table + 4 * 8 : 0;
        if (SignalSlot != 0 && Matches(0x328b130, "8B41203B41380F96C0C3") &&
            ReadDiskPointer(0x5d4a2d8 + 5 * 8, out nint receive) && receive == At(0x328b140) &&
            Matches(0x328b15f, "4C8B491041394108") && Matches(0x328b169, "488B4928"))
            SignalCheck = Code(0x328b130);
        // BehaviorPlayerBase / Pl2000 stat-block getter (vtable slot 322, verified v2.1.1).
        PlayerStatBlockGetter = Slot(0x559f580, "BehaviorPlayerBase", 322, 0xb31c30) != 0 &&
            Matches(0xb31c30, "488D81B0530100C3") ? Code(0xb31c30) : 0;
        Pl2000StatBlockGetter = Slot(0x6258080, "Pl2000", 322, 0xb31b80) != 0 &&
            Matches(0xb31b80, "56574883EC284889CE8B8950CE0100") ? Code(0xb31b80) : 0;

        (string, nint)[] required = [
            (nameof(StageUpdate), StageUpdate), (nameof(PlacementUpdate), PlacementUpdate), (nameof(TreeUpdate), TreeUpdate),
            (nameof(HitPairTest), HitPairTest),
            (nameof(QuestSystem), QuestSystem), (nameof(ManualManager), ManualManager), (nameof(Phase), Phase),
            (nameof(EntityTable), EntityTable), (nameof(PartyHandles), PartyHandles), (nameof(GameFlagsA), GameFlagsA),
            (nameof(GameFlagsB), GameFlagsB), (nameof(StageFade), StageFade), (nameof(GameOver), GameOver),
            (nameof(CreateObject), CreateObject), (nameof(LoadObject), LoadObject), (nameof(DestroyObject), DestroyObject),
            (nameof(ObjectManager), ObjectManager), (nameof(EnemyMemberName), EnemyMemberName), (nameof(TlsIndex), TlsIndex),
            (nameof(SetupStatus), SetupStatus), (nameof(CarrierVtable), CarrierVtable), (nameof(CarrierTargetCheck), CarrierTargetCheck),
            (nameof(RegisterTarget), RegisterTarget), (nameof(RemoveTarget), RemoveTarget), (nameof(GetBody), GetBody), (nameof(GetHud), GetHud),
            (nameof(SignalCheck), SignalCheck), (nameof(PlayerStatBlockGetter), PlayerStatBlockGetter),
            (nameof(Pl2000StatBlockGetter), Pl2000StatBlockGetter)];
        var failed = required.Where(entry => entry.Item2 == 0).Select(entry => entry.Item1).ToArray();
        if (failed.Length == 0) return true;
        log($"native binding rejected for GBFR 2.1.1 ({string.Join(", ", failed)})");
        return false;
    }

    private void ResolveOptional(Action<string> log)
    {
        // Camera, projection, and global quest camera offset hooks (cCameraApp::UpdateAndCommit + CommitViewProjection)
        CameraIndex = Rip(0x172327, "8B05", 6, 0x711a380);
        CameraTable = Rip(0x17232d, "488D0D", 7, 0x5575460);
        if (CameraTable != 0 && ReadDiskPointer(0x5575460, out nint camGame) && camGame == At(0x7d29500))
            CameraGame = camGame;
        CameraUpdate = Rip(0x172347, "E9", 5, 0x2251e0);
        CameraAppUpdate = Matches(0x69f710, "56534881EC88000000C5F82974247080") ? Code(0x69f710) : 0;
        CommitViewProj = Matches(0x75e410, "4156565755534881EC00010000C57829") ? Code(0x75e410) : 0;
        UpdateCameraAngles = Matches(0x75f700, "564881ECD0000000C57829BC24C00000") ? Code(0x75f700) : 0;
        if (Slot(0x5b22978, "ControllerEmHp@component@ui", 24, 0x263a1a0) != 0 &&
            Matches(0x97a860, "488B4160C4C279184008"))
            CameraProject = Rip(0x263a400, "E8", 5, 0x97a860);

        // Verified StatBlock +0x59c0 (beh+0x1ad70 skill CDR %), +0x59d8 (beh+0x1ad88 SBA gain %),
        // +0x14 (beh+0x153c4 Crit Rate %), and +0x5974 (beh+0x1ad24 Crit Damage bonus %).
        AbilityCooldownStatVerified = Matches(0x9f2f08, "C5FA1080C0590000F680405B00008074");
        SbaGainStatVerified = Matches(0xbd5945, "C5FA1080D8590000F680405B00008074");
        CritRateStatVerified = Matches(0x1f8a9b7, "FF90100A0000C5FA1078144C");
        CritDamageStatVerified = Matches(0x1f8aff7, "C5FA108E74590000F686405B00008074");

        // Verified EmBehaviorBase MSVC RTTI TypeDescriptor RVA for safe cross-class identification.
        if (Vtable(0x55d4320, "EmBehaviorBase") != 0 &&
            ReadDiskPointer(0x55d4320 - 8, out nint emCol) && emCol >= Base && (ulong)(emCol - Base) + 24 <= _imageSize &&
            ReadDiskValue((uint)(emCol - Base) + 12, out uint emTypeDescRva) && emTypeDescRva < _imageSize)
        {
            EmBehaviorBaseTypeDescRva = emTypeDescRva;
        }

        // Verified BehaviorPlayerBase ExAttack vt[21] (post-cap damage multiplier + 0x10001000 skip flags) + DamageApply call + HitParam+0x2d8 crit rate store + HitParam+0xf0 attack category flags.
        SbaHitFlagVerified = Matches(0x9dd96d, "8B8EF0000000F7C10000010075344883C028F7C100000400");
        AttackCategoryFlagsVerified = SbaHitFlagVerified &&
            Matches(0x1f8b540, "8B87F0000000C4417828D1A802") &&
            Matches(0x1f8b9b8, "8B87F0000000C4412259DDC57829C8A820") &&
            Matches(0x1f8bd9c, "F687F000000008C57829C80F84DB000000F6") &&
            Matches(0x1f8b7d8, "8B87F0000000C4410A59EDC53258F7C57829CFA900000200");
        // Verified BehaviorPlayerBase+0x1fc normalized ObjectId storage.
        HeroObjectIdVerified = Matches(0x9e78aa, "8986FC010000488B0A4885C90F8489000000488B01FF501883E0");
        if (Vtable(0x55a04a8, "BehaviorPlayerBase", 0xd00) != 0 &&
            ReadDiskPointer(0x55a04a8 + 21 * 8, out nint postCapFn) && postCapFn == Code(0x9df580) &&
            Matches(0x9df580, "5541574156415541545657534881EC3801000048") &&
            Matches(0x9df5de, "F782EC00000000100010740D") &&
            Matches(0x2000bd3, "4889F2FF90A8000000C5F82E050076A6") &&
            Matches(0x9dd48b, "E890DA5A01"))
        {
            ExPlAttackPostCapMult = postCapFn;
        }
        // GetCritDamageMultiplier (0x141f8af20): returns total Crit Damage bonus fraction pre-cap;
        // deferred into ExPlAttack::vt[21] during Survivors so Crit Damage bypasses Damage Cap cleanly without double-counting.
        if (ExPlAttackPostCapMult != 0 &&
            Matches(0x1f8af20, "5657534883EC70C5F8297424604889D74889CBC5") &&
            Rip(0x9dd48b, "E8", 5, 0x1f8af20) != 0)
        {
            GetCritDamageMult = Code(0x1f8af20);
        }

        // BehaviorSummonObjectBase+0x360 ExAttack::vt[21] (0x142082300): post-cap damage multiplier shared by all 17 player Summons.
        if (Vtable(0x5a87a48, "BehaviorSummonObjectBase", 0x360) != 0 &&
            ReadDiskPointer(0x5a87a48 + 21 * 8, out nint summonPostCapFn) && summonPostCapFn == Code(0x2082300) &&
            Matches(0x2082300, "5657534883EC70C5F8297C2460C5F829"))
        {
            SummonExAttackPostCapMult = summonPostCapFn;
        }

        // BehaviorPlayerBase+0xe80 ExPlDamage::vt[17] (0x1409d3140): incoming hit handler for all party members (powers counter/defensive Runes).
        if (Matches(0x9d3140, "554157415641545657534881ECB0010000488DAC"))
        {
            ExPlDamageApply = Code(0x9d3140);
        }
        // BehaviorPlayerBase+0xe80 ExPlDamage::vt[15] (0x1409d0150, shared by all 36 player classes): modifies *pDamage
        // right before DamageApply writes HitParam+0xd4 and calls ExHp::SubtractHp (powers Adamant Bulwark & defensive Masteries).
        if (Matches(0x9d0150, "4157415641554154565755534881ECC8000000C5") &&
            Matches(0x2000f84, "488B074989E84889F94889F24531C9FF5078"))
        {
            ExPlDamageModify = Code(0x9d0150);
        }

        // DamageApply (0x142000530): exposes victim Behavior* (via [victimExDamage+8] -> [holder]) so ranged/projectile
        // hits record the struck enemy's world position instead of a bullet trace point past it on the floor.
        if (Matches(0x2000530, "5541574156415541545657534881ECD800000048") &&
            Matches(0x200058b, "488B47084C8B30498B064C89") &&
            Matches(0x2000bd6, "FF90A8000000C5F82E05"))
        {
            DamageApply = Code(0x2000530);
            DamageVictimPositionVerified = true;
        }

        // BehaviorPlayerBase::RequestAction (0x1409dbc70): redirects X/Y branches to Just branches when AutoPerfectTiming is active.
        // Pl1100::vt[136] (0x142a9f870): promotes Siegfried's 4th Just hit (0x72) to All-Just 5th (0x96) and Y-branch to Final Execution (0xaa).
        if (Matches(0x9dbc70, "5541574156415541545657534881EC4804000048") &&
            Matches(0x9dbd04, "4584FF0F84A5000000C78610C8010000") &&
            Matches(0x9dbde4, "FF9040040000898584030000"))
        {
            RequestAction = Code(0x9dbc70);
            AutoPerfectTimingVerified = true;
        }
        if (Vtable(0x5bab1f0, "Pl1100") != 0 &&
            ReadDiskPointer(0x5bab630, out nint pl1100SelectFn) && pl1100SelectFn == Code(0x2a9f870) &&
            Matches(0x2a9f870, "565755534883EC284489CF4489C689D54889CB48"))
        {
            Pl1100SelectComboAction = pl1100SelectFn;
        }

        // Pl0400::ExCastSpell::vt[17] (0x1433e7140, subobject at +0x5420): scales Io spell charge duration when IoFastCharge is active.
        if (Vtable(0x5d7ecd8, "Pl0400", 0x5420) != 0 &&
            ReadDiskPointer(0x5d7ed60, out nint ioCastFn) && ioCastFn == Code(0x33e7140) &&
            Matches(0x33e7140, "55415741565657534881ECA8030000488DAC2480"))
        {
            IoScaleCastTime = ioCastFn;
            IoFastChargeVerified = true;
        }

        // Gatekeeper exposure runs on the native enemy HP path, including the dummy's separate hit recorder.
        if (Matches(0x1fbd2f0, "488B41104531C94829D04C0F43C8")) GatekeeperHpSubtract = Code(0x1fbd2f0);
        // Sir Barrold records trial damage at Em2700::ExHp[10] before optional HP subtraction.
        // The old short prologue also matches an unrelated float getter. Check ownership and the meter update.
        const uint dummyHpTable = 0x5e5f078, dummyRecord = 0x35aa4b0;
        if (Vtable(dummyHpTable, "Em2700", 0x150) != 0 &&
            ReadDiskPointer(dummyHpTable + 10 * 8, out nint recordFn) && recordFn == Code(dummyRecord) &&
            Matches(dummyRecord, "56574883EC38C5F8297424204889CE488B050AF27A048B88300B0000") &&
            Matches(dummyRecord + 0x2c, "8B88200B000039D10F46CA8988200B0000"))
            GatekeeperDummyDamage = recordFn;
        if (Matches(0x47d5080, "48895C2408488974241048897C241855")) LoadSoundBankCopy = Code(0x47d5080);
        if (Matches(0x47d5bc0, "4883EC384C8BC248C744242000000000")) UnloadSoundBank = Code(0x47d5bc0);

        // Verified against on-disk PE bytes so sibling mods hooking 0x1fbd2f0 never break DamageVerified.
        DamageVerified = Matches(0x2000ff6, "486396D4000000498B064C89F1FF5050") &&
            Matches(0xb4b17d, "488B8080000000") && Matches(0x1fbd2f0, "488B41104531C94829D0");
        if (!DamageVerified) log("native automatic damage signature did not match on-disk PE");

        // Verified 99,999,999 (0x5f5e0ff/0x5f5e100) clamp sites inside DamageApply (0x142000530).
        if (Matches(0x20009ee, "3D00E1F505720FC786D4000000FFE0F505B8FFE0F505") &&
            Matches(0x2000fa4, "81BED400000000E1F505720AC786D4000000FFE0F50583BEBC020000FF750AC786BC020000FFE0F505"))
        {
            DamageCapPatchA = Code(0x20009ee);
            DamageCapPatchB = Code(0x2000fa4);
            DamageUncapVerified = DamageCapPatchA != 0 && DamageCapPatchB != 0;
        }

        // Boss suction/vortex prevention (ExPlayerInhole::AddPull) & forced S+ quest rank (ReceptionQuestResultEnter).
        ExPlayerInholeAdd = Matches(0x27f8850, "5657534883EC204889D34889CF488D71") ? Code(0x27f8850) : 0;
        ReceptionQuestResultEnter = Matches(0x2024870, "5541574156415541545657534881ECF8") ? Code(0x2024870) : 0;

        // Verified NetworkSync null-owner crash sites (0x140a85670 SendHpSync crashed at +0xd when [rcx+8] == NULL
        // under heavy horde turnover; 6 sibling slots share the exact same unguarded dereference).
        NetSyncSendHp = Matches(0xa85670, "56574883EC484889CE488B4108488B00488B4028488B4018") ? Code(0xa85670) : 0;
        NetSyncSlot20 = Matches(0xa855b0, "56574883EC28488B4108488B00488B4028488B40184885C0") ? Code(0xa855b0) : 0;
        NetSyncSlot16 = Matches(0xa852d0, "564883EC20488B4108488B00488B4028488B40184885C074") ? Code(0xa852d0) : 0;
        NetSyncSlot18 = Matches(0xa85440, "56574883EC28488B4108488B00488B4028488B40184885C0") ? Code(0xa85440) : 0;
        NetSyncSlot23 = Matches(0xa85890, "56574883EC28488B4108488B00488B4028488B40184885C0") ? Code(0xa85890) : 0;
        NetSyncEmInit = Matches(0xa84a70, "5657534883EC604889CE488B4108488B088B4914894E1883") ? Code(0xa84a70) : 0;
        NetSyncPlInit = Matches(0xa99ed0, "56574883EC284889CE488B4108488B00488B4028488B4018") ? Code(0xa99ed0) : 0;

        // The normal hit popup dispatcher receives an aligned 0x30-byte value descriptor.
        DamagePopup = Matches(0x2095cc0, "5541574156415541545657534881ECC8") &&
            Rip(0x2001829, "E8", 5, 0x2095cc0) != 0 ? Code(0x2095cc0) : 0;
        DamagePopupScaleVerified = DamagePopup != 0 &&
            Matches(0x2095dce, "C5FA1077204531FFEB640FB64F2684C9") &&
            Matches(0x2095dfa, "C5FA104F20410F94C70FB64F27C5FA10") &&
            Matches(0x20967e1, "C5FA59C6C5F259CEC4C17A11857C010000C4");
        DamagePopupManager = Rip(0x2095d07, "488B35", 7, 0x7d293c0);
        // 0x142095cf7 compares the engine's popup-initialized byte against 1.
        DamagePopupEnabled = Matches(0x2095cf7, "803D36393D0501") ? At(0x7469634) : 0;
        UiManager = Rip(0x92cb99, "488B0D", 7, 0x7d29108);
        HudManager = Rip(0x8f2a3c, "488B05", 7, 0x7d293c0);
        FindUiContainer = Rip(0x92cbad, "E8", 5, 0xaa2d40);
        EmHpVtable = Vtable(0x5b22978, "ControllerEmHp@component@ui");
        EmHpBind = EmHpVtable != 0 && Matches(0x263b390, "56574883EC584889CE8B0A85C9") &&
            Rip(0x263b411, "E8", 5, 0x6ee150) == GetHud ? Code(0x263b390) : 0;
        log($"native damage popup {DamagePopup != 0 && DamagePopupEnabled != 0 && DamagePopupManager != 0}, native enemy HP bind {EmHpBind != 0 && FindUiContainer != 0 && UiManager != 0}");

        QuestTimerVerified = Slot(0x5d47568, "ControlQuestTimerAction@quest@stage", 1, 0x3286530) != 0 &&
            Rip(0x3286530, "488B05", 7, 0x7d596d0) == QuestSystem &&
            Matches(0x3286537, "488B8010020000") && Matches(0x3286543, "0FB6493080F10188483C") &&
            Matches(0x641138, "C6473C00C5FA104730C5FA5C4734");
        if (!QuestTimerVerified) log("native quest timer observation unavailable");

        // Enemy helpers (Em2300 dragon form wake-up, teleport, status ailments, ExEmAttackTarget AttackMode at beh+0x9b8)
        DragonFormToggle = Matches(0x2e66090, "5657534883EC60488B41284883780800") ? Code(0x2e66090) : 0;
        EmTeleport = Matches(0xb4f410, "564883EC204889CEE8D3720900C5F828") ? Code(0xb4f410) : 0;
        EmAddStatus = Matches(0xb4a100, "4157415641554154565755534881ECF8") ? Code(0xb4a100) : 0;
        // Native player status effects on BehaviorPlayerBase+0xae0 ExStatus.
        // Renders authentic Relink HUD status icons + countdown rings under each party member's healthbar.
        ExStatusAddGeneric = Matches(0xbf5210, "4881EC980000004D89C14189D08B8424C800") ? Code(0xbf5210) : 0;
        ExStatusAddStackable = Matches(0xbf45a0, "5541574156415541545657534881EC28010000488DAC2480") ? Code(0xbf45a0) : 0;
        ExStatusAddDmgCut = Matches(0xbf4200, "4881EC980000004989D18B8424C00000008B") ? Code(0xbf4200) : 0;
        ExStatusAddStoutHeart = Matches(0xbf4490, "4881EC880000004889D08B9424B0000000C5") ? Code(0xbf4490) : 0;
        ExStatusAddVeil = Matches(0xbf4c30, "4881EC880000004889D08B9424B000000044") ? Code(0xbf4c30) : 0;
        ExStatusAddBarrier = Matches(0xbf50e0, "4881EC980000004889D08B9424C0000000C5") ? Code(0xbf50e0) : 0;
        ExStatusAddMirrorImage = Matches(0xbf4500, "4881ECA80000004889D08B15") ? Code(0xbf4500) : 0;
        ExStatusSetRemainingTime = Matches(0xbf98d0, "5541574156415541545657534881EC980000") ? Code(0xbf98d0) : 0;
        ExStatusSlot0 = Matches(0xb0e1d0, "5541574156415541545657534881EC680100") ? Code(0xb0e1d0) : 0;
        PlayerStatusVerified = ExStatusAddGeneric != 0 && ExStatusAddStackable != 0 && ExStatusAddDmgCut != 0 &&
            ExStatusAddStoutHeart != 0 && ExStatusAddVeil != 0 && ExStatusAddBarrier != 0 &&
            ExStatusAddMirrorImage != 0 && ExStatusSetRemainingTime != 0 && ExStatusSlot0 != 0;
        if (!PlayerStatusVerified) log("native BehaviorPlayerBase+0xae0 ExStatus bindings unavailable; Mastery buffs stay stat-only");
        EmAttackModeVerified = Matches(0xb62eba, "C787B809000002000000") &&
            Matches(0xd5e65b, "8B88480100008B4638BA02000000") &&
            Matches(0x2250790, "899148010000C3");
        // Player HUD max HP denominator (ControllerPlParameter01.Update divides ExHp+0x10 by GetPlayerMaxHp 0x140bf0060)
        // and gauge tween setters (UpdateHpBarHeal 0x142667c70 / UpdateHpBarDamage 0x142667dc0).
        PlayerMaxHpFormula = Matches(0xbf0060, "564883EC704889CE488B0D") &&
            Matches(0xbf006f, "488B4628488B4018") ? Code(0xbf0060) : 0;
        HpBarUpdateHeal = Matches(0x2667c70, "564883EC30C5F829742420C5F828F14889CE488B89580200") &&
            Rip(0x2664666, "E8", 5, 0x2667c70) != 0 ? Code(0x2667c70) : 0;
        HpBarUpdateDamage = Matches(0x2667dc0, "564883EC40C5F829742430C5F828F14889CEB20341B001E8") &&
            Rip(0x2664688, "E8", 5, 0x2667dc0) != 0 ? Code(0x2667dc0) : 0;

        // SummonManager passive gauge & Conflux-style all-summons-used refresh (Relink 2.1.1).
        var summonGaugeMaxSlot = Slot(0x5d42858, "PlayerSummonGaugeMax@quest@stage", 1, 0x3278140);
        if (summonGaugeMaxSlot != 0 &&
            Matches(0x207c960, "564883EC50C5F8297C2440C5F829742430") &&
            Matches(0x65aa20, "5657534883EC3083FA03") &&
            Matches(0x65aa3f, "83BCB98002000000") &&
            Matches(0x328a2f0, "488B0D7923AA048B914404000083C2FEB00183FA04") &&
            Matches(0x66b33e, "C68401CC1C000001"))
        {
            SummonManager = Rip(0x327814a, "488B0D", 7, 0x7d2c670);
            SummonGaugeAddPoint = Rip(0x32781ff, "E9", 5, 0x207c960);
            SummonDataManager = Rip(0x65aa36, "488B0D", 7, 0x7d28c10);
            MtxLock = Rip(0x65ede3, "E8", 5, 0x47cb938);
            MtxUnlock = Rip(0x65ee53, "E8", 5, 0x47cb960);
            SummonSystemVerified = SummonManager != 0 && SummonGaugeAddPoint != 0 &&
                SummonDataManager != 0 && MtxLock != 0 && MtxUnlock != 0;
        }
        if (!SummonSystemVerified) log("native SummonManager bindings unavailable; passive summon gauge & refresh disabled");

        // Companion-transform freeze fixes for Furycane (Em7200 -> Em7201) and Human Id (Em2200 -> Em2300).
        Em7200Vtable = Vtable(0x624bbd0, "Em7200");
        Em2200Vtable = Vtable(0x6259730, "Em2200");
        Em2700Vtable = Vtable(0x5e5e7a8, "Em2700");
        BlackBoardCompId = Rip(0x2f77dfb, "8B15", 6, 0x7d2d320);
        GetComponent = Matches(0x94ea10, "4C8B41104D8B480841807919004C89C0")
            ? Rip(0x2f77e04, "E8", 5, 0x94ea10) : 0;
        BlackBoardSetBool = Matches(0xc7b270, "564883EC40448844242B8954242C0FB6") ? Code(0xc7b270) : 0;
        Em7200TransformFixVerified = Em7200Vtable != 0 && BlackBoardCompId != 0 && GetComponent != 0 &&
            BlackBoardSetBool != 0 &&
            Matches(0x2f7d4ca, "C5FA10B1C8240000") &&
            Matches(0x2f7273d, "C5FA108B900A0000C5F82EC80F82") &&
            Matches(0x2f72756, "C785E000000049A136DC");
        Em2200TransformFixVerified = Em2200Vtable != 0 &&
            Matches(0x2e56801, "80BED12D000000756F48") &&
            Matches(0x2e52cb5, "80BED12D0000000F85C4000000");

        // Bahamut Versa (Em7600) 50% HP phase-lock clamp fix:
        // Em7600::vt[278] GetMinHp (0x142c6eef0) clamps HP at 50%.
        Em7600Vtable = Vtable(0x5bea5c8, "Em7600");
        if (Em7600Vtable != 0 &&
            ReadDiskPointer(0x5bea5c8 + 278 * 8, out nint em7600MinHpFn) && em7600MinHpFn == Code(0x2c6eef0) &&
            Matches(0x2c6eef0, "56574883EC38C5F829742420BF0100000080B99823000000") &&
            Matches(0x2c6aac5, "83BE641F000000") &&
            Matches(0x2c660a0, "83BE9422000003"))
        {
            Em7600GetMinHp = em7600MinHpFn;
            Em7600HpClampFixVerified = true;
        }

        // Native BehaviorPlayerBase::CreateShot (0x140a09600, verified v2.1.1)
        BehaviorPlayerCreateShot = Matches(0xa09600, "554157415641545657534883EC70488D6C247048") ? Code(0xa09600) : 0;

        // Native VFX (Ete00c 0x4e00c "chainburst" + EST bank) & Wwise UI/Combat SFX
        Ete00cVtable = Vtable(0x5abfa10, "Ete00c");
        ChainBurstName = Matches(0x629af1e, "636861696E627572737400") ? At(0x629af1e) : 0;
        LoadResidentAsset = Matches(0x28fced0, "5541574156415541545657534881EC88") ? Code(0x28fced0) : 0;
        Ete00cPlayVfx = Matches(0x76b740, "5541574156415541545657534881ECE8") && Rip(0x737da2, "E8", 5, 0x76b740) != 0 ? Code(0x76b740) : 0;
        StdStringAssignCstr = Matches(0x19ddc0, "4157415641545657534883EC284989D6") ? Code(0x19ddc0) : 0;
        ResolveEstBank = Matches(0xa85950, "56574883EC3889D74889CE") ? Code(0xa85950) : 0;
        SpawnEstVfx = Matches(0x2114020, "4157415641554154565755534883EC48") ? Code(0x2114020) : 0;
        EstExists = Rip(0x66c917, "E8", 5, 0xc7b080);
        ReleaseRefPtr = Matches(0x7b6d50, "41574156415541545657534883EC20F0") ? Code(0x7b6d50) : 0;
        SpellEffectsVerified = Ete00cVtable != 0 && ChainBurstName != 0 && LoadResidentAsset != 0 &&
            ResolveEstBank != 0 && EstExists != 0 && SpawnEstVfx != 0 && ReleaseRefPtr != 0;

        // Quest-completion physical treasure chest (BaTreasureBox / ba5101_Gold "Contents_Ba5101", verified v2.1.1).
        BaTreasureBoxVtable = Vtable(0x6244878, "BaTreasureBox");
        TreasureChestName = Matches(0x6352ea1, "436F6E74656E74735F42613531303100") ? At(0x6352ea1) : 0;
        TreasureChestPlayOpen = Slot(0x6244878, "BaTreasureBox", 120, 0x32980d0);
        if (TreasureChestPlayOpen != 0 && !Matches(0x32980d0, "55415741565657534881EC58010000488DAC2480"))
            TreasureChestPlayOpen = 0;
        TreasureChestVerified = BaTreasureBoxVtable != 0 && TreasureChestName != 0 && TreasureChestPlayOpen != 0 &&
            LoadObject != 0 && LoadResidentAsset != 0 && CreateObject != 0 && DestroyObject != 0 &&
            Matches(0x2014e9c, "488D8D58020000BA01510F004531C0E820808E00488B8558") &&
            Matches(0x3297181, "8B46404883F8030F8757020000488D0D");

        // Physical 3D XP Crystal (BaLyriaCrystal 0xf5162, model ba5162, verified v2.1.1).
        BaLyriaCrystalVtable = Vtable(0x5e9af40, "BaLyriaCrystal");
        XpCrystalName = Matches(0x62e5fe8, "42614C797269614372797374616C00") ? At(0x62e5fe8) : 0;
        XpCrystalVerified = BaLyriaCrystalVtable != 0 && XpCrystalName != 0 &&
            LoadObject != 0 && LoadResidentAsset != 0 && CreateObject != 0 && DestroyObject != 0 &&
            Matches(0x21d876f, "C744242862510F00C744242C0A000000488D0562");

        // Physical 3D Sierokarte Traveling Merchant (Np0200 0x10a0200 -> NormalNpcWeapon, verified v2.1.1).
        NormalNpcWeaponVtable = Vtable(0x5aa81c0, "NormalNpcWeapon");
        SierokarteName = Matches(0x62c88cc, "4E6F726D616C4E7063576561706F6E00") ? At(0x62c88cc) : 0;
        SierokarteVerified = NormalNpcWeaponVtable != 0 && SierokarteName != 0 &&
            LoadObject != 0 && LoadResidentAsset != 0 && CreateObject != 0 && DestroyObject != 0 &&
            Matches(0x21c7c43, "C744242800020A01C744242C0A000000488D05720C100448");

        // Physical 3D Historiath Traveling Skill Master (Np0400 0x10a0400 -> Np0400, verified v2.1.1).
        Np0400Vtable = Vtable(0x5e23230, "Np0400");
        HistoriathName = Matches(0x63553f8, "4E703034303000") ? At(0x63553f8) : 0;
        HistoriathVerified = Np0400Vtable != 0 && HistoriathName != 0 &&
            LoadObject != 0 && LoadResidentAsset != 0 && CreateObject != 0 && DestroyObject != 0 &&
            Matches(0x21c7d1d, "C744242800040A01C744242C0B000000488D05C4D6180448");

        // Physical 3D Folca Rolan Traveling Artificer (Np0301 0x10a0301 -> Np0301 : BehaviorNormalNpcPlayer : NormalNpcWeapon, verified v2.1.1).
        Np0301Vtable = Vtable(0x5e2c4b0, "Np0301");
        RolanName = Matches(0x6352d32, "4E703033303100") ? At(0x6352d32) : 0;
        RolanVerified = Np0301Vtable != 0 && RolanName != 0 &&
            LoadObject != 0 && LoadResidentAsset != 0 && CreateObject != 0 && DestroyObject != 0 &&
            Matches(0x21c93bb, "C744242801030A01C744242C0B000000488D056099180448");

        // Physical 3D Conflux Roulette Wheel for the Wager Altar (BaRoulette 0xfb100, model bab100, verified v2.1.1).
        BaRouletteVtable = Vtable(0x5eae8a0, "BaRoulette");
        BaRouletteName = Matches(0x62eb9f0, "4261526F756C6574746500") ? At(0x62eb9f0) : 0;
        BaRouletteVerified = BaRouletteVtable != 0 && BaRouletteName != 0 &&
            LoadObject != 0 && LoadResidentAsset != 0 && CreateObject != 0 && DestroyObject != 0 &&
            Matches(0x21dad03, "C744242800B10F00C744242C0A000000488D05D60C110448");

        // Real game Rupies wallet (0x147d4e450: +0x30 int32 Rupies, +0x5d8 spinlock; AddRupies 0x140384250, verified v2.1.1).
        if (Matches(0x384250, "5541565657534881ECD0010000488DAC24800000") &&
            Matches(0xc02bce, "488B0D7BB81407440FB68734080000E8"))
        {
            MoneyWallet = Rip(0xc02bce, "488B0D", 7, 0x7d4e450);
            AddRupies = Rip(0xc02bdd, "E8", 5, 0x384250);
            RupieWalletVerified = MoneyWallet != 0 && AddRupies != 0;
        }

        // Real game MSP (Mastery Points) wallet inside the same MoneyWallet singleton (0x147d4e450: +0x98 int32 MSP,
        // +0x604 spinlock, cap 9,999,999 = 0x98967f; AddMsp 0x1403851c0, verified v2.1.1).
        if (Matches(0x3851c0, "554157415641545657534883EC70488D6C247048C745F8FE") &&
            Matches(0x385292, "B8010000004187870406000085C075EE458BB798000000418D043631C985C00F4FC881F97F969800B87F9698000F42C1") &&
            Matches(0x3f0b163, "488B0DE632E4038B95A800000041B0FFE848A047FC") &&
            Matches(0x3fe3056, "488B3DF3B3D603") &&
            Rip(0x3852d7, "E8", 5, 0x7ab730) != 0 &&
            Rip(0x3fe3056, "488B3D", 7, 0x7d4e450) != 0)
        {
            var mspWallet = Rip(0x3f0b163, "488B0D", 7, 0x7d4e450);
            if (MoneyWallet == 0) MoneyWallet = mspWallet;
            AddMsp = Rip(0x3f0b173, "E8", 5, 0x3851c0);
            MspWalletVerified = mspWallet != 0 && mspWallet == MoneyWallet && AddMsp != 0;
        }

        // Green Potion (Cure Potion 0x3916849c) grant via AddCurePotionAction::vt[9] (0x141b35640, verified v2.1.1).
        if (Matches(0x1b356b3, "488B0D56922106") &&
            Matches(0x1b3570b, "488B0DFE912106") &&
            Matches(0x357250, "5541574156415541545657534881ECF800000048") &&
            Matches(0x350fb0, "5541574156415541545657534881EC9803000048"))
        {
            ItemManager = Rip(0x1b3570b, "488B0D", 7, 0x7d4e910);
            ItemGetOverflow = Rip(0x1b356c3, "E8", 5, 0x357250);
            ItemAdd = Rip(0x1b35724, "E9", 5, 0x350fb0);
            PotionGrantVerified = ItemManager != 0 && ItemGetOverflow != 0 && ItemAdd != 0;
            if (Matches(0x3571c0, "56574883EC2889D64889CF4881C190050000488B") &&
                Matches(0x351c50, "56448B89900000004121D1488B41684C8B51784D"))
            {
                ItemGetCount = Code(0x3571c0);
                ItemGetMaxCount = Code(0x351c50);
                ItemExchangeVerified = PotionGrantVerified && ItemGetCount != 0 && ItemGetMaxCount != 0;
                // Verified signed negative-delta spend path inside ItemAdd (0x350fb0) on GBFR 2.1.1:
                // 0x351171: add [r14+4], esi; call 0x7ab730 (SaveData dirty); clamp [0, r15d]
                // 0x35119f: test esi, esi; mov r12, [rbp+0x2f0]; jle 0x3513fa (skip acquisition timestamp/toast)
                // 0x351472: mov dword ptr [rbx+0x94dd0], 0 (unlock ItemManager spinlock)
                ItemSpendVerified = ItemExchangeVerified &&
                    Matches(0x351171, "410176044C89E1E8B3A54500418B0C2431C085C90F4FC14139C7410F4CC7") &&
                    Matches(0x35119f, "85F64C8BA5F00200000F8E4C020000") &&
                    Matches(0x351472, "C783D04D090000000000");
            }
        }
        if (!SpellEffectsVerified) log("native Ete00c spell VFX bindings unavailable; falling back to HUD markers");

        PlaySeByName = Matches(0x76a7d0, "5657534881EC800000004C89C689D7") ? Code(0x76a7d0) : 0;
        if (PlaySeByName == 0) log("native PlaySeByName signature did not match; UI SFX muted");
        // Native QUEST START banner + SE dispatcher (0x142098e60) and FadeManager (0x147b78e40) active-fade check
        // from ControllerTelop::ShouldShow (0x1422e6f5c), so non-BossAppear quests play the banner after fade-in lifts.
        if (HudManager != 0 && QuestSystem != 0 && PlaySeByName != 0 &&
            Matches(0x2098e60, "5657534883EC30833D96DC3C05007468") &&
            Rip(0x2098ed8, "488B35", 7, 0x7d293c0) == HudManager &&
            Rip(0x2098eff, "488B0D", 7, 0x7d596d0) == QuestSystem &&
            Rip(0x2099047, "E8", 5, 0x949c80) != 0 &&
            Rip(0x209905b, "E9", 5, 0x76a7d0) == PlaySeByName)
        {
            PlayQuestStartTelop = Code(0x2098e60);
        }
        if (Matches(0x22e6f63, "4D8B88580700004D3B8860070000"))
            FadeManager = Rip(0x22e6f5c, "4C8B05", 7, 0x7b78e40);
        BgmPostEvent = Matches(0x237a000, "5541565657534881EC80000000488DAC24800000") ? Code(0x237a000) : 0;
        WwisePostEventByName = Matches(0x21a44e0, "4156565755534883EC204489C74989D6E85BEE62") ? Code(0x21a44e0) : 0;
        WwiseBgmObjGlobal = Matches(0x439537, "4889F141B80000000C4883C4285F5E") ? Rip(0x439530, "488B15", 7, 0x747d710) : 0;
        if (Matches(0x2c6b6be, "833D53F06304007F28488D0D2DF7620331D2E82BE970FF85") &&
            Matches(0x2c6bc48, "833DC9EA6304007E31F605C4EA6304017528488D"))
        {
            Em7600BgmRefCount = At(0x72aa718);
            Em7600BgmRefCountVerified = Em7600BgmRefCount != 0;
        }
        // Verified Wwise SE / 3D SoundEmitter pool counters (Alloc3DEmitter, SoundPlayCore).
        SeEmitterPool = Rip(0x21a27ee, "8B05", 6, 0x746f950);
        SeInstancePool = Rip(0x21a35e9, "488D0D", 7, 0x746fa20);
        SeHandlePool = Rip(0x21a3601, "488D0D", 7, 0x746fab8);

        // Quest Counter inside-town order/cancel hooks (Relink 2.1.1):
        // QuestCounterOrderQuest::vt[9] (0x1c21050) loads QuestCounterManager (0x7d4e8e0) and calls OrderQuest (0x7a48a0).
        // QuestCounterDeleteOrderQuest::vt[9] (0x1c21aa0) tail-calls DeleteOrderQuest (0x79b930, edx=0 silent cancel).
        if (Slot(0x594c018, "QuestCounterOrderQuest@action@fsm@ui", 9, 0x1c21050) != 0 &&
            Matches(0x1c21050, "5556574883EC70488D6C247048C745F8FEFFFFFF488B0D75") &&
            Matches(0x1c21064, "488B0D75D812068BB16C070000F7C600") &&
            Matches(0x7a48a0, "56574883EC4889D64889CF488B0556A05A07") &&
            Slot(0x594c358, "QuestCounterDeleteOrderQuest@action@fsm@ui", 9, 0x1c21aa0) != 0 &&
            Matches(0x79b930, "534883EC4089D3E8948EFFFF488B0D"))
        {
            QuestCounterManager = Rip(0x1c21064, "488B0D", 7, 0x7d4e8e0);
            OrderQuest = Rip(0x1c2107f, "E8", 5, 0x7a48a0);
            DeleteOrderQuest = Rip(0x1c21aa9, "E9", 5, 0x79b930);
            QuestCounterVerified = QuestCounterManager != 0 && OrderQuest != 0 && DeleteOrderQuest != 0;
        }

        // ExEmCoolTime::Update (0x297fc50): ticks enemy move/attack cooldowns by dt (xmm1).
        if (Matches(0x297fc50, "555657534881ECD8010000488DAC2480000000C5F829BD40") &&
            Matches(0x297fc85, "C5FA1081AC010000C5F82E05EBA00E020F82B0020000C5F0"))
        {
            ExEmCoolTimeUpdate = Code(0x297fc50);
            EmCoolTimeVerified = ExEmCoolTimeUpdate != 0;
        }

        // Native Conflux (EndlessBuffDebuff) UI is retired on 2.1.1: the EndlessMgr layout shifted heavily and the 2.0.6
        // RollBuffs/ConfirmBuff/EndlessModeManager bindings no longer match. Fields stay declared so NativeConfluxUi compiles.
        ConfluxVerified = false;
        log("native Conflux EndlessBuffDebuff UI retired on 2.1.1; using Relink-styled ImGui cards");
    }

    public bool IsEmBehaviorBaseVtable(nint vtable)
    {
        if (EmBehaviorBaseTypeDescRva == 0 || !IsVtable(vtable)) return false;
        if (_emVtableCache.TryGetValue(vtable, out var cached)) return cached;
        var result = CheckEmBehaviorBaseRtti(vtable);
        _emVtableCache[vtable] = result;
        return result;
    }

    private bool CheckEmBehaviorBaseRtti(nint vtable)
    {
        if (!ReadMemory(vtable - 8, out nint col) || col < Base || (ulong)(col - Base) + 24 > _imageSize)
            return false;
        if (!ReadMemory(col, out uint signature) || signature != 1 ||
            !ReadMemory(col + 4, out uint offset) || offset != 0 ||
            !ReadMemory(col + 16, out uint chdRva) || (ulong)chdRva + 16 > _imageSize ||
            !ReadMemory(col + 20, out uint selfRva) || selfRva >= _imageSize || At(selfRva) != col)
            return false;
        var chd = At(chdRva);
        if (!ReadMemory(chd + 8, out uint numBases) || numBases == 0 || numBases > 2048 ||
            !ReadMemory(chd + 12, out uint baseArrRva) || (ulong)baseArrRva + (ulong)numBases * 4 > _imageSize)
            return false;
        var baseArr = At(baseArrRva);
        for (uint i = 0; i < numBases; i++)
        {
            if (!ReadMemory(baseArr + (int)(i * 4), out uint descRva) || (ulong)descRva + 16 > _imageSize)
                return false;
            var desc = At(descRva);
            if (!ReadMemory(desc, out uint tdRva) || !ReadMemory(desc + 8, out int mdisp))
                return false;
            if (tdRva == EmBehaviorBaseTypeDescRva && mdisp == 0)
                return true;
        }
        return false;
    }

    public nint Vtable(uint rva, string name, uint offset = 0)
    {
        var vt = At(rva);
        if (!IsVtable(vt) || !ReadDiskPointer(rva - 8, out nint col) || col < Base || col - Base + 24 > _imageSize)
            return 0;
        var colRva = (uint)(col - Base);
        if (!ReadDiskValue(colRva, out uint signature) || signature != 1 ||
            !ReadDiskValue(colRva + 4, out uint thisOffset) || thisOffset != offset ||
            !ReadDiskValue(colRva + 20, out uint self) || At(self) != col ||
            !ReadDiskValue(colRva + 12, out uint type) || type >= _imageSize)
            return 0;
        var bytes = Encoding.ASCII.GetBytes($".?AV{name}@@\0");
        return Match(type + 16, bytes) ? vt : 0;
    }

    private nint Slot(uint table, string type, int index, uint expected)
    {
        var vt = Vtable(table, type);
        return vt != 0 && ReadDiskPointer(table + (uint)(index * 8), out nint fn) && fn == Code(expected) ? fn : 0;
    }

    private nint Code(uint rva) => IsCode(At(rva)) ? At(rva) : 0;

    private nint Rip(uint rva, string opcode, int length, uint target)
    {
        if (!Matches(rva, opcode) || !ReadDiskValue(rva + (uint)(opcode.Length / 2), out int displacement)) return 0;
        var result = At(rva) + length + displacement;
        return result == At(target) ? result : 0;
    }

    private bool Matches(uint rva, string hex) => Match(rva, Convert.FromHexString(hex));

    private bool Match(uint rva, ReadOnlySpan<byte> bytes)
    {
        if (rva >= _imageSize || bytes.Length > _imageSize - rva) return false;
        Span<byte> actual = stackalloc byte[bytes.Length];
        return ReadDiskBytes(rva, actual) && actual.SequenceEqual(bytes);
    }

    private bool TryRvaToFileOffset(uint rva, int length, out long fileOffset)
    {
        fileOffset = 0;
        if (length <= 0) return false;
        var end = (ulong)rva + (ulong)length;
        foreach (var s in _sections)
        {
            var secStart = (ulong)s.VirtualAddress;
            var secSpan = Math.Max((ulong)s.VirtualSize, s.RawSize);
            if (rva < secStart || end > secStart + secSpan) continue;
            var rel = (ulong)rva - secStart;
            if (rel + (ulong)length > s.RawSize) return false;
            fileOffset = (long)(s.RawPointer + rel);
            return true;
        }
        return false;
    }

    private bool ReadDiskBytes(uint rva, Span<byte> buffer)
    {
        if (_diskStream is not null && TryRvaToFileOffset(rva, buffer.Length, out var offset))
        {
            try
            {
                _diskStream.Position = offset;
                var total = 0;
                while (total < buffer.Length)
                {
                    var n = _diskStream.Read(buffer[total..]);
                    if (n <= 0) return false;
                    total += n;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
        fixed (byte* ptr = buffer)
            return ReadProcessMemory(-1, At(rva), ptr, buffer.Length, out var read) != 0 && read == buffer.Length;
    }

    private bool ReadDiskValue<T>(uint rva, out T value) where T : unmanaged
    {
        value = default;
        Span<byte> bytes = stackalloc byte[sizeof(T)];
        if (!ReadDiskBytes(rva, bytes)) return false;
        value = MemoryMarshal.Read<T>(bytes);
        return true;
    }

    private bool ReadDiskPointer(uint rva, out nint value)
    {
        value = 0;
        if (_diskStream is not null)
        {
            if (!ReadDiskValue(rva, out ulong diskVa)) return false;
            if (diskVa < _peImageBase || diskVa - _peImageBase >= _imageSize) return false;
            value = At((uint)(diskVa - _peImageBase));
            return true;
        }
        return ReadMemory(At(rva), out value);
    }

    public static bool ReadMemory<T>(nint address, out T value) where T : unmanaged
    {
        value = default;
        if ((nuint)address <= 0x10000) return false;
        // The game's own vtables and globals stay mapped for the whole process, so they need no kernel call.
        // Heap addresses always take the checked path below (about half a microsecond each).
        nuint imageOffset = (nuint)address - (nuint)s_imageDataStart;
        if (imageOffset < s_imageDataSize && (nuint)sizeof(T) <= s_imageDataSize - imageOffset)
        {
            value = Unsafe.ReadUnaligned<T>((void*)address);
            return true;
        }
        T raw = default;
        if (ReadProcessMemory(-1, address, &raw, sizeof(T), out var read) == 0 || read != sizeof(T)) return false;
        value = raw;
        return true;
    }

    /// <summary>Copies a block in one checked call. Neighbouring fields read together cost the same as one field.</summary>
    public static bool ReadBlock(nint address, void* destination, int length) =>
        (nuint)address > 0x10000 && ReadProcessMemory(-1, address, destination, length, out var read) != 0 && read == length;

    private static nint s_imageDataStart;
    private static nuint s_imageDataSize;

    /// <summary>
    /// Enables direct reads of the executable's .rdata and .data, only when every page of that range is committed and
    /// readable. Otherwise the range stays empty and every read keeps using the checked path.
    /// </summary>
    private void EnableDirectImageReads(Action<string> log)
    {
        uint start = uint.MaxValue, end = 0;
        foreach (var section in new[] { _rdata, _data })
        {
            if (section.End <= section.Start) return;
            start = Math.Min(start, section.Start);
            end = Math.Max(end, section.End);
        }
        for (nint at = At(start), stop = At(end); at < stop;)
        {
            MemoryBasicInformation info;
            if (VirtualQuery(at, &info, sizeof(MemoryBasicInformation)) == 0 || info.State != 0x1000 ||
                info.AllocationBase != Base || (info.Protect & 0x101) != 0 || (info.Protect & 0xee) == 0)
            {
                log("game data pages are not all readable; every native read stays checked");
                return;
            }
            at = info.BaseAddress + info.RegionSize;
        }
        s_imageDataStart = At(start);
        s_imageDataSize = end - start;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryBasicInformation
    {
        public nint BaseAddress, AllocationBase;
        public uint AllocationProtect, PartitionId;
        public nint RegionSize;
        public uint State, Protect, Type, Padding;
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint VirtualQuery(nint address, MemoryBasicInformation* info, nint length);

    public static bool ReadArray(nint address, nint[] values, int count)
    {
        fixed (nint* data = values)
            return ReadProcessMemory(-1, address, data, count * sizeof(nint), out var read) != 0 && read == count * sizeof(nint);
    }

    [LibraryImport("kernel32.dll")]
    private static partial int ReadProcessMemory(nint process, nint address, void* buffer, nint size, out nint read);

    [LibraryImport("kernel32.dll")]
    public static partial int VirtualProtect(nint address, nuint size, uint protect, out uint previous);

    [LibraryImport("kernel32.dll")]
    public static partial int FlushInstructionCache(nint process, nint baseAddress, nuint size);

    [LibraryImport("kernel32.dll")]
    public static partial int GetCurrentThreadId();

    [LibraryImport("ntdll.dll")]
    public static partial int NtQueryInformationThread(nint thread, int infoClass, void* info, int length, int* returned);
}
