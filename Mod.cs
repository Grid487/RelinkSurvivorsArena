using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using ChaosSurvivors.Ui;
using Reloaded.Hooks.ReloadedII.Interfaces;
using Reloaded.Mod.Interfaces;
using Reloaded.Mod.Interfaces.Internal;

namespace ChaosSurvivors;

public sealed class Mod : IMod
{
    private sealed record QueuedCommand(HudCommand Value);

    private NativeBridge? _bridge;
    private SurvivorOverlay? _overlay;
    private UpdateChecker? _updateChecker;
    private RunDirector? _director;
    private HudState? _hud;
    private QueuedCommand? _command;
    private readonly ConcurrentQueue<TrainingCommand> _trainingCommands = new();
    private readonly ConcurrentQueue<string> _uiSounds = new();
    private volatile bool _canOpenMeta;
    private readonly RunTelemetry _telemetry = new();

    public void StartEx(IModLoaderV1 loaderApi, IModConfigV1 modConfig)
    {
        var loader = (IModLoader)loaderApi;
        var directory = loader.GetDirectoryForModId(modConfig.ModId);
        Log.Init(directory, (ILogger)loader.GetLogger());
        try
        {
            var module = Process.GetCurrentProcess().MainModule;
            if (module is null || !string.Equals(module.ModuleName, "granblue_fantasy_relink.exe", StringComparison.OrdinalIgnoreCase) ||
                module.FileVersionInfo.FileVersion != "2.1.1")
            {
                Log.Error("This build requires the Granblue Fantasy Relink 2.1.1 executable. Native hooks were skipped.");
                return;
            }
            if (!loader.GetController<IReloadedHooks>().TryGetTarget(out var hooks) || hooks is null)
            {
                Log.Error("Reloaded SharedLib Hooks is unavailable. Native hooks were skipped.");
                return;
            }

            var settings = ReadSettings(directory);
            ReadVfxSkipOverrides(directory);
            _director = new RunDirector(directory, settings, Log.Info);
            _bridge = NativeBridge.Install(hooks, Frame, Log.Info, settings.UseNativeConfluxUi);
            if (_bridge is null)
            {
                Log.Error("Required quest or engine symbols were unavailable. Survivors runtime inactive.");
                return;
            }

            _updateChecker = new UpdateChecker(modConfig.ModVersion, settings.UpdateManifestUrl, settings.CheckForUpdates, Log.Info);

            try { QuestRegistration.Install(loader); }
            catch (Exception error) { Log.Error($"The Survivors quest could not be added. {error.Message}"); }

            _overlay = new SurvivorOverlay(() => Volatile.Read(ref _hud), () => _canOpenMeta,
                command => Interlocked.Exchange(ref _command, new QueuedCommand(command)), directory, EnqueueUiSound,
                _bridge.QueueVfxPreview, _bridge.RequestClearVfxDebug, _bridge.GetVfxDebugState,
                cmd => { if (_trainingCommands.Count < 16) _trainingCommands.Enqueue(cmd); })
            {
                DeveloperTools = settings.DeveloperTools,
                OpenPage = OpenPage
            };
            CursorUnlock.Install();
            InputBlock.SetEnabled(settings.BlockGameInputInMenus);
            if (settings.BlockGameInputInMenus) InputBlock.Install(hooks);
            try { _overlay.Install(hooks); }
            catch (Exception error) { Log.Warn($"HUD hook setup failed. {error.Message}"); }
            _bridge.InstallMainMenuHooks(
                hooks,
                () => _bridge.CanInsertMainMenu && _overlay is { IsAvailable: true } && InputBlock.Installed,
                () => (_director?.HasClaimableUnlocks == true) || !string.IsNullOrEmpty(_updateChecker?.AvailableUpdateVersion),
                () => $"inTown={_bridge.CanInsertMainMenu},overlay={_overlay?.IsAvailable == true},inputBlock={InputBlock.Installed}");

            Log.Info($"Survivors ready. 40a332 on p701, {settings.DurationSeconds}s, enemy limit {settings.EnemyLimit}, " +
                     $"boss limit {settings.BossLimit}, native Conflux UI {settings.UseNativeConfluxUi}.");
        }
        catch (Exception error) { Log.Error($"Startup failed. {error}"); }
    }

