// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).
// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.
// SPDX-License-Identifier: GPL-3.0-or-later
/*=========================================================================

  OpenGC - The Open Source Glass Cockpit Project
  Please see our web site at http://www.opengc.org
  
  Module:  $RCSfile: ogcB737MapModeExpanded.cpp,v $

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

public class B737NAVDrawStations : NavComponent
{

    public B737NAVDrawStations()
    {
    printf("B737NAVDrawStations constructed\n");
  
    m_Font = m_pFontManager.LoadDefaultFont();

    m_NAVGauge = null;
    
  }

    public override void Render()
    {
    base.Render();

    int acf_type = (int)( (int)(m_pDataSource.GetAcfType()));
  
    bool is_captain = (this.GetArg() == 0);

    bool mapCenter = m_NAVGauge.GetMapCenter();
    int mapMode = (int)( (int)(m_NAVGauge.GetMapMode()));
    float mapRange = m_NAVGauge.GetMapRange();
 
    // define geometric stuff
    float fontSize = 4.0f * m_PhysicalSize.x / 150.0f;
    float lineWidth = 3.0f;

    int i = (int)( (int)( 0));
    
    float dtor = 0.0174533f; /* radians per degree */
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

    // Get information on what dynamic information we display on NAV MAP
 
    // Where is the aircraft?
    float aircraftLon = m_NAVGauge.GetMapCtrLon();
    float aircraftLat = m_NAVGauge.GetMapCtrLat();
   
    // What's the heading?
    float heading_map =  m_NAVGauge.GetMapHeading();
    FltPtr magnetic_variation= link_dataref_flt("sim/flightmodel/position/magnetic_variation",-1);
   
    // IntP nav_shows_data = null!;
    // IntP nav_shows_pos = null!;
    IntP nav_shows_apt = null!;
    IntP nav_shows_fix = null!;
    IntP nav_shows_vor = null!;
    IntP nav_shows_ndb = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (is_captain) {
	nav_shows_fix = link_dataref_int("laminar/B738/EFIS/EFIS_fix_on");
	nav_shows_apt = link_dataref_int("laminar/B738/EFIS/EFIS_airport_on");
	nav_shows_vor = link_dataref_int("laminar/B738/EFIS/EFIS_vor_on");
	nav_shows_ndb = link_dataref_int("laminar/B738/EFIS/EFIS_vor_on");
      } else {
	nav_shows_fix = link_dataref_int("laminar/B738/EFIS/fo/EFIS_fix_on");
	nav_shows_apt = link_dataref_int("laminar/B738/EFIS/fo/EFIS_airport_on");
	nav_shows_vor = link_dataref_int("laminar/B738/EFIS/fo/EFIS_vor_on");
	nav_shows_ndb = link_dataref_int("laminar/B738/EFIS/fo/EFIS_vor_on");
      }
    } else if (acf_type == 1) {
      nav_shows_vor = link_dataref_int("x737/cockpit/EFISCTRL_0/STA_on");
      nav_shows_ndb = link_dataref_int("x737/cockpit/EFISCTRL_0/STA_on");
      nav_shows_fix = link_dataref_int("x737/cockpit/EFISCTRL_0/WPT_on");
      nav_shows_apt = link_dataref_int("x737/cockpit/EFISCTRL_0/ARPT_on");
      // nav_shows_data = link_dataref_int("x737/cockpit/EFISCTRL_0/DATA_on");
      // nav_shows_pos = link_dataref_int("x737/cockpit/EFISCTRL_0/POS_on");
    } else {
      if (is_captain) {
	nav_shows_vor = link_dataref_int("sim/cockpit2/EFIS/EFIS_vor_on");
	nav_shows_fix = link_dataref_int("sim/cockpit2/EFIS/EFIS_fix_on");
	nav_shows_apt = link_dataref_int("sim/cockpit2/EFIS/EFIS_airport_on");
	nav_shows_ndb = link_dataref_int("sim/cockpit2/EFIS/EFIS_vor_on");
      } else {
	nav_shows_vor = link_dataref_int("sim/cockpit2/EFIS/EFIS_vor_on_copilot");
	nav_shows_fix = link_dataref_int("sim/cockpit2/EFIS/EFIS_fix_on_copilot");
	nav_shows_apt = link_dataref_int("sim/cockpit2/EFIS/EFIS_airport_on_copilot");
	nav_shows_ndb = link_dataref_int("sim/cockpit2/EFIS/EFIS_vor_on_copilot");
      }
    }

    IntP efis1_selector = null!;      
    IntP efis2_selector = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (is_captain) {
	efis1_selector = link_dataref_int("laminar/B738/EFIS_control/capt/vor1_off_pos");
	efis2_selector = link_dataref_int("laminar/B738/EFIS_control/capt/vor2_off_pos");
      } else {
	efis1_selector = link_dataref_int("laminar/B738/EFIS_control/fo/vor1_off_pos");
	efis2_selector = link_dataref_int("laminar/B738/EFIS_control/fo/vor2_off_pos");
      }
    } else {
      if (is_captain) {
	efis1_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_1_selection_pilot");
	efis2_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_2_selection_pilot");
      } else {
	efis1_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_1_selection_copilot");
	efis2_selector = link_dataref_int("sim/cockpit2/EFIS/EFIS_2_selection_copilot");
      }
    }
    
    BytePtr nav1_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/nav1_nav_id",150,-1);
    BytePtr nav2_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/nav2_nav_id",150,-1);
    BytePtr adf1_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/adf1_nav_id",150,-1);
    BytePtr adf2_name= link_dataref_byte_arr("sim/cockpit2/radios/indicators/adf2_nav_id",150,-1);

    // The input coordinates are in lon/lat, so we have to rotate against true heading
    // despite the NAV display is showing mag heading
    if ((heading_map != FLT_MISS) && (magnetic_variation.V != FLT_MISS)) {
   
      // plot map options
      m_pFontManager.SetSize( m_Font, 0.75f*fontSize, 0.75f*fontSize );
      if (nav_shows_apt.V == 1) {
	glColor3ub(COLOR_BLACK);
        glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
	glBegin(GL_POLYGON);
	glVertex2f(0,m_PhysicalSize.y*0.380f);
	glVertex2f(0,m_PhysicalSize.y*0.420f);
	glVertex2f(m_PhysicalSize.x*0.100f,m_PhysicalSize.y*0.420f);
	glVertex2f(m_PhysicalSize.x*0.100f,m_PhysicalSize.y*0.380f);
	glEnd();
	glColor3ub(COLOR_LIGHTBLUE);
	m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.388f , "ARPT", m_Font );
      }
      if (nav_shows_fix.V == 1) {
	glColor3ub(COLOR_BLACK);
        glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
	glBegin(GL_POLYGON);
	glVertex2f(0,m_PhysicalSize.y*0.340f);
	glVertex2f(0,m_PhysicalSize.y*0.380f);
	glVertex2f(m_PhysicalSize.x*0.100f,m_PhysicalSize.y*0.380f);
	glVertex2f(m_PhysicalSize.x*0.100f,m_PhysicalSize.y*0.340f);
	glEnd();
	glColor3ub(COLOR_LIGHTBLUE);
	m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.348f , "WPT", m_Font );
      }
      if ((nav_shows_vor.V == 1) || (nav_shows_ndb.V == 1)) {
	glColor3ub(COLOR_BLACK);
        glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
	glBegin(GL_POLYGON);
	glVertex2f(0,m_PhysicalSize.y*0.300f);
	glVertex2f(0,m_PhysicalSize.y*0.340f);
	glVertex2f(m_PhysicalSize.x*0.100f,m_PhysicalSize.y*0.340f);
	glVertex2f(m_PhysicalSize.x*0.100f,m_PhysicalSize.y*0.300f);
	glEnd();
	glColor3ub(COLOR_LIGHTBLUE);
 	m_pFontManager.Print( m_PhysicalSize.x*0.013f, m_PhysicalSize.y*0.308f , "STA", m_Font );
      }

      glTranslatef(m_PhysicalSize.x*acf_x, m_PhysicalSize.y*acf_y, 0.0f);
      glRotatef(heading_map - magnetic_variation.V, 0, 0, 1);

      // glPushMatrix();
      // glTranslatef(20.0f,0,0);
      // glColor3ub(COLOR_RED);
      // glBegin(GL_POLYGON);
      // glVertex2f(-1.5f, -1.5f);
      // glVertex2f(1.5f, -1.5f);
      // glVertex2f(1.5f, 1.5f);
      // glVertex2f(-1.5f, 1.5f);
      // glEnd();
      // glPopMatrix();
  
      /* valid coordinates ? */
      if ((aircraftLon >= -180.0f) && (aircraftLon <= 180.0f) && (aircraftLat >= -90.0f) && (aircraftLat <= 90.0f)) {
        
	// Set up circle for small symbols
	CircleEvaluator aCircle = new();
	aCircle.SetArcStartEnd(0,360);
	aCircle.SetDegreesPerPoint(10);

	float northing = 0;
	float easting = 0;
	float lon = 0;
	float lat = 0;
	float xPos = 0;
	float yPos = 0;
	float xPosR = 0;
	float yPosR = 0;
	float sideL = 0;
	float sideR = 0;
		  
	// calculate physical position on heading rotated nav map
	float rotateRad = -1.0f * (heading_map - magnetic_variation.V) * dtor;
 
	// Shift center and rotate about heading
	glMatrixMode(GL_MODELVIEW);
	glPushMatrix();
 
	// calculate approximate lon/lat range to search for given selected map range
	int nlat = (int)( (int)(ceil(mapRange * 1852.0f / (2.0f * 3.141592f * 6378137.0f) * 360.0f)));
	int nlon = (int)( (int)( 0));
	if (fabs(aircraftLat) < 89.5f) {
	  nlon = (int)(ceil(mapRange * 1852.0f / (2.0f * 3.141592f * 6378137.0f) * 360.0f / 
		      cos(aircraftLat * 0.0174533f)));
	} else {
	  // north/south pole: span full longitude range
	  nlon = (int)( 180);
	}

	float aircraftLon2 = 0;
	float aircraftLat2 = 0;
      
	// define overall symbol size (for DME, FIX, VOR, APT etc.)
	// this scale gives the radius of the symbol in physical units
	float ss = m_PhysicalSize.y*0.02f;

	for (int la=-nlat; la <=nlat; la++) {
	  for (int lo=-nlon; lo <=nlon; lo++) {

	    aircraftLon2 = aircraftLon + (float) lo;
	    aircraftLat2 = aircraftLat + (float) la;

	    // only display Fixes with a map range <= 40 nm
	    if ((nav_shows_fix.V == 1) && (mapRange <= 40.0f)) {

	      //----------Fixes-----------
	  
	      /*
		    
		var pFixList = m_pNavDatabase.GetFixList();
	      */

	      
	      
	      var pFixHash = m_pNavDatabase.GetFixHash();
	      var pFixList = pFixHash.GetListAtLatLon(aircraftLat2,aircraftLon2);

	      foreach (var fixIt in pFixList) {

		lon = fixIt.GetDegreeLon();
		lat = fixIt.GetDegreeLat();

		// convert to azimuthal equidistant coordinates with acf in center
		lonlat2gnomonic(lon, lat, out easting, out northing, aircraftLon, aircraftLat);

		// Compute physical position relative to acf center on screen
		yPos = -northing / 1852.0f / mapRange * map_size; 
		xPos = easting / 1852.0f  / mapRange * map_size;
		    
		// Only draw the Fix if it's visible within the rendering area
		if ( sqrt(xPos*xPos + yPos*yPos) < map_size) {

		  // check for float matches of coordinates within the list
		  // do not draw over existing Fix
		  bool taken = false;
		  foreach (var iter in pFixList) { if (iter == fixIt) break;
		    if ((iter.GetDegreeLon() == lon) && iter.GetDegreeLat() == lat) {
		      taken = true;
		    }
		  }
    
		  xPosR = cos(rotateRad) * xPos + sin(rotateRad) * yPos;
		  yPosR = -sin(rotateRad) * xPos + cos(rotateRad) * yPos;
		  
		  sideL = (xPosR + 0.95f * map_size) * (-0.25f * map_size - 0.75f * map_size) -
		    (yPosR - 0.75f * map_size) * (-0.15f * map_size + 0.75f * map_size);
		  sideR = (xPosR - 0.95f * map_size) * (-0.25f * map_size - 0.75f * map_size) -
		    (yPosR - 0.75f * map_size) * (0.15f * map_size - 0.75f * map_size);
		  
		  // Only draw the Fix if it is in the upper section of the screen
		  if ((sideL <= 0.0f) && (sideR >= 0.0f) && (!taken)) {
		
		    // We're going to be clever and "derotate" each label
		    // by the heading, so that everything appears upright despite
		    // the global rotation. This makes all of the labels appear at
		    // 0,0 in the local coordinate system
		    glPushMatrix();
		  
		    glTranslatef(xPos, yPos, 0.0f);
		    glRotatef(-1.0f * (heading_map - magnetic_variation.V), 0, 0, 1);
		  
		    /* small triangle: light blue */
		    float ss2 = 0.40f*ss;
		    for (i=0;i<2;i++) {
		      if (i==0) {
			glColor3ub(COLOR_BLACK);
			glLineWidth(lineWidth*2.0f);
		      } else {
			glColor3ub(COLOR_LIGHTBLUE);
			glLineWidth(lineWidth);
		      }
		      glBegin(GL_LINE_LOOP);
		      glVertex2f(-ss2, -1.0f*ss2);
		      glVertex2f(ss2, -1.0f*ss2);
		      glVertex2f(0.0f, 1.0f*ss2);
		      glEnd();
		      m_pFontManager.SetSize(m_Font, 0.65f*fontSize, 0.65f*fontSize);
		      if (i==0) {
			m_pFontManager.Print(1.35f*ss2,-2.85f*ss2, fixIt.GetIdentification(), m_Font);
		      } else {
			m_pFontManager.Print(1.25f*ss2,-2.75f*ss2, fixIt.GetIdentification(), m_Font);
		      }
		    }
		  
		    glPopMatrix();

		  
		  }
		}
	      }

	    }

	    //----------Navaids-----------

	    /*
	      
	      var pNavList = m_pNavDatabase.GetNavaidList();
	    */

	    
	    var pNavHash = m_pNavDatabase.GetNavaidHash();
	    var pNavList = pNavHash.GetListAtLatLon(aircraftLat2,aircraftLon2);

	    foreach (var navIt in pNavList) {

	      lon = navIt.GetDegreeLon();
	      lat = navIt.GetDegreeLat();
	      
	      // convert to azimuthal equidistant coordinates with acf in center
	      lonlat2gnomonic(lon, lat, out easting, out northing, aircraftLon, aircraftLat);

	      // Compute physical position relative to acf center on screen
	      yPos = -northing / 1852.0f / mapRange * map_size; 
	      xPos = easting / 1852.0f  / mapRange * map_size;
		    
	      // Only draw the NAV if it's visible within the rendering area
	      if ( sqrt(xPos*xPos + yPos*yPos) < map_size) {

		xPosR = cos(rotateRad) * xPos + sin(rotateRad) * yPos;
		yPosR = -sin(rotateRad) * xPos + cos(rotateRad) * yPos;

		sideL = (xPosR + 0.95f * map_size) * (-0.25f * map_size - 0.75f * map_size) -
		  (yPosR - 0.75f * map_size) * (-0.15f * map_size + 0.75f * map_size);
		sideR = (xPosR - 0.95f * map_size) * (-0.25f * map_size - 0.75f * map_size) -
		  (yPosR - 0.75f * map_size) * (0.15f * map_size - 0.75f * map_size);

		// Only draw the nave if it is in the upper section of the screen
		if ((sideL <= 0.0f) && (sideR >= 0.0f)) {

		  int type = (int)( (int)(navIt.GetNavaidType()));

		  bool station_selected = false;
		  if (((((efis1_selector.V == -1) && ((acf_type == 2) || (acf_type == 3))) ||
			((efis1_selector.V == 1) && ((acf_type != 2) && (acf_type != 3))))
		       && (strcmp( adf1_name,navIt.GetIdentification()) == 0)) || 
		      ((((efis1_selector.V == 1) && ((acf_type == 2) || (acf_type == 3))) ||
			((efis1_selector.V == 2) && ((acf_type != 2) && (acf_type != 3))))
		       && (strcmp( nav1_name,navIt.GetIdentification()) == 0)) ||
		      ((((efis2_selector.V == -1) && ((acf_type == 2) || (acf_type == 3))) ||
			((efis2_selector.V == 1) && ((acf_type != 2) && (acf_type != 3))))
		       && (strcmp( adf2_name,navIt.GetIdentification()) == 0)) || 
		      ((((efis2_selector.V == 1) && ((acf_type == 2) || (acf_type == 3))) ||
			((efis2_selector.V == 2) && ((acf_type != 2) && (acf_type != 3))))
		       && (strcmp( nav2_name,navIt.GetIdentification()) == 0)))
		    station_selected = true;

		  if (((nav_shows_ndb.V == 1) || (nav_shows_vor.V == 1)) &&
		      ((type == 2) || (type == 3) || (type == 12) || (type == 13))) {

		    // We're going to be clever and "derotate" each label
		    // by the heading, so that everything appears upright despite
		    // the global rotation. This makes all of the labels appear at
		    // 0,0 in the local coordinate system
		    glPushMatrix();

		    glTranslatef(xPos, yPos, 0.0f);
		    glRotatef(-1.0f * (heading_map - magnetic_variation.V), 0, 0, 1);

		    for (i=0;i<2;i++) {
      
		      if (type == 2) {
			/* NDB: two circles violet */
			if (i==0) {
			  glColor3ub(COLOR_BLACK);
			  glLineWidth(lineWidth*2.0f);
			} else {
			  if (station_selected) {
			    glColor3ub(COLOR_GREEN);
			  } else {
			    glColor3ub(COLOR_VIOLET);
			  }
			  glLineWidth(lineWidth);
			}
			aCircle.SetRadius(ss);
			aCircle.SetOrigin(0.0f, 0.0f);
			glBegin(GL_LINE_LOOP);
			aCircle.Evaluate();
			glEnd();
			
			aCircle.SetRadius(0.5f*ss);
			aCircle.SetOrigin(0.0f,0.0f);
			glBegin(GL_LINE_LOOP);
			aCircle.Evaluate();
			glEnd();
		      } else if (type == 3) {
			// VOR: six point polygon light blue
			float ss3 = 0.65f*ss;
			if (i==0) {
			  glColor3ub(COLOR_BLACK);
			  glLineWidth(lineWidth*2.0f);
			} else {
			  if (station_selected) {
			    glColor3ub(COLOR_GREEN);
			  } else {
			    glColor3ub(COLOR_LIGHTBLUE);
			  }
			  glLineWidth(lineWidth);
			}
			glBegin(GL_LINE_LOOP);
			glVertex2f(-0.5f*ss3, -0.866f*ss3);
			glVertex2f(0.5f*ss3, -0.866f*ss3);
			glVertex2f(ss3, 0.0f);
			glVertex2f(0.5f*ss3, 0.866f*ss3);
			glVertex2f(-0.5f*ss3, 0.866f*ss3);
			glVertex2f(-ss3, 0.0f);
			glEnd();
		      } else {
			// DME or DME part of VOR/VORTAC: add three radial boxes to VOR symbol
			float ss4 = 0.65f*ss;
			if (i==0) {
			  glColor3ub(COLOR_BLACK);
			  glLineWidth(lineWidth*2.0f);
			} else {
			  if (station_selected) {
			    glColor3ub(COLOR_GREEN);
			  } else {
			    glColor3ub(COLOR_LIGHTBLUE);
			  }
			  glLineWidth(lineWidth);
			}		       
			glBegin(GL_LINE_LOOP);
			glVertex2f(-0.5f*ss4, -0.866f*ss4);
			glVertex2f(0.5f*ss4, -0.866f*ss4);
			glVertex2f(ss4, 0.0f);
			glVertex2f(0.5f*ss4, 0.866f*ss4);
			glVertex2f(-0.5f*ss4, 0.866f*ss4);
			glVertex2f(-ss4, 0.0f);
			glEnd();
			glBegin(GL_LINE_STRIP);
			glVertex2f(-0.5f*ss4, -0.866f*ss4);
			glVertex2f(-0.5f*ss4, -1.732f*ss4);
			glVertex2f(0.5f*ss4, -1.732f*ss4);
			glVertex2f(0.5f*ss4, -0.866f*ss4);
			glEnd();
			glBegin(GL_LINE_STRIP);
			glVertex2f(ss4, 0.0f);
			glVertex2f(1.75f*ss4, 0.433f*ss4);
			glVertex2f(1.25f*ss4, 1.366f*ss4);
			glVertex2f(0.5f*ss4, 0.866f*ss4);
			glEnd();
			glBegin(GL_LINE_STRIP);
			glVertex2f(-0.5f*ss4, 0.866f*ss4);
			glVertex2f(-1.25f*ss4, 1.366f*ss4);
			glVertex2f(-1.75f*ss4, 0.433f*ss4);
			glVertex2f(-ss4, 0.0f);
			glEnd();
			
		      }

		      m_pFontManager.SetSize(m_Font, 0.65f*fontSize, 0.65f*fontSize);
		      if (i==0) {
			m_pFontManager.Print(1.35f*ss,-1.85f*ss, navIt.GetIdentification(), m_Font);
		      } else {
			m_pFontManager.Print(1.25f*ss,-1.75f*ss, navIt.GetIdentification(), m_Font);
		      }

		    }
	
		    glPopMatrix();
		  }
		}
	      }
	    }

	    //----------Airports-----------

	    if (nav_shows_apt.V == 1) {

	      
	      var pAptHash = m_pNavDatabase.GetAirportHash();
	      var pAptList = pAptHash.GetListAtLatLon(aircraftLat2,aircraftLon2);

	      /*
		
		var pAptList = m_pNavDatabase.GetAirportList();
	      */

	      foreach (var aptIt in pAptList) {
						
		lon = aptIt.GetDegreeLon();
		lat = aptIt.GetDegreeLat();

		// convert to azimuthal equidistant coordinates with acf in center
		lonlat2gnomonic(lon, lat, out easting, out northing, aircraftLon, aircraftLat);

		// Compute physical position relative to acf center on screen
		yPos = -northing / 1852.0f / mapRange * map_size; 
		xPos = easting / 1852.0f  / mapRange * map_size;
		    
		// Only draw the airport if it's visible within the rendering area
		if ( sqrt(xPos*xPos + yPos*yPos) < map_size) {

		  xPosR = cos(rotateRad) * xPos + sin(rotateRad) * yPos;
		  yPosR = -sin(rotateRad) * xPos + cos(rotateRad) * yPos;

		  sideL = (xPosR + 0.95f * map_size) * (-0.25f * map_size - 0.75f * map_size) -
		    (yPosR - 0.75f * map_size) * (-0.15f * map_size + 0.75f * map_size);
		  sideR = (xPosR - 0.95f * map_size) * (-0.25f * map_size - 0.75f * map_size) -
		    (yPosR - 0.75f * map_size) * (0.15f * map_size - 0.75f * map_size);

		  // Only draw the APT if it is in the upper section of the screen
		  if ((sideL <= 0.0f) && (sideR >= 0.0f)) {

		    // printf("APT: %s %f %f \n",aptIt.GetIdentification(),lon,lat);

		    // We're going to be clever and "derotate" each label
		    // by the heading, so that everything appears upright despite
		    // the global rotation. This makes all of the labels appear at
		    // 0,0 in the local coordinate system
		    glPushMatrix();

		    glTranslatef(xPos, yPos, 0.0f);
		    glRotatef(-1.0f * (heading_map - magnetic_variation.V), 0, 0, 1);

		    // Airports are light blue 
		    for (i=0;i<2;i++) {
		      if (i==0) {
			glColor3ub(COLOR_BLACK);
			glLineWidth(lineWidth*2.0f);
		      } else {
			glColor3ub(COLOR_LIGHTBLUE);
			glLineWidth(lineWidth);
		      }		       
		      aCircle.SetRadius(ss);
		      aCircle.SetOrigin(0.0f, 0.0f);
		      glBegin(GL_LINE_LOOP);
		      aCircle.Evaluate();
		      glEnd();
		      m_pFontManager.SetSize(m_Font, 0.65f*fontSize, 0.65f*fontSize);
		      if (i==0) {
			m_pFontManager.Print(1.35f*ss,-1.85f*ss, aptIt.GetIdentification(), m_Font);
		      } else {
			m_pFontManager.Print(1.25f*ss,-1.75f*ss, aptIt.GetIdentification(), m_Font);
		      }
		    }
		    
		    glPopMatrix();

		  }
		}
	      }

	    }

	  } // loop through longitude range around acf
	} // loop through latitude range around acf

      } // valid acf coordinates

      /* end of down-shifted coordinate system */
      glPopMatrix();

    }
    
  }

}
