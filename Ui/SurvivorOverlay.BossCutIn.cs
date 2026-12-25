using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>Timeline of the boss arrival cut-in, in seconds: a slash crosses the screen, the band tears open along it,
/// the art and the name land, and the band shuts back into the slash.</summary>
internal static class BossCutInTiming
{
    public const float OpenStart = 0.10f, OpenEnd = 0.34f, LandEnd = 0.52f, CloseStart = 2.95f, TotalSeconds = 3.40f;

    public static bool IsActive(float t) => float.IsFinite(t) && t >= 0f && t < TotalSeconds;

    /// <summary>0..1 how far the slash has crossed the screen.</summary>
    public static float Slash(float t) => Out(t / 0.16f);

    /// <summary>0..1 height of the band.</summary>
    public static float Open(float t) =>
        t < CloseStart ? Out((t - OpenStart) / (OpenEnd - OpenStart)) : 1f - Cube((t - CloseStart) / 0.26f);

    /// <summary>0..1 the art and the name sliding into place.</summary>
    public static float Land(float t) => Out((t - OpenStart) / (LandEnd - OpenStart));

    /// <summary>One soft pulse on impact. It never repeats, so the cut-in cannot strobe.</summary>
    public static float Impact(float t) => t < OpenStart ? 0f : MathF.Pow(1f - Math.Clamp((t - OpenStart) / 0.55f, 0f, 1f), 2f);

    /// <summary>Opacity of the slash line that is left when the band has shut.</summary>
    public static float Tail(float t) => 1f - Math.Clamp((t - CloseStart - 0.14f) / (TotalSeconds - CloseStart - 0.14f), 0f, 1f);

    private static float Out(float u) { u = 1f - Math.Clamp(u, 0f, 1f); return 1f - u * u * u; }
    private static float Cube(float u) { u = Math.Clamp(u, 0f, 1f); return u * u * u; }
}

/// <summary>
/// Boss arrival cut-in. It uses the game's own art, read from the player's archives at run time: the bestiary painting for
/// monsters, the cut-out portrait for characters. The streaks and sparks are the stock "boss battle" telop sprites.
/// The band never takes input and closes by itself; without any art it still shows the drawn band and the name.
/// </summary>
internal sealed unsafe partial class SurvivorOverlay
{
    /// <summary>Where to look in a boss's art. A painting is cropped around (U, V) at Span of its width; a cut-out portrait
    /// stands on the band's lower edge.</summary>
    private readonly record struct BossArt(string Name, bool Portrait, float U = 0.5f, float V = 0.4f, float Span = 0.8f);

    private static BossArt BossArtFor(int model) => model switch
    {
        0x2000 or 0x2100 or 0x2300 or 0x2400 or 0x7700 or 0x8200 or 0x8300 => new($"cmn_chrvo_em{model:x4}_00", true),
        0x8000 => new("cmn_chrvo_pl2200_00", true), // Seofon and Tweyen fight as bosses but keep their crew portraits
        0x8100 => new("cmn_chrvo_pl2300_00", true),
        _ => BossPainting(model),
    };

    private static BossArt BossPainting(int model)
    {
        // Where the head is in each bestiary painting.
        var (u, v, span) = model switch
        {
            0x0005 => (0.50f, 0.27f, 0.72f),
            0x0102 => (0.50f, 0.20f, 0.72f),
            0x0103 => (0.60f, 0.24f, 0.78f),
            0x0500 => (0.62f, 0.38f, 0.74f),
            0x0501 => (0.45f, 0.30f, 0.76f),
            0x0502 => (0.40f, 0.34f, 0.76f),
            0x0706 => (0.50f, 0.34f, 0.80f),
            0x1700 => (0.36f, 0.42f, 0.72f),
            0x1800 => (0.42f, 0.34f, 0.80f),
            0x2200 => (0.50f, 0.22f, 0.72f),
            0x3100 => (0.55f, 0.26f, 0.78f),
            0x7200 => (0.52f, 0.28f, 0.70f),
            0x7300 => (0.50f, 0.50f, 0.72f),
            0x7600 => (0.50f, 0.22f, 0.74f),
            _ => (0.50f, 0.36f, 0.78f),
        };
        return new($"cmn_imgbook_em{model:x4}_00", false, u, v, span);
    }

