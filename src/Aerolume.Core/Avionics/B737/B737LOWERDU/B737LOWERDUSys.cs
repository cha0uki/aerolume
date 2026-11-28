// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737LOWERDUSys.cpp,v $

  Copyright (C) 2024 by:
  Original author:
  Reto Stockli
  Contributors (in alphabetical order):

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

public class B737LOWERDUSys : GaugeComponent
{

    public B737LOWERDUSys()
    {
    printf("B737LOWERDUSys constructed\n");

    //  m_Font = m_pFontManager.LoadDefaultFont();
    m_Font = m_pFontManager.LoadFont( "CockpitMCDU.ttf");
    
    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;
    
    m_PhysicalSize.x = 200;
    m_PhysicalSize.y = 200;
    
    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;

  }

    public override void Render()
    {
    CStr buffer = new(15);
    float dx = 0; float dy = 0; float r = 0;
    float x = 0; float y = 0;
    float px = 0; float py = 0;
    float fontSize = 0;
    RREvaluator RR = new();
    
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
    int rotate = (int)( (int)(this.GetArg()));
 
    FltPtr engn_hydq1 = null!;
    FltPtr engn_hydq2 = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      engn_hydq1 = link_dataref_flt("laminar/B738/hydraulic/hyd_A_qty",2);
      engn_hydq2 = link_dataref_flt("laminar/B738/hydraulic/hyd_B_qty",2);
    } else {
      engn_hydq1 = link_dataref_flt("sim/cockpit2/hydraulics/indicators/hydraulic_fluid_ratio_1",-2);
      engn_hydq2 = link_dataref_flt("sim/cockpit2/hydraulics/indicators/hydraulic_fluid_ratio_2",-2);
    }
    FltPtr engn_hydp1 = null!;
    FltPtr engn_hydp2 = null!;
    if (acf_type == 1) {
      engn_hydp1 = link_dataref_flt("x737/systems/hydraulics/systemAHydPress",2);
      engn_hydp2 = link_dataref_flt("x737/systems/hydraulics/systemBHydPress",2);
    } else if ((acf_type == 2) || (acf_type == 3)) {
      engn_hydp1 = link_dataref_flt("laminar/B738/hydraulic/A_pressure",2);
      engn_hydp2 = link_dataref_flt("laminar/B738/hydraulic/B_pressure",2);
    } else {
      engn_hydp1 = link_dataref_flt("sim/cockpit2/hydraulics/indicators/hydraulic_pressure_1",2);
      engn_hydp2 = link_dataref_flt("sim/cockpit2/hydraulics/indicators/hydraulic_pressure_2",2);
    }
   
    glMatrixMode(GL_MODELVIEW);
    glPushMatrix();

    glLineWidth(m_PhysicalSize.x/70.0f);

    // ROTATE WHOLE GAUGE IF NEEDED (if we are on rotated screen)
    glTranslatef(m_PhysicalSize.x/2, m_PhysicalSize.y/2, 0.0f);
    glRotatef(rotate, 0, 0, 1);
    glTranslatef(-m_PhysicalSize.x/2, -m_PhysicalSize.y/2, 0.0f);

    // HYDRAULICS
    glColor3ub(COLOR_LIGHTBLUE);
    r = m_PhysicalSize.x/60.0f;
    dx = m_PhysicalSize.x*5.5f/10.0f;
    dy = m_PhysicalSize.y*1.7f/10.0f;
    x = m_PhysicalSize.x/2.0f;
    y = m_PhysicalSize.x*8.5f/10.0f;
    fontSize = m_PhysicalSize.x/40;
    RR.SetRadius(r);
    RR.SetSize(dx,dy);
    RR.SetOrigin(x,y);
    RR.Evaluate();

    buffer = sprintf( "QTY %%" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x - 0.95f*dx/2, y - 0.08f*dy, buffer, m_Font);     
    buffer = sprintf( "PRESS" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x - 0.95f*dx/2, y - 0.39f*dy, buffer, m_Font);     
    buffer = sprintf( "A" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x - 0.2f*dx/2, y + 0.20f*dy, buffer, m_Font);     
    buffer = sprintf( "B" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x + 0.5f*dx/2, y + 0.20f*dy, buffer, m_Font);     
    
