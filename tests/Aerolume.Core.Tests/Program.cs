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
    Check(screensMeshes.Count == 7 && screensMeshes.All(m => m.Display >= 0 && m.Indices.Count == 6), "cockpit has 7 live screen faces");
    var fit = Aerolume.Core.Avionics.CockpitDisplayLayout.Fit(402, 447, 284, 532, 1);
    Check(MathF.Abs(fit.w - 284) < 0.01f && MathF.Abs(fit.h - 284) < 0.01f && MathF.Abs(fit.y - 571) < 0.01f, "display aspect fit");
    Check(Aerolume.Core.Avionics.CockpitDisplayLayout.For("screens.jpg").Count == 2, "imported cockpit layout: PFD and ND on screens.jpg");
    Check(Aerolume.Core.Avionics.OpenGC.StrokeFont.Width("10", 4) > Aerolume.Core.Avionics.OpenGC.StrokeFont.Width("1.", 4), "proportional font advances");
}

{
    Console.WriteLine("=== Autopilot (737-800)");
    var sim = new SimSession(AircraftDefinition.B737_800);
    sim.Model.Controls = new ControlInputs { GearDown = false, FlapIndex = 0, Throttle = 0.55f };
    sim.Model.PlaceInAir(new Vector3(0, 3000 / Units.FtPerM, 0), 0, 240, 2, 0, 0.55f);
    var ap = sim.Autopilot;
    ap.HeadingDeg = 90; ap.AltitudeFt = 6000; ap.SpeedKt = 250;
    ap.ToggleAtArm(sim);
    ap.PressHdgSel();
    ap.PressLvlChg(sim);
    ap.ToggleCmdA(sim);
    Check(ap.Engaged && sim.Model.Law == ControlLaw.Assisted, "CMD A engages through the fly-by-wire law");
    float t = 0; bool captured = false;
    for (; t < 300; t += dt)
    {
        sim.Update(dt);
        if (ap.Vertical == VerticalMode.AltHold) captured = true;
        if ((int)(t / dt) % 1800 == 0) Report("AP", sim.Model, t);
    }
    var tm = sim.Model.Telemetry;
    Report("AP end", sim.Model, t);
    Check(!tm.Crashed, "autopilot flight did not crash");
    Check(MathF.Abs(((tm.HeadingDeg - 90) % 360 + 540) % 360 - 180) < 3, $"HDG SEL turned to 090 (now {tm.HeadingDeg:F1})");
    Check(captured && MathF.Abs(tm.AltitudeFt - 6000) < 120, $"LVL CHG climbed and captured 6000 ft (now {tm.AltitudeFt:F0}, mode {ap.Vertical})");
    Check(MathF.Abs(tm.IasKt - 250) < 12, $"A/T holds 250 kt (now {tm.IasKt:F0})");
    Check(MathF.Abs(tm.VerticalSpeedFpm) < 300, $"level after capture (V/S {tm.VerticalSpeedFpm:F0})");

    // V/S descent and recapture
    ap.AltitudeFt = 4000; ap.PressVs(sim); ap.VertSpeedFpm = -1200;
    float minVs = 0;
    for (float t2 = 0; t2 < 200; t2 += dt) { sim.Update(dt); minVs = MathF.Min(minVs, sim.Model.Telemetry.VerticalSpeedFpm); }
    tm = sim.Model.Telemetry;
    Report("V/S end", sim.Model, t + 200);
    Check(minVs < -900 && minVs > -2200, $"V/S -1200 flown (min {minVs:F0} fpm)");
    Check(MathF.Abs(tm.AltitudeFt - 4000) < 150 && ap.Vertical is VerticalMode.AltHold or VerticalMode.AltAcq, $"V/S captured 4000 ft (now {tm.AltitudeFt:F0}, {ap.Vertical})");

    ap.Disconnect(sim, "test");
    Check(!ap.Engaged && sim.Model.Law == ControlLaw.Direct, "disconnect restores the pilot's control law");
}

