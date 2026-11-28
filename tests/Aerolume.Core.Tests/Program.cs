// Headless flight-model and mesh checks. Run: dotnet run --project tests/Aerolume.Core.Tests
using System.Numerics;
using Aerolume.Core.Meshes;
using Aerolume.Core.Sim;
using Aerolume.Core.World;

int failures = 0;
void Check(bool ok, string msg) { Console.WriteLine((ok ? "  PASS " : "  FAIL ") + msg); if (!ok) failures++; }
void Report(string label, FlightModel m, float t)
{
    var tm = m.Telemetry;
    Console.WriteLine($"{label,-9} t={t,5:F1}s IAS={tm.IasKt,5:F1}kt ALT={tm.AltitudeFt,6:F0}ft VS={tm.VerticalSpeedFpm,6:F0} " +
                      $"PIT={tm.PitchDeg,5:F1} ROL={tm.RollDeg,5:F1} AOA={tm.AlphaDeg,5:F1} HDG={tm.HeadingDeg,5:F1} gnd={(tm.OnGround ? "Y" : "N")} {(tm.Crashed ? "CRASH " + tm.CrashReason : "")}");
}
const float dt = 1f / 60f;

foreach (var def in new[] { AircraftDefinition.B737_800, AircraftDefinition.B787_8, AircraftDefinition.AL220 })
foreach (var law in new[] { ControlLaw.Direct, ControlLaw.Assisted })
{
    Console.WriteLine($"=== {def.DisplayName}, control law: {law}");
    // 1. Parked
    {
        var m = new FlightModel(def.Config) { Law = law };
        m.PlaceOnGround(0, 1400, 0);
        for (int i = 0; i < 600; i++) m.Step(dt);
        Report("parked", m, 10);
        Check(m.Telemetry.GroundSpeedKt < 0.5f && MathF.Abs(m.Telemetry.VerticalSpeedFpm) < 20 && !m.Telemetry.Crashed, "parked aircraft at rest");
        Check(MathF.Abs(m.Telemetry.PitchDeg) < 2.5f, "parked pitch near level");
    }
    // 2. Takeoff and climb
    {
        var m = new FlightModel(def.Config) { Law = law };
        m.PlaceOnGround(0, 1400, 0);
        m.Controls.ParkingBrake = false; m.Controls.FlapIndex = def.Config.TakeoffFlap; m.Controls.Throttle = 1;
        float t = 0, liftoff = -1, dist = 0;
        while (t < 90)
        {
            var tm = m.Telemetry;
            if (tm.OnGround) m.Controls.Pitch = tm.IasKt > def.Config.RotateKt ? (tm.PitchDeg < 9 ? 0.8f : 0.05f) : 0;
            else
            {
                float k = law == ControlLaw.Direct ? 0.05f : 0.08f;
                m.Controls.Pitch = M.Clamp((12 - tm.PitchDeg) * k - (law == ControlLaw.Direct ? m.AngularVelocity.X * 2 : 0), -0.6f, 0.6f);
                m.Controls.Roll = M.Clamp(-tm.RollDeg * 0.05f, -0.5f, 0.5f);
                if (tm.RadarAltitudeFt > 200) m.Controls.GearDown = false;
                if (tm.IasKt > 200) m.Controls.FlapIndex = 0;
            }
            m.Step(dt); t += dt;
            if (liftoff < 0 && !m.Telemetry.OnGround && t > 5) { liftoff = t; dist = 1400 - m.Position.Z; Report("liftoff", m, t); }
            if (m.Telemetry.Crashed) break;
        }
        Report("climb", m, t);
        Check(liftoff > 20 && liftoff < 70, $"liftoff between 20 and 70 s ({liftoff:F1})");
        Check(dist > 900 && dist < 3000, $"liftoff distance plausible ({dist:F0} m)");
        Check(m.Telemetry.AltitudeFt > 1200 && !m.Telemetry.Crashed, "past 1200 ft within 90 s");
        Check(MathF.Abs(m.Telemetry.HeadingDeg - 0) < 5 || MathF.Abs(m.Telemetry.HeadingDeg - 360) < 5, "kept runway heading");
    }
    // 3. Hands-off stability
    {
        var m = new FlightModel(def.Config) { Law = law };
        m.Controls.GearDown = false; m.Controls.FlapIndex = 0; m.Controls.Throttle = 0.55f; m.Controls.ParkingBrake = false;
        m.PlaceInAir(new Vector3(0, 3000, 0), 90, 250, 3, 0, 0.55f);
        for (int i = 0; i < 60 * 60; i++) m.Step(dt);
        Report("handsoff", m, 60);
        Check(MathF.Abs(m.Telemetry.RollDeg) < 15 && MathF.Abs(m.Telemetry.PitchDeg) < 15 && !m.Telemetry.Crashed, "hands-off flight stays sane");
    }
    // 4. Approach and landing
    {
        var m = new FlightModel(def.Config) { Law = law };
        m.Controls.GearDown = true; m.Controls.FlapIndex = def.Config.FlapLabels.Length - 1; m.Controls.Throttle = 0.45f; m.Controls.ParkingBrake = false;
        float d = 3 * 1852;
        m.PlaceInAir(new Vector3(0, d * MathF.Tan(3 * M.Deg) + 3.2f, 1500 + d), 0, def.Config.ApproachKt + 4, 2, -3, def.Config.ApproachThrottle);
        float t = 0;
        while (t < 220)
        {
            var tm = m.Telemetry;
            if (!tm.OnGround)
            {
                float targetAlt = MathF.Max(m.Position.Z - 1300, 0) * MathF.Tan(3 * M.Deg);
                float targetVs = -760 + (targetAlt - tm.RadarAltitudeFt / Units.FtPerM) * 8;
                if (tm.RadarAltitudeFt < 30) targetVs = -150;
                float targetPitch = M.Clamp(2 + (targetVs - tm.VerticalSpeedFpm) * 0.004f, -5, 9);
                float k = law == ControlLaw.Direct ? 0.08f : 0.12f;
                m.Controls.Pitch = M.Clamp((targetPitch - tm.PitchDeg) * k - (law == ControlLaw.Direct ? m.AngularVelocity.X * 2 : 0), -0.7f, 0.7f);
                m.Controls.Roll = M.Clamp(-tm.RollDeg * 0.05f, -0.5f, 0.5f);
                m.Controls.Throttle = tm.RadarAltitudeFt < 25 ? 0 : M.Clamp(def.Config.ApproachThrottle + (def.Config.ApproachKt - tm.IasKt) * 0.03f, 0.05f, 1);
            }
            else { m.Controls.Throttle = 0; m.Controls.Pitch = 0; m.Controls.Brakes = 0.7f; m.Controls.Spoilers = true; }
            m.Step(dt); t += dt;
            if (tm.OnGround && tm.GroundSpeedKt < 2) break;
            if (m.Telemetry.Crashed) break;
        }
        Report("landed", m, t);
        if (m.Telemetry.LastTouchdownFpm is float td) Console.WriteLine($"  touchdown {td:F0} fpm");
        Check(!m.Telemetry.Crashed && m.Telemetry.OnGround, "landed without crashing");
    }
}

