using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

// Native Relink sprites for the Survivors overlay. Each helper returns false while its sprite is loading or when the
// archive is unavailable, so the drawn Relink-style fallbacks in SurvivorOverlay.Style.cs still apply.
// Sprite choices (atlas → use):
//   pause_pause_common  ps_cmn_frame01 (ornate card frame), ps_cmn_line02 (rule), ps_cmn_select_list02(+_add) (cyan
//                       selection bar), ps_cmn_list01 (frosted row), ps_cmn_base_lv01 (slanted section tab)
//   common_window       cmn_win_assist_plate03..13 (hex tags and ribbon plates), cmn_win_cmnd_base01 (keycap),
//                       cmn_win_line01_01 (centre ornament)
//   common_button_system cmn_btn_* (gamepad glyphs)   common_icon_main cmn_main_coin01 (rupie)
//   hud_linklevel       hud_lnklv_num00..10 (chrome italic numerals)
internal sealed unsafe partial class SurvivorOverlay
{
    private static readonly string[] NativeSprites =
    [
        "ps_cmn_frame01", "ps_cmn_frame02", "ps_cmn_line02", "ps_cmn_select_list02", "ps_cmn_select_list02_add", "ps_cmn_list01",
        "ps_cmn_base_lv01", "cmn_win_line01_01", "cmn_win_cmnd_base01", "cmn_main_coin01", "cmn_win_assist_plate*",
        "cmn_win_category01", "cmn_win_category02", "cmn_win_category05", "ps_cmn_icon17_03", "ps_cmn_icon18_03", "ps_cmn_icon02_03", "ps_cmn_icon03_03", "ps_cmn_icon33_03", "ps_cmn_base53",
        "cmn_btn_00*", "cmn_btn_01*", "cmn_btn_02*", "cmn_btn_03*", "hud_lnklv_num*",
        "hud_plprm_hp_gauge01", "hud_plprm_hp_frame01_01", "hud_emprm_hp_gauge01", "hud_emprm_icon01",
        // Treasure ceremony: result-screen reward chests (closed, open lid, open body), their effects, sparkles.
        "rslt_cmn_icon_box0*", "rslt_cmn_icon_box_effect*",
        "cmn_win_effect01_add", "cmn_win_effect02_add", "cmn_win_effect04_add", "cmn_win_effect06_add",
        // Native Relink result rank emblems (S++ / S+ / S / A / B / C laurel diamonds, ribbons, letters, stars).
        "rslt_cmn_icon_sss01", "rslt_cmn_icon_sss01_bg01", "rslt_cmn_icon_sss01_bg02", "rslt_cmn_icon_sss01_star01",
        "rslt_cmn_icon_ss01", "rslt_cmn_icon_ss01_bg01", "rslt_cmn_icon_ss01_star01",
        "rslt_cmn_icon_s01", "rslt_cmn_icon_s01_bg01", "rslt_cmn_icon_s01_bg02", "rslt_cmn_icon_s01_star01",
        "rslt_cmn_icon_a01", "rslt_cmn_icon_a01_bg01", "rslt_cmn_icon_a01_bg02", "rslt_cmn_icon_a01_star01",
        "rslt_cmn_icon_b01", "rslt_cmn_icon_b01_bg01", "rslt_cmn_icon_b01_bg02", "rslt_cmn_icon_b01_star01",
        "rslt_cmn_icon_c01", "rslt_cmn_icon_c01_bg01",
        // Native Green Potion icon + Sigil equipment & skill emblems for Sierokarte's Rune Emporium + Cut-in & Fate Wheel effects.
        "cmn_icitm_icon01", "cmn_icitm_21_0001", "cmn_icitm_21_0001_glow", "cmn_win_lock01", "ps_cmn_icon35_03",
        // Buttons, state tags and the waiting-reward marker (SurvivorOverlay.Buttons.cs).
        "cmn_main_new", "cmn_main_new_eff01", "cmn_main_unlock04", "cmn_main_icon_check02",
        "cmn_icequ_01_*", "cmn_icequ_02_*", "cmn_icequ_03_*", "cmn_icequ_04_*", "cmn_icequ_05_*",
        "cmn_icskill_01_*", "cmn_icskill_02_*", "cmn_icskill_03_*", "cmn_icskill_04_*", "cmn_icskill_05_*",
        "shop_gene_flare01_add", "shop_gene_circle01_add", "shop_gene_circle02_add",
        "shop_gene_effect02_add", "shop_gene_effect03_add", "shop_gene_effect04_add",
        "tlp_bbtl_effect01_add", "tlp_bbtl_effect03_add", "tlp_bbtl_effect04_add", "tlp_bbtl_effect05", // boss arrival cut-in
        "shop_gene_effect05_add", "shop_gene_effect06_add", "shop_gene_particle01_add", "shop_gene_ribbon01",
    ];

