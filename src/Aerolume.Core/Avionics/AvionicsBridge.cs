// Aerolume - feeds the xpopengc gauges from the Aerolume simulation.
// Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later

using Aerolume.Core.Avionics.B737;
using Aerolume.Core.Avionics.OpenGC;
using Aerolume.Core.Sim;
using static Aerolume.Core.Avionics.OpenGC.DataRefs;

namespace Aerolume.Core.Avionics;

/// <summary>Publishes simulation state under the X-Plane dataref names the ported gauges read.</summary>
public sealed class AvionicsBridge
{
    float lastIas, iasTrend;

    public void Publish(SimSession sim, float dt)
    {
        var m = sim.Model;
        var t = m.Telemetry;
        var c = m.Config;
        RenderObject.Data.AcfType = 3;                     // full 737 path (Zibo data set): FMA, FD, EFIS, ND map controls
        var ap = sim.Autopilot; var ef = sim.Efis;

        SetI("sim/cockpit/electrical/avionics_on", 1);
        PublishNavigation(sim);
        PublishSystems(sim, dt);
        // attitude and heading
        SetF("sim/flightmodel/position/theta", t.PitchDeg);
        SetF("sim/flightmodel/position/phi", t.RollDeg);
        SetF("sim/flightmodel/position/psi", t.HeadingDeg);
        SetF("sim/flightmodel/position/mag_psi", t.HeadingDeg);
        SetF("sim/flightmodel/position/magnetic_variation", 0);
        SetF("sim/flightmodel/position/alpha", t.AlphaDeg);
        SetF("sim/flightmodel/position/y_agl", t.RadarAltitudeFt / Units.FtPerM);
        SetF("sim/flightmodel/position/vh_ind_fpm", t.VerticalSpeedFpm);
        SetF("sim/cockpit2/gauges/indicators/slip_deg", 0);
        // air data (pilot, copilot and standby)
        if (dt > 0) iasTrend += ((t.IasKt - lastIas) / dt - iasTrend) * MathF.Min(1, dt * 1.5f);
        lastIas = t.IasKt;
        foreach (var side in new[] { "pilot", "copilot" })
        {
            SetF($"sim/cockpit2/gauges/indicators/airspeed_kts_{side}", t.IasKt);
            SetF($"sim/cockpit2/gauges/indicators/altitude_ft_{side}", t.AltitudeFt);
            SetF($"sim/cockpit2/gauges/indicators/mach_{side}", t.Mach);
            SetF($"sim/cockpit2/gauges/indicators/airspeed_acceleration_kts_sec_{side}", iasTrend);
        }
        SetF("sim/cockpit2/gauges/indicators/vvi_fpm_pilot", t.VerticalSpeedFpm);
        SetF("sim/cockpit2/gauges/indicators/altitude_ft_stby", t.AltitudeFt);
        SetF("sim/cockpit2/gauges/indicators/calibrated_airspeed_kts_stby", t.IasKt);
        float baro = ef.BaroStd ? 29.92f : ef.BaroInHg;
        SetF("sim/cockpit/misc/barometer_setting", baro);
        SetF("sim/cockpit/misc/barometer_setting2", baro);
        SetF("sim/cockpit/misc/radio_altimeter_minimum", ef.MinsBaro ? 0 : ef.Minimums);
        SetF("sim/weather/aircraft/temperature_ambient_deg_c", 15 - 0.0065f * t.AltitudeFt / Units.FtPerM);
        // sim/time/framerate_period left unset: the EICAS would print an FPS counter
        // autopilot targets (MCP) and mode annunciations
        SetF("sim/cockpit/autopilot/airspeed", ap.SpeedKt);
        SetI("sim/cockpit/autopilot/airspeed_is_mach", 0);
        SetF("sim/cockpit/autopilot/altitude", ap.AltitudeFt);
        SetF("sim/cockpit2/autopilot/heading_dial_deg_mag_pilot", ap.HeadingDeg);
        SetF("laminar/B738/autopilot/mcp_speed_dial_kts_mach", ap.SpeedKt);
        SetF("laminar/B738/autopilot/mcp_alt_dial", ap.AltitudeFt);
        SetF("laminar/B738/autopilot/mcp_hdg_dial", ap.HeadingDeg);
        for (int i = 0; i < 2; i++)
        {
            SetFArr("laminar/B738/autopilot/pfd_spd_mode", i, ap.FmaSpeed, 2);
            SetFArr("laminar/B738/autopilot/pfd_hdg_mode", i, ap.FmaRoll, 2);
            SetFArr("laminar/B738/autopilot/pfd_alt_mode", i, ap.FmaPitch, 2);
            foreach (var n in new[] { "pfd_spd_mode_arm", "pfd_hdg_mode_arm", "pfd_alt_mode_arm", "rec_thr_modes", "rec_hdg_modes", "rec_alt_modes" })
                SetFArr("laminar/B738/autopilot/" + n, i, 0, 2);
        }
        SetF("laminar/B738/autopilot/pfd_mode", ap.Engaged ? 2 : ap.FdCapt ? 1 : 0);
        SetF("laminar/B738/autopilot/pfd_mode_fo", ap.Engaged ? 2 : ap.FdFo ? 1 : 0);
        SetF("laminar/B738/autopilot/master_capt_status", ap.FdCapt ? 1 : 0);
        SetF("laminar/B738/autopilot/master_fo_status", ap.FdFo ? 1 : 0);
        SetF("laminar/B738/autopilot/cmd_a_status", ap.CmdA ? 1 : 0);
        SetF("laminar/B738/autopilot/cmd_b_status", ap.CmdB ? 1 : 0);
        SetF("laminar/B738/autopilot/autothrottle_status", ap.AtArm ? 1 : 0);
        foreach (var n in new[] { "rec_cmd_modes", "rec_cmd_modes_fo", "rec_thr2_modes", "single_ch_status", "autoland_status", "alt_disagree", "ias_disagree" })
            SetF("laminar/B738/autopilot/" + n, 0);
        foreach (var (side, fd) in new[] { ("pilot", ap.FdCapt), ("copilot", ap.FdFo) })
        {
            SetF($"laminar/B738/autopilot/fd_pitch_{side}_show", fd && ap.HasPitchGuidance ? 1 : 0);
            SetF($"laminar/B738/autopilot/fd_roll_{side}_show", fd && ap.HasRollGuidance ? 1 : 0);
            SetF($"laminar/B738/pfd/flight_director_pitch_{side}", ap.FdPitchDeg);
            SetF($"laminar/B738/pfd/flight_director_roll_{side}", ap.FdRollDeg);
        }
        SetI("laminar/B738/single_cue_fd", 0);
        SetF("sim/cockpit/autopilot/autopilot_mode", ap.Engaged ? 2 : 0);
        // EFIS control panel
        SetI("laminar/B738/EFIS/baro_set_std_pilot", ef.BaroStd ? 1 : 0);
        SetI("laminar/B738/EFIS/baro_set_std_copilot", ef.BaroStd ? 1 : 0);
        SetI("laminar/B738/EFIS_control/capt/baro_in_hpa", ef.BaroHpa ? 1 : 0);
        SetI("laminar/B738/EFIS_control/fo/baro_in_hpa", ef.BaroHpa ? 1 : 0);
        SetI("laminar/B738/EFIS/baro_sel_pilot_show", 0);
        SetI("laminar/B738/EFIS/baro_sel_copilot_show", 0);
        SetF("laminar/B738/EFIS/baro_sel_in_hg_pilot", ef.BaroInHg);
        SetF("laminar/B738/EFIS/baro_sel_in_hg_copilot", ef.BaroInHg);
        SetI("laminar/B738/EFIS_control/cpt/minimums", ef.MinsBaro ? 1 : 0);
        SetI("laminar/B738/EFIS_control/fo/minimums", ef.MinsBaro ? 1 : 0);
        SetF("laminar/B738/pfd/dh_pilot", ef.Minimums);
        SetF("laminar/B738/pfd/dh_copilot", ef.Minimums);
        SetI("laminar/B738/PFD/capt/alt_mode_is_meters", ef.Meters ? 1 : 0);
        SetI("laminar/B738/PFD/fo/alt_mode_is_meters", ef.Meters ? 1 : 0);
        SetI("laminar/B738/irs/irs_mode", 2);
        SetF("laminar/B738/toggle_switch/dspl_ctrl_pnl", 0);
        // speeds: flap placard (barber pole) and Vref bug on approach
        float[] placard = { 340, 250, 250, 250, 210, 200, 190, 175, 162 };
        int fi = Math.Clamp(m.Controls.FlapIndex, 0, placard.Length - 1);
        SetF("laminar/B738/pfd/max_speed", c.FlapLabels.Length == placard.Length ? placard[fi] : 340);
        SetF("laminar/B738/pfd/min_speed_show", 0);
        SetF("laminar/B738/pfd/min_maneuver_speed_show", 0);
        SetF("laminar/B738/pfd/max_maneuver_speed_show", 0);
        SetI("laminar/B738/pfd/no_vspd", 0);
        bool approach = !t.OnGround && m.Controls.GearDown && fi >= 6;
        SetF("laminar/B738/FMS/vref", c.ApproachKt - 5);
        SetF("laminar/B738/FMS/vref_bugs", approach ? 1 : 0);
        SetF("laminar/B738/FMS/vref_bugs_fo", approach ? 1 : 0);
        SetI("laminar/B738/FMS/v1r_bugs", 0);
        SetI("laminar/B738/FMS/v2_bugs", 0);
        foreach (var n in new[] { "up", "1", "2", "5", "10", "15", "25" }) SetI($"laminar/B738/pfd/flaps_{n}_show", 0);
        SetF("laminar/B738/pfd/rwy_altitude", 0);
        // standby instrument
        SetF("laminar/B738/gauges/standby_altitude_ft", t.AltitudeFt);
        SetF("laminar/B738/gauges/standby_altimeter_baro", baro);
        SetF("laminar/B738/gauges/standby_alt_std_mode", ef.BaroStd ? 1 : 0);
        SetF("laminar/B738/gauges/standby_alt_mode", 0);
        SetF("laminar/B738/gauges/standby_app_horz", 0);
        SetF("laminar/B738/gauges/standby_app_vert", 0);
        // no navaids yet: flags off
        foreach (var n in new[] { "nav1", "nav2" })
        {
            SetI($"sim/cockpit2/radios/indicators/{n}_display_horizontal", 0);
            SetI($"sim/cockpit2/radios/indicators/{n}_display_vertical", 0);
            SetI($"sim/cockpit2/radios/indicators/{n}_flag_glideslope", 1);
            SetI($"sim/cockpit/radios/{n}_CDI", 0);
            SetF($"sim/cockpit/radios/{n}_hdef_dot", 0);
            SetF($"sim/cockpit/radios/{n}_vdef_dot", 0);
            SetF($"sim/cockpit/radios/{n}_obs_degm", 0);
            SetF($"sim/cockpit/radios/{n}_obs_degm2", 0);
        }
        SetI("sim/cockpit2/annunciators/GPWS", 0);
        SetI("sim/operation/failures/rel_wind_shear", 0);
        SetI("xpserver/irs_mode", 2);
        SetI("laminar/B738/FMS/N1_mode", ap.Vertical == Aerolume.Core.Sim.VerticalMode.LvlChg && ap.AltitudeFt > t.AltitudeFt ? 2 : 0);
        SetI("xpserver/single_cue_fd", 0);

        // engines: map the single spool value onto two engines
        float n1 = 20 + t.Thrust * 82;                         // idle ≈ 20 %, max ≈ 102 %
        float n2 = 58 + t.Thrust * 42;
        float egt = 420 + t.Thrust * 470;
        float ff = (0.12f + t.Thrust * 1.1f) * 1000;           // kg/h per engine (approximate)
        for (int e = 0; e < 2; e++)
        {
            SetFArr("sim/flightmodel/engine/ENGN_N1_", e, n1);
            SetFArr("sim/flightmodel/engine/ENGN_N2_", e, n2);
            SetFArr("sim/cockpit2/engine/indicators/EGT_deg_cel", e, egt);
            SetFArr("sim/flightmodel/engine/ENGN_FF_", e, ff / 3600f);
            SetFArr("sim/flightmodel/engine/ENGN_oil_press", e, 40 + t.Thrust * 30);
            SetFArr("sim/flightmodel/engine/ENGN_oil_temp_c", e, 70 + t.Thrust * 40);
            SetFArr("sim/flightmodel/engine/ENGN_oil_quan", e, 0.9f);
            SetIArr("sim/cockpit/warnings/annunciators/oil_pressure_low", e, 0);
            SetIArr("sim/cockpit/warnings/annunciators/reverser_on", e, 0);
        }
        for (int e = 0; e < 2; e++)
        {
            SetF($"laminar/B738/engine/eng{e + 1}_N1_bug", 0.92f);          // fraction in the Zibo data set
            SetF($"laminar/B738/engine/eng{e + 1}_egt", egt);
            SetF($"laminar/B738/engine/indicators/eng{e + 1}_vib", 0.4f + t.Thrust * 0.6f);
            SetF($"laminar/B738/engine/start_valve{e + 1}", 0);
        }
        SetF("laminar/B738/hydraulic/A_pressure", 3000); SetF("laminar/B738/hydraulic/B_pressure", 3000);
        SetF("laminar/B738/hydraulic/hyd_A_qty", 98); SetF("laminar/B738/hydraulic/hyd_B_qty", 98);
        SetF("sim/aircraft/limits/green_hi_N1", 100); SetF("sim/aircraft/limits/red_hi_N1", 104);
        SetF("sim/aircraft/limits/red_hi_N2", 105);
        SetF("sim/aircraft/limits/green_hi_EGT", 900); SetF("sim/aircraft/limits/yellow_hi_EGT", 930); SetF("sim/aircraft/limits/red_hi_EGT", 950);
        // fuel (three tanks: left, centre, right)
        float fuel = c.FuelMass;
        SetF("sim/flightmodel/weight/m_fuel_total", fuel);
        SetF("sim/aircraft/weight/acf_m_fuel_tot", fuel * 1.6f);
        float[] split = { 0.35f, 0.30f, 0.35f };
        for (int i = 0; i < 3; i++)
        {
            SetFArr("sim/flightmodel/weight/m_fuel", i, fuel * split[i], 9);
            SetFArr("sim/aircraft/overflow/acf_tank_rat", i, split[i], 9);
        }
        SetF("sim/cockpit2/hydraulics/indicators/hydraulic_pressure_1", 3000);
        SetF("sim/cockpit2/hydraulics/indicators/hydraulic_pressure_2", 3000);
        SetF("sim/cockpit2/hydraulics/indicators/hydraulic_fluid_ratio_1", 0.98f);
        SetF("sim/cockpit2/hydraulics/indicators/hydraulic_fluid_ratio_2", 0.98f);
    }

