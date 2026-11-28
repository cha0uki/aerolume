namespace Aerolume.Core.Sim;

/// <summary>
/// Procedural terrain: a flat airport plateau stretched along the runway, then hills, ridges and mountains.
/// The rendered mesh and the physics both use <see cref="SurfaceHeight"/>, so wheels sit on what you see.
/// </summary>
public static class Terrain
{
    public const float AirportElevation = 0;
    public const float FlatRadius = 4_000, BlendDistance = 4_000;
    public const float Size = 48_000, GridSpacing = 150;

    public static float Height(float x, float z)
    {
        float d = MathF.Sqrt(x * x + z * z * 0.2f);
        float blend = M.SmoothStep(FlatRadius, FlatRadius + BlendDistance, d);
        if (blend <= 0) return AirportElevation;
        float n = Fbm(x * 0.00018f, z * 0.00018f);
        float hills = n * 260;
        float mountains = MathF.Pow(MathF.Max(n - 0.45f, 0) / 0.55f, 2) * 1_700;
        float ridge = (1 - MathF.Abs(Fbm(x * 0.00006f + 13.7f, z * 0.00006f - 4.1f) * 2 - 1)) * 300;
        return AirportElevation + blend * (hills + mountains + ridge * M.SmoothStep(9_000, 16_000, d));
    }

    /// <summary>Height matching the rendered grid (bilinear), used by physics.</summary>
    public static float SurfaceHeight(float x, float z)
    {
        const float half = Size / 2;
        if (MathF.Abs(x) >= half || MathF.Abs(z) >= half) return AirportElevation;
        float gx = (x + half) / GridSpacing, gz = (z + half) / GridSpacing;
        float ix = MathF.Floor(gx), iz = MathF.Floor(gz);
        float fx = gx - ix, fz = gz - iz;
        float x0 = ix * GridSpacing - half, z0 = iz * GridSpacing - half;
        float h00 = Height(x0, z0), h10 = Height(x0 + GridSpacing, z0);
        float h01 = Height(x0, z0 + GridSpacing), h11 = Height(x0 + GridSpacing, z0 + GridSpacing);
        return M.Lerp(M.Lerp(h00, h10, fx), M.Lerp(h01, h11, fx), fz);
    }

    static float Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)(x * 374_761_393 + z * 668_265_263);
            h = (h ^ (h >> 13)) * 1_274_126_177u;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65_535f;
        }
    }

    static float ValueNoise(float x, float z)
    {
        float ix = MathF.Floor(x), iz = MathF.Floor(z);
        float fx = x - ix, fz = z - iz;
        float ux = fx * fx * (3 - 2 * fx), uz = fz * fz * (3 - 2 * fz);
        int xi = (int)ix, zi = (int)iz;
        return M.Lerp(M.Lerp(Hash(xi, zi), Hash(xi + 1, zi), ux), M.Lerp(Hash(xi, zi + 1), Hash(xi + 1, zi + 1), ux), uz);
    }

    public static float Fbm(float x, float z)
    {
        float sum = 0, amp = 0.5f, freq = 1, norm = 0;
        for (int i = 0; i < 5; i++)
        {
            sum += ValueNoise(x * freq, z * freq) * amp;
            norm += amp; amp *= 0.5f; freq *= 2.03f;
        }
        return sum / norm;
    }
}
