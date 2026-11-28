namespace Aerolume.Core.Sim;

/// <summary>EFIS control panel selections (captain and first officer share them here).</summary>
public sealed class EfisState
{
    public float BaroInHg = 29.92f;
    public bool BaroStd, BaroHpa;
    public bool MinsBaro = true;               // MINS selector: RADIO or BARO
    public int Minimums = 200;                 // ft
    public bool MinsShown = true;
    public int NdMode = 2;                     // 0 APP, 1 VOR, 2 MAP, 3 PLN
    public bool NdCentred;
    public int RangeIndex = 2;                 // 5 10 20 40 80 160 320 640
    public static readonly int[] Ranges = { 5, 10, 20, 40, 80, 160, 320, 640 };
    public bool Fpv, Meters;
    public readonly HashSet<string> NdOverlays = new() { "ARPT" };   // WXR STA WPT ARPT DATA POS TERR

    public void StepBaro(int n)
    {
        if (BaroStd) { BaroStd = false; return; }
        BaroInHg = BaroHpa ? MathF.Round((BaroInHg * 33.8639f + n)) / 33.8639f : Math.Clamp(BaroInHg + n * 0.01f, 28.0f, 31.5f);
    }
    public void StepMinimums(int n) => Minimums = Math.Clamp(Minimums + n * (MinsBaro ? 10 : 10), 0, MinsBaro ? 9000 : 2500);
    public void StepRange(int n) => RangeIndex = Math.Clamp(RangeIndex + n, 0, Ranges.Length - 1);
}