    string navLoadedFor = "?";

    float brakeL = 0.3f, brakeR = 0.3f;

    /// <summary>Flight control positions, brakes and hydraulics for the lower display unit's SYS page.</summary>
    void PublishSystems(SimSession sim, float dt)
    {
        var m = sim.Model; var t = m.Telemetry; var s = m.Surfaces; var c = m.Controls;
        SetF("laminar/yoke/pitch", Math.Clamp(-s.X, -1, 1));
        SetF("sim/aircraft/controls/acf_elev_up", 22); SetF("sim/aircraft/controls/acf_elev_dn", 15);
        SetFArr("sim/flightmodel2/wing/elevator1_deg", 0, -s.X * (s.X > 0 ? 22 : 15), 48);
        // right roll: left aileron down (+), right aileron up (-)
        SetF("sim/aircraft/controls/acf_ail1_up", 20); SetF("sim/aircraft/controls/acf_ail1_dn", 15);
        SetFArr("sim/flightmodel2/wing/aileron1_deg", 0, s.Y * (s.Y > 0 ? 15 : 20), 48);
        SetFArr("sim/flightmodel2/wing/aileron1_deg", 1, -s.Y * (s.Y > 0 ? 20 : 15), 48);
        SetF("sim/aircraft/controls/acf_rudd_lr", 27); SetF("sim/aircraft/controls/acf_rudd_rr", 27);
        SetFArr("sim/flightmodel2/wing/rudder1_deg", 0, s.Z * 27, 48);
        SetF("sim/aircraft/controls/acf_splr_up", 60);
        float spoiler = c.Spoilers ? (t.OnGround ? 60 : 30) : 0;
        SetFArr("sim/flightmodel2/wing/spoiler1_deg", 0, spoiler, 48);
        SetFArr("sim/flightmodel2/wing/spoiler1_deg", 1, spoiler, 48);
        SetF("sim/aircraft/gear/acf_nw_steerdeg1", 78);
        SetFArr("sim/flightmodel2/gear/tire_steer_actual_deg", 0, t.OnGround ? Math.Clamp(c.Yaw + c.Roll, -1, 1) * 78 : 0, 10);
        // brake temperature index (0..10): heats with braking energy, cools slowly
        float braking = t.OnGround ? (c.ParkingBrake ? 0 : c.Brakes) * t.GroundSpeedKt : 0;
        float heat = braking * 0.0009f * dt, cool = 0.004f * dt;
        brakeL = Math.Clamp(brakeL + heat - cool * (brakeL - 0.3f), 0, 10);
        brakeR = Math.Clamp(brakeR + heat - cool * (brakeR - 0.3f), 0, 10);
        SetF("laminar/B738/systems/brake_temp_left_in", brakeL); SetF("laminar/B738/systems/brake_temp_left_out", brakeL * 0.97f);
        SetF("laminar/B738/systems/brake_temp_right_in", brakeR); SetF("laminar/B738/systems/brake_temp_right_out", brakeR * 0.97f);
    }

