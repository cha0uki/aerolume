// Aerolume - OpenGC compatibility layer
// Copyright (C) 2026 Aerolume contributors
// SPDX-License-Identifier: GPL-3.0-or-later
//
// A small C# re-implementation of the parts of OpenGL immediate mode, the OpenGC font manager,
// circle evaluator and xpcockpit dataref API that the xpopengc Boeing 737 gauges use, so those
// gauges (GPL, (C) Damion Shelton, Reto Stockli and contributors) can be ported nearly line by line.
// Geometry is emitted as coloured triangles in gauge millimetres; the platform layer rasterises them.

using System.Globalization;
using System.Numerics;
using System.Text;

namespace Aerolume.Core.Avionics.OpenGC;

public sealed class OrderedPair
{
    public float x, y;
    public OrderedPair() { }
    public OrderedPair(float x, float y) { this.x = x; this.y = y; }
}

public readonly record struct Rgb(byte R, byte G, byte B);

// ------------------------------------------------------------------ datarefs

/// <summary>Pointer-like float dataref (scalar or array). <c>.V</c> is element 0, the indexer reads others.</summary>
public sealed class FltPtr
{
    float[] a = Array.Empty<float>();
    readonly FltPtr? parent;                     // element views (link_dataref_flt_arr with an index) share the parent's array
    public readonly int Off;
    public float[] A { get => parent != null ? parent.A : a; set { if (parent != null) parent.A = value; else a = value; } }
    public FltPtr(int n) { a = new float[Math.Max(n, 1)]; Array.Fill(a, DataRefs.FLT_MISS); }
    public FltPtr(FltPtr whole, int off) { parent = whole; Off = off; }
    public float V { get => this[0]; set => this[0] = value; }
    public float this[int i] { get => (uint)(i + Off) < A.Length ? A[i + Off] : DataRefs.FLT_MISS; set { if ((uint)(i + Off) < A.Length) A[i + Off] = value; } }
}

public sealed class IntP
{
    int[] a = Array.Empty<int>();
    readonly IntP? parent;
    public readonly int Off;
    public int[] A { get => parent != null ? parent.A : a; set { if (parent != null) parent.A = value; else a = value; } }
    public IntP(int n) { a = new int[Math.Max(n, 1)]; Array.Fill(a, DataRefs.INT_MISS); }
    public IntP(IntP whole, int off) { parent = whole; Off = off; }
    public int V { get => this[0]; set => this[0] = value; }
    public int this[int i] { get => (uint)(i + Off) < A.Length ? A[i + Off] : DataRefs.INT_MISS; set { if ((uint)(i + Off) < A.Length) A[i + Off] = value; } }
}

public sealed class BytePtr
{
    public byte[] A;
    public BytePtr(int n) { A = new byte[Math.Max(n, 1)]; }
    public byte V { get => A[0]; set => A[0] = value; }
    public byte this[int i] { get => (uint)i < A.Length ? A[i] : (byte)0; set { if ((uint)i < A.Length) A[i] = value; } }
    /// <summary>C string semantics: bytes up to the first NUL.</summary>
    public override string ToString()
    {
        int n = Array.IndexOf(A, (byte)0); if (n < 0) n = A.Length;
        return System.Text.Encoding.Latin1.GetString(A, 0, n);
    }
}

/// <summary>Global dataref store shared by gauges (written by the simulation bridge each frame).</summary>
public static class DataRefs
{
    public const int INT_MISS = -2_000_000_000;
    public const float FLT_MISS = -2_000_000_000.0f;
    static readonly Dictionary<string, object> map = new();

    static T Get<T>(string name, Func<T> make) where T : class
    {
        if (map.TryGetValue(name, out var o) && o is T t) return t;
        var n = make(); map[name] = n; return n;
    }

    public static FltPtr link_dataref_flt(string name, int precision) => Get(name, () => new FltPtr(1));
    /// <summary>Whole array (index &lt; 0) or a pointer to one element (index ≥ 0), like xpopengc.</summary>
    public static FltPtr link_dataref_flt_arr(string name, int n, int index, int precision)
    {
        var whole = Get(name, () => new FltPtr(n));
        if (whole.A.Length < n) { var a = new float[n]; Array.Fill(a, FLT_MISS); Array.Copy(whole.A, a, whole.A.Length); whole.A = a; }
        return index < 0 ? whole : Get(name + "#" + index, () => new FltPtr(whole, index));
    }
    public static IntP link_dataref_int(string name) => Get(name, () => new IntP(1));
    public static IntP link_dataref_int_arr(string name, int n, int index)
    {
        var whole = Get(name, () => new IntP(n));
        if (whole.A.Length < n) { var a = new int[n]; Array.Fill(a, INT_MISS); Array.Copy(whole.A, a, whole.A.Length); whole.A = a; }
        return index < 0 ? whole : Get(name + "#" + index, () => new IntP(whole, index));
    }
    public static BytePtr link_dataref_byte_arr(string name, int n, int index) => Get(name, () => new BytePtr(n));
    public static FltPtr link_dataref_dbl(string name, int precision) => link_dataref_flt(name, precision);

    public static void SetF(string name, float v) => link_dataref_flt(name, 0).V = v;
    public static void SetFArr(string name, int i, float v, int n = 16) => link_dataref_flt_arr(name, n, -1, 0)[i] = v;
    public static void SetI(string name, int v) => link_dataref_int(name).V = v;
    public static void SetIArr(string name, int i, int v, int n = 8) => link_dataref_int_arr(name, n, -1)[i] = v;
    public static void Clear() => map.Clear();
}

// ------------------------------------------------------------------ C strings

/// <summary>Mutable C-style char buffer: indexable, NUL-terminated, converts to/from string.</summary>
public sealed class CStr
{
    char[] buf;
    public CStr(int size = 64) { buf = new char[Math.Max(size, 1)]; }
    public CStr(string s) { buf = new char[Math.Max(s.Length + 1, 64)]; Set(s); }
    void Set(string s)
    {
        if (s.Length + 1 > buf.Length) buf = new char[s.Length + 16];
        Array.Clear(buf);
        s.CopyTo(0, buf, 0, s.Length);
    }
    public char this[int i]
    {
        get => (uint)i < buf.Length ? buf[i] : '\0';
        set { if ((uint)i >= buf.Length) Array.Resize(ref buf, i + 16); buf[i] = value; }
    }
    public int Length { get { int n = Array.IndexOf(buf, '\0'); return n < 0 ? buf.Length : n; } }
    public void Clear() => Array.Clear(buf);
    public override string ToString() => new string(buf, 0, Length);
    public static implicit operator string(CStr c) => c.ToString();
    public static implicit operator CStr(string s) => new(s);
}

