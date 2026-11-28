using System.Numerics;
using Aerolume.Core.Sim;

namespace Aerolume.Core.Meshes;

/// <summary>
/// Procedural 737-800 from published proportions (our own geometry and livery): 39.5 m fuselage with the
/// pointed 707-family nose and eyebrow windows, 35.8 m wing with blended winglets, CFM56 nacelles with the
/// flattened lower lip mounted close under the wing, long dorsal fillet and short gear.
/// </summary>
public static class Boeing737Builder
{
    public const float NoseZ = -18.6f, TailZ = 20.9f, R = 1.88f, H = 2.0f;
    const float NoseEnd = -12.6f, CabinEnd = 7.6f;

    static readonly Vector4 White = new(0.96f, 0.965f, 0.97f, 1);
    static readonly Vector4 Belly = new(0.80f, 0.82f, 0.85f, 1);
    static readonly Vector4 Navy = new(0.05f, 0.13f, 0.32f, 1);
    static readonly Vector4 Teal = new(0.12f, 0.66f, 0.76f, 1);
    static readonly Vector4 Metal = new(0.62f, 0.64f, 0.67f, 1);
    static readonly Vector4 DarkMetal = new(0.30f, 0.31f, 0.33f, 1);
    static readonly Vector4 Dark = new(0.06f, 0.065f, 0.075f, 1);
    static readonly Vector4 Tyre = new(0.045f, 0.045f, 0.05f, 1);
    static readonly Vector4 WingGrey = new(0.79f, 0.81f, 0.84f, 1);

    /// <summary>Captain eye point; keep in sync with AircraftDefinition.CockpitEye.</summary>
    public static readonly Vector3 Eye = new(-0.53f, 0.95f, -15.9f);

    public static AircraftModel Build() => new()
    {
        Fuselage = Fuselage(),
        Airframe = Airframe(),
        Gear = Gear(),
        Cockpit = CockpitBuilder.Build(Eye),
        CockpitScreens = CockpitBuilder.Screens(Eye),
        Livery = Livery(),
        WingRootX = 1.9f, WingTipX = 17.2f,
    };

    public static (float w, float h, float yc) Section(float z)
    {
        if (z < NoseEnd)
        {
            float t = (z - NoseZ) / (NoseEnd - NoseZ);
            // pointier than the 787: slower growth near the tip, crown rises toward the windshield
            float s = MathF.Pow(1 - MathF.Pow(1 - t, 1.9f), 0.62f);
            float yc = -0.42f * (1 - t) * (1 - t) - 0.08f * (1 - t);
            return (MathF.Max(R * s, 0.02f), MathF.Max(H * s, 0.02f), yc);
        }
        if (z <= CabinEnd) return (R, H, 0);
        float u = (z - CabinEnd) / (TailZ - CabinEnd);
        float w = R * (1 - 0.88f * MathF.Pow(u, 1.1f));
        float h = H * (1 - 0.80f * MathF.Pow(u, 0.95f));
        float y = 1.05f * MathF.Pow(u, 1.5f);
        return (MathF.Max(w, 0.2f), MathF.Max(h, 0.22f), y);
    }

