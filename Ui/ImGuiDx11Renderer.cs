using System.Runtime.InteropServices;
using System.Text;
using ImGuiNET;

namespace ChaosSurvivors.Ui;

/// <summary>
/// Dear ImGui DX11 renderer backend with complete pipeline state backup/restore and D3D11_USAGE_DYNAMIC = 2 buffers
/// for clean coexistence with Playable Bosses and Chaos++ Skyfarer Arena.
/// </summary>
internal sealed unsafe class ImGuiDx11Renderer : IDisposable
{
    private const string VsSource =
        "cbuffer vertexBuffer : register(b0) { float4x4 ProjectionMatrix; };" +
        "struct VS_INPUT { float2 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR0; };" +
        "struct PS_INPUT { float4 pos : SV_POSITION; float4 col : COLOR0; float2 uv : TEXCOORD0; };" +
        "PS_INPUT main(VS_INPUT input) { PS_INPUT output; output.pos = mul(ProjectionMatrix, float4(input.pos.xy, 0.f, 1.f));" +
        " output.col = input.col; output.uv = input.uv; return output; }";

    private const string PsSource =
        "struct PS_INPUT { float4 pos : SV_POSITION; float4 col : COLOR0; float2 uv : TEXCOORD0; };" +
        "sampler sampler0; Texture2D texture0;" +
        "float4 main(PS_INPUT input) : SV_Target { return input.col * texture0.Sample(sampler0, input.uv); }";

    private const string PsOpaqueSource =
        "struct PS_INPUT { float4 pos : SV_POSITION; float4 col : COLOR0; float2 uv : TEXCOORD0; };" +
        "sampler sampler0; Texture2D texture0;" +
        "float4 main(PS_INPUT input) : SV_Target { float4 t = texture0.Sample(sampler0, input.uv); return float4(input.col.rgb * t.rgb, input.col.a); }";

    private nint _device, _context;
    private nint _pixelShaderOpaque, _opaqueSrvA, _opaqueSrvB;
    private nint _vertexShader, _pixelShader, _inputLayout, _blendState, _blendStateAdd, _depthStencilState, _rasterizerState, _samplerState, _constantBuffer;
    /// <summary>Returns true for textures drawn additively (native "_add" glow sprites).</summary>
    public Func<nint, bool>? IsAdditiveTexture;
    private nint _fontSrv;
    private nint _vertexBuffer, _indexBuffer;
    private int _vertexBufferCapacity, _indexBufferCapacity;
    private bool _vbFault, _ibFault;

    public bool Ready => _device != 0 && _fontSrv != 0 && _vertexShader != 0;
    public bool SupportsOpaqueTextures => _pixelShaderOpaque != 0;

    public void SetOpaqueTextures(nint a, nint b) { _opaqueSrvA = a; _opaqueSrvB = b; }

