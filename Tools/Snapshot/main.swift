// Offscreen render check on a Mac (no iPhone needed):
//   swiftc -O ../../Aerolume/Sim/*.swift ../../Aerolume/Scene/*.swift main.swift -o snapshot && ./snapshot <outdir>
import Foundation
import SceneKit
import Metal
import AppKit
import simd

let out = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "."
let sim = SimController()
guard let device = MTLCreateSystemDefaultDevice() else { fatalError("no Metal device") }
let renderer = SCNRenderer(device: device, options: nil)
renderer.scene = sim.scene
renderer.delegate = sim
renderer.autoenablesDefaultLighting = false

func shot(_ name: String, frames: Int, mode: CameraMode, setup: () -> Void = {}) {
    setup()
    sim.cameraMode = mode
    var t: TimeInterval = 100
    for _ in 0..<frames {
        sim.renderer(renderer, updateAtTime: t)
        t += 1.0 / 60
    }
    let img = renderer.snapshot(atTime: t, with: CGSize(width: 1280, height: 720), antialiasingMode: .multisampling4X)
    guard let tiff = img.tiffRepresentation, let rep = NSBitmapImageRep(data: tiff),
          let png = rep.representation(using: .png, properties: [:]) else { return }
    let url = URL(fileURLWithPath: out).appendingPathComponent("\(name).png")
    try? png.write(to: url)
    let tm = sim.model.telemetry
    print(name, url.path, String(format: "alt %.0fft ias %.0fkt pitch %.1f", tm.altitudeFt, tm.iasKt, tm.pitchDeg))
}

shot("1-runway-chase", frames: 90, mode: .chase)
shot("2-runway-orbit", frames: 5, mode: .orbit) { sim.orbitYaw = 2.3; sim.orbitPitch = 0.18; sim.orbitDistance = 60 }
shot("3-cockpit", frames: 5, mode: .cockpit)
shot("4-approach", frames: 240, mode: .chase) { sim.resetOnApproach() }
shot("5-tower", frames: 5, mode: .tower)
shot("6-approach-orbit", frames: 5, mode: .orbit) { sim.orbitYaw = -0.9; sim.orbitPitch = 0.05; sim.orbitDistance = 45 }
