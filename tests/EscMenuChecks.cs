using System.Reflection;
using System.Runtime.InteropServices;
using ChaosSurvivors;
using Reloaded.Hooks.Definitions;

/// <summary>
/// Comprehensive mock-native buffer and callback checks for the genuine v2.1.1 <c>MenuPauseTop</c>
/// entry (<see cref="NativeMainMenu"/>), coexistence with Playable Bosses, native badge helper,
/// open-request / confirm-held / release-gate / 3x cycle handshakes, fake overlay & F4 popup removal,
/// and the Summon bonus overflow cap raise.
/// </summary>
internal static unsafe class EscMenuChecks
{
    private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private const long ImageBaseVa = 0x140000000;
    private const long MenuVtableVa = 0x14604b0b0;
    private const long PauseMgrGlobalVa = 0x147d4e8e0;

    // Verified v2.1.1 mode-1 IDs (bit 1 of 0x14604b300): id=8 moved to mode 13, shifting old 8..11 -> 9..12.
    private static readonly int[] V211Vanilla = [0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12];
    private static readonly int[] EarlyStory = [0, 2, 3, 4, 5, 6, 7];

    private sealed class FakeHook<T>(T fn) : IHook<T> where T : Delegate
    {
        public T OriginalFunction { get; } = fn;
        public T Wrapper { get; set; } = fn;
        public IReverseWrapper<T> ReverseWrapper => throw new NotSupportedException();
        public bool IsHookEnabled => true;
        public bool IsHookActivated => true;
        public nint OriginalFunctionAddress => 0;
        public nint OriginalFunctionWrapperAddress => 0;
        public IHook<T> Activate() => this;
        public void Disable() { }
        public void Enable() { }
        public IReverseWrapper<T> CreateReverseWrapper() => throw new NotSupportedException();
    }

    private sealed class MockHarness : IDisposable
    {
        private readonly List<nint> _allocs = [];
        public readonly nint Menu, Controller, Ids, Objects, Global, ModeState, Output, Label;
        public readonly nint WidgetRoot, PrimaryBadge, SubBadgeVec, SubBadgeElem;
        public readonly NativeMainMenu Mod;
        public readonly List<string> Logs = [];
        public int Sizing, DispatchCount, AlternateCount, MetadataCount, LookupCallCount;
        public int BadgeCalls, LastBadgeState;
        public nint LastBadgeWidget;
        public bool Eligible = true;
        public string IneligibleDetail = "inTown=False,overlay=True,inputBlock=True";
        public bool ShowBadge;
        public int[] ExpectedIds = V211Vanilla;

        public MockHarness()
        {
            Menu = Alloc(0x500);
            Controller = Alloc(0x300);
            Ids = Alloc(64);
            Objects = Alloc(12 * 0x48);
            Global = Alloc(16);
            ModeState = Alloc(0x1200);
            Output = Alloc(32);
            WidgetRoot = Alloc(0x80);
            PrimaryBadge = Alloc(0x90);
            SubBadgeVec = Alloc(0x20);
            SubBadgeElem = Alloc(0x90);

            *(nint*)Global = ModeState;
            *(nint*)(Controller + 0x1b0) = Menu;
            *(nint*)(WidgetRoot + 0x48) = PrimaryBadge;
            *(nint*)(WidgetRoot + 0x58) = SubBadgeVec;
            *(nint*)(WidgetRoot + 0x60) = SubBadgeVec + 0x20;
            *(nint*)(SubBadgeVec + 0x10) = SubBadgeElem;

            nint fakeBase = Global - (nint)(PauseMgrGlobalVa - ImageBaseVa);
            *(nint*)Menu = fakeBase + (nint)(MenuVtableVa - ImageBaseVa);

            Mod = new NativeMainMenu(fakeBase, 0, 0, 0, 0, 0, 0, null, probeVerified: false, log: Logs.Add);
            var labelBytes = System.Text.Encoding.UTF8.GetBytes(NativeMainMenu.Label);
            Label = Marshal.AllocHGlobal(labelBytes.Length + 1);
            Marshal.Copy(labelBytes, 0, Label, labelBytes.Length);
            Marshal.WriteByte(Label, labelBytes.Length, 0);

            SetField("_label", Label);
            SetField("_labelByteLength", labelBytes.Length);
            SetField("_enabled", true);
            SetField("_canInsert", (Func<bool>)(() => Eligible));
            SetField("_shouldShowBadge", (Func<bool>)(() => ShowBadge));
            SetField("_describeIneligible", (Func<string>)(() => IneligibleDetail));
            SetField("_badgeSetter", (Action<nint, int>)((w, s) =>
            {
                BadgeCalls++;
                LastBadgeWidget = w;
                LastBadgeState = s;
            }));

            SetHook("_build", nameof(OrigBuild));
            SetHook("_size", nameof(OrigSize));
            SetHook("_dispatch", nameof(OrigDispatch));
            SetHook("_alternate", nameof(OrigAlternate));
            SetHook("_metadata", nameof(OrigMetadata));
            SetHook("_lookup", nameof(OrigLookup));
            SetHook("_visual", nameof(OrigVisual));
        }

        private nint Alloc(int n)
        {
            var p = (nint)NativeMemory.AllocZeroed((nuint)n);
            _allocs.Add(p);
            return p;
        }

        private void SetField(string name, object? value) =>
            typeof(NativeMainMenu).GetField(name, Flags)!.SetValue(Mod, value);

        private void SetHook(string fieldName, string methodName)
        {
            var field = typeof(NativeMainMenu).GetField(fieldName, Flags)!;
            var dt = field.FieldType.GetGenericArguments()[0];
            var del = Delegate.CreateDelegate(dt, this, typeof(MockHarness).GetMethod(methodName, Flags | BindingFlags.Public)!);
            var hook = Activator.CreateInstance(typeof(FakeHook<>).MakeGenericType(dt), del)!;
            field.SetValue(Mod, hook);
        }

        public void SetHookDelegate(string fieldName, Delegate del)
        {
            var field = typeof(NativeMainMenu).GetField(fieldName, Flags)!;
            var dt = field.FieldType.GetGenericArguments()[0];
            var hook = Activator.CreateInstance(typeof(FakeHook<>).MakeGenericType(dt), del)!;
            field.SetValue(Mod, hook);
        }

        public void Call(string name, params object[] args) =>
            typeof(NativeMainMenu).GetMethod(name, Flags)!.Invoke(Mod, args);

        public void OrigBuild(nint c) => Call("Size", Menu, ExpectedIds.Length, (byte)1);
        public void OrigSize(nint m, int count, byte refresh) { Sizing = count; *(int*)(m + 0x9c) = count; }
        public void OrigDispatch(nint m, int index) => DispatchCount++;
        public void OrigAlternate(nint m, int index) => AlternateCount++;
        public void OrigMetadata(nint m, nint output, int index) { MetadataCount++; *(uint*)output = 0x18e28231u; }
        public nint OrigLookup(nint mgr, nint output, uint key, uint subkey)
        {
            LookupCallCount++;
            *(nint*)output = 0;
            *(nint*)(output + 8) = 0;
            return 123;
        }
        public void OrigVisual(nint m, nint row, int index)
        {
            Call("Lookup", (nint)0, Output, NativeMainMenu.CarrierText, 0u);
        }

        public void Reset(
            int[]? ids = null,
            int cap = 13,
            int phys = 12,
            int mode = 1,
            int submode = 0,
            int reserved = 0,
            bool eligible = true,
            bool showBadge = false)
        {
            ExpectedIds = ids ?? V211Vanilla;
            for (int i = 0; i < ExpectedIds.Length; i++)
                *(int*)(Ids + 4 * i) = ExpectedIds[i];
            *(int*)(Ids + 4 * ExpectedIds.Length) = unchecked((int)0xabcdef01);
            if (ExpectedIds.Length + 1 < 16)
                *(int*)(Ids + 4 * (ExpectedIds.Length + 1)) = unchecked((int)0x12345678);

            *(nint*)(Menu + 0x348) = Ids;
            *(nint*)(Menu + 0x350) = Ids + 4 * ExpectedIds.Length;
            *(nint*)(Menu + 0x358) = Ids + 4 * cap;
            *(nint*)(Menu + 0x58) = Objects;
            *(nint*)(Menu + 0x60) = Objects + 0x48 * phys;
            *(nint*)(Menu + 0x68) = Objects + 0x48 * phys;
            *(int*)(Menu + 0xa4) = reserved;
            *(int*)(ModeState + 0xacc) = mode;
            *(byte*)(ModeState + 0x1109) = (byte)submode;

            for (int i = 0; i < 12; i++)
            {
                *(nint*)(Objects + i * 0x48 + 0x10) = WidgetRoot;
                *(nint*)(Objects + i * 0x48 + 0x30) = Controller;
            }

            Eligible = eligible;
            ShowBadge = showBadge;
            Sizing = 0;
            DispatchCount = 0;
            AlternateCount = 0;
            MetadataCount = 0;
            LookupCallCount = 0;
            BadgeCalls = 0;
            LastBadgeState = -1;
            LastBadgeWidget = 0;
            *(nint*)Output = 0;
            *(nint*)(Output + 8) = 0;
            Mod.TryConsumeOpenRequest();
        }

