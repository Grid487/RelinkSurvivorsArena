using System.Diagnostics;
using static ChaosSurvivors.NativeSymbols;

namespace ChaosSurvivors;

/// <summary>
/// Makes the stock objective's "Time Left" show the Survivors countdown and prevents Relink's native quest timer
/// from ever timing out early (even after long level-up / briefing / Esc pauses).
///
/// Verified in 2.0.6 (game thread):
/// - <c>QuestContext</c> (<c>QuestSystem+0x210</c>) holds <c>authoredLimit</c> (<c>3600.0f</c>) at <c>+0x30</c>,
///   <c>remainingSeconds</c> at <c>+0x34</c> (float seconds, initialized to <c>3600.0f</c> and decremented every
///   frame by <c>frameScale * -1/60</c> at <c>0x141fd5208..0x141fd5226</c> while <c>+0x3c != 0</c>), and triggers
///   native QUEST FAILED at <c>0x141fd532d</c> whenever <c>[ctx+0x34] &lt;= FLT_EPSILON</c>.
/// - Every frame (<c>0x141fd523b..0x141fd5252</c>), <c>QuestSystem+0xac8</c> records the high-water elapsed seconds
///   <c>(int)([ctx+0x30] - [ctx+0x34])</c> while <c>QuestSystem+0xadc == 0</c>.
/// - The HUD "Time Left" display (<c>0x142649653..0x142649668</c>) renders
///   <c>[QuestSystem+0xad0] - [QuestSystem+0xac8]</c>.
/// - On quest clear (<c>0x141fdf2d0</c>), <c>QuestSystem+0xadc</c> is set to 1 and <c>+0xac8/+0xacc</c> record
///   the elapsed clear time <c>+0x524 ? +0x528 : +0x30 - +0x34</c>.
///
/// While staging/fighting/paused in Survivors, <c>[ctx+0x30]</c> stays at its authored 3600s limit,
/// <c>[ctx+0x34]</c> is kept pinned to <c>clamp(survivorsRemaining, 1.0f, authoredLimit)</c> so the native timer
/// can never reach zero (even after hours paused), and <c>[QuestSystem+0xac8]</c> is kept synced to
/// <c>hudLimit - ceil(survivorsRemaining)</c> so stock "Time Left" matches the Survivors countdown to the second.
/// When the run ends, <c>[ctx+0x34]</c> and <c>+0xac8/+0xacc</c> are restored from actual active Survivors elapsed
/// time (with at least 60s native remaining headroom) so the Battle Results Clear Time matches the Survivors run.
/// </summary>
internal sealed unsafe partial class NativeBridge
{
    private const int QuestLimitOffset = 0x30;
    private const int QuestRemainingOffset = 0x34;
    private const int QuestTimerRunningOffset = 0x3c;
    private const int QuestRemainingFrozenOffset = 0x524;
    private const int QuestRemainingFrozenValueOffset = 0x528;
    private const int QsElapsedHighWaterOffset = 0xac8;
    private const int QsClearElapsedOffset = 0xacc;
    private const int QsHudLimitOffset = 0xad0;
    private const int QsClearRecordedOffset = 0xadc;
    private const double QuestClockWatchdogSeconds = 0.5;

    // Byte patterns (2.0.6) of the reads and writes this file depends on beyond QuestTimerVerified's checks.
    private static readonly (uint Rva, string Hex)[] QuestClockPatterns =
    [
        (0x201d313, "807E3C007432C5FA104634"),                       // tick: if running (+0x3c) read remaining (+0x34)
        (0x201d346, "C5FA114634"),                                   // tick: write remaining (+0x34)
        (0x201d44d, "C5FA104634C5F82E0526C9A4020F8768"),             // tick: timeout check remaining (+0x34) <= FLT_EPSILON
        (0x20275d0, "80B92405000000740AC5FA108628050000"),           // clear: frozen flag +0x524 -> frozen value +0x528
        (0x20275e3, "C5FA104630C5FA5C4634C680DC0A000001C4E1FA2CC88988C80A00008988CC0A0000"), // clear: limit-remaining, +0xadc=1, +0xac8/+0xacc
        (0x26a590a, "8B81D00A000085C00F84190200002B81C80A0000"),     // HUD Time Left: [qs+0xad0] - [qs+0xac8]
        (0x32840ba, "80BF2405000000740AC5FA108728050000"),           // freeze action: same +0x524/+0x528 pair
    ];

    private int _questClockVerified;   // 0 unknown, 1 verified, -1 refused
    private nint _questClockContext;
    private float _authoredQuestLimit = float.NaN;
    private double _initialRunDuration = double.NaN;
    private double _lastActiveElapsed;
    private bool _questClockSynced;
    private long _questClockLastSync;
    private bool _questClockLogged;

