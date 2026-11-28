namespace Aerolume.Core.Sim;

public enum LateralMode { None, HdgSel, HdgHold, Lnav }
public enum VerticalMode { None, AltHold, VertSpeed, LvlChg, AltAcq }
public enum ThrustMode { Off, Armed, Speed, N1, Retard }

/// <summary>
/// Mode control panel and autopilot / autothrottle. Flies the aircraft through the fly-by-wire (Assisted) law:
/// roll and pitch outputs are rate demands, so the airframe's own protections stay in force.
/// </summary>
public sealed class Autopilot
{
    // ---- MCP selections
    public float SpeedKt = 210, HeadingDeg = 360, AltitudeFt = 5000, VertSpeedFpm, CourseLDeg = 360, CourseRDeg = 360;
    public int BankLimitDeg = 25;
    public bool VsWindowOpen;                   // the V/S window is blank unless V/S mode is active

    // ---- switches and modes
    public bool CmdA, CmdB, CwsA, CwsB, FdCapt = true, FdFo = true, AtArm;
    public LateralMode Lateral;
    public VerticalMode Vertical;
    public ThrustMode Thrust;
    public bool Engaged => CmdA || CmdB;
    /// <summary>Raised for things the crew should hear about (disconnects, captures).</summary>
    public event Action<string>? Announce;

    /// <summary>Flight director commands (bar offsets in degrees) and whether each bar is in view.</summary>
    public float FdPitchDeg, FdRollDeg;
    public bool HasRollGuidance, HasPitchGuidance;

    float holdHeading, holdAltitude, thrIntegral, lastVs, vsAccel;
    ControlLaw lawBeforeEngage = ControlLaw.Direct;
    bool lawSaved;

    // ================================================================ MCP actions

    public void ToggleCmdA(SimSession s) { if (CmdA) Disconnect(s, "AUTOPILOT DISCONNECT"); else Engage(s, a: true); }
    public void ToggleCmdB(SimSession s) { if (CmdB) Disconnect(s, "AUTOPILOT DISCONNECT"); else Engage(s, a: false); }

    void Engage(SimSession s, bool a)
    {
        var t = s.Model.Telemetry;
        if (t.OnGround) { Announce?.Invoke("CMD needs the aircraft airborne"); return; }
        CmdA = a; CmdB = !a; CwsA = CwsB = false;
        if (!lawSaved) { lawBeforeEngage = s.Model.Law; lawSaved = true; }
        s.Model.Law = ControlLaw.Assisted;
        if (Lateral == LateralMode.None) { Lateral = LateralMode.HdgHold; holdHeading = t.HeadingDeg; }
        if (Vertical == VerticalMode.None)
        {
            Vertical = VerticalMode.VertSpeed; VsWindowOpen = true;
            VertSpeedFpm = MathF.Round(t.VerticalSpeedFpm / 100) * 100;
        }
        Announce?.Invoke(a ? "CMD A engaged" : "CMD B engaged");
    }

    public void ToggleCws(SimSession s, bool a)
    {
        if (a ? CwsA : CwsB) { CwsA = CwsB = false; RestoreLaw(s); return; }
        CmdA = CmdB = false; CwsA = a; CwsB = !a;
        Lateral = LateralMode.None; Vertical = VerticalMode.None;
        if (!lawSaved) { lawBeforeEngage = s.Model.Law; lawSaved = true; }
        s.Model.Law = ControlLaw.Assisted;            // control wheel steering: attitude hold, you fly
        Announce?.Invoke(a ? "CWS A" : "CWS B");
    }

    public void Disconnect(SimSession s, string why)
    {
        bool was = Engaged || CwsA || CwsB;
        CmdA = CmdB = CwsA = CwsB = false;
        Lateral = LateralMode.None; Vertical = VerticalMode.None; VsWindowOpen = false;
        RestoreLaw(s);
        if (was) Announce?.Invoke(why);
    }

    void RestoreLaw(SimSession s) { if (lawSaved) { s.Model.Law = lawBeforeEngage; lawSaved = false; } }

    public void PressLnav(SimSession s)
    {
        if (Lateral == LateralMode.Lnav) { Lateral = LateralMode.HdgHold; holdHeading = s.Model.Telemetry.HeadingDeg; return; }
        if (!s.Fms.HasRoute) { Announce?.Invoke("LNAV: no active route (MENU → Flight plan)"); return; }
        Lateral = LateralMode.Lnav;
        Announce?.Invoke($"LNAV · {s.Fms.ActiveWaypoint!.Name}");
    }

    public void PressHdgSel() { Lateral = Lateral == LateralMode.HdgSel ? LateralMode.None : LateralMode.HdgSel; }

