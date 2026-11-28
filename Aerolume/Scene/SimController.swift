import SceneKit
import SwiftUI
import Combine
import simd

enum CameraMode: String, CaseIterable {
    case chase = "Chase", cockpit = "Cockpit", orbit = "Orbit", tower = "Tower"
    var next: CameraMode { let all = Self.allCases; return all[(all.firstIndex(of: self)! + 1) % all.count] }
}

enum ControlMode: String, CaseIterable { case tilt = "Tilt", stick = "Touch stick" }

/// Thread-safe box for pilot inputs (written by the UI, read on the render thread).
final class InputBox {
    private let lock = NSLock()
    private var value = ControlInputs()
    func read() -> ControlInputs { lock.lock(); defer { lock.unlock() }; return value }
    func update(_ f: (inout ControlInputs) -> Void) { lock.lock(); f(&value); lock.unlock() }

    // Commands that must touch the flight model run on the render thread, between steps.
    private var commands: [() -> Void] = []
    func enqueue(_ c: @escaping () -> Void) { lock.lock(); commands.append(c); lock.unlock() }
    func drainCommands() -> [() -> Void] { lock.lock(); defer { commands.removeAll(); lock.unlock() }; return commands }
}

/// Owns the scene and the flight model, runs the simulation each rendered frame
/// and publishes telemetry for the SwiftUI HUD.
final class SimController: NSObject, ObservableObject, SCNSceneRendererDelegate {
    let scene = SCNScene()
    let model = FlightModel()
    let aircraft = AircraftNode()
    private let world: WorldBuilder
    let chaseCamera = SCNNode()
    let towerCamera = SCNNode()

    @Published private(set) var telemetry = Telemetry()
    @Published var cameraMode: CameraMode = .chase
    @Published var controlMode: ControlMode = .tilt
    @Published var landingLights = true
    @Published private(set) var flapLabel = "UP"
    @Published private(set) var gearDown = true
    @Published private(set) var spoilers = false
    @Published private(set) var parkingBrake = true
    @Published var throttle: Float = 0 { didSet { inputs.update { $0.throttle = throttle } } }
    @Published var invertPitch = false
    @Published private(set) var touchdownMessage: String?

    let inputs = InputBox()
    weak var view: SCNView?
    /// Set by the UI layer to re-centre tilt steering.
    var recalibrate: (() -> Void)?

    // Orbit camera state (written from gestures on the main thread)
    var orbitYaw: Float = 0.6
    var orbitPitch: Float = 0.25
    var orbitDistance: Float = 70

    private var lastTime: TimeInterval?
    private var lastPublish: TimeInterval = 0
    private var chaseVelocity = SIMD3<Float>.zero
    private var lastTouchdownShown: Float?

    override init() {
        world = WorldBuilder(scene: scene)
        super.init()
        world.build()
        scene.rootNode.addChildNode(aircraft)

        for cam in [chaseCamera, towerCamera] {
            cam.camera = SCNCamera()
            cam.camera!.zNear = 0.5
            cam.camera!.zFar = 60_000
            cam.camera!.fieldOfView = 62
            cam.camera!.categoryBitMask = ~AircraftNode.interiorMask
            scene.rootNode.addChildNode(cam)
        }
        towerCamera.simdPosition = Airport.towerPosition + SIMD3(0, 2, 0)
        resetOnRunway()
        for c in inputs.drainCommands() { c() }
    }

    // MARK: - Commands (main thread)

    func resetOnRunway() {
        inputs.update { $0 = ControlInputs(); $0.parkingBrake = true; $0.flapIndex = 1 }
        throttle = 0
        syncFlags()
        lastTouchdownShown = nil
        inputs.enqueue { [unowned self] in
            model.placeOnGround(x: 0, z: Airport.southThresholdZ - 40, headingDeg: 0)
            chaseCamera.simdPosition = model.position + SIMD3(0, 14, 60)
            chaseVelocity = .zero
        }
    }

    func resetOnApproach() {
        let dist: Float = 4 * 1_852
        let threshold = Airport.southThresholdZ
        let height = dist * tan(3 * Float.pi / 180) + 15
        inputs.update { $0 = ControlInputs(); $0.flapIndex = 4; $0.gearDown = true; $0.throttle = 0.48; $0.parkingBrake = false }
        throttle = 0.48
        syncFlags()
        lastTouchdownShown = nil
        inputs.enqueue { [unowned self] in
            model.controls = inputs.read()
            model.placeInAir(position: SIMD3(0, height, threshold + dist), headingDeg: 0, speedKt: 145, pitchDeg: 2.5, flightPathDeg: -3)
            chaseCamera.simdPosition = model.position + SIMD3(0, 14, 60)
            chaseVelocity = .zero
        }
    }