    private nint _sieroPortraitSrv;
    private int _sieroPortraitW, _sieroPortraitH;
    private bool _sieroPortraitAttempted;
    private CachedPortrait _rolanPortrait;
    private nint _historiathPortraitSrv;
    private int _historiathPortraitW, _historiathPortraitH;
    private bool _historiathPortraitAttempted;

    private readonly record struct CachedPortrait(nint Srv, int Width, int Height);
    private readonly Dictionary<string, CachedPortrait> _heroPortraits = new(StringComparer.OrdinalIgnoreCase);

    private void PreloadNativeSprites()
    {
        // Upscaled icons (chests, green potion, sigil gems) use the 2x atlas even at 1080p for crisp edges.
        _ui?.PreferHiRes("rslt_cmn_icon_box0*", "cmn_icitm_icon01", "cmn_icitm_21_0001*", "cmn_icequ_0*", "cmn_icskill_0*");
        _ui?.Preload(NativeSprites);
        TryLoadSierokartePortrait();
        TryLoadHistoriathPortrait();
        if (_rolanPortrait.Srv == 0 && _device != 0 && _ui?.Archive is { } archive)
        {
            TryLoadNoAtlasPortrait(archive,
            [
                "ui/fhd/layouts/common/chara_voice/noatlastextures/cmn_chrvo_np0300_00.wtb",
                "ui/layouts/common/chara_voice/noatlastextures/cmn_chrvo_np0300_00.wtb",
                "ui/fhd/layouts/common/image_chara/noatlastextures/cmn_imgchr_np0300.wtb",
                "ui/layouts/common/image_chara/noatlastextures/cmn_imgchr_np0300.wtb",
            ], out var srv, out var width, out var height);
            _rolanPortrait = new(srv, width, height);
        }
    }

    private void TryLoadSierokartePortrait()
    {
        if (_sieroPortraitAttempted || _device == 0 || _ui?.Archive is not { } archive) return;
        _sieroPortraitAttempted = true;
        TryLoadNoAtlasPortrait(archive,
        [
            "ui/fhd/layouts/common/chara_voice/noatlastextures/cmn_chrvo_np0200_00.wtb",
            "ui/layouts/common/chara_voice/noatlastextures/cmn_chrvo_np0200_00.wtb",
            "ui/fhd/layouts/common/image_chara/noatlastextures/cmn_imgchr_np0200.wtb",
            "ui/layouts/common/image_chara/noatlastextures/cmn_imgchr_np0200.wtb",
        ], out _sieroPortraitSrv, out _sieroPortraitW, out _sieroPortraitH);
    }

    private void TryLoadHistoriathPortrait()
    {
        if (_historiathPortraitAttempted || _device == 0 || _ui?.Archive is not { } archive) return;
        _historiathPortraitAttempted = true;
        TryLoadNoAtlasPortrait(archive,
        [
            "ui/fhd/layouts/common/chara_voice/noatlastextures/cmn_chrvo_np0400_00.wtb",
            "ui/layouts/common/chara_voice/noatlastextures/cmn_chrvo_np0400_00.wtb",
            "ui/fhd/layouts/common/image_chara/noatlastextures/cmn_imgchr_np0400.wtb",
            "ui/layouts/common/image_chara/noatlastextures/cmn_imgchr_np0400.wtb",
        ], out _historiathPortraitSrv, out _historiathPortraitW, out _historiathPortraitH);
    }

