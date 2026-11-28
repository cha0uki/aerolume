using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Aerolume.Core.Meshes;

/// <summary>A loaded glTF scene: meshes merged per material, with encoded images (decoded by the platform layer).</summary>
public sealed class GltfScene
{
    public readonly List<MeshData> Meshes = new();
    public readonly List<byte[]> Images = new();          // raw JPEG/PNG bytes
    public readonly List<string> ImageNames = new();      // file name (or "") for each image
    public Vector3 BoundsMin = new(float.MaxValue), BoundsMax = new(float.MinValue);
    public int TriangleCount;
}

/// <summary>
/// Minimal glTF 2.0 reader (.gltf + .bin + image files, or .glb): node hierarchy with TRS/matrix transforms,
/// POSITION/NORMAL/TEXCOORD_0, 8/16/32-bit indices, baseColorFactor/baseColorTexture, alpha and transmission flags.
/// </summary>
public static class GltfLoader
{
    public static GltfScene Load(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        JsonElement root;
        byte[]? glbBin = null;
        string dir = Path.GetDirectoryName(path) ?? ".";
        if (file.Length > 12 && BitConverter.ToUInt32(file, 0) == 0x46546C67)          // "glTF" binary container
        {
            int jsonLen = BitConverter.ToInt32(file, 12);
            root = JsonDocument.Parse(new ReadOnlyMemory<byte>(file, 20, jsonLen)).RootElement;
            int off = 20 + jsonLen;
            if (off + 8 <= file.Length)
            {
                int binLen = BitConverter.ToInt32(file, off);
                glbBin = new byte[binLen];
                Buffer.BlockCopy(file, off + 8, glbBin, 0, binLen);
            }
        }
        else root = JsonDocument.Parse(file).RootElement;

        // Buffers
        var buffers = new List<byte[]>();
        if (root.TryGetProperty("buffers", out var bufs))
            foreach (var b in bufs.EnumerateArray())
            {
                if (b.TryGetProperty("uri", out var uri)) buffers.Add(ReadUri(uri.GetString()!, dir));
                else buffers.Add(glbBin ?? Array.Empty<byte>());
            }

        var views = root.GetProperty("bufferViews").EnumerateArray().ToArray();
        var accessors = root.GetProperty("accessors").EnumerateArray().ToArray();
        var scene = new GltfScene();

        // Images (kept encoded)
        var imageIndexForTexture = new List<int>();
        if (root.TryGetProperty("images", out var imgs))
            foreach (var im in imgs.EnumerateArray())
            {
                scene.ImageNames.Add(im.TryGetProperty("uri", out var un) && !un.GetString()!.StartsWith("data:") ? Path.GetFileName(Uri.UnescapeDataString(un.GetString()!))
                                     : im.TryGetProperty("name", out var nm) ? nm.GetString() ?? "" : "");
                if (im.TryGetProperty("uri", out var u)) scene.Images.Add(ReadUri(u.GetString()!, dir));
                else if (im.TryGetProperty("bufferView", out var bv)) scene.Images.Add(Slice(buffers, views[bv.GetInt32()], 0, -1));
                else scene.Images.Add(Array.Empty<byte>());
            }
        if (root.TryGetProperty("textures", out var texs))
            foreach (var t in texs.EnumerateArray())
                imageIndexForTexture.Add(t.TryGetProperty("source", out var src) ? src.GetInt32() : -1);

        // Materials → one merged MeshData each
        var materials = root.TryGetProperty("materials", out var mats) ? mats.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
        var merged = new Dictionary<int, MeshData>();
        MeshData MeshFor(int material)
        {
            if (merged.TryGetValue(material, out var md)) return md;
            md = new MeshData($"gltf-mat-{material}") { Specular = 0.25f, Shininess = 32 };
            if (material >= 0 && material < materials.Length)
            {
                var mat = materials[material];
                if (mat.TryGetProperty("pbrMetallicRoughness", out var pbr))
                {
                    if (pbr.TryGetProperty("baseColorFactor", out var bcf))
                    {
                        var f = bcf.EnumerateArray().Select(e => e.GetSingle()).ToArray();
                        md.BaseColor = new Vector4(f[0], f[1], f[2], f.Length > 3 ? f[3] : 1);
                    }
                    if (pbr.TryGetProperty("baseColorTexture", out var bct) && bct.TryGetProperty("index", out var ti))
                    {
                        int tex = ti.GetInt32();
                        md.ExternalImage = tex < imageIndexForTexture.Count ? imageIndexForTexture[tex] : -1;
                    }
                    if (pbr.TryGetProperty("roughnessFactor", out var rf)) md.Shininess = MathF.Pow(2, (1 - rf.GetSingle()) * 7);
                }
                if (mat.TryGetProperty("alphaMode", out var am) && am.GetString() == "BLEND") md.Transparent = true;
                if (mat.TryGetProperty("extensions", out var ext) && ext.TryGetProperty("KHR_materials_transmission", out _)) md.Transparent = true;
                if (mat.TryGetProperty("emissiveFactor", out var ef))
                {
                    var e = ef.EnumerateArray().Select(x => x.GetSingle()).ToArray();
                    md.Emissive = new Vector3(e[0], e[1], e[2]);
                }
            }
            merged[material] = md;
            return md;
        }

        var nodes = root.GetProperty("nodes").EnumerateArray().ToArray();
        var meshes = root.GetProperty("meshes").EnumerateArray().ToArray();
        int sceneIndex = root.TryGetProperty("scene", out var si) ? si.GetInt32() : 0;
        var rootNodes = root.GetProperty("scenes")[sceneIndex].GetProperty("nodes").EnumerateArray().Select(e => e.GetInt32());

        void Visit(int ni, Matrix4x4 parent)
        {
            var n = nodes[ni];
            var local = NodeMatrix(n);
            var world = local * parent;                 // row-vector convention: v * local * parent
            if (n.TryGetProperty("mesh", out var mi))
            {
                Matrix4x4.Invert(world, out var inv);
                var normalM = Matrix4x4.Transpose(inv);
                foreach (var prim in meshes[mi.GetInt32()].GetProperty("primitives").EnumerateArray())
                {
                    if (prim.TryGetProperty("mode", out var mode) && mode.GetInt32() != 4) continue;   // triangles only
                    var attrs = prim.GetProperty("attributes");
                    if (!attrs.TryGetProperty("POSITION", out var pa)) continue;
                    var pos = ReadFloats(buffers, views, accessors[pa.GetInt32()], out int count, out int comps);
                    float[]? nrm = attrs.TryGetProperty("NORMAL", out var na) ? ReadFloats(buffers, views, accessors[na.GetInt32()], out _, out _) : null;
                    float[]? uv = attrs.TryGetProperty("TEXCOORD_0", out var ta) ? ReadFloats(buffers, views, accessors[ta.GetInt32()], out _, out _) : null;
                    int material = prim.TryGetProperty("material", out var pm) ? pm.GetInt32() : -1;
                    var md = MeshFor(material);
                    uint baseV = (uint)md.Vertices.Count;
                    var color = new Vector4(MathF.Sqrt(md.BaseColor.X), MathF.Sqrt(md.BaseColor.Y), MathF.Sqrt(md.BaseColor.Z), md.BaseColor.W);
                    for (int i = 0; i < count; i++)
                    {
                        var p = Vector3.Transform(new Vector3(pos[i * comps], pos[i * comps + 1], pos[i * comps + 2]), world);
                        var nn = nrm != null ? Vector3.Normalize(Vector3.TransformNormal(new Vector3(nrm[i * 3], nrm[i * 3 + 1], nrm[i * 3 + 2]), normalM)) : Vector3.UnitY;
                        var t = uv != null ? new Vector2(uv[i * 2], uv[i * 2 + 1]) : Vector2.Zero;
                        md.Add(p, nn, t, color);
                        scene.BoundsMin = Vector3.Min(scene.BoundsMin, p);
                        scene.BoundsMax = Vector3.Max(scene.BoundsMax, p);
                    }
                    if (prim.TryGetProperty("indices", out var ia))
                    {
                        var idx = ReadIndices(buffers, views, accessors[ia.GetInt32()]);
                        foreach (var i in idx) md.Indices.Add(baseV + i);
                        scene.TriangleCount += idx.Length / 3;
                    }
                    else
                    {
                        for (uint i = 0; i < count; i++) md.Indices.Add(baseV + i);
                        scene.TriangleCount += count / 3;
                    }
                    if (nrm == null) md.RecalculateNormals((int)baseV);
                }
            }
            if (n.TryGetProperty("children", out var ch))
                foreach (var c in ch.EnumerateArray()) Visit(c.GetInt32(), world);
        }
        foreach (var r in rootNodes) Visit(r, Matrix4x4.Identity);

        foreach (var (mat, md) in merged.OrderBy(kv => kv.Key))
        {
            if (md.Vertices.Count == 0) continue;
            md.Texture = md.ExternalImage >= 0 ? TextureId.External : TextureId.None;
            scene.Meshes.Add(md);
        }
        return scene;
    }

