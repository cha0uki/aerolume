// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737MapModePlan.cpp,v $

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

public class B737NAVMapModePlan : NavComponent
{

    public B737NAVMapModePlan()
    {
    printf("B737NAVMapModePlan constructed\n");
  
    m_Font = m_pFontManager.LoadDefaultFont();

  }

    public override void Render()
    {
    base.Render();

    int mapMode = (int)( (int)(m_NAVGauge.GetMapMode()));
 
    if (mapMode == 3) {
      // Draw the Plan Map Mode only
      //int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));    
      float mapRange = m_NAVGauge.GetMapRange();
      bool mapCenter = m_NAVGauge.GetMapCenter();
    
      CStr buffer = new(5);

      // define geometric stuff
      float fontSize = 4.0f * m_PhysicalSize.x / 150.0f;
      float lineWidth = 4.0f;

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
      
      glMatrixMode(GL_MODELVIEW);
      glPushMatrix();
    
      glColor3ub(COLOR_WHITE);
      glLineWidth(lineWidth);

      // plot range scale and geographical directions
      glPushMatrix();
      glTranslatef(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y, 0);

      m_pFontManager.SetSize( m_Font, fontSize, fontSize );
      glColor3ub(COLOR_GREEN);
      m_pFontManager.Print( -0.5f*fontSize, map_size*1.1f, "N", m_Font);
      m_pFontManager.Print( -0.5f*fontSize, -map_size*1.15f, "S", m_Font);
      m_pFontManager.Print( map_size*1.1f , -0.5f*fontSize , "E", m_Font);
      m_pFontManager.Print( -map_size*1.2f , -0.5f*fontSize , "W", m_Font);

      /* North Arrow */
      glLineWidth( lineWidth );
      glBegin(GL_LINE_STRIP);
      glVertex2f(1.0f*fontSize,map_size*1.1f);
      glVertex2f(1.0f*fontSize,map_size*1.1f+fontSize);
      glEnd();
      glBegin(GL_LINE_STRIP);
      glVertex2f(0.7f*fontSize,map_size*1.1f+0.7f*fontSize);
      glVertex2f(1.0f*fontSize,map_size*1.1f+fontSize);
      glVertex2f(1.3f*fontSize,map_size*1.1f+0.7f*fontSize);
      glEnd();

      glColor3ub(COLOR_WHITE);
      m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
      if (mapRange > 5.0f) {
	buffer = sprintf( "%i", (int) (mapRange / 2.0f));
      } else {
	buffer = sprintf( "%2.1f", mapRange / 2.0f);
      }
      if ((mapRange / 2.0f) < 100) {
	if ((mapRange / 2.0f) < 10) {
	  if ((mapRange / 2.0f) < 5) {
	    m_pFontManager.Print( -0.9f*fontSize, map_size*0.48f, buffer, m_Font);
	    m_pFontManager.Print( -0.9f*fontSize, -map_size*0.52f, buffer, m_Font);
	  } else {
	    m_pFontManager.Print( -0.25f*fontSize, map_size*0.48f, buffer, m_Font);
	    m_pFontManager.Print( -0.25f*fontSize, -map_size*0.52f, buffer, m_Font);
	  }
	} else {
	  m_pFontManager.Print( -0.65f*fontSize, map_size*0.48f, buffer, m_Font);
	  m_pFontManager.Print( -0.65f*fontSize, -map_size*0.52f, buffer, m_Font);
	}
      } else {
	m_pFontManager.Print( -1.0f*fontSize, map_size*0.48f, buffer, m_Font);
	m_pFontManager.Print( -1.0f*fontSize, -map_size*0.52f, buffer, m_Font);
      }

      buffer = sprintf( "%i", (int) mapRange);
      if (mapRange < 100) {
	if (mapRange < 10) {
	  m_pFontManager.Print( -0.25f*fontSize, map_size*0.98f, buffer, m_Font);
	  m_pFontManager.Print( -0.25f*fontSize, -map_size*1.02f, buffer, m_Font);
	} else {
	  m_pFontManager.Print( -0.65f*fontSize, map_size*0.98f, buffer, m_Font);
	  m_pFontManager.Print( -0.65f*fontSize, -map_size*1.02f, buffer, m_Font);
	}
      } else {
	m_pFontManager.Print( -1.0f*fontSize, map_size*0.98f, buffer, m_Font);
	m_pFontManager.Print( -1.0f*fontSize, -map_size*1.02f, buffer, m_Font);
      }
      glPopMatrix();
    
      // Set up big circle for nav range
      glPushMatrix();
	
      glLineWidth(lineWidth);
      glTranslatef(0.0f, 0.0f, 0.0f);
      CircleEvaluator bCircle = new();
      bCircle.SetDegreesPerPoint(2);
	
      bCircle.SetArcStartEnd(4,176);
      bCircle.SetRadius(map_size*1.0f);
      bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
      glBegin(GL_LINE_STRIP);
      bCircle.Evaluate();
      glEnd();
      bCircle.SetArcStartEnd(184,356);
      bCircle.SetRadius(map_size*1.0f);
      bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
      glBegin(GL_LINE_STRIP);
      bCircle.Evaluate();
      glEnd();
      bCircle.SetArcStartEnd(8,172);
      bCircle.SetRadius(map_size*0.5f);
      bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
      glBegin(GL_LINE_STRIP);
      bCircle.Evaluate();
      glEnd();
      bCircle.SetArcStartEnd(188,352);
      bCircle.SetRadius(map_size*0.5f);
      bCircle.SetOrigin(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y);
      glBegin(GL_LINE_STRIP);
      bCircle.Evaluate();
      glEnd();

      glPopMatrix();

      glPopMatrix();
      
    }
    
  }

}
