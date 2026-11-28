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

public class B737PFDSpeedTicker : GaugeComponent
{

    public B737PFDSpeedTicker()
    {
    printf("B737PFDSpeedTicker constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 21;
    m_PhysicalSize.y = 18;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {
    // Call base class to setup viewport and projection
    base.Render();

    bool is_captain = (this.GetArg() == 0);

    float lineWidth = 3.0f;
    
    // Draw black background
    glColor3ub(COLOR_BLACK);
    // Rectangular part
    glRectd(0.0f,0.0f,18.0f,18.0f);
    // Triangular part
    glBegin(GL_TRIANGLES);
    glVertex2f(18.0f,7.0f);
    glVertex2f(21.0f,9.0f);
    glVertex2f(18.0f,11.0f);
    glEnd();

    // White border around background
    glColor3ub(COLOR_WHITE);
    glLineWidth(lineWidth);
    glBegin(GL_LINE_LOOP);
    glVertex2f(0.0f,0.0f);
    glVertex2f(0.0f,18.0f);
    glVertex2f(18.0f,18.0f);
    glVertex2f(18.0f,11.0f);
    glVertex2f(21.0f,9.0f);
    glVertex2f(18.0f,7.0f);
    glVertex2f(18.0f,0.0f);
    glEnd();

    // indicated air speed (knots)
    FltPtr speed_knots = null!;
    if (is_captain) {
      speed_knots = link_dataref_flt("sim/cockpit2/gauges/indicators/airspeed_kts_pilot",-1);
    } else {
      speed_knots = link_dataref_flt("sim/cockpit2/gauges/indicators/airspeed_kts_copilot",-1);
    }
    
    if (speed_knots.V != FLT_MISS) {

      float vtrans = 0;
      CStr buffer = new(12);
      buffer.Clear();

      // Speed for integer calculations
      int ias_int = (int)( (int)((int) speed_knots.V));
      float ias_flt = speed_knots.V;

      float ias1 = ias_flt;  // IAS last digit and floating point
      if (fabs(ias1)>=100.0f) {
	ias1 = ias1 - (float) (100*(int)(ias1/100.0f));
      }
      if (fabs(ias1)>=10.0f) {
	ias1 = ias1 - (float) (10*(int)(ias1/10.0f)); 
      }

      // The speed ticker doesn't display speeds < 30
      /*  if(ias_flt<30.0f)
	  {
	  ias_flt = 30.0f;
	  ias_int = (int)( 30);
	  } */

      // y position of the text (for easy changes)
      float fontHeight = 7.0f;
      float texty = m_PhysicalSize.y / 2 - fontHeight / 2;

      m_pFontManager.SetSize(m_Font, 6.0f, fontHeight);

      // Draw text in white
      glColor3ub(COLOR_WHITE);
  
      if(fabs(ias_flt)>=100.0f)
	{
	  // 100's
	  int hundred = (int)( (int)(abs(ias_int)/100));
	  int hundredup = (int)( (int)( 0));
	  int hundreddown = (int)( (int)( 0));
	  hundredup = (int)( (hundred+1)%10);
	  hundreddown = (int)( (hundred-1+10)%10);
	  // Figure vertical translation factor for the hundreds place based on 1s position
	  if ((ias_int-100*(int)(ias_int/100)) > 90) {
	    vtrans = -max(ias1 - 9.0f,0.0f)/1.0f * 2.0f * fontHeight;
	  } else {
	    vtrans = 0.0f;
	  }
	    
	  buffer = sprintf( "%i", hundred);
	  m_pFontManager.Print(2.0f, texty + vtrans, buffer, m_Font);

	  buffer = sprintf( "%i", hundredup);
	  m_pFontManager.Print(2.0f, texty + vtrans + fontHeight + fontHeight, buffer, m_Font);

	  buffer = sprintf( "%i", hundreddown);
	  m_pFontManager.Print(2.0f, texty + vtrans - fontHeight - fontHeight, buffer, m_Font);
	  
	  ias_int = (int)(ias_int-100*(int)(ias_int/100));
	}

      if(fabs(ias_flt)>10.0f)
	{
	  // 10's
	  int ten = (int)( (int)(abs(ias_int)/10));
	  int tenup = (int)( (int)( 0));
	  int tendown = (int)( (int)( 0));
	  tenup = (int)( (ten+1)%10);
	  tendown = (int)( (ten-1+10)%10);
	  // Figure vertical translation factor for the tens place based on 1s position
	  vtrans = -max(ias1 - 9.0f,0.0f)/1.0f * 2.0f * fontHeight;

	  //printf("%i %i %i %i %f \n",ias_int,ten,tenup,tendown,vtrans);
	  
	  buffer = sprintf( "%i", ten);
	  m_pFontManager.Print(6.5f, texty + vtrans, buffer, m_Font);

	  buffer = sprintf( "%i", tenup);
	  m_pFontManager.Print(6.5f, texty + vtrans + fontHeight + fontHeight, buffer, m_Font);

	  buffer = sprintf( "%i", tendown);
	  m_pFontManager.Print(6.5f, texty + vtrans - fontHeight - fontHeight, buffer, m_Font);

	  ias_int = (int)(ias_int-10*(int)(ias_int/10));
	}
 
      // 1's - the most complicated, since they scroll
      // Middle digit
      int three_one = (int)( (int)(abs(ias_int)));
      // Now figure out the digits above and below
      int five_one = (int)( (int)((three_one+2)%10));
      int four_one = (int)( (int)((three_one+1)%10));
      int two_one = (int)( (int)((three_one - 1 + 10)%10));
      int one_one = (int)( (int)((three_one - 2 + 10)%10));

      // Figure out the Speed translation factor for the one's place
      glTranslated(0, -1*(fabs(ias_flt) - (int)fabs(ias_flt))*fontHeight, 0);
  
      // Display all of the digits
      buffer = sprintf( "%i", five_one);
      m_pFontManager.Print(11.0f, texty+fontHeight*2+fontHeight/5, buffer, m_Font);
      
      buffer = sprintf( "%i", four_one);
      m_pFontManager.Print(11.0f, texty+fontHeight+fontHeight/10, buffer, m_Font);
      
      buffer = sprintf( "%i", three_one);
      m_pFontManager.Print(11.0f, texty, buffer, m_Font);
      
      if (ias_flt >= 1.0f) {
	buffer = sprintf( "%i", two_one);
	m_pFontManager.Print(11.0f, texty-fontHeight-fontHeight/10, buffer, m_Font);
	
	buffer = sprintf( "%i", one_one);
	m_pFontManager.Print(11.0f, texty-fontHeight*2-fontHeight/5, buffer, m_Font);
      }
      
    }
  }

}