// ------------------------------------------------------------------ C runtime helpers

public static class CMath
{
    public const float M_PI = MathF.PI;
    public static float sin(float x) => MathF.Sin(x);
    public static float cos(float x) => MathF.Cos(x);
    public static float tan(float x) => MathF.Tan(x);
    public static float asin(float x) => MathF.Asin(x);
    public static float acos(float x) => MathF.Acos(x);
    public static float atan(float x) => MathF.Atan(x);
    public static float atan2(float y, float x) => MathF.Atan2(y, x);
    public static float sqrt(float x) => MathF.Sqrt(x);
    public static float pow(float x, float y) => MathF.Pow(x, y);
    public static float fabs(float x) => MathF.Abs(x);
    public static float fabsf(float x) => MathF.Abs(x);
    public static float fmod(float x, float y) => x % y;
    public static float floor(float x) => MathF.Floor(x);
    public static float ceil(float x) => MathF.Ceiling(x);
    public static float round(float x) => MathF.Round(x, MidpointRounding.AwayFromZero);
    public static float roundf(float x) => round(x);
    public static int lroundf(float x) => (int)round(x);
    public static float fmin(float a, float b) => MathF.Min(a, b);
    public static float fmax(float a, float b) => MathF.Max(a, b);
    public static float fminf(float a, float b) => MathF.Min(a, b);
    public static float fmaxf(float a, float b) => MathF.Max(a, b);
    public static float remainder(float x, float y) => MathF.IEEERemainder(x, y);
    public static float truncf(float x) => MathF.Truncate(x);
    public static float trunc(float x) => MathF.Truncate(x);
    public static float exp(float x) => MathF.Exp(x);
    public static float log(float x) => MathF.Log(x);
    public static float log10(float x) => MathF.Log10(x);
    public static int abs(int x) => Math.Abs(x);
    public static float abs(float x) => MathF.Abs(x);
    public static float min(float a, float b) => MathF.Min(a, b);
    public static float max(float a, float b) => MathF.Max(a, b);
    public static int min(int a, int b) => Math.Min(a, b);
    public static int max(int a, int b) => Math.Max(a, b);
    public static int lround(float x) => (int)round(x);
    public static int strlen(CStr s) => s.Length;
    public static int strlen(string s) => s.Length;
    public static int atoi(string s) => int.TryParse(s.Trim(), out var v) ? v : 0;
    static string CS(object? o) => (o?.ToString() ?? "").TrimEnd('\0');
    public static int strcmp(object? a, object? b) => Math.Sign(string.CompareOrdinal(CS(a), CS(b)));
    public static int strncmp(object? a, object? b, int n)
    {
        string x = CS(a), y = CS(b);
        return Math.Sign(string.CompareOrdinal(x.Length > n ? x[..n] : x, y.Length > n ? y[..n] : y));
    }

    /// <summary>
    /// xpopengc's lonlat2gnomonic (spherical earth, Zibo simplification cos_c = 1): metres east and
    /// "minus north" of (lon0, lat0). Computed in double precision.
    /// </summary>
    /// <summary>xpopengc's line/circle intersection (circle of radius R at the origin); returns 0, 1 or 2.</summary>
    public static int calcLineCircleIntersect(float x1, float y1, float x2, float y2, float R, out float ix1, out float iy1, out float ix2, out float iy2)
    {
        ix1 = iy1 = ix2 = iy2 = 0;
        float dx = x2 - x1, dy = y2 - y1;
        float a = dx * dx + dy * dy, b = 2 * (x1 * dx + y1 * dy), c = x1 * x1 + y1 * y1 - R * R;
        float D = b * b - 4 * a * c;
        if (D < 0 || a == 0) return 0;
        float sq = MathF.Sqrt(D), t1 = (-b + sq) / (2 * a), t2 = (-b - sq) / (2 * a);
        ix1 = x1 + t1 * dx; iy1 = y1 + t1 * dy; ix2 = x1 + t2 * dx; iy2 = y1 + t2 * dy;
        return D > 0 ? 2 : 1;
    }

    public static void lonlat2gnomonic(float lon, float lat, out float x, out float y, float lon0, float lat0)
    {
        const double a = 6378137.0, dtor = 0.0174533;
        x = (float)(a * Math.Cos(lat * dtor) * Math.Sin((lon - lon0) * dtor));
        y = (float)(-a * (Math.Cos(lat0 * dtor) * Math.Sin(lat * dtor) - Math.Sin(lat0 * dtor) * Math.Cos(lat * dtor) * Math.Cos((lon - lon0) * dtor)));
    }
    public static float atof(string s) => float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    public static void printf(string fmt, params object[] args) { }

