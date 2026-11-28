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

public class B737PFDArtificialHorizon : GaugeComponent
{

    public B737PFDArtificialHorizon()
    {
    printf("B737PFDArtificialHorizon constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 94;
    m_PhysicalSize.y = 98;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {
    // Call base class to setup viewport and projection
    base.Render();

    // For drawing circles
    CircleEvaluator aCircle = new();
    CStr buffer = new(8);

    float bigFontSize = 5.0f;
    float lineWidth = 3.0f;

    // First, store the "root" position of the gauge component
    glMatrixMode(GL_MODELVIEW);

    bool is_captain = (this.GetArg() == 0);
    
    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
    
    FltPtr pitch= link_dataref_flt("sim/flightmodel/position/theta",-1);
    FltPtr roll= link_dataref_flt("sim/flightmodel/position/phi",-1);

    // Altitude above ground level (meters)
    FltPtr altitude_agl= link_dataref_flt("sim/flightmodel/position/y_agl",0);

    FltPtr fd_roll_status = null!;
    FltPtr fd_pitch_status = null!;
    FltPtr fd_pitch = null!;
    FltPtr fd_roll = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (is_captain) {
	fd_pitch_status = link_dataref_flt("laminar/B738/autopilot/fd_pitch_pilot_show",0);
	fd_roll_status = link_dataref_flt("laminar/B738/autopilot/fd_roll_pilot_show",0);
	fd_pitch = link_dataref_flt("laminar/B738/pfd/flight_director_pitch_pilot",-1);
	fd_roll = link_dataref_flt("laminar/B738/pfd/flight_director_roll_pilot",-1);
      } else {
	fd_pitch_status = link_dataref_flt("laminar/B738/autopilot/fd_pitch_copilot_show",0);
	fd_roll_status = link_dataref_flt("laminar/B738/autopilot/fd_roll_copilot_show",0);
	fd_pitch = link_dataref_flt("laminar/B738/pfd/flight_director_pitch_copilot",-1);
	fd_roll = link_dataref_flt("laminar/B738/pfd/flight_director_roll_copilot",-1);
      }
    } else if (acf_type == 1) {
      fd_pitch_status = link_dataref_flt("x737/systems/afds/fdA_status",0);
      fd_roll_status = link_dataref_flt("x737/systems/afds/fdA_status",0);   
      fd_pitch = link_dataref_flt("x737/systems/afds/AP_A_pitch",-1);
      fd_roll = link_dataref_flt("x737/systems/afds/AP_A_roll",-1);
    } else {
      fd_pitch_status = link_dataref_flt("sim/cockpit/autopilot/autopilot_mode",0);
      fd_roll_status = link_dataref_flt("sim/cockpit/autopilot/autopilot_mode",0);   
      fd_pitch = link_dataref_flt("sim/cockpit/autopilot/flight_director_pitch",-1);
      fd_roll = link_dataref_flt("sim/cockpit/autopilot/flight_director_roll",-1);
    }

    IntP nav1_has_glideslope= link_dataref_int("sim/cockpit2/radios/indicators/nav1_flag_glideslope");
    FltPtr nav1_hdef= link_dataref_flt("sim/cockpit/radios/nav1_hdef_dot",-2);
    FltPtr nav1_vdef= link_dataref_flt("sim/cockpit/radios/nav1_vdef_dot",-2);
    //    IntP nav2_has_glideslope= link_dataref_int("sim/cockpit2/radios/indicators/nav2_flag_glideslope");
    //    FltPtr nav2_hdef= link_dataref_flt("sim/cockpit/radios/nav2_hdef_dot",-2);
    //    FltPtr nav2_vdef= link_dataref_flt("sim/cockpit/radios/nav2_vdef_dot",-2);
   
    IntP irs_mode = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      irs_mode = link_dataref_int("laminar/B738/irs/irs_mode");
    } else {
      irs_mode = link_dataref_int("xpserver/irs_mode");
      irs_mode.V = 2;
    }

    IntP single_cue_fd = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      single_cue_fd = link_dataref_int("laminar/B738/single_cue_fd");
    } else {
      single_cue_fd = link_dataref_int("xpserver/single_cue_fd");
      single_cue_fd.V = 0;
    }

    FltPtr sideslip= link_dataref_flt("sim/cockpit2/gauges/indicators/slip_deg",-1);
    
    if ((roll.V != FLT_MISS) && (pitch.V != FLT_MISS)) {

      glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);

