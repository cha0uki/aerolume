using System.Numerics;
using Aerolume.Core.Avionics;

namespace Aerolume.Core.Meshes;

/// <summary>
/// Procedural twin-jet flight deck built around the captain's eye point (body frame: x right, y up, −z forward).
/// Six display units in the usual Boeing arrangement, glareshield with MCP, pedestal, yokes, overhead panel,
/// framed windshield and side windows. The first officer's side mirrors the captain's.
/// </summary>
public static class CockpitBuilder
{
    // Colours (authored roughly in sRGB; the shader squares them)
    static readonly Vector4 PanelGrey = new(0.43f, 0.47f, 0.50f, 1);     // instrument panels
    static readonly Vector4 PanelDark = new(0.30f, 0.33f, 0.35f, 1);
    static readonly Vector4 Glare = new(0.09f, 0.09f, 0.10f, 1);         // glareshield coaming
    static readonly Vector4 Bezel = new(0.11f, 0.12f, 0.13f, 1);
    static readonly Vector4 Glass = new(0.02f, 0.025f, 0.03f, 1);        // switched-off display
    static readonly Vector4 Lining = new(0.66f, 0.66f, 0.63f, 1);        // walls and ceiling
    static readonly Vector4 Frame = new(0.50f, 0.52f, 0.53f, 1);         // window frames
    static readonly Vector4 Floor = new(0.16f, 0.17f, 0.19f, 1);
    static readonly Vector4 Black = new(0.04f, 0.04f, 0.045f, 1);
    static readonly Vector4 Knob = new(0.07f, 0.07f, 0.08f, 1);
    static readonly Vector4 White = new(0.85f, 0.85f, 0.82f, 1);
    static readonly Vector4 Amber = new(0.95f, 0.62f, 0.12f, 1);
    static readonly Vector4 Seat = new(0.18f, 0.19f, 0.22f, 1);

    const float PanelTilt = 0.21f;           // main panel leans back (rad)
    const float DuSize = 0.205f, DuBezel = 0.25f, IsfdSize = 0.085f;

