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

public class B737PFDBackground : GaugeComponent
{

    public B737PFDBackground()
    {
    printf("B737PFDBackground constructed\n");

    m_Font = m_pFontManager.LoadDefaultFont();

    m_PhysicalPosition.x = 0;
    m_PhysicalPosition.y = 0;

    m_PhysicalSize.x = 200; // make the clip region larger to handle speed bug
    m_PhysicalSize.y = 220;

    m_Scale.x = 1.0f;
    m_Scale.y = 1.0f;
  }

    public override void Render()
    {
    string buffer = ""; // temporary buffer for text
    memset(buffer,0,sizeof(buffer));
    float fontHeight = 5;
    float fontWidth = 5;
    float lineWidth = 3.0f;
    float rawGlideslope;
    float rawLocalizer;

    // Call base class to setup viewport and projection
    base.Render();

    // Save matrix
    glMatrixMode(GL_MODELVIEW);
    glPushMatrix();

    // retrieve data
    bool is_captain = (this.GetArg() == 0);
    bool is_copilot = (this.GetArg() == 1);
    
    int acf_type = m_pDataSource.GetAcfType();

    FltPtr ap_speed = null!;
    IntP ap_speed_is_mach = null!;
    FltPtr ap_altitude = null!;

    if ((acf_type == 2) || (acf_type == 3)) {
      ap_speed = link_dataref_flt("laminar/B738/autopilot/mcp_speed_dial_kts_mach",0);
      ap_speed_is_mach = link_dataref_int("sim/cockpit/autopilot/airspeed_is_mach");  
      ap_altitude = link_dataref_flt("laminar/B738/autopilot/mcp_alt_dial",0); 
    } else if (acf_type == 1) {
      ap_speed = link_dataref_flt("x737/systems/athr/MCPSPD_spd",0);
      ap_speed_is_mach = link_dataref_int("x737/systems/athr/MCPSPD_ismach");  
      ap_altitude = link_dataref_flt("x737/systems/afds/ALTHLD_baroalt",0); 
    } else {
      ap_speed = link_dataref_flt("sim/cockpit/autopilot/airspeed",0);
      ap_speed_is_mach = link_dataref_int("sim/cockpit/autopilot/airspeed_is_mach");  
      ap_altitude = link_dataref_flt("sim/cockpit/autopilot/altitude",0); 
    }
    FltPtr altimeter_pressure = null!;
    if (is_captain) {
      altimeter_pressure = link_dataref_flt("sim/cockpit/misc/barometer_setting",-2);
    } else {
      altimeter_pressure = link_dataref_flt("sim/cockpit/misc/barometer_setting2",-2);
    }

    //  IntP altimeter_pressure_unit= link_dataref_int("x737/systems/units/baroPressUnit");   
    IntP altimeter_pressure_unit = null!;
    IntP altimeter_set_std = null!;
    FltPtr altimeter_pressure_preset = null!;
    IntP altimeter_preset_show = null!;
    IntP no_vspeed = null!;
    IntP alt_is_meters = null!;
    FltPtr show_vref = null!;
    FltPtr vref = null!;
    FltPtr vref15 = null!;
    FltPtr vref25 = null!;
    FltPtr vref30 = null!;
    FltPtr vref40 = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (is_captain) {
	alt_is_meters = link_dataref_int("laminar/B738/PFD/capt/alt_mode_is_meters");
	altimeter_pressure_unit = link_dataref_int("laminar/B738/EFIS_control/capt/baro_in_hpa");
	altimeter_set_std = link_dataref_int("laminar/B738/EFIS/baro_set_std_pilot");
	altimeter_preset_show = link_dataref_int("laminar/B738/EFIS/baro_sel_pilot_show");
	altimeter_pressure_preset = link_dataref_flt("laminar/B738/EFIS/baro_sel_in_hg_pilot",-4);
	show_vref = link_dataref_flt("laminar/B738/FMS/vref_bugs",0);
      } else {
	alt_is_meters = link_dataref_int("laminar/B738/PFD/fo/alt_mode_is_meters");
	altimeter_pressure_unit = link_dataref_int("laminar/B738/EFIS_control/fo/baro_in_hpa");
	altimeter_set_std = link_dataref_int("laminar/B738/EFIS/baro_set_std_copilot");
	altimeter_preset_show = link_dataref_int("laminar/B738/EFIS/baro_sel_copilot_show");
	altimeter_pressure_preset = link_dataref_flt("laminar/B738/EFIS/baro_sel_in_hg_copilot",-4);
	show_vref = link_dataref_flt("laminar/B738/FMS/vref_bugs_fo",0);
      }
      no_vspeed = link_dataref_int("laminar/B738/pfd/no_vspd");
      vref = link_dataref_flt("laminar/B738/FMS/vref",0);
      vref15 = link_dataref_flt("laminar/B738/FMS/vref_15",0);
      vref25 = link_dataref_flt("laminar/B738/FMS/vref_25",0);
      vref30 = link_dataref_flt("laminar/B738/FMS/vref_30",0);
      vref40 = link_dataref_flt("laminar/B738/FMS/vref_40",0);
    } else {
      altimeter_pressure_unit = link_dataref_int("xpserver/barometer_unit");
    }

    // angle of attack (degrees)
    FltPtr aoa= link_dataref_flt("sim/flightmodel/position/alpha",0);

    //FltPtr ap_athr_armed_rec = null!;   
    //FltPtr ap_athr_armed = null!;   
    //FltPtr ap_n1_mode = null!;   
    //FltPtr ap_mcpspd_mode = null!;   
    //FltPtr ap_fmcspd_mode = null!;

    FltPtr ap_pfd_mode = null!;
    FltPtr ap_spd_mode = null!;
    //FltPtr ap_spd_mode_arm = null!;
    FltPtr ap_spd_mode_rec = null!;
    FltPtr ap_hdg_mode = null!;   
    FltPtr ap_hdg_mode_arm = null!;   
    FltPtr ap_hdg_mode_rec = null!;   
    FltPtr ap_alt_mode = null!;   
    FltPtr ap_alt_mode_arm = null!;   
    FltPtr ap_alt_mode_rec = null!;   

    //FltPtr ap_flare_mode = null!;   
    //FltPtr ap_rollout_mode = null!;   

    //FltPtr ap_retard_mode = null!;   
    //FltPtr ap_thrhld_mode = null!;   
    //FltPtr ap_lnav_armed = null!;   
    //FltPtr ap_vorloc_armed = null!;   
    //FltPtr ap_pitchspd_mode = null!;   
    //FltPtr ap_vvi_mode = null!;
    //FltPtr ap_vs_mode = null!;   
    //FltPtr ap_gs_armed = null!;   
    //FltPtr ap_gs_mode = null!;   
    //FltPtr ap_toga_mode = null!;   
    //FltPtr ap_lnav_mode = null!;   
    //FltPtr ap_vorloc_mode = null!;   
    FltPtr ap_single_ch = null!;
    FltPtr ap_autoland = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      //ap_athr_armed = link_dataref_flt("laminar/B738/autopilot/autothrottle_status",0);   
      //ap_athr_armed_rec = link_dataref_flt("laminar/B738/autopilot/rec_thr2_modes",0);   