    private sealed class BossArtSlot
    {
        public BossArt Art;
        public Task<(byte[] Pixels, GameArchive.TexInfo Info)?>? Loading;
        public nint Srv;
        public int Width, Height;
    }

    private readonly BossArtSlot?[] _bossArt = new BossArtSlot?[2];
    private int _lastBossCutInId;
    private float _bossCutInElapsed = 99f;
    private float _bossCutInWait;
    private BossCutInState? _bossCutIn;

    private bool BossCutInActive => _bossCutIn is not null && BossCutInTiming.IsActive(_bossCutInElapsed);

    /// <summary>Starts, advances and draws the cut-in. Returns true while it owns the arrival band.</summary>
    private bool DrawBossCutIn(ImDrawListPtr dl, Vector2 screen, float s, HudState hud)
    {
        if (hud.BossCutIn is { Id: > 0 } next && next.Id != _lastBossCutInId)
        {
            _lastBossCutInId = next.Id;
            StartBossCutIn(next);
        }
        if (_bossCutIn is not { } boss || !BossCutInActive) return false;

        var dt = Math.Min(ImGui.GetIO().DeltaTime, 0.05f);
        // The art is read on a worker thread. Give it a moment before the slash, never more than a third of a second.
        if (_bossCutInElapsed <= 0f && _bossCutInWait < 0.33f && !BossArtReady())
        {
            _bossCutInWait += dt;
            return false;
        }
        DrawBossCutInFrame(dl, screen, s, _bossCutInElapsed, boss);
        _bossCutInElapsed += dt;
        return true;
    }

    private void StartBossCutIn(BossCutInState boss)
    {
        _bossCutIn = boss;
        _bossCutInElapsed = 0f;
        _bossCutInWait = 0f;
        LoadBossArt(0, boss.Model);
        LoadBossArt(1, boss.PartnerModel);
        // A merchant band that was on screen starts over once the boss has had its moment.
        if (SierokarteCutInTiming.IsActive(_sieroCutInElapsed)) _sieroCutInElapsed = 0f;
        if (SierokarteCutInTiming.IsActive(_historiathCutInElapsed)) _historiathCutInElapsed = 0f;
        if (SierokarteCutInTiming.IsActive(_rolanCutInElapsed)) _rolanCutInElapsed = 0f;
    }

    private void LoadBossArt(int index, int model)
    {
        var art = model != 0 ? BossArtFor(model) : default;
        if (_bossArt[index] is { } current)
        {
            if (current.Art == art) return;
            if (current.Srv != 0) Dx11.Release(current.Srv);
            _bossArt[index] = null;
        }
        if (model == 0 || _ui?.Archive is not { } archive) return;
        bool hi = NativeUiKit.ScreenScale() > 1.2f;
        _bossArt[index] = new BossArtSlot { Art = art, Loading = Task.Run(() => ReadBossArt(archive, art, hi)) };
    }

    private static (byte[], GameArchive.TexInfo)? ReadBossArt(GameArchive archive, BossArt art, bool hi)
    {
        try
        {
            string folder = art.Portrait ? "chara_voice" : "image_bookem";
            // Portraits are only 224 px in the 1080p set and stand taller than that here, so they always use the 4K set.
            string[] roots = hi || art.Portrait ? ["ui/layouts", "ui/fhd/layouts"] : ["ui/fhd/layouts", "ui/layouts"];
            foreach (var root in roots)
            {
                if (!archive.TryFind($"{root}/common/{folder}/noatlastextures/{art.Name}.wtb", out var entry)
                    || !archive.TryReadTexInfo(entry, out var info)) continue;
                var bytes = info.RowBytes * ((info.Height + info.BlockDim - 1) / info.BlockDim);
                if (bytes is <= 0 or > 32L * 1024 * 1024) continue;
                var pixels = new byte[bytes];
                if (archive.ReadRange(entry, info.DataOffset, pixels)) return (pixels, info);
            }
        }
        catch { /* the drawn band needs no art */ }
        return null;
    }

