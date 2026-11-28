import Foundation
import simd

// World frame: x = east, y = up, z = south (north is -z).
// Body frame (same convention as SceneKit): x = right wing, y = up, -z = nose.

@inline(__always) func clampf(_ v: Float, _ lo: Float, _ hi: Float) -> Float { min(max(v, lo), hi) }
@inline(__always) func lerpf(_ a: Float, _ b: Float, _ t: Float) -> Float { a + (b - a) * t }
@inline(__always) func smoothstepf(_ e0: Float, _ e1: Float, _ x: Float) -> Float {
    let t = clampf((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)
}

enum Units {
    static let ktPerMps: Float = 1.943844
    static let ftPerM: Float = 3.28084
    static let fpmPerMps: Float = 196.8504
    static let g: Float = 9.80665
}

extension simd_quatf {
    /// Rotate a body-frame vector into the world frame.
    @inline(__always) func toWorld(_ v: SIMD3<Float>) -> SIMD3<Float> { act(v) }
    /// Rotate a world-frame vector into the body frame.
    @inline(__always) func toBody(_ v: SIMD3<Float>) -> SIMD3<Float> { inverse.act(v) }
}

/// International Standard Atmosphere (troposphere only, good to ~36,000 ft).
enum Atmosphere {
    static func density(altitude h: Float) -> Float {
        let t = max(288.15 - 0.0065 * h, 216.65)
        return 1.225 * pow(t / 288.15, 4.2559)
    }
}