    private void TryLoadNoAtlasPortrait(GameArchive archive, string[] candidates, out nint outSrv, out int outW, out int outH)
    {
        outSrv = 0;
        outW = outH = 0;
        foreach (var path in candidates)
        {
            if (!archive.TryFind(path, out var entry) || !archive.TryReadTexInfo(entry, out var info)) continue;
            var totalBytes = info.RowBytes * ((info.Height + info.BlockDim - 1) / info.BlockDim);
            if (totalBytes <= 0 || totalBytes > 32L * 1024 * 1024) continue;
            var data = new byte[totalBytes];
            if (!archive.ReadRange(entry, info.DataOffset, data)) continue;
            fixed (byte* ptr = data)
            {
                var desc = new Dx11.D3D11_TEXTURE2D_DESC
                {
                    Width = (uint)info.Width, Height = (uint)info.Height, MipLevels = 1, ArraySize = 1, Format = info.Format,
                    SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                    Usage = Dx11.D3D11_USAGE_DEFAULT, BindFlags = Dx11.D3D11_BIND_SHADER_RESOURCE,
                };
                var init = new Dx11.D3D11_SUBRESOURCE_DATA { pSysMem = (nint)ptr, SysMemPitch = (uint)info.RowBytes };
                nint tex = 0, srv = 0;
                if (Dx11.DeviceCreateTexture2D(_device, &desc, &init, &tex) < 0 || tex == 0) continue;
                var view = new Dx11.D3D11_SHADER_RESOURCE_VIEW_DESC { Format = info.Format, ViewDimension = Dx11.D3D11_SRV_DIMENSION_TEXTURE2D, MipLevels = 1 };
                var hr = Dx11.DeviceCreateShaderResourceView(_device, tex, &view, &srv);
                Dx11.Release(tex);
                if (hr < 0 || srv == 0) continue;
                outSrv = srv;
                outW = info.Width;
                outH = info.Height;
                return;
            }
        }
    }

    private void ReleaseSierokartePortrait()
    {
        if (_sieroPortraitSrv != 0)
        {
            Dx11.Release(_sieroPortraitSrv);
            _sieroPortraitSrv = 0;
        }
        _sieroPortraitW = _sieroPortraitH = 0;
        _sieroPortraitAttempted = false;
    }

    private void ReleaseHistoriathPortrait()
    {
        if (_historiathPortraitSrv != 0)
        {
            Dx11.Release(_historiathPortraitSrv);
            _historiathPortraitSrv = 0;
        }
        _historiathPortraitW = _historiathPortraitH = 0;
        _historiathPortraitAttempted = false;
    }

    private bool TryGetHeroPortrait(string? portraitKey, out nint srv, out int width, out int height)
    {
        srv = 0;
        width = height = 0;
        if (string.IsNullOrWhiteSpace(portraitKey))
            return false;
        if (_heroPortraits.TryGetValue(portraitKey, out var cached))
        {
            srv = cached.Srv;
            width = cached.Width;
            height = cached.Height;
            return srv != 0 && width > 0 && height > 0;
        }
        if (_device == 0 || _ui?.Archive is not { } archive)
            return false;

        TryLoadNoAtlasPortrait(archive,
        [
            $"ui/fhd/layouts/hud/linklevel/noatlastextures/hud_lnklv_{portraitKey}.wtb",
            $"ui/layouts/hud/linklevel/noatlastextures/hud_lnklv_{portraitKey}.wtb",
        ], out srv, out width, out height);
        _heroPortraits[portraitKey] = new CachedPortrait(srv, width, height);
        return srv != 0 && width > 0 && height > 0;
    }

    private void ReleaseHeroPortraits()
    {
        foreach (var entry in _heroPortraits.Values)
        {
            if (entry.Srv != 0)
                Dx11.Release(entry.Srv);
        }
        _heroPortraits.Clear();
    }

