// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org

  Copyright (C) 2021 by:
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

public class B737ISFDBackground : GaugeComponent
{

    public B737ISFDBackground()
    {
    printf("B737ISFDBackground constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 62; 
    m_PhysicalSize.y = 13;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {

    // Call base class to setup viewport and projection
    base.Render();

    int acf_type = m_pDataSource.GetAcfType();

    string buffer = ""; // temporary buffer for text
    memset(buffer,0,sizeof(buffer));
    
    float fontHeight = 6;
    float fontWidth = 5;
    FltPtr stdby_pressure = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      stdby_pressure = link_dataref_flt("laminar/B738/gauges/standby_altimeter_baro",-2);
    } else {
      stdby_pressure = link_dataref_flt("sim/cockpit/misc/barometer_setting",-2);
    }

    FltPtr stdby_pressure_mode = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      stdby_pressure_mode = link_dataref_flt("laminar/B738/gauges/standby_alt_mode",0);
    } else {
      stdby_pressure_mode = link_dataref_flt("sim/cockpit/misc/barometer_setting",-2);
    }    
    FltPtr stdby_std_mode = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      stdby_std_mode = link_dataref_flt("laminar/B738/gauges/standby_alt_std_mode",0);
    } else {
      stdby_std_mode = link_dataref_flt("sim/cockpit/misc/barometer_setting",-2);
    }    
    FltPtr isfd_horizontal = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      isfd_horizontal = link_dataref_flt("laminar/B738/gauges/standby_app_horz",0);
    } else {
      isfd_horizontal = link_dataref_flt("xpserver/isfd/app_horizontal",0);
    }
    FltPtr isfd_vertical = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      isfd_vertical = link_dataref_flt("laminar/B738/gauges/standby_app_vert",0);
    } else {
      isfd_vertical = link_dataref_flt("xpserver/isfd/app_vertical",0);
    }
    
    // Save matrix
    glMatrixMode(GL_MODELVIEW);
    glPushMatrix();

    glColor3ub(COLOR_GREEN);
    m_pFontManager.SetSize(m_Font, fontWidth, fontHeight);

    // Plot ISFD Mode
    if ((isfd_horizontal.V==1) && (isfd_vertical.V==1)) {
      buffer = "APP";
      m_pFontManager.Print(m_PhysicalSize.x*0.03f,m_PhysicalSize.y*0.2f, &buffer[0], m_Font);
    } else if (isfd_horizontal.V==1) {
      buffer = "BCRS";
      m_pFontManager.Print(m_PhysicalSize.x*0.03f,m_PhysicalSize.y*0.2f, &buffer[0], m_Font);
    }
    
    // Plot dialed barometric pressure in In Hg
    bool is_std = false;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (stdby_std_mode.V == 1.0f) is_std = true;
    } else {
      if (roundf(stdby_pressure.V*100) == 2992) is_std = true;
    }
      

    if (stdby_pressure.V != FLT_MISS) {
      if (is_std) {
	buffer = "STD";
	m_pFontManager.Print(m_PhysicalSize.x*0.77f,m_PhysicalSize.y*0.2f, &buffer[0], m_Font);
      } else {
	m_pFontManager.SetSize(m_Font, fontWidth*0.9f, fontHeight*0.9f);
	if (stdby_pressure_mode.V == 1) {
	  buffer = sprintf( "%4.0f HPA", stdby_pressure.V/0.029530f);
	  m_pFontManager.Print(m_PhysicalSize.x*0.51f,m_PhysicalSize.y*0.2f, &buffer[0], m_Font);
	} else {
	  buffer = sprintf( "%4.2f IN", stdby_pressure.V);
	  m_pFontManager.Print(m_PhysicalSize.x*0.57f,m_PhysicalSize.y*0.2f, &buffer[0], m_Font);
	}
      }
    }

    glPopMatrix();
  }

}