    /// <summary>C printf-style formatting for the subset used by the gauges (%d %i %u %f %.Nf %s %c %x %%, widths, 0 and - flags).</summary>
    public static string sprintf(string fmt, params object[] args)
    {
        var sb = new StringBuilder();
        int ai = 0;
        for (int i = 0; i < fmt.Length; i++)
        {
            char c = fmt[i];
            if (c != '%') { sb.Append(c); continue; }
            if (i + 1 < fmt.Length && fmt[i + 1] == '%') { sb.Append('%'); i++; continue; }
            int j = i + 1;
            bool left = false, zero = false, plus = false, space = false;
            for (; j < fmt.Length && "-0+ #".IndexOf(fmt[j]) >= 0; j++)
            {
                if (fmt[j] == '-') left = true; else if (fmt[j] == '0') zero = true; else if (fmt[j] == '+') plus = true; else if (fmt[j] == ' ') space = true;
            }
            int width = 0; while (j < fmt.Length && char.IsDigit(fmt[j])) width = width * 10 + (fmt[j++] - '0');
            int prec = -1;
            if (j < fmt.Length && fmt[j] == '.') { j++; prec = 0; while (j < fmt.Length && char.IsDigit(fmt[j])) prec = prec * 10 + (fmt[j++] - '0'); }
            while (j < fmt.Length && "lhLqjzt".IndexOf(fmt[j]) >= 0) j++;
            if (j >= fmt.Length) break;
            char conv = fmt[j];
            object arg = ai < args.Length ? args[ai++] : 0;
            string s;
            var inv = CultureInfo.InvariantCulture;
            switch (conv)
            {
                case 'd': case 'i': case 'u':
                    s = Convert.ToInt64(arg, inv).ToString(inv); break;
                case 'f': case 'F':
                    s = Convert.ToDouble(arg, inv).ToString("F" + (prec < 0 ? 6 : prec), inv); break;
                case 'e': case 'E':
                    s = Convert.ToDouble(arg, inv).ToString((conv == 'e' ? "e" : "E") + (prec < 0 ? 6 : prec), inv); break;
                case 'g': case 'G':
                    s = Convert.ToDouble(arg, inv).ToString("G" + (prec < 0 ? 6 : Math.Max(prec, 1)), inv); break;
                case 'x': s = Convert.ToInt64(arg, inv).ToString("x", inv); break;
                case 'X': s = Convert.ToInt64(arg, inv).ToString("X", inv); break;
                case 'c': s = arg is char ch ? ch.ToString() : ((char)Convert.ToInt32(arg, inv)).ToString(); break;
                case 's': s = arg?.ToString() ?? ""; if (prec >= 0 && s.Length > prec) s = s[..prec]; break;
                default: s = ""; break;
            }
            if ("diufFeEgG".IndexOf(conv) >= 0 && !s.StartsWith('-')) { if (plus) s = "+" + s; else if (space) s = " " + s; }
            if (s.Length < width)
            {
                if (left) s = s.PadRight(width);
                else if (zero && "diufFeEgGxX".IndexOf(conv) >= 0)
                {
                    bool neg = s.StartsWith('-') || s.StartsWith('+');
                    s = neg ? s[0] + s[1..].PadLeft(width - 1, '0') : s.PadLeft(width, '0');
                }
                else s = s.PadLeft(width);
            }
            sb.Append(s);
            i = j;
        }
        return sb.ToString();
    }
}

// ------------------------------------------------------------------ canvas (the immediate-mode backend)

/// <summary>Collects coloured triangles in gauge millimetres (origin bottom-left, y up).</summary>
public sealed class Canvas
{
    public readonly List<Vector2> Positions = new();
    public readonly List<Vector4> Colors = new();
    /// <summary>Display background (dark navy of the real glass displays, sRGB).</summary>
    public static readonly Vector4 Background = new(6 / 255f, 16 / 255f, 27 / 255f, 1);
    public float Width, Height;                     // gauge size (mm)
    public float MmPerLinePixel = 0.22f;            // converts glLineWidth (pixels) to millimetres

    internal Matrix3x2 Matrix = Matrix3x2.Identity;
    internal readonly Stack<Matrix3x2> Stack = new();
    internal Vector4 Color = Vector4.One;
    internal float LineWidthPx = 1;
    internal bool FillPolygons = true;
    internal Vector4 Clip;                           // xmin, ymin, xmax, ymax (gauge mm)
    internal int Mode = -1;
    internal readonly List<Vector2> Verts = new();

    public void Begin(float width, float height)
    {
        Positions.Clear(); Colors.Clear(); Stack.Clear();
        Width = width; Height = height;
        Matrix = Matrix3x2.Identity; Color = Vector4.One; LineWidthPx = 1; FillPolygons = true;
        Clip = new Vector4(0, 0, width, height);
    }

    internal void SetComponentFrame(float x, float y, float w, float h)
    {
        Stack.Clear();
        Matrix = Matrix3x2.CreateTranslation(x, y);
        Clip = new Vector4(MathF.Max(x, 0), MathF.Max(y, 0), MathF.Min(x + w, Width), MathF.Min(y + h, Height));
    }

    internal void ResetFrame() { Stack.Clear(); Matrix = Matrix3x2.Identity; Clip = new Vector4(0, 0, Width, Height); }

    // --- primitive emission (already in gauge space)

    readonly List<Vector2> clipA = new(), clipB = new();

