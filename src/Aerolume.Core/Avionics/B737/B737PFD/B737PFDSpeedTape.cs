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

public class B737PFDSpeedTape : GaugeComponent
{
    protected float indent_x;

    public B737PFDSpeedTape()
    {
    printf("B737PFDSpeedTape constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 34; // make the clip region larger to handle speed bug
    m_PhysicalSize.y = 136;
    indent_x = m_PhysicalSize.x - 10;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {
    // Call base class to setup viewport and projection
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
    bool is_captain = (this.GetArg() == 0);

    float lineWidth = 3.0f;
    float fontHeight = 5;
    float fontWidth = 5;
   
    // indicated air speed (knots)
    FltPtr speed_knots = null!;
    if (is_captain) {
      speed_knots = link_dataref_flt("sim/cockpit2/gauges/indicators/airspeed_kts_pilot",-1);
    } else {
      speed_knots = link_dataref_flt("sim/cockpit2/gauges/indicators/airspeed_kts_copilot",-1);
    }

    // change of airspeed (knots / second)
    FltPtr speed_acceleration = null!;
    if (is_captain) {
      speed_acceleration = link_dataref_flt("sim/cockpit2/gauges/indicators/airspeed_acceleration_kts_sec_pilot",-1);
    } else {
      speed_acceleration = link_dataref_flt("sim/cockpit2/gauges/indicators/airspeed_acceleration_kts_sec_copilot",-1);
    }
    
    // Autopilot speed (knots)
    FltPtr ap_speed = null!;
    IntP ap_speed_is_mach = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      ap_speed = link_dataref_flt("laminar/B738/autopilot/mcp_speed_dial_kts_mach",0);
      ap_speed_is_mach = link_dataref_int("sim/cockpit/autopilot/airspeed_is_mach");  
    } else if (acf_type == 1) {
      ap_speed = link_dataref_flt("x737/systems/athr/MCPSPD_spd",0);
      ap_speed_is_mach = link_dataref_int("x737/systems/athr/MCPSPD_ismach");  
    } else {
      ap_speed = link_dataref_flt("sim/cockpit/autopilot/airspeed",0);
      ap_speed_is_mach = link_dataref_int("sim/cockpit/autopilot/airspeed_is_mach");  
    }
 
    FltPtr ias_disagree = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      ias_disagree = link_dataref_flt("laminar/B738/autopilot/ias_disagree",0);
    }
    
    // minimum and maximum speeds
    FltPtr min_speed = null!;
    FltPtr min_speed_show = null!;
    FltPtr max_speed = null!;
    FltPtr min_maneuver_speed = null!;
    FltPtr min_maneuver_speed_show = null!;
    FltPtr max_maneuver_speed = null!;
    FltPtr max_maneuver_speed_show = null!;

    FltPtr flap0 = null!;
    FltPtr flap1 = null!;
    FltPtr flap2 = null!;
    FltPtr flap5 = null!;
    FltPtr flap10 = null!;
    FltPtr flap15 = null!;
    FltPtr flap25 = null!;
    IntP flap_show_0 = null!;
    IntP flap_show_1 = null!;
    IntP flap_show_2 = null!;
    IntP flap_show_5 = null!;
    IntP flap_show_10 = null!;
    IntP flap_show_15 = null!;
    IntP flap_show_25 = null!;
    if ((acf_type == 2) || (acf_type ==3)) {
      min_speed = link_dataref_flt("laminar/B738/pfd/min_speed",0);
      min_speed_show = link_dataref_flt("laminar/B738/pfd/min_speed_show",0);
      max_speed = link_dataref_flt("laminar/B738/pfd/max_speed",0);
      min_maneuver_speed = link_dataref_flt("laminar/B738/pfd/min_maneuver_speed",0);
      min_maneuver_speed_show = link_dataref_flt("laminar/B738/pfd/min_maneuver_speed_show",0);
      max_maneuver_speed = link_dataref_flt("laminar/B738/pfd/max_maneuver_speed",0);
      max_maneuver_speed_show = link_dataref_flt("laminar/B738/pfd/max_maneuver_speed_show",0);

      flap0 = link_dataref_flt("laminar/B738/pfd/flaps_up",0);
      flap1 = link_dataref_flt("laminar/B738/pfd/flaps_1",0);
      flap2 = link_dataref_flt("laminar/B738/pfd/flaps_2",0);
      flap5 = link_dataref_flt("laminar/B738/pfd/flaps_5",0);
      flap10 = link_dataref_flt("laminar/B738/pfd/flaps_10",0);
      flap15 = link_dataref_flt("laminar/B738/pfd/flaps_15",0);
      flap25 = link_dataref_flt("laminar/B738/pfd/flaps_25",0);
      flap_show_0 = link_dataref_int("laminar/B738/pfd/flaps_up_show");
      flap_show_1 = link_dataref_int("laminar/B738/pfd/flaps_1_show");
      flap_show_2 = link_dataref_int("laminar/B738/pfd/flaps_2_show");
      flap_show_5 = link_dataref_int("laminar/B738/pfd/flaps_5_show");
      flap_show_10 = link_dataref_int("laminar/B738/pfd/flaps_10_show");
      flap_show_15 = link_dataref_int("laminar/B738/pfd/flaps_15_show");
      flap_show_25 = link_dataref_int("laminar/B738/pfd/flaps_25_show");      
    }
    
    // other speeds (only currently for x737)
    FltPtr v1 = null!;
    FltPtr v2 = null!;
    FltPtr v2_15 = null!;
    FltPtr vr = null!;
    FltPtr vref = null!;
    IntP v1_show = null!;
    IntP v2_show = null!;
    IntP v2_15_show = null!;
    IntP vr_show = null!;
    IntP vref_show = null!;
    if ((acf_type == 2) || (acf_type ==3)) {
      v1 = link_dataref_flt("laminar/B738/FMS/v1",0);
      v1_show = link_dataref_int("laminar/B738/FMS/v1r_bugs");
      v2 = link_dataref_flt("laminar/B738/FMS/v2",0);
      v2_show = link_dataref_int("laminar/B738/FMS/v2_bugs");
      v2_15 = link_dataref_flt("laminar/B738/FMS/v2_15",0);
      v2_15_show = link_dataref_int("laminar/B738/FMS/v2_bugs");
      vr = link_dataref_flt("laminar/B738/FMS/vr",0);
      vr_show = link_dataref_int("laminar/B738/FMS/v1r_bugs");
      vref = link_dataref_flt("laminar/B738/FMS/vref",0);
      vref_show = link_dataref_int("laminar/B738/FMS/vref_bugs");
    } else if (acf_type == 1) {
      v1 = link_dataref_flt("x737/systems/FMC/SPDREF_v1",0);
      v2 = link_dataref_flt("x737/systems/FMC/SPDREF_v2",0);
      vr = link_dataref_flt("x737/systems/FMC/SPDREF_vr",0);
      vref = link_dataref_flt("x737/systems/FMC/SPDREF_vref",0);
    } else {
      v1 = link_dataref_flt("xpserver/v1",0);
      v2 = link_dataref_flt("xpserver/v2",0);
      vr = link_dataref_flt("xpserver/vr",0);
      vref = link_dataref_flt("xpserver/vref",0);
    }
          
    if (speed_knots.V != FLT_MISS) {

      // Speed for integer calculations
      int ias_int = (int)( (int)((int) speed_knots.V));
      float ias_flt = speed_knots.V;
     
      // The speed tape doesn't display speeds < 30 or > 999
      /* if(ias_flt < 10.0f)
	 {
	 ias_flt = 10.0f;
	 ias_int = (int)( 10);
	 } */
  
      if(ias_flt > 999.0f)
	{
	  ias_flt = 999.0f;
	  ias_int = (int)( 999);
	}

      // Save matrix
      glMatrixMode(GL_MODELVIEW);
      glPushMatrix();

      // Draw in gray-blue
      glColor3ub(COLOR_GRAYBLUE);

      // Draw the background rectangle
      glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
      glBegin(GL_POLYGON);
      glVertex2f(0.0f, 0.0f);
      glVertex2f(0.0f, m_PhysicalSize. y);
      glVertex2f(indent_x, m_PhysicalSize.y);
      glVertex2f(indent_x, 0.0f);
      glVertex2f(0.0f, 0.0f);
      glEnd();
  
      // Tick marks are space every 10 kph vertically
      // The tick spacing represents how far apart they are in physical
      // units
      float tickSpacing = 11.3f;
      float tickWidth = 3.7f;
      float fontIndent = 6;

      m_pFontManager.SetSize(m_Font, fontHeight, fontWidth);

      CStr buffer = new(10);
      CStr buffer2 = new(10);
      buffer.Clear();
      buffer2.Clear();

      int nextHighestIAS = (int)( (int)((ias_int/10)*10));

      if (nextHighestIAS < ias_int)
	nextHighestIAS += 10;

      // The vertical offset is how high in physical units the next highest 10's
      // airspeed is above the arrow. For airspeeds divisible by 10, this is 0.0f I.e. 120, 130
      // etc. are all aligned with the arrow
      float vertOffset = (float) nextHighestIAS - ias_flt;
  
      // Vertical location of the tick mark
      float tickLocation = 0;

      glColor3ub(COLOR_WHITE);
      glLineWidth(lineWidth);

      float i = 0; // counter
      int tickSpeed = (int)( (int)( 0)); // speed represented by tick mark
      int charSpd = (int)( (int)( 0)); // speed for computing text digits

      // Draw ticks up from the center
      for (i = 0; i <= ((m_PhysicalSize.y/2) / tickSpacing) + 1; i += 1.0f)
	{
	  tickSpeed = (int)(nextHighestIAS + (int)(i*10.0f));
	  tickLocation = (m_PhysicalSize.y/2) + i*tickSpacing+vertOffset;
    
	  // do not draw negative tick speeds
	  if (tickSpeed >= 0) {
    
	    glLineWidth(lineWidth);
	    glBegin(GL_LINES);
	    glVertex2f(indent_x - tickWidth, tickLocation);
	    glVertex2f(indent_x, tickLocation);
	    glEnd();

	    if( (tickSpeed % 20)==0 )
	      {
		float texty = tickLocation - fontHeight / 2;

		charSpd = (int)(tickSpeed);

		if(charSpd >= 100)
		  {
		    // 100's
		    //_itoa( charSpd / 100, buffer, 10);
		    buffer = sprintf( "%i", charSpd/100);
		    m_pFontManager.Print(fontIndent, texty, buffer, m_Font);
		    charSpd = (int)(charSpd-100*(int)(charSpd/100));
	    
		    // draw second digit if tickSpeed is multiplier of 100
		    if (charSpd == 0) {
		      buffer = sprintf( "%i", charSpd/10);
		      m_pFontManager.Print(fontIndent + fontWidth, texty, buffer, m_Font);
		    }
		  }

		if(charSpd >= 10)
		  {
		    // 10's
		    //_itoa( charSpd / 10, buffer, 10);
		    buffer = sprintf( "%i", charSpd/10);
		    m_pFontManager.Print(fontIndent + fontWidth, texty, buffer, m_Font);
		    charSpd = (int)(charSpd-10*(int)(charSpd/10));
		  }
	
		buffer = sprintf( "%i", 0);
		m_pFontManager.Print(fontIndent + fontWidth*2, texty, buffer, m_Font);
	      }
    
	  }

	}

      // Draw ticks down from the center
      for (i = 1; i <= ((m_PhysicalSize.y/2) / tickSpacing) + 1; i += 1.0f)
	{
	  tickSpeed = (int)( (int) nextHighestIAS - i*10);
	  
	  // Only draw ticks if they are positive
	  if( tickSpeed >= 0)
	    {
	      tickLocation = (m_PhysicalSize.y/2) - ( (i-1) * tickSpacing) - (10 - vertOffset);

	      glLineWidth(lineWidth);
	      glBegin(GL_LINES);
	      glVertex2f(indent_x - tickWidth, tickLocation);
	      glVertex2f(indent_x, tickLocation);
	      glEnd();

	      if( (tickSpeed % 20)==0 )
		{
		  float texty = tickLocation - fontHeight / 2;

		  charSpd = (int)(tickSpeed);

		  if(charSpd >= 100)
		    {
		      // 100's
		      //_itoa( charSpd / 100, buffer, 10);
		      buffer = sprintf( "%i", charSpd/100);
		      m_pFontManager.Print(fontIndent, texty, buffer, m_Font);
		      charSpd = (int)(charSpd-100*(int)(charSpd/100));

		      // draw second digit if tickSpeed is multiplier of 100
		      if (charSpd == 0) {
			buffer = sprintf( "%i", charSpd/10);
			m_pFontManager.Print(fontIndent + fontWidth, texty, buffer, m_Font);
		      }
		    }

		  if (charSpd >=10)
		    {
		      // 10's
		      //_itoa( charSpd / 10, buffer, 10);
		      buffer = sprintf( "%i", charSpd/10);
		      m_pFontManager.Print(fontIndent + fontWidth, texty, buffer, m_Font);
		      charSpd = (int)(charSpd-10*(int)(charSpd/10));
		    }

		  buffer = sprintf( "%i", 0);
		  m_pFontManager.Print(fontIndent + fontWidth*2, texty, buffer, m_Font);
		}
	    }
	}
      
 	
      // draw red minimum and maximum speed rectangles

      if ((acf_type == 2) || (acf_type == 3)) {
	if ((min_speed.V != FLT_MISS) && (min_speed_show.V == 1.0f)) {
	  float minspdLocation = (float)(min_speed.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;

	  int nbox = (int)( (int)((int) (minspdLocation / tickSpacing*0.30f * 5.0f + 3.0f)));

	  if (nbox > 0) {
	    glColor3ub(COLOR_RED);
	    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
	    for (i=0;i<nbox;i++) {
	      glBegin(GL_POLYGON);
	      glVertex2f(indent_x+tickSpacing*0.35f, minspdLocation-tickSpacing*0.30f*i*2);
	      glVertex2f(indent_x+tickSpacing*0.35f, minspdLocation-tickSpacing*0.30f*(i*2+1));
	      glVertex2f(indent_x,                  minspdLocation-tickSpacing*0.30f*(i*2+1));
	      glVertex2f(indent_x,                  minspdLocation-tickSpacing*0.30f*i*2);
	      glEnd();
	    }
	  }

	  if ((min_maneuver_speed.V != FLT_MISS) && (min_maneuver_speed_show.V == 1.0f)) {
	    float minmaneuverspdLocation = (float)(min_maneuver_speed.V - ias_flt) *
	      tickSpacing / 10.0f + m_PhysicalSize.y/2;
	    glColor3ub(COLOR_ORANGE);
	    glLineWidth(lineWidth);
	    glBegin(GL_LINE_STRIP);
	    glVertex2f(indent_x+tickSpacing*0.175f, minspdLocation);
	    glVertex2f(indent_x+tickSpacing*0.175f, minmaneuverspdLocation);
	    glVertex2f(indent_x, minmaneuverspdLocation);
	    glEnd();	
	  }
	}
      }
      
      if ((acf_type == 2) || (acf_type == 3)) {
	if (max_speed.V != FLT_MISS) {
	  float maxspdLocation = (float)(max_speed.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;

	  int nbox = (int)( (int)((int) ((m_PhysicalSize.y - maxspdLocation) / tickSpacing*0.30f * 5.0f + 3.0f)));

	  if (nbox > 0) {
	    glColor3ub(COLOR_RED);
	    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
	    for (i=0;i<nbox;i++) {
	      glBegin(GL_POLYGON);
	      glVertex2f(indent_x+tickSpacing*0.35f, maxspdLocation+tickSpacing*0.30f*i*2);
	      glVertex2f(indent_x+tickSpacing*0.35f, maxspdLocation+tickSpacing*0.30f*(i*2+1));
	      glVertex2f(indent_x,                  maxspdLocation+tickSpacing*0.30f*(i*2+1));
	      glVertex2f(indent_x,                  maxspdLocation+tickSpacing*0.30f*i*2);
	      glEnd();
	    }
	  }
	  
	  if ((max_maneuver_speed.V != FLT_MISS) && (max_maneuver_speed_show.V == 1.0f)) {
	    float maxmaneuverspdLocation = (float)(max_maneuver_speed.V - ias_flt) *
	      tickSpacing / 10.0f + m_PhysicalSize.y/2;
	    glColor3ub(COLOR_ORANGE);
	    glLineWidth(lineWidth);
	    glBegin(GL_LINE_STRIP);
	    glVertex2f(indent_x+tickSpacing*0.175f, maxspdLocation);
	    glVertex2f(indent_x+tickSpacing*0.175f, maxmaneuverspdLocation);
	    glVertex2f(indent_x, maxmaneuverspdLocation);
	    glEnd();	
	  }
	}
      }

      if (ap_speed.V != FLT_MISS) {
	// draw MCP dialed speed if within the speed tape range (PLEASE ADAPT FOR AP MACH SPEEED)
	float mcpspdLocation = 0;
	if (ap_speed_is_mach.V == 1) {
	  // approximate knots with standard formula (20degC / dry air)
	  mcpspdLocation = (float)(ap_speed.V * 661.0f - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	} else {
	  mcpspdLocation = (float)(ap_speed.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	}

	//printf("%f %i %f \n",ap_speed.V, ap_speed_is_mach.V, mcpspdLocation);
	
	// keep MCP speed within bounds of tape
	mcpspdLocation = fmin(fmax(0.0f,mcpspdLocation),m_PhysicalSize.y);

	// draw a magenta MCP altitude indicator
	glLineWidth(lineWidth);
	glColor3ub(COLOR_MAGENTA);
	glBegin(GL_LINE_LOOP);
	glVertex2f(indent_x-5.0f, mcpspdLocation);
	glVertex2f(indent_x, mcpspdLocation+tickSpacing*0.3f);
	glVertex2f(m_PhysicalSize.x-2.0f, mcpspdLocation+tickSpacing*0.3f);
	glVertex2f(m_PhysicalSize.x-2.0f, mcpspdLocation-tickSpacing*0.3f);
	glVertex2f(indent_x, mcpspdLocation-tickSpacing*0.3f);
	glEnd();
    
      }

      // draw reference speeds
      if ((acf_type == 2) || (acf_type == 3)) {
	if ((vref.V != FLT_MISS) && (vref.V != 0.0f) && (vref_show.V == 1)) {
	  float vLocation = (float)(vref.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
    
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "REF";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);

	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();    
	}
	if ((v1.V != FLT_MISS) && (v1.V != 0.0f) && (v1_show.V == 1)) {
	  float vLocation = (float)(v1.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
    
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "V1";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);

	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
    
	}
	if ((v2.V != FLT_MISS) && (v2.V != 0.0f) && (v2_show.V == 1)) {
	  float vLocation = (float)(v2.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
    
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "V2";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);

	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
    
	}
	if ((vr.V != FLT_MISS) && (vr.V != 0.0f) && (vr_show.V == 1)) {
	  float vLocation = (float)(vr.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
    
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "VR";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);

	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
      }
      
      /* Speeds only specific to ZIBO */
      if ((acf_type == 2) || (acf_type == 3)) {
	if ((v2_15.V != FLT_MISS) && (v2_15.V != 0.0f) && (v2_15_show.V == 1)) {
	  float vLocation = (float)(v2_15.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_WHITE);
	  glLineWidth(lineWidth);

	  glBegin(GL_LINE_LOOP);
	  glVertex2f(indent_x-3.0f, vLocation);
	  glVertex2f(indent_x, vLocation+tickSpacing*0.15f);
	  glVertex2f(m_PhysicalSize.x-6.0f, vLocation+tickSpacing*0.15f);
	  glVertex2f(m_PhysicalSize.x-6.0f, vLocation-tickSpacing*0.15f);
	  glVertex2f(indent_x, vLocation-tickSpacing*0.15f);
	  glEnd();
 	  
	}
	
	if ((flap0.V != FLT_MISS) && (flap_show_0.V == 1)) {
	  float vLocation = (float)(flap0.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "UP";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);
	  
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
	if ((flap1.V != FLT_MISS) && (flap_show_1.V == 1)) {
	  float vLocation = (float)(flap1.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "1";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);
	  
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
	if ((flap2.V != FLT_MISS) && (flap_show_2.V == 1)) {
	  float vLocation = (float)(flap2.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "2";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);
	  
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
	if ((flap5.V != FLT_MISS) && (flap_show_5.V == 1)) {
	  float vLocation = (float)(flap5.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "5";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);
	  
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
	if ((flap10.V != FLT_MISS) && (flap_show_10.V == 1)) {
	  float vLocation = (float)(flap10.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "10";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);
	  
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
	if ((flap15.V != FLT_MISS) && (flap_show_15.V == 1)) {
	  float vLocation = (float)(flap15.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "15";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);
	  
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
	if ((flap25.V != FLT_MISS) && (flap_show_25.V == 1)) {
	  float vLocation = (float)(flap25.V - ias_flt) * tickSpacing / 10.0f + m_PhysicalSize.y/2;
	  
	  glColor3ub(COLOR_GREEN);
	  buffer2 = "25";
	  m_pFontManager.SetSize(m_Font, 0.7f*fontHeight, 0.7f*fontWidth);
	  m_pFontManager.Print(indent_x+1.5f, vLocation-0.35f*fontHeight, buffer2, m_Font);
	  
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - 0.5f*tickWidth, vLocation);
	  glVertex2f(indent_x + 1.0f, vLocation);
	  glEnd();
	}
	
      }

      if ((speed_acceleration.V != FLT_MISS) && (fabs(speed_acceleration.V) > 0.1f)) {
	float vLocation = (float)(speed_acceleration.V*10.0f) * tickSpacing / 10.0f + m_PhysicalSize.y/2;

	glColor3ub(COLOR_GREEN);
	glLineWidth(lineWidth);
	glBegin(GL_LINES);
	glVertex2f(indent_x - tickWidth, m_PhysicalSize.y/2);
	glVertex2f(indent_x - tickWidth/2, m_PhysicalSize.y/2);
	glEnd();	
	glBegin(GL_LINES);
	glVertex2f(indent_x - tickWidth/2, m_PhysicalSize.y/2);
	glVertex2f(indent_x - tickWidth/2, vLocation);
	glEnd();
	if (speed_acceleration.V > 0.0f) {
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - tickWidth/2, vLocation);
	  glVertex2f(indent_x - tickWidth/2 - tickWidth/3, vLocation - tickWidth/2);
	  glEnd();	
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - tickWidth/2, vLocation);
	  glVertex2f(indent_x - tickWidth/2 + tickWidth/3, vLocation - tickWidth/2);
	  glEnd();
	} else {
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - tickWidth/2, vLocation);
	  glVertex2f(indent_x - tickWidth/2 - tickWidth/3, vLocation + tickWidth/2);
	  glEnd();	
	  glBegin(GL_LINES);
	  glVertex2f(indent_x - tickWidth/2, vLocation);
	  glVertex2f(indent_x - tickWidth/2 + tickWidth/3, vLocation + tickWidth/2);
	  glEnd();
	}
      }

      if ((acf_type == 2) || (acf_type == 3)) {
	if (ias_disagree.V == 1.0f) {
	  glColor3ub(COLOR_ORANGE);
	  fontWidth = 3.5f;
	  fontHeight = 4.0f;
	  m_pFontManager.SetSize(m_Font, 0.95f*fontWidth, fontHeight);
	  buffer = sprintf( "IAS");
	  m_pFontManager.Print(0.0f,2.5f*fontHeight, buffer, m_Font);
	  buffer = sprintf( "DISAGREE");
	  m_pFontManager.Print(0.0f,1.0f*fontHeight, buffer, m_Font);
	}
      }
      
    }
      
    glPopMatrix();
  }

}
