using System.Numerics;
using Aerolume.Core.World;

namespace Aerolume.Core.Sim;

public enum CameraMode { Chase, Cockpit, Orbit, Tower }
public enum TimeOfDay { Day, Dusk, Night }

public struct Lighting
{
    public Vector3 SunDir;          // toward the sun (or moon)
    public Vector3 SunColor;
    public float SunIntensity;
    public Vector3 SkyAmbient, GroundAmbient;
    public Vector3 Horizon, Zenith;
    public float FogDensity, Exposure, Night;
}

public struct SpotLight
{
    public Vector3 Position, Direction, Color;
    public float Range, CosInner, CosOuter;
}

/// <summary>Everything the renderer and HUD need: the aircraft, cameras, lights and time of day.</summary>
public sealed class SimSession
{
    public readonly FlightModel Model = new();
    public CameraMode Camera = CameraMode.Chase;
    public TimeOfDay Time = TimeOfDay.Day;
    public bool LandingLights = true, NavLights = true, Strobes = true, Beacon = true, LogoLights = true;
    public double Clock;

    // Camera state
    public float OrbitYaw = 2.4f, OrbitPitch = 0.22f, OrbitDistance = 62;
    public float LookYaw, LookPitch;          // cockpit head movement
    public float Zoom = 1;                    // tower / cockpit field-of-view factor
    Vector3 chasePos, chaseVel;
    bool chaseInit;

    public readonly IReadOnlyList<Lamp> AirportLamps = Airport.Lamps();

    public void ResetOnRunway()
    {
        Model.PlaceOnGround(0, Airport.SouthThresholdZ - 45, 0);
        chaseInit = false;
    }

    public void ResetOnApproach(float miles = 4)
    {
        float d = miles * 1852;
        Model.Controls = new ControlInputs { GearDown = true, FlapIndex = 4, Throttle = 0.45f };
        Model.PlaceInAir(new Vector3(0, d * MathF.Tan(3 * M.Deg) + 15, Airport.SouthThresholdZ + d), 0, 142, 2.5f, -3, 0.45f);
        chaseInit = false;
    }

    public void Update(float dt)
    {
        Model.Step(dt);
        Clock += dt;
        UpdateChase(dt);
    }

    // ------------------------------------------------------------ cameras

    public Matrix4x4 AircraftMatrix => Matrix4x4.CreateFromQuaternion(Model.Orientation) * Matrix4x4.CreateTranslation(Model.Position);

    void UpdateChase(float dt)
    {
        var fwd = Model.Orientation.Forward();
        var flat = new Vector3(fwd.X, 0, fwd.Z);
        flat = flat.LengthSquared() > 1e-4f ? Vector3.Normalize(flat) : -Vector3.UnitZ;
        var desired = Model.Position - flat * 52 + new Vector3(0, 12 - fwd.Y * 18, 0);
        if (!chaseInit) { chasePos = desired; chaseVel = Vector3.Zero; chaseInit = true; }
        const float k = 5.5f;
        float h = MathF.Min(dt, 1f / 30);
        var accel = (desired - chasePos) * k * k - chaseVel * 2 * k;
        chaseVel += accel * h;
        chasePos += chaseVel * h;
        float ground = Terrain.SurfaceHeight(chasePos.X, chasePos.Z) + 2;
        if (chasePos.Y < ground) chasePos.Y = ground;
    }