    internal void Triangle(Vector2 a, Vector2 b, Vector2 c)
    {
        var ci = Clip;
        if (MathF.Min(a.X, MathF.Min(b.X, c.X)) >= ci.X && MathF.Max(a.X, MathF.Max(b.X, c.X)) <= ci.Z &&
            MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) >= ci.Y && MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) <= ci.W)
        { Emit(a, b, c); return; }
        clipA.Clear(); clipA.Add(a); clipA.Add(b); clipA.Add(c);
        ClipEdge(clipA, clipB, p => p.X - ci.X); ClipEdge(clipB, clipA, p => ci.Z - p.X);
        ClipEdge(clipA, clipB, p => p.Y - ci.Y); ClipEdge(clipB, clipA, p => ci.W - p.Y);
        for (int i = 1; i + 1 < clipA.Count; i++) Emit(clipA[0], clipA[i], clipA[i + 1]);
    }

    static void ClipEdge(List<Vector2> input, List<Vector2> output, Func<Vector2, float> dist)
    {
        output.Clear();
        for (int i = 0; i < input.Count; i++)
        {
            var p = input[i]; var q = input[(i + 1) % input.Count];
            float dp = dist(p), dq = dist(q);
            if (dp >= 0) output.Add(p);
            if ((dp >= 0) != (dq >= 0)) output.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
        }
    }

    void Emit(Vector2 a, Vector2 b, Vector2 c)
    {
        Positions.Add(a); Positions.Add(b); Positions.Add(c);
        Colors.Add(Color); Colors.Add(Color); Colors.Add(Color);
    }

    internal void Line(Vector2 a, Vector2 b, float widthMm)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1e-5f) return;
        var n = new Vector2(-d.Y, d.X) / len * (widthMm * 0.5f);
        var e = d / len * (widthMm * 0.35f);   // small overlap so strips join cleanly
        Vector2 a0 = a - e, b0 = b + e;
        Triangle(a0 + n, a0 - n, b0 - n);
        Triangle(a0 + n, b0 - n, b0 + n);
    }

    internal float LineWidthMm => MathF.Max(LineWidthPx * MmPerLinePixel, 0.12f);
    internal Vector2 Xf(float x, float y) => Vector2.Transform(new Vector2(x, y), Matrix);

    internal void Flush()
    {
        var v = Verts;
        int n = v.Count;
        float w = LineWidthMm;
        bool outline = !FillPolygons;
        switch (Mode)
        {
            case GL.GL_POINTS:
                foreach (var p in v) { var r = new Vector2(w * 0.6f, 0); var u = new Vector2(0, w * 0.6f); Triangle(p - r - u, p + r - u, p + r + u); Triangle(p - r - u, p + r + u, p - r + u); }
                break;
            case GL.GL_LINES:
                for (int i = 0; i + 1 < n; i += 2) Line(v[i], v[i + 1], w);
                break;
            case GL.GL_LINE_STRIP:
                for (int i = 0; i + 1 < n; i++) Line(v[i], v[i + 1], w);
                break;
            case GL.GL_LINE_LOOP:
                for (int i = 0; i < n && n > 1; i++) Line(v[i], v[(i + 1) % n], w);
                break;
            case GL.GL_POLYGON:
            case GL.GL_TRIANGLE_FAN:
                if (outline) { for (int i = 0; i < n && n > 1; i++) Line(v[i], v[(i + 1) % n], w); }
                else for (int i = 1; i + 1 < n; i++) Triangle(v[0], v[i], v[i + 1]);
                break;
            case GL.GL_TRIANGLES:
                for (int i = 0; i + 2 < n; i += 3)
                    if (outline) { Line(v[i], v[i + 1], w); Line(v[i + 1], v[i + 2], w); Line(v[i + 2], v[i], w); }
                    else Triangle(v[i], v[i + 1], v[i + 2]);
                break;
            case GL.GL_TRIANGLE_STRIP:
                for (int i = 0; i + 2 < n; i++) Triangle(v[i], v[i + 1], v[i + 2]);
                break;
            case GL.GL_QUADS:
                for (int i = 0; i + 3 < n; i += 4)
                    if (outline) { Line(v[i], v[i + 1], w); Line(v[i + 1], v[i + 2], w); Line(v[i + 2], v[i + 3], w); Line(v[i + 3], v[i], w); }
                    else { Triangle(v[i], v[i + 1], v[i + 2]); Triangle(v[i], v[i + 2], v[i + 3]); }
                break;
            case GL.GL_QUAD_STRIP:
                for (int i = 0; i + 3 < n; i += 2) { Triangle(v[i], v[i + 1], v[i + 3]); Triangle(v[i], v[i + 3], v[i + 2]); }
                break;
        }
        v.Clear();
    }
}

/// <summary>The OpenGL immediate-mode subset used by the gauges, drawing into <see cref="Current"/>.</summary>
public static class GL
{
    [ThreadStatic] static Canvas? current;
    public static Canvas Current { get => current ?? throw new InvalidOperationException("No canvas"); set => current = value; }

    public const int GL_POINTS = 0, GL_LINES = 1, GL_LINE_LOOP = 2, GL_LINE_STRIP = 3, GL_TRIANGLES = 4, GL_TRIANGLE_STRIP = 5,
        GL_TRIANGLE_FAN = 6, GL_QUADS = 7, GL_QUAD_STRIP = 8, GL_POLYGON = 9;
    public const int GL_MODELVIEW = 100, GL_PROJECTION = 101, GL_FRONT = 102, GL_BACK = 103, GL_FRONT_AND_BACK = 104,
        GL_FILL = 105, GL_LINE = 106, GL_POINT = 107, GL_LINE_STIPPLE = 108, GL_LINE_SMOOTH = 109, GL_BLEND = 110,
        GL_POLYGON_SMOOTH = 111, GL_CLIP_PLANE0 = 112, GL_CLIP_PLANE1 = 113, GL_CLIP_PLANE2 = 114, GL_CLIP_PLANE3 = 115,
        GL_TEXTURE_2D = 116, GL_DEPTH_TEST = 117, GL_SRC_ALPHA = 118, GL_ONE_MINUS_SRC_ALPHA = 119, GL_POLYGON_STIPPLE = 120,
        GL_POINT_SMOOTH = 121, GL_SCISSOR_TEST = 122;

    public static readonly Rgb COLOR_BLACK = new(0, 0, 0), COLOR_BLUE = new(0, 0, 255), COLOR_GREEN = new(0, 255, 0),
        COLOR_RED = new(255, 0, 0), COLOR_CYAN = new(0, 255, 255), COLOR_MAGENTA = new(255, 0, 255), COLOR_YELLOW = new(255, 255, 0),
        COLOR_WHITE = new(255, 255, 255), COLOR_ORANGE = new(255, 165, 0), COLOR_ORANGERED = new(255, 100, 0),
        COLOR_GROUND = new(179, 99, 19), COLOR_SKY = new(0, 139, 212), COLOR_VIOLET = new(255, 0, 200),
        COLOR_LIGHTBLUE = new(0, 189, 231), COLOR_DARKBLUE = new(0, 100, 200), COLOR_GRAYBLUE = new(116, 109, 106)   /* tape grey, as on the real display */,
        COLOR_GRAY15 = new(25, 25, 25), COLOR_GRAY25 = new(64, 64, 64), COLOR_GRAY35 = new(90, 90, 90), COLOR_GRAY40 = new(100, 100, 100),
        COLOR_GRAY50 = new(128, 128, 128), COLOR_GRAY75 = new(192, 192, 192), COLOR_DARKVIOLETT = new(30, 14, 34);

