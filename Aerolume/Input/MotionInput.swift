#if os(iOS)
import CoreMotion
import UIKit

/// Tilt steering from the gravity vector, relative to a calibrated "neutral" hold.
/// Roll = tilt the phone like a steering wheel; pitch = tilt the top edge toward you (pull) or away (push).
final class MotionInput {
    private let manager = CMMotionManager()
    private var neutralPitch: Double?
    private var orientation: UIInterfaceOrientation = .landscapeRight
    var onUpdate: ((Float, Float) -> Void)?

    var isAvailable: Bool { manager.isDeviceMotionAvailable }

    func start() {
        guard manager.isDeviceMotionAvailable, !manager.isDeviceMotionActive else { return }
        refreshOrientation()
        manager.deviceMotionUpdateInterval = 1.0 / 60
        manager.startDeviceMotionUpdates(to: .main) { [weak self] motion, _ in
            guard let self, let g = motion?.gravity else { return }
            self.handle(gx: g.x, gy: g.y, gz: g.z)
        }
    }

    func stop() { manager.stopDeviceMotionUpdates() }

    /// Next update becomes the new neutral pitch.
    func calibrate() { neutralPitch = nil; refreshOrientation() }

    func refreshOrientation() {
        if let scene = UIApplication.shared.connectedScenes.compactMap({ $0 as? UIWindowScene }).first {
            orientation = scene.interfaceOrientation
        }
    }

    private func handle(gx: Double, gy: Double, gz: Double) {
        // Screen axes in device coordinates for each landscape orientation.
        // landscapeRight: device top points left → screen-right = -y, screen-up = +x.
        // landscapeLeft:  device top points right → screen-right = +y, screen-up = -x.
        let right: (Double, Double) = orientation == .landscapeLeft ? (0, 1) : (0, -1)
        let up: (Double, Double) = orientation == .landscapeLeft ? (-1, 0) : (1, 0)
        let gRight = gx * right.0 + gy * right.1
        let gUp = gx * up.0 + gy * up.1

        // Steering-wheel angle: gravity sliding toward screen-right means the right side dipped.
        let rollAngle = atan2(gRight, -gUp)
        // Screen tilt from vertical: grows as the screen faces the sky.
        let pitchAngle = atan2(-gz, -gUp)
        if neutralPitch == nil { neutralPitch = pitchAngle }
        let dPitch = pitchAngle - (neutralPitch ?? pitchAngle)

        // Top edge toward you (screen turns toward the floor) = pull = nose up. "Invert pitch" flips it.
        onUpdate?(shape(-dPitch, full: 0.42), shape(rollAngle, full: 0.55))
    }

    /// Dead zone near centre, expo curve, ±1 at `full` radians.
    private func shape(_ angle: Double, full: Double) -> Float {
        let dead = 0.035
        let a = abs(angle)
        guard a > dead else { return 0 }
        let t = min((a - dead) / (full - dead), 1)
        let curved = 0.35 * t + 0.65 * t * t * t
        return Float(curved * (angle < 0 ? -1 : 1))
    }
}
#endif