    public void PressAltHld(SimSession s)
    {
        if (Vertical == VerticalMode.AltHold) { Vertical = VerticalMode.None; return; }
        Vertical = VerticalMode.AltHold; holdAltitude = s.Model.Telemetry.AltitudeFt; VsWindowOpen = false;
    }

    public void PressVs(SimSession s)
    {
        if (Vertical == VerticalMode.VertSpeed) { Vertical = VerticalMode.None; VsWindowOpen = false; return; }
        Vertical = VerticalMode.VertSpeed; VsWindowOpen = true;
        VertSpeedFpm = MathF.Round(s.Model.Telemetry.VerticalSpeedFpm / 100) * 100;
        if (AtArm) Thrust = ThrustMode.Speed;
    }

    public void PressLvlChg(SimSession s)
    {
        if (Vertical == VerticalMode.LvlChg) { Vertical = VerticalMode.None; return; }
        Vertical = VerticalMode.LvlChg; VsWindowOpen = false;
        if (AtArm) Thrust = AltitudeFt > s.Model.Telemetry.AltitudeFt ? ThrustMode.N1 : ThrustMode.Retard;
    }

    public void PressSpeed() { if (!AtArm) { Announce?.Invoke("Arm the A/T first"); return; } Thrust = Thrust == ThrustMode.Speed ? ThrustMode.Armed : ThrustMode.Speed; }
    public void PressN1() { if (!AtArm) { Announce?.Invoke("Arm the A/T first"); return; } Thrust = Thrust == ThrustMode.N1 ? ThrustMode.Armed : ThrustMode.N1; }

    public void ToggleAtArm(SimSession s)
    {
        AtArm = !AtArm;
        if (AtArm) { Thrust = ThrustMode.Armed; thrIntegral = s.Model.Controls.Throttle; }
        else { Thrust = ThrustMode.Off; Announce?.Invoke("A/T DISCONNECT"); }
    }

    /// <summary>Pilot moved the thrust levers by hand: the autothrottle lets go.</summary>
    public void ThrustOverride() { if (Thrust is ThrustMode.Speed or ThrustMode.N1 or ThrustMode.Retard) { Thrust = ThrustMode.Armed; } }

    public void AltIntervention(SimSession s) { if (Vertical == VerticalMode.AltHold) Vertical = AltitudeFt > s.Model.Telemetry.AltitudeFt + 100 || AltitudeFt < s.Model.Telemetry.AltitudeFt - 100 ? VerticalMode.LvlChg : VerticalMode.AltHold; }

    // knobs
    public void StepSpeed(int n) => SpeedKt = Math.Clamp(SpeedKt + n, 100, 340);
    public void StepHeading(int n) => HeadingDeg = ((HeadingDeg + n) % 360 + 360) % 360;
    public void StepAltitude(int n) => AltitudeFt = Math.Clamp(AltitudeFt + n * 100, 0, 41000);
    public void StepVertSpeed(int n)
    {
        if (!VsWindowOpen) return;
        float step = MathF.Abs(VertSpeedFpm) >= 1000 ? 100 : 50;
        VertSpeedFpm = Math.Clamp(VertSpeedFpm + n * step, -6000, 6000);
    }
    public void StepCourse(bool left, int n) { if (left) CourseLDeg = ((CourseLDeg + n) % 360 + 360) % 360; else CourseRDeg = ((CourseRDeg + n) % 360 + 360) % 360; }
    public void StepBankLimit(int n) => BankLimitDeg = Math.Clamp(BankLimitDeg + n * 5, 10, 30);

    // ================================================================ flying

    static float Wrap180(float d) { d %= 360; if (d > 180) d -= 360; if (d < -180) d += 360; return d; }