    public static void glBegin(int mode) { var c = Current; if (c.Mode >= 0) c.Flush(); c.Mode = mode; c.Verts.Clear(); }
    public static void glEnd() { var c = Current; c.Flush(); c.Mode = -1; }
    public static void glVertex2f(float x, float y) => Current.Verts.Add(Current.Xf(x, y));
    public static void glVertex2d(float x, float y) => glVertex2f(x, y);
    public static void glVertex3f(float x, float y, float z) => glVertex2f(x, y);
    public static void glVertex2i(int x, int y) => glVertex2f(x, y);
    public static void glColor3ub(Rgb c) => Current.Color = new Vector4(c.R / 255f, c.G / 255f, c.B / 255f, 1);
    public static void glColor3ub(int r, int g, int b) => Current.Color = new Vector4(r / 255f, g / 255f, b / 255f, 1);
    public static void glColor4ub(int r, int g, int b, int a) => Current.Color = new Vector4(r / 255f, g / 255f, b / 255f, a / 255f);
    public static void glColor3f(float r, float g, float b) => Current.Color = new Vector4(r, g, b, 1);
    public static void glColor4f(float r, float g, float b, float a) => Current.Color = new Vector4(r, g, b, a);
    public static void glLineWidth(float w) => Current.LineWidthPx = w;
    public static void glPointSize(float s) { }
    public static void glPushMatrix() => Current.Stack.Push(Current.Matrix);
    public static void glPopMatrix() { var c = Current; if (c.Stack.Count > 0) c.Matrix = c.Stack.Pop(); }
    public static void glTranslatef(float x, float y, float z) { var c = Current; c.Matrix = Matrix3x2.CreateTranslation(x, y) * c.Matrix; }
    public static void glTranslated(float x, float y, float z) => glTranslatef(x, y, z);
    public static void glRotatef(float deg, float x, float y, float z)
    {
        var c = Current;
        float s = z < 0 ? -1 : 1;
        c.Matrix = Matrix3x2.CreateRotation(s * deg * MathF.PI / 180f) * c.Matrix;
    }
    public static void glScalef(float x, float y, float z) { var c = Current; c.Matrix = Matrix3x2.CreateScale(x, y) * c.Matrix; }
    public static void glScaled(float x, float y, float z) => glScalef(x, y, z);
    public static void glPolygonMode(int face, int mode) => Current.FillPolygons = mode != GL_LINE;
    public static void glMatrixMode(int mode) { }
    public static void glLoadIdentity() { }
    public static void glEnable(int cap) { }
    public static void glDisable(int cap) { }
    public static void glLineStipple(int factor, int pattern) { }
    public static void glBlendFunc(int a, int b) { }
    public static void glHint(int a, int b) { }
    public static void glFlush() { }
    public static void glRectd(float x1, float y1, float x2, float y2)
    {
        var c = Current;
        Vector2 a = c.Xf(x1, y1), b = c.Xf(x2, y1), d = c.Xf(x2, y2), e = c.Xf(x1, y2);
        if (c.FillPolygons) { c.Triangle(a, b, d); c.Triangle(a, d, e); }
        else { float w = c.LineWidthMm; c.Line(a, b, w); c.Line(b, d, w); c.Line(d, e, w); c.Line(e, a, w); }
    }
    public static void glRectf(float x1, float y1, float x2, float y2) => glRectd(x1, y1, x2, y2);
}

// ------------------------------------------------------------------ fonts

