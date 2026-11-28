// Aerolume - where the live displays appear in a cockpit.
// Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later

namespace Aerolume.Core.Avionics;

public enum DisplayId
{
    Pfd = 0, Eicas = 1, Isfd = 2, Nd = 3, LowerDu = 4,
    // MCP readout windows
    McpCrsL, McpIas, McpHdg, McpAlt, McpVs, McpCrsR,
    // MCP button lights
    LtAtArm, LtN1, LtSpeed, LtLvlChg, LtHdgSel, LtAltHld, LtVs, LtCmdA, LtCmdB, LtCwsA, LtCwsB, LtLnav,
    Count,
}

/// <summary>A display drawn into part of a cockpit texture. Rect is in normalised image coordinates (top-left origin).</summary>
public readonly record struct DisplayRegion(DisplayId Display, float X0, float Y0, float X1, float Y1, bool Overlay = false);

/// <summary>
/// Display areas inside the textures of imported flight decks, keyed by image file name. The live display replaces
/// the painted one in that area each frame. Only coordinates live here; the cockpit files stay on the user's device.
/// </summary>
public static class CockpitDisplayLayout
{
    static readonly Dictionary<string, DisplayRegion[]> known = new(StringComparer.OrdinalIgnoreCase)
    {
        // 1024 × 512: PFD on the left half and ND on the right half (inside the blue bezels).
        ["screens.jpg"] = new[] { Px(DisplayId.Pfd, 7, 11, 497, 510, 1024, 512), Px(DisplayId.Nd, 529, 11, 1015, 510, 1024, 512) },
        // the forward-pedestal screen also samples screens.jpg (right half): it is split off at load as
        // "screens.jpg#lower" and shows the lower display unit there instead of a second ND
        ["screens.jpg#lower"] = new[] { Px(DisplayId.LowerDu, 529, 11, 1015, 510, 1024, 512) },
        // 1024 × 1024 main panel: upper EICAS and the standby instrument.
        // 1024 × 128 mode control panel: live readouts in the windows, lights on the mode buttons
        ["Autopilot.png"] = new[]
        {
            Px(DisplayId.McpCrsL, 41, 15, 103, 40, 1024, 128), Px(DisplayId.McpIas, 178, 15, 292, 40, 1024, 128),
            Px(DisplayId.McpHdg, 371, 14, 438, 40, 1024, 128), Px(DisplayId.McpAlt, 514, 16, 632, 42, 1024, 128),
            Px(DisplayId.McpVs, 657, 15, 774, 41, 1024, 128), Px(DisplayId.McpCrsR, 912, 18, 974, 42, 1024, 128),
            Lt(DisplayId.LtN1, 122, 160), Lt(DisplayId.LtSpeed, 171, 210), Lt(DisplayId.LtLvlChg, 311, 350),
            Lt(DisplayId.LtHdgSel, 384, 423), Lt(DisplayId.LtAltHld, 557, 593), Lt(DisplayId.LtVs, 611, 651),
            Lt(DisplayId.LtCmdA, 798, 835, 19), Lt(DisplayId.LtCmdB, 853, 891, 19), Lt(DisplayId.LtCwsA, 798, 835, 58), Lt(DisplayId.LtCwsB, 853, 891, 58),
            Px(DisplayId.LtAtArm, 130, 22, 150, 26, 1024, 128) with { Overlay = true },
            Lt(DisplayId.LtLnav, 458, 489, 9),
        },
        ["MainPanels.jpg"] = new[]
        {
            Px(DisplayId.Eicas, 402, 447, 686, 979, 1024, 1024),
            Px(DisplayId.Isfd, 220, 482, 361, 699, 1024, 1024),
        },
    };

    /// <summary>Light bar along the top of an MCP button.</summary>
    static DisplayRegion Lt(DisplayId d, float x0, float x1, float y0 = 89) => Px(d, x0, y0, x1, y0 + 4, 1024, 128) with { Overlay = true };

    static DisplayRegion Px(DisplayId d, float x0, float y0, float x1, float y1, float w, float h) => new(d, x0 / w, y0 / h, x1 / w, y1 / h);

    /// <summary>
    /// Meshes sharing a display texture that must show something different, told apart by height in the model
    /// (model units): triangles below <c>BelowY</c> get the texture variant <c>Variant</c>.
    /// </summary>
    public static readonly (string image, float belowY, string variant)[] Splits = { ("screens.jpg", -6.0f, "screens.jpg#lower") };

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