    /// <summary>Runs before the flight model step; writes stick and thrust demands.</summary>
    public void Update(SimSession s, float dt)
    {
        if (dt <= 0) return;
        var m = s.Model; var t = m.Telemetry;
        vsAccel += ((t.VerticalSpeedFpm - lastVs) / dt - vsAccel) * MathF.Min(1, dt * 4);
        lastVs = t.VerticalSpeedFpm;

        if (Engaged && (t.OnGround || t.Crashed)) Disconnect(s, "AUTOPILOT DISCONNECT");
        var c = m.Controls;

        bool airborne = !t.OnGround;
        HasRollGuidance = airborne && (Lateral != LateralMode.None);
        HasPitchGuidance = airborne && (Vertical != VerticalMode.None);
        if (HasRollGuidance || HasPitchGuidance)
        {
            // ---- roll: heading -> bank -> roll rate
            float bankTarget = 0;
            if (Lateral == LateralMode.HdgSel) bankTarget = Math.Clamp(Wrap180(HeadingDeg - t.HeadingDeg) * 1.3f, -BankLimitDeg, BankLimitDeg);
            else if (Lateral == LateralMode.Lnav)
            {
                if (!s.Fms.HasRoute) { Lateral = LateralMode.HdgHold; holdHeading = t.HeadingDeg; }
                else bankTarget = Math.Clamp(Wrap180(s.Fms.LnavHeading(new System.Numerics.Vector2(m.Position.X, m.Position.Z)) - t.HeadingDeg) * 1.3f, -25, 25);
            }
            else if (Lateral == LateralMode.HdgHold) bankTarget = Math.Clamp(Wrap180(holdHeading - t.HeadingDeg) * 1.3f, -10, 10);
            float rollRate = Math.Clamp((bankTarget - t.RollDeg) * 0.6f, -5, 5);      // deg/s
            FdRollDeg = Math.Clamp((bankTarget - t.RollDeg) * 0.6f, -15, 15);
            if (Engaged) c.Roll = rollRate / 15f;

            // ---- pitch: target vertical speed -> pitch rate
            float vsTarget = 0;
            float altErr = AltitudeFt - t.AltitudeFt;
            switch (Vertical)
            {
                case VerticalMode.AltHold:
                    vsTarget = Math.Clamp((holdAltitude - t.AltitudeFt) * 4, -1200, 1200);
                    break;
                case VerticalMode.AltAcq:
                    vsTarget = Math.Clamp(altErr * 4, -1500, 1500);
                    if (MathF.Abs(altErr) < 40) { Vertical = VerticalMode.AltHold; holdAltitude = AltitudeFt; }
                    break;
                case VerticalMode.VertSpeed:
                    vsTarget = VertSpeedFpm;
                    if (CaptureNow(altErr, VertSpeedFpm, t.VerticalSpeedFpm)) StartCapture();
                    break;
                case VerticalMode.LvlChg:
                    bool climb = altErr > 0;
                    // speed on elevator: too fast -> climb more / descend less
                    vsTarget = climb ? Math.Clamp(1500 + (t.IasKt - SpeedKt) * 120, 200, 4000)
                                     : Math.Clamp(-1800 + (t.IasKt - SpeedKt) * 120, -4500, -200);
                    if (CaptureNow(altErr, vsTarget, t.VerticalSpeedFpm)) StartCapture();
                    break;
                default:
                    vsTarget = t.VerticalSpeedFpm;
                    break;
            }
            float pitchRate = Math.Clamp((vsTarget - t.VerticalSpeedFpm) * 0.0022f - vsAccel * 0.0012f, -2.5f, 2.5f);   // deg/s
            FdPitchDeg = Math.Clamp(pitchRate * 2.5f, -10, 10);
            if (Engaged) c.Pitch = pitchRate / 6f;
        }

        // ---- autothrottle
        if (AtArm)
        {
            float target = c.Throttle;
            switch (Thrust)
            {
                case ThrustMode.Speed:
                    float err = SpeedKt - t.IasKt;
                    thrIntegral = Math.Clamp(thrIntegral + err * 0.004f * dt, 0, 1);
                    target = Math.Clamp(thrIntegral + err * 0.03f, 0, 1);
                    break;
                case ThrustMode.N1: target = 0.92f; thrIntegral = target; break;
                case ThrustMode.Retard: target = 0.0f; thrIntegral = target; break;
                default: thrIntegral = c.Throttle; break;
            }
            float rate = 0.18f * dt;
            c.Throttle = Math.Clamp(c.Throttle + Math.Clamp(target - c.Throttle, -rate, rate), 0, 1);
        }
        m.Controls = c;
    }

    static bool CaptureNow(float altErr, float vsTarget, float vs)
    {
        if (altErr * vs <= 0 && altErr * vsTarget <= 0) return false;     // moving away from the selected altitude
        float band = MathF.Max(150, MathF.Abs(vs) * 0.18f);
        return MathF.Abs(altErr) < band;
    }

    void StartCapture()
    {
        Vertical = VerticalMode.AltAcq; VsWindowOpen = false;
        if (AtArm) Thrust = ThrustMode.Speed;
        Announce?.Invoke("ALT ACQ");
    }

    // ================================================================ annunciations (Laminar 737 FMA codes)

    public int FmaSpeed => Thrust switch { ThrustMode.Armed => 1, ThrustMode.N1 => 2, ThrustMode.Speed => 3, ThrustMode.Retard => 7, _ => 0 };
    public int FmaRoll => Lateral switch { LateralMode.HdgSel => 1, LateralMode.Lnav => 3, _ => 0 };
    public int FmaPitch => Vertical switch
    {
        VerticalMode.VertSpeed => 1, VerticalMode.LvlChg => 2, VerticalMode.AltAcq => 3, VerticalMode.AltHold => 4, _ => 0,
    };
}