/// <summary>Stroke font replacing OpenGC's FreeType fonts. Print(x, y) uses the text baseline, like FTGL.</summary>
public sealed class FontManager
{
    readonly Dictionary<int, Vector2> sizes = new();
    public int LoadDefaultFont() => 0;
    public int LoadFont(string name) => name.Contains("MCDU", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    public void SetSize(int font, float x, float y) => sizes[font] = new Vector2(x, y);
    public void SetSmooth(int font, bool smooth) { }
    public void SetOutline(int font, bool outline) { }
    public void SetSpacing(int font, float spacing) { }

    public void Print(float x, float y, string text, int font)
    {
        var size = sizes.TryGetValue(font, out var s) ? s : new Vector2(4, 4);
        StrokeFont.Draw(GL.Current, x, y, text, size.X, size.Y);
    }
}

public static class StrokeFont
{
    // Glyphs on a 4 × 6 grid (baseline y = 0, cap height y = 6). Strokes separated by '|'.
    static readonly Dictionary<char, string> glyphs = new()
    {
        ['0'] = "1.2,0 2.8,0 3.6,0.4 4,1.2 4,4.8 3.6,5.6 2.8,6 1.2,6 0.4,5.6 0,4.8 0,1.2 0.4,0.4 1.2,0",
        ['1'] = "0.8,4.8 2,6 2,0|0.8,0 3.2,0",
        ['2'] = "0,5 1,6 3,6 4,5 4,3.8 0,0 4,0",
        ['3'] = "0,5 1,6 3,6 4,5 4,4 3,3.2 1.4,3.2|3,3.2 4,2.3 4,1 3,0 1,0 0,1",
        ['4'] = "3,0 3,6 0,1.8 4,1.8",
        ['5'] = "4,6 0.3,6 0,3.3 3,3.6 4,2.6 4,1 3,0 1,0 0,1",
        ['6'] = "3.8,5.4 3,6 1,6 0,5 0,1 1,0 3,0 4,1 4,2.4 3,3.4 1,3.4 0,2.4",
        ['7'] = "0,6 4,6 1.3,0",
        ['8'] = "1,3.2 0,4.2 0,5 1,6 3,6 4,5 4,4.2 3,3.2 1,3.2 0,2.2 0,1 1,0 3,0 4,1 4,2.2 3,3.2",
        ['9'] = "0.2,0.6 1,0 3,0 4,1 4,5 3,6 1,6 0,5 0,3.6 1,2.6 3,2.6 4,3.6",
        ['A'] = "0,0 0,4 2,6 4,4 4,0|0,2.6 4,2.6",
        ['B'] = "0,0 0,6 3,6 4,5 4,4 3,3.2 0,3.2|3,3.2 4,2.3 4,1 3,0 0,0",
        ['C'] = "4,5 3,6 1,6 0,5 0,1 1,0 3,0 4,1",
        ['D'] = "0,0 0,6 2.6,6 4,4.6 4,1.4 2.6,0 0,0",
        ['E'] = "4,0 0,0 0,6 4,6|0,3.2 3,3.2",
        ['F'] = "0,0 0,6 4,6|0,3.2 3,3.2",
        ['G'] = "4,5 3,6 1,6 0,5 0,1 1,0 3,0 4,1 4,2.8 2.2,2.8",
        ['H'] = "0,0 0,6|4,0 4,6|0,3.2 4,3.2",
        ['I'] = "1,0 3,0|2,0 2,6|1,6 3,6",
        ['J'] = "4,6 4,1 3,0 1,0 0,1",
        ['K'] = "0,0 0,6|4,6 0,2|1.3,3.3 4,0",
        ['L'] = "0,6 0,0 4,0",
        ['M'] = "0,0 0,6 2,3 4,6 4,0",
        ['N'] = "0,0 0,6 4,0 4,6",
        ['O'] = "1.2,0 2.8,0 3.6,0.4 4,1.2 4,4.8 3.6,5.6 2.8,6 1.2,6 0.4,5.6 0,4.8 0,1.2 0.4,0.4 1.2,0",
        ['P'] = "0,0 0,6 3,6 4,5 4,4 3,3 0,3",
        ['Q'] = "1,0 3,0 4,1 4,5 3,6 1,6 0,5 0,1 1,0|2.4,1.6 4,-0.2",
        ['R'] = "0,0 0,6 3,6 4,5 4,4 3,3 0,3|2,3 4,0",
        ['S'] = "4,5 3,6 1,6 0,5 0,4 1,3.2 3,3.2 4,2.4 4,1 3,0 1,0 0,1",
        ['T'] = "0,6 4,6|2,6 2,0",
        ['U'] = "0,6 0,1 1,0 3,0 4,1 4,6",
        ['V'] = "0,6 2,0 4,6",
        ['W'] = "0,6 0.8,0 2,3.6 3.2,0 4,6",
        ['X'] = "0,0 4,6|0,6 4,0",
        ['Y'] = "0,6 2,3 4,6|2,3 2,0",
        ['Z'] = "0,6 4,6 0,0 4,0",
        ['.'] = "1.7,0 2.3,0 2.3,0.6 1.7,0.6 1.7,0",
        [','] = "2.2,0.6 1.6,-0.8",
        ['-'] = "0.8,3 3.2,3",
        ['+'] = "0.6,3 3.4,3|2,1.6 2,4.4",
        ['/'] = "0.4,0 3.6,6",
        ['\\'] = "0.4,6 3.6,0",
        [':'] = "2,0.6 2,1.2|2,3.8 2,4.4",
        [';'] = "2,3.8 2,4.4|2.2,1.2 1.6,-0.6",
        ['°'] = "1.2,5.4 1.8,6 2.4,5.4 1.8,4.8 1.2,5.4",
        ['('] = "2.8,6.6 1.6,5 1.6,1 2.8,-0.6",
        [')'] = "1.2,6.6 2.4,5 2.4,1 1.2,-0.6",
        ['['] = "3,6.6 1.6,6.6 1.6,-0.6 3,-0.6",
        [']'] = "1,6.6 2.4,6.6 2.4,-0.6 1,-0.6",
        ['<'] = "3.6,5 0.4,3 3.6,1",
        ['>'] = "0.4,5 3.6,3 0.4,1",
        ['='] = "0.6,2 3.4,2|0.6,4 3.4,4",
        ['%'] = "0,0 4,6|0.4,5.2 1.2,5.2 1.2,4.4 0.4,4.4 0.4,5.2|2.8,1.6 3.6,1.6 3.6,0.8 2.8,0.8 2.8,1.6",
        ['*'] = "2,1.6 2,4.4|0.8,2.3 3.2,3.7|0.8,3.7 3.2,2.3",
        ['\''] = "2,6 2,4.8",
        ['"'] = "1.4,6 1.4,4.8|2.6,6 2.6,4.8",
        ['_'] = "0,-0.4 4,-0.4",
        ['!'] = "2,6 2,1.8|2,0 2,0.5",
        ['?'] = "0,5 1,6 3,6 4,5 4,4 2,2.8 2,1.8|2,0 2,0.5",
        ['^'] = "0.8,4 2,6 3.2,4",
        ['|'] = "2,-0.6 2,6.6",
        ['#'] = "1.2,0 1.6,6|2.8,0 3.2,6|0.2,2 4,2|0.4,4 4,4",
        ['&'] = "4,0 1,4.4 1,5.4 1.8,6 2.6,5.4 2.6,4.6 0,2 0,0.8 0.8,0 2.2,0 4,2",
        ['@'] = "3,2 3,4 1,4 1,2 3,2 4,2.6 4,5 3,6 1,6 0,5 0,1 1,0 3.4,0",
        ['~'] = "0.4,3 1.2,3.6 2.8,2.4 3.6,3",
    };

    static readonly Dictionary<char, Vector2[][]> parsed = new();

    static Vector2[][] Glyph(char ch)
    {
        if (parsed.TryGetValue(ch, out var g)) return g;
        if (!glyphs.TryGetValue(ch, out var def))
        {
            char up = char.ToUpperInvariant(ch);
            def = up != ch && glyphs.TryGetValue(up, out var d2) ? d2 : "";
        }
        g = def.Length == 0 ? Array.Empty<Vector2[]>() :
            def.Split('|').Select(stroke => stroke.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p =>
            {
                var xy = p.Split(',');
                return new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
            }).ToArray()).ToArray();
        parsed[ch] = g;
        return g;
    }

    // Advance widths in ems, after Bitstream Vera Sans (the font OpenGC ships). FTGL renders an em at 1.35 × size.
    const float EmPerSize = 1.35f;
    static readonly Dictionary<char, float> advanceEm = new()
    {
        [' '] = 0.318f, ['.'] = 0.318f, [','] = 0.318f, ['-'] = 0.361f, [':'] = 0.337f, ['/'] = 0.337f, ['%'] = 0.950f,
        ['+'] = 0.838f, ['('] = 0.390f, [')'] = 0.390f, ['°'] = 0.500f, ['*'] = 0.500f, ['<'] = 0.838f, ['>'] = 0.838f,
        ['A'] = .684f, ['B'] = .686f, ['C'] = .698f, ['D'] = .770f, ['E'] = .632f, ['F'] = .575f, ['G'] = .775f, ['H'] = .752f,
        ['I'] = .295f, ['J'] = .295f, ['K'] = .656f, ['L'] = .557f, ['M'] = .863f, ['N'] = .748f, ['O'] = .787f, ['P'] = .603f,
        ['Q'] = .787f, ['R'] = .695f, ['S'] = .635f, ['T'] = .611f, ['U'] = .732f, ['V'] = .684f, ['W'] = .989f, ['X'] = .685f,
        ['Y'] = .611f, ['Z'] = .685f,
    };

