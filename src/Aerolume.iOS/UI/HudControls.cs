using CoreGraphics;
using Foundation;
using UIKit;

namespace Aerolume.iOS.UI;

static class Theme
{
    public static readonly UIColor Accent = UIColor.FromRGB(0x3D, 0xD6, 0xF5);
    public static readonly UIColor Active = UIColor.FromRGB(0x4C, 0xF0, 0x9A);
    public static readonly UIColor Warn = UIColor.FromRGB(0xFF, 0x4D, 0x4D);
    public static readonly UIColor Caution = UIColor.FromRGB(0xFF, 0xB2, 0x3E);
    public static readonly UIColor Dim = UIColor.FromWhiteAlpha(1, 0.55f);
    public static UIFont Value(nfloat size) => UIFont.MonospacedDigitSystemFontOfSize(size, UIFontWeight.Semibold);
    public static UIFont Caption => UIFont.SystemFontOfSize(9.5f, UIFontWeight.Bold);
    public static UIFont Button => UIFont.SystemFontOfSize(11.5f, UIFontWeight.Heavy);
}

/// <summary>Rounded translucent panel.</summary>
class GlassView : UIView
{
    public GlassView(nfloat radius)
    {
        var blur = new UIVisualEffectView(UIBlurEffect.FromStyle(UIBlurEffectStyle.SystemUltraThinMaterialDark))
        {
            AutoresizingMask = UIViewAutoresizing.FlexibleDimensions,
        };
        AddSubview(blur);
        Layer.CornerRadius = radius;
        Layer.MasksToBounds = true;
        Layer.BorderWidth = 0.5f;
        Layer.BorderColor = UIColor.FromWhiteAlpha(1, 0.18f).CGColor;
        BackgroundColor = UIColor.FromWhiteAlpha(0, 0.18f);
    }
    public override void LayoutSubviews() { base.LayoutSubviews(); Subviews[0].Frame = Bounds; }
}

/// <summary>Bottom information strip: value on top, caption underneath.</summary>
sealed class InfoBar : GlassView
{
    readonly List<(UILabel value, UILabel caption)> cells = new();
    public InfoBar(params string[] captions) : base(12)
    {
        foreach (var c in captions)
        {
            var v = new UILabel { Font = Theme.Value(17), TextColor = UIColor.White, TextAlignment = UITextAlignment.Center, Text = "—" };
            var cap = new UILabel { Font = Theme.Caption, TextColor = Theme.Dim, TextAlignment = UITextAlignment.Center, Text = c };
            AddSubview(v); AddSubview(cap);
            cells.Add((v, cap));
        }
    }
    public void Set(int i, string value, UIColor? color = null)
    {
        cells[i].value.Text = value;
        cells[i].value.TextColor = color ?? UIColor.White;
    }
    public override void LayoutSubviews()
    {
        base.LayoutSubviews();
        nfloat w = Bounds.Width / cells.Count;
        for (int i = 0; i < cells.Count; i++)
        {
            cells[i].value.Frame = new CGRect(i * w, 3, w, Bounds.Height * 0.58f);
            cells[i].caption.Frame = new CGRect(i * w, Bounds.Height * 0.58f, w, Bounds.Height * 0.36f);
        }
    }
}

/// <summary>Square HUD button with a title and a state line. Supports tap or press-and-hold.</summary>
sealed class HudButton : GlassView
{
    readonly UILabel title, state;
    public Action? Tapped;
    public Action<bool>? Held;          // press / release (hold buttons)
    public bool HoldMode;
    bool pressed;

    public HudButton(string titleText) : base(11)
    {
        title = new UILabel { Text = titleText, Font = Theme.Button, TextColor = UIColor.White, TextAlignment = UITextAlignment.Center };
        state = new UILabel { Font = Theme.Value(11), TextColor = Theme.Dim, TextAlignment = UITextAlignment.Center };
        AddSubview(title); AddSubview(state);
        MultipleTouchEnabled = false;
    }

    public void SetState(string text, UIColor? color = null, bool highlighted = false)
    {
        state.Text = text;
        state.TextColor = color ?? Theme.Dim;
        Layer.BorderColor = (highlighted ? Theme.Accent : UIColor.FromWhiteAlpha(1, 0.18f)).CGColor;
        Layer.BorderWidth = highlighted ? 1.5f : 0.5f;
    }

    public override void LayoutSubviews()
    {
        base.LayoutSubviews();
        bool hasState = !string.IsNullOrEmpty(state.Text);
        title.Frame = new CGRect(2, hasState ? Bounds.Height * 0.16f : 0, Bounds.Width - 4, hasState ? Bounds.Height * 0.4f : Bounds.Height);
        state.Frame = new CGRect(2, Bounds.Height * 0.54f, Bounds.Width - 4, Bounds.Height * 0.34f);
    }

