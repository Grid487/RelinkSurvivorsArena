using System.Buffers.Binary;

namespace ChaosSurvivors;

internal enum EarnedGoldPayoutState : byte { None, Queued, Unsaved }

/// <summary>Earned Gold only. Receipts are promises, not balances: TryGrant's run-ID ledger
/// is the authority even after a crash between committing the bank and deleting the receipt.</summary>
internal sealed class PendingRewardStore(string modDirectory, MetaProfileStore bank, Action<string> log)
{
    private const double SlowRetrySeconds = 10;
    private const int Size = 4 + 16 + 8; // version tag, run GUID, signed little-endian Gold
    private readonly string _directory = Path.Combine(modDirectory, "survivors.pending");
    private readonly Queue<Award> _queue = new();
    private readonly HashSet<Guid> _queued = new(); // Includes paid entries waiting only for file cleanup.
    private readonly Queue<Award> _cleanup = new();
    private double _nextCleanup;
    private IEnumerator<string>? _scan;
    private double _nextScan, _nextAttempt;
    private bool _rescan;
    private int _attempts, _unsaved;
    private string? _lastFault;

    private sealed class Award(Guid id, long gold, bool recorded)
    {
        public readonly Guid Id = id;
        public readonly long Gold = gold;
        public bool Recorded = recorded;
    }

    public EarnedGoldPayoutState State => _unsaved > 0 ? EarnedGoldPayoutState.Unsaved
        : _queue.Count > 0 ? EarnedGoldPayoutState.Queued : EarnedGoldPayoutState.None;

    public string Status => State switch
    {
        EarnedGoldPayoutState.Unsaved => "Reward pending: not saved. Keep the game open; open F4 in town to retry.",
        EarnedGoldPayoutState.Queued => "Reward pending",
        _ => ""
    };

    public void Earn(Guid id, long gold)
    {
        // Journal at the award boundary, even when another run is already waiting for the bank.
        if (!_queued.Add(id)) return;
        var award = new Award(id, gold, false);
        award.Recorded = Publish(award);
        if (!award.Recorded) _unsaved++;
        _queue.Enqueue(award);
    }

    public void Tick(double now, bool force = false)
    {
        if (now >= _nextCleanup && _cleanup.TryDequeue(out var paid)) CleanOrRetry(paid, now);
        Discover(now);
        if (force) { _attempts = 0; _nextAttempt = now; }
        if (now < _nextAttempt || !_queue.TryDequeue(out var award)) return;
        if (!bank.TryGrant(award.Id, award.Gold))
        {
            if (!award.Recorded && Publish(award)) { award.Recorded = true; _unsaved--; }
            _queue.Enqueue(award);
            if (_attempts < 3 && ++_attempts == 3)
                log($"reward remains pending id={award.Id:N} amount={award.Gold}; retrying every {SlowRetrySeconds}s");
            _nextAttempt = now + (_attempts < 3 ? 1 : SlowRetrySeconds);
            return;
        }
        if (award.Recorded) CleanOrRetry(award, now);
        else { _unsaved--; _queued.Remove(award.Id); }
        _attempts = 0;
        log($"reward committed id={award.Id:N} amount={award.Gold} bank={bank.Snapshot.Currency}");
    }

    private string Receipt(Guid id) => Path.Combine(_directory, $"{id:N}.pending");

