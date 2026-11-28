// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
 
  Copyright (C) 2001-2021 by:
  Original author:
  Damion Shelton
  Contributors (in alphabetical order):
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

public class B737PFDAltitudeTickerMeters : GaugeComponent
{

    public B737PFDAltitudeTickerMeters()
    {
    printf("B737PFDAltitudeTickerMeters constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 24.5f;
    m_PhysicalSize.y = 8;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {
    // Call base class to setup viewport and projection
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
    bool is_captain = (this.GetArg() == 0);
    
    float lineWidth = 1.5f;
    float fontHeight = 4.5f;
    float fontWidth = 4.25f;

    if ((acf_type == 2) || (acf_type == 3)) {
      
      IntP alt_is_meters = null!;
      if (is_captain) {
	alt_is_meters = link_dataref_int("laminar/B738/PFD/capt/alt_mode_is_meters");
      } else {
	alt_is_meters = link_dataref_int("laminar/B738/PFD/fo/alt_mode_is_meters");
      }
 
      if (alt_is_meters.V == 1) {

	// Draw black background
	glLineWidth(lineWidth);
	glColor3ub(COLOR_BLACK);
	glRectd(0.0f,0.0f,24.5f,8.0f);
	glEnd();

	// White border around background
	glLineWidth(lineWidth);
	glColor3ub(COLOR_WHITE);
	glBegin(GL_LINE_LOOP);
	glVertex2f(0.0f,0.0f);
	glVertex2f(24.5f,0.0f);
	glVertex2f(24.5f,8.0f);
	glVertex2f(0.0f,8.0f);
	glEnd();

	// Get the barometric altitude (feet)
	FltPtr pressure_altitude = null!;
	if (is_captain) {
	  pressure_altitude = link_dataref_flt("sim/cockpit2/gauges/indicators/altitude_ft_pilot",0);
	} else {
	  pressure_altitude = link_dataref_flt("sim/cockpit2/gauges/indicators/altitude_ft_copilot",0);
	}

	if (pressure_altitude.V != FLT_MISS) {
 
	  CStr buffer = new(12);
	  buffer.Clear();

	  int alt_meters = (int)( (int)((int) pressure_altitude.V * 0.3048f));
	  
	  float x = 16.0f;
	  float y = 1.5f;
	  
	  glColor3ub(COLOR_WHITE);
 	  m_pFontManager.SetSize(m_Font, 1.0f*fontWidth, 1.15f*fontHeight);
	  if (alt_meters >= 10000) {
	    buffer = sprintf( "%d", alt_meters);
	    m_pFontManager.Print(x-0.85f*4.0f*fontWidth,y, buffer, m_Font);
	  } else if (alt_meters > 1000) {
	    buffer = sprintf( "%d", alt_meters);
	    m_pFontManager.Print(x-0.85f*3.0f*fontWidth,y, buffer, m_Font);
	  } else {
	    buffer = sprintf( "%03d", alt_meters);
	    m_pFontManager.Print(x-0.85f*2.0f*fontWidth,y, buffer, m_Font);
	  }

	  glColor3ub(COLOR_CYAN);
	  buffer = sprintf( "M");
	  m_pFontManager.SetSize(m_Font, 0.75f*fontWidth, 0.9f*fontHeight);
	  m_pFontManager.Print(x+4.0f,y, buffer, m_Font);

	}

      } // altitude is displayed in meters

    } // ZIBO?
    
  }

}
