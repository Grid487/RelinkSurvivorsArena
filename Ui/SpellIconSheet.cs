using System.Buffers.Binary;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Builds the ability icon strip from the player's own game files. The atlas holds 160 px icons without smaller copies,
/// so they are decoded and reduced once here; drawing the originals at HUD size would shimmer.
/// </summary>
internal static class SpellIconSheet
{
    public const int Size = 64;

    /// <summary>Icon names in Relink's ability atlas, in the order <c>DrawNativeSpellIcon</c> counts them.</summary>
    public static readonly string[] Sprites =
    [
        "cmn_icablt_pl2200_02", // Lapide: Infinito Creare (Seofon)
        "cmn_icablt_pl0200_07", // Frost Burst: Frozen Blade
        "cmn_icablt_pl2400_05", // Whirlwind: Eye of the Storm
        "cmn_icablt_pl1900_03", // Abyssal Chain: Scourge (Id)
        "cmn_icablt_pl0400_05", // Flame Pillar: Fire
        "cmn_icablt_pl1500_06", // Earth Shatter: Infernal Stomp
        "cmn_icablt_pl0000_07", // Astral Might: Rage
        "cmn_icablt_pl2700_05", // Arcane Haste: Fast Lane
        "cmn_icablt_pl0200_04", // Tempest Reach: Sacred Winds
        "cmn_icablt_pl0300_03", // Duplicator: Double Tap
        "cmn_icablt_pl0400_04", // Magnetism: Gravity Well
        "cmn_icablt_pl2200_08", // Fortune: Seven-Star's Brilliance
        "cmn_icablt_pl0000_03", // Aegis Plate: Phalanx
        "cmn_icablt_pl0000_04", // Vitality: Panacea
        "cmn_icablt_pl1900_01", // Skyfall: Ragnarok Form (Id)
        "cmn_icablt_pl2200_05", // Skybound Surge: Seven-Star Surge (Seofon)
        "cmn_icablt_pl2200_06", // Phantom Flurry: Tempest Blade (Seofon)
        "cmn_icablt_pl2700_08", // Primal Call: Paradise Lost (Sandalphon)
        "cmn_icablt_pl2200_04", // Arcane Arts: Swordshine Aura (Seofon)
        "cmn_icablt_pl2200_07", // Primal Resonance: Astral Resonance (Seofon)
        "cmn_icablt_pl2900_08", // World Sphere: Sphere of Reversal
        "cmn_icablt_pl2600_04", // Spell Echo: Eternity Loop
        "cmn_icablt_pl2400_04", // Gatekeeper Spin: Gallanza
        "cmn_icablt_pl0000_06", // Martial Force: Captain
        "cmn_icablt_pl1800_02", // Event Horizon: Cagliostro
        "cmn_icablt_pl2900_01", // Prism Fracture: Fediel
        "cmn_icablt_pl0400_03", // Stormcaller: Io
        "cmn_icablt_pl2100_04", // Resonance Ring: Sandalphon
        "cmn_icablt_pl1900_04", // Proto Bahamut
    ];