    internal bool PreviewBossArtReady() => BossArtReady();

    private bool BossArtReady()
    {
        bool ready = true;
        foreach (var slot in _bossArt)
        {
            if (slot?.Loading is not { } loading) continue;
            if (!loading.IsCompleted) { ready = false; continue; }
            slot.Loading = null;
            if (loading.Status != TaskStatus.RanToCompletion || loading.Result is not { } art || _device == 0) continue;
            slot.Srv = CreateStaticTexture(art.Pixels, art.Info);
            slot.Width = art.Info.Width;
            slot.Height = art.Info.Height;
        }
        return ready;
    }

    private nint CreateStaticTexture(byte[] pixels, GameArchive.TexInfo info)
    {
        fixed (byte* ptr = pixels)
        {
            var desc = new Dx11.D3D11_TEXTURE2D_DESC
            {
                Width = (uint)info.Width, Height = (uint)info.Height, MipLevels = 1, ArraySize = 1, Format = info.Format,
                SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                Usage = Dx11.D3D11_USAGE_DEFAULT, BindFlags = Dx11.D3D11_BIND_SHADER_RESOURCE,
            };
            var init = new Dx11.D3D11_SUBRESOURCE_DATA { pSysMem = (nint)ptr, SysMemPitch = (uint)info.RowBytes };
            nint tex = 0, srv = 0;
            if (Dx11.DeviceCreateTexture2D(_device, &desc, &init, &tex) < 0 || tex == 0) return 0;
            var view = new Dx11.D3D11_SHADER_RESOURCE_VIEW_DESC { Format = info.Format, ViewDimension = Dx11.D3D11_SRV_DIMENSION_TEXTURE2D, MipLevels = 1 };
            var hr = Dx11.DeviceCreateShaderResourceView(_device, tex, &view, &srv);
            Dx11.Release(tex);
            return hr < 0 ? 0 : srv;
        }
    }

    private void ReleaseBossArt()
    {
        for (int i = 0; i < _bossArt.Length; i++)
        {
            if (_bossArt[i] is { Srv: not 0 } slot) Dx11.Release(slot.Srv);
            _bossArt[i] = null;
        }
        _bossCutIn = null;
    }

