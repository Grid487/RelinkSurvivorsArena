using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using System.Text;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

// NativeUi kit (shared by Playable Bosses, Skyfarer Arena and Chaos Survivors; keep the copies identical apart from the
// namespace). It draws Relink's own UI sprites inside the ImGui overlay. Pixels are read at runtime, read-only, from the
// user's data.i / data.N archives; the mod ships only the sprite rectangles (native_ui_catalog.tsv). No game texture is
// redistributed.

/// <summary>Read-only access to files in the game's <c>data.i</c> index and <c>data.N</c> archives.</summary>
internal sealed class GameArchive : IDisposable
{
    public readonly record struct Entry(int DataFile, long ChunkOffset, int CompressedSize, int UncompressedSize, int OffsetInChunk, int Size)
    {
        public bool Compressed => CompressedSize != UncompressedSize;
    }

    private readonly string _dir;
    private readonly byte[] _index;
    private readonly int _hashes, _hashCount, _map, _chunks, _chunkCount;
    private readonly Dictionary<int, FileStream> _streams = new();
    private readonly object _gate = new();
    private (int DataFile, long ChunkOffset, byte[] Data)? _lastChunk;

    private GameArchive(string dir, byte[] index, int hashes, int hashCount, int map, int chunks, int chunkCount)
    {
        _dir = dir; _index = index; _hashes = hashes; _hashCount = hashCount; _map = map; _chunks = chunks; _chunkCount = chunkCount;
    }

