import Foundation
import simd

/// Pilot inputs, all normalised.
struct ControlInputs {
    var pitch: Float = 0          // -1 push ... +1 pull (nose up)
    var roll: Float = 0           // -1 left ... +1 right
    var yaw: Float = 0            // -1 left ... +1 right (rudder / nosewheel)
    var throttle: Float = 0       // 0 ... 1
    var brakes: Float = 0         // 0 ... 1
    var parkingBrake = false
    var flapIndex = 0
    var gearDown = true
    var spoilers = false
    var trim: Float = 0           // -1 ... +1 elevator trim
}

/// Snapshot shown on the HUD.
struct Telemetry {
    var iasKt: Float = 0
    var groundSpeedKt: Float = 0
    var altitudeFt: Float = 0
    var radarAltitudeFt: Float = 0
    var verticalSpeedFpm: Float = 0
    var headingDeg: Float = 0
    var pitchDeg: Float = 0
    var rollDeg: Float = 0
    var alphaDeg: Float = 0
    var gLoad: Float = 1
    var thrust: Float = 0
    var onGround = true
    var stalling = false
    var overspeed = false
    var crashed = false
    var crashReason = ""
    var lastTouchdownFpm: Float?
}

/// Rigid-body flight model: 6 degrees of freedom, coefficient-based aerodynamics,
/// spring-damper landing gear and tyre friction.
final class FlightModel {
    let config: AircraftConfig

    private(set) var position = SIMD3<Float>(0, 0, 0)
    private(set) var velocity = SIMD3<Float>(0, 0, 0)        // world, m/s
    private(set) var orientation = simd_quatf(angle: 0, axis: SIMD3(0, 1, 0))
    private(set) var angularVelocity = SIMD3<Float>(0, 0, 0) // body, rad/s
    private(set) var engineSpool: Float = 0
    private(set) var telemetry = Telemetry()

    var controls = ControlInputs()
    /// Fly-by-wire: stick commands pitch/roll rate, neutral stick holds attitude, auto-trim and protections.
    var flyByWire = true

    private var pitchIntegral: Float = 0
    private var rollIntegral: Float = 0
    private var surfaces = SIMD3<Float>(0, 0, 0)   // elevator, aileron, rudder actually applied
    private var lastAccel = SIMD3<Float>(0, -Units.g, 0)
    private var wasOnGround = true
    private var airborneTime: Float = 0

    init(config: AircraftConfig = AircraftConfig()) {
        self.config = config
    }

    // MARK: - Placement

    /// Places the aircraft at rest on the ground, nose pointing along `headingDeg`.
    func placeOnGround(x: Float, z: Float, headingDeg: Float) {
        orientation = Self.orientation(headingDeg: headingDeg, pitchDeg: 0)
        // Mains' static compression ~6 cm.
        let mainY = config.gear[1].position.y
        position = SIMD3(x, Terrain.surfaceHeight(x: x, z: z) - mainY - 0.06, z)
        velocity = .zero
        angularVelocity = .zero
        engineSpool = 0
        controls.throttle = 0
        controls.gearDown = true
        controls.parkingBrake = true
        telemetry = Telemetry()
        wasOnGround = true
        airborneTime = 0
        refreshTelemetry()
    }

    /// Places the aircraft in flight, trimmed roughly for the given speed.
    func placeInAir(position p: SIMD3<Float>, headingDeg: Float, speedKt: Float, pitchDeg: Float, flightPathDeg: Float) {
        orientation = Self.orientation(headingDeg: headingDeg, pitchDeg: pitchDeg)
        position = p
        let speed = speedKt / Units.ktPerMps
        let h = headingDeg * .pi / 180, gamma = flightPathDeg * .pi / 180
        velocity = SIMD3(sin(h) * cos(gamma), sin(gamma), -cos(h) * cos(gamma)) * speed
        angularVelocity = .zero
        controls.parkingBrake = false
        controls.brakes = 0
        telemetry = Telemetry()
        telemetry.onGround = false
        wasOnGround = false
        airborneTime = 10
        refreshTelemetry()
    }