    public static float Advance(char ch, float sizeX)
    {
        float em = char.IsDigit(ch) ? 0.636f : advanceEm.TryGetValue(ch, out var a) ? a : char.IsLower(ch) ? 0.58f : 0.636f;
        return em * EmPerSize * sizeX;
    }

    public static float Width(string text, float sizeX) { float w = 0; foreach (var ch in text) w += Advance(ch, sizeX); return w; }

    static readonly Dictionary<char, (float min, float max)> bounds = new();
    static (float min, float max) Bounds(char ch)
    {
        if (bounds.TryGetValue(ch, out var b)) return b;
        float mn = float.MaxValue, mx = float.MinValue;
        foreach (var st in Glyph(ch)) foreach (var v in st) { mn = MathF.Min(mn, v.X); mx = MathF.Max(mx, v.X); }
        if (mn > mx) { mn = 0; mx = 0; }
        return bounds[ch] = (mn, mx);
    }

    public static void Draw(Canvas c, float x, float y, string text, float sx, float sy)
    {
        // Cap height ≈ 0.98 × size (Vera's 0.73 em); the digit grid is 4 units wide, ink ≈ 0.78 × advance.
        // Condensed, heavy strokes like the real display font: digits about 0.55 × as wide as they are tall.
        float uy = sy * 1.0f / 6f;
        float uxBase = 0.64f * 0.636f * EmPerSize * sx / 4f;
        float width = MathF.Max(0.135f * MathF.Min(sx, sy), 0.2f);
        float pen = x;
        foreach (var ch in text)
        {
            float adv = Advance(ch, sx);
            bool lower = char.IsLower(ch);
            float ux = lower ? uxBase * 0.85f : uxBase, ly = lower ? uy * 0.75f : uy;
            var (mn, mx) = Bounds(ch);
            float ink = (mx - mn) * ux;
            if (ink > 0.86f * adv) { ux *= 0.86f * adv / ink; ink = 0.86f * adv; }
            float ox = pen + (adv - ink) * 0.5f - mn * ux;
            foreach (var stroke in Glyph(ch))
            {
                if (stroke.Length == 1) continue;
                for (int i = 0; i + 1 < stroke.Length; i++)
                {
                    var p0 = new Vector2(ox + stroke[i].X * ux, y + stroke[i].Y * ly);
                    var p1 = new Vector2(ox + stroke[i + 1].X * ux, y + stroke[i + 1].Y * ly);
                    var dir = p1 - p0;
                    if (dir.LengthSquared() > 1e-8f) { dir = Vector2.Normalize(dir) * (width * 0.5f); p0 -= dir; p1 += dir; }   // square caps close the joins
                    c.Line(c.Xf(p0.X, p0.Y), c.Xf(p1.X, p1.Y), width);
                }
            }
            pen += adv;
        }
    }
}

// ------------------------------------------------------------------ circles

/// <summary>xpopengc's rounded-rectangle outline (centre, size, corner radius).</summary>
public sealed class RREvaluator
{
    float xo, yo, radius = 1, dpp = 10, dx = 5, dy = 7.5f;
    public void SetRadius(float r) => radius = r;
    public void SetDegreesPerPoint(float d) => dpp = d;
    public void SetOrigin(float x, float y) { xo = x; yo = y; }
    public void SetSize(float x, float y) { dx = x / 2; dy = y / 2; }
    public void Evaluate()
    {
        var c = new CircleEvaluator();
        c.SetDegreesPerPoint(dpp); c.SetRadius(radius);
        GL.glPushMatrix();
        GL.glTranslatef(xo, yo, 0);
        void Line(float x1, float y1, float x2, float y2) { GL.glBegin(GL.GL_LINES); GL.glVertex2f(x1, y1); GL.glVertex2f(x2, y2); GL.glEnd(); }
        Line(-dx + radius, dy, dx - radius, dy);
        Line(dx, dy - radius, dx, -dy + radius);
        Line(-dx + radius, -dy, dx - radius, -dy);
        Line(-dx, dy - radius, -dx, -dy + radius);
        void Arc(float a0, float a1, float ox, float oy) { c.SetArcStartEnd(a0, a1); c.SetOrigin(ox, oy); GL.glBegin(GL.GL_LINE_STRIP); c.Evaluate(); GL.glEnd(); }
        Arc(-90, 0, -dx + radius, dy - radius);
        Arc(0, 90, dx - radius, dy - radius);
        Arc(90, 180, dx - radius, -dy + radius);
        Arc(180, 270, -dx + radius, -dy + radius);
        GL.glPopMatrix();
    }
}

public sealed class CircleEvaluator
{
    float xo, yo, start, end, degPerPoint = 10, radius = 1, ratio = 0.5f;
    int nper100;
    public void SetOrigin(float x, float y) { xo = x; yo = y; }
    public void SetArcStartEnd(float s, float e) { start = s; end = e; }
    public void SetDegreesPerPoint(float d) => degPerPoint = d;
    public void SetRadius(float r) => radius = r > 0 ? r : 1;
    public void SetDashed(int n, float r) { nper100 = n; ratio = r; }