    private void DrawHeroPortrait(ImDrawListPtr dl, Vector2 center, float size, string? portraitKey, string? element, float s, float alpha = 1f, float aspectRatio = 1f)
    {
        var half = new Vector2(size * aspectRatio * 0.5f, size * 0.5f);
        var min = center - half;
        var max = center + half;
        var elCol = ElementColor(element);

        dl.AddRectFilledMultiColor(min, max,
            Fade(Tint(Navy26, 232), alpha), Fade(Tint(Blue27, 232), alpha),
            Fade(Tint(Navy18, 240), alpha), Fade(Tint(Navy18, 240), alpha));

        if (TryGetHeroPortrait(portraitKey, out var srv, out var pw, out var ph))
        {
            float inner = Math.Max(4f, size - 4f * s);
            float aspect = pw / (float)Math.Max(1, ph);
            float drawH = inner;
            float drawW = drawH * aspect;
            float innerWidth = size * aspectRatio - 4f * s;
            if (drawW > innerWidth)
            {
                drawW = innerWidth;
                drawH = drawW / Math.Max(0.1f, aspect);
            }
            var imMin = new Vector2(center.X - drawW * 0.5f, center.Y - drawH * 0.5f);
            var imMax = new Vector2(center.X + drawW * 0.5f, center.Y + drawH * 0.5f);
            dl.PushClipRect(min + new Vector2(1.5f * s), max - new Vector2(1.5f * s), true);
            dl.AddImage(srv, imMin, imMax, Vector2.Zero, Vector2.One, Fade(White, alpha));
            dl.PopClipRect();
        }
        else
        {
            var r = size * 0.34f;
            Glow(dl, center, size * 0.48f, Fade(elCol, 0.42f * alpha), 16);
            DrawDiamond(dl, center, r, r, Fade(Lerp(elCol, Navy18, 0.35f), alpha), Fade(elCol, 0.92f * alpha), 1.4f * s);
            DrawSparkle(dl, center, r * 0.56f, Fade(GoldBright, 0.92f * alpha), 0.5f);
        }

        dl.AddRect(min, max, Fade(elCol, 0.85f * alpha), 4f * s, ImDrawFlags.None, 1.4f * s);
    }

    private static uint ElementColor(string? element) => element switch
    {
        "Fire" => Red69,
        "Water" => Sky68,
        "Earth" => Amber68,
        "Wind" => Green73,
        "Light" => Amber81,
        "Dark" => Violet63,
        _ => Indigo70,
    };

    private static void DrawMspGem(ImDrawListPtr dl, Vector2 center, float r, float s, float alpha = 1f)
    {
        var violet = Violet70;
        Glow(dl, center, r * 1.65f, Fade(violet, 0.45f * alpha), 12);
        DrawDiamond(dl, center, r * 0.85f, r * 1.05f, Fade(Violet54, alpha), Fade(GoldBright, 0.95f * alpha), 1.2f * s);
        DrawDiamond(dl, center, r * 0.45f, r * 0.60f, Fade(Violet89, alpha));
    }

    private static bool DrawNativeGreenPotion(ImDrawListPtr dl, Vector2 pos, float size, float alpha)
    {
        var kit = s_ui;
        if (kit is null || !kit.TryGet("cmn_icitm_icon01", out var sp)) return false;
        var img = sp.Image;
        float aspect = img.X / Math.Max(1f, img.Y);
        float drawH = size * 0.96f;
        float drawW = drawH * aspect;
        if (drawW > size * 0.96f)
        {
            drawW = size * 0.96f;
            drawH = drawW / Math.Max(0.1f, aspect);
        }
        var c = pos + new Vector2(size * 0.5f);
        var a = new Vector2(c.X - drawW * 0.5f, c.Y - drawH * 0.5f);
        var b = new Vector2(c.X + drawW * 0.5f, c.Y + drawH * 0.5f);
        ImageRect(kit, dl, "cmn_icitm_icon01", sp, a, b, Fade(White, alpha));
        return true;
    }

    private static bool DrawNativeRuneSigil(ImDrawListPtr dl, Vector2 center, float size, string sigilSprite, string skillSprite, float alpha)
    {
        var kit = s_ui;
        if (kit is null || string.IsNullOrEmpty(sigilSprite) || !kit.TryGet(sigilSprite, out var sp))
            return false;
        var img = sp.Image;
        float aspect = img.X / Math.Max(1f, img.Y);
        float drawH = size;
        float drawW = drawH * aspect;
        if (drawW > size)
        {
            drawW = size;
            drawH = drawW / Math.Max(0.1f, aspect);
        }
        var a = new Vector2(center.X - drawW * 0.5f, center.Y - drawH * 0.5f);
        var b = new Vector2(center.X + drawW * 0.5f, center.Y + drawH * 0.5f);
        ImageRect(kit, dl, sigilSprite, sp, a, b, Fade(White, alpha));

        if (!string.IsNullOrEmpty(skillSprite) && size >= 46f && kit.TryGet(skillSprite, out var sk))
        {
            float badge = size * 0.36f;
            var bc = center + new Vector2(size * 0.28f, size * 0.28f);
            dl.AddCircleFilled(bc, badge * 0.58f, Fade(Tint(Navy18, 225), alpha), 18);
            dl.AddCircle(bc, badge * 0.58f, Fade(Tint(Slate94, 200), alpha), 18, 1.1f);
            ImageRect(kit, dl, skillSprite, sk, bc - new Vector2(badge * 0.48f), bc + new Vector2(badge * 0.48f), Fade(White, alpha));
        }
        return true;
    }

