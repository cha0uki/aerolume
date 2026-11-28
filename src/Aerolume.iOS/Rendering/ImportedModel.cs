using System.IO.Compression;
using Aerolume.Core.Meshes;
using CoreGraphics;
using Foundation;
using Metal;
using UIKit;

namespace Aerolume.iOS.Rendering;

/// <summary>
/// User-imported 3D content (e.g. a flight deck) stored in the app's Documents folder.
/// Nothing here ships in the app bundle or the public repo; the user brings the files in via the Files app.
/// </summary>
static class ImportedContent
{
    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Imported");
    public static string CockpitDir => Path.Combine(Root, "Cockpit");

    /// <summary>Copies a picked .zip / .glb / .gltf into Documents/Imported/Cockpit, replacing any previous one.</summary>
    public static string? ImportCockpit(NSUrl picked)
    {
        bool scoped = picked.StartAccessingSecurityScopedResource();
        try { return ImportCockpit(picked.Path!); }
        finally { if (scoped) picked.StopAccessingSecurityScopedResource(); }
    }

    /// <summary>
    /// A .zip / .glb dropped into the app's folder (Files app → On My iPhone → Aerolume) is imported on launch,
    /// then renamed to *.imported so it is not imported again.
    /// </summary>
    public static string? ImportDroppedCockpit()
    {
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var dropped = Directory.GetFiles(docs)
            .Where(f => f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if (dropped == null) return null;
        var model = ImportCockpit(dropped);
        if (model != null) File.Move(dropped, dropped + ".imported", true);
        return model;
    }

    static string? ImportCockpit(string src)
    {
        {
            if (Directory.Exists(CockpitDir)) Directory.Delete(CockpitDir, true);
            Directory.CreateDirectory(CockpitDir);
            string ext = Path.GetExtension(src).ToLowerInvariant();
            if (ext == ".zip")
            {
                using var zip = ZipFile.OpenRead(src);
                string rootFull = Path.GetFullPath(CockpitDir) + Path.DirectorySeparatorChar;
                foreach (var e in zip.Entries)
                {
                    var dest = Path.GetFullPath(Path.Combine(CockpitDir, e.FullName));
                    if (!dest.StartsWith(rootFull, StringComparison.Ordinal)) continue;     // no path traversal
                    if (string.IsNullOrEmpty(e.Name)) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    e.ExtractToFile(dest, true);
                }
            }
            else if (Directory.Exists(src))
                CopyDir(src, CockpitDir);
            else
                File.Copy(src, Path.Combine(CockpitDir, Path.GetFileName(src)), true);
            return FindModel(CockpitDir);
        }
    }

    static void CopyDir(string from, string to)
    {
        foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(d.Replace(from, to));
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(f, f.Replace(from, to), true);
    }

    public static string? FindModel(string dir) =>
        Directory.Exists(dir)
            ? Directory.GetFiles(dir, "*.gl*", SearchOption.AllDirectories).FirstOrDefault(f => f.EndsWith(".gltf") || f.EndsWith(".glb"))
            : null;

    public static string? ExistingCockpit => FindModel(CockpitDir);
}

/// <summary>An imported glTF scene uploaded to the GPU.</summary>
sealed class GpuModel
{
    public readonly List<GpuMesh> Meshes = new();
    public int Triangles;
    /// <summary>Ray picker over the meshes (model space) for clickable panel controls.</summary>
    public Aerolume.Core.Cockpit.Picker? Picker;

