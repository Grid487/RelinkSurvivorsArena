using System.Text.RegularExpressions;

/// <summary>Rules of the native layer that only the running game could prove wrong, checked on the source instead.</summary>
internal static class SourceGuardChecks
{
    public static void Run()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var sources = new[] { "Native", "Ui" }.SelectMany(dir => Directory.GetFiles(Path.Combine(root, dir), "*.cs"))
            .ToDictionary(path => Path.GetFileName(path), File.ReadAllText);
        Require(sources.Count > 20, "The mod's sources were not found.");

        // "field = CreateHook(...).Activate()" is live before the field is set: a call in between finds no original function.
        foreach (var (name, text) in sources)
            Require(Regex.Matches(text, @"=\s*hooks\.CreateHook<[^;]*;").All(m => !m.Value.Contains(".Activate()") || m.Value.Contains(")).Activate();")),
                $"{name} activates a hook before storing it.");

        string bridge = sources["NativeBridge.cs"];
        string fault = Slice(bridge, "private void Fault(Exception e)", "private void PumpFaultCleanup(");
        Require(fault.IndexOf("_faultCleanupContext = 0;", StringComparison.Ordinal) is >= 0 and var reset &&
            reset < fault.IndexOf("if (_faulted) return;", StringComparison.Ordinal), "A fault inside the cleanup would repeat every frame.");
        Require(fault.Contains("_faultCleanupContext = cleanupCtx;") && bridge.Contains("&& _faultCleanupContext == 0) || !OnGameThread") &&
            bridge.Contains("PumpFaultCleanup(blocked);"), "A faulted session leaves its enemies on the field.");
        foreach (string name in new[] { "NativeActors.cs", "NativeWorldProps.cs" })
            foreach (Match load in Regex.Matches(sources[name], @"bool allowLoads = [^;]*;"))
                Require(load.Value.Contains("!_faulted"), $"{name} can load assets after a fault.");
    }

    private static string Slice(string text, string from, string to)
    {
        int start = text.IndexOf(from, StringComparison.Ordinal), end = text.IndexOf(to, StringComparison.Ordinal);
        Require(start >= 0 && end > start, $"'{from}' was not found.");
        return text[start..end];
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
