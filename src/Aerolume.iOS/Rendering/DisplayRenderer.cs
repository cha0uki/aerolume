// Aerolume - draws the ported 737 gauges into Metal textures for the cockpit.
// Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later

using System.Numerics;
using System.Runtime.InteropServices;
using Aerolume.Core.Avionics;
using Aerolume.Core.Avionics.OpenGC;
using Aerolume.Core.Sim;
using Foundation;
using Metal;

namespace Aerolume.iOS.Rendering;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
struct DisplayVertex
{
    public Vector2 Pos;
    public Vector4 Color;
    public const int Stride = 24;
}

/// <summary>
/// Renders the display canvases (PFD, EICAS, standby) each frame:
/// into their own textures for the built-in panel, and into live copies of an imported cockpit's textures.
/// </summary>
sealed class DisplayRenderer
{
    const MTLPixelFormat Format = MTLPixelFormat.RGBA8Unorm_sRGB;
    const int RingSize = 3;

    readonly IMTLDevice device;
    readonly IMTLRenderPipelineState displayPipeline, basePipeline, baseRectPipeline;
    readonly IMTLSamplerState linear;
    readonly IMTLBuffer?[] ring = new IMTLBuffer?[RingSize];
    int frame;

    public readonly DisplaySet Set = new();
    public readonly IMTLTexture[] Screens = new IMTLTexture[5];          // PFD, EICAS, ISFD, ND, lower DU (indexed by DisplayId)

    sealed class Composite
    {
        public required IMTLTexture Live, Original;
        public required DisplayRegion[] Regions;
    }
    readonly List<Composite> composites = new();

    public DisplayRenderer(IMTLDevice device, IMTLLibrary library)
    {
        this.device = device;
        IMTLRenderPipelineState Make(string vs, string fs, bool blend)
        {
            var pd = new MTLRenderPipelineDescriptor { VertexFunction = library.CreateFunction(vs), FragmentFunction = library.CreateFunction(fs) };
            pd.ColorAttachments[0].PixelFormat = Format;
            if (blend)
            {
                pd.ColorAttachments[0].BlendingEnabled = true;
                pd.ColorAttachments[0].SourceRgbBlendFactor = MTLBlendFactor.SourceAlpha;
                pd.ColorAttachments[0].DestinationRgbBlendFactor = MTLBlendFactor.OneMinusSourceAlpha;
                pd.ColorAttachments[0].SourceAlphaBlendFactor = MTLBlendFactor.One;
                pd.ColorAttachments[0].DestinationAlphaBlendFactor = MTLBlendFactor.OneMinusSourceAlpha;
            }
            var st = device.CreateRenderPipelineState(pd, out NSError? err);
            if (st == null) throw new InvalidOperationException($"Pipeline {vs}: {err?.LocalizedDescription}");
            return st;
        }
        displayPipeline = Make("vs_display", "fs_display", true);
        basePipeline = Make("vs_blit", "fs_blit_base", false);
        baseRectPipeline = Make("vs_blit_rect", "fs_blit_base", false);
        linear = device.CreateSamplerState(new MTLSamplerDescriptor
        {
            MinFilter = MTLSamplerMinMagFilter.Linear, MagFilter = MTLSamplerMinMagFilter.Linear,
            SAddressMode = MTLSamplerAddressMode.ClampToEdge, TAddressMode = MTLSamplerAddressMode.ClampToEdge,
        })!;
        Screens[(int)DisplayId.Pfd] = Target(768, 768);
        Screens[(int)DisplayId.Eicas] = Target(768, 768);
        Screens[(int)DisplayId.Isfd] = Target(384, 384);
        Screens[(int)DisplayId.Nd] = Target(768, 768);
        Screens[(int)DisplayId.LowerDu] = Target(768, 768);
    }

