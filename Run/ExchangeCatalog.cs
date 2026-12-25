using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace ChaosSurvivors;

/// <summary>
/// Runtime-loaded Gold Exchange catalog (Gold -> Rupies, MSP, or any material in the user's own <c>data.i</c>).
/// Reads <c>system/table/item.tbl</c>, <c>item_category.tbl</c>, and <c>text/en/text.msg</c> directly from the
/// archive without redistributing any game files, falling back to a minimal offline set if <c>data.i</c> is absent.
/// </summary>
internal static class ExchangeCatalog
{
    public const uint RupieSyntheticId = 0x35_0000u;
    public const uint MspSyntheticId = 0x35_1000u;
    public const string TransmarvelVoucherCode = "21_0001";
    public const uint TransmarvelVoucherFallbackId = 0x58fc9b99u; // Verified in data.i item.tbl (code 21_0001, cat=4, sub=13, cap=99999)
    public const int TransmarvelVoucherFallbackMaxStock = 99_999;
    public const string TransmarvelVoucherFallbackSprite = "cmn_icitm_21_0001";
    public const int TransmarvelVoucherGoldCost = 120;
    public const int RupiesPerUnit = 500_000;
    public const int RupiesGoldCost = 500;
    public const int MspPerUnit = 80_000;
    public const int MspGoldCost = 500;
    public const double MaterialPriceMultiplier = 0.40;
    public const double MaxMaterialArbitrageRatio = 0.70;
    public const double MaxMaterialVouchersPerGold = 0.55;
    public static double RupiesPerGold => (double)RupiesPerUnit / RupiesGoldCost;
    public static double MspPerGold => (double)MspPerUnit / MspGoldCost;

    private static int MaterialBundleSize(string code) => code switch
    {
        "14_0003" => 16, // Silver Centrum (16 * 15,000R / 1,260G = 190.5 R/G <= 420.0 R/G)
        "14_0066" => 14, // Ragnite (Terminus) (14 * 18,000R / 1,320G = 190.9 R/G <= 420.0 R/G)
        "15_0012" => 3,  // Grand Refinium III
        "14_0023" => 8,  // Daybreak Merit
        _ => 1,
    };

    public static readonly string[] Categories = ["All", "Currency", "Boss", "Monster", "Upgrade", "Treasure"];

