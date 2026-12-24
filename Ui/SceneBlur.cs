namespace ChaosSurvivors.Ui;

/// <summary>
/// The frosted-glass backdrop of Relink's own menus (the paused scene, heavily blurred, under a pale wash), ported from
/// Chaos++ Skyfarer Arena Round 39. While a menu is open, each Present copies the back buffer into a same-format texture
/// with an auto-generated mip chain (one CopySubresourceRegion + GenerateMips, before the overlay draws) and the menu
/// samples two low mips (1/8 and 1/32 size). Low mips smear the live HUD into soft colour so game HUD text never shows
/// through a menu. If the back-buffer format cannot auto-generate mips the effect turns itself off (logged once) and the
/// menus keep their opaque frosted wash. Render thread only.
/// </summary>
internal sealed unsafe class SceneBlur
{
    private const uint MipLevels = 7;
    private const uint FineMip = 3, CoarseMip = 5;
    private const uint SupportTexture2D = 0x20, SupportShaderSample = 0x100, SupportRenderTarget = 0x4000, SupportMipAutogen = 0x80000;

    private nint _tex, _srvAll, _srvFine, _srvCoarse;
    private uint _w, _h, _fmt;
    private bool _disabled;

    public nint Fine => _srvFine;
    public nint Coarse => _srvCoarse;

    /// <summary>Copies back buffer <paramref name="bufferIndex"/> of <paramref name="swapChain"/> and rebuilds the mips.</summary>
    public bool Capture(nint device, nint context, nint swapChain, uint bufferIndex)
    {
        if (_disabled || device == 0 || context == 0) return false;
        Dx11.DXGI_SWAP_CHAIN_DESC sd;
        if (Dx11.SwapChainGetDesc(swapChain, &sd) < 0) return false;
        uint w = sd.BufferDesc.Width, h = sd.BufferDesc.Height, fmt = sd.BufferDesc.Format;
        if (w < 64 || h < 64 || sd.SampleDesc.Count > 1) return false;
        if (_tex == 0 || w != _w || h != _h || fmt != _fmt)
        {
            Release();
            uint support = 0;
            var check = (delegate* unmanaged<nint, uint, uint*, int>)V(device, 29);   // ID3D11Device::CheckFormatSupport
            const uint need = SupportTexture2D | SupportShaderSample | SupportRenderTarget | SupportMipAutogen;
            if (check(device, fmt, &support) < 0 || (support & need) != need)
            {
                _disabled = true;
                Log.Info($"Survivor HUD: back-buffer format {fmt} cannot auto-generate mips; menus use the opaque frosted wash");
                return false;
            }
            var td = new Dx11.D3D11_TEXTURE2D_DESC
            {
                Width = w, Height = h, MipLevels = MipLevels, ArraySize = 1, Format = fmt,
                SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                Usage = Dx11.D3D11_USAGE_DEFAULT, BindFlags = Dx11.D3D11_BIND_SHADER_RESOURCE | Dx11.D3D11_BIND_RENDER_TARGET,
                CPUAccessFlags = 0, MiscFlags = 0x1,   // D3D11_RESOURCE_MISC_GENERATE_MIPS
            };
            nint tex = 0;
            if (Dx11.DeviceCreateTexture2D(device, &td, null, &tex) < 0 || tex == 0)
            {
                _disabled = true;
                Log.Info("Survivor HUD: scene-blur texture creation failed; menus use the opaque frosted wash");
                return false;
            }
            _tex = tex; _w = w; _h = h; _fmt = fmt;
            _srvAll = CreateSrv(device, tex, fmt, 0, MipLevels);
            _srvFine = CreateSrv(device, tex, fmt, FineMip, 1);
            _srvCoarse = CreateSrv(device, tex, fmt, CoarseMip, 1);
            if (_srvAll == 0 || _srvFine == 0 || _srvCoarse == 0)
            {
                Release();
                _disabled = true;
                Log.Info("Survivor HUD: scene-blur views failed; menus use the opaque frosted wash");
                return false;
            }
        }
        var back = Dx11.SwapChainGetBuffer(swapChain, bufferIndex);
        if (back == 0) return false;
        try
        {
            ((delegate* unmanaged<nint, nint, uint, uint, uint, uint, nint, uint, nint, void>)V(context, 46))(context, _tex, 0, 0, 0, 0, back, 0, 0);   // CopySubresourceRegion
            ((delegate* unmanaged<nint, nint, void>)V(context, 54))(context, _srvAll);                                                                   // GenerateMips
        }
        finally { Dx11.Release(back); }
        return true;
    }

    private static nint CreateSrv(nint device, nint tex, uint fmt, uint mostDetailed, uint levels)
    {
        var d = new Dx11.D3D11_SHADER_RESOURCE_VIEW_DESC { Format = fmt, ViewDimension = Dx11.D3D11_SRV_DIMENSION_TEXTURE2D, MostDetailedMip = mostDetailed, MipLevels = levels };
        nint srv = 0;
        return Dx11.DeviceCreateShaderResourceView(device, tex, &d, &srv) < 0 ? 0 : srv;
    }

    public void Release()
    {
        Dx11.Release(_srvCoarse); _srvCoarse = 0;
        Dx11.Release(_srvFine); _srvFine = 0;
        Dx11.Release(_srvAll); _srvAll = 0;
        Dx11.Release(_tex); _tex = 0;
        _w = _h = _fmt = 0;
    }

    private static nint V(nint obj, int slot) => (*(nint**)obj)[slot];
}
