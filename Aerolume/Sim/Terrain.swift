import Foundation
import simd

/// Procedural terrain: a flat airport plateau surrounded by rolling hills and mountains.
/// The same height function feeds the rendered mesh and the physics, so wheels sit on what you see.
enum Terrain {
    static let airportElevation: Float = 0
    static let airportFlatRadius: Float = 4_000
    static let blendDistance: Float = 4_000
    static let size: Float = 48_000          // rendered terrain is size × size metres
    static let gridSpacing: Float = 150

    /// Exact height at a point (metres above sea level).
    static func height(x: Float, z: Float) -> Float {
        // Flat zone is stretched along the runway (z) so both final approaches stay clear of hills.
        let d = (x * x + z * z * 0.2).squareRoot()
        let blend = smoothstepf(airportFlatRadius, airportFlatRadius + blendDistance, d)
        if blend <= 0 { return airportElevation }
        let n = fbm(x * 0.00018, z * 0.00018)               // 0...1
        let hills = n * 260
        let mountains = pow(max(n - 0.45, 0) / 0.55, 2.0) * 1_700
        let ridge = (1 - abs(fbm(x * 0.00006 + 13.7, z * 0.00006 - 4.1) * 2 - 1)) * 300
        return airportElevation + blend * (hills + mountains + ridge * smoothstepf(9_000, 16_000, d))
    }

    /// Height matching the rendered triangle mesh (bilinear over the grid), used by the physics.
    static func surfaceHeight(x: Float, z: Float) -> Float {
        let half = size / 2
        if abs(x) >= half || abs(z) >= half { return airportElevation }
        let gx = (x + half) / gridSpacing, gz = (z + half) / gridSpacing
        let ix = floor(gx), iz = floor(gz)
        let fx = gx - ix, fz = gz - iz
        let x0 = ix * gridSpacing - half, z0 = iz * gridSpacing - half
        let h00 = height(x: x0, z: z0), h10 = height(x: x0 + gridSpacing, z: z0)
        let h01 = height(x: x0, z: z0 + gridSpacing), h11 = height(x: x0 + gridSpacing, z: z0 + gridSpacing)
        return lerpf(lerpf(h00, h10, fx), lerpf(h01, h11, fx), fz)
    }

    // MARK: - Noise

    private static func hash(_ x: Int32, _ z: Int32) -> Float {
        var h = UInt32(bitPattern: x &* 374_761_393 &+ z &* 668_265_263)
        h = (h ^ (h >> 13)) &* 1_274_126_177
        h ^= h >> 16
        return Float(h & 0xFFFF) / 65_535
    }

    private static func valueNoise(_ x: Float, _ z: Float) -> Float {
        let ix = floor(x), iz = floor(z)
        let fx = x - ix, fz = z - iz
        let ux = fx * fx * (3 - 2 * fx), uz = fz * fz * (3 - 2 * fz)
        let xi = Int32(ix), zi = Int32(iz)
        let a = hash(xi, zi), b = hash(xi + 1, zi), c = hash(xi, zi + 1), d = hash(xi + 1, zi + 1)
        return lerpf(lerpf(a, b, ux), lerpf(c, d, ux), uz)
    }

    static func fbm(_ x: Float, _ z: Float) -> Float {
        var sum: Float = 0, amp: Float = 0.5, freq: Float = 1, norm: Float = 0
        for _ in 0..<5 {
            sum += valueNoise(x * freq, z * freq) * amp
            norm += amp
            amp *= 0.5
            freq *= 2.03
        }
        return sum / norm
    }
}