    public static GpuModel Load(IMTLDevice device, IMTLCommandQueue queue, string path, System.Numerics.Vector3 eye, Action<string>? status = null)
    {
        var scene = GltfLoader.Load(path);
        // Ambient occlusion: baked once per model, cached next to it.
        var opaque = scene.Meshes.Where(m => !m.Transparent).ToList();
        string cache = Path.Combine(Path.GetDirectoryName(path) ?? ".", "aerolume-ao.bin");
        var ao = AmbientOcclusion.Load(cache, opaque);
        if (ao == null)
        {
            status?.Invoke("Baking cockpit lighting (first load only)…");
            ao = AmbientOcclusion.Bake(opaque, eye);
            try { AmbientOcclusion.Save(cache, ao); } catch { }
        }
        AmbientOcclusion.Apply(opaque, ao);
        AmbientOcclusion.LiftDarkMaterials(opaque);
        var model = new GpuModel { Triangles = scene.TriangleCount };
        // meshes that share a display texture but must show different displays are split by height
        var meshes = new List<(MeshData mesh, string? variant)>();
        foreach (var m in scene.Meshes)
        {
            string? name = m.ExternalImage >= 0 && m.ExternalImage < scene.ImageNames.Count ? scene.ImageNames[m.ExternalImage] : null;
            var split = Aerolume.Core.Avionics.CockpitDisplayLayout.Splits.FirstOrDefault(sp => sp.image == name);
            if (name == null || split.image == null) { meshes.Add((m, null)); continue; }
            var (upper, lower) = SplitBelow(m, split.belowY);
            meshes.Add((upper, null));
            if (lower.Indices.Count > 0) meshes.Add((lower, split.variant));
        }
        var textures = new Dictionary<int, IMTLTexture?>();
        foreach (var (m, variant) in meshes)
        {
            if (m.Transparent) continue;                       // glass: leave the windows clear for now
            var g = GpuMesh.Upload(device, m);
            if (m.ExternalImage >= 0)
            {
                if (!textures.TryGetValue(m.ExternalImage, out var tex))
                {
                    tex = Decode(device, queue, scene.Images[m.ExternalImage]);
                    textures[m.ExternalImage] = tex;
                }
                g.Texture = tex;
                if (m.ExternalImage < scene.ImageNames.Count) g.ImageName = variant ?? scene.ImageNames[m.ExternalImage];
            }
            model.Meshes.Add(g);
        }
        model.Picker = new Aerolume.Core.Cockpit.Picker(model.Meshes.Select(m => m.Source).ToList());
        return model;
    }

    /// <summary>Splits a mesh into triangles above and below a model-space height (material settings copied).</summary>
    static (MeshData upper, MeshData lower) SplitBelow(MeshData m, float y)
    {
        MeshData Copy() => new(m.Name)
        {
            Texture = m.Texture, Specular = m.Specular, Shininess = m.Shininess, Emissive = m.Emissive, CastsShadow = m.CastsShadow,
            BaseColor = m.BaseColor, ExternalImage = m.ExternalImage, Transparent = m.Transparent,
        };
        var up = Copy(); var lo = Copy();
        up.Vertices.AddRange(m.Vertices); lo.Vertices.AddRange(m.Vertices);
        for (int t = 0; t + 2 < m.Indices.Count; t += 3)
        {
            uint a = m.Indices[t], b = m.Indices[t + 1], c = m.Indices[t + 2];
            float cy = (m.Vertices[(int)a].Position.Y + m.Vertices[(int)b].Position.Y + m.Vertices[(int)c].Position.Y) / 3;
            var dst = cy < y ? lo : up;
            dst.Indices.Add(a); dst.Indices.Add(b); dst.Indices.Add(c);
        }
        return (up, lo);
    }

    /// <summary>Decodes JPEG/PNG bytes with UIKit into RGBA, capped at 2048 px for memory.</summary>
    static IMTLTexture? Decode(IMTLDevice device, IMTLCommandQueue queue, byte[] bytes)
    {
        if (bytes.Length == 0) return null;
        using var data = NSData.FromArray(bytes);
        using var ui = UIImage.LoadFromData(data);
        var cg = ui?.CGImage;
        if (cg == null) return null;
        int w = (int)cg.Width, h = (int)cg.Height;
        float k = Math.Min(1f, 2048f / Math.Max(w, h));
        w = Math.Max(1, (int)(w * k)); h = Math.Max(1, (int)(h * k));
        var img = new Image(w, h);
        using (var cs = CGColorSpace.CreateDeviceRGB())
        using (var ctx = new CGBitmapContext(img.Rgba, w, h, 8, w * 4, cs, CGImageAlphaInfo.PremultipliedLast))
            ctx.DrawImage(new CGRect(0, 0, w, h), cg);
        return TextureLoader.Create(device, queue, img, srgb: true);
    }
}
