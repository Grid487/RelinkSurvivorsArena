using ChaosSurvivors;

/// <summary>
/// Standalone regression checks for Item 1 (F4 Music tab town preview cutoff bug).
/// Entry point to wire into tests/Program.cs: <c>MusicPreviewChecks.Run();</c>
/// </summary>
internal static class MusicPreviewChecks
{
    public static void Run()
    {
        // 1. Catalog & policy sanity: unique IDs/events and no catalog track suppressed by SurvivorsAudioPolicy.
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenEvents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in StageMusicCatalog.All)
        {
            Check(seenIds.Add(track.Id), $"Duplicate StageMusicCatalog id: {track.Id}");
            Check(seenEvents.Add(track.EventName), $"Duplicate StageMusicCatalog event: {track.EventName}");
            Check(track.EventName.StartsWith("BGM_Bt_", StringComparison.Ordinal),
                $"Expected battle BGM event name for {track.Id}, got {track.EventName}");
            Check(!SurvivorsAudioPolicy.ShouldSuppressBgmEvent(track.EventName, em7600Active: false) &&
                  !SurvivorsAudioPolicy.ShouldSuppressBgmEvent(track.EventName, em7600Active: true),
                $"SurvivorsAudioPolicy must not suppress stage music track {track.EventName}");
        }

        // 2. Town preview must stay active across idle town frames (regression for LeaveScope cutting off after 1 frame).
        using var dir = new TempDir();
        var bridge = NewTownBridge();
        var director = new RunDirector(dir.Path, new SurvivorSettings(1800, 12, 1, 77, EnforceUnlocks: false), _ => { });
        int vowIdx = StageMusicCatalog.IndexOf("vow_and_promise");
        int alphaIdx = StageMusicCatalog.IndexOf("gallanza_maglielle");
        Check(vowIdx >= 0 && alphaIdx >= 0, "Expected vow_and_promise and gallanza_maglielle in StageMusicCatalog.");

