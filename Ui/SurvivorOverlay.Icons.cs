using System.Numerics;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

internal sealed unsafe partial class SurvivorOverlay
{
    private const int SpellIconSize = SpellIconSheet.Size;
    private nint _nativeSpellIcons;
    private int _nativeIconCount;

    private void LoadNativeSpellIcons()
    {
        ReleaseNativeSpellIcons();
        try
        {
            byte[] data = SpellIconSheet.Build(_ui!);
            int iconCount = SpellIconSheet.Sprites.Length;
            int width = SpellIconSize * iconCount;
            const int height = SpellIconSize;
            fixed (byte* pixels = data)
            {
                var desc = new Dx11.D3D11_TEXTURE2D_DESC
                {
                    Width = (uint)width, Height = height, MipLevels = 1, ArraySize = 1,
                    Format = Dx11.DXGI_FORMAT_R8G8B8A8_UNORM,
                    SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                    Usage = Dx11.D3D11_USAGE_DEFAULT, BindFlags = Dx11.D3D11_BIND_SHADER_RESOURCE
                };
                var initial = new Dx11.D3D11_SUBRESOURCE_DATA { pSysMem = (nint)pixels, SysMemPitch = (uint)(width * 4) };
                nint texture = 0;
                try
                {
                    if (Dx11.DeviceCreateTexture2D(_device, &desc, &initial, &texture) < 0 || texture == 0)
                        throw new InvalidOperationException("Native sprite texture creation failed.");
                    var view = new Dx11.D3D11_SHADER_RESOURCE_VIEW_DESC
                    {
                        Format = Dx11.DXGI_FORMAT_R8G8B8A8_UNORM,
                        ViewDimension = Dx11.D3D11_SRV_DIMENSION_TEXTURE2D, MipLevels = 1
                    };
                    nint srv = 0;
                    if (Dx11.DeviceCreateShaderResourceView(_device, texture, &view, &srv) < 0 || srv == 0)
                    {
                        if (srv != 0) Dx11.Release(srv);
                        throw new InvalidOperationException("Native sprite view creation failed.");
                    }
                    _nativeSpellIcons = srv;
                    _nativeIconCount = iconCount;
                }
                finally { if (texture != 0) Dx11.Release(texture); }
            }
            Log.Info($"Survivor HUD: {iconCount} original Relink ability sprites loaded");
        }
        catch (Exception e)
        {
            Log.Warn($"Native ability icons unavailable; using fallback emblems: {e.Message}");
        }
    }

    private void ReleaseNativeSpellIcons()
    {
        if (_nativeSpellIcons == 0) return;
        Dx11.Release(_nativeSpellIcons);
        _nativeSpellIcons = 0;
        _nativeIconCount = 0;
    }

    private bool DrawNativeSpellIcon(ImDrawListPtr draw, string name, Vector2 pos, float size, float alpha = 1f)
    {
        int index = name switch
        {
            "Lapide" or "Tempest of Seven" => 0,
            "Frost Burst" or "Sword Barrage" or "Glacial Volley" => 1,
            "Whirlwind" or "Eye of the Storm" => 2,
            "Abyssal Chain" or "Eclipse Singularity" => 3,
            "Flame Pillar" or "Solar Cataclysm" => 4,
            "Earth Shatter" or "Tectonic Ruin" => 5,
            "Astral Might" or "Might" => 6,
            "Arcane Haste" or "Haste" => 7,
            "Tempest Reach" or "Area" => 8,
            "Duplicator" or "Duplication" => 9,
            "Magnetism" => 10,
            "Fortune" or "Skyfarer's Bounty" => 11,
            "Aegis Plate" or "Aegis" or "Armor" => 12,
            "Vitality" => 13,
            "Skyfall" or "Bahamut's Judgment" => 14,
            "Skybound Surge" or "Skybound" => 15,
            "Phantom Flurry" or "Aetherial Tempest" => 16,
            "Primal Call" or "Astral Sovereign" => 17,
            "Arcane Arts" or "Arts Mastery" => 18,
            "Primal Resonance" or "Primal Pact" => 19,
            "World Sphere" or "Arcarum Sphere" => 20,
            "Spell Echo" or "Echo Mastery" => 21,
            "Gatekeeper Spin" or "Storm-Mane Requiem" => 22,
            "Martial Force" => 23,
            "Event Horizon" or "Singularity Collapse" => 24,
            "Prism Fracture" or "Kaleidoscope Ruin" => 25,
            "Stormcaller" or "Tempest Judgment" => 26,
            "Resonance Ring" or "Overdrive Pulse" => 27,
            "Proto Bahamut" or "Transcendent Blue" => 28,
            _ => -1
        };
        if (_nativeSpellIcons == 0 || index < 0 || index >= _nativeIconCount || size <= 0) return false;
        // Half-texel inset prevents neighboring sprites from bleeding into the selected icon.
        float width = _nativeIconCount * SpellIconSize;
        var uv0 = new Vector2((index * SpellIconSize + 0.5f) / width, 0.5f / SpellIconSize);
        var uv1 = new Vector2(((index + 1) * SpellIconSize - 0.5f) / width, 1f - 0.5f / SpellIconSize);
        var tint = (uint)Math.Clamp((int)(alpha * 255f), 0, 255) << 24 | 0x00FFFFFFu;
        draw.AddImage(_nativeSpellIcons, pos, pos + new Vector2(size), uv0, uv1, tint);
        return true;
    }
}
