using System.Numerics;
using Aerolume.Core.Cockpit;
using Aerolume.Core.Sim;
using Aerolume.iOS.Input;
using Aerolume.iOS.Rendering;
using CoreGraphics;
using Foundation;
using Metal;
using MetalKit;
using UIKit;

namespace Aerolume.iOS.UI;

enum InputMode { Tilt, Joystick }

/// <summary>Hosts the Metal view and the flight HUD; routes inputs into the simulation.</summary>
sealed class GameViewController : UIViewController
{
    SimSession sim = new(AircraftDefinition.ById(NSUserDefaults.StandardUserDefaults.StringForKey("aircraft")));
    readonly TiltInput tilt = new();
    MTKView mtkView = null!;
    Renderer renderer = null!;

    InfoBar info = null!;
    VerticalSlider throttle = null!, trim = null!;
    HudButton gearBtn = null!, spoilerBtn = null!, brakeBtn = null!, parkBtn = null!, camBtn = null!, lightsBtn = null!, apBtn = null!, menuBtn = null!, centreBtn = null!;
    StepButton flapsBtn = null!;
    StickView stick = null!;
    AttitudeView attitude = null!;
    UILabel status = null!, toast = null!;
    GlassView crashPanel = null!;
    UILabel crashLabel = null!;

    InputMode inputMode = InputMode.Tilt;
    bool screenshotMode;
    int frame;
    int lastTouchdownCount;
    float toastTimer;

    public override bool PrefersStatusBarHidden() => true;
    public override bool PrefersHomeIndicatorAutoHidden => true;
    public override UIRectEdge PreferredScreenEdgesDeferringSystemGestures => UIRectEdge.All;
    public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations() => UIInterfaceOrientationMask.Landscape;

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        View!.BackgroundColor = UIColor.Black;
        View.MultipleTouchEnabled = true;

        var device = MTLDevice.SystemDefault ?? throw new InvalidOperationException("Metal is not available");
        mtkView = new MTKView(View.Bounds, device)
        {
            AutoresizingMask = UIViewAutoresizing.FlexibleDimensions,
            ColorPixelFormat = MTLPixelFormat.BGRA8Unorm_sRGB,
            DepthStencilPixelFormat = MTLPixelFormat.Depth32Float,
            SampleCount = 4,
            ClearDepth = 0,                    // reverse-Z
            ClearColor = new MTLClearColor(0, 0, 0, 1),
            PreferredFramesPerSecond = 60,
            MultipleTouchEnabled = true,
        };
        View.AddSubview(mtkView);

        ApplyLaunchArguments();
        if (!screenshotMode) sim.ResetOnRunway();

        renderer = new Renderer(mtkView, sim);
        renderer.AfterUpdate = OnFrame;
        HookSim();
        mtkView.Delegate = renderer;
        LoadSavedCockpit();

