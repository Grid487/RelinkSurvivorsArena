using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChaosSurvivors;

/// <summary>
/// Immutable snapshot of the banked gold and permanent upgrade ranks, keyed by <see cref="MetaUpgradeDef.Id"/>.
/// Ranks for ids the catalog does not know (entries from a newer build) are kept so they survive a save.
/// </summary>
internal readonly struct MetaProfile : IEquatable<MetaProfile>
{
    private readonly SortedDictionary<string, int>? _ranks;

    public MetaProfile(long Currency, int Might = 0, int Haste = 0, int Area = 0, int Magnetism = 0, int Fortune = 0, int Vitality = 0)
        : this(Currency, new Dictionary<string, int>
        {
            [MetaIds.Might] = Might,
            [MetaIds.Haste] = Haste,
            [MetaIds.Area] = Area,
            [MetaIds.Magnetism] = Magnetism,
            [MetaIds.Fortune] = Fortune,
            [MetaIds.Vitality] = Vitality,
        })
    {
    }

    public MetaProfile(long currency, IReadOnlyDictionary<string, int> ranks)
    {
        Currency = currency;
        var copy = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (id, rank) in ranks)
            if (rank > 0) copy[id] = rank;
        _ranks = copy;
    }

    public long Currency { get; }
    public IReadOnlyDictionary<string, int> Ranks => (IReadOnlyDictionary<string, int>?)_ranks ?? new SortedDictionary<string, int>();

    public int Rank(string id) => _ranks is not null && _ranks.TryGetValue(id, out int rank) ? rank : 0;

    public int Might => Rank(MetaIds.Might);
    public int Haste => Rank(MetaIds.Haste);
    public int Area => Rank(MetaIds.Area);
    public int Magnetism => Rank(MetaIds.Magnetism);
    public int Fortune => Rank(MetaIds.Fortune);
    public int Vitality => Rank(MetaIds.Vitality);

    public bool Equals(MetaProfile other)
    {
        if (Currency != other.Currency) return false;
        var a = Ranks;
        var b = other.Ranks;
        if (a.Count != b.Count) return false;
        foreach (var (id, rank) in a)
            if (!b.TryGetValue(id, out int value) || value != rank) return false;
        return true;
    }

    public override bool Equals(object? obj) => obj is MetaProfile other && Equals(other);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Currency);
        foreach (var (id, rank) in Ranks) { hash.Add(id); hash.Add(rank); }
        return hash.ToHashCode();
    }

    public static bool operator ==(MetaProfile left, MetaProfile right) => left.Equals(right);
    public static bool operator !=(MetaProfile left, MetaProfile right) => !left.Equals(right);

    public override string ToString() =>
        $"MetaProfile {{ Currency = {Currency}, {string.Join(", ", Ranks.Select(r => $"{r.Key} = {r.Value}"))} }}";
}

internal sealed class MetaProfileStore
{
    /// <summary>Max rank of the six original upgrades (the legacy save fields were validated against it).</summary>
    public const int MaxRank = 10;
    private const int CurrentSchema = 1;
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _directory;
    private readonly string _primary;
    private readonly string _backup;
    private readonly string _lock;
    private readonly Action<string> _log;
    private string? _lastFault;

    public MetaProfileStore(string directory, Action<string> log)
    {
        _directory = directory;
        _primary = Path.Combine(directory, "survivors.profile.json");
        _backup = Path.Combine(directory, "survivors.profile.backup.json");
        _lock = Path.Combine(directory, "survivors.profile.lock");
        _log = log;
        Refresh();
    }

    public MetaProfile Snapshot { get; private set; }
    public int CompletedRunCount { get; private set; }
    public ChestPityState ChestPity { get; private set; }
    public int TotalMimicKills { get; private set; }
    public long BestRunGold { get; private set; }
    public int TotalBossesDefeated { get; private set; }
    public int TotalVictories { get; private set; }
    public long BestWagerWin { get; private set; }
    public UnlockProgressStats UnlockStats { get; private set; }
    public int HighestDifficultyUnlocked { get; private set; }
    public int HighestDifficultyCleared { get; private set; } = -1;
    /// <summary>The claimed (granted) unlock ids. Pending <see cref="ClaimableIds"/> must be claimed before they appear here.</summary>
    public IReadOnlySet<string> UnlockedIds => _unlockedIds;
    /// <summary>Unlock ids whose challenge is met but whose reward has not been granted yet.</summary>
    public IReadOnlySet<string> ClaimableIds => _claimableIds;
    private HashSet<string> _unlockedIds = new(StringComparer.Ordinal);
    private HashSet<string> _claimableIds = new(StringComparer.Ordinal);
    public string[] StageMusicIds { get; private set; } = [StageMusicCatalog.DefaultId];