    func flaps(_ delta: Int) {
        inputs.update { $0.flapIndex = min(max($0.flapIndex + delta, 0), model.config.flapLabels.count - 1) }
        syncFlags()
    }
    func toggleGear() {
        guard !telemetry.onGround else { return }      // squat switch
        inputs.update { $0.gearDown.toggle() }
        syncFlags()
    }
    func toggleSpoilers() { inputs.update { $0.spoilers.toggle() }; syncFlags() }
    func toggleParkingBrake() { inputs.update { $0.parkingBrake.toggle() }; syncFlags() }
    func setBrakes(_ on: Bool) { inputs.update { $0.brakes = on ? 1 : 0 } }
    func setStick(pitch: Float, roll: Float) {
        let p = invertPitch ? -pitch : pitch
        inputs.update { $0.pitch = p; $0.roll = roll }
    }

    private func syncFlags() {
        let c = inputs.read()
        flapLabel = model.config.flapLabels[c.flapIndex]
        gearDown = c.gearDown
        spoilers = c.spoilers
        parkingBrake = c.parkingBrake
    }

    // MARK: - Render loop (SceneKit render thread)

    func renderer(_ renderer: SCNSceneRenderer, updateAtTime time: TimeInterval) {
        let dt = Float(min(max(time - (lastTime ?? time), 0), 0.05))
        lastTime = time

        for c in inputs.drainCommands() { c() }
        model.controls = inputs.read()
        model.step(dt: dt)

        aircraft.simdPosition = model.position
        aircraft.simdOrientation = model.orientation
        aircraft.update(gearDown: model.controls.gearDown, landingLightsOn: landingLights, time: time)

        updateCameras(dt: max(dt, 1.0 / 120), renderer: renderer)

        if time - lastPublish > 1.0 / 15 {
            lastPublish = time
            let t = model.telemetry
            DispatchQueue.main.async { [weak self] in self?.publish(t) }
        }
    }

    private func publish(_ t: Telemetry) {
        telemetry = t
        if let td = t.lastTouchdownFpm, td != lastTouchdownShown {
            lastTouchdownShown = td
            let rating: String
            switch -td {
            case ..<120: rating = "Butter!"
            case ..<300: rating = "Smooth"
            case ..<600: rating = "Firm"
            default: rating = "Hard"
            }
            touchdownMessage = "Touchdown \(Int(td)) fpm · \(rating)"
            DispatchQueue.main.asyncAfter(deadline: .now() + 4) { [weak self] in self?.touchdownMessage = nil }
        }
    }

    private func updateCameras(dt: Float, renderer: SCNSceneRenderer) {
        let pos = model.position
        let fwd = model.orientation.toWorld(SIMD3(0, 0, -1))
        var flatFwd = SIMD3(fwd.x, 0, fwd.z)
        flatFwd = simd_length(flatFwd) > 0.01 ? simd_normalize(flatFwd) : SIMD3(0, 0, -1)

        // Chase: spring toward a point behind and above, looking slightly ahead.
        let desired = pos - flatFwd * 58 + SIMD3(0, 13 + fwd.y * -20, 0)
        let k: Float = 6
        let accel = (desired - chaseCamera.simdPosition) * k * k - chaseVelocity * 2 * k
        chaseVelocity += accel * dt
        chaseCamera.simdPosition += chaseVelocity * dt
        let ground = Terrain.surfaceHeight(x: chaseCamera.simdPosition.x, z: chaseCamera.simdPosition.z) + 2
        if chaseCamera.simdPosition.y < ground { chaseCamera.simdPosition.y = ground }

        let camNode: SCNNode
        switch cameraMode {
        case .chase:
            chaseCamera.simdLook(at: pos + fwd * 15 + SIMD3(0, 2, 0), up: SIMD3(0, 1, 0), localFront: SIMD3(0, 0, -1))
            camNode = chaseCamera
        case .orbit:
            let dir = SIMD3<Float>(sin(orbitYaw) * cos(orbitPitch), sin(orbitPitch), cos(orbitYaw) * cos(orbitPitch))
            var p = pos + dir * orbitDistance
            p.y = max(p.y, Terrain.surfaceHeight(x: p.x, z: p.z) + 1.5)
            chaseCamera.simdPosition = p
            chaseVelocity = .zero
            chaseCamera.simdLook(at: pos, up: SIMD3(0, 1, 0), localFront: SIMD3(0, 0, -1))
            camNode = chaseCamera
        case .cockpit:
            camNode = aircraft.cockpitCamera
        case .tower:
            towerCamera.simdLook(at: pos, up: SIMD3(0, 1, 0), localFront: SIMD3(0, 0, -1))
            let d = simd_distance(towerCamera.simdPosition, pos)
            towerCamera.camera?.fieldOfView = CGFloat(clampf(2 * atan(45 / max(d, 1)) * 180 / .pi * 1.6, 1.2, 60))
            camNode = towerCamera
        }
        if renderer.pointOfView !== camNode { renderer.pointOfView = camNode }
        world.follow(camera: camNode.simdWorldPosition, aircraft: pos)
    }
}
