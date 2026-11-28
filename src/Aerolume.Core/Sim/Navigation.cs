using System.Numerics;
using Aerolume.Core.World;

namespace Aerolume.Core.Sim;

/// <summary>
/// Places Aerolume's (fictional) world on the globe so the 737 navigation display can work in lat/lon.
/// World axes: x east, z south (metres); the airport reference point is the world origin.
/// </summary>
public static class GeoRef
{
    public const double OriginLat = 46.62, OriginLon = 8.47;          // fictional; magnetic variation taken as 0
    const double EarthR = 6378137.0;
    static readonly double cosLat = Math.Cos(OriginLat * Math.PI / 180);

    public static (double lat, double lon) ToLatLon(float x, float z) =>
        (OriginLat + -z / EarthR * 180 / Math.PI, OriginLon + x / (EarthR * cosLat) * 180 / Math.PI);

    public static Vector2 ToWorld(double lat, double lon) =>
        new((float)((lon - OriginLon) * Math.PI / 180 * EarthR * cosLat), (float)(-(lat - OriginLat) * Math.PI / 180 * EarthR));

    /// <summary>True bearing in degrees from a to b (x east, y = world z south).</summary>
    public static float Bearing(Vector2 a, Vector2 b) => (MathF.Atan2(b.X - a.X, -(b.Y - a.Y)) * 180 / MathF.PI + 360) % 360;
}

public sealed class Waypoint
{
    public required string Name;
    public required Vector2 Pos;                 // world x, z
    public float AltFt;                          // 0 = no constraint
    public bool IsRunway => Name.StartsWith("RW", StringComparison.Ordinal);
    public (double lat, double lon) LatLon => GeoRef.ToLatLon(Pos.X, Pos.Y);
}

/// <summary>Fixes, navaids and routes around Aerolume Intl (all fictional).</summary>
public static class NavWorld
{
    public const string AirportId = "XALM";
    public const float Nm = 1852;
    static Vector2 P(float eastNm, float southNm) => new(eastNm * Nm, southNm * Nm);
    static readonly float ThrS = Airport.SouthThresholdZ, ThrN = -Airport.SouthThresholdZ;

    public static readonly Waypoint[] Fixes =
    {
        new() { Name = "NORVA", Pos = P(0, -9) },
        new() { Name = "KESTA", Pos = P(7, -8) },
        new() { Name = "LUMOS", Pos = P(11, -1) },
        new() { Name = "TIRAN", Pos = P(8, 8) },
        new() { Name = "SOVEN", Pos = P(4, 13) },
        new() { Name = "BRAVA", Pos = P(-7, 9) },
        new() { Name = "WESOR", Pos = P(-10, -1) },
        new() { Name = "DOVAN", Pos = P(-5, -10) },
        new() { Name = "CI36", Pos = new Vector2(0, ThrS + 9 * Nm), AltFt = 3000 },
        new() { Name = "FF36", Pos = new Vector2(0, ThrS + 5 * Nm), AltFt = 1600 },
        new() { Name = "CI18", Pos = new Vector2(0, ThrN - 9 * Nm), AltFt = 3000 },
        new() { Name = "FF18", Pos = new Vector2(0, ThrN - 5 * Nm), AltFt = 1600 },
        new() { Name = "RW36", Pos = new Vector2(0, ThrS) },
        new() { Name = "RW18", Pos = new Vector2(0, ThrN) },
    };

    /// <summary>VOR/DME on the field (X-Plane navaid type 3 = VOR).</summary>
    public static readonly (string id, Vector2 pos, int type, float freq)[] Navaids =
    {
        ("ALM", new Vector2(700, 300), 3, 113.30f),
        ("LMS", P(11, -1) + new Vector2(600, 0), 3, 116.85f),
    };

    public static Waypoint Fix(string name) => Fixes.First(f => f.Name == name);

    public static readonly (string name, string[] legs)[] Routes =
    {
        ("East circuit, RW36 to RW36", new[] { "RW36", "NORVA", "KESTA", "LUMOS", "TIRAN", "SOVEN", "CI36", "FF36", "RW36" }),
        ("West circuit, RW36 to RW36", new[] { "RW36", "DOVAN", "WESOR", "BRAVA", "CI36", "FF36", "RW36" }),
        ("Approach RW36", new[] { "SOVEN", "CI36", "FF36", "RW36" }),
        ("Approach RW18", new[] { "KESTA", "CI18", "FF18", "RW18" }),
    };
}

