using Reloaded.Mod.Interfaces;

namespace ChaosSurvivors;

internal static class Log
{
    private static readonly object Gate = new();
    private static StreamWriter? _file;
    private static ILogger? _console;

    public static void Init(string directory, ILogger console)
    {
        _console = console;
        try
        {
            _file = new StreamWriter(Path.Combine(directory, "survivors.log"), append: false) { AutoFlush = true };
        }
        catch (IOException error) { Warn(error.Message); }
        catch (UnauthorizedAccessException error) { Warn(error.Message); }
    }

    public static void Info(string message) => Write("INF", message);
    public static void Warn(string message) => Write("WRN", message);
    public static void Error(string message) => Write("ERR", message);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                _file?.WriteLine($"{DateTimeOffset.Now:HH:mm:ss.fff} {level} {message}");
                _console?.WriteLine($"[Chaos++ Survivors] {level} {message}");
            }
        }
        catch { /* A logging failure must not escape a detour. */ }
    }
}