    /// <summary>Position, track, speeds, EFIS map selections and the navigation database for the ND.</summary>
    void PublishNavigation(SimSession sim)
    {
        var m = sim.Model; var t = m.Telemetry; var ef = sim.Efis; var ap = sim.Autopilot;
        // fixes on the active route are drawn by the route layer, so the fix layer leaves them out
        string routeKey = sim.Fms.RouteName + ":" + string.Join(",", sim.Fms.Legs.Select(l => l.Name));
        if (navLoadedFor != routeKey)
        {
            var db = RenderObject.Nav;
            db.Clear();
            var onRoute = sim.Fms.Legs.Select(l => l.Name).ToHashSet();
            foreach (var f in NavWorld.Fixes) if (!f.IsRunway && !onRoute.Contains(f.Name)) { var (la, lo) = f.LatLon; db.AddFix(f.Name, la, lo); }
            foreach (var (id, pos, type, freq) in NavWorld.Navaids) { var (la, lo) = GeoRef.ToLatLon(pos.X, pos.Y); db.AddNavaid(id, la, lo, type, freq); }
            var (alat, alon) = GeoRef.ToLatLon(0, 0);
            db.AddAirport(NavWorld.AirportId, alat, alon);
            navLoadedFor = routeKey;
        }
        var (lat, lon) = GeoRef.ToLatLon(m.Position.X, m.Position.Z);
        SetF("sim/flightmodel/position/latitude", (float)lat);
        SetF("sim/flightmodel/position/longitude", (float)lon);
        SetF("sim/flightmodel/position/elevation", m.Position.Y);
        var v = m.Velocity;
        float gs = MathF.Sqrt(v.X * v.X + v.Z * v.Z);
        float track = gs > 2 ? (MathF.Atan2(v.X, -v.Z) * 180 / MathF.PI + 360) % 360 : t.HeadingDeg;
        SetF("sim/flightmodel/position/groundspeed", gs);
        SetF("sim/flightmodel/position/true_airspeed", v.Length());
        SetF("sim/flightmodel/position/indicated_airspeed", t.IasKt);
        SetF("sim/flightmodel/misc/h_ind", t.AltitudeFt);
        SetF("sim/cockpit2/gauges/indicators/ground_track_mag_pilot", track);
        SetF("sim/cockpit2/gauges/indicators/ground_track_mag_copilot", track);
        SetF("sim/cockpit2/gauges/indicators/wind_speed_kts", 0);
        SetF("sim/cockpit2/gauges/indicators/wind_heading_deg_mag", 0);
        SetF("sim/weather/wind_direction_degt", 0);
        SetF("sim/cockpit/autopilot/vertical_velocity", ap.VertSpeedFpm);
        SetF("laminar/B738/autopilot/course_pilot", ap.CourseLDeg);
        SetF("laminar/B738/autopilot/course_copilot", ap.CourseRDeg);
        SetI("laminar/B738/nd/hdg_bug_line", 0);
        foreach (var side in new[] { "capt", "fo" })
        {
            SetI($"laminar/B738/EFIS_control/{side}/map_mode_pos", ef.NdMode);
            SetI($"laminar/B738/EFIS_control/{side}/exp_map", ef.NdCentred ? 0 : 1);
            SetI($"laminar/B738/EFIS/{side}/map_range", ef.RangeIndex);
            SetI($"laminar/B738/EFIS_control/{side}/vor1_off_pos", 0);
            SetI($"laminar/B738/EFIS_control/{side}/vor2_off_pos", 0);
        }
        foreach (var pre in new[] { "laminar/B738/EFIS/", "laminar/B738/EFIS/fo/" })
        {
            SetI(pre + "EFIS_fix_on", ef.NdOverlays.Contains("WPT") ? 1 : 0);
            SetI(pre + "EFIS_airport_on", ef.NdOverlays.Contains("ARPT") ? 1 : 0);
            SetI(pre + "EFIS_vor_on", ef.NdOverlays.Contains("STA") ? 1 : 0);
        }
        SetF("laminar/B738/fms/rnp", 1.0f); SetF("laminar/B738/fms/anp", 0.05f);
        SetI("laminar/B738/pfd/nd_vert_path", 0);
        SetF("laminar/B738/nd/tc_show", 0); SetF("laminar/B738/nd/td_show", 0);
        SetI("laminar/B738/pfd/vor1_show", 0); SetI("laminar/B738/pfd/vor2_show", 0);
        B737NAVRouteLayer.Fms = sim.Fms;
        B737NAVRouteLayer.ClockHours = (sim.Time switch { TimeOfDay.Dusk => 18.5, TimeOfDay.Night => 22.0, _ => 13.0 }) + sim.Clock / 3600.0;
    }
}