// Mesh sanity: no NaNs, indices in range, sizes reasonable
{
    Console.WriteLine("=== meshes");
    var plane = DreamlinerBuilder.Build();
    var small = AircraftMeshBuilder.Build();
    var b737 = Boeing737Builder.Build();
    var world = WorldMeshBuilder.Build();
    foreach (var mesh in new[] { plane.Fuselage, plane.Airframe, plane.Gear, plane.Cockpit, small.Fuselage, small.Airframe, b737.Fuselage, b737.Airframe, b737.Gear }.Concat(world.Meshes))
    {
        bool finite = mesh.Vertices.All(v => float.IsFinite(v.Position.X + v.Position.Y + v.Position.Z + v.Normal.X + v.Normal.Y + v.Normal.Z));
        bool inRange = mesh.Indices.All(i => i < mesh.Vertices.Count) && mesh.Indices.Count % 3 == 0;
        Check(finite && inRange && mesh.Vertices.Count > 0, $"{mesh.Name}: {mesh.Vertices.Count} vertices, {mesh.Indices.Count / 3} triangles");
    }
    Check(plane.Livery.Width == 4096 && small.Livery.Width == 2048 && world.Textures.Count == 3, "textures generated");
    Check(Airport.Lamps().Count > 200, $"airport lamps: {Airport.Lamps().Count}");
}