    static func orientation(headingDeg: Float, pitchDeg: Float) -> simd_quatf {
        // Yaw about world up (positive = nose left), so heading is the negative angle.
        let yaw = simd_quatf(angle: -headingDeg * .pi / 180, axis: SIMD3(0, 1, 0))
        let pitch = simd_quatf(angle: pitchDeg * .pi / 180, axis: SIMD3(1, 0, 0))
        return simd_normalize(yaw * pitch)
    }

    // MARK: - Simulation

    func step(dt totalDt: Float) {
        guard !telemetry.crashed else { return }
        let sub = max(1, Int(ceil(totalDt / (1.0 / 240.0))))
        let dt = totalDt / Float(sub)
        for _ in 0..<sub { integrate(dt) }
        refreshTelemetry()
    }

    private func integrate(_ dt: Float) {
        let c = config
        let mass = c.mass
        var force = SIMD3<Float>(0, -mass * Units.g, 0)
        var torque = SIMD3<Float>.zero          // body frame

        // Engines spool toward the throttle setting.
        let target = clampf(controls.throttle, 0, 1)
        let spoolStep = c.spoolRate * dt
        engineSpool += clampf(target - engineSpool, -spoolStep * 1.4, spoolStep)

        let rho = Atmosphere.density(altitude: position.y)
        // Jet thrust falls with airspeed (ram drag) and with altitude (density).
        let speedLapse = max(0.55, 1 - simd_length(velocity) / 420)
        let thrust = engineSpool * c.maxThrust * pow(rho / 1.225, 0.75) * speedLapse
        force += orientation.toWorld(SIMD3(0, 0, -thrust))

        // Aerodynamics
        let vBody = orientation.toBody(velocity)
        let speed = simd_length(vBody)
        updateControlLaws(dt: dt, vBody: vBody, speed: speed)
        if speed > 1 {
            let u = -vBody.z                     // forward
            let w = vBody.y                      // up
            let v = vBody.x                      // right
            let alpha = atan2(-w, max(u, 0.1))
            let beta = atan2(v, max(abs(u), 0.1))
            let qbar = 0.5 * rho * speed * speed
            let flap = min(controls.flapIndex, c.flapCL.count - 1)

            // Lift coefficient with a soft stall
            let stall = c.stallAlpha + c.flapStallDelta[flap]
            let clLinear = c.cl0 + c.clAlpha * alpha
            let clMax = c.cl0 + c.clAlpha * stall
            var cl: Float
            if alpha > stall {
                let past = smoothstepf(0, 0.18, alpha - stall)
                cl = clMax * (1 - c.postStallDrop * past)
            } else if alpha < -stall {
                cl = -clMax * 0.8
            } else {
                cl = clLinear
            }
            cl += c.flapCL[flap] * (alpha > stall ? 0.6 : 1)
            if controls.spoilers { cl *= (1 - c.spoilerLiftLoss) }

            var cd = c.cd0 + c.inducedK * cl * cl + c.flapCD[flap]
            if controls.gearDown { cd += c.gearCD }
            if controls.spoilers { cd += c.spoilerCD }
            if alpha > stall { cd += 0.9 * smoothstepf(0, 0.35, alpha - stall) }

            let vDirWorld = velocity / speed
            let rightWorld = orientation.toWorld(SIMD3(1, 0, 0))
            var liftDir = simd_cross(rightWorld, vDirWorld)
            let ll = simd_length(liftDir)
            if ll > 1e-4 { liftDir /= ll } else { liftDir = orientation.toWorld(SIMD3(0, 1, 0)) }
            let sideDir = simd_normalize(simd_cross(vDirWorld, liftDir))

            let s = c.wingArea
            force += liftDir * (cl * qbar * s)
            force -= vDirWorld * (cd * qbar * s)
            force += sideDir * (c.cyBeta * beta * qbar * s)   // sideDir points right; opposes sideslip

            // Moments. Body rates: x = pitch (nose up +), y = yaw (nose left +), z = roll (left +).
            let qRate = angularVelocity.x
            let rRight = -angularVelocity.y
            let pRight = -angularVelocity.z
            let vRef = max(speed, 20)
            let elevator = surfaces.x

            var cm = c.cm0 + c.cmAlpha * clampf(alpha, -0.5, 0.5) + c.cmElevator * elevator * 0.55
            cm += c.cmQ * qRate * c.meanChord / (2 * vRef) + c.flapCm[flap]
            let rollAuthority: Float = alpha > stall ? 0.4 : 1
            let clRoll = c.clAileron * surfaces.y * rollAuthority + c.clP * pRight * c.wingSpan / (2 * vRef) + c.clBeta * beta
            let cn = c.cnBeta * beta + c.cnRudder * surfaces.z + c.cnR * rRight * c.wingSpan / (2 * vRef)

            torque += SIMD3(cm * qbar * s * c.meanChord,
                            -cn * qbar * s * c.wingSpan,
                            -clRoll * qbar * s * c.wingSpan)
        }

        // Landing gear and structure contact
        let onGround = applyGround(&force, &torque, dt: dt)

        // Light structural damping keeps the body from jittering at rest.
        torque -= angularVelocity * SIMD3<Float>(c.inertia.x, c.inertia.y, c.inertia.z) * 0.08

        // Integrate translation (semi-implicit Euler)
        let accel = force / mass
        velocity += accel * dt
        position += velocity * dt
        lastAccel = accel

        // Integrate rotation: I·ω̇ = τ − ω × (I·ω)
        let iw = angularVelocity * c.inertia
        let wdot = (torque - simd_cross(angularVelocity, iw)) / c.inertia
        angularVelocity += wdot * dt
        let wq = simd_quatf(ix: angularVelocity.x, iy: angularVelocity.y, iz: angularVelocity.z, r: 0)
        orientation = simd_normalize(orientation + (orientation * wq) * (0.5 * dt))

        // Touchdown and crash logic
        if onGround && !wasOnGround && airborneTime > 1.5 {
            let vs = velocity.y
            telemetry.lastTouchdownFpm = vs * Units.fpmPerMps
            if -vs > c.crashVerticalSpeed { crash("Hard landing: \(Int(-vs * Units.fpmPerMps)) fpm") }
        }
        airborneTime = onGround ? 0 : airborneTime + dt
        wasOnGround = onGround
        if position.y < Terrain.surfaceHeight(x: position.x, z: position.z) - 2 {
            crash("Terrain impact")
        }
    }

