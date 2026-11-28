// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737EICASHydQ.cpp,v $

  Copyright (C) 2002-2015 by:
  Original author:
  Michael De Feyter
  Contributors (in alphabetical order):
  Reto Stockli

  Last modification:
  Date:      $Date: 2015/10/12 $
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

public class B737EICASHydQ : GaugeComponent
{
    protected int currentEngine;

    public B737EICASHydQ()
    {
    printf("B737EICASHydQ constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 16;
    m_PhysicalSize.y = 8;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;

    currentEngine = 1;
  }

    public override void Render()
    {
    base.Render();

    float value = 0;

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));

    FltPtr engn_hydq1 = null!;
    FltPtr engn_hydq2 = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      engn_hydq1 = link_dataref_flt("laminar/B738/hydraulic/hyd_A_qty",2);
      engn_hydq2 = link_dataref_flt("laminar/B738/hydraulic/hyd_B_qty",2);
    } else {
      engn_hydq1 = link_dataref_flt("sim/cockpit2/hydraulics/indicators/hydraulic_fluid_ratio_1",-2);
      engn_hydq2 = link_dataref_flt("sim/cockpit2/hydraulics/indicators/hydraulic_fluid_ratio_2",-2);
    }
    //    FltPtr engn_hydq1_x737= link_dataref_flt("x737/systems/hydraulics/systemAHydqress",1);
    //    FltPtr engn_hydq2_x737= link_dataref_flt("x737/systems/hydraulics/systemBHydqress",1);

    /*
    if (acf_type == 1) {
      switch (currentEngine)
	{
	case 1: value = engn_hydq1_x737.V; break;
	case 2: value = engn_hydq2_x737.V; break;
	case 3: value = FLT_MISS; break;
	case 4: value = FLT_MISS; break;
	}	
    } else {
    */
      switch (currentEngine)
	{
	case 1: value = engn_hydq1.V; break;
	case 2: value = engn_hydq2.V; break;
	case 3: value = FLT_MISS; break;
	case 4: value = FLT_MISS; break;
	}	
      /*    } */

    if (value != FLT_MISS) {

      if ((acf_type == 2) || (acf_type == 3)) {
      } else {
	value *= 100.0f;
      }
	
      //float value = m_pDataSource.Engine_Hydraulic_Quantity[currentEngine-1];
      CStr buf = new(10);

      glMatrixMode(GL_MODELVIEW);
      glPushMatrix();

      glLineWidth(2.0f);
      glEnable(GL_LINE_SMOOTH);
      glColor3ub(COLOR_WHITE);

      // white rectangle containing the text
      glBegin(GL_LINE_LOOP);
      glVertex2f( 0, 0 );
      glVertex2f( 0, 8 );
      glVertex2f( 16, 8 );
      glVertex2f( 16, 0 );
      glEnd();

      // text
      m_pFontManager.SetSize(m_Font, 5, 5);
      buf = sprintf( "%.0f", value);
      m_pFontManager.Print(4, 2, buf, m_Font);

      glPopMatrix();

    }
  }

    public void setCurrentEngine(int engine)
    {
    currentEngine = engine;
  }

}
