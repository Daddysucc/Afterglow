using System;
using System.Collections.Generic;
using System.Linq;

namespace Afterglow.Core;

/// <summary>
/// How much of a window other windows cover, e.g. a game behind a browser.
/// </summary>
public static class WindowOcclusion
{
    /// <summary>
    /// The share of a window that has to be covered for it to count as hidden: a maximized
    /// window (which leaves the taskbar uncovered) hides a borderless game, while one snapped to
    /// half the screen next to it doesn't.
    /// </summary>
    public const double OccludedFraction = 0.75;

    /// <summary>
    /// The share (0 to 1) of the target that the covers cover together, counting the parts where
    /// covers overlap once.
    /// </summary>
    public static double GetCoveredFraction(ScreenRect target, IEnumerable<ScreenRect> covers)
    {
        var area = target.Area;
        if (area <= 0)
            return 0;

        var clipped = covers.Select(target.Intersect).Where(c => !c.IsEmpty).ToArray();
        if (clipped.Length == 0)
            return 0;

        // Cut the target along every cover's edges: each cell is then either wholly covered by
        // some cover, or not at all
        var xs = clipped
            .SelectMany(c => new[] { c.Left, c.Right })
            .Append(target.Left)
            .Append(target.Right)
            .Distinct()
            .Order()
            .ToArray();

        var ys = clipped
            .SelectMany(c => new[] { c.Top, c.Bottom })
            .Append(target.Top)
            .Append(target.Bottom)
            .Distinct()
            .Order()
            .ToArray();

        long covered = 0;
        for (var i = 0; i < xs.Length - 1; i++)
        {
            for (var j = 0; j < ys.Length - 1; j++)
            {
                var (left, right, top, bottom) = (xs[i], xs[i + 1], ys[j], ys[j + 1]);
                if (
                    clipped.Any(c =>
                        c.Left <= left && c.Right >= right && c.Top <= top && c.Bottom >= bottom
                    )
                )
                {
                    covered += (long)(right - left) * (bottom - top);
                }
            }
        }

        return (double)covered / area;
    }

    /// <summary>
    /// Whether the covers hide enough of the target for it to count as not shown. The covers are
    /// looked at in order, and only as far as needed: one that hides enough on its own (the
    /// usual maximized window) settles it.
    /// </summary>
    public static bool IsOccluded(ScreenRect target, IEnumerable<ScreenRect> covers)
    {
        var area = target.Area;
        if (area <= 0)
            return false;

        var clipped = new List<ScreenRect>();
        foreach (var cover in covers)
        {
            var part = target.Intersect(cover);
            if (part.IsEmpty)
                continue;

            if (part.Area >= area * OccludedFraction)
                return true;

            clipped.Add(part);
        }

        return clipped.Count > 1 && GetCoveredFraction(target, clipped) >= OccludedFraction;
    }

    /// <summary>
    /// Whether a window may let what's below it show through, so that it can't be taken as
    /// hiding a game (only ever erring towards keeping the game's display paused):
    /// click-through overlays, always-on-top windows that never take focus (on-screen displays),
    /// windows mostly see-through or with a see-through color, and always-on-top windows that
    /// draw their own per-pixel transparency.
    /// </summary>
    public static bool IsSeeThrough(CoverStyle style)
    {
        if (style.IsClickThrough || style.IsTopmost && style.IsNoActivate)
            return true;

        if (!style.IsLayered)
            return false;

        // Its opacity can't be told: only overlays (always on top) are taken as see-through
        if (style.LayeredAlpha is not { } alpha)
            return style.IsTopmost;

        return style.IsColorKeyed || alpha < 128;
    }
}

/// <summary>
/// What tells a window that may be see-through, from its extended styles and, for a layered
/// window, its opacity.
/// </summary>
/// <param name="LayeredAlpha">A layered window's opacity (255 when it sets none), or null if it
/// can't be told (a window drawn with per-pixel transparency).</param>
public readonly record struct CoverStyle(
    bool IsClickThrough = false,
    bool IsLayered = false,
    bool IsTopmost = false,
    bool IsNoActivate = false,
    byte? LayeredAlpha = null,
    bool IsColorKeyed = false
);