      if (is_captain) {
	ap_pfd_mode     = link_dataref_flt("laminar/B738/autopilot/pfd_mode",0);
	ap_spd_mode     = link_dataref_flt_arr("laminar/B738/autopilot/pfd_spd_mode",2,0,0);   
	// ap_spd_mode_arm = link_dataref_flt_arr("laminar/B738/autopilot/pfd_spd_mode_arm",2,0,0);   
	ap_spd_mode_rec = link_dataref_flt_arr("laminar/B738/autopilot/rec_thr_modes",2,0,0);   
	ap_hdg_mode     = link_dataref_flt_arr("laminar/B738/autopilot/pfd_hdg_mode",2,0,0);   
	ap_hdg_mode_arm = link_dataref_flt_arr("laminar/B738/autopilot/pfd_hdg_mode_arm",2,0,0);   
	ap_hdg_mode_rec = link_dataref_flt_arr("laminar/B738/autopilot/rec_hdg_modes",2,0,0);   
	ap_alt_mode     = link_dataref_flt_arr("laminar/B738/autopilot/pfd_alt_mode",2,0,0);   
	ap_alt_mode_arm = link_dataref_flt_arr("laminar/B738/autopilot/pfd_alt_mode_arm",2,0,0);   
	ap_alt_mode_rec = link_dataref_flt_arr("laminar/B738/autopilot/rec_alt_modes",2,0,0);   
      } else {
	ap_pfd_mode     = link_dataref_flt("laminar/B738/autopilot/pfd_mode_fo",0);
	ap_spd_mode     = link_dataref_flt_arr("laminar/B738/autopilot/pfd_spd_mode",2,1,0);   
	// ap_spd_mode_arm = link_dataref_flt_arr("laminar/B738/autopilot/pfd_spd_mode_arm",2,1,0);   
	ap_spd_mode_rec = link_dataref_flt_arr("laminar/B738/autopilot/rec_thr_modes",2,1,0);   
	ap_hdg_mode     = link_dataref_flt_arr("laminar/B738/autopilot/pfd_hdg_mode",2,1,0);   
	ap_hdg_mode_arm = link_dataref_flt_arr("laminar/B738/autopilot/pfd_hdg_mode_arm",2,1,0);   
	ap_hdg_mode_rec = link_dataref_flt_arr("laminar/B738/autopilot/rec_hdg_modes",2,1,0);   
	ap_alt_mode     = link_dataref_flt_arr("laminar/B738/autopilot/pfd_alt_mode",2,1,0);   
	ap_alt_mode_arm = link_dataref_flt_arr("laminar/B738/autopilot/pfd_alt_mode_arm",2,1,0);   
	ap_alt_mode_rec = link_dataref_flt_arr("laminar/B738/autopilot/rec_alt_modes",2,1,0);   
      }
	 
