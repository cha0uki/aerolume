using System.Numerics;
using Aerolume.Core.Sim;

namespace Aerolume.Core.Cockpit;

public enum ControlKind
{
    Button,     // press
    Knob,       // tap left/right half (or drag) to turn: -1 / +1 steps
    Switch,     // positions stacked top to bottom; tap a position, or tap to cycle (2 positions)
    Lever,      // custom tap behaviour (flaps, speedbrake, gear)
    Drag,       // drag vertically (thrust levers)
}

/// <summary>Result of operating a control, shown to the pilot.</summary>
public readonly record struct ControlFeedback(string Text, bool Simulated);

/// <summary>
/// One clickable control on an imported flight deck, located by an area of a panel texture
/// (pixels, top-left origin). Coordinates only: the textures themselves stay on the user's device.
/// </summary>
public sealed class PanelControl
{
    public required string Id, Label, Image;
    public required float X0, Y0, X1, Y1;            // normalised 0..1
    public ControlKind Kind;
    public string[] Positions = Array.Empty<string>();  // switches: top to bottom
    public int DefaultPosition;
    /// <summary>delta: knob steps (±), switch target position, or 0 for a press. Returns feedback text.</summary>
    public Func<SimSession, int, string>? Act;
    public bool Simulated => Act != null;
    public float Area => (X1 - X0) * (Y1 - Y0);
    public bool Contains(Vector2 uv) => uv.X >= X0 && uv.X <= X1 && uv.Y >= Y0 && uv.Y <= Y1;
    public Vector2 Local(Vector2 uv) => new((uv.X - X0) / MathF.Max(X1 - X0, 1e-6f), (uv.Y - Y0) / MathF.Max(Y1 - Y0, 1e-6f));
}

