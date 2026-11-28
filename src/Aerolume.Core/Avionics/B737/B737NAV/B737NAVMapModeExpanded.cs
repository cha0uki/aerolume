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

public class B737NAVMapModeExpanded : NavComponent
{

    public B737NAVMapModeExpanded()
    {
    printf("B737NAVMapModeExpanded constructed\n");
  
    m_Font = m_pFontManager.LoadDefaultFont();

  }

    public override void Render()
    {
    base.Render();

    bool is_captain = (this.GetArg() == 0);
    bool is_copilot = (this.GetArg() == 1);

    int mapMode = (int)( (int)(m_NAVGauge.GetMapMode()));
 
    if (mapMode != 3) {
      // Draw the Expanded Map Mode only
      int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));    
      float mapRange = m_NAVGauge.GetMapRange();
      bool mapCenter = m_NAVGauge.GetMapCenter();
      float heading_map =  m_NAVGauge.GetMapHeading();
    
      CStr buffer = new(15);

      // define geometric stuff
      float fontSize = 4.0f * m_PhysicalSize.x / 150.0f;
      float lineWidth = 3.0f;

      // float dtor = 0.0174533f; /* radians per degree */
      // float radeg = 57.2958f;  /* degree per radians */

      // define ACF center position in relative coordinates
      float acf_x = 0;
      float acf_y = 0;
      if (mapCenter) {
	acf_x = 0.500f;
	acf_y = 0.500f;
      } else {
	acf_x = 0.500f;
	acf_y = 0.200f;
      }
      //    float map_x_min = 0.000f;
      //    float map_x_max = 1.000f;
      //    float map_y_min = 0.040f;
      float map_y_max = 0.888f;
      float map_size = m_PhysicalSize.y*(map_y_max-acf_y);

      // Where is the aircraft?
      float aircraftLon = m_NAVGauge.GetMapCtrLon();
      float aircraftLat = m_NAVGauge.GetMapCtrLat();
    
      // What's the heading?
      FltPtr heading_mag= link_dataref_flt("sim/flightmodel/position/mag_psi",-1);
      //FltPtr heading_true= link_dataref_flt("sim/flightmodel/position/psi",-1);
      FltPtr magnetic_variation= link_dataref_flt("sim/flightmodel/position/magnetic_variation",-1);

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
      
      FltPtr adf1_bearing= link_dataref_flt("sim/cockpit2/radios/indicators/adf1_bearing_deg_mag",0);
      FltPtr nav1_bearing= link_dataref_flt("sim/cockpit2/radios/indicators/nav1_bearing_deg_mag",0);
      BytePtr nav1_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/nav1_nav_id",150,-1);
      BytePtr adf1_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/adf1_nav_id",150,-1);

      FltPtr adf2_bearing= link_dataref_flt("sim/cockpit2/radios/indicators/adf2_bearing_deg_mag",0);
      FltPtr nav2_bearing= link_dataref_flt("sim/cockpit2/radios/indicators/nav2_bearing_deg_mag",0);
      BytePtr nav2_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/nav2_nav_id",150,-1);
      BytePtr adf2_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/adf2_nav_id",150,-1);

      FltPtr ap_course1 = null!; // NAV autopilot course1
      FltPtr nav1_lon = null!;
      FltPtr nav1_lat = null!;
      IntP nav1_show = null!;
      if ((acf_type == 2) || (acf_type == 3)) {
	ap_course1 = link_dataref_flt("laminar/B738/autopilot/course_pilot",0);
	nav1_lon = link_dataref_flt("laminar/B738/pfd/vor1_sel_lon",-4);
	nav1_lat = link_dataref_flt("laminar/B738/pfd/vor1_sel_lat",-4);
	nav1_show = link_dataref_int("laminar/B738/pfd/vor1_show");
      } else {
	ap_course1 = link_dataref_flt("sim/cockpit/radios/nav1_obs_degm",0);
      }
      FltPtr ap_course2 = null!; // NAV autopilot course2    
      FltPtr nav2_lon = null!;
      FltPtr nav2_lat = null!;
      IntP nav2_show = null!;
      if ((acf_type == 2) || (acf_type == 3)) {
	ap_course2 = link_dataref_flt("laminar/B738/autopilot/course_copilot",0);
	nav2_lon = link_dataref_flt("laminar/B738/pfd/vor2_sel_lon",-4);
	nav2_lat = link_dataref_flt("laminar/B738/pfd/vor2_sel_lat",-4);
	nav2_show = link_dataref_int("laminar/B738/pfd/vor2_show");
      } else {
	ap_course2 = link_dataref_flt("sim/cockpit/radios/nav2_obs_degm",0);   
      }