    IMTLTexture Target(int w, int h)
    {
        var d = MTLTextureDescriptor.CreateTexture2DDescriptor(Format, (nuint)w, (nuint)h, true);
        d.Usage = MTLTextureUsage.RenderTarget | MTLTextureUsage.ShaderRead;
        d.StorageMode = MTLStorageMode.Private;
        return device.CreateTexture(d)!;
    }

    /// <summary>
    /// For an imported cockpit texture whose file name has known display areas, returns a live copy
    /// (alpha 0 = painted, alpha 1 = self-lit display) that is redrawn every frame; otherwise null.
    /// </summary>
    public IMTLTexture? MakeLive(IMTLCommandQueue queue, IMTLTexture original, string imageName)
    {
        var regions = CockpitDisplayLayout.For(imageName);
        if (regions.Count == 0) return null;
        var live = Target((int)original.Width, (int)original.Height);
        var cb = queue.CommandBuffer()!;
        var rp = MTLRenderPassDescriptor.CreateRenderPassDescriptor();
        rp.ColorAttachments[0].Texture = live;
        rp.ColorAttachments[0].LoadAction = MTLLoadAction.Clear;
        rp.ColorAttachments[0].StoreAction = MTLStoreAction.Store;
        var enc = cb.CreateRenderCommandEncoder(rp)!;
        enc.SetRenderPipelineState(basePipeline);
        enc.SetFragmentTexture(original, 0);
        enc.SetFragmentSamplerState(linear, 0);
        enc.DrawPrimitives(MTLPrimitiveType.Triangle, 0, 3);
        enc.EndEncoding();
        var blit = cb.BlitCommandEncoder!;
        blit.GenerateMipmapsForTexture(live);
        blit.EndEncoding();
        cb.Commit();
        composites.Add(new Composite { Live = live, Original = original, Regions = regions.ToArray() });
        return live;
    }

    public void ClearLive() => composites.Clear();