        public bool WasAppendedAt(int row) =>
            *(nint*)(Menu + 0x350) == Ids + 4 * (row + 1) &&
            *(int*)(Ids + 4 * row) == NativeMainMenu.Carrier &&
            Sizing == row + 1;

        public bool NotAppended(int expectedCount) =>
            *(nint*)(Menu + 0x350) == Ids + 4 * expectedCount &&
            *(int*)(Ids + 4 * expectedCount) == unchecked((int)0xabcdef01) &&
            Sizing == expectedCount;

        public void Dispose()
        {
            Marshal.FreeHGlobal(Label);
            foreach (var p in _allocs)
                NativeMemory.Free((void*)p);
        }
    }

    private sealed class MockTownBridge : IGameBridge
    {
        public GameFrame Frame { get; set; }
        public bool CanPause => true;
        public bool CanDamage => false;
        public bool CanUseNativeConfluxUi => false;
        public bool PendingNativeOpen { get; set; }
        public long Rupies { get; set; } = 123_456;
        public long Msp { get; set; } = 7_890;
        public int Vouchers { get; set; } = 42;
        public int SoundsPlayed;

        public bool TryConsumeNativeMenuOpen()
        {
            if (!PendingNativeOpen) return false;
            PendingNativeOpen = false;
            return true;
        }

        public long GetNativeRupies() => Rupies;
        public long GetNativeMsp() => Msp;
        public bool TryGetNativeItemStock(uint itemId, out int owned, out int maxCount)
        {
            owned = Vouchers;
            maxCount = 99999;
            return true;
        }

        public SpawnStatus Spawn(int requestId, int modelId, System.Numerics.Vector3 position, int level, float healthScale, out ActorKey actor) { actor = default; return SpawnStatus.Rejected; }
        public void CancelSpawn(int requestId) { }
        public bool TryRead(ActorKey actor, out ActorSample sample) { sample = default; return false; }
        public void Retire(ActorKey actor) { }
        public bool SetUpgradePause(bool paused) => true;
        public bool Damage(ActorKey actor, int amount, out int dealt, out bool nativeNumber) { dealt = 0; nativeNumber = false; return false; }
        public void AddGatekeeperExposure(ActorKey actor) { }
        public void ApplyStatus(ActorKey actor, int statusId, float seconds) { }
        public SpellVisualTicket SpawnSpellEffect(MarkerKind spell, System.Numerics.Vector3 position, float radius, float attackRate, int level, bool playSound = true) => new();
        public void ApplyPartyPassives(PartyPassiveStats stats, double dtSeconds) { }
        public void PlayUiSound(string soundName) => SoundsPlayed++;
        public bool TryOpenNativeConfluxOffer(int offerId, UpgradeCard[] cards, int rerolls) => false;
        public bool TryPollNativeConfluxCommand(out HudCommand command) { command = default; return false; }
        public void CloseNativeConfluxOffer() { }
        public bool TryClear() => false;
        public bool TryProject(System.Numerics.Vector3 position, out System.Numerics.Vector2 normalized) { normalized = default; return false; }
        public void SyncQuestClock(double? remainingSeconds) { }
    }