    /// Turns pilot inputs into surface deflections. On the ground (or with FBW off) inputs drive the
    /// surfaces directly; in flight the FBW laws command rates, hold attitude and auto-trim.
    private func updateControlLaws(dt: Float, vBody: SIMD3<Float>, speed: Float) {
        let c = config
        let direct = SIMD3<Float>(clampf(controls.pitch + controls.trim * c.trimElevatorPerUnit, -1, 1),
                                  clampf(controls.roll, -1, 1), clampf(controls.yaw, -1, 1))
        guard flyByWire, !wasOnGround, speed > 35 else {
            surfaces = direct
            pitchIntegral = direct.x
            rollIntegral = 0
            return
        }
        let right = orientation.toWorld(SIMD3(1, 0, 0))
        let upB = orientation.toWorld(SIMD3(0, 1, 0))
        let fwd = orientation.toWorld(SIMD3(0, 0, -1))
        let bank = atan2(-right.y, upB.y)                    // + right
        let pitch = asin(clampf(fwd.y, -1, 1))
        let alpha = atan2(-vBody.y, max(-vBody.z, 0.1))
        let flap = min(controls.flapIndex, c.flapCL.count - 1)
        let stall = c.stallAlpha + c.flapStallDelta[flap]
        let sched = clampf(pow(130 / speed, 2), 0.35, 4)
        let deg: Float = .pi / 180

        // Pitch: rate command, attitude hold, turn compensation, alpha and attitude protection.
        let cb = max(cos(min(abs(bank), 67 * deg)), 0.35)
        var qCmd = clampf(controls.pitch, -1, 1) * 6 * deg
        qCmd += Units.g / speed * (1 / cb - cb)
        let alphaProt = stall - 3 * deg
        if alpha > alphaProt { qCmd = min(qCmd, -(alpha - alphaProt) * 2) }
        if pitch > 25 * deg { qCmd = min(qCmd, -(pitch - 25 * deg) * 0.8) }
        if pitch < -15 * deg { qCmd = max(qCmd, (-15 * deg - pitch) * 0.8) }
        let qErr = qCmd - angularVelocity.x
        pitchIntegral = clampf(pitchIntegral + qErr * 5 * sched * dt, -1, 1)
        let elevator = clampf(pitchIntegral + qErr * 3.5 * sched, -1, 1)

        // Roll: rate command, bank hold up to 33°, spiral return beyond, hard limit 67°.
        let pRight = -angularVelocity.z
        var pCmd = clampf(controls.roll, -1, 1) * 15 * deg
        if abs(controls.roll) < 0.05 && abs(bank) > 33 * deg {
            pCmd = -copysign(min(5 * deg, (abs(bank) - 33 * deg) * 0.5), bank)
        }
        if bank > 67 * deg { pCmd = min(pCmd, -(bank - 67 * deg) * 2) }
        if bank < -67 * deg { pCmd = max(pCmd, (-67 * deg - bank) * 2) }
        let pErr = pCmd - pRight
        rollIntegral = clampf(rollIntegral + pErr * 2 * sched * dt, -0.6, 0.6)
        let aileron = clampf(rollIntegral + pErr * 1.6 * sched, -1, 1)

        // Yaw: pilot rudder plus turn coordination (zero sideslip).
        let beta = atan2(vBody.x, max(-vBody.z, 0.1))
        // beta > 0: airflow from the right of the nose → yaw nose right (rudder +) to cancel it.
        let rudder = clampf(controls.yaw + beta * 3 * sched, -1, 1)

        surfaces = SIMD3(elevator, aileron, rudder)
    }