    public override void TouchesBegan(NSSet touches, UIEvent? evt)
    {
        pressed = true; Alpha = 0.7f;
        if (HoldMode) Held?.Invoke(true);
    }
    public override void TouchesEnded(NSSet touches, UIEvent? evt)
    {
        Alpha = 1;
        if (HoldMode) Held?.Invoke(false);
        else if (pressed) Tapped?.Invoke();
        pressed = false;
    }
    public override void TouchesCancelled(NSSet touches, UIEvent? evt)
    {
        Alpha = 1; pressed = false;
        if (HoldMode) Held?.Invoke(false);
    }
}

/// <summary>Vertical drag control (throttle, trim). Value 0…1, or −1…1 when centred.</summary>
sealed class VerticalSlider : GlassView
{
    readonly UIView fill = new() { BackgroundColor = Theme.Accent.ColorWithAlpha(0.28f) };
    readonly UIView handle = new() { BackgroundColor = UIColor.White };
    readonly UILabel valueLabel = new() { Font = Theme.Value(13), TextColor = UIColor.White, TextAlignment = UITextAlignment.Center };
    readonly UILabel caption = new() { Font = Theme.Caption, TextColor = Theme.Dim, TextAlignment = UITextAlignment.Center };
    readonly bool centred;
    public float Value;               // 0…1 or −1…1
    public float Secondary;           // e.g. actual engine spool, drawn as the fill
    public Action<float>? Changed;
    public Func<float, string> Format = v => $"{v * 100:0}%";

    public VerticalSlider(string captionText, bool centred) : base(14)
    {
        this.centred = centred;
        caption.Text = captionText;
        handle.Layer.CornerRadius = 6;
        AddSubview(fill); AddSubview(handle); AddSubview(valueLabel); AddSubview(caption);
    }

    public void Refresh()
    {
        nfloat h = Bounds.Height, top = 24, bottom = 22, track = h - top - bottom - 20;
        float norm = centred ? (Value + 1) / 2 : Value;
        nfloat y = top + (1 - norm) * track;
        handle.Frame = new CGRect(6, y, Bounds.Width - 12, 20);
        float sec = centred ? Value : Secondary;
        if (centred)
        {
            nfloat mid = top + track / 2 + 10;
            nfloat hy = y + 10;
            fill.Frame = new CGRect(0, (nfloat)Math.Min(mid, hy), Bounds.Width, (nfloat)Math.Abs(hy - mid));
        }
        else fill.Frame = new CGRect(0, h - sec * h, Bounds.Width, sec * h);
        valueLabel.Text = Format(Value);
        valueLabel.Frame = new CGRect(0, 4, Bounds.Width, 18);
        caption.Frame = new CGRect(0, h - 18, Bounds.Width, 14);
    }

    public override void LayoutSubviews() { base.LayoutSubviews(); Refresh(); }

    void Track(NSSet touches)
    {
        if (touches.AnyObject is not UITouch t) return;
        var p = t.LocationInView(this);
        nfloat h = Bounds.Height, top = 24, bottom = 22, track = h - top - bottom - 20;
        float norm = (float)Math.Clamp(1 - (p.Y - top - 10) / track, 0, 1);
        Value = centred ? norm * 2 - 1 : norm;
        if (centred && Math.Abs(Value) < 0.04f) Value = 0;
        Changed?.Invoke(Value);
        Refresh();
    }
    public override void TouchesBegan(NSSet touches, UIEvent? evt) => Track(touches);
    public override void TouchesMoved(NSSet touches, UIEvent? evt) => Track(touches);
}

/// <summary>Two-half button: top half increments, bottom half decrements (flaps).</summary>
sealed class StepButton : GlassView
{
    readonly UILabel title, value, up, down;
    public Action<int>? Stepped;
    public StepButton(string titleText) : base(11)
    {
        title = new UILabel { Text = titleText, Font = Theme.Button, TextColor = UIColor.White, TextAlignment = UITextAlignment.Center };
        value = new UILabel { Font = Theme.Value(13), TextColor = Theme.Accent, TextAlignment = UITextAlignment.Center };
        up = new UILabel { Text = "▲", Font = UIFont.SystemFontOfSize(9), TextColor = Theme.Dim, TextAlignment = UITextAlignment.Center };
        down = new UILabel { Text = "▼", Font = UIFont.SystemFontOfSize(9), TextColor = Theme.Dim, TextAlignment = UITextAlignment.Center };
        AddSubview(title); AddSubview(value); AddSubview(up); AddSubview(down);
    }
    public void SetValue(string v) => value.Text = v;
    public override void LayoutSubviews()
    {
        base.LayoutSubviews();
        nfloat h = Bounds.Height, w = Bounds.Width;
        up.Frame = new CGRect(0, 2, w, 12);
        title.Frame = new CGRect(0, h * 0.22f, w, h * 0.28f);
        value.Frame = new CGRect(0, h * 0.48f, w, h * 0.3f);
        down.Frame = new CGRect(0, h - 14, w, 12);
    }
    public override void TouchesEnded(NSSet touches, UIEvent? evt)
    {
        if (touches.AnyObject is not UITouch t) return;
        Stepped?.Invoke(t.LocationInView(this).Y < Bounds.Height / 2 ? -1 : 1);   // top = flaps up (−1)
    }
}

