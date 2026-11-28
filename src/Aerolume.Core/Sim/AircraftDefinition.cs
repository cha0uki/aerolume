using System.Numerics;
using Aerolume.Core.Meshes;

namespace Aerolume.Core.Sim;

/// <summary>Everything type-specific: flight model, 3D model, camera and light positions (body frame).</summary>
public sealed class AircraftDefinition
{
    public string Id = "", DisplayName = "";
    public AircraftConfig Config = new();
    public Func<AircraftModel> BuildModel = () => throw new InvalidOperationException();
    public Vector3 CockpitEye;
    public Vector3 NavLeft, NavRight, TailLight, BeaconTop, BeaconBottom, StrobeLeft, StrobeRight;
    public Vector3[] LandingLights = Array.Empty<Vector3>();
    public Vector3 TaxiLight;
    public float ChaseDistance = 52, ChaseHeight = 12, OrbitDistance = 62, ShadowExtent = 72;
    public float GearRetractLift = 1.6f;

    public static readonly AircraftDefinition B787_8 = Boeing787();
    public static readonly AircraftDefinition AL220 = Generic();
    public static AircraftDefinition Default => B787_8;

    static AircraftDefinition Boeing787()
    {
        // 787-8 published dimensions: length 56.7 m, span 60.1 m, fuselage 5.77 m wide, wing area ≈ 360 m²,
        // MTOW 228 t, two ~280 kN turbofans. Masses below are a typical medium-range load.
        var c = new AircraftConfig
        {
            Name = "787-8",
            RotateKt = 150, ApproachKt = 142, ApproachThrottle = 0.40f,
            EmptyMass = 120_000, FuelMass = 36_000, PayloadMass = 18_000,
            Inertia = new Vector3(1.85e7f, 2.9e7f, 1.25e7f),
            WingArea = 360, WingSpan = 60.1f, MeanChord = 7.0f,
            MaxThrust = 2 * 280_000, SpoolRate = 0.38f,
            Cl0 = 0.25f, ClAlpha = 5.7f, StallAlpha = 0.25f,
            Cd0 = 0.0185f, InducedK = 0.037f, GearCd = 0.016f,
            FlapLabels = new[] { "UP", "1", "5", "15", "20", "25", "30" },
            FlapCl = new[] { 0f, 0.15f, 0.33f, 0.52f, 0.68f, 0.84f, 1.0f },
            FlapCd = new[] { 0f, 0.004f, 0.010f, 0.020f, 0.030f, 0.044f, 0.058f },
            FlapStallDelta = new[] { 0f, -0.005f, -0.01f, -0.018f, -0.024f, -0.03f, -0.035f },
            FlapCm = new[] { 0f, -0.01f, -0.025f, -0.04f, -0.055f, -0.068f, -0.08f },
            FlapMaxKt = new[] { 999f, 255, 235, 205, 195, 180, 175 },
            GearMaxKt = 270,
            Gear = new GearLeg[]
            {
                new(new Vector3(0, -5.5f, -21.6f), 1.25e6f, 2.3e5f, true, false),
                new(new Vector3(-4.9f, -5.6f, 1.6f), 4.3e6f, 6.4e5f, false, true),
                new(new Vector3(4.9f, -5.6f, 1.6f), 4.3e6f, 6.4e5f, false, true),
            },
            StructurePoints = new Vector3[]
            {
                new(0, -3.0f, -27.2f), new(0, 0.6f, 28.6f), new(-9.8f, -5.0f, -9.5f), new(9.8f, -5.0f, -9.5f),
                new(-30, 1.9f, 13), new(30, 1.9f, 13),
            },
            MaxSteerAngle = 1.2f,
        };
        return new AircraftDefinition
        {
            Id = "b788", DisplayName = "787-8", Config = c,
            BuildModel = DreamlinerBuilder.Build,
            CockpitEye = new Vector3(-0.62f, 1.05f, -23.4f),
            NavLeft = new(-30.15f, 1.95f, 13.6f), NavRight = new(30.15f, 1.95f, 13.6f), TailLight = new(0, 1.15f, 29.25f),
            BeaconTop = new(0, 3.05f, -1.0f), BeaconBottom = new(0, -3.05f, 1.5f),
            StrobeLeft = new(-30.2f, 1.95f, 14.2f), StrobeRight = new(30.2f, 1.95f, 14.2f),
            LandingLights = new[] { new Vector3(-4.3f, -2.5f, -8.8f), new Vector3(4.3f, -2.5f, -8.8f) },
            TaxiLight = new(0, -3.7f, -21.7f),
            ChaseDistance = 78, ChaseHeight = 17, OrbitDistance = 95, ShadowExtent = 120, GearRetractLift = 2.4f,
        };
    }

    static AircraftDefinition Generic() => new()
    {
        Id = "al220", DisplayName = "AL-220", Config = new AircraftConfig(),
        BuildModel = AircraftMeshBuilder.Build,
        CockpitEye = new(-0.55f, 1.0f, -16.2f),
        NavLeft = new(-17.2f, 0.05f, 3.6f), NavRight = new(17.2f, 0.05f, 3.6f), TailLight = new(0, 1.2f, 22.6f),
        BeaconTop = new(0, 2.1f, 1.5f), BeaconBottom = new(0, -2.15f, 2.5f),
        StrobeLeft = new(-17.25f, 0.05f, 4.1f), StrobeRight = new(17.25f, 0.05f, 4.1f),
        LandingLights = new[] { new Vector3(-4.0f, -1.6f, -6.5f), new Vector3(4.0f, -1.6f, -6.5f) },
        TaxiLight = new(0, -2.2f, -12.6f),
    };
}
