import SwiftUI

struct ContentView: View {
    @StateObject private var sim = SimController()
    #if os(iOS)
    @State private var motion = MotionInput()
    #endif

    var body: some View {
        ZStack {
            #if os(iOS)
            SceneContainer(sim: sim).ignoresSafeArea()
            #else
            Color.black
            #endif
            if sim.cameraMode == .orbit { OrbitGestureLayer(sim: sim) }
            HUDView(sim: sim)
        }
        .onAppear(perform: startInput)
        .onChange(of: sim.controlMode) { _ in startInput() }
    }

    private func startInput() {
        #if os(iOS)
        UIApplication.shared.isIdleTimerDisabled = true
        if sim.controlMode == .tilt && motion.isAvailable {
            motion.onUpdate = { [weak sim] p, r in sim?.setStick(pitch: p, roll: r) }
            motion.calibrate()
            motion.start()
        } else {
            motion.stop()
            sim.setStick(pitch: 0, roll: 0)
        }
        sim.recalibrate = { [motion] in motion.calibrate() }
        #endif
    }
}

/// Drag to orbit, pinch to zoom (orbit camera only).
struct OrbitGestureLayer: View {
    @ObservedObject var sim: SimController
    @State private var start: (Float, Float)?
    @State private var startDistance: Float?

    var body: some View {
        Color.clear.contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 2)
                .onChanged { g in
                    if start == nil { start = (sim.orbitYaw, sim.orbitPitch) }
                    sim.orbitYaw = start!.0 - Float(g.translation.width) * 0.008
                    sim.orbitPitch = clampf(start!.1 + Float(g.translation.height) * 0.006, -0.1, 1.4)
                }
                .onEnded { _ in start = nil })
            .simultaneousGesture(MagnificationGesture()
                .onChanged { s in
                    if startDistance == nil { startDistance = sim.orbitDistance }
                    sim.orbitDistance = clampf(startDistance! / Float(s), 25, 400)
                }
                .onEnded { _ in startDistance = nil })
    }
}
