using CoreMotion;
using Foundation;
using UIKit;

namespace Aerolume.iOS.Input;

/// <summary>
/// Tilt steering from the gravity vector, relative to a calibrated neutral hold.
/// Roll: turn the device like a steering wheel. Pitch: tilt the top edge toward you to pull (nose up).
/// </summary>
sealed class TiltInput
{
    readonly CMMotionManager manager = new();
    double? neutralPitch;
    public UIInterfaceOrientation Orientation = UIInterfaceOrientation.LandscapeRight;
    public float Sensitivity = 1.0f;
    public bool InvertPitch;
    public float Pitch { get; private set; }
    public float Roll { get; private set; }
    public bool Available => manager.DeviceMotionAvailable;

    public void Start()
    {
        if (!manager.DeviceMotionAvailable || manager.DeviceMotionActive) return;
        manager.DeviceMotionUpdateInterval = 1.0 / 60;
        manager.StartDeviceMotionUpdates(NSOperationQueue.MainQueue, (motion, _) =>
        {
            if (motion == null) return;
            var g = motion.Gravity;
            Handle(g.X, g.Y, g.Z);
        });
    }

    public void Stop() { manager.StopDeviceMotionUpdates(); Pitch = 0; Roll = 0; }

    public void Calibrate() => neutralPitch = null;

    void Handle(double gx, double gy, double gz)
    {
        // Screen axes in device coordinates. LandscapeRight: device top points left → screen-right = −y, screen-up = +x.
        bool left = Orientation == UIInterfaceOrientation.LandscapeLeft;
        double gRight = left ? gy : -gy;
        double gUp = left ? -gx : gx;
        double roll = Math.Atan2(gRight, -gUp);
        double pitchAngle = Math.Atan2(-gz, -gUp);
        neutralPitch ??= pitchAngle;
        double dPitch = -(pitchAngle - neutralPitch.Value);
        float p = Shape(dPitch, 0.40 / Sensitivity), r = Shape(roll, 0.52 / Sensitivity);
        Pitch = InvertPitch ? -p : p;
        Roll = r;
    }

    static float Shape(double angle, double full)
    {
        const double dead = 0.03;
        double a = Math.Abs(angle);
        if (a < dead) return 0;
        double t = Math.Min((a - dead) / (full - dead), 1);
        double curved = 0.4 * t + 0.6 * t * t * t;
        return (float)(curved * Math.Sign(angle));
    }
}
