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

public class B737PFDAltitudeTicker : GaugeComponent
{

    public B737PFDAltitudeTicker()
    {
    printf("B737PFDAltitudeTicker constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 28;
    m_PhysicalSize.y = 18;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {
    // Call base class to setup viewport and projection
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
    bool is_captain = (this.GetArg() == 0);

    float lineWidth = 3.0f;
 
    // Draw black background
    glLineWidth(lineWidth);
    glColor3ub(COLOR_BLACK);
    // Rectangular part
    glRectd(3.5f,0.0f,28.0f,18.0f);
    // Triangular part
    glBegin(GL_TRIANGLES);
    glVertex2f(0.0f,9.0f);
    glVertex2f(3.5f,6.0f);
    glVertex2f(3.5f,12.0f);
    glEnd();

    // White border around background
    glLineWidth(lineWidth);
    glColor3ub(COLOR_WHITE);
    glBegin(GL_LINE_LOOP);
    glVertex2f(0.0f,9.0f);
    glVertex2f(3.5f,12.0f);
    glVertex2f(3.5f,18.0f);
    glVertex2f(28.0f,18.0f);
    glVertex2f(28.0f,0.0f);
    glVertex2f(3.5f,0.0f);
    glVertex2f(3.5f,6.0f);
    glEnd();

    // Get the barometric altitude (feet)
    FltPtr pressure_altitude = null!;
    if (is_captain) {
      pressure_altitude = link_dataref_flt("sim/cockpit2/gauges/indicators/altitude_ft_pilot",0);
    } else {
      pressure_altitude = link_dataref_flt("sim/cockpit2/gauges/indicators/altitude_ft_copilot",0);
    }

    if (pressure_altitude.V != FLT_MISS) {

      float vtrans = 0;
      
      
      CStr buffer = new(10);
      buffer.Clear();

      int alt = (int)( (int)((int) pressure_altitude.V));
      bool negative = (alt < 0);

      // last two digitis (10s and 1s) of altitude
      int alt100 = (int)( (int)(abs(alt)%100));
      //int alt100 = (int)( (int)(alt%100));
     
      // y position of the text (for easy changes)
      float bigFontHeight = 8.0f;
      float littleFontHeight = 6.5f;
      float texty = m_PhysicalSize.y / 2 - bigFontHeight / 2;

      m_pFontManager.SetSize(m_Font, 6.0f, bigFontHeight);

      //printf("%f %i \n",pressure_altitude.V,alt);
      
      // Draw text in white
      glColor3ub(COLOR_WHITE);

      // 100000's: Space Shuttle: don't draw for now
      if(abs(alt) >= 100000)
	{
	  /*
	  buffer = sprintf( "%i", abs(alt)/10000);
	  m_pFontManager.Print(5.0f, texty, buffer, m_Font);
	  */
	  alt = (int)(alt-100000*(int)(alt/100000));
	}
      // 10000's
      if(abs(alt) >= 9980)
	{
	  int tenthousand = (int)( (int)(abs(alt)/10000));
	  int tenthousandup = (int)( (int)((tenthousand+1)%10));
	  int tenthousanddown = (int)( (int)((tenthousand-1+10)%10));
	  
	  // Figure out the Altitude vertical translation factor for the tenthousands place
	  // based on 10s and 1s position in the 80-100 range if we are below a 1000s switch
	  if ((abs(alt)%10000) > 9900) {
	    vtrans = -max((float)(alt100) - 80.0f,0.0f)/20.0f * 2.0f * bigFontHeight;
	  } else {
	    vtrans = 0.0f;
	  }
	  
	  buffer = sprintf( "%i", tenthousand);
	  m_pFontManager.Print(5.0f, texty + vtrans, buffer, m_Font);
	  
	  buffer = sprintf( "%i", tenthousandup);
	  m_pFontManager.Print(5.0f, texty + vtrans + bigFontHeight + bigFontHeight, buffer, m_Font);
	  
	  buffer = sprintf( "%i", tenthousanddown);
	  m_pFontManager.Print(5.0f, texty + vtrans - bigFontHeight - bigFontHeight, buffer, m_Font);

	  
	}
      else // draw a green square if positive or - if negative
	{
	  if (negative) {
	    buffer = sprintf( "-");
	    m_pFontManager.Print(5.0f, texty + bigFontHeight/10.0f, buffer, m_Font);
	  } else {
	    if(abs(alt) < 9980) {
	      /* do only draw the square if 9980 and below, else we fill the still present 1 of 10000 */
	      glColor3ub(COLOR_GREEN);
	      glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
	      glBegin(GL_POLYGON);
	      glVertex2f(4.0f,texty);
	      glVertex2f(4.0f,texty + bigFontHeight);
	      glVertex2f(8.0f,texty + bigFontHeight);
	      glVertex2f(8.0f,texty);
	      glVertex2f(4.0f,texty);
	      glEnd();
	    }
	  }
	}
  
      glColor3ub(COLOR_WHITE);
      // 1000's
      alt = (int)(alt-10000*(int)(alt/10000));
      int thousand = (int)( (int)(abs(alt)/1000));
      int thousandup = (int)( (int)( 0));
      int thousanddown = (int)( (int)( 0));
      if (negative) {
	thousandup = (int)( (thousand-1+10)%10);
	thousanddown = (int)( (thousand+1)%10);
      } else {
	thousandup = (int)( (thousand+1)%10);
	thousanddown = (int)( (thousand-1+10)%10);
      }
      
      // Figure out the Altitude vertical translation factor for the thousands place
      // based on 10s and 1s position in the 80-100 range if we are below a 1000s switch
      if ((abs(alt)-1000*(int)(abs(alt)/1000)) > 900) {
	vtrans = -max((float)(alt100) - 80.0f,0.0f)/20.0f * 2.0f * bigFontHeight;
      } else {
	vtrans = 0.0f;
      }

      if (negative) vtrans = -vtrans;
      
      buffer = sprintf( "%i", thousand);
      m_pFontManager.Print(9.5f, texty + vtrans, buffer, m_Font);

      buffer = sprintf( "%i", thousandup);
      m_pFontManager.Print(9.5f, texty + vtrans + bigFontHeight + bigFontHeight, buffer, m_Font);

      buffer = sprintf( "%i", thousanddown);
      m_pFontManager.Print(9.5f, texty + vtrans - bigFontHeight - bigFontHeight, buffer, m_Font);

      // The 100's, 10's, and 1's are drawn in a smaller size
      m_pFontManager.SetSize(m_Font, 5.0f, littleFontHeight);
      texty = m_PhysicalSize.y / 2 - littleFontHeight / 2;
  
      // 100's      
      alt = (int)(alt-1000*(int)(alt/1000));
      int hundred = (int)( (int)(abs(alt)/100));

      int hundredup = (int)( (int)( 0));
      int hundreddown = (int)( (int)( 0));
      if (negative) {
	hundredup = (int)( (hundred-1+10)%10);
	hundreddown = (int)( (hundred+1)%10);
      } else {
	hundredup = (int)( (hundred+1)%10);
	hundreddown = (int)( (hundred-1+10)%10);
      }
      // Figure out the Altitude vertical translation factor for the hundreds place
      // based on 10s and 1s position in the 80-100 range
      vtrans = -max((float) (alt100)  - 80.0f,0.0f)/20.0f * 2.0f * littleFontHeight;

      if (negative) vtrans = -vtrans;
      
      buffer = sprintf( "%i", hundred);
      m_pFontManager.Print(15.0f, texty + vtrans, buffer, m_Font);

      buffer = sprintf( "%i", hundredup);
      m_pFontManager.Print(15.0f, texty + vtrans + littleFontHeight + littleFontHeight, buffer, m_Font);

      buffer = sprintf( "%i", hundreddown);
      m_pFontManager.Print(15.0f, texty + vtrans - littleFontHeight - littleFontHeight, buffer, m_Font);

      // The 10's and 1's position (which is always 0) scroll based on altitude
      // We use three digits for the tens position, high, middle, and low
      // Note that the tens digit is always a multiple of 2      
      alt = (int)(alt100);
      int middle_ten = (int)( (int)(abs(alt) / 10));

      bool roundupnine = false;
  
      switch(middle_ten)
	{
	case 1:
	  middle_ten = (int)( 2);
	  break;
	case 3:
	  middle_ten = (int)( 4);
	  break;
	case 5:
	  middle_ten = (int)( 6);
	  break;
	case 7:
	  middle_ten = (int)( 8);
	  break;
	case 9:
	  middle_ten = (int)( 0);
	  roundupnine = true;
	  break;
	}

      // Figure out the translation for the tens and ones position
      float vertTranslation = 0;

      if(middle_ten!=0)
	vertTranslation = (middle_ten*10 - (float)abs(alt))/20*littleFontHeight;
      else
	{
	  if(roundupnine==true)
	    vertTranslation = (100 - (float)abs(alt))/20*littleFontHeight;
	  else
	    vertTranslation = (0 - (float)abs(alt))/20*littleFontHeight;
	}

      if (negative) vertTranslation = -vertTranslation;
      
      glTranslated(0, vertTranslation, 0);

      // Now figure out the digits above and below
      int top_ten = (int)( (int)( 0));
      int bottom_ten = (int)( (int)( 0));

      if ((abs(pressure_altitude.V) < 20.0f) && (middle_ten == 0)) {
	  top_ten = (int)( 2);
	  bottom_ten = (int)( 2);
      } else {
	if (negative) {
	  top_ten = (int)( (middle_ten - 2 + 10)%10);
	  bottom_ten = (int)( (middle_ten+2)%10);
	} else {
	  top_ten = (int)( (middle_ten+2)%10);
	  bottom_ten = (int)( (middle_ten - 2 + 10)%10);
	}
      }
     
      // Display all of the digits
      buffer = sprintf( "%i", top_ten);
      m_pFontManager.Print(19.0f, texty + littleFontHeight + littleFontHeight/10, buffer, m_Font);
      m_pFontManager.Print(23.0f, texty + littleFontHeight + littleFontHeight/10, "0", m_Font);

      buffer = sprintf( "%i", middle_ten);
      m_pFontManager.Print(19.0f, texty, buffer, m_Font);
      m_pFontManager.Print(23.0f, texty, "0", m_Font);

      buffer = sprintf( "%i", bottom_ten);
      m_pFontManager.Print(19.0f, texty + -1*littleFontHeight - littleFontHeight/10, buffer, m_Font);
      m_pFontManager.Print(23.0f, texty + -1*littleFontHeight - littleFontHeight/10, "0", m_Font);

    }
  }

}
