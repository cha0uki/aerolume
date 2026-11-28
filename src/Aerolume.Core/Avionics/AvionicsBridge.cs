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
    public float SelectedAltitudeFt = 5000, SelectedSpeedKt = 210, SelectedHeadingDeg = 360;
    public float BaroInHg = 29.92f;

    public void Publish(SimSession sim, float dt)
    {
        var m = sim.Model;
        var t = m.Telemetry;
        var c = m.Config;
        RenderObject.Data.AcfType = 0;                     // generic X-Plane aircraft path

        SetI("sim/cockpit/electrical/avionics_on", 1);
        // attitude and heading
        SetF("sim/flightmodel/position/theta", t.PitchDeg);
        SetF("sim/flightmodel/position/phi", t.RollDeg);
        SetF("sim/flightmodel/position/psi", t.HeadingDeg);
        SetF("sim/flightmodel/position/mag_psi", t.HeadingDeg);
        SetF("sim/flightmodel/position/magnetic_variation", 0);
        SetF("sim/flightmodel/position/alpha", t.AlphaDeg);
        SetF("sim/flightmodel/position/y_agl", t.RadarAltitudeFt / Units.FtPerM);
        SetF("sim/flightmodel/position/vh_ind_fpm", t.VerticalSpeedFpm);
        SetF("sim/cockpit2/gauges/indicators/ground_track_mag_pilot", t.HeadingDeg);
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
        SetF("sim/cockpit/misc/barometer_setting", BaroInHg);
        SetF("sim/cockpit/misc/barometer_setting2", BaroInHg);
        SetF("sim/cockpit/misc/radio_altimeter_minimum", 200);
        SetF("sim/weather/aircraft/temperature_ambient_deg_c", 15 - 0.0065f * t.AltitudeFt / Units.FtPerM);
        // sim/time/framerate_period left unset: the EICAS would print an FPS counter
        // autopilot targets (MCP); FMA modes default off until the autopilot lands
        SetF("sim/cockpit/autopilot/airspeed", SelectedSpeedKt);
        SetI("sim/cockpit/autopilot/airspeed_is_mach", 0);
        SetF("sim/cockpit/autopilot/altitude", SelectedAltitudeFt);
        SetF("sim/cockpit2/autopilot/heading_dial_deg_mag_pilot", SelectedHeadingDeg);
        SetF("sim/cockpit/autopilot/autopilot_mode", 0);
        SetF("sim/cockpit/autopilot/flight_director_pitch", 0);
        SetF("sim/cockpit/autopilot/flight_director_roll", 0);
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
}

/// <summary>The captain's 737 display set, rendered into canvases (gauge millimetres).</summary>
public sealed class DisplaySet
{
    public readonly AvionicsBridge Bridge = new();
    public readonly Gauge Pfd = new B737PFD();
    public readonly Gauge Eicas = new B737EICAS();
    public readonly Gauge Isfd = new B737ISFD();
    public readonly Canvas PfdCanvas = new(), EicasCanvas = new(), IsfdCanvas = new();

    public void Update(SimSession sim, float dt)
    {
        Bridge.Publish(sim, dt);
        Pfd.RenderInto(PfdCanvas);
        Eicas.RenderInto(EicasCanvas);
        Isfd.RenderInto(IsfdCanvas);
    }
}
