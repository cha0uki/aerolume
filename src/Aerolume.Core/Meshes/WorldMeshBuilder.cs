using System.Numerics;
using Aerolume.Core.Sim;
using Aerolume.Core.World;

namespace Aerolume.Core.Meshes;

/// <summary>Builds the static world: terrain, runway with geometric markings, taxiways, apron, buildings and trees.</summary>
public static class WorldMeshBuilder
{
    static readonly Vector4 Paint = new(0.92f, 0.92f, 0.90f, 1);
    static readonly Vector4 Yellow = new(0.93f, 0.72f, 0.18f, 1);
    static readonly Vector4 RunwayAsphalt = new(0.22f, 0.225f, 0.235f, 1);
    static readonly Vector4 TaxiAsphalt = new(0.27f, 0.275f, 0.28f, 1);
    static readonly Vector4 Concrete = new(0.60f, 0.60f, 0.58f, 1);

    public sealed class World
    {
        public List<MeshData> Meshes = new();
        public Dictionary<TextureId, Image> Textures = new();
    }

    public static World Build()
    {
        var w = new World();
        w.Meshes.Add(BuildTerrain());
        w.Meshes.AddRange(BuildPavement());
        w.Meshes.Add(BuildMarkings());
        w.Meshes.Add(BuildBuildings());
        w.Meshes.Add(BuildTrees());
        w.Textures[TextureId.Asphalt] = Image.Noise(256, new Vector4(0.80f, 0.80f, 0.80f, 1), new Vector4(1.12f, 1.12f, 1.12f, 1), 6, 1);
        w.Textures[TextureId.Grass] = Image.Noise(256, new Vector4(0.78f, 0.82f, 0.74f, 1), new Vector4(1.15f, 1.12f, 1.05f, 1), 9, 2);
        w.Textures[TextureId.Concrete] = BuildConcrete();
        return w;
    }

    // ------------------------------------------------------------ terrain

    static MeshData BuildTerrain()
    {
        var m = new MeshData("terrain") { Texture = TextureId.Grass, Specular = 0.02f };
        int n = (int)(Terrain.Size / Terrain.GridSpacing) + 1;
        float half = Terrain.Size / 2;
        var heights = new float[n * n];
        for (int iz = 0; iz < n; iz++)
            for (int ix = 0; ix < n; ix++)
                heights[iz * n + ix] = Terrain.Height(ix * Terrain.GridSpacing - half, iz * Terrain.GridSpacing - half);

        var grassA = new Vector4(0.33f, 0.45f, 0.22f, 1);
        var grassB = new Vector4(0.45f, 0.52f, 0.28f, 1);
        var dry = new Vector4(0.55f, 0.53f, 0.36f, 1);
        var rock = new Vector4(0.46f, 0.44f, 0.40f, 1);
        var snow = new Vector4(0.94f, 0.95f, 0.97f, 1);
        var forest = new Vector4(0.20f, 0.30f, 0.16f, 1);
        for (int iz = 0; iz < n; iz++)
            for (int ix = 0; ix < n; ix++)
            {
                float x = ix * Terrain.GridSpacing - half, z = iz * Terrain.GridSpacing - half;
                float h = heights[iz * n + ix];
                float hl = heights[iz * n + Math.Max(ix - 1, 0)], hr = heights[iz * n + Math.Min(ix + 1, n - 1)];
                float hd = heights[Math.Max(iz - 1, 0) * n + ix], hu = heights[Math.Min(iz + 1, n - 1) * n + ix];
                var normal = Vector3.Normalize(new Vector3(hl - hr, 2 * Terrain.GridSpacing, hd - hu));
                float slope = 1 - normal.Y;
                float noise = Terrain.Fbm(x * 0.0021f, z * 0.0021f);
                float patch = Terrain.Fbm(x * 0.0007f + 40, z * 0.0007f - 9);
                var c = Vector4.Lerp(grassA, grassB, noise);
                c = Vector4.Lerp(c, dry, M.SmoothStep(0.55f, 0.75f, patch) * 0.6f);
                c = Vector4.Lerp(c, forest, M.SmoothStep(0.5f, 0.62f, Terrain.Fbm(x * 0.0012f - 7, z * 0.0012f + 3)) * M.SmoothStep(30, 120, h) * (1 - M.SmoothStep(500, 800, h)));
                c = Vector4.Lerp(c, rock, MathF.Max(M.SmoothStep(450, 800, h), M.SmoothStep(0.25f, 0.45f, slope)));
                c = Vector4.Lerp(c, snow, M.SmoothStep(1_050, 1_350, h + noise * 120) * (1 - M.SmoothStep(0.45f, 0.65f, slope)));
                // airport grass is mown: slightly lighter, stripes along the runway
                float dAirport = MathF.Max(MathF.Abs(x) - 600, MathF.Abs(z) - 1_900);
                if (dAirport < 0) c = Vector4.Lerp(c, new Vector4(0.42f, 0.55f, 0.27f, 1), 0.6f);
                m.Add(new Vector3(x, h, z), normal, new Vector2(x, z) / 35f, c);
            }
        for (int iz = 0; iz < n - 1; iz++)
            for (int ix = 0; ix < n - 1; ix++)
            {
                uint a = (uint)(iz * n + ix), b = a + 1, c = a + (uint)n, d = c + 1;
                m.Tri(a, c, b); m.Tri(b, c, d);
            }
        return m;
    }

