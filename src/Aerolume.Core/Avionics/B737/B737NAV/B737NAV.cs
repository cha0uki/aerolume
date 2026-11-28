// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Copyright (C) 2015-2024 by:
      Reto Stockli

  This program is free software; you can redistribute it and/or
  modify it under the terms of the GNU General Public License as
  published by the Free Software Foundation; either version 2 of the
  License, or (at your option) any later version.

  This program is distributed in the hope that it will be useful, but
  WITHOUT ANY WARRANTY; without even the implied warranty of
  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
  General Public License for more details.

  You should have received a copy of the GNU General Public License
  along with this program; if not, write to the Free Software
  Foundation, Inc., 675 Mass Ave, Cambridge, MA 02139, USA.

=========================================================================*/
#pragma warning disable CS0162, CS0168, CS0219, CS0414, CS0649, CS0169, CS8618, CS8625, CS8600, CS8602, CS8604, IDE0059
using Aerolume.Core.Avionics.OpenGC;
using static Aerolume.Core.Avionics.OpenGC.GL;
using static Aerolume.Core.Avionics.OpenGC.CMath;
using static Aerolume.Core.Avionics.OpenGC.DataRefs;
using static Aerolume.Core.Avionics.OpenGC.OgcUtil;

namespace Aerolume.Core.Avionics.B737;

public partial class B737NAV : Gauge
{
    protected bool m_MapCenter;
    protected int m_MapMode;
    protected float m_MapRange;
    protected float m_MapCtrLon;
    protected float m_MapCtrLat;
    protected float m_MapHeading;

    public B737NAV()
    {
  printf("B737NAV constructed\n");
        
  // We want to draw an outline
  this.SetGaugeOutline(false);

  // Initialize Map Type Variables valid for all Subcomponents
  m_MapCenter = false;
  m_MapMode = 1;
  m_MapRange = 20;

  m_MapCtrLon = FLT_MISS;
  m_MapCtrLat = FLT_MISS;
  
  m_Font = m_pFontManager.LoadDefaultFont();
 
  // Specify our physical size and position
  m_PhysicalPosition.x = 0;
  m_PhysicalPosition.y = 0;
  
  m_PhysicalSize.x = 200;
  m_PhysicalSize.y = 200;

  // (Aerolume: DEM layer not ported)

  // (Aerolume: WXR layer not ported)

  var pMapExp = new B737NAVMapModeExpanded();
  pMapExp.SetParentRenderObject(this);
  pMapExp.SetPosition(m_PhysicalPosition.x,m_PhysicalPosition.y);
  pMapExp.SetSize(m_PhysicalSize.x,m_PhysicalSize.y);
  pMapExp.SetNAVGauge(this);
  this.AddGaugeComponent(pMapExp);

  var pMapPlan = new B737NAVMapModePlan();
  pMapPlan.SetParentRenderObject(this);
  pMapPlan.SetPosition(m_PhysicalPosition.x,m_PhysicalPosition.y);
  pMapPlan.SetSize(m_PhysicalSize.x,m_PhysicalSize.y);
  pMapPlan.SetNAVGauge(this);
  this.AddGaugeComponent(pMapPlan);
    
  var pDrawStat = new B737NAVDrawStations();
  pDrawStat.SetParentRenderObject(this);
  pDrawStat.SetPosition(m_PhysicalPosition.x,m_PhysicalPosition.y);
  pDrawStat.SetSize(m_PhysicalSize.x,m_PhysicalSize.y);
  pDrawStat.SetNAVGauge(this);
  this.AddGaugeComponent(pDrawStat);

  var pDrawFMC = new B737NAVRouteLayer();   // Aerolume: route layer fed by the Aerolume FMS
  pDrawFMC.SetParentRenderObject(this);
  pDrawFMC.SetPosition(m_PhysicalPosition.x,m_PhysicalPosition.y);
  pDrawFMC.SetSize(m_PhysicalSize.x,m_PhysicalSize.y);
  pDrawFMC.SetNAVGauge(this);
  this.AddGaugeComponent(pDrawFMC);
  
  // (Aerolume: TCAS layer not ported)

  var pDrawStatic = new B737NAVDrawStatic();
  pDrawStatic.SetParentRenderObject(this);
  pDrawStatic.SetPosition(m_PhysicalPosition.x,m_PhysicalPosition.y);
  pDrawStatic.SetSize(m_PhysicalSize.x,m_PhysicalSize.y);
  pDrawStatic.SetNAVGauge(this);
  this.AddGaugeComponent(pDrawStatic);
}