    /// <summary>RGBA pixels of all icons side by side.</summary>
    /// <exception cref="InvalidDataException">The atlas is missing or not in the expected form.</exception>
    public static byte[] Build(NativeUiKit kit)
    {
        if (kit.Archive is not { } archive) throw new InvalidDataException("the game archive cannot be read");
        var strip = new byte[Size * Size * 4 * Sprites.Length];
        for (int i = 0; i < Sprites.Length; i++)
        {
            if (!kit.TryGetAtlasRect(Sprites[i], out var atlas, out var uv)) throw new InvalidDataException($"{Sprites[i]} is not in the game's sprite list");
            if (!archive.TryFind($"ui/fhd/atlas/{atlas}.wtb", out var entry) || !archive.TryReadTexInfo(entry, out var texture) || texture.Format is not (98 or 99))
                throw new InvalidDataException($"{atlas} is not a BC7 texture");
            int x = (int)MathF.Round(uv.X * texture.Width), y = (int)MathF.Round(uv.Y * texture.Height);
            int w = (int)MathF.Round(uv.Z * texture.Width) - x, h = (int)MathF.Round(uv.W * texture.Height) - y;
            if (w is < 16 or > 1024 || h is < 16 or > 1024) throw new InvalidDataException($"{Sprites[i]} has size {w}x{h}");
            var pixels = Decode(archive, entry, texture, x, y, w, h);
            float scale = Math.Min(1f, Size / (float)Math.Max(w, h));
            int tw = Math.Max(1, (int)MathF.Round(w * scale)), th = Math.Max(1, (int)MathF.Round(h * scale));
            var small = Reduce(pixels, w, h, tw, th);
            for (int row = 0; row < th; row++)
                small.AsSpan(row * tw * 4, tw * 4).CopyTo(strip.AsSpan((((Size - th) / 2 + row) * Size * Sprites.Length + i * Size + (Size - tw) / 2) * 4));
        }
        return strip;
    }

    private static byte[] Decode(GameArchive archive, in GameArchive.Entry entry, in GameArchive.TexInfo texture, int x, int y, int w, int h)
    {
        var result = new byte[w * h * 4];
        int firstBlock = x / 4, blocks = (x + w + 3) / 4 - firstBlock;
        var line = new byte[blocks * 16];
        Span<byte> texels = stackalloc byte[64];
        for (int by = y / 4; by * 4 < y + h; by++)
        {
            if (!archive.ReadRange(entry, texture.DataOffset + by * texture.RowBytes + firstBlock * 16L, line)) throw new InvalidDataException("the icon texture is cut short");
            for (int b = 0; b < blocks; b++)
            {
                DecodeBlock(line.AsSpan(b * 16, 16), texels);
                for (int t = 0; t < 16; t++)
                {
                    int px = (firstBlock + b) * 4 + t % 4 - x, py = by * 4 + t / 4 - y;
                    if (px >= 0 && px < w && py >= 0 && py < h) texels.Slice(t * 4, 4).CopyTo(result.AsSpan((py * w + px) * 4));
                }
            }
        }
        return result;
    }

    private static ReadOnlySpan<byte> Weights2 => [0, 21, 43, 64];
    private static ReadOnlySpan<byte> Weights3 => [0, 9, 18, 27, 37, 46, 55, 64];
    private static ReadOnlySpan<byte> Weights4 => [0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64];