    public bool Init(nint device, nint context)
    {
        var ok = false;
        _device = device; _context = context;
        try
        {
            if (!Compile(VsSource, "vs_4_0", out var vsBlob)) return false;
            var bc = Dx11.BlobPointer(vsBlob); var bcLen = Dx11.BlobSize(vsBlob);
            nint vs = 0;
            if (Dx11.DeviceCreateVertexShader(device, bc, bcLen, 0, &vs) < 0 || vs == 0) { Dx11.Release(vsBlob); return false; }
            _vertexShader = vs;

            byte[] semPos = Encoding.ASCII.GetBytes("POSITION\0"), semUv = Encoding.ASCII.GetBytes("TEXCOORD\0"), semCol = Encoding.ASCII.GetBytes("COLOR\0");
            fixed (byte* pPos = semPos, pUv = semUv, pCol = semCol)
            {
                var elems = stackalloc Dx11.D3D11_INPUT_ELEMENT_DESC[3];
                elems[0] = new() { SemanticName = (nint)pPos, SemanticIndex = 0, Format = Dx11.DXGI_FORMAT_R32G32_FLOAT, InputSlot = 0, AlignedByteOffset = 0, InputSlotClass = Dx11.D3D11_INPUT_PER_VERTEX_DATA, InstanceDataStepRate = 0 };
                elems[1] = new() { SemanticName = (nint)pUv, SemanticIndex = 0, Format = Dx11.DXGI_FORMAT_R32G32_FLOAT, InputSlot = 0, AlignedByteOffset = 8, InputSlotClass = Dx11.D3D11_INPUT_PER_VERTEX_DATA, InstanceDataStepRate = 0 };
                elems[2] = new() { SemanticName = (nint)pCol, SemanticIndex = 0, Format = Dx11.DXGI_FORMAT_R8G8B8A8_UNORM, InputSlot = 0, AlignedByteOffset = 16, InputSlotClass = Dx11.D3D11_INPUT_PER_VERTEX_DATA, InstanceDataStepRate = 0 };
                nint layout = 0;
                if (Dx11.DeviceCreateInputLayout(device, elems, 3, bc, bcLen, &layout) < 0 || layout == 0) { Dx11.Release(vsBlob); return false; }
                _inputLayout = layout;
            }
            Dx11.Release(vsBlob);

            if (!Compile(PsSource, "ps_4_0", out var psBlob)) return false;
            nint ps = 0;
            if (Dx11.DeviceCreatePixelShader(device, Dx11.BlobPointer(psBlob), Dx11.BlobSize(psBlob), 0, &ps) < 0 || ps == 0) { Dx11.Release(psBlob); return false; }
            _pixelShader = ps; Dx11.Release(psBlob);

            if (Compile(PsOpaqueSource, "ps_4_0", out var psoBlob))
            {
                nint pso = 0;
                if (Dx11.DeviceCreatePixelShader(device, Dx11.BlobPointer(psoBlob), Dx11.BlobSize(psoBlob), 0, &pso) >= 0) _pixelShaderOpaque = pso;
                Dx11.Release(psoBlob);
            }

            var bd = new Dx11.D3D11_BLEND_DESC();
            bd.RenderTarget0 = new Dx11.D3D11_RENDER_TARGET_BLEND_DESC
            {
                BlendEnable = 1,
                SrcBlend = Dx11.D3D11_BLEND_SRC_ALPHA, DestBlend = Dx11.D3D11_BLEND_INV_SRC_ALPHA, BlendOp = Dx11.D3D11_BLEND_OP_ADD,
                SrcBlendAlpha = Dx11.D3D11_BLEND_ONE, DestBlendAlpha = Dx11.D3D11_BLEND_INV_SRC_ALPHA, BlendOpAlpha = Dx11.D3D11_BLEND_OP_ADD,
                RenderTargetWriteMask = (byte)Dx11.D3D11_COLOR_WRITE_ENABLE_ALL,
            };
            nint blend = 0;
            if (Dx11.DeviceCreateBlendState(device, &bd, &blend) < 0 || blend == 0) return false;
            _blendState = blend;
            // Additive state for the game's '_add' sprites (glows, sparkles, light streaks).
            var bdAdd = bd;
            bdAdd.RenderTarget0.SrcBlend = Dx11.D3D11_BLEND_SRC_ALPHA; bdAdd.RenderTarget0.DestBlend = Dx11.D3D11_BLEND_ONE;
            bdAdd.RenderTarget0.SrcBlendAlpha = 1 /* D3D11_BLEND_ZERO */; bdAdd.RenderTarget0.DestBlendAlpha = Dx11.D3D11_BLEND_ONE;
            nint blendAdd = 0;
            if (Dx11.DeviceCreateBlendState(device, &bdAdd, &blendAdd) >= 0) _blendStateAdd = blendAdd;

            var dsd = new Dx11.D3D11_DEPTH_STENCIL_DESC { DepthEnable = 0, DepthWriteMask = Dx11.D3D11_DEPTH_WRITE_MASK_ALL, DepthFunc = Dx11.D3D11_COMPARISON_ALWAYS, StencilEnable = 0, StencilReadMask = 0xff, StencilWriteMask = 0xff };
            nint ds = 0;
            if (Dx11.DeviceCreateDepthStencilState(device, &dsd, &ds) < 0 || ds == 0) return false;
            _depthStencilState = ds;

            var rd = new Dx11.D3D11_RASTERIZER_DESC { FillMode = Dx11.D3D11_FILL_SOLID, CullMode = Dx11.D3D11_CULL_NONE, FrontCounterClockwise = 0, DepthClipEnable = 1, ScissorEnable = 1 };
            nint rs = 0;
            if (Dx11.DeviceCreateRasterizerState(device, &rd, &rs) < 0 || rs == 0) return false;
            _rasterizerState = rs;

            var sd = new Dx11.D3D11_SAMPLER_DESC { Filter = Dx11.D3D11_FILTER_MIN_MAG_MIP_LINEAR, AddressU = Dx11.D3D11_TEXTURE_ADDRESS_CLAMP, AddressV = Dx11.D3D11_TEXTURE_ADDRESS_CLAMP, AddressW = Dx11.D3D11_TEXTURE_ADDRESS_CLAMP, MaxAnisotropy = 1, ComparisonFunc = Dx11.D3D11_COMPARISON_ALWAYS, MaxLOD = float.MaxValue };
            nint sampler = 0;
            if (Dx11.DeviceCreateSamplerState(device, &sd, &sampler) < 0 || sampler == 0) return false;
            _samplerState = sampler;

            var cbd = new Dx11.D3D11_BUFFER_DESC { ByteWidth = 64, Usage = Dx11.D3D11_USAGE_DEFAULT, BindFlags = Dx11.D3D11_BIND_CONSTANT_BUFFER };
            nint cb = 0;
            if (Dx11.DeviceCreateBuffer(device, &cbd, null, &cb) < 0 || cb == 0) return false;
            _constantBuffer = cb;

            ok = true;
            return true;
        }
        finally
        {
            if (!ok) Dispose();
        }
    }