    public override void Render()
    {
  
  int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
  bool is_captain = (this.GetArg() == 0);
 
  IntP avionics_on= link_dataref_int("sim/cockpit/electrical/avionics_on");
  IntP irs_mode = null!;
  if (acf_type == 3) {
    irs_mode = link_dataref_int("laminar/B738/irs/irs_mode");
  } else {
    irs_mode = link_dataref_int("xpserver/irs_mode");
    irs_mode.V = 2;
  }
  
  if (avionics_on.V == 1) {
    
    FltPtr aircraftLat= link_dataref_dbl("sim/flightmodel/position/latitude",-4);
    FltPtr aircraftLon= link_dataref_dbl("sim/flightmodel/position/longitude",-4);
    FltPtr track_mag = null!;
    if (is_captain) {
      track_mag = link_dataref_flt("sim/cockpit2/gauges/indicators/ground_track_mag_pilot",-1);
    } else {
      track_mag = link_dataref_flt("sim/cockpit2/gauges/indicators/ground_track_mag_copilot",-1);
    }
    
    FltPtr magnetic_variation= link_dataref_flt("sim/flightmodel/position/magnetic_variation",-1);

    // Get Map Mode (APP/VOR/MAP/PLN)
    IntP map_mode = null!;
    if (acf_type == 3) {
      if (is_captain) {
	map_mode = link_dataref_int("laminar/B738/EFIS_control/capt/map_mode_pos");
      } else {
	map_mode = link_dataref_int("laminar/B738/EFIS_control/fo/map_mode_pos");
      }
    } else {
      if (is_captain) {
	map_mode = link_dataref_int("xpserver/map_mode_capt");
	//map_mode.V = 0;
      } else {
	map_mode = link_dataref_int("xpserver/map_mode_fo");
      }
    }

    if (map_mode.V != INT_MISS) {
      m_MapMode = map_mode.V;
    }

    if (m_MapMode != 3) {
      SetMapCtrLon(aircraftLon.V);
      SetMapCtrLat(aircraftLat.V);
      // map shows TRACK MAG, but symbols have coordinates TRACK TRUE, so watch out in sub-modules!
      //m_MapHeading = track_mag.V - magnetic_variation.V; 
      m_MapHeading = track_mag.V;
    } else {
      // set throught DrawFMC gauge component when reading center FMS waypoint
      m_MapHeading = 0.0f;
    }

    // if IRS is not aligned disable map display
    if (irs_mode.V != 2) m_MapHeading = FLT_MISS;
    
    //    printf("%f %f \n",m_MapCtrLon,m_MapCtrLat);
    
    // Get Map Centered vs. Expanded Mode
    IntP map_expanded = null!;
    if (acf_type == 3) {
      if (is_captain) {
	map_expanded = link_dataref_int("laminar/B738/EFIS_control/capt/exp_map");
      } else {
	map_expanded = link_dataref_int("laminar/B738/EFIS_control/fo/exp_map");
      }
      if (map_expanded.V != INT_MISS) {
	if (map_expanded.V == 1) {
	  m_MapCenter = false;
	} else {
	  m_MapCenter = true;
	}
      }
      if (map_mode.V == 3) {
	m_MapCenter = true;
      }
    } else {
      // leave default (Expanded map)
    }
   
    // Get Navigation Map Range Selector Position and determine maximum displayable range
    IntP rangesel = null!;
    if (acf_type == 3) {
      if (is_captain) {
	rangesel = link_dataref_int("laminar/B738/EFIS/capt/map_range");
      } else {
	rangesel = link_dataref_int("laminar/B738/EFIS/fo/map_range");
      }
    } else {
      if (is_captain) {
	rangesel = link_dataref_int("xpserver/map_range_capt");
      } else {
	rangesel = link_dataref_int("xpserver/map_range_fo");
      }
    }

    //  printf("%i %i\n",map_mode.V,rangesel.V);
     
    if (rangesel.V == 0) {
      m_MapRange = 5.0f;
    } else if (rangesel.V == 1) {
      m_MapRange = 10.0f;
    } else if (rangesel.V == 2) {
      m_MapRange = 20.0f;
    } else if (rangesel.V == 3) {
      m_MapRange = 40.0f;
    } else if (rangesel.V == 4) {
      m_MapRange = 80.0f;
    } else if (rangesel.V == 5) {
      m_MapRange = 160.0f;
    } else if (rangesel.V == 6) {
      m_MapRange = 320.0f;
    } else if (rangesel.V == 7) {
      m_MapRange = 640.0f;
    } else {
      m_MapRange = 40.0f;
    }
    if ((acf_type != 2) && (acf_type != 3)) {
      /* map range starts at 10 nm for regular ACF */
      m_MapRange *= 2;
    }

    /* Centered Mode: forward range is only half of the selected range */
    if ((m_MapCenter) && (m_MapMode != 3)) {
      m_MapRange /= 2;
    }

    // Call base class Render once all the new NAV states have been set
    base.Render();

  } else {
    // Draw green rectangle in upper left of gauge to show it is loaded (red if X-plane is not yet connected)
    base.ResetGaugeCoordinateSystem();
    if (avionics_on.V == 0) {
      // Valid dataref: Connection to X-Plane intact
      glColor3ub(COLOR_GREEN);
    } else {
      // Likely missing dataref: Connection to X-Plane not yet done
      glColor3ub(COLOR_RED);
    }
    glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(5,m_PhysicalSize.y-5);
    glVertex2f(10,m_PhysicalSize.y-5);
    glVertex2f(10,m_PhysicalSize.y-10);
    glVertex2f(5,m_PhysicalSize.y-10);
    glEnd();  
  } // Display powered?

  float fps = GetFPS();
  CStr buffer = new(5);

  if (fps != FLT_MISS) {
    glColor3ub(COLOR_RED);
    buffer = sprintf( "%i",(int) round(fps) );
    this.m_pFontManager.SetSize(m_Font, 5, 5);
    this.m_pFontManager.Print(m_PhysicalSize.x-15, m_PhysicalSize.y-10, buffer, m_Font);    
  }
  
  
}

}