      if (irs_mode.V == 2) {

	glPushMatrix();
      
	// Move to the center of the window
	glTranslatef(47,49,0);

	// Rotate based on the bank
	glRotatef(roll.V, 0, 0, 1);

	// Translate in the direction of the rotation based
	// on the pitch. On the 737, a pitch of 1 degree = 2 mm
	glTranslatef(0, pitch.V * -2.0f, 0);

	//-------------------Gauge Background------------------
	// It's drawn oversize to allow for pitch and bank

	// The "ground" rectangle
	// Remember, the coordinate system is now centered in the gauge component
	glColor3ub(COLOR_GROUND);

	glBegin(GL_POLYGON);
	glVertex2f(-300,-300);
	glVertex2f(-300,0);
	glVertex2f(300,0);
	glVertex2f(300,-300);
	glVertex2f(-300,-300);
	glEnd();

	// The "sky" rectangle
	// Remember, the coordinate system is now centered in the gauge component
	glColor3ub(COLOR_SKY);
  
	glBegin(GL_POLYGON);
	glVertex2f(-300,0);
	glVertex2f(-300,300);
	glVertex2f(300,300);
	glVertex2f(300,0);
	glVertex2f(-300,0);
	glEnd();


	//------------Draw the pitch markings--------------

	// Draw in white
	glColor3ub(COLOR_WHITE);
	// Specify line width
	glLineWidth(lineWidth);
	// The size for all pitch text
	m_pFontManager.SetSize(m_Font,4.0f, 4.0f);

	glBegin(GL_LINES);

	// The dividing line between sky and ground
	glVertex2f(-100,0);
	glVertex2f(100,0);

	// +2.5f degrees
	glVertex2f(-5,5);
	glVertex2f(5,5);

	// +5.0f degrees
	glVertex2f(-10,10);
	glVertex2f(10,10);

	// +7.5f degrees
	glVertex2f(-5,15);
	glVertex2f(5,15);

	// +10.0f degrees
	glVertex2f(-20,20);
	glVertex2f(20,20);

	// +12.5f degrees
	glVertex2f(-5,25);
	glVertex2f(5,25);

	// +15.0f degrees
	glVertex2f(-10,30);
	glVertex2f(10,30);

	// +17.5f degrees
	glVertex2f(-5,35);
	glVertex2f(5,35);

	// +20.0f degrees
	glVertex2f(-20,40);
	glVertex2f(20,40);

	// -2.5f degrees
	glVertex2f(-5,-5);
	glVertex2f(5,-5);

	// -5.0f degrees
	glVertex2f(-10,-10);
	glVertex2f(10,-10);

	// -7.5f degrees
	glVertex2f(-5,-15);
	glVertex2f(5,-15);

	// -10.0f degrees
	glVertex2f(-20,-20);
	glVertex2f(20,-20);

	// -12.5f degrees
	glVertex2f(-5,-25);
	glVertex2f(5,-25);

	// -15.0f degrees
	glVertex2f(-10,-30);
	glVertex2f(10,-30);

	// -17.5f degrees
	glVertex2f(-5,-35);
	glVertex2f(5,-35);

	// -20.0f degrees
	glVertex2f(-20,-40);
	glVertex2f(20,-40);

	glEnd();

	// +10
	m_pFontManager.Print(-27.5f,18.0f,"10",m_Font);
	m_pFontManager.Print(21.0f,18.0f,"10",m_Font);

	// -10
	m_pFontManager.Print(-27.5f,-22.0f,"10",m_Font);
	m_pFontManager.Print(21.0f,-22.0f,"10",m_Font);

	// +20
	m_pFontManager.Print(-27.5f,38.0f,"20",m_Font);
	m_pFontManager.Print(21.0f,38.0f,"20",m_Font);

	// -20
	m_pFontManager.Print(-27.5f,-42.0f,"20",m_Font);
	m_pFontManager.Print(21.0f,-42.0f,"20",m_Font);

	glPopMatrix();

	//-----The background behind the bank angle markings-------
	// Reset the modelview matrix
	glPushMatrix();
	
	// Draw in the sky color
	glColor3ub(COLOR_SKY);
	
	aCircle.SetOrigin(47,49);
	aCircle.SetRadius(46);
	aCircle.SetDegreesPerPoint(5);
	aCircle.SetArcStartEnd(300.0f,360.0f);
	
	glBegin(GL_TRIANGLE_FAN);
	glVertex2f(0,98);
	glVertex2f(0,72);
	aCircle.Evaluate();
	glVertex2f(47,98);
	glEnd();
	
	aCircle.SetArcStartEnd(0.0f,60.0f);
	glBegin(GL_TRIANGLE_FAN);
	glVertex2f(94,98);
	glVertex2f(47,98);
	aCircle.Evaluate();
	glVertex2f(94,72);
	glEnd();
	
	glPopMatrix();
	
      } else {

	/* no data available */
	
	glPushMatrix();
	
	glColor3ub(COLOR_ORANGE);
	
	glTranslatef(m_PhysicalSize.x/2.0f, m_PhysicalSize.y/2.0f+2.0f*bigFontSize, 0);
	
	m_pFontManager.SetSize(m_Font, bigFontSize, bigFontSize );
	m_pFontManager.Print(-1.5f*bigFontSize, -0.5f*bigFontSize ,"ATT", m_Font ); 
	
	float ss = bigFontSize;
	glLineWidth(lineWidth);
	glBegin(GL_LINE_LOOP);
	glVertex2f(-2.0f*ss,-ss);
	glVertex2f(2.0f*ss,-ss);
	glVertex2f(2.0f*ss,ss);
	glVertex2f(-2.0f*ss,ss);
	glEnd();
	
	glPopMatrix();
	
      }
	
