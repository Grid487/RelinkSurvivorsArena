using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Relink's own UI typeface inside ImGui. The game keeps PF DIN Text Pro as a distance-field glyph sheet
/// (<c>font/tt_pfdintextpro-medium_1.wtb</c>, BC4) with a BMFont-style MessagePack table (<c>font/tt_pfdintextpro-medium.msg</c>).
/// Both are read at runtime from the user's archives; nothing is shipped. Each glyph is added to an existing ImGui font
/// (the TTF stand-in, which keeps covering symbols PF DIN lacks) as a custom glyph, then rasterised from the distance field
/// at that font's pixel size after the atlas is built.
/// Use: <see cref="Load"/>, <see cref="Inject"/> per font, build the atlas, then <see cref="Finish"/> before uploading it.
/// </summary>
internal sealed unsafe class NativeSdfFont
{
    private readonly record struct Glyph(int X, int Y, int W, int H, float OffX, float OffY, float Advance);
    private readonly record struct Pending(ImFontPtr Font, int Rect, int Codepoint, Glyph G, float Scale, float Fx, float Fy, int TopRel, int W, int H, float Bias);

    private readonly byte[] _sdf;
    private readonly int _sheetW, _sheetH;
    private readonly float _size, _padding, _base;
    private readonly Dictionary<int, Glyph> _glyphs;
    private readonly List<Pending> _pending = new();

    public string Name { get; }
    public int GlyphCount => _glyphs.Count;

    private NativeSdfFont(string name, byte[] sdf, int w, int h, float size, float padding, float baseLine, Dictionary<int, Glyph> glyphs)
    {
        Name = name; _sdf = sdf; _sheetW = w; _sheetH = h; _size = size; _padding = padding; _base = baseLine; _glyphs = glyphs;
    }

    public static NativeSdfFont? Load(GameArchive? archive, string name = "tt_pfdintextpro-medium")
    {
        if (archive is null) return null;
        try
        {
            var msg = archive.Read($"font/{name}.msg");
            var wtb = archive.Read($"font/{name}_1.wtb");
            if (msg is null || wtb is null) return null;
            if (MsgPack.Read(msg) is not Dictionary<string, object?> root) return null;
            if (root.GetValueOrDefault("info") is not Dictionary<string, object?> info) return null;
            if (root.GetValueOrDefault("character") is not Dictionary<string, object?> chars ||
                chars.GetValueOrDefault("elements") is not List<object?> elements) return null;
            float F(Dictionary<string, object?> d, string k, float def = 0f) => d.GetValueOrDefault(k) switch
            {
                long l => l, double v => (float)v, _ => def,
            };
            var glyphs = new Dictionary<int, Glyph>();
            foreach (var o in elements)
            {
                if (o is not Dictionary<string, object?> e || e.GetValueOrDefault("id") is not long id) continue;
                var cp = DecodeId(id);
                if (cp <= 0 || cp > 0xFFFF) continue;
                var pad = F(info, "padding", 6f);
                var adv = e.ContainsKey("glyph_advance") ? F(e, "glyph_advance") : F(e, "advance") - 2f * pad;
                glyphs[cp] = new Glyph((int)F(e, "x"), (int)F(e, "y"), (int)F(e, "w"), (int)F(e, "h"), F(e, "offsetX"), F(e, "offsetY"), adv);
            }
            if (!TryDecodeBc4(wtb, out var sdf, out var w, out var h)) return null;
            return new NativeSdfFont(name, sdf, w, h, F(info, "size", 38f), F(info, "padding", 6f), F(info, "base", 29f), glyphs);
        }
        catch (Exception ex)
        {
            Log.Warn($"NativeFont: {name} unavailable ({ex.GetType().Name}: {ex.Message})");
            return null;
        }
    }

    /// <summary>The sheet stores glyph ids as their UTF-8 bytes packed big-endian (0xC2A0 = U+00A0).</summary>
    private static int DecodeId(long id)
    {
        if (id < 0x80) return (int)id;
        Span<byte> b = stackalloc byte[4];
        var n = 0;
        for (var shift = 24; shift >= 0; shift -= 8)
        {
            var v = (byte)((id >> shift) & 0xFF);
            if (n == 0 && v == 0) continue;
            b[n++] = v;
        }
        var s = Encoding.UTF8.GetString(b[..n]);
        return s.Length == 1 ? s[0] : -1;
    }

