// Aerolume - software rasteriser for display previews (tests and CI artefacts).
// Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later

using System.IO.Compression;
using System.Numerics;
using Aerolume.Core.Avionics.OpenGC;

namespace Aerolume.Core.Avionics;

public static class CanvasRaster
{
    /// <summary>Rasterises a canvas (gauge mm, y up) into an RGBA image of the given width; 2×2 supersampled.</summary>
    public static byte[] Rasterize(Canvas c, int width, out int height)
    {
        float scale = width / c.Width;
        height = (int)MathF.Round(c.Height * scale);
        int ss = 2, W = width * ss, H = height * ss;
        var acc = new Vector4[W * H];
        Array.Fill(acc, new Vector4(Canvas.Background.X, Canvas.Background.Y, Canvas.Background.Z, 1));
        var pos = c.Positions; var col = c.Colors;
        for (int t = 0; t + 2 < pos.Count; t += 3)
        {
            Vector2 P(int i) => new(pos[i].X * scale * ss, (c.Height - pos[i].Y) * scale * ss);
            var a = P(t); var b = P(t + 1); var d = P(t + 2);
            var color = col[t];
            int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, d.X))));
            int maxX = Math.Min(W - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, d.X))));
            int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, d.Y))));
            int maxY = Math.Min(H - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, d.Y))));
            float area = Edge(a, b, d);
            if (MathF.Abs(area) < 1e-6f) continue;
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float w0 = Edge(b, d, p), w1 = Edge(d, a, p), w2 = Edge(a, b, p);
                    bool inside = area > 0 ? (w0 >= 0 && w1 >= 0 && w2 >= 0) : (w0 <= 0 && w1 <= 0 && w2 <= 0);
                    if (!inside) continue;
                    ref var dst = ref acc[y * W + x];
                    dst = Vector4.Lerp(dst, new Vector4(color.X, color.Y, color.Z, 1), color.W);
                }
        }
        var rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var s = Vector4.Zero;
                for (int j = 0; j < ss; j++) for (int i = 0; i < ss; i++) s += acc[(y * ss + j) * W + x * ss + i];
                s /= ss * ss;
                int o = (y * width + x) * 4;
                rgba[o] = (byte)(Math.Clamp(s.X, 0, 1) * 255); rgba[o + 1] = (byte)(Math.Clamp(s.Y, 0, 1) * 255);
                rgba[o + 2] = (byte)(Math.Clamp(s.Z, 0, 1) * 255); rgba[o + 3] = 255;
            }
        return rgba;
    }

    static float Edge(Vector2 a, Vector2 b, Vector2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    /// <summary>Minimal PNG encoder (RGBA, zlib via System.IO.Compression).</summary>
    public static byte[] EncodePng(byte[] rgba, int width, int height)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string type, byte[] data)
        {
            var len = BitConverter.GetBytes(data.Length); Array.Reverse(len); ms.Write(len);
            var t = System.Text.Encoding.ASCII.GetBytes(type);
            ms.Write(t); ms.Write(data);
            uint crc = Crc(t.Concat(data).ToArray());
            var cb = BitConverter.GetBytes(crc); Array.Reverse(cb); ms.Write(cb);
        }
        var ihdr = new byte[13];
        BE(ihdr, 0, width); BE(ihdr, 4, height); ihdr[8] = 8; ihdr[9] = 6;
        Chunk("IHDR", ihdr);
        using var raw = new MemoryStream();
        for (int y = 0; y < height; y++) { raw.WriteByte(0); raw.Write(rgba, y * width * 4, width * 4); }
        using var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) { raw.Position = 0; raw.CopyTo(zs); }
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    static void BE(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    static uint[]? table;
    static uint Crc(byte[] data)
    {
        table ??= Enumerable.Range(0, 256).Select(n => { uint c = (uint)n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; return c; }).ToArray();
        uint crc = 0xFFFFFFFF;
        foreach (var b in data) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFF;
    }
}
