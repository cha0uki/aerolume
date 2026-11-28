import Foundation
import simd

/// A landing gear contact point, in body coordinates relative to the centre of gravity.
struct GearLeg {
    var position: SIMD3<Float>
    var stiffness: Float      // N per metre of compression
    var damping: Float        // N per m/s
    var steerable: Bool
    var braked: Bool
}

/// Parameters for a generic medium twin-jet airliner (original design, "AL-220").
struct AircraftConfig {
    var name = "AL-220 Twinjet"
    var emptyMass: Float = 44_000
    var fuelMass: Float = 9_000
    var payloadMass: Float = 12_000
    var mass: Float { emptyMass + fuelMass + payloadMass }

    // Principal moments of inertia about body x (pitch), y (yaw), z (roll), kg·m².
    var inertia = SIMD3<Float>(3.4e6, 5.6e6, 2.4e6)

    // Geometry
    var wingArea: Float = 122
    var wingSpan: Float = 34
    var meanChord: Float = 4.2

    // Propulsion
    var maxThrust: Float = 2 * 108_000      // N at sea level, static, both engines
    var spoolRate: Float = 0.45              // fraction of full thrust per second

    // Lift: CL = cl0 + clAlpha * alpha (+ flaps), linear until stall.
    var cl0: Float = 0.22
    var clAlpha: Float = 5.4                 // per radian
    var stallAlpha: Float = 0.26             // ~15 degrees, clean
    var postStallDrop: Float = 0.45          // fraction of CLmax lost well past stall

    // Drag polar: CD = cd0 + k * CL² (+ flaps, gear, spoilers).
    var cd0: Float = 0.021
    var inducedK: Float = 0.045
    var gearCD: Float = 0.018
    var spoilerCD: Float = 0.06
    var spoilerLiftLoss: Float = 0.45

    // Flap detents: label, extra CL, extra CD, stall angle change (rad), pitching moment.
    var flapLabels = ["UP", "1", "2", "3", "FULL"]
    var flapCL: [Float] = [0, 0.30, 0.55, 0.80, 1.05]
    var flapCD: [Float] = [0, 0.008, 0.018, 0.035, 0.060]
    var flapStallDelta: [Float] = [0, -0.01, -0.02, -0.03, -0.04]
    var flapCm: [Float] = [0, -0.02, -0.04, -0.06, -0.08]
    var flapMaxSpeedKt: [Float] = [999, 230, 215, 195, 177]
    var gearMaxSpeedKt: Float = 270

    // Stability and control derivatives (per radian, per unit input, or per non-dimensional rate).
    var cm0: Float = 0.03
    var cmAlpha: Float = -1.1
    var cmElevator: Float = 1.25
    var cmQ: Float = -18
    var trimElevatorPerUnit: Float = 0.35

    var clAileron: Float = 0.11
    var clP: Float = -0.55
    var clBeta: Float = -0.08

    var cnBeta: Float = 0.12
    var cnRudder: Float = 0.075
    var cnR: Float = -0.18
    var cyBeta: Float = -0.9

    // Ground handling
    var gear: [GearLeg] = [
        GearLeg(position: SIMD3(0, -3.05, -12.5), stiffness: 5.0e5, damping: 9.0e4, steerable: true, braked: false),
        GearLeg(position: SIMD3(-3.6, -3.15, 0.9), stiffness: 1.6e6, damping: 2.4e5, steerable: false, braked: true),
        GearLeg(position: SIMD3(3.6, -3.15, 0.9), stiffness: 1.6e6, damping: 2.4e5, steerable: false, braked: true),
    ]
    /// Points that scrape the ground if the gear is up or collapses (nose, tail, engines, wingtips).
    var structurePoints: [SIMD3<Float>] = [
        SIMD3(0, -1.9, -18), SIMD3(0, 0.9, 17), SIMD3(-5.8, -2.6, -1.5), SIMD3(5.8, -2.6, -1.5),
        SIMD3(-17, 0.6, 4), SIMD3(17, 0.6, 4),
    ]
    var rollingResistance: Float = 0.018
    var brakeFriction: Float = 0.55
    var lateralFriction: Float = 0.85
    var maxSteerAngle: Float = 1.15          // rad at walking pace
    var crashVerticalSpeed: Float = 4.5      // m/s at touchdown (~900 fpm)
}