    private void DrawBossCutInFrame(ImDrawListPtr dl, Vector2 screen, float s, float t, BossCutInState boss)
    {
        if (!BossCutInTiming.IsActive(t)) return;
        BossArtReady();
        float slash = BossCutInTiming.Slash(t), open = BossCutInTiming.Open(t), land = BossCutInTiming.Land(t);
        float impact = BossCutInTiming.Impact(t), tail = BossCutInTiming.Tail(t);

        // Everything is laid out on a level band and the finished vertices are tilted as one piece.
        const float angle = -0.042f;
        var pivot = new Vector2(screen.X * 0.5f, 262f * s);
        int firstVertex = dl.VtxBuffer.Size;

        float cx = pivot.X, cy = pivot.Y;
        float reach = screen.X * 0.5f + 60f * s;
        float half = 92f * s * open;
        float content = Math.Min(screen.X * 0.5f, 960f * s); // ultrawide screens keep the 16:9 layout in the middle

        if (impact > 0.01f)
        {
            // A crimson breath behind the band, above and below it.
            float g = 210f * s * (0.6f + 0.4f * land);
            var red = Fade(Crimson, 0.34f * impact);
            QuadGradient(dl, new(cx - reach, cy - g), new(cx + reach, cy - g), new(cx + reach, cy), new(cx - reach, cy), Fade(red, 0f), Fade(red, 0f), red, red);
            QuadGradient(dl, new(cx - reach, cy), new(cx + reach, cy), new(cx + reach, cy + g), new(cx - reach, cy + g), red, red, Fade(red, 0f), Fade(red, 0f));
        }

        if (half > 0.5f)
        {
            // The stock party list owns the left 540 px, so the band only starts past it.
            float bandLeft = cx - content + 440f * s, bandRight = cx + content + 40f * s;
            float textLeft = cx - content + 580f * s;
            float artLeft = cx + 90f * s;
            float artRight = cx + content - 10f * s;
            float endFade = 150f * s;

            BossBand(dl, bandLeft, bandRight, cy, half, endFade);
            BossEdges(dl, bandLeft, bandRight, cy, half, endFade, s, t, impact);
            DrawBossArt(dl, artLeft, artRight, cy, half, s, t, land, impact, boss);
            DrawBossText(dl, textLeft, artLeft + 70f * s, cy, half, s, t, open, boss);
        }

        // The slash itself: it crosses first, burns on impact, and is the last thing to leave.
        float head = cx - reach + 2f * reach * slash;
        float line = Math.Max(1f - open, impact * 0.8f) * tail;
        if (line > 0.01f)
        {
            float w = head - (cx - reach);
            var streakMin = new Vector2(cx - reach, cy - 26f * s);
            var streakMax = new Vector2(cx - reach + w, cy + 26f * s);
            if (_ui?.Image(dl, "tlp_bbtl_effect05", streakMin, streakMax, Fade(CrimsonBright, 0.9f * line)) != true)
                QuadGradient(dl, new(streakMin.X, cy - 3f * s), new(streakMax.X, cy - 3f * s), new(streakMax.X, cy + 3f * s), new(streakMin.X, cy + 3f * s),
                    Fade(CrimsonBright, 0f), Fade(CrimsonBright, line), Fade(CrimsonBright, line), Fade(CrimsonBright, 0f));
            dl.AddLine(new(streakMin.X, cy), new(streakMax.X, cy), Fade(White, 0.85f * line), 2f * s);
            if (slash < 0.999f) Glow(dl, new(head, cy), 70f * s, Fade(Rose87, 0.8f), 20);
        }

        TiltVertices(dl, firstVertex, pivot, angle);
    }

    /// <summary>Near-black crimson band that dissolves toward both ends of the screen.</summary>
    private static void BossBand(ImDrawListPtr dl, float x0, float x1, float cy, float half, float fade)
    {
        uint top = Tint(Navy12, 232), low = Tint(Rose24, 240);
        QuadGradient(dl, new(x0, cy - half), new(x0 + fade, cy - half), new(x0 + fade, cy + half), new(x0, cy + half), Fade(top, 0f), top, low, Fade(low, 0f));
        QuadGradient(dl, new(x0 + fade, cy - half), new(x1 - fade, cy - half), new(x1 - fade, cy + half), new(x0 + fade, cy + half), top, top, low, low);
        QuadGradient(dl, new(x1 - fade, cy - half), new(x1, cy - half), new(x1, cy + half), new(x1 - fade, cy + half), top, Fade(top, 0f), Fade(low, 0f), low);
    }

