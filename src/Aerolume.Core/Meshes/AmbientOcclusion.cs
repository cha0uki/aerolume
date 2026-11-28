using System.Numerics;

namespace Aerolume.Core.Meshes;

/// <summary>
/// Bakes per-vertex ambient occlusion for a static model (an imported flight deck): the geometry is voxelised,
/// then each vertex casts a fan of short rays over its hemisphere. The result darkens corners, gaps between
/// panels, the area under the glareshield and around knobs — the soft contact shading that makes an interior read.
/// </summary>
public static class AmbientOcclusion
{
    /// <summary>Computes AO (0 = fully occluded … 1 = open) for every vertex of every mesh.</summary>
    public static float[][] Bake(IReadOnlyList<MeshData> meshes, Vector3 viewPoint, int resolution = 160, int rays = 14, float reachFraction = 0.035f, Action<float>? progress = null)
    {
        // ---- bounds and grid
        var mn = new Vector3(float.MaxValue); var mx = new Vector3(float.MinValue);
        foreach (var m in meshes) foreach (var v in m.Vertices) { mn = Vector3.Min(mn, v.Position); mx = Vector3.Max(mx, v.Position); }
        var size = mx - mn;
        float extent = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        if (!(extent > 0)) return meshes.Select(m => Enumerable.Repeat(1f, m.Vertices.Count).ToArray()).ToArray();
        float cell = extent / resolution;
        int nx = Math.Max(1, (int)(size.X / cell) + 2), ny = Math.Max(1, (int)(size.Y / cell) + 2), nz = Math.Max(1, (int)(size.Z / cell) + 2);
        var grid = new bool[nx * ny * nz];
        int Idx(Vector3 p)
        {
            int x = (int)((p.X - mn.X) / cell), y = (int)((p.Y - mn.Y) / cell), z = (int)((p.Z - mn.Z) / cell);
            if ((uint)x >= nx || (uint)y >= ny || (uint)z >= nz) return -1;
            return (z * ny + y) * nx + x;
        }

        // ---- voxelise: sample each triangle densely enough to leave no holes
        foreach (var m in meshes)
        {
            var v = m.Vertices; var ix = m.Indices;
            for (int t = 0; t + 2 < ix.Count; t += 3)
            {
                var a = v[(int)ix[t]].Position; var b = v[(int)ix[t + 1]].Position; var c = v[(int)ix[t + 2]].Position;
                float longest = MathF.Max(Vector3.Distance(a, b), MathF.Max(Vector3.Distance(b, c), Vector3.Distance(c, a)));
                int n = Math.Clamp((int)MathF.Ceiling(longest / (cell * 0.7f)), 1, 256);
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n - i; j++)
                    {
                        float u = i / (float)n, w = j / (float)n;
                        int k = Idx(a + (b - a) * u + (c - a) * w);
                        if (k >= 0) grid[k] = true;
                    }
            }
        }

        // ---- hemisphere ray set (cosine-weighted spiral, z = up in the local frame)
        var dirs = new Vector3[rays];
        float golden = MathF.PI * (3 - MathF.Sqrt(5));
        for (int i = 0; i < rays; i++)
        {
            float r = MathF.Sqrt((i + 0.5f) / rays);
            float phi = i * golden;
            dirs[i] = new Vector3(r * MathF.Cos(phi), r * MathF.Sin(phi), MathF.Sqrt(MathF.Max(0, 1 - r * r)));
        }
        float reach = extent * reachFraction;
        int steps = Math.Max(3, (int)(reach / cell));