    // ------------------------------------------------------------ treasure chest

    /// <summary>Result-screen chest per ceremony tier: silver (x1), gold (x3), sapphire and gold (x5).</summary>
    private static string ChestSprite(int tier) =>
        tier >= 5 ? "rslt_cmn_icon_box05" : tier >= 3 ? "rslt_cmn_icon_box03" : "rslt_cmn_icon_box02";

    /// <summary>Draws a sprite so its trimmed image fills <paramref name="a"/>..<paramref name="b"/> (frame derived from the trim).</summary>
    private static void ImageRect(NativeUiKit kit, ImDrawListPtr dl, string name, in NativeUiKit.Sprite sp, Vector2 a, Vector2 b, uint tint)
    {
        var img = sp.Image;
        var kx = (b.X - a.X) / Math.Max(1e-3f, img.X);
        var ky = (b.Y - a.Y) / Math.Max(1e-3f, img.Y);
        kit.Image(dl, name, new Vector2(a.X - sp.Pad.X * kx, a.Y - sp.Pad.Y * ky), new Vector2(b.X + sp.Pad.Z * kx, b.Y + sp.Pad.W * ky), tint);
    }

    /// <summary>
    /// The game's reward chest: the closed chest while it drops and trembles, then the open chest assembled exactly as the
    /// result screen does (lid behind, body in front), with light pouring out between them. Returns false until all three
    /// pieces are loaded so the drawn chest stays as the fallback.
    /// </summary>
    /// <remarks>
    /// Layout from the game's reward prefab (<c>ui/layouts/result/reward/prefabs/reward01.prfb</c>, node <c>box_Image02</c>),
    /// in 1080p units from the centre of the closed chest's 64×64 box, y up:
    /// lid <c>box_Image02_01</c> frame x −57..17, y 1..51, pivot (0.5, 0.64); body <c>box_Image02_02</c> frame x −32..32,
    /// y −32..12 (its 64×40 frame stretched to 64×44). The open animation (<c>reward_box01_out01</c>) pops the lid to
    /// 1.15× about its pivot; nothing is squashed.
    /// </remarks>
    private bool DrawNativeChest(ImDrawListPtr dl, Vector2 c, float floorY, float elapsed, float lidOpen, int tier, float s)
    {
        var kit = _ui;
        var id = ChestSprite(tier);
        if (kit is null || !kit.Ready(id) || !kit.Ready(id + "_01") || !kit.Ready(id + "_02"))
            return false;

        const float SpriteScale = 2.7f;          // 1080p sprite units → ceremony size (≈170 px wide at 1080p)
        var k = SpriteScale * s;
        var white = White;
        var open = Math.Clamp(lidOpen / 0.35f, 0f, 1f);
        open = open * open * (3f - 2f * open);   // smoothstep

        // Box centre, with the box's bottom edge on the floor line. At() maps layout units (y up) to screen pixels.
        var box = new Vector2(c.X, floorY - 32f * k);
        Vector2 At(float x, float y) => new(box.X + x * k, box.Y - y * k);

        if (open < 1f)
            kit.Image(dl, id, At(-32f, 32f), At(32f, -32f), Fade(white, 1f - open));
        if (open > 0f)
        {
            var bodyMin = At(-32f, 12f);
            var bodyMax = At(32f, -32f);
            var bodyW = bodyMax.X - bodyMin.X;
            var mouth = new Vector2(c.X, bodyMin.Y + (bodyMax.Y - bodyMin.Y) * 0.2f);

            // Light pouring out of the mouth, behind the lid so the lid keeps its metal and interior.
            var (light, bright) = TierLight(tier);
            var mw = bodyW * 0.38f;
            QuadGradient(dl, new Vector2(c.X - mw, mouth.Y), new Vector2(c.X + mw, mouth.Y),
                new Vector2(c.X + mw * 2.4f, mouth.Y - 250f * s * open), new Vector2(c.X - mw * 2.4f, mouth.Y - 250f * s * open),
                Fade(Cream99, 0.8f * open), Fade(Cream99, 0.8f * open), Fade(bright, 0f), Fade(bright, 0f));
            Glow(dl, mouth - new Vector2(0, 30f * s), 110f * s, Fade(Cream99, 0.55f * open), 24);

            // Lid: the game's frame rectangle, popping 1 → 1.15 → 1 about its pivot as it appears.
            var pop = 1f + 0.15f * MathF.Sin(MathF.PI * open);
            var pivot = At(-20f, 33f);
            kit.Image(dl, id + "_01", pivot + (At(-57f, 51f) - pivot) * pop, pivot + (At(17f, 1f) - pivot) * pop, Fade(white, open));

            // A softer glow at the mouth itself, in front of the lid's lower edge.
            Glow(dl, mouth, 48f * s, Fade(Cream99, 0.35f * open), 20);
            if (kit.Ready("rslt_cmn_icon_box_effect03"))
            {
                var pulse = 0.75f + 0.25f * MathF.Sin(elapsed * 3.1f);
                kit.Center(dl, "rslt_cmn_icon_box_effect03", mouth - new Vector2(0, 30f * s), 1.05f * s, Fade(tier >= 5 ? Lerp(light, white, 0.5f) : white, open * pulse));
            }

            kit.Image(dl, id + "_02", bodyMin, bodyMax, Fade(white, open));
        }
        return true;
    }