      FltPtr ap_vspeed= link_dataref_flt("sim/cockpit/autopilot/vertical_velocity",0);
      FltPtr ap_altitude= link_dataref_flt("sim/cockpit/autopilot/altitude",0);
      FltPtr speed_knots= link_dataref_flt("sim/flightmodel/position/indicated_airspeed",-1);
      FltPtr pressure_altitude= link_dataref_flt("sim/flightmodel/misc/h_ind",0);

      IntP has_heading_ap_line = null!;
      FltPtr heading_mag_ap = null!;
      if ((acf_type == 2) || (acf_type == 3)) {
	has_heading_ap_line = link_dataref_int("laminar/B738/nd/hdg_bug_line");
	heading_mag_ap = link_dataref_flt("laminar/B738/autopilot/mcp_hdg_dial",0);
      } else {
	has_heading_ap_line = link_dataref_int("xpserver/has_hdg_bug");
	heading_mag_ap = link_dataref_flt("sim/cockpit2/autopilot/heading_dial_deg_mag_pilot",0);
	has_heading_ap_line.V = 1;
      }

      if ((heading_map != FLT_MISS) && (magnetic_variation.V != FLT_MISS)) {

	float lon = 0;
	float lat = 0;
	float northing = 0;
	float easting = 0;
	float xPos1 = 0;
	float yPos1 = 0;
	float xPos2 = 0;
	float yPos2 = 0;
	float ixPos1 = 0;
	float iyPos1 = 0;
	float ixPos2 = 0;
	float iyPos2 = 0;
	float course_rad = 0;
	float backcourse = 0;
      
	glMatrixMode(GL_MODELVIEW);
	glPushMatrix();
    
	// Shift center and rotate about heading
	glTranslatef(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y, 0.0f);
	glRotatef(heading_map - magnetic_variation.V, 0, 0, 1);

	// glPushMatrix();
	// glTranslatef(20.0f,0,0);
	// glColor3ub(COLOR_YELLOW);
	// glBegin(GL_POLYGON);
	// glVertex2f(-2.5f, -2.5f);
	// glVertex2f(2.5f, -2.5f);
	// glVertex2f(2.5f, 2.5f);
	// glVertex2f(-2.5f, 2.5f);
	// glEnd();
	// glPopMatrix();

	// plot ADF / VOR 1/2 heading arrows and course line
	if (((((efis1_selector.V == -1) && ((acf_type == 2) || (acf_type == 3))) ||
	      ((efis1_selector.V == 1) && ((acf_type != 2) && (acf_type != 3))))
	      && (adf1_bearing.V != FLT_MISS) && (strcmp( adf1_name,"") != 0)) || 
	    ((((efis1_selector.V == 1) && ((acf_type == 2) || (acf_type == 3))) ||
	      ((efis1_selector.V == 2) && ((acf_type != 2) && (acf_type != 3))))
	     && (nav1_bearing.V != FLT_MISS) && (strcmp( nav1_name,"") != 0))) {

	  // Heading arrow
	  glPushMatrix();     

	  if (efis1_selector.V == 0) {
	    glRotatef(-adf1_bearing.V+magnetic_variation.V, 0, 0, 1);
	    glColor3ub(COLOR_CYAN);
	  } else {
	    glRotatef(-nav1_bearing.V+magnetic_variation.V, 0, 0, 1);
	    glColor3ub(COLOR_GREEN);
	  }

	  // arrow-head giving heading to NAVAID
	  glLineWidth(lineWidth);
	  glTranslatef(0.0f, map_size, 0.0f);
	  glBegin(GL_LINE_STRIP);
	  glVertex2f(0.0f, m_PhysicalSize.y * -0.085f);
	  glVertex2f(0.0f, m_PhysicalSize.y * 0.015f);
	  glEnd();
	  glBegin(GL_LINE_STRIP);
	  glVertex2f(m_PhysicalSize.x * -0.012f, m_PhysicalSize.y * 0.005f);
	  glVertex2f(0.0f, m_PhysicalSize.x * 0.015f);
	  glVertex2f(m_PhysicalSize.x * 0.012f, m_PhysicalSize.y * 0.005f);
	  glEnd();
	  glBegin(GL_LINE_STRIP);
	  glVertex2f(m_PhysicalSize.x * -0.008f, m_PhysicalSize.y * -0.075f);
	  glVertex2f(m_PhysicalSize.x * 0.008f, m_PhysicalSize.y * -0.075f);
	  glEnd();

	  // arrow-tail giving heading from NAVAID
	  glTranslatef(0.0f, -2.0f*map_size, 0.0f);
	  glBegin(GL_LINE_STRIP);
	  glVertex2f(0.0f, m_PhysicalSize.y * 0.085f);
	  glVertex2f(0.0f, m_PhysicalSize.y * -0.015f);
	  glEnd();
	  glBegin(GL_LINE_STRIP);
	  glVertex2f(m_PhysicalSize.x * -0.012f, m_PhysicalSize.y * -0.015f);
	  glVertex2f(0.0f, m_PhysicalSize.y * -0.005f);
	  glVertex2f(m_PhysicalSize.x * 0.012f, m_PhysicalSize.y * -0.015f);
	  glEnd();

	  glPopMatrix();

	  //printf("%f %f \n",m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);

	  // Course line with pilot selected course from VOR location
	  if ((efis1_selector.V == 1) && ((acf_type == 2) || (acf_type == 3))) {
	    
	    if ((nav1_show.V == 1) && (nav1_lon.V != FLT_MISS) && (nav1_lat.V != FLT_MISS)) {

	      lon = nav1_lon.V;
	      lat = nav1_lat.V;
	    
	      // convert to azimuthal equidistant coordinates with acf in center
	      lonlat2gnomonic(lon, lat, out easting, out northing, aircraftLon, aircraftLat);
	    
	      // Compute physical position relative to acf center on screen
	      yPos1 = -northing / 1852.0f / mapRange * map_size; 
	      xPos1 = easting / 1852.0f  / mapRange * map_size;
	    
	      course_rad = (ap_course1.V - magnetic_variation.V) * M_PI / 180.0f;
 
	      xPos2 = xPos1 + 100.0f*sin(course_rad);
	      yPos2 = yPos1 + 100.0f*cos(course_rad);

	      int n = (int)( (int)(calcLineCircleIntersect( xPos1, yPos1, xPos2, yPos2, map_size, out ixPos1, out iyPos1, out ixPos2, out iyPos2)));
	    
	      if (n == 2) {
		glPushMatrix();
	      
		glColor3ub(COLOR_GREEN);
		glLineWidth(lineWidth);
		drawDashedLine(ixPos1,iyPos1,ixPos2,iyPos2,12,0.75f);
	      
		glPushMatrix();
		glTranslatef(xPos1, yPos1, 0.0f);
		glRotatef(-ap_course1.V+magnetic_variation.V, 0, 0, 1);
		glTranslatef(0.0f, 35.0f, 0.0f);
		glRotatef(-90, 0, 0, 1);
		m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
		buffer = sprintf( "%03d", (int) ap_course1.V);
		m_pFontManager.Print( 0.0f, -1.2f*fontSize, buffer, m_Font);
		glPopMatrix();

		backcourse = (ap_course1.V) - 180.0f;
		if (backcourse < 0.0f) backcourse += 360.0f;
		glPushMatrix();
		glTranslatef(xPos1, yPos1, 0.0f);
		glRotatef(-backcourse+magnetic_variation.V, 0, 0, 1);
		glTranslatef(0.0f, 25.0f, 0.0f);
		glRotatef(90, 0, 0, 1);
		m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
		buffer = sprintf( "%03d", (int) backcourse);
		m_pFontManager.Print( 0.0f, -1.2f*fontSize, buffer, m_Font);
		glPopMatrix();
	      
		glPopMatrix();

	      }
	      
	    }
	  }	  
	}
 
	if (((((efis2_selector.V == -1) && ((acf_type == 2) || (acf_type == 3))) ||
	      ((efis2_selector.V == 1) && ((acf_type != 2) && (acf_type != 3))))
	      && (adf2_bearing.V != FLT_MISS) && (strcmp( adf2_name,"") != 0)) || 
	    ((((efis2_selector.V == 1) && ((acf_type == 2) || (acf_type == 3))) ||
	      ((efis2_selector.V == 2) && ((acf_type != 2) && (acf_type != 3))))
	     && (nav2_bearing.V != FLT_MISS) && (strcmp( nav2_name,"") != 0))) {

	  glPushMatrix();     

	  if (efis2_selector.V == 0) {
	    glRotatef(-adf2_bearing.V+magnetic_variation.V, 0, 0, 1);
	    glColor3ub(COLOR_CYAN);
	  } else {
	    glRotatef(-nav2_bearing.V+magnetic_variation.V, 0, 0, 1);
	    glColor3ub(COLOR_GREEN);
	  }

	  // outline arrow-head giving heading to NAVAID
	  glLineWidth(lineWidth);
	  glTranslatef(0.0f, map_size, 0.0f);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(m_PhysicalSize.x * -0.012f, m_PhysicalSize.y * -0.075f);
	  glVertex2f(m_PhysicalSize.x * -0.012f, m_PhysicalSize.y *  0.005f);
	  glVertex2f(m_PhysicalSize.x *  0.000f, m_PhysicalSize.y *  0.015f);
	  glVertex2f(m_PhysicalSize.x *  0.012f, m_PhysicalSize.y *  0.005f);
	  glVertex2f(m_PhysicalSize.x *  0.012f, m_PhysicalSize.y * -0.075f);
	  glVertex2f(m_PhysicalSize.x *  0.020f, m_PhysicalSize.y * -0.075f);
	  glVertex2f(m_PhysicalSize.x *  0.020f, m_PhysicalSize.y * -0.085f);
	  glVertex2f(m_PhysicalSize.x * -0.020f, m_PhysicalSize.y * -0.085f);
	  glVertex2f(m_PhysicalSize.x * -0.020f, m_PhysicalSize.y * -0.075f);
	  glEnd();

	  // outline arrow-tail giving heading from NAVAID
	  glTranslatef(0.0f, -2.0f*map_size, 0.0f);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(m_PhysicalSize.x * -0.012f, m_PhysicalSize.y *  0.000f);
	  glVertex2f(m_PhysicalSize.x * -0.012f, m_PhysicalSize.y *  0.075f);
	  glVertex2f(m_PhysicalSize.x *  0.000f, m_PhysicalSize.y *  0.085f);
	  glVertex2f(m_PhysicalSize.x *  0.012f, m_PhysicalSize.y *  0.075f);
	  glVertex2f(m_PhysicalSize.x *  0.012f, m_PhysicalSize.y * -0.000f);
	  glVertex2f(m_PhysicalSize.x *  0.020f, m_PhysicalSize.y * -0.005f);
	  glVertex2f(m_PhysicalSize.x *  0.020f, m_PhysicalSize.y * -0.015f);
	  glVertex2f(m_PhysicalSize.x *  0.000f, m_PhysicalSize.y * -0.005f);
	  glVertex2f(m_PhysicalSize.x * -0.020f, m_PhysicalSize.y * -0.015f);
	  glVertex2f(m_PhysicalSize.x * -0.020f, m_PhysicalSize.y * -0.005f);
	  glEnd();
 
	  glPopMatrix();
	  
	  // Course line with pilot selected course from VOR location
	  if ((efis2_selector.V == 1) && ((acf_type == 2) || (acf_type == 3))) {
	    
	    if ((nav2_show.V == 1) && (nav2_lon.V != FLT_MISS) && (nav2_lat.V != FLT_MISS)) {

	      lon = nav2_lon.V;
	      lat = nav2_lat.V;
	    
	      // convert to azimuthal equidistant coordinates with acf in center
	      lonlat2gnomonic(lon, lat, out easting, out northing, aircraftLon, aircraftLat);
	    
	      // Compute physical position relative to acf center on screen
	      yPos1 = -northing / 1852.0f / mapRange * map_size; 
	      xPos1 = easting / 1852.0f  / mapRange * map_size;
	    
	      course_rad = (ap_course2.V - magnetic_variation.V) * M_PI / 180.0f;
 
	      xPos2 = xPos1 + 100.0f*sin(course_rad);
	      yPos2 = yPos1 + 100.0f*cos(course_rad);

	      int n = (int)( (int)(calcLineCircleIntersect( xPos1, yPos1, xPos2, yPos2, map_size, out ixPos1, out iyPos1, out ixPos2, out iyPos2)));
	    
	      if (n == 2) {
		glPushMatrix();
	      
		glColor3ub(COLOR_GREEN);
		glLineWidth(lineWidth);
		drawDashedLine(ixPos1,iyPos1,ixPos2,iyPos2,12,0.75f);
	      
		glPushMatrix();
		glTranslatef(xPos1, yPos1, 0.0f);
		glRotatef(-ap_course2.V + magnetic_variation.V, 0, 0, 1);
		glTranslatef(0.0f, 35.0f, 0.0f);
		glRotatef(-90, 0, 0, 1);
		m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
		buffer = sprintf( "%03d", (int) ap_course2.V);
		m_pFontManager.Print( 0.0f, -1.2f*fontSize, buffer, m_Font);
		glPopMatrix();

		backcourse = (ap_course2.V) - 180.0f;
		if (backcourse < 0.0f) backcourse += 360.0f;
		glPushMatrix();
		glTranslatef(xPos1, yPos1, 0.0f);
		glRotatef(-backcourse+magnetic_variation.V, 0, 0, 1);
		glTranslatef(0.0f, 25.0f, 0.0f);
		glRotatef(90, 0, 0, 1);
		m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
		buffer = sprintf( "%03d", (int) backcourse);
		m_pFontManager.Print( 0.0f, -1.2f*fontSize, buffer, m_Font);
		glPopMatrix();
	      
		glPopMatrix();

	      }
	    
	    }
	  }
	}
    
	/* MCP selected Heading bug */
	if (heading_mag_ap.V != FLT_MISS) {

	  glPushMatrix();     

	  glRotatef(-heading_mag_ap.V + magnetic_variation.V, 0, 0, 1);
	  glColor3ub(COLOR_MAGENTA);
	  glLineWidth(lineWidth);
	  if (has_heading_ap_line.V == 1) {
	    drawDashedLine(0.0f,0.0f,0.0f,map_size,10,0.3f);
	  }
	  glBegin(GL_LINE_STRIP);
	  glVertex2f(m_PhysicalSize.x * -0.020f,map_size);
	  glVertex2f(m_PhysicalSize.x * -0.020f,map_size+m_PhysicalSize.y * 0.020f);
	  glVertex2f(m_PhysicalSize.x * -0.010f,map_size+m_PhysicalSize.y * 0.020f);
	  glVertex2f(0.0f,map_size);
	  glVertex2f(m_PhysicalSize.x * 0.010f,map_size+m_PhysicalSize.y * 0.020f);
	  glVertex2f(m_PhysicalSize.x * 0.020f,map_size+m_PhysicalSize.y * 0.020f);
	  glVertex2f(m_PhysicalSize.x * 0.020f,map_size);
	  glEnd();

	  glPopMatrix();
	}

	/* end of down-shifted / rotated coordinate system */
	glPopMatrix();

      }
	
