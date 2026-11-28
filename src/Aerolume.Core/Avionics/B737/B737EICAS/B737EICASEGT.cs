// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737EICASEGT.cpp,v $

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

public class B737EICASEGT : GaugeComponent
{
    protected int currentEngine;

    public B737EICASEGT()
    {
	printf("B737EICASEGT constructed\n");

	m_Font = m_pFontManager.LoadDefaultFont();

	m_PhysicalPosition.x = 0;
	m_PhysicalPosition.y = 0;

	m_PhysicalSize.x = 42;
	m_PhysicalSize.y = 34;

	m_Scale.x = 1.0f;
	m_Scale.y = 1.0f;

	currentEngine = 1;
}

    public override void Render()
    {
    base.Render();

    float value = 0;
    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
    FltPtr engn_egt_c= link_dataref_flt_arr("sim/cockpit2/engine/indicators/EGT_deg_cel",16,-1,0);
    switch (currentEngine)
      {
      case 1:
	value = engn_egt_c[0];
	if ((acf_type == 2) || (acf_type == 3)) {
	  engn_egt_c = link_dataref_flt("laminar/B738/engine/eng1_egt",0);
	  value = engn_egt_c.V;
	}
	break;
      case 2: 
	value = engn_egt_c[1] ;
	if ((acf_type == 2) || (acf_type == 3)) {
	  engn_egt_c = link_dataref_flt("laminar/B738/engine/eng2_egt",0);
	  value = engn_egt_c.V;
	}
	break;
      case 3: 
	value = engn_egt_c[2] ;
	break;
      case 4: 
	value = engn_egt_c[3] ;
	break;
      }

    if (value != FLT_MISS) {

      FltPtr egt_red_limit= link_dataref_flt("sim/aircraft/limits/red_hi_EGT",-2);
      FltPtr egt_yellow_limit= link_dataref_flt("sim/aircraft/limits/yellow_hi_EGT",-2);
      FltPtr egt_green_limit= link_dataref_flt("sim/aircraft/limits/green_hi_EGT",-2);

      float R = 16.0f;
      float min = 0.0f;
      float max = 1000.0f;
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
      if (value < egt_yellow_limit.V)
	glColor3ub(COLOR_GRAYBLUE);
      else if(value < egt_red_limit.V)
	glColor3ub(COLOR_YELLOW);
      else
	glColor3ub(COLOR_RED);

      qobj = gluNewQuadric();
      gluPartialDisk(qobj, 0, R+1, 50, 1, minDegrees, value / max * (maxDegrees-minDegrees));
      gluDeleteQuadric(qobj);

      float percentage = value / (max-min) ;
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

      // yellow stripe
      float percentagey = 925 / (max - min) ;
      float degreeyellow = minDegrees + ((maxDegrees - minDegrees) * percentagey);
      glBegin(GL_LINE_STRIP);
      glColor3ub(COLOR_YELLOW);
      radians = degreeyellow * atan2(0.0f, -1.0f) / 180.0f;
      xcircle = (R) * sin(radians);
      ycircle = (R) * cos(radians);
      glVertex2f(xcircle, ycircle);
      xcircle = (R + 4) * sin(radians);
      ycircle = (R + 4) * cos(radians);
      glVertex2f(xcircle, ycircle);
      glEnd();

      // red stripe
      float percentager = 1000 / (max - min) ;
      float degreered =  minDegrees + ((maxDegrees - minDegrees) * percentager);
      glBegin(GL_LINE_STRIP);
      glColor3ub(COLOR_RED);
      radians = degreered * atan2(0.0f, -1.0f) / 180.0f;
      xcircle = (R) * sin(radians);
      ycircle = (R) * cos(radians);
      glVertex2f(xcircle, ycircle);
      xcircle = (R + 5) * sin(radians);
      ycircle = (R + 5) * cos(radians);
      glVertex2f(xcircle, ycircle);
      glEnd();

      glTranslatef(-20, -20, 0);

      // white rectangle containing the text
      glBegin(GL_LINE_LOOP);
      glColor3ub(COLOR_WHITE);
      glVertex2f( 20, 30 );
      glVertex2f( 42, 30 );
      glVertex2f( 42, 20 );
      glVertex2f( 20, 20 );
      glEnd();

      // text
      m_pFontManager.SetSize(m_Font, 5, 5);
      glColor3ub(COLOR_WHITE);
      buf = sprintf( "%.0f", value);
      m_pFontManager.Print( 21.9f, 22.7f, buf, m_Font);

      glPopMatrix();

    }
  }

    public void setCurrentEngine(int engine)
    {
  currentEngine = engine;
}

}
