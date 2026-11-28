using System.Numerics;
using Aerolume.Core.Avionics;

namespace Aerolume.Core.Meshes;

/// <summary>Meshes and livery for one aircraft type.</summary>
public sealed class AircraftModel
{
    public MeshData Fuselage = null!;   // textured with the livery
    public MeshData Airframe = null!;   // wings, tail, nacelles (vertex coloured; wings flex in the vertex shader)
    public MeshData Gear = null!;
    public MeshData Cockpit = null!;    // interior, only drawn from the cockpit camera
    public List<MeshData> CockpitScreens = new();   // textured quads showing the live displays
    public Image Livery = null!;
    public float WingRootX = 2.0f, WingTipX = 17.2f;
}

/// <summary>
/// Procedural model of the AL-220 (original design): lofted fuselage, cambered swept wings with winglets,
/// tail surfaces, nacelles and landing gear. Body frame: -z nose, +y up, +x right wing.
/// </summary>
public static class AircraftMeshBuilder
{
    public static readonly Vector4 White = new(0.95f, 0.96f, 0.97f, 1);
    public static readonly Vector4 Belly = new(0.78f, 0.80f, 0.83f, 1);
    public static readonly Vector4 Navy = new(0.06f, 0.16f, 0.36f, 1);
    public static readonly Vector4 Teal = new(0.10f, 0.62f, 0.72f, 1);
    public static readonly Vector4 Metal = new(0.55f, 0.57f, 0.60f, 1);
    public static readonly Vector4 Dark = new(0.08f, 0.09f, 0.10f, 1);
    public static readonly Vector4 Tyre = new(0.05f, 0.05f, 0.05f, 1);

    public const float NoseZ = -19.4f, TailZ = 22.6f;

    /// <summary>Captain eye point; keep in sync with AircraftDefinition.CockpitEye.</summary>
    public static readonly Vector3 Eye = new(-0.55f, 1.0f, -16.2f);

    public static AircraftModel Build() => new()
    {
        Fuselage = BuildFuselage(),
        Airframe = BuildAirframe(),
        Gear = BuildGear(),
        Cockpit = CockpitBuilder.Build(Eye),
        CockpitScreens = CockpitBuilder.Screens(Eye),
        Livery = BuildLivery(),
    };

    // ------------------------------------------------------------ fuselage

    /// <summary>Half-width, half-height and centre height of the fuselage section at station z.</summary>
    public static (float w, float h, float yc) Section(float z)
    {
        const float R = 2.0f;
        if (z < -12f)
        {
            float t = (z - NoseZ) / (-12f - NoseZ);                 // 0 at tip → 1
            float s = MathF.Pow(1 - MathF.Pow(1 - t, 2.1f), 0.55f);
            float yc = -0.38f * (1 - t) * (1 - t);
            return (MathF.Max(R * s, 0.02f), MathF.Max(2.05f * s, 0.02f), yc);
        }
        if (z <= 9f) return (R, 2.05f, 0);
        {
            float t = (z - 9f) / (TailZ - 9f);                      // 0 → 1 toward the APU
            float w = R * (1 - 0.86f * MathF.Pow(t, 1.15f));
            float h = 2.05f * (1 - 0.80f * MathF.Pow(t, 0.95f));
            float yc = 1.15f * MathF.Pow(t, 1.4f);                  // upswept tail cone
            return (MathF.Max(w, 0.18f), MathF.Max(h, 0.2f), yc);
        }
    }