    /// <summary>Finds the game folder (the one holding data.i) from a list of candidate folders and their parents.</summary>
    public static string? FindGameDir(params string?[] starts)
    {
        foreach (var start in starts)
        {
            if (string.IsNullOrEmpty(start)) continue;
            var dir = new DirectoryInfo(Path.GetFullPath(start));
            for (var depth = 0; dir is not null && depth < 8; depth++, dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "data.i"))) return dir.FullName;
        }
        return null;
    }

    public static GameArchive? TryOpen(string? gameDir)
    {
        if (string.IsNullOrEmpty(gameDir)) return null;
        var path = Path.Combine(gameDir, "data.i");
        if (!File.Exists(path)) return null;
        byte[] bytes;
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            bytes = new byte[fs.Length];
            fs.ReadExactly(bytes);
        }
        var s = bytes.AsSpan();
        if (s.Length < 32) return null;
        var root = (int)BinaryPrimitives.ReadUInt32LittleEndian(s);
        if (root < 0 || root + 4 > s.Length) return null;
        var vt = root - BinaryPrimitives.ReadInt32LittleEndian(s.Slice(root, 4));
        if (vt < 0 || vt + 4 > s.Length) return null;
        var vtLen = BinaryPrimitives.ReadUInt16LittleEndian(s.Slice(vt, 2));

        bool Vec(int field, out int start, out int count)
        {
            start = count = 0;
            var fo = vt + 4 + field * 2;
            if (fo < 0 || fo + 2 > vt + vtLen || fo + 2 > bytes.Length) return false;
            var off = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(fo, 2));
            if (off == 0) return false;
            var val = root + off;
            if (val < 0 || val + 4 > bytes.Length) return false;
            var vec = val + (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(val, 4));
            if (vec < 0 || vec + 4 > bytes.Length) return false;
            count = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(vec, 4));
            start = vec + 4;
            return count >= 0;
        }

        if (!Vec(3, out var hashes, out var hashCount) || !Vec(4, out var map, out var mapCount) || !Vec(5, out var chunks, out var chunkCount))
            return null;
        if (hashCount == 0 || mapCount < hashCount || hashes + (long)hashCount * 8 > s.Length ||
            map + (long)mapCount * 12 > s.Length || chunks + (long)chunkCount * 24 > s.Length)
            return null;
        return new GameArchive(gameDir, bytes, hashes, hashCount, map, chunks, chunkCount);
    }

    public bool TryFind(string relPath, out Entry entry)
    {
        entry = default;
        var target = XxHash64(Encoding.ASCII.GetBytes(relPath.ToLowerInvariant()));
        var s = _index.AsSpan();
        int lo = 0, hi = _hashCount - 1, found = -1;
        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) >> 1);
            var h = BinaryPrimitives.ReadUInt64LittleEndian(s.Slice(_hashes + mid * 8, 8));
            if (h == target) { found = mid; break; }
            if (h < target) lo = mid + 1; else hi = mid - 1;
        }
        if (found < 0) return false;
        var m = s.Slice(_map + found * 12, 12);
        var chunk = BinaryPrimitives.ReadUInt32LittleEndian(m);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(m.Slice(4, 4));
        var offIn = BinaryPrimitives.ReadUInt32LittleEndian(m.Slice(8, 4));
        if (chunk >= (uint)_chunkCount || size > int.MaxValue) return false;
        var c = s.Slice(_chunks + (int)chunk * 24, 24);
        var chunkOff = BinaryPrimitives.ReadUInt64LittleEndian(c);
        var comp = BinaryPrimitives.ReadUInt32LittleEndian(c.Slice(8, 4));
        var unc = BinaryPrimitives.ReadUInt32LittleEndian(c.Slice(12, 4));
        const uint MaxChunkBytes = 256u * 1024 * 1024;
        if (comp > MaxChunkBytes || unc > MaxChunkBytes || (ulong)offIn + size > unc || chunkOff > long.MaxValue) return false;
        entry = new Entry(c[22], (long)chunkOff, (int)comp, (int)unc, (int)offIn, (int)size);
        return true;
    }

    /// <summary>Reads <paramref name="dst"/>.Length bytes at <paramref name="offset"/> inside the file.</summary>
    public bool ReadRange(in Entry e, long offset, Span<byte> dst)
    {
        if (offset < 0 || offset + dst.Length > e.Size) return false;
        lock (_gate)
        {
            if (e.Compressed)
            {
                var data = Chunk(e);
                if (data is null) return false;
                data.AsSpan(e.OffsetInChunk + (int)offset, dst.Length).CopyTo(dst);
                return true;
            }
            var fs = Stream(e.DataFile);
            if (fs is null) return false;
            fs.Position = e.ChunkOffset + e.OffsetInChunk + offset;
            fs.ReadExactly(dst);
            return true;
        }
    }

    public byte[]? Read(string relPath)
    {
        if (!TryFind(relPath, out var e) || e.Size > 256 * 1024 * 1024) return null;
        var buf = new byte[e.Size];
        return ReadRange(e, 0, buf) ? buf : null;
    }

    private FileStream? Stream(int num)
    {
        if (_streams.TryGetValue(num, out var fs)) return fs;
        var path = Path.Combine(_dir, $"data.{num}");
        if (!File.Exists(path)) return null;
        fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16);
        _streams[num] = fs;
        return fs;
    }

    private byte[]? Chunk(in Entry e)
    {
        if (_lastChunk is { } last && last.DataFile == e.DataFile && last.ChunkOffset == e.ChunkOffset) return last.Data;
        var fs = Stream(e.DataFile);
        if (fs is null || e.ChunkOffset < 0 || e.ChunkOffset + e.CompressedSize > fs.Length) return null;
        var comp = new byte[e.CompressedSize];
        fs.Position = e.ChunkOffset;
        fs.ReadExactly(comp);
        var data = new byte[e.UncompressedSize];
        if (Lz4Decode(comp, data) != data.Length) return null;
        _lastChunk = (e.DataFile, e.ChunkOffset, data);
        return data;
    }

    /// <summary>LZ4 block format decoder (the archive's chunk compression).</summary>
    internal static int Lz4Decode(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        int si = 0, di = 0;
        while (si < src.Length)
        {
            int token = src[si++];
            int lit = token >> 4;
            if (lit == 15)
            {
                int b;
                do
                {
                    if (si >= src.Length) return -1;
                    b = src[si++];
                    lit += b;
                    if (lit < 0) return -1;
                } while (b == 255);
            }
            if (lit > dst.Length - di || lit > src.Length - si) return -1;
            src.Slice(si, lit).CopyTo(dst.Slice(di));
            si += lit; di += lit;
            if (si >= src.Length) break;
            if (si + 2 > src.Length) return -1;
            int off = src[si] | (src[si + 1] << 8);
            si += 2;
            int len = token & 15;
            if (len == 15)
            {
                int b;
                do
                {
                    if (si >= src.Length) return -1;
                    b = src[si++];
                    len += b;
                    if (len < 0) return -1;
                } while (b == 255);
            }
            len += 4;
            int from = di - off;
            if (off == 0 || from < 0 || len > dst.Length - di) return -1;
            for (int i = 0; i < len; i++) dst[di + i] = dst[from + i];
            di += len;
        }
        return di;
    }

    internal static ulong XxHash64(ReadOnlySpan<byte> data)
    {
        const ulong P1 = 0x9E3779B185EBCA87UL, P2 = 0xC2B2AE3D27D4EB4FUL, P3 = 0x165667B19E3779F9UL, P4 = 0x85EBCA77C2B2AE63UL, P5 = 0x27D4EB2F165667C5UL;
        static ulong Round(ulong acc, ulong input) => BitOperations.RotateLeft(acc + input * P2, 31) * P1;
        static ulong Merge(ulong acc, ulong val) => (acc ^ Round(0, val)) * P1 + P4;
        int n = data.Length, p = 0;
        ulong h;
        if (n >= 32)
        {
            ulong v1, v2, v3, v4;
            unchecked { v1 = P1 + P2; v2 = P2; v3 = 0UL; v4 = 0UL - P1; }
            while (p <= n - 32)
            {
                v1 = Round(v1, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
                v2 = Round(v2, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
                v3 = Round(v3, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
                v4 = Round(v4, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))); p += 8;
            }
            h = BitOperations.RotateLeft(v1, 1) + BitOperations.RotateLeft(v2, 7) + BitOperations.RotateLeft(v3, 12) + BitOperations.RotateLeft(v4, 18);
            h = Merge(h, v1); h = Merge(h, v2); h = Merge(h, v3); h = Merge(h, v4);
        }
        else h = P5;
        h += (ulong)n;
        while (p <= n - 8) { h = BitOperations.RotateLeft(h ^ Round(0, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(p, 8))), 27) * P1 + P4; p += 8; }
        if (p <= n - 4) { h = BitOperations.RotateLeft(h ^ (BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(p, 4)) * P1), 23) * P2 + P3; p += 4; }
        while (p < n) { h = BitOperations.RotateLeft(h ^ (data[p] * P5), 11) * P1; p++; }
        h ^= h >> 33; h *= P2; h ^= h >> 29; h *= P3; h ^= h >> 32;
        return h;
    }

    /// <summary>Texture layout of a <c>.wtb</c> (WTB container around a DDS).</summary>
    internal readonly record struct TexInfo(int Width, int Height, uint Format, long DataOffset, int BlockDim, int BlockBytes)
    {
        public int BlocksX => (Width + BlockDim - 1) / BlockDim;
        public long RowBytes => (long)BlocksX * BlockBytes;
    }

    public bool TryReadTexInfo(in Entry e, out TexInfo info)
    {
        info = default;
        Span<byte> head = stackalloc byte[32];
        if (!ReadRange(e, 0, head) || BinaryPrimitives.ReadUInt32LittleEndian(head) != 0x00425457u) return false;
        var offTable = BinaryPrimitives.ReadUInt32LittleEndian(head.Slice(12, 4));
        Span<byte> word = stackalloc byte[4];
        if (!ReadRange(e, offTable, word)) return false;
        long tex = BinaryPrimitives.ReadUInt32LittleEndian(word);
        Span<byte> dds = stackalloc byte[148];
        if (!ReadRange(e, tex, dds) || BinaryPrimitives.ReadUInt32LittleEndian(dds) != 0x20534444u) return false;
        var height = (int)BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(12, 4));
        var width = (int)BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(16, 4));
        var fourCc = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(84, 4));
        uint format; long data;
        if (fourCc == 0x30315844u) { format = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(128, 4)); data = tex + 148; }
        else
        {
            format = fourCc switch
            {
                0x31545844u => 71u, // DXT1
                0x35545844u => 77u, // DXT5
                0x31495441u => 80u, // ATI1
                0x32495441u => 83u, // ATI2
                _ => 0u,
            };
            data = tex + 128;
        }
        var (dim, bytes) = format switch
        {
            98 or 99 or 77 or 78 or 83 or 74 or 75 or 95 or 96 => (4, 16),
            71 or 72 or 80 => (4, 8),
            28 or 29 or 87 or 91 => (1, 4),
            _ => (0, 0),
        };
        if (dim == 0 || width <= 0 || height <= 0 || width > 16384 || height > 16384) return false;
        info = new TexInfo(width, height, format, data, dim, bytes);
        return data + info.RowBytes * ((height + dim - 1) / dim) <= e.Size;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var s in _streams.Values) { try { s.Dispose(); } catch { } }
            _streams.Clear();
            _lastChunk = null;
        }
    }
}