    /// <summary>The game's chest-open burst: a white ring that expands and fades, with gold motes. False if not loaded.</summary>
    private bool NativeChestBurst(ImDrawListPtr dl, Vector2 centre, float postBurst, int tier, float s)
    {
        var kit = _ui;
        if (kit is null || !kit.Ready("rslt_cmn_icon_box_effect01")) return false;
        var t = Math.Clamp(postBurst / 0.7f, 0f, 1f);
        var inv = 1f - t;
        var reach = tier >= 5 ? 3.4f : tier >= 3 ? 2.9f : 2.4f;
        kit.Center(dl, "rslt_cmn_icon_box_effect01", centre, (0.6f + reach * EaseOutCubic(t)) * s, Fade(White, inv));
        kit.Center(dl, "rslt_cmn_icon_box_effect02", centre, (1.2f + 1.2f * t) * s, Fade(White, inv * inv));
        Glow(dl, centre, (60f + 260f * t) * s, Fade(Cream99, inv * inv * 0.45f), 32);
        return true;
    }

    /// <summary>Ornate pause-card frame (four scroll corners joined by hairlines).</summary>
    private static bool NativeFrame(ImDrawListPtr dl, Vector2 min, Vector2 max, uint tint, float cornerScale) =>
        s_ui?.NineSlice(dl, "ps_cmn_frame01", min, max, cornerScale, tint, center: false) == true;

    /// <summary>Secondary inset bevel frame for Union / Transcendent Showcase cards.</summary>
    private static bool NativeFrame2(ImDrawListPtr dl, Vector2 min, Vector2 max, uint tint, float cornerScale) =>
        s_ui?.NineSlice(dl, "ps_cmn_frame02", min, max, cornerScale, tint, center: false) == true;

    /// <summary>Rule with diamond-tipped ends, optional centre ornament.</summary>
    private static bool NativeRule(ImDrawListPtr dl, Vector2 a, Vector2 b, uint col, float s, bool centre)
    {
        var kit = s_ui;
        if (kit is null || !kit.Ready("ps_cmn_line02")) return false;
        var h = 8f * s;
        kit.ThreeH(dl, "ps_cmn_line02", new Vector2(a.X, a.Y - h * 0.5f), new Vector2(b.X, b.Y + h * 0.5f), col);
        if (centre && kit.Ready("cmn_win_line01_01"))
        {
            var mid = (a + b) * 0.5f;
            var half = new Vector2(62f, 10f) * s * 0.7f;
            kit.Image(dl, "cmn_win_line01_01", mid - half, mid + half, col);
        }
        return true;
    }