    public (Vector3 eye, Vector3 target, Vector3 up, float fovDeg, bool interior) CameraPose()
    {
        var pos = Model.Position;
        var q = Model.Orientation;
        switch (Camera)
        {
            case CameraMode.Cockpit:
            {
                var look = Quaternion.CreateFromAxisAngle(Vector3.UnitY, LookYaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, LookPitch - 0.09f);
                var eye = pos + q.ToWorld(new Vector3(-0.55f, 1.0f, -16.2f));
                var dir = q.ToWorld(Vector3.Transform(-Vector3.UnitZ, look));
                return (eye, eye + dir, q.Up(), 72 / Zoom, true);
            }
            case CameraMode.Orbit:
            {
                var d = new Vector3(MathF.Sin(OrbitYaw) * MathF.Cos(OrbitPitch), MathF.Sin(OrbitPitch), MathF.Cos(OrbitYaw) * MathF.Cos(OrbitPitch));
                var eye = pos + d * OrbitDistance;
                eye.Y = MathF.Max(eye.Y, Terrain.SurfaceHeight(eye.X, eye.Z) + 1.5f);
                return (eye, pos, Vector3.UnitY, 55, false);
            }
            case CameraMode.Tower:
            {
                var eye = Airport.TowerPosition + new Vector3(0, 3, 0);
                float dist = Vector3.Distance(eye, pos);
                float fov = M.Clamp(2 * MathF.Atan(50 / MathF.Max(dist, 1)) / M.Deg * 1.4f, 1.2f, 60) / Zoom;
                return (eye, pos, Vector3.UnitY, fov, false);
            }
            default:
            {
                var fwd = q.Forward();
                return (chaseInit ? chasePos : pos + new Vector3(0, 12, 52), pos + fwd * 14 + new Vector3(0, 2, 0), Vector3.UnitY, 60, false);
            }
        }
    }

    // ------------------------------------------------------------ lighting

    public Lighting CurrentLighting()
    {
        Vector3 Dir(float azDeg, float elDeg)
        {
            float az = azDeg * M.Deg, el = elDeg * M.Deg;
            return Vector3.Normalize(new Vector3(MathF.Cos(el) * MathF.Sin(az), MathF.Sin(el), -MathF.Cos(el) * MathF.Cos(az)));
        }
        return Time switch
        {
            TimeOfDay.Dusk => new Lighting
            {
                SunDir = Dir(262, 5), SunColor = new(1.0f, 0.55f, 0.28f), SunIntensity = 1.6f,
                SkyAmbient = new(0.20f, 0.20f, 0.30f), GroundAmbient = new(0.10f, 0.07f, 0.06f),
                Horizon = new(0.95f, 0.55f, 0.35f), Zenith = new(0.14f, 0.20f, 0.42f),
                FogDensity = 0.000055f, Exposure = 1.25f, Night = 0.55f,
            },
            TimeOfDay.Night => new Lighting
            {
                SunDir = Dir(140, 38), SunColor = new(0.55f, 0.65f, 0.95f), SunIntensity = 0.07f,
                SkyAmbient = new(0.025f, 0.03f, 0.055f), GroundAmbient = new(0.008f, 0.008f, 0.012f),
                Horizon = new(0.035f, 0.045f, 0.08f), Zenith = new(0.005f, 0.008f, 0.02f),
                FogDensity = 0.00004f, Exposure = 1.6f, Night = 1,
            },
            _ => new Lighting
            {
                SunDir = Dir(215, 47), SunColor = new(1.0f, 0.95f, 0.86f), SunIntensity = 2.9f,
                SkyAmbient = new(0.42f, 0.50f, 0.65f), GroundAmbient = new(0.20f, 0.19f, 0.15f),
                Horizon = new(0.72f, 0.82f, 0.92f), Zenith = new(0.18f, 0.40f, 0.78f),
                FogDensity = 0.000045f, Exposure = 0.95f, Night = 0,
            },
        };
    }

