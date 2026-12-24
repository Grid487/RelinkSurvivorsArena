using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;

namespace ChaosSurvivors.Ui;

internal sealed unsafe partial class SurvivorOverlay(
    Func<HudState?> read,
    Func<bool> canOpenMeta,
    Action<HudCommand> post,
    string modDirectory,
    Action<string>? playUiSound = null,
    Action<VfxPreviewRequest>? onVfxPreview = null,
    Action? onVfxClear = null,
    Func<VfxDebugState>? readVfxState = null,
    Action<TrainingCommand>? onTrainingCommand = null) : IDisposable
{
    private const string SfxHover = UiCue.Move;
    private const string SfxTab = UiCue.Tab;
    private const string SfxDecide = UiCue.Confirm;
    private const string SfxError = UiCue.Refused;
    private long _lastHoverSfxAt;

    private void PlaySfx(string soundName) => playUiSound?.Invoke(soundName);

    private void PlayHoverSfx()
    {
        if (playUiSound is null) return;
        var now = Stopwatch.GetTimestamp();
        if (_lastHoverSfxAt != 0 && Stopwatch.GetElapsedTime(_lastHoverSfxAt, now).TotalMilliseconds < 45)
            return;
        _lastHoverSfxAt = now;
        playUiSound(SfxHover);
    }
    [Function(CallingConventions.Microsoft)]
    private delegate int Present(nint swapChain, uint interval, uint flags);
    [Function(CallingConventions.Microsoft)]
    private delegate int Present1(nint swapChain, uint interval, uint flags, nint parameters);
    [Function(CallingConventions.Microsoft)]
    private delegate int Resize(nint swapChain, uint count, uint width, uint height, uint format, uint flags);
    [Function(CallingConventions.Microsoft)]
    private delegate int Resize1(nint swapChain, uint count, uint width, uint height, uint format, uint flags,
        nint masks, nint queues);

    [ThreadStatic] private static bool _presenting;
    private const string OverlayProperty = "GBFR_OVERLAY_ACTIVE_MOD";
    private const string TextInputProperty = "GBFR_OVERLAY_TEXT_INPUT";
    private const int OwnerChaosSurvivors = 4;

    private readonly object _graphics = new();
    private readonly Dictionary<uint, nint> _targets = [];
    private IHook<Present>? _present;
    private IHook<Present1>? _present1;
    private IHook<Resize>? _resize;
    private IHook<Resize1>? _resize1;
    private nint _chain, _device, _context, _imgui, _window, _ownedWindow, _textInputWindow;
    private bool _textInputPropActive;
    private ImGuiDx11Renderer? _renderer;
    private ImFontPtr _small, _body, _title, _num;
    // Relink's own sprites and PF DIN, read from the user's archives at runtime (see NativeUiKit / NativeFont).
    private NativeUiKit? _ui;
    private static NativeUiKit? s_ui;
    private readonly SceneBlur _blur = new();
    private bool _blurReady;
    private float _animTime;
    private float _townHintAge;
    private bool _lastTownAvailable;
    private long _lastFrame, _lastVideoSample, _localGpuMemoryMiB;
    private volatile bool _ready;
    private bool _faulted;
    private bool _diagnosticsOpen;
    private bool _lastF3Down;
    private int _selected, _offerId = -1;
    private float _offerAnimElapsed;
    private int _treasureId = -1;
    private float _treasureAnimElapsed;
    private CeremonyClock _treasureCues;
    private Vector4 _treasureClaimRect;
    private bool _treasureClaimHovered;
    private Vector4 _victoryClaimRect;
    private bool _victoryClaimHovered;
    private int _wagerAltarId = -1;
    private float _wagerAnimElapsed;
    private Vector4 _wagerAcceptRect;
    private Vector4 _wagerDeclineRect;
    private bool _wagerAcceptHovered;
    private bool _wagerDeclineHovered;
    private Controls _lastControls;
    private HudCommand? _pendingCommand;

    public bool IsAvailable => _ready;
    public bool DebugMenuOpen => _vfxDebugOpen || _animDebugOpen || _trainingDockOpen;
    public long LocalGpuMemoryMiB => Volatile.Read(ref _localGpuMemoryMiB);

    public void Install(IReloadedHooks hooks)
    {
        if (!Dx11.TryReadPresentVtable(out var present, out var present1, out var resize, out var resize1))
        {
            Log.Warn("DX11 presentation unavailable. Run upgrades will be automatic.");
            return;
        }

        _resize = hooks.CreateHook<Resize>(OnResize, (long)resize);
        _resize.Activate();
        if (resize1 != 0 && resize1 != resize)
        {
            _resize1 = hooks.CreateHook<Resize1>(OnResize1, (long)resize1);
            _resize1.Activate();
        }
        _present = hooks.CreateHook<Present>(OnPresent, (long)present);
        _present.Activate();
        if (present1 != 0 && present1 != present)
        {
            _present1 = hooks.CreateHook<Present1>(OnPresent1, (long)present1);
            _present1.Activate();
        }
    }

    public void Dispose()
    {
        lock (_graphics)
        {
            ReleaseGraphics();
        }
    }

    private int OnPresent(nint chain, uint interval, uint flags)
    {
        try
        {
            if (_presenting) return _present!.OriginalFunction(chain, interval, flags);
            _presenting = true;
            try
            {
                if ((flags & 1) == 0) RenderSafely(chain);
                var result = _present!.OriginalFunction(chain, interval, flags);
                CheckDevice(chain, result);
                return result;
            }
            finally { _presenting = false; }
        }
        catch { return 0; }
    }

    private int OnPresent1(nint chain, uint interval, uint flags, nint parameters)
    {
        try
        {
            if (_presenting) return _present1!.OriginalFunction(chain, interval, flags, parameters);
            _presenting = true;
            try
            {
                if ((flags & 1) == 0) RenderSafely(chain);
                var result = _present1!.OriginalFunction(chain, interval, flags, parameters);
                CheckDevice(chain, result);
                return result;
            }
            finally { _presenting = false; }
        }
        catch { return 0; }
    }

    private int OnResize(nint chain, uint count, uint width, uint height, uint format, uint flags)
    {
        try
        {
            lock (_graphics)
            {
                try
                {
                    if (chain == _chain) ReleaseTargets();
                }
                catch (Exception error)
                {
                    Log.Warn($"Survivor overlay resize cleanup failed. {error.Message}");
                }
                return _resize!.OriginalFunction(chain, count, width, height, format, flags);
            }
        }
        catch { return 0; }
    }

    private int OnResize1(nint chain, uint count, uint width, uint height, uint format, uint flags, nint masks, nint queues)
    {
        try
        {
            lock (_graphics)
            {
                try
                {
                    if (chain == _chain) ReleaseTargets();
                }
                catch (Exception error)
                {
                    Log.Warn($"Survivor overlay resize cleanup failed. {error.Message}");
                }
                return _resize1!.OriginalFunction(chain, count, width, height, format, flags, masks, queues);
            }
        }
        catch { return 0; }
    }

    private void CheckDevice(nint chain, int result)
    {
        if (result != unchecked((int)0x887a0005) && result != unchecked((int)0x887a0007)) return;
        lock (_graphics)
        {
            try
            {
                if (chain == _chain) ReleaseGraphics();
            }
            catch (Exception error)
            {
                Log.Warn($"Survivor overlay device reset cleanup failed. {error.Message}");
            }
        }
    }

    private void RenderSafely(nint chain)
    {
        lock (_graphics)
        {
            if (_faulted) return;
            try { Render(chain); }
            catch (Exception error)
            {
                _ready = false;
                _faulted = true;
                Log.Error($"Survivor overlay disabled. {error.GetType().Name} {error.Message}");
                try { ReleaseGraphics(); }
                catch (Exception cleanup) { Log.Warn($"Survivor overlay fault cleanup failed. {cleanup.Message}"); }
            }
        }
    }

    private static readonly Func<int, bool> PhysicalKeyDown = Down;

    private static uint PhysicalPadInputs()
    {
        var pad = ReadPadState();
        return (uint)pad.Buttons | (pad.LeftTrigger > 128 ? 1u << 16 : 0u) | (pad.RightTrigger > 128 ? 1u << 17 : 0u);
    }

    // A failed frame must not leave a hidden menu consuming input. Keep the device and retry next frame.
    private void ReleaseOverlayInput()
    {
        _ready = false;
        _pendingCommand = null;
        _cardRectCount = 0;
        InputBlock.Reset();
        CursorUnlock.Reset();
        ReleaseModalMutex();
        ReleaseTextInputProperty();
    }

    private void Render(nint chain)
    {
        // Lift the post-close input gate once the keys held when a menu closed are released (physical key reads).
        InputBlock.PumpReleaseGate(PhysicalKeyDown, PhysicalPadInputs);
        var hud = read();
        var visible = hud?.Visible == true;
        var town = canOpenMeta();

        Dx11.DXGI_SWAP_CHAIN_DESC desc;
        if (Dx11.SwapChainGetDesc(chain, &desc) < 0 || desc.OutputWindow == 0)
        {
            if (_chain == chain) ReleaseOverlayInput();
            return;
        }
        GetWindowThreadProcessId(desc.OutputWindow, out var pid);
        if (pid != (uint)Environment.ProcessId) return;

        var otherModOwnsMutex = IsBlockedByOtherMod(desc.OutputWindow);
        var hasDifficultySelect = visible && town && hud!.ActiveDifficultySelect is not null;
        var hasRuneShop = visible && !town && hud!.ActiveRuneShop is not null;
        var hasMasteryShop = visible && !town && !hasRuneShop && hud!.ActiveMasteryShop is not null;
        var hasNpcShop = hasRuneShop || hasMasteryShop || (visible && !town && hud!.ActiveRolanShop is not null);
        var hasWagerModal = visible && !town && !hasNpcShop && hud!.ActiveWager is not null;
        var hasWagerCeremony = visible && !town && !hasNpcShop && !hasWagerModal && hud!.ActiveWagerCeremony is not null;
        var hasTreasure = visible && !town && !hasNpcShop && !hasWagerModal && !hasWagerCeremony && hud!.ActiveTreasure is not null;
        var hasCards = visible && !hasNpcShop && !hasWagerModal && !hasWagerCeremony && !hasTreasure && hud!.Cards is { Length: > 0 };
        var hasVictorySummary = visible && !town && !hasNpcShop && !hasWagerModal && !hasWagerCeremony && !hasTreasure && !hasCards && hud!.VictorySummary is not null;
        var briefingOpen = visible && !town && !hasNpcShop && !hasWagerModal && !hasWagerCeremony && !hasTreasure && !hasVictorySummary && (!hasCards || !hud!.UsingNativeConfluxUi) && hud!.BriefingOpen;
        var nativeConfluxActive = visible && !town && hasCards && hud!.UsingNativeConfluxUi;
        var wantModal = hasDifficultySelect || hasNpcShop || hasWagerModal || hasWagerCeremony || hasTreasure || (hasCards && (town || !hud!.UsingNativeConfluxUi)) || briefingOpen || hasVictorySummary;

        var trainingAvailable = hud?.Sandbox?.Available == true;
        var trainingActive = hud?.Sandbox?.Active == true;
        if (!trainingAvailable)
            _trainingDockOpen = false;

        // F6 (effect browser) and F7 (Animation Studio) work in every game state, but only with "DeveloperTools" set.
        // F5 toggles the Sir Barrold Training Sandbox & its control dock while on the Grandcypher Deck.
        if (GetForegroundWindow() == desc.OutputWindow)
        {
            var f6Down = DeveloperTools && !wantModal && !otherModOwnsMutex && Down(0x75);
            if (f6Down && !_lastF6Down)
            {
                _vfxDebugOpen = !_vfxDebugOpen;
                if (_vfxDebugOpen)
                {
                    _trainingDockOpen = false;
                    _animDebugOpen = false;
                    ClearAnimPreview();
                }
                if (!_vfxDebugOpen)
                {
                    _vfxLoopMode = 0;
                    _vfxAutoRepeat = false;
                    _vfxNotepadFocused = false;
                }
                PlaySfx(SfxTab);
            }
            _lastF6Down = f6Down;

            var f7Down = DeveloperTools && !wantModal && !otherModOwnsMutex && Down(0x76);
            if (f7Down && !_lastF7Down)
            {
                _animDebugOpen = !_animDebugOpen;
                if (_animDebugOpen)
                {
                    _trainingDockOpen = false;
                    _vfxDebugOpen = false;
                    _vfxLoopMode = 0;
                    _vfxAutoRepeat = false;
                    _vfxNotepadFocused = false;
                }
                else
                {
                    ClearAnimPreview();
                }
                PlaySfx(SfxTab);
            }
            _lastF7Down = f7Down;

            var f5Down = trainingAvailable && !wantModal && !otherModOwnsMutex && Down(0x74);
            if (f5Down && !_lastF5Down)
            {
                if (!trainingActive)
                {
                    _trainingDockOpen = true;
                    _vfxDebugOpen = false;
                    _animDebugOpen = false;
                    ClearAnimPreview();
                    onTrainingCommand?.Invoke(new TrainingCommand(TrainingCommandKind.Enable));
                }
                else
                {
                    _trainingDockOpen = !_trainingDockOpen;
                    if (_trainingDockOpen)
                    {
                        _vfxDebugOpen = false;
                        _animDebugOpen = false;
                        ClearAnimPreview();
                    }
                }
                PlaySfx(SfxTab);
            }
            _lastF5Down = f5Down;
        }
        else
        {
            _lastF6Down = false;
            _lastF7Down = false;
            _lastF5Down = false;
            _vfxHoveredBtn = null;
            _animDebugHoveredBtn = null;
            _trainingHoveredBtn = null;
        }

        var animOpen = !wantModal && _animDebugOpen && !otherModOwnsMutex;
        var vfxOpen = !wantModal && !animOpen && _vfxDebugOpen && !otherModOwnsMutex;
        var trainingDockOpen = trainingActive && _trainingDockOpen && !wantModal && !vfxOpen && !animOpen && !otherModOwnsMutex;
        if (!trainingDockOpen) _trainingSaveAsk = null;
        var showTrainingHint = trainingAvailable && !trainingActive && !wantModal && !vfxOpen && !animOpen && !otherModOwnsMutex;
        bool exchangeTyping = town && wantModal && !hasDifficultySelect && _hubTab == TownHubTab.Exchange && _exchangeSearchFocused;
        SyncTextInputProperty(desc.OutputWindow,
            ((vfxOpen && _vfxNotepadOpen && _vfxNotepadFocused) || exchangeTyping) && GetForegroundWindow() == desc.OutputWindow);
        if (!visible && !town && !vfxOpen && !animOpen && !showTrainingHint)
        {
            InputBlock.SetMenuOpen(false);
            CursorUnlock.SetFree(false);
            ReleaseModalMutex();
            ReleaseTextInputProperty();
            _pendingCommand = null;
            _offerId = -1;
            _offerAnimElapsed = 0f;
            _rolanShopId = -1;
            _wasOwnedNpcShop = false;
            _shopExitHeld = Controls.None;
            _lastRolanCutInId = 0;
            _treasureId = -1;
            _treasureAnimElapsed = 0f;
            _treasureClaimRect = default;
            _treasureClaimHovered = false;
            _victoryOpen = false;
            _victoryAnimElapsed = 0f;
            _victoryClaimRect = default;
            _victoryClaimHovered = false;
            _wagerAltarId = -1;
            _wagerAnimElapsed = 0f;
            _wagerAcceptRect = default;
            _wagerDeclineRect = default;
            _wagerAcceptHovered = false;
            _wagerDeclineHovered = false;
            _wagerCeremonyId = -1;
            _wagerCeremonyAnimElapsed = 0f;
            _wagerLastTickSector = -1;
            _wagerPegKickAge = 99f;
            _wagerCeremonyClaimRect = default;
            _wagerCeremonyClaimHovered = false;
            _cardRectCount = 0;
            _diffPromptId = -1;
            _diffHovered = -1;
            _diffConfirmHovered = false;
            _diffCancelHovered = false;
            _lastTownAvailable = false;
            return;
        }

        if (_renderer is null) Initialize(chain, desc.OutputWindow, desc.BufferDesc.Height);
        if (_chain != chain) return;

        var modalActive = false;
        if (wantModal)
        {
            modalActive = TryAcquireModalMutex(_window);
            if (!modalActive)
            {
                _pendingCommand = null;
                _cardRectCount = 0;
            }
        }
        else
        {
            ReleaseModalMutex();
            _cardRectCount = 0;
        }

        bool shopClosed = _wasOwnedNpcShop && !(hasNpcShop && modalActive);
        _wasOwnedNpcShop = hasNpcShop && modalActive;
        var closingHeld = (shopClosed || _shopExitHeld != Controls.None)
            ? ReadControls(false, false, false, hasRuneShop: true, hasRolanShop: true) : Controls.None;
        bool waitForShopRelease = UpdateShopRelease(shopClosed, closingHeld, GetForegroundWindow() == _window);
        if (_window != 0) InputBlock.AttachWindow(_window);
        CursorUnlock.SetFree((modalActive && (hasDifficultySelect || hasNpcShop || hasWagerModal || hasWagerCeremony || hasCards || hasTreasure || briefingOpen || hasVictorySummary)) || vfxOpen || animOpen || trainingDockOpen);
        // While a Survivors menu, F6 VFX picker, F7 Animation Studio, or F5 Training dock owns the cursor, the game receives no keyboard, mouse-button or pad input.
        InputBlock.SetMenuOpen(modalActive || vfxOpen || animOpen || trainingDockOpen || waitForShopRelease);

        if (!visible && !vfxOpen && !animOpen)
        {
            _ready = _renderer is not null;
            PollInput(null, town, modalActive: false, canOpenModal: !otherModOwnsMutex, Vector2.Zero, 0f);
            if (showTrainingHint)
                RenderTrainingHint(chain, desc);
            else if (town && !otherModOwnsMutex)
                RenderTownHint(chain, desc);
            else
                _lastTownAvailable = town;
            return;
        }
        _lastTownAvailable = town;

        // In town, only the modal Folca Meta-Upgrade Shop renders (unless F6 VFX picker or F7 Animation Studio is open); skip frame if another mod holds the modal mutex.
        if (town && visible && !modalActive && !vfxOpen && !animOpen)
        {
            _ready = _renderer is not null;
            return;
        }

        var target = BackBufferTarget(chain, desc.SwapEffect);
        if (target == 0)
        {
            ReleaseOverlayInput();
            return;
        }

        var previous = ImGui.GetCurrentContext();
        try
        {
            ImGui.SetCurrentContext(_imgui);
            var io = ImGui.GetIO();
            var size = new Vector2(desc.BufferDesc.Width, desc.BufferDesc.Height);
            if (size.X <= 0 || size.Y <= 0) size = ReadClientSize(_window);
            if (size.X <= 0 || size.Y <= 0)
            {
                ReleaseOverlayInput();
                return;
            }
            io.DisplaySize = size;
            io.DisplayFramebufferScale = Vector2.One;
            var now = Stopwatch.GetTimestamp();
            if (_lastVideoSample == 0 || Stopwatch.GetElapsedTime(_lastVideoSample, now).TotalSeconds >= 15)
            {
                Volatile.Write(ref _localGpuMemoryMiB, Dx11.ReadLocalMemoryMiB(_device));
                _lastVideoSample = now;
            }
            io.DeltaTime = _lastFrame == 0 ? 1f / 60 : Math.Clamp((float)Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds, 0.001f, 0.1f);
            _animTime += io.DeltaTime;
            _lastFrame = now;
            PollInput(visible ? hud : null, town, modalActive, canOpenModal: !otherModOwnsMutex, size, io.DeltaTime);
            // Re-sync text-input property immediately after PollInput so Free Cam sees focus transitions same-frame.
            bool exchangeTypingAfter = town && modalActive && hud?.ActiveDifficultySelect is null && _hubTab == TownHubTab.Exchange && _exchangeSearchFocused;
            SyncTextInputProperty(_window,
                ((vfxOpen && _vfxDebugOpen && _vfxNotepadOpen && _vfxNotepadFocused) || exchangeTypingAfter) && GetForegroundWindow() == _window);

            // Copy the presented frame for the menus' frosted backdrop BEFORE the overlay draws on it.
            _blurReady = false;
            if ((modalActive || (animOpen && IsAnimPreviewActive)) && _renderer!.SupportsOpaqueTextures)
            {
                try { _blurReady = _blur.Capture(_device, _context, chain, BackBufferIndex(chain, desc.SwapEffect)); }
                catch (Exception error) { Log.Warn($"Survivor HUD scene blur disabled. {error.GetType().Name} {error.Message}"); }
            }
            _renderer!.SetOpaqueTextures(_blurReady ? _blur.Fine : 0, _blurReady ? _blur.Coarse : 0);

            _ui?.Upload(_device);
            ImGui.NewFrame();
            try
            {
                if (visible)
                    Draw(size, hud!, modalActive, town, nativeConfluxActive);
                else if (animOpen)
                    DrawAnimDebugOverlay(ImGui.GetForegroundDrawList(), size, Math.Clamp(Math.Min(size.X / 1920f, size.Y / 1080f), 0.55f, 2f));
                else if (vfxOpen)
                    DrawVfxDebugPanel(ImGui.GetForegroundDrawList(), size, Math.Clamp(Math.Min(size.X / 1920f, size.Y / 1080f), 0.55f, 2f));
            }
            finally { ImGui.Render(); }
            if (!_renderer!.RenderDrawData(ImGui.GetDrawData(), target))
            {
                ReleaseOverlayInput();
                return;
            }
            _ready = true;
        }
        finally { ImGui.SetCurrentContext(previous); }
    }

    /// <summary>
    /// For the first seconds after Folca or Seedhollow becomes shop-capable, a small prompt tells the player F4 opens
    /// the Legacy Shop. Draws nothing once it has faded or while another mod owns the modal overlay.
    /// </summary>
    private void RenderTownHint(nint chain, Dx11.DXGI_SWAP_CHAIN_DESC desc)
    {
        if (!_lastTownAvailable) _townHintAge = 0f;
        _lastTownAvailable = true;
        if (_townHintAge > TownHintSeconds || _renderer is null || _chain != chain) return;
        var target = BackBufferTarget(chain, desc.SwapEffect);
        if (target == 0) return;
        var previous = ImGui.GetCurrentContext();
        try
        {
            ImGui.SetCurrentContext(_imgui);
            var io = ImGui.GetIO();
            var size = new Vector2(desc.BufferDesc.Width, desc.BufferDesc.Height);
            if (size.X <= 0 || size.Y <= 0) return;
            io.DisplaySize = size;
            io.DisplayFramebufferScale = Vector2.One;
            var now = Stopwatch.GetTimestamp();
            io.DeltaTime = _lastFrame == 0 ? 1f / 60 : Math.Clamp((float)Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds, 0.001f, 0.1f);
            _lastFrame = now;
            _animTime += io.DeltaTime;
            _townHintAge += io.DeltaTime;
            _renderer.SetOpaqueTextures(0, 0);
            _ui?.Upload(_device);
            ImGui.NewFrame();
            try { DrawTownHint(ImGui.GetForegroundDrawList(), size, Math.Clamp(Math.Min(size.X / 1920f, size.Y / 1080f), 0.55f, 2f)); }
            finally { ImGui.Render(); }
            _renderer.RenderDrawData(ImGui.GetDrawData(), target);
        }
        finally { ImGui.SetCurrentContext(previous); }
    }

    private void Initialize(nint chain, nint window, uint bufferHeight)
    {
        _device = Dx11.SwapChainGetDevice(chain);
        if (_device == 0) throw new InvalidOperationException("DX11 device unavailable");
        nint context;
        Dx11.DeviceGetImmediateContext(_device, &context);
        _context = context;
        if (_context == 0) throw new InvalidOperationException("DX11 immediate context unavailable");
        _window = window;
        _chain = chain;
        InputBlock.AttachWindow(_window);
        var previous = ImGui.GetCurrentContext();
        try
        {
            _imgui = ImGui.CreateContext();
            ImGui.SetCurrentContext(_imgui);
            var io = ImGui.GetIO();
            io.NativePtr->IniFilename = null;
            io.NativePtr->LogFilename = null;
            io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
            // Relink's Latin UI face is PF DIN Text Pro: Windows Bahnschrift (DIN) stands in. Palatino Bold Italic stands
            // in for the chrome italic numerals. Fonts are rasterised at the display scale so 1440p/4K stay crisp.
            var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            var fs = Math.Clamp(bufferHeight / 1080f, 1f, 2f);
            var din = Path.Combine(fonts, "bahnschrift.ttf");
            var sans = Path.Combine(fonts, "segoeui.ttf");
            _small = AddFont(io.Fonts, din, sans, 18 * fs);
            _body = AddFont(io.Fonts, din, sans, 26 * fs);
            _title = AddFont(io.Fonts, din, sans, 48 * fs);
            _num = AddFont(io.Fonts, Path.Combine(fonts, "palabi.ttf"), Path.Combine(fonts, "georgiaz.ttf"), 48 * fs);
            // The real PF DIN Text Pro replaces the stand-in's glyphs where the game's sheet has them; the TTF still
            // covers symbols PF DIN lacks. Falls back to the stand-in alone when the archive cannot be read.
            _ui = new NativeUiKit(GameArchive.FindGameDir(Path.GetDirectoryName(Environment.ProcessPath), modDirectory), fs);
            s_ui = _ui;
            var pfDin = NativeSdfFont.Load(_ui.Archive);
            if (pfDin is not null)
            {
                var em = NativeSdfFont.EmPerSize(File.Exists(din) ? din : sans);
                pfDin.Inject(io.Fonts, _small, 18 * fs, em, weight: 0.02f);
                pfDin.Inject(io.Fonts, _body, 26 * fs, em, weight: 0.01f);
                pfDin.Inject(io.Fonts, _title, 48 * fs, em);
                io.Fonts.GetTexDataAsRGBA32(out nint _, out int _, out int _);
                Log.Info($"Survivor HUD: Relink PF DIN Text Pro rasterised ({pfDin.Finish(io.Fonts)} glyphs)");
            }
            _renderer = new ImGuiDx11Renderer();
            if (!_renderer.Init(_device, _context) || !_renderer.CreateFontsTexture())
                throw new InvalidOperationException("DX11 renderer unavailable");
            _renderer.IsAdditiveTexture = _ui.IsAdditive;
            PreloadNativeSprites();
            LoadNativeSpellIcons();
            Log.Info("Survivor HUD ready");
        }
        finally { ImGui.SetCurrentContext(previous); }
    }

    private static ImFontPtr AddFont(ImFontAtlasPtr atlas, string path, float size) =>
        File.Exists(path) ? atlas.AddFontFromFileTTF(path, size) : atlas.AddFontDefault();

    private static ImFontPtr AddFont(ImFontAtlasPtr atlas, string primary, string fallback, float size) =>
        File.Exists(primary) ? atlas.AddFontFromFileTTF(primary, size) : AddFont(atlas, fallback, size);

    private static uint BackBufferIndex(nint chain, uint swapEffect) =>
        swapEffect is 3 or 4 ? Dx11.SwapChainCurrentBackBufferIndex(chain) : 0u;

    private nint BackBufferTarget(nint chain, uint swapEffect)
    {
        var index = BackBufferIndex(chain, swapEffect);
        if (_targets.TryGetValue(index, out var target)) return target;
        var buffer = Dx11.SwapChainGetBuffer(chain, index);
        if (buffer == 0) return 0;
        try
        {
            if (Dx11.DeviceCreateRenderTargetView(_device, buffer, null, &target) < 0) return 0;
            if (target != 0) _targets.Add(index, target);
            return target;
        }
        finally { Dx11.Release(buffer); }
    }

    private void ReleaseTargets()
    {
        foreach (var target in _targets.Values) Dx11.Release(target);
        _targets.Clear();
    }

    private void ReleaseGraphics()
    {
        ReleaseOverlayInput();
        InputBlock.DetachWindow();
        ReleaseTargets();
        ReleaseNativeSpellIcons();
        ReleaseSierokartePortrait();
        ReleaseHistoriathPortrait();
        if (_rolanPortrait.Srv != 0) Dx11.Release(_rolanPortrait.Srv);
        _rolanPortrait = default;
        ReleaseHeroPortraits();
        if (s_ui == _ui) s_ui = null;
        _ui?.Dispose();
        _ui = null;
        _blur.Release();
        _blurReady = false;
        _renderer?.Dispose();
        _renderer = null;
        if (_imgui != 0)
        {
            var previous = ImGui.GetCurrentContext();
            try { ImGui.DestroyContext(_imgui); }
            finally { ImGui.SetCurrentContext(previous == _imgui ? 0 : previous); }
            _imgui = 0;
        }
        if (_context != 0) Dx11.Release(_context);
        if (_device != 0) Dx11.Release(_device);
        _context = _device = _chain = _window = _ownedWindow = 0;
        Volatile.Write(ref _localGpuMemoryMiB, 0);
        _lastVideoSample = _lastFrame = 0;
        _cardRectCount = 0;
    }

    private static bool IsBlockedByOtherMod(nint window)
    {
        if (window == 0) return false;
        var owner = GetPropW(window, OverlayProperty);
        return owner != 0 && owner != OwnerChaosSurvivors;
    }

    private bool TryAcquireModalMutex(nint window)
    {
        if (window == 0) return false;
        var owner = GetPropW(window, OverlayProperty);
        if (owner != 0 && owner != OwnerChaosSurvivors) return false;
        if (owner != OwnerChaosSurvivors && !SetPropW(window, OverlayProperty, OwnerChaosSurvivors))
            return false;
        _ownedWindow = window;
        return true;
    }

    private void ReleaseModalMutex()
    {
        var target = _ownedWindow != 0 ? _ownedWindow : _window;
        if (target != 0 && GetPropW(target, OverlayProperty) == OwnerChaosSurvivors)
            RemovePropW(target, OverlayProperty);
        _ownedWindow = 0;
    }

    private void SyncTextInputProperty(nint window, bool active)
    {
        if (active && window != 0)
        {
            if (!_textInputPropActive || _textInputWindow != window)
            {
                if (_textInputPropActive && _textInputWindow != 0 && _textInputWindow != window)
                    RemovePropW(_textInputWindow, TextInputProperty);
                SetPropW(window, TextInputProperty, OwnerChaosSurvivors);
                _textInputWindow = window;
                _textInputPropActive = true;
            }
        }
        else if (_textInputPropActive)
        {
            ReleaseTextInputProperty();
        }
    }

    private void ReleaseTextInputProperty()
    {
        var target = _textInputWindow != 0 ? _textInputWindow : _window;
        if (target != 0 && GetPropW(target, TextInputProperty) == OwnerChaosSurvivors)
            RemovePropW(target, TextInputProperty);
        _textInputWindow = 0;
        _textInputPropActive = false;
    }

    private static Vector2 ReadClientSize(nint window) => GetClientRect(window, out var rect)
        ? new Vector2(rect.Right - rect.Left, rect.Bottom - rect.Top) : Vector2.Zero;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint window, out uint pid);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetClientRect(nint window, out Rect rect);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial nint GetPropW(nint window, string name);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetPropW(nint window, string name, nint owner);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial nint RemovePropW(nint window, string name);
}
