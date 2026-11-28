using System.Numerics;
using Aerolume.Core.Sim;

namespace Aerolume.Core.Meshes;

/// <summary>
/// Procedural 787-8 built from published proportions (our own geometry and livery):
/// 56.7 m fuselage with the rounded 787 nose, 60.1 m high-aspect wing with a trailing-edge kink and raked tips,
/// GEnx-style nacelles with chevron nozzles, 4-wheel main bogies. Body frame: -z nose, +y up, +x right wing.
/// </summary>
public static class DreamlinerBuilder
{
    public const float NoseZ = -27.55f, TailZ = 29.25f, R = 2.885f, H = 2.99f;
    const float NoseEnd = -18.2f, CabinEnd = 10.8f;

    static readonly Vector4 White = new(0.96f, 0.965f, 0.97f, 1);
    static readonly Vector4 Belly = new(0.82f, 0.84f, 0.86f, 1);
    static readonly Vector4 Navy = new(0.05f, 0.13f, 0.32f, 1);
    static readonly Vector4 Teal = new(0.12f, 0.66f, 0.76f, 1);
    static readonly Vector4 Metal = new(0.62f, 0.64f, 0.67f, 1);
    static readonly Vector4 DarkMetal = new(0.30f, 0.31f, 0.33f, 1);
    static readonly Vector4 Dark = new(0.06f, 0.065f, 0.075f, 1);
    static readonly Vector4 Tyre = new(0.045f, 0.045f, 0.05f, 1);
    static readonly Vector4 WingGrey = new(0.80f, 0.82f, 0.85f, 1);

    /// <summary>Captain eye point; keep in sync with AircraftDefinition.CockpitEye.</summary>
    public static readonly Vector3 Eye = new(-0.62f, 1.05f, -23.4f);

    public static AircraftModel Build() => new()
    {
        Fuselage = Fuselage(),
        Airframe = Airframe(),
        Gear = Gear(),
        Cockpit = CockpitBuilder.Build(Eye),
        CockpitScreens = CockpitBuilder.Screens(Eye),
        Livery = Livery(),
        WingRootX = 2.8f, WingTipX = 30.05f,
    };

    // ------------------------------------------------------------ fuselage

    public static (float w, float h, float yc) Section(float z)
    {
        if (z < NoseEnd)
        {
            float t = (z - NoseZ) / (NoseEnd - NoseZ);
            float s = MathF.Pow(1 - MathF.Pow(1 - t, 2.3f), 0.52f);
            float yc = -0.62f * (1 - t) * (1 - t);
            return (MathF.Max(R * s, 0.03f), MathF.Max(H * s, 0.03f), yc);
        }
        if (z <= CabinEnd) return (R, H, 0);
        float u = (z - CabinEnd) / (TailZ - CabinEnd);
        float w = R * (1 - 0.91f * MathF.Pow(u, 1.12f));
        float h = H * (1 - 0.84f * MathF.Pow(u, 0.92f));
        float y = 1.62f * MathF.Pow(u, 1.45f);
        return (MathF.Max(w, 0.22f), MathF.Max(h, 0.24f), y);
    }