    static Matrix4x4 NodeMatrix(JsonElement n)
    {
        if (n.TryGetProperty("matrix", out var m))
        {
            var a = m.EnumerateArray().Select(e => e.GetSingle()).ToArray();
            // glTF matrices are column-major for column vectors == row-major for row vectors
            return new Matrix4x4(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10], a[11], a[12], a[13], a[14], a[15]);
        }
        var s = n.TryGetProperty("scale", out var sc) ? Vec3(sc) : Vector3.One;
        var r = Quaternion.Identity;
        if (n.TryGetProperty("rotation", out var ro)) { var q = ro.EnumerateArray().Select(e => e.GetSingle()).ToArray(); r = new Quaternion(q[0], q[1], q[2], q[3]); }
        var t = n.TryGetProperty("translation", out var tr) ? Vec3(tr) : Vector3.Zero;
        return Matrix4x4.CreateScale(s) * Matrix4x4.CreateFromQuaternion(r) * Matrix4x4.CreateTranslation(t);
    }

    static Vector3 Vec3(JsonElement e) { var a = e.EnumerateArray().Select(x => x.GetSingle()).ToArray(); return new Vector3(a[0], a[1], a[2]); }

    static byte[] ReadUri(string uri, string dir)
    {
        if (uri.StartsWith("data:", StringComparison.Ordinal))
            return Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]);
        var full = Path.GetFullPath(Path.Combine(dir, Uri.UnescapeDataString(uri)));
        // Stay inside the model folder.
        if (!full.StartsWith(Path.GetFullPath(dir), StringComparison.Ordinal)) return Array.Empty<byte>();
        return File.Exists(full) ? File.ReadAllBytes(full) : Array.Empty<byte>();
    }

    static byte[] Slice(List<byte[]> buffers, JsonElement view, int extraOffset, int length)
    {
        var buf = buffers[view.GetProperty("buffer").GetInt32()];
        int off = (view.TryGetProperty("byteOffset", out var bo) ? bo.GetInt32() : 0) + extraOffset;
        int len = length >= 0 ? length : view.GetProperty("byteLength").GetInt32();
        var outp = new byte[len];
        Buffer.BlockCopy(buf, off, outp, 0, len);
        return outp;
    }

    static int Components(string type) => type switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => 1 };

    static float[] ReadFloats(List<byte[]> buffers, JsonElement[] views, JsonElement acc, out int count, out int comps)
    {
        count = acc.GetProperty("count").GetInt32();
        comps = Components(acc.GetProperty("type").GetString()!);
        var result = new float[count * comps];
        if (!acc.TryGetProperty("bufferView", out var bvi)) return result;
        var view = views[bvi.GetInt32()];
        var buf = buffers[view.GetProperty("buffer").GetInt32()];
        int ctype = acc.GetProperty("componentType").GetInt32();
        int csize = ctype switch { 5126 => 4, 5125 => 4, 5123 => 2, 5122 => 2, _ => 1 };
        bool normalized = acc.TryGetProperty("normalized", out var nz) && nz.GetBoolean();
        int baseOff = (view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
        int stride = view.TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : comps * csize;
        for (int i = 0; i < count; i++)
            for (int c = 0; c < comps; c++)
            {
                int o = baseOff + i * stride + c * csize;
                float v = ctype switch
                {
                    5126 => BitConverter.ToSingle(buf, o),
                    5123 => normalized ? BitConverter.ToUInt16(buf, o) / 65535f : BitConverter.ToUInt16(buf, o),
                    5122 => normalized ? MathF.Max(BitConverter.ToInt16(buf, o) / 32767f, -1) : BitConverter.ToInt16(buf, o),
                    5121 => normalized ? buf[o] / 255f : buf[o],
                    5120 => normalized ? MathF.Max((sbyte)buf[o] / 127f, -1) : (sbyte)buf[o],
                    _ => BitConverter.ToUInt32(buf, o),
                };
                result[i * comps + c] = v;
            }
        return result;
    }

    static uint[] ReadIndices(List<byte[]> buffers, JsonElement[] views, JsonElement acc)
    {
        int count = acc.GetProperty("count").GetInt32();
        var view = views[acc.GetProperty("bufferView").GetInt32()];
        var buf = buffers[view.GetProperty("buffer").GetInt32()];
        int ctype = acc.GetProperty("componentType").GetInt32();
        int off = (view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
        var r = new uint[count];
        for (int i = 0; i < count; i++)
            r[i] = ctype switch
            {
                5125 => BitConverter.ToUInt32(buf, off + i * 4),
                5123 => BitConverter.ToUInt16(buf, off + i * 2),
                _ => buf[off + i],
            };
        return r;
    }
}