    glColor3ub(COLOR_WHITE);
    if (engn_hydq1.V != FLT_MISS) {
      if ((acf_type == 2) || (acf_type == 3)) {
	buffer = sprintf( "%.0f", engn_hydq1.V);
      } else {
	buffer = sprintf( "%.0f", engn_hydq1.V * 100.0f);
      }
      this.m_pFontManager.SetSize(m_Font, 1.25f*fontSize, 1.25f*fontSize);
      this.m_pFontManager.Print(x - 0.2f*dx/2-1.25f*fontSize/2.0f, y - 0.08f*dy, buffer, m_Font);     
    }
    if (engn_hydq2.V != FLT_MISS) {
      if ((acf_type == 2) || (acf_type == 3)) {
	buffer = sprintf( "%.0f", engn_hydq2.V);
      } else {
	buffer = sprintf( "%.0f", engn_hydq2.V * 100.0f);
      }
      this.m_pFontManager.SetSize(m_Font, 1.25f*fontSize, 1.25f*fontSize);
      this.m_pFontManager.Print(x + 0.5f*dx/2-1.25f*fontSize/2.0f, y - 0.08f*dy, buffer, m_Font);     
    }
    if (engn_hydp1.V != FLT_MISS) {
      buffer = sprintf( "%.0f", engn_hydp1.V);
      this.m_pFontManager.SetSize(m_Font, 1.25f*fontSize, 1.25f*fontSize);
      this.m_pFontManager.Print(x - 0.2f*dx/2-1.25f*fontSize*1.25f, y - 0.39f*dy, buffer, m_Font);     
    }
    if (engn_hydp2.V != FLT_MISS) {
      buffer = sprintf( "%.0f", engn_hydp2.V);
      this.m_pFontManager.SetSize(m_Font, 1.25f*fontSize, 1.25f*fontSize);
      this.m_pFontManager.Print(x + 0.5f*dx/2-1.25f*fontSize*1.25f, y - 0.39f*dy, buffer, m_Font);     
    }
    