    // ------------------------------------------------------------ pavement

    static IEnumerable<MeshData> BuildPavement()
    {
        float L = Airport.RunwayLength, W = Airport.RunwayWidth;
        var runway = new MeshData("runway") { Texture = TextureId.Asphalt, Specular = 0.12f, Shininess = 18 };
        runway.GroundRect(0, 0, W + 15, L + 120, 0.02f, new Vector4(0.30f, 0.31f, 0.30f, 1), uvScale: 14);  // shoulders + blast pads
        runway.GroundRect(0, 0, W, L, 0.04f, RunwayAsphalt, uvScale: 9);
        yield return runway;

        var taxi = new MeshData("taxiways") { Texture = TextureId.Asphalt, Specular = 0.1f, Shininess = 16 };
        float tx = Airport.TaxiwayX, tw = Airport.TaxiwayWidth;
        taxi.GroundRect(tx, 0, tw, L + 40, 0.03f, TaxiAsphalt, uvScale: 9);
        foreach (float z in Airport.ConnectorZ)
        {
            taxi.GroundRect(tx / 2, z, tx - tw / 2 + 2, tw, 0.031f, TaxiAsphalt, uvScale: 9);
            // fillets toward the runway
            foreach (float s in new[] { -1f, 1f })
                taxi.GroundQuad(new Vector3(W / 2, 0.032f, z + s * (tw / 2 + 28)), new Vector3(W / 2 + 30, 0.032f, z + s * tw / 2),
                                new Vector3(W / 2 + 30, 0.032f, z), new Vector3(W / 2, 0.032f, z), TaxiAsphalt, 9);
        }
        yield return taxi;

        var apron = new MeshData("apron") { Texture = TextureId.Concrete, Specular = 0.08f };
        apron.GroundRect(Airport.TerminalX - 125, 0, 230, 760, 0.03f, Concrete, uvScale: 25);
        apron.GroundRect((tx + Airport.TerminalX - 240) / 2 + 6, 0, Airport.TerminalX - 240 - tx + 4, 120, 0.031f, Concrete, uvScale: 25);
        yield return apron;
    }

    static Image BuildConcrete()
    {
        var img = Image.Noise(256, new Vector4(0.86f, 0.86f, 0.84f, 1), new Vector4(1.08f, 1.08f, 1.06f, 1), 5, 3);
        var joint = new Vector4(0.62f, 0.62f, 0.60f, 1);
        img.FillRect(0, 0, 256, 2, joint); img.FillRect(0, 0, 2, 256, joint);
        img.FillRect(0, 127, 256, 128, joint); img.FillRect(127, 0, 128, 256, joint);
        return img;
    }