        var hud = Tick(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        Check(hud.StageMusic is { PreviewingId: "vow_and_promise" }, "Previewing Vow and Promise failed to start.");
        Check(hud.StageMusic!.Message == "Previewing Vow and Promise (2:27).",
            $"Unexpected preview status message: {hud.StageMusic.Message}");
        Check(bridge.PlayedStageBgms.SequenceEqual(["BGM_Bt_Ido6st_A"]),
            "Preview must post BGM_Bt_Ido6st_A once.");
        Check(bridge.TownBgmRestores == 0, "Starting preview must not restore town BGM.");

        for (int i = 0; i < 600; i++)
            hud = director.Tick(bridge, 1.0 / 60.0, null, upgradeUiAvailable: true);

        Check(hud.StageMusic is { PreviewingId: "vow_and_promise" },
            "Town preview was cut off during idle town frames (LeaveScope regression).");
        Check(bridge.TownBgmRestores == 0,
            $"Idle town frames must not call RestoreTownBgm() while previewing (got {bridge.TownBgmRestores}).");
        Check(bridge.PlayedStageBgms.Count == 1,
            "Idle town frames must not re-post the preview track.");

        // 3. Switching directly to another track must play the new track without spurious town restore, and persist.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, alphaIdx));
        Check(hud.StageMusic is { PreviewingId: "gallanza_maglielle" }, "Switching preview track failed.");
        Check(bridge.PlayedStageBgms[^1] == "BGM_Bt_FourEmperorsDramatic_B",
            "Switching preview did not post BGM_Bt_FourEmperorsDramatic_B.");
        Check(bridge.TownBgmRestores == 0, "Switching directly between preview tracks must not restore town BGM.");
        for (int i = 0; i < 120; i++)
            hud = director.Tick(bridge, 1.0 / 60.0, null, upgradeUiAvailable: true);
        Check(hud.StageMusic is { PreviewingId: "gallanza_maglielle" } && bridge.TownBgmRestores == 0,
            "Switched preview track did not stay active across idle town frames.");

        // 4. Toggling preview off restores town BGM once; StopStageMusicPreview is idempotent.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, alphaIdx));
        Check(hud.StageMusic is { PreviewingId: null } && bridge.TownBgmRestores == 1,
            "Stopping preview by clicking Preview again must restore town BGM once.");
        Check(hud.StageMusic!.Message == "Stopped preview and restored town music.",
            $"Unexpected stop message: {hud.StageMusic.Message}");
        for (int i = 0; i < 30; i++)
            hud = director.Tick(bridge, 1.0 / 60.0, null, upgradeUiAvailable: true);
        Check(bridge.TownBgmRestores == 1, "Idle frames after stopping preview must not restore town BGM again.");

        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.StopStageMusicPreview, 0));
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.StopStageMusicPreview, 0));
        Check(hud.StageMusic is { PreviewingId: null } && bridge.TownBgmRestores == 2,
            "StopStageMusicPreview must stop active preview once and ignore repeat calls.");

        // 5. Closing F4 restores town BGM once and clears preview state.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.CloseMeta, 0));
        Check(bridge.TownBgmRestores == 3, "Closing F4 during preview must restore town BGM once.");
        hud = Tick(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
        Check(hud.StageMusic is { PreviewingId: null } && bridge.TownBgmRestores == 3,
            "Reopening F4 after CloseMeta must not still be previewing or restore again.");

        // 6. Leaving town / native menu (!CanOpenMeta) stops preview and restores town BGM once.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        bridge.InTown = false;
        Tick(director, bridge, null);
        Check(bridge.TownBgmRestores == 4, "Leaving town while previewing must restore town BGM once.");
        bridge.InTown = true;
        hud = Tick(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
        Check(hud.StageMusic is { PreviewingId: null }, "Preview flag must clear when town becomes unavailable.");

        // 7. Opening difficulty selector restores town BGM once and clears preview state.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.OpenDifficultySelect, 0));
        Check(bridge.TownBgmRestores == 5, "Opening difficulty selector while previewing must restore town BGM once.");
        Tick(director, bridge, new HudCommand(0, HudAction.CancelDifficulty, 0));
        hud = Tick(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
        Check(hud.StageMusic is { PreviewingId: null }, "Difficulty selector must clear preview flag.");

        // 8. Entering training clears preview without restoring town BGM.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        bridge.IsTraining = true;
        director.Tick(bridge, 1.0 / 60.0, null, true, new TrainingCommand(TrainingCommandKind.Enable));
        bridge.IsTraining = false;
        hud = Tick(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
        Check(hud.StageMusic is { PreviewingId: null } && bridge.TownBgmRestores == 5,
            "Entering training must clear preview without calling RestoreTownBgm().");

        // 9. Entering quest clears preview without restoring town BGM.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        bridge.InQuest = true;
        bridge.InTown = false;
        director.Tick(bridge, 1.0 / 60.0, null, true);
        bridge.InQuest = false;
        bridge.InTown = true;
        hud = Tick(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
        Check(hud.StageMusic is { PreviewingId: null } && bridge.TownBgmRestores == 5,
            "Entering a quest must clear preview without calling RestoreTownBgm().");

        // 10. Release() while previewing in town clears preview and restores town BGM once.
        hud = Tick(director, bridge, new HudCommand(hud.OfferId, HudAction.PreviewStageMusic, vowIdx));
        director.Release(bridge);
        Check(bridge.TownBgmRestores == 6, "Release() while previewing in town must restore town BGM once.");
        hud = Tick(director, bridge, new HudCommand(0, HudAction.OpenMeta, 0));
        Check(hud.StageMusic is { PreviewingId: null }, "Release() must clear preview flag.");

        // 11. Town restore helper keeps town-scoped capture/fallback and returns null outside town.
        Check(TrainingGate.SelectTownBgmRestore(0xc00, 0xc00, "BGM_St_FolcaNight") == "BGM_St_FolcaNight" &&
              TrainingGate.SelectTownBgmRestore(0xd02, 0xd00, "BGM_St_YellowTownCustom") == "BGM_St_YellowTownCustom" &&
              TrainingGate.SelectTownBgmRestore(0xd00, 0xc00, "BGM_St_FolcaCustom") == "BGM_St_YellowTown1" &&
              TrainingGate.SelectTownBgmRestore(0xc00, 0xd00, "BGM_St_YellowTownCustom") == "BGM_St_RedTown1" &&
              TrainingGate.SelectTownBgmRestore(0x701, 0x701, "BGM_St_Arena") is null &&
              TrainingGate.SelectTownBgmRestore(0xe90, 0xd00, "BGM_St_YellowTown1") is null,
            "Town BGM restore selection failed.");

        Console.WriteLine("PASS MusicPreviewChecks");
    }

    private static FakeBridge NewTownBridge() => new() { InQuest = false, Ready = false, InTown = true, StageBgmReady = true };

    private static HudState Tick(RunDirector director, FakeBridge bridge, HudCommand? command) =>
        director.Tick(bridge, 1.0 / 60.0, command, upgradeUiAvailable: true);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"MusicPreviewChecks failed: {message}");
    }

    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetFullPath(AppContext.BaseDirectory), $"gbfr-music-preview-{Guid.NewGuid():N}");
        public TempDir() => Directory.CreateDirectory(Path);
        public void Dispose()
        {
            try { if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true); } catch { }
        }
    }
}
