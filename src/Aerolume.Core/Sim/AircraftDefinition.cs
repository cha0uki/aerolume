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
    public static readonly AircraftDefinition B737_800 = Boeing737();
    public static AircraftDefinition Default => B737_800;
    public static readonly AircraftDefinition[] All = { B737_800, B787_8 };
    public static AircraftDefinition ById(string? id) => All.FirstOrDefault(a => a.Id == id) ?? Default;

    /// <summary>Optional imported flight deck: maps model units to body metres (eye point and scale).</summary>
    public Vector3 CockpitModelEye = new(-7.0f, -0.6f, -9.6f);
    public float CockpitModelScale = 0.1f;

    static AircraftDefinition Boeing787()
    {
        // 787-8 published dimensions: length 56.7 m, span 60.1 m, fuselage 5.77 m wide, wing area ≈ 360 m²,
        // MTOW 228 t, two ~280 kN turbofans. Masses below are a typical medium-range load.
        var c = new AircraftConfig
        {
            Name = "787-8",
            RotateKt = 150, ApproachKt = 142, ApproachThrottle = 0.40f, TakeoffFlap = 2,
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

    static AircraftDefinition Boeing737()
    {
        // 737-800 published figures: length 39.5 m, span 35.8 m (blended winglets), wing area 124.6 m²,
        // fuselage 3.76 m wide, MTOW 79 t, two CFM56-7B (~121 kN each). Typical medium load below.
        var c = new AircraftConfig
        {
            Name = "737-800",
            RotateKt = 145, ApproachKt = 145, ApproachThrottle = 0.50f, TakeoffFlap = 3,
            EmptyMass = 41_400, FuelMass = 11_000, PayloadMass = 14_500,
            Inertia = new Vector3(3.8e6f, 6.3e6f, 2.7e6f),
            WingArea = 124.6f, WingSpan = 35.8f, MeanChord = 3.96f,
            MaxThrust = 2 * 121_000, SpoolRate = 0.45f,
            Cl0 = 0.22f, ClAlpha = 5.3f, StallAlpha = 0.255f,
            Cd0 = 0.0205f, InducedK = 0.043f, GearCd = 0.018f,
            FlapLabels = new[] { "UP", "1", "2", "5", "10", "15", "25", "30", "40" },
            FlapCl = new[] { 0f, 0.12f, 0.20f, 0.32f, 0.45f, 0.58f, 0.76f, 0.92f, 1.06f },
            FlapCd = new[] { 0f, 0.004f, 0.007f, 0.012f, 0.020f, 0.028f, 0.042f, 0.055f, 0.072f },
            FlapStallDelta = new[] { 0f, -0.004f, -0.008f, -0.012f, -0.018f, -0.024f, -0.03f, -0.035f, -0.04f },
            FlapCm = new[] { 0f, -0.01f, -0.015f, -0.025f, -0.035f, -0.045f, -0.06f, -0.07f, -0.08f },
            FlapMaxKt = new[] { 999f, 250, 250, 250, 210, 200, 190, 175, 162 },
            GearMaxKt = 270,
            Gear = new GearLeg[]
            {
                new(new Vector3(0, -3.35f, -14.6f), 5.0e5f, 9.0e4f, true, false),
                new(new Vector3(-2.86f, -3.40f, 1.0f), 1.7e6f, 2.5e5f, false, true),
                new(new Vector3(2.86f, -3.40f, 1.0f), 1.7e6f, 2.5e5f, false, true),
            },
            StructurePoints = new Vector3[]
            {
                new(0, -2.0f, -18.3f), new(0, 0.55f, 20.4f), new(-4.9f, -2.95f, -6f), new(4.9f, -2.95f, -6f),
                new(-17.9f, 1.2f, 7.5f), new(17.9f, 1.2f, 7.5f),
            },
            MaxSteerAngle = 1.2f,
        };
        return new AircraftDefinition
        {
            Id = "b738", DisplayName = "737-800", Config = c,
            BuildModel = Boeing737Builder.Build,
            CockpitEye = new Vector3(-0.53f, 0.95f, -15.9f),
            NavLeft = new(-17.25f, -0.55f, 5.2f), NavRight = new(17.25f, -0.55f, 5.2f), TailLight = new(0, 0.6f, 20.9f),
            BeaconTop = new(0, 2.05f, -2.0f), BeaconBottom = new(0, -2.05f, 2.0f),
            StrobeLeft = new(-17.3f, -0.55f, 5.7f), StrobeRight = new(17.3f, -0.55f, 5.7f),
            LandingLights = new[] { new Vector3(-2.6f, -1.6f, -5.5f), new Vector3(2.6f, -1.6f, -5.5f) },
            TaxiLight = new(0, -2.4f, -14.7f),
            ChaseDistance = 52, ChaseHeight = 11, OrbitDistance = 62, ShadowExtent = 72, GearRetractLift = 1.5f,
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
