// Aerolume - flight plan layer for the 737 navigation display (magenta route, waypoints, active waypoint data).
// Written for Aerolume's FMS in the drawing conventions of xpopengc's B737NAVDrawFMC.
// Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later

using System.Numerics;
using Aerolume.Core.Avionics.OpenGC;
using Aerolume.Core.Sim;
using static Aerolume.Core.Avionics.OpenGC.GL;
using static Aerolume.Core.Avionics.OpenGC.CMath;
using static Aerolume.Core.Avionics.OpenGC.DataRefs;

namespace Aerolume.Core.Avionics.B737;

public sealed class B737NAVRouteLayer : NavComponent
{
    /// <summary>Set by the avionics bridge each frame.</summary>
    public static Fms? Fms;
    public static double ClockHours;

    public B737NAVRouteLayer() { m_Font = m_pFontManager.LoadDefaultFont(); }

    public override void Render()
    {
        base.Render();
        var fms = Fms;
        bool mapCenter = m_NAVGauge.GetMapCenter();
        int mapMode = m_NAVGauge.GetMapMode();
        float mapRange = m_NAVGauge.GetMapRange();
        float heading_map = m_NAVGauge.GetMapHeading();
        if (heading_map == FLT_MISS || mapMode < 2) return;        // route only in MAP and PLAN
        var magvar = link_dataref_flt("sim/flightmodel/position/magnetic_variation", -1);
        var acLat = link_dataref_dbl("sim/flightmodel/position/latitude", -4);
        var acLon = link_dataref_dbl("sim/flightmodel/position/longitude", -4);
        float mv = magvar.V == FLT_MISS ? 0 : magvar.V;

        float fontSize = 4.0f * m_PhysicalSize.x / 150.0f;
        float lineWidth = 3.0f;
        float acf_y = mapCenter ? 0.5f : 0.2f;
        float map_size = m_PhysicalSize.y * (0.888f - acf_y);
        float ss = m_PhysicalSize.y * 0.02f;

        bool hasRoute = fms != null && fms.HasRoute;
        if (mapMode == 3 && hasRoute)
        {
            // PLAN: centred on the active waypoint, north up
            var (la, lo) = fms!.ActiveWaypoint!.LatLon;
            m_NAVGauge.SetMapCtrLat((float)la); m_NAVGauge.SetMapCtrLon((float)lo);
        }
        float ctrLon = m_NAVGauge.GetMapCtrLon(), ctrLat = m_NAVGauge.GetMapCtrLat();
        if (ctrLon == FLT_MISS || ctrLat == FLT_MISS) return;

        if (hasRoute)
        {
            Vector2 Screen(Waypoint w)
            {
                var (la, lo) = w.LatLon;
                lonlat2gnomonic((float)lo, (float)la, out float e, out float n, ctrLon, ctrLat);
                return new Vector2(e / 1852.0f / mapRange * map_size, -n / 1852.0f / mapRange * map_size);
            }

            glPushMatrix();
            glTranslatef(m_PhysicalSize.x * 0.5f, m_PhysicalSize.y * (mapMode == 3 ? 0.5f : acf_y), 0);
            glRotatef(mapMode == 3 ? 0 : heading_map - mv, 0, 0, 1);

            var legs = fms!.Legs;
            int act = fms.Active;
            // magenta line from the aircraft (start of the active leg) through the rest of the route
            var start = fms.LegStart(GeoRef.ToWorld(acLat.V, acLon.V));
            var sLL = GeoRef.ToLatLon(start.X, start.Y);
            lonlat2gnomonic((float)sLL.lon, (float)sLL.lat, out float se, out float sn, ctrLon, ctrLat);
            var prev = new Vector2(se / 1852.0f / mapRange * map_size, -sn / 1852.0f / mapRange * map_size);
            glColor3ub(COLOR_VIOLET);
            glLineWidth(lineWidth * 1.4f);
            for (int i = act; i < legs.Count; i++)
            {
                var p = Screen(legs[i]);
                if (i > act) glColor3ub(COLOR_WHITE);           // legs beyond the active one: white (not yet active)
                glBegin(GL_LINES);
                glVertex2f(prev.X, prev.Y);
                glVertex2f(p.X, p.Y);
                glEnd();
                prev = p;
            }
            // waypoints still ahead
            for (int i = act; i < legs.Count; i++)
            {
                var w = legs[i];
                var p = Screen(w);
                if (p.Length() > map_size * 1.6f) continue;
                glPushMatrix();
                glTranslatef(p.X, p.Y, 0);
                glRotatef(mapMode == 3 ? 0 : -(heading_map - mv), 0, 0, 1);
                if (i == act) glColor3ub(COLOR_VIOLET); else glColor3ub(COLOR_WHITE);
                if (w.IsRunway)
                {
                    // runway symbol: two parallel lines along the runway course (18 / 36 run north-south)
                    float len = MathF.Max(3000f / 1852.0f / mapRange * map_size, 2.5f);
                    float wd = MathF.Max(0.15f * mapRange / 10.0f / mapRange * map_size, 0.8f);
                    glRotatef(mapMode == 3 ? 0 : heading_map - mv, 0, 0, 1);
                    float dir = w.Name == "RW36" ? 1 : -1;
                    glLineWidth(lineWidth);
                    glBegin(GL_LINES);
                    glVertex2f(-wd, 0); glVertex2f(-wd, dir * len);
                    glVertex2f(wd, 0); glVertex2f(wd, dir * len);
                    glEnd();
                    glRotatef(mapMode == 3 ? 0 : -(heading_map - mv), 0, 0, 1);
                    m_pFontManager.SetSize(m_Font, 0.65f * fontSize, 0.65f * fontSize);
                    m_pFontManager.Print(4, -6, w.Name, m_Font);
                }
                else
                {
                    glLineWidth(lineWidth);
                    glBegin(GL_LINE_LOOP);
                    glVertex2f(0.15f * ss, 0.15f * ss); glVertex2f(1.0f * ss, 0);
                    glVertex2f(0.15f * ss, -0.15f * ss); glVertex2f(0, -1.0f * ss);
                    glVertex2f(-0.15f * ss, -0.15f * ss); glVertex2f(-1.0f * ss, 0);
                    glVertex2f(-0.15f * ss, 0.15f * ss); glVertex2f(0, 1.0f * ss);
                    glEnd();
                    m_pFontManager.SetSize(m_Font, 0.65f * fontSize, 0.65f * fontSize);
                    m_pFontManager.Print(4, -6, w.Name, m_Font);
                    if (w.AltFt > 0)
                        m_pFontManager.Print(4, -11, w.AltFt >= 8000 ? sprintf("FL%03i", (int)w.AltFt / 100) : sprintf("%i", (int)w.AltFt), m_Font);
                }
                glPopMatrix();
            }
            glPopMatrix();
        }

        // active waypoint, ETA and distance (upper right)
        glColor3ub(COLOR_VIOLET);
        m_pFontManager.SetSize(m_Font, 0.9f * fontSize, 1.0f * fontSize);
        if (hasRoute)
        {
            var w = fms!.ActiveWaypoint!;
            m_pFontManager.Print(0.82f * m_PhysicalSize.x, 0.95f * m_PhysicalSize.y, w.Name, m_Font);
            glColor3ub(COLOR_WHITE);
            var ac = GeoRef.ToWorld(acLat.V, acLon.V);
            float dist = Vector2.Distance(ac, w.Pos) / 1852.0f;
            var gs = link_dataref_flt("sim/flightmodel/position/groundspeed", 0);
            float gsKt = gs.V == FLT_MISS ? 0 : gs.V * 1.944f;
            if (gsKt > 30)
            {
                double eta = (ClockHours + dist / gsKt) % 24;
                int hour = (int)eta; float minute = (float)((eta - hour) * 60);
                m_pFontManager.Print(0.82f * m_PhysicalSize.x, 0.91f * m_PhysicalSize.y, sprintf("%02d%04.1f z", hour, minute), m_Font);
            }
            else m_pFontManager.Print(0.82f * m_PhysicalSize.x, 0.91f * m_PhysicalSize.y, "--------z", m_Font);
            m_pFontManager.Print(0.82f * m_PhysicalSize.x, 0.87f * m_PhysicalSize.y, sprintf("%.1f NM", dist), m_Font);
        }
        else
        {
            glColor3ub(COLOR_WHITE);
            m_pFontManager.Print(0.82f * m_PhysicalSize.x, 0.91f * m_PhysicalSize.y, "--------z", m_Font);
            m_pFontManager.Print(0.82f * m_PhysicalSize.x, 0.87f * m_PhysicalSize.y, "----- NM", m_Font);
        }
    }
}
