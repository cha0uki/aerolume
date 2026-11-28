// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737MapModeExpanded.cpp,v $

  Last modification:
  Date:      $Date: 2015/09/11 $
  Version:   $Revision: $
  Author:    $Author: stockli $
  
  Copyright (c) 2001-2015 Damion Shelton and Reto Stockli
  All rights reserved.
  See Copyright.txt or http://www.opengc.org/Copyright.htm for details.

  This software is distributed WITHOUT ANY WARRANTY; without even 
  the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR 
  PURPOSE.  See the above copyright notice for more information.

  =========================================================================*/
#pragma warning disable CS0162, CS0168, CS0219, CS0414, CS0649, CS0169, CS8618, CS8625, CS8600, CS8602, CS8604, IDE0059
using Aerolume.Core.Avionics.OpenGC;
using static Aerolume.Core.Avionics.OpenGC.GL;
using static Aerolume.Core.Avionics.OpenGC.CMath;
using static Aerolume.Core.Avionics.OpenGC.DataRefs;
using static Aerolume.Core.Avionics.OpenGC.OgcUtil;

namespace Aerolume.Core.Avionics.B737;

public class B737NAVDrawStatic : NavComponent
{

    public B737NAVDrawStatic()
    {
    printf("B737NAVDrawStatic constructed\n");
    
    m_Font = m_pFontManager.LoadDefaultFont();
    
    m_NAVGauge = null;

  }

    public override void Render()
    {
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
  
    bool is_captain = (this.GetArg() == 0);
    bool is_copilot = (this.GetArg() == 1);

    // bool mapCenter = m_NAVGauge.GetMapCenter();
    int mapMode = (int)( (int)(m_NAVGauge.GetMapMode()));
    // float mapRange = m_NAVGauge.GetMapRange();
    float heading_map =  m_NAVGauge.GetMapHeading();
    FltPtr magnetic_variation= link_dataref_flt("sim/flightmodel/position/magnetic_variation",-1);
 
    // define geometric stuff
    float fontSize = 4.0f * m_PhysicalSize.x / 150.0f;
    float lineWidth = 1.5f * m_PhysicalSize.x / 100.0f;
   
    CStr buffer = new(36);
    
    // float dtor = 0.0174533f; /* radians per degree */
    // float radeg = 57.2958f;  /* degree per radians */

    // define ACF center position in relative coordinates
    /*
      float acf_x = 0;
      float acf_y = 0;
      if (mapCenter) {
      acf_x = 0.500f;
      acf_y = 0.500f;
      } else {
      acf_x = 0.500f;
      acf_y = 0.200f;
      }
    */
    //    float map_x_min = 0.000f;
    //    float map_x_max = 1.000f;
    //    float map_y_min = 0.040f;
    // float map_y_max = 0.888f;
    // float map_size = m_PhysicalSize.y*(map_y_max-acf_y);
     
    // What's the heading?
    //FltPtr heading_true= link_dataref_flt("sim/flightmodel/position/psi",-1);
    FltPtr heading_mag= link_dataref_flt("sim/flightmodel/position/mag_psi",-1);
    FltPtr track_mag = null!;
    if (is_captain) {
      track_mag = link_dataref_flt("sim/cockpit2/gauges/indicators/ground_track_mag_pilot",-1);
    } else {
      track_mag = link_dataref_flt("sim/cockpit2/gauges/indicators/ground_track_mag_copilot",-1);
    }
    
    /* link x-plane datarefs needed for NAV display */
    FltPtr ground_speed= link_dataref_flt("sim/flightmodel/position/groundspeed",0);
    FltPtr air_speed= link_dataref_flt("sim/flightmodel/position/true_airspeed",0);
    FltPtr wind_direction_mag= link_dataref_flt("sim/cockpit2/gauges/indicators/wind_heading_deg_mag",0);
    // FltPtr wind_direction_mag= link_dataref_flt("sim/weather/wind_direction_degt",0);
    FltPtr wind_speed= link_dataref_flt("sim/cockpit2/gauges/indicators/wind_speed_kts",0);

    IntP efis1_selector = null!;
    IntP efis2_selector = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (is_captain) {
	efis1_selector = link_dataref_int("laminar/B738/EFIS_control/capt/vor1_off_pos");
	efis2_selector = link_dataref_int("laminar/B738/EFIS_control/capt/vor2_off_pos");
      } else {
	efis1_selector = link_dataref_int("laminar/B738/EFIS_control/fo/vor1_off_pos");
	efis2_selector = link_dataref_int("laminar/B738/EFIS_control/fo/vor2_off_pos");
      }
    } else {
      if (is_captain) {
	efis1_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_1_selection_pilot");
	efis2_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_2_selection_pilot");
      } else {
	efis1_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_1_selection_copilot");
	efis2_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_2_selection_copilot");
      }
    }
    BytePtr nav1_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/nav1_nav_id",150,-1);
    BytePtr nav2_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/nav2_nav_id",150,-1);
    BytePtr adf1_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/adf1_nav_id",150,-1);
    BytePtr adf2_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/adf2_nav_id",150,-1);
    IntP nav1_has_dme= link_dataref_int("sim/cockpit2/radios/indicators/nav1_has_dme");
    IntP nav2_has_dme= link_dataref_int("sim/cockpit2/radios/indicators/nav2_has_dme");
    IntP adf1_has_dme= link_dataref_int("sim/cockpit2/radios/indicators/adf1_has_dme");
    IntP adf2_has_dme= link_dataref_int("sim/cockpit2/radios/indicators/adf2_has_dme");
    FltPtr nav1_dme_distance_nm= link_dataref_flt("sim/cockpit2/radios/indicators/nav1_dme_distance_nm",-1);
    FltPtr nav2_dme_distance_nm= link_dataref_flt("sim/cockpit2/radios/indicators/nav2_dme_distance_nm",-1);
    FltPtr adf1_dme_distance_nm= link_dataref_flt("sim/cockpit2/radios/indicators/adf1_dme_distance_nm",-1);
    FltPtr adf2_dme_distance_nm= link_dataref_flt("sim/cockpit2/radios/indicators/adf2_dme_distance_nm",-1);