    public void Refresh()
    {
        try
        {
            var (document, _) = Read();
            ApplyLoadedDocument(document, allowRetroactive: document.UnlockedIds is null);
        }
        catch (Exception ex) when (IsFileFault(ex))
        {
            ReportFault(ex);
        }
    }

    private void ApplyLoadedDocument(ProfileDocument document, bool allowRetroactive)
    {
        Snapshot = document.Snapshot;
        CompletedRunCount = document.CompletedRuns.Count;
        ChestPity = new ChestPityState { Dry3 = document.Dry3, Dry5 = document.Dry5 };
        TotalMimicKills = document.MimicKills;
        BestRunGold = document.BestRunGold;
        TotalBossesDefeated = document.TotalBossesDefeated;
        TotalVictories = document.TotalVictories;
        BestWagerWin = document.BestWagerWin;
        var stats = BuildUnlockStats(document);
        var claimed = document.UnlockedIds is not null
            ? new HashSet<string>(document.UnlockedIds, StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        var claimable = new HashSet<string>(StringComparer.Ordinal);
        if (!allowRetroactive && document.ClaimableIds is not null)
        {
            foreach (var id in document.ClaimableIds)
                if (!string.IsNullOrWhiteSpace(id)) claimable.Add(id);
        }
        if (allowRetroactive)
        {
            // Legacy pre-unlocks saves (UnlockedIds == null) migrate straight to claimed, not pending.
            foreach (var earned in UnlockCatalog.EvaluateNewlyUnlocked(stats, claimed, claimable))
                claimed.Add(earned.Id);
        }
        claimable.ExceptWith(claimed);
        UnlockStats = stats;
        _unlockedIds = claimed;
        _claimableIds = claimable;
        StageMusicIds = StageMusicCatalog.NormalizeSelection(document.StageMusicIds);
        HighestDifficultyUnlocked = Math.Clamp(document.HighestDifficultyUnlocked, 0, DifficultyCatalog.Count - 1);
        HighestDifficultyCleared = Math.Clamp(document.HighestDifficultyCleared ?? -1, -1, DifficultyCatalog.Count - 1);
    }

    /// <summary>
    /// Records a completed difficulty clear, raising the cleared tier and unlocking the next tier (capped at Ultimate).
    /// </summary>
    public bool TryRecordDifficultyClear(QuestDifficulty cleared)
    {
        int clearedValue = Math.Clamp((int)cleared, 0, DifficultyCatalog.Count - 1);
        return Mutate(document =>
        {
            int currentCleared = Math.Clamp(document.HighestDifficultyCleared ?? -1, -1, DifficultyCatalog.Count - 1);
            int currentUnlocked = Math.Clamp(document.HighestDifficultyUnlocked, 0, DifficultyCatalog.Count - 1);
            int nextCleared = Math.Max(currentCleared, clearedValue);
            int nextUnlocked = Math.Max(currentUnlocked, Math.Min(DifficultyCatalog.Count - 1, clearedValue + 1));
            if (nextCleared == currentCleared && nextUnlocked == currentUnlocked)
                return Update.Unchanged;
            document.HighestDifficultyCleared = nextCleared;
            document.HighestDifficultyUnlocked = nextUnlocked;
            return Update.Changed;
        });
    }

    private static UnlockProgressStats BuildUnlockStats(ProfileDocument document)
    {
        int legacyRanks = 0;
        foreach (var rank in document.Snapshot.Ranks.Values)
            legacyRanks += Math.Max(0, rank);
        return new UnlockProgressStats(
            CompletedRuns: document.CompletedRuns.Count,
            TotalKills: document.TotalKills,
            TotalBossesDefeated: document.TotalBossesDefeated,
            TotalChestsOpened: document.TotalChestsOpened,
            TotalEvolutions: document.TotalEvolutions,
            TotalRunesPurchased: document.TotalRunesPurchased,
            TotalLegacyRanks: legacyRanks,
            TotalMimicKills: document.MimicKills,
            BestSurvivalSeconds: document.BestSurvivalSeconds,
            BestLevel: document.BestLevel,
            BestSingleRunKills: document.BestSingleRunKills,
            BestSingleRunEvolutions: document.BestSingleRunEvolutions,
            BestRunGold: document.BestRunGold,
            TotalVictories: document.TotalVictories);
    }

    public bool TryGrant(Guid runId, long currency)
    {
        if (runId == Guid.Empty)
            throw new ArgumentException("The run ID must be assigned.", nameof(runId));
        ArgumentOutOfRangeException.ThrowIfNegative(currency);
        return Mutate(document =>
        {
            if (document.CompletedRuns.Contains(runId))
                return Update.Unchanged;
            document.CompletedRuns.Add(runId);
            document.Currency += Math.Min(currency, long.MaxValue - document.Currency);
            return Update.Changed;
        });
    }

    /// <summary>Buys the next rank of catalog entry <paramref name="id"/> if it is below its max rank and affordable.</summary>
    public bool TryPurchase(string id) => Mutate(document =>
    {
        if (MetaCatalog.Find(id) is not { } def)
            return Update.Denied;
        int rank = document.GetRank(id);
        if (rank >= def.MaxRank)
            return Update.Denied;
        long price = def.Price(rank);
        if (document.Currency < price)
            return Update.Denied;
        document.Currency -= price;
        document.SetRank(id, rank + 1);
        return Update.Changed;
    });

    /// <summary>Atomically deducts <paramref name="amount"/> banked gold if available.</summary>
    public bool TrySpendCurrency(long amount)
    {
        if (amount <= 0) return false;
        return Mutate(document =>
        {
            if (document.Currency < amount)
                return Update.Denied;
            document.Currency -= amount;
            return Update.Changed;
        });
    }

    /// <summary>Restores <paramref name="amount"/> banked gold (used only if a paired native grant fails).</summary>
    public bool TryRefundCurrency(long amount)
    {
        if (amount <= 0) return false;
        return Mutate(document =>
        {
            document.Currency += Math.Min(amount, long.MaxValue - document.Currency);
            return Update.Changed;
        });
    }

    /// <summary>
    /// Persists run-scoped meta telemetry (chest pity, mimic kills, best gold) without touching Currency or Ranks.
    /// </summary>
    public bool TrySaveRunMeta(ChestPityState pity, int mimicKillsAdded, long victoryGold, int bossesDefeatedAdded = 0, long wagerWin = 0, int victoriesAdded = 0) => Mutate(document =>
    {
        document.Dry3 = Math.Clamp(pity.Dry3, 0, RewardOdds.HardPity3);
        document.Dry5 = Math.Clamp(pity.Dry5, 0, RewardOdds.HardPity5);
        document.MimicKills += Math.Max(0, mimicKillsAdded);
        document.BestRunGold = Math.Max(document.BestRunGold, victoryGold);
        document.TotalBossesDefeated += Math.Max(0, bossesDefeatedAdded);
        document.TotalVictories += Math.Max(0, victoriesAdded);
        document.BestWagerWin = Math.Max(document.BestWagerWin, wagerWin);
        return Update.Changed;
    });

    /// <summary>
    /// Persists cumulative and single-run unlock progress counters along with newly earned unlock IDs.
    /// <paramref name="newUnlockIds"/> are granted directly to the claimed set (disabled-progression path);
    /// <paramref name="newClaimableIds"/> are recorded as pending until <see cref="TryClaimUnlock"/> claims them.
    /// </summary>
    public bool TrySaveUnlockProgress(
        int killsAdded,
        int chestsAdded,
        int evolutionsAdded,
        int runesPurchasedAdded,
        int survivalSeconds,
        int level,
        int singleRunKills,
        int singleRunEvolutions,
        long singleRunGold,
        IEnumerable<string>? newUnlockIds = null,
        int bossesAdded = 0,
        IEnumerable<string>? newClaimableIds = null,
        int victoriesAdded = 0) => Mutate(document =>
    {
        document.TotalKills += Math.Max(0, killsAdded);
        document.TotalBossesDefeated += Math.Max(0, bossesAdded);
        document.TotalVictories += Math.Max(0, victoriesAdded);
        document.TotalChestsOpened += Math.Max(0, chestsAdded);
        document.TotalEvolutions += Math.Max(0, evolutionsAdded);
        document.TotalRunesPurchased += Math.Max(0, runesPurchasedAdded);
        document.BestSurvivalSeconds = Math.Max(document.BestSurvivalSeconds, Math.Max(0, survivalSeconds));
        document.BestLevel = Math.Max(document.BestLevel, Math.Max(0, level));
        document.BestSingleRunKills = Math.Max(document.BestSingleRunKills, Math.Max(0, singleRunKills));
        document.BestSingleRunEvolutions = Math.Max(document.BestSingleRunEvolutions, Math.Max(0, singleRunEvolutions));
        document.BestRunGold = Math.Max(document.BestRunGold, Math.Max(0, singleRunGold));
        if (newUnlockIds is not null)
        {
            document.UnlockedIds ??= [];
            var existing = new HashSet<string>(document.UnlockedIds, StringComparer.Ordinal);
            foreach (var id in newUnlockIds)
                if (!string.IsNullOrWhiteSpace(id) && existing.Add(id))
                    document.UnlockedIds.Add(id);
            if (document.ClaimableIds is { Count: > 0 })
                document.ClaimableIds.RemoveAll(existing.Contains);
        }
        if (newClaimableIds is not null)
        {
            var claimedIds = new HashSet<string>(document.UnlockedIds ?? [], StringComparer.Ordinal);
            document.ClaimableIds ??= [];
            var pending = new HashSet<string>(document.ClaimableIds, StringComparer.Ordinal);
            foreach (var id in newClaimableIds)
                if (!string.IsNullOrWhiteSpace(id) && !claimedIds.Contains(id) && pending.Add(id))
                    document.ClaimableIds.Add(id);
        }
        return Update.Changed;
    });

    /// <summary>
    /// Atomically moves one pending unlock from <see cref="ClaimableIds"/> to <see cref="UnlockedIds"/> under the
    /// profile file lock. Returns true only for the single transition: repeated or concurrent calls never double-claim.
    /// </summary>
    public bool TryClaimUnlock(string id, out bool alreadyClaimed)
    {
        bool claimedNow = false;
        bool wasClaimed = false;
        bool applied = !string.IsNullOrWhiteSpace(id) && Mutate(document =>
        {
            if (document.UnlockedIds is { } unlockedIds && unlockedIds.Contains(id))
            {
                wasClaimed = true;
                return Update.Denied;
            }
            if (document.ClaimableIds is null || !document.ClaimableIds.Contains(id) || UnlockCatalog.Find(id) is null)
                return Update.Denied;
            document.UnlockedIds ??= [];
            document.UnlockedIds.Add(id);
            document.ClaimableIds.RemoveAll(x => string.Equals(x, id, StringComparison.Ordinal));
            claimedNow = true;
            return Update.Changed;
        });
        alreadyClaimed = wasClaimed;
        return applied && claimedNow;
    }

    public bool TryClaimUnlock(string id) => TryClaimUnlock(id, out _);

    /// <summary>Toggles a track in the persisted stage music playlist, keeping at least one track active.</summary>
    public bool TryToggleStageMusic(string trackId, out bool isSelected, out int selectedCount)
    {
        bool nowSelected = false;
        int count = StageMusicIds.Length;
        bool ok = Mutate(document =>
        {
            if (StageMusicCatalog.Find(trackId) is not { } track)
                return Update.Denied;
            var list = new List<string>(StageMusicCatalog.NormalizeSelection(document.StageMusicIds));
            int existing = list.FindIndex(id => id.Equals(track.Id, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                if (list.Count <= 1)
                {
                    nowSelected = true;
                    count = list.Count;
                    return Update.Denied;
                }
                list.RemoveAt(existing);
                nowSelected = false;
            }
            else
            {
                list.Add(track.Id);
                nowSelected = true;
            }
            document.StageMusicIds = list;
            count = list.Count;
            return Update.Changed;
        });
        isSelected = nowSelected;
        selectedCount = count;
        return ok;
    }

    /// <summary>Selects all curated tracks for stage music shuffle rotation.</summary>
    public bool TrySelectAllStageMusic() => Mutate(document =>
    {
        document.StageMusicIds = StageMusicCatalog.All.Select(t => t.Id).ToList();
        return Update.Changed;
    });

    /// <summary>Resets the stage music playlist to the default Forgotten Sky theme only.</summary>
    public bool TryResetStageMusic() => Mutate(document =>
    {
        document.StageMusicIds = [StageMusicCatalog.DefaultId];
        return Update.Changed;
    });

    /// <summary>
    /// Resets all real Survivors progression (banked Gold, Shop ranks, completed runs, trophies, pity, and unlocks)
    /// back to a fresh profile while preserving the player's chosen Stage Music playlist.
    /// </summary>
    public bool TryResetAllProgress() => Mutate(document =>
    {
        document.Currency = 0;
        document.Might = 0;
        document.Haste = 0;
        document.Area = 0;
        document.Magnetism = 0;
        document.Fortune = 0;
        document.Vitality = 0;
        document.Ranks = null;
        document.CompletedRuns.Clear();
        document.Dry3 = 0;
        document.Dry5 = 0;
        document.MimicKills = 0;
        document.BestRunGold = 0;
        document.TotalBossesDefeated = 0;
        document.TotalVictories = 0;
        document.BestWagerWin = 0;
        document.TotalKills = 0;
        document.TotalChestsOpened = 0;
        document.TotalEvolutions = 0;
        document.TotalRunesPurchased = 0;
        document.BestSurvivalSeconds = 0;
        document.BestLevel = 0;
        document.BestSingleRunKills = 0;
        document.BestSingleRunEvolutions = 0;
        // Explicit empty lists prevent retroactive re-credit on reload.
        document.UnlockedIds = [];
        document.ClaimableIds = [];
        document.HighestDifficultyUnlocked = 0;
        document.HighestDifficultyCleared = -1;
        return Update.Changed;
    });

    /// <summary>
    /// Maxes all real Survivors progression: 112/112 Shop ranks, all 24/24 progression unlocks,
    /// matching milestone stats, and at least <paramref name="minGold"/> banked Gold.
    /// </summary>
    public bool TryMaxAllProgress(long minGold = 100_000) => Mutate(document =>
    {
        document.Currency = Math.Max(document.Currency, Math.Max(0, minGold));
        foreach (var def in MetaCatalog.All)
            document.SetRank(def.Id, def.MaxRank);
        while (document.CompletedRuns.Count < 3)
            document.CompletedRuns.Add(Guid.NewGuid());
        document.TotalKills = Math.Max(document.TotalKills, 10_000);
        document.TotalBossesDefeated = Math.Max(document.TotalBossesDefeated, 20);
        document.TotalChestsOpened = Math.Max(document.TotalChestsOpened, 100);
        document.TotalEvolutions = Math.Max(document.TotalEvolutions, 12);
        document.TotalRunesPurchased = Math.Max(document.TotalRunesPurchased, 12);
        document.TotalVictories = Math.Max(document.TotalVictories, 3);
        document.MimicKills = Math.Max(document.MimicKills, 3);
        document.BestSurvivalSeconds = Math.Max(document.BestSurvivalSeconds, RunDirector.DefaultDurationSeconds);
        document.BestLevel = Math.Max(document.BestLevel, 40);
        document.BestSingleRunKills = Math.Max(document.BestSingleRunKills, 2_000);
        document.BestSingleRunEvolutions = Math.Max(document.BestSingleRunEvolutions, 4);
        document.BestRunGold = Math.Max(document.BestRunGold, 15_000);
        document.UnlockedIds = UnlockCatalog.All.Select(u => u.Id).ToList();
        document.ClaimableIds = [];
        document.HighestDifficultyUnlocked = DifficultyCatalog.Count - 1;
        document.HighestDifficultyCleared = DifficultyCatalog.Count - 1;
        return Update.Changed;
    });

    private bool Mutate(Func<ProfileDocument, Update> apply)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            using var profileLock = new FileStream(_lock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var (document, validPrimary) = Read();
            // Migrate legacy pre-unlocks saves (UnlockedIds == null) before applying the mutation so
            // pre-existing milestones are preserved permanently while milestones earned by this mutation
            // still register as newly earned in EvaluateUnlocks.
            bool migratedLegacy = false;
            if (document.UnlockedIds is null)
            {
                var preStats = BuildUnlockStats(document);
                document.UnlockedIds = UnlockCatalog.EvaluateNewlyUnlocked(preStats, new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal))
                    .Select(u => u.Id)
                    .ToList();
                document.ClaimableIds = [];
                migratedLegacy = true;
            }
            var update = apply(document);
            if (update == Update.Changed || (migratedLegacy && update != Update.Denied))
                Write(document, validPrimary);
            ApplyLoadedDocument(document, allowRetroactive: false);
            _lastFault = null;
            return update != Update.Denied;
        }
        catch (Exception ex) when (IsFileFault(ex))
        {
            ReportFault(ex);
            return false;
        }
    }