    public static void Run()
    {
        CheckSummonBonusCap();
        CheckOnDiskVerificationAndLiveDetourChaining();
        CheckNativePauseEndgameAndCallbacks();
        CheckDynamicEarlyStoryRows();
        CheckCoexistenceAndRejections();
        CheckPlayableBossesHookChainingBothOrders();
        CheckDiagnosticLoggingStateChanges();
        CheckNativeBadgeHelper();
        CheckOpenRequestAndInputGuards();
        CheckThreeCycleOpenCloseWithLiveWallet();
        CheckFakeOverlayAndTownPopupRemoved();
        Console.WriteLine("PASS EscMenuChecks");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"EscMenuChecks failed: {message}");
    }

    private static void CheckSummonBonusCap()
    {
        Require(MathF.Abs(CritOverflow.MaxSummonBonusPercent - 4000f) < 0.001f,
            $"Expected MaxSummonBonusPercent=4000f, got {CritOverflow.MaxSummonBonusPercent}");
        float mult = CritOverflow.ComputeSummonPostCapMultiplier(1f, 3340f);
        Require(MathF.Abs(mult - 34.4f) < 0.01f,
            $"Expected +3340% summon bonus -> 34.4x multiplier, got {mult}");
    }

    private static void CheckNativePauseEndgameAndCallbacks()
    {
        using var h = new MockHarness();
        h.Reset(V211Vanilla);
        h.Call("Build", h.Controller);
        Require(h.WasAppendedAt(11), "v2.1.1 mode-1 11-item menu appends Carrier at row 11");
        for (int i = 0; i < V211Vanilla.Length; i++)
            Require(*(int*)(h.Ids + 4 * i) == V211Vanilla[i], $"vanilla row {i} preserved");
        Require(*(int*)(h.Ids + 48) == 0x12345678, "adjacent heap canary intact");

        // Label override only for our row & CarrierText key.
        h.Call("Visual", h.Menu, h.Objects, 11);
        Require(Marshal.PtrToStringUTF8(*(nint*)h.Output) == NativeMainMenu.Label && *(nint*)(h.Output + 8) == 17,
            "custom label UTF-8 string view overridden");
        h.Call("Visual", h.Menu, h.Objects, 0);
        Require(*(nint*)h.Output == 0, "vanilla row visual lookup untouched");
        h.Call("Lookup", (nint)0, h.Output, 0x12345678u, 0u);
        Require(*(nint*)h.Output == 0, "non-carrier text key untouched");

        // Metadata suppressed only for our row.
        h.Call("Metadata", h.Menu, h.Output, 11);
        Require(*(uint*)h.Output == NativeMainMenu.EmptyHash && h.MetadataCount == 0, "carrier metadata suppressed");
        h.Call("Metadata", h.Menu, h.Output, 0);
        Require(h.MetadataCount == 1, "vanilla metadata preserved");

        // Dispatch & Alternate intercept only our row.
        h.Call("Dispatch", h.Menu, 11);
        Require(h.DispatchCount == 0 && h.Mod.HasPendingOpenRequest && h.Mod.TryConsumeOpenRequest(),
            "custom confirmation queues open request and suppresses vanilla action");
        Require(!h.Mod.HasPendingOpenRequest && !h.Mod.TryConsumeOpenRequest(),
            "open request is consumed exactly once");

        h.Call("Alternate", h.Menu, 11);
        Require(h.AlternateCount == 0, "alternate action suppressed for custom row");
        h.Call("Dispatch", h.Menu, 0);
        h.Call("Dispatch", h.Menu, 10);
        h.Call("Alternate", h.Menu, 0);
        Require(h.DispatchCount == 2 && h.AlternateCount == 1, "Party/System vanilla actions preserved");

        // Disabled after insertion still consumes carrier instead of triggering Party.
        h.Eligible = false;
        h.Call("Dispatch", h.Menu, 11);
        Require(h.DispatchCount == 2 && !h.Mod.HasPendingOpenRequest,
            "ineligible after insertion still suppresses vanilla carrier action without opening");

        // Rebuild inserts cleanly once; Dispose disarms hooks and clears ownership/request state.
        h.Reset(V211Vanilla);
        h.Call("Build", h.Controller);
        Require(h.WasAppendedAt(11), "rebuild inserts cleanly once");
        h.Mod.RequestOpen();
        h.Mod.Dispose();
        Require(!h.Mod.IsHookEnabled && !h.Mod.HasPendingOpenRequest, "Dispose disarms hooks and clears open request");
        h.Call("Dispatch", h.Menu, 11);
        Require(h.DispatchCount == 1, "disposed hooks pass through without intercepting");
    }

    private static void CheckDynamicEarlyStoryRows()
    {
        using var h = new MockHarness();
        foreach (int[] sample in new int[][]
        {
            EarlyStory,                     // 7 rows (early story)
            [0, 2, 3, 12],                  // 4 rows (minimal)
            [0, 2, 3, 4, 5, 6, 7, 9, 10, 12], // 10 rows
            [0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 20] // 11 rows with conditional id=20
        })
        {
            h.Reset(sample, cap: 13, phys: 12);
            h.Call("Build", h.Controller);
            Require(h.WasAppendedAt(sample.Length), $"dynamic append at row {sample.Length}");
            h.Call("Visual", h.Menu, h.Objects, sample.Length);
            Require(Marshal.PtrToStringUTF8(*(nint*)h.Output) == NativeMainMenu.Label,
                $"dynamic row {sample.Length} receives label");
            h.Call("Dispatch", h.Menu, sample.Length);
            Require(h.DispatchCount == 0 && h.Mod.TryConsumeOpenRequest(),
                $"dynamic row {sample.Length} dispatches open request");
        }
    }

    private static void CheckCoexistenceAndRejections()
    {
        using var h = new MockHarness();

        // Coexistence Case 1: Playable Bosses already inserted Carrier=1 at slot 11 (12/12 full).
        int[] pbgFull = [.. V211Vanilla, NativeMainMenu.Carrier];
        h.Reset(pbgFull, cap: 13, phys: 12);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(12), "reject when Playable Bosses filled 12/12 physical slots");
        h.Call("Dispatch", h.Menu, 11);
        h.Call("Alternate", h.Menu, 11);
        h.Call("Metadata", h.Menu, h.Output, 11);
        h.Call("Visual", h.Menu, h.Objects, 11);
        Require(h.DispatchCount == 1 && h.AlternateCount == 1 && h.MetadataCount == 1 && *(nint*)h.Output == 0,
            "must NOT hijack Playable Bosses row 11");

        // Coexistence Case 2: Carrier=1 already present even with spare slot.
        int[] withCarrier = [0, 2, 3, 4, 5, 6, 7, 9, 10, 11, NativeMainMenu.Carrier];
        h.Reset(withCarrier, cap: 13, phys: 12);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "reject when Carrier=1 already present");
        h.Call("Dispatch", h.Menu, 10);
        Require(h.DispatchCount == 1, "must NOT hijack existing Carrier=1 row");

        // Stale v2.0.6 mode-1 ID list (contains id=8, which is mode 13 in v2.1.1) rejected.
        int[] staleV206 = [0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
        h.Reset(staleV206, cap: 13, phys: 12);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "stale v2.0.6 id=8 list rejected on v2.1.1");

        // Capacity / physical / mode / submode / reserved / node / button / eligibility / scope / unarmed / refresh=0.
        h.Reset(V211Vanilla, cap: 11);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "full logical vector rejected");

        h.Reset(V211Vanilla, phys: 11);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "no spare physical slot rejected");

        h.Reset([0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 25], cap: 13, phys: 12);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(12), "12-item menu with conditional id=25 rejected cleanly");

        h.Reset(V211Vanilla, mode: 4);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "mode 4 rejected");

        h.Reset(V211Vanilla, submode: 1);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "submode 1 rejected");

        h.Reset(V211Vanilla, reserved: 1);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "reserved row rejected");

        h.Reset(V211Vanilla);
        *(nint*)(h.Objects + 11 * 0x48 + 0x10) = 0;
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "missing node pointer rejected");

        h.Reset(V211Vanilla);
        *(nint*)(h.Objects + 11 * 0x48 + 0x30) = 0;
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "missing button pointer rejected");

        h.Reset(V211Vanilla, eligible: false);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "ineligible (!InTown / overlay not ready) rejected");

        h.Reset(V211Vanilla);
        h.Call("Size", h.Menu, 11, (byte)1);
        Require(h.NotAppended(11), "Size outside Build scope unchanged");

        h.Reset(V211Vanilla);
        h.Call("Size", h.Menu, 11, (byte)0);
        Require(h.NotAppended(11), "refresh=0 unchanged");

        h.Reset([]);
        h.Call("Build", h.Controller);
        Require(h.Sizing == 0, "empty pre-populate vector unchanged");

        h.Reset(V211Vanilla);
        typeof(NativeMainMenu).GetField("_enabled", Flags)!.SetValue(h.Mod, false);
        h.Call("Build", h.Controller);
        Require(h.NotAppended(11), "unarmed hooks pass through");
    }

    private static void CheckNativeBadgeHelper()
    {
        using var h = new MockHarness();
        h.Reset(V211Vanilla, showBadge: false);
        h.Call("Build", h.Controller);
        h.Call("Visual", h.Menu, h.Objects + 11 * 0x48, 11);
        Require(h.BadgeCalls == 0, "badge helper not called when no claimables/update");

        h.ShowBadge = true;
        h.Call("Visual", h.Menu, h.Objects + 11 * 0x48, 11);
        Require(h.BadgeCalls == 2 && h.LastBadgeState == NativeMainMenu.BadgeShowState && h.LastBadgeWidget == h.SubBadgeElem,
            $"badge helper expected 2 calls with state 0x10, got calls={h.BadgeCalls} state=0x{h.LastBadgeState:x}");

        h.BadgeCalls = 0;
        h.Call("Visual", h.Menu, h.Objects, 0);
        Require(h.BadgeCalls == 0, "badge helper must not touch vanilla rows");
    }

    private static void CheckOpenRequestAndInputGuards()
    {
        var guard = new OpeningConfirmGuard();
        int all = OpeningConfirmGuard.Enter | OpeningConfirmGuard.Space | OpeningConfirmGuard.MouseLeft | OpeningConfirmGuard.PadA;
        guard.Arm(all);
        Require(guard.IsActive && guard.IsSuppressed(OpeningConfirmGuard.Enter) && guard.IsSuppressed(OpeningConfirmGuard.Space) &&
                guard.IsSuppressed(OpeningConfirmGuard.MouseLeft) && guard.IsSuppressed(OpeningConfirmGuard.PadA),
            "all opening confirm inputs suppressed on frame 1");

        // Releasing Enter only lifts Enter; Space/MouseLeft/PadA stay suppressed.
        int remaining = guard.Update(OpeningConfirmGuard.Space | OpeningConfirmGuard.MouseLeft | OpeningConfirmGuard.PadA);
        Require(!guard.IsSuppressed(OpeningConfirmGuard.Enter) && remaining == (OpeningConfirmGuard.Space | OpeningConfirmGuard.MouseLeft | OpeningConfirmGuard.PadA),
            "partial release lifts only released key");

        // Pressing a fresh key while draining does not re-arm suppression for it.
        guard.Clear();
        guard.Arm(OpeningConfirmGuard.PadA);
        guard.Update(OpeningConfirmGuard.PadA | OpeningConfirmGuard.Enter);
        Require(guard.IsSuppressed(OpeningConfirmGuard.PadA) && !guard.IsSuppressed(OpeningConfirmGuard.Enter),
            "fresh Enter is not trapped by PadA opening guard");
        guard.Update(0);
        Require(!guard.IsActive, "guard clears completely once released");

        // Right-click inside Survivors menu acts like Esc ONLY when opened from native ESC Main Menu, never via F4.
        var size = new System.Numerics.Vector2(1920f, 1080f);
        var inside = new System.Numerics.Vector2(960f, 540f);
        Require(OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: true, rightClickPressed: true, inside, size),
            "right-click inside menu opened from native ESC Main Menu must close");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: false, rightClickPressed: true, inside, size),
            "right-click must NOT close menu when opened via F4");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: true, rightClickPressed: false, inside, size),
            "no right-click press must not close");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: true, rightClickPressed: true, new(-1f, 540f), size),
            "right-click outside left viewport edge must not close");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: true, rightClickPressed: true, new(1921f, 540f), size),
            "right-click outside right viewport edge must not close");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: true, rightClickPressed: true, new(960f, -1f), size),
            "right-click outside top viewport edge must not close");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: true, rightClickPressed: true, new(960f, 1081f), size),
            "right-click outside bottom viewport edge must not close");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, true, openedFromNativeMenu: true, rightClickPressed: true, inside, default),
            "zero display size must not close");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(false, true, openedFromNativeMenu: true, rightClickPressed: true, inside, size),
            "non-town context must not close via town right-click");
        Require(!OpeningConfirmGuard.ShouldRightClickCloseTownHub(true, false, openedFromNativeMenu: true, rightClickPressed: true, inside, size),
            "non-hub modal (e.g. difficulty selector) must not close via town right-click");
    }

    private static void CheckThreeCycleOpenCloseWithLiveWallet()
    {
        string tempDir = Path.Combine(Path.GetFullPath(AppContext.BaseDirectory), $"chaos-esc-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var settings = new SurvivorSettings(1800, 300, 12, 42, false, true, EnforceUnlocks: true);
            var director = new RunDirector(tempDir, settings, _ => { });
            var bridge = new MockTownBridge
            {
                // Native ESC Main Menu open in town: CanOpenMeta is false (StageBlocked), EscMainMenuOpen is true.
                Frame = new GameFrame(
                    InQuest: false, Ready: false, CombatAllowed: false, PermanentDefeat: false,
                    PlayerPosition: default, PlayerAttack: 0, PartyCount: 1, CanOpenMeta: false,
                    NativeRupies: 123_456, HasNativeRupies: true, LocationName: "Folca",
                    NativeMsp: 7_890, HasNativeMsp: true, EscMainMenuOpen: true),
            };

            for (int cycle = 1; cycle <= 3; cycle++)
            {
                bridge.PendingNativeOpen = true;
                var open = director.Tick(bridge, 0.016, command: null, upgradeUiAvailable: true);
                Require(open.Visible && open.Cards.Length > 0 && open.MetaOpenedFromNativeMenu,
                    $"cycle {cycle}: Hub opened from native ESC request with MetaOpenedFromNativeMenu=true");
                Require(open.HasNativeRupies && open.NativeRupies == 123_456, $"cycle {cycle}: live Rupies populated");
                Require(open.HasNativeMsp && open.NativeMsp == 7_890, $"cycle {cycle}: live MSP populated");
                Require(open.HasNativeVouchers && open.NativeVouchers == 42, $"cycle {cycle}: live Vouchers populated");
                Require(open.Unlocks is not null && open.Unlocks.TotalCount == UnlockCatalog.All.Length,
                    $"cycle {cycle}: Unlocks populated");

                // Stays open across subsequent frames while native pause menu remains open underneath.
                var held = director.Tick(bridge, 0.016, command: null, upgradeUiAvailable: true);
                Require(held.Visible && held.MetaOpenedFromNativeMenu,
                    $"cycle {cycle}: Hub stays open with MetaOpenedFromNativeMenu=true while native ESC menu is underneath");

                // Closes cleanly via Esc / B / F4 / right-click (CloseMeta) and clears native-open origin.
                var closed = director.Tick(bridge, 0.016, new HudCommand(open.OfferId, HudAction.CloseMeta, 0), upgradeUiAvailable: true);
                Require(!closed.Visible && closed.Cards.Length == 0 && !closed.MetaOpenedFromNativeMenu,
                    $"cycle {cycle}: Hub closed cleanly and cleared MetaOpenedFromNativeMenu");
            }

            // Opening via F4 (HudAction.OpenMeta) in town must keep MetaOpenedFromNativeMenu=false (right-click close disabled).
            bridge.Frame = bridge.Frame with { CanOpenMeta = true, EscMainMenuOpen = false };
            var f4Open = director.Tick(bridge, 0.016, new HudCommand(0, HudAction.OpenMeta, 0), upgradeUiAvailable: true);
            Require(f4Open.Visible && f4Open.Cards.Length > 0 && !f4Open.MetaOpenedFromNativeMenu,
                "F4 OpenMeta must set MetaOpenedFromNativeMenu=false");
            var f4Closed = director.Tick(bridge, 0.016, new HudCommand(f4Open.OfferId, HudAction.CloseMeta, 0), upgradeUiAvailable: true);
            Require(!f4Closed.Visible && !f4Closed.MetaOpenedFromNativeMenu, "F4 CloseMeta closes cleanly");

            // Even if F4 is pressed while EscMainMenuOpen is true, OpenMeta (not nativeOpen) must keep MetaOpenedFromNativeMenu=false.
            bridge.Frame = bridge.Frame with { CanOpenMeta = false, EscMainMenuOpen = true };
            var f4OverEsc = director.Tick(bridge, 0.016, new HudCommand(0, HudAction.OpenMeta, 0), upgradeUiAvailable: true);
            Require(f4OverEsc.Visible && !f4OverEsc.MetaOpenedFromNativeMenu,
                "F4 OpenMeta over ESC menu must still keep MetaOpenedFromNativeMenu=false");
            director.Tick(bridge, 0.016, new HudCommand(f4OverEsc.OfferId, HudAction.CloseMeta, 0), upgradeUiAvailable: true);

            // Leaving town discards a stale native open request (combat HUD may be visible, Hub must stay closed even back in town).
            bridge.PendingNativeOpen = true;
            bridge.Frame = bridge.Frame with { InQuest = true, EscMainMenuOpen = false };
            var inQuest = director.Tick(bridge, 0.016, null, upgradeUiAvailable: true);
            Require(!bridge.PendingNativeOpen && inQuest.Cards.Length == 0, "stale native open request discarded in quest");
            bridge.Frame = bridge.Frame with { InQuest = false, EscMainMenuOpen = true };
            var backInTown = director.Tick(bridge, 0.016, null, upgradeUiAvailable: true);
            Require(!backInTown.Visible, "discarded quest request must not reopen Hub back in town");
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void CheckFakeOverlayAndTownPopupRemoved()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        Require(!File.Exists(Path.Combine(root, "Ui", "SurvivorOverlay.EscMenu.cs")),
            "Ui/SurvivorOverlay.EscMenu.cs must be deleted");

        string overlay = File.ReadAllText(Path.Combine(root, "Ui", "SurvivorOverlay.cs"));
        string draw = File.ReadAllText(Path.Combine(root, "Ui", "SurvivorOverlay.Draw.cs"));
        string contracts = File.ReadAllText(Path.Combine(root, "Contracts.cs"));
        string inputBlock = File.ReadAllText(Path.Combine(root, "Native", "InputBlock.cs"));

        foreach (string banned in new[]
        {
            "RenderEscMenuButton", "DrawEscMenuButton", "_escMenuFocused", "_escMenuHovered",
            "_escConfirmWaitingRelease", "RenderTownHint", "_townHintAge", "DrawTownHint", "TownHintSeconds",
            "EscMenuRowLayout", "EscMainMenuState"
        })
        {
            Require(!overlay.Contains(banned, StringComparison.Ordinal), $"SurvivorOverlay.cs must not reference {banned}");
            Require(!draw.Contains(banned, StringComparison.Ordinal), $"SurvivorOverlay.Draw.cs must not reference {banned}");
            Require(!contracts.Contains(banned, StringComparison.Ordinal), $"Contracts.cs must not reference {banned}");
        }

        // Verify InputBlock's release gate still snapshots XInput pad buttons/triggers on close.
        Require(inputBlock.Contains("s_gatePad = pad;", StringComparison.Ordinal) &&
                overlay.Contains("InputBlock.PumpReleaseGate(PhysicalKeyDown, PhysicalPadInputs);", StringComparison.Ordinal),
            "InputBlock release gate must cover both keyboard keys and XInput pad inputs");

        // Regression guard: town branch of NativeBridge.PumpStage must NOT clear _inTownForMenu or consume _mainMenu requests before inTownSafe.
        string bridge = File.ReadAllText(Path.Combine(root, "Native", "NativeBridge.cs"));
        int townStart = bridge.IndexOf("if (!inTrainingStage)", StringComparison.Ordinal);
        int townSafeIdx = bridge.IndexOf("bool inTownSafe =", townStart, StringComparison.Ordinal);
        Require(townStart >= 0 && townSafeIdx > townStart, "Expected town branch in NativeBridge.cs");
        string beforeTownSafe = bridge[townStart..townSafeIdx];
        Require(!beforeTownSafe.Contains("_mainMenu.TryConsumeOpenRequest()", StringComparison.Ordinal) &&
                !beforeTownSafe.Contains("_inTownForMenu = false", StringComparison.Ordinal),
            "NativeBridge.cs must not wipe _inTownForMenu or pending open requests before inTownSafe");

        // Regression guard: NativeMainMenu.Size must publish _insertedRow before _insertedMenu.
        string mainMenu = File.ReadAllText(Path.Combine(root, "Native", "NativeMainMenu.cs"));
        int rowWrite = mainMenu.IndexOf("Volatile.Write(ref _insertedRow, n);", StringComparison.Ordinal);
        int menuWrite = mainMenu.IndexOf("Volatile.Write(ref _insertedMenu, menu);", StringComparison.Ordinal);
        Require(rowWrite >= 0 && menuWrite > rowWrite,
            "NativeMainMenu.Size must publish _insertedRow before _insertedMenu");

        // Regression guard: NativeMainMenu.InstallHooks must verify signatures on disk and accept chained live detours.
        Require(mainMenu.Contains("VerifyOnDiskHookTargets(", StringComparison.Ordinal) &&
                mainMenu.Contains("VerifyLiveHookTargets(", StringComparison.Ordinal) &&
                !mainMenu.Contains("BytesMatch(", StringComparison.Ordinal),
            "NativeMainMenu.cs must verify hook signatures on disk instead of raw live BytesMatch()");

        // Regression guard: Right-click close in Town Hub must be gated to native ESC menu origin and share the Esc CloseMeta branch.
        string inputCs = File.ReadAllText(Path.Combine(root, "Ui", "SurvivorOverlay.Input.cs"));
        Require(inputCs.Contains("allowRightClickClose && Down(0x02)", StringComparison.Ordinal) &&
                inputCs.Contains("OpeningConfirmGuard.ShouldRightClickCloseTownHub(", StringComparison.Ordinal) &&
                inputCs.Contains("((pressed & Controls.Close) != 0 || rightClickClose)", StringComparison.Ordinal),
            "SurvivorOverlay.Input.cs must gate right-click close on MetaOpenedFromNativeMenu and share the Esc CloseMeta path");
    }

    [DllImport("kernel32.dll")]
    private static extern nint VirtualAlloc(nint address, nuint size, uint allocationType, uint protect);

    [DllImport("kernel32.dll")]
    private static extern int VirtualFree(nint address, nuint size, uint freeType);

    private static void WriteSyntheticPe(string path, Action<Dictionary<uint, byte[]>>? mutate = null)
    {
        const ulong peImageBase = (ulong)NativeMainMenu.ImageBaseVa;
        var chunks = new Dictionary<uint, byte[]>
        {
            [(uint)(NativeMainMenu.LookupVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.LookupSig),
            [(uint)(NativeMainMenu.SizeVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.SizeSig),
            [(uint)(NativeMainMenu.BuildVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.BuildSig),
            [(uint)(NativeMainMenu.BuildSizeCallVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.BuildSizeCallSig),
            [(uint)(NativeMainMenu.BadgeSetterVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.BadgeSetterSig),
            [(uint)(NativeMainMenu.VisualVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.VisualSig),
            [(uint)(NativeMainMenu.MetadataVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.MetadataSig),
            [(uint)(NativeMainMenu.DispatchVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.DispatchSig),
            [(uint)(NativeMainMenu.AlternateVa - NativeMainMenu.ImageBaseVa)] = Convert.FromHexString(NativeMainMenu.AlternateSig),
        };
        var vtBytes = new byte[0x100];
        BitConverter.TryWriteBytes(vtBytes.AsSpan(0xb0, 8), peImageBase + (ulong)(NativeMainMenu.VisualVa - NativeMainMenu.ImageBaseVa));
        BitConverter.TryWriteBytes(vtBytes.AsSpan(0xb8, 8), peImageBase + (ulong)(NativeMainMenu.MetadataVa - NativeMainMenu.ImageBaseVa));
        BitConverter.TryWriteBytes(vtBytes.AsSpan(0xe8, 8), peImageBase + (ulong)(NativeMainMenu.DispatchVa - NativeMainMenu.ImageBaseVa));
        BitConverter.TryWriteBytes(vtBytes.AsSpan(0xf0, 8), peImageBase + (ulong)(NativeMainMenu.AlternateVa - NativeMainMenu.ImageBaseVa));
        chunks[(uint)(NativeMainMenu.MenuVtableVa - NativeMainMenu.ImageBaseVa)] = vtBytes;
        mutate?.Invoke(chunks);

        var ordered = chunks.OrderBy(kv => kv.Key).ToList();
        var merged = new List<(uint StartRva, byte[] Data)>();
        foreach (var (rva, bytes) in ordered)
        {
            if (merged.Count > 0)
            {
                var (prevStart, prevData) = merged[^1];
                ulong prevEnd = (ulong)prevStart + (ulong)prevData.Length;
                if (rva < prevEnd + 0x1000)
                {
                    uint newLen = (uint)Math.Max(prevEnd, (ulong)rva + (ulong)bytes.Length) - prevStart;
                    var combined = new byte[newLen];
                    Buffer.BlockCopy(prevData, 0, combined, 0, prevData.Length);
                    Buffer.BlockCopy(bytes, 0, combined, (int)(rva - prevStart), bytes.Length);
                    merged[^1] = (prevStart, combined);
                    continue;
                }
            }
            var copy = new byte[bytes.Length];
            Buffer.BlockCopy(bytes, 0, copy, 0, bytes.Length);
            merged.Add((rva, copy));
        }

        const int peOffset = 0x80;
        const ushort optSize = 0xF0;
        int sectionTableOffset = peOffset + 24 + optSize;
        int rawCursor = 0x400;
        var rawParts = new List<(uint Rva, uint RawPtr, byte[] Data)>();
        foreach (var (rva, bytes) in merged)
        {
            int paddedLen = (bytes.Length + 0x1ff) & ~0x1ff;
            var padded = new byte[paddedLen];
            Buffer.BlockCopy(bytes, 0, padded, 0, bytes.Length);
            rawParts.Add((rva, (uint)rawCursor, padded));
            rawCursor += paddedLen;
        }

        var pe = new byte[rawCursor];
        pe[0] = (byte)'M';
        pe[1] = (byte)'Z';
        BitConverter.TryWriteBytes(pe.AsSpan(0x3c, 4), peOffset);
        pe[peOffset + 0] = (byte)'P';
        pe[peOffset + 1] = (byte)'E';
        BitConverter.TryWriteBytes(pe.AsSpan(peOffset + 6, 2), (ushort)rawParts.Count);
        BitConverter.TryWriteBytes(pe.AsSpan(peOffset + 20, 2), optSize);
        BitConverter.TryWriteBytes(pe.AsSpan(peOffset + 24, 2), (ushort)0x20B); // PE32+
        BitConverter.TryWriteBytes(pe.AsSpan(peOffset + 24 + 24, 8), peImageBase);

        for (int i = 0; i < rawParts.Count; i++)
        {
            var (rva, rawPtr, data) = rawParts[i];
            int secOff = sectionTableOffset + i * 40;
            BitConverter.TryWriteBytes(pe.AsSpan(secOff + 8, 4), (uint)data.Length);
            BitConverter.TryWriteBytes(pe.AsSpan(secOff + 12, 4), rva);
            BitConverter.TryWriteBytes(pe.AsSpan(secOff + 16, 4), (uint)data.Length);
            BitConverter.TryWriteBytes(pe.AsSpan(secOff + 20, 4), rawPtr);
            Buffer.BlockCopy(data, 0, pe, (int)rawPtr, data.Length);
        }
        File.WriteAllBytes(path, pe);
    }

    private static void CheckOnDiskVerificationAndLiveDetourChaining()
    {
        // 1. If the real GBFR 2.1.1 executable is present in the game root, verify SHA-256 + on-disk hook & probe sigs.
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        var gameExe = Path.GetFullPath(Path.Combine(repoRoot, "..", "..", "..", "granblue_fantasy_relink.exe"));
        if (File.Exists(gameExe))
        {
            Require(NativeMainMenu.VerifyExeSha256(gameExe), "real granblue_fantasy_relink.exe SHA-256 must match v2.1.1");
            Require(NativeMainMenu.VerifyOnDiskHookTargets(gameExe, out bool realBadgeOk, out string? realReason) && realBadgeOk && realReason is null,
                $"real exe on-disk hook verification failed: {realReason}");
            Require(NativeMainMenu.VerifyOnDiskExecutable(gameExe), "real exe on-disk ControllerPauseTop probe must verify");
        }

        // 2. Synthetic PE on-disk verification: valid, SHA-256 rejection, tampered prologue, tampered vtable, optional badge fallback.
        string tempDir = Path.Combine(Path.GetFullPath(AppContext.BaseDirectory), $"chaos-pe-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string goodPe = Path.Combine(tempDir, "good.exe");
            WriteSyntheticPe(goodPe);
            Require(NativeMainMenu.VerifyOnDiskHookTargets(goodPe, out bool badgeOk, out string? reason) && badgeOk && reason is null,
                $"synthetic PE should pass on-disk verification: {reason}");
            Require(!NativeMainMenu.VerifyExeSha256(goodPe), "synthetic PE must not pass SHA-256 check");

            string badSizePe = Path.Combine(tempDir, "bad-size.exe");
            WriteSyntheticPe(badSizePe, map => map[(uint)(NativeMainMenu.SizeVa - NativeMainMenu.ImageBaseVa)][0] ^= 0xFF);
            Require(!NativeMainMenu.VerifyOnDiskHookTargets(badSizePe, out _, out string? sizeReason) &&
                    sizeReason is not null && sizeReason.Contains("Size", StringComparison.Ordinal),
                $"tampered Size prologue must fail with Size reason, got: {sizeReason}");

            string badVtPe = Path.Combine(tempDir, "bad-vt.exe");
            WriteSyntheticPe(badVtPe, map => map[(uint)(NativeMainMenu.MenuVtableVa - NativeMainMenu.ImageBaseVa)][0xe8] ^= 0xFF);
            Require(!NativeMainMenu.VerifyOnDiskHookTargets(badVtPe, out _, out string? vtReason) &&
                    vtReason is not null && vtReason.Contains("vtable", StringComparison.OrdinalIgnoreCase),
                $"tampered vtable must fail with vtable reason, got: {vtReason}");

            string noBadgePe = Path.Combine(tempDir, "no-badge.exe");
            WriteSyntheticPe(noBadgePe, map => map[(uint)(NativeMainMenu.BadgeSetterVa - NativeMainMenu.ImageBaseVa)][0] ^= 0xFF);
            Require(NativeMainMenu.VerifyOnDiskHookTargets(noBadgePe, out bool badgeDisabled, out string? nbReason) && !badgeDisabled && nbReason is null,
                $"optional BadgeSetter mismatch should still allow hooks with badge=false, got: {nbReason}");
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }

        // 3. Live prologue inspection: clean, E9 near JMP, FF 25 RIP-relative JMP, FF 24 25 abs32 JMP (Reloaded.Hooks x64), Push+Ret, and invalid cases.
        const uint MemCommit = 0x1000;
        const uint MemReserve = 0x2000;
        const uint MemRelease = 0x8000;
        const uint PageNoAccess = 0x01;
        const uint PageReadWrite = 0x04;
        nint low2GbSlot = 0;
        for (int hint = 0x20000000; hint <= 0x6F000000; hint += 0x01000000)
        {
            low2GbSlot = VirtualAlloc((nint)hint, 0x1000, MemCommit | MemReserve, PageReadWrite);
            if (low2GbSlot != 0) break;
        }
        Require(low2GbSlot != 0 && (long)low2GbSlot <= int.MaxValue, "VirtualAlloc low-2GB page for FF 24 25 abs32 detour test");

        nint liveBuf = (nint)NativeMemory.AllocZeroed(256);
        try
        {
            nint detourTarget = liveBuf + 128;
            *(byte*)detourTarget = 0xC3;
            nint indirectPtrSlot = liveBuf + 96;
            *(nint*)indirectPtrSlot = detourTarget;
            *(nint*)low2GbSlot = detourTarget;

            var expected = Convert.FromHexString(NativeMainMenu.BuildSig);
            expected.CopyTo(new Span<byte>((void*)liveBuf, expected.Length));
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.Clean,
                "clean prologue recognized as Clean");

            // E9 rel32 near JMP -> detourTarget
            *(byte*)liveBuf = 0xE9;
            *(int*)(liveBuf + 1) = (int)(detourTarget - (liveBuf + 5));
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.DetouredNearJmp,
                "E9 rel32 detour accepted for chaining");

            // FF 24 25 <abs32> 90 <rest of BuildSig> (exact 7-byte Reloaded.Hooks x64 jmp qword ptr [qword abs32] observed live)
            expected.CopyTo(new Span<byte>((void*)liveBuf, expected.Length));
            *(byte*)(liveBuf + 0) = 0xFF;
            *(byte*)(liveBuf + 1) = 0x24;
            *(byte*)(liveBuf + 2) = 0x25;
            *(int*)(liveBuf + 3) = (int)low2GbSlot;
            *(byte*)(liveBuf + 7) = 0x90;
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.DetouredAbsIndirectJmp,
                "FF 24 25 <abs32> Reloaded.Hooks detour accepted for chaining");

            // FF 24 25 <abs32> pointing to null target -> rejected
            *(nint*)low2GbSlot = 0;
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.Invalid,
                "FF 24 25 with null target must be rejected");
            *(nint*)low2GbSlot = detourTarget;

            // FF 25 00 00 00 00 <8-byte addr> (14-byte Reloaded.Hooks absolute jump)
            *(byte*)liveBuf = 0xFF;
            *(byte*)(liveBuf + 1) = 0x25;
            *(int*)(liveBuf + 2) = 0;
            *(nint*)(liveBuf + 6) = detourTarget;
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.DetouredIndirectJmp,
                "FF 25 00 00 00 00 <addr> detour accepted for chaining");

            // FF 25 <nonzero disp32> -> indirectPtrSlot -> detourTarget
            *(int*)(liveBuf + 2) = (int)(indirectPtrSlot - (liveBuf + 6));
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.DetouredIndirectJmp,
                "FF 25 <disp32> detour accepted for chaining");

            // FF 25 pointing to null target -> rejected
            *(int*)(liveBuf + 2) = 0;
            *(nint*)(liveBuf + 6) = 0;
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.Invalid,
                "FF 25 with null target must be rejected");

            // Push+Ret (68 lo32 C7 44 24 04 hi32 C3) -> detourTarget
            ulong targetBits = (ulong)(nuint)detourTarget;
            *(byte*)(liveBuf + 0) = 0x68;
            *(uint*)(liveBuf + 1) = (uint)(targetBits & 0xFFFFFFFF);
            *(byte*)(liveBuf + 5) = 0xC7;
            *(byte*)(liveBuf + 6) = 0x44;
            *(byte*)(liveBuf + 7) = 0x24;
            *(byte*)(liveBuf + 8) = 0x04;
            *(uint*)(liveBuf + 9) = (uint)(targetBits >> 32);
            *(byte*)(liveBuf + 13) = 0xC3;
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.DetouredPushRet,
                "Push+Ret detour accepted for chaining");

            // Push+Ret with null target -> rejected
            *(uint*)(liveBuf + 1) = 0;
            *(uint*)(liveBuf + 9) = 0;
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.Invalid,
                "Push+Ret with null target must be rejected");

            // Unexpected bytes -> rejected
            new Span<byte>((void*)liveBuf, expected.Length).Fill(0xCC);
            Require(NativeMainMenu.InspectLiveCodeTarget(liveBuf, expected, out _) == NativeMainMenu.LiveCodeState.Invalid,
                "unexpected 0xCC bytes must be rejected");
        }
        finally
        {
            NativeMemory.Free((void*)liveBuf);
        }

        // 4. Full VerifyLiveHookTargets against a sparse reserved+committed fake module image with live FF 24 25 / E9 / FF 25 detours.
        nint fakeImage = VirtualAlloc(0, 0x6100000, MemReserve, PageNoAccess);
        Require(fakeImage != 0, "VirtualAlloc reserve for sparse live hook test image");
        try
        {
            void CommitPage(long va)
            {
                nuint page = ((nuint)(fakeImage + (nint)(va - NativeMainMenu.ImageBaseVa))) & ~(nuint)0xFFF;
                nint ok = VirtualAlloc((nint)page, 0x2000, MemCommit, PageReadWrite);
                Require(ok != 0, $"VirtualAlloc commit failed for 0x{va:x}");
            }

            foreach (var spec in NativeMainMenu.HookTargets) CommitPage(spec.Va);
            CommitPage(NativeMainMenu.BuildSizeCallVa);
            CommitPage(NativeMainMenu.BadgeSetterVa);
            CommitPage(NativeMainMenu.MenuVtableVa);
            nint stubPage = VirtualAlloc(fakeImage + 0x1000, 0x1000, MemCommit, PageReadWrite);
            Require(stubPage != 0, "VirtualAlloc commit stub page");
            *(byte*)stubPage = 0xC3;
            *(nint*)low2GbSlot = stubPage;

            void WriteAt(long va, string hex)
            {
                var bytes = Convert.FromHexString(hex);
                bytes.CopyTo(new Span<byte>((void*)(fakeImage + (nint)(va - NativeMainMenu.ImageBaseVa)), bytes.Length));
            }

            foreach (var spec in NativeMainMenu.HookTargets) WriteAt(spec.Va, spec.ExpectedHex);
            WriteAt(NativeMainMenu.BuildSizeCallVa, NativeMainMenu.BuildSizeCallSig);
            WriteAt(NativeMainMenu.BadgeSetterVa, NativeMainMenu.BadgeSetterSig);
            nint vt = fakeImage + (nint)(NativeMainMenu.MenuVtableVa - NativeMainMenu.ImageBaseVa);
            *(nint*)(vt + 0xb0) = fakeImage + (nint)(NativeMainMenu.VisualVa - NativeMainMenu.ImageBaseVa);
            *(nint*)(vt + 0xb8) = fakeImage + (nint)(NativeMainMenu.MetadataVa - NativeMainMenu.ImageBaseVa);
            *(nint*)(vt + 0xe8) = fakeImage + (nint)(NativeMainMenu.DispatchVa - NativeMainMenu.ImageBaseVa);
            *(nint*)(vt + 0xf0) = fakeImage + (nint)(NativeMainMenu.AlternateVa - NativeMainMenu.ImageBaseVa);

            var menu = new NativeMainMenu(fakeImage, 0x1000, 0x4a66000, 0, 0, 0, 0, null, probeVerified: false, log: null);

            // Clean live prologues -> 0 detours.
            Require(menu.VerifyLiveHookTargets(out int cleanDetours, out string? cleanErr) && cleanDetours == 0 && cleanErr is null,
                $"clean live targets should pass with 0 detours, got detours={cleanDetours} err={cleanErr}");

            // Patch all 7 hook prologues with FF 24 25 (Reloaded.Hooks low-2GB abs32), E9 near JMP, and FF 25 indirect JMP.
            for (int i = 0; i < NativeMainMenu.HookTargets.Length; i++)
            {
                nint p = fakeImage + (nint)(NativeMainMenu.HookTargets[i].Va - NativeMainMenu.ImageBaseVa);
                if (i % 3 == 0)
                {
                    *(byte*)p = 0xFF;
                    *(byte*)(p + 1) = 0x24;
                    *(byte*)(p + 2) = 0x25;
                    *(int*)(p + 3) = (int)low2GbSlot;
                    *(byte*)(p + 7) = 0x90;
                }
                else if (i % 3 == 1)
                {
                    *(byte*)p = 0xE9;
                    *(int*)(p + 1) = (int)(stubPage - (p + 5));
                }
                else
                {
                    *(byte*)p = 0xFF;
                    *(byte*)(p + 1) = 0x25;
                    *(int*)(p + 2) = 0;
                    *(nint*)(p + 6) = stubPage;
                }
            }
            Require(menu.VerifyLiveHookTargets(out int chainedDetours, out string? chainErr) && chainedDetours == 7 && chainErr is null,
                $"all-detoured live targets should pass with 7/7 detours, got detours={chainedDetours} err={chainErr}");

            // Corrupt one prologue -> must fail cleanly naming the function.
            nint dispatchAddr = fakeImage + (nint)(NativeMainMenu.DispatchVa - NativeMainMenu.ImageBaseVa);
            new Span<byte>((void*)dispatchAddr, 16).Fill(0xCC);
            Require(!menu.VerifyLiveHookTargets(out _, out string? badDispatchErr) &&
                    badDispatchErr is not null && badDispatchErr.Contains("Dispatch", StringComparison.Ordinal),
                $"corrupted Dispatch prologue must fail naming Dispatch, got: {badDispatchErr}");

            // Restore Dispatch detour, then tamper live vtable -> must fail with vtable reason.
            *(byte*)dispatchAddr = 0xE9;
            *(int*)(dispatchAddr + 1) = (int)(stubPage - (dispatchAddr + 5));
            *(nint*)(vt + 0xe8) = stubPage;
            Require(!menu.VerifyLiveHookTargets(out _, out string? badVtErr) &&
                    badVtErr is not null && badVtErr.Contains("vtable", StringComparison.OrdinalIgnoreCase),
                $"tampered live vtable must fail naming vtable, got: {badVtErr}");
        }
        finally
        {
            VirtualFree(fakeImage, 0, MemRelease);
            VirtualFree(low2GbSlot, 0, MemRelease);
        }
    }

    private sealed class SimulatedPbgHooks : IDisposable
    {
        private readonly int[] _vanilla;
        private readonly nint _label;
        private nint _tBuildMenu;
        private bool _tCustomVisual;
        public bool Eligible = true;
        public int OpenRequests;
        public Action<nint>? NextBuild;
        public Action<nint, int, byte>? NextSize;
        public Action<nint, nint, int>? NextVisual;
        public Func<nint, nint, uint, uint, nint>? NextLookup;
        public Action<nint, nint, int>? NextMetadata;
        public Action<nint, int>? NextDispatch;
        public Action<nint, int>? NextAlternate;

        public SimulatedPbgHooks(int[] vanilla)
        {
            _vanilla = vanilla;
            _label = Marshal.StringToHGlobalAnsi("Playable Bosses");
        }

        private bool Prefix(nint b)
        {
            for (int i = 0; i < _vanilla.Length; i++)
                if (*(int*)(b + 4 * i) != _vanilla[i]) return false;
            return true;
        }

        private bool Custom(nint menu, int index)
        {
            if (index != 11) return false;
            nint b = *(nint*)(menu + 0x348);
            int n = (int)((*(nint*)(menu + 0x350) - b) / 4);
            return n == 12 && Prefix(b) && *(int*)(b + 4 * 11) == NativeMainMenu.Carrier;
        }

        public void Build(nint controller)
        {
            nint prev = _tBuildMenu;
            _tBuildMenu = *(nint*)(controller + 0x1b0);
            try { NextBuild!(controller); }
            finally { _tBuildMenu = prev; }
        }

        public void Size(nint menu, int count, byte refresh)
        {
            if (menu != 0 && menu == _tBuildMenu && count == 11 && refresh == 1 && Eligible)
            {
                nint b = *(nint*)(menu + 0x348);
                int n = (int)((*(nint*)(menu + 0x350) - b) / 4);
                int cap = (int)((*(nint*)(menu + 0x358) - b) / 4);
                int phys = (int)((*(nint*)(menu + 0x60) - *(nint*)(menu + 0x58)) / 0x48);
                if (n == 11 && cap >= 12 && phys == 12 && Prefix(b))
                {
                    *(int*)(b + 4 * 11) = NativeMainMenu.Carrier;
                    *(nint*)(menu + 0x350) = b + 4 * 12;
                    count++;
                }
            }
            NextSize!(menu, count, refresh);
        }

        public void Visual(nint menu, nint row, int index)
        {
            bool prev = _tCustomVisual;
            _tCustomVisual = Custom(menu, index);
            try { NextVisual!(menu, row, index); }
            finally { _tCustomVisual = prev; }
        }

        public nint Lookup(nint mgr, nint output, uint key, uint subkey)
        {
            nint res = NextLookup!(mgr, output, key, subkey);
            if (key == NativeMainMenu.CarrierText && _tCustomVisual)
            {
                *(nint*)output = _label;
                *(nuint*)(output + 8) = (nuint)"Playable Bosses".Length;
            }
            return res;
        }

        public void Metadata(nint menu, nint output, int index)
        {
            if (Custom(menu, index))
            {
                *(uint*)output = NativeMainMenu.EmptyHash;
                return;
            }
            NextMetadata!(menu, output, index);
        }

        public void Dispatch(nint menu, int index)
        {
            if (Custom(menu, index))
            {
                if (Eligible) OpenRequests++;
                return;
            }
            NextDispatch!(menu, index);
        }

        public void Alternate(nint menu, int index)
        {
            if (Custom(menu, index)) return;
            NextAlternate!(menu, index);
        }

        public void Dispose() => Marshal.FreeHGlobal(_label);
    }

    private static void CheckPlayableBossesHookChainingBothOrders()
    {
        int[] stalePbgVanilla = [0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];

        // Order 1 (live 2026-12-25 order): PBG loads first, Survivors loads second -> Game -> Survivors -> PBG -> Vanilla.
        // Subcase 1A: Current unmodified PBG (stale v2.0.6 Vanilla) -> Survivors appends row 11 and handles all callbacks.
        {
            using var h = new MockHarness();
            using var pbg = new SimulatedPbgHooks(stalePbgVanilla);

            Action<nint> survBuild = c => h.Call("Build", c);
            Action<nint, int, byte> survSize = (m, cnt, r) => h.Call("Size", m, cnt, r);
            Action<nint, nint, int> survVisual = (m, row, idx) => h.Call("Visual", m, row, idx);
            Func<nint, nint, uint, uint, nint> survLookup = (mgr, outp, k, sk) =>
                (nint)typeof(NativeMainMenu).GetMethod("Lookup", Flags)!.Invoke(h.Mod, [mgr, outp, k, sk])!;
            Action<nint, nint, int> survMetadata = (m, outp, idx) => h.Call("Metadata", m, outp, idx);
            Action<nint, int> survDispatch = (m, idx) => h.Call("Dispatch", m, idx);
            Action<nint, int> survAlternate = (m, idx) => h.Call("Alternate", m, idx);

            pbg.NextBuild = c => survSize(h.Menu, h.ExpectedIds.Length, 1);
            pbg.NextSize = h.OrigSize;
            pbg.NextVisual = (m, row, idx) => survLookup(0, h.Output, NativeMainMenu.CarrierText, 0u);
            pbg.NextLookup = h.OrigLookup;
            pbg.NextMetadata = h.OrigMetadata;
            pbg.NextDispatch = h.OrigDispatch;
            pbg.NextAlternate = h.OrigAlternate;

            h.SetHookDelegate("_build", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_build", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Build)));
            h.SetHookDelegate("_size", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_size", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Size)));
            h.SetHookDelegate("_visual", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_visual", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Visual)));
            h.SetHookDelegate("_lookup", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_lookup", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Lookup)));
            h.SetHookDelegate("_metadata", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_metadata", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Metadata)));
            h.SetHookDelegate("_dispatch", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_dispatch", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Dispatch)));
            h.SetHookDelegate("_alternate", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_alternate", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Alternate)));

            h.Reset(V211Vanilla);
            survBuild(h.Controller);
            Require(h.WasAppendedAt(11), "Order 1A: Survivors appends row 11 when chained over unmodified PBG");
            survVisual(h.Menu, h.Objects + 11 * 0x48, 11);
            Require(Marshal.PtrToStringUTF8(*(nint*)h.Output) == NativeMainMenu.Label,
                "Order 1A: Survivors label overrides CarrierText through PBG chain");
            survMetadata(h.Menu, h.Output, 11);
            Require(*(uint*)h.Output == NativeMainMenu.EmptyHash && h.MetadataCount == 0, "Order 1A: Metadata suppressed");
            survDispatch(h.Menu, 11);
            Require(h.Mod.TryConsumeOpenRequest() && pbg.OpenRequests == 0 && h.DispatchCount == 0,
                "Order 1A: Dispatch opens Survivors Hub only");
            survAlternate(h.Menu, 11);
            survDispatch(h.Menu, 0);
            Require(h.AlternateCount == 0 && h.DispatchCount == 1, "Order 1A: Alternate suppressed and vanilla row 0 preserved");
        }

        // Order 1B: PBG updated to v2.1.1 (loads first), Survivors loads second -> Survivors ineligible -> PBG owns row 11 without hijack.
        {
            using var h = new MockHarness();
            using var pbg = new SimulatedPbgHooks(V211Vanilla);

            Action<nint> survBuild = c => h.Call("Build", c);
            Action<nint, int, byte> survSize = (m, cnt, r) => h.Call("Size", m, cnt, r);
            Action<nint, nint, int> survVisual = (m, row, idx) => h.Call("Visual", m, row, idx);
            Func<nint, nint, uint, uint, nint> survLookup = (mgr, outp, k, sk) =>
                (nint)typeof(NativeMainMenu).GetMethod("Lookup", Flags)!.Invoke(h.Mod, [mgr, outp, k, sk])!;
            Action<nint, nint, int> survMetadata = (m, outp, idx) => h.Call("Metadata", m, outp, idx);
            Action<nint, int> survDispatch = (m, idx) => h.Call("Dispatch", m, idx);
            Action<nint, int> survAlternate = (m, idx) => h.Call("Alternate", m, idx);

            pbg.NextBuild = c => survSize(h.Menu, h.ExpectedIds.Length, 1);
            pbg.NextSize = h.OrigSize;
            pbg.NextVisual = (m, row, idx) => survLookup(0, h.Output, NativeMainMenu.CarrierText, 0u);
            pbg.NextLookup = h.OrigLookup;
            pbg.NextMetadata = h.OrigMetadata;
            pbg.NextDispatch = h.OrigDispatch;
            pbg.NextAlternate = h.OrigAlternate;

            h.SetHookDelegate("_build", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_build", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Build)));
            h.SetHookDelegate("_size", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_size", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Size)));
            h.SetHookDelegate("_visual", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_visual", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Visual)));
            h.SetHookDelegate("_lookup", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_lookup", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Lookup)));
            h.SetHookDelegate("_metadata", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_metadata", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Metadata)));
            h.SetHookDelegate("_dispatch", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_dispatch", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Dispatch)));
            h.SetHookDelegate("_alternate", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_alternate", Flags)!.FieldType.GetGenericArguments()[0], pbg, nameof(SimulatedPbgHooks.Alternate)));

            h.Reset(V211Vanilla, eligible: false);
            survBuild(h.Controller);
            Require(h.WasAppendedAt(11), "Order 1B: PBG appends row 11 when Survivors is ineligible");
            survVisual(h.Menu, h.Objects + 11 * 0x48, 11);
            Require(Marshal.PtrToStringUTF8(*(nint*)h.Output) == "Playable Bosses",
                "Order 1B: Survivors passes Visual/Lookup through so PBG gets its own label");
            survDispatch(h.Menu, 11);
            Require(!h.Mod.HasPendingOpenRequest && pbg.OpenRequests == 1 && h.DispatchCount == 0,
                "Order 1B: Survivors passes Dispatch through so PBG opens Boss Hub");
        }

        // Order 2: Survivors loads first, PBG loads second -> Game -> PBG -> Survivors -> Vanilla.
        // Subcase 2A: Unmodified PBG (stale v2.0.6) passes through to Survivors.
        {
            using var h = new MockHarness();
            using var pbg = new SimulatedPbgHooks(stalePbgVanilla);

            pbg.NextBuild = c => h.Call("Build", c);
            pbg.NextSize = (m, cnt, r) => h.Call("Size", m, cnt, r);
            pbg.NextVisual = (m, row, idx) => h.Call("Visual", m, row, idx);
            pbg.NextLookup = (mgr, outp, k, sk) =>
                (nint)typeof(NativeMainMenu).GetMethod("Lookup", Flags)!.Invoke(h.Mod, [mgr, outp, k, sk])!;
            pbg.NextMetadata = (m, outp, idx) => h.Call("Metadata", m, outp, idx);
            pbg.NextDispatch = (m, idx) => h.Call("Dispatch", m, idx);
            pbg.NextAlternate = (m, idx) => h.Call("Alternate", m, idx);

            h.SetHookDelegate("_build", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_build", Flags)!.FieldType.GetGenericArguments()[0],
                new Action<nint>(c => pbg.Size(h.Menu, h.ExpectedIds.Length, 1)), "Invoke"));
            h.SetHookDelegate("_visual", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_visual", Flags)!.FieldType.GetGenericArguments()[0],
                new Action<nint, nint, int>((m, row, idx) => pbg.Lookup(0, h.Output, NativeMainMenu.CarrierText, 0u)), "Invoke"));

            h.Reset(V211Vanilla);
            pbg.Build(h.Controller);
            Require(h.WasAppendedAt(11), "Order 2A: Survivors appends row 11 when loaded before unmodified PBG");
            pbg.Visual(h.Menu, h.Objects + 11 * 0x48, 11);
            Require(Marshal.PtrToStringUTF8(*(nint*)h.Output) == NativeMainMenu.Label,
                "Order 2A: Survivors label survives PBG Lookup passthrough");
            pbg.Dispatch(h.Menu, 11);
            Require(h.Mod.TryConsumeOpenRequest() && pbg.OpenRequests == 0 && h.DispatchCount == 0,
                "Order 2A: Survivors Dispatch fires cleanly under PBG");
        }

        // Order 2B: Survivors loads first, updated v2.1.1 PBG loads second and fills row 11 first -> Survivors yields without hijacking.
        {
            using var h = new MockHarness();
            using var pbg = new SimulatedPbgHooks(V211Vanilla);

            pbg.NextBuild = c => h.Call("Build", c);
            pbg.NextSize = (m, cnt, r) => h.Call("Size", m, cnt, r);
            pbg.NextVisual = (m, row, idx) => h.Call("Visual", m, row, idx);
            pbg.NextLookup = (mgr, outp, k, sk) =>
                (nint)typeof(NativeMainMenu).GetMethod("Lookup", Flags)!.Invoke(h.Mod, [mgr, outp, k, sk])!;
            pbg.NextMetadata = (m, outp, idx) => h.Call("Metadata", m, outp, idx);
            pbg.NextDispatch = (m, idx) => h.Call("Dispatch", m, idx);
            pbg.NextAlternate = (m, idx) => h.Call("Alternate", m, idx);

            h.SetHookDelegate("_build", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_build", Flags)!.FieldType.GetGenericArguments()[0],
                new Action<nint>(c => pbg.Size(h.Menu, h.ExpectedIds.Length, 1)), "Invoke"));
            h.SetHookDelegate("_visual", Delegate.CreateDelegate(typeof(NativeMainMenu).GetField("_visual", Flags)!.FieldType.GetGenericArguments()[0],
                new Action<nint, nint, int>((m, row, idx) => pbg.Lookup(0, h.Output, NativeMainMenu.CarrierText, 0u)), "Invoke"));

            h.Reset(V211Vanilla);
            pbg.Build(h.Controller);
            Require(h.WasAppendedAt(11), "Order 2B: PBG claims slot 11 first");
            Require(h.Logs.Any(l => l.Contains("carrier-already-present", StringComparison.Ordinal) &&
                                    l.Contains("physical-full(n=12,physical=12)", StringComparison.Ordinal)),
                $"Order 2B: Survivors logs exact skip reason when PBG fills 12/12; logs={string.Join(" | ", h.Logs)}");
            pbg.Visual(h.Menu, h.Objects + 11 * 0x48, 11);
            Require(Marshal.PtrToStringUTF8(*(nint*)h.Output) == "Playable Bosses",
                "Order 2B: Survivors does not overwrite PBG's label");
            pbg.Dispatch(h.Menu, 11);
            Require(!h.Mod.HasPendingOpenRequest && pbg.OpenRequests == 1 && h.DispatchCount == 0,
                "Order 2B: Survivors does not hijack PBG's Dispatch");
        }
    }

    private static void CheckDiagnosticLoggingStateChanges()
    {
        using var h = new MockHarness();

        // 1. Successful append logs once with full diagnostic details; repeated identical opens produce zero spam.
        h.Reset(V211Vanilla);
        h.Call("Build", h.Controller);
        Require(h.Logs.Count == 1, $"expected 1 log on initial append, got {h.Logs.Count}");
        string appendLog = h.Logs[0];
        Require(appendLog.Contains("appended Chaos++ Survivors at row 11", StringComparison.Ordinal) &&
                appendLog.Contains("count=11->12", StringComparison.Ordinal) &&
                appendLog.Contains("physical=12", StringComparison.Ordinal) &&
                appendLog.Contains("cap=13", StringComparison.Ordinal) &&
                appendLog.Contains("reserved=0", StringComparison.Ordinal) &&
                appendLog.Contains("mode=1", StringComparison.Ordinal) &&
                appendLog.Contains("submode=0", StringComparison.Ordinal) &&
                appendLog.Contains("b[0..11]=[0,2,3,4,5,6,7,9,10,11,12]", StringComparison.Ordinal),
            $"append diagnostic missing expected fields: {appendLog}");

        h.Reset(V211Vanilla);
        h.Call("Build", h.Controller);
        h.Reset(V211Vanilla);
        h.Call("Build", h.Controller);
        Require(h.Logs.Count == 1, $"repeated identical opens must not spam logs, got {h.Logs.Count}");

        // 2. State change to ineligible + quest mode 4 logs once with exact reasons and details.
        h.Reset([7, 11, 13, 17], cap: 4, phys: 12, mode: 4, submode: 0, reserved: 0, eligible: false);
        h.Call("Build", h.Controller);
        Require(h.Logs.Count == 2, $"expected 2nd log on state change, got {h.Logs.Count}");
        string skipLog1 = h.Logs[1];
        Require(skipLog1.Contains("skipped (", StringComparison.Ordinal) &&
                skipLog1.Contains("canInsert=false(inTown=False,overlay=True,inputBlock=True)", StringComparison.Ordinal) &&
                skipLog1.Contains("mode=4/submode=0(need 1/0)", StringComparison.Ordinal) &&
                skipLog1.Contains("count=4", StringComparison.Ordinal) &&
                skipLog1.Contains("physical=12", StringComparison.Ordinal) &&
                skipLog1.Contains("cap=4", StringComparison.Ordinal) &&
                skipLog1.Contains("reserved=0", StringComparison.Ordinal) &&
                skipLog1.Contains("b[0..4]=[7,11,13,17]", StringComparison.Ordinal),
            $"skip diagnostic 1 missing expected fields: {skipLog1}");

        // Repeated identical skip produces zero spam.
        h.Reset([7, 11, 13, 17], cap: 4, phys: 12, mode: 4, submode: 0, reserved: 0, eligible: false);
        h.Call("Build", h.Controller);
        Require(h.Logs.Count == 2, $"repeated identical skip must not spam logs, got {h.Logs.Count}");

        // 3. Early-story full capacity (n=6, cap=6) logs exact cap-full reason.
        h.Reset([0, 2, 3, 4, 5, 6], cap: 6, phys: 12, mode: 1, submode: 0, reserved: 0, eligible: true);
        h.Call("Build", h.Controller);
        Require(h.Logs.Count == 3 &&
                h.Logs[2].Contains("cap-full(n=6,cap=6)", StringComparison.Ordinal) &&
                h.Logs[2].Contains("b[0..6]=[0,2,3,4,5,6]", StringComparison.Ordinal),
            $"cap-full diagnostic mismatch: {(h.Logs.Count >= 3 ? h.Logs[2] : "<none>")}");

        // 4. Returning to Folca mode 1 state logs append once again (state changed back).
        h.Reset(V211Vanilla);
        h.Call("Build", h.Controller);
        Require(h.Logs.Count == 4 && h.Logs[3].Contains("appended Chaos++ Survivors at row 11", StringComparison.Ordinal),
            $"expected state-change append log on return to Folca, got count={h.Logs.Count}");
    }
}