    private func applyGround(_ force: inout SIMD3<Float>, _ torque: inout SIMD3<Float>, dt: Float) -> Bool {
        let c = config
        var touching = false
        let up = SIMD3<Float>(0, 1, 0)
        let bodyForward = orientation.toWorld(SIMD3(0, 0, -1))
        let speedOverGround = simd_length(SIMD2(velocity.x, velocity.z))

        func contact(local: SIMD3<Float>, k: Float, damp: Float, isGear: GearLeg?) {
            let r = orientation.toWorld(local)
            let p = position + r
            let ground = Terrain.surfaceHeight(x: p.x, z: p.z)
            let depth = ground - p.y
            guard depth > 0 else { return }
            touching = true
            let wWorld = orientation.toWorld(angularVelocity)
            let vp = velocity + simd_cross(wWorld, r)
            let normalForce = max(0, k * depth - damp * vp.y)
            var f = up * normalForce

            // Tyre / skid friction in the ground plane
            var fwd = SIMD3(bodyForward.x, 0, bodyForward.z)
            let fl = simd_length(fwd)
            fwd = fl > 1e-3 ? fwd / fl : SIMD3(0, 0, -1)
            if let leg = isGear, leg.steerable {
                let steerScale = 1 - smoothstepf(4, 30, speedOverGround) * 0.9
                // Tiller: rudder input, or roll input while on the ground (tilt to steer).
                let tiller = clampf(controls.yaw + controls.roll, -1, 1)
                let steer = -tiller * c.maxSteerAngle * steerScale
                fwd = simd_quatf(angle: steer, axis: up).act(fwd)
            }
            let side = simd_normalize(simd_cross(up, fwd))   // points left
            let vFwd = simd_dot(vp, fwd), vSide = simd_dot(vp, side)

            if let leg = isGear {
                var mu = c.rollingResistance
                if leg.braked {
                    let b = controls.parkingBrake ? 1 : controls.brakes
                    mu += c.brakeFriction * b
                }
                // Static friction when nearly stopped keeps the aircraft parked.
                let longitudinal = abs(vFwd) < 0.4 ? -vFwd * 4 * normalForce : -copysign(mu * normalForce, vFwd)
                let maxLong = max(mu, 0.02) * normalForce * (abs(vFwd) < 0.4 ? 3 : 1)
                f += fwd * clampf(longitudinal, -maxLong, maxLong)
                let lat = clampf(-vSide * 60_000, -c.lateralFriction * normalForce, c.lateralFriction * normalForce)
                f += side * lat
            } else {
                // Metal on tarmac
                let horizontal = SIMD3(vp.x, 0, vp.z)
                let hl = simd_length(horizontal)
                if hl > 0.01 { f -= horizontal / hl * (0.6 * normalForce) }
                if normalForce > c.mass * Units.g * 1.5 { crash("Structural impact") }
            }
            force += f
            torque += orientation.toBody(simd_cross(r, f))
        }

        if controls.gearDown {
            for leg in c.gear { contact(local: leg.position, k: leg.stiffness, damp: leg.damping, isGear: leg) }
        }
        for p in c.structurePoints { contact(local: p, k: 2.0e6, damp: 3e5, isGear: nil) }
        return touching
    }