    public void Dispose()
    {
        Dx11.Release(_vertexBuffer); _vertexBuffer = 0; _vertexBufferCapacity = 0;
        Dx11.Release(_indexBuffer); _indexBuffer = 0; _indexBufferCapacity = 0;
        Dx11.Release(_fontSrv); _fontSrv = 0;
        Dx11.Release(_constantBuffer); _constantBuffer = 0;
        Dx11.Release(_samplerState); _samplerState = 0;
        Dx11.Release(_rasterizerState); _rasterizerState = 0;
        Dx11.Release(_depthStencilState); _depthStencilState = 0;
        Dx11.Release(_blendState); _blendState = 0;
        Dx11.Release(_blendStateAdd); _blendStateAdd = 0;
        Dx11.Release(_inputLayout); _inputLayout = 0;
        Dx11.Release(_pixelShaderOpaque); _pixelShaderOpaque = 0;
        Dx11.Release(_pixelShader); _pixelShader = 0;
        Dx11.Release(_vertexShader); _vertexShader = 0;
        _opaqueSrvA = 0;
        _opaqueSrvB = 0;
        _device = 0;
        _context = 0;
    }

    public bool CreateFontsTexture()
    {
        var io = ImGui.GetIO();
        io.Fonts.GetTexDataAsRGBA32(out nint pixels, out int w, out int h);
        if (pixels == 0 || w <= 0 || h <= 0) return false;
        var td = new Dx11.D3D11_TEXTURE2D_DESC
        {
            Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = Dx11.DXGI_FORMAT_R8G8B8A8_UNORM,
            SampleDesc = new Dx11.DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
            Usage = Dx11.D3D11_USAGE_DEFAULT, BindFlags = Dx11.D3D11_BIND_SHADER_RESOURCE,
        };
        var init = new Dx11.D3D11_SUBRESOURCE_DATA { pSysMem = pixels, SysMemPitch = (uint)(w * 4) };
        nint tex = 0;
        if (Dx11.DeviceCreateTexture2D(_device, &td, &init, &tex) < 0 || tex == 0) return false;
        var svd = new Dx11.D3D11_SHADER_RESOURCE_VIEW_DESC { Format = Dx11.DXGI_FORMAT_R8G8B8A8_UNORM, ViewDimension = Dx11.D3D11_SRV_DIMENSION_TEXTURE2D, MipLevels = 1 };
        nint srv = 0;
        if (Dx11.DeviceCreateShaderResourceView(_device, tex, &svd, &srv) < 0 || srv == 0) { Dx11.Release(tex); return false; }
        Dx11.Release(tex);
        _fontSrv = srv;
        io.Fonts.TexID = srv;
        return true;
    }