    /// <summary>Real light sources that illuminate surfaces (max 8): landing lights first, then apron floods at night.</summary>
    public List<SpotLight> SpotLights(Vector3 camera)
    {
        var list = new List<SpotLight>(8);
        var q = Model.Orientation;
        if (LandingLights)
            foreach (float side in new[] { -1f, 1f })
                list.Add(new SpotLight
                {
                    Position = Model.Position + q.ToWorld(new Vector3(side * 4.0f, -1.6f, -6.5f)),
                    Direction = q.ToWorld(Vector3.Normalize(new Vector3(side * 0.02f, -0.075f, -1))),
                    Color = new Vector3(1.0f, 0.96f, 0.88f) * 32, Range = 900,
                    CosInner = MathF.Cos(7 * M.Deg), CosOuter = MathF.Cos(20 * M.Deg),
                });
        if (LandingLights && Model.Telemetry.OnGround)
            list.Add(new SpotLight   // nose-gear taxi light
            {
                Position = Model.Position + q.ToWorld(new Vector3(0, -2.2f, -12.6f)),
                Direction = q.ToWorld(Vector3.Normalize(new Vector3(0, -0.16f, -1))),
                Color = new Vector3(1.0f, 0.95f, 0.85f) * 14, Range = 260,
                CosInner = MathF.Cos(14 * M.Deg), CosOuter = MathF.Cos(34 * M.Deg),
            });
        if (Time != TimeOfDay.Day)
            foreach (var f in Airport.Floodlights().OrderBy(f => Vector3.DistanceSquared(f.pos, camera)))
            {
                if (list.Count >= 8) break;
                list.Add(new SpotLight { Position = f.pos, Direction = f.dir, Color = f.color * 9, Range = 220, CosInner = MathF.Cos(35 * M.Deg), CosOuter = MathF.Cos(62 * M.Deg) });
            }
        return list;
    }

    /// <summary>Aircraft position lights plus animated airport lamps (PAPI colours from the aircraft's glide angle).</summary>
    public void DynamicLamps(List<Lamp> output)
    {
        output.Clear();
        var q = Model.Orientation; var p = Model.Position;
        Vector3 W(Vector3 local) => p + q.ToWorld(local);
        if (NavLights)
        {
            output.Add(new Lamp(W(new(-17.2f, 0.05f, 3.6f)), Airport.Red, 0.55f, LampKind.Obstruction));
            output.Add(new Lamp(W(new(17.2f, 0.05f, 3.6f)), Airport.Green, 0.55f, LampKind.Obstruction));
            output.Add(new Lamp(W(new(0, 1.2f, 22.6f)), new Vector4(1, 1, 1, 1), 0.5f, LampKind.Obstruction));
        }
        double t = Clock;
        if (Beacon && (t % 1.2) < 0.12)
        {
            output.Add(new Lamp(W(new(0, 2.1f, 1.5f)), Airport.Red, 0.9f, LampKind.Obstruction));
            output.Add(new Lamp(W(new(0, -2.15f, 2.5f)), Airport.Red, 0.9f, LampKind.Obstruction));
        }
        double ph = t % 1.3;
        if (Strobes && !Model.Telemetry.OnGround || Strobes && Model.Controls.Throttle > 0.5f)
            if (ph < 0.05 || (ph > 0.14 && ph < 0.19))
            {
                output.Add(new Lamp(W(new(-17.25f, 0.05f, 4.1f)), new Vector4(1, 1, 1, 1), 1.8f, LampKind.Obstruction));
                output.Add(new Lamp(W(new(17.25f, 0.05f, 4.1f)), new Vector4(1, 1, 1, 1), 1.8f, LampKind.Obstruction));
            }
        if (LandingLights)
            foreach (float side in new[] { -1f, 1f })
                output.Add(new Lamp(W(new(side * 4.0f, -1.6f, -6.5f)), new Vector4(1, 0.97f, 0.9f, 1), 1.4f, LampKind.Flood));
        // PAPI: each box shows white above its transition angle, red below.
        float[] transition = { 3.5f, 3.17f, 2.83f, 2.5f };   // outermost (far left) to innermost
        int idx = 0;
        foreach (var lamp in AirportLamps)
        {
            if (lamp.Kind != LampKind.PapiWhite) continue;
            var d = p - lamp.Position;
            float angle = MathF.Atan2(d.Y, MathF.Max(new Vector2(d.X, d.Z).Length(), 1)) / M.Deg;
            bool white = angle > transition[idx++ % 4];
            output.Add(lamp with { Color = white ? Airport.White : Airport.Red });
        }
    }
}
