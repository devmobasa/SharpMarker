using SharpMarker.Domain;

namespace SharpMarker.Interaction.Canvas;

internal static class StrokeGeometry
{
    internal static float Distance( Point2 point, Point2 start, Point2 end )
    {
        var delta = end - start;
        var length = ( double ) delta.X * delta.X + ( double ) delta.Y * delta.Y;
        var t = length == 0 ? 0 : Math.Clamp( ((point.X - start.X) * ( double ) delta.X + (point.Y - start.Y) * ( double ) delta.Y) / length, 0, 1 );
        var x = point.X - (start.X + t * delta.X);
        var y = point.Y - (start.Y + t * delta.Y);

        return ( float ) Math.Sqrt( x * x + y * y );
    }
}