    private bool Compile(string source, string target, out nint blob)
    {
        blob = 0;
        var bytes = Encoding.ASCII.GetBytes(source);
        fixed (byte* p = bytes)
        {
            var hr = Dx11.D3DCompile((nint)p, (nuint)bytes.Length, null, 0, 0, "main", target, 0, 0, out nint code, out nint errors);
            if (errors != 0)
            {
                var msg = Marshal.PtrToStringAnsi(Dx11.BlobPointer(errors));
                if (!string.IsNullOrEmpty(msg)) Log.Error($"fc-dx11: shader ({target}): {msg}");
                Dx11.Release(errors);
            }
            if (hr < 0 || code == 0) return false;
            blob = code;
            return true;
        }
    }

    // D3D11 takes a 32-bit ByteWidth. Do not let capacity growth wrap to a smaller allocation
    // than the 64-bit byte counts used by the mapped copies below.
    private const int BufferSlack = 5000;
    internal static bool SafeBufferCounts(int vertices, int indices) =>
        vertices > 0 && vertices <= (int)(uint.MaxValue / 20u) - BufferSlack &&
        indices > 0 && indices <= int.MaxValue - BufferSlack;

    private bool EnsureBuffers(int vtxCount, int idxCount)
    {
        if (vtxCount > _vertexBufferCapacity)
        {
            Dx11.Release(_vertexBuffer); _vertexBuffer = 0;
            _vertexBufferCapacity = vtxCount + BufferSlack;
            var bd = new Dx11.D3D11_BUFFER_DESC { ByteWidth = (uint)_vertexBufferCapacity * 20u, Usage = Dx11.D3D11_USAGE_DYNAMIC, BindFlags = Dx11.D3D11_BIND_VERTEX_BUFFER, CPUAccessFlags = Dx11.D3D11_CPU_ACCESS_WRITE };
            nint vb = 0;
            if (Dx11.DeviceCreateBuffer(_device, &bd, null, &vb) < 0 || vb == 0) { _vertexBufferCapacity = 0; if (!_vbFault) { _vbFault = true; Log.Error("fc-dx11: VB alloc failed"); } return false; }
            _vbFault = false; _vertexBuffer = vb;
        }
        if (idxCount > _indexBufferCapacity)
        {
            Dx11.Release(_indexBuffer); _indexBuffer = 0;
            _indexBufferCapacity = idxCount + BufferSlack;
            var bd = new Dx11.D3D11_BUFFER_DESC { ByteWidth = (uint)_indexBufferCapacity * 2u, Usage = Dx11.D3D11_USAGE_DYNAMIC, BindFlags = Dx11.D3D11_BIND_INDEX_BUFFER, CPUAccessFlags = Dx11.D3D11_CPU_ACCESS_WRITE };
            nint ib = 0;
            if (Dx11.DeviceCreateBuffer(_device, &bd, null, &ib) < 0 || ib == 0) { _indexBufferCapacity = 0; if (!_ibFault) { _ibFault = true; Log.Error("fc-dx11: IB alloc failed"); } return false; }
            _ibFault = false; _indexBuffer = ib;
        }
        return _vertexBuffer != 0 && _indexBuffer != 0;
    }

