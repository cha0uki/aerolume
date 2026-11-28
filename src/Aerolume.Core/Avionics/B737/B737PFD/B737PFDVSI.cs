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

public class B737PFDVSI : GaugeComponent
{
    protected float m_NeedleCenter;
    protected float m_MaxNeedleDeflection;

    public B737PFDVSI()
    {
    printf("B737PFDVSI constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 16;
    m_PhysicalSize.y = 108;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;

    m_NeedleCenter = 54.0f;
    m_MaxNeedleDeflection = 42.0f;
  }

    public override void Render()
    {
    // Call base class to setup viewport and projection
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));

    // Save matrix
    glMatrixMode(GL_MODELVIEW);
      
    CStr buffer = new(6);
    float bigFontSize = 5.0f;
    float fontSize = 4.0f;
    float lineWidth = 3.0f;

    // FltPtr vertical_speed= link_dataref_flt("sim/flightmodel/position/vh_ind_fpm",1);
    FltPtr vertical_speed= link_dataref_flt("sim/cockpit2/gauges/indicators/vvi_fpm_pilot",1);
    float temp = vertical_speed.V;

    IntP irs_mode = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      irs_mode = link_dataref_int("laminar/B738/irs/irs_mode");
    } else {
      irs_mode = link_dataref_int("xpserver/irs_mode");
      irs_mode.V = 2;
    }
    
    if ((vertical_speed.V != FLT_MISS) && (irs_mode.V == 2)) {

      glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);

      glPushMatrix();
      
      m_pFontManager.SetSize(m_Font,fontSize, fontSize);
      
      // Draw in gray-blue
      glColor3ub(COLOR_GRAYBLUE);
      
      // Bottom angular part
      glBegin(GL_POLYGON);
      glVertex2f(0.0f, 10.0f);
      glVertex2f(0.0f, 40.0f);
      glVertex2f(4.5f, 44.0f);
      glVertex2f(16.0f, 44.0f);
      glVertex2f(16.0f, 27.0f);
      glVertex2f(7.0f, 10.0f);
      glEnd();
      
      // Center rectangle
      glBegin(GL_POLYGON);
      glVertex2f(4.5f, 44.0f);
      glVertex2f(4.5f, 66.0f);
      glVertex2f(16.0f, 66.0f);
      glVertex2f(16.0f, 44.0f);
      glEnd();
      
      // Top angular part
      glBegin(GL_POLYGON);
      glVertex2f(4.5f, 66.0f);
      glVertex2f(0.0f, 70.0f);
      glVertex2f(0.0f, 100.0f);
      glVertex2f(7.0f, 100.0f);
      glVertex2f(16.0f, 83.0f);
      glVertex2f(16.0f, 66.0f);
      glEnd();
      
      glColor3ub(COLOR_WHITE);

      // if vertical +- 200 fpm display digital readout
      if ( (vertical_speed.V < -199.0f) && (vertical_speed.V > -9999.0f) )
	{
	  buffer = sprintf( "%05d", (int) vertical_speed.V);
	  m_pFontManager.Print( -0.5f, 3.5f , buffer, m_Font);
	}
      else
	{
	  if ( (vertical_speed.V > 199.0f) && (vertical_speed.V < 9999.0f) )
	    {
	      buffer = sprintf( "%04d", (int) vertical_speed.V);
	      m_pFontManager.Print( 1.0f, 103.5f , buffer, m_Font);
	    }
	}
      
      m_pFontManager.Print( 2.0f, VSpeedToNeedle(6000.0f)-1.5f,"6-",m_Font);
      m_pFontManager.Print( 2.0f, VSpeedToNeedle(2000.0f)-1.5f,"2-",m_Font);
      m_pFontManager.Print( 2.0f, VSpeedToNeedle(1000.0f)-1.5f,"1-",m_Font);
      m_pFontManager.Print( 2.0f, VSpeedToNeedle(-1000.0f)-1.5f,"1-",m_Font);
      m_pFontManager.Print( 2.0f, VSpeedToNeedle(-2000.0f)-1.5f,"2-",m_Font);
      m_pFontManager.Print( 2.0f, VSpeedToNeedle(-6000.0f)-1.5f,"6-",m_Font);

      float pos = 0;
      glLineWidth(lineWidth);
      pos = 0.5f*(VSpeedToNeedle(0.0f) + VSpeedToNeedle(1000.0f));
      glBegin(GL_LINES);
      glVertex2f(6.0f,pos);
      glVertex2f(7.5f,pos);
      glEnd();
      pos = 0.5f*(VSpeedToNeedle(1000.0f) + VSpeedToNeedle(2000.0f));
      glBegin(GL_LINES);
      glVertex2f(6.0f,pos);
      glVertex2f(7.5f,pos);
      glEnd();
      pos = 0.5f*(VSpeedToNeedle(2000.0f) + VSpeedToNeedle(6000.0f));
      glBegin(GL_LINES);
      glVertex2f(6.0f,pos);
      glVertex2f(7.5f,pos);
      glEnd();

      pos = 0.5f*(VSpeedToNeedle(0.0f) + VSpeedToNeedle(-1000.0f));
      glBegin(GL_LINES);
      glVertex2f(6.0f,pos);
      glVertex2f(7.5f,pos);
      glEnd();
      pos = 0.5f*(VSpeedToNeedle(-1000.0f) + VSpeedToNeedle(-2000.0f));
      glBegin(GL_LINES);
      glVertex2f(6.0f,pos);
      glVertex2f(7.5f,pos);
      glEnd();
      pos = 0.5f*(VSpeedToNeedle(-2000.0f) + VSpeedToNeedle(-6000.0f));
      glBegin(GL_LINES);
      glVertex2f(6.0f,pos);
      glVertex2f(7.5f,pos);
      glEnd();
  
      // Horizontal center detent
      glBegin(GL_LINES);
      glVertex2f(5.0f, VSpeedToNeedle(0.0f));
      glVertex2f(10.0f, VSpeedToNeedle(0.0f));

      //      printf("%f \n",temp);

      // Next draw the angled line that indicates climb rate
      // FIX for strange behavior below -1000 fpm
      glVertex2f( 5.0f, VSpeedToNeedle(vertical_speed.V));
      //      glVertex2f( 5.0f, VSpeedToNeedle(temp));
      glVertex2f( 30.0f, m_NeedleCenter);
      glEnd();

      glPopMatrix();
      
    } else {
      
      /* no data available */
      
      glPushMatrix();
      
      glColor3ub(COLOR_ORANGE);
      
      glTranslatef(m_PhysicalSize.x*0.5f, m_PhysicalSize.y/2.0f+1.0f*bigFontSize, 0);
      
      m_pFontManager.SetSize(m_Font, bigFontSize, bigFontSize );
      m_pFontManager.Print(-0.5f*bigFontSize, bigFontSize ,"V", m_Font ); 
      m_pFontManager.Print(-0.5f*bigFontSize, -0.5f*bigFontSize ,"E", m_Font ); 
      m_pFontManager.Print(-0.5f*bigFontSize, -2.0f*bigFontSize ,"R", m_Font ); 
      m_pFontManager.Print(-0.5f*bigFontSize, -3.5f*bigFontSize ,"T", m_Font ); 
      
      float ss = bigFontSize;
      glBegin(GL_LINE_LOOP);
      glVertex2f(-0.8f*ss,+2.5f*ss);
      glVertex2f(-0.8f*ss,-4.0f*ss);
      glVertex2f(0.8f*ss,-4.0f*ss);
      glVertex2f(0.8f*ss,2.5f*ss);
      glEnd();
      
      glPopMatrix();
	
    }
      
  }

    public float VSpeedToNeedle(float vspd)
    {
    float needle = 0;
    float avspd = fabs(vspd);

    if (avspd < 1000.0f) {
      needle = avspd/1000.0f * 10.0f/22.0f * m_MaxNeedleDeflection;
    } else if (avspd < 2000.0f) {
      needle = ((avspd-1000.0f)/1000.0f * 7.0f/22.0f + 10.0f/22.0f) * m_MaxNeedleDeflection;
    } else if (avspd < 6000.0f) {
      needle = ((avspd-2000.0f)/4000.0f * 5.0f/22.0f + 17.0f/22.0f) * m_MaxNeedleDeflection;
    } else {
      needle = m_MaxNeedleDeflection;
    }
    
    if(vspd>=0.0f) {
      needle = m_NeedleCenter + needle;
    } else {
      needle = m_NeedleCenter - needle;
    }
    
    //    printf("%f %f\n",vspd,needle);

    return needle;
  }

}