    private void DrawBossArt(ImDrawListPtr dl, float x0, float x1, float cy, float half, float s, float t, float land, float impact, BossCutInState boss)
    {
        float lean = 0.42f * half;                                   // slant of the torn left edge
        float slide = (1f - land) * 210f * s - t * 5f * s;           // lands, then keeps drifting
        var lead = _bossArt[0];
        var partner = _bossArt[1];
        bool any = false;

        if (lead is { Srv: not 0, Art.Portrait: false })
        {
            any = true;
            float w = x1 - x0;
            float span = lead.Art.Span * (1.10f - 0.10f * land);
            float vSpan = span * (2f * half / w) * (lead.Width / (float)lead.Height);
            float u0 = lead.Art.U - span * 0.5f - slide / w * span;
            float v0 = Math.Clamp(lead.Art.V - vSpan * 0.5f, 0f, Math.Max(0f, 1f - vSpan));
            u0 = Math.Clamp(u0, 0f, Math.Max(0f, 1f - span));
            float U(float x) => u0 + (x - x0) / w * span;
            float edge = 150f * s;
            uint on = Fade(White, Math.Min(1f, land * 1.4f)), off = Fade(White, 0f);
            Vector2 T(float x) => new(x + lean, cy - half);
            Vector2 B(float x) => new(x - lean, cy + half);
            void Strip(float a, float b, uint ca, uint cb) => ImageQuad(dl, lead.Srv, T(a), T(b), B(b), B(a),
                new(U(a + lean), v0), new(U(b + lean), v0), new(U(b - lean), v0 + vSpan), new(U(a - lean), v0 + vSpan), ca, cb, cb, ca);
            Strip(x0 + lean, x0 + lean + edge, off, on);
            Strip(x0 + lean + edge, x1 - edge * 1.6f, on, on);
            Strip(x1 - edge * 1.6f, x1 - lean, on, off);
        }
        else
        {
            // A character: a huge shadow of the portrait fills the band and the portrait itself breaks out of the top edge.
            float right = x1 - 300f * s;
            if (partner is { Srv: not 0 })
            {
                any = true;
                BossPortrait(dl, partner, right - 250f * s + slide * 1.5f, cy, half, 286f * s, land);
            }
            if (lead is { Srv: not 0 })
            {
                any = true;
                // The World turns a flat back to the viewer, which makes no readable shadow.
                if (partner is not { Srv: not 0 } && boss.Model != 0x8300) BossShadow(dl, lead, x0, x1, cy, half, s, t, land);
                BossPortrait(dl, lead, right + slide, cy, half, 316f * s, land);
            }
        }

        if (!any)
        {
            var c = new Vector2(x1 - 330f * s, cy);
            Glow(dl, c, 150f * s, Fade(Crimson, 0.5f * land), 28);
            DrawDiamond(dl, c, half * 0.72f, half * 0.72f, Tint(Rose29, 230), Crimson, 2.4f * s);
            DrawDiamond(dl, c, half * 0.46f, half * 0.46f, Fade(Crimson, 0.85f), CrimsonBright, 1.6f * s);
        }

        // Stock telop burst on impact and embers over the art.
        if (_ui is { } kit)
        {
            if (impact > 0.02f)
                kit.Center(dl, "tlp_bbtl_effect03_add", new((x0 + x1) * 0.5f + 90f * s, cy), (2.0f + 1.1f * (1f - impact)) * s, Fade(Rose87, 0.55f * impact));
            float drift = t * 46f * s;
            kit.Center(dl, "tlp_bbtl_effect01_add", new(x1 - 360f * s + drift, cy - 8f * s - drift * 0.2f), 1.25f * s, Fade(White, 0.85f * land * Math.Min(1f, half / (92f * s))));
            kit.Center(dl, "tlp_bbtl_effect04_add", new(x0 + 210f * s + drift * 1.6f, cy + 10f * s - drift * 0.35f), 1.1f * s, Fade(White, 0.75f * land * Math.Min(1f, half / (92f * s))));
        }
    }

    /// <summary>A cut-out portrait whose lower edge is the band's lower edge; the head may rise above the band.</summary>
    private static void BossPortrait(ImDrawListPtr dl, BossArtSlot slot, float cx, float cy, float half, float height, float land)
    {
        float full = height * (1.06f - 0.06f * land);
        float width = full * slot.Width / slot.Height;
        // The portrait is uncovered from the band's lower edge upwards while the band opens.
        float shown = Math.Min(1f, half / (height * 0.315f));
        float bottom = cy + half, top = bottom - full * shown;
        float x0 = cx - width * 0.5f, x1 = cx + width * 0.5f;
        // The source portraits are cut off at the shoulder on both sides: dissolve those edges.
        uint on = Fade(White, land), off = Fade(White, 0f);
        Span<float> cuts = [0f, 0.10f, 0.70f, 1f];
        for (int i = 0; i < 3; i++)
        {
            float a = float.Lerp(x0, x1, cuts[i]), b = float.Lerp(x0, x1, cuts[i + 1]);
            uint ca = i == 0 ? off : on, cb = i == 2 ? off : on;
            ImageQuad(dl, slot.Srv, new(a, top), new(b, top), new(b, bottom), new(a, bottom),
                new(cuts[i], 0f), new(cuts[i + 1], 0f), new(cuts[i + 1], shown), new(cuts[i], shown), ca, cb, cb, ca);
        }
    }