/// <summary>The captain's 737 display set plus the MCP readouts and lights, rendered into canvases (gauge millimetres).</summary>
public sealed class DisplaySet
{
    public readonly AvionicsBridge Bridge = new();
    public readonly Gauge Pfd = new B737PFD();
    public readonly Gauge Eicas = new B737EICAS();
    public readonly Gauge Isfd = new B737ISFD();
    public readonly Gauge Nd = new B737NAV();
    public readonly Gauge LowerDu = new B737LOWERDU();
    public readonly Canvas PfdCanvas = new(), EicasCanvas = new(), IsfdCanvas = new(), NdCanvas = new(), LowerDuCanvas = new();
    readonly Canvas[] canvases = new Canvas[(int)DisplayId.Count];

    public DisplaySet()
    {
        for (int i = 0; i < canvases.Length; i++) canvases[i] = new Canvas();
        canvases[(int)DisplayId.Pfd] = PfdCanvas; canvases[(int)DisplayId.Eicas] = EicasCanvas; canvases[(int)DisplayId.Isfd] = IsfdCanvas; canvases[(int)DisplayId.Nd] = NdCanvas; canvases[(int)DisplayId.LowerDu] = LowerDuCanvas;
    }

    public Canvas this[DisplayId id] => canvases[(int)id];