    glColor3ub(COLOR_BLACK);
    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    dx = 0.37f*m_PhysicalSize.x*5.5f/10.0f;
    dy = 0.2f*m_PhysicalSize.y*1.7f/10.0f;
    x = m_PhysicalSize.x/2.0f;
    y = m_PhysicalSize.x*8.5f/10.0f+m_PhysicalSize.y*1.7f/10.0f/2.0f;
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "HYDRAULIC" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x - 0.45f*dx, y - 0.40f*dy, buffer, m_Font);     
  
    // WHEELS and BRAKES
    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);

    r = m_PhysicalSize.x/45.0f;
    dx = m_PhysicalSize.x/16.0f;
    dy = m_PhysicalSize.y/10.0f;
    y = m_PhysicalSize.x*6.0f/10.0f;
    fontSize = m_PhysicalSize.x/40;
    RR.SetRadius(r);
    RR.SetSize(dx,dy);

    RR.SetOrigin(m_PhysicalSize.x*2.05f/10.0f,y);
    RR.Evaluate();
    RR.SetOrigin(m_PhysicalSize.x*3.00f/10.0f,y);
    RR.Evaluate();
    RR.SetOrigin(m_PhysicalSize.x*7.00f/10.0f,y);
    RR.Evaluate();
    RR.SetOrigin(m_PhysicalSize.x*7.95f/10.0f,y);
    RR.Evaluate();
    
    glBegin(GL_LINES);
    glVertex2f(m_PhysicalSize.x*2.05f/10.0f+dx/2.0f,y);
    glVertex2f(m_PhysicalSize.x*3.00f/10.0f-dx/2.0f,y);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(m_PhysicalSize.x*7.00f/10.0f+dx/2.0f,y);
    glVertex2f(m_PhysicalSize.x*7.95f/10.0f-dx/2.0f,y);
    glEnd();
    glBegin(GL_LINE_STRIP);
    glVertex2f(m_PhysicalSize.x*2.05f/10.0f-dx/2.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*2.05f/10.0f-dx/2.0f-m_PhysicalSize.x/80.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*2.05f/10.0f-dx/2.0f-m_PhysicalSize.x/80.0f,y-dy/2.0f+r);
    glVertex2f(m_PhysicalSize.x*2.05f/10.0f-dx/2.0f,y-dy/2.0f+r);
    glEnd();
    glBegin(GL_LINE_STRIP);
    glVertex2f(m_PhysicalSize.x*3.00f/10.0f+dx/2.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*3.00f/10.0f+dx/2.0f+m_PhysicalSize.x/80.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*3.00f/10.0f+dx/2.0f+m_PhysicalSize.x/80.0f,y-dy/2.0f+r);
    glVertex2f(m_PhysicalSize.x*3.00f/10.0f+dx/2.0f,y-dy/2.0f+r);
    glEnd();
    glBegin(GL_LINE_STRIP);
    glVertex2f(m_PhysicalSize.x*7.00f/10.0f-dx/2.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*7.00f/10.0f-dx/2.0f-m_PhysicalSize.x/80.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*7.00f/10.0f-dx/2.0f-m_PhysicalSize.x/80.0f,y-dy/2.0f+r);
    glVertex2f(m_PhysicalSize.x*7.00f/10.0f-dx/2.0f,y-dy/2.0f+r);
    glEnd();
    glBegin(GL_LINE_STRIP);
    glVertex2f(m_PhysicalSize.x*7.95f/10.0f+dx/2.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*7.95f/10.0f+dx/2.0f+m_PhysicalSize.x/80.0f,y+dy/2.0f-r);
    glVertex2f(m_PhysicalSize.x*7.95f/10.0f+dx/2.0f+m_PhysicalSize.x/80.0f,y-dy/2.0f+r);
    glVertex2f(m_PhysicalSize.x*7.95f/10.0f+dx/2.0f,y-dy/2.0f+r);
    glEnd();

    if ((acf_type == 2) || (acf_type == 3)) {
      glColor3ub(COLOR_WHITE);
      FltPtr brake_temp_left_out= link_dataref_flt("laminar/B738/systems/brake_temp_left_out",2);
      if (brake_temp_left_out.V != FLT_MISS) {
	buffer = sprintf( "%.1f", brake_temp_left_out.V);
	this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
	this.m_pFontManager.Print(m_PhysicalSize.x*2.05f/10.0f-dx-2.2f*fontSize, y-0.5f*fontSize, buffer, m_Font);
      }
      FltPtr brake_temp_left_in= link_dataref_flt("laminar/B738/systems/brake_temp_left_in",2);
      if (brake_temp_left_in.V != FLT_MISS) {
	buffer = sprintf( "%.1f", brake_temp_left_in.V);
	this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
	this.m_pFontManager.Print(m_PhysicalSize.x*3.0f/10.0f+dx, y-0.5f*fontSize, buffer, m_Font);
      }
      FltPtr brake_temp_right_in= link_dataref_flt("laminar/B738/systems/brake_temp_right_in",2);
      if (brake_temp_right_in.V != FLT_MISS) {
	buffer = sprintf( "%.1f", brake_temp_right_in.V);
	this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
	this.m_pFontManager.Print(m_PhysicalSize.x*7.0f/10.0f-dx-2.2f*fontSize, y-0.5f*fontSize, buffer, m_Font);
      }
      FltPtr brake_temp_right_out= link_dataref_flt("laminar/B738/systems/brake_temp_right_out",2);
      if (brake_temp_right_out.V != FLT_MISS) {
	buffer = sprintf( "%.1f", brake_temp_right_out.V);
	this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
	this.m_pFontManager.Print(m_PhysicalSize.x*7.95f/10.0f+dx, y-0.5f*fontSize, buffer, m_Font);
      }
    }

    glColor3ub(COLOR_LIGHTBLUE);
    y = m_PhysicalSize.x*6.7f/10.0f;

    glBegin(GL_LINES);
    glVertex2f(m_PhysicalSize.x*2.55f/10.0f+dx/2.0f,y+fontSize/2.0f);
    glVertex2f(m_PhysicalSize.x*4.20f/10.0f-dx/2.0f,y+fontSize/2.0f);
    glEnd();

    glBegin(GL_LINES);
    glVertex2f(m_PhysicalSize.x*5.9f/10.0f+dx/2.0f,y+fontSize/2.0f);
    glVertex2f(m_PhysicalSize.x*7.6f/10.0f-dx/2.0f,y+fontSize/2.0f);
    glEnd();

    buffer = sprintf( "BRAKE TEMP" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(m_PhysicalSize.x/2 - fontSize*4, y, buffer, m_Font);     
    buffer = sprintf( "L" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(m_PhysicalSize.x*2.5f/10.0f, y, buffer, m_Font);     
    buffer = sprintf( "R" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(m_PhysicalSize.x*7.4f/10.0f, y, buffer, m_Font);     

    // FLIGHT CONTROLS
 
    // ELEVATOR
    FltPtr elev_dn= link_dataref_flt("sim/aircraft/controls/acf_elev_dn",-2);
    FltPtr elev_up= link_dataref_flt("sim/aircraft/controls/acf_elev_up",-2);
    FltPtr elev = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      elev = link_dataref_flt("laminar/yoke/pitch",-2);
    } else {
      elev = link_dataref_flt_arr("sim/flightmodel2/wing/elevator1_deg",48,0,-1);
    }
    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);
    x = 0.5f*m_PhysicalSize.x;
    y = 0.4f*m_PhysicalSize.y;
    dx = 0.015f*m_PhysicalSize.x;
    dy = 0.2f*m_PhysicalSize.y;
    px = 0.0f;
    if ((elev.V != FLT_MISS) && (elev_up.V != FLT_MISS) && (elev_dn.V != FLT_MISS)) {
      if ((acf_type == 2) || (acf_type == 3)) {
	py = elev.V * 0.5f * dy;
      } else {
	if (elev.V < 0.0f) {
	  py = elev.V / elev_up.V *0.5f *dy;
	} else {
	  py = elev.V / elev_dn.V *0.5f *dy;
	}
      }
    } else {
      py = 0.0f;
    }
    glBegin(GL_LINES);
    glVertex2f(x,y+0.5f*dy);
    glVertex2f(x,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y);
    glVertex2f(x-0.5f*dx,y);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glEnd();

    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x-0.75f*dx,y+py);
    glVertex2f(x-1.75f*dx,y+0.7f*dx+py);
    glVertex2f(x-1.75f*dx,y-0.7f*dx+py);
    glEnd();
    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x+0.75f*dx,y+py);
    glVertex2f(x+1.75f*dx,y+0.7f*dx+py);
    glVertex2f(x+1.75f*dx,y-0.7f*dx+py);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "ELEV" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*1.5f,y-0.75f*dy, buffer, m_Font);     

    // RUDDER
    FltPtr rudder_left= link_dataref_flt("sim/aircraft/controls/acf_rudd_lr",-2);
    FltPtr rudder_right= link_dataref_flt("sim/aircraft/controls/acf_rudd_rr",-2);
    FltPtr rudder= link_dataref_flt_arr("sim/flightmodel2/wing/rudder1_deg",48,0,-1);
    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);
    x = 0.5f*m_PhysicalSize.x;
    y = 0.20f*m_PhysicalSize.y;
    dx = 0.2f*m_PhysicalSize.x;
    dy = 0.015f*m_PhysicalSize.y;
    if ((rudder.V != FLT_MISS) && (rudder_left.V != FLT_MISS) && (rudder_right.V != FLT_MISS)) {
      if (rudder.V < 0.0f) {
	px = rudder.V / rudder_left.V*0.5f*dx;
      } else {
	px = rudder.V / rudder_right.V*0.5f*dx;
      }
    } else {
      px = 0.0f;
    }
    py = 0.0f;
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y);
    glVertex2f(x-0.5f*dx,y);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x,y+0.5f*dy);
    glVertex2f(x,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glEnd();

    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x+px,y-0.75f*dy);
    glVertex2f(x+0.7f*dy+px,y-1.75f*dy);
    glVertex2f(x-0.7f*dy+px,y-1.75f*dy);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "RUDDER" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*2.5f,y-0.35f*dx, buffer, m_Font);     

    // NOSE WHEEL
    FltPtr nosewheel_max= link_dataref_flt("sim/aircraft/gear/acf_nw_steerdeg1",-2);
    FltPtr nosewheel= link_dataref_flt_arr("sim/flightmodel2/gear/tire_steer_actual_deg",10,0,-1);

    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);
    x = 0.5f*m_PhysicalSize.x;
    y = 0.1f*m_PhysicalSize.y;
    dx = 0.2f*m_PhysicalSize.x;
    dy = 0.015f*m_PhysicalSize.y;
    if ((nosewheel.V != FLT_MISS) && (nosewheel_max.V != FLT_MISS)) {
      px = min(max(nosewheel.V / nosewheel_max.V,-1.0f),1.0f)*0.5f*dx;
    } else {
      px = 0.0f;
    }
    py = 0.0f;
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y);
    glVertex2f(x-0.5f*dx,y);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x,y+0.5f*dy);
    glVertex2f(x,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glEnd();

    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x+px,y-0.75f*dy);
    glVertex2f(x+0.7f*dy+px,y-1.75f*dy);
    glVertex2f(x-0.7f*dy+px,y-1.75f*dy);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "NOSE WHEEL" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*4.0f,y-0.35f*dx, buffer, m_Font);     

    // LEFT AILERON
    FltPtr ail_left_dn= link_dataref_flt("sim/aircraft/controls/acf_ail1_dn",-2);
    FltPtr ail_left_up= link_dataref_flt("sim/aircraft/controls/acf_ail1_up",-2);
    FltPtr ail_left= link_dataref_flt_arr("sim/flightmodel2/wing/aileron1_deg",48,0,-1);
    
    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);
    x = 0.125f*m_PhysicalSize.x;
    y = 0.4f*m_PhysicalSize.y;
    dx = 0.015f*m_PhysicalSize.x;
    dy = 0.2f*m_PhysicalSize.y;
    px = 0.0f;
    if ((ail_left.V != FLT_MISS) && (ail_left_up.V != FLT_MISS) && (ail_left_dn.V != FLT_MISS)) {
      if (ail_left.V < 0.0f) {
	py = -ail_left.V / ail_left_up.V*0.5f*dy;
      } else {
	py = -ail_left.V / ail_left_dn.V*0.5f*dy;
      }
    } else {
      py = 0.0f;
    }
    glBegin(GL_LINES);
    glVertex2f(x,y+0.5f*dy);
    glVertex2f(x,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y);
    glVertex2f(x-0.5f*dx,y);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glEnd();

    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x-0.75f*dx,y+py);
    glVertex2f(x-1.75f*dx,y+0.7f*dx+py);
    glVertex2f(x-1.75f*dx,y-0.7f*dx+py);
    glEnd();
    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x+0.75f*dx,y+py);
    glVertex2f(x+1.75f*dx,y+0.7f*dx+py);
    glVertex2f(x+1.75f*dx,y-0.7f*dx+py);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "AIL" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*1.15f,y-0.75f*dy, buffer, m_Font);     
    
    // LEFT FLT SPOILER
    FltPtr spoil_left_up= link_dataref_flt("sim/aircraft/controls/acf_splr_up",-2);
    FltPtr spoil_left= link_dataref_flt_arr("sim/flightmodel2/wing/spoiler1_deg",48,0,-1);
    
    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);
    x = 0.250f*m_PhysicalSize.x;
    y = 0.45f*m_PhysicalSize.y;
    dx = 0.015f*m_PhysicalSize.x;
    dy = 0.1f*m_PhysicalSize.y;
    px = 0.0f;
    if ((spoil_left.V != FLT_MISS) && (spoil_left_up.V != FLT_MISS)) {
      py = spoil_left.V / spoil_left_up.V*dy;
    } else {
      py = 0.0f;
    }
    glBegin(GL_LINES);
    glVertex2f(x,y+0.5f*dy);
    glVertex2f(x,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glEnd();

    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x-0.75f*dx,y-0.5f*dy+py);
    glVertex2f(x-1.75f*dx,y-0.5f*dy+0.7f*dx+py);
    glVertex2f(x-1.75f*dx,y-0.5f*dy-0.7f*dx+py);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "FLT" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*1.15f,y-1.0f*dy, buffer, m_Font);     
    buffer = sprintf( "SPLR" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*1.5f,y-1.4f*dy, buffer, m_Font);     
    
    // RIGHT AILERON
    FltPtr ail_right_dn= link_dataref_flt("sim/aircraft/controls/acf_ail1_dn",-2);
    FltPtr ail_right_up= link_dataref_flt("sim/aircraft/controls/acf_ail1_up",-2);
    FltPtr ail_right= link_dataref_flt_arr("sim/flightmodel2/wing/aileron1_deg",48,1,-1);
    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);
    x = 0.875f*m_PhysicalSize.x;
    y = 0.4f*m_PhysicalSize.y;
    dx = 0.015f*m_PhysicalSize.x;
    dy = 0.2f*m_PhysicalSize.y;
    px = 0.0f;
    if ((ail_right.V != FLT_MISS) && (ail_right_up.V != FLT_MISS) && (ail_right_dn.V != FLT_MISS)) {
      if (ail_right.V < 0.0f) {
	py = -ail_right.V / ail_right_up.V*0.5f*dy;
      } else {
	py = -ail_right.V / ail_right_dn.V*0.5f*dy;
      }
    } else {
      py = 0.0f;
    }
    glBegin(GL_LINES);
    glVertex2f(x,y+0.5f*dy);
    glVertex2f(x,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y);
    glVertex2f(x-0.5f*dx,y);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glEnd();

    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x-0.75f*dx,y+py);
    glVertex2f(x-1.75f*dx,y+0.7f*dx+py);
    glVertex2f(x-1.75f*dx,y-0.7f*dx+py);
    glEnd();
    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x+0.75f*dx,y+py);
    glVertex2f(x+1.75f*dx,y+0.7f*dx+py);
    glVertex2f(x+1.75f*dx,y-0.7f*dx+py);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "AIL" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*1.15f,y-0.75f*dy, buffer, m_Font);     

    // RIGHT FLT SPOILER
    FltPtr spoil_right_up= link_dataref_flt("sim/aircraft/controls/acf_splr_up",-2);
    FltPtr spoil_right= link_dataref_flt_arr("sim/flightmodel2/wing/spoiler1_deg",48,1,-1);

    glColor3ub(COLOR_WHITE);
    glLineWidth(m_PhysicalSize.x/70.0f);
    x = 0.750f*m_PhysicalSize.x;
    y = 0.45f*m_PhysicalSize.y;
    dx = 0.015f*m_PhysicalSize.x;
    dy = 0.1f*m_PhysicalSize.y;
    px = 0.0f;
    if ((spoil_right.V != FLT_MISS) && (spoil_right_up.V != FLT_MISS)) {
      py = spoil_right.V / spoil_right_up.V*dy;
    } else {
      py = 0.0f;
    }
    glBegin(GL_LINES);
    glVertex2f(x,y+0.5f*dy);
    glVertex2f(x,y-0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y+0.5f*dy);
    glVertex2f(x-0.5f*dx,y+0.5f*dy);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(x+0.5f*dx,y-0.5f*dy);
    glVertex2f(x-0.5f*dx,y-0.5f*dy);
    glEnd();

    glPolygonMode(GL_FRONT_AND_BACK,GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(x+0.75f*dx,y-0.5f*dy+py);
    glVertex2f(x+1.75f*dx,y-0.5f*dy+0.7f*dx+py);
    glVertex2f(x+1.75f*dx,y-0.5f*dy-0.7f*dx+py);
    glEnd();

    glColor3ub(COLOR_LIGHTBLUE);
    buffer = sprintf( "FLT" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*1.15f,y-1.0f*dy, buffer, m_Font);     
    buffer = sprintf( "SPLR" );
    this.m_pFontManager.SetSize(m_Font, fontSize, fontSize);
    this.m_pFontManager.Print(x-fontSize*1.5f,y-1.4f*dy, buffer, m_Font);     
       
    glPopMatrix();
    
  }

}