/// <summary>
/// Loads named sprites from Relink's UI atlases into small packed sheets (copied block-for-block, no re-encoding) and
/// draws them with ImGui. Disk reads run on one background task; textures are created on the render thread in
/// <see cref="Upload"/>. Every draw call returns false while its sprite is not ready so callers can fall back.
/// </summary>
internal sealed unsafe class NativeUiKit : IDisposable
{
    public readonly record struct Sprite(nint Srv, Vector2 Uv0, Vector2 Uv1, Vector2 Frame, Vector4 Pad, Vector4 Border, bool Additive)
    {
        /// <summary>Size of the trimmed image in 1080p pixels.</summary>
        public Vector2 Image => new(Frame.X - Pad.X - Pad.Z, Frame.Y - Pad.Y - Pad.W);
    }

    private sealed record Entry(int Atlas, float U0, float V0, float U1, float V1, Vector2 Frame, Vector4 Pad, Vector4 Border);
    private sealed record Catalog(Dictionary<string, Entry> Sprites, string[] Atlases, (int W, int H)[] BaseSize);
    private sealed class Sheet
    {
        public required byte[] Data; public int W, H; public uint Format; public int BlockDim, BlockBytes; public bool Additive;
        public readonly List<(string Name, Entry E, Vector2 Uv0, Vector2 Uv1)> Sprites = new();
    }

    private static Catalog? s_catalog;
    private static readonly object s_catalogGate = new();

    private readonly ConcurrentDictionary<string, Sprite> _ready = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _requested = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _requests = new();
    private readonly ConcurrentQueue<Sheet> _sheets = new();
    private readonly List<nint> _textures = new();
    private readonly HashSet<nint> _additive = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _stop = new();
    private readonly bool _baseTier;
    private readonly List<string> _hiRes = new();   // names or "prefix*" always loaded from the 2x atlas
    private static readonly HashSet<string> s_forceAdditive = new(StringComparer.Ordinal)
    {
        // Result-screen chest effects are additive glows on black but lack the "_add" suffix.
        "rslt_cmn_icon_box_effect01", "rslt_cmn_icon_box_effect02", "rslt_cmn_icon_box_effect03",
    };
    private readonly GameArchive? _archive;
    private bool _faultLogged;

    /// <summary>True when the archive and catalog are usable (sprites may still be loading).</summary>
    public bool Available { get; }
    public int LoadedCount => _ready.Count;
    /// <summary>Sprites requested but not ready yet (includes names that will never load, e.g. unknown ones).</summary>
    public int PendingCount => Math.Max(0, _requested.Count - _ready.Count);
    /// <summary>The kit's archive reader (thread-safe), shared with <see cref="NativeSdfFont"/>.</summary>
    public GameArchive? Archive => _archive;

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    /// <summary>Primary screen height / 1080, for picking the 1x or 2x atlas tier when no back-buffer size is known yet.</summary>
    public static float ScreenScale()
    {
        try { var h = GetSystemMetrics(1); return h > 0 ? h / 1080f : 1f; } catch { return 1f; }
    }

    public NativeUiKit(string? gameDir, float displayScale)
    {
        _baseTier = displayScale > 1.2f;
        try
        {
            _archive = GameArchive.TryOpen(gameDir);
            var cat = _archive is null ? null : LoadCatalog(_archive);
            Available = _archive is not null && cat is not null;
            if (Available) Task.Run(Worker);
            else Log.Warn($"NativeUi: {(_archive is null ? $"data.i not found under {gameDir}" : "sprite catalog missing")}; using drawn fallbacks");
        }
        catch (Exception ex)
        {
            Log.Warn($"NativeUi: unavailable ({ex.GetType().Name}: {ex.Message}); using drawn fallbacks");
        }
    }

