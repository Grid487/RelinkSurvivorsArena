// Offline preview of the Survivors overlay. Renders each HUD/menu scene through the real SurvivorOverlay.Render on a
// hidden DX11 swapchain over an optional matching raw RGBA backdrop and writes PNGs.
// Usage: dotnet run -c Release --project tools/uipreview -- <outDir> [combat.rgba] [town.rgba] [scene-filter] [WxH]
// Scene filter "rolan-sequence:<Restrained|Strong|Maximum>" renders every grade as a 60 fps clip instead of stills
// (set FFMPEG to ffmpeg.exe). tools/rolan_reveal_review.py then adds the game's sounds and checks for flashing.
// Scene filter "moments" (or "moments:chest") does the same for every other reward; see tools/moment_review.py.
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using ChaosSurvivors;
using ChaosSurvivors.Ui;

internal static unsafe class Program
{
    private static int W = 1920, H = 1080;
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    private static HudState? _hud;
    private static bool _town;

    private static int Main(string[] args)
    {
        if (args is ["--spell-icons", var iconFile])
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var kit = new NativeUiKit(GameArchive.FindGameDir(Environment.CurrentDirectory), 1f);
            var opened = clock.ElapsedMilliseconds;
            File.WriteAllBytes(iconFile, SpellIconSheet.Build(kit));
            Console.WriteLine($"{SpellIconSheet.Sprites.Length} icons in {clock.ElapsedMilliseconds - opened} ms");
            return 0;
        }
        var outDir = Path.GetFullPath(args.Length > 0 ? args[0] : ".cache/uipreview");
        Directory.CreateDirectory(outDir);
        var combatBg = args.Length > 1 && File.Exists(args[1]) ? File.ReadAllBytes(args[1]) : null;
        var townBg = args.Length > 2 && File.Exists(args[2]) ? File.ReadAllBytes(args[2]) : combatBg;
        var filter = args.Length > 3 ? args[3] : "";
        if (args.Length > 4)
        {
            var dims = args[4].Split('x');
            if (dims.Length != 2 || !int.TryParse(dims[0], out W) || !int.TryParse(dims[1], out H)
                || W is < 640 or > 7680 || H is < 480 or > 4320)
                throw new ArgumentException("Expected a preview size such as 1280x720.");
        }
        if ((combatBg is not null && combatBg.Length != W * H * 4) || (townBg is not null && townBg.Length != W * H * 4))
            throw new ArgumentException("Raw RGBA backdrops must match the selected preview resolution.");
        var projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var iconDir = Path.Combine(projectRoot, "build");

        var hwnd = Dx11.CreateWindowExW(0, "STATIC", "survivors-uipreview", 0x80000000u, 0, 0, W, H, 0, 0, Dx11.GetModuleHandleW(null), 0);
        var desc = new Dx11.DXGI_SWAP_CHAIN_DESC
        {
            BufferDesc = new Dx11.DXGI_MODE_DESC { Width = (uint)W, Height = (uint)H, RefreshRate = new Dx11.DXGI_RATIONAL { Numerator = 60, Denominator = 1 }, Format = Dx11.DXGI_FORMAT_R8G8B8A8_UNORM },
            SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
            BufferUsage = Dx11.DXGI_USAGE_RENDER_TARGET_OUTPUT,
            BufferCount = 1,
            OutputWindow = hwnd,
            Windowed = 1,
            SwapEffect = 0,
        };
        var handles = stackalloc nint[3]; uint fl = 0;
        var hr = Dx11.D3D11CreateDeviceAndSwapChain(0, 1, 0, 0, 0, 0, 7, &desc, &handles[0], &handles[1], &fl, &handles[2]);
        if (hr < 0) hr = Dx11.D3D11CreateDeviceAndSwapChain(0, 5, 0, 0, 0, 0, 7, &desc, &handles[0], &handles[1], &fl, &handles[2]);
        if (hr < 0) { Console.Error.WriteLine($"swapchain hr=0x{hr:x}"); return 1; }
        nint sc = handles[0], dev = handles[1], ctx = handles[2];

        var posted = new List<HudCommand>();
        var sounds = new List<string>();
        var openedPages = new List<string>();
        var trainingCommands = new List<TrainingCommand>();
        var overlay = new SurvivorOverlay(() => _hud, () => _town, posted.Add, iconDir, playUiSound: sounds.Add, onTrainingCommand: trainingCommands.Add) { DeveloperTools = true, OpenPage = openedPages.Add };
        var render = typeof(SurvivorOverlay).GetMethod("Render", Any)!;
        void Set(string field, object? value) => typeof(SurvivorOverlay).GetField(field, Any)!.SetValue(overlay, value);

