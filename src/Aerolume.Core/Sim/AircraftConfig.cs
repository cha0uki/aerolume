using System.Numerics;

namespace Aerolume.Core.Sim;

public readonly record struct GearLeg(Vector3 Position, float Stiffness, float Damping, bool Steerable, bool Braked);

/// <summary>Flight-model parameters. Defaults describe the generic AL-220; see AircraftDefinition for other types. All values are SI.</summary>
public sealed class AircraftConfig
{
    public string Name = "AL-220";
    public float RotateKt = 140, ApproachKt = 138, ApproachThrottle = 0.42f;
    public int TakeoffFlap = 1;
    public float EmptyMass = 44_000, FuelMass = 9_000, PayloadMass = 12_000;
    public float Mass => EmptyMass + FuelMass + PayloadMass;
    public Vector3 Inertia = new(3.4e6f, 5.6e6f, 2.4e6f);    // about body x (pitch), y (yaw), z (roll)

    public float WingArea = 122, WingSpan = 34, MeanChord = 4.2f;

    public float MaxThrust = 2 * 108_000;   // N, sea level static, both engines
    public float SpoolRate = 0.45f;

    public float Cl0 = 0.22f, ClAlpha = 5.4f, StallAlpha = 0.26f, PostStallDrop = 0.45f;
    public float Cd0 = 0.021f, InducedK = 0.045f, GearCd = 0.018f, SpoilerCd = 0.06f, SpoilerLiftLoss = 0.45f;

    public string[] FlapLabels = { "0", "1", "2", "3", "FULL" };
    public float[] FlapCl = { 0, 0.30f, 0.55f, 0.80f, 1.05f };
    public float[] FlapCd = { 0, 0.008f, 0.018f, 0.035f, 0.060f };
    public float[] FlapStallDelta = { 0, -0.01f, -0.02f, -0.03f, -0.04f };
    public float[] FlapCm = { 0, -0.02f, -0.04f, -0.06f, -0.08f };
    public float[] FlapMaxKt = { 999, 230, 215, 195, 177 };
    public float GearMaxKt = 270;

    public float Cm0 = 0.08f, CmAlpha = -1.1f, CmElevator = 0.69f, CmQ = -18f, TrimPerUnit = 0.35f;
    public float ClAileron = 0.11f, ClP = -0.55f, ClBeta = -0.08f;
    public float CnBeta = 0.12f, CnRudder = 0.075f, CnR = -0.18f, CyBeta = -0.9f;

    public GearLeg[] Gear =
    {
        new(new Vector3(0, -3.05f, -12.5f), 5.0e5f, 9.0e4f, true, false),
        new(new Vector3(-3.6f, -3.15f, 0.9f), 1.6e6f, 2.4e5f, false, true),
        new(new Vector3(3.6f, -3.15f, 0.9f), 1.6e6f, 2.4e5f, false, true),
    };
    /// <summary>Points that scrape if the gear is up: nose, tail, engines, wingtips.</summary>
    public Vector3[] StructurePoints =
    {
        new(0, -1.9f, -18), new(0, 0.9f, 17), new(-5.8f, -2.6f, -1.5f), new(5.8f, -2.6f, -1.5f),
        new(-17, 0.6f, 4), new(17, 0.6f, 4),
    };
    public float RollingResistance = 0.018f, BrakeFriction = 0.55f, LateralFriction = 0.85f;
    public float MaxSteerAngle = 1.15f, CrashVerticalSpeed = 4.5f;
}
