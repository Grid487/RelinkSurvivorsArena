using System.Runtime.InteropServices;

namespace ChaosSurvivors.Ui;

/// <summary>Raw DX11/DXGI COM interop matching sibling GBFR mods (D3D11_USAGE_DYNAMIC = 2).</summary>
internal static unsafe class Dx11
{
    public static readonly Guid IID_ID3D11Device = new("db6f6ddb-ac77-4e88-8253-819df9bbf140");
    public static readonly Guid IID_ID3D11Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    public static readonly Guid IID_IDXGISwapChain1 = new("790a45f7-0d42-4876-983a-0a55cfe6f4aa");
    public static readonly Guid IID_IDXGISwapChain3 = new("94d99bdb-f1f8-4ab0-b236-7da0170edab1");

    public const uint DXGI_FORMAT_R8G8B8A8_UNORM = 28;
    public const uint DXGI_FORMAT_R32G32_FLOAT = 16;
    public const uint DXGI_FORMAT_R16_UINT = 57;
    public const uint DXGI_USAGE_RENDER_TARGET_OUTPUT = 0x20;
    public const uint DXGI_SWAP_EFFECT_DISCARD = 0;
    public const uint DXGI_SWAP_EFFECT_FLIP_DISCARD = 4;
    public const uint D3D_DRIVER_TYPE_HARDWARE = 1, D3D_DRIVER_TYPE_WARP = 2;
    public const uint D3D11_SDK_VERSION = 7;
    public const uint D3D11_USAGE_DEFAULT = 0, D3D11_USAGE_DYNAMIC = 2;
    public const uint D3D11_BIND_VERTEX_BUFFER = 0x1, D3D11_BIND_INDEX_BUFFER = 0x2, D3D11_BIND_CONSTANT_BUFFER = 0x4, D3D11_BIND_SHADER_RESOURCE = 0x8, D3D11_BIND_RENDER_TARGET = 0x20;
    public const uint D3D11_CPU_ACCESS_WRITE = 0x10000;
    public const uint D3D11_MAP_WRITE_DISCARD = 4;
    public const uint D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST = 4;
    public const uint D3D11_SRV_DIMENSION_TEXTURE2D = 4;
    public const uint D3D11_FILTER_MIN_MAG_MIP_LINEAR = 0x15;
    public const uint D3D11_TEXTURE_ADDRESS_CLAMP = 3;
    public const uint D3D11_COMPARISON_ALWAYS = 8;
    public const uint D3D11_FILL_SOLID = 3, D3D11_CULL_NONE = 1;
    public const uint D3D11_BLEND_SRC_ALPHA = 5, D3D11_BLEND_INV_SRC_ALPHA = 6, D3D11_BLEND_ONE = 2, D3D11_BLEND_OP_ADD = 1;
    public const uint D3D11_COLOR_WRITE_ENABLE_ALL = 0xf;
    public const uint D3D11_DEPTH_WRITE_MASK_ALL = 1;
    public const uint D3D11_INPUT_PER_VERTEX_DATA = 0;
    public const uint WS_POPUP = 0x80000000;

