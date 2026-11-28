using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>Converts a surface's logical layout to the output coordinates used by placement, damage and input.</summary>
internal static class SurfaceCoordinates
{
    internal static Point2 Scale( Point2 point, float scale ) => new( point.X * scale, point.Y * scale );

    internal static Size2 Scale( Size2 size, float scale ) => new( size.Width * scale, size.Height * scale );

    internal static Rect2 Scale( Rect2 bounds, float scale ) => new( bounds.Left * scale, bounds.Top * scale, bounds.Right * scale, bounds.Bottom * scale );

    internal static Point2 Local( ISurface surface, Point2 point ) => Scale( point + surface.Shift * -1, 1 / surface.CoordinateScale );

    /// <summary>Enlarge a fixed-layout popover only as far as its available area permits; default-size behavior stays unchanged.</summary>
    internal static float FitGrowth( float requested, Size2 available, Size2 preferred )
    {
        if ( requested <= 1 )
        {
            return requested;
        }

        var fit = MathF.Min( available.Width / preferred.Width, available.Height / preferred.Height );

        return MathF.Min( requested, MathF.Max( 1, fit ) );
    }
}