    // ------------------------------------------------------------ markings (geometry, crisp at any distance)

    static MeshData BuildMarkings()
    {
        var m = new MeshData("markings") { Decal = true, Specular = 0.05f };
        float L = Airport.RunwayLength, W = Airport.RunwayWidth, half = L / 2;
        const float y = 0.06f;
        // Edge lines and centreline dashes (30 m painted, 20 m gap)
        m.GroundRect(-W / 2 + 0.6f, 0, 0.9f, L, y, Paint);
        m.GroundRect(W / 2 - 0.6f, 0, 0.9f, L, y, Paint);
        for (float z = -half + 130; z < half - 130; z += 50) m.GroundRect(0, z + 15, 0.9f, 30, y, Paint);

        foreach (var (thresholdZ, dir, designator) in new[] { (half, -1f, "36"), (-half, 1f, "18") })
        {
            float heading = dir < 0 ? 0 : MathF.PI;       // text upright for aircraft approaching that end
            // Piano keys: 8 stripes, 30 m long, starting 6 m in from the threshold
            float zKeys = thresholdZ + dir * (6 + 15);
            for (int k = 0; k < 8; k++)
            {
                float x = -W / 2 + 4 + k * 5.1f + (k >= 4 ? 3.6f : 0);
                m.GroundRect(x + 0.9f, zKeys, 1.8f, 30, y, Paint);
            }
            m.GroundRect(0, thresholdZ + dir * 1.5f, W - 1, 1.6f, y, Paint);    // threshold bar
            // Designator, 9 m tall, 6 m wide digits
            DrawNumber(m, designator, 0, thresholdZ + dir * 58, 9, heading, y);
            // Aiming point (400 m) and touchdown-zone bars (every 150 m to 900 m)
            foreach (float s in new[] { -1f, 1f })
            {
                m.GroundRect(s * 10.5f, thresholdZ + dir * 420, 9, 45, y, Paint);
                foreach (float d in new[] { 150f, 300f, 600f, 750f, 900f })
                {
                    int bars = d <= 300 ? 3 : d <= 600 ? 2 : 1;
                    for (int b = 0; b < bars; b++) m.GroundRect(s * (6 + b * 3), thresholdZ + dir * (d + 11), 1.8f, 22, y, Paint);
                }
            }
        }
        // Taxiway centrelines and hold-short markings
        float tx = Airport.TaxiwayX;
        m.GroundRect(tx, 0, 0.45f, L + 30, y, Yellow);
        foreach (float z in Airport.ConnectorZ)
        {
            m.GroundRect(tx / 2 + 12, z, tx - 24, 0.45f, y, Yellow);
            float hx = W / 2 + 75;
            for (int k = 0; k < 4; k++)
            {
                float xx = hx + k * 0.9f;
                if (k < 2) m.GroundRect(xx, z, 0.3f, Airport.TaxiwayWidth - 2, y, Yellow);
                else for (float dz = -10; dz < 10; dz += 2) m.GroundRect(xx, z + dz + 0.5f, 0.3f, 1, y, Yellow);
            }
        }
        // Apron stand lead-in lines
        for (float z = -300; z <= 300; z += 100)
        {
            m.GroundRect(Airport.TerminalX - 85, z, 110, 0.35f, y, Yellow);
            m.GroundRect(Airport.TerminalX - 32, z, 4, 0.35f, y, Paint);
        }
        return m;
    }