{
    Console.WriteLine("=== Clickable panel controls");
    var sim = new SimSession(AircraftDefinition.B737_800);
    sim.ResetOnRunway();
    var all = Aerolume.Core.Cockpit.PanelControls.All;
    Check(all.Count > 120, $"{all.Count} controls mapped");
    Check(all.Select(c => c.Id).Distinct().Count() == all.Count, "control ids are unique");
    Check(all.All(c => c.X0 >= 0 && c.Y0 >= 0 && c.X1 <= 1.0001f && c.Y1 <= 1.0001f && c.X1 > c.X0 && c.Y1 > c.Y0), "control areas lie inside their textures");
    var hdg = Aerolume.Core.Cockpit.PanelControls.At("Autopilot.png", new Vector2(401 / 1024f, 66 / 128f));
    Check(hdg?.Id == "mcp.hdg", $"heading knob found by texture position ({hdg?.Id})");
    var before = sim.Autopilot.HeadingDeg;
    Aerolume.Core.Cockpit.PanelControls.Tap(sim, hdg!, new Vector2(0.9f, 0.5f));
    Check(sim.Autopilot.HeadingDeg == (before + 1) % 360, "tapping the right of the heading knob turns it +1");
    var at = all.First(c => c.Id == "mcp.atArm");
    Aerolume.Core.Cockpit.PanelControls.Tap(sim, at, new Vector2(0.5f, 0.5f));
    Check(sim.Autopilot.AtArm, "A/T ARM switch arms the autothrottle");
    var land = all.First(c => c.Id == "ovh.landFixL");
    var fb = Aerolume.Core.Cockpit.PanelControls.Tap(sim, land, new Vector2(0.5f, 0.2f));
    Check(fb.Simulated, $"landing light switch is wired ({fb.Text}, lights {sim.LandingLights})");
    var ab = all.First(c => c.Id == "main.autobrake");
    Aerolume.Core.Cockpit.PanelControls.Tap(sim, ab, new Vector2(0.9f, 0.5f));
    Check(sim.Autobrake == 2, $"autobrake knob to 1 ({sim.Autobrake})");
    var flap = all.First(c => c.Id == "ped.flapLever");
    int f0 = sim.Model.Controls.FlapIndex;
    Aerolume.Core.Cockpit.PanelControls.Tap(sim, flap, new Vector2(0.5f, 0.9f));
    Check(sim.Model.Controls.FlapIndex == f0 + 1, "flap lever extends one detent");
    var cosmetic = all.First(c => c.Id == "ovh.packL");
    var fb2 = Aerolume.Core.Cockpit.PanelControls.Tap(sim, cosmetic, new Vector2(0.5f, 0.9f));
    Check(!fb2.Simulated && Aerolume.Core.Cockpit.PanelControls.Position(sim, cosmetic) == 2, $"cosmetic switch keeps its position ({fb2.Text})");

    // picker on a one-quad mesh textured with the MCP
    var quad = new MeshData("mcp") { ExternalImage = 0 };
    uint a0 = quad.Add(new Vector3(0, 1, 0), Vector3.UnitZ, new Vector2(0, 0), Vector4.One);
    uint a1 = quad.Add(new Vector3(8, 1, 0), Vector3.UnitZ, new Vector2(1, 0), Vector4.One);
    uint a2 = quad.Add(new Vector3(8, 0, 0), Vector3.UnitZ, new Vector2(1, 1), Vector4.One);
    uint a3 = quad.Add(new Vector3(0, 0, 0), Vector3.UnitZ, new Vector2(0, 1), Vector4.One);
    quad.Quad(a0, a1, a2, a3);
    var picker = new Aerolume.Core.Cockpit.Picker(new[] { quad });
    float px = 8 * 401 / 1024f, py = 1 - 66 / 128f;
    var pick = picker.FindControl(new Vector3(px, py, 5), new Vector3(0, 0, -1), _ => "Autopilot.png", 3);
    Check(pick?.control.Id == "mcp.hdg", $"ray pick finds the heading knob ({pick?.control.Id})");
}