/// <summary>Virtual joystick: drag the knob; release returns to centre.</summary>
sealed class StickView : UIView
{
    readonly UIView ring = new(), knob = new();
    public float X, Y;     // −1…1, Y positive = pull (stick toward bottom)
    public StickView()
    {
        ring.BackgroundColor = UIColor.FromWhiteAlpha(0, 0.28f);
        ring.Layer.BorderColor = UIColor.FromWhiteAlpha(1, 0.35f).CGColor; ring.Layer.BorderWidth = 1;
        knob.BackgroundColor = UIColor.FromWhiteAlpha(1, 0.85f);
        AddSubview(ring); AddSubview(knob);
    }
    public override void LayoutSubviews()
    {
        ring.Frame = Bounds; ring.Layer.CornerRadius = Bounds.Width / 2;
        Place();
    }
    void Place()
    {
        nfloat r = Bounds.Width / 2, k = r * 0.55f;
        var c = new CGPoint(r + X * r * 0.75f, r + Y * r * 0.75f);
        knob.Frame = new CGRect(c.X - k / 2, c.Y - k / 2, k, k);
        knob.Layer.CornerRadius = k / 2;
    }
    void Track(NSSet touches)
    {
        if (touches.AnyObject is not UITouch t) return;
        var p = t.LocationInView(this);
        nfloat r = Bounds.Width / 2;
        float dx = (float)((p.X - r) / (r * 0.75f)), dy = (float)((p.Y - r) / (r * 0.75f));
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len > 1) { dx /= len; dy /= len; }
        X = dx; Y = dy; Place();
    }
    public override void TouchesBegan(NSSet touches, UIEvent? evt) => Track(touches);
    public override void TouchesMoved(NSSet touches, UIEvent? evt) => Track(touches);
    public override void TouchesEnded(NSSet touches, UIEvent? evt) { X = 0; Y = 0; Place(); }
    public override void TouchesCancelled(NSSet touches, UIEvent? evt) { X = 0; Y = 0; Place(); }
}

/// <summary>Small round attitude indicator drawn with Core Graphics.</summary>
sealed class AttitudeView : UIView
{
    public float PitchDeg, RollDeg;
    public AttitudeView() { BackgroundColor = UIColor.Clear; Opaque = false; }
    public override void Draw(CGRect rect)
    {
        var ctx = UIGraphics.GetCurrentContext();   // owned by UIKit, not disposed here
        nfloat r = (nfloat)Math.Min(rect.Width, rect.Height) / 2 - 1;
        var c = new CGPoint(rect.GetMidX(), rect.GetMidY());
        ctx.SaveState();
        ctx.AddEllipseInRect(new CGRect(c.X - r, c.Y - r, 2 * r, 2 * r));
        ctx.Clip();
        ctx.TranslateCTM(c.X, c.Y);
        ctx.RotateCTM(-RollDeg * MathF.PI / 180);
        nfloat px = r / 25;
        ctx.TranslateCTM(0, PitchDeg * px);
        ctx.SetFillColor(UIColor.FromRGB(0x2C, 0x7F, 0xD8).CGColor); ctx.FillRect(new CGRect(-3 * r, -3 * r, 6 * r, 3 * r));
        ctx.SetFillColor(UIColor.FromRGB(0x7A, 0x52, 0x2E).CGColor); ctx.FillRect(new CGRect(-3 * r, 0, 6 * r, 3 * r));
        ctx.SetStrokeColor(UIColor.White.CGColor); ctx.SetLineWidth(1.2f);
        ctx.MoveTo(-3 * r, 0); ctx.AddLineToPoint(3 * r, 0); ctx.StrokePath();
        for (int d = -20; d <= 20; d += 5)
        {
            if (d == 0) continue;
            nfloat y = -d * px, w = d % 10 == 0 ? r * 0.45f : r * 0.2f;
            ctx.MoveTo(-w / 2, y); ctx.AddLineToPoint(w / 2, y); ctx.StrokePath();
        }
        ctx.RestoreState();
        ctx.SetStrokeColor(UIColor.FromRGB(0xFF, 0xD3, 0x3D).CGColor); ctx.SetLineWidth(3);
        ctx.MoveTo(c.X - r * 0.55f, c.Y); ctx.AddLineToPoint(c.X - r * 0.18f, c.Y); ctx.AddLineToPoint(c.X - r * 0.1f, c.Y + r * 0.08f);
        ctx.MoveTo(c.X + r * 0.55f, c.Y); ctx.AddLineToPoint(c.X + r * 0.18f, c.Y); ctx.AddLineToPoint(c.X + r * 0.1f, c.Y + r * 0.08f);
        ctx.StrokePath();
        ctx.SetStrokeColor(UIColor.FromWhiteAlpha(1, 0.6f).CGColor); ctx.SetLineWidth(1.5f);
        ctx.StrokeEllipseInRect(new CGRect(c.X - r, c.Y - r, 2 * r, 2 * r));
    }
}
