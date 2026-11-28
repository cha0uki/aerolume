// Inline accessors from xpopengc's ogcB737NAV.h and the components' NAV gauge link.
// SPDX-License-Identifier: GPL-3.0-or-later
using Aerolume.Core.Avionics.OpenGC;

namespace Aerolume.Core.Avionics.B737;

public partial class B737NAV
{
    public bool GetMapCenter() => m_MapCenter;
    public int GetMapMode() => m_MapMode;
    public float GetMapRange() => m_MapRange;
    public float GetMapCtrLon() => m_MapCtrLon;
    public float GetMapCtrLat() => m_MapCtrLat;
    public void SetMapCtrLon(float lon) => m_MapCtrLon = lon;
    public void SetMapCtrLat(float lat) => m_MapCtrLat = lat;
    public float GetMapHeading() => m_MapHeading;
}

/// <summary>A B737NAV component: knows its parent NAV gauge (map mode, range, centre, heading).</summary>
public abstract class NavComponent : GaugeComponent
{
    protected B737NAV m_NAVGauge = null!;
    public void SetNAVGauge(B737NAV g) => m_NAVGauge = g;
}