    private func crash(_ reason: String) {
        guard !telemetry.crashed else { return }
        telemetry.crashed = true
        telemetry.crashReason = reason
        velocity = .zero
        angularVelocity = .zero
        engineSpool = 0
    }

    // MARK: - Telemetry

    private func refreshTelemetry() {
        let fwd = orientation.toWorld(SIMD3(0, 0, -1))
        let upB = orientation.toWorld(SIMD3(0, 1, 0))
        let right = orientation.toWorld(SIMD3(1, 0, 0))
        var hdg = atan2(fwd.x, -fwd.z) * 180 / .pi
        if hdg < 0 { hdg += 360 }
        let pitch = asin(clampf(fwd.y, -1, 1)) * 180 / .pi
        let roll = atan2(-right.y, upB.y) * 180 / .pi

        let rho = Atmosphere.density(altitude: position.y)
        let tas = simd_length(velocity)
        let ias = tas * (rho / 1.225).squareRoot()
        let vBody = orientation.toBody(velocity)
        let alpha = tas > 5 ? atan2(-vBody.y, max(-vBody.z, 0.1)) * 180 / .pi : 0
        let ground = Terrain.surfaceHeight(x: position.x, z: position.z)
        let gearBottom = position.y + config.gear[1].position.y

        telemetry.iasKt = ias * Units.ktPerMps
        telemetry.groundSpeedKt = simd_length(SIMD2(velocity.x, velocity.z)) * Units.ktPerMps
        telemetry.altitudeFt = gearBottom * Units.ftPerM
        telemetry.radarAltitudeFt = max(0, gearBottom - ground) * Units.ftPerM
        telemetry.verticalSpeedFpm = velocity.y * Units.fpmPerMps
        telemetry.headingDeg = hdg
        telemetry.pitchDeg = pitch
        telemetry.rollDeg = roll
        telemetry.alphaDeg = alpha
        let specific = lastAccel + SIMD3(0, Units.g, 0)
        telemetry.gLoad = simd_dot(specific, upB) / Units.g
        telemetry.thrust = engineSpool
        telemetry.onGround = wasOnGround
        let flap = min(controls.flapIndex, config.flapCL.count - 1)
        let stallDeg = (config.stallAlpha + config.flapStallDelta[flap]) * 180 / .pi
        telemetry.stalling = !wasOnGround && tas > 20 && alpha > stallDeg - 1
        telemetry.overspeed = telemetry.iasKt > 350 || telemetry.iasKt > config.flapMaxSpeedKt[flap] + 5
            || (controls.gearDown && telemetry.iasKt > config.gearMaxSpeedKt + 5)
    }
}
