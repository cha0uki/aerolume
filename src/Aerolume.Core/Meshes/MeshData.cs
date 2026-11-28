using System.Numerics;
using System.Runtime.InteropServices;

namespace Aerolume.Core.Meshes;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct Vertex
{
    public Vector3 Position;
    public Vector3 Normal;
    public Vector2 UV;
    public Vector4 Color;
    public Vertex(Vector3 p, Vector3 n, Vector2 uv, Vector4 c) { Position = p; Normal = n; UV = uv; Color = c; }
    public const int Stride = 48;
}

public enum TextureId { None = 0, Asphalt = 1, Grass = 2, Livery = 3, Concrete = 4, External = 5 }

/// <summary>CPU-side triangle mesh. Renderers upload Vertices/Indices as-is.</summary>
public sealed class MeshData
{
    public readonly List<Vertex> Vertices = new();
    public readonly List<uint> Indices = new();
    public TextureId Texture = TextureId.None;
    public float Specular = 0.15f;
    public float Shininess = 24;
    public Vector3 Emissive = Vector3.Zero;
    public bool CastsShadow;
    public bool Decal;                 // drawn with depth bias over coplanar ground
    public Vector4 BaseColor = Vector4.One;   // imported models: linear base colour factor
    public int ExternalImage = -1;            // imported models: index into the scene's image list
    public bool Transparent;                  // imported glass / blended materials (not drawn yet)
    public string Name = "";
    public int Display = -1;                  // live cockpit display shown on this mesh (DisplayId), or -1

    public MeshData(string name = "") => Name = name;

    public uint Add(Vector3 p, Vector3 n, Vector2 uv, Vector4 c)
    {
        Vertices.Add(new Vertex(p, n, uv, c));
        return (uint)(Vertices.Count - 1);
    }

    public void Tri(uint a, uint b, uint c) { Indices.Add(a); Indices.Add(b); Indices.Add(c); }
    public void Quad(uint a, uint b, uint c, uint d) { Tri(a, b, c); Tri(a, c, d); }

    /// <summary>Flat quad on the ground (y up) from four corners given counter-clockwise seen from above.</summary>
    public void GroundQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector4 color, float uvScale = 0)
    {
        Vector2 Uv(Vector3 p) => uvScale > 0 ? new Vector2(p.X, p.Z) / uvScale : Vector2.Zero;
        uint a = Add(p0, Vector3.UnitY, Uv(p0), color), b = Add(p1, Vector3.UnitY, Uv(p1), color);
        uint c = Add(p2, Vector3.UnitY, Uv(p2), color), d = Add(p3, Vector3.UnitY, Uv(p3), color);
        Quad(a, b, c, d);
    }

    /// <summary>Axis-aligned ground rectangle centred at (cx, cz), rotated by headingRad about +y.</summary>
    public void GroundRect(float cx, float cz, float width, float length, float y, Vector4 color, float headingRad = 0, float uvScale = 0)
    {
        var rot = Matrix3x2.CreateRotation(-headingRad);
        Vector3 P(float x, float z)
        {
            var r = Vector2.Transform(new Vector2(x, z), rot);
            return new Vector3(cx + r.X, y, cz + r.Y);
        }
        float hw = width / 2, hl = length / 2;
        // CCW seen from above (+y): with z pointing south, go (-x,+z) → (+x,+z) → (+x,-z) → (-x,-z)
        GroundQuad(P(-hw, hl), P(hw, hl), P(hw, -hl), P(-hw, -hl), color, uvScale);
    }

    public void Box(Vector3 center, Vector3 size, Vector4 color, Quaternion? rotation = null)
    {
        var q = rotation ?? Quaternion.Identity;
        var h = size / 2;
        Vector3[] n = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
        foreach (var f in n)
        {
            var u = MathF.Abs(f.Y) > 0.5f ? Vector3.UnitX : Vector3.UnitY;
            var v = Vector3.Cross(f, u);
            var c0 = f * h;
            var du = u * h; var dv = v * h;
            Vector3 W(Vector3 p) => center + Vector3.Transform(p, q);
            var nn = Vector3.Transform(f, q);
            uint a = Add(W(c0 - du - dv), nn, Vector2.Zero, color), b = Add(W(c0 + du - dv), nn, Vector2.Zero, color);
            uint c = Add(W(c0 + du + dv), nn, Vector2.Zero, color), d = Add(W(c0 - du + dv), nn, Vector2.Zero, color);
            Quad(a, b, c, d);
        }
    }

    /// <summary>Surface of revolution around an axis. Profile is (axial position, radius) pairs.</summary>
    public void Lathe(Vector3 origin, Quaternion axisRot, IReadOnlyList<Vector2> profile, int segments, Func<int, float, Vector4> color, bool capStart = false)
    {
        int rows = profile.Count;
        uint baseIndex = (uint)Vertices.Count;
        for (int i = 0; i < rows; i++)
        {
            var p = profile[i];
            var prev = profile[Math.Max(i - 1, 0)]; var next = profile[Math.Min(i + 1, rows - 1)];
            float dz = next.X - prev.X, dr = next.Y - prev.Y;
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * MathF.Tau;
                var radial = new Vector3(MathF.Cos(a), MathF.Sin(a), 0);
                var local = radial * p.Y + new Vector3(0, 0, p.X);
                var nLocal = Vector3.Normalize(radial * dz - new Vector3(0, 0, dr) + new Vector3(0, 0, 1e-5f));
                Add(origin + Vector3.Transform(local, axisRot), Vector3.Transform(nLocal, axisRot), new Vector2(s / (float)segments, i / (float)(rows - 1)), color(i, a));
            }
        }
        uint stride = (uint)(segments + 1);
        for (int i = 0; i < rows - 1; i++)
            for (int s = 0; s < segments; s++)
            {
                uint a = baseIndex + (uint)i * stride + (uint)s;
                Quad(a, a + 1, a + stride + 1, a + stride);
            }
        if (capStart)
        {
            var p0 = profile[0];
            var n = Vector3.Transform(-Vector3.UnitZ, axisRot);
            uint centre = Add(origin + Vector3.Transform(new Vector3(0, 0, p0.X), axisRot), n, Vector2.Zero, color(0, 0));
            for (int s = 0; s < segments; s++)
            {
                float a0 = s / (float)segments * MathF.Tau, a1 = (s + 1) / (float)segments * MathF.Tau;
                uint v0 = Add(origin + Vector3.Transform(new Vector3(MathF.Cos(a0) * p0.Y, MathF.Sin(a0) * p0.Y, p0.X), axisRot), n, Vector2.Zero, color(0, a0));
                uint v1 = Add(origin + Vector3.Transform(new Vector3(MathF.Cos(a1) * p0.Y, MathF.Sin(a1) * p0.Y, p0.X), axisRot), n, Vector2.Zero, color(0, a1));
                Tri(centre, v1, v0);
            }
        }
    }

    public void Cylinder(Vector3 a, Vector3 b, float radius, int segments, Vector4 color)
    {
        var axis = b - a; float len = axis.Length();
        var dir = axis / len;
        var rot = RotationFromTo(Vector3.UnitZ, dir);
        Lathe(a, rot, new[] { new Vector2(0, radius), new Vector2(len, radius) }, segments, (_, _) => color, capStart: true);
    }

    public static Quaternion RotationFromTo(Vector3 from, Vector3 to)
    {
        float d = Vector3.Dot(from, to);
        if (d > 0.99999f) return Quaternion.Identity;
        if (d < -0.99999f)
        {
            var axis = Vector3.Cross(Vector3.UnitX, from);
            if (axis.LengthSquared() < 1e-6f) axis = Vector3.Cross(Vector3.UnitY, from);
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.PI);
        }
        var c = Vector3.Cross(from, to);
        return Quaternion.Normalize(new Quaternion(c.X, c.Y, c.Z, 1 + d));
    }

    /// <summary>Recompute smooth normals from triangles (area weighted).</summary>
    public void RecalculateNormals(int fromVertex = 0)
    {
        var acc = new Vector3[Vertices.Count];
        for (int i = 0; i < Indices.Count; i += 3)
        {
            int a = (int)Indices[i], b = (int)Indices[i + 1], c = (int)Indices[i + 2];
            if (a < fromVertex) continue;
            var n = Vector3.Cross(Vertices[b].Position - Vertices[a].Position, Vertices[c].Position - Vertices[a].Position);
            acc[a] += n; acc[b] += n; acc[c] += n;
        }
        for (int i = fromVertex; i < Vertices.Count; i++)
        {
            var v = Vertices[i];
            if (acc[i].LengthSquared() > 1e-12f) v.Normal = Vector3.Normalize(acc[i]);
            Vertices[i] = v;
        }
    }
}

