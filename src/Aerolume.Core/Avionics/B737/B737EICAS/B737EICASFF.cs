// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737EICASFF.cpp,v $

  Copyright (C) 2002-2015 by:
  Original author:
  Michael DeFeyter
  Contributors (in alphabetical order):
  Reto Stockli

  Last modification:
  Date:      $Date: 2015/10/06 $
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

public class B737EICASFF : GaugeComponent
{
    protected int currentEngine;

    public B737EICASFF()
    {
    printf("B737EICASFF constructed\n");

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

    FltPtr engn_ff= link_dataref_flt_arr("sim/flightmodel/engine/ENGN_FF_",16,-1,-2);

    switch (currentEngine)
      {
      case 1: value = engn_ff[0]; break;
      case 2: value = engn_ff[1]; break;
      case 3: value = engn_ff[2]; break;
      case 4: value = engn_ff[3]; break;
      }

    if (value != FLT_MISS) {

      // unit conversion: kg/s . 1000 kg/h
      value *= 3.6f;

      if (value > 12)
	value = 12;

      float R = 14.0f;
      float min = 0.0f;
      float max = 12.0f;
      float minDegrees = 90.0f;
      float maxDegrees = 320.0f;
      float xcircle = 0; float ycircle = 0; float radians = 0;
      CStr buf = new(10);
      GLUquadric qobj = null!;

      glMatrixMode(GL_MODELVIEW);
      glPushMatrix();

      glLineWidth(2.0f);
      glEnable(GL_LINE_SMOOTH);

      glTranslatef(20, 20, 0);

      // gauge
      glColor3ub(COLOR_GRAYBLUE);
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

      // unit markers
      m_pFontManager.SetSize(m_Font, 4, 4);
      float percentagev = 0; float degreev = 0;
      for(float xs = 0; xs <= max; xs += 2)
	{
	  percentagev = xs / (max - min) ;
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
	  if ((xs > 0) && ((int)(xs) % 4 == 0)) {
	    glTranslatef(-2, -2, 0);
	    buf = sprintf( "%.0f", xs);
	    glColor3ub(COLOR_WHITE);
	    xcircle = (R - 5) * sin(radians);
	    ycircle = (R - 5) * cos(radians);
	    m_pFontManager.Print(  xcircle, ycircle, buf, m_Font);
	    glTranslatef(2, 2, 0);
	  }
	}
      m_pFontManager.SetSize(m_Font, 5, 5);

      glTranslatef(-20, -20, 0);

      // white rectangle containing the text
      glLineWidth(2.0f);
      glColor3ub(COLOR_WHITE);
      glBegin(GL_LINE_LOOP);
      glVertex2f( 20, 30 );
      glVertex2f( 40, 30 );
      glVertex2f( 40, 20 );
      glVertex2f( 20, 20 );
      glEnd();

      // text
      glColor3ub(COLOR_WHITE);
      buf = sprintf( "%.02f", value);
      m_pFontManager.Print( 21.9f, 22.7f, buf, m_Font);

      glPopMatrix();

    }
  }

    public void setCurrentEngine(int engine)
    {
    currentEngine = engine;
  }

}
