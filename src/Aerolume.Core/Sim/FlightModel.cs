using System.Numerics;

namespace Aerolume.Core.Sim;

public enum ControlLaw { Direct, Assisted }

public struct ControlInputs
{
    public float Pitch;        // -1 push … +1 pull
    public float Roll;         // -1 left … +1 right
    public float Yaw;          // -1 left … +1 right
    public float Throttle;     // 0 … 1
    public float Brakes;       // 0 … 1
    public bool ParkingBrake;
    public int FlapIndex;
    public bool GearDown;
    public bool Spoilers;
    public float Trim;         // -1 … +1

    public static ControlInputs Parked => new() { ParkingBrake = true, GearDown = true, FlapIndex = 1 };
}

public struct Telemetry
{
    public float IasKt, GroundSpeedKt, AltitudeFt, RadarAltitudeFt, VerticalSpeedFpm;
    public float HeadingDeg, PitchDeg, RollDeg, AlphaDeg, GLoad, Thrust, Mach;
    public bool OnGround, Stalling, Overspeed, Crashed;
    public string CrashReason;
    public float? LastTouchdownFpm;
    public int TouchdownCount;
}

/// <summary>
/// Rigid-body flight model: 6 degrees of freedom, coefficient aerodynamics with a soft stall,
/// spool-lagged thrust with ram drag, spring-damper landing gear and tyre friction.
/// </summary>
public sealed class FlightModel
{
    public readonly AircraftConfig Config;
    public Vector3 Position;
    public Vector3 Velocity;                      // world m/s
    public Quaternion Orientation = Quaternion.Identity;
    public Vector3 AngularVelocity;               // body rad/s: x = pitch up, y = yaw left, z = roll left
    public float EngineSpool { get; private set; }
    public Telemetry Telemetry;
    public ControlInputs Controls = ControlInputs.Parked;
    public ControlLaw Law = ControlLaw.Direct;
    /// <summary>Direct law only: slowly trims out steady stick pressure, like a light auto-trim.</summary>
    public bool AutoTrim = true;
    public Vector3 Surfaces { get; private set; }  // elevator, aileron, rudder actually applied

    Vector3 lastAccel = new(0, -Units.G, 0);
    bool wasOnGround = true;
    float airborneTime;
    float pitchIntegral, rollIntegral, autoTrim;

    public FlightModel(AircraftConfig? config = null) => Config = config ?? new AircraftConfig();

    // ---------------------------------------------------------------- placement

