#if os(iOS)
import SwiftUI
import SceneKit

/// Hosts the SceneKit view; the SimController drives it as the renderer delegate.
struct SceneContainer: UIViewRepresentable {
    let sim: SimController

    func makeUIView(context: Context) -> SCNView {
        let view = SCNView(frame: .zero)
        view.scene = sim.scene
        view.delegate = sim
        view.pointOfView = sim.chaseCamera
        view.isPlaying = true
        view.loops = true
        view.preferredFramesPerSecond = 60
        view.antialiasingMode = .multisampling4X
        view.backgroundColor = .black
        view.isJitteringEnabled = false
        view.rendersContinuously = true
        sim.view = view
        return view
    }

    func updateUIView(_ uiView: SCNView, context: Context) {}
}
#endif