      ap_single_ch = link_dataref_flt("laminar/B738/autopilot/single_ch_status",0);
      ap_autoland = link_dataref_flt("laminar/B738/autopilot/autoland_status",0);
    } else if (acf_type == 1) {
      //ap_athr_armed = link_dataref_int("x737/systems/PFD/PFD_ATHR_ARMED_on");   
      //ap_athr_armed_rec = link_dataref_int("xpserver/rec_thr2_modes",0);   
      //ap_n1_mode = link_dataref_int("x737/systems/PFD/PFD_N1_mode_on",0);   
      //ap_mcpspd_mode = link_dataref_int("x737/systems/PFD/PFD_MCPSPD_mode_on",0);   
      //ap_fmcspd_mode = link_dataref_int("x737/systems/PFD/PFD_FMCSPD_mode_on",0);   
      //ap_retard_mode = link_dataref_int("x737/systems/PFD/PFD_RETARD_mode_on",0);   
      //ap_thrhld_mode = link_dataref_int("x737/systems/PFD/PFD_THRHLD_mode_on",0);   
      //ap_lnav_armed = link_dataref_int("x737/systems/PFD/PFD_LNAVARMED_mode_on",0);   
      //ap_vorloc_armed = link_dataref_int("x737/systems/PFD/PFD_VORLOCARMED_mode_on",0);   
      //ap_pitchspd_mode = link_dataref_int("x737/systems/PFD/PFD_PITCHSPD_mode_on",0);   
      //ap_vvi_mode = link_dataref_int("x737/systems/PFD/PFD_VSARMED_mode_on",0);
      //ap_vs_mode = link_dataref_int("x737/systems/PFD/PFD_VS_mode_on",0);   
      //ap_gs_armed = link_dataref_int("x737/systems/PFD/PFD_GSARMED_mode_on",0);   
      //ap_gs_mode = link_dataref_int("x737/systems/PFD/PFD_GS_mode_on",0);   
      //ap_flare_mode = link_dataref_int("x737/systems/PFD/PFD_FLARE_mode_on",0);   
      //ap_toga_mode = link_dataref_int("x737/systems/PFD/PFD_TOGA_mode_on",0);   
      //ap_lnav_mode = link_dataref_int("x737/systems/PFD/PFD_LNAV_mode_on",0);   
      //ap_vorloc_mode = link_dataref_int("x737/systems/PFD/PFD_VORLOC_mode_on",0);   
      ap_single_ch = link_dataref_flt("x737/systems/afds/SINGLE_CH_warning",0);
      ap_autoland = link_dataref_flt("xpserver/autoland_status",0);
    } else {
      //ap_athr_armed = link_dataref_flt("xpserver/PFD_ATHR_ARMED_on");   
      //ap_athr_armed_rec = link_dataref_flt("xpserver/rec_thr2_modes");   
      //ap_thrhld_mode = link_dataref_flt("xpserver/PFD_THRHLD_mode_on");   
      //ap_lnav_armed = link_dataref_flt("xpserver/PFD_LNAVARMED_mode_on");   
      //ap_vorloc_armed = link_dataref_flt("xpserver/PFD_VORLOCARMED_mode_on");   
      //ap_pitchspd_mode = link_dataref_flt("xpserver/PFD_PITCHSPD_mode_on");   
      //ap_vvi_mode = link_dataref_flt("xpserver/PFD_VSARMED_mode_on");
      //ap_vs_mode = link_dataref_flt("xpserver/PFD_VS_mode_on");   
      //ap_gs_armed = link_dataref_flt("xpserver/PFD_GSARMED_mode_on");   
      //ap_gs_mode = link_dataref_flt("xpserver/PFD_GS_mode_on");   
      //ap_flare_mode = link_dataref_flt("xpserver/PFD_FLARE_mode_on");   
      //ap_toga_mode = link_dataref_flt("xpserver/PFD_TOGA_mode_on");   
      //ap_lnav_mode = link_dataref_flt("xpserver/PFD_LNAV_mode_on");   
      //ap_hdg_mode = link_dataref_flt("xpserver/PFD_HDG_mode_on");   
      //ap_hdg_mode_rec = link_dataref_flt("xpserver/PFD_HDG_mode_on");   
      //ap_vorloc_mode = link_dataref_flt("xpserver/PFD_VORLOC_mode_on");   
      ap_single_ch = link_dataref_flt("xpserver/SINGLE_CH_warning",0);
      ap_autoland = link_dataref_flt("xpserver/autoland_status",0);
    }

    FltPtr fd_a_status = null!;
    FltPtr fd_b_status = null!;
    FltPtr cmd_a_status = null!;
    FltPtr cmd_b_status = null!;
    FltPtr cmd_rec = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      fd_a_status = link_dataref_flt("laminar/B738/autopilot/master_capt_status",0);   
      fd_b_status = link_dataref_flt("laminar/B738/autopilot/master_fo_status",0);
      cmd_a_status = link_dataref_flt("laminar/B738/autopilot/cmd_a_status",0);
      cmd_b_status = link_dataref_flt("laminar/B738/autopilot/cmd_b_status",0);
      if (is_captain) {
	cmd_rec = link_dataref_flt("laminar/B738/autopilot/rec_cmd_modes",0);
      } else {
	cmd_rec = link_dataref_flt("laminar/B738/autopilot/rec_cmd_modes_fo",0);
      }
    } else if (acf_type == 1) {
      fd_a_status = link_dataref_flt("x737/systems/afds/fdA_status",0);   
      fd_b_status = link_dataref_flt("x737/systems/afds/fdB_status",0);   
      cmd_a_status = link_dataref_flt("x737/systems/afds/CMD_A",0);
      cmd_b_status = link_dataref_flt("x737/systems/afds/CMD_B",0);
      cmd_rec = link_dataref_flt("xpserver/CMD_REC",0);
    } else {
      fd_a_status = link_dataref_flt("sim/cockpit/autopilot/autopilot_mode",0);   
      fd_b_status = link_dataref_flt("sim/cockpit/autopilot/autopilot_mode",0);
      cmd_a_status = link_dataref_flt("xpserver/CMD_A",0);
      cmd_b_status = link_dataref_flt("xpserver/CMD_B",0);
      cmd_rec = link_dataref_flt("xpserver/CMD_REC",0);
    }
    
    IntP nav1_CDI= link_dataref_int("sim/cockpit/radios/nav1_CDI");   
    IntP nav2_CDI= link_dataref_int("sim/cockpit/radios/nav2_CDI"); 
    IntP nav1_horizontal= link_dataref_int("sim/cockpit2/radios/indicators/nav1_display_horizontal");
    IntP nav2_horizontal= link_dataref_int("sim/cockpit2/radios/indicators/nav2_display_horizontal");
    IntP nav1_vertical= link_dataref_int("sim/cockpit2/radios/indicators/nav1_display_vertical");
    IntP nav2_vertical= link_dataref_int("sim/cockpit2/radios/indicators/nav2_display_vertical");
    FltPtr nav1_hdef= link_dataref_flt("sim/cockpit/radios/nav1_hdef_dot",-2);   
    FltPtr nav2_hdef= link_dataref_flt("sim/cockpit/radios/nav2_hdef_dot",-2);   
    FltPtr nav1_vdef= link_dataref_flt("sim/cockpit/radios/nav1_vdef_dot",-2);   
    FltPtr nav2_vdef= link_dataref_flt("sim/cockpit/radios/nav2_vdef_dot",-2);   

    // LNAV/VNAV/IAN Information
    FltPtr trk_path = null!;
    FltPtr vert_path = null!;
    FltPtr vert_path2 = null!;
    FltPtr hnav_err = null!;
    FltPtr vnav_err = null!;
    FltPtr fmc_rnp = null!;
    FltPtr fmc_anp = null!;
    FltPtr fmc_vrnp = null!;
    FltPtr fmc_vanp = null!;
    FltPtr mmr_hdef = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (is_captain) {
	trk_path = link_dataref_flt("laminar/B738/pfd/pfd_trk_path",0); 
	vert_path = link_dataref_flt("laminar/B738/pfd/pfd_vert_path",0); 
	vert_path2 = link_dataref_flt("laminar/B738/pfd/pfd_vert_path2",0);
	mmr_hdef = link_dataref_flt("laminar/B738/nav/mmr_hdef",-2);
      } else {
	trk_path = link_dataref_flt("laminar/B738/pfd/pfd_trk_path_fo",0); 
	vert_path = link_dataref_flt("laminar/B738/pfd/pfd_vert_path_fo",0); 
	vert_path2 = link_dataref_flt("laminar/B738/pfd/pfd_vert_path2_fo",0); 
	mmr_hdef = link_dataref_flt("laminar/B738/nav/mmr_hdef_fo",-2);
      }
      hnav_err = link_dataref_flt("laminar/B738/autopilot/gps_horizont",-2);
      vnav_err = link_dataref_flt("laminar/B738/fms/vnav_err_pfd",0);
      fmc_rnp = link_dataref_flt("laminar/B738/fms/rnp",-2);
      fmc_anp = link_dataref_flt("laminar/B738/fms/anp",-2);
      fmc_vrnp = link_dataref_flt("laminar/B738/fms/vrnp",0);
      fmc_vanp = link_dataref_flt("laminar/B738/fms/vanp",0);

      //printf("%f %f %f %f %f %f \n",trk_path.V,vert_path.V,hnav_err.V,vnav_err.V,fmc_rnp.V,fmc_anp.V);

    }
    
    IntP gpws= link_dataref_int("sim/cockpit2/annunciators/GPWS");
    IntP windshear= link_dataref_int("sim/operation/failures/rel_wind_shear");

    FltPtr altimeter_minimum = null!;
    IntP minimum_mode = null!;
    if ((acf_type == 2) || (acf_type == 3)) {
      if (is_captain) {
	altimeter_minimum = link_dataref_flt("laminar/B738/pfd/dh_pilot",0);
	minimum_mode = link_dataref_int("laminar/B738/EFIS_control/cpt/minimums");
      } else {
	altimeter_minimum = link_dataref_flt("laminar/B738/pfd/dh_copilot",0);
	minimum_mode = link_dataref_int("laminar/B738/EFIS_control/fo/minimums");
      }
    } else {
      altimeter_minimum = link_dataref_flt("sim/cockpit/misc/radio_altimeter_minimum",0);
    }

    FltPtr ias_mach = null!;
    if (is_captain) {
      ias_mach = link_dataref_flt("sim/cockpit2/gauges/indicators/mach_pilot",-3);
    } else {
      ias_mach = link_dataref_flt("sim/cockpit2/gauges/indicators/mach_copilot",-3);
    }
    
    if (ias_mach.V != FLT_MISS) {
      // 1.f Plot Mach number below the speed tape
    
      glColor3ub(COLOR_WHITE);
      glLineWidth(lineWidth);
    
      m_pFontManager.SetSize(m_Font, fontWidth, fontHeight);
    
      buffer = sprintf( "%5.3f", ias_mach.V);
      m_pFontManager.Print(10,25+0, &buffer[0], m_Font);
    }

    // 2.f Plot Autopilot dialed speed above the speed tape

    glColor3ub(COLOR_VIOLET);
    glLineWidth(lineWidth);

    m_pFontManager.SetSize(m_Font, 1.15f*fontWidth, 1.35f*fontHeight);

    if (ap_speed.V != FLT_MISS) {
      if (ap_speed_is_mach.V == 1) {
	buffer = sprintf( "%03.2f", ap_speed.V);
	m_pFontManager.Print(15,170+3, &buffer[0], m_Font);
      } else {
	buffer = sprintf( "%4.0f", ap_speed.V);
	m_pFontManager.Print(14,170+3, &buffer[0], m_Font);
      }
    }

    // 3.f Plot dialed barometric pressure in In Hg below the altitude tape


    if ((acf_type == 2) || (acf_type == 3)) {
      if (altimeter_pressure.V != FLT_MISS) {
	m_pFontManager.SetSize(m_Font, fontWidth, fontHeight);
	glColor3ub(COLOR_GREEN);
	glLineWidth(lineWidth);
	if (altimeter_set_std.V == 1) {
	  buffer = "STD";
	  m_pFontManager.Print(153,25+0, &buffer[0], m_Font);
	} else {
	  if (altimeter_pressure_unit.V == 1) {
	    buffer = sprintf( "%4.0f hPa", altimeter_pressure.V/0.029530f);
	    m_pFontManager.Print(150,25+0, &buffer[0], m_Font);
	  } else {
	    buffer = sprintf( "%4.2f In", altimeter_pressure.V);
	    m_pFontManager.Print(150,25+0, &buffer[0], m_Font);
	  }
	}
      }
      if (altimeter_pressure_preset.V != FLT_MISS) {
	m_pFontManager.SetSize(m_Font, 0.7f*fontWidth, 0.7f*fontHeight);
	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);
	if (altimeter_preset_show.V == 1) {
	  if (altimeter_pressure_unit.V == 1) {
	    buffer = sprintf( "%4.0f hPa", altimeter_pressure_preset.V/0.029530f);
	    m_pFontManager.Print(155,18+0, &buffer[0], m_Font);
	  } else {
	    buffer = sprintf( "%4.2f In", altimeter_pressure_preset.V);
	    m_pFontManager.Print(155,18+0, &buffer[0], m_Font);
	  }
	}
      }
    } else {
      if (altimeter_pressure.V != FLT_MISS) {
	m_pFontManager.SetSize(m_Font, fontWidth, fontHeight);
	glColor3ub(COLOR_GREEN);
	glLineWidth(lineWidth);
	if (roundf(altimeter_pressure.V*100) == 2992) {
	  buffer = "STD";
	  m_pFontManager.Print(153,25+0, &buffer[0], m_Font);
	} else {
	  if (altimeter_pressure_unit.V == 1) {
	    buffer = sprintf( "%4.0f hPa", altimeter_pressure.V/0.029530f);
	    m_pFontManager.Print(150,25+0, &buffer[0], m_Font);
	  } else {
	    buffer = sprintf( "%4.2f In", altimeter_pressure.V);
	    m_pFontManager.Print(150,25+0, &buffer[0], m_Font);
	  }
	}
      }
    }

    // 4.f Plot dialed Autopilot altitude in feet above the altitude tape

    glColor3ub(COLOR_VIOLET);
    glLineWidth(lineWidth);

    if (ap_altitude.V != FLT_MISS) {
      int thousands = (int) ap_altitude.V / 1000.0f;
      int hundreds = (int) ap_altitude.V - thousands*1000.0f;
      buffer = sprintf( "%2d", thousands);
      m_pFontManager.SetSize(m_Font, 1.15f*fontWidth, 1.35f*fontHeight);
      if (thousands >= 10) {
	m_pFontManager.Print(151.5f,170+3, &buffer[0], m_Font);
	buffer = sprintf( "%03d", hundreds);
	m_pFontManager.SetSize(m_Font, 1.00f*fontWidth, 1.15f*fontHeight);
	m_pFontManager.Print(161.5f,170+3, &buffer[0], m_Font);
      } else if (thousands >= 1) {
	m_pFontManager.Print(154.0f,170+3, &buffer[0], m_Font);
	buffer = sprintf( "%03d", hundreds);
	m_pFontManager.SetSize(m_Font, 1.00f*fontWidth, 1.15f*fontHeight);
	m_pFontManager.Print(161.5f,170+3, &buffer[0], m_Font);
      } else {
	if (hundreds > 0) {
	  buffer = sprintf( "%03d", hundreds);
	  m_pFontManager.SetSize(m_Font, 1.00f*fontWidth, 1.15f*fontHeight);
	  m_pFontManager.Print(161.5f,170+3, &buffer[0], m_Font);
	} else {
	  buffer = sprintf( "%d", hundreds);
	  m_pFontManager.SetSize(m_Font, 1.00f*fontWidth, 1.15f*fontHeight);
	  m_pFontManager.Print(170.0f,170+3, &buffer[0], m_Font);
	}
      }
      if ((acf_type == 2) || (acf_type == 3)) {
	if (alt_is_meters.V == 1) {
	  int ap_altitude_meters = (int) ap_altitude.V * 0.3048f;
	  buffer = sprintf( "%d", ap_altitude_meters);
	  m_pFontManager.SetSize(m_Font, 1.0f*fontWidth, 1.15f*fontHeight);
	  if (ap_altitude_meters >= 10000) {
	    m_pFontManager.Print(165-0.85f*4.0f*fontWidth,170+12, &buffer[0], m_Font);
	  } else if (ap_altitude_meters > 1000) {
	    m_pFontManager.Print(165-0.85f*3.0f*fontWidth,170+12, &buffer[0], m_Font);
	  } else if (ap_altitude_meters > 100) {
	    m_pFontManager.Print(165-0.85f*2.0f*fontWidth,170+12, &buffer[0], m_Font);
	  } else if (ap_altitude_meters > 10 ) {
	    m_pFontManager.Print(165-0.85f*fontWidth,170+12, &buffer[0], m_Font);
	  } else {
	    m_pFontManager.Print(165,170+12, &buffer[0], m_Font);
	  }
	  glColor3ub(COLOR_CYAN);
	  buffer = sprintf( "M");
	  m_pFontManager.SetSize(m_Font, 0.75f*fontWidth, 0.9f*fontHeight);
	  m_pFontManager.Print(170,170+12, &buffer[0], m_Font);
	}
      }
    }

    // 5.f Plot MCP states above PFD 

    // Draw in gray
    glColor3ub(COLOR_GRAYBLUE);

    // Draw the background rectangle
    glPolygonMode (GL_FRONT_AND_BACK, GL_FILL);
    glBegin(GL_POLYGON);
    glVertex2f(40, 190+8);
    glVertex2f(40, 170+8);
    glVertex2f(140, 170+8);
    glVertex2f(140, 190+8);
    glEnd();  

    // Draw in black
    glColor3ub(COLOR_BLACK);
    glLineWidth(3.0f);

    glBegin(GL_LINES);
    glVertex2f(40,180+8);
    glVertex2f(140,180+8);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(73,170+8);
    glVertex2f(73,190+8);
    glEnd();
    glBegin(GL_LINES);
    glVertex2f(106,170+8);
    glVertex2f(106,190+8);
    glEnd();

    // Draw Autopilot states 

    m_pFontManager.SetSize(m_Font, 4, 5);

    if ((acf_type == 2) || (acf_type == 3)) {
  
      // top left
      if (ap_spd_mode.V >= 1) {
    
	// Green border around background
	if (ap_spd_mode_rec.V == 1) {
	  glColor3ub(COLOR_GREEN);
	  glLineWidth(lineWidth);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(40,181+8);
	  glVertex2f(72,181+8);
	  glVertex2f(72,190+8);
	  glVertex2f(40,190+8);
	  glEnd();
	}
    
	// White Text on Gray
	if (ap_spd_mode.V == 1) {
	  glColor3ub(COLOR_WHITE);
	  buffer = "ARM";
	  m_pFontManager.Print(49,183+8, &buffer[0], m_Font);
	} else if (ap_spd_mode.V == 2) {
	  glColor3ub(COLOR_GREEN);
	  buffer = "N1";
	  m_pFontManager.Print(50,183+8, &buffer[0], m_Font);
	} else if (ap_spd_mode.V == 3) {
	  glColor3ub(COLOR_GREEN);
	  buffer = "MCP SPD";
	  m_pFontManager.Print(44,183+8, &buffer[0], m_Font);
	} else if (ap_spd_mode.V == 4) {
	  glColor3ub(COLOR_GREEN);
	  buffer = "FMC SPD";
	  m_pFontManager.Print(44,183+8, &buffer[0], m_Font);
	} else if (ap_spd_mode.V == 5) {
	  glColor3ub(COLOR_GREEN);
	  buffer = "GA";
	  m_pFontManager.Print(44,183+8, &buffer[0], m_Font);
	} else if (ap_spd_mode.V == 6) {
	  glColor3ub(COLOR_GREEN);
	  buffer = "THR HLD";
	  m_pFontManager.Print(44,183+8, &buffer[0], m_Font);
	} else if (ap_spd_mode.V == 7) {
	  glColor3ub(COLOR_GREEN);
	  buffer = "RETARD";
	  m_pFontManager.Print(46,183+8, &buffer[0], m_Font);
	}
      }

      // top center
      if (ap_hdg_mode.V >= 1) {

	glColor3ub(COLOR_GREEN);

	if (ap_hdg_mode_rec.V == 1) {
	  // Green border around background
	  glLineWidth(lineWidth);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(74,181+8);
	  glVertex2f(105,181+8);
	  glVertex2f(105,190+8);
	  glVertex2f(74,190+8);
	  glEnd();
	}

	// Green Text on Gray
	if (ap_hdg_mode.V == 1) {
	  buffer = "HDG SEL";
	  m_pFontManager.Print(77,183+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode.V == 2) {
	  buffer = "VOR LOC";
	  m_pFontManager.Print(77,183+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode.V == 3) {
	  buffer = "LNAV";
	  m_pFontManager.Print(81,183+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode.V == 4) {
	  buffer = "ROLLOUT";
	  m_pFontManager.Print(77,183+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode.V == 5) {
	  buffer = "FAC";
	  m_pFontManager.Print(77,183+8, &buffer[0], m_Font);
	}
      }
 
      // top right
      if (ap_alt_mode.V >= 1) {

	glColor3ub(COLOR_GREEN);

	// Green border around background
	if (ap_alt_mode_rec.V == 1) {
	  glLineWidth(lineWidth);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(107,181+8);
	  glVertex2f(140,181+8);
	  glVertex2f(140,190+8);
	  glVertex2f(107,190+8);
	  glEnd();
	}
	
	if (ap_alt_mode.V == 1) {
	  buffer = "V/S";
	  m_pFontManager.Print(119,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 2) {
	  buffer = "MCP SPD";
	  m_pFontManager.Print(111,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 3) {
	  buffer = "ALT/ACQ";
	  m_pFontManager.Print(111,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 4) {
	  buffer = "ALT HOLD";
	  m_pFontManager.Print(110,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 5) {
	  buffer = "G/S";
	  m_pFontManager.Print(119,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 6) {
	  buffer = "FLARE";
	  m_pFontManager.Print(114,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 7) {
	  buffer = "G/P";
	  m_pFontManager.Print(119,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 8) {
	  buffer = "VNAV SPD";
	  m_pFontManager.Print(111,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 9) {
	  buffer = "VNAV PTH";
	  m_pFontManager.Print(110,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 10) {
	  buffer = "VNAV ALT";
	  m_pFontManager.Print(110,183+8, &buffer[0], m_Font);
	} else if (ap_alt_mode.V == 11) {
	  buffer = "TO/GA";
	  m_pFontManager.Print(114,183+8, &buffer[0], m_Font);
	}
      }


      /* bottom modes are white */
      glColor3ub(COLOR_WHITE);

      // bottom left
      //      if (ap_spd_mode_arm.V >= 1) {

      //      }
      
      // bottom center
      if (ap_hdg_mode_arm.V >= 1) {

	// White border around background
	/*
	if (ap_lnav_armed.V == 2) {
	  glLineWidth(lineWidth);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(74,170+8);
	  glVertex2f(105,170+8);
	  glVertex2f(105,179+8);
	  glVertex2f(74,179+8);
	  glEnd();
	}
	*/
    
	// White Text on Gray
	/*
	buffer = "LNAV ARM";
	m_pFontManager.Print(76,172+8, &buffer[0], m_Font);
	buffer = "VOR LOC";
	m_pFontManager.Print(77,172+8, &buffer[0], m_Font);
	*/
	if (ap_hdg_mode_arm.V == 1) {
	  buffer = "VOR/LOC";
	  m_pFontManager.Print(76,172+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode_arm.V == 2) {
	  buffer = "ROLLOUT";
	  m_pFontManager.Print(76,172+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode_arm.V == 3) {
	  buffer = "LNAV";
	  m_pFontManager.Print(81,172+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode_arm.V == 4) {
	  buffer = "FAC";
	  m_pFontManager.Print(83,172+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode_arm.V == 5) {
	  buffer = "LNAV VOR/LOC";
	  m_pFontManager.Print(73,172+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode_arm.V == 6) {
	  buffer = "LNAV ROLLOUT";
	  m_pFontManager.Print(73,172+8, &buffer[0], m_Font);
	} else if (ap_hdg_mode_arm.V == 7) {
	  buffer = "LNAV FAC";
	  m_pFontManager.Print(76,172+8, &buffer[0], m_Font);
	}


      }
      

      // bottom right
      if (ap_alt_mode_arm.V >= 1) {

	// White border around background
	/*
	if (ap_vvi_mode.V == 2)  {
	  glLineWidth(lineWidth);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(107,170+8);
	  glVertex2f(140,170+8);
	  glVertex2f(140,179+8);
	  glVertex2f(107,179+8);
	  glEnd();
	}
	*/

	if (ap_alt_mode_arm.V == 1) {
	  buffer = "G/S";
	  m_pFontManager.Print(119,172+8, &buffer[0], m_Font);
	} else if (ap_alt_mode_arm.V == 2) {
	  buffer = "V/S";
	  m_pFontManager.Print(119,172+8, &buffer[0], m_Font);
	} else if (ap_alt_mode_arm.V == 3) {
	  buffer = "FLARE";
	  m_pFontManager.Print(114,172+8, &buffer[0], m_Font);
	} else if (ap_alt_mode_arm.V == 4) {
	  buffer = "G/P";
	  m_pFontManager.Print(114,172+8, &buffer[0], m_Font);
	} else if (ap_alt_mode_arm.V == 5) {
	  buffer = "VNAV";
	  m_pFontManager.Print(116,172+8, &buffer[0], m_Font);
	} else if (ap_alt_mode_arm.V == 6) {
	  buffer = "G/S V/S";
	  m_pFontManager.Print(113,172+8, &buffer[0], m_Font);
	}
      }

    }
  
    // Print FD status
    if (((fd_a_status.V >= 1) && is_captain) || ((fd_b_status.V >= 1) && is_copilot)) {
      m_pFontManager.SetSize(m_Font, fontHeight*1.2f, fontWidth*1.2f);
      glColor3ub(COLOR_GREEN);
   
      if (ap_single_ch.V == 1) {
	glColor3ub(COLOR_YELLOW);
	buffer = "SINGLE CH";
	m_pFontManager.Print(70,155+0, &buffer[0], m_Font);
      } else if (ap_autoland.V == 1) {
	buffer = "LAND 3";
	m_pFontManager.Print(75,155+0, &buffer[0], m_Font);
	if (cmd_rec.V == 1) {
	  glLineWidth(lineWidth);
	  glBegin(GL_LINE_LOOP);
	  glVertex2f(70,152);
	  glVertex2f(110,152);
	  glVertex2f(110,163);
	  glVertex2f(70,163);
	  glEnd();
	}
      } else {
	if ((((cmd_a_status.V == 1) || (cmd_b_status.V == 1)) && (acf_type >= 1)) ||
	    (((fd_a_status.V == 2) || (fd_b_status.V == 2)) && (acf_type == 0))) {
	  buffer = "CMD";
	  m_pFontManager.Print(80,155+0, &buffer[0], m_Font);	  
	  if (cmd_rec.V == 1) {
	    glLineWidth(lineWidth);
	    glBegin(GL_LINE_LOOP);
	    glVertex2f(77,152);
	    glVertex2f(102,152);
	    glVertex2f(102,163);
	    glVertex2f(77,163);
	    glEnd();
	  }
	} else {
	  buffer = "FD";
	  m_pFontManager.Print(84,155+0, &buffer[0], m_Font);
	  if (cmd_rec.V == 1) {
	    glLineWidth(lineWidth);
	    glBegin(GL_LINE_LOOP);
	    glVertex2f(81,152);
	    glVertex2f(98,152);
	    glVertex2f(98,163);
	    glVertex2f(81,163);
	    glEnd();
	  }
	}
      }      

    }

    // Draw the glideslope and localizer displays to the right and bottom of the ADI
       
    // Set up the circle
    CircleEvaluator aCircle;
    aCircle.SetRadius(2.0f);
    aCircle.SetArcStartEnd(0,360);
    aCircle.SetDegreesPerPoint(10);
      
    // Where is the center of the ADI?
    float ADICenterX = (94/2) + 42;
    float ADICenterY = (98/2) + 52;
    
    // Horizontal position of the dots
    float posX = ADICenterX + 51.0f;    
    // Vertical postiion of the dots 
    float posY = 48.0f;

    /* TODO: Draw GP and GLS deviation, see zhsi */
   
    // Draw the glideslope circles and bug
    if ( ((nav1_vertical.V == 1) && (nav1_CDI.V == 1) && (is_captain)) || 
	 ((nav2_vertical.V == 1) && (nav2_CDI.V == 1) && (is_copilot)) ) {

      glColor3ub(COLOR_WHITE);
      glLineWidth(lineWidth);

      // The height of the glideslope markers above and below center (+/- 1 and 2 degrees deflection)
      float glideslopeHeight = 17;
	
      // Horizontal center line
      glBegin(GL_LINES);
      glVertex2f( posX - 4, ADICenterY );
      glVertex2f( posX + 4, ADICenterY );
      glEnd();
 
      // Draw the glideslope dots
      aCircle.SetOrigin(posX, ADICenterY + glideslopeHeight * 2);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();
    
      aCircle.SetOrigin(posX, ADICenterY + glideslopeHeight);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();
    
      aCircle.SetOrigin(posX, ADICenterY + -1 * glideslopeHeight);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();
    
      aCircle.SetOrigin(posX, ADICenterY + -1 * glideslopeHeight * 2);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();
    
      // Draw the glideslope bug
      if (nav1_vertical.V == 1) {
	rawGlideslope = nav1_vdef.V;
      } else {
	rawGlideslope = nav2_vdef.V;
      }

      if (rawGlideslope < - 2.5f) rawGlideslope = -2.5f;
      if (rawGlideslope >   2.5f) rawGlideslope = 2.5f;
    
      // The vertical offset of the glideslope bug
      float glideslopePosition = ADICenterY - rawGlideslope * glideslopeHeight;

      // Todo: fill the glideslope bug when we are in glide slope
      // color is magenta
      glColor3ub(COLOR_VIOLET);
      if (fabs(rawGlideslope) < 2.49f) {
	glBegin(GL_POLYGON);
      } else {
	glBegin(GL_LINE_LOOP);
      }
      glVertex2f( posX - 2, glideslopePosition ); 	
      glVertex2f( posX, glideslopePosition + 4 );
      glVertex2f( posX + 2, glideslopePosition );
      glVertex2f( posX, glideslopePosition - 4 );
      glEnd();
      
    } else if ((acf_type == 2) || (acf_type == 3)) {
      if (vert_path.V == 1) {
	// The height of the glideslope markers above and below center (+/- 1 and 2 degrees deflection)
	float vertPathHeight = 34;

	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);

	// Horizontal center square
	glBegin(GL_LINE_LOOP);
	glVertex2f( posX - 3, ADICenterY-1 );
	glVertex2f( posX + 3, ADICenterY-1 );
	glVertex2f( posX + 3, ADICenterY+1 );
	glVertex2f( posX - 3, ADICenterY+1 );
	glEnd();

	glLineWidth(lineWidth*2.0f);
	glBegin(GL_LINES);
	glVertex2f( posX - 3, ADICenterY + vertPathHeight);
	glVertex2f( posX + 3, ADICenterY + vertPathHeight );
	glEnd();
 
	glBegin(GL_LINES);
	glVertex2f( posX - 3, ADICenterY - vertPathHeight);
	glVertex2f( posX + 3, ADICenterY - vertPathHeight );
	glEnd();

	float vertErrorPos = fmc_vanp.V / max(fmc_vrnp.V,0.05f) * vertPathHeight;
	glBegin(GL_LINES);
	glVertex2f( posX - 2.5f, ADICenterY - vertPathHeight + vertErrorPos);
	glVertex2f( posX - 2.5f, ADICenterY - vertPathHeight*1.05f);
	glEnd();

	glBegin(GL_LINES);
	glVertex2f( posX - 2.5f, ADICenterY + vertPathHeight - vertErrorPos);
	glVertex2f( posX - 2.5f, ADICenterY + vertPathHeight*1.05f);
	glEnd();

	float vertPathPos = vnav_err.V / max(fmc_vrnp.V,0.05f) * vertPathHeight;

	if (vertPathPos > vertPathHeight) vertPathPos = vertPathHeight;
	if (vertPathPos < -vertPathHeight) vertPathPos = -vertPathHeight;

	glLineWidth(lineWidth);
	glColor3ub(COLOR_VIOLET);
	if (fabs(vertPathPos) == vertPathHeight) {
	  glBegin(GL_LINE_LOOP);
	} else {
	  glBegin(GL_POLYGON);
	}
	glVertex2f( posX - 0, ADICenterY + vertPathPos);
	glVertex2f( posX + 6, ADICenterY + vertPathPos - 2.5f);
	glVertex2f( posX + 6, ADICenterY + vertPathPos + 2.5f);
	glEnd();
  
      }
    }

    /* TODO: Draw FAC deviation, see zhsi */
    
    // Draw the localizer circles and bug	
    if ( ((nav1_horizontal.V == 1) && (is_captain)) ||
	 ((nav2_horizontal.V == 1) && (is_copilot)) ) {

      glColor3ub(COLOR_WHITE);
      glLineWidth(lineWidth);
    
      // Overall localizer width
      float localizerWidth = 17.0f;
    		
      // Verticalal center line
      glBegin(GL_LINES);
      glVertex2f( ADICenterX, posY + 4 );
      glVertex2f( ADICenterX, posY - 4 );
      glEnd();
    
      // Draw the localizer dots        
      aCircle.SetOrigin(ADICenterX + localizerWidth * 2, posY);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();
    
      aCircle.SetOrigin(ADICenterX + localizerWidth, posY);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();
    
      aCircle.SetOrigin(ADICenterX + -1 * localizerWidth, posY);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();
    
      aCircle.SetOrigin(ADICenterX + -1 * localizerWidth * 2, posY);
      glBegin(GL_LINE_LOOP);
      aCircle.Evaluate();
      glEnd();

      if (nav1_horizontal.V == 1) {
	rawLocalizer = nav1_hdef.V;
      } else {
	rawLocalizer = nav2_hdef.V;
      }

      // The horizontal offset of the localizer bug
      float localizerPosition = ADICenterX + rawLocalizer * localizerWidth;
      // This is the localizer bug
      glColor3ub(COLOR_VIOLET);
      if (fabs(rawLocalizer) < 2.49f) {
	glBegin(GL_POLYGON);
      } else {
	glBegin(GL_LINE_LOOP);
      }
      glVertex2f( localizerPosition - 4, posY ); 	
      glVertex2f( localizerPosition, posY + 2 );
      glVertex2f( localizerPosition + 4, posY );
      glVertex2f( localizerPosition, posY - 2 );
      glEnd();	

    } else if ((acf_type == 2) || (acf_type == 3)) {
      if (trk_path.V == 1) {

	glColor3ub(COLOR_WHITE);
	glLineWidth(lineWidth);
    
	// Overall localizer width
	float horizPathWidth = 34.0f;
    		
	// Verticalal center line
	glBegin(GL_LINE_LOOP);
	glVertex2f( ADICenterX+1, posY - 3 );
	glVertex2f( ADICenterX+1, posY + 3 );
	glVertex2f( ADICenterX-1, posY + 3 );
	glVertex2f( ADICenterX-1, posY - 3 );
	glEnd();

	glLineWidth(lineWidth*2.0f);

	glBegin(GL_LINES);
	glVertex2f( ADICenterX+horizPathWidth, posY - 3 );
	glVertex2f( ADICenterX+horizPathWidth, posY + 3 );
	glEnd();

	glBegin(GL_LINES);
	glVertex2f( ADICenterX-horizPathWidth, posY - 3 );
	glVertex2f( ADICenterX-horizPathWidth, posY + 3 );
	glEnd();

	float horizErrorPos = fmc_anp.V / max(fmc_rnp.V,0.05f) * horizPathWidth;
	glBegin(GL_LINES);
	glVertex2f( ADICenterX+horizPathWidth-horizErrorPos, posY + 2.5f );
	glVertex2f( ADICenterX+horizPathWidth*1.05f, posY + 2.5f );
	glEnd();

	glBegin(GL_LINES);
	glVertex2f( ADICenterX-horizPathWidth+horizErrorPos, posY + 2.5f );
	glVertex2f( ADICenterX-horizPathWidth*1.05f, posY + 2.5f );
	glEnd();

	float horizPathPos = -hnav_err.V / max(mmr_hdef.V,0.05f) * horizPathWidth;
	
	
	if (horizPathPos > horizPathWidth) horizPathPos =   horizPathWidth;
	if (horizPathPos < -horizPathWidth) horizPathPos = -horizPathWidth;

	glLineWidth(lineWidth);
	glColor3ub(COLOR_VIOLET);
	if (fabs(horizPathPos) == horizPathWidth) {
	  glBegin(GL_LINE_LOOP);
	} else {
	  glBegin(GL_POLYGON);
	}
	glVertex2f(ADICenterX + horizPathPos,       posY - 0);
	glVertex2f(ADICenterX + horizPathPos - 2.5f, posY - 6);
	glVertex2f(ADICenterX + horizPathPos + 2.5f, posY - 6);
	glEnd();
      }
    }
    
    // draw GPWS in RED
    if (gpws.V != INT_MISS) {
      if (gpws.V == 1) {
	m_pFontManager.SetSize(m_Font, fontHeight*1.5f, fontWidth*1.5f);
	glColor3ub(COLOR_RED);
	buffer = "PULL UP";
	m_pFontManager.Print(70,42, &buffer[0], m_Font);
      }
    }
    // draw Wind Shear Warning in RED
    if (windshear.V != INT_MISS) {
      if (windshear.V == 1) {
	m_pFontManager.SetSize(m_Font, fontHeight*1.5f, fontWidth*1.5f);
	glColor3ub(COLOR_RED);
	buffer = "WINDSHEAR";
	m_pFontManager.Print(58,42, &buffer[0], m_Font);
      }
    }

    // draw minimum altitude (feet)
    if ((altimeter_minimum.V != FLT_MISS) && (altimeter_minimum.V >= 0.0f)) {
      m_pFontManager.SetSize(m_Font, fontWidth, fontHeight);
      glColor3ub(COLOR_GREEN);
      if ((acf_type == 2) || (acf_type == 3)) {
	if (minimum_mode.V == 0) {
	  buffer = "RADIO";
	} else {
	  buffer = "BARO";
	}
      }
      m_pFontManager.Print(117,35, &buffer[0], m_Font);
      buffer = sprintf( "%4.0f", altimeter_minimum.V);
      m_pFontManager.Print(125,28, &buffer[0], m_Font);
    }

    // draw reference landing speed
    if ((acf_type == 2) || (acf_type == 3)) {
      if ((show_vref.V == 1.0f) && (vref.V != FLT_MISS) &&
	  (vref15.V != FLT_MISS) && (vref25.V != FLT_MISS) &&
	  (vref30.V != FLT_MISS) && (vref40.V != FLT_MISS)) {
	m_pFontManager.SetSize(m_Font, fontWidth, fontHeight);
	glColor3ub(COLOR_GREEN);
	buffer = "REF";
	m_pFontManager.Print(40,35, &buffer[0], m_Font);
	if (vref.V == vref15.V) {
	  buffer = sprintf( "15/%i", (int) vref.V);
	} else if (vref.V == vref25.V) {
	  buffer = sprintf( "25/%i", (int) vref.V);
	} else if (vref.V == vref30.V) {
	  buffer = sprintf( "30/%i", (int) vref.V);
	} else if (vref.V == vref40.V) {
	  buffer = sprintf( "40/%i", (int) vref.V);
	} else {
	  buffer = sprintf( "30/%i", (int) vref.V);
	}
	m_pFontManager.Print(40,28, &buffer[0], m_Font);
      }
    }

    if (aoa.V != FLT_MISS) {
      float minDegrees = -45.0f;
      float maxDegrees = 180.0f;
      float R = 11.0f;
      float xcircle = 130;
      float ycircle = 164;
      CircleEvaluator bCircle;
      
      m_pFontManager.SetSize(m_Font, 3.8f, 3.8f);
      glLineWidth(lineWidth);
      
      glColor3ub(COLOR_WHITE);
      bCircle.SetRadius(R);
      bCircle.SetArcStartEnd(minDegrees,maxDegrees);
      bCircle.SetDegreesPerPoint(10);
      bCircle.SetOrigin(xcircle,ycircle);
      glBegin(GL_LINE_STRIP);
      bCircle.Evaluate();
      glEnd();
      glColor3ub(COLOR_GREEN);
      bCircle.SetRadius(R+1);
      bCircle.SetArcStartEnd(78.0f,102.0f);
      bCircle.SetDegreesPerPoint(10);
      bCircle.SetOrigin(xcircle,ycircle);
      glBegin(GL_LINE_STRIP);
      bCircle.Evaluate();
      glEnd();
      glColor3ub(COLOR_RED);
      glBegin(GL_LINES);
      glVertex2f(xcircle,ycircle+R);
      glVertex2f(xcircle,ycircle+R+2);
      glEnd();

      glColor3ub(COLOR_WHITE);
      float radians;
      for (float degrees = minDegrees; degrees <= maxDegrees; degrees += 45.0f) {
	radians = degrees * atan2(0.0f, -1.0f) / 180.f;
	glBegin(GL_LINE_STRIP);
	glVertex2f(xcircle + R * sin(radians),
		   ycircle + R * cos(radians));
	glVertex2f(xcircle + (R - 2) * sin(radians),
		   ycircle + (R - 2) * cos(radians));
	glEnd();
      }
      if ((aoa.V < 20.0f) && (aoa.V > -5.0f)) {
	radians = ((20.0f-aoa.V)*9.0f - 45.0f) * atan2(0.0f, -1.0f) / 180.f;
	glBegin(GL_LINE_STRIP);
	glVertex2f(xcircle,
		   ycircle);
	glVertex2f(xcircle + R * sin(radians),
		   ycircle + R * cos(radians));
	glEnd();
      
	buffer = sprintf( "%2.1f", aoa.V);
	m_pFontManager.Print(xcircle-11.0f,ycircle-5.5f, &buffer[0], m_Font);
      } else {
	buffer = sprintf( "0.0");
	m_pFontManager.Print(xcircle-11.0f,ycircle-5.5f, &buffer[0], m_Font);
      }

    }

    if ((acf_type == 2) || (acf_type == 3)) {
      // No Reference Speed indicator
      if (no_vspeed.V == 1) {
	m_pFontManager.SetSize(m_Font, 4.5f, 5.5f);
	glColor3ub(COLOR_ORANGE);
	buffer = "NO";
	m_pFontManager.Print(32,130, &buffer[0], m_Font); 
	buffer = "V";
	m_pFontManager.Print(34,123, &buffer[0], m_Font); 
	buffer = "S";
	m_pFontManager.Print(34,116, &buffer[0], m_Font); 
	buffer = "P";
	m_pFontManager.Print(34,109, &buffer[0], m_Font); 
	buffer = "D";
	m_pFontManager.Print(34,101, &buffer[0], m_Font); 
       }

      // NAV Text on PFD
      BytePtr text1 = null!;
      BytePtr text1a = null!;
      BytePtr text2 = null!;
      
      if (is_captain) {
	text1 = link_dataref_byte_arr("laminar/B738/pfd/cpt_nav_txt1",20,-1);
	text1a = link_dataref_byte_arr("laminar/B738/pfd/cpt_nav_txt1a",20,-1);
	text2 = link_dataref_byte_arr("laminar/B738/pfd/cpt_nav_txt2",20,-1);
      } else {
	text1 = link_dataref_byte_arr("laminar/B738/pfd/fo_nav_txt1",20,-1);
	text1a = link_dataref_byte_arr("laminar/B738/pfd/fo_nav_txt1a",20,-1);
	text2 = link_dataref_byte_arr("laminar/B738/pfd/fo_nav_txt2",20,-1);
      }
      /*
      if (is_captain) {
	text1 = link_dataref_byte_arr("laminar/B738/pfd/cpt_nav_txt1",11,-1);
	text1a = link_dataref_byte_arr("laminar/B738/pfd/cpt_nav_txt1a",6,-1);
	text2 = link_dataref_byte_arr("laminar/B738/pfd/cpt_nav_txt2",7,-1);
      } else {
	text1 = link_dataref_byte_arr("laminar/B738/pfd/fo_nav_txt1",11,-1);
	text1a = link_dataref_byte_arr("laminar/B738/pfd/fo_nav_txt1a",6,-1);
	text2 = link_dataref_byte_arr("laminar/B738/pfd/fo_nav_txt2",7,-1);
      }
      */

      if (text1[0] != 32) {
	buffer = sprintf( "%s", text1 );
	/* fix degree sign */
	for (long uint i=0; i<sizeof(buffer); i++) {
	  if (((int) buffer[i]) == 61) buffer[i] = (char) 176; // X737
	  if (((int) buffer[i]) == 96) buffer[i] = (char) 176; // ZIBO
	}
	m_pFontManager.SetSize(m_Font, 4, 4.5f);
	glColor3ub(COLOR_WHITE);
	m_pFontManager.Print(42,170,buffer, m_Font);
      }

      if (text1a[0] != 32) {
	buffer = sprintf( "%s", text1a );
	/* fix degree sign */
	for (long uint i=0; i<sizeof(buffer); i++) {
	  if (((int) buffer[i]) == 61) buffer[i] = (char) 176; // X737
	  if (((int) buffer[i]) == 96) buffer[i] = (char) 176; // ZIBO
	}
	m_pFontManager.SetSize(m_Font, 4, 4.5f);
	glColor3ub(COLOR_ORANGE);
	m_pFontManager.Print(42,170,buffer, m_Font);

	glBegin(GL_LINES);
	glVertex2f( 42.0f, 172.5f );
	glVertex2f( 42.0f+buffer.Length*4.5f, 172.5f );
	glEnd();
      }
	
      
      glColor3ub(COLOR_WHITE);
      buffer = sprintf( "%s", text2 );
      m_pFontManager.Print(42,162,buffer, m_Font);
      if (ap_pfd_mode.V == 1.0f) {
	buffer = "ILS";
	m_pFontManager.Print(42,154,buffer, m_Font);
      } else if (ap_pfd_mode.V == 2.0f) {
	buffer = "LNAV/VNAV";
	m_pFontManager.Print(42,154,buffer, m_Font);
      } else if (ap_pfd_mode.V == 3.0f) {
	buffer = "LOC/NAV";
	m_pFontManager.Print(42,154,buffer, m_Font);
      } else if (ap_pfd_mode.V == 4.0f) {
	buffer = "FMC";
	m_pFontManager.Print(42,154,buffer, m_Font);
      } else if (ap_pfd_mode.V == 5.0f) {
	buffer = "LOC/GP";
	m_pFontManager.Print(42,154,buffer, m_Font);
      } else if (ap_pfd_mode.V == 6.0f) {
	buffer = "GLS";
	m_pFontManager.Print(42,154,buffer, m_Font);
      } else if (ap_pfd_mode.V == 7.0f) {
	buffer = "FAC/VNAV";
	m_pFontManager.Print(42,154,buffer, m_Font);
      }

      // Control Panel Source Warning
      FltPtr control_panel_source= link_dataref_flt("laminar/B738/toggle_switch/dspl_ctrl_pnl",0);
      if ((is_captain && (control_panel_source.V == 1)) || (is_copilot && (control_panel_source.V == -1))) {
	m_pFontManager.SetSize(m_Font, 3, 3.5f);
	glColor3ub(COLOR_ORANGE);
	buffer = sprintf( "%s", "DISPLAYS" );
	m_pFontManager.Print(150,15,buffer, m_Font);
	buffer = sprintf( "%s", "CONTROL PANEL" );
	m_pFontManager.Print(143,9,buffer, m_Font);
      }
    }

    
    glPopMatrix();
  }

}
