#!/usr/bin/env python3
"""Post-processing for the generated B737NAV port (run after tools/ogc2cs.py ... B737NAV).

- drops the layers that need data Aerolume doesn't have (weather radar, terrain DEM, TCAS) and the
  xpopengc FMC layer (replaced by B737NAVRouteLayer, written for Aerolume's FMS);
- gives the components their NAV gauge link and the gauge its inline header accessors.
"""
import os, re, sys

d = sys.argv[1] if len(sys.argv) > 1 else 'src/Aerolume.Core/Avionics/B737/B737NAV'
for f in ['B737NAVDrawDEM.cs', 'B737NAVDrawWXR.cs', 'B737NAVDrawTCAS.cs', 'B737NAVDrawFMC.cs']:
    p = os.path.join(d, f)
    if os.path.exists(p):
        os.remove(p)

p = os.path.join(d, 'B737NAV.cs')
s = open(p).read()
for comp in ['DEM', 'WXR', 'TCAS']:
    s = re.sub(r'\n[ \t]*var pDraw' + comp + r' = new B737NAVDraw' + comp + r'\(\);(?:\n[ \t]*pDraw' + comp + r'\.[^\n]*)+\n[ \t]*this\.AddGaugeComponent\(pDraw' + comp + r'\);',
               '\n  // (Aerolume: ' + comp + ' layer not ported)', s)
s = s.replace('var pDrawFMC = new B737NAVDrawFMC();', 'var pDrawFMC = new B737NAVRouteLayer();   // Aerolume: route layer fed by the Aerolume FMS')
s = s.replace('public class B737NAV : Gauge', 'public partial class B737NAV : Gauge')
open(p, 'w').write(s)

for f in os.listdir(d):
    if not f.endswith('.cs') or f == 'B737NAV.cs':
        continue
    p = os.path.join(d, f)
    s = open(p).read()
    s = re.sub(r'public class (B737NAV\w+) : GaugeComponent', r'public class \1 : NavComponent', s)
    open(p, 'w').write(s)

open(os.path.join(d, 'B737NAV.Accessors.cs'), 'w').write('''// Inline accessors from xpopengc's ogcB737NAV.h and the components' NAV gauge link.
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
''')
print('navpatch applied to', d)