/// <summary>Simple RGBA8 image for procedural textures.</summary>
public sealed class Image
{
    public readonly int Width, Height;
    public readonly byte[] Rgba;
    public Image(int w, int h) { Width = w; Height = h; Rgba = new byte[w * h * 4]; }

    public void Set(int x, int y, Vector4 c)
    {
        if ((uint)x >= Width || (uint)y >= Height) return;
        int i = (y * Width + x) * 4;
        Rgba[i] = (byte)(Math.Clamp(c.X, 0, 1) * 255); Rgba[i + 1] = (byte)(Math.Clamp(c.Y, 0, 1) * 255);
        Rgba[i + 2] = (byte)(Math.Clamp(c.Z, 0, 1) * 255); Rgba[i + 3] = (byte)(Math.Clamp(c.W, 0, 1) * 255);
    }

    public void FillRect(float x0, float y0, float x1, float y1, Vector4 c)
    {
        for (int y = Math.Max(0, (int)y0); y < Math.Min(Height, (int)MathF.Ceiling(y1)); y++)
            for (int x = Math.Max(0, (int)x0); x < Math.Min(Width, (int)MathF.Ceiling(x1)); x++) Set(x, y, c);
    }

    public void FillEllipse(float cx, float cy, float rx, float ry, Vector4 c)
    {
        for (int y = (int)(cy - ry); y <= (int)(cy + ry); y++)
            for (int x = (int)(cx - rx); x <= (int)(cx + rx); x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy <= 1) Set(x, y, c);
            }
    }

    public static Image Noise(int size, Vector4 a, Vector4 b, float scale, int seed)
    {
        var img = new Image(size, size);
        var rng = new Random(seed);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // tileable value noise from the terrain fbm plus fine grain
                float u = x / (float)size, v = y / (float)size;
                float n = 0.6f * TileNoise(u, v, scale) + 0.4f * (float)rng.NextDouble();
                img.Set(x, y, Vector4.Lerp(a, b, n));
            }
        return img;
    }

    static float TileNoise(float u, float v, float scale)
    {
        // blend four offsets to make the pattern wrap seamlessly
        float s = scale;
        float n00 = Sim.Terrain.Fbm(u * s, v * s), n10 = Sim.Terrain.Fbm((u - 1) * s, v * s);
        float n01 = Sim.Terrain.Fbm(u * s, (v - 1) * s), n11 = Sim.Terrain.Fbm((u - 1) * s, (v - 1) * s);
        return Sim.M.Lerp(Sim.M.Lerp(n00, n10, u), Sim.M.Lerp(n01, n11, u), v);
    }
}
