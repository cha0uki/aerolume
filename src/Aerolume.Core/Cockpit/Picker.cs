using System.Numerics;
using Aerolume.Core.Meshes;

namespace Aerolume.Core.Cockpit;

public readonly record struct PickHit(float Distance, int Mesh, Vector2 Uv);

/// <summary>Ray picking against imported meshes (model space), with per-mesh bounding boxes to skip most triangles.</summary>
public sealed class Picker
{
    readonly IReadOnlyList<MeshData> meshes;
    readonly (Vector3 min, Vector3 max)[] bounds;

    public Picker(IReadOnlyList<MeshData> meshes)
    {
        this.meshes = meshes;
        bounds = meshes.Select(m =>
        {
            var mn = new Vector3(float.MaxValue); var mx = new Vector3(float.MinValue);
            foreach (var v in m.Vertices) { mn = Vector3.Min(mn, v.Position); mx = Vector3.Max(mx, v.Position); }
            return (mn, mx);
        }).ToArray();
    }

    /// <summary>All hits along the ray, nearest first.</summary>
    public List<PickHit> Cast(Vector3 origin, Vector3 dir, float maxDistance = float.MaxValue)
    {
        dir = Vector3.Normalize(dir);
        var hits = new List<PickHit>();
        for (int mi = 0; mi < meshes.Count; mi++)
        {
            if (!RayBox(origin, dir, bounds[mi].min, bounds[mi].max, maxDistance)) continue;
            var v = meshes[mi].Vertices; var idx = meshes[mi].Indices;
            for (int t = 0; t + 2 < idx.Count; t += 3)
            {
                var a = v[(int)idx[t]]; var b = v[(int)idx[t + 1]]; var c = v[(int)idx[t + 2]];
                if (Intersect(origin, dir, a.Position, b.Position, c.Position, out float d, out float u, out float w) && d < maxDistance)
                    hits.Add(new PickHit(d, mi, a.UV * (1 - u - w) + b.UV * u + c.UV * w));
            }
        }
        hits.Sort((x, y) => x.Distance.CompareTo(y.Distance));
        return hits;
    }

    static bool RayBox(Vector3 o, Vector3 d, Vector3 mn, Vector3 mx, float maxD)
    {
        float t0 = 0, t1 = maxD;
        for (int i = 0; i < 3; i++)
        {
            float oi = i == 0 ? o.X : i == 1 ? o.Y : o.Z, di = i == 0 ? d.X : i == 1 ? d.Y : d.Z;
            float lo = i == 0 ? mn.X : i == 1 ? mn.Y : mn.Z, hi = i == 0 ? mx.X : i == 1 ? mx.Y : mx.Z;
            if (MathF.Abs(di) < 1e-9f) { if (oi < lo || oi > hi) return false; continue; }
            float a = (lo - oi) / di, b = (hi - oi) / di;
            if (a > b) (a, b) = (b, a);
            t0 = MathF.Max(t0, a); t1 = MathF.Min(t1, b);
            if (t0 > t1) return false;
        }
        return true;
    }

    // Möller–Trumbore, both faces
    static bool Intersect(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t, out float u, out float v)
    {
        t = u = v = 0;
        var e1 = b - a; var e2 = c - a;
        var p = Vector3.Cross(d, e2);
        float det = Vector3.Dot(e1, p);
        if (MathF.Abs(det) < 1e-12f) return false;
        float inv = 1 / det;
        var s = o - a;
        u = Vector3.Dot(s, p) * inv; if (u < 0 || u > 1) return false;
        var q = Vector3.Cross(s, e1);
        v = Vector3.Dot(d, q) * inv; if (v < 0 || u + v > 1) return false;
        t = Vector3.Dot(e2, q) * inv;
        return t > 1e-4f;
    }

    /// <summary>
    /// Finds the control under a ray: the nearest hit that maps to a control, if it lies within
    /// <paramref name="depthWindow"/> of the first surface hit (so knobs standing proud of a panel still find it).
    /// </summary>
    public (PanelControl control, Vector2 local)? FindControl(Vector3 origin, Vector3 dir, Func<int, string?> imageOfMesh, float depthWindow)
    {
        var hits = Cast(origin, dir);
        if (hits.Count == 0) return null;
        float first = hits[0].Distance;
        foreach (var h in hits)
        {
            if (h.Distance - first > depthWindow) break;
            var image = imageOfMesh(h.Mesh);
            if (image == null) continue;
            var c = PanelControls.At(image, h.Uv);
            if (c != null)
            {
                var uv = new Vector2(h.Uv.X - MathF.Floor(h.Uv.X), h.Uv.Y - MathF.Floor(h.Uv.Y));
                return (c, c.Local(uv));
            }
        }
        return null;
    }
}
