import SceneKit
import simd

/// The AL-220, an original low-poly twinjet built from SceneKit primitives.
/// Origin is the centre of gravity; -z is the nose, +y up, +x the right wing (matches FlightModel).
final class AircraftNode: SCNNode {
    private let gearNode = SCNNode()
    private let landingLights = SCNNode()
    private var beacons: [SCNNode] = []
    private var strobes: [SCNNode] = []
    let cockpitCamera = SCNNode()

    private let white = PColor(hex: 0xF3F4F6)
    private let belly = PColor(hex: 0xC9CDD2)
    private let accent = PColor(hex: 0x1E5BA8)
    private let accent2 = PColor(hex: 0x39B3C6)
    private let metal = PColor(hex: 0x8D9399)
    private let dark = PColor(hex: 0x1C2228)

    override init() {
        super.init()
        name = "AL-220"
        buildFuselage()
        buildWings()
        buildTail()
        buildEngines()
        buildGear()
        buildLights()
        buildCockpitCamera()
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

    // MARK: Structure

    private func add(_ geo: SCNGeometry, _ mats: [SCNMaterial], at p: SIMD3<Float>, rot: simd_quatf? = nil, to parent: SCNNode? = nil) -> SCNNode {
        geo.materials = mats
        let n = SCNNode(geometry: geo)
        n.simdPosition = p
        if let r = rot { n.simdOrientation = r }
        (parent ?? self).addChildNode(n)
        return n
    }

    private var alongZ: simd_quatf { simd_quatf(angle: .pi / 2, axis: SIMD3(1, 0, 0)) }   // cylinder axis y → z

    private func buildFuselage() {
        // Main barrel
        _ = add(SCNCylinder(radius: 2.0, height: 28), [material(white)], at: SIMD3(0, 0, 0), rot: alongZ)
        // Belly fairing
        let fairing = add(SCNCylinder(radius: 1.95, height: 26), [material(belly)], at: SIMD3(0, -0.25, 0.5), rot: alongZ)
        fairing.simdScale = SIMD3(1, 1, 0.98)
        // Nose
        let nose = add(SCNSphere(radius: 2.0), [material(white)], at: SIMD3(0, -0.05, -14))
        nose.simdScale = SIMD3(1, 0.97, 2.6)
        // Cockpit windows
        let wind = add(SCNBox(width: 2.6, height: 0.55, length: 1.6, chamferRadius: 0.25), [material(dark)], at: SIMD3(0, 1.05, -17.1))
        wind.simdOrientation = simd_quatf(angle: -0.32, axis: SIMD3(1, 0, 0))
        // Cabin window band
        for side: Float in [-1, 1] {
            _ = add(SCNBox(width: 0.05, height: 0.32, length: 24, chamferRadius: 0.1), [material(dark)], at: SIMD3(side * 1.99, 0.55, -0.5))
            // Cheatline
            _ = add(SCNBox(width: 0.05, height: 0.22, length: 27, chamferRadius: 0.1), [material(accent2)], at: SIMD3(side * 1.985, -0.15, 0))
        }
        // Tail cone
        _ = add(SCNCone(topRadius: 0.35, bottomRadius: 2.0, height: 8.5), [material(white)], at: SIMD3(0, 0.55, 18.2),
                rot: simd_quatf(angle: .pi / 2, axis: SIMD3(1, 0, 0)) * simd_quatf(angle: 0.07, axis: SIMD3(1, 0, 0)))
        // Wing-to-body fairing
        let wbf = add(SCNSphere(radius: 2.2), [material(belly)], at: SIMD3(0, -1.2, 1.0))
        wbf.simdScale = SIMD3(1.05, 0.55, 3.0)
    }

    private func buildWings() {
        // Planform in (x = span, y = chord aft); extruded downward after rotation.
        let sweep: Float = 0.47   // tan of LE sweep
        func planform(root: Float, tipX: Float, rootLE: Float, rootChord: Float, tipChord: Float, side: Float) -> [CGPoint] {
            let tipLE = rootLE + (tipX - root) * sweep
            return [CGPoint(x: CGFloat(side * root), y: CGFloat(rootLE)), CGPoint(x: CGFloat(side * tipX), y: CGFloat(tipLE)),
                    CGPoint(x: CGFloat(side * tipX), y: CGFloat(tipLE + tipChord)), CGPoint(x: CGFloat(side * root), y: CGFloat(rootLE + rootChord))]
        }
        let toWorld = simd_quatf(angle: .pi / 2, axis: SIMD3(1, 0, 0))   // path y → +z (aft), extrusion → -y
        for side: Float in [-1, 1] {
            let wing = SCNShape(path: polygonPath(planform(root: 1.6, tipX: 17, rootLE: -4.2, rootChord: 7.2, tipChord: 1.7, side: side)),
                                extrusionDepth: 0.42)
            wing.chamferRadius = 0.12
            let w = add(wing, [material(white), material(white), material(belly)], at: SIMD3(0, -1.25, 0), rot: toWorld)
            w.simdOrientation = simd_quatf(angle: side * 0.06, axis: SIMD3(0, 0, -1)) * toWorld    // dihedral
            // Winglet
            let tipLE = -4.2 + (17 - 1.6) * sweep
            let wl = SCNShape(path: polygonPath([CGPoint(x: 0, y: 0), CGPoint(x: 1.4, y: 2.4), CGPoint(x: 2.2, y: 2.4), CGPoint(x: 1.7, y: 0)]),
                              extrusionDepth: 0.12)
            _ = add(wl, [material(accent)], at: SIMD3(side * 17.05, -0.25, tipLE + 0.1),
                    rot: simd_quatf(angle: -.pi / 2, axis: SIMD3(0, 1, 0)))
        }
    }

    private func buildTail() {
        let toWorld = simd_quatf(angle: .pi / 2, axis: SIMD3(1, 0, 0))
        for side: Float in [-1, 1] {
            let p: [CGPoint] = [CGPoint(x: CGFloat(side * 0.6), y: 14.6), CGPoint(x: CGFloat(side * 6.2), y: 18.6),
                                CGPoint(x: CGFloat(side * 6.2), y: 19.9), CGPoint(x: CGFloat(side * 0.6), y: 18.6)]
            let h = SCNShape(path: polygonPath(p), extrusionDepth: 0.25)
            _ = add(h, [material(white)], at: SIMD3(0, 0.9, 0), rot: toWorld)
        }
        // Vertical fin: path x → +z (aft), path y → up; extruded across.
        let finPts = [CGPoint(x: 12.8, y: 1.4), CGPoint(x: 20.6, y: 1.4), CGPoint(x: 21.8, y: 9.4), CGPoint(x: 18.7, y: 9.4)]
        let fin = SCNShape(path: polygonPath(finPts), extrusionDepth: 0.32)
        _ = add(fin, [material(accent), material(accent), material(accent)], at: SIMD3(0.16, 0, 0),
                rot: simd_quatf(angle: -.pi / 2, axis: SIMD3(0, 1, 0)))
        // Fin flash stripe
        let flash = SCNShape(path: polygonPath([CGPoint(x: 17.4, y: 5.2), CGPoint(x: 21.2, y: 5.2), CGPoint(x: 21.45, y: 6.6), CGPoint(x: 17.9, y: 6.6)]),
                             extrusionDepth: 0.36)
        _ = add(flash, [material(accent2)], at: SIMD3(0.18, 0, 0), rot: simd_quatf(angle: -.pi / 2, axis: SIMD3(0, 1, 0)))
    }

    private func buildEngines() {
        for side: Float in [-1, 1] {
            let pos = SIMD3<Float>(side * 5.8, -2.35, -3.2)
            _ = add(SCNCylinder(radius: 1.15, height: 4.6), [material(white), material(white), material(white)], at: pos, rot: alongZ)
            _ = add(SCNTube(innerRadius: 0.95, outerRadius: 1.2, height: 0.5), [material(metal)], at: pos + SIMD3(0, 0, -2.3), rot: alongZ)
            _ = add(SCNCylinder(radius: 0.95, height: 0.1), [material(dark)], at: pos + SIMD3(0, 0, -2.1), rot: alongZ)
            _ = add(SCNCone(topRadius: 0.45, bottomRadius: 0.9, height: 1.4), [material(metal)], at: pos + SIMD3(0, 0, 2.9),
                    rot: simd_quatf(angle: .pi / 2, axis: SIMD3(1, 0, 0)))
            _ = add(SCNBox(width: 0.35, height: 1.1, length: 3.4, chamferRadius: 0.1), [material(white)], at: pos + SIMD3(0, 1.25, 0.6))
        }
    }

    private func buildGear() {
        let wheel = { () -> SCNGeometry in SCNCylinder(radius: 0.55, height: 0.38) }
        let sideways = simd_quatf(angle: .pi / 2, axis: SIMD3(0, 0, 1))
        // Nose gear (contact at y = -3.05)
        _ = add(SCNCylinder(radius: 0.14, height: 1.6), [material(metal)], at: SIMD3(0, -2.0, -12.5), to: gearNode)
        for dx: Float in [-0.3, 0.3] {
            _ = add(wheel(), [material(dark)], at: SIMD3(dx, -2.5, -12.5), rot: sideways, to: gearNode)
        }
        // Mains (contact at y = -3.15)
        for side: Float in [-1, 1] {
            _ = add(SCNCylinder(radius: 0.2, height: 2.0), [material(metal)], at: SIMD3(side * 3.6, -1.9, 0.9), to: gearNode)
            for dx: Float in [-0.32, 0.32] {
                _ = add(SCNCylinder(radius: 0.6, height: 0.42), [material(dark)], at: SIMD3(side * 3.6 + dx, -2.55, 0.9), rot: sideways, to: gearNode)
            }
        }
        addChildNode(gearNode)
    }

    private func lightBulb(_ color: PColor, radius: CGFloat = 0.18) -> SCNNode {
        let s = SCNSphere(radius: radius)
        s.segmentCount = 8
        s.materials = [material(color, emission: color, constant: true)]
        let n = SCNNode(geometry: s)
        n.castsShadow = false
        return n
    }

    private func buildLights() {
        // Navigation lights
        let red = lightBulb(PColor(hex: 0xFF2A2A)); red.simdPosition = SIMD3(-17.1, -0.3, 3.9); addChildNode(red)
        let green = lightBulb(PColor(hex: 0x2BFF6A)); green.simdPosition = SIMD3(17.1, -0.3, 3.9); addChildNode(green)
        let tail = lightBulb(.white); tail.simdPosition = SIMD3(0, 0.6, 22.4); addChildNode(tail)
        // Anti-collision beacons (top and bottom) and wingtip strobes
        for y: Float in [2.05, -2.15] {
            let b = lightBulb(PColor(hex: 0xFF1E1E), radius: 0.22); b.simdPosition = SIMD3(0, y, 1.5); addChildNode(b); beacons.append(b)
        }
        for x: Float in [-17.15, 17.15] {
            let s = lightBulb(.white, radius: 0.25); s.simdPosition = SIMD3(x, -0.3, 4.3); addChildNode(s); strobes.append(s)
        }
        // Landing lights: real spot lights that illuminate the runway and terrain.
        for side: Float in [-1, 1] {
            let spot = SCNLight()
            spot.type = .spot
            spot.color = PColor(hex: 0xFFF6E8)
            spot.intensity = 9_000
            spot.spotInnerAngle = 9
            spot.spotOuterAngle = 26
            spot.attenuationStartDistance = 20
            spot.attenuationEndDistance = 650
            spot.attenuationFalloffExponent = 2
            spot.castsShadow = false
            let n = SCNNode()
            n.light = spot
            n.simdPosition = SIMD3(side * 4.2, -1.4, -5.5)
            n.simdOrientation = simd_quatf(angle: -0.06, axis: SIMD3(1, 0, 0))
            landingLights.addChildNode(n)
            let bulb = lightBulb(PColor(hex: 0xFFF6E8), radius: 0.2); bulb.simdPosition = n.simdPosition; landingLights.addChildNode(bulb)
        }
        landingLights.isHidden = true
        addChildNode(landingLights)
    }

    /// Category bits: exterior model (hidden from the cockpit) and cockpit-only interior.
    static let exteriorMask = 1 << 1
    static let interiorMask = 1 << 2

    private func buildCockpitCamera() {
        // Everything built so far is exterior.
        enumerateHierarchy { node, _ in node.categoryBitMask = Self.exteriorMask }
        let cam = SCNCamera()
        cam.fieldOfView = 74
        cam.zNear = 0.2
        cam.zFar = 60_000
        cam.categoryBitMask = ~Self.exteriorMask
        cockpitCamera.camera = cam
        cockpitCamera.simdPosition = SIMD3(-0.55, 1.0, -16.2)
        cockpitCamera.simdOrientation = simd_quatf(angle: -0.08, axis: SIMD3(1, 0, 0))
        addChildNode(cockpitCamera)

        // Simple interior: glareshield and window frame, seen only from the cockpit.
        let interior = SCNNode()
        let shield = SCNBox(width: 3.4, height: 0.5, length: 1.2, chamferRadius: 0.15)
        shield.materials = [material(PColor(hex: 0x2A2F35))]
        let s = SCNNode(geometry: shield); s.simdPosition = SIMD3(0, 0.45, -17.2); interior.addChildNode(s)
        let panel = SCNBox(width: 3.4, height: 1.4, length: 0.2, chamferRadius: 0.05)
        panel.materials = [material(PColor(hex: 0x1D2126))]
        let pn = SCNNode(geometry: panel); pn.simdPosition = SIMD3(0, -0.2, -16.95); interior.addChildNode(pn)
        for x: Float in [-0.05, -1.45, 1.35] {
            let post = SCNBox(width: 0.12, height: 1.1, length: 0.12, chamferRadius: 0.03)
            post.materials = [material(PColor(hex: 0x30363D))]
            let pnode = SCNNode(geometry: post); pnode.simdPosition = SIMD3(x, 1.25, -17.3)
            pnode.simdOrientation = simd_quatf(angle: -0.45, axis: SIMD3(1, 0, 0))
            interior.addChildNode(pnode)
        }
        let roof = SCNBox(width: 3.4, height: 0.12, length: 1.6, chamferRadius: 0.05)
        roof.materials = [material(PColor(hex: 0x30363D))]
        let rn = SCNNode(geometry: roof); rn.simdPosition = SIMD3(0, 1.85, -16.3); interior.addChildNode(rn)
        interior.enumerateHierarchy { node, _ in node.categoryBitMask = Self.interiorMask; node.castsShadow = false }
        addChildNode(interior)
    }

    // MARK: Per-frame updates

    func update(gearDown: Bool, landingLightsOn: Bool, time: TimeInterval) {
        let targetScale: Float = gearDown ? 1 : 0.001
        let s = gearNode.simdScale.y
        let ns = s + (targetScale - s) * 0.04
        gearNode.simdScale = SIMD3(repeating: ns)
        gearNode.isHidden = ns < 0.02
        landingLights.isHidden = !landingLightsOn

        let beaconOn = time.truncatingRemainder(dividingBy: 1.2) < 0.12
        beacons.forEach { $0.isHidden = !beaconOn }
        let phase = time.truncatingRemainder(dividingBy: 1.4)
        let strobeOn = phase < 0.05 || (phase > 0.15 && phase < 0.2)
        strobes.forEach { $0.isHidden = !strobeOn }
    }
}