    public bool RenderDrawData(ImDrawDataPtr dd, nint rtv)
    {
        if (!Ready || rtv == 0 || dd.NativePtr == null || !dd.Valid ||
            dd.DisplaySize.X <= 0f || dd.DisplaySize.Y <= 0f) return false;
        if (dd.TotalVtxCount == 0 && dd.TotalIdxCount == 0) return true; // valid empty hint frame
        if (!SafeBufferCounts(dd.TotalVtxCount, dd.TotalIdxCount) ||
            dd.CmdListsCount <= 0 || dd.CmdListsCount > dd.CmdLists.Size || dd.CmdLists.Data == 0) return false;
        var ctx = _context;
        if (!EnsureBuffers(dd.TotalVtxCount, dd.TotalIdxCount)) return false;

        uint topo; Dx11.CtxIAGetPrimitiveTopology(ctx, &topo);
        nint inputLayout; Dx11.CtxIAGetInputLayout(ctx, &inputLayout);
        nint oldVb; uint oldVbStride, oldVbOff; Dx11.CtxIAGetVertexBuffers(ctx, 0, 1, &oldVb, &oldVbStride, &oldVbOff);
        nint oldIb; uint oldIbFmt, oldIbOff; Dx11.CtxIAGetIndexBuffer(ctx, &oldIb, &oldIbFmt, &oldIbOff);
        nint oldVs; uint oldVsCount = 256; var oldVsInst = stackalloc nint[256]; Dx11.CtxVSGetShader(ctx, &oldVs, oldVsInst, &oldVsCount);
        nint oldVsCb; Dx11.CtxVSGetConstantBuffers(ctx, 0, 1, &oldVsCb);
        nint oldPs; uint oldPsCount = 256; var oldPsInst = stackalloc nint[256]; Dx11.CtxPSGetShader(ctx, &oldPs, oldPsInst, &oldPsCount);
        nint oldPsSrv; Dx11.CtxPSGetShaderResources(ctx, 0, 1, &oldPsSrv);
        nint oldPsSampler; Dx11.CtxPSGetSamplers(ctx, 0, 1, &oldPsSampler);
        nint oldGs; uint oldGsCount = 256; var oldGsInst = stackalloc nint[256]; Dx11.CtxGSGetShader(ctx, &oldGs, oldGsInst, &oldGsCount);
        nint oldHs; uint oldHsCount = 256; var oldHsInst = stackalloc nint[256]; Dx11.CtxHSGetShader(ctx, &oldHs, oldHsInst, &oldHsCount);
        nint oldDsShader; uint oldDsShaderCount = 256; var oldDsShaderInst = stackalloc nint[256]; Dx11.CtxDSGetShader(ctx, &oldDsShader, oldDsShaderInst, &oldDsShaderCount);
        nint oldCs; uint oldCsCount = 256; var oldCsInst = stackalloc nint[256]; Dx11.CtxCSGetShader(ctx, &oldCs, oldCsInst, &oldCsCount);
        var oldRtvs = stackalloc nint[8]; nint oldDsv; Dx11.CtxOMGetRenderTargets(ctx, 8, oldRtvs, &oldDsv);
        nint oldBlend; var oldBlendFactor = stackalloc float[4]; uint oldSampleMask; Dx11.CtxOMGetBlendState(ctx, &oldBlend, oldBlendFactor, &oldSampleMask);
        nint oldDs; uint oldStencilRef; Dx11.CtxOMGetDepthStencilState(ctx, &oldDs, &oldStencilRef);
        nint oldRs; Dx11.CtxRSGetState(ctx, &oldRs);
        uint vpCount = 16; var oldVps = stackalloc Dx11.D3D11_VIEWPORT[16]; Dx11.CtxRSGetViewports(ctx, &vpCount, oldVps);
        uint scCount = 16; var oldScs = stackalloc Dx11.D3D11_RECT[16]; Dx11.CtxRSGetScissorRects(ctx, &scCount, oldScs);

        try
        {
            var displayPos = dd.DisplayPos; var displaySize = dd.DisplaySize; var fbScale = dd.FramebufferScale;
            var vp = new Dx11.D3D11_VIEWPORT { TopLeftX = 0, TopLeftY = 0, Width = displaySize.X * fbScale.X, Height = displaySize.Y * fbScale.Y, MinDepth = 0, MaxDepth = 1 };
            Dx11.CtxRSSetViewports(ctx, 1, &vp);
            Dx11.CtxIASetInputLayout(ctx, _inputLayout);
            Dx11.CtxIASetPrimitiveTopology(ctx, Dx11.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
            Dx11.CtxVSSetShader(ctx, _vertexShader, null, 0);
            nint cb = _constantBuffer; Dx11.CtxVSSetConstantBuffers(ctx, 0, 1, &cb);
            Dx11.CtxPSSetShader(ctx, _pixelShader, null, 0);
            nint sampler = _samplerState; Dx11.CtxPSSetSamplers(ctx, 0, 1, &sampler);
            Dx11.CtxGSSetShader(ctx, 0, null, 0);
            Dx11.CtxHSSetShader(ctx, 0, null, 0);
            Dx11.CtxDSSetShader(ctx, 0, null, 0);
            Dx11.CtxCSSetShader(ctx, 0, null, 0);
            Dx11.CtxOMSetRenderTargets(ctx, 1, &rtv, 0);
            var blendFactor = stackalloc float[4];
            Dx11.CtxOMSetBlendState(ctx, _blendState, blendFactor, 0xffffffff);
            var additiveBound = false;
            Dx11.CtxOMSetDepthStencilState(ctx, _depthStencilState, 0);
            Dx11.CtxRSSetState(ctx, _rasterizerState);

            float l = displayPos.X + 0.5f, r = displayPos.X + displaySize.X + 0.5f;
            float t = displayPos.Y + 0.5f, b = displayPos.Y + displaySize.Y + 0.5f;
            var mvp = stackalloc float[16]; NativeMemory.Clear(mvp, 64);
            mvp[0] = 2.0f / (r - l); mvp[5] = 2.0f / (t - b); mvp[10] = 0.5f;
            mvp[12] = (r + l) / (l - r); mvp[13] = (t + b) / (b - t); mvp[14] = 0.5f; mvp[15] = 1.0f;
            Dx11.CtxUpdateSubresource(ctx, _constantBuffer, 0, null, (nint)mvp, 0, 0);

            Dx11.D3D11_MAPPED_SUBRESOURCE mapped;
            if (Dx11.CtxMap(ctx, _vertexBuffer, 0, Dx11.D3D11_MAP_WRITE_DISCARD, 0, &mapped) < 0) return false;
            try
            {
                if (mapped.pData == 0) return false;
                var vtxDst = (byte*)mapped.pData;
                long vtxCapBytes = (long)dd.TotalVtxCount * 20;
                long gvBytes = 0;
                for (var i = 0; i < dd.CmdListsCount; i++)
                {
                    ImDrawListPtr list = ((IntPtr*)dd.CmdLists.Data)[i];
                    if (list.NativePtr == null) return false;
                    var vb = list.VtxBuffer;
                    if (vb.Size < 0 || vb.Size > vb.Capacity || (vb.Size > 0 && vb.Data == 0)) return false;
                    if (vb.Size > 0)
                    {
                        long copyBytes = (long)vb.Size * 20;
                        long remaining = vtxCapBytes - gvBytes;
                        if (copyBytes > remaining) return false;
                        Buffer.MemoryCopy((void*)vb.Data, vtxDst + gvBytes, remaining, copyBytes);
                        gvBytes += copyBytes;
                    }
                }
                if (gvBytes != vtxCapBytes) return false;
            }
            finally
            {
                Dx11.CtxUnmap(ctx, _vertexBuffer, 0);
            }

            if (Dx11.CtxMap(ctx, _indexBuffer, 0, Dx11.D3D11_MAP_WRITE_DISCARD, 0, &mapped) < 0) return false;
            try
            {
                if (mapped.pData == 0) return false;
                var idxDst = (byte*)mapped.pData;
                long idxCapBytes = (long)dd.TotalIdxCount * 2;
                long giBytes = 0;
                for (var i = 0; i < dd.CmdListsCount; i++)
                {
                    ImDrawListPtr list = ((IntPtr*)dd.CmdLists.Data)[i];
                    var ib = list.IdxBuffer;
                    if (ib.Size < 0 || ib.Size > ib.Capacity || (ib.Size > 0 && ib.Data == 0)) return false;
                    if (ib.Size > 0)
                    {
                        long copyBytes = (long)ib.Size * 2;
                        long remaining = idxCapBytes - giBytes;
                        if (copyBytes > remaining) return false;
                        Buffer.MemoryCopy((void*)ib.Data, idxDst + giBytes, remaining, copyBytes);
                        giBytes += copyBytes;
                    }
                }
                if (giBytes != idxCapBytes) return false;
            }
            finally
            {
                Dx11.CtxUnmap(ctx, _indexBuffer, 0);
            }

            uint stride = 20, offset = 0;
            nint vtxBuf = _vertexBuffer;
            Dx11.CtxIASetVertexBuffers(ctx, 0, 1, &vtxBuf, &stride, &offset);
            Dx11.CtxIASetIndexBuffer(ctx, _indexBuffer, Dx11.DXGI_FORMAT_R16_UINT, 0);

            int globalVtx = 0, globalIdx = 0;
            var opaqueBound = false;
            for (var i = 0; i < dd.CmdListsCount; i++)
            {
                ImDrawListPtr list = ((IntPtr*)dd.CmdLists.Data)[i];
                var cmdBuffer = list.CmdBuffer;
                if (cmdBuffer.Size < 0 || cmdBuffer.Size > cmdBuffer.Capacity || (cmdBuffer.Size > 0 && cmdBuffer.Data == 0)) return false;
                for (var j = 0; j < cmdBuffer.Size; j++)
                {
                    var cmd = cmdBuffer[j];
                    if (cmd.UserCallback != 0 || cmd.ElemCount == 0) continue;
                    if ((ulong)cmd.IdxOffset + cmd.ElemCount > (uint)list.IdxBuffer.Size ||
                        cmd.VtxOffset >= (uint)list.VtxBuffer.Size) return false;
                    var clip = cmd.ClipRect;
                    float minX = (clip.X - displayPos.X) * fbScale.X, minY = (clip.Y - displayPos.Y) * fbScale.Y;
                    float maxX = (clip.Z - displayPos.X) * fbScale.X, maxY = (clip.W - displayPos.Y) * fbScale.Y;
                    if (maxX <= minX || maxY <= minY) continue;
                    var sc = new Dx11.D3D11_RECT { Left = (int)minX, Top = (int)minY, Right = (int)maxX, Bottom = (int)maxY };
                    Dx11.CtxRSSetScissorRects(ctx, 1, &sc);
                    var srv = cmd.TextureId;
                    var wantOpaque = _pixelShaderOpaque != 0 && srv != 0 && (srv == _opaqueSrvA || srv == _opaqueSrvB);
                    if (wantOpaque != opaqueBound)
                    {
                        Dx11.CtxPSSetShader(ctx, wantOpaque ? _pixelShaderOpaque : _pixelShader, null, 0);
                        opaqueBound = wantOpaque;
                    }
                    var wantAdditive = _blendStateAdd != 0 && IsAdditiveTexture?.Invoke(srv) == true;
                    if (wantAdditive != additiveBound)
                    {
                        Dx11.CtxOMSetBlendState(ctx, wantAdditive ? _blendStateAdd : _blendState, blendFactor, 0xffffffff);
                        additiveBound = wantAdditive;
                    }
                    Dx11.CtxPSSetShaderResources(ctx, 0, 1, &srv);
                    Dx11.CtxDrawIndexed(ctx, cmd.ElemCount, cmd.IdxOffset + (uint)globalIdx, (int)(cmd.VtxOffset + (uint)globalVtx));
                }
                globalIdx += list.IdxBuffer.Size;
                globalVtx += list.VtxBuffer.Size;
            }
            return true;
        }
        finally
        {
            Dx11.CtxIASetPrimitiveTopology(ctx, topo);
            Dx11.CtxIASetInputLayout(ctx, inputLayout);
            Dx11.CtxIASetVertexBuffers(ctx, 0, 1, &oldVb, &oldVbStride, &oldVbOff);
            Dx11.CtxIASetIndexBuffer(ctx, oldIb, oldIbFmt, oldIbOff);
            Dx11.CtxVSSetShader(ctx, oldVs, oldVsInst, oldVsCount);
            Dx11.CtxVSSetConstantBuffers(ctx, 0, 1, &oldVsCb);
            Dx11.CtxPSSetShader(ctx, oldPs, oldPsInst, oldPsCount);
            Dx11.CtxPSSetShaderResources(ctx, 0, 1, &oldPsSrv);
            Dx11.CtxPSSetSamplers(ctx, 0, 1, &oldPsSampler);
            Dx11.CtxGSSetShader(ctx, oldGs, oldGsInst, oldGsCount);
            Dx11.CtxHSSetShader(ctx, oldHs, oldHsInst, oldHsCount);
            Dx11.CtxDSSetShader(ctx, oldDsShader, oldDsShaderInst, oldDsShaderCount);
            Dx11.CtxCSSetShader(ctx, oldCs, oldCsInst, oldCsCount);
            Dx11.CtxOMSetRenderTargets(ctx, 8, oldRtvs, oldDsv);
            Dx11.CtxOMSetBlendState(ctx, oldBlend, oldBlendFactor, oldSampleMask);
            Dx11.CtxOMSetDepthStencilState(ctx, oldDs, oldStencilRef);
            Dx11.CtxRSSetState(ctx, oldRs);
            Dx11.CtxRSSetViewports(ctx, vpCount, oldVps);
            Dx11.CtxRSSetScissorRects(ctx, scCount, oldScs);
            Dx11.Release(inputLayout); Dx11.Release(oldVb); Dx11.Release(oldIb);
            Dx11.Release(oldVs); for (var k = 0; k < oldVsCount; k++) Dx11.Release(oldVsInst[k]);
            Dx11.Release(oldVsCb);
            Dx11.Release(oldPs); for (var k = 0; k < oldPsCount; k++) Dx11.Release(oldPsInst[k]);
            Dx11.Release(oldPsSrv); Dx11.Release(oldPsSampler);
            Dx11.Release(oldGs); for (var k = 0; k < oldGsCount; k++) Dx11.Release(oldGsInst[k]);
            Dx11.Release(oldHs); for (var k = 0; k < oldHsCount; k++) Dx11.Release(oldHsInst[k]);
            Dx11.Release(oldDsShader); for (var k = 0; k < oldDsShaderCount; k++) Dx11.Release(oldDsShaderInst[k]);
            Dx11.Release(oldCs); for (var k = 0; k < oldCsCount; k++) Dx11.Release(oldCsInst[k]);
            for (var k = 0; k < 8; k++) Dx11.Release(oldRtvs[k]);
            Dx11.Release(oldDsv); Dx11.Release(oldBlend); Dx11.Release(oldDs); Dx11.Release(oldRs);
        }
    }
}