{
    Console.WriteLine("=== glTF loader");
    var dir = Path.Combine(Path.GetTempPath(), "aerolume-gltf-test"); Directory.CreateDirectory(dir);
    var floats = new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0 };
    var idx = new ushort[] { 0, 1, 2, 0 };
    var bin = new byte[36 + 8];
    Buffer.BlockCopy(floats, 0, bin, 0, 36); Buffer.BlockCopy(idx, 0, bin, 36, 8);
    File.WriteAllBytes(Path.Combine(dir, "t.bin"), bin);
    File.WriteAllText(Path.Combine(dir, "t.gltf"), """
{"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],
 "nodes":[{"mesh":0,"translation":[10,0,0],"scale":[2,2,2]}],
 "meshes":[{"primitives":[{"attributes":{"POSITION":0},"indices":1,"material":0}]}],
 "materials":[{"pbrMetallicRoughness":{"baseColorFactor":[0.25,0.5,1,1]}}],
 "buffers":[{"uri":"t.bin","byteLength":44}],
 "bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":36},{"buffer":0,"byteOffset":36,"byteLength":6}],
 "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[0,0,0],"max":[1,1,0]},
              {"bufferView":1,"componentType":5123,"count":3,"type":"SCALAR"}]}
""");
    var sc = GltfLoader.Load(Path.Combine(dir, "t.gltf"));
    var v = sc.Meshes[0].Vertices;
    Check(sc.Meshes.Count == 1 && sc.TriangleCount == 1, "glTF: one merged mesh, one triangle");
    Check(MathF.Abs(v[1].Position.X - 12) < 1e-4f && MathF.Abs(v[2].Position.Y - 2) < 1e-4f, "glTF: node scale + translation applied");
    Check(MathF.Abs(v[0].Color.X - 0.5f) < 1e-3f, "glTF: base colour stored for the shader's sRGB convention");
}

{
    Console.WriteLine("=== 737 displays (ported xpopengc)");
    var outDir = Environment.GetEnvironmentVariable("DISPLAY_PREVIEW_DIR") ?? "display-previews";
    Directory.CreateDirectory(outDir);
    var sim = new SimSession(AircraftDefinition.B737_800);
    sim.ResetOnApproach(3);
    for (int i = 0; i < 120; i++) sim.Update(1f / 60);
    var displays = new Aerolume.Core.Avionics.DisplaySet();
    displays.Update(sim, 1f / 60);
    foreach (var (name, canvas) in new[] { ("pfd", displays.PfdCanvas), ("eicas", displays.EicasCanvas), ("isfd", displays.IsfdCanvas) })
    {
        Check(canvas.Positions.Count > 300, $"{name}: {canvas.Positions.Count / 3} triangles");
        var rgba = Aerolume.Core.Avionics.CanvasRaster.Rasterize(canvas, 800, out int h);
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), Aerolume.Core.Avionics.CanvasRaster.EncodePng(rgba, 800, h));
    }
    Check(Aerolume.Core.Avionics.OpenGC.CMath.sprintf("%05.1f|%-4d|%3i|%s", 3.14159f, 7, 42, "ok") == "003.1|7   | 42|ok", "sprintf subset");
    var screensMeshes = Aerolume.Core.Meshes.CockpitBuilder.Screens(Aerolume.Core.Meshes.Boeing737Builder.Eye);
    Check(screensMeshes.Count == 4 && screensMeshes.All(m => m.Display >= 0 && m.Indices.Count == 6), "cockpit has 4 live screen faces");
    var fit = Aerolume.Core.Avionics.CockpitDisplayLayout.Fit(402, 447, 284, 532, 1);
    Check(MathF.Abs(fit.w - 284) < 0.01f && MathF.Abs(fit.h - 284) < 0.01f && MathF.Abs(fit.y - 571) < 0.01f, "display aspect fit");
    Check(Aerolume.Core.Avionics.CockpitDisplayLayout.For("screens.jpg").Count == 1, "imported cockpit display layout");
    Check(Aerolume.Core.Avionics.OpenGC.StrokeFont.Width("10", 4) > Aerolume.Core.Avionics.OpenGC.StrokeFont.Width("1.", 4), "proportional font advances");
}

Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
return failures == 0 ? 0 : 1;