    private (ProfileDocument Document, bool ValidPrimary) Read()
    {
        var primary = ReadFile(_primary);
        if (primary.Document is { } live)
            return (live, true);
        var backup = ReadFile(_backup);
        if (backup.Document is { } saved)
        {
            if (primary.Error is not null)
                ReportFault(primary.Error);
            return (saved, false);
        }
        if (primary.Error is null && backup.Error is null)
            return (new ProfileDocument { UnlockedIds = [], ClaimableIds = [] }, false);
        throw new InvalidDataException("No valid Survivor profile or backup is available.",
            primary.Error ?? backup.Error);
    }

    private static (ProfileDocument? Document, Exception? Error) ReadFile(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            // A newer schema may have removed fields that are required in ours.
            // Check its version before typed deserialization can classify it as corrupt.
            using var json = JsonDocument.Parse(stream);
            var root = json.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("schemaVersion", out var version) &&
                version.ValueKind == JsonValueKind.Number && version.TryGetInt64(out var schema) && schema > CurrentSchema)
                throw new IOException($"Survivor profile schema {schema} is newer than supported schema {CurrentSchema}.");
            var document = root.Deserialize<ProfileDocument>(Json);
            if (document is null || !document.Valid)
                throw new InvalidDataException($"Invalid profile at {path}.");
            return (document, null);
        }
        catch (FileNotFoundException) { return (null, null); }
        catch (DirectoryNotFoundException) { return (null, null); }
        // Only confirmed content failures may recover from a backup. I/O and access
        // errors propagate to Refresh/Mutate so a healthy but locked profile stays intact.
        catch (Exception ex) when (ex is JsonException or InvalidDataException) { return (null, ex); }
    }

    private void Write(ProfileDocument document, bool validPrimary)
    {
        string temporary = Path.Combine(_directory, $"survivors.profile.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, document, Json);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(_primary))
                File.Replace(temporary, _primary, validPrimary ? _backup : null);
            else
                File.Move(temporary, _primary);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private void ReportFault(Exception exception)
    {
        string message = $"{exception.GetType().Name}: {exception.Message}";
        if (message != _lastFault)
            _log($"profile error: {message}");
        _lastFault = message;
    }

    private static bool IsFileFault(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;

    private enum Update { Changed, Unchanged, Denied }

    /// <summary>
    /// On-disk profile (schema 1). <see cref="Ranks"/> holds every upgrade by catalog id. The six original upgrades are
    /// also written to their legacy top-level fields so an older build can still read and update the file; when an
    /// older build rewrites it, the <c>ranks</c> map is dropped and the legacy fields are read back instead.
    /// </summary>
    private sealed class ProfileDocument
    {
        private static readonly string[] LegacyIds =
            [MetaIds.Might, MetaIds.Haste, MetaIds.Area, MetaIds.Magnetism, MetaIds.Fortune, MetaIds.Vitality];

        [JsonRequired] public int SchemaVersion { get; set; } = CurrentSchema;
        [JsonRequired] public long Currency { get; set; }
        [JsonRequired] public int Might { get; set; }
        // Optional fields preserve backward compatibility with existing v1 profile JSON files.
        public int Haste { get; set; }
        public int Area { get; set; }
        [JsonRequired] public int Magnetism { get; set; }
        [JsonRequired] public int Fortune { get; set; }
        public int Vitality { get; set; }
        public Dictionary<string, int>? Ranks { get; set; }
        [JsonRequired] public List<Guid> CompletedRuns { get; set; } = [];
        public int Dry3 { get; set; }
        public int Dry5 { get; set; }
        public int MimicKills { get; set; }
        public long BestRunGold { get; set; }
        public int TotalBossesDefeated { get; set; }
        public int TotalVictories { get; set; }
        public long BestWagerWin { get; set; }
        public int TotalKills { get; set; }
        public int TotalChestsOpened { get; set; }
        public int TotalEvolutions { get; set; }
        public int TotalRunesPurchased { get; set; }
        public int BestSurvivalSeconds { get; set; }
        public int BestLevel { get; set; }
        public int BestSingleRunKills { get; set; }
        public int BestSingleRunEvolutions { get; set; }
        public List<string>? UnlockedIds { get; set; }
        public List<string>? ClaimableIds { get; set; }
        public List<string>? StageMusicIds { get; set; }
        public int HighestDifficultyUnlocked { get; set; }
        public int? HighestDifficultyCleared { get; set; }

        public int GetRank(string id)
        {
            if (Ranks is not null && Ranks.TryGetValue(id, out int rank)) return rank;
            return id switch
            {
                MetaIds.Might => Might,
                MetaIds.Haste => Haste,
                MetaIds.Area => Area,
                MetaIds.Magnetism => Magnetism,
                MetaIds.Fortune => Fortune,
                MetaIds.Vitality => Vitality,
                _ => 0,
            };
        }

        public void SetRank(string id, int rank)
        {
            if (Ranks is null)
            {
                Ranks = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var legacy in LegacyIds)
                    if (GetRank(legacy) is > 0 and var value) Ranks[legacy] = value;
            }
            Ranks[id] = rank;
            switch (id)
            {
                case MetaIds.Might: Might = Math.Min(rank, MaxRank); break;
                case MetaIds.Haste: Haste = Math.Min(rank, MaxRank); break;
                case MetaIds.Area: Area = Math.Min(rank, MaxRank); break;
                case MetaIds.Magnetism: Magnetism = Math.Min(rank, MaxRank); break;
                case MetaIds.Fortune: Fortune = Math.Min(rank, MaxRank); break;
                case MetaIds.Vitality: Vitality = Math.Min(rank, MaxRank); break;
            }
        }

        internal MetaProfile Snapshot
        {
            get
            {
                var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var legacy in LegacyIds)
                    ranks[legacy] = GetRank(legacy);
                if (Ranks is not null)
                    foreach (var (id, rank) in Ranks)
                        ranks[id] = rank;
                return new MetaProfile(Currency, ranks);
            }
        }

        internal bool Valid => SchemaVersion == CurrentSchema && Currency >= 0 &&
            Might is >= 0 and <= MaxRank &&
            Haste is >= 0 and <= MaxRank &&
            Area is >= 0 and <= MaxRank &&
            Magnetism is >= 0 and <= MaxRank &&
            Fortune is >= 0 and <= MaxRank &&
            Vitality is >= 0 and <= MaxRank &&
            (Ranks is null || Ranks.All(r => !string.IsNullOrWhiteSpace(r.Key) && r.Value >= 0)) &&
            CompletedRuns is not null && !CompletedRuns.Contains(Guid.Empty) &&
            CompletedRuns.ToHashSet().Count == CompletedRuns.Count &&
            Dry3 >= 0 && Dry5 >= 0 && MimicKills >= 0 && BestRunGold >= 0 &&
            TotalBossesDefeated >= 0 && TotalVictories >= 0 && BestWagerWin >= 0 &&
            TotalKills >= 0 && TotalChestsOpened >= 0 && TotalEvolutions >= 0 && TotalRunesPurchased >= 0 &&
            BestSurvivalSeconds >= 0 && BestLevel >= 0 && BestSingleRunKills >= 0 && BestSingleRunEvolutions >= 0;
    }
}
