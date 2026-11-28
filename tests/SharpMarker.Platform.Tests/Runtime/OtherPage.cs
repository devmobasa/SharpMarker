using SharpMarker.Domain;

namespace SharpMarker.Platform.Tests;

/// <summary>A monitor showing another page, which begins at x = <see cref="Start"/>, for the seat's page-edge check on several monitors.</summary>
internal static class OtherPage
{
    internal const float Start = 300;

    /// <summary>Where a held stroke ends: a move from this side across the start reaches the edge just before it.</summary>
    internal static Point2? EdgeOn( Point2 from, Point2 to ) => from.X < Start && to.X >= Start ? new Point2( Start - 1, to.Y ) : null;
}
