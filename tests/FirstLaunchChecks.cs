using System.Reflection;
using System.Runtime.InteropServices;
using ChaosSurvivors;

/// <summary>
/// "--first-launch folder reloadedInterfaces.dll": what a new player's freshly extracted folder does the first time. Reads
/// the settings with the packaged DLL, loads its menu library, then plays a run from an empty profile with the same rules.
/// </summary>
internal static class FirstLaunchChecks
{
    public static int Verify(string folder, string interfaces)
    {
        folder = Path.GetFullPath(folder);
        string[] Files() => Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();
        var shipped = Files();
        Check(!shipped.Any(f => f.StartsWith("survivors.", StringComparison.Ordinal) && f != "survivors.config.json"), "The package already holds a player's files.");

        // The loader provides this one; everything else has to be in the package.
        AppDomain.CurrentDomain.AssemblyResolve += (_, wanted) =>
        {
            string name = new AssemblyName(wanted.Name).Name + ".dll";
            string own = Path.Combine(folder, name);
            return File.Exists(own) ? Assembly.LoadFrom(own) : Path.GetFileName(interfaces) == name ? Assembly.LoadFrom(Path.GetFullPath(interfaces)) : null;
        };
        var mod = Assembly.LoadFrom(Path.Combine(folder, "gbfr.chaos.survivors.dll"));
        Check(mod.GetName().Version!.ToString(3) == Version(folder), "ModConfig.json and the DLL have different versions.");
        var imgui = NativeLibrary.Load(Path.Combine(folder, "cimgui.dll"));
        Check(NativeLibrary.TryGetExport(imgui, "igCreateContext", out _), "cimgui.dll does not load.");
        Check(mod.GetType("ChaosSurvivors.Ui.SurvivorOverlay", throwOnError: true)!.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic).Length > 50, "The overlay does not load with the packaged libraries.");

        var read = mod.GetType("ChaosSurvivors.Mod", throwOnError: true)!.GetMethod("ReadSettings", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [folder])!;
        T Setting<T>(string name) => (T)read.GetType().GetProperty(name)!.GetValue(read)!;
        Check(Setting<int>("DurationSeconds") == 1800 && Setting<int>("EnemyLimit") == 300 && Setting<int>("BossLimit") == 12 && Setting<int?>("Seed") is null &&
            Setting<bool>("BlockGameInputInMenus") && Setting<bool>("EnforceUnlocks") && !Setting<bool>("DeveloperTools"), "The shipped settings are not the player defaults.");

        var logs = new List<string>();
        var profile = new MetaProfileStore(folder, logs.Add);
        Check(profile.Snapshot.Currency == 0 && profile.CompletedRunCount == 0 && profile.UnlockedIds.Count == 0, "A first launch does not start from nothing.");

        var settings = new SurvivorSettings(120, Setting<int>("EnemyLimit"), Setting<int>("BossLimit"), 7, false, true, EnforceUnlocks: true);
        var game = new FakeBridge();
        var director = new RunDirector(folder, settings, logs.Add);
        HudState hud;
        int steps = 0;
        do
        {
            game.Advance();
            hud = director.Tick(game, 0.1, null, false);
        } while (hud.Status != "Survived" && ++steps < 4000);
        Check(hud.Status == "Survived" && hud.BankedGold > 0, $"The first run did not finish and pay out ({hud.Status}).");

        var again = new MetaProfileStore(folder, logs.Add);
        Check(again.Snapshot.Currency == hud.BankedGold && again.CompletedRunCount == 1, "A second launch does not find the first run's progress.");
        var added = Files().Except(shipped).ToArray();
        Check(added.All(f => f.StartsWith("survivors.profile", StringComparison.Ordinal) || f.StartsWith("survivors.pending/", StringComparison.Ordinal)), $"Unexpected new files: {string.Join(", ", added)}");
        Console.WriteLine($"PASS First launch from an empty profile: settings read, run finished with {hud.BankedGold} gold, second launch finds it. New files: {string.Join(", ", added)}");
        return 0;
    }

    private static string Version(string folder)
    {
        using var config = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "ModConfig.json")));
        return config.RootElement.GetProperty("ModVersion").GetString()!;
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