    static MeshData BuildFuselage()
    {
        var m = new MeshData("fuselage") { Texture = TextureId.Livery, Specular = 0.5f, Shininess = 60, CastsShadow = true };
        const int rings = 90, seg = 40;
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            // denser stations at both ends
            float tt = t < 0.2f ? 0.2f * MathF.Pow(t / 0.2f, 1.6f) : t;
            float z = NoseZ + (TailZ - NoseZ) * tt;
            var (w, h, yc) = Section(z);
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * MathF.Tau;        // 0 = right side, π/2 = top
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                // slight superellipse for a fuller cabin cross-section
                float ex = MathF.Sign(ca) * MathF.Pow(MathF.Abs(ca), 0.9f), ey = MathF.Sign(sa) * MathF.Pow(MathF.Abs(sa), 0.9f);
                var p = new Vector3(w * ex, yc + h * ey, z);
                m.Add(p, Vector3.UnitY, new Vector2(tt, s / (float)seg), Vector4.One);
            }
        }
        uint stride = seg + 1;
        for (uint i = 0; i < rings; i++)
            for (uint s = 0; s < seg; s++)
            {
                uint a = i * stride + s;
                m.Quad(a, a + stride, a + stride + 1, a + 1);
            }
        // close the APU end
        uint tip = m.Add(new Vector3(0, Section(TailZ).yc, TailZ + 0.05f), Vector3.UnitZ, new Vector2(1, 0.5f), Vector4.One);
        uint last = (uint)(rings * stride);
        for (uint s = 0; s < seg; s++) m.Tri(last + s, tip, last + s + 1);
        m.RecalculateNormals();
        return m;
    }

    /// <summary>Livery texture: u = along the fuselage (nose → tail), v = around (0 right side, 0.25 top, 0.5 left, 0.75 bottom).</summary>
    static Image BuildLivery()
    {
        const int W = 2048, H = 512;
        var img = new Image(W, H);
        float Uz(float z) => (z - NoseZ) / (TailZ - NoseZ);
        float Vang(float deg) => deg / 360f;
        img.FillRect(0, 0, W, H, White);
        // lower fuselage grey band (v 0.58 … 0.92 → 209° … 331°)
        img.FillRect(0, Vang(205) * H, W, Vang(335) * H, Belly);
        // Cheatline: navy + teal sweeping up toward the tail on both sides
        foreach (float side in new[] { 0f, 180f })
        {
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W;
                float rise = MathF.Max(0, (u - 0.55f)) * 55f;   // degrees the stripe climbs aft
                float baseDeg = side == 0 ? 352 - rise : 188 + rise;
                float dir = side == 0 ? -1 : 1;
                for (float d = 0; d < 6.5f; d += 0.25f)
                {
                    float deg = baseDeg + dir * d;
                    deg = (deg % 360 + 360) % 360;
                    img.Set(x, (int)(deg / 360f * H), d < 4 ? Navy : Teal);
                }
            }
        }
        // Passenger windows: rounded, every 0.53 m, at ~15° above the side centre line.
        for (float z = -11.2f; z < 9.0f; z += 0.53f)
        {
            if (MathF.Abs(z + 10.4f) < 0.4f || MathF.Abs(z - 1.2f) < 0.45f || MathF.Abs(z - 8.4f) < 0.4f) continue; // doors / exits
            float u = Uz(z) * W;
            foreach (float deg in new[] { 15f, 165f })
                img.FillEllipse(u, Vang(deg) * H, 3.2f, 5.5f, new Vector4(0.10f, 0.13f, 0.17f, 1));
        }
        // Doors (outlines)
        foreach (float z in new[] { -10.4f, 8.4f })
            foreach (float deg in new[] { 2f, 178f })
            {
                float u = Uz(z) * W, v = Vang(deg) * H;
                img.FillRect(u - 9, v - 24, u - 8, v + 30, Belly); img.FillRect(u + 8, v - 24, u + 9, v + 30, Belly);
                img.FillRect(u - 9, v - 24, u + 9, v - 23, Belly);
            }
        // Cockpit windows: four panes wrapping the nose
        float uc0 = Uz(-16.6f) * W, uc1 = Uz(-15.0f) * W;
        foreach (var (d0, d1) in new[] { (32f, 58f), (62f, 88f), (92f, 118f), (122f, 148f) })
        {
            for (int x = (int)uc0; x < (int)uc1; x++)
            {
                float k = (x - uc0) / (uc1 - uc0);
                float lift = 4 * k;
                img.FillRect(x, Vang(d0 + lift) * H, x + 1, Vang(d1 - lift) * H, new Vector4(0.05f, 0.07f, 0.10f, 1));
            }
        }
        // Registration-style name near the tail: drawn as simple blocks (kept abstract)
        for (int k = 0; k < 7; k++) img.FillRect(Uz(13f + k * 0.55f) * W, Vang(18) * H, Uz(13.35f + k * 0.55f) * W, Vang(24) * H, Navy);
        return img;
    }

    // ------------------------------------------------------------ lifting surfaces

    /// <summary>
    /// Builds a tapered, swept airfoil surface. Span runs along <paramref name="spanDir"/>; chord along +z (aft) from the leading edge.
    /// </summary>
    static void Surface(MeshData m, Vector3 root, Vector3 spanDir, float span, float rootChord, float tipChord, float sweepTan,
                        float rootThick, float tipThick, float camber, Vector3 thicknessDir, Func<float, float, Vector4> color, int spanSteps = 12)
    {
        const int chordPts = 18;
        int ring = chordPts * 2;
        uint start = (uint)m.Vertices.Count;
        for (int i = 0; i <= spanSteps; i++)
        {
            float s = i / (float)spanSteps;
            float chord = Sim.M.Lerp(rootChord, tipChord, s);
            float thick = Sim.M.Lerp(rootThick, tipThick, s);
            var le = root + spanDir * (span * s) + new Vector3(0, 0, span * s * sweepTan);
            for (int k = 0; k < ring; k++)
            {
                // upper surface TE→LE, then lower LE→TE (closed ring)
                bool upper = k < chordPts;
                int j = upper ? chordPts - 1 - k : k - chordPts;
                float x = 0.5f * (1 - MathF.Cos(MathF.PI * j / (chordPts - 1)));        // cosine spacing 0..1
                float yt = 5 * thick * (0.2969f * MathF.Sqrt(x) - 0.126f * x - 0.3516f * x * x + 0.2843f * x * x * x - 0.1036f * x * x * x * x);
                float yc = camber * 4 * x * (1 - x);
                float off = (upper ? yt : -yt) + yc;
                var p = le + new Vector3(0, 0, x * chord) + thicknessDir * (off * chord);
                m.Add(p, Vector3.UnitY, new Vector2(x, s), (color(x, s) * (upper ? 1f : 0.93f)) with { W = 1 });
            }
        }
        for (int i = 0; i < spanSteps; i++)
            for (int k = 0; k < ring; k++)
            {
                uint a = start + (uint)(i * ring + k), b = start + (uint)(i * ring + (k + 1) % ring);
                uint c = a + (uint)ring, d = b + (uint)ring;
                m.Quad(a, b, d, c);
            }
        // tip cap
        uint tipStart = start + (uint)(spanSteps * ring);
        uint centre = m.Add(m.Vertices[(int)tipStart + chordPts / 2].Position, spanDir, Vector2.Zero, color(0.5f, 1));
        for (int k = 0; k < ring; k++) m.Tri(tipStart + (uint)k, tipStart + (uint)((k + 1) % ring), centre);
    }

    static MeshData BuildAirframe()
    {
        var m = new MeshData("airframe") { Specular = 0.45f, Shininess = 50, CastsShadow = true };
        int before;
        float dihedral = 5.5f * Sim.M.Deg;
        foreach (float side in new[] { -1f, 1f })
        {
            var spanDir = Vector3.Normalize(new Vector3(side, MathF.Tan(dihedral), 0));
            before = m.Vertices.Count;
            Surface(m, new Vector3(side * 1.7f, -1.45f, -4.4f), spanDir, 15.6f, 7.4f, 1.7f, 0.50f, 0.15f, 0.10f, 0.025f, Vector3.UnitY,
                (x, s) => x > 0.82f && s > 0.25f && s < 0.75f ? Vector4.Lerp(White, Metal, 0.25f) : White);
            // Winglet: blended upward fin at the tip
            float tipX = side * 1.7f + spanDir.X * 15.6f, tipY = -1.45f + spanDir.Y * 15.6f, tipZ = -4.4f + 15.6f * 0.50f;
            Surface(m, new Vector3(tipX, tipY, tipZ + 0.1f), Vector3.Normalize(new Vector3(side * 0.25f, 1, 0)), 2.4f, 1.5f, 0.6f, 1.0f, 0.10f, 0.08f, 0,
                new Vector3(side * 1, 0, 0), (_, s) => Vector4.Lerp(Navy, Teal, s), 4);
            // Wing-root fairing bump
            m.Lathe(new Vector3(side * 1.2f, -1.55f, 0.2f), Quaternion.Identity,
                new[] { new Vector2(-5.5f, 0.05f), new Vector2(-4f, 0.9f), new Vector2(0, 1.25f), new Vector2(4.5f, 0.95f), new Vector2(6.5f, 0.05f) },
                16, (_, _) => Belly);
            // Horizontal stabiliser
            Surface(m, new Vector3(side * 0.5f, 0.95f, 15.4f), Vector3.Normalize(new Vector3(side, MathF.Tan(6 * Sim.M.Deg), 0)), 6.0f, 3.9f, 1.4f, 0.62f,
                0.10f, 0.09f, 0, Vector3.UnitY, (_, _) => White, 8);
            // Engine nacelle (lathe along +z)
            var eng = new Vector3(side * 5.9f, -2.55f, -6.4f);
            m.Lathe(eng, Quaternion.Identity, new[]
            {
                new Vector2(0.0f, 1.05f), new Vector2(0.15f, 1.22f), new Vector2(0.6f, 1.30f), new Vector2(1.8f, 1.30f),
                new Vector2(3.2f, 1.18f), new Vector2(4.4f, 0.98f), new Vector2(4.6f, 0.92f),
            }, 28, (i, _) => i == 0 ? Metal : White);
            // Inlet: dark fan face
            m.Lathe(eng + new Vector3(0, 0, 0.35f), Quaternion.Identity, new[] { new Vector2(0, 0.05f), new Vector2(0.05f, 1.02f) }, 24, (_, _) => Dark);
            m.Lathe(eng + new Vector3(0, 0, 0.3f), Quaternion.Identity, new[] { new Vector2(-0.25f, 0.02f), new Vector2(0, 0.32f), new Vector2(0.05f, 0.34f) }, 16, (_, _) => Metal);
            // Core exhaust and tail cone
            m.Lathe(eng + new Vector3(0, -0.05f, 4.55f), Quaternion.Identity, new[]
            {
                new Vector2(0, 0.80f), new Vector2(0.6f, 0.72f), new Vector2(1.1f, 0.55f), new Vector2(1.9f, 0.18f), new Vector2(2.1f, 0.02f),
            }, 20, (i, _) => i < 2 ? Metal : Vector4.Lerp(Metal, Dark, 0.5f));
            // Pylon
            m.Box(eng + new Vector3(0, 1.45f, 2.6f), new Vector3(0.32f, 1.1f, 4.4f), White, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.05f));
        }
        // Vertical fin with navy/teal livery
        before = m.Vertices.Count;
        Surface(m, new Vector3(0, 1.3f, 12.9f), Vector3.UnitY, 8.4f, 7.8f, 2.6f, 0.78f, 0.11f, 0.09f, 0, Vector3.UnitX,
            (x, s) =>
            {
                float band = s * 1.1f - x * 0.35f;
                if (band > 0.42f && band < 0.56f) return Teal;
                return s < 0.06f ? White : Navy;
            }, 10);
        // Dorsal fillet
        m.Lathe(new Vector3(0, 1.6f, 10.5f), Quaternion.Identity, new[] { new Vector2(0, 0.02f), new Vector2(1.5f, 0.35f), new Vector2(3.2f, 0.45f), new Vector2(3.6f, 0.02f) },
            10, (_, _) => White);
        m.RecalculateNormals();
        return m;
    }

    static MeshData BuildGear()
    {
        var m = new MeshData("gear") { Specular = 0.3f, CastsShadow = true };
        void Wheel(Vector3 c, float r, float width)
        {
            var axis = MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitX);
            m.Lathe(c - new Vector3(width / 2, 0, 0), axis, new[]
            {
                new Vector2(0, r * 0.55f), new Vector2(0.02f, r * 0.85f), new Vector2(width * 0.15f, r), new Vector2(width * 0.85f, r),
                new Vector2(width - 0.02f, r * 0.85f), new Vector2(width, r * 0.55f),
            }, 18, (i, _) => i == 0 || i == 5 ? Metal : Tyre, capStart: true);
        }
        // Nose gear (contact y = -3.05 at z = -12.5)
        m.Cylinder(new Vector3(0, -0.9f, -12.5f), new Vector3(0, -2.5f, -12.5f), 0.12f, 10, Metal);
        Wheel(new Vector3(-0.32f, -2.6f, -12.5f), 0.45f, 0.3f);
        Wheel(new Vector3(0.32f, -2.6f, -12.5f), 0.45f, 0.3f);
        // Mains (contact y = -3.15 at z = 0.9)
        foreach (float side in new[] { -1f, 1f })
        {
            m.Cylinder(new Vector3(side * 3.6f, -1.2f, 0.9f), new Vector3(side * 3.6f, -2.55f, 0.9f), 0.2f, 12, Metal);
            m.Cylinder(new Vector3(side * 3.6f, -1.5f, 0.9f), new Vector3(side * 2.2f, -0.9f, 0.4f), 0.09f, 8, Metal);
            Wheel(new Vector3(side * 3.6f - 0.42f, -2.6f, 0.9f), 0.58f, 0.38f);
            Wheel(new Vector3(side * 3.6f + 0.42f, -2.6f, 0.9f), 0.58f, 0.38f);
        }
        return m;
    }

    public static MeshData BuildCockpit(float dz = 0)
    {
        var m = new MeshData("cockpit") { Specular = 0.1f };
        var dark = new Vector4(0.12f, 0.13f, 0.15f, 1);
        var frame = new Vector4(0.18f, 0.19f, 0.21f, 1);
        m.Box(new Vector3(0, 0.45f, -17.3f + dz), new Vector3(3.6f, 0.45f, 1.3f), dark);                 // glareshield
        m.Box(new Vector3(0, -0.35f, -16.9f + dz), new Vector3(3.6f, 1.4f, 0.15f), dark);                // panel
        // screens
        foreach (float x in new[] { -1.35f, -0.55f, 0.55f, 1.35f })
            m.Box(new Vector3(x, -0.25f, -16.8f + dz), new Vector3(0.7f, 0.55f, 0.02f), new Vector4(0.05f, 0.12f, 0.22f, 1));
        // window frame posts and roof
        foreach (float x in new[] { -1.55f, -0.02f, 1.55f })
            m.Box(new Vector3(x, 1.2f, -17.0f + dz), new Vector3(0.12f, 1.2f, 0.12f), frame, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.5f));
        m.Box(new Vector3(0, 1.85f, -16.3f + dz), new Vector3(3.8f, 0.1f, 1.8f), frame);
        foreach (float x in new[] { -1.9f, 1.9f }) m.Box(new Vector3(x, 0.8f, -16.4f + dz), new Vector3(0.1f, 2.4f, 2.2f), frame);
        return m;
    }

    /// <summary>Live display faces on the placeholder panel: captain PFD, standby, upper EICAS, first officer PFD.</summary>
    public static List<MeshData> BuildCockpitScreens(float dz = 0)
    {
        var list = new List<MeshData>();
        (float x, DisplayId id)[] layout = { (-1.35f, DisplayId.Pfd), (-0.55f, DisplayId.Isfd), (0.55f, DisplayId.Eicas), (1.35f, DisplayId.Pfd) };
        foreach (var (x, id) in layout)
        {
            var m = new MeshData("screen-" + id) { Display = (int)id, Specular = 0.6f, Shininess = 90 };
            float h = id == DisplayId.Isfd ? 0.21f : 0.27f, y = -0.25f, z = -16.8f + dz + 0.012f;
            var n = Vector3.UnitZ;
            uint a = m.Add(new Vector3(x - h, y + h, z), n, new Vector2(0, 0), Vector4.One);
            uint b = m.Add(new Vector3(x + h, y + h, z), n, new Vector2(1, 0), Vector4.One);
            uint c = m.Add(new Vector3(x + h, y - h, z), n, new Vector2(1, 1), Vector4.One);
            uint d = m.Add(new Vector3(x - h, y - h, z), n, new Vector2(0, 1), Vector4.One);
            m.Quad(a, b, c, d);
            list.Add(m);
        }
        return list;
    }
}