{
    Console.WriteLine("=== MCP readouts");
    var sim = new SimSession(AircraftDefinition.B737_800);
    sim.ResetOnRunway();
    var ds = new Aerolume.Core.Avionics.DisplaySet();
    sim.Autopilot.PressVs(sim);
    ds.Update(sim, dt);
    Check(ds[Aerolume.Core.Avionics.DisplayId.McpHdg].Positions.Count > 20, "MCP heading window draws digits");
    Check(ds[Aerolume.Core.Avionics.DisplayId.LtVs].Positions.Count > 0, "V/S button light is on in V/S mode");
    Check(ds[Aerolume.Core.Avionics.DisplayId.LtCmdA].Positions.Count == 0, "CMD A light is off");
    // previews of the MCP windows and lit buttons (composited into an offline cockpit render)
    sim.Autopilot.PressHdgSel(); sim.Autopilot.ToggleAtArm(sim); sim.Autopilot.PressSpeed(); sim.Autopilot.HeadingDeg = 245; sim.Autopilot.VertSpeedFpm = -800;
    ds.Update(sim, dt);
    var dir = Environment.GetEnvironmentVariable("DISPLAY_PREVIEW_DIR") ?? "display-previews";
    foreach (Aerolume.Core.Avionics.DisplayId id in Enum.GetValues<Aerolume.Core.Avionics.DisplayId>())
    {
        if (id < Aerolume.Core.Avionics.DisplayId.McpCrsL || id == Aerolume.Core.Avionics.DisplayId.Count) continue;
        var cv = ds[id];
        if (cv.Positions.Count == 0 || cv.Width <= 0) continue;
        int w = (int)(cv.Width * 4);
        var px = Aerolume.Core.Avionics.CanvasRaster.Rasterize(cv, w, out int h);
        File.WriteAllBytes(Path.Combine(dir, $"mcp_{id}.png"), Aerolume.Core.Avionics.CanvasRaster.EncodePng(px, w, h));
    }
}