    static MeshData Fuselage()
    {
        var m = new MeshData("fuselage787") { Texture = TextureId.Livery, Specular = 0.6f, Shininess = 80, CastsShadow = true };
        const int rings = 140, seg = 48;
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            float tt = t < 0.22f ? 0.22f * MathF.Pow(t / 0.22f, 1.7f) : t;
            float z = NoseZ + (TailZ - NoseZ) * tt;
            var (w, h, yc) = Section(z);
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * MathF.Tau;
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                float ex = MathF.Sign(ca) * MathF.Pow(MathF.Abs(ca), 0.93f), ey = MathF.Sign(sa) * MathF.Pow(MathF.Abs(sa), 0.93f);
                m.Add(new Vector3(w * ex, yc + h * ey, z), Vector3.UnitY, new Vector2(tt, s / (float)seg), Vector4.One);
            }
        }
        uint stride = seg + 1;
        for (uint i = 0; i < rings; i++)
            for (uint s = 0; s < seg; s++)
            {
                uint a = i * stride + s;
                m.Quad(a, a + stride, a + stride + 1, a + 1);
            }
        uint tip = m.Add(new Vector3(0, Section(TailZ).yc, TailZ + 0.06f), Vector3.UnitZ, new Vector2(1, 0.5f), Vector4.One);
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
        img.FillRect(0, V(208), W, V(332), Belly);
        // Sweeping navy band from the lower nose rising into the tail, with a teal pinstripe.
        for (int x = 0; x < W; x++)
        {
            float u = x / (float)W;
            float z = NoseZ + u * (TailZ - NoseZ);
            if (z < -16) continue;
            float k = M.SmoothStep(-6, 26, z);          // 0 at the forward cabin → 1 at the tail
            float lower = 320 - 8 * k;                  // degrees on the right side (below the centreline)
            float width = 6 + 50 * k * k;
            // Right side angles run 270°→360° below→up the side; the left side mirrors to 540° − angle.
            for (float d = 0; d < width + 2.2f; d += 0.35f)
            {
                var col = d < width ? Navy : Teal;
                float deg = lower + d;
                img.Set(x, (int)V(deg), col);
                img.Set(x, (int)V(540 - deg), col);
            }
        }
        // Windows: larger 787 windows, 0.635 m pitch, ~14° above the side centreline.
        var glass = new Vector4(0.08f, 0.10f, 0.14f, 1);
        float[] doorsZ = { -17.6f, -8.6f, 12.2f, 20.6f };
        for (float z = -16.4f; z < 22f; z += 0.635f)
        {
            if (doorsZ.Any(d => MathF.Abs(z - d) < 0.75f)) continue;
            float u = Uz(z) * W;
            foreach (float deg in new[] { 14f, 166f }) img.FillEllipse(u, V(deg), 4.6f, 8.6f, glass);
        }
        foreach (float z in doorsZ)
            foreach (float deg in new[] { 4f, 176f })
            {
                float u = Uz(z) * W, v = V(deg);
                var line = new Vector4(0.62f, 0.64f, 0.67f, 1);
                img.FillRect(u - 11, v - 34, u - 9.5f, v + 40, line); img.FillRect(u + 9.5f, v - 34, u + 11, v + 40, line);
                img.FillRect(u - 11, v - 34, u + 11, v - 32.5f, line); img.FillRect(u - 11, v + 38.5f, u + 11, v + 40, line);
                img.FillEllipse(u, V(deg + (deg < 90 ? 9 : -9)), 3.2f, 5.6f, glass);
            }
        // Cockpit: four large panes with a straight lower edge (characteristic of the type).
        float c0 = Uz(-24.9f) * W, c1 = Uz(-22.6f) * W;
        foreach (var (d0, d1) in new[] { (26f, 56f), (60f, 88f), (92f, 120f), (124f, 154f) })
            for (int x = (int)c0; x < (int)c1; x++)
            {
                float k = (x - c0) / (c1 - c0);
                bool center = d0 > 50 && d1 < 130;
                float top = center ? 6 * k : 10 * k;
                img.FillRect(x, V(d0 + top), x + 1, V(d1 - (center ? 6 * k : 2)), glass);
            }
        // Radome seam
        img.FillRect(Uz(-25.9f) * W, 0, Uz(-25.9f) * W + 1.5f, Hh, new Vector4(0.85f, 0.86f, 0.88f, 1));
        return img;
    }

    // ------------------------------------------------------------ lifting surfaces

    /// <summary>
    /// Airfoil surface with arbitrary spanwise leading edge, chord, thickness and bend. Span parameter s ∈ [0,1].
    /// Positions are root + spanDir·span·s + (0, bend(s), le(s)); chord runs toward +z.
    /// </summary>
    static void Surface(MeshData m, Vector3 root, Vector3 spanDir, float span, Func<float, float> le, Func<float, float> chord,
                        Func<float, float> thick, Func<float, float> bend, float camber, Vector3 thicknessDir,
                        Func<float, float, Vector4> color, int spanSteps)
    {
        const int pts = 22;
        int ring = pts * 2;
        uint start = (uint)m.Vertices.Count;
        for (int i = 0; i <= spanSteps; i++)
        {
            float s = i / (float)spanSteps;
            float c = chord(s), th = thick(s);
            var lePos = root + spanDir * (span * s) + new Vector3(0, bend(s), le(s));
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
        var m = new MeshData("airframe787") { Specular = 0.5f, Shininess = 64, CastsShadow = true };
        const float rootX = 2.8f, span = 27.25f;
        float dih = 6.0f * M.Deg;
        foreach (float side in new[] { -1f, 1f })
        {
            var dir = Vector3.Normalize(new Vector3(side, MathF.Tan(dih), 0));
            // Leading edge swept ~35°, raked tip in the last 8 %; trailing edge straight inboard, kinked at 30 % span.
            float Le(float s) => -7.6f + span * s * 0.64f + (s > 0.92f ? MathF.Pow((s - 0.92f) / 0.08f, 1.3f) * 1.7f : 0);
            float Te(float s) => s < 0.30f ? 5.1f : 5.1f + (s - 0.30f) * span * 0.425f;
            Surface(m, new Vector3(side * rootX, -2.15f, 0), dir, span, Le, s => MathF.Max(Te(s) - Le(s), 0.9f),
                s => M.Lerp(0.145f, 0.095f, s), s => 0.0f, 0.028f, Vector3.UnitY,
                (x, s) => x > 0.78f && s > 0.12f && s < 0.8f ? Vector4.Lerp(WingGrey, Metal, 0.35f) : WingGrey, 26);
            // Flap-track fairings under the wing
            foreach (float s in new[] { 0.36f, 0.52f, 0.68f })
            {
                float x = side * (rootX + span * s);
                float y = -2.15f + span * s * MathF.Tan(dih) - 0.35f;
                m.Lathe(new Vector3(x, y, Te(s) - 2.6f), Quaternion.Identity,
                    new[] { new Vector2(0, 0.02f), new Vector2(0.8f, 0.32f), new Vector2(2.6f, 0.30f), new Vector2(3.6f, 0.02f) },
                    10, (_, _) => WingGrey);
            }
            // Horizontal stabiliser
            Surface(m, new Vector3(side * 1.0f, 1.45f, 0), Vector3.Normalize(new Vector3(side, MathF.Tan(5 * M.Deg), 0)), 9.6f,
                s => 19.6f + 9.6f * s * 0.72f, s => M.Lerp(5.7f, 1.9f, s), s => M.Lerp(0.11f, 0.09f, s), _ => 0, 0, Vector3.UnitY,
                (_, _) => White, 10);
            Engine(m, side);
        }
        // Vertical fin (navy, teal flash)
        Surface(m, new Vector3(0, 2.6f, 0), Vector3.UnitY, 8.9f, s => 16.4f + 8.9f * s * 0.86f, s => M.Lerp(9.8f, 3.1f, s),
            s => M.Lerp(0.11f, 0.09f, s), _ => 0, 0, Vector3.UnitX,
            (x, s) =>
            {
                float band = s * 1.05f - x * 0.45f;
                if (band > 0.30f && band < 0.40f) return Teal;
                return s < 0.035f ? White : Navy;
            }, 14);
        // Dorsal fillet and belly (wing-to-body) fairing
        m.Lathe(new Vector3(0, 2.5f, 13.2f), Quaternion.Identity,
            new[] { new Vector2(0, 0.02f), new Vector2(1.6f, 0.38f), new Vector2(3.4f, 0.55f), new Vector2(3.8f, 0.02f) }, 12, (_, _) => White);
        m.Lathe(new Vector3(0, -1.75f, 0.4f), Quaternion.Identity,
            new[] { new Vector2(-10.5f, 0.05f), new Vector2(-8f, 1.9f), new Vector2(-3f, 2.55f), new Vector2(4f, 2.6f), new Vector2(8.5f, 2.0f), new Vector2(10.8f, 0.05f) },
            28, (_, _) => Belly);
        m.RecalculateNormals();
        return m;
    }

    static void Engine(MeshData m, float side)
    {
        var o = new Vector3(side * 9.8f, -2.95f, -13.2f);       // inlet plane
        // Nacelle (GEnx-style: long, slim, chevron nozzle)
        m.Lathe(o, Quaternion.Identity, new[]
        {
            new Vector2(0.00f, 1.80f), new Vector2(0.10f, 1.96f), new Vector2(0.45f, 2.06f), new Vector2(1.6f, 2.08f),
            new Vector2(3.2f, 1.98f), new Vector2(4.4f, 1.78f), new Vector2(4.85f, 1.62f),
        }, 36, (i, _) => i == 0 ? Metal : White);
        // Inner intake duct and fan
        m.Lathe(o, Quaternion.Identity, new[] { new Vector2(0.0f, 1.80f), new Vector2(0.55f, 1.62f) }, 32, (_, _) => DarkMetal);
        m.Lathe(o + new Vector3(0, 0, 0.55f), Quaternion.Identity, new[] { new Vector2(0, 0.35f), new Vector2(0.02f, 1.62f) }, 32, (_, _) => Dark);
        m.Lathe(o + new Vector3(0, 0, 0.1f), Quaternion.Identity,
            new[] { new Vector2(0, 0.01f), new Vector2(0.25f, 0.28f), new Vector2(0.48f, 0.40f), new Vector2(0.5f, 0.41f) }, 20, (_, _) => Metal);
        // Chevrons: sawtooth on the fan nozzle trailing edge
        int teeth = 16;
        float zr = 4.85f, rr = 1.62f;
        for (int t = 0; t < teeth; t++)
        {
            float a0 = t / (float)teeth * MathF.Tau, a1 = (t + 1) / (float)teeth * MathF.Tau, am = (a0 + a1) / 2;
            var p0 = o + new Vector3(MathF.Cos(a0) * rr, MathF.Sin(a0) * rr, zr);
            var p1 = o + new Vector3(MathF.Cos(a1) * rr, MathF.Sin(a1) * rr, zr);
            var tipP = o + new Vector3(MathF.Cos(am) * (rr - 0.12f), MathF.Sin(am) * (rr - 0.12f), zr + 0.55f);
            var n = Vector3.Normalize(new Vector3(MathF.Cos(am), MathF.Sin(am), 0.2f));
            uint a = m.Add(p0, n, Vector2.Zero, White), b = m.Add(p1, n, Vector2.Zero, White), c = m.Add(tipP, n, Vector2.Zero, White);
            m.Tri(a, b, c);
        }
        // Core cowl, core chevrons and exhaust plug
        m.Lathe(o + new Vector3(0, 0, 4.6f), Quaternion.Identity, new[]
        {
            new Vector2(0, 1.25f), new Vector2(1.2f, 1.12f), new Vector2(2.3f, 0.86f), new Vector2(2.5f, 0.80f),
        }, 28, (i, _) => i < 2 ? Metal : DarkMetal);
        m.Lathe(o + new Vector3(0, 0, 7.0f), Quaternion.Identity, new[]
        {
            new Vector2(0, 0.62f), new Vector2(0.6f, 0.52f), new Vector2(1.3f, 0.26f), new Vector2(1.6f, 0.03f),
        }, 20, (_, _) => DarkMetal);
        // Pylon
        m.Box(o + new Vector3(0, 1.72f, 5.6f), new Vector3(0.45f, 0.75f, 8.8f), White);
    }

    // ------------------------------------------------------------ landing gear

    static MeshData Gear()
    {
        var m = new MeshData("gear787") { Specular = 0.35f, CastsShadow = true };
        void Wheel(Vector3 c, float r, float w)
        {
            var axis = MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitX);
            m.Lathe(c - new Vector3(w / 2, 0, 0), axis, new[]
            {
                new Vector2(0, r * 0.55f), new Vector2(0.03f, r * 0.84f), new Vector2(w * 0.16f, r), new Vector2(w * 0.84f, r),
                new Vector2(w - 0.03f, r * 0.84f), new Vector2(w, r * 0.55f),
            }, 20, (i, _) => i == 0 || i == 5 ? Metal : Tyre, capStart: true);
        }
        // Nose gear: contact y = -5.5 at z = -21.6
        m.Cylinder(new Vector3(0, -1.8f, -21.6f), new Vector3(0, -4.95f, -21.6f), 0.17f, 12, Metal);
        m.Cylinder(new Vector3(0, -2.2f, -21.6f), new Vector3(0, -2.9f, -20.2f), 0.08f, 8, Metal);
        Wheel(new Vector3(-0.42f, -5.0f, -21.6f), 0.52f, 0.36f);
        Wheel(new Vector3(0.42f, -5.0f, -21.6f), 0.52f, 0.36f);
        // Main gear: struts, side braces, 4-wheel bogies; contact y = -5.6 at z = 1.6
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * 4.9f;
            m.Cylinder(new Vector3(x, -1.6f, 1.2f), new Vector3(x, -4.55f, 1.6f), 0.28f, 14, Metal);
            m.Cylinder(new Vector3(x, -2.3f, 1.3f), new Vector3(side * 2.4f, -1.5f, 0.6f), 0.11f, 8, Metal);
            m.Cylinder(new Vector3(x, -4.6f, 0.45f), new Vector3(x, -4.6f, 2.75f), 0.16f, 10, DarkMetal);   // bogie beam
            foreach (float dz in new[] { -0.78f, 0.78f })
                foreach (float dx in new[] { -0.52f, 0.52f })
                    Wheel(new Vector3(x + dx, -4.98f, 1.6f + dz), 0.62f, 0.42f);
        }
        return m;
    }
}
