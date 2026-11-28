// Aerolume - where the live displays appear in a cockpit.
// Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later

namespace Aerolume.Core.Avionics;

public enum DisplayId { Pfd = 0, Eicas = 1, Isfd = 2 }

/// <summary>A display drawn into part of a cockpit texture. Rect is in normalised image coordinates (top-left origin).</summary>
public readonly record struct DisplayRegion(DisplayId Display, float X0, float Y0, float X1, float Y1);

/// <summary>
/// Display areas inside the textures of imported flight decks, keyed by image file name. The live display replaces
/// the painted one in that area each frame. Only coordinates live here; the cockpit files stay on the user's device.
/// </summary>
public static class CockpitDisplayLayout
{
    static readonly Dictionary<string, DisplayRegion[]> known = new(StringComparer.OrdinalIgnoreCase)
    {
        // 1024 × 512: captain PFD on the left half (inside the blue bezel); the ND on the right stays painted.
        ["screens.jpg"] = new[] { Px(DisplayId.Pfd, 7, 11, 497, 510, 1024, 512) },
        // 1024 × 1024 main panel: upper EICAS and the standby instrument.
        ["MainPanels.jpg"] = new[]
        {
            Px(DisplayId.Eicas, 402, 447, 686, 979, 1024, 1024),
            Px(DisplayId.Isfd, 220, 482, 361, 699, 1024, 1024),
        },
    };

    static DisplayRegion Px(DisplayId d, float x0, float y0, float x1, float y1, float w, float h) => new(d, x0 / w, y0 / h, x1 / w, y1 / h);

    public static IReadOnlyList<DisplayRegion> For(string imageName) =>
        known.TryGetValue(imageName ?? "", out var r) ? r : Array.Empty<DisplayRegion>();

    /// <summary>Largest rectangle of the given aspect (w/h) centred in a box; returns x, y, width, height.</summary>
    public static (float x, float y, float w, float h) Fit(float bx, float by, float bw, float bh, float aspect)
    {
        float w = bw, h = bw / aspect;
        if (h > bh) { h = bh; w = bh * aspect; }
        return (bx + (bw - w) / 2, by + (bh - h) / 2, w, h);
    }
}