      //----------------The bank angle markings----------------

      // Left side bank markings
      // Reset the modelview matrix
      glPushMatrix();

      // Draw in white
      glColor3ub(COLOR_WHITE);
      glLineWidth(lineWidth);

      // Move to the center of the window
      glTranslatef(47,49,0);

      // Draw the center detent
      glBegin(GL_POLYGON);
      glVertex2f(0.0f,46.0f);
      glVertex2f(-2.3f,49.0f);
      glVertex2f(2.3f,49.0f);
      glVertex2f(0.0f,46.0f);
      glEnd();

      glRotatef(10.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,49);
      glEnd();
  
      glRotatef(10.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,49);
      glEnd();

      glRotatef(10.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,53);
      glEnd();

      glRotatef(15.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,49);
      glEnd();

      glRotatef(15.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,51);
      glEnd();

      glPopMatrix();

      // Right side bank markings
      // Reset the modelview matrix
      glPushMatrix();
      // Move to the center of the window
      glTranslatef(47,49,0);
      glLineWidth(lineWidth);

      glRotatef(-10.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,49);
      glEnd();
  
      glRotatef(-10.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,49);
      glEnd();

      glRotatef(-10.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,53);
      glEnd();

      glRotatef(-15.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,49);
      glEnd();

      glRotatef(-15.0f,0,0,1);
      glBegin(GL_LINES);
      glVertex2f(0,46);
      glVertex2f(0,51);
      glEnd();

      glPopMatrix();

      //----------------End Draw Bank Markings----------------


      //----------------Bank Indicator----------------
      // Reset the modelview matrix
      glPushMatrix();
      // Move to the center of the window
      glTranslatef(47,49,0);
      // Rotate based on the bank
      glRotatef(roll.V, 0, 0, 1);

      // Draw in white
      glColor3ub(COLOR_WHITE);
      // Specify line width
      glLineWidth(lineWidth);

      float shift = 0.0f;
      if (sideslip.V != FLT_MISS) shift = sideslip.V * -1.0f;
      
      glBegin(GL_LINE_LOOP); // the bottom rectangle
      glVertex2f(-4.5f+shift, 39.5f);
      glVertex2f(4.5f+shift, 39.5f);
      glVertex2f(4.5f+shift, 41.5f);
      glVertex2f(-4.5f+shift, 41.5f);
      glEnd();

      glBegin(GL_LINE_LOOP); // the top triangle
      glVertex2f(-4.5f, 41.5f);
      glVertex2f(0, 46);
      glVertex2f(4.5f, 41.5f);
      glEnd();

      glPopMatrix();
      //--------------End draw bank indicator------------

      //----------------Attitude Indicator----------------
      // Reset the modelview matrix
      glPushMatrix();
      // Move to the center of the window
      glTranslatef(47,49,0);

      if (single_cue_fd.V != 0) {
	// The left part
	// Black background
	glColor3ub(COLOR_BLACK);
	glBegin(GL_POLYGON);
	glVertex2f(0,0);
	glVertex2f(-35,-8);
	glVertex2f(-18,-8);
	glEnd();
	// White lines
	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);
	glBegin(GL_LINE_LOOP);
	glVertex2f(0,0);
	glVertex2f(-35,-8);
	glVertex2f(-18,-8);
	glEnd();