        // ---- per-vertex visibility
        int total = meshes.Sum(m => m.Vertices.Count), done = 0;
        var result = new float[meshes.Count][];
        for (int mi = 0; mi < meshes.Count; mi++)
        {
            var verts = meshes[mi].Vertices;
            var ao = new float[verts.Count];
            for (int vi = 0; vi < verts.Count; vi++)
            {
                var p = verts[vi].Position;
                var n = verts[vi].Normal;
                if (n.LengthSquared() < 1e-8f) { ao[vi] = 1; continue; }
                n = Vector3.Normalize(n);
                // the visible face is the one turned toward the crew's eye point
                if (Vector3.Dot(n, viewPoint - p) < 0) { n = -n; }
                var t1 = Vector3.Normalize(MathF.Abs(n.Y) < 0.9f ? Vector3.Cross(n, Vector3.UnitY) : Vector3.Cross(n, Vector3.UnitX));
                var t2 = Vector3.Cross(n, t1);
                var start = p + n * (cell * 1.5f);
                float open = 0;
                foreach (var d0 in dirs)
                {
                    var d = Vector3.Normalize(t1 * d0.X + t2 * d0.Y + n * d0.Z);
                    float hit = 1;
                    for (int s = 1; s <= steps; s++)
                    {
                        int k = Idx(start + d * (s * cell));
                        if (k >= 0 && grid[k]) { hit = (s - 1) / (float)steps; break; }
                    }
                    open += hit;
                }
                float best = open / rays;
                ao[vi] = best;
                if ((++done & 0xFFFF) == 0) progress?.Invoke(done / (float)total);
            }
            result[mi] = ao;
        }
        return result;
    }

    /// <summary>
    /// Stores the baked AO in the vertex colour's alpha; the lit shader uses it to darken indirect light
    /// (and a little of the direct sun), so shadows and occlusion don't double up.
    /// </summary>
    public static void Apply(IReadOnlyList<MeshData> meshes, float[][] ao)
    {
        for (int mi = 0; mi < meshes.Count; mi++)
        {
            var v = meshes[mi].Vertices;
            for (int i = 0; i < v.Count && i < ao[mi].Length; i++)
            {
                var x = v[i];
                x.Color = new Vector4(x.Color.X, x.Color.Y, x.Color.Z, ao[mi][i]);
                v[i] = x;
            }
        }
    }

    /// <summary>
    /// Untextured near-black shell parts (posts, glareshield, consoles) are lifted to a neutral, slightly cool Boeing grey so the flight
    /// deck reads like real cockpit lining under daylight. Vertex colours are stored as sqrt(linear).
    /// </summary>
    public static void LiftDarkMaterials(IReadOnlyList<MeshData> meshes)
    {
        var floor = new Vector3(MathF.Sqrt(0.046f), MathF.Sqrt(0.050f), MathF.Sqrt(0.056f));   // Boeing grey, slightly cool
        foreach (var m in meshes)
        {
            if (m.ExternalImage >= 0) continue;
            var v = m.Vertices;
            for (int i = 0; i < v.Count; i++)
            {
                var x = v[i];
                x.Color = new Vector4(MathF.Max(x.Color.X, floor.X), MathF.Max(x.Color.Y, floor.Y), MathF.Max(x.Color.Z, floor.Z), x.Color.W);
                v[i] = x;
            }
        }
    }

    // ---- cache (one float per vertex, plus the vertex count as a check)
    public static void Save(string path, float[][] ao)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write(ao.Length);
        foreach (var a in ao) { w.Write(a.Length); foreach (var f in a) w.Write((byte)Math.Clamp((int)(f * 255), 0, 255)); }
    }

    public static float[][]? Load(string path, IReadOnlyList<MeshData> meshes)
    {
        try
        {
            using var r = new BinaryReader(File.OpenRead(path));
            int n = r.ReadInt32();
            if (n != meshes.Count) return null;
            var res = new float[n][];
            for (int i = 0; i < n; i++)
            {
                int len = r.ReadInt32();
                if (len != meshes[i].Vertices.Count) return null;
                var b = r.ReadBytes(len);
                res[i] = b.Select(x => x / 255f).ToArray();
            }
            return res;
        }
        catch { return null; }
    }
}