    /// <summary>
    /// Em size (pixels) per ImGui font pixel size for a TTF, so PF DIN matches the stand-in's em: ImGui sizes a TTF by
    /// ascender - descender (hhea); the em is unitsPerEm of that.
    /// </summary>
    public static float EmPerSize(string ttfPath)
    {
        try
        {
            using var fs = File.OpenRead(ttfPath);
            Span<byte> head = stackalloc byte[12];
            fs.ReadExactly(head);
            var tables = BinaryPrimitives.ReadUInt16BigEndian(head.Slice(4, 2));
            int upm = 0, asc = 0, desc = 0;
            Span<byte> rec = stackalloc byte[16];
            var dir = new List<(string Tag, uint Off)>();
            for (var i = 0; i < tables; i++)
            {
                fs.ReadExactly(rec);
                dir.Add((Encoding.ASCII.GetString(rec[..4]), BinaryPrimitives.ReadUInt32BigEndian(rec.Slice(8, 4))));
            }
            Span<byte> buf = stackalloc byte[8];
            foreach (var (tag, off) in dir)
            {
                if (tag == "head") { fs.Position = off + 18; fs.ReadExactly(buf[..2]); upm = BinaryPrimitives.ReadUInt16BigEndian(buf); }
                if (tag == "hhea") { fs.Position = off + 4; fs.ReadExactly(buf[..4]); asc = BinaryPrimitives.ReadInt16BigEndian(buf); desc = BinaryPrimitives.ReadInt16BigEndian(buf.Slice(2, 2)); }
            }
            if (upm > 0 && asc - desc > 0) return upm / (float)(asc - desc);
        }
        catch { }
        return 0.8f;
    }

    /// <summary>
    /// Adds PF DIN glyphs to <paramref name="font"/> (an ImGui font of <paramref name="sizePx"/>). Call before the atlas is
    /// built. <paramref name="emScale"/> scales the em relative to the stand-in; <paramref name="weight"/> thickens
    /// (+) or thins (-) strokes in distance-field units (0.03 is about one sheet pixel).
    /// </summary>
    public void Inject(ImFontAtlasPtr atlas, ImFontPtr font, float sizePx, float emPerSize, float emScale = 1f, float weight = 0f)
    {
        if (font.NativePtr == null) return;
        var s = sizePx * emPerSize * emScale / _size;
        foreach (var (cp, g) in _glyphs)
        {
            var left = g.OffX * s;
            var top = (g.OffY - _base) * s;
            var ox = (int)MathF.Floor(left); var fx = left - ox;
            var oy = (int)MathF.Floor(top); var fy = top - oy;
            int w = Math.Max(1, (int)MathF.Ceiling(fx + g.W * s));
            int h = Math.Max(1, (int)MathF.Ceiling(fy + g.H * s));
            if (g.W == 0 || g.H == 0) { w = h = 1; }
            var rect = atlas.AddCustomRectFontGlyph(font, (ushort)cp, w, h, g.Advance * s, new Vector2(ox, 0));
            _pending.Add(new Pending(font, rect, cp, g, s, fx, fy, oy, w, h, weight));
        }
    }

    /// <summary>After the atlas is built: rasterises every injected glyph and places it on the font's baseline.</summary>
    public int Finish(ImFontAtlasPtr atlas)
    {
        if (_pending.Count == 0) return 0;
        atlas.GetTexDataAsRGBA32(out byte* pixels, out int tw, out int th);
        if (pixels == null) return 0;
        var done = 0;
        foreach (var p in _pending)
        {
            var r = atlas.GetCustomRectByIndex(p.Rect);
            if (r.NativePtr == null || r.X == 0xFFFF) continue;
            if (p.G.W > 0 && p.G.H > 0) Rasterise(p, pixels, tw, th, r.X, r.Y);
            var glyph = p.Font.FindGlyphNoFallback((ushort)p.Codepoint);
            if (glyph.NativePtr != null)
            {
                // Native 1.91 ImFontGlyph: { uint Colored:1, Visible:1, Codepoint:30; float AdvanceX, X0, Y0, X1, Y1, U0, V0, U1, V1 }.
                // ImGui.NET's wrapper expands the bitfield into three uints, so its X0/Y0 properties point at the wrong
                // floats; write the native layout directly.
                var g = (float*)glyph.NativePtr;
                if ((((uint*)g)[0] >> 2) == (uint)p.Codepoint)
                {
                    var baseline = MathF.Round(p.Font.Ascent);
                    g[3] = baseline + p.TopRel;  // Y0
                    g[5] = g[3] + p.H;           // Y1
                }
            }
            done++;
        }
        _pending.Clear();
        return done;
    }

