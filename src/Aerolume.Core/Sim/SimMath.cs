using System.Numerics;

namespace Aerolume.Core.Sim;

// World frame: x = east, y = up, z = south (north is -z).
// Body frame: x = right wing, y = up, -z = nose.

public static class M
{
    public const float Deg = MathF.PI / 180f;
    public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float SmoothStep(float e0, float e1, float x)
    {
        float t = Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }
    public static Vector3 ToWorld(this Quaternion q, Vector3 v) => Vector3.Transform(v, q);
    public static Vector3 ToBody(this Quaternion q, Vector3 v) => Vector3.Transform(v, Quaternion.Conjugate(q));
    public static Vector3 Forward(this Quaternion q) => Vector3.Transform(-Vector3.UnitZ, q);
    public static Vector3 Up(this Quaternion q) => Vector3.Transform(Vector3.UnitY, q);
    public static Vector3 Right(this Quaternion q) => Vector3.Transform(Vector3.UnitX, q);
}

public static class Units
{
    public const float KtPerMps = 1.943844f;
    public const float FtPerM = 3.28084f;
    public const float FpmPerMps = 196.8504f;
    public const float G = 9.80665f;
}

/// <summary>International Standard Atmosphere, troposphere and lower stratosphere.</summary>
public static class Atmosphere
{
    public static float Density(float altitudeM)
    {
        float t = MathF.Max(288.15f - 0.0065f * altitudeM, 216.65f);
        return 1.225f * MathF.Pow(t / 288.15f, 4.2559f);
    }
}
