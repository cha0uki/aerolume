// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org

  Copyright (C) 2021 by:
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

public class B737ISFDHeadingIndicator : GaugeComponent
{

    public B737ISFDHeadingIndicator()
    {
    printf("B737ISFDHeadingIndicator constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 62;
    m_PhysicalSize.y = 14;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {
    // Call base class to setup viewport and projection
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));

    /*
      A few general notes:
  
      This is a hard gauge to get sized correctly, so we set up a bunch
      of symbolic constants for reference rather than hard coding everything.

      Also, the implementation of the 737 heading indicator is a little curious
      because although the gauge is circular in the real world, a given number
      of degrees on the displayed circle do not represent an equivalent
      difference in heading. indicatorDegreesPerTrueDegrees is the conversion
      factor between "gauge" degrees and "display" degrees.
    */

    // Save matrix
    glMatrixMode(GL_MODELVIEW);

    float centerX = 31;
    float centerY = -70;
    float radius = 82.0f;
    float indicatorDegreesPerTrueDegrees = 1.0f;

    float bigFontSize = 5.0f;
    float littleFontSize = 3.5f;
    float lineWidth = 3.0f;

    CStr buffer = new(32);

    // The x-position of the font (depends on the number of characters in the heading)
    float fontx = 0;

    // What's the heading?
    FltPtr heading_mag= link_dataref_flt("sim/flightmodel/position/mag_psi",-1);
    //    FltPtr heading_true= link_dataref_flt("sim/flightmodel/position/psi",0);
    FltPtr track_mag= link_dataref_flt("sim/cockpit2/gauges/indicators/ground_track_mag_pilot",-1);
    FltPtr magnetic_variation= link_dataref_flt("sim/flightmodel/position/magnetic_variation",-1);

    IntP irs_mode = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      irs_mode = link_dataref_int("laminar/B738/irs/irs_mode");
    } else {
      irs_mode = link_dataref_int("xpserver/irs_mode");
      irs_mode.V = 2;
    }

    /* Draw integerized heading above center detent */
    // Convert the display heading to a string
    if ((heading_mag.V != FLT_MISS) && (track_mag.V != FLT_MISS) &&
	(magnetic_variation.V != FLT_MISS) && (irs_mode.V == 2)) {

      glPushMatrix();
      
      glTranslatef(centerX, centerY, 0);

      // Draw in gray
      glColor3ub(COLOR_GRAY35);
      glLineWidth( lineWidth*1.25f );

      // Set up the circle
      CircleEvaluator aCircle = new();
      aCircle.SetRadius(radius);
      aCircle.SetArcStartEnd(300,60);
      aCircle.SetDegreesPerPoint(5);
      aCircle.SetOrigin(0.0f, 0.0f);

      // Draw the circle
      glBegin(GL_TRIANGLE_FAN);
      glVertex2f(0,0);
      aCircle.Evaluate();
      glEnd();

      // Draw the center detent
      glColor3ub(COLOR_WHITE);
      glBegin(GL_LINE_LOOP);
      glVertex2f(0.0f,radius-2);
      glVertex2f(-3.0f,radius+1.5f);
      glVertex2f(3.0f,radius+1.5f);
      glEnd();

      // Draw Track line
      /*
      glColor3ub(COLOR_WHITE);
      glBegin(GL_LINES);
      glVertex2f(0.0f,0.0f);
      glVertex2f(0.0f,radius);
      glEnd();
      glBegin(GL_LINES);
      glVertex2f(-0.025f*radius,0.7f*radius);
      glVertex2f(0.025f*radius,0.7f*radius);
      glEnd();
      */

      buffer = sprintf( "%03d", (int) lroundf(track_mag.V) );
      fontx = -bigFontSize*1.5f;
  
      m_pFontManager.SetSize(m_Font, bigFontSize, bigFontSize );
      m_pFontManager.Print( fontx, radius+6.0f,buffer, m_Font ); 

      // Figure out the nearest heading that's a multiple of 10
      float nearestTen = (float)( (int) heading_mag.V - (int) heading_mag.V % 10);

      // Derotate by this offset
      glRotatef( -1.0f*(track_mag.V - nearestTen) * indicatorDegreesPerTrueDegrees,0,0,-1);

      // Now derotate by 40 "virtual" degrees
      glRotatef(-40*indicatorDegreesPerTrueDegrees,0,0,-1);

      // Now draw lines 5 virtual degrees apart around the perimeter of the circle
      for(int i_l = (int)((int) nearestTen - 40); i_l<= (int) nearestTen+40; i_l+=5)
	{
	  // The length of the tickmarks on the compass rose
	  float tickLength = 0;

	  // Make sure the display heading is between 0 and 360
	  int displayHeading = (int)( (int)((i_l+720)%360));

	  //printf("%i_l \n",displayHeading);

	  // If the heading is a multiple of ten, it gets a long tick
	  if(displayHeading%10==0)
	    {
	      tickLength = 4;

	      // Convert the display heading to a string
	      buffer = sprintf( "%d", displayHeading/10 );
	      if(displayHeading%30==0)
		{
		  if(displayHeading>=100)
		    fontx = -bigFontSize;
		  else
		    fontx = -bigFontSize/2;

		  m_pFontManager.SetSize(m_Font, bigFontSize, bigFontSize);
		  m_pFontManager.Print(fontx, radius-tickLength-bigFontSize-1, buffer, m_Font );
		}
	      else
		{
		  if(displayHeading>=100)
		    fontx = -littleFontSize;
		  else
		    fontx = -littleFontSize/2;

		  m_pFontManager.SetSize(m_Font, littleFontSize, littleFontSize);
		  m_pFontManager.Print(fontx, radius-tickLength-littleFontSize-1, buffer, m_Font );
		}

	    }
	  else // Otherwise it gets a short tick
	    tickLength = 3;

	  glLineWidth( lineWidth );
	  glBegin(GL_LINES);
	  glVertex2f(0,radius);
	  glVertex2f(0,radius-tickLength);
	  glEnd();

	  glRotatef(5.0f * indicatorDegreesPerTrueDegrees,0,0,-1);
	}

      glPopMatrix();

    } else {

      /* No Heading Data available */

      glPushMatrix();
      
      glColor3ub(COLOR_ORANGE);
      glLineWidth(lineWidth);

      glTranslatef(m_PhysicalSize.x/2.0f, 5.0f+0.5f*bigFontSize, 0);
      
      m_pFontManager.SetSize(m_Font, bigFontSize, bigFontSize );
      m_pFontManager.Print(-1.5f*bigFontSize, -0.5f*bigFontSize ,"HDG", m_Font ); 

      float ss = bigFontSize;
      glBegin(GL_LINE_LOOP);
      glVertex2f(-2.0f*ss,-ss);
      glVertex2f(2.0f*ss,-ss);
      glVertex2f(2.0f*ss,ss);
      glVertex2f(-2.0f*ss,ss);
      glEnd();
      
      glPopMatrix();

    }

  }

}
