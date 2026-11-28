using System.Numerics;
using System.Runtime.InteropServices;
using Aerolume.Core.Meshes;
using Metal;

namespace Aerolume.iOS.Rendering;

[StructLayout(LayoutKind.Sequential)]
unsafe struct FrameUniforms
{
    public Matrix4x4 ViewProj, InvViewProj, ShadowViewProj;
    public Vector4 CameraPos, CameraRight, CameraUp, SunDir, SunColor, SkyAmbient, GroundAmbient, FogColor, Params, HorizonColor, ZenithColor, Clouds;
    public Vector4 Cabin;          // xyz aircraft forward (world), w = interior skylight gain
    public fixed float SpotPos[32];
    public fixed float SpotDir[32];
    public fixed float SpotColor[32];
}

[StructLayout(LayoutKind.Sequential)]
struct ObjectUniforms
{
    public Matrix4x4 Model;
    public Vector4 Tint, Emissive, Material, Extra;
}

[StructLayout(LayoutKind.Sequential)]
struct LampInstance
{
    public Vector4 PosSize;
    public Vector4 Color;
}

/// <summary>A mesh uploaded to GPU buffers, with its material settings.</summary>
sealed class GpuMesh
{
    public IMTLBuffer Vertices = null!;
    public IMTLBuffer Indices = null!;
    public nuint IndexCount;
    public MeshData Source = null!;
    public IMTLTexture? Texture;      // imported models: their own base-colour texture
    public IMTLTexture? OriginalTexture;   // imported texture before live displays were composited into it
    public string? ImageName;              // imported models: file name of the base-colour image
    public float SelfLit;                  // > 0: texels with alpha glow (cockpit displays)

    public static unsafe GpuMesh Upload(IMTLDevice device, MeshData mesh)
    {
        var verts = mesh.Vertices.ToArray();
        var idx = mesh.Indices.ToArray();
        var g = new GpuMesh { Source = mesh, IndexCount = (nuint)idx.Length };
        fixed (Vertex* pv = verts)
            g.Vertices = device.CreateBuffer((IntPtr)pv, (nuint)(verts.Length * Vertex.Stride), MTLResourceOptions.StorageModeShared)!;
        fixed (uint* pi = idx)
            g.Indices = device.CreateBuffer((IntPtr)pi, (nuint)(idx.Length * 4), MTLResourceOptions.StorageModeShared)!;
        return g;
    }
}

static class TextureLoader
{
    public static unsafe IMTLTexture Create(IMTLDevice device, IMTLCommandQueue queue, Image img, bool srgb = false)
    {
        var desc = MTLTextureDescriptor.CreateTexture2DDescriptor(srgb ? MTLPixelFormat.RGBA8Unorm_sRGB : MTLPixelFormat.RGBA8Unorm, (nuint)img.Width, (nuint)img.Height, true);
        desc.Usage = MTLTextureUsage.ShaderRead;
        var tex = device.CreateTexture(desc)!;
        fixed (byte* p = img.Rgba)
            tex.ReplaceRegion(new MTLRegion(new MTLOrigin(0, 0, 0), new MTLSize(img.Width, img.Height, 1)), 0, (IntPtr)p, (nuint)(img.Width * 4));
        var cb = queue.CommandBuffer()!;
        var blit = cb.BlitCommandEncoder!;
        blit.GenerateMipmapsForTexture(tex);
        blit.EndEncoding();
        cb.Commit();
        return tex;
    }
}