    /// <summary>Decodes one BC7 block to 16 RGBA texels. Covers modes 4, 5 and 6, the only ones this atlas uses.</summary>
    internal static void DecodeBlock(ReadOnlySpan<byte> block, Span<byte> texels)
    {
        var bits = new UInt128(BinaryPrimitives.ReadUInt64LittleEndian(block[8..]), BinaryPrimitives.ReadUInt64LittleEndian(block));
        int Take(int count)
        {
            int value = (int)(uint)(bits & (UInt128)((1u << count) - 1));
            bits >>= count;
            return value;
        }
        int mode = 0;
        while (mode < 8 && Take(1) == 0) mode++;
        if (mode is not (4 or 5 or 6)) throw new InvalidDataException($"the icon texture uses BC7 mode {mode}");
        int rotation = mode == 6 ? 0 : Take(2);
        bool swapped = mode == 4 && Take(1) == 1;
        int colorBits = mode == 4 ? 5 : 7, alphaBits = mode == 4 ? 6 : mode == 5 ? 8 : 7;
        Span<int> ends = stackalloc int[8]; // r0 r1 g0 g1 b0 b1 a0 a1
        for (int i = 0; i < 8; i++) ends[i] = Take(i < 6 ? colorBits : alphaBits);
        if (mode == 6)
        {
            int p0 = Take(1), p1 = Take(1);
            for (int i = 0; i < 8; i++) ends[i] = ends[i] << 1 | (i % 2 == 0 ? p0 : p1);
        }
        else
            for (int i = 0; i < 8; i++)
            {
                int width = i < 6 ? colorBits : alphaBits;
                ends[i] = (ends[i] << (8 - width) | ends[i] >> (2 * width - 8)) & 0xFF;
            }
        Span<byte> first = stackalloc byte[16], second = stackalloc byte[16];
        void Weights(Span<byte> into, int width)
        {
            var table = width == 2 ? Weights2 : width == 3 ? Weights3 : Weights4;
            for (int t = 0; t < 16; t++) into[t] = table[Take(t == 0 ? width - 1 : width)];
        }
        Weights(first, mode == 6 ? 4 : 2);
        if (mode == 6) first.CopyTo(second);
        else Weights(second, mode == 4 ? 3 : 2);
        for (int t = 0; t < 16; t++)
        {
            int color = swapped ? second[t] : first[t], alpha = swapped ? first[t] : second[t];
            var texel = texels.Slice(t * 4, 4);
            for (int c = 0; c < 4; c++)
            {
                int weight = c < 3 ? color : alpha;
                texel[c] = (byte)((ends[c * 2] * (64 - weight) + ends[c * 2 + 1] * weight + 32) >> 6);
            }
            if (rotation > 0) (texel[3], texel[rotation - 1]) = (texel[rotation - 1], texel[3]);
        }
    }

    /// <summary>Lanczos reduction with premultiplied alpha, so transparent corners do not darken the edge.</summary>
    private static byte[] Reduce(byte[] source, int w, int h, int tw, int th)
    {
        var from = new float[w * h * 4];
        for (int i = 0; i < from.Length; i += 4)
        {
            float a = source[i + 3];
            for (int c = 0; c < 3; c++) from[i + c] = source[i + c] * a / 255f;
            from[i + 3] = a;
        }
        var wide = Resample(from, w, h, tw, 4, w * 4);
        var full = Resample(wide, h, tw, th, tw * 4, 4);
        var result = new byte[tw * th * 4];
        for (int i = 0; i < result.Length; i += 4)
        {
            float a = Math.Clamp(full[i + 3], 0f, 255f);
            for (int c = 0; c < 3; c++) result[i + c] = a < 0.5f ? (byte)0 : (byte)Math.Clamp(full[i + c] * 255f / a + 0.5f, 0f, 255f);
            result[i + 3] = (byte)(a + 0.5f);
        }
        return result;

        // Resizes one axis of an RGBA image. Steps are in floats: along the axis, and from one line to the next.
        static float[] Resample(float[] input, int length, int lines, int target, int step, int lineStep)
        {
            var output = new float[target * lines * 4];
            bool horizontal = step == 4;
            float scale = length / (float)target, support = 3f * scale;
            for (int t = 0; t < target; t++)
            {
                float center = (t + 0.5f) * scale;
                int low = Math.Max(0, (int)(center - support + 0.5f)), high = Math.Min(length, (int)(center + support + 0.5f));
                var weights = new float[high - low];
                float total = 0;
                for (int s = low; s < high; s++) total += weights[s - low] = Lanczos((s + 0.5f - center) / scale);
                for (int line = 0; line < lines; line++)
                {
                    int to = horizontal ? (line * target + t) * 4 : (t * lines + line) * 4;
                    for (int s = low; s < high; s++)
                        for (int c = 0; c < 4; c++) output[to + c] += input[line * lineStep + s * step + c] * weights[s - low] / total;
                }
            }
            return output;
        }

        static float Lanczos(float x)
        {
            if (x == 0) return 1f;
            if (MathF.Abs(x) >= 3f) return 0f;
            float p = MathF.PI * x;
            return 3f * MathF.Sin(p) * MathF.Sin(p / 3f) / (p * p);
        }
    }
}
