using System.Buffers.Binary;
using System.Text;
using ChaosSurvivors;

/// <summary>Rules for adding rows to shared game files. tools/check_mod_orders.py covers the real files and mods.</summary>
internal static class QuestPackChecks
{
    private const string Registry = "quest/ex/baseinfofolderlist.msg", English = "system/table/text/en/text_stage.msg";
    private const string Bgm = "system/table/quest_bgm_table.tbl", Lot = "system/table/loading_lot.tbl", Union = "effect/so0300.bxm";

    public static void Run()
    {
        Check(QuestPack.SharedFiles.Length == 28 && QuestPack.SharedFiles.Distinct().Count() == 28, "The shared file list changed.");

        // The quest list runs from high to low; the new entry goes between its neighbours, or last.
        Check(Same(QuestPack.Merge(Registry, Quests("40a401", "40a331", "40a310")), Quests("40a401", "40a332", "40a331", "40a310")), "Wrong place in the quest list.");
        Check(Same(QuestPack.Merge(Registry, Quests("40a401", "40a310")), Quests("40a401", "40a332", "40a310")), "Wrong place without Skyfarer Arena.");
        // A sixteenth entry no longer fits the short list header.
        var many = Enumerable.Range(0, 14).Select(i => $"50a4{i:00}").Reverse().ToArray();
        Check(Same(QuestPack.Merge(Registry, Quests([.. many, "40a310"])), Quests([.. many, "40a332", "40a310"])), "The longer list header is wrong.");

        var text = Rows(("TXT_QR_40A310", "Old"), ("TXT_QR_40A331", "Arena"));
        var merged = QuestPack.Merge(English, text)!;
        Check(merged.AsSpan().IndexOf("TXT_QR_40A332"u8) > 0 && merged.AsSpan().IndexOf("Chaos++ Survivors"u8) > 0 &&
            merged.AsSpan().IndexOf("TXT_QO_40A332"u8) > 0 && merged.AsSpan().IndexOf("TXT_QT_SURVIVE_40A332"u8) > 0, "Quest text is missing.");
        Check(merged.AsSpan(8, text.Length - 8).SequenceEqual(text.AsSpan(8)), "Existing text changed.");

        var bgm = Table(64, 8, 0x40A309, 0x40A331);
        BinaryPrimitives.WriteUInt32LittleEndian(bgm.AsSpan(8 + 24), 270);
        var music = QuestPack.Merge(Bgm, bgm)!;
        Check(BinaryPrimitives.ReadInt32LittleEndian(music) == 3 && BinaryPrimitives.ReadUInt32LittleEndian(music.AsSpan(136 + 8)) == QuestPack.QuestId &&
            BinaryPrimitives.ReadUInt32LittleEndian(music.AsSpan(136 + 16)) == 270 && music.AsSpan(4, 132).SequenceEqual(bgm.AsSpan(4)), "The music row is wrong.");
        Check(QuestPack.Merge(Lot, Table(36, 8, 0x40A310, 0x40A310, 0x40A331))!.Length == 8 + 5 * 36, "Both loading rows must be copied.");

        var effects = Effects("0200", "0201");
        var union = QuestPack.Merge(Union, effects)!;
        Check(Same(union, Effects("0200", "0201", "9200")), "The effect entry is wrong.");

        var good = new (string Path, byte[] File)[]
        {
            (Registry, Quests("40a401", "40a310")), (English, text), (Bgm, bgm), (Lot, Table(36, 8, 0x40A310, 0x40A310)), (Union, effects),
        };
        foreach (var (path, file) in good)
        {
            var copy = file.ToArray();
            var once = QuestPack.Merge(path, file)!;
            Check(file.AsSpan().SequenceEqual(copy), $"{path}: the source was edited.");
            Check(QuestPack.Merge(path, once) is null, $"{path}: rows were added twice.");
            // A damaged file must be refused, never half-merged.
            for (int length = 0; length < file.Length; length++) Refused(path, file[..length]);
        }
        // Rows to copy that are missing or doubled mean another game version.
        Refused(Registry, Quests("40a401"));
        Refused(English, Rows(("TXT_QR_40A309", "Other")));
        Refused(Lot, Table(36, 8, 0x40A310));
        Refused(Bgm, Table(64, 8, 0x40A309));
        Refused(Union, Effects("0201"));
    }

    private static void Refused(string path, byte[] file)
    {
        try { QuestPack.Merge(path, file); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException($"{path}: a file of {file.Length} bytes should have been refused.");
    }

    private static byte[] Text(string value)
    {
        var raw = Encoding.UTF8.GetBytes(value);
        return raw.Length < 32 ? [(byte)(0xA0 | raw.Length), .. raw] : [0xD9, (byte)raw.Length, .. raw];
    }

    private static byte[] List(byte[][] items) =>
        [.. items.Length < 16 ? new[] { (byte)(0x90 | items.Length) } : [0xDC, 0, (byte)items.Length], .. items.SelectMany(i => i)];

    private static byte[] Quests(params string[] names) =>
        [0x81, .. Text("FolderList"), .. List(names.Select(n => (byte[])[0x81, .. Text("folderName"), .. Text(n)]).ToArray())];

    private static byte[] Rows(params (string Id, string Text)[] rows) =>
        [0x81, .. Text("rows_"), .. List(rows.Select(r => (byte[])[0x81, .. Text("column_"), 0x83, .. Text("id_hash_"), .. Text(r.Id),
            .. Text("subid_hash_"), .. Text(""), .. Text("text_"), .. Text(r.Text)]).ToArray())];

    private static byte[] Table(int size, int idAt, params uint[] ids)
    {
        var file = new byte[8 + size * ids.Length];
        BinaryPrimitives.WriteInt32LittleEndian(file, ids.Length);
        for (int i = 0; i < ids.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(8 + i * size + idAt), ids[i]);
        return file;
    }

    /// <summary>root > est > data(id, sst) for each id, laid out the way the game's files are.</summary>
    private static byte[] Effects(params string[] ids)
    {
        byte[] words = [.. "root\0est\0data\0id\0sst\0"u8, .. "0\0"u8];
        int text = words.Length;
        int total = 2 + ids.Length;
        List<int> nodes = [1, 1, 0, 0, ids.Length, 2, 0, 1], data = [0, 0xFFFF, 5, 0xFFFF];
        foreach (var id in ids)
        {
            nodes.AddRange([0, total, 2, data.Count / 2]);
            data.AddRange([9, 0xFFFF, 14, text, 17, 21]);
            text += id.Length + 1;
        }
        IEnumerable<byte> Big(IEnumerable<int> values) => values.SelectMany(v => new[] { (byte)(v >> 8), (byte)v });
        return [.. "BXM\0"u8, 0, 0, 0, 0, .. Big([total, data.Count / 2, 0, text]), .. Big(nodes), .. Big(data), .. words,
            .. ids.SelectMany(id => Encoding.ASCII.GetBytes(id + "\0"))];
    }

    private static bool Same(byte[]? a, byte[] b) => a is not null && a.AsSpan().SequenceEqual(b);
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
