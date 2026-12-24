using System.Reflection;
using ChaosSurvivors;
using gbfrelink.utility.manager;
using gbfrelink.utility.manager.Configuration;
using gbfrelink.utility.manager.Interfaces;
using Reloaded.Mod.Interfaces;
using Reloaded.Mod.Interfaces.Internal;
using Reloaded.Universal.Redirector.Interfaces;

// Usage: PackCheck <game folder> <output folder> <modId=mod folder>,<modId=mod folder>...   (in load order)
var (game, output) = (args[0], args[1]);
var mods = args[2].Split(',').Select(m => m.Split('=')).Select(m => (Id: m[0], Folder: m[1])).ToArray();
var managerFolder = Path.Combine(output, "manager");
Directory.CreateDirectory(managerFolder);
var folders = mods.ToDictionary(m => m.Id, m => m.Folder);
folders["manager"] = managerFolder;
var redirects = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

DataManager? manager = null;
Action<IModV1, IModConfigV1>? modLoading = null;
var logger = Stub.Of<ILogger>((_, _) => null);
var app = Stub.Of<IApplicationConfigV1>((m, _) => m.Name == "get_AppLocation" ? Path.Combine(game, "granblue_fantasy_relink.exe") : null);
IModConfig Config(string id) => Stub.Of<IModConfig>((m, _) => m.Name == "get_ModId" ? id : null);
var loader = Stub.Of<IModLoader>((m, a) => m.Name switch
{
    "GetAppConfig" => app,
    "GetDirectoryForModId" => folders[(string)a[0]!],
    "GetController" when m.GetGenericArguments()[0] == typeof(IDataManager) => new WeakReference<IDataManager>(manager!),
    "get_ModLoading" => modLoading,
    "set_ModLoading" => modLoading = (Action<IModV1, IModConfigV1>?)a[0],
    _ => null,
});
var redirector = Stub.Of<IRedirectorController>((m, a) =>
{
    if (m.Name == "AddRedirect") redirects[Path.GetFullPath((string)a[0]!)] = (string)a[1]!;
    return null;
});

manager = new DataManager(Config("manager"), loader, logger, redirector, new Config { VerboseLogging = false });
if (!manager.Initialize()) throw new InvalidOperationException("The manager did not start.");
// The manager's own handler: register every loose file of a mod before that mod starts.
modLoading = (_, config) =>
{
    var files = Path.Combine(folders[config.ModId], "GBFR");
    if (Directory.Exists(files)) manager.RegisterModFiles(config.ModId, files);
};
foreach (var (id, _) in mods)
{
    modLoading(null!, Config(id));
    if (id == "gbfr.chaos.survivors" && !QuestRegistration.Install(loader)) throw new InvalidOperationException("Registration failed.");
}
manager.UpdateIndex();

var index = typeof(DataManager).GetField("_moddedIndex", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(manager)!;
IEnumerable<ulong> Column(string name) => (IEnumerable<ulong>)index.GetType().GetProperty(name)!.GetValue(index)!;
var hashes = Column("ExternalFileHashes").Zip(Column("ExternalFileSizes")).ToDictionary(p => p.First, p => p.Second);
var archived = Column("ArchiveFileHashes").ToHashSet();
var hash = typeof(DataManager).Assembly.GetTypes().Select(t => t.GetMethod("XXHash64Path", [typeof(string)])).First(m => m is not null)!;
foreach (var path in QuestPack.SharedFiles)
{
    // What the game reads: the redirect target if any, with the size the index gives for it; else the archive's file.
    var original = manager.GetArchiveFile(path);
    var bytes = original;
    var key = (ulong)hash.Invoke(null, [path])!;
    if (redirects.TryGetValue(Path.GetFullPath(Path.Combine(game, "data", path)), out var target))
    {
        bytes = File.ReadAllBytes(target);
        if (!hashes.TryGetValue(key, out var size) || size != (ulong)bytes.Length || archived.Contains(key))
            throw new InvalidOperationException($"{path}: the index does not describe the served file.");
    }
    else if (!archived.Contains(key)) throw new InvalidOperationException($"{path}: not served at all.");
    Write("served", path, bytes);
    Write("original", path, original);
}
Console.WriteLine($"OK {string.Join(" > ", mods.Select(m => m.Id))}: {redirects.Count} redirects");

void Write(string kind, string path, byte[] bytes)
{
    var file = Path.Combine(output, kind, path);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllBytes(file, bytes);
}

/// <summary>An interface answered by one function; anything it leaves null returns the type's default.</summary>
public class Stub : DispatchProxy
{
    private Func<MethodInfo, object?[], object?> _answer = null!;

    public static T Of<T>(Func<MethodInfo, object?[], object?> answer) where T : class
    {
        var proxy = Create<T, Stub>();
        ((Stub)(object)proxy)._answer = answer;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? arguments) =>
        _answer(method!, arguments ?? []) ??
        (method!.ReturnType is { IsValueType: true } type && type != typeof(void) ? Activator.CreateInstance(type) : null);
}