    /// <summary>Main panel frame: centre, right, up (along the panel) and normal (toward the crew).</summary>
    readonly record struct PanelFrame(Vector3 C, Vector3 X, Vector3 U, Vector3 N)
    {
        public Vector3 At(float x, float v, float d = 0) => C + X * x + U * v + N * d;
        public Quaternion Rot => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -PanelTilt);
    }

    static PanelFrame Panel(Vector3 eye)
    {
        var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -PanelTilt);
        return new PanelFrame(new Vector3(0, eye.Y - 0.47f, eye.Z - 0.80f), Vector3.UnitX,
            Vector3.Transform(Vector3.UnitY, rot), Vector3.Transform(Vector3.UnitZ, rot));
    }

    /// <summary>Display unit slots: x and v (along the panel) of each display centre.</summary>
    static IEnumerable<(float x, float v, DisplayId? live, bool small)> DisplaySlots(Vector3 eye)
    {
        float cx = eye.X;                                  // captain (negative x)
        yield return (cx - 0.14f, 0.07f, DisplayId.Pfd, false);           // captain PFD
        yield return (cx + 0.14f, 0.07f, DisplayId.Nd, false);            // captain ND
        yield return (0, 0.07f, DisplayId.Eicas, false);                  // upper DU (engines)
        yield return (0, -0.215f, DisplayId.LowerDu, false);              // lower DU (blank unless MFD SYS)
        yield return (-cx - 0.14f, 0.07f, DisplayId.Nd, false);           // F/O ND
        yield return (-cx + 0.14f, 0.07f, DisplayId.Pfd, false);          // F/O PFD
        yield return (-0.197f, 0.11f, DisplayId.Isfd, true);              // standby (ISFD)
    }

    public static MeshData Build(Vector3 eye)
    {
        var m = new MeshData("cockpit") { Specular = 0.12f, Shininess = 20 };
        float ey = eye.Y, ez = eye.Z, cx = eye.X;
        float floorY = ey - 1.25f, sill = ey - 0.10f, winTop = ey + 0.40f, ceil = ey + 0.56f;
        float wall = 1.02f, front = ez - 1.28f, back = ez + 1.35f;
        var p = Panel(eye);

        // ---------------- shell
        Quad(m, new(-wall, floorY, front), new(wall, floorY, front), new(wall, floorY, back), new(-wall, floorY, back), Floor);
        Quad(m, new(-wall, floorY, back), new(wall, floorY, back), new(wall, ceil, back), new(-wall, ceil, back), Lining);
        Quad(m, new(-wall, ceil, ez - 0.86f), new(wall, ceil, ez - 0.86f), new(wall, ceil, back), new(-wall, ceil, back), Lining);
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * wall;
            Quad(m, new(x, floorY, front), new(x, floorY, back), new(x, sill, back), new(x, sill, front), Lining);   // below the sill
            Quad(m, new(x, winTop, ez - 0.86f), new(x, winTop, back), new(x, ceil, back), new(x, ceil, ez - 0.86f), Lining);
            Quad(m, new(x, sill, ez + 0.42f), new(x, sill, back), new(x, winTop, back), new(x, winTop, ez + 0.42f), Lining);  // behind the windows
            // corner between the slanted windshield and the side window
            Tri(m, new(x, sill, front), new(x, sill, ez - 0.86f), new(x, winTop, ez - 0.86f), Frame);
            // side window frames (posts) and sill
            m.Cylinder(new(x, sill, ez - 0.86f), new(x, winTop, ez - 0.86f), 0.045f, 8, Frame);
            m.Cylinder(new(x, sill, ez - 0.22f), new(x, winTop, ez - 0.22f), 0.035f, 8, Frame);
            m.Cylinder(new(x, sill, ez + 0.42f), new(x, winTop, ez + 0.42f), 0.04f, 8, Frame);
            m.Box(new(x - s * 0.06f, sill - 0.02f, (front + back) * 0.5f), new(0.14f, 0.05f, back - front), Lining);
            m.Box(new(x - s * 0.02f, winTop + 0.02f, ez - 0.22f), new(0.05f, 0.05f, 1.30f), Frame);
            // side consoles with tiller and a map light
            m.Box(new(x - s * 0.17f, ey - 0.58f, ez - 0.05f), new(0.30f, 0.06f, 1.0f), PanelDark);
            m.Box(new(x - s * 0.17f, ey - 0.86f, ez - 0.05f), new(0.30f, 0.52f, 1.0f), Lining);
        }
        // windshield frame: bottom on the coaming, top at the header, posts at the centre and corners
        float wsBotZ = front + 0.02f, wsTopZ = ez - 0.86f;
        float ysb = ey - 0.07f;
        foreach (float x in new[] { -wall, -0.62f, 0f, 0.62f, wall })
            m.Cylinder(new(x, ysb, wsBotZ), new(x, winTop, wsTopZ), x == 0 ? 0.035f : 0.05f, 8, Frame);
        m.Cylinder(new(-wall, winTop, wsTopZ), new(wall, winTop, wsTopZ), 0.05f, 8, Frame);
        // header above the windshield, sloping up to the ceiling
        Quad(m, new(-wall, winTop, wsTopZ), new(wall, winTop, wsTopZ), new(wall, ceil, wsTopZ + 0.02f), new(-wall, ceil, wsTopZ + 0.02f), Lining);
        // nose below the coaming, ahead of the panel
        Quad(m, new(-wall, floorY, front), new(wall, floorY, front), new(wall, ysb, front), new(-wall, ysb, front), Black);

        // ---------------- glareshield and MCP
        float gTop = ey - 0.07f, gBot = ey - 0.20f, gAft = ez - 0.60f;
        Quad(m, new(-wall, gTop, front), new(wall, gTop, front), new(wall, gTop, gAft), new(-wall, gTop, gAft), Glare);
        Quad(m, new(-wall, gBot, gAft), new(wall, gBot, gAft), new(wall, gTop, gAft), new(-wall, gTop, gAft), Glare);
        Quad(m, new(-wall, gBot, gAft), new(wall, gBot, gAft), new(wall, gBot, p.At(0, 0.30f).Z), new(-wall, gBot, p.At(0, 0.30f).Z), Glare);
        float mz = gAft + 0.012f, my = (gTop + gBot) * 0.5f;
        m.Box(new(0, my, mz), new(0.98f, 0.105f, 0.02f), PanelGrey);                                // MCP
        foreach (float x in new[] { -0.39f, -0.25f, -0.08f, 0.10f, 0.27f })                       // readout windows
            m.Box(new(x, my + 0.018f, mz + 0.012f), new(0.07f, 0.024f, 0.006f), Black);
        foreach (float x in new[] { -0.39f, -0.25f, -0.08f, 0.10f, 0.27f, 0.40f })                // selector knobs
            m.Cylinder(new(x, my - 0.025f, mz + 0.01f), new(x, my - 0.025f, mz + 0.035f), 0.014f, 10, Knob);
        for (int i = 0; i < 12; i++)                                                                // mode buttons
            m.Box(new(-0.45f + i * 0.08f, my + 0.042f, mz + 0.012f), new(0.035f, 0.012f, 0.008f), White);
        foreach (float s in new[] { -1f, 1f })
        {
            m.Box(new(s * 0.75f, my, mz), new(0.36f, 0.105f, 0.02f), PanelGrey);                    // EFIS control panels
            m.Cylinder(new(s * 0.68f, my - 0.01f, mz + 0.01f), new(s * 0.68f, my - 0.01f, mz + 0.035f), 0.018f, 10, Knob);
            m.Cylinder(new(s * 0.82f, my - 0.01f, mz + 0.01f), new(s * 0.82f, my - 0.01f, mz + 0.035f), 0.018f, 10, Knob);
            m.Box(new(s * 0.75f, my + 0.035f, mz + 0.012f), new(0.22f, 0.012f, 0.008f), White);
            m.Box(new(s * 0.94f, gBot - 0.03f, gAft + 0.01f), new(0.06f, 0.03f, 0.02f), Amber);   // master caution
        }

        // ---------------- main instrument panel
        float pw = 2 * wall - 0.02f;
        m.Box(p.At(0, -0.03f, -0.02f), new(pw, 0.68f, 0.04f), PanelGrey, p.Rot);
        foreach (var (x, v, live, small) in DisplaySlots(eye))
        {
            float b = small ? IsfdSize + 0.03f : DuBezel, g = small ? IsfdSize : DuSize;
            m.Box(p.At(x, v, 0.015f), new(b, b, 0.03f), Bezel, p.Rot);
            if (live == null) m.Box(p.At(x, v, 0.031f), new(g, g, 0.002f), Glass, p.Rot);
            if (!small)
                for (int k = 0; k < 4; k++)                                                          // bezel buttons
                    m.Box(p.At(x - b * 0.5f + 0.01f, v + 0.08f - k * 0.05f, 0.032f), new(0.01f, 0.02f, 0.006f), PanelDark, p.Rot);
        }
        // clocks, autobrake and the landing gear lever
        foreach (float s in new[] { -1f, 1f })
        {
            m.Box(p.At(s * 0.93f, 0.07f, 0.01f), new(0.07f, 0.07f, 0.02f), Black, p.Rot);
            m.Box(p.At(s * 0.88f, -0.21f, 0.01f), new(0.16f, 0.12f, 0.02f), PanelDark, p.Rot);
        }
        m.Box(p.At(0.27f, -0.17f, 0.012f), new(0.10f, 0.20f, 0.02f), PanelDark, p.Rot);
        m.Cylinder(p.At(0.27f, -0.12f, 0.02f), p.At(0.27f, -0.12f, 0.11f), 0.008f, 8, White);
        m.Cylinder(p.At(0.25f, -0.12f, 0.11f), p.At(0.29f, -0.12f, 0.11f), 0.022f, 12, White);     // wheel-shaped knob
        for (int i = 0; i < 3; i++) m.Box(p.At(-0.20f + i * 0.0f, -0.08f - i * 0.045f, 0.012f), new(0.07f, 0.03f, 0.01f), i == 0 ? Amber : PanelDark, p.Rot);
        // knee panel down to the floor
        var pb = p.At(0, -0.37f);
        Quad(m, new(-wall, pb.Y, pb.Z), new(wall, pb.Y, pb.Z), new(wall, floorY, pb.Z + 0.12f), new(-wall, floorY, pb.Z + 0.12f), PanelDark);

        // ---------------- pedestal and throttle quadrant
        float pedTop = ey - 0.64f;
        m.Box(new(0, (pedTop + floorY) * 0.5f, ez - 0.25f), new(0.50f, pedTop - floorY, 1.05f), PanelDark);
        m.Box(new(0, pedTop + 0.07f, ez - 0.55f), new(0.44f, 0.14f, 0.34f), PanelGrey);              // throttle quadrant
        foreach (float x in new[] { -0.055f, 0.055f })                                               // thrust levers
        {
            var a = new Vector3(x, pedTop + 0.12f, ez - 0.58f);
            var t = new Vector3(x, pedTop + 0.30f, ez - 0.48f);
            m.Cylinder(a, t, 0.011f, 8, Black);
            m.Box(t + new Vector3(0, 0.012f, 0), new(0.05f, 0.03f, 0.035f), Black);
            m.Cylinder(t + new Vector3(0, -0.04f, 0.035f), t + new Vector3(0, -0.04f, 0.06f), 0.006f, 6, Black);  // reverser handle
        }
        m.Cylinder(new(-0.17f, pedTop + 0.12f, ez - 0.55f), new(-0.17f, pedTop + 0.24f, ez - 0.50f), 0.008f, 6, PanelDark); // speedbrake
        m.Box(new(-0.17f, pedTop + 0.245f, ez - 0.50f), new(0.06f, 0.02f, 0.03f), White);
        m.Cylinder(new(0.17f, pedTop + 0.12f, ez - 0.55f), new(0.17f, pedTop + 0.22f, ez - 0.52f), 0.008f, 6, PanelDark);    // flap lever
        m.Box(new(0.17f, pedTop + 0.23f, ez - 0.52f), new(0.05f, 0.03f, 0.035f), White);
        m.Cylinder(new(-0.225f, pedTop + 0.10f, ez - 0.50f), new(-0.24f, pedTop + 0.10f, ez - 0.50f), 0.06f, 16, Black);    // trim wheels
        m.Cylinder(new(0.225f, pedTop + 0.10f, ez - 0.50f), new(0.24f, pedTop + 0.10f, ez - 0.50f), 0.06f, 16, Black);
        for (int r = 0; r < 5; r++)                                                                     // radio and FMC panels
        {
            float z = ez - 0.30f + r * 0.13f;
            m.Box(new(0, pedTop + 0.006f, z), new(0.46f, 0.012f, 0.115f), PanelGrey);
            m.Box(new(-0.09f, pedTop + 0.014f, z), new(0.13f, 0.006f, 0.035f), Black);
            m.Box(new(0.09f, pedTop + 0.014f, z), new(0.13f, 0.006f, 0.035f), Black);
            m.Cylinder(new(0, pedTop + 0.012f, z), new(0, pedTop + 0.035f, z), 0.012f, 8, Knob);
        }
        foreach (float s in new[] { -1f, 1f })                                                         // FMC keyboards / CDUs
        {
            var c = new Vector3(s * 0.17f, pedTop + 0.02f, ez - 0.75f);
            m.Box(c, new(0.15f, 0.03f, 0.20f), PanelGrey, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.6f));
        }

        // ---------------- control columns and yokes
        foreach (float x in new[] { cx, -cx })
        {
            float yz = ez - 0.47f, yy = ey - 0.56f;
            m.Cylinder(new(x, floorY, yz - 0.05f), new(x, yy - 0.04f, yz), 0.035f, 10, PanelDark);
            m.Box(new(x, yy, yz + 0.005f), new(0.09f, 0.08f, 0.06f), Black);
            m.Cylinder(new(x - 0.17f, yy - 0.01f, yz + 0.02f), new(x + 0.17f, yy - 0.01f, yz + 0.02f), 0.018f, 10, Black);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Cylinder(new(x + s * 0.17f, yy - 0.01f, yz + 0.02f), new(x + s * 0.19f, yy + 0.12f, yz + 0.03f), 0.022f, 10, Black);
                m.Box(new(x + s * 0.19f, yy + 0.125f, yz + 0.03f), new(0.04f, 0.02f, 0.04f), Black);
            }
            m.Box(new(x, yy + 0.02f, yz + 0.04f), new(0.08f, 0.05f, 0.005f), White);               // checklist clip
            // rudder pedals
            foreach (float s in new[] { -1f, 1f })
                m.Box(new(x + s * 0.13f, floorY + 0.15f, ez - 0.95f), new(0.09f, 0.22f, 0.03f), PanelDark,
                      Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.5f));
            // seat (back and headrest behind the eye, cushion below)
            m.Box(new(x, ey - 0.75f, ez + 0.05f), new(0.52f, 0.12f, 0.52f), Seat);
            m.Box(new(x, ey - 0.25f, ez + 0.36f), new(0.50f, 0.85f, 0.12f), Seat, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.15f));
            m.Box(new(x, ey + 0.20f, ez + 0.42f), new(0.28f, 0.18f, 0.10f), Seat);
        }

        // ---------------- overhead panel
        var oA = new Vector3(0, ceil - 0.06f, ez - 0.62f);
        var oB = new Vector3(0, ceil - 0.005f, ez + 0.45f);
        var oDir = Vector3.Normalize(oB - oA);
        float oLen = Vector3.Distance(oA, oB), oTilt = MathF.Atan2(oB.Y - oA.Y, oB.Z - oA.Z);
        var oRot = Quaternion.CreateFromAxisAngle(Vector3.UnitX, oTilt);
        m.Box((oA + oB) * 0.5f, new(1.0f, 0.03f, oLen), PanelGrey, oRot);
        var oNormal = Vector3.Transform(-Vector3.UnitY, oRot);
        for (int r = 0; r < 9; r++)
            for (int c = 0; c < 7; c++)
            {
                var pos = oA + oDir * (0.08f + r * (oLen - 0.16f) / 8) + new Vector3(-0.42f + c * 0.14f, 0, 0) + oNormal * 0.018f;
                int k = (r * 7 + c * 3) % 5;
                if (k == 0) m.Box(pos, new(0.08f, 0.006f, 0.04f), Black, oRot);                          // annunciator / readout
                else if (k == 1) m.Cylinder(pos, pos + oNormal * 0.025f, 0.012f, 8, Knob);                 // rotary knob
                else if (k == 2) m.Box(pos, new(0.05f, 0.006f, 0.03f), (r + c) % 4 == 0 ? Amber : White, oRot);  // lights
                else { m.Cylinder(pos, pos + oNormal * 0.03f, 0.004f, 6, White); m.Cylinder(pos + new Vector3(0.04f, 0, 0), pos + new Vector3(0.04f, 0, 0) + oNormal * 0.03f, 0.004f, 6, White); }  // toggles
                if (c < 6 && r % 3 == 0) m.Box(pos + new Vector3(0.07f, 0, 0) - oNormal * 0.004f, new(0.004f, 0.004f, 0.10f), White, oRot);  // panel division lines
            }
        // circuit breaker panel behind the captain
        m.Box(new(-wall + 0.01f, ey - 0.10f, ez + 0.95f), new(0.02f, 0.5f, 0.6f), PanelDark);
        for (int i = 0; i < 40; i++)
            m.Cylinder(new(-wall + 0.02f, ey + 0.1f - (i / 8) * 0.09f, ez + 0.72f + (i % 8) * 0.065f), new(-wall + 0.04f, ey + 0.1f - (i / 8) * 0.09f, ez + 0.72f + (i % 8) * 0.065f), 0.008f, 6, Black);
        return m;
    }

    /// <summary>Textured quads for the live displays, a hair in front of their glass.</summary>
    public static List<MeshData> Screens(Vector3 eye)
    {
        var p = Panel(eye);
        var list = new List<MeshData>();
        foreach (var (x, v, live, small) in DisplaySlots(eye))
        {
            if (live is not { } id) continue;
            float h = (small ? IsfdSize : DuSize) * 0.5f;
            var m = new MeshData("screen-" + id) { Display = (int)id, Specular = 0.5f, Shininess = 90 };
            uint a = m.Add(p.At(x - h, v + h, 0.032f), p.N, new Vector2(0, 0), Vector4.One);
            uint b = m.Add(p.At(x + h, v + h, 0.032f), p.N, new Vector2(1, 0), Vector4.One);
            uint c = m.Add(p.At(x + h, v - h, 0.032f), p.N, new Vector2(1, 1), Vector4.One);
            uint d = m.Add(p.At(x - h, v - h, 0.032f), p.N, new Vector2(0, 1), Vector4.One);
            m.Quad(a, b, c, d);
            list.Add(m);
        }
        return list;
    }

    static void Quad(MeshData m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 col)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        m.Quad(m.Add(a, n, Vector2.Zero, col), m.Add(b, n, Vector2.Zero, col), m.Add(c, n, Vector2.Zero, col), m.Add(d, n, Vector2.Zero, col));
    }

    static void Tri(MeshData m, Vector3 a, Vector3 b, Vector3 c, Vector4 col)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
        m.Tri(m.Add(a, n, Vector2.Zero, col), m.Add(b, n, Vector2.Zero, col), m.Add(c, n, Vector2.Zero, col));
    }
}
