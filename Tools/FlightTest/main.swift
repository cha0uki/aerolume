// Headless flight-model checks. Build on a Mac:
//   swiftc -O ../../Aerolume/Sim/*.swift main.swift -o flighttest && ./flighttest
import Foundation
import simd

func report(_ label: String, _ m: FlightModel, _ t: Float) {
    let tm = m.telemetry
    print(String(format: "%@ t=%5.1fs IAS=%5.1fkt ALT=%6.0fft VS=%6.0ffpm PIT=%5.1f ROL=%5.1f AOA=%5.1f HDG=%5.1f G=%4.2f gnd=%@ %@",
                 label, t, tm.iasKt, tm.altitudeFt, tm.verticalSpeedFpm, tm.pitchDeg, tm.rollDeg, tm.alphaDeg, tm.headingDeg, tm.gLoad,
                 tm.onGround ? "Y" : "N", tm.crashed ? "CRASH: \(tm.crashReason)" : ""))
}

let dt: Float = 1.0 / 60.0
var failures = 0
func check(_ ok: Bool, _ msg: String) { print(ok ? "  PASS \(msg)" : "  FAIL \(msg)"); if !ok { failures += 1 } }

// 1. Parked: stays put, level, no bouncing.
do {
    let m = FlightModel()
    m.placeOnGround(x: 0, z: 1400, headingDeg: 360)
    for _ in 0..<600 { m.step(dt: dt) }
    report("parked ", m, 10)
    check(m.telemetry.groundSpeedKt < 0.5 && abs(m.telemetry.verticalSpeedFpm) < 20 && !m.telemetry.crashed, "parked aircraft at rest")
    check(abs(m.telemetry.pitchDeg) < 2.5, "parked pitch near level")
}

// 2. Takeoff: full power, rotate at 145 kt, climb.
do {
    let m = FlightModel()
    m.placeOnGround(x: 0, z: 1400, headingDeg: 360)
    m.controls.parkingBrake = false
    m.controls.flapIndex = 1
    m.controls.throttle = 1
    var t: Float = 0, liftoff: Float = -1, liftoffDist: Float = 0
    let startZ: Float = 1400
    while t < 90 {
        let ias = m.telemetry.iasKt
        if m.telemetry.onGround { m.controls.pitch = ias > 140 ? (m.telemetry.pitchDeg < 9 ? 0.8 : 0.05) : 0 }
        else {
            // simple pitch-hold autopilot at 12 degrees
            m.controls.pitch = clampf((12 - m.telemetry.pitchDeg) * 0.08, -0.6, 0.6)
            m.controls.roll = clampf(-m.telemetry.rollDeg * 0.05, -0.5, 0.5)
            if m.telemetry.radarAltitudeFt > 200 { m.controls.gearDown = false }
            if ias > 200 { m.controls.flapIndex = 0 }
        }
        m.step(dt: dt); t += dt
        if liftoff < 0 && !m.telemetry.onGround && t > 5 { liftoff = t; liftoffDist = startZ - m.position.z; report("liftoff", m, t) }
        if Int(t * 60) % 900 == 0 { report("takeoff", m, t) }
        if m.telemetry.crashed { break }
    }
    report("climb  ", m, t)
    check(liftoff > 20 && liftoff < 60, "liftoff between 20 and 60 s (was \(liftoff))")
    check(liftoffDist > 900 && liftoffDist < 2600, "liftoff distance plausible (\(Int(liftoffDist)) m)")
    check(m.telemetry.altitudeFt > 2000 && !m.telemetry.crashed, "climbing past 2000 ft within 90 s")
    check(m.telemetry.verticalSpeedFpm > 800, "positive climb rate")
}

// 3. Hands-off stability in cruise-ish flight: should not diverge.
do {
    let m = FlightModel()
    m.controls.gearDown = false; m.controls.flapIndex = 0; m.controls.throttle = 0.62
    m.placeInAir(position: SIMD3(0, 3000, 0), headingDeg: 90, speedKt: 250, pitchDeg: 2.5, flightPathDeg: 0)
    m.controls.throttle = 0.62; m.controls.gearDown = false; m.controls.flapIndex = 0
    for i in 0..<(60 * 60) { m.step(dt: dt); if i % 600 == 0 { report("cruise ", m, Float(i) / 60) } }
    report("cruise ", m, 60)
    check(abs(m.telemetry.rollDeg) < 15 && abs(m.telemetry.pitchDeg) < 15 && !m.telemetry.crashed, "hands-off flight stays sane")
}

// 4. Approach: 3° glide, flaps full, gear down, pitch-hold + throttle for 140 kt, flare and land.
do {
    let m = FlightModel()
    m.controls.gearDown = true; m.controls.flapIndex = 4; m.controls.throttle = 0.45
    let dist: Float = 3 * 1852
    m.placeInAir(position: SIMD3(0, dist * tan(3 * .pi / 180) + 3.2, 1500 + dist), headingDeg: 360, speedKt: 145, pitchDeg: 2, flightPathDeg: -3)
    m.controls.gearDown = true; m.controls.flapIndex = 4
    var t: Float = 0
    while t < 200 {
        let tm = m.telemetry
        if !tm.onGround {
            let distToThreshold = m.position.z - 1300
            let targetAlt = max(distToThreshold, 0) * tan(3 * .pi / 180)
            var targetVS = -760 + (targetAlt - (tm.radarAltitudeFt / Units.ftPerM)) * 8
            if tm.radarAltitudeFt < 30 { targetVS = -150 }
            let targetPitch = clampf(2 + (targetVS - tm.verticalSpeedFpm) * 0.004, -5, 9)
            m.controls.pitch = clampf((targetPitch - tm.pitchDeg) * 0.12, -0.7, 0.7)
            m.controls.roll = clampf(-tm.rollDeg * 0.05, -0.5, 0.5)
            m.controls.throttle = tm.radarAltitudeFt < 25 ? 0 : clampf(0.42 + (138 - tm.iasKt) * 0.03, 0.05, 1)
        } else {
            m.controls.throttle = 0; m.controls.pitch = 0; m.controls.brakes = 0.7; m.controls.spoilers = true
        }
        m.step(dt: dt); t += dt
        if Int(t * 60) % 600 == 0 { report("approach", m, t) }
        if tm.onGround && tm.groundSpeedKt < 2 { break }
        if m.telemetry.crashed { break }
    }
    report("landed ", m, t)
    if let td = m.telemetry.lastTouchdownFpm { print("  touchdown \(Int(td)) fpm") }
    check(!m.telemetry.crashed && m.telemetry.onGround, "landed without crashing")
}

print(failures == 0 ? "ALL CHECKS PASSED" : "\(failures) CHECK(S) FAILED")
exit(failures == 0 ? 0 : 1)