    public void Update(SimSession sim, float dt)
    {
        Bridge.Publish(sim, dt);
        Pfd.RenderInto(PfdCanvas);
        Eicas.RenderInto(EicasCanvas);
        Isfd.RenderInto(IsfdCanvas);
        if (sim.Efis.NdMode == 3 && sim.Fms.ActiveWaypoint is { } cw && Nd is B737NAV nav)
        {
            // PLAN mode is centred on the active waypoint: set it before any layer draws
            var (la, lo) = cw.LatLon;
            nav.SetMapCtrLat((float)la); nav.SetMapCtrLon((float)lo);
        }
        Nd.RenderInto(NdCanvas);
        if (sim.LowerDuPage == 1) LowerDu.RenderInto(LowerDuCanvas);
        else LowerDuCanvas.Begin(200, 200);                // blank lower DU (its normal state)
        var ap = sim.Autopilot;
        Text(DisplayId.McpCrsL, 62, 25, $"{Deg(ap.CourseLDeg):000}");
        Text(DisplayId.McpIas, 114, 25, $"{ap.SpeedKt:0}");
        Text(DisplayId.McpHdg, 67, 26, $"{Deg(ap.HeadingDeg):000}");
        Text(DisplayId.McpAlt, 118, 26, $"{ap.AltitudeFt:0}");
        Text(DisplayId.McpVs, 117, 26, ap.VsWindowOpen ? $"{ap.VertSpeedFpm:+0;-0;0}" : "");
        Text(DisplayId.McpCrsR, 62, 24, $"{Deg(ap.CourseRDeg):000}");
        Light(DisplayId.LtAtArm, ap.AtArm);
        Light(DisplayId.LtN1, ap.Thrust == ThrustMode.N1);
        Light(DisplayId.LtSpeed, ap.Thrust == ThrustMode.Speed);
        Light(DisplayId.LtLvlChg, ap.Vertical == VerticalMode.LvlChg);
        Light(DisplayId.LtHdgSel, ap.Lateral == LateralMode.HdgSel);
        Light(DisplayId.LtLnav, ap.Lateral == LateralMode.Lnav);
        Light(DisplayId.LtAltHld, ap.Vertical == VerticalMode.AltHold);
        Light(DisplayId.LtVs, ap.Vertical == VerticalMode.VertSpeed);
        Light(DisplayId.LtCmdA, ap.CmdA); Light(DisplayId.LtCmdB, ap.CmdB);
        Light(DisplayId.LtCwsA, ap.CwsA); Light(DisplayId.LtCwsB, ap.CwsB);
    }

    static int Deg(float d) { int v = (int)MathF.Round(d) % 360; return v <= 0 ? v + 360 : v; }

    /// <summary>A readout window: right-aligned digits, sized from the window height (1 unit = 1 texture pixel).</summary>
    void Text(DisplayId id, float w, float h, string text)
    {
        var c = this[id];
        c.Begin(w, h);
        if (text.Length == 0) return;
        float size = h * 0.62f;
        float tw = StrokeFont.Width(text, size);
        GL.Current = c;
        GL.glColor3ub(new Rgb(235, 232, 220));
        RenderObject.Fonts.SetSize(0, size, size);
        RenderObject.Fonts.Print(w - tw - h * 0.25f, h * 0.2f, text, 0);
    }

    /// <summary>A button light: a filled bar when on, nothing when off (the painted button shows through).</summary>
    void Light(DisplayId id, bool on)
    {
        var c = this[id];
        c.Begin(10, 2);
        if (!on) return;
        GL.Current = c;
        GL.glColor3ub(new Rgb(150, 255, 170));
        GL.glRectd(0, 0, 10, 2);
    }
}