    private void Rasterise(in Pending p, byte* pixels, int tw, int th, int rx, int ry)
    {
        var g = p.G;
        var spread = 2f * _padding; // sheet pixels covered by the full 0..1 distance range
        for (var j = 0; j < p.H; j++)
        {
            var ty = ry + j;
            if (ty >= th) break;
            for (var i = 0; i < p.W; i++)
            {
                var tx = rx + i;
                if (tx >= tw) break;
                var qx = (i + 0.5f - p.Fx) / p.Scale;
                var qy = (j + 0.5f - p.Fy) / p.Scale;
                float cov = 0f;
                if (qx >= 0 && qy >= 0 && qx <= g.W && qy <= g.H)
                {
                    var v = Sample(g.X + qx - 0.5f, g.Y + qy - 0.5f, g);
                    var dist = (v - 0.5f + p.Bias) * spread * p.Scale; // screen pixels
                    cov = Math.Clamp(dist + 0.5f, 0f, 1f);
                }
                var o = ((long)ty * tw + tx) * 4;
                pixels[o] = 255; pixels[o + 1] = 255; pixels[o + 2] = 255;
                pixels[o + 3] = (byte)(cov * 255f + 0.5f);
            }
        }
    }

    private float Sample(float x, float y, in Glyph g)
    {
        x = Math.Clamp(x, g.X, g.X + g.W - 1);
        y = Math.Clamp(y, g.Y, g.Y + g.H - 1);
        var x0 = (int)x; var y0 = (int)y;
        var x1 = Math.Min(x0 + 1, _sheetW - 1); var y1 = Math.Min(y0 + 1, _sheetH - 1);
        float ax = x - x0, ay = y - y0;
        float a = _sdf[y0 * _sheetW + x0], b = _sdf[y0 * _sheetW + x1], c = _sdf[y1 * _sheetW + x0], d = _sdf[y1 * _sheetW + x1];
        return ((a + (b - a) * ax) * (1 - ay) + (c + (d - c) * ax) * ay) / 255f;
    }

