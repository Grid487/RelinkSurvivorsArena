namespace ChaosSurvivors;

/// <summary>
/// One selectable Survivors stage music track. Every <see cref="EventName"/>, <see cref="EventId"/>, and
/// <see cref="DurationSeconds"/> is verified directly against Relink 2.1.1's <c>system/table/quest_bgm_event_list.tbl</c>
/// and <c>data/sound/bgm/BGM.bnk</c> Wwise MusicSwitch / MusicPlaylist HIRC data.
/// </summary>
internal readonly record struct StageMusicTrack(
    string Id,
    string Title,
    string Subtitle,
    string EventName,
    int EventId,
    float DurationSeconds);

internal static class StageMusicCatalog
{
    public const string DefaultId = "forgotten_sky";

    public static readonly StageMusicTrack[] All =
    [
        new("forgotten_sky",          "Forgotten Sky",                          "Chaos++ Survivors · Stage Default",     "BGM_Bt_ShinLB_A_Q",             270, 177.01f),
        new("tectonic_clash",         "Tectonic Clash",                         "Yggdrasil · Skyfarer Arena Default",    "BGM_Bt_QM044",                  263, 292.84f),
        new("bahamut_versa",          "End of Ragnarok",                        "Bahamut Versa",                         "BGM_Bt_BahamutAlter_Loop",       52, 626.02f),
        new("proto_bahamut",          "Wings of Terror",                        "Proto Bahamut",                         "BGM_Bt_BahamutProto_A",          54, 153.75f),
        new("lucilius_1",             "The Watershed Moment",                   "Lucilius · The Final Vision I",         "BGM_Bt_QM026",                  230, 182.88f),
        new("lucilius_2",             "Illuminated World",                      "Lucilius · The Final Vision II",        "BGM_Bt_QM027",                  231, 360.88f),
        new("zero_1",                 "Zero: Dawn",                             "Zero · Lucilius Phase I",               "BGM_Bt_QM028",                  232, 288.77f),
        new("zero_2",                 "Morning Light Hymnus",                   "Zero · Lucilius Phase II",              "BGM_Bt_QM029",                  233, 347.26f),
        new("paradise_lost",          "Paradise Lost",                          "Lucilius · Dark Rapture",               "BGM_Bt_QM033",                  238, 364.58f),
        new("id_revelation",          "Divine Revelation",                      "Id · Versa of Ragnarok",                "BGM_Bt_Ido6st_B",               108, 237.27f),
        new("gallanza_maglielle",     "Alpha Wolf and Bladecaller Pt. 2",       "Gallanza & Maglielle",                  "BGM_Bt_FourEmperorsDramatic_B",  99, 141.75f),
        new("seofon_tweyen",          "White Wind, White Wall",                 "Seofon & Tweyen",                       "BGM_Bt_WhiteWind",              124, 215.15f),
        new("eternal_conflux",        "Conflux of Fate",                        "Eternals · Clash of Blades",            "BGM_Bt_KM002",                  204, 247.50f),
        new("pyet_a",                 "Burning Out the Blue",                   "Pyet-A · Artificial Primal",            "BGM_Bt_BurningOutTheBlue",       70, 363.48f),
        new("excavallion",            "Excavallion, Fortification Primal Pt. 3","Excavallion",                           "BGM_Bt_Excalion_C",              93, 156.00f),
        new("angra_mainyu",           "Final Judgment",                         "Angra Mainyu · Gateway Primal",         "BGM_Bt_AngraMainyu_C",           47, 279.40f),
        new("behemoth",               "Existence (New King Mix)",               "Behemoth · New King",                   "BGM_Bt_KM006",                  207, 293.89f),
        new("vow_and_promise",        "Vow and Promise",                        "Id · Pillar of Vayoi",                  "BGM_Bt_Ido6st_A",               107, 147.10f),
        new("the_last_battle",        "The Last Battle",                        "Bahamut Versa · Final Clash",           "BGM_Bt_ShinLB_HL",              196, 274.86f),
        new("order_of_the_new_world", "Order of the New World",                 "The World · Phase I",                   "BGM_Bt_QM003",                  199, 256.00f),
        new("new_world_order",        "New World Order",                        "The World · Phase II",                  "BGM_Bt_QM004",                  200, 340.01f),
        new("revenge_of_the_ooze",    "Revenge of the Ooze",                    "Chaos+ · Slime Quest",                  "BGM_Bt_QM035B",                 253, 162.51f),
    ];

    public static StageMusicTrack Default => All[0];

