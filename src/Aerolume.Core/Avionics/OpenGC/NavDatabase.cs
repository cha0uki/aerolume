// Aerolume - navigation database objects in the shape xpopengc's ND code expects.
// Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later

namespace Aerolume.Core.Avionics.OpenGC;

/// <summary>A fix, navaid or airport. Navaid types follow X-Plane: 2 NDB, 3 VOR, 12/13 DME.</summary>
public sealed class GeographicObject
{
    public string Id = "";
    public double Lat, Lon;
    public int NavaidType;
    public float Freq;
    public string GetIdentification() => Id;
    public float GetDegreeLat() => (float)Lat;
    public float GetDegreeLon() => (float)Lon;
    public int GetNavaidType() => NavaidType;
    public float GetFreq() => Freq;
}

/// <summary>Objects hashed by 1° lat/lon tiles.</summary>
public sealed class GeographicHash
{
    public readonly List<GeographicObject> Items = new();
    /// <summary>Objects in the 1° tile containing (lat, lon), like xpopengc's per-degree hash.</summary>
    public List<GeographicObject> GetListAtLatLon(float lat, float lon)
    {
        int la = (int)MathF.Floor(lat), lo = (int)MathF.Floor(lon);
        var list = new List<GeographicObject>();
        foreach (var o in Items) if ((int)Math.Floor(o.Lat) == la && (int)Math.Floor(o.Lon) == lo) list.Add(o);
        return list;
    }
}

public sealed class NavDatabase
{
    readonly GeographicHash fixes = new(), navaids = new(), airports = new();
    public GeographicHash GetFixHash() => fixes;
    public GeographicHash GetNavaidHash() => navaids;
    public GeographicHash GetAirportHash() => airports;
    public List<GeographicObject> GetFixList() => fixes.Items;
    public List<GeographicObject> GetNavaidList() => navaids.Items;
    public List<GeographicObject> GetAirportList() => airports.Items;
    public object? GetTerrainData() => null;
    public object? GetShorelineData() => null;

    public void Clear() { fixes.Items.Clear(); navaids.Items.Clear(); airports.Items.Clear(); }
    public void AddFix(string id, double lat, double lon) => fixes.Items.Add(new GeographicObject { Id = id, Lat = lat, Lon = lon });
    public void AddNavaid(string id, double lat, double lon, int type, float freq) => navaids.Items.Add(new GeographicObject { Id = id, Lat = lat, Lon = lon, NavaidType = type, Freq = freq });
    public void AddAirport(string id, double lat, double lon) => airports.Items.Add(new GeographicObject { Id = id, Lat = lat, Lon = lon });
}