    static MeshData Fuselage()
    {
        var m = new MeshData("fuselage737") { Texture = TextureId.Livery, Specular = 0.6f, Shininess = 80, CastsShadow = true };
        const int rings = 120, seg = 44;
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            float tt = t < 0.2f ? 0.2f * MathF.Pow(t / 0.2f, 1.7f) : t;
            float z = NoseZ + (TailZ - NoseZ) * tt;
            var (w, h, yc) = Section(z);
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * MathF.Tau;
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                // 737 double-bubble: slightly fuller lower lobe
                float hh = sa < 0 ? h * 1.0f : h * 0.97f;
                float ex = MathF.Sign(ca) * MathF.Pow(MathF.Abs(ca), 0.9f), ey = MathF.Sign(sa) * MathF.Pow(MathF.Abs(sa), 0.92f);
                m.Add(new Vector3(w * ex, yc + hh * ey, z), Vector3.UnitY, new Vector2(tt, s / (float)seg), Vector4.One);
            }
        }
        uint stride = seg + 1;
        for (uint i = 0; i < rings; i++)
            for (uint s = 0; s < seg; s++)
            {
                uint a = i * stride + s;
                m.Quad(a, a + stride, a + stride + 1, a + 1);
            }
        uint tip = m.Add(new Vector3(0, Section(TailZ).yc, TailZ + 0.05f), Vector3.UnitZ, new Vector2(1, 0.5f), Vector4.One);
        uint last = (uint)(rings * stride);
        for (uint s = 0; s < seg; s++) m.Tri(last + s, tip, last + s + 1);
        m.RecalculateNormals();
        return m;
    }

    static float Uz(float z) => (z - NoseZ) / (TailZ - NoseZ);

    static Image Livery()
    {
        const int W = 4096, Hh = 512;
        var img = new Image(W, Hh);
        float V(float deg) => (deg % 360 + 360) % 360 / 360f * Hh;
        img.FillRect(0, 0, W, Hh, White);
        img.FillRect(0, V(212), W, V(328), Belly);
        // Navy lower band with a teal stripe that sweeps up the tail cone.
        for (int x = 0; x < W; x++)
        {
            float z = NoseZ + x / (float)W * (TailZ - NoseZ);
            if (z < -12.2f) continue;
            float k = M.SmoothStep(-4, 19, z);
            float lower = 318 - 6 * k;
            float width = 7 + 44 * k * k;
            for (float d = 0; d < width + 2.4f; d += 0.35f)
            {
                var col = d < width ? Navy : Teal;
                float deg = lower + d;
                img.Set(x, (int)V(deg), col);
                img.Set(x, (int)V(540 - deg), col);
            }
        }
        var glass = new Vector4(0.08f, 0.10f, 0.14f, 1);
        // Cabin windows: 20-inch pitch, small and slightly above the side centreline; overwing exits.
        float[] doors = { -11.6f, 13.8f };
        float[] exits = { 0.9f, 1.75f };
        for (float z = -10.6f; z < 13.1f; z += 0.508f)
        {
            if (exits.Any(e => MathF.Abs(z - e) < 0.2f)) continue;
            float u = Uz(z) * W;
            foreach (float deg in new[] { 18f, 162f }) img.FillEllipse(u, V(deg), 3.8f, 6.6f, glass);
        }
        var line = new Vector4(0.62f, 0.64f, 0.67f, 1);
        foreach (float z in doors)
            foreach (float deg in new[] { 6f, 174f })
            {
                float u = Uz(z) * W, v = V(deg);
                img.FillRect(u - 10, v - 30, u - 8.5f, v + 38, line); img.FillRect(u + 8.5f, v - 30, u + 10, v + 38, line);
                img.FillRect(u - 10, v - 30, u + 10, v - 28.5f, line); img.FillRect(u - 10, v + 36.5f, u + 10, v + 38, line);
                img.FillEllipse(u, V(deg + (deg < 90 ? 10 : -10)), 3f, 5f, glass);
            }
        foreach (float z in exits)
            foreach (float deg in new[] { 14f, 166f })
            {
                float u = Uz(z) * W, v = V(deg);
                img.FillRect(u - 7, v - 22, u - 6, v + 24, line); img.FillRect(u + 6, v - 22, u + 7, v + 24, line);
                img.FillEllipse(u, V(deg + (deg < 90 ? 4 : -4)), 3.8f, 6.6f, glass);
            }
        // Cockpit: six-pane windshield band plus the eyebrow windows above.
        float c0 = Uz(-17.0f) * W, c1 = Uz(-15.4f) * W;
        foreach (var (d0, d1) in new[] { (28f, 52f), (56f, 86f), (94f, 124f), (128f, 152f) })
            for (int x = (int)c0; x < (int)c1; x++)
            {
                float k = (x - c0) / (c1 - c0);
                img.FillRect(x, V(d0 + 5 * k), x + 1, V(d1 - 2 * k), glass);
            }
        float e0 = Uz(-15.7f) * W, e1 = Uz(-15.2f) * W;
        foreach (var (d0, d1) in new[] { (56f, 70f), (110f, 124f) })
            img.FillRect(e0, V(d0), e1, V(d1), glass);
        return img;
    }

    static void Surface(MeshData m, Vector3 root, Vector3 spanDir, float span, Func<float, float> le, Func<float, float> chord,
                        Func<float, float> thick, float camber, Vector3 thicknessDir, Func<float, float, Vector4> color, int spanSteps)
    {
        const int pts = 20;
        int ring = pts * 2;
        uint start = (uint)m.Vertices.Count;
        for (int i = 0; i <= spanSteps; i++)
        {
            float s = i / (float)spanSteps;
            float c = chord(s), th = thick(s);
            var lePos = root + spanDir * (span * s) + new Vector3(0, 0, le(s));
            for (int k = 0; k < ring; k++)
            {
                bool upper = k < pts;
                int j = upper ? pts - 1 - k : k - pts;
                float x = 0.5f * (1 - MathF.Cos(MathF.PI * j / (pts - 1)));
                float yt = 5 * th * (0.2969f * MathF.Sqrt(x) - 0.126f * x - 0.3516f * x * x + 0.2843f * x * x * x - 0.1036f * x * x * x * x);
                float yc = camber * 4 * x * (1 - x);
                var p = lePos + new Vector3(0, 0, x * c) + thicknessDir * (((upper ? yt : -yt) + yc) * c);
                var col = color(x, s);
                if (!upper) col = new Vector4(col.X * 0.94f, col.Y * 0.94f, col.Z * 0.95f, 1);
                m.Add(p, Vector3.UnitY, new Vector2(x, s), col);
            }
        }
        for (int i = 0; i < spanSteps; i++)
            for (int k = 0; k < ring; k++)
            {
                uint a = start + (uint)(i * ring + k), b = start + (uint)(i * ring + (k + 1) % ring);
                m.Quad(a, b, b + (uint)ring, a + (uint)ring);
            }
        uint tipStart = start + (uint)(spanSteps * ring);
        uint centre = m.Add(m.Vertices[(int)tipStart + pts / 2].Position, spanDir, Vector2.Zero, color(0.5f, 1));
        for (int k = 0; k < ring; k++) m.Tri(tipStart + (uint)k, tipStart + (uint)((k + 1) % ring), centre);
    }

    static MeshData Airframe()
    {
        var m = new MeshData("airframe737") { Specular = 0.5f, Shininess = 64, CastsShadow = true };
        const float rootX = 1.9f, span = 15.25f;
        float dih = 6.0f * M.Deg;
        foreach (float side in new[] { -1f, 1f })
        {
            var dir = Vector3.Normalize(new Vector3(side, MathF.Tan(dih), 0));
            float Le(float s) => -5.6f + span * s * 0.56f;
            float Te(float s) => s < 0.36f ? 1.9f : 1.9f + (s - 0.36f) * span * 0.33f;
            Surface(m, new Vector3(side * rootX, -1.45f, 0), dir, span, Le, s => MathF.Max(Te(s) - Le(s), 1.25f),
                s => M.Lerp(0.15f, 0.105f, s), 0.025f, Vector3.UnitY,
                (x, s) => x > 0.78f && s > 0.1f && s < 0.75f ? Vector4.Lerp(WingGrey, Metal, 0.35f) : WingGrey, 20);
            // Blended winglet rising from the tip
            var tip = new Vector3(side * rootX, -1.45f, 0) + dir * span + new Vector3(0, 0, Le(1));
            Surface(m, tip + new Vector3(0, 0, 0.05f), Vector3.Normalize(new Vector3(side * 0.28f, 1, 0)), 2.45f,
                s => s * 1.25f, s => M.Lerp(1.2f, 0.45f, s), s => M.Lerp(0.10f, 0.08f, s), 0, new Vector3(side, 0, 0),
                (_, s) => s > 0.25f ? Vector4.Lerp(Navy, Teal, (s - 0.25f) / 0.75f) : WingGrey, 6);
            // Flap-track fairings
            foreach (float s in new[] { 0.40f, 0.58f, 0.76f })
            {
                float x = side * (rootX + span * s);
                float y = -1.45f + span * s * MathF.Tan(dih) - 0.22f;
                m.Lathe(new Vector3(x, y, Te(s) - 1.4f), Quaternion.Identity,
                    new[] { new Vector2(0, 0.02f), new Vector2(0.5f, 0.2f), new Vector2(1.6f, 0.19f), new Vector2(2.2f, 0.02f) }, 10, (_, _) => WingGrey);
            }
            // Horizontal stabiliser
            Surface(m, new Vector3(side * 0.7f, 0.85f, 0), Vector3.Normalize(new Vector3(side, MathF.Tan(7 * M.Deg), 0)), 6.4f,
                s => 15.6f + 6.4f * s * 0.74f, s => M.Lerp(4.1f, 1.35f, s), s => M.Lerp(0.11f, 0.09f, s), 0, Vector3.UnitY, (_, _) => White, 8);
            Engine(m, side);
        }
        // Vertical fin and the long dorsal fillet that is typical of the type
        Surface(m, new Vector3(0, 1.55f, 0), Vector3.UnitY, 6.6f, s => 11.4f + 6.6f * s * 0.78f, s => M.Lerp(6.3f, 2.0f, s),
            s => M.Lerp(0.11f, 0.09f, s), 0, Vector3.UnitX,
            (x, s) =>
            {
                float band = s * 1.05f - x * 0.45f;
                if (band > 0.30f && band < 0.40f) return Teal;
                return s < 0.04f ? White : Navy;
            }, 12);
        Surface(m, new Vector3(0, 1.62f, 0), Vector3.UnitY, 1.4f, s => 5.6f + s * 6.0f, s => M.Lerp(6.4f, 0.6f, s),
            _ => 0.06f, 0, Vector3.UnitX, (_, _) => White, 4);
        // Wing-to-body fairing
        m.Lathe(new Vector3(0, -1.2f, 0.0f), Quaternion.Identity,
            new[] { new Vector2(-6.8f, 0.05f), new Vector2(-5f, 1.3f), new Vector2(-1.5f, 1.72f), new Vector2(2.5f, 1.72f), new Vector2(5.5f, 1.2f), new Vector2(7.0f, 0.05f) },
            24, (_, _) => Belly);
        m.RecalculateNormals();
        return m;
    }

    static void Engine(MeshData m, float side)
    {
        var o = new Vector3(side * 4.9f, -1.85f, -8.2f);
        int first = m.Vertices.Count;
        m.Lathe(o, Quaternion.Identity, new[]
        {
            new Vector2(0.00f, 0.88f), new Vector2(0.10f, 0.99f), new Vector2(0.40f, 1.05f), new Vector2(1.6f, 1.04f),
            new Vector2(2.9f, 0.94f), new Vector2(3.6f, 0.82f), new Vector2(3.9f, 0.76f),
        }, 32, (i, _) => i == 0 ? Metal : White);
        m.Lathe(o, Quaternion.Identity, new[] { new Vector2(0.0f, 0.88f), new Vector2(0.35f, 0.80f) }, 28, (_, _) => DarkMetal);
        // Flatten the lower half of the nacelle (the CFM56-7 "hamster pouch" profile).
        for (int i = first; i < m.Vertices.Count; i++)
        {
            var v = m.Vertices[i];
            float dy = v.Position.Y - o.Y;
            if (dy < 0) { v.Position = new Vector3(v.Position.X, o.Y + dy * 0.78f, v.Position.Z); m.Vertices[i] = v; }
        }
        m.Lathe(o + new Vector3(0, 0.05f, 0.35f), Quaternion.Identity, new[] { new Vector2(0, 0.22f), new Vector2(0.02f, 0.80f) }, 28, (_, _) => Dark);
        m.Lathe(o + new Vector3(0, 0.05f, 0.05f), Quaternion.Identity,
            new[] { new Vector2(0, 0.01f), new Vector2(0.18f, 0.16f), new Vector2(0.32f, 0.23f) }, 18, (_, _) => Metal);
        m.Lathe(o + new Vector3(0, 0.05f, 3.7f), Quaternion.Identity, new[]
        {
            new Vector2(0, 0.62f), new Vector2(0.7f, 0.55f), new Vector2(1.25f, 0.42f), new Vector2(1.35f, 0.40f),
        }, 24, (i, _) => i < 2 ? Metal : DarkMetal);
        m.Lathe(o + new Vector3(0, 0.05f, 5.0f), Quaternion.Identity,
            new[] { new Vector2(0, 0.32f), new Vector2(0.45f, 0.22f), new Vector2(0.75f, 0.02f) }, 16, (_, _) => DarkMetal);
        // Short pylon: the nacelle sits right under the wing leading edge
        m.Box(o + new Vector3(0, 0.95f, 3.2f), new Vector3(0.32f, 0.5f, 5.4f), White);
    }

    static MeshData Gear()
    {
        var m = new MeshData("gear737") { Specular = 0.35f, CastsShadow = true };
        void Wheel(Vector3 c, float r, float w)
        {
            var axis = MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitX);
            m.Lathe(c - new Vector3(w / 2, 0, 0), axis, new[]
            {
                new Vector2(0, r * 0.55f), new Vector2(0.03f, r * 0.84f), new Vector2(w * 0.16f, r), new Vector2(w * 0.84f, r),
                new Vector2(w - 0.03f, r * 0.84f), new Vector2(w, r * 0.55f),
            }, 18, (i, _) => i == 0 || i == 5 ? Metal : Tyre, capStart: true);
        }
        // Nose gear (contact y = -3.35 at z = -14.6)
        m.Cylinder(new Vector3(0, -1.5f, -14.6f), new Vector3(0, -2.95f, -14.6f), 0.11f, 10, Metal);
        Wheel(new Vector3(-0.27f, -2.98f, -14.6f), 0.37f, 0.26f);
        Wheel(new Vector3(0.27f, -2.98f, -14.6f), 0.37f, 0.26f);
        // Mains: no gear doors on the 737, wheels sit in open wells (contact y = -3.40 at z = 1.0)
        foreach (float side in new[] { -1f, 1f })
        {
            m.Cylinder(new Vector3(side * 2.86f, -1.3f, 1.0f), new Vector3(side * 2.86f, -2.85f, 1.0f), 0.17f, 12, Metal);
            m.Cylinder(new Vector3(side * 2.86f, -1.7f, 1.0f), new Vector3(side * 1.4f, -1.2f, 0.7f), 0.07f, 8, Metal);
            Wheel(new Vector3(side * 2.86f - 0.36f, -2.88f, 1.0f), 0.52f, 0.34f);
            Wheel(new Vector3(side * 2.86f + 0.36f, -2.88f, 1.0f), 0.52f, 0.34f);
        }
        return m;
    }
}