    public static StageMusicTrack? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        for (int i = 0; i < All.Length; i++)
            if (All[i].Id.Equals(id, StringComparison.OrdinalIgnoreCase))
                return All[i];
        return null;
    }

    public static int IndexOf(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return -1;
        for (int i = 0; i < All.Length; i++)
            if (All[i].Id.Equals(id, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    public static string[] NormalizeSelection(IEnumerable<string>? ids)
    {
        if (ids is null) return [DefaultId];
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var valid = new List<string>(All.Length);
        foreach (var raw in ids)
        {
            if (Find(raw) is { } track && seen.Add(track.Id))
                valid.Add(track.Id);
        }
        return valid.Count > 0 ? [.. valid] : [DefaultId];
    }

    public static string FormatDuration(float seconds)
    {
        int whole = Math.Max(1, (int)MathF.Round(seconds));
        return $"{whole / 60}:{whole % 60:00}";
    }
}

/// <summary>
/// Boundary-guarded Fisher-Yates shuffle bag for Survivors stage BGM rotation.
/// When only one track is selected, it never rotates and lets Wwise loop that track indefinitely.
/// When multiple tracks are selected, each track plays for its verified Wwise duration before
/// advancing to the next shuffled track without back-to-back repeats across bag refills.
/// </summary>
internal sealed class StageMusicPlaylist
{
    // Audio keeps playing through frame hitches, so music steps use a wider bound than the 0.5 s simulation clamp.
    internal const double MaxStepSeconds = 5.0;

    private readonly List<StageMusicTrack> _pool = [];
    private readonly List<StageMusicTrack> _bag = [];
    private string? _lastTrackId;
    private StageMusicTrack? _pendingNext;

    public StageMusicTrack Current { get; private set; } = StageMusicCatalog.Default;
    public IReadOnlyList<StageMusicTrack> Pool => _pool;
    public double ElapsedSeconds { get; private set; }
    public bool Active { get; private set; }

    public StageMusicTrack BeginRun(IEnumerable<string>? selectedIds, RunRandom rng)
    {
        _pool.Clear();
        _bag.Clear();
        foreach (var id in StageMusicCatalog.NormalizeSelection(selectedIds))
        {
            if (StageMusicCatalog.Find(id) is { } track)
                _pool.Add(track);
        }
        if (_pool.Count == 0)
            _pool.Add(StageMusicCatalog.Default);

        _lastTrackId = null;
        _pendingNext = null;
        RefillBag(rng);
        Current = PopNext(rng);
        ElapsedSeconds = 0;
        Active = true;
        return Current;
    }

    public void Reset()
    {
        _pool.Clear();
        _bag.Clear();
        _lastTrackId = null;
        _pendingNext = null;
        Current = StageMusicCatalog.Default;
        ElapsedSeconds = 0;
        Active = false;
    }

    public bool Advance(double deltaSeconds, RunRandom rng, out StageMusicTrack? nextTrack) =>
        Advance(deltaSeconds, rng, null, out nextTrack);

    /// <summary>
    /// Advances the real-time clock. When the current track finishes, the next bag entry is held pending and
    /// offered to <paramref name="tryPlay"/>: the track, bag and clock commit only when it plays successfully,
    /// so a failed Wwise call never skips a track or drops the current override.
    /// </summary>
    public bool Advance(double deltaSeconds, RunRandom rng, Func<StageMusicTrack, bool>? tryPlay, out StageMusicTrack? nextTrack)
    {
        nextTrack = null;
        if (!Active || _pool.Count <= 1 || !double.IsFinite(deltaSeconds) || deltaSeconds <= 0)
            return false;

        ElapsedSeconds = Math.Min(Current.DurationSeconds, ElapsedSeconds + Math.Min(MaxStepSeconds, deltaSeconds));
        if (ElapsedSeconds < Current.DurationSeconds)
            return false;

        var next = _pendingNext ??= PeekNext(rng);
        if (tryPlay is not null && !tryPlay(next))
            return false;

        _bag.RemoveAt(_bag.Count - 1);
        Current = next;
        _lastTrackId = Current.Id;
        _pendingNext = null;
        ElapsedSeconds = 0;
        nextTrack = Current;
        return true;
    }

    public StageMusicTrack SkipNext(RunRandom rng)
    {
        _pendingNext = null;
        if (!Active || _pool.Count <= 1)
            return Current;
        ElapsedSeconds = 0;
        Current = PopNext(rng);
        return Current;
    }

    private StageMusicTrack PeekNext(RunRandom rng)
    {
        if (_bag.Count == 0)
            RefillBag(rng);
        return _bag[^1];
    }

    private StageMusicTrack PopNext(RunRandom rng)
    {
        if (_pool.Count == 1)
        {
            _lastTrackId = _pool[0].Id;
            return _pool[0];
        }
        if (_bag.Count == 0)
            RefillBag(rng);
        int last = _bag.Count - 1;
        var track = _bag[last];
        _bag.RemoveAt(last);
        _lastTrackId = track.Id;
        return track;
    }

    private void RefillBag(RunRandom rng)
    {
        _bag.Clear();
        _bag.AddRange(_pool);
        for (int i = _bag.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
        }
        // Prevent back-to-back repeat across bag refill boundary (top of stack is _bag[^1]).
        if (_bag.Count > 1 && _lastTrackId is not null &&
            _bag[^1].Id.Equals(_lastTrackId, StringComparison.OrdinalIgnoreCase))
        {
            int swapIdx = rng.Next(_bag.Count - 1);
            (_bag[^1], _bag[swapIdx]) = (_bag[swapIdx], _bag[^1]);
        }
    }
}