/// <summary>
/// A simple flight management computer: an active route, waypoint sequencing, and lateral guidance (LNAV).
/// </summary>
public sealed class Fms
{
    public string RouteName = "";
    public readonly List<Waypoint> Legs = new();
    /// <summary>Index of the active ("TO") waypoint, or -1 with no route.</summary>
    public int Active = -1;
    /// <summary>Start of a direct-to leg (the aircraft position when DIRECT TO was selected).</summary>
    Vector2? directFrom;
    public bool HasRoute => Active >= 0 && Active < Legs.Count;
    public Waypoint? ActiveWaypoint => HasRoute ? Legs[Active] : null;
    public event Action<string>? Announce;

    public void Load(string routeName, Vector2 aircraft)
    {
        var r = NavWorld.Routes.First(x => x.name == routeName);
        RouteName = r.name;
        Legs.Clear();
        foreach (var n in r.legs) Legs.Add(NavWorld.Fix(n));
        // the first leg starts at the first waypoint (usually the departure runway): head for the second one
        Active = Legs.Count > 1 ? 1 : 0;
        directFrom = Legs[0].IsRunway ? null : aircraft;
        if (!Legs[0].IsRunway) Active = 0;
    }

    public void Clear() { Legs.Clear(); Active = -1; RouteName = ""; directFrom = null; }

    public void DirectTo(int index, Vector2 aircraft)
    {
        if (index < 0 || index >= Legs.Count) return;
        Active = index; directFrom = aircraft;
        Announce?.Invoke($"DIRECT TO {Legs[index].Name}");
    }

    /// <summary>Start of the active leg.</summary>
    public Vector2 LegStart(Vector2 aircraft) => directFrom ?? (Active > 0 ? Legs[Active - 1].Pos : aircraft);

    public float DistanceToActiveNm(Vector2 aircraft) => HasRoute ? Vector2.Distance(aircraft, Legs[Active].Pos) / NavWorld.Nm : 0;

    /// <summary>Desired track (true, degrees) and signed cross-track error (metres, + = right of track).</summary>
    public (float track, float xtk) Guidance(Vector2 aircraft)
    {
        var a = LegStart(aircraft); var b = Legs[Active].Pos;
        var d = b - a;
        if (d.LengthSquared() < 1) return (GeoRef.Bearing(aircraft, b), 0);
        float track = GeoRef.Bearing(a, b);
        var n = Vector2.Normalize(d);
        var rel = aircraft - a;
        // right of track: positive cross product (x east, y south)
        float xtk = n.X * rel.Y - n.Y * rel.X;
        return (track, xtk);
    }

    /// <summary>Heading to fly for LNAV: the leg track plus an intercept angle proportional to cross-track error.</summary>
    public float LnavHeading(Vector2 aircraft)
    {
        var (track, xtk) = Guidance(aircraft);
        float intercept = Math.Clamp(xtk / NavWorld.Nm * 35f, -40f, 40f);
        return (track - intercept + 360) % 360;
    }

    /// <summary>Sequences to the next waypoint when the active one is reached (with turn anticipation).</summary>
    public void Update(Vector2 aircraft, float groundSpeedKt)
    {
        if (!HasRoute) return;
        var wp = Legs[Active];
        float dist = Vector2.Distance(aircraft, wp.Pos);
        float anticipation = 0;
        if (Active + 1 < Legs.Count)
        {
            float inbound = GeoRef.Bearing(LegStart(aircraft), wp.Pos);
            float outbound = GeoRef.Bearing(wp.Pos, Legs[Active + 1].Pos);
            float turn = MathF.Abs(((outbound - inbound) % 360 + 540) % 360 - 180);
            float v = groundSpeedKt * 0.5144f;
            float radius = v * v / (9.81f * MathF.Tan(25 * MathF.PI / 180));
            anticipation = MathF.Min(radius * MathF.Tan(turn * MathF.PI / 360), 3 * NavWorld.Nm);
        }
        // passed abeam (along-track beyond the waypoint) also counts as reached
        var a = LegStart(aircraft);
        var leg = wp.Pos - a;
        bool passed = leg.LengthSquared() > 1 && Vector2.Dot(aircraft - wp.Pos, Vector2.Normalize(leg)) > 0;
        if (dist < MathF.Max(anticipation, 0.3f * NavWorld.Nm) || (passed && dist < 2 * NavWorld.Nm))
        {
            if (Active + 1 < Legs.Count)
            {
                Active++; directFrom = null;
                Announce?.Invoke($"Next waypoint {Legs[Active].Name}");
            }
            else if (!wp.IsRunway || dist < 200) { Announce?.Invoke($"Route complete at {wp.Name}"); Active = Legs.Count; }
        }
    }
}
