using System.Text.Json.Nodes;
using ChaosSurvivors;

internal static class RecoveryChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Briefing()
    {
        using var dir = new TestDirectory();
        foreach (bool canPause in new[] { true, false })
        foreach (bool nativeCards in new[] { false, true })
        {
            var game = new FakeBridge { NaturalKills = false, CanDamage = false, CanPause = canPause, CanUseNativeConfluxUi = nativeCards };
            var run = new RunDirector(dir.Path, new SurvivorSettings(80, 8, 1, 77, UseNativeConfluxUi: nativeCards), _ => { });
            HudState Step(bool overlay, HudCommand? command = null)
            {
                game.Advance();
                return run.Tick(game, 0.1, command, overlay);
            }
            for (int n = 0; n < 20; n++) Step(true);
            var toggle = new HudCommand(0, HudAction.ToggleBriefing, 0);
            var opened = Step(true, toggle);
            Require(opened.BriefingOpen && game.Paused == canPause, "F4 fixture failed to open.");
            var lost = Step(false);
            Require(!lost.BriefingOpen && !game.Paused, "F4 retained pause after overlay failure.");
            var next = Step(false, toggle);
            Require(!next.BriefingOpen && next.ActiveSeconds > opened.ActiveSeconds && !game.Paused,
                "Invisible F4 command stopped the combat clock.");
            Require(game.PauseReleases == (canPause ? 1 : 0), "Released an unowned pause or released twice.");
            run.Release(game);
        }
    }

    public static void Sandbox()
    {
        using var dir = new TestDirectory();
        var game = new FakeBridge { InQuest = false, IsTraining = true, NaturalKills = false };
        var run = new RunDirector(dir.Path, new SurvivorSettings(120, 8, 1, 77), _ => { });
        HudState Step(bool overlay, TrainingCommand? cmd = null, HudCommand? hud = null)
        {
            game.Advance();
            return run.Tick(game, 0.1, hud, overlay, cmd);
        }
        var enable = new TrainingCommand(TrainingCommandKind.Enable);
        foreach (bool draft in new[] { true, false })
        {
            Require(Step(true, enable).Sandbox?.Active == true, "Sandbox did not start.");
            Step(true, new TrainingCommand(TrainingCommandKind.ToggleCameraZoom));
            var opened = draft ? Step(true, new TrainingCommand(TrainingCommandKind.OpenDraft))
                               : Step(true, hud: new HudCommand(0, HudAction.ToggleBriefing, 0));
            Require(game.Paused && (draft ? opened.Cards.Length > 0 : opened.BriefingOpen), "Sandbox fixture not paused.");
            var lost = Step(false);
            Require(!game.Paused && !game.TrainingCameraZoom && !game.TrainingSandboxActive &&
                !lost.Visible && lost.Sandbox is { Active: false }, "Invisible sandbox still owns controls or pause.");
            Require(!Step(false, enable).Visible && !game.TrainingSandboxActive, "Stale enable bypassed overlay availability.");
            Require(Step(true).Sandbox is { Active: false }, "Recovery reactivated sandbox without a fresh F5.");
        }
        run.Release(game);
    }

    public static void ProfileLock()
    {
        using var dir = new TestDirectory();
        var store = new MetaProfileStore(dir.Path, _ => { });
        Require(store.TryGrant(Guid.NewGuid(), 20) && store.TryGrant(Guid.NewGuid(), 25), "Could not seed profile.");
        var path = Path.Combine(dir.Path, "survivors.profile.json");
        var before = File.ReadAllText(path);
        var retry = Guid.NewGuid();
        using (var held = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store.Refresh();
            Require(store.Snapshot.Currency == 45 && store.CompletedRunCount == 2, "Read lock rolled back a healthy snapshot.");
            Require(!store.TryGrant(retry, 5), "Transient read fault allowed a stale write.");
        }
        Require(File.ReadAllText(path) == before, "Read lock changed the profile.");
        Require(store.TryGrant(retry, 5) && store.Snapshot.Currency == 50 && store.CompletedRunCount == 3,
            "Retry did not use current progress.");
    }

    public static void FutureProfile()
    {
        using var dir = new TestDirectory();
        var store = new MetaProfileStore(dir.Path, _ => { });
        Require(store.TryGrant(Guid.NewGuid(), 40) && store.TryGrant(Guid.NewGuid(), 12), "Could not seed profile.");
        string path = Path.Combine(dir.Path, "survivors.profile.json");
        var future = JsonNode.Parse(File.ReadAllText(path))!;
        future["schemaVersion"] = 2;
        future["futureField"] = "preserve";
        string text = future.ToJsonString();
        File.WriteAllText(path, text);
        Require(!store.TryGrant(Guid.NewGuid(), 5) && File.ReadAllText(path) == text,
            "A future profile was overwritten using an old backup.");
    }
}