    /// <summary>Publishes the sim state, rebuilds the canvases and encodes the display passes.</summary>
    public unsafe void Encode(IMTLCommandBuffer cb, SimSession sim, float dt, bool builtInScreens)
    {
        Set.Update(sim, dt);
        int count = (int)DisplayId.Count;

        // Upload every canvas (plus a background quad) into this frame's ring buffer.
        int total = 6;
        for (int k = 0; k < count; k++) total += Set[(DisplayId)k].Positions.Count;
        int slot = frame++ % RingSize;
        nuint bytes = (nuint)(total * DisplayVertex.Stride);
        if (ring[slot] == null || ring[slot]!.Length < bytes)
            ring[slot] = device.CreateBuffer(Math.Max(bytes * 3 / 2, 65536), MTLResourceOptions.StorageModeShared);
        var buf = ring[slot]!;
        var dst = (DisplayVertex*)buf.Contents.ToPointer();
        var black = Canvas.Background;
        Vector2[] quad = { new(0, 0), new(1, 0), new(1, 1), new(0, 0), new(1, 1), new(0, 1) };
        for (int i = 0; i < 6; i++) dst[i] = new DisplayVertex { Pos = quad[i], Color = black };
        var offsets = new int[count];
        int o = 6;
        for (int k = 0; k < count; k++)
        {
            offsets[k] = o;
            var cv = Set[(DisplayId)k];
            var pos = cv.Positions; var col = cv.Colors;
            for (int i = 0; i < pos.Count; i++) dst[o++] = new DisplayVertex { Pos = pos[i], Color = col[i] };
        }

        void DrawCanvas(IMTLRenderCommandEncoder enc, int k)
        {
            var c = Set[(DisplayId)k];
            if (c.Positions.Count == 0 || c.Width <= 0 || c.Height <= 0) return;
            var size = new Vector2(c.Width, c.Height);
            enc.SetRenderPipelineState(displayPipeline);
            enc.SetVertexBuffer(buf, (nuint)(offsets[k] * DisplayVertex.Stride), 0);
            enc.SetVertexBytes((IntPtr)(&size), 8, 1);
            enc.DrawPrimitives(MTLPrimitiveType.Triangle, 0, (nuint)c.Positions.Count);
        }
        void DrawBlack(IMTLRenderCommandEncoder enc)
        {
            var one = Vector2.One;
            enc.SetRenderPipelineState(displayPipeline);
            enc.SetVertexBuffer(buf, 0, 0);
            enc.SetVertexBytes((IntPtr)(&one), 8, 1);
            enc.DrawPrimitives(MTLPrimitiveType.Triangle, 0, 6);
        }
        MTLViewport Viewport(float x, float y, float w, float h) => new(x, y, w, h, 0, 1);

        var mip = new List<IMTLTexture>();
        if (builtInScreens)
        {
            for (int k = 0; k < Screens.Length; k++)
            {
                var tex = Screens[k];
                var rp = MTLRenderPassDescriptor.CreateRenderPassDescriptor();
                rp.ColorAttachments[0].Texture = tex;
                rp.ColorAttachments[0].LoadAction = MTLLoadAction.Clear;
                var bg = Canvas.Background;   // clear colour is linear for an sRGB target
                rp.ColorAttachments[0].ClearColor = new MTLClearColor(Math.Pow(bg.X, 2.2), Math.Pow(bg.Y, 2.2), Math.Pow(bg.Z, 2.2), 1);
                rp.ColorAttachments[0].StoreAction = MTLStoreAction.Store;
                var enc = cb.CreateRenderCommandEncoder(rp)!;
                var c = Set[(DisplayId)k];
                var (fx, fy, fw, fh) = CockpitDisplayLayout.Fit(0, 0, tex.Width, tex.Height, c.Height > 0 ? c.Width / c.Height : 1);
                enc.SetViewport(Viewport(fx, fy, fw, fh));
                DrawCanvas(enc, k);
                enc.EndEncoding();
                mip.Add(tex);
            }
        }
        foreach (var comp in composites)
        {
            var tex = comp.Live;
            float W = tex.Width, H = tex.Height;
            var rp = MTLRenderPassDescriptor.CreateRenderPassDescriptor();
            rp.ColorAttachments[0].Texture = tex;
            rp.ColorAttachments[0].LoadAction = MTLLoadAction.Load;
            rp.ColorAttachments[0].StoreAction = MTLStoreAction.Store;
            var enc = cb.CreateRenderCommandEncoder(rp)!;
            foreach (var r in comp.Regions)
            {
                float bx = r.X0 * W, by = r.Y0 * H, bw = (r.X1 - r.X0) * W, bh = (r.Y1 - r.Y0) * H;
                enc.SetViewport(Viewport(bx, by, bw, bh));
                if (r.Overlay)
                {
                    // restore the painted texture under the light, then draw the light (if on) on top
                    var rect = new Vector4(r.X0, r.Y0, r.X1 - r.X0, r.Y1 - r.Y0);
                    enc.SetRenderPipelineState(baseRectPipeline);
                    enc.SetVertexBytes((IntPtr)(&rect), 16, 0);
                    enc.SetFragmentTexture(comp.Original, 0);
                    enc.SetFragmentSamplerState(linear, 0);
                    enc.DrawPrimitives(MTLPrimitiveType.Triangle, 0, 3);
                    DrawCanvas(enc, (int)r.Display);
                    continue;
                }
                DrawBlack(enc);
                var c = Set[r.Display];
                var (fx, fy, fw, fh) = CockpitDisplayLayout.Fit(bx, by, bw, bh, c.Height > 0 ? c.Width / c.Height : 1);
                enc.SetViewport(Viewport(fx, fy, fw, fh));
                DrawCanvas(enc, (int)r.Display);
            }
            enc.EndEncoding();
            mip.Add(tex);
        }
        if (mip.Count > 0)
        {
            var blit = cb.BlitCommandEncoder!;
            foreach (var t in mip) blit.GenerateMipmapsForTexture(t);
            blit.EndEncoding();
        }
    }
}