    /// <summary>Hex plate matching a tag's colour family.</summary>
    private static string PlateFor(uint c)
    {
        int r = (int)(c & 0xFF), g = (int)((c >> 8) & 0xFF), b = (int)((c >> 16) & 0xFF);
        if (r > 170 && g > 120 && b < 120) return "cmn_win_assist_plate05";   // gold
        if (r > 120 && b > 110 && g < 100) return "cmn_win_assist_plate07";   // magenta / purple
        if (r > 140 && g < 110) return "cmn_win_assist_plate06";              // red
        if (b > 150 && g > 130 && r < 150) return "cmn_win_assist_plate08";   // cyan
        if (g > r + 30 && g >= b - 20) return "cmn_win_assist_plate12";       // green / teal
        if (b > r + 30) return "cmn_win_assist_plate13";                       // blue
        return "cmn_win_assist_plate03";                                       // navy
    }

    private static bool NativeHexPlate(ImDrawListPtr dl, Vector2 min, Vector2 max, uint left, uint right, float alpha = 1f)
    {
        var kit = s_ui;
        var plate = PlateFor(Lerp(left, right, 0.5f));
        if (kit is null || !kit.Ready(plate)) return false;
        return kit.ThreeH(dl, plate, min, max, Fade(White, alpha * (((left >> 24) & 0xFF) / 255f)));
    }

    private static string RibbonFor(int lit) => lit switch
    {
        1 => "cmn_win_assist_plate08",
        2 => "cmn_win_assist_plate09",
        3 => "cmn_win_assist_plate07",
        4 => "cmn_win_assist_plate13",
        _ => "cmn_win_assist_plate10",
    };

    private static bool NativeRibbon(ImDrawListPtr dl, Vector2 centre, float w, float h, int lit, float alpha, float animTime = 0f, bool hovered = false)
    {
        var kit = s_ui;
        var plate = RibbonFor(lit);
        if (kit is null || !kit.Ready(plate)) return false;
        var hh = h * 0.5f * (lit is 1 or 3 or 4 ? 1.18f : 1.35f);
        var min = new Vector2(centre.X - w * 0.5f, centre.Y - hh);
        var max = new Vector2(centre.X + w * 0.5f, centre.Y + hh);
        var drawn = kit.ThreeH(dl, plate, min, max, Fade(White, alpha));
        if (drawn && lit == 4 && kit.Ready("cmn_win_assist_plate08"))
        {
            float shimmerA = hovered
                ? 0.60f + 0.25f * MathF.Sin(animTime * 4.2f)
                : 0.34f + 0.14f * MathF.Sin(animTime * 2.4f);
            kit.ThreeH(dl, "cmn_win_assist_plate08", min, max, Fade(White, alpha * shimmerA));
        }
        return drawn;
    }

    private bool NativeSelectionBar(ImDrawListPtr dl, Vector2 min, Vector2 max, float s)
    {
        var kit = _ui;
        if (kit is null || !kit.Ready("ps_cmn_select_list02")) return false;
        var grow = new Vector2(3f * s, (max.Y - min.Y) * 0.10f);
        kit.Image(dl, "ps_cmn_select_list02", min - grow, max + grow, Tint(White, 250));
        var tw = Breath;
        kit.Image(dl, "ps_cmn_select_list02_add", min - grow, max + grow, Tint(White, (byte)(120 + 90 * tw)));
        dl.AddRect(min - grow, max + grow, Tint(White, 215), 2f * s, ImDrawFlags.None, 1.3f * s);
        DrawSparkle(dl, new Vector2(min.X - grow.X + 3f * s, min.Y - grow.Y + 4f * s), (6f + 3f * tw) * s, Tint(White, 235));
        DrawSparkle(dl, new Vector2(max.X + grow.X - 5f * s, max.Y + grow.Y - 5f * s), (5f + 3f * (1f - tw)) * s, Tint(White, 220));
        return true;
    }

