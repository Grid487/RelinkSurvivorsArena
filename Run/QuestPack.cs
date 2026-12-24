using System.Buffers.Binary;
using System.Text;

namespace ChaosSurvivors;

/// <summary>
/// Adds this mod's rows to the game files that every quest or effect mod has to share. The mod manager can only replace
/// a shared file whole, so shipping copies would drop another mod's rows (or ours, depending on load order). Instead the
/// rows are added at startup to whichever version is active. All existing bytes are kept.
/// </summary>
internal static class QuestPack
{
    public const uint QuestId = 0x40A332;
    private const string QuestName = "40a332", Donor = "40a310", QuestTitle = "Chaos++ Survivors", Objective = "TXT_QT_SURVIVE_40A332";
    private const uint DonorId = 0x40A310, StageDonorId = 0x40A309;
    // quest_bgm_table.tbl: column 4 plays at a normal quest start, column 6 after a boss introduction. The donor stage
    // starts from its boss, so only column 6 names the Forgotten Sky theme there.
    private const int BgmNormalStart = 16, BgmBossStart = 24;
    private const uint StageBgm = 270;
    private const string Registry = "quest/ex/baseinfofolderlist.msg", BgmTable = "system/table/quest_bgm_table.tbl";

    /// <summary>File, row size, offset of the quest id in a row, quest whose rows are copied, how many it must have.</summary>
    private static readonly (string Path, int Size, int IdAt, uint Donor, int Rows)[] Tables =
    [
        ("system/table/quest_baseinfo_ex_data.tbl", 112, 84, DonorId, 1),
        ("system/table/infomation_quest.tbl", 4, 0, DonorId, 1),
        (BgmTable, 64, 8, StageDonorId, 1),
        ("system/table/quest_overkill_table.tbl", 64, 60, DonorId, 1),
        ("system/table/loading_lot.tbl", 36, 8, DonorId, 2),
    ];

    /// <summary>Effect bank, original effect, and the unused id of the variant shipped in effect/savedata.</summary>
    private static readonly (string Bank, int Source, int Id)[] Effects =
    [
        ("pl0600", 5323, 9323), ("em1801", 2021, 9021), ("em1805", 2110, 9110), ("pl1400", 2051, 9051),
        ("em7300", 1000, 9100), ("em7300", 1400, 9400), ("em7310", 1400, 9400), ("em7700", 2100, 9100),
        ("em7700", 158, 9158), ("em2000", 8207, 9207), ("em7200", 2300, 9300), ("em8401", 40, 9040),
        ("so0300", 200, 9200), ("so0400", 200, 9200),
    ];

    private static readonly Dictionary<string, (string Overview, string Objective)> Texts = new()
    {
        ["bp"] = ("Sobreviva por 30 minutos a hordas crescentes e chefes nos Céus Esquecidos. Jogue solo ou com um grupo completo de 4 personagens.", "Sobreviva por 30 minutos nos Céus Esquecidos"),
        ["cs"] = ("在遗忘天空抵御持续30分钟的渐强敌潮与首领，支持单人或4人完整小队游玩。", "在遗忘天空生存30分钟"),
        ["ct"] = ("在遺忘天空抵禦持續30分鐘的漸強敵潮與首領，支援單人或4人完整小隊遊玩。", "在遺忘天空生存30分鐘"),
        ["en"] = ("Survive 30 minutes of escalating hordes and bosses in the Forgotten Sky. Play solo or with a full 4-character party.", "Survive 30 minutes in the Forgotten Sky"),
        ["es"] = ("Sobrevive 30 minutos a hordas crecientes y jefes en el Cielo Olvidado. Juega en solitario o con un grupo completo de 4 personajes.", "Sobrevive 30 minutos en el Cielo Olvidado"),
        ["fr"] = ("Survivez 30 minutes face à des hordes croissantes et des boss dans le Ciel oublié. Jouez en solo ou en équipe complète de 4 personnages.", "Survivez 30 minutes dans le Ciel oublié"),
        ["ge"] = ("Überstehe 30 Minuten immer stärkerer Horden und Bosse im Vergessenen Himmel. Spiele allein oder mit einer vollen 4er-Gruppe.", "Überstehe 30 Minuten im Vergessenen Himmel"),
        ["it"] = ("Sopravvivi per 30 minuti a orde crescenti e boss nel Cielo Dimenticato. Gioca da solo o con una squadra completa di 4 personaggi.", "Sopravvivi per 30 minuti nel Cielo Dimenticato"),
        ["jp"] = ("忘却の空で30分間、激化する敵の群れとボスを耐え抜け。ソロまたは4人パーティで挑戦可能。", "忘却の空で30分間生き残る"),
        ["ko"] = ("잊혀진 하늘에서 30분간 거세지는 적의 무리와 보스를 버텨 내세요. 솔로 또는 4인 풀 파티로 플레이할 수 있습니다.", "잊혀진 하늘에서 30분간 생존"),
    };