    private bool Publish(Award award)
    {
        string? temporary = null;
        try
        {
            Directory.CreateDirectory(_directory);
            CheckDirectory();
            string destination = Receipt(award.Id);
            // Publish without replacement, only after the complete receipt is on disk.
            var bytes = new byte[Size];
            "SG01"u8.CopyTo(bytes);
            award.Id.TryWriteBytes(bytes.AsSpan(4, 16));
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(20), award.Gold);
            string staging = Path.Combine(_directory, $"{Guid.NewGuid():N}.tmp");
            using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                temporary = staging;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            try { File.Move(staging, destination); temporary = null; }
            catch (IOException) when (File.Exists(destination))
            {
                if (Read(destination, award.Id) != award.Gold)
                    throw new InvalidDataException("Conflicting pending Gold receipt; left untouched.");
            }
            return true;
        }
        catch (Exception ex) when (IsFileFault(ex)) { Report(ex); return false; }
        finally
        {
            if (temporary != null)
                try { File.Delete(temporary); } catch (Exception ex) when (IsFileFault(ex)) { Report(ex); }
        }
    }

    private static long Read(string path, Guid id)
    {
        if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
            throw new InvalidDataException("Not a regular pending Gold receipt.");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (stream.Length != Size) throw new InvalidDataException("Unexpected pending Gold receipt size.");
        Span<byte> data = stackalloc byte[Size];
        stream.ReadExactly(data);
        long gold = BinaryPrimitives.ReadInt64LittleEndian(data[20..]);
        if (!data[..4].SequenceEqual("SG01"u8) || new Guid(data.Slice(4, 16)) != id || id == Guid.Empty || gold < 0)
            throw new InvalidDataException("Invalid pending Gold receipt.");
        return gold;
    }

    private void CheckDirectory()
    {
        if ((File.GetAttributes(_directory) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            throw new InvalidDataException("Pending Gold path is not a regular directory.");
    }

    private void Discover(double now)
    {
        if (now < _nextScan || _queue.Count >= 16) return;
        try
        {
            CheckDirectory();
            _scan ??= Directory.EnumerateFiles(_directory, "*.pending").GetEnumerator();
            for (int n = 0; n < 8; n++)
            {
                if (!_scan.MoveNext())
                {
                    EndScan(now);
                    break;
                }
                string path = _scan.Current;
                string stem = Path.GetFileNameWithoutExtension(path);
                if (!Guid.TryParseExact(stem, "N", out var id) || id == Guid.Empty || _queued.Contains(id)) continue;
                try
                {
                    long gold = Read(path, id);
                    _queue.Enqueue(new Award(id, gold, true));
                    _queued.Add(id);
                }
                catch (FileNotFoundException) { } // Paid by another director.
                catch (InvalidDataException ex) { Report(ex); } // Preserve bad/newer records as-is.
                catch (Exception ex) when (IsFileFault(ex)) { _rescan = true; Report(ex); }
            }
        }
        catch (FileNotFoundException) { EndScan(now); }
        catch (DirectoryNotFoundException) { EndScan(now); }
        catch (Exception ex) when (IsFileFault(ex)) { _rescan = true; Report(ex); EndScan(now); }
    }

    private void EndScan(double now)
    {
        _scan?.Dispose();
        _scan = null;
        _nextScan = _rescan ? now + SlowRetrySeconds : double.PositiveInfinity;
        _rescan = false;
    }

    public void CloseScan()
    {
        _scan?.Dispose();
        _scan = null;
        _nextScan = 0;
    }

    private void CleanOrRetry(Award award, double now)
    {
        try
        {
            CheckDirectory();
            string path = Receipt(award.Id);
            // Never delete a malformed/conflicting file just because its name matched.
            if (Read(path, award.Id) == award.Gold) File.Delete(path);
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        catch (InvalidDataException ex) { Report(ex); } // Preserve invalid files.
        catch (Exception ex) when (IsFileFault(ex))
        {
            // Already banked: retry cleanup without re-granting or showing this as unpaid.
            _cleanup.Enqueue(award);
            _nextCleanup = now + SlowRetrySeconds;
            Report(ex);
            return;
        }
        _queued.Remove(award.Id);
    }

    private static bool IsFileFault(Exception ex) => ex is IOException or UnauthorizedAccessException or InvalidDataException;

    private void Report(Exception ex)
    {
        if (_lastFault != ex.Message) log($"pending Gold storage: {ex.Message}");
        _lastFault = ex.Message;
    }
}