    /// <summary>Block digits built from rectangles (runway-paint style), centred at (cx, cz).</summary>
    static void DrawNumber(MeshData m, string text, float cx, float cz, float height, float heading, float y)
    {
        float w = height * 0.62f, t = height * 0.13f, gap = height * 0.25f;
        float total = text.Length * w + (text.Length - 1) * gap;
        var rot = Matrix3x2.CreateRotation(-heading);
        for (int i = 0; i < text.Length; i++)
        {
            float ox = -total / 2 + i * (w + gap) + w / 2;
            foreach (var (sx, sz, sw, sh) in DigitSegments(text[i], w, height, t))
            {
                // digit local: x right, z "up the page" = toward the far end of the runway (−z for 36)
                var p = Vector2.Transform(new Vector2(ox + sx, -sz), rot);
                m.GroundRect(cx + p.X, cz + p.Y, sw, sh, y, Paint, heading);
            }
        }
    }

    static IEnumerable<(float x, float z, float w, float h)> DigitSegments(char d, float w, float h, float t)
    {
        float hw = w / 2, hh = h / 2;
        var top = (0f, hh - t / 2, w, t); var mid = (0f, 0f, w, t); var bot = (0f, -hh + t / 2, w, t);
        var ul = (-hw + t / 2, hh / 2, t, hh); var ur = (hw - t / 2, hh / 2, t, hh);
        var ll = (-hw + t / 2, -hh / 2, t, hh); var lr = (hw - t / 2, -hh / 2, t, hh);
        return d switch
        {
            '0' => new[] { top, bot, ul, ur, ll, lr },
            '1' => new[] { (0f, 0f, t, h) },
            '2' => new[] { top, ur, mid, ll, bot },
            '3' => new[] { top, ur, mid, lr, bot },
            '4' => new[] { ul, ur, mid, lr },
            '5' => new[] { top, ul, mid, lr, bot },
            '6' => new[] { top, ul, mid, ll, lr, bot },
            '7' => new[] { top, ur, lr },
            '8' => new[] { top, ul, ur, mid, ll, lr, bot },
            '9' => new[] { top, ul, ur, mid, lr, bot },
            _ => Array.Empty<(float, float, float, float)>(),
        };
    }

    // ------------------------------------------------------------ buildings