    public void SyncQuestClock(double? remainingSeconds)
    {
        var ctx = _context;
        if (!_symbols.QuestTimerVerified || ctx == 0 || !QuestClockFieldsVerified()) return;
        if (ctx != _questClockContext)
        {
            _questClockContext = ctx;
            _authoredQuestLimit = float.NaN;
            _initialRunDuration = double.NaN;
            _lastActiveElapsed = 0;
            _questClockSynced = false;
        }
        if (remainingSeconds is not double remaining || !double.IsFinite(remaining))
        {
            RestoreQuestClock();
            return;
        }
        if (!ReadMemory(ctx + QuestTimerRunningOffset, out byte running) || running == 0 ||
            !ReadMemory(ctx + QuestLimitOffset, out float limit) || !ReadMemory(ctx + QuestRemainingOffset, out float nativeRemaining) ||
            !float.IsFinite(limit) || !float.IsFinite(nativeRemaining))
            return;
        if (ReadMemory(ctx + QuestRemainingFrozenOffset, out byte frozen) && frozen != 0)
            return;   // the quest froze its clear time (clear in progress): leave it alone
        if (float.IsNaN(_authoredQuestLimit))
        {
            if (limit <= 0f) return;
            _authoredQuestLimit = limit;
        }
        if (double.IsNaN(_initialRunDuration) && remaining > 0)
            _initialRunDuration = remaining;
        if (!double.IsNaN(_initialRunDuration))
            _lastActiveElapsed = Math.Max(0.0, _initialRunDuration - Math.Max(0.0, remaining));

        // Keep authored limit untouched and pin native remaining (+0x34) to >= 1.0s so the mission can never time out.
        *(float*)(ctx + QuestLimitOffset) = _authoredQuestLimit;
        *(float*)(ctx + QuestRemainingOffset) = QuestClockMath.ComputeSyncedNativeRemaining(remaining, _authoredQuestLimit);

        // Keep HUD "Time Left" ([QuestSystem+0xad0] - [QuestSystem+0xac8]) aligned to the exact Survivors second.
        if (ReadMemory(_symbols.QuestSystem, out nint qs) && (nuint)qs > 0x10000 &&
            ReadMemory(qs + QsClearRecordedOffset, out byte recorded) && recorded == 0 &&
            ReadMemory(qs + QsHudLimitOffset, out int hudLimit) && hudLimit > 0)
        {
            *(int*)(qs + QsElapsedHighWaterOffset) = QuestClockMath.ComputeHudElapsedSeconds(remaining, hudLimit);
        }

        _questClockSynced = true;
        _questClockLastSync = Stopwatch.GetTimestamp();
        if (!_questClockLogged)
        {
            _questClockLogged = true;
            _log($"stock quest timer now mirrors the Survivors countdown (authored limit {_authoredQuestLimit:F0}s, native remaining {nativeRemaining:F1}s -> {remaining:F0}s)");
        }
    }

    private bool QuestClockFieldsVerified()
    {
        if (_questClockVerified != 0) return _questClockVerified > 0;
        foreach (var (rva, hex) in QuestClockPatterns)
        {
            var expected = Convert.FromHexString(hex);
            var at = _symbols.At(rva);
            for (int i = 0; i < expected.Length; i++)
            {
                if (ReadMemory(at + i, out byte actual) && actual == expected[i]) continue;
                _questClockVerified = -1;
                _log($"stock quest timer sync disabled: code at 0x{0x140000000 + rva:x} does not match 2.1.1");
                return false;
            }
        }
        _questClockVerified = 1;
        return true;
    }

    /// <summary>Game thread, every stage frame: restore the authored timer state if the run stopped refreshing it.</summary>
    private void PumpQuestClockWatchdog()
    {
        if (_questClockSynced && Stopwatch.GetElapsedTime(_questClockLastSync).TotalSeconds > QuestClockWatchdogSeconds)
        {
            _log("quest timer sync went quiet; restored the authored quest timer");
            RestoreQuestClock();
        }
    }

    private void RestoreQuestClock()
    {
        if (!_questClockSynced) return;
        _questClockSynced = false;
        var ctx = _questClockContext;
        if (ctx == 0 || ctx != _context || !float.IsFinite(_authoredQuestLimit) || _authoredQuestLimit <= 0f) return;

        float restoredRemaining = QuestClockMath.ComputeRestoredNativeRemaining(_authoredQuestLimit, _lastActiveElapsed);
        *(float*)(ctx + QuestLimitOffset) = _authoredQuestLimit;
        *(float*)(ctx + QuestRemainingOffset) = restoredRemaining;

        float recordedElapsed = Math.Max(0f, _authoredQuestLimit - restoredRemaining);
        if (ReadMemory(ctx + QuestRemainingFrozenOffset, out byte frozen) && frozen != 0)
            *(float*)(ctx + QuestRemainingFrozenValueOffset) = MathF.Floor(recordedElapsed + 0.5f);
        if (ReadMemory(_symbols.QuestSystem, out nint qs) && (nuint)qs > 0x10000)
        {
            if (ReadMemory(qs + QsClearRecordedOffset, out byte recorded) && recorded != 0)
            {
                *(int*)(qs + QsElapsedHighWaterOffset) = (int)recordedElapsed;
                *(int*)(qs + QsClearElapsedOffset) = (int)recordedElapsed;
            }
            else
            {
                *(int*)(qs + QsElapsedHighWaterOffset) = (int)recordedElapsed;
            }
        }
        _log($"stock quest timer restored (limit {_authoredQuestLimit:F0}s, native remaining {restoredRemaining:F0}s, clear elapsed {recordedElapsed:F0}s)");
    }

    private void ForgetQuestClock()
    {
        _questClockContext = 0;
        _authoredQuestLimit = float.NaN;
        _initialRunDuration = double.NaN;
        _lastActiveElapsed = 0;
        _questClockSynced = false;
        _questClockLogged = false;
    }
}