    public void Evaluate()
    {
        float pi = MathF.PI;
        float startRad = start / 180 * pi, endRad = end / 180 * pi, step = MathF.Max(degPerPoint, 0.1f) / 180 * pi;
        if (startRad > endRad) endRad += 2 * pi;
        float cur = startRad;
        if (nper100 > 0)
        {
            GL.glEnd();
            float perimeter = 2 * radius * pi;
            float dashes = perimeter / 100f * nper100;
            float radPerDash = 2 * pi / MathF.Max(dashes, 1);
            do
            {
                float dashEnd = cur + radPerDash * ratio;
                GL.glBegin(GL.GL_LINE_STRIP);
                do { GL.glVertex2f(radius * MathF.Sin(cur) + xo, radius * MathF.Cos(cur) + yo); cur += step; } while (cur < dashEnd);
                GL.glVertex2f(radius * MathF.Sin(dashEnd) + xo, radius * MathF.Cos(dashEnd) + yo);
                GL.glEnd();
                cur += radPerDash * (1 - ratio);
            } while (cur < endRad);
            GL.glBegin(GL.GL_LINE_STRIP);
        }
        else
        {
            do { GL.glVertex2f(radius * MathF.Sin(cur) + xo, radius * MathF.Cos(cur) + yo); cur += step; } while (cur < endRad);
            GL.glVertex2f(radius * MathF.Sin(endRad) + xo, radius * MathF.Cos(endRad) + yo);
        }
    }
}

public sealed class GLUquadric { }

public static class OgcUtil
{
    public static GLUquadric gluNewQuadric() => new();
    public static void gluDeleteQuadric(GLUquadric q) { }
    public static void gluQuadricDrawStyle(GLUquadric q, int style) { }
    public static void gluDisk(GLUquadric q, float inner, float outer, int slices, int loops) => gluPartialDisk(q, inner, outer, slices, loops, 0, 360);

    /// <summary>GLU partial disk: angles in degrees, 0 along +y, positive clockwise toward +x.</summary>
    public static void gluPartialDisk(GLUquadric q, float inner, float outer, int slices, int loops, float startDeg, float sweepDeg)
    {
        var c = GL.Current;
        slices = Math.Max(slices, 2);
        float a0 = startDeg * MathF.PI / 180f, da = sweepDeg * MathF.PI / 180f / slices;
        for (int i = 0; i < slices; i++)
        {
            float t0 = a0 + i * da, t1 = t0 + da;
            var o0 = c.Xf(outer * MathF.Sin(t0), outer * MathF.Cos(t0)); var o1 = c.Xf(outer * MathF.Sin(t1), outer * MathF.Cos(t1));
            var i0 = c.Xf(inner * MathF.Sin(t0), inner * MathF.Cos(t0)); var i1 = c.Xf(inner * MathF.Sin(t1), inner * MathF.Cos(t1));
            c.Triangle(i0, o0, o1);
            if (inner > 0) c.Triangle(i0, o1, i1);
        }
    }

    public static void drawDashedLine(float x0, float y0, float x1, float y1, float nper100, float ratio)
    {
        float length = MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        int n = (int)(length / 100f * nper100);
        for (int i = 0; i < n; i++)
        {
            GL.glBegin(GL.GL_LINES);
            GL.glVertex2f(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n);
            GL.glVertex2f(x0 + (x1 - x0) * (i + ratio) / n, y0 + (y1 - y0) * (i + ratio) / n);
            GL.glEnd();
        }
    }
}

// ------------------------------------------------------------------ gauge object model

public class DataSource
{
    public int AcfType;
    public int GetAcfType() => AcfType;
}

public abstract class RenderObject
{
    public OrderedPair m_PhysicalPosition = new(), m_PhysicalSize = new(), m_Scale = new(1, 1);
    protected RenderObject? m_pParentRenderObject;
    protected int m_Font;
    protected int m_Arg;
    public static readonly FontManager Fonts = new();
    public static readonly DataSource Data = new();
    protected FontManager m_pFontManager => Fonts;
    protected DataSource m_pDataSource => Data;
    public static readonly NavDatabase Nav = new();
    protected NavDatabase m_pNavDatabase => Nav;
    public static float FramesPerSecond = DataRefs.FLT_MISS;   // the gauges hide their FPS counter when missing
    protected float GetFPS() => FramesPerSecond;

    public void SetParentRenderObject(RenderObject parent) => m_pParentRenderObject = parent;
    public void SetPosition(float x, float y) { m_PhysicalPosition.x = x; m_PhysicalPosition.y = y; }
    public void SetSize(float x, float y) { m_PhysicalSize.x = x; m_PhysicalSize.y = y; }
    public void SetArg(int a) => m_Arg = a;
    public int GetArg() => m_Arg;
    public OrderedPair GetPhysicalPosition() => m_PhysicalPosition;
    public OrderedPair GetPhysicalSize() => m_PhysicalSize;
    public virtual void Render() { }
    public virtual void OnMouseDown(int button, float x, float y) { }
}

public class GaugeComponent : RenderObject
{
    /// <summary>Sets the component's frame: origin at its physical position, clipped to its rectangle.</summary>
    public override void Render()
    {
        var parent = m_pParentRenderObject?.GetPhysicalPosition() ?? new OrderedPair();
        GL.Current.SetComponentFrame(m_PhysicalPosition.x * m_Scale.x + (m_pParentRenderObject is Gauge ? 0 : parent.x),
                                     m_PhysicalPosition.y * m_Scale.y + (m_pParentRenderObject is Gauge ? 0 : parent.y),
                                     m_PhysicalSize.x * m_Scale.x, m_PhysicalSize.y * m_Scale.y);
        GL.glScalef(m_Scale.x, m_Scale.y, 1);
    }
}

public class Gauge : RenderObject
{
    protected readonly List<GaugeComponent> m_GaugeComponentList = new();
    protected bool m_DrawGaugeOutline;
    public void AddGaugeComponent(GaugeComponent c) { c.SetArg(m_Arg); m_GaugeComponentList.Add(c); }
    public void SetGaugeOutline(bool b) => m_DrawGaugeOutline = b;
    public new void SetArg(int a) { m_Arg = a; foreach (var c in m_GaugeComponentList) c.SetArg(a); }

    public override void Render()
    {
        GL.Current.ResetFrame();
        foreach (var c in m_GaugeComponentList) c.Render();
        GL.Current.ResetFrame();
    }

    protected void ResetGaugeCoordinateSystem() => GL.Current.ResetFrame();

    /// <summary>Renders this gauge into a fresh canvas covering its physical size.</summary>
    public void RenderInto(Canvas canvas)
    {
        GL.Current = canvas;
        canvas.Begin(m_PhysicalSize.x, m_PhysicalSize.y);
        Render();
        if (canvas.Mode >= 0) GL.glEnd();
    }
}
