using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ChaosSurvivors;

internal sealed partial class RunTelemetry
{
    private const int MaximumBucketMs = 250;
    private readonly int[] _buckets = new int[MaximumBucketMs + 1];
    private BalanceTelemetrySnapshot _lastBalance;
    private int _samples;
    private double _intervalSeconds;
    private bool _tracking;
    private bool _choiceVisible;
    private long _lastMemorySample;
    private float _smoothFps;
    private float _lastMeanMs;
    private int _lastP95Ms;
    private int _lastP99Ms;
    private long _lastPrivateMiB;
    private long _lastWorkingMiB;

    public (float Fps, float MeanMs, int P95Ms, int P99Ms, long PrivateMiB, long WorkingMiB) LiveMetrics =>
        (_smoothFps, _lastMeanMs, _lastP95Ms, _lastP99Ms, _lastPrivateMiB, _lastWorkingMiB);

    public void Observe(GameFrame frame, HudState hud, double seconds, long gpuMiB, BalanceTelemetrySnapshot balance)
    {
        if (!frame.InQuest)
        {
            if (_tracking) Reset();
            _tracking = false;
            _lastBalance = default;
            _choiceVisible = false;
            return;
        }
        if (!frame.Ready || !double.IsFinite(seconds) || seconds <= 0) return;
        var instFps = (float)Math.Clamp(1.0 / seconds, 0.1, 1000.0);
        _smoothFps = _smoothFps <= 0.01f ? instFps : _smoothFps * 0.90f + instFps * 0.10f;

        var now = Stopwatch.GetTimestamp();
        if (_lastMemorySample == 0 || Stopwatch.GetElapsedTime(_lastMemorySample, now).TotalSeconds >= 2.0)
        {
            _lastMemorySample = now;
            SampleMemory();
        }

        var hasChoice = hud.Cards.Length > 0;
        if (hasChoice != _choiceVisible)
        {
            _choiceVisible = hasChoice;
            Log.Info($"upgrade choice {(hasChoice ? "opened" : "closed")} active={hud.ActiveSeconds:0.0}s {NativeTimer(frame)}");
        }
        if (_lastBalance.Scope != balance.Scope)
        {
            Reset();
            _tracking = false;
            _lastBalance = default;
        }
        if (!_tracking)
        {
            _tracking = true;
            Report(frame, hud, gpuMiB);
            _lastBalance = default(BalanceTelemetrySnapshot) with { Scope = balance.Scope };
        }

        _samples++;
        _intervalSeconds += seconds;
        _buckets[(int)Math.Ceiling(Math.Min(seconds * 1000, MaximumBucketMs))]++;
        if (_samples > 0)
        {
            _lastMeanMs = (float)(_intervalSeconds * 1000.0 / _samples);
            _lastP95Ms = Percentile(0.95);
            _lastP99Ms = Percentile(0.99);
        }
        if (_intervalSeconds < 30) return;
        Report(frame, hud, gpuMiB);
        Log.Info(BalanceTelemetrySnapshot.FormatBalance(hud.ActiveSeconds, balance, _lastBalance));
        _lastBalance = balance;
        Reset();
    }

    private static string NativeTimer(GameFrame frame)
    {
        var sample = frame.NativeTimerRaw is int bits
            ? $"{BitConverter.Int32BitsToSingle(bits):0.###} [0x{bits:x8}]" : "unavailable";
        return $"nativeTimer={sample} flag={frame.NativeTimerFlag?.ToString() ?? "unavailable"}";
    }

    private void Report(GameFrame frame, HudState hud, long gpuMiB)
    {
        SampleMemory();
        var gpu = gpuMiB > 0 ? $"{gpuMiB}MiB" : "unavailable";
        var timing = _samples > 0 ?
            $"mean={_intervalSeconds * 1000 / _samples:0.0}ms p95={Percentile(0.95)}ms p99={Percentile(0.99)}ms samples={_samples}" :
            "baseline";
        Log.Info($"telemetry active={hud.ActiveSeconds:0.0}s living={hud.Enemies} bosses={hud.Bosses} stage interval {timing} " +
                 $"private={_lastPrivateMiB}MiB working={_lastWorkingMiB}MiB GPU local={gpu} {NativeTimer(frame)}");
    }

    // System.Diagnostics.Process lists every process on the PC to answer this (about 4 ms, a visible hitch on the game
    // thread). The direct query takes under a microsecond.
    private unsafe void SampleMemory()
    {
        ProcessMemoryCounters counters;
        counters.Size = (uint)sizeof(ProcessMemoryCounters);
        if (K32GetProcessMemoryInfo(-1, &counters, counters.Size) == 0) return;
        _lastPrivateMiB = (long)(counters.PrivateUsage >> 20);
        _lastWorkingMiB = (long)(counters.WorkingSetSize >> 20);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters
    {
        public uint Size, PageFaultCount;
        public nuint PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
            QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage, PrivateUsage;
    }

    [LibraryImport("kernel32.dll")]
    private static unsafe partial int K32GetProcessMemoryInfo(nint process, ProcessMemoryCounters* counters, uint size);

    private int Percentile(double fraction)
    {
        var remaining = (int)Math.Ceiling(_samples * fraction);
        for (var i = 0; i < _buckets.Length; i++)
        {
            remaining -= _buckets[i];
            if (remaining <= 0) return i;
        }
        return MaximumBucketMs;
    }

    private void Reset()
    {
        Array.Clear(_buckets);
        _samples = 0;
        _intervalSeconds = 0;
    }
}