        BuildHud();
        AddGestures();
        SetInputMode(inputMode);
    }

    public override void ViewDidAppear(bool animated)
    {
        base.ViewDidAppear(animated);
        if (View?.Window?.WindowScene is { } scene) tilt.Orientation = scene.InterfaceOrientation;
        tilt.Calibrate();
    }

    public override void ViewWillTransitionToSize(CGSize toSize, IUIViewControllerTransitionCoordinator coordinator)
    {
        base.ViewWillTransitionToSize(toSize, coordinator);
        coordinator.AnimateAlongsideTransition(_ => { }, _ =>
        {
            if (View?.Window?.WindowScene is { } scene) tilt.Orientation = scene.InterfaceOrientation;
        });
    }

    // ------------------------------------------------------------ launch arguments (CI screenshots)

    void ApplyLaunchArguments()
    {
        var args = NSProcessInfo.ProcessInfo.Arguments;
        string? Arg(string key) { int i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        if (Arg("-aircraft") is { } ac) sim = new SimSession(AircraftDefinition.ById(ac));
        var scenario = Arg("-scenario");
        if (scenario == null) return;
        screenshotMode = true;
        if (scenario == "approach") { sim.ResetOnApproach(Arg("-miles") is { } mi ? float.Parse(mi) : 2.5f); sim.Model.Law = ControlLaw.Assisted; }
        else sim.ResetOnRunway();
        sim.Camera = Arg("-camera") switch { "orbit" => CameraMode.Orbit, "cockpit" => CameraMode.Cockpit, "tower" => CameraMode.Tower, _ => CameraMode.Chase };
        sim.Time = Arg("-time") switch { "dusk" => TimeOfDay.Dusk, "night" => TimeOfDay.Night, _ => TimeOfDay.Day };
        if (Arg("-yaw") is { } y) sim.OrbitYaw = float.Parse(y, System.Globalization.CultureInfo.InvariantCulture);
        if (Arg("-pitch") is { } p) sim.OrbitPitch = float.Parse(p, System.Globalization.CultureInfo.InvariantCulture);
        if (Arg("-dist") is { } d) sim.OrbitDistance = float.Parse(d, System.Globalization.CultureInfo.InvariantCulture);
        if (Arg("-lookyaw") is { } ly) sim.LookYaw = float.Parse(ly, System.Globalization.CultureInfo.InvariantCulture);
        if (Arg("-lookpitch") is { } lp) sim.LookPitch = float.Parse(lp, System.Globalization.CultureInfo.InvariantCulture);
        if (Arg("-route") is { } rt && int.TryParse(rt, out int ri) && ri >= 0 && ri < NavWorld.Routes.Length)
        {
            sim.Fms.Load(NavWorld.Routes[ri].name, new Vector2(sim.Model.Position.X, sim.Model.Position.Z));
            if (scenario == "approach") sim.Fms.DirectTo(sim.Fms.Legs.FindIndex(w => w.Name == "RW36"), new Vector2(sim.Model.Position.X, sim.Model.Position.Z));
            sim.Efis.NdOverlays.Add("WPT");
        }
        if (Arg("-joystick") != null) inputMode = InputMode.Joystick;
    }

    // ------------------------------------------------------------ HUD

    void BuildHud()
    {
        info = new InfoBar("AIRSPEED kts", "GROUND SPD kts", "ALTITUDE ft MSL", "HEADING", "VERT SPEED fpm", "N1", "FLAPS", "G");
        View!.AddSubview(info);

        throttle = new VerticalSlider("THR", centred: false) { Changed = v => { sim.Model.Controls.Throttle = v; sim.Autopilot.ThrustOverride(); } };
        throttle.Format = v => $"{v * 100:0}%";
        trim = new VerticalSlider("TRIM", centred: true) { Changed = v => sim.Model.Controls.Trim = v };
        trim.Format = v => $"{v * 100:+0;-0;0}";

        gearBtn = new HudButton("GEAR") { Tapped = () => { if (!sim.Model.Telemetry.OnGround) sim.Model.Controls.GearDown = !sim.Model.Controls.GearDown; } };
        spoilerBtn = new HudButton("SPOILERS") { Tapped = () => sim.Model.Controls.Spoilers = !sim.Model.Controls.Spoilers };
        flapsBtn = new StepButton("FLAPS") { Stepped = d => sim.Model.Controls.FlapIndex = Math.Clamp(sim.Model.Controls.FlapIndex + d, 0, sim.Model.Config.FlapLabels.Length - 1) };
        brakeBtn = new HudButton("BRAKES") { HoldMode = true, Held = on => sim.Model.Controls.Brakes = on ? 1 : 0 };
        parkBtn = new HudButton("PARK BRK") { Tapped = () => sim.Model.Controls.ParkingBrake = !sim.Model.Controls.ParkingBrake };

        camBtn = new HudButton("CAMERA") { Tapped = CycleCamera };
        lightsBtn = new HudButton("LIGHTS") { Tapped = ShowLightsMenu };
        apBtn = new HudButton("A/P") { Tapped = () => { sim.Autopilot.ToggleCmdA(sim); if (!sim.Autopilot.Engaged) return; ShowToast("CMD A · set modes on the MCP (cockpit view) or HDG/ALT hold"); } };
        menuBtn = new HudButton("MENU") { Tapped = ShowMenu };
        centreBtn = new HudButton("CENTER") { Tapped = () => { tilt.Calibrate(); ShowToast("Tilt centred"); } };

        stick = new StickView();
        attitude = new AttitudeView();
        status = new UILabel { Font = UIFont.SystemFontOfSize(13, UIFontWeight.Heavy), TextAlignment = UITextAlignment.Center, TextColor = UIColor.White };
        status.Layer.CornerRadius = 8; status.Layer.MasksToBounds = true;
        toast = new UILabel { Font = Theme.Value(15), TextAlignment = UITextAlignment.Center, TextColor = UIColor.White, BackgroundColor = UIColor.FromWhiteAlpha(0, 0.55f), Alpha = 0 };
        toast.Layer.CornerRadius = 14; toast.Layer.MasksToBounds = true;

        crashPanel = new GlassView(18) { Hidden = true };
        crashLabel = new UILabel { Lines = 0, TextAlignment = UITextAlignment.Center, TextColor = UIColor.White, Font = UIFont.SystemFontOfSize(17, UIFontWeight.Semibold) };
        var restartRunway = new HudButton("RESTART · RUNWAY") { Tapped = () => { sim.ResetOnRunway(); SyncSliders(); } };
        var restartApproach = new HudButton("RESTART · FINAL") { Tapped = () => { sim.ResetOnApproach(); SyncSliders(); } };
        crashPanel.AddSubview(crashLabel); crashPanel.AddSubview(restartRunway); crashPanel.AddSubview(restartApproach);

        foreach (var v in new UIView[] { throttle, trim, gearBtn, spoilerBtn, flapsBtn, brakeBtn, parkBtn, camBtn, lightsBtn, apBtn, menuBtn, centreBtn, stick, attitude, status, toast, crashPanel })
            View.AddSubview(v);
        if (screenshotMode) throttle.Value = sim.Model.Controls.Throttle;
    }

    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        if (info == null) return;
        var b = View!.Bounds;
        var safe = View.SafeAreaInsets;
        nfloat left = (nfloat)Math.Max(safe.Left, 12) , right = b.Width - (nfloat)Math.Max(safe.Right, 12);
        nfloat bottom = b.Height - (nfloat)Math.Max(safe.Bottom, 8);
        nfloat barH = 48;
        info.Frame = new CGRect(left, bottom - barH, right - left, barH);

        nfloat top = (nfloat)Math.Max(safe.Top, 10) + 4;
        nfloat colBottom = bottom - barH - 10;
        throttle.Frame = new CGRect(left, top + 70, 52, colBottom - top - 70);
        nfloat bx = left + 60, bw = 70, bh = 44, gap = 7;
        var leftCol = new UIView[] { gearBtn, spoilerBtn, flapsBtn, brakeBtn, parkBtn };
        nfloat y = colBottom - leftCol.Length * (bh + gap) + gap;
        foreach (var v in leftCol) { v.Frame = new CGRect(bx, y, bw, v == flapsBtn ? bh : bh); y += bh + gap; }
        trim.Frame = new CGRect(bx + bw + gap, colBottom - 150, 38, 150);

        var rightCol = new UIView[] { menuBtn, camBtn, lightsBtn, apBtn, centreBtn };
        y = top;
        foreach (var v in rightCol) { v.Frame = new CGRect(right - bw, y, bw, 40); y += 40 + gap; }
        nfloat att = 84;
        attitude.Frame = new CGRect(right - att, colBottom - att, att, att);
        nfloat stickSize = 140;
        stick.Frame = new CGRect(right - att - gap * 2 - stickSize, colBottom - stickSize, stickSize, stickSize);
        status.Frame = new CGRect(b.GetMidX() - 110, top, 220, 26);
        toast.Frame = new CGRect(b.GetMidX() - 170, top + 34, 340, 34);
        crashPanel.Frame = new CGRect(b.GetMidX() - 190, b.GetMidY() - 95, 380, 170);
        crashLabel.Frame = new CGRect(16, 14, 348, 70);
        crashPanel.Subviews[2].Frame = new CGRect(20, 100, 160, 52);
        crashPanel.Subviews[3].Frame = new CGRect(200, 100, 160, 52);
    }

    void SyncSliders()
    {
        throttle.Value = sim.Model.Controls.Throttle; throttle.Refresh();
        trim.Value = sim.Model.Controls.Trim; trim.Refresh();
    }

    // ------------------------------------------------------------ per-frame

    void OnFrame(float dt)
    {
        var c = sim.Model.Controls;
        if (!screenshotMode)
        {
            float ip = inputMode == InputMode.Tilt ? tilt.Pitch : stick.Y;
            float ir = inputMode == InputMode.Tilt ? tilt.Roll : stick.X;
            if (sim.Autopilot.Engaged)
            {
                // the autopilot flies; a firm input takes over (like overpowering the column)
                if (MathF.Abs(ip) > 0.6f || MathF.Abs(ir) > 0.6f) sim.Autopilot.Disconnect(sim, "A/P DISCONNECT · pilot input");
            }
            else { c.Pitch = ip; c.Roll = ir; }
        }
        sim.Model.Controls = c;
        if (screenshotMode) ScreenshotAutopilot();

        if (++frame % 3 != 0) return;
        var t = sim.Model.Telemetry;
        info.Set(0, $"{t.IasKt:0}", t.Overspeed ? Theme.Warn : null);
        info.Set(1, $"{t.GroundSpeedKt:0}");
        info.Set(2, $"{Math.Max(0, (int)MathF.Round(t.AltitudeFt / 10) * 10)}");
        info.Set(3, $"{((int)MathF.Round(t.HeadingDeg) + 359) % 360 + 1:000}°");
        info.Set(4, $"{MathF.Round(t.VerticalSpeedFpm / 10) * 10:+0;-0;0}", t.VerticalSpeedFpm < -2000 ? Theme.Caution : null);
        info.Set(5, $"{20 + t.Thrust * 80:0}%");
        info.Set(6, sim.Model.Config.FlapLabels[c.FlapIndex]);
        info.Set(7, $"{t.GLoad:0.0}");
        throttle.Secondary = t.Thrust; throttle.Refresh();

        gearBtn.SetState(c.GearDown ? "DOWN" : "UP", c.GearDown ? Theme.Active : Theme.Dim, c.GearDown);
        spoilerBtn.SetState(c.Spoilers ? "OUT" : "RET", c.Spoilers ? Theme.Caution : Theme.Dim, c.Spoilers);
        flapsBtn.SetValue(sim.Model.Config.FlapLabels[c.FlapIndex]);
        brakeBtn.SetState(c.Brakes > 0 ? "ON" : "", Theme.Caution, c.Brakes > 0);
        parkBtn.SetState(c.ParkingBrake ? "SET" : "OFF", c.ParkingBrake ? Theme.Caution : Theme.Dim, c.ParkingBrake);
        camBtn.SetState(sim.Camera.ToString().ToUpperInvariant());
        lightsBtn.SetState(sim.LandingLights ? "LAND ON" : "LAND OFF", sim.LandingLights ? Theme.Active : Theme.Dim);
        var ap = sim.Autopilot;
        apBtn.SetState(ap.CmdA ? "CMD A" : ap.CmdB ? "CMD B" : "OFF", ap.Engaged ? Theme.Active : Theme.Dim, ap.Engaged);
        if (ap.AtArm && ap.Thrust != ThrustMode.Armed) { throttle.Value = c.Throttle; throttle.Refresh(); }
        centreBtn.Hidden = inputMode != InputMode.Tilt;
        stick.Hidden = inputMode != InputMode.Joystick;

        attitude.PitchDeg = t.PitchDeg; attitude.RollDeg = t.RollDeg; attitude.SetNeedsDisplay();

        string? warn = t.Stalling ? "STALL" : t.Overspeed ? "OVERSPEED" : c.ParkingBrake && c.Throttle > 0.3f ? "PARKING BRAKE SET" : null;
        status.Hidden = warn == null;
        if (warn != null) { status.Text = warn; status.BackgroundColor = (t.Stalling || t.Overspeed ? Theme.Warn : Theme.Caution).ColorWithAlpha(0.85f); }

        if (t.TouchdownCount != lastTouchdownCount && t.LastTouchdownFpm is float td)
        {
            lastTouchdownCount = t.TouchdownCount;
            string rating = -td < 120 ? "Butter!" : -td < 300 ? "Smooth" : -td < 600 ? "Firm" : "Hard";
            ShowToast($"Touchdown {td:0} fpm · {rating}");
        }
        if (toastTimer > 0) { toastTimer -= dt * 3; if (toastTimer <= 0) UIView.Animate(0.3, () => toast.Alpha = 0); }

        crashPanel.Hidden = !t.Crashed;
        if (t.Crashed) crashLabel.Text = $"CRASHED\n{t.CrashReason}";
    }

    /// <summary>Screenshot runs only: holds the approach path so the CI images show a stable aircraft.</summary>
    void ScreenshotAutopilot()
    {
        var m = sim.Model; var t = m.Telemetry; var c = m.Controls;
        if (t.OnGround) { c.Pitch = 0; c.Roll = 0; m.Controls = c; return; }
        c.Pitch = M.Clamp((2.5f - t.PitchDeg) * 0.1f, -0.5f, 0.5f);
        c.Roll = M.Clamp(-t.RollDeg * 0.05f, -0.4f, 0.4f);
        var cfg = sim.Model.Config;
        c.Throttle = M.Clamp(cfg.ApproachThrottle + (cfg.ApproachKt - t.IasKt) * 0.03f, 0.1f, 1);
        m.Controls = c;
    }

    void ShowToast(string text)
    {
        toast.Text = text;
        toastTimer = 4;
        UIView.Animate(0.2, () => toast.Alpha = 1);
    }

    // ------------------------------------------------------------ menus

    void CycleCamera()
    {
        sim.Camera = sim.Camera switch { CameraMode.Chase => CameraMode.Cockpit, CameraMode.Cockpit => CameraMode.Orbit, CameraMode.Orbit => CameraMode.Tower, _ => CameraMode.Chase };
        sim.Zoom = 1; sim.LookYaw = 0; sim.LookPitch = 0;
    }

    void ShowLightsMenu()
    {
        var a = UIAlertController.Create("Lights", null, UIAlertControllerStyle.ActionSheet);
        void Toggle(string name, Func<bool> get, Action<bool> set) =>
            a.AddAction(UIAlertAction.Create($"{(get() ? "✓ " : "   ")}{name}", UIAlertActionStyle.Default, _ => set(!get())));
        Toggle("Landing & taxi", () => sim.LandingLights, v => sim.LandingLights = v);
        Toggle("Navigation", () => sim.NavLights, v => sim.NavLights = v);
        Toggle("Beacon", () => sim.Beacon, v => sim.Beacon = v);
        Toggle("Strobes", () => sim.Strobes, v => sim.Strobes = v);
        a.AddAction(UIAlertAction.Create("Close", UIAlertActionStyle.Cancel, null));
        Present(a, lightsBtn);
    }

    void ShowMenu()
    {
        var a = UIAlertController.Create("Aerolume", $"{sim.Aircraft.DisplayName} · runway 36/18", UIAlertControllerStyle.ActionSheet);
        a.AddAction(UIAlertAction.Create(sim.Fms.HasRoute ? $"Flight plan: {sim.Fms.RouteName} → {sim.Fms.ActiveWaypoint!.Name}" : "Flight plan…", UIAlertActionStyle.Default, _ => ShowFlightPlan()));
        a.AddAction(UIAlertAction.Create("Restart on runway 36", UIAlertActionStyle.Default, _ => { sim.ResetOnRunway(); SyncSliders(); }));
        a.AddAction(UIAlertAction.Create("Restart on 4 nm final", UIAlertActionStyle.Default, _ => { sim.ResetOnApproach(); SyncSliders(); }));
        foreach (var tod in new[] { TimeOfDay.Day, TimeOfDay.Dusk, TimeOfDay.Night })
            a.AddAction(UIAlertAction.Create($"{(sim.Time == tod ? "✓ " : "   ")}Time: {tod}", UIAlertActionStyle.Default, _ => sim.Time = tod));
        a.AddAction(UIAlertAction.Create($"Controls: {(inputMode == InputMode.Tilt ? "Tilt → switch to joystick" : "Joystick → switch to tilt")}", UIAlertActionStyle.Default,
            _ => SetInputMode(inputMode == InputMode.Tilt ? InputMode.Joystick : InputMode.Tilt)));
        a.AddAction(UIAlertAction.Create($"Flight assist: {(sim.Model.Law == ControlLaw.Direct ? "Off (direct)" : "On (attitude hold)")}", UIAlertActionStyle.Default,
            _ => sim.Model.Law = sim.Model.Law == ControlLaw.Direct ? ControlLaw.Assisted : ControlLaw.Direct));
        a.AddAction(UIAlertAction.Create($"Invert pitch: {(tilt.InvertPitch ? "On" : "Off")}", UIAlertActionStyle.Default, _ => tilt.InvertPitch = !tilt.InvertPitch));
        a.AddAction(UIAlertAction.Create($"Tilt sensitivity: {tilt.Sensitivity:0.0}×", UIAlertActionStyle.Default,
            _ => tilt.Sensitivity = tilt.Sensitivity >= 1.6f ? 0.6f : tilt.Sensitivity + 0.2f));
        foreach (var def in AircraftDefinition.All)
            a.AddAction(UIAlertAction.Create($"{(sim.Aircraft == def ? "✓ " : "   ")}Aircraft: {def.DisplayName}", UIAlertActionStyle.Default, _ => SwitchAircraft(def)));
        a.AddAction(UIAlertAction.Create(renderer.Cockpit != null ? $"Replace imported cockpit ({renderer.Cockpit.Triangles / 1000}k tris)" : "Import cockpit (.zip / .glb from Files)",
            UIAlertActionStyle.Default, _ => PickCockpit()));
        if (renderer.Cockpit != null)
            a.AddAction(UIAlertAction.Create("Remove imported cockpit", UIAlertActionStyle.Destructive, _ =>
            {
                renderer.SetCockpit(null);
                try { Directory.Delete(ImportedContent.CockpitDir, true); } catch { }
            }));
        a.AddAction(UIAlertAction.Create("Close", UIAlertActionStyle.Cancel, null));
        Present(a, menuBtn);
    }

    /// <summary>FMS route selection and DIRECT TO; the route shows on the ND and LNAV (MCP) flies it.</summary>
    void ShowFlightPlan()
    {
        var pos = new Vector2(sim.Model.Position.X, sim.Model.Position.Z);
        var a = UIAlertController.Create("Flight plan",
            sim.Fms.HasRoute ? $"{sim.Fms.RouteName}\nActive: {sim.Fms.ActiveWaypoint!.Name}, {sim.Fms.DistanceToActiveNm(pos):0.0} NM\nPress LNAV on the MCP to fly it."
                             : "Pick a route. It appears on the navigation display; press LNAV on the MCP to fly it.",
            UIAlertControllerStyle.ActionSheet);
        foreach (var (name, legs) in NavWorld.Routes)
            a.AddAction(UIAlertAction.Create($"{(sim.Fms.RouteName == name ? "✓ " : "")}{name}  ({string.Join(" ", legs)})", UIAlertActionStyle.Default, _ =>
            {
                sim.Fms.Load(name, pos);
                ShowToast($"Route loaded · next {sim.Fms.ActiveWaypoint?.Name}");
            }));
        if (sim.Fms.Legs.Count > 0)
            a.AddAction(UIAlertAction.Create("Direct to…", UIAlertActionStyle.Default, _ =>
            {
                var d = UIAlertController.Create("Direct to", null, UIAlertControllerStyle.ActionSheet);
                for (int i = 0; i < sim.Fms.Legs.Count; i++)
                {
                    int idx = i; var w = sim.Fms.Legs[i];
                    d.AddAction(UIAlertAction.Create($"{(idx == sim.Fms.Active ? "→ " : "")}{w.Name}  {Vector2.Distance(pos, w.Pos) / NavWorld.Nm:0.0} NM", UIAlertActionStyle.Default,
                        _ => sim.Fms.DirectTo(idx, new Vector2(sim.Model.Position.X, sim.Model.Position.Z))));
                }
                d.AddAction(UIAlertAction.Create("Cancel", UIAlertActionStyle.Cancel, null));
                Present(d, menuBtn);
            }));
        if (sim.Fms.Legs.Count > 0)
            a.AddAction(UIAlertAction.Create("Clear route", UIAlertActionStyle.Destructive, _ => sim.Fms.Clear()));
        a.AddAction(UIAlertAction.Create("Close", UIAlertActionStyle.Cancel, null));
        Present(a, menuBtn);
    }

    void Present(UIAlertController a, UIView anchor)
    {
        if (a.PopoverPresentationController is { } pop) { pop.SourceView = anchor; pop.SourceRect = anchor.Bounds; }
        renderer.Paused = true;
        PresentViewController(a, true, null);
        // Resume when dismissed: alert actions all dismiss; poll lightly from the frame callback.
        NSTimer.CreateRepeatingScheduledTimer(0.25, timer =>
        {
            if (PresentedViewController == null) { renderer.Paused = false; timer.Invalidate(); }
        });
    }

    void SetInputMode(InputMode mode)
    {
        inputMode = mode;
        if (mode == InputMode.Tilt && tilt.Available && !screenshotMode) { tilt.Start(); tilt.Calibrate(); }
        else tilt.Stop();
    }

    // ------------------------------------------------------------ aircraft and imported content

    void SwitchAircraft(AircraftDefinition def)
    {
        if (def == sim.Aircraft) return;
        NSUserDefaults.StandardUserDefaults.SetString(def.Id, "aircraft");
        var cockpitModel = renderer.Cockpit;
        var time = sim.Time;
        sim = new SimSession(def) { Time = time };
        sim.ResetOnRunway();
        renderer = new Renderer(mtkView, sim) { AfterUpdate = OnFrame };
        HookSim();
        renderer.SetCockpit(cockpitModel);
        mtkView.Delegate = renderer;
        SyncSliders();
        ShowToast($"{def.DisplayName} ready on runway 36");
    }

    void LoadSavedCockpit()
    {
        string? dropped = null;
        try { dropped = ImportedContent.ImportDroppedCockpit(); }
        catch (Exception e) { ShowToast("Cockpit import failed: " + e.Message); }
        var path = dropped ?? ImportedContent.ExistingCockpit;
        if (path == null) return;
        LoadCockpitAsync(path, announce: dropped != null);
    }

    void LoadCockpitAsync(string path, bool announce)
    {
        var dev = renderer.Device; var q = renderer.Queue;
        if (announce) ShowToast("Loading cockpit…");
        Task.Run(() =>
        {
            try
            {
                var eye = sim.Aircraft.CockpitModelEye;
                var model = GpuModel.Load(dev, q, path, eye, msg => InvokeOnMainThread(() => ShowToast(msg)));
                InvokeOnMainThread(() =>
                {
                    renderer.SetCockpit(model);
                    if (announce) { ShowToast($"Cockpit loaded · {model.Triangles / 1000}k triangles"); sim.Camera = CameraMode.Cockpit; }
                });
            }
            catch (Exception e)
            {
                InvokeOnMainThread(() => ShowToast("Cockpit import failed: " + e.Message));
            }
        });
    }

    void PickCockpit()
    {
        var types = new[] { UniformTypeIdentifiers.UTTypes.Zip, UniformTypeIdentifiers.UTTypes.Folder,
                            UniformTypeIdentifiers.UTType.CreateFromExtension("glb")!, UniformTypeIdentifiers.UTType.CreateFromExtension("gltf")! };
        var picker = new UIDocumentPickerViewController(types, asCopy: false) { AllowsMultipleSelection = false };
        picker.DidPickDocumentAtUrls += (_, e) =>
        {
            var url = e.Urls.FirstOrDefault();
            if (url == null) return;
            ShowToast("Importing…");
            Task.Run(() =>
            {
                string? path = null; string? error = null;
                try { path = ImportedContent.ImportCockpit(url); } catch (Exception ex) { error = ex.Message; }
                InvokeOnMainThread(() =>
                {
                    if (path != null) LoadCockpitAsync(path, announce: true);
                    else ShowToast(error ?? "No .gltf or .glb found in that file");
                });
            });
        };
        PresentViewController(picker, true, null);
    }

    // ------------------------------------------------------------ camera gestures

    void AddGestures()
    {
        var pan = new UIPanGestureRecognizer(g =>
        {
            if (g.State == UIGestureRecognizerState.Began)
            {
                dragControl = null; dragAccum = 0;
                var hit = PickControl(g.LocationInView(mtkView));
                if (hit is { } h && h.control.Kind is ControlKind.Knob or ControlKind.Drag or ControlKind.Lever) dragControl = h.control;
            }
            var d = g.TranslationInView(mtkView);
            g.SetTranslation(CGPoint.Empty, mtkView);
            if (dragControl is { } dc)
            {
                // knobs turn with horizontal drags; levers and wheels move with vertical drags (up = forward / more)
                float along = dc.Kind == ControlKind.Knob ? (float)d.X : -(float)d.Y;
                if (dc.Id == "mcp.vsWheel") along = (float)d.Y;          // V/S wheel: rolling it down (toward DN) descends
                dragAccum += along;
                int steps = (int)(dragAccum / 14);
                if (steps != 0)
                {
                    dragAccum -= steps * 14;
                    if (dc.Id == "mcp.vsWheel") steps = -steps;
                    var fb = PanelControls.Operate(sim, dc, steps);
                    ShowControlFeedback(fb);
                }
                if (g.State is UIGestureRecognizerState.Ended or UIGestureRecognizerState.Cancelled) dragControl = null;
                return;
            }
            if (sim.Camera == CameraMode.Orbit)
            {
                sim.OrbitYaw -= (float)d.X * 0.008f;
                sim.OrbitPitch = M.Clamp(sim.OrbitPitch + (float)d.Y * 0.006f, -0.1f, 1.45f);
            }
            else if (sim.Camera == CameraMode.Cockpit)
            {
                sim.LookYaw = M.Clamp(sim.LookYaw - (float)d.X * 0.006f, -2.6f, 2.6f);
                sim.LookPitch = M.Clamp(sim.LookPitch - (float)d.Y * 0.005f, -1.25f, 0.9f);
            }
        });
        var pinch = new UIPinchGestureRecognizer(g =>
        {
            float s = (float)g.Scale;
            g.Scale = 1;
            if (sim.Camera == CameraMode.Orbit) sim.OrbitDistance = M.Clamp(sim.OrbitDistance / s, 22, 500);
            else sim.Zoom = M.Clamp(sim.Zoom * s, 0.6f, 8);
        });
        var doubleTap = new UITapGestureRecognizer(() => { sim.LookYaw = 0; sim.LookPitch = 0; sim.Zoom = 1; }) { NumberOfTapsRequired = 2 };
        var tap = new UITapGestureRecognizer(g =>
        {
            var hit = PickControl(g.LocationInView(mtkView));
            if (hit is not { } h) return;
            ShowControlFeedback(PanelControls.Tap(sim, h.control, h.local));
        });
        tap.RequireGestureRecognizerToFail(doubleTap);
        mtkView.AddGestureRecognizer(pan);
        mtkView.AddGestureRecognizer(pinch);
        mtkView.AddGestureRecognizer(doubleTap);
        mtkView.AddGestureRecognizer(tap);
    }

    // ------------------------------------------------------------ clickable cockpit

    PanelControl? dragControl;
    float dragAccum;
    readonly UIImpactFeedbackGenerator haptic = new(UIImpactFeedbackStyle.Light);

    void HookSim()
    {
        sim.Autopilot.Announce += msg => { if (!string.IsNullOrEmpty(msg)) ShowToast(msg); };
        sim.Fms.Announce += msg => ShowToast(msg);
    }

    /// <summary>The imported-cockpit control under a screen point, if any (cockpit camera only).</summary>
    (PanelControl control, Vector2 local)? PickControl(CGPoint p)
    {
        var model = renderer.Cockpit;
        if (sim.Camera != CameraMode.Cockpit || model?.Picker == null) return null;
        var size = mtkView.Bounds.Size;
        if (size.Width < 1 || size.Height < 1) return null;
        float nx = (float)(p.X / size.Width) * 2 - 1, ny = 1 - (float)(p.Y / size.Height) * 2;
        Vector3 Unproject(float depth)
        {
            var v = Vector4.Transform(new Vector4(nx, ny, depth, 1), renderer.LastInvViewProj);
            return new Vector3(v.X, v.Y, v.Z) / v.W;
        }
        var a = Unproject(1f);          // near plane (reverse-Z)
        var b = Unproject(0.05f);       // a few metres out
        if (!Matrix4x4.Invert(renderer.LastCockpitModel, out var inv)) return null;
        var oa = Vector3.Transform(a, inv); var ob = Vector3.Transform(b, inv);
        // 3 model units = 0.3 m: a knob standing proud of its panel still finds the panel texture behind it
        return model.Picker.FindControl(oa, ob - oa, i => model.Meshes[i].ImageName, 3f);
    }

    void ShowControlFeedback(ControlFeedback fb)
    {
        haptic.ImpactOccurred();
        ShowToast(fb.Simulated ? fb.Text : $"{fb.Text}  ·  not simulated yet");
    }
}
