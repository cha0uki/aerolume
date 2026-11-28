import SceneKit
import simd

/// Airport layout shared by the scene and the spawn points. Runway 36/18 runs north–south along z.
enum Airport {
    static let runwayLength: Float = 3_000
    static let runwayWidth: Float = 45
    static let southThresholdZ: Float = runwayLength / 2      // runway 36 starts here
    static let taxiwayX: Float = 190
    static let terminalX: Float = 420
    static let towerPosition = SIMD3<Float>(300, 58, 120)
}

/// Builds the static world: sky, sun, terrain, runway with markings and lights, taxiways, buildings.
final class WorldBuilder {
    let scene: SCNScene
    let sun = SCNNode()
    let sky = SCNNode()

    init(scene: SCNScene) { self.scene = scene }

    func build() {
        scene.background.contents = PColor(hex: 0x9CC3E6)
        let horizon = PColor(hex: 0xC9DCEB)
        scene.fogColor = horizon
        scene.fogStartDistance = 9_000
        scene.fogEndDistance = 38_000
        scene.fogDensityExponent = 1.4

        addSky()
        addLights()
        addTerrain()
        addRunway()
        addTaxiways()
        addRunwayLights()
        addBuildings()
    }

    // MARK: Sky and light

    private func addSky() {
        let sphere = SCNSphere(radius: 2_000)   // follows the camera; inside fog start, drawn first
        sphere.segmentCount = 48
        let m = SCNMaterial()
        m.lightingModel = .constant
        m.isDoubleSided = true
        m.cullMode = .front
        m.writesToDepthBuffer = false
        m.readsFromDepthBuffer = false
        m.diffuse.contents = makeImage(width: 4, height: 512) { ctx in
            let colors = [PColor(hex: 0x2F6FB8).cgColor, PColor(hex: 0x7FB2E3).cgColor, PColor(hex: 0xD6E6F2).cgColor,
                          PColor(hex: 0xB9C7B0).cgColor, PColor(hex: 0x8B9A7A).cgColor] as CFArray
            let g = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: colors, locations: [0, 0.32, 0.5, 0.52, 1])!
            ctx.drawLinearGradient(g, start: .zero, end: CGPoint(x: 0, y: 512), options: [])
        }
        sphere.materials = [m]
        sky.geometry = sphere
        sky.renderingOrder = -100
        sky.castsShadow = false
        scene.rootNode.addChildNode(sky)
    }

    private func addLights() {
        let ambient = SCNNode()
        ambient.light = SCNLight()
        ambient.light!.type = .ambient
        ambient.light!.color = PColor(hex: 0x8C98A8)
        ambient.light!.intensity = 520
        scene.rootNode.addChildNode(ambient)

        let light = SCNLight()
        light.type = .directional
        light.color = PColor(hex: 0xFFF4E2)
        light.intensity = 1_150
        light.castsShadow = true
        light.shadowMode = .forward
        light.shadowMapSize = CGSize(width: 2048, height: 2048)
        light.orthographicScale = 70
        light.shadowRadius = 2
        light.shadowSampleCount = 4
        light.shadowColor = PColor(white: 0, alpha: 0.45)
        light.zNear = 1
        light.zFar = 600
        sun.light = light
        // Late-afternoon sun from the south-west.
        sun.simdOrientation = simd_normalize(simd_quatf(angle: .pi * 0.8, axis: SIMD3(0, 1, 0)) * simd_quatf(angle: -0.62, axis: SIMD3(1, 0, 0)))
        scene.rootNode.addChildNode(sun)
    }

    /// Keeps the sky dome centred on the camera and the shadow frustum around the aircraft.
    func follow(camera: SIMD3<Float>, aircraft: SIMD3<Float>) {
        sky.simdPosition = camera
        let back = sun.simdWorldFront * -250
        sun.simdPosition = aircraft + back
    }

    // MARK: Terrain

    private func addTerrain() {
        let n = Int(Terrain.size / Terrain.gridSpacing) + 1
        let half = Terrain.size / 2
        var verts = [SIMD3<Float>](); verts.reserveCapacity(n * n)
        var colors = [SIMD3<Float>](); colors.reserveCapacity(n * n)
        for iz in 0..<n {
            for ix in 0..<n {
                let x = Float(ix) * Terrain.gridSpacing - half, z = Float(iz) * Terrain.gridSpacing - half
                let h = Terrain.height(x: x, z: z)
                verts.append(SIMD3(x, h, z))
                let noise = Terrain.fbm(x * 0.003, z * 0.003)
                var c = simd_mix(SIMD3<Float>(0.30, 0.43, 0.20), SIMD3<Float>(0.42, 0.50, 0.26), SIMD3(repeating: noise))
                c = simd_mix(c, SIMD3(0.42, 0.40, 0.33), SIMD3(repeating: smoothstepf(250, 700, h)))
                c = simd_mix(c, SIMD3(0.93, 0.95, 0.97), SIMD3(repeating: smoothstepf(1_050, 1_300, h)))
                colors.append(c)
            }
        }
        var normals = [SIMD3<Float>](repeating: SIMD3(0, 1, 0), count: n * n)
        for iz in 1..<(n - 1) {
            for ix in 1..<(n - 1) {
                let hl = verts[iz * n + ix - 1].y, hr = verts[iz * n + ix + 1].y
                let hd = verts[(iz - 1) * n + ix].y, hu = verts[(iz + 1) * n + ix].y
                normals[iz * n + ix] = simd_normalize(SIMD3(hl - hr, 2 * Terrain.gridSpacing, hd - hu))
            }
        }
        var indices = [UInt32](); indices.reserveCapacity((n - 1) * (n - 1) * 6)
        for iz in 0..<(n - 1) {
            for ix in 0..<(n - 1) {
                let a = UInt32(iz * n + ix), b = a + 1, c = a + UInt32(n), d = c + 1
                indices += [a, c, b, b, c, d]
            }
        }
        let geo = SCNGeometry(sources: [source(verts, .vertex), source(normals, .normal), source(colors, .color)],
                              elements: [SCNGeometryElement(indices: indices, primitiveType: .triangles)])
        let m = SCNMaterial()
        m.diffuse.contents = PColor.white
        m.lightingModel = .lambert
        geo.materials = [m]
        let node = SCNNode(geometry: geo)
        node.castsShadow = false
        scene.rootNode.addChildNode(node)

        // Far ground so the horizon never shows a gap.
        let far = SCNFloor()
        far.reflectivity = 0
        far.firstMaterial = material(PColor(hex: 0x56693F))
        let farNode = SCNNode(geometry: far)
        farNode.simdPosition = SIMD3(0, -3, 0)
        farNode.castsShadow = false
        scene.rootNode.addChildNode(farNode)
    }

    private func source(_ v: [SIMD3<Float>], _ semantic: SCNGeometrySource.Semantic) -> SCNGeometrySource {
        let data = v.withUnsafeBufferPointer { Data(buffer: $0) }
        return SCNGeometrySource(data: data, semantic: semantic, vectorCount: v.count, usesFloatComponents: true,
                                 componentsPerVector: 3, bytesPerComponent: 4, dataOffset: 0,
                                 dataStride: MemoryLayout<SIMD3<Float>>.stride)
    }

    // MARK: Runway

    /// A flat rectangle lying on the ground. Its texture's top edge points north (-z) unless rotated.
    private func groundPlane(width: Float, length: Float, at p: SIMD3<Float>, contents: Any?, color: PColor? = nil,
                             headingRad: Float = 0, repeatV: Float = 1) -> SCNNode {
        let plane = SCNPlane(width: CGFloat(width), height: CGFloat(length))
        let m = SCNMaterial()
        m.diffuse.contents = contents ?? color
        m.lightingModel = .blinn
        m.specular.contents = PColor(white: 0.12, alpha: 1)
        m.diffuse.mipFilter = .linear
        m.diffuse.maxAnisotropy = 16
        if repeatV != 1 {
            m.diffuse.wrapT = .repeat
            m.diffuse.contentsTransform = SCNMatrix4MakeScale(1, CGFloat(repeatV), 1)
        }
        plane.materials = [m]
        let node = SCNNode(geometry: plane)
        node.simdOrientation = simd_quatf(angle: headingRad, axis: SIMD3(0, 1, 0)) * simd_quatf(angle: -.pi / 2, axis: SIMD3(1, 0, 0))
        node.simdPosition = p
        node.castsShadow = false
        return node
    }

    private func addRunway() {
        let L = Airport.runwayLength, W = Airport.runwayWidth
        // Shoulders, then the runway surface with a repeating centreline/edge-line tile (300 m per tile).
        scene.rootNode.addChildNode(groundPlane(width: W + 16, length: L + 120, at: SIMD3(0, 0.03, 0), contents: nil,
                                                color: PColor(hex: 0x4D4F4C)))
        let tile = makeImage(width: 64, height: 1024) { ctx in
            ctx.setFillColor(PColor(hex: 0x2E3033).cgColor); ctx.fill(CGRect(x: 0, y: 0, width: 64, height: 1024))
            // subtle tyre marks / patching
            for i in 0..<40 {
                let y = CGFloat((i * 97) % 1024), x = CGFloat(18 + (i * 13) % 26)
                ctx.setFillColor(PColor(white: 0.12, alpha: 0.25).cgColor)
                ctx.fill(CGRect(x: x, y: y, width: 3, height: 60))
            }
            ctx.setFillColor(PColor(white: 0.93, alpha: 1).cgColor)
            ctx.fill(CGRect(x: 1, y: 0, width: 1.5, height: 1024))        // edge lines
            ctx.fill(CGRect(x: 61.5, y: 0, width: 1.5, height: 1024))
            let dash: CGFloat = 1024 / 6
            for k in 0..<6 { ctx.fill(CGRect(x: 31, y: CGFloat(k) * dash + 4, width: 2, height: dash * 0.6)) }
        }
        scene.rootNode.addChildNode(groundPlane(width: W, length: L, at: SIMD3(0, 0.06, 0), contents: tile, repeatV: L / 300))

        // Threshold markings with designators at both ends.
        for (designator, z, heading) in [("36", Airport.southThresholdZ - 60, Float(0)), ("18", -Airport.southThresholdZ + 60, Float.pi)] {
            let img = makeImage(width: 128, height: 340) { ctx in
                ctx.setFillColor(PColor(white: 0.95, alpha: 1).cgColor)
                // Piano keys at the bottom (approach end)
                for k in 0..<8 where k != 3 && k != 4 {
                    ctx.fill(CGRect(x: 8 + CGFloat(k) * 14.5, y: 255, width: 9, height: 80))
                }
                drawText(designator, in: ctx, center: CGPoint(x: 64, y: 175), fontSize: 64, color: PColor(white: 0.95, alpha: 1).cgColor)
                // Threshold bar
                ctx.fill(CGRect(x: 2, y: 335, width: 124, height: 5))
            }
            let node = groundPlane(width: W, length: 120, at: SIMD3(0, 0.08, z), contents: img, headingRad: heading)
            node.geometry?.firstMaterial?.transparency = 1
            node.geometry?.firstMaterial?.blendMode = .alpha
            scene.rootNode.addChildNode(node)
        }
        // Aiming-point blocks 400 m past each threshold.
        for z in [Airport.southThresholdZ - 400, -Airport.southThresholdZ + 400] {
            for x: Float in [-11, 11] {
                scene.rootNode.addChildNode(groundPlane(width: 9, length: 50, at: SIMD3(x, 0.08, z), contents: nil, color: PColor(white: 0.93, alpha: 1)))
            }
        }
    }

    private func addTaxiways() {
        let asphalt = PColor(hex: 0x3B3D3F)
        let L = Airport.runwayLength
        // Parallel taxiway and three connectors.
        scene.rootNode.addChildNode(groundPlane(width: 23, length: L, at: SIMD3(Airport.taxiwayX, 0.04, 0), contents: nil, color: asphalt))
        for z in [-L / 2 + 40, 0, L / 2 - 40] {
            scene.rootNode.addChildNode(groundPlane(width: Airport.taxiwayX, length: 23, at: SIMD3(Airport.taxiwayX / 2, 0.045, z),
                                                    contents: nil, color: asphalt))
        }
        // Apron in front of the terminal.
        scene.rootNode.addChildNode(groundPlane(width: 210, length: 700, at: SIMD3(Airport.terminalX - 120, 0.04, 0), contents: nil,
                                                color: PColor(hex: 0x5A5C5C)))
        // Yellow taxiway centreline.
        scene.rootNode.addChildNode(groundPlane(width: 0.4, length: L, at: SIMD3(Airport.taxiwayX, 0.06, 0), contents: nil,
                                                color: PColor(hex: 0xE3B53A)))
    }

    private func addRunwayLights() {
        let holder = SCNNode()
        func lamp(_ p: SIMD3<Float>, _ color: PColor, size: CGFloat = 0.35) {
            let s = SCNSphere(radius: size)
            s.segmentCount = 6
            s.materials = [material(color, emission: color, constant: true)]
            let n = SCNNode(geometry: s)
            n.simdPosition = p
            n.castsShadow = false
            holder.addChildNode(n)
        }
        let L = Airport.runwayLength, halfW = Airport.runwayWidth / 2 + 1.5
        var z = -L / 2
        while z <= L / 2 {
            let nearEnd = abs(z) > L / 2 - 600
            lamp(SIMD3(-halfW, 0.4, z), nearEnd ? PColor(hex: 0xFFD27A) : .white)
            lamp(SIMD3(halfW, 0.4, z), nearEnd ? PColor(hex: 0xFFD27A) : .white)
            z += 60
        }
        for x in stride(from: -halfW, through: halfW, by: 4.5) {
            lamp(SIMD3(x, 0.4, L / 2 + 2), PColor(hex: 0x3CFF7A))     // threshold 36 (green)
            lamp(SIMD3(x, 0.4, -L / 2 - 2), PColor(hex: 0xFF3B30))    // end of runway (red)
        }
        // Approach lighting south of runway 36: 900 m centre row with crossbars.
        for k in 1...30 {
            let zz = L / 2 + Float(k) * 30
            lamp(SIMD3(0, 0.8, zz), .white, size: 0.45)
            if k % 5 == 0 { for x in stride(from: Float(-15), through: 15, by: 3) { lamp(SIMD3(x, 0.8, zz), .white, size: 0.4) } }
        }
        // Precision approach path indicator (four boxes left of the runway, 3° glidepath).
        for (i, x) in [Float(-38), -46, -54, -62].enumerated() {
            lamp(SIMD3(x, 1.0, L / 2 - 400), i < 2 ? .white : PColor(hex: 0xFF3B30), size: 0.6)
        }
        scene.rootNode.addChildNode(holder.flattenedClone())
    }

    // MARK: Buildings

    private func addBuildings() {
        func box(_ size: SIMD3<Float>, at p: SIMD3<Float>, _ color: PColor) {
            let b = SCNBox(width: CGFloat(size.x), height: CGFloat(size.y), length: CGFloat(size.z), chamferRadius: 0.5)
            b.materials = [material(color)]
            let n = SCNNode(geometry: b)
            n.simdPosition = SIMD3(p.x, p.y + size.y / 2, p.z)
            scene.rootNode.addChildNode(n)
        }
        // Terminal with a glass band and piers.
        box(SIMD3(40, 18, 520), at: SIMD3(Airport.terminalX, 0, 0), PColor(hex: 0xD8D3C8))
        box(SIMD3(41, 5, 521), at: SIMD3(Airport.terminalX, 8, 0), PColor(hex: 0x2B4A63))
        for z: Float in [-180, -60, 60, 180] { box(SIMD3(60, 6, 8), at: SIMD3(Airport.terminalX - 50, 0, z), PColor(hex: 0xBFC3C6)) }
        // Hangars
        box(SIMD3(70, 22, 90), at: SIMD3(Airport.terminalX - 20, 0, -620), PColor(hex: 0xA9B2B6))
        box(SIMD3(70, 22, 90), at: SIMD3(Airport.terminalX - 20, 0, 620), PColor(hex: 0xA9B2B6))
        // Control tower
        let shaft = SCNCylinder(radius: 4, height: 50)
        shaft.materials = [material(PColor(hex: 0xE2E0DA))]
        let shaftNode = SCNNode(geometry: shaft)
        shaftNode.simdPosition = SIMD3(Airport.towerPosition.x, 25, Airport.towerPosition.z)
        scene.rootNode.addChildNode(shaftNode)
        let cab = SCNCylinder(radius: 8, height: 7)
        cab.materials = [material(PColor(hex: 0x24415A)), material(PColor(hex: 0xEDEDED)), material(PColor(hex: 0xEDEDED))]
        let cabNode = SCNNode(geometry: cab)
        cabNode.simdPosition = SIMD3(Airport.towerPosition.x, 53.5, Airport.towerPosition.z)
        scene.rootNode.addChildNode(cabNode)
        // A scattering of low buildings outside the fence.
        for i in 0..<36 {
            let a = Float(i) * 0.71, r = 1_400 + Float((i * 173) % 900)
            let p = SIMD3<Float>(cos(a) * r + 600, 0, sin(a) * r)
            if abs(p.x) < 400 && abs(p.z) < 2_200 { continue }
            let h = 8 + Float((i * 37) % 26)
            box(SIMD3(24 + Float(i % 3) * 10, h, 30), at: p, PColor(white: CGFloat(0.62 + Float(i % 4) * 0.07), alpha: 1))
        }
    }
}