{
    Console.WriteLine("=== LNAV (737-800, east circuit)");
    var sim = new SimSession(AircraftDefinition.B737_800);
    sim.Model.Controls = new ControlInputs { GearDown = false, FlapIndex = 0, Throttle = 0.6f };
    sim.Model.PlaceInAir(new Vector3(0, 3000 / Units.FtPerM, -2500), 0, 230, 3, 0, 0.6f);
    sim.Fms.Load(NavWorld.Routes[0].name, new Vector2(0, -2500));
    Check(sim.Fms.ActiveWaypoint?.Name == "NORVA", $"route loaded, active {sim.Fms.ActiveWaypoint?.Name}");
    var ap = sim.Autopilot;
    ap.AltitudeFt = 5000; ap.SpeedKt = 250;
    ap.ToggleAtArm(sim); ap.PressLnav(sim); ap.PressLvlChg(sim); ap.ToggleCmdA(sim);
    Check(ap.Lateral == LateralMode.Lnav && ap.FmaRoll == 3, "LNAV engaged (FMA LNAV)");
    var seen = new List<string>();
    float maxXtk = 0, legTime = 0;
    for (float t = 0; t < 900; t += dt)
    {
        sim.Update(dt);
        var w = sim.Fms.ActiveWaypoint?.Name ?? "done";
        if (seen.Count == 0 || seen[^1] != w) { seen.Add(w); legTime = 0; Report("LNAV " + w, sim.Model, t); }
        legTime += dt;
        if (sim.Fms.HasRoute && legTime > 75)
        {
            var (_, xtk) = sim.Fms.Guidance(new Vector2(sim.Model.Position.X, sim.Model.Position.Z));
            // measure tracking only on straight segments well before each waypoint
            if (sim.Fms.DistanceToActiveNm(new Vector2(sim.Model.Position.X, sim.Model.Position.Z)) > 2.5f) maxXtk = MathF.Max(maxXtk, MathF.Abs(xtk));
        }
    }
    Console.WriteLine("  sequence: " + string.Join(" > ", seen));
    Check(seen.Contains("KESTA") && seen.Contains("LUMOS") && seen.Contains("TIRAN"), "LNAV sequenced NORVA > KESTA > LUMOS > TIRAN");
    Check(maxXtk < 0.6f * 1852, $"stays on the magenta line once established (max cross-track {maxXtk / 1852:F2} nm)");
    Check(!sim.Model.Telemetry.Crashed, "no crash on the circuit");

    // ND preview mid-circuit with the route, fixes and stations
    var sim2 = new SimSession(AircraftDefinition.B737_800);
    sim2.Model.PlaceInAir(new Vector3(2 * 1852, 5000 / Units.FtPerM, -9 * 1852), 80, 250, 2, 0, 0.6f);
    sim2.Fms.Load(NavWorld.Routes[0].name, new Vector2(0, 0));
    sim2.Fms.DirectTo(2, new Vector2(2 * 1852, -9 * 1852));
    sim2.Efis.NdOverlays.Add("WPT"); sim2.Efis.NdOverlays.Add("STA"); sim2.Efis.RangeIndex = 2;
    for (int i = 0; i < 30; i++) sim2.Update(dt);
    var ds = new Aerolume.Core.Avionics.DisplaySet();
    ds.Update(sim2, dt);
    var dir = Environment.GetEnvironmentVariable("DISPLAY_PREVIEW_DIR") ?? "display-previews";
    Directory.CreateDirectory(dir);
    Check(ds.NdCanvas.Positions.Count > 600, $"ND draws ({ds.NdCanvas.Positions.Count / 3} triangles)");
    var nd = Aerolume.Core.Avionics.CanvasRaster.Rasterize(ds.NdCanvas, 800, out int ndh);
    File.WriteAllBytes(Path.Combine(dir, "nd.png"), Aerolume.Core.Avionics.CanvasRaster.EncodePng(nd, 800, ndh));
    sim2.Efis.NdMode = 3;
    ds.Update(sim2, dt);
    nd = Aerolume.Core.Avionics.CanvasRaster.Rasterize(ds.NdCanvas, 800, out ndh);
    File.WriteAllBytes(Path.Combine(dir, "nd_plan.png"), Aerolume.Core.Avionics.CanvasRaster.EncodePng(nd, 800, ndh));
    sim2.LowerDuPage = 1;
    var c2 = sim2.Model.Controls; c2.Roll = 0.5f; sim2.Model.Controls = c2;
    for (int i = 0; i < 60; i++) sim2.Update(dt);
    ds.Update(sim2, dt);
    Check(ds.LowerDuCanvas.Positions.Count > 300, $"lower DU SYS page draws ({ds.LowerDuCanvas.Positions.Count / 3} triangles)");
    var sys = Aerolume.Core.Avionics.CanvasRaster.Rasterize(ds.LowerDuCanvas, 800, out int sh);
    File.WriteAllBytes(Path.Combine(dir, "lowerdu_sys.png"), Aerolume.Core.Avionics.CanvasRaster.EncodePng(sys, 800, sh));
}

{
    Console.WriteLine("=== Ambient occlusion bake");
    // a floor and a wall meeting in an inside corner, seen from above-front
    var floor = new MeshData("floor"); var wall = new MeshData("wall");
    for (int i = 0; i <= 10; i++) for (int j = 0; j <= 10; j++)
    {
        floor.Add(new Vector3(i * 0.1f, 0, j * 0.1f), Vector3.UnitY, Vector2.Zero, Vector4.One);
        wall.Add(new Vector3(i * 0.1f, j * 0.1f, 0), Vector3.UnitZ, Vector2.Zero, Vector4.One);
    }
    for (int i = 0; i < 10; i++) for (int j = 0; j < 10; j++)
    {
        uint q(int x, int y) => (uint)(x * 11 + y);
        floor.Quad(q(i, j), q(i + 1, j), q(i + 1, j + 1), q(i, j + 1));
        wall.Quad(q(i, j), q(i + 1, j), q(i + 1, j + 1), q(i, j + 1));
    }
    var ao = AmbientOcclusion.Bake(new[] { floor, wall }, new Vector3(0.5f, 2, 2), resolution: 60, reachFraction: 0.2f);
    float corner = ao[0][5 * 11 + 0], open = ao[0][5 * 11 + 10];
    Check(corner < open - 0.15f, $"inside corner is occluded (corner {corner:F2} vs open floor {open:F2})");
}

Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
return failures == 0 ? 0 : 1;