    private static bool TryDecodeBc4(byte[] wtb, out byte[] pixels, out int width, out int height)
    {
        pixels = []; width = height = 0;
        var s = wtb.AsSpan();
        if (s.Length < 0x80 || BinaryPrimitives.ReadUInt32LittleEndian(s) != 0x00425457u) return false;
        var offTbl = (int)BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(12, 4));
        var tex = (int)BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(offTbl, 4));
        var dds = s[tex..];
        if (BinaryPrimitives.ReadUInt32LittleEndian(dds) != 0x20534444u) return false;
        height = (int)BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(12, 4));
        width = (int)BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(16, 4));
        var four = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(84, 4));
        int data;
        if (four == 0x30315844u)
        {
            var fmt = BinaryPrimitives.ReadUInt32LittleEndian(dds.Slice(128, 4));
            if (fmt is not (80 or 81)) return false;
            data = 148;
        }
        else if (four == 0x31495441u) data = 128; // ATI1
        else return false;
        int bw = (width + 3) / 4, bh = (height + 3) / 4;
        if (dds.Length < data + bw * bh * 8) return false;
        pixels = new byte[width * height];
        Span<byte> pal = stackalloc byte[8];
        for (var by = 0; by < bh; by++)
        for (var bx = 0; bx < bw; bx++)
        {
            var blk = dds.Slice(data + (by * bw + bx) * 8, 8);
            int r0 = blk[0], r1 = blk[1];
            pal[0] = (byte)r0; pal[1] = (byte)r1;
            if (r0 > r1) for (var k = 1; k < 7; k++) pal[k + 1] = (byte)(((7 - k) * r0 + k * r1) / 7);
            else { for (var k = 1; k < 5; k++) pal[k + 1] = (byte)(((5 - k) * r0 + k * r1) / 5); pal[6] = 0; pal[7] = 255; }
            ulong bits = 0;
            for (var k = 0; k < 6; k++) bits |= (ulong)blk[2 + k] << (8 * k);
            for (var t = 0; t < 16; t++)
            {
                int px = bx * 4 + (t & 3), py = by * 4 + (t >> 2);
                if (px < width && py < height) pixels[py * width + px] = pal[(int)((bits >> (3 * t)) & 7)];
            }
        }
        return true;
    }

    /// <summary>Minimal MessagePack reader (maps, arrays, strings, numbers, bools, nil).</summary>
    private static class MsgPack
    {
        public static object? Read(byte[] data) { var pos = 0; return Value(data, ref pos); }

        private static object? Value(byte[] d, ref int p)
        {
            var b = d[p++];
            if (b <= 0x7f) return (long)b;
            if (b >= 0xe0) return (long)(sbyte)b;
            if ((b & 0xf0) == 0x80) return Map(d, ref p, b & 0x0f);
            if ((b & 0xf0) == 0x90) return Array(d, ref p, b & 0x0f);
            if ((b & 0xe0) == 0xa0) return Str(d, ref p, b & 0x1f);
            switch (b)
            {
                case 0xc0: return null;
                case 0xc2: return false;
                case 0xc3: return true;
                case 0xca: { var v = BinaryPrimitives.ReadSingleBigEndian(d.AsSpan(p, 4)); p += 4; return (double)v; }
                case 0xcb: { var v = BinaryPrimitives.ReadDoubleBigEndian(d.AsSpan(p, 8)); p += 8; return v; }
                case 0xcc: return (long)d[p++];
                case 0xcd: { var v = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p, 2)); p += 2; return (long)v; }
                case 0xce: { var v = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(p, 4)); p += 4; return (long)v; }
                case 0xcf: { var v = BinaryPrimitives.ReadUInt64BigEndian(d.AsSpan(p, 8)); p += 8; return (long)v; }
                case 0xd0: return (long)(sbyte)d[p++];
                case 0xd1: { var v = BinaryPrimitives.ReadInt16BigEndian(d.AsSpan(p, 2)); p += 2; return (long)v; }
                case 0xd2: { var v = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(p, 4)); p += 4; return (long)v; }
                case 0xd3: { var v = BinaryPrimitives.ReadInt64BigEndian(d.AsSpan(p, 8)); p += 8; return v; }
                case 0xd9: return Str(d, ref p, d[p++]);
                case 0xda: { var n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p, 2)); p += 2; return Str(d, ref p, n); }
                case 0xdb: { var n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(p, 4)); p += 4; return Str(d, ref p, n); }
                case 0xdc: { var n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p, 2)); p += 2; return Array(d, ref p, n); }
                case 0xdd: { var n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(p, 4)); p += 4; return Array(d, ref p, n); }
                case 0xde: { var n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p, 2)); p += 2; return Map(d, ref p, n); }
                case 0xdf: { var n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(p, 4)); p += 4; return Map(d, ref p, n); }
                case 0xc4: { var n = d[p++]; p += n; return null; }
                case 0xc5: { var n = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p, 2)); p += 2 + n; return null; }
                case 0xc6: { var n = (int)BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(p, 4)); p += 4 + n; return null; }
                default: throw new InvalidDataException($"msgpack 0x{b:x2}");
            }
        }

        private static string Str(byte[] d, ref int p, int n) { var s = Encoding.UTF8.GetString(d, p, n); p += n; return s; }

        private static List<object?> Array(byte[] d, ref int p, int n)
        {
            var list = new List<object?>(n);
            for (var i = 0; i < n; i++) list.Add(Value(d, ref p));
            return list;
        }

        private static Dictionary<string, object?> Map(byte[] d, ref int p, int n)
        {
            var map = new Dictionary<string, object?>(n);
            for (var i = 0; i < n; i++)
            {
                var key = Value(d, ref p)?.ToString() ?? "";
                map[key] = Value(d, ref p);
            }
            return map;
        }
    }
}