    private static Catalog? LoadCatalog(GameArchive archive)
    {
        lock (s_catalogGate)
        {
            if (s_catalog is not null) return s_catalog;
            var asm = typeof(NativeUiKit).Assembly;
            var res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("native_ui_catalog.tsv", StringComparison.Ordinal));
            if (res is null) return null;
            using var reader = new StreamReader(asm.GetManifestResourceStream(res)!);
            var sprites = new Dictionary<string, Entry>(4096, StringComparer.Ordinal);
            var atlases = new List<string>();
            var sizes = new List<(int W, int H)>();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split('\t');
                if (f[0] == "A" && f.Length >= 5)
                {
                    atlases.Add(f[2]);
                    sizes.Add((int.Parse(f[3], inv), int.Parse(f[4], inv)));
                }
                else if (f[0] == "S" && f.Length >= 17)
                {
                    float F(int i) => float.Parse(f[i], inv);
                    sprites[f[2]] = new Entry(int.Parse(f[1], inv), F(3), F(4), F(5), F(6), new Vector2(F(7), F(8)),
                        new Vector4(F(9), F(10), F(11), F(12)), new Vector4(F(13), F(14), F(15), F(16)));
                }
            }
            // Refresh live UVs/frames directly from each atlas's ui/atlas/<name>.tex.texb in data.i so game patches
            // that repack UI atlases never sample stale sprite rectangles.
            var liveAtlases = 0;
            for (var i = 0; i < atlases.Count; i++)
            {
                var raw = archive.Read($"ui/atlas/{atlases[i]}.tex.texb");
                if (raw is not null && TryParseTexb(raw, i, out var liveSize, sprites))
                {
                    sizes[i] = liveSize;
                    liveAtlases++;
                }
            }
            Log.Info($"NativeUi: catalog ready ({sprites.Count} sprites, {liveAtlases}/{atlases.Count} live .tex.texb atlases)");
            s_catalog = new Catalog(sprites, atlases.ToArray(), sizes.ToArray());
            return s_catalog;
        }
    }

    private static bool TryParseTexb(byte[] buf, int atlasIdx, out (int W, int H) size, Dictionary<string, Entry> dst)
    {
        size = default;
        var s = buf.AsSpan();
        if (s.Length < 8) return false;
        static bool Rel(ReadOnlySpan<byte> b, int baseOff, int idx, out int target)
        {
            target = 0;
            var pos = baseOff + idx * 4;
            if (pos < 0 || pos + 4 > b.Length) return false;
            var t = (long)baseOff + BinaryPrimitives.ReadInt32LittleEndian(b.Slice(pos, 4));
            if (t < 0 || t >= b.Length) return false;
            target = (int)t;
            return true;
        }
        static bool ReadF4(ReadOnlySpan<byte> b, int off, out float a, out float c, out float d, out float e)
        {
            a = c = d = e = 0f;
            if (off < 0 || off + 16 > b.Length) return false;
            a = BinaryPrimitives.ReadSingleLittleEndian(b.Slice(off, 4));
            c = BinaryPrimitives.ReadSingleLittleEndian(b.Slice(off + 4, 4));
            d = BinaryPrimitives.ReadSingleLittleEndian(b.Slice(off + 8, 4));
            e = BinaryPrimitives.ReadSingleLittleEndian(b.Slice(off + 12, 4));
            return float.IsFinite(a) && float.IsFinite(c) && float.IsFinite(d) && float.IsFinite(e);
        }

        var root = (int)BinaryPrimitives.ReadUInt32LittleEndian(s);
        if (root < 0 || !Rel(s, root, 0, out var rSchema) || rSchema + 4 > s.Length) return false;
        var rCnt = BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(rSchema, 4));
        if (rCnt == 0 || rCnt > 32 || rSchema + 4 + rCnt * 4 > s.Length) return false;
        int sizeOff = -1, vecOff = -1;
        for (var i = 0; i < (int)rCnt; i++)
        {
            var h = BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(rSchema + 4 + i * 4, 4));
            if (!Rel(s, root, i + 1, out var fieldOff)) return false;
            if (h == 0xe69dcb46u) sizeOff = fieldOff;      // Size
            else if (h == 0xf638659du) vecOff = fieldOff; // Sprites
        }
        if (sizeOff < 0 || sizeOff + 8 > s.Length || vecOff < 0 || vecOff + 4 > s.Length) return false;
        var aw = BinaryPrimitives.ReadSingleLittleEndian(s.Slice(sizeOff, 4));
        var ah = BinaryPrimitives.ReadSingleLittleEndian(s.Slice(sizeOff + 4, 4));
        if (!float.IsFinite(aw) || !float.IsFinite(ah) || aw < 1f || ah < 1f || aw > 16384f || ah > 16384f) return false;
        var nSprites = BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(vecOff, 4));
        if (nSprites == 0 || nSprites > 65536 || vecOff + 4 + (long)nSprites * 4 > s.Length) return false;

        var parsed = new List<(string Name, Entry E)>((int)nSprites);
        for (var k = 0; k < (int)nSprites; k++)
        {
            if (!Rel(s, vecOff, k + 1, out var sp) || !Rel(s, sp, 0, out var sSchema) || sSchema + 4 > s.Length) return false;
            var sCnt = BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(sSchema, 4));
            if (sCnt == 0 || sCnt > 32 || sSchema + 4 + sCnt * 4 > s.Length) return false;
            string? name = null;
            Vector2 frame = default;
            Vector4 pad = default, border = default;
            float u0 = 0, v0 = 0, u1 = 0, v1 = 0;
            bool hasRect = false, hasUv = false;
            for (var j = 0; j < (int)sCnt; j++)
            {
                var sh = BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(sSchema + 4 + j * 4, 4));
                if (!Rel(s, sp, j + 1, out var fOff)) return false;
                switch (sh)
                {
                    case 0x31be5c4du: // Name
                        if (fOff + 4 > s.Length) return false;
                        var nLen = BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(fOff, 4));
                        if (nLen == 0 || nLen > 256 || fOff + 4 + nLen > s.Length) return false;
                        name = Encoding.UTF8.GetString(s.Slice(fOff + 4, (int)nLen));
                        break;
                    case 0x2fe9e963u: // Rect (x, y, w, h in 2x base px)
                        if (!ReadF4(s, fOff, out _, out _, out var rw, out var rh)) return false;
                        frame = new Vector2(rw * 0.5f, rh * 0.5f);
                        hasRect = true;
                        break;
                    case 0xbd6afedbu: // Padding (left, bottom, right, top)
                        if (!ReadF4(s, fOff, out var pl, out var pb, out var pr, out var pt)) return false;
                        pad = new Vector4(pl * 0.5f, pt * 0.5f, pr * 0.5f, pb * 0.5f);
                        break;
                    case 0xe94449c7u: // Border (left, bottom, right, top)
                        if (!ReadF4(s, fOff, out var bl, out var bb, out var br, out var bt)) return false;
                        border = new Vector4(bl * 0.5f, bt * 0.5f, br * 0.5f, bb * 0.5f);
                        break;
                    case 0xdad18d6au: // Uv (u0, vBottom0, u1, vBottom1)
                        if (!ReadF4(s, fOff, out u0, out var vb0, out u1, out var vb1)) return false;
                        v0 = 1f - vb1; v1 = 1f - vb0;
                        hasUv = true;
                        break;
                }
            }
            if (string.IsNullOrEmpty(name) || !hasRect || !hasUv || frame.X <= 0f || frame.Y <= 0f) continue;
            if (u0 < -0.001f || v0 < -0.001f || u1 > 1.001f || v1 > 1.001f || u1 <= u0 || v1 <= v0) continue;
            parsed.Add((name, new Entry(atlasIdx, u0, v0, u1, v1, frame, pad, border)));
        }
        if (parsed.Count == 0) return false;
        size = ((int)MathF.Round(aw), (int)MathF.Round(ah));
        foreach (var (name, e) in parsed) dst[name] = e;
        return true;
    }

    /// <summary>The atlas a sprite is in and its trimmed rectangle there (u0, v0, u1, v1, top-down).</summary>
    public bool TryGetAtlasRect(string name, out string atlas, out Vector4 uv)
    {
        (atlas, uv) = ("", default);
        if (!Available || s_catalog is not { } catalog || !catalog.Sprites.TryGetValue(name, out var e)) return false;
        (atlas, uv) = (catalog.Atlases[e.Atlas], new Vector4(e.U0, e.V0, e.U1, e.V1));
        return true;
    }

    /// <summary>Queues sprites for loading. A name ending in '*' requests every catalog sprite with that prefix.</summary>
    public void Preload(params string[] names)
    {
        if (!Available || s_catalog is null) return;
        foreach (var n in names)
        {
            if (n.EndsWith('*'))
            {
                var prefix = n[..^1];
                foreach (var key in s_catalog.Sprites.Keys)
                    if (key.StartsWith(prefix, StringComparison.Ordinal)) Request(key, signal: false);
            }
            else Request(n, signal: false);
        }
        _signal.Release();
    }

    /// <summary>
    /// Loads matching sprites (names or "prefix*") from the 2x atlas even at 1080p, for sprites drawn well above their
    /// native size (for example a 64 px result-screen chest shown at 170 px). Call before they are first requested.
    /// </summary>
    public void PreferHiRes(params string[] names) { lock (_hiRes) _hiRes.AddRange(names); }

    private bool WantsHiRes(string name)
    {
        if (_baseTier) return true;
        lock (_hiRes)
            foreach (var p in _hiRes)
                if (p.EndsWith('*') ? name.StartsWith(p[..^1], StringComparison.Ordinal) : name == p) return true;
        return false;
    }

    private static bool IsAdditiveName(string name) =>
        name.Contains("_add", StringComparison.Ordinal) ||
        name.Contains("_glow", StringComparison.Ordinal) ||
        s_forceAdditive.Contains(name);

    public bool Known(string name) => s_catalog?.Sprites.ContainsKey(name) == true;

    private void Request(string name, bool signal = true)
    {
        if (!Available || !_requested.TryAdd(name, 0)) return;
        _requests.Enqueue(name);
        if (signal) _signal.Release();
    }

    public bool TryGet(string name, out Sprite sprite)
    {
        if (_ready.TryGetValue(name, out sprite)) return true;
        Request(name);
        return false;
    }

    public bool Ready(string name) => TryGet(name, out _);

    public bool IsAdditive(nint srv) => srv != 0 && _additive.Contains(srv);

    /// <summary>Render thread: turns finished sheets into textures. Returns the number uploaded.</summary>
    public int Upload(nint device, int max = 4)
    {
        var n = 0;
        while (n < max && _sheets.TryDequeue(out var sheet))
        {
            n++;
            fixed (byte* p = sheet.Data)
            {
                var desc = new Dx11.D3D11_TEXTURE2D_DESC
                {
                    Width = (uint)sheet.W, Height = (uint)sheet.H, MipLevels = 1, ArraySize = 1, Format = sheet.Format,
                    SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                    Usage = Dx11.D3D11_USAGE_DEFAULT, BindFlags = Dx11.D3D11_BIND_SHADER_RESOURCE,
                };
                var pitch = (uint)((sheet.W / sheet.BlockDim) * sheet.BlockBytes);
                var init = new Dx11.D3D11_SUBRESOURCE_DATA { pSysMem = (nint)p, SysMemPitch = pitch };
                nint tex = 0, srv = 0;
                if (Dx11.DeviceCreateTexture2D(device, &desc, &init, &tex) < 0 || tex == 0) { Fault("texture create failed"); continue; }
                var view = new Dx11.D3D11_SHADER_RESOURCE_VIEW_DESC { Format = sheet.Format, ViewDimension = Dx11.D3D11_SRV_DIMENSION_TEXTURE2D, MipLevels = 1 };
                var hr = Dx11.DeviceCreateShaderResourceView(device, tex, &view, &srv);
                Dx11.Release(tex);
                if (hr < 0 || srv == 0) { Fault("view create failed"); continue; }
                _textures.Add(srv);
                if (sheet.Additive) _additive.Add(srv);
                foreach (var (name, e, uv0, uv1) in sheet.Sprites)
                    _ready[name] = new Sprite(srv, uv0, uv1, e.Frame, e.Pad, e.Border, sheet.Additive);
            }
        }
        return n;
    }

    private void Worker()
    {
        var token = _stop.Token;
        while (!token.IsCancellationRequested)
        {
            try { _signal.Wait(token); } catch (OperationCanceledException) { return; }
            Thread.Sleep(15); // let a burst of first-frame requests gather into one sheet
            while (_signal.CurrentCount > 0) _signal.Wait(0);
            var batch = new List<string>();
            while (_requests.TryDequeue(out var n)) batch.Add(n);
            if (batch.Count == 0) continue;
            try { Build(batch); }
            catch (Exception ex) { Fault($"{ex.GetType().Name}: {ex.Message}"); }
        }
    }

    private void Build(List<string> names)
    {
        var cat = s_catalog!;
        var items = new List<(string Name, Entry E, GameArchive.TexInfo Tex, int X0, int Y0, int X1, int Y1, float Fx0, float Fy0, float Fx1, float Fy1, int AtlasIdx, bool Hi)>();
        var infos = new Dictionary<(int Atlas, bool Hi), (GameArchive.Entry Entry, GameArchive.TexInfo Tex)?>();
        foreach (var name in names)
        {
            if (!cat.Sprites.TryGetValue(name, out var e)) continue;
            var hi = WantsHiRes(name);
            if (!infos.TryGetValue((e.Atlas, hi), out var info))
            {
                var path = hi ? $"ui/atlas/{cat.Atlases[e.Atlas]}.wtb" : $"ui/fhd/atlas/{cat.Atlases[e.Atlas]}.wtb";
                info = null;
                if (_archive!.TryFind(path, out var ae) && _archive.TryReadTexInfo(ae, out var ti))
                {
                    var (bw, bh) = cat.BaseSize[e.Atlas];
                    var expect = hi ? (bw, bh) : (bw / 2, bh / 2);
                    if (ti.Width == expect.Item1 && ti.Height == expect.Item2) info = (ae, ti);
                    else Fault($"{path} is {ti.Width}x{ti.Height}, expected {expect.Item1}x{expect.Item2}");
                }
                infos[(e.Atlas, hi)] = info;
            }
            if (info is not { } ok) continue;
            var t = ok.Tex;
            float fx0 = e.U0 * t.Width, fy0 = e.V0 * t.Height, fx1 = e.U1 * t.Width, fy1 = e.V1 * t.Height;
            var d = t.BlockDim;
            int x0 = Math.Max(0, (int)MathF.Floor((fx0 - 1f) / d) * d), y0 = Math.Max(0, (int)MathF.Floor((fy0 - 1f) / d) * d);
            int x1 = Math.Min(t.Width, (int)MathF.Ceiling((fx1 + 1f) / d) * d), y1 = Math.Min(t.Height, (int)MathF.Ceiling((fy1 + 1f) / d) * d);
            if (x1 <= x0 || y1 <= y0) continue;
            items.Add((name, e, t, x0, y0, x1, y1, fx0, fy0, fx1, fy1, e.Atlas, hi));
        }
        if (items.Count == 0) return;

        // Group by pixel format and blend mode, then shelf-pack each group into sheets of at most 4096x4096.
        foreach (var group in items.GroupBy(i => (i.Tex.Format, Add: IsAdditiveName(i.Name))))
        {
            var list = group.OrderByDescending(i => i.Y1 - i.Y0).ThenByDescending(i => i.X1 - i.X0).ToList();
            var first = list[0].Tex;
            var maxW = list.Max(i => i.X1 - i.X0);
            var sheetW = Math.Min(4096, Math.Max(1024, NextPow2(maxW)));
            var pending = new List<(int Index, int X, int Y)>();
            int cx = 0, cy = 0, shelf = 0;
            for (var k = 0; k <= list.Count; k++)
            {
                var flush = k == list.Count;
                int w = 0, h = 0;
                if (!flush)
                {
                    w = list[k].X1 - list[k].X0; h = list[k].Y1 - list[k].Y0;
                    if (w > sheetW) continue;
                    if (cx + w > sheetW) { cx = 0; cy += shelf; shelf = 0; }
                    if (cy + h > 4096 && pending.Count > 0) flush = true;
                }
                if (flush)
                {
                    if (pending.Count > 0) EmitSheet(list, pending, sheetW, first, group.Key.Add);
                    pending.Clear();
                    if (k == list.Count) break;
                    cx = 0; cy = 0; shelf = 0;
                }
                pending.Add((k, cx, cy));
                cx += w; shelf = Math.Max(shelf, h);
            }
        }
    }

    private void EmitSheet(List<(string Name, Entry E, GameArchive.TexInfo Tex, int X0, int Y0, int X1, int Y1, float Fx0, float Fy0, float Fx1, float Fy1, int AtlasIdx, bool Hi)> list,
        List<(int Index, int X, int Y)> placed, int sheetW, GameArchive.TexInfo fmt, bool additive)
    {
        var d = fmt.BlockDim;
        var sheetH = placed.Max(p => p.Y + (list[p.Index].Y1 - list[p.Index].Y0));
        sheetH = (sheetH + d - 1) / d * d;
        var sheetPitch = (sheetW / d) * fmt.BlockBytes;
        var bytes = (long)sheetPitch * (sheetH / d);
        if (bytes <= 0 || bytes > 64L * 1024 * 1024) return;
        var sheet = new Sheet { Data = new byte[bytes], W = sheetW, H = sheetH, Format = fmt.Format, BlockDim = d, BlockBytes = fmt.BlockBytes, Additive = additive };
        foreach (var (index, px, py) in placed)
        {
            var it = list[index];
            var t = it.Tex;
            var path = it.Hi ? $"ui/atlas/{s_catalog!.Atlases[it.AtlasIdx]}.wtb" : $"ui/fhd/atlas/{s_catalog!.Atlases[it.AtlasIdx]}.wtb";
            if (!_archive!.TryFind(path, out var entry)) continue;
            var rows = (it.Y1 - it.Y0) / d;
            var rowBytes = (it.X1 - it.X0) / d * t.BlockBytes;
            var span = new byte[t.RowBytes * rows];
            if (!_archive.ReadRange(entry, t.DataOffset + (it.Y0 / d) * t.RowBytes, span)) continue;
            var srcX = (it.X0 / d) * t.BlockBytes;
            for (var r = 0; r < rows; r++)
            {
                var dst = (py / d + r) * sheetPitch + (px / d) * t.BlockBytes;
                Buffer.BlockCopy(span, (int)(r * t.RowBytes) + srcX, sheet.Data, dst, rowBytes);
            }
            var uv0 = new Vector2((px + (it.Fx0 - it.X0)) / sheetW, (py + (it.Fy0 - it.Y0)) / sheetH);
            var uv1 = new Vector2((px + (it.Fx1 - it.X0)) / sheetW, (py + (it.Fy1 - it.Y0)) / sheetH);
            sheet.Sprites.Add((it.Name, it.E, uv0, uv1));
        }
        if (sheet.Sprites.Count > 0) _sheets.Enqueue(sheet);
    }

    private static int NextPow2(int v) { var p = 1; while (p < v) p <<= 1; return p; }

    private void Fault(string msg)
    {
        if (_faultLogged) return;
        _faultLogged = true;
        Log.Warn($"NativeUi: {msg}");
    }

    // ---------------------------------------------------------------- drawing

    private static uint Tint(uint col, float alpha) =>
        alpha >= 0.999f ? col : (col & 0x00FFFFFFu) | ((uint)Math.Clamp((int)(((col >> 24) & 0xFF) * alpha), 0, 255) << 24);

    /// <summary>Draws the sprite's logical frame stretched to <paramref name="min"/>..<paramref name="max"/>.</summary>
    public bool Image(ImDrawListPtr dl, string name, Vector2 min, Vector2 max, uint tint = 0xFFFFFFFFu, bool flipX = false, bool flipY = false)
    {
        if (!TryGet(name, out var s)) return false;
        var size = max - min;
        var k = new Vector2(size.X / Math.Max(1e-3f, s.Frame.X), size.Y / Math.Max(1e-3f, s.Frame.Y));
        var a = new Vector2(flipX ? max.X - s.Pad.X * k.X : min.X + s.Pad.X * k.X, flipY ? max.Y - s.Pad.Y * k.Y : min.Y + s.Pad.Y * k.Y);
        var b = new Vector2(flipX ? min.X + s.Pad.Z * k.X : max.X - s.Pad.Z * k.X, flipY ? min.Y + s.Pad.W * k.Y : max.Y - s.Pad.W * k.Y);
        var p0 = Vector2.Min(a, b); var p1 = Vector2.Max(a, b);
        var uv0 = new Vector2(flipX ? s.Uv1.X : s.Uv0.X, flipY ? s.Uv1.Y : s.Uv0.Y);
        var uv1 = new Vector2(flipX ? s.Uv0.X : s.Uv1.X, flipY ? s.Uv0.Y : s.Uv1.Y);
        dl.AddImage(s.Srv, p0, p1, uv0, uv1, tint);
        return true;
    }

    /// <summary>Draws the frame centred on <paramref name="center"/> at <paramref name="scale"/> × its 1080p size.</summary>
    public bool Center(ImDrawListPtr dl, string name, Vector2 center, float scale, uint tint = 0xFFFFFFFFu, bool flipX = false, bool flipY = false)
    {
        if (!TryGet(name, out var s)) return false;
        var half = s.Frame * scale * 0.5f;
        return Image(dl, name, center - half, center + half, tint, flipX, flipY);
    }

    /// <summary>Draws the frame fitted inside a box, keeping its aspect ratio.</summary>
    public bool Fit(ImDrawListPtr dl, string name, Vector2 min, Vector2 max, uint tint = 0xFFFFFFFFu)
    {
        if (!TryGet(name, out var s)) return false;
        var box = max - min;
        var k = MathF.Min(box.X / s.Frame.X, box.Y / s.Frame.Y);
        var c = (min + max) * 0.5f;
        var half = s.Frame * k * 0.5f;
        return Image(dl, name, c - half, c + half, tint);
    }

    public Vector2 FrameSize(string name, float scale = 1f) => _ready.TryGetValue(name, out var s) ? s.Frame * scale : Vector2.Zero;

    /// <summary>Nine-slice draw using the sprite's native border. Corners keep <paramref name="scale"/> × their 1080p size.</summary>
    public bool NineSlice(ImDrawListPtr dl, string name, Vector2 min, Vector2 max, float scale, uint tint = 0xFFFFFFFFu, bool center = true)
    {
        if (!TryGet(name, out var s)) return false;
        var img = s.Image;
        if (img.X <= 0 || img.Y <= 0) return false;
        // Border measured on the trimmed image.
        float bl = Math.Max(0, s.Border.X - s.Pad.X), bt = Math.Max(0, s.Border.Y - s.Pad.Y);
        float br = Math.Max(0, s.Border.Z - s.Pad.Z), bb = Math.Max(0, s.Border.W - s.Pad.W);
        var a = min + new Vector2(s.Pad.X, s.Pad.Y) * scale;
        var b = max - new Vector2(s.Pad.Z, s.Pad.W) * scale;
        var w = b.X - a.X; var h = b.Y - a.Y;
        if (w <= 0 || h <= 0) return true;
        // Shrink the borders when the box is smaller than both borders together.
        var kx = Math.Min(scale, (bl + br) > 0 ? w / (bl + br) : scale);
        var ky = Math.Min(scale, (bt + bb) > 0 ? h / (bt + bb) : scale);
        float[] xs = [a.X, a.X + bl * kx, b.X - br * kx, b.X];
        float[] ys = [a.Y, a.Y + bt * ky, b.Y - bb * ky, b.Y];
        var du = s.Uv1.X - s.Uv0.X; var dv = s.Uv1.Y - s.Uv0.Y;
        float[] us = [s.Uv0.X, s.Uv0.X + du * bl / img.X, s.Uv1.X - du * br / img.X, s.Uv1.X];
        float[] vs = [s.Uv0.Y, s.Uv0.Y + dv * bt / img.Y, s.Uv1.Y - dv * bb / img.Y, s.Uv1.Y];
        for (var j = 0; j < 3; j++)
        for (var i = 0; i < 3; i++)
        {
            if (!center && i == 1 && j == 1) continue;
            if (xs[i + 1] - xs[i] <= 0.01f || ys[j + 1] - ys[j] <= 0.01f) continue;
            dl.AddImage(s.Srv, new Vector2(xs[i], ys[j]), new Vector2(xs[i + 1], ys[j + 1]), new Vector2(us[i], vs[j]), new Vector2(us[i + 1], vs[j + 1]), tint);
        }
        return true;
    }

    /// <summary>Horizontal three-slice: end caps keep their aspect at the box height, the middle stretches.</summary>
    public bool ThreeH(ImDrawListPtr dl, string name, Vector2 min, Vector2 max, uint tint = 0xFFFFFFFFu, float capFraction = -1f)
    {
        if (!TryGet(name, out var s)) return false;
        var img = s.Image;
        var h = max.Y - min.Y;
        var k = h / Math.Max(1e-3f, s.Frame.Y);
        float bl = s.Border.X > 0 ? Math.Max(0, s.Border.X - s.Pad.X) : img.X * (capFraction > 0 ? capFraction : 0.25f);
        float br = s.Border.Z > 0 ? Math.Max(0, s.Border.Z - s.Pad.Z) : img.X * (capFraction > 0 ? capFraction : 0.25f);
        var a = new Vector2(min.X + s.Pad.X * k, min.Y + s.Pad.Y * k);
        var b = new Vector2(max.X - s.Pad.Z * k, max.Y - s.Pad.W * k);
        var w = b.X - a.X;
        var kx = Math.Min(k, (bl + br) > 0 ? w / (bl + br) : k);
        float[] xs = [a.X, a.X + bl * kx, b.X - br * kx, b.X];
        var du = s.Uv1.X - s.Uv0.X;
        float[] us = [s.Uv0.X, s.Uv0.X + du * bl / img.X, s.Uv1.X - du * br / img.X, s.Uv1.X];
        for (var i = 0; i < 3; i++)
            if (xs[i + 1] - xs[i] > 0.01f)
                dl.AddImage(s.Srv, new Vector2(xs[i], a.Y), new Vector2(xs[i + 1], b.Y), new Vector2(us[i], s.Uv0.Y), new Vector2(us[i + 1], s.Uv1.Y), tint);
        return true;
    }

    /// <summary>Draws the left <paramref name="fraction"/> of a horizontal gauge sprite into the frame rect (fill bars).</summary>
    public bool Gauge(ImDrawListPtr dl, string name, Vector2 min, Vector2 max, float fraction, uint tint = 0xFFFFFFFFu)
    {
        if (!TryGet(name, out var s)) return false;
        fraction = Math.Clamp(fraction, 0f, 1f);
        if (fraction <= 0f) return true;
        var cut = min.X + (max.X - min.X) * fraction;
        var k = (max.X - min.X) / Math.Max(1e-3f, s.Frame.X);
        var a = new Vector2(min.X + s.Pad.X * k, min.Y + s.Pad.Y * (max.Y - min.Y) / s.Frame.Y);
        var b = new Vector2(max.X - s.Pad.Z * k, max.Y - s.Pad.W * (max.Y - min.Y) / s.Frame.Y);
        var x1 = Math.Min(cut, b.X);
        if (x1 <= a.X) return true;
        var t = (x1 - a.X) / Math.Max(1e-3f, b.X - a.X);
        dl.AddImage(s.Srv, a, new Vector2(x1, b.Y), s.Uv0, new Vector2(s.Uv0.X + (s.Uv1.X - s.Uv0.X) * t, s.Uv1.Y), tint);
        return true;
    }

    // ------------------------------------------------- chrome numerals (hud_linklevel, the LINK % digits)

    private static string? DigitSprite(char c) => c switch
    {
        >= '0' and <= '9' => "hud_lnklv_num0" + c,
        '%' => "hud_lnklv_num10",
        _ => null,
    };

    /// <summary>Requests the chrome digit sprites.</summary>
    public void PreloadNumerals() => Preload("hud_lnklv_num*");

    /// <summary>True when every glyph of <paramref name="text"/> can be drawn with chrome numerals right now.</summary>
    public bool CanDrawNumber(string text)
    {
        foreach (var c in text)
        {
            if (c is ' ' or ',' or '.' or ':' or '/' or '+' or '-') continue;
            if (DigitSprite(c) is not { } n || !Ready(n)) return false;
        }
        return text.Length > 0;
    }

    private const float DigitTrack = 0.84f; // italic chrome digits overlap a little, as on the LINK % readout

    /// <summary>Width of <paramref name="text"/> drawn with chrome numerals whose frame is <paramref name="height"/> pixels tall.</summary>
    public float NumberWidth(string text, float height)
    {
        var k = height / 72f;
        var w = 0f;
        foreach (var c in text)
        {
            if (DigitSprite(c) is { } n && _ready.TryGetValue(n, out var s)) w += s.Frame.X * k * DigitTrack;
            else w += SeparatorWidth(c) * k;
        }
        return w;
    }

    private static float SeparatorWidth(char c) => c switch { ':' => 20f, ',' or '.' => 14f, '/' => 26f, ' ' => 16f, '+' or '-' => 26f, _ => 18f };

    /// <summary>
    /// Draws chrome numerals with the frame top at <paramref name="pos"/>.Y. Separators (:,./+-) are drawn as matching
    /// chrome-tinted marks. Returns the drawn width, or -1 when a glyph is not ready (caller falls back to text).
    /// </summary>
    public float Number(ImDrawListPtr dl, string text, Vector2 pos, float height, uint tint = 0xFFFFFFFFu, uint markColor = 0xFFF2E6D2u)
    {
        if (!CanDrawNumber(text)) return -1f;
        var k = height / 72f;
        var x = pos.X;
        foreach (var c in text)
        {
            if (DigitSprite(c) is { } n && _ready.TryGetValue(n, out var s))
            {
                Image(dl, n, new Vector2(x, pos.Y), new Vector2(x + s.Frame.X * k, pos.Y + height), tint);
                x += s.Frame.X * k * DigitTrack;
                continue;
            }
            var w = SeparatorWidth(c) * k;
            var a = (tint >> 24) / 255f;
            var col = Tint(markColor, a);
            var shadow = Tint(0xFF2A1A12u, a * 0.55f);
            // Old-style chrome figures: x-height digits span 0.18..0.785 of the frame (baseline at 0.785).
            var baseY = pos.Y + height * 0.785f;
            var midY = pos.Y + height * 0.48f;
            var r = Math.Max(1.2f, 3.4f * k);
            switch (c)
            {
                case ':':
                    foreach (var cy in new[] { pos.Y + height * 0.42f, pos.Y + height * 0.74f })
                    {
                        dl.AddCircleFilled(new Vector2(x + w * 0.5f + 1f, cy + 1f), r, shadow);
                        dl.AddCircleFilled(new Vector2(x + w * 0.5f, cy), r, col);
                    }
                    break;
                case '.': case ',':
                    dl.AddCircleFilled(new Vector2(x + w * 0.45f, baseY - 3f * k), r, col);
                    if (c == ',') dl.AddLine(new Vector2(x + w * 0.45f, baseY - 3f * k), new Vector2(x + w * 0.2f, baseY + 6f * k), col, r * 0.9f);
                    break;
                case '/':
                    dl.AddLine(new Vector2(x + w * 0.85f, pos.Y + height * 0.18f), new Vector2(x + w * 0.15f, baseY + 4f * k), col, Math.Max(1.4f, 3.2f * k));
                    break;
                case '+':
                    dl.AddLine(new Vector2(x + w * 0.5f, midY - 9f * k), new Vector2(x + w * 0.5f, midY + 9f * k), col, Math.Max(1.4f, 3.4f * k));
                    dl.AddLine(new Vector2(x + w * 0.15f, midY), new Vector2(x + w * 0.85f, midY), col, Math.Max(1.4f, 3.4f * k));
                    break;
                case '-':
                    dl.AddLine(new Vector2(x + w * 0.15f, midY), new Vector2(x + w * 0.85f, midY), col, Math.Max(1.4f, 3.4f * k));
                    break;
            }
            x += w;
        }
        return x - pos.X;
    }

    public void Dispose()
    {
        _stop.Cancel();
        foreach (var t in _textures) Dx11.Release(t);
        _textures.Clear();
        _additive.Clear();
        _ready.Clear();
        _archive?.Dispose();
    }
}