      //------ ACF symbol and distance circles -------
      glPushMatrix();
      
      glTranslatef(0.0f, 0.0f, 0.0f);
      glRotatef(0, 0, 0, 1);
      
      glColor3ub(COLOR_WHITE);
      glLineWidth(lineWidth);
      glBegin(GL_LINE_LOOP);
      glVertex2f(m_PhysicalSize.x*(acf_x-0.030f), m_PhysicalSize.y*(acf_y-0.070f));
      glVertex2f(m_PhysicalSize.x*(acf_x+0.030f), m_PhysicalSize.y*(acf_y-0.070f));
      glVertex2f(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
      glEnd();

      if (heading_map != FLT_MISS) {
	glColor3ub(COLOR_WHITE);
	glBegin(GL_LINE_STRIP);
	glVertex2f(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*(acf_y+0.080f));
	glVertex2f(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*map_y_max);
	glEnd();
      } else {
	glColor3ub(COLOR_ORANGE);
	glTranslatef(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y+map_size*0.35f, 0);
	m_pFontManager.SetSize( m_Font, 1.30f*fontSize, 1.30f*fontSize );
	m_pFontManager.Print( -2.0f*fontSize, 0.0f,"MAP", m_Font);
	glBegin(GL_LINE_LOOP);
	glVertex2f(-2.2f*fontSize, 1.6f*fontSize);
	glVertex2f(-2.2f*fontSize, -0.3f*fontSize);
	glVertex2f(2.2f*fontSize, -0.3f*fontSize);
	glVertex2f(2.2f*fontSize, 1.6f*fontSize);
	glEnd();	  
      }
      
      glPopMatrix();

      // plot range scale
      glPushMatrix();
      glColor3ub(COLOR_WHITE);
      glTranslatef(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y, 0);
      m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
      if (mapRange >= 5.0f) {
	buffer = sprintf( "%i", (int) (mapRange / 2.0f));
      } else {
	buffer = sprintf( "%2.1f", (float) mapRange / 2.0f);
      }
      if ((mapRange / 2.0f) < 100) {
	if (mapRange >= 5.0f) {
	  m_pFontManager.Print( -1.5f*fontSize, map_size*0.505f, buffer, m_Font);
	} else {
	  m_pFontManager.Print( -2.0f*fontSize, map_size*0.505f, buffer, m_Font);
	}
      } else {
	m_pFontManager.Print( -2.25f*fontSize, map_size*0.505f, buffer, m_Font);
      }
      glPopMatrix();
    
      // Set up big circle for nav range
      if (!mapCenter) {
	glPushMatrix();
	
	glLineWidth(lineWidth);
	glTranslatef(0.0f, 0.0f, 0.0f);
	CircleEvaluator bCircle = new();
	bCircle.SetDegreesPerPoint(2);

	if (heading_map != FLT_MISS) {
	  bCircle.SetArcStartEnd(270,90);
	  bCircle.SetRadius(map_size*1.0f);
	  bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
	  glBegin(GL_LINE_STRIP);
	  bCircle.Evaluate();
	  glEnd();
	}

	bCircle.SetArcStartEnd(270,90);
	bCircle.SetRadius(map_size*0.75f);
	bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
	glBegin(GL_LINE_STRIP);
	bCircle.Evaluate();
	glEnd();

	bCircle.SetArcStartEnd(270,90);
	bCircle.SetRadius(map_size*0.5f);
	bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
	glBegin(GL_LINE_STRIP);
	bCircle.Evaluate();
	glEnd();

	bCircle.SetArcStartEnd(270,90);
	bCircle.SetRadius(map_size*0.25f);
	bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
	glBegin(GL_LINE_STRIP);
	bCircle.Evaluate();
	glEnd();

	
	float dist_to_altitude = FLT_MISS; // Miles
	if ((ap_altitude.V != FLT_MISS) && (ap_vspeed.V != FLT_MISS) &&
	    (speed_knots.V != FLT_MISS) && (pressure_altitude.V != FLT_MISS) &&
	    (ap_vspeed.V != 0.0f)) {
	  // 1 mile has 5280 feet
	  // one knot has 101 feet per minute
	  dist_to_altitude = speed_knots.V * 101.3f * fabs((ap_altitude.V - pressure_altitude.V) / ap_vspeed.V) / 5280.0f;
	  //printf("%f %f %f %f %f \n",ap_altitude.V,pressure_altitude.V,ap_vspeed.V,speed_knots.V,dist_to_altitude);
	} 

	if (dist_to_altitude != FLT_MISS) {
	  /* set up distance to AP-dialed altitude in V/S mode */
	  glColor3ub(COLOR_GREEN);
	  bCircle.SetArcStartEnd(345,15);
	  bCircle.SetRadius(map_size/mapRange*dist_to_altitude);
	  bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
	  glBegin(GL_LINE_STRIP);
	  bCircle.Evaluate();
	  glEnd();
	}

	glPopMatrix();
      }
	
      // set up tick marks
      if ((heading_map != FLT_MISS) && (magnetic_variation.V != FLT_MISS)) {
	glColor3ub(COLOR_WHITE);
	glPushMatrix();
	glTranslatef(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y, 0);
	//	  glRotatef(*track_mag,0,0,1);
	glRotatef(heading_map,0,0,1);
	for ( int i_l=0; i_l<=71; i_l++ ) {
	  float ticklen = 0;
	  if ( i_l % 2 == 0 ) {
	    ticklen = 0.040f;
	  } else {
	    ticklen = 0.020f;
	  }
	  glLineWidth(lineWidth);
	  glBegin(GL_LINE_STRIP);
	  glVertex2f(0,map_size);
	  glVertex2f(0,m_PhysicalSize.y*(map_y_max-acf_y-ticklen));
	  glEnd();
	    
	  if ( i_l % 6 == 0 ) {
	    m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
	      
	    int deg10 = (int)( (int)(i_l*5/10));
	    buffer = sprintf( "%i_l", deg10);
	    if (deg10 < 10) {
	      m_pFontManager.Print( -0.4f*0.75f*fontSize, m_PhysicalSize.y*(map_y_max-acf_y-ticklen-0.005f)-0.75f*fontSize, buffer, m_Font);
	    } else {
	      m_pFontManager.Print( -0.8f*0.75f*fontSize, m_PhysicalSize.y*(map_y_max-acf_y-ticklen-0.005f)-0.75f*fontSize, buffer, m_Font);
	    }
	  }
	  glRotatef(-5.0f,0,0,1);
	}
	  
	glPopMatrix();

	  
	glPushMatrix();
	glTranslatef(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y, 0);
	glRotatef(heading_map - heading_mag.V,0,0,1); // TODO: put wind correction rotation here
	  
	// TRIANGLE ON TOP OF THE MAP MARKS THE WIND CORRECTION!
	glColor3ub(COLOR_WHITE);
	glBegin(GL_LINE_LOOP);
	glVertex2f(0.0f,map_size);
	glVertex2f(0.02f*m_PhysicalSize.x,map_size*1.045f);
	glVertex2f(-0.02f*m_PhysicalSize.x,map_size*1.045f);
	glEnd();
	glPopMatrix();
	
      }
      
    }
    
  }

}
