// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737EICASN1.cpp,v $

  Copyright (C) 2002-2015 by:
  Original author:
    Michael DeFeyter
  Contributors (in alphabetical order):
    Reto Stockli

  Last modification:
  Date:      $Date: 2015/09/12 $
  Version:   $Revision: $
  Author:    $Author: stockli $
  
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

public class B737EICASN1 : GaugeComponent
{
    protected int currentEngine;

    public B737EICASN1()
    {
    printf("B737EICASN1 constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 42;
    m_PhysicalSize.y = 40;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;

    currentEngine = 1;
  }

    public override void Render()
    {
    base.Render();

    float value = 0;
    int rev = (int)( (int)( 0));

    FltPtr engn_n1= link_dataref_flt_arr("sim/flightmodel/engine/ENGN_N1_",16,-1,-1);
    IntP reverser= link_dataref_int_arr("sim/cockpit/warnings/annunciators/reverser_on",8,-1);
    switch (currentEngine)
      {
      case 1: 
	value = engn_n1[0]; 
	rev = (int)(reverser[0]); 
	break;
      case 2: 
	value = engn_n1[1]; 
	rev = (int)(reverser[1]); 
	break;
      case 3: 
	value = engn_n1[2]; 
	rev = (int)(reverser[2]); 
	break;
      case 4: 
	value = engn_n1[3]; 
	rev = (int)(reverser[3]); 
	break;
      }

    if (value != FLT_MISS) {

      int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));

      FltPtr n1_red_limit= link_dataref_flt("sim/aircraft/limits/red_hi_N1",-2);

      FltPtr n1_green_limit = null!;
      if (acf_type == 1) {
	n1_green_limit = link_dataref_flt("x737/systems/eec/N1_limit",-2);
      } else if (acf_type == 3) {
	if (currentEngine == 1) {
	  n1_green_limit = link_dataref_flt("laminar/B738/engine/eng1_N1_bug",-3);
	} else {
	  n1_green_limit = link_dataref_flt("laminar/B738/engine/eng2_N1_bug",-3);
	}
      } else {
	n1_green_limit = link_dataref_flt("sim/aircraft/limits/green_hi_N1",-2);
      }

      float R = 16.0f;
      float min = 0.0f;

      float max_red = 0;
      if (n1_red_limit.V != FLT_MISS) {
	max_red = n1_red_limit.V;
      } else {
	max_red = 105.0f;
      }

      float max_green = 0;
      if (n1_green_limit.V != FLT_MISS) {
	if (acf_type == 3) {
	  max_green = 100.0f * n1_green_limit.V;
	} else {
	  max_green = n1_green_limit.V;
	}
      } else {
	max_green = 98.0f;
      }

      float minDegrees = 90.0f;
      float maxDegrees = 300.0f;
      float xcircle = 0; float ycircle = 0; float radians = 0;
      CStr buf = new(10);
      GLUquadric qobj = null!;

      glMatrixMode(GL_MODELVIEW);
      glPushMatrix();

      glLineWidth(2.0f);
      glEnable(GL_LINE_SMOOTH);

      glTranslatef(20, 20, 0);

      // gauge
      if(value > max_red)
	glColor3ub(COLOR_RED);
      else
	glColor3ub(COLOR_GRAYBLUE);
      qobj = gluNewQuadric();
      gluPartialDisk(qobj, 0, R+1, 50, 1, minDegrees, value / max_red * (maxDegrees-minDegrees));
      gluDeleteQuadric(qobj);

      float percentage = value / (max_red-min) ;
      float degree = minDegrees + ((maxDegrees - minDegrees) * percentage);
      glBegin(GL_LINE_STRIP);
      glColor3ub(COLOR_WHITE);
      glVertex2f(0, 0);
      radians = degree * atan2(0.0f, -1.0f) / 180;
      xcircle = (R) * sin(radians);
      ycircle = (R) * cos(radians);
      glVertex2f(xcircle, ycircle);
      glEnd();

      // white partial circle 
      glColor3ub(COLOR_WHITE);
      qobj = gluNewQuadric();
      gluPartialDisk(qobj, R, R+1, 50, 1, minDegrees, maxDegrees-minDegrees);
      gluDeleteQuadric(qobj);

      // green stripe
      float percentageg = max_green / (max_red - min) ;
      float degreegreen = minDegrees + ((maxDegrees - minDegrees) * percentageg);
      glColor3ub(COLOR_GREEN);
      radians = degreegreen * atan2(0.0f, -1.0f) / 180.0f;
      glBegin(GL_LINE_STRIP);
      xcircle = (R) * sin(radians);
      ycircle = (R) * cos(radians);
      glVertex2f(xcircle, ycircle);
      xcircle = (R + 2) * sin(radians);
      ycircle = (R + 2) * cos(radians);
      glVertex2f(xcircle, ycircle);
      glEnd();
      glBegin(GL_LINE_STRIP);
      xcircle = (R + 2) * sin(radians);
      ycircle = (R + 2) * cos(radians);
      glVertex2f(xcircle, ycircle);
      xcircle = (R + 4) * sin(radians-0.05f);
      ycircle = (R + 5) * cos(radians-0.05f);
      glVertex2f(xcircle, ycircle);
      glEnd();
      glBegin(GL_LINE_STRIP);
      xcircle = (R + 2) * sin(radians);
      ycircle = (R + 2) * cos(radians);
      glVertex2f(xcircle, ycircle);
      xcircle = (R + 4) * sin(radians+0.05f);
      ycircle = (R + 4) * cos(radians+0.05f);
      glVertex2f(xcircle, ycircle);
      glEnd();

      // red stripe
      float percentager = max_red / (max_red - min) ;
      float degreered =  minDegrees + ((maxDegrees - minDegrees) * percentager);
      glColor3ub(COLOR_RED);
      glBegin(GL_LINE_STRIP);
      radians = degreered * atan2(0.0f, -1.0f) / 180.0f;
      xcircle = (R) * sin(radians);
      ycircle = (R) * cos(radians);
      glVertex2f(xcircle, ycircle);
      xcircle = (R + 5) * sin(radians);
      ycircle = (R + 5) * cos(radians);
      glVertex2f(xcircle, ycircle);
      glEnd();

      // unit markers
      m_pFontManager.SetSize(m_Font, 4, 4);
      float percentagev = 0; float degreev = 0;
      for(float xs = 0; xs <= max_red; xs += 10)
	{
	  percentagev = xs / (max_red - min) ;
	  degreev = minDegrees + ((maxDegrees - minDegrees) * percentagev);
	  glLineWidth(2.0f);
	  glColor3ub(COLOR_WHITE);
	  glBegin(GL_LINE_STRIP);
	  radians = degreev * atan2(0.0f, -1.0f) / 180.0f;
	  xcircle = (R) * sin(radians);
	  ycircle = (R) * cos(radians);
	  glVertex2f(xcircle, ycircle);
	  xcircle = (R - 2) * sin(radians);
	  ycircle = (R - 2) * cos(radians);
	  glVertex2f(xcircle, ycircle);
	  glEnd();

	  // text in unitmarkers
	  if ((xs > 0) && ((int)(xs/10) % 2 == 0)) {
	    glTranslatef(-2, -1, 0);
	    buf = sprintf( "%.0f", xs/10);
	    glColor3ub(COLOR_WHITE);
	    xcircle = (R - 4.5f) * sin(radians);
	    ycircle = (R - 4.5f) * cos(radians);
	    m_pFontManager.Print(xcircle, ycircle, buf, m_Font);
	    glTranslatef(2, 1, 0);
	  }
	}

      glTranslatef(-20, -20, 0);

      // white rectangle containing the text
      glLineWidth(2.0f);
      glColor3ub(COLOR_WHITE);
      glBegin(GL_LINE_LOOP);
      glVertex2f( 20, 30 );
      glVertex2f( 42, 30 );
      glVertex2f( 42, 20 );
      glVertex2f( 20, 20 );
      glEnd();

      // n1: text
      m_pFontManager.SetSize(m_Font, 5, 5);
      glColor3ub(COLOR_WHITE);
      buf = sprintf( "%.01f", value);
      m_pFontManager.Print( 21.9f, 22.7f, buf, m_Font);

      // n1-limit or reverser: text
      m_pFontManager.SetSize(m_Font, 5, 5);
      glColor3ub(COLOR_GREEN);
      if (rev == 1) {
	buf = sprintf( "REV");
      } else {
	buf = sprintf( "%.01f", max_green);
      }
      m_pFontManager.Print( 21.9f, 32.0f, buf, m_Font);

      glPopMatrix();

    }
  }

    public void setCurrentEngine(int engine)
    {
    currentEngine = engine;
  }

}