    public static Quaternion OrientationFrom(float headingDeg, float pitchDeg) =>
        Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, -headingDeg * M.Deg) *
                             Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitchDeg * M.Deg));

    public void PlaceOnGround(float x, float z, float headingDeg)
    {
        Orientation = OrientationFrom(headingDeg, 0);
        Position = new Vector3(x, Terrain.SurfaceHeight(x, z) - Config.Gear[1].Position.Y - 0.06f, z);
        Velocity = Vector3.Zero; AngularVelocity = Vector3.Zero; EngineSpool = 0;
        Controls = ControlInputs.Parked;
        Controls.FlapIndex = Config.TakeoffFlap;
        Telemetry = default; Telemetry.CrashReason = "";
        wasOnGround = true; airborneTime = 0; autoTrim = 0; pitchIntegral = 0; rollIntegral = 0;
        RefreshTelemetry();
    }

    public void PlaceInAir(Vector3 position, float headingDeg, float speedKt, float pitchDeg, float flightPathDeg, float spool)
    {
        Orientation = OrientationFrom(headingDeg, pitchDeg);
        Position = position;
        float v = speedKt / Units.KtPerMps, h = headingDeg * M.Deg, g = flightPathDeg * M.Deg;
        Velocity = new Vector3(MathF.Sin(h) * MathF.Cos(g), MathF.Sin(g), -MathF.Cos(h) * MathF.Cos(g)) * v;
        AngularVelocity = Vector3.Zero;
        EngineSpool = spool;
        Telemetry = default; Telemetry.CrashReason = "";
        wasOnGround = false; airborneTime = 10; autoTrim = 0; pitchIntegral = 0; rollIntegral = 0;
        RefreshTelemetry();
    }

    // ---------------------------------------------------------------- simulation

    public void Step(float totalDt)
    {
        if (Telemetry.Crashed) return;
        int sub = Math.Max(1, (int)MathF.Ceiling(totalDt / (1f / 240f)));
        float dt = totalDt / sub;
        for (int i = 0; i < sub; i++) Integrate(dt);
        RefreshTelemetry();
    }

    void Integrate(float dt)
    {
        var c = Config;
        float mass = c.Mass;
        var force = new Vector3(0, -mass * Units.G, 0);
        var torque = Vector3.Zero;

        float target = M.Clamp(Controls.Throttle, 0, 1);
        float spoolStep = c.SpoolRate * dt;
        EngineSpool += M.Clamp(target - EngineSpool, -spoolStep * 1.4f, spoolStep);

        float rho = Atmosphere.Density(Position.Y);
        float speedLapse = MathF.Max(0.55f, 1 - Velocity.Length() / 420f);
        float thrust = EngineSpool * c.MaxThrust * MathF.Pow(rho / 1.225f, 0.75f) * speedLapse;
        force += Orientation.ToWorld(new Vector3(0, 0, -thrust));

        var vBody = Orientation.ToBody(Velocity);
        float speed = vBody.Length();
        UpdateControlLaws(dt, vBody, speed);

        if (speed > 1)
        {
            float u = -vBody.Z, w = vBody.Y, vs = vBody.X;
            float alpha = MathF.Atan2(-w, MathF.Max(u, 0.1f));
            float beta = MathF.Atan2(vs, MathF.Max(MathF.Abs(u), 0.1f));
            float qbar = 0.5f * rho * speed * speed;
            int flap = Math.Min(Controls.FlapIndex, c.FlapCl.Length - 1);

            float stall = c.StallAlpha + c.FlapStallDelta[flap];
            float clMax = c.Cl0 + c.ClAlpha * stall;
            float cl;
            if (alpha > stall) cl = clMax * (1 - c.PostStallDrop * M.SmoothStep(0, 0.18f, alpha - stall));
            else if (alpha < -stall) cl = -clMax * 0.8f;
            else cl = c.Cl0 + c.ClAlpha * alpha;
            cl += c.FlapCl[flap] * (alpha > stall ? 0.6f : 1f);
            if (Controls.Spoilers) cl *= 1 - c.SpoilerLiftLoss;

            float cd = c.Cd0 + c.InducedK * cl * cl + c.FlapCd[flap];
            if (Controls.GearDown) cd += c.GearCd;
            if (Controls.Spoilers) cd += c.SpoilerCd;
            if (alpha > stall) cd += 0.9f * M.SmoothStep(0, 0.35f, alpha - stall);

            var vDir = Velocity / speed;
            var right = Orientation.Right();
            var liftDir = Vector3.Cross(right, vDir);
            float ll = liftDir.Length();
            liftDir = ll > 1e-4f ? liftDir / ll : Orientation.Up();
            var sideDir = Vector3.Normalize(Vector3.Cross(vDir, liftDir));   // points right

            float s = c.WingArea;
            force += liftDir * (cl * qbar * s);
            force -= vDir * (cd * qbar * s);
            force += sideDir * (c.CyBeta * beta * qbar * s);

            float qRate = AngularVelocity.X, rRight = -AngularVelocity.Y, pRight = -AngularVelocity.Z;
            float vRef = MathF.Max(speed, 20);
            float cm = c.Cm0 + c.CmAlpha * M.Clamp(alpha, -0.5f, 0.5f) + c.CmElevator * Surfaces.X
                       + c.CmQ * qRate * c.MeanChord / (2 * vRef) + c.FlapCm[flap];
            float rollAuthority = alpha > stall ? 0.4f : 1f;
            float clRoll = c.ClAileron * Surfaces.Y * rollAuthority + c.ClP * pRight * c.WingSpan / (2 * vRef) + c.ClBeta * beta;
            float cn = c.CnBeta * beta + c.CnRudder * Surfaces.Z + c.CnR * rRight * c.WingSpan / (2 * vRef);
            torque += new Vector3(cm * qbar * s * c.MeanChord, -cn * qbar * s * c.WingSpan, -clRoll * qbar * s * c.WingSpan);
        }

        bool onGround = ApplyGround(ref force, ref torque);
        torque -= AngularVelocity * c.Inertia * 0.08f;

        var accel = force / mass;
        Velocity += accel * dt;
        Position += Velocity * dt;
        lastAccel = accel;

        var iw = AngularVelocity * c.Inertia;
        var wdot = (torque - Vector3.Cross(AngularVelocity, iw)) / c.Inertia;
        AngularVelocity += wdot * dt;
        var wq = new Quaternion(AngularVelocity.X, AngularVelocity.Y, AngularVelocity.Z, 0);
        var dq = Orientation * wq;
        Orientation = Quaternion.Normalize(new Quaternion(
            Orientation.X + dq.X * 0.5f * dt, Orientation.Y + dq.Y * 0.5f * dt,
            Orientation.Z + dq.Z * 0.5f * dt, Orientation.W + dq.W * 0.5f * dt));

        if (onGround && !wasOnGround && airborneTime > 1.5f)
        {
            float vsTd = Velocity.Y;
            Telemetry.LastTouchdownFpm = vsTd * Units.FpmPerMps;
            Telemetry.TouchdownCount++;
            if (-vsTd > c.CrashVerticalSpeed) Crash($"Hard landing: {(int)(-vsTd * Units.FpmPerMps)} fpm");
        }
        airborneTime = onGround ? 0 : airborneTime + dt;
        wasOnGround = onGround;
        if (Position.Y < Terrain.SurfaceHeight(Position.X, Position.Z) - 2) Crash("Terrain impact");
    }

    void UpdateControlLaws(float dt, Vector3 vBody, float speed)
    {
        var c = Config;
        // Direct law: what IF-style mobile sims do. Stick drives the surfaces; trim offsets the elevator.
        if (Law == ControlLaw.Direct || wasOnGround || speed < 35)
        {
            if (AutoTrim && !wasOnGround && speed > 50)
            {
                // Bleed steady stick pressure into trim so the aircraft holds what you set.
                autoTrim = M.Clamp(autoTrim + Controls.Pitch * 0.06f * dt, -0.6f, 0.6f);
            }
            else if (wasOnGround) autoTrim = M.Lerp(autoTrim, 0, M.Clamp(dt * 0.5f, 0, 1));
            float elev = M.Clamp(Controls.Pitch + (Controls.Trim * c.TrimPerUnit) + autoTrim, -1, 1);
            float beta0 = MathF.Atan2(vBody.X, MathF.Max(-vBody.Z, 0.1f));
            float yawDamper = wasOnGround ? 0 : beta0 * 2.5f;          // simple turn coordinator
            Surfaces = new Vector3(elev, M.Clamp(Controls.Roll, -1, 1), M.Clamp(Controls.Yaw + yawDamper, -1, 1));
            pitchIntegral = elev; rollIntegral = 0;
            return;
        }

        // Assisted law (fly-by-wire): rate command, attitude hold, auto-trim, protections.
        var right = Orientation.Right(); var up = Orientation.Up(); var fwd = Orientation.Forward();
        float bank = MathF.Atan2(-right.Y, up.Y);
        float pitch = MathF.Asin(M.Clamp(fwd.Y, -1, 1));
        float alpha = MathF.Atan2(-vBody.Y, MathF.Max(-vBody.Z, 0.1f));
        int flap = Math.Min(Controls.FlapIndex, c.FlapCl.Length - 1);
        float stall = c.StallAlpha + c.FlapStallDelta[flap];
        float sched = M.Clamp(MathF.Pow(130 / speed, 2), 0.35f, 4);

        float cb = MathF.Max(MathF.Cos(MathF.Min(MathF.Abs(bank), 67 * M.Deg)), 0.35f);
        float qCmd = M.Clamp(Controls.Pitch, -1, 1) * 6 * M.Deg + Units.G / speed * (1 / cb - cb);
        float alphaProt = stall - 3 * M.Deg;
        if (alpha > alphaProt) qCmd = MathF.Min(qCmd, -(alpha - alphaProt) * 2);
        if (pitch > 25 * M.Deg) qCmd = MathF.Min(qCmd, -(pitch - 25 * M.Deg) * 0.8f);
        if (pitch < -15 * M.Deg) qCmd = MathF.Max(qCmd, (-15 * M.Deg - pitch) * 0.8f);
        float qErr = qCmd - AngularVelocity.X;
        pitchIntegral = M.Clamp(pitchIntegral + qErr * 5 * sched * dt, -1, 1);
        float elevator = M.Clamp(pitchIntegral + qErr * 3.5f * sched, -1, 1);

        float pRight = -AngularVelocity.Z;
        float pCmd = M.Clamp(Controls.Roll, -1, 1) * 15 * M.Deg;
        if (MathF.Abs(Controls.Roll) < 0.05f && MathF.Abs(bank) > 33 * M.Deg)
            pCmd = -MathF.CopySign(MathF.Min(5 * M.Deg, (MathF.Abs(bank) - 33 * M.Deg) * 0.5f), bank);
        if (bank > 67 * M.Deg) pCmd = MathF.Min(pCmd, -(bank - 67 * M.Deg) * 2);
        if (bank < -67 * M.Deg) pCmd = MathF.Max(pCmd, (-67 * M.Deg - bank) * 2);
        float pErr = pCmd - pRight;
        rollIntegral = M.Clamp(rollIntegral + pErr * 2 * sched * dt, -0.6f, 0.6f);
        float aileron = M.Clamp(rollIntegral + pErr * 1.6f * sched, -1, 1);

        float beta = MathF.Atan2(vBody.X, MathF.Max(-vBody.Z, 0.1f));
        float rudder = M.Clamp(Controls.Yaw + beta * 3 * sched, -1, 1);
        Surfaces = new Vector3(elevator, aileron, rudder);
    }

    bool ApplyGround(ref Vector3 force, ref Vector3 torque)
    {
        var c = Config;
        bool touching = false;
        var up = Vector3.UnitY;
        var bodyFwd = Orientation.Forward();
        float gs = new Vector2(Velocity.X, Velocity.Z).Length();
        var wWorld = Orientation.ToWorld(AngularVelocity);
        var f0 = force; var t0 = torque;

        void Contact(Vector3 local, float k, float damp, GearLeg? leg)
        {
            var r = Orientation.ToWorld(local);
            var p = Position + r;
            float depth = Terrain.SurfaceHeight(p.X, p.Z) - p.Y;
            if (depth <= 0) return;
            touching = true;
            var vp = Velocity + Vector3.Cross(wWorld, r);
            float normal = MathF.Max(0, k * depth - damp * vp.Y);
            var f = up * normal;

            var fwd = new Vector3(bodyFwd.X, 0, bodyFwd.Z);
            fwd = fwd.Length() > 1e-3f ? Vector3.Normalize(fwd) : -Vector3.UnitZ;
            if (leg is { Steerable: true })
            {
                float steerScale = 1 - M.SmoothStep(4, 30, gs) * 0.9f;
                float tiller = M.Clamp(Controls.Yaw + Controls.Roll, -1, 1);
                fwd = Vector3.Transform(fwd, Quaternion.CreateFromAxisAngle(up, -tiller * c.MaxSteerAngle * steerScale));
            }
            var side = Vector3.Normalize(Vector3.Cross(up, fwd));
            float vF = Vector3.Dot(vp, fwd), vS = Vector3.Dot(vp, side);

            if (leg is { } g)
            {
                float mu = c.RollingResistance;
                if (g.Braked) mu += c.BrakeFriction * (Controls.ParkingBrake ? 1 : Controls.Brakes);
                bool slow = MathF.Abs(vF) < 0.4f;
                float lon = slow ? -vF * 4 * normal : -MathF.CopySign(mu * normal, vF);
                float maxLon = MathF.Max(mu, 0.02f) * normal * (slow ? 3 : 1);
                f += fwd * M.Clamp(lon, -maxLon, maxLon);
                f += side * M.Clamp(-vS * 60_000, -c.LateralFriction * normal, c.LateralFriction * normal);
            }
            else
            {
                var hz = new Vector3(vp.X, 0, vp.Z);
                float hl = hz.Length();
                if (hl > 0.01f) f -= hz / hl * (0.6f * normal);
                if (normal > c.Mass * Units.G * 3.0f || vp.Y < -3.0f) Crash("Structural impact");
            }
            f0 += f;
            t0 += Orientation.ToBody(Vector3.Cross(r, f));
        }

        if (Controls.GearDown)
            foreach (var leg in c.Gear) Contact(leg.Position, leg.Stiffness, leg.Damping, leg);
        foreach (var p in c.StructurePoints) Contact(p, 2.0e6f, 3e5f, null);
        force = f0; torque = t0;
        return touching;
    }

    void Crash(string reason)
    {
        if (Telemetry.Crashed) return;
        Telemetry.Crashed = true;
        Telemetry.CrashReason = reason;
        Velocity = Vector3.Zero; AngularVelocity = Vector3.Zero; EngineSpool = 0;
    }

    void RefreshTelemetry()
    {
        var fwd = Orientation.Forward(); var upB = Orientation.Up(); var right = Orientation.Right();
        float hdg = MathF.Atan2(fwd.X, -fwd.Z) / M.Deg; if (hdg < 0) hdg += 360;
        float rho = Atmosphere.Density(Position.Y);
        float tas = Velocity.Length();
        var vBody = Orientation.ToBody(Velocity);
        float ground = Terrain.SurfaceHeight(Position.X, Position.Z);
        float gearBottom = Position.Y + Config.Gear[1].Position.Y;
        float tempK = MathF.Max(288.15f - 0.0065f * Position.Y, 216.65f);

        Telemetry.IasKt = tas * MathF.Sqrt(rho / 1.225f) * Units.KtPerMps;
        Telemetry.GroundSpeedKt = new Vector2(Velocity.X, Velocity.Z).Length() * Units.KtPerMps;
        Telemetry.Mach = tas / MathF.Sqrt(1.4f * 287.05f * tempK);
        Telemetry.AltitudeFt = gearBottom * Units.FtPerM;
        Telemetry.RadarAltitudeFt = MathF.Max(0, gearBottom - ground) * Units.FtPerM;
        Telemetry.VerticalSpeedFpm = Velocity.Y * Units.FpmPerMps;
        Telemetry.HeadingDeg = hdg;
        Telemetry.PitchDeg = MathF.Asin(M.Clamp(fwd.Y, -1, 1)) / M.Deg;
        Telemetry.RollDeg = MathF.Atan2(-right.Y, upB.Y) / M.Deg;
        Telemetry.AlphaDeg = tas > 5 ? MathF.Atan2(-vBody.Y, MathF.Max(-vBody.Z, 0.1f)) / M.Deg : 0;
        Telemetry.GLoad = Vector3.Dot(lastAccel + new Vector3(0, Units.G, 0), upB) / Units.G;
        Telemetry.Thrust = EngineSpool;
        Telemetry.OnGround = wasOnGround;
        int flap = Math.Min(Controls.FlapIndex, Config.FlapCl.Length - 1);
        float stallDeg = (Config.StallAlpha + Config.FlapStallDelta[flap]) / M.Deg;
        Telemetry.Stalling = !wasOnGround && tas > 20 && Telemetry.AlphaDeg > stallDeg - 1;
        Telemetry.Overspeed = Telemetry.IasKt > 350 || Telemetry.IasKt > Config.FlapMaxKt[flap] + 5 ||
                              (Controls.GearDown && Telemetry.IasKt > Config.GearMaxKt + 5);
    }
}