	// The right part
	// Black background
	glColor3ub(COLOR_BLACK);
	glBegin(GL_POLYGON);
	glVertex2f(0,0);
	glVertex2f(35,-8);
	glVertex2f(18,-8);
	glEnd();
	// White lines
	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);
	glBegin(GL_LINE_LOOP);
	glVertex2f(0,0);
	glVertex2f(35,-8);
	glVertex2f(18,-8);
	glEnd();

      } else {
      
	// The center axis indicator
	// Black background
	glColor3ub(COLOR_BLACK);
	glBegin(GL_POLYGON);
	glVertex2f(1.25f,1.25f);
	glVertex2f(1.25f,-1.25f);
	glVertex2f(-1.25f,-1.25f);
	glVertex2f(-1.25f,1.25f);
	glVertex2f(1.25f,1.25f);
	glEnd();
	// White lines
	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);
	glBegin(GL_LINE_LOOP);
	glVertex2f(1.25f,1.25f);
	glVertex2f(1.25f,-1.25f);
	glVertex2f(-1.25f,-1.25f);
	glVertex2f(-1.25f,1.25f);
	glEnd();

	// The left part
	// Black background
	glColor3ub(COLOR_BLACK);
	glBegin(GL_POLYGON);
	glVertex2f(-39,1.25f);
	glVertex2f(-19,1.25f);
	glVertex2f(-19,-1.25f);
	glVertex2f(-39,-1.25f);
	glVertex2f(-39,1.25f);
	glEnd();
	glBegin(GL_POLYGON);
	glVertex2f(-19,1.25f);
	glVertex2f(-19,-5.75f);
	glVertex2f(-22,-5.75f);
	glVertex2f(-22,1.25f);
	glVertex2f(-19,1.25f);
	glEnd();
  
	// White lines
	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);
	glBegin(GL_LINE_LOOP);
	glVertex2f(-39,1.25f);
	glVertex2f(-19,1.25f);
	glVertex2f(-19,-5.75f);
	glVertex2f(-22,-5.75f);
	glVertex2f(-22,-1.25f);
	glVertex2f(-39,-1.25f);
	glEnd();

	// The right part
	// Black background
	glColor3ub(COLOR_BLACK);
	glBegin(GL_POLYGON);
	glVertex2f(39,1.25f);
	glVertex2f(19,1.25f);
	glVertex2f(19,-1.25f);
	glVertex2f(39,-1.25f);
	glVertex2f(39,1.25f);
	glEnd();
	glBegin(GL_POLYGON);
	glVertex2f(19,1.25f);
	glVertex2f(19,-5.75f);
	glVertex2f(22,-5.75f);
	glVertex2f(22,1.25f);
	glVertex2f(19,1.25f);
	glEnd();
  
	// White lines
	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);
	glBegin(GL_LINE_LOOP);
	glVertex2f(39,1.25f);
	glVertex2f(19,1.25f);
	glVertex2f(19,-5.75f);
	glVertex2f(22,-5.75f);
	glVertex2f(22,-1.25f);
	glVertex2f(39,-1.25f);
	glEnd();

      }

      glPopMatrix();
      //--------------End draw attitude indicator------------
      // Reset the modelview matrix
      glPushMatrix();

      aCircle.SetRadius(3.77f);
      //-------------------Rounded corners------------------
      // The corners of the artificial horizon are rounded off by
      // drawing over them in black. The overlays are essentially the
      // remainder of a circle subtracted from a square, and are formed
      // by fanning out triangles from a point just off each corner
      // to an arc descrbing the curved portion of the art. horiz.

      glColor3ub(COLOR_BLACK);
      // Lower left
      glBegin(GL_TRIANGLE_FAN);
      glVertex2f(-1.0f,-1.0f);
      aCircle.SetOrigin(3.77f,3.77f);
      aCircle.SetArcStartEnd(180,270);
      aCircle.SetDegreesPerPoint(15);
      aCircle.Evaluate();
      glEnd();
      // Upper left
      glBegin(GL_TRIANGLE_FAN);
      glVertex2f(-1.0f,99.0f);
      aCircle.SetOrigin(3.77f,94.23f);
      aCircle.SetArcStartEnd(270,360);
      aCircle.SetDegreesPerPoint(15);
      aCircle.Evaluate();
      glEnd();
      // Upper right
      glBegin(GL_TRIANGLE_FAN);
      glVertex2f(95.0f,99.0f);
      aCircle.SetOrigin(90.23f,94.23f);
      aCircle.SetArcStartEnd(0,90);
      aCircle.SetDegreesPerPoint(15);
      aCircle.Evaluate();
      glEnd();
      //Lower right
      glBegin(GL_TRIANGLE_FAN);
      glVertex2f(95.0f,-1);
      aCircle.SetOrigin(90.23f,3.77f);
      aCircle.SetArcStartEnd(90,180);
      aCircle.SetDegreesPerPoint(15);
      aCircle.Evaluate();
      glEnd();

      // Finally, restore the modelview matrix to what we received
      glPopMatrix();

    }

    // altitude warning
    if ((altitude_agl.V != FLT_MISS) && (altitude_agl.V < (2500.0f/3.28f))) {
      glColor3ub(COLOR_BLACK);
      glBegin(GL_POLYGON);
      glVertex2f(m_PhysicalSize.x/2-14,1);
      glVertex2f(m_PhysicalSize.x/2+12,1);
      glVertex2f(m_PhysicalSize.x/2+12,10);
      glVertex2f(m_PhysicalSize.x/2-14,10);
      glEnd();
      glColor3ub(COLOR_WHITE);
      m_pFontManager.SetSize(m_Font,6.0f, 6.0f);
      buffer = sprintf( "%i", (int) (3.28084f * altitude_agl.V) );
      m_pFontManager.Print(m_PhysicalSize.x/2-buffer.Length*3,2,buffer,m_Font);

    }
    
    //----------------Flight Director----------------
    if (single_cue_fd.V != 0) {
      if ((fd_pitch_status.V == 1) && (fd_pitch.V != FLT_MISS) &&
	  (fd_roll_status.V == 1) && (fd_roll.V != FLT_MISS)) {

	glPushMatrix();

	// Move to the center of the window
	glTranslatef(47,49,0);
	glColor3ub(COLOR_MAGENTA);
	glLineWidth(lineWidth);
    
	//	glTranslatef(0,fd_pitch.V*2.0f,0);
	//	glRotatef(-fd_roll.V,0,0,1);

	// Left magenta single cue fd
	glBegin(GL_POLYGON);
	glVertex2f(-0.5f,0.0f);
	glVertex2f(-35.0f,-8);
	glVertex2f(-40.0f,-6.0f);
	glEnd();
	glBegin(GL_LINE_LOOP);
	glVertex2f(-0.5f,0.0f);
	glVertex2f(-35.0f,-8);
	glVertex2f(-40.0f,-6.0f);
	glEnd();
	glBegin(GL_LINE_LOOP);
	glVertex2f(-35.0f,-8);
	glVertex2f(-40.0f,-6.0f);
	glVertex2f(-40.0f,-10.0f);
	glEnd();

	// Right magenta single cue fd
	glBegin(GL_POLYGON);
	glVertex2f(0.5f,0.0f);
	glVertex2f(35.0f,-8);
	glVertex2f(40.0f,-6.0f);
	glEnd();
	glBegin(GL_LINE_LOOP);
	glVertex2f(0.5f,0.0f);
	glVertex2f(35.0f,-8);
	glVertex2f(40.0f,-6.0f);
	glEnd();
	glBegin(GL_LINE_LOOP);
	glVertex2f(35.0f,-8);
	glVertex2f(40.0f,-6.0f);
	glVertex2f(40.0f,-10.0f);
	glEnd();

	glPopMatrix();
      }
    } else {
    
      if ((fd_pitch_status.V == 1) && (fd_pitch.V != FLT_MISS)) {
	glPushMatrix();
	
	// Move to the center of the window
	glTranslatef(47,49,0);
	glColor3ub(COLOR_MAGENTA);
	glLineWidth(2.0f*lineWidth);
    
	glTranslatef(0,fd_pitch.V*2.0f,0);
	glBegin(GL_LINES);
	glVertex2f(-30,0);
	glVertex2f(30,0);
	glEnd();

	glPopMatrix();
      }
	
      if ((fd_roll_status.V == 1) && (fd_roll.V != FLT_MISS)) {
	glPushMatrix();
	
	// Move to the center of the window
	glTranslatef(47,49,0);
	glColor3ub(COLOR_MAGENTA);
	glLineWidth(2.0f*lineWidth);

	glTranslatef(fd_roll.V,0,0);
	glBegin(GL_LINES);
	glVertex2f(0,-30);
	glVertex2f(0,30);
	glEnd();
	
	glPopMatrix();
      } 

    }
    
  }

}
