using System.Numerics;

namespace Aerolume.Core.World;

public enum LampKind { RunwayEdge, RunwayEdgeCaution, Threshold, RunwayEnd, Approach, PapiWhite, PapiRed, TaxiEdge, TaxiCenter, Flood, Obstruction }

public readonly record struct Lamp(Vector3 Position, Vector4 Color, float Size, LampKind Kind);

/// <summary>Layout of the home airport. Runway 36/18 runs north–south along z, threshold 36 in the south.</summary>
public static class Airport
{
    public const string Name = "Aerolume Intl";
    public const float RunwayLength = 3_000, RunwayWidth = 45;
    public const float SouthThresholdZ = RunwayLength / 2;
    public const float TaxiwayX = 190, TaxiwayWidth = 23;
    public const float TerminalX = 430;
    public static readonly Vector3 TowerPosition = new(320, 60, 140);
    public static readonly float[] ConnectorZ = { -RunwayLength / 2 + 60, -500, 500, RunwayLength / 2 - 60 };

    public static readonly Vector4 White = new(1.0f, 0.96f, 0.86f, 1);
    public static readonly Vector4 Amber = new(1.0f, 0.74f, 0.30f, 1);
    public static readonly Vector4 Green = new(0.25f, 1.0f, 0.45f, 1);
    public static readonly Vector4 Red = new(1.0f, 0.16f, 0.12f, 1);
    public static readonly Vector4 Blue = new(0.25f, 0.45f, 1.0f, 1);

    public static List<Lamp> Lamps()
    {
        var l = new List<Lamp>();
        float half = RunwayLength / 2, edge = RunwayWidth / 2 + 1.5f;
        for (float z = -half; z <= half + 0.1f; z += 60)
        {
            bool caution = z < -half + 600;     // last 600 m for runway 36 departures are amber
            foreach (var x in new[] { -edge, edge })
                l.Add(new Lamp(new Vector3(x, 0.45f, z), caution ? Amber : White, 0.9f, caution ? LampKind.RunwayEdgeCaution : LampKind.RunwayEdge));
        }
        for (float x = -edge; x <= edge + 0.01f; x += 3.5f)
        {
            l.Add(new Lamp(new Vector3(x, 0.45f, half + 2), Green, 1.0f, LampKind.Threshold));
            l.Add(new Lamp(new Vector3(x, 0.45f, -half - 2), Red, 1.0f, LampKind.RunwayEnd));
        }
        // Centre-row approach lights with crossbars, 900 m
        for (int k = 1; k <= 30; k++)
        {
            float z = half + k * 30;
            l.Add(new Lamp(new Vector3(0, 1.2f, z), White, 1.3f, LampKind.Approach));
            if (k % 5 == 0)
                for (float x = -15; x <= 15.01f; x += 3) l.Add(new Lamp(new Vector3(x, 1.2f, z), White, 1.1f, LampKind.Approach));
        }
        // PAPI for runway 36: 2 white + 2 red on a 3° path (colours resolved per frame from eye height)
        foreach (var x in new[] { -38f, -46f, -54f, -62f })
            l.Add(new Lamp(new Vector3(x, 1.0f, half - 400), White, 1.6f, LampKind.PapiWhite));
        // Taxiway edge (blue) and centreline (green)
        for (float z = -half; z <= half; z += 50)
        {
            l.Add(new Lamp(new Vector3(TaxiwayX - TaxiwayWidth / 2 - 1, 0.35f, z), Blue, 0.7f, LampKind.TaxiEdge));
            l.Add(new Lamp(new Vector3(TaxiwayX + TaxiwayWidth / 2 + 1, 0.35f, z), Blue, 0.7f, LampKind.TaxiEdge));
            l.Add(new Lamp(new Vector3(TaxiwayX, 0.12f, z + 25), Green, 0.45f, LampKind.TaxiCenter));
        }
        // Apron floodlight heads and tower obstruction light
        for (float z = -300; z <= 300; z += 150) l.Add(new Lamp(new Vector3(TerminalX - 150, 24, z), new Vector4(1, 0.85f, 0.6f, 1), 3.0f, LampKind.Flood));
        l.Add(new Lamp(TowerPosition + new Vector3(0, 9, 0), Red, 1.5f, LampKind.Obstruction));
        return l;
    }

    /// <summary>Apron floodlights as real light sources (position, direction, colour·intensity, range).</summary>
    public static IEnumerable<(Vector3 pos, Vector3 dir, Vector3 color, float range)> Floodlights()
    {
        for (float z = -300; z <= 300; z += 150)
            yield return (new Vector3(TerminalX - 150, 24, z), Vector3.Normalize(new Vector3(-0.6f, -1, 0)), new Vector3(1, 0.85f, 0.6f) * 2.2f, 140);
    }
}