    private static void BossShadow(ImDrawListPtr dl, BossArtSlot slot, float x0, float x1, float cy, float half, float s, float t, float land)
    {
        float w = x1 - x0, span = 0.86f;
        float vSpan = span * (2f * half / w) * (slot.Width / (float)slot.Height);
        float v0 = 0.42f - vSpan * 0.5f, u0 = 0.08f + t * 0.012f;
        float mid = x0 + w * 0.45f;
        uint on = Fade(Crimson, 0.42f * land), off = Fade(Crimson, 0f);
        float U(float x) => u0 + (x - x0) / w * span;
        ImageQuad(dl, slot.Srv, new(x0, cy - half), new(mid, cy - half), new(mid, cy + half), new(x0, cy + half),
            new(U(x0), v0), new(U(mid), v0), new(U(mid), v0 + vSpan), new(U(x0), v0 + vSpan), off, on, on, off);
        ImageQuad(dl, slot.Srv, new(mid, cy - half), new(x1, cy - half), new(x1, cy + half), new(mid, cy + half),
            new(U(mid), v0), new(U(x1), v0), new(U(x1), v0 + vSpan), new(U(mid), v0 + vSpan), on, off, off, on);
        _ = s;
    }

    private void DrawBossText(ImDrawListPtr dl, float left, float right, float cy, float half, float s, float t, float open, BossCutInState boss)
    {
        float a = Math.Clamp((open - 0.55f) / 0.45f, 0f, 1f);
        if (a <= 0.01f) return;
        float tagIn = EaseOutCubic((t - 0.20f) / 0.26f), nameIn = EaseOutCubic((t - 0.24f) / 0.30f);

        float x = left - (1f - tagIn) * 120f * s;
        float tagY = cy - 66f * s;
        x += HexTag(dl, new(x, tagY), "BOSS APPROACHING", s, Fade(Crimson, a * tagIn), Fade(Rose34, a * tagIn), Fade(CrimsonBright, a * tagIn), Fade(HudText, a * tagIn)) + 10f * s;
        if (boss.Slot > 0 && boss.SlotCount > 0)
            HexTag(dl, new(x, tagY), $"{boss.Slot} / {boss.SlotCount}", s, Fade(Navy26, a * tagIn), Fade(Navy18, a * tagIn), Fade(Slate75, a * tagIn), Fade(HudText, a * tagIn));

        string name = boss.Name.ToUpperInvariant();
        bool duo = boss.PartnerModel != 0 && !string.IsNullOrWhiteSpace(boss.PartnerName);
        if (duo) name += " & " + boss.PartnerName!.ToUpperInvariant();
        float width = right - left;
        float size = Font.Screen48 * 1.32f * s;
        float natural = Measure(_title, size, name).X;
        if (natural > width) size = Math.Max(Font.Head28 * s, size * width / natural);
        var at = new Vector2(left - (1f - nameIn) * 260f * s, cy + 6f * s - size * 0.56f);
        // Two offset ghosts snap into the name as it lands.
        float split = (1f - nameIn) * 46f * s;
        if (split > 0.5f)
        {
            Text(dl, _title, size, at - new Vector2(split, 0f), Fade(Crimson, 0.55f * a * nameIn), name);
            Text(dl, _title, size, at + new Vector2(split, 0f), Fade(CrimsonBright, 0.35f * a * nameIn), name);
        }
        HudLabel(dl, _title, size, at, Fade(HudText, a * nameIn), name, s, bold: true);

        float ruleY = cy + 44f * s, ruleW = Math.Min(width, 420f * s) * EaseOutCubic((t - 0.34f) / 0.5f);
        QuadGradient(dl, new(left, ruleY), new(left + ruleW, ruleY), new(left + ruleW, ruleY + 2f * s), new(left, ruleY + 2f * s),
            Fade(CrimsonBright, a), Fade(CrimsonBright, 0f), Fade(CrimsonBright, 0f), Fade(CrimsonBright, a));
        if (boss.Level > 0)
            HudLabel(dl, _body, Font.Value * s, new(left, ruleY + 9f * s), Fade(CrimsonBright, a * tagIn), duo ? $"Lv. {boss.Level}  ·  Duo" : $"Lv. {boss.Level}", s, bold: true);
    }