    IntP nav1_freq_active= link_dataref_int("sim/cockpit/radios/nav1_freq_hz");
    IntP nav2_freq_active= link_dataref_int("sim/cockpit/radios/nav2_freq_hz");
    IntP adf1_freq_active= link_dataref_int("sim/cockpit/radios/adf1_freq_hz");
    IntP adf2_freq_active= link_dataref_int("sim/cockpit/radios/adf2_freq_hz");

    if ((track_mag.V != FLT_MISS) && (heading_mag.V != FLT_MISS)) {
      
      // Shift center and rotate about heading
      glMatrixMode(GL_MODELVIEW);
      glPushMatrix();

      /* print small font stuff */
      if (mapMode != 3) {
	if (heading_map != FLT_MISS) {
	  m_pFontManager.SetSize( m_Font, fontSize, fontSize );
	  glColor3ub(COLOR_GREEN);
	  m_pFontManager.Print( m_PhysicalSize.x*0.355f, m_PhysicalSize.y*0.932f, "TRK", m_Font);
	  m_pFontManager.Print( m_PhysicalSize.x*0.571f, m_PhysicalSize.y*0.932f, "MAG", m_Font);
	}
      }
	
      m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
      glColor3ub( COLOR_WHITE );
      m_pFontManager.Print( m_PhysicalSize.x*0.014f,m_PhysicalSize.y*0.957f,"GS", m_Font );
      m_pFontManager.Print( m_PhysicalSize.x*0.150f,m_PhysicalSize.y*0.957f,"TAS", m_Font );

      if (mapMode != 3) {
	/* Draws the box around the heading number displayed at top-center */
	glLineWidth( lineWidth );
	glBegin(GL_LINE_STRIP);
	glVertex2f( m_PhysicalSize.x*0.443f, m_PhysicalSize.y*0.980f);
	glVertex2f( m_PhysicalSize.x*0.443f, m_PhysicalSize.y*0.922f);
	glVertex2f( m_PhysicalSize.x*0.557f, m_PhysicalSize.y*0.922f);
	glVertex2f( m_PhysicalSize.x*0.557f, m_PhysicalSize.y*0.980f);
	glEnd();
      }

      /* put all the dynamic data fields that appear on all NAV display modes */

      if (mapMode != 3) {
	/* big heading number on top of NAV display */
	if (track_mag.V != FLT_MISS) {
	  m_pFontManager.SetSize( m_Font, 1.30f*fontSize, 1.30f*fontSize );
	  if (heading_map != FLT_MISS) {
	    glColor3ub( COLOR_WHITE );
	    buffer = sprintf( "%03d", (int) lroundf(track_mag.V));
	  } else {
	    glColor3ub( COLOR_ORANGE );
	    buffer = sprintf( "TRK");	    
	  }
	  m_pFontManager.Print( m_PhysicalSize.x*0.452f, m_PhysicalSize.y*0.93f, buffer, m_Font);
	}
      }
      
      glColor3ub( COLOR_WHITE );
      m_pFontManager.SetSize( m_Font, fontSize, fontSize );

      /* plot ground speed and air speed in knots (convert from m/s) */
      if (ground_speed.V != FLT_MISS) {
	buffer = sprintf( "%d", (int) lroundf(ground_speed.V * 1.943844f));
      } else {
	buffer = sprintf( "---");
      }	
      m_pFontManager.Print( m_PhysicalSize.x*0.060f, m_PhysicalSize.y*0.957f , buffer, m_Font );

      if (air_speed.V != FLT_MISS) {
	buffer = sprintf( "%d", (int) lroundf(air_speed.V * 1.943844f));
      } else {
	buffer = sprintf( "---");
      }
      m_pFontManager.Print( m_PhysicalSize.x*0.210f, m_PhysicalSize.y*0.957f , buffer, m_Font );

      /* plot wind speed and direction and draw wind arrow */
      if ((wind_direction_mag.V != FLT_MISS) && (wind_speed.V != FLT_MISS) && (wind_speed.V > 0.0f)) {
	buffer = sprintf( "%03d ", (int) lroundf(wind_direction_mag.V));
      } else {
	buffer = sprintf( "--- ");
      }
      buffer[3] = (char) 176; // replace degree symbol with correct one
      m_pFontManager.Print( m_PhysicalSize.x*0.014f, m_PhysicalSize.y*0.919f , buffer, m_Font );
  
      if ((wind_direction_mag.V != FLT_MISS) && (heading_map != FLT_MISS) &&
	  (wind_speed.V != FLT_MISS) && (wind_speed.V > 0.0f)) {
	glPushMatrix();
	glTranslatef(m_PhysicalSize.x*0.055f, m_PhysicalSize.y*0.878f, 0);
	glRotatef(180.0f - (wind_direction_mag.V - heading_mag.V),0,0,1);
	glLineWidth( lineWidth );
	glBegin(GL_LINE_STRIP);
	glVertex2f( m_PhysicalSize.x*0.0f, -m_PhysicalSize.y*0.035f);
	glVertex2f( m_PhysicalSize.x*0.0f, m_PhysicalSize.y*0.035f);
	glEnd();
	glBegin(GL_LINE_STRIP);
	glVertex2f( m_PhysicalSize.x*0.01f, m_PhysicalSize.y*0.025f);
	glVertex2f( m_PhysicalSize.x*0.0f, m_PhysicalSize.y*0.035f);
	glVertex2f( -m_PhysicalSize.x*0.01f, m_PhysicalSize.y*0.025f);
	glEnd();
	glPopMatrix();    
      }

      m_pFontManager.Print( m_PhysicalSize.x*0.090f, m_PhysicalSize.y*0.919f , " /", m_Font );
      if ((wind_speed.V != FLT_MISS) && (wind_speed.V > 0.0f)) {
	buffer = sprintf( "%d", (int) wind_speed.V);
      } else {
	buffer = sprintf( "---");
      }
      m_pFontManager.Print( m_PhysicalSize.x*0.128f, m_PhysicalSize.y*0.919f , buffer, m_Font );
    
      if (mapMode != 3) {
      
	/* plot NAVAID name and DME if available on the lower part of the NAV display */
	if ((efis1_selector.V == -1) || (efis1_selector.V == 1) || (efis1_selector.V == 2)) {

	  /* Draw black background to obscure station / tcas symbols */
	  glColor3ub(COLOR_BLACK);
	  glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
	  glBegin(GL_POLYGON);
	  glVertex2f(0,0);
	  glVertex2f(0,m_PhysicalSize.y*0.13f);
	  glVertex2f(m_PhysicalSize.x*0.2f,m_PhysicalSize.y*0.13f);
	  glVertex2f(m_PhysicalSize.x*0.2f,0);
	  glEnd();
	  
	  m_pFontManager.SetSize( m_Font, fontSize, fontSize );
	  
	  if (((efis1_selector.V == -1) && ((acf_type == 2) || (acf_type == 3))) ||
	      ((efis1_selector.V == 1) && ((acf_type != 2) && (acf_type != 3)))) {

	    glColor3ub(COLOR_CYAN);
	    m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.092f , "ADF 1", m_Font );
	    buffer = sprintf( "%s", adf1_name );
	    if (strcmp(buffer,"") == 0) {
	      //buffer = sprintf( "%s", "------" );
	      buffer = sprintf( "%6.1f", (float) adf1_freq_active.V );
	    } 
	    m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.052f , buffer, m_Font );
	    if (adf1_has_dme.V == 1) {
	      buffer = sprintf( "%0.1f", adf1_dme_distance_nm.V );
	    } else {
	      buffer = sprintf( "%s", "---" );
	    }
	    m_pFontManager.Print( m_PhysicalSize.x*0.080f, m_PhysicalSize.y*0.012f , buffer, m_Font );
	    m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
	    m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.012f , "DME", m_Font );
	  } else {
	    glColor3ub(COLOR_GREEN);
	    m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.092f , "VOR 1", m_Font );
	    buffer = sprintf( "%s", nav1_name );
	    if (strcmp(buffer,"") == 0) {
	      //buffer = sprintf( "%s", "------" );
	      buffer = sprintf( "%5.2f", ((float) nav1_freq_active.V)/100.0f );
	    } 
	    m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.052f , buffer, m_Font );
	    if (nav1_has_dme.V == 1) {
	      buffer = sprintf( "%0.1f", nav1_dme_distance_nm.V );
	    } else {
	      buffer = sprintf( "%s", "---" );
	    }
	    m_pFontManager.Print( m_PhysicalSize.x*0.080f, m_PhysicalSize.y*0.012f , buffer, m_Font );
	    m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
	    m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.012f , "DME", m_Font );
	  }

	}

	if ((efis2_selector.V == -1) || (efis2_selector.V == 1) || (efis2_selector.V == 2)) {

	  /* Draw black background to obscure station / tcas symbols */
	  glColor3ub(COLOR_BLACK);
	  glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
	  glBegin(GL_POLYGON);
	  glVertex2f(m_PhysicalSize.x,0);
	  glVertex2f(m_PhysicalSize.x,m_PhysicalSize.y*0.13f);
	  glVertex2f(m_PhysicalSize.x*0.8f,m_PhysicalSize.y*0.13f);
	  glVertex2f(m_PhysicalSize.x*0.8f,0);
	  glEnd();
	  
	  m_pFontManager.SetSize( m_Font, fontSize, fontSize );
    
	  if (((efis2_selector.V == -1) && ((acf_type == 2) || (acf_type == 3))) ||
	      ((efis2_selector.V == 1) && ((acf_type != 2) && (acf_type != 3)))) {

	    glColor3ub(COLOR_CYAN);
	    m_pFontManager.Print( m_PhysicalSize.x*0.839f, m_PhysicalSize.y*0.092f , "ADF 2", m_Font );
	    buffer = sprintf( "%s", adf2_name );
	    if (strcmp(buffer,"") == 0) {
	      //buffer = sprintf( "%s", "------" );
	      buffer = sprintf( "%6.1f", (float) adf2_freq_active.V );
	    } 
	    m_pFontManager.Print( m_PhysicalSize.x*0.839f, m_PhysicalSize.y*0.052f , buffer, m_Font );
	    if (adf2_has_dme.V == 1) {
	      buffer = sprintf( "%0.1f", adf2_dme_distance_nm.V );
	    } else {
	      buffer = sprintf( "%s", "---" );
	    }
	    m_pFontManager.Print( m_PhysicalSize.x*(0.839f+0.067f), m_PhysicalSize.y*0.012f , buffer, m_Font );      
	    m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
	    m_pFontManager.Print( m_PhysicalSize.x*0.839f, m_PhysicalSize.y*0.012f , "DME", m_Font );
	  } else {
	    glColor3ub(COLOR_GREEN);
	    m_pFontManager.Print( m_PhysicalSize.x*0.839f, m_PhysicalSize.y*0.092f , "VOR 2", m_Font );
	    buffer = sprintf( "%s", nav2_name );
	    if (strcmp(buffer,"") == 0) {
	      //buffer = sprintf( "%s", "------" );
	      buffer = sprintf( "%5.2f", ((float) nav2_freq_active.V)/100.0f );
	    } 
	    m_pFontManager.Print( m_PhysicalSize.x*0.839f, m_PhysicalSize.y*0.052f , buffer, m_Font );
	    if (nav2_has_dme.V == 1) {
	      buffer = sprintf( "%0.1f", nav2_dme_distance_nm.V );
	    } else {
	      buffer = sprintf( "%s", "---" );
	    }
	    m_pFontManager.Print( m_PhysicalSize.x*(0.839f+0.067f), m_PhysicalSize.y*0.012f ,buffer,m_Font);
	    m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
	    m_pFontManager.Print( m_PhysicalSize.x*0.839f, m_PhysicalSize.y*0.012f , "DME", m_Font );
	  }

	}
	
      }
  
      glPopMatrix();

    } // valid heading

  }

}