    static MeshData BuildBuildings()
    {
        var m = new MeshData("buildings") { Specular = 0.25f, Shininess = 30 };
        float tX = Airport.TerminalX;
        var wall = new Vector4(0.86f, 0.84f, 0.80f, 1);
        var glass = new Vector4(0.16f, 0.27f, 0.36f, 1);
        var roof = new Vector4(0.55f, 0.57f, 0.58f, 1);
        // Terminal: base, glass curtain wall facing the apron, roof
        m.Box(new Vector3(tX, 7, 0), new Vector3(46, 14, 560), wall);
        m.Box(new Vector3(tX - 23.2f, 8.5f, 0), new Vector3(0.6f, 8, 540), glass);
        m.Box(new Vector3(tX, 14.6f, 0), new Vector3(52, 1.2f, 570), roof);
        // Jet bridges
        for (float z = -300; z <= 300; z += 100)
        {
            m.Box(new Vector3(tX - 38, 5.2f, z + 14), new Vector3(30, 3.2f, 3.4f), new Vector4(0.78f, 0.79f, 0.80f, 1));
            m.Box(new Vector3(tX - 52, 2.6f, z + 14), new Vector3(1.2f, 5.2f, 1.2f), new Vector4(0.4f, 0.4f, 0.42f, 1));
        }
        // Hangars with arched roofs
        foreach (float z in new[] { -720f, 720f })
        {
            m.Box(new Vector3(tX - 10, 9, z), new Vector3(80, 18, 100), new Vector4(0.70f, 0.73f, 0.75f, 1));
            // Shallow arch: a large-radius cylinder mostly buried inside the hangar walls.
            m.Lathe(new Vector3(tX - 50, -17, z), MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitX),
                new[] { new Vector2(0, 50), new Vector2(80, 50) }, 48, (_, _) => new Vector4(0.62f, 0.66f, 0.70f, 1));
        }
        // Control tower
        var tp = Airport.TowerPosition;
        m.Lathe(new Vector3(tp.X, 0, tp.Z), MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitY),
            new[] { new Vector2(0, 7), new Vector2(3, 5), new Vector2(46, 3.6f), new Vector2(50, 6.5f) }, 20, (_, _) => wall);
        m.Lathe(new Vector3(tp.X, 50, tp.Z), MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitY),
            new[] { new Vector2(0, 6.5f), new Vector2(6, 8.2f), new Vector2(6.2f, 8.4f), new Vector2(7.5f, 0.1f) }, 20,
            (i, _) => i == 0 ? glass : roof);
        // Apron light masts
        for (float z = -300; z <= 300; z += 150) m.Cylinder(new Vector3(tX - 150, 0, z), new Vector3(tX - 150, 24, z), 0.35f, 8, new Vector4(0.6f, 0.6f, 0.62f, 1));
        // Fire station, fuel farm, car park
        m.Box(new Vector3(tX - 40, 5, 1_150), new Vector3(40, 10, 30), new Vector4(0.75f, 0.25f, 0.2f, 1));
        for (int k = 0; k < 4; k++)
            m.Lathe(new Vector3(tX + 80 + k * 28, 0, -1_150), MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitY),
                new[] { new Vector2(0, 11), new Vector2(12, 11), new Vector2(13, 0.1f) }, 18, (_, _) => new Vector4(0.88f, 0.88f, 0.86f, 1));
        // Town blocks east of the airport
        var rng = new Random(7);
        for (int i = 0; i < 160; i++)
        {
            float x = 1_400 + (float)rng.NextDouble() * 3_200, z = -2_500 + (float)rng.NextDouble() * 5_000;
            float ground = Terrain.Height(x, z);
            if (ground > 40) continue;
            float h = 6 + (float)Math.Pow(rng.NextDouble(), 3) * 45;
            float bw = 14 + (float)rng.NextDouble() * 26, bl = 14 + (float)rng.NextDouble() * 30;
            float shade = 0.6f + (float)rng.NextDouble() * 0.3f;
            m.Box(new Vector3(x, ground + h / 2, z), new Vector3(bw, h, bl), new Vector4(shade, shade * 0.97f, shade * 0.92f, 1));
        }
        m.RecalculateNormals(0);
        return m;
    }

    static MeshData BuildTrees()
    {
        var m = new MeshData("trees") { Specular = 0.02f, CastsShadow = false };
        var rng = new Random(11);
        int placed = 0;
        for (int i = 0; i < 6_000 && placed < 1_400; i++)
        {
            float x = -9_000 + (float)rng.NextDouble() * 18_000, z = -12_000 + (float)rng.NextDouble() * 24_000;
            if (MathF.Abs(x) < 700 && MathF.Abs(z) < 2_400) continue;             // keep the airfield clear
            if (x > 1_300 && x < 4_700 && MathF.Abs(z) < 2_600) continue;           // town
            float h0 = Terrain.Height(x, z);
            if (h0 > 650) continue;
            if (Terrain.Fbm(x * 0.0012f - 7, z * 0.0012f + 3) < 0.5f && rng.NextDouble() > 0.15) continue;
            float h = 9 + (float)rng.NextDouble() * 10, r = h * 0.32f;
            var green = new Vector4(0.13f + (float)rng.NextDouble() * 0.08f, 0.24f + (float)rng.NextDouble() * 0.1f, 0.11f, 1);
            m.Lathe(new Vector3(x, h0, z), MeshData.RotationFromTo(Vector3.UnitZ, Vector3.UnitY),
                new[] { new Vector2(0, 0.25f), new Vector2(h * 0.25f, 0.25f), new Vector2(h * 0.25f, r), new Vector2(h * 0.6f, r * 0.75f), new Vector2(h, 0.05f) },
                6, (k, _) => k < 2 ? new Vector4(0.25f, 0.18f, 0.12f, 1) : green);
            placed++;
        }
        return m;
    }
}