    /// <summary>Bright torn edges with a strip of slowly running hazard slants outside each.</summary>
    private static void BossEdges(ImDrawListPtr dl, float x0, float x1, float cy, float half, float fade, float s, float t, float impact)
    {
        float open = Math.Min(1f, half / (92f * s));
        for (int side = -1; side <= 1; side += 2)
        {
            float y = cy + side * half;
            void Rule(float dy, float thick, uint col)
            {
                float a0 = y + dy - thick * 0.5f, a1 = a0 + thick;
                QuadGradient(dl, new(x0, a0), new(x0 + fade, a0), new(x0 + fade, a1), new(x0, a1), Fade(col, 0f), col, col, Fade(col, 0f));
                QuadGradient(dl, new(x0 + fade, a0), new(x1 - fade, a0), new(x1 - fade, a1), new(x0 + fade, a1), col, col, col, col);
                QuadGradient(dl, new(x1 - fade, a0), new(x1, a0), new(x1, a1), new(x1 - fade, a1), col, Fade(col, 0f), Fade(col, 0f), col);
            }
            Rule(0f, 3f * s, Lerp(Crimson, Rose87, impact));
            Rule(side * 17f * s, 1.4f * s, Fade(Crimson, 0.6f * open));

            float y0 = y + side * 4f * s, y1 = y + side * 14f * s;
            float step = 34f * s, run = t * 38f * s * -side % step;
            for (float x = x0 + run - step; x < x1; x += step)
            {
                float mid = x + step * 0.5f;
                float k = Math.Clamp(Math.Min(mid - x0, x1 - mid) / fade, 0f, 1f) * 0.62f * open;
                if (k <= 0.01f) continue;
                float lean = side * 5f * s;
                dl.AddQuadFilled(new(x - lean, y0), new(x + 16f * s - lean, y0), new(x + 16f * s + lean, y1), new(x + lean, y1), Fade(Crimson, k));
            }
        }
    }

    /// <summary>Textured quad with a colour per corner, so art can dissolve into the band.</summary>
    private static void ImageQuad(ImDrawListPtr dl, nint srv, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, uint ca, uint cb, uint cc, uint cd)
    {
        if (srv == 0 || ((ca | cb | cc | cd) & 0xFF000000u) == 0) return;
        dl.PushTextureID(srv);
        dl.PrimReserve(6, 4);
        var idx = (ushort)dl._VtxCurrentIdx;
        dl.PrimWriteIdx(idx); dl.PrimWriteIdx((ushort)(idx + 1)); dl.PrimWriteIdx((ushort)(idx + 2));
        dl.PrimWriteIdx(idx); dl.PrimWriteIdx((ushort)(idx + 2)); dl.PrimWriteIdx((ushort)(idx + 3));
        dl.PrimWriteVtx(a, ua, ca);
        dl.PrimWriteVtx(b, ub, cb);
        dl.PrimWriteVtx(c, uc, cc);
        dl.PrimWriteVtx(d, ud, cd);
        dl.PopTextureID();
    }

    private static void TiltVertices(ImDrawListPtr dl, int first, Vector2 pivot, float angle)
    {
        float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
        var vertices = (ImDrawVert*)dl.VtxBuffer.Data;
        for (int i = first; i < dl.VtxBuffer.Size; i++)
        {
            var p = vertices[i].pos - pivot;
            vertices[i].pos = pivot + new Vector2(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
        }
    }
}