    /// <summary>
    /// Resolves Transmarvel Voucher dynamically from the loaded <c>item.tbl</c> catalog (matching code <c>21_0001</c>
    /// or name <c>Transmarvel Voucher</c>), falling back to the PE/archive-verified <c>0x58fc9b99</c> definition offline.
    /// </summary>
    public static ExchangeCatalogItem ResolveTransmarvelVoucher(ExchangeCatalogItem[]? catalog)
    {
        if (catalog is not null)
        {
            for (int i = 0; i < catalog.Length; i++)
            {
                var item = catalog[i];
                if (string.Equals(item.Code, TransmarvelVoucherCode, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(item.Name, "Transmarvel Voucher", StringComparison.OrdinalIgnoreCase))
                    return item;
            }
        }
        return new ExchangeCatalogItem(
            ItemId: TransmarvelVoucherFallbackId,
            Code: TransmarvelVoucherCode,
            Name: "Transmarvel Voucher",
            Description: "A voucher exchanged with Rolan for Passive EX promotions, substat rolls, and evolved-spell augments.",
            Category: "Currency",
            Rarity: 5,
            GoldCostPerUnit: TransmarvelVoucherGoldCost,
            YieldPerUnit: 1,
            SpriteName: TransmarvelVoucherFallbackSprite,
            DefaultMaxStock: TransmarvelVoucherFallbackMaxStock,
            SortOrder: 920,
            Kind: ExchangeKind.Material);
    }

    public static ExchangeCatalogItem[] Load(string? gameDir, Action<string>? log = null)
    {
        var items = new List<ExchangeCatalogItem>(260)
        {
            new(
                ItemId: RupieSyntheticId,
                Code: "35_0000",
                Name: $"Rupies (x{RupiesPerUnit:N0})",
                Description: $"Exchange banked Survivors Gold for {RupiesPerUnit:N0} Rupies per bundle in your main save wallet (cap 999,999,999).",
                Category: "Currency",
                Rarity: 2,
                GoldCostPerUnit: RupiesGoldCost,
                YieldPerUnit: RupiesPerUnit,
                SpriteName: "cmn_icitm_35_0000",
                DefaultMaxStock: 999_999_999,
                SortOrder: -200,
                Kind: ExchangeKind.Rupies),
            new(
                ItemId: MspSyntheticId,
                Code: "35_1000",
                Name: $"Mastery Points (x{MspPerUnit:N0})",
                Description: $"Exchange banked Survivors Gold for {MspPerUnit:N0} MSP per bundle in your main save wallet (cap 9,999,999).",
                Category: "Currency",
                Rarity: 3,
                GoldCostPerUnit: MspGoldCost,
                YieldPerUnit: MspPerUnit,
                SpriteName: "cmn_icitm_35_1000",
                DefaultMaxStock: 9_999_999,
                SortOrder: -100,
                Kind: ExchangeKind.Msp),
        };

        if (string.IsNullOrWhiteSpace(gameDir))
        {
            items.AddRange(BuildFallbackMaterials());
            return items.ToArray();
        }

        try
        {
            using var archive = DataArchiveReader.TryOpen(gameDir);
            if (archive is null)
            {
                items.AddRange(BuildFallbackMaterials());
                return items.ToArray();
            }

            byte[]? itemTbl = archive.Read("system/table/item.tbl");
            byte[]? catTbl = archive.Read("system/table/item_category.tbl");
            byte[]? textMsg = archive.Read("system/table/text/en/text.msg");
            if (itemTbl is null || textMsg is null)
            {
                items.AddRange(BuildFallbackMaterials());
                return items.ToArray();
            }

            var catCaps = ParseCategoryCaps(catTbl);
            var texts = ParseTextTable(textMsg);
            var parsed = ParseItemTable(itemTbl, catCaps, texts);
            if (parsed.Count == 0)
            {
                items.AddRange(BuildFallbackMaterials());
                return items.ToArray();
            }

            items.AddRange(parsed);
            log?.Invoke($"exchange catalog loaded {parsed.Count} native materials from data.i");
            return items.ToArray();
        }
        catch (Exception ex)
        {
            log?.Invoke($"exchange catalog fallback ({ex.GetType().Name}: {ex.Message})");
            items.AddRange(BuildFallbackMaterials());
            return items.ToArray();
        }
    }

    internal static int ComputeMaterialGoldPrice(
        int categoryId,
        int subType,
        int rarity,
        uint tablePrice,
        uint onUseMsp = 0,
        uint sellVoucher = 0,
        int bundleSize = 1)
    {
        int r = Math.Clamp(rarity, 1, 5);
        int baseCost = r switch
        {
            1 => 20,
            2 => 60,
            3 => 180,
            4 => 450,
            _ => 1_200,
        };

        // Flagship R5 progression items (Damascus Ingot, Azurite's Splendor, Ambrosia) sit higher.
        if (r == 5 && (categoryId is 3 or 4 || subType == 1 || tablePrice >= 18_000))
            baseCost = 2_400;

        int priceBonus = r switch
        {
            1 => (int)Math.Clamp(tablePrice / 40u, 0u, 20u),
            2 => (int)Math.Clamp(tablePrice / 60u, 0u, 60u),
            3 => (int)Math.Clamp(tablePrice / 90u, 0u, 170u),
            4 => (int)Math.Clamp(tablePrice / 40u, 0u, 450u),
            _ => (int)Math.Clamp(tablePrice / 20u, 0u, 1_100u),
        };
        int baseRounded = ((baseCost + priceBonus + 4) / 5) * 5;
        int price = Math.Max(5, ((int)Math.Round(baseRounded * MaterialPriceMultiplier, MidpointRounding.AwayFromZero) + 4) / 5 * 5);

        // Hard anti-arbitrage floors (30% bid-ask spread vs direct Rupies/MSP bundles), scaled by bundle yield
        // so bundled items stay under the per-bundle Rupie/MSP ceiling. Voucher floor is per unit.
        int yield = Math.Max(1, bundleSize);
        int rupieFloor = tablePrice > 0
            ? (int)Math.Ceiling(tablePrice * (double)yield / (MaxMaterialArbitrageRatio * RupiesPerGold))
            : 0;
        int mspFloor = onUseMsp > 0
            ? (int)Math.Ceiling(onUseMsp * (double)yield / (MaxMaterialArbitrageRatio * MspPerGold))
            : 0;
        int voucherFloor = sellVoucher > 0
            ? (int)Math.Ceiling(sellVoucher / MaxMaterialVouchersPerGold)
            : 0;
        int floor = ((Math.Max(Math.Max(rupieFloor, mspFloor), voucherFloor) + 4) / 5) * 5;
        return Math.Max(price, floor);
    }

    private static string ClassifyCategory(int categoryId, int subType) => categoryId switch
    {
        4 or 13 or 15 => "Currency",
        2 or 3 or 7 => "Upgrade",
        1 => subType switch
        {
            5 => "Boss",
            6 => "Monster",
            11 or 12 => "Treasure",
            13 => "Currency",
            _ => "Upgrade",
        },
        _ => "Upgrade",
    };

    private static Dictionary<int, int> ParseCategoryCaps(byte[]? raw)
    {
        var caps = new Dictionary<int, int>();
        if (raw is null || raw.Length < 8) return caps;
        int count = (int)BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(0, 4));
        const int stride = 12;
        if (count <= 0 || 8 + count * stride > raw.Length) return caps;
        for (int i = 0; i < count; i++)
        {
            var row = raw.AsSpan(8 + i * stride, stride);
            int id = (int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0, 4));
            int cap = (int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(4, 4));
            if (id > 0 && cap > 0) caps[id] = cap;
        }
        return caps;
    }

    private static List<ExchangeCatalogItem> ParseItemTable(byte[] raw, Dictionary<int, int> catCaps, Dictionary<string, string> texts)
    {
        var list = new List<ExchangeCatalogItem>(260);
        if (raw.Length < 8) return list;
        int count = (int)BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(0, 4));
        const int stride = 128;
        if (count <= 0 || 8 + count * stride > raw.Length) return list;

        var seenIds = new HashSet<uint>();
        for (int i = 0; i < count; i++)
        {
            var row = raw.AsSpan(8 + i * stride, stride);
            int catId = (int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x68, 4));
            if (catId is not (1 or 2 or 3 or 4 or 7 or 13 or 15)) continue;

            uint flags = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x7c, 4));
            int sortOrder = (int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x74, 4));
            if (flags == 0 || sortOrder >= 90_000) continue;

            var codeSpan = row.Slice(0x10, 16);
            int nul = codeSpan.IndexOf((byte)0);
            string code = Encoding.ASCII.GetString(nul >= 0 ? codeSpan[..nul] : codeSpan).Trim();
            if (code.Length == 0) continue;

            uint itemId = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x20, 4));
            if (itemId == 0 || !seenIds.Add(itemId)) continue;

            if (!texts.TryGetValue($"TXT_ITEM_{code}", out var name) || string.IsNullOrWhiteSpace(name))
                continue;
            texts.TryGetValue($"TXT_ITEM_INFO_{code}", out var desc);

            uint tablePrice = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x50, 4));
            uint sellVoucher = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x4c, 4));
            uint onUseMsp = BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x5c, 4));
            int subType = (int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x64, 4));
            int rarity = Math.Clamp((int)BinaryPrimitives.ReadUInt32LittleEndian(row.Slice(0x6c, 4)), 1, 5);
            int maxStock = catCaps.TryGetValue(catId, out int cap) ? cap : 999;
            int bundleSize = MaterialBundleSize(code);
            string displayName = bundleSize > 1 ? $"{name.Trim()} (x{bundleSize})" : name.Trim();
            int goldCost = string.Equals(code, TransmarvelVoucherCode, StringComparison.OrdinalIgnoreCase)
                ? TransmarvelVoucherGoldCost
                : ComputeMaterialGoldPrice(catId, subType, rarity, tablePrice, onUseMsp, sellVoucher, bundleSize);

            list.Add(new ExchangeCatalogItem(
                ItemId: itemId,
                Code: code,
                Name: displayName,
                Description: (desc ?? string.Empty).Replace("\r\n", " ").Replace('\n', ' ').Trim(),
                Category: ClassifyCategory(catId, subType),
                Rarity: rarity,
                GoldCostPerUnit: goldCost,
                YieldPerUnit: bundleSize,
                SpriteName: $"cmn_icitm_{code}",
                DefaultMaxStock: maxStock,
                SortOrder: sortOrder,
                Kind: ExchangeKind.Material));
        }

        list.Sort((a, b) =>
        {
            int cmp = a.SortOrder.CompareTo(b.SortOrder);
            return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return list;
    }

    private static ExchangeCatalogItem[] BuildFallbackMaterials() =>
    [
        new(0x644536dfu, "10_0001", "Fortitude Crystal (S)", "A small crystal brimming with fortitude.", "Upgrade", 2, ComputeMaterialGoldPrice(2, 8, 2, 200, 0, 2), 1, "cmn_icitm_10_0001", 999, 101, ExchangeKind.Material),
        new(0x4325ab79u, "14_0011", "Flawed Prism", "A prism shard used to uncap equipment.", "Upgrade", 2, ComputeMaterialGoldPrice(1, 9, 2, 200, 0, 2), 1, "cmn_icitm_14_0011", 999, 105, ExchangeKind.Material),
        new(0x2e94d39au, "14_0022", "Legendary Merit", "A high-order merit awarded for feats of valor.", "Upgrade", 4, ComputeMaterialGoldPrice(1, 0, 4, 5_300, 0, 50), 1, "cmn_icitm_14_0022", 999, 110, ExchangeKind.Material),
        new(0x514d7aa0u, "01_0040", "Magma Worm", "A rare creature found in volcanic regions.", "Treasure", 1, ComputeMaterialGoldPrice(1, 12, 1, 10, 0, 1), 1, "cmn_icitm_01_0040", 999, 316, ExchangeKind.Material),
        new(0xc96755a7u, "31_0040", "Landbeast Claw", "A sharp claw taken from a fierce beast.", "Monster", 2, ComputeMaterialGoldPrice(1, 6, 2, 1_400, 0, 30), 1, "cmn_icitm_31_0040", 999, 516, ExchangeKind.Material),
    ];

    // Minimal zero-dependency MessagePack reader for GBFR's text.msg (`{ rows_: [ { column_: { id_hash_: ..., text_: ... } } ] }`).
    private static Dictionary<string, string> ParseTextTable(byte[] data)
    {
        var result = new Dictionary<string, string>(4096, StringComparer.Ordinal);
        int pos = 0;

        string? ReadStringOrSkip()
        {
            if (pos >= data.Length) return null;
            byte b = data[pos++];
            if (b <= 0x7f) return null;
            if (b >= 0xe0) return null;
            if (b >= 0xa0 && b <= 0xbf) return ReadUtf8(b & 0x1f);
            if (b == 0xd9) return ReadUtf8(data[pos++]);
            if (b == 0xda) { int l = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2)); pos += 2; return ReadUtf8(l); }
            if (b == 0xdb) { int l = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); pos += 4; return ReadUtf8(l); }
            pos--;
            SkipValue();
            return null;
        }

        string ReadUtf8(int len)
        {
            string s = Encoding.UTF8.GetString(data, pos, len);
            pos += len;
            return s;
        }

        int ReadMapCount()
        {
            byte b = data[pos++];
            if (b >= 0x80 && b <= 0x8f) return b & 0x0f;
            if (b == 0xde) { int c = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2)); pos += 2; return c; }
            if (b == 0xdf) { int c = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); pos += 4; return c; }
            pos--;
            SkipValue();
            return -1;
        }

        int ReadArrayCount()
        {
            byte b = data[pos++];
            if (b >= 0x90 && b <= 0x9f) return b & 0x0f;
            if (b == 0xdc) { int c = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2)); pos += 2; return c; }
            if (b == 0xdd) { int c = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); pos += 4; return c; }
            pos--;
            SkipValue();
            return -1;
        }

        void SkipValue()
        {
            if (pos >= data.Length) return;
            byte b = data[pos++];
            if (b <= 0x7f || b >= 0xe0 || b is 0xc0 or 0xc2 or 0xc3) return;
            if (b >= 0x80 && b <= 0x8f) { int c = b & 0x0f; for (int i = 0; i < c; i++) { SkipValue(); SkipValue(); } return; }
            if (b >= 0x90 && b <= 0x9f) { int c = b & 0x0f; for (int i = 0; i < c; i++) SkipValue(); return; }
            if (b >= 0xa0 && b <= 0xbf) { pos += b & 0x1f; return; }
            switch (b)
            {
                case 0xc4: pos += 1 + data[pos]; break;
                case 0xc5: pos += 2 + BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2)); break;
                case 0xc6: pos += 4 + (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); break;
                case 0xca or 0xce or 0xd2: pos += 4; break;
                case 0xcb or 0xcf or 0xd3: pos += 8; break;
                case 0xcc or 0xd0: pos += 1; break;
                case 0xcd or 0xd1: pos += 2; break;
                case 0xd4: pos += 2; break;
                case 0xd5: pos += 3; break;
                case 0xd6: pos += 5; break;
                case 0xd7: pos += 9; break;
                case 0xd8: pos += 17; break;
                case 0xd9: pos += 1 + data[pos]; break;
                case 0xda: pos += 2 + BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2)); break;
                case 0xdb: pos += 4 + (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); break;
                case 0xdc: { int c = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2)); pos += 2; for (int i = 0; i < c; i++) SkipValue(); break; }
                case 0xdd: { int c = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); pos += 4; for (int i = 0; i < c; i++) SkipValue(); break; }
                case 0xde: { int c = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos, 2)); pos += 2; for (int i = 0; i < c; i++) { SkipValue(); SkipValue(); } break; }
                case 0xdf: { int c = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); pos += 4; for (int i = 0; i < c; i++) { SkipValue(); SkipValue(); } break; }
            }
        }

        int rootCount = ReadMapCount();
        for (int r = 0; r < rootCount; r++)
        {
            string? rootKey = ReadStringOrSkip();
            if (rootKey != "rows_") { SkipValue(); continue; }
            int rowCount = ReadArrayCount();
            for (int i = 0; i < rowCount; i++)
            {
                int rowMap = ReadMapCount();
                for (int m = 0; m < rowMap; m++)
                {
                    string? rk = ReadStringOrSkip();
                    if (rk != "column_") { SkipValue(); continue; }
                    int colMap = ReadMapCount();
                    string? id = null;
                    string? text = null;
                    for (int c = 0; c < colMap; c++)
                    {
                        string? ck = ReadStringOrSkip();
                        if (ck == "id_hash_") id = ReadStringOrSkip();
                        else if (ck == "text_") text = ReadStringOrSkip();
                        else SkipValue();
                    }
                    if (!string.IsNullOrEmpty(id) && text is not null && id.StartsWith("TXT_ITEM_", StringComparison.Ordinal))
                        result[id] = text;
                }
            }
        }
        return result;
    }

    private sealed class DataArchiveReader : IDisposable
    {
        private readonly record struct Entry(int DataFile, long ChunkOffset, int CompressedSize, int UncompressedSize, int OffsetInChunk, int Size)
        {
            public bool Compressed => CompressedSize != UncompressedSize;
        }

        private readonly string _dir;
        private readonly byte[] _index;
        private readonly int _hashes, _hashCount, _map, _chunks, _chunkCount;
        private readonly Dictionary<int, FileStream> _streams = new();
        private (int DataFile, long ChunkOffset, byte[] Data)? _lastChunk;

        private DataArchiveReader(string dir, byte[] index, int hashes, int hashCount, int map, int chunks, int chunkCount)
        {
            _dir = dir;
            _index = index;
            _hashes = hashes;
            _hashCount = hashCount;
            _map = map;
            _chunks = chunks;
            _chunkCount = chunkCount;
        }

        public static DataArchiveReader? TryOpen(string? gameDir)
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
            return new DataArchiveReader(gameDir, bytes, hashes, hashCount, map, chunks, chunkCount);
        }

        public byte[]? Read(string relPath)
        {
            if (!TryFind(relPath, out var e) || e.Size > 256 * 1024 * 1024) return null;
            var buf = new byte[e.Size];
            if (e.Compressed)
            {
                var data = Chunk(e);
                if (data is null) return null;
                data.AsSpan(e.OffsetInChunk, e.Size).CopyTo(buf);
                return buf;
            }
            var fs = Stream(e.DataFile);
            if (fs is null) return null;
            fs.Position = e.ChunkOffset + e.OffsetInChunk;
            fs.ReadExactly(buf);
            return buf;
        }

        private bool TryFind(string relPath, out Entry entry)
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

        private static int Lz4Decode(ReadOnlySpan<byte> src, Span<byte> dst)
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

        private static ulong XxHash64(ReadOnlySpan<byte> data)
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

        public void Dispose()
        {
            foreach (var fs in _streams.Values) fs.Dispose();
            _streams.Clear();
        }
    }
}