        var back = Dx11.SwapChainGetBuffer(sc, 0);
        void Frame(byte[]? bg)
        {
            var px = bg ?? Fallback();
            fixed (byte* p = px) ((delegate* unmanaged<nint, nint, uint, nint, nint, uint, uint, void>)V(ctx, 48))(ctx, back, 0, 0, (nint)p, (uint)W * 4, 0);
            render.Invoke(overlay, [sc]);
            // Native sprites stream in on a background task; re-render until the requested ones have arrived (max ~1.5 s).
            if (typeof(SurvivorOverlay).GetField("_ui", Any)?.GetValue(overlay) is NativeUiKit kit && kit.Available)
                for (int i = 0, last = -1; i < 50 && kit.PendingCount > 0 && kit.PendingCount != last; i++)
                {
                    last = kit.PendingCount;
                    Thread.Sleep(30);
                    fixed (byte* p = px) ((delegate* unmanaged<nint, nint, uint, nint, nint, uint, uint, void>)V(ctx, 48))(ctx, back, 0, 0, (nint)p, (uint)W * 4, 0);
                    render.Invoke(overlay, [sc]);
                }
        }
        byte[] ReadBack(string name)
        {
            var td = new Dx11.D3D11_TEXTURE2D_DESC
            {
                Width = (uint)W, Height = (uint)H, MipLevels = 1, ArraySize = 1, Format = Dx11.DXGI_FORMAT_R8G8B8A8_UNORM,
                SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1 }, Usage = 3, BindFlags = 0, CPUAccessFlags = 0x20000,
            };
            if (!overlay.IsAvailable) throw new InvalidOperationException($"No usable overlay frame for {name}.");
            var rgb = new byte[W * H * 3];
            nint staging = 0;
            if (Dx11.DeviceCreateTexture2D(dev, &td, null, &staging) < 0 || staging == 0)
                throw new InvalidOperationException($"Cannot allocate staging texture for {name}.");
            var mappedOk = false;
            try
            {
                ((delegate* unmanaged<nint, nint, nint, void>)V(ctx, 47))(ctx, staging, back);
                Dx11.D3D11_MAPPED_SUBRESOURCE mapped;
                mappedOk = Dx11.CtxMap(ctx, staging, 0, 1, 0, &mapped) >= 0;
                if (!mappedOk || mapped.pData == 0 || mapped.RowPitch < W * 4)
                    throw new InvalidOperationException($"Cannot read staging texture for {name}.");
                for (int y = 0; y < H; y++)
                {
                    var row = (byte*)mapped.pData + y * (long)mapped.RowPitch;
                    for (int x = 0; x < W; x++)
                    {
                        rgb[(y * W + x) * 3] = row[x * 4];
                        rgb[(y * W + x) * 3 + 1] = row[x * 4 + 1];
                        rgb[(y * W + x) * 3 + 2] = row[x * 4 + 2];
                    }
                }
            }
            finally
            {
                if (mappedOk) Dx11.CtxUnmap(ctx, staging, 0);
                Dx11.Release(staging);
            }
            return rgb;
        }
        void Capture(string name)
        {
            var rgb = ReadBack(name);
            WritePng(Path.Combine(outDir, name + ".png"), rgb);
            Console.WriteLine("wrote " + name);
        }
        if (Enum.TryParse<RevealIntensity>(Environment.GetEnvironmentVariable("UIPREVIEW_REVEAL"), true, out var chosen)) RollRevealPlan.Selected = chosen;
        const string sequencePrefix = "rolan-sequence:";
        if (filter.StartsWith(sequencePrefix, StringComparison.OrdinalIgnoreCase))
        {
            var intensity = Enum.Parse<RevealIntensity>(filter[sequencePrefix.Length..], ignoreCase: true);
            var log = new List<string>();
            foreach (bool substats in new[] { false, true })
                foreach (var tier in Enum.GetValues<RolanTier>())
                    if (!substats || tier is RolanTier.B or RolanTier.SPlusPlus)
                    {
                        RollSequence(intensity, tier, substats, false, log);
                        if (!substats) RollSequence(intensity, tier, substats, true, log);
                    }
            File.WriteAllLines(Path.Combine(outDir, $"{intensity}.tsv".ToLowerInvariant()), log);
            return 0;
        }
        if (filter.StartsWith("moments", StringComparison.OrdinalIgnoreCase))
        {
            new Moments(outDir, W, H, (hud, town) => { _hud = hud; _town = town; Frame(town ? townBg : combatBg); }, ReadBack,
                (field, value) =>
                {
                    if (typeof(SurvivorOverlay).GetProperty(field, Any) is { } property) property.SetValue(overlay, value);
                    else if (field == "_hubTab") Set(field, Enum.Parse(typeof(SurvivorOverlay).GetNestedType("TownHubTab", Any)!, (string)value));
                    else Set(field, value);
                },
                (method, arguments) => typeof(SurvivorOverlay).GetMethod(method, Any)!.Invoke(overlay, arguments),
                sounds, projectRoot, filter.Length > 8 ? filter[8..] : "").Run();
            return 0;
        }
        // Scene filter "update-clip" renders three loops of the F4 update notice.
        if (filter == "update-clip")
        {
            _hud = Scenes.TownHubWithUpdate(projectRoot);
            _town = true;
            for (int i = 0; i < 4; i++) { Set("_animTime", 0f); Frame(townBg); }
            var info = new System.Diagnostics.ProcessStartInfo(Environment.GetEnvironmentVariable("FFMPEG") ?? "ffmpeg",
                $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {W}x{H} -r 60 -i - -c:v libx264 -preset veryfast -crf 14 -pix_fmt yuv420p -movflags +faststart \"{Path.Combine(outDir, "update_notice.mp4")}\"")
                { RedirectStandardInput = true, UseShellExecute = false };
            using var encoder = System.Diagnostics.Process.Start(info)!;
            for (int f = 0; f < 360; f++)
            {
                Set("_animTime", f / 60f);
                Frame(townBg);
                encoder.StandardInput.BaseStream.Write(ReadBack("update_notice"));
            }
            encoder.StandardInput.Close();
            encoder.WaitForExit();
            return encoder.ExitCode;
        }
        // One roll at an exact 60 fps, driven by the same clock and plan the game uses.
        void RollSequence(RevealIntensity intensity, RolanTier tier, bool substats, bool skip, List<string> log)
        {
            string name = $"{intensity}_{(substats ? "substats" : "augment")}_{tier}{(skip ? "_skip" : "")}".ToLowerInvariant();
            var plan = RollRevealPlan.For(tier, intensity);
            var shop = SurvivorOverlay.BuildRollPreview(900 + (int)tier * 2 + (substats ? 1 : 0), tier, substats);
            var clock = new RollRevealClock();
            var hud = Scenes.RolanShop(true);
            var start = new System.Diagnostics.ProcessStartInfo(Environment.GetEnvironmentVariable("FFMPEG") ?? "ffmpeg",
                $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {W}x{H} -r 60 -i - -c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv420p \"{Path.Combine(outDir, name + ".mp4")}\"")
                { RedirectStandardInput = true, UseShellExecute = false };
            using var ffmpeg = System.Diagnostics.Process.Start(start)!;
            float after = 0;
            void Show(float now)
            {
                _hud = hud with { ActiveRolanShop = shop with { ShopRollRevealProgress = clock.Progress, ShopRollReveal = clock.Plan } };
                overlay.PreviewForgePostRevealSeconds = after;
                Set("_animTime", now);
                Frame(combatBg);
            }
            clock.Start(plan);
            for (int i = 0; i < 3; i++) Show(0); // latch the shop and stream its sprites in
            // A skip clip clicks again after 0.05 s, then runs until two more clicks could start the next roll.
            int frames = skip ? (int)((0.05f + plan.Impact - plan.SkipTo + RollRevealPlan.ChoiceGuard + 0.2f) * 60) : (int)MathF.Ceiling((plan.Impact + 1.1f) * 60);
            for (int f = 0; f < frames; f++)
            {
                if (f > 0) after += (float)clock.Advance(1 / 60d);
                if (skip && f == 3) clock.Skip();
                while (clock.TryTakeCue(out var cue)) log.Add(FormattableString.Invariant($"{name}\tcue\t{f / 60f:0.000}\t{cue}"));
                Show(f / 60f);
                ffmpeg.StandardInput.BaseStream.Write(ReadBack(name));
            }
            ffmpeg.StandardInput.Close();
            ffmpeg.WaitForExit();
            if (ffmpeg.ExitCode != 0) throw new InvalidOperationException("ffmpeg failed for " + name);
            log.Add(FormattableString.Invariant($"{name}\timpact\t{plan.Impact:0.000}\tunlock {plan.UnlockAt:0.000}"));
            overlay.PreviewForgePostRevealSeconds = null;
            Console.WriteLine($"wrote {name} ({frames} frames)");
        }
        var texts = new List<string>();
        int difficultyTextFailures = 0;
        void Scene(string name, HudState hud, bool town, byte[]? bg, Action? settle = null)
        {
            if (filter == "upgrade-review")
            {
                if (!(name.StartsWith("briefing_forge") || name.StartsWith("rolan_bloom") || name.StartsWith("rolan_ex_ascension") || name.StartsWith("hub_unlocks")
                    || name is "hud_unlock_toast" or "hub_legacy_locked" or "rolan_shop_reveal")) return;
            }
            else if (filter == "shop-review")
            {
                if (!(name.StartsWith("rolan_", StringComparison.Ordinal) || name.StartsWith("hub_rolan", StringComparison.Ordinal)
                    || name.StartsWith("historiath_shop", StringComparison.Ordinal) || name.StartsWith("siero_shop", StringComparison.Ordinal))) return;
            }
            else if (filter.Length > 0 && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) return;
            _hud = hud; _town = town;
            Frame(bg);               // first frame latches the offer/ceremony id
            settle?.Invoke();
            for (int i = 0; i < 3; i++) Frame(bg);
            if (Environment.GetEnvironmentVariable("UIPREVIEW_TIME") is { Length: > 0 })
            {
                // CPU cost of building and submitting one overlay frame, without the backdrop upload.
                var ms = new double[600];
                for (int i = 0; i < ms.Length; i++)
                {
                    long from = System.Diagnostics.Stopwatch.GetTimestamp();
                    render.Invoke(overlay, [sc]);
                    ms[i] = System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
                }
                Array.Sort(ms);
                Console.WriteLine($"{name}: median {ms[300]:0.000} ms, 95% {ms[570]:0.000} ms, 99% {ms[594]:0.000} ms");
                return;
            }
            texts.Clear();
            SurvivorOverlay.PreviewText = (size, at, box, clip, color, value) =>
                texts.Add(FormattableString.Invariant($"{name}\t{size:0.00}\t{at.X:0.0}\t{at.Y:0.0}\t{box.X:0.0}\t{box.Y:0.0}\t{clip.X:0}\t{clip.Y:0}\t{clip.Z:0}\t{clip.W:0}\t{color:x8}\t{value.Replace('\t', ' ').Replace('\n', ' ')}"));
            Frame(bg);
            SurvivorOverlay.PreviewText = null;
            // Frame may render several times while sprites arrive; the last pass is what the picture shows.
            File.WriteAllLines(Path.Combine(outDir, name + ".text.tsv"), texts);
            Capture(name);
            if (name is "payout_victory_none" or "payout_victory_queued" or "payout_victory_unsaved"
                && (Read("_victoryClaimRect") is not System.Numerics.Vector4 claim || claim.Z <= claim.X || claim.W <= claim.Y))
                throw new InvalidOperationException($"Missing Victory Continue target with {hud.Payout} at {W}x{H}.");
            var bounds = overlay.PreviewShopClockBounds;
            bool timed = hud.ActiveRuneShop?.ShopSessionTotalSeconds > 0 || hud.ActiveMasteryShop?.ShopSessionTotalSeconds > 0
                || hud.ActiveRolanShop?.ShopSessionTotalSeconds > 0;
            if (name == "siero_shop_sandbox_unlimited" && bounds.Z > bounds.X)
                throw new InvalidOperationException("The unlimited sandbox displayed a session clock.");
            if (timed)
            {
                if (!(bounds.Z > bounds.X && bounds.W > bounds.Y))
                    throw new InvalidOperationException($"No visible session clock in {name} at {W}x{H}.");
                var wallet = overlay.PreviewShopWalletBounds;
                float titleGap = bounds.X - overlay.PreviewShopTitleRight;
                float walletGap = wallet.X - bounds.Z;
                bool sharedRow = bounds.Y < wallet.W && wallet.Y < bounds.W;
                if (bounds.X < 0f || bounds.Z > W || bounds.Y < 0f || bounds.W > H ||
                    sharedRow && (titleGap < 0f || walletGap < -0.5f))
                    throw new InvalidOperationException($"Overlapping shop header in {name} at {W}x{H}.");
                Console.WriteLine($"CLOCK_GEOMETRY {W}x{H} {name}: title-gap={titleGap:F1} wallet-gap={walletGap:F1} shared-row={sharedRow}");
            }
        }

        // Prime ImGui/renderer once.
        _hud = Scenes.Combat(early: true); Frame(combatBg);

        (float X, float Y, float Width)? NavText(string scene, string value)
        {
            float scale = Math.Clamp(Math.Min(W / 1920f, H / 1080f), 0.55f, 2f);
            foreach (var line in texts)
            {
                var f = line.Split('\t');
                if (f.Length < 12 || f[0] != scene || f[11] != value) continue;
                if (!float.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) ||
                    !float.TryParse(f[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y) ||
                    !float.TryParse(f[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float width)) continue;
                if (y < 100f * scale || y > 165f * scale) continue;
                return (x, y, width);
            }
            return null;
        }
        bool NavBadgeClearsLabel(string scene, string count)
        {
            var label = NavText(scene, "Unlocks");
            var badge = NavText(scene, count);
            return label is { } l && badge is { } b && b.X >= l.X + l.Width - 0.01f && b.X + b.Width <= W;
        }

        // Button labels are struck twice (TextBold), so one button records its label two times.
        int UnlockButtons() => texts.Count(t => t.EndsWith("\tUNLOCK", StringComparison.Ordinal)) / 2;

        Scene("hud_early", Scenes.Combat(early: true), false, combatBg);
        Scene("hud_late_boss", Scenes.Combat(early: false), false, combatBg);
        var sampleRewards = new RewardHudState(
            FeverMeter: 100f, FeverActive: true, FeverRemainingSeconds: 11.4f,
            Dry3: 6, Hard3: 11, Dry5: 14, Hard5: 24,
            Nominal3Pct: 12.0f, Current3Pct: 26.4f, Nominal5Pct: 4.0f, Current5Pct: 9.8f,
            FinaleActive: false, MimicPresent: true, MimicRemainingSeconds: 13.6f, MimicCutInId: 1,
            MimicsSlain: 2, SupplyVaults: 3, VaultKillProgress: 640, VaultKillTarget: 1120);
        var unlocked = UnlockCatalog.All.Single(e => e.Id == "atk_proto_bahamut");
        Scene("hud_unlock_toast", Scenes.Combat(false) with
        {
            UnlockToast = new(42, unlocked.Title, unlocked.RewardLabel, unlocked.ConditionText, unlocked.IconKey, UnlockToastKind.Claimed)
        }, false, combatBg, () => Set("_unlockAge", 0.55f));
        Set("_shownUnlock", null!);
        Scene("hud_fever_mimic", Scenes.Combat(early: false) with { Rewards = sampleRewards, SierokartePresent = true, SierokarteRemainingSeconds = 22f }, false, combatBg);
        var allEventsRewards = sampleRewards with
        {
            FeverMeter = 100f, FeverActive = true, FeverRemainingSeconds = 11.4f,
            Dry3 = RewardOdds.HardPity3, Dry5 = RewardOdds.HardPity5,
            FinaleActive = true, MimicPresent = true, MimicRemainingSeconds = 13.6f,
            WagerAltarPresent = true, WagerAltarRemainingSeconds = 15.4f
        };
        Scene("hud_all_events_pity_max", Scenes.Combat(early: false) with
        {
            Banner = "",
            Rewards = allEventsRewards,
            SierokartePresent = true, SierokarteRemainingSeconds = 22f,
            HistoriathPresent = true, HistoriathRemainingSeconds = 18f
        }, false, combatBg);
        Scene("briefing_rewards", Scenes.Combat(early: false) with { BriefingOpen = true, Banner = "", Rewards = sampleRewards }, false, combatBg);
        var fakeout5 = Scenes.Treasure(5).ActiveTreasure! with { VisualShellTier = 3, IsFakeout = true, FakeoutCrackSeconds = TreasureRevealTiming.FakeoutCrackSecondsFor(5) };
        Scene("treasure_fakeout_crack", Scenes.Treasure(5) with { ActiveTreasure = fakeout5 }, false, combatBg, () => Set("_treasureAnimElapsed", fakeout5.FakeoutCrackSeconds + 0.08f));
        Scene("victory_summary", Scenes.Combat(early: false) with
        {
            Status = "Survived",
            VictorySummary = new RunHighlightSummary(
                Rank: "SS", TotalGold: 18_420, PreviousBestGold: 16_250, IsNewBestGold: true,
                PeakHit: 28_450_000, BiggestChestGold: 980, MimicsSlain: 3, SupplyVaults: 5,
                FeversTriggered: 7, ChestsOpened: 24, TripleChests: 4, MegaChests: 2)
        }, false, combatBg, () => Set("_victoryAnimElapsed", 2.5f));
        Scene("victory_summary_mid", Scenes.Combat(early: false) with
        {
            Status = "Survived",
            VictorySummary = new RunHighlightSummary(
                Rank: "SSS", TotalGold: 20_864, PreviousBestGold: 18_420, IsNewBestGold: true,
                PeakHit: 13_595_342, BiggestChestGold: 760, MimicsSlain: 3, SupplyVaults: 7,
                FeversTriggered: 16, ChestsOpened: 47, TripleChests: 8, MegaChests: 2,
                WagerNetGold: -156, WagerWins: 0, WagerPushes: 0, WagerBusts: 1)
        }, false, combatBg, () => Set("_victoryAnimElapsed", 0.62f));
        Scene("victory_summary_wager", Scenes.Combat(early: false) with
        {
            Status = "Survived",
            VictorySummary = new RunHighlightSummary(
                Rank: "SSS", TotalGold: 21_640, PreviousBestGold: 18_420, IsNewBestGold: true,
                PeakHit: 42_180_000, BiggestChestGold: 1_120, MimicsSlain: 4, SupplyVaults: 6,
                FeversTriggered: 8, ChestsOpened: 27, TripleChests: 5, MegaChests: 3,
                WagerNetGold: 384, WagerWins: 2, WagerPushes: 0, WagerBusts: 1)
        }, false, combatBg, () => Set("_victoryAnimElapsed", 2.5f));
        Scene("victory_summary_hyper", Scenes.Combat(early: false) with
        {
            Status = "Survived", HyperMode = true,
            VictorySummary = new RunHighlightSummary(
                Rank: "S", TotalGold: 13_420, PreviousBestGold: 21_640, IsNewBestGold: false,
                PeakHit: 12_850_000, BiggestChestGold: 640, MimicsSlain: 2, SupplyVaults: 4,
                FeversTriggered: 6, ChestsOpened: 20, TripleChests: 3, MegaChests: 1, Hyper: true)
        }, false, combatBg, () => Set("_victoryAnimElapsed", 2.5f));
        Scene("victory_summary_rank_s", Scenes.Combat(early: false) with
        {
            Status = "Survived",
            VictorySummary = new RunHighlightSummary(
                Rank: "S", TotalGold: 13_420, PreviousBestGold: 21_640, IsNewBestGold: false,
                PeakHit: 12_850_000, BiggestChestGold: 640, MimicsSlain: 2, SupplyVaults: 4,
                FeversTriggered: 6, ChestsOpened: 20, TripleChests: 3, MegaChests: 1,
                WagerNetGold: 0, WagerWins: 1, WagerPushes: 1, WagerBusts: 1)
        }, false, combatBg, () => Set("_victoryAnimElapsed", 2.5f));
        Scene("victory_summary_rank_c", Scenes.Combat(early: false) with
        {
            Status = "Survived",
            VictorySummary = new RunHighlightSummary(
                Rank: "C", TotalGold: 3_420, PreviousBestGold: 21_640, IsNewBestGold: false,
                PeakHit: 412_000, BiggestChestGold: 150, MimicsSlain: 0, SupplyVaults: 0,
                FeversTriggered: 1, ChestsOpened: 6, TripleChests: 0, MegaChests: 0,
                WagerNetGold: -1_200, WagerWins: 0, WagerPushes: 1, WagerBusts: 3)
        }, false, combatBg, () => Set("_victoryAnimElapsed", 2.5f));
        var sampleWagerWin = new WagerCeremony(
            CeremonyId: 101, AltarId: 1, Outcome: WagerResultKind.Win, Stake: 192, Payout: 384, NetGold: 192,
            GoldBefore: 6_420, GoldAfter: 6_612, SpawnCursedWave: false, CursedWaveSeconds: 20, CursedWaveExtraMobs: 6,
            CelebrationKind: 1, VisualSeed: 1017);
        var sampleWagerPush = new WagerCeremony(
            CeremonyId: 102, AltarId: 2, Outcome: WagerResultKind.Push, Stake: 192, Payout: 192, NetGold: 0,
            GoldBefore: 6_420, GoldAfter: 6_420, SpawnCursedWave: false, CursedWaveSeconds: 20, CursedWaveExtraMobs: 6,
            CelebrationKind: 0, VisualSeed: 2029);
        var sampleWagerBust = new WagerCeremony(
            CeremonyId: 103, AltarId: 3, Outcome: WagerResultKind.Bust, Stake: 192, Payout: 0, NetGold: -192,
            GoldBefore: 6_420, GoldAfter: 6_228, SpawnCursedWave: true, CursedWaveSeconds: 20, CursedWaveExtraMobs: 6,
            CelebrationKind: 0, VisualSeed: 3037);
        Scene("wager_ceremony_spin", Scenes.Combat(early: false) with { Banner = "", ActiveWagerCeremony = sampleWagerWin }, false, combatBg,
            () => Set("_wagerCeremonyAnimElapsed", 1.10f));
        Scene("wager_ceremony_win", Scenes.Combat(early: false) with { Banner = "", ActiveWagerCeremony = sampleWagerWin }, false, combatBg,
            () => Set("_wagerCeremonyAnimElapsed", 3.55f));
        Scene("wager_ceremony_push", Scenes.Combat(early: false) with { Banner = "", ActiveWagerCeremony = sampleWagerPush }, false, combatBg,
            () => Set("_wagerCeremonyAnimElapsed", 3.55f));
        Scene("wager_ceremony_bust", Scenes.Combat(early: false) with { Banner = "", ActiveWagerCeremony = sampleWagerBust }, false, combatBg,
            () => Set("_wagerCeremonyAnimElapsed", 3.55f));
        overlay.AnimDebugOpen = true;
        Scene("anim_debug_dock", Scenes.Combat(early: false) with { Banner = "" }, false, combatBg);
        typeof(SurvivorOverlay).GetMethod("LaunchWagerCeremonyPreview", Any)!.Invoke(overlay, [WagerResultKind.Win]);
        Scene("anim_debug_preview_win", Scenes.Combat(early: false) with { Banner = "" }, false, combatBg,
            () => Set("_wagerCeremonyAnimElapsed", 2.65f));
        typeof(SurvivorOverlay).GetMethod("LaunchRollPreview", Any)!.Invoke(overlay, [RolanTier.SPlus, 0]);
        Scene("anim_debug_preview_roll", Scenes.Combat(early: false) with { Banner = "" }, false, combatBg);
        overlay.AnimDebugOpen = false;
        Scene("wager_altar", Scenes.Combat(early: false) with
        {
            Banner = "",
            ActiveWager = new WagerModalState(
                AltarId: 1, Stake: 192, CurrentRunGold: 6_420,
                WinChancePct: WagerSystem.WinChancePct, PushChancePct: WagerSystem.PushChancePct, BustChancePct: WagerSystem.BustChancePct,
                ExpectedMultiplier: WagerSystem.ExpectedMultiplier,
                CursedWaveSeconds: WagerSystem.CursedWaveDurationTicks / RunDirector.TicksPerSecond,
                CursedWaveExtraMobs: WagerSystem.CursedWaveExtraMobs,
                OpenGuardSeconds: WagerSystem.OpenGuardSeconds)
        }, false, combatBg, () => Set("_wagerAnimElapsed", 1.0f));
        Scene("wager_altar_low_gold", Scenes.Combat(early: false) with
        {
            Banner = "",
            ActiveWager = new WagerModalState(
                AltarId: 2, Stake: 0, CurrentRunGold: 12,
                WinChancePct: WagerSystem.WinChancePct, PushChancePct: WagerSystem.PushChancePct, BustChancePct: WagerSystem.BustChancePct,
                ExpectedMultiplier: WagerSystem.ExpectedMultiplier,
                CursedWaveSeconds: WagerSystem.CursedWaveDurationTicks / RunDirector.TicksPerSecond,
                CursedWaveExtraMobs: WagerSystem.CursedWaveExtraMobs,
                OpenGuardSeconds: WagerSystem.OpenGuardSeconds)
        }, false, combatBg, () => Set("_wagerAnimElapsed", 1.0f));
        Scene("wager_altar_guarding", Scenes.Combat(early: false) with
        {
            Banner = "",
            ActiveWager = new WagerModalState(
                AltarId: 3, Stake: 192, CurrentRunGold: 6_420,
                WinChancePct: WagerSystem.WinChancePct, PushChancePct: WagerSystem.PushChancePct, BustChancePct: WagerSystem.BustChancePct,
                ExpectedMultiplier: WagerSystem.ExpectedMultiplier,
                CursedWaveSeconds: WagerSystem.CursedWaveDurationTicks / RunDirector.TicksPerSecond,
                CursedWaveExtraMobs: WagerSystem.CursedWaveExtraMobs,
                OpenGuardSeconds: WagerSystem.OpenGuardSeconds)
        }, false, combatBg, () => Set("_wagerAnimElapsed", 0.15f));
        var draftBase = Scenes.Draft();
        var foilCards = draftBase.Cards.ToArray();
        if (foilCards.Length > 0) foilCards[0] = foilCards[0] with { IsOvercharged = true };
        Scene("draft_overcharged", draftBase with { OfferId = 88, Cards = foilCards }, false, combatBg, () => Set("_offerAnimElapsed", 5f));
        Set("_diagnosticsOpen", true);
        Scene("hud_diagnostics", Scenes.Combat(early: false), false, combatBg);
        Set("_diagnosticsOpen", false);
        Scene("draft_three", Scenes.Draft(), false, combatBg, () => Set("_offerAnimElapsed", 5f));
        Scene("draft_reveal_mid", Scenes.Draft() with { OfferId = 99 }, false, combatBg, () => Set("_offerAnimElapsed", 0.30f));
        Scene("draft_bounty", Scenes.Bounty(), false, combatBg, () => Set("_offerAnimElapsed", 5f));
        var bountyCards = Scenes.Bounty().Cards.ToArray();
        if (bountyCards.Length > 0) bountyCards[0] = bountyCards[0] with { IsOvercharged = true };
        Scene("draft_overcharged_bounty", Scenes.Bounty() with { OfferId = 89, Cards = bountyCards }, false, combatBg, () => Set("_offerAnimElapsed", 5f));
        Scene("draft_union_unhovered", Scenes.DraftUnion(), false, combatBg, () =>
        {
            Set("_offerAnimElapsed", 5f);
            Set("_combatHovered", -1);
            Set("_pendingCommand", null!);
        });
        Scene("draft_union_hovered", Scenes.DraftUnion() with { OfferId = 142 }, false, combatBg, () =>
        {
            Set("_offerAnimElapsed", 5f);
            Set("_pendingCommand", new HudCommand(142, HudAction.Select, 2));
        });
        Set("_pendingCommand", null!);
        Scene("draft_transcendent_unhovered", Scenes.DraftTranscendent(), false, combatBg, () =>
        {
            Set("_offerAnimElapsed", 5f);
            Set("_combatHovered", -1);
            Set("_pendingCommand", null!);
        });
        Scene("draft_transcendent_hovered", Scenes.DraftTranscendent() with { OfferId = 143 }, false, combatBg, () =>
        {
            Set("_offerAnimElapsed", 5f);
            Set("_pendingCommand", new HudCommand(143, HudAction.Select, 2));
        });
        Set("_pendingCommand", null!);
        Scene("draft_union_backs", Scenes.DraftTranscendent() with { OfferId = 144 }, false, combatBg, () =>
        {
            Set("_offerAnimElapsed", 0.30f);
            Set("_combatHovered", -1);
        });
        Scene("hud_union_slots", Scenes.CombatUnionHud(), false, combatBg);
        var briefing = Scenes.ForgeBriefing() with { Rewards = sampleRewards };
        Scene("briefing_forge_summary", briefing, false, combatBg);
        Scene("briefing_forge_transcendent", briefing, false, combatBg, () => overlay.PreviewBriefingHoverKey = "atk:5");
        Scene("briefing_forge_passive", briefing, false, combatBg, () => overlay.PreviewBriefingHoverKey = "pas:2");
        Scene("briefing_forge_union", Scenes.CombatUnionHud() with { BriefingOpen = true }, false, combatBg,
            () => overlay.PreviewBriefingHoverKey = "atk:0");
        overlay.PreviewBriefingHoverKey = null;
        Scene("briefing_hover_union", Scenes.CombatUnionHud() with { BriefingOpen = true }, false, combatBg, () =>
        {
            overlay.PreviewBriefingHoverKey = "atk:1";
            Set("_briefingMousePos", new System.Numerics.Vector2(420f, 180f));
        });
        overlay.PreviewBriefingHoverKey = null;
        Set("_combatHovered", -1);
        Scene("briefing", Scenes.Combat(early: false) with { BriefingOpen = true, Banner = "" }, false, combatBg);
        Scene("briefing_hover_spell", Scenes.Combat(early: false) with { BriefingOpen = true, Banner = "" }, false, combatBg, () =>
        {
            overlay.PreviewBriefingHoverKey = "atk:0";
            Set("_briefingMousePos", new System.Numerics.Vector2(360f, 180f));
        });
        Scene("briefing_hover_rune", Scenes.Combat(early: false) with { BriefingOpen = true, Banner = "" }, false, combatBg, () =>
        {
            overlay.PreviewBriefingHoverKey = "rune:0:0";
            Set("_briefingMousePos", new System.Numerics.Vector2(130f, 820f));
        });
        Scene("briefing_hover_mastery", Scenes.Combat(early: false) with { BriefingOpen = true, Banner = "" }, false, combatBg, () =>
        {
            overlay.PreviewBriefingHoverKey = "mas:0:0";
            Set("_briefingMousePos", new System.Numerics.Vector2(1020f, 820f));
        });
        overlay.PreviewBriefingHoverKey = null;
        Scene("siero_cutin", Scenes.Combat(early: false) with { Banner = "", SierokartePresent = true, SierokarteRemainingSeconds = 29f, SierokarteCutInId = 1 }, false, combatBg, () =>
        {
            Set("_lastSieroCutInId", 1);
            Set("_sieroCutInElapsed", 0.95f);
        });
        Set("_sieroCutInElapsed", 99f);
        Scene("historiath_cutin", Scenes.Combat(early: false) with { Banner = "", HistoriathPresent = true, HistoriathRemainingSeconds = 29f, HistoriathCutInId = 1 }, false, combatBg, () =>
        {
            Set("_lastHistoriathCutInId", 1);
            Set("_historiathCutInElapsed", 0.95f);
        });
        Set("_historiathCutInElapsed", 99f);
        // Boss arrival cut-in: every boss's art at rest, then the timeline of one painting, one portrait and the duo.
        HudState BossArrival(int model, int partner = 0) => Scenes.Combat(early: false) with
        {
            Banner = "", BossCutIn = new BossCutInState(model + 1, model, Encounters.BossName(model), partner,
                partner == 0 ? null : Encounters.BossName(partner), 62, 6, 13),
        };
        void BossScene(string name, int model, int partner, float at)
        {
            Scene(name, BossArrival(model, partner), false, combatBg, () =>
            {
                if (Read("_bossCutIn") is null) return;
                for (int wait = 0; wait < 200 && !overlay.PreviewBossArtReady(); wait++) Thread.Sleep(10);
                Set("_bossCutInElapsed", at);
            });
        }
        foreach (int model in Encounters.EarlyBosses.Concat(Encounters.MidBosses).Concat(Encounters.HighBosses).Concat(Encounters.EndgameBosses))
            BossScene($"boss_cutin_{model:x4}", model, model == 0x8000 ? 0x8100 : 0, 1.4f);
        foreach (var (at, tag) in new[] { (0.08f, "a_slash"), (0.20f, "b_open"), (0.32f, "c_land"), (3.08f, "d_close"), (3.24f, "e_tail") })
        {
            BossScene("boss_cutin_time_painting_" + tag, 0x0502, 0, at);
            BossScene("boss_cutin_time_portrait_" + tag, 0x8200, 0, at);
        }
        BossScene("boss_cutin_no_art", 0x7fff, 0, 1.4f);
        Set("_bossCutInElapsed", 99f);
        HudState ShopTime(HudState state, float remaining, bool grace = false)
        {
            if (state.ActiveRuneShop is { } rune) return state with { ActiveRuneShop = rune with
                { ShopSessionRemainingSeconds = remaining, ShopSessionTotalSeconds = 45f } };
            if (state.ActiveMasteryShop is { } mastery) return state with { ActiveMasteryShop = mastery with
                { ShopSessionRemainingSeconds = remaining, ShopSessionTotalSeconds = 60f } };
            if (state.ActiveRolanShop is { } forge) return state with { ActiveRolanShop = forge with
                { ShopSessionRemainingSeconds = remaining, ShopSessionTotalSeconds = 75f, ShopSessionResolutionGrace = grace } };
            throw new ArgumentException("Expected one open shop.");
        }

        void ClockVariants(string name, HudState state)
        {
            // Both candidates use the same snapshot so wallet contents, fonts and camera are comparable.
            foreach (bool atTitle in new[] { false, true })
            {
                overlay.PreviewShopClockAtTitle = atTitle;
                Scene(name + (atTitle ? "_clock_title" : "_clock_wallet"), ShopTime(state, 29f), false, combatBg);
            }
            overlay.PreviewShopClockAtTitle = false;
            Scene(name + "_warning", ShopTime(state, 15f), false, combatBg);
            Scene(name + "_critical", ShopTime(state, 5f), false, combatBg);
        }
        var rolanEx = ShopTime(Scenes.RolanShop(false), 75f);
        var rolanGoodwill = ShopTime(Scenes.RolanShop(false, goodwill: true), 75f);
        var rolanOpen = ShopTime(Scenes.RolanShop(true), 75f);
        var rolanSub = ShopTime(Scenes.RolanShop(true, comparison: 1), 75f);
        var rolanAug = ShopTime(Scenes.RolanShop(true, comparison: 2), 75f);
        Scene("rolan_cutin", Scenes.RolanArrival(), false, combatBg, () => Set("_rolanCutInElapsed", 0.95f));
        Scene("rolan_briefing", Scenes.RolanArrival() with { BriefingOpen = true }, false, combatBg);
        Scene("rolan_shop_ex", rolanEx, false, combatBg);
        ClockVariants("rolan_shop_ex", rolanEx);
        foreach (bool inlineDiff in new[] { false, true })
        {
            overlay.PreviewForgeInlineDiff = inlineDiff;
            var suffix = inlineDiff ? "_inline" : string.Empty;
            Scene("rolan_shop_substat_compare" + suffix, rolanSub, false, combatBg);
            Scene("rolan_shop_augment_compare" + suffix, rolanAug, false, combatBg);
        }
        overlay.PreviewForgeInlineDiff = false;
        Scene("rolan_shop_grace", ShopTime(rolanSub, 5f, true), false, combatBg);
        Scene("rolan_shop_reveal", rolanSub with { ActiveRolanShop = rolanSub.ActiveRolanShop! with { ShopRollRevealProgress = 0.42f } }, false, combatBg);
        foreach (var tier in Enum.GetValues<RolanTier>())
            Scene("rolan_bloom_" + tier.ToString().ToLowerInvariant(), Scenes.ForgePeak(rolanAug, tier), false, combatBg);
        overlay.PreviewForgePostRevealSeconds = 0;
        Scene("rolan_bloom_revealed", rolanAug, false, combatBg);
        overlay.PreviewForgePostRevealSeconds = 1.8f;
        Scene("rolan_bloom_ambient", rolanAug, false, combatBg);
        overlay.PreviewForgePostRevealSeconds = null;
        var exPassive = rolanOpen.ActiveRolanShop!.Passives.First(p => p.IsEx);
        int exOwnedRow = Array.FindIndex(rolanOpen.ActiveRolanShop!.Passives.Where(p => p.Owned).ToArray(), p => p.PassiveIndex == exPassive.PassiveIndex);
        var rolanExAnim = rolanOpen with { ActiveRolanShop = rolanOpen.ActiveRolanShop! with { ExPromotionsUsed = 1 } };
        overlay.PreviewForgeExBurstPassive = exPassive.PassiveIndex;
        overlay.PreviewForgeExBurstSeconds = 0.28f;
        Scene("rolan_ex_ascension_peak", rolanExAnim, false, combatBg, () => { Set("_rolanTab", 0); Set("_rolanSelected", exOwnedRow); });
        overlay.PreviewForgeExBurstSeconds = 2.0f;
        Scene("rolan_ex_ascension_ambient", rolanExAnim, false, combatBg, () => { Set("_rolanTab", 0); Set("_rolanSelected", exOwnedRow); });
        overlay.PreviewForgeExBurstPassive = null;
        overlay.PreviewForgeExBurstSeconds = null;
        Scene("rolan_shop_goodwill", rolanGoodwill, false, combatBg);
        Scene("rolan_shop_ex_details", rolanGoodwill, false, combatBg, () => Set("_details", true));
        Scene("rolan_shop_augment_compare_details", rolanAug, false, combatBg, () => Set("_details", true));
        Set("_details", false);
        Scene("rolan_shop_locked", rolanEx, false, combatBg, () => Set("_rolanTab", 1));
        Scene("rolan_shop_locks", rolanOpen, false, combatBg, () => { Set("_rolanTab", 1); Set("_rolanSelected", 4); });
        Scene("rolan_shop_substats", rolanSub, false, combatBg);
        Scene("rolan_shop_spell", rolanOpen, false, combatBg, () => { Set("_rolanTab", 2); Set("_rolanSelected", 3); });
        Scene("rolan_shop_augments", rolanAug, false, combatBg);
        Set("_vfxDebugOpen", true);
        Set("_vfxCategoryIdx", 2); // Bosses (alphabetical, all verified names)
        var allBossBanks = VfxCatalog.ByCategory("Bosses");
        int versaIdx = Array.FindIndex(allBossBanks, b => b.BankCode == "em7600");
        Set("_vfxOwnerIdx", Math.Max(0, versaIdx));
        Set("_vfxOwnerPage", Math.Max(0, versaIdx) / 6);
        Set("_vfxTierFilterIdx", 1); // Big 5k+ tier filter
        Scene("vfx_debug", Scenes.Combat(early: false) with { Banner = "" }, false, combatBg);
        // Verify F6 VFX Picker + Right-Side Docked Scouting Notepad side by side with active block selection highlight.
        var previewPad = new VfxScoutingNotepad(Path.Combine(outDir, "preview_notes.txt"));
        previewPad.TargetTagIndex = 7; // Spell: Skyfall / Bahamut's Judgment
        var versaBank = allBossBanks[Math.Max(0, versaIdx)];
        previewPad.StampVfx(versaBank, 5500, 6.5f, 0f);
        previewPad.InsertText("Huge crimson-violet beam pillar, great impact!");
        previewPad.TargetTagIndex = 11; // Rune: Explosive Counter
        previewPad.StampVfx(versaBank, 8010, 6.5f, 0f);
        previewPad.InsertText("Fast shockwave ring, super crisp for counter proc.");
        previewPad.MoveWordLeft(select: true);
        previewPad.MoveWordLeft(select: true);
        previewPad.MoveWordLeft(select: true);
        previewPad.MoveWordLeft(select: true);
        Set("_vfxNotepad", previewPad);
        Set("_vfxNotepadOpen", true);
        Set("_vfxNotepadFocused", true);
        Set("_vfxCaretBlink", 0.1f);
        Scene("vfx_debug_notepad", Scenes.Combat(early: false) with { Visible = false, Banner = "" }, false, combatBg);
        Set("_vfxNotepadOpen", false);
        Set("_vfxNotepadFocused", false);
        Set("_vfxTierFilterIdx", 0);
        // Verify Summons tab shows all newly named Relink summons cleanly.
        Set("_vfxCategoryIdx", 3); // Summons
        Set("_vfxOwnerIdx", 0);
        Set("_vfxOwnerPage", 0);
        Scene("vfx_debug_summons", Scenes.Combat(early: false) with { Visible = false, Banner = "" }, false, combatBg);
        Set("_vfxCategoryIdx", 2);
        Set("_vfxOwnerIdx", Math.Max(0, versaIdx));
        Set("_vfxOwnerPage", Math.Max(0, versaIdx) / 6);
        // Verify F6 VFX Picker also renders cleanly outside Survivors (e.g. Folca, Training vs Sir Barrold, any mission).
        Scene("vfx_debug_anywhere", Scenes.Combat(early: false) with { Visible = false, Banner = "" }, false, combatBg);
        Set("_vfxDebugOpen", false);
        Scene("treasure_x1", Scenes.Treasure(1), false, combatBg, () => Set("_treasureAnimElapsed", 9f));
        Scene("treasure_x5", Scenes.Treasure(5), false, combatBg, () => Set("_treasureAnimElapsed", 12f));
        Scene("treasure_x3_burst", Scenes.Treasure(3), false, combatBg, () => Set("_treasureAnimElapsed", 1.25f));
        // Chest sequence: closed and trembling before the lid pops, then the x5 lid mid-spring with the burst ring.
        Scene("treasure_x1_closed", Scenes.Treasure(1), false, combatBg, () => Set("_treasureAnimElapsed", TreasureRevealTiming.BurstStart(1) * 0.8f));
        Scene("treasure_x5_pop", Scenes.Treasure(5), false, combatBg, () => Set("_treasureAnimElapsed", TreasureRevealTiming.BurstStart(5) + 0.12f));
        var shop = Scenes.Shop(projectRoot) with { UnlockToast = null };
        var hubTabEnum = typeof(SurvivorOverlay).GetNestedType("TownHubTab", Any)!;
        object HubTab(string name) => Enum.Parse(hubTabEnum, name);
        var payoutVictory = Scenes.Combat(early: false) with
        {
            Status = "Survived",
            Banner = "",
            VictorySummary = new RunHighlightSummary("SSS", 18_420, 16_250, true, 980, 1_120, 4, 7, 16, 47, 7, 2)
        };
        var payoutTerminal = Scenes.Combat(early: false) with { Status = "Defeated", Banner = "" };
        foreach (var payout in new[] { EarnedGoldPayoutState.None, EarnedGoldPayoutState.Queued, EarnedGoldPayoutState.Unsaved })
        {
            var suffix = payout.ToString().ToLowerInvariant();
            Scene($"payout_victory_{suffix}", payoutVictory with { Payout = payout }, false, combatBg,
                () => Set("_victoryAnimElapsed", 2.5f));
            Scene($"payout_terminal_{suffix}", payoutTerminal with { Payout = payout }, false, combatBg);
            Scene($"payout_f4_{suffix}", shop with { Payout = payout }, true, townBg, () => Set("_hubTab", HubTab("Overview")));
        }
        Scene("payout_victory_enter_unsaved", payoutVictory with { Payout = EarnedGoldPayoutState.Unsaved }, false, combatBg,
            () => Set("_victoryAnimElapsed", -1f));

        Scene("hub_overview", shop, true, townBg, () => Set("_hubTab", HubTab("Overview")));
        Scene("hub_overview_update", Scenes.TownHubWithUpdate(projectRoot), true, townBg, () => Set("_hubTab", HubTab("Overview")));
        Scene("hub_overview_update_focus", Scenes.TownHubWithUpdate(projectRoot), true, townBg, () => { Set("_hubTab", HubTab("Overview")); Set("_hubQuickFocus", -1); });
        Set("_hubQuickFocus", 0);
        Scene("hub_overview_update_no_page", Scenes.TownHubWithUpdate(projectRoot) with { AvailableUpdatePage = null }, true, townBg, () => Set("_hubTab", HubTab("Overview")));
        Scene("hub_overview_trophies", shop with
        {
            CompletedRuns = 14,
            Trophies = new TrophySummary(
                CompletedRuns: 14, TotalBossesDefeated: 1_240, TotalMimicKills: 31,
                BestRunGold: 1_234_567, BestWagerWin: 384,
                Dry3: 6, Hard3: RewardOdds.HardPity3, Dry5: 14, Hard5: RewardOdds.HardPity5)
        }, true, townBg, () => Set("_hubTab", HubTab("Overview")));
        Scene("difficulty_select_standard_locked", Scenes.DifficultySelect(0, -1, QuestDifficulty.Standard), true, townBg);
        Scene("difficulty_select_mystery_hover", Scenes.DifficultySelect(0, -1, QuestDifficulty.Insanity), true, townBg, () =>
        {
            Set("_diffSelected", 2);
            Set("_diffHovered", 2);
        });
        if (filter.Length == 0 || "difficulty_select_mystery_hover".Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            bool lockedHidesModifiers = !texts.Any(t =>
                t.Contains("Enemy HP") || t.Contains("Enemy Damage") || t.Contains("Enemy Hostility") ||
                t.Contains("Quest Rewards") || t.Contains("Sierokarte") || t.Contains("Historiath") || t.Contains("Rolan") ||
                t.Contains("3.00x") || t.Contains("2.25x") || t.Contains("Attack Rate"));
            bool lockedShowsMystery = texts.Count(t => t.EndsWith("\t???", StringComparison.Ordinal)) >= 2;
            bool unlockedCardStillShowsStats = texts.Any(t => t.Contains("HP 1x") || t.Contains("HP 1.00x"));
            Console.WriteLine($"{(lockedHidesModifiers && lockedShowsMystery && unlockedCardStillShowsStats ? "PASS" : "FAIL")} difficulty locked panel hides modifiers and shows ???");
            if (!(lockedHidesModifiers && lockedShowsMystery && unlockedCardStillShowsStats)) difficultyTextFailures++;
        }
        foreach (var tier in new[] { QuestDifficulty.Standard, QuestDifficulty.Ultimate })
        {
            var hyperPick = Scenes.DifficultySelect(3, 3, tier);
            Scene($"difficulty_select_hyper_{tier.ToString().ToLowerInvariant()}",
                hyperPick with { ActiveDifficultySelect = hyperPick.ActiveDifficultySelect! with { HyperSelected = true } }, true, townBg);
        }
        foreach (var tier in new[] { QuestDifficulty.Standard, QuestDifficulty.Insanity })
            Scene($"hud_hyper_{tier.ToString().ToLowerInvariant()}", Scenes.Combat(early: false) with
            {
                Banner = "", HyperMode = true, ActiveDifficulty = tier, DurationSeconds = 900, ActiveSeconds = 400, BossIntervalSeconds = 120, MerchantStaySeconds = 20,
            }, false, combatBg);
        Scene("difficulty_select_ultimate_unlocked", Scenes.DifficultySelect(3, 3, QuestDifficulty.Ultimate), true, townBg);
        Scene("shop", shop, true, townBg, () => { Set("_hubTab", HubTab("LegacyShop")); Set("_selected", 0); });
        Scene("shop_selected", shop with { OfferId = shop.OfferId }, true, townBg, () => { Set("_hubTab", HubTab("LegacyShop")); Set("_selected", 11); });
        string[] unlockSatisfied =
        [
            "atk_skyfall", "atk_phantom_flurry", "atk_primal_call", "atk_world_sphere", "atk_gatekeeper_spin",
            "atk_prism_fracture", "pas_duplicator", "pas_skybound", "enc_historiath", "enc_rolan"
        ];
        var unlockHub = Scenes.UnlockHub(projectRoot, claimed: unlockSatisfied);
        int lockedIndex = Array.FindIndex(unlockHub.ShopEntries!, e => e.Locked);
        Scene("hub_legacy_locked", unlockHub, true, townBg, () =>
        {
            Set("_hubTab", HubTab("LegacyShop")); Set("_selected", lockedIndex); Set("_shopScroll", 0);
        });
        Scene("hub_unlocks", unlockHub, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 9); Set("_unlockScroll", 0);
            Set("_unlockClaimHovered", -1); Set("_unlockDetailClaimHovered", false);
        });
        bool unlockZeroNoButton = filter.Length != 0 || !texts.Any(t => t.EndsWith("\tUNLOCK", StringComparison.Ordinal));
        var legacy = UnlockCatalog.All.Single(e => e.Id == "leg_advanced_shop");
        Scene("hub_unlocks_earned", shop with
        {
            UnlockToast = new(43, legacy.Title, legacy.RewardLabel, legacy.ConditionText, legacy.IconKey, UnlockToastKind.Claimed)
        }, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 5); Set("_unlockSelected", 0); Set("_unlockAge", 1f);
        });
        Scene("hub_unlocks_filtered", unlockHub, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 3); Set("_unlockSelected", 1);
        });
        var unlockOne = Scenes.UnlockHub(projectRoot,
            claimed: unlockSatisfied.Where(id => id != "atk_gatekeeper_spin").ToArray(),
            claimable: ["atk_gatekeeper_spin"]);
        Scene("hub_unlocks_one_claimable", unlockOne, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 4); Set("_unlockScroll", 0);
            Set("_unlockClaimHovered", -1); Set("_unlockDetailClaimHovered", false);
        });
        bool unlockOneBadgeClear = filter.Length != 0 || NavBadgeClearsLabel("hub_unlocks_one_claimable", "1");
        bool unlockOneButtons = filter.Length != 0 || UnlockButtons() == 2;
        string[] unlockSeveralIds = ["atk_skyfall", "atk_gatekeeper_spin", "pas_duplicator", "enc_historiath"];
        var unlockSeveral = Scenes.UnlockHub(projectRoot,
            claimed: unlockSatisfied.Except(unlockSeveralIds).ToArray(),
            claimable: unlockSeveralIds);
        Scene("hub_unlocks_several_claimable", unlockSeveral, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 4); Set("_unlockScroll", 0);
            Set("_unlockClaimHovered", -1); Set("_unlockDetailClaimHovered", false);
        });
        bool unlockSeveralBadgeClear = filter.Length != 0 || NavBadgeClearsLabel("hub_unlocks_several_claimable", "4");
        bool unlockSeveralButtons = filter.Length != 0 || UnlockButtons() == 3;
        // Button states: another row's button under the mouse, the detail button under the mouse, and both held down.
        void SetButtonState(int rowHovered, bool detailHovered, int held = -1)
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 4); Set("_unlockScroll", 0);
            Set("_unlockClaimHovered", rowHovered); Set("_unlockDetailClaimHovered", detailHovered);
            SurvivorOverlay.PreviewClaimHeld = held;
        }
        int CatalogIndex(string id) => Array.FindIndex(UnlockCatalog.All, e => e.Id == id);
        int hoverRow = CatalogIndex("atk_skyfall");
        Scene("hub_unlocks_state_row_hover", unlockSeveral, true, townBg, () => SetButtonState(hoverRow, false));
        Scene("hub_unlocks_state_detail_hover", unlockSeveral, true, townBg, () => SetButtonState(-1, true));
        Scene("hub_unlocks_state_pressed", unlockSeveral, true, townBg, () => SetButtonState(-1, true, CatalogIndex("atk_gatekeeper_spin")));
        SetButtonState(-1, false);
        var unlockAllClaimed = Scenes.UnlockHub(projectRoot, claimed: UnlockCatalog.All.Select(u => u.Id).ToArray());
        Scene("hub_unlocks_claimed", unlockAllClaimed, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 9); Set("_unlockScroll", 0);
            Set("_unlockClaimHovered", -1); Set("_unlockDetailClaimHovered", false);
        });
        bool unlockClaimedNoButton = filter.Length != 0 || !texts.Any(t => t.EndsWith("\tUNLOCK", StringComparison.Ordinal));
        var unlockToastDef = UnlockCatalog.All.Single(e => e.Id == "atk_gatekeeper_spin");
        Scene("hub_unlocks_claimable_toast", unlockOne with
        {
            UnlockToast = new(44, unlockToastDef.Title, unlockToastDef.RewardLabel, unlockToastDef.ConditionText, unlockToastDef.IconKey, UnlockToastKind.Claimable)
        }, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 4); Set("_unlockAge", 1f);
        });
        Set("_unlockCategory", 0); Set("_unlockSelected", 0); Set("_unlockScroll", 0);
        var musicHub = shop with
        {
            TownName = "Seedhollow",
            StageMusic = new StageMusicState(
                ["forgotten_sky", "proto_bahamut", "seofon_tweyen", "paradise_lost"],
                "proto_bahamut",
                "Previewing Wings of Terror (2:34).",
                1,
                AudioReady: true)
        };
        Scene("hub_music", musicHub, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Music")); Set("_musicSelected", 3); Set("_musicScroll", 0);
        });
        // Navy action plates: Remove and Default Only unavailable beside two available ones.
        Scene("hub_music_button_states", musicHub with
        {
            StageMusic = musicHub.StageMusic! with { SelectedIds = [StageMusicCatalog.DefaultId], PreviewingId = null }
        }, true, townBg, () =>
        {
            Set("_hubTab", HubTab("Music")); Set("_musicSelected", 0); Set("_musicScroll", 0);
        });
        Set("_musicSelected", 0); Set("_musicScroll", 0);
        Scene("hub_exchange", shop, true, townBg, () => { Set("_hubTab", HubTab("Exchange")); Set("_exchangeCategory", 0); Set("_exchangeSearch", string.Empty); Set("_exchangeSearchFocused", false); Set("_exchangeSelected", 1); Set("_exchangeQuantity", 10); });
        Scene("hub_exchange_search", shop, true, townBg, () => { Set("_hubTab", HubTab("Exchange")); Set("_exchangeCategory", 0); Set("_exchangeSearch", "prism"); Set("_exchangeSearchFocused", true); Set("_exchangeSelected", 0); Set("_exchangeQuantity", 5); });
        Scene("hub_attacks", shop, true, townBg, () => { Set("_hubTab", HubTab("Attacks")); Set("_attackSelected", (int)UpgradeId.GatekeeperSpin); Set("_attackStage", 3); });
        Scene("hub_attacks_union", shop, true, townBg, () => { Set("_hubTab", HubTab("Attacks")); Set("_attackSelected", (int)UpgradeId.ProtoBahamut); Set("_attackStage", 5); });
        Scene("hub_attacks_transcendent", shop, true, townBg, () => { Set("_hubTab", HubTab("Attacks")); Set("_attackSelected", (int)UpgradeId.ProtoBahamut); Set("_attackStage", CodexCatalog.AttackInspectStageCount); });
        Scene("hub_attacks_evolved", shop, true, townBg, () => { Set("_hubTab", HubTab("Attacks")); Set("_attackSelected", (int)UpgradeId.GatekeeperSpin); Set("_attackStage", 6); });
        Scene("hub_passives", shop, true, townBg, () => { Set("_hubTab", HubTab("Passives")); Set("_passiveSelected", (int)UpgradeId.MartialForce - Progression.SpellCount); Set("_passiveStage", 5); });
        Scene("hub_runes", shop, true, townBg, () => { Set("_hubTab", HubTab("Runes")); Set("_runeCodexCategory", 0); Set("_runeCodexSelected", 12); Set("_runeCodexStars", 5); });
        Scene("hub_masteries", shop, true, townBg, () => { Set("_hubTab", HubTab("Masteries")); Set("_masteryCodexElement", 0); Set("_masteryCodexHeroIndex", 13); Set("_masteryCodexStyleIdx", 0); Set("_masteryCodexRank", 3); });
        Scene("hub_masteries_fediel", shop, true, townBg, () => { Set("_hubTab", HubTab("Masteries")); Set("_masteryCodexElement", 0); Set("_masteryCodexHeroIndex", 27); Set("_masteryCodexStyleIdx", 1); Set("_masteryCodexRank", 3); });
        var rolanHub = shop with { HasNativeVouchers = true, NativeVouchers = 99999 };
        void RolanCategory(int category, int index)
        {
            Set("_hubTab", HubTab("Rolan"));
            Set("_rolanCategory", category);
            Set("_rolanCodexSelected", index);
        }
        Scene("hub_rolan", rolanHub, true, townBg, () => RolanCategory(0, 7));
        Scene("hub_rolan_affixes", rolanHub, true, townBg, () => RolanCategory(1, 11));
        Scene("hub_rolan_augments", rolanHub, true, townBg, () => RolanCategory(2, 7));
        Scene("hub_rolan_details", rolanHub, true, townBg, () => { RolanCategory(0, 7); Set("_details", true); });
        Scene("hub_rolan_augments_details", rolanHub, true, townBg, () => { RolanCategory(2, 4); Set("_details", true); });
        Scene("hub_attacks_details", shop, true, townBg, () => { Set("_hubTab", HubTab("Attacks")); Set("_attackSelected", (int)UpgradeId.GatekeeperSpin); Set("_attackStage", 3); Set("_details", true); });
        Scene("hub_passives_details", shop, true, townBg, () => { Set("_hubTab", HubTab("Passives")); Set("_passiveSelected", (int)UpgradeId.MartialForce - Progression.SpellCount); Set("_passiveStage", 5); Set("_details", true); });
        Set("_details", false);
        var siero = ShopTime(Scenes.SierokarteShop(), 45f);
        Scene("siero_shop", siero, false, combatBg);
        ClockVariants("siero_shop", siero);
        Scene("siero_shop_sandbox_unlimited", Scenes.SierokarteShop(), false, combatBg);
        var sieroShop = siero.ActiveRuneShop!;
        var sieroOffers = sieroShop.Offers.ToArray();
        if (sieroOffers.Length >= 4)
        {
            sieroOffers[2] = sieroOffers[2] with { PriceRupies = (long)Math.Round(sieroOffers[2].PriceRupies * 0.75), ShelfTag = RuneShelfTag.Discount25 };
            sieroOffers[3] = sieroOffers[3] with
            {
                Name = "Mystery Sealed Sigil",
                Category = "Mystery",
                TriggerLabel = "Random Pool",
                CooldownText = "Varies",
                Description = "Holds 1 random Rune: a new one, or +1★ on one this member already has. Never a Rune that is already at 5★.",
                Effects = [],
                PriceRupies = RuneCatalog.MysterySigilFlatPrice,
                CurrentStars = 0,
                NextStars = 1,
                ShelfTag = RuneShelfTag.Mystery50,
                MysteryPoolText = "1 of 10 Runes (10% each)"
            };
        }
        Scene("siero_shop_discount_mystery", siero with { ActiveRuneShop = sieroShop with { ShopId = sieroShop.ShopId + 1, Offers = sieroOffers } }, false, combatBg, () => Set("_runeSelected", Math.Min(3, sieroOffers.Length - 1)));
        var hist = ShopTime(Scenes.HistoriathShop(), 60f);
        Scene("historiath_shop", hist, false, combatBg);
        ClockVariants("historiath_shop", hist);
        Scene("historiath_shop_limit", Scenes.HistoriathShopLimitReached(), false, combatBg);
        var trainHud = Scenes.TrainingSandbox();
        overlay.TrainingDockOpen = true;
        overlay.TrainingTab = 0;
        Scene("training_sandbox_spells", trainHud, false, combatBg);
        overlay.TrainingTab = 1;
        Scene("training_sandbox_passives", trainHud, false, combatBg);
        overlay.TrainingTab = 5;
        Scene("training_sandbox_save", trainHud, false, combatBg);
        Scene("training_sandbox_save_ask", trainHud, false, combatBg, () => overlay.PreviewTrainingAsk = TrainingCommandKind.ResetMetaProgress);
        overlay.PreviewTrainingAsk = null;
        overlay.DeveloperTools = false;
        Scene("training_sandbox_save_player", trainHud, false, combatBg);
        overlay.TrainingTab = 4;
        Scene("training_sandbox_events_player", trainHud, false, combatBg);
        overlay.DeveloperTools = true;
        overlay.TrainingTab = 2;
        Scene("training_sandbox_runes", trainHud, false, combatBg);
        overlay.TrainingTab = 3;
        Scene("training_sandbox_masteries", trainHud, false, combatBg);
        Scene("training_sandbox_masteries_vaseraga", Scenes.TrainingSandbox(HeroMasteryKit.Vaseraga), false, combatBg);
        overlay.TrainingTab = 4;
        Scene("training_sandbox_events", trainHud, false, combatBg);
        Scene("rolan_training", trainHud, false, combatBg);
        overlay.TrainingDockOpen = false;
        Console.WriteLine($"posted commands: {posted.Count}");

        // The real gate also sees keys held in other desktop apps. Model key release
        // explicitly after a closing frame, just like the held-Esc test below.
        static void ReleasePreviewKeys() => InputBlock.PumpReleaseGate(static _ => false);
        var failures = difficultyTextFailures;
        void Expect(bool ok, string what) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")} input block: {what}"); if (!ok) failures++; }
        InputBlock.Reset();
        _hud = Scenes.Draft() with { OfferId = 501 }; _town = false;
        Frame(combatBg);
        Expect(InputBlock.Blocked, "draft open blocks game input");
        _hud = Scenes.Combat(early: false); Frame(combatBg);
        ReleasePreviewKeys(); Frame(combatBg);
        Expect(!InputBlock.Blocked, "gate lifts after the draft closes with no keys held");
        _hud = Scenes.Combat(early: false) with { BriefingOpen = true }; Frame(combatBg);
        Expect(InputBlock.Blocked, "F4 briefing blocks game input");
        _hud = Scenes.Treasure(3); Frame(combatBg);
        Expect(InputBlock.Blocked, "treasure ceremony blocks game input");
        _hud = Scenes.Combat(early: false) with
        {
            ActiveWager = new WagerModalState(9, 192, 6_420, WagerSystem.WinChancePct, WagerSystem.PushChancePct,
                WagerSystem.BustChancePct, WagerSystem.ExpectedMultiplier, 20, 6, WagerSystem.OpenGuardSeconds)
        };
        Frame(combatBg);
        Set("_wagerAnimElapsed", 1.0f);
        Frame(combatBg);
        var wagerAcc = (System.Numerics.Vector4)typeof(SurvivorOverlay).GetField("_wagerAcceptRect", Any)!.GetValue(overlay)!;
        var wagerDec = (System.Numerics.Vector4)typeof(SurvivorOverlay).GetField("_wagerDeclineRect", Any)!.GetValue(overlay)!;
        Expect(InputBlock.Blocked && wagerAcc.Z > wagerAcc.X && wagerDec.Z > wagerDec.X,
            "Altar wager modal blocks game input and exposes clickable Accept/Decline hit rects");
        _hud = Scenes.Combat(early: false) with { ActiveWagerCeremony = sampleWagerWin };
        Frame(combatBg);
        Set("_wagerCeremonyAnimElapsed", 1.0f);
        Frame(combatBg);
        var cerSpinRect = (System.Numerics.Vector4)typeof(SurvivorOverlay).GetField("_wagerCeremonyClaimRect", Any)!.GetValue(overlay)!;
        Set("_wagerCeremonyAnimElapsed", 3.60f);
        Frame(combatBg);
        var cerClaimRect = (System.Numerics.Vector4)typeof(SurvivorOverlay).GetField("_wagerCeremonyClaimRect", Any)!.GetValue(overlay)!;
        Expect(InputBlock.Blocked && cerSpinRect.Z <= cerSpinRect.X && cerClaimRect.Z > cerClaimRect.X,
            "Wager wheel ceremony blocks game input and enables claim hit rect only once settled");
        _hud = Scenes.Combat(early: false) with
        {
            VictorySummary = new RunHighlightSummary("SSS", 21_640, 18_000, true, 42_000_000, 1_120, 3, 5, 7, 25, 4, 2)
        };
        Frame(combatBg);
        Set("_victoryAnimElapsed", 0.40f);
        Frame(combatBg);
        var vicEarlyRect = (System.Numerics.Vector4)typeof(SurvivorOverlay).GetField("_victoryClaimRect", Any)!.GetValue(overlay)!;
        Set("_victoryAnimElapsed", 2.5f);
        Frame(combatBg);
        var vicClaimRect = (System.Numerics.Vector4)typeof(SurvivorOverlay).GetField("_victoryClaimRect", Any)!.GetValue(overlay)!;
        Expect(InputBlock.Blocked && vicEarlyRect.Z <= vicEarlyRect.X && vicClaimRect.Z > vicClaimRect.X,
            "Victory summary blocks game input and enables Continue hit rect only once settled");
        overlay.AnimDebugOpen = true;
        _hud = Scenes.Combat(early: false); _town = false; Frame(combatBg);
        Expect(InputBlock.Blocked, "F7 Animation Studio dock blocks game input");
        // A physical chest may finish opening after the player starts an F7 preview.
        // Even if the IDs match, the live ceremony must start guarded, not reuse the preview clock.
        typeof(SurvivorOverlay).GetMethod("LaunchDraftPreview", Any)!.Invoke(overlay, null);
        Frame(combatBg);
        Expect(Read("_animPreviewDraft") is not null, "without a live modal, the F7 preview stays active");
        var liveChest = Scenes.Treasure(1);
        _hud = liveChest; Frame(combatBg);
        Expect(overlay.AnimDebugOpen && Read("_animPreviewDraft") is null && Int("_treasureId") == liveChest.ActiveTreasure!.CeremonyId,
            "a real chest preempts the active draft preview without closing the studio");
        _hud = Scenes.Combat(early: false); Frame(combatBg);
        sounds.Clear();
        typeof(SurvivorOverlay).GetMethod("LaunchRollPreview", Any)!.Invoke(overlay, [RolanTier.SPlus, 0]);
        // The hidden preview window is never in the foreground, so step the studio's own update instead.
        var pollStudio = typeof(SurvivorOverlay).GetMethod("PollAnimDebugInput", Any)!;
        for (int i = 0; i < 90; i++)
        {
            pollStudio.Invoke(overlay, [new System.Numerics.Vector2(W, H), Enum.ToObject(pollStudio.GetParameters()[1].ParameterType, 0), 1 / 60f]);
            if (i % 10 == 0) Frame(combatBg);
        }
        var rollPlan = RollRevealPlan.For(RolanTier.SPlus, RollRevealPlan.Selected);
        Expect(Read("_animPreviewRoll") is not null && Int("_rolanPendingTab") == 2 && (float)Read("_animPreviewRollAfter")! > 0
            && sounds.SequenceEqual(rollPlan.Cues.Select(c => c.Sound)), "F7 plays a Rolan roll to the end with each of its sounds once");
        _hud = liveChest; Frame(combatBg);
        Expect(overlay.AnimDebugOpen && Read("_animPreviewRoll") is null, "a real chest preempts the roll preview");
        _hud = Scenes.Combat(early: false); Frame(combatBg);
        typeof(SurvivorOverlay).GetMethod("LaunchTreasurePreview", Any)!.Invoke(overlay, [3, 0]);
        var previewChestId = Int("_treasureId");
        Set("_treasureAnimElapsed", 10f);
        _hud = liveChest with { ActiveTreasure = liveChest.ActiveTreasure! with { CeremonyId = previewChestId } };
        Frame(combatBg);
        Expect(overlay.AnimDebugOpen && Read("_animPreviewTreasure") is null && InputBlock.Blocked
            && Int("_treasureId") == previewChestId && (float)Read("_treasureAnimElapsed")! < TreasureRevealTiming.SkipMinSeconds(1)
            && Read("_pendingCommand") is null, "live treasure takes over from F7 at the start of its own guarded reveal");
        _hud = Scenes.Combat(early: false);
        overlay.AnimDebugOpen = false;
        Frame(combatBg); ReleasePreviewKeys(); Frame(combatBg);
        Expect(!InputBlock.Blocked, "closing F7 Animation Studio dock hands combat input back");
        _hud = siero; _town = false; Frame(combatBg);
        Expect(InputBlock.Blocked, "Sierokarte Rune Shop blocks game input");
        _hud = hist; _town = false; Frame(combatBg);
        Expect(InputBlock.Blocked, "Historiath Skill Mastery Atelier blocks game input");
        overlay.TrainingDockOpen = true;
        _hud = trainHud; _town = false; Frame(combatBg);
        Expect(InputBlock.Blocked, "F5 Training Sandbox dock blocks game input");
        overlay.TrainingDockOpen = false;
        Frame(combatBg); ReleasePreviewKeys(); Frame(combatBg);
        Expect(!InputBlock.Blocked, "closing F5 Training Sandbox dock hands combat input back");
        _hud = shop; _town = true; Frame(townBg);
        Expect(InputBlock.Blocked, "Legacy Shop blocks game input");
        _hud = shop with { Visible = false, Cards = [], ShopEntries = [] }; Frame(townBg); ReleasePreviewKeys(); Frame(townBg);
        Expect(!InputBlock.Blocked, "closing the shop hands input back");
        InputBlock.SetMenuOpen(true);
        ReleasePreviewKeys();
        InputBlock.SetMenuOpen(false);
        InputBlock.PumpReleaseGate(vk => vk == 0x1B);   // Esc still held after close
        Expect(InputBlock.Blocked, "a key held at close keeps the gate up");
        InputBlock.PumpReleaseGate(_ => false);
        Expect(!InputBlock.Blocked, "releasing that key lifts the gate");

        InputBlock.SetMenuOpen(true);
        InputBlock.SetMenuOpen(false);
        InputBlock.PumpReleaseGate(static _ => false, static () => 0x2000u | (1u << 16));
        Expect(InputBlock.Blocked, "controller cancel held at close keeps the gate up");
        InputBlock.PumpReleaseGate(static _ => false, static () => 1u << 16);
        Expect(InputBlock.Blocked, "held trigger still gates after button release");
        InputBlock.PumpReleaseGate(static _ => false, static () => 0x1000u);
        Expect(!InputBlock.Blocked, "a new controller button does not extend the old gate");
        InputBlock.SetMenuOpen(true);
        InputBlock.SetMenuOpen(false);
        InputBlock.PumpReleaseGate(static _ => false, static () => 0x1000u);
        InputBlock.PumpReleaseGate(static _ => false, static () => 0u);
        Expect(!InputBlock.Blocked, "controller release or disconnect lets gameplay resume");
        Expect(ImGuiDx11Renderer.SafeBufferCounts(65536, 196608) &&
            !ImGuiDx11Renderer.SafeBufferCounts((int)(uint.MaxValue / 20u), 1) &&
            !ImGuiDx11Renderer.SafeBufferCounts(1, int.MaxValue) &&
            !ImGuiDx11Renderer.SafeBufferCounts(-1, 2), "draw-buffer capacity growth cannot wrap");

        // Exercise the current wheel queue and native mouse clear without installing the game hook.
        var ib = typeof(InputBlock);
        var captureWheel = ib.GetMethod("CaptureMouseWheel", Any)!.CreateDelegate<Action<int>>();
        var clearMouse = ib.GetMethod("ClearMouseState", Any)!.CreateDelegate<ClearMouse>();
        var obj = new byte[0x80];
        new Random(5).NextBytes(obj);
        BitConverter.TryWriteBytes(obj.AsSpan(0x44, 4), -240); // 2 wheel notches down
        var before = (byte[])obj.Clone();
        int capturedWheel;
        fixed (byte* po = obj)
        {
            InputBlock.SetMenuOpen(true);
            captureWheel(*(int*)(po + 0x44));
            capturedWheel = InputBlock.ConsumeMouseWheelDelta();
            clearMouse(po);
            InputBlock.Reset();
        }
        Expect(capturedWheel == -240 && InputBlock.ConsumeMouseWheelDelta() == 0,
            "signed native wheel delta is queued and drained for menu scrolling");
        bool expected = true;
        for (int i = 0; i < obj.Length; i++)
        {
            byte want = i is >= 0x2c and <= 0x52 ? (byte)0 : i == 0x53 ? (byte)1 : i is >= 0x54 and <= 0x57 ? (byte)0 : i is 0x60 or 0x61 ? (byte)0 : before[i];
            if (obj[i] != want) { expected = false; Console.WriteLine($"  byte +0x{i:x2} = {obj[i]:x2}, expected {want:x2}"); }
        }
        Expect(expected, "native mouse clear zeroes buttons/cursor/wheel/delta (+0x2c..+0x52), sets +0x53, clears +0x54/+0x60/+0x61 only");

        // Exercise the Win32 WM_MOUSEWHEEL / WM_MOUSEHWHEEL WndProc path and no-double-count guard.
        const uint WmMouseWheel = 0x020A;
        const uint WmMouseHWheel = 0x020E;
        static nint MakeWheelWParam(short delta) => (nint)((uint)(ushort)delta << 16);
        InputBlock.Reset();
        InputBlock.SetMenuOpen(true);
        var swallowedOpen = InputBlock.ProcessWindowWheelMessage(WmMouseWheel, MakeWheelWParam(-120), focused: true);
        var wndDelta = InputBlock.ConsumeMouseWheelDelta();
        var wndDrained = InputBlock.ConsumeMouseWheelDelta();
        Expect(InputBlock.HasWindowHook && swallowedOpen && wndDelta == -120 && wndDrained == 0,
            "Win32 WM_MOUSEWHEEL is captured once and swallowed while menu is open and focused");

        var swallowedUnfocused = InputBlock.ProcessWindowWheelMessage(WmMouseWheel, MakeWheelWParam(-120), focused: false);
        Expect(!swallowedUnfocused && InputBlock.ConsumeMouseWheelDelta() == 0,
            "Win32 WM_MOUSEWHEEL is ignored and not swallowed when game window is unfocused");

        var swallowedHWheel = InputBlock.ProcessWindowWheelMessage(WmMouseHWheel, MakeWheelWParam(120), focused: true);
        Expect(swallowedHWheel && InputBlock.ConsumeMouseWheelDelta() == 0,
            "Win32 WM_MOUSEHWHEEL is swallowed while blocked without adding vertical wheel delta");

        InputBlock.SetEnabled(false);
        var swallowedDisabled = InputBlock.ProcessWindowWheelMessage(WmMouseWheel, MakeWheelWParam(-120), focused: true);
        var disabledDelta = InputBlock.ConsumeMouseWheelDelta();
        InputBlock.SetEnabled(true);
        Expect(!swallowedDisabled && disabledDelta == -120,
            "BlockGameInputInMenus=false does not swallow WM_MOUSEWHEEL while still scrolling the overlay");

        // No double-count: when WndProc hook is active, DirectInput / native mouse+0x44 fallback is suppressed.
        InputBlock.ProcessWindowWheelMessage(WmMouseWheel, MakeWheelWParam(-120), focused: true);
        InputBlock.CaptureNativeMouseWheel(-120);
        Expect(InputBlock.ConsumeMouseWheelDelta() == -120,
            "Win32 WM_MOUSEWHEEL and DirectInput/native fallback never double-count a single notch");

        InputBlock.SetMenuOpen(false);
        ReleasePreviewKeys();
        var swallowedClosed = InputBlock.ProcessWindowWheelMessage(WmMouseWheel, MakeWheelWParam(120), focused: true);
        Expect(!swallowedClosed && InputBlock.ConsumeMouseWheelDelta() == 0,
            "Win32 WM_MOUSEWHEEL is inert when the overlay is closed");
        InputBlock.Reset();

        // Drive the real F4 handlers against their last rendered hit maps. The hidden
        // swapchain has no foreground input, so no keys or clicks go to the desktop.
        var size = new System.Numerics.Vector2(W, H);
        var controls = typeof(SurvivorOverlay).GetNestedType("Controls", Any)!;
        var pollHub = typeof(SurvivorOverlay).GetMethod("PollTownHubInput", Any)!;
        var pollBriefing = typeof(SurvivorOverlay).GetMethod("PollBriefingInput", Any)!;
        object? Read(string name) => typeof(SurvivorOverlay).GetField(name, Any)!.GetValue(overlay);
        int Int(string name) => (int)Read(name)!;
        bool OnTab(string name) => HubTab(name).Equals(Read("_hubTab"));
        // Synthetic keys bypass the foreground-window guard. Disable hit testing only
        // while polling, so a real cursor over this hidden window cannot steal focus.
        void PollWithoutPointer(MethodInfo poll, object?[] arguments)
        {
            var window = Read("_window")!;
            try
            {
                Set("_window", nint.Zero);
                poll.Invoke(overlay, arguments);
            }
            finally { Set("_window", window); }
        }
        void HubKey(string key)
        {
            var press = Enum.Parse(controls, key);
            PollWithoutPointer(pollHub, [shop, shop.OfferId, press, press, 0, size]);
        }
        _hud = trainHud; _town = false;
        overlay.TrainingDockOpen = true;
        overlay.TrainingTab = 4;
        Frame(combatBg);
        foreach (var button in (System.Collections.IEnumerable)Read("_trainingButtons")!)
        {
            var type = button.GetType();
            if (type.GetProperty("Id")!.GetValue(button) is string id && id.StartsWith("ev:rolan", StringComparison.Ordinal))
                ((Action)type.GetProperty("OnClick")!.GetValue(button)!)();
        }
        Expect(trainingCommands.Select(c => c.Kind).SequenceEqual(new[] { TrainingCommandKind.OpenRolanPhase1,
            TrainingCommandKind.OpenRolanPhase2 }), "F5 Events binds both Rolan visits");

        // F5 by keyboard, pad and mouse. Only the Save tab may write the profile, and never on the first press.
        var pollDock = typeof(SurvivorOverlay).GetMethod("PollTrainingDockInput", Any)!;
        void DockKey(string key, System.Numerics.Vector2? mouse = null)
        {
            pollDock.Invoke(overlay, [mouse ?? new System.Numerics.Vector2(-1, -1), Enum.Parse(controls, key), 0]);
            // This hidden window never has focus, and losing focus drops an open question by design. Carry it over the frame.
            var ask = Read("_trainingSaveAsk");
            overlay.PreviewTrainingAsk = (TrainingCommandKind?)ask;
            Frame(combatBg);
            overlay.PreviewTrainingAsk = null;
            Set("_trainingSaveAsk", ask);
        }
        System.Numerics.Vector2 DockTarget(string id)
        {
            foreach (var button in (System.Collections.IEnumerable)Read("_trainingButtons")!)
                if ((string)button.GetType().GetProperty("Id")!.GetValue(button)! == id)
                {
                    var r = (System.Numerics.Vector4)button.GetType().GetProperty("Rect")!.GetValue(button)!;
                    if (r.X < 0 || r.Y < 0 || r.Z > W || r.W > H) throw new InvalidOperationException($"{id} is off screen at {W}x{H}: {r}");
                    return new((r.X + r.Z) / 2, (r.Y + r.W) / 2);
                }
            throw new InvalidOperationException($"No F5 button {id}");
        }
        trainingCommands.Clear();
        overlay.TrainingTab = 0; Frame(combatBg);
        DockKey("Down"); DockKey("Down"); DockKey("Down");
        string? reached = Read("_trainingFocus") as string;
        DockKey("Confirm");
        Expect(reached is not null && reached.StartsWith("sp:0:", StringComparison.Ordinal) && trainingCommands.Count == 1, $"F5 arrows reach a spell's buttons and Enter uses it ({reached})");
        trainingCommands.Clear();
        DockKey("TabPrev");
        Expect(overlay.TrainingTab == 5 && trainingCommands.Count == 0, "F5 Q and E change tabs and wrap");
        DockKey("Down"); DockKey("Confirm");
        bool maxAsked = trainingCommands.Count == 0 && Read("_trainingFocus") as string == "save:cancel";
        DockKey("Confirm");
        Expect(maxAsked && trainingCommands.Count == 0 && Read("_trainingSaveAsk") is null, "F5 Max Progress asks first and Cancel is selected");
        DockKey("MouseLeft", DockTarget("save:reset:ask"));
        bool resetAsked = trainingCommands.Count == 0;
        DockKey("MouseLeft", DockTarget("save:reset"));
        Expect(resetAsked && trainingCommands.Select(c => c.Kind).SequenceEqual(new[] { TrainingCommandKind.ResetMetaProgress }), "F5 Reset Progress runs once, only after Yes");
        trainingCommands.Clear();
        DockKey("MouseLeft", DockTarget("save:max:ask")); DockKey("TabNext"); DockKey("TabPrev");
        Expect(trainingCommands.Count == 0 && Read("_trainingSaveAsk") is null, "F5 leaving the Save tab drops an open question");
        for (int tab = 0; tab < 6; tab++)
        {
            overlay.TrainingTab = tab; Frame(combatBg);
            foreach (var button in ((System.Collections.IEnumerable)Read("_trainingButtons")!).Cast<object>().ToArray())
                _ = DockTarget((string)button.GetType().GetProperty("Id")!.GetValue(button)!);
        }
        Expect(true, "F5 every button on every tab is on screen");
        // What players get: no Max Progress and no way into the Animation Studio, but Reset still works.
        overlay.DeveloperTools = false;
        var playerButtons = new List<string>();
        for (int tab = 0; tab < 6; tab++)
        {
            overlay.TrainingTab = tab; Frame(combatBg);
            playerButtons.AddRange(((System.Collections.IEnumerable)Read("_trainingButtons")!).Cast<object>().Select(b => (string)b.GetType().GetProperty("Id")!.GetValue(b)!));
        }
        Expect(!playerButtons.Any(b => b.StartsWith("save:max", StringComparison.Ordinal) || b == "ev:anim") && playerButtons.Contains("save:reset:ask") && playerButtons.Contains("ev:cam"),
            "F5 without DeveloperTools offers Reset Progress but not Max Progress or the Animation Studio");
        overlay.DeveloperTools = true;
        overlay.TrainingDockOpen = false;

        var releaseAfterShop = typeof(SurvivorOverlay).GetMethod("UpdateShopRelease", Any)!;
        bool HeldAfterClose(bool close, string keys, bool focused = true) =>
            (bool)releaseAfterShop.Invoke(overlay, [close, Enum.Parse(controls, keys), focused])!;
        Set("_pendingCommand", new HudCommand(77, HudAction.BuyRune, 0));
        Expect(HeldAfterClose(true, "MouseLeft, Confirm") && Read("_pendingCommand") is null,
            "shop close discards a queued purchase and quarantines held mouse/pad input");
        Expect(HeldAfterClose(false, "Confirm, Left") && !HeldAfterClose(false, "Left"),
            "shop quarantine releases once old controls are up; unrelated keys cannot extend it");
        Expect(HeldAfterClose(true, "Confirm") && !HeldAfterClose(false, "Confirm", false),
            "losing focus releases the shop input quarantine");

        var pollForge = typeof(SurvivorOverlay).GetMethod("PollRolanShopInput", Any)!;
        void ForgeKey(string key, int wheel = 0, System.Numerics.Vector2? mouse = null)
        {
            var press = Enum.Parse(controls, key);
            pollForge.Invoke(overlay, [_hud!.ActiveRolanShop, press, press, wheel, mouse ?? new System.Numerics.Vector2(-1, -1)]);
        }
        bool ForgeCommand(HudAction action, int choice)
        {
            int before = posted.Count;
            ForgeKey("None"); // release, then one more neutral frame to catch duplicate dispatch
            ForgeKey("None");
            return posted.Count == before + 1 && posted[^1] == new HudCommand(_hud!.ActiveRolanShop!.ShopId, action, choice)
                && Read("_pendingCommand") is null;
        }
        _hud = rolanEx; _town = false; Frame(combatBg);
        Expect(InputBlock.Blocked && (nint)Read("_ownedWindow")! != 0, "Rolan owns the shared modal and blocks combat input");
        ForgeKey("Confirm");
        ForgeKey("Confirm");
        Expect(posted.Count == 0 && Read("_pendingCommand") is HudCommand, "held confirm waits for release before spending");
        Expect(ForgeCommand(HudAction.RolanPromoteEx, 0), "Rolan promotes the selected passive under the visit ID");
        ForgeKey("TabNext"); Frame(combatBg);
        ForgeKey("Confirm"); ForgeKey("LockSlot");
        Expect(Int("_rolanTab") == 1 && Read("_pendingCommand") is null, "Rolan phase 1 blocks rolls and locks");
        ForgeKey("Close");
        Expect(ForgeCommand(HudAction.RolanLeave, 0), "Rolan cancel sends Leave for the active visit");
        _hud = Scenes.Combat(false); Frame(combatBg); ReleasePreviewKeys(); Frame(combatBg);
        Expect(!InputBlock.Blocked && (nint)Read("_ownedWindow")! == 0, "leaving Rolan releases the input gate and shared modal");
        _hud = rolanGoodwill; Frame(combatBg);
        ForgeKey("Reroll");
        Expect(ForgeCommand(HudAction.RolanGoodwillRank, 0), "Rolan offers a free rank at the anchor");
        _hud = rolanOpen; Frame(combatBg);
        ForgeKey("TabNext"); Frame(combatBg); ForgeKey("None", -4); ForgeKey("Right"); ForgeKey("LockSlot");
        Expect(ForgeCommand(HudAction.RolanToggleSubstatLock, 6 * 3 + 1), "Rolan wheel selects Aegis Plate and encodes its second slot");
        ForgeKey("Confirm");
        Expect(ForgeCommand(HudAction.RolanRollSubstats, 6), "Rolan rolls the sparse passive index");
        var twoLocks = rolanOpen.ActiveRolanShop!;
        var lockedPassives = twoLocks.Passives.ToArray();
        var statSlots = lockedPassives[6].Substats.ToArray();
        statSlots[1] = statSlots[1] with { Locked = true };
        lockedPassives[6] = lockedPassives[6] with { Substats = statSlots, LockedCount = 2, RerollCostVouchers = RolanCatalog.SubstatRollCost(2) };
        _hud = rolanOpen with { ActiveRolanShop = twoLocks with { Passives = lockedPassives } };
        Frame(combatBg); ForgeKey("Right"); ForgeKey("LockSlot");
        Expect(Read("_pendingCommand") is null, "Rolan refuses a third lock");
        ForgeKey("Left"); ForgeKey("LockSlot");
        Expect(ForgeCommand(HudAction.RolanToggleSubstatLock, 19), "Rolan can unlock at the two-lock limit");
        ForgeKey("TabNext"); Frame(combatBg); ForgeKey("Up"); ForgeKey("Confirm");
        Expect(ForgeCommand(HudAction.RolanRollSpellMod, (int)UpgradeId.ProtoBahamut), "Rolan rolls the sparse evolved spell index");
        _hud = rolanSub; Frame(combatBg);
        ForgeKey("TabPrev"); ForgeKey("LockSlot");
        Expect(InputBlock.Blocked && Int("_rolanTab") == 1 && Int("_rolanSelected") == 4 && Read("_pendingCommand") is null,
            "pending substats pin the rolled passive and block tab and lock changes");
        ForgeKey("Confirm");
        Expect(ForgeCommand(HudAction.RolanResolveSubstatRoll, 0), "pending roll defaults to Keep Old");
        ForgeKey("Right"); ForgeKey("Confirm");
        Expect(ForgeCommand(HudAction.RolanResolveSubstatRoll, 1), "right then confirm equips new substats");
        _hud = rolanAug; Frame(combatBg);
        ForgeKey("Close");
        Expect(ForgeCommand(HudAction.RolanResolveSpellModRoll, 0), "cancel keeps the old spell augment without leaving the shop");
        System.Numerics.Vector2 VisibleForgeTarget(string target, int index = 0)
        {
            foreach (System.Runtime.CompilerServices.ITuple pair in (System.Collections.IEnumerable)Read("_rolanHits")!)
            {
                var hit = pair[1]!;
                if (hit.GetType().GetProperty("Target")!.GetValue(hit)?.ToString() != target ||
                    (int)hit.GetType().GetProperty("Index")!.GetValue(hit)! != index) continue;
                var r = (System.Numerics.Vector4)pair[0]!;
                if (!(r.Z > r.X && r.W > r.Y && r.X >= 0 && r.Y >= 0 && r.Z <= W && r.W <= H))
                    throw new InvalidOperationException($"Unreachable {target} at {W}x{H}: {r}");
                return new((r.X + r.Z) / 2, (r.Y + r.W) / 2);
            }
            throw new InvalidOperationException($"No rendered forge target {target}/{index}");
        }
        ForgeKey("Details"); Frame(combatBg);
        bool detailsOn = (bool)Read("_details")!;
        ForgeKey("MouseLeft", mouse: VisibleForgeTarget("Details")); Frame(combatBg);
        Expect(detailsOn && !(bool)Read("_details")! && Read("_pendingCommand") is null, "Rolan Details opens by key or pad, closes by mouse, and spends nothing");
        ForgeKey("MouseLeft", mouse: VisibleForgeTarget("Compare", 1));
        Expect(ForgeCommand(HudAction.RolanResolveSpellModRoll, 1), "clicking Equip New installs the spell augment");
        _hud = rolanOpen; Frame(combatBg);
        ForgeKey("MouseLeft", mouse: VisibleForgeTarget("Leave"));
        Expect(ForgeCommand(HudAction.RolanLeave, 0), "Rolan Leave button sends the current visit ID");
        _hud = Scenes.Combat(false); Frame(combatBg); ReleasePreviewKeys(); Frame(combatBg);
        Expect(!InputBlock.Blocked && Read("_pendingCommand") is null, "Rolan leaves no stale command or input block");
        Expect(posted.Count == 12, "Rolan dispatches each accepted action once and skips blocked actions");
        posted.Clear();

        var updateHud = Scenes.TownHubWithUpdate(projectRoot);
        void UpdateKey(HudState hud, string press, string hold) =>
            PollWithoutPointer(pollHub, [hud, hud.OfferId, Enum.Parse(controls, press), Enum.Parse(controls, hold), 0, size]);
        _hud = updateHud; _town = true; Frame(townBg);
        Set("_hubTab", HubTab("Overview")); Set("_hubQuickFocus", 0); Frame(townBg);
        UpdateKey(updateHud, "Up", "Up"); UpdateKey(updateHud, "Confirm", "Confirm");
        Expect(Int("_hubQuickFocus") == -1 && openedPages.Count == 0 && OnTab("Overview"), "F4 update link waits for the button to be released");
        UpdateKey(updateHud, "None", "None"); UpdateKey(updateHud, "None", "None");
        Expect(openedPages.SequenceEqual([updateHud.AvailableUpdatePage!]) && Read("_pendingCommand") is null, "F4 update link opens its page once");
        UpdateKey(updateHud, "Down", "Down");
        Expect(Int("_hubQuickFocus") == 0, "F4 update link hands focus back to the shop");
        // Polling without a pointer reads the mouse as (-1, -1), so a link placed there is under the cursor.
        Set("_updateLinkRect", new System.Numerics.Vector4(-2, -2, 0, 0));
        UpdateKey(updateHud, "MouseLeft", "MouseLeft"); UpdateKey(updateHud, "None", "None");
        Expect(openedPages.Count == 2 && OnTab("Overview"), "F4 update link opens its page on a mouse click");
        var noPage = updateHud with { AvailableUpdatePage = null };
        _hud = noPage; Frame(townBg);
        UpdateKey(noPage, "Up", "Up");
        Expect(Int("_hubQuickFocus") == 0, "F4 update notice without a page cannot be selected");

        _hud = shop; _town = true; Frame(townBg);
        Set("_hubTab", HubTab("Overview")); Set("_hubQuickFocus", 0); Frame(townBg);
        HubKey("Confirm");
        Expect(OnTab("LegacyShop") && Read("_pendingCommand") is null, "F4 default confirm opens the shop without purchasing");
        HubKey("TabPrev"); Frame(townBg);
        HubKey("Right"); HubKey("Confirm");
        Expect(OnTab("Attacks") && Int("_attackSelected") == 0 && Int("_attackStage") == CodexCatalog.AttackInspectStageCount,
            "F4 recipe opens the matching evolved attack");
        Frame(townBg); HubKey("Reroll");
        Expect(OnTab("Passives"), "F4 catalyst shortcut opens the passive");
        Frame(townBg); HubKey("Reroll");
        Expect(OnTab("Attacks") && Int("_attackSelected") == 0 && Int("_attackStage") == CodexCatalog.AttackInspectStageCount,
            "F4 evolution shortcut round trip");
        Frame(townBg); HubKey("Details");
        bool hubDetails = (bool)Read("_details")!;
        Frame(townBg); HubKey("Details");
        Expect(hubDetails && !(bool)Read("_details")! && OnTab("Attacks"), "F4 Details switches the formula view and stays on the page");
        HubKey("TabPrev"); HubKey("TabPrev"); HubKey("TabPrev"); Frame(townBg);
        HubKey("Down"); HubKey("Down"); HubKey("Right"); HubKey("Right"); HubKey("Confirm");
        Expect(OnTab("Runes"), "F4 compendium reachable without a mouse");
        Frame(townBg);
        Set("_runeCodexScroll", 2); Set("_runeCodexSelected", 5);
        HubKey("Reroll");
        Expect(Int("_runeCodexCategory") == 1 && Int("_runeCodexSelected") == 0 && Int("_runeCodexScroll") == 0,
            "F4 rune filter starts at the top");
        for (int i = 1; i < CodexCatalog.RuneCategories.Length; i++) HubKey("Reroll");
        Expect(Int("_runeCodexCategory") == 0, "F4 rune filter wraps to All");
        HubKey("TabNext"); Frame(townBg);
        Set("_masteryCodexHeroIndex", 9); Set("_masteryCodexScroll", 2);
        HubKey("Reroll");
        Expect(Int("_masteryCodexElement") == 1 && Int("_masteryCodexHeroIndex") == 0 && Int("_masteryCodexScroll") == 0,
            "F4 hero filter starts at the top");
        for (int i = 1; i < CodexCatalog.HeroElements.Length; i++) HubKey("Reroll");
        Expect(Int("_masteryCodexElement") == 0, "F4 hero filter wraps to All");

        // Drive F4 Town Hub vertical list scrolling via Win32 WM_MOUSEWHEEL -> ReadWheelSteps -> PollTownHubInput.
        var readWheelSteps = typeof(SurvivorOverlay).GetMethod("ReadWheelSteps", Any)!;
        var noneControls = Enum.Parse(controls, "None");
        void HubWheel(HudState hubState, short delta)
        {
            InputBlock.SetMenuOpen(true);
            InputBlock.ProcessWindowWheelMessage(WmMouseWheel, MakeWheelWParam(delta), focused: true);
            var steps = (int)readWheelSteps.Invoke(overlay, null)!;
            PollWithoutPointer(pollHub, [hubState, hubState.OfferId, noneControls, noneControls, steps, size]);
        }
        HubKey("TabNext"); Frame(townBg);
        Expect(OnTab("Rolan") && Int("_rolanCategory") == 0, "Rolan follows Masteries on the F4 ribbon");
        foreach (int category in new[] { 0, 1, 2 })
        {
            if (category != 0) { HubKey("Right"); Frame(townBg); }
            HubWheel(shop, -120);
            int down = Int("_rolanCodexScroll");
            HubWheel(shop, 120);
            Expect(Int("_rolanCategory") == category && down == 1 && Int("_rolanCodexScroll") == 0,
                $"F4 Rolan category {category + 1} scrolls down and back up with Win32 wheel");
        }
        HubKey("TabNext");
        _hud = unlockHub; Frame(townBg);
        Expect(OnTab("Unlocks") && unlockHub.Unlocks?.Entries.Length == 24, "F4 Unlocks follows Rolan with all challenges");
        var nav = (System.Collections.IList)Read("_hubNavRects")!;
        System.Numerics.Vector4 RectAt(System.Collections.IList items, int idx) =>
            (System.Numerics.Vector4)((System.Runtime.CompilerServices.ITuple)items[idx]!)[0]!;
        Expect(nav.Count == 10 && Enumerable.Range(0, nav.Count).All(i =>
        {
            var r = RectAt(nav, i);
            return r.X >= 0 && r.Z <= W && r.Z > r.X && r.Y == RectAt(nav, 0).Y && (i == 0 || r.X >= RectAt(nav, i - 1).Z);
        }), "All ten town tabs stay on one row and within the display");
        HubWheel(unlockHub, -240);
        int unlockDown = Int("_unlockScroll");
        HubWheel(unlockHub, 120);
        Expect(unlockDown == 2 && Int("_unlockScroll") == 1, "Unlocks wheel scrolls down and back");
        HubKey("Right"); Frame(townBg); HubKey("Down");
        Expect(Int("_unlockCategory") == 1 && Int("_unlockSelected") == 1 && Int("_unlockScroll") == 0,
            "Changing the Unlocks category resets the list and direction keys inspect challenges");
        var pollUnlock = typeof(SurvivorOverlay).GetMethod("PollUnlockInput", Any)!;
        void UnlockClick(string field, int index)
        {
            var r = RectAt((System.Collections.IList)Read(field)!, index);
            var point = new System.Numerics.Vector2((r.X + r.Z) / 2, (r.Y + r.W) / 2);
            pollUnlock.Invoke(overlay, [unlockHub.Unlocks, unlockHub.OfferId, Enum.Parse(controls, "MouseLeft"), point, false, true, true, 0]);
        }
        UnlockClick("_hubRuneCatRects", 3); Frame(townBg); UnlockClick("_hubListRects", 2);
        Expect(Int("_unlockCategory") == 3 && Int("_unlockSelected") == 2 && Read("_pendingCommand") is null,
            "Unlock chips and rows respond to clicks without posting commands");

        // Claimable unlocks: badge counts, row/detail UNLOCK buttons, and mouse/keyboard/pad claim commands.
        _hud = unlockOne;
        Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 4); Set("_unlockScroll", 0);
        Set("_pendingCommand", null); Set("_unlockClaimHovered", -1); Set("_unlockDetailClaimHovered", false);
        Frame(townBg);
        int gateIdx = Array.FindIndex(UnlockCatalog.All, e => e.Id == "atk_gatekeeper_spin");
        var claimRows = (System.Collections.IList)Read("_unlockClaimRects")!;
        var detailClaim = (System.Numerics.Vector4)Read("_unlockDetailClaimRect")!;
        Expect(unlockHub.Unlocks?.ClaimableCount == 0 && unlockOne.Unlocks?.ClaimableCount == 1 &&
               unlockSeveral.Unlocks?.ClaimableCount == 4 &&
               claimRows.Count == 1 && detailClaim.Z > detailClaim.X && detailClaim.W > detailClaim.Y,
            "Unlock badge counts and visible claim buttons match the claimable state");
        Expect(unlockZeroNoButton && unlockOneButtons && unlockSeveralButtons && unlockClaimedNoButton &&
               unlockOneBadgeClear && unlockSeveralBadgeClear,
            $"Claim marker clears the Unlocks tab label and UNLOCK buttons appear only for claimable entries at {W}x{H}");
        Set("_pendingCommand", null);
        var rowClaimRect = RectAt(claimRows, 0);
        var rowClaimPoint = new System.Numerics.Vector2((rowClaimRect.X + rowClaimRect.Z) / 2, (rowClaimRect.Y + rowClaimRect.W) / 2);
        pollUnlock.Invoke(overlay, [unlockOne.Unlocks, unlockOne.OfferId, Enum.Parse(controls, "MouseLeft"), rowClaimPoint, false, true, true, 0]);
        Expect(Read("_pendingCommand") is HudCommand rowClaim && rowClaim.Action == HudAction.ClaimUnlock &&
               rowClaim.Choice == gateIdx && rowClaim.OfferId == unlockOne.OfferId && Int("_unlockSelected") == gateIdx,
            "Clicking a row UNLOCK button selects that challenge and queues its claim");
        Set("_pendingCommand", null);
        var confirmKey = Enum.Parse(controls, "Confirm");
        pollUnlock.Invoke(overlay, [unlockOne.Unlocks, unlockOne.OfferId, confirmKey, new System.Numerics.Vector2(-1, -1), false, false, false, 0]);
        Expect(Read("_pendingCommand") is HudCommand keyClaim && keyClaim.Action == HudAction.ClaimUnlock && keyClaim.Choice == gateIdx,
            "Enter/A queues a claim for the selected claimable challenge");
        var claimHeld = typeof(SurvivorOverlay).GetMethod("ClaimHeld", Any)!;
        bool heldDown = (bool)claimHeld.Invoke(overlay, [gateIdx])!, otherDown = (bool)claimHeld.Invoke(overlay, [gateIdx + 1])!;
        Set("_pendingCommand", null);
        Expect(heldDown && !otherDown && !(bool)claimHeld.Invoke(overlay, [gateIdx])!,
            "Only the button whose claim is waiting for release is drawn pressed");
        _hud = unlockOne;
        Frame(townBg);
        Set("_pendingCommand", null);
        detailClaim = (System.Numerics.Vector4)Read("_unlockDetailClaimRect")!;
        var detailClaimPoint = new System.Numerics.Vector2((detailClaim.X + detailClaim.Z) / 2, (detailClaim.Y + detailClaim.W) / 2);
        pollUnlock.Invoke(overlay, [unlockOne.Unlocks, unlockOne.OfferId, Enum.Parse(controls, "MouseLeft"), detailClaimPoint, false, true, true, 0]);
        Expect(Read("_pendingCommand") is HudCommand detailCmd && detailCmd.Action == HudAction.ClaimUnlock && detailCmd.Choice == gateIdx,
            "Clicking the detail panel's UNLOCK button queues the selected claim");
        int lockedIdx = Array.FindIndex(UnlockCatalog.All, e => e.Id == "atk_event_horizon");
        _hud = unlockOne;
        Set("_unlockSelected", lockedIdx);
        Frame(townBg);
        Set("_pendingCommand", null);
        pollUnlock.Invoke(overlay, [unlockOne.Unlocks, unlockOne.OfferId, confirmKey, new System.Numerics.Vector2(-1, -1), false, false, false, 0]);
        Expect(Read("_pendingCommand") is null && (System.Numerics.Vector4)Read("_unlockDetailClaimRect")! == default &&
               ((System.Collections.IList)Read("_unlockClaimRects")!).Count == 1,
            "A locked challenge draws no UNLOCK button and ignores Enter/A");
        _hud = unlockAllClaimed;
        Set("_hubTab", HubTab("Unlocks")); Set("_unlockCategory", 0); Set("_unlockSelected", 9); Set("_unlockScroll", 0);
        Frame(townBg);
        Set("_pendingCommand", null);
        pollUnlock.Invoke(overlay, [unlockAllClaimed.Unlocks, unlockAllClaimed.OfferId, confirmKey, new System.Numerics.Vector2(-1, -1), false, false, false, 0]);
        Expect(Read("_pendingCommand") is null && ((System.Collections.IList)Read("_unlockClaimRects")!).Count == 0 &&
               (System.Numerics.Vector4)Read("_unlockDetailClaimRect")! == default,
            "A claimed challenge shows UNLOCKED with no active button and ignores Enter/A");
        Set("_pendingCommand", null);
        _hud = unlockHub; Set("_hubTab", HubTab("Unlocks")); Frame(townBg);
        HubKey("TabNext");
        Expect(OnTab("Music"), "F4 Music follows Unlocks");
        _hud = musicHub; Frame(townBg);
        HubWheel(musicHub, -240);
        int musicDown = Int("_musicScroll");
        HubWheel(musicHub, 120);
        Expect(musicDown == 2 && Int("_musicScroll") == 1, "Music wheel scrolls down and back");
        HubKey("TabNext");
        Expect(OnTab("Overview"), "F4 Music wraps to Overview");
        _hud = unlockHub;
        Set("_hubTab", HubTab("LegacyShop")); Set("_selected", lockedIndex); Frame(townBg);
        var confirm = Enum.Parse(controls, "Confirm");
        PollWithoutPointer(pollHub, [unlockHub, unlockHub.OfferId, confirm, confirm, 0, size]);
        Expect(Read("_pendingCommand") is null && (System.Numerics.Vector4)Read("_shopBuyRect")! == default,
            "A locked Legacy entry has no clickable purchase target and discards confirm");
        _hud = shop; Set("_selected", 0);
        Set("_hubTab", HubTab("LegacyShop")); Set("_shopCategory", 0); Set("_shopScroll", 0);
        Frame(townBg);
        HubWheel(shop, -120);
        int shopDown = Int("_shopScroll");
        HubWheel(shop, 120);
        int shopUp = Int("_shopScroll");
        Expect(shopDown == 1 && shopUp == 0, "F4 Legacy Shop list scrolls down on -120 and back up on +120");

        var baseOffers = shop.ExchangeShop!.Offers;
        var manyOffers = Enumerable.Range(0, 24).Select(i => baseOffers[i % baseOffers.Length]).ToArray();
        var bigExchange = shop with { ExchangeShop = shop.ExchangeShop with { Offers = manyOffers } };
        _hud = bigExchange;
        Set("_hubTab", HubTab("Exchange")); Set("_exchangeCategory", 0); Set("_exchangeSearch", string.Empty); Set("_exchangeSearchFocused", false); Set("_exchangeScroll", 0);
        Frame(townBg);
        HubWheel(bigExchange, -120);
        int exScrollDown = Int("_exchangeScroll");
        HubWheel(bigExchange, 120);
        int exScrollUp = Int("_exchangeScroll");
        Expect(exScrollDown == 1 && exScrollUp == 0, "F4 Exchange list scrolls down on -120 and back up on +120");
        _hud = shop;

        Set("_hubTab", HubTab("Attacks")); Set("_attackScroll", 0);
        Frame(townBg);
        HubWheel(shop, -120);
        int atkDown = Int("_attackScroll");
        HubWheel(shop, 120);
        int atkUp = Int("_attackScroll");
        Expect(atkDown == 1 && atkUp == 0, "F4 Attacks list scrolls down on -120 and back up on +120");

        Set("_hubTab", HubTab("Passives")); Set("_passiveScroll", 0);
        Frame(townBg);
        HubWheel(shop, -120);
        int pasDown = Int("_passiveScroll");
        HubWheel(shop, 120);
        int pasUp = Int("_passiveScroll");
        int pasHidden = Progression.PassiveCount - Int("_passiveVisible");   // tall screens fit the whole list
        Expect(pasDown == Math.Clamp(pasHidden, 0, 1) && pasUp == 0, "F4 Passives list scrolls down on -120 and back up on +120");

        Set("_hubTab", HubTab("Runes")); Set("_runeCodexCategory", 0); Set("_runeCodexScroll", 0);
        Frame(townBg);
        HubWheel(shop, -120);
        int runeDown = Int("_runeCodexScroll");
        HubWheel(shop, 120);
        int runeUp = Int("_runeCodexScroll");
        int runeHidden = RuneCatalog.All.Length - Int("_runeCodexVisible");
        Expect(runeDown == Math.Clamp(runeHidden, 0, 1) && runeUp == 0, "F4 Runes list scrolls down on -120 and back up on +120");

        Set("_hubTab", HubTab("Masteries")); Set("_masteryCodexElement", 0); Set("_masteryCodexScroll", 0);
        Frame(townBg);
        HubWheel(shop, -240);
        int masScrollDown = Int("_masteryCodexScroll");
        HubWheel(shop, 120);
        int masScrollUp = Int("_masteryCodexScroll");
        Expect(masScrollDown == 2 && masScrollUp == 1, "F4 Masteries list scrolls down on -240 and up on +120");

        // Difficulty selector: locked tier refusal, unlocked confirmation, mouse targets, and cancel.
        var pollDiff = typeof(SurvivorOverlay).GetMethod("PollDifficultySelectInput", Any)!;
        var diffNone = Enum.Parse(controls, "None");
        var diffConfirm = Enum.Parse(controls, "Confirm");
        var diffClose = Enum.Parse(controls, "Close");
        var diffDown = Enum.Parse(controls, "Down");
        var diffClick = Enum.Parse(controls, "MouseLeft");
        void PollDiff(DifficultySelectState state, object pressed, System.Numerics.Vector2 mouse) =>
            pollDiff.Invoke(overlay, [state, pressed, diffNone, mouse, size]);
        System.Numerics.Vector2 RectCenter(System.Numerics.Vector4 r) => new((r.X + r.Z) * 0.5f, (r.Y + r.W) * 0.5f);

        var diffLockedState = Scenes.DifficultySelect(0, -1, QuestDifficulty.Standard, promptId: 501);
        var diffLocked = diffLockedState.ActiveDifficultySelect!;
        _hud = diffLockedState; _town = true; Frame(townBg);
        var diffRects = (System.Numerics.Vector4[])Read("_diffCardRects")!;
        Expect(InputBlock.Blocked && diffRects.Length == DifficultyCatalog.Count && diffRects.All(r => r.Z > r.X && r.W > r.Y),
            "Difficulty selector blocks game input and exposes tier hit rects");
        Set("_pendingCommand", null!);
        sounds.Clear();
        PollDiff(diffLocked, diffDown, new System.Numerics.Vector2(-1, -1));
        PollDiff(diffLocked, diffConfirm, new System.Numerics.Vector2(-1, -1));
        Expect(Int("_diffSelected") == 1 && Read("_pendingCommand") is null && sounds.LastOrDefault() == UiCue.Refused,
            "Difficulty selector refuses confirm on a locked tier");
        var lockedConfirmRect = (System.Numerics.Vector4)Read("_diffConfirmRect")!;
        sounds.Clear();
        PollDiff(diffLocked, diffClick, RectCenter(lockedConfirmRect));
        Expect(Read("_pendingCommand") is null && sounds.Contains(UiCue.Refused),
            "Difficulty selector mouse click on Locked button refuses");

        var diffUnlockedState = Scenes.DifficultySelect(1, 0, QuestDifficulty.VeryHard, promptId: 502);
        var diffUnlocked = diffUnlockedState.ActiveDifficultySelect!;
        _hud = diffUnlockedState; _town = true; Frame(townBg);
        Set("_pendingCommand", null!);
        sounds.Clear();
        PollDiff(diffUnlocked, diffConfirm, new System.Numerics.Vector2(-1, -1));
        Expect(Read("_pendingCommand") is HudCommand diffConfirmCmd &&
               diffConfirmCmd is { Action: HudAction.ConfirmDifficulty, Choice: 1 } && sounds.LastOrDefault() == UiCue.Confirm,
            "Difficulty selector confirms an unlocked tier with Enter/A");
        Set("_pendingCommand", null!);
        var diffConfirmRect = (System.Numerics.Vector4)Read("_diffConfirmRect")!;
        sounds.Clear();
        PollDiff(diffUnlocked, diffClick, RectCenter(diffConfirmRect));
        Expect(Read("_pendingCommand") is HudCommand diffConfirmClick &&
               diffConfirmClick is { Action: HudAction.ConfirmDifficulty, Choice: 1 },
            "Difficulty selector confirms via the Confirm button click");
        Set("_pendingCommand", null!);

        var diffHyperKey = Enum.Parse(controls, "Reroll");
        Expect(Read("_diffHyper") is false, "Difficulty selector starts on Full Run");
        sounds.Clear();
        PollDiff(diffUnlocked, diffHyperKey, new System.Numerics.Vector2(-1, -1));
        Expect(Read("_diffHyper") is true && sounds.LastOrDefault() == UiCue.Tab, "R/Y switches the selector to Hyper");
        PollDiff(diffUnlocked, diffConfirm, new System.Numerics.Vector2(-1, -1));
        Expect(Read("_pendingCommand") is HudCommand { Action: HudAction.ConfirmDifficulty, Hyper: true }, "Confirm carries Hyper");
        Set("_pendingCommand", null!);
        PollDiff(diffUnlocked, diffClick, RectCenter((System.Numerics.Vector4)Read("_diffFullRect")!));
        Expect(Read("_diffHyper") is false && Read("_pendingCommand") is null, "Clicking Full Run switches back without confirming");
        PollDiff(diffUnlocked, diffClick, RectCenter((System.Numerics.Vector4)Read("_diffHyperRect")!));
        Expect(Read("_diffHyper") is true && Read("_pendingCommand") is null, "Clicking Hyper switches without confirming");
        Set("_diffSelected", 3);
        sounds.Clear();
        PollDiff(diffUnlocked, diffHyperKey, new System.Numerics.Vector2(-1, -1));
        Expect(Read("_diffHyper") is true && sounds.LastOrDefault() == UiCue.Refused, "A locked tier refuses the Hyper switch");
        Set("_diffSelected", 1);
        Set("_diffHyper", false);
        sounds.Clear();
        PollDiff(diffUnlocked, diffClose, new System.Numerics.Vector2(-1, -1));
        Expect(Read("_pendingCommand") is HudCommand diffCancelCmd &&
               diffCancelCmd is { Action: HudAction.CancelDifficulty } && sounds.LastOrDefault() == UiCue.Cancel,
            "Difficulty selector cancels with Esc/B");
        Set("_pendingCommand", null!);
        var diffCancelRect = (System.Numerics.Vector4)Read("_diffCancelRect")!;
        sounds.Clear();
        PollDiff(diffUnlocked, diffClick, RectCenter(diffCancelRect));
        Expect(Read("_pendingCommand") is HudCommand diffCancelClick &&
               diffCancelClick is { Action: HudAction.CancelDifficulty },
            "Difficulty selector cancels via the Cancel button click");
        Set("_pendingCommand", null!);

        _hud = Scenes.Combat(early: false) with { BriefingOpen = true }; _town = false; Frame(combatBg);
        void BriefKey(string key) => PollWithoutPointer(pollBriefing, [_hud, Enum.Parse(controls, key), size]);
        BriefKey("Down");
        var firstSlot = Read("_briefingHoveredKey") as string;
        BriefKey("None");
        Expect(firstSlot is not null && firstSlot.Equals(Read("_briefingHoveredKey")), "F4 inspection survives a stationary cursor");
        BriefKey("Confirm");
        Expect(Read("_briefingHoveredKey") is null, "F4 confirm returns to the stat sheet");
        BriefKey("Up");
        Expect(Read("_briefingHoveredKey") is string lastSlot && lastSlot.StartsWith("mas:"), "F4 reverse navigation reaches the last mastery");
        int member = Int("_briefingRunePartySlot");
        BriefKey("Right");
        Expect(Int("_briefingRunePartySlot") != member && Read("_briefingHoveredKey") is null, "F4 party change clears the old inspector");
        Expect(posted.Count == 0 && Read("_pendingCommand") is null, "F4 inspection never queues game commands");

        // A transient render-target loss happens after the menu took input ownership.
        // Substitute a null cache entry in this private preview and restore the same COM reference.
        var targets = (Dictionary<uint, nint>)Read("_targets")!;
        var savedTarget = targets[0];
        try
        {
            targets[0] = 0;
            render.Invoke(overlay, [sc]);
            Expect(!overlay.IsAvailable && !InputBlock.Blocked && (nint)Read("_ownedWindow")! == 0,
                "lost render target releases F4 input and the shared modal");
        }
        finally { targets[0] = savedTarget; }
        Frame(combatBg);
        Expect(overlay.IsAvailable && InputBlock.Blocked, "F4 recovers on the next valid frame");

        // The game may rebuild its device and swap chain on the same window. A second chain beside a live one is ignored;
        // once the attached chain goes quiet the overlay moves over and draws the same menu there.
        var beforeSwap = ReadBack("swap-chain-before");
        var second = stackalloc nint[3];
        hr = Dx11.D3D11CreateDeviceAndSwapChain(0, 1, 0, 0, 0, 0, 7, &desc, &second[0], &second[1], &fl, &second[2]);
        if (hr < 0) hr = Dx11.D3D11CreateDeviceAndSwapChain(0, 5, 0, 0, 0, 0, 7, &desc, &second[0], &second[1], &fl, &second[2]);
        Expect(hr >= 0 && second[0] != 0 && second[0] != sc, "second swap chain created on the same window");
        if (hr >= 0)
        {
            nint firstChain = sc;
            render.Invoke(overlay, [second[0]]);
            Expect((nint)Read("_chain")! == firstChain && overlay.IsAvailable, "a second swap chain beside a live one is ignored");
            Set("_lastChainPresent", System.Diagnostics.Stopwatch.GetTimestamp() - 2 * System.Diagnostics.Stopwatch.Frequency);
            sc = second[0]; dev = second[1]; ctx = second[2];
            back = Dx11.SwapChainGetBuffer(sc, 0);
            for (int i = 0; i < 40; i++) { Frame(combatBg); Thread.Sleep(15); }
            Expect((nint)Read("_chain")! == sc && overlay.IsAvailable && InputBlock.Blocked, "a replaced swap chain gets the overlay and keeps the menu's input");
            var afterSwap = ReadBack("swap-chain-after");
            var backdrop = combatBg ?? Fallback();
            int drawn = 0, changed = 0;
            for (int i = 0; i < W * H; i++)
            {
                int onBackdrop = 0, onBefore = 0;
                for (int c = 0; c < 3; c++)
                {
                    onBackdrop = Math.Max(onBackdrop, Math.Abs(afterSwap[i * 3 + c] - backdrop[i * 4 + c]));
                    onBefore = Math.Max(onBefore, Math.Abs(afterSwap[i * 3 + c] - beforeSwap[i * 3 + c]));
                }
                if (onBackdrop > 24) drawn++;
                if (onBefore > 24) changed++;
            }
            Expect(drawn > W * H / 5 && changed < W * H / 20, $"the menu is drawn the same on the new swap chain (drawn {100.0 * drawn / (W * H):0.0}%, changed {100.0 * changed / (W * H):0.0}%)");
        }
        overlay.Dispose();
        Expect(!overlay.IsAvailable && !InputBlock.Blocked && !InputBlock.HasWindowHook, "shutdown with F4 open releases input and detaches WndProc");

        return failures == 0 ? 0 : 2;
    }

    private delegate void ClearMouse(byte* state);

    private static byte[]? _fallback;
    private static byte[] Fallback()
    {
        if (_fallback is not null) return _fallback;
        _fallback = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = (y * W + x) * 4;
                _fallback[i] = (byte)(70 + y * 60 / H); _fallback[i + 1] = (byte)(110 + y * 50 / H); _fallback[i + 2] = (byte)(150 + x * 40 / W); _fallback[i + 3] = 255;
            }
        return _fallback;
    }

    private static nint V(nint o, int slot) => (*(nint**)o)[slot];

    private static void WritePng(string path, byte[] rgb)
    {
        using var fs = File.Create(path);
        fs.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        void Chunk(string type, byte[] data)
        {
            var len = BitConverter.GetBytes(data.Length); Array.Reverse(len); fs.Write(len);
            var t = System.Text.Encoding.ASCII.GetBytes(type); fs.Write(t); fs.Write(data);
            var crc = BitConverter.GetBytes(Crc([.. t, .. data])); Array.Reverse(crc); fs.Write(crc);
        }
        var ihdr = new byte[13];
        var wb = BitConverter.GetBytes(W); Array.Reverse(wb); wb.CopyTo(ihdr, 0);
        var hb = BitConverter.GetBytes(H); Array.Reverse(hb); hb.CopyTo(ihdr, 4);
        ihdr[8] = 8; ihdr[9] = 2;
        Chunk("IHDR", ihdr);
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true))
            for (int y = 0; y < H; y++) { z.WriteByte(0); z.Write(rgb, y * W * 3, W * 3); }
        Chunk("IDAT", ms.ToArray());
        Chunk("IEND", []);
    }

    private static uint[]? _crc;
    private static uint Crc(byte[] d)
    {
        if (_crc is null)
        {
            _crc = new uint[256];
            for (uint n = 0; n < 256; n++) { var c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; _crc[n] = c; }
        }
        uint crc = 0xFFFFFFFF; foreach (var b in d) crc = _crc[(crc ^ b) & 0xFF] ^ (crc >> 8); return crc ^ 0xFFFFFFFF;
    }
}
