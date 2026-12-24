using System.Runtime.CompilerServices;
using gbfrelink.utility.manager.Interfaces;
using Reloaded.Mod.Interfaces;

namespace ChaosSurvivors;

/// <summary>Puts <see cref="QuestPack"/>'s rows into the files GBFR Mod Manager is about to serve to the game.</summary>
internal static class QuestRegistration
{
    // Not inlined: if the manager is missing, its interface fails to load here and the caller can report that.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Install(IModLoader loader)
    {
        if (loader.GetController<IDataManager>() is not { } controller || !controller.TryGetTarget(out var files) || !files.Initialized)
        {
            Log.Error("GBFR Mod Manager is unavailable, so the Survivors quest could not be added.");
            return false;
        }
        bool complete = Add(files, QuestPack.SharedFiles);
        // A mod that loads later and ships its own copy of a shared file replaces ours. The manager registers that copy in
        // its own ModLoading handler, which was added before this one, so the rows can go straight back in on top of it.
        loader.ModLoading += (_, config) =>
        {
            try
            {
                var data = Path.Combine(loader.GetDirectoryForModId(config.ModId), "GBFR", "data");
                var replaced = QuestPack.SharedFiles.Where(path => Provides(data, path)).ToArray();
                if (replaced.Length == 0) return;
                Log.Info($"{config.ModId} replaces {replaced.Length} shared files. Adding the Survivors rows to its versions.");
                Add(files, replaced);
            }
            catch (Exception error) { Log.Error($"Could not check {config.ModId} for shared files. {error.Message}"); }
        };
        return complete;
    }

    private static bool Provides(string data, string path)
    {
        var file = Path.Combine(data, path);
        // The manager also accepts these as sources and converts them.
        return File.Exists(file) || File.Exists(Path.ChangeExtension(file, path.EndsWith(".bxm", StringComparison.Ordinal) ? ".xml" : ".json"));
    }

    private static bool Add(IDataManager files, IReadOnlyCollection<string> paths)
    {
        int added = 0, failed = 0;
        foreach (var path in paths)
        {
            try
            {
                if (QuestPack.Merge(path, files.GetModdedOrAchiveFile(path)) is not { } merged) continue;
                files.AddOrUpdateExternalFile(path, merged);
                added++;
            }
            catch (Exception error)
            {
                failed++;
                Log.Error($"Could not add the Survivors rows to {path}. {error.Message}");
            }
        }
        Log.Info($"Quest files: rows added to {added} of {paths.Count}{(failed > 0 ? $", {failed} failed" : "")}.");
        return failed == 0;
    }
}