public static class PanelControls
{
    static readonly Dictionary<string, (int w, int h)> sizes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Autopilot.png"] = (1024, 128), ["Efis.jpg"] = (512, 256), ["MainPanels.jpg"] = (1024, 1024),
        ["b737_overhead_panel.jpg"] = (1024, 1024), ["1,2.jpg"] = (512, 512), ["1-2.jpg"] = (512, 512),
        ["FlapDown.jpg"] = (256, 512), ["Trim.jpg"] = (512, 512), ["StabTrim.jpg"] = (128, 512), ["StabTrim2.jpg"] = (128, 512),
        ["ParkingBrakePull.jpg"] = (256, 1024), ["FireProtection.jpg"] = (512, 128), ["Idle.jpg"] = (256, 1024), ["STa.jpg"] = (512, 512),
    };

    public static readonly List<PanelControl> All = Build();
    static Dictionary<string, List<PanelControl>>? byImage;

    public static IReadOnlyList<PanelControl> On(string image)
    {
        byImage ??= All.GroupBy(c => c.Image, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        return byImage.TryGetValue(image ?? "", out var l) ? l : (IReadOnlyList<PanelControl>)Array.Empty<PanelControl>();
    }

    /// <summary>The smallest control under a texture coordinate (uv wrapped to 0..1).</summary>
    public static PanelControl? At(string image, Vector2 uv)
    {
        uv = new Vector2(uv.X - MathF.Floor(uv.X), uv.Y - MathF.Floor(uv.Y));
        PanelControl? best = null;
        foreach (var c in On(image)) if (c.Contains(uv) && (best == null || c.Area < best.Area)) best = c;
        return best;
    }

    // ---------------------------------------------------------------- operating controls

    /// <summary>Operates a control from a tap at local position (0..1 within its area).</summary>
    public static ControlFeedback Tap(SimSession s, PanelControl c, Vector2 local)
    {
        int delta = c.Kind switch
        {
            ControlKind.Knob => local.X < 0.5f ? -1 : 1,
            ControlKind.Switch when c.Positions.Length > 2 => Math.Clamp((int)(local.Y * c.Positions.Length), 0, c.Positions.Length - 1),
            ControlKind.Switch => 1 - Position(s, c),
            ControlKind.Lever => local.Y < 0.5f ? -1 : 1,
            _ => 0,
        };
        return Operate(s, c, delta);
    }

    public static ControlFeedback Operate(SimSession s, PanelControl c, int delta)
    {
        if (c.Kind == ControlKind.Switch) s.Switches[c.Id] = Math.Clamp(delta, 0, Math.Max(0, c.Positions.Length - 1));
        string state = c.Kind == ControlKind.Switch && c.Positions.Length > 0 ? c.Positions[Position(s, c)] : "";
        if (c.Act != null)
        {
            string text = c.Act(s, delta);
            return new ControlFeedback(string.IsNullOrEmpty(text) ? $"{c.Label} {state}".Trim() : text, true);
        }
        if (c.Kind == ControlKind.Knob)
        {
            int v = (s.Switches.TryGetValue(c.Id, out var p) ? p : 0) + delta;
            s.Switches[c.Id] = v;
        }
        return new ControlFeedback($"{c.Label} {state}".Trim(), false);
    }

    public static int Position(SimSession s, PanelControl c) => s.Switches.TryGetValue(c.Id, out var p) ? p : c.DefaultPosition;

    // ---------------------------------------------------------------- table

    static List<PanelControl> Build()
    {
        var list = new List<PanelControl>();
        string img = "";
        PanelControl Add(string id, string label, float x0, float y0, float x1, float y1, ControlKind kind, Func<SimSession, int, string>? act = null, string[]? pos = null, int def = 0)
        {
            var (w, h) = sizes[img];
            var c = new PanelControl
            {
                Id = id, Label = label, Image = img, X0 = x0 / w, Y0 = y0 / h, X1 = x1 / w, Y1 = y1 / h, Kind = kind, Act = act,
                Positions = pos ?? (kind == ControlKind.Switch ? new[] { "ON", "OFF" } : Array.Empty<string>()), DefaultPosition = def,
            };
            list.Add(c);
            return c;
        }
        // a 2- or 3-position switch centred at (x, y)
        PanelControl Sw(string id, string label, float x, float y, string[]? pos = null, int def = 1, Func<SimSession, int, string>? act = null, float r = 17)
            => Add(id, label, x - r, y - r * 1.4f, x + r, y + r * 1.4f, ControlKind.Switch, act, pos ?? new[] { "ON", "OFF" }, def);
        PanelControl Knob(string id, string label, float x, float y, float r, Func<SimSession, int, string>? act = null)
            => Add(id, label, x - r, y - r, x + r, y + r, ControlKind.Knob, act);
        PanelControl Btn(string id, string label, float x0, float y0, float x1, float y1, Func<SimSession, int, string>? act = null)
            => Add(id, label, x0, y0, x1, y1, ControlKind.Button, act);

        // ================================================================ MCP (Autopilot.png, 1024 × 128)
        img = "Autopilot.png";
        Knob("mcp.crsL", "COURSE", 60, 64, 24, (s, d) => { s.Autopilot.StepCourse(true, d); return $"COURSE L {s.Autopilot.CourseLDeg:000}"; });
        Knob("mcp.crsR", "COURSE", 959, 64, 24, (s, d) => { s.Autopilot.StepCourse(false, d); return $"COURSE R {s.Autopilot.CourseRDeg:000}"; });
        Add("mcp.fdL", "F/D", 88, 84, 116, 120, ControlKind.Switch, (s, _) => { s.Autopilot.FdCapt = Position(s, Find("mcp.fdL")) == 0; return $"F/D L {(s.Autopilot.FdCapt ? "ON" : "OFF")}"; }, new[] { "ON", "OFF" }, 0);
        Add("mcp.fdR", "F/D", 903, 78, 928, 114, ControlKind.Switch, (s, _) => { s.Autopilot.FdFo = Position(s, Find("mcp.fdR")) == 0; return $"F/D R {(s.Autopilot.FdFo ? "ON" : "OFF")}"; }, new[] { "ON", "OFF" }, 0);
        Btn("mcp.atArm", "A/T ARM", 120, 20, 160, 68, (s, _) => { s.Autopilot.ToggleAtArm(s); return $"A/T {(s.Autopilot.AtArm ? "ARM" : "OFF")}"; });
        Btn("mcp.n1", "N1", 118, 87, 164, 120, (s, _) => { s.Autopilot.PressN1(); return s.Autopilot.Thrust == ThrustMode.N1 ? "A/T N1" : "N1 off"; });
        Btn("mcp.speed", "SPEED", 167, 87, 214, 120, (s, _) => { s.Autopilot.PressSpeed(); return s.Autopilot.Thrust == ThrustMode.Speed ? "A/T MCP SPD" : "SPEED off"; });
        Btn("mcp.co", "C/O", 197, 50, 227, 80, (s, _) => "C/O (IAS/Mach changeover: knots only for now)");
        Knob("mcp.spd", "SPEED", 258, 75, 26, (s, d) => { s.Autopilot.StepSpeed(d); return $"SPD {s.Autopilot.SpeedKt:0}"; });
        Btn("mcp.spdIntv", "SPD INTV", 296, 50, 330, 80);
        Btn("mcp.vnav", "VNAV", 308, 6, 354, 38);
        Btn("mcp.lvlChg", "LVL CHG", 307, 86, 354, 120, (s, _) => { s.Autopilot.PressLvlChg(s); return s.Autopilot.Vertical == VerticalMode.LvlChg ? "LVL CHG" : "LVL CHG off"; });
        Knob("mcp.hdg", "HEADING", 401, 66, 22, (s, d) => { s.Autopilot.StepHeading(d); return $"HDG {s.Autopilot.HeadingDeg:000}"; });
        Btn("mcp.bank", "BANK LIMIT", 368, 40, 434, 49, (s, _) => { s.Autopilot.BankLimitDeg = s.Autopilot.BankLimitDeg >= 30 ? 10 : s.Autopilot.BankLimitDeg + 5; return $"BANK LIMIT {s.Autopilot.BankLimitDeg}°"; });
        Btn("mcp.hdgSel", "HDG SEL", 380, 86, 427, 120, (s, _) => { s.Autopilot.PressHdgSel(); return s.Autopilot.Lateral == LateralMode.HdgSel ? "HDG SEL" : "HDG SEL off"; });
        Btn("mcp.lnav", "LNAV", 455, 6, 492, 38, (s, _) => { s.Autopilot.PressLnav(s); return s.Autopilot.Lateral == LateralMode.Lnav ? $"LNAV → {s.Fms.ActiveWaypoint?.Name}" : "LNAV off"; });
        Btn("mcp.vorLoc", "VOR LOC", 455, 46, 492, 78);
        Btn("mcp.app", "APP", 455, 86, 492, 120);
        Knob("mcp.alt", "ALTITUDE", 574, 64, 24, (s, d) => { s.Autopilot.StepAltitude(d); return $"ALT {s.Autopilot.AltitudeFt:0}"; });
        Btn("mcp.altIntv", "ALT INTV", 610, 48, 645, 80, (s, _) => { s.Autopilot.AltIntervention(s); return "ALT INTV"; });
        Btn("mcp.altHld", "ALT HLD", 553, 86, 596, 120, (s, _) => { s.Autopilot.PressAltHld(s); return s.Autopilot.Vertical == VerticalMode.AltHold ? "ALT HOLD" : "ALT HOLD off"; });
        Btn("mcp.vs", "V/S", 607, 86, 655, 120, (s, _) => { s.Autopilot.PressVs(s); return s.Autopilot.Vertical == VerticalMode.VertSpeed ? $"V/S {s.Autopilot.VertSpeedFpm:+0;-0;0}" : "V/S off"; });
        Add("mcp.vsWheel", "V/S WHEEL", 725, 46, 770, 118, ControlKind.Lever, (s, d) => { s.Autopilot.StepVertSpeed(d); return s.Autopilot.VsWindowOpen ? $"V/S {s.Autopilot.VertSpeedFpm:+0;-0;0}" : "V/S window closed: press V/S first"; });
        Btn("mcp.cmdA", "CMD A", 795, 16, 838, 50, (s, _) => { s.Autopilot.ToggleCmdA(s); return s.Autopilot.CmdA ? "CMD A" : "A/P OFF"; });
        Btn("mcp.cmdB", "CMD B", 850, 16, 894, 50, (s, _) => { s.Autopilot.ToggleCmdB(s); return s.Autopilot.CmdB ? "CMD B" : "A/P OFF"; });
        Btn("mcp.cwsA", "CWS A", 795, 55, 838, 90, (s, _) => { s.Autopilot.ToggleCws(s, true); return s.Autopilot.CwsA ? "CWS A" : "CWS off"; });
        Btn("mcp.cwsB", "CWS B", 850, 55, 894, 90, (s, _) => { s.Autopilot.ToggleCws(s, false); return s.Autopilot.CwsB ? "CWS B" : "CWS off"; });
        Btn("mcp.disengage", "A/P DISENGAGE", 805, 96, 888, 126, (s, _) => { s.Autopilot.Disconnect(s, "A/P DISENGAGE"); return "A/P DISENGAGE"; });

        // ================================================================ EFIS control panel (Efis.jpg, 512 × 256; both sides)
        img = "Efis.jpg";
        Knob("efis.mins", "MINS", 78, 80, 34, (s, d) => { s.Efis.StepMinimums(d); return $"MINS {(s.Efis.MinsBaro ? "BARO" : "RADIO")} {s.Efis.Minimums}"; });
        Btn("efis.minsRadio", "MINS RADIO", 10, 22, 70, 46, (s, _) => { s.Efis.MinsBaro = false; return "MINS RADIO"; });
        Btn("efis.minsBaro", "MINS BARO", 108, 26, 165, 50, (s, _) => { s.Efis.MinsBaro = true; return "MINS BARO"; });
        Btn("efis.rst", "RST", 64, 66, 92, 94, (s, _) => { s.Efis.Minimums = 0; return "MINS RESET"; });
        Btn("efis.fpv", "FPV", 190, 32, 236, 78, (s, _) => { s.Efis.Fpv = !s.Efis.Fpv; return $"FPV {(s.Efis.Fpv ? "ON" : "OFF")}"; });
        Btn("efis.mtrs", "MTRS", 275, 32, 321, 78, (s, _) => { s.Efis.Meters = !s.Efis.Meters; return $"MTRS {(s.Efis.Meters ? "ON" : "OFF")}"; });
        Knob("efis.baro", "BARO", 413, 80, 34, (s, d) => { s.Efis.StepBaro(d); return s.Efis.BaroStd ? "BARO STD" : s.Efis.BaroHpa ? $"BARO {s.Efis.BaroInHg * 33.8639f:0} HPA" : $"BARO {s.Efis.BaroInHg:0.00} IN"; });
        Btn("efis.std", "STD", 398, 65, 428, 95, (s, _) => { s.Efis.BaroStd = !s.Efis.BaroStd; return s.Efis.BaroStd ? "BARO STD" : "BARO QNH"; });
        Btn("efis.in", "BARO IN", 360, 28, 398, 52, (s, _) => { s.Efis.BaroHpa = false; return "BARO IN"; });
        Btn("efis.hpa", "BARO HPA", 428, 28, 470, 52, (s, _) => { s.Efis.BaroHpa = true; return "BARO HPA"; });
        Knob("efis.mode", "MODE", 185, 158, 34, (s, d) => { s.Efis.NdMode = Math.Clamp(s.Efis.NdMode + d, 0, 3); return "ND " + new[] { "APP", "VOR", "MAP", "PLN" }[s.Efis.NdMode]; });
        Btn("efis.ctr", "CTR", 170, 143, 200, 173, (s, _) => { s.Efis.NdCentred = !s.Efis.NdCentred; return $"ND {(s.Efis.NdCentred ? "CENTRED" : "EXPANDED")}"; });
        Knob("efis.range", "RANGE", 315, 158, 34, (s, d) => { s.Efis.StepRange(d); return $"RANGE {EfisState.Ranges[s.Efis.RangeIndex]} NM"; });
        Btn("efis.tfc", "TFC", 300, 143, 330, 173);
        Sw("efis.vor1", "VOR1 / ADF1", 45, 148, new[] { "VOR", "OFF", "ADF" }, 1, null, 18);
        Sw("efis.vor2", "VOR2 / ADF2", 462, 148, new[] { "VOR", "OFF", "ADF" }, 1, null, 18);
        string[] nd = { "WXR", "STA", "WPT", "ARPT", "DATA", "POS", "TERR" };
        for (int i = 0; i < nd.Length; i++)
        {
            string n = nd[i];
            Btn("efis." + n.ToLowerInvariant(), n, 38 + i * 65, 205, 88 + i * 65, 248,
                (s, _) => { if (!s.Efis.NdOverlays.Add(n)) s.Efis.NdOverlays.Remove(n); return $"{n} {(s.Efis.NdOverlays.Contains(n) ? "ON" : "OFF")}"; });
        }

        // ================================================================ main panel (MainPanels.jpg, 1024 × 1024)
        img = "MainPanels.jpg";
        Add("main.autobrake", "AUTO BRAKE", 540, 245, 612, 335, ControlKind.Knob, (s, d) =>
        {
            s.Autobrake = Math.Clamp(s.Autobrake + d, 0, 5);
            return "AUTO BRAKE " + new[] { "RTO", "OFF", "1", "2", "3", "MAX" }[s.Autobrake];
        });
        Add("main.gear", "LANDING GEAR", 742, 370, 812, 800, ControlKind.Lever, (s, d) =>
        {
            var c = s.Model.Controls;
            if (d < 0 && s.Model.Telemetry.OnGround) return "GEAR lever locked down on the ground";
            c.GearDown = d > 0; s.Model.Controls = c;
            return c.GearDown ? "GEAR DOWN" : "GEAR UP";
        });
        Add("main.n1Set", "N1 SET", 400, 200, 450, 270, ControlKind.Knob);
        Add("main.spdRef", "SPD REF", 465, 200, 520, 270, ControlKind.Knob);
        Sw("main.fuelFlow", "FUEL FLOW", 425, 340, new[] { "RESET", "RATE", "USED" }, 1);
        Btn("main.mfdEng", "MFD ENG", 462, 330, 492, 360, (s, _) => { s.LowerDuPage = s.LowerDuPage == 2 ? 0 : 2; return s.LowerDuPage == 2 ? "MFD ENG · secondary engine page not available yet" : "LOWER DU blank"; });
        Btn("main.mfdSys", "MFD SYS", 494, 330, 524, 360, (s, _) => { s.LowerDuPage = s.LowerDuPage == 1 ? 0 : 1; return s.LowerDuPage == 1 ? "LOWER DU · SYS" : "LOWER DU blank"; });
        Btn("main.mfdCr", "MFD C/R", 494, 364, 524, 394);
        Sw("main.lightsTest", "LIGHTS", 176, 262, new[] { "TEST", "BRT", "DIM" }, 1);
        Btn("main.apRst", "A/P P/RST", 10, 232, 40, 278, (s, _) => "A/P warning reset");
        Btn("main.atRst", "A/T P/RST", 42, 232, 72, 278, (s, _) => "A/T warning reset");
        Btn("main.fmcRst", "FMC P/RST", 74, 232, 104, 278);
        Btn("main.isfdApp", "ISFD APP", 250, 478, 282, 500);
        Btn("main.isfdHpIn", "ISFD HP/IN", 300, 478, 335, 500);
        Btn("main.isfdRst", "ISFD RST", 250, 696, 282, 718);
        Knob("main.isfdBaro", "ISFD BARO", 338, 683, 18, (s, d) => { s.Efis.StepBaro(d); return s.Efis.BaroStd ? "BARO STD" : $"BARO {s.Efis.BaroInHg:0.00} IN"; });

        // ================================================================ overhead (b737_overhead_panel.jpg, 1024 × 1024)
        img = "b737_overhead_panel.jpg";
        string[] onOff = { "ON", "OFF" }, offOn = { "OFF", "ON" };
        string Lights(SimSession s)
        {
            s.LandingLights = new[] { "ovh.landRetL", "ovh.landRetR", "ovh.landFixL", "ovh.landFixR", "ovh.turnoffL", "ovh.turnoffR", "ovh.taxi" }
                .Any(id => Find(id).Positions[Position(s, Find(id))] is "ON" or "EXTEND");
            s.LogoLights = Find("ovh.logo").Positions[Position(s, Find("ovh.logo"))] == "ON";
            var position = Find("ovh.position").Positions[Position(s, Find("ovh.position"))];
            s.NavLights = position != "OFF"; s.Strobes = position == "STROBE & STEADY";
            s.Beacon = Find("ovh.antiColl").Positions[Position(s, Find("ovh.antiColl"))] == "ON";
            return "";
        }
        Sw("ovh.landRetL", "LANDING RETRACTABLE L", 130, 912, new[] { "RETRACT", "EXTEND" }, 1, (s, _) => Lights(s));
        Sw("ovh.landRetR", "LANDING RETRACTABLE R", 172, 912, new[] { "RETRACT", "EXTEND" }, 1, (s, _) => Lights(s));
        Sw("ovh.landFixL", "LANDING FIXED L", 212, 912, offOn, 1, (s, _) => Lights(s));
        Sw("ovh.landFixR", "LANDING FIXED R", 252, 912, offOn, 1, (s, _) => Lights(s));
        Sw("ovh.turnoffL", "RUNWAY TURNOFF L", 290, 912, offOn, 0, (s, _) => Lights(s));
        Sw("ovh.turnoffR", "RUNWAY TURNOFF R", 328, 912, offOn, 0, (s, _) => Lights(s));
        Sw("ovh.taxi", "TAXI", 366, 912, offOn, 1, (s, _) => Lights(s));
        Sw("ovh.logo", "LOGO", 735, 912, offOn, 1, (s, _) => Lights(s));
        Sw("ovh.position", "POSITION", 780, 912, new[] { "STROBE & STEADY", "OFF", "STEADY" }, 0, (s, _) => Lights(s));
        Sw("ovh.antiColl", "ANTI COLLISION", 827, 912, offOn, 1, (s, _) => Lights(s));
        Sw("ovh.wing", "WING", 865, 912, offOn, 1);
        Sw("ovh.wheelWell", "WHEEL WELL", 902, 912, offOn, 1);
        Sw("ovh.apu", "APU", 398, 935, new[] { "OFF", "ON", "START" }, 0);
        Knob("ovh.engStartL", "ENGINE START 1", 473, 925, 24);
        Sw("ovh.ignition", "IGNITION", 550, 915, new[] { "IGN L", "BOTH", "IGN R" }, 0);
        Knob("ovh.engStartR", "ENGINE START 2", 637, 925, 24);
        // fuel
        foreach (var (id, label, x, y) in new[] { ("ovh.fuelAftL", "FUEL PUMP L AFT", 75f, 830f), ("ovh.fuelFwdL", "FUEL PUMP L FWD", 115f, 830f),
                                                  ("ovh.fuelFwdR", "FUEL PUMP R FWD", 205f, 830f), ("ovh.fuelAftR", "FUEL PUMP R AFT", 240f, 830f),
                                                  ("ovh.fuelCtrL", "FUEL PUMP CTR L", 125f, 760f), ("ovh.fuelCtrR", "FUEL PUMP CTR R", 160f, 760f) })
            Sw(id, label, x, y, onOff, 0);
        Knob("ovh.crossfeed", "CROSSFEED", 145, 690, 22);
        // electrics
        Sw("ovh.bat", "BATTERY", 298, 385, offOn, 1);
        Knob("ovh.dcMeter", "DC METERS", 298, 318, 22);
        Knob("ovh.acMeter", "AC METERS", 408, 318, 22);
        Sw("ovh.cabUtil", "CAB/UTIL", 370, 380, offOn, 1);
        Sw("ovh.ife", "IFE/PASS SEAT", 410, 380, offOn, 1);
        Sw("ovh.stbyPwr", "STANDBY POWER", 355, 490, new[] { "BAT", "OFF", "AUTO" }, 2, null, 22);
        Sw("ovh.grdPwr", "GRD POWER", 355, 630, new[] { "ON", "OFF" }, 1);
        Sw("ovh.busTrans", "BUS TRANSFER", 355, 685, new[] { "OFF", "AUTO" }, 1);
        Sw("ovh.gen1", "GEN 1", 292, 745, new[] { "OFF", "ON" }, 1);
        Sw("ovh.apuGen1", "APU GEN 1", 323, 745, new[] { "OFF", "ON" }, 0);
        Sw("ovh.apuGen2", "APU GEN 2", 388, 745, new[] { "OFF", "ON" }, 0);
        Sw("ovh.gen2", "GEN 2", 420, 745, new[] { "OFF", "ON" }, 1);
        // flight controls
        Sw("ovh.fltCtlA", "FLT CONTROL A", 82, 128, new[] { "STBY RUD", "OFF", "ON" }, 2, null, 20);
        Sw("ovh.fltCtlB", "FLT CONTROL B", 126, 128, new[] { "STBY RUD", "OFF", "ON" }, 2, null, 20);
        Sw("ovh.spoilerA", "SPOILER A", 82, 245, onOff, 0, null, 20);
        Sw("ovh.spoilerB", "SPOILER B", 125, 245, onOff, 0, null, 20);
        Sw("ovh.altFlapsArm", "ALTERNATE FLAPS", 168, 185, new[] { "OFF", "ARM" }, 0);
        Sw("ovh.altFlaps", "ALTERNATE FLAPS", 212, 185, new[] { "UP", "OFF", "DOWN" }, 1);
        Sw("ovh.yawDamper", "YAW DAMPER", 100, 332, offOn, 1);
        // navigation / displays
        Sw("ovh.vhfNav", "VHF NAV", 95, 395, new[] { "BOTH ON 1", "NORMAL", "BOTH ON 2" }, 1);
        Sw("ovh.irs", "IRS", 185, 395, new[] { "BOTH ON L", "NORMAL", "BOTH ON R" }, 1);
        Sw("ovh.fmc", "FMC", 190, 458, new[] { "BOTH ON L", "NORMAL", "BOTH ON R" }, 1);
        Knob("ovh.source", "DISPLAYS SOURCE", 92, 535, 22);
        Sw("ovh.ctlPanel", "CONTROL PANEL", 190, 522, new[] { "BOTH ON 1", "NORMAL", "BOTH ON 2" }, 1);
        // lighting knobs
        Knob("ovh.cbBright", "CIRCUIT BREAKER", 510, 235, 24);
        Knob("ovh.panelBright", "PANEL", 510, 315, 24);
        // equipment cooling, exits, signs
        Sw("ovh.equipSupply", "EQUIP COOLING SUPPLY", 485, 445, new[] { "NORM", "ALTN" }, 0);
        Sw("ovh.equipExhaust", "EQUIP COOLING EXHAUST", 520, 445, new[] { "NORM", "ALTN" }, 0);
        Sw("ovh.emerExit", "EMER EXIT LIGHTS", 515, 555, new[] { "OFF", "ARMED", "ON" }, 1, null, 22);
        Sw("ovh.noSmoking", "NO SMOKING", 485, 635, new[] { "OFF", "AUTO", "ON" }, 2);
        Sw("ovh.seatBelts", "FASTEN BELTS", 535, 635, new[] { "OFF", "AUTO", "ON" }, 2);
        Btn("ovh.attend", "ATTEND", 470, 695, 500, 720);
        Btn("ovh.grdCall", "GRD CALL", 525, 695, 555, 720);
        Knob("ovh.wiperL", "L WIPER", 405, 845, 24);
        Knob("ovh.wiperR", "R WIPER", 510, 845, 24);
        // heat and anti-ice
        foreach (var (id, label, x) in new[] { ("ovh.winHeat1", "WINDOW HEAT L SIDE", 585f), ("ovh.winHeat2", "WINDOW HEAT L FWD", 622f), ("ovh.winHeat3", "WINDOW HEAT R FWD", 705f), ("ovh.winHeat4", "WINDOW HEAT R SIDE", 742f) })
            Sw(id, label, x, 148, onOff, 0);
        Sw("ovh.probeA", "PROBE HEAT A", 640, 193, onOff, 0);
        Sw("ovh.probeB", "PROBE HEAT B", 692, 193, onOff, 0);
        Sw("ovh.wingAntiIce", "WING ANTI-ICE", 622, 357, offOn, 0);
        Sw("ovh.engAntiIce1", "ENG ANTI-ICE 1", 690, 365, offOn, 0);
        Sw("ovh.engAntiIce2", "ENG ANTI-ICE 2", 730, 365, offOn, 0);
        // hydraulics
        foreach (var (id, label, x) in new[] { ("ovh.hydEng1", "HYD ENG 1", 600f), ("ovh.hydElec2", "HYD ELEC 2", 640f), ("ovh.hydElec1", "HYD ELEC 1", 690f), ("ovh.hydEng2", "HYD ENG 2", 730f) })
            Sw(id, label, x, 485, offOn, 1);
        // air conditioning and bleeds
        Knob("ovh.tempCont", "CONT CAB TEMP", 805, 295, 24);
        Knob("ovh.tempFwd", "FWD CAB TEMP", 875, 295, 24);
        Knob("ovh.tempAft", "AFT CAB TEMP", 940, 295, 24);
        Knob("ovh.airTemp", "AIR TEMP SOURCE", 922, 170, 26);
        Sw("ovh.trimAir", "TRIM AIR", 860, 220, offOn, 1);
        Sw("ovh.recircL", "L RECIRC FAN", 812, 385, new[] { "OFF", "AUTO" }, 1);
        Sw("ovh.recircR", "R RECIRC FAN", 905, 385, new[] { "OFF", "AUTO" }, 1);
        Sw("ovh.packL", "L PACK", 808, 485, new[] { "OFF", "AUTO", "HIGH" }, 1);
        Sw("ovh.isolation", "ISOLATION VALVE", 866, 485, new[] { "CLOSE", "AUTO", "OPEN" }, 1);
        Sw("ovh.packR", "R PACK", 942, 485, new[] { "OFF", "AUTO", "HIGH" }, 1);
        Sw("ovh.bleed1", "BLEED 1", 808, 592, offOn, 1);
        Sw("ovh.apuBleed", "APU BLEED", 860, 592, offOn, 0);
        Sw("ovh.bleed2", "BLEED 2", 945, 592, offOn, 1);
        // pressurisation
        Knob("ovh.fltAlt", "FLT ALT", 840, 712, 24);
        Knob("ovh.landAlt", "LAND ALT", 840, 785, 24);
        Knob("ovh.pressMode", "PRESSURIZATION MODE", 920, 785, 26);
        Sw("ovh.outflow", "OUTFLOW VALVE", 932, 728, new[] { "CLOSE", "OFF", "OPEN" }, 1);

        // ================================================================ pedestal levers (label textures on the 3D levers)
        img = "1,2.jpg";
        Add("ped.flapHandle", "FLAP LEVER", 0.45f * 512, 0, 512, 0.3f * 512, ControlKind.Lever, FlapLever);
        Add("ped.speedbrake", "SPEED BRAKE", 0, 0.3f * 512, 0.5f * 512, 0.65f * 512, ControlKind.Lever, SpeedBrake);
        img = "FlapDown.jpg";
        Add("ped.flapLever", "FLAP LEVER", 0, 0, 256, 512, ControlKind.Lever, FlapLever);
        img = "1-2.jpg";
        Add("ped.thrust", "THRUST LEVERS", 0, 0, 512, 512, ControlKind.Drag, (s, d) =>
        {
            var c = s.Model.Controls; c.Throttle = Math.Clamp(c.Throttle + d * 0.05f, 0, 1); s.Model.Controls = c;
            s.Autopilot.ThrustOverride();
            return $"THRUST {c.Throttle * 100:0}%";
        });
        foreach (var (name, w, h) in new[] { ("Trim.jpg", 512, 512), ("StabTrim.jpg", 128, 512), ("StabTrim2.jpg", 128, 512) })
        {
            img = name;
            Add("ped.trim." + name, "STAB TRIM", 0, 0, w, h, ControlKind.Lever, (s, d) =>
            {
                var c = s.Model.Controls; c.Trim = Math.Clamp(c.Trim - d * 0.05f, -1, 1); s.Model.Controls = c;
                return $"STAB TRIM {(c.Trim >= 0 ? "NOSE UP" : "NOSE DOWN")} {MathF.Abs(c.Trim) * 100:0}%";
            });
        }
        img = "ParkingBrakePull.jpg";
        Add("ped.parkBrake", "PARKING BRAKE", 0, 0, 256, 1024, ControlKind.Button, (s, _) =>
        {
            var c = s.Model.Controls; c.ParkingBrake = !c.ParkingBrake; s.Model.Controls = c;
            return c.ParkingBrake ? "PARKING BRAKE SET" : "PARKING BRAKE RELEASED";
        });
        img = "FireProtection.jpg";
        Btn("ped.fire1", "ENGINE 1 FIRE HANDLE", 40, 60, 140, 110);
        Btn("ped.fireApu", "APU FIRE HANDLE", 200, 60, 300, 110);
        Btn("ped.fire2", "ENGINE 2 FIRE HANDLE", 360, 60, 470, 110);
        Btn("ped.fireTest", "FIRE TEST", 0, 0, 512, 58);
        img = "STa.jpg";
        Btn("ped.stabCutout", "STAB TRIM CUTOUT", 0, 0, 512, 512);
        img = "Idle.jpg";
        Btn("ped.startLevers", "ENGINE START LEVERS", 0, 0, 256, 1024);
        return list;
    }

    static string FlapLever(SimSession s, int d)
    {
        var c = s.Model.Controls; var labels = s.Model.Config.FlapLabels;
        c.FlapIndex = Math.Clamp(c.FlapIndex + (d >= 0 ? 1 : -1), 0, labels.Length - 1); s.Model.Controls = c;
        return $"FLAPS {labels[c.FlapIndex]}";
    }

    static string SpeedBrake(SimSession s, int d)
    {
        var c = s.Model.Controls; c.Spoilers = d >= 0; s.Model.Controls = c;
        return c.Spoilers ? "SPEED BRAKE UP" : "SPEED BRAKE DOWN";
    }

    static PanelControl Find(string id) => All.First(c => c.Id == id);
}