    [StructLayout(LayoutKind.Sequential)] public struct DXGI_RATIONAL { public uint Numerator, Denominator; }
    [StructLayout(LayoutKind.Sequential)] public struct DXGI_MODE_DESC { public uint Width, Height; public DXGI_RATIONAL RefreshRate; public uint Format, ScanlineOrdering, Scaling; }
    [StructLayout(LayoutKind.Sequential)] public struct DXGI_SAMPLE_DESC { public uint Count, Quality; }
    [StructLayout(LayoutKind.Sequential)]
    public struct DXGI_SWAP_CHAIN_DESC
    {
        public DXGI_MODE_DESC BufferDesc;
        public DXGI_SAMPLE_DESC SampleDesc;
        public uint BufferUsage, BufferCount;
        public nint OutputWindow;
        public int Windowed;
        public uint SwapEffect, Flags;
    }
    [StructLayout(LayoutKind.Sequential)] public struct D3D11_BUFFER_DESC { public uint ByteWidth, Usage, BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }
    [StructLayout(LayoutKind.Sequential)] public struct D3D11_SUBRESOURCE_DATA { public nint pSysMem; public uint SysMemPitch, SysMemSlicePitch; }
    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_TEXTURE2D_DESC
    {
        public uint Width, Height, MipLevels, ArraySize, Format;
        public DXGI_SAMPLE_DESC SampleDesc;
        public uint Usage, BindFlags, CPUAccessFlags, MiscFlags;
    }
    [StructLayout(LayoutKind.Sequential, Size = 24)] public struct D3D11_SHADER_RESOURCE_VIEW_DESC { public uint Format, ViewDimension, MostDetailedMip, MipLevels, Pad0, Pad1; }
    [StructLayout(LayoutKind.Sequential, Size = 20)] public struct D3D11_RENDER_TARGET_VIEW_DESC { public uint Format, ViewDimension, MipSlice, Pad0, Pad1; }
    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_INPUT_ELEMENT_DESC
    {
        public nint SemanticName;
        public uint SemanticIndex, Format, InputSlot, AlignedByteOffset, InputSlotClass, InstanceDataStepRate;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_RENDER_TARGET_BLEND_DESC
    {
        public int BlendEnable;
        public uint SrcBlend, DestBlend, BlendOp, SrcBlendAlpha, DestBlendAlpha, BlendOpAlpha;
        public byte RenderTargetWriteMask;
    }
    [StructLayout(LayoutKind.Sequential, Size = 264)]
    public struct D3D11_BLEND_DESC { public int AlphaToCoverageEnable, IndependentBlendEnable; public D3D11_RENDER_TARGET_BLEND_DESC RenderTarget0; }
    [StructLayout(LayoutKind.Sequential)] public struct D3D11_DEPTH_STENCILOP_DESC { public uint StencilFailOp, StencilDepthFailOp, StencilPassOp, StencilFunc; }
    [StructLayout(LayoutKind.Sequential, Size = 52)]
    public struct D3D11_DEPTH_STENCIL_DESC
    {
        public int DepthEnable;
        public uint DepthWriteMask, DepthFunc;
        public int StencilEnable;
        public byte StencilReadMask, StencilWriteMask;
        public D3D11_DEPTH_STENCILOP_DESC FrontFace, BackFace;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_RASTERIZER_DESC
    {
        public uint FillMode, CullMode;
        public int FrontCounterClockwise;
        public int DepthBias;
        public float DepthBiasClamp, SlopeScaledDepthBias;
        public int DepthClipEnable, ScissorEnable, MultisampleEnable, AntialiasedLineEnable;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_SAMPLER_DESC
    {
        public uint Filter, AddressU, AddressV, AddressW;
        public float MipLODBias;
        public uint MaxAnisotropy, ComparisonFunc;
        public float BorderColor0, BorderColor1, BorderColor2, BorderColor3;
        public float MinLOD, MaxLOD;
    }
    [StructLayout(LayoutKind.Sequential)] public struct D3D11_VIEWPORT { public float TopLeftX, TopLeftY, Width, Height, MinDepth, MaxDepth; }
    [StructLayout(LayoutKind.Sequential)] public struct D3D11_RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct D3D11_MAPPED_SUBRESOURCE { public nint pData; public uint RowPitch, DepthPitch; }
    [StructLayout(LayoutKind.Sequential)] public struct D3D11_BOX { public uint Left, Top, Front, Right, Bottom, Back; }

    private static nint V(nint obj, int slot) => (*(nint**)obj)[slot];

    public static nint QueryInterface(nint obj, Guid iid)
    {
        if (obj == 0) return 0;
        nint res = 0;
        var hr = ((delegate* unmanaged<nint, Guid*, nint*, int>)V(obj, 0))(obj, &iid, &res);
        return hr >= 0 ? res : 0;
    }

    public static uint Release(nint obj) => obj == 0 ? 0 : ((delegate* unmanaged<nint, uint>)V(obj, 2))(obj);

    [StructLayout(LayoutKind.Sequential)]
    private struct VideoMemoryInfo
    {
        public ulong Budget, CurrentUsage, AvailableForReservation, CurrentReservation;
    }

    public static long ReadLocalMemoryMiB(nint device)
    {
        var dxgi = QueryInterface(device, new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"));
        if (dxgi == 0) return 0;
        nint adapter = 0;
        nint adapter3 = 0;
        try
        {
            if (((delegate* unmanaged<nint, nint*, int>)V(dxgi, 7))(dxgi, &adapter) < 0 || adapter == 0) return 0;
            adapter3 = QueryInterface(adapter, new Guid("645967a4-1392-4310-a798-8053ce3e93fd"));
            if (adapter3 == 0) return 0;
            VideoMemoryInfo info;
            return ((delegate* unmanaged<nint, uint, uint, VideoMemoryInfo*, int>)V(adapter3, 14))(adapter3, 0, 0, &info) >= 0
                ? (long)(info.CurrentUsage >> 20) : 0;
        }
        finally
        {
            Release(adapter3);
            Release(adapter);
            Release(dxgi);
        }
    }

    public static nint SwapChainGetDevice(nint sc) { Guid iid = IID_ID3D11Device; nint dev = 0; ((delegate* unmanaged<nint, Guid*, nint*, int>)V(sc, 7))(sc, &iid, &dev); return dev; }
    public static nint SwapChainGetBuffer(nint sc, uint buffer) { Guid iid = IID_ID3D11Texture2D; nint s = 0; ((delegate* unmanaged<nint, uint, Guid*, nint*, int>)V(sc, 9))(sc, buffer, &iid, &s); return s; }
    public static int SwapChainGetDesc(nint sc, DXGI_SWAP_CHAIN_DESC* desc) => ((delegate* unmanaged<nint, DXGI_SWAP_CHAIN_DESC*, int>)V(sc, 12))(sc, desc);
    public static uint SwapChainCurrentBackBufferIndex(nint sc)
    {
        var sc3 = QueryInterface(sc, IID_IDXGISwapChain3);
        if (sc3 == 0) return 0;
        try { return ((delegate* unmanaged<nint, uint>)V(sc3, 36))(sc3); }
        finally { Release(sc3); }
    }

    public static void DeviceGetImmediateContext(nint dev, nint* ctx) => ((delegate* unmanaged<nint, nint*, void>)V(dev, 40))(dev, ctx);
    public static int DeviceCreateBuffer(nint dev, D3D11_BUFFER_DESC* d, D3D11_SUBRESOURCE_DATA* init, nint* o) => ((delegate* unmanaged<nint, D3D11_BUFFER_DESC*, D3D11_SUBRESOURCE_DATA*, nint*, int>)V(dev, 3))(dev, d, init, o);
    public static int DeviceCreateTexture2D(nint dev, D3D11_TEXTURE2D_DESC* d, D3D11_SUBRESOURCE_DATA* init, nint* o) => ((delegate* unmanaged<nint, D3D11_TEXTURE2D_DESC*, D3D11_SUBRESOURCE_DATA*, nint*, int>)V(dev, 5))(dev, d, init, o);
    public static int DeviceCreateShaderResourceView(nint dev, nint res, D3D11_SHADER_RESOURCE_VIEW_DESC* d, nint* o) => ((delegate* unmanaged<nint, nint, D3D11_SHADER_RESOURCE_VIEW_DESC*, nint*, int>)V(dev, 7))(dev, res, d, o);
    public static int DeviceCreateRenderTargetView(nint dev, nint res, D3D11_RENDER_TARGET_VIEW_DESC* d, nint* o) => ((delegate* unmanaged<nint, nint, D3D11_RENDER_TARGET_VIEW_DESC*, nint*, int>)V(dev, 9))(dev, res, d, o);
    public static int DeviceCreateInputLayout(nint dev, D3D11_INPUT_ELEMENT_DESC* e, uint n, nint bc, nuint len, nint* o) => ((delegate* unmanaged<nint, D3D11_INPUT_ELEMENT_DESC*, uint, nint, nuint, nint*, int>)V(dev, 11))(dev, e, n, bc, len, o);
    public static int DeviceCreateVertexShader(nint dev, nint bc, nuint len, nint linkage, nint* o) => ((delegate* unmanaged<nint, nint, nuint, nint, nint*, int>)V(dev, 12))(dev, bc, len, linkage, o);
    public static int DeviceCreatePixelShader(nint dev, nint bc, nuint len, nint linkage, nint* o) => ((delegate* unmanaged<nint, nint, nuint, nint, nint*, int>)V(dev, 15))(dev, bc, len, linkage, o);
    public static int DeviceCreateBlendState(nint dev, D3D11_BLEND_DESC* d, nint* o) => ((delegate* unmanaged<nint, D3D11_BLEND_DESC*, nint*, int>)V(dev, 20))(dev, d, o);
    public static int DeviceCreateDepthStencilState(nint dev, D3D11_DEPTH_STENCIL_DESC* d, nint* o) => ((delegate* unmanaged<nint, D3D11_DEPTH_STENCIL_DESC*, nint*, int>)V(dev, 21))(dev, d, o);
    public static int DeviceCreateRasterizerState(nint dev, D3D11_RASTERIZER_DESC* d, nint* o) => ((delegate* unmanaged<nint, D3D11_RASTERIZER_DESC*, nint*, int>)V(dev, 22))(dev, d, o);
    public static int DeviceCreateSamplerState(nint dev, D3D11_SAMPLER_DESC* d, nint* o) => ((delegate* unmanaged<nint, D3D11_SAMPLER_DESC*, nint*, int>)V(dev, 23))(dev, d, o);

    public static void CtxVSSetConstantBuffers(nint c, uint s, uint n, nint* b) => ((delegate* unmanaged<nint, uint, uint, nint*, void>)V(c, 7))(c, s, n, b);
    public static void CtxPSSetShaderResources(nint c, uint s, uint n, nint* r) => ((delegate* unmanaged<nint, uint, uint, nint*, void>)V(c, 8))(c, s, n, r);
    public static void CtxPSSetShader(nint c, nint sh, nint* inst, uint n) => ((delegate* unmanaged<nint, nint, nint*, uint, void>)V(c, 9))(c, sh, inst, n);
    public static void CtxPSSetSamplers(nint c, uint s, uint n, nint* sm) => ((delegate* unmanaged<nint, uint, uint, nint*, void>)V(c, 10))(c, s, n, sm);
    public static void CtxVSSetShader(nint c, nint sh, nint* inst, uint n) => ((delegate* unmanaged<nint, nint, nint*, uint, void>)V(c, 11))(c, sh, inst, n);
    public static void CtxDrawIndexed(nint c, uint count, uint start, int baseVtx) => ((delegate* unmanaged<nint, uint, uint, int, void>)V(c, 12))(c, count, start, baseVtx);
    public static int CtxMap(nint c, nint res, uint sub, uint type, uint flags, D3D11_MAPPED_SUBRESOURCE* m) => ((delegate* unmanaged<nint, nint, uint, uint, uint, D3D11_MAPPED_SUBRESOURCE*, int>)V(c, 14))(c, res, sub, type, flags, m);
    public static void CtxUnmap(nint c, nint res, uint sub) => ((delegate* unmanaged<nint, nint, uint, void>)V(c, 15))(c, res, sub);
    public static void CtxIASetInputLayout(nint c, nint l) => ((delegate* unmanaged<nint, nint, void>)V(c, 17))(c, l);
    public static void CtxIASetVertexBuffers(nint c, uint s, uint n, nint* b, uint* stride, uint* off) => ((delegate* unmanaged<nint, uint, uint, nint*, uint*, uint*, void>)V(c, 18))(c, s, n, b, stride, off);
    public static void CtxIASetIndexBuffer(nint c, nint b, uint fmt, uint off) => ((delegate* unmanaged<nint, nint, uint, uint, void>)V(c, 19))(c, b, fmt, off);
    public static void CtxGSSetShader(nint c, nint sh, nint* inst, uint n) => ((delegate* unmanaged<nint, nint, nint*, uint, void>)V(c, 23))(c, sh, inst, n);
    public static void CtxIASetPrimitiveTopology(nint c, uint t) => ((delegate* unmanaged<nint, uint, void>)V(c, 24))(c, t);
    public static void CtxOMSetRenderTargets(nint c, uint n, nint* rtv, nint dsv) => ((delegate* unmanaged<nint, uint, nint*, nint, void>)V(c, 33))(c, n, rtv, dsv);
    public static void CtxOMSetBlendState(nint c, nint st, float* factor, uint mask) => ((delegate* unmanaged<nint, nint, float*, uint, void>)V(c, 35))(c, st, factor, mask);
    public static void CtxOMSetDepthStencilState(nint c, nint st, uint sref) => ((delegate* unmanaged<nint, nint, uint, void>)V(c, 36))(c, st, sref);
    public static void CtxRSSetState(nint c, nint st) => ((delegate* unmanaged<nint, nint, void>)V(c, 43))(c, st);
    public static void CtxRSSetViewports(nint c, uint n, D3D11_VIEWPORT* vp) => ((delegate* unmanaged<nint, uint, D3D11_VIEWPORT*, void>)V(c, 44))(c, n, vp);
    public static void CtxRSSetScissorRects(nint c, uint n, D3D11_RECT* r) => ((delegate* unmanaged<nint, uint, D3D11_RECT*, void>)V(c, 45))(c, n, r);
    public static void CtxUpdateSubresource(nint c, nint dst, uint sub, D3D11_BOX* box, nint src, uint rowPitch, uint depthPitch) => ((delegate* unmanaged<nint, nint, uint, D3D11_BOX*, nint, uint, uint, void>)V(c, 48))(c, dst, sub, box, src, rowPitch, depthPitch);
    public static void CtxHSSetShader(nint c, nint sh, nint* inst, uint n) => ((delegate* unmanaged<nint, nint, nint*, uint, void>)V(c, 60))(c, sh, inst, n);
    public static void CtxDSSetShader(nint c, nint sh, nint* inst, uint n) => ((delegate* unmanaged<nint, nint, nint*, uint, void>)V(c, 64))(c, sh, inst, n);
    public static void CtxCSSetShader(nint c, nint sh, nint* inst, uint n) => ((delegate* unmanaged<nint, nint, nint*, uint, void>)V(c, 69))(c, sh, inst, n);

    public static void CtxVSGetConstantBuffers(nint c, uint s, uint n, nint* b) => ((delegate* unmanaged<nint, uint, uint, nint*, void>)V(c, 72))(c, s, n, b);
    public static void CtxPSGetShaderResources(nint c, uint s, uint n, nint* r) => ((delegate* unmanaged<nint, uint, uint, nint*, void>)V(c, 73))(c, s, n, r);
    public static void CtxPSGetShader(nint c, nint* sh, nint* inst, uint* n) => ((delegate* unmanaged<nint, nint*, nint*, uint*, void>)V(c, 74))(c, sh, inst, n);
    public static void CtxPSGetSamplers(nint c, uint s, uint n, nint* sm) => ((delegate* unmanaged<nint, uint, uint, nint*, void>)V(c, 75))(c, s, n, sm);
    public static void CtxVSGetShader(nint c, nint* sh, nint* inst, uint* n) => ((delegate* unmanaged<nint, nint*, nint*, uint*, void>)V(c, 76))(c, sh, inst, n);
    public static void CtxIAGetInputLayout(nint c, nint* l) => ((delegate* unmanaged<nint, nint*, void>)V(c, 78))(c, l);
    public static void CtxIAGetVertexBuffers(nint c, uint s, uint n, nint* b, uint* stride, uint* off) => ((delegate* unmanaged<nint, uint, uint, nint*, uint*, uint*, void>)V(c, 79))(c, s, n, b, stride, off);
    public static void CtxIAGetIndexBuffer(nint c, nint* b, uint* fmt, uint* off) => ((delegate* unmanaged<nint, nint*, uint*, uint*, void>)V(c, 80))(c, b, fmt, off);
    public static void CtxGSGetShader(nint c, nint* sh, nint* inst, uint* n) => ((delegate* unmanaged<nint, nint*, nint*, uint*, void>)V(c, 82))(c, sh, inst, n);
    public static void CtxIAGetPrimitiveTopology(nint c, uint* t) => ((delegate* unmanaged<nint, uint*, void>)V(c, 83))(c, t);
    public static void CtxOMGetRenderTargets(nint c, uint n, nint* rtv, nint* dsv) => ((delegate* unmanaged<nint, uint, nint*, nint*, void>)V(c, 89))(c, n, rtv, dsv);
    public static void CtxOMGetBlendState(nint c, nint* st, float* factor, uint* mask) => ((delegate* unmanaged<nint, nint*, float*, uint*, void>)V(c, 91))(c, st, factor, mask);
    public static void CtxOMGetDepthStencilState(nint c, nint* st, uint* sref) => ((delegate* unmanaged<nint, nint*, uint*, void>)V(c, 92))(c, st, sref);
    public static void CtxRSGetState(nint c, nint* st) => ((delegate* unmanaged<nint, nint*, void>)V(c, 94))(c, st);
    public static void CtxRSGetViewports(nint c, uint* n, D3D11_VIEWPORT* vp) => ((delegate* unmanaged<nint, uint*, D3D11_VIEWPORT*, void>)V(c, 95))(c, n, vp);
    public static void CtxRSGetScissorRects(nint c, uint* n, D3D11_RECT* r) => ((delegate* unmanaged<nint, uint*, D3D11_RECT*, void>)V(c, 96))(c, n, r);
    public static void CtxHSGetShader(nint c, nint* sh, nint* inst, uint* n) => ((delegate* unmanaged<nint, nint*, nint*, uint*, void>)V(c, 98))(c, sh, inst, n);
    public static void CtxDSGetShader(nint c, nint* sh, nint* inst, uint* n) => ((delegate* unmanaged<nint, nint*, nint*, uint*, void>)V(c, 102))(c, sh, inst, n);
    public static void CtxCSGetShader(nint c, nint* sh, nint* inst, uint* n) => ((delegate* unmanaged<nint, nint*, nint*, uint*, void>)V(c, 107))(c, sh, inst, n);

    public static nint BlobPointer(nint blob) => ((delegate* unmanaged<nint, nint>)V(blob, 3))(blob);
    public static nuint BlobSize(nint blob) => ((delegate* unmanaged<nint, nuint>)V(blob, 4))(blob);

    [DllImport("d3d11.dll")]
    public static extern int D3D11CreateDeviceAndSwapChain(nint adapter, uint driverType, nint software, uint flags,
        nint featureLevels, uint featureLevelsCount, uint sdkVersion, DXGI_SWAP_CHAIN_DESC* desc,
        nint* outSwapChain, nint* outDevice, uint* outFeatureLevel, nint* outContext);

    [DllImport("d3dcompiler_47.dll")]
    public static extern int D3DCompile(nint srcData, nuint srcDataSize, string? sourceName, nint defines, nint include,
        string entrypoint, string target, uint flags1, uint flags2, out nint code, out nint errors);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandleW(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint CreateWindowExW(uint exStyle, string className, string? windowName, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")] public static extern int DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] public static extern nint GetDesktopWindow();

    public static bool TryReadPresentVtable(out nint presentAddr, out nint present1Addr, out nint resizeAddr, out nint resize1Addr)
    {
        presentAddr = present1Addr = resizeAddr = resize1Addr = 0;
        var hwnd = CreateWindowExW(0, "STATIC", "fc-dx11-dummy", WS_POPUP, 0, 0, 64, 64, 0, 0, GetModuleHandleW(null), 0);
        if (hwnd == 0) hwnd = GetDesktopWindow();
        var desc = new DXGI_SWAP_CHAIN_DESC
        {
            BufferDesc = new DXGI_MODE_DESC { Width = 64, Height = 64, RefreshRate = new DXGI_RATIONAL { Numerator = 60, Denominator = 1 }, Format = DXGI_FORMAT_R8G8B8A8_UNORM },
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
            BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT,
            BufferCount = 2,
            OutputWindow = hwnd,
            Windowed = 1,
            SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD,
            Flags = 0,
        };
        nint sc = 0, dev = 0, ctx = 0; uint fl = 0;
        var hr = D3D11CreateDeviceAndSwapChain(0, D3D_DRIVER_TYPE_HARDWARE, 0, 0, 0, 0, D3D11_SDK_VERSION, &desc, &sc, &dev, &fl, &ctx);
        if (hr < 0 || sc == 0)
            hr = D3D11CreateDeviceAndSwapChain(0, D3D_DRIVER_TYPE_WARP, 0, 0, 0, 0, D3D11_SDK_VERSION, &desc, &sc, &dev, &fl, &ctx);
        if (hr < 0 || sc == 0)
        {
            desc.SwapEffect = DXGI_SWAP_EFFECT_DISCARD; desc.BufferCount = 1;
            hr = D3D11CreateDeviceAndSwapChain(0, D3D_DRIVER_TYPE_HARDWARE, 0, 0, 0, 0, D3D11_SDK_VERSION, &desc, &sc, &dev, &fl, &ctx);
            if (hr < 0 || sc == 0)
                hr = D3D11CreateDeviceAndSwapChain(0, D3D_DRIVER_TYPE_WARP, 0, 0, 0, 0, D3D11_SDK_VERSION, &desc, &sc, &dev, &fl, &ctx);
        }
        if (hr >= 0 && sc != 0)
        {
            var vt = *(nint**)sc;
            presentAddr = vt[8];
            resizeAddr = vt[13];
            var sc1 = QueryInterface(sc, IID_IDXGISwapChain1);
            if (sc1 != 0) { present1Addr = (*(nint**)sc1)[22]; Release(sc1); }
            var sc3 = QueryInterface(sc, IID_IDXGISwapChain3);
            if (sc3 != 0) { resize1Addr = (*(nint**)sc3)[39]; Release(sc3); }
        }
        Release(ctx); Release(dev); Release(sc);
        if (hwnd != 0 && hwnd != GetDesktopWindow()) DestroyWindow(hwnd);
        return presentAddr != 0 && resizeAddr != 0;
    }
}