    private static bool NativeFrostRow(ImDrawListPtr dl, Vector2 min, Vector2 max, float alpha) =>
        s_ui?.Image(dl, "ps_cmn_list01", min, max, Fade(Tint(White, 235), alpha)) == true;

    private static bool NativeSectionTab(ImDrawListPtr dl, Vector2 min, Vector2 max, uint tint) =>
        s_ui?.ThreeH(dl, "ps_cmn_base_lv01", min, max, tint) == true;

    private static bool NativeKeycap(ImDrawListPtr dl, Vector2 min, Vector2 max, float s, float alpha)
    {
        var kit = s_ui;
        if (kit is null || !kit.Ready("cmn_win_cmnd_base01")) return false;
        kit.ThreeH(dl, "cmn_win_cmnd_base01", min + new Vector2(0, 1.6f * s), max + new Vector2(0, 1.6f * s), Fade(Tint(Navy26, 150), alpha));
        kit.ThreeH(dl, "cmn_win_cmnd_base01", min, max, Fade(White, alpha));
        return true;
    }

    /// <summary>Real gamepad glyph for a button token (A, B, X, Y, LB, RB, LT, RT, LS, RS, Menu, View, D-pad).</summary>
    private static string? PadSprite(string btn) => btn.ToUpperInvariant() switch
    {
        "A" => "cmn_btn_002", "B" => "cmn_btn_001", "Y" => "cmn_btn_003", "X" => "cmn_btn_004",
        "LB" => "cmn_btn_005", "RB" => "cmn_btn_006", "LT" => "cmn_btn_007", "RT" => "cmn_btn_008",
        "MENU" or "START" or "≡" => "cmn_btn_009", "VIEW" or "BACK" or "SELECT" => "cmn_btn_000",
        "LS" => "cmn_btn_010", "L3" => "cmn_btn_019", "RS" => "cmn_btn_020", "R3" => "cmn_btn_029",
        "DPAD" or "D-PAD" or "✚" => "cmn_btn_030", "RIGHT" => "cmn_btn_031", "DOWN" => "cmn_btn_032",
        "UP" => "cmn_btn_033", "LEFT" => "cmn_btn_034", "UPDOWN" or "UP/DOWN" => "cmn_btn_035", "LEFTRIGHT" or "LEFT/RIGHT" => "cmn_btn_036",
        _ => null,
    };

    /// <summary>Draws a native pad glyph whose visible height is <paramref name="h"/>; returns its width or -1.</summary>
    private static float NativePadGlyph(ImDrawListPtr dl, Vector2 centreLeft, string btn, float h, float alpha)
    {
        var kit = s_ui;
        if (kit is null || PadSprite(btn) is not { } name || !kit.TryGet(name, out var sp)) return -1f;
        var img = sp.Image;
        var k = h / Math.Max(1f, img.Y);
        var frame = sp.Frame * k;
        var left = centreLeft.X - sp.Pad.X * k;
        var top = centreLeft.Y - h * 0.5f - sp.Pad.Y * k;
        kit.Image(dl, name, new Vector2(left, top), new Vector2(left, top) + frame, Fade(White, alpha));
        return img.X * k;
    }

    private static float MeasureNativePadGlyph(string btn, float h) =>
        s_ui is { } kit && PadSprite(btn) is { } name && kit.TryGet(name, out var sp) ? sp.Image.X * h / Math.Max(1f, sp.Image.Y) : -1f;

    private static bool NativeCoin(ImDrawListPtr dl, Vector2 c, float r, float alpha)
    {
        var kit = s_ui;
        if (kit is null || !kit.TryGet("cmn_main_coin01", out var sp)) return false;
        var k = r * 2.3f / Math.Max(1f, sp.Image.Y);
        return kit.Center(dl, "cmn_main_coin01", c, k, Fade(White, alpha));
    }

    /// <summary>Chrome italic numerals (the game's LINK % digits). Returns the drawn width or -1.</summary>
    private float ChromeNumber(ImDrawListPtr dl, string text, Vector2 topLeft, float height, float alpha = 1f) =>
        _ui is { } kit ? kit.Number(dl, text, topLeft, height, Fade(White, alpha)) : -1f;

    private float ChromeNumberWidth(string text, float height) =>
        _ui is { } kit && kit.CanDrawNumber(text) ? kit.NumberWidth(text, height) : -1f;
}