    /// <summary>Every game file that gets rows added, as game paths.</summary>
    public static readonly string[] SharedFiles =
    [
        Registry, .. Tables.Select(t => t.Path), .. Texts.Keys.Select(TextPath), .. Effects.Select(e => EffectPath(e.Bank)).Distinct(),
    ];

    private static string TextPath(string language) => $"system/table/text/{language}/text_stage.msg";
    private static string EffectPath(string bank) => $"effect/{bank}.bxm";

    /// <summary>Returns the file with this mod's rows added, or null when it already has them all.</summary>
    /// <exception cref="InvalidDataException">The file is not laid out as expected, or the row to copy is missing.</exception>
    public static byte[]? Merge(string path, byte[] file)
    {
        try
        {
            if (path == Registry) return MergeRegistry(file);
            foreach (var table in Tables)
                if (table.Path == path) return MergeTable(file, table.Size, table.IdAt, table.Donor, table.Rows, path == BgmTable);
            foreach (var (language, text) in Texts)
                if (TextPath(language) == path) return MergeText(file, text.Overview, text.Objective);
            byte[]? merged = null;
            bool known = false;
            foreach (var effect in Effects)
            {
                if (EffectPath(effect.Bank) != path) continue;
                known = true;
                merged = MergeEffect(merged ?? file, effect.Source, effect.Id) ?? merged;
            }
            return known ? merged : throw new ArgumentException($"{path} is not a shared file.", nameof(path));
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException($"{path} is cut short.", e);
        }
    }

    private static void Require(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }

    // ---- .tbl: u32 row count, u32 kept as is, fixed-size rows ----