    /// <summary>Opens a Nexus Mods page in the player's browser, off the render thread.</summary>
    private static void OpenPage(string address)
    {
        if (!UpdateChecker.IsNexusPage(address)) return;
        _ = Task.Run(() =>
        {
            try
            {
                using var browser = System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(new Uri(address.Trim()).AbsoluteUri) { UseShellExecute = true });
                Log.Info($"Opened {address} in the browser.");
            }
            catch (Exception error) { Log.Warn($"Could not open {address}. {error.Message}"); }
        });
    }

    private void EnqueueUiSound(string soundName)
    {
        if (!string.IsNullOrWhiteSpace(soundName) && (_canOpenMeta || _hud?.Visible == true || _hud?.Sandbox?.Available == true || _overlay?.DebugMenuOpen == true) && _uiSounds.Count < 8)
            _uiSounds.Enqueue(soundName);
    }

    private void Frame(IGameBridge bridge, double seconds)
    {
        for (int i = 0; i < 4 && _uiSounds.TryDequeue(out var sfx); i++)
            bridge.PlayUiSound(sfx);
        var command = Interlocked.Exchange(ref _command, null);
        TrainingCommand? trainingCmd = _trainingCommands.TryDequeue(out var tc) ? tc : null;
        var hud = _director!.Tick(bridge, seconds, command?.Value, _overlay?.IsAvailable == true, trainingCmd);
        var availUpdate = _updateChecker?.AvailableUpdateVersion;
        if (!string.IsNullOrEmpty(availUpdate))
            hud = hud with { AvailableUpdateVersion = availUpdate, AvailableUpdatePage = _updateChecker?.AvailableUpdatePage ?? UpdateChecker.DefaultNexusPageUrl };
        var gpuMiB = _overlay?.LocalGpuMemoryMiB ?? 0;
        _telemetry.Observe(bridge.Frame, hud, seconds, gpuMiB, _director.BalanceSnapshot);
        if (hud.Visible && _bridge is not null)
        {
            var m = _telemetry.LiveMetrics;
            hud = hud with { Diagnostics = _bridge.PopulateDiagnostics(hud.Diagnostics, m.Fps, m.MeanMs, m.P95Ms, m.P99Ms, m.PrivateMiB, m.WorkingMiB, gpuMiB) };
        }
        Volatile.Write(ref _hud, hud);
        // The overlay's "town" gate: the difficulty selector may sit over the Quest Counter menu, and the Hub may open from the native ESC Main Menu.
        _canOpenMeta = bridge.Frame.CanOpenMeta || bridge.Frame.EscMainMenuOpen || hud.ActiveDifficultySelect is not null;
    }

    private static SurvivorSettings ReadSettings(string directory)
    {
        // Default DurationSeconds=1800 (30 min), EnemyLimit=300 (ramps to 300 by 3:00 remaining), BossLimit=12 (a boss arrives every 4 minutes).
        var defaults = new SurvivorSettings(RunDirector.DefaultDurationSeconds, 300, 12, null, false, true, EnforceUnlocks: true,
            CheckForUpdates: true, UpdateManifestUrl: UpdateChecker.DefaultManifestUrl);
        var path = Path.Combine(directory, "survivors.config.json");
        if (!File.Exists(path)) return defaults;
        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            var values = document.RootElement;
            if (values.ValueKind != JsonValueKind.Object) throw new JsonException("Configuration must be a JSON object");
            int configVersion = Bounded(values, "ConfigVersion", 1, 1, 99);
            int enemyLimit = Bounded(values, "EnemyLimit", defaults.EnemyLimit, 4, 300);
            int bossLimit = Bounded(values, "BossLimit", defaults.BossLimit, 1, 12);
            int durationSeconds = Bounded(values, "DurationSeconds", defaults.DurationSeconds, 60, 2100);
            // Automatically upgrade legacy v1/v2 configs that still hold old defaults (EnemyLimit=250, BossLimit=1, DurationSeconds=2100)
            // so existing installations immediately receive 30-minute pacing, 300-enemy scaling, and boss stacking.
            if (configVersion < 2)
            {
                if (enemyLimit == 250) enemyLimit = defaults.EnemyLimit;
                if (bossLimit == 1) bossLimit = defaults.BossLimit;
            }
            if (configVersion < 3 && durationSeconds == 2100)
                durationSeconds = defaults.DurationSeconds;
            durationSeconds = Math.Clamp(durationSeconds, 60, RunDirector.DefaultDurationSeconds);
            return new SurvivorSettings(
                durationSeconds,
                enemyLimit,
                bossLimit,
                values.TryGetProperty("Seed", out var seed) && seed.ValueKind == JsonValueKind.Number && seed.TryGetInt32(out var number)
                    ? number : null,
                false, // In-match choices must use numpad-only custom UI, including legacy configurations.
                !values.TryGetProperty("BlockGameInputInMenus", out var block) || block.ValueKind != JsonValueKind.False,
                !values.TryGetProperty("EnableProgressionUnlocks", out var unlocks) || unlocks.ValueKind != JsonValueKind.False,
                values.TryGetProperty("DeveloperTools", out var tools) && tools.ValueKind == JsonValueKind.True,
                !values.TryGetProperty("CheckForUpdates", out var updates) || updates.ValueKind != JsonValueKind.False,
                values.TryGetProperty("UpdateManifestUrl", out var manifest) && manifest.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(manifest.GetString())
                    ? manifest.GetString()!.Trim()
                    : UpdateChecker.DefaultManifestUrl);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Warn($"Using default settings. {error.Message}");
            return defaults;
        }
    }

    /// <summary>
    /// Optional <c>"MasteryVfxSkipFrames": { "em7300/2020": 34, "em7300/1000": 58, "pl0400/5010": 56 }</c>: how many authored
    /// 60 fps frames of a Mastery effect's charge-up are fast-forwarded at spawn. Absent keys keep the built-in defaults.
    /// </summary>
    private static void ReadVfxSkipOverrides(string directory)
    {
        var path = Path.Combine(directory, "survivors.config.json");
        if (!File.Exists(path)) return;
        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("MasteryVfxSkipFrames", out var skips) || skips.ValueKind != JsonValueKind.Object)
                return;
            var overrides = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in skips.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.Number && entry.Value.TryGetInt32(out int frames) && frames is >= 0 and <= 240)
                    overrides[entry.Name] = frames;
                else
                    Log.Warn($"Ignoring MasteryVfxSkipFrames.{entry.Name}. Expected an integer from 0 to 240.");
            }
            NativeBridge.SetVfxSkipOverrides(overrides);
            if (overrides.Count > 0)
                Log.Info($"Mastery VFX charge-up skips from config: {string.Join(", ", overrides.Select(kv => $"{kv.Key}={kv.Value}f"))}");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Warn($"Ignoring MasteryVfxSkipFrames. {error.Message}");
        }
    }

    private static int Bounded(JsonElement values, string key, int fallback, int min, int max)
    {
        if (!values.TryGetProperty(key, out var value)) return fallback;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var integer) && integer >= min && integer <= max)
            return integer;
        Log.Warn($"Ignoring invalid {key}. Expected an integer from {min} to {max}.");
        return fallback;
    }

    public void Suspend() { }
    public void Resume() { }
    public void Unload()
    {
        _overlay?.Dispose();
        _updateChecker?.Dispose();
        _bridge?.Dispose();
    }
    public bool CanUnload() => false;
    public bool CanSuspend() => false;
    public Action Disposing => () =>
    {
        _overlay?.Dispose();
        _updateChecker?.Dispose();
        _bridge?.Dispose();
    };
}