    private static byte[]? MergeTable(byte[] file, int size, int idAt, uint donor, int expected, bool bgm)
    {
        int count = BinaryPrimitives.ReadInt32LittleEndian(file);
        Require(count >= 0 && file.Length == 8 + (long)count * size, "The table has another row size.");
        uint Id(int row) => BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(8 + row * size + idAt));
        var rows = Enumerable.Range(0, count).ToArray();
        if (rows.Any(r => Id(r) == QuestId)) return null;
        var donors = rows.Where(r => Id(r) == donor).ToArray();
        Require(donors.Length == expected, $"Expected {expected} rows for {donor:x}, found {donors.Length}.");
        var result = new byte[file.Length + donors.Length * size];
        file.CopyTo(result, 0);
        BinaryPrimitives.WriteInt32LittleEndian(result, count + donors.Length);
        for (int i = 0; i < donors.Length; i++)
        {
            var row = result.AsSpan(file.Length + i * size, size);
            file.AsSpan(8 + donors[i] * size, size).CopyTo(row);
            BinaryPrimitives.WriteUInt32LittleEndian(row[idAt..], QuestId);
            if (!bgm) continue;
            Require(BinaryPrimitives.ReadUInt32LittleEndian(row[BgmBossStart..]) == StageBgm, "The stage music changed.");
            BinaryPrimitives.WriteUInt32LittleEndian(row[BgmNormalStart..], StageBgm);
        }
        return result;
    }

    // ---- .msg: MessagePack, edited in place so every other value keeps its exact encoding ----

    private static byte[]? MergeRegistry(byte[] file)
    {
        var list = ArrayAt(file, Find(file, 0, "FolderList"));
        var names = list.Items.Select(item => Text(file, Find(file, item.Start, "folderName"))).ToArray();
        if (names.Contains(QuestName)) return null;
        int donor = Array.IndexOf(names, Donor);
        Require(donor >= 0, $"Quest {Donor} is not registered.");
        // The list runs from the highest id down.
        int at = Array.FindIndex(names, name => string.CompareOrdinal(name, QuestName) < 0);
        var entry = Replace(file, list.Items[donor], ("folderName", QuestName));
        return Splice(file, list, at < 0 ? list.End : list.Items[at].Start, [entry]);
    }

    private static byte[]? MergeText(byte[] file, string overview, string objective)
    {
        var list = ArrayAt(file, Find(file, 0, "rows_"));
        var columns = new Dictionary<string, Range>();
        foreach (var item in list.Items) columns[Text(file, Find(file, Find(file, item.Start, "column_"), "id_hash_"))] = item;
        string upper = QuestName.ToUpperInvariant();
        (string Key, string Value)[] rows = [("TXT_QR_" + upper, QuestTitle), ("TXT_QO_" + upper, overview), (Objective, objective)];
        var missing = rows.Where(r => !columns.ContainsKey(r.Key)).ToArray();
        if (missing.Length == 0) return null;
        Require(columns.TryGetValue("TXT_QR_" + Donor.ToUpperInvariant(), out var donor), $"Quest {Donor} has no name.");
        var added = missing.Select(r => Replace(file, donor, ("id_hash_", r.Key), ("text_", r.Value))).ToArray();
        return Splice(file, list, list.End, added);
    }

    private readonly record struct Range(int Start, int End);
    private readonly record struct List(int Header, int HeaderEnd, Range[] Items)
    {
        public int End => Items.Length > 0 ? Items[^1].End : HeaderEnd;
    }

    /// <summary>Copies one array item, swapping the named string values (in the item or its "column_" map).</summary>
    private static byte[] Replace(byte[] file, Range item, params (string Key, string Value)[] values)
    {
        int map = values.Length > 1 ? Find(file, item.Start, "column_") : item.Start;
        var edits = values.Select(v => (At: Find(file, map, v.Key), v.Value)).OrderBy(v => v.At).ToArray();
        var result = new MemoryStream();
        int from = item.Start;
        foreach (var (at, value) in edits)
        {
            result.Write(file.AsSpan(from, at - from));
            var raw = Encoding.UTF8.GetBytes(value);
            if (raw.Length < 32) result.WriteByte((byte)(0xA0 | raw.Length));
            else if (raw.Length < 0x100) { result.WriteByte(0xD9); result.WriteByte((byte)raw.Length); }
            else { result.WriteByte(0xDA); result.WriteByte((byte)(raw.Length >> 8)); result.WriteByte((byte)raw.Length); }
            result.Write(raw);
            from = Skip(file, at);
        }
        result.Write(file.AsSpan(from, item.End - from));
        return result.ToArray();
    }

    /// <summary>Inserts items into an array at a byte position and raises its count, keeping the header kind when it fits.</summary>
    private static byte[] Splice(byte[] file, List list, int at, byte[][] items)
    {
        int count = list.Items.Length + items.Length;
        byte kind = file[list.Header];
        byte[] header = kind == 0xDD || count > 0xFFFF ? [0xDD, (byte)(count >> 24), (byte)(count >> 16), (byte)(count >> 8), (byte)count]
            : kind == 0xDC || count > 15 ? [0xDC, (byte)(count >> 8), (byte)count] : [(byte)(0x90 | count)];
        return [.. file.AsSpan(0, list.Header), .. header, .. file.AsSpan(list.HeaderEnd, at - list.HeaderEnd),
            .. items.SelectMany(i => i), .. file.AsSpan(at)];
    }

    /// <summary>Position of a map's value. The game may repeat a key; the last one counts.</summary>
    private static int Find(byte[] file, int map, string key)
    {
        var (count, at) = Header(file, map, 0x80, 0xDE);
        int found = -1;
        for (int i = 0; i < count; i++)
        {
            int value = Skip(file, at);
            if (IsText(file[at]) && Text(file, at) == key) found = value;
            at = Skip(file, value);
        }
        Require(found >= 0, $"{key} is missing.");
        return found;
    }

    private static List ArrayAt(byte[] file, int at)
    {
        var (count, start) = Header(file, at, 0x90, 0xDC);
        Require(count <= file.Length, "The list is cut short.");
        var items = new Range[count];
        int pos = start;
        for (int i = 0; i < count; i++) items[i] = new(pos, pos = Skip(file, pos));
        return new(at, start, items);
    }

    private static (int Count, int Start) Header(byte[] file, int at, byte small, byte wide)
    {
        byte b = file[at];
        if ((b & 0xF0) == small) return (b & 0x0F, at + 1);
        if (b == wide) return (BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at + 1)), at + 3);
        Require(b == wide + 1, "A list or map was expected.");
        return (checked((int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at + 1))), at + 5);
    }

    private static bool IsText(byte b) => (b & 0xE0) == 0xA0 || b is >= 0xD9 and <= 0xDB;

    private static string Text(byte[] file, int at)
    {
        Require(IsText(file[at]), "Text was expected.");
        int head = file[at] switch { 0xD9 => 2, 0xDA => 3, 0xDB => 5, _ => 1 };
        return Encoding.UTF8.GetString(file.AsSpan(at + head, Skip(file, at) - at - head));
    }

    /// <summary>Position after the value at <paramref name="at"/>.</summary>
    private static int Skip(byte[] file, int at)
    {
        long left = 1;
        while (left-- > 0)
        {
            byte b = file[at];
            int U8() => file[at + 1];
            int U16() => BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at + 1));
            int U32() => checked((int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at + 1)));
            int step = 1;
            switch (b)
            {
                case <= 0x7F or >= 0xE0 or 0xC0 or 0xC2 or 0xC3: break;
                case <= 0x8F: left += (b & 0x0F) * 2; break;
                case <= 0x9F: left += b & 0x0F; break;
                case <= 0xBF: step = 1 + (b & 0x1F); break;
                case 0xC4 or 0xD9: step = 2 + U8(); break;
                case 0xC5 or 0xDA: step = 3 + U16(); break;
                case 0xC6 or 0xDB: step = checked(5 + U32()); break;
                case 0xC7: step = 3 + U8(); break;
                case 0xC8: step = 4 + U16(); break;
                case 0xC9: step = checked(6 + U32()); break;
                case 0xCC or 0xD0: step = 2; break;
                case 0xCD or 0xD1 or 0xD4: step = 3; break;
                case 0xD5: step = 4; break;
                case 0xCA or 0xCE or 0xD2: step = 5; break;
                case 0xD6: step = 6; break;
                case 0xCB or 0xCF or 0xD3: step = 9; break;
                case 0xD7: step = 10; break;
                case 0xD8: step = 18; break;
                case 0xDC: step = 3; left += U16(); break;
                case 0xDD: step = 5; left += U32(); break;
                case 0xDE: step = 3; left += U16() * 2; break;
                case 0xDF: step = 5; left += U32() * 2L; break;
                default: throw new InvalidDataException($"Unknown value 0x{b:x2}.");
            }
            at = checked(at + step);
            Require(at <= file.Length, "The file is cut short.");
        }
        return at;
    }

    // ---- .bxm: binary XML, big-endian. Header (nodes u16 @8, data u16 @10, text bytes u32 @12), then
    // nodes {children, first child or end of siblings, attributes, first data}, data {name, value} text offsets, text ----

    private static byte[]? MergeEffect(byte[] file, int source, int id)
    {
        Require(file.AsSpan(0, 4).SequenceEqual("BXM\0"u8), "Not a binary XML file.");
        int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at));
        int nodes = U16(8), data = U16(10), textSize = checked((int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(12)));
        int dataAt = 16 + nodes * 8, textAt = dataAt + data * 4;
        Require(file.Length == textAt + textSize, "The effect table has another size.");
        string At(int offset)
        {
            var rest = file.AsSpan(textAt + offset);
            return Encoding.UTF8.GetString(rest[..rest.IndexOf((byte)0)]);
        }
        // root > est > one leaf per effect. The leaves have to be the last nodes for a new one to follow them.
        int est = Enumerable.Range(0, U16(16)).Select(i => U16(18) + i).First(n => At(U16(dataAt + U16(16 + n * 8 + 6) * 4)) == "est");
        int first = U16(16 + est * 8 + 2), children = U16(16 + est * 8);
        Require(first + children == nodes, "The effect list is not at the end of the table.");
        int IdEntry(int node)
        {
            int entry = U16(16 + node * 8 + 6), attributes = U16(16 + node * 8 + 4);
            for (int a = 1; a <= attributes; a++)
                if (At(U16(dataAt + (entry + a) * 4)) == "id") return entry + a;
            return -1;
        }
        int donor = -1;
        for (int node = first; node < nodes; node++)
        {
            int entry = IdEntry(node);
            if (entry < 0 || !int.TryParse(At(U16(dataAt + entry * 4 + 2)), out int value)) continue;
            if (value == id) return null;
            if (value == source && donor < 0) donor = node;
        }
        Require(donor >= 0, $"Effect {source} is not listed.");

        int donorAt = 16 + donor * 8, copied = 1 + U16(donorAt + 4), donorData = U16(donorAt + 6);
        Require(nodes < 0xFFFF && data + copied <= 0xFFFF && textSize <= 0xFFFF, "The effect table is full.");
        Require(U16(donorAt) == 0, "The effect entry has children.");
        var idText = Encoding.ASCII.GetBytes(id.ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + "\0");
        var result = new byte[file.Length + 8 + copied * 4 + idText.Length];
        void Put(int at, int value) => BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(at), checked((ushort)value));

        file.AsSpan(0, dataAt).CopyTo(result);
        file.AsSpan(donorAt, 8).CopyTo(result.AsSpan(dataAt));
        file.AsSpan(dataAt, data * 4).CopyTo(result.AsSpan(dataAt + 8));
        file.AsSpan(dataAt + donorData * 4, copied * 4).CopyTo(result.AsSpan(textAt + 8));
        file.AsSpan(textAt).CopyTo(result.AsSpan(textAt + 8 + copied * 4));
        idText.CopyTo(result, result.Length - idText.Length);

        Put(8, nodes + 1);
        Put(10, data + copied);
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(12), textSize + idText.Length);
        Put(16 + est * 8, children + 1);
        for (int node = first; node <= nodes; node++) Put(16 + node * 8 + 2, nodes + 1);
        Put(dataAt + 6, data);
        Put(textAt + 8 + (IdEntry(donor) - donorData) * 4 + 2, textSize);
        return result;
    }
}
